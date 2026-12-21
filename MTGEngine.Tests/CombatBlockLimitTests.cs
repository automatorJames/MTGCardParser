using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Mirri, Weatherlight Duelist: "whenever mirri attacks, each opponent can't block with more than one creature this combat".
/// </summary>
public sealed class CombatBlockLimitTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Combatant : IDecisionMaker
    {
        public ObjectId[] Attack = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    return new DecisionResponse(Objects: attackers.Candidates.Where(Attack.Contains).ToImmutableList());
                case ChooseBlockers blockers:
                {
                    // Every creature blocks, each a different attacker where it can.
                    var picked = new List<(ObjectId Blocker, ObjectId Attacker)>();
                    foreach (var group in blockers.LegalBlocks.GroupBy(x => x.Blocker))
                        picked.Add(group.FirstOrDefault(x => picked.All(p => p.Attacker != x.Attacker), group.First()));
                    return new DecisionResponse(Blocks: picked.ToImmutableList());
                }
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static int Blockers(Game game) =>
        game.State.ThisTurnEventList.OfType<BlockersDeclared>().SelectMany(x => x.Blocks).Select(x => x.Blocker).Distinct().Count();

    [Fact]
    public void Mirri_attacking_limits_the_defender_to_one_blocker_that_combat()
    {
        var us = new Combatant();
        var them = new Combatant();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, owner);
            game.Emit(new SummoningSicknessCleared(owner));
            return id;
        }
        var mirri = Put(Cards.Named("Mirri, Weatherlight Duelist"), P0);
        var cat = Put(Cards.Vanilla("Cat", "{1}{W}", 2, 2), P0);
        Put(Cards.Vanilla("Wall", "{1}{G}", 0, 5), P1);
        Put(Cards.Vanilla("Wall", "{1}{G}", 0, 5), P1);

        us.Attack = [mirri, cat];
        game.PlayTurn(P0);
        Assert.Equal(1, Blockers(game));

        // Without Mirri attacking, both block.
        game.PlayTurn(P1);
        us.Attack = [cat];
        game.PlayTurn(P0);
        Assert.Equal(2, Blockers(game));
    }
}
