using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-nine (override batch 178):
/// Lich's Mirror, Barrin's Unmaking, Choice of Damnations, Kamahl's Summons,
/// Kellan, Daring Traveler // Journey On, and Moonsilver Key.
/// </summary>
public sealed class EngineRoundTwoHundredEightyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Lich's Mirror ----

    [Fact]
    public void LichsMirrorReplacesLossByShufflingDrawingSevenAndSettingLifeToTwenty()
    {
        var game = Started();
        var mirror = Put(game, Cards.Named("Lich's Mirror"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var gy = Put(game, Cards.Basic("Swamp"), 0, Zone.Graveyard);

        game.ChangeLife(P0, -20, "lethal");
        Settle(game);

        Assert.False(game.State.Player(P0).Lost);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(7, game.State.Player(P0).Hand.Count);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(mirror).Zone);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.NotEqual(Zone.Graveyard, game.State.Object(gy).Zone);
    }

    // ---- 2. Barrin's Unmaking ----

    [Fact]
    public void BarrinsUnmakingBouncesPermanentSharingMostCommonColor()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Vanilla("Bear 1", "{1}{G}", 2, 2), 0);
        var greenTarget = Put(game, Cards.Vanilla("Bear 2", "{1}{G}", 2, 2), 1);
        var unmaking = Put(game, Cards.Named("Barrin's Unmaking"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == unmaking), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(greenTarget).Zone);
    }

    // ---- 3. Choice of Damnations ----

    [Fact]
    public void ChoiceOfDamnationsMakesOpponentSacrificeAllButChosenNumberWhenDeclined()
    {
        // P0 declines life loss (yes: false), P1 chooses 1.
        var game = Started(new EagerAgent(yes: false), new EagerAgent(yes: true, number: 1));
        Flush(game);
        Put(game, Cards.Vanilla("A", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Vanilla("B", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Vanilla("C", "{1}{G}", 2, 2), 1);
        var choice = Put(game, Cards.Named("Choice of Damnations"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == choice), P0);
        Settle(game);

        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1));
    }

    // ---- 4. Kamahl's Summons ----

    [Fact]
    public void KamahlsSummonsMakesBearTokensForRevealedCreatures()
    {
        var game = Started(new EagerAgent(yes: true), new EagerAgent(yes: false));
        Flush(game);
        Put(game, Cards.Vanilla("Bear 1", "{1}{G}", 2, 2), 0, Zone.Hand);
        Put(game, Cards.Vanilla("Bear 2", "{1}{G}", 2, 2), 0, Zone.Hand);
        var summons = Put(game, Cards.Named("Kamahl's Summons"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == summons), P0);
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Bear")));
    }

    // ---- 5. Kellan, Daring Traveler // Journey On ----

    [Fact]
    public void JourneyOnCreatesOnePlusArtifactOpponentsMapTokens()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Named("Lens of Clarity"), 1);
        var kellan = Put(game, Cards.Named("Kellan, Daring Traveler // Journey On"), 0, Zone.Hand);

        var castAdventure = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == kellan && x.Alternative == Game.BackFaceCast);
        Assert.NotNull(castAdventure);
        game.Take(castAdventure, P0);
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Map")));
        Assert.Equal(Zone.Exile, game.State.Object(kellan).Zone);
    }

    // ---- 6. Moonsilver Key ----

    [Fact]
    public void MoonsilverKeyFindsArtifactWithManaAbility()
    {
        var game = Started();
        Flush(game);
        var key = Put(game, Cards.Named("Moonsilver Key"), 0);
        var manaRock = Put(game, Cards.Named("Spectral Searchlight"), 0, Zone.Library);

        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == key);
        game.Take(activate, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(key).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(manaRock).Zone);
    }
}
