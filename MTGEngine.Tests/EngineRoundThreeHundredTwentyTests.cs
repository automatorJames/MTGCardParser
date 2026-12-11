using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty (override batch 209): Vren, the Relentless (the new quantity
/// <c>Special("CreaturesExiledFromOpponentsThisTurn")</c>, rats that count the other rats) and Expand the Sphere
/// (proliferate once for each land short of two put onto the battlefield this way).
/// </summary>
public sealed class EngineRoundThreeHundredTwentyTests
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

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void VrenMakesARatPerCreatureExiledFromAnOpponent(int exiled, int size)
    {
        var game = Started();
        Put(game, Cards.Named("Vren, the Relentless"), 0);
        var theirs = Enumerable.Range(1, exiled).Select(i => Put(game, Creature($"Victim {i}", "{1}{W}", 2, 2, "Human"), 1)).ToList();
        var mine = Put(game, Creature("Mine", "{1}{B}", 2, 2, "Zombie"), 0);
        foreach (var id in theirs)
            game.MoveToZone(id, Zone.Exile);
        // Your own creature exiled doesn't count; an opponent's creature that would die is exiled by Vren instead, and does.
        game.MoveToZone(mine, Zone.Exile);
        var dier = Put(game, Creature("Dier", "{1}{W}", 2, 2, "Human"), 1);
        game.Destroy(dier);
        Assert.Equal(Zone.Exile, game.State.Object(dier).Zone);

        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);

        var rats = Tokens(game, P0, "Rat");
        Assert.Equal(exiled + 1, rats.Count);
        // Each rat counts the other rats, Vren (a Rat) among them.
        Assert.All(rats, r => Assert.Equal((size + 2, size + 2), Stats(game, r.Id)));
    }

    [Fact]
    public void VrenMakesNoRatsOnAQuietTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Vren, the Relentless"), 0);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Empty(Tokens(game, P0, "Rat"));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(3, 0)]
    public void ExpandTheSphereProliferatesForEachLandShortOfTwo(int lands, int proliferated)
    {
        var game = Started();
        var grown = Put(game, Creature("Grown", "{1}{G}", 2, 2, "Elf"), 0);
        game.Emit(new CountersChanged(grown, "+1/+1", 1));
        for (var i = 0; i < 6; i++)
            Put(game, i < lands ? Cards.Basic("Forest") : Creature($"Spell {i}", "{2}{G}", 3, 3, "Beast"), 0, Zone.Library);
        var landsBefore = game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand);
        var sphere = Put(game, Cards.Named("Expand the Sphere"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 4));

        Cast(game, sphere);

        Assert.Equal(Math.Min(lands, 2), game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand) - landsBefore);
        Assert.Equal(1 + proliferated, game.State.Object(grown).CounterMap.GetValueOrDefault("+1/+1"));
    }
}
