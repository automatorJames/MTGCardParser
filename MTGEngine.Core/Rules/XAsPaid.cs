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
    /// The largest X, from <paramref name="most"/> on, that a spell which costs less for what it targets can be paid for with a target there is for that X
    /// ("costs {3} less to cast if it targets a creature whose controller has eight or more cards in their graveyard. Gain control of target creature
    /// with mana value X", Lullmage's Domination; Torch Breath).
    /// </summary>
    int ForACheaperTarget(GameObject obj, PlayerId player, ManaCost xCost, int most, bool convoke, ManaPayment.Purpose purpose)
    {
        if (PossibleTargets(obj, player) is null)
            return most;
        for (var x = Math.Min(most + 10, XAskedUpTo); x > most; x--)
            if (PaidForATarget(obj, player, xCost, x, convoke, purpose))
                return x;
        return most;
    }

    bool PaidForATarget(GameObject obj, PlayerId player, ManaCost xCost, int x, bool convoke, ManaPayment.Purpose purpose) =>
        PossibleTargets(obj, player, x) is { } targets && targets.Values.All(slot => slot.Count > 0)
        && ManaPayment.CanPay(State, player, CostToCast(ForX(obj, x), player, xCost.WithX(x), targets), convoke, purpose with { X = x });

    /// <summary>Whether a spell that costs less for what it targets can be paid for with this X; any other can be paid for with what it was offered for.</summary>
    bool PaidForSomeTarget(GameObject obj, PlayerId player, int x) =>
        PossibleTargets(obj, player) is null || PaidForATarget(obj, player, XCostOf(obj.Card), x, HasConvoke(obj, obj.Card, player), new ManaPayment.Purpose(Spell: obj));

    /// <summary>
    /// The X's a permission allows a card to be cast for: up to a largest ("a permanent spell with mana value 2 or less from your
    /// graveyard", Lurrus of the Dream-Den), null where there is none, and from a least ("spells with mana value 4 or greater from the top
    /// of your library", Glarb, Calamity's Augur), 0 for a card without an X. Null where it allows the card for none of them; where the mana
    /// cost is <paramref name="unpaid"/>, X is 0 (107.3b).
    /// </summary>
    (int Least, int? Most)? XsPermitted(IReadOnlyList<Playable> plays, GameObject card, PlayerId player, ObjectId source, bool unpaid)
    {
        bool Allowed(int x) => plays.Any(p => PlayableBy(p, ForX(card, x), player, source));
        var face = _permittingBacks && HasBackToPlay(card) ? AsBackFace(card) : card;
        if (face.Card.ManaCost.X == 0 || _permittingFaceDown || unpaid)
            return plays.Any(p => PlayableBy(p, card, player, source)) ? (0, null) : null;
        var least = Enumerable.Range(0, XAskedUpTo + 1).FirstOrDefault(Allowed, -1);
        if (least < 0)
            return null;
        if (Allowed(XAskedUpTo))
            return (least, null);
        var most = least;
        while (Allowed(most + 1))
            most++;
        return (least, most);
    }

    static int AtMost(int x, PlayPermission permission) => permission.MostX is { } most ? Math.Min(x, most) : x;
}
