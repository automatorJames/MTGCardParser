using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Then put all cards revealed this way that weren't put onto the battlefield on the bottom of your library in a random
/// order", "put the exiled cards not cast this way on the bottom …", "then that player puts the exiled cards that weren't cast
/// this way on the bottom of their library …": what the reveal or exile left goes under the library (Genesis Storm, Collected
/// Conjuring, Dazzling Sphinx, Knickknack Ouphe, Neera, Wild Mage).
/// </summary>
public sealed class LastingRestToBottomTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool yes) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(yes ? targets.Max : targets.Min)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(bool yes = true)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(yes), new Agent(yes), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Cast(Game game, string name, params (string Land, int Count)[] lands)
    {
        foreach (var (land, count) in lands)
            for (var i = 0; i < count; i++)
                Put(game, Cards.Basic(land), 0);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    /// <summary>Puts the cards on top of the player's library, the first named on top.</summary>
    static List<ObjectId> Stack(Game game, int player, params string[] names)
    {
        var ids = new List<ObjectId>();
        foreach (var name in names.Reverse())
        {
            var id = Put(game, name is "Island" or "Forest" or "Swamp" ? Cards.Basic(name) : Cards.Named(name), player, Zone.Hand);
            game.MoveToZone(id, Zone.Library, new PlayerId(player), position: 0);
            ids.Insert(0, id);
        }
        Assert.Equal(ids, game.State.Player(new PlayerId(player)).Library.Take(ids.Count));
        return ids;
    }

    [Fact]
    public void GenesisStormPutsThePermanentOntoTheBattlefieldAndTheLandsUnder()
    {
        var game = Started();
        var cards = Stack(game, 0, "Island", "Swamp", "Grizzly Bears", "Forest");

        Cast(game, "Genesis Storm", ("Forest", 6));

        Assert.Equal(Zone.Battlefield, game.State.Object(cards[2]).Zone);
        var library = game.State.Player(P0).Library;
        Assert.Equal(cards[3], library[0]);
        Assert.Equal(new[] { cards[0], cards[1] }.OrderBy(x => x.Value), library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Fact]
    public void GenesisStormDeclinedPutsThePermanentUnderToo()
    {
        var game = Started(yes: false);
        var cards = Stack(game, 0, "Island", "Grizzly Bears", "Forest");

        Cast(game, "Genesis Storm", ("Forest", 6));

        var library = game.State.Player(P0).Library;
        Assert.Equal(cards[2], library[0]);
        Assert.Equal(new[] { cards[0], cards[1] }.OrderBy(x => x.Value), library.TakeLast(2).OrderBy(x => x.Value));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Grizzly Bears");
    }

    [Fact]
    public void CollectedConjuringCastsTheSorceryAndPutsTheOtherFiveUnder()
    {
        var game = Started();
        var cards = Stack(game, 0, "Island", "Divination", "Swamp", "Forest", "Island", "Swamp", "Forest");

        Cast(game, "Collected Conjuring", ("Island", 2), ("Mountain", 2));

        // Divination was cast: two cards drawn, then it went to the graveyard.
        Assert.Equal(Zone.Graveyard, game.State.Object(cards[1]).Zone);
        var library = game.State.Player(P0).Library;
        Assert.Empty(game.State.Player(P0).Exile);
        // Divination drew the card under the six.
        Assert.Contains(cards[6], game.State.Player(P0).Hand);
        Assert.Equal(new[] { cards[0], cards[2], cards[3], cards[4], cards[5] }.OrderBy(x => x.Value), library.TakeLast(5).OrderBy(x => x.Value));
    }

    [Fact]
    public void DazzlingSphinxPutsTheDefendersExiledCardsUnderTheirLibrary()
    {
        var game = Started();
        var cards = Stack(game, 1, "Island", "Forest", "Divination", "Swamp");
        var sphinx = Put(game, Cards.Named("Dazzling Sphinx"), 0);

        game.DealDamage(sphinx, TargetRef.Of(P1), 4, true);
        Settle(game);

        // The Sphinx's controller cast the opponent's Divination; it goes to its owner's graveyard.
        Assert.Equal(Zone.Graveyard, game.State.Object(cards[2]).Zone);
        var library = game.State.Player(P1).Library;
        Assert.Equal(cards[3], library[0]);
        Assert.Equal(new[] { cards[0], cards[1] }.OrderBy(x => x.Value), library.TakeLast(2).OrderBy(x => x.Value));
        Assert.Empty(game.State.Player(P1).Exile);
    }

    [Fact]
    public void NeeraCastsTheNonlandCardAndPutsTheLandUnder()
    {
        var game = Started();
        Put(game, Cards.Named("Neera, Wild Mage"), 0);
        var cards = Stack(game, 0, "Island", "Divination", "Swamp", "Forest");

        Cast(game, "Grizzly Bears", ("Forest", 2));

        // The Bears went under first, then Divination was cast (drawing Swamp and Forest) and the Island went under it.
        Assert.Equal(Zone.Graveyard, game.State.Object(cards[1]).Zone);
        Assert.Contains(cards[2], game.State.Player(P0).Hand);
        var library = game.State.Player(P0).Library;
        Assert.Equal(cards[0], library[^1]);
        Assert.Equal("Grizzly Bears", game.State.Object(library[^2]).Card.Name);
    }

    [Fact]
    public void KnickknackOuphePutsTheAuraOntoTheBattlefieldAndTheRestUnder()
    {
        var game = Started();
        Put(game, Cards.Named("Grizzly Bears"), 0);
        var cards = Stack(game, 0, "Island", "Rancor", "Swamp");

        // X is 2: the top two cards are revealed.
        Cast(game, "Knickknack Ouphe", ("Forest", 3));

        Assert.Equal(Zone.Battlefield, game.State.Object(cards[1]).Zone);
        var library = game.State.Player(P0).Library;
        Assert.Equal(cards[2], library[0]);
        Assert.Equal(cards[0], library[^1]);
    }
}
