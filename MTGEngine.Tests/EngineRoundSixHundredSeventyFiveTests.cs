using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-five (override batch 562): Butcher Orgg - its controller may divide its combat damage as they
/// choose among the defending player and any number of creatures that player controls, blocked or not (DividesCombatDamageAmongDefenders).
/// </summary>
public sealed class EngineRoundSixHundredSeventyFiveTests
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

    // Attacks with everything; answers the yes/no as told and gives each creature it is asked about the amount it was told.
    sealed class Orgg(bool divide, int give) : IDecisionMaker
    {
        public List<(int Min, int Max)> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case YesNo:
                    return new DecisionResponse(Yes: divide);
                case ChooseNumber number:
                    Asked.Add((number.Min, number.Max));
                    return new DecisionResponse(Number: Math.Clamp(give, number.Min, number.Max));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    // Blocks with the creature named Blocker, if asked to.
    sealed class Blocks(bool block) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseBlockers blockers => new DecisionResponse(Blocks: block ? [.. blockers.LegalBlocks.Where(x => state.Object(x.Blocker).Card.Name == "Blocker")] : []),
            ChooseAttackers => DecisionResponse.Of(Enumerable.Empty<ObjectId>()),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Blocker, ObjectId Other, Orgg Agent) Ready(bool divide, int give, bool block)
    {
        var agent = new Orgg(divide, give);
        var game = Started(new Blocks(block), agent);
        var blocker = Put(game, Creature("Blocker", "{1}{W}", 2, 2), 0);
        var other = Put(game, Creature("Other", "{1}{W}", 2, 2), 0);
        Put(game, Cards.Named("Butcher Orgg"), 1);
        Settle(game);
        return (game, blocker, other, agent);
    }

    [Fact]
    public void UnblockedItKillsTheirCreaturesAndHitsThemForTheRest()
    {
        var (game, blocker, other, agent) = Ready(divide: true, give: 2, block: false);
        var life = game.State.Player(P0).Life;

        game.PlayTurn(P1);

        Assert.Equal([(0, 6), (0, 4)], agent.Asked);
        Assert.Equal(Zone.Graveyard, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(other).Zone);
        Assert.Equal(life - 2, game.State.Player(P0).Life);
    }

    [Fact]
    public void BlockedItMayPutItAllOnThePlayer()
    {
        var (game, blocker, other, _) = Ready(divide: true, give: 0, block: true);
        var life = game.State.Player(P0).Life;

        game.PlayTurn(P1);

        Assert.Equal(Zone.Battlefield, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(other).Zone);
        Assert.Equal(life - 6, game.State.Player(P0).Life);
    }

    [Fact]
    public void DecliningItAssignsAsUsual()
    {
        var (game, blocker, other, agent) = Ready(divide: false, give: 2, block: true);
        var life = game.State.Player(P0).Life;

        game.PlayTurn(P1);

        Assert.Empty(agent.Asked);
        Assert.Equal(Zone.Graveyard, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(other).Zone);
        Assert.Equal(life, game.State.Player(P0).Life);
    }
}
