using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-eight: threshold, landfall and ferocious lines folded into the lines they change (override batch 123).
/// </summary>
public sealed class EngineRoundTwoHundredTwentyEightTests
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

    static void Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    [Theory]
    [InlineData(false, 18)]
    [InlineData(true, 16)]
    public void ShowerOfCoalsDealsFourWithThreshold(bool threshold, int life)
    {
        var game = Started();
        Lands(game, "Mountain", 5);
        if (threshold)
            for (var i = 0; i < 7; i++)
                Put(game, Bear(), 0, Zone.Graveyard);
        var shower = Put(game, Cards.Named("Shower of Coals"), 0, Zone.Hand);
        Settle(game);

        Cast(game, shower);

        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(false, 19, Zone.Battlefield)]
    [InlineData(true, 17, Zone.Graveyard)]
    public void SearingBlazeDealsThreeEachWithLandfall(bool landfall, int life, Zone bearEnds)
    {
        var game = Started();
        Lands(game, "Mountain", 2);
        var bear = Put(game, Bear(), 1);
        // The lands put for the test aren't this turn's.
        game.Emit(new TurnBegan(game.State.Turn, P0));
        if (landfall)
            game.MoveToZone(Put(game, Cards.Basic("Forest"), 0, Zone.Hand), Zone.Battlefield, P0);
        var blaze = Put(game, Cards.Named("Searing Blaze"), 0, Zone.Hand);
        Settle(game);

        Cast(game, blaze);

        Assert.Equal(life, game.State.Player(P1).Life);
        Assert.Equal(bearEnds, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData(4, 5, Zone.Battlefield, Zone.Graveyard)]
    [InlineData(3, 4, Zone.Graveyard, Zone.Battlefield)]
    public void SavagePunchPumpsBeforeTheFightWhenFerocious(int mine, int theirs, Zone mineEnds, Zone theirsEnds)
    {
        var game = Started();
        Lands(game, "Forest", 2);
        var fighter = Put(game, Cards.Vanilla("Mine", "{3}", mine, mine), 0);
        var foe = Put(game, Cards.Vanilla("Theirs", "{3}", theirs, theirs), 1);
        var punch = Put(game, Cards.Named("Savage Punch"), 0, Zone.Hand);
        Settle(game);

        Cast(game, punch);

        Assert.Equal(mineEnds, game.State.Object(fighter).Zone);
        Assert.Equal(theirsEnds, game.State.Object(foe).Zone);
    }
}
