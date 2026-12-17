using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and six, from harness playtests: "a card you own from outside the game" is the player's
/// sideboard (<see cref="Deck.Sideboard"/>), kept apart in <see cref="GameState.Outside"/> as <see cref="Zone.Outside"/>
/// objects whose ids don't move the game's own. Cunning Wish answered yes fetched nothing. A card brought in joins the
/// game; an opponent's sideboard is hidden from an agent looking ahead (<see cref="HiddenInformation.Redeal"/>).
/// </summary>
public sealed class EngineRoundNineHundredSixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(string wanted = null) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets when wanted is not null => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == wanted).Take(1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Started(IDecisionMaker me, ImmutableList<CardDefinition> mine = null, ImmutableList<CardDefinition> theirs = null)
    {
        var game = Game.Start(
            [new Deck("A", Enumerable.Repeat(Cards.Basic("Island"), 30).ToImmutableList(), mine), new Deck("B", Enumerable.Repeat(Cards.Basic("Island"), 30).ToImmutableList(), theirs)],
            [me, new Agent()], 1);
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

    static readonly ImmutableList<CardDefinition> Board = [Cards.Named("Counterspell"), Cards.Named("Lightning Bolt"), Cards.Named("Duress")];

    [Fact]
    public void A_sideboard_is_outside_the_game_and_its_ids_are_apart()
    {
        var game = Started(new Agent(), Board);
        Assert.Equal(3, game.State.OutsideOf(P0).Count());
        Assert.Empty(game.State.OutsideOf(P1));
        Assert.All(game.State.OutsideOf(P0), x => Assert.Equal(Zone.Outside, x.Zone));
        Assert.All(game.State.OutsideOf(P0), x => Assert.True(x.Id.Value >= GameState.OutsideIds));
        // Not among the game's objects, nor any zone of the player's.
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Zone == Zone.Outside);
        Assert.Equal(game.State.Objects.Count, game.State.Objects.Values.Count(x => x.Zone != Zone.Outside));
        // The game's own ids are what they'd be without one.
        var plain = Started(new Agent());
        Assert.Equal(plain.State.NextObjectId, game.State.NextObjectId);
    }

    [Fact]
    public void Cunning_wish_puts_the_chosen_instant_from_the_sideboard_into_the_hand()
    {
        var me = new Agent("Lightning Bolt");
        var game = Started(me, Board);
        var wish = Put(game, Cards.Named("Cunning Wish"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 3));
        game.Take(new CastSpell(wish), P0);
        Settle(game);

        var bolt = game.State.Player(P0).Hand.Select(game.State.Object).SingleOrDefault(x => x.Card.Name == "Lightning Bolt");
        Assert.NotNull(bolt);
        Assert.Equal(Zone.Hand, bolt.Zone);
        Assert.Contains(bolt.Id, game.State.Objects.Keys);
        Assert.DoesNotContain(game.State.OutsideOf(P0), x => x.Id == bolt.Id);
        Assert.Equal(2, game.State.OutsideOf(P0).Count());
        Assert.Equal(Zone.Exile, game.State.Object(wish).Zone);
        // Only instants were offered: not Duress, a sorcery.
        var offered = me.Asked.OfType<ChooseTargets>().First(x => x.Candidates.Any(c => c.IsObject && c.Object.Value.Value >= GameState.OutsideIds));
        Assert.DoesNotContain(offered.Candidates, c => game.State.Object(c.Object!.Value)?.Card.Name == "Duress");
    }

    [Fact]
    public void Burning_wish_fetches_a_sorcery_not_an_instant()
    {
        var me = new Agent("Duress");
        var game = Started(me, Board);
        var wish = Put(game, Cards.Named("Burning Wish"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Take(new CastSpell(wish), P0);
        Settle(game);
        Assert.Contains(game.State.Player(P0).Hand.Select(game.State.Object), x => x.Card.Name == "Duress");
        Assert.DoesNotContain(game.State.Player(P0).Hand.Select(game.State.Object), x => x.Card.Name == "Lightning Bolt");
    }

    [Fact]
    public void A_wish_with_no_sideboard_fetches_nothing_and_a_wish_never_takes_the_opponents()
    {
        var game = Started(new Agent(), theirs: Board);
        var hand = game.State.Player(P0).Hand.Count;
        var wish = Put(game, Cards.Named("Cunning Wish"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 3));
        game.Take(new CastSpell(wish), P0);
        Settle(game);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        Assert.Equal(3, game.State.OutsideOf(P1).Count());
    }

    [Fact]
    public void An_agent_looking_ahead_sees_its_own_sideboard_but_not_the_opponents()
    {
        var game = Started(new Agent(), Board, Board);
        var redealt = HiddenInformation.Redeal(game.State, P0, new Random(1));
        Assert.Equal(3, redealt.OutsideOf(P0).Count());
        Assert.Empty(redealt.OutsideOf(P1));
    }
}
