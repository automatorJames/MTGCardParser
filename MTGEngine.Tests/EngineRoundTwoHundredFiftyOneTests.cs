using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-one: override batch 146 — correctness fixes in cards already counted executable.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyOneTests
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

    static void Enter(Game game, ObjectId id, PlayerId player)
    {
        game.MoveToZone(id, Zone.Battlefield, player);
        Settle(game);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        Settle(game);
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static CardDefinition Nonbasic(string name = "Waste") => new(name, ManaCost.Free, [], ["Land"], [], null, null, null, [], [], []);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    // --- "They" and "that player" after another player is named, in a trigger about an object ----------------------------

    [Fact]
    public void CrashingBoarsMakesTheDefendingPlayersCreatureBlock()
    {
        // "Whenever this creature attacks, defending player chooses an untapped creature they control. That creature blocks
        // this creature this turn if able." "They" was the attacking player, so the choice was among the attacker's creatures.
        var game = Started();
        var boars = Put(game, Cards.Named("Crashing Boars"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var tapped = Put(game, Bear("Tapped"), 1);
        game.Emit(new Tapped(tapped));
        var theirs = Put(game, Bear("Theirs"), 1);

        Attack(game, boars);

        var required = Assert.Single(game.State.BlockRequirementList);
        Assert.Equal(theirs, required.Blocker);
        Assert.Equal(boars, required.Attacker);
        Assert.NotEqual(mine, required.Blocker);
    }

    [Fact]
    public void CrashingBoarsRequiresNothingWithoutAnUntappedCreature()
    {
        var game = Started();
        var boars = Put(game, Cards.Named("Crashing Boars"), 0);
        Put(game, Bear("Mine"), 0);
        var tapped = Put(game, Bear("Tapped"), 1);
        game.Emit(new Tapped(tapped));

        Attack(game, boars);

        Assert.Empty(game.State.BlockRequirementList);
    }

    [Fact]
    public void GenerousPlundererCountsTheDefendingPlayersArtifacts()
    {
        // "It deals damage to defending player equal to the number of artifacts they control."
        var game = Started();
        var plunderer = Put(game, Cards.Named("Generous Plunderer"), 0);
        Put(game, Cards.Named("Sol Ring"), 1);
        Put(game, Cards.Named("Ornithopter"), 1);
        var life = Life(game, P1);

        Attack(game, plunderer);

        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void SiegeDragonDamagesTheDefendingPlayersCreaturesWithoutFlying()
    {
        // "If defending player controls no walls, it deals 2 damage to each creature without flying that player controls."
        var game = Started();
        var dragon = Put(game, Cards.Named("Siege Dragon"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        var crow = Put(game, Cards.Named("Storm Crow"), 1);

        Attack(game, dragon);

        Assert.Equal(Zone.Graveyard, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, crow));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
    }

    [Fact]
    public void SothereaMakesEachOpponentExileTheirOwnCreature()
    {
        // "Whenever a creature you control dies, each opponent chooses a creature they control and exiles it."
        var game = Started();
        Put(game, Cards.Named("Sothera, the Supervoid"), 0);
        var fodder = Put(game, Bear("Fodder"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);

        game.Destroy(fodder);
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
    }

    [Fact]
    public void AnathemancerCountsTheTargetPlayersNonbasicLands()
    {
        // "It deals damage to target player equal to the number of nonbasic lands that player controls."
        var game = Started();
        Put(game, Nonbasic(), 1);
        Put(game, Nonbasic(), 1);
        Put(game, Nonbasic(), 0);
        var anathemancer = Put(game, Cards.Named("Anathemancer"), 0, Zone.Hand);
        var life = Life(game, P1);

        Enter(game, anathemancer, P0);

        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void LimitedResourcesLeavesEachPlayerFiveOfTheirOwnLands()
    {
        // "Each player chooses five lands they control and sacrifices the rest."
        var game = Started();
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), 0);
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Plains"), 1);
        var resources = Put(game, Cards.Named("Limited Resources"), 0, Zone.Hand);

        Enter(game, resources, P0);

        Assert.Equal(5, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
        Assert.Equal(5, game.BattlefieldOf(1).Count(x => x.Card.IsLand));
    }

    [Fact]
    public void GoblinChainwhirlerDamagesOnlyTheOpponentsCreatures()
    {
        // "It deals 1 damage to each opponent and each creature and planeswalker they control."
        var game = Started();
        var mine = Put(game, Cards.Vanilla("Mine", "{G}", 1, 1), 0);
        var theirs = Put(game, Cards.Vanilla("Theirs", "{W}", 1, 1), 1);
        var whirler = Put(game, Cards.Named("Goblin Chainwhirler"), 0, Zone.Hand);
        var life = Life(game, P1);

        Enter(game, whirler, P0);

        Assert.Equal(Zone.Graveyard, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
        Assert.Equal(life - 1, Life(game, P1));
    }

    [Fact]
    public void GoblinGuideGivesTheLandToTheDefendingPlayer()
    {
        // "Defending player reveals the top card of their library. If it's a land card, that player puts it into their hand."
        var game = Started();
        var guide = Put(game, Cards.Named("Goblin Guide"), 0);
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Library);

        Attack(game, guide);

        Assert.Equal(Zone.Hand, Where(game, land));
        Assert.Contains(land, game.State.Player(P1).Hand);
    }

    [Fact]
    public void BaneOfBalaGedMakesTheDefendingPlayerExileTheirOwnPermanents()
    {
        // "Whenever this creature attacks, defending player exiles two permanents they control."
        var game = Started();
        var bane = Put(game, Cards.Named("Bane of Bala Ged"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);

        Attack(game, bane);

        Assert.Equal(Zone.Exile, Where(game, first));
        Assert.Equal(Zone.Exile, Where(game, second));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
    }

    [Fact]
    public void DinrovaHorrorMakesTheReturnedPermanentsOwnerDiscard()
    {
        // "When this creature enters, return target permanent to its owner's hand, then that player discards a card."
        // "That player" was the Horror's controller.
        var game = Started();
        var theirs = Put(game, Bear("Theirs"), 1);
        var kept = Put(game, Bear("Kept"), 0, Zone.Hand);
        var horror = Put(game, Cards.Named("Dinrova Horror"), 0, Zone.Hand);

        Enter(game, horror, P0);

        Assert.Equal(Zone.Graveyard, Where(game, theirs));
        Assert.Equal(Zone.Hand, Where(game, kept));
    }

    [Fact]
    public void SlithermuseComparesWithTheChosenOpponentsHand()
    {
        // "When this creature leaves the battlefield, choose an opponent. If that player has more cards in hand than you,
        // draw cards equal to the difference." "That player" was you, who never has more cards than you.
        var game = Started();
        var muse = Put(game, Cards.Named("Slithermuse"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear($"Card {i}"), 1, Zone.Hand);
        var before = game.State.Player(P0).Hand.Count;

        game.Destroy(muse);
        Settle(game);

        Assert.Equal(before + 3, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void KeldonFirebombersLeavesEachPlayerThreeOfTheirOwnLands()
    {
        // "When this creature enters, each player sacrifices all lands they control except for three."
        var game = Started();
        for (var i = 0; i < 5; i++)
        {
            Put(game, Cards.Basic("Forest"), 0);
            Put(game, Cards.Basic("Plains"), 1);
        }
        var bombers = Put(game, Cards.Named("Keldon Firebombers"), 0, Zone.Hand);

        Enter(game, bombers, P0);

        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
        Assert.Equal(3, game.BattlefieldOf(1).Count(x => x.Card.IsLand));
    }

    [Fact]
    public void SunspineLynxDamagesEachPlayerForTheirOwnNonbasicLands()
    {
        // "It deals damage to each player equal to the number of nonbasic lands that player controls."
        var game = Started();
        Put(game, Nonbasic(), 0);
        Put(game, Nonbasic(), 1);
        Put(game, Nonbasic(), 1);
        var lynx = Put(game, Cards.Named("Sunspine Lynx"), 0, Zone.Hand);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        Enter(game, lynx, P0);

        Assert.Equal(mine - 1, Life(game, P0));
        Assert.Equal(theirs - 2, Life(game, P1));
    }

    [Fact]
    public void NetherbornPhalanxCountsEachOpponentsOwnCreatures()
    {
        // "When this creature enters, each opponent loses 1 life for each creature they control."
        var game = Started();
        Put(game, Bear("Mine"), 0);
        Put(game, Bear("First"), 1);
        Put(game, Bear("Second"), 1);
        var phalanx = Put(game, Cards.Named("Netherborn Phalanx"), 0, Zone.Hand);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        Enter(game, phalanx, P0);

        Assert.Equal(theirs - 2, Life(game, P1));
        Assert.Equal(mine, Life(game, P0));
    }

    [Fact]
    public void SarkhansUnsealingDamagesTheOpponentsCreaturesNotYours()
    {
        // "Whenever you cast a creature spell with power 7 or greater, this enchantment deals 4 damage to each opponent and
        // each creature and planeswalker they control." "They" was the spell's controller: you.
        var game = Started();
        Put(game, Cards.Named("Sarkhan's Unsealing"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        var giant = Put(game, Cards.Vanilla("Giant", "{7}", 7, 7), 0, Zone.Hand);
        var life = Life(game, P1);

        game.Emit(new ManaAdded(P0, Color.Green, 7));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == giant), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, mine));
        Assert.Equal(life - 4, Life(game, P1));
    }

    [Fact]
    public void AvenShrineGivesLifeOnlyToTheCaster()
    {
        // "Whenever a player casts a spell, that player gains x life, where x is the number of cards in all graveyards with the
        // same name as that spell": "all graveyards" names no player, so "that player" stays the caster.
        var game = Started();
        Put(game, Cards.Named("Aven Shrine"), 0);
        Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        Assert.Equal(mine + 1, Life(game, P0));
        Assert.Equal(theirs - 3, Life(game, P1));
    }

    // --- "If it's a land card" after a reveal is about the card revealed --------------------------------------------------

    [Fact]
    public void CoilingOraclePutsARevealedLandOntoTheBattlefield()
    {
        // "Reveal the top card of your library. If it's a land card, put it onto the battlefield. Otherwise, put that card
        // into your hand." "It" was the Oracle, never a land, so the land went to the hand.
        var game = Started();
        var land = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var oracle = Put(game, Cards.Named("Coiling Oracle"), 0, Zone.Hand);

        Enter(game, oracle, P0);

        Assert.Equal(Zone.Battlefield, Where(game, land));
        Assert.Equal(Zone.Battlefield, Where(game, oracle));
    }

    [Fact]
    public void CoilingOraclePutsANonlandCardIntoYourHand()
    {
        var game = Started();
        var card = Put(game, Bear("Drawn"), 0, Zone.Library);
        var oracle = Put(game, Cards.Named("Coiling Oracle"), 0, Zone.Hand);

        Enter(game, oracle, P0);

        Assert.Equal(Zone.Hand, Where(game, card));
    }

    [Fact]
    public void NeurokFamiliarKeepsAnArtifactAndMillsAnythingElse()
    {
        // "If it's an artifact card, put it into your hand. Otherwise, put it into your graveyard." The Familiar, an artifact
        // creature, was moved itself: to its owner's hand.
        var game = Started();
        var artifact = Put(game, Cards.Named("Sol Ring"), 0, Zone.Library);
        var familiar = Put(game, Cards.Named("Neurok Familiar"), 0, Zone.Hand);

        Enter(game, familiar, P0);

        Assert.Equal(Zone.Hand, Where(game, artifact));
        Assert.Equal(Zone.Battlefield, Where(game, familiar));

        var other = Put(game, Bear("Other"), 0, Zone.Library);
        var second = Put(game, Cards.Named("Neurok Familiar"), 0, Zone.Hand);
        Enter(game, second, P0);

        Assert.Equal(Zone.Graveyard, Where(game, other));
        Assert.Equal(Zone.Battlefield, Where(game, second));
    }

    [Fact]
    public void SaplingOfColfenorGainsAndLosesByTheRevealedCreature()
    {
        // "If it's a creature card, you gain life equal to that card's toughness, lose life equal to its power, then put it
        // into your hand."
        var game = Started();
        var sapling = Put(game, Cards.Named("Sapling of Colfenor"), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 1, 4), 0, Zone.Library);
        var life = Life(game, P0);

        Attack(game, sapling);

        Assert.Equal(life + 3, Life(game, P0));
        Assert.Equal(Zone.Hand, Where(game, wall));
        Assert.Equal(Zone.Battlefield, Where(game, sapling));
    }

    [Fact]
    public void CarrionLocustMakesTheCreatureCardsOwnerLoseLife()
    {
        // "Exile target card from an opponent's graveyard. If it was a creature card, that player loses 1 life." "It" was the
        // Locust and "that player" its controller.
        var game = Started();
        var corpse = Put(game, Bear("Corpse"), 1, Zone.Graveyard);
        var locust = Put(game, Cards.Named("Carrion Locust"), 0, Zone.Hand);
        var (mine, theirs) = (Life(game, P0), Life(game, P1));

        Enter(game, locust, P0);

        Assert.Equal(Zone.Exile, Where(game, corpse));
        Assert.Equal(theirs - 1, Life(game, P1));
        Assert.Equal(mine, Life(game, P0));
    }

    [Fact]
    public void CarrionLocustCostsNoLifeForANoncreatureCard()
    {
        var game = Started();
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard);
        var locust = Put(game, Cards.Named("Carrion Locust"), 0, Zone.Hand);
        var theirs = Life(game, P1);

        Enter(game, locust, P0);

        Assert.Equal(Zone.Exile, Where(game, land));
        Assert.Equal(theirs, Life(game, P1));
    }

    // --- A free cast still pays cost increases (rule 601.2f) -------------------------------------------------------------

    static ObjectId FreeCast(Game game, CardDefinition card, int red = 0)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        if (red > 0)
            game.Emit(new ManaAdded(P0, Color.Red, red));
        game.CastFree(spell, P0);
        return spell;
    }

    [Fact]
    public void ThaliaTaxesANoncreatureSpellCastWithoutPayingItsManaCost()
    {
        // "Noncreature spells cost {1} more to cast": the free Lightning Bolt cost nothing.
        var game = Started();
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), 1);

        var bolt = FreeCast(game, Cards.Named("Lightning Bolt"));

        Assert.Equal(Zone.Hand, Where(game, bolt));
    }

    [Fact]
    public void ThaliasTaxOnAFreeSpellIsPaid()
    {
        var game = Started();
        var thalia = Put(game, Cards.Named("Thalia, Guardian of Thraben"), 1);

        var bolt = FreeCast(game, Cards.Named("Lightning Bolt"), red: 1);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(Zone.Graveyard, Where(game, thalia));
    }

    [Fact]
    public void ThaliaDoesNotTaxAFreeCreatureSpell()
    {
        var game = Started();
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), 1);

        var bear = FreeCast(game, Bear());
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void SphereOfResistanceTaxesAFreeCreatureSpell()
    {
        // "Spells cost {1} more to cast."
        var game = Started();
        Put(game, Cards.Named("Sphere of Resistance"), 1);

        var bear = FreeCast(game, Bear());

        Assert.Equal(Zone.Hand, Where(game, bear));
    }

    [Fact]
    public void AReductionOffsetsTheTaxOnAFreeSpellButNoMore()
    {
        // Baral's "instant and sorcery spells you cast cost {1} less" takes the {1} Thalia adds; with nothing added, there is
        // nothing to take, and the free spell still costs nothing.
        var game = Started();
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), 1);
        Put(game, Cards.Named("Baral, Chief of Compliance"), 0);

        var bolt = FreeCast(game, Cards.Named("Lightning Bolt"));

        Assert.Equal(Zone.Stack, Where(game, bolt));
    }

    [Fact]
    public void AFreeCastPermissionIsOfferedOnlyWhenTheTaxCanBePaid()
    {
        // "You may cast that card without paying its mana cost" as a standing permission: with Thalia out and no mana, the
        // cast was offered and fell through.
        var game = Started();
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(bolt, P0, game.State.Object(bolt).ZoneChangeCount, game.State.Turn, Free: true)));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);

        game.Emit(new ManaAdded(P0, Color.Red, 1));
        var cast = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);
        game.Take(cast, P0);

        Assert.Equal(Zone.Stack, Where(game, bolt));
    }

    [Fact]
    public void OmniscienceOffersTheFreeCastOnlyWhenThaliasTaxCanBePaid()
    {
        // A permanent's standing "cast spells from your hand without paying their mana costs" (round 247) is judged on what
        // is still due too: with Thalia out, the free Lightning Bolt costs {1}.
        var game = Started();
        Put(game, Cards.Named("Omniscience"), 0);
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), 1);
        Settle(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);

        // One mana pays the tax on the free cast but not {r} plus the tax on the paid one.
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        var cast = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);
        Assert.True(cast.Free);
        game.Take(cast, P0);

        Assert.Equal(Zone.Stack, Where(game, bolt));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in Fixed)
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }

    /// <summary>The cards this round's overrides correct.</summary>
    static readonly string[] Fixed =
    [
        "Arbiter of the Ideal", "Coiling Oracle", "Goblin Guide", "Llanowar Empath", "Matter Reshaper", "Neurok Familiar", "Sapling of Colfenor",
        "Bruse Tarl, Roving Rancher", "Carrion Locust", "Mobile Homestead", "Rulik Mons, Warren Chief", "Traveling Botanist", "Raiders' Karve",
    ];
}
