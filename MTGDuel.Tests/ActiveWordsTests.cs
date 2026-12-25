using System.Collections.Immutable;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>An ability word that names a state is marked on the card while its condition holds (the user's report of 24 December 2026).</summary>
public sealed class ActiveWordsTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, Zone zone, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    Game Start()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        return Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
    }

    static string Active(Game game, ObjectId id, PlayerId viewer)
    {
        var view = ViewProjector.Project(game.State, viewer, new ViewProjector.Context("m", 1, x => x.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
        return string.Join(", ", view.Objects.Single(x => x.Id == id.Value).Active ?? []);
    }

    [Theory]
    [InlineData("Osseous Sticktwister")] // a trigger that asks
    [InlineData("Spineseeker Centipede")] // a bonus while it holds
    [InlineData("Patchwork Beastie")] // "can't … unless": written as its opposite
    public void Delirium_is_marked_with_four_card_types_in_its_controllers_graveyard(string name)
    {
        var game = Start();
        var card = Put(game, corpus.Catalog.Definition(name), Zone.Battlefield, P0);
        foreach (var other in new[] { "Island", "Grizzly Bears", "Giant Growth" })
        {
            Put(game, corpus.Catalog.Definition(other), Zone.Graveyard, P0);
            Put(game, corpus.Catalog.Definition(other), Zone.Graveyard, P1);
        }
        // Three types, and the opponent's fourth doesn't count.
        Put(game, corpus.Catalog.Definition("Divination"), Zone.Graveyard, P1);
        Assert.Equal("", Active(game, card, P0));
        Put(game, corpus.Catalog.Definition("Divination"), Zone.Graveyard, P0);
        Assert.Equal("Delirium", Active(game, card, P0));
        // Only on the battlefield: not on one in hand.
        Assert.Equal("", Active(game, Put(game, corpus.Catalog.Definition(name), Zone.Hand, P0), P0));
        // The opponent sees it too.
        Assert.Equal("Delirium", Active(game, card, P1));
    }

    [Fact]
    public void Every_word_that_names_a_state_can_be_asked_on_any_card_that_has_one()
    {
        var game = Start();
        var asked = 0;
        foreach (var card in corpus.Catalog.RunnableNames.Select(corpus.Catalog.Definition).Where(x => x is { States.Count: > 0 } && x.Types.Contains("Creature")).Take(150))
        {
            foreach (var (word, holds) in card.States)
            {
                var id = Put(game, card, Zone.Battlefield, P0);
                var said = Conditions.Evaluate(holds, EffectContext.Snapshot(game.State, P0, id));
                Assert.True(said is not null, $"{card.Name}: {word}");
                asked++;
                game.MoveToZone(id, Zone.Exile, P0);
            }
        }
        Assert.True(asked > 5, $"{asked} asked");
    }
}
