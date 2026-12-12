using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and ninety-eight (override batch 386): Desert Were-Worm - attacking with creatures with total power 12 or more
/// for the first time each turn untaps them, with an additional combat phase.
/// </summary>
public sealed class EngineRoundFourHundredNinetyEightTests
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

    static (Game Game, List<ObjectId> Attackers) Attack(Game game, params int[] powers)
    {
        var attackers = powers.Select(p => Put(game, Creature("Brute", "{3}", p, p, "Giant"), 0)).ToList();
        Settle(game);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        foreach (var id in attackers)
            game.Emit(new Tapped(id));
        game.Emit(new AttackersDeclared(P0, attackers.ToImmutableList()));
        Settle(game);
        return (game, attackers);
    }

    static Game Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Desert Were-Worm"), 0);
        Settle(game);
        return game;
    }

    [Fact]
    public void TwelvePowerUntapsTheAttackers()
    {
        var (game, attackers) = Attack(Setup(), 6, 6);

        Assert.All(attackers, id => Assert.False(game.State.Object(id).Tapped));
    }

    [Fact]
    public void TenPowerDoesNot()
    {
        var (game, attackers) = Attack(Setup(), 5, 5);

        Assert.All(attackers, id => Assert.True(game.State.Object(id).Tapped));
    }

    [Fact]
    public void OnlyTheFirstTimeEachTurn()
    {
        var (game, _) = Attack(Setup(), 6, 6);

        var (_, again) = Attack(game, 7, 7);

        Assert.All(again, id => Assert.True(game.State.Object(id).Tapped));
    }
}
