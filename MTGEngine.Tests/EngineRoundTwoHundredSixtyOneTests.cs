using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-one: override batch 156 — gaining and exchanging control. An exchange happens whole
/// or not at all (701.12a, b); each player's own pick among tied permanents; "each player gains control of what they
/// own"; control for the turn ending in the cleanup step, still this turn; a cumulative upkeep of taking lands; and
/// what stays attached, and what is summoning sick, as control changes.
/// </summary>
public sealed class EngineRoundTwoHundredSixtyOneTests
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

    /// <summary>As <see cref="EagerAgent"/>, but picks what <paramref name="pick"/> prefers among the candidates, and remembers each choice it was offered.</summary>
    sealed class PickingAgent(Func<ChooseTargets, IEnumerable<TargetRef>> pick, bool yes = true) : IDecisionMaker
    {
        readonly EagerAgent _eager = new(yes);
        public List<ChooseTargets> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets)
                return _eager.Decide(state, decision);
            Offered.Add(targets);
            var preferred = pick(targets).Where(targets.Candidates.Contains).Take(targets.Max).ToList();
            return preferred.Count > 0 ? DecisionResponse.Of(preferred) : _eager.Decide(state, decision);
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

    /// <summary>A permanent <paramref name="owner"/> owns, put onto the battlefield under <paramref name="controller"/>'s control.</summary>
    static ObjectId PutUnder(Game game, CardDefinition card, int owner, int controller)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new PlayerId(owner), new PlayerId(owner), Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, new PlayerId(controller));
        game.Emit(new SummoningSicknessCleared(new PlayerId(controller)));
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

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static ObjectId Cast(Game game, string name)
    {
        Flush(game);
        var spell = CastOnly(game, Cards.Named(name));
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    /// <summary>The cleanup step's ending of "until end of turn" (514.2), and what that sets off.</summary>
    static void Cleanup(Game game)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
    }

    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static CardDefinition Creature(string name, string cost) => Cards.Vanilla(name, cost, 2, 2);

    static CardDefinition Artifact(string name, string cost, params string[] moreTypes) =>
        Cards.Vanilla(name, cost, 0, 0) with { Types = ["Artifact", .. moreTypes], Power = null, Toughness = null };

    static CardDefinition Enchantment(string name) => Cards.Vanilla(name, "{1}{W}", 0, 0) with { Types = ["Enchantment"], Power = null, Toughness = null };

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static IEnumerable<TargetRef> Only(params ObjectId[] ids) => ids.Select(TargetRef.Of);

    // --- Exchanges: Switcheroo, Shifting Loyalties, The Trickster-God's Heist -----------------------------------------

    [Fact]
    public void SwitcherooTradesBothWaysAndWhatComesOverIsSummoningSick()
    {
        // "Exchange control of two target creatures." Each player gains the other's at once (701.12b); neither has been
        // under its new controller since the turn began, so neither can attack (302.6).
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);

        Cast(game, "Switcheroo");

        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(P0, Controller(game, ox));
        Assert.True(game.State.Object(ox).EnteredThisTurn);
        Assert.True(game.State.Object(bear).EnteredThisTurn);
        // Next turn of the new controller: it may attack.
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.False(game.State.Object(ox).EnteredThisTurn);
    }

    [Fact]
    public void AnExchangeWithOneHalfGoneDoesNothing()
    {
        // 701.12a: if the entire exchange can't be completed, no part of it occurs.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        Flush(game);
        CastOnly(game, Cards.Named("Switcheroo"));
        game.Destroy(ox);
        Settle(game);

        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, ox));
    }

    [Fact]
    public void AnExchangeBetweenOnePlayersPermanentsDoesNothing()
    {
        // 701.12b: two permanents of the same controller: the exchange does nothing (no control effect, no change).
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var other = Put(game, Bear("Other"), 0);

        Cast(game, "Switcheroo");

        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P0, Controller(game, other));
        Assert.Empty(game.State.ControlEffectList);
        Assert.DoesNotContain(game.Log, x => x is ControlChanged);
    }

    [Fact]
    public void AurasAndEquipmentStayOnTheCreatureAndWithTheirControllers()
    {
        // An aura or equipment on an exchanged creature stays attached, and stays its own controller's.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var sword = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new Attached(sword, bear));
        var strength = Put(game, Cards.Named("Holy Strength"), 1);
        game.Emit(new Attached(strength, ox));

        Cast(game, "Switcheroo");

        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);
        Assert.Equal(P0, Controller(game, sword));
        Assert.Equal(4, Traits(game, bear).Power);
        Assert.Equal(ox, game.State.Object(strength).AttachedTo);
        Assert.Equal(P1, Controller(game, strength));
    }

    [Fact]
    public void ShiftingLoyaltiesExchangeLastsAndALaterEffectForTheTurnIsUndoneToIt()
    {
        // Exchanged indefinitely; an "until end of turn" control effect after it wins until it ends, then the exchange's
        // controller is back (613.7: the latest effect applies last).
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        Cast(game, "Shifting Loyalties");
        Assert.Equal(P0, Controller(game, ox));

        // P1 takes it back for the turn.
        game.GainControl([ox], P1, new UntilPhase(new PhaseRef("EndOfTurn")), new EffectContext(game, P1, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(P1, Controller(game, ox));
        Cleanup(game);

        Assert.Equal(P0, Controller(game, ox));
        Assert.Equal(P1, Controller(game, bear));
    }

    [Fact]
    public void TheTricksterGodsHeistSecondChapterTradesNonbasicNoncreaturePermanentsSharingAType()
    {
        // "II — You may exchange control of two target nonbasic, noncreature permanents that share a card type."
        ObjectId mine = default, theirs = default;
        var you = new PickingAgent(t => Only(mine, theirs));
        var game = Started(you);
        mine = Put(game, Artifact("Mine", "{2}"), 0);
        theirs = Put(game, Artifact("Theirs", "{3}"), 1);
        var creature = Put(game, Artifact("Golem", "{3}", "Creature") with { Power = 3, Toughness = 3 }, 1);
        Put(game, Cards.Basic("Plains"), 1);
        var heist = Put(game, Cards.Named("The Trickster-God's Heist"), 0);
        Settle(game);

        game.Emit(new CountersChanged(heist, "lore", 1));
        Settle(game);

        Assert.Equal(P1, Controller(game, mine));
        Assert.Equal(P0, Controller(game, theirs));
        var offered = you.Offered.Last(x => x.Candidates.Contains(TargetRef.Of(mine)));
        Assert.DoesNotContain(TargetRef.Of(creature), offered.Candidates);
    }

    [Fact]
    public void TheTricksterGodsHeistSecondChapterIsOptional()
    {
        ObjectId mine = default, theirs = default;
        var game = Started(new PickingAgent(t => Only(mine, theirs), yes: false));
        mine = Put(game, Enchantment("Mine"), 0);
        theirs = Put(game, Enchantment("Theirs"), 1);
        var heist = Put(game, Cards.Named("The Trickster-God's Heist"), 0);
        Settle(game);

        game.Emit(new CountersChanged(heist, "lore", 1));
        Settle(game);

        Assert.Equal(P0, Controller(game, mine));
        Assert.Equal(P1, Controller(game, theirs));
    }

    // --- Juxtapose ------------------------------------------------------------------------------------------------------

    [Fact]
    public void JuxtaposeTradesTheGreatestCreaturesThenTheGreatestArtifacts()
    {
        // "You and target player exchange control of the creature you each control with the greatest mana value. Then
        // exchange control of artifacts the same way."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var giant = Put(game, Creature("Giant", "{4}{G}"), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var dragon = Put(game, Creature("Dragon", "{5}{R}"), 1);
        var trinket = Put(game, Artifact("Trinket", "{1}"), 0);
        var relic = Put(game, Artifact("Relic", "{3}"), 0);
        var idol = Put(game, Artifact("Idol", "{4}"), 1);

        Cast(game, "Juxtapose");

        Assert.Equal(P0, Controller(game, dragon));
        Assert.Equal(P1, Controller(game, giant));
        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P1, Controller(game, ox));
        Assert.Equal(P1, Controller(game, relic));
        Assert.Equal(P0, Controller(game, idol));
        Assert.Equal(P0, Controller(game, trinket));
    }

    [Fact]
    public void JuxtaposeTieIsBrokenByThatPermanentsController()
    {
        // "If two or more permanents a player controls are tied for greatest, their controller chooses one of them."
        ObjectId second = default;
        var them = new PickingAgent(t => Only(second));
        var game = Started(null, them);
        Put(game, Bear(), 0);
        var first = Put(game, Creature("First", "{5}{R}"), 1);
        second = Put(game, Creature("Second", "{4}{U}{U}"), 1);
        Put(game, Bear("Small"), 1);

        Cast(game, "Juxtapose");

        Assert.Equal(P0, Controller(game, second));
        Assert.Equal(P1, Controller(game, first));
        var asked = Assert.Single(them.Offered);
        Assert.Equal(2, asked.Candidates.Count);
    }

    [Fact]
    public void JuxtaposeWithNoCreatureOnOneSideTradesOnlyTheArtifacts()
    {
        // With nothing to trade on one side the creature exchange can't be completed, so none of it happens.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var relic = Put(game, Artifact("Relic", "{3}"), 0);
        var idol = Put(game, Artifact("Idol", "{4}"), 1);

        Cast(game, "Juxtapose");

        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P1, Controller(game, relic));
        Assert.Equal(P0, Controller(game, idol));
    }

    [Fact]
    public void JuxtaposeReadsTheArtifactsAfterTheCreaturesHaveMoved()
    {
        // "Then exchange control of artifacts the same way": an artifact creature just taken is the taker's greatest
        // artifact now, so it goes back.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var golem = Put(game, Artifact("Golem", "{6}", "Creature") with { Power = 6, Toughness = 6 }, 1);
        var trinket = Put(game, Artifact("Trinket", "{1}"), 1);

        Cast(game, "Juxtapose");

        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(P1, Controller(game, golem));
        Assert.Equal(P0, Controller(game, trinket));
    }

    // --- Twist Allegiance -----------------------------------------------------------------------------------------------

    [Fact]
    public void TwistAllegianceSwapsEveryCreatureForTheTurnUntappedAndHasty()
    {
        // "You and target opponent each gain control of all creatures the other controls until end of turn. Untap those
        // creatures. Those creatures gain haste until end of turn."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var cub = Put(game, Creature("Cub", "{G}"), 1);
        game.Emit(new Tapped(bear));
        game.Emit(new Tapped(ox));

        Cast(game, "Twist Allegiance");

        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(P0, Controller(game, ox));
        Assert.Equal(P0, Controller(game, cub));
        Assert.False(game.State.Object(bear).Tapped);
        Assert.False(game.State.Object(ox).Tapped);
        Assert.True(Traits(game, ox).HasKeyword("Haste"));
        Assert.True(Traits(game, bear).HasKeyword("Haste"));

        Cleanup(game);

        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(P1, Controller(game, ox));
        Assert.Equal(P1, Controller(game, cub));
        Assert.False(Traits(game, ox).HasKeyword("Haste"));
    }

    [Fact]
    public void TwistAllegianceIsNoExchangeSoAnEmptySideStillGivesTheOther()
    {
        // Not an exchange: with the opponent controlling no creature, they still take yours.
        var game = Started();
        var bear = Put(game, Bear(), 0);

        Cast(game, "Twist Allegiance");

        Assert.Equal(P1, Controller(game, bear));
        Cleanup(game);
        Assert.Equal(P0, Controller(game, bear));
    }

    // --- Act of Treason, Threaten, Control Magic ----------------------------------------------------------------------

    [Fact]
    public void ActOfTreasonEndsAtCleanupAndTheCreatureGoesBack()
    {
        // "Gain control of target creature until end of turn. Untap that creature. It gains haste until end of turn."
        var game = Started();
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        game.Emit(new Tapped(ox));

        Cast(game, "Act of Treason");

        Assert.Equal(P0, Controller(game, ox));
        Assert.False(game.State.Object(ox).Tapped);
        Assert.True(Traits(game, ox).HasKeyword("Haste"));
        Cleanup(game);
        Assert.Equal(P1, Controller(game, ox));
        Assert.Empty(game.State.ControlEffectList);
    }

    [Fact]
    public void ThreatenOnYourOwnCreatureChangesNothing()
    {
        // "Untap target creature and gain control of it until end of turn": of your own creature, control doesn't change
        // (no new controller, so it isn't made summoning sick).
        var game = Started();
        var bear = Put(game, Bear(), 0);

        Cast(game, "Threaten");

        Assert.Equal(P0, Controller(game, bear));
        Assert.False(game.State.Object(bear).EnteredThisTurn);
        Cleanup(game);
        Assert.Equal(P0, Controller(game, bear));
    }

    [Fact]
    public void ControlMagicGivesItBackWhenTheAuraLeaves()
    {
        // "You control enchanted creature": while the aura is on it; with the aura gone, its controller is back.
        var game = Started();
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var magic = Put(game, Cards.Named("Control Magic"), 0);
        game.Emit(new Attached(magic, ox));
        Settle(game);
        Assert.Equal(P0, Controller(game, ox));

        game.Destroy(magic);
        Settle(game);

        Assert.Equal(P1, Controller(game, ox));
    }

    // --- Gauntlets of Chaos, Legerdemain ------------------------------------------------------------------------------

    [Fact]
    public void GauntletsOfChaosTradesAndDestroysTheAurasOnBoth()
    {
        // "{5}, Sacrifice this artifact: Exchange control of target artifact, creature, or land you control and target
        // permanent an opponent controls that shares one of those types with it. If those permanents are exchanged this
        // way, destroy all Auras attached to them."
        ObjectId bear = default, ox = default;
        var game = Started(new PickingAgent(t => Only(bear, ox)));
        var gauntlets = Put(game, Cards.Named("Gauntlets of Chaos"), 0);
        bear = Put(game, Bear(), 0);
        ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var strength = Put(game, Cards.Named("Holy Strength"), 1);
        game.Emit(new Attached(strength, ox));
        var mine = Put(game, Cards.Named("Holy Strength"), 0);
        game.Emit(new Attached(mine, bear));
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);

        Activate(game, gauntlets);

        Assert.Equal(Zone.Graveyard, Where(game, gauntlets));
        Assert.Equal(P1, Controller(game, bear));
        Assert.Equal(P0, Controller(game, ox));
        Assert.Equal(Zone.Graveyard, Where(game, strength));
        Assert.Equal(Zone.Graveyard, Where(game, mine));
        Assert.Equal(Zone.Battlefield, Where(game, anthem));
    }

    [Fact]
    public void GauntletsOfChaosWithItsTargetGoneTradesNothingAndDestroysNothing()
    {
        ObjectId bear = default, ox = default;
        var game = Started(new PickingAgent(t => Only(bear, ox)));
        var gauntlets = Put(game, Cards.Named("Gauntlets of Chaos"), 0);
        bear = Put(game, Bear(), 0);
        var strength = Put(game, Cards.Named("Holy Strength"), 0);
        game.Emit(new Attached(strength, bear));
        ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == gauntlets), P0);
        Assert.Single(game.State.Stack);
        game.Destroy(ox);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, gauntlets));
        Assert.Equal(P0, Controller(game, bear));
        Assert.Equal(Zone.Battlefield, Where(game, strength));
    }

    [Fact]
    public void GauntletsOfChaosSharesOnlyArtifactCreatureOrLand()
    {
        // An artifact enchantment of yours and an opponent's enchantment share a card type, but not one of "those types".
        ObjectId charm = default;
        var you = new PickingAgent(t => Only(charm));
        var game = Started(you);
        var gauntlets = Put(game, Cards.Named("Gauntlets of Chaos"), 0);
        charm = Put(game, Artifact("Charm", "{2}", "Enchantment"), 0);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        var idol = Put(game, Artifact("Idol", "{4}"), 1);

        Activate(game, gauntlets);

        var second = you.Offered.Last();
        Assert.Contains(TargetRef.Of(idol), second.Candidates);
        Assert.DoesNotContain(TargetRef.Of(anthem), second.Candidates);
        Assert.Equal(P0, Controller(game, idol));
        Assert.Equal(P1, Controller(game, charm));
    }

    [Fact]
    public void LegerdemainSharedTypeMustBeArtifactOrCreature()
    {
        // Bug fix: "another target permanent that shares one of those types with it" was any card type: an artifact
        // enchantment could be traded for an enchantment creature.
        ObjectId charm = default;
        var you = new PickingAgent(t => Only(charm));
        var game = Started(you);
        charm = Put(game, Artifact("Charm", "{2}", "Enchantment"), 0);
        var spirit = Put(game, Creature("Spirit", "{2}{W}") with { Types = ["Enchantment", "Creature"] }, 1);
        var idol = Put(game, Artifact("Idol", "{4}"), 1);

        Cast(game, "Legerdemain");

        var second = you.Offered.Last();
        Assert.DoesNotContain(TargetRef.Of(spirit), second.Candidates);
        Assert.Contains(TargetRef.Of(idol), second.Candidates);
        Assert.Equal(P0, Controller(game, idol));
    }

    // --- Stolen Uniform -------------------------------------------------------------------------------------------------

    [Fact]
    public void StolenUniformEquipmentIsUnattachedAsControlOfItEndsAtCleanup()
    {
        // "Choose target creature you control and target Equipment. Gain control of that Equipment until end of turn.
        // Attach it to the chosen creature. When you lose control of that Equipment this turn, if it's attached to a
        // creature you control, unattach it." Control for the turn ends in the cleanup step, which is still this turn.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var sword = Put(game, Cards.Named("Bonesplitter"), 1);
        game.Emit(new Attached(sword, ox));

        Cast(game, "Stolen Uniform");

        Assert.Equal(P0, Controller(game, sword));
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);
        Assert.Equal(4, Traits(game, bear).Power);

        Cleanup(game);

        Assert.Equal(P1, Controller(game, sword));
        Assert.Null(game.State.Object(sword).AttachedTo);
        Assert.Equal(2, Traits(game, bear).Power);
    }

    [Fact]
    public void StolenUniformTriggerIsOnlyForThisTurn()
    {
        // On your own equipment nothing changes control this turn; a loss of control next turn doesn't unattach it.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var sword = Put(game, Cards.Named("Bonesplitter"), 0);

        Cast(game, "Stolen Uniform");
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);
        Cleanup(game);
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);

        Upkeep(game, P1);
        Assert.Empty(game.State.DelayedTriggers);
        game.GainControl([sword], P1, null, new EffectContext(game, P1, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);

        Assert.Equal(P1, Controller(game, sword));
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);
    }

    [Fact]
    public void StolenUniformLeavesItAttachedToACreatureYouDoNotControl()
    {
        // "If it's attached to a creature you control": moved to the opponent's creature meanwhile, it stays.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        var sword = Put(game, Cards.Named("Bonesplitter"), 1);

        Cast(game, "Stolen Uniform");
        Assert.Equal(bear, game.State.Object(sword).AttachedTo);
        game.Emit(new Attached(sword, ox));

        Cleanup(game);

        Assert.Equal(P1, Controller(game, sword));
        Assert.Equal(ox, game.State.Object(sword).AttachedTo);
    }

    // --- Herald of Leshrac ----------------------------------------------------------------------------------------------

    [Fact]
    public void HeraldOfLeshracTakesALandForEachAgeCounterAndGrowsForEach()
    {
        // "Cumulative upkeep—Gain control of a land you don't control." "This creature gets +1/+1 for each land you
        // control but don't own."
        var game = Started();
        var herald = Put(game, Cards.Named("Herald of Leshrac"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        ObjectId[] theirs = [Put(game, Cards.Basic("Plains"), 1), Put(game, Cards.Basic("Island"), 1), Put(game, Cards.Basic("Swamp"), 1)];
        Assert.Equal(2, Traits(game, herald).Power);

        Upkeep(game, P0);
        Assert.Equal(Zone.Battlefield, Where(game, herald));
        Assert.Equal(2, game.BattlefieldOf(1).Count(x => x.Card.Types.Contains("Land")));
        Assert.Equal(3, Traits(game, herald).Power);
        Assert.Equal(5, Traits(game, herald).Toughness);

        // Two age counters: two more lands.
        Upkeep(game, P0);
        Assert.Equal(Zone.Battlefield, Where(game, herald));
        Assert.All(theirs, x => Assert.Equal(P0, Controller(game, x)));
        Assert.Equal(5, Traits(game, herald).Power);
    }

    [Fact]
    public void HeraldOfLeshracIsSacrificedWithTooFewLandsToTake()
    {
        // Three age counters, two lands to take: the cost can't be paid whole, so none of it is.
        var game = Started();
        var herald = Put(game, Cards.Named("Herald of Leshrac"), 0);
        game.Emit(new CountersChanged(herald, "age", 2));
        var plains = Put(game, Cards.Basic("Plains"), 1);
        var island = Put(game, Cards.Basic("Island"), 1);

        Upkeep(game, P0);

        Assert.Equal(Zone.Graveyard, Where(game, herald));
        Assert.Equal(P1, Controller(game, plains));
        Assert.Equal(P1, Controller(game, island));
    }

    [Fact]
    public void HeraldOfLeshracLeavingGivesEachLandBackToItsOwner()
    {
        // "When this creature leaves the battlefield, each player gains control of each land they own that you control."
        var game = Started();
        var herald = Put(game, Cards.Named("Herald of Leshrac"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var plains = PutUnder(game, Cards.Basic("Plains"), 1, 0);
        var island = Put(game, Cards.Basic("Island"), 1);
        Assert.Equal(3, Traits(game, herald).Power);

        game.Destroy(herald);
        Settle(game);

        Assert.Equal(P1, Controller(game, plains));
        Assert.Equal(P0, Controller(game, forest));
        Assert.Equal(P1, Controller(game, island));
    }

    // --- Each player gains control of what they own: Brooding Saurian -------------------------------------------------

    [Fact]
    public void BroodingSaurianGivesEachPlayerWhatTheyOwn()
    {
        // Bug fix: "At the beginning of each end step, each player gains control of all nontoken permanents they own."
        // Each player of their own: before, everything went to the first player, of what the active player owned.
        var game = Started();
        Put(game, Cards.Named("Brooding Saurian"), 0);
        var mine = PutUnder(game, Bear("Mine"), 0, 1);
        var theirs = PutUnder(game, Creature("Theirs", "{1}{W}"), 1, 0);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(P0, Controller(game, mine));
        Assert.Equal(P1, Controller(game, theirs));
    }

    // --- Captive Audience -----------------------------------------------------------------------------------------------

    [Fact]
    public void CaptiveAudienceEntersUnderTheOpponentsControlAndHurtsThem()
    {
        // "This enchantment enters under the control of an opponent of your choice." "At the beginning of your upkeep,
        // choose one that hasn't been chosen — • Your life total becomes 4. …": "your" is the opponent's now.
        var game = Started();
        var audience = Cast(game, "Captive Audience");

        Assert.Equal(Zone.Battlefield, Where(game, audience));
        Assert.Equal(P1, Controller(game, audience));
        Assert.Equal(P0, game.State.Object(audience).Owner);
        Assert.DoesNotContain(game.Log, x => x is ControlChanged);

        Upkeep(game, P0);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);

        Upkeep(game, P1);
        Assert.Equal(4, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    // --- Confusion in the Ranks -----------------------------------------------------------------------------------------

    [Fact]
    public void ConfusionInTheRanksTradesWhatEntersForWhatItsControllerPicks()
    {
        // "Whenever an artifact, creature, or enchantment enters, its controller chooses target permanent another player
        // controls that shares a card type with it. Exchange control of those permanents."
        var game = Started();
        Put(game, Cards.Named("Confusion in the Ranks"), 0);
        Settle(game);
        var ox = Put(game, Creature("Ox", "{1}{W}"), 1);
        Settle(game);
        Assert.Equal(P1, Controller(game, ox));

        var bear = Put(game, Bear(), 0);
        Settle(game);

        Assert.Equal(P0, Controller(game, ox));
        Assert.Equal(P1, Controller(game, bear));
    }

    [Fact]
    public void ConfusionInTheRanksTargetIsChosenByTheEnteringPermanentsController()
    {
        // The ability is Confusion's controller's, but the target is the entering permanent's controller's choice.
        ObjectId wanted = default;
        var you = new PickingAgent(t => []);
        var them = new PickingAgent(t => Only(wanted));
        var game = Started(you, them);
        Put(game, Cards.Named("Confusion in the Ranks"), 0);
        Settle(game);
        // (Entering with nothing of the other player's to target, these set off nothing.)
        var bear = Put(game, Bear(), 0);
        Settle(game);
        wanted = Put(game, Bear("Wanted"), 0);
        Settle(game);
        var cub = Put(game, Creature("Cub", "{G}"), 1);
        Settle(game);

        var asked = Assert.Single(them.Offered);
        Assert.Equal(P1, asked.Player);
        Assert.Contains(TargetRef.Of(bear), asked.Candidates);
        Assert.DoesNotContain(TargetRef.Of(cub), asked.Candidates);
        Assert.Empty(you.Offered);
        Assert.Equal(P1, Controller(game, wanted));
        Assert.Equal(P0, Controller(game, cub));
        Assert.Equal(P0, Controller(game, bear));
    }

    [Fact]
    public void ConfusionInTheRanksTradesNothingWithoutAPermanentSharingAType()
    {
        var game = Started();
        var confusion = Put(game, Cards.Named("Confusion in the Ranks"), 0);
        Settle(game);
        // The anthem shares a type with Confusion itself (P0's only enchantment), so they're traded.
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        Settle(game);
        Assert.Equal(P0, Controller(game, anthem));
        Assert.Equal(P1, Controller(game, confusion));

        // An artifact of P1's: P0 has no artifact, so there's no target and no exchange.
        var relic = Put(game, Artifact("Relic", "{3}"), 1);
        Settle(game);

        Assert.Equal(P1, Controller(game, relic));
        Assert.Equal(P0, Controller(game, anthem));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Juxtapose", "Twist Allegiance", "Gauntlets of Chaos", "Legerdemain", "Stolen Uniform", "Herald of Leshrac", "The Trickster-God's Heist", "Brooding Saurian", "Captive Audience", "Confusion in the Ranks" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
