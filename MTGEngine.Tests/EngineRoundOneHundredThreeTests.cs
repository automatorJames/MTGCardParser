using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and three: "damage that would reduce your life total to less than 1 reduces it to 1
/// instead", "no more than one creature can attack each combat", "creatures entering don't cause abilities to trigger",
/// "artifact spells you cast have convoke", draws replaced for other players and under a condition ("except the first
/// one you draw in each of your draw steps", "that player skips that draw"), "whenever you tap an untapped creature an
/// opponent controls", and "you have no maximum hand size for the rest of the game".
/// </summary>
public sealed class EngineRoundOneHundredThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null, string land = "Island", int lands = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), first ?? new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static void Resolve(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    static void Say(Game game, string card, PlayerId controller)
    {
        foreach (var spell in Cards.Named(card).Abilities.OfType<SpellAbility>())
            Interpreter.Execute(spell.Effect, new EffectContext(game, controller, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
    }

    sealed class AttackOnlyAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAction => DecisionResponse.Pass,
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                _ => new DecisionResponse(),
            };
    }

    sealed class BlockEverythingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseBlockers blockers => new DecisionResponse(Blocks: blockers.LegalBlocks),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void AliFromCairoKeepsItsControllerAtOneLife()
    {
        // "Damage that would reduce your life total to less than 1 reduces it to 1 instead."
        var game = Started();
        Put(game, Cards.Named("Ali from Cairo"), 0);
        game.DealDamage(null, TargetRef.Of(P0), 30, combat: false);
        Assert.Equal(1, game.P0().Life);
        game.DealDamage(null, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal(1, game.P0().Life);
        // Its controller only, and losing life isn't damage.
        game.DealDamage(null, TargetRef.Of(P1), 5, combat: false);
        Assert.Equal(15, game.P1().Life);
        game.ChangeLife(P0, -1, "lose");
        Assert.Equal(0, game.P0().Life);
    }

    [Fact]
    public void ElderscaleWurmHoldsSevenLifeWhileItsControllerHasSeven()
    {
        // "As long as you have 7 or more life, damage that would reduce your life total to less than 7 reduces it to 7 instead."
        var game = Started();
        Put(game, Cards.Named("Elderscale Wurm"), 0);
        game.DealDamage(null, TargetRef.Of(P0), 15, combat: false);
        Assert.Equal(7, game.P0().Life);
        game.DealDamage(null, TargetRef.Of(P0), 4, combat: false);
        Assert.Equal(7, game.P0().Life);
        game.ChangeLife(P0, -1, "lose");
        game.DealDamage(null, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal(4, game.P0().Life);
    }

    [Fact]
    public void WorshipNeedsACreatureAndAngelsGraceLastsTheTurn()
    {
        // Worship: "if you control a creature, damage that would reduce your life total to less than 1 reduces it to 1 instead."
        var alone = Started();
        Put(alone, Cards.Named("Worship"), 0);
        alone.DealDamage(null, TargetRef.Of(P0), 25, combat: false);
        Assert.Equal(-5, alone.P0().Life);

        var guarded = Started();
        Put(guarded, Cards.Named("Worship"), 0);
        Put(guarded, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        guarded.DealDamage(null, TargetRef.Of(P0), 25, combat: false);
        Assert.Equal(1, guarded.P0().Life);

        // Angel's Grace: "until end of turn, damage that would reduce your life total to less than 1 reduces it to 1 instead."
        var grace = Started();
        Say(grace, "Angel's Grace", P0);
        grace.DealDamage(null, TargetRef.Of(P0), 25, combat: false);
        grace.DealDamage(null, TargetRef.Of(P1), 25, combat: false);
        Assert.Equal(1, grace.P0().Life);
        Assert.Equal(-5, grace.P1().Life);
    }

    [Fact]
    public void SilentArbiterLetsOneCreatureAttackAndOneBlock()
    {
        // "No more than one creature can attack each combat. No more than one creature can block each combat."
        var game = Started(new AttackOnlyAgent(), new BlockEverythingAgent());
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Named("Silent Arbiter"), 1);
        Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 1);

        game.PlayTurn(P0);

        Assert.Single(Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers);
        Assert.Single(Assert.Single(game.Log.OfType<BlockersDeclared>()).Blocks.Select(x => x.Blocker).Distinct());
    }

    [Fact]
    public void CrawlspaceLimitsOnlyAttacksOnItsController()
    {
        // "No more than two creatures can attack you each combat."
        var attacked = Started(new PassiveAgent(), new AttackOnlyAgent());
        Put(attacked, Cards.Named("Crawlspace"), 0);
        for (var i = 0; i < 3; i++)
            Put(attacked, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        attacked.PlayTurn(P1);
        Assert.Equal(2, Assert.Single(attacked.Log.OfType<AttackersDeclared>()).Attackers.Count);

        var attacking = Started(new AttackOnlyAgent(), new PassiveAgent());
        Put(attacking, Cards.Named("Crawlspace"), 0);
        for (var i = 0; i < 3; i++)
            Put(attacking, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        attacking.PlayTurn(P0);
        Assert.Equal(3, Assert.Single(attacking.Log.OfType<AttackersDeclared>()).Attackers.Count);
    }

    [Fact]
    public void TorporOrbSilencesCreaturesEnteringAndHushbringerTheirDyingToo()
    {
        // Torpor Orb: "creatures entering don't cause abilities to trigger." Mulldrifter draws nothing, Soul Warden gains nothing.
        var game = Started();
        Put(game, Cards.Named("Torpor Orb"), 1);
        Put(game, Cards.Named("Soul Warden"), 0);
        Put(game, Cards.Named("Mulldrifter"), 0);
        Resolve(game);
        Assert.Empty(game.P0().Hand);
        Assert.Equal(20, game.P0().Life);
        // Dying still does: Doomed Traveler leaves a spirit.
        var traveler = Put(game, Cards.Named("Doomed Traveler"), 0);
        game.MoveToZone(traveler, Zone.Graveyard, P0);
        Resolve(game);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Spirit"));

        // Hushbringer: "creatures entering or dying don't cause abilities to trigger."
        var hushed = Started();
        Put(hushed, Cards.Named("Hushbringer"), 1);
        var silent = Put(hushed, Cards.Named("Doomed Traveler"), 0);
        hushed.MoveToZone(silent, Zone.Graveyard, P0);
        Resolve(hushed);
        Assert.DoesNotContain(hushed.BattlefieldOf(0), x => x.IsToken);

        // Without either, both trigger.
        var loud = Started();
        Put(loud, Cards.Named("Mulldrifter"), 0);
        Resolve(loud);
        Assert.Equal(2, loud.P0().Hand.Count);
    }

    [Fact]
    public void ChiefEngineerGivesArtifactSpellsConvoke()
    {
        // "Artifact spells you cast have convoke."
        var game = Started();
        var bonesplitter = Put(game, Cards.Named("Bonesplitter"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}", 2, 2), 0, Zone.Hand);
        Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 0);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == bonesplitter);

        Put(game, Cards.Named("Chief Engineer"), 0);
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == bonesplitter);
        // Not creature spells, and not the opponent's artifact spells.
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == bear);

        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == bonesplitter), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(bonesplitter).Zone);
        Assert.Contains(game.BattlefieldOf(0), x => x.Tapped && !x.Card.IsLand);
    }

    [Fact]
    public void AlhammarretsArchiveDoublesEveryDrawButTheDrawStepsFirst()
    {
        // "If you would draw a card except the first one you draw in each of your draw steps, draw two cards instead."
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Named("Alhammarret's Archive"), 0);
        game.Draw(P0, 1);
        Assert.Equal(2, game.P0().Hand.Count);
        // An opponent's draws aren't its business.
        game.Draw(P1, 1);
        Assert.Single(game.P1().Hand);

        // The first turn has no draw; the next one's draw step draws one card, not two.
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(3, game.P0().Hand.Count);
    }

    [Fact]
    public void NotionThiefTakesAnOpponentsDrawsAndPossessedPortalSkipsThemAll()
    {
        // Notion Thief: "if an opponent would draw a card except the first one they draw in each of their draw steps, instead that player skips that draw and you draw a card."
        var game = Started();
        Put(game, Cards.Named("Notion Thief"), 0);
        game.Draw(P1, 2);
        Assert.Empty(game.P1().Hand);
        Assert.Equal(2, game.P0().Hand.Count);
        game.Draw(P0, 1);
        Assert.Equal(3, game.P0().Hand.Count);

        // Possessed Portal: "if a player would draw a card, that player skips that draw instead."
        var portal = Started();
        Put(portal, Cards.Named("Possessed Portal"), 0);
        portal.Draw(P0, 2);
        portal.Draw(P1, 2);
        Assert.Empty(portal.P0().Hand);
        Assert.Empty(portal.P1().Hand);
    }

    [Fact]
    public void BloodScrivenerReplacesADrawOnlyWithAnEmptyHand()
    {
        // "If you would draw a card while you have no cards in hand, instead you draw two cards and you lose 1 life."
        var game = Started();
        Put(game, Cards.Named("Blood Scrivener"), 0);
        game.Draw(P0, 1);
        Assert.Equal(2, game.P0().Hand.Count);
        Assert.Equal(19, game.P0().Life);
        game.Draw(P0, 1);
        Assert.Equal(3, game.P0().Hand.Count);
        Assert.Equal(19, game.P0().Life);

        // Breathstealer's Crypt: "if a player would draw a card, instead they draw a card and reveal it. …" — every player's draws.
        var crypt = Started();
        Put(crypt, Cards.Named("Breathstealer's Crypt"), 0);
        crypt.Draw(P1, 1);
        Assert.Single(crypt.P1().Hand);
    }

    [Fact]
    public void PlagiarizeTakesEveryDrawOfItsTargetThisTurn()
    {
        // "Until end of turn, if target player would draw a card, instead that player skips that draw and you draw a card."
        var game = Started(lands: 4);
        var plagiarize = Put(game, Cards.Named("Plagiarize"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == plagiarize), P0);
        game.ResolveStack();
        game.Draw(P1, 2);
        Assert.Empty(game.P1().Hand);
        Assert.Equal(2, game.P0().Hand.Count);
    }

    [Fact]
    public void IcewroughtSentryGrowsWhenItsControllerTapsAnOpposingCreature()
    {
        // "Whenever you tap an untapped creature an opponent controls, this creature gets +2/+1 until end of turn."
        var game = Started();
        var sentry = Put(game, Cards.Named("Icewrought Sentry"), 0);
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var other = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 1);
        var mine = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 0);
        var power = Characteristics.Of(game.State, game.State.Object(sentry)).Power;

        // Their own tapping, and tapping one's own creature, aren't it.
        game.Tap(other, P1);
        game.Tap(mine, P0);
        Resolve(game);
        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(sentry)).Power);

        game.Tap(theirs, P0);
        Resolve(game);
        Assert.Equal(power + 2, Characteristics.Of(game.State, game.State.Object(sentry)).Power);
    }

    [Fact]
    public void WanShiTongGrowsWhenAnOpponentSearchesAndTollsOfWarPaysForASacrifice()
    {
        // Wan Shi Tong, Librarian: "whenever an opponent searches their library, put a +1/+1 counter on wan shi tong and draw a card."
        var game = Started();
        var owl = Put(game, Cards.Named("Wan Shi Tong, Librarian"), 0);
        Resolve(game);
        var counters = game.State.Object(owl).CountersOf("+1/+1");
        var hand = game.P0().Hand.Count;
        game.Emit(new LibrarySearched(P0));
        Resolve(game);
        Assert.Equal(counters, game.State.Object(owl).CountersOf("+1/+1"));
        game.Emit(new LibrarySearched(P1));
        Resolve(game);
        Assert.Equal(counters + 1, game.State.Object(owl).CountersOf("+1/+1"));
        Assert.Equal(hand + 1, game.P0().Hand.Count);

        // Tolls of War: "whenever you sacrifice a permanent during your turn, create a 1/1 white ally creature token. this ability triggers only once each turn."
        var tolls = Started();
        Put(tolls, Cards.Named("Tolls of War"), 0);
        var bear = Put(tolls, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var wolf = Put(tolls, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 0);
        tolls.Sacrifice(P0, bear);
        Resolve(tolls);
        Assert.Single(tolls.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Ally"));
        tolls.Sacrifice(P0, wolf);
        Resolve(tolls);
        Assert.Single(tolls.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Ally"));
    }

    [Fact]
    public void PraetorsCounselRemovesTheMaximumHandSizeForTheRestOfTheGame()
    {
        // "… You have no maximum hand size for the rest of the game."
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Say(game, "Praetor's Counsel", P0);
        game.Draw(P0, 12);
        game.Draw(P1, 12);
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.True(game.P0().Hand.Count >= 12);
        Assert.Equal(7, game.P1().Hand.Count);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
        {
            "Ali from Cairo", "Elderscale Wurm", "Worship", "Angel's Grace", "Silent Arbiter", "Crawlspace", "Torpor Orb", "Hushbringer", "Doorkeeper Thrull", "Chief Engineer",
            "Alhammarret's Archive", "Notion Thief", "Possessed Portal", "Obstinate Familiar", "Plagiarize", "Chains of Mephistopheles", "Icewrought Sentry", "Wan Shi Tong, Librarian",
            "Tolls of War", "Praetor's Counsel", "Enter the Infinite",
        })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
