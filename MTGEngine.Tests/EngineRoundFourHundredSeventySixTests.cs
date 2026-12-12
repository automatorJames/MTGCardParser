using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-six (override batch 365): The Sentry, Golden Guardian - as it enters, the target opponent creates
/// The Void, a legendary 5/5 black flying, indestructible horror villain that attacks each combat if able.
/// </summary>
public sealed class EngineRoundFourHundredSeventySixTests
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

    static (Game Game, GameObject Void) Enter()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Named("The Sentry, Golden Guardian"), 0);
        Settle(game);
        return (game, game.State.Battlefield.Single(x => x.Card.Name == "The Void"));
    }

    [Fact]
    public void TheOpponentGetsTheVoid()
    {
        var (game, theVoid) = Enter();
        var traits = Characteristics.Of(game.State, theVoid);

        Assert.Equal(P1, theVoid.Controller);
        Assert.True(theVoid.Card.IsToken);
        Assert.Equal((5, 5), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Indestructible"));
        Assert.Contains("Legendary", traits.Supertypes ?? theVoid.Card.Supertypes);
        Assert.Equal([Color.Black], traits.Colors.ToList());
    }

    [Fact]
    public void TheVoidMustAttack()
    {
        var (game, _) = Enter();
        game.Emit(new SummoningSicknessCleared(P1));

        game.PlayTurn(P1);

        Assert.Equal(15, game.State.Player(P0).Life);
    }
}
