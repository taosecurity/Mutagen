using System.IO.Abstractions;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Fallout4;
using Mutagen.Bethesda.Testing.AutoData;
using Noggog;
using Shouldly;
using Xunit;

namespace Mutagen.Bethesda.UnitTests.Plugins.Records.Fallout4;

public class NpcLevelMultTests
{
    [Theory, MutagenModAutoData(GameRelease.Fallout4)]
    public void EveryLevelMultReadsBackAsWritten(
        IFileSystem fileSystem,
        DirectoryPath existingDirectory,
        Fallout4Mod mod)
    {
        var levelMults = Enumerable.Range(0, ushort.MaxValue + 1)
            .Select(thousandths => thousandths / 1000f)
            .ToArray();
        foreach (var levelMult in levelMults)
        {
            mod.Npcs.AddNew().Level = new PcLevelMult { LevelMult = levelMult };
        }
        var path = new ModPath(mod.ModKey, Path.Combine(existingDirectory, mod.ModKey.FileName));
        mod.BeginWrite
            .ToPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Write();

        using var reimport = Fallout4Mod.Create(Fallout4Release.Fallout4)
            .FromPath(path)
            .WithFileSystem(fileSystem)
            .Construct();
        var readBack = reimport.Npcs
            .Select(npc => npc.Level.ShouldBeAssignableTo<IPcLevelMultGetter>()!.LevelMult)
            .ToArray();

        readBack.Length.ShouldBe(levelMults.Length);
        levelMults.Zip(readBack)
            .Where(x => x.First != x.Second)
            .ShouldBeEmpty();
    }
}
