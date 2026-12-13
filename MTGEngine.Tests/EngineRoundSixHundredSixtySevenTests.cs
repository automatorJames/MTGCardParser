using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-seven (override batch 555): Temporal Aperture - shuffle, reveal the top card, and you may play it without
/// paying its mana cost this turn for as long as it stays on top (a play permission for a card in a library is good only from its top).
/// </summary>
public sealed class EngineRoundSixHundredSixtySevenTests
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

    static (Game Game, ObjectId Card) Activated()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Island"), 0);
        var aperture = Put(game, Cards.Named("Temporal Aperture"), 0);
        foreach (var seeded in game.State.Player(P0).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P0);
        var card = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == aperture), P0);
        Settle(game);
        return (game, card);
    }

    [Fact]
    public void TheTopCardMayBeCastFree()
    {
        var (game, card) = Activated();

        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
    }

    [Fact]
    public void NotOnceItIsNoLongerOnTop()
    {
        var (game, card) = Activated();
        var other = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        if (game.State.Player(P0).Library[0] != other)
            game.MoveToZone(other, Zone.Library, P0, position: 0);
        Assert.Equal(other, game.State.Player(P0).Library[0]);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
    }
}
