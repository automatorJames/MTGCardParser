namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventeen: words around a count or a place that the lowering dropped. "Up to" before
/// counted permanents ("return up to two lands you control") and before a discard ("discard up to two cards, then draw
/// that many") was a must; "discards any number of cards" was one card; "onto the battlefield tapped and the other
/// into your hand" and tokens "that are tapped and attacking" came untapped; a token copy "that's tapped and
/// attacking" was not attacking.
/// </summary>
public sealed class EngineRoundOneHundredSeventeenTests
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

    /// <summary>Takes as little as it may: the fewest of what is offered.</summary>
    sealed class SparingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Min),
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

    static Game Started(bool sparing = false)
    {
        IDecisionMaker first = sparing ? new SparingAgent() : new EagerAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, new EagerAgent(), 0);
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

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void KazanduStomperReturnsUpToTwoLands(bool sparing, int returned)
    {
        // "When this creature enters, return up to two lands you control to their owner's hand."
        var game = Started(sparing);
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0)).ToList();
        Put(game, Cards.Named("Kazandu Stomper"), 0);
        Settle(game);
        Assert.Equal(returned, lands.Count(id => game.State.Object(id).Zone == Zone.Hand));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void KineticAugurDiscardsUpToTwoAndDrawsThatMany(bool sparing, int discarded)
    {
        // "When this creature enters, discard up to two cards, then draw that many cards."
        var game = Started(sparing);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, 0, Zone.Hand);
        var (hand, yard, library) = (game.P0().Hand.Count, game.P0().Graveyard.Count, game.P0().Library.Count);
        Put(game, Cards.Named("Kinetic Augur"), 0);
        Settle(game);
        Assert.Equal(yard + discarded, game.P0().Graveyard.Count);
        Assert.Equal(library - discarded, game.P0().Library.Count);
        Assert.Equal(hand, game.P0().Hand.Count);
    }

    [Fact]
    public void FluxLetsEachPlayerDiscardAnyNumber()
    {
        // "Each player discards any number of cards, then draws that many cards. Draw a card."
        var game = Started();
        for (var i = 0; i < 3; i++)
        {
            Put(game, Bear, 0, Zone.Hand);
            Put(game, Ox, 1, Zone.Hand);
        }
        Put(game, Ox, 1, Zone.Hand);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        var (myLibrary, library) = (game.P0().Library.Count, game.P1().Library.Count);
        Cast(game, "Flux", 3, "Island");
        // The eager ones discard all they hold and draw as many, each their own number: three and four. Then you draw a card.
        Assert.Equal(theirs, game.P1().Graveyard.Count);
        Assert.Equal(library - theirs, game.P1().Library.Count);
        Assert.Equal(theirs, game.P1().Hand.Count);
        Assert.Equal(myLibrary - mine - 1, game.P0().Library.Count);
        Assert.Equal(mine + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void CultivatesLandEntersTapped()
    {
        // "Search your library for up to two basic land cards, reveal those cards, put one onto the battlefield tapped and the other into your hand, then shuffle."
        var game = Started();
        var hand = game.P0().Hand.Count;
        Cast(game, "Cultivate", 3, "Forest");
        // The three forests that paid were put there by the test; the one found is the one that came from the library.
        var found = Assert.Single(game.Log.OfType<ZoneMoved>(), x => x.From == Zone.Library && x.To == Zone.Battlefield);
        Assert.True(game.State.Object(found.Object).Tapped);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void HeroOfBladeholdsSoldiersAreTappedAndAttacking()
    {
        // "Whenever this creature attacks, create two 1/1 white soldier creature tokens that are tapped and attacking."
        var game = Started();
        var hero = Put(game, Cards.Named("Hero of Bladehold"), 0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [hero]));
        Settle(game);
        var soldiers = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(2, soldiers.Count);
        Assert.All(soldiers, x => Assert.True(x.Tapped && x.Attacking));
    }

    [Fact]
    public void FlamerushRidersCopyIsTappedAndAttacking()
    {
        // "Whenever this creature attacks, create a token that's a copy of another target attacking creature and that's tapped and attacking. Exile the token at end of combat."
        var game = Started();
        var rider = Put(game, Cards.Named("Flamerush Rider"), 0);
        var bear = Put(game, Bear, 0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [rider, bear]));
        Settle(game);
        var copy = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal("Bear", copy.Card.Name);
        Assert.True(copy.Tapped);
        Assert.True(copy.Attacking);
    }

    [Fact]
    public void ClifftopLookoutsLandEntersTapped()
    {
        // "When this creature enters, reveal cards from the top of your library until you reveal a land card. Put that card onto the battlefield tapped and the rest on the bottom of your library in a random order."
        var game = Started();
        Put(game, Cards.Named("Clifftop Lookout"), 0);
        Settle(game);
        var found = Assert.Single(game.Log.OfType<ZoneMoved>(), x => x.From == Zone.Library && x.To == Zone.Battlefield);
        Assert.True(game.State.Object(found.Object).Tapped);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void EaterOfHopeNeedsTwoOtherCreatures(int bears, bool offered)
    {
        // "{2}{b}, sacrifice two other creatures: destroy target creature."
        var game = Started();
        var eater = Put(game, Cards.Named("Eater of Hope"), 0);
        for (var i = 0; i < bears; i++)
            Put(game, Bear, 0);
        Put(game, Ox, 1);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        // The second ability: the first is "{b}, sacrifice another creature: regenerate this creature".
        var abilities = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == eater).ToList();
        Assert.Equal(offered ? 2 : 1, abilities.Count);
        if (!offered)
            return;
        game.Take(abilities.OrderBy(x => x.Index).Last(), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(eater).Zone);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Card.Name == "Bear");
    }

    [Fact]
    public void HellcarverDemonKeepsItselfWhenItSacrificesTheRest()
    {
        // "Whenever this creature deals combat damage to a player, sacrifice all other permanents you control and discard your hand. …"
        var game = Started();
        var demon = Put(game, Cards.Named("Hellcarver Demon"), 0);
        var bear = Put(game, Bear, 0);
        game.Emit(new DamageDealt(demon, TargetRef.Of(P1), 6, true));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(demon).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Kazandu Stomper", "Kinetic Augur", "Flux", "Cultivate", "Hero of Bladehold", "Flamerush Rider", "Clifftop Lookout", "Eater of Hope", "Hellcarver Demon" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
