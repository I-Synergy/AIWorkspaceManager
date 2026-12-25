using System.Text;
using System.Text.Json.Nodes;
using AiWorkspaceManager.Common;
using AiWorkspaceManager.Core.Catalog;

namespace AiWorkspaceManager.Core.Workspace;

/// <summary>
/// Workspace setup: vocabulary and tooling ownership, the supporting <c>.ai/</c> folders, agent
/// configuration, gitignore entries and the one-time catalog-layout migration.
/// </summary>
public sealed class WorkspaceSetupService
{
    /// <summary>Key of the tooling record's file list, and of each entry's path and digest.</summary>
    private const string FilesKey = "files";
    private const string PathKey = "path";
    private const string Sha256Key = "sha256";

    private const string ClaudeSettingsFile = "settings.json";

    private const string GitignoreHeader = "# AI Workspace Manager: resolver cache and platform links";
    private const string LinkedItemsStart = "# AI Workspace Manager: items linked next to your own (generated)";
    private const string LinkedItemsEnd = "# AI Workspace Manager: end of linked items";

    public static readonly IReadOnlyList<string> TemplateDirectories =
        ["analysis", "checklists", "completed", "patterns", "plans", "progress", "project", "reference"];

    public static readonly IReadOnlyList<string> TemplateFiles = [".ai/session-context.md"];

    /// <summary>Client files copied when missing. <c>.claude/settings.json</c> is merged, not copied; see <see cref="InstallAgentConfig"/>.</summary>
    public static readonly IReadOnlyList<string> AgentFiles =
        ["AGENTS.md", ".github/copilot-instructions.md", ".gitattributes"];

    public static readonly IReadOnlyList<string> GitignoreEntries =
    [
        "__pycache__/",
        "*.py[cod]",
        ".pytest_cache/",
        ".ai/tmp/",
        ".claude/skills/",
        ".claude/agents/",
        ".github/skills/",
        ".github/agents/",
        ".github/instructions/",
        ".github/prompts/",
        ".claude/commands/",
        ".claude/instructions/",
        ".claude/rules/*.instructions.md",
        ".agents/skills/",
        ".github/hooks/",
    ];

    /// <summary>
    /// Template-owned paths. The resolver itself moved into this extension and is no longer a
    /// script, but the list is kept so an existing project's copy is still recognised as
    /// template-owned rather than adopted as project-created.
    /// </summary>
    public static readonly IReadOnlyList<string> ToolingFiles =
    [
        ".ai/scripts/catalog.py",
        ".ai/scripts/sync-platforms.py",
        ".ai/scripts/sync-skills.py",
        ".ai/scripts/sync-agents.py",
        ".ai/scripts/upgrade-template.py",
        ".ai/scripts/hygiene-lint.py",
        ".ai/scripts/migrate-to-ai.py",
        ".ai/tests/validate-release.py",
        // Emitted into copilot-instructions.md on every regeneration, and validate-adapters.py
        // TEST 5 compares the embedded block against this file. Left out, a project keeps the
        // copy it scaffolded once and the two drift apart on the first template update.
        ".ai/reference/copilot-runtime.md",
        // Emitted into copilot-instructions.md on every regeneration, and validate-adapters.py
        // TEST 5 compares the embedded block against this file. Left out, a project keeps the
        // copy it scaffolded once and the two drift apart on the first template update.
        "catalog/presets.json",
        "catalog/categories.json",
        "catalog/schemas/ai.schema.json",
        "catalog/schemas/index.schema.json",
        "catalog/schemas/lock.schema.json",
    ];

    /// <summary>
    /// Checks the extension can correct even when a project's pinned template predates the fix.
    /// These win over the pinned template's copy, so a project stops failing a check the
    /// extension already ships a corrected version of.
    /// </summary>
    private static readonly HashSet<string> BundledPreferred = new(StringComparer.Ordinal)
    {
        ".ai/scripts/sync-platforms.py",
        ".ai/tests/validate-release.py",
        ".ai/tests/validate-adapters.py",
    };

    private readonly WorkspaceQueries queries;

    public WorkspaceSetupService(WorkspaceQueries queries)
    {
        this.queries = queries;
    }

    private WorkspacePaths Paths => queries.Paths;

