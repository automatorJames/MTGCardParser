using System.Collections.Immutable;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// What a resolved spell's text says it does, in numbers, against what it did: cards drawn, milled and discarded, life gained and
/// lost, damage dealt, tokens made, counters put, power and toughness given. Only spells whose effects are all of those kinds, with
/// fixed numbers and plainly named players and targets, are judged; anything conditional, optional or counted is left alone, so a
/// difference reported is worth a look. ("Resolved with no effect" only sees an effect that did nothing; this sees one that did the
/// wrong amount.)
/// </summary>
static class AmountCheck
{
    /// <summary>Why the last spell wasn't judged: the first part of it that isn't.</summary>
    internal static string Unjudged;

    /// <summary>Whether the caster declines "you may": an optional step is then nothing done.</summary>
    internal static bool Declines;

    /// <summary>What the board was before the spell resolved, for the measures read after.</summary>
    internal sealed record Before(GameState State, ImmutableDictionary<PlayerId, int> Life, ImmutableDictionary<PlayerId, int> Hand, ImmutableDictionary<ObjectId, (int Power, int Toughness)> Stats);

    internal static Before Snapshot(GameState state) => new(state,
        state.PlayersInGame.ToImmutableDictionary(p => p, p => state.Player(p).Life),
        state.PlayersInGame.ToImmutableDictionary(p => p, p => state.Player(p).Hand.Count),
        state.Battlefield.Where(x => Characteristics.Of(state, x).IsCreature).ToImmutableDictionary(x => x.Id, x => (Characteristics.Of(state, x).Power, Characteristics.Of(state, x).Toughness)));

    /// <summary>The differences between the spell's stated numbers and what happened; null where the spell isn't judged. A spell
    /// with "if …" is judged against each way it could have gone (its "then", its "otherwise" or nothing): what happened must be
    /// exactly one of them, so a wrong amount on either side still shows.</summary>
    internal static List<string> Differences(GameState state, StackItem item, IReadOnlyList<GameEvent> events, Before before)
    {
        Unjudged = null;
        List<List<Effect>> ways = [[]];
        foreach (var effect in item.Effects)
        {
            if (Branches(effect) is not { } branches)
            {
                Unjudged = Kind(effect);
                return null;
            }
            ways = ways.SelectMany(way => branches.Select(branch => way.Concat(branch).ToList())).ToList();
            if (ways.Count > 8)
            {
                Unjudged = "more than eight ways";
                return null;
            }
        }
        List<string> closest = null;
        foreach (var way in ways.Where(x => x.Count > 0))
        {
            if (Judge(state, item, events, before, way) is not { } differ)
                return null;
            if (differ.Count == 0)
                return differ;
            closest ??= differ;
        }
        // (Where the one way out was doing nothing, there was nothing to judge.)
        if (closest is null)
            return null;
        // Nothing stated happened: that's the "nothing" way, where there is one.
        if (ways.Any(x => x.Count == 0) && !events.Any(x => x is Drew or Milled or Discarded or LifeChanged or DamageDealt or CountersChanged || x is ObjectCreated { Object.IsToken: true }))
            return [];
        return ways.Count > 1 ? closest.Select(x => x + " (no branch fits)").ToList() : closest;
    }

