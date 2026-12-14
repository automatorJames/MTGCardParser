using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-five (override batch 631): Ice Cauldron - {x}, {t}: exile a nonland card from your hand, castable
/// while exiled, a charge counter, and the activation's mana noted (NoteManaSpent, StackItem.SpentToActivate); {t}, remove the counter: that
/// mana again (AddNotedMana, a mana ability), spendable only to cast the card it last exiled (FromAmongCards LastExiledWithThis).
/// </summary>
public sealed class EngineRoundSevenHundredFortyFiveTests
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

    static CardDefinition Instant(string name, string cost) => new(name, ManaCost.Parse(cost), [], ["Instant"], [], null, null, null, [], [], [Color.Blue]);

    static (Game Game, ObjectId Cauldron, ObjectId Frost, ObjectId Other) Charged()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var cauldron = Put(game, Cards.Named("Ice Cauldron"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        var frost = Put(game, Instant("Frost", "{2}{U}"), 0, Zone.Hand);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == cauldron), P0);
        Settle(game);
        var other = Put(game, Instant("Other", "{U}{U}"), 0, Zone.Hand);
        Settle(game);
        return (game, cauldron, frost, other);
    }

    [Fact]
    public void ItExilesAndNotesTheManaSpent()
    {
        var (game, cauldron, frost, _) = Charged();

        Assert.Equal(Zone.Exile, game.State.Object(frost).Zone);
        Assert.Equal(1, game.State.Object(cauldron).CountersOf("charge"));
        Assert.Equal("Blue=2", game.State.Object(cauldron).Chosen(Game.NotedMana));
    }

    [Fact]
    public void NotAgainWhileItHasACharge()
    {
        var (game, cauldron, _, _) = Charged();
        game.Emit(new Untapped(cauldron));
        Put(game, Cards.Basic("Island"), 0);
        Settle(game);

        Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == cauldron);
    }

    [Fact]
    public void TheNotedManaCastsOnlyTheExiledCard()
    {
        var (game, cauldron, frost, other) = Charged();
        game.Emit(new Untapped(cauldron));
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == cauldron), P0);

        Assert.Equal(2, game.State.Player(P0).RestrictedList.Where(x => x.Color == Color.Blue).Sum(x => x.Amount));
        Assert.Equal(0, game.State.Object(cauldron).CountersOf("charge"));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == other);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == frost);

        Put(game, Cards.Basic("Island"), 0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == other);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == frost), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(frost).Zone);
    }
}
