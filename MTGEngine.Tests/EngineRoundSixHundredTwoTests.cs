using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and two (override batch 490): Phoenix, Warden of Fire's chapter III returns creature cards and itself front face
/// up; Forgotten Cellar's unlock lets you cast spells from your graveyard this turn, exiling cards bound there instead.
/// </summary>
public sealed class EngineRoundSixHundredTwoTests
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
    public void FlamesOfRebirthReturnsACreatureAndTurnsBack()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var phoenix = Put(game, Cards.Named("Joshua, Phoenix's Dominant // Phoenix, Warden of Fire"), 0);
        Settle(game);
        game.Transform(phoenix, toBack: true);
        game.Emit(new CountersChanged(phoenix, "lore", 2, P0));
        Settle(game);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Graveyard);
        game.Emit(new CountersChanged(phoenix, "lore", 1, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(phoenix).Zone);
        Assert.False(game.State.Object(phoenix).Transformed);
    }

    static (Game Game, ObjectId Room, ObjectId Growth) Cellar()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var room = Put(game, Cards.Named("Walk-In Closet // Forgotten Cellar"), 0, Zone.Hand);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, room, growth);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    [Fact]
    public void TheCellarOpensTheGraveyard()
    {
        var (game, room, growth) = Cellar();
        Assert.False(CanCast(game, growth));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.True(CanCast(game, growth));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(growth).Zone);
    }

    [Fact]
    public void TheOtherDoorDoesnt()
    {
        var (game, room, growth) = Cellar();
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative != Game.BackFaceCast), P0);
        Settle(game);

        Assert.False(CanCast(game, growth));
    }
}
