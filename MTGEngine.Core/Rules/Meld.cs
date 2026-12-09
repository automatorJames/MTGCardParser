namespace MTGEngine.Core;

/// <summary>
/// Meld (rules 701.42 and 712): the two cards of a meld pair, both exiled, are put onto the battlefield as one permanent
/// showing their shared back face, the melded face (Brisela, Voice of Nightmares, the back of both Gisela and Bruna). Its
/// mana value is the total of its halves'. Its colors are the melded face's color indicator, which the card database
/// doesn't keep; for every meld pair they're the colors of its two halves together, so they're taken from those. The
/// permanent is one object: it never transforms (<see cref="Transform"/>), and as it leaves the battlefield both cards go
/// to the new zone (the <see cref="ZoneMoved"/> event's application).
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// "Exile them, then meld them into brisela, voice of nightmares": <paramref name="half"/> and <paramref name="partner"/>
    /// are exiled; if both then are in exile, a meld pair of one owner whose melded face is <paramref name="into"/>, they're
    /// put onto the battlefield melded, under their owner's control. Otherwise what was exiled stays there. True when they melded.
    /// </summary>
    public bool MeldPair(ObjectId half, ObjectId partner, string into)
    {
        foreach (var id in new[] { half, partner })
            if (State.Object(id) is { Zone: Zone.Battlefield })
                MoveToZone(id, Zone.Exile);
        if (State.Object(half) is not { Zone: Zone.Exile } first || State.Object(partner) is not { Zone: Zone.Exile } second
            || !MeldsInto(first.Card, into) || !MeldsInto(second.Card, into) || first.Owner != second.Owner)
            return false;
        var face = first.Card.Back with { ManaCost = first.Card.ManaCost.Plus(second.Card.ManaCost), Colors = first.Card.Colors.Union(second.Card.Colors) };
        Emit(new Melded(half, partner, face));
        MoveToZone(half, Zone.Battlefield, first.Owner);
        return true;
    }

    /// <summary>Whether <paramref name="card"/> is half of a meld pair whose melded face is named <paramref name="into"/>.</summary>
    static bool MeldsInto(CardDefinition card, string into) =>
        card is { Layout: CardLayout.Meld, Back: { } back } && string.Equals(back.Name, into, StringComparison.OrdinalIgnoreCase);
}
