using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirteen (override batch 401): Atraxa, Grand Unifier - of the top ten cards revealed, a card of each card type
/// into your hand, the rest to the bottom in a random order.
/// </summary>
public sealed class EngineRoundFiveHundredThirteenTests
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
    public void ACardOfEachTypeTheRestToTheBottom()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Forest", "Plains", "Island", "Swamp", "Swamp", "Swamp", "Swamp" })
            Put(game, Cards.Basic(land), 0);
        var unrevealed = Put(game, Cards.Named("Pacifism"), 0, Zone.Library);
        var fillers = new List<ObjectId>();
        for (var i = 0; i < 5; i++)
            fillers.Add(Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library));
        var mountain = Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        var elk = Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 0, Zone.Library);
        var ox = Put(game, Creature("Ox", "{1}{W}", 2, 4, "Ox"), 0, Zone.Library);
        Settle(game);

        Cast(game, Put(game, Cards.Named("Atraxa, Grand Unifier"), 0, Zone.Hand));
        Settle(game);

        var hand = game.State.Player(P0).Hand;
        Assert.Contains(mountain, hand);
        Assert.Contains(bolt, hand);
        Assert.Contains(divination, hand);
        // One creature only, of the six revealed.
        Assert.Single(hand, x => game.State.Object(x).Card.IsCreature);
        var library = game.State.Player(P0).Library;
        Assert.Equal(unrevealed, library[0]);
        // The six left (five bears and a creature not taken) on the bottom.
        var left = fillers.Concat([elk, ox]).Where(x => !hand.Contains(x)).ToHashSet();
        Assert.Equal(6, left.Count);
        Assert.True(left.SetEquals(library.TakeLast(6)));
    }
}
