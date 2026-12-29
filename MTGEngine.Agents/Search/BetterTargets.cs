using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

/// <summary>
/// Which of two of the opponent's creatures is the better one to do something bad to, where that is beyond doubt: at least as good as the other in all that shows, and better in something.
/// Most pairs are neither way round, and nothing is said of them. What a face-down creature is, isn't looked at: it is what it looks like, and may be more.
/// </summary>
public static class BetterTargets
{
    /// <summary>What becomes of the target, as far as it matters to which is the better one.</summary>
    enum Fate
    {
        /// <summary>Not known well enough to say.</summary>
        Unknown,
        /// <summary>Dead, exiled or shuffled away.</summary>
        Gone,
        /// <summary>On the player's side, for a turn or for good.</summary>
        Taken,
        /// <summary>In its owner's hand or on their library: a card to be played again, a token gone.</summary>
        Back,
        /// <summary>There, but tapped, stunned or kept from attacking or blocking.</summary>
        Held,
        /// <summary>There without its abilities, and with other power and toughness where the effect gives them.</summary>
        Stripped,
    }

    /// <summary>Keywords a creature is the worse for.</summary>
    static readonly HashSet<string> Drawbacks = new(StringComparer.OrdinalIgnoreCase) { "Defender", "Decayed", "Vanishing", "Fading", "Echo", "CumulativeUpkeep", "Cumulative upkeep" };

    /// <summary>Whether the first is at least as good a target as the second in every respect and better in one, and the effect does to the first what it does to the second.</summary>
    public static bool Better(GameState state, ChooseTargets prompt, TargetRef one, TargetRef other)
    {
        if (one.Object is not { } first || other.Object is not { } second || first == second || state.Object(first) is not { Zone: Core.Zone.Battlefield } a || state.Object(second) is not { Zone: Core.Zone.Battlefield } b
            || a.Controller == prompt.Player || a.Controller != b.Controller || a.Owner != b.Owner)
            return false;
        var (now, then) = (Characteristics.Of(state, a), Characteristics.Of(state, b));
        // (A land or planeswalker that is a creature as well is more than its body. Two paired, melded or under another's control for now are not looked into.)
        static bool Plain(GameState state, GameObject x, Characteristics traits) => traits.IsCreature && !traits.Types.Contains("Planeswalker") && !traits.Types.Contains("Land") && !x.PhasedOut && x.PairedWith is null
            && !state.ControlEffectList.Any(c => c.Object == x.Id) && !Characteristics.Changes(state, x).Any(c => c.Passing);
        if (!Plain(state, a, now) || !Plain(state, b, then) || Becomes(state, prompt, a, b) is not (not Fate.Unknown and var fate))
            return false;
        // (One face down may turn out to be anything, so it isn't told to be the lesser but beside another face down.)
        if (b.FaceDown && !a.FaceDown)
            return false;
        var alike = a.FaceDown == b.FaceDown && (a.FaceDown || a.Card.Name == b.Card.Name && a.Transformed == b.Transformed) && now.LostAbilities == then.LostAbilities;
        if (fate == Fate.Back && !(alike && Token(a) == Token(b)) || !SameFight(state, a, b) || !SameCounters(a, b))
            return false;
        // Its body, what is left of it this turn as well.
        if (now.Power < then.Power || now.Toughness < then.Toughness || now.Toughness - a.Damage < then.Toughness - b.Damage)
            return false;
        // What it can do in a fight, and may.
        bool Free(GameObject x, Characteristics traits, string what) => CombatPlans.May(state, x, traits, what) && !(what == "Attack" && x.EnteredThisTurn && x.Controller == state.ActivePlayer && !traits.HasKeyword("Haste"));
        if (Free(b, then, "Attack") && !Free(a, now, "Attack") || Free(b, then, "Block") && !Free(a, now, "Block") || a.Tapped && !b.Tapped || Standing.Share(state, a, now) < Standing.Share(state, b, then)
            || !alike && now.Rules.Count > 0 || now.Restrictions.Except(then.Restrictions).Any(x => !x.StartsWith("BeBlocked", StringComparison.Ordinal) && !x.StartsWith("Block", StringComparison.Ordinal)))
            return false;
        bool Bad(string keyword) => Drawbacks.Contains(keyword);
        if (then.Keywords.Any(x => !Bad(x) && !now.Keywords.Contains(x)) || now.Keywords.Any(x => Bad(x) && !then.Keywords.Contains(x)))
            return false;
        // (Ward is paid by who aims at it.)
        if ((Restraint.WardCost(state, a) ?? 0) > (Restraint.WardCost(state, b) ?? 0) || Restraint.WardTakesCard(state, a) && !Restraint.WardTakesCard(state, b))
            return false;
        // Its abilities: those of the same card, or some where the other has none that still does anything.
        var more = alike ? [] : now.Abilities.Where(Does).ToList();
        if (!alike && (then.Abilities.Any(Does) || more.Any(x => Drawback(x, fate))))
            return false;
        // What is attached: nothing of the player's or that holds it down on the first, nothing that helps the second (it goes with it).
        var (on, under) = (state.Battlefield.Where(x => x.AttachedTo == a.Id).ToList(), state.Battlefield.Where(x => x.AttachedTo == b.Id).ToList());
        bool Helps(GameObject x) => x.Controller == a.Controller && (!x.Card.IsAura || TargetIntent.AuraPurpose(state, x, x.Controller).Intent == Intent.Help);
        if (!on.All(Helps) || !under.All(x => x.Card.IsAura && (x.Controller == prompt.Player || TargetIntent.AuraPurpose(state, x, x.Controller).Intent == Intent.Harm)))
            return false;

        var gifted = now.Keywords.Any(x => !Bad(x) && !then.Keywords.Contains(x)) || then.Keywords.Any(x => Bad(x) && !now.Keywords.Contains(x)) || more.Count > 0;
        if (fate == Fate.Stripped)
        {
            // Counters stay on it, so what it loses is told by its base power.
            var (own, theirs) = (now.BasePower ?? now.Power, then.BasePower ?? then.Power);
            return own >= theirs && (gifted || own > theirs && SetsBase(state, prompt));
        }
        return gifted || on.Count > 0 || b.CountersOf("stun") > a.CountersOf("stun") || now.Power > then.Power || now.Toughness > then.Toughness || now.Toughness - a.Damage > then.Toughness - b.Damage || b.Tapped && !a.Tapped
            || Free(a, now, "Attack") && !Free(b, then, "Attack") || Free(a, now, "Block") && !Free(b, then, "Block") || Standing.Share(state, a, now) > Standing.Share(state, b, then);
    }

