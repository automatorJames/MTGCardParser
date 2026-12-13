using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and three (override batch 590): Osteomancer Adept - until end of turn, creature spells may be cast from your
/// graveyard by foraging in addition to their other costs (Permissions.AdditionalFor reads Forage), entering with a finality counter.
/// </summary>
public sealed class EngineRoundSevenHundredThreeTests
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

    static (Game Game, ObjectId Adept, ObjectId Bear, List<ObjectId> Fodder) Bones(int fodder, bool activate = true)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var adept = Put(game, Cards.Named("Osteomancer Adept"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Graveyard);
        var dust = Enumerable.Range(0, fodder).Select(i => Put(game, Cards.Basic("Swamp"), 0, Zone.Graveyard)).ToList();
        Settle(game);
        if (activate)
        {
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == adept), P0);
            Settle(game);
        }
        return (game, adept, bear, dust);
    }

    static CastSpell CastOf(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);

    [Fact]
    public void ForagingCastsTheBearWhichEntersWithFinality()
    {
        var (game, _, bear, dust) = Bones(fodder: 3);

        game.Take(CastOf(game, bear), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(1, game.State.Object(bear).Counters["finality"]);
        Assert.All(dust, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
    }

    [Fact]
    public void TooLittleToForageNoCast()
    {
        var (game, _, bear, _) = Bones(fodder: 2);

        Assert.Null(CastOf(game, bear));
    }

    [Fact]
    public void NotActivatedNoCast()
    {
        var (game, _, bear, _) = Bones(fodder: 3, activate: false);

        Assert.Null(CastOf(game, bear));
    }

    [Fact]
    public void ThePermissionEndsWithTheTurn()
    {
        var (game, _, bear, _) = Bones(fodder: 3);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));

        Assert.Null(CastOf(game, bear));
    }
}
