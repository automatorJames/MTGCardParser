using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A position from one player's side as the cards in it, for an evaluation that learns what each card is worth: every
/// permanent, the player's own hand, both graveyards, the exiled cards. Fair: of the opponent's hand only the cards the
/// player knows are named, and a face-down card of theirs is only that. Libraries are left out (their sizes are among
/// <see cref="PositionFeatures"/>' numbers).
/// </summary>
public static class PositionCards
{
    /// <summary>What a card the player can't look at is called.</summary>
    public const string Unknown = "?";

    /// <summary>
    /// One card: its name, zone (B battlefield, H hand, G graveyard, X exile), whether it is the player's (who controls it;
    /// off the battlefield, who owns it), and of a permanent its state. <c>Loyalty</c> holds a planeswalker's or a battle's
    /// counters, <c>Counters</c> all others; <c>On</c> is the place in the list of what it is attached to, -1 for nothing; <c>Id</c> is the object itself, for finding it in the list.
    /// </summary>
    public sealed record Entry(string Card, char Zone, bool Mine, bool Tapped = false, bool Creature = false, int Power = 0, int Toughness = 0, int Damage = 0,
        int Counters = 0, int Loyalty = 0, bool New = false, bool FaceDown = false, int Doors = 0, int On = -1, ObjectId Id = default);

    public static List<Entry> Of(GameState state, PlayerId player)
    {
        // (Permanents come in the order of their owners' lists: another's face-down card between two Plains would be known for a third. They come last, as they arrived.)
        var battlefield = state.Battlefield.Where(x => !x.PhasedOut).OrderBy(x => x.FaceDown && x.Controller != player ? 1 + x.Timestamp : 0).ToList();
        var places = battlefield.Select((x, n) => (x.Id, n)).ToDictionary(x => x.Id, x => x.n);
        var entries = battlefield.Select(x =>
        {
            var traits = Characteristics.Of(state, x);
            var loyalty = x.CounterMap.GetValueOrDefault("loyalty") + x.CounterMap.GetValueOrDefault("defense");
            return new Entry(NameFor(x, player), 'B', x.Controller == player, x.Tapped, traits.IsCreature,
                traits.IsCreature ? traits.Power : 0, traits.IsCreature ? traits.Toughness : 0, x.Damage, x.CounterMap.Values.Sum() - loyalty, loyalty,
                x.EnteredThisTurn, x.FaceDown, Game.IsRoom(x) ? Game.UnlockedDoorsOf(x) : 0,
                x.AttachedTo is { } to && places.TryGetValue(to, out var place) ? place : -1, x.Id);
        }).ToList();
        foreach (var x in state.Objects.Values)
        {
            var zone = x.Zone switch { Zone.Hand => 'H', Zone.Graveyard => 'G', Zone.Exile => 'X', _ => ' ' };
            var known = x.Zone == Zone.Graveyard || x.Zone == Zone.Exile && !x.FaceDown || x.IsKnownTo(player);
            if (zone != ' ' && known)
                entries.Add(new Entry(NameOf(x), zone, x.Owner == player, Id: x.Id));
        }
        return entries;
    }

    /// <summary>What the player calls a permanent or something on the stack: one of the opponent's that is face down is only that.</summary>
    public static string NameFor(GameObject x, PlayerId player) => x.FaceDown && x.Controller != player ? Unknown : NameOf(x);

    /// <summary>A card of a saved position, short: [name, zone, mine, tapped, creature, power, toughness, damage, counters, loyalty, new, face down, open doors, attached to]; off the battlefield only the first three.</summary>
    public static object[] Row(Entry x) =>
        x.Zone != 'B' ? [x.Card, x.Zone.ToString(), x.Mine ? 1 : 0]
            : [x.Card, "B", x.Mine ? 1 : 0, x.Tapped ? 1 : 0, x.Creature ? 1 : 0, x.Power, x.Toughness, x.Damage, x.Counters, x.Loyalty, x.New ? 1 : 0, x.FaceDown ? 1 : 0, x.Doors, x.On];

    // (A token that is a copy, or a permanent that has become one, is what it is a copy of: that is what it does.)
    static string NameOf(GameObject x) => (x.FaceDown ? x.OriginalCard ?? x.FrontFace ?? x.Card : x.Transformed && x.FrontFace is { } front ? front : x.Card).Name;
}
