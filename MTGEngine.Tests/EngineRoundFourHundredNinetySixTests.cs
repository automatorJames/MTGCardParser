using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and ninety-six (override batch 384): Nick Fury, Agent of S.H.I.E.L.D. - power-up puts a hero, equipment, or
/// vehicle card from the top seven onto the battlefield, and a double-faced one may be transformed.
/// </summary>
public sealed class EngineRoundFourHundredNinetySixTests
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

    static (Game Game, ObjectId Fury) Setup(CardDefinition top)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var fury = Put(game, Cards.Named("Nick Fury, Agent of S.H.I.E.L.D."), 0);
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" })
            Put(game, Cards.Basic(land), 0);
        Put(game, top, 0, Zone.Library);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == fury), P0);
        Settle(game);
        return (game, fury);
    }

    [Fact]
    public void ADoubleFacedHeroEntersTransformed()
    {
        var (game, fury) = Setup(Cards.Named("Peter Parker // Amazing Spider-Man"));

        Assert.Equal(2, game.State.Object(fury).CountersOf("+1/+1"));
        var peter = game.State.Objects.Values.Single(x => x.Card.Name is "Peter Parker" or "Amazing Spider-Man");
        Assert.Equal(Zone.Battlefield, peter.Zone);
        Assert.True(peter.Transformed);
    }

    [Fact]
    public void NotACreatureOfAnotherKind()
    {
        var (game, _) = Setup(Creature("Bear", "{1}{G}", 2, 2, "Bear"));

        var bear = game.State.Objects.Values.Single(x => x.Card.Name == "Bear");
        Assert.Equal(Zone.Library, bear.Zone);
        Assert.Contains(bear.Id, game.State.Player(P0).Library.TakeLast(7));
        Assert.DoesNotContain(bear.Id, game.State.Player(P0).Library.Take(7));
    }
}
