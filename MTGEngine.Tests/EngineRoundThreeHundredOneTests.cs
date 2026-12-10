using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and one (override batch 190):
/// Zurgo, Thunder's Decree; Critical Hit; Way of the Mind Sculptor;
/// Satoru, the Infiltrator; Mistbind Clique; and Premature Burial.
/// </summary>
public sealed class EngineRoundThreeHundredOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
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
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Zurgo, Thunder's Decree ----

    [Fact]
    public void ZurgoThundersDecreePreventsWarriorTokensFromBeingSacrificedDuringYourEndStep()
    {
        var game = Started();
        Put(game, Cards.Named("Zurgo, Thunder's Decree"), 0);
        var warrior = Put(game, new CardDefinition("Warrior", ManaCost.Free, [], ["Creature"], ["Warrior"], 1, 1, null, [], [], [], IsToken: true), 0);

        game.Emit(new StepBegan(Step.End, P0));
        Assert.False(game.Sacrifice(P0, warrior));
        Assert.Equal(Zone.Battlefield, game.State.Object(warrior).Zone);
    }

    // ---- 2. Critical Hit ----

    [Fact]
    public void CriticalHitReturnsFromGraveyardOnNaturalTwenty()
    {
        var game = Started();
        var crit = Put(game, Cards.Named("Critical Hit"), 0, Zone.Graveyard);

        game.Emit(new MTGEngine.Core.ChoiceMade(P0, "d20", "20"));
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(crit).Zone);
    }

    // ---- 3. Way of the Mind Sculptor ----

    [Fact]
    public void WayOfTheMindSculptorDrawsWhenRemovingTwoOrMoreLoyaltyCounters()
    {
        var game = Started();
        Put(game, Cards.Named("Way of the Mind Sculptor"), 0);
        var pw = Put(game, new CardDefinition(
            "Test Jace", ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Jace"], null, null, 4,
            [new LoyaltyAbility(new Fixed(-2), new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], []), 0);
        game.Emit(new CountersChanged(pw, "loyalty", 4));
        var handBefore = game.State.Player(P0).Hand.Count;

        var minusTwo = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pw);
        game.Take(minusTwo, P0);
        Settle(game);

        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
    }

    // ---- 4. Satoru, the Infiltrator ----

    [Fact]
    public void SatoruTheInfiltratorDrawsWhenUncastNontokenCreatureEnters()
    {
        var game = Started();
        Put(game, Cards.Named("Satoru, the Infiltrator"), 0);
        Settle(game);
        var handBefore = game.State.Player(P0).Hand.Count;

        Put(game, Cards.Vanilla("Uncast Bear", "{1}{G}", 2, 2), 0);
        Settle(game);

        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
    }

    // ---- 5. Mistbind Clique ----

    [Fact]
    public void MistbindCliqueTapsTargetPlayersLandsWhenFaerieChampioned()
    {
        var game = Started();
        Flush(game);
        Put(game, new CardDefinition("Sprite", ManaCost.Parse("{U}"), [], ["Creature"], ["Faerie"], 1, 1, null, [], [], []), 0);
        var f1 = Put(game, Cards.Basic("Forest"), 1);
        var f2 = Put(game, Cards.Basic("Forest"), 1);
        var clique = Put(game, Cards.Named("Mistbind Clique"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == clique), P0);
        Settle(game);

        Assert.True(game.State.Object(f1).Tapped);
        Assert.True(game.State.Object(f2).Tapped);
    }

    // ---- 6. Premature Burial ----

    [Fact]
    public void PrematureBurialDestroysNonblackCreatureEnteredSinceYourLastTurnEnded()
    {
        var game = Started();
        Flush(game);
        game.Emit(new TurnBegan(1, P0));
        var oldBear = Put(game, Cards.Vanilla("Old Bear", "{1}{G}", 2, 2), 1);

        // P1's turn: New Bear enters after P0's last turn ended.
        game.Emit(new TurnBegan(2, P1));
        var newBear = Put(game, Cards.Vanilla("New Bear", "{1}{G}", 2, 2), 1);

        // P0's next turn: Premature Burial can only target New Bear, not Old Bear.
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var burial = Put(game, Cards.Named("Premature Burial"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == burial), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(oldBear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(newBear).Zone);
    }
}
