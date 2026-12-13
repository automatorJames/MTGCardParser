using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and sixty-eight (override batch 456): Rite of Ruin - an order for artifacts, creatures and lands (the six
/// orders as modes); each player sacrifices one, two and three permanents of those types in that order.
/// </summary>
public sealed class EngineRoundFiveHundredSixtyEightTests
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

    sealed class ModeAgent(int mode) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne { Prompt: "Choose a mode" } ? new DecisionResponse(mode) : new EagerAgent().Decide(state, decision);
    }

    static Game Ruined(int mode)
    {
        var game = Started(new ModeAgent(mode), new PassiveAgent());
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Named("Sol Ring"), 1);
        for (var i = 0; i < 3; i++)
            Put(game, Creature($"Bear {i}", "{1}{G}", 2, 2, "Bear"), 1);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), 1);
        var rite = Put(game, Cards.Named("Rite of Ruin"), 0, Zone.Exile);
        Settle(game);
        game.Emit(new PermissionGranted(new PlayPermission(rite, P0, game.State.Object(rite).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rite), P0);
        Settle(game);
        return game;
    }

    static int Theirs(Game game, string type) => game.State.Battlefield.Count(x => x.Controller == P1 && Characteristics.Of(game.State, x).Types.Contains(type));

    [Fact]
    public void ArtifactsThenCreaturesThenLands()
    {
        var game = Ruined(0);

        Assert.Equal(1, Theirs(game, "Artifact"));
        Assert.Equal(1, Theirs(game, "Creature"));
        Assert.Equal(1, Theirs(game, "Land"));
    }

    [Fact]
    public void LandsThenCreaturesThenArtifacts()
    {
        var game = Ruined(5);

        Assert.Equal(0, Theirs(game, "Artifact"));
        Assert.Equal(1, Theirs(game, "Creature"));
        Assert.Equal(3, Theirs(game, "Land"));
    }
}
