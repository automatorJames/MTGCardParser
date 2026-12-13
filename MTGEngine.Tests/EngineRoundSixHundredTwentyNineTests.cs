using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and twenty-nine (override batch 517): Valki, God of Lies - entering, a creature card from the opponent's
/// revealed hand exiled until Valki leaves (back to that hand); {X}: Valki becomes a copy of a card it exiled with mana value X.
/// </summary>
public sealed class EngineRoundSixHundredTwentyNineTests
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

    static (Game Game, ObjectId Valki, ObjectId Ogre) Entered(int swamps)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var ogre = Put(game, Creature("Ogre", "{3}", 3, 3, "Ogre"), 1, Zone.Hand);
        Put(game, Cards.Basic("Island"), 1, Zone.Hand);
        var valki = Put(game, Cards.Named("Valki, God of Lies // Tibalt, Cosmic Impostor"), 0);
        Settle(game);
        return (game, valki, ogre);
    }

    [Fact]
    public void ExiledUntilItLeavesThenBackToHand()
    {
        var (game, valki, ogre) = Entered(0);
        Assert.Equal(Zone.Exile, game.State.Object(ogre).Zone);

        game.Destroy(valki);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(ogre).Zone);
        Assert.Equal(P1, game.State.Object(ogre).Owner);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void BecomesACopyForTheRightX(int swamps, bool copies)
    {
        var (game, valki, _) = Entered(swamps);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == valki), P0);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(valki));
        Assert.Equal(copies, traits.Subtypes.Contains("Ogre"));
        Assert.Equal(copies ? 3 : 2, traits.Power);
    }
}
