// File: tests/AiWorkspaceManager.Core.Workspace.Tests/MixedClientFolderTests.cs
// Traces: none — legacy mode, this slice declares no acceptance criteria.
//
// A client folder that holds its owner's files gets one link per item; the owner's files are never touched.

using System.Diagnostics;
using System.Text.Json.Nodes;
using AiWorkspaceManager.Core.Workspace;
using AiWorkspaceManager.TestUtilities;

namespace AiWorkspaceManager.Core.Workspace.Tests;

[TestClass]
public sealed class MixedClientFolderTests
{
    private const string OwnSkill = ".claude/skills/icma-report/SKILL.md";

    private static (TempDirectory Temp, WorkspacePaths Paths) Project(params string[] clients)
    {
        var temp = new TempDirectory();
        temp.Write("project/.ai/skills/architect/SKILL.md", "architect\n");
        temp.Write("project/.ai/skills/review/SKILL.md", "review\n");
        temp.Write("project/.ai/agents/lead.md", "lead\n");
        temp.Write("project/.ai/agents/tester.md", "tester\n");
        temp.Write("project/" + OwnSkill, "mine\n");
        temp.Write("project/.claude/agents/own.md", "own\n");
        var manifest = new JsonObject
        {
            ["version"] = 1,
            ["sources"] = JsonNode.Parse("{\"template\":{\"repo\":\"I-Synergy/AI\",\"ref\":\"local\"}}"),
            ["clients"] = new JsonArray(clients.Select(client => (JsonNode)client).ToArray()),
        };
        temp.Write("project/.ai/ai.json", manifest.ToJsonString());
        return (temp, new WorkspacePaths(Path.Combine(temp.Root, "project")));
    }

    private static MirrorReport Sync(WorkspacePaths paths, bool dryRun = false) =>
        new PlatformMirrorService(paths).Sync(ManifestDocument.Load(paths.ManifestPath)!, dryRun);

    private static string At(WorkspacePaths paths, string relative) => Path.Combine(paths.Root, relative);

    private static string Text(WorkspacePaths paths, string relative) => File.ReadAllText(At(paths, relative));

    private static void SetClients(WorkspacePaths paths, params string[] clients)
    {
        var manifest = ManifestDocument.Load(paths.ManifestPath)!;
        manifest.Set("clients", new JsonArray(clients.Select(client => (JsonNode)client).ToArray()));
        manifest.Save();
    }

    private static string Gitignore(WorkspacePaths paths) =>
        new WorkspaceSetupService(new WorkspaceQueries(paths, new GitSourceFetcher(paths, offline: true), offline: true))
            .EnsureGitignore();

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_LinksEachItemNextToTheOwnersFiles()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;

        var report = Sync(paths);

