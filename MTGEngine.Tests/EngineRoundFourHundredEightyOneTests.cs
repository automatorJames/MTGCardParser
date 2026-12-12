using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and eighty-one (override batch 370): Dragon's Fire - as an additional cost you may behold a dragon (reveal a
/// dragon card from your hand or choose a dragon you control); if you did, it deals damage equal to that dragon's power instead of 3.
/// </summary>
public sealed class EngineRoundFourHundredEightyOneTests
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

    // Says yes to the behold, or not; aims the spell at the opponent's creature.
    sealed class FireAgent(bool behold) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets { Prompt: "Behold" } beheld => DecisionResponse.Of(beheld.Candidates.Take(1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Controller == P1).Take(1)),
                YesNo => new DecisionResponse(Yes: behold),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Giant) Fire(bool behold, Zone? dragonIn)
    {
        var game = Started(new FireAgent(behold), new PassiveAgent());
        var giant = Put(game, Creature("Giant", "{6}", 9, 9, "Giant"), 1);
        if (dragonIn is { } zone)
            Put(game, Creature("Shivan Wyrm", "{4}{R}{R}", 6, 6, "Dragon"), 0, zone);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        var fire = Put(game, Cards.Named("Dragon's Fire"), 0, Zone.Hand);
        Cast(game, fire);
        return (game, giant);
    }

    [Fact]
    public void ARevealedDragonsPower()
    {
        var (game, giant) = Fire(behold: true, Zone.Hand);

        Assert.Equal(6, game.State.Object(giant).Damage);
    }

    [Fact]
    public void AChosenDragonsPower()
    {
        var (game, giant) = Fire(behold: true, Zone.Battlefield);

        Assert.Equal(6, game.State.Object(giant).Damage);
    }

    [Fact]
    public void ThreeWithoutBeholding()
    {
        var (game, giant) = Fire(behold: false, Zone.Hand);

        Assert.Equal(3, game.State.Object(giant).Damage);
    }

    [Fact]
    public void ThreeWithNoDragon()
    {
        var (game, giant) = Fire(behold: true, null);

        Assert.Equal(3, game.State.Object(giant).Damage);
    }
}
