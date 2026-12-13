using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and seventy-five (override batch 463): choosing the blocks (engine: ChooseBlocks, a player other than the
/// defender declaring the blocks) - Odric, Master Tactician's attack trigger, Melee, and Invasion Plans' static.
/// </summary>
public sealed class EngineRoundFiveHundredSeventyFiveTests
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
        public ImmutableList<ObjectId> Attack = [];
        public Func<ChooseBlockers, DecisionResponse> Block = _ => new DecisionResponse(Blocks: []);
        public int AskedToBlock;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
            ChooseBlockers blockers => Asked(blockers),
            YesNo => new DecisionResponse(Yes: false),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };

        DecisionResponse Asked(ChooseBlockers blockers)
        {
            AskedToBlock++;
            return Block(blockers);
        }
    }

    static (Player You, Player Them, ObjectId Odric, ObjectId Wall) Odric(int others)
    {
        var you = new Player();
        var them = new Player();
        var game = Started(you, them);
        var odric = Put(game, Cards.Named("Odric, Master Tactician"), 0);
        var attackers = Enumerable.Range(0, others).Select(i => Put(game, Creature($"Bear {i}", "{1}{G}", 2, 2, "Bear"), 0)).ToList();
        you.Attack = [odric, .. attackers];
        var wall = Put(game, Creature("Wall", "{1}{W}", 0, 8, "Wall"), 1);
        them.Block = _ => new DecisionResponse(Blocks: [(wall, odric)]);
        Settle(game);
        game.PlayTurn(P0);
        Last = game;
        return (you, them, odric, wall);
    }

    static Game Last;

    [Fact]
    public void OdricAndThreeMoreChooseTheBlocks()
    {
        var (you, them, _, _) = Odric(3);

        Assert.Equal(1, you.AskedToBlock);
        Assert.Equal(0, them.AskedToBlock);
        Assert.Equal(20 - 3 - 2 * 3, Last.State.Player(P1).Life);
    }

    [Fact]
    public void WithTwoMoreTheyChoose()
    {
        var (you, them, _, _) = Odric(2);

        Assert.Equal(0, you.AskedToBlock);
        Assert.Equal(1, them.AskedToBlock);
        Assert.Equal(20 - 2 * 2, Last.State.Player(P1).Life);
    }

    [Fact]
    public void UnderInvasionPlansTheAttackerChooses()
    {
        var you = new Player();
        var them = new Player();
        var game = Started(you, them);
        Put(game, Cards.Named("Invasion Plans"), 1);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        you.Attack = [bear];
        Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        Settle(game);
        game.PlayTurn(P0);

        Assert.Equal(1, you.AskedToBlock);
        Assert.Equal(0, them.AskedToBlock);
    }

    [Fact]
    public void MeleeLetsYouChooseThisTurn()
    {
        var you = new Player();
        var them = new Player();
        var game = Started(you, them);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        you.Attack = [bear];
        Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        Settle(game);
        // As Melee resolves in the coming turn's combat.
        game.Emit(new BlockChooserSet(new BlockChoice(P0, game.State.Turn + 1)));
        var melee = Cards.Named("Melee");
        Assert.Contains(melee.Abilities, x => x is SpellAbility { Effect: ChooseBlocks { Chooser: PlayerSelector { Kind: PlayerKind.You } } });
        game.PlayTurn(P0);

        Assert.Equal(1, you.AskedToBlock);
        Assert.Equal(0, them.AskedToBlock);
    }
}
