using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-four: override batch 73 — two coins flipped at once, life above the starting
/// total, life gain barred for the turn, the cards drawn this turn, counters drawn from, and the times you descended.
/// </summary>
public sealed class EngineRoundOneHundredSixtyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                // Triggers that triggered together: the last noticed resolves first, as before players were asked (a card put
                // onto the battlefield here leaves its enters trigger waiting beside the one under test).
                ChooseOne order when order.Prompt == Game.TriggerOrderPrompt => new DecisionResponse(order.Options.Count - 1),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    // --- Coins ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void TwoHeadedGiantGainsDoubleStrikeForTwoHeadsAndMenaceForNone()
    {
        // Over many seeds: two coins won is double strike, none is menace, one is neither.
        var outcomes = new HashSet<int>();
        for (var seed = 1; seed <= 40; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30))], [new EagerAgent(), new EagerAgent(false)], seed: seed, handSize: 0, shuffle: false);
            game.Emit(new StepBegan(Step.DeclareAttackers, P0));
            var giant = Put(game, Cards.Named("Two-Headed Giant"), 0);
            var flipsBefore = game.Log.Count;

            game.Emit(new AttackersDeclared(P0, [giant]));
            Settle(game);

            var won = game.Log.Skip(flipsBefore).OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip" && x.Choice == "won");
            var traits = Characteristics.Of(game.State, game.State.Object(giant));
            Assert.Equal(won == 2, traits.HasKeyword("DoubleStrike"));
            Assert.Equal(won == 0, traits.HasKeyword("Menace"));
            outcomes.Add(won);
        }
        Assert.Equal([0, 1, 2], outcomes.Order());
    }

    // --- Life ----------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 1)]
    [InlineData(10, 6)]
    public void ElendaGrowsWithLifeAboveTheStartingTotal(int gained, int bonus)
    {
        var game = Started();
        var elenda = Put(game, Cards.Named("Elenda, Saint of Dusk"), 0);
        var printed = Power(game, elenda);

        game.ChangeLife(P0, gained, "test");

        Assert.Equal(printed + bonus, Power(game, elenda));
    }

    [Fact]
    public void FlamesOfTheBloodHandBarsThePlayersLifeGainThisTurn()
    {
        var game = Started();
        Flush(game);

        CastOnly(game, Cards.Named("Flames of the Blood Hand"));
        Settle(game);
        game.ChangeLife(P1, 5, "test");

        Assert.Equal(16, game.State.Player(P1).Life);
    }

    // --- Cards drawn this turn -----------------------------------------------------------------------------------------

    [Theory]
    [InlineData(3, 2)]
    [InlineData(1, 0)]
    public void ProftsEideticMemoryCountsTheCardsDrawnAfterTheFirst(int drawn, int counters)
    {
        var game = Started();
        Put(game, Cards.Named("Proft's Eidetic Memory"), 0);
        var bear = Put(game, Bear(), 0);
        game.Draw(P0, drawn);

        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);

        Assert.Equal(counters, game.State.Object(bear).CountersOf("+1/+1"));
    }

    // --- Counters and descents -----------------------------------------------------------------------------------------

    [Fact]
    public void MalignantGrowthDrawsAndBurnsForEachGrowthCounter()
    {
        var game = Started();
        var growth = Put(game, Cards.Named("Malignant Growth"), 0);
        game.Emit(new CountersChanged(growth, "growth", 2));
        var hand = Hand(game, P1);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Draw, P1));
        Settle(game);

        Assert.Equal(hand + 2, Hand(game, P1));
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void TheMycotyrantMakesAFungusForEachDescent()
    {
        // Two permanent cards put into your graveyard this turn, and an instant that isn't one.
        var game = Started();
        Put(game, Cards.Named("The Mycotyrant"), 0);
        Put(game, Bear(), 0, Zone.Graveyard);
        Put(game, Bear("Bear Two"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Fungus")));
    }
}
