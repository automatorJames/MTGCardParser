using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-six (override batch 554): Defensive Formation - the defending player divides each blocked attacker's
/// combat damage among its blockers as they choose (DefenderAssignsCombatDamage; with trample, at least lethal to each blocker first).
/// </summary>
public sealed class EngineRoundSixHundredSixtySixTests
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

    // Attacks with everything it can.
    sealed class Attacker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            ChooseBlockers => new DecisionResponse(Blocks: []),
            ChooseAction => DecisionResponse.Pass,
            YesNo => new DecisionResponse(Yes: false),
            _ => new DecisionResponse(),
        };
    }

    // Blocks with everything; gives each blocker it is asked about the amount it was told, recording the asks.
    sealed class Defender(int give) : IDecisionMaker
    {
        public List<(int Min, int Max)> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseBlockers blockers:
                    return new DecisionResponse(Blocks: blockers.LegalBlocks);
                case ChooseNumber number:
                    Asked.Add((number.Min, number.Max));
                    return new DecisionResponse(Number: Math.Clamp(give, number.Min, number.Max));
                case ChooseAttackers:
                    return DecisionResponse.Of(Enumerable.Empty<ObjectId>());
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    [Fact]
    public void TheDefenderPutsAllTheDamageOnOneBlocker()
    {
        var defender = new Defender(0);
        var game = Started(defender, new Attacker());
        Put(game, Cards.Named("Defensive Formation"), 0);
        var first = Put(game, Creature("First", "{1}{W}", 2, 2), 0);
        var second = Put(game, Creature("Second", "{1}{W}", 2, 2), 0);
        Put(game, Creature("Brute", "{3}{R}", 4, 4), 1);
        Settle(game);

        game.PlayTurn(P1);

        Assert.Equal([(0, 4)], defender.Asked);
        Assert.Equal(Zone.Battlefield, game.State.Object(first).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
    }

    [Fact]
    public void WithoutItTheAttackerKillsBoth()
    {
        var defender = new Defender(0);
        var game = Started(defender, new Attacker());
        var first = Put(game, Creature("First", "{1}{W}", 2, 2), 0);
        var second = Put(game, Creature("Second", "{1}{W}", 2, 2), 0);
        Put(game, Creature("Brute", "{3}{R}", 4, 4), 1);
        Settle(game);

        game.PlayTurn(P1);

        Assert.Empty(defender.Asked);
        Assert.Equal(Zone.Graveyard, game.State.Object(first).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
    }

    [Fact]
    public void ATramplerStillAssignsLethalFirstButTheDefenderMaySoakTheRest()
    {
        var defender = new Defender(5);
        var game = Started(defender, new Attacker());
        Put(game, Cards.Named("Defensive Formation"), 0);
        var wall = Put(game, Creature("Wall", "{1}{W}", 0, 2), 0);
        var trampler = Put(game, new CardDefinition("Trampler", ManaCost.Parse("{4}{G}"), [], ["Creature"], [], 5, 5, null, [], ["Trample"], [Color.Green]), 1);
        Settle(game);
        var life = game.State.Player(P0).Life;

        game.PlayTurn(P1);

        Assert.Equal([(2, 5)], defender.Asked);
        Assert.Equal(life, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(wall).Zone);
    }
}
