using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and ninety-four (override batch 382): Conduit of Worlds - cast a nonland permanent card from your graveyard
/// if you haven't cast a spell this turn, and then no more spells this turn.
/// </summary>
public sealed class EngineRoundFourHundredNinetyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static (Game Game, ObjectId Conduit, ObjectId Bear, ObjectId Elk) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var conduit = Put(game, Cards.Named("Conduit of Worlds"), 0);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Graveyard);
        var elk = Put(game, Creature("Elk", "{1}{G}", 2, 2, "Elk"), 0, Zone.Hand);
        Settle(game);
        return (game, conduit, bear, elk);
    }

    static void Activate(Game game, ObjectId conduit)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == conduit), P0);
        Settle(game);
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == card);

    [Fact]
    public void CastsFromTheGraveyardThenNoMoreSpells()
    {
        var (game, conduit, bear, elk) = Setup();
        Assert.True(Castable(game, elk));

        Activate(game, conduit);
        // (The cast it allows is held as a permission for the turn, as the engine reads "you may cast that card".)
        Assert.True(Castable(game, bear));
        Assert.False(Castable(game, elk));

        Cast(game, bear);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.False(Castable(game, elk));
    }

    [Fact]
    public void NotAfterASpellThisTurn()
    {
        var (game, conduit, bear, elk) = Setup();
        Cast(game, elk);

        Activate(game, conduit);

        Assert.False(Castable(game, bear));
    }
}
