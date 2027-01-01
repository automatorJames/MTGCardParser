using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-six: override batch 151 — auras and attaching. What an aura could enchant (303.4),
/// an aura moved or put onto the battlefield only onto that (701.3b, 303.4f), one on something it can't enchant put into
/// the graveyard (704.5m), hosts chosen without targeting, and what was attached to a creature as it died.
/// </summary>
public sealed class EngineRoundTwoHundredFiftySixTests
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
    sealed class PickingAgent(Func<ChooseTargets, IEnumerable<TargetRef>> pick) : IDecisionMaker
    {
        readonly EagerAgent _eager = new();
        public List<ChooseTargets> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets)
                return _eager.Decide(state, decision);
            Offered.Add(targets);
            var preferred = pick(targets).Where(targets.Candidates.Contains).Take(targets.Max).ToList();
            return preferred.Count > 0 ? DecisionResponse.Of(preferred) : _eager.Decide(state, decision);
        }

        public List<ChooseTargets> Hosts => Offered.Where(x => x.Prompt.StartsWith("Choose what", StringComparison.Ordinal)).ToList();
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

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    /// <summary>An aura put onto the battlefield under <paramref name="controller"/>'s control, attached to <paramref name="host"/>.</summary>
    static ObjectId Enchant(Game game, string aura, int controller, ObjectId host)
    {
        var id = Put(game, Cards.Named(aura), controller);
        game.Emit(new Attached(id, host));
        return id;
    }

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment) is { Zone: Zone.Battlefield } worn ? worn.AttachedTo : null;

    static IEnumerable<TargetRef> Only(params ObjectId[] ids) => ids.Select(TargetRef.Of);

    // --- Moving auras: Glamer Spinners, Aura Graft ---------------------------------------------------------------------

    [Fact]
    public void GlamerSpinnersMovesTheAurasToAnotherPermanentOfTheirControllerThatAllCouldEnchant()
    {
        ObjectId bear = default, third = default;
        var you = new PickingAgent(t => t.Prompt.StartsWith("Choose what", StringComparison.Ordinal) ? Only(third) : Only(bear));
        var game = Started(you);
        bear = Put(game, Bear(), 1);
        var knight = Put(game, Cards.Named("White Knight"), 1);
        var other = Put(game, Bear("Other Bear"), 1);
        third = Put(game, Bear("Third Bear"), 1);
        var mine = Put(game, Bear("My Bear"), 0);
        var pacifism = Enchant(game, "Pacifism", 0, bear);
        var unholy = Enchant(game, "Unholy Strength", 1, bear);

        var spinners = Put(game, Cards.Named("Glamer Spinners"), 0);
        Settle(game);

        // One host for all of them, chosen as it resolves: another permanent (not the bear) of the bear's controller that all of them
        // could enchant, as its ruling says: not the knight, which has protection from black.
        var hosts = Assert.Single(you.Hosts);
        Assert.DoesNotContain(TargetRef.Of(knight), hosts.Candidates);
        Assert.Contains(TargetRef.Of(other), hosts.Candidates);
        Assert.DoesNotContain(TargetRef.Of(bear), hosts.Candidates);
        Assert.DoesNotContain(TargetRef.Of(mine), hosts.Candidates);
        Assert.DoesNotContain(TargetRef.Of(spinners), hosts.Candidates);
        Assert.Equal(third, On(game, pacifism));
        Assert.Equal(third, On(game, unholy));
        Assert.Equal(Zone.Battlefield, Where(game, unholy));
    }

    [Fact]
    public void AuraGraftOffersOnlyAnotherPermanentTheAuraCouldEnchant()
    {
        ObjectId mine = default;
        var you = new PickingAgent(t => t.Prompt.StartsWith("Choose what", StringComparison.Ordinal) ? Only(mine) : []);
        var game = Started(you);
        var theirs = Put(game, Bear("Their Bear"), 1);
        var theirOther = Put(game, Bear("Their Other Bear"), 1);
        var knight = Put(game, Cards.Named("White Knight"), 0);
        mine = Put(game, Bear("My Bear"), 0);
        var unholy = Enchant(game, "Unholy Strength", 1, theirs);
        Flush(game);

        CastOnly(game, Cards.Named("Aura Graft"));
        Settle(game);

        // Not the creature it's on ("another"), nor one with protection from black.
        var hosts = Assert.Single(you.Hosts);
        Assert.Equal(new[] { TargetRef.Of(theirOther), TargetRef.Of(mine) }.ToHashSet(), hosts.Candidates.ToHashSet());
        Assert.Equal(mine, On(game, unholy));
        Assert.Equal(P0, game.State.Object(unholy).Controller);
        Assert.NotEqual(knight, On(game, unholy));
    }

    // --- That player attaches this aura to a land of their choice: Steam Vines -----------------------------------------

    [Fact]
    public void SteamVinesDestroysTheTappedLandDealsOneAndThatPlayerMovesItToALandOfTheirChoice()
    {
        ObjectId yours = default;
        var them = new PickingAgent(_ => Only(yours));
        var game = Started(second: them);
        var land = Put(game, Cards.Basic("Forest"), 1);
        var theirOther = Put(game, Cards.Basic("Plains"), 1);
        yours = Put(game, Cards.Basic("Forest"), 0);
        var vines = Enchant(game, "Steam Vines", 0, land);

        game.Emit(new Tapped(land));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, land));
        Assert.Equal(19, game.P1().Life);
        // The land's controller chose, among the lands it could enchant.
        var hosts = Assert.Single(them.Hosts);
        Assert.Equal(P1, hosts.Player);
        Assert.Contains(TargetRef.Of(theirOther), hosts.Candidates);
        Assert.Equal(yours, On(game, vines));
    }

    [Fact]
    public void SteamVinesWithNoOtherLandIsPutIntoTheGraveyard()
    {
        var game = Started();
        var land = Put(game, Cards.Basic("Forest"), 1);
        var vines = Enchant(game, "Steam Vines", 0, land);

        game.Emit(new Tapped(land));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, land));
        Assert.Equal(Zone.Graveyard, Where(game, vines));
    }

    // --- An aura put onto the battlefield: Sovereigns of Lost Alara, Replenish -----------------------------------------

    [Fact]
    public void SovereignsFindsOnlyAnAuraThatCouldEnchantTheCreatureAttackingAlone()
    {
        var you = new PickingAgent(_ => []);
        var game = Started(you);
        Put(game, Cards.Named("Sovereigns of Lost Alara"), 0);
        var knight = Put(game, Cards.Named("White Knight"), 0);
        var unholy = Put(game, Cards.Named("Unholy Strength"), 0, Zone.Library);
        var growth = Put(game, Cards.Named("Wild Growth"), 0, Zone.Library);
        var holy = Put(game, Cards.Named("Holy Strength"), 0, Zone.Library);

        game.Emit(new AttackersDeclared(P0, [knight]));
        Settle(game);

        var search = Assert.Single(you.Offered, x => x.Prompt.StartsWith("Search", StringComparison.Ordinal));
        Assert.Equal([TargetRef.Of(holy)], search.Candidates);
        Assert.Equal(knight, On(game, holy));
        Assert.Equal(Zone.Library, Where(game, unholy));
        Assert.Equal(Zone.Library, Where(game, growth));
    }

    [Fact]
    public void ReplenishPutsEachAuraOntoSomethingItCouldEnchantAndLeavesTheRestInTheGraveyard()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("White Knight"), 0);
        var holy = Put(game, Cards.Named("Holy Strength"), 0, Zone.Graveyard);
        var unholy = Put(game, Cards.Named("Unholy Strength"), 0, Zone.Graveyard);
        var growth = Put(game, Cards.Named("Wild Growth"), 0, Zone.Graveyard);
        Flush(game);

        CastOnly(game, Cards.Named("Replenish"));
        Settle(game);

        Assert.Equal(knight, On(game, holy));
        // Nothing it could enchant: protection from black, and no land.
        Assert.Equal(Zone.Graveyard, Where(game, unholy));
        Assert.Equal(Zone.Graveyard, Where(game, growth));
    }

    // --- Enchant creature with another aura attached to it: Daybreak Coronet --------------------------------------------

    [Fact]
    public void DaybreakCoronetTargetsOnlyACreatureWithAnotherAuraAndFallsOffWhenThatAuraGoes()
    {
        var you = new PickingAgent(_ => []);
        var game = Started(you);
        var enchanted = Put(game, Bear("Enchanted Bear"), 0);
        var plain = Put(game, Bear("Plain Bear"), 0);
        var holy = Enchant(game, "Holy Strength", 0, enchanted);
        Flush(game);

        var coronet = CastOnly(game, Cards.Named("Daybreak Coronet"));
        Settle(game);

        Assert.Contains(you.Offered, x => x.Candidates.Contains(TargetRef.Of(enchanted)) && !x.Candidates.Contains(TargetRef.Of(plain)));
        Assert.Equal(enchanted, On(game, coronet));
        Assert.Equal(6, Characteristics.Of(game.State, game.State.Object(enchanted)).Power);

        // Its only other aura gone, the coronet is on a creature it couldn't enchant (704.5m).
        game.MoveToZone(holy, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, Where(game, coronet));
    }

    [Fact]
    public void DaybreakCoronetCantBeCastWithoutAnEnchantedCreature()
    {
        var game = Started();
        Put(game, Bear(), 0);
        Flush(game);
        var coronet = Put(game, Cards.Named("Daybreak Coronet"), 0, Zone.Hand);

        Assert.False(CanCast(game, coronet));
    }

    // --- Curses: Curse of Surveillance, Curse of Thirst ------------------------------------------------------------------

    [Fact]
    public void CursesCountTheCursesOnTheEnchantedPlayerAndSurveillanceTargetsOnlyOtherPlayers()
    {
        var you = new PickingAgent(_ => []);
        var game = Started(you);
        foreach (var curse in new[] { "Curse of Surveillance", "Curse of Thirst" })
        {
            var id = Put(game, Cards.Named(curse), 0, Zone.Hand);
            game.MoveToZone(id, Zone.Battlefield, P0, attachToPlayer: P1);
        }
        var (yours, theirs) = (Hand(game, P0), Hand(game, P1));

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Contains(you.Offered, x => x.Candidates.Contains(TargetRef.Of(P0)) && !x.Candidates.Contains(TargetRef.Of(P1)));
        Assert.Equal(yours + 2, Hand(game, P0));
        Assert.Equal(theirs, Hand(game, P1));
        // Curse of Thirst: as much damage as there are curses on them.
        Assert.Equal(18, game.P1().Life);
    }

    // --- What was attached as it died: Dawn Evangel, Hateful Eidolon ------------------------------------------------------

    [Fact]
    public void DawnEvangelReturnsACheapCreatureCardWhenACreatureWithYourAuraDies()
    {
        var game = Started();
        Put(game, Cards.Named("Dawn Evangel"), 0);
        var bear = Put(game, Bear(), 0);
        Enchant(game, "Holy Strength", 0, bear);
        var cheap = Put(game, Bear("Cheap Bear"), 0, Zone.Graveyard);
        var hand = Hand(game, P0);

        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);

        Assert.Equal(hand + 1, Hand(game, P0));
        Assert.True(Where(game, cheap) == Zone.Hand || Where(game, bear) == Zone.Hand);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DawnEvangelDoesNothingWithoutAnAuraYouControlledOnIt(bool theirAura)
    {
        var game = Started();
        Put(game, Cards.Named("Dawn Evangel"), 0);
        var bear = Put(game, Bear(), 0);
        if (theirAura)
            Enchant(game, "Pacifism", 1, bear);
        Put(game, Bear("Cheap Bear"), 0, Zone.Graveyard);
        var hand = Hand(game, P0);

        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);

        Assert.Equal(hand, Hand(game, P0));
    }

    [Fact]
    public void HatefulEidolonDrawsForEachAuraYouControlledThatWasOnTheCreature()
    {
        var game = Started();
        Put(game, Cards.Named("Hateful Eidolon"), 0);
        var bear = Put(game, Bear(), 1);
        Enchant(game, "Holy Strength", 0, bear);
        Enchant(game, "Unholy Strength", 0, bear);
        Enchant(game, "Pacifism", 1, bear);
        var hand = Hand(game, P0);

        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);

        Assert.Equal(hand + 2, Hand(game, P0));
    }
}
