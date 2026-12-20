namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Which name a person's talk matches on (#2358): a people-table row names its talk script (<c>+0xcc</c>, the
/// <c>.cnut</c>; <c>talkScript</c>) and its message file (<c>+0xec</c>, the <c>.msg</c>; <c>messages</c>), and the two
/// can differ (game build 548ddc95, docs/findings/people-placements-static.md). Talks match on the talk script.</summary>
[Trait("Category", "Unit")]
public sealed class PeopleTalksTests
{
    // Two people on one field, both running talk01: npc_a's talk script is npc_s, npc_b's message file is.
    private const string Placements = """
        {
          "people": [
            {"field": "f_0001_001", "row": 0, "name": "npc_a", "messages": "npc_m", "talkScript": "npc_s", "function": "talk01", "at": [1.0, 0.0, 2.0], "from": null, "until": null},
            {"field": "f_0001_001", "row": 1, "name": "npc_b", "messages": "npc_s", "talkScript": "npc_m", "function": "talk01", "at": [3.0, 0.0, 4.0], "from": null, "until": null}
          ],
          "followers": [
            {"field": "f_0002_004", "name": "npc_f", "script": "13_Bardon.cnut", "function": "f13_e07_011_001", "at": [5.0, 0.0, 6.0], "from": [], "until": []}
          ]
        }
        """;

    [Fact]
    public void APersonsSpotTakesTheTalkScriptNotTheMessageFile()
    {
        var spots = PeopleTalks.Spots(Placements);

        Assert.Equal(["npc_s", "npc_m", "13_Bardon.cnut"], spots.Select(spot => spot.Script));
    }

    [Fact]
    public void ATalkNamingSeveralPeopleIsToTheOneWhoseTalkScriptHoldsIt()
    {
        var talks = new PeopleTalks(PeopleTalks.Spots(Placements), 0x1000, 0x2000);
        var talk = new RowSetter("COMMON/field/source/script/npc/npc_s.cnut:talk01", "talk", "f_0001_001", "npc", "npc_s",
            ["npc_a", "npc_b"], [], []);

        var row = talks.With(new StoryRow(1, 0x1100, 0x1101, null, [talk]));

        Assert.Equal(["npc_a"], Assert.Single(row.Setters).Names);
    }
}
