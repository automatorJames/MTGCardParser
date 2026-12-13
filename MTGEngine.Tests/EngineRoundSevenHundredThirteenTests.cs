using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirteen (override batch 599): Turtles Forever - search your library (there is no sideboard) for exactly
/// four legendary creature cards with different names; an opponent chooses two for your hand and the rest are shuffled in.
/// </summary>
public sealed class EngineRoundSevenHundredThirteenTests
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

    static CardDefinition Legend(string name) => Creature(name, "{2}{G}", 2, 2, "Turtle") with { Supertypes = ["Legendary"] };

    static Game Setup(params CardDefinition[] library)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Plains", "Plains", "Plains", "Plains" })
            Put(game, Cards.Basic(land), 0);
        foreach (var card in library)
            Put(game, card, 0, Zone.Library);
        var turtles = Put(game, Cards.Named("Turtles Forever"), 0, Zone.Hand);
        Settle(game);
        Cast(game, turtles);
        return game;
    }

    static List<string> Hand(Game game) => game.State.Player(P0).Hand.Select(id => game.State.Object(id).Card.Name).ToList();

    [Fact]
    public void TwoOfFourLegendsComeToHand()
    {
        var game = Setup(Legend("Leo"), Legend("Raph"), Legend("Donnie"), Legend("Mikey"), Legend("Splinter"), Creature("Foot Soldier", "{1}", 1, 1, "Ninja"));

        var hand = Hand(game).Where(n => n is "Leo" or "Raph" or "Donnie" or "Mikey" or "Splinter").ToList();
        Assert.Equal(2, hand.Count);
        Assert.Equal(2, hand.Distinct().Count());
        Assert.DoesNotContain("Foot Soldier", Hand(game));
    }

    [Fact]
    public void LegendsSharingANameCountOnce()
    {
        var game = Setup(Legend("Leo"), Legend("Leo"), Legend("Raph"), Creature("Foot Soldier", "{1}", 1, 1, "Ninja"));

        var hand = Hand(game).Where(n => n is "Leo" or "Raph").ToList();
        Assert.Equal(2, hand.Count);
        Assert.Equal(2, hand.Distinct().Count());
    }
}
