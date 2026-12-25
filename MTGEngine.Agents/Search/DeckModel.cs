using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// A guess at what an opponent is playing, from the decklists the bot knows (a format's net decks) and the cards it has
/// seen them play or reveal. Each list is weighted by its prior (an equal share for each archetype, split among its lists)
/// times the chance it would have produced the cards seen: drawing those cards from the list, one at a time. A card seen
/// more often than a list has it, or that the list doesn't have, counts as <see cref="UnlistedCopies"/> copies, so a changed
/// list or a home brew still fits the nearest archetype rather than none.
/// <para>
/// <see cref="Deal"/> fills an opponent's unseen cards for a redeal (<see cref="HiddenInformation.Redeal"/>): it draws a list
/// by weight, takes out the cards already seen, and deals the rest at random into the unseen slots.
/// </para>
/// </summary>
public sealed class DeckModel
{
    readonly IReadOnlyList<Deck> _decks;
    readonly double[] _logPrior;
    readonly Dictionary<string, int>[] _counts;

    public DeckModel(IReadOnlyList<Deck> decks)
    {
        _decks = decks;
        var perArchetype = decks.GroupBy(x => x.PlayerName).ToDictionary(x => x.Key, x => x.Count());
        _logPrior = decks.Select(x => -Math.Log(perArchetype[x.PlayerName])).ToArray();
        _counts = decks.Select(x => x.Cards.GroupBy(c => c.Name).ToDictionary(c => c.Key, c => c.Count())).ToArray();
    }

    /// <summary>How many copies a card a list doesn't have counts as.</summary>
    public double UnlistedCopies { get; init; } = 0.05;

    public IReadOnlyList<Deck> Decks => _decks;

    /// <summary>The cards of <paramref name="opponent"/>'s that <paramref name="viewer"/> has seen, by name: in public zones (not face down), and hidden ones the viewer knows.</summary>
    public static Dictionary<string, int> Seen(GameState state, PlayerId viewer, PlayerId opponent)
    {
        var seen = new Dictionary<string, int>();
        foreach (var obj in state.Objects.Values)
        {
            if (obj.Owner != opponent || obj.IsToken || obj.FaceDown || obj.Zone == Zone.Command && obj.Chosen(Game.OfTheHouse) is not null)
                continue;
            if (obj.Zone is Zone.Hand or Zone.Library && !obj.IsKnownTo(viewer))
                continue;
            var name = (obj.FrontFace ?? obj.OriginalCard ?? obj.Card).Name;
            seen[name] = seen.GetValueOrDefault(name) + 1;
        }
        return seen;
    }

    /// <summary>Each list's weight given the cards seen, summing to 1.</summary>
    public double[] Weights(IReadOnlyDictionary<string, int> seen)
    {
        var log = new double[_decks.Count];
        for (var d = 0; d < _decks.Count; d++)
        {
            var size = _decks[d].Cards.Count;
            var drawn = 0;
            var value = _logPrior[d];
            foreach (var (name, times) in seen)
            {
                var copies = _counts[d].GetValueOrDefault(name);
                for (var i = 0; i < times; i++)
                {
                    value += Math.Log(Math.Max(copies - i, UnlistedCopies)) - Math.Log(Math.Max(size - drawn, 1));
                    drawn++;
                }
            }
            log[d] = value;
        }
        var max = log.Max();
        var weights = log.Select(x => Math.Exp(x - max)).ToArray();
        var total = weights.Sum();
        return weights.Select(x => x / total).ToArray();
    }

    /// <summary>The archetypes' weights given what <paramref name="viewer"/> has seen of <paramref name="opponent"/>'s cards, most likely first.</summary>
    public IReadOnlyList<(string Archetype, double Weight)> Archetypes(GameState state, PlayerId viewer, PlayerId opponent)
    {
        var weights = Weights(Seen(state, viewer, opponent));
        return _decks.Select((x, i) => (x.PlayerName, weights[i])).GroupBy(x => x.PlayerName)
            .Select(x => (x.Key, x.Sum(y => y.Item2))).OrderByDescending(x => x.Item2).ToList();
    }

    /// <summary>Cards for <paramref name="count"/> unseen slots of <paramref name="opponent"/>'s: a list drawn by weight, less the cards seen, dealt at random (repeating the list's cards if it runs short).</summary>
    public IReadOnlyList<CardDefinition> Deal(GameState state, PlayerId viewer, PlayerId opponent, int count, Random rng)
    {
        var seen = Seen(state, viewer, opponent);
        var weights = Weights(seen);
        var pick = rng.NextDouble();
        var d = 0;
        for (; d < weights.Length - 1 && pick >= weights[d]; d++)
            pick -= weights[d];
        var left = new Dictionary<string, int>(seen);
        var pool = new List<CardDefinition>();
        foreach (var card in _decks[d].Cards)
        {
            if (left.GetValueOrDefault(card.Name) > 0)
            {
                left[card.Name]--;
                continue;
            }
            pool.Add(card);
        }
        if (pool.Count == 0)
            pool.AddRange(_decks[d].Cards);
        for (var i = pool.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        var dealt = new List<CardDefinition>(count);
        for (var i = 0; i < count; i++)
            dealt.Add(i < pool.Count ? pool[i] : pool[rng.Next(pool.Count)]);
        return dealt;
    }
}