    /// <summary>What the effect makes of both, where it makes the same of them.</summary>
    static Fate Becomes(GameState state, ChooseTargets prompt, GameObject a, GameObject b)
    {
        if (prompt.Source is not { } id || (state.Object(id) ?? state.LastKnownOf(id)) is not { } source)
            return Fate.Unknown;
        var purpose = TargetIntent.Of(state, prompt);
        if (purpose.Intent != Intent.Harm)
            return Fate.Unknown;
        var says = source.Card.Abilities.SelectMany(NodeWalker.Nodes).ToList();
        // What it does by the target's power, toughness or mana value may be to its controller's good (life gained as it goes), and a spell may cost less for a tapped one.
        if (prompt.Slot is ObjectSelector { Binding: { } binding } && says.Any(x => x is CharacteristicOf { Of: Reference { Binding: var of } } && of == binding)
            || a.Tapped != b.Tapped && says.Any(x => x is CostModification { Spells: Self, Condition: not null }))
            return Fate.Unknown;
        bool Out() => TargetIntent.TakesOut(state, prompt, a) && TargetIntent.TakesOut(state, prompt, b);
        var effect = TargetIntent.EffectOf(state, prompt);
        if (effect is PlayerDoes { Effect: var done })
            effect = done;
        if (effect is null)
        {
            if (source is not { Card.IsAura: true, Zone: not Core.Zone.Battlefield })
                return Fate.Unknown;
            return says.Any(x => x is GainControl) ? Fate.Taken
                : says.Any(x => x is LoseAllAbilities) ? Fate.Stripped
                : says.Any(x => x is DoesntUntap || x is CombatRestriction { Cant: { } cant } && (cant.Contains("Attack") || cant.Contains("Block"))) ? Fate.Held : Fate.Unknown;
        }
        return effect switch
        {
            Destroy or Exile or ShuffleInto => Out() ? Fate.Gone : Fate.Unknown,
            // (Of a creature's own power, or by how many cards there are in hand, it isn't told here.)
            DealDamage => purpose.Damage is not null && Out() ? Fate.Gone : Fate.Unknown,
            Pump => purpose.Shrinks is not null && Out() ? Fate.Gone : Fate.Unknown,
            GainControl => Fate.Taken,
            ChangeZone { To.Zone: "Hand" or "Library" } => Fate.Back,
            // (Tapped already, a tap alone does nothing to it.)
            Tap => purpose.Locks || !a.Tapped && !b.Tapped ? Fate.Held : Fate.Unknown,
            DoesntUntap => Fate.Held,
            CombatRestriction { Cant: { } cant } => cant.Contains("Attack") || cant.Contains("Block") ? Fate.Held : Fate.Unknown,
            LoseAllAbilities => Fate.Stripped,
            _ => Fate.Unknown,
        };
    }

