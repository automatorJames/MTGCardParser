using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// Which land to play, or to find, where the mana of later turns decides and rollouts can't see it: over their turn or two two lands
/// score alike, and a third Island went down with a Swamp, Osseous Sticktwister and Murder in hand (36% against 43%). A land is worth
/// what it does for the spells in hand, the soonest cast most, with every symbol counted ({W}{W}{B}{B} wants a second Plains, which "makes
/// white already" didn't say), and one that enters tapped is best played when there's nothing to do with its mana this turn.
/// </summary>
static class LandChoice
{
    /// <summary>How good each land is to play or find now. About 1 is a spell of this coming turn that can be paid.</summary>
    /// <param name="together">Also what lets two spells be paid for in one turn.</param>
    /// <param name="unused">This turn's mana counts for nothing with a spell that has nothing to do yet (<see cref="Waits"/>).</param>
    public static Func<CardDefinition, double> Scorer(GameState state, PlayerId me, bool together = false, bool unused = false)
    {
        var sources = new Dictionary<Color, int>();
        var (lands, untapped) = (0, 0);
        foreach (var obj in state.Battlefield.Where(x => x.Controller == me && !x.PhasedOut))
        {
            if (Characteristics.Of(state, obj) is not { } traits || !traits.Types.Contains("Land"))
                continue;
            lands++;
            untapped += obj.Tapped ? 0 : 1;
            foreach (var color in HeuristicAgent.LandColors(obj.Card).Colors.Distinct())
                sources[color] = sources.GetValueOrDefault(color) + 1;
        }
        var spells = state.Player(me).Hand.Select(state.Object).Where(x => x is { Card.IsLand: false }).Select(x => Costs(x.Card).ToList()).ToList();
        var waiting = !unused ? [] : state.Player(me).Hand.Select(state.Object).Where(x => x is { Card.IsLand: false }).Select((x, i) => (x.Card, i)).Where(x => Waits(state, me, x.Card, untapped + 1)).Select(x => x.i).ToHashSet();
        // (A room's other door is a thing to pay for as well.)
        spells.AddRange(state.Battlefield.Where(x => x.Controller == me).SelectMany(x => Game.LockedDoors(x)).Select(x => new List<ManaCost> { x.Face.ManaCost }));
        var basics = new Lazy<Color[]>(() => state.Player(me).Library.Select(state.Object).Where(x => x is { Card.IsLand: true } && x.Card.Supertypes.Contains("Basic"))
            .SelectMany(x => HeuristicAgent.LandColors(x.Card).Colors).Distinct().ToArray());
        int Missing(ManaCost cost, Color[] with)
        {
            int Have(Color c) => sources.GetValueOrDefault(c);
            var missing = cost.Colored.Sum(x => Math.Max(0, x.Value - Have(x.Key))) + cost.Hybrid.Count(h => !h.Any(c => Have(c) > 0));
            return missing > 0 && (with.Any(c => cost.Colored.GetValueOrDefault(c) > Have(c)) || cost.Hybrid.Any(h => !h.Any(c => Have(c) > 0) && h.Any(with.Contains))) ? missing - 1 : missing;
        }
        // Two of the spells in one turn, their symbols together: with a Forest and two Islands down, Unable to Scream ({U}) and Twist Reality ({1}{U}{U}) want a third Island,
        // though each can be paid without it.
        var pairs = !together ? [] : spells.SelectMany((x, i) => spells.Skip(i + 1).Select(y => x.SelectMany(a => y.Select(b => (a, b))).MinBy(p => p.a.ManaValue + p.b.ManaValue))).ToList();
        bool Together((ManaCost a, ManaCost b) p, Color[] with) =>
            p.a.Colored.Keys.Union(p.b.Colored.Keys).All(c => p.a.Colored.GetValueOrDefault(c) + p.b.Colored.GetValueOrDefault(c) <= sources.GetValueOrDefault(c) + (with.Contains(c) ? 1 : 0))
            && p.a.Hybrid.Concat(p.b.Hybrid).All(h => h.Any(c => sources.GetValueOrDefault(c) > 0 || with.Contains(c)));
        return land =>
        {
            var finds = Finds(land);
            var makes = finds ? basics.Value : HeuristicAgent.LandColors(land).Colors.Concat(HeuristicAgent.FetchColors(land)).Distinct().ToArray();
            var worth = spells.Sum(costs => costs.Max(cost => (Missing(cost, []) - Missing(cost, makes)) / (1.0 + Math.Max(0, cost.ManaValue - lands - 1))));
            worth += pairs.Where(p => !Together(p, []) && Together(p, makes)).Sum(p => 0.2 / (1.0 + Math.Max(0, p.a.ManaValue + p.b.ManaValue - lands - 1)));
            // More of what's rarest, and more colours, when nothing in hand says which.
            worth += 0.05 * makes.Count(c => spells.Any(costs => costs.Any(x => x.Colored.ContainsKey(c)))) + (makes.Length > 0 ? 0.02 / (1 + makes.Min(c => sources.GetValueOrDefault(c))) : 0);
            // This turn: what its mana would pay for, or else a turn on which entering tapped costs nothing.
            if (finds || EntersTapped(state, me, land))
                return worth + 0.4;
            var castable = spells.Where((_, i) => !waiting.Contains(i)).SelectMany(costs => costs.Where(x => x.ManaValue <= untapped + 1 && Missing(x, makes) == 0).Select(x => (x.ManaValue, New: x.ManaValue > untapped || Missing(x, []) > 0)).Take(1)).ToList();
            return worth + (castable.Any(x => x.New) || castable.Sum(x => x.ManaValue) > untapped ? 1.5 : 0);
        };
    }