    /// <summary>Move a project's root <c>catalog/</c> into <c>.ai/catalog/</c> (one-time fix).</summary>
    public bool MigrateCatalogDirectory()
    {
        var manifest = queries.LoadManifest();
        if (manifest is null || !SourceCatalog.IsRemote(SourceCatalog.EntryNamed(manifest, ResolverDefaults.TemplateSource)))
        {
            return false;
        }

        var rootCatalog = Path.Combine(Paths.Root, "catalog");
        var aiCatalog = Path.Combine(Paths.AiDirectory, "catalog");
        if (!Directory.Exists(rootCatalog) || Directory.Exists(aiCatalog))
        {
            return false;
        }

        Directory.CreateDirectory(Paths.AiDirectory);
        Directory.Move(rootCatalog, aiCatalog);
        var schema = manifest.GetString("$schema") ?? string.Empty;
        if (schema.StartsWith("../catalog/", StringComparison.Ordinal))
        {
            manifest.Set("$schema", "catalog/" + schema["../catalog/".Length..]);
            manifest.Save();
        }

        if (File.Exists(Paths.ToolingRecordPath))
        {
            var record = LoadToolingRecord();
            if (record[FilesKey] is JsonArray files)
            {
                foreach (var file in files.OfType<JsonObject>())
                {
                    var path = file[PathKey]?.GetValue<string>() ?? string.Empty;
                    if (path.StartsWith("catalog/", StringComparison.Ordinal))
                    {
                        file[PathKey] = ".ai/" + path;
                    }
                }

                record[FilesKey] = new JsonArray(files
                    .OfType<JsonObject>()
                    .OrderBy(file => file[PathKey]?.GetValue<string>() ?? string.Empty, StringComparer.Ordinal)
                    .Select(file => file.DeepClone())
                    .ToArray());
            }

            SaveToolingRecord(record);
        }

        return true;
    }

    /// <summary>Copy the template's supporting <c>.ai/</c> folders when a project lacks them.</summary>
    public FileCopySummary InstallScaffold(string sourceRoot)
    {
        var copied = new List<string>();
        var skipped = new List<string>();
        if (WorkspacePaths.SamePath(sourceRoot, Paths.Root))
        {
            return new FileCopySummary(copied, skipped);
        }

        foreach (var source in TemplateScaffoldFiles(sourceRoot))
        {
            var relative = Path.GetRelativePath(sourceRoot, source);
            var key = relative.Replace('\\', '/');
            var target = Path.Combine(Paths.Root, relative);
            if (File.Exists(target))
            {
                skipped.Add(key);
                continue;
            }

            var parent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.Copy(source, target);
            copied.Add(key);
        }

        return new FileCopySummary(copied, skipped);
    }

    /// <summary>
    /// Write the missing client-facing files for the selected clients, and merge the template's Claude settings
    /// and VS Code settings/tasks into the project's existing files (comments and formatting preserved).
    /// </summary>
    public AgentConfigSummary InstallAgentConfig(JsonObject? manifest)
    {
        var copied = new List<string>();
        var skipped = new List<string>();
        var merged = new List<AgentFileMerge>();
        var sourceRoot = queries.Sources.TemplateRoot(manifest is null ? queries.ManifestOrStarter() : ManifestDocument.Temporary(manifest));
        if (WorkspacePaths.SamePath(sourceRoot, Paths.Root))
        {
            return new AgentConfigSummary(copied, skipped, merged);
        }

        var clients = SelectionEngine.Clients(
            manifest is null ? queries.ManifestOrStarter() : ManifestDocument.Temporary(manifest));
        foreach (var relative in AgentFiles)
        {
            if (relative == ".github/copilot-instructions.md" && !clients.Contains("copilot"))
            {
                continue;
            }

            var source = Path.Combine(sourceRoot, relative);
            if (!File.Exists(source))
            {
                continue;
            }

            var target = Path.Combine(Paths.Root, relative);
            if (File.Exists(target))
            {
                skipped.Add(relative);
                continue;
            }

            var parent = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.Copy(source, target);
            copied.Add(relative);
        }

        if (clients.Contains("claude"))
        {
            MergeClaudeSettings(sourceRoot, copied, merged);
        }

        if (clients.Contains("copilot"))
        {
            MergeVsCodeFiles(sourceRoot, copied, merged);
        }

        return new AgentConfigSummary(copied, skipped, merged);
    }

