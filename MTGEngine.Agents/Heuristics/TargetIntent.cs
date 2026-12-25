using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>Whether what an effect does to its target hurts it or helps it.</summary>
public enum Intent { Unknown, Harm, Help }

/// <summary>
/// What a target is chosen for: harm or help, and for damage, how much (when it's a fixed amount). <paramref name="Saves"/>:
/// harm that rescues one's own permanent from what's aimed at it (returning it to its owner's hand). <paramref name="Taps"/>:
/// the harm is tapping it, which does nothing to what's tapped already. <paramref name="Weakens"/>: the harm is power lost, no toughness.
/// <paramref name="Brief"/>: the help is a pump, over with the turn; <paramref name="Hastes"/>: with haste.
/// </summary>
public sealed record TargetPurpose(Intent Intent, int? Damage = null, bool Saves = false, bool Evades = false, bool Taps = false, bool Untaps = false, bool Locks = false, bool Weakens = false, int? Shrinks = null, bool Brief = false, bool Hastes = false)
{
    public static readonly TargetPurpose Unknown = new(Intent.Unknown);
}

/// <summary>
/// Reads what a spell or ability does to the target being chosen: finds, in the rules of the prompt's source, the
/// innermost effect holding the target's selector, and judges it by kind. Damage, destruction, exile, tapping, -N/-N,
/// -1/-1 counters, bouncing and countering harm; +N/+N, +1/+1 counters, untapping, regeneration, abilities granted and
/// returning to the battlefield, and types added ("in addition to its other types") help. A creature that deals the
/// damage or does the fighting is helped, not harmed. Anything else is unknown, and the agent falls back to guessing.
/// </summary>
public static class TargetIntent
{
    public static TargetPurpose Of(GameState state, ChooseTargets decision) =>
        Read(state, decision) is var purpose && purpose is { Intent: Intent.Harm, Damage: null } && BeheldPower(state, decision) is { } power ? purpose with { Damage = power } : purpose;

    /// <summary>
    /// "Deals damage equal to the power of the creature you chose or the card you revealed" (Monstrous Emergence, a creature chosen or
    /// revealed as a cost): the most power there is to show. Unknown, it was cast for 2 at a 3/3.
    /// </summary>
    static int? BeheldPower(GameState state, ChooseTargets decision)
    {
        if (EffectOf(state, decision) is not DealDamage damage
            || damage.Portions.FirstOrDefault(p => Holds(p, decision.Slot))?.Amount is not CharacteristicOf { Characteristic: "Power", Of: Reference { Binding: "#beheld" } })
            return null;
        var shown = state.Battlefield.Where(x => x.Controller == decision.Player && x.Id != decision.Source).Select(x => Characteristics.Of(state, x)).Where(x => x.IsCreature).Select(x => x.Power)
            .Concat(state.Player(decision.Player).Hand.Where(x => x != decision.Source).Select(state.Object).Where(x => x is { Card.IsCreature: true }).Select(x => x.Card.Power ?? 0));
        return Math.Max(0, shown.DefaultIfEmpty(0).Max());
    }

    static TargetPurpose Read(GameState state, ChooseTargets decision) =>
        EffectOf(state, decision) is { } effect
            ? Classify(effect, decision.Slot, decision.TriggerAmount) is { Intent: Intent.Unknown } unknown && LaterHarms(state, decision) ? new(Intent.Harm)
                : Classify(effect, decision.Slot, decision.TriggerAmount) is { Taps: true } taps && Locked(state, decision) ? taps with { Locks = true }
                : Classify(effect, decision.Slot, decision.TriggerAmount)
            : AuraPurpose(state, decision);

