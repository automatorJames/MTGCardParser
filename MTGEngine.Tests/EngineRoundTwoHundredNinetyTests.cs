using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety (override batch 179):
/// Samut, the Driving Force; Ravager Wurm; Ward of Bones; Wild Shape;
/// Call Damage Control; and Ertai's Familiar.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(pick is not null ? pick(one) : 0),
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

    // ---- 1. Samut, the Driving Force ----

    [Fact]
    public void SamutPumpsOtherCreaturesAndReducesNoncreatureCostsBySpeed()
    {
        var game = Started();
        var samut = Put(game, Cards.Named("Samut, the Driving Force"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var artifact = Put(game, new CardDefinition("Relic", ManaCost.Parse("{4}"), [], ["Artifact"], [], null, null, null, [], [], []), 0, Zone.Hand);

        game.Emit(new SpeedChanged(P0, 3, 1));

        var bearStats = Characteristics.Of(game.State, game.State.Object(bear));
        var samutStats = Characteristics.Of(game.State, game.State.Object(samut));
        Assert.Equal(5, bearStats.Power);
        Assert.Equal(2, bearStats.Toughness);
        Assert.Equal(4, samutStats.Power);

        // With only {1} mana, a {4} noncreature spell is castable because speed 3 reduces its cost by {3}.
        game.Emit(new ManaAdded(P0, null, 1));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == artifact);
    }

    // ---- 2. Ravager Wurm ----

    [Fact]
    public void RavagerWurmSecondModeDestroysLandWithNonManaActivatedAbility()
    {
        // Pick the "destroy target land" mode when offered.
        var game = Started(new EagerAgent(pick: one =>
        {
            var idx = one.Options.FindIndex(o => o.Contains("destroy", StringComparison.OrdinalIgnoreCase));
            return idx >= 0 ? idx : 0;
        }));
        Flush(game);

        var utilityLand = new CardDefinition("Utility Land", ManaCost.Parse(""), [], ["Land"], [], null, null, null,
            [new ActivatedAbility([new TapSelf()], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))], [], []);
        var targetLand = Put(game, utilityLand, 1);
        var wurm = Put(game, Cards.Named("Ravager Wurm"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wurm), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(targetLand).Zone);
    }

    // ---- 3. Ward of Bones ----

    [Fact]
    public void WardOfBonesBarsOpponentFromCastingCreaturesOrPlayingLandsWhenAhead()
    {
        var game = Started();
        Put(game, Cards.Named("Ward of Bones"), 0);
        Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Basic("Forest"), 1);

        var oppBearInHand = Put(game, Cards.Vanilla("Bear 2", "{1}{G}", 2, 2), 1, Zone.Hand);
        var oppLandInHand = Put(game, Cards.Basic("Forest"), 1, Zone.Hand);
        var oppInstant = Put(game, new CardDefinition("Optic", ManaCost.Parse("{U}"), [], ["Instant"], [], null, null, null, [], [], []), 1, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        Flush(game, 1);

        var legal = game.LegalActions(P1);
        Assert.DoesNotContain(legal.OfType<CastSpell>(), x => x.Card == oppBearInHand);
        Assert.DoesNotContain(legal.OfType<PlayLand>(), x => x.Card == oppLandInHand);
        Assert.Contains(legal.OfType<CastSpell>(), x => x.Card == oppInstant);
    }

    // ---- 4. Wild Shape ----

    [Fact]
    public void WildShapeTurnsTargetCreatureIntoTurtleWithHexproof()
    {
        var game = Started(new EagerAgent(pick: _ => 0));
        Flush(game);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var wildShape = Put(game, Cards.Named("Wild Shape"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wildShape), P0);
        Settle(game);

        var stats = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(1, stats.Power);
        Assert.Equal(3, stats.Toughness);
        Assert.Contains("Turtle", stats.Subtypes);
        Assert.True(stats.HasKeyword("Hexproof"));
    }

    // ---- 5. Call Damage Control ----

    [Fact]
    public void CallDamageControlReturnsUpToTwoChosenTypesFromGraveyard()
    {
        var game = Started();
        Flush(game);
        var artifact = Put(game, Cards.Named("Lens of Clarity"), 0, Zone.Graveyard);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var spell = Put(game, Cards.Named("Call Damage Control"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(artifact).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(land).Zone);
    }

    // ---- 6. Ertai's Familiar ----

    [Fact]
    public void ErtaisFamiliarMillsThreeOnPhaseOutAndCanPreventPhasingOut()
    {
        var game = Started();
        Flush(game);
        var familiar = Put(game, Cards.Named("Ertai's Familiar"), 0);
        var gyBefore = game.State.Player(P0).Graveyard.Count;

        // Activate "{U}: Until your next upkeep, this creature can't phase out."
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == familiar);
        game.Take(activate, P0);
        Settle(game);

        game.PhaseOut(familiar);
        Assert.False(game.State.Object(familiar).PhasedOut);
        Assert.Equal(gyBefore, game.State.Player(P0).Graveyard.Count);

        // Fresh Ertai's Familiar without the shield phases out and triggers mill 3.
        var familiar2 = Put(game, Cards.Named("Ertai's Familiar"), 0);
        game.PhaseOut(familiar2);
        Settle(game);

        Assert.True(game.State.Object(familiar2).PhasedOut);
        Assert.Equal(gyBefore + 3, game.State.Player(P0).Graveyard.Count);
    }
}
