using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-one (override batch 558): Invoke Calamity - cast up to two instant and/or sorcery spells with total
/// mana value 6 or less from your graveyard and/or hand free, exiled instead of going to your graveyard; a total bound on chosen cards or
/// targets now keeps the picks within it (Filters.WithinTotal).
/// </summary>
public sealed class EngineRoundSixHundredSeventyOneTests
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

    // Picks the cards it is offered in the order it prefers; casts what it may; aims at the other player.
    sealed class Picks(PlayerId me, Func<IReadOnlyList<ObjectId>> order) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets { Prompt: "Choose cards" } t:
                    return DecisionResponse.Of(order().Select(TargetRef.Of).Where(t.Candidates.Contains).Take(t.Max));
                case ChooseTargets t:
                    return DecisionResponse.Of(t.Candidates.Where(x => x.IsPlayer && x.Player != me).Take(Math.Max(1, t.Min)));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static Game Ready(Func<IReadOnlyList<ObjectId>> order, out ObjectId calamity)
    {
        var game = Started(new Picks(P0, order), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        calamity = Put(game, Cards.Named("Invoke Calamity"), 0, Zone.Hand);
        return game;
    }

    static void CastIt(Game game, ObjectId spell)
    {
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    [Fact]
    public void TwoWithinTheTotalAreCastAndExiled()
    {
        List<ObjectId> order = [];
        var game = Ready(() => order, out var calamity);
        var fromGraveyard = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var fromHand = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        order.AddRange([fromGraveyard, fromHand]);
        var hand = game.State.Player(P0).Hand.Count;

        CastIt(game, calamity);

        Assert.Equal(Zone.Exile, game.State.Object(fromGraveyard).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(fromHand).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(calamity).Zone);
        // Both cast and left; each drew two.
        Assert.Equal(hand - 2 + 4, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void PicksOverTheTotalAreLeft()
    {
        List<ObjectId> order = [];
        var game = Ready(() => order, out var calamity);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var axe = Put(game, Cards.Named("Lava Axe"), 0, Zone.Hand);
        order.AddRange([divination, axe]);
        var life = game.State.Player(P1).Life;

        CastIt(game, calamity);

        Assert.Equal(Zone.Exile, game.State.Object(divination).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(axe).Zone);
        Assert.Equal(life, game.State.Player(P1).Life);
    }

    // Takes every target it is offered.
    sealed class TakesAll : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Take(t.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void MarchFromTheTombTargetsNoMoreThanTheTotal()
    {
        var game = Started(new TakesAll(), new PassiveAgent());
        Put(game, Cards.Basic("Swamp"), 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var march = Put(game, Cards.Named("March from the Tomb"), 0, Zone.Hand);
        var allies = Enumerable.Range(0, 3).Select(i => Put(game, new CardDefinition($"Ally{i}", ManaCost.Parse("{2}{W}"), [], ["Creature"], ["Ally"], 2, 2, null, [], [], [Color.White]), 0, Zone.Graveyard)).ToList();

        CastIt(game, march);

        Assert.Equal(2, allies.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
        Assert.Equal(1, allies.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
    }
}
