using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-three: override batch 168 — attacking planeswalkers and battles (506.1, 508.1b,
/// 510.1c, 310.8, 306.8): what each attacker attacks is part of the declaration, in the decision and the bot; damage to a
/// planeswalker or battle removes loyalty or defense counters; trample over a planeswalker, with and without "trample over
/// planeswalkers"; the triggers for attacking a planeswalker or a battle; a planeswalker removed mid-combat (506.4c);
/// "attacks {this} if able" and "attacks Gideon during its controller's next turn if able". Found on the way: "the player
/// or planeswalker it's attacking" was the defending player, "until your next turn, creatures your opponents control attack
/// each combat if able" lasted the rest of the game, and Maximum Carnage's "attacks a player other than you" kept creatures
/// from attacking at all.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Plays one side: activates <see cref="Activate"/> once, at the first chance where <see cref="When"/> holds; targets
    /// <see cref="Picks"/> (else the fewest it must); declares <see cref="Attack"/> at the defending player and
    /// <see cref="AttackAt"/> at what each names; blocks with <see cref="Blocks"/>. Records the attack decisions it was given.
    /// </summary>
    sealed class Script : IDecisionMaker
    {
        bool _done;

        public ObjectId? Activate { get; set; }
        public Func<GameState, bool> When { get; set; } = _ => true;
        public ObjectId[] Attack { get; set; } = [];
        public (ObjectId Attacker, TargetRef At)[] AttackAt { get; set; } = [];
        public (ObjectId Blocker, ObjectId Attacker)[] Blocks { get; set; } = [];
        public ObjectId[] Picks { get; set; } = [];
        public Action<GameState, Decision> Hook { get; set; }
        public List<ChooseAttackers> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Hook?.Invoke(state, decision);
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
                    return new DecisionResponse(Objects: attackers.Candidates.Where(Attack.Contains).ToImmutableList(), Attacks: [.. AttackAt]);
                case ChooseBlockers blockers:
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

    /// <summary>A Siege the attacking player controls, protected by the other (310.8), with its defense counters.</summary>
    static ObjectId Siege(Game game, int controller, int defense)
    {
        var battle = Put(game, new CardDefinition("Test Siege", ManaCost.Parse("{2}{R}"), [], ["Battle"], ["Siege"], null, null, null, [], [], []), controller);
        game.Emit(new ChoiceRecorded(battle, Game.Protector, (1 - controller).ToString()));
        game.Emit(new CountersChanged(battle, "defense", defense));
        return battle;
    }

    static ImmutableDictionary<ObjectId, TargetRef> Declared(Game game) =>
        game.State.ThisTurnEventList.OfType<AttackersDeclared>().SelectMany(x => x.Targets ?? ImmutableDictionary<ObjectId, TargetRef>.Empty).ToImmutableDictionary();

    static int Loyalty(Game game, ObjectId id) => game.State.Object(id).CountersOf("loyalty");

    static bool UpkeepOf(GameState state, PlayerId player) => state.ActivePlayer == player && state.Step == Step.Upkeep;

    // --- Declaring attacks ---------------------------------------------------------------------------------------------

    [Fact]
    public void AnAttackAtAPlaneswalkerIsDeclaredAndItsDamageRemovesLoyalty()
    {
        var us = new Script();
        var game = Started(us, new Script());
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        us.AttackAt = [(bear, TargetRef.Of(walker))];

        game.PlayTurn(P0);

        var asked = Assert.Single(us.Asked);
        Assert.Equal([TargetRef.Of(P1), TargetRef.Of(walker)], asked.Defenders);
        Assert.Contains((bear, TargetRef.Of(walker)), asked.LegalAttacks);
        Assert.Equal(TargetRef.Of(walker), Declared(game)[bear]);
        Assert.Equal(3, Loyalty(game, walker));
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void AnAttackAtABattleRemovesDefenseCounters()
    {
        var us = new Script();
        var game = Started(us, new Script());
        var bear = Put(game, Bear(), 0);
        var battle = Siege(game, 0, 5);
        us.AttackAt = [(bear, TargetRef.Of(battle))];

        game.PlayTurn(P0);

        Assert.Contains(TargetRef.Of(battle), us.Asked[0].Defenders);
        Assert.Equal(TargetRef.Of(battle), Declared(game)[bear]);
        Assert.Equal(3, game.State.Object(battle).CountersOf("defense"));
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void IllegalAttackTargetsAreRefused()
    {
        // One's own planeswalker, and a battle one protects, aren't attackable (506.1, 310.8): the creature stays home.
        var us = new Script();
        var game = Started(us, new Script());
        var bear = Put(game, Bear(), 0);
        var other = Put(game, Bear("Other"), 0);
        var mine = Put(game, Walker(4, "Mine"), 0);
        var protectedByMe = Siege(game, 1, 4);
        us.AttackAt = [(bear, TargetRef.Of(mine)), (other, TargetRef.Of(protectedByMe))];

        game.PlayTurn(P0);

        var asked = Assert.Single(us.Asked);
        Assert.Equal([TargetRef.Of(P1)], asked.Defenders);
        Assert.DoesNotContain(asked.LegalAttacks, x => x.Defender.IsObject);
        Assert.Empty(Declared(game));
        Assert.Equal(4, Loyalty(game, mine));
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void AnAttackerNamedWithoutATargetAttacksTheDefendingPlayer()
    {
        var us = new Script();
        var game = Started(us, new Script());
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        us.Attack = [bear];

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(P1), Declared(game)[bear]);
        Assert.Equal(5, Loyalty(game, walker));
        Assert.Equal(18, game.P1().Life);
    }

    // --- Trample -------------------------------------------------------------------------------------------------------

    [Fact]
    public void TrampleOverAPlaneswalkerKeepsTheExcessOnThePlaneswalker()
    {
        // 702.19c: excess damage to the planeswalker it attacks, not to its controller.
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var trampler = Put(game, Bear("Trampler", 6, 6) with { Keywords = ["Trample"] }, 0);
        var blocker = Put(game, Bear(), 1);
        var walker = Put(game, Walker(3), 1);
        us.AttackAt = [(trampler, TargetRef.Of(walker))];
        them.Blocks = [(blocker, trampler)];

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(walker).Zone);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void TrampleOverPlaneswalkersCarriesTheExcessToItsController()
    {
        // 702.19e: beyond lethal damage to the planeswalker (its loyalty), the rest to its controller.
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var trampler = Put(game, Bear("Trampler", 6, 6) with { Keywords = [Game.TrampleOverPlaneswalkers] }, 0);
        var blocker = Put(game, Bear(), 1);
        var walker = Put(game, Walker(3), 1);
        us.AttackAt = [(trampler, TargetRef.Of(walker))];
        them.Blocks = [(blocker, trampler)];

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(walker).Zone);
        Assert.Equal(19, game.P1().Life);
    }

    // --- Removed from combat -------------------------------------------------------------------------------------------

    [Fact]
    public void APlaneswalkerRemovedMidCombatLeavesItsAttackersAttackingNothing()
    {
        // 506.4c: they go on attacking, but attack nothing and deal no combat damage.
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        us.AttackAt = [(bear, TargetRef.Of(walker))];
        var still = false;
        them.Hook = (state, decision) =>
        {
            if (state.Step != Step.DeclareAttackers || state.Object(walker).Zone != Zone.Battlefield)
                return;
            game.MoveToZone(walker, Zone.Graveyard, P1);
            still = game.State.Object(bear).Attacking && Game.AttackTargetOf(game.State, game.State.Object(bear)) is null;
        };

        game.PlayTurn(P0);

        Assert.True(still);
        Assert.Equal(20, game.P1().Life);
        Assert.DoesNotContain(game.State.ThisTurnEventList.OfType<DamageDealt>(), x => x.Source == bear);
    }

    // --- The defending player and what it attacks ----------------------------------------------------------------------

    [Fact]
    public void HellriderDealsDamageToThePlaneswalkerItsCreatureAttacks()
    {
        // "Whenever a creature you control attacks, this creature deals 1 damage to the player or planeswalker it's attacking."
        var us = new Script();
        var game = Started(us, new Script());
        var hellrider = Put(game, Cards.Named("Hellrider"), 0);
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        us.Attack = [hellrider];
        us.AttackAt = [(bear, TargetRef.Of(walker))];

        game.PlayTurn(P0);

        // One damage to the planeswalker (from the bear's attack), two in combat; one to the player (Hellrider's own), three in combat.
        Assert.Equal(2, Loyalty(game, walker));
        Assert.Equal(16, game.P1().Life);
    }

    [Fact]
    public void TheDefendingPlayerIsThePlaneswalkersController()
    {
        // Goblin Guide: "whenever this creature attacks, defending player reveals the top card of their library. If it's a land
        // card, that player puts it into their hand." Attacking a planeswalker, its controller is the defending player.
        var us = new Script();
        var game = Started(us, new Script());
        var guide = Put(game, Cards.Named("Goblin Guide"), 0);
        var walker = Put(game, Walker(5), 1);
        us.AttackAt = [(guide, TargetRef.Of(walker))];
        var hand = game.P1().Hand.Count;

        game.PlayTurn(P0);

        Assert.Equal(hand + 1, game.P1().Hand.Count);
        Assert.Equal(3, Loyalty(game, walker));
    }

    // --- Triggers ------------------------------------------------------------------------------------------------------

    [Fact]
    public void OathOfKayaTriggersOnAnAttackAtAPlaneswalkerOnly()
    {
        // "Whenever an opponent attacks a planeswalker you control with one or more creatures, Oath of Kaya deals 2 damage to
        // that player and you gain 2 life."
        var us = new Script();
        var game = Started(us, new Script());
        Put(game, Cards.Named("Oath of Kaya"), 1);
        Settle(game);
        var life = (game.P0().Life, game.P1().Life);
        var bear = Put(game, Bear(), 0);
        var other = Put(game, Bear("Other"), 0);
        var walker = Put(game, Walker(5), 1);
        us.Attack = [other];
        us.AttackAt = [(bear, TargetRef.Of(walker))];

        game.PlayTurn(P0);

        Assert.Equal(life.Item1 - 2, game.P0().Life);
        Assert.Equal(life.Item2 + 2 - 2, game.P1().Life);
    }

    [Fact]
    public void OathOfKayaDoesntTriggerOnAnAttackAtThePlayer()
    {
        var us = new Script();
        var game = Started(us, new Script());
        Put(game, Cards.Named("Oath of Kaya"), 1);
        Settle(game);
        var life = (game.P0().Life, game.P1().Life);
        var bear = Put(game, Bear(), 0);
        Put(game, Walker(5), 1);
        us.Attack = [bear];

        game.PlayTurn(P0);

        Assert.Equal(life.Item1, game.P0().Life);
        Assert.Equal(life.Item2 - 2, game.P1().Life);
    }

    [Fact]
    public void WarTrainedSlasherDoublesItsPowerAttackingABattle()
    {
        // "Whenever this creature attacks a battle, double its power until end of turn." War Historian: "this creature has
        // indestructible as long as it attacked a battle this turn."
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var slasher = Put(game, Cards.Named("War-Trained Slasher"), 0);
        var historian = Put(game, Cards.Named("War Historian"), 0);
        var battle = Siege(game, 0, 20);
        us.AttackAt = [(slasher, TargetRef.Of(battle)), (historian, TargetRef.Of(battle))];
        var power = Characteristics.Of(game.State, game.State.Object(slasher)).Power;
        var historianPower = Characteristics.Of(game.State, game.State.Object(historian)).Power;
        Assert.False(Characteristics.Of(game.State, game.State.Object(historian)).HasKeyword("Indestructible"));
        var indestructible = false;
        them.Hook = (state, decision) =>
        {
            if (state.Step == Step.DeclareAttackers)
                indestructible = Characteristics.Of(state, state.Object(historian)).HasKeyword("Indestructible");
        };

        game.PlayTurn(P0);

        Assert.Equal(20 - 2 * power - historianPower, game.State.Object(battle).CountersOf("defense"));
        Assert.True(indestructible);
    }

    [Fact]
    public void AttackingThePlayerDoesntCountAsAttackingABattle()
    {
        var us = new Script();
        var game = Started(us, new Script());
        var slasher = Put(game, Cards.Named("War-Trained Slasher"), 0);
        Siege(game, 0, 20);
        us.Attack = [slasher];
        var power = Characteristics.Of(game.State, game.State.Object(slasher)).Power;

        game.PlayTurn(P0);

        Assert.Equal(20 - power, game.P1().Life);
    }

    // --- Requirements --------------------------------------------------------------------------------------------------

    [Fact]
    public void GideonJuraMakesTheOpponentsCreaturesAttackHimDuringTheirNextTurn()
    {
        // "[+2]: During target opponent's next turn, creatures that player controls attack Gideon Jura if able."
        var us = new Script { When = state => state.ActivePlayer == P0 && state.Step == Step.Main1 };
        var them = new Script();
        var game = Started(us, them);
        var gideon = Put(game, Cards.Named("Gideon Jura"), 0);
        us.Activate = gideon;
        var bear = Put(game, Bear(), 1);
        var other = Put(game, Bear("Other"), 1);
        // They'd rather attack the player.
        them.Attack = [other];

        game.PlayTurn(P0);
        Assert.Equal(8, Loyalty(game, gideon));
        game.PlayTurn(P1);

        Assert.Equal(TargetRef.Of(gideon), Declared(game)[bear]);
        Assert.Equal(TargetRef.Of(gideon), Declared(game)[other]);
        // (Round 962: the player isn't offered as what they attack, only to be overruled.)
        Assert.All(them.Asked.SelectMany(x => x.LegalAttacks), x => Assert.Equal(TargetRef.Of(gideon), x.Defender));
        Assert.Equal(4, Loyalty(game, gideon));
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void GideonJurasRequirementEndsWithThatTurn()
    {
        var us = new Script { When = state => state.ActivePlayer == P0 && state.Step == Step.Main1 };
        var them = new Script();
        var game = Started(us, them);
        var gideon = Put(game, Cards.Named("Gideon Jura"), 0);
        us.Activate = gideon;
        Put(game, Bear(), 1);

        game.PlayTurn(P0);
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        game.PlayTurn(P1);

        Assert.Empty(Declared(game));
    }

    [Fact]
    public void GideonBattleForgedMakesTheTargetAttackHimDuringItsControllersNextTurn()
    {
        // "[+2]: Up to one target creature an opponent controls attacks Gideon, Battle-Forged during its controller's next turn if able."
        var us = new Script { When = state => state.ActivePlayer == P0 && state.Step == Step.Main1 };
        var them = new Script();
        var game = Started(us, them);
        var gideon = Put(game, Cards.Named("Kytheon, Hero of Akros // Gideon, Battle-Forged").Back, 0);
        us.Activate = gideon;
        var bear = Put(game, Bear(), 1);
        var other = Put(game, Bear("Other"), 1);
        us.Picks = [bear];
        var loyalty = Loyalty(game, gideon);

        game.PlayTurn(P0);
        game.PlayTurn(P1);

        Assert.Equal([bear], Declared(game).Keys);
        Assert.Equal(TargetRef.Of(gideon), Declared(game)[bear]);
        Assert.Equal(loyalty + 2 - 2, Loyalty(game, gideon));
        Assert.False(game.State.Object(other).Tapped);
    }

    [Fact]
    public void DulcetSirensRequiresTheTargetedPlayerInsteadOfTheirPlaneswalker()
    {
        var us = new Script { When = state => UpkeepOf(state, P0) };
        var game = Started(us, new Script());
        Put(game, Cards.Basic("Island"), 0);
        us.Activate = Put(game, Cards.Named("Dulcet Sirens"), 0);
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        us.Picks = [bear];
        us.AttackAt = [(bear, TargetRef.Of(walker))];

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(P1), Declared(game)[bear]);
        Assert.Equal(5, Loyalty(game, walker));
    }

    [Fact]
    public void RuhanAttacksThatPlayerAndNotTheirPlaneswalker()
    {
        // "Choose an opponent at random. {this} attacks that player this combat if able."
        var us = new Script();
        var game = Started(us, new Script());
        var ruhan = Put(game, Cards.Named("Ruhan of the Fomori"), 0);
        var walker = Put(game, Walker(5), 1);
        us.AttackAt = [(ruhan, TargetRef.Of(walker))];

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(P1), Declared(game)[ruhan]);
        Assert.Equal(5, Loyalty(game, walker));
    }

    [Fact]
    public void DulcetSirensNeedsALegalOpponentAsWellAsACreature()
    {
        var game = Started(new Script(), new Script());
        Put(game, Cards.Basic("Island"), 0);
        var sirens = Put(game, Cards.Named("Dulcet Sirens"), 0);
        Put(game, Bear(), 0);
        Assert.Contains(game.LegalActions(P0), a => a is ActivateAbility ability && ability.Source == sirens);
        Put(game, Cards.Named("Leyline of Sanctity"), 1);
        Assert.DoesNotContain(game.LegalActions(P0), a => a is ActivateAbility ability && ability.Source == sirens);
    }

    [Fact]
    public void DulcetSirensDoesNotForceACreatureToAttackItsOwnController()
    {
        var them = new Script { When = state => UpkeepOf(state, P0) };
        var game = Started(new Script(), them);
        Put(game, Cards.Basic("Island"), 1);
        them.Activate = Put(game, Cards.Named("Dulcet Sirens"), 1);
        var bear = Put(game, Bear(), 0);
        them.Picks = [bear];

        game.PlayTurn(P0);

        Assert.True(game.State.Object(them.Activate.Value).Tapped);
        Assert.DoesNotContain(bear, Declared(game).Keys);
    }

    [Fact]
    public void AlluringSirensTargetAttacksItsControllerNotTheirPlaneswalker()
    {
        // "{t}: Target creature an opponent controls attacks you this turn if able."
        var us = new Script();
        var them = new Script { When = state => UpkeepOf(state, P0) };
        var game = Started(us, them);
        them.Activate = Put(game, Cards.Named("Alluring Siren"), 1);
        var bear = Put(game, Bear(), 0);
        var walker = Put(game, Walker(5), 1);
        us.AttackAt = [(bear, TargetRef.Of(walker))];
        them.Picks = [bear];

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(P1), Declared(game)[bear]);
        Assert.Equal(5, Loyalty(game, walker));
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void KardursRequirementEndsAtItsControllersNextTurn()
    {
        // "When Kardur enters, until your next turn, creatures your opponents control attack each combat if able …"
        var game = Started(new Script(), new Script());
        Put(game, Cards.Named("Kardur, Doomscourge"), 0);
        Settle(game);
        var bear = Put(game, Bear(), 1);

        game.PlayTurn(P1);
        Assert.Contains(bear, Declared(game).Keys);
        game.PlayTurn(P0);
        game.PlayTurn(P1);

        Assert.Empty(Declared(game));
    }

    [Fact]
    public void MaximumCarnageMakesEachCreatureAttack()
    {
        // "I — Until your next turn, each creature attacks each combat if able and attacks a player other than you if able."
        var game = Started(new Script(), new Script());
        Put(game, Cards.Named("Maximum Carnage"), 0);
        Settle(game);
        var bear = Put(game, Bear(), 1);

        game.PlayTurn(P1);

        Assert.Equal(TargetRef.Of(P0), Declared(game)[bear]);
    }

    // --- Banding ------------------------------------------------------------------------------------------------------

    /// <summary>Attacks with everything, and names a player for the band member a blocker's damage goes to.</summary>
    sealed class NamesAPlayerForTheBand : IDecisionMaker
    {
        readonly GreedyAgent _attacks = new(attacks: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets { Prompt: var prompt } && prompt.StartsWith("Banding")
                ? DecisionResponse.Of([TargetRef.Of(P1)])
                : _attacks.Decide(state, decision);
    }

    [Fact]
    public void ABandMemberNotOfferedForABlockersDamageFallsBackToTheFirst()
    {
        // An answer naming something not offered takes the first band member, rather than an empty target.
        var game = Started(new NamesAPlayerForTheBand(), new GreedyAgent(blocks: true));
        var hero = Put(game, Cards.Named("Benalish Hero"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 5, 5), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        var dealt = Assert.Single(game.Log.OfType<DamageDealt>(), x => x.Source == ogre && x.Combat);
        Assert.True(dealt.Target == TargetRef.Of(hero) || dealt.Target == TargetRef.Of(giant));
    }

    // --- The bot -------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheBotAttacksAPlaneswalkerItCanFinish()
    {
        var game = Started(new HeuristicAgent(3), new Script());
        var bear = Put(game, Bear("Big", 3, 3), 0);
        var walker = Put(game, Walker(2), 1);

        game.PlayTurn(P0);

        Assert.Equal(TargetRef.Of(walker), Declared(game)[bear]);
        Assert.Equal(Zone.Graveyard, game.State.Object(walker).Zone);
    }
}
