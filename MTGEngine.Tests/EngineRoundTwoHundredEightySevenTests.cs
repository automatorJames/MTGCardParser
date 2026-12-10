using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-seven (override batch 176):
/// <c>ChangeLifeTotal</c> bar (Platinum Emperion), Conspire granted to red/green instants and sorceries (Wort, the Raidmother),
/// egg-counter exile return (Darigaaz Reincarnated), Prepare // Fight, Invert // Invent, Doppelgang, Spectral Searchlight, and Lens of Clarity.
/// </summary>
public sealed class EngineRoundTwoHundredEightySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, int choice = 0, int? xChoice = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(xChoice ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne asked => new DecisionResponse(Math.Clamp(choice, 0, Math.Max(0, asked.Options.Count - 1))),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Platinum Emperion: ChangeLifeTotal bar ----

    [Fact]
    public void PlatinumEmperionPreventsLifeGainLifeLossAndPayingLife()
    {
        var game = Started();
        Put(game, Cards.Named("Platinum Emperion"), 0);

        game.ChangeLife(P0, 5, "test gain");
        game.ChangeLife(P0, -5, "test loss");
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.True(game.CantPayLife(P0));
    }

    // ---- 2. Wort, the Raidmother: tokens + Conspire on red/green instant ----

    [Fact]
    public void WortCreatesTwoGoblinsAndGivesRedInstantConspire()
    {
        var game = Started();
        Flush(game);
        var wort = Put(game, Cards.Named("Wort, the Raidmother"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wort), P0);
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Goblin")));

        // Cast Lightning Bolt: EagerAgent accepts Conspire, tapping the two red/green Goblin tokens to copy it (6 damage total!).
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        Assert.Equal(14, game.State.Player(P1).Life);
    }

    // ---- 3. Darigaaz Reincarnated: exile with 3 egg counters, return after 3 upkeeps ----

    [Fact]
    public void DarigaazExilesWithThreeEggCountersAndReturnsAfterThreeUpkeeps()
    {
        var game = Started();
        var darigaaz = Put(game, Cards.Named("Darigaaz Reincarnated"), 0);

        game.MoveToZone(darigaaz, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(darigaaz).Zone);
        Assert.Equal(3, game.State.Object(darigaaz).CountersOf("egg"));

        for (var i = 0; i < 2; i++)
        {
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);
            Assert.Equal(Zone.Exile, game.State.Object(darigaaz).Zone);
            Assert.Equal(2 - i, game.State.Object(darigaaz).CountersOf("egg"));
        }

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(darigaaz).Zone);
    }

    // ---- 4. Prepare // Fight: back half fights target creatures ----

    [Fact]
    public void FightAftermathMakesTargetCreaturesFight()
    {
        var game = Started();
        Flush(game);
        var big = Put(game, Cards.Vanilla("Big", "{3}{G}", 4, 4), 0);
        var small = Put(game, Cards.Vanilla("Small", "{1}{G}", 2, 2), 1);
        var prepFight = Put(game, Cards.Named("Prepare // Fight"), 0, Zone.Graveyard);

        var castFight = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == prepFight && x.Alternative != -1);
        Assert.NotNull(castFight);
        game.Take(castFight, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(big).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(small).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(prepFight).Zone);
    }

    // ---- 5. Invert // Invent: back half searches for an instant and a sorcery ----

    [Fact]
    public void InventFindsAnInstantAndASorceryFromLibrary()
    {
        var game = Started();
        Flush(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var wish = Put(game, Cards.Named("Wish"), 0, Zone.Library);
        var inv = Put(game, Cards.Named("Invert // Invent"), 0, Zone.Hand);

        var castInvent = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == inv && x.Alternative == Game.BackFaceCast);
        Assert.NotNull(castInvent);
        game.Take(castInvent, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(wish).Zone);
    }

    // ---- 6. Doppelgang: X=2 creates 2 copies of each of 2 target permanents ----

    [Fact]
    public void DoppelgangCreatesXCopiesOfEachOfXTargetPermanents()
    {
        var game = Started(new EagerAgent(yes: true, xChoice: 2));
        Flush(game);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Basic("Island"), 0);
        var doppelgang = Put(game, Cards.Named("Doppelgang"), 0, Zone.Hand);

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == doppelgang);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(4, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken));
    }

    // ---- 7. Spectral Searchlight: chosen player adds 1 mana of any color ----

    [Fact]
    public void SpectralSearchlightAddsOneManaToChosenPlayer()
    {
        var game = Started(new EagerAgent(yes: true, choice: 0));
        var searchlight = Put(game, Cards.Named("Spectral Searchlight"), 0);
        var poolBefore = game.State.Player(P0).Pool.Total;

        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == searchlight);
        game.Take(activate, P0);
        Settle(game);

        Assert.Equal(poolBefore + 1, game.State.Player(P0).Pool.Total);
    }

    // ---- 8. Lens of Clarity: resolves and sits on battlefield cleanly ----

    [Fact]
    public void LensOfClarityEntersBattlefieldCleanly()
    {
        var game = Started();
        Flush(game);
        var lens = Put(game, Cards.Named("Lens of Clarity"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == lens), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(lens).Zone);
    }
}
