using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ten (override batch 498): Deification - a planeswalker type chosen as it enters; while you control a
/// creature, damage that would remove all of a chosen-type planeswalker's loyalty counters leaves one.
/// </summary>
public sealed class EngineRoundSixHundredTenTests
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

    static (Game Game, ObjectId Ajani, ObjectId Jace, ObjectId Bear, ObjectId Shooter) Ready()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var deification = Put(game, Cards.Named("Deification"), 0);
        game.Emit(new ChoiceRecorded(deification, "PlaneswalkerType", "Ajani"));
        var ajani = Put(game, Cards.Named("Ajani Goldmane"), 0);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0);
        var bear = Put(game, Creature("Bear", "{2}", 2, 2), 0);
        var shooter = Put(game, Creature("Shooter", "{2}", 2, 2), 1);
        Settle(game);
        return (game, ajani, jace, bear, shooter);
    }

    [Fact]
    public void TheChosenTypeKeepsOneLoyalty()
    {
        var (game, ajani, _, _, shooter) = Ready();
        var loyalty = game.State.Object(ajani).CountersOf("loyalty");
        Assert.True(loyalty > 1);

        game.DealDamage(shooter, TargetRef.Of(ajani), loyalty + 2, combat: false);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(ajani).Zone);
        Assert.Equal(1, game.State.Object(ajani).CountersOf("loyalty"));
    }

    [Fact]
    public void LessThanAllIsDealtAsItIs()
    {
        var (game, ajani, _, _, shooter) = Ready();
        var loyalty = game.State.Object(ajani).CountersOf("loyalty");

        game.DealDamage(shooter, TargetRef.Of(ajani), loyalty - 1, combat: false);
        Settle(game);

        Assert.Equal(1, game.State.Object(ajani).CountersOf("loyalty"));
    }

    [Fact]
    public void AnotherTypeOrNoCreatureDies()
    {
        var (game, ajani, jace, bear, shooter) = Ready();
        game.DealDamage(shooter, TargetRef.Of(jace), 10, combat: false);
        Settle(game);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(jace).Zone);

        game.Destroy(bear);
        Settle(game);
        game.DealDamage(shooter, TargetRef.Of(ajani), 10, combat: false);
        Settle(game);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(ajani).Zone);
    }
}
