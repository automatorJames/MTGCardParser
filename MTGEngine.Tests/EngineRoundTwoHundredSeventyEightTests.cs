using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-eight: battles in real games (310). A battle enters with defense counters equal
/// to its printed defense (310.4b), carried from the card data to <see cref="CardDefinition.Defense"/>; as a Siege enters
/// its controller chooses an opponent to protect it (310.11a); the protector's creatures block for it, and the protector
/// can't attack it; a Siege that changes hands to its protector gets a new one; a battle with no defense counters is put
/// into its owner's graveyard (704.5v), except a Siege whose defeat trigger is waiting: "when it's defeated, exile it, then
/// cast it transformed". The bot attacks its own Siege when it can defeat it and the attack isn't lethal. Ninjutsu's
/// creature attacks what the returned creature was attacking.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Plays one side: activates <see cref="Activate"/> once, at the first chance where <see cref="When"/> holds; targets
    /// <see cref="Picks"/> (else the fewest it must); declares <see cref="AttackAt"/>; blocks with <see cref="Blocks"/>.
    /// Records the attack decisions it was given.
    /// </summary>
    sealed class Script : IDecisionMaker
    {
        bool _done;

        public ObjectId? Activate { get; set; }
        public Func<GameState, bool> When { get; set; } = _ => true;
        public (ObjectId Attacker, TargetRef At)[] AttackAt { get; set; } = [];
        public (ObjectId Blocker, ObjectId Attacker)[] Blocks { get; set; } = [];
        public ObjectId[] Picks { get; set; } = [];
        public List<ChooseAttackers> Asked { get; } = [];
        public List<ChooseBlockers> AskedToBlock { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act:
                {
                    var i = act.Options.FindIndex(x => x is ActivateAbility a && a.Source == Activate);
                    if (!_done && i >= 0 && When(state))
                    {
                        _done = true;
                        return DecisionResponse.Choose(i);
                    }
                    return DecisionResponse.Pass;
                }
                case ChooseTargets targets:
                {
                    var picked = targets.Candidates.Where(x => x.IsObject && Picks.Contains(x.Object.Value)).Take(targets.Max).ToList();
                    if (picked.Count < targets.Min)
                        picked.AddRange(targets.Candidates.Except(picked).Take(targets.Min - picked.Count));
                    return DecisionResponse.Of(picked);
                }
                case ChooseAttackers attackers:
                    Asked.Add(attackers);
                    return new DecisionResponse(Objects: [], Attacks: [.. AttackAt]);
                case ChooseBlockers blockers:
                    AskedToBlock.Add(blockers);
                    return new DecisionResponse(Blocks: blockers.LegalBlocks.Where(Blocks.Contains).ToImmutableList());
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return DecisionResponse.Choose(0);
                default:
                    return new DecisionResponse();
            }
        }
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

    static CardDefinition Bear(string name = "Bear", int power = 2, int toughness = 2) => Cards.Vanilla(name, "{1}{G}", power, toughness);

    static CardDefinition Walker(int loyalty, string name = "Walker") =>
        new(name, ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Test"], null, null, loyalty, [], [], []);

    // The card data doesn't give battles their defense yet (CardInfo.Defense is empty for every card), so the tests give
    // these two Sieges the defense printed on them: Invasion of Dominaria 5, Invasion of Belenon 5.
    static CardDefinition Dominaria() => Cards.Named("Invasion of Dominaria // Serra Faithkeeper") with { Defense = 5 };

    static CardDefinition Belenon() => Cards.Named("Invasion of Belenon // Belenon War Anthem") with { Defense = 5 };

    static int Defense(Game game, ObjectId id) => game.State.Object(id).CountersOf(Game.DefenseCounter);

    static ImmutableDictionary<ObjectId, TargetRef> Declared(Game game) =>
        game.State.ThisTurnEventList.OfType<AttackersDeclared>().SelectMany(x => x.Targets ?? ImmutableDictionary<ObjectId, TargetRef>.Empty).ToImmutableDictionary();

    // --- Entering ------------------------------------------------------------------------------------------------------

    [Fact]
    public void ASiegeCastEntersWithItsPrintedDefenseAndAnOpponentToProtectIt()
    {
        // "(As a Siege enters, choose an opponent to protect it. …)" "When this Siege enters, create a 2/2 white and blue Knight creature token with vigilance."
        var game = Started(new Script(), new Script());
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var siege = Put(game, Belenon(), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == siege), P0);
        Settle(game);

        var battle = game.State.Object(siege);
        Assert.Equal(Zone.Battlefield, battle.Zone);
        Assert.Equal(5, Defense(game, siege));
        Assert.Equal(P1, Game.ProtectorOf(battle));
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && Characteristics.Of(game.State, x).Subtypes.Contains("Knight"));
    }

    [Fact]
    public void ABattleWithoutADefenseInTheDataStaysWithNoCounters()
    {
        // A battle with no defense in the data enters with no counters and isn't put into the graveyard for having none.
        var game = Started(new Script(), new Script());
        var siege = Put(game, Cards.Named("Invasion of Belenon // Belenon War Anthem") with { Defense = null }, 0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(siege).Zone);
        Assert.Equal(0, Defense(game, siege));
        Assert.Equal(P1, Game.ProtectorOf(game.State.Object(siege)));
    }

    // --- Attacking and blocking ----------------------------------------------------------------------------------------

    [Fact]
    public void ItsControllerAttacksTheSiegeAndItsProtectorBlocksForIt()
    {
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var siege = Put(game, Dominaria(), 0);
        Settle(game);
        var big = Put(game, Bear("Big", 3, 3), 0);
        var small = Put(game, Bear("Small", 2, 2), 0);
        var wall = Put(game, Bear("Wall", 0, 4), 1);
        us.AttackAt = [(big, TargetRef.Of(siege)), (small, TargetRef.Of(siege))];
        them.Blocks = [(wall, small)];

        game.PlayTurn(P0);

        Assert.Contains(TargetRef.Of(siege), us.Asked[0].Defenders);
        Assert.Contains((wall, small), them.AskedToBlock[0].LegalBlocks);
        // The unblocked 3 removed three of its five counters; the blocked one dealt nothing to it.
        Assert.Equal(2, Defense(game, siege));
        Assert.Equal(Zone.Battlefield, game.State.Object(siege).Zone);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void ItsProtectorCantAttackItUntilItChangesHandsAndGetsANewProtector()
    {
        var them = new Script();
        var game = Started(new Script(), them);
        var siege = Put(game, Dominaria(), 0);
        Settle(game);
        var raider = Put(game, Bear("Raider", 2, 2), 1);
        them.AttackAt = [(raider, TargetRef.Of(siege))];

        game.PlayTurn(P1);

        // P1 protects it, so it isn't something P1 may attack: the pairing is refused.
        Assert.DoesNotContain(TargetRef.Of(siege), them.Asked[0].Defenders);
        Assert.Equal(5, Defense(game, siege));

        // P1 gains control of it: a Siege's protector must be an opponent of its controller, so P0 protects it now.
        game.Emit(new ControlChanged(siege, P1));
        game.CheckStateAndTriggers();
        Assert.Equal(P0, Game.ProtectorOf(game.State.Object(siege)));

        game.PlayTurn(P1);

        Assert.Contains(TargetRef.Of(siege), them.Asked[1].Defenders);
        Assert.Equal(3, Defense(game, siege));
    }

    // --- Defeat --------------------------------------------------------------------------------------------------------

    [Fact]
    public void ADefeatedSiegeIsExiledAndCastTransformedForFree()
    {
        // "When it's defeated, exile it, then cast it transformed": Serra Faithkeeper, a 4/4 flying, vigilance angel.
        var us = new Script();
        var game = Started(us, new Script());
        var siege = Put(game, Dominaria(), 0);
        Settle(game);
        var giant = Put(game, Bear("Giant", 5, 5), 0);
        us.AttackAt = [(giant, TargetRef.Of(siege))];

        game.PlayTurn(P0);

        var angel = game.State.Object(siege);
        Assert.Equal(Zone.Battlefield, angel.Zone);
        Assert.True(angel.Transformed);
        Assert.Equal("Serra Faithkeeper", angel.Card.Name);
        Assert.Equal(P0, angel.Controller);
        Assert.True(Characteristics.Of(game.State, angel).HasKeyword("Flying"));
        // From the battlefield to exile, cast from there (with no lands, so for free), and never to the graveyard (704.5v waits for the trigger).
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == siege && x.From == Zone.Battlefield && x.To == Zone.Exile);
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == siege && x.From == Zone.Exile && x.To == Zone.Stack);
        Assert.DoesNotContain(game.Log.OfType<ZoneMoved>(), x => x.Object == siege && x.To == Zone.Graveyard);
    }

    [Fact]
    public void DamageShortOfItsDefenseDoesntDefeatIt()
    {
        var us = new Script();
        var game = Started(us, new Script());
        var siege = Put(game, Dominaria(), 0);
        Settle(game);
        var bear = Put(game, Bear("Bear", 4, 4), 0);
        us.AttackAt = [(bear, TargetRef.Of(siege))];

        game.PlayTurn(P0);

        Assert.Equal(1, Defense(game, siege));
        Assert.False(game.State.Object(siege).Transformed);
        Assert.DoesNotContain(game.Log.OfType<ZoneMoved>(), x => x.Object == siege && x.To == Zone.Exile);
    }

    [Fact]
    public void ABattleWithNoDefenseCountersIsPutIntoItsOwnersGraveyard()
    {
        // 704.5v, for a battle that isn't a Siege (no defeat trigger to wait for); and none while it has a counter left.
        var game = Started(new Script(), new Script());
        var battle = Put(game, new CardDefinition("Test Battle", ManaCost.Parse("{2}"), [], ["Battle"], [], null, null, null, [], [], [], Defense: 3), 0);
        Settle(game);
        Assert.Equal(3, Defense(game, battle));

        game.Emit(new CountersChanged(battle, Game.DefenseCounter, -2));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, game.State.Object(battle).Zone);

        game.Emit(new CountersChanged(battle, Game.DefenseCounter, -1));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(battle).Zone);
    }

    // --- Ninjutsu ------------------------------------------------------------------------------------------------------

    [Fact]
    public void NinjutsusCreatureAttacksWhatTheReturnedCreatureWasAttacking()
    {
        // "Ninjutsu {1}{U}": the bear attacking the planeswalker is returned, and the ninja attacks the planeswalker.
        var us = new Script();
        var game = Started(us, new Script());
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        var ninja = Put(game, Cards.Named("Ninja of the Deep Hours"), 0, Zone.Hand);
        us.AttackAt = [(bear, TargetRef.Of(walker))];
        us.Activate = ninja;
        us.When = state => state.Step == Step.DeclareBlockers;
        us.Picks = [bear];

        game.PlayTurn(P0);

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(ninja).Zone);
        Assert.Equal(TargetRef.Of(walker), game.Log.OfType<EnteredAttacking>().Single(x => x.Object == ninja).Target);
        // The ninja's 2 went to the planeswalker, not the player.
        Assert.Equal(3, game.State.Object(walker).CountersOf("loyalty"));
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void NinjutsusCreatureAttacksThePlayerTheReturnedCreatureWasAttacking()
    {
        var us = new Script();
        var game = Started(us, new Script());
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        var ninja = Put(game, Cards.Named("Ninja of the Deep Hours"), 0, Zone.Hand);
        us.AttackAt = [(bear, TargetRef.Of(P1))];
        us.Activate = ninja;
        us.When = state => state.Step == Step.DeclareBlockers;
        us.Picks = [bear];

        game.PlayTurn(P0);

        Assert.Equal(Zone.Battlefield, game.State.Object(ninja).Zone);
        Assert.Equal(5, game.State.Object(walker).CountersOf("loyalty"));
        Assert.Equal(18, game.P1().Life);
    }

    // --- The bot -------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheBotDefeatsItsOwnSiegeWhenTheAttackIsntLethal()
    {
        var game = Started(new HeuristicAgent(3), new Script());
        var siege = Put(game, Dominaria(), 0);
        Settle(game);
        var big = Put(game, Bear("Big", 6, 6), 0);

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(siege), Declared(game)[big]);
        Assert.Equal("Serra Faithkeeper", game.State.Object(siege).Card.Name);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void TheBotAttacksThePlayerWhenTheAttackIsLethal()
    {
        var game = Started(new HeuristicAgent(3), new Script());
        var siege = Put(game, Dominaria(), 0);
        Settle(game);
        var big = Put(game, Bear("Big", 6, 6), 0);
        game.Emit(new LifeChanged(P1, -15, "test"));

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(P1), Declared(game)[big]);
        Assert.Equal(5, Defense(game, siege));
    }
}
