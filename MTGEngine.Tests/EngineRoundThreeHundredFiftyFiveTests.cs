using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and fifty-five (override batch 244): Liliana, Heretical Healer - her flip on another nontoken
/// creature's death (the opaque step was her own name), and Liliana, Defiant Necromancer's -8 emblem returning the dead.
/// </summary>
public sealed class EngineRoundThreeHundredFiftyFiveTests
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

    const string Liliana = "Liliana, Heretical Healer // Liliana, Defiant Necromancer";

    [Fact]
    public void AnotherNontokenCreatureDyingFlipsHerAndMakesAZombie()
    {
        var game = Started();
        var liliana = Put(game, Cards.Named(Liliana), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);

        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);

        var now = game.State.Object(liliana);
        Assert.Equal(Zone.Battlefield, now.Zone);
        Assert.True(now.Transformed);
        Assert.Equal("Liliana, Defiant Necromancer", now.Card.Name);
        Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Zombie"));
    }

    [Fact]
    public void ATokenDyingDoesNothing()
    {
        var game = Started();
        var liliana = Put(game, Cards.Named(Liliana), 0);
        var token = Put(game, Creature("Spirit", "{0}", 1, 1) with { IsToken = true }, 0);

        game.MoveToZone(token, Zone.Graveyard);
        Settle(game);

        Assert.False(game.State.Object(liliana).Transformed);
    }

    [Fact]
    public void TheEmblemReturnsTheDeadAtTheNextEndStep()
    {
        var game = Started();
        var liliana = Put(game, Cards.Named(Liliana), 0);
        game.Emit(new Transformed(liliana));
        game.Emit(new CountersChanged(liliana, "loyalty", 8 - game.State.Object(liliana).CountersOf("loyalty"), P0));
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        var minus = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == liliana).OrderBy(a => a.Index).Last();
        game.Take(minus, P0);
        Settle(game);

        game.MoveToZone(ogre, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Settle(game);

        var back = game.State.Battlefield.SingleOrDefault(x => x.Card.Name == "Ogre");
        Assert.NotNull(back);
        Assert.Equal(P0, back.Controller);
    }
}
