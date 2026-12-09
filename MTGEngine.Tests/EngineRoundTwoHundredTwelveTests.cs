using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twelve: override batch 107, odd and even counts, and a permanent put into a graveyard this turn.
/// </summary>
public sealed class EngineRoundTwoHundredTwelveTests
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

    [Theory]
    [InlineData(0, 1, true, 20)]
    [InlineData(1, 2, false, 12)]
    public void SabSunenDrawsOnOddAndAttacksOnEven(int before, int after, bool drew, int life)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(), new EagerAgent(), 0);
        var sabSunen = Put(game, Cards.Named("Sab-Sunen, Luxa Embodied"), 0);
        if (before > 0)
            game.Emit(new CountersChanged(sabSunen, "+1/+1", before));
        game.PlayTurn(P0);

        Assert.Equal(after, game.State.Object(sabSunen).CountersOf("+1/+1"));
        Assert.Equal(drew, game.State.LastTurnEventList.Concat(game.State.ThisTurnEventList).OfType<Drew>().Count(x => x.Player == P0) >= 2);
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChaosLordChangesHandsWhenThePermanentsAreEven(bool even)
    {
        var game = Started();
        var lord = Put(game, Cards.Named("Chaos Lord"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        if (!even)
            Put(game, Cards.Basic("Forest"), 1);
        Assert.Equal(even ? 2 : 3, game.State.Battlefield.Count());

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(even ? P1 : P0, game.State.Object(lord).Controller);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void AshenReaperGrowsWhenAPermanentWentToAGraveyard(bool died, int counters)
    {
        var game = Started();
        var reaper = Put(game, Cards.Named("Invasion of Azgol // Ashen Reaper").Back, 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        if (died)
            game.Destroy(forest);
        Settle(game);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(counters, game.State.Object(reaper).CountersOf("+1/+1"));
    }
}