    /// <summary>Merge the template's <c>.claude/settings.json</c> into the project's copy (created when missing).</summary>
    private void MergeClaudeSettings(string sourceRoot, List<string> copied, List<AgentFileMerge> merged)
    {
        const string relative = ".claude/settings.json";
        var template = Path.Combine(sourceRoot, ".claude", ClaudeSettingsFile);
        if (!File.Exists(template))
        {
            return;
        }

        // An older template without merge-rules.json has no legacy list; the merge then only adds what the template ships.
        var legacy = MergeRules.Load(sourceRoot)?.LegacyHookCommands ?? Array.Empty<string>();
        var target = Path.Combine(Paths.Root, ".claude", ClaudeSettingsFile);
        var result = ClaudeSettingsMerge.Merge(ReadProjectFile(target), File.ReadAllText(template), legacy);
        ApplyMerge(relative, target, result, copied, merged);
    }

    /// <summary>
    /// Merge the template's VS Code fragments into <c>.vscode/settings.json</c> and <c>tasks.json</c>. Without the
    /// shared merge rules (an older template) nothing is merged, and the template's own <c>.vscode</c> files are
    /// never copied.
    /// </summary>
    private void MergeVsCodeFiles(string sourceRoot, List<string> copied, List<AgentFileMerge> merged)
    {
        var rules = MergeRules.Load(sourceRoot);
        if (rules is null)
        {
            return;
        }

        var fragments = Path.Combine(sourceRoot, ".ai", "reference", "templates", "vscode");
        var settingsFragment = Path.Combine(fragments, ClaudeSettingsFile);
        if (File.Exists(settingsFragment))
        {
            var pinned = new HashSet<string>(rules.PinnedSettings, StringComparer.Ordinal);
            var target = Path.Combine(Paths.Root, ".vscode", ClaudeSettingsFile);
            var result = VsCodeSettingsMerge.Merge(ReadProjectFile(target), File.ReadAllText(settingsFragment), pinned);
            ApplyMerge(".vscode/settings.json", target, result, copied, merged);
        }

        var tasksFragment = Path.Combine(fragments, "tasks.json");
        if (File.Exists(tasksFragment))
        {
            var target = Path.Combine(Paths.Root, ".vscode", "tasks.json");
            var result = VsCodeTasksMerge.Merge(ReadProjectFile(target), File.ReadAllText(tasksFragment));
            ApplyMerge(".vscode/tasks.json", target, result, copied, merged);
        }
    }

