using System.Numerics;
using System.Text;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Door positions (#1619): a <c>.doortbl</c> row joined to the scene entry whose instance number is its id,
/// through the field's <c>.layout</c> and its prefabs (docs/findings/field-door-positions-static.md). Made-up bytes only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class DoorPlacesTests
{
    private const int Root = 0x20;

    // A scene: header, the root transform at 0x20 (with its entry count and offset), prefab references, then entries.
    internal static byte[] Scene((string Name, Vector3 At, bool Turned)[] prefabs,
        params (int Kind, int Instance, Vector3 At)[] entries)
    {
        var prefabsAt = Root + 0x50;
        var entriesAt = prefabsAt + (prefabs.Length * LayoutScene.PrefabSize);
        var bytes = new byte[entriesAt + (entries.Length * LayoutScene.EntrySize)];
        "HnXx"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(1).CopyTo(bytes, 0x10);
        BitConverter.GetBytes(Root).CopyTo(bytes, 0x14);
        BitConverter.GetBytes(prefabs.Length).CopyTo(bytes, 0x18);
        BitConverter.GetBytes(prefabsAt).CopyTo(bytes, 0x1c);
        Transform(bytes, Root, Vector3.Zero, turned: false);
        BitConverter.GetBytes(entries.Length).CopyTo(bytes, Root + 0x48);
        BitConverter.GetBytes(entriesAt).CopyTo(bytes, Root + 0x4c);
        for (var i = 0; i < prefabs.Length; i++)
        {
            var at = prefabsAt + (i * LayoutScene.PrefabSize);
            Encoding.ASCII.GetBytes(prefabs[i].Name).CopyTo(bytes, at);
            Transform(bytes, at + 0x40, prefabs[i].At, prefabs[i].Turned);
        }
        for (var i = 0; i < entries.Length; i++)
        {
            var at = entriesAt + (i * LayoutScene.EntrySize);
            Encoding.ASCII.GetBytes("obj").CopyTo(bytes, at);
            Encoding.ASCII.GetBytes("reserve").CopyTo(bytes, at + 8);
            BitConverter.GetBytes(entries[i].Kind).CopyTo(bytes, at + 0x40);
            BitConverter.GetBytes(222).CopyTo(bytes, at + 0x44);
            BitConverter.GetBytes(entries[i].Instance).CopyTo(bytes, at + 0x4c);
            Vec(bytes, at + 0x60, entries[i].At);
        }
        return bytes;
    }

    private static void Transform(byte[] bytes, int at, Vector3 position, bool turned)
    {
        Vec(bytes, at, position);
        BitConverter.GetBytes(turned ? 0.7071f : 0f).CopyTo(bytes, at + 0x14);
        BitConverter.GetBytes(turned ? 0.7071f : 1f).CopyTo(bytes, at + 0x1c);
        Vec(bytes, at + 0x20, Vector3.One);
    }

    private static void Vec(byte[] bytes, int at, Vector3 v)
    {
        BitConverter.GetBytes(v.X).CopyTo(bytes, at);
        BitConverter.GetBytes(v.Y).CopyTo(bytes, at + 4);
        BitConverter.GetBytes(v.Z).CopyTo(bytes, at + 8);
    }

    [Fact]
    public void SceneGivesPrefabsAndEntries()
    {
        var scene = LayoutScene.Parse(Scene([("a_pf.layout", new(1, 2, 3), false), ("b_pf.layout", default, true)],
            (5, 1, new(600, 0, 123.4f)), (3, 0, new(9, 9, 9))));

        Assert.NotNull(scene);
        Assert.Equal([new ScenePrefab("a_pf.layout", new(1, 2, 3)), new ScenePrefab("b_pf.layout", null)], scene.Prefabs);
        Assert.Equal([new SceneEntry(5, 222, 1, new(600, 0, 123.4f)), new SceneEntry(3, 222, 0, new(9, 9, 9))],
            scene.Entries);
    }

    [Fact]
    public void SceneRefusesAnotherMagicOrACountPastTheEnd()
    {
        var bytes = Scene([], (5, 1, Vector3.Zero));
        var wrong = (byte[])bytes.Clone();
        wrong[0] = (byte)'X';
        var tooMany = (byte[])bytes.Clone();
        BitConverter.GetBytes(2).CopyTo(tooMany, Root + 0x48);

        Assert.Null(LayoutScene.Parse(wrong));
        Assert.Null(LayoutScene.Parse(tooMany));
    }

    [Fact]
    public void SceneStartingWithTheShopsHeaderParsesAsHnXx()
    {
        // The shops' layouts start 00 15 86 78 and hold the rest as HnXx does (#1862).
        var bytes = Scene([("a_pf.layout", new(1, 2, 3), false)], (5, 4, new(293.3f, 0, 74)));
        var shop = (byte[])bytes.Clone();
        new byte[] { 0x00, 0x15, 0x86, 0x78 }.CopyTo(shop, 0);
        var near = (byte[])shop.Clone();
        near[3] = 0x79;

        var scene = LayoutScene.Parse(shop);

        Assert.NotNull(scene);
        Assert.Equal(LayoutScene.Parse(bytes)!.Prefabs, scene.Prefabs);
        Assert.Equal([new SceneEntry(5, 222, 4, new(293.3f, 0, 74))], scene.Entries);
        Assert.Null(LayoutScene.Parse(near));
    }

    [Fact]
    public void ADoorStandsAtTheEntryWhoseInstanceIsItsIdInAPlacedPrefab()
    {
        var files = new Dictionary<string, byte[]>
        {
            [DoorPlaces.ScenePath(150, 2)] = Scene([("planner_pf.layout", new(10, 0, 0), false)]),
            [DoorPlaces.PrefabPath("planner_pf.layout")] = Scene([], (5, 1, new(600, 0, 123.4f)), (5, 2, new(1, 1, 1))),
        };

        var places = DoorPlaces.Find(150, 2, path => files.GetValueOrDefault(path));

        Assert.Equal(new Vector3(610, 0, 123.4f), places[1]);
    }

    [Fact]
    public void AnIdHeldTwiceOrOnlyInATurnedPrefabHasNoPlace()
    {
        var files = new Dictionary<string, byte[]>
        {
            [DoorPlaces.ScenePath(1, 1)] = Scene([("p_pf.layout", default, false), ("t_pf.layout", default, true)],
                (4, 3, new(1, 2, 3)), (4, 8, new(4, 4, 4))),
            [DoorPlaces.PrefabPath("p_pf.layout")] = Scene([], (4, 3, new(5, 5, 5))),
            // 7 only in the turned prefab; 8 also there, so it is held twice.
            [DoorPlaces.PrefabPath("t_pf.layout")] = Scene([], (4, 7, new(6, 6, 6)), (4, 8, new(7, 7, 7))),
        };

        var places = DoorPlaces.Find(1, 1, path => files.GetValueOrDefault(path));

        Assert.Empty(places);
    }

    [Fact]
    public void BuildGivesEachDoorItsPlaceOrNull()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldGeometryBuilder.DoorPath(1, 1)] = FieldGeometryTests.Doors((1, "KING01_CHURCH01", null),
                (2, "KING01_INN02", null)),
            [DoorPlaces.ScenePath(1, 1)] = Scene([], (4, 1, new(3850, 184, 10430))),
        };

        var field = FieldGeometryBuilder.Build(1, 1, path => files.GetValueOrDefault(path), maps: null);

        Assert.Equal([new Vector3(3850, 184, 10430), null], field.Doors.Select(d => d.At));
    }

    [Fact]
    public void ASideDungeonMapWithNoSceneOfItsOwnTakesItsGroupsBaseScene()
    {
        // #2421: a side dungeon's entrance f_<a>_031 has no .layout; its door stands in f_<a>_001's.
        var files = new Dictionary<string, byte[]>
        {
            [DoorPlaces.ScenePath(173, 1)] = Scene([], (9901, 1, new(0, 0, 2500))),
        };

        Assert.Equal(new Vector3(0, 0, 2500), DoorPlaces.Find(173, 31, path => files.GetValueOrDefault(path))[1]);
        Assert.Equal(DoorPlaces.ScenePath(173, 1), DoorPlaces.SceneOf(173, 31, path => files.GetValueOrDefault(path)));
    }

    [Fact]
    public void AMapWithASceneOfItsOwnOrOutsideTheSideDungeonsBorrowsNone()
    {
        var files = new Dictionary<string, byte[]>
        {
            [DoorPlaces.ScenePath(173, 1)] = Scene([], (4, 1, new(0, 0, 2500))),
            [DoorPlaces.ScenePath(173, 32)] = Scene([], (4, 2, new(1, 1, 1))),
            [DoorPlaces.ScenePath(153, 7)] = Scene([], (4, 1, new(2, 2, 2))),
        };

        Assert.False(DoorPlaces.Find(173, 32, path => files.GetValueOrDefault(path)).ContainsKey(1));
        // A main dungeon's map with no scene keeps none (f_0153_017 against f_0153_007).
        Assert.Empty(DoorPlaces.Find(153, 17, path => files.GetValueOrDefault(path)));
    }
}
