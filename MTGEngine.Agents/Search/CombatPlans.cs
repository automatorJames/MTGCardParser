using MTGEngine.Agents.Evaluation;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

/// <summary>
/// A handful of sensible ways to attack or block, for a search to try. Copies of the game can't be made during combat,
/// but the player choosing an action just before attackers (or blockers) are declared can try "pass, then attack (or
/// block) like this" as separate candidates, and keep the plan that does best for when the declaration comes.
/// Which creatures could attack or block is judged roughly here (tapped, summoning sick, defender, flying against
/// flying or reach); a plan is cut down to what's legal when it's used.
/// </summary>
public static partial class CombatPlans
{
    const int MaxPlans = 8;

    /// <summary>Attack plans for <paramref name="me"/>: none, all, those safe from the blockers, the evasive ones, and every subset of up to three attackers.</summary>
    /// <param name="subsets">Off, as it was while each subset was read only after the loop had ended, every one of them empty.</param>
    /// <param name="partial">With four attackers or more, some of them too (<see cref="Partial"/>).</param>
    public static List<ImmutableHashSet<ObjectId>> Attacks(GameState state, PlayerId me, bool subsets = true, bool partial = false, bool tappers = false)
    {
        List<(GameObject Object, Characteristics Traits)> kept = [];
        var exalted = state.Battlefield.Any(x => x.Controller == me && Characteristics.Of(state, x).HasKeyword("Exalted"));
        var attackers = state.Battlefield
            .Where(x => x.Controller == me)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => CanAttack(state, x.Object, x.Traits))
            .Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, x.Traits, alone: true)))
            .Where(x => WorthAttacking(x.Traits, exalted))
            .ToList();
        // (Those a blocker would eat, but for a card in hand.)
        List<((GameObject Object, Characteristics Traits) Attacker, List<(GameObject Object, Characteristics Traits)> Eaters)> needy = [];
        if (attackers.Count == 0)
            return [];
        var able = attackers;
        var blockers = Blockers(state, x => x != me);
        bool Evasive((GameObject Object, Characteristics Traits) a) => TooFew(state, blockers, a);
        // A creature worth more for what it taps to do than for its damage (Mother of Runes, Whipcorder) stays home when a
        // blocker could kill it: attacking taps it, so it can't protect or tap anything, and it trades with a mana dork.
        // Unless the attack could win: all the attackers' power reaching the opponent's life.
        var life = state.OpponentsOf(me).Select(p => state.Player(p).Life).DefaultIfEmpty(0).Min();
        var totalPower = attackers.Sum(x => Math.Max(0, x.Traits.Power));
        // Or all the attackers' poison reaching ten (Phyrexian Mite's toxic 1 against a player at 9 poison).
        var totalPoison = attackers.Sum(x => PoisonDealt(x.Traits));
        if (totalPower < life && totalPoison < PoisonLeft(state, me))
        {
            // A tap-utility creature (Mother of Runes, Whipcorder, Giant Killer) stays home whenever one or more blockers
            // together can kill it (e.g. a 1/2 Giant Killer facing two 1/1 tokens), not just a single blocker.
            // (Tappers: weighed all the same, alone and with the others, where no one blocker eats it: Twitching Doll, a 4/3 lifelinker whose
            // Baseball Bat taps a blocker as it attacks, stayed home from a 2/2 and a 1/1 turn after turn.)
            kept = !tappers ? [] : attackers.Where(x => AtRisk(state, blockers, x) && !blockers.Any(b => CanBlock(state, b, x) && Kills(state, b, x) && Survives(state, b, x))).OrderByDescending(x => x.Traits.Power).Take(2).ToList();
            attackers = attackers.Where(x => !AtRisk(state, blockers, x)).ToList();
            // Don't feed a non-evasive creature with no dies trigger into a blocker that kills it and survives
            // (Creeping Peeper 2/1 and Appendage Amalgam 3/2 into Erratic Apparition 1/3 and Clammy Prowler 2/5, or
            // Raffine's Informant 3/2 into an Etched Champion 2/2 with protection from all colors), unless a card in hand
            // helps against that blocker or the attack is lethal.
            if (blockers.Count > 0)
            {
                foreach (var x in attackers)
                    if (!Evasive(x) && !HasDiesTrigger(x.Traits) && !AttacksForEffect(x.Traits, riskingCreature: true) && !x.Traits.HasKeyword("Indestructible")
                        && blockers.Where(b => CanBlock(state, b, x) && Kills(state, b, x) && Survives(state, b, x)).ToList() is { Count: > 0 } eaters)
                        needy.Add((x, eaters));
                attackers = attackers.Where(x => needy.All(n => n.Attacker.Object.Id != x.Object.Id) || Saved(state, me, [.. needy.Where(n => n.Attacker.Object.Id == x.Object.Id)]).Count > 0).ToList();
            }
        }
        if (attackers.Count == 0 && kept.Count == 0)
            return [];

        List<IEnumerable<ObjectId>> plans =
        [
            [],
            attackers.Select(x => x.Object.Id),
            attackers.Where(x => Evasive(x) || blockers.All(b => !CanBlock(state, b, x) || !Kills(state, b, x))).Select(x => x.Object.Id),
            attackers.Where(x => Evasive(x)).Select(x => x.Object.Id),
        ];
        if (subsets && attackers.Count <= 3)
            for (var mask = 1; mask < 1 << attackers.Count; mask++)
            {
                var chosen = mask;
                plans.Add(attackers.Where((_, i) => (chosen & (1 << i)) != 0).Select(x => x.Object.Id));
            }
        else if (partial && attackers.Count > 3)
            plans.AddRange(Partial(state, me, attackers.Select(x => x.Object).ToList()));
        foreach (var x in kept)
            plans.AddRange([[x.Object.Id], attackers.Select(a => a.Object.Id).Append(x.Object.Id)]);
        // One that can't attack alone takes along the creature least missed, where the others are kept home: Toby's 4/4 Beast never attacked, for a
        // blocker would have eaten Toby, and the only attack weighed was the Beast's alone, which is none.
        if (attackers is [var lone] && NotAlone(lone.Traits, "Attack") && able.Where(x => x.Object.Id != lone.Object.Id).ToList() is { Count: > 0 } company)
            plans.Add([lone.Object.Id, company.MinBy(x => BodyValue(x.Object, x.Traits)).Object.Id]);
        // A land animated for the turn (Faerie Conclave) is no blocker on the opponent's turn: with nothing that could block
        // and kill it, it attacks in every plan, the animation's mana not wasted. (Not a land lying face down: it stays a creature, and may be wanted home.)
        var free = attackers.Where(x => x.Object.Card.IsLand && !x.Object.Card.IsCreature && !x.Object.FaceDown
            && (Evasive(x) || blockers.All(b => !CanBlock(state, b, x) || !Kills(state, b, x)))).Select(x => x.Object.Id).ToList();
        // ("This token can't attack or block alone": sent by itself Toby's Beast stays home.)
        // (And a card in hand goes with one of them: two that need it don't go together. Those with menace aren't counted, as in Fed: how many of them there are blockers for is another matter.)
        ImmutableHashSet<ObjectId> Helped(ImmutableHashSet<ObjectId> attack) => needy.Where(n => attack.Contains(n.Attacker.Object.Id) && Fewest(state, n.Attacker) == 1).ToList() is { Count: > 1 } many
            ? attack.Except(many.Select(n => n.Attacker.Object.Id).Except(Saved(state, me, many))) : attack;
        return Distinct(plans.Select(x => Helped(x.Concat(free).ToImmutableHashSet())).Where(x => x.Count != 1 || !NotAlone(able.First(a => x.Contains(a.Object.Id)).Traits, "Attack")));
    }

    /// <summary>Whether two attack because one of them can't alone.</summary>
    public static bool TakenAlong(GameState state, IReadOnlyCollection<ObjectId> attack) =>
        attack.Count == 2 && attack.Any(x => state.Object(x) is { } obj && NotAlone(Characteristics.Of(state, obj), "Attack"));

    /// <summary>Whether the creature can't attack, or block, alone.</summary>
    static bool NotAlone(Characteristics traits, string action) => traits.Rules.Any(r => r.Cant == action && r.Modifiers?.Contains("Alone") == true);

    /// <summary>
    /// The most +1/+1 counters the attackers could still get from "sacrifice an artifact: put a +1/+1 counter on this
    /// creature": their controller's artifacts other than the one growing (each sacrificed once).
    /// </summary>
    static int SacrificeGrowth(GameState state, IReadOnlyList<(GameObject Object, Characteristics Traits)> attackers)
    {
        var growers = attackers.Where(a => a.Traits.Abilities.OfType<ActivatedAbility>().Any(x => x is { Effect: PutCounters { Objects: Self, Counters.Kind: "+1/+1" } }
            && x.Costs.OfType<ActionCost>().Any(c => c.Action is Sacrifice { Objects: ObjectSelector { Filter.Kinds: var kinds } } && kinds?.Any(k => k.Value == "Artifact") == true))).ToList();
        if (growers.Count == 0)
            return 0;
        var owner = growers[0].Object.Controller;
        return Math.Max(0, state.Battlefield.Count(x => x.Controller == owner && Characteristics.Of(state, x).Types.Contains("Artifact")) - 1);
    }

    /// <summary>The poison counters a creature's combat damage to a player gives: infect's damage, plus toxic's counters.</summary>
    static int PoisonDealt(Characteristics traits)
    {
        if (traits.Power <= 0)
            return 0;
        var infect = traits.HasKeyword("Infect") ? traits.Power * (traits.HasKeyword("DoubleStrike") ? 2 : 1) : 0;
        var toxic = traits.Keywords.Where(x => x.StartsWith("Toxic:", StringComparison.Ordinal)).Sum(x => int.TryParse(x[6..], out var n) ? n : 0);
        return infect + toxic * (traits.HasKeyword("DoubleStrike") ? 2 : 1);
    }

    /// <summary>How many more poison counters the nearest opponent can take before losing.</summary>
    static int PoisonLeft(GameState state, PlayerId me) =>
        state.OpponentsOf(me).Select(p => Math.Max(0, 10 - state.Player(p).Poison)).DefaultIfEmpty(10).Min();

    /// <summary>For an audit: whether it is worth more for what it taps to do (see <see cref="TapUtility"/>).</summary>
    internal static bool StaysForItsTap(GameState state, GameObject x) => TapUtility(Characteristics.Of(state, x));

    /// <summary>Whether the creature has an ability, not a mana ability, with {T} in its cost: what it does untapped.</summary>
    static bool TapUtility(Characteristics traits) =>
        traits.Abilities.OfType<ActivatedAbility>().Any(a => a.Costs.Any(c => c is TapSelf) && !MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect).Any(n => n is AddMana));

    /// <summary>Whether it is worth more for what it taps to do than for its damage, and the blockers together could kill it.</summary>
    static bool AtRisk(GameState state, List<(GameObject Object, Characteristics Traits)> blockers, (GameObject Object, Characteristics Traits) x) =>
        TapUtility(x.Traits) && !TooFew(state, blockers, x) && !x.Traits.HasKeyword("Indestructible")
        && (blockers.Any(b => CanBlock(state, b, x) && Kills(state, b, x))
            || blockers.Where(b => CanBlock(state, b, x) && !Keywords.ProtectedFrom(state, x.Object, x.Traits, b.Object)).Sum(b => (long)BlockDamage(b.Traits)) >= Lethal(x));

    /// <summary>Whether <paramref name="attacker"/> is one the attacks to weigh had left home for what it taps to do (see <see cref="Attacks"/>).</summary>
    public static bool RisksItsTap(GameState state, PlayerId me, ObjectId attacker) =>
        state.Object(attacker) is { } x && AtRisk(state, Blockers(state, y => y != me), (x, AsItAttacks(state, x, Characteristics.Of(state, x), alone: true)));

    /// <summary>
    /// Whether these can't block the attacker, for none of them could or for it takes more than there are: three Gremlins with menace stayed home
    /// from a lone 2/2.
    /// </summary>
    static bool TooFew(GameState state, IEnumerable<(GameObject Object, Characteristics Traits)> blockers, (GameObject Object, Characteristics Traits) attacker) =>
        blockers.Count(b => CanBlock(state, b, attacker)) < Fewest(state, attacker);

    /// <summary>As <see cref="Game.FewestBlockers"/>, with the menace its attack gives it.</summary>
    static int Fewest(GameState state, (GameObject Object, Characteristics Traits) attacker) =>
        Math.Max(Game.FewestBlockers(state, attacker.Object), attacker.Traits.HasKeyword("Menace") ? 2 : 1);

    /// <summary>Which of the opponent's creatures can block which of the player's attackers, and how many it takes, as words to compare.</summary>
    public static string WaysToBlock(GameState state, PlayerId me)
    {
        var blockers = Blockers(state, x => x != me);
        return string.Join("; ", state.Battlefield.Where(x => x.Controller == me && x.Attacking).OrderBy(x => x.Id.Value).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Select(a => $"{a.Object.Id.Value} {Fewest(state, a)}: {string.Join(" ", blockers.Where(b => CanBlock(state, b, a)).Select(b => b.Object.Id.Value).Order())}"));
    }

    /// <summary>Whether the rules let the creature attack this turn, its controller's (or their next, for what is <paramref name="later"/> untapped and no longer new).</summary>
    public static bool CanAttack(GameState state, GameObject creature, Characteristics traits, bool later = false) =>
        traits.IsCreature && (later || !creature.Tapped && (!creature.EnteredThisTurn || traits.HasKeyword("Haste") || traits.Cant("AttackAsThoughHaste")))
        && (!traits.HasKeyword("Defender") || traits.Cant("AttackDespiteDefender")) && May(state, creature, traits, "Attack");

    /// <summary>The creatures that could block now: untapped and allowed to. One that can't block alone, with no other, is none (Toby's Beast).</summary>
    static List<(GameObject Object, Characteristics Traits)> Blockers(GameState state, Func<PlayerId, bool> whose)
    {
        var able = state.Battlefield.Where(x => whose(x.Controller)).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => x.Traits.IsCreature && (!x.Object.Tapped || x.Traits.Cant("BlockTapped")) && MayBlock(state, x.Object, x.Traits)).ToList();
        if (able is [var lone] && NotAlone(lone.Traits, "Block"))
            able.Clear();
        return able;
    }

    /// <summary>What the plans take the player's creatures that can attack now to be. For the check against the engine (<see cref="ShorthandCheck"/>) and tests, as <see cref="Foresee"/>.</summary>
    public static IEnumerable<ObjectId> AbleToAttack(GameState state, PlayerId me) =>
        state.Battlefield.Where(x => x.Controller == me && CanAttack(state, x, Characteristics.Of(state, x))).Select(x => x.Id);

    /// <summary>
    /// What the plans make of <paramref name="attacker"/> attacking alone and blocked by <paramref name="blocker"/> alone (null: by nothing): whether it can be, who dies, and
    /// the damage that comes through.
    /// </summary>
    public static (bool Blocks, bool AttackerDies, bool BlockerDies, int Through) Foresee(GameState state, GameObject attacker, GameObject blocker)
    {
        var a = (Object: attacker, Traits: attacker.Attacking ? Characteristics.Of(state, attacker) : AsItAttacks(state, attacker, Characteristics.Of(state, attacker), alone: true));
        if (blocker is null)
            return (false, false, false, Dealt(a.Traits));
        var b = (Object: blocker, Traits: Characteristics.Of(state, blocker));
        var blockers = Blockers(state, x => x == blocker.Controller);
        return (blockers.Any(x => x.Object.Id == blocker.Id) && CanBlock(state, b, a) && !TooFew(state, blockers, a), Kills(state, b, a), Kills(state, a, b), Trampled(state, a.Traits, [blocker]));
    }

    static bool CanBlock(GameState state, (GameObject Object, Characteristics Traits) blocker, (GameObject Object, Characteristics Traits) attacker) =>
        Game.CouldBlock(state, blocker.Object, attacker.Object, blocker.Traits, attacker.Traits);

    /// <summary>The damage that would still kill it: its toughness, less what is marked on it (a 3/3 that took 2 dies to a 1/1).</summary>
    static int Lethal((GameObject Object, Characteristics Traits) creature) => Game.LethalThreshold(creature.Traits) - creature.Object.Damage;

    /// <summary>The combat damage it deals unblocked: its power (its toughness, by a rule that says so), twice with double strike.</summary>
    internal static int Dealt(Characteristics traits) => Math.Max(0, Game.CombatDamageOf(traits)) * (traits.HasKeyword("DoubleStrike") ? 2 : 1);

    /// <summary>What a blocked attacker deals past these blockers: with trample, all but what is lethal to them, one each with deathtouch.</summary>
    static int Trampled(GameState state, Characteristics attacker, IEnumerable<GameObject> blockers) =>
        attacker.HasKeyword("Trample") ? Math.Max(0, Dealt(attacker) - blockers.Sum(b => Game.LethalDamage(state, b, attacker.HasKeyword("Deathtouch")) ?? 0)) : 0;

    /// <summary>
    /// Whether it kills the other in a fight. A double striker deals its damage twice: a 2/1 double striker blocking a 6/3 kills it (and dies), a trade.
    /// Protection prevents the damage, and indestructible survives it (Etched Champion blocking Raffine's Informant). And one that strikes first and kills takes no
    /// damage back (a 4/3 double striker blocking a 6/3 is unhurt; it was judged a trade, so a sensible player was expected not to block).
    /// </summary>
    static bool Kills(GameState state, (GameObject Object, Characteristics Traits) by, (GameObject Object, Characteristics Traits) victim) =>
        Strikes(state, by, victim, BlockDamage(by.Traits)) && !(First(victim.Traits) && !First(by.Traits) && Strikes(state, victim, by, Game.CombatDamageOf(victim.Traits)));
    static bool Strikes(GameState state, (GameObject Object, Characteristics Traits) by, (GameObject Object, Characteristics Traits) victim, int damage) =>
        damage > 0 && !victim.Traits.HasKeyword("Indestructible") && !Keywords.ProtectedFrom(state, victim.Object, victim.Traits, by.Object)
        && (by.Traits.HasKeyword("Deathtouch") || damage >= Lethal(victim));
    static bool First(Characteristics c) => c.HasKeyword("FirstStrike") || c.HasKeyword("DoubleStrike");
    static bool Survives(GameState state, (GameObject Object, Characteristics Traits) creature, (GameObject Object, Characteristics Traits) other) => !Kills(state, other, creature);

    /// <summary>
    /// The creatures fighting this one now, the blocks declared and no damage dealt yet: those blocking it, or the attacker it blocks (with <paramref name="alone"/>,
    /// only where no other blocks that one too, for its damage may go to the other).
    /// </summary>
    static List<(GameObject Object, Characteristics Traits)> Foes(GameState state, GameObject it, bool alone = false) => state.Step != Step.DeclareBlockers ? []
        : [.. state.Battlefield.Where(x => it.Attacking ? x.Blocks(it.Id) : it.Blocks(x.Id) && !(alone && state.Battlefield.Any(y => y.Id != it.Id && y.Blocks(x.Id)))).Select(x => (x, Characteristics.Of(state, x)))];

    /// <summary>
    /// Whether that much damage (or toughness taken) kills it: what's marked on it counts, and what the fight it's in will deal it (2 damage at Arabella, a 1/3, do nothing, but
    /// at Arabella blocked by a 1/1 they kill her).
    /// </summary>
    public static bool Finishes(GameState state, GameObject it, Characteristics traits, int amount)
    {
        var left = Lethal((it, traits));
        if (left <= amount || amount <= 0)
            return left <= amount;
        // (Not from one it kills first.)
        return left <= amount + Foes(state, it, alone: true)
            .Where(x => !Keywords.ProtectedFrom(state, it, traits, x.Object) && !(First(traits) && !First(x.Traits) && Strikes(state, (it, traits), x, Game.CombatDamageOf(traits))))
            .Sum(x => x.Traits.HasKeyword("Deathtouch") && Dealt(x.Traits) > 0 ? left : Dealt(x.Traits));
    }

    /// <summary>Whether it dies in the fight it's in and takes no one with it: nothing is gained by removing it first.</summary>
    public static bool DiesAnyway(GameState state, GameObject it, Characteristics traits) =>
        Foes(state, it, alone: true) is { Count: > 0 } foes && foes.Any(x => Kills(state, x, (it, traits)))
        && !Foes(state, it).Any(x => Kills(state, (it, traits), x)) && !(it.Attacking && Trampled(state, traits, foes.Select(x => x.Object)) > 0);

    /// <summary>What a card taps as a creature attacks: itself, or the creature it is attached to (Baseball Bat: "whenever equipped creature attacks, tap up to one target creature").</summary>
    sealed class AttackTaps(CardDefinition card)
    {
        public readonly (ObjectFilter Filter, int Count)[] Own = Of(card, x => x is Self), Worn = Of(card, x => x is ObjectSelector { Quantifier: Quantifier.Attached });

        // (Only what comes for nothing: not a tap to be paid for, nor one with a condition.)
        static (ObjectFilter, int)[] Of(CardDefinition card, Func<Selector, bool> subject) => [.. card.Abilities.OfType<TriggeredAbility>()
            .Where(t => t.If is null && t.Trigger is ObjectEvent { Events: var events } on && events.Contains("Attacks") && subject(on.Subject))
            .SelectMany(t => t.Effect is Sequence all ? all.Steps : [t.Effect]).OfType<Tap>().Select(x => x.Objects).OfType<ObjectSelector>()
            .Where(x => x.Quantifier == Quantifier.Target && x.Filter is not null && x.Filter.Controller?.Player is null or PlayerSelector { Kind: not PlayerKind.You } && x.Count is null or Fixed)
            // (Asked of the defending player's creatures only, and before there is a defending player.)
            .Select(x => (x.Filter with { Controller = null }, x.Count is Fixed n ? n.Value : 1))];
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, AttackTaps> _attackTaps = new();

    /// <summary>What an ability gives to attackers as a creature attacks: the pump (+1/+1 counters as one), and the conditions it comes under. Most have none.</summary>
    static IReadOnlyList<(IReadOnlyList<Condition> If, Pump Pump)> GivesAttackers(TriggeredAbility ability)
    {
        static IEnumerable<(IReadOnlyList<Condition> If, Pump Pump)> Steps(Effect effect, IReadOnlyList<Condition> given) => effect switch
        {
            Pump { Remove: false, BaseStats: null, ChoiceOf: null } pump => [(given, pump)],
            PutCounters { Counters: { Kind: "+1/+1", Count: var count } } counters => [(given, new Pump(counters.Objects, count ?? new Fixed(1), count ?? new Fixed(1)))],
            Sequence all => all.Steps.SelectMany(x => Steps(x, given)),
            Conditional { If: { } condition } then => Steps(then.Then, [.. given, condition]),
            _ => [],
        };
        return _givesAttackers.GetValue(ability, t => t.Trigger is ObjectEvent { Events: var events, UnderControlOf: null, Only: null, Other: null } && events.Any(x => x is "Attacks" or "AttacksOrBlocks" or "AttacksAlone")
            || t.Trigger is PlayerEvent { Event: "Attacks", Player: PlayerSelector { Kind: PlayerKind.You }, Timing: null }
            ? [.. Steps(t.Effect, [.. new[] { t.If, (t.Trigger as ObjectEvent)?.While }.Where(x => x is not null)])] : []);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriggeredAbility, IReadOnlyList<(IReadOnlyList<Condition> If, Pump Pump)>> _givesAttackers = new();

    /// <summary>
    /// The creature as it will be once it attacks and what triggers then has resolved: Hand That Feeds with its +2/+0 and menace, or any attacker beside Most Valuable
    /// Slayer with +1/+0 and first strike. Only what comes for sure, from what its controller has on the battlefield.
    /// </summary>
    /// <param name="chosen">Also what goes to one attacker its controller picks: true for a creature judged by itself, false among others, of which only one can have it.</param>
    /// <param name="alone">Also what comes to one that attacks alone (Widow's Walk's +1/+0 and deathtouch).</param>
    static Characteristics AsItAttacks(GameState state, GameObject attacker, Characteristics traits, bool chosen = true, bool alone = false)
    {
        foreach (var source in state.Battlefield)
        {
            if (source.Controller != attacker.Controller)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(state, source).OfType<TriggeredAbility>())
            foreach (var (conditions, pump) in GivesAttackers(ability))
            {
                var on = ability.Trigger;
                if (!alone && on is ObjectEvent { Events: [ "AttacksAlone" ] })
                    continue;
                var ctx = EffectContext.Snapshot(state, source.Controller, source.Id) with { Subject = TargetRef.Of(attacker.Id), TriggerSubject = TargetRef.Of(attacker.Id) };
                // (An attacker, as those it is asked about here are: they aren't yet.)
                bool Fits(ObjectSelector creatures) => !(creatures.Other && source.Id == attacker.Id) && (creatures.Filter is null || Filters.Matches(state, creatures.Filter with {
                    Qualifiers = creatures.Filter.Qualifiers?.Where(x => x.Quality != "Attacking" || x.Negated).ToList() }, attacker, source.Controller, source.Id));
                var fires = on is not ObjectEvent { Subject: var subject } || subject switch
                {
                    Self => source.Id == attacker.Id,
                    ObjectSelector { Quantifier: Quantifier.Attached } => source.AttachedTo == attacker.Id,
                    ObjectSelector { Quantifier: Quantifier.Any } any => Fits(any),
                    _ => false,
                };
                var reaches = pump.Objects switch
                {
                    Self => source.Id == attacker.Id,
                    Reference { Binding: var named } => on is ObjectEvent { Subject: ObjectSelector { Binding: var told } } && named == told,
                    ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } all => Fits(all),
                    ObjectSelector { Quantifier: Quantifier.Target } target => chosen && Fits(target),
                    _ => false,
                };
                if (!fires || !reaches || !conditions.All(x => Conditions.Evaluate(x, ctx) == true))
                    continue;
                var times = pump.PerEach is null ? 1 : Quantities.Evaluate(pump.PerEach, ctx) ?? 0;
                int Amount(Quantity amount) => amount is null ? 0 : times * (Quantities.Evaluate(amount, ctx) ?? 0);
                traits = traits with { Power = traits.Power + Amount(pump.Power), Toughness = traits.Toughness + Amount(pump.Toughness), Keywords = traits.Keywords.Union(pump.Keywords?.Select(x => CardDefinition.Normalize(x.Keyword)) ?? []) };
            }
        }
        return traits;
    }

    /// <summary>Whether no blocker could both block it and kill it.</summary>
    static bool Safe(GameState state, PlayerId me, (GameObject Object, Characteristics Traits) attacker, IReadOnlyList<(GameObject Object, Characteristics Traits)> blockers) =>
        TooFew(state, blockers, attacker) || LeftToBlock(state, me, attacker.Object, attacker.Traits, blockers.Where(b => CanBlock(state, b, attacker))).All(b => Survives(state, attacker, b));

    /// <summary>
    /// Whether what an attack trigger gives to one attacker (<paramref name="slot"/>, its target) is what makes this one safe: Most Valuable Slayer's first strike went to Slayer
    /// itself, a 2/4 no blocker could kill, and the Grizzly Bears beside it died.
    /// </summary>
    public static bool MadeSafe(GameState state, PlayerId me, ObjectId? source, IrNode slot, ObjectId attacker)
    {
        if (state.Step != Step.DeclareAttackers || slot is null || source is not { } from || state.Object(from) is not { Zone: Core.Zone.Battlefield } giver || state.Object(attacker) is not { Attacking: true } sent || sent.Controller != me
            || !Characteristics.AbilitiesOf(state, giver).OfType<TriggeredAbility>().Any(a => GivesAttackers(a).Any(x => ReferenceEquals(x.Pump.Objects, slot))))
            return false;
        var (traits, blockers) = (Characteristics.Of(state, sent), Blockers(state, x => x != me));
        return !Safe(state, me, (sent, AsItAttacks(state, sent, traits, chosen: false)), blockers) && Safe(state, me, (sent, AsItAttacks(state, sent, traits)), blockers);
    }

    /// <summary>
    /// The blockers, the worst first, that are left when the attacker's own attack has tapped what it can: a Veteran Survivor with Baseball
    /// Bat stayed home from the one blocker the Bat would have tapped.
    /// </summary>
    static IEnumerable<(GameObject Object, Characteristics Traits)> LeftToBlock(GameState state, PlayerId me, GameObject attacker, Characteristics traits, IEnumerable<(GameObject Object, Characteristics Traits)> blockers)
    {
        var taps = TapsAsItAttacks(state, attacker, traits);
        if (taps.Count == 0)
            return blockers;
        var left = blockers.ToList();
        foreach (var (filter, count, source) in taps)
            for (var n = 0; n < count && left.FindIndex(b => Filters.Matches(state, filter, b.Object, me, source)) is var hit and >= 0; n++)
                left.RemoveAt(hit);
        return left;
    }

    /// <summary>
    /// Whether an attacker is still offered to blockers once the others attacking with it have tapped what they can: Flesh Burrower stayed at home from the face-down 2/2 that the Baseball Bat on the other
    /// Burrower was about to tap, the only blocker there was. Each tap takes the blocker without which the fewest are offered; true for all where nothing is tapped, but not for a creature borrowed for the turn.
    /// </summary>
    public static Func<ObjectId, bool> StillOffered(GameState state, PlayerId me, IReadOnlyCollection<ObjectId> attack, bool fed, bool tappers, bool trades, bool doubled)
    {
        var taps = attack.Select(state.Object).Where(x => x is not null).SelectMany(x => TapsAsItAttacks(state, x, Characteristics.Of(state, x)).Select(t => (t.Filter, t.Count, t.Source, By: x.Id))).ToList();
        if (taps.Count == 0)
            return x => !(state.Object(x) is { } it && Borrowed(state, me, it));
        // (What the attacker taps itself its own look counts already: here only the others' taps do.)
        bool Offered(ObjectId x)
        {
            var left = state;
            foreach (var (filter, count, source, by) in taps.Where(t => t.By != x))
                for (var n = 0; n < count; n++)
                {
                    var hit = Blockers(left, y => y != me).Where(b => Filters.Matches(left, filter, b.Object, me, source)).Select(b => left.WithObject(b.Object with { Tapped = true })).ToList();
                    if (hit.Count == 0)
                        break;
                    left = hit.MinBy(s => attack.Count(y => In(s, y)));
                }
            return In(left, x);
        }
        bool In(GameState s, ObjectId x) => fed && Fed(s, me, attack).Contains(x) || tappers && RisksItsTap(s, me, x) || trades && OfferedForLess(s, me, x) || doubled && OfferedToTwo(s, me, x);
        return x => !(state.Object(x) is { } it && Borrowed(state, me, it)) && Offered(x);
    }

    /// <summary>Whether the player controls it for this turn only: it won't block for them, and what it goes through is its owner's loss.</summary>
    public static bool Borrowed(GameState state, PlayerId me, GameObject it) =>
        it.Controller == me && it.Owner != me && state.ControlEffectList.Any(x => x.Object == it.Id && x.Player == me && x.ExpiresAfterTurn is { } last && last <= state.Turn);

    /// <summary>
    /// The creatures borrowed for this turn that can attack and deal damage. Not one whose own ability taps it: that may be what it was taken for.
    /// </summary>
    public static IEnumerable<ObjectId> Lent(GameState state, PlayerId me) => AbleToAttack(state, me).Where(x => state.Object(x) is { } it && Borrowed(state, me, it) && Characteristics.Of(state, it) is var traits && Dealt(traits) > 0 && !TapUtility(traits));

    static List<(ObjectFilter Filter, int Count, ObjectId Source)> TapsAsItAttacks(GameState state, GameObject attacker, Characteristics traits) =>
        (attacker.FaceDown || traits.LostAbilities ? [] : _attackTaps.GetValue(attacker.Card, x => new(x)).Own.Select(x => (x.Filter, x.Count, Source: attacker.Id)))
            .Concat(state.Battlefield.Where(x => x.AttachedTo == attacker.Id).SelectMany(x => _attackTaps.GetValue(x.Card, c => new(c)).Worn.Select(w => (w.Filter, w.Count, Source: x.Id)))).ToList();

    /// <summary>Whether the attacker is offered to a creature worth less: an untapped blocker that kills it, which its controller blocks with only if they like the trade.</summary>
    public static bool OfferedForLess(GameState state, PlayerId me, ObjectId attacker)
    {
        if (state.Object(attacker) is not { } obj || Characteristics.Of(state, obj) is not { IsCreature: true } traits || AsItAttacks(state, obj, traits) is var attacking && Fewest(state, (obj, attacking)) > 1)
            return false;
        var worth = EvaluationTerms.CreatureValue(obj, traits);
        return LeftToBlock(state, me, obj, traits, Blockers(state, x => x != me).Where(b => CanBlock(state, b, (obj, attacking)) && Kills(state, b, (obj, attacking))
                && EvaluationTerms.CreatureValue(b.Object, b.Traits) < worth - 0.05)).Any();
    }

    /// <summary>
    /// Which of these attackers, each with the blockers that would kill it and live, a card in hand helps against every one of those: pump and removal spells at instant speed that the
    /// untapped mana pays for, each card for one attacker, the most valuable first, and all of them together within the mana. Not any instant in hand: Search attacked Skymarch
    /// Bloodletter and Immersturm Predator into bigger flying blockers with cards it never cast, and Murmuring Mystic, a 1/5, into an indestructible 9/9 with Ephemerate.
    /// </summary>
    static HashSet<ObjectId> Saved(GameState state, PlayerId me, List<((GameObject Object, Characteristics Traits) Attacker, List<(GameObject Object, Characteristics Traits)> Eaters)> needy)
    {
        var cards = needy.Count == 0 ? [] : state.Player(me).Hand.Select(state.Object).Where(c => c is not null && (c.Card.IsInstant || c.Card.Keywords.Contains("Flash"))
            && Heuristics.CardRoles.Of(c.Card) is Heuristics.Role.Trick or Heuristics.Role.Removal && Pays(state, me, c.Card)).ToList();
        if (cards.Count == 0)
            return [];
        var order = needy.OrderByDescending(x => EvaluationTerms.CreatureValue(x.Attacker.Object, x.Attacker.Traits)).ToList();
        var fits = order.Select(x => cards.Where(c => x.Eaters.All(b => Helps(state, me, c, x.Attacker, b))).Select(c => c.Id).ToList()).ToList();
        // (A card given to one goes to the next where the first has another too.)
        var given = new Dictionary<ObjectId, int>();
        bool Give(int to, HashSet<ObjectId> tried)
        {
            foreach (var card in fits[to])
                if (tried.Add(card) && (!given.TryGetValue(card, out var had) || Give(had, tried)))
                {
                    given[card] = to;
                    return true;
                }
            return false;
        }
        for (var i = 0; i < order.Count; i++)
            Give(i, []);
        var mana = Heuristics.Restraint.ManaAvailable(state, me);
        HashSet<ObjectId> saved = [];
        foreach (var (card, to) in given.OrderBy(x => x.Value))
            if (state.Object(card).Card.ManaCost.ManaValue is var cost && (saved.Count == 0 || cost <= mana))
            {
                mana -= cost;
                saved.Add(order[to].Attacker.Object.Id);
            }
        return saved;
    }

    /// <summary>
    /// Whether the card does something in that fight: removal that can be aimed at the blocker and takes it away or, with what the attacker deals it, kills it; a pump, by its numbers and
    /// keywords, with which the attacker lives or kills. A card that says anything else (modes, amounts that aren't fixed, damage prevented) is taken to help.
    /// </summary>
    public static bool Helps(GameState state, PlayerId me, GameObject card, (GameObject Object, Characteristics Traits) attacker, (GameObject Object, Characteristics Traits) blocker)
    {
        var nodes = card.Card.Abilities.OfType<SpellAbility>().SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).ToList();
        if (nodes.Any(x => x is ChooseModes or Mode))
            return true;
        // (An attacker and its blocker, as they will be: they aren't yet.)
        bool Aims(ObjectSelector at, GameObject it, string role) => at.Filter is null || at.Filter.Qualifiers?.Any(q => q.Vocabulary == "CombatState" && (q.Quality == role) == q.Negated) != true
            && Filters.Matches(state, at.Filter with { Qualifiers = at.Filter.Qualifiers?.Where(q => q.Vocabulary != "CombatState").ToList() }, it, me, card.Id);
        var targets = nodes.OfType<ObjectSelector>().Where(x => x.Quantifier == Quantifier.Target).ToList();
        if (Heuristics.CardRoles.Of(card.Card) == Heuristics.Role.Removal)
        {
            if (targets.Count > 0 && !targets.Any(x => Aims(x, blocker.Object, "Blocking"))
                || !TargetSlots.CouldTarget(state, blocker.Object, me, card.Id) || Heuristics.Restraint.WardUnaffordable(state, me, TargetRef.Of(blocker.Object.Id), card.Id))
                return false;
            var (reach, solid) = (Heuristics.CardRoles.Reach(card.Card), blocker.Traits.HasKeyword("Indestructible"));
            if (reach == int.MaxValue)
                return !solid || nodes.OfType<Effect>().Any(x => x is Exile or ChangeZone or GainControl or Pump or PutCounters);
            if (solid)
                return nodes.OfType<Pump>().Any() && blocker.Traits.Toughness <= reach;
            var dealt = Keywords.ProtectedFrom(state, blocker.Object, blocker.Traits, attacker.Object) ? 0 : BlockDamage(attacker.Traits);
            return Lethal(blocker) <= reach + dealt;
        }
        var pumped = attacker.Traits;
        foreach (var effect in nodes.OfType<Effect>())
            switch (effect)
            {
                case Sequence or Draw or GainLife:
                    break;
                case Pump { Power: null or Fixed, Toughness: null or Fixed, BaseStats: null, Remove: false, PerEach: null, ChoiceOf: null } pump when (pump.Keywords ?? []).All(k => k.Parameter is null && !k.Keyword.StartsWith("Protection", StringComparison.Ordinal)):
                    if (pump.Objects is not ObjectSelector to || Aims(to, attacker.Object, "Attacking"))
                        pumped = pumped with { Power = pumped.Power + ((pump.Power as Fixed)?.Value ?? 0), Toughness = pumped.Toughness + ((pump.Toughness as Fixed)?.Value ?? 0),
                            Keywords = pumped.Keywords.Union(pump.Keywords?.Select(x => CardDefinition.Normalize(x.Keyword)) ?? []) };
                    break;
                default:
                    return true;
            }
        return Kills(state, (attacker.Object, pumped), blocker) || Survives(state, (attacker.Object, pumped), blocker);
    }

    /// <summary>Whether the player's untapped mana pays for the card, its colours too (four Swamps cast no Scorching Dragonfire).</summary>
    public static bool Pays(GameState state, PlayerId me, CardDefinition card) => ManaPayment.CanPay(state, me, card.ManaCost);

    /// <summary>
    /// The attackers that untapped blockers kill and survive, with no card in hand that helps against them (<see cref="Helps"/>): <see cref="Attacks"/> keeps such a creature
    /// home, except one that does something as it dies (Bashful Beastie, a 5/4, went into Slavering Branchsnapper, a 7/6, for a 2/2). None when there
    /// are more of them than such blockers, for then some get through, nor one whose attack does something by itself.
    /// </summary>
    public static IReadOnlyList<ObjectId> Fed(GameState state, PlayerId me, IEnumerable<ObjectId> attack)
    {
        var blockers = Blockers(state, x => x != me);
        List<((GameObject Object, Characteristics Traits) Attacker, List<(GameObject Object, Characteristics Traits)> Eaters)> needy = [];
        foreach (var obj in attack.Select(state.Object).Where(x => x is not null))
        {
            var attacker = (Object: obj, Traits: AsItAttacks(state, obj, Characteristics.Of(state, obj)));
            if (AttacksForEffect(attacker.Traits, riskingCreature: true) || Fewest(state, attacker) > 1)
                continue;
            var eating = LeftToBlock(state, me, obj, attacker.Traits, blockers.Where(b => CanBlock(state, b, attacker)).OrderByDescending(b => Kills(state, b, attacker) && Survives(state, b, attacker)))
                .Where(b => Kills(state, b, attacker) && Survives(state, b, attacker)).ToList();
            if (eating.Count > 0)
                needy.Add((attacker, eating));
        }
        var saved = Saved(state, me, needy);
        needy.RemoveAll(x => saved.Contains(x.Attacker.Object.Id));
        List<ObjectId> fed = [.. needy.Select(x => x.Attacker.Object.Id)];
        var eaters = needy.SelectMany(x => x.Eaters).Select(x => x.Object.Id).ToHashSet();
        return fed.Count <= eaters.Count ? fed : [];
    }

    /// <summary>
    /// Whether the one block of a plan is won with what the blocker pumps itself by, for the mana open, and is at worst an even trade without: Ravine Raider, a 1/1 with "{1}{b}: this creature gets +1/+1",
    /// let a 1/1 through with two lands open. The rollouts scored the block level, for their player hardly ever pumps; good players won 13 points (+-9.5) more with it.
    /// </summary>
    public static bool WonByPumping(GameState state, PlayerId me, IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> blocks)
    {
        if (blocks is not [var (blocker, attacker)] || state.Object(blocker) is not { FaceDown: false } mine || state.Object(attacker) is not { } theirs)
            return false;
        var (b, a) = ((Object: mine, Traits: Characteristics.Of(state, mine)), (Object: theirs, Traits: Characteristics.Of(state, theirs)));
        // Without the pump (a trick in answer to it): it lives, or both die and what it has over the other is little (menace on a 1/1).
        var (lives, kills) = (Survives(state, b, a), Kills(state, b, a));
        if (lives && kills || !lives && !(kills && BodyValue(mine, b.Traits) <= BodyValue(theirs, a.Traits) + 0.25))
            return false;
        foreach (var ability in Characteristics.AbilitiesOf(state, mine).OfType<ActivatedAbility>())
            if (ability is { Costs: [PayMana { Symbols: var symbols }], Effect: Pump { Objects: Self, Remove: false, BaseStats: null, PerEach: null, ChoiceOf: null, Power: null or Fixed, Toughness: null or Fixed } pump } && !symbols.Any(x => x.Contains('X')))
                for (var times = 1; times <= 4 && ManaPayment.CanPay(state, me, ManaCost.Parse(string.Concat(Enumerable.Repeat(string.Concat(symbols), times)))); times++)
                {
                    var pumped = (mine, b.Traits with { Power = b.Traits.Power + times * ((pump.Power as Fixed)?.Value ?? 0), Toughness = b.Traits.Toughness + times * ((pump.Toughness as Fixed)?.Value ?? 0),
                        Keywords = b.Traits.Keywords.Union((pump.Keywords ?? []).Where(k => k.Parameter is null).Select(k => CardDefinition.Normalize(k.Keyword))) });
                    if (Kills(state, pumped, a) && Survives(state, pumped, a))
                        return true;
                }
        return false;
    }

    /// <summary>What a creature is worth in a fight: as <see cref="EvaluationTerms.CreatureValue"/>, less the abilities that did their work as it came in.</summary>
    static double BodyValue(GameObject obj, Characteristics traits)
    {
        var abilities = traits.LostAbilities ? 0 : traits.Abilities.Count(a => a is ActivatedAbility or TriggeredAbility or StaticAbility);
        var spent = traits.LostAbilities ? 0 : traits.Abilities.OfType<TriggeredAbility>().Count(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.All(e => e == "EntersTheBattlefield"));
        return EvaluationTerms.CreatureValue(obj, traits) - Math.Min(1, 0.2 * abilities) + Math.Min(1, 0.2 * (abilities - spent));
    }

    /// <summary>Whether no untapped blocker kills the attacker for free or for a creature worth less, nor do two for one worth less: what is left to its controller is a trade.</summary>
    static bool Trades(GameState state, PlayerId me, (GameObject Object, Characteristics Traits) attacker)
    {
        if (attacker.Traits.Power <= 0)
            return false;
        var worth = BodyValue(attacker.Object, Characteristics.Of(state, attacker.Object));
        return !OfferedToTwo(state, me, attacker.Object.Id)
            && LeftToBlock(state, me, attacker.Object, attacker.Traits, Blockers(state, x => x != me).Where(b => CanBlock(state, b, attacker) && !Survives(state, attacker, b)).OrderBy(b => !Survives(state, b, attacker)))
                .All(b => !Survives(state, b, attacker) && BodyValue(b.Object, b.Traits) >= worth - 0.05);
    }

    /// <summary>
    /// Whether two untapped blockers that can't kill the attacker alone kill it together and lose at most one of them, worth less
    /// (Savior of the Small, a 3/4, attacked into a 3/3 defender and a 2/2 and died for the defender). The rollouts' opponent
    /// never blocks with two, so there it had come home every time.
    /// </summary>
    public static bool OfferedToTwo(GameState state, PlayerId me, ObjectId attacker)
    {
        if (state.Object(attacker) is not { } obj || Characteristics.Of(state, obj) is not { IsCreature: true } own || AsItAttacks(state, obj, own, chosen: false) is var traits && Fewest(state, (obj, traits)) > 2
            || traits.HasKeyword("Indestructible") || traits.HasKeyword("Deathtouch") || First(traits))
            return false;
        var blockers = LeftToBlock(state, me, obj, traits, Blockers(state, x => x != me).Where(b => CanBlock(state, b, (obj, traits)) && !Keywords.ProtectedFrom(state, obj, traits, b.Object)).OrderByDescending(b => BlockDamage(b.Traits)))
            .Select(b => (Damage: (long)BlockDamage(b.Traits), Worth: b.Traits.Toughness - b.Object.Damage <= traits.Power && !b.Traits.HasKeyword("Indestructible") ? EvaluationTerms.CreatureValue(b.Object, b.Traits) : 0,
                Toughness: b.Traits.Toughness - b.Object.Damage)).ToList();
        var (worth, toughness) = (EvaluationTerms.CreatureValue(obj, own), Lethal((obj, traits)));
        return blockers.Where((a, i) => blockers.Skip(i + 1).Any(b => a.Damage + b.Damage >= toughness && a.Damage < toughness && b.Damage < toughness
            && a.Toughness + b.Toughness > traits.Power && Math.Max(a.Worth, b.Worth) < worth - 0.05)).Any();
    }

    /// <summary>
    /// Attacks by some of four creatures or more, too many to try each subset: those no lesser blocker kills, all but the two best
    /// at blocking, the strongest half, and the strongest alone. (Five attackers against three blockers: all of them or none was
    /// the choice, and none it was, turn after turn.)
    /// </summary>
    static IEnumerable<IEnumerable<ObjectId>> Partial(GameState state, PlayerId me, IReadOnlyList<GameObject> attackers)
    {
        var strongest = attackers.OrderByDescending(x => Characteristics.Of(state, x).Power).ThenByDescending(x => Characteristics.Of(state, x).Toughness).ThenBy(x => x.Id.Value).Select(x => x.Id).ToList();
        var guards = attackers.OrderByDescending(x => Characteristics.Of(state, x) is var t && t.HasKeyword("Vigilance") ? -1 : t.Toughness).ThenBy(x => Characteristics.Of(state, x).Power).ThenBy(x => x.Id.Value).Take(2).Select(x => x.Id).ToHashSet();
        yield return attackers.Select(x => x.Id).Where(x => !OfferedForLess(state, me, x));
        yield return strongest.Where(x => !guards.Contains(x));
        yield return strongest.Take((strongest.Count + 1) / 2);
        yield return strongest.Take(1);
    }

    /// <summary>A permanent as it is on the table but for its number: two that look alike are one to choose from.</summary>
    internal static string Looks(GameState state, GameObject it) =>
        it.Zone != Core.Zone.Battlefield ? $"{it.Zone} {it.Owner} {it.Card.Name}"
            : Characteristics.Of(state, it) is var c ? $"{it.Controller} {(it.FaceDown ? $"face-down {it.Card.Name}" : it.Card.Name)} {c.Power}/{c.Toughness} {it.Damage} {it.Tapped} {it.EnteredThisTurn} {(it.Counters is null ? "" : string.Join(",", it.Counters.OrderBy(x => x.Key).Select(x => $"{x.Key}{x.Value}")))} {state.Battlefield.Count(x => x.AttachedTo == it.Id)}" : null;

    /// <summary>An attack by what attacks, not by which of two alike.</summary>
    internal static string Shape(GameState state, IEnumerable<ObjectId> attack) => string.Join("|", attack.Select(state.Object).Where(x => x is not null).Select(x => Looks(state, x)).Order(StringComparer.Ordinal));

    internal static string Shape(GameState state, IEnumerable<(ObjectId Blocker, ObjectId Attacker)> blocks) =>
        string.Join(" / ", blocks.GroupBy(x => x.Attacker).Select(x => $"{Looks(state, state.Object(x.Key))} by {Shape(state, x.Select(y => y.Blocker))}").Order(StringComparer.Ordinal));

    /// <summary>Every attack its creatures could make, two alike taken for one; null when they are more than <paramref name="most"/>.</summary>
    internal static List<ImmutableHashSet<ObjectId>> EveryAttack(GameState state, PlayerId me, int most)
    {
        var able = AbleToAttack(state, me).ToList();
        if (able.Count > 12)
            return null;
        var every = Enumerable.Range(0, 1 << able.Count).Select(mask => able.Where((_, i) => (mask & (1 << i)) != 0).ToImmutableHashSet()).DistinctBy(x => Shape(state, x)).ToList();
        return every.Count > most ? null : every;
    }

    /// <summary>Every way its creatures could block, two alike taken for one; null when they are more than <paramref name="most"/>.</summary>
    internal static List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> EveryBlock(GameState state, PlayerId me, int most)
    {
        var attackers = state.Battlefield.Where(x => x.Attacking && x.Controller != me).Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature).ToList();
        var blockers = Blockers(state, x => x == me);
        List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> every = [[]];
        foreach (var blocker in blockers)
        {
            var able = attackers.Where(a => CanBlock(state, blocker, a)).Select(a => a.Object.Id).ToList();
            every = [.. every.Concat(every.SelectMany(x => able.Select(a => x.Add((blocker.Object.Id, a))))).DistinctBy(x => Shape(state, x))];
            if (every.Count > 50 * most)
                return null;
        }
        every.RemoveAll(x => x.GroupBy(y => y.Attacker).Any(y => y.Count() < Game.FewestBlockers(state, state.Object(y.Key))));
        return every.Count > most ? null : every;
    }

    static bool HasDiesTrigger(Characteristics traits) =>
        traits.Abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("Dies"));

    /// <summary>
    /// Whether attacking with a creature can do anything: it deals damage (or exalted boosts it when attacking alone),
    /// or attacking itself does something (an attack trigger of its own). A 0/2 with none of these only gives up a blocker.
    /// </summary>
    public static bool WorthAttacking(Characteristics traits, bool exalted = false) =>
        traits.Power > 0 || exalted && traits.Power == 0 || AttacksForEffect(traits);

    // Surveil 1 is worth a free attack, but not losing Appendage Amalgam to a block.
    static bool AttacksForEffect(Characteristics traits, bool riskingCreature = false) =>
        traits.Abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("Attacks")
            && (!riskingCreature || t.Effect is not KeywordAction { Actions: [{ Keyword: "Surveil", Amount: Fixed { Value: 1 } }] }));

    /// <summary>
    /// Block plans for <paramref name="me"/> against the creatures attacking now: none; blocks that survive or trade up;
    /// a block that kills each attacker it can; and, when the attack would otherwise be lethal, chump blocks on the
    /// biggest attackers with the least valuable creatures.
    /// </summary>
    /// <param name="more">Also the good blocks one attacker at a time, and two blockers together on an attacker neither kills alone.</param>
    /// <param name="gangs">Also two blockers that may both die, or three, on an attacker worth it, and a chump block when the attack leaves little life.</param>
    /// <param name="clean">Also the blocks that kill an attacker and survive, before the biggest attackers have taken their blockers.</param>
    public static List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> Blocks(GameState state, PlayerId me, bool more = true, bool gangs = true, bool clean = true, bool spare = false)
    {
        if (NamedBlocks(state, me) is not { } named)
            return [];
        var plans = Distinct(new[] { ImmutableList<(ObjectId, ObjectId)>.Empty, named.Good, named.Kill, named.Saved, named.Chump }.Where(x => x is not null).Concat(clean ? CleanBlocks(state, me, named.Good) : []).Concat(more ? MoreBlocks(state, me, named.Good) : []).Concat(more && gangs ? GangBlocks(state, me, named.Good) : []));
        // (No more than make a handful of plans: with many attackers the ones above are enough to weigh.)
        if (spare)
            plans = Distinct(plans.Concat(SpareBlocks(state, me, named.Good).Take(Math.Max(1, 5 - plans.Count))));
        // Self-preservation: where some blocks keep the player alive, blocks that let lethal damage through aren't tried;
        // where none do, the most blocks come first, so that when every plan loses alike the tie goes to blocking all it
        // can (a trick, a misjudged attacker or a lifelink blocker may yet save it).
        var life = state.Player(me).Life;
        var living = plans.Where(x => Through(state, me, x) < life).ToList();
        return living.Count > 0 ? living : plans.OrderByDescending(x => x.Count).ToList();
    }

    /// <summary>Whether it leaves something behind as it dies, or has nothing left to do.</summary>
    static bool LittleLoss(GameState state, (GameObject Object, Characteristics Traits) x) => HasDiesTrigger(x.Traits) || Standing.Share(state, x.Object, x.Traits) < 0.5;

    /// <summary>Whether the blocks spend a creature, not little loss, that dies to its attacker alone and leaves it standing.</summary>
    public static bool Spends(GameState state, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> blocks) =>
        blocks.Where(x => blocks.Count(y => y.Attacker == x.Attacker) == 1).Any(x => state.Object(x.Blocker) is { } mine && state.Object(x.Attacker) is { } theirs
            && (mine, Characteristics.Of(state, mine)) is var b && (theirs, Characteristics.Of(state, theirs)) is var a && !LittleLoss(state, b) && !Kills(state, b, a) && !Survives(state, b, a));

    /// <summary>
    /// Beside the good blocks, those with creatures that are little loss (one that leaves something behind as it dies, Innocuous Rat; a 0/2 with its abilities taken), each on the attacker it keeps the most damage of off;
    /// and then, one at a time, the cheapest other blocker on each attacker, unless that is face down: the rollouts' player seldom turns one up and gave it away too lightly. None of them survives or kills, so no other plan had them, and with nothing else to block there was no search at all.
    /// </summary>
    static IEnumerable<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> SpareBlocks(GameState state, PlayerId me, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> good)
    {
        var open = state.Battlefield.Where(x => x.Attacking && x.Controller != me && good.All(g => g.Attacker != x.Id)).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => x.Traits.IsCreature && Game.FewestBlockers(state, x.Object) <= 1).ToList();
        var blocks = ImmutableList<(ObjectId Blocker, ObjectId Attacker)>.Empty;
        foreach (var blocker in Blockers(state, x => x == me).Where(x => good.All(g => g.Blocker != x.Object.Id) && LittleLoss(state, x))
            .OrderBy(x => EvaluationTerms.CreatureValue(x.Object, x.Traits)))
        {
            int KeptOff((GameObject Object, Characteristics Traits) a) => Dealt(a.Traits) - Trampled(state, a.Traits, [blocker.Object]);
            if (open.Where(a => CanBlock(state, blocker, a) && KeptOff(a) > 0).OrderByDescending(KeptOff).ToList() is not { Count: > 0 } able)
                continue;
            blocks = blocks.Add((blocker.Object.Id, able[0].Object.Id));
            open.RemoveAll(a => a.Object.Id == able[0].Object.Id);
        }
        if (blocks.Count > 0)
            yield return good.AddRange(blocks);
        foreach (var attacker in state.Battlefield.Where(x => x.Attacking && x.Controller != me && good.All(g => g.Attacker != x.Id)).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => x.Traits.IsCreature && Game.FewestBlockers(state, x.Object) <= 1).OrderByDescending(x => Dealt(x.Traits)))
            if (Blockers(state, x => x == me).Where(b => good.All(g => g.Blocker != b.Object.Id) && CanBlock(state, b, attacker) && Dealt(attacker.Traits) > Trampled(state, attacker.Traits, [b.Object]))
                .OrderBy(b => EvaluationTerms.CreatureValue(b.Object, b.Traits)).FirstOrDefault() is { Object: { FaceDown: false } cheapest })
                yield return good.Add((cheapest.Id, attacker.Object.Id));
    }

    /// <summary>
    /// Blocks that kill the attacker and survive, the most valuable attacker first with its cheapest such blocker; and the same with the
    /// good blocks the others can still make. The named blocks give the biggest attacker its blocker first, so that a lone 4/4 was
    /// weighed only against a 5/4, for a trade, and never against the 3/1 beside it.
    /// </summary>
    static IEnumerable<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> CleanBlocks(GameState state, PlayerId me, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> good)
    {
        var free = Blockers(state, x => x == me)
            .OrderBy(x => EvaluationTerms.CreatureValue(x.Object, x.Traits)).ToList();
        var clean = ImmutableList<(ObjectId Blocker, ObjectId Attacker)>.Empty;
        foreach (var attacker in state.Battlefield.Where(x => x.Attacking && x.Controller != me)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature && Game.FewestBlockers(state, x.Object) <= 1)
            .OrderByDescending(x => EvaluationTerms.CreatureValue(x.Object, x.Traits)))
            if (free.FindIndex(b => CanBlock(state, b, attacker) && Kills(state, b, attacker) && Survives(state, b, attacker)) is var at and >= 0)
            {
                clean = clean.Add((free[at].Object.Id, attacker.Object.Id));
                free.RemoveAt(at);
            }
        if (clean.Count == 0)
            yield break;
        yield return clean;
        // (An attacker that takes two blockers keeps them both or none.)
        var kept = good.GroupBy(x => x.Attacker).Where(g => g.All(x => clean.All(c => c.Blocker != x.Blocker && c.Attacker != x.Attacker))).SelectMany(g => g).ToList();
        if (kept.Count > 0)
            yield return clean.AddRange(kept);
    }

    /// <summary>
    /// The good blocks taken apart, each attacker's alone (blocking a 1/1 with a 4/4 is free, though blocking its companion too
    /// isn't), and for the two biggest attackers no single blocker kills, the cheapest pair that together does and loses at most
    /// one of the two, with the good blocks the others can still make (a 5/3 blocked by two 2/2s).
    /// </summary>
    static IEnumerable<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> MoreBlocks(GameState state, PlayerId me, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> good)
    {
        var attackers = state.Battlefield.Where(x => x.Attacking && x.Controller != me)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature)
            .OrderByDescending(x => x.Traits.Power).ToList();
        var blockers = Blockers(state, x => x == me);
        double Worth((GameObject Object, Characteristics Traits) x) => EvaluationTerms.CreatureValue(x.Object, x.Traits);
        foreach (var attacker in attackers.Where(a => Game.FewestBlockers(state, a.Object) <= 2 && !a.Traits.HasKeyword("Indestructible") && !First(a.Traits)
            && !blockers.Any(b => CanBlock(state, b, a) && Kills(state, b, a) && Survives(state, b, a))).Take(2))
        {
            var able = blockers.Where(b => CanBlock(state, b, attacker) && !Keywords.ProtectedFrom(state, attacker.Object, attacker.Traits, b.Object)).ToList();
            var pairs = able.SelectMany((x, i) => able.Skip(i + 1).Select(y => (First: x, Second: y)))
                .Where(p => (long)BlockDamage(p.First.Traits) + BlockDamage(p.Second.Traits) >= Lethal(attacker)
                    && !attacker.Traits.HasKeyword("Deathtouch") && attacker.Traits.Power < p.First.Traits.Toughness - p.First.Object.Damage + p.Second.Traits.Toughness - p.Second.Object.Damage)
                .OrderBy(p => Worth(p.First) + Worth(p.Second)).ToList();
            if (pairs.Count == 0)
                continue;
            var pair = ImmutableList.Create((pairs[0].First.Object.Id, attacker.Object.Id), (pairs[0].Second.Object.Id, attacker.Object.Id));
            yield return pair.AddRange(good.Where(g => g.Attacker != attacker.Object.Id && pair.All(p => p.Item1 != g.Blocker)));
        }
        var blocked = good.Select(x => x.Attacker).Distinct().ToList();
        if (blocked.Count > 1)
            foreach (var id in blocked.Take(3))
                yield return good.Where(x => x.Attacker == id).ToImmutableList();
    }

    /// <summary>
    /// Blocks that cost more: on the biggest attackers no single blocker kills and survives, the cheapest two or three that together
    /// kill it, though it may kill as many as its damage reaches, worth no more than a little over it (a 4/4 let through turn after
    /// turn by three 2/2s); and, when the attack leaves a quarter of the life or three, the cheapest blocker in front of the
    /// biggest attacker still unblocked.
    /// </summary>
    static IEnumerable<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> GangBlocks(GameState state, PlayerId me, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> good)
    {
        var attackers = state.Battlefield.Where(x => x.Attacking && x.Controller != me)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature)
            .OrderByDescending(x => x.Traits.Power).ToList();
        var blockers = Blockers(state, x => x == me)
            .Select(x => (x.Object, x.Traits, Value: EvaluationTerms.CreatureValue(x.Object, x.Traits))).OrderBy(x => x.Value).ToList();
        foreach (var attacker in attackers.Where(a => !a.Traits.HasKeyword("Indestructible") && !First(a.Traits)
            && !blockers.Any(b => CanBlock(state, (b.Object, b.Traits), a) && Kills(state, (b.Object, b.Traits), a) && Survives(state, (b.Object, b.Traits), a))).Take(2))
        {
            var able = blockers.Where(b => b.Traits.Power > 0 && CanBlock(state, (b.Object, b.Traits), attacker) && !Keywords.ProtectedFrom(state, attacker.Object, attacker.Traits, b.Object)).Take(6).ToList();
            var need = Lethal(attacker);
            var worth = 1.25 * EvaluationTerms.CreatureValue(attacker.Object, attacker.Traits);
            // What it kills of them at worst: the most valuable its damage reaches, one after another.
            double Lost(IEnumerable<(GameObject Object, Characteristics Traits, double Value)> gang)
            {
                var (damage, lost) = (Math.Max(0, attacker.Traits.Power), 0.0);
                foreach (var b in gang.OrderByDescending(b => b.Value))
                    if ((attacker.Traits.HasKeyword("Deathtouch") ? 1 : Math.Max(1, b.Traits.Toughness - b.Object.Damage)) is var lethal && lethal <= damage && !b.Traits.HasKeyword("Indestructible"))
                        (damage, lost) = (damage - lethal, lost + b.Value);
                return lost;
            }
            List<(GameObject Object, Characteristics Traits, double Value)> best = null;
            foreach (var gang in Enumerable.Range(1, (1 << able.Count) - 1).Where(mask => System.Numerics.BitOperations.PopCount((uint)mask) is 2 or 3)
                .Select(mask => able.Where((_, i) => (mask & (1 << i)) != 0).ToList())
                .Where(gang => gang.Count >= Game.FewestBlockers(state, attacker.Object) && gang.Sum(b => (long)BlockDamage(b.Traits)) >= need && Lost(gang) <= worth))
                if (best is null || Lost(gang) + 0.1 * gang.Count < Lost(best) + 0.1 * best.Count)
                    best = gang;
            if (best is null)
                continue;
            var together = best.Select(b => (b.Object.Id, attacker.Object.Id)).ToImmutableList();
            yield return together.AddRange(good.Where(g => g.Attacker != attacker.Object.Id && together.All(p => p.Item1 != g.Blocker)));
        }
        var life = state.Player(me).Life;
        if (life - Through(state, me, good) <= Math.Max(3, life / 4)
            && attackers.FirstOrDefault(a => good.All(g => g.Attacker != a.Object.Id) && Game.FewestBlockers(state, a.Object) <= 1
                && blockers.Any(b => CanBlock(state, (b.Object, b.Traits), a) && good.All(g => g.Blocker != b.Object.Id))) is { Object: { } unblocked } open)
            yield return good.Add((blockers.First(b => CanBlock(state, (b.Object, b.Traits), open) && good.All(g => g.Blocker != b.Object.Id)).Object.Id, unblocked.Id));
    }

    /// <summary>The combat damage the attackers would deal the player with these blocks: the unblocked ones' all, a blocked trampler's past its blocker's toughness.</summary>
    public static int Through(GameState state, PlayerId me, IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> blocks)
    {
        var total = 0;
        foreach (var attacker in state.Battlefield.Where(x => x.Attacking && x.Controller != me))
        {
            var traits = Characteristics.Of(state, attacker);
            if (!traits.IsCreature)
                continue;
            var blockers = blocks.Where(b => b.Attacker == attacker.Id).Select(b => state.Object(b.Blocker)).Where(b => b is not null).ToList();
            if (blockers.Count < Game.FewestBlockers(state, attacker))
                total += Dealt(traits);
            else
                total += Trampled(state, traits, blockers);
        }
        return total;
    }

    /// <summary>
    /// The block a sensible player makes without looking ahead: blocks that survive or trade up, with chump blocks beside them while the attack would still be lethal; and when that isn't enough, chump
    /// blocks on the biggest attackers.
    /// </summary>
    /// <param name="pairs">Also two blockers together on an attacker left unblocked that they kill, for no more than one of them, worth no more than it.</param>
    /// <param name="both">Even for both of them, where they're worth little more than it together (Overlord of the Hauntwoods, a 7/6, for a 4/2 and a 4/4).</param>
    /// <param name="trades">A creature is worth its body: what it did as it came in (Spineseeker Centipede's land) no longer keeps it from a trade.</param>
    public static ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Sensible(GameState state, PlayerId me, bool pairs = false, bool both = false, bool trades = false) =>
        NamedBlocks(state, me, trades) is not { } named ? [] : named.Saved ?? named.Chump ?? (pairs ? Paired(state, me, named.Best, both) : named.Best);

    static ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Paired(GameState state, PlayerId me, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> good, bool both)
    {
        // (Two may do what the one block found doesn't: a 3/4 that would only hold a 3/4 off kills it with a 2/2 beside it.)
        var alone = !both ? [] : good.Where(g => good.Count(x => x.Attacker == g.Attacker) == 1 && state.Object(g.Attacker) is { } sent && state.Object(g.Blocker) is { } holder
            && !Kills(state, (holder, Characteristics.Of(state, holder)), (sent, Characteristics.Of(state, sent)))).ToList();
        good = good.RemoveRange(alone);
        var free = state.Battlefield.Where(x => x.Controller == me && !x.Tapped && good.All(g => g.Blocker != x.Id))
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature && x.Traits.Power > 0 && MayBlock(state, x.Object, x.Traits)).ToList();
        if (free.Count < 2)
            return good.AddRange(alone);
        foreach (var attacker in state.Battlefield.Where(x => x.Attacking && x.Controller != me && good.All(g => g.Attacker != x.Id))
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature && !x.Traits.HasKeyword("Indestructible") && !First(x.Traits) && !x.Traits.HasKeyword("Deathtouch"))
            .OrderByDescending(x => x.Traits.Power))
        {
            var able = free.Where(b => CanBlock(state, b, attacker) && !Keywords.ProtectedFrom(state, attacker.Object, attacker.Traits, b.Object))
                .Select(b => (Blocker: b, Value: EvaluationTerms.CreatureValue(b.Object, b.Traits))).OrderBy(b => b.Value).ToList();
            if (able.Count < 2 || Game.FewestBlockers(state, attacker.Object) > 2)
                continue;
            var most = EvaluationTerms.CreatureValue(attacker.Object, attacker.Traits);
            var pair = able.SelectMany((x, i) => able.Skip(i + 1).Select(y => (First: x, Second: y))).FirstOrDefault(p => p.Second.Value <= most
                && (long)BlockDamage(p.First.Blocker.Traits) + BlockDamage(p.Second.Blocker.Traits) >= Lethal(attacker)
                && (both && p.First.Value + p.Second.Value <= 1.25 * most
                    || attacker.Traits.Power < p.First.Blocker.Traits.Toughness - p.First.Blocker.Object.Damage + p.Second.Blocker.Traits.Toughness - p.Second.Blocker.Object.Damage));
            if (pair.First.Blocker.Object is not { } one || pair.Second.Blocker.Object is not { } two)
                continue;
            good = good.Add((one.Id, attacker.Object.Id)).Add((two.Id, attacker.Object.Id));
            free.RemoveAll(b => b.Object.Id == one.Id || b.Object.Id == two.Id);
        }
        return good.AddRange(alone.Where(x => good.All(g => g.Attacker != x.Attacker && g.Blocker != x.Blocker)));
    }

    static (ImmutableList<(ObjectId, ObjectId)> Good, ImmutableList<(ObjectId, ObjectId)> Kill, ImmutableList<(ObjectId, ObjectId)> Chump, ImmutableList<(ObjectId, ObjectId)> Saved, ImmutableList<(ObjectId, ObjectId)> Best)? NamedBlocks(GameState state, PlayerId me, bool trades = false)
    {
        var attackers = state.Battlefield.Where(x => x.Attacking && x.Controller != me)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature)
            .OrderByDescending(x => x.Traits.Power).ToList();
        var blockers = Blockers(state, x => x == me)
            .Select(x => (x.Object, x.Traits, Value: Worth(x.Object, x.Traits))).ToList();
        if (attackers.Count == 0 || blockers.Count == 0)
            return null;
        List<(ObjectId, ObjectId)> Assign(Func<(GameObject Object, Characteristics Traits), (GameObject Object, Characteristics Traits, double Value), bool> fits, bool cheapestFirst = true)
        {
            var used = new HashSet<ObjectId>();
            List<(ObjectId, ObjectId)> blocks = [];
            foreach (var attacker in attackers)
            {
                // A lone block on menace is discarded at declaration (Sweatworks Brawler); so are fewer than three on "can't be
                // blocked except by three or more creatures".
                var need = Game.FewestBlockers(state, attacker.Object);
                var picks = blockers.Where(b => !used.Contains(b.Object.Id) && CanBlock(state, (b.Object, b.Traits), attacker) && fits(attacker, b))
                    .OrderBy(b => cheapestFirst ? b.Value : -b.Value).Select(b => b.Object.Id).Take(need).ToList();
                if (picks.Count < need)
                    continue;
                foreach (var blocker in picks)
                {
                    used.Add(blocker);
                    blocks.Add((blocker, attacker.Object.Id));
                }
            }
            return blocks;
        }

        double Worth(GameObject x, Characteristics traits) => trades ? BodyValue(x, traits) : EvaluationTerms.CreatureValue(x, traits);
        var attackerValue = attackers.ToDictionary(x => x.Object.Id, x => Worth(x.Object, x.Traits));
        // Survives the block, or kills an attacker worth at least as much.
        var good = Assign((a, b) => Survives(state, (b.Object, b.Traits), a) || Kills(state, (b.Object, b.Traits), a) && b.Value <= attackerValue[a.Object.Id] + (trades ? 0.05 : 0)).ToImmutableList();
        // Kills the attacker, whatever happens to the blocker.
        var kill = Assign((a, b) => Kills(state, (b.Object, b.Traits), a)).ToImmutableList();
        var incoming = attackers.Sum(x => Dealt(x.Traits));
        // And what an attacker can grow by after blocks, sacrificing its controller's other artifacts for +1/+1 counters
        // (Arcbound Ravager: Search at 11 blocked the 1/1 Ravager, and the other grew to 7/7 beside Thought-Knot Seer's 4).
        var growth = SacrificeGrowth(state, attackers);
        incoming += growth;
        var chump = incoming >= state.Player(me).Life ? Assign((_, _) => true).ToImmutableList() : null;
        // Still lethal through a trampler: the blockers left over go onto it, the one with the most past its blockers first, while
        // that keeps damage off (Search at 3 blocked a 4/4 trampling Arrogant Wurm with one 2/2, Kitchen Finks and Anafenza idle).
        if (chump is not null)
            while (Through(state, me, chump) >= state.Player(me).Life)
            {
                var spare = blockers.Where(b => !chump.Any(x => x.Item1 == b.Object.Id)).ToList();
                var tramplers = attackers.Where(a => a.Traits.HasKeyword("Trample") && chump.Any(x => x.Item2 == a.Object.Id))
                    .OrderByDescending(a => Dealt(a.Traits) - chump.Where(x => x.Item2 == a.Object.Id).Sum(x => state.Object(x.Item1) is { } c ? Math.Max(0, Characteristics.Of(state, c).Toughness - c.Damage) : 0));
                var added = tramplers.SelectMany(a => spare.Where(b => CanBlock(state, (b.Object, b.Traits), a)).Select(b => (b.Object.Id, a.Object.Id))).FirstOrDefault();
                if (added == default || Through(state, me, chump.Add(added)) >= Through(state, me, chump))
                    break;
                chump = chump.Add(added);
            }
        // Guarding a planeswalker of its own an attacker would kill: a blocker that keeps enough of the damage off it (Search
        // didn't block Treetop Village's 3 trample attacking Jace at 3 loyalty with its animated Faerie Conclave), added to
        // the good blocks with what they leave unused.
        int Loyalty((GameObject Object, Characteristics Traits) a) =>
            Game.AttackTargetOf(state, a.Object) is { Object: { } walkerId } && state.Object(walkerId) is { } walker && walker.Controller == me ? walker.CountersOf("loyalty") : 0;
        var guard = Assign((a, b) => Loyalty(a) is var loyalty and > 0 && Dealt(a.Traits) >= loyalty
            && Trampled(state, a.Traits, [b.Object]) < loyalty);
        if (guard.Count > 0)
        {
            var taken = good.SelectMany(x => new[] { x.Item1, x.Item2 }).ToHashSet();
            good = good.AddRange(guard.Where(x => !taken.Contains(x.Item1) && !taken.Contains(x.Item2)));
        }
        // Of the good blocks and those that kill and survive the better: a Glimmer Seeker (3/3) was kept for a trade with Screaming Nemesis, the biggest attacker, and the 2/2 beside it, which
        // it kills for nothing, was sent along as if unblocked. Counted: the creatures killed and lost, and the life, dearer the less there is.
        double Net(ImmutableList<(ObjectId Blocker, ObjectId Attacker)> blocks)
        {
            var life = state.Player(me).Life;
            var sum = EvaluationTerms.LifeValue(life - Math.Min(life, Through(state, me, blocks) + growth)) - EvaluationTerms.LifeValue(life);
            foreach (var attacker in attackers)
            {
                var own = blockers.Where(b => blocks.Contains((b.Object.Id, attacker.Object.Id))).ToList();
                if (own.Any(b => Kills(state, (b.Object, b.Traits), attacker)))
                    sum += attackerValue[attacker.Object.Id];
                sum -= own.Where(b => !Survives(state, (b.Object, b.Traits), attacker)).Sum(b => b.Value);
            }
            return sum;
        }
        List<ImmutableList<(ObjectId, ObjectId)>> bases = [good, .. CleanBlocks(state, me, good)];
        // Where the attack is lethal, a chump block beside them, the cheapest left on the biggest left, only while the rest would still kill: with the weakest on the biggest from the start, two
        // Insects with deathtouch went on a 3/3 and a 2/2, an Innocuous Rat and The Swarmweaver on a 6/5 and a 5/4, and all four of the attackers would have died the other way round.
        ImmutableList<(ObjectId, ObjectId)> Beside(ImmutableList<(ObjectId, ObjectId)> blocks)
        {
            foreach (var attacker in attackers.Where(a => blocks.All(x => x.Item2 != a.Object.Id)))
            {
                if (Through(state, me, blocks) + growth < state.Player(me).Life)
                    break;
                var need = Game.FewestBlockers(state, attacker.Object);
                var picks = blockers.Where(b => blocks.All(x => x.Item1 != b.Object.Id) && CanBlock(state, (b.Object, b.Traits), attacker)).OrderBy(b => b.Value).Take(need).ToList();
                if (picks.Count == need)
                    blocks = blocks.AddRange(picks.Select(b => (b.Object.Id, attacker.Object.Id)));
            }
            return Through(state, me, blocks) + growth >= state.Player(me).Life ? null : blocks;
        }
        var saved = chump is null ? null : bases.Select(Beside).Where(x => x is not null).MaxBy(Net);
        return (good, kill, chump, saved, bases.MaxBy(Net));
    }

    /// <summary>
    /// The attack a sensible player makes without looking ahead: everything when it's lethal even if each blocker stops
    /// the biggest attacker it can, else the attackers safe from the blockers (evasive, or tougher than any blocker's power).
    /// </summary>
    /// <param name="trades">Also those each blocker that could kill dies to or is worth more than: a trade the other player has to like.</param>
    public static ImmutableHashSet<ObjectId> SensibleAttack(GameState state, PlayerId me, IReadOnlyList<ObjectId> candidates, bool pairs = false, bool trades = false)
    {
        var exalted = state.Battlefield.Any(x => x.Controller == me && Characteristics.Of(state, x).HasKeyword("Exalted"));
        var attackers = candidates.Select(id => state.Object(id)).Where(x => x is not null).Select(x => (Object: x, Traits: AsItAttacks(state, x, Characteristics.Of(state, x), chosen: false)))
            .Where(x => WorthAttacking(x.Traits, exalted)).ToList();
        var able = Blockers(state, x => x != me).OrderByDescending(x => BlockDamage(x.Traits)).ToList();
        var blockers = able.Select(x => x.Traits).ToList();
        var life = state.OpponentsOf(me).Select(x => state.Player(x).Life).DefaultIfEmpty(0).Min();
        bool Evasive((GameObject Object, Characteristics Traits) a) => TooFew(state, able, a);
        // Exalted only rewards attacking alone. Keep a zero-power attacker home when another creature attacks.
        if (exalted && attackers.Count > 1)
        {
            var ordinary = attackers.Where(x => WorthAttacking(x.Traits)).ToList();
            attackers = ordinary.Count > 0 ? ordinary : [attackers[0]];
        }
        // With no blockers, one attacker alone with each exalted trigger's +1/+1 against them all (Noble Hierarchs x2: Qasali
        // Pridemage alone deals 5 where the three of them dealt 2).
        if (exalted && attackers.Count > 1 && blockers.Count == 0)
        {
            var triggers = state.Battlefield.Count(x => x.Controller == me && Characteristics.Of(state, x).HasKeyword("Exalted"));
            var best = attackers.MaxBy(x => Dealt(x.Traits));
            var alone = (Math.Max(0, best.Traits.Power) + triggers) * (best.Traits.HasKeyword("DoubleStrike") ? 2 : 1);
            if (alone >= attackers.Sum(x => Dealt(x.Traits)))
                attackers = [best];
        }
        var blockable = attackers.Where(x => !Evasive(x)).Select(x => Dealt(x.Traits)).OrderByDescending(x => x).ToList();
        var through = attackers.Where(x => Evasive(x)).Sum(x => Dealt(x.Traits)) + blockable.Skip(blockers.Count).Sum();
        if (through >= life)
            return attackers.Select(x => x.Object.Id).ToImmutableHashSet();
        // Lethal in poison the same way: what's left after each blocker stops the most poisonous attacker it can.
        var poisonThrough = attackers.Where(x => Evasive(x)).Sum(x => PoisonDealt(x.Traits))
            + attackers.Where(x => !Evasive(x)).Select(x => PoisonDealt(x.Traits)).OrderByDescending(x => x).Skip(blockers.Count).Sum();
        if (poisonThrough > 0 && poisonThrough >= PoisonLeft(state, me))
            return attackers.Select(x => x.Object.Id).ToImmutableHashSet();
        bool Safe((GameObject Object, Characteristics Traits) x) => CombatPlans.Safe(state, me, x, able) || trades && Trades(state, me, x);
        var safe = attackers.Where(Safe).ToList();
        // And one more, the best, that what its controller gives to an attacker makes safe (Most Valuable Slayer's first strike).
        if (attackers.Where(x => !safe.Contains(x)).Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, Characteristics.Of(state, x.Object), alone: safe.Count == 0))).Where(Safe)
            .OrderByDescending(x => EvaluationTerms.CreatureValue(x.Object, x.Traits)).FirstOrDefault() is { Object: not null } helped)
            safe.Add(helped);
        // With two blockers for each attacker they can block, one that the two biggest kill together stays home too.
        // (With trades, only what its blockers do in these rollouts keeps an attacker home: by the rougher rule below a manifested card beside
        // Cynical Loner held Arabella off, though the two never blocked her together, so making it looked better than killing her.)
        if (pairs && trades)
            safe = safe.Where(x => !OfferedToTwo(state, me, x.Object.Id)).ToList();
        else if (pairs && blockers.Count >= 2 && blockers.Count >= 2 * safe.Count(x => !Evasive(x)))
        {
            var two = blockers.Select(b => (long)BlockDamage(b)).OrderByDescending(x => x).Take(2).Sum();
            safe = safe.Where(x => Evasive(x) || Lethal(x) > two || x.Traits.HasKeyword("Indestructible")).ToList();
        }
        return safe.Select(x => x.Object.Id).ToImmutableHashSet();
    }

    /// <summary>
    /// Whether the creature may block in the combat being judged (its controller defending): no "can't block", and no
    /// "can't block unless …" whose condition holds now ("unless you control more creatures than attacking player", the
    /// attacking player being the active one). Rules that name which attackers, or read the attack itself, aren't judged.
    /// </summary>
    public static bool MayBlock(GameState state, GameObject creature, Characteristics traits) => May(state, creature, traits, "Block");

    /// <summary>As <see cref="MayBlock"/>, for "Attack" too: "can't attack or block unless there are four or more card types among cards in your graveyard".</summary>
    public static bool May(GameState state, GameObject creature, Characteristics traits, string action) =>
        !traits.Cant(action) && !traits.Rules.Any(r => r.Cant == action && r.By is null && r.Modifiers is not { Count: > 0 } && r.If is { } condition
            && !MTGRulesIR.Lowering.NodeWalker.Nodes(condition).OfType<Happened>().Any()
            && Conditions.Evaluate(condition, EffectContext.Snapshot(state, r.Controller, r.Source) with { Subject = TargetRef.Of(creature.Id), Last = [TargetRef.Of(creature.Id)] }) == true);

    /// <summary>
    /// Whether attacking with these leaves the player dead to the opponent's next attack: their creatures' power through the
    /// player's creatures still untapped (not attacking, or vigilant), each blocking the biggest attacker it can, reaches the
    /// player's life. Search at 7 life sent both its Baleful Strix, its only fliers, at a Jace, and Griselbrand swung back for 7.
    /// </summary>
    /// <param name="held">As in <see cref="SwingBack"/>.</param>
    public static bool DeadOnTheSwingBack(GameState state, PlayerId me, ImmutableHashSet<ObjectId> attack, bool held = true) => SwingBack(state, me, attack, held) is > 0 and var damage && damage >= state.Player(me).Life;

    /// <summary>The damage the opponent's creatures would deal the player attacking next, each blocker stopping the biggest attacker it can, by itself or with others where one isn't enough.</summary>
    /// <param name="attack">The player's creatures that attack first, and so don't block unless they have vigilance.</param>
    /// <param name="held">What is tapped and won't untap in their untap step, held down or stunned, doesn't attack: a 16/6 under Stay Hidden kept a creature at home from an attack that won the game.</param>
    public static int SwingBack(GameState state, PlayerId me, ImmutableHashSet<ObjectId> attack, bool held = true)
    {
        if (state.OpponentsOf(me).FirstOrDefault(me) is var opponent && opponent == me)
            return 0;
        // (A creature borrowed for the turn is theirs again by then.)
        var theirs = state.Battlefield.Where(x => x.Controller == opponent || Borrowed(state, me, x)).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => CanAttack(state, x.Object, x.Traits, later: true) && !(held && x.Object.Tapped && (x.Object.CountersOf("stun") > 0 || Game.StaysTapped(state, x.Object)))).Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, x.Traits, chosen: false)))
            .Where(x => Dealt(x.Traits) > 0).OrderByDescending(x => Dealt(x.Traits)).ToList();
        var blockers = Blockers(state, x => x == me).Where(x => (!attack.Contains(x.Object.Id) || x.Traits.HasKeyword("Vigilance")) && !Borrowed(state, me, x.Object)).ToList();
        var through = 0;
        foreach (var attacker in theirs)
        {
            // (A trampler by the sturdiest: a 6/6 was met by a 2/1 with a 3/3 beside it, so at 4 life staying home counted as dead, and only attacks that might win were weighed.)
            var able = blockers.Where(b => CanBlock(state, b, attacker));
            var against = (attacker.Traits.HasKeyword("Trample") ? able.OrderByDescending(Lethal) : able).Take(Fewest(state, attacker)).ToList();
            if (against.Count > 0 && !TooFew(state, against, attacker))
            {
                blockers.RemoveAll(against.Contains);
                through += Trampled(state, attacker.Traits, against.Select(x => x.Object));
            }
            else
                through += Dealt(attacker.Traits);
        }
        return through;
    }

    /// <summary>Whether none of the opponent's creatures could block it if it attacked now.</summary>
    public static bool Evades(GameState state, GameObject creature, Characteristics traits) => TooFew(state, Blockers(state, x => x != creature.Controller), (creature, traits));

    /// <summary>
    /// The attack with attackers held back, the sturdiest first, until it no longer leaves the player dead to the swing back;
    /// as it is when it could win now, when it isn't dead anyway, or when holding everything back wouldn't save it
    /// (Search at 3 life sent both Tarmogoyfs, leaving Noble Hierarch against three Slivers).
    /// </summary>
    public static ImmutableHashSet<ObjectId> KeepBlockers(GameState state, PlayerId me, ImmutableHashSet<ObjectId> attack)
    {
        if (attack.Count == 0 || !DeadOnTheSwingBack(state, me, attack))
            return attack;
        var theirLife = state.OpponentsOf(me).Select(x => state.Player(x).Life).DefaultIfEmpty(0).Min();
        if (attack.Sum(x => state.Object(x) is { } o ? Math.Max(0, Characteristics.Of(state, o).Power) : 0) >= theirLife
            || DeadOnTheSwingBack(state, me, []))
            return attack;
        var kept = attack;
        foreach (var id in attack.OrderByDescending(x => state.Object(x) is { } o ? Characteristics.Of(state, o).Toughness : 0))
        {
            kept = kept.Remove(id);
            if (!DeadOnTheSwingBack(state, me, kept))
                return kept;
        }
        return kept;
    }

    /// <summary>The most damage a blocker can deal an attacker: its power, twice with double strike; with deathtouch, enough to kill anything.</summary>
    static int BlockDamage(Characteristics blocker) =>
        Dealt(blocker) is var damage && damage > 0 && blocker.HasKeyword("Deathtouch") ? int.MaxValue - 1 : damage;

    static List<ImmutableHashSet<ObjectId>> Distinct(IEnumerable<ImmutableHashSet<ObjectId>> plans)
    {
        List<ImmutableHashSet<ObjectId>> distinct = [];
        foreach (var plan in plans)
            if (!distinct.Any(x => x.SetEquals(plan)) && distinct.Count < MaxPlans)
                distinct.Add(plan);
        return distinct;
    }

    static List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> Distinct(IEnumerable<ImmutableList<(ObjectId, ObjectId)>> plans)
    {
        List<ImmutableList<(ObjectId, ObjectId)>> distinct = [];
        foreach (var plan in plans)
            if (!distinct.Any(x => x.ToHashSet().SetEquals(plan)) && distinct.Count < MaxPlans)
                distinct.Add(plan);
        return distinct;
    }
}
