using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-four (override batch 640): Camouflage - this turn, instead of declaring blockers, the defender
/// divides any number of their creatures into as many piles as there are attackers; the piles go to different attackers at random and
/// each creature in a pile blocks its attacker if it can (BlockByRandomPiles: a BlockChoice "RandomPiles", Game.PileBlocks).
/// </summary>
public sealed class EngineRoundSevenHundredFiftyFourTests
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

    sealed class Side : IDecisionMaker
    {
        public ObjectId? Spell;
        public ImmutableList<ObjectId> Attack = [];
        public bool AskedToBlock;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAction act when Spell is { } spell && act.Options.FindIndex(x => x is CastSpell c && c.Card == spell) is var cast and >= 0 => new DecisionResponse(cast),
                ChooseAction act => new DecisionResponse(Math.Max(0, act.Options.FindIndex(x => x is PassPriority))),
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
                ChooseBlockers => Asked(),
                // Every creature into the first pile.
                ChooseTargets targets when targets.Prompt.StartsWith("Divide your creatures") => DecisionResponse.Of(targets.Candidates),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                _ => new DecisionResponse(),
            };

        DecisionResponse Asked()
        {
            AskedToBlock = true;
            return new DecisionResponse(Blocks: []);
        }
    }

    static (Game Game, Side Defender, ImmutableList<ObjectId> Attackers, ObjectId Ox, ObjectId Boar) Attack(bool camouflage, int attackers = 1, bool flying = false)
    {
        var attacking = new Side();
        var defending = new Side();
        var game = Started(attacking, defending);
        var spell = Put(game, Cards.Named("Camouflage"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0);
        var list = Enumerable.Range(0, attackers).Select(i => Put(game, flying
            ? new CardDefinition("Hawk", ManaCost.Parse("{1}{W}"), [], ["Creature"], [], 2, 2, null, [], ["Flying"], [Color.White])
            : Creature("Bear", "{1}{G}", 2, 2), 0)).ToImmutableList();
        var ox = Put(game, Creature("Ox", "{1}{W}", 1, 4), 1);
        var boar = Put(game, Creature("Boar", "{1}{G}", 1, 4), 1);
        attacking.Attack = list;
        attacking.Spell = camouflage ? spell : null;
        Settle(game);
        game.PlayTurn(P0);
        return (game, defending, list, ox, boar);
    }

    [Fact]
    public void ThePileBlocksItsAttacker()
    {
        var (game, defender, attackers, ox, boar) = Attack(camouflage: true);

        Assert.False(defender.AskedToBlock);
        var blocks = game.Log.OfType<BlockersDeclared>().Single().Blocks;
        Assert.Contains((ox, attackers[0]), blocks);
        Assert.Contains((boar, attackers[0]), blocks);
    }

    [Fact]
    public void WithTwoAttackersThePileGoesToOneAtRandom()
    {
        var (game, _, attackers, ox, boar) = Attack(camouflage: true, attackers: 2);

        var blocks = game.Log.OfType<BlockersDeclared>().Single().Blocks;
        Assert.Equal(2, blocks.Count);
        Assert.Single(blocks.Select(x => x.Attacker).Distinct());
        Assert.Contains(blocks[0].Attacker, attackers);
    }

    [Fact]
    public void OnlyWhereItCouldBlock()
    {
        var (game, _, _, _, _) = Attack(camouflage: true, flying: true);

        Assert.Empty(game.Log.OfType<BlockersDeclared>().Single().Blocks);
    }

    [Fact]
    public void WithoutItTheDefenderDeclares()
    {
        var (game, defender, _, _, _) = Attack(camouflage: false);

        Assert.True(defender.AskedToBlock);
        Assert.Empty(game.Log.OfType<BlockersDeclared>().Single().Blocks);
    }
}
