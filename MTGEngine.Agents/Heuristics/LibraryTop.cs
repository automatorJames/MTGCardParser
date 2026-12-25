using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// The cards it looks at on top of its own library: which a scry or a surveil sends away, and which of two manifest dread turns into
/// the 2/2, the other going to the graveyard. No search weighs these; the simple player answers for every bot.
/// </summary>
static class LibraryTop
{
    /// <summary>
    /// What goes away. A land while it has lands enough for what it holds (and at least five), and kept while short of them
    /// (Preordain's scry bottomed both lands with two in play, and it stayed on three). A spell it couldn't cast for a while with fewer
    /// than four lands; and with no land in hand or kept on top, any it can't cast with those in play while one it holds waits for a
    /// land already (a fourth four-drop left on top of the library, twice, with three lands and three four-drops in hand).
    /// Of a surveil, what does more in the graveyard too (<see cref="Buried"/>).
    /// </summary>
    public static List<TargetRef> Away(GameState state, ChooseTargets look)
    {
        var me = look.Player;
        var hand = state.Player(me).Hand.Select(state.Object).Where(x => x is not null).Select(x => x.Card).ToList();
        var inPlay = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        var lands = inPlay + hand.Count(x => x.IsLand);
        var wanted = Math.Max(5, hand.Where(x => !x.IsLand).Select(x => x.ManaCost.ManaValue).DefaultIfEmpty(0).Max());
        var graveyard = look.Prompt.StartsWith("Surveil", StringComparison.Ordinal);
        var away = new List<TargetRef>();
        var spells = new List<(TargetRef Target, CardDefinition Card)>();
        foreach (var target in look.Candidates)
        {
            var card = state.Object(target.Object.Value).Card;
            if (!card.IsLand)
                spells.Add((target, card));
            else if (lands >= wanted || graveyard && lands >= 4 && Buried(state, me, card, lands))
                away.Add(target);
            else
                lands++;
        }
        var waiting = lands == inPlay && hand.Any(x => !x.IsLand && Least(x) > lands);
        foreach (var (target, card) in spells)
            if (!(card.IsCreature && HeuristicAgent.CheatsCreaturesIn(state, me))
                && (Least(card) is var cost && (lands < 4 && cost > lands + 2 || waiting && cost > lands) || graveyard && Buried(state, me, card, lands)))
                away.Add(target);
        return away;
    }

    /// <summary>
    /// What a player short of lands sends away: with two or fewer, those in hand and on top counted, and two spells or more in hand that wait for a land (too dear, or of a colour not there), every
    /// spell on top but one that finds cards and can be cast. Null where that isn't so. On two Forests, with five black cards in hand and no land, Monstrous Emergence was kept on top, for it could be cast.
    /// </summary>
    public static List<TargetRef> Digging(GameState state, ChooseTargets look)
    {
        if (look.Prompt is not ("Scry: cards to put on the bottom" or "Surveil: cards to put into your graveyard") || look.Min > 0)
            return null;
        var me = look.Player;
        var top = look.Candidates.Select(x => (Target: x, x.Object is { } id && state.Object(id) is { } shown && shown.Owner == me ? shown.Card : null)).ToList();
        if (top.Any(x => x.Item2 is null))
            return null;
        var hand = state.Player(me).Hand.Select(state.Object).Where(x => x is not null).Select(x => x.Card).ToList();
        var lands = state.Battlefield.Where(x => x.Controller == me && !x.FaceDown).Select(x => x.Card).Concat(hand).Concat(top.Select(x => x.Item2)).Where(x => x.IsLand).Select(x => HeuristicAgent.LandColors(x).Colors).ToList();
        if (lands.Count > 2)
            return null;
        bool Castable(CardDefinition card) => Least(card) <= lands.Count
            && card.ManaCost.Colored.All(x => lands.Count(l => l.Contains(x.Key)) >= x.Value) && card.ManaCost.Hybrid.All(h => lands.Any(l => h.Any(l.Contains)));
        if (hand.Count(x => !x.IsLand && !Castable(x)) < 2)
            return null;
        var away = top.Where(x => !x.Item2.IsLand && !(CardRoles.Of(x.Item2) == Role.CardFlow && Castable(x.Item2))).Select(x => x.Target).ToList();
        return away.Count == 0 ? null : away;
    }

