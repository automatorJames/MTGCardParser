using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-six (override batch 573): Mechtitan Core - exile it and four other artifact creatures and/or
/// vehicles for a legendary 10/10 Mechtitan; when the token leaves, the other exiled cards return tapped under their owners' control.
/// </summary>
public sealed class EngineRoundSixHundredEightySixTests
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

    // Pays costs with the first candidates offered.
    sealed class Payer : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    // Where the {5} ability sits among Mechtitan Core's abilities.
    static int TitanIndex => Cards.Named("Mechtitan Core").Abilities.ToList().FindIndex(x => x is ActivatedAbility { Effect: Sequence });

    static CardDefinition Golem(int i) => new($"Golem {i}", ManaCost.Parse("{2}"), [], ["Artifact", "Creature"], ["Golem"], 2, 2, null, [], [], []);

    static (Game Game, ObjectId Core, List<ObjectId> Golems, ObjectId Bear) Ready(int golems)
    {
        var game = Started(new Payer(), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var core = Put(game, Cards.Named("Mechtitan Core"), 0);
        var list = Enumerable.Range(0, golems).Select(i => Put(game, Golem(i), 0)).ToList();
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);
        return (game, core, list, bear);
    }

    [Fact]
    public void TheTitanComesAndItsPartsReturnWhenItLeaves()
    {
        var (game, core, golems, bear) = Ready(4);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == core && x.Index == TitanIndex), P0);
        Settle(game);

        var titan = game.State.Battlefield.Single(x => x.IsToken);
        var traits = Characteristics.Of(game.State, titan);
        Assert.Equal((10, 10), (traits.Power, traits.Toughness));
        Assert.Equal(5, traits.Colors.Count);
        Assert.All(golems, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
        Assert.Equal(Zone.Exile, game.State.Object(core).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);

        game.Destroy(titan.Id);
        Settle(game);

        Assert.All(golems, x => Assert.True(game.State.Object(x) is { Zone: Zone.Battlefield, Tapped: true } back && back.Controller == P0));
        Assert.Equal(Zone.Exile, game.State.Object(core).Zone);
    }

    [Fact]
    public void ThreeOthersAreNotEnough()
    {
        var (game, core, _, _) = Ready(3);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == core && x.Index == TitanIndex);
    }
}
