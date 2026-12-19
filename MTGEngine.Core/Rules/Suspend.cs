namespace MTGEngine.Core;

/// <summary>
/// Suspend: rather than cast a card from the hand, its owner may pay its suspend cost and exile it with that many time
/// counters. A suspended card is one in exile with suspend and time counters; at the beginning of its owner's upkeep
/// one is removed, and when the last is, its owner may cast it without paying its mana cost - a creature cast so has
/// haste.
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks suspending a card rather than casting it.</summary>
    public const int SuspendCast = -5;

    /// <summary>A card's suspend keyword, if it has one the engine can carry out: a fixed number of time counters and a mana cost.</summary>
    static KeywordInstance SuspendKeyword(CardDefinition card) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(x => CardDefinition.Normalize(x.Keyword) == "Suspend" && Suspendable(x));

    /// <summary>Whether the engine carries out a suspend keyword: "suspend 4—{u}", or "suspend x—{x}{3}{u}. x can't be 0." (x time counters).</summary>
    public static bool Suspendable(KeywordInstance keyword) =>
        keyword is { Amount: Fixed { Value: > 0 }, Cost: PayMana mana } && !mana.Symbols.Any(IsX)
        || keyword is { Amount: Variable { Name: "X" or "x" }, Cost: PayMana xMana } && xMana.Symbols.Count(IsX) == 1;

    static bool IsX(string symbol) => symbol.Contains('x', StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a suspend keyword's time counters are x, chosen as the card is suspended.</summary>
    static bool SuspendsForX(KeywordInstance keyword) => keyword.Amount is Variable;

    static ManaCost SuspendCost(KeywordInstance keyword) => ManaCost.Parse(string.Concat(((PayMana)keyword.Cost).Symbols));

    /// <summary>Whether <paramref name="player"/> could suspend <paramref name="obj"/> from their hand now, timed as if casting it.</summary>
    bool CanSuspend(GameObject obj, PlayerId player, bool sorcerySpeed) =>
        obj.Zone == Zone.Hand && SuspendKeyword(obj.Card) is { } keyword
        && (sorcerySpeed || obj.Card.IsInstant || obj.Card.Keywords.Contains("Flash"))
        && ManaPayment.CanPay(State, player, SuspendsForX(keyword) ? SuspendCost(keyword).WithX(1) : SuspendCost(keyword));

    /// <summary>Suspends a card: pays its suspend cost and exiles it from the hand with its time counters.</summary>
    void Suspend(ObjectId id, PlayerId player)
    {
        if (State.Object(id) is not { Zone: Zone.Hand } obj || SuspendKeyword(obj.Card) is not { } keyword)
            return;
        var cost = SuspendCost(keyword);
        int count;
        if (SuspendsForX(keyword))
        {
            // "X can't be 0": one time counter at least, and as many as the mana allows.
            var most = ManaPayment.MaxX(State, player, cost);
            if (most < 1)
                return;
            count = Math.Clamp(Decide(new ChooseNumber(player, $"Suspend {obj.Card.Name}: choose X", 1, most)).Number, 1, most);
            cost = cost.WithX(count);
        }
        else if (keyword.Amount is Fixed { Value: var fixedCount })
            count = fixedCount;
        else
            return;
        if (!Pay(player, cost))
            return;
        MoveToZone(id, Zone.Exile);
        Emit(new CountersChanged(id, "time", count));
    }

    /// <summary>
    /// "A card is 'suspended' if it's in the exile zone, has suspend, and has a time counter on it" (702.62b): its own
    /// suspend, or one an effect gave it there ("if it doesn't have suspend, it gains suspend").
    /// </summary>
    public static bool IsSuspended(GameState state, GameObject obj) =>
        obj is { Zone: Zone.Exile } && obj.CountersOf("time") > 0 && HasSuspend(state, obj);

    static bool HasSuspend(GameState state, GameObject obj) =>
        obj.Card.Keywords.Contains("Suspend") || Characteristics.Of(state, obj).HasKeyword("Suspend");

    /// <summary>
    /// Suspend's two triggered abilities, which work in exile (702.62a): "at the beginning of your upkeep, if this card is
    /// suspended, remove a time counter from it", and "when the last time counter is removed from this card, if it's
    /// exiled, you may cast it without paying its mana cost if able" - the last counter whatever removed it ("remove two
    /// time counters from target permanent or suspended card"), and on the stack where players may respond to either.
    /// </summary>
    internal static IEnumerable<PendingTrigger> SuspendTriggers(GameEvent evt, GameState after, GameState before)
    {
        if (evt is StepBegan { Step: Step.Upkeep } upkeep)
            foreach (var card in after.Player(upkeep.Player).ZoneList(Zone.Exile).Select(after.Object).Where(x => x is not null && IsSuspended(after, x)).ToList())
                yield return new PendingTrigger(card with { Controller = card.Owner }, new TriggeredAbility(new NamedEvent("SuspendUpkeep"), new SuspendTimeCounterOff(card.ZoneChangeCount)), null, card.Owner);
        if (evt is CountersChanged { Kind: "time", Delta: < 0 } removed && before.Object(removed.Object) is { Zone: Zone.Exile } was && was.CountersOf("time") > 0
            && after.Object(removed.Object) is { Zone: Zone.Exile } bare && bare.CountersOf("time") == 0 && bare.ZoneChangeCount == was.ZoneChangeCount && HasSuspend(after, bare))
            yield return new PendingTrigger(bare with { Controller = bare.Owner }, new TriggeredAbility(new NamedEvent("SuspendLastCounter"), new CastSuspendedCard(bare.ZoneChangeCount)), null, bare.Owner);
    }

    /// <summary>The upkeep trigger resolving: a time counter off the card, if it's still that card and still suspended.</summary>
    internal void RemoveSuspendTimeCounter(ObjectId id, int zoneChanges)
    {
        if (State.Object(id) is { } card && card.ZoneChangeCount == zoneChanges && IsSuspended(State, card))
            Emit(new CountersChanged(id, "time", -1));
    }

    /// <summary>
    /// The last-counter trigger resolving: if the card is still exiled (the same object), its owner may cast it without
    /// paying its mana cost, as the trigger resolves and whatever the timing, if able (targets to choose, no rule
    /// against it). A creature spell cast so has haste (Characteristics).
    /// </summary>
    internal void CastSuspended(ObjectId id, PlayerId owner, int zoneChanges)
    {
        if (State.Object(id) is not { Zone: Zone.Exile } card || card.ZoneChangeCount != zoneChanges || card.Card.IsLand)
            return;
        if (!TargetsAvailable(SpellSlots(card.Card), owner, id) || Forbidden(owner, card) || !Decide(new YesNo(owner, $"Cast {card.Card.Name} without paying its mana cost?")).Yes)
            return;
        Cast(id, owner, 0, free: true, also: "Suspended");
    }
}

/// <summary>Suspend's upkeep trigger: "remove a time counter from it", for the card as it was when the trigger went on the stack (<see cref="ZoneChanges"/>).</summary>
public sealed record SuspendTimeCounterOff(int ZoneChanges) : Effect;

/// <summary>A madness trigger on the stack (702.35a): offers to cast the exiled card for its madness cost, or puts it into its owner's graveyard.</summary>
public sealed record MadnessTrigger(ObjectId Card, PlayerId Player, int ZoneChanges, Cost Cost) : Effect;

/// <summary>Suspend's last-counter trigger: "you may cast it without paying its mana cost", for the card as it was when the trigger went on the stack.</summary>
public sealed record CastSuspendedCard(int ZoneChanges) : Effect;
