using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighteen (override batch 207): what each player did this way. Garruk, Veiled Butcher
/// and Hollow Marauder count the cards a player discarded this way (a pooled "this way" selector keeps its zone owner);
/// Tam, the Possibility proliferates once per planeswalker type (<c>DistinctCount("PlaneswalkerTypes")</c>).
/// </summary>
public sealed class EngineRoundThreeHundredEighteenTests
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

    static void EmptyHand(Game game, PlayerId player)
    {
        foreach (var card in game.State.Player(player).Hand.ToList())
            game.MoveToZone(card, Zone.Library, player);
    }

    static CardDefinition Walker(string name, string subtype) =>
        new(name, ManaCost.Parse("{3}"), [], ["Planeswalker"], [subtype], null, null, 4, [], [], []);

    static int Loyalty(Game game, ObjectId id) => game.State.Object(id).CounterMap.GetValueOrDefault("loyalty");

    static void Garruk(Game game)
    {
        var garruk = Put(game, Cards.Named("Garruk, Veiled Butcher"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(a => a.Source == garruk), P0);
        Settle(game);
    }

    [Fact]
    public void GarrukDrawsWhenTheOpponentDiscardsLands()
    {
        var game = Started();
        EmptyHand(game, P1);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Creature("Squire", "{1}{W}", 1, 2, "Human"), 1, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;

        Garruk(game);

        Assert.Empty(game.State.Player(P1).Hand);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void GarrukDrawsNothingWhenTheOpponentDiscardsTwoNonlandCards()
    {
        var game = Started();
        EmptyHand(game, P1);
        Put(game, Creature("Squire", "{1}{W}", 1, 2, "Human"), 1, Zone.Hand);
        Put(game, Creature("Knight", "{2}{W}", 2, 2, "Human"), 1, Zone.Hand);
        // P0's own discards don't count for anyone: P0 only draws for the opponent.
        var hand = game.State.Player(P0).Hand.Count;

        Garruk(game);

        Assert.Empty(game.State.Player(P1).Hand);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void HollowMarauderDrawsUnlessTheOpponentDiscardsSomethingBig()
    {
        var game = Started();
        EmptyHand(game, P1);
        var small = Put(game, Creature("Squire", "{1}{W}", 1, 2, "Human"), 1, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;

        Put(game, Cards.Named("Hollow Marauder"), 0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(small).Zone);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void HollowMarauderDrawsNothingWhenTheOpponentDiscardsManaValueFour()
    {
        var game = Started();
        EmptyHand(game, P1);
        var big = Put(game, Creature("Giant", "{3}{W}", 4, 4, "Giant"), 1, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;

        Put(game, Cards.Named("Hollow Marauder"), 0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(big).Zone);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void TamProliferatesOncePerPlaneswalkerType(bool sameType, int gained)
    {
        var game = Started();
        var tam = Put(game, Cards.Named("Tam, the Possibility"), 0);
        var jace = Put(game, Walker("Test Jace", "Jace"), 0);
        var other = Put(game, Walker("Test Other", sameType ? "Jace" : "Chandra"), 0);
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 1));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == tam), P0);
        Settle(game);

        Assert.Equal(4 + gained, Loyalty(game, jace));
        Assert.Equal(4 + gained, Loyalty(game, other));
    }
}
