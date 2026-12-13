using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and seventy-eight (override batch 466): Rasputin Dreamweaver (engine: StartedTheTurnUntapped, and a static
/// CounterCap on itself read as counters are put) - a dream counter each upkeep it began untapped, never more than seven.
/// </summary>
public sealed class EngineRoundFiveHundredSeventyEightTests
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

    static (Game Game, ObjectId Rasputin) Dreaming(int spent, bool tapped)
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var rasputin = Put(game, Cards.Named("Rasputin Dreamweaver"), 0);
        Settle(game);
        if (spent > 0)
            game.Emit(new CountersChanged(rasputin, "dream", -spent, P0));
        if (tapped)
            game.Emit(new Tapped(rasputin));
        game.PlayTurn(P0);
        return (game, rasputin);
    }

    static int Dreams(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("dream") ?? 0;

    [Fact]
    public void EntersWithSeven()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var rasputin = Put(game, Cards.Named("Rasputin Dreamweaver"), 0);
        Settle(game);

        Assert.Equal(7, Dreams(game, rasputin));
    }

    [Fact]
    public void AnUntappedUpkeepDreamsOneMore()
    {
        var (game, rasputin) = Dreaming(spent: 2, tapped: false);

        Assert.Equal(6, Dreams(game, rasputin));
    }

    [Fact]
    public void NeverMoreThanSeven()
    {
        var (game, rasputin) = Dreaming(spent: 0, tapped: false);

        Assert.Equal(7, Dreams(game, rasputin));
        game.Emit(new CountersChanged(rasputin, "dream", 3, P0));
        Assert.Equal(7, Dreams(game, rasputin));
    }

    [Fact]
    public void TappedAsTheTurnBeganItDoesnt()
    {
        var (game, rasputin) = Dreaming(spent: 2, tapped: true);

        Assert.False(game.State.Object(rasputin).Tapped);
        Assert.Equal(5, Dreams(game, rasputin));
    }
}
