namespace MTGEngine.Tests;

/// <summary>Triggers on either of two events, of two permanents or of two kinds of spell, and on what happens to a source or a spell, read by the rules and not from overrides.</summary>
public sealed class EventReadingTests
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

    static void Cast(Game game, ObjectId card)
    {
        Ready(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
    }

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    /// <summary>"An equipment spell or a spell that targets a creature you control": a creature spell is neither.</summary>
    [Theory]
    [InlineData("Bonesplitter", 1)]
    [InlineData("Grizzly Bears", 0)]
    public void Either_kind_of_spell_and_no_other(string spell, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named("Danitha, Sword of Hope"), 0);
        var card = Put(game, Cards.Named(spell), 0, Zone.Hand);
        var hand = Hand(game);
        Cast(game, card);
        Assert.Equal(hand - 1 + drawn, Hand(game));
    }

    /// <summary>"When a player casts a spell or a creature attacks, exile Norin".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Either_event(bool attacks)
    {
        var game = Start();
        var norin = Put(game, Cards.Named("Norin the Wary"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var spell = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        Assert.True(OnBattlefield(game, norin));
        if (attacks)
            Attack(game, bear);
        else
            Cast(game, spell);
        Assert.False(OnBattlefield(game, norin));
    }

    /// <summary>"A land you control enters from anywhere other than your hand or you cast a spell from anywhere other than your hand".</summary>
    [Theory]
    [InlineData(Zone.Hand, 0)]
    [InlineData(Zone.Graveyard, 1)]
    public void A_land_from_anywhere_but_the_hand(Zone from, int spawn)
    {
        var game = Start();
        Put(game, Cards.Named("The Lost and the Damned"), 0);
        var land = Put(game, Cards.Basic("Forest"), 0, from);
        game.MoveToZone(land, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(spawn, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Spawn")));
    }

    /// <summary>"Dies or is put into exile": both, and only for another creature.</summary>
    [Theory]
    [InlineData(Zone.Graveyard, 1)]
    [InlineData(Zone.Exile, 1)]
    [InlineData(Zone.Hand, 0)]
    public void Another_creature_dies_or_is_exiled(Zone to, int gained)
    {
        var game = Start();
        var vondam = Put(game, Cards.Named("Syr Vondam, Sunstar Exemplar"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);
        game.MoveToZone(bear, to, P0);
        Settle(game);
        Assert.Equal((20 + gained, 2 + gained), (game.State.Player(P0).Life, Stats(game, vondam).Item1));
    }

    /// <summary>"A source you control deals noncombat damage to an opponent": combat damage doesn't do it.</summary>
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void Noncombat_damage_of_a_source(bool combat, int power)
    {
        var game = Start();
        var pyreling = Put(game, Cards.Named("Chandra's Pyreling"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: combat);
        Settle(game);
        Assert.Equal(power, Stats(game, pyreling).Item1);
    }

    /// <summary>"Cast this spell only during combat after blockers are declared" (Aleatory), "… before blockers are declared" (Panic).</summary>
    [Theory]
    [InlineData("Aleatory", Step.Main1, false)]
    [InlineData("Aleatory", Step.DeclareAttackers, false)]
    [InlineData("Aleatory", Step.DeclareBlockers, true)]
    [InlineData("Aleatory", Step.CombatDamage, true)]
    [InlineData("Panic", Step.DeclareAttackers, true)]
    [InlineData("Panic", Step.DeclareBlockers, false)]
    public void Only_during_a_part_of_combat(string spell, Step step, bool allowed)
    {
        var game = Start();
        Put(game, Cards.Named("Grizzly Bears"), 0);
        var card = Put(game, Cards.Named(spell), 0, Zone.Hand);
        game.Emit(new StepBegan(step, P0));
        Ready(game);
        Assert.Equal(allowed, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }
}
