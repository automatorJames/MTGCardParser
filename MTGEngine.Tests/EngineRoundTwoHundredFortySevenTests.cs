using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-seven: override batch 142, casting permissions and alternative costs: alternatives a
/// permanent grants with a once-each-turn limit and for every player's spells, any player's standing free casts (with
/// flash for that cast only, and for the first spell of a player's own turn), casts a player must make "if able", and a
/// search that casts what it finds. Found on the way: a once-each-turn permission to cast from the top of the library
/// was good any number of times.
/// </summary>
public sealed class EngineRoundTwoHundredFortySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public List<ImmutableList<TargetRef>> Searched { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: "Search: choose cards" } search)
                Searched.Add(search.Candidates);
            return decision switch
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

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static ImmutableList<CastSpell> Casts(Game game, ObjectId card, PlayerId? player = null) =>
        game.LegalActions(player ?? P0).OfType<CastSpell>().Where(x => x.Card == card).ToImmutableList();

    /// <summary>The alternative a permanent grants (numbered from 1000), if one is offered.</summary>
    static CastSpell Granted(Game game, ObjectId card, PlayerId? player = null) => Casts(game, card, player).FirstOrDefault(x => x.Alternative >= 1000);

    static CastSpell Free(Game game, ObjectId card, PlayerId? player = null) => Casts(game, card, player).FirstOrDefault(x => x.Free);

    /// <summary>Begins <paramref name="player"/>'s next turn at their first main phase.</summary>
    static void NextTurn(Game game, PlayerId player, Step step = Step.Main1)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(step, player));
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    // --- As Foretold ---------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void AsForetoldPaysZeroForASpellWithManaValueUpToItsTimeCounters(int counters, bool offered)
    {
        var game = Started();
        var foretold = Put(game, Cards.Named("As Foretold"), 0);
        game.Emit(new CountersChanged(foretold, "time", counters));
        var bear = Put(game, Bear(), 0, Zone.Hand);

        Assert.DoesNotContain(Casts(game, bear), x => x.Alternative < 1000);
        Assert.Equal(offered, Granted(game, bear) is not null);
    }

    [Fact]
    public void AsForetoldIsUsedOnceEachTurn()
    {
        var game = Started();
        var foretold = Put(game, Cards.Named("As Foretold"), 0);
        game.Emit(new CountersChanged(foretold, "time", 3));
        var first = Put(game, Bear(), 0, Zone.Hand);
        var second = Put(game, Bear("Second Bear"), 0, Zone.Hand);
        Assert.NotNull(Granted(game, second));

        game.Take(Granted(game, first), P0);
        Assert.Equal(Zone.Stack, Where(game, first));
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, first));
        Assert.Null(Granted(game, second));

        NextTurn(game, P0);
        Assert.NotNull(Granted(game, second));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void AsForetoldJudgesAnXSpellWithXAsZero(int counters, bool offered)
    {
        var game = Started();
        var foretold = Put(game, Cards.Named("As Foretold"), 0);
        game.Emit(new CountersChanged(foretold, "time", counters));
        // Mana value 1 in the hand and, cast for {0}, on the stack: X is 0.
        var hydra = Put(game, Cards.Vanilla("X Hydra", "{X}{G}", 0, 0), 0, Zone.Hand);

        var granted = Granted(game, hydra);
        Assert.Equal(offered, granted is not null);
        if (granted is null)
            return;
        game.Take(granted, P0);
        Assert.Equal(0, Assert.Single(game.State.Stack).X);
    }

    [Fact]
    public void AsForetoldIsOnlyForItsControllersSpells()
    {
        var game = Started();
        var foretold = Put(game, Cards.Named("As Foretold"), 0);
        game.Emit(new CountersChanged(foretold, "time", 3));
        Put(game, Bear(), 0);
        var theirs = Put(game, Cards.Named("Giant Growth"), 1, Zone.Hand);
        var mine = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);

        Assert.Empty(Casts(game, theirs, P1));
        Assert.NotNull(Granted(game, mine));
    }

    // --- Dream Halls ---------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Giant Growth", false)]
    [InlineData(null, false)]
    public void DreamHallsCastsASpellForADiscardThatSharesAColorWithIt(string other, bool offered)
    {
        var game = Started();
        Put(game, Cards.Named("Dream Halls"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var discarded = other is null ? (ObjectId?)null : Put(game, Cards.Named(other), 0, Zone.Hand);

        var granted = Granted(game, shock);
        Assert.Equal(offered, granted is not null);
        if (granted is null)
            return;
        game.Take(granted, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, discarded.Value));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void DreamHallsIsEveryPlayers()
    {
        var game = Started();
        Put(game, Cards.Named("Dream Halls"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);

        var granted = Granted(game, bolt, P1);
        Assert.NotNull(granted);
        game.Take(granted, P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, shock));
        Assert.Equal(17, Life(game, P0));
    }

    // --- Aluren --------------------------------------------------------------------------------------------------------

    [Fact]
    public void AlurenLetsAnyPlayerCastASmallCreatureFree()
    {
        var game = Started();
        Put(game, Cards.Named("Aluren"), 1);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var big = Put(game, Cards.Vanilla("Big", "{2}{G}{G}", 4, 4), 0, Zone.Hand);

        Assert.Null(Free(game, big));
        game.Take(Free(game, bear), P0);
        Settle(game);

        var entered = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, entered.Zone);
        Assert.Equal(P0, entered.Controller);
    }

    [Fact]
    public void AlurensFlashIsOnlyForTheFreeCast()
    {
        var game = Started();
        Put(game, Cards.Named("Aluren"), 0);
        NextTurn(game, P1);
        Flush(game);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var big = Put(game, Cards.Vanilla("Big", "{2}{G}{G}", 4, 4), 0, Zone.Hand);
        var axe = Put(game, Cards.Named("Lava Axe"), 0, Zone.Hand);

        // On the opponent's turn: the free cast as though it had flash, and not the paid one.
        Assert.Equal([true], Casts(game, bear).Select(x => x.Free));
        Assert.Empty(Casts(game, big));
        Assert.Empty(Casts(game, axe));
    }

    [Fact]
    public void AlurenJudgesAnXCreatureWithXAsZero()
    {
        var game = Started();
        Put(game, Cards.Named("Aluren"), 0);
        NextTurn(game, P1);
        var hydra = Put(game, Cards.Vanilla("X Hydra", "{X}{G}{G}{G}", 0, 0), 0, Zone.Hand);
        var bigger = Put(game, Cards.Vanilla("XX Hydra", "{X}{G}{G}{G}{G}", 0, 0), 0, Zone.Hand);

        Assert.Null(Free(game, bigger));
        game.Take(Free(game, hydra), P0);
        Assert.Equal(0, Assert.Single(game.State.Stack).X);
    }

    // --- Weftwalking ---------------------------------------------------------------------------------------------------

    [Fact]
    public void WeftwalkingMakesOnlyTheFirstSpellOfATurnFree()
    {
        var game = Started();
        Put(game, Cards.Named("Weftwalking"), 1);
        var first = Put(game, Bear(), 0, Zone.Hand);
        var second = Put(game, Bear("Second Bear"), 0, Zone.Hand);
        Assert.NotNull(Free(game, second));

        game.Take(Free(game, first), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, first));
        Assert.Null(Free(game, second));
    }

    [Fact]
    public void WeftwalkingIsOnlyDuringTheCastersOwnTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Weftwalking"), 0);
        Put(game, Bear(), 0);
        NextTurn(game, P1);
        var mine = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        var theirs = Put(game, Cards.Named("Giant Growth"), 1, Zone.Hand);

        Assert.Null(Free(game, mine));
        Assert.NotNull(Free(game, theirs, P1));
    }

    // --- Omen Machine and Wild Evocation -------------------------------------------------------------------------------

    [Fact]
    public void OmenMachineCastsTheExiledSpellFree()
    {
        var game = Started();
        Put(game, Cards.Named("Omen Machine"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);

        game.Emit(new StepBegan(Step.Draw, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void OmenMachinePutsALandOntoTheBattlefieldUnderItsOwnersControl()
    {
        var game = Started();
        Put(game, Cards.Named("Omen Machine"), 0);
        NextTurn(game, P1, Step.Draw);
        var top = game.State.Player(P1).Library[0];
        Settle(game);

        var land = game.State.Object(top);
        Assert.Equal(Zone.Battlefield, land.Zone);
        Assert.Equal(P1, land.Controller);
    }

    [Fact]
    public void OmenMachineLeavesASpellThatCantBeCastInExile()
    {
        var game = Started();
        Put(game, Cards.Named("Omen Machine"), 0);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Library);

        game.Emit(new StepBegan(Step.Draw, P0));
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, growth));
    }

    [Fact]
    public void WildEvocationMakesThePlayerCastTheRevealedCard()
    {
        var game = Started();
        Put(game, Cards.Named("Wild Evocation"), 0);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);

        // The opponent's agent answers no to everything: the cast isn't theirs to decline.
        NextTurn(game, P1, Step.Upkeep);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, shock));
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void WildEvocationPutsARevealedLandOntoTheBattlefieldUnderItsOwnersControl()
    {
        var game = Started();
        Put(game, Cards.Named("Wild Evocation"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);

        NextTurn(game, P1, Step.Upkeep);
        Settle(game);

        var land = game.State.Object(plains);
        Assert.Equal(Zone.Battlefield, land.Zone);
        Assert.Equal(P1, land.Controller);
    }

    // --- Sunforger -----------------------------------------------------------------------------------------------------

    [Fact]
    public void SunforgerCastsTheRedOrWhiteInstantItFinds()
    {
        var agent = new EagerAgent();
        var game = Started(agent);
        var bear = Put(game, Bear(), 0);
        var sunforger = Put(game, Cards.Named("Sunforger"), 0);
        game.Emit(new Attached(sunforger, bear));
        Put(game, Cards.Named("Giant Growth"), 0, Zone.Library);
        Put(game, Cards.Named("Lava Axe"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new ManaAdded(P0, Color.White, 1));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == sunforger), P0);
        Settle(game);

        Assert.Equal([TargetRef.Of(bolt)], Assert.Single(agent.Searched));
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(17, Life(game, P1));
        Assert.Null(game.State.Object(sunforger).AttachedTo);
    }

    // --- Twinning Glass -----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Shock", 18)]
    [InlineData("Lightning Bolt", 20)]
    public void TwinningGlassCastsASpellNamedLikeOneCastThisTurnFree(string inHand, int life)
    {
        var game = Started();
        var glass = Put(game, Cards.Named("Twinning Glass"), 0);
        // The opponent casts a Shock at you this turn.
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        var theirs = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        game.Take(Assert.Single(Casts(game, theirs, P1)), P1);
        Settle(game);
        Assert.Equal(18, Life(game, P0));
        var mine = Put(game, Cards.Named(inHand), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == glass), P0);
        Settle(game);

        Assert.Equal(life, Life(game, P1));
        Assert.Equal(life == 20 ? Zone.Hand : Zone.Graveyard, Where(game, mine));
    }

    // --- Found on the way ----------------------------------------------------------------------------------------------

    [Fact]
    public void BrainInAJarCastsAnInstantFromTheHandWithManaValueEqualToItsCounters()
    {
        var game = Started();
        var brain = Put(game, Cards.Named("Brain in a Jar"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == brain), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, shock));
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(Zone.Hand, Where(game, divination));
    }

    [Fact]
    public void JohannCastsFromTheTopOfTheLibraryOnlyOnceEachTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Johann, Apprentice Sorcerer"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        Flush(game);

        game.Take(Assert.Single(Casts(game, bolt)), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Empty(Casts(game, shock));
        NextTurn(game, P0);
        Assert.NotEmpty(Casts(game, shock));
    }

    [Fact]
    public void ElectrodominanceCastsASpellFromTheHandWithManaValueUpToX()
    {
        var game = Started();
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        var electrodominance = Put(game, Cards.Named("Electrodominance"), 0, Zone.Hand);

        game.Take(Casts(game, electrodominance).Single(), P0);
        Assert.Equal(1, Assert.Single(game.State.Stack).X);
        Settle(game);

        // 1 damage from x, 2 from the Shock cast free; Divination's mana value 3 is more than x.
        Assert.Equal(Zone.Graveyard, Where(game, shock));
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Hand, Where(game, divination));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, false)]
    public void ASpellOnTheStackCountsItsXInItsManaValue(int green, bool counterable)
    {
        var game = Started();
        game.Emit(new ManaAdded(P0, Color.Green, green));
        var hydra = Put(game, Cards.Vanilla("X Hydra", "{X}{G}", 0, 0), 0, Zone.Hand);
        game.Take(Casts(game, hydra).Single(), P0);
        Assert.Equal(Zone.Stack, Where(game, hydra));
        game.Emit(new ManaAdded(P1, Color.Blue, 1));
        var misstep = Put(game, Cards.Named("Minor Misstep"), 1, Zone.Hand);

        // Mana value 1 with X 0; with X 2, mana value 3, out of reach of "mana value 1 or less".
        Assert.Equal(counterable, Casts(game, misstep, P1).Count > 0);
    }

    [Fact]
    public void OmniscienceOffersTheFreeCastBesideThePaidOne()
    {
        var game = Started();
        Put(game, Cards.Named("Omniscience"), 0);
        Flush(game);
        var bear = Put(game, Bear(), 0, Zone.Hand);

        Assert.Equal([false, true], Casts(game, bear).Select(x => x.Free).Order());
    }
}
