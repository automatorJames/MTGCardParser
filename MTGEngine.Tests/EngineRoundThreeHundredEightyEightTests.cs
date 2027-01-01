using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighty-eight (override batch 277): Magma Pummeler - damage to it while it has +1/+1 counters is
/// prevented and that many counters come off, and then it deals as much damage as was prevented to any target.
/// </summary>
public sealed class EngineRoundThreeHundredEightyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    /// <summary>Aims any target at the opponent.</summary>
    sealed class AtOpponent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(P1))
                ? DecisionResponse.Of([TargetRef.Of(P1)])
                : new EagerAgent().Decide(state, decision);
    }

    static (Game Game, ObjectId Pummeler, ObjectId Hitter) Setup(int counters)
    {
        var game = Started(new AtOpponent());
        var pummeler = Put(game, Cards.Named("Magma Pummeler"), 0);
        if (counters > 0)
            game.Emit(new CountersChanged(pummeler, "+1/+1", counters, P0));
        var hitter = Put(game, Creature("Hitter", "{2}{R}", 2, 2), 1);
        Settle(game);
        return (game, pummeler, hitter);
    }

    static int Counters(Game game, ObjectId id) => game.State.Object(id).Counters.GetValueOrDefault("+1/+1");

    [Fact]
    public void DamageRemovesCountersAndIsDealtOnward()
    {
        var (game, pummeler, hitter) = Setup(counters: 3);

        game.DealDamage(hitter, TargetRef.Of(pummeler), 2, combat: false);
        Settle(game);

        Assert.Equal(0, game.State.Object(pummeler).Damage);
        Assert.Equal(1, Counters(game, pummeler));
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void MoreDamageThanCountersIsAllPreventedAndAllOfItDealt()
    {
        var (game, pummeler, hitter) = Setup(counters: 2);

        game.DealDamage(hitter, TargetRef.Of(pummeler), 5, combat: false);
        Settle(game);

        // (A 0/0 with its last counters gone dies, but none of the 5 was dealt to it.)
        Assert.Equal(Zone.Graveyard, game.State.Object(pummeler).Zone);
        Assert.DoesNotContain(game.Log, e => e is DamageDealt { Target: var t } && t == TargetRef.Of(pummeler));
        // ("It will still deal that much damage": its ruling has it deal all that was prevented.)
        Assert.Equal(15, game.State.Player(P1).Life);
    }

    [Fact]
    public void WithoutCountersTheDamageIsDealt()
    {
        var (game, pummeler, hitter) = Setup(counters: 0);

        game.DealDamage(hitter, TargetRef.Of(pummeler), 2, combat: false);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(pummeler).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);
    }
}
