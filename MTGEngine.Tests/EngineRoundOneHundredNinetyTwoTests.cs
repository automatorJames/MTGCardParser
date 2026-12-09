using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-two: the lands that enter tapped unless something holds, cycle by cycle.
/// </summary>
public sealed class EngineRoundOneHundredNinetyTwoTests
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

    // Each land with what's on the battlefield first (names, comma-separated, "" for nothing), and whether it enters tapped.
    [Theory]
    [InlineData("Glacial Fortress", "Plains", false)]
    [InlineData("Glacial Fortress", "Forest", true)]
    [InlineData("Seachrome Coast", "Forest,Forest", false)]
    [InlineData("Seachrome Coast", "Forest,Forest,Forest", true)]
    [InlineData("Deserted Beach", "Forest,Forest", false)]
    [InlineData("Deserted Beach", "Forest", true)]
    [InlineData("Sunken Hollow", "Forest,Forest", false)]
    [InlineData("Sunken Hollow", "Forest", true)]
    [InlineData("Castle Ardenvale", "Plains", false)]
    [InlineData("Castle Ardenvale", "Forest", true)]
    [InlineData("Lair of the Hydra", "Forest", false)]
    [InlineData("Lair of the Hydra", "Forest,Forest", true)]
    [InlineData("Scoured Barrens", "", true)]
    [InlineData("Port Town", "", true)]
    public void LandsEnterTappedUnlessTheirConditionHolds(string land, string inPlay, bool tapped)
    {
        var game = Started(new EagerAgent(false));
        foreach (var name in inPlay.Split(',', StringSplitOptions.RemoveEmptyEntries))
            Put(game, Cards.Named(name), 0);
        var entering = Put(game, Cards.Named(land), 0, Zone.Hand);

        game.MoveToZone(entering, Zone.Battlefield, P0);

        Assert.Equal(tapped, game.State.Object(entering).Tapped);
    }

    [Theory]
    [InlineData(true, false, 18)]
    [InlineData(false, true, 20)]
    public void HallowedFountainEntersUntappedForTwoLife(bool pay, bool tapped, int life)
    {
        var game = Started(new EagerAgent(pay));
        var fountain = Put(game, Cards.Named("Hallowed Fountain"), 0, Zone.Hand);

        game.MoveToZone(fountain, Zone.Battlefield, P0);

        Assert.Equal(tapped, game.State.Object(fountain).Tapped);
        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(true, false, 18)]
    [InlineData(false, true, 20)]
    public void MultiversalPassageEntersUntappedForTwoLife(bool pay, bool tapped, int life)
    {
        var game = Started(new EagerAgent(pay));
        var passage = Put(game, Cards.Named("Multiversal Passage"), 0, Zone.Hand);

        game.MoveToZone(passage, Zone.Battlefield, P0);

        Assert.Equal(tapped, game.State.Object(passage).Tapped);
        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TheoristsSanctumEntersUntappedOnlyIfAJaceIsBeheld(bool jace, bool tapped)
    {
        var game = Started();
        if (jace)
            Put(game, Cards.Named("Jace Beleren"), 0);
        var sanctum = Put(game, Cards.Named("Theorist's Sanctum"), 0, Zone.Hand);

        game.MoveToZone(sanctum, Zone.Battlefield, P0);

        Assert.Equal(tapped, game.State.Object(sanctum).Tapped);
    }
}
