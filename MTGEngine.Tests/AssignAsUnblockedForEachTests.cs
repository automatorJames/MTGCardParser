using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"As long as this creature is attacking, for each creature you control, you may have that creature assign its combat damage as though it weren't blocked" (Siege Behemoth): each creature's own choice, like Thorn Elemental's.</summary>
public sealed class AssignAsUnblockedForEachTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Answering(bool yes) : IDecisionMaker
    {
        readonly GreedyAgent _rest = new(attacks: true);
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo ? new DecisionResponse(Yes: yes) : _rest.Decide(state, decision);
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Theory]
    [InlineData(true, 13, true)]
    [InlineData(false, 20, false)]
    public void Siege_behemoth_may_assign_its_damage_as_though_unblocked(bool yes, int life, bool bearSurvives)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)),
            new Answering(yes), new GreedyAgent(attacks: false, blocks: true));
        Put(game, Cards.Named("Siege Behemoth"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);

        game.PlayTurn(P0);

        Assert.Equal(life, game.State.Player(P1).Life);
        Assert.Equal(bearSurvives ? Zone.Battlefield : Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
