using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighty-seven (override batch 276): Bend or Break - each player separates their own nontoken lands,
/// the other player picks the pile destroyed, and the other pile is tapped.
/// </summary>
public sealed class EngineRoundThreeHundredEightySevenTests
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

    /// <summary>Separates one land from the rest and picks the given pile.</summary>
    sealed class PileAgent(int pick) : IDecisionMaker
    {
        public List<PlayerId> Separators { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: var prompt } separating && prompt.StartsWith("Separate"))
            {
                Separators.Add(separating.Player);
                return DecisionResponse.Of(separating.Candidates.Take(1));
            }
            if (decision is ChooseOne { Prompt: "Choose a pile" })
                return new DecisionResponse(pick);
            return new EagerAgent().Decide(state, decision);
        }
    }

    static List<ObjectId> Lands(Game game, int player) =>
        game.State.Battlefield.Where(x => x.Controller == (player == 0 ? P0 : P1) && x.Card.Name is "Mountain" or "Forest" or "Plains").Select(x => x.Id).ToList();

    [Fact]
    public void EachSeparatesTheirOwnAndTheOtherPicks()
    {
        // The opponent picks the bigger of my piles; I pick the smaller of theirs.
        var me = new PileAgent(pick: 0);
        var them = new PileAgent(pick: 1);
        var game = Started(me, them);
        // (Four Mountains pay for it, and are the lands I separate.)
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Named("Mountain"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Plains"), 1);
        var token = Put(game, Cards.Named("Forest") with { IsToken = true }, 0);
        // A green card in hand keeps the Forest out of the payment (round 889: otherwise the even spend takes it).
        Put(game, Cards.Vanilla("Elf", "{G}", 1, 1), 0, Zone.Hand);

        Cast(game, Put(game, Cards.Named("Bend or Break"), 0, Zone.Hand));
        Settle(game);

        Assert.Equal([P0], me.Separators);
        Assert.Equal([P1], them.Separators);
        var mine = Lands(game, 0).Where(x => x != token).ToList();
        var theirs = Lands(game, 1);
        Assert.Single(mine);
        Assert.Equal(2, theirs.Count);
        Assert.All(theirs, id => Assert.True(game.State.Object(id).Tapped));
        Assert.Equal(Zone.Battlefield, game.State.Object(token).Zone);
        Assert.False(game.State.Object(token).Tapped);
    }
}
