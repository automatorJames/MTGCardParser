using System.Runtime.CompilerServices;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Search;

/// <summary>
/// What spending a removal card on a poor target gives up: the better one it would have met later. Rollouts end a turn on, and
/// score the creature gone but not the card kept for the Overlord (Murder on a 2/1, Trapped in the Screen on a spent 2/2).
/// </summary>
public static class Spending
{
    /// <summary>The share of the difference in worth that waiting is likely to win back.</summary>
    const double Likely = 0.7;

    /// <summary>
    /// The same as measured (<c>dear</c>), for removal that takes any creature: of the 1,201 study decisions, played to the end, those that spent it on a creature
    /// worth less than 1.8 (or a token) lost 7 to 9 points of win chance to passing, and the search's own judge was 5 to 8 too kind to them; from 1.8 on it was about right.
    /// Damage of so much was hardly misjudged and keeps to <see cref="Likely"/>.
    /// </summary>
    const double Measured = 1.5;

    /// <summary>What a good target is worth where nothing is known of the opponent's deck: a 3/3 with an ability.</summary>
    const double Ordinary = 2.1;

    /// <summary>
    /// What casting this removal gives up, in the evaluation's units (a card about 1); 0 for anything else. The target's worth
    /// against that of a good creature the opponent may yet play (<see cref="Expected"/>), shared among the removal in hand: with
    /// three of them, one can go on a small creature. Nothing while the opponent's creatures could kill in two attacks, nor with
    /// more cards in hand than it may keep.
    /// </summary>
    public static double Cost(GameState state, PlayerId me, LegalAction action, IReadOnlyList<TargetRef> targets, DeckModel decks, bool standing = false, bool learned = false, bool dear = false, bool lends = false)
    {
        if (dear && Restraint.RemovesNothingYet(state, me, action) && state.Player(me).Hand.Count <= 7 && 2 * Restraint.Incoming(state, me) < state.Player(me).Life)
            return Likely * Expected(state, me, int.MaxValue, decks, learned);
        if (Reach(state, me, action, dear) is not { } reach || state.Player(me).Hand.Count > 7 || 2 * Restraint.Incoming(state, me) >= state.Player(me).Life)
            return 0;
        // The target chosen, or (it's chosen as the permanent arrives) the best there is.
        var aimed = targets is { Count: > 0 }
            ? targets.Select(x => x.Object is { } id ? state.Object(id) : null).ToList()
            : state.Battlefield.Where(x => x.Controller != me && Characteristics.Of(state, x) is { IsCreature: true } t && t.Toughness - x.Damage <= reach && !t.HasKeyword("Hexproof")).ToList();
        var worths = aimed.Where(x => x is { Zone: Core.Zone.Battlefield } && x.Controller != me && Characteristics.Of(state, x).IsCreature).Select(x => Worth(state, x, standing, learned) + (lends ? Standing.Lent(state, x) : 0)).ToList();
        if (worths.Count == 0 || targets is { Count: > 1 })
            return 0;
        var held = 1 + state.Player(me).Hand.Count(id => action is not CastSpell { Card: var cast } || cast != id ? state.Object(id) is { Card: var card } && Removes(card) : false);
        if (dear)
        {
            // (What may only go at some kinds of permanent waits for a creature of those: Cathartic Parting for an enchantment creature.)
            var card = Restraint.Arriving(state, action).Item2;
            var gained = Expected(state, me, reach, decks, learned, Kinds(card)) - worths.Max();
            // (An aura or a screen stays, and the evaluation counts it once more for itself, as it does any permanent: at its EvaluationTerms.OtherPermanent.)
            return gained <= 0 ? 0 : (reach == int.MaxValue && !Returns(card) ? Measured : Likely) * gained
                + (card.IsInstant || card.IsSorcery ? 0 : 0.36 * EvaluationTerms.OtherPermanent(card));
        }
        return Likely * Math.Max(0, Expected(state, me, reach, decks, learned) - worths.Max()) / held;
    }

    /// <summary>A creature's worth from now on: less what it did as it entered, and less while it's stunned or can neither attack nor block.</summary>
    /// <param name="standing">By <see cref="Standing.Share"/>, which knows a creature that stays tapped, and one that can't attack or block for now.</param>
    /// <param name="learned">With what the card is worth over its body (<see cref="Worths"/>).</param>
    public static double Worth(GameState state, GameObject creature, bool standing = false, bool learned = false)
    {
        var traits = Characteristics.Of(state, creature);
        if (traits.Cant("Attack") && traits.Cant("Block"))
            return 0.2;
        var worth = EvaluationTerms.CreatureValue(creature, traits) - 0.2 * traits.Abilities.OfType<TriggeredAbility>().Count(Arrival) + (learned ? Worths.Extra(creature, traits) : 0);
        if (standing)
            return worth * Standing.Share(state, creature, traits);
        return creature.CountersOf("stun") > 0 ? 0.6 * worth : worth;
    }

    static bool Arrival(TriggeredAbility ability) =>
        ability.Trigger is ObjectEvent { Subject: Self, Events: [var only] } && only == "EntersTheBattlefield";

