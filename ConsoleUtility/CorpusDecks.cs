using System.Collections.Immutable;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>Random two-color decks of the corpus's executable cards, as <c>simulate</c> builds them.</summary>
sealed class CorpusDecks
{
    readonly List<CardDefinition> _cards;
    readonly List<CardDefinition> _lands = new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }
        .Select(name => new CardDefinition(name, ManaCost.Free, ["Basic"], ["Land"], [name], null, null, null, [], [], []))
        .ToList();

    public CorpusDecks(string rulesPath)
    {
        _cards = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => card.AllLines.All(line => line.EngineClosed && !line.Abilities.SelectMany(InterpreterSupport.Unsupported).Any()))
            .Select(CardDefinition.From)
            .Where(x => !x.IsLand && x.Types.Count > 0)
            .ToList();
        Console.WriteLine($"{_cards.Count:N0} executable nonland cards");
    }

    public Deck[] For(int seed)
    {
        var rng = new Random(seed);
        Deck Build(string name)
        {
            var colors = _lands.OrderBy(_ => rng.Next()).Take(2).ToList();
            List<CardDefinition> deck = [];
            for (var i = 0; i < 24; i++)
                deck.Add(_cards[rng.Next(_cards.Count)]);
            for (var i = 0; i < 16; i++)
                deck.Add(colors[i % 2]);
            return new Deck(name, deck.ToImmutableList());
        }
        return [Build("A"), Build("B")];
    }

    /// <summary>
    /// Decks that could be played on purpose: two colors, spells of those colors or colorless with mana value 1 to 6,
    /// 14 creatures and 9 other spells, and 17 basic lands split between the colors. <see cref="For"/>'s decks take spells
    /// of any color, so most can't be cast and the games turn on which castable cards are drawn, not on how they're played.
    /// </summary>
    public Deck[] Coherent(int seed)
    {
        var rng = new Random(seed);
        Deck Build(string name)
        {
            var colors = Enum.GetValues<Color>().OrderBy(_ => rng.Next()).Take(2).ToList();
            var pool = _cards.Where(x => x.Colors.All(colors.Contains) && x.ManaCost.ManaValue is >= 1 and <= 6 && x.ManaCost.X == 0).ToList();
            var creatures = pool.Where(x => x.IsCreature).ToList();
            var others = pool.Where(x => !x.IsCreature).ToList();
            List<CardDefinition> deck = [];
            for (var i = 0; i < 14; i++)
                deck.Add(creatures[rng.Next(creatures.Count)]);
            for (var i = 0; i < 9; i++)
                deck.Add(others[rng.Next(others.Count)]);
            for (var i = 0; i < 17; i++)
                deck.Add(_lands[(int)colors[i % 2]]);
            return new Deck(name, deck.ToImmutableList());
        }
        return [Build("A"), Build("B")];
    }
}
