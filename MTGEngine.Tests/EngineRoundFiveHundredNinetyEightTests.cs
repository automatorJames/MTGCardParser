using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-eight (override batch 486): Valkmira, Protector's Shield - an opponent's spell or ability aimed at
/// you or another permanent you control is countered unless its controller pays {1}.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyEightTests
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

    sealed class Aim : IDecisionMaker
    {
        public TargetRef Target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(Target) => DecisionResponse.Of([Target]),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, ObjectId Bear, ObjectId Shock, ObjectId Theirs) Ready(Aim them, int mountains)
    {
        var game = Started(new PassiveAgent(), them);
        Put(game, Cards.Named("Reidane, God of the Worthy // Valkmira, Protector's Shield").Back, 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 5, "Bear"), 0);
        var theirs = Put(game, Creature("Ogre", "{2}{R}", 3, 5, "Ogre"), 1);
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), 1);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P1));
        return (game, bear, shock, theirs);
    }

    static void Shock(Game game, ObjectId shock)
    {
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
    }

    [Fact]
    public void WithoutTheOneItsCountered()
    {
        var them = new Aim();
        var (game, bear, shock, _) = Ready(them, 1);
        them.Target = TargetRef.Of(bear);
        Shock(game, shock);

        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.Equal(Zone.Graveyard, game.State.Object(shock).Zone);
    }

    [Fact]
    public void PayingTheOneLetsItThrough()
    {
        var them = new Aim();
        var (game, bear, shock, _) = Ready(them, 2);
        them.Target = TargetRef.Of(bear);
        Shock(game, shock);

        // Through, less the 1 Valkmira's other line prevents.
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Fact]
    public void AimingAtYouIsTaxedToo()
    {
        var them = new Aim { Target = TargetRef.Of(P0) };
        var (game, _, shock, _) = Ready(them, 1);
        Shock(game, shock);

        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void TheirOwnCreatureIsntProtected()
    {
        var them = new Aim();
        var (game, _, shock, theirs) = Ready(them, 1);
        them.Target = TargetRef.Of(theirs);
        Shock(game, shock);

        Assert.Equal(2, game.State.Object(theirs).Damage);
    }
}
