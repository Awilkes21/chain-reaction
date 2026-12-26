using System.Text.Json.Nodes;

namespace Circuit.Tests;

public sealed class RecoveryTests : IDisposable
{
    readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("ChainReaction-recovery-");
    string PathName => Path.Combine(directory.FullName, "save.json");
    public void Dispose() => directory.Delete(recursive: true);

    static string Snapshot(uint seed) => Saves.Encode(new Run(seed, Difficulty.Standard));

    [Fact]
    public void MissingIsDifferentFromDamageAndInaccessibleStorage()
    {
        Assert.Equal(SaveSource.Missing, Recovery.Load(PathName).Source);
        File.WriteAllText(PathName, "{");
        Assert.Equal(SaveSource.Damaged, Recovery.Load(PathName).Source);
        using var held = File.Open(PathName, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(SaveSource.Unavailable, Recovery.Load(PathName).Source);
        Assert.Throws<IOException>(() => Recovery.Store(Snapshot(3), PathName));
        Assert.Equal(1, held.Length);
    }

    [Fact]
    public void RotatesOnlyThePriorCompleteDocumentIncludingReplays()
    {
        var game = new Run(91);
        var reel = new Works.ShotReel();
        reel.Capture(Saves.Encode(game), 0, null, game.Fire(0));
        var save = reel.Encode(game);
        Recovery.Store(Snapshot(90), PathName);
        Recovery.Store(save, PathName);
        Recovery.Store(Snapshot(92), PathName);
        Assert.Equal(SaveSource.Primary, Recovery.Load(PathName).Source);
        Assert.Equal(92u, Recovery.Load(PathName).Run!.S.Seed);
        Assert.Equal(save, File.ReadAllText(PathName + ".bak"));
        Assert.Empty(directory.GetFiles("*.tmp"));
        File.Delete(PathName);
        var restored = Recovery.Load(PathName);
        Assert.Equal(SaveSource.Backup, restored.Source);
        var replay = new Works.ShotReel();
        Assert.True(replay.Restore(restored.Document!, restored.Run!));
        Assert.Equal(reel.Peak!.Result.Score, replay.Peak!.Result.Score);
        Recovery.Store(Snapshot(93), PathName);
        Assert.Equal(save, File.ReadAllText(PathName + ".bak"));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"Version\":5000}")]
    [InlineData("{\"Rack\":null}")]
    public void PreservesRejectedDocumentAndKeepsBackupAfterRecovery(string bad)
    {
        Recovery.Store(Snapshot(30), PathName);
        Recovery.Store(Snapshot(31), PathName);
        File.WriteAllText(PathName, bad);
        var rescued = Recovery.Load(PathName);
        Assert.Equal(SaveSource.Backup, rescued.Source);
        Assert.Equal(30u, rescued.Run!.S.Seed);
        Assert.Equal(bad, File.ReadAllText(PathName));
        Recovery.Store(Snapshot(32), PathName);
        Assert.Equal(Snapshot(30), File.ReadAllText(PathName + ".bak"));
        Assert.Equal(bad, File.ReadAllText(PathName + ".rejected"));
        Assert.Equal(32u, Recovery.Load(PathName).Run!.S.Seed);
    }

    [Fact]
    public void RejectsOversizeAndMalformedUtf8()
    {
        using (var stream = File.Create(PathName)) stream.SetLength(4 * 1024 * 1024 + 1);
        Assert.Equal(SaveSource.Damaged, Recovery.Load(PathName).Source);
        File.WriteAllBytes(PathName, [0xFF, 0xFF, 0xFF]);
        Assert.Equal(SaveSource.Damaged, Recovery.Load(PathName).Source);
    }

    [Fact]
    public void ARejectedWriteCannotDisplaceEitherGeneration()
    {
        Recovery.Store(Snapshot(1), PathName);
        Recovery.Store(Snapshot(2), PathName);
        var invalid = JsonNode.Parse(Snapshot(3))!;
        invalid["Cash"] = -1;
        Assert.Throws<InvalidDataException>(() => Recovery.Store(invalid.ToJsonString(), PathName));
        Assert.Equal(Snapshot(1), File.ReadAllText(PathName + ".bak"));
        Assert.Equal(Snapshot(2), File.ReadAllText(PathName));
        Assert.Empty(directory.GetFiles("*.tmp"));
    }

    [Fact]
    public void BlockedBackupLeavesPrimaryIntact()
    {
        Recovery.Store(Snapshot(4), PathName);
        Directory.CreateDirectory(PathName + ".bak");
        var ex = Record.Exception(() => Recovery.Store(Snapshot(5), PathName));
        Assert.True(ex is UnauthorizedAccessException or IOException);
        Assert.Equal(Snapshot(4), File.ReadAllText(PathName));
        Assert.Empty(directory.GetFiles("*.tmp"));
    }
}
