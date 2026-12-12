using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty-seven (override batch 336): Wolverine, Fierce Fighter - damage dealt to him heals the damage he
/// already had; simultaneous combat damage counts together.
/// </summary>
public sealed class EngineRoundFourHundredFortySevenTests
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

    sealed class Player : IDecisionMaker
    {
        public ObjectId Target;
        public ImmutableList<ObjectId> Attack = [];
        public Func<ChooseBlockers, DecisionResponse> Block = _ => new DecisionResponse(Blocks: []);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Target)) => DecisionResponse.Of([TargetRef.Of(Target)]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
            ChooseBlockers blockers => Block(blockers),
            YesNo => new DecisionResponse(Yes: false),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Fact]
    public void TwoBoltsLeaveHimWithThree()
    {
        var you = new Player();
        var game = Started(you, new Player());
        var wolverine = Put(game, Cards.Named("Wolverine, Fierce Fighter"), 0);
        you.Target = wolverine;
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);

        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));
        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));

        Assert.Equal(Zone.Battlefield, game.State.Object(wolverine).Zone);
        Assert.Equal(3, game.State.Object(wolverine).Damage);
    }

    [Fact]
    public void TwoBlockersDamageHimTogether()
    {
        var you = new Player();
        var them = new Player();
        var game = Started(you, them);
        var wolverine = Put(game, Cards.Named("Wolverine, Fierce Fighter"), 0);
        you.Attack = [wolverine];
        var a = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        var b = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        them.Block = _ => new DecisionResponse(Blocks: [(a, wolverine), (b, wolverine)]);
        Settle(game);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, game.State.Object(wolverine).Zone);
    }
}
