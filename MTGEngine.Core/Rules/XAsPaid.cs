namespace MTGEngine.Core;

/// <summary>A card about to be cast for some X, asked about as the spell it will be: its mana value counts that X (202.3e).</summary>
public sealed partial class Game
{
    /// <summary>The most X is ever asked for (as <see cref="MaxXReduced"/> does).</summary>
    const int XAskedUpTo = 30;

    /// <summary><paramref name="card"/> as it would be cast for <paramref name="x"/>.</summary>
    internal static GameObject ForX(GameObject card, int x) => XCostOf(card.Card).X == 0 && card.Card.Back is not { ManaCost.X: > 0 } ? card
        : card with { Choices = (card.Choices ?? ImmutableDictionary<string, string>.Empty).SetItem(GameObject.PaidX, x.ToString()) };

    /// <summary>
    /// The largest X up to <paramref name="most"/> that what is taxed or cheapened by the spell's mana value leaves payable
    /// ("noncreature spells your opponents cast with mana value 4 or greater cost {2} more", Reidane, God of the Worthy).
    /// </summary>
    int PayableAsPriced(GameObject obj, PlayerId player, ManaCost xCost, int most, bool convoke, ManaPayment.Purpose purpose)
    {
        for (; most > 0; most--)
        {
            var priced = CostToCast(ForX(obj, most), player, xCost.WithX(most), null);
            if (priced.ManaValue <= CostToCast(obj, player, xCost.WithX(most), null).ManaValue || ManaPayment.CanPay(State, player, priced, convoke, purpose with { X = most }))
                break;
        }
        return most;
    }

    /// <summary>
    /// The largest X a permission allows a card to be cast for ("a permanent spell with mana value 2 or less from your
    /// graveyard", Lurrus of the Dream-Den); null where it asks nothing of it.
    /// </summary>
    int? MostXPermitted(IReadOnlyList<Playable> plays, GameObject card, PlayerId player, ObjectId source)
    {
        var face = _permittingBacks && HasBackToPlay(card) ? AsBackFace(card) : card;
        if (face.Card.ManaCost.X == 0 || _permittingFaceDown)
            return null;
        bool Allowed(int x) => plays.Any(p => PlayableBy(p, ForX(card, x), player, source));
        if (Allowed(XAskedUpTo))
            return null;
        var most = 0;
        while (Allowed(most + 1))
            most++;
        return most;
    }

    static int AtMost(int x, PlayPermission permission) => permission.MostX is { } most ? Math.Min(x, most) : x;
}
