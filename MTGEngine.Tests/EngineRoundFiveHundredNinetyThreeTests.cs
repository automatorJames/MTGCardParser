using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-three (override batch 481): Vessel of the All-Consuming - a player it has dealt 10 or more damage
/// this turn loses the game.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyThreeTests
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

    static (Game Game, ObjectId Vessel, ObjectId Ogre) Ready()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var vessel = Put(game, Cards.Named("Hidetsugu Consumes All // Vessel of the All-Consuming"), 0);
        Settle(game);
        game.Transform(vessel, toBack: true);
        Settle(game);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0);
        Settle(game);
        return (game, vessel, ogre);
    }

    static void Hit(Game game, ObjectId source, int amount)
    {
        game.Emit(new DamageDealt(source, TargetRef.Of(P1), amount, Combat: false));
        Settle(game);
    }

    [Fact]
    public void TenFromTheVesselLoses()
    {
        var (game, vessel, _) = Ready();
        Hit(game, vessel, 6);
        Assert.False(game.State.Player(P1).Lost);

        Hit(game, vessel, 4);

        Assert.True(game.State.Player(P1).Lost);
    }

    [Fact]
    public void OtherSourcesDontCount()
    {
        var (game, vessel, ogre) = Ready();
        Hit(game, ogre, 9);
        Hit(game, vessel, 4);

        Assert.False(game.State.Player(P1).Lost);
    }

    [Fact]
    public void LastTurnsDamageDoesntCount()
    {
        var (game, vessel, _) = Ready();
        Hit(game, vessel, 8);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Hit(game, vessel, 4);

        Assert.False(game.State.Player(P1).Lost);
    }
}
