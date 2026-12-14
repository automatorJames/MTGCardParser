using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty (override batch 636): Raging River - as creatures attack, the defender splits their creatures
/// without flying into a left and a right pile (SeparateIntoPiles); for each attacker you choose one, and it can't be blocked except by
/// creatures with flying and those in that pile (CombatRestriction "except by", the pile pinned as it resolves: PinnedTargets in RuleNames).
/// </summary>
public sealed class EngineRoundSevenHundredFiftyTests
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

    sealed class River : IDecisionMaker
    {
        public ImmutableList<ObjectId> Attack = [];
        public int Pile;
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
                ChooseBlockers blockers => Record(blockers),
                // The left pile: the first grounded creature alone.
                ChooseTargets targets when targets.Prompt.StartsWith("Separate into piles") => DecisionResponse.Of(targets.Candidates.Take(1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseOne => new DecisionResponse(Pile),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };

        DecisionResponse Record(ChooseBlockers blockers)
        {
            Legal = [.. blockers.LegalBlocks];
            return new DecisionResponse(Blocks: []);
        }
    }

    static (River Defender, ObjectId Attacker, ObjectId Left, ObjectId Right, ObjectId Flyer) Attack(int pile, bool river = true)
    {
        var attacking = new River { Pile = pile };
        var defending = new River();
        var game = Started(attacking, defending);
        if (river)
            Put(game, Cards.Named("Raging River"), 0);
        var attacker = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var left = Put(game, Creature("Ox", "{1}{W}", 1, 3), 1);
        var right = Put(game, Creature("Boar", "{1}{G}", 1, 3), 1);
        var flyer = Put(game, new CardDefinition("Bird", ManaCost.Parse("{1}{W}"), [], ["Creature"], [], 1, 1, null, [], ["Flying"], [Color.White]), 1);
        attacking.Attack = [attacker];
        Settle(game);
        game.PlayTurn(P0);
        return (defending, attacker, left, right, flyer);
    }

    [Fact]
    public void OnlyTheChosenPileAndFlyersMayBlock()
    {
        var (defender, attacker, left, right, flyer) = Attack(pile: 0);

        Assert.Contains((left, attacker), defender.Legal);
        Assert.Contains((flyer, attacker), defender.Legal);
        Assert.DoesNotContain((right, attacker), defender.Legal);
    }

    [Fact]
    public void TheOtherPileChosen()
    {
        var (defender, attacker, left, right, flyer) = Attack(pile: 1);

        Assert.Contains((right, attacker), defender.Legal);
        Assert.Contains((flyer, attacker), defender.Legal);
        Assert.DoesNotContain((left, attacker), defender.Legal);
    }

    [Fact]
    public void WithoutTheRiverAnyMayBlock()
    {
        var (defender, attacker, left, right, flyer) = Attack(pile: 0, river: false);

        Assert.Contains((left, attacker), defender.Legal);
        Assert.Contains((right, attacker), defender.Legal);
        Assert.Contains((flyer, attacker), defender.Legal);
    }
}
