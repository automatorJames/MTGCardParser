using System.Runtime.CompilerServices;
using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>What a spell is for, which decides when a sensible player casts it.</summary>
public enum Role
{
    /// <summary>A permanent: cast on its own main phase (or, with flash, at the end of the opponent's turn).</summary>
    Permanent,
    /// <summary>Counters a spell: cast only in response to an opponent's spell.</summary>
    Counter,
    /// <summary>Destroys, exiles or damages every creature (or every one of a kind): cast when behind on the board.</summary>
    Sweeper,
    /// <summary>Harms a target: cast at a target worth it, before combat or during the opponent's attack.</summary>
    Removal,
    /// <summary>Helps a target creature (+N/+N, untap, regenerate, protection): cast in combat.</summary>
    Trick,
    /// <summary>Draws, looks at or searches for cards: an instant one is cast at the end of the opponent's turn.</summary>
    CardFlow,
    /// <summary>Anything else.</summary>
    Other,
    /// <summary>An ability that makes its own permanent a creature (a creature land): used to attack or to block.</summary>
    Animate,
}

/// <summary>Reads a card's role from its rules: the effects of its spell abilities, worked out once per card.</summary>
public static class CardRoles
{
    static readonly ConditionalWeakTable<CardDefinition, StrongBox<Role>> _known = new();
    static readonly ConditionalWeakTable<IrNode, StrongBox<Role>> _abilities = new();

    public static Role Of(CardDefinition card) => _known.GetValue(card, x => new StrongBox<Role>(Read(x))).Value;

    /// <summary>An activated ability's role, read from its effects the same way (never <see cref="Role.Permanent"/>).</summary>
    public static Role OfAbility(IrNode ability) => _abilities.GetValue(ability, x =>
    {
        var effects = NodeWalker.Nodes(x).OfType<Effect>().ToList();
        if (Animation(x) is not null)
            return new StrongBox<Role>(Role.Animate);
        var role = Read(effects);
        // A pump of the creature itself (firebreathing) is a combat trick too.
        return new StrongBox<Role>(role == Role.Other && effects.Any(e => e is Pump && !Harms(e)) ? Role.Trick : role);
    }).Value;

    /// <summary>The ability's effect that makes its own permanent a creature (a creature land's), or null.</summary>
    public static Animate Animation(IrNode ability) =>
        NodeWalker.Nodes(ability).OfType<Animate>().FirstOrDefault(a => a.Objects is Self && a.Types?.Contains("Creature") == true);

    static readonly ConditionalWeakTable<IrNode, StrongBox<int>> _reach = new();
    static readonly ConditionalWeakTable<CardDefinition, StrongBox<int>> _cardReach = new();

