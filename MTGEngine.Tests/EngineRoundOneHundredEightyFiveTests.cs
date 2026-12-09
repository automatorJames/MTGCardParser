using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighty-five: override batch 88 — noncombat damage turned into counters — and noncombat-only
/// prevention.
/// </summary>
public sealed class EngineRoundOneHundredEightyFiveTests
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

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    [Fact]
    public void StormwildCapridorTurnsNoncombatDamageIntoCountersButNotCombatDamage()
    {
        var game = Started();
        var capridor = Put(game, Cards.Named("Stormwild Capridor"), 0);

        game.DealDamage(null, TargetRef.Of(capridor), 2, combat: false);
        Assert.Equal(0, game.State.Object(capridor).Damage);
        Assert.Equal(2, game.State.Object(capridor).Counters.GetValueOrDefault("+1/+1"));

        game.DealDamage(null, TargetRef.Of(capridor), 1, combat: true);
        Assert.Equal(1, game.State.Object(capridor).Damage);
        Assert.Equal(2, game.State.Object(capridor).Counters.GetValueOrDefault("+1/+1"));
    }

    [Fact]
    public void PurityPreventsOnlyNoncombatDamage()
    {
        // Found on the way: Purity's shield held against combat damage too.
        var game = Started();
        Put(game, Cards.Named("Purity"), 0);

        game.DealDamage(null, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal(23, game.State.Player(P0).Life);

        game.DealDamage(null, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(21, game.State.Player(P0).Life);
    }
}
