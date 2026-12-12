using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fifty-two (override batch 341): Enduring Angel - when your life total would be reduced to 0 or less,
/// it transforms instead and your life total becomes 3.
/// </summary>
public sealed class EngineRoundFourHundredFiftyTwoTests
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

    static (Game Game, ObjectId Angel, ObjectId Ogre) Board(int life)
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var angel = Put(game, Cards.Named("Enduring Angel // Angelic Enforcer"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        game.ChangeLife(P0, life - 20, "set");
        Settle(game);
        return (game, angel, ogre);
    }

    [Fact]
    public void LethalDamageTransformsItAtThree()
    {
        var (game, angel, ogre) = Board(2);

        game.DealDamage(ogre, TargetRef.Of(P0), 5, false);
        Settle(game);

        Assert.False(game.State.Player(P0).Lost);
        Assert.Equal(3, game.State.Player(P0).Life);
        Assert.True(game.State.Object(angel).Transformed);
        // Angelic Enforcer: power and toughness equal to your life total.
        Assert.Equal(3, Stats(game, angel).Power);
    }

    [Fact]
    public void LifeLossToo()
    {
        var (game, angel, _) = Board(10);

        game.ChangeLife(P0, -12, "lose");
        Settle(game);

        Assert.Equal(3, game.State.Player(P0).Life);
        Assert.True(game.State.Object(angel).Transformed);
    }

    [Fact]
    public void NonlethalDamageIsJustDamage()
    {
        var (game, angel, ogre) = Board(20);

        game.DealDamage(ogre, TargetRef.Of(P0), 3, false);
        Settle(game);

        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.False(game.State.Object(angel).Transformed);
    }

    // Transformed, it can't save you again.
    [Fact]
    public void OnlyOnce()
    {
        var (game, angel, ogre) = Board(2);

        game.DealDamage(ogre, TargetRef.Of(P0), 5, false);
        Settle(game);
        game.DealDamage(ogre, TargetRef.Of(P0), 5, false);
        Settle(game);

        Assert.True(game.State.Player(P0).Lost);
    }
}