    /// <summary>Record a merge outcome and write the file when the merge created or changed it. Errors and no-ops write nothing.</summary>
    private static void ApplyMerge(
        string relative,
        string target,
        JsoncMergeResult result,
        List<string> copied,
        List<AgentFileMerge> merged)
    {
        merged.Add(new AgentFileMerge(relative, result));
        if (result.Status is not (MergeStatus.Created or MergeStatus.Merged))
        {
            return;
        }

        var parent = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        // A byte-order mark the project had is part of the text, so it is written back; no new one is added.
        File.WriteAllText(target, result.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (result.Status == MergeStatus.Created)
        {
            copied.Add(relative);
        }
    }

    /// <summary>The project file's text including any byte-order mark, or null when it is missing.</summary>
    private static string? ReadProjectFile(string path) =>
        File.Exists(path) ? Encoding.UTF8.GetString(File.ReadAllBytes(path)) : null;

    /// <summary>Record pre-existing template files as template-owned.</summary>
    public void SeedToolingRecord()
    {
        var record = LoadToolingRecord();
        var recorded = RecordedTooling(record);
        var added = false;
        foreach (var relative in ToolingFiles)
        {
            var destination = ToolingDestination(relative);
            var target = Path.Combine(Paths.Root, destination);
            if (File.Exists(target) && !recorded.ContainsKey(destination))
            {
                recorded[destination] = new JsonObject
                {
                    [PathKey] = destination,
                    [Sha256Key] = ContentHash.FileSha(target),
                    ["origin"] = "template",
                };
                added = true;
            }
        }

        if (!added)
        {
            return;
        }

        record["version"] = 1;
        record["source"] = ResolverDefaults.TemplateSource;
        record[FilesKey] = SortedFiles(recorded.Values);
        SaveToolingRecord(record);
    }

    /// <summary>Bring the template's vocabulary (and any scripts it still ships) into the project.</summary>
    public ToolingSummary InstallTooling(string sourceRoot, bool overwrite = false, string? reference = null)
    {
        var copied = new List<string>();
        var skipped = new List<string>();
        var unchanged = new List<string>();
        var missing = new List<string>();
        var protectedFiles = new List<string>();
        if (WorkspacePaths.SamePath(sourceRoot, Paths.Root))
        {
            return new ToolingSummary(copied, skipped, unchanged, missing, protectedFiles);
        }

        var bundled = queries.BundledToolingRoot;
        var record = LoadToolingRecord();
        var recorded = RecordedTooling(record);
        var changed = false;

        foreach (var relative in TemplateToolingFiles(sourceRoot))
        {
            var destination = ToolingDestination(relative);
            var target = Path.Combine(Paths.Root, destination);
            var (source, origin) = ResolveToolingSource(sourceRoot, bundled, relative);
            if (source is null)
            {
                missing.Add(destination);
                continue;
            }

            var existing = ClassifyExistingTooling(target, destination, source, recorded, overwrite);
            if (existing == ExistingTooling.Adopted)
            {
                changed = true;
            }

            if (existing is ExistingTooling.Protected or ExistingTooling.Skipped or ExistingTooling.Unchanged)
            {
                RecordExisting(existing, destination, skipped, unchanged, protectedFiles);
                continue;
            }

            CopyToolingFile(source, target, destination, origin, recorded);
            copied.Add(destination);
            changed = true;
        }

        if (changed || !File.Exists(Paths.ToolingRecordPath))
        {
            record["version"] = 1;
            record["source"] = ResolverDefaults.TemplateSource;
            if (!string.IsNullOrEmpty(reference))
            {
                record["ref"] = reference;
            }

            record[FilesKey] = SortedFiles(recorded.Values);
            SaveToolingRecord(record);
        }

        return new ToolingSummary(copied, skipped, unchanged, missing, protectedFiles);
    }

    /// <summary>Files a target into the list its classification belongs to.</summary>
    private static void RecordExisting(
        ExistingTooling existing,
        string destination,
        List<string> skipped,
        List<string> unchanged,
        List<string> protectedFiles)
    {
        switch (existing)
        {
            case ExistingTooling.Protected:
                protectedFiles.Add(destination);
                break;
            case ExistingTooling.Skipped:
                skipped.Add(destination);
                break;
            case ExistingTooling.Unchanged:
                unchanged.Add(destination);
                break;
        }
    }

    /// <summary>What an already-present target means for this install.</summary>
    private enum ExistingTooling
    {
        /// <summary>No target yet, or the overwrite policy says replace it.</summary>
        Absent,

        /// <summary>Present and unrecorded: recorded now, then left alone.</summary>
        Adopted,

        /// <summary>The project changed it since the template wrote it.</summary>
        Protected,

        /// <summary>Present and identical to what the template ships.</summary>
        Unchanged,

        /// <summary>Present and unchanged upstream, but overwriting is off.</summary>
        Skipped,
    }

    /// <summary>Where a tooling file is read from, and which origin to record for it.</summary>
    private static (string? Source, string Origin) ResolveToolingSource(
        string sourceRoot,
        string? bundled,
        string relative)
    {
        var source = Path.Combine(sourceRoot, relative);
        var origin = "template";
        var fallback = string.IsNullOrEmpty(bundled) ? null : Path.Combine(bundled, relative);

        if (BundledPreferred.Contains(relative) && fallback is not null && File.Exists(fallback))
        {
            return (fallback, "bundled");
        }

        if (File.Exists(source))
        {
            return (source, origin);
        }

        return fallback is not null && File.Exists(fallback) ? (fallback, "bundled") : (null, origin);
    }

    /// <summary>
    /// Decides what an existing target means: unrecorded files are adopted, files the project
    /// changed are protected, identical files are unchanged, and the rest are skipped unless the
    /// caller asked to overwrite.
    /// </summary>
    private static ExistingTooling ClassifyExistingTooling(
        string target,
        string destination,
        string source,
        Dictionary<string, JsonObject> recorded,
        bool overwrite)
    {
        if (!File.Exists(target))
        {
            return ExistingTooling.Absent;
        }

        var current = ContentHash.FileSha(target);
        if (!recorded.TryGetValue(destination, out var entry))
        {
            recorded[destination] = ToolingEntry(destination, current, "template");
            return ExistingTooling.Adopted;
        }

        if (!string.Equals(current, entry[Sha256Key]?.GetValue<string>(), StringComparison.Ordinal))
        {
            return ExistingTooling.Protected;
        }

        if (!overwrite)
        {
            return ExistingTooling.Skipped;
        }

        return string.Equals(ContentHash.FileSha(source), current, StringComparison.Ordinal)
            ? ExistingTooling.Unchanged
            : ExistingTooling.Absent;
    }

    private static JsonObject ToolingEntry(string destination, string sha256, string origin) =>
        new()
        {
            [PathKey] = destination,
            [Sha256Key] = sha256,
            ["origin"] = origin,
        };

    private static void CopyToolingFile(
        string source,
        string target,
        string destination,
        string origin,
        Dictionary<string, JsonObject> recorded)
    {
        var parent = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.Copy(source, target, overwrite: true);
        recorded[destination] = ToolingEntry(destination, ContentHash.FileSha(target), origin);
    }

    /// <summary>
    /// Ignore resolver state and the platform links. A client folder that holds its owner's files is never
    /// ignored as a whole: only the items linked into it are listed, so run this after the platform mirror.
    /// Other lines are kept.
    /// </summary>
    public string EnsureGitignore()
    {
        var path = Path.Combine(Paths.Root, ".gitignore");
        var original = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        var mixed = PlatformMirrorService.ItemFolders
            .Where(folder => ItemLinker.IsMixed(Paths.Root, folder.Target))
            .ToList();
        var folderEntries = mixed.Select(folder => folder.Target).ToHashSet(StringComparer.Ordinal);
        var linked = mixed
            .SelectMany(folder => ItemLinker.ManagedNames(Paths.Root, folder.Source, folder.Target)
                .Select(name => $"{folder.Target}/{EscapeIgnorePattern(name)}"))
            .ToList();

        var text = RemoveManagedFolderEntries(original, folderEntries);
        text = ReplaceLinkedItems(text, linked);

        var present = text.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.TrimEnd('/'))
            .ToHashSet(StringComparer.Ordinal);
        var missing = GitignoreEntries
            .Where(entry => !present.Contains(entry.TrimEnd('/')) && !folderEntries.Contains(entry.TrimEnd('/')))
            .ToList();
        if (missing.Count > 0)
        {
            text = AppendBlock(text, [GitignoreHeader, .. missing]);
        }

        if (text == original)
        {
            return "kept";
        }

        File.WriteAllText(path, text);
        return original.Length == 0 ? "created" : "updated";
    }

