namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-two: nine more glyphs that had no lowering rule. Four steps one subject does, a
/// step before or after the shuffle that ends a search, cards kept with the rest discarded or exiled, a spell countered
/// by a player's spell or ability, damage dealt to a creature this turn, a limit on the counters an ability may leave
/// and on what a player untaps, and the creatures that convoked a spell.
/// </summary>
public sealed class EngineRoundOneHundredThirtyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    /// <summary>A card in a player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        var caster = new PlayerId(player);
        game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == spell), caster);
        return spell;
    }

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = OnTheStack(game, card);
        Settle(game);
        return spell;
    }

    /// <summary>An ability of a permanent, activated and resolved.</summary>
    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone ZoneOf(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int InZone(Game game, PlayerId player, Zone zone) => game.State.Objects.Values.Count(x => x.Zone == zone && x.Owner == player);

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void SmallpoxTakesALifeACardACreatureAndALandFromEachPlayer()
    {
        // "Each player loses 1 life, discards a card, sacrifices a creature of their choice, then sacrifices a land of their choice."
        var game = Started();
        Lands(game, "Swamp", 2);
        Lands(game, "Plains", 1, 1);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Ox, 1);
        Put(game, Cub, 0, Zone.Hand);
        Put(game, Cub, 1, Zone.Hand);
        Cast(game, Cards.Named("Smallpox"));
        Assert.Equal(19, game.P0().Life);
        Assert.Equal(19, game.P1().Life);
        Assert.Empty(game.P0().Hand);
        Assert.Empty(game.P1().Hand);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, mine));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, theirs));
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsLand));
    }

    [Fact]
    public void DeathCloudTakesXOfEach()
    {
        // "Each player loses X life, discards X cards, sacrifices X creatures of their choice, then sacrifices X lands of their choice."
        var game = Started();
        Lands(game, "Swamp", 5);
        Lands(game, "Plains", 3, 1);
        for (var i = 0; i < 3; i++)
        {
            Put(game, Ox, 1);
            Put(game, Cub, 1, Zone.Hand);
        }
        Cast(game, Cards.Named("Death Cloud"));
        Assert.Equal(18, game.P0().Life);
        Assert.Equal(18, game.P1().Life);
        Assert.Single(game.P1().Hand);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsCreature));
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsLand));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
    }

    [Fact]
    public void MaralenHasThePlayerLoseThreeLifeAndSearchForACard()
    {
        // "At the beginning of each player's draw step, that player loses 3 life, searches their library for a card, puts it into their hand, then shuffles."
        var game = Started();
        Put(game, Cards.Named("Maralen of the Mornsong"), 0);
        game.Emit(new StepBegan(Step.Draw, P1));
        Settle(game);
        Assert.Equal(17, game.P1().Life);
        Assert.Single(game.P1().Hand);
        Assert.Equal(20, game.P0().Life);
        Assert.Empty(game.P0().Hand);
    }

    [Fact]
    public void GambleDiscardsAtRandomAfterTheCardIsInHand()
    {
        // "Search your library for a card, put that card into your hand, discard a card at random, then shuffle."
        var game = Started();
        Lands(game, "Mountain", 1);
        var gamble = Cast(game, Cards.Named("Gamble"));
        // The card found was the only one in hand.
        Assert.Empty(game.P0().Hand);
        Assert.Equal(2, InZone(game, P0, Zone.Graveyard));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, gamble));
        Assert.Equal(29, game.P0().Library.Count);
    }

    [Fact]
    public void CurseMarredDemonDiscardsAtRandomAfterTheShuffle()
    {
        // "When this creature enters, search your library for a card, put it into your hand, shuffle, then discard a card at random."
        var game = Started();
        Put(game, Cards.Named("Curse-Marred Demon"), 0);
        Settle(game);
        Assert.Empty(game.P0().Hand);
        Assert.Equal(1, InZone(game, P0, Zone.Graveyard));
        Assert.Equal(29, game.P0().Library.Count);
    }

    [Fact]
    public void StonehewerGiantAttachesTheEquipmentItFinds()
    {
        // "{1}{W}, {T}: Search your library for an Equipment card, put it onto the battlefield, attach it to a creature you control, then shuffle."
        var game = Started();
        var giant = Put(game, Cards.Named("Stonehewer Giant"), 0);
        Lands(game, "Plains", 2);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0, Zone.Hand);
        game.MoveToZone(splitter, Zone.Library, position: 5);
        Activate(game, giant);
        Assert.Equal(Zone.Battlefield, ZoneOf(game, splitter));
        Assert.Equal(giant, game.State.Object(splitter).AttachedTo);
    }

    [Fact]
    public void BreakthroughKeepsXCards()
    {
        // "Draw four cards, then choose X cards in your hand and discard the rest."
        var game = Started();
        Lands(game, "Island", 3);
        Cast(game, Cards.Named("Breakthrough"));
        Assert.Equal(2, game.P0().Hand.Count);
        Assert.Equal(3, InZone(game, P0, Zone.Graveyard));
    }

    [Fact]
    public void MonomaniaLeavesTheTargetOneCard()
    {
        // "Target player chooses a card in their hand and discards the rest."
        var game = Started();
        Lands(game, "Swamp", 5);
        for (var i = 0; i < 3; i++)
            Put(game, Cub, 1, Zone.Hand);
        Put(game, Cub, 0, Zone.Hand);
        Cast(game, Cards.Named("Monomania"));
        Assert.Single(game.P1().Hand);
        Assert.Equal(2, InZone(game, P1, Zone.Graveyard));
        Assert.Single(game.P0().Hand);
    }

    [Fact]
    public void WatchersOfTheDeadLeavesEachOpponentTwoCards()
    {
        // "Exile this creature: Each opponent chooses two cards in their graveyard and exiles the rest."
        var game = Started();
        var watchers = Put(game, Cards.Named("Watchers of the Dead"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cub, 1, Zone.Graveyard);
        var mine = Put(game, Cub, 0, Zone.Graveyard);
        Activate(game, watchers);
        Assert.Equal(2, InZone(game, P1, Zone.Graveyard));
        Assert.Equal(3, InZone(game, P1, Zone.Exile));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LullmageMentorMakesAMerfolkWhenItsControllerCountersASpell(bool mine)
    {
        // "Whenever a spell or ability you control counters a spell, you may create a 1/1 blue Merfolk creature token."
        var game = Started();
        Put(game, Cards.Named("Lullmage Mentor"), mine ? 0 : 1);
        Lands(game, "Island", 2);
        Lands(game, "Mountain", 1, 1);
        OnTheStack(game, Cards.Named("Shock"), 1);
        Cast(game, Cards.Named("Remand"));
        Assert.Contains(game.Log, x => x is Countered);
        Assert.Equal(mine ? 1 : 0, game.State.Battlefield.Count(x => x.IsToken));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(3, 0)]
    public void RushingTideZuberaDrawsWhenFourDamageWasDealtToIt(int damage, int drawn)
    {
        // "When this creature dies, if 4 or more damage was dealt to it this turn, draw three cards."
        var game = Started();
        var zubera = Put(game, Cards.Named("Rushing-Tide Zubera"), 0);
        var ox = Put(game, Ox, 1);
        game.DealDamage(ox, TargetRef.Of(zubera), damage, false);
        Settle(game);
        if (game.State.Object(zubera).Zone == Zone.Battlefield)
            game.Destroy(zubera);
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, zubera));
        Assert.Equal(drawn, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(1, 3, 4)]
    [InlineData(1, 1, 2)]
    [InlineData(4, 3, 4)]
    public void ClockworkAvianIsWoundUpToFourCountersAtMost(int have, int lands, int counters)
    {
        // "{X}, {T}: Put up to X +1/+0 counters on this creature. This ability can't cause the total number of +1/+0 counters on this creature to be greater than four. Activate only during your upkeep."
        var game = Started();
        var avian = Put(game, Cards.Named("Clockwork Avian"), 0);
        game.Emit(new CountersChanged(avian, "+1/+0", have - game.State.Object(avian).CountersOf("+1/+0")));
        Lands(game, "Forest", lands);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == avian);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Activate(game, avian);
        Assert.Equal(counters, game.State.Object(avian).CountersOf("+1/+0"));
    }

    [Fact]
    public void AnActivatedAbilitysXIsChosenAndPaidFor()
    {
        // "{X}{G}, {T}: Arashi deals X damage to target creature with flying."
        var game = Started();
        var arashi = Put(game, Cards.Named("Arashi, the Sky Asunder"), 0);
        var whelp = Put(game, Cards.Named("Dragon Whelp"), 1);
        var lands = Lands(game, "Forest", 4);
        Activate(game, arashi);
        Assert.All(lands, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, whelp));
    }

    [Fact]
    public void SmokeLetsAPlayerUntapOneCreature()
    {
        // "Players can't untap more than one creature during their untap steps."
        var game = Started();
        Put(game, Cards.Named("Smoke"), 1);
        var creatures = Enumerable.Range(0, 3).Select(_ => Put(game, Cub, 0)).ToList();
        var lands = Lands(game, "Forest", 3);
        foreach (var id in creatures.Concat(lands))
            game.Emit(new Tapped(id));
        game.PlayTurn(P0);
        Assert.Equal(2, creatures.Count(x => game.State.Object(x).Tapped));
        Assert.DoesNotContain(lands, x => game.State.Object(x).Tapped);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void WinterOrbHoldsLandsWhileItsUntapped(bool orbTapped, int stillTapped)
    {
        // "As long as this artifact is untapped, players can't untap more than one land during their untap steps."
        var game = Started();
        var orb = Put(game, Cards.Named("Winter Orb"), 0);
        var lands = Lands(game, "Forest", 3);
        foreach (var id in lands)
            game.Emit(new Tapped(id));
        if (orbTapped)
            game.Emit(new Tapped(orb));
        game.PlayTurn(P0);
        Assert.Equal(stillTapped, lands.Count(x => game.State.Object(x).Tapped));
    }

    [Fact]
    public void VeneratedLoxodonPutsACounterOnEachCreatureThatConvokedIt()
    {
        // "Convoke. When this creature enters, put a +1/+1 counter on each creature that convoked it."
        var game = Started();
        Lands(game, "Plains", 1);
        var helpers = Enumerable.Range(0, 4).Select(_ => Put(game, Cub, 0)).ToList();
        var bystander = Put(game, Ox, 1);
        Cast(game, Cards.Named("Venerated Loxodon"));
        Assert.All(helpers, x => Assert.Equal(2, Traits(game, x).Power));
        Assert.Equal(2, Traits(game, bystander).Power);
    }

    [Fact]
    public void VeneratedLoxodonPaidForWithLandsPutsNoCounters()
    {
        var game = Started();
        Lands(game, "Plains", 5);
        var cub = Put(game, Cub, 0);
        game.Emit(new Tapped(cub));
        Cast(game, Cards.Named("Venerated Loxodon"));
        Assert.Equal(1, Traits(game, cub).Power);
    }

    [Fact]
    public void AncientImperiosaurEntersWithTwoCountersForEachCreatureThatConvokedIt()
    {
        // "Convoke. This creature enters with two +1/+1 counters on it for each creature that convoked it."
        var game = Started();
        Lands(game, "Forest", 3);
        for (var i = 0; i < 4; i++)
            Put(game, Cub, 0);
        var imperiosaur = Cast(game, Cards.Named("Ancient Imperiosaur"));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, imperiosaur));
        Assert.Equal(8, game.State.Object(imperiosaur).CountersOf("+1/+1"));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Smallpox", "Death Cloud", "Maralen of the Mornsong", "Mornsong Aria", "Gamble", "Quest for the Holy Relic", "Stonehewer Giant", "Cool but Rude", "Curse-Marred Demon",
                     "Reckless Handling", "Breakthrough", "Monomania", "Watchers of the Dead", "Baral, Chief of Compliance", "Lullmage Mentor", "Burning-Eye Zubera", "Rushing-Tide Zubera",
                     "Clockwork Avian", "Clockwork Beast", "Clockwork Steed", "Clockwork Swarm", "Damping Field", "Imi Statue", "Smoke", "Stoic Angel", "Winter Orb", "Venerated Loxodon",
                     "Zephyr Singer", "Ancient Imperiosaur",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
