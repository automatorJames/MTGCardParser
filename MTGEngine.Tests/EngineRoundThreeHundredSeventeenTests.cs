using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and seventeen (override batch 206): remembered amounts. Liege of the Hollows (each player's
/// payment makes their own squirrels), Minion of the Wastes and Phyrexian Processor (the life paid as it entered, as
/// <c>Special("AmountPaidAsEntered")</c>), Shapeshifter (the last chosen number) and Colfenor's Urn (cards exiled with it).
/// </summary>
public sealed class EngineRoundThreeHundredSeventeenTests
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

    [Fact]
    public void LiegeOfTheHollowsGivesEachPlayerSquirrelsForWhatTheyPaid()
    {
        var game = Started(new EagerAgent(pickNumber: _ => 3), new EagerAgent(pickNumber: _ => 1));
        var liege = Put(game, Cards.Named("Liege of the Hollows"), 0);
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        game.Emit(new ManaAdded(P1, Color.White, 2));

        game.Destroy(liege);
        Settle(game);

        Assert.Equal(3, Tokens(game, P0, "Squirrel").Count);
        Assert.Single(Tokens(game, P1, "Squirrel"));
        Assert.All(Tokens(game, P0, "Squirrel"), t => Assert.Equal((1, 1), Stats(game, t.Id)));
    }

    [Fact]
    public void LiegeOfTheHollowsGivesNothingToAPlayerWhoPaysNothing()
    {
        var game = Started(new EagerAgent(pickNumber: _ => 0), new EagerAgent(pickNumber: _ => 2));
        var liege = Put(game, Cards.Named("Liege of the Hollows"), 0);
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        game.Emit(new ManaAdded(P1, Color.White, 2));

        game.Destroy(liege);
        Settle(game);

        Assert.Empty(Tokens(game, P0, "Squirrel"));
        Assert.Equal(2, Tokens(game, P1, "Squirrel").Count);
    }

    [Fact]
    public void MinionOfTheWastesIsAsBigAsTheLifePaidAsItEntered()
    {
        var game = Started(new EagerAgent(pickNumber: _ => 4));
        var minion = Put(game, Cards.Named("Minion of the Wastes"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 6));

        Cast(game, minion);

        Assert.Equal(Zone.Battlefield, game.State.Object(minion).Zone);
        Assert.Equal(16, game.State.Player(P0).Life);
        Assert.Equal((4, 4), Stats(game, minion));
    }

    [Fact]
    public void PhyrexianProcessorMakesMinionsTheSizeOfTheLifePaid()
    {
        var game = Started(new EagerAgent(pickNumber: _ => 6));
        var processor = Put(game, Cards.Named("Phyrexian Processor"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 4));
        Cast(game, processor);
        Assert.Equal(14, game.State.Player(P0).Life);

        game.Emit(new ManaAdded(P0, Color.Black, 4));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == processor), P0);
        Settle(game);

        var minion = Assert.Single(Tokens(game, P0, "Minion"));
        Assert.Equal((6, 6), Stats(game, minion.Id));
        Assert.Contains(Color.Black, minion.Card.Colors);
    }

    [Fact]
    public void ShapeshifterTakesTheLastChosenNumber()
    {
        var picks = new Queue<int>([2, 6]);
        var game = Started(new EagerAgent(pickNumber: _ => picks.Dequeue()));
        var shifter = Put(game, Cards.Named("Shapeshifter"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 6));

        Cast(game, shifter);
        Assert.Equal((2, 5), Stats(game, shifter));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal((6, 1), Stats(game, shifter));
    }

    [Fact]
    public void ShapeshifterKeepsItsNumberWhenTheUpkeepChoiceIsDeclined()
    {
        var game = Started(new EagerAgent(yesNo: _ => false, pickNumber: _ => 3));
        var shifter = Put(game, Cards.Named("Shapeshifter"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 6));

        Cast(game, shifter);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal((3, 4), Stats(game, shifter));
    }

    [Fact]
    public void ColfenorsUrnReturnsItsCardsOnceThreeAreExiled()
    {
        var game = Started();
        var urn = Put(game, Cards.Named("Colfenor's Urn"), 0);
        var walls = Enumerable.Range(1, 3).Select(i => Put(game, Creature($"Wall {i}", "{2}{G}", 0, 4, "Wall"), 0)).ToList();

        game.Destroy(walls[0]);
        game.Destroy(walls[1]);
        Settle(game);
        Assert.All(walls.Take(2), id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));

        // Two cards exiled with it: the end step leaves the urn where it is.
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(urn).Zone);
        Assert.All(walls.Take(2), id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));

        game.Destroy(walls[2]);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(urn).Zone);
        Assert.All(walls, id => Assert.Equal(Zone.Battlefield, game.State.Object(id).Zone));
    }
}