    /// <summary>Drop whole-folder entries from the Manager's own blocks; the same line elsewhere is the owner's.</summary>
    private static string RemoveManagedFolderEntries(string text, HashSet<string> folders)
    {
        if (folders.Count == 0)
        {
            return text;
        }

        var kept = new List<string>();
        var managed = false;
        foreach (var line in text.Split('\n'))
        {
            var entry = line.Trim();
            if (entry == GitignoreHeader)
            {
                managed = true;
            }
            else if (entry.Length == 0 || entry.StartsWith('#'))
            {
                managed = false;
            }
            else if (managed && folders.Contains(entry.TrimEnd('/')))
            {
                continue;
            }

            kept.Add(line);
        }

        return string.Join('\n', kept);
    }

    /// <summary>Rewrite the generated list of items linked into mixed client folders, in place.</summary>
    private static string ReplaceLinkedItems(string text, List<string> linked)
    {
        var lines = text.Split('\n').ToList();
        var start = lines.FindIndex(line => line.Trim() == LinkedItemsStart);
        var end = start < 0 ? -1 : lines.FindIndex(start, line => line.Trim() == LinkedItemsEnd);
        if (end < 0)
        {
            return linked.Count == 0 ? text : AppendBlock(text, [LinkedItemsStart, .. linked, LinkedItemsEnd]);
        }

        var carriage = text.Contains("\r\n", StringComparison.Ordinal) ? "\r" : string.Empty;
        lines.RemoveRange(start, end - start + 1);
        if (linked.Count > 0)
        {
            string[] block = [LinkedItemsStart, .. linked, LinkedItemsEnd];
            lines.InsertRange(start, block.Select(line => line + carriage));
        }

        return string.Join('\n', lines);
    }

