using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose lines are read by the words another card says the same with, and of the wordings read beside them.</summary>
public sealed class SaidOtherwiseTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the option with <paramref name="says"/>; else takes the most, theirs first.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = wants.Split('|').ToList();
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    return DecisionResponse.Choose(Math.Max(0, says is null ? 0 : one.Options.FindIndex(x => x.Contains(says, StringComparison.OrdinalIgnoreCase))));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    static CardDefinition Bear => Creature("Test Bear");

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    static ObjectId Put(Game game, CardDefinition card) => Put(game, card, P0);

    static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Do(), second ?? new Do(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
    {
        var player = by ?? P0;
        var id = Put(game, card, player, Zone.Hand);
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static ObjectId Reach(Game game, string saga, int chapter)
    {
        var id = Put(game, saga);
        Settle(game);
        while (Counters(game, id, "lore") < chapter)
            Count(game, id, "lore", 1);
        return id;
    }

    /// <summary>"Exile up to three other target creatures from the battlefield and/or creature cards from graveyards": three in all.</summary>
    [Fact]
    public void Three_in_all_from_two_places()
    {
        var game = Start();
        ObjectId[] ids = [Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard)];
        Enter(game, "Angel of Serenity");
        Assert.Equal(3, ids.Count(x => In(game, x) == Zone.Exile));
    }

    [Theory]
    [InlineData(5, 18, 17)]
    [InlineData(4, 18, 18)]
    public void Half_x_down_and_half_x_up(int x, int theirs, int mine)
    {
        var game = Start(new Do("P1", number: x));
        Use(game, Put(game, "Banshee"));
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Five_times_x()
    {
        var game = Start(new Do("P1|Test Bear", number: 1));
        Cast(game, "Crackle with Power");
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("Descendant of Soramaro", 3)]
    [InlineData("Information Dealer", 1)]
    public void Looked_at_and_put_back(string name, int looked)
    {
        var game = Start();
        var it = Put(game, name);
        for (var i = 0; i < 3; i++) Put(game, Bear, P0, Zone.Hand);
        var top = game.State.Player(P0).Library;
        Use(game, it);
        var now = game.State.Player(P0).Library;
        Assert.Equal((40, 3), (now.Count, Hand(game)));
        Assert.Equal(top.Take(looked).OrderBy(x => x.Value), now.Take(looked).OrderBy(x => x.Value));
        Assert.Equal(top.Skip(looked), now.Skip(looked));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_a_player_who_attacked(bool attacked)
    {
        var game = Start(new Do("P1"));
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        if (attacked) Attack(game, bear);
        var card = Put(game, "Fire and Brimstone", P0, Zone.Hand);
        Assert.Equal(attacked, CanCast(game, card));
        if (!attacked) return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((16, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(Zone.Hand, true, false)]
    [InlineData(Zone.Hand, false, true)]
    [InlineData(Zone.Battlefield, false, false)]
    [InlineData(Zone.Graveyard, true, true)]
    public void Tapped_unless_revealed_or_controlled(Zone soldier, bool yes, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        Put(game, Creature("Trooper", type: "Soldier"), P0, soldier);
        Enter(game, "Fortified Beachhead");
        Assert.Equal(tapped, Assert.Single(game.State.Battlefield, x => x.Card.Name == "Fortified Beachhead").Tapped);
    }

    [Theory]
    [InlineData("Gelatinous Cube", 2, Zone.Graveyard)]
    [InlineData("Gelatinous Cube", 3, Zone.Exile)]
    [InlineData("Bronzebeak Foragers", 2, Zone.Graveyard)]
    [InlineData("Bronzebeak Foragers", 3, Zone.Exile)]
    public void Exiled_with_this_and_of_mana_value_x(string name, int x, Zone end)
    {
        var game = Start(new Do(number: x));
        var bear = Put(game, Bear, P1);
        // (Exiled by nothing of ours: never a target.)
        var other = Put(game, Bear, P1, Zone.Exile);
        var it = Enter(game, name);
        Assert.Equal(Zone.Exile, In(game, bear));
        Mana(game);
        foreach (var use in Abilities(game, it).Take(1))
        {
            game.Take(use, P0);
            Settle(game);
        }
        Assert.Equal((end, Zone.Exile), (In(game, bear), In(game, other)));
    }

    [Fact]
    public void Everything_with_the_counter()
    {
        var game = Start();
        var (marked, plain) = (Put(game, Bear, P1), Put(game, Bear, P1));
        var it = Enter(game, "Geyadrone Dihada");
        Count(game, marked, "corruption", 1);
        Count(game, it, "loyalty", 7);
        Use(game, it, "gain control of each");
        Assert.Equal((P0, P1), (game.State.Object(marked).Controller, game.State.Object(plain).Controller));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void No_damage_during_your_turn(bool mine)
    {
        var game = Start();
        var gideon = Enter(game, "Gideon Blackblade");
        var before = Counters(game, gideon, "loyalty");
        if (!mine) Next(game, P1);
        Hit(game, Put(game, Bear, P1), gideon, 2);
        Assert.Equal(mine ? before : before - 2, Counters(game, gideon, "loyalty"));
    }

    [Fact]
    public void Power_doubled_and_vigilance()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Creature("Mine", 3, 3)), Put(game, Bear, P1));
        var rhonas = Enter(game, "God-Eternal Rhonas");
        Assert.Equal(("6/3", true, "2/2", false, "5/5"), (PT(game, mine), Has(game, mine, "Vigilance"), PT(game, theirs), Has(game, theirs, "Vigilance"), PT(game, rhonas)));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, mine), Has(game, mine, "Vigilance")));
    }

    [Fact]
    public void Shuffled_in_from_the_graveyard()
    {
        var game = Start();
        var relic = Put(game, Thing("Relic", "{1}", "Artifact"), P1);
        var it = Put(game, "Kogla and Yidaro", P0, Zone.Hand);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 1, 40), (In(game, relic), Hand(game), Library(game)));
        Assert.Contains(In(game, it), new[] { Zone.Library, Zone.Hand });
    }

    [Fact]
    public void Hands_set_aside_until_the_end_step()
    {
        var game = Start();
        var jar = Put(game, "Magus of the Jar");
        var (mine, theirs) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Use(game, jar);
        Assert.Equal((7, 7, "Exile,Exile"), (Hand(game), Hand(game, P1), Zones(game, mine, theirs)));
        Begin(game, Step.End);
        Assert.Equal((1, 1, "Hand,Hand"), (Hand(game), Hand(game, P1), Zones(game, mine, theirs)));
    }

    [Fact]
    public void Three_times_x_life()
    {
        var game = Start(new Do(number: 2));
        for (var i = 0; i < 3; i++) Put(game, Creature("White", cost: "{W}"), P0, Zone.Hand);
        Use(game, Put(game, "Martyr of Sands"));
        Assert.Equal((26, 3), (Life(game), Hand(game)));
    }

    [Fact]
    public void As_many_creatures_as_were_exiled()
    {
        var game = Start();
        ObjectId[] old = [Put(game, Bear), Put(game, Bear)];
        ObjectId[] deep = [Top(game, Creature("Third")), Top(game, Creature("Second")), Top(game, "Plains"), Top(game, Creature("First"))];
        Cast(game, "Mass Polymorph");
        Assert.Equal(("Exile,Exile", "Library,Battlefield,Library,Battlefield"), (Zones(game, old), Zones(game, deep)));
    }

    [Fact]
    public void Its_damage_prevented_while_the_saga_stays()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var saga = Reach(game, "Old Fat Spider Can't See Me", 2);
        Hit(game, bear, P0, 2);
        Assert.Equal(20, Life(game));
        Hit(game, Put(game, Bear, P1), P0, 2);
        Assert.Equal(18, Life(game));
        Next(game, P1);
        Hit(game, bear, P0, 2);
        Assert.Equal(18, Life(game));
        Dies(game, saga);
        Hit(game, bear, P0, 2);
        Assert.Equal(16, Life(game));
    }

    [Theory]
    [InlineData("Parallectric Feedback")]
    [InlineData("Refuse // Cooperate")]
    public void The_target_spells_controller(string name)
    {
        var game = Start(new Do("Four"));
        Next(game, P1);
        Cast(game, Thing("Four", "{4}", "Artifact"), P1, settle: false);
        Cast(game, name);
        Assert.Equal((20, 16), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Each_other_creature_sacrificed()
    {
        var game = Start();
        var it = Put(game, "Plague Reaver");
        ObjectId[] ids = [Put(game, Bear), Put(game, Bear), Put(game, Bear, P1), it];
        Begin(game, Step.End, P1);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, ids));
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, ids));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Only_a_player_who_lost_life(bool lost, int life)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Rix Maadi Guildmage");
        if (lost) Hit(game, it, P1, 2, false);
        Mana(game);
        foreach (var use in Abilities(game, it).Where(x => x.Text.Contains("who lost life", StringComparison.OrdinalIgnoreCase)))
        {
            game.Take(use, P0);
            Settle(game);
        }
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Runic Repetition")]
    [InlineData("Sorceress's Schemes")]
    public void Exiled_cards_with_flashback(string name)
    {
        var game = Start();
        var (mine, plain, theirs) = (Put(game, "Think Twice", P0, Zone.Exile), Put(game, "Shock", P0, Zone.Exile), Put(game, "Think Twice", P1, Zone.Exile));
        Cast(game, name);
        Assert.Equal("Hand,Exile,Exile", Zones(game, mine, plain, theirs));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Another_poison_counter_unless_paid(bool pays, int poison)
    {
        var game = Start();
        Hit(game, Put(game, "Sabertooth Cobra"), P1, 2);
        Assert.Equal(1, game.State.Player(P1).CountersOf("poison"));
        Mana(game, 4, P1);
        game.Emit(new PriorityGiven(P1));
        if (pays) game.Take(Assert.Single(game.LegalActions(P1).OfType<PayBeforehand>()), P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(poison, game.State.Player(P1).CountersOf("poison"));
    }

    [Fact]
    public void From_the_battlefield_and_from_graveyards()
    {
        var game = Start();
        var (small, big, land) = (Put(game, Bear, P1), Put(game, Creature("Big", cost: "{4}"), P1), Put(game, "Forest"));
        var (buried, deep) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Creature("Big", cost: "{4}"), P0, Zone.Graveyard));
        Cast(game, "Shadows' Verdict");
        Assert.Equal("Exile,Battlefield,Battlefield,Exile,Graveyard", Zones(game, small, big, land, buried, deep));
    }

    [Fact]
    public void Equipment_attached_to_the_enchanted_creature()
    {
        var game = Start();
        var bear = Put(game, Bear);
        ObjectId[] equipment = [Put(game, "Bonesplitter"), Put(game, "Bonesplitter")];
        var theirs = Put(game, "Bonesplitter", P1);
        Cast(game, "Super-Soldier Serum");
        Attack(game, bear);
        Assert.Equal([bear, bear, null], equipment.Append(theirs).Select(x => game.State.Object(x).AttachedTo));
    }

    [Fact]
    public void Each_of_four_power_or_greater()
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Four", 4, 4));
        Put(game, Creature("Five", 5, 5));
        Put(game, Creature("Three", 3, 3));
        Put(game, Creature("Theirs", 6, 6), P1);
        var foe = Put(game, Creature("Foe", 1, 30), P1);
        Reach(game, "The Bears of Littjara", 3);
        // (And the shapeshifter of the first chapter, a 4/4 since the second.)
        Assert.Equal(13, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 1)]
    public void Half_x_food_rounded_up(int x, int food)
    {
        var game = Start(new Do(number: x));
        Cast(game, "The Goose Mother");
        Assert.Equal(food, Tokens(game).Count);
        Assert.Equal(x, Counters(game, game.Find("The Goose Mother", Zone.Battlefield).Id));
    }

    [Fact]
    public void Two_turns_for_one_player()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Time Stretch");
        Assert.Equal([P1, P1], game.ExtraTurns);
    }

    [Fact]
    public void Cant_attack_in_its_controllers_next_turn()
    {
        var game = Start();
        var (wall, foe) = (Put(game, "Wall of Dust"), Put(game, Creature("Foe", 1, 9), P1));
        bool Can() => !Now(game, foe).Cant("Attack") && !(bool)typeof(Game).GetMethod("AttackForbidden", Hidden).Invoke(game, [Now(game, foe), foe, null, (TargetRef?)TargetRef.Of(P0)]);
        Next(game, P1);
        Assert.True(Can());
        Attack(game, foe);
        Block(game, (wall, foe));
        Next(game, P0);
        Next(game, P1);
        Assert.False(Can());
        Next(game, P0);
        Next(game, P1);
        Assert.True(Can());
    }

    [Fact]
    public void Half_x_life_and_half_x_cards_as_its_cast()
    {
        var game = Start(new Do(number: 5));
        Cast(game, "Hydroid Krasis");
        Assert.Equal((22, 2), (Life(game), Hand(game)));
    }

    [Fact]
    public void Destroyed_unless_its_controller_pays()
    {
        foreach (var pays in new[] { true, false })
        {
            var game = Start(second: new Do(yes: pays));
            var bird = Put(game, "Giant Albatross");
            var (hitter, idle) = (Put(game, Bear, P1), Put(game, Bear, P1));
            Mana(game);
            Hit(game, hitter, bird, 1);
            Assert.Equal((pays ? 18 : 20, pays ? "Battlefield,Battlefield" : "Graveyard,Battlefield"), (Life(game, P1), Zones(game, hitter, idle)));
        }
    }

    [Fact]
    public void A_counter_from_each_of_some()
    {
        var game = Start();
        var garnet = Put(game, "Garnet, Princess of Alexandria");
        ObjectId[] sagas = [Reach(game, "The Bears of Littjara", 2), Reach(game, "The Bears of Littjara", 1)];
        Attack(game, garnet);
        Assert.Equal((1, 0, 2), (Counters(game, sagas[0], "lore"), Counters(game, sagas[1], "lore"), Counters(game, garnet)));
    }

    [Fact]
    public void A_loyalty_counter_from_each_of_some()
    {
        var game = Start();
        var chandra = Enter(game, "Chandra, Legacy of Fire");
        var gideon = Enter(game, "Gideon Blackblade");
        Put(game, Bear);
        var (a, b) = (Counters(game, chandra, "loyalty"), Counters(game, gideon, "loyalty"));
        Use(game, chandra, "[0]");
        Assert.Equal((a - 1, b - 1, 2), (Counters(game, chandra, "loyalty"), Counters(game, gideon, "loyalty"), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
    }

    [Fact]
    public void Two_back_and_the_rest_to_the_bottom()
    {
        var game = Start();
        ObjectId[] ids = [Put(game, Bear, P1), Put(game, Bear)];
        var saga = Reach(game, "Vault 13: Dweller's Journey", 1);
        Assert.Equal("Exile,Exile", Zones(game, ids));
        Count(game, saga, "lore", 1);
        Count(game, saga, "lore", 1);
        Assert.Equal("Battlefield,Battlefield", Zones(game, ids));
        Assert.Equal([P1, P0], ids.Select(x => game.State.Object(x).Controller));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void Ashiok_puts_a_nightmare(int x)
    {
        var game = Start(new Do(number: x));
        for (var i = 0; i < 3; i++) Top(game, Bear, P1);
        var ashiok = Enter(game, "Ashiok, Nightmare Weaver");
        Use(game, ashiok, "exile the top three");
        Assert.Equal(3, game.State.Objects.Values.Count(o => o.Zone == Zone.Exile));
        Next(game, P1);
        Next(game, P0);
        Use(game, ashiok, "nightmare");
        var mine = game.BattlefieldOf(0).Where(o => o.Card.Name == "Test Bear").ToList();
        Assert.Equal(x == 2 ? 1 : 0, mine.Count);
        Assert.All(mine, o => Assert.Contains("Nightmare", Now(game, o.Id).Subtypes));
    }

    [Fact]
    public void Exiled_with_warp()
    {
        var game = Start(new Do(says: "warp"));
        var (warped, plain) = (Put(game, "Timeline Culler", P1, Zone.Exile), Put(game, Bear, P1, Zone.Exile));
        Enter(game, "Blade of the Swarm");
        Assert.Equal("Library,Exile", Zones(game, warped, plain));
        Assert.Equal(warped, game.State.Player(P1).Library[^1]);
    }

    [Fact]
    public void Two_mana_among_three_colors()
    {
        var game = Start();
        Put(game, "Relic of Sauron");
        Assert.False(game.PayMana(P0, ManaCost.Parse("{G}")));
        Assert.True(game.PayMana(P0, ManaCost.Parse("{B}{B}")));
    }
}
