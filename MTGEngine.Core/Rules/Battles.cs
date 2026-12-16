namespace MTGEngine.Core;

/// <summary>
/// Battles (310). A battle enters with as many defense counters as its printed defense (310.4b), and as a Siege enters
/// its controller chooses an opponent to protect it (310.11a), recorded as the <see cref="Protector"/> choice; the
/// protector defends it, so only its controller's side attacks it and the protector's creatures block for it (Combat).
/// Damage to a battle removes defense counters (DealDamage). A Siege whose last defense counter is removed is defeated,
/// and its intrinsic "when this battle is defeated, exile it, then you may cast it transformed without paying its mana
/// cost" triggers. A battle with no defense counters is put into its owner's graveyard unless an ability it triggered
/// hasn't left the stack yet (704.5v).
/// </summary>
public sealed partial class Game
{
    /// <summary>The counters a battle's defense is (310.4c).</summary>
    public const string DefenseCounter = "defense";

    static bool IsSiege(CardDefinition card) => card.Types.Contains("Battle") && card.Subtypes.Contains("Siege");

    /// <summary>
    /// As a battle enters (Game.MoveToZone): its defense counters, from its printed defense (310.4b), and for a Siege the
    /// opponent its controller chooses to protect it (310.11a). A battle whose defense the card data lacks enters with none.
    /// </summary>
    void BattleEnters(ObjectId id, PlayerId controller)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield, FaceDown: false } battle || !battle.Card.Types.Contains("Battle"))
            return;
        if (battle.Card.Defense is > 0 and var defense)
            Emit(new CountersChanged(id, DefenseCounter, defense));
        if (IsSiege(battle.Card))
            ChooseProtector(id, controller);
    }

    /// <summary>A Siege's protector: an opponent of its controller, chosen by its controller; recorded only where there is one.</summary>
    bool ChooseProtector(ObjectId id, PlayerId controller)
    {
        var opponents = State.OpponentsOf(controller).ToImmutableList();
        if (opponents.Count == 0 || State.Object(id) is not { } battle)
            return false;
        var chosen = opponents.Count == 1 ? opponents[0]
            : opponents[Math.Clamp(Decide(new ChooseOne(controller, $"Choose the opponent to protect {battle.Card.Name}", opponents.Select(x => State.Player(x).Name).ToImmutableList())).Index, 0, opponents.Count - 1)];
        Emit(new ChoiceRecorded(id, Protector, chosen.Value.ToString()));
        return true;
    }

    /// <summary>
    /// The state-based actions for battles. 704.5v: a battle with no defense counters is put into its owner's graveyard,
    /// unless it's the source of an ability that has triggered but not yet left the stack (a Siege's defeat trigger,
    /// waiting to be put on the stack or on it). And a Siege not being attacked whose protector is no longer an opponent
    /// of its controller in the game (it changed hands, its protector left) gets a new one chosen; with none to choose,
    /// it's put into its owner's graveyard (310.10, 310.11). A battle whose printed defense the card data lacks isn't
    /// judged by its counters, so it isn't lost as it enters. True when anything changed.
    /// </summary>
    bool BattleRules()
    {
        var changed = false;
        foreach (var battle in State.Battlefield.ToList())
        {
            if (State.Object(battle.Id) is not { Zone: Zone.Battlefield } current || !Characteristics.Of(State, current).Types.Contains("Battle"))
                continue;
            if (current.Card.Defense is not null && current.CountersOf(DefenseCounter) <= 0 && !AwaitsItsTrigger(current))
            {
                MoveToZone(current.Id, Zone.Graveyard);
                changed = true;
                continue;
            }
            if (!IsSiege(current.Card) || State.Battlefield.Any(x => x.Attacking && x.AttackTarget is { Object: { } attacked } && attacked == current.Id))
                continue;
            if (ProtectorOf(current) is { } protector && protector != current.Controller && State.OpponentsOf(current.Controller).Contains(protector))
                continue;
            if (!ChooseProtector(current.Id, current.Controller))
                MoveToZone(current.Id, Zone.Graveyard);
            changed = true;
        }
        return changed;
    }

    /// <summary>Whether a battle is the source of a triggered ability not yet left the stack: on it, or about to be put there by a defense counter just removed.</summary>
    bool AwaitsItsTrigger(GameObject battle) =>
        State.Stack.Any(x => x.Source == battle.Id && x.Kind == StackKind.Triggered)
        || IsSiege(battle.Card) && _pending.Any(x => x.Event is CountersChanged { Kind: DefenseCounter, Delta: < 0 } removed && removed.Object == battle.Id);

    /// <summary>
    /// A Siege's defeat: when the last defense counter is removed from it, by damage or otherwise, its intrinsic "when this
    /// battle is defeated, exile it, then you may cast it transformed without paying its mana cost" triggers, controlled
    /// by its controller.
    /// </summary>
    internal static IEnumerable<PendingTrigger> BattleTriggers(GameEvent evt, GameState after, GameState before)
    {
        if (evt is CountersChanged { Kind: DefenseCounter, Delta: < 0 } removed && before.Object(removed.Object) is { Zone: Zone.Battlefield } was && was.CountersOf(DefenseCounter) > 0
            && after.Object(removed.Object) is { Zone: Zone.Battlefield } defeated && defeated.CountersOf(DefenseCounter) == 0 && defeated.ZoneChangeCount == was.ZoneChangeCount
            && IsSiege(defeated.Card))
            yield return new PendingTrigger(defeated, new TriggeredAbility(new NamedEvent("SiegeDefeated"), new CastDefeatedSiege(defeated.ZoneChangeCount)), null, defeated.Controller);
    }

    /// <summary>
    /// The defeat trigger resolving: the Siege, if it's still the battle that was defeated, is exiled; then its controller
    /// may cast it transformed (its back face) without paying its mana cost, whatever the timing, if able.
    /// </summary>
    internal void CastDefeated(ObjectId id, PlayerId controller, int zoneChanges)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield } battle || battle.ZoneChangeCount != zoneChanges)
            return;
        MoveToZone(id, Zone.Exile);
        if (State.Object(id) is not { Zone: Zone.Exile, Transformed: false } exiled || exiled.Card.Back is not { IsLand: false } back)
            return;
        if (!TargetsAvailable(SpellSlots(back), controller, id) || !ModesAvailable(back, controller, id) || Forbidden(controller, AsBackFace(exiled))
            || !Decide(new YesNo(controller, $"Cast {back.Name} transformed without paying its mana cost?")).Yes)
            return;
        Cast(id, controller, 0, free: true, alternative: BackFaceCast);
    }
}

/// <summary>A Siege's defeat trigger: "exile it, then you may cast it transformed without paying its mana cost", for the battle as it was when defeated.</summary>
public sealed record CastDefeatedSiege(int ZoneChanges) : Effect;
