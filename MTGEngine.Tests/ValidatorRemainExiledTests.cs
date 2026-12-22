using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"You may play those cards for as long as they remain exiled": the cards exiled, and not the player they were taken from.</summary>
public sealed class ValidatorRemainExiledTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // The opponent before anyone else.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsPlayer && x.Player != targets.Player ? 0 : 1).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, position: 0);
        return id;
    }

    static CastSpell Castable(Game game, ObjectId id)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == id);
    }

    static void Cast(Game game, ObjectId id)
    {
        game.Take(Castable(game, id), P0);
        while (game.State.Stack.Count > 0)
            game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    [Theory]
    [InlineData("Petty Larceny", Zone.Library)]
    [InlineData("Shadow of the Enemy", Zone.Graveyard)]
    public void The_stolen_card_can_be_cast_with_any_mana_while_it_is_exiled(string card, Zone from)
    {
        var game = Start();
        var bear = Put(game, Cards.Vanilla("Their Bear", "{G}{G}", 2, 2, "Bear"), P1, from);
        var second = Put(game, Cards.Vanilla("Their Elk", "{G}{G}", 3, 3, "Elk"), P1, from);
        var spell = Put(game, Cards.Named(card), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 6));
        Cast(game, spell);
        Assert.Equal((Zone.Exile, Zone.Exile), (game.State.Object(bear).Zone, game.State.Object(second).Zone));

        game.Emit(new ManaAdded(P0, Color.Blue, 4));
        // One that has left exile isn't theirs to cast any more.
        game.MoveToZone(second, Zone.Graveyard, P1);
        Assert.Null(Castable(game, second));
        Assert.NotNull(Castable(game, bear));
        Cast(game, bear);
        Assert.Equal((Zone.Battlefield, P0), (game.State.Object(bear).Zone, game.State.Object(bear).Controller));
    }
}
