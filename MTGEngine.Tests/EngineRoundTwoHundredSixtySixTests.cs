using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-six: override batch 161 — attack and block requirements (508.1d, 509.1c): the
/// active player's creatures made to attack this turn and destroyed at the end step if they didn't, a standing "attack
/// with at least one creature", a target made to block an attacking wolf, a requirement waiting for its creature's
/// controller's next combat, and "controlled continuously since the beginning of the turn". Found on the way: a limit on
/// attackers kept chosen creatures over those that must attack, a creature told to block one attacker kept the block its
/// controller chose for another, and a creature that can block any number blocked only the first attacker it must.
/// </summary>
public sealed class EngineRoundTwoHundredSixtySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Plays one side: activates <see cref="Activate"/> or casts <see cref="Cast"/> once, at the first chance where
    /// <see cref="When"/> holds; targets <see cref="Picks"/> (else the fewest it must); declares <see cref="Attack"/> and
    /// <see cref="Blocks"/>; answers <see cref="Yes"/>. Records the targets it was offered and, at each priority, whether
    /// the activation or cast was offered.
    /// </summary>
    sealed class Script : IDecisionMaker
    {
        bool _done;

        public ObjectId? Activate { get; set; }
        public ObjectId? Cast { get; set; }
        public Func<GameState, bool> When { get; set; } = _ => true;
        public ObjectId[] Attack { get; set; } = [];
        public (ObjectId Blocker, ObjectId Attacker)[] Blocks { get; set; } = [];
        public ObjectId[] Picks { get; set; } = [];
        public bool Yes { get; set; }
        public Action<GameState, Decision> Hook { get; set; }
        public List<ImmutableList<TargetRef>> Asked { get; } = [];
        public List<(Step Step, PlayerId Active, bool Offered)> Chances { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Hook?.Invoke(state, decision);
            switch (decision)
            {
                case ChooseAction act:
                {
                    var i = act.Options.FindIndex(x => x is ActivateAbility a && a.Source == Activate || x is CastSpell c && c.Card == Cast);
                    Chances.Add((state.Step, state.ActivePlayer, i >= 0));
                    if (!_done && i >= 0 && When(state))
                    {
                        _done = true;
                        return DecisionResponse.Choose(i);
                    }
                    return DecisionResponse.Pass;
                }
                case ChooseTargets targets:
                {
                    Asked.Add(targets.Candidates);
                    var picked = targets.Candidates.Where(x => x.IsObject && Picks.Contains(x.Object.Value)).Take(targets.Max).ToList();
                    if (picked.Count < targets.Min)
                        picked.AddRange(targets.Candidates.Except(picked).Take(targets.Min - picked.Count));
                    return DecisionResponse.Of(picked);
                }
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains));
                case ChooseBlockers blockers:
                    return new DecisionResponse(Blocks: blockers.LegalBlocks.Where(Blocks.Contains).ToImmutableList());
                case YesNo:
                    return new DecisionResponse(Yes: Yes);
                case ChooseOne:
                    return DecisionResponse.Choose(0);
                default:
                    return new DecisionResponse();
            }
        }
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

    static Game Started(IDecisionMaker first, IDecisionMaker second)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), first, second, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static void Lands(Game game, int player, string land, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(land), player);
    }

    /// <summary>The creatures declared as attackers this turn.</summary>
    static ImmutableList<ObjectId> Attacked(Game game) =>
        game.State.ThisTurnEventList.OfType<AttackersDeclared>().SelectMany(x => x.Attackers).ToImmutableList();

    static ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Blocked(Game game) =>
        game.State.ThisTurnEventList.OfType<BlockersDeclared>().SelectMany(x => x.Blocks).ToImmutableList();

    static bool UpkeepOf(GameState state, PlayerId player) => state.ActivePlayer == player && state.Step == Step.Upkeep;

    /// <summary>Runs <paramref name="act"/> once, the first time the opponent's upkeep gives anyone a decision.</summary>
    static Action<GameState, Decision> OnceInUpkeep(PlayerId whose, Action act)
    {
        var done = false;
        return (state, _) =>
        {
            if (done || !UpkeepOf(state, whose))
                return;
            done = true;
            act();
        };
    }

    // --- Siren's Call ------------------------------------------------------------------------------------------------

    [Fact]
    public void SirensCallMakesTheActivePlayersCreaturesAttackAndDestroysThoseThatDidnt()
    {
        // "Creatures the active player controls attack this turn if able. At the beginning of the next end step, destroy all
        // non-wall creatures that player controls that didn't attack this turn. Ignore this effect for each creature the
        // player didn't control continuously since the beginning of the turn."
        var us = new Script { When = state => UpkeepOf(state, P1) };
        var them = new Script();
        var game = Started(us, them);
        Lands(game, 0, "Island", 1);
        us.Cast = Put(game, Cards.Named("Siren's Call"), 0, Zone.Hand);
        var able = Put(game, Bear("Able"), 1);
        var tapped = Put(game, Bear("Tapped"), 1);
        var wall = Put(game, Cards.Named("Wall of Stone"), 1);
        var late = Put(game, Bear("Late"), 1, Zone.Hand);
        // One taps before the spell; one arrives after the turn began (summoning sick, and not controlled since).
        them.Hook = OnceInUpkeep(P1, () =>
        {
            game.Emit(new Tapped(tapped));
            game.MoveToZone(late, Zone.Battlefield, P1);
        });

        game.PlayTurn(P1);

        Assert.Equal([able], Attacked(game));
        Assert.Equal(Zone.Battlefield, Where(game, able));
        // Tapped, it couldn't attack, and is destroyed all the same; a wall isn't; nor what they haven't controlled since the turn began.
        Assert.Equal(Zone.Graveyard, Where(game, tapped));
        Assert.Equal(Zone.Battlefield, Where(game, wall));
        Assert.Equal(Zone.Battlefield, Where(game, late));
    }

    [Fact]
    public void SirensCallIsCastOnlyDuringAnOpponentsTurnBeforeAttackers()
    {
        // "Cast this spell only during an opponent's turn, before attackers are declared."
        var us = new Script { When = _ => false };
        var game = Started(us, new Script());
        Lands(game, 0, "Island", 1);
        us.Cast = Put(game, Cards.Named("Siren's Call"), 0, Zone.Hand);
        Put(game, Bear(), 1);

        game.PlayTurn(P1);
        game.PlayTurn(P0);

        Assert.Contains(us.Chances, x => x is { Active.Value: 1, Step: Step.Upkeep, Offered: true });
        Assert.Contains(us.Chances, x => x is { Active.Value: 1, Step: Step.BeginCombat, Offered: true });
        Assert.DoesNotContain(us.Chances, x => x is { Active.Value: 1, Offered: true } && x.Step >= Step.DeclareAttackers);
        Assert.DoesNotContain(us.Chances, x => x is { Active.Value: 0, Offered: true });
    }

    // --- Maddening Imp -------------------------------------------------------------------------------------------------

    [Fact]
    public void MaddeningImpDestroysEachOfThoseCreaturesThatDidntAttack()
    {
        // "{t}: Non-wall creatures the active player controls attack this turn if able. At the beginning of the next end step,
        // destroy each of those creatures that didn't attack this turn. Activate only during an opponent's turn and only before combat."
        var us = new Script { When = state => UpkeepOf(state, P1) };
        var them = new Script();
        var game = Started(us, them);
        us.Activate = Put(game, Cards.Named("Maddening Imp"), 0);
        var able = Put(game, Bear("Able"), 1);
        var tapped = Put(game, Bear("Tapped"), 1);
        var wall = Put(game, Cards.Named("Wall of Stone"), 1);
        them.Hook = OnceInUpkeep(P1, () => game.Emit(new Tapped(tapped)));

        game.PlayTurn(P1);

        Assert.Equal([able], Attacked(game));
        Assert.Equal(Zone.Battlefield, Where(game, able));
        Assert.Equal(Zone.Graveyard, Where(game, tapped));
        Assert.Equal(Zone.Battlefield, Where(game, wall));
    }

    [Fact]
    public void MaddeningImpIsActivatedOnlyDuringAnOpponentsTurnBeforeCombat()
    {
        var us = new Script { When = _ => false };
        var game = Started(us, new Script());
        us.Activate = Put(game, Cards.Named("Maddening Imp"), 0);
        Put(game, Bear(), 1);

        game.PlayTurn(P1);
        game.PlayTurn(P0);

        Assert.Contains(us.Chances, x => x is { Active.Value: 1, Step: Step.Upkeep or Step.Main1, Offered: true });
        Assert.DoesNotContain(us.Chances, x => x is { Active.Value: 1, Offered: true } && x.Step >= Step.BeginCombat);
        Assert.DoesNotContain(us.Chances, x => x is { Active.Value: 0, Offered: true });
    }

    // --- Nettling Imp, Norritt, Arcum's Whistle ----------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NettlingImpMakesItsTargetAttackOrBeDestroyed(bool tapIt)
    {
        // "{t}: Choose target non-wall creature the active player has controlled continuously since the beginning of the turn.
        // That creature attacks this turn if able. Destroy it at the beginning of the next end step if it didn't attack this turn."
        var game = default(Game);
        var target = default(ObjectId);
        var other = default(ObjectId);
        var late = default(ObjectId);
        var us = new Script { When = state => UpkeepOf(state, P1) };
        var them = new Script
        {
            Hook = OnceInUpkeep(P1, () =>
            {
                game.MoveToZone(late, Zone.Battlefield, P1);
                if (tapIt)
                    game.Emit(new Tapped(target));
            }),
        };
        game = Started(us, them);
        us.Activate = Put(game, Cards.Named("Nettling Imp"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        target = Put(game, Bear("Target"), 1);
        other = Put(game, Bear("Other"), 1);
        var wall = Put(game, Cards.Named("Wall of Stone"), 1);
        late = Put(game, Bear("Late"), 1, Zone.Hand);
        us.Picks = [target];

        game.PlayTurn(P1);

        // Only a non-wall creature the active player has controlled since the turn began is a target.
        var offered = Assert.Single(us.Asked);
        Assert.Equal(new[] { target, other }.OrderBy(x => x.Value), offered.Select(x => x.Object.Value).OrderBy(x => x.Value));
        Assert.DoesNotContain(TargetRef.Of(wall), offered);
        Assert.DoesNotContain(TargetRef.Of(late), offered);
        Assert.DoesNotContain(TargetRef.Of(mine), offered);
        Assert.Equal(tapIt ? [] : [target], Attacked(game));
        Assert.Equal(tapIt ? Zone.Graveyard : Zone.Battlefield, Where(game, target));
        Assert.Equal(Zone.Battlefield, Where(game, other));
    }

    [Fact]
    public void NorrittWorksOnItsControllersOwnTurnBeforeAttackers()
    {
        // "Activate only before attackers are declared": in its controller's own turn too, on their own creature.
        var us = new Script { When = state => UpkeepOf(state, P0) };
        var game = Started(us, new Script());
        us.Activate = Put(game, Cards.Named("Norritt"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        us.Picks = [mine];

        game.PlayTurn(P0);

        Assert.Equal([mine], Attacked(game));
        Assert.DoesNotContain(us.Chances, x => x is { Active.Value: 0, Offered: true } && x.Step >= Step.DeclareAttackers);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArcumsWhistleIsAvoidedByPayingTheCreaturesManaValue(bool pays)
    {
        // "That player may pay {x}, where x is that creature's mana value. If they don't pay, the creature attacks this turn if
        // able, and at the beginning of the next end step, destroy it if it didn't attack this turn."
        var us = new Script { When = state => UpkeepOf(state, P1) };
        var them = new Script { Yes = pays };
        var game = Started(us, them);
        us.Activate = Put(game, Cards.Named("Arcum's Whistle"), 0);
        Lands(game, 0, "Island", 3);
        Lands(game, 1, "Forest", 2);
        var target = Put(game, Bear("Target"), 1);
        us.Picks = [target];

        game.PlayTurn(P1);

        Assert.Equal(pays ? [] : [target], Attacked(game));
        Assert.Equal(Zone.Battlefield, Where(game, target));
        Assert.Equal(pays ? 2 : 0, game.BattlefieldOf(1).Count(x => x.Card.Name == "Forest" && x.Tapped));
    }

    // --- Total War -----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TotalWarDestroysTheUntappedCreaturesThatStayedHome(bool attacks)
    {
        // "Whenever a player attacks with one or more creatures, destroy all untapped non-wall creatures that player controls that
        // didn't attack, except for creatures the player hasn't controlled continuously since the beginning of the turn."
        var game = default(Game);
        var tapped = default(ObjectId);
        var late = default(ObjectId);
        var them = new Script { Hook = OnceInUpkeep(P1, () => { game.Emit(new Tapped(tapped)); game.MoveToZone(late, Zone.Battlefield, P1); }) };
        game = Started(new Script(), them);
        Put(game, Cards.Named("Total War"), 0);
        var attacker = Put(game, Bear("Attacker"), 1);
        var home = Put(game, Bear("Home"), 1);
        tapped = Put(game, Bear("Tapped"), 1);
        var wall = Put(game, Cards.Named("Wall of Stone"), 1);
        late = Put(game, Bear("Late"), 1, Zone.Hand);
        var ours = Put(game, Bear("Ours"), 0);
        them.Attack = attacks ? [attacker] : [];

        game.PlayTurn(P1);

        Assert.Equal(attacks ? Zone.Graveyard : Zone.Battlefield, Where(game, home));
        Assert.Equal(Zone.Battlefield, Where(game, attacker));
        Assert.Equal(Zone.Battlefield, Where(game, tapped));
        Assert.Equal(Zone.Battlefield, Where(game, wall));
        Assert.Equal(Zone.Battlefield, Where(game, late));
        // Only the attacking player's creatures.
        Assert.Equal(Zone.Battlefield, Where(game, ours));
    }

    // --- Trove of Temptation -------------------------------------------------------------------------------------------

    [Fact]
    public void TroveOfTemptationMakesAnOpponentAttackWithACreatureOfTheirChoice()
    {
        // "Each opponent must attack you or a planeswalker you control with at least one creature each combat if able": which
        // one is theirs to choose, among those that can attack (not tapped, not summoning sick).
        var game = default(Game);
        var tapped = default(ObjectId);
        var late = default(ObjectId);
        var them = new Script { Hook = OnceInUpkeep(P1, () => { game.Emit(new Tapped(tapped)); game.MoveToZone(late, Zone.Battlefield, P1); }) };
        game = Started(new Script(), them);
        Put(game, Cards.Named("Trove of Temptation"), 0);
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        tapped = Put(game, Bear("Tapped"), 1);
        late = Put(game, Bear("Late"), 1, Zone.Hand);
        them.Picks = [second];

        game.PlayTurn(P1);

        Assert.Equal([second], Attacked(game));
        var offered = Assert.Single(them.Asked);
        Assert.Equal(new[] { first, second }.OrderBy(x => x.Value), offered.Select(x => x.Object.Value).OrderBy(x => x.Value));
    }

    [Fact]
    public void TroveOfTemptationAsksNothingOfAnAttackThatMeetsItOrOfItsController()
    {
        var them = new Script();
        var us = new Script();
        var game = Started(us, them);
        Put(game, Cards.Named("Trove of Temptation"), 0);
        var first = Put(game, Bear("First"), 1);
        Put(game, Bear("Second"), 1);
        Put(game, Bear("Ours"), 0);
        them.Attack = [first];

        game.PlayTurn(P1);
        Assert.Equal([first], Attacked(game));
        Assert.Empty(them.Asked);

        // Its controller's own attack isn't required.
        game.PlayTurn(P0);
        Assert.Empty(Attacked(game));
    }

    [Fact]
    public void TroveOfTemptationNeverMakesAPlayerPayToAttack()
    {
        // "Creatures can't attack you unless their controller pays {2} for each creature": a cost to attack is never required (508.1d).
        var them = new Script { Yes = true };
        var game = Started(new Script(), them);
        Put(game, Cards.Named("Trove of Temptation"), 0);
        Put(game, Cards.Named("Ghostly Prison"), 0);
        Lands(game, 1, "Forest", 2);
        Put(game, Bear("Only"), 1);

        game.PlayTurn(P1);

        Assert.Empty(Attacked(game));
        Assert.Empty(them.Asked);
        Assert.DoesNotContain(game.BattlefieldOf(1), x => x.Card.Name == "Forest" && x.Tapped);
    }

    [Fact]
    public void TroveOfTemptationPicksTheOnlyCreatureThatCanAttack()
    {
        var them = new Script();
        var game = Started(new Script(), them);
        Put(game, Cards.Named("Trove of Temptation"), 0);
        var only = Put(game, Bear("Only"), 1);
        Put(game, Cards.Named("Wall of Stone"), 1);

        game.PlayTurn(P1);

        Assert.Equal([only], Attacked(game));
        Assert.Empty(them.Asked);
    }

    // --- Tolsimir, Midnight's Light ------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TolsimirMakesATargetBlockTheWolfWhenHeAttacks(bool tolsimirAttacks)
    {
        // "Whenever a wolf you control attacks, if Tolsimir attacked this combat, target creature an opponent controls blocks
        // that wolf this combat if able."
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var tolsimir = Put(game, Cards.Named("Tolsimir, Midnight's Light"), 0);
        Settle(game);
        var wolf = game.BattlefieldOf(0).Single(x => x.Card.Subtypes.Contains("Wolf")).Id;
        var blocker = Put(game, Bear("Blocker"), 1);
        Put(game, Bear("Other"), 1);
        us.Picks = [blocker];
        us.Attack = tolsimirAttacks ? [tolsimir, wolf] : [wolf];

        game.PlayTurn(P0);

        Assert.Equal(tolsimirAttacks ? [(blocker, wolf)] : [], Blocked(game));
    }

    // --- Sizzling Soloist ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void SizzlingSoloistsSecondResolutionMakesTheTargetAttackInItsControllersNextCombat(int entering)
    {
        // "Alliance — Whenever another creature you control enters, target creature an opponent controls can't block this turn.
        // If this is the second time this ability has resolved this turn, that creature attacks during its controller's next
        // combat phase if able."
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        Put(game, Cards.Named("Sizzling Soloist"), 0);
        var target = Put(game, Bear("Target"), 1);
        Put(game, Bear("Other"), 1);
        us.Picks = [target];
        for (var i = 0; i < entering; i++)
        {
            Put(game, Bear($"Ally{i}"), 0);
            Settle(game);
        }

        game.PlayTurn(P1);

        Assert.Equal(entering == 2 ? [target] : [], Attacked(game));
    }

    [Fact]
    public void SizzlingSoloistsRequirementWaitsPastTheTurnsCombatAndAnotherPlayersTurn()
    {
        // Set off in the opponent's end step, the requirement is for their next turn's combat, past the turn in between.
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        Put(game, Cards.Named("Sizzling Soloist"), 0);
        var target = Put(game, Bear("Target"), 1);
        us.Picks = [target];
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.End, P1));
        for (var i = 0; i < 2; i++)
        {
            Put(game, Bear($"Ally{i}"), 0);
            Settle(game);
        }
        Assert.Single(game.State.DelayedTriggers);

        game.PlayTurn(P0);
        Assert.Single(game.State.DelayedTriggers);
        Assert.DoesNotContain(game.State.Temporary, x => x.Target == target && x.Restrictions?.Contains("MustAttack") == true);

        game.PlayTurn(P1);
        Assert.Equal([target], Attacked(game));
        Assert.Empty(game.State.DelayedTriggers);
    }

    // --- Requirements maximized: bugs in cards already executable ------------------------------------------------------

    [Fact]
    public void AnAttackLimitKeepsTheCreatureThatMustAttack()
    {
        // Juggernaut "attacks each combat if able"; Silent Arbiter: "no more than one creature can attack each combat". Of
        // the declarations within the limit, one with Juggernaut obeys a requirement and one with only the bear obeys none.
        var us = new Script();
        var game = Started(us, new Script());
        var juggernaut = Put(game, Cards.Named("Juggernaut"), 0);
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Silent Arbiter"), 1);
        us.Attack = [bear];

        game.PlayTurn(P0);

        Assert.Equal([juggernaut], Attacked(game));
    }

    [Fact]
    public void ALuredAttackerTakesTheBlockerFromTheBlockItsControllerChose()
    {
        // Lure: "All creatures able to block enchanted creature do so." Blocking the other attacker obeys no requirement;
        // blocking the lured one obeys one, so that is the block.
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var lured = Put(game, Bear("Lured"), 0);
        Put(game, Cards.Named("Lure"), 0, attachTo: lured);
        var plain = Put(game, Bear("Plain"), 0);
        var blocker = Put(game, Bear("Blocker"), 1);
        us.Attack = [lured, plain];
        them.Blocks = [(blocker, plain)];

        game.PlayTurn(P0);

        Assert.Equal([(blocker, lured)], Blocked(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrimordialOozeCostsXToKeepUntappedAndDealsXIfNotPaid(bool pays)
    {
        // "At the beginning of your upkeep, put a +1/+1 counter on this creature. Then you may pay {x}, where x is the number
        // of +1/+1 counters on it. If you don't, tap this creature and it deals x damage to you." With two counters, x is 2:
        // paying taps two lands (it cost nothing), and not paying deals 2 damage (it dealt none).
        var us = new Script { Yes = pays };
        var game = Started(us, new Script());
        var ooze = Put(game, Cards.Named("Primordial Ooze"), 0);
        game.Emit(new CountersChanged(ooze, "+1/+1", 1));
        Lands(game, 0, "Island", 3);
        var life = game.State.Player(P0).Life;

        game.PlayTurn(P0);

        Assert.Equal(pays ? 2 : 0, game.BattlefieldOf(0).Count(x => x.Card.Name == "Island" && x.Tapped));
        Assert.Equal(pays ? life : life - 2, game.State.Player(P0).Life);
        // Kept untapped, it attacks as it must.
        Assert.Equal(pays ? [ooze] : [], Attacked(game));
    }

    [Fact]
    public void BlazeOfGloryBlocksEachAttackingCreature()
    {
        // "Target creature defending player controls can block any number of creatures this turn. It blocks each attacking
        // creature this turn if able": every one of them, not just the first.
        var us = new Script();
        var them = new Script { When = state => state.Step == Step.DeclareAttackers };
        var game = Started(us, them);
        var first = Put(game, Bear("First"), 0);
        var second = Put(game, Bear("Second"), 0);
        var blocker = Put(game, Cards.Vanilla("Big", "{4}", 1, 9), 1);
        Lands(game, 1, "Plains", 1);
        them.Cast = Put(game, Cards.Named("Blaze of Glory"), 1, Zone.Hand);
        them.Picks = [blocker];
        us.Attack = [first, second];

        game.PlayTurn(P0);

        Assert.Equal(new[] { (blocker, first), (blocker, second) }.OrderBy(x => x.Item2.Value), Blocked(game).OrderBy(x => x.Attacker.Value));
    }
}
