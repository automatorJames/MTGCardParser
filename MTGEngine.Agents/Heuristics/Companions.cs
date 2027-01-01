using MTGEngine.Core;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// The bot's companion (702.139): revealed before the game when its deck can cast it, and fetched for {3} where it would otherwise pass in its second main phase.
/// The search doesn't weigh it: a few rollouts see three mana spent and the board as it was.
/// </summary>
public static class Companions
{
    /// <summary>Which companion to reveal: the cheapest one the deck's lands make the colors of; none when there is none of those.</summary>
    public static IEnumerable<TargetRef> Reveal(GameState state, ChooseTargets asked)
    {
        var colors = state.Player(asked.Player).Library.Select(x => state.Object(x).Card).Where(x => x.IsLand).SelectMany(x => HeuristicAgent.LandColors(x).Colors.Concat(HeuristicAgent.FetchColors(x))).ToHashSet();
        return asked.Candidates.Where(x => state.Object(x.Object.Value).Card.ManaCost is var cost && cost.Colored.Keys.All(colors.Contains) && cost.Hybrid.All(h => h.Any(colors.Contains)))
            .OrderBy(x => state.Object(x.Object.Value).Card.ManaCost.ManaValue).Take(1);
    }

    /// <summary><paramref name="answer"/>, or the companion fetched where that is to pass with nothing better to do with the mana.</summary>
    public static DecisionResponse RatherThanPass(GameState state, Decision decision, DecisionResponse answer) =>
        state.Outside is not null && state.Step == Step.Main2 && decision is ChooseAction { Paying: null } action && action.Options.ElementAtOrDefault(answer.Index) is PassPriority
        && action.Options.FindIndex(x => x is TakeCompanion) is >= 0 and var fetch && !Keeps(state, action.Player) ? DecisionResponse.Choose(fetch) : answer;

    /// <summary>A full hand would only discard, and mana held for a trick it could cast now and not after is held for that.</summary>
    static bool Keeps(GameState state, PlayerId me)
    {
        var hand = state.Player(me).Hand;
        var mana = Restraint.ManaAvailable(state, me);
        return hand.Count >= 7 || hand.Select(state.Object).Any(x => (x.Card.IsInstant || x.Card.Keywords.Contains("Flash")) && x.ManaValue <= mana && x.ManaValue > mana - Game.CompanionFee.ManaValue);
    }
}
