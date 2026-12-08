using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-seven: blocking Dragons as though it had reach, and a creature card leaving an
/// opponent's graveyard.
/// </summary>
public sealed class EngineRoundOneHundredSixtySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    /// <summary>Attacks with every creature it may; never blocks; records the blocks it was offered.</summary>
    sealed class CombatRecorder : IDecisionMaker
    {
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse(Blocks: []);
            }
        }
    }

    [Fact]
    public void DragonHunterBlocksDragonsAsThoughItHadReach()
    {
        // Shivan Dragon flies and is a Dragon; Wind Drake flies and isn't.
        var defender = new CombatRecorder();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new CombatRecorder(), defender, 0);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0);
        var drake = Put(game, Cards.Named("Wind Drake"), 0);
        var hunter = Put(game, Cards.Named("Dragon Hunter"), 1);

        game.PlayTurn(P0);

        Assert.Contains((hunter, dragon), defender.Legal ?? []);
        Assert.DoesNotContain((hunter, drake), defender.Legal ?? []);
    }

    [Theory]
    [InlineData("Gravedigger", 1, true)]
    [InlineData("Raise Dead", 1, false)]
    [InlineData("Gravedigger", 0, false)]
    public void ErebossTitanReturnsWhenACreatureCardLeavesAnOpponentsGraveyard(string leaving, int owner, bool returns)
    {
        var game = Started();
        var titan = Put(game, Cards.Named("Erebos's Titan"), 0, Zone.Graveyard);
        Put(game, Bear(), 0, Zone.Hand);
        var card = Put(game, Cards.Named(leaving), owner, Zone.Graveyard);

        game.Emit(new ZoneMoved(card, Zone.Graveyard, Zone.Exile, owner == 0 ? P0 : P1));
        Settle(game);

        Assert.Equal(returns ? Zone.Hand : Zone.Graveyard, Where(game, titan));
    }
}
