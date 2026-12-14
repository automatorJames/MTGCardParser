using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and sixty-three: two object events the corpus uses had no trigger matcher, so those halves of the
/// triggers never fired: "is put into exile" (Syr Vondam's "dies or is put into exile", a permanent leaving the battlefield for exile)
/// and "enters attacking" (Arni Metalbrow's "attacks or enters attacking").
/// </summary>
public sealed class EngineRoundSevenHundredSixtyThreeTests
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

    [Fact]
    public void SyrVondamGrowsWhenAnotherCreatureOfYoursIsExiled()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var vondam = Put(game, Cards.Named("Syr Vondam, Sunstar Exemplar"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);
        var life = game.State.Player(P0).Life;

        game.MoveToZone(bear, Zone.Exile, P0);
        Settle(game);

        Assert.Equal(1, game.State.Object(vondam).CountersOf("+1/+1"));
        Assert.Equal(life + 1, game.State.Player(P0).Life);
    }

    [Fact]
    public void SyrVondamIgnoresAnOpponentsCreatureExiled()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var vondam = Put(game, Cards.Named("Syr Vondam, Sunstar Exemplar"), 0);
        var theirs = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        Settle(game);

        game.MoveToZone(theirs, Zone.Exile, P1);
        Settle(game);

        Assert.Equal(0, game.State.Object(vondam).CountersOf("+1/+1"));
    }

    [Fact]
    public void ABigSyrVondamExiledDestroysANonlandPermanent()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var vondam = Put(game, Cards.Named("Syr Vondam, Sunstar Exemplar"), 0);
        game.Emit(new CountersChanged(vondam, "+1/+1", 2));
        var totem = Put(game, new CardDefinition("Totem", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 1);
        Settle(game);

        game.MoveToZone(vondam, Zone.Exile, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(totem).Zone);
    }

    [Fact]
    public void ArniMetalbrowTriggersOnACreatureEnteringAttacking()
    {
        var game = Started(new EagerAgent(yesNo: _ => false), new PassiveAgent());
        var arni = Put(game, Cards.Named("Arni Metalbrow"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);

        game.Emit(new EnteredAttacking(bear));
        game.CheckStateAndTriggers();

        Assert.Contains(game.Log.OfType<Triggered>(), x => x.Item.Source == arni);
    }
}
