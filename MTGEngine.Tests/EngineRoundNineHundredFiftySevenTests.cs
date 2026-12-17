using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-seven, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredFiftySevenTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void The_bot_names_the_creature_type_it_has_most_of()
    {
        // Distant Melody named Zombie with ten Elves out, and drew nothing.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new HeuristicAgent(1), new HeuristicAgent(2), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Llanowar Elves"), P0);
        Put(game, Cards.Named("Hill Giant"), P0);
        var options = new[] { "Zombie", "Giant", "Elf", "Angel" };
        Assert.Equal(2, HeuristicAgent.MostOwnType(game.State, P0, options));
    }

    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static (Game Game, Agent Me) Started()
    {
        var me = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, me);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Wedding_announcement_draws_only_after_two_attackers(int attackers, bool draws)
    {
        var (game, _) = Started();
        var announcement = Put(game, Cards.Named("Wedding Announcement // Wedding Festivity"), P0);
        var bears = Enumerable.Range(0, attackers).Select(_ => Put(game, Cards.Named("Hill Giant"), P0)).ToList();
        game.Emit(new AttackersDeclared(P0, [.. bears]));
        var hand = game.State.Player(P0).Hand.Count;
        var creatures = game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsCreature || x.IsToken);
        game.Emit(new StepBegan(Step.End, P0));
        game.ResolveStack();
        Assert.Equal(draws ? hand + 1 : hand, game.State.Player(P0).Hand.Count);
        Assert.Equal(draws ? 0 : 1, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
        Assert.Equal(1, game.State.Object(announcement)!.CountersOf("invitation"));
    }

    [Fact]
    public void Auto_pay_leaves_castle_embereth_untapped_with_mountains_to_spare()
    {
        var (game, _) = Started();
        // The castle the oldest land, as it was in the game (it entered tapped, and untapped since).
        var castle = Put(game, Cards.Named("Castle Embereth"), P0);
        game.Emit(new Untapped(castle));
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        Assert.False(game.State.Object(castle)!.Tapped);
        var mage = Put(game, Cards.Named("Soul-Scar Mage"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mage), P0);
        Assert.False(game.State.Object(castle)!.Tapped);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Tapped));
    }

    [Fact]
    public void Robbers_permission_isnt_asked_as_a_yes_or_no()
    {
        var (game, me) = Started();
        var robber = Put(game, Cards.Named("Robber of the Rich"), P0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Hill Giant"), P1, Zone.Hand);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [robber]));
        game.ResolveStack();
        Assert.DoesNotContain(me.Seen, x => x is YesNo);
        Assert.Contains(game.State.Objects.Values, x => x.Zone == Zone.Exile && x.Owner == P1);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Haste_is_bought_only_for_a_creature_that_could_attack(bool fresh, bool pointless)
    {
        var (game, _) = Started();
        var artist = Put(game, Cards.Named("Spontaneous Artist"), P0);
        game.Emit(new EnergyChanged(P0, 2));
        if (!fresh)
            game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var haste = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == artist);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, haste));
    }
}
