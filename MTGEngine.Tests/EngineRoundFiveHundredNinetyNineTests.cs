using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-nine (override batch 487): Ashling, Rimebound - two mana of one color when it transforms and at your
/// first main phase, only for spells of mana value 4 or more.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyNineTests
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

    static int Restricted(Game game) => game.State.Player(P0).RestrictedList.Sum(x => x.Amount);

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static (Game Game, ObjectId Ashling) Transformed()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var ashling = Put(game, Cards.Named("Ashling, Rekindled // Ashling, Rimebound"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Main2, P0));
        game.Transform(ashling, toBack: true);
        Settle(game);
        return (game, ashling);
    }

    [Fact]
    public void TransformingAddsTwoForBigSpells()
    {
        var (game, _) = Transformed();
        Assert.Equal(2, Restricted(game));
        var giant = Put(game, Creature("Giant", "{4}", 4, 4, "Giant"), 0, Zone.Hand);
        var golem = Put(game, Creature("Golem", "{3}", 3, 3, "Golem"), 0, Zone.Hand);

        Assert.True(CanCast(game, giant));
        Assert.False(CanCast(game, golem));
    }

    [Fact]
    public void TheFirstMainPhaseAddsTwoMore()
    {
        var (game, _) = Transformed();
        game.Emit(new PoolEmptied(P0));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);

        Assert.Equal(2, Restricted(game));
    }

    [Fact]
    public void TheSecondMainPhaseDoesnt()
    {
        var (game, _) = Transformed();
        game.Emit(new PoolEmptied(P0));
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);

        Assert.Equal(0, Restricted(game));
    }
}
