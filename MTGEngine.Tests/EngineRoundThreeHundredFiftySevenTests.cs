using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and fifty-seven (override batch 246): Lazav, Dimir Mastermind - a copy of each creature card put into an
/// opponent's graveyard, keeping its name, legendary, with hexproof and the same ability (SameAbility), so it copies again.
/// </summary>
public sealed class EngineRoundThreeHundredFiftySevenTests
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

    const string Lazav = "Lazav, Dimir Mastermind";

    static (Game Game, ObjectId Lazav) Milled(bool yes, params string[] cards)
    {
        var game = Started(new EagerAgent(_ => yes));
        var lazav = Put(game, Cards.Named(Lazav), 0);
        foreach (var name in cards)
        {
            var card = Put(game, Cards.Named(name), 1, Zone.Hand);
            game.MoveToZone(card, Zone.Graveyard);
            Settle(game);
        }
        return (game, lazav);
    }

    [Fact]
    public void ItBecomesTheCreatureButStaysLazav()
    {
        var (game, lazav) = Milled(true, "Serra Angel");
        var obj = game.State.Object(lazav);
        var traits = Characteristics.Of(game.State, obj);

        Assert.True(Filters.HasName(obj, Lazav));
        Assert.Equal(4, traits.Power);
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Hexproof"));
        Assert.Contains("Legendary", traits.Supertypes);
    }

    [Fact]
    public void ItKeepsTheAbilityAndCopiesAgain()
    {
        var (game, lazav) = Milled(true, "Serra Angel", "Grizzly Bears");
        var obj = game.State.Object(lazav);
        var traits = Characteristics.Of(game.State, obj);

        Assert.True(Filters.HasName(obj, Lazav));
        Assert.Equal(2, traits.Power);
        Assert.False(traits.HasKeyword("Flying"));
    }

    [Fact]
    public void DecliningLeavesItAsItWas()
    {
        var (game, lazav) = Milled(false, "Serra Angel");
        var traits = Characteristics.Of(game.State, game.State.Object(lazav));

        Assert.False(traits.HasKeyword("Flying"));
        Assert.Equal(3, traits.Power);
    }
}
