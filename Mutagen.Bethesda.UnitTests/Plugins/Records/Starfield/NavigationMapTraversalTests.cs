using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Overlay;
using Mutagen.Bethesda.Plugins.Binary.Streams;
using Mutagen.Bethesda.Plugins.Binary.Translations;
using Mutagen.Bethesda.Plugins.Masters;
using Mutagen.Bethesda.Plugins.Meta;
using Mutagen.Bethesda.Starfield;
using Noggog;
using Shouldly;
using Xunit;
using static Mutagen.Bethesda.UnitTests.Plugins.Records.RawRecordBytes;

namespace Mutagen.Bethesda.UnitTests.Plugins.Records.Starfield;

public class NavigationMapTraversalTests
{
    private static readonly GameConstants Constants = GameConstants.Starfield;

    private const uint TraversalType = 0xDAF94F6D;
    private const uint FirstNavmesh = 0x801;
    private const uint SecondNavmesh = 0x802;
    private const uint ThirdNavmesh = 0x803;
    private const uint Door = 0x804;
    private const uint ParentCell = 0x805;
    private const uint PlacedObject = 0x806;
    private const uint TraversalRecord = 0x807;

    // No island data, then the pathing cell, an unknown byte and an empty list
    private static readonly byte[] Tail =
        [0, .. U32(0x11111111), .. U32(0), .. U32(ParentCell), 0, .. U32(0)];

    private static byte[] Floats(params float[] values) => values.SelectMany(BitConverter.GetBytes).ToArray();

    private static byte[] Traversal(uint cellOrObject, uint flags, uint from, uint to) =>
    [
        .. U32(TraversalType), .. U32(cellOrObject), .. U32(TraversalRecord),
        .. Floats(1, 2, 3), .. Floats(4, 5, 6), .. Floats(7, 8, 9),
        .. U32(flags), .. U32(from), .. U32(to),
    ];

    // Two navmeshes. Only the first one has traversals.
    private static byte[] MapBytes(uint thirdNavmesh = ThirdNavmesh) => Record(Constants, "NAVI",
        ("NVER", U32(1)),
        ("NVMI",
        [
            .. U32(FirstNavmesh), .. new byte[20],
            .. U32(1), .. U32(SecondNavmesh),
            .. U32(0),
            .. U32(1), .. U32(0x22222222), .. U32(Door),
            .. U32(2),
            .. Traversal(ParentCell, 4, FirstNavmesh, SecondNavmesh),
            .. Traversal(PlacedObject, 0, FirstNavmesh, thirdNavmesh),
            .. Tail,
        ]),
        ("NVMI",
        [
            .. U32(SecondNavmesh), .. new byte[20],
            .. U32(0), .. U32(0), .. U32(0), .. U32(0),
            .. Tail,
        ]),
        ("NVPP", [.. U32(0), .. U32(0)]));

    private static INavigationMeshInfoMapGetter Read(byte[] bytes, bool overlay)
    {
        var meta = Meta(Constants);
        return overlay
            ? NavigationMeshInfoMapBinaryOverlay.NavigationMeshInfoMapFactory(
                new OverlayStream(bytes, meta), new BinaryOverlayFactoryPackage(meta))
            : NavigationMeshInfoMap.CreateFromBinary(new MutagenFrame(new MutagenMemoryReadStream(bytes, meta)));
    }

    private static byte[] Write(INavigationMeshInfoMapGetter record)
    {
        var masters = new MasterReferenceCollection(TestModKey);
        var bundle = new WritingBundle(Constants)
        {
            MasterReferences = masters,
            SeparatedMasterPackage = SeparatedMasterPackage.NotSeparate(masters),
        };
        var memStream = new MemoryStream();
        using (var writer = new MutagenWriter(memStream, bundle, dispose: false))
        {
            record.WriteToBinary(writer);
        }
        return memStream.ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsTraversals(bool overlay)
    {
        var map = Read(MapBytes(), overlay);

        map.MapInfos.Count.ShouldBe(2);
        var traversals = map.MapInfos[0].Traversals;
        traversals.Count.ShouldBe(2);
        traversals[0].Type.ShouldBe(TraversalType);
        traversals[0].CellOrObject.FormKey.ID.ShouldBe(ParentCell);
        traversals[0].Traversal.FormKey.ID.ShouldBe(TraversalRecord);
        traversals[0].From.ShouldBe(new P3Float(1, 2, 3));
        traversals[0].To.ShouldBe(new P3Float(4, 5, 6));
        traversals[0].UnknownVector.ShouldBe(new P3Float(7, 8, 9));
        traversals[0].Flags.ShouldBe(4u);
        traversals[0].FromNavigationMesh.FormKey.ID.ShouldBe(FirstNavmesh);
        traversals[0].ToNavigationMesh.FormKey.ID.ShouldBe(SecondNavmesh);
        traversals[1].CellOrObject.FormKey.ID.ShouldBe(PlacedObject);
        traversals[1].Flags.ShouldBe(0u);
        traversals[1].ToNavigationMesh.FormKey.ID.ShouldBe(ThirdNavmesh);
        map.MapInfos[0].Unknown.ToArray().ShouldBe(Tail);
        map.MapInfos[1].Traversals.ShouldBeEmpty();
        map.MapInfos[1].Unknown.ToArray().ShouldBe(Tail);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnumeratesTraversalLinks(bool overlay)
    {
        var links = Read(MapBytes(), overlay).EnumerateFormLinks().Select(x => x.FormKey.ID).ToList();

        links.ShouldContain(ParentCell);
        links.ShouldContain(PlacedObject);
        links.ShouldContain(TraversalRecord);
        links.ShouldContain(ThirdNavmesh);
    }

    [Fact]
    public void RemapsTraversalLinks()
    {
        const uint renumbered = 0x903;
        var map = (NavigationMeshInfoMap)Read(MapBytes(), overlay: false);

        map.RemapLinks(new Dictionary<FormKey, FormKey>
        {
            { new FormKey(TestModKey, ThirdNavmesh), new FormKey(TestModKey, renumbered) },
        });

        Write(map).ShouldBe(MapBytes(thirdNavmesh: renumbered));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WritesTheSameBytes(bool overlay)
    {
        Write(Read(MapBytes(), overlay)).ShouldBe(MapBytes());
        Write(Read(MapBytes(), overlay).DeepCopy()).ShouldBe(MapBytes());
    }
}
