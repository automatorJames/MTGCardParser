using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-five (override batch 314): Krovikan Vampire - at each end step, creature cards it dealt damage to
/// that died this turn return under your control, sacrificed when you lose control of it.
/// </summary>
public sealed class EngineRoundFourHundredTwentyFiveTests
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

    static (Game Game, ObjectId Vampire, ObjectId Bear) EndStep(bool byVampire, bool dies = true)
    {
        var game = Started();
        var vampire = Put(game, Cards.Named("Krovikan Vampire"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        Settle(game);
        game.DealDamage(byVampire ? vampire : ogre, TargetRef.Of(bear), dies ? 3 : 1, false);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        return (game, vampire, bear);
    }

    [Fact]
    public void ACreatureItDamagedThatDiedReturnsUnderYourControl()
    {
        var (game, _, bear) = EndStep(byVampire: true);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Fact]
    public void LosingControlOfTheVampireSacrificesIt()
    {
        var (game, vampire, bear) = EndStep(byVampire: true);

        game.Emit(new ControlChanged(vampire, P1));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void NotOneAnotherSourceKilled()
    {
        var (game, _, bear) = EndStep(byVampire: false);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void NotOneThatSurvived()
    {
        var (game, _, bear) = EndStep(byVampire: true, dies: false);

        Assert.Equal(P1, game.State.Object(bear).Controller);
    }
}