    /// <summary>
    /// The most toughness a removal spell kills through: its largest fixed damage or -N/-N. Destruction, exile, bouncing,
    /// stealing and fighting, and damage of an amount not fixed, count as killing anything (<see cref="int.MaxValue"/>).
    /// </summary>
    public static int Reach(CardDefinition card) =>
        _cardReach.GetValue(card, x => new StrongBox<int>(Reach(x.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes)))).Value;

    /// <summary>The same for an activated ability (a pinger: its damage).</summary>
    public static int Reach(IrNode ability) => _reach.GetValue(ability, x => new StrongBox<int>(Reach(NodeWalker.Nodes(x)))).Value;

    static readonly ConditionalWeakTable<IrNode, StrongBox<bool>> _burns = new();

    /// <summary>Whether its damage can go to a player ("any target").</summary>
    public static bool Burns(CardDefinition card) => card.Abilities.OfType<SpellAbility>().Any(Burns);

    public static bool Burns(IrNode ability) => _burns.GetValue(ability, x => new StrongBox<bool>(NodeWalker.Nodes(x).OfType<DealDamage>().SelectMany(d => d.Portions)
        .Any(p => p.To is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent }
            || p.To is ObjectSelector { Quantifier: Quantifier.Target, Filter.Kinds: { } kinds } && kinds.Any(k => k.Value is "Any" or "Player" or "Opponent")))).Value;

    static int Reach(IEnumerable<IrNode> nodes)
    {
        var all = nodes.ToList();
        // ("If that creature would die this turn, exile it instead": Scorching Dragonfire's exile takes nothing its 3 damage doesn't.)
        var instead = all.OfType<Replacement>().SelectMany(x => NodeWalker.Nodes(x.Instead)).ToHashSet(ReferenceEqualityComparer.Instance);
        var reach = 0;
        foreach (var node in all)
            switch (node)
            {
                case var _ when instead.Contains(node) || node is Effect elsewhere && Elsewhere(elsewhere):
                    break;
                case Destroy or Exile or GainControl or Fight:
                case ChangeZone { To.Zone: not "Battlefield" }:
                    return int.MaxValue;
                case DealDamage damage:
                    foreach (var portion in damage.Portions)
                        reach = portion.Amount is Fixed { Value: var amount } ? Math.Max(reach, amount) : int.MaxValue;
                    break;
                case Pump { Toughness: Fixed { Value: < 0 and var shrink } }:
                    reach = Math.Max(reach, -shrink);
                    break;
                case Pump { Toughness: Negated }:
                    return int.MaxValue;
                case PutCounters { Counters.Kind: { } kind } when kind.StartsWith('-'):
                    return int.MaxValue;
            }
        return reach == 0 ? int.MaxValue : reach;
    }

    static readonly ConditionalWeakTable<CardDefinition, StrongBox<bool>> _reanimates = new();

    /// <summary>Whether the card's spell returns creature cards from a graveyard to the battlefield (Reanimate, Exhume, Animate Dead's kind), on either face.</summary>
    public static bool Reanimates(CardDefinition card) => _reanimates.GetValue(card, x => new StrongBox<bool>(
        (x.Back is { } back ? x.Abilities.Concat(back.Abilities) : x.Abilities).SelectMany(NodeWalker.Nodes).OfType<ChangeZone>()
            .Any(z => z.To?.Zone == "Battlefield" && z.Objects is ObjectSelector { Filter.Zone.Zone: "Graveyard" }))).Value;

    static readonly ConditionalWeakTable<CardDefinition, StrongBox<bool>> _delirium = new();

    /// <summary>Whether the card counts the card types in its player's graveyard, as delirium does.</summary>
    public static bool CountsCardTypes(CardDefinition card) => _delirium.GetValue(card, x => new StrongBox<bool>(
        (x.Back is { } back ? x.Abilities.Concat(back.Abilities) : x.Abilities).SelectMany(NodeWalker.Nodes)
            .Any(n => n is DistinctCount { Aspect: "CardTypes", Among: ObjectSelector { Filter.Zone.Zone: "Graveyard" } }))).Value;

    static readonly ConditionalWeakTable<CardDefinition, StrongBox<bool>> _answers = new();

    /// <summary>
    /// Whether the card is a permanent with flash whose "when this enters" trigger targets a spell or ability on the stack
    /// ("counter target spell"): its worth is the answer, so it's cast in response to something, not on its own turn.
    /// </summary>
    public static bool AnswersTheStack(CardDefinition card) => _answers.GetValue(card, x => new StrongBox<bool>(
        x.Keywords.Contains("Flash") && !x.IsInstant && !x.IsSorcery
        && x.Abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("EntersTheBattlefield")
            && NodeWalker.Nodes(t.Effect).OfType<ObjectSelector>().Any(s => s.Quantifier == Quantifier.Target
                && s.Filter?.Kinds is { Count: > 0 } kinds && kinds.Any(k => k.Value is "Spell" or "Ability" or "ActivatedAbility" or "TriggeredAbility"))))).Value;

    /// <summary>Whether the ability searches a library (a fetch land, a tutor): worth doing at once on its own turn.</summary>
    public static bool Searches(IrNode ability) => NodeWalker.Nodes(ability).Any(x => x is SearchLibrary);

    static readonly ConditionalWeakTable<CardDefinition, StrongBox<bool>> _otherwise = new();

    /// <summary>Whether a counterspell has another mode, of use with no spell to counter ("counter target spell, or manifest dread", Twist Reality).</summary>
    public static bool CountersOrElse(CardDefinition card) => _otherwise.GetValue(card, x => new StrongBox<bool>(
        x.Abilities.OfType<SpellAbility>().Select(a => a.Effect).OfType<ModalEffect>().Any(m => m.Modes.Any(Counters) && m.Modes.Any(y => !Counters(y))))).Value;

    static bool Counters(Mode mode) => NodeWalker.Nodes(mode.Effect).Any(x => x is CounterSpell);

    static Role Read(CardDefinition card)
    {
        if (!card.IsInstant && !card.IsSorcery)
            return Role.Permanent;
        return Read(card.Abilities.OfType<SpellAbility>().SelectMany(x => NodeWalker.Nodes(x)).OfType<Effect>().ToList());
    }

    static Role Read(List<Effect> effects)
    {
        if (effects.Any(x => x is CounterSpell))
            return Role.Counter;
        if (effects.Any(x => Harms(x) && Selects(x, Quantifier.All, Quantifier.Each)))
            return Role.Sweeper;
        var targets = effects.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).DistinctBy(x => x.Binding).ToDictionary(x => x.Binding);
        // (Berserk destroys what it pumped as the turn ends: a trick.)
        var pumps = effects.Any(x => x is Pump && !Harms(x) && Selects(x, Quantifier.Target));
        if (effects.Any(x => Harms(x) && (Selects(x, Quantifier.Target) || !pumps && HarmsNamed(x, targets))))
            return Role.Removal;
        if (effects.Any(x => x is Pump or PutCounters or Untap or Regenerate or GrantAbility or PreventDamage && Selects(x, Quantifier.Target)))
            return Role.Trick;
        if (effects.Any(x => x is Draw or LookAt or SearchLibrary))
            return Role.CardFlow;
        return Role.Other;
    }

    static bool Harms(Effect effect) =>
        effect switch
        {
            _ when Elsewhere(effect) => false,
            Destroy or Exile or DealDamage or Fight or GainControl => true,
            ChangeZone move => move.To?.Zone is not "Battlefield",
            Pump pump => Negative(pump.Power) || Negative(pump.Toughness),
            PutCounters counters => counters.Counters?.Kind is { } kind && kind.StartsWith('-'),
            _ => false,
        };

    /// <summary>Whether it moves cards that aren't on the battlefield: a card returned from the graveyard to hand (Raise Dead) is no removal, nor the top card exiled to be played.</summary>
    static bool Elsewhere(Effect effect) =>
        (effect switch { Exile x => x.Objects, ChangeZone x => x.Objects, _ => null }) is ObjectSelector { Filter.Zone.Zone: { } zone } && zone != "Battlefield";

    /// <summary>
    /// Whether what it harms is a target named before it: "target nonland permanent's owner puts it on the top or bottom of their library" (Vanish from Sight), "choose target creature you
    /// control and target creature an opponent controls … deals damage equal to its power to the creature an opponent controls" (Beastie Beatdown).
    /// </summary>
    static bool HarmsNamed(Effect effect, Dictionary<string, ObjectSelector> targets) =>
        (effect switch
        {
            ChangeZone x => [x.Objects],
            Destroy x => [x.Objects],
            Exile x => [x.Objects],
            DealDamage x => x.Portions.Select(y => y.To),
            _ => Enumerable.Empty<Selector>(),
        }).OfType<Reference>().Any(x => x.Binding is not null && targets.TryGetValue(x.Binding, out var target)
            // (Its own put back in hand, "its owner's": not what it is done to.)
            && target.Filter is not { Zone.Zone: not "Battlefield" } and not { Controller: { Player: PlayerSelector { Kind: PlayerKind.You }, Negated: false } }
            && target.Filter?.Kinds?.Any(k => k.Value is "Spell" or "Player") != true);

    internal static bool Negative(Quantity quantity) => quantity is Fixed { Value: < 0 } or Negated;

    /// <summary>Whether the effect's own object selectors (not those of effects inside it) use one of the quantifiers.</summary>
    static bool Selects(Effect effect, params Quantifier[] quantifiers) =>
        NodeWalker.Nodes(effect).OfType<ObjectSelector>().Any(x => quantifiers.Contains(x.Quantifier));
}
