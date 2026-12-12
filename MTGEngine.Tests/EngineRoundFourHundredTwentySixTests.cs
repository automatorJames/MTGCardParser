using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-six (override batch 315): Hollow Warrior - attacking or blocking costs tapping another untapped
/// creature you control that isn't in combat.
/// </summary>
public sealed class EngineRoundFourHundredTwentySixTests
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

    sealed class Raid : IDecisionMaker
    {
        public bool Pay;
        public ImmutableList<ObjectId> Attack = [];
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Block = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
                ChooseBlockers blockers => new DecisionResponse(Blocks: [.. blockers.LegalBlocks.Where(Block.Contains)]),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: Pay),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Bear) Attack(bool pay, bool bear = true, bool bearAttacks = false)
    {
        var raid = new Raid { Pay = pay };
        var game = Started(raid, raid);
        var warrior = Put(game, Cards.Named("Hollow Warrior"), 0);
        var helper = bear ? Put(game, Creature("Bear", "{1}{G}", 2, 2), 0) : default;
        raid.Attack = bearAttacks ? [warrior, helper] : [warrior];
        Settle(game);
        game.PlayTurn(P0);
        return (game, helper);
    }

    [Fact]
    public void TappingAnotherCreatureLetsItAttack()
    {
        var (game, bear) = Attack(pay: true);

        Assert.Equal(16, game.State.Player(P1).Life);
        Assert.Contains(game.Log.OfType<Tapped>(), x => x.Object == bear);
    }

    [Fact]
    public void NotPayingKeepsItHome()
    {
        var (game, _) = Attack(pay: false);

        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void NotWithoutAnotherCreature()
    {
        var (game, _) = Attack(pay: true, bear: false);

        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void AnAttackingCreatureCantPayForIt()
    {
        var (game, _) = Attack(pay: true, bearAttacks: true);

        // Only the bear's 2.
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    static int Blocked(bool pay)
    {
        var raid = new Raid { Pay = pay };
        var game = Started(raid, raid);
        var warrior = Put(game, Cards.Named("Hollow Warrior"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        raid.Attack = [ogre];
        raid.Block = [(warrior, ogre)];
        Settle(game);
        game.PlayTurn(P1);
        return game.State.Player(P0).Life;
    }

    [Fact]
    public void TappingAnotherCreatureLetsItBlock()
    {
        Assert.Equal(20, Blocked(pay: true));
    }

    [Fact]
    public void NotPayingLetsTheAttackerThrough()
    {
        Assert.Equal(17, Blocked(pay: false));
    }
}
