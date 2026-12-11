using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and three (override batch 192):
/// Swallow Whole; Zilortha, Strength Incarnate; Curator of Sun's Creation;
/// Wonder Man, Hollywood Hero; Birgi, God of Storytelling // Harnfel, Horn of Bounty;
/// and Tomik, Orzhov Lawmage.
/// </summary>
public sealed class EngineRoundThreeHundredThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseAttackers, DecisionResponse> pickAttackers = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers atk when pickAttackers is not null => pickAttackers(atk),
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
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

    static CardDefinition Creature(string name, int power, int toughness, params string[] subtypes) =>
        new(name, ManaCost.Parse("{2}"), [], ["Creature"], [.. subtypes], power, toughness, null, [], [], []);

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

    [Fact]
    public void SwallowWholeExilesTappedCreatureAndPutsCounterOnTappedCostCreature()
    {
        var game = Started();
        var bear = Put(game, Creature("Grizzly Bears", 2, 2, "Bear"), 0);
        var giant = Put(game, Creature("Hill Giant", 3, 3, "Giant"), 1);
        game.Emit(new Tapped(giant));

        var swallow = Put(game, Cards.Named("Swallow Whole"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Take(new CastSpell(swallow), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(giant).Zone);
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void ZilorthaDeterminesLethalDamageByPowerNotToughness()
    {
        var game = Started();
        Put(game, Cards.Named("Zilortha, Strength Incarnate"), 0);
        var glassCannon = Put(game, Creature("Glass Cannon", 4, 1, "Dinosaur"), 0);

        // 2 damage exceeds toughness (1) but is less than power (4), so it survives under Zilortha.
        game.Emit(new DamageDealt(null, TargetRef.Of(glassCannon), 2, false));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, game.State.Object(glassCannon).Zone);

        // 2 more damage reaches 4 == power, which is lethal.
        game.Emit(new DamageDealt(null, TargetRef.Of(glassCannon), 2, false));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(glassCannon).Zone);
    }

    [Fact]
    public void CuratorOfSunsCreationDiscoversAgainOncePerTurn()
    {
        // Decline free casts so discovered cards go to hand and we can count them cleanly.
        var game = Started(new EagerAgent(yes: false));
        Put(game, Cards.Named("Curator of Sun's Creation"), 0);
        var card1 = Put(game, Creature("Bear One", 2, 2, "Bear"), 0, Zone.Library);
        var card2 = Put(game, Creature("Bear Two", 2, 2, "Bear"), 0, Zone.Library);

        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        KeywordActions.Execute(new KeywordAction([new KeywordInstance("Discover", Amount: new Fixed(3))]), ctx);
        Settle(game);

        // First discover found card2 (top), Curator triggered once and discovered 3 again finding card1.
        Assert.Equal(Zone.Hand, game.State.Object(card2).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(card1).Zone);
    }

    [Fact]
    public void WonderManAllowsPowerUpAbilityToBeActivatedTwice()
    {
        var game = Started();
        var wonder = Put(game, Cards.Named("Wonder Man, Hollywood Hero"), 0);
        Flush(game, 0);

        var powerUp1 = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == wonder);
        Assert.NotNull(powerUp1);
        game.Take(powerUp1, P0);
        Settle(game);

        Flush(game, 0);
        var powerUp2 = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == wonder);
        Assert.NotNull(powerUp2);
        game.Take(powerUp2, P0);
        Settle(game);

        Assert.Equal(4, game.State.Object(wonder).CountersOf("+1/+1"));

        // Third activation is not allowed.
        Flush(game, 0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == wonder);
    }

    [Fact]
    public void BirgiAllowsBoastAbilityToBeActivatedTwice()
    {
        var game = Started();
        Put(game, Cards.Named("Birgi, God of Storytelling // Harnfel, Horn of Bounty"), 0);
        var boaster = Put(game, new CardDefinition(
            "Boast Tester", ManaCost.Parse("{1}{R}"), [], ["Creature"], ["Warrior"], 2, 2, null,
            [
                new ActivatedAbility([new PayMana(["{1}"])], new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1))),
                new ActivationLimits([new Timing("Boast"), new Timing("OnceEachTurn")]),
            ], [], []), 0);
        // Mark boaster as having attacked this turn.
        game.Emit(new AttackersDeclared(P0, [boaster], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(boaster, TargetRef.Of(P1))));
        var lifeBefore = game.State.Player(P0).Life;
        Flush(game, 0);

        var boast1 = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == boaster);
        Assert.NotNull(boast1);
        game.Take(boast1, P0);
        Settle(game);

        var boast2 = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == boaster);
        Assert.NotNull(boast2);
        game.Take(boast2, P0);
        Settle(game);

        Assert.Equal(lifeBefore + 2, game.State.Player(P0).Life);
        // Third boast this turn is not allowed.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == boaster);
    }

    [Fact]
    public void TomikLimitsEachPlaneswalkerToAtMostOneAttacker()
    {
        ObjectId pw = default;
        var p1Agent = new EagerAgent(pickAttackers: atk =>
            new DecisionResponse(Attacks: atk.Candidates.Select(id => (id, TargetRef.Of(pw))).ToImmutableList()));
        var game = Started(second: p1Agent);
        Put(game, Cards.Named("Tomik, Orzhov Lawmage"), 0);
        pw = Put(game, new CardDefinition("Test Walker", ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Jace"], null, null, 5, [], [], []), 0);
        game.Emit(new CountersChanged(pw, "loyalty", 5));
        var a1 = Put(game, Creature("Attacker 1", 2, 2, "Soldier"), 1);
        var a2 = Put(game, Creature("Attacker 2", 2, 2, "Soldier"), 1);

        game.PlayTurn(P1);

        var declared = game.Log.OfType<AttackersDeclared>().LastOrDefault(e => e.Player == P1);
        Assert.NotNull(declared);
        Assert.Equal(1, declared.Targets.Values.Count(t => t == TargetRef.Of(pw)));
    }
}
