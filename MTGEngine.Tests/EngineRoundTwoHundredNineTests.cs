using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and nine: override batch 105, sentences the parse dropped.
/// </summary>
public sealed class EngineRoundTwoHundredNineTests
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

    [Fact]
    public void InfernoOfTheStarMountsDealsTwentyWhenItsPowerBecomesTwentyThisWay()
    {
        var game = Started();
        var inferno = Put(game, Cards.Named("Inferno of the Star Mounts"), 0);
        var start = Characteristics.Of(game.State, game.State.Object(inferno)).Power;
        game.Emit(new ManaAdded(P0, Color.Red, 30));

        for (var power = start; power < 19; power++)
        {
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == inferno), P0);
            Settle(game);
        }
        Assert.Equal(19, Characteristics.Of(game.State, game.State.Object(inferno)).Power);
        Assert.Equal(20, game.State.Player(P1).Life);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == inferno), P0);
        Settle(game);
        Assert.Equal(0, game.State.Player(P1).Life);
    }
    [Theory]
    [InlineData("Training Grounds")]
    [InlineData("Heartstone")]
    public void AbilityCostReductionsLeaveOneMana(string reducer)
    {
        var healer = Cards.Vanilla("Healer", "{1}", 1, 1) with { Abilities = [new ActivatedAbility([new PayMana(["{2}"])], new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))] };
        var game = Started();
        var mine = Put(game, healer, 0);
        Put(game, Cards.Named(reducer), 0);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == mine);

        Put(game, Cards.Basic("Plains"), 0);

        Assert.Contains(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == mine);
    }
}
