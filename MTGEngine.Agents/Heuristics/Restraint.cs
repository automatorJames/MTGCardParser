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

    /// <summary>The mana the player could make now: what's in its pool and one for each untapped permanent of its with a mana ability (a land manifested face down has none).</summary>
    public static int ManaAvailable(GameState state, PlayerId me) =>
        state.Player(me).Pool.Total
        + state.Battlefield.Count(x => x.Controller == me && !x.Tapped && (x.Card.IsLand && !x.FaceDown || Characteristics.AbilitiesOf(state, x).Any(a => a is ActivatedAbility && MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => n is AddMana))));

    /// <summary>The mana a permanent's ward asks of a spell or ability that targets it; null without a ward paid in mana.</summary>
    public static int? WardCost(GameState state, GameObject obj)
    {
        int? most = null;
        foreach (var ability in Characteristics.AbilitiesOf(state, obj).OfType<TriggeredAbility>())
            if (ability is { Trigger: ObjectEvent { Events: var events }, Effect: UnlessPaid { Payment: PayCost { Cost: PayMana { Symbols: var symbols } } } } && events.Contains("BecomesTarget"))
                most = Math.Max(most ?? 0, ManaCost.Parse(string.Concat(symbols)).ManaValue);
        return most;
    }

    /// <summary>Whether a permanent's ward asks for a card discarded (Spectral Snatcher).</summary>
    public static bool WardTakesCard(GameState state, GameObject obj) =>
        Characteristics.AbilitiesOf(state, obj).OfType<TriggeredAbility>().Any(x => x is { Trigger: ObjectEvent { Events: var events }, Effect: UnlessPaid { Payment: PayCost { Cost: ActionCost { Action: Discard } } } } && events.Contains("BecomesTarget"));

    /// <summary>
    /// Whether targeting <paramref name="target"/> with <paramref name="source"/> (a spell being cast, or an ability of a
    /// permanent) would leave its ward unpaid: an opponent's warded permanent, with less mana left after the spell than
    /// the ward asks.
    /// </summary>
    /// <param name="cards">Also a ward paid by discarding a card, with none left in hand to discard.</param>
    public static bool WardUnaffordable(GameState state, PlayerId me, TargetRef target, ObjectId? source, IrNode slot = null, bool cards = true)
    {
        if (cards && target.Object is { } warded && state.Object(warded) is { } guarded && guarded.Controller != me && WardTakesCard(state, guarded)
            && !state.Player(me).Hand.Any(x => x != source))
            return true;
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
    public static bool Wasted(GameState state, PlayerId me, ObjectId source, IEnumerable<IrNode> roots, bool spendsItself = false, bool upTo = false)
    {
        foreach (var root in roots)
        {
            // (A modal spell as the engine reads it too: Boros Charm's "4 damage to target player or planeswalker" mode, judged
            // alone, found no planeswalker and kept the search from casting it.)
            if (NodeWalker.Nodes(root).Any(x => x is ChooseModes or ChooseOption or ModalEffect))
                continue;
            foreach (var slot in NodeWalker.Nodes(root).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target } && (upTo || !x.UpTo) && OnBattlefield(x.Filter)))
            {
                var asked = new ChooseTargets(me, "Choose a target", [], 1, 1, source, slot);
                var purpose = TargetIntent.Of(state, asked);
                if (purpose.Intent == Intent.Unknown || !TargetIntent.Alone(state, asked))
                    continue;
                bool Worth(GameObject x) =>
                    !ConditionFails(state, me, source, root, slot, x.Id) && (purpose.Intent == Intent.Help ? x.Controller == me
                    : x.Controller != me ? Characteristics.Of(state, x) is var traits && !traits.HasKeyword("Hexproof") && !traits.HasKeyword("Shroud") && !(state.Object(source) is { } from && Keywords.ProtectedFrom(state, x, traits, from))
                    : purpose.Saves && Threatened(state, me, TargetRef.Of(x.Id)));
                if (!state.Battlefield.Any(x => !(spendsItself && x.Id == source) && Filters.Matches(state, slot.Filter, x, me, source) && Worth(x)))
                    return true;
                // (Nor for an amount that is 0 now: Roaring Furnace's damage, "equal to the number of cards in your hand", with none.)
                bool Holds(IrNode x) => NodeWalker.Nodes(x).Contains(slot, ReferenceEqualityComparer.Instance);
                // (Told only of what comes first: a creature made by the step before is one more to count.)
                // (And only where the rest does nothing either: Last Stand has a Saproling for each Forest too.)
                if (!NodeWalker.Nodes(root).OfType<Sequence>().Any(x => x.Steps.Count > 1 && Holds(x) && !Holds(x.Steps[0]))
                    && roots.All(x => ReferenceEquals(x, root) || x is SpellAbility { Effect: { } rest } && (rest is Replacement || DoesNothing(state, me, source, rest)))
                    && NodeWalker.Nodes(root).OfType<Effect>().Any(x => Holds(x) && DoesNothing(state, me, source, x)))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether an effect does nothing now, for all it does is by a count that is 0: damage by the cards in a hand that is empty, a token for
    /// each counter on Twitching Doll with none. False where the count can't be told yet.
    /// </summary>
    static bool DoesNothing(GameState state, PlayerId me, ObjectId source, Effect effect)
    {
        // (What is cast from a hand has left it by then.)
        var then = state.Object(source) is { Zone: Zone.Hand } cast ? state.WithPlayer(state.Player(me) with { Hand = state.Player(me).Hand.Remove(source) }) with { Objects = state.Objects.SetItem(source, cast with { Zone = Zone.Stack }) } : state;
        EffectContext ctx = null;
        bool Zero(Quantity count)
        {
            if (count is Fixed { Value: 0 })
                return true;
            if (count is not (CountOf { Of: ObjectSelector } or DistinctCount { Among: ObjectSelector }))
                return false;
            // Of all there are now, not of what the effect itself chooses, shows or did, or what was paid for it (Monstrous Emergence's damage, by the
            // creature shown for it; Flesh Allergy's life, by the creatures that died this turn, the one sacrificed among them).
            if (!NodeWalker.Nodes(count).All(x => x switch
                {
                    PlayerSelector who => who is { Kind: PlayerKind.You or PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents or PlayerKind.EachPlayer or PlayerKind.AnyPlayer, Where: null },
                    ObjectSelector all => all.Quantifier == Quantifier.All,
                    Selector other => other is Self,
                    Related to => to.Relation is Relation.On or Relation.AttachedTo or Relation.ExiledWith or Relation.OtherThan,
                    Predicate told => told is CharacteristicBound or HasKeywords or WithCounters,
                    Quantity or Effect or Condition => x == count || x is Fixed,
                    _ => true,
                }))
                return false;
            // (A permanent on its way may be one of them itself, or come with counters: only a hand or a graveyard is as it was.)
            if (state.Object(source) is { Zone: Zone.Hand, Card: { IsInstant: false, IsSorcery: false } } && NodeWalker.Nodes(count).OfType<ObjectSelector>().Any(x => x.Filter?.Zone is null))
                return false;
            try
            {
                return Quantities.Evaluate(count, ctx ??= EffectContext.Snapshot(then, me, source)) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }
        return effect switch
        {
            Sequence { Steps: { Count: > 0 } steps } => steps.All(x => DoesNothing(state, me, source, x)),
            DealDamage { Divided: null, Portions: { Count: > 0 } portions } => portions.All(x => Zero(x.Amount)),
            CreateTokens tokens => Zero(tokens.Count) || Zero(tokens.PerEach),
            ForEachOf each => Zero(each.Count),
            Draw draw => Zero(draw.Count),
            Mill mill => Zero(mill.Count),
            GainLife gain => Zero(gain.Amount),
            LoseLife lose => Zero(lose.Amount),
            PutCounters { Counters.Count: { } count } => Zero(count),
            _ => false,
        };
    }

    /// <summary>
    /// Whether a spell kills a creature of the opponent's now that it won't once this turn's damage and "until end of turn" are gone:
    /// not one to wait with (Piggy Bank attacked into Fear of Isolation for Scorching Dragonfire to finish it, and the bot, with the mana
    /// for it all through its second main phase, passed: an instant can always be cast later).
    /// </summary>
    public static bool KillsOnlyNow(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card) is not { Card: { IsInstant: true } or { IsSorcery: true } } held)
            return false;
        var weakened = state.Battlefield.Where(x => x.Controller != me && (x.Damage > 0 || state.Temporary.Any(t => t.Target == x.Id && t.UntilEndOfTurn is not null)) && Characteristics.Of(state, x) is { IsCreature: true } t && !t.HasKeyword("Indestructible")).ToList();
        if (weakened.Count == 0)
            return false;
        var rested = state with { Temporary = state.Temporary.RemoveAll(t => t.UntilEndOfTurn is not null) };
        foreach (var effect in held.Card.Abilities.OfType<SpellAbility>().SelectMany(x => x.Effect is Sequence all ? all.Steps : [x.Effect]).Select(x => x is Lasting { Effect: var lasting } ? lasting : x))
        {
            var (slot, by) = Shrink(state, me, held.Id, effect);
            if (slot is null && effect is DealDamage { } && NodeWalker.Nodes(effect).OfType<ObjectSelector>().FirstOrDefault(x => x.Quantifier == Quantifier.Target) is { } aimed)
                (slot, by) = (aimed, TargetIntent.Of(state, new ChooseTargets(me, "Choose a target", [], 1, 1, held.Id, aimed)) is { Intent: Intent.Harm, Damage: { } damage } ? (int)damage : 0);
            if (slot?.Filter is not null && by > 0 && weakened.Any(x => Characteristics.Of(state, x).Toughness - x.Damage <= by && Characteristics.Of(rested, x).Toughness > by
                && Filters.Matches(state, slot.Filter, x, me, held.Id) && !Characteristics.Of(state, x).HasKeyword("Hexproof") && !Characteristics.Of(state, x).HasKeyword("Shroud")))
                return true;
        }
        return false;
    }

    /// <summary>A -X/-X on a target creature: its target slot and how much toughness it takes, X from its "where X is".</summary>
    static (ObjectSelector Slot, int By) Shrink(GameState state, PlayerId me, ObjectId source, Effect effect)
    {
        var (pump, name, definition) = effect switch
        {
            LetVariable { Effect: Pump p, Name: var n, Definition: var q } => (p, n, q),
            Pump p => (p, null, null),
            _ => (null, null, null),
        };
        if (pump is not { Objects: ObjectSelector { Quantifier: Quantifier.Target } slot, Remove: false })
            return (null, 0);
        var ctx = EffectContext.Snapshot(state, me, source);
        try
        {
            var by = pump.Toughness switch
            {
                Fixed { Value: < 0 and var v } => -v,
                Negated { Of: Variable { Name: var used } } when used == name && definition is not null => Quantities.Evaluate(definition, ctx),
                Negated { Of: not Variable and var amount } => Quantities.Evaluate(amount, ctx),
                _ => null,
            };
            // At zero toughness change, only recognize a pure stat change that also leaves power alone.
            var zeroChange = (pump.Power is null or Fixed { Value: 0 } || pump.Power == pump.Toughness)
                && pump is { Keywords: null or { Count: 0 }, ChoiceOf: null or { Count: 0 }, BaseStats: null };
            return by is > 0 || by == 0 && zeroChange ? (slot, by.Value) : (null, 0);
        }
        catch (Exception)
        {
            return (null, 0);
        }
    }

    /// <summary>
    /// Whether the effect does nothing to this target: a condition on the target itself guards it and fails ("destroy target
    /// creature if it has mana value 2 or less", Fatal Push: Search cast it at a mana value 5 Ishkanah without revolt).
    /// </summary>
    public static bool ConditionFails(GameState state, PlayerId me, ObjectId? source, IrNode root, ObjectSelector slot, ObjectId target)
    {
        if (slot.Binding is not { } binding)
            return false;
        foreach (var guarded in NodeWalker.Nodes(root).OfType<Conditional>().Where(c => c is { Else: null, Then: not null }
            && NodeWalker.Nodes(c.Then).Contains(slot, ReferenceEqualityComparer.Instance)
            && NodeWalker.Nodes(c.If).OfType<Reference>().Any(r => r.Binding == binding)))
        {
            var ctx = EffectContext.Snapshot(state, me, source) with { Bindings = new() { [binding] = [TargetRef.Of(target)] } };
            ctx.TargetsBySelector[slot] = [TargetRef.Of(target)];
            try
            {
                if (Conditions.Evaluate(guarded.If, ctx) == false)
                    return true;
            }
            catch (Exception)
            {
                // A condition the snapshot can't read is no reason to skip the target.
            }
        }
        return false;
    }

    /// <summary>
    /// <see cref="Wasted"/> for a spell cast as this action: its text as cast (cleaved, Parasitic Grasp without "Human": Search
    /// dealt 3 to its own Fearsome Werewolf for 3 life at 19, with no creature of the opponent's to target).
    /// </summary>
    public static bool SpellWasted(GameState state, PlayerId me, LegalAction action) =>
        action is CastSpell cast && state.Object(cast.Card) is { Card: var card } && !Shields(card)
        && (Wasted(state, me, cast.Card, cast.Alternative == Game.CleaveCast && card.Cleaved is { } cleaved ? cleaved.Abilities.OfType<SpellAbility>() : card.Abilities.OfType<SpellAbility>())
            || EdictForNothing(state, me, card)
            || SweepsNoneOfTheirs(state, me, card)
            || PacifismOnFreeSacrifice(state, me, cast.Card, card)
            || CopyNextSpellForNothing(state, me, cast, card)
            || GrantsTapForNothing(state, me, cast.Card, card));

    /// <summary>
    /// A spell that only gives a target creature a {T} ability for the turn ("until end of turn, target creature gains "{t}:
    /// return target nonland permanent to its owner's hand"", Retraction Helix) with no creature of its own that could tap
    /// for it this turn: Search cast it on Rona tapped, and on Rona the turn she entered.
    /// </summary>
    static bool GrantsTapForNothing(GameState state, PlayerId me, ObjectId source, CardDefinition card)
    {
        if (!(card.IsInstant || card.IsSorcery))
            return false;
        var effects = card.Abilities.OfType<SpellAbility>().Select(x => x.Effect is Lasting { Effect: var lasting } ? lasting : x.Effect).ToList();
        if (effects.Count == 0 || !effects.All(e => e is GrantAbility { Objects: ObjectSelector { Quantifier: Quantifier.Target }, Ability: ActivatedAbility { Costs: var costs } } && costs.Any(c => c is TapSelf)))
            return false;
        return effects.Cast<GrantAbility>().All(grant => !state.Battlefield.Any(x => x.Controller == me && !x.Tapped
            && Characteristics.Of(state, x) is { IsCreature: true } traits && (!x.EnteredThisTurn || traits.HasKeyword("Haste"))
            && Filters.Matches(state, ((ObjectSelector)grant.Objects).Filter, x, me, source)));
    }

    /// <summary>
    /// An instant or sorcery that does nothing but destroy, exile, shrink or damage all permanents of a kind no opponent controls (Search cast Day of Black Sun
    /// with its own Ashling the only small creature on the table).
    /// </summary>
    static bool SweepsNoneOfTheirs(GameState state, PlayerId me, CardDefinition card)
    {
        if (!(card.IsInstant || card.IsSorcery))
            return false;
        static IEnumerable<Effect> Steps(Effect effect) => effect switch
        {
            Sequence sequence => sequence.Steps.SelectMany(Steps),
            Lasting lasting => Steps(lasting.Effect),
            _ => [effect],
        };
        var (swept, harms) = (false, false);
        foreach (var effect in card.Abilities.OfType<SpellAbility>().SelectMany(x => Steps(x.Effect)))
        {
            if (effect is CantBeRegenerated)
                continue;
            var objects = effect switch
            {
                Destroy destroy => destroy.Objects,
                Exile exile => exile.Objects,
                Pump pump => pump.Objects,
                LoseAllAbilities lose => lose.Objects,
                // (Earthquake deals damage to each player too.)
                DealDamage { Portions: [var portion] } => portion.To,
                _ => null,
            };
            harms |= effect is Destroy or Exile or DealDamage || effect is Pump { Toughness: { } toughness } && CardRoles.Negative(toughness);
            // ("Destroy those creatures": what the step before it named.)
            if (swept && objects is Reference)
                continue;
            if (objects is not ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Filter: { Zone: null, Kinds: { Count: > 0 } kinds } }
                || kinds.Any(k => k.Vocabulary != "CardType" || k.Value == "Permanent")
                || state.Battlefield.Any(x => x.Controller != me && kinds.Any(k => Characteristics.Of(state, x).Types.Contains(k.Value))))
                return false;
            swept = true;
        }
        return swept && harms;
    }

    /// <summary>
    /// An instant or sorcery whose every effect is an opponent sacrificing permanents of a kind none of them controls
    /// (Search cast Vona's Hunger at a player with no creatures: nothing happened, for three lands and a card).
    /// </summary>
    static bool EdictForNothing(GameState state, PlayerId me, CardDefinition card)
    {
        if (!(card.IsInstant || card.IsSorcery))
            return false;
        var effects = card.Abilities.OfType<SpellAbility>().Select(x => x.Effect).ToList();
        // Each branch an edict: "if you have the city's blessing, instead …" read as either.
        static List<Sacrifice> Edicts(Effect effect) => effect switch
        {
            Sacrifice { Player: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.TargetOpponent } } sacrifice => [sacrifice],
            Instead { Effect: var instead } => Edicts(instead),
            Conditional { Then: var then, Else: var otherwise } => Edicts(then) is { } t && (otherwise is null ? [] : Edicts(otherwise)) is { } e ? [.. t, .. e] : null,
            Sequence { Steps: var steps } => steps.Select(Edicts).ToList() is var each && each.All(x => x is not null) ? each.SelectMany(x => x).ToList() : null,
            _ => null,
        };
        var found = effects.Select(Edicts).ToList();
        if (effects.Count == 0 || found.Any(x => x is null))
            return false;
        var edicts = found.SelectMany(x => x).ToList();
        if (edicts.Count == 0)
            return false;
        return edicts.All(edict => edict.Objects is ObjectSelector { Filter: { Kinds: { Count: > 0 } kinds } } && kinds.All(k => k.Vocabulary == "CardType")
            && !state.Battlefield.Any(x => x.Controller != me && kinds.Any(k => Characteristics.Of(state, x).Types.Contains(k.Value))));
    }

    /// <summary>
    /// A Pacifism-style aura (Hold for Ransom, Compulsory Rest) cast when every opposing creature it could enchant has a
    /// free self-sacrifice ability (Sakura-Tribe Elder, Spore Frog, Selfless Spirit): it sacrifices in response, fizzling the aura.
    /// </summary>
    static bool PacifismOnFreeSacrifice(GameState state, PlayerId me, ObjectId spellId, CardDefinition card)
    {
        if (!card.IsAura || card.Abilities.OfType<EnchantAbility>().FirstOrDefault() is not { Target: ObjectSelector { Filter: var filter } })
            return false;
        var nodes = card.Abilities.SelectMany(NodeWalker.Nodes).ToList();
        if (!nodes.Any(x => x is CombatRestriction { Cant: { Count: > 0 } c } && !c.All(k => k.StartsWith("BeBlocked", StringComparison.Ordinal)))
            || nodes.Any(x => x is LoseAllAbilities))
            return false;
        var foes = state.Battlefield.Where(x => x.Controller != me && Filters.Matches(state, filter, x, me, spellId)).ToList();
        return foes.Count > 0 && foes.All(foe => Characteristics.AbilitiesOf(state, foe).OfType<ActivatedAbility>()
            .Any(a => a.Costs is [ActionCost { Action: Sacrifice { Objects: null or Self } }]));
    }

    /// <summary>
    /// "When you next cast an instant or sorcery spell this turn, copy that spell" (Galvanic Iteration, Doublecast,
    /// Teach by Example, Repeated Reverberation): wasted when the player has no other matching spell in hand they can
    /// afford after casting this one.
    /// </summary>
    static bool CopyNextSpellForNothing(GameState state, PlayerId me, CastSpell cast, CardDefinition card)
    {
        if (!(card.IsInstant || card.IsSorcery))
            return false;
        var spells = card.Abilities.OfType<SpellAbility>().Select(x => x.Effect).Where(x => x is not Exile { Objects: Reference }).ToList();
        if (spells is not [Delayed { When: SpellCastEvent { Caster: PlayerSelector { Kind: PlayerKind.You }, Spell: ObjectSelector { Filter: { } wanted }, NextThisTurn: true }, Effect: CopySpell }])
            return false;
        var cost = cast.Free ? 0 : (card.ManaCost?.ManaValue ?? 0);
        var available = ManaPayment.Sources(state, me).Sum(s => s.Total) + state.Player(me).Pool.Total - cost;
        var spellFilter = wanted with { Zone = null };
        return !state.InZone(Zone.Hand, me).Any(other => other.Id != cast.Card
            && !other.Card.IsLand
            && (other.Card.ManaCost?.ManaValue ?? 0) <= available
            && Filters.Matches(state, spellFilter, other with { Zone = Zone.Stack }, me, cast.Card));
    }

    /// <summary>
    /// Whether a target filter picks permanents ("target nonbasic land", "target creature an opponent controls", "target Wall",
    /// "target artifact creature or black creature"), not cards elsewhere, spells or players. (By card type alone, Tunnel's "destroy
    /// target Wall" went unjudged, and with no Wall across the table the bot destroyed its own Wall of Fire.)
    /// </summary>
    static bool OnBattlefield(ObjectFilter filter) =>
        filter is not null && (filter.Zone is null || filter.Zone.Zone == "Battlefield")
        && (Filters.Alternatives(filter) is { Count: > 0 } each ? each.All(OnBattlefield) : filter.Kinds is { Count: > 0 } kinds && kinds.All(k => PermanentKinds.Contains(k.Vocabulary)));

    /// <summary>The vocabularies whose words name permanents, where the text names no other zone and says neither "spell" nor "card".</summary>
    static readonly HashSet<string> PermanentKinds = ["CardType", "CreatureType", "PermanentSubtype", "LandType", "ArtifactType", "EnchantmentType", "TokenWord"];

    /// <summary>Whether an activated ability's cost sacrifices or exiles its own permanent.</summary>
    public static bool SpendsItself(ActivatedAbility ability) =>
        ability.Costs.Any(c => c is ActionCost { Action: Sacrifice { Objects: Self } or Exile { Objects: Self } });

    static readonly string[] CombatKeywords = ["Deathtouch", "First strike", "FirstStrike", "Double strike", "DoubleStrike", "Trample"];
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
    /// at a permanent of its, or a sweeper that affects its creatures; or a fight this combat (its creature blocking,
    /// or attacking and blocked). With none, a shield is cast for nothing.
    /// </summary>
    static int Sign(Quantity amount) => amount is Fixed { Value: var v } ? Math.Sign(v) : amount is null ? 0 : 1;

    /// <summary>
    /// Whether none of the creatures a temporary pump could affect (itself, or those its target filter allows of the player's
    /// own) is attacking, blocking or blocked, or aimed at by an opponent's spell or ability, so +X/+X changes no fight.
    /// </summary>
    static bool PumpReachesNoFight(GameState state, PlayerId me, GameObject source, Pump pump)
    {
        var reach = pump.Objects switch
        {
            Self => [source],
            ObjectSelector { Quantifier: Quantifier.Target, Filter: var filter } => state.Battlefield
                .Where(x => x.Controller == me && Characteristics.Of(state, x).IsCreature && (filter is null || Filters.Matches(state, filter, x, me, source.Id))).ToList(),
            _ => null,
        };
        return reach is not null && !reach.Any(x => (Threatened(state, me, x) || x.Attacking || x.Blocking is not null) && !Thefts.HelpsTheThief(state, me, x, [pump]));
    }

    /// <summary>Whether this one creature faces something a shield could stop: aimed at by an opponent's spell or ability, a sweeper on the stack, or in a fight in combat.</summary>
    static bool Threatened(GameState state, PlayerId me, GameObject creature) =>
        state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object == creature.Id)
            || x.Kind == StackKind.Spell && (x.Spell ?? x.Source) is { } spell && state.Object(spell) is { Card: var card } && (card.IsInstant || card.IsSorcery) && x.Targets.Count == 0))
        || state.Step is Step.DeclareBlockers && (creature.Blocking is not null || creature.Attacking && state.Battlefield.Any(y => y.Blocks(creature.Id)));

    /// <summary>
    /// A legendary permanent cast while the player controls one of that name (a second Mox Opal): the legend rule puts one of
    /// them in the graveyard at once, a card spent for nothing.
    /// </summary>
    public static bool DuplicateLegend(GameState state, PlayerId me, LegalAction action)
    {
        bool Controlled(CardDefinition card) => card.Supertypes.Contains("Legendary")
            && state.Battlefield.Any(x => x.Controller == me && x.Card.Name == card.Name && Characteristics.Of(state, x).Supertypes.Contains("Legendary"));
        if (action is CastSpell cast && state.Object(cast.Card) is { Card: { IsInstant: false, IsSorcery: false } card })
            return Controlled(card);
        // A second legendary land played with another land in hand to play instead (Otawara, Soaring City played onto one and lost
        // to the legend rule, a Volcanic Island held): the land drop is spent for nothing.
        return action is PlayLand { Back: false } land && state.Object(land.Card) is { Card: { IsLand: true } played } && Controlled(played)
            && state.Player(me).Hand.Select(state.Object).Any(x => x is { Card: { IsLand: true } other } && x.Id != land.Card && !Controlled(other));
    }

    /// <summary>
    /// On the opponent's turn before blockers, a spell that leaves no mana for an instant in hand that answers the attack
    /// (Settle the Wreckage's "exile all attacking creatures", or one that destroys or exiles attacking creatures), with the
    /// opponent's creatures able to attack for a third of its life or more. Search cast Pull from Tomorrow in the opponent's
    /// first main phase, tapped all five lands, held two Settles, and took 11.
    /// </summary>
    public static bool SpendsCombatAnswer(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card) is not { Card: var card } || state.ActivePlayer == me
            || state.Step is not (Step.Upkeep or Step.Draw or Step.Main1 or Step.BeginCombat or Step.DeclareAttackers))
            return false;
        static bool Answers(CardDefinition c) => c.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes)
            .Any(n => n is Destroy or Exile && NodeWalker.Nodes(n).OfType<ObjectSelector>().Any(s => s.Filter?.Qualifiers?.Any(q => q is { Quality: "Attacking", Negated: false }) == true));
        if (Answers(card))
            return false;
        var incoming = state.Battlefield.Where(x => x.Controller != me && !x.PhasedOut && Characteristics.Of(state, x) is { IsCreature: true } t && !t.Cant("Attack"))
            .Sum(x => Math.Max(0, Characteristics.Of(state, x).Power));
        if (incoming * 3 < state.Player(me).Life)
            return false;
        var answers = state.Player(me).Hand.Where(id => id != cast.Card).Select(state.Object)
            .Where(x => x is not null && (x.Card.IsInstant || x.Card.Keywords.Contains("Flash")) && Answers(x.Card) && ManaPayment.CanPay(state, me, x.Card.ManaCost.WithX(0)))
            .ToList();
        var cost = (Game.CastsBack(cast.Alternative) && card.Back is not null ? card.Back : card).ManaCost.WithX(0);
        return answers.Count > 0 && !answers.Any(x => ManaPayment.CanPay(state, me, cost.Plus(x.Card.ManaCost.WithX(0))));
    }

    /// <summary>
    /// The damage the opponent's creatures would deal <paramref name="me"/> attacking now: their power, less the biggest
    /// each of its untapped creatures could block (a flier only by a flier or one with reach).
    /// </summary>
    public static int Incoming(GameState state, PlayerId me) => Search.CombatPlans.SwingBack(state, me, []);

    /// <summary>
    /// A spell cast at sorcery speed that leaves no mana for an instant in hand whose life gain would survive the opponent's
    /// next attack, when that attack is otherwise lethal (Search cast Gerrard's Verdict at 3 life with Caves of Koilos, its
    /// only white source, and couldn't cast Dromar's Charm's 5 life against a lethal Griselbrand).
    /// </summary>
    public static bool SpendsLifeSaver(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card) is not { Card: var card } || card.IsInstant || card.IsLand
            || state.ActivePlayer != me || !state.IsMainPhase)
            return false;
        // An instant that keeps the attack from coming at all: Cryptic Command's "tap all creatures your opponents control"
        // (Search tapped out for Tasigur with it in hand, at 5 life against 9 power, and died).
        static bool StopsAttack(CardDefinition c) => c.Abilities.SelectMany(NodeWalker.Nodes).OfType<Tap>()
            .Any(t => t.Objects is ObjectSelector { Quantifier: Quantifier.All, Filter: { Controller.Player: PlayerSelector { Kind: PlayerKind.YourOpponents or PlayerKind.EachOpponent or PlayerKind.AnyOpponent } } tapped }
                && tapped.Kinds?.Any(k => k.Value == "Creature") == true);
        // (A mode's too: Dromar's Charm's "you gain 5 life".)
        static int FixedGain(CardDefinition c) => c.Abilities.SelectMany(NodeWalker.Nodes)
            .OfType<GainLife>().Where(g => g.Player is PlayerSelector { Kind: PlayerKind.You } && g.Amount is Fixed).Select(g => ((Fixed)g.Amount).Value).DefaultIfEmpty(0).Max();
        if (FixedGain(card) > 0)
            return false;
        var life = state.Player(me).Life;
        var incoming = Incoming(state, me);
        // A creature cast blocks one of the attackers it can reach, the biggest.
        if (card.IsCreature)
            incoming -= state.Battlefield.Where(x => x.Controller != me && !x.PhasedOut && Characteristics.Of(state, x) is { IsCreature: true } a && !a.Cant("Attack")
                    && (!a.HasKeyword("Flying") || card.Keywords.Contains("Flying") || card.Keywords.Contains("Reach")))
                .Select(x => Characteristics.Of(state, x).Power).DefaultIfEmpty(0).Max();
        if (incoming < life)
            return false;
        var cost = card.ManaCost;
        var savers = state.Player(me).Hand.Where(id => id != cast.Card).Select(state.Object)
            .Where(x => x is not null && (x.Card.IsInstant || x.Card.Keywords.Contains("Flash")) && (life + FixedGain(x.Card) > incoming || StopsAttack(x.Card))
                && ManaPayment.CanPay(state, me, x.Card.ManaCost))
            .ToList();
        return savers.Count > 0 && !savers.Any(x => ManaPayment.CanPay(state, me, cost.Plus(x.Card.ManaCost)));
    }

    /// <summary>
    /// An aura that helps the creature it enchants ("gets +1/+1 and has first strike"), cast with no creature of its own to put it
    /// on: it can only go on an opponent's creature (Ethereal Armor and Hyena Umbra made a Zombie token a 9/9 first striker).
    /// </summary>
    /// <summary>
    /// A counterspell with nothing to counter: every spell of an opponent's on the stack can't be countered (Force of Will
    /// pitched at Thrun, the Last Troll).
    /// </summary>
    public static bool CountersNothing(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card)?.Card is not { } card)
            return false;
        // A creature whose enters trigger must counter a target spell (Spellstutter Sprite) cast with only its own spells on the
        // stack: it would counter one of them (Search flashed it in over its own Brinebarrow Intruder).
        if (card.IsCreature && card.Abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events }
                && events.Any(e => e.StartsWith("Enters", StringComparison.Ordinal)) && t.Effect is CounterSpell or LetVariable { Effect: CounterSpell })
            && state.Stack.Any(x => x.Kind == StackKind.Spell && x.Controller == me) && !state.Stack.Any(x => x.Kind == StackKind.Spell && x.Controller != me))
            return true;
        var effects = card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<Effect>().Where(x => x is not (Sequence or Optional)).ToList();
        if (effects.Count == 0)
            return false;
        var theirs = state.Stack.Where(x => x.Controller != me && x.Spell is { } id && state.Object(id) is not null).Select(x => (Item: x, Spell: state.Object(x.Spell.Value))).ToList();
        if (theirs.Count == 0)
            return false;
        if (effects[0] is CounterSpell)
            return theirs.All(x => Game.PlainlyUncounterable(state, x.Spell));
        // Soft counterspell ("counter target spell unless its controller pays {1}", Daze): wasted when every opponent's
        // spell on the stack is uncounterable or its controller has enough open mana to pay the tax.
        if (effects[0] is UnlessPaid { Effect: CounterSpell, Payment.Cost: PayMana { Symbols: var symbols } }
            && !symbols.Any(s => s.Contains('X', StringComparison.OrdinalIgnoreCase)))
        {
            var tax = ManaCost.Parse(string.Concat(symbols)).ManaValue;
            if (tax > 0)
                return theirs.All(x => Game.PlainlyUncounterable(state, x.Spell) || ManaAvailable(state, x.Item.Controller) >= tax);
        }
        return false;
    }

    /// <summary>
    /// A spell cast straight into an active on-board counter trigger (Chalice of the Void with charge counters equal
    /// to the spell's mana value): unless the spell can't be countered, it's thrown away for nothing.
    /// </summary>
    public static bool CounteredOnCast(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card) is not { } spellObj)
            return false;
        var face = Game.CastsBack(cast.Alternative) && spellObj.Card.Back is not null ? spellObj.Card.Back : spellObj.Card;
        if (Game.PlainlyUncounterable(state, spellObj))
            return false;
        // An X spell is countered only if every X it could pay lands on a counted mana value (Astral Cornucopia with X = 1 is
        // mana value 3, into a Chalice of the Void on 3): ChooseX picks one that doesn't where there is one.
        if (face.ManaCost.X > 0)
            return Enumerable.Range(0, Math.Max(0, cast.MaxX) + 1).All(x => CountersManaValue(state, face.ManaCost.ManaValue + face.ManaCost.X * x));
        return CountersManaValue(state, face.ManaCost.ManaValue);
    }

    /// <summary>
    /// Whether a permanent on the battlefield counters any spell of this mana value as it's cast: "whenever a player casts a spell
    /// with mana value equal to the number of charge counters on this artifact, counter that spell" (Chalice of the Void).
    /// </summary>
    public static bool CountersManaValue(GameState state, int mv)
    {
        foreach (var permanent in state.Battlefield)
        {
            var traits = Characteristics.Of(state, permanent);
            if (traits.LostAbilities)
                continue;
            foreach (var trigger in traits.Abilities.OfType<TriggeredAbility>())
            {
                if (trigger.Effect is not CounterSpell
                    || trigger.Trigger is not SpellCastEvent { Spell: ObjectSelector { Filter.With: { Count: > 0 } with } })
                    continue;
                if (with.OfType<CharacteristicBound>().FirstOrDefault(b => b.Characteristics is ["ManaValue"] && b.Comparison == Comparison.Equal) is { } bound
                    && Quantities.Evaluate(bound.Value, EffectContext.Snapshot(state, permanent.Controller, permanent.Id)) == mv)
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// An aura that would have to go on the wrong side: help with nothing of one's own it can enchant, or harm with nothing of the
    /// opponent's (Dead Weight with only our own creatures there, Steal Artifact with only our own artifacts).
    /// </summary>
    public static bool HelpsOnlyThem(GameState state, PlayerId me, LegalAction action) =>
        action is CastSpell cast && state.Object(cast.Card) is { Card.IsAura: true } aura
        && aura.Card.Abilities.OfType<EnchantAbility>().Select(e => e.Target).OfType<ObjectSelector>().FirstOrDefault() is { Filter: var filter } && OnBattlefield(filter)
        && (TargetIntent.AuraPurpose(state, aura, me).Intent switch
        {
            Intent.Help => !state.Battlefield.Any(x => x.Controller == me && Filters.Matches(state, filter, x, me, aura.Id)),
            Intent.Harm => !state.Battlefield.Any(x => x.Controller != me && Filters.Matches(state, filter, x, me, aura.Id)),
            _ => false,
        });

    /// <summary>
    /// A fog with no fight to stop ("prevent all combat damage that would be dealt this turn", Revealing Wind cast in its own
    /// beginning of combat with nothing of the opponent's on the battlefield): only once an opponent's creature attacks or blocks.
    /// </summary>
    public static bool FogForNothing(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card)?.Card is not { } card || !(card.IsInstant || card.IsSorcery))
            return false;
        var effects = card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<Effect>().Where(x => x is not (Sequence or Optional or LookAt)).ToList();
        if (effects.Count == 0 || !effects.All(x => x is PreventDamage { Kind: "Combat" }))
            return false;
        return !state.Battlefield.Any(x => x.Controller != me && (x.Attacking || x.Blocking is not null));
    }

    /// <summary>
    /// An instant whose every effect lasts until end of turn, cast in the end step or cleanup: it's over before anything can
    /// use it (Search cast Sudden Spoiling twice in the opponent's end step, discarding for nothing). Not one that kills
    /// (toughness lowered below 1): that lasts.
    /// </summary>
    public static bool ExpiresUnused(GameState state, PlayerId me, LegalAction action)
    {
        if (state.Step is not (Step.End or Step.Cleanup) || action is not CastSpell cast || state.Object(cast.Card)?.Card is not { IsInstant: true } card)
            return false;
        var spells = card.Abilities.OfType<SpellAbility>().ToList();
        if (spells.Count == 0)
            return false;
        static bool Fleeting(Effect effect, bool lasting) => effect switch
        {
            Lasting { Effect: var inner } => Fleeting(inner, true),
            Sequence { Steps: var steps } => steps.Count > 0 && steps.All(x => Fleeting(x, lasting)),
            Pump pump => (lasting || pump.Duration is not null)
                && pump.Toughness is null or Fixed { Value: >= 0 }
                && pump.BaseStats?.Toughness is null or Fixed { Value: > 0 },
            LoseAllAbilities => lasting,
            _ => false,
        };
        return spells.All(x => Fleeting(x.Effect, false));
    }

    public static bool UnderThreat(GameState state, PlayerId me)
    {
        var mine = state.Battlefield.Where(x => x.Controller == me && Characteristics.Of(state, x).IsCreature).ToList();
        if (mine.Count == 0)
            return false;
        if (state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object is { } id && state.Object(id) is { Controller: var owner } && owner == me)
            || SweepsCreatures(state, x, mine))))
            return true;
        return state.Step is Step.DeclareBlockers && mine.Any(x => x.Blocking is not null || x.Attacking && state.Battlefield.Any(y => y.Blocks(x.Id)));
    }

    /// <summary>
    /// A combat trick spent for a little damage (Search cast Jump Scare, +2/+2 for the turn, on an attacker no one had blocked, early
    /// in the game): an instant that does nothing lasting, with no fight for it to change and nothing aimed at its creatures. It's kept
    /// for a fight, unless its damage could win the game now, or a creature of its own answers to being targeted or to the cast.
    /// </summary>
    public static bool SpendsTrick(GameState state, PlayerId me, LegalAction action, bool overOwn = false)
    {
        if (action is not CastSpell cast || state.Object(cast.Card) is not { Zone: Zone.Hand, Card: { IsInstant: true } card } || !OnlyForAFight(card)
            // (With overOwn, spells and triggers waiting to resolve that threaten none of its creatures are no reason to cast one: Search
            // answered an opponent's Growing Dread, which manifests, with Jump Scare in their main phase.)
            || !overOwn && !state.StackIsEmpty || UnderThreat(state, me) && !(overOwn && NoAnswer(state, me, card)))
            return false;
        // (A card it would discard at the end of the turn is better cast.)
        if (state.Step == Step.End && state.ActivePlayer == me && state.Player(me).Hand.Count > 7)
            return false;
        if (AnswersCasts(state, me))
            return false;
        return !CouldWin(state, me, card);
    }

    /// <summary>
    /// Whether a combat trick aimed at one of its creatures goes to one with no part in the fight there is (Search blocked with a Glimmer and a
    /// Gremlin and cast Jump Scare on the Glimmer Seeker that had stayed out of it): it neither blocks nor is blocked, and nothing of the
    /// opponent's on the stack is aimed at it. Not while the damage could win the game, or its creatures answer to being targeted or to the cast.
    /// </summary>
    public static bool OutsideTheFight(GameState state, PlayerId me, ObjectId? spell, TargetRef target)
    {
        if (spell is not { } id || state.Object(id) is not { Zone: Zone.Hand or Zone.Stack, Card: { IsInstant: true } card } || state.Step != Step.DeclareBlockers || !OnlyForAFight(card)
            || target.Object is not { } aimed || state.Object(aimed) is not { Zone: Zone.Battlefield } held || held.Controller != me)
            return false;
        if (held.Blocking is not null || held.Attacking && state.Battlefield.Any(x => x.Blocks(aimed))
            || state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object == aimed) || SweepsCreatures(state, x, [held]))))
            return false;
        return !AnswersCasts(state, me) && !(held.Attacking && CouldWin(state, me, card));
    }

    /// <summary>
    /// Whether the trick, with no fight on, does nothing about what is aimed at its creatures: power alone saves none (Turn Inside Out in
    /// response to Stay Hidden, Stay Silent), though one that leaves something behind for a creature that dies is worth it for one about to.
    /// </summary>
    static bool NoAnswer(GameState state, PlayerId me, CardDefinition card)
    {
        if (state.Step is Step.DeclareBlockers || card.Abilities.SelectMany(NodeWalker.Nodes).OfType<Pump>().Any(x => x.Toughness is not (null or Fixed { Value: 0 }) || x.Keywords is { Count: > 0 }))
            return false;
        return !LeavesSomething(card) || !state.Stack.Any(x => x.Controller != me && x.Effects.SelectMany(NodeWalker.Nodes).Any(n => n is Destroy or DealDamage or Sacrifice or Fight or Pump { Toughness: Negated or Fixed { Value: < 0 } }));
    }

    /// <summary>Whether the trick gives its player something as the creature it went to dies: "when that creature dies this turn, manifest dread".</summary>
    static bool LeavesSomething(CardDefinition card) => card.Abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectEvent>().Any(x => x.Events.Contains("Dies"));

    /// <summary>
    /// Whether a trick for the turn goes to a creature with no fight left to be in (Turn Inside Out, +3/+0, on its own tapped 0/2 in the
    /// opponent's main phase, for Stay Hidden, Stay Silent was aimed at another): one that neither attacks nor blocks and can't any more
    /// this turn, with nothing of the opponent's aimed at it that it might save it from.
    /// </summary>
    public static bool NoFightLeft(GameState state, PlayerId me, ObjectId? spell, TargetRef target)
    {
        if (spell is not { } id || state.Object(id) is not { Zone: Zone.Hand or Zone.Stack, Card: { IsInstant: true } card } || !OnlyForAFight(card)
            || target.Object is not { } aimed || state.Object(aimed) is not { Zone: Zone.Battlefield } held || held.Controller != me || Characteristics.Of(state, held) is not { IsCreature: true } traits)
            return false;
        var fights = held.Attacking || held.Blocking is not null || !held.Tapped
            && (state.ActivePlayer == me ? state.Step < Step.DeclareAttackers && !traits.Cant("Attack") : state.Step < Step.DeclareBlockers && !traits.Cant("Block"));
        // (Nor one the opponent has it sacrifice a creature by, where the trick leaves something behind: Vile Mutilator's trigger on the stack.)
        return !fights && !AnswersCasts(state, me) && !state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object == aimed) || SweepsCreatures(state, x, [held])
            || LeavesSomething(card) && x.Effects.SelectMany(NodeWalker.Nodes).Any(n => n is Sacrifice)));
    }

    internal static bool AnswersCasts(GameState state, PlayerId me) =>
        state.Battlefield.Where(x => x.Controller == me && !x.PhasedOut).Any(x => Characteristics.AbilitiesOf(state, x).OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Events: var events } && events.Any(e => e is "Cast" or "BecomesTarget")));

    /// <summary>Whether what the trick adds to its attack this turn could win the game, unblocked.</summary>
    static bool CouldWin(GameState state, PlayerId me, CardDefinition card)
    {
        if (state.ActivePlayer != me || state.Step > Step.DeclareBlockers)
            return false;
        var mine = state.Battlefield.Where(x => x.Controller == me && !x.PhasedOut).ToList();
        var hitting = mine.Where(x => Characteristics.Of(state, x) is { IsCreature: true } t && (state.Step >= Step.DeclareAttackers ? x.Attacking : !x.Tapped && !t.Cant("Attack")))
            .Select(x => Math.Max(0, Characteristics.Of(state, x).Power)).ToList();
        if (hitting.Count == 0)
            return false;
        var pumps = card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<Pump>().ToList();
        if (pumps.Any(p => p.Power is not (null or Fixed)))
            return true;
        var more = pumps.Sum(p => p.Power is Fixed { Value: var v } ? v : 0);
        if (pumps.SelectMany(p => p.Keywords ?? []).Any(k => k.Keyword is "DoubleStrike" or "Double strike"))
            more += hitting.Max() + more;
        return state.Players.Any(x => x.Id != me && x.Life <= hitting.Sum() + more);
    }

    /// <summary>
    /// Whether a permanent cast now, or a room's door unlocked now, would have nothing to do as it arrives: a noncreature whose
    /// "when this enters" or "when you unlock this door" has no target worth it (Glassworks's 4 damage and Chainsaw's 3 with no
    /// creature of the opponent's, Meat Locker tapping its own, Baseball Bat with no creature to hold it), or an aura that holds
    /// down a creature with none of the opponent's left that isn't held already or warded past its mana. It keeps till there is
    /// one. Not while its player has something that watches enchantments or rooms.
    /// </summary>
    /// <param name="returns">Nor a card to return from its graveyard (Cadaver Lab went down on the second turn, no creature card there).</param>
    public static bool ArrivesIdle(GameState state, PlayerId me, LegalAction action, bool returns = false)
    {
        var (id, face) = Arriving(state, action);
        if (face is null || face.IsCreature || face.IsInstant || face.IsSorcery || face.IsLand)
            return false;
        if (state.Object(id) is { Card.IsAura: true } aura)
            return TargetIntent.AuraPurpose(state, aura, me).Intent == Intent.Harm
                && aura.Card.Abilities.OfType<EnchantAbility>().Any(e => e.Target is ObjectSelector { Filter.Kinds: { } kinds } && kinds.Any(k => k.Value == "Creature"))
                && !state.Battlefield.Any(x => x.Controller != me && Characteristics.Of(state, x) is { IsCreature: true } held
                    && !(held.Cant("Attack") && held.Cant("Block")) && !WardUnaffordable(state, me, TargetRef.Of(x.Id), id));
        var arrivals = Arrivals(face);
        return arrivals.Count > 0 && arrivals.All(t => Wasted(state, me, id, [t], upTo: true) || NothingToGiveUp(state, me, id, t) || returns && ReturnsNothing(state, me, id, t))
            && !state.Battlefield.Any(x => x.Controller == me && Characteristics.AbilitiesOf(state, x).SelectMany(NodeWalker.Nodes).Any(n => n is PlayerEvent { Event: "FullyUnlocksARoom" }));
    }

    /// <summary>
    /// Whether the action casts an aura that would remove something as it arrives, with nothing of the opponent's there to remove: Sheltered by
    /// Ghosts went on Wary Watchdog for its +1/+0 and lifelink on the third turn, across from an empty board.
    /// </summary>
    public static bool RemovesNothingYet(GameState state, PlayerId me, LegalAction action) =>
        Arriving(state, action) is { Face: { IsAura: true } aura, Id: var id } && Arrivals(aura).Where(t => NodeWalker.Nodes(t.Effect).Any(n => n is Exile or Destroy or DealDamage)).ToList() is { Count: > 0 } removing
        && removing.All(t => Wasted(state, me, id, [t], upTo: true));

    /// <summary>Whether all an arrival does is return a card from its player's graveyard, with none there it could be.</summary>
    static bool ReturnsNothing(GameState state, PlayerId me, ObjectId source, TriggeredAbility arrival) =>
        arrival.Effect is ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Target, Filter: { Zone.Zone: "Graveyard" } filter } }
        && !state.Player(me).Graveyard.Any(x => state.Object(x) is { } card && Filters.Matches(state, filter, card, me, source));

    /// <summary>
    /// Whether all an arrival does is asked for with a sacrifice ("you may sacrifice another enchantment or creature. If you do, draw two
    /// cards") and there is nothing to sacrifice: Disturbing Mirth was cast on the second turn with only lands out.
    /// </summary>
    static bool NothingToGiveUp(GameState state, PlayerId me, ObjectId source, TriggeredAbility arrival) =>
        arrival.Effect is Sequence { Steps: { Count: > 1 } steps } && steps[0] is Optional { Effect: Sacrifice { Player: PlayerSelector { Kind: PlayerKind.You }, Objects: ObjectSelector { Filter: { } given } } }
        && steps.Skip(1).All(x => x is Conditional { If: OutcomeCondition { Result: "Did" }, Else: null })
        && !state.Battlefield.Any(x => x.Controller == me && x.Id != source && Filters.Matches(state, given, x, me, source));

    /// <summary>
    /// Whether the permanent cast, or the door unlocked, is there to remove something and does no more: an aura that holds down a
    /// creature (Unable to Scream), or a noncreature whose every arrival takes a target of the opponent's (Trapped in the Screen,
    /// Glassworks). What it's spent on matters more than having it out.
    /// </summary>
    public static bool OnlyRemoves(GameState state, PlayerId me, LegalAction action)
    {
        var (id, face) = Arriving(state, action);
        if (face is null || face.IsCreature || face.IsInstant || face.IsSorcery || face.IsLand)
            return false;
        if (state.Object(id) is { Card.IsAura: true } aura)
            return TargetIntent.AuraPurpose(state, aura, me).Intent == Intent.Harm;
        return Arrivals(face) is { Count: > 0 } arrivals && arrivals.All(t => NodeWalker.Nodes(t.Effect).OfType<Effect>().All(e => e is Destroy or Exile or DealDamage or GainControl or Sequence)
            && NodeWalker.Nodes(t.Effect).OfType<ObjectSelector>().Any(s => s.Quantifier == Quantifier.Target && OnBattlefield(s.Filter)));
    }

    /// <summary>
    /// Whether the aura being cast takes all abilities and power from a creature that has none any more (a second Unable to Scream went
    /// on the Osseous Sticktwister the first was on).
    /// </summary>
    public static bool NothingLeft(GameState state, ObjectId? aura, TargetRef target) =>
        aura is { } casting && state.Object(casting) is { Card: { IsAura: true } card, Zone: not Zone.Battlefield } && target.Object is { } id && state.Object(id) is { Zone: Zone.Battlefield } held
        && card.Abilities.OfType<StaticAbility>().Any(a => NodeWalker.Nodes(a.Effect) is var nodes && nodes.OfType<LoseAllAbilities>().Any() && nodes.OfType<Animate>().Any(x => x.BaseStats?.Power is Fixed { Value: 0 }))
        && Characteristics.Of(state, held) is { IsCreature: true, Power: <= 0 } traits && traits.Abilities.Count == 0
        && state.Battlefield.Any(x => x.AttachedTo == id && x.Card.Abilities.OfType<StaticAbility>().Any(a => NodeWalker.Nodes(a.Effect).OfType<LoseAllAbilities>().Any()));

    /// <summary>What the action puts on the battlefield, or the face of the room whose door it unlocks.</summary>
    internal static (ObjectId Id, CardDefinition Face) Arriving(GameState state, LegalAction action) =>
        action switch
        {
            CastSpell cast when state.Object(cast.Card) is { } spell => (cast.Card, Game.CastsBack(cast.Alternative) && spell.Card.Back is not null ? spell.Card.Back : spell.Card),
            UnlockDoor door when state.Object(door.Room) is { } room => (door.Room, Game.LockedDoors(room).Where(x => x.Back == door.Back).Select(x => x.Face).FirstOrDefault()),
            _ => (default, null),
        };

    /// <summary>Whether casting the spell, unlocking the door or using the ability can take one of these creatures out of the way (<see cref="TargetIntent.TakesOut"/>) as it resolves or arrives.</summary>
    /// <param name="loyalty">Also a planeswalker's ability (Kaito's, that taps a creature).</param>
    public static bool Opens(GameState state, PlayerId me, LegalAction action, IReadOnlyList<ObjectId> openers, bool loyalty = false)
    {
        IEnumerable<IrNode> does;
        ObjectId id;
        if (action is ActivateAbility use)
        {
            if (state.Object(use.Source) is not { } from || Characteristics.AbilitiesOf(state, from).ElementAtOrDefault(use.Index) is not { } ability || !(ability is ActivatedAbility || loyalty && ability is LoyaltyAbility))
                return false;
            (id, does) = (use.Source, [(ability as ActivatedAbility)?.Effect ?? (ability as LoyaltyAbility)?.Effect]);
            if (ability is ActivatedAbility { Costs: { } costs } && costs.Any(c => CostsAnAttacker(state, me, from, c)))
                return false;
        }
        else
        {
            (id, var face) = Arriving(state, action);
            if (face is null || face.Abilities.OfType<AdditionalCost>().Any(c => CostsAnAttacker(state, me, null, c.Cost)))
                return false;
            does = face.IsInstant || face.IsSorcery ? face.Abilities.OfType<SpellAbility>() : face.IsAura ? face.Abilities.OfType<EnchantAbility>() : Arrivals(face);
        }
        return does.Where(x => x is not null).SelectMany(x => x is EnchantAbility { Target: ObjectSelector worn } ? [worn] : NodeWalker.Nodes(x).OfType<ObjectSelector>().Where(y => y.Quantifier == Quantifier.Target && OnBattlefield(y.Filter)))
            .Any(slot => openers.Select(state.Object).Any(x => Filters.Matches(state, slot.Filter, x, me, id)
                && TargetIntent.TakesOut(state, new ChooseTargets(me, "Choose a target", [TargetRef.Of(x.Id)], 1, 1, id, slot), x)));
    }

    /// <summary>Whether the cost takes one of the creatures that would attack out of the attack: tapped or given up, with nothing else to give up (Final Vengeance).</summary>
    static bool CostsAnAttacker(GameState state, PlayerId me, GameObject source, Cost cost)
    {
        bool Attacks(GameObject x) => Search.CombatPlans.CanAttack(state, x, Characteristics.Of(state, x));
        return cost switch
        {
            CompoundCost { Parts: var parts } => parts.Any(c => CostsAnAttacker(state, me, source, c)),
            CostChoice { Options: var choice } => choice.All(c => CostsAnAttacker(state, me, source, c)),
            TapSelf or ActionCost { Action: Sacrifice { Objects: Self } } => source is not null && Attacks(source),
            ActionCost { Action: Sacrifice { Objects: ObjectSelector { Filter: var filter } } } =>
                !state.Battlefield.Any(x => x.Controller == me && !Attacks(x) && Filters.Matches(state, filter, x, me, source?.Id ?? default)),
            _ => false,
        };
    }

    /// <summary>What a card does as it enters, or as the door is unlocked.</summary>
    internal static List<TriggeredAbility> Arrivals(CardDefinition face) =>
        face.Abilities.OfType<TriggeredAbility>().Where(t => t.Trigger is NamedEvent { Kind: "UnlockThisDoor" }
            || t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("EntersTheBattlefield")).ToList();

    /// <summary>Whether the action moves an equipment from one of its own creatures to another.</summary>
    public static bool MovesEquipment(GameState state, PlayerId me, LegalAction action) =>
        action is ActivateAbility a && state.Object(a.Source) is { AttachedTo: { } host } source && state.Object(host)?.Controller == me
        && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(a.Index) is ActivatedAbility { Effect: Attach { Attachment: Self } };

    /// <summary>Whether all a spell does is boost creatures for the turn (what it does as one dies this turn included).</summary>
    internal static bool OnlyForAFight(CardDefinition card) =>
        CardRoles.Of(card) == Role.Trick
        && card.Abilities.OfType<SpellAbility>().ToList() is { Count: > 0 } spell
        && spell.All(x => Passing(x.Effect, false));

    static bool Passing(Effect effect, bool lasting) => effect switch
    {
        Sequence { Steps: var steps } => steps.All(x => Passing(x, lasting)),
        Lasting { Effect: var within } => Passing(within, true),
        Pump { Remove: false } pump => lasting || pump.Duration is not null,
        Animate => lasting,
        Delayed => true,
        _ => false,
    };

    // Sleight of Hand can't hurt the creatures Brave the Elements shields. Pyroclasm can, even without targets.
    static bool SweepsCreatures(GameState state, StackItem item, List<GameObject> mine)
    {
        var source = item.Source ?? item.Spell;
        var ctx = EffectContext.Snapshot(state, item.Controller, source) with { X = item.X, TriggerSubject = item.Subject, LastAmount = item.Amount ?? 0 };
        bool Hits(Selector selector) => selector is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each }
            && Resolver.Objects(selector, ctx).Any(id => mine.Any(x => x.Id == id));
        return item.Effects.SelectMany(NodeWalker.Nodes).Any(effect => effect switch
        {
            Destroy destroy => Hits(destroy.Objects),
            DealDamage damage => damage.Portions.Any(p => Hits(p.To)),
            Fight fight => Hits(fight.Fighter) || Hits(fight.Opponent),
            _ => false,
        });
    }

    /// <summary>
    /// Whether to keep the land in hand rather than play it: it's the player's last card, and the mana it already has
    /// covers everything its permanents could spend mana on (their abilities, a locked door), the costliest card left in its
    /// library and the flashback in its graveyard (with two to spare below six lands), so the land adds nothing this turn but
    /// an empty hand.
    /// </summary>
    /// <param name="beside">Its permanents' costs and a card it draws are to be paid in one turn (not so for the rollouts' player, which was measured without it).</param>
    public static bool HoldLastLand(GameState state, PlayerId me, bool beside = true)
    {
        var hand = state.Player(me).Hand;
        if (hand.Count != 1 || state.Object(hand[0]) is not { Card.IsLand: true })
            return false;
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        // Nor while it could still draw something it couldn't cast: a player knows their own deck (three Plains left by Pox,
        // Eternal Dragon's seven mana still in the library).
        var costliest = state.Player(me).Library.Select(state.Object).Where(x => x is { Card.IsLand: false }).Select(x => x.Card.ManaCost.ManaValue).DefaultIfEmpty(0).Max();
        // Nor with a use for its mana on the battlefield beside what it draws: with Shattered Yard to unlock for five and Meat Locker the draw, eight lands
        // did one of the two a turn while an Island stayed in hand.
        var wanted = Math.Max(MostManaWanted(state, me), state.Battlefield.Where(x => x.Controller == me).SelectMany(Game.LockedDoors).Sum(x => x.Face.ManaCost.ManaValue));
        // Nor while a card in its graveyard could be cast or used again for more: Reckless Charge's flashback {2}{r}, an unearth,
        // escape, embalm or disturb cost, retrace or jump-start at the card's own cost, an ability that works from there.
        var flashback = state.Player(me).Graveyard.Select(state.Object).Where(x => x is not null).Select(GraveyardMana).DefaultIfEmpty(0).Max();
        // And with two lands to spare while it has few: a land more is a second spell in a turn (two Mountains and a deck of
        // one- and two-drops). With six or more, enough for the costliest is enough (eight lands, Shroudstomper's seven the
        // most it could draw): the land is played when there's something to spend it on, and the opponent sees a card in hand.
        return lands >= Math.Max(beside ? wanted + costliest : Math.Max(MostManaWanted(state, me), costliest), flashback) + (lands >= 6 ? 0 : 2);
    }

    static readonly HashSet<string> _fromTheGraveyard = ["Flashback", "Escape", "Unearth", "Embalm", "Eternalize", "Disturb", "Scavenge", "Encore", "Harmonize"];
    static readonly HashSet<string> _atItsOwnCost = ["Retrace", "JumpStart", "Aftermath", "Mayhem"];

    /// <summary>The most mana a card in the graveyard asks to be used from there: its keyword's cost, its own cost to cast again, an ability's mana.</summary>
    static int GraveyardMana(GameObject card)
    {
        static int Of(MTGRulesIR.Model.Cost cost) => cost is PayMana mana ? ManaCost.Parse(string.Concat(mana.Symbols)).ManaValue : 0;
        var most = 0;
        foreach (var keyword in card.Card.Abilities.OfType<KeywordLine>().SelectMany(k => k.Keywords))
            most = Math.Max(most, _fromTheGraveyard.Contains(keyword.Keyword) ? Of(keyword.Cost) : _atItsOwnCost.Contains(keyword.Keyword) ? card.Card.ManaCost.ManaValue : 0);
        foreach (var ability in card.Card.Abilities.OfType<ZoneAbility>().Where(x => x.Zone == Zone.Graveyard))
            most = Math.Max(most, ability.Ability.Costs.Sum(Of));
        return most;
    }

    /// <summary>
    /// Whether a standing rule lets the player cast spells only at sorcery speed or only in their own turn (Teferi, Time
    /// Raveler's): an answer held for the opponent's turn can never be cast (Search held two Vensers, Shaper Savant, to the end).
    /// </summary>
    public static bool SorcerySpeedOnly(GameState state, PlayerId me) =>
        Characteristics.ActiveStatics(state).Any(x => x.Effect is PlayOnlyWhen { Verb: "Cast", When: "SorcerySpeed" or "OwnTurn" } only
            && Resolver.Players(state, only.Player, x.Source.Controller, x.Source.Id).Contains(me));

    /// <summary>
    /// The mana to keep open on its own turn for a flash creature in hand that answers a spell (<see cref="CardRoles.AnswersTheStack"/>):
    /// the costliest of those the mana it could make now pays for; 0 with none.
    /// </summary>
    public static int OpenFor(GameState state, PlayerId me)
    {
        if (SorcerySpeedOnly(state, me))
            return 0;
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

    /// <summary>
    /// An activation that does nothing a player would want: animating a creature land that's already a creature, or
    /// that an activation already on the stack animates (Mishra's Factory activated three times in one combat); and
    /// sacrificing a permanent to destroy or exile "each" of some kind when none of the opponent's are among them
    /// (Powder Keg with no artifact or creature of that mana value).
    /// </summary>
    static readonly HashSet<string> Evasion = ["Flying", "Shadow", "Horsemanship", "Fear", "Intimidate", "Menace", "Trample", "Skulk"];

    static bool DiscardsForNothing(GameState state, PlayerId me, GameObject source, ActivatedAbility ability)
    {
        if (!ability.Costs.Any(c => c is ActionCost { Action: Discard }) || source.Zone != Zone.Battlefield)
            return false;
        var steps = ability.Effect is Sequence { Steps: var listed } ? listed : [ability.Effect];
        if (!steps.Any(x => x is Pump) || !steps.All(x => x is Pump { Objects: Self } or BecomesAspect { Objects: Self }))
            return false;
        // (Discarding is the point with a madness card in hand, one with something to do: not a counterspell with no spell of
        // theirs on the stack, Circular Logic discarded to Wild Mongrel outside combat and its madness trigger aimed at nothing.)
        var theirSpell = state.Stack.Any(x => x.Kind == StackKind.Spell && x.Controller != me);
        if (state.Player(me).Hand.Select(state.Object).Any(x => x is not null && x.Card.Keywords.Any(k => k.StartsWith("Madness", StringComparison.Ordinal))
                && (theirSpell || !x.Card.Abilities.OfType<SpellAbility>().SelectMany(a => NodeWalker.Nodes(a.Effect)).Any(n => n is CounterSpell))))
            return false;
        var traits = Characteristics.Of(state, source);
        var pumps = steps.OfType<Pump>().ToList();
        var granted = pumps.SelectMany(p => p.Keywords ?? []).Select(k => k.Keyword).ToList();
        var statsless = pumps.All(p => p.Power is null && p.Toughness is null);
        if (statsless && granted.Count > 0 && granted.All(traits.HasKeyword))
            return true;
        if (source.Attacking || source.Blocking is not null)
            return false;
        // Something of the opponent's on the stack aimed at it, or a spell that could hit every creature.
        if (state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object == source.Id)
            || x.Kind == StackKind.Spell && x.Targets.Count == 0 && (x.Spell ?? x.Source) is { } spell && state.Object(spell) is { Card: var card } && (card.IsInstant || card.IsSorcery))))
            return false;
        // Evasion before its own attack, past an untapped creature that could otherwise block it.
        if (statsless && state.ActivePlayer == me && state.Step < Step.DeclareAttackers && !source.Tapped && granted.Any(Evasion.Contains)
            && state.Battlefield.Any(x => x.Controller != me && !x.Tapped && Characteristics.Of(state, x) is { IsCreature: true } blocker
                && granted.Any(k => !blocker.HasKeyword(k) && !(k == "Flying" && blocker.HasKeyword("Reach")))))
            return false;
        return true;
    }

    /// <summary>
    /// Whether the spell resolving offers to sacrifice something to copy itself (Chain of Vapor) when its copy would find no
    /// target: no permanent its targeted effect could take.
    /// </summary>
    public static bool CopyFindsNothing(GameState state, PlayerId me)
    {
        if (state.Stack.Count == 0 || state.Stack[^1] is not { Kind: StackKind.Spell } resolving)
            return false;
        var nodes = resolving.Effects.SelectMany(NodeWalker.Nodes).ToList();
        if (!nodes.Any(x => x is CopySpell) || !nodes.Any(x => x is Optional { Effect: Sacrifice }))
            return false;
        var aimed = nodes.OfType<ObjectSelector>().FirstOrDefault(x => x.Quantifier == Quantifier.Target);
        if (aimed?.Filter is not { } filter)
            return false;
        return !state.Battlefield.Any(x => Filters.Matches(state, filter, x, resolving.Controller, resolving.Source));
    }

    /// <summary>
    /// Whether a land entering untapped rather than tapped lets something in hand be cast now that couldn't be without it: on
    /// its own turn any spell, on the opponent's an instant or a card with flash. By mana value, against its untapped lands.
    /// </summary>
    public static bool UntappedLandHelps(GameState state, PlayerId me)
    {
        var untapped = state.Battlefield.Count(x => x.Controller == me && !x.Tapped && Characteristics.Of(state, x).Types.Contains("Land"));
        var mine = state.ActivePlayer == me;
        // (Two one-drops with one land untapped want the second too.)
        return state.Player(me).Hand.Select(state.Object).Where(x => x is not null && !x.Card.IsLand
            && x.Card.ManaCost.ManaValue <= untapped + 1
            && (mine || x.Card.IsInstant || x.Card.Keywords.Contains("Flash"))).Sum(x => x.Card.ManaCost.ManaValue) > untapped;
    }

    /// <summary>
    /// A mode that can be chosen but would do nothing for the player: "target player sacrifices an enchantment" with no
    /// opponent controlling one, "target creature you control fights target creature you don't control" with no creature of
    /// its own able to kill one of theirs (Search's Dromoka's Command fought its 2/2 into a 6/6 beside the sacrifice of an
    /// enchantment the opponent didn't have).
    /// </summary>
    static EffectContext AboutIt(GameState state, PlayerId me, ObjectId? source, GameObject it) =>
        EffectContext.Snapshot(state, me, source) with { Subject = TargetRef.Of(it.Id), Last = [TargetRef.Of(it.Id)] };

    public static bool DeadMode(GameState state, PlayerId me, Effect mode, ObjectId? source)
    {
        var opponents = state.OpponentsOf(me).ToHashSet();
        switch (mode)
        {
            case Sacrifice { Player: PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent or PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.EachPlayer }, Objects: ObjectSelector { Filter: { } filter } }:
            {
                var plain = filter with { With = filter.With?.Where(x => x is not ChosenBy).ToList() };
                return !state.Battlefield.Any(x => opponents.Contains(x.Controller) && Filters.Matches(state, plain, x, x.Controller, source));
            }
            // "Destroy target creature" (Casualties of War's modes, choose one or more) with nothing of the opponent's it could
            // take: only its own (Search destroyed its own Karn and Edgewall Innkeeper).
            // ("With mana value less than or equal to the number of cards in its controller's graveyard", Drown in the Loch: "its"
            // is the creature judged, so the count is its controller's graveyard, not the bot's.)
            case Destroy { Objects: ObjectSelector { Quantifier: Quantifier.Target, Filter: { } doomed } }:
                return !state.Battlefield.Any(x => opponents.Contains(x.Controller) && Filters.Matches(state, doomed, x, me, source, ctx: AboutIt(state, me, source, x)));
            case Exile { Objects: ObjectSelector { Quantifier: Quantifier.Target, Filter: { Zone: null } banished } }:
                return !state.Battlefield.Any(x => opponents.Contains(x.Controller) && Filters.Matches(state, banished, x, me, source, ctx: AboutIt(state, me, source, x)));
            // "Remove up to three counters from target creature" (Heartless Act's second mode) with no creature holding a counter.
            case RemoveCounters { Objects: ObjectSelector { Quantifier: Quantifier.Target } }:
                return !state.Battlefield.Any(x => x.Counters?.Values.Any(n => n > 0) == true && Characteristics.Of(state, x).IsCreature);
            case Fight { Fighter: ObjectSelector { Quantifier: Quantifier.Target }, Opponent: ObjectSelector { Quantifier: Quantifier.Target } }:
            {
                var theirs = state.Battlefield.Where(x => opponents.Contains(x.Controller)).Select(x => Characteristics.Of(state, x)).Where(x => x.IsCreature).ToList();
                var mine = state.Battlefield.Where(x => x.Controller == me).Select(x => Characteristics.Of(state, x)).Where(x => x.IsCreature).ToList();
                return theirs.Count > 0 && !mine.Any(m => theirs.Any(t => m.Power >= t.Toughness));
            }
            default:
                return false;
        }
    }

    /// <summary>The mode that counters, for certain, an opponent's spell on the stack of at least that mana value (one that lets its controller pay only when they can't), or null.</summary>
    public static int? CounterMode(GameState state, ChooseOne modes, int leastWorth = 0)
    {
        if (modes.Modes is not { Count: > 0 } effects
            || state.Stack.LastOrDefault(x => x.Kind == StackKind.Spell && x.Controller != modes.Player) is not { Spell: { } spellId } item
            || state.Object(spellId) is not { Card: var spell } || spell.ManaCost.ManaValue < leastWorth)
            return null;
        var opponentMana = ManaPayment.Sources(state, item.Controller).Sum(x => x.Total) + state.Player(item.Controller).Pool.Total;
        for (var mode = 0; mode < effects.Count; mode++)
        {
            var (counter, tax) = effects[mode] switch
            {
                CounterSpell plain => (plain, 0),
                UnlessPaid { Effect: CounterSpell inner, Payment.Cost: PayMana { Symbols: var symbols } } => (inner, ManaCost.Parse(string.Concat(symbols)).ManaValue),
                _ => (null, 0),
            };
            if (counter is null || tax > 0 && opponentMana >= tax || DeadMode(state, modes.Player, effects[mode], modes.ModeSource))
                continue;
            return mode;
        }
        return null;
    }

    /// <summary>
    /// Whether "target creature can't attack or block this turn" can't change this turn's combat: on its own turn, no creature
    /// of its own can still attack (so no block to stop); on the opponent's, their attack is declared already, or no creature
    /// of theirs could attack.
    /// </summary>
    static bool CombatRestrictionMoot(GameState state, PlayerId me, CombatRestriction restriction)
    {
        if (restriction.Duration is not ThisTurn || restriction.Objects is not ObjectSelector { Quantifier: Quantifier.Target })
            return false;
        var cantAttack = restriction.Cant.Contains("Attack");
        var cantBlock = restriction.Cant.Contains("Block");
        bool CanAttack(PlayerId who) => state.Battlefield.Any(x => x.Controller == who && !x.Tapped && Characteristics.Of(state, x) is { IsCreature: true } traits
            && !traits.HasKeyword("Defender") && (!x.EnteredThisTurn || traits.HasKeyword("Haste")));
        var beforeAttacks = state.Step is Step.Untap or Step.Upkeep or Step.Draw or Step.Main1 or Step.BeginCombat;
        if (state.ActivePlayer == me)
            return !cantBlock || !(beforeAttacks && CanAttack(me) || state.Step == Step.DeclareAttackers && state.Battlefield.Any(x => x.Attacking && x.Controller == me));
        return !cantAttack || !beforeAttacks || !CanAttack(state.ActivePlayer);
    }

    static int ManaOf(ActivatedAbility ability) =>
        ability.Costs.OfType<PayMana>().Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).ManaValue);

    /// <summary>Whether the effect chooses a card name and reveals a card from its controller's own hand for it (Cursed Scroll).</summary>
    public static bool RevealsOwnHandForName(Effect effect) =>
        effect is Sequence { Steps: var steps } && steps.Any(s => s is ChooseEffect { Kinds: { } kinds } && kinds.Any(k => k?.EndsWith("CardName") == true))
        && steps.Any(s => s is Reveal { What: ObjectSelector { Filter.Zone: { Zone: "Hand", Owner: PlayerSelector { Kind: PlayerKind.You } } } });

    /// <summary>"Counter target spell if it would destroy a land you control" (Equinox) with no spell of an opponent's that would: the land tapped for nothing.</summary>
    public static bool NoLandToSave(GameState state, PlayerId me, Effect effect) =>
        effect is Conditional { If: ObjectIs { Aspects: [{ Value: nameof(Distinction.WouldDestroyLandYouControl) }] }, Then: CounterSpell }
        && !state.Stack.Any(x => x.Controller != me && x.Spell is { } id && state.Object(id) is { } spell && !Game.PlainlyUncounterable(state, spell) && Filters.WouldDestroyLandOf(state, spell, me));

    public static bool Pointless(GameState state, PlayerId me, ActivateAbility action)
    {
        if (state.Object(action.Source) is not { } source)
            return false;
        var abilities = Characteristics.AbilitiesOf(state, source);
        if (action.Index < 0 || action.Index >= abilities.Count)
            return false;
        var ability = abilities[action.Index] switch { ActivatedAbility a => a, ZoneAbility z => z.Ability, _ => null };
        if (ability?.Effect is not { } effect)
            return false;
        // "{T}, pay 2 life: add {c}. If that mana is spent on an instant or sorcery spell, …" (Boseiju, Who Shelters All) activated
        // on its own: the mana empties unspent and the life is gone (Search paid 4 life over two turns); the payer taps it when
        // a spell needs it.
        if ((effect is AddMana || effect is Sequence { Steps: var manaSteps } && manaSteps.All(s => s is AddMana or ManaSpentRider) && manaSteps.Any(s => s is AddMana))
            && ability.Costs.Any(c => c is ActionCost { Action: PayCost { Cost: PayLife } }))
            return true;
        if (NoLandToSave(state, me, effect))
            return true;
        // "Choose a card name, then reveal a card at random from your hand. If that card has the chosen name, …" (Cursed Scroll)
        // with an empty hand: nothing to reveal, nothing done (Search activated two Scrolls with Ancient Tomb at 7 life).
        if (RevealsOwnHandForName(effect) && state.Player(me).Hand.Count == 0)
            return true;
        // (What is sacrificed, discarded or exiled for it may be what it counts: Broodspinner itself is a card type in the graveyard.)
        if ((!ability.Costs.Any(c => c is ActionCost) || !NodeWalker.Nodes(effect).OfType<ObjectFilter>().Any(x => x.Zone is not null)) && DoesNothing(state, me, source.Id, effect))
            return true;
        // Life it hasn't got: a cost of 4 life at 4 or less loses the game (Adanto Vanguard's indestructibility bought at 12,
        // 8 and 4 life).
        if (ability.Costs.SelectMany(NodeWalker.Nodes).OfType<PayLife>().Sum(c => c.Amount is Fixed { Value: var paid } ? paid : 0) is > 0 and var life
            && life >= state.Player(me).Life)
            return true;
        // A permanent sacrificed to shrink a creature that survives it (Bloodtithe Harvester's -2/-2 on a 3/3 with one Blood token):
        // only for a kill of the opponent's. At X = 0 with no Blood, sacrificing it does nothing at all.
        if (SpendsItself(ability) && Shrink(state, me, source.Id, effect) is ({ } shrunk, var by)
            && (by == 0 || !state.Battlefield.Any(x => x.Controller != me && Characteristics.Of(state, x) is { IsCreature: true } traits
                && traits.Toughness - x.Damage <= by && Filters.Matches(state, shrunk.Filter, x, me, source.Id))))
            return true;
        // "{X}: you may choose a creature card in your hand … cast that card face down" (Illusionary Mask) with no creature card
        // in hand: nothing to cast (the r1030 simulate saw it resolve 82 times for nothing).
        if (effect is CastFaceDownWithinManaSpent && !state.Player(me).Hand.Select(state.Object).Any(x => x is { Card.IsCreature: true }))
            return true;
        // "Choose a card exiled with this artifact. You may play that card this turn" (Muse Vessel) with none exiled with it that
        // it may not play already (38 times for nothing).
        if (effect is Sequence { Steps: [ChooseEffect { From: [ObjectSelector { Filter.With: { } exiledWith }] }, ..] }
            && exiledWith.Any(w => w is Related { Relation: Relation.ExiledWith, To: Self })
            && !state.ExileLinkList.Any(x => x.Source == source.Id && state.Object(x.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == x.CardZoneChanges
                && !state.PermissionList.Any(p => p.Card == card.Id && p.Player == me && p.ZoneChangeCount == card.ZoneChangeCount)))
            return true;
        // "Tap target artifact, creature, or land" (Icy Manipulator) in its own second main phase or end step: whatever it taps
        // untaps before it could matter (Search tapped the opponent's Watery Grave in its main 2).
        if (effect is Tap { Objects: ObjectSelector { Quantifier: Quantifier.Target } } && state.ActivePlayer == me && state.Step is Step.Main2 or Step.End)
            return true;
        // "Sacrifice a food: return this card from your graveyard to the battlefield" (Cauldron Familiar) with that already on
        // the stack: the second finds the card gone (Search sacrificed two Foods for one return).
        if (source.Zone != Zone.Battlefield && effect is ChangeZone { Objects: var moved }
            && (moved is Self || moved is ObjectSelector { Filter.With: { } self } && self.Any(x => x is Related { Relation: Relation.Is, To: Self }))
            && state.Stack.Any(x => x.Source == source.Id && x.Kind == StackKind.Activated))
            return true;
        // "You may put a creature card with mana value equal to the number of charge counters on this artifact from your hand
        // onto the battlefield" (Aether Vial) with no such card in hand: tapped for nothing.
        if ((effect is Optional { Effect: var maybe } ? maybe : effect) is ChangeZone { Objects: ObjectSelector { Filter: { Zone.Zone: "Hand" } fromHand } }
            && !state.Player(me).Hand.Select(state.Object).Any(x => x is not null && Filters.Matches(state, fromHand, x, me, source.Id)))
            return true;
        // "{x}: choose a creature card exiled with valki with mana value x. valki becomes a copy of that card" with nothing
        // exiled with it: mana paid for no choice at all.
        if (effect is Sequence { Steps: [ChooseEffect { From: [ObjectSelector { Filter.With: { } with }] }, ..] }
            && with.Any(x => x is Related { Relation: Relation.ExiledWith, To: Self })
            && !state.ExileLinkList.Any(x => x.Source == source.Id && state.Object(x.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == x.CardZoneChanges))
            return true;
        // A shield with nothing threatening its creatures (Mother of Runes giving protection in the opponent's upkeep): the
        // creature tapped, and nothing stopped.
        if (effect is Pump { Power: null, Toughness: null, Remove: false, Keywords: { Count: > 0 } keywords } shield && keywords.All(k => ShieldKeywords.Contains(k.Keyword)))
        {
            if (!UnderThreat(state, me))
                return true;
            // On itself ("pay 4 life: this creature gains indestructible until end of turn"): only for its own danger, an attacker
            // unblocked or a creature no one aims at needs none, nor one that has it already.
            if (shield.Objects is Self && (keywords.All(k => k.Keyword != "Protection" && Characteristics.Of(state, source).HasKeyword(k.Keyword)) || !Threatened(state, me, source) || Thefts.HelpsTheThief(state, me, source, [shield])))
                return true;
        }
        // Haste with no attack it could make (Spontaneous Artist's "pay {e}: target creature gains haste" in its controller's
        // second main phase, and on the opponent's turn): only on its own turn before attacks, with a creature of its own that
        // came under its control this turn and can't attack yet.
        if (effect is Pump { Power: null, Toughness: null, Remove: false, Keywords: [{ Keyword: "Haste" }] }
            && (state.ActivePlayer != me || state.Step >= Step.DeclareAttackers
                || !state.Battlefield.Any(x => x.Controller == me && x.EnteredThisTurn && !x.Tapped && Characteristics.Of(state, x) is { IsCreature: true } fresh && !fresh.HasKeyword("Haste"))))
            return true;
        // A combat keyword bought for itself with no fight under way (Battlefly Swarm's "{b}: gains deathtouch until end of turn",
        // activated twice in its controller's main phase), or one it already has: it matters only as combat damage is dealt, and
        // the time to buy it is once blocks are known.
        if (effect is Pump { Objects: Self, Power: null, Toughness: null, Remove: false, Keywords: { Count: > 0 } fighting }
            && fighting.All(k => CombatKeywords.Contains(k.Keyword))
            && (fighting.All(k => Characteristics.Of(state, source).HasKeyword(k.Keyword))
                || state.Step is not (Step.DeclareAttackers or Step.DeclareBlockers) || !source.Attacking && source.Blocking is null))
            return true;
        // A keyword for the turn at a target creature when each of its own it could give it to has it already (Heliod,
        // Sun-Crowned's "another target creature gains lifelink until end of turn", activated three times at Elite Spellbinder).
        if (effect is Pump { Objects: ObjectSelector { Quantifier: Quantifier.Target } aimed, Power: null, Toughness: null, Remove: false, Keywords: { Count: > 0 } given }
            && given.All(k => k.Amount is null)
            && state.Battlefield.Where(x => x.Controller == me && !x.PhasedOut && (!aimed.Other || x.Id != source.Id) && Characteristics.Of(state, x).IsCreature)
                .All(x => given.All(k => Characteristics.Of(state, x).HasKeyword(k.Keyword))))
            return true;
        // A pump for the turn with no creature it could reach in a fight (Mishra's Factory, animated and left home, tapped to
        // give an Assembly-Worker +1/+1 while only another creature attacks): the boost does nothing, and the creature is tapped.
        // (Not where a creature is given up for it that the opponent is taking, or that is to go back to them.)
        if (effect is Pump { Remove: false, Keywords: null or { Count: 0 }, Duration: not null } boost && (Sign(boost.Power) > 0 || Sign(boost.Toughness) > 0)
            && !Thefts.Takes(state, me, action, Thefts.Going(state, me)) && PumpReachesNoFight(state, me, source, boost))
            return true;
        // A card discarded to pump a creature that isn't in a fight (Wild Mongrel discarding Counterspell while only a flier it
        // can't block attacks), or to give it a keyword it has, or evasion with no untapped blocker to evade (Putrid Imp).
        if (DiscardsForNothing(state, me, source, ability))
            return true;
        // "{2}{b}: Sacrifice this enchantment" (Hopeless Nightmare) with an activation of it on the stack already: it can be
        // sacrificed only once, so a second does nothing (Search paid for it again, with a Treasure); and "{3}{r}: destroy this
        // enchantment" likewise (Search paid for Experimental Frenzy's twice, and the other Frenzy stayed), and ninjutsu
        // from a card already being put in (Search returned a second unblocked creature for Moon-Circuit Hacker's).
        if (effect is Sacrifice { Objects: Self } or Destroy { Objects: Self } or NinjutsuEnter && state.Stack.Any(x => x.Source == source.Id && x.Kind == StackKind.Activated && x.Effects.Contains(effect)))
            return true;
        // "{x}, sacrifice this enchantment: destroy each artifact, creature, and enchantment with mana value x or less"
        // (Pernicious Deed) for little: at the most x it can pay, what it would destroy of the opponent's against its own
        // (Search sacrificed it at x = 0 for one token).
        if (SpendsItself(ability) && effect is Destroy { Objects: ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All, Filter: { } swept } }
            && swept.With?.Any(w => w is CharacteristicBound { Value: Variable { Name: "X" } }) == true)
        {
            var most = ManaPayment.MaxX(state, me, ManaCost.Parse("{X}"));
            var reach = EffectContext.Snapshot(state, me, source.Id) with { X = most };
            double Value(GameObject x) => x.IsToken ? 0.5 : 1 + 0.2 * x.ManaValue;
            var hit = state.Battlefield.Where(x => x.Id != source.Id && Filters.Matches(state, swept, x, me, source.Id, ctx: reach)).ToList();
            if (hit.Where(x => x.Controller != me).Sum(Value) - hit.Where(x => x.Controller == me).Sum(Value) < 1.5)
                return true;
        }
        // "Target creature can't attack or block this turn" when neither can matter (Search sacrificed Alchemist's Vial on its
        // own turn at a tapped Griselbrand, with no creature of its own able to attack).
        if (effect is CombatRestriction restriction && CombatRestrictionMoot(state, me, restriction))
            return true;
        // An equip ability while a cheaper one of the same equipment can be paid (Cathar's Shield's equip {3} beside Puresteel
        // Paladin's metalcraft equip {0}).
        if (effect is Attach { Attachment: Self } && ManaOf(ability) is var paying
            && abilities.OfType<ActivatedAbility>().Any(other => !ReferenceEquals(other, ability) && other.Effect is Attach { Attachment: Self } && ManaOf(other) < paying))
            return true;
        // A fetch land with nothing left to find (Scalding Tarn with no Island or Mountain card in the library): a land and a
        // life for nothing. (Its own library's contents, not their order, are what a player knows of it.)
        if (SpendsItself(ability) && effect is SearchLibrary { Searcher: PlayerSelector { Kind: PlayerKind.You }, Wanted: { Count: > 0 } fetched }
            && fetched.All(w => w is ObjectSelector { Filter: not null })
            && !state.Player(me).Library.Select(state.Object).Any(card => card is not null && fetched.Cast<ObjectSelector>().Any(w => Filters.Matches(state, w.Filter, card, me, source.Id))))
            return true;
        // A fetch land cracked for life it can't spare with mana enough already (Wooded Foothills at 4 life, six Mountains,
        // against Cursed Scroll): at 6 life or less, only while a card in hand wants more lands.
        if (ability.Costs.SelectMany(NodeWalker.Nodes).Any(c => c is PayLife) && NodeWalker.Nodes(effect).OfType<SearchLibrary>().Any() && state.Player(me).Life <= 6)
        {
            var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand && x.Id != source.Id);
            var wanted = state.Player(me).Hand.Select(state.Object).Where(x => x is { Card.IsLand: false }).Select(x => x.Card.ManaCost.ManaValue).DefaultIfEmpty(0).Max();
            if (lands >= Math.Max(wanted, MostManaWanted(state, me)))
                return true;
        }
        // "Untap target creature" with nothing of its own tapped to untap (Wirewood Symbiote returning an elf for nothing).
        if (effect is Untap { Objects: ObjectSelector { Quantifier: Quantifier.Target, Filter: var untapping } }
            && !state.Battlefield.Any(x => x.Controller == me && x.Tapped && (untapping is null || Filters.Matches(state, untapping, x, me, source.Id))))
            return true;
        // A filter, mana for mana (Skycloud Expanse's "{1}, {t}: add {w}{u}"): payment uses it when a spell needs its colors;
        // on its own, the mana empties unspent.
        if (effect is AddMana && ability.Costs.Any(c => c is PayMana))
            return true;
        // A redirection or prevention shield with nothing coming (Nomads en-Kor in response to an artifact spell), or with one of
        // its own already waiting on the stack or set up: another does nothing, and a free one would be activated forever.
        if (effect is RedirectDamage or PreventDamage
            && (!UnderThreat(state, me) || state.Stack.Any(x => x.Controller == me && x.Source == source.Id && x.AbilityIndex == action.Index)
                || state.ShieldList.Any(x => x.Controller == me && x.Source == source.Id)))
            return true;
        // A creature land animated on its own turn when it can't attack: summoning sick (Mishra's Factory played this turn),
        // or with attackers already declared (priority in the declare-attackers step comes after the declaration: Mutavault).
        if (state.ActivePlayer == me && NodeWalker.Nodes(effect).OfType<Animate>().Any(x => x.Objects is Self) && !Characteristics.Of(state, source).IsCreature
            && (source.EnteredThisTurn && !NodeWalker.Nodes(effect).OfType<Pump>().Any(p => p.Keywords?.Any(k => k.Keyword == "Haste") == true) || state.Step >= Step.DeclareAttackers
                // Nor before combat (Treetop Village animated in its first main phase, then held back): the beginning of
                // combat is the time, with what the opponent left untapped known.
                || state.Step < Step.BeginCombat))
            return true;
        // Removal aimed again where its own is already aimed (Parallax Wave activated seven times at one Treetop Village): with
        // every creature it could take already a target of the player's spells and abilities, another does nothing.
        if (NodeWalker.Nodes(effect).OfType<Effect>().FirstOrDefault(x => x is Exile or Destroy or ChangeZone) is { } removal
            && removal.GetType().GetProperty("Objects")?.GetValue(removal) is ObjectSelector { Quantifier: Quantifier.Target, Filter: { } removing }
            && state.Battlefield.Where(x => x.Controller != me && Filters.Matches(state, removing, x, me, source.Id)).ToList() is { Count: > 0 } prey
            && prey.All(x => state.Stack.Any(item => item.Controller == me && item.Targets.Any(t => t.Object == x.Id))))
            return true;
        // "Have Arni's base power become 1 plus the greatest power among other creatures you control" when that's no more than
        // it has (Search boasted Arni from 3 power down to 2): paid for nothing, or worse.
        if (NodeWalker.Nodes(effect).OfType<SetStats>().FirstOrDefault(x => x.Objects is Self or null) is { } setting && source.Zone == Zone.Battlefield
            && Quantities.Evaluate(setting.Amount, EffectContext.Snapshot(state, me, source.Id)) is { } becomes
            && Characteristics.Of(state, source) is var now
            && (setting.Which is "Toughness" ? now.Toughness : now.Power) >= becomes)
            return true;
        // A tapper with nothing of the opponent's untapped to tap (Whipcorder at a creature already tapped).
        if (effect is Tap { Objects: ObjectSelector { Quantifier: Quantifier.Target, Filter: { } tapping } }
            && !state.Battlefield.Any(x => x.Controller != me && !x.Tapped && Filters.Matches(state, tapping, x, me, source.Id)))
            return true;
        // A creature land animated with mana only it can make (Treetop Village tapped for the {g} of its own {1}{g}): the
        // creature is tapped, can't attack or block, and the mana is gone.
        // Already tapped (Treetop Village animated at the opponent's end step after it was tapped for mana): the same.
        if (source.Card.IsLand && source.Tapped && NodeWalker.Nodes(effect).OfType<Animate>().Any(x => x.Objects is Self) && !ability.Costs.OfType<TapSelf>().Any()
            && !NodeWalker.Nodes(effect).OfType<Untap>().Any())
            return true;
        if (source.Card.IsLand && !source.Tapped && NodeWalker.Nodes(effect).OfType<Animate>().Any(x => x.Objects is Self)
            && ability.Costs.OfType<PayMana>().FirstOrDefault() is { } pay && ManaCost.Parse(string.Concat(pay.Symbols)) is var price
            && (price.X > 0
                // "{x}{g}: … becomes an x/x Hydra creature … x can't be 0" (Lair of the Hydra): at least 1 without itself.
                ? ManaPayment.MaxX(state.WithObject(source with { Tapped = true }), me, price, new ManaPayment.Purpose(Activating: source, Ability: effect)) < 1
                : !ManaPayment.CanPay(state.WithObject(source with { Tapped = true }), me, price, purpose: new ManaPayment.Purpose(Activating: source, Ability: effect))))
            return true;
        // A pain land's colored mana on its own: the mana empties unspent and the damage stays (Yavimaya Coast tapped at
        // its beginning of combat with nothing to cast). Payment taps it when there's something to pay for.
        if (abilities[action.Index] is ActivatedAbility { Costs: [TapSelf] } && effect is Sequence { Steps: [AddMana, _, ..] steps } && steps.Skip(1).All(x => x is DealDamage or LoseLife))
            return true;
        // Sacrificing a permanent or paying life for mana on its own (Eldrazi Spawn, Treasure, Lotus Petal; Mana Confluence, Horizon
        // Canopy) when auto-payment already spends it for any spell that needs the mana: activating it standalone just throws
        // away the permanent or the life.
        if (effect is AddMana && ability.Costs.Any(c => c is ActionCost { Action: Sacrifice { Objects: null or Self } } || c is PayLife or ActionCost { Action: PayCost { Cost: PayLife } })
            && ManaPayment.Sources(state, me, spending: true).Any(s => s.Id == source.Id && (s.AbilityIndex == action.Index || s.AbilityIndex < 0)))
            return true;
        var first = effect is Sequence { Steps: [var step, ..] } ? step : effect;
        // Damage that comes to nothing now: Hobgoblin Bandit Lord's "damage equal to the number of goblins that entered the
        // battlefield under your control this turn" with none, tapped and paid for each turn.
        if (effect is DealDamage { Portions: { Count: > 0 } zeroed }
            && zeroed.All(p => p.Amount is not null && Quantities.Evaluate(p.Amount, EffectContext.Snapshot(state, me, source.Id)) == 0))
            return true;
        if (first is Animate { Objects: Self, Types: { } types } && types.Contains("Creature"))
        {
            if (source.Zone == Zone.Battlefield && Characteristics.Of(state, source).Types.Contains("Creature"))
                return true;
            if (state.Stack.Any(x => x.Controller == me && x.Source == source.Id && x.AbilityIndex == action.Index))
                return true;
        }
        List<ObjectSelector> each = first switch
        {
            Destroy { Objects: ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All } d } => [d],
            Exile { Objects: ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All } e } => [e],
            // "Sacrifice this creature: it deals 2 damage to each creature" (Bloodfire Dwarf, Martyr of Ashes): only where every
            // portion is at permanents, not players, whom it may still be worth hitting.
            DealDamage { Portions: { Count: > 0 } portions } when portions.All(p => p.To is ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All })
                => portions.Select(p => (ObjectSelector)p.To).ToList(),
            _ => null,
        };
        if (each is not null && ability.Costs.Any(c => c is ActionCost { Action: Sacrifice { Objects: Self } }))
        {
            var hit = each.SelectMany(x => Resolver.Objects(x, EffectContext.Snapshot(state, me, source.Id)));
            if (!hit.Any(id => id != source.Id && state.Object(id) is { } obj && obj.Controller != me))
                return true;
        }
        // Redirecting a target to this permanent (Spellskite) does nothing unless some spell or ability on the stack
        // has a target that isn't already this permanent and can legally be changed to it (not Scheming Symmetry,
        // which targets players, nor untargeted triggers like Mesmeric Orb).
        if (effect is ChangeTargets { To: Self } && !state.Stack.Any(item => CanRedirectTo(state, item, source)))
            return true;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="item"/> has a target that isn't already <paramref name="self"/> and can legally be changed
    /// to <paramref name="self"/> (Spellskite's "{u/p}: change a target of target spell or ability to this creature").
    /// </summary>
    public static bool CanRedirectTo(GameState state, StackItem item, GameObject self)
    {
        if (item.Targets.Count == 0 || item.Targets[0].Equals(TargetRef.Of(self.Id)))
            return false;
        var traits = Characteristics.Of(state, self);
        if (traits.HasKeyword("Shroud") || item.Controller != self.Controller && traits.HasKeyword("Hexproof"))
            return false;
        static bool Matches(GameState state, Selector selector, GameObject self, StackItem item) => selector switch
        {
            ObjectSelector { Filter: var filter } => filter is null || Filters.Matches(state, filter, self, item.Controller, item.Source),
            Union union => union.Members.Any(m => Matches(state, m, self, item)),
            _ => false,
        };
        var slots = TargetSlots.Of(item.Effects).ToList();
        if (slots.Count > 0)
            return Matches(state, slots[0].Selector, self, item);
        if (item.Spell is { } spellId && state.Object(spellId) is { Card.IsAura: true } aura)
        {
            var enchant = aura.Card.Abilities.OfType<EnchantAbility>().FirstOrDefault()?.Target;
            return enchant is not null && Matches(state, enchant, self, item);
        }
        return false;
    }

    /// <summary>
    /// A spell or ability that would have the player draw at least as many cards as are left in its library (Frantic
    /// Search and a flashed-back Deep Analysis with three cards left): it would lose the game to its own draws, now or at
    /// its next draw step.
    /// </summary>
    /// <summary>
    /// Whether an opponent's punisher ("any opponent may sacrifice a creature. If a player does, tap this creature and put a
    /// +1/+1 counter on it": Desecration Demon) would only feed it: it's already tapped, so the sacrifice taps nothing and
    /// only grows it. The bot sacrificed its Knight to a tapped Demon on its own turn rather than attack Vraska with it.
    /// </summary>
    public static bool FeedsTappedPunisher(GameState state, PlayerId me, ObjectId source, string prompt) =>
        state.Object(source) is { Zone: Zone.Battlefield, Tapped: true } punisher && punisher.Controller != me
        && prompt.Contains("sacrifice", StringComparison.OrdinalIgnoreCase) && prompt.Contains("tap this", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a "you may … when you do, destroy target room" of the source would only hit the player's own permanents
    /// (Anthropede with the bot's Defaced Gallery the only room): paying for it then is a loss, so the bot declines.
    /// </summary>
    public static bool ReflexOnlyAtOwn(GameState state, PlayerId me, ObjectId source)
    {
        if ((state.Object(source) ?? state.LastKnownOf(source)) is not { } obj)
            return false;
        foreach (var sequence in obj.Card.Abilities.SelectMany(NodeWalker.Nodes).OfType<Sequence>())
            for (var i = 0; i + 1 < sequence.Steps.Count; i++)
                // (Or damage, or a tap: General Traag's "sacrifice another artifact. When you do, … 4 damage to target creature",
                // Savai Thundermane, Thousand Moons Crackshot, Hypothesizzle.)
                if (sequence.Steps[i] is Optional && sequence.Steps[i + 1] is WhenDone done
                    && NodeWalker.Nodes(done.Effect).Select(n => n switch
                    {
                        Destroy { Objects: ObjectSelector d } => d,
                        Exile { Objects: ObjectSelector e } => e,
                        DealDamage hurt => hurt.Portions.Select(p => p.To).OfType<ObjectSelector>().FirstOrDefault(),
                        Tap { Objects: ObjectSelector t } => t,
                        _ => null,
                    }).FirstOrDefault(x => x is { Quantifier: Quantifier.Target }) is { Filter: { } wanted })
                {
                    var hits = state.Battlefield.Where(x => Filters.Matches(state, wanted with { Zone = null }, x, me, source)).ToList();
                    return hits.All(x => x.Controller == me);
                }
        // Optional additional cost (Crimestopper Sprite's collect evidence 6) whose enters trigger harms a target creature,
        // when the opponent has no creature for it to hit: paying the extra cost only stuns or harms the bot's own creature.
        if (obj.Card.Abilities.OfType<AdditionalCost>().Any(a => NodeWalker.Nodes(a.Cost).OfType<Optional>().Any()))
            foreach (var etb in obj.Card.Abilities.OfType<TriggeredAbility>()
                .Where(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("EntersTheBattlefield")))
                if (NodeWalker.Nodes(etb.Effect).Select(n => n switch
                {
                    Destroy { Objects: ObjectSelector d } => d,
                    Exile { Objects: ObjectSelector e } => e,
                    DealDamage hurt => hurt.Portions.Select(p => p.To).OfType<ObjectSelector>().FirstOrDefault(),
                    Tap { Objects: ObjectSelector t } => t,
                    _ => null,
                }).FirstOrDefault(x => x is { Quantifier: Quantifier.Target }) is { Filter: { } wanted })
                {
                    var hits = state.Battlefield.Where(x => Filters.Matches(state, wanted with { Zone = null }, x, me, source)).ToList();
                    return hits.All(x => x.Controller == me);
                }
        return false;
    }

    /// <summary>
    /// Whether a spell or ability that only adds mana (Cabal Ritual) has nothing to spend its mana on: no other card in hand
    /// castable now with the mana it leaves, and no ability on the board that costs mana.
    /// </summary>
    public static bool ManaFilter(CardDefinition card) =>
        card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<Effect>().Where(x => x is not (Sequence or Conditional or Instead or ForEachOf or LetVariable)).ToList() is { Count: > 0 } effects
        && effects.Any(x => x is AddMana) && effects.All(x => x is AddMana or Draw);

    public static bool RitualForNothing(GameState state, PlayerId me, LegalAction action)
    {
        IReadOnlyList<Effect> effects;
        int cost;
        ObjectId? spending = null;
        if (action is CastSpell cast && state.Object(cast.Card) is { Card: var card } && (card.IsInstant || card.IsSorcery))
        {
            effects = card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<Effect>().Where(x => x is not (Sequence or Conditional or Instead or ForEachOf or LetVariable)).ToList();
            cost = card.ManaCost.ManaValue;
            spending = cast.Card;
        }
        // "{1}, {t}: add {w}{u}" (Skycloud Expanse) activated with nothing to spend it on: the mana empties, the land and the
        // mana paid for it tapped for nothing.
        else if (action is ActivateAbility activate && state.Object(activate.Source) is { } source
            // (One activated from the hand, "exile this card from your hand: add {r}", Simian Spirit Guide, as well.)
            && (Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(activate.Index) is ZoneAbility { Ability: var fromZone } ? fromZone : Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(activate.Index)) is ActivatedAbility { Costs: var costs } ability
            // (Or a counter, a sacrifice: Gemstone Mine's mining counter for mana that empties.)
            && (costs.OfType<PayMana>().Any() || costs.OfType<ActionCost>().Any()))
        {
            effects = NodeWalker.Nodes(ability.Effect).OfType<Effect>().Where(x => x is not (Sequence or Conditional or Instead or ForEachOf or LetVariable)).ToList();
            cost = costs.OfType<PayMana>().Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).ManaValue);
        }
        else
            return false;
        // (Gemstone Mine's "if there are no mining counters on this land, sacrifice it" goes with its mana.)
        if (effects.Count == 0 || !effects.All(x => x is AddMana or Sacrifice { Objects: Self }) || !effects.Any(x => x is AddMana))
            return false;
        var made = effects.OfType<AddMana>().SelectMany(x => x.Options).OfType<ManaAmount>().Select(x => x.Symbols.Count).DefaultIfEmpty(1).Max();
        // "Add {r} for each Goblin on the battlefield" (Brightstone Ritual): as many as there are.
        var maker = spending ?? (action as ActivateAbility)?.Source;
        var each = (action is CastSpell { Card: var spell } ? state.Object(spell)?.Card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes) : [])
            .OfType<ForEachOf>().FirstOrDefault(x => x.Effect is AddMana);
        if (each is not null && maker is { } by && Quantities.Evaluate(each.Count, EffectContext.Snapshot(state, me, by)) is { } count)
            made *= Math.Max(0, count);
        var have = ManaPayment.Sources(state, me).Sum(x => x.Total) + state.Player(me).Pool.Total;
        var after = have - cost + made;
        var sorcerySpeed = state.IsMainPhase && state.StackIsEmpty && state.ActivePlayer == me;
        bool Needs(int value) => value <= after && value > have - cost;
        // The ritual's mana in the pool, its own cost paid with the other's: Dark Ritual's {B}{B}{B} doesn't pay Disenchant's {W}
        // with the white sources tapped (Search cast it after a face-down Exalted Angel, Disenchant the only card left).
        var colors = effects.OfType<AddMana>().SelectMany(x => x.Options).OfType<ManaAmount>().FirstOrDefault()?.Symbols.Select(s => Colors.OfSymbol(s.Trim('{', '}'))).ToList();
        var paidFor = spending is { } ritualCard && state.Object(ritualCard) is { } ritualObj ? ritualObj.Card.ManaCost : null;
        bool Payable(CardDefinition other)
        {
            if (colors is null || paidFor is null || each is not null)
                return true;
            var pool = state.Player(me).Pool;
            foreach (var c in colors)
                pool = c is { } color ? pool.Add(color) : pool.AddColorless();
            var flush = state.WithPlayer(state.Player(me) with { Pool = pool });
            return ManaPayment.CanPay(flush, me, other.ManaCost.Plus(paidFor));
        }
        var castable = state.Player(me).Hand.Where(x => x != spending).Select(state.Object)
            // (Not one that only turns mana into other mana and a card, Manamorphose: the ritual's mana still goes unused.)
            // (Nor one with nothing worth its target: Disenchant with no artifact or enchantment of theirs.)
            .Any(x => x is { Card: var other } && !other.IsLand && !ManaFilter(other) && Needs(other.ManaCost.ManaValue) && Payable(other)
                && !Wasted(state, me, x.Id, other.Abilities.OfType<SpellAbility>().Select(a => (IrNode)a.Effect))
                && (sorcerySpeed || other.IsInstant || other.Keywords.Contains("Flash"))
                // (Not one it would hold anyway: an Infernal Tutor with nothing to find, Search cast Dark Ritual for.)
                && !FindsNothing(state, me, new CastSpell(x.Id)));
        // An ability that costs mana and does more than make mana, that the mana would let it be activated now (Cephalid
        // Coliseum's draw-and-discard only with threshold).
        var abilities = state.Battlefield.Where(x => x.Controller == me).Any(x =>
        {
            var all = Characteristics.AbilitiesOf(state, x);
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] is not ActivatedAbility { Costs: var paid } other || !paid.OfType<PayMana>().Any() || NodeWalker.Nodes(other.Effect).Any(n => n is AddMana))
                    continue;
                if (paid.Any(c => c is TapSelf) && x.Tapped)
                    continue;
                if (i + 1 < all.Count && all[i + 1] is ActivationLimits { Timings: var timings }
                    && (timings.Any(t => t.Kind == "If" && t.If is { } when && Conditions.Evaluate(when, EffectContext.Snapshot(state, me, x.Id)) != true)
                        || timings.Any(t => t.Kind == nameof(TimingKind.SorcerySpeed)) && !sorcerySpeed))
                    continue;
                if (Needs(paid.OfType<PayMana>().Sum(c => ManaCost.Parse(string.Concat(c.Symbols)).ManaValue)))
                    return true;
            }
            return false;
        });
        return !castable && !abilities;
    }

    /// <summary>
    /// Whether the action sacrifices a creature (other than the source) for nothing but life ("you gain life equal to the
    /// sacrificed creature's toughness", "target player loses life …") while nothing threatens the creature and the life
    /// can't win the game (Shaman en-Kor fed to Starlit Sanctum at 17 life).
    /// </summary>
    /// <summary>
    /// A spell cast for an alternative cost that sacrifices lands (Fireblast's two Mountains): the mana base given up for
    /// one spell. Worth it when it wins (SearchAgent.WinsNow looks first); otherwise not done.
    /// </summary>
    /// <summary>
    /// A spell whose first effect is about cards in a graveyard or a hand, with none there it could find: Shallow Grave with
    /// no creature card in the graveyard, Krosan Reclamation flashed back at empty graveyards, Lat-Nam's Legacy with no other
    /// card in hand. Cast, it does nothing.
    /// </summary>
    static bool RewardsOpponentForCasting(IEnumerable<Ability> abilities) =>
        abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is EffectEvent { Effect: PlayCard { Player: PlayerSelector { Kind: PlayerKind.AnyPlayer } } }
            && NodeWalker.Nodes(t.Effect).OfType<Draw>().Any(d => d.Player is PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent }));

    /// <summary>
    /// Whether a creature spell's "when this creature enters, return a creature you control to its owner's hand" would find
    /// nothing to return but itself: cast, it comes back to hand, its mana spent for its other enters abilities at most
    /// (Search cast Stonecloaker over and over to exile a card from a graveyard; Whitemane Lion, Shrieking Drake, Shivan Wurm).
    /// </summary>
    public static bool ReturnsOnlyItself(GameState state, PlayerId me, LegalAction action)
    {
        // So too a land's "when this land enters, return a land you control to its owner's hand" with no other land out: the
        // land drop is spent on nothing (Search played Boros Garrison as its first land, with Great Furnace in hand).
        if (action is PlayLand play && state.Object(play.Card) is { } played)
            return played.Card.Abilities.OfType<TriggeredAbility>().Any(ability => ability.Trigger is ObjectEvent { Subject: Self, Events: var entering } && entering.Contains("EntersTheBattlefield")
                && NodeWalker.Nodes(ability.Effect).OfType<ChangeZone>().Any(bounce => bounce is { To.Zone: "Hand", Objects: ObjectSelector { Quantifier: Quantifier.Any, Other: false, Filter: { } lands } }
                    && !state.Battlefield.Any(x => x.Controller == me && Filters.Matches(state, lands, x, me, played.Id))));
        if (action is not CastSpell cast || state.Object(cast.Card) is not { } spell || !spell.Card.IsCreature)
            return false;
        foreach (var ability in spell.Card.Abilities.OfType<TriggeredAbility>())
        {
            if (ability.Trigger is not ObjectEvent { Subject: Self, Events: var events } || !events.Contains("EntersTheBattlefield"))
                continue;
            foreach (var bounce in NodeWalker.Nodes(ability.Effect).OfType<ChangeZone>())
                // (Not a card from the graveyard: "return an enchantment card from your graveyard to your hand" found none on the
                // battlefield, and Ghostly Dancers was never cast.)
                if (bounce is { To.Zone: "Hand", Objects: ObjectSelector { Quantifier: Quantifier.Any, Other: false, Filter: { Zone: null or { Zone: "Battlefield" } } filter } }
                    && !state.Battlefield.Any(x => x.Controller == me && Filters.Matches(state, filter, x, me, spell.Id)))
                    return true;
        }
        return false;
    }

    /// <summary>The life its own permanents' "whenever you cast a spell, you lose n life" triggers take for a spell cast.</summary>
    static int CastLifeLoss(GameState state, PlayerId me) =>
        state.Battlefield.Where(x => x.Controller == me).SelectMany(x => Characteristics.AbilitiesOf(state, x).OfType<TriggeredAbility>())
            .Where(t => t is { Trigger: SpellCastEvent { Caster: PlayerSelector { Kind: PlayerKind.You } }, Effect: LoseLife { Player: PlayerSelector { Kind: PlayerKind.You }, Amount: Fixed } })
            .Sum(t => ((Fixed)((LoseLife)t.Effect).Amount).Value);

    public static bool FindsNothing(GameState state, PlayerId me, LegalAction action)
    {
        if (action is not CastSpell cast || state.Object(cast.Card) is not { Card: var card })
            return false;
        // Paying for it would kill the player: a pain mana base at 2 life (Search flashed back Faithless Looting with Mana
        // Confluence and Cephalid Coliseum and lost).
        if (!cast.Free && state.Object(cast.Card) is { } castObj)
        {
            var flashback = castObj.Zone == Core.Zone.Graveyard
                ? card.Abilities.OfType<KeywordLine>().SelectMany(k => k.Keywords).FirstOrDefault(k => k.Keyword == "Flashback")?.Cost as PayMana : null;
            var toPay = flashback is { Symbols: var symbols } ? ManaCost.Parse(string.Concat(symbols))
                : (Game.CastsBack(cast.Alternative) && card.Back is not null ? card.Back : card).ManaCost.WithX(0);
            if (ManaPayment.LeastPain(state, me, toPay) is > 0 and var pain && pain >= state.Player(me).Life)
                return true;
        }
        // A bite ("target creature you control deals damage equal to its power to target creature or planeswalker you don't
        // control", Hard-Hitting Question) where none of its creatures has the power to kill any of theirs: the damage wears
        // off (Search's 3-power Surge Engine into a 4/5 Tyrant of Kher Ridges).
        if (!card.IsPermanentCard && card.Abilities.OfType<SpellAbility>().ToList() is [{ Effect: DealDamage { Source: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } biter },
                Portions: [{ Amount: CharacteristicOf { Of: Reference { Binding: var of }, Characteristic: "Power" }, To: ObjectSelector { Quantifier: Quantifier.Target } }] } }]
            && of == biter)
        {
            var mine = state.Battlefield.Where(x => x.Controller == me).Select(x => Characteristics.Of(state, x)).Where(c => c.IsCreature && c.Power > 0).ToList();
            var theirs = state.Battlefield.Where(x => x.Controller != me).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
                .Where(x => x.Traits.IsCreature || x.Traits.Types.Contains("Planeswalker")).ToList();
            bool Kills(Characteristics biting, (GameObject Object, Characteristics Traits) victim) =>
                victim.Traits.IsCreature && (biting.HasKeyword("Deathtouch") || biting.Power >= victim.Traits.Toughness - victim.Object.Damage)
                // (Damage to a planeswalker stays: any of it is worth dealing.)
                || !victim.Traits.IsCreature;
            if (theirs.Count > 0 && !mine.Any(m => theirs.Any(t => Kills(m, t))))
                return true;
        }
        // "Whenever you cast a spell, you lose 1 life" (Treacherous Blessing) at 1 life: the trigger resolves before the spell,
        // and loses the game (Search cast Beseech the Mirror).
        if (CastLifeLoss(state, me) is > 0 and var lost && lost >= state.Player(me).Life)
            return true;
        // A pact ("at the beginning of your next upkeep, pay {2}{g}{g}. If you don't, you lose the game") whose cost its lands and
        // other mana permanents can't make next upkeep, all untapped by then: cast, it loses the game (Search cast Summoner's
        // Pact with one land and lost at 17 life).
        // (On an instant the line is a delayed trigger of the spell's.)
        if (card.Abilities.SelectMany(NodeWalker.Nodes).OfType<Sequence>().FirstOrDefault(s => s.Steps.OfType<Conditional>().Any(c => c is { If: OutcomeCondition { Result: "DidNot" }, Then: GameOutcome { Result: "Lose", Cant: false } }))
                is { Steps: var pactSteps }
            && pactSteps.SelectMany(NodeWalker.Nodes).OfType<PayMana>().FirstOrDefault() is { Symbols: { Count: > 0 } pactSymbols })
        {
            var due = ManaCost.Parse(string.Concat(pactSymbols));
            var lands = state.Battlefield.Where(x => x.Controller == me && x.Card.IsLand && HeuristicAgent.LandColors(x.Card).MakesMana).ToList();
            var others = state.Battlefield.Count(x => x.Controller == me && !x.Card.IsLand && Characteristics.AbilitiesOf(state, x).OfType<ActivatedAbility>().Any(a => NodeWalker.Nodes(a.Effect).OfType<AddMana>().Any()));
            var colored = due.Colored.All(c => lands.Count(l => HeuristicAgent.LandColors(l.Card).Colors.Contains(c.Key)) + others >= c.Value);
            if (lands.Count + others < due.ManaValue || !colored)
                return true;
        }
        // An instant or sorcery that only digs in its caster's library (Spoils of the Vault's "reveal cards from the top of your
        // library until you reveal a card with that name", a tutor), with the library empty: it finds nothing (the bot cast
        // Spoils of the Vault twice after Ad Nauseam had emptied its library).
        if ((card.IsInstant || card.IsSorcery) && state.Player(me).Library.Count == 0
            && card.Abilities.OfType<SpellAbility>().ToList() is [{ Effect: var dig }]
            && (dig is Sequence { Steps: var steps } ? steps : [dig]) is var parts
            && parts.Any(s => s is RevealUntil { Library.Owner: PlayerSelector { Kind: PlayerKind.You } } or SearchLibrary { Searcher: PlayerSelector { Kind: PlayerKind.You } })
            && parts.All(s => s is ChooseEffect or RevealUntil or SearchLibrary or ChangeZone or Exile or LoseLife or Shuffle))
            return true;
        // A noncreature permanent that is only an enters trigger destroying or exiling a target permanent (Seal Away's "exile
        // target tapped creature an opponent controls"), with nothing of an opponent's to hit: cast, it sits there having done
        // nothing (the bot cast Seal Away after the only tapped attackers were exiled).
        if (card is { IsCreature: false, IsLand: false, IsInstant: false, IsSorcery: false } && !Game.CastsBack(cast.Alternative)
            && card.Abilities.All(a => a is KeywordLine || a is TriggeredAbility { Trigger: ObjectEvent { Subject: Self, Events: var entering } } && entering.Contains("EntersTheBattlefield"))
            && card.Abilities.OfType<TriggeredAbility>().ToList() is [var enters]
            && (enters.Effect switch { Destroy { Objects: var d } => d, Exile { Objects: var e } => e, _ => null }) is ObjectSelector { Quantifier: Quantifier.Target, UpTo: false, Filter: { } doomed }
            && !state.Battlefield.Any(x => x.Controller != me && Filters.Matches(state, doomed with { Zone = null }, x, me, cast.Card)))
            return true;
        // "Reveal a card from your hand. Search your library for a card with the same name as that card" (Infernal Tutor) with
        // no card in hand that has another copy left in the library (and cards in hand, so no hellbent): it finds nothing.
        if (card.Abilities.SelectMany(NodeWalker.Nodes).OfType<SearchLibrary>().Any(s => s.Wanted.OfType<ObjectSelector>().Any(w => w.Filter?.With?.Any(p => p is SharesCharacteristic { Characteristic: "Name", Negated: false }) == true)))
        {
            var held = state.Player(me).Hand.Where(id => id != cast.Card).Select(state.Object).Where(x => x is not null).ToList();
            var left = state.Player(me).Library.Select(state.Object).Where(x => x is not null).Select(x => x.Card.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (held.Count > 0 && !held.Any(x => left.Contains(x.Card.Name)))
                return true;
        }
        // An X spell with X at 0 (Death Grasp for nothing).
        if (card.ManaCost.X > 0 && cast.MaxX <= 0 && cast.Alternative < 0 && !cast.Free)
            return true;
        // Its own permanent that gives the opponent cards when anyone casts a spell (Standstill): waiting is its point.
        if (state.Battlefield.Any(x => x.Controller == me && RewardsOpponentForCasting(Characteristics.AbilitiesOf(state, x))))
            return true;
        // A spell that only makes the opponent discard (Cabal Therapy, flashed back by sacrificing a creature) with the
        // opponent's hand empty.
        if ((card.IsInstant || card.IsSorcery) && card.Abilities.OfType<SpellAbility>().SelectMany(a => NodeWalker.Nodes(a.Effect)).ToList() is { } spellNodes
            // (Or "that player" for the target player, and with a life loss of its own: Thoughtseize, cast at an empty hand for
            // 2 life at 6.)
            && spellNodes.OfType<Discard>().Any(d => d.Player is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent or PlayerKind.EachOpponent }
                || d.Player is Reference { Binding: { } bound } && spellNodes.OfType<PlayerSelector>().Any(p => p is { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } && p.Binding == bound))
            && !spellNodes.Any(n => n is Draw or DealDamage or Destroy or Exile or CreateTokens || n is LoseLife { Player: not PlayerSelector { Kind: PlayerKind.You } })
            && state.OpponentsOf(me).All(p => state.Player(p).Hand.Count == 0))
            return true;
        // "Draw two cards, then discard two cards" with nothing else in hand (Faithless Looting): it can only throw away what
        // it drew.
        if (card.Abilities.OfType<SpellAbility>().FirstOrDefault()?.Effect is Sequence { Steps: [Draw { Player: PlayerSelector { Kind: PlayerKind.You }, Count: Fixed { Value: var drawn } }, Discard { Player: PlayerSelector { Kind: PlayerKind.You }, Count: Fixed { Value: var thrown }, AtRandom: false }] }
            && thrown >= drawn && !state.Player(me).Hand.Any(x => x != cast.Card))
            return true;
        // A creature that would sacrifice itself as it arrives (Phyrexian Dreadnought with no other 12 power to give up).
        if (card.IsCreature && ArrivesToDie(state, me, card))
            return true;
        if (!(card.IsInstant || card.IsSorcery))
            return false;
        var first = card.Abilities.OfType<SpellAbility>().FirstOrDefault()?.Effect;
        while (first is Sequence { Steps.Count: > 0 } or PlayerDoes)
            first = first is PlayerDoes does ? does.Effect : ((Sequence)first).Steps[0];
        var selector = first?.GetType().GetProperty("Objects")?.GetValue(first) as ObjectSelector ?? first?.GetType().GetProperty("Cards")?.GetValue(first) as ObjectSelector;
        // "Each player sacrifices a creature" with no creature anywhere (Innocent Blood on an empty board).
        // "Target player sacrifices a creature" (Diabolic Edict) is meant for the opponent: with no creature of theirs, it
        // finds nothing worth having.
        if (first is Sacrifice { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } edicted } && selector?.Filter is { } sacrificed)
        {
            var bare = sacrificed with { Controller = null, With = sacrificed.With?.Where(p => p is not ChosenBy).ToList() };
            return !state.Battlefield.Any(x => (edicted.Kind == PlayerKind.EachPlayer || x.Controller != me) && Filters.Matches(state, bare, x, me, cast.Card));
        }
        // "Return all artifacts target player owns to their hand" (Hurkyl's Recall) with no opponent owning one: Search cast it
        // at an opponent with no artifacts.
        if (first is ChangeZone or Destroy or Exile && selector is { Quantifier: Quantifier.All or Quantifier.Each, Filter: { Zone: null, Controller.Player: PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } } everyOf })
        {
            var anyones = everyOf with { Controller = null };
            return !state.Battlefield.Any(x => x.Owner != me && x.Controller != me && Filters.Matches(state, anyones, x, me, cast.Card));
        }
        if (selector?.Filter is not { Zone: { Zone: "Graveyard" or "Hand" } zone } filter)
            return false;
        var owners = zone.Owner is PlayerSelector { Kind: PlayerKind.You } ? [me] : state.Players.Select(x => x.Id).ToList();
        var loose = filter with { Zone = zone with { Owner = null }, Qualifiers = filter.Qualifiers?.Where(q => q.Vocabulary != "Position").ToList() };
        var top = filter.Qualifiers?.Any(q => q is { Vocabulary: "Position", Quality: "Top" }) == true && zone.Zone == "Graveyard";
        var reanimates = first is ChangeZone { To.Zone: "Battlefield" };
        return !owners.Any(p =>
        {
            var found = (zone.Zone == "Hand" ? state.Player(p).Hand : top ? state.Player(p).Graveyard.Reverse() : state.Player(p).Graveyard)
                .Where(id => id != cast.Card).Select(state.Object).Where(x => x is not null && Filters.Matches(state, loose, x, me, cast.Card)).ToList();
            // "Return the top creature card of your graveyard": only the top one; and returned to the battlefield, not one
            // that would sacrifice itself there (Shallow Grave on a Phyrexian Dreadnought).
            if (top)
                found = found.Take(1).ToList();
            return found.Any(x => !(reanimates && ArrivesToDie(state, me, x.Card)));
        });
    }

    /// <summary>
    /// Whether a creature entering under <paramref name="me"/>'s control would sacrifice itself: "when this enters, sacrifice
    /// it unless you sacrifice any number of creatures with total power 12 or greater" with less than that among the
    /// player's other creatures.
    /// </summary>
    public static bool ArrivesToDie(GameState state, PlayerId me, CardDefinition card)
    {
        foreach (var trigger in card.Abilities.OfType<TriggeredAbility>())
        {
            if (trigger.Trigger is not ObjectEvent { Subject: Self, Events: var events } || !events.Any(e => e.StartsWith("Enters", StringComparison.Ordinal)))
                continue;
            // "Sacrifice it unless you return an untapped island you control to its owner's hand" (Coral Atoll), "… unless you
            // discard a card" (Balduvian Horde), "… unless you sacrifice two creatures" (Jokulmorder's five lands), tap or
            // exile: arriving to die when there isn't the fodder.
            if (trigger.Effect is UnlessPaid { Effect: Sacrifice { Objects: Self }, Payment.Cost: ActionCost { Action: var paying } } && Fodder(paying) is var (fodder, wanted, fromHand, untapped)
                && fodder.With?.OfType<CharacteristicBound>().Any(b => b.Total) != true)
            {
                var have = fromHand
                    ? state.Player(me).Hand.Select(state.Object).Count(x => x is not null && Filters.Matches(state, fodder with { Zone = null }, x, me, null))
                        - (state.Player(me).Hand.Select(state.Object).Any(x => x?.Card == card) ? 1 : 0)
                    : state.Battlefield.Count(x => x.Controller == me && (!untapped || !x.Tapped) && Filters.Matches(state, fodder with { Zone = null }, x, me, null));
                if (have < wanted)
                    return true;
                continue;
            }
            if (trigger.Effect is not UnlessPaid { Effect: Sacrifice { Objects: Self }, Payment.Cost: ActionCost { Action: Sacrifice { Objects: ObjectSelector { Filter: { With: { } with } filter } } } })
                continue;
            if (with.OfType<CharacteristicBound>().FirstOrDefault(b => b.Total && b.Comparison is Comparison.GreaterOrEqual or Comparison.Greater) is not { Value: Fixed { Value: var need } } atLeast)
                continue;
            var each = filter with { With = [.. with.Where(x => x != atLeast)] };
            var others = state.Battlefield.Where(x => x.Controller == me && Filters.Matches(state, each, x, me, null))
                .Sum(x => atLeast.Characteristics.Sum(c => Filters.CharacteristicValue(c, x, Characteristics.Of(state, x))));
            if (!Filters.Compare(others, atLeast.Comparison, need))
                return true;
        }
        return false;
    }

    /// <summary>What an "unless you …" payment takes: its filter, how many, whether from the hand, and whether they must be untapped (a tap).</summary>
    static (ObjectFilter Filter, int Need, bool FromHand, bool Untapped)? Fodder(Effect paying)
    {
        static int Count(ObjectSelector x) => x.Count is Fixed { Value: var n } ? n : 1;
        return paying switch
        {
            Sacrifice { Objects: ObjectSelector { Filter: { } f } x } => (f, Count(x), false, false),
            ChangeZone { Objects: ObjectSelector { Filter: { } f } x } => (f, Count(x), false, false),
            Exile { Objects: ObjectSelector { Filter: { } f } x } when f.Zone?.Zone is null or "Battlefield" => (f, Count(x), false, false),
            Tap { Objects: ObjectSelector { Filter: { } f } x } => (f, Count(x), false, true),
            Discard { Count: Fixed { Value: var n }, Filter: var f } => (f ?? new ObjectFilter(), n, true, false),
            _ => null,
        };
    }

    public static bool SacrificesLands(GameState state, LegalAction action)
    {
        if (action is not CastSpell { Alternative: >= 0 and < 1000 } cast || state.Object(cast.Card) is not { Card: var card })
            return false;
        var alternative = card.Abilities.OfType<AlternativeCost>().Where(a => a.Replaces == "ThisSpellsManaCost").ElementAtOrDefault(cast.Alternative);
        return alternative is not null && NodeWalker.Nodes(alternative).OfType<Sacrifice>().Any(x => x.Objects is ObjectSelector { Filter: var filter }
            && (filter?.Kinds?.Any(k => k.Vocabulary == "LandType" || k is { Vocabulary: "CardType", Value: "Land" }) == true
                || filter?.Qualifiers?.Any(q => q is { Vocabulary: "CardType", Quality: "Land", Negated: false } || q.Vocabulary == "LandType") == true));
    }

    public static bool SacrificesForLife(GameState state, PlayerId me, LegalAction action)
    {
        IEnumerable<IrNode> roots = action switch
        {
            CastSpell cast when state.Object(cast.Card) is { Card: var card } => card.Abilities.Where(a => a is SpellAbility or AdditionalCost),
            ActivateAbility activate when state.Object(activate.Source) is { } source && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(activate.Index) is ActivatedAbility ability => [ability],
            _ => [],
        };
        var nodes = roots.SelectMany(NodeWalker.Nodes).ToList();
        // (Or itself: "sacrifice this permanent: you gain 3 life", Darkheart Sliver's, which Search used at 12 life on its own
        // flying Slivers; Bottle Gnomes and the like.)
        if (!nodes.OfType<Sacrifice>().Any(x => x.Objects is ObjectSelector or Self))
            return false;
        var effects = nodes.OfType<Effect>().Where(x => x is not (Sequence or Sacrifice or Conditional or LetVariable)).ToList();
        if (effects.Count == 0 || !effects.All(x => x is GainLife or LoseLife))
            return false;
        var opponent = state.Players.First(p => p.Id != me);
        var biggest = state.Battlefield.Where(x => x.Controller == me && Characteristics.Of(state, x).IsCreature).Select(x => Characteristics.Of(state, x)).Select(x => Math.Max(x.Power, x.Toughness)).DefaultIfEmpty(0).Max();
        if (effects.Any(x => x is LoseLife) && opponent.Life <= biggest)
            return false;
        if (state.Player(me).Life <= 5)
            return false;
        // What it could sacrifice: worth it only when that is about to die anyway (Ravenous Baloth blocked or targeted), not
        // when some other creature of its is in combat (Blastoderm attacking while the Baloth sits at home).
        var acting = action switch { ActivateAbility a => state.Object(a.Source), CastSpell c => state.Object(c.Card), _ => null };
        var fodder = nodes.OfType<Sacrifice>().Select(x => x.Objects).OfType<ObjectSelector>()
            .SelectMany(sel => state.Battlefield.Where(x => x.Controller == me && (sel.Filter is null || Filters.Matches(state, sel.Filter with { Zone = null }, x, me, acting?.Id))))
            .Distinct().ToList();
        if (acting is not null && nodes.OfType<Sacrifice>().Any(x => x.Objects is Self))
            fodder.Add(acting);
        return !fodder.Any(x => Doomed(state, me, x));
    }

    /// <summary>
    /// Whether a creature of <paramref name="me"/>'s may be about to die: targeted by an opponent's spell or ability, an
    /// opponent's instant or sorcery on the stack (a sweeper), or in a fight after blocks.
    /// </summary>
    static bool Doomed(GameState state, PlayerId me, GameObject creature) =>
        state.Stack.Any(x => x.Controller != me && (x.Targets.Any(t => t.Object == creature.Id)
            || x.Kind == StackKind.Spell && (x.Spell ?? x.Source) is { } spell && state.Object(spell) is { Card: var card } && (card.IsInstant || card.IsSorcery)))
        || state.Step is Step.DeclareBlockers && (creature.Blocking is not null || creature.Attacking && state.Battlefield.Any(y => y.Blocks(creature.Id)));

    public static bool DecksItself(GameState state, PlayerId me, LegalAction action)
    {
        var effects = action switch
        {
            CastSpell cast when state.Object(cast.Card) is { } card => card.Card.Abilities.OfType<SpellAbility>().Select(x => (IrNode)x.Effect).ToList(),
            ActivateAbility activate when state.Object(activate.Source) is { } source && Characteristics.AbilitiesOf(state, source) is var abilities
                && activate.Index >= 0 && activate.Index < abilities.Count => [abilities[activate.Index]],
            _ => [],
        };
        if (effects.Count == 0)
            return false;
        var draws = effects.SelectMany(NodeWalker.Nodes).OfType<Draw>()
            .Where(d => d.Player is null or PlayerSelector { Kind: PlayerKind.You } && !d.UpTo)
            .Sum(d => d.Count is Fixed { Value: var n } ? n : 0);
        return draws > 0 && draws >= state.Player(me).Library.Count;
    }
}
