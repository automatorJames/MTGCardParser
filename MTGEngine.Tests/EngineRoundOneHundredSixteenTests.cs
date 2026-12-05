namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixteen: targets the lowering lost. "Each of up to two target creatures" was every
/// creature there is, "the owner of target nonland permanent shuffles it into their library" and "target creature you
/// control explores" named no target, "unattach all equipment from target creature" unattached every equipment, and
/// "…, then draws two cards" after another player's clause was you.
/// </summary>
public sealed class EngineRoundOneHundredSixteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered (the other player's first), yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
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
    }

    /// <summary>Casts <paramref name="name"/> from the first player's hand with <paramref name="lands"/> of each of <paramref name="basics"/> to pay, and resolves it.</summary>
    static ObjectId Cast(Game game, string name, int lands, params string[] basics)
    {
        foreach (var basic in basics)
            for (var i = 0; i < lands; i++)
                Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell);
        game.Take(cast, P0);
        game.ResolveStack();
        return spell;
    }

    /// <summary>Puts a card that is no land on top of a player's library.</summary>
    static ObjectId OnTop(Game game, int player)
    {
        var card = Put(game, Bear, player, Zone.Hand);
        game.MoveToZone(card, Zone.Library, position: 0);
        Assert.Equal(card, game.State.Player(new PlayerId(player)).Library[0]);
        return card;
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void JaggedLightningDamagesItsTwoTargetsOnly()
    {
        // "This spell deals 3 damage to each of two target creatures."
        var game = Started();
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Ox, 1)).ToList();
        var mine = Put(game, Ox, 0);
        Cast(game, "Jagged Lightning", 5, "Mountain");
        Assert.Equal(2, theirs.Count(id => game.State.Object(id).Damage == 3));
        Assert.Equal(1, theirs.Count(id => game.State.Object(id).Damage == 0));
        Assert.Equal(0, game.State.Object(mine).Damage);
    }

    [Fact]
    public void TravelPreparationsPutsCountersOnUpToTwoTargets()
    {
        // "Put a +1/+1 counter on each of up to two target creatures."
        var game = Started();
        var creatures = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, 0)).Concat(Enumerable.Range(0, 2).Select(_ => Put(game, Ox, 1))).ToList();
        Cast(game, "Travel Preparations", 2, "Forest");
        Assert.Equal(2, creatures.Count(id => game.State.Object(id).CountersOf("+1/+1") == 1));
        Assert.Equal(2, creatures.Count(id => game.State.Object(id).CountersOf("+1/+1") == 0));
    }

    [Fact]
    public void OblationShufflesTheTargetAwayAndItsOwnerDraws()
    {
        // "The owner of target nonland permanent shuffles it into their library, then draws two cards."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Cast(game, "Oblation", 3, "Plains");
        // Shuffled in, it may be one of the two cards drawn.
        Assert.Contains(game.State.Object(ox).Zone, new[] { Zone.Library, Zone.Hand });
        Assert.Equal(theirs + 2, game.P1().Hand.Count);
        Assert.Equal(mine, game.P0().Hand.Count);
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player: var who } && who == P1);
    }

    [Fact]
    public void EnterTheUnknownMakesItsTargetExplore()
    {
        // "Target creature you control explores." A card that is no land on top: a +1/+1 counter on that creature.
        var game = Started();
        var bear = Put(game, Bear, 0);
        var other = Put(game, Bear, 0);
        OnTop(game, 0);
        Cast(game, "Enter the Unknown", 1, "Forest");
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1") + game.State.Object(other).CountersOf("+1/+1"));
    }

    [Fact]
    public void PathOfDiscoveryMakesTheCreatureThatEnteredExplore()
    {
        // "Whenever a nontoken creature you control enters, it explores."
        var game = Started();
        var path = Put(game, Cards.Named("Path of Discovery"), 0);
        OnTop(game, 0);
        var bear = Put(game, Bear, 0);
        Settle(game);
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(path).CountersOf("+1/+1"));
    }

    [Fact]
    public void MobLookoutMakesItsTargetConnive()
    {
        // "When this creature enters, target creature you control connives." Bears in hand: the one discarded is no land.
        var game = Started();
        foreach (var card in game.P0().Hand.ToList())
            game.MoveToZone(card, Zone.Graveyard);
        Put(game, Bear, 0, Zone.Hand);
        OnTop(game, 0);
        var lookout = Put(game, Cards.Named("Mob Lookout"), 0);
        Settle(game);
        // The lookout is the only creature its controller has: it connives itself, with a counter for the bear discarded.
        Assert.Equal(1, game.State.Object(lookout).CountersOf("+1/+1"));
        Assert.Single(game.P0().Hand);
    }

    [Fact]
    public void DisarmUnattachesOnlyFromItsTarget()
    {
        // "Unattach all equipment from target creature."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var bear = Put(game, Bear, 0);
        var theirs = Put(game, Cards.Named("Bonesplitter"), 1);
        var mine = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new Attached(theirs, ox));
        game.Emit(new Attached(mine, bear));
        Cast(game, "Disarm", 1, "Island");
        // The agent's first choice is the other player's creature.
        Assert.Null(game.State.Object(theirs).AttachedTo);
        Assert.Equal(bear, game.State.Object(mine).AttachedTo);
    }

    [Fact]
    public void SoldierOfFortuneShufflesTheTargetPlayersLibrary()
    {
        // "{r}, {t}: target player shuffles their library."
        var game = Started();
        var soldier = Put(game, Cards.Named("Soldier of Fortune"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var before = game.Log.Count;
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == soldier);
        game.Take(ability, P0);
        game.ResolveStack();
        var shuffled = game.Log.Skip(before).OfType<LibraryShuffled>().Select(x => x.Player).ToList();
        Assert.Equal([P1], shuffled);
    }

    [Fact]
    public void DevourFleshGivesTheLifeToThePlayerWhoSacrificed()
    {
        // "Target player sacrifices a creature of their choice, then gains life equal to that creature's toughness."
        var game = Started();
        var ox = Put(game, Ox, 1);
        var (mine, theirs) = (game.P0().Life, game.P1().Life);
        Cast(game, "Devour Flesh", 2, "Swamp");
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        Assert.Equal(theirs + 4, game.P1().Life);
        Assert.Equal(mine, game.P0().Life);
    }

    [Fact]
    public void CephalidLooterMakesTheTargetPlayerDiscardToo()
    {
        // "{t}: target player draws a card, then discards a card."
        var game = Started();
        var looter = Put(game, Cards.Named("Cephalid Looter"), 0);
        var (mine, theirs, yard) = (game.P0().Hand.Count, game.P1().Hand.Count, game.P1().Graveyard.Count);
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == looter);
        game.Take(ability, P0);
        game.ResolveStack();
        Assert.Equal(theirs, game.P1().Hand.Count);
        Assert.Equal(yard + 1, game.P1().Graveyard.Count);
        Assert.Equal(mine, game.P0().Hand.Count);
        Assert.Empty(game.P0().Graveyard);
    }

    [Fact]
    public void BurningInquiryMakesEachPlayerDiscard()
    {
        // "Each player draws three cards, then discards three cards at random."
        var game = Started();
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Cast(game, "Burning Inquiry", 1, "Mountain");
        Assert.Equal(mine, game.P0().Hand.Count);
        Assert.Equal(theirs, game.P1().Hand.Count);
        Assert.Equal(3, game.P1().Graveyard.Count);
        // Three discarded and the spell itself.
        Assert.Equal(4, game.P0().Graveyard.Count);
    }

    [Fact]
    public void StuporTakesBothCardsFromTheOpponent()
    {
        // "Target opponent discards a card at random, then discards a card."
        var game = Started();
        for (var i = 0; i < 3; i++)
        {
            Put(game, Bear, 0, Zone.Hand);
            Put(game, Ox, 1, Zone.Hand);
        }
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Cast(game, "Stupor", 3, "Swamp");
        Assert.Equal(theirs - 2, game.P1().Hand.Count);
        Assert.Equal(mine, game.P0().Hand.Count);
    }

    [Fact]
    public void BalustradeSpyPutsTheRevealedCardsIntoTheirGraveyard()
    {
        // "When this creature enters, target player reveals cards from the top of their library until they reveal a land card, then puts those cards into their graveyard."
        var game = Started();
        OnTop(game, 1);
        OnTop(game, 1);
        var (library, yard) = (game.P1().Library.Count, game.P1().Graveyard.Count);
        var mine = game.P0().Library.Count;
        Put(game, Cards.Named("Balustrade Spy"), 0);
        Settle(game);
        // Two bears and the first plains.
        Assert.Equal(library - 3, game.P1().Library.Count);
        Assert.Equal(yard + 3, game.P1().Graveyard.Count);
        Assert.Equal(mine, game.P0().Library.Count);
    }

    [Fact]
    public void PursuedWhaleGivesEachOpponentThePirate()
    {
        // "When this creature enters, each opponent creates a 1/1 red pirate creature token with …"
        var game = Started();
        Put(game, Cards.Named("Pursued Whale"), 0);
        Settle(game);
        Assert.Single(game.BattlefieldOf(1), x => x.IsToken && x.Card.Subtypes.Contains("Pirate"));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Jagged Lightning", "Travel Preparations", "Oblation", "Enter the Unknown", "Path of Discovery", "Mob Lookout", "Disarm", "Soldier of Fortune", "Devour Flesh", "Pursued Whale", "Shape Anew", "Fall of the Titans", "Cephalid Looter", "Burning Inquiry", "Stupor", "Balustrade Spy" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