        Assert.IsEmpty(report.Conflicts);
        Assert.IsFalse(PathOps.IsLink(At(paths, ".claude/skills")));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/skills/architect")));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/skills/review")));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/agents/lead.md")));
        Assert.AreEqual("architect\n", Text(paths, ".claude/skills/architect/SKILL.md"));
        Assert.AreEqual("lead\n", Text(paths, ".claude/agents/lead.md"));
        Assert.AreEqual("mine\n", Text(paths, OwnSkill));
        Assert.AreEqual("own\n", Text(paths, ".claude/agents/own.md"));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_LetsTheOwnersItemWinAndReportsOnlyThatItem()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        temp.Write("project/.claude/skills/review/SKILL.md", "my review\n");
        temp.Write("project/.claude/agents/lead.md", "my lead\n");

        var report = Sync(paths);

        CollectionAssert.AreEquivalent(
            new[] { ".claude/skills/review", ".claude/agents/lead.md" },
            report.Conflicts.ToArray());
        Assert.AreEqual("my review\n", Text(paths, ".claude/skills/review/SKILL.md"));
        Assert.AreEqual("my lead\n", Text(paths, ".claude/agents/lead.md"));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/skills/architect")));
        Assert.IsFalse(report.Lines.Any(line => line.Contains("move real files", StringComparison.Ordinal)));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_ChangesNothingTheSecondTime()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        _ = Sync(paths);
        _ = Gitignore(paths);

        var report = Sync(paths);

        Assert.AreEqual(0, report.Changed);
        Assert.AreEqual("kept", Gitignore(paths));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_DryRunListsEachItemAndWritesNothing()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;

        var report = Sync(paths, dryRun: true);

        CollectionAssert.Contains(
            report.Lines.ToArray(),
            "  WOULD CREATE .claude/skills/architect -> .ai/skills/architect");
        CollectionAssert.Contains(
            report.Lines.ToArray(),
            "  WOULD CREATE .claude/agents/lead.md -> .ai/agents/lead.md");
        Assert.IsFalse(PathOps.ExistsOrLink(At(paths, ".claude/skills/architect")));
        Assert.IsFalse(PathOps.ExistsOrLink(At(paths, ".claude/agents/lead.md")));
        Assert.IsFalse(Directory.Exists(At(paths, ".ai/tmp")));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_RemovesTheBrokenLinksOfRemovedItemsAndKeepsTheOwnersLinks()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        _ = Sync(paths);
        temp.Write("project/elsewhere/SKILL.md", "elsewhere\n");
        Assert.IsTrue(Materializer.CreateLink(At(paths, ".claude/skills/mine-elsewhere"), At(paths, "elsewhere")));
        // An alias into .ai/ under another name is the owner's as well.
        Assert.IsTrue(Materializer.CreateLink(At(paths, ".claude/skills/alias"), At(paths, ".ai/skills/architect")));
        Directory.Delete(At(paths, ".ai/skills/review"), recursive: true);
        File.Delete(At(paths, ".ai/agents/tester.md"));

        _ = Sync(paths);

        Assert.IsFalse(PathOps.ExistsOrLink(At(paths, ".claude/skills/review")));
        Assert.IsFalse(PathOps.ExistsOrLink(At(paths, ".claude/agents/tester.md")));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/skills/mine-elsewhere")));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/skills/alias")));
        Assert.IsTrue(PathOps.IsLink(At(paths, ".claude/skills/architect")));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_RemovesOnlyTheManagersLinksOfADisabledClient()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        _ = Sync(paths);
        SetClients(paths);

        _ = Sync(paths);

        Assert.IsFalse(PathOps.ExistsOrLink(At(paths, ".claude/skills/architect")));
        Assert.IsFalse(PathOps.ExistsOrLink(At(paths, ".claude/agents/lead.md")));
        Assert.AreEqual("mine\n", Text(paths, OwnSkill));
        Assert.AreEqual("own\n", Text(paths, ".claude/agents/own.md"));
        Assert.AreEqual("architect\n", Text(paths, ".ai/skills/architect/SKILL.md"));
        Assert.AreEqual("lead\n", Text(paths, ".ai/agents/lead.md"));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Sync_TracksAFileItemThatCouldOnlyBeCopied()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        var service = new PlatformMirrorService(paths, (target, source) =>
        {
            File.Copy(source, target);
            return true;
        });
        MirrorReport Run() => service.Sync(ManifestDocument.Load(paths.ManifestPath)!);
        _ = Run();
        Assert.AreEqual(0, Run().Changed);

        temp.Write("project/.ai/agents/lead.md", "lead v2\n");
        _ = Run();
        Assert.AreEqual("lead v2\n", Text(paths, ".claude/agents/lead.md"));

        // Edited by the owner: from here on it is theirs.
        temp.Write("project/.claude/agents/tester.md", "my tester\n");
        var report = Run();
        CollectionAssert.Contains(report.Conflicts.ToArray(), ".claude/agents/tester.md");

        File.Delete(At(paths, ".ai/agents/lead.md"));
        File.Delete(At(paths, ".ai/agents/tester.md"));
        _ = Run();
        Assert.IsFalse(File.Exists(At(paths, ".claude/agents/lead.md")));
        Assert.AreEqual("my tester\n", Text(paths, ".claude/agents/tester.md"));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Gitignore_ListsOnlyTheLinkedItemsAndReplacesTheManagersFolderLine()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        temp.Write(
            "project/.gitignore",
            "data/\n\n# AI Workspace Manager: resolver cache and platform links\n.claude/skills/\n.claude/agents/\n");
        _ = Sync(paths);

        Assert.AreEqual("updated", Gitignore(paths));
        var lines = Text(paths, ".gitignore").Split('\n');

        CollectionAssert.DoesNotContain(lines, ".claude/skills/");
        CollectionAssert.DoesNotContain(lines, ".claude/agents/");
        CollectionAssert.DoesNotContain(lines, ".claude/skills/icma-report");
        CollectionAssert.Contains(lines, ".claude/skills/architect");
        CollectionAssert.Contains(lines, ".claude/agents/lead.md");
        CollectionAssert.Contains(lines, "data/");

        SetClients(paths);
        _ = Sync(paths);
        _ = Gitignore(paths);

        var text = Text(paths, ".gitignore");
        Assert.DoesNotContain(".claude/skills", text);
        Assert.DoesNotContain("end of linked items", text);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Gitignore_KeepsAFolderLineTheOwnerWrote()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        temp.Write("project/.gitignore", ".claude/skills/\n");
        _ = Sync(paths);

        _ = Gitignore(paths);

        CollectionAssert.Contains(Text(paths, ".gitignore").Split('\n'), ".claude/skills/");
    }

    [TestMethod]
    [TestCategory("Integration")]
    public void GitStatus_HidesTheLinksAndShowsTheOwnersNewFile()
    {
        var (temp, paths) = Project("claude");
        using var scope = temp;
        _ = Git(paths, "init", "-q");
        _ = Sync(paths);
        _ = Gitignore(paths);
        temp.Write("project/.claude/skills/icma-report/new.md", "new\n");

        var status = Git(paths, "status", "--porcelain", "--untracked-files=all", "--", ".claude");

        Assert.Contains(".claude/skills/icma-report/new.md", status);
        Assert.DoesNotContain("architect", status);
        Assert.DoesNotContain("lead.md", status);
    }

    private static string Git(WorkspacePaths paths, params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = paths.Root, RedirectStandardOutput = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode);
        return output;
    }
}
