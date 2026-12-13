using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-seven (override batch 623): Karn Liberated - restart the game (RestartGame, GameRestarted):
/// every card back to its owner's library and a new hand, but the non-aura permanent cards exiled with Karn, which then enter under
/// its controller's control; the restarter takes the first turn.
/// </summary>
public sealed class EngineRoundSevenHundredThirtySevenTests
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

    static (Game Game, ObjectId Karn, ObjectId Exiled, ObjectId Aura) Setup()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var karn = Put(game, Cards.Named("Karn Liberated"), 0);
        game.Emit(new CountersChanged(karn, "loyalty", 14 - game.State.Object(karn).CountersOf("loyalty")));
        var exiled = Put(game, Creature("Their Bear", "{1}{G}", 2, 2, "Bear"), 1, Zone.Exile);
        var aura = Put(game, new CardDefinition("Their Aura", ManaCost.Parse("{W}"), [], ["Enchantment"], ["Aura"], null, null, null, [], [], [Color.White]), 1, Zone.Exile);
        var other = Put(game, Creature("Unlinked", "{1}{G}", 2, 2, "Bear"), 1, Zone.Exile);
        foreach (var id in new[] { exiled, aura })
            game.Emit(new ExiledWith(new ExileLink(karn, game.State.Object(karn).ZoneChangeCount, id, game.State.Object(id).ZoneChangeCount)));
        Put(game, Creature("Mine", "{G}", 1, 1, "Elf"), 0);
        game.Emit(new LifeChanged(P0, -13, "test"));
        game.Emit(new LifeChanged(P1, -5, "test"));
        Settle(game);
        return (game, karn, exiled, aura);
    }

    static void Ultimate(Game game, ObjectId karn) =>
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == karn && x.Text.Contains("14")), P0);

    [Fact]
    public void TheGameBeginsAgainWithKarnsExiledPermanentCardsUnderItsController()
    {
        var (game, karn, _, _) = Setup();
        var owned = game.State.Objects.Values.Count(x => !x.IsToken && x.Zone != Zone.Command);

        Ultimate(game, karn);
        Settle(game);

        var state = game.State;
        Assert.Equal(0, state.Turn);
        Assert.Equal(20, state.Player(P0).Life);
        Assert.Equal(20, state.Player(P1).Life);
        Assert.Equal(7, state.Player(P0).Hand.Count);
        Assert.Equal(7, state.Player(P1).Hand.Count);
        var bear = Assert.Single(state.Battlefield);
        Assert.Equal("Their Bear", bear.Card.Name);
        Assert.Equal(P0, bear.Controller);
        Assert.Equal(P1, bear.Owner);
        Assert.Equal(owned, state.Objects.Count);
        Assert.Empty(state.Player(P0).Exile.Concat(state.Player(P1).Exile));
        Assert.Empty(state.Player(P0).Graveyard.Concat(state.Player(P1).Graveyard));
        Assert.Contains(state.Objects.Values, x => x.Card.Name == "Karn Liberated" && x.Zone is Zone.Library or Zone.Hand);
        Assert.Contains(state.Objects.Values, x => x.Card.Name == "Their Aura" && x.Zone is Zone.Library or Zone.Hand && x.Owner == P1);
        Assert.Contains(state.Objects.Values, x => x.Card.Name == "Unlinked" && x.Zone is Zone.Library or Zone.Hand && x.Owner == P1);
    }

    [Fact]
    public void NotWithoutFourteenLoyalty()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var karn = Put(game, Cards.Named("Karn Liberated"), 0);
        game.Emit(new CountersChanged(karn, "loyalty", 13 - game.State.Object(karn).CountersOf("loyalty")));
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == karn && x.Text.Contains("14"));
    }

    [Fact]
    public void TheRestarterTakesTheFirstTurn()
    {
        var game = Started(new PassiveAgent(), new EagerAgent(yesNo: _ => true));
        var karn = Put(game, Cards.Named("Karn Liberated"), 1);
        game.Emit(new CountersChanged(karn, "loyalty", 14 - game.State.Object(karn).CountersOf("loyalty")));
        game.Emit(new TurnBegan(1, P1, false));
        game.Emit(new StepBegan(Step.Main1, P1));
        Settle(game);

        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == karn && x.Text.Contains("14")), P1);
        Settle(game);
        game.Run(maxTurns: 3);

        var turns = game.State.GameEventList.OfType<TurnBegan>().ToList();
        Assert.Equal(P1, turns.First(x => x.Turn == 1).Player);
        Assert.Equal(P0, turns.First(x => x.Turn == 2).Player);
    }
}
