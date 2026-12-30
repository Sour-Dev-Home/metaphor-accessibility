namespace Metaphor.Features.Field;

/// <summary>An area's doors and exits for the nearby list's places category (#2525): the area map shows shops the player
/// hasn't been in only as icons its list leaves out, so the list says them instead, and the guide key goes there.</summary>
/// <param name="View">The field with only its doors and exits, however far.</param>
/// <param name="Words">What a place's row says after its name: its kind of shop, when it is one, and "visited" or "not
/// visited".</param>
public sealed record AreaPlaces(FieldView View, Func<NearbyThing, string> Words);
