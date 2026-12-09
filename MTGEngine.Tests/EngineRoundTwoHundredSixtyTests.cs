using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty: override batch 155 — meld (two cards of a meld pair, both owned and controlled,
/// exiled and put onto the battlefield as one permanent; both cards go wherever it goes) and phasing (both ways at once,
/// and permanents that can't phase in or out for a while).
/// </summary>
public sealed class EngineRoundTwoHundredSixtyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    const string Gisela = "Gisela, the Broken Blade // Brisela, Voice of Nightmares";
    const string Bruna = "Bruna, the Fading Light // Brisela, Voice of Nightmares";
    const string GrafRats = "Graf Rats // Chittering Host";
    const string Scavengers = "Midnight Scavengers // Chittering Host";
    const string Battlements = "Hanweir Battlements // Hanweir, the Writhing Township";
    const string Garrison = "Hanweir Garrison // Hanweir, the Writhing Township";
    const string Titania = "Titania, Voice of Gaea // Titania, Gaea Incarnate";
    const string Argoth = "Argoth, Sanctum of Nature // Titania, Gaea Incarnate";

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number (or the smallest), the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, bool low = false) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: low ? asked.Min : asked.Max),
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

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static GameObject Melded(Game game, string face) => game.State.Battlefield.SingleOrDefault(x => x.Card.Name == face);

    static void AtStep(Game game, Step step, PlayerId player)
    {
        game.Emit(new StepBegan(step, player));
        Settle(game);
    }

    // ---- Meld ------------------------------------------------------------------------------------------------------

    [Fact]
    public void GiselaAndBrunaMeldIntoBriselaAtYourEndStep()
    {
        var game = Started();
        var gisela = Put(game, Cards.Named(Gisela), 0);
        var bruna = Put(game, Cards.Named(Bruna), 0);

        // Not at an opponent's end step.
        AtStep(game, Step.End, P1);
        Assert.Null(Melded(game, "Brisela, Voice of Nightmares"));
        Assert.Equal(Zone.Battlefield, game.State.Object(bruna).Zone);

        AtStep(game, Step.End, P0);
        var brisela = Melded(game, "Brisela, Voice of Nightmares");
        Assert.NotNull(brisela);
        Assert.Equal(gisela, brisela.Id);
        // One permanent: Bruna is no object of its own while melded.
        Assert.Null(game.State.Object(bruna));
        Assert.Single(game.State.Battlefield, x => x.Controller == P0);

        var traits = Characteristics.Of(game.State, brisela);
        Assert.Equal(9, traits.Power);
        Assert.Equal(10, traits.Toughness);
        foreach (var keyword in new[] { "Flying", "FirstStrike", "Vigilance", "Lifelink" })
            Assert.True(traits.HasKeyword(keyword), keyword);
        Assert.Contains("Legendary", traits.Supertypes);
        Assert.Equal([Color.White], traits.Colors);
        // Its mana value is its halves' together: {2}{W}{W} and {5}{W}{W}.
        Assert.Equal(11, brisela.Card.ManaCost.ManaValue);
        // A melded permanent doesn't transform.
        Assert.False(game.Transform(gisela));
        Assert.Equal("Brisela, Voice of Nightmares", game.State.Object(gisela).Card.Name);
    }

    [Fact]
    public void MeldNeedsYouToOwnAndControlBothHalves()
    {
        // Bruna controlled but not owned.
        var game = Started();
        Put(game, Cards.Named(Gisela), 0);
        var borrowed = Put(game, Cards.Named(Bruna), 1);
        game.Emit(new ControlChanged(borrowed, P0));
        AtStep(game, Step.End, P0);
        Assert.Null(Melded(game, "Brisela, Voice of Nightmares"));
        Assert.Equal(Zone.Battlefield, game.State.Object(borrowed).Zone);

        // Gisela alone.
        game = Started();
        var alone = Put(game, Cards.Named(Gisela), 0);
        AtStep(game, Step.End, P0);
        Assert.Null(Melded(game, "Brisela, Voice of Nightmares"));
        Assert.Equal(Zone.Battlefield, game.State.Object(alone).Zone);

        // A creature of another name doesn't meld.
        game = Started();
        Put(game, Cards.Named(Gisela), 0);
        Put(game, Bear("Bruna, Light of Alabaster"), 0);
        AtStep(game, Step.End, P0);
        Assert.Null(Melded(game, "Brisela, Voice of Nightmares"));
    }

    [Fact]
    public void BothCardsGoToTheGraveyardWhenTheMeldedPermanentDies()
    {
        var game = Started();
        var gisela = Put(game, Cards.Named(Gisela), 0);
        var bruna = Put(game, Cards.Named(Bruna), 0);
        AtStep(game, Step.End, P0);
        Assert.NotNull(Melded(game, "Brisela, Voice of Nightmares"));

        game.Destroy(gisela);
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Controller == P0);
        var graveyard = game.State.Player(P0).Graveyard.Select(x => game.State.Object(x).Card.Name).ToList();
        Assert.Contains(Gisela, graveyard);
        Assert.Contains(Bruna, graveyard);
        Assert.Equal(Zone.Graveyard, game.State.Object(bruna).Zone);
        Assert.Null(game.State.Object(gisela).MeldedWith);
    }

    [Fact]
    public void BothCardsGoToTheHandWhenTheMeldedPermanentIsBounced()
    {
        var game = Started();
        var gisela = Put(game, Cards.Named(Gisela), 0);
        var bruna = Put(game, Cards.Named(Bruna), 0);
        AtStep(game, Step.End, P0);
        var hand = game.State.Player(P0).Hand.Count;

        game.MoveToZone(gisela, Zone.Hand);
        Settle(game);

        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
        Assert.Equal(Zone.Hand, game.State.Object(gisela).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(bruna).Zone);
        Assert.Equal(Bruna, game.State.Object(bruna).Card.Name);
        Assert.Equal(Gisela, game.State.Object(gisela).Card.Name);
    }

    [Fact]
    public void GrafRatsMeldIntoChitteringHostAtBeginningOfCombat()
    {
        var game = Started();
        var rats = Put(game, Cards.Named(GrafRats), 0);
        Put(game, Cards.Named(Scavengers), 0);
        var bear = Put(game, Bear(), 0);

        AtStep(game, Step.BeginCombat, P1);
        Assert.Null(Melded(game, "Chittering Host"));

        AtStep(game, Step.BeginCombat, P0);
        var host = Melded(game, "Chittering Host");
        Assert.NotNull(host);
        Assert.Equal(rats, host.Id);
        var traits = Characteristics.Of(game.State, host);
        Assert.Equal(5, traits.Power);
        Assert.Equal(6, traits.Toughness);
        Assert.True(traits.HasKeyword("Haste"));
        Assert.True(traits.HasKeyword("Menace"));
        Assert.Equal([Color.Black], traits.Colors);
        // {1}{B} and {4}{B}.
        Assert.Equal(7, host.Card.ManaCost.ManaValue);
        // "When this creature enters, other creatures you control get +1/+0 and gain menace until end of turn."
        var bearTraits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(3, bearTraits.Power);
        Assert.True(bearTraits.HasKeyword("Menace"));
    }

    [Fact]
    public void HanweirBattlementsMeldsWhenActivatedAndBothGoOnTopOfTheLibraryTogether()
    {
        var game = Started();
        var battlements = Put(game, Cards.Named(Battlements), 0);
        var garrison = Put(game, Cards.Named(Garrison), 0);
        Flush(game);
        var meld = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == battlements).OrderByDescending(x => x.Index).First();
        game.Take(meld, P0);
        Settle(game);

        var township = Melded(game, "Hanweir, the Writhing Township");
        Assert.NotNull(township);
        var traits = Characteristics.Of(game.State, township);
        Assert.Equal(7, traits.Power);
        Assert.Equal(4, traits.Toughness);
        Assert.True(traits.IsCreature);
        Assert.DoesNotContain("Land", traits.Types);
        Assert.Equal([Color.Red], traits.Colors);
        // A land's {0} and {2}{R}.
        Assert.Equal(3, township.Card.ManaCost.ManaValue);
        Assert.True(traits.HasKeyword("Haste"));

        game.MoveToZone(battlements, Zone.Library, position: 0);
        var library = game.State.Player(P0).Library;
        Assert.Equal([battlements, garrison], library.Take(2));
        Assert.Equal(Garrison, game.State.Object(garrison).Card.Name);
    }

    [Fact]
    public void HanweirBattlementsAloneExilesNothing()
    {
        var game = Started();
        var battlements = Put(game, Cards.Named(Battlements), 0);
        Flush(game);
        var meld = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == battlements).OrderByDescending(x => x.Index).First();
        game.Take(meld, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(battlements).Zone);
        Assert.Null(Melded(game, "Hanweir, the Writhing Township"));
    }

    [Fact]
    public void TitaniaMeldsWithFourLandCardsInYourGraveyard()
    {
        var game = Started();
        var forests = Enumerable.Range(0, 4).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard)).ToList();
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Named(Titania), 0);
        Put(game, Cards.Named(Argoth), 0);

        AtStep(game, Step.Upkeep, P0);
        var incarnate = Melded(game, "Titania, Gaea Incarnate");
        Assert.NotNull(incarnate);
        // "When titania enters, return all land cards from your graveyard to the battlefield tapped."
        Assert.All(forests, x => Assert.True(game.State.Object(x) is { Zone: Zone.Battlefield, Tapped: true }));
        // "Power and toughness each equal to the number of lands you control": the two forests there and the four returned (Argoth is in Titania).
        var traits = Characteristics.Of(game.State, game.State.Object(incarnate.Id));
        Assert.Equal(6, traits.Power);
        Assert.Equal(6, traits.Toughness);
        Assert.Equal([Color.Green], traits.Colors);
    }

    [Fact]
    public void TitaniaDoesNotMeldWithThreeLandCardsInYourGraveyard()
    {
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var titania = Put(game, Cards.Named(Titania), 0);
        var argoth = Put(game, Cards.Named(Argoth), 0);

        AtStep(game, Step.Upkeep, P0);
        Assert.Null(Melded(game, "Titania, Gaea Incarnate"));
        Assert.Equal(Zone.Battlefield, game.State.Object(titania).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(argoth).Zone);
    }

    // ---- Phasing ---------------------------------------------------------------------------------------------------

    [Fact]
    public void TimeAndTidePhasesInAndOutSimultaneously()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var keeper = Put(game, Cards.Named("Breezekeeper"), 0);
        var outKeeper = Put(game, Cards.Named("Breezekeeper"), 1);
        game.PhaseOut(bear);
        game.PhaseOut(outKeeper);
        Assert.True(game.State.Object(bear).PhasedOut);

        Flush(game);
        CastOnly(game, Cards.Named("Time and Tide"));
        Settle(game);

        Assert.False(game.State.Object(bear).PhasedOut);
        Assert.True(game.State.Object(keeper).PhasedOut);
        // A phased-out creature with phasing phases in and, being settled first, doesn't phase straight back out.
        Assert.False(game.State.Object(outKeeper).PhasedOut);
    }

    [Fact]
    public void SpatialBindingKeepsAPermanentFromPhasingOutUntilYourNextUpkeep()
    {
        var game = Started();
        var binding = Put(game, Cards.Named("Spatial Binding"), 0);
        var keeper = Put(game, Cards.Named("Breezekeeper"), 1);
        var life = game.State.Player(P0).Life;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == binding), P0);
        Settle(game);
        Assert.Equal(life - 1, game.State.Player(P0).Life);

        // Its controller's untap step: it would phase out, and can't.
        game.PlayTurn(P1);
        Assert.False(game.State.Object(keeper).PhasedOut);

        // Your upkeep ends the effect; at its controller's next untap step it phases out.
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.True(game.State.Object(keeper).PhasedOut);
    }

    [Fact]
    public void WithoutSpatialBindingAPermanentWithPhasingPhasesOut()
    {
        var game = Started();
        var keeper = Put(game, Cards.Named("Breezekeeper"), 1);
        game.PlayTurn(P1);
        Assert.True(game.State.Object(keeper).PhasedOut);
    }

    [Fact]
    public void ThePhasingOfZhalfirKeepsItOutWhileYouControlTheSaga()
    {
        var game = Started(new EagerAgent(low: true), new EagerAgent(false));
        var bear = Put(game, Bear(), 1);
        var saga = Put(game, Cards.Named("The Phasing of Zhalfir"), 0);
        Settle(game);
        Assert.True(game.State.Object(bear).PhasedOut);

        // Its controller's untap step: it can't phase in while you control the saga.
        game.PlayTurn(P1);
        Assert.True(game.State.Object(bear).PhasedOut);

        // The saga gone, it doesn't phase in at once (it isn't "until this leaves"), but at its controller's next untap step.
        game.MoveToZone(saga, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.True(game.State.Object(bear).PhasedOut);
        game.PlayTurn(P1);
        Assert.False(game.State.Object(bear).PhasedOut);
    }

    [Fact]
    public void TeferiKeepsThemPhasedOutUntilTheEndOfYourNextTurn()
    {
        var game = Started();
        var teferi = Put(game, Cards.Named("Teferi, Timeless Voyager"), 0);
        game.Emit(new CountersChanged(teferi, "loyalty", 4));
        var bear = Put(game, Bear(), 1);
        var ultimate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == teferi).OrderByDescending(x => x.Index).First();
        game.Take(ultimate, P0);
        Settle(game);
        Assert.True(game.State.Object(bear).PhasedOut);

        // Its controller's next untap step comes before the end of your next turn: it stays out.
        game.PlayTurn(P1);
        Assert.True(game.State.Object(bear).PhasedOut);
        game.PlayTurn(P0);
        Assert.True(game.State.Object(bear).PhasedOut);
        game.PlayTurn(P1);
        Assert.False(game.State.Object(bear).PhasedOut);
    }
}
