using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-six (override batch 185):
/// Sanctum of All; Cloud, Midgar Mercenary; Suspend Aggression;
/// Karn, the Great Creator; Tinybones, Bauble Burglar; and Garruk, Curse Breaker.
/// </summary>
public sealed class EngineRoundTwoHundredNinetySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(pick is not null ? pick(one) : 0),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Sanctum of All ----

    [Fact]
    public void SanctumOfAllDoublesOtherShrineTriggersAtSixShrines()
    {
        var game = Started(new EagerAgent(yes: false));
        Put(game, Cards.Named("Sanctum of All"), 0);
        var shrineWithTrigger = new CardDefinition(
            "Test Shrine", ManaCost.Parse("{1}"), [], ["Enchantment"], ["Shrine"], null, null, null,
            [new TriggeredAbility(
                new PhaseEvent(new PhaseRef("Upkeep", "Beginning", new PlayerSelector(PlayerKind.You))),
                new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(2)))],
            [], []);
        Put(game, shrineWithTrigger, 0);
        for (var i = 0; i < 4; i++)
            Put(game, new CardDefinition($"Shrine {i}", ManaCost.Parse("{1}"), [], ["Enchantment"], ["Shrine"], null, null, null, [], [], []), 0);

        var lifeBefore = game.State.Player(P0).Life;
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        // 6 Shrines total => Test Shrine's upkeep trigger fires twice (+4 life).
        Assert.Equal(lifeBefore + 4, game.State.Player(P0).Life);
    }

    // ---- 2. Cloud, Midgar Mercenary ----

    [Fact]
    public void CloudMidgarMercenaryDoublesAttachedEquipmentTriggersWhenEquipped()
    {
        var game = Started();
        var cloud = Put(game, Cards.Named("Cloud, Midgar Mercenary"), 0);
        var equip = Put(game, new CardDefinition(
            "Healing Blade", ManaCost.Parse("{1}"), [], ["Artifact"], ["Equipment"], null, null, null,
            [new TriggeredAbility(
                new ObjectEvent(new ObjectSelector(Quantifier.Attached, new ObjectFilter()), ["Attacks"]),
                new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(2)))],
            [], []), 0);
        game.Emit(new Attached(equip, cloud));

        var lifeBefore = game.State.Player(P0).Life;
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [cloud], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(cloud, TargetRef.Of(P1))));
        Settle(game);

        // Equipped Cloud doubles attached Equipment's trigger (+4 life).
        Assert.Equal(lifeBefore + 4, game.State.Player(P0).Life);
    }

    // ---- 3. Suspend Aggression ----

    [Fact]
    public void SuspendAggressionExilesTargetAndTopCardAndAllowsPlaying()
    {
        var game = Started();
        Flush(game);
        var oppBear = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var topBear = Put(game, Cards.Vanilla("Top Bear", "{1}{G}", 2, 2), 0, Zone.Library);
        var suspend = Put(game, Cards.Named("Suspend Aggression"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == suspend), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(oppBear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(topBear).Zone);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == topBear);
    }

    // ---- 4. Karn, the Great Creator ----

    [Fact]
    public void KarnTheGreatCreatorMinusTwoReturnsFaceUpExiledArtifactToHand()
    {
        // (The option by its words: its place among the options is where it's printed.)
        var game = Started(new EagerAgent(yes: true, pick: asked => asked.Options.FindIndex(x => x.Contains("face-up"))));
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), 0);
        game.Emit(new CountersChanged(karn, "loyalty", 5));
        var exiledArtifact = Put(game, new CardDefinition("Sol Ring", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []), 0, Zone.Exile);

        var minusTwo = game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == karn);
        game.Take(minusTwo, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(exiledArtifact).Zone);
    }

    // ---- 5. Tinybones, Bauble Burglar ----

    [Fact]
    public void TinybonesBaubleBurglarCastsOpponentsStashedExiledCardWithAnyMana()
    {
        var game = Started();
        Put(game, Cards.Named("Tinybones, Bauble Burglar"), 0);
        var stashed = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1, Zone.Exile);
        game.Emit(new CountersChanged(stashed, "stash", 1));
        game.Emit(new ManaAdded(P0, Color.Blue, 2));

        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == stashed);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(stashed).Zone);
        Assert.Equal(P0, game.State.Object(stashed).Controller);
    }

    // ---- 6. Garruk, Curse Breaker ----

    [Fact]
    public void GarrukCurseBreakerMinusFourPumpsCreaturesAttackingAnOpponent()
    {
        var game = Started();
        var garruk = Put(game, Cards.Named("Garruk, Curse Breaker"), 0);
        game.Emit(new CountersChanged(garruk, "loyalty", 5));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        var minusFour = game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == garruk);
        game.Take(minusFour, P0);
        Settle(game);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bear], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bear, TargetRef.Of(P1))));
        Settle(game);

        var stats = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(4, stats.Power);
        Assert.Equal(4, stats.Toughness);
        Assert.Contains("Trample", stats.Keywords);
    }
}