    /// <summary>
    /// A tap whose target "doesn't untap during its controller's next untap step" too (Frost Titan): one tapped already is
    /// kept tapped, no waste (Search tapped a Karn over the tapped The One Ring). So with stun counters put on it (Meat Locker went on a
    /// 0/2 that Unable to Scream had left with nothing, the 11/5 beside it being tapped).
    /// </summary>
    static bool Locked(GameState state, ChooseTargets decision) =>
        decision.Slot is ObjectSelector { Binding: { } binding } && decision.Source is { } source && (state.Object(source) ?? state.LastKnownOf(source)) is { } obj
        && Characteristics.AbilitiesOf(state, obj).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes)
            .Any(n => n is DoesntUntap { Objects: Reference { Binding: var locked } } && locked == binding
                || n is PutCounters { Objects: Reference { Binding: var stunned }, Counters.Kind: { } kind } && stunned == binding && kind.Equals("stun", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A target player the spell's later sentences make discard or lose cards, by its binding ("target player reveals their
    /// hand. You choose a nonland card from it. That player discards that card": Search aimed Thoughtseize at itself).
    /// </summary>
    static bool LaterHarms(GameState state, ChooseTargets decision)
    {
        if (decision.Slot is not PlayerSelector { Binding: { } binding } || decision.Source is not { } source || (state.Object(source) ?? state.LastKnownOf(source)) is not { } obj)
            return false;
        static bool Named(IrNode node, string binding) => node is Reference { Binding: var b } && b == binding || node is PlayerSelector { Binding: var p } && p == binding;
        return obj.Card.Abilities.SelectMany(NodeWalker.Nodes).Any(n => n is Discard { Player: { } who } && Named(who, binding) || n is Mill { Player: { } milled } && Named(milled, binding) || n is LoseLife { Player: { } loser } && Named(loser, binding));
    }

    /// <summary>
    /// An aura spell's target (the creature it will enchant): judged by what the aura's lines do to "enchanted creature"
    /// (and to "it", where that's the enchanted creature the trigger is about). "Gets +1/+2", "has flying" help; "can't
    /// attack or block", "doesn't untap", "you control enchanted creature", "when enchanted creature is dealt damage,
    /// destroy it" harm. Unknown when the lines don't say, or say as much of each.
    /// </summary>
    static TargetPurpose AuraPurpose(GameState state, ChooseTargets decision) =>
        decision.Source is { } source && (state.Object(source) ?? state.LastKnownOf(source)) is { Card.IsAura: true, Zone: not MTGEngine.Core.Zone.Battlefield } aura
            ? AuraPurpose(state, aura, decision.Player)
            : TargetPurpose.Unknown;

    /// <summary>What an aura card does to what it enchants, for <paramref name="player"/> casting it: help, harm, or unknown.</summary>
    public static TargetPurpose AuraPurpose(GameState state, GameObject aura, PlayerId player)
    {
        if (!aura.Card.IsAura || !aura.Card.Abilities.OfType<EnchantAbility>().Any())
            return TargetPurpose.Unknown;
        static bool Enchanted(IrNode node) => node is ObjectSelector { Quantifier: Quantifier.Attached, Filter.Qualifiers: { } qualities }
            && qualities.Any(q => q.Quality == "Enchanted" && !q.Negated);
        var (helps, harms) = (0, 0);
        foreach (var ability in aura.Card.Abilities)
        {
            // "Enchanted creature gets +2/+2 as long as it's a detective you control. Otherwise, it has base power and
            // toughness 1/1" (Burden of Proof): with no creature of that kind to enchant, the boost is the drawback.
            if (ability is StaticAbility { While: IsKind { Negated: false, Kinds: { Count: > 0 } kinds } }
                && !state.Battlefield.Any(x => x.Controller == player && Characteristics.Of(state, x) is { IsCreature: true } traits
                    // (A card type too: Nyx Infusion's "as long as it's an enchantment", Armament of Nyx.)
                    && kinds.Any(k => traits.Subtypes.Contains(k.Value) || traits.Types.Contains(k.Value))))
            {
                harms++;
                continue;
            }
            // "Whenever enchanted creature deals damage to a player, return target creature that player controls to its owner's
            // hand" (Sigil of Sleep): a reward for what the enchanted creature does, so the aura's own creature's to do it (Search
            // put it on the opponent's Arcbound Ravager). Not where the effect falls on that creature or its controller.
            if (ability is TriggeredAbility { Trigger: ObjectEvent { Subject: var doer, Events: var events } } rewarded && Enchanted(doer)
                // ("Whenever enchanted land is tapped for mana, its controller adds an additional {g}", Wolfwillow Haven: put on
                // the opponent's Island three times.)
                && events.Any(e => e.StartsWith("Deals", StringComparison.Ordinal) || e is "Attacks" or "IsTappedForMana")
                && !NodeWalker.Nodes(rewarded.Effect).Any(x => Enchanted(x) || x is PlayerSelector { Kind: PlayerKind.ControllerOf } || x is Reference { Antecedent: "creature" }))
            {
                helps++;
                continue;
            }
            // What "it" can stand for: the enchanted creature as a trigger's or a line's subject names it.
            var bindings = NodeWalker.Nodes(ability).OfType<ObjectSelector>().Where(Enchanted).Select(x => x.Binding).Where(x => x is not null).ToHashSet();
            foreach (var node in NodeWalker.Nodes(ability))
            {
                if (!(Enchanted(node) || node is Reference { Binding: { } binding } && bindings.Contains(binding)))
                    continue;
                if (Innermost(ability, node) is not { } effect)
                    continue;
                var intent = Classify(effect, node).Intent;
                if (intent == Intent.Help)
                    helps++;
                else if (intent == Intent.Harm)
                    harms++;
            }
        }
        // A Pacifism-style aura that also grants a buyout or sacrifice ability (Hold for Ransom, Compulsory Rest) has one
        // harm and one GrantAbility; the restriction is its point, so it harms.
        if (harms > 0 && harms == helps && aura.Card.Abilities.SelectMany(NodeWalker.Nodes).Any(x =>
                x is CombatRestriction { Cant: { Count: > 0 } c } && !c.All(k => k.StartsWith("BeBlocked", StringComparison.Ordinal)) || x is LoseAllAbilities))
            return new(Intent.Harm);
        return harms > helps ? new(Intent.Harm) : helps > harms ? new(Intent.Help) : TargetPurpose.Unknown;
    }

    /// <summary>
    /// Whether the effect the target is chosen for has no other target: "return target creature you own to your hand", not
    /// "return target creature you control and target creature you don't control" (where one's own is the price of the other).
    /// </summary>
    public static bool Alone(GameState state, ChooseTargets decision) =>
        EffectOf(state, decision) is { } effect
        && NodeWalker.Nodes(effect).Count(x => x is ObjectSelector { Quantifier: Quantifier.Target } || x is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent }) <= 1;

    /// <summary>The permanent already facing our targeted removal at the top of the stack, if another removal would be redundant.</summary>
    internal static TargetRef? RedundantRemoval(GameState state, ChooseTargets decision)
    {
        if (state.Stack.LastOrDefault() is not { Controller: var controller, Effects: [var effect], Targets: [var target] } pending
            || controller != decision.Player || target.Object is not { } id || state.Object(id) is not { Zone: MTGEngine.Core.Zone.Battlefield } permanent
            || pending.TargetZoneChanges is [{ } changes] && changes >= 0 && changes != permanent.ZoneChangeCount
            || EffectOf(state, decision) is not (Destroy or Exile { Until: null, WithCounters: null }))
            return null;

        var slot = effect switch
        {
            Destroy { Objects: ObjectSelector { Quantifier: Quantifier.Target } destroy } => destroy,
            Exile { Objects: ObjectSelector { Quantifier: Quantifier.Target } exile, Until: null, WithCounters: null } => exile,
            _ => null,
        };
        if (slot is null || !Filters.Matches(state, slot.Filter, permanent, controller, pending.Source))
            return null;
        var traits = Characteristics.Of(state, permanent);
        if (pending.Source is { } from && state.Object(from) is { } source && Keywords.ProtectedFrom(state, permanent, traits, source))
            return null;
        if (effect is Destroy && (traits.HasKeyword("Indestructible") || permanent.CountersOf(Game.ShieldCounter) > 0
            || permanent.CountersOf(Game.DamageRemovalShield) > 0 || permanent.CountersOf("regeneration-shield") > 0))
            return null;
        return target;
    }

    /// <summary>The innermost effect, in the rules of the prompt's source, holding the target's selector; null if not found.</summary>
    /// <summary>
    /// For "target noncreature artifact becomes an artifact creature with power and toughness each equal to its mana value"
    /// (Karn, Silver Golem; Karn, the Great Creator): a target of mana value 0 dies as a 0/0. True for such a target; null when
    /// the effect isn't that.
    /// </summary>
    public static bool? AnimatedToDie(GameState state, ChooseTargets decision, TargetRef target) =>
        EffectOf(state, decision) is Animate { BaseStats.Toughness: CharacteristicOf { Characteristic: "ManaValue" } }
            ? target.Object is { } id && state.Object(id) is { } obj && obj.ManaValue == 0
            : null;

    /// <summary>Whether the choice is what an equipment goes on (its equip ability, or what it does as it enters).</summary>
    public static bool AttachesItself(GameState state, ChooseTargets decision) =>
        decision.Prompt == "Choose a target" && decision.Source is { } source && state.Object(source) is { Card: { } card } && card.Subtypes.Contains("Equipment") && EffectOf(state, decision) is Attach { Attachment: Self };

    /// <summary>Whether the target is what the equipment or aura attaching itself is attached to already ("equip": attaching it there again does nothing).</summary>
    public static bool AlreadyAttachedTo(GameState state, ChooseTargets decision, TargetRef target) =>
        decision.Source is { } source && state.Object(source) is { AttachedTo: { } host } && target.Object == host
        && EffectOf(state, decision) is Attach { Attachment: Self };

    /// <summary>
    /// Whether a card exiled from a graveyard is one more towards what the source counts ("three or more cards exiled with this creature",
    /// Veteran Survivor, whose survival left its player's Terramorphic Expanse, the only card in any graveyard, where it was).
    /// </summary>
    public static bool CountsExiled(GameState state, ChooseTargets decision) =>
        decision.Slot is ObjectSelector { Filter.Zone.Zone: "Graveyard" } && decision.Source is { } id && state.Object(id) is { Zone: MTGEngine.Core.Zone.Battlefield } source && EffectOf(state, decision) is Exile
        && Characteristics.AbilitiesOf(state, source).OfType<StaticAbility>().Any(x => x.While is not null && NodeWalker.Nodes(x.While).Any(n => n is Related { Relation: Relation.ExiledWith, To: Self }));

    /// <summary>
    /// Whether what is done to it leaves the opponent's creature unable to block this turn: it dies (of damage by a creature of the player's or a fight that one
    /// survives, too), leaves, changes sides, is tapped or can't block; or, where all that could attack flies, loses what lets it block a flier.
    /// </summary>
    public static bool TakesOut(GameState state, ChooseTargets decision, GameObject creature)
    {
        var purpose = Of(state, decision);
        if (purpose.Intent != Intent.Harm || Restraint.WardUnaffordable(state, decision.Player, TargetRef.Of(creature.Id), decision.Source, decision.Slot, true))
            return false;
        var traits = Characteristics.Of(state, creature);
        var mine = state.Battlefield.Where(x => x.Controller == decision.Player).Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature).ToList();
        bool Kills(int damage) => !traits.HasKeyword("Indestructible") && Search.CombatPlans.Finishes(state, creature, traits, damage);
        static bool Stops(IEnumerable<IrNode> nodes) => nodes.Any(x => x is CombatRestriction { Cant: { } cant } && cant.Contains("Block"));
        if (EffectOf(state, decision) is not { } effect)
        {
            if (decision.Source is not { } source || state.Object(source) is not { Card: { IsAura: true } aura })
                return false;
            var says = aura.Abilities.SelectMany(NodeWalker.Nodes).ToList();
            return Stops(says) || says.Any(x => x is GainControl) || Restraint.Arrivals(aura).SelectMany(NodeWalker.Nodes).Any(x => x is Tap or TapOrUntap)
                || says.Any(x => x is LoseAllAbilities) && (traits.HasKeyword("Flying") || traits.HasKeyword("Reach"))
                    && mine.Where(x => Search.CombatPlans.CanAttack(state, x.Object, x.Traits)).All(x => x.Traits.HasKeyword("Flying"));
        }
        return (purpose.Damage ?? purpose.Shrinks) is { } amount ? Kills(amount)
            : effect switch
            {
                Destroy => !traits.HasKeyword("Indestructible"),
                Exile or ChangeZone or GainControl or ExchangeControl or ShuffleInto => true,
                CombatRestriction => Stops([effect]),
                DealDamage => mine.Any(x => Kills(x.Traits.Power)),
                Fight => mine.Any(x => Kills(x.Traits.Power) && !Search.CombatPlans.Finishes(state, x.Object, x.Traits, traits.Power)),
                _ => purpose.Taps,
            };
    }

    /// <summary>
    /// Whether what is done to the opponent's permanent ends what its static abilities do for the others: it dies, leaves, changes sides or loses its abilities.
    /// Not when it's only tapped, shrunk or kept from fighting, nor under an aura that destroys it in time ("when enchanted creature is dealt damage, destroy it").
    /// </summary>
    public static bool Ends(GameState state, ChooseTargets decision, GameObject permanent)
    {
        if (EffectOf(state, decision) is not { } effect)
            return decision.Source is { } source && state.Object(source) is { Card: { IsAura: true } aura }
                && aura.Abilities.SelectMany(NodeWalker.Nodes).Any(x => x is LoseAllAbilities or GainControl);
        return effect is LoseAllAbilities || Of(state, decision) is { Taps: false } && effect is not CombatRestriction && TakesOut(state, decision, permanent);
    }

    // Having one twice does nothing (not ward, toxic, prowess or annihilator, which add up, nor protection, which is from something).
    static readonly HashSet<string> NoMoreOfIt = new(StringComparer.OrdinalIgnoreCase)
    {
        "Flying", "Reach", "Trample", "Menace", "Vigilance", "Haste", "Lifelink", "Deathtouch", "First strike", "FirstStrike", "Double strike", "DoubleStrike", "Hexproof", "Shroud", "Indestructible", "Defender",
    };

    /// <summary>
    /// Whether all the spell or ability does to its target is what the target has already: a keyword it has, an equipment or aura that
    /// gives only such (Cursed Windbreaker, "equipped creature has flying", for {3} onto Fear of Infinity, a flier), "becomes" what it is.
    /// </summary>
    public static bool GivesNothing(GameState state, ChooseTargets decision, TargetRef target)
    {
        if (decision.Source is not { } id || state.Object(id) is not { } source || target.Object is not { } on || state.Object(on) is not { Zone: MTGEngine.Core.Zone.Battlefield } held)
            return false;
        // (Or will have, from a spell or ability of its player's waiting to resolve: two Tunnels of Hate trigger together, and the second double
        // strike went to the creature the first was given to.)
        var coming = state.Stack.Where(x => x.Controller == decision.Player && x.Targets.Contains(target)).SelectMany(x => x.Effects).SelectMany(NodeWalker.Nodes).OfType<Pump>()
            .Where(x => x is { Remove: false, ChoiceOf: null, Keywords: not null }).SelectMany(x => x.Keywords).Select(x => x.Keyword).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Has(IReadOnlyList<KeywordInstance> keywords) => Characteristics.Of(state, held) is var traits
            && keywords.All(k => k is { Amount: null, Cost: null, Parameter: null, Stats: null } && NoMoreOfIt.Contains(k.Keyword) && (traits.HasKeyword(k.Keyword) || coming.Contains(k.Keyword)));
        // What it gives what it's attached to; its other abilities do nothing for that, but one that watches ("whenever equipped creature attacks").
        bool OnlyGives(IEnumerable<Ability> abilities, bool arriving) => abilities.ToList() is var all && all.OfType<StaticAbility>().Any() && all.All(a => a switch
        {
            StaticAbility { While: null, Effect: Pump { Objects: ObjectSelector { Quantifier: Quantifier.Attached }, Power: null, Toughness: null, BaseStats: null, Remove: false, PerEach: null, ChoiceOf: null, Keywords: { Count: > 0 } given } } => Has(given),
            KeywordLine line => line.Other is null && line.Keywords.All(k => k.Keyword is "Equip" or "Flash"),
            ActivationLimits or EnchantAbility or ActivatedAbility { Effect: Attach { Attachment: Self } } => true,
            TriggeredAbility { Trigger: ObjectEvent { Subject: Self, Events: ["EntersTheBattlefield"] } } => !arriving,
            _ => false,
        });
        if (source is { Card.IsAura: true, Zone: not MTGEngine.Core.Zone.Battlefield })
            return OnlyGives(source.Card.Abilities, true);
        var effect = EffectOf(state, decision);
        if (effect is Attach { Attachment: Self })
            return source.Zone == MTGEngine.Core.Zone.Battlefield && OnlyGives(Characteristics.AbilitiesOf(state, source), false);
        // The whole of what the spell or ability does.
        if (effect is null || !(source.Zone == MTGEngine.Core.Zone.Battlefield ? Characteristics.AbilitiesOf(state, source) : source.Card.Abilities)
                .Any(a => ReferenceEquals(effect, a switch { SpellAbility spell => spell.Effect, ActivatedAbility activated => activated.Effect, TriggeredAbility triggered => triggered.Effect, _ => null })))
            return false;
        if (source.Zone != MTGEngine.Core.Zone.Battlefield && source.Card.Abilities.Any(a => a is not (SpellAbility or KeywordLine) || a is SpellAbility spell && !ReferenceEquals(spell.Effect, effect)))
            return false;
        return effect switch
        {
            Pump { Power: null, Toughness: null, BaseStats: null, Remove: false, PerEach: null, ChoiceOf: null, Keywords: { Count: > 0 } given } pump => Holds(pump.Objects, decision.Slot) && Has(given),
            Animate { Power: null, Toughness: null, Colors: null, AllCreatureTypes: false, Transforms: false } animate => Holds(animate.Objects, decision.Slot)
                && Characteristics.Of(state, held) is var now && (animate.Types is { Count: > 0 } || animate.BaseStats is not null)
                && (animate.Types ?? []).All(now.Types.Contains) && (animate.Subtypes ?? []).All(now.Subtypes.Contains) && Has(animate.Keywords ?? [])
                && (animate.BaseStats is null || animate.BaseStats is { Power: Fixed { Value: var power }, Toughness: Fixed { Value: var toughness } } && now.Power == power && now.Toughness == toughness),
            _ => false,
        };
    }

    internal static Effect EffectOf(GameState state, ChooseTargets decision)
    {
        if (decision.Slot is not { } slot || decision.Source is not { } source)
            return null;
        var obj = state.Object(source) ?? state.LastKnownOf(source);
        if (obj is null)
            return null;
        IEnumerable<IrNode> roots = obj.Card.Abilities;
        if (obj.Card.Back is { } back)
            roots = roots.Concat(back.Abilities);
        // (A room whose second door was opened first is its second half, and its first still to be opened is told by neither: Glassworks was
        // unlocked with Shattered Yard open and no creature across the table, nothing knowing what its 4 damage was for.)
        if (obj.FrontFace is { } front && !ReferenceEquals(front, obj.Card))
            roots = roots.Concat(front.Abilities);
        // (And the text it's cast with cleaved, without its bracketed words: Parasitic Grasp's "target creature" had no intent,
        // so Search aimed its 3 damage at its own Fearsome Werewolf.)
        if (obj.Card.Cleaved is { } cleaved)
            roots = roots.Concat(cleaved.Abilities);
        if (obj.Zone == MTGEngine.Core.Zone.Battlefield)
            roots = roots.Concat(Characteristics.AbilitiesOf(state, obj));
        foreach (var root in roots)
            if (Innermost(root, slot) is { } effect)
                return effect;
        return null;
    }

    /// <summary>The innermost effect under <paramref name="root"/> holding <paramref name="slot"/>: in a pre-order walk, the last effect found holding it (effects holding it nest).</summary>
    static Effect Innermost(IrNode root, IrNode slot)
    {
        Effect found = null;
        foreach (var node in NodeWalker.Nodes(root))
            if (node is Effect effect && Holds(effect, slot))
                found = effect;
        return found;
    }

    static bool Holds(IrNode node, IrNode slot) => node is not null && NodeWalker.Nodes(node).Any(x => ReferenceEquals(x, slot));

    static TargetPurpose Classify(Effect effect, IrNode slot, int triggerAmount = 0) =>
        effect switch
        {
            DealDamage damage when Holds(damage.Source, slot) => new(Intent.Help),
            DealDamage damage => new(Intent.Harm, damage.Portions.FirstOrDefault(p => Holds(p, slot))?.Amount switch
            {
                Fixed { Value: var amount } => amount,
                Special { Kind: "ThatMuch" } when triggerAmount > 0 => triggerAmount,
                _ => null,
            }),
            Fight fight when Holds(fight.Fighter, slot) => new(Intent.Help),
            Fight => new(Intent.Harm),
            // "Can't be blocked": evasion, a help; every other restriction (can't attack, can't block) harms.
            CombatRestriction { Cant: { Count: > 0 } cant } when cant.All(x => x.StartsWith("BeBlocked", StringComparison.Ordinal)) => new(Intent.Help, Evades: true),
            Tap => new(Intent.Harm, Taps: true),
            // "Tap or untap target permanent" (Pestermite): read as a tap of theirs.
            TapOrUntap => new(Intent.Harm, Taps: true),
            Destroy or Exile or CounterSpell or Sacrifice or LoseAllAbilities or CombatRestriction or GainControl or LoseLife or Discard or Mill
                or DoesntUntap or RemoveFromCombat or ExchangeControl => new(Intent.Harm),
            // "Return up to two target creature cards from your graveyard to your hand" (Soul Salvage) is a return, not a bounce:
            // the bot cast it choosing none of its own creature cards.
            ChangeZone { Objects: ObjectSelector { Filter.Zone.Zone: "Graveyard" or "Exile" }, To.Zone: "Hand" } => new(Intent.Help),
            // "Put up to one target instant or sorcery card from your graveyard on top of your library" (Biblioplex Assistant): a
            // card of its own back to draw again, not one put out of the way (the bot chose none while milled to six cards).
            ChangeZone { Objects: ObjectSelector { Filter.Zone: { Zone: "Graveyard", Owner: PlayerSelector { Kind: PlayerKind.You } } }, To.Zone: "Library" } => new(Intent.Help),
            ChangeZone move => new(move.To?.Zone is "Battlefield" ? Intent.Help : Intent.Harm, Saves: move.To?.Zone is "Hand"),
            // "+3/-3" (Spatial Contortion, Nameless Inversion and 14 more): toughness lost can kill, whatever power comes with it
            // (Search killed its own Eldrazi Scion with it).
            Pump pump => new(pump.Remove || Sign(pump.Power) + Sign(pump.Toughness) < 0 || Sign(pump.Toughness) < 0 ? Intent.Harm : Intent.Help, Brief: !pump.Remove, Hastes: !pump.Remove && (pump.Keywords?.Any(k => k.Keyword == "Haste") ?? false), Weakens: !pump.Remove && Sign(pump.Power) < 0 && Sign(pump.Toughness) == 0,
                Shrinks: !pump.Remove && pump.PerEach is null && pump.Toughness is Fixed { Value: < 0 and var less } ? -less : null),
            // "When this equipment enters, attach it to target creature you control" (Embercleave): its own creature, the best one.
            Attach { Attachment: Self, To: ObjectSelector { Filter.Controller.Player: PlayerSelector { Kind: PlayerKind.You } } } => new(Intent.Help),
            PutCounters counters => new(counters.Counters?.Kind is { } kind && kind.StartsWith('-') ? Intent.Harm : Intent.Help),
            // "Distribute three +1/+1 counters among one, two, or three target creatures" (Biogenic Upgrade): as counters put.
            DistributeCounters spread => new(spread.Counters?.Kind is { } spreadKind && spreadKind.StartsWith('-') ? Intent.Harm : Intent.Help),
            Untap => new(Intent.Help, Untaps: true),
            Regenerate or PreventDamage or GrantAbility or GainLife or Draw or CantBeTargeted => new(Intent.Help),
            // "Target player creates a Treasure token" (Prismari Command, whose Treasure Search gave its opponent), "investigates".
            CreateTokens => new(Intent.Help),
            // "Target player shuffles up to three target cards from their graveyard into their library" (Gaea's Blessing):
            // cards back for a player's own library, the player's own. A permanent shuffled away ("the owner of target artifact or
            // enchantment shuffles it into their library", Cathartic Parting; "shuffle this creature and target creature with a stun
            // counter on it into their owners' libraries", Floodpits Drowner) is removed: read as a help, the first was never cast
            // at anything of the opponent's, and the second took its own creature.
            ShuffleInto => new(slot is ObjectSelector { Filter.Zone: null or { Zone: "Battlefield" } } ? Intent.Harm : Intent.Help),
            // "Target player …": as what that player does.
            PlayerDoes { Effect: { } done } when Classify(done, slot) is { Intent: not Intent.Unknown } doing => doing,
            // "Becomes a Horror enchantment creature in addition to its other types": what it was, and more.
            Animate { InAddition: true } => new(Intent.Help),
            _ => TargetPurpose.Unknown,
        };

    static int Sign(Quantity quantity) =>
        quantity switch
        {
            Fixed { Value: var value } => Math.Sign(value),
            Negated => -1,
            _ => 0,
        };
}
