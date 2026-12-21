using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// "Creatures attacking the last chosen player get +1/+0" (Beckoning Will-o'-Wisp) and "… have menace" (Triarch Stalker): the
/// player the card's "choose an opponent" picked at the beginning of combat. Thought Sponge: "enters with a number of +1/+1
/// counters on it equal to the greatest number of cards an opponent has drawn this turn". Temple of Khonshu: "enters tapped
/// unless you control a dimension".
/// </summary>
public sealed class StandingChosenPlayerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public readonly HashSet<ObjectId> Attackers = [];
        public ObjectId? Watch;
        public bool? WatchedMenace;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction:
                    return DecisionResponse.Pass;
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, Math.Min(1, targets.Max))));
                case ChooseAttackers attackers:
                    return new DecisionResponse(Attacks: (attackers.LegalAttacks ?? []).Where(x => Attackers.Contains(x.Attacker)).GroupBy(x => x.Attacker).Select(g => g.First()).ToImmutableList());
                case ChooseBlockers:
                    if (Watch is { } watched)
                        WatchedMenace = Characteristics.Of(state, state.Object(watched)).HasKeyword("Menace");
                    return new DecisionResponse(Blocks: []);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return DecisionResponse.Choose(0);
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Agent Us, Agent Them) Start()
    {
        var us = new Agent();
        var them = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, us, them);
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Fact]
    public void Creatures_attacking_the_chosen_player_get_plus_one()
    {
        var (game, us, _) = Start();
        Put(game, Cards.Named("Beckoning Will-o'-Wisp"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        us.Attackers.Add(bear);

        game.PlayTurn(P0);
        Assert.Equal(17, game.State.Player(P1).Life);
        // After combat it isn't attacking anyone: back to 2.
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Fact]
    public void Creatures_attacking_the_chosen_player_have_menace()
    {
        var (game, us, them) = Start();
        Put(game, Cards.Named("Triarch Stalker"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        // Two would-be blockers, so blocks are asked for at all.
        Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), P1);
        Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), P1);
        us.Attackers.Add(bear);
        them.Watch = bear;

        Assert.False(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Menace"));
        game.PlayTurn(P0);
        Assert.True(them.WatchedMenace);
    }

    [Fact]
    public void Thought_Sponge_counts_the_cards_the_opponent_drew_this_turn()
    {
        var (game, _, _) = Start();
        game.Draw(P1, 3);
        game.Draw(P0, 1);
        var sponge = Put(game, Cards.Named("Thought Sponge"), P0);

        Assert.Equal(3, game.State.Object(sponge).CountersOf("+1/+1"));
    }

    [Fact]
    public void Temple_of_Khonshu_enters_tapped_without_a_dimension()
    {
        var (game, _, _) = Start();
        var first = Put(game, Cards.Named("Temple of Khonshu"), P0);
        Assert.True(game.State.Object(first).Tapped);

        Put(game, Cards.Vanilla("Portal", "{2}", 0, 1, "Dimension"), P0);
        var second = Put(game, Cards.Named("Temple of Khonshu"), P0);
        Assert.False(game.State.Object(second).Tapped);
    }
}
