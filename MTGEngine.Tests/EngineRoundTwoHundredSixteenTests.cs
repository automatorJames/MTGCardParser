using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixteen: suspend x, and "whenever a time counter is removed from this card while it's exiled" (override batch 111).
/// </summary>
public sealed class EngineRoundTwoHundredSixteenTests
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

    static Game Islands(IDecisionMaker first) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), first, new PassiveAgent(), 0);

    [Theory]
    [InlineData(5, 1)]
    [InlineData(7, 3)]
    public void AeonChronicleIsSuspendedForX(int islands, int most)
    {
        var game = Islands(new PassiveAgent());
        for (var i = 0; i < islands; i++)
            Put(game, Cards.Basic("Island"), 0);
        var chronicler = Put(game, Cards.Named("Aeon Chronicler"), 0, Zone.Hand);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var suspend = Assert.Single(game.LegalActions(P0), x => x is CastSpell { Alternative: Game.SuspendCast } cast && cast.Card == chronicler);

        game.Take(suspend, P0);

        Assert.Equal(Zone.Exile, Where(game, chronicler));
        var counters = game.State.Object(chronicler).CountersOf("time");
        Assert.InRange(counters, 1, most);
        Assert.Equal(4 + counters, game.State.Battlefield.Count(x => x.Card.Name == "Island" && x.Tapped));
    }

    [Fact]
    public void SuspendXNeedsManaForOneTimeCounter()
    {
        var game = Islands(new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        var chronicler = Put(game, Cards.Named("Aeon Chronicler"), 0, Zone.Hand);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell { Alternative: Game.SuspendCast } cast && cast.Card == chronicler);
    }

    [Fact]
    public void RoilingHorrorDrainsAsATimeCounterComesOffInExile()
    {
        var game = Islands(new GreedyAgent(attacks: false));
        var horror = Put(game, Cards.Named("Roiling Horror"), 0, Zone.Exile);
        game.Emit(new CountersChanged(horror, "time", 3));

        game.PlayTurn(P0);

        Assert.Equal(2, game.State.Object(horror).CountersOf("time"));
        Assert.Equal(19, game.P1().Life);
        Assert.Equal(21, game.P0().Life);
    }

    [Fact]
    public void ATimeCounterOffAnotherCardDoesNotTriggerIt()
    {
        var game = Islands(new GreedyAgent(attacks: false));
        Put(game, Cards.Named("Roiling Horror"), 0, Zone.Exile);
        var bolt = Put(game, Cards.Named("Rift Bolt"), 0, Zone.Exile);
        game.Emit(new CountersChanged(bolt, "time", 3));

        game.PlayTurn(P0);

        Assert.Equal(20, game.P1().Life);
    }
}
