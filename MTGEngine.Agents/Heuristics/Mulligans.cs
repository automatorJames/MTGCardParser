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
        // A Bazaar with a dredger in hand is the engine for the next draw.
        if (KeepBazaarHand(state, question.Player))
            return true;
        var taken = Taken(question.Prompt);
        var kept = hand.Count - taken;
        if (kept <= 5)
            return true;
        // A modal double-faced card with a land back face (Sea Gate Restoration // Sea Gate, Reborn) can be played as that land.
        var landFaces = hand.Select(x => x.Card.IsLand ? x.Card : LandBack(x.Card)).Where(x => x is not null).ToList();
        // (Lands in play already, where a game begins with some, count as the hand's; but one must be in hand.)
        var ahead = state.Battlefield.Where(x => x.Controller == question.Player && x.Card.IsLand).Select(x => x.Card).ToList();
        var lands = landFaces.Count == 0 ? 0 : landFaces.Count + ahead.Count;
        // Lands beyond what the kept hand can hold go to the bottom, so count them as they'll be.
        var have = new HashSet<Color>();
        foreach (var land in landFaces.Concat(ahead))
            have.UnionWith(HeuristicAgent.LandColors(land).Colors.Concat(HeuristicAgent.FetchColors(land)));
        bool Payable(ManaCost cost) => !colors || cost.Colored.Keys.All(have.Contains) && cost.Hybrid.All(h => h.Any(have.Contains));
        var cheap = hand.Count(x => !x.Card.IsLand && LandBack(x.Card) is null && x.Card.ManaCost.ManaValue <= Math.Max(2, lands) && Payable(x.Card.ManaCost));
        // Seven cards are seen either way (London): with a mulligan taken, an extra land can go to the bottom.
        return lands >= 2 && lands <= 5 + ahead.Count && (kept < 7 || cheap > 0);
    }

    /// <summary>
    /// The cards to put on the bottom: lands while there are more than half the kept hand, then the costliest spells. Of
    /// the lands, one of a colour in surplus goes (or one making no colour the spells need), never the only source of a
    /// colour a spell needs: the rarest needed colour's sources are kept first. Of the spells, those the kept lands can't
    /// pay the colours of go before the costliest.
    /// </summary>
    public static IEnumerable<TargetRef> Bottom(GameState state, ChooseTargets choice)
    {
        // A modal double-faced card with a land back face counts as that land (Search bottomed Turntimber Symbiosis, a mana
        // value 7 sorcery on its front, from a two-land hand and was stuck on one land).
        var cards = choice.Candidates.Where(x => x.Object is { } id && state.Object(id) is not null)
            .Select(x => (Target: x, Card: state.Object(x.Object.Value).Card is var c && LandBack(c) is { } land ? land : c)).ToList();
        var bottom = new List<TargetRef>();
        static IEnumerable<Color> Makes(CardDefinition land) => HeuristicAgent.LandColors(land).Colors.Concat(HeuristicAgent.FetchColors(land)).Distinct();
        for (var i = 0; i < choice.Max; i++)
        {
            var left = cards.Where(x => !bottom.Contains(x.Target)).ToList();
            var keptSize = cards.Count - choice.Max;
            var lands = left.Count(x => x.Card.IsLand);
            // Lands are kept at about three in seven of the final hand, at least two; three of five with a spell that asks for a third
            // (Twist Reality and Kaito, Bane of Nightmares kept with an Island and a Swamp, the second Island on the bottom).
            var wantLands = Math.Max(keptSize == 5 && left.Any(x => !x.Card.IsLand && x.Card.ManaCost.ManaValue >= 3) ? 3 : 2, (int)Math.Round(keptSize * 3 / 7.0));
            // The coloured mana the spells left ask for, and how many of the lands left make each colour.
            var need = new Dictionary<Color, int>();
            foreach (var spell in left.Where(x => !x.Card.IsLand))
            {
                foreach (var (color, count) in spell.Card.ManaCost.Colored)
                    need[color] = need.GetValueOrDefault(color) + count;
                foreach (var hybrid in spell.Card.ManaCost.Hybrid)
                    foreach (var color in hybrid)
                        need[color] = need.GetValueOrDefault(color) + 1;
            }
            var sources = new Dictionary<Color, int>();
            foreach (var land in left.Where(x => x.Card.IsLand))
                foreach (var color in Makes(land.Card))
                    sources[color] = sources.GetValueOrDefault(color) + 1;
            // How much the hand would miss the land: the only source of a needed colour most, else each needed colour's
            // demand over its sources (a colour asked for twice with three sources is in surplus).
            double Missed(CardDefinition land) => Makes(land).Where(need.ContainsKey)
                .Sum(c => sources.GetValueOrDefault(c) <= 1 ? 1000.0 : (double)need[c] / sources[c]);
            bool Payable(CardDefinition spell) =>
                spell.ManaCost.Colored.Keys.All(sources.ContainsKey) && spell.ManaCost.Hybrid.All(h => h.Any(sources.ContainsKey));
            var next = lands > wantLands || left.All(x => x.Card.IsLand)
                ? left.Where(x => x.Card.IsLand).OrderBy(x => Missed(x.Card)).ThenBy(x => HeuristicAgent.LandColors(x.Card).MakesMana ? 0 : 1).First()
                : left.Where(x => !x.Card.IsLand).OrderBy(x => Payable(x.Card) ? 1 : 0).ThenByDescending(x => x.Card.ManaCost.ManaValue).First();
            bottom.Add(next.Target);
        }
        return bottom;
    }

    /// <summary>The land back face of a modal double-faced card, if it has one.</summary>
    internal static CardDefinition LandBack(CardDefinition card) => card.Layout == CardLayout.Modal && card.Back is { IsLand: true } back ? back : null;

    /// <summary>Whether the hand already has Bazaar and a dredger.</summary>
    internal static bool KeepBazaarHand(GameState state, PlayerId player)
    {
        var hand = state.Player(player).Hand.Select(state.Object).Where(x => x is not null).ToList();
        return hand.Any(x => x.Card.Name == "Bazaar of Baghdad") && hand.Any(x => x.Card.Keywords.Contains("Dredge"));
    }

    /// <summary>Mulligans taken so far, from the prompt: "… (mulligans taken: 2)", nothing when none.</summary>
    static int Taken(string prompt) =>
        System.Text.RegularExpressions.Regex.Match(prompt, @"mulligans taken: (\d+)") is { Success: true } match ? int.Parse(match.Groups[1].Value) : 0;
}
