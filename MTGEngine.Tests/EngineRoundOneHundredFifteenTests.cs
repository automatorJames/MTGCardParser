namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifteen: what another player is told to do, for effects that name no player of their
/// own ("target opponent puts a card from their hand on top of their library", "defending player exiles two
/// permanents they control", "each player returns a creature they control to its owner's hand"): that player does it,
/// choosing for themselves, and "their" in it is theirs.
/// </summary>
public sealed class EngineRoundOneHundredFifteenTests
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

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void ChitteringRatsMakeTheOpponentPutACardBack()
    {
        // "When this creature enters, target opponent puts a card from their hand on top of their library."
        var game = Started();
        Put(game, Bear, 0, Zone.Hand);
        Put(game, Ox, 1, Zone.Hand);
        var (mine, theirs, library) = (game.P0().Hand.Count, game.P1().Hand.Count, game.P1().Library.Count);
        Put(game, Cards.Named("Chittering Rats"), 0);
        Settle(game);
        Assert.Equal(theirs - 1, game.P1().Hand.Count);
        Assert.Equal(library + 1, game.P1().Library.Count);
        Assert.Equal(mine, game.P0().Hand.Count);
    }

    [Fact]
    public void BaneOfBalaGedTakesTheDefendingPlayersPermanents()
    {
        // "Whenever this creature attacks, defending player exiles two permanents they control."
        var game = Started();
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Plains"), 1)).ToList();
        var mine = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Forest"), 0)).ToList();
        var bane = Put(game, Cards.Named("Bane of Bala Ged"), 0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bane]));
        Settle(game);
        Assert.Equal(2, theirs.Count(id => game.State.Object(id).Zone == Zone.Exile));
        Assert.All(mine, id => Assert.Equal(Zone.Battlefield, game.State.Object(id).Zone));
        Assert.Equal(Zone.Battlefield, game.State.Object(bane).Zone);
    }

    [Fact]
    public void ExhumeReturnsACreatureForEachPlayer()
    {
        // "Each player puts a creature card from their graveyard onto the battlefield."
        var game = Started();
        var mine = Put(game, Bear, 0, Zone.Graveyard);
        var theirs = Put(game, Ox, 1, Zone.Graveyard);
        Cast(game, "Exhume", 2, "Swamp");
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(P0, game.State.Object(mine).Controller);
        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(P1, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void CurfewReturnsACreatureOfEachPlayers()
    {
        // "Each player returns a creature they control to its owner's hand."
        var game = Started();
        var mine = Put(game, Bear, 0);
        var theirs = Put(game, Ox, 1);
        Cast(game, "Curfew", 1, "Island");
        Assert.Equal(Zone.Hand, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void EarlyHarvestUntapsTheTargetPlayersBasicLands()
    {
        // "Target player untaps all basic lands they control."
        var game = Started();
        var theirs = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Plains"), 1)).ToList();
        foreach (var land in theirs)
            game.Tap(land);
        Cast(game, "Early Harvest", 3, "Forest");
        // The agent's first choice of player is the other one: their lands untap, and the forests that paid stay tapped.
        Assert.All(theirs, id => Assert.False(game.State.Object(id).Tapped));
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.Name == "Forest" && x.Tapped));
    }

    [Fact]
    public void FathomFeederExilesFromEachOpponentsLibraryOnly()
    {
        // "{3}{u}{b}: draw a card. Each opponent exiles the top card of their library."
        var game = Started();
        var feeder = Put(game, Cards.Named("Fathom Feeder"), 0);
        for (var i = 0; i < 3; i++)
        {
            Put(game, Cards.Basic("Island"), 0);
            Put(game, Cards.Basic("Swamp"), 0);
        }
        var (mine, theirs) = (game.P0().Library.Count, game.P1().Library.Count);
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == feeder);
        game.Take(ability, P0);
        game.ResolveStack();
        Assert.Equal(mine - 1, game.P0().Library.Count);
        Assert.Equal(theirs - 1, game.P1().Library.Count);
        Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile);
        Assert.Equal(P1, game.State.Objects.Values.Single(x => x.Zone == Zone.Exile).Owner);
    }

    [Fact]
    public void YaroksFenlurkerTakesACardFromEachOpponentsHand()
    {
        // "When this creature enters, each opponent exiles a card from their hand."
        var game = Started();
        Put(game, Bear, 0, Zone.Hand);
        Put(game, Ox, 1, Zone.Hand);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Put(game, Cards.Named("Yarok's Fenlurker"), 0);
        Settle(game);
        Assert.Equal(theirs - 1, game.P1().Hand.Count);
        Assert.Equal(mine, game.P0().Hand.Count);
    }

    [Fact]
    public void BlitzHellionIsShuffledIntoItsOwnersLibrary()
    {
        // "At the beginning of the end step, this creature's owner shuffles it into their library."
        var game = Started();
        var hellion = Put(game, Cards.Named("Blitz Hellion"), 0);
        var library = game.P0().Library.Count;
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Library, game.State.Object(hellion).Zone);
        Assert.Equal(library + 1, game.P0().Library.Count);
    }

    [Fact]
    public void IchorRatsGiveEachPlayerAPoisonCounter()
    {
        // "When this creature enters, each player gets a poison counter."
        var game = Started();
        Put(game, Cards.Named("Ichor Rats"), 0);
        Settle(game);
        Assert.Equal(1, game.P0().Poison);
        Assert.Equal(1, game.P1().Poison);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Chittering Rats", "Bane of Bala Ged", "Exhume", "Curfew", "Early Harvest", "Fathom Feeder", "Yarok's Fenlurker", "Blitz Hellion", "Ichor Rats", "Parallax Wave", "Gaea's Blessing" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
