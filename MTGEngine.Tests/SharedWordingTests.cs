namespace MTGEngine.Tests;

/// <summary>Wordings several cards share, read by the rules and not from overrides: modes that each target a different player, coins, cards in piles, spells moved as they resolve, and more.</summary>
public sealed class SharedWordingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public Queue<int> Modes { get; } = new();
        public Queue<int> Options { get; } = new();
        public bool Willing { get; set; } = true;
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            ChooseNumber => new DecisionResponse(Number: 3),
            YesNo => new DecisionResponse(Yes: Willing),
            ChooseOne one when Modes.Count > 0 && one.Modes is not null => new DecisionResponse(Modes.Dequeue()),
            ChooseOne when Options.Count > 0 => new DecisionResponse(Options.Dequeue()),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    readonly Eager _mine = new();
    readonly Eager _theirs = new();

    Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), _mine, _theirs, 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        return game;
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

    static void Ready(Game game, PlayerId player, params Color[] colors)
    {
        foreach (var color in colors)
            game.Emit(new ManaAdded(player, color, 6));
        game.Emit(new PriorityGiven(player));
    }

    static CardDefinition Creature(string name, string cost, string type = "Bear") => Cards.Vanilla(name, cost, 2, 2, type);

    /// <summary>Casts one of player 0's spells with all the mana it could want.</summary>
    static void Cast(Game game, string name)
    {
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Emit(new SummoningSicknessCleared(P0));
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>Has player 1 cast a spell, in player 1's own main phase.</summary>
    void TheyCast(Game game, string name)
    {
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var spell = Put(game, Cards.Named(name), 1, Zone.Hand);
        Ready(game, P1, Color.Blue, Color.Red);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        Settle(game);
    }

    static void Attack(Game game, PlayerId player, ObjectId attacker, PlayerId attacked)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(attacked))));
        Settle(game);
    }

    static int Count(Game game, PlayerId player, string name) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == player);

    static int Modes(Game game) => game.Log.OfType<ModesChosen>().Last().Modes.Count;

    /// <summary>"Choose one or both. Each mode must target a different player": the second mode has the player the first left it.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Both_modes_for_different_players(int first)
    {
        var game = Start();
        _mine.Wanted.Add(TargetRef.Of(new PlayerId(first)));
        Put(game, Cards.Named("Donnie & April, Adorkable Duo"), 0);
        foreach (var player in new[] { 0, 1 })
            Put(game, Cards.Named("Shock"), player, Zone.Graveyard);
        var hands = new[] { P0, P1 }.Select(p => game.State.Player(p).Hand.Count).ToList();
        Settle(game);
        Assert.Equal(2, Modes(game));
        Assert.Equal(hands[first] + 2, game.State.Player(new(first)).Hand.Count);
        Assert.Equal(hands[1 - first] + 1, game.State.Player(new(1 - first)).Hand.Count);
        Assert.Empty(game.State.Player(new(1 - first)).Graveyard);
    }

    /// <summary>"Choose one or more. Each mode must target a different player", each with a target opponent: with one opponent, one.</summary>
    [Fact]
    public void One_opponent_one_mode()
    {
        var game = Start();
        var lich = Put(game, Cards.Named("Vindictive Lich"), 0);
        Settle(game);
        _mine.Modes.Enqueue(2);
        game.Sacrifice(P0, lich);
        Settle(game);
        Assert.Equal((1, 15), (Modes(game), Life(game, P1)));
    }

    /// <summary>"You may choose two": both, or none.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_modes_or_none(bool willing)
    {
        var game = Start();
        Put(game, Cards.Named("Shadrix Silverquill"), 0);
        Settle(game);
        _mine.Willing = false;
        _mine.Wanted.Add(TargetRef.Of(P0));
        _mine.Modes.Enqueue(willing ? 0 : 3);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(willing ? (1, 19) : (0, 20), (Count(game, P0, "Inkling"), Life(game, P1)));
    }

    /// <summary>"Exile it instead of putting it into a graveyard as it resolves": not a spell that was countered.</summary>
    [Fact]
    public void Only_as_it_resolves()
    {
        var game = Start();
        Put(game, Cards.Named("Rod of Absorption"), 0);
        _mine.Wanted.Add(TargetRef.Of(P1));
        Cast(game, "Shock");
        Assert.Equal(Zone.Exile, Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Shock").Zone);
        var second = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Ready(game, P0, Color.Red);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == second), P0);
        game.CheckStateAndTriggers();
        // The Rod's ability alone, with the spell still there.
        game.ResolveStack(1);
        game.CounterSpell(second);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
    }

    /// <summary>"Whenever a player casts an instant or sorcery spell from their hand, exile it instead of putting it into a graveyard as it resolves": whoever casts it.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Cast_from_their_hand(int caster)
    {
        var game = Start();
        var diary = Put(game, Cards.Named("River Song's Diary"), 0);
        _mine.Wanted.Add(TargetRef.Of(P1));
        _theirs.Wanted.Add(TargetRef.Of(P0));
        if (caster == 0)
            Cast(game, "Shock");
        else
            TheyCast(game, "Shock");
        var shock = Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Shock");
        Assert.Equal(Zone.Exile, shock.Zone);
        Assert.Contains(game.Log.OfType<ExiledWith>(), x => x.Link.Source == diary);
    }

    /// <summary>"Whenever a player casts an instant or sorcery spell that targets only this creature, that player copies that spell for each other creature they control that the spell could target".</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Copied_for_the_casters_other_creatures(int caster)
    {
        var game = Start();
        var dragon = Put(game, Cards.Named("Mirrorwing Dragon"), 0);
        var others = new[] { 0, 0, 1 }.Select(player => Put(game, Cards.Vanilla("Big", "{5}{G}", 9, 9, "Bear"), player)).ToList();
        _mine.Wanted.Add(TargetRef.Of(dragon));
        _theirs.Wanted.Add(TargetRef.Of(dragon));
        if (caster == 0)
            Cast(game, "Shock");
        else
            TheyCast(game, "Shock");
        Assert.Equal(caster == 0 ? [2, 2, 0] : [0, 0, 2], others.Select(x => game.State.Object(x).Damage).ToList());
    }

    /// <summary>"The new target must be a player".</summary>
    [Fact]
    public void The_new_target_is_a_player()
    {
        var game = Start();
        _mine.Wanted.Add(TargetRef.Of(P0));
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var rebound = Put(game, Cards.Named("Rebound"), 0, Zone.Hand);
        Put(game, Creature("Bystander", "{G}"), 1);
        Ready(game, P0, Color.Blue, Color.Red);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Ready(game, P0, Color.Blue, Color.Red);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rebound), P0);
        Settle(game);
        Assert.Equal((20, 18), (Life(game, P0), Life(game, P1)));
    }

    /// <summary>"Creatures you control gain first strike until end of turn if a creature you control has first strike. The same is true for flying, …".</summary>
    [Fact]
    public void The_same_is_true_for_each()
    {
        var game = Start();
        Put(game, Cards.Named("Odric, Lunarch Marshal"), 0);
        var bear = Put(game, Creature("Bear", "{G}"), 0);
        Put(game, Cards.Named("Serra Angel"), 0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        var has = Characteristics.Of(game.State, game.State.Object(bear)).Keywords;
        Assert.Contains("Flying", has);
        Assert.Contains("Vigilance", has);
        Assert.DoesNotContain("Trample", has);
    }

    /// <summary>"As long as a creature card with flying is in a graveyard, this creature has flying. The same is true for …".</summary>
    [Fact]
    public void It_has_what_the_dead_have()
    {
        var game = Start();
        var wanderer = Put(game, Cards.Named("Cairn Wanderer"), 0);
        Assert.DoesNotContain("Flying", Characteristics.Of(game.State, game.State.Object(wanderer)).Keywords);
        Put(game, Cards.Named("Serra Angel"), 1, Zone.Graveyard);
        var has = Characteristics.Of(game.State, game.State.Object(wanderer)).Keywords;
        Assert.Contains("Flying", has);
        Assert.Contains("Vigilance", has);
        Assert.DoesNotContain("Trample", has);
    }

    /// <summary>"For each player, choose friend or foe. Each friend returns a creature card from their graveyard to their hand. Each foe sacrifices a creature of their choice".</summary>
    [Fact]
    public void Friend_and_foe()
    {
        var game = Start();
        var dead = Put(game, Creature("Dead", "{G}"), 0, Zone.Graveyard);
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        var their = Put(game, Creature("Theirs", "{G}"), 1);
        _mine.Options.Enqueue(0);
        _mine.Options.Enqueue(1);
        Cast(game, "Virtus's Maneuver");
        Assert.Equal((Zone.Hand, Zone.Battlefield, Zone.Graveyard), (game.State.Object(dead).Zone, game.State.Object(mine).Zone, game.State.Object(their).Zone));
    }

    /// <summary>"Whenever a creature attacks one of your opponents or a planeswalker an opponent controls": not theirs, attacking you.</summary>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 2)]
    public void Attacking_an_opponent(int attacks, int power)
    {
        var game = Start();
        Put(game, Cards.Named("Gahiji, Honored One"), 0);
        var attacker = Put(game, Creature("Attacker", "{G}"), attacks);
        game.Emit(new TurnBegan(2, new(attacks)));
        Attack(game, new(attacks), attacker, new(1 - attacks));
        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(attacker)).Power);
    }

    /// <summary>"Whenever you attack, you create a food token for each player being attacked".</summary>
    [Fact]
    public void A_food_for_each_player_attacked()
    {
        var game = Start();
        Put(game, Cards.Named("Apothecary White"), 0);
        var attacker = Put(game, Creature("Attacker", "{G}"), 0);
        Attack(game, P0, attacker, P1);
        Assert.Equal(1, Count(game, P0, "Food"));
    }

    /// <summary>"Exile that card with a dream counter on it instead of putting it into your graveyard as it resolves".</summary>
    [Fact]
    public void Exiled_with_a_counter_as_it_resolves()
    {
        var game = Start();
        Put(game, Cards.Named("Goliath Daydreamer"), 0);
        _mine.Wanted.Add(TargetRef.Of(P1));
        Cast(game, "Shock");
        var shock = Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Shock");
        Assert.Equal((Zone.Exile, 1, 18), (shock.Zone, shock.CountersOf("dream"), Life(game, P1)));
    }

    /// <summary>"Each opponent attacking that player does the same": when it's you they attack, they draw too.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void The_attacking_opponent_does_the_same(int cursed, int theirs)
    {
        var game = Start();
        var curse = Put(game, Cards.Named("Curse of Verbosity"), 0);
        game.Emit(new Attached(curse, null, new(cursed)));
        var attacker = Put(game, Creature("Attacker", "{G}"), 1 - cursed);
        game.Emit(new TurnBegan(2, new(1 - cursed)));
        var hands = (game.State.Player(P0).Hand.Count, game.State.Player(P1).Hand.Count);
        Attack(game, new(1 - cursed), attacker, new(cursed));
        Assert.Equal((hands.Item1 + 1, hands.Item2 + theirs), (game.State.Player(P0).Hand.Count, game.State.Player(P1).Hand.Count));
    }

    /// <summary>"Exile any number of target players' graveyards": both, where both are chosen.</summary>
    [Fact]
    public void Any_number_of_graveyards()
    {
        var game = Start();
        foreach (var player in new[] { 0, 1 })
            Put(game, Cards.Named("Shock"), player, Zone.Graveyard);
        Activate(game, Put(game, Cards.Named("Stonespeaker Crystal"), 0));
        Assert.Empty(game.State.Player(P1).Graveyard);
        Assert.DoesNotContain(game.State.Player(P0).Graveyard, x => game.State.Object(x).Card.Name == "Shock");
    }

    /// <summary>"Flip three coins. For each flip you win, create a 1/1 red goblin creature token that's tapped and attacking".</summary>
    [Fact]
    public void A_goblin_for_each_flip_won()
    {
        var game = Start();
        var runner = Put(game, Cards.Named("Goblin Traprunner"), 0);
        Settle(game);
        Attack(game, P0, runner, P1);
        var flips = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "flip").ToList();
        Assert.Equal(3, flips.Count);
        Assert.Equal(flips.Count(x => x.Choice == "won"), Count(game, P0, "Goblin"));
    }

    /// <summary>"For each even result, put two -1/-1 counters on that creature. For each odd result, create a 1/2 blue bird".</summary>
    [Fact]
    public void Even_and_odd_results()
    {
        var game = Start();
        var target = Put(game, Cards.Vanilla("Big", "{5}{G}", 20, 20, "Bear"), 1);
        _mine.Wanted.Add(TargetRef.Of(target));
        Cast(game, "Attempted Murder");
        var odd = game.State.Battlefield.Count(x => x.Card.Name.Equals("Storm Crow", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(3, odd + game.State.Object(target).CountersOf("-1/-1") / 2);
    }

    /// <summary>"Add {r} at the beginning of your next main phase this turn".</summary>
    [Fact]
    public void Mana_at_the_next_main_phase()
    {
        var game = Start();
        var conduit = Put(game, Cards.Named("Conduit of Storms // Conduit of Emrakul"), 0);
        Settle(game);
        Attack(game, P0, conduit, P1);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);
    }

    /// <summary>"Search your library for five cards, exile them in a face-down pile, and shuffle that pile".</summary>
    [Fact]
    public void Five_found_and_exiled_face_down()
    {
        var game = Start();
        Put(game, Cards.Named("Mangara's Tome"), 0);
        Settle(game);
        var exiled = game.State.Objects.Values.Where(x => x.Zone == Zone.Exile).ToList();
        Assert.Equal(5, exiled.Count);
        Assert.All(exiled, x => Assert.True(x.FaceDown));
    }

    /// <summary>The other way round: you a foe, the opponent a friend ("their graveyard" is the opponent's).</summary>
    [Fact]
    public void Foe_and_friend()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        var dead = Put(game, Creature("Dead", "{G}"), 1, Zone.Graveyard);
        var their = Put(game, Creature("Theirs", "{G}"), 1);
        _mine.Options.Enqueue(1);
        _mine.Options.Enqueue(0);
        Cast(game, "Virtus's Maneuver");
        Assert.Equal((Zone.Graveyard, Zone.Hand, Zone.Battlefield), (game.State.Object(mine).Zone, game.State.Object(dead).Zone, game.State.Object(their).Zone));
        Assert.Contains(dead, game.State.Player(P1).Hand);
    }

    /// <summary>"• Take 59 flights of stairs — tap up to three target creatures. Put a stun counter on one of them", and nothing of it with the other mode.</summary>
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 3, 1)]
    public void The_second_sentence_of_a_mode(int mode, int tapped, int stunned)
    {
        var game = Start();
        var theirs = Enumerable.Range(0, 3).Select(x => Put(game, Creature("Guard " + x, "{G}"), 1)).ToList();
        _mine.Wanted.AddRange(theirs.Select(TargetRef.Of));
        _mine.Modes.Enqueue(mode);
        Cast(game, "Aerith Rescue Mission");
        Assert.Equal((tapped, stunned), (theirs.Count(x => game.State.Object(x).Tapped), theirs.Sum(x => game.State.Object(x).CountersOf("stun"))));
    }

    /// <summary>Flashback's reminder, "then exile it", is no part of the spell: cast from the hand it goes to the graveyard.</summary>
    [Fact]
    public void Not_exiled_when_cast_from_the_hand()
    {
        var game = Start();
        var dead = Put(game, Creature("Dead", "{G}"), 1, Zone.Graveyard);
        Cast(game, "Visions of Dread");
        Assert.Equal((Zone.Battlefield, P0), (game.State.Object(dead).Zone, game.State.Object(dead).Controller));
        Assert.Equal(Zone.Graveyard, Assert.Single(game.State.Objects.Values, x => x.Card.Name == "Visions of Dread").Zone);
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Zone == Zone.Exile);
    }

    /// <summary>"{this} deals 2 damage to each opponent. Those players each discard two cards at random."</summary>
    [Fact]
    public void Those_players_discard()
    {
        var game = Start();
        var mine = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        var (life, hand) = (Life(game, P1), game.State.Player(P1).Hand.Count);
        Cast(game, "Skull Rend");
        Assert.Equal((life - 2, hand - 2, Zone.Hand), (Life(game, P1), game.State.Player(P1).Hand.Count, game.State.Object(mine).Zone));
    }

    /// <summary>"You choose a nonland card from it. That player discards that card": that one, and no land.</summary>
    [Fact]
    public void The_chosen_card_is_discarded()
    {
        var game = Start();
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        var hand = game.State.Player(P1).Hand.Count;
        Cast(game, "Memory Theft");
        Assert.Equal((Zone.Graveyard, hand - 1), (game.State.Object(shock).Zone, game.State.Player(P1).Hand.Count));
    }

    /// <summary>"Each friend creates a token that's a copy of a creature they control. Each foe returns a creature they control to its owner's hand": one of each.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void A_friend_and_a_foe(int me, int them)
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", "{G}"), 0);
        var their = Put(game, Creature("Theirs", "{G}"), 1);
        _mine.Options.Enqueue(me);
        _mine.Options.Enqueue(them);
        Cast(game, "Zndrsplt's Judgment");
        Assert.Equal((me == 0 ? Zone.Battlefield : Zone.Hand, them == 0 ? Zone.Battlefield : Zone.Hand), (game.State.Object(mine).Zone, game.State.Object(their).Zone));
        Assert.Equal(me == 0 ? (P0, "Mine") : (P1, "Theirs"), game.State.Battlefield.Where(x => x.IsToken).Select(x => (x.Controller, x.Card.Name)).Single());
    }
}
