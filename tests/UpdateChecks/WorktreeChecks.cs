using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SourceGit.Models;
using VM = SourceGit.ViewModels;

internal static class WorktreeChecks
{
    public static async Task RunAsync()
    {
        var originalGit = SourceGit.Native.OS.GitExecutable;
        var root = Path.Combine(Path.GetTempPath(), "SourceGit.WorktreeChecks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            SourceGit.Native.OS.GitExecutable = "git";
            var repository = Path.Combine(root, "server");
            var client = Path.Combine(root, "client");
            await Init(repository);
            await Init(client);
            await Git(repository, "-c", "protocol.file.allow=always", "submodule", "add", client, "Client");
            await Git(repository, "commit", "-am", "Add client");
            client = Path.Combine(repository, "Client");
            var head = await Git(repository, "rev-parse", "HEAD");
            var clientHead = await Git(client, "rev-parse", "HEAD");
            var currentBranch = await Git(repository, "branch", "--show-current");

            var magic = Path.Combine(root, "Magic folder 마법고");
            await Git(repository, "worktree", "add", "-b", "magic-2026", magic);
            await Git(client, "worktree", "add", "-b", "magic-2026", Path.Combine(magic, "Client"));
            var live = Path.Combine(root, "live folder");
            await Git(repository, "worktree", "add", "-b", "live", live);
            File.WriteAllText(Path.Combine(live, "tracked.txt"), "modified live worktree");
            File.WriteAllText(Path.Combine(live, "untracked.txt"), "keep live file");
            File.WriteAllText(Path.Combine(repository, "tracked.txt"), "modified main worktree");
            File.WriteAllText(Path.Combine(repository, "untracked.txt"), "keep main file");
            var locked = Path.Combine(root, "locked missing");
            await Git(repository, "worktree", "add", "--lock", "-b", "locked", locked);
            DeleteFixture(root, magic);
            DeleteFixture(root, locked);

            var branches = await new SourceGit.Commands.QueryBranches(repository).GetResultAsync();
            Check(string.IsNullOrEmpty(branches.Single(b => b.Name == "magic-2026").WorktreePath), "Refreshing branches releases a deleted worktree immediately, without waiting for Git GC.");
            var clientBranches = await new SourceGit.Commands.QueryBranches(client).GetResultAsync();
            Check(string.IsNullOrEmpty(clientBranches.Single(b => b.Name == "magic-2026").WorktreePath), "The independently registered Client worktree is also cleaned when its repository is refreshed.");
            Check(await Git(repository, "rev-parse", "magic-2026") == head && await Git(client, "rev-parse", "magic-2026") == clientHead, "Pruning retains both branch commits.");
            var worktrees = await new SourceGit.Commands.Worktree(repository).ReadAllAsync();
            Check(worktrees.Count == 3 && worktrees.Any(w => w.IsLocked && w.Branch == "refs/heads/locked") && worktrees.Any(w => w.FullPath == live.Replace('\\', '/')), "Live and locked missing worktrees remain registered; spaces and Unicode paths are decoded.");
            Check(File.ReadAllText(Path.Combine(live, "tracked.txt")) == "modified live worktree" && File.Exists(Path.Combine(live, "untracked.txt")) &&
                File.ReadAllText(Path.Combine(repository, "tracked.txt")) == "modified main worktree" && File.Exists(Path.Combine(repository, "untracked.txt")) &&
                await Git(repository, "branch", "--show-current") == currentBranch, "Automatic cleanup preserves dirty files, untracked files and the selected branch.");
            File.WriteAllText(Path.Combine(repository, "tracked.txt"), "fixture");

            var worktreeCommand = new SourceGit.Commands.Worktree(repository) { RaiseError = false };
            var liveBranch = new SourceGit.Commands.Branch(repository, "live") { RaiseError = false };
            var liveWorktree = await worktreeCommand.FindLinkedForBranchAsync("refs/heads/live");
            Check(liveWorktree?.FullPath == live.Replace('\\', '/'), "Find the linked worktree to confirm its path before deleting.");
            Check(await worktreeCommand.FindLinkedForBranchAsync($"refs/heads/{currentBranch}") == null &&
                await new SourceGit.Commands.Worktree(live).FindLinkedForBranchAsync("refs/heads/live") == null, "Never offer to remove the main or current worktree.");
            Check(!await liveBranch.DeleteLocalAsync(false), "Git blocks deletion while the branch is still checked out.");
            Check(!await worktreeCommand.RemoveAsync(liveWorktree, false) && File.Exists(Path.Combine(live, "untracked.txt")), "Normal removal protects uncommitted changes.");
            await Git(live, "switch", "-c", "changed-during-confirmation");
            Check(!await worktreeCommand.RemoveAsync(liveWorktree, true) && Directory.Exists(live), "A stale confirmation cannot delete a worktree now used by another branch.");
            await Git(live, "switch", "live");
            Check(await worktreeCommand.RemoveAsync(liveWorktree, true) && !Directory.Exists(live) && await liveBranch.DeleteLocalAsync(false), "Explicitly forced removal releases the dirty worktree before deleting its branch.");

            var clean = Path.Combine(root, "clean folder 삭제");
            await Git(repository, "worktree", "add", "-b", "clean", clean);
            var cleanWorktree = await worktreeCommand.FindLinkedForBranchAsync("refs/heads/clean");
            Check(await worktreeCommand.RemoveAsync(cleanWorktree, false) && !Directory.Exists(clean) &&
                await new SourceGit.Commands.Branch(repository, "clean") { RaiseError = false }.DeleteLocalAsync(false), "A clean worktree and its branch can both be removed without force.");

            var checkout = Path.Combine(root, "checkout missing");
            await Git(repository, "worktree", "add", "-b", "checkout-missing", checkout);
            DeleteFixture(root, checkout);
            Check(await new SourceGit.Commands.Checkout(repository) { RaiseError = false }.BranchAsync("checkout-missing", false), "Checkout repairs a newly deleted registration without requiring a preceding refresh.");
            Check(await new SourceGit.Commands.Checkout(repository) { RaiseError = false }.BranchAsync(currentBranch, false), "Return to the fixture branch.");

            var deletion = Path.Combine(root, "delete missing");
            await Git(repository, "worktree", "add", "-b", "delete-missing", deletion);
            DeleteFixture(root, deletion);
            Check(await new SourceGit.Commands.Branch(repository, "delete-missing") { RaiseError = false }.DeleteLocalAsync(false), "Deleting a merged branch is no longer blocked by a missing worktree.");

            var oldPath = Path.Combine(root, "reuse old");
            var newPath = Path.Combine(root, "reuse new");
            await Git(repository, "worktree", "add", "-b", "reuse", oldPath);
            DeleteFixture(root, oldPath);
            Check(await new SourceGit.Commands.Worktree(repository) { RaiseError = false }.AddWithLocalBranchAsync(newPath, "reuse"), "The same branch can be opened as a worktree at a new location.");

            var detached = Path.Combine(root, "detached missing");
            var deferred = Path.Combine(root, "deferred missing");
            await Git(repository, "worktree", "add", "--detach", detached);
            await Git(repository, "worktree", "add", "-b", "deferred", deferred);
            DeleteFixture(root, detached);
            DeleteFixture(root, deferred);
            worktrees = await new SourceGit.Commands.Worktree(repository).ReadAllAsync();
            Check(worktrees.Any(w => w.IsDetached && w.IsPrunable) && worktrees.Any(w => w.Branch == "refs/heads/deferred"), "If any candidate is unsafe, defer the batch rather than pruning detached commits.");
            await Git(repository, "worktree", "lock", detached);
            worktrees = await new SourceGit.Commands.Worktree(repository).ReadAllAsync();
            Check(!worktrees.Any(w => w.Branch == "refs/heads/deferred") && worktrees.Any(w => w.IsLocked && w.IsDetached), "A locked detached worktree is preserved while other safe stale registrations are pruned.");

            var incomplete = Path.Combine(root, "existing without git file");
            await Git(repository, "worktree", "add", "-b", "incomplete", incomplete);
            File.Delete(Path.Combine(incomplete, ".git"));
            worktrees = await new SourceGit.Commands.Worktree(repository).ReadAllAsync();
            Check(worktrees.Any(w => w.Branch == "refs/heads/incomplete") && File.ReadAllText(Path.Combine(incomplete, "tracked.txt")) == "fixture", "An existing folder with missing Git linkage must remain untouched.");
        }
        finally
        {
            SourceGit.Native.OS.GitExecutable = originalGit;
            DeleteFixture(root, root);
        }
        Console.WriteLine("Worktree checks passed: stale server/Client registrations, direct checkout/delete/add, branch/file preservation, locked and detached worktrees, spaces/Unicode and incomplete folders.");
    }

