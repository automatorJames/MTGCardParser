using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-seven (override batch 316): Trinisphere - while it's untapped, each spell that would cost less
/// than three mana to cast costs three, the shortfall in generic mana.
/// </summary>
public sealed class EngineRoundFourHundredTwentySevenTests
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

    static ManaCost Cost(string spell, PlayerId caster, bool trinisphere = true, bool tapped = false)
    {
        var game = Started();
        if (trinisphere)
        {
            var sphere = Put(game, Cards.Named("Trinisphere"), 0);
            if (tapped)
                game.Emit(new Tapped(sphere));
        }
        var card = Put(game, Cards.Named(spell), caster.Value, Zone.Hand);
        Settle(game);
        var obj = game.State.Object(card);
        return game.CostToCast(obj, caster, obj.Card.ManaCost, null);
    }

    [Fact]
    public void ACheapSpellCostsThree()
    {
        var cost = Cost("Lightning Bolt", P0);

        Assert.Equal(3, cost.ManaValue);
        Assert.Equal(2, cost.Generic);
    }

    [Fact]
    public void AnOpponentsSpellToo()
    {
        Assert.Equal(3, Cost("Lightning Bolt", P1).ManaValue);
    }

    [Fact]
    public void NotWhileItsTapped()
    {
        Assert.Equal(1, Cost("Lightning Bolt", P0, tapped: true).ManaValue);
    }

    [Fact]
    public void NotWithoutIt()
    {
        Assert.Equal(1, Cost("Lightning Bolt", P0, trinisphere: false).ManaValue);
    }

    [Fact]
    public void ASpellCostingThreeOrMoreIsUnchanged()
    {
        Assert.Equal(6, Cost("Soulflayer", P0).ManaValue);
    }

    static bool Castable(int mountains)
    {
        var game = Started();
        Put(game, Cards.Named("Trinisphere"), 1);
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bolt);
    }

    [Fact]
    public void OneManaNoLongerCastsIt()
    {
        Assert.False(Castable(1));
        Assert.True(Castable(3));
    }
}