    /// <summary>
    /// How good a card is to manifest, of the two manifest dread shows: a creature it could turn up before long best, for a land or
    /// another spell stays a 2/2 for good; then what does least in the graveyard.
    /// </summary>
    public static double Manifested(GameState state, PlayerId me, CardDefinition card)
    {
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand) + state.Player(me).Hand.Count(x => state.Object(x) is { Card.IsLand: true });
        var cost = card.ManaCost.ManaValue;
        return (!card.IsCreature ? 1 : cost <= lands + 3 ? 2 + 0.1 * cost : 1.5 - 0.01 * cost)
            // (Nothing between them: the land while it has few, and else the costlier.)
            + 0.01 * (card.IsLand ? lands < 5 ? 1.5 : 0.2 : 1 + 0.1 * cost)
            - (Returned(state, me, card, lands) ? 1 : 0) - (Delirious(state, me, false) && Types(state, me) is { Count: < 4 } there && card.Types.Any(x => !there.Contains(x)) ? 0.3 : 0);
    }

    /// <summary>
    /// Whether the card does more in its player's graveyard than drawn: a creature it can't cast soon that a spell in its hand would
    /// return to the battlefield; a land of a new card type while it plays for delirium with lands enough; and the card that brings the
    /// fourth type for something it has in play, when it holds another it can cast.
    /// </summary>
    static bool Buried(GameState state, PlayerId me, CardDefinition card, int lands)
    {
        if (Returned(state, me, card, lands))
            return true;
        if (!Delirious(state, me, false) || Types(state, me) is not { Count: < 4 } there || card.Types.Count(x => !there.Contains(x)) is not (> 0 and var more))
            return false;
        return card.IsLand || there.Count + more >= 4 && Delirious(state, me, true) && state.Player(me).Hand.Any(x => state.Object(x) is { Card: { IsLand: false } held } && Least(held) <= lands);
    }

    /// <summary>How much its player would miss a card exiled from their graveyard: 10 what a spell in hand would return, or one of four card types and fewer of its kind while it plays for delirium; less for a land than for a spell.</summary>
    public static double MissedInGraveyard(GameState state, PlayerId me, GameObject buried)
    {
        var others = state.Player(me).Graveyard.Where(x => x != buried.Id).Select(state.Object).Where(x => x is not null).SelectMany(x => x.Card.Types).ToHashSet();
        return Delirious(state, me, false) && !buried.Card.Types.All(others.Contains)
            || buried.Card.IsCreature && state.Player(me).Hand.Any(x => state.Object(x) is { } held && CardRoles.Reanimates(held.Card)) ? 10
            : buried.Card.IsLand ? 0 : 1 + 0.1 * buried.Card.ManaCost.ManaValue;
    }

    static bool Returned(GameState state, PlayerId me, CardDefinition card, int lands) =>
        card.IsCreature && card.ManaCost.ManaValue > lands + 1 && state.Player(me).Hand.Any(x => state.Object(x) is { } held && CardRoles.Reanimates(held.Card));

    /// <summary>Whether it plays for delirium: something in play, or in its hand too, asks for it.</summary>
    static bool Delirious(GameState state, PlayerId me, bool inPlay) =>
        state.Battlefield.Where(x => x.Controller == me && !x.FaceDown).Concat(inPlay ? [] : state.Player(me).Hand.Select(state.Object).OfType<GameObject>()).Any(x => CardRoles.CountsCardTypes(x.Card));

    static HashSet<string> Types(GameState state, PlayerId me) =>
        state.Player(me).Graveyard.Select(state.Object).Where(x => x is not null).SelectMany(x => x.Card.Types).ToHashSet();

    // Costs a card is cast, or used, for from the hand instead of its own.
    static readonly HashSet<string> _fromHand = ["Impending", "Cycling", "Typecycling", "Morph", "Megamorph", "Disguise", "Evoke", "Warp", "Dash", "Blitz", "Foretell", "Suspend", "Plot", "Spectacle", "Prowl", "Reinforce", "Channel", "Mutate", "Sneak"];
    static readonly HashSet<string> _forLess = ["Convoke", "Affinity", "Improvise", "Delve", "Emerge", "Undaunted", "Assist"];

    /// <summary>The least mana the card does something for from its hand: its cost, its other half's, an impending or a landcycling cost; nothing where it may cost less by what there is in play.</summary>
    static int Least(CardDefinition card)
    {
        var least = card.ManaCost.ManaValue;
        if (card.BackCastableFromHand && card.Back is { } back)
            least = Math.Min(least, back.IsLand ? 0 : back.ManaCost.ManaValue);
        foreach (var keyword in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords))
            if (_forLess.Contains(keyword.Keyword))
                return 0;
            else if (_fromHand.Contains(keyword.Keyword))
                least = Math.Min(least, keyword.Keyword is "Morph" or "Megamorph" or "Disguise" ? 3 : keyword.Keyword == "Foretell" ? 2
                    : keyword.Cost is PayMana paid ? ManaCost.Parse(string.Concat(paid.Symbols)).ManaValue : least);
        return card.Abilities.SelectMany(NodeWalker.Nodes).Any(x => x is CostModification { Spells: Self } or AlternativeCost { Spells: Self }) ? 0 : least;
    }
}
