using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// One-off lines written in the shapes of working cards (override 982): Zedruu's count of permanents you own that an opponent
/// controls, Face of Divinity's keywords while another aura is on the creature, Primeval Spawn's exile when it enters uncast, and
/// Nyla's end-step return of a card it exiled while you control no clues.
/// </summary>
public sealed class OnsetWrittenStaticsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(bool yes = true, int seed = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(yes), new PassiveAgent(), seed);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;


    [Fact]
    public void Zedruu_gains_and_draws_for_each_permanent_you_own_that_an_opponent_controls()
    {
        var game = Started();
        Put(game, Cards.Named("Zedruu the Greathearted"), 0);
        var given = Put(game, Cards.Named("Grizzly Bears"), 0);
        game.Emit(new ControlChanged(given, P1));
        Put(game, Cards.Named("Grizzly Bears"), 1);
        var (life, hand) = (game.State.Player(P0).Life, game.State.Player(P0).Hand.Count);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(life + 1, game.State.Player(P0).Life);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Face_of_divinity_grants_first_strike_and_lifelink_only_with_another_aura_attached()
    {
        var game = Started();
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        var face = Put(game, Cards.Named("Face of Divinity"), 0);
        game.Emit(new Attached(face, bears));

        var alone = Characteristics.Of(game.State, game.State.Object(bears));
        Assert.Equal((4, 4), (alone.Power, alone.Toughness));
        Assert.False(alone.HasKeyword("FirstStrike"));
        Assert.False(alone.HasKeyword("Lifelink"));

        var strength = Put(game, Cards.Named("Holy Strength"), 0);
        game.Emit(new Attached(strength, bears));

        var paired = Characteristics.Of(game.State, game.State.Object(bears));
        Assert.True(paired.HasKeyword("FirstStrike"));
        Assert.True(paired.HasKeyword("Lifelink"));
    }

    [Fact]
    public void Primeval_spawn_put_onto_the_battlefield_without_being_cast_is_exiled()
    {
        var game = Started();
        var spawn = Put(game, Cards.Named("Primeval Spawn"), 0);
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, spawn));
    }

    [Fact]
    public void Primeval_spawn_cast_with_mana_enters()
    {
        var game = Started();
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest", "Forest", "Forest", "Forest", "Forest", "Forest" })
            Put(game, Cards.Basic(land), 0);
        var spawn = Put(game, Cards.Named("Primeval Spawn"), 0, Zone.Hand);

        Cast(game, spawn);

        Assert.Equal(Zone.Battlefield, Where(game, spawn));
    }

    [Fact]
    public void Nyla_returns_the_card_it_exiled_once_you_control_no_clues()
    {
        var game = Started();
        Lands(game, "Swamp", 5);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var nyla = Put(game, Cards.Named("Nyla, Shirshu Sleuth"), 0, Zone.Hand);
        Cast(game, nyla);
        Assert.Equal(Zone.Exile, Where(game, bears));
        var clues = game.State.Battlefield.Where(x => x.IsToken && x.Card.Subtypes.Contains("Clue")).Select(x => x.Id).ToList();
        Assert.Equal(2, clues.Count);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, bears));

        foreach (var clue in clues)
            game.MoveToZone(clue, Zone.Graveyard, P0);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Hand, Where(game, bears));
    }
}
