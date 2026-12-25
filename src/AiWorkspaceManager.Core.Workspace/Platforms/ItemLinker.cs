using System.Text.Json.Nodes;
using AiWorkspaceManager.Common;
using AiWorkspaceManager.Core.Catalog;

namespace AiWorkspaceManager.Core.Workspace;

/// <summary>
/// Links <c>.ai/skills</c> and <c>.ai/agents</c> one item at a time into a client folder that already holds
/// files of its owner. The owner's files are never moved, overwritten or removed.
/// </summary>
/// <remarks>
/// An entry belongs to the Manager when it is a link to the <c>.ai/</c> item of the same name, or a hardlink or
/// copy recorded in <c>.ai/tmp/platform-links.json</c> (Windows without the symlink privilege) whose content
/// still is what was placed there or what the source holds now. Everything else belongs to the owner.
/// </remarks>
internal sealed class ItemLinker
{
    private const string FilesKey = "files";

    private readonly string root;
    private readonly Func<string, string, bool> createFileLink;

    public ItemLinker(string root, Func<string, string, bool> createFileLink)
    {
        this.root = root;
        this.createFileLink = createFileLink;
    }

    /// <summary>True when the client folder is a real directory with content, so it cannot be one folder link.</summary>
    public static bool IsMixed(string root, string targetRelative)
    {
        var target = Path.Combine(root, targetRelative);
        return !PathOps.IsLink(target)
            && Directory.Exists(target)
            && Directory.EnumerateFileSystemEntries(target).Any();
    }

