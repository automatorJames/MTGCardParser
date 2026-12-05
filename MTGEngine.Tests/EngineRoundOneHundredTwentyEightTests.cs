namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-eight: twelve more glyphs the grammar matched that had no lowering rule: a trigger on
/// either a cast or an entering, a life total doubled, excess damage dealt this way, cards that left a graveyard this
/// turn, two things counted together, a zone that holds so many cards, a spell that has a keyword or an adventure, a
/// card with the chosen name, the chosen player, damage dealt to a player this turn, {x} in a mana cost, and a spell
/// countered into another zone than the graveyard.
/// </summary>
public sealed class EngineRoundOneHundredTwentyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority. Names <see cref="Name"/> where it is an option.</summary>
    sealed class EagerAgent(string name = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseOne one when name is not null && one.Options.IndexOf(name) >= 0 => DecisionResponse.Choose(one.Options.IndexOf(name)),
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

    static Game Started(string name = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(name), new EagerAgent(name), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    /// <summary>A card in the first player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = OnTheStack(game, card);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Rat => Cards.Vanilla("Rat", "{B}", 1, 1);

    static CardDefinition Giant => Cards.Vanilla("Giant", "{4}{R}", 7, 7);

    [Fact]
    public void StaffOfTheDeathMagusGainsLifeForABlackSpellOrASwamp()
    {
        // "Whenever you cast a black spell or a Swamp you control enters, you gain 1 life."
        var game = Started();
        Put(game, Cards.Named("Staff of the Death Magus"), 0);
        Lands(game, "Forest", 1);
        Settle(game);
        Assert.Equal(20, game.P0().Life);
        Lands(game, "Swamp", 1);
        Settle(game);
        Assert.Equal(21, game.P0().Life);
        Cast(game, Rat);
        Assert.Equal(22, game.P0().Life);
        Cast(game, Cub);
        Assert.Equal(22, game.P0().Life);
        Lands(game, "Swamp", 1, player: 1);
        Settle(game);
        Assert.Equal(22, game.P0().Life);
    }

    [Fact]
    public void BeaconOfImmortalityDoublesALifeTotal()
    {
        // "Double target player's life total. Shuffle Beacon of Immortality into its owner's library."
        var game = Started();
        Lands(game, "Plains", 6);
        game.ChangeLife(P1, -7, "test");
        var beacon = Cast(game, Cards.Named("Beacon of Immortality"));
        Assert.Equal(26, game.P1().Life);
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(Zone.Library, game.State.Object(beacon).Zone);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void OrbitalPlungeMakesALanderForExcessDamage(bool giant, int landers)
    {
        // "Orbital Plunge deals 6 damage to target creature. If excess damage was dealt this way, create a Lander token."
        var game = Started();
        Lands(game, "Mountain", 6);
        var hit = Put(game, giant ? Giant : Cub, 1);
        Cast(game, Cards.Named("Orbital Plunge"));
        Assert.Equal(giant ? Zone.Battlefield : Zone.Graveyard, game.State.Object(hit).Zone);
        Assert.Equal(landers, game.BattlefieldOf(0).Count(x => x.Card.Name == "Lander"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrimaryResearchDrawsIfACardLeftTheGraveyard(bool left)
    {
        // "At the beginning of your end step, if a card left your graveyard this turn, draw a card."
        var game = Started();
        Put(game, Cards.Named("Primary Research"), 0);
        Settle(game);
        var buried = Put(game, Cub, 0, Zone.Graveyard);
        var theirs = Put(game, Cub, 1, Zone.Graveyard);
        game.MoveToZone(left ? buried : theirs, Zone.Exile);
        var hand = game.P0().Hand.Count;
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(hand + (left ? 1 : 0), game.P0().Hand.Count);
    }

    [Fact]
    public void MultaniCountsLandsOnTheBattlefieldAndInTheGraveyard()
    {
        // "Multani gets +1/+1 for each land you control and each land card in your graveyard."
        var game = Started();
        var multani = Put(game, Cards.Named("Multani, Yavimaya's Avatar"), 0);
        var before = Traits(game, multani).Power;
        Lands(game, "Forest", 3);
        Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        Put(game, Cub, 0, Zone.Graveyard);
        Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        Lands(game, "Plains", 2, player: 1);
        Assert.Equal(before + 5, Traits(game, multani).Power);
    }

    [Fact]
    public void IslebackSpawnGrowsWhenALibraryIsLow()
    {
        // "This creature gets +4/+8 as long as a library has twenty or fewer cards in it."
        var game = Started();
        var spawn = Put(game, Cards.Named("Isleback Spawn"), 0);
        var before = Traits(game, spawn).Power;
        foreach (var card in game.P0().Library.Take(game.P0().Library.Count - 21).ToList())
            game.MoveToZone(card, Zone.Exile);
        Assert.Equal(before, Traits(game, spawn).Power);
        foreach (var card in game.P1().Library.Take(game.P1().Library.Count - 20).ToList())
            game.MoveToZone(card, Zone.Exile);
        Assert.Equal(before + 4, Traits(game, spawn).Power);
    }

    [Fact]
    public void EdgewallInnkeeperDrawsForACreatureSpellThatHasAnAdventure()
    {
        // "Whenever you cast a creature spell that has an Adventure, draw a card."
        var game = Started();
        Put(game, Cards.Named("Edgewall Innkeeper"), 0);
        Lands(game, "Mountain", 3);
        Lands(game, "Forest", 1);
        var hand = game.P0().Hand.Count;
        Cast(game, Cub);
        Assert.Equal(hand, game.P0().Hand.Count);
        var giant = Put(game, Cards.Named("Bonecrusher Giant // Stomp"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == giant && x.Alternative != Game.BackFaceCast), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(giant).Zone);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData("Cub", 18)]
    [InlineData("Shock", 20)]
    public void CursedScrollDealsDamageWhenTheNamedCardIsRevealed(string named, int life)
    {
        // "{3}, {T}: Choose a card name, then reveal a card at random from your hand. If that card has the chosen name, this artifact deals 2 damage to any target."
        var game = Started(named);
        var scroll = Put(game, Cards.Named("Cursed Scroll"), 0);
        Lands(game, "Forest", 3);
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        foreach (var card in game.P0().Hand.ToList())
            game.MoveToZone(card, Zone.Exile);
        Put(game, Cub, 0, Zone.Hand);
        Activate(game, scroll);
        Assert.Equal(life, game.P1().Life);
    }

    [Fact]
    public void BlackViseHurtsTheChosenPlayerInTheirUpkeep()
    {
        // "As this artifact enters, choose an opponent. At the beginning of the chosen player's upkeep, this artifact deals X damage to that player, where X is the number of cards in their hand minus 4."
        var game = Started();
        Lands(game, "Forest", 1);
        Cast(game, Cards.Named("Black Vise"));
        foreach (var player in new[] { 0, 1 })
        {
            foreach (var card in game.State.Player(new PlayerId(player)).Hand.ToList())
                game.MoveToZone(card, Zone.Exile);
            for (var i = 0; i < 6; i++)
                Put(game, Cub, player, Zone.Hand);
        }
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal((20, 20), (game.P0().Life, game.P1().Life));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal((20, 18), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void NotoriousThrongCountsTheDamageDealtToOpponentsThisTurn()
    {
        // "Create X 1/1 black Faerie Rogue creature tokens with flying, where X is the damage dealt to your opponents this turn."
        var game = Started();
        Lands(game, "Mountain", 1);
        Lands(game, "Island", 4);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(18, game.P1().Life);
        Cast(game, Cards.Named("Notorious Throng"));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Faerie")));
    }

    [Fact]
    public void MatterbendingMageCantBeBlockedAfterASpellWithXInItsCost()
    {
        // "Whenever you cast a spell with {X} in its mana cost, this creature can't be blocked this turn."
        var game = Started();
        var mage = Put(game, Cards.Named("Matterbending Mage"), 0);
        Lands(game, "Forest", 4);
        Cast(game, Cub);
        Assert.False(Traits(game, mage).Cant("BeBlocked"));
        Cast(game, Cards.Vanilla("Hydra", "{X}{G}", 1, 1));
        Assert.True(Traits(game, mage).Cant("BeBlocked"));
    }

    [Fact]
    public void RemandPutsTheCounteredSpellBackInItsOwnersHand()
    {
        // "Counter target spell. If that spell is countered this way, put it into its owner's hand instead of into that player's graveyard. Draw a card."
        var game = Started();
        Lands(game, "Mountain", 1);
        Lands(game, "Island", 2);
        var shock = OnTheStack(game, Cards.Named("Shock"));
        var hand = game.P0().Hand.Count;
        Cast(game, Cards.Named("Remand"));
        Assert.Equal(Zone.Hand, game.State.Object(shock).Zone);
        Assert.Equal(20, game.P1().Life);
        Assert.Contains(game.Log, x => x is Countered);
        // The shock back and a card drawn.
        Assert.Equal(hand + 2, game.P0().Hand.Count);
    }

    [Fact]
    public void MemoryLapsePutsTheCounteredSpellOnTopOfTheLibrary()
    {
        // "Counter target spell. If that spell is countered this way, put it on top of its owner's library instead of into that player's graveyard."
        var game = Started();
        Lands(game, "Mountain", 1);
        Lands(game, "Island", 2);
        var shock = OnTheStack(game, Cards.Named("Shock"));
        Cast(game, Cards.Named("Memory Lapse"));
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(shock, game.P0().Library[0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DesertionTakesACounteredCreatureSpell(bool creature)
    {
        // "Counter target spell. If an artifact or creature spell is countered this way, put that card onto the battlefield under your control instead of into its owner's graveyard."
        var game = Started();
        Lands(game, "Mountain", 1, player: 1);
        Lands(game, "Forest", 1, player: 1);
        Lands(game, "Island", 5);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var theirs = Put(game, creature ? Cub : Cards.Named("Shock"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == theirs), P1);
        Cast(game, Cards.Named("Desertion"));
        Assert.Contains(game.Log, x => x is Countered);
        Assert.Equal(20, game.P0().Life);
        if (creature)
            Assert.True(game.State.Object(theirs) is { Zone: Zone.Battlefield } taken && taken.Controller == P0);
        else
            Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Staff of the Death Magus", "Beacon of Immortality", "Orbital Plunge", "Primary Research", "Multani, Yavimaya's Avatar", "Isleback Spawn", "Edgewall Innkeeper", "Cursed Scroll",
                     "Black Vise", "Notorious Throng", "Matterbending Mage", "Remand", "Memory Lapse", "Desertion", "Slitherwisp", "The Rack", "Visions of Beyond", "Hinder", "Simulacrum",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
