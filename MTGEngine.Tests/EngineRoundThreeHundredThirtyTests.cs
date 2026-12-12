using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and thirty (override batch 219): Grimoire Thief - "counter all spells with those names", a
/// CounterSpell of every spell Related SharesNameWith a card exiled with it.
/// </summary>
public sealed class EngineRoundThreeHundredThirtyTests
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

    [Fact]
    public void TheThiefCountersSpellsNamedLikeTheCardsItStole()
    {
        var game = Started();
        var thief = Put(game, Cards.Named("Grimoire Thief"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Creature("Grizzly", "{1}{G}", 2, 2, "Bear"), 1, Zone.Library);
        game.Emit(new Tapped(thief));
        Settle(game);
        Assert.Equal(3, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Card.Name == "Grizzly"));
        game.Emit(new Untapped(thief));

        var grizzly = Put(game, Creature("Grizzly", "{1}{G}", 2, 2, "Bear"), 1, Zone.Hand);
        var wolf = Put(game, Creature("Wolf", "{1}{G}", 2, 2, "Wolf"), 1, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 4));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == wolf), P1);
        Settle(game);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == grizzly), P1);
        Assert.Equal(Zone.Stack, game.State.Object(grizzly).Zone);

        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == thief), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(thief).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(grizzly).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(wolf).Zone);
        Assert.True(game.State.Objects.Values.Where(x => x.Zone == Zone.Exile && x.Card.Name == "Grizzly").All(x => !x.FaceDown));
    }

    [Fact]
    public void OtherNamesAreLeftAlone()
    {
        var game = Started();
        var thief = Put(game, Cards.Named("Grimoire Thief"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Creature("Grizzly", "{1}{G}", 2, 2, "Bear"), 1, Zone.Library);
        game.Emit(new Tapped(thief));
        Settle(game);
        game.Emit(new Untapped(thief));

        var wolf = Put(game, Creature("Wolf", "{1}{G}", 2, 2, "Wolf"), 1, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == wolf), P1);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == thief), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(wolf).Zone);
    }
}
