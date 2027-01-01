using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class RivalTests(Cards cards)
{
    [Fact]
    public void Every_mob_plays_forty_cards_it_may_and_its_own_among_them()
    {
        Assert.True(Rivals.All.Count >= 60);
        Assert.Equal(Rivals.All.Count, Rivals.All.Select(x => x.DeckName).Distinct().Count());
        foreach (var x in Rivals.All)
        {
            Assert.Empty(cards.Pool.Problems(x.Deck, []));
            Assert.Equal(40, x.Deck.Sum(c => c.Count));
            // Twice at least, or it would seldom be seen.
            Assert.True(x.Deck.Single(c => x.IsOwn(c.Name)).Count >= 2, x.Name);
            // What it stakes the player may win, and must be able to have.
            Assert.All(x.Deck.Where(c => !Starters.IsFree(c.Name)), c => Assert.True(cards.Market.Of(c.Name) is { Price: > 0, Joke: false }, $"{x.Name}: {c.Name}"));
        }
    }

    [Fact]
    public void A_deck_keeps_to_the_colors_of_its_own_card()
    {
        foreach (var x in Rivals.All)
        {
            var own = cards.Pool.Card(x.Deck.Single(c => x.IsOwn(c.Name)).Name).Identity;
            foreach (var card in x.Deck)
                Assert.True(cards.Pool.Card(card.Name).Colors.All(c => own.Contains(c)), $"{x.Name}: {card.Name}");
        }
    }

    [Fact]
    public void Nobody_on_the_road_has_quick_burn_for_all_the_life_a_newcomer_has()
    {
        var road = Rivals.All.Select(x => (x.Name, x.Deck)).Concat(Learned.All.Select(x => ($"{x.Key}, learned", x.Value.Deck.Deck))).Append((FirstModule.Cousin.Name, FirstModule.Cousin.Deck))
            .Concat(Waylayers.All.SelectMany(x => Enumerable.Range(0, 30).Select(r => ($"{x.Name} {r}", x.At(r).Deck))));
        var over = road.Where(x => Balance.Burns(x.Item2) > Balance.MostQuickBurn).Select(x => $"{x.Item1}: {string.Join("; ", x.Item2.Where(c => Balance.QuickBurn.ContainsKey(c.Name)).Select(c => $"{c.Count} {c.Name}"))} | {string.Join("; ", x.Item2.Where(c => cards.Pool.Card(c.Name).Types.Contains("Creature")).OrderBy(c => cards.Pool.Card(c.Name).ManaValue).Select(c => $"{c.Count} {c.Name}"))}").ToList();
        Assert.True(over.Count == 0, string.Join("\n", over));
    }

    [Fact]
    public void Who_has_learned_plays_forty_other_cards_that_are_out_by_then_and_can_be_won()
    {
        Assert.Equal(60, Learned.All.Count);
        List<string> wrong = [];
        foreach (var (name, (from, deck)) in Learned.All)
        {
            // The client goes by the set alone: the sixth after its own, and all that long of the first seven.
            if (from != cards.Services.GetRequiredService<Printings>().SetOf(name).Index + Learned.After)
                wrong.Add($"{name} learns at {from}");
            wrong.AddRange(cards.Pool.Problems(deck.Deck, []).Select(p => $"{name}: {p}"));
            if (deck.Deck.Sum(c => c.Count) != 40)
                wrong.Add($"{name}: {deck.Deck.Sum(c => c.Count)} cards");
            if (deck.Deck.FirstOrDefault(c => c.Name == name) is not { Count: >= 2 })
                wrong.Add($"{name} doesn\u2019t play itself");
            var own = cards.Pool.Card(name).Identity;
            wrong.AddRange(deck.Deck.Where(c => cards.Pool.Card(c.Name) is not { } card || !card.Colors.All(own.Contains)).Select(c => $"{name}: {c.Name} is of another color"));
            wrong.AddRange(deck.Deck.Where(c => !Starters.IsFree(c.Name) && !(cards.Calendar.IsOut(c.Name, from) && cards.Market.Of(c.Name) is { Price: > 0, Joke: false })).Select(c => $"{name} at {from}: {c.Name}"));
            var was = Rivals.Of(name).Deck.Select(c => c.Name).ToHashSet();
            if (deck.Deck.Where(c => !was.Contains(c.Name) && cards.Calendar.FirstSet(c.Name) is { } set && set.Index > from - Learned.After).Sum(c => c.Count) < 1)
                wrong.Add($"{name} has nothing of a later set");
            Assert.Same(deck, Rivals.At(name, from));
            Assert.Same(Rivals.Of(name), Rivals.At(name, from - 1));
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.Equal("Too Many Bears, Revised", Rivals.At("Grizzly Bears", 29).DeckName);
        Assert.Null(Rivals.At("Nobody", 29));
    }

    [Fact]
    public void Each_copy_of_a_card_is_as_likely_to_be_staked_and_lands_never_are()
    {
        var chance = new Random(5);
        List<DeckEntry> deck = [new("Forest", 17), new("Giant Growth", 3), new("Craw Wurm", 1)];
        var drawn = Enumerable.Range(0, 4000).Select(_ => Ante.Draw(chance, deck)).CountBy(x => x).ToDictionary();
        Assert.Equal(2, drawn.Count);
        Assert.InRange(drawn["Giant Growth"], 2850, 3150);
        Assert.Equal("Forest", Ante.Draw(chance, [new("Forest", 40)]));
        Assert.Equal("Giant Growth", Ante.Draw(chance, [new("Snow-Covered Forest", 39), new("Giant Growth", 1)]));
        Assert.Null(Ante.Draw(chance, []));
    }
}