    static bool SetsBase(GameState state, ChooseTargets prompt) =>
        prompt.Source is { } id && (state.Object(id) ?? state.LastKnownOf(id)) is { } source && source.Card.Abilities.SelectMany(NodeWalker.Nodes).Any(x => x is Animate { BaseStats: not null } or Pump { BaseStats: not null });

    static bool Token(GameObject x) => x.Card.IsToken;

    /// <summary>Whether neither is in a fight the other isn't in: both at home, or both attacking the same and blocked by nothing.</summary>
    static bool SameFight(GameState state, GameObject a, GameObject b) =>
        a.Attacking == b.Attacking && Equals(a.AttackTarget, b.AttackTarget) && a.Blocking is null && b.Blocking is null && !state.Battlefield.Any(x => x.Blocks(a.Id) || x.Blocks(b.Id));

    /// <summary>Whether the counters that aren't power and toughness are the same, no more stun counters on the first than on the second.</summary>
    static bool SameCounters(GameObject a, GameObject b) =>
        a.CounterMap.Keys.Union(b.CounterMap.Keys).Where(x => Characteristics.StatCounter(x) is null && !Characteristics.KeywordCounters.Contains(x))
            .All(x => x == "stun" ? a.CountersOf(x) <= b.CountersOf(x) : a.CountersOf(x) == b.CountersOf(x));

    /// <summary>Whether an ability does something for a creature that is on the battlefield already, besides its keywords (which are compared by themselves).</summary>
    static bool Does(Ability ability) => ability switch
    {
        KeywordLine line => line.Other is { Count: > 0 },
        TriggeredAbility { Trigger: ObjectEvent { Subject: Self, Events: { } events } } => events.Any(x => x is not ("EntersTheBattlefield" or "Enters" or "Entered" or "Cast")),
        _ => true,
    };

    /// <summary>
    /// Whether an ability may make the creature no better for having it: one that costs its controller something, keeps it from fighting, or, where the creature goes,
    /// does something as it does (or as it's aimed at or damaged).
    /// </summary>
    static bool Drawback(Ability ability, Fate fate)
    {
        if (ability is TriggeredAbility { Trigger: ObjectEvent { Events: { } events } } && events.Any(x => x.Contains("Target", StringComparison.Ordinal)
            || fate is Fate.Gone or Fate.Back && (x.Contains("Dies", StringComparison.Ordinal) || x.Contains("Leaves", StringComparison.Ordinal) || x.Contains("Graveyard", StringComparison.Ordinal) || x.Contains("Exile", StringComparison.Ordinal) || x.Contains("DealtDamage", StringComparison.Ordinal))))
            return true;
        static bool You(IrNode who) => who is PlayerSelector { Kind: PlayerKind.You };
        return NodeWalker.Nodes(ability).Any(x => x switch
        {
            Sacrifice or UnlessPaid or GameOutcome => true,
            LoseLife lost => You(lost.Player),
            Discard discarded => You(discarded.Player),
            DealDamage dealt => dealt.Portions.Any(p => You(p.To)),
            GainControl gained => !You(gained.Player),
            CombatRestriction { Objects: Self, Cant: { } cant } => cant.Any(c => !c.StartsWith("BeBlocked", StringComparison.Ordinal)),
            _ => false,
        });
    }
}
