namespace MTGEngine.Tests;

/// <summary>Sentences about several things at once ("skeletons you control and other zombies you control", "target spirit, creature with disturb, or enchantment") and that say several things of one ("has lifelink if you control a cleric, deathtouch if you control a rogue"), read by the rules and not from overrides.</summary>
public sealed class SeveralAtOnceTests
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

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static (int, int) Size(Game game, ObjectId id) => (Of(game, id).Power, Of(game, id).Toughness);

    static void Untaps(Game game) =>
        typeof(Game).GetMethod("BeginStep", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(game, [Step.Untap]);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    /// <summary>Casts one of player 0's spells with just the mana given.</summary>
    static ObjectId CastWith(Game game, string name, params (Color Color, int Count)[] mana)
    {
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    /// <summary>"Skeletons you control and other zombies you control": not the card itself, a zombie, nor the opponent's.</summary>
    [Fact]
    public void Each_kind_and_the_others_of_another()
    {
        var game = Start();
        var baron = Put(game, Cards.Named("Death Baron"), 0);
        var mine = new[] { "Skeleton", "Zombie", "Bear" }.Select(x => Put(game, Creature(x, "{1}", x), 0)).ToList();
        var theirs = Put(game, Creature("Theirs", "{1}", "Zombie"), 1);
        Assert.Equal([(3, 3), (3, 3), (2, 2)], mine.Select(x => Size(game, x)));
        Assert.Equal([true, true, false], mine.Select(x => Of(game, x).HasKeyword("Deathtouch")));
        Assert.Equal(((2, 2), (2, 2)), (Size(game, baron), Size(game, theirs)));
    }

    /// <summary>"Creatures you control that are enchanted or equipped", "creature tokens … that are …": once for one that is both.</summary>
    [Fact]
    public void One_that_is_both_counts_once()
    {
        var game = Start();
        var token = Put(game, Creature("Token", "{1}") with { IsToken = true }, 0);
        var bare = Put(game, Creature("Bare", "{1}"), 0);
        foreach (var name in new[] { "Koll, the Forgemaster", "Halvar, God of Battle // Sword of the Realms" })
            Put(game, Cards.Named(name), 0);
        Assert.Equal((2, 2), Size(game, token));
        foreach (var name in new[] { "Bonesplitter", "Holy Strength" })
            game.Emit(new Attached(Put(game, Cards.Named(name), 0), token));
        Assert.Equal((2 + 2 + 1 + 1, 2 + 2 + 1), Size(game, token));
        Assert.Equal((true, false), (Of(game, token).HasKeyword("DoubleStrike"), Of(game, bare).HasKeyword("DoubleStrike")));
    }

    /// <summary>"Exile target spirit, creature with disturb, or enchantment": one of them, whichever.</summary>
    [Theory]
    [InlineData("Spirit", true)]
    [InlineData("Baithook Angler // Hook-Haunt Drifter", true)]
    [InlineData("Holy Strength", true)]
    [InlineData("Bear", false)]
    public void One_target_of_three_kinds(string what, bool can)
    {
        var game = Start();
        var it = Put(game, what is "Spirit" or "Bear" ? Creature(what, "{1}", what) : what == "Holy Strength" ? Cards.Named("Glorious Anthem") : Cards.Named(what), 1);
        var other = Put(game, Creature("Other", "{1}", "Spirit"), 1);
        _mine.Wanted.Add(TargetRef.Of(it));
        CastWith(game, "Thraben Exorcism", (Color.White, 2));
        Assert.Equal((can ? Zone.Exile : Zone.Battlefield, can ? Zone.Battlefield : Zone.Exile), (Where(game, it), Where(game, other)));
    }

    /// <summary>"Return target dragon creature card or ugin planeswalker card from your graveyard to your hand."</summary>
    [Theory]
    [InlineData("Shivan Dragon", true)]
    [InlineData("Ugin, the Spirit Dragon", true)]
    [InlineData("Grizzly Bears", false)]
    public void One_card_of_two_kinds(string name, bool can)
    {
        var game = Start();
        var haven = Put(game, Cards.Named("Haven of the Spirit Dragon"), 0);
        var card = Put(game, name == "Grizzly Bears" ? Creature(name, "{1}{G}") : name == "Shivan Dragon" ? Creature(name, "{4}{R}{R}", "Dragon") : Cards.Named(name), 0, Zone.Graveyard);
        Ready(game, P0, Color.Red);
        // (It has two mana abilities before.)
        if (game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == haven && x.Index >= 2) is { } action)
        {
            game.Take(action, P0);
            Settle(game);
        }
        Assert.Equal(can ? Zone.Hand : Zone.Graveyard, Where(game, card));
    }

    /// <summary>"Whenever another villain and/or artifact you control enters": once for each that enters, and not for others.</summary>
    [Fact]
    public void Another_of_either_kind_enters()
    {
        var game = Start();
        Put(game, Cards.Named("HYDRA Assault Robot"), 0);
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        Put(game, Creature("Fiend", "{1}", "Villain"), 0);
        Settle(game);
        Put(game, Cards.Named("Bonesplitter"), 0);
        Settle(game);
        Put(game, Creature("Bear", "{1}"), 0);
        Put(game, Cards.Named("Bonesplitter"), 1);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    /// <summary>"Target enchanted creature or enchantment creature you control gets +1/+1 and gains trample": the one target of both.</summary>
    [Fact]
    public void What_the_one_target_gets()
    {
        var game = Start();
        Put(game, Cards.Named("Nyx Herald"), 0);
        var bear = Put(game, Creature("Bear", "{1}"), 0);
        game.Emit(new Attached(Put(game, Cards.Named("Holy Strength"), 0), bear));
        _mine.Wanted.Add(TargetRef.Of(bear));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(((4, 5), true), (Size(game, bear), Of(game, bear).HasKeyword("Trample")));
    }

    /// <summary>"Each attacking creature and each blocking creature doesn't untap during its controller's next untap step."</summary>
    [Fact]
    public void Attackers_and_blockers()
    {
        var game = Start();
        var (attacker, blocker, idle) = (Put(game, Creature("A", "{1}"), 0), Put(game, Creature("B", "{1}"), 1), Put(game, Creature("C", "{1}"), 1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P1))));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        CastWith(game, "Spore Cloud", (Color.Green, 3));
        Assert.Equal((true, false), (game.State.Object(blocker).Tapped, game.State.Object(idle).Tapped));
        foreach (var each in new[] { attacker, idle })
            if (!game.State.Object(each).Tapped)
                game.Tap(each);
        game.Emit(new TurnBegan(2, P1));
        Untaps(game);
        Assert.Equal((true, false), (game.State.Object(blocker).Tapped, game.State.Object(idle).Tapped));
        game.Emit(new TurnBegan(3, P0));
        Untaps(game);
        Assert.True(game.State.Object(attacker).Tapped);
    }

    /// <summary>"As long as equipped creature is a human or an angel": either.</summary>
    [Theory]
    [InlineData("Human", true)]
    [InlineData("Angel", true)]
    [InlineData("Bear", false)]
    public void Either_condition(string kind, bool holds)
    {
        var game = Start();
        var it = Put(game, Creature("It", "{1}", kind), 0);
        game.Emit(new Attached(Put(game, Cards.Named("Bladed Bracers"), 0), it));
        Assert.Equal(holds, Of(game, it).HasKeyword("Vigilance"));
    }

    /// <summary>"As long as you control a land creature or a land entered the battlefield under your control this turn."</summary>
    [Fact]
    public void Either_of_two_happenings()
    {
        var game = Start();
        var it = Put(game, Cards.Named("Earth Rumble Wrestlers"), 0);
        var plain = Size(game, it);
        Assert.False(Of(game, it).HasKeyword("Trample"));
        Put(game, Cards.Basic("Forest"), 0);
        Assert.Equal(((plain.Item1 + 1, plain.Item2), true), (Size(game, it), Of(game, it).HasKeyword("Trample")));
        game.Emit(new TurnBegan(2, P1));
        Assert.Equal((plain, false), (Size(game, it), Of(game, it).HasKeyword("Trample")));
    }

    /// <summary>"… as long as you control a beast, haste as long as you control a goblin, …": each for its own condition.</summary>
    [Fact]
    public void Each_keyword_for_its_condition()
    {
        var game = Start();
        var golem = Put(game, Cards.Named("Tribal Golem"), 0);
        var tek = Put(game, Cards.Named("Tek"), 0);
        string[] Has(ObjectId id) => new[] { "Trample", "Haste", "FirstStrike", "Flying" }.Where(x => Of(game, id).HasKeyword(x)).ToArray();
        var (none, noneTek) = (Has(golem), Has(tek));
        Put(game, Creature("G", "{1}", "Goblin"), 0);
        Put(game, Creature("W", "{1}", "Wizard"), 1);
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.Equal(([], []), (none, noneTek));
        Assert.Equal(["Haste"], Has(golem));
        Assert.Equal(["FirstStrike"], Has(tek));
        var size = Size(game, tek);
        Put(game, Cards.Basic("Plains"), 0);
        Assert.Equal((size.Item1, size.Item2 + 2), Size(game, tek));
    }

    /// <summary>"3 damage to each creature without flying if {r} was spent … and 3 damage to each creature with flying if {g} was spent."</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Each_half_for_the_mana_spent(bool red, bool green)
    {
        var game = Start();
        var ground = Put(game, Creature("Ground", "{1}"), 1);
        var air = Put(game, Cards.Named("Storm Crow") , 1);
        CastWith(game, "Firespout", red && green ? [(Color.Red, 2), (Color.Green, 1)] : [(red ? Color.Red : Color.Green, 3)]);
        Assert.Equal((red ? Zone.Graveyard : Zone.Battlefield, green ? Zone.Graveyard : Zone.Battlefield), (Where(game, ground), Where(game, air)));
    }

    /// <summary>"You gain x life if {g} was spent to cast this spell and x life if {w} was spent to cast this spell."</summary>
    [Theory]
    [InlineData(1, 5, 2)]
    [InlineData(6, 0, 1)]
    [InlineData(0, 6, 1)]
    public void X_life_for_each(int green, int white, int times)
    {
        var game = Start();
        CastWith(game, "Dawnglow Infusion", [(Color.Green, green), (Color.White, white)]);
        var x = game.Log.OfType<SpellCast>().Last().Item.X;
        Assert.True(x > 0);
        Assert.Equal(20 + times * x, Life(game, P0));
    }

    /// <summary>"A +1/+1 counter on it for each other red creature you control and … for each other green creature": two for one of both colors.</summary>
    [Fact]
    public void Two_amounts()
    {
        var game = Start();
        Put(game, Creature("Both", "{R}{G}"), 0);
        Put(game, Creature("Red", "{R}"), 0);
        Put(game, Creature("Theirs", "{G}"), 1);
        var ulasht = Put(game, Cards.Named("Ulasht, the Hate Seed"), 0);
        Assert.Equal(3, game.State.Object(ulasht).CountersOf("+1/+1"));
    }

    /// <summary>"{1} less to cast if you control an artifact and {1} less to cast if you control an enchantment."</summary>
    [Theory]
    [InlineData(0, false, false, false)]
    [InlineData(3, true, false, true)]
    [InlineData(2, true, false, false)]
    [InlineData(2, true, true, true)]
    public void Two_discounts(int mana, bool artifact, bool enchantment, bool can)
    {
        var game = Start();
        Put(game, Creature("Theirs", "{1}"), 1);
        if (artifact)
            Put(game, Cards.Named("Bonesplitter"), 0);
        if (enchantment)
            Put(game, Cards.Named("Glorious Anthem"), 0);
        var spell = Put(game, Cards.Named("Assassin's Ink"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, mana));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    /// <summary>"Has base power and toughness 0/4, has defender, loses all other abilities, and is a blue wall in addition": defender stays.</summary>
    [Fact]
    public void All_that_is_said_of_it()
    {
        var game = Start();
        var crow = Put(game, Cards.Named("Storm Crow"), 1);
        game.Emit(new Attached(Put(game, Cards.Named("Deep Freeze"), 0), crow));
        var now = Of(game, crow);
        Assert.Equal(((0, 4), true, false), (Size(game, crow), now.HasKeyword("Defender"), now.HasKeyword("Flying")));
        Assert.True(now.Subtypes.Contains("Wall") && now.Subtypes.Contains("Bird") && now.Colors.Contains(Color.Blue));
    }

    /// <summary>"Return all creatures on the battlefield and all creature cards in graveyards to their owners' hands."</summary>
    [Fact]
    public void From_the_battlefield_and_the_graveyards()
    {
        var game = Start();
        ObjectId[] all = [.. new[] { 0, 1 }.SelectMany(p => new[] { Zone.Battlefield, Zone.Graveyard }.Select(z => Put(game, Creature("C", "{1}"), p, z)))];
        var land = Put(game, Cards.Basic("Forest"), 1);
        Cast(game, "Soulquake");
        Assert.All(all, x => Assert.Equal(Zone.Hand, Where(game, x)));
        Assert.Equal(Zone.Battlefield, Where(game, land));
    }

    /// <summary>"Defending player loses half their life, rounded up", "if a nonland permanent left the battlefield this turn or a spell was warped this turn".</summary>
    [Theory]
    [InlineData(true, 9)]
    [InlineData(false, 19)]
    public void Half_the_defending_players_life(bool left, int life)
    {
        var game = Start();
        var it = Put(game, Cards.Named("Alpharael, Stonechosen"), 0);
        var bear = Put(game, Creature("Bear", "{1}"), 0);
        game.ChangeLife(P1, -1, "test");
        if (left)
            game.Destroy(bear);
        Settle(game);
        Attack(game, P0, it, P1);
        Assert.Equal(life, Life(game, P1));
    }
}
