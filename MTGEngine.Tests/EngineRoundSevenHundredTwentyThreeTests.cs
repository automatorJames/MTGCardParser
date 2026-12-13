using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-three (override batch 609): Sorrow's Path and General Jarkeld - two blockers, or two blocked
/// attackers, trade their blocks if each could take the other's (SwapBlocks, Game.SwapBlocks).
/// </summary>
public sealed class EngineRoundSevenHundredTwentyThreeTests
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

    // You attack with an ogre and a troll; the opponent's wall blocks the ogre and its knight the troll.
    static (Game Game, ObjectId Ogre, ObjectId Troll, ObjectId Wall, ObjectId Knight) Combat(string card, Step step = Step.DeclareBlockers)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named(card), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0);
        var troll = Put(game, Creature("Troll", "{3}{G}", 4, 4, "Troll"), 0);
        var wall = Put(game, Creature("Wall", "{1}{W}", 0, 5, "Wall"), 1);
        var knight = Put(game, Creature("Knight", "{1}{W}", 2, 2, "Knight"), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [ogre, troll]));
        game.Emit(new StepBegan(step, P0));
        game.Emit(new BlockersDeclared(P1, [(wall, ogre), (knight, troll)]));
        return (game, ogre, troll, wall, knight);
    }

    static ActivateAbility Ability(Game game, string card) =>
        game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => game.State.Object(x.Source).Card.Name == card);

    [Fact]
    public void SorrowsPathSwapsTheBlockers()
    {
        var (game, ogre, troll, wall, knight) = Combat("Sorrow's Path");

        game.Take(Ability(game, "Sorrow's Path"), P0);
        Settle(game);

        Assert.True(game.State.Object(wall).Blocks(troll));
        Assert.False(game.State.Object(wall).Blocks(ogre));
        Assert.True(game.State.Object(knight).Blocks(ogre));
        // And it hurts you: 2 to you and each creature you control.
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void JarkeldSwapsWhatTheAttackersAreBlockedBy()
    {
        var (game, ogre, troll, wall, knight) = Combat("General Jarkeld");

        game.Take(Ability(game, "General Jarkeld"), P0);
        Settle(game);

        Assert.True(game.State.Object(wall).Blocks(troll));
        Assert.True(game.State.Object(knight).Blocks(ogre));
        Assert.False(game.State.Object(knight).Blocks(troll));
    }

    [Fact]
    public void JarkeldOnlyDuringDeclareBlockers()
    {
        var (game, _, _, _, _) = Combat("General Jarkeld", Step.CombatDamage);

        Assert.Null(Ability(game, "General Jarkeld"));
    }
}
