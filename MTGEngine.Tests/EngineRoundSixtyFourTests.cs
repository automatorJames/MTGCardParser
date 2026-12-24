using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-fourth engine round: a creature blocking more than one attacker.</summary>
public sealed class EngineRoundSixtyFourTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>Blocks every attacker it legally can with every blocker, and otherwise does nothing.</summary>
    sealed class BlockEverythingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseBlockers blockers => new DecisionResponse(Blocks: blockers.LegalBlocks),
                ChooseAction => DecisionResponse.Pass,
                // How its damage is divided: lethal to one before the next, as suggested.
                ChooseNumber { Suggested: { } even } => new DecisionResponse(Number: even),
                _ => new DecisionResponse(),
            };
    }

    sealed class AttackOnlyAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAction => DecisionResponse.Pass,
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void AvatarOfHopeBlocksAnyNumberOfCreaturesAndAnOrdinaryCreatureOnlyOne()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new AttackOnlyAgent(), new BlockEverythingAgent(), 0);
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var second = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0);
        var third = Put(game, Cards.Vanilla("Third Bear", "{1}{G}", 2, 2), 0);
        var avatar = Put(game, Cards.Named("Avatar of Hope"), 1);
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 1);

        game.PlayTurn(new PlayerId(0));

        // "This creature can block any number of creatures": the avatar takes every attacker the wall doesn't; the wall blocks only one.
        var blocks = Assert.Single(game.Log.OfType<BlockersDeclared>()).Blocks;
        Assert.Single(blocks, x => x.Blocker == wall);
        Assert.Equal(3, blocks.Count(x => x.Blocker == avatar));
        Assert.Equal(20, game.P1().Life);
        // Three 2/2 attackers into a 4/9 and a 0/4: the two the avatar blocked die to its 4 damage assigned in order; nothing reaches the player.
        Assert.Equal(2, new[] { first, second, third }.Count(id => game.State.Object(id).Zone == Zone.Graveyard));
    }

    [Fact]
    public void AnuridSwarmsnapperBlocksAnAdditionalCreatureThisTurn()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new AttackOnlyAgent(), new BlockEverythingAgent(), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Vanilla("Third Bear", "{1}{G}", 2, 2), 0);
        var snapper = Put(game, Cards.Named("Anurid Swarmsnapper"), 1);

        // Without the ability: one block. With "{1}{G}: this creature can block an additional creature this turn": two.
        game.PlayTurn(new PlayerId(0));
        Assert.Single(Assert.Single(game.Log.OfType<BlockersDeclared>()).Blocks);

        game.PlayTurn(new PlayerId(1));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 1);
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(0)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        game.Take(Assert.Single(game.LegalActions(new PlayerId(1)).OfType<ActivateAbility>(), x => x.Source == snapper), new PlayerId(1));
        game.ResolveStack();
        Assert.True(Characteristics.Of(game.State, game.State.Object(snapper)).Cant("BlockAdditional"));
    }
}
