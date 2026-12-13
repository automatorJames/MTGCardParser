using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and twenty-two (override batch 510): Draugr Necromancer - you may cast spells from among cards in exile
/// your opponents own with ice counters on them, spending mana from snow sources as though it were mana of any color.
/// </summary>
public sealed class EngineRoundSixHundredTwentyTwoTests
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

    static bool Castable(bool snow, bool iced)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Draugr Necromancer"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, snow ? Cards.Named("Snow-Covered Swamp") : Cards.Basic("Swamp"), 0);
        var grizzly = Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 1, Zone.Exile);
        if (iced)
            game.Emit(new CountersChanged(grizzly, "ice", 1));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        if (game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == grizzly) is not { } cast)
            return false;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(P0, game.State.Object(grizzly).Controller);
        Assert.Equal(Zone.Battlefield, game.State.Object(grizzly).Zone);
        return true;
    }

    [Fact]
    public void SnowManaCastsTheirIcedCard() => Assert.True(Castable(snow: true, iced: true));

    [Fact]
    public void OtherManaIsNotGreen() => Assert.False(Castable(snow: false, iced: true));

    [Fact]
    public void WithoutIceNothing() => Assert.False(Castable(snow: true, iced: false));
}
