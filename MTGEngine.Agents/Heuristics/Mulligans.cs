using MTGEngine.Core;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// Opening hands by the usual rules of thumb: a seven-card hand is kept with two to five lands and a spell it can cast
/// early, a six with two to five lands (one can go to the bottom), anything smaller as it comes; after mulligans, what goes to the bottom keeps the hand
/// near three lands in seven, sending away the costliest spells or the extra lands.
/// </summary>
public static class Mulligans
{
    /// <summary>
    /// Whether to keep the player's hand, asked with <see cref="Game.KeepPrompt"/> (which says the mulligans taken). With
    /// <paramref name="colors"/>, the early spell has to be one the hand's lands can pay the colours of (a fetch land
    /// counting the basic types it finds): two Islands and only green spells is a mulligan.
    /// </summary>
    public static bool Keep(GameState state, YesNo question, bool colors = false)
    {
        var hand = state.Player(question.Player).Hand.Select(state.Object).Where(x => x is not null).ToList();
        var taken = Taken(question.Prompt);
        var kept = hand.Count - taken;
        if (kept <= 5)
            return true;
        var lands = hand.Count(x => x.Card.IsLand);
        // Lands beyond what the kept hand can hold go to the bottom, so count them as they'll be.
        var have = new HashSet<Color>();
        foreach (var land in hand.Where(x => x.Card.IsLand))
            have.UnionWith(HeuristicAgent.LandColors(land.Card).Colors.Concat(HeuristicAgent.FetchColors(land.Card)));
        bool Payable(ManaCost cost) => !colors || cost.Colored.Keys.All(have.Contains) && cost.Hybrid.All(h => h.Any(have.Contains));
        var cheap = hand.Count(x => !x.Card.IsLand && x.Card.ManaCost.ManaValue <= Math.Max(2, lands) && Payable(x.Card.ManaCost));
        // Seven cards are seen either way (London): with a mulligan taken, an extra land can go to the bottom.
        return lands is >= 2 and <= 5 && (kept < 7 || cheap > 0);
    }

    /// <summary>The cards to put on the bottom: lands while there are more than half the kept hand, then the costliest spells.</summary>
    public static IEnumerable<TargetRef> Bottom(GameState state, ChooseTargets choice)
    {
        var cards = choice.Candidates.Where(x => x.Object is { } id && state.Object(id) is not null)
            .Select(x => (Target: x, Card: state.Object(x.Object.Value).Card)).ToList();
        var bottom = new List<TargetRef>();
        for (var i = 0; i < choice.Max; i++)
        {
            var left = cards.Where(x => !bottom.Contains(x.Target)).ToList();
            var keptSize = cards.Count - choice.Max;
            var lands = left.Count(x => x.Card.IsLand);
            // Lands are kept at about three in seven of the final hand, at least two.
            var wantLands = Math.Max(2, (int)Math.Round(keptSize * 3 / 7.0));
            var next = lands > wantLands || left.All(x => x.Card.IsLand)
                ? left.Where(x => x.Card.IsLand).First()
                : left.Where(x => !x.Card.IsLand).OrderByDescending(x => x.Card.ManaCost.ManaValue).First();
            bottom.Add(next.Target);
        }
        return bottom;
    }

    /// <summary>Mulligans taken so far, from the prompt: "… (mulligans taken: 2)", nothing when none.</summary>
    static int Taken(string prompt) =>
        System.Text.RegularExpressions.Regex.Match(prompt, @"mulligans taken: (\d+)") is { Success: true } match ? int.Parse(match.Groups[1].Value) : 0;
}
