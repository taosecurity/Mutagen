using System.IO.Abstractions;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Starfield;
using Mutagen.Bethesda.Testing.AutoData;
using Noggog;
using Shouldly;
using Xunit;

namespace Mutagen.Bethesda.UnitTests.Plugins.Records.Starfield;

public class ConditionAtRecordEndTests
{
    // The condition is the quest's last field, so the header of the topic's group comes right after it.
    private static ModPath WriteQuest(
        IFileSystem fileSystem,
        DirectoryPath directory,
        StarfieldMod mod,
        ConditionData data)
    {
        var quest = mod.Quests.AddNew();
        var target = new QuestObjectiveTarget();
        target.Conditions.Add(new ConditionFloat { Data = data, ComparisonValue = 1 });
        var objective = new QuestObjective { Index = 10 };
        objective.Targets.Add(target);
        quest.Objectives.Add(objective);
        quest.DialogTopics.Add(new DialogTopic(mod));

        var path = new ModPath(mod.ModKey, Path.Combine(directory, mod.ModKey.FileName));
        mod.BeginWrite
            .ToPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Write();
        return path;
    }

    private static IConditionDataGetter ReadCondition(IStarfieldModGetter mod)
    {
        var quest = mod.Quests.ShouldHaveSingleItem();
        quest.DialogTopics.ShouldHaveSingleItem();
        return quest.Objectives.ShouldHaveSingleItem()
            .Targets.ShouldHaveSingleItem()
            .Conditions.ShouldHaveSingleItem()
            .Data;
    }

    private static IConditionDataGetter Import(IFileSystem fileSystem, ModPath path)
    {
        return ReadCondition(StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Mutable()
            .Construct());
    }

    private static IConditionDataGetter Overlay(IFileSystem fileSystem, ModPath path)
    {
        using var mod = StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Construct();
        return ReadCondition(mod);
    }

    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void ImportReadsCondition(IFileSystem fileSystem, DirectoryPath existingDirectory, StarfieldMod mod)
    {
        var path = WriteQuest(fileSystem, existingDirectory, mod, new GetLevelConditionData());

        Import(fileSystem, path).ShouldBeAssignableTo<IGetLevelConditionDataGetter>();
    }

    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void OverlayReadsCondition(IFileSystem fileSystem, DirectoryPath existingDirectory, StarfieldMod mod)
    {
        var path = WriteQuest(fileSystem, existingDirectory, mod, new GetLevelConditionData());

        Overlay(fileSystem, path).ShouldBeAssignableTo<IGetLevelConditionDataGetter>();
    }

    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void ImportReadsStringParameter(
        IFileSystem fileSystem, DirectoryPath existingDirectory, StarfieldMod mod, string variable)
    {
        var path = WriteQuest(fileSystem, existingDirectory, mod,
            new GetVMQuestVariableConditionData { SecondParameter = variable });

        Import(fileSystem, path).ShouldBeAssignableTo<IGetVMQuestVariableConditionDataGetter>()!
            .SecondParameter.ShouldBe(variable);
    }

    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void OverlayReadsStringParameter(
        IFileSystem fileSystem, DirectoryPath existingDirectory, StarfieldMod mod, string variable)
    {
        var path = WriteQuest(fileSystem, existingDirectory, mod,
            new GetVMQuestVariableConditionData { SecondParameter = variable });

        Overlay(fileSystem, path).ShouldBeAssignableTo<IGetVMQuestVariableConditionDataGetter>()!
            .SecondParameter.ShouldBe(variable);
    }
}
