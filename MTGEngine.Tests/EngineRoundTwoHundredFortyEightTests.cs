using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-eight: override batch 143 — combat and damage history: the creatures that dealt
/// damage to a creature this turn, what blocked or was blocked since your last upkeep, an opponent a creature has
/// previously dealt damage to, the creatures that could have attacked, and the creatures blocked by the targets this turn.
/// </summary>
public sealed class EngineRoundTwoHundredFortyEightTests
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

    /// <summary>Targets only <paramref name="picks"/>; attacks only with <paramref name="attackers"/>; never blocks; answers yes; passes priority.</summary>
    sealed class PickingAgent(ObjectId[] picks = null, ObjectId[] attackers = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && (picks ?? []).Contains(x.Object.Value)).Take(targets.Max)),
                ChooseAttackers offered => DecisionResponse.Of(offered.Candidates.Where(x => (attackers ?? []).Contains(x))),
                ChooseBlockers => new DecisionResponse(Blocks: []),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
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

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int PlusOnes(Game game, ObjectId id) => game.State.Object(id).CountersOf("+1/+1");

    static void Damage(Game game, ObjectId source, ObjectId target, int amount = 1) => game.Emit(new DamageDealt(source, TargetRef.Of(target), amount, true));

    /// <summary>A turn begins for <paramref name="player"/> and its upkeep with it; what triggers then resolves.</summary>
    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    // --- The creatures that dealt damage to it this turn -----------------------------------------------------------------

    [Fact]
    public void BrineHagShrinksWhatDealtDamageToItForGood()
    {
        // "When this creature dies, the base power and toughness of each creature that dealt damage to it this turn become 0/2."
        var game = Started();
        var hag = Put(game, Cards.Named("Brine Hag"), 0);
        var striker = Put(game, Bear("Striker"), 1);
        var elsewhere = Put(game, Bear("Elsewhere"), 1);
        var idle = Put(game, Bear("Idle"), 1);
        Damage(game, striker, hag);
        // Damage to another creature doesn't count.
        Damage(game, elsewhere, striker);
        game.Destroy(hag);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, hag));
        Assert.Equal((0, 2), (Traits(game, striker).Power, Traits(game, striker).Toughness));
        Assert.Equal((2, 2), (Traits(game, elsewhere).Power, Traits(game, elsewhere).Toughness));
        Assert.Equal((2, 2), (Traits(game, idle).Power, Traits(game, idle).Toughness));
        // It lasts indefinitely: past the turn's end.
        game.Emit(new TemporaryEffectsExpired(game.State.Turn + 3));
        Assert.Equal(0, Traits(game, striker).Power);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GiantAlbatrossDestroysEachCreatureThatDealtDamageToItUnlessItsControllerPaysLife(bool opponentPays)
    {
        // "When this creature dies, you may pay {1}{u}. If you do, for each creature that dealt damage to this creature this
        // turn, destroy that creature unless its controller pays 2 life. A creature destroyed this way can't be regenerated."
        var game = Started(new EagerAgent(), new EagerAgent(opponentPays));
        var albatross = Put(game, Cards.Named("Giant Albatross"), 0);
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        var idle = Put(game, Bear("Idle"), 1);
        Damage(game, first, albatross);
        Damage(game, second, albatross);
        Flush(game);
        game.Destroy(albatross);
        Settle(game);

        var expected = opponentPays ? Zone.Battlefield : Zone.Graveyard;
        Assert.Equal(expected, Where(game, first));
        Assert.Equal(expected, Where(game, second));
        Assert.Equal(Zone.Battlefield, Where(game, idle));
        Assert.Equal(opponentPays ? 16 : 20, game.P1().Life);
    }

    [Fact]
    public void GiantAlbatrossDoesNothingUnpaid()
    {
        // Without the {1}{u} paid, nothing is destroyed.
        var game = Started(new EagerAgent(false), new EagerAgent(false));
        var albatross = Put(game, Cards.Named("Giant Albatross"), 0);
        var striker = Put(game, Bear("Striker"), 1);
        Damage(game, striker, albatross);
        Flush(game);
        game.Destroy(albatross);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, striker));
    }

    // --- Previously dealt damage by it ----------------------------------------------------------------------------------

    [Fact]
    public void DiseasedVerminHitsOnlyAnOpponentItHasDealtDamageTo()
    {
        // "At the beginning of your upkeep, this creature deals x damage to target opponent previously dealt damage by it,
        // where x is the number of infection counters on it."
        var game = Started();
        var vermin = Put(game, Cards.Named("Diseased Vermin"), 0);
        var other = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(vermin, "infection", 2));
        // Damage by another creature doesn't make the opponent a target.
        game.Emit(new DamageDealt(other, TargetRef.Of(P1), 2, false));
        Upkeep(game, P0);
        Assert.Equal(20, game.P1().Life);

        // Dealt damage by it in an earlier turn: still "previously".
        game.Emit(new DamageDealt(vermin, TargetRef.Of(P1), 1, false));
        Upkeep(game, P1);
        Upkeep(game, P0);
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void DiseasedVerminForgetsWhatItDidBeforeItLeft()
    {
        // A creature that leaves and returns is a new object, without the old one's past.
        var game = Started();
        var vermin = Put(game, Cards.Named("Diseased Vermin"), 0);
        game.Emit(new DamageDealt(vermin, TargetRef.Of(P1), 1, false));
        game.MoveToZone(vermin, Zone.Hand, P0);
        game.MoveToZone(vermin, Zone.Battlefield, P0);
        game.Emit(new CountersChanged(vermin, "infection", 2));
        Upkeep(game, P0);
        Assert.Equal(20, game.P1().Life);
    }

    // --- Since your last upkeep -----------------------------------------------------------------------------------------

    [Fact]
    public void WiitigoGrowsOnlyIfItBlockedOrWasBlockedSinceYourLastUpkeep()
    {
        // "At the beginning of your upkeep, put a +1/+1 counter on this creature if it has blocked or been blocked since your
        // last upkeep. Otherwise, remove a +1/+1 counter from it."
        var game = Started();
        var wiitigo = Put(game, Cards.Named("Wiitigo"), 0);
        var foe = Put(game, Bear("Foe"), 1);
        Upkeep(game, P0);
        var counters = PlusOnes(game, wiitigo);

        // Blocked in your turn: one more at your next upkeep.
        game.Emit(new AttackersDeclared(P0, [wiitigo]));
        game.Emit(new BlockersDeclared(P1, [(foe, wiitigo)]));
        Upkeep(game, P1);
        Upkeep(game, P0);
        Assert.Equal(counters + 1, PlusOnes(game, wiitigo));

        // That block came before the last upkeep: nothing since, one fewer.
        Upkeep(game, P1);
        Upkeep(game, P0);
        Assert.Equal(counters, PlusOnes(game, wiitigo));

        // Blocking in the opponent's turn counts too.
        Upkeep(game, P1);
        game.Emit(new AttackersDeclared(P1, [foe]));
        game.Emit(new BlockersDeclared(P0, [(wiitigo, foe)]));
        Upkeep(game, P0);
        Assert.Equal(counters + 1, PlusOnes(game, wiitigo));
    }

    [Fact]
    public void ShapeOfTheWiitigoCountsAnAttackInYourOwnTurn()
    {
        // "Put a +1/+1 counter on enchanted creature if it attacked or blocked since your last upkeep": an attack in your own
        // last turn is since your last upkeep (it was read as last turn only, the opponent's).
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Shape of the Wiitigo"), 0, attachTo: bear);
        Settle(game);
        Upkeep(game, P0);
        var counters = PlusOnes(game, bear);

        game.Emit(new AttackersDeclared(P0, [bear]));
        Upkeep(game, P1);
        Upkeep(game, P0);
        Assert.Equal(counters + 1, PlusOnes(game, bear));

        Upkeep(game, P1);
        Upkeep(game, P0);
        Assert.Equal(counters, PlusOnes(game, bear));
    }

    // --- Creatures that couldn't attack ---------------------------------------------------------------------------------

    [Fact]
    public void SeasonOfTheWitchDestroysTheUntappedCreaturesThatCouldHaveAttackedButDidnt()
    {
        // "At the beginning of the end step, destroy all untapped creatures that didn't attack this turn, except for creatures
        // that couldn't attack."
        var orator = default(ObjectId);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)),
            new PickingAgentProxy(() => orator), new PickingAgent(), 0);
        Put(game, Cards.Named("Season of the Witch"), 0);
        orator = Put(game, Cards.Named("Thunderous Orator"), 0);
        var stayer = Put(game, Bear("Stayer"), 0);
        var wall = Put(game, Cards.Named("Wall of Roots"), 0);
        var guard = Put(game, Bear("Guard"), 1);

        game.PlayTurn(P0);

        // The vigilant attacker attacked; the wall and the other player's creature couldn't attack.
        Assert.Equal(Zone.Battlefield, Where(game, orator));
        Assert.Equal(Zone.Graveyard, Where(game, stayer));
        Assert.Equal(Zone.Battlefield, Where(game, wall));
        Assert.Equal(Zone.Battlefield, Where(game, guard));
    }

    /// <summary>Attacks only with the creature <paramref name="attacker"/> names once it's known.</summary>
    sealed class PickingAgentProxy(Func<ObjectId> attacker) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => new PickingAgent(attackers: [attacker()]).Decide(state, decision);
    }

    // --- Creatures blocked by those creatures this turn -----------------------------------------------------------------

    [Fact]
    public void TritonTacticsTapsWhatItsCreaturesBlocked()
    {
        // "Up to two target creatures each get +0/+3 until end of turn. Untap those creatures. At this turn's next end of
        // combat, tap each creature that was blocked by one of those creatures this turn and it doesn't untap during its
        // controller's next untap step."
        var guard = default(ObjectId);
        var game = Started(new PickingAgentProxyTargets(() => guard), new EagerAgent(false));
        var blocked = Put(game, Bear("Blocked"), 0);
        var otherwise = Put(game, Bear("Otherwise"), 0);
        var free = Put(game, Bear("Free"), 0);
        guard = Put(game, Bear("Guard"), 1);
        var other = Put(game, Bear("Other"), 1);
        game.Emit(new Tapped(guard));
        Flush(game);
        var tactics = Put(game, Cards.Named("Triton Tactics"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == tactics), P0);
        game.ResolveStack();
        Assert.False(game.State.Object(guard).Tapped);
        Assert.Equal(5, Traits(game, guard).Toughness);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [blocked, otherwise, free]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(guard, blocked), (other, otherwise)]));
        Settle(game);
        // (As though they had vigilance, so the tapping is the spell's.)
        foreach (var attacker in new[] { blocked, otherwise, free })
            game.Emit(new Untapped(attacker));
        game.Emit(new StepBegan(Step.EndCombat, P0));
        Settle(game);

        Assert.True(game.State.Object(blocked).Tapped);
        Assert.Contains(game.State.Temporary, x => x.Target == blocked && x.DoesntUntap);
        Assert.False(game.State.Object(otherwise).Tapped);
        Assert.False(game.State.Object(free).Tapped);
        Assert.DoesNotContain(game.State.Temporary, x => x.Target == otherwise && x.DoesntUntap);
    }

    /// <summary>Targets only the creature <paramref name="pick"/> names once it's known.</summary>
    sealed class PickingAgentProxyTargets(Func<ObjectId> pick) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => new PickingAgent(picks: [pick()]).Decide(state, decision);
    }

    // --- Dealt damage by this creature ----------------------------------------------------------------------------------

    [Fact]
    public void WickedAkubaTargetsOnlyAPlayerItDealtDamageTo()
    {
        // "{b}: Target player dealt damage by this creature this turn loses 1 life": damage by another source doesn't count.
        var game = Started();
        var akuba = Put(game, Cards.Named("Wicked Akuba"), 0);
        var other = Put(game, Bear(), 0);
        Flush(game);
        game.Emit(new DamageDealt(other, TargetRef.Of(P1), 2, true));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == akuba);

        game.Emit(new DamageDealt(akuba, TargetRef.Of(P1), 2, true));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == akuba), P0);
        game.ResolveStack();
        Assert.Equal(19, game.P1().Life);
    }

    [Fact]
    public void HopeOfGhirapurTargetsOnlyAPlayerItDealtCombatDamageTo()
    {
        // "Sacrifice this: until your next turn, target player who was dealt combat damage by this this turn can't cast noncreature spells."
        var game = Started();
        var hope = Put(game, Cards.Named("Hope of Ghirapur"), 0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == hope);

        game.Emit(new DamageDealt(hope, TargetRef.Of(P1), 1, true));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == hope);
    }
}
