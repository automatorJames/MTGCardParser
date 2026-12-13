using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirty-two (override batch 420): Infinite Authority - a creature with toughness 3 or less that the enchanted
/// creature blocks or is blocked by is destroyed at end of combat; destroyed so, the enchanted creature gets a +1/+1 counter at the next end step.
/// </summary>
public sealed class EngineRoundFiveHundredThirtyTwoTests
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

    static (Game Game, ObjectId Bear, ObjectId Foe) Fought(int toughness, bool indestructible = false)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var aura = Put(game, Cards.Named("Infinite Authority"), 0);
        game.Emit(new Attached(aura, bear));
        var foe = Put(game, Creature("Wall", "{1}{W}", 0, toughness, "Wall"), 1);
        if (indestructible)
            game.Emit(new CountersChanged(foe, "indestructible", 1, P1));
        Settle(game);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bear]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(foe, bear)]));
        Settle(game);
        game.Emit(new StepBegan(Step.EndCombat, P0));
        Settle(game);
        return (game, bear, foe);
    }

    static int PlusOnes(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void DestroyedAtEndOfCombatAndACounterAtTheEndStep()
    {
        var (game, bear, foe) = Fought(3);
        Assert.Equal(Zone.Graveyard, game.State.Object(foe).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Single(game.Log.OfType<Destroyed>());
        Assert.Equal(0, PlusOnes(game, bear));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(1, PlusOnes(game, bear));
    }

    [Fact]
    public void NotATougherCreature()
    {
        var (game, bear, foe) = Fought(4);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(foe).Zone);
        Assert.Equal(0, PlusOnes(game, bear));
        Assert.Empty(game.Log.OfType<Triggered>());
    }

    [Fact]
    public void NoCounterIfItWasntDestroyed()
    {
        var (game, bear, foe) = Fought(3, indestructible: true);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(foe).Zone);
        Assert.Equal(0, PlusOnes(game, bear));
    }
}
