using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-nine (override batch 566): Chaos Moon - each upkeep, an odd number of permanents gives red creatures
/// +1/+1 and mountains an additional {R} for the turn; an even number gives red creatures -1/-1 and makes mountains produce colorless mana.
/// </summary>
public sealed class EngineRoundSixHundredSeventyNineTests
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

    // Chaos Moon, a Mountain, a red 2/2 and, for an even count, a fourth permanent; then the upkeep trigger resolves.
    static (Game Game, ObjectId Mountain, ObjectId Goblin) Upkeep(bool even)
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Named("Chaos Moon"), 0);
        var mountain = Put(game, Cards.Basic("Mountain"), 0);
        var goblin = Put(game, Creature("Goblin", "{1}{R}", 2, 2), 0);
        if (even)
            Put(game, Cards.Basic("Plains"), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return (game, mountain, goblin);
    }

    [Fact]
    public void OddPumpsRedAndDoublesMountains()
    {
        var (game, mountain, goblin) = Upkeep(even: false);

        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(goblin)).Power);
        Assert.Equal([Color.Red], ManaPayment.Sources(game.State, P0).First(x => x.Id == mountain).Options.Distinct());
        game.Take(new TapForMana(mountain, Color.Red), P0);
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).Pool.Colored.GetValueOrDefault(Color.Red));
    }

    [Fact]
    public void EvenShrinksRedAndMountainsMakeColorless()
    {
        var (game, mountain, goblin) = Upkeep(even: true);

        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(goblin)).Power);
        Assert.Equal([null], ManaPayment.Sources(game.State, P0).First(x => x.Id == mountain).Options.Distinct());
        game.Take(new TapForMana(mountain, null), P0);
        Settle(game);
        Assert.Equal(0, game.State.Player(P0).Pool.Colored.GetValueOrDefault(Color.Red));
        Assert.Equal(1, game.State.Player(P0).Pool.Colorless);
    }
}
