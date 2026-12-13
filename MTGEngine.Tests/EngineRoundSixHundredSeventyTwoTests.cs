using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-two (override batch 559): Uldaros Theorix - if cast, exile up to one card of each nonland card type
/// from your graveyard, copy them, and cast copies with total mana value 6 or less free.
/// </summary>
public sealed class EngineRoundSixHundredSeventyTwoTests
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

    // Targets the cards it prefers first; takes every card it may choose; aims spells at the other player.
    sealed class Prefers(PlayerId me, Func<IReadOnlyList<ObjectId>> order) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets { Prompt: "Choose cards" } t:
                    return DecisionResponse.Of(t.Candidates.Take(t.Max));
                case ChooseTargets t when t.Candidates.Any(x => x.IsPlayer):
                    return DecisionResponse.Of(t.Candidates.Where(x => x.IsPlayer && x.Player != me).Take(1));
                case ChooseTargets t:
                    var ranked = order().Select(TargetRef.Of).Where(t.Candidates.Contains).ToList();
                    return DecisionResponse.Of(ranked.Take(Math.Max(1, t.Max)));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, ObjectId Divination, ObjectId Bear, ObjectId Axe, ObjectId Uldaros) Ready(bool axeFirst)
    {
        List<ObjectId> order = [];
        var game = Started(new Prefers(P0, () => order), new PassiveAgent());
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var uldaros = Put(game, Cards.Named("Uldaros Theorix"), 0, Zone.Hand);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        var axe = Put(game, Cards.Named("Lava Axe"), 0, Zone.Graveyard);
        order.AddRange(axeFirst ? [axe, bear, divination] : [divination, bear, axe]);
        Settle(game);
        return (game, divination, bear, axe, uldaros);
    }

    static void CastIt(Game game, ObjectId spell)
    {
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static int BearTokens(Game game) => game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name == "Bear");

    [Fact]
    public void CopiesWithinTheTotalAreCast()
    {
        var (game, divination, bear, axe, uldaros) = Ready(axeFirst: false);
        var hand = game.State.Player(P0).Hand.Count;

        CastIt(game, uldaros);

        Assert.Equal(Zone.Exile, game.State.Object(divination).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(axe).Zone);
        Assert.Equal(1, BearTokens(game));
        Assert.Equal(hand - 1 + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void NotMoreThanTheTotal()
    {
        var (game, _, _, axe, uldaros) = Ready(axeFirst: true);
        var life = game.State.Player(P1).Life;

        CastIt(game, uldaros);

        Assert.Equal(Zone.Exile, game.State.Object(axe).Zone);
        var axeCast = game.State.Player(P1).Life == life - 5;
        Assert.True(axeCast ^ BearTokens(game) == 1);
    }

    [Fact]
    public void NotIfItWasntCast()
    {
        var (game, divination, bear, _, _) = Ready(axeFirst: false);

        Put(game, Cards.Named("Uldaros Theorix"), 0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(divination).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
