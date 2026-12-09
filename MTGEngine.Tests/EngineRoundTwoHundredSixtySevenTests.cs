using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-seven: override batch 162 — correctness fixes in cards already counted executable.
/// Targets are checked again as a spell or ability resolves (608.2b); soulbond pairs only as a creature enters; a trigger
/// "this turn" about what an earlier sentence chose is a delayed trigger; "shares a color with" reads the other object's
/// colors with continuous effects; a "prevent the next N damage" shield meeting several sources' damage prevents what its
/// player chooses (615.7); Diluvian Primordial casts from its opponents' graveyards.
/// </summary>
public sealed class EngineRoundTwoHundredSixtySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the given option; passes priority. Notes the shield-order questions it's asked.</summary>
    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public List<ChooseOne> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                Asked.Add(one);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne chosen => new DecisionResponse(pick?.Invoke(chosen) ?? 0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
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

    /// <summary>Casts a card from P0's hand, leaving it on the stack.</summary>
    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        Flush(game);
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    /// <summary>Gives an object a keyword (or changes its types) until end of turn, as an effect would.</summary>
    static void Give(Game game, ObjectId id, params string[] keywords) =>
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [.. keywords], game.State.Turn)));

    static void Retype(Game game, ObjectId id, TypeChange types) =>
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [], game.State.Turn, TypeChange: types)));

    /// <summary>The turn ends (its cleanup's expirations) and the next begins.</summary>
    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    static bool Fizzled(Game game) => game.Log.OfType<Fizzled>().Any();

    // ---- Targets checked again as the spell resolves (608.2b) ----

    [Fact]
    public void ASpellWhoseCreatureTargetStopsBeingACreatureDoesNothing()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var unsummon = CastOnly(game, Cards.Named("Unsummon"));
        // It's an artifact now, no longer a creature: "return target creature to its owner's hand" has no legal target.
        Retype(game, bear, new TypeChange(Types: ["Artifact"]));
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.True(Fizzled(game));
        Assert.Equal(Zone.Graveyard, Where(game, unsummon));
    }

    [Fact]
    public void ASpellWhoseTargetIsStillACreatureResolves()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Unsummon"));
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, bear));
        Assert.False(Fizzled(game));
    }

    [Fact]
    public void ATargetThatGainsHexproofOrProtectionIsNoLongerLegal()
    {
        // "Destroy target creature": the bear gains hexproof (it's an opponent's) before Murder resolves.
        var game = Started();
        var bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Murder"));
        Give(game, bear, "Hexproof");
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.True(Fizzled(game));

        // Protection from black, against a black spell.
        game = Started();
        bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Murder"));
        Give(game, bear, "Protection", "ProtectionFromBlack");
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, bear));

        // Protection from white doesn't stop a black spell.
        game = Started();
        bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Murder"));
        Give(game, bear, "Protection", "ProtectionFromWhite");
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void ATargetThatLeftAndCameBackIsANewObject()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Unsummon"));
        // Blinked: exiled and returned before the spell resolves (rule 400.7).
        game.MoveToZone(bear, Zone.Exile, P1);
        game.MoveToZone(bear, Zone.Battlefield, P1);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.True(Fizzled(game));
    }

    [Fact]
    public void ATargetThatChangesControllerNoLongerMatchesAnOpponentControls()
    {
        // "Destroy target creature an opponent controls. Then draw a card for each creature that died this turn."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Deadly Embrace"));
        game.GainControl([bear], P0, null, EffectContext.Snapshot(game.State, P0, null));
        var hand = game.P0().Hand.Count;
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(P0, game.State.Object(bear).Controller);
        // The whole spell did nothing: no card drawn either.
        Assert.Equal(hand, game.P0().Hand.Count);
        Assert.True(Fizzled(game));
    }

    [Fact]
    public void WithOneOfTwoTargetsIllegalTheOtherIsStillAffected()
    {
        // "Return target creature you control and target creature you don't control to their owners' hands."
        var game = Started();
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        CastOnly(game, Cards.Named("Peel from Reality"));
        Give(game, theirs, "Hexproof");
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, mine));
        Assert.Equal(Zone.Battlefield, Where(game, theirs));
        Assert.False(Fizzled(game));
    }

    [Fact]
    public void UpToTwoTargetsAffectOnlyThoseStillLegal()
    {
        // "Return up to two target creatures to their owners' hands."
        var game = Started();
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        CastOnly(game, Cards.Named("Into the Void"));
        Give(game, second, "Shroud");
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, first));
        Assert.Equal(Zone.Battlefield, Where(game, second));

        // Both illegal: it does nothing.
        game = Started();
        first = Put(game, Bear("First"), 1);
        second = Put(game, Bear("Second"), 1);
        CastOnly(game, Cards.Named("Into the Void"));
        Give(game, first, "Shroud");
        Give(game, second, "Shroud");
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, first));
        Assert.Equal(Zone.Battlefield, Where(game, second));
        Assert.True(Fizzled(game));
    }

    // ---- Soulbond pairs as a creature enters, not as it changes hands (702.95a) ----

    [Fact]
    public void GainingControlOfACreatureDoesNotOfferASoulbondPairing()
    {
        var game = Started();
        var familiar = Put(game, Cards.Named("Druid's Familiar"), 0);
        game.CheckStateAndTriggers();
        // A permanent of the opponent's that entered on an earlier turn as no creature (an artifact until that turn ended),
        // a creature now.
        var bear = Put(game, Bear(), 1);
        Retype(game, bear, new TypeChange(Types: ["Artifact"]));
        game.CheckStateAndTriggers();
        NextTurn(game, P0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).IsCreature);

        game.GainControl([bear], P0, null, EffectContext.Snapshot(game.State, P0, null));
        game.CheckStateAndTriggers();

        Assert.Null(game.State.Object(familiar).PairedWith);
        Assert.Null(game.State.Object(bear).PairedWith);

        // A creature that enters still pairs.
        var other = Put(game, Bear("Other"), 0, sick: true);
        game.CheckStateAndTriggers();
        Assert.Equal(familiar, game.State.Object(other).PairedWith);
    }

    // ---- "When that creature dies this turn": a delayed trigger the sentence before sets up ----

    [Fact]
    public void InitiateOfBloodFlipsWhenTheCreatureItDamagedDiesThisTurn()
    {
        // "{t}: this creature deals 1 damage to target creature that was dealt damage this turn. When that creature dies
        // this turn, flip this creature."
        var game = Started();
        var initiate = Put(game, Cards.Named("Initiate of Blood // Goka the Unjust"), 0);
        var bear = Put(game, Bear(), 1);
        game.DealDamage(null, TargetRef.Of(bear), 1, combat: false);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == initiate), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.True(game.State.Object(initiate).Transformed);
        Assert.Equal("Goka the Unjust", game.State.Object(initiate).Card.Name);
    }

    [Fact]
    public void InitiateOfBloodDoesNotFlipWhenTheCreatureDiesOnALaterTurn()
    {
        var game = Started();
        var initiate = Put(game, Cards.Named("Initiate of Blood // Goka the Unjust"), 0);
        var big = Put(game, Cards.Vanilla("Big", "{2}{G}", 3, 3), 1);
        game.DealDamage(null, TargetRef.Of(big), 1, combat: false);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == initiate), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, big));

        NextTurn(game, P1);
        game.MoveToZone(big, Zone.Graveyard, P1);
        Settle(game);
        Assert.False(game.State.Object(initiate).Transformed);
    }

    [Fact]
    public void MakeYourMarkMakesASpiritOnlyWhenThatCreatureDies()
    {
        // "Target creature gets +1/+0 until end of turn. When that creature dies this turn, create a 3/2 red and white spirit creature token."
        var game = Started();
        var other = Put(game, Bear("Other"), 1);
        var bear = Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Make Your Mark"));
        Settle(game);
        var target = game.State.Temporary.Single(x => x.Power == 1).Target;
        var bystander = target == bear ? other : bear;

        game.MoveToZone(bystander, Zone.Graveyard, P1);
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Subtypes.Contains("Spirit"));

        game.MoveToZone(target, Zone.Graveyard, P1);
        Settle(game);
        var spirit = Assert.Single(game.State.Battlefield, x => x.Card.Subtypes.Contains("Spirit"));
        Assert.Equal(P0, spirit.Controller);
    }

    [Fact]
    public void SearingBloodDealsThreeToTheControllerOfTheCreatureThatDied()
    {
        // "{this} deals 2 damage to target creature. When that creature dies this turn, {this} deals 3 damage to the creature's controller."
        var game = Started();
        Put(game, Bear(), 1);
        CastOnly(game, Cards.Named("Searing Blood"));
        Settle(game);

        Assert.Equal(17, game.P1().Life);
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void ArcbondFiresEachTimeThatCreatureIsDealtDamageThisTurn()
    {
        // "Choose target creature. Whenever that creature is dealt damage this turn, it deals that much damage to each other creature and each player."
        var game = Started();
        var big = Put(game, Cards.Vanilla("Big", "{4}{G}", 6, 6), 1);
        var bystander = Put(game, Cards.Vanilla("Wall", "{4}", 0, 9), 0);
        CastOnly(game, Cards.Named("Arcbond"));
        Settle(game);

        game.DealDamage(null, TargetRef.Of(big), 2, combat: false);
        Settle(game);
        Assert.Equal(18, game.P0().Life);
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(2, game.State.Object(bystander).Damage);

        // Again: it lasts the turn.
        game.DealDamage(null, TargetRef.Of(big), 1, combat: false);
        Settle(game);
        Assert.Equal(17, game.P0().Life);

        // Not on the next turn.
        NextTurn(game, P1);
        game.DealDamage(null, TargetRef.Of(big), 1, combat: false);
        Settle(game);
        Assert.Equal(17, game.P0().Life);
    }

    // ---- "Shares a color with": the other object's colors with continuous effects ----

    [Fact]
    public void JadedResponseSeesACreatureMadeBlackByAStaticAbility()
    {
        // "Counter target spell if it shares a color with a creature you control", the green bear being black under
        // Darkest Hour's "all creatures are black".
        var game = Started();
        Put(game, Cards.Named("Darkest Hour"), 0);
        Put(game, Bear("Green Bear"), 0);
        var victim = Put(game, Bear("Victim"), 1);
        var murder = CastOnly(game, Cards.Named("Murder"));
        var response = Put(game, Cards.Named("Jaded Response"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == response), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, murder));
        Assert.Equal(Zone.Battlefield, Where(game, victim));
    }

    [Fact]
    public void JadedResponseLetsASpellOfNoSharedColorResolve()
    {
        var game = Started();
        Put(game, Bear("Green Bear"), 0);
        var victim = Put(game, Bear("Victim"), 1);
        CastOnly(game, Cards.Named("Murder"));
        var response = Put(game, Cards.Named("Jaded Response"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == response), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, victim));
    }

    // ---- 615.7: a "prevent the next N damage" shield meeting several sources' damage ----

    [Fact]
    public void TheAffectedPlayerChoosesWhichDamageAShieldPrevents()
    {
        // A 4/4 blocked by a 3/3 and a 1/1 with deathtouch, with "prevent the next 3 damage" on it: its controller has the
        // shield prevent the deathtouch damage first, and it survives the 2 of the 3/3's that are left.
        var agent = new EagerAgent(pick: one => one.Options.ToList().FindIndex(x => x.StartsWith("Viper")));
        var game = Started(agent);
        var attacker = Put(game, Cards.Vanilla("Attacker", "{3}{G}", 4, 4), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        var viper = Put(game, Cards.Vanilla("Viper", "{B}", 1, 1) with { Keywords = ["Deathtouch"] }, 1);
        game.Emit(new ShieldCreated(new PreventionShield(game.State.NextShieldId, P0, null, 3, false, [TargetRef.Of(attacker)], null, null, null, game.State.Turn)));

        game.DealDamageAtOnce([(ogre, TargetRef.Of(attacker), 3), (viper, TargetRef.Of(attacker), 1)], combat: true);
        game.CheckStateAndTriggers();

        Assert.Single(agent.Asked, x => x.Prompt == Game.ShieldDamageOrderPrompt);
        Assert.Equal(Zone.Battlefield, Where(game, attacker));
        Assert.Equal(1, game.State.Object(attacker).Damage);
    }

    [Fact]
    public void AShieldMeetingOneSourcesDamageAsksNothing()
    {
        var agent = new EagerAgent();
        var game = Started(agent);
        var attacker = Put(game, Cards.Vanilla("Attacker", "{3}{G}", 4, 4), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        game.Emit(new ShieldCreated(new PreventionShield(game.State.NextShieldId, P0, null, 2, false, [TargetRef.Of(attacker)], null, null, null, game.State.Turn)));

        game.DealDamageAtOnce([(ogre, TargetRef.Of(attacker), 3)], combat: true);

        Assert.DoesNotContain(agent.Asked, x => x.Prompt == Game.ShieldDamageOrderPrompt);
        Assert.Equal(1, game.State.Object(attacker).Damage);
    }

    // ---- Diluvian Primordial ----

    [Fact]
    public void DiluvianPrimordialCastsASpellFromAnOpponentsGraveyardAndExilesIt()
    {
        // "When this creature enters, for each opponent, you may cast up to one target instant or sorcery card from that
        // player's graveyard without paying its mana cost. If a spell cast this way would be put into a graveyard, exile it instead."
        var game = Started();
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);
        var mine = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Diluvian Primordial"), 0);
        Settle(game);

        Assert.Equal(17, game.P1().Life);
        Assert.Equal(Zone.Exile, Where(game, bolt));
        // Not from its controller's own graveyard.
        Assert.Equal(Zone.Graveyard, Where(game, mine));
    }
}
