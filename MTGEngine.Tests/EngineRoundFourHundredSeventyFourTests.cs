using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-four (override batch 363): Niv-Mizzet, Guildpact - on combat damage to a player, X damage to any
/// target, X cards for a target player and X life, X the different color pairs among your exactly-two-colored permanents.
/// </summary>
public sealed class EngineRoundFourHundredSeventyFourTests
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

    /// <summary>Its damage at the opponent, its draw for you.</summary>
    sealed class Aimer : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Any(x => x.IsObject) => DecisionResponse.Of([TargetRef.Of(P1)]),
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P0)) => DecisionResponse.Of([TargetRef.Of(P0)]),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Hit(params string[] costs)
    {
        var game = Started(new Aimer(), new PassiveAgent());
        var niv = Put(game, Cards.Named("Niv-Mizzet, Guildpact"), 0);
        var i = 0;
        foreach (var cost in costs)
            Put(game, Creature($"Ally{i++}", cost, 1, 1), 0);
        Settle(game);
        game.DealDamage(niv, TargetRef.Of(P1), 1, true);
        Settle(game);
        return game;
    }

    [Fact]
    public void TwoDistinctPairsMakeXTwo()
    {
        // Blue-red twice is one pair; green-white another; a mono and a three-colored one count for nothing.
        var game = Hit("{U}{R}", "{1}{R}{U}", "{G}{W}", "{G}", "{U}{B}{R}");

        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(22, game.State.Player(P0).Life);
    }

    [Fact]
    public void TheDrawIsXCards()
    {
        var game = Started(new Aimer(), new PassiveAgent());
        var niv = Put(game, Cards.Named("Niv-Mizzet, Guildpact"), 0);
        Put(game, Creature("Ally", "{U}{R}", 1, 1), 0);
        Put(game, Creature("Other", "{B}{G}", 1, 1), 0);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;

        game.DealDamage(niv, TargetRef.Of(P1), 1, true);
        Settle(game);

        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void NoTwoColoredPermanentsNothing()
    {
        var game = Hit("{G}", "{U}{B}{R}");

        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