    public static async Task CheckRemovalAndTabsAsync(VM.Launcher launcher, string root)
    {
        var repository = Path.Combine(root, "batch-main");
        var first = Path.Combine(root, "batch one");
        var second = Path.Combine(root, "batch two");
        await Init(repository);
        await Git(repository, "worktree", "add", "-b", "one", first);
        await Git(repository, "worktree", "add", "-b", "two", second);
        var head = await Git(repository, "rev-parse", "HEAD");
        var worktrees = VM.Worktree.Build(repository, await new SourceGit.Commands.Worktree(repository).ReadAllAsync());
        var one = worktrees.Single(w => w.Name == "one");
        var two = worktrees.Single(w => w.Name == "two");
        var repo = new VM.Repository(false, repository, Path.Combine(repository, ".git"));

        launcher.AddNewTab();
        launcher.OpenRepositoryInTab(one.FullPath, null);
        var stalePage = launcher.ActivePage;
        Check(stalePage.Data is VM.Repository { IsMissingWorktree: false }, "Open a live linked worktree in a tab.");
        launcher.AddNewTab();
        var otherPage = launcher.ActivePage;

        File.WriteAllText(Path.Combine(second, "tracked.txt"), "keep");
        var removal = new VM.RemoveWorktree(repo, [one, two]);
        Check(!await removal.Sure() && removal.Targets.SequenceEqual([two]), "A partial failure leaves only the remaining targets in the confirmation.");
        Check(!Directory.Exists(first) && File.ReadAllText(Path.Combine(second, "tracked.txt")) == "keep", "Normal batch removal protects a dirty worktree.");
        var otherNotifications = otherPage.Notifications.Count;
        launcher.ActivePage = stalePage;
        Notification.Send(one.FullPath, "late worktree error", true);
        launcher.ActivePage = otherPage;
        Notification.Send(one.FullPath, "another late worktree error", true);
        launcher.ActivePage = stalePage;
        Check(stalePage.Data is VM.Welcome, "The missing worktree tab must return to the repository list.");
        Check(stalePage.Notifications.Count == 1, $"The missing worktree must report once. Messages: {string.Join(" | ", stalePage.Notifications.Select(n => n.Message))}");
        Check(otherPage.Notifications.Count == otherNotifications, "Late worktree errors must not move to the active tab.");
        Check(!launcher.ActiveWorkspace.Repositories.Contains(one.FullPath), "The workspace must forget the deleted worktree.");

        await Git(second, "restore", "tracked.txt");
        Check(await removal.Sure() && removal.Targets.Count == 0 && !Directory.Exists(second), "Retry removes the remaining target.");
        Check(await Git(repository, "rev-parse", "one") == head && await Git(repository, "rev-parse", "two") == head, "Batch removal retains both branch refs and commits.");
        Notification.Send(repository.Replace('\\', '/'), "unrelated error", true);
        Check(stalePage.Notifications.Count == 2, "Errors for other repositories are still shown.");
        Console.WriteLine("Batch worktree removal, partial retry, branch preservation and stale-tab notification checks passed.");
    }

    private static async Task Init(string repository)
    {
        Directory.CreateDirectory(repository);
        await Git(repository, "init");
        await Git(repository, "config", "user.name", "Fixture");
        await Git(repository, "config", "user.email", "fixture@example.test");
        File.WriteAllText(Path.Combine(repository, "tracked.txt"), "fixture");
        await Git(repository, "add", ".");
        await Git(repository, "commit", "-m", "Fixture");
    }

    private static async Task<string> Git(string repository, params string[] arguments)
    {
        var result = await GitQuery.ReadAsync(repository, arguments);
        Check(result.ExitCode == 0, result.Error);
        return result.Output.Trim();
    }

    internal static void DeleteFixture(string root, string path)
    {
        var absolute = Path.GetFullPath(path);
        var absoluteRoot = Path.GetFullPath(root);
        Check(absolute == absoluteRoot || absolute.StartsWith(absoluteRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal), "Delete only this test's temporary fixture.");
        if (!Directory.Exists(absolute))
            return;
        foreach (var file in Directory.EnumerateFiles(absolute, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(absolute, true);
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
