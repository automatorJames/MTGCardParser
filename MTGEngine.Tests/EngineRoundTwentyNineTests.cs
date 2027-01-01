using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// The twenty-ninth engine round: casting a two-faced card's other face. Split cards cast as either half, both halves at
/// once with fuse, and the second half from the graveyard with aftermath; adventures and omens cast as their spell half,
/// then exiled on an adventure (the creature cast from there) or shuffled away; modal cards cast or played as their back
/// face; and transforming cards, which never offer theirs.
/// </summary>
public sealed class EngineRoundTwentyNineTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        return game;
    }

    static void Lands(Game game, int player, params (string Name, int Count)[] lands)
    {
        foreach (var (name, count) in lands)
            for (var i = 0; i < count; i++)
                Put(game, Cards.Basic(name), player);
    }

    static List<LegalAction> ActionsFor(Game game, ObjectId card) =>
        game.LegalActions(new PlayerId(0)).Where(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card).ToList();

    [Fact]
    public void LayoutsAreToldApartFromTheFaces()
    {
        Assert.Equal(CardLayout.Split, Cards.Named("Fire // Ice").Layout);
        Assert.Equal(CardLayout.Split, Cards.Named("Alive // Well").Layout);
        Assert.Contains("Fuse", Cards.Named("Alive // Well").Back.Keywords);
        Assert.Equal(CardLayout.Split, Cards.Named("Dusk // Dawn").Layout);
        Assert.Contains("Aftermath", Cards.Named("Dusk // Dawn").Back.Keywords);
        Assert.Equal(CardLayout.Adventure, Cards.Named("Bonecrusher Giant // Stomp").Layout);
        Assert.Equal(CardLayout.Omen, Cards.Named("Disruptive Stormbrood // Petty Revenge").Layout);
        Assert.Equal(CardLayout.Modal, Cards.Named("Birgi, God of Storytelling // Harnfel, Horn of Bounty").Layout);
        Assert.Equal(CardLayout.Transform, Cards.Named("Delver of Secrets // Insectile Aberration").Layout);
        Assert.Equal(CardLayout.Transform, Cards.Named("Akki Lavarunner // Tok-Tok, Volcano Born").Layout);
        Assert.Equal(CardLayout.Room, Cards.Named("Dazzling Theater // Prop Room").Layout);
        // A creature with a sorcery on its back is modal unless it enters prepared, when the sorcery is cast only as a copy.
        Assert.Equal(CardLayout.Modal, Cards.Named("Blex, Vexing Pest // Search for Blex").Layout);
        Assert.Equal(CardLayout.Prepared, Cards.Named("Spellbook Seeker // Careful Study").Layout);
        Assert.False(Cards.Named("Spellbook Seeker // Careful Study").BackCastableFromHand);

        // A modal card's back-face land has no cost; a transforming card's back-face land shares the front's.
        var valakut = Cards.Named("Valakut Awakening // Valakut Stoneforge");
        Assert.Equal(CardLayout.Modal, valakut.Layout);
        Assert.True(valakut.Back.IsLand);
        Assert.Equal(0, valakut.Back.ManaCost.ManaValue);
        var gateway = Cards.Named("Azor's Gateway // Sanctum of the Sun");
        Assert.Equal(CardLayout.Transform, gateway.Layout);
        Assert.Equal(gateway.ManaCost, gateway.Back.ManaCost);
    }

    [Fact]
    public void ASplitCardIsCastAsEitherHalf()
    {
        var game = Started();
        Lands(game, 0, ("Mountain", 2), ("Island", 2));
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var card = Put(game, Cards.Named("Fire // Ice"), 0, Zone.Hand);

        var offers = ActionsFor(game, card);
        Assert.Contains(offers, x => x is CastSpell { Alternative: -1 });
        var ice = Assert.Single(offers, x => x is CastSpell { Alternative: Game.BackFaceCast });

        game.Take(ice, new PlayerId(0));
        var spell = game.State.Object(card);
        Assert.Equal(Zone.Stack, spell.Zone);
        Assert.Equal("Ice", spell.Card.Name);
        Assert.Equal(2, spell.Card.ManaCost.ManaValue);
        game.ResolveStack();

        Assert.True(game.State.Object(theirs).Tapped);
        Assert.Single(game.P0().Hand);
        // In the graveyard it's the whole card again.
        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
        Assert.Equal("Fire // Ice", game.State.Object(card).Card.Name);
        Assert.False(game.State.Object(card).Transformed);
    }

    [Fact]
    public void FuseCastsBothHalvesForBothCosts()
    {
        var game = Started();
        Lands(game, 0, ("Forest", 4), ("Plains", 1));
        var card = Put(game, Cards.Named("Alive // Well"), 0, Zone.Hand);

        var fused = Assert.Single(ActionsFor(game, card), x => x is CastSpell { Alternative: Game.FusedCast });
        game.Take(fused, new PlayerId(0));
        Assert.Equal(Zone.Stack, game.State.Object(card).Zone);
        Assert.True(game.State.Object(card).WasCastWith("Fused"));
        Assert.True(game.BattlefieldOf(0).Where(x => x.Card.IsLand).All(x => x.Tapped));
        game.ResolveStack();

        // Alive makes the centaur first; Well then counts it.
        var centaur = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        Assert.Equal(3, Characteristics.Of(game.State, centaur).Power);
        Assert.Equal(22, game.P0().Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
    }

    [Fact]
    public void FuseNeedsBothCostsAtOnce()
    {
        var game = Started();
        Lands(game, 0, ("Forest", 4));
        var card = Put(game, Cards.Named("Alive // Well"), 0, Zone.Hand);

        var offers = ActionsFor(game, card);
        Assert.Contains(offers, x => x is CastSpell { Alternative: -1 });
        Assert.DoesNotContain(offers, x => x is CastSpell { Alternative: Game.FusedCast });
    }

    [Fact]
    public void AftermathHalfIsCastOnlyFromTheGraveyardThenExiled()
    {
        var game = Started();
        Lands(game, 0, ("Plains", 5));
        var inHand = Put(game, Cards.Named("Dusk // Dawn"), 0, Zone.Hand);
        Assert.DoesNotContain(ActionsFor(game, inHand), x => x is CastSpell { Alternative: Game.BackFaceCast });

        var card = Put(game, Cards.Named("Dusk // Dawn"), 0, Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        var dawn = Assert.Single(ActionsFor(game, card), x => x is CastSpell { Alternative: Game.BackFaceCast });
        game.Take(dawn, new PlayerId(0));
        Assert.Equal("Dawn", game.State.Object(card).Card.Name);
        Assert.True(game.State.Object(card).WasCastWith("Aftermath"));
        game.ResolveStack();

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(card).Zone);
        Assert.Equal("Dusk // Dawn", game.State.Object(card).Card.Name);
    }

    [Fact]
    public void AnAdventureIsExiledAndItsCreatureCastFromThere()
    {
        var game = Started();
        Lands(game, 0, ("Mountain", 3));
        var card = Put(game, Cards.Named("Bonecrusher Giant // Stomp"), 0, Zone.Hand);

        var stomp = Assert.Single(ActionsFor(game, card), x => x is CastSpell { Alternative: Game.BackFaceCast });
        game.Take(stomp, new PlayerId(0));
        Assert.Equal("Stomp", game.State.Object(card).Card.Name);
        Assert.True(game.State.Object(card).Card.IsInstant);
        game.ResolveStack();

        Assert.Equal(18, game.P1().Life);
        var exiled = game.State.Object(card);
        Assert.Equal(Zone.Exile, exiled.Zone);
        Assert.Equal("Bonecrusher Giant // Stomp", exiled.Card.Name);
        Assert.Equal("true", exiled.Chosen(Game.OnAnAdventure));

        // Next turn, with the mana back, the giant is cast from exile.
        foreach (var land in game.BattlefieldOf(0).Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(land.Id));
        var giant = Assert.Single(ActionsFor(game, card), x => x is CastSpell { Alternative: -1 });
        game.Take(giant, new PlayerId(0));
        game.ResolveStack();

        var creature = game.State.Object(card);
        Assert.Equal(Zone.Battlefield, creature.Zone);
        Assert.False(creature.Transformed);
        Assert.Equal(4, Characteristics.Of(game.State, creature).Power);
        Assert.Null(creature.Chosen(Game.OnAnAdventure));
    }

    [Fact]
    public void ACounteredAdventureGoesToTheGraveyard()
    {
        var game = Started();
        Lands(game, 0, ("Mountain", 2));
        var card = Put(game, Cards.Named("Bonecrusher Giant // Stomp"), 0, Zone.Hand);

        game.Take(Assert.Single(ActionsFor(game, card), x => x is CastSpell { Alternative: Game.BackFaceCast }), new PlayerId(0));
        game.CounterSpell(card);

        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
        Assert.Null(game.State.Object(card).Chosen(Game.OnAnAdventure));
        Assert.Empty(ActionsFor(game, card));
    }

    [Fact]
    public void AnOmenIsShuffledIntoTheLibraryAsItResolves()
    {
        var game = Started();
        Lands(game, 0, ("Swamp", 2));
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var card = Put(game, Cards.Named("Disruptive Stormbrood // Petty Revenge"), 0, Zone.Hand);
        var librarySize = game.P0().Library.Count;

        game.Take(Assert.Single(ActionsFor(game, card), x => x is CastSpell { Alternative: Game.BackFaceCast }), new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(Zone.Library, game.State.Object(card).Zone);
        Assert.Equal(librarySize + 1, game.P0().Library.Count);
        Assert.Equal("Disruptive Stormbrood // Petty Revenge", game.State.Object(card).Card.Name);
    }

    [Fact]
    public void AModalCardsBackFaceLandIsPlayedAsThatFace()
    {
        var game = Started();
        var card = Put(game, Cards.Named("Valakut Awakening // Valakut Stoneforge"), 0, Zone.Hand);

        var offers = ActionsFor(game, card);
        // No mana for the instant, but the land can be played.
        Assert.DoesNotContain(offers, x => x is CastSpell);
        var land = Assert.Single(offers, x => x is PlayLand { Back: true });
        game.Take(land, new PlayerId(0));

        var stoneforge = game.State.Object(card);
        Assert.Equal(Zone.Battlefield, stoneforge.Zone);
        Assert.Equal("Valakut Stoneforge", stoneforge.Card.Name);
        Assert.True(stoneforge.Card.IsLand);
        Assert.True(stoneforge.Tapped);
        Assert.Equal(1, game.P0().LandsPlayedThisTurn);
        // Nothing turns a modal card over.
        Assert.False(game.Transform(card));
        Assert.Equal("Valakut Stoneforge", game.State.Object(card).Card.Name);

        game.MoveToZone(card, Zone.Hand);
        Assert.Equal("Valakut Awakening // Valakut Stoneforge", game.State.Object(card).Card.Name);
        Assert.DoesNotContain(ActionsFor(game, card), x => x is PlayLand);
    }

    [Fact]
    public void AModalPermanentIsCastAsItsBackFace()
    {
        var game = Started();
        Lands(game, 0, ("Mountain", 5));
        var card = Put(game, Cards.Named("Birgi, God of Storytelling // Harnfel, Horn of Bounty"), 0, Zone.Hand);

        var offers = ActionsFor(game, card);
        Assert.Contains(offers, x => x is CastSpell { Alternative: -1 });
        game.Take(Assert.Single(offers, x => x is CastSpell { Alternative: Game.BackFaceCast }), new PlayerId(0));
        game.ResolveStack();

        var horn = game.State.Object(card);
        Assert.Equal(Zone.Battlefield, horn.Zone);
        Assert.Equal("Harnfel, Horn of Bounty", horn.Card.Name);
        Assert.True(horn.Card.IsArtifact);
        Assert.False(Characteristics.Of(game.State, horn).IsCreature);
        Assert.Equal(5, horn.Card.ManaCost.ManaValue);
        // It turns over if told to, since the rules of Marvel's Spider-Man (the rulings of Gwen Stacy).
        Assert.True(game.Transform(card));
        Assert.True(Characteristics.Of(game.State, game.State.Object(card)).IsCreature);

        game.Destroy(card);
        Assert.Equal("Birgi, God of Storytelling // Harnfel, Horn of Bounty", game.State.Object(card).Card.Name);
    }

    [Fact]
    public void ATransformingCardNeverOffersItsBackFace()
    {
        var game = Started();
        Lands(game, 0, ("Mountain", 3), ("Island", 1));
        var gateway = Put(game, Cards.Named("Azor's Gateway // Sanctum of the Sun"), 0, Zone.Hand);
        var delver = Put(game, Cards.Named("Delver of Secrets // Insectile Aberration"), 0, Zone.Hand);

        Assert.DoesNotContain(ActionsFor(game, gateway), x => x is PlayLand || x is CastSpell { Alternative: Game.BackFaceCast });
        Assert.Single(ActionsFor(game, delver), x => x is CastSpell { Alternative: -1 });
    }
}
