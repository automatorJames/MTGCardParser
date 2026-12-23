namespace MTGEngine.Tests;

/// <summary>Sentences that say two things of one ("a land or a shrine card", "this and that"), read once with each and then joined: what each half does.</summary>
public sealed class JoinedThingsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public List<string> Said { get; } = [];
        public int Option { get; set; }
        public int Most { get; set; } = int.MaxValue;
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(Math.Max(targets.Min, Math.Min(targets.Max, Most)))),
            ChooseOne one => new DecisionResponse(Index: one.Options.FindIndex(x => Said.Any(s => x.Contains(s, StringComparison.OrdinalIgnoreCase))) is >= 0 and var said ? said : Math.Min(Option, one.Options.Count - 1)),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            YesNo => new DecisionResponse(Yes: true),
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

    static ObjectId Put(Game game, CardDefinition card, int owner = 0, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        return id;
    }

    static ObjectId Put(Game game, string name, int owner = 0, Zone zone = Zone.Battlefield) => Put(game, Cards.Named(name), owner, zone);

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Ready(Game game, PlayerId player)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(player, color, 9));
        game.Emit(new PriorityGiven(player));
    }

    static bool CanCast(Game game, ObjectId card, int player = 0)
    {
        Ready(game, new(player));
        return game.LegalActions(new(player)).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static void Cast(Game game, string name, int player = 0) => Cast(game, Cards.Named(name), player);

    static void Cast(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        Ready(game, new(player));
        game.Take(game.LegalActions(new(player)).OfType<CastSpell>().First(x => x.Card == spell), new(player));
        Settle(game);
    }

    static void Activate(Game game, ObjectId source, int which = 0)
    {
        game.Emit(new SummoningSicknessCleared(P0));
        Ready(game, P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(which), P0);
        Settle(game);
    }

    static CardDefinition Creature(string type, string cost = "{1}", int size = 2) => Cards.Vanilla("A " + type, cost, size, size, type);

    static void Attack(Game game, int player, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, new(player)));
        game.Emit(new AttackersDeclared(new(player), [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(new PlayerId(1 - player)))));
        Settle(game);
    }

    static IReadOnlySet<string> Keywords(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.ToHashSet();
    static int? Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;
    static EffectContext Now(Game game, ObjectId? source) => new(game, P0, source, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static CardDefinition Face(string card) => Cards.Named(card).Back;
    static int Cost(Game game, ObjectId card) => game.CostToCast(game.State.Object(card), P0, game.State.Object(card).Card.ManaCost, null).ManaValue;
    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;
    static Zone ZoneOf(Game game, string name) => game.State.Objects.Values.Last(x => x.Card.Name == name).Zone;

    /// <summary>"This creature and enchanted creature each get +1/+1 for each creature you control and +1/+1 for each aura you control": bestowed, the bearer has both.</summary>
    [Fact]
    public void So_much_for_each_of_two_things()
    {
        var game = Start();
        var eidolon = Put(game, "Eidolon of Countless Battles");
        Assert.Equal(1, Power(game, eidolon));
        var bear = Put(game, Creature("Bear"));
        Assert.Equal((2, 2), (Power(game, eidolon), Power(game, bear)));
        game.Emit(new Attached(Put(game, "Pacifism"), bear));
        Assert.Equal((3, 2), (Power(game, eidolon), Power(game, bear)));
    }

    /// <summary>"You may discard a card or sacrifice a land. if you do, draw two cards."</summary>
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 2)]
    public void A_card_or_a_land(int option, int lands, int hand)
    {
        var game = Start();
        var land = Put(game, "Mountain");
        Put(game, Creature("Bear"), 0, Zone.Hand);
        _mine.Option = option;
        Cast(game, "Highway Robbery");
        Assert.Equal((lands, hand + 1), (game.State.Battlefield.Count(x => x.Id == land), game.State.Player(P0).Hand.Count));
    }

    /// <summary>"Target enchanted creature or enchantment creature you control gets +1/+1 and gains trample": one creature gets both, and a creature that is neither isn't chosen.</summary>
    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Both_for_the_same_target(bool enchanted, int power)
    {
        var game = Start();
        Put(game, "Nyx Herald");
        var bear = Put(game, Creature("Bear"));
        if (enchanted)
            game.Emit(new Attached(Put(game, "Pacifism"), bear));
        _mine.Wanted.Add(TargetRef.Of(bear));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal((power, enchanted), (Power(game, bear), Keywords(game, bear).Contains("Trample")));
    }

    /// <summary>"If you control no permanents other than this enchantment and have no cards in hand": both.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Nothing_here_and_nothing_there(bool permanent, bool card, bool wins)
    {
        var game = Start();
        Put(game, "Barren Glory");
        if (permanent)
            Put(game, Creature("Bear"));
        if (card)
            Put(game, Creature("Bear"), 0, Zone.Hand);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(wins, game.State.Winner == P0);
    }

    /// <summary>"Any number of target creatures and all auras attached to them": not the auras of others.</summary>
    [Fact]
    public void Targets_and_what_is_attached_to_them()
    {
        var game = Start();
        var (one, two, spared) = (Put(game, Creature("Bear"), 1), Put(game, Creature("Ox"), 1), Put(game, Creature("Elk"), 1));
        var (on, off) = (Put(game, "Pacifism"), Put(game, "Pacifism"));
        game.Emit(new Attached(on, two));
        game.Emit(new Attached(off, spared));
        _mine.Wanted.AddRange([TargetRef.Of(one), TargetRef.Of(two)]);
        _mine.Most = 2;
        Cast(game, "Silence the Believers");
        Assert.Equal([spared, off], game.State.Battlefield.Select(x => x.Id).Where(x => x == one || x == two || x == spared || x == on || x == off));
    }

    /// <summary>"Any number of target enchanted creatures you control and up to one other target creature you control each deal damage equal to their power".</summary>
    [Fact]
    public void Each_of_two_groups_of_targets()
    {
        var game = Start();
        var (worn, bare, foe) = (Put(game, Creature("Bear")), Put(game, Creature("Ox", size: 3)), Put(game, Creature("Elk", size: 9), 1));
        game.Emit(new Attached(Put(game, "Pacifism"), worn));
        _mine.Wanted.AddRange([TargetRef.Of(worn), TargetRef.Of(bare), TargetRef.Of(foe)]);
        Cast(game, "Graceful Takedown");
        Assert.Equal(5, game.State.Object(foe).Damage);
    }

    /// <summary>"Destroy each nonland permanent without a fate counter on it, then remove all fate counters from all permanents."</summary>
    [Fact]
    public void Without_a_counter_on_it()
    {
        var game = Start();
        var (land, marked, bare) = (Put(game, "Mountain"), Put(game, Creature("Bear"), 1), Put(game, Creature("Ox"), 1));
        game.Emit(new CountersChanged(marked, "fate", 1));
        Activate(game, Put(game, "Oblivion Stone"), 1);
        Assert.Equal([land, marked], game.State.Battlefield.Select(x => x.Id).Where(x => x == land || x == marked || x == bare));
        Assert.Equal(0, game.State.Object(marked).CountersOf("fate"));
    }

    /// <summary>"Target player reveals their hand and the top card of their library. you choose a card revealed this way": either goes to the bottom.</summary>
    [Fact]
    public void Revealed_from_two_places()
    {
        var game = Start();
        foreach (var card in game.State.Player(P1).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        var held = Put(game, Creature("Bear"), 1, Zone.Hand);
        _mine.Wanted.AddRange([TargetRef.Of(P1), TargetRef.Of(held)]);
        Cast(game, "Psychotic Episode");
        Assert.Empty(game.State.Player(P1).Hand);
        Assert.Equal("A Bear", game.State.Object(game.State.Player(P1).Library[^1]).Card.Name);
    }

    /// <summary>"Discard a land card or shrine card".</summary>
    [Theory]
    [InlineData("Mountain", true)]
    [InlineData("Sanctum of Shattered Heights", true)]
    [InlineData("Lightning Bolt", false)]
    public void Discarded_of_either_kind(string card, bool can)
    {
        var game = Start();
        var shrine = Put(game, "Sanctum of Shattered Heights");
        Put(game, Creature("Bear"), 1);
        Put(game, card, 0, Zone.Hand);
        Ready(game, P0);
        Assert.Equal(can, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == shrine));
    }

    /// <summary>"Sacrifice this creature and any number of other non-eldrazi creatures: create a token for each creature sacrificed this way": this one counts too.</summary>
    [Fact]
    public void Itself_and_any_number_of_others()
    {
        var game = Start();
        var evangel = Put(game, "Emrakul's Evangel");
        Put(game, Creature("Bear"));
        Put(game, Creature("Ox"));
        Activate(game, evangel);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Horror")));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name is "A Bear" or "A Ox");
    }

    /// <summary>"Exile target creature … and all other creatures that player controls with the same name …, then … all cards with that name from their hand and graveyard."</summary>
    [Fact]
    public void One_and_all_like_it()
    {
        var game = Start();
        var bear = Put(game, Creature("Bear"), 1);
        Put(game, Creature("Bear"), 1);
        var (mine, ox) = (Put(game, Creature("Bear")), Put(game, Creature("Ox"), 1));
        Put(game, Creature("Bear"), 1, Zone.Hand);
        Put(game, Creature("Bear"), 1, Zone.Graveyard);
        _mine.Wanted.Add(TargetRef.Of(bear));
        Cast(game, "Legion's End");
        Assert.Equal([mine, ox], game.State.Battlefield.Select(x => x.Id).Where(x => x == mine || x == ox));
        Assert.Equal(4, game.State.Objects.Values.Count(x => x.Card.Name == "A Bear" && x.Zone == Zone.Exile));
    }

    /// <summary>"Has trample as long as you control a land creature or a land entered the battlefield under your control this turn."</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void As_long_as_either(int? owner, bool tramples)
    {
        var game = Start();
        var wrestlers = Put(game, "Earth Rumble Wrestlers");
        if (owner is { } whose)
            Put(game, "Mountain", whose);
        Assert.Equal((tramples ? 4 : 3, tramples), (Power(game, wrestlers), Keywords(game, wrestlers).Contains("Trample")));
    }

    /// <summary>"At the beginning of your end step, put a +1/+1 counter on this creature if a permanent was put into a graveyard from the battlefield this turn": asked as it resolves.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Asked_as_it_resolves(bool died, int counters)
    {
        var game = Start();
        var reaper = Put(game, Face("Invasion of Azgol // Ashen Reaper"));
        var bear = Put(game, Creature("Bear"));
        if (died)
            game.MoveToZone(bear, Zone.Graveyard);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(counters, game.State.Object(reaper).CountersOf("+1/+1"));
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;

    static void Clash(Game game, int attacker, bool firstStrike = false)
    {
        game.Emit(new StepBegan(Step.CombatDamage, new(attacker)));
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [firstStrike]);
        Settle(game);
    }

    /// <summary>"Whenever one or more creatures an opponent controls deal combat damage to you, that opponent gets a poison counter": one, for two of them.</summary>
    [Fact]
    public void One_for_two_attackers()
    {
        var game = Start();
        Put(game, "Norn's Decree");
        var attackers = new[] { Put(game, Creature("Bear"), 1), Put(game, Creature("Ox"), 1) };
        game.Emit(new TurnBegan(2, P1));
        Attack(game, 1, attackers);
        Clash(game, 1);
        Assert.Equal((16, 1, 0), (Life(game, P0), game.State.Player(P1).Poison, game.State.Player(P0).Poison));
    }

    /// <summary>"Exile all cards from all opponents' hands and graveyards": and none of yours.</summary>
    [Fact]
    public void All_cards_from_two_places()
    {
        var game = Start();
        foreach (var owner in new[] { 0, 1 })
        {
            Put(game, Creature("Bear"), owner, Zone.Hand);
            Put(game, Creature("Ox"), owner, Zone.Graveyard);
        }
        var ashiok = Put(game, "Ashiok, Nightmare Weaver");
        game.Emit(new CountersChanged(ashiok, "loyalty", 12));
        Interpreter.Execute(Cards.Named("Ashiok, Nightmare Weaver").Abilities.OfType<MTGRulesIR.Model.LoyaltyAbility>().Last().Effect, Now(game, ashiok));
        Assert.Equal((0, 0), (game.State.Player(P1).Hand.Count, game.State.Player(P1).Graveyard.Count));
        Assert.Equal((1, 1), (game.State.Player(P0).Hand.Count, game.State.Player(P0).Graveyard.Count));
    }

    /// <summary>"It can't be blocked this turn except by vehicles or by creatures with haste": a vehicle needs no haste.</summary>
    [Theory]
    [InlineData("Vehicle", true)]
    [InlineData("Bear", false)]
    public void The_last_words_are_of_the_last_thing(string type, bool blocks)
    {
        var game = Start();
        var runner = Put(game, Creature("Ox"));
        var blocker = Put(game, Creature(type), 1);
        _mine.Wanted.Add(TargetRef.Of(runner));
        Cast(game, "Fast // Furious");
        var (attacks, stops) = (game.State.Object(runner), game.State.Object(blocker));
        Assert.Contains("Haste", Keywords(game, runner));
        Assert.Equal(blocks, (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [Characteristics.Of(game.State, stops), stops, Characteristics.Of(game.State, attacks), attacks]));
    }

    /// <summary>"Look at the top four cards of your library, then put up to two of them back on top of your library in any order and the rest into your graveyard": the two put back stay there.</summary>
    [Fact]
    public void Looked_at_once()
    {
        var game = Start();
        var four = new[] { "Bear", "Ox", "Elk", "Dog" }.Select(x => Put(game, Creature(x), 0, Zone.Library)).ToList();
        var top = game.State.Player(P0).Library.Take(4).ToList();
        Assert.True(four.ToHashSet().SetEquals(top));
        var bargained = MTGRulesIR.Lowering.NodeWalker.Nodes(Cards.Named("Rowan's Grim Search").Abilities.OfType<MTGRulesIR.Model.SpellAbility>().First()).OfType<MTGRulesIR.Model.Conditional>().First();
        Interpreter.Execute(bargained.Then, Now(game, null));
        Assert.Equal(2, game.State.Player(P0).Graveyard.Count(four.Contains));
        Assert.Equal(2, game.State.Player(P0).Library.Take(2).Count(four.Contains));
    }

    /// <summary>"If a source would deal damage to that player or a permanent that player controls, it deals double that damage instead": the source itself does, and not to you.</summary>
    [Theory]
    [InlineData(1, 6)]
    [InlineData(0, 3)]
    public void It_deals_double_that_damage(int player, int lost)
    {
        var game = Start();
        var lightning = Put(game, "Lightning, Army of One");
        var elk = Put(game, Creature("Elk", size: 9), player);
        Attack(game, 0, lightning);
        Clash(game, 0, firstStrike: true);
        var before = Life(game, new(player));
        foreach (var target in new[] { TargetRef.Of(new PlayerId(player)), TargetRef.Of(elk) })
        {
            _mine.Wanted.Clear();
            _mine.Wanted.Add(target);
            Cast(game, "Lightning Bolt");
            Assert.Equal("Lightning Bolt", game.State.Object(game.Log.OfType<DamageDealt>().Last().Source.Value).Card.Name);
        }
        Assert.Equal((lost, lost), (before - Life(game, new(player)), game.State.Object(elk).Damage));
    }

    /// <summary>"During your turn, you and this creature have hexproof"; "during your turn, yuna and enchantment creatures you control have trample …".</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void During_your_turn_both(int turn, bool has)
    {
        var game = Start();
        var (breaker, yuna, bear) = (Put(game, "Gruul Spellbreaker"), Put(game, "Yuna, Hope of Spira"), Put(game, Creature("Bear")));
        game.Emit(new TurnBegan(turn + 2, new(turn)));
        game.Emit(new StepBegan(Step.Main1, new(turn)));
        Assert.Equal((has, has, false), (Keywords(game, breaker).Contains("Hexproof"), Keywords(game, yuna).Contains("Lifelink"), Keywords(game, bear).Contains("Lifelink")));
        var bolt = Put(game, "Lightning Bolt", 1, Zone.Hand);
        Put(game, Creature("Ox"), 1);
        _theirs.Wanted.Add(TargetRef.Of(P0));
        Ready(game, P1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        Assert.Equal(has ? 20 : 17, Life(game, P0));
    }

    /// <summary>"Whenever another villain and/or artifact you control enters": either, and not itself.</summary>
    [Theory]
    [InlineData("Villain", 0, 19)]
    [InlineData("Bear", 0, 20)]
    [InlineData("Villain", 1, 20)]
    public void Another_of_either_kind(string type, int owner, int life)
    {
        var game = Start();
        Put(game, "HYDRA Assault Robot");
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        Put(game, Creature(type), owner);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    /// <summary>"3 damage divided as you choose among one, two, or three target white and/or blue creatures": not a red one.</summary>
    [Theory]
    [InlineData("{W}", "{U}", true)]
    [InlineData("{R}", "{G}", false)]
    public void Divided_among_either_kind(string one, string other, bool can)
    {
        var game = Start();
        Put(game, Creature("Bear", one), 1);
        Put(game, Creature("Ox", other), 1);
        var spell = Put(game, "Ignite Disorder", 0, Zone.Hand);
        Assert.Equal(can, CanCast(game, spell));
        if (!can)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(3, game.Log.OfType<DamageDealt>().Sum(x => x.Amount));
        Assert.Equal(2, game.Log.OfType<DamageDealt>().Count());
    }

    /// <summary>"If this creature is tapped, put a flying, lifelink, or +1/+1 counter on it": one of the three.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void One_counter_of_three(bool tapped, int counters)
    {
        var game = Start();
        var model = Put(game, "Reluctant Role Model");
        if (tapped)
            game.Emit(new Tapped(model));
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);
        Assert.Equal(counters, new[] { "flying", "lifelink", "+1/+1" }.Sum(x => game.State.Object(model).CountersOf(x)));
    }

    /// <summary>"You may put a plains card or a creature card with mana value 3 or less from among the cards milled this way into your hand. if you don't, put a +1/+1 counter": one card, and no counter with it.</summary>
    [Theory]
    [InlineData("Plains", null, 1)]
    [InlineData("Bear", "{2}", 1)]
    [InlineData("Bear", "{3}{G}", 0)]
    public void One_of_the_milled_cards(string name, string cost, int hand)
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, cost is null ? Cards.Named(name) : Creature(name, cost), 0, Zone.Library);
        var chaplain = Put(game, "Airlift Chaplain");
        Settle(game);
        Assert.Equal((hand, 1 - hand), (game.State.Player(P0).Hand.Count, game.State.Object(chaplain).CountersOf("+1/+1")));
    }

    /// <summary>"Whenever godo attacks for the first time each turn, untap it and all samurai you control": not the other creatures.</summary>
    [Fact]
    public void Untap_it_and_all_of_a_kind()
    {
        var game = Start();
        var (godo, samurai, bear) = (Put(game, "Godo, Bandit Warlord"), Put(game, Creature("Samurai")), Put(game, Creature("Bear")));
        Settle(game);
        foreach (var one in new[] { godo, samurai, bear })
            game.Emit(new Tapped(one));
        Attack(game, 0, godo);
        Assert.Equal((false, false, true), (game.State.Object(godo).Tapped, game.State.Object(samurai).Tapped, game.State.Object(bear).Tapped));
    }

    /// <summary>"Equipped creature is a human or an angel".</summary>
    [Theory]
    [InlineData("Human", true)]
    [InlineData("Angel", true)]
    [InlineData("Bear", false)]
    public void One_kind_or_the_other(string type, bool vigilant)
    {
        var game = Start();
        var bearer = Put(game, Creature(type));
        game.Emit(new Attached(Put(game, "Bladed Bracers"), bearer));
        Assert.Equal((3, vigilant), (Power(game, bearer), Keywords(game, bearer).Contains("Vigilance")));
    }

    /// <summary>"Skeletons you control and other zombies you control": Death Baron itself is a zombie, and gets nothing.</summary>
    [Theory]
    [InlineData("Skeleton", 0, 3)]
    [InlineData("Zombie", 0, 3)]
    [InlineData("Bear", 0, 2)]
    [InlineData("Zombie", 1, 2)]
    public void One_group_and_another(string type, int owner, int power)
    {
        var game = Start();
        var baron = Put(game, "Death Baron");
        var one = Put(game, Creature(type), owner);
        Assert.Equal((2, power), (Power(game, baron), Power(game, one)));
        Assert.Equal(power == 3, Keywords(game, one).Contains("Deathtouch"));
    }

    /// <summary>"Each fungus and saproling you control has '{t}: add {g}'".</summary>
    [Theory]
    [InlineData("Fungus", 0, true)]
    [InlineData("Saproling", 0, true)]
    [InlineData("Bear", 0, false)]
    [InlineData("Fungus", 1, false)]
    public void Each_of_two_kinds(string type, int owner, bool taps)
    {
        var game = Start();
        Put(game, "Brightcap Badger // Fungus Frolic");
        var one = Put(game, Creature(type), owner);
        Assert.Equal(taps, Characteristics.Of(game.State, game.State.Object(one)).Abilities.Any(x => x is MTGRulesIR.Model.ActivatedAbility));
    }

    /// <summary>"Return target dragon creature card or ugin planeswalker card": one of either, and nothing else.</summary>
    [Theory]
    [InlineData("Dragon", true)]
    [InlineData("Bear", false)]
    public void A_card_of_either_kind_in_a_graveyard(string type, bool returned)
    {
        var game = Start();
        var haven = Put(game, "Haven of the Spirit Dragon");
        Put(game, Creature(type), 0, Zone.Graveyard);
        Ready(game, P0);
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == haven).ToList();
        if (offered.Count > 0)
            Activate(game, haven, offered.Count - 1);
        Assert.Equal(returned ? Zone.Hand : Zone.Graveyard, ZoneOf(game, "A " + type));
    }

    /// <summary>"Tap all untapped permanents of the chosen type target player controls, or untap all tapped permanents of that type that player controls".</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void One_thing_done_or_the_other(int option)
    {
        var game = Start();
        var (up, down) = (Put(game, Creature("Bear"), 1), Put(game, Creature("Ox"), 1));
        game.Emit(new Tapped(down));
        _mine.Wanted.Add(TargetRef.Of(P1));
        _mine.Said.AddRange(["creature", option == 0 ? "tap all untapped" : "untap"]);
        _mine.Option = option;
        Cast(game, "Turnabout");
        Assert.Equal((option == 0, option == 0), (game.State.Object(up).Tapped, game.State.Object(down).Tapped));
    }

    /// <summary>"Deals 2 damage to each attacking creature or … deals 2 damage to each blocking creature": one group, not both.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Each_of_one_group_or_each_of_the_other(int option)
    {
        var game = Start();
        var (attacker, blocker) = (Put(game, Creature("Bear")), Put(game, Creature("Ox"), 1));
        Attack(game, 0, attacker);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        _mine.Option = option;
        Cast(game, "Lava Storm");
        Assert.Equal((option == 1, option == 0), (game.State.Battlefield.Any(x => x.Id == attacker), game.State.Battlefield.Any(x => x.Id == blocker)));
    }

    /// <summary>"Each attacking creature and each blocking creature doesn't untap": those only.</summary>
    [Fact]
    public void Attackers_and_blockers_stay_tapped()
    {
        var game = Start();
        var (attacker, blocker, other) = (Put(game, Creature("Bear")), Put(game, Creature("Ox"), 1), Put(game, Creature("Elk"), 1));
        Attack(game, 0, attacker);
        game.Emit(new Tapped(attacker));
        game.Emit(new Tapped(other));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        Cast(game, "Spore Cloud");
        Assert.True(game.State.Object(blocker).Tapped);
        game.PlayTurn(P1);
        Assert.Equal((true, false), (game.State.Object(blocker).Tapped, game.State.Object(other).Tapped));
    }

    /// <summary>"A nonland permanent left the battlefield this turn or a spell was warped this turn": here the first, and without either nothing.</summary>
    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 20)]
    public void One_thing_happened_or_another(bool left, int life)
    {
        var game = Start();
        var alpharael = Put(game, "Alpharael, Stonechosen");
        var bear = Put(game, Creature("Bear"));
        Settle(game);
        if (left)
            game.Sacrifice(P0, bear);
        Attack(game, 0, alpharael);
        Assert.Equal(life, Life(game, P1));
    }

    /// <summary>"If you've cast a spell named peer through depths and a spell named reach through mists this turn": both, not one of them.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Both_spells_cast(bool both)
    {
        var game = Start();
        Put(game, Cards.Vanilla("The Unspeakable", "{6}{U}{U}{U}", 6, 7, "Spirit"), 0, Zone.Library);
        foreach (var name in both ? new[] { "Peer Through Depths", "Reach Through Mists" } : ["Reach Through Mists", "Reach Through Mists"])
            Cast(game, name);
        Cast(game, "Sift Through Sands");
        Assert.Equal(both, game.State.Battlefield.Any(x => x.Card.Name == "The Unspeakable"));
    }

    /// <summary>"Put up to x land cards from your hand and/or graveyard": x in all, from either.</summary>
    [Fact]
    public void So_many_from_both_zones_together()
    {
        var game = Start();
        foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Graveyard })
            Put(game, Cards.Basic("Mountain"), 0, zone);
        var rage = Put(game, "Worldsoul's Rage", 0, Zone.Hand);
        _mine.Wanted.Add(TargetRef.Of(P1));
        Ready(game, P0);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rage);
        game.Take(cast with { MaxX = 2 }, P0);
        Settle(game);
        var x = 20 - Life(game, P1);
        Assert.Equal(Math.Min(x, 3), game.State.Battlefield.Count(o => o.Card.Name == "Mountain"));
    }

    /// <summary>"If it's a land card or a creature card with mana value less than or equal to …": the bound is the creature's.</summary>
    [Theory]
    [InlineData("{1}", Zone.Battlefield)]
    [InlineData("{9}", Zone.Library)]
    [InlineData(null, Zone.Battlefield)]
    public void A_card_of_one_kind_or_a_small_one_of_another(string cost, Zone zone)
    {
        var game = Start();
        var nissa = Put(game, "Nissa, Steward of Elements");
        game.Emit(new CountersChanged(nissa, "loyalty", 3));
        var top = Put(game, cost is null ? Cards.Basic("Island") : Creature("Bear", cost), 0, Zone.Library);
        Ready(game, P0);
        Activate(game, nissa, 1);
        Assert.Equal(zone, game.State.Object(top)?.Zone ?? ZoneOf(game, cost is null ? "Island" : "A Bear"));
    }

    /// <summary>"Put a lore counter on target saga you control or remove one from it", "put a charge counter on this artifact or remove one from it".</summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 1)]
    public void Put_a_counter_or_remove_one(int option, int counters)
    {
        var game = Start();
        var choker = Put(game, "Jinxed Choker");
        game.Emit(new CountersChanged(choker, "charge", 2));
        _mine.Option = option;
        Activate(game, choker);
        Assert.Equal(counters, game.State.Object(choker).CountersOf("charge"));
    }

    /// <summary>"Exile cards from the top of your library until you exile a nonland permanent card. put that card onto the battlefield or into your hand".</summary>
    [Theory]
    [InlineData(0, Zone.Battlefield)]
    [InlineData(1, Zone.Hand)]
    public void Onto_the_battlefield_or_into_your_hand(int option, Zone zone)
    {
        var game = Start();
        var illuna = Put(game, "Illuna, Apex of Wishes");
        Put(game, Creature("Bear"), 0, Zone.Library);
        Put(game, Cards.Basic("Island"), 0, Zone.Library);
        _mine.Option = option;
        Interpreter.Execute(Cards.Named("Illuna, Apex of Wishes").Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Single().Effect, Now(game, illuna));
        Assert.Equal((zone, Zone.Exile), (ZoneOf(game, "A Bear"), ZoneOf(game, "Island")));
    }

    /// <summary>"Target opponent or planeswalker … that opponent or that planeswalker's controller": creatures of the one who lost it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void That_player_or_its_controller(bool planeswalker)
    {
        for (var turn = 0; turn < 6; turn++)
        {
            var game = Start();
            for (var i = 0; i < turn; i++)
                Interpreter.Execute(Cards.Named("Goblin Lyre").Abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Single().Effect, Now(game, null));
            game.Emit(new LifeChanged(P0, 20 - Life(game, P0), "set"));
            var nissa = Put(game, "Nissa, Steward of Elements", 1);
            game.Emit(new CountersChanged(nissa, "loyalty", 9));
            for (var i = 0; i < 3; i++)
                Put(game, Creature("Bear"), 1);
            _mine.Wanted.Add(planeswalker ? TargetRef.Of(nissa) : TargetRef.Of(P1));
            Activate(game, Put(game, "Goblin Lyre"));
            if (game.Log.OfType<MTGEngine.Core.ChoiceMade>().Last(x => x.Prompt == "flip").Choice == "won")
                continue;
            Assert.Equal(17, Life(game, P0));
            return;
        }
        Assert.Fail("Every flip was won.");
    }

    /// <summary>"Choose target nonland permanent you control and up to two target nonland permanents you don't control. destroy one of them at random": of all three.</summary>
    [Fact]
    public void One_of_them_at_random()
    {
        var game = Start();
        var efreet = Put(game, "Capricious Efreet");
        Put(game, Creature("Ox"), 1);
        Put(game, Creature("Elk"), 1);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Id == efreet || x.Card.Name is "A Ox" or "A Elk"));
    }

    /// <summary>"Noble creatures you control and lesson spells you control": the creatures, and not every creature.</summary>
    [Theory]
    [InlineData("Noble", true)]
    [InlineData("Bear", false)]
    public void Permanents_of_one_kind_and_spells_of_another(string type, bool lifelink)
    {
        var game = Start();
        Put(game, "Lo and Li, Twin Tutors");
        Assert.Equal(lifelink, Keywords(game, Put(game, Creature(type))).Contains("Lifelink"));
    }

    /// <summary>"The first instant or sorcery spell you cast each turn costs {u} less for each land you control with a flood counter on it".</summary>
    [Theory]
    [InlineData("Divination", 2)]
    [InlineData("Opt", 0)]
    public void The_first_of_either_kind(string name, int cost)
    {
        var game = Start();
        Put(game, "Eluge, the Shoreless Sea");
        var island = Put(game, Cards.Basic("Island"));
        game.Emit(new CountersChanged(island, "flood", 1));
        var spell = Put(game, name, 0, Zone.Hand);
        Assert.Equal(cost, Cost(game, spell));
    }

    /// <summary>"Each opponent who attacked you or a planeswalker you control this turn can't cast spells".</summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void Attacked_you_or_a_planeswalker(bool? planeswalker, bool can)
    {
        var game = Start();
        Put(game, Face("Unstable Glyphbridge // Sandswirl Wanderglyph"));
        var nissa = Put(game, "Nissa, Steward of Elements");
        game.Emit(new CountersChanged(nissa, "loyalty", 9));
        var bear = Put(game, Creature("Bear"), 1);
        game.Emit(new TurnBegan(2, P1));
        if (planeswalker is { } it)
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P1));
            game.Emit(new AttackersDeclared(P1, [bear], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bear, it ? TargetRef.Of(nissa) : TargetRef.Of(P0))));
            Settle(game);
        }
        game.Emit(new StepBegan(Step.Main2, P1));
        Assert.Equal(can, CanCast(game, Put(game, Creature("Ox"), 1, Zone.Hand), 1));
    }

    /// <summary>"A white permanent other than that creature or sorin".</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Other_than_this_or_that(bool third, int counters)
    {
        var game = Start();
        var sorin = Put(game, Face("Sorin of House Markov // Sorin, Ravenous Neonate"));
        game.Emit(new CountersChanged(sorin, "loyalty", 9));
        var knight = Put(game, Creature("Knight", "{W}"), 1);
        if (third)
            Put(game, Creature("Cleric", "{W}"));
        _mine.Wanted.Add(TargetRef.Of(knight));
        Ready(game, P0);
        Activate(game, sorin, game.LegalActions(P0).OfType<ActivateAbility>().Count(x => x.Source == sorin) - 1);
        Assert.Equal((P0, counters), (game.State.Object(knight).Controller, game.State.Object(knight).CountersOf("lifelink")));
    }

    /// <summary>"Your opponents can't cast spells or activate planeswalkers' loyalty abilities this turn".</summary>
    [Fact]
    public void Neither_spells_nor_loyalty_abilities()
    {
        var game = Start();
        var nissa = Put(game, "Nissa, Steward of Elements", 1);
        game.Emit(new CountersChanged(nissa, "loyalty", 3));
        var bear = Put(game, Creature("Bear"), 1, Zone.Hand);
        Cast(game, Face("Flamescroll Celebrant // Revel in Silence"));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.False(CanCast(game, bear, 1));
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == nissa);
    }

    /// <summary>"A +1/+1 counter on it for each other red creature you control and a +1/+1 counter on it for each other green creature you control": one that is both counts for both.</summary>
    [Theory]
    [InlineData("{R}", 1)]
    [InlineData("{R}{G}", 2)]
    [InlineData("{U}", 0)]
    public void Counted_for_each_of_two_things(string cost, int counters)
    {
        var game = Start();
        Put(game, Creature("Bear", cost));
        Cast(game, "Ulasht, the Hate Seed");
        Assert.Equal(counters, game.State.Battlefield.SingleOrDefault(x => x.Card.Name == "Ulasht, the Hate Seed")?.CountersOf("+1/+1") ?? 0);
    }

    /// <summary>"Exile a permanent you control or a card from your hand or graveyard", "each opponent exiles a card from their hand or a permanent they control": one, whichever it is.</summary>
    [Fact]
    public void One_from_here_or_there()
    {
        var game = Start();
        Put(game, "Lich's Mastery");
        Settle(game);
        for (var i = 0; i < 2; i++)
            Put(game, Creature("Bear"));
        Put(game, Creature("Ox"), 0, Zone.Hand);
        Put(game, Creature("Elk"), 0, Zone.Graveyard);
        _mine.Wanted.AddRange(game.State.Battlefield.Where(x => x.Card.Name == "A Bear").Select(x => TargetRef.Of(x.Id)));
        game.ChangeLife(P0, -2, "lose");
        Settle(game);
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
    }

    /// <summary>Costs {1} less with an artifact and {1} less with an enchantment: each for itself.</summary>
    [Theory]
    [InlineData(false, false, 4)]
    [InlineData(true, false, 3)]
    [InlineData(false, true, 3)]
    [InlineData(true, true, 2)]
    public void Each_amount_with_its_own_condition(bool artifact, bool enchantment, int cost)
    {
        var game = Start();
        if (artifact)
            Put(game, "Bladed Bracers");
        if (enchantment)
            Put(game, "Shadow of the Goblin");
        Assert.Equal(cost, Cost(game, Put(game, "Assassin's Ink", 0, Zone.Hand)));
    }

    /// <summary>"Destroy all dalek creatures and each of your opponents loses life …, or destroy all non-dalek creatures", the opponent choosing.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Both_things_or_the_other(int option)
    {
        var game = Start();
        var saga = Put(game, "Genesis of the Daleks");
        var (dalek, bear) = (Put(game, Creature("Dalek", size: 3)), Put(game, Creature("Bear"), 1));
        _theirs.Option = option;
        _mine.Wanted.Add(TargetRef.Of(P1));
        game.Emit(new CountersChanged(saga, "lore", 2));
        Settle(game);
        foreach (var made in game.State.Battlefield.Where(x => x.IsToken).ToList())
            game.MoveToZone(made.Id, Zone.Exile);
        var daleks = game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Dalek"));
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        Assert.Equal((option == 1, option == 0, option == 0 ? 20 - 3 * daleks : 20), (game.State.Battlefield.Any(x => x.Id == dalek), game.State.Battlefield.Any(x => x.Id == bear), Life(game, P1)));
    }
}
