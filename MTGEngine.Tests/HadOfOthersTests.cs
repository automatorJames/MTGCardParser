namespace MTGEngine.Tests;

/// <summary>Modes that finish the sentence above them, abilities had of other objects, advantage on rolls, splice, flagbearers, the first cost each turn, and more sentences that say several things: read by the rules and not from overrides.</summary>
public sealed class HadOfOthersTests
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
        public int X { get; set; } = 3;
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            ChooseNumber => new DecisionResponse(Number: X),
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

    static List<ActivateAbility> Ways(Game game, ObjectId source)
    {
        game.Emit(new SummoningSicknessCleared(P0));
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        return game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", (System.Reflection.BindingFlags)60).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", (System.Reflection.BindingFlags)60).Invoke(game, [its, b, theirs, a]);
    }

    static int Library(Game game, PlayerId player) => game.State.Player(player).Library.Count;

    /// <summary>"Choose one that hasn't been chosen this turn. Create a creature token with those characteristics."</summary>
    [Fact]
    public void A_token_of_each_mode()
    {
        var game = Start();
        Put(game, Cards.Named("Genku, Future Shaper"), 0);
        foreach (var i in Enumerable.Range(0, 4))
        {
            var bear = Put(game, Creature("Bear", "{1}"), 0);
            Settle(game);
            game.Destroy(bear);
            Settle(game);
        }
        var tokens = game.State.Battlefield.Where(x => x.IsToken).Select(x => (Of(game, x.Id).Subtypes.Single(), Size(game, x.Id), Of(game, x.Id).Colors.Single(),
            new[] { "Vigilance", "Flying", "Lifelink" }.Single(k => Of(game, x.Id).HasKeyword(k)))).OrderBy(x => x.Item1).ToList();
        Assert.Equal([("Fox", (2, 2), Color.White, "Vigilance"), ("Moonfolk", (1, 2), Color.Blue, "Flying"), ("Rat", (1, 1), Color.Black, "Lifelink")], tokens);
    }

    /// <summary>"Choose one at random. Create a red and white creature token with those characteristics."</summary>
    [Fact]
    public void A_token_at_random()
    {
        var game = Start();
        Put(game, Cards.Named("Outlaws' Merriment"), 0);
        for (var turn = 0; turn < 12; turn++)
        {
            game.Emit(new TurnBegan(2 * turn + 3, P0));
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);
        }
        var tokens = game.State.Battlefield.Where(x => x.IsToken).Select(x => x.Id).ToList();
        Assert.Equal(12, tokens.Count);
        Assert.All(tokens, x => Assert.True(Of(game, x).Colors.SetEquals([Color.Red, Color.White]) && Of(game, x).HasKeyword("Haste") && Of(game, x).Subtypes.Contains("Human")));
        Assert.True(tokens.Select(x => Size(game, x)).Distinct().Count() > 1);
        // The rogues' "when this token enters, it deals 1 damage to any target".
        Assert.Equal(tokens.Count(x => Of(game, x).Subtypes.Contains("Rogue")), game.Log.OfType<DamageDealt>().Count());
    }

    /// <summary>"Target creature you control has that base power and toughness, becomes that creature type, and gains that ability."</summary>
    [Theory]
    [InlineData(0, "Turtle", 1, 3, "Hexproof")]
    [InlineData(1, "Spider", 1, 5, "Reach")]
    [InlineData(2, "Elephant", 3, 3, "Trample")]
    public void Becomes_the_chosen_shape(int mode, string type, int power, int toughness, string keyword)
    {
        var game = Start();
        var bear = Put(game, Creature("Bear", "{1}"), 0);
        _mine.Modes.Enqueue(mode);
        _mine.Wanted.Add(TargetRef.Of(bear));
        Cast(game, "Wild Shape");
        Assert.Equal((power, toughness), Size(game, bear));
        Assert.True(Of(game, bear).HasKeyword(keyword));
        Assert.Equal([type], Of(game, bear).Subtypes);
    }

    /// <summary>"Choose up to two. Return those cards from your graveyard to your hand. • Target artifact card. • Target creature card. …"</summary>
    [Fact]
    public void Up_to_two_cards_of_different_kinds()
    {
        var game = Start();
        var bear = Put(game, Creature("Bear", "{1}"), 0, Zone.Graveyard);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var theirs = Put(game, Creature("Theirs", "{1}"), 1, Zone.Graveyard);
        Cast(game, "Call Damage Control");
        Assert.Equal((Zone.Hand, Zone.Hand, Zone.Graveyard), (Where(game, bear), Where(game, land), Where(game, theirs)));
    }

    /// <summary>"Has all activated abilities of each other creature with a +1/+1 counter on it."</summary>
    [Fact]
    public void Abilities_of_creatures_with_counters()
    {
        var game = Start();
        var kraj = Put(game, Cards.Named("Experiment Kraj"), 0);
        var sorcerer = Put(game, Cards.Named("Prodigal Sorcerer"), 1);
        Assert.Single(Ways(game, kraj));
        game.Emit(new CountersChanged(sorcerer, "+1/+1", 1));
        Assert.Equal(2, Ways(game, kraj).Count);
    }

    /// <summary>"All cards in exile with brain counters on them", "all cards you own in exile with cage counters on them", each only once each turn.</summary>
    [Theory]
    [InlineData("Rex, Cyber-Hound", "brain", true)]
    [InlineData("Mairsil, the Pretender", "cage", false)]
    public void Abilities_of_cards_in_exile(string name, string counter, bool anyones)
    {
        var game = Start();
        _mine.Willing = false;
        var it = Put(game, Cards.Named(name), 0);
        Settle(game);
        var before = Ways(game, it).Count;
        var (mine, theirs, none) = (Put(game, Cards.Named("Rod of Ruin"), 0, Zone.Exile), Put(game, Cards.Named("Rod of Ruin"), 1, Zone.Exile), Put(game, Cards.Named("Rod of Ruin"), 0, Zone.Exile));
        Assert.Equal(before, Ways(game, it).Count);
        game.Emit(new CountersChanged(theirs, counter, 1));
        Assert.Equal(before + (anyones ? 1 : 0), Ways(game, it).Count);
        game.Emit(new CountersChanged(mine, counter, 1));
        Assert.Equal(before + (anyones ? 2 : 1), Ways(game, it).Count);
        _mine.Wanted.Add(TargetRef.Of(P1));
        game.Take(Ways(game, it)[^1], P0);
        Settle(game);
        Assert.Equal(19, Life(game, P1));
        game.Untap(it);
        Assert.Equal(anyones ? before + 2 : before, Ways(game, it).Count);
    }

    /// <summary>"Has all activated abilities of all artifact cards in your graveyard."</summary>
    [Fact]
    public void Abilities_of_artifacts_in_the_graveyard()
    {
        var game = Start();
        var trazyn = Put(game, Cards.Named("Trazyn the Infinite"), 0);
        Put(game, Cards.Named("Prodigal Sorcerer"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Rod of Ruin"), 1, Zone.Graveyard);
        Assert.Empty(Ways(game, trazyn));
        Put(game, Cards.Named("Rod of Ruin"), 0, Zone.Graveyard);
        Assert.Single(Ways(game, trazyn));
    }

    /// <summary>"Splice onto instant or sorcery {2}{u}": onto a sorcery that isn't arcane.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spliced_onto_a_sorcery(bool willing)
    {
        var game = Start();
        _mine.Willing = willing;
        var dream = Put(game, Cards.Named("Everdream"), 0, Zone.Hand);
        var library = Library(game, P0);
        Cast(game, "Lava Spike");
        Cast(game, "Divination");
        Assert.Equal(library - 2 - (willing ? 2 : 0), Library(game, P0));
        Assert.Equal(Zone.Hand, Where(game, dream));
    }

    /// <summary>"That player must choose at least one flagbearer on the battlefield if able", for a flagbearer and for the enchanted creature that is one.</summary>
    [Theory]
    [InlineData("Standard Bearer")]
    [InlineData("Coalition Flag")]
    public void The_flagbearer_is_the_target(string name)
    {
        var game = Start();
        var other = Put(game, Creature("Other", "{1}"), 0);
        var bearer = Put(game, name == "Coalition Flag" ? Creature("Bear", "{1}") : Cards.Named(name), 0);
        if (name == "Coalition Flag")
            game.Emit(new Attached(Put(game, Cards.Named(name), 0), bearer));
        _theirs.Wanted.Add(TargetRef.Of(other));
        TheyCast(game, "Shock");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (Where(game, other), Where(game, bearer)));
    }

    /// <summary>"This enchantment enters under the control of an opponent of your choice."</summary>
    [Theory]
    [InlineData("Captive Audience")]
    [InlineData("Pendant of Prosperity")]
    [InlineData("Abby, Merciless Soldier")]
    [InlineData("Xantcha, Sleeper Agent")]
    public void Under_the_opponents_control(string name)
    {
        var game = Start();
        var it = Put(game, Cards.Named(name), 0, Zone.Hand);
        Ready(game, P0, Color.White, Color.Blue, Color.Black, Color.Red, Color.Green);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((P1, P0), (game.State.Object(it).Controller, game.State.Object(it).Owner));
    }

    /// <summary>"Sacrifice a creature named Feral Shadow, a creature named Breathstealer, and this creature."</summary>
    [Fact]
    public void Sacrificed_together_and_found()
    {
        var game = Start();
        var panther = Put(game, Cards.Named("Urborg Panther"), 0);
        Put(game, Creature("Feral Shadow", "{1}"), 0);
        Assert.Empty(Ways(game, panther));
        Put(game, Creature("Breathstealer", "{1}"), 0);
        var spirit = Put(game, Creature("Spirit of the Night", "{1}"), 0, Zone.Library);
        game.Take(Assert.Single(Ways(game, panther)), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 3), (Where(game, spirit), game.State.Player(P0).Graveyard.Count));
    }

    /// <summary>"Krakens, leviathans, octopuses, and serpents you control can't be blocked except by krakens, leviathans, octopuses, and serpents."</summary>
    [Fact]
    public void Blocked_only_by_their_like()
    {
        var game = Start();
        Put(game, Cards.Named("Serpent of Yawning Depths"), 0);
        var kraken = Put(game, Creature("K", "{1}", "Kraken"), 0);
        var bear = Put(game, Creature("B", "{1}"), 0);
        var (serpent, theirs) = (Put(game, Creature("S", "{1}", "Serpent"), 1), Put(game, Creature("T", "{1}"), 1));
        Assert.Equal((true, false, true), (CanBlock(game, kraken, serpent), CanBlock(game, kraken, theirs), CanBlock(game, bear, theirs)));
    }

    /// <summary>"Sacrifice this creature and any number of other non-eldrazi creatures: create a … token for each creature sacrificed this way."</summary>
    [Fact]
    public void A_token_for_each_sacrificed()
    {
        var game = Start();
        var evangel = Put(game, Cards.Named("Emrakul's Evangel"), 0);
        Put(game, Creature("B", "{1}"), 0);
        Put(game, Creature("E", "{1}", "Eldrazi"), 0);
        Put(game, Creature("T", "{1}"), 1);
        game.Take(Assert.Single(Ways(game, evangel)), P0);
        Settle(game);
        var sacrificed = game.State.Player(P0).Graveyard.Count;
        Assert.InRange(sacrificed, 1, 2);
        Assert.Equal(sacrificed, game.State.Battlefield.Count(x => x.IsToken));
    }

    /// <summary>"As long as you control six or more lands, this creature and land creatures you control get +2/+2."</summary>
    [Fact]
    public void Itself_and_a_kind()
    {
        var game = Start();
        var advocate = Put(game, Cards.Named("Sylvan Advocate"), 0);
        var bear = Put(game, Creature("B", "{1}"), 0);
        var before = Size(game, advocate);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(before, Size(game, advocate));
            Put(game, Cards.Basic("Forest"), 0);
        }
        Assert.Equal(((before.Item1 + 2, before.Item2 + 2), (2, 2)), (Size(game, advocate), Size(game, bear)));
    }

    /// <summary>"During your turn, you and this creature have hexproof."</summary>
    [Fact]
    public void You_and_this_creature_on_your_turn()
    {
        var game = Start();
        var it = Put(game, Cards.Named("Gruul Spellbreaker"), 0);
        Assert.True(Of(game, it).HasKeyword("Hexproof"));
        game.Emit(new TurnBegan(2, P1));
        Assert.False(Of(game, it).HasKeyword("Hexproof"));
    }

    /// <summary>"Enters with x +1/+1 counters. If x is 5 or more, it enters with an additional x +1/+1 counters."</summary>
    [Theory]
    [InlineData(6, 4)]
    [InlineData(7, 10)]
    [InlineData(8, 12)]
    public void Twice_from_five(int mana, int counters)
    {
        var game = Start();
        _mine.X = mana - 2;
        var hydra = CastWith(game, "Apocalypse Hydra", (Color.Red, mana - 1), (Color.Green, 1));
        Assert.Equal(counters, game.State.Object(hydra).CountersOf("+1/+1"));
    }

    /// <summary>"Enters with a number of stun counters equal to three minus x. If x is 2 or less, it enters tapped."</summary>
    [Theory]
    [InlineData(1, true, 2)]
    [InlineData(3, false, 0)]
    public void Tapped_while_x_is_small(int x, bool tapped, int stun)
    {
        var game = Start();
        _mine.X = x;
        var trudge = CastWith(game, "Slumbering Trudge", (Color.Green, x + 1));
        Assert.Equal((tapped, stun), (game.State.Object(trudge).Tapped, game.State.Object(trudge).CountersOf("stun")));
    }

    /// <summary>"Then if the gift was promised and that creature isn't legendary, create a token that's a copy of that creature, except it's 1/1."</summary>
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 0)]
    public void A_small_copy_of_the_one_returned(bool promised, bool legendary, int tokens)
    {
        var game = Start();
        _mine.Willing = promised;
        var bear = Put(game, legendary ? Cards.Named("Isamaru, Hound of Konda") : Creature("Bear", "{1}"), 0, Zone.Graveyard);
        Cast(game, "Coiling Rebirth");
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        var made = game.State.Battlefield.Where(x => x.IsToken).ToList();
        Assert.Equal(tokens, made.Count);
        Assert.All(made, x => Assert.Equal(("Bear", (1, 1)), (x.Card.Name, Size(game, x.Id))));
    }

    /// <summary>"{t}, sacrifice two lands and this artifact": all three, and only where there are two lands.</summary>
    [Fact]
    public void Two_lands_and_itself()
    {
        var game = Start();
        var deadfall = Put(game, Cards.Named("Sandstone Deadfall"), 0);
        var theirs = Put(game, Creature("Theirs", "{1}"), 1);
        Put(game, Cards.Basic("Forest"), 0);
        game.Emit(new TurnBegan(2, P1));
        Attack(game, P1, theirs, P0);
        Assert.Empty(Ways(game, deadfall));
        Put(game, Cards.Basic("Forest"), 0);
        game.Take(Assert.Single(Ways(game, deadfall)), P0);
        Settle(game);
        Assert.Equal((3, Zone.Graveyard), (game.State.Player(P0).Graveyard.Count, Where(game, theirs)));
    }

    /// <summary>"Put up to x land cards from your hand and/or graveyard onto the battlefield tapped."</summary>
    [Fact]
    public void Lands_from_both_zones()
    {
        var game = Start();
        _mine.X = 2;
        var lands = new[] { Put(game, Cards.Basic("Forest"), 0, Zone.Hand), Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard), Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard) };
        _mine.Wanted.Add(TargetRef.Of(P1));
        CastWith(game, "Worldsoul's Rage", (Color.Red, 3), (Color.Green, 1));
        Assert.Equal((2, 18), (lands.Count(x => Where(game, x) == Zone.Battlefield && game.State.Object(x).Tapped), Life(game, P1)));
    }

    /// <summary>"You may spend mana as though it were mana of any color to activate those abilities."</summary>
    [Fact]
    public void Any_mana_for_the_abilities_had()
    {
        var game = Start();
        var bearer = Put(game, Cards.Named("Azure Mage"), 1);
        _mine.Wanted.Add(TargetRef.Of(bearer));
        var fence = Put(game, Cards.Named("Scheming Fence"), 0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new ManaAdded(P0, Color.Red, 4));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == fence);
        var mage = Put(game, Cards.Named("Azure Mage"), 0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == mage);
    }

    /// <summary>"Creatures you control are every creature type. The same is true for creature spells you control and creature cards you own that aren't on the battlefield."</summary>
    [Fact]
    public void Every_type_elsewhere_too()
    {
        var game = Start();
        Put(game, Cards.Named("Maskwood Nexus"), 0);
        var (mine, theirs, buried, buriedTheirs, land) = (Put(game, Creature("B", "{1}"), 0), Put(game, Creature("T", "{1}"), 1),
            Put(game, Creature("C", "{1}"), 0, Zone.Graveyard), Put(game, Creature("D", "{1}"), 1, Zone.Graveyard), Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard));
        Assert.Equal((true, false, true, false, false), (Goblin(mine), Goblin(theirs), Goblin(buried), Goblin(buriedTheirs), Goblin(land)));

        bool Goblin(ObjectId id) => Of(game, id).IsOfNamedType("Goblin");
    }

    static bool Castable(Game game, ObjectId card, int mana)
    {
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Green, mana));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    /// <summary>"The first creature spell you cast each turn costs {2} less to cast and can be cast as though it had flash."</summary>
    [Fact]
    public void The_first_creature_cheaper_and_at_any_time()
    {
        var game = Start();
        Put(game, Cards.Named("Radagast of Rhosgobel"), 0);
        var (first, second) = (Put(game, Creature("B", "{2}{G}"), 0, Zone.Hand), Put(game, Creature("C", "{2}{G}"), 0, Zone.Hand));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Assert.True(Castable(game, first, 1));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        Assert.False(Castable(game, second, 5));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal((false, true), (Castable(game, second, 1), Castable(game, second, 3)));
    }

    /// <summary>"The next creature card you play this turn can be played as though it had flash."</summary>
    [Fact]
    public void The_next_creature_at_any_time()
    {
        var game = Start();
        var (first, second) = (Put(game, Creature("B", "{G}"), 0, Zone.Hand), Put(game, Creature("C", "{G}"), 0, Zone.Hand));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Assert.False(Castable(game, first, 1));
        Cast(game, "Scout's Warning");
        Assert.True(Castable(game, first, 1));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        Assert.False(Castable(game, second, 1));
    }

    /// <summary>"Whenever another villain and/or artifact you control enters": once for one that is both.</summary>
    [Fact]
    public void An_artifact_villain_enters_once()
    {
        var game = Start();
        Put(game, Cards.Named("HYDRA Assault Robot"), 0);
        Settle(game);
        Put(game, Cards.Named("HYDRA Assault Robot"), 0);
        Settle(game);
        Assert.Equal((19, true), (Life(game, P1), Cards.Named("HYDRA Assault Robot").Types.Contains("Artifact")));
    }

    /// <summary>"You may put a plains card or a creature card with mana value 3 or less from among the cards milled this way into your hand. If you don't, put a +1/+1 counter on this creature."</summary>
    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 1)]
    public void One_card_of_those_milled(bool willing, int taken, int counters)
    {
        var game = Start();
        _mine.Willing = willing;
        foreach (var card in new[] { Cards.Basic("Plains"), Creature("Small", "{1}"), Creature("Big", "{5}") })
            Put(game, card, 0, Zone.Library);
        var chaplain = Put(game, Cards.Named("Airlift Chaplain"), 0);
        Settle(game);
        Assert.Equal((taken, 3 - taken, counters), (game.State.Player(P0).Hand.Count, game.State.Player(P0).Graveyard.Count, game.State.Object(chaplain).CountersOf("+1/+1")));
        Assert.All(game.State.Player(P0).Hand, x => Assert.NotEqual("Big", game.State.Object(x).Card.Name));
    }

    /// <summary>"You may put a construct, robot, or vehicle card from your hand onto the battlefield": one of them.</summary>
    [Fact]
    public void One_card_of_three_kinds()
    {
        var game = Start();
        Put(game, Cards.Named("Dr. Eggman"), 0);
        var cards = new[] { "Construct", "Robot", "Vehicle", "Bear" }.Select(x => Put(game, Creature(x, "{1}", x), 0, Zone.Hand)).ToList();
        _theirs.Options.Enqueue(1);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal((1, Zone.Hand), (cards.Count(x => Where(game, x) == Zone.Battlefield), Where(game, cards[3])));
    }

    /// <summary>"Create a black lotus token. (It's a {0} artifact with …)", "create a spellgorger weird token. (it's a {2}{r} 2/2 weird creature with …)": what is in parentheses is what is made.</summary>
    [Fact]
    public void Tokens_called_by_a_cards_name()
    {
        var game = Start();
        var arzakon = Put(game, Cards.Named("Arzakon"), 0);
        game.Emit(new CountersChanged(arzakon, "loyalty", 4));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == arzakon && x.Text.Contains('3') && !x.Text.Contains("damage")), P0);
        Settle(game);
        var lotus = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal((0, true), (lotus.ManaValue, Of(game, lotus.Id).Colors.IsEmpty));

        game = Start();
        var saga = Put(game, Cards.Named("Ral and the Implicit Maze"), 0);
        Settle(game);
        foreach (var _ in Enumerable.Range(0, 2))
        {
            game.Emit(new CountersChanged(saga, "lore", 1));
            Settle(game);
        }
        var weird = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal((3, (2, 2)), (weird.ManaValue, Size(game, weird.Id)));
        Cast(game, "Divination");
        Assert.Equal((3, 3), Size(game, weird.Id));
        Put(game, Creature("Bear", "{1}"), 0);
        Assert.Equal((3, 3), Size(game, weird.Id));
    }

    /// <summary>"{this} is every creature type (even if this card isn't on the battlefield)."</summary>
    [Theory]
    [InlineData(Zone.Battlefield)]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Hand)]
    public void Every_type_wherever_it_is(Zone zone)
    {
        var game = Start();
        Assert.True(Of(game, Put(game, Cards.Named("Mistform Ultimus"), 0, zone)).IsOfNamedType("Goblin"));
    }

    /// <summary>"Affinity for artifact creatures": not for the other artifacts, nor the other creatures, nor the opponent's.</summary>
    [Fact]
    public void Affinity_for_artifact_creatures()
    {
        var game = Start();
        var urza = Put(game, Cards.Named("Urza, Chief Artificer"), 0, Zone.Hand);
        Put(game, Cards.Named("Bonesplitter"), 0);
        Put(game, Creature("Bear", "{1}"), 0);
        foreach (var owner in new[] { 0, 1 })
            Put(game, Creature("Golem", "{1}", "Golem") with { Types = ["Artifact", "Creature"] }, owner);
        // {3}{W}{U}{B}, one less.
        Assert.Equal((false, true), (CanCast(1), CanCast(2)));

        bool CanCast(int generic)
        {
            game.Emit(new PoolEmptied(P0));
            foreach (var color in new[] { Color.White, Color.Blue, Color.Black })
                game.Emit(new ManaAdded(P0, color, 1));
            game.Emit(new ManaAdded(P0, Color.Red, generic));
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == urza);
        }
    }

    /// <summary>"If ifrit has three or more lore counters on it, exile it, then return it to the battlefield (front face up)."</summary>
    [Fact]
    public void Returns_with_its_front_up()
    {
        var game = Start();
        var clive = Put(game, Cards.Named("Clive, Ifrit's Dominant // Ifrit, Warden of Inferno"), 0);
        _mine.Willing = false;
        Settle(game);
        game.Emit(new Transformed(clive));
        Assert.StartsWith("Ifrit", game.State.Object(clive).Card.Name);
        foreach (var lore in Enumerable.Range(game.State.Object(clive).CountersOf("lore") + 1, 2))
        {
            game.Emit(new CountersChanged(clive, "lore", 1));
            Settle(game);
        }
        game.Emit(new CountersChanged(clive, "lore", Math.Max(0, 3 - game.State.Object(clive).CountersOf("lore"))));
        Settle(game);
        var back = Assert.Single(game.State.Battlefield, x => x.Owner == P0 && x.Card.Name.StartsWith("Clive"));
        Assert.Equal((0, P0), (back.CountersOf("lore"), back.Controller));
    }
}
