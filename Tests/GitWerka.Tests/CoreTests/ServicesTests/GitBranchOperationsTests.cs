namespace GitWerka.Tests.CoreTests.ServicesTests;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GitWerka.Core.Domain.Services;
using LibGit2Sharp;
using Xunit;

public class GitBranchOperationsTests : IDisposable
{
    private readonly string _testDirectory;
    private readonly GitService _gitService;

    public GitBranchOperationsTests()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "GitWerkaBranchOpsTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
        _gitService = new GitService();
    }

    [Fact]
    public async Task CheckoutBranchAsync_RemoteBranch_CreatesLocalTrackingBranchAndChecksOut()
    {
        string bareRemotePath = Path.Combine(_testDirectory, "remote.git");
        Repository.Init(bareRemotePath, isBare: true);

        string seedRepoPath = Path.Combine(_testDirectory, "seed");
        Repository.Clone(bareRemotePath, seedRepoPath);

        using (Repository seedRepo = new(seedRepoPath))
        {
            await File.WriteAllTextAsync(Path.Combine(seedRepoPath, "readme.txt"), "initial");
            Commands.Stage(seedRepo, "readme.txt");
            Signature sig = new("Tester", "tester@example.com", DateTimeOffset.Now);
            seedRepo.Commit("Initial commit", sig, sig);

            Remote origin = seedRepo.Network.Remotes["origin"];
            seedRepo.Network.Push(origin, seedRepo.Head.CanonicalName);

            Branch remoteFeature = seedRepo.CreateBranch("feature/remote-only");
            Commands.Checkout(seedRepo, remoteFeature);
            await File.WriteAllTextAsync(Path.Combine(seedRepoPath, "feature.txt"), "feature content");
            Commands.Stage(seedRepo, "feature.txt");
            seedRepo.Commit("Add feature", sig, sig);
            seedRepo.Network.Push(origin, remoteFeature.CanonicalName);
        }

        string localRepoPath = Path.Combine(_testDirectory, "local");
        Repository.Clone(bareRemotePath, localRepoPath);

        await _gitService.CheckoutBranchAsync(localRepoPath, "origin/feature/remote-only");

        using Repository localRepo = new(localRepoPath);
        Assert.False(localRepo.Info.IsHeadDetached);
        Assert.Equal("feature/remote-only", localRepo.Head.FriendlyName);
        Assert.NotNull(localRepo.Head.TrackedBranch);
        Assert.Equal("origin/feature/remote-only", localRepo.Head.TrackedBranch.FriendlyName);
        Assert.True(File.Exists(Path.Combine(localRepoPath, "feature.txt")));
    }

    [Fact]
    public async Task CheckoutBranchAsync_RemoteBranchWhenLocalExistsWithoutTracking_SwitchesAndAttachesTracking()
    {
        string bareRemotePath = Path.Combine(_testDirectory, "remote2.git");
        Repository.Init(bareRemotePath, isBare: true);

        string seedRepoPath = Path.Combine(_testDirectory, "seed2");
        Repository.Clone(bareRemotePath, seedRepoPath);

        using (Repository seedRepo = new(seedRepoPath))
        {
            await File.WriteAllTextAsync(Path.Combine(seedRepoPath, "readme.txt"), "initial");
            Commands.Stage(seedRepo, "readme.txt");
            Signature sig = new("Tester", "tester@example.com", DateTimeOffset.Now);
            seedRepo.Commit("Initial commit", sig, sig);

            Remote origin = seedRepo.Network.Remotes["origin"];
            seedRepo.Network.Push(origin, seedRepo.Head.CanonicalName);

            Branch feature = seedRepo.CreateBranch("develop");
            seedRepo.Network.Push(origin, feature.CanonicalName);
        }

        string localRepoPath = Path.Combine(_testDirectory, "local2");
        Repository.Clone(bareRemotePath, localRepoPath);

        using (Repository localRepo = new(localRepoPath))
        {
            localRepo.CreateBranch("develop");
        }

        await _gitService.CheckoutBranchAsync(localRepoPath, "origin/develop");

        using Repository verifiedRepo = new(localRepoPath);
        Assert.False(verifiedRepo.Info.IsHeadDetached);
        Assert.Equal("develop", verifiedRepo.Head.FriendlyName);
        Assert.NotNull(verifiedRepo.Head.TrackedBranch);
        Assert.Equal("origin/develop", verifiedRepo.Head.TrackedBranch.FriendlyName);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDirectory))
        {
            try
            {
                DeleteDirectoryReadOnlySafe(_testDirectory);
            }
            catch
            {
            }
        }
    }

    private static void DeleteDirectoryReadOnlySafe(string targetDir)
    {
        foreach (string file in Directory.GetFiles(targetDir))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }

        foreach (string dir in Directory.GetDirectories(targetDir))
        {
            DeleteDirectoryReadOnlySafe(dir);
        }

        Directory.Delete(targetDir, false);
    }
}
