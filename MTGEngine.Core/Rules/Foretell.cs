namespace MTGEngine.Core;

/// <summary>
/// Foretell: during its owner's turn, a card with foretell may be exiled from the hand face down for {2} (a special
/// action, any time they have priority); on a later turn it may be cast from exile for its foretell cost.
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks foretelling a card (exiling it face down) rather than casting it.</summary>
    public const int ForetellExile = -6;

    /// <summary>The alternative index that marks casting a foretold card for its foretell cost.</summary>
    const int ForetoldCast = -7;

    static readonly ManaCost _foretellFee = ManaCost.Parse("{2}");

    static Cost ForetellCost(CardDefinition card) => KeywordCost(card, "Foretell");

    /// <summary>The foretell cost a card was given in the hand, kept on it as it's foretold.</summary>
    const string ForetellCostChoice = "ForetellCost";

    /// <summary>
    /// A foretold card's foretell cost: its own, or the one it was given in the hand ("each nonland card in your hand without
    /// foretell has foretell. its foretell cost is equal to its mana cost reduced by {2}"), as it was when it was foretold.
    /// </summary>
    static Cost ForetoldCost(GameObject obj) =>
        ForetellCost(obj.Card) is var own && obj.Chosen(ForetellCostChoice) is { } given
            // Two foretell costs: whichever its owner likes, so the lesser.
            ? own is PayMana { Symbols: var printed } && ManaCost.Parse(string.Concat(printed)).ManaValue <= ManaCost.Parse(given).ManaValue ? own : new PayMana([given])
            : own;

    /// <summary>
    /// "It becomes foretold. Its foretell cost is its mana cost reduced by {2}": a card an effect exiled turned face down, to be
    /// cast on a later turn for that. (One with no mana cost has no cost to be cast for; one with foretell keeps its own too.)
    /// </summary>
    internal void BecomeForetold(ObjectId id, bool reduced)
    {
        if (State.Object(id) is not { Zone: Zone.Exile } obj)
            return;
        Emit(new TurnedFace(id, FaceDown: true));
        Emit(new ChoiceRecorded(id, "ForetoldTurn", State.Turn.ToString()));
        if (reduced && !obj.Card.IsLand && !obj.Card.NoManaCost)
            Emit(new ChoiceRecorded(id, ForetellCostChoice, obj.Card.ManaCost.AdjustGeneric(-2).ToString()));
    }

    /// <summary>Whether <paramref name="player"/> could foretell <paramref name="obj"/> now: in their hand, on their turn, with {2}.</summary>
    bool CanForetell(GameObject obj, PlayerId player) =>
        obj.Zone == Zone.Hand && (State.ActivePlayer == player || ForetellsOnAnyTurn(player)) && ForetellCost(WithGranted(obj)) is PayMana && ManaPayment.CanPay(State, player, ForetellFee(player), purpose: _foretelling);

    /// <summary>The {2} foretelling costs, as the standing rules about it change it ("foretelling cards from your hand costs {1} less").</summary>
    ManaCost ForetellFee(PlayerId player) =>
        // "The first card you foretell each turn costs {0} to foretell."
        KeywordCostOffered(player, Foretelling) is PayMana { Symbols: ["{0}"] } ? ManaCost.Free : _foretellFee.AdjustGeneric(KeywordCostChange(player, Foretelling));

    /// <summary>Whether a "foretelling … can be done on any player's turn" rule is one the engine reads.</summary>
    public static bool ForetellAnyTurnRead(ActivateAnyTime rule) =>
        rule is { AnyPlayersTurn: true, Duration: null, Abilities: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Ability) }], With: null or { Count: 0 }, Qualifiers: [{ Vocabulary: "Keyword", Quality: Foretelling, Negated: false }] } } };

    bool ForetellsOnAnyTurn(PlayerId player) =>
        Characteristics.ActiveStatics(State).Any(x => x.Effect is ActivateAnyTime rule && ForetellAnyTurnRead(rule) && x.Source.Controller == player);

    static readonly ManaPayment.Purpose _foretelling = new(Special: ManaPayment.Foretell);

    void Foretell(ObjectId id, PlayerId player)
    {
        if (State.Object(id) is not { Zone: Zone.Hand } obj || !CanForetell(obj, player) || !Pay(player, ForetellFee(player), purpose: _foretelling))
            return;
        var given = ForetellCost(obj.Card) is null && ForetellCost(WithGranted(obj)) is PayMana { Symbols: var symbols } ? string.Concat(symbols) : null;
        MoveToZone(id, Zone.Exile);
        Emit(new TurnedFace(id, FaceDown: true));
        Emit(new ChoiceRecorded(id, "ForetoldTurn", State.Turn.ToString()));
        if (given is not null)
            Emit(new ChoiceRecorded(id, ForetellCostChoice, given));
        // "Whenever you foretell a card."
        Emit(new KeywordActionTaken("Foretell", player, id));
    }

    /// <summary>Whether <paramref name="obj"/> is a foretold card <paramref name="player"/> may cast now: exiled face down by foretelling on an earlier turn.</summary>
    bool CanCastForetold(GameObject obj, PlayerId player, bool sorcerySpeed) =>
        obj is { Zone: Zone.Exile, FaceDown: true } && obj.Owner == player && int.TryParse(obj.Chosen("ForetoldTurn"), out var turn) && turn < State.Turn
        && ForetoldCost(obj) is { } cost && (sorcerySpeed || obj.Card.IsInstant || obj.Card.Keywords.Contains("Flash"))
        && KeywordCastPayable(cost, obj with { FaceDown = false }, player) && TargetsAvailable(SpellSlots(obj.Card), player, obj.Id);

    /// <summary>The foretell actions <paramref name="player"/> has now: foretelling cards in hand, and casting cards foretold earlier.</summary>
    IEnumerable<LegalAction> ForetellActions(PlayerId player, bool sorcerySpeed)
    {
        foreach (var obj in State.Player(player).Hand.Select(State.Object).Where(x => x is not null && CanForetell(x, player)))
            yield return new CastSpell(obj.Id, 0, Alternative: ForetellExile);
        foreach (var obj in State.All.Where(x => CanCastForetold(x, player, sorcerySpeed)).ToList())
            yield return new CastSpell(obj.Id, 0, Alternative: ForetoldCast);
    }
}
