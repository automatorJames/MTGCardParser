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
}
