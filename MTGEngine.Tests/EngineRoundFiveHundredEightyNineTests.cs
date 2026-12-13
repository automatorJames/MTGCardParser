using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and eighty-nine (override batch 477): The True Scriptures and The Grand Evolution - chapter III, then the saga
/// exiled and returned front face up.
/// </summary>
public sealed class EngineRoundFiveHundredEightyNineTests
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

    static (Game Game, ObjectId Saga) AtChapterThree(string card, Action<Game> before)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var saga = Put(game, Cards.Named(card), 0);
        Settle(game);
        game.Emit(new Transformed(saga));
        game.Emit(new CountersChanged(saga, "lore", 2, P0));
        Settle(game);
        before(game);
        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);
        return (game, saga);
    }

    [Fact]
    public void TheTrueScripturesTakesTheGraveyardsCreatures()
    {
        ObjectId bear = default, elk = default;
        var (game, saga) = AtChapterThree("Sheoldred // The True Scriptures", g =>
        {
            bear = Put(g, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1, Zone.Graveyard);
            elk = Put(g, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 0, Zone.Graveyard);
        });

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.Equal(Zone.Battlefield, game.State.Object(elk).Zone);
        var back = game.State.Object(saga);
        Assert.Equal(Zone.Battlefield, back.Zone);
        Assert.False(back.Transformed);
        Assert.True(back.Card.IsCreature);
    }

    [Fact]
    public void TheGrandEvolutionGivesFightsAndTurnsBack()
    {
        ObjectId bear = default;
        var (game, saga) = AtChapterThree("Vorinclex // The Grand Evolution", g =>
        {
            bear = Put(g, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
            Put(g, Cards.Basic("Forest"), 0);
            Put(g, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        });

        Assert.Contains(game.LegalActions(P0), x => x is ActivateAbility { Source: var s } && s == bear);
        Assert.False(game.State.Object(saga).Transformed);
        Assert.Equal(Zone.Battlefield, game.State.Object(saga).Zone);
    }

    [Fact]
    public void BeforeChapterThreeItStaysASaga()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var saga = Put(game, Cards.Named("Vorinclex // The Grand Evolution"), 0);
        Settle(game);
        game.Emit(new Transformed(saga));
        game.Emit(new CountersChanged(saga, "lore", 2, P0));
        Settle(game);

        Assert.True(game.State.Object(saga).Transformed);
    }
}
