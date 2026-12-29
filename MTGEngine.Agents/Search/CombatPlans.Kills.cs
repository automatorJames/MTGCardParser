using System.Numerics;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

public static partial class CombatPlans
{
    /// <summary>
    /// The attack with everything that wins this turn however the opponent's untapped creatures block, or null: evasion, menace and trample, what the attack taps, and what
    /// attack triggers do (one attacker's double strike, one unblockable, damage to the opponent) counted. In 251 of 388 deals strong players killed with an attack that the player of the rollouts, with as many
    /// creatures able, made smaller or not at all.
    /// </summary>
    public static IReadOnlyList<ObjectId> WinningAttack(GameState state, PlayerId me, IReadOnlyList<ObjectId> candidates)
    {
        var able = candidates.Select(state.Object).Where(x => x is not null).Select(x => (Object: x, Traits: Characteristics.Of(state, x))).ToList();
        if (OutOfReach(state, me, able))
            return null;
        var attackers = able.Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, x.Traits, chosen: false))).ToList();
        return WinsThrough(state, me, attackers, Blockers(state, x => x != me)) ? [.. attackers.Where(x => WorthAttacking(x.Traits)).Select(x => x.Object.Id)] : null;
    }

    /// <summary>Whether these can't win this turn even with nothing in their way: where most turns end, before anything is looked at closer.</summary>
    static bool OutOfReach(GameState state, PlayerId me, List<(GameObject Object, Characteristics Traits)> able) =>
        able.Count == 0 || able.Sum(x => Dealt(x.Traits)) < LifeLeft(state, me)
            && !state.Battlefield.Any(x => x.Controller == me && Characteristics.AbilitiesOf(state, x).OfType<TriggeredAbility>().Any(a => GivesAttackers(a).Count > 0 || AttackGifts(a) is { Any: true }));

    /// <summary>Whether the attackers are chosen: the step has begun already when they're asked for.</summary>
    static bool Declared(GameState state) => state.Step == Step.DeclareAttackers && state.Battlefield.Any(x => x.Attacking);

    /// <summary>What an attack trigger does for the win besides what it gives its attackers' power and keywords.</summary>
    /// <param name="Losses">What each opponent loses, in damage or life (Arabella's 1 for each small creature).</param>
    /// <param name="Loose">The attackers of which it makes one unblockable (Clammy Prowler), its controller's choice.</param>
    sealed record AttackGift(IReadOnlyList<(IReadOnlyList<Condition> If, Quantity Amount)> Losses, IReadOnlyList<ObjectSelector> Loose)
    {
        public bool Any => Losses.Count + Loose.Count > 0;
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriggeredAbility, AttackGift> _attackGifts = new();

    static AttackGift AttackGifts(TriggeredAbility ability)
    {
        return _attackGifts.GetValue(ability, t =>
        {
            var (losses, loose) = (new List<(IReadOnlyList<Condition>, Quantity)>(), new List<ObjectSelector>());
            if (t.Trigger is ObjectEvent { Events: var events, UnderControlOf: null, Only: null, Other: null } && events.Any(x => x is "Attacks" or "AttacksOrBlocks")
                || t.Trigger is PlayerEvent { Event: "Attacks", Player: PlayerSelector { Kind: PlayerKind.You }, Timing: null })
                Read(t.Effect, [.. new[] { t.If, (t.Trigger as ObjectEvent)?.While }.Where(x => x is not null)], null);
            return new(losses, loose);

            void Read(Effect effect, IReadOnlyList<Condition> given, LetVariable named)
            {
                static bool Theirs(Selector who) => who is PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.TargetOpponent or PlayerKind.DefendingPlayer or PlayerKind.YourOpponents, Where: null };
                Quantity Known(Quantity amount) => amount is Variable x ? x.Name == named?.Name ? named.Definition : null : amount;
                switch (effect)
                {
                    case Sequence all:
                        foreach (var step in all.Steps)
                            Read(step, given, named);
                        break;
                    case LetVariable let:
                        Read(let.Effect, given, let);
                        break;
                    case Conditional { If: { } condition } then:
                        Read(then.Then, [.. given, condition], named);
                        break;
                    case DealDamage { Divided: null, Kind: null } damage:
                        losses.AddRange(damage.Portions.Where(x => Theirs(x.To) && Known(x.Amount) is not null).Select(x => (given, Known(x.Amount))));
                        break;
                    case LoseLife { Amount: { } amount } lost when Theirs(lost.Player) && Known(amount) is { } known:
                        losses.Add((given, known));
                        break;
                    case CombatRestriction { Cant: ["BeBlocked"], By: null, If: null, Objects: ObjectSelector { Quantifier: Quantifier.Target } one } when given.Count == 0:
                        loose.Add(one);
                        break;
                }
            }
        });
    }

    /// <summary>What the opponent loses to the triggers of this attack before any damage of combat, and the attackers one of which such a trigger makes unblockable.</summary>
    static (int Lost, List<int> Loose) AsTheyAttack(GameState state, PlayerId me, List<(GameObject Object, Characteristics Traits)> attackers)
    {
        var (lost, loose) = (0, new List<int>());
        foreach (var source in state.Battlefield.Where(x => x.Controller == me))
        foreach (var ability in Characteristics.AbilitiesOf(state, source).OfType<TriggeredAbility>())
        {
            if (AttackGifts(ability) is not { Any: true } gift)
                continue;
            bool Fits(ObjectSelector creatures, GameObject one) => !(creatures.Other && source.Id == one.Id) && (creatures.Filter is null || Filters.Matches(state, creatures.Filter with {
                Qualifiers = creatures.Filter.Qualifiers?.Where(x => x.Quality != "Attacking" || x.Negated).ToList() }, one, me, source.Id));
            var times = ability.Trigger is not ObjectEvent { Subject: var subject } ? 1 : attackers.Count(x => subject switch
            {
                Self => source.Id == x.Object.Id,
                ObjectSelector { Quantifier: Quantifier.Attached } => source.AttachedTo == x.Object.Id,
                ObjectSelector { Quantifier: Quantifier.Any } any => Fits(any, x.Object),
                _ => false,
            });
            if (times == 0)
                continue;
            var ctx = EffectContext.Snapshot(state, me, source.Id);
            foreach (var (conditions, amount) in gift.Losses)
                if (conditions.All(x => Conditions.Evaluate(x, ctx) == true))
                    lost += times * Math.Max(0, Quantities.Evaluate(amount, ctx) ?? 0);
            foreach (var one in gift.Loose)
                loose.AddRange(Enumerable.Range(0, attackers.Count).Where(i => Fits(one, attackers[i].Object) && !loose.Contains(i)));
        }
        return (lost, loose);
    }

    static int LifeLeft(GameState state, PlayerId me) => state.OpponentsOf(me).Select(x => state.Player(x).Life).DefaultIfEmpty(0).Min();

    /// <summary>Whether these, attacking together, deal at least the opponent's life however <paramref name="blockers"/> block.</summary>
    /// <param name="attackers">As they attack, less what goes to one of them its controller picks.</param>
    /// <param name="worn">An equipment one of them would carry, for what it taps.</param>
    static bool WinsThrough(GameState state, PlayerId me, List<(GameObject Object, Characteristics Traits)> attackers, List<(GameObject Object, Characteristics Traits)> blockers, GameObject worn = null)
    {
        var sent = Declared(state);
        var (lost, loose) = sent ? (0, []) : AsTheyAttack(state, me, attackers);
        var life = LifeLeft(state, me) - lost;
        if (life <= 0)
            return true;
        // (Each with all that a trigger could give to one: two such triggers may as well go to two, which is more seldom wanted.)
        var gifted = attackers.Select(x => sent ? x : Gifted(state, x)).ToList();
        var sum = attackers.Sum(x => Dealt(x.Traits));
        var more = Enumerable.Range(0, attackers.Count).Select(i => Dealt(gifted[i].Traits) - Dealt(attackers[i].Traits)).ToList();
        // (Nobody to attack with, all of them just arrived: asked of an equipment, it threw in two games of 2,000.)
        if (sum + more.Append(0).Max() < life)
            return false;
        // What the attack itself taps: each time the blocker whose loss lets the most through.
        if (!sent)
            foreach (var (filter, count, source) in attackers.SelectMany(x => TapsAsItAttacks(state, x.Object, x.Traits))
                .Concat(worn is null ? [] : _attackTaps.GetValue(worn.Card, x => new(x)).Worn.Select(x => (x.Filter, x.Count, Source: worn.Id))))
                for (var n = 0; n < count && blockers.Where(b => Filters.Matches(state, filter, b.Object, me, source)).ToList() is { Count: > 0 } hit; n++)
                    blockers = hit.Select(x => blockers.Where(b => b.Object.Id != x.Object.Id).ToList()).MaxBy(left => ThroughAnyBlocks(state, attackers, left));
        // With all that may go to one of them: the unblockable one, and the one that gets the power or the keywords.
        bool Enough(int gets)
        {
            var these = gets < 0 ? attackers : [.. attackers[..gets], gifted[gets], .. attackers[(gets + 1)..]];
            return ThroughAnyBlocks(state, these, blockers) >= life
                || loose.Any(x => Dealt(these[x].Traits) + ThroughAnyBlocks(state, [.. these[..x], .. these[(x + 1)..]], blockers) >= life);
        }
        if (sum >= life && Enough(-1))
            return true;
        for (var i = 0; i < attackers.Count; i++)
            if ((more[i] > 0 || !ReferenceEquals(gifted[i].Traits, attackers[i].Traits) && !gifted[i].Traits.Keywords.SetEquals(attackers[i].Traits.Keywords)) && sum + more[i] >= life && Enough(i))
                return true;
        return false;
    }

    /// <summary>The attacker with what triggers give to one attacker its controller picks: only the difference, what comes to it anyway being in its traits already.</summary>
    static (GameObject Object, Characteristics Traits) Gifted(GameState state, (GameObject Object, Characteristics Traits) attacker)
    {
        var (it, now) = attacker;
        var (without, with) = (AsItAttacks(state, it, now, chosen: false), AsItAttacks(state, it, now));
        return without.Power == with.Power && without.Toughness == with.Toughness && without.Keywords.SetEquals(with.Keywords) ? attacker
            : (it, now with { Power = now.Power + with.Power - without.Power, Toughness = now.Toughness + with.Toughness - without.Toughness, Keywords = now.Keywords.Union(with.Keywords.Except(without.Keywords)) });
    }

    /// <summary>The attacker that carrying this equipment makes the winning attack with, where there is none without: what it gives in power and keywords, and what it taps, counted.</summary>
    public static ObjectId? WinningBearer(GameState state, PlayerId me, GameObject equipment)
    {
        var gives = Characteristics.AbilitiesOf(state, equipment).OfType<StaticAbility>().Where(x => x.While is null).Select(x => x.Effect).OfType<Pump>()
            .Where(x => x is { Objects: ObjectSelector { Quantifier: Quantifier.Attached }, Remove: false, BaseStats: null, PerEach: null, ChoiceOf: null, Power: null or Fixed, Toughness: null or Fixed }).ToList();
        if (gives.Count == 0)
            return null;
        var power = gives.Sum(x => x.Power is Fixed { Value: var more } ? more : 0);
        var able = state.Battlefield.Where(x => x.Controller == me).Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => CanAttack(state, x.Object, x.Traits)).ToList();
        if (able.Sum(x => Dealt(x.Traits)) + 2 * Math.Max(0, power) < LifeLeft(state, me) && OutOfReach(state, me, able) || able.Any(x => x.Object.Id == equipment.AttachedTo))
            return null;
        var attackers = able.Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, x.Traits, chosen: false))).ToList();
        var blockers = Blockers(state, x => x != me);
        if (WinsThrough(state, me, attackers, blockers))
            return null;
        for (var i = 0; i < attackers.Count; i++)
        {
            var (it, now) = attackers[i];
            var carrying = now with { Power = now.Power + power, Toughness = now.Toughness + gives.Sum(x => x.Toughness is Fixed { Value: var more } ? more : 0), Keywords = now.Keywords.Union(gives.SelectMany(x => x.Keywords ?? []).Select(x => CardDefinition.Normalize(x.Keyword))) };
            if (WinsThrough(state, me, [.. attackers[..i], (it, carrying), .. attackers[(i + 1)..]], blockers, equipment))
                return it.Id;
        }
        return null;
    }

    /// <summary>Whether this is an equip ability, for mana alone, that makes the winning attack.</summary>
    public static bool EquipsToWin(GameState state, PlayerId me, LegalAction action) =>
        action is ActivateAbility use && state.Object(use.Source) is { Card: { } card } equipment && card.Subtypes.Contains("Equipment")
        && Characteristics.AbilitiesOf(state, equipment).ElementAtOrDefault(use.Index) is ActivatedAbility { Effect: Attach { Attachment: Self } } ability && ability.Costs.All(x => x is PayMana)
        && WinningBearer(state, me, equipment) is not null;

    /// <summary>The damage these attackers deal at the least, their opponent blocking to stop as much of it as can be stopped.</summary>
    static int ThroughAnyBlocks(GameState state, List<(GameObject Object, Characteristics Traits)> attackers, List<(GameObject Object, Characteristics Traits)> blockers)
    {
        var sum = attackers.Sum(x => Dealt(x.Traits));
        if (blockers.Count == 0)
            return sum;
        // (More than ten: each stops the biggest it can.)
        if (blockers.Count > 10)
            return sum - attackers.Where(x => !TooFew(state, blockers, x)).Select(x => Dealt(x.Traits)).OrderByDescending(x => x).Take(blockers.Count).Sum();
        // The most that can be stopped by each set of the blockers, attacker by attacker.
        var stopped = new int[1 << blockers.Count];
        Array.Fill(stopped, -1);
        stopped[0] = 0;
        foreach (var attacker in attackers)
        {
            var (deals, able, need) = (Dealt(attacker.Traits), 0, Fewest(state, attacker));
            if (deals == 0)
                continue;
            for (var b = 0; b < blockers.Count; b++)
                if (CanBlock(state, blockers[b], attacker))
                    able |= 1 << b;
            if (BitOperations.PopCount((uint)able) < need)
                continue;
            var most = attacker.Traits.HasKeyword("Trample") ? need + (blockers.Count > 6 ? 2 : 6) : need;
            var ways = new List<(int Blockers, int Stops)>();
            for (var some = able; some > 0; some = (some - 1) & able)
                if (BitOperations.PopCount((uint)some) is var count && count >= need && count <= most)
                    ways.Add((some, deals - (count == need && most == need ? 0 : Trampled(state, attacker.Traits, blockers.Where((_, b) => (some & 1 << b) != 0).Select(x => x.Object)))));
            var next = (int[])stopped.Clone();
            for (var used = 0; used < stopped.Length; used++)
                if (stopped[used] >= 0)
                    foreach (var (with, stops) in ways)
                        if ((used & with) == 0 && stopped[used] + stops > next[used | with])
                            next[used | with] = stopped[used] + stops;
            stopped = next;
        }
        return sum - stopped.Max();
    }

    /// <summary>The player's creatures that attack, or before attackers are declared could, as they do.</summary>
    static List<(GameObject Object, Characteristics Traits)> Attacking(GameState state, PlayerId me)
    {
        var all = state.Battlefield.Where(x => x.Controller == me).Select(x => (Object: x, Traits: Characteristics.Of(state, x)));
        if (Declared(state))
            return all.Where(x => x.Object.Attacking && x.Traits.IsCreature).ToList() is var sent && !OutOfReach(state, me, sent) ? sent : [];
        var able = all.Where(x => CanAttack(state, x.Object, x.Traits)).ToList();
        return OutOfReach(state, me, able) ? [] : able.Select(x => (x.Object, Traits: AsItAttacks(state, x.Object, x.Traits, chosen: false))).ToList();
    }

    /// <summary>
    /// How much more gets through any blocks where what an attack trigger gives to one attacker goes to this one, with 100 added where that wins: Tunnel of Hate's double strike went to the
    /// biggest attacker, which was blocked, not to the flier.
    /// </summary>
    public static double GiftWorth(GameState state, PlayerId me, ObjectId? source, IrNode slot, ObjectId attacker)
    {
        if (!Declared(state) || state.ActivePlayer != me || slot is null || source is not { } from || state.Object(from) is not { Zone: Core.Zone.Battlefield } giver)
            return 0;
        var triggers = Characteristics.AbilitiesOf(state, giver).OfType<TriggeredAbility>().ToList();
        var loosens = triggers.Any(a => AttackGifts(a).Loose.Any(x => ReferenceEquals(x, slot)));
        if (!loosens && !triggers.Any(a => GivesAttackers(a).Any(x => ReferenceEquals(x.Pump.Objects, slot))))
            return 0;
        var sent = Attacking(state, me);
        if (sent.FindIndex(x => x.Object.Id == attacker) is not (>= 0 and var at))
            return 0;
        var life = LifeLeft(state, me);
        var blockers = Blockers(state, x => x != me);
        if (loosens)
        {
            var free = Dealt(sent[at].Traits) + ThroughAnyBlocks(state, [.. sent[..at], .. sent[(at + 1)..]], blockers);
            return Math.Max(0, free - ThroughAnyBlocks(state, sent, blockers)) + (free >= life ? 100 : 0);
        }
        var (it, now) = sent[at];
        var given = Gifted(state, (it, now)).Traits;
        if (sent.Sum(x => Dealt(x.Traits)) - Dealt(now) + Dealt(given) < life)
            return 0;
        var (before, after) = (ThroughAnyBlocks(state, sent, blockers), ThroughAnyBlocks(state, [.. sent[..at], (it, given), .. sent[(at + 1)..]], blockers));
        return Math.Max(0, after - before) + (after >= life ? 100 : 0);
    }
}
