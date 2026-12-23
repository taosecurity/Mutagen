using System.IO.Abstractions;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using Mutagen.Bethesda.Testing.AutoData;
using Noggog;
using Shouldly;
using Xunit;

namespace Mutagen.Bethesda.UnitTests.Plugins.Records.Starfield;

public class NpcLevelMultTests
{
    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void EveryLevelMultReadsBackAsWritten(
        IFileSystem fileSystem,
        DirectoryPath existingDirectory,
        StarfieldMod mod)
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

        using var reimport = StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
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
