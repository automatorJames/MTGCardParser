using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-four: override batch 149, linked abilities and last-known information — "that
/// player" in a leaves-the-battlefield ability is the player the enters ability targeted, "that spell's mana value" is
/// read from the spell as it last was on the stack, a play permission lasts while the permanent that gave it remains —
/// and, found on the way, "unless its controller pays {x}" and "echo {x}" that cost nothing, and "soulshift x" that
/// never triggered.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no as told, the largest number or the smallest; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, bool most = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: most ? asked.Max : asked.Min),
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

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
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

    /// <summary>Four mana of every color.</summary>
    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    /// <summary>Exactly this mana: the colored symbols as written, the generic part colorless.</summary>
    static void Mana(Game game, string symbols, int player = 0)
    {
        var cost = ManaCost.Parse(symbols);
        foreach (var (color, amount) in cost.Colored)
            game.Emit(new ManaAdded(new PlayerId(player), color, amount));
        if (cost.Generic + cost.Colorless > 0)
            game.Emit(new ManaAdded(new PlayerId(player), null, cost.Generic + cost.Colorless));
    }

    static void Cast(Game game, ObjectId card, PlayerId? player = null) =>
        game.Take(game.LegalActions(player ?? P0).OfType<CastSpell>().First(x => x.Card == card), player ?? P0);

    static bool CanCast(Game game, ObjectId card, bool free = false) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Free == free);

    static void NextTurn(Game game)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    [Theory]
    [InlineData("Laquatus's Champion", 6)]
    [InlineData("Soul Scourge", 3)]
    public void TheLeavesAbilityGivesTheLifeBackToThePlayerTheEntersAbilityTargeted(string name, int life)
    {
        // "When this creature enters, target player loses 6 life. When this creature leaves the battlefield, that player
        // gains 6 life": linked abilities, the same player both times, not the creature's controller.
        var game = Started();
        var champion = Put(game, Cards.Named(name), 0);
        Settle(game);
        Assert.Equal(20 - life, Life(game, P1));

        game.MoveToZone(champion, Zone.Graveyard);
        Settle(game);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
    }

    [Fact]
    public void TheLinkHoldsWhenTheCreatureLeavesBeforeItsEntersAbilityResolves()
    {
        // The enters ability's target is chosen as it goes on the stack; killed in response, the creature's leaves ability
        // resolves first: that player gains 6, then loses 6.
        var game = Started();
        var champion = Put(game, Cards.Named("Laquatus's Champion"), 0);
        game.CheckStateAndTriggers();
        game.MoveToZone(champion, Zone.Graveyard);
        Settle(game);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
    }

    [Theory]
    [InlineData("{1}{W}", true)]
    [InlineData("{2}{W}", false)]
    public void KellanCastsAPermanentSpellUpToTheTriggeringSpellsManaValueOrPutsALand(string cost, bool cast)
    {
        // "Whenever you cast a spell from anywhere other than your hand, you may cast a permanent spell with equal or lesser
        // mana value from your hand without paying its mana cost. If you don't, you may put a land card from your hand
        // onto the battlefield."
        var game = Started();
        Put(game, Cards.Named("Kellan, the Kid"), 0);
        var exiled = Put(game, Bear("Exiled Bear"), 0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(exiled, P0, game.State.Object(exiled).ZoneChangeCount, null, false)));
        var inHand = Put(game, Cards.Vanilla("Hand Knight", cost, 2, 2), 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Plains"), 0, Zone.Hand);
        Mana(game, "{1}{G}");

        Cast(game, exiled);
        Settle(game);

        Assert.Equal(cast ? Zone.Battlefield : Zone.Hand, Where(game, inHand));
        Assert.Equal(cast ? Zone.Hand : Zone.Battlefield, Where(game, land));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void VegaDrawsForASpellCastFromAnywhereButTheHand(bool fromExile, int drawn)
    {
        // "Whenever you cast a spell from anywhere other than your hand, draw a card." (The spell's condition was judged
        // with nothing to judge it in, so it never triggered.)
        var game = Started();
        Put(game, Cards.Named("Vega, the Watcher"), 0);
        var bear = Put(game, Bear(), 0, fromExile ? Zone.Exile : Zone.Hand);
        if (fromExile)
            game.Emit(new PermissionGranted(new PlayPermission(bear, P0, game.State.Object(bear).ZoneChangeCount, null, false)));
        Mana(game, "{1}{G}");
        var hand = game.State.Player(P0).Hand.Count - (fromExile ? 0 : 1);

        Cast(game, bear);
        Settle(game);

        Assert.Equal(hand + drawn, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void KellanDoesNotTriggerOnASpellCastFromTheHand()
    {
        var game = Started();
        Put(game, Cards.Named("Kellan, the Kid"), 0);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Plains"), 0, Zone.Hand);
        Mana(game, "{1}{G}");

        Cast(game, bear);
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, land));
    }

    [Theory]
    [InlineData("{2}{G}", false, Zone.Battlefield)]
    [InlineData("{2}{G}", true, Zone.Battlefield)]
    [InlineData("{3}{G}", false, Zone.Hand)]
    [InlineData("{3}{G}", true, Zone.Hand)]
    public void RashmiComparesWithTheSpellAsItLastWasOnTheStack(string topCost, bool countered, Zone ends)
    {
        // "Whenever you cast your first spell each turn, reveal the top card of your library. You may cast it without paying
        // its mana cost if it's a spell with lesser mana value. If you don't cast it, put it into your hand." An {x}{g}
        // spell cast with x = 3 has mana value 4 on the stack; countered before the trigger resolves, it is judged as it
        // last was there (rule 608.2h), not as the card in the graveyard (mana value 1).
        var game = Started();
        Put(game, Cards.Named("Rashmi, Eternities Crafter"), 0);
        var top = Put(game, Cards.Vanilla("Top Beast", topCost, 3, 3), 0, Zone.Library);
        var hydra = Put(game, Cards.Vanilla("Hydra", "{X}{G}", 2, 2), 0, Zone.Hand);
        Mana(game, "{3}{G}");

        Cast(game, hydra);
        game.CheckStateAndTriggers();
        if (countered)
            game.CounterSpell(hydra);
        Settle(game);

        Assert.Equal(ends, Where(game, top));
    }

    [Fact]
    public void IntetsPermissionLastsWhileThatIntetRemainsOnTheBattlefield()
    {
        // "You may pay {2}{u}. If you do, exile the top card of your library face down. … You may play that card without
        // paying its mana cost for as long as Intet remains on the battlefield." Past the turn, but not once Intet has
        // left, nor for an Intet that has come back (a new object).
        var game = Started();
        var intet = Put(game, Cards.Named("Intet, the Dreamer"), 0);
        var top = Put(game, Bear("Dreamt Bear"), 0, Zone.Library);
        Flush(game);
        game.Emit(new DamageDealt(intet, TargetRef.Of(P1), 6, true));
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, top));
        Assert.True(CanCast(game, top, free: true));
        NextTurn(game);
        Assert.True(CanCast(game, top, free: true));

        game.MoveToZone(intet, Zone.Hand);
        game.MoveToZone(intet, Zone.Battlefield);
        Assert.False(CanCast(game, top, free: true));
    }

    [Fact]
    public void IntetExilesNothingUnpaid()
    {
        var game = Started(new EagerAgent(yes: false));
        var intet = Put(game, Cards.Named("Intet, the Dreamer"), 0);
        var top = Put(game, Bear("Dreamt Bear"), 0, Zone.Library);
        Flush(game);
        game.Emit(new DamageDealt(intet, TargetRef.Of(P1), 6, true));
        Settle(game);

        Assert.Equal(Zone.Library, Where(game, top));
    }

    [Fact]
    public void LightningsPermissionLastsPastTheTurnWhileYouControlIt()
    {
        // "Whenever Lightning deals combat damage to a player, exile the top card of your library. You may play that card
        // for as long as you control Lightning." (It had ended with the turn, and outlasted Lightning.)
        var game = Started();
        var lightning = Put(game, Cards.Named("Lightning, Security Sergeant"), 0);
        var top = Put(game, Bear("Stolen Bear"), 0, Zone.Library);
        game.Emit(new DamageDealt(lightning, TargetRef.Of(P1), 2, true));
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, top));

        NextTurn(game);
        Flush(game);
        Assert.True(CanCast(game, top));

        game.MoveToZone(lightning, Zone.Graveyard);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void PraetorsGraspLetsYouPlayTheCardForAsLongAsItRemainsExiled()
    {
        // "Search target opponent's library for a card and exile it face down. Then that player shuffles. You may look at
        // and play that card for as long as it remains exiled." Not only this turn.
        var game = Started();
        var grasp = Put(game, Cards.Named("Praetor's Grasp"), 0, Zone.Hand);
        Mana(game, "{1}{B}{B}");
        Cast(game, grasp);
        Settle(game);
        var taken = game.State.Objects.Values.Single(x => x.Owner == P1 && x.Zone == Zone.Exile).Id;

        NextTurn(game);

        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == taken);
    }

    [Theory]
    [InlineData(0, Zone.Graveyard)]
    [InlineData(2, Zone.Battlefield)]
    public void UnlessItsControllerPaysXCostsTheXTheSpellWasCastWith(int spare, Zone ends)
    {
        // Clash of Wills with x = 2: "Counter target spell unless its controller pays {x}." ({x} had cost nothing.)
        var game = Started();
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var clash = Put(game, Cards.Named("Clash of Wills"), 1, Zone.Hand);
        Mana(game, "{1}{G}");
        Cast(game, bear);
        if (spare > 0)
            Mana(game, $"{{{spare}}}");
        Mana(game, "{2}{U}", 1);
        Cast(game, clash, P1);
        Settle(game);

        Assert.Equal(ends, Where(game, bear));
    }

    [Theory]
    [InlineData(20, Zone.Graveyard)]
    [InlineData(3, Zone.Battlefield)]
    public void VolcanoHellionsEchoCostsYourLifeTotal(int life, Zone ends)
    {
        // "This creature has echo {x}, where x is your life total." With four forests: payable at 3 life, not at 20.
        var game = Started(new EagerAgent(most: false));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var hellion = Put(game, Cards.Named("Volcano Hellion"), 0);
        Settle(game);
        game.ChangeLife(P0, life - Life(game, P0), "test");

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(ends, Where(game, hellion));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Hand)]
    public void KodamaOfTheCenterTreeSoulshiftsUpToTheSpiritsYouControl(bool another, Zone ends)
    {
        // "{this} has soulshift x, where x is the number of spirits you control." When it dies, a one-mana spirit card
        // comes back, with another spirit around or not: x is counted as it was just before, with Kodama itself (ruling).
        var game = Started();
        var kodama = Put(game, Cards.Named("Kodama of the Center Tree"), 0);
        if (another)
            Put(game, Cards.Vanilla("Spirit Friend", "{1}{W}", 1, 1, "Spirit"), 0);
        var lost = Put(game, Cards.Vanilla("Lost Spirit", "{W}", 1, 1, "Spirit"), 0, Zone.Graveyard);
        Settle(game);

        game.MoveToZone(kodama, Zone.Graveyard);
        Settle(game);

        Assert.Equal(ends, Where(game, lost));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BaralAndKariZevCastASmallerSpellSharingATypeOrMakeRagavan(bool cast)
    {
        // "Whenever you cast your first instant or sorcery spell each turn, you may cast a spell with lesser mana value that
        // shares a card type with it from your hand without paying its mana cost. If you don't, create Ragavan, … It gains
        // haste until end of turn."
        var game = Started();
        Put(game, Cards.Named("Baral and Kari Zev"), 0);
        var think = Put(game, Cards.Named("Think Twice"), 0, Zone.Hand);
        // Shock, an instant of mana value 1; or a one-mana creature, which shares no type with Think Twice.
        var small = Put(game, cast ? Cards.Named("Shock") : Cards.Vanilla("Scout", "{G}", 1, 1), 0, Zone.Hand);
        Mana(game, "{1}{U}");

        Cast(game, think);
        Settle(game);

        Assert.Equal(cast, Where(game, small) != Zone.Hand);
        var ragavan = game.State.Battlefield.SingleOrDefault(x => x.Card.Name.Equals("first mate ragavan", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(cast, ragavan is null);
        if (ragavan is not null)
            Assert.True(Characteristics.Of(game.State, ragavan).HasKeyword("Haste"));
    }
}
