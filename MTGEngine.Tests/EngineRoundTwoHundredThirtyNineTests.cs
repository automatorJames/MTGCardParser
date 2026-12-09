using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and thirty-nine: turn history (override batch 134) — the distinct creatures that dealt you
/// damage, the battlefield as the turn began, regenerations, and the damage other sources with a name dealt.
/// </summary>
public sealed class EngineRoundTwoHundredThirtyNineTests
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static void EndStep(Game game, PlayerId player)
    {
        game.Emit(new StepBegan(Step.End, player));
        Settle(game);
    }

    /// <summary>A turn of <paramref name="player"/>'s begins, as <see cref="Game.PlayTurn"/> begins one, without playing its steps.</summary>
    static void TurnBegins(Game game, PlayerId player)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))]));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    // --- Inferno Trap ----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, 1, true)]
    [InlineData(1, 2, false)]
    [InlineData(1, 1, false)]
    public void InfernoTrapCostsRedOnceTwoCreaturesHaveDealtYouDamage(int creatures, int hitsEach, bool cheap)
    {
        var game = Started();
        Put(game, Cards.Basic("Mountain"), 0);
        for (var i = 0; i < creatures; i++)
        {
            var attacker = Put(game, Bear($"Attacker {i}"), 1);
            // A creature that hits twice (first strike and regular damage) is still one creature.
            for (var hit = 0; hit < hitsEach; hit++)
                game.Emit(new DamageDealt(attacker, TargetRef.Of(P0), 1, true));
        }
        var trap = Put(game, Cards.Named("Inferno Trap"), 0, Zone.Hand);

        Assert.Equal(cheap, CanCast(game, trap));
    }

    [Fact]
    public void InfernoTrapCastForRedDealsFourDamage()
    {
        var game = Started();
        Put(game, Cards.Basic("Mountain"), 0);
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Cards.Vanilla("Wall", "{3}", 0, 4), 1);
        game.Emit(new DamageDealt(first, TargetRef.Of(P0), 2, true));
        game.Emit(new DamageDealt(second, TargetRef.Of(P0), 1, false));
        var trap = Put(game, Cards.Named("Inferno Trap"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == trap), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, trap));
        Assert.Contains(new[] { first, second }, x => Where(game, x) == Zone.Graveyard);
    }

    // --- Power Surge -----------------------------------------------------------------------------------------------------

    [Fact]
    public void PowerSurgeCountsTheLandsUntappedAsTheTurnBeganNotAfterItsUntapStep()
    {
        var game = Started();
        Put(game, Cards.Named("Power Surge"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 1);
        for (var i = 0; i < 2; i++)
            game.Emit(new Tapped(Put(game, Cards.Basic("Plains"), 1)));
        // An untapped creature isn't a land, and the other player's lands aren't theirs.
        Put(game, Bear(), 1);
        Put(game, Cards.Basic("Forest"), 0);

        game.PlayTurn(P1);

        // Three untapped lands as the turn began; the two that untapped in its untap step don't count.
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    // --- Spiny Starfish --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void SpinyStarfishMakesAStarfishForEachTimeItRegeneratedThisTurn(int regenerations, int tokens)
    {
        var game = Started();
        var starfish = Put(game, Cards.Named("Spiny Starfish"), 0);
        for (var i = 0; i < regenerations; i++)
        {
            game.Emit(new CountersChanged(starfish, "regeneration-shield", 1));
            Assert.True(game.Destroy(starfish));
            Assert.Equal(Zone.Battlefield, Where(game, starfish));
        }

        EndStep(game, P1);

        Assert.Equal(tokens, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Starfish")));
    }

    [Fact]
    public void SpinyStarfishForgetsLastTurnsRegenerations()
    {
        var game = Started();
        var starfish = Put(game, Cards.Named("Spiny Starfish"), 0);
        game.Emit(new CountersChanged(starfish, "regeneration-shield", 1));
        game.Destroy(starfish);

        TurnBegins(game, P1);
        EndStep(game, P1);

        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
    }

    // --- Blazing Effigy --------------------------------------------------------------------------------------------------

    [Fact]
    public void BlazingEffigyAddsTheDamageOtherEffigiesDealtItThisTurn()
    {
        var game = Started();
        var giant = Put(game, Cards.Vanilla("Giant", "{6}{G}", 12, 12), 0);
        var first = Put(game, Cards.Named("Blazing Effigy"), 0);
        var second = Put(game, Cards.Named("Blazing Effigy"), 1);
        var bear = Put(game, Bear(), 1);
        // Damage from a source with another name doesn't count.
        game.Emit(new DamageDealt(bear, TargetRef.Of(second), 1, false));

        // The first dies with no damage on it: 3 to the only creature the other player controls, the second effigy.
        Assert.True(game.Destroy(first));
        Settle(game);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, second));
        // The second dies having been dealt 3 by another effigy: 3 plus 3 to the giant (the bear's 1 isn't counted).
        Assert.Equal(6, game.State.Object(giant).Damage);
    }

    [Fact]
    public void BlazingEffigyAloneDealsThree()
    {
        var game = Started();
        var giant = Put(game, Cards.Vanilla("Giant", "{6}{G}", 12, 12), 1);
        var effigy = Put(game, Cards.Named("Blazing Effigy"), 0);
        game.Emit(new DamageDealt(giant, TargetRef.Of(effigy), 2, true));

        Assert.True(game.Destroy(effigy));
        Settle(game);

        Assert.Equal(3, game.State.Object(giant).Damage);
    }

    // --- Keldon Twilight -------------------------------------------------------------------------------------------------

    [Fact]
    public void KeldonTwilightSacrificesOnlyACreatureControlledSinceTheTurnBegan()
    {
        var game = Started();
        Put(game, Cards.Named("Keldon Twilight"), 0);
        var old = Put(game, Bear("Old"), 0);
        var taken = Put(game, Bear("Taken"), 1);
        TurnBegins(game, P0);
        var fresh = Put(game, Bear("Fresh"), 0);
        game.Emit(new ControlChanged(taken, P0));

        EndStep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, old));
        Assert.Equal(Zone.Battlefield, Where(game, fresh));
        Assert.Equal(Zone.Battlefield, Where(game, taken));
    }

    [Fact]
    public void KeldonTwilightSparesCreaturesThatArrivedThisTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Keldon Twilight"), 0);
        TurnBegins(game, P0);
        var fresh = Put(game, Bear("Fresh"), 0);

        EndStep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, fresh));
    }

    [Fact]
    public void KeldonTwilightDoesNothingIfACreatureAttackedThisTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Keldon Twilight"), 0);
        var old = Put(game, Bear("Old"), 0);
        var raider = Put(game, Bear("Raider"), 1);
        TurnBegins(game, P0);
        // Any player's creature attacking counts.
        game.Emit(new AttackersDeclared(P1, [raider]));

        EndStep(game, P0);

        Assert.Equal(Zone.Battlefield, Where(game, old));
    }

    [Fact]
    public void KeldonTwilightMakesTheEndStepsPlayerSacrifice()
    {
        var game = Started();
        Put(game, Cards.Named("Keldon Twilight"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        TurnBegins(game, P1);

        EndStep(game, P1);

        Assert.Equal(Zone.Battlefield, Where(game, mine));
        Assert.Equal(Zone.Graveyard, Where(game, theirs));
    }
}
