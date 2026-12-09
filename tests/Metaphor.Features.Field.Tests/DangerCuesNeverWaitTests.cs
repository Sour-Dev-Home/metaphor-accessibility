using System.Reflection;
using Metaphor.Core.Music;

namespace Metaphor.Features.Field.Tests;

/// <summary>Only ambient cues follow the music (#1615): danger cues, such as the sight-zone warning and the Squad
/// Battle cue, must never wait for a beat, so no field class but the listed ambient ones may be handed a
/// <see cref="MusicSync"/>. A new ambient cue joins the list here.</summary>
[Trait("Category", "Unit")]
public sealed class DangerCuesNeverWaitTests
{
    private static readonly Type[] Ambient = [typeof(Landmarks)];

    [Fact]
    public void OnlyTheAmbientCuesTakeTheMusicSync()
    {
        var taking = typeof(Landmarks).Assembly.GetTypes()
            .Where(type => type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Any(ctor => ctor.GetParameters().Any(p => p.ParameterType == typeof(MusicSync))) ||
                type.GetFields(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
                    .Any(f => f.FieldType == typeof(MusicSync)))
            .ToHashSet();

        Assert.Equal(Ambient.ToHashSet(), taking);
        Assert.DoesNotContain(typeof(SightZoneWarning), taking);
        Assert.DoesNotContain(typeof(SquadBattleCue), taking);
    }
}
