namespace MTGEngine.Tests;

/// <summary>Attacks on one of your opponents, attackers' total power, and cards that call themselves by a short name, read by the rules and not from overrides.</summary>
public sealed class ConditionReadingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>Says yes, and aims at the opponent where it can.</summary>
    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.Player == P1).Concat(targets.Candidates.Where(x => x.Player is null)).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, int owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        return id;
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

    static void Ready(Game game)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
    }

    static IEnumerable<ActivateAbility> Abilities(Game game, ObjectId source, string says) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source && x.Text.Contains(says, StringComparison.OrdinalIgnoreCase));

    static bool OnBattlefield(Game game, ObjectId id) => game.State.Object(id) is { Zone: Zone.Battlefield };

    static (int, int) Stats(Game game, ObjectId id) =>
        (Characteristics.Of(game.State, game.State.Object(id)).Power, Characteristics.Of(game.State, game.State.Object(id)).Toughness);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    [Fact]
    public void The_player_a_creature_attacks_loses_life()
    {
        var game = Start();
        Put(game, Cards.Named("Calculating Lich"), 0);
        Attack(game, Put(game, Cards.Named("Grizzly Bears"), 0), Put(game, Cards.Named("Grizzly Bears"), 0));
        Assert.Equal((20, 18), (game.State.Player(P0).Life, game.State.Player(P1).Life));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void A_creature_that_attacks_the_monarch_grows(bool attacksTheMonarch, int power)
    {
        var game = Start();
        Put(game, Cards.Named("M'Baku, Jabari Chieftain"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        game.Emit(new BecameMonarch(attacksTheMonarch ? P1 : P0));
        Attack(game, bear);
        Assert.Equal((power, power), Stats(game, bear));
    }

    /// <summary>"A creature other than Captain Marvel …, you gain life equal to its power": the creature's, not Captain Marvel's.</summary>
    [Fact]
    public void Its_power_is_the_exiled_creatures()
    {
        var game = Start();
        // (There from the start: entering, she would exile a creature herself.)
        var marvel = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(marvel, Cards.Named("Captain Marvel, Shooting Star"), P0, P0, Zone.Battlefield)));
        var life = game.State.Player(P0).Life;
        game.MoveToZone(Put(game, Cards.Named("Grizzly Bears"), 1), Zone.Exile, P1);
        Settle(game);
        Assert.Equal(life + 2, game.State.Player(P0).Life);
        game.MoveToZone(marvel, Zone.Exile, P0);
        Settle(game);
        Assert.Equal(life + 2, game.State.Player(P0).Life);
    }

    /// <summary>Total power: two creatures of three make six, one of them alone doesn't.</summary>
    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Attackers_power_is_added_up(int attackers, int drawn)
    {
        var game = Start();
        var wolves = Enumerable.Range(0, attackers).Select(i => Put(game, Cards.Named(i == 0 ? "Werewolf Pack Leader" : "Hill Giant"), 0)).ToArray();
        var hand = game.State.Player(P0).Hand.Count;
        Attack(game, wolves);
        Assert.Equal(hand + drawn, game.State.Player(P0).Hand.Count);
    }

    /// <summary>"Creatures that are enchanted": the ones with an aura on them, and no others.</summary>
    [Fact]
    public void Only_enchanted_creatures_grow()
    {
        var game = Start();
        var bare = Put(game, Cards.Named("Grizzly Bears"), 0);
        var enchanted = Put(game, Cards.Named("Grizzly Bears"), 0);
        var magemark = Put(game, Cards.Named("Guardian's Magemark"), 0);
        game.Emit(new Attached(magemark, enchanted));
        Assert.Equal(((2, 2), (3, 3)), (Stats(game, bare), Stats(game, enchanted)));
    }

    /// <summary>"Enchanted by auras you control": an opponent's aura doesn't do.</summary>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    public void Enchanted_by_your_own_aura(int auraOf, int power)
    {
        var game = Start();
        Put(game, Cards.Named("Archon of the Wild Rose"), 0);
        var bear = Put(game, Cards.Named("Hill Giant"), 0);
        var aura = Put(game, Cards.Named("Pacifism"), auraOf);
        game.Emit(new Attached(aura, bear));
        Assert.Equal(power, Stats(game, bear).Item1);
    }
}