    /// <summary>Append lines as a block of their own, keeping the file's line endings.</summary>
    private static string AppendBlock(string text, IReadOnlyList<string> block)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        if (text.Length > 0)
        {
            if (!text.EndsWith('\n'))
            {
                text += newline;
            }

            if (!text.EndsWith(newline + newline, StringComparison.Ordinal))
            {
                text += newline;
            }
        }

        return text + string.Join(newline, block) + newline;
    }

    private static string EscapeIgnorePattern(string name) =>
        string.Concat(name.Select(character => character is '*' or '?' or '[' or '\\' or ' '
            ? "\\" + character
            : character.ToString()));

    public static string ToolingDestination(string relative) =>
        relative.StartsWith("catalog/", StringComparison.Ordinal) ? ".ai/" + relative : relative;

    public static List<string> TemplateToolingFiles(string sourceRoot)
    {
        var files = new List<string>(ToolingFiles);
        AddRelativeFiles(files, sourceRoot, Path.Combine(sourceRoot, ".ai", "scripts"), "*.py", SearchOption.TopDirectoryOnly);
        AddRelativeFiles(files, sourceRoot, Path.Combine(sourceRoot, ".ai", "tests"), "*", SearchOption.AllDirectories);
        return files;
    }

    /// <summary>Adds the files under one template directory, skipping caches and duplicates.</summary>
    private static void AddRelativeFiles(
        List<string> files,
        string sourceRoot,
        string directory,
        string pattern,
        SearchOption option)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var entry in Directory.EnumerateFiles(directory, pattern, option)
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (entry.Contains("__pycache__", StringComparison.Ordinal)
                || entry.EndsWith(".pyc", StringComparison.Ordinal))
            {
                continue;
            }

            var relative = Path.GetRelativePath(sourceRoot, entry).Replace('\\', '/');
            if (!files.Contains(relative))
            {
                files.Add(relative);
            }
        }
    }

    public JsonObject LoadToolingRecord()
    {
        var data = JsonFiles.ReadObject(Paths.ToolingRecordPath);
        return data ?? new JsonObject
        {
            ["version"] = 1,
            ["source"] = ResolverDefaults.TemplateSource,
            [FilesKey] = new JsonArray(),
        };
    }

    public void SaveToolingRecord(JsonObject record) => JsonFiles.Write(Paths.ToolingRecordPath, record);

    private static List<string> TemplateScaffoldFiles(string sourceRoot)
    {
        var files = new List<string>();
        foreach (var name in TemplateDirectories)
        {
            var directory = Path.Combine(sourceRoot, ".ai", name);
            if (!Directory.Exists(directory))
            {
                continue;
            }

            files.AddRange(Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Where(file => !file.Contains("__pycache__", StringComparison.Ordinal)
                    && !file.EndsWith(".pyc", StringComparison.Ordinal))
                .OrderBy(file => file, StringComparer.Ordinal));
        }

        foreach (var relative in TemplateFiles)
        {
            var source = Path.Combine(sourceRoot, relative);
            if (File.Exists(source))
            {
                files.Add(source);
            }
        }

        return files;
    }

    private static Dictionary<string, JsonObject> RecordedTooling(JsonObject record)
    {
        var result = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        if (record[FilesKey] is not JsonArray files)
        {
            return result;
        }

        foreach (var entry in files.OfType<JsonObject>())
        {
            var path = entry[PathKey]?.GetValue<string>();
            if (!string.IsNullOrEmpty(path))
            {
                result[path] = entry;
            }
        }

        return result;
    }

    private static JsonArray SortedFiles(IEnumerable<JsonObject> entries) =>
        new(entries
            .OrderBy(entry => entry[PathKey]?.GetValue<string>() ?? string.Empty, StringComparer.Ordinal)
            .Select(entry => entry.DeepClone())
            .ToArray());
}