    /// <summary>Names of the entries in a mixed client folder that the Manager placed there.</summary>
    public static List<string> ManagedNames(string root, string sourceRelative, string targetRelative)
    {
        var records = LoadRecords(root);
        return Directory.EnumerateFileSystemEntries(Path.Combine(root, targetRelative))
            .Select(entry => Path.GetFileName(entry))
            .Where(name => IsManaged(root, sourceRelative, targetRelative, name, records))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Link every source item that the owner does not already provide, and remove the Manager's entries whose
    /// item is gone. With <paramref name="enabled"/> false, only removes. Returns the number of changes.
    /// </summary>
    public int Sync(
        string sourceRelative,
        string targetRelative,
        bool enabled,
        string removalReason,
        bool dryRun,
        List<string> lines,
        List<string> conflicts)
    {
        var records = LoadRecords(root);
        var before = records.ToJsonString();
        var source = Path.Combine(root, sourceRelative);
        var target = Path.Combine(root, targetRelative);
        var names = enabled && Directory.Exists(source)
            ? Directory.EnumerateFileSystemEntries(source)
                .Select(entry => Path.GetFileName(entry))
                .Where(name => !name.StartsWith('.'))
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList()
            : [];

        var changed = 0;
        foreach (var name in names)
        {
            changed += LinkItem(sourceRelative, targetRelative, name, records, dryRun, lines, conflicts);
        }

        var kept = names.ToHashSet(StringComparer.Ordinal);
        var removed = 0;
        foreach (var entry in Directory.EnumerateFileSystemEntries(target).OrderBy(path => path, StringComparer.Ordinal).ToList())
        {
            var name = Path.GetFileName(entry);
            if (kept.Contains(name) || !IsManaged(root, sourceRelative, targetRelative, name, records))
            {
                continue;
            }

            lines.Add($"  {(dryRun ? "WOULD REMOVE" : "REMOVED")} {targetRelative}/{name} ({removalReason})");
            if (!dryRun)
            {
                Materializer.RemovePath(entry);
                Files(records).Remove($"{targetRelative}/{name}");
            }

            removed++;
        }

        if (!enabled)
        {
            if (Directory.EnumerateFileSystemEntries(target).Count() > (dryRun ? removed : 0))
            {
                lines.Add($"  KEEP {targetRelative} (your own items; {removalReason})");
            }
        }

        if (!dryRun)
        {
            // Only reachable when the folder held nothing but the Manager's entries.
            if (removed > 0 && !Directory.EnumerateFileSystemEntries(target).Any())
            {
                Directory.Delete(target);
            }

            if (records.ToJsonString() != before)
            {
                SaveRecords(root, records);
            }
        }

        return changed + removed;
    }

    /// <summary>Drop the records of a client folder that is no longer linked per item.</summary>
    public void Forget(string targetRelative)
    {
        var records = LoadRecords(root);
        var files = Files(records);
        var stale = files.Select(pair => pair.Key)
            .Where(key => key.StartsWith(targetRelative + "/", StringComparison.Ordinal))
            .ToList();
        if (stale.Count == 0)
        {
            return;
        }

        foreach (var key in stale)
        {
            files.Remove(key);
        }

        SaveRecords(root, records);
    }

    private int LinkItem(
        string sourceRelative,
        string targetRelative,
        string name,
        JsonObject records,
        bool dryRun,
        List<string> lines,
        List<string> conflicts)
    {
        var relative = $"{targetRelative}/{name}";
        var from = $"{sourceRelative}/{name}";
        var source = Path.GetFullPath(Path.Combine(root, from));
        var target = Path.Combine(root, relative);
        var action = "CREATE";
        if (PathOps.ExistsOrLink(target))
        {
            if (!IsManaged(root, sourceRelative, targetRelative, name, records))
            {
                lines.Add($"  CONFLICT {relative} (your own item has the same name as {from}; left unchanged)");
                conflicts.Add(relative);
                return 0;
            }

            if (IsCurrent(target, source))
            {
                lines.Add($"  OK       {relative} -> {from}");
                return 0;
            }

            action = "RECREATE";
        }

        if (dryRun)
        {
            lines.Add($"  WOULD {action} {relative} -> {from}");
            return 1;
        }

        if (PathOps.ExistsOrLink(target))
        {
            Materializer.RemovePath(target);
        }

        var isFile = File.Exists(source);
        var linked = isFile
            ? createFileLink(target, source)
            : Materializer.CreateLink(target, source);
        if (!linked)
        {
            lines.Add($"  FAIL     {relative} -> {from} (could not create the link)");
            return 0;
        }

        if (isFile && !PathOps.IsLink(target))
        {
            Files(records)[relative] = ContentHash.FileSha(target);
        }
        else
        {
            Files(records).Remove(relative);
        }

        lines.Add($"  {action} {relative} -> {from}");
        return 1;
    }

    private static bool IsCurrent(string target, string source)
    {
        if (PathOps.IsLink(target))
        {
            return (File.Exists(source) || Directory.Exists(source)) && PointsAt(target, source);
        }

        return File.Exists(source)
            && string.Equals(ContentHash.FileSha(target), ContentHash.FileSha(source), StringComparison.Ordinal);
    }

    private static bool IsManaged(string root, string sourceRelative, string targetRelative, string name, JsonObject records)
    {
        var target = Path.Combine(root, targetRelative, name);
        var source = Path.GetFullPath(Path.Combine(root, sourceRelative, name));
        if (PathOps.IsLink(target))
        {
            if (PointsAt(target, source))
            {
                return true;
            }

            // A broken link into this .ai/ folder, left behind when the repository was moved.
            var destination = LinkDestination(target);
            return destination is not null
                && !File.Exists(destination)
                && !Directory.Exists(destination)
                && destination.EndsWith(
                    Path.DirectorySeparatorChar + Path.Combine(sourceRelative, name).Replace('/', Path.DirectorySeparatorChar),
                    StringComparison.Ordinal);
        }

        if (!File.Exists(target)
            || Files(records)[$"{targetRelative}/{name}"]?.GetValue<string>() is not { } recorded)
        {
            return false;
        }

        var current = ContentHash.FileSha(target);
        return string.Equals(current, recorded, StringComparison.Ordinal)
            || (File.Exists(source) && string.Equals(current, ContentHash.FileSha(source), StringComparison.Ordinal));
    }

    private static bool PointsAt(string link, string source)
    {
        var comparison = HostPlatform.IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(LinkDestination(link), source, comparison);
    }

    /// <summary>The absolute path a link names, without following further links.</summary>
    private static string? LinkDestination(string link)
    {
        var info = Directory.Exists(link) ? (FileSystemInfo)new DirectoryInfo(link) : new FileInfo(link);
        return info.LinkTarget is { } destination
            ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination, Path.GetDirectoryName(Path.GetFullPath(link))!))
            : null;
    }

    private static string RecordPath(string root) => Path.Combine(root, ".ai", "tmp", "platform-links.json");

    private static JsonObject LoadRecords(string root) => JsonFiles.ReadObject(RecordPath(root)) ?? new JsonObject();

    private static JsonObject Files(JsonObject records)
    {
        if (records[FilesKey] is not JsonObject files)
        {
            files = new JsonObject();
            records[FilesKey] = files;
        }

        return files;
    }

    private static void SaveRecords(string root, JsonObject records)
    {
        var path = RecordPath(root);
        if (Files(records).Count > 0)
        {
            JsonFiles.Write(path, records);
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
