using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fifty-eight (override batch 347): Curse of Leeches - as Leeching Lurker transforms back into the curse,
/// it's attached to a player its controller chooses (Attached to a player).
/// </summary>
public sealed class EngineRoundFourHundredFiftyEightTests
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

    sealed class Curser : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Curse) Lurker()
    {
        var game = Started(new Curser(), new PassiveAgent());
        var curse = Put(game, Cards.Named("Curse of Leeches // Leeching Lurker"), 0);
        game.SetDayNight("Night");
        Settle(game);
        return (game, curse);
    }

    [Fact]
    public void NightMakesItALurker()
    {
        var (game, curse) = Lurker();

        Assert.True(game.State.Object(curse).Transformed);
        Assert.Equal(Zone.Battlefield, game.State.Object(curse).Zone);
        Assert.Null(game.State.Object(curse).AttachedToPlayer);
    }

    [Fact]
    public void DayAttachesTheCurseToAPlayer()
    {
        var (game, curse) = Lurker();

        game.SetDayNight("Day");
        Settle(game);

        Assert.False(game.State.Object(curse).Transformed);
        Assert.Equal(Zone.Battlefield, game.State.Object(curse).Zone);
        Assert.Equal(P1, game.State.Object(curse).AttachedToPlayer);
    }

    [Fact]
    public void TheCursedPlayerLeeches()
    {
        var (game, _) = Lurker();
        game.SetDayNight("Day");
        Settle(game);

        game.PlayTurn(P1);

        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(21, game.State.Player(P0).Life);
    }
}
