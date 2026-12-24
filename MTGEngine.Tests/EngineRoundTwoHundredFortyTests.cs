using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty: continuous effects and costs (override batch 135) — a spell's cost changed for
/// what it targets, "as long as they all share a color", "for each point of bushido it has", the energy paid this way,
/// and a regeneration cost that grows with the counters "when it regenerates this way" adds.
/// </summary>
public sealed class EngineRoundTwoHundredFortyTests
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

    /// <summary>Targets what <paramref name="aim"/> picks out where it can (else what the eager agent would), and chooses the smallest number.</summary>
    sealed class AimingAgent(Func<GameState, TargetRef, bool> aim, bool least = false) : IDecisionMaker
    {
        readonly EagerAgent _eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when targets.Candidates.Where(x => aim(state, x)).Take(targets.Max).ToList() is { Count: > 0 } aimed => DecisionResponse.Of(aimed),
                ChooseNumber asked when least => new DecisionResponse(Number: asked.Min),
                _ => _eager.Decide(state, decision),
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static void Cast(Game game, ObjectId card) => game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    static CardDefinition Bear(string name = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, 2, 2);

    static void Lands(Game game, string name, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), player);
    }

    static int Untapped(Game game, int player = 0) => game.BattlefieldOf(player).Count(x => x.Card.Types.Contains("Land") && !x.Tapped);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void BattlefieldThaumaturgeTakesOneOffForEachCreatureTheSpellTargets()
    {
        var game = Started();
        Put(game, Cards.Named("Battlefield Thaumaturge"), 0);
        Put(game, Bear("Left Bear"), 1);
        Put(game, Bear("Right Bear"), 1);
        Lands(game, "Plains", 2);
        var onslaught = Put(game, Cards.Named("Dauntless Onslaught"), 0, Zone.Hand);
        Settle(game);
        // {2}{W} with two creatures targeted is {W}: castable with two lands, one left over.
        Assert.True(CanCast(game, onslaught));
        Cast(game, onslaught);
        Assert.Equal(Zone.Stack, game.State.Object(onslaught).Zone);
        Assert.Equal(1, Untapped(game));
    }

    [Fact]
    public void BattlefieldThaumaturgeCountsOnlyCreatureTargets()
    {
        var game = Started();
        Put(game, Cards.Named("Battlefield Thaumaturge"), 0);
        Lands(game, "Swamp", 3);
        var rot = Put(game, Cards.Named("Mind Rot"), 0, Zone.Hand);
        Settle(game);
        // Mind Rot targets a player: {2}{b}, all three lands.
        Cast(game, rot);
        Assert.Equal(Zone.Stack, game.State.Object(rot).Zone);
        Assert.Equal(0, Untapped(game));
    }

    [Fact]
    public void WithoutTheThaumaturgeTheSpellCostsItsFullPrice()
    {
        var game = Started();
        Put(game, Bear("Left Bear"), 1);
        Put(game, Bear("Right Bear"), 1);
        Lands(game, "Plains", 2);
        var onslaught = Put(game, Cards.Named("Dauntless Onslaught"), 0, Zone.Hand);
        Settle(game);
        Assert.False(CanCast(game, onslaught));
    }

    [Fact]
    public void HinataMakesYourSpellsCheaperAndAnOpponentsDearerForEachTarget()
    {
        // Found on the way: "for each target" read nothing, so Hinata changed no cost.
        var game = Started();
        Put(game, Cards.Named("Hinata, Dawn-Crowned"), 0);
        Put(game, Bear("Left Bear"), 1);
        Put(game, Bear("Right Bear"), 1);
        Lands(game, "Plains", 3);
        var onslaught = Put(game, Cards.Named("Dauntless Onslaught"), 0, Zone.Hand);
        Settle(game);
        Cast(game, onslaught);
        Assert.Equal(Zone.Stack, game.State.Object(onslaught).Zone);
        Assert.Equal(2, Untapped(game));

        var taxed = Started();
        Put(taxed, Cards.Named("Hinata, Dawn-Crowned"), 1);
        Put(taxed, Bear("Left Bear"), 1);
        Put(taxed, Bear("Right Bear"), 1);
        Lands(taxed, "Plains", 5);
        var dearer = Put(taxed, Cards.Named("Dauntless Onslaught"), 0, Zone.Hand);
        Settle(taxed);
        Cast(taxed, dearer);
        // {2}{W} and {2} more for its two targets.
        Assert.Equal(Zone.Stack, taxed.State.Object(dearer).Zone);
        Assert.Equal(0, Untapped(taxed));
    }

    [Fact]
    public void IcefallRegentTaxesASpellThatTargetsIt()
    {
        // Found on the way: "spells your opponents cast that target this creature cost {2} more" never applied, since the
        // spell being cast isn't on the stack yet for its targets to be read there.
        var game = Started();
        var regent = Put(game, Cards.Named("Icefall Regent"), 1);
        Lands(game, "Mountain", 3);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        Cast(game, shock);
        Assert.Equal(Zone.Stack, game.State.Object(shock).Zone);
        Assert.Equal(0, Untapped(game));
        Settle(game);
        Assert.Equal(2, game.State.Object(regent).Damage);
    }

    [Fact]
    public void IcefallRegentDoesNotTaxASpellAimedElsewhere()
    {
        var game = Started(new AimingAgent((_, x) => x.IsPlayer && x.Player == P1));
        Put(game, Cards.Named("Icefall Regent"), 1);
        Lands(game, "Mountain", 3);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        var life = game.State.Player(P1).Life;
        Cast(game, shock);
        Assert.Equal(2, Untapped(game));
        Settle(game);
        Assert.Equal(life - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void ASpellThatCantPayIcefallRegentsTaxIsNotCast()
    {
        var game = Started();
        var regent = Put(game, Cards.Named("Icefall Regent"), 1);
        Lands(game, "Mountain", 2);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Settle(game);
        // The Regent, {2} more to target, isn't among the targets offered with two lands; a player is, for {R}.
        Cast(game, shock);
        Assert.DoesNotContain(game.Log.OfType<SpellCast>(), x => x.Item.Targets.Contains(TargetRef.Of(regent)));
        Assert.Equal((0, 1), (game.State.Object(regent).Damage, game.Log.OfType<SpellCast>().Count()));
    }

    [Fact]
    public void CommonCausePumpsNonartifactCreaturesWhileTheyAllShareAColor()
    {
        var game = Started();
        Put(game, Cards.Named("Common Cause"), 0);
        var mine = Put(game, Bear("Green Bear"), 0);
        var theirs = Put(game, Bear("Other Green Bear"), 1);
        var thopter = Put(game, Cards.Named("Ornithopter"), 0);
        Settle(game);
        // A colorless artifact creature isn't one of them.
        Assert.Equal(4, Traits(game, mine).Power);
        Assert.Equal(4, Traits(game, theirs).Toughness);
        Assert.Equal(0, Traits(game, thopter).Power);

        var red = Put(game, Bear("Red Bear", "{1}{R}"), 1);
        Assert.Equal(2, Traits(game, mine).Power);
        Assert.Equal(2, Traits(game, red).Power);
    }

    [Fact]
    public void CommonCauseCountsAColorlessNonartifactCreatureAgainstThem()
    {
        var game = Started();
        Put(game, Cards.Named("Common Cause"), 0);
        var mine = Put(game, Bear("Green Bear"), 0);
        Put(game, Cards.Vanilla("Colorless Hulk", "{4}", 4, 4), 1);
        Settle(game);
        Assert.Equal(2, Traits(game, mine).Power);
    }

    [Fact]
    public void TakenoGivesEachOtherSamuraiOnePerPointOfBushido()
    {
        var game = Started();
        var takeno = Put(game, Cards.Named("Takeno, Samurai General"), 0);
        var blademaster = Put(game, Cards.Named("Kitsune Blademaster"), 0);
        var plain = Put(game, Cards.Vanilla("Plain Samurai", "{1}{W}", 2, 2, "Human", "Samurai"), 0);
        var theirs = Put(game, Cards.Named("Kitsune Blademaster"), 1);
        Settle(game);
        // Bushido 1: +1/+1. No bushido, nothing; Takeno isn't "other"; an opponent's samurai isn't one you control.
        Assert.Equal(3, Traits(game, blademaster).Power);
        Assert.Equal(3, Traits(game, blademaster).Toughness);
        Assert.Equal(2, Traits(game, plain).Power);
        Assert.Equal(3, Traits(game, takeno).Power);
        Assert.Equal(2, Traits(game, theirs).Power);
    }

    [Fact]
    public void DieYoungShrinksTheCreatureOnceForEachEnergyPaid()
    {
        var game = Started();
        game.Emit(new EnergyChanged(P0, 1));
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{G}", 4, 4), 1);
        Lands(game, "Swamp", 2);
        var die = Put(game, Cards.Named("Die Young"), 0, Zone.Hand);
        Settle(game);
        Cast(game, die);
        Settle(game);
        // One energy and two more: all three paid, -3/-3.
        Assert.Equal(1, Traits(game, giant).Power);
        Assert.Equal(0, game.State.Player(P0).Energy);
    }

    [Fact]
    public void DieYoungPayingNoEnergyDoesNothingToTheCreature()
    {
        var game = Started(new AimingAgent((state, x) => x.IsObject && state.Object(x.Object.Value)?.Card.Name == "Giant", least: true));
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{G}", 4, 4), 1);
        Lands(game, "Swamp", 2);
        var die = Put(game, Cards.Named("Die Young"), 0, Zone.Hand);
        Settle(game);
        Cast(game, die);
        Settle(game);
        Assert.Equal(4, Traits(game, giant).Power);
        Assert.Equal(2, game.State.Player(P0).Energy);
    }

    static Game PurgeGame(int life, out ObjectId purge, out List<ObjectId> bears)
    {
        var game = Started();
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));
        bears = [Put(game, Bear("First Bear"), 1), Put(game, Bear("Second Bear"), 1), Put(game, Bear("Third Bear"), 1)];
        Lands(game, "Swamp", 2);
        Lands(game, "Mountain", 2);
        purge = Put(game, Cards.Named("Phyrexian Purge"), 0, Zone.Hand);
        Settle(game);
        return game;
    }

    [Fact]
    public void PhyrexianPurgeCostsThreeLifeForEachTarget()
    {
        var game = PurgeGame(20, out var purge, out var bears);
        Cast(game, purge);
        Assert.Equal(11, game.State.Player(P0).Life);
        Settle(game);
        Assert.All(bears, bear => Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone));
    }

    [Fact]
    public void PhyrexianPurgeTargetsNoMoreCreaturesThanItsCasterHasLifeToPayFor()
    {
        var game = PurgeGame(7, out var purge, out var bears);
        Cast(game, purge);
        // Seven life pays for two targets.
        Assert.Equal(1, game.State.Player(P0).Life);
        Settle(game);
        Assert.Equal(2, bears.Count(bear => game.State.Object(bear).Zone == Zone.Graveyard));
    }

    [Fact]
    public void SkeletonScavengersPaysOneForEachCounterAndGrowsWhenItRegenerates()
    {
        var game = Started();
        var skeleton = Put(game, Cards.Named("Skeleton Scavengers"), 0);
        Lands(game, "Swamp", 3);
        Settle(game);
        Assert.Equal(1, game.State.Object(skeleton).CountersOf("+1/+1"));

        // One counter: {1}.
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == skeleton), P0);
        Settle(game);
        Assert.Equal(2, Untapped(game));
        Assert.True(game.Destroy(skeleton));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(skeleton).Zone);
        Assert.Equal(2, game.State.Object(skeleton).CountersOf("+1/+1"));

        // Two counters: {2}, the two lands left.
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == skeleton), P0);
        Settle(game);
        Assert.Equal(0, Untapped(game));
    }

    [Fact]
    public void ARegenerationShieldNotUsedAddsNoCounterAndEndsWithTheTurn()
    {
        var game = Started();
        var skeleton = Put(game, Cards.Named("Skeleton Scavengers"), 0);
        Lands(game, "Swamp", 1);
        Settle(game);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == skeleton), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(skeleton).CountersOf("+1/+1"));

        // Found on the way: a regeneration shield lasted past the turn it was made in.
        game.Emit(new DamageRemoved());
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.True(game.Destroy(skeleton));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(skeleton).Zone);
    }

    [Fact]
    public void MatopiGolemGetsAMinusCounterWhenItRegeneratesThisWay()
    {
        // Found on the way: "when it regenerates this way" was asked as the ability resolved, before any regenerating.
        var game = Started();
        var golem = Put(game, Cards.Named("Matopi Golem"), 0);
        Lands(game, "Forest", 1);
        Settle(game);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == golem), P0);
        Settle(game);
        Assert.Equal(0, game.State.Object(golem).CountersOf("-1/-1"));
        Assert.True(game.Destroy(golem));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(golem).Zone);
        Assert.Equal(1, game.State.Object(golem).CountersOf("-1/-1"));
    }
}
