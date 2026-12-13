using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-five (override batch 553): Soul Echo - at your upkeep, with echo counters on it, the target opponent may
/// have each 1 damage that would be dealt to you remove an echo counter instead until your next upkeep (a damage replacement whose instead is
/// RemoveCounters, Replacements.Replaces); with none, it is sacrificed.
/// </summary>
public sealed class EngineRoundSixHundredSixtyFiveTests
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

    // Targets the other player; answers yes or no as told.
    sealed class Says(PlayerId me, bool yes) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Where(x => x.IsPlayer && x.Player != me).Take(1)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Echo, ObjectId Source) Upkeep(bool opponentChooses, int counters)
    {
        var game = Started(new Says(P0, true), new Says(P1, opponentChooses));
        var echo = Put(game, Cards.Named("Soul Echo"), 0);
        if (counters > 0)
            game.Emit(new CountersChanged(echo, "echo", counters));
        var source = Put(game, Creature("Shocker", "{R}", 1, 1), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return (game, echo, source);
    }

    [Fact]
    public void DamageRemovesEchoCountersInstead()
    {
        var (game, echo, source) = Upkeep(opponentChooses: true, counters: 2);
        var life = game.State.Player(P0).Life;

        game.DealDamage(source, TargetRef.Of(P0), 3, combat: false);
        Settle(game);

        Assert.Equal(life, game.State.Player(P0).Life);
        Assert.Equal(Zone.Battlefield, game.State.Object(echo).Zone);
        Assert.Equal(0, game.State.Object(echo).CountersOf("echo"));
    }

    [Fact]
    public void IfTheOpponentDeclinesDamageIsDealt()
    {
        var (game, echo, source) = Upkeep(opponentChooses: false, counters: 2);
        var life = game.State.Player(P0).Life;

        game.DealDamage(source, TargetRef.Of(P0), 3, combat: false);
        Settle(game);

        Assert.Equal(life - 3, game.State.Player(P0).Life);
        Assert.Equal(2, game.State.Object(echo).CountersOf("echo"));
    }

    [Fact]
    public void WithNoEchoCountersItIsSacrificed()
    {
        var (game, echo, _) = Upkeep(opponentChooses: true, counters: 0);

        Assert.Equal(Zone.Graveyard, game.State.Object(echo).Zone);
    }

    // Says yes the first time it is asked, then no.
    sealed class Once(PlayerId me) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Where(x => x.IsPlayer && x.Player != me).Take(1)),
                YesNo => new DecisionResponse(Yes: _asked++ == 0),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void TheReplacementEndsAtYourNextUpkeep()
    {
        var game = Started(new Says(P0, true), new Once(P1));
        var echo = Put(game, Cards.Named("Soul Echo"), 0);
        game.Emit(new CountersChanged(echo, "echo", 5));
        var source = Put(game, Creature("Shocker", "{R}", 1, 1), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        game.DealDamage(source, TargetRef.Of(P0), 1, combat: false);
        Settle(game);
        Assert.Equal(4, game.State.Object(echo).CountersOf("echo"));

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        var life = game.State.Player(P0).Life;
        game.DealDamage(source, TargetRef.Of(P0), 1, combat: false);
        Settle(game);

        Assert.Equal(life - 1, game.State.Player(P0).Life);
        Assert.Equal(4, game.State.Object(echo).CountersOf("echo"));
    }
}
