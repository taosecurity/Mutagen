using System.Buffers.Binary;
using System.IO.Abstractions;
using System.Text;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Starfield;
using Mutagen.Bethesda.Testing.AutoData;
using Noggog;
using Shouldly;
using Xunit;

namespace Mutagen.Bethesda.UnitTests.Plugins.Records.Starfield;

public class RelationshipTests
{
    private const uint RelationshipId = 0x800;

    // Made without the new class: a RELA group spliced into a written plugin
    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void RelationshipsSurviveARewrite(
        IFileSystem fileSystem,
        DirectoryPath existingDirectory,
        DirectoryPath existingRewriteDirectory,
        StarfieldMod mod)
    {
        // Leaves the first ID free for the relationship
        mod.GetNextFormKey();
        mod.Messages.AddNew();

        var path = new ModPath(mod.ModKey, Path.Combine(existingDirectory, mod.ModKey.FileName));
        mod.BeginWrite
            .ToPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Write();

        var bytes = AddRelationship(fileSystem.File.ReadAllBytes(path));
        fileSystem.File.WriteAllBytes(path, bytes);

        using var overlay = StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Construct();
        var imported = StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .ThrowIfUnknownSubrecord()
            .Mutable()
            .Construct();

        var rewritePath = new ModPath(mod.ModKey, Path.Combine(existingRewriteDirectory, mod.ModKey.FileName));
        foreach (var source in new IStarfieldModGetter[] { overlay, imported })
        {
            source.BeginWrite
                .ToPath(rewritePath)
                .WithNoLoadOrder()
                .WithFileSystem(fileSystem)
                .Write();
            fileSystem.File.ReadAllBytes(rewritePath).ShouldBe(bytes);
        }
    }

    [Theory, MutagenModAutoData(GameRelease.Starfield)]
    public void RelationshipFieldsAreReadAndWritten(
        IFileSystem fileSystem,
        DirectoryPath existingDirectory,
        StarfieldMod mod)
    {
        var parent = mod.Npcs.AddNew();
        var child = mod.Npcs.AddNew();
        var relationship = mod.Relationships.AddNew("MyRelationship");
        relationship.VirtualMachineAdapter = new VirtualMachineAdapter();
        relationship.VirtualMachineAdapter.Scripts.Add(new ScriptEntry { Name = "MyScript" });
        relationship.Components.Add(new KeywordFormComponent());
        relationship.Parent.SetTo(parent);
        relationship.Child.SetTo(child);
        relationship.Rank = Relationship.RankType.Rival;
        relationship.Flags = Relationship.Flag.Secret;
        relationship.AssociationType.SetTo(parent.FormKey);

        var path = new ModPath(mod.ModKey, Path.Combine(existingDirectory, mod.ModKey.FileName));
        mod.BeginWrite
            .ToPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Write();

        using var overlay = StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .Construct();
        var imported = StarfieldMod.Create(StarfieldRelease.Starfield)
            .FromPath(path)
            .WithNoLoadOrder()
            .WithFileSystem(fileSystem)
            .ThrowIfUnknownSubrecord()
            .Mutable()
            .Construct();

        foreach (var source in new IStarfieldModGetter[] { overlay, imported })
        {
            var read = source.Relationships.Single();
            read.EditorID.ShouldBe("MyRelationship");
            read.VirtualMachineAdapter.ShouldNotBeNull().Scripts.Single().Name.ShouldBe("MyScript");
            read.Components.Single().ShouldBeAssignableTo<IKeywordFormComponentGetter>();
            read.Parent.FormKey.ShouldBe(parent.FormKey);
            read.Child.FormKey.ShouldBe(child.FormKey);
            read.Rank.ShouldBe(Relationship.RankType.Rival);
            read.Flags.ShouldBe(Relationship.Flag.Secret);
            read.AssociationType.FormKey.ShouldBe(parent.FormKey);
            read.EnumerateFormLinks().Select(x => x.FormKey).ShouldContain(child.FormKey);
        }
    }

    // A RELA group at the end of the file, and the header record count grown to match
    private static byte[] AddRelationship(byte[] original)
    {
        var data = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0), 0x810); // parent
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), 0x811); // child
        data[8] = 5; // rank: Rival
        data[9] = 0xAA; // two bytes xEdit calls unused
        data[10] = 0xBB;
        data[11] = 0x81; // Secret, and a bit with no name
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(12), 0x812); // association type

        var fields = Field("EDID", Encoding.ASCII.GetBytes("MyRelationship\0"))
            .Concat(Field("DATA", data))
            .ToArray();
        var version = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(IndexOf(original, "MESG", 1) + 20));
        var record = new byte[24];
        Encoding.ASCII.GetBytes("RELA").CopyTo(record, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(4), (uint)fields.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(12), RelationshipId);
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(20), version);

        var group = new byte[24];
        Encoding.ASCII.GetBytes("GRUP").CopyTo(group, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(group.AsSpan(4), (uint)(group.Length + record.Length + fields.Length));
        Encoding.ASCII.GetBytes("RELA").CopyTo(group, 8);

        var ret = original.Concat(group).Concat(record).Concat(fields).ToArray();
        var countAt = IndexOf(ret, "HEDR", 0) + 6 + 4;
        var count = BinaryPrimitives.ReadUInt32LittleEndian(ret.AsSpan(countAt));
        BinaryPrimitives.WriteUInt32LittleEndian(ret.AsSpan(countAt), count + 2);
        return ret;
    }

    private static byte[] Field(string type, byte[] content)
    {
        var ret = new byte[6 + content.Length];
        Encoding.ASCII.GetBytes(type).CopyTo(ret, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(ret.AsSpan(4), (ushort)content.Length);
        content.CopyTo(ret, 6);
        return ret;
    }

    // The nth place (from 0) a four letter name shows up: the first MESG is the group label
    private static int IndexOf(byte[] bytes, string name, int nth)
    {
        var search = Encoding.ASCII.GetBytes(name);
        var at = bytes.AsSpan().IndexOf(search);
        for (var i = 0; i < nth; i++)
        {
            at += 1 + bytes.AsSpan(at + 1).IndexOf(search);
        }

        return at;
    }
}
