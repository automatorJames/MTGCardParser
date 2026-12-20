using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// "The Ring tempts you" (701.54): you get The Ring if you don't have it, it gains its next ability (four in all), and you
/// choose a creature you control as your Ring-bearer, which may be the one you had. The player keeps the count of
/// temptations and the Ring-bearer (<see cref="PlayerState.RingTempted"/>, <see cref="PlayerState.RingBearer"/>); a
/// Ring-bearer that leaves the battlefield or changes control is no longer one. The Ring's abilities are written as the
/// Ring-bearer's own (Characteristics adds them with the legendary supertype):
/// 1. Your Ring-bearer is legendary and can't be blocked by creatures with greater power.
/// 2. Whenever your Ring-bearer attacks, draw a card, then discard a card.
/// 3. Whenever your Ring-bearer becomes blocked by a creature, that creature's controller sacrifices it at end of combat.
/// 4. Whenever your Ring-bearer deals combat damage to a player, each opponent loses 3 life.
/// </summary>
public sealed partial class Game
{
    static readonly string[] _ringAbilities =
    [
        // "This creature can't be blocked by creatures with greater power."
        """{"$kind":"StaticAbility","Effect":{"$kind":"CombatRestriction","Objects":{"$kind":"Self"},"Cant":["BeBlocked"],"By":{"$kind":"ObjectSelector","Quantifier":"All","Filter":{"Kinds":[{"Value":"Creature","Vocabulary":"CardType"}],"With":[{"$kind":"RelativeCharacteristic","Characteristic":"Power","Comparison":"Greater"}]},"UpTo":false,"Other":false}}}""",
        // "Whenever this creature attacks, draw a card, then discard a card."
        """{"$kind":"TriggeredAbility","Trigger":{"$kind":"ObjectEvent","Subject":{"$kind":"Self"},"Events":["Attacks"]},"Effect":{"$kind":"Sequence","Steps":[{"$kind":"Draw","Player":{"$kind":"PlayerSelector","Kind":"You"},"Count":{"$kind":"Fixed","Value":1},"UpTo":false,"Additional":false},{"$kind":"Discard","Player":{"$kind":"PlayerSelector","Kind":"You"},"Count":{"$kind":"Fixed","Value":1},"AtRandom":false,"UpTo":false}]}}""",
        // "Whenever this creature becomes blocked by a creature, that creature's controller sacrifices it at end of combat."
        """{"$kind":"TriggeredAbility","Trigger":{"$kind":"CombatEncounterEvent","Subject":{"$kind":"Self"},"Encounter":"BecomesBlockedBy","Other":{"$kind":"ObjectSelector","Quantifier":"Any","Filter":{"Kinds":[{"Value":"Creature","Vocabulary":"CardType"}]},"UpTo":false,"Other":false,"Binding":"#2"}},"Effect":{"$kind":"Delayed","When":{"$kind":"PhaseEvent","At":{"Phase":"EndOfCombatStep","Part":"End","Next":false}},"Effect":{"$kind":"Sacrifice","Player":{"$kind":"PlayerSelector","Kind":"ControllerOf","Of":{"$kind":"Reference","Binding":"#2","Text":"that creature","Antecedent":"creature"}},"Objects":{"$kind":"Reference","Binding":"#2","Text":"it","Antecedent":"creature"}}}}""",
        // "Whenever this creature deals combat damage to a player, each opponent loses 3 life."
        """{"$kind":"TriggeredAbility","Trigger":{"$kind":"ObjectEvent","Subject":{"$kind":"Self"},"Events":["DealsCombatDamageToAPlayer"]},"Effect":{"$kind":"LoseLife","Player":{"$kind":"PlayerSelector","Kind":"EachOpponent"},"Amount":{"$kind":"Fixed","Value":3}}}""",
    ];

    static readonly ImmutableList<Ability>[] _ringLevels = [.. Enumerable.Range(0, _ringAbilities.Length + 1)
        .Select(level => _ringAbilities.Take(level).Select(json => IrJson.Deserialize<Ability>(json)).ToImmutableList())];

    /// <summary>The Ring's abilities a Ring-bearer has once the Ring has tempted its controller <paramref name="level"/> times (four at most).</summary>
    internal static ImmutableList<Ability> RingAbilities(int level) => _ringLevels[Math.Clamp(level, 0, _ringAbilities.Length)];

    /// <summary>The player's Ring-bearer, if they have one still: on the battlefield, under their control, the same object they chose.</summary>
    public static GameObject RingBearerOf(GameState state, PlayerId player) =>
        state.Player(player) is { RingBearer: { } bearer } p && state.Object(bearer) is { Zone: Zone.Battlefield } obj
            && obj.Controller == player && obj.ZoneChangeCount == p.RingBearerZoneChanges ? obj : null;

    /// <summary>How many times the Ring has tempted <paramref name="obj"/>'s controller if it's their Ring-bearer; 0 if it isn't one.</summary>
    internal static int RingLevel(GameState state, GameObject obj) =>
        obj.Zone == Zone.Battlefield && state.Player(obj.Controller) is { RingBearer: { } bearer, RingTempted: > 0 } p && bearer == obj.Id
            && p.RingBearerZoneChanges == obj.ZoneChangeCount ? p.RingTempted : 0;

    /// <summary>
    /// "The Ring tempts you": the Ring gains its next ability, and the player chooses a creature they control as their
    /// Ring-bearer (their Ring-bearer, if they have one, offered first; then creatures that aren't legendary, as a legend's Ring card often rewards choosing another).
    /// </summary>
    public void TemptWithRing(PlayerId player)
    {
        if (State.Player(player).Lost)
            return;
        var current = RingBearerOf(State, player);
        var creatures = State.Battlefield.Where(x => x.Controller == player && Characteristics.Of(State, x).Types.Contains("Creature"))
            .OrderByDescending(x => x.Id == current?.Id).ThenBy(x => x.Card.Supertypes.Contains("Legendary")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        ObjectId? bearer = null;
        if (creatures.Count > 0)
            bearer = Decide(new ChooseTargets(player, "The Ring tempts you: choose your Ring-bearer", creatures, 1, 1)).FirstOffered(creatures, creatures[0]).Object;
        Emit(new RingTempted(player, bearer, bearer is { } chosen ? State.Object(chosen).ZoneChangeCount : 0));
    }
}
