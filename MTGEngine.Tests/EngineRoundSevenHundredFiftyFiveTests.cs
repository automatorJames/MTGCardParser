using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-five: "the amount of mana spent to cast that spell" once the spell has left the stack (countered
/// in response, before the trigger resolves) is what was spent as it last was there (GameState.LastOnStack), not a skipped effect.
/// </summary>
public sealed class EngineRoundSevenHundredFiftyFiveTests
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

    static (Game Game, ObjectId Wurm) Cast(bool counter)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var wurm = Put(game, Cards.Named("Aberrant Manawurm"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var spell = Put(game, new CardDefinition("Blast", ManaCost.Parse("{2}{R}"), [], ["Sorcery"], [], null, null, null, [], [], [Color.Red]), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == spell), P0);
        game.CheckStateAndTriggers();
        if (counter)
            game.Emit(new ZoneMoved(spell, Zone.Stack, Zone.Graveyard, P0));
        Settle(game);
        return (game, wurm);
    }

    [Fact]
    public void ItCountsAsItWasCast()
    {
        var (game, wurm) = Cast(counter: false);

        Assert.Equal((5, 5), Stats(game, wurm));
    }

    [Fact]
    public void ItCountsAfterTheSpellIsGone()
    {
        var (game, wurm) = Cast(counter: true);

        Assert.Equal((5, 5), Stats(game, wurm));
        Assert.DoesNotContain(game.Log.OfType<EffectSkipped>(), x => x.Kind == "LetVariable");
    }

    static (Game Game, ObjectId Goblin) Kicked(bool kick, bool counter)
    {
        var game = Started(new EagerAgent(yesNo: _ => kick), new PassiveAgent());
        var goblin = Put(game, Cards.Named("Bloodstone Goblin"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var burst = Put(game, Cards.Named("Burst Lightning"), 0, Zone.Hand);
        Put(game, Creature("Ox", "{1}{W}", 1, 1), 1);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == burst), P0);
        game.CheckStateAndTriggers();
        if (counter)
            game.Emit(new ZoneMoved(burst, Zone.Stack, Zone.Graveyard, P0));
        Settle(game);
        return (game, goblin);
    }

    [Fact]
    public void AKickedSpellCounteredWasStillKicked()
    {
        var (game, goblin) = Kicked(kick: true, counter: true);

        Assert.Equal((3, 3), Stats(game, goblin));
    }

    [Fact]
    public void AnUnkickedOneWasnt()
    {
        var (game, goblin) = Kicked(kick: false, counter: true);

        Assert.Equal((2, 2), Stats(game, goblin));
    }
}
