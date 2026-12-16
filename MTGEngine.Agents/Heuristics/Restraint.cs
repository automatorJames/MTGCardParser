using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// What a sensible player holds back from: a spell at a warded target whose ward it can't then pay (the spell is
/// countered and the mana wasted), its last card when that's a land it has no use for yet (an empty hand tells the
/// opponent there's no trick; a card kept back might be one), a spell or ability with no target worth it, and a shield
/// with nothing to shield from.
/// </summary>
public static class Restraint
{
    /// <summary>Whether an opponent's spell or ability on the stack targets <paramref name="target"/>.</summary>
    public static bool Threatened(GameState state, PlayerId me, TargetRef target) =>
        state.Stack.Any(x => x.Controller != me && x.Targets.Contains(target));

    /// <summary>The mana the player could make now: what's in its pool and one for each untapped permanent of its with a mana ability.</summary>
    public static int ManaAvailable(GameState state, PlayerId me) =>
        state.Player(me).Pool.Total
        + state.Battlefield.Count(x => x.Controller == me && !x.Tapped && (x.Card.IsLand || Characteristics.AbilitiesOf(state, x).Any(a => a is ActivatedAbility && MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => n is AddMana))));

    /// <summary>The mana a permanent's ward asks of a spell or ability that targets it; null without a ward paid in mana.</summary>
    public static int? WardCost(GameState state, GameObject obj)
    {
        int? most = null;
        foreach (var ability in Characteristics.AbilitiesOf(state, obj).OfType<TriggeredAbility>())
            if (ability is { Trigger: ObjectEvent { Events: var events }, Effect: UnlessPaid { Payment: PayCost { Cost: PayMana { Symbols: var symbols } } } } && events.Contains("BecomesTarget"))
                most = Math.Max(most ?? 0, ManaCost.Parse(string.Concat(symbols)).ManaValue);
        return most;
    }

    /// <summary>
    /// Whether targeting <paramref name="target"/> with <paramref name="source"/> (a spell being cast, or an ability of a
    /// permanent) would leave its ward unpaid: an opponent's warded permanent, with less mana left after the spell than
    /// the ward asks.
    /// </summary>
    public static bool WardUnaffordable(GameState state, PlayerId me, TargetRef target, ObjectId? source, IrNode slot = null)
    {
        if (target.Object is not { } id || state.Object(id) is not { } obj || obj.Controller == me || WardCost(state, obj) is not { } ward)
            return false;
        var spell = source is { } s && state.Object(s) is { } from
            ? from.Zone is Zone.Hand or Zone.Stack or Zone.Graveyard or Zone.Exile ? from.Card.ManaCost.ManaValue : AbilityMana(state, from, slot)
            : 0;
        return ManaAvailable(state, me) - spell < ward;
    }

    /// <summary>
    /// The mana an activated ability of a permanent costs, for the ability holding <paramref name="slot"/> (its targets are
    /// chosen before its costs are paid, so that mana isn't left for a ward); 0 for a triggered ability, or with no slot.
    /// </summary>
    static int AbilityMana(GameState state, GameObject source, IrNode slot) =>
        slot is null ? 0
        : Characteristics.AbilitiesOf(state, source).OfType<ActivatedAbility>().FirstOrDefault(a => NodeWalker.Nodes(a).Any(n => ReferenceEquals(n, slot))) is { } ability
            ? ability.Costs.OfType<PayMana>().Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).ManaValue)
            : 0;

    /// <summary>
    /// Whether a spell or ability would be wasted on its targets: one of its targets, judged alone (<see cref="TargetIntent"/>),
    /// has no permanent worth it among those it could be. Harm wants an opponent's permanent (or one's own it rescues from
    /// what's aimed at it), help one's own; a permanent its own cost sacrifices or exiles is gone by then (Wasteland,
    /// "destroy target nonbasic land", with only basics across the table: it could only target itself). Targets of
    /// unknown effect, "up to", off the battlefield, or in a modal spell aren't judged.
    /// </summary>
    public static bool Wasted(GameState state, PlayerId me, ObjectId source, IEnumerable<IrNode> roots, bool spendsItself = false)
    {
        foreach (var root in roots)
        {
            if (NodeWalker.Nodes(root).Any(x => x is ChooseModes or ChooseOption))
                continue;
            foreach (var slot in NodeWalker.Nodes(root).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, UpTo: false } && OnBattlefield(x.Filter)))
            {
                var asked = new ChooseTargets(me, "Choose a target", [], 1, 1, source, slot);
                var purpose = TargetIntent.Of(state, asked);
                if (purpose.Intent == Intent.Unknown || !TargetIntent.Alone(state, asked))
                    continue;
                bool Worth(GameObject x) =>
                    purpose.Intent == Intent.Help ? x.Controller == me
                    : x.Controller != me ? Characteristics.Of(state, x) is var traits && !traits.HasKeyword("Hexproof") && !traits.HasKeyword("Shroud")
                    : purpose.Saves && Threatened(state, me, TargetRef.Of(x.Id));
                if (!state.Battlefield.Any(x => !(spendsItself && x.Id == source) && Filters.Matches(state, slot.Filter, x, me, source) && Worth(x)))
                    return true;
            }
        }
        return false;
    }

    /// <summary>Whether a target filter picks permanents by card type ("target nonbasic land", "target creature an opponent controls"), not cards elsewhere, spells or players.</summary>
    static bool OnBattlefield(ObjectFilter filter) =>
        filter is { Kinds: { Count: > 0 } kinds } && kinds.All(k => k.Vocabulary == "CardType") && (filter.Zone is null || filter.Zone.Zone == "Battlefield");

    /// <summary>Whether an activated ability's cost sacrifices or exiles its own permanent.</summary>
    public static bool SpendsItself(ActivatedAbility ability) =>
        ability.Costs.Any(c => c is ActionCost { Action: Sacrifice { Objects: Self } or Exile { Objects: Self } });

    static readonly string[] ShieldKeywords = ["Protection", "Hexproof", "Shroud", "Indestructible"];

    /// <summary>
    /// Whether an instant or sorcery only shields creatures: all it does is give protection, hexproof, shroud or
    /// indestructible (Reverent Mantra: "choose a color. All creatures gain protection from the chosen color until end of turn").
    /// </summary>
    public static bool Shields(CardDefinition card) =>
        (card.IsInstant || card.IsSorcery)
        && card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<Effect>().Where(x => x is not (Sequence or ChooseEffect)).ToList() is { Count: > 0 } effects
        && effects.All(e => e is Pump { Power: null, Toughness: null, Remove: false, Keywords: { Count: > 0 } keywords } && keywords.All(k => ShieldKeywords.Contains(k.Keyword)));

    /// <summary>
    /// Whether the player's creatures face something a shield could stop: an opponent's spell or ability on the stack aimed
    /// at a permanent of its, or an opponent's instant or sorcery (a sweeper); or a fight this combat (its creature blocking,
    /// or attacking and blocked). With none, a shield is cast for nothing.
    /// </summary>
    public static bool UnderThreat(GameState state, PlayerId me)
    {
        var mine = state.Battlefield.Where(x => x.Controller == me && Characteristics.Of(state, x).IsCreature).ToList();
        if (mine.Count == 0)
            return false;
        if (state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object is { } id && state.Object(id) is { Controller: var owner } && owner == me)
            || x.Kind == StackKind.Spell && (x.Spell ?? x.Source) is { } spell && state.Object(spell) is { Card: var card } && (card.IsInstant || card.IsSorcery))))
            return true;
        return state.Step is Step.DeclareBlockers && mine.Any(x => x.Blocking is not null || x.Attacking && state.Battlefield.Any(y => y.Blocks(x.Id)));
    }

    /// <summary>
    /// Whether to keep the land in hand rather than play it: it's the player's last card, and the mana it already has
    /// covers everything its permanents could spend mana on (their abilities, a locked door), so the land adds nothing
    /// this turn but an empty hand.
    /// </summary>
    public static bool HoldLastLand(GameState state, PlayerId me)
    {
        var hand = state.Player(me).Hand;
        if (hand.Count != 1 || state.Object(hand[0]) is not { Card.IsLand: true })
            return false;
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        return lands >= MostManaWanted(state, me);
    }

    /// <summary>
    /// The mana to keep open on its own turn for a flash creature in hand that answers a spell (<see cref="CardRoles.AnswersTheStack"/>):
    /// the costliest of those the mana it could make now pays for; 0 with none.
    /// </summary>
    public static int OpenFor(GameState state, PlayerId me)
    {
        var mana = ManaAvailable(state, me);
        return state.Player(me).Hand.Select(state.Object).Where(x => x is not null && CardRoles.AnswersTheStack(x.Card))
            .Select(x => x.Card.ManaCost.ManaValue).Where(x => x <= mana).DefaultIfEmpty(0).Max();
    }

    /// <summary>The most mana any one thing the player's permanents can do costs: an activated ability's mana, a locked door's cost.</summary>
    static int MostManaWanted(GameState state, PlayerId me)
    {
        var most = 0;
        foreach (var obj in state.Battlefield.Where(x => x.Controller == me))
        {
            foreach (var ability in Characteristics.AbilitiesOf(state, obj).OfType<ActivatedAbility>())
            {
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Any(n => n is AddMana))
                    continue;
                var mana = ability.Costs.OfType<PayMana>().Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).ManaValue)
                    + (ability.Costs.Any(x => x is PayMana { Symbols: var symbols } && symbols.Any(y => y.Contains('X'))) ? 1 : 0);
                most = Math.Max(most, mana);
            }
            if (Game.LockedDoor(obj) is { } door)
                most = Math.Max(most, door.ManaCost.ManaValue);
        }
        return most;
    }
}