    static List<string> Judge(GameState state, StackItem item, IReadOnlyList<GameEvent> events, Before before, List<Effect> steps)
    {
        var slots = TargetSlots.Of(item.Effects).ToList();
        var caster = item.Controller;
        var opponent = before.Life.Keys.First(p => p != caster);
        // Each target slot's chosen targets.
        var bySlot = item.TargetCounts is { } counts && counts.Count == slots.Count ? TargetSlots.BySlot(slots, item.Targets, counts)
            : slots.Count == 1 ? new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [slots[0].Selector] = item.Targets } : null;
        List<TargetRef> Chosen(Selector selector) => bySlot is not null && bySlot.TryGetValue(selector, out var chosen) ? chosen.ToList() : null;
        // "It", "that creature", "that player": the target it names back to.
        List<TargetRef> Named(Reference reference) => reference.Binding is { } bound && slots.FirstOrDefault(x => x.Binding == bound) is { } slot ? Chosen(slot.Selector) : null;
        // A number stated outright, or x; or "for each creature you control" and the like, counted on the board as the spell
        // began to resolve, where nothing before it in the spell could have changed that.
        var first = true;
        // What "where x is …" says each variable is, counted as it is defined.
        Dictionary<string, int> said = [];
        // The player acting, in "each player …" and "that player …": who "draw a card" is then about.
        var acting = caster;
        int? Value(Quantity quantity) => quantity switch
        {
            Fixed { Value: var n } => n,
            Variable { Name: { } name } when said.TryGetValue(name.ToUpperInvariant(), out var defined) => defined,
            // (An x of 0 may be one that stands for something else.)
            Variable { Name: "X" } when item.X > 0 => item.X,
            // "Cards in your graveyard", "cards in your hand".
            CountOf { Of: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Any, Count: null, Other: false, Filter: { Controller: null, Zone: { Zone: "Graveyard" or "Hand", Position: null, Owner: PlayerSelector { Kind: PlayerKind.You, Where: null } } } filter } } when first && Plain(filter with { Zone = null }) =>
                before.State.All.Count(x => x.Zone.ToString() == filter.Zone.Zone && x.Owner == caster && !x.IsToken && x.Id != item.Spell && Filters.Matches(before.State, filter with { Zone = null }, x, caster, item.Spell ?? item.Source)),
            // "Its power", of one thing.
            CharacteristicOf { Of: var of, Characteristic: "Power" or "Toughness" } when first && Targets(of) is [{ IsObject: true } measured] && before.Stats.TryGetValue(measured.Object.Value, out var stats) =>
                ((CharacteristicOf)quantity).Characteristic == "Power" ? stats.Power : stats.Toughness,
            Negated { Of: var of } when Value(of) is { } positive => -positive,
            CountOf { Of: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Any, Count: null, Filter: { Zone: null } filter, Other: false } } when first && Plain(filter) =>
                before.State.Battlefield.Count(x => Filters.Matches(before.State, filter, x, caster, item.Spell ?? item.Source)),
            Product { Left: var left, Right: var right } when Value(left) is { } l && Value(right) is { } r => l * r,
            Arithmetic { Operator: "Plus" or "Minus" or "Times", Left: var left, Right: var right } when Value(left) is { } l && Value(right) is { } r =>
                quantity is Arithmetic { Operator: "Plus" } ? l + r : quantity is Arithmetic { Operator: "Minus" } ? l - r : l * r,
            _ => null,
        };

        List<PlayerId> Players(Selector selector) => selector switch
        {
            // "Each opponent who cast a spell this turn …": not judged.
            PlayerSelector { Where: not null } => null,
            Reference reference when Named(reference) is [{ IsPlayer: true } named] => [named.Player.Value],
            null => [acting],
            PlayerSelector { Kind: PlayerKind.You } => [caster],
            PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } when Chosen(selector) is [{ IsPlayer: true } one] => [one.Player.Value],
            PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents } => [opponent],
            PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.Players } => [caster, opponent],
            _ => null,
        };
        // A single target slot: what was targeted is what the selector names. "Each creature", "creatures you control": what
        // matched as it began to resolve.
        List<TargetRef> Targets(Selector selector) => selector switch
        {
            Reference reference when Named(reference) is { } named => named,
            // An ability's "this creature".
            Self when item.Spell is null && item.Source is { } source => [TargetRef.Of(source)],
            ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Count: null, Filter: { Zone: null } filter, Other: false } when Plain(filter) =>
                before.State.Battlefield.Where(x => Filters.Matches(before.State, filter, x, caster, item.Spell ?? item.Source)).Select(x => TargetRef.Of(x.Id)).ToList(),
            Union { Members: var members } when members.Select(Targets).ToList() is var parts && parts.All(x => x is not null) => parts.SelectMany(x => x).ToList(),
            ObjectSelector { Quantifier: Quantifier.Target } when Chosen(selector) is { } chosen => chosen,
            // "Any target": a player or an object.
            PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } when Chosen(selector) is { } chosen => chosen,
            PlayerSelector => Players(selector)?.Select(TargetRef.Of).ToList(),
            _ => null,
        };

        var draws = new Dictionary<PlayerId, int>();
        var mills = new Dictionary<PlayerId, int>();
        var discards = new Dictionary<PlayerId, int>();
        var life = new Dictionary<PlayerId, int>();
        var damage = new Dictionary<TargetRef, int>();
        var tokens = new Dictionary<PlayerId, int>();
        var counters = new Dictionary<(ObjectId, string), int>();
        var pumps = new Dictionary<ObjectId, (int Power, int Toughness)>();
        static void Add<TKey>(Dictionary<TKey, int> to, TKey key, int amount) => to[key] = to.GetValueOrDefault(key) + amount;

        // (What changes nothing judged leaves the counts as they were.)
        foreach (var (step, place) in steps.Select((x, i) => (x, i)))
        {
            first = steps.Take(place).All(x => Uncounted(x) && x is not (Destroy or Exile or ChangeZone or Tap or Untap or Sacrifice or SearchLibrary or ShuffleInto or GainControl or Attach or BecomesAspect or RemoveCounters or PlayCard or Transform or Lasting or GrantAbility
                or KeywordAction));
            if (!Count(step, 1))
                return null;
        }

        bool Count(Effect step, int times)
        {
            switch (step)
            {
                // "…, where x is …": what it is, counted first.
                case LetVariable { Name: { } name } let when Value(let.Definition) is { } n:
                    said[name.ToUpperInvariant()] = n;
                    return Count(let.Effect, times);
                // "Draw a card for each creature you control".
                case ForEachOf each when Value(each.Count) is { } n:
                    return n == 0 || Count(each.Effect, times * n);
                case Sequence { Steps: var parts }:
                    return parts.All(x => Count(x, times));
                case Lasting { Effect: Pump or DealDamage or GainLife or LoseLife } lasting:
                    return Count(lasting.Effect, times);
                // "Each player draws a card": each of them in turn.
                case PlayerDoes { Player: var who, Effect: var done } when Players(who) is { } doers:
                    foreach (var doer in doers)
                    {
                        acting = doer;
                        var counted = Count(done, times);
                        acting = caster;
                        if (!counted)
                            return false;
                    }
                    return true;
                // Two creatures, each dealing damage equal to its power to the other.
                case Fight { EachOther: false } fight when first && Targets(fight.Fighter) is [{ IsObject: true } one] && Targets(fight.Opponent) is [{ IsObject: true } two] && one != two
                    && before.Stats.TryGetValue(one.Object.Value, out var its) && before.Stats.TryGetValue(two.Object.Value, out var others):
                    Add(damage, two, Math.Max(0, its.Power));
                    Add(damage, one, Math.Max(0, others.Power));
                    break;
                case KeywordAction { Objects: null, Other: null, Actions: [{ Keyword: "Investigate" }] } investigate when Value(investigate.Actions[0].Amount ?? new Fixed(1)) is { } n:
                    Add(tokens, acting, n * times);
                    break;
                case Draw { UpTo: false, Filter: null } draw when Value(draw.Count) is { } n && Players(draw.Player) is { } who:
                    who.ForEach(p => Add(draws, p, n * times));
                    break;
                case Mill mill when Value(mill.Count) is { } n && Players(mill.Player) is { } who:
                    who.ForEach(p => Add(mills, p, n * times));
                    break;
                case Discard { Filter: null, UpTo: false } discard when Value(discard.Count) is { } n && Players(discard.Player) is { } who:
                    who.ForEach(p => Add(discards, p, n * times));
                    break;
                case GainLife gain when Value(gain.Amount) is { } n && Players(gain.Player) is { } who:
                    // ("You gain X life, where X is the number of cards in your hand minus 4": none where that is less than nothing, 107.1b.)
                    who.ForEach(p => Add(life, p, Math.Max(0, n) * times));
                    break;
                case LoseLife lose when Value(lose.Amount) is { } n && Players(lose.Player) is { } who:
                    who.ForEach(p => Add(life, p, -Math.Max(0, n) * times));
                    break;
                case DealDamage { Divided: null } deal when deal.Portions.All(x => Value(x.Amount) is not null && Targets(x.To) is not null):
                    foreach (var portion in deal.Portions)
                        foreach (var to in Targets(portion.To))
                        {
                            var n = Math.Max(0, Value(portion.Amount).Value) * times;
                            if (to.IsPlayer)
                                Add(life, to.Player.Value, -n);
                            else
                                Add(damage, to, n);
                        }
                    break;
                case CreateTokens { Token: TokenSpec } create when Value(create.Count ?? new Fixed(1)) is { } n && (create.PerEach is null ? 1 : Value(create.PerEach)) is { } per && Players(create.Player) is [var owner]:
                    Add(tokens, owner, n * per * times);
                    break;
                case PutCounters { Counters: { Bound: null, Cap: null } spec } put when Value(spec.Count ?? new Fixed(1)) is { } n && Targets(put.Objects) is { } on && on.All(x => x.IsObject):
                    on.ForEach(x => Add(counters, (x.Object.Value, spec.Kind.ToLowerInvariant()), n * times));
                    break;
                // Keywords alone change no number.
                case Pump { Power: null, Toughness: null, BaseStats: null }:
                    break;
                case Pump { PerEach: null, BaseStats: null, Remove: false } pump when (pump.Power is null || Value(pump.Power) is not null) && (pump.Toughness is null || Value(pump.Toughness) is not null) && Targets(pump.Objects) is { } on && on.All(x => x.IsObject):
                    foreach (var x in on)
                    {
                        var (p, t) = pumps.GetValueOrDefault(x.Object.Value);
                        pumps[x.Object.Value] = (p + (pump.Power is null ? 0 : Value(pump.Power).Value * times), t + (pump.Toughness is null ? 0 : Value(pump.Toughness).Value * times));
                    }
                    break;
                // What changes none of the numbers judged (on a board of vanilla permanents: nothing triggers).
                case var plain when Uncounted(plain):
                    break;
                default:
                    // Something not judged: the whole spell is left alone, as its other parts could account for what it did.
                    Unjudged = "unsupported " + step.GetType().Name + Detail(step);
                    return false;
            }
            return true;
        }

        List<string> differ = [];
        void Compare(string what, int expected, int got)
        {
            if (expected != got)
                differ.Add($"{what}: {expected} expected, {got}");
        }
        foreach (var (p, n) in draws)
            Compare($"{p} draws", Math.Min(n, before.State.Player(p).Library.Count), events.OfType<Drew>().Count(x => x.Player == p && x.Card is not null));
        foreach (var (p, n) in mills)
            // (No more than the library holds.)
            Compare($"{p} mills", Math.Min(n, before.State.Player(p).Library.Count), events.OfType<Milled>().Count(x => x.Player == p));
        foreach (var (p, n) in discards)
            Compare($"{p} discards", Math.Min(n, before.Hand[p] + draws.GetValueOrDefault(p)), events.OfType<Discarded>().Count(x => x.Player == p));
        foreach (var (p, n) in life)
            Compare($"{p} life", n, events.OfType<LifeChanged>().Where(x => x.Player == p).Sum(x => x.Delta));
        foreach (var (to, n) in damage)
            // (Not one gone before the damage: "destroy target creature with flying, then 1 damage to each creature with flying".)
            if (!(to.IsObject && state.Object(to.Object.Value) is not { Zone: Zone.Battlefield } && !events.OfType<DamageDealt>().Any(x => x.Target == to)))
                Compare($"damage to {to}", n, events.OfType<DamageDealt>().Where(x => x.Target == to).Sum(x => x.Amount));
        foreach (var (p, n) in tokens)
            Compare($"{p} tokens", n, events.OfType<ObjectCreated>().Count(x => x.Object.IsToken && x.Object.Controller == p));
        foreach (var ((on, kind), n) in counters)
            // (Not one gone before they could be put on it: "sacrifice this: put a +2/+2 counter on target Chimera" naming itself.)
            if (state.Object(on) is { Zone: Zone.Battlefield })
                Compare($"{kind} counters on {on}", n, events.OfType<CountersChanged>().Where(x => x.Object == on && string.Equals(x.Kind, kind, StringComparison.OrdinalIgnoreCase) && x.Delta > 0).Sum(x => x.Delta));
        // (+1/+1 and -1/-1 counters change them too; an Aura or Role made as it resolved, in ways not judged.)
        int CountersOn(ObjectId on, string kind) => events.OfType<CountersChanged>().Where(x => x.Object == on && x.Kind == kind).Sum(x => x.Delta);
        if (!events.OfType<ObjectCreated>().Any(x => x.Object.IsToken && !x.Object.Card.Types.Contains("Creature")))
            foreach (var (on, (p, t)) in pumps)
                if (state.Object(on) is { Zone: Zone.Battlefield } pumped && before.Stats.TryGetValue(on, out var was))
                {
                    var now = Characteristics.Of(state, pumped);
                    var net = CountersOn(on, "+1/+1") - CountersOn(on, "-1/-1");
                    Compare($"power of {on}", was.Power + p + net, now.Power);
                    Compare($"toughness of {on}", was.Toughness + t + net, now.Toughness);
                }
        return differ;
    }

    static string Kind(Effect effect) => effect switch
    {
        Sequence { Steps: var steps } => steps.FirstOrDefault(x => Branches(x) is null) is { } part ? Kind(part) : "more than eight ways",
        Conditional { Then: var then, Else: var otherwise } => Branches(then) is null ? Kind(then) : otherwise is not null && Branches(otherwise) is null ? Kind(otherwise) : "more than eight ways",
        Optional { Effect: var taken } when Branches(taken) is null => Kind(taken),
        _ => effect.GetType().Name,
    };

    static string Detail(Effect step) => step switch
    {
        Draw d => $" count {d.Count?.GetType().Name} player {Describe(d.Player)}",
        GainLife g => $" amount {g.Amount?.GetType().Name} player {Describe(g.Player)}",
        LoseLife l => $" amount {l.Amount?.GetType().Name} player {Describe(l.Player)}",
        DealDamage d => $" source {d.Source?.GetType().Name} divided {d.Divided is not null} amount {string.Join(",", d.Portions.Select(x => x.Amount?.GetType().Name))} to {string.Join(",", d.Portions.Select(x => Describe(x.To)))}",
        CreateTokens c => $" count {c.Count?.GetType().Name} pereach {c.PerEach is not null} player {Describe(c.Player)}",
        PutCounters p => $" count {p.Counters.Count?.GetType().Name} on {Describe(p.Objects)}",
        Pump p => $" power {p.Power?.GetType().Name} on {Describe(p.Objects)}",
        Mill m => $" count {m.Count?.GetType().Name} player {Describe(m.Player)}",
        Discard d => $" count {d.Count?.GetType().Name} player {Describe(d.Player)}",
        _ => "",
    };

    static string Describe(Selector selector) => selector switch
    {
        null => "null",
        PlayerSelector p => "Player." + p.Kind,
        ObjectSelector o => $"Object.{o.Quantifier}{(o.Count is null ? "" : "." + o.Count.GetType().Name)}{(o.UpTo ? ".upto" : "")}",
        _ => selector.GetType().Name,
    };

    /// <summary>A filter read the same without the spell's targets and history: card types, colors, keywords, and "you control" or
    /// "your opponents control".</summary>
    static bool Plain(ObjectFilter filter) =>
        (filter.Kinds ?? []).All(k => k.Vocabulary is "CardType" or "Supertype" or "CreatureType" or "LandType" or "ArtifactType" or "EnchantmentType" || k is { Vocabulary: "ObjectKind", Value: "Permanent" or "Card" })
        && (filter.Qualifiers ?? []).All(q => q.Vocabulary is "CardType" or "ManaColor" or "Supertype" or "CreatureType" or "LandType" or "CombatState" or "TapState" or "Colorfulness")
        && (filter.Controller is null || filter.Controller.Player is PlayerSelector { Kind: PlayerKind.You or PlayerKind.YourOpponents or PlayerKind.EachOpponent, Where: null })
        && (filter.With ?? []).All(w => w is HasKeywords or CharacteristicBound { Value: Fixed });

    /// <summary>Whether a step changes none of the numbers judged, on a board of permanents without abilities.</summary>
    static bool Uncounted(Effect step) => step is Destroy or Exile or ChangeZone or Tap or Untap or Sacrifice or Reveal or LookAt or SearchLibrary or ShuffleInto or GainControl or CombatRestriction or CantBeTargeted or Regenerate
        or MustCombat or Attach or BecomesAspect or DoesntUntap or CantBeRegenerated or BecomeSaddled or AddMana or GainClassLevel or RemoveCounters
        // What is set up for later, chosen, or about costs and plays.
        or Shuffle or ChooseCards or ChooseEffect or CostModification or Delayed or PreventDamage or Replacement or PlayCard or Transform or GrantAbility or CantPlay or MustBlock or Lasting
        or KeywordAction { Actions: [{ Keyword: "Scry" or "Surveil" or "Goad" or "Detain" or "BecomeTheMonarch" or "Fateseal" }] };

    /// <summary>The ways an effect could go, each a plain list of steps; null where it isn't judged.</summary>
    static List<List<Effect>> Branches(Effect effect)
    {
        switch (effect)
        {
            case Sequence { Steps: var parts }:
            {
                List<List<Effect>> ways = [[]];
                foreach (var part in parts)
                {
                    if (Branches(part) is not { } branches)
                        return null;
                    ways = ways.SelectMany(way => branches.Select(branch => way.Concat(branch).ToList())).ToList();
                    if (ways.Count > 8)
                        return null;
                }
                return ways;
            }
            // "If …, … Otherwise, …": either.
            case Conditional { Then: var then, Else: var otherwise }:
                return Branches(then) is { } done && (otherwise is null ? [[]] : Branches(otherwise)) is { } other ? [.. done, .. other] : null;
            // "… unless they pay {2}", and what a clause before it may have made moot.
            case UnlessPaid { Payment: { Cost: PayMana, More: null }, Effect: var unless }:
                return Branches(unless) is { } unpaid ? [.. unpaid, []] : null;
            case Otherwise { Effect: var failing }:
                return Branches(failing) is { } failed ? [.. failed, []] : null;
            // "You may …": the caster here takes what it's offered.
            case Optional { Chooser: null or PlayerSelector { Kind: PlayerKind.You }, Effect: var taken }:
                return Declines ? [[]] : Branches(taken);
            default:
                List<Effect> single = [];
                return Flatten(effect, single) ? [single] : null;
        }
    }

    /// <summary>A step judged as it is.</summary>
    static bool Flatten(Effect effect, List<Effect> into)
    {
        switch (effect)
        {
            case Draw or Mill or Discard or GainLife or LoseLife or DealDamage or CreateTokens or PutCounters or Pump or LetVariable or ForEachOf or PlayerDoes or Fight or KeywordAction:
                into.Add(effect);
                return true;
            default:
                if (!Uncounted(effect))
                    return false;
                into.Add(effect);
                return true;
        }
    }
}
