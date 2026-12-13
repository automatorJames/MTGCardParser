using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and nineteen (override batch 507): The Aetherspark - attached to a creature, it can't be attacked, and the
/// equipped creature's combat damage during your turn puts that many loyalty counters on it.
/// </summary>
public sealed class EngineRoundSixHundredNineteenTests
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

    static (Game Game, ObjectId Spark, ObjectId Bear) Ready(bool attached)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var spark = Put(game, Cards.Named("The Aetherspark"), 0);
        var bear = Put(game, Creature("Bear", "{2}", 2, 2), 0);
        if (attached)
            game.Emit(new Attached(spark, bear));
        Settle(game);
        return (game, spark, bear);
    }

    [Fact]
    public void AttachedItCantBeAttacked()
    {
        var (attached, spark, _) = Ready(attached: true);
        Assert.False(Game.Attackable(attached.State, attached.State.Object(spark), P0));

        var (loose, looseSpark, _) = Ready(attached: false);
        Assert.True(Game.Attackable(loose.State, loose.State.Object(looseSpark), P0));
    }

    [Fact]
    public void CombatDamageOnYourTurnIsLoyalty()
    {
        var (game, spark, bear) = Ready(attached: true);
        Assert.Equal(P0, game.State.ActivePlayer);
        var loyalty = game.State.Object(spark).CountersOf("loyalty");

        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        Settle(game);

        Assert.Equal(loyalty + 2, game.State.Object(spark).CountersOf("loyalty"));
    }

    [Fact]
    public void NotOnTheirTurn()
    {
        var (game, spark, bear) = Ready(attached: true);
        var attacker = Put(game, Creature("Ogre", "{3}", 3, 3), 1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        var loyalty = game.State.Object(spark).CountersOf("loyalty");

        game.DealDamage(bear, TargetRef.Of(attacker), 2, combat: true);
        Settle(game);

        Assert.Equal(loyalty, game.State.Object(spark).CountersOf("loyalty"));
    }
}
