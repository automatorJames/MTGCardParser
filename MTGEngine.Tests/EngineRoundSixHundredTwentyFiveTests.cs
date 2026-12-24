using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and twenty-five (override batch 513): Evelyn, the Covetous - entering, the top card of each player's library
/// exiled with a collection counter; once each turn, a card from exile with a collection counter played, mana spent as any color.
/// </summary>
public sealed class EngineRoundSixHundredTwentyFiveTests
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
    public void EnteringCollectsEachTopCard()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var mine = Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 0, Zone.Library);
        var theirs = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1, Zone.Library);
        Put(game, Cards.Named("Evelyn, the Covetous"), 0);
        Settle(game);

        foreach (var id in new[] { mine, theirs })
        {
            Assert.Equal(Zone.Exile, game.State.Object(id).Zone);
            Assert.Equal(1, game.State.Object(id).CountersOf("collection"));
        }
    }

    [Fact]
    public void OnceEachTurnWithAnyMana()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var evelyn = Put(game, Cards.Named("Evelyn, the Covetous"), 0);
        Settle(game);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1, Zone.Exile);
        var grizzly = Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 1, Zone.Exile);
        var plain = Put(game, Creature("Elf", "{G}", 1, 1), 1, Zone.Exile);
        game.Emit(new CountersChanged(ogre, "collection", 1));
        game.Emit(new CountersChanged(grizzly, "collection", 1));
        // (Exiled by an ability P0 controlled.)
        foreach (var card in new[] { ogre, grizzly })
            game.Emit(new ExiledWith(new ExileLink(evelyn, game.State.Object(evelyn).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount, Controller: P0)));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == plain);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ogre), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (game.State.Object(ogre).Zone, game.State.Object(ogre).Controller));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == grizzly);
    }
}