    /// <summary>
    /// Whether the spell has nothing to do this turn: a trick for a creature with none on its side and none to be cast beside it, or a sorcery that harms a creature with none across. Jump Scare
    /// was castable off the Plains on the first turn, so the Plains went down and Raucous Carnival, which enters tapped, stayed in hand for a turn that wanted its mana.
    /// </summary>
    static bool Waits(GameState state, PlayerId me, CardDefinition card, int mana)
    {
        bool Creature(bool mine) => state.Battlefield.Any(x => x.Controller == me == mine && Characteristics.Of(state, x).IsCreature);
        return CardRoles.Of(card) switch
        {
            Role.Trick => !Creature(true) && !state.Player(me).Hand.Select(state.Object).Any(x => x is { Card.IsCreature: true } && x.Card.ManaCost.ManaValue + card.ManaCost.ManaValue <= mana),
            Role.Removal => !card.IsInstant && !card.Keywords.Contains("Flash") && !CardRoles.Burns(card) && !Creature(false),
            _ => false,
        };
    }

    /// <summary>What a card in hand can be cast for: its cost, its other face's or door's, and its impending cost.</summary>
    static IEnumerable<ManaCost> Costs(CardDefinition card)
    {
        yield return card.ManaCost;
        if (card.Back is { IsLand: false } back && back.ManaCost.ManaValue > 0)
            yield return back.ManaCost;
        foreach (var impending in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Where(x => x.Keyword == "Impending").Select(x => x.Cost).OfType<PayMana>())
            yield return ManaCost.Parse(string.Concat(impending.Symbols));
    }

    /// <summary>Whether the land is there to be given up for a basic land that enters tapped (Terramorphic Expanse).</summary>
    static bool Finds(CardDefinition land) => !HeuristicAgent.LandColors(land).MakesMana
        && land.Abilities.OfType<ActivatedAbility>().Any(a => a.Costs.Any(c => c is ActionCost { Action: Sacrifice { Objects: Self } }) && a.Effect is SearchLibrary);

    /// <summary>Whether it would enter tapped as things stand ("unless a player has 13 or less life").</summary>
    public static bool EntersTapped(GameState state, PlayerId me, CardDefinition land) => land.Abilities.OfType<ReplacementAbility>().Any(a =>
        a.Effect is EntersBattlefield { Objects: Self, NextTime: false } enters && enters.States?.Contains("Tapped") == true
        && (enters.If is null || Conditions.Evaluate(enters.If, EffectContext.Snapshot(state, me, null)) != false));

    /// <summary>
    /// Whether the land does nothing but make mana, or fetch a land that does: which of such lands is played is for <see cref="Scorer"/>
    /// to say. (Not a creature land, nor one with an ability of its own.)
    /// </summary>
    public static bool Plain(CardDefinition land) => land.IsLand && land.Back is null && (Finds(land) || HeuristicAgent.LandColors(land).MakesMana)
        && land.Abilities.All(a => a is ReplacementAbility { Effect: EntersBattlefield } || a is ActivatedAbility { Effect: AddMana } || Finds(land));
}