    /// <summary>
    /// A good creature to expect of the opponent's: three quarters of the way up those of the decks it may be playing that this
    /// removal kills and that its lands could cast in two turns; and any it has out that isn't a creature yet (an impending
    /// Overlord).
    /// </summary>
    static double Expected(GameState state, PlayerId me, int reach, DeckModel decks, bool learned, IReadOnlyList<string> kinds = null)
    {
        double Printed(CardDefinition card) => Spending.Printed(card) + (learned ? Worths.Extra(card) : 0);
        var coming = state.Battlefield.Where(x => x.Controller != me && !x.FaceDown && x.Card is { IsCreature: true, Toughness: { } t } && t <= reach && !Characteristics.Of(state, x).IsCreature)
            .Select(x => Printed(x.Card)).DefaultIfEmpty(0).Max();
        if (decks is null || state.OpponentsOf(me).ToList() is not [var opponent, ..])
            return Math.Max(coming, Ordinary);
        var mana = state.Battlefield.Count(x => x.Controller == opponent && Characteristics.Of(state, x).Types.Contains("Land")) + 2;
        var weights = decks.Weights(DeckModel.Seen(state, me, opponent));
        var creatures = decks.Decks.SelectMany((deck, i) => weights[i] < 0.01 ? [] : deck.Cards
                .Where(c => c is { IsCreature: true, Toughness: { } t } && t <= reach && c.ManaCost.ManaValue <= mana && (kinds is null || kinds.Any(c.Types.Contains))).Select(c => (Worth: Printed(c), Weight: weights[i])))
            .OrderBy(x => x.Worth).ToList();
        var rest = 0.75 * creatures.Sum(x => x.Weight);
        foreach (var (worth, weight) in creatures)
            if ((rest -= weight) <= 0)
                return Math.Max(coming, worth);
        return coming;
    }

    static readonly ConditionalWeakTable<CardDefinition, StrongBox<double>> _printed = new();

    /// <summary>A creature card's worth once out, by its printed power, toughness, commonest keywords and abilities (as <see cref="EvaluationTerms.CreatureValue"/> has it).</summary>
    public static double Printed(CardDefinition card) => _printed.GetValue(card, c =>
    {
        var power = Math.Max(0, c.Power ?? 0);
        var worth = 0.4 + 0.3 * power + 0.2 * Math.Max(0, c.Toughness ?? 0) + Math.Min(1, 0.2 * c.Abilities.Count(a => a is ActivatedAbility or StaticAbility || a is TriggeredAbility t && !Arrival(t)));
        bool Has(string keyword) => c.Keywords.Contains(keyword);
        return new StrongBox<double>(worth + (Has("Flying") ? 0.15 * power + 0.2 : 0) + (Has("Lifelink") ? 0.15 * power : 0) + (Has("Deathtouch") ? 0.5 : 0) + (Has("Trample") ? 0.05 * power : 0)
            - (Has("Defender") ? 0.25 * power : 0));
    }).Value;

    /// <summary>The most toughness the action removes through, when all it's for is to remove one permanent for good; null otherwise.</summary>
    static int? Reach(GameState state, PlayerId me, LegalAction action, bool dear)
    {
        var (id, face) = Restraint.Arriving(state, action);
        if (face is null || face.IsCreature || face.IsLand)
            return null;
        if (face.IsInstant || face.IsSorcery)
            return Removes(face) || dear && Returns(face) || dear && Shuffles(face) ? CardRoles.Reach(face) : null;
        if (!Restraint.OnlyRemoves(state, me, action))
            return null;
        return state.Object(id) is { Card.IsAura: true } ? int.MaxValue : Restraint.Arrivals(face).Max(x => CardRoles.Reach(x));
    }

    /// <summary>"The owner of target … shuffles it into their library."</summary>
    static bool Shuffles(CardDefinition card) => Owned(card).Any(x => x.Effect is ShuffleInto { Cards: Reference });

    /// <summary>"Target permanent's owner puts it on the top or bottom of their library": gone for a draw at the least.</summary>
    static bool Returns(CardDefinition card) => Owned(card).Any(x => x.Effect is ChangeZone { To.Zone: "Library" });

    static IEnumerable<PlayerDoes> Owned(CardDefinition card) => card.Abilities.OfType<SpellAbility>().Select(x => x.Effect).OfType<PlayerDoes>()
        .Where(x => x.Player is PlayerSelector { Kind: PlayerKind.OwnerOf, Of: ObjectSelector { Quantifier: Quantifier.Target } });

    /// <summary>The card types a spell's target must have one of, where creature isn't among them; null for any.</summary>
    static IReadOnlyList<string> Kinds(CardDefinition card) =>
        card.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().FirstOrDefault(x => x.Quantifier == Quantifier.Target)?.Filter?.Kinds?.Select(x => x.Value).ToList() is { Count: > 0 } kinds
            && kinds.All(x => x is "Artifact" or "Enchantment") ? kinds : null;

    static readonly ConditionalWeakTable<CardDefinition, StrongBox<bool>> _removes = new();

    /// <summary>Whether a card is an instant or sorcery that removes a target for good (not to its owner's hand), an aura that holds one down, or a permanent that removes one as it enters.</summary>
    static bool Removes(CardDefinition card) => _removes.GetValue(card, c => new StrongBox<bool>(
        c.IsInstant || c.IsSorcery
            ? CardRoles.Of(c) == Role.Removal && !c.Abilities.OfType<SpellAbility>().SelectMany(NodeWalker.Nodes).Any(n => n is ChangeZone { To.Zone: "Hand" } or GainControl)
            : !c.IsCreature && !c.IsLand && (c.IsAura
                ? c.Abilities.SelectMany(NodeWalker.Nodes).Any(n => n is LoseAllAbilities or DoesntUntap or CombatRestriction)
                : Restraint.Arrivals(c).Any(t => NodeWalker.Nodes(t.Effect).Any(n => n is Destroy or Exile or DealDamage))))).Value;
}
