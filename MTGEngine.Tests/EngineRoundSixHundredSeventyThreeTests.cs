using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-three (override batch 560): when each player returns cards from their own graveyard to the
/// battlefield, each enters under that player's control - Balthor the Defiled, Bringer of the Last Gift (and Patriarch's Bidding); a search
/// each player makes puts their lands under their own control (Veteran Explorer).
/// </summary>
public sealed class EngineRoundSixHundredSeventyThreeTests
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

    // Says yes, takes everything it may search for, and passes.
    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Take(Math.Max(t.Min, t.Max))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static CardDefinition Colored(string name, Color color) =>
        new(name, ManaCost.Parse(color == Color.Black ? "{1}{B}" : "{1}{R}"), [], ["Creature"], [], 2, 2, null, [], [], [color]);

    [Fact]
    public void BalthorReturnsEachPlayersOwnCardsToThem()
    {
        var game = Started(new Yes(), new Yes());
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var balthor = Put(game, Cards.Named("Balthor the Defiled"), 0);
        var mine = Put(game, Colored("Mine", Color.Red), 0, Zone.Graveyard);
        var theirs = Put(game, Colored("Theirs", Color.Black), 1, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == balthor), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(P0, game.State.Object(mine).Controller);
        Assert.Equal(P1, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void BringerOfTheLastGiftReturnsThemToTheirOwners()
    {
        var game = Started(new Yes(), new Yes());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var bringer = Put(game, Cards.Named("Bringer of the Last Gift"), 0, Zone.Hand);
        var sacrificed = Put(game, Creature("Sacrificed", "{1}{G}", 2, 2), 1);
        var returning = Put(game, Creature("Returning", "{1}{G}", 2, 2), 1, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bringer), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(sacrificed).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(returning).Zone);
        Assert.Equal(P1, game.State.Object(returning).Controller);
    }

    [Fact]
    public void VeteranExplorersLandsAreTheSearchers()
    {
        var game = Started(new Yes(), new Yes());
        var explorer = Put(game, Cards.Named("Veteran Explorer"), 0);
        foreach (var seeded in game.State.Player(P1).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P1);
        var forests = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Forest"), 1, Zone.Library)).ToList();
        Settle(game);

        game.Destroy(explorer);
        Settle(game);

        Assert.All(forests, x => Assert.Equal(Zone.Battlefield, game.State.Object(x).Zone));
        Assert.All(forests, x => Assert.Equal(P1, game.State.Object(x).Controller));
    }
}
