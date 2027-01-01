using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose shape of ability no other test has. What must happen is taken from the card and the rules.</summary>
public sealed class UntestedShapesTests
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

    [Theory]
    [InlineData(false, 1, 1, 40)]
    [InlineData(true, 1, 1, 39)]
    [InlineData(true, 0, 0, 40)]
    public void Wandering_Champion_draws_only_for_a_discard(bool red, int held, int hand, int library)
    {
        var game = Start();
        var champion = Put(game, "Wandering Champion");
        if (red) Put(game, Creature("Red", cost: "{R}") , P0);
        for (var i = 0; i < held; i++) Put(game, Bear, P0, Zone.Hand);
        Hit(game, champion, P1, 3);
        Assert.Equal((hand, library), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Skywarp_Skaab_exiles_two_or_none(int graves, int drawn)
    {
        var game = Start();
        for (var i = 0; i < graves; i++) Put(game, Bear, P0, Zone.Graveyard);
        Enter(game, "Skywarp Skaab");
        Assert.Equal((drawn, graves == 2 ? 0 : 1), (Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Creature", true, 20, 0)]
    [InlineData("Creature", false, 18, 1)]
    [InlineData("Artifact", true, 18, 1)]
    public void Braids_drains_who_doesnt_sacrifice_one_of_the_type(string theirs, bool yes, int life, int drawn)
    {
        var game = Start(new Do("Mine"), new Do(yes: yes));
        Put(game, "Braids, Arisen Nightmare");
        Put(game, Creature("Mine"), P0);
        var it = Put(game, Thing("Theirs", "{1}", theirs), P1);
        Begin(game, Step.End);
        Assert.Equal((life, drawn, life == 20 ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(0, 0)]
    public void Wolf_of_Devils_Breach_deals_the_discarded_cards_mana_value(int held, int damage)
    {
        var game = Start();
        var wolf = Put(game, "Wolf of Devil's Breach");
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        for (var i = 0; i < held; i++) Put(game, Thing("Four", "{4}", "Artifact"), P0, Zone.Hand);
        Mana(game);
        Attack(game, wolf);
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Plains", 0)]
    public void Salt_Vampire_has_them_draw_for_the_card_exiled(string held, int drawn)
    {
        var game = Start();
        var card = Put(game, held == "Plains" ? Named("Plains") : Bear, P1, Zone.Hand);
        Enter(game, "Salt Vampire");
        Assert.Equal((drawn == 1 ? Zone.Exile : Zone.Hand, 40 - drawn, 1), (In(game, card), Library(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData(5, 1, 4)]
    [InlineData(0, 0, 0)]
    public void Noosegraf_Mob_makes_a_Zombie_for_a_counter_removed(int counters, int zombies, int left)
    {
        var game = Start(new Do("P1"));
        var mob = Enter(game, "Noosegraf Mob");
        Assert.Equal("5/5", PT(game, mob));
        if (counters == 0) Put(game, "Glorious Anthem");
        Count(game, mob, "+1/+1", counters - 5);
        Cast(game, "Lightning Bolt");
        Assert.Equal((zombies, left), (Tokens(game).Count, Counters(game, mob)));
    }

    [Theory]
    [InlineData(2, 0, 20)]
    [InlineData(4, 3, 17)]
    public void Nazar_needs_all_three_counters(int counters, int hand, int life)
    {
        var game = Start();
        var nazar = Enter(game, "Nazar, the Velvet Fang");
        Count(game, nazar, "feeding", counters);
        Attack(game, nazar);
        Assert.Equal((hand, life, counters - hand), (Hand(game), Life(game), Counters(game, nazar, "feeding")));
    }

    [Fact]
    public void Bramble_Sovereign_gives_the_copy_to_the_creatures_controller()
    {
        var game = Start();
        Put(game, "Bramble Sovereign");
        Mana(game, 2);
        Put(game, Creature("Foe"), P1);
        Settle(game);
        Assert.Equal((2, 0), (On(game, "Foe", P1), On(game, "Foe")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Garruk_Savage_Herald_puts_anything_else_on_the_bottom(bool creature)
    {
        var game = Start();
        var garruk = Enter(game, "Garruk, Savage Herald");
        var top = Top(game, creature ? Bear : Thing("Rock", "{1}", "Artifact"));
        Use(game, garruk, "reveal the top");
        Assert.Equal(creature ? (Zone.Hand, false) : (Zone.Library, true), (In(game, top), game.P0().Library.Last() == top));
    }

    [Fact]
    public void Vivien_on_the_Hunt_fetches_one_more_than_what_was_sacrificed()
    {
        var game = Start(new Do("Fodder|Two|Four|Three"));
        var vivien = Enter(game, "Vivien on the Hunt");
        Put(game, Creature("Fodder", cost: "{1}{G}"), P0);
        var ids = new[] { Top(game, Creature("Two", cost: "{2}")), Top(game, Creature("Three", cost: "{3}")), Top(game, Creature("Four", cost: "{4}")) };
        Use(game, vivien, "sacrifice a creature");
        Assert.Equal("Library,Battlefield,Library", Zones(game, ids));
    }

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(2, 1, true)]
    public void Aetherstorm_Roc_pays_two_energy(int energy, int counters, bool tapped)
    {
        var game = Start();
        var roc = Put(game, "Aetherstorm Roc");
        game.Emit(new EnergyChanged(P0, energy));
        var foe = Put(game, Creature("Foe"), P1);
        Settle(game);
        game.Emit(new EnergyChanged(P0, energy - game.P0().Energy));
        Attack(game, roc);
        Assert.Equal((counters, tapped), (Counters(game, roc), game.State.Object(foe).Tapped));
    }

    [Fact]
    public void Vigil_for_the_Lost_gains_the_X_paid()
    {
        var game = Start(new Do(number: 3));
        Put(game, "Vigil for the Lost");
        var bear = Put(game, Bear, P0);
        Mana(game, 1);
        Dies(game, bear);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Repeat_Offender_is_suspected_first_and_grows_after()
    {
        var game = Start();
        var it = Put(game, "Repeat Offender");
        Use(game, it);
        Assert.Equal((0, true), (Counters(game, it), Has(game, it, "Menace")));
        Use(game, it);
        Assert.Equal((1, true), (Counters(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 0, 2)]
    public void Laccolith_Grunt_deals_its_damage_elsewhere(bool yes, int other, int blocker)
    {
        var game = Start(new Do("Other", yes: yes));
        var grunt = Put(game, "Laccolith Grunt");
        var a = Put(game, Creature("Other", 2, 9), P1);
        var b = Put(game, Creature("Wall", 0, 9), P1);
        Attack(game, grunt);
        Block(game, (b, grunt));
        Clash(game);
        Assert.Equal((other, blocker), (game.State.Object(a).Damage, game.State.Object(b).Damage));
    }

    [Fact]
    public void Fetid_Gargantua_triggers_once_for_several_counters()
    {
        var game = Start();
        var it = Put(game, "Fetid Gargantua");
        Count(game, it, "+1/+1", 3);
        Assert.Equal((2, 18), (Hand(game), Life(game)));
    }

    [Fact]
    public void Deepfathom_Echo_is_a_copy_until_end_of_turn()
    {
        var game = Start(new Do("Big"));
        var echo = Put(game, "Deepfathom Echo");
        Put(game, Creature("Big", 7, 7), P0);
        Put(game, Creature("Foe", 9, 9), P1);
        Begin(game, Step.BeginCombat);
        Assert.Equal(("7/7", 1), (PT(game, echo), Hand(game)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, echo));
    }

    [Theory]
    [InlineData(true, "6/4", Zone.Graveyard)]
    [InlineData(false, "2/4", Zone.Battlefield)]
    public void Attack_in_the_Box_is_sacrificed_for_the_bonus(bool yes, string pt, Zone ends)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Attack-in-the-Box");
        Attack(game, it);
        Assert.Equal((pt, Zone.Battlefield), (PT(game, it), In(game, it)));
        Begin(game, Step.End);
        Assert.Equal(ends, In(game, it));
    }

    [Theory]
    [InlineData("Elf", 1)]
    [InlineData("Bear", 0)]
    public void Winnower_Patrol_grows_for_kin_only(string type, int counters)
    {
        var game = Start();
        var it = Put(game, "Winnower Patrol");
        Top(game, Creature("Top", type: type));
        Begin(game, Step.Upkeep);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Hikari_is_away_until_the_end_step()
    {
        var game = Start();
        var it = Put(game, "Hikari, Twilight Guardian");
        Cast(game, Creature("Ghost", type: "Spirit"));
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Hikari, Twilight Guardian"));
    }

    [Fact]
    public void Academy_Rector_is_exiled_and_finds_an_enchantment()
    {
        var game = Start();
        var it = Put(game, "Academy Rector");
        Top(game, Bear);
        Top(game, "Glorious Anthem");
        Dies(game, it);
        Assert.Equal((Zone.Exile, 1), (In(game, it), On(game, "Glorious Anthem")));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Puppet_Master_returns_the_creature_and_for_mana_itself(bool pays, Zone ends)
    {
        var game = Start(new Do("Foe", yes: pays));
        var foe = Put(game, Creature("Foe"), P1);
        var aura = Cast(game, "Puppet Master");
        Mana(game);
        Dies(game, foe);
        Assert.Equal((1, Zone.Hand, ends), (Hand(game, P1), In(game, foe), In(game, aura)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Roots_of_Wisdom_draws_only_when_it_cant_return(bool land)
    {
        var game = Start();
        var tops = new[] { Top(game, Bear), Top(game, Bear), land ? Top(game, "Forest") : Top(game, Bear) };
        Cast(game, "Roots of Wisdom");
        Assert.Equal((1, land ? 3 : 4, land ? Zone.Hand : Zone.Graveyard), (Hand(game), 43 - Library(game), In(game, tops[2])));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sigil_of_the_New_Dawn_returns_a_creature_of_yours(bool mine)
    {
        var game = Start();
        Put(game, "Sigil of the New Dawn");
        var it = Put(game, Bear, mine ? P0 : P1);
        game.Emit(new ControlChanged(it, P0));
        Mana(game);
        Dies(game, it);
        Assert.Equal(mine ? Zone.Hand : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void The_End_draws_for_the_hands_cards_only()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1);
        var rest = new[] { Put(game, Creature("Foe"), P1, Zone.Hand), Put(game, Creature("Foe"), P1, Zone.Hand), Put(game, Creature("Foe"), P1, Zone.Graveyard), Top(game, Creature("Foe"), P1) };
        Cast(game, "The End");
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile", 2), (Zones(game, [foe, .. rest]), Hand(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Voracious_Fell_Beast_makes_food_for_what_was_sacrificed(int theirs)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Enter(game, "Voracious Fell Beast");
        Assert.Equal((theirs, 0), (Tokens(game).Count, On(game, "Test Bear", P1)));
    }

    [Fact]
    public void Song_of_Blood_counts_the_creature_cards_milled()
    {
        var game = Start();
        Top(game, Bear); Top(game, Bear); Top(game, "Forest"); Top(game, Bear);
        var bear = Put(game, Bear, P0);
        Cast(game, "Song of Blood");
        Attack(game, bear);
        Assert.Equal("5/2", PT(game, bear));
    }

    [Fact]
    public void Misty_Knight_counts_the_discard_that_paid()
    {
        var game = Start();
        var it = Put(game, "Misty Knight, Hero for Hire");
        var twin = Put(game, "Misty Knight, Hero for Hire", P1);
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Hand);
        Use(game, it);
        Assert.Equal(2, Hand(game));
        game.Emit(new Untapped(it));
        Use(game, it);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Thousand_Year_Storm_copies_for_the_spells_before()
    {
        var game = Start(new Do("P1"));
        Put(game, "Thousand-Year Storm");
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
        Cast(game, Bear);
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(2, Life(game, P1));
    }

    [Fact]
    public void Hostility_makes_an_Elemental_for_each_damage()
    {
        var game = Start(new Do("P1"));
        Put(game, "Hostility");
        Cast(game, "Lightning Bolt");
        Assert.Equal((20, 3), (Life(game, P1), Tokens(game).Count));
        Assert.True(Has(game, Tokens(game)[0].Id, "Haste"));
    }

    [Fact]
    public void Caller_of_the_Claw_counts_nontoken_creatures_put_into_your_graveyard()
    {
        var game = Start();
        Dies(game, Put(game, Bear, P0)); Dies(game, Put(game, Bear, P0)); Dies(game, Put(game, Bear, P1));
        Put(game, Bear, P0, Zone.Graveyard);
        Enter(game, "Caller of the Claw");
        Assert.Equal(2, Tokens(game).Count);
        Next(game, P1);
        Enter(game, "Caller of the Claw");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Urborg_Justice_counts_your_dead()
    {
        var game = Start();
        Dies(game, Put(game, Bear, P0)); Dies(game, Put(game, Bear, P0)); Dies(game, Put(game, Bear, P1));
        foreach (var i in new int[4]) Put(game, Bear, P1);
        Cast(game, "Urborg Justice");
        Assert.Equal(2, On(game, "Test Bear", P1));
    }

    [Fact]
    public void Mind_Maggots_takes_two_counters_a_card()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Hand);
        Put(game, "Forest", P0, Zone.Hand);
        var it = Enter(game, "Mind Maggots");
        Assert.Equal((6, 1), (Counters(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Selvala's Enforcer")]
    [InlineData("Phabine, Boss's Confidant")]
    [InlineData("Cutthroat Negotiator")]
    public void Parley_counts_each_players_card_and_all_draw(string name)
    {
        var game = Start();
        var mine = Top(game, Bear);
        var it = Enter(game, name);
        if (name[0] == 'P') Begin(game, Step.BeginCombat);
        if (name[0] == 'C') Attack(game, it);
        Assert.Equal((1, 1, Zone.Hand), (Hand(game), Hand(game, P1), In(game, mine)));
        if (name[0] == 'S') Assert.Equal(1, Counters(game, it));
        else Assert.Single(Tokens(game));
        if (name[0] == 'P') Assert.Equal("2/2", PT(game, Tokens(game)[0].Id));
        if (name[0] == 'C') Assert.True(Tokens(game)[0].Tapped);
    }

    [Fact]
    public void Coalition_Relic_gives_a_mana_for_each_counter()
    {
        var game = Start();
        var it = Put(game, "Coalition Relic");
        Count(game, it, "charge", 3);
        Begin(game, Step.Main1);
        Assert.Equal((3, 0), (game.P0().Pool.Total, Counters(game, it, "charge")));
    }

    [Fact]
    public void Charge_Across_the_Araba_counts_the_Plains_returned()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, "Plains");
        Put(game, "Forest");
        var bear = Put(game, Bear, P0);
        Cast(game, "Charge Across the Araba");
        Assert.Equal(("5/5", 3), (PT(game, bear), Hand(game)));
    }

    [Fact]
    public void Midnight_Ritual_makes_a_Zombie_for_each_card_exiled()
    {
        var game = Start(new Do(number: 2));
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Midnight Ritual");
        Assert.Equal((2, 2), (Tokens(game).Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Blood Money", 3)]
    [InlineData("March of Souls", 2)]
    public void For_each_destroyed_this_way(string name, int mine)
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, Bear, P0); Put(game, Bear, P1); Put(game, "Darksteel Colossus", P1);
        Cast(game, name);
        Assert.Equal((mine, name[0] == 'M' ? 1 : 0), (Tokens(game).Count, Tokens(game, P1).Count));
        if (name[0] == 'B') Assert.True(Tokens(game)[0].Tapped);
    }

    [Fact]
    public void Righteous_Fury_gains_two_for_each()
    {
        var game = Start();
        foreach (var i in new int[2]) game.Emit(new Tapped(Put(game, Bear, P1))); Put(game, Bear, P0);
        Cast(game, "Righteous Fury");
        Assert.Equal((24, 0, 1), (Life(game), On(game, "Test Bear", P1), On(game, "Test Bear")));
    }

    [Fact]
    public void Dig_Deep_and_Lock_and_Load_count()
    {
        var game = Start(new Do("Mine|P1"));
        var mine = Put(game, Creature("Mine"), P0); Top(game, Bear); Top(game, Bear); Top(game, "Lightning Bolt");
        Cast(game, "Lightning Bolt"); Cast(game, "Lightning Bolt", P1);
        Cast(game, "Lock and Load");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Reprocess_and_Sink_into_Takenuma_take_any_number()
    {
        var game = Start(new Do("P1"));
        Put(game, Bear, P0); Put(game, "Swamp"); Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Cast(game, "Reprocess");
        Assert.Equal((3, 0), (Hand(game), game.BattlefieldOf(0).Count()));
        game = Start(new Do("P1|Swamp"));
        Put(game, "Swamp"); Put(game, "Swamp"); Put(game, "Forest"); foreach (var i in new int[3]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Sink into Takenuma");
        Assert.Equal((2, 1, 1), (Hand(game), Hand(game, P1), game.BattlefieldOf(0).Count()));
    }

    [Fact]
    public void The_Story_Circle_investigates_twice_for_each()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Hand);
        var it = Put(game, "Tamiyo Meets the Story Circle"); Count(game, it, "lore", 1 - Counters(game, it, "lore")); Settle(game);
        var before = Tokens(game).Count; var hand = Hand(game);
        Count(game, it, "lore", 1); Settle(game);
        Assert.Equal((0, 2 * hand), (Hand(game), Tokens(game).Count - before));
    }

    [Fact]
    public void Woodvine_Elemental_and_Scent_of_Brine()
    {
        var game = Start();
        var it = Put(game, "Woodvine Elemental"); var pt = Now(game, it).Power; Top(game, Bear); Top(game, Bear, P1);
        Attack(game, it);
        Assert.Equal((pt + 2, 1, 1), (Now(game, it).Power, Hand(game), Hand(game, P1)));
        game = Start(second: new Do("P0"));
        foreach (var i in new int[25]) Put(game, Creature("Blue", cost: "{U}"), P0, Zone.Hand);
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Scent of Brine");
        Assert.Equal((Zone.Graveyard, 20), (In(game, bolt), Life(game)));
    }

    [Fact]
    public void Slumbering_Walker_when_you_do()
    {
        var game = Start();
        var it = Put(game, "Slumbering Walker"); var dead = Put(game, Bear, P0, Zone.Graveyard); Count(game, it, "-1/-1", 1 - Counters(game, it, "-1/-1"));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, 0), (In(game, dead), Counters(game, it, "-1/-1")));
        Dies(game, dead);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Theory]
    [InlineData("Angelic Renewal")]
    [InlineData("Sigil of the New Dawn")]
    [InlineData("Nim Deathmantle")]
    [InlineData("Dermoplasm")]
    [InlineData("Ziatora, the Incinerator")]
    [InlineData("Neyam Shai Murad")]
    public void You_may_and_if_you_do(string name)
    {
        var game = Start(new Do("P1|Mine"), new Do("Bait"));
        var it = Put(game, name); var mine = Put(game, Creature("Mine", 4, 4), P0);
        if (name[0] == 'A') { Dies(game, mine); Assert.Equal("Graveyard,Battlefield", Zones(game, it, mine)); }
        if (name[0] == 'Z') { Begin(game, Step.End); Assert.Equal((Zone.Graveyard, 16, 3), (In(game, mine), Life(game, P1), Tokens(game).Count)); }
        if (name[0] == 'S') { Mana(game); Dies(game, mine); Assert.Equal("Battlefield,Hand", Zones(game, it, mine)); }
        if (name[1] == 'i' && name[0] == 'N') { Mana(game); Dies(game, mine); Assert.Equal((Zone.Battlefield, (ObjectId?)mine), (In(game, mine), game.State.Object(it).AttachedTo)); }
        if (name[0] == 'N' && name[1] == 'e')
        {
            var bait = Put(game, Creature("Bait"), P0, Zone.Graveyard); var foe = Put(game, Creature("Foe"), P1, Zone.Graveyard);
            Hit(game, it, P1, 1);
            Assert.Equal(("Battlefield,Hand", P0), (Zones(game, bait, foe), game.State.Object(bait).Controller));
        }
        if (name[0] == 'D')
        {
            var morph = Put(game, "Hystrodon", P0, Zone.Hand);
            game.Emit(new TurnedFace(it, false)); Settle(game);
            Assert.Equal(("Hand,Battlefield", false), (Zones(game, it, morph), game.State.Object(morph).FaceDown));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mistbreath_Elder_returns_another_or_itself(bool other)
    {
        var game = Start();
        var it = Put(game, "Mistbreath Elder"); var bear = other ? Put(game, Bear, P0) : default;
        Begin(game, Step.Upkeep);
        if (other) Assert.Equal((Zone.Battlefield, Zone.Hand, 1), (In(game, it), In(game, bear), Counters(game, it)));
        else Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Stronghold_Arena_loses_the_cards_mana_value()
    {
        var game = Start();
        Put(game, "Stronghold Arena"); Top(game, Creature("Five", cost: "{5}"));
        Hit(game, Put(game, Bear, P0), P1, 2);
        Assert.Equal((1, 15), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quenchable_Fire_unless_they_pay(bool pays)
    {
        var game = Start(new Do("P1", yes: false));
        Cast(game, "Quenchable Fire");
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Put(game, "Island", P1);
        game.Emit(new PriorityGiven(P1));
        if (pays) game.Take(Assert.Single(game.LegalActions(P1).OfType<PayBeforehand>()), P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(pays ? 17 : 14, Life(game, P1));
    }

    [Theory]
    [InlineData(1, Zone.Hand)]
    [InlineData(2, Zone.Battlefield)]
    public void Meren_compares_with_your_experience(int experience, Zone zone)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Meren of Clan Nel Toth"); var it = Put(game, Bear, P0, Zone.Graveyard);
        for (var i = 0; i < experience; i++) Dies(game, Put(game, Creature("Fodder", cost: "{9}"), P0));
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Trade_Route_Envoy_draws_or_grows(bool counter)
    {
        var game = Start();
        var bear = Put(game, Bear, P0); if (counter) Count(game, bear, "+1/+1", 1);
        var it = Enter(game, "Trade Route Envoy");
        Assert.Equal((counter ? 1 : 0, counter ? 0 : 1), (Hand(game), Counters(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scholar_of_New_Horizons_puts_it_somewhere(bool behind)
    {
        var game = Start();
        var it = Put(game, "Scholar of New Horizons"); Count(game, it, "+1/+1", 1 - Counters(game, it)); var land = Top(game, "Plains");
        if (behind) Put(game, "Forest", P1);
        Use(game, it);
        Assert.Equal(behind ? Zone.Battlefield : Zone.Hand, In(game, land));
        Assert.Equal(behind, game.State.Object(land).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ego_Drain_exiles_yours_without_a_Faerie(bool faerie)
    {
        var game = Start();
        if (faerie) Put(game, Creature("Fae", type: "Faerie"), P0);
        Put(game, Bear, P1, Zone.Hand); var mine = Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Ego Drain");
        Assert.Equal((0, faerie ? Zone.Hand : Zone.Exile), (Hand(game, P1), In(game, mine)));
    }

    [Fact]
    public void Dark_Deal_and_Reforge_the_Soul_count_each_hand()
    {
        var game = Start();
        foreach (var i in new int[4]) Put(game, Bear, P0, Zone.Hand); foreach (var i in new int[2]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Dark Deal");
        Assert.Equal((3, 1), (Hand(game), Hand(game, P1)));
        Cast(game, "Reforge the Soul");
        Assert.Equal((7, 7), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Urzas_Sylex_leaves_six_lands_each()
    {
        var game = Start();
        foreach (var i in new int[8]) { Put(game, "Forest"); Put(game, "Plains", P1); } var bear = Put(game, Bear, P1);
        Use(game, Put(game, "Urza's Sylex"));
        Assert.Equal((6, 6, Zone.Graveyard), (game.BattlefieldOf(0).Count(), game.BattlefieldOf(1).Count(), In(game, bear)));
    }

    [Fact]
    public void Grave_Sifter_returns_the_chosen_types()
    {
        var game = Start(new Do(says: "Elf"), new Do(says: "Bear"));
        foreach (var o in new[] { P0, P1 }) { Put(game, Creature("Elf", type: "Elf"), o, Zone.Graveyard); Put(game, Creature("Elf", type: "Elf"), o, Zone.Graveyard); Put(game, Bear, o, Zone.Graveyard); }
        Enter(game, "Grave Sifter");
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Each_player_who()
    {
        var game = Start();
        Put(game, Thing("Rock", "{1}", "Artifact"), P1); Put(game, Bear, P0);
        Cast(game, "Fade from History");
        Assert.Equal((0, 1, 0), (Tokens(game).Count, Tokens(game, P1).Count, On(game, "Rock", P1)));
        Put(game, Creature("Gold", cost: "{R}{G}"), P0);
        Cast(game, "Depopulate");
        Assert.Equal((1, 0, 0), (Hand(game), Hand(game, P1), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(1, 18)]
    [InlineData(2, 20)]
    public void Furnace_Punisher_spares_two_basics(int basics, int life)
    {
        var game = Start();
        Put(game, "Furnace Punisher"); for (var i = 0; i < basics; i++) Put(game, "Plains", P1); Put(game, Thing("Waste", "", "Land"), P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Foreboding_Steamboat_holds_two_of_each()
    {
        var game = Start();
        foreach (var i in new int[3]) { Put(game, Bear, P0); Put(game, Bear, P1); }
        var it = Enter(game, "Foreboding Steamboat");
        Assert.Equal((1, 1), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
        Dies(game, it);
        Assert.Equal((3, 3), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Garna_asks_whether_it_was_attacking(bool attacking)
    {
        var game = Start();
        Put(game, "Garna, Bloodfist of Keld"); var id = Put(game, Bear, P0);
        if (attacking) Attack(game, id);
        Dies(game, id);
        Assert.Equal((attacking ? 1 : 0, attacking ? 20 : 19), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zurgo_asks_whether_it_was_attacking(bool attacking)
    {
        var game = Start();
        Put(game, "Zurgo Stormrender"); Cast(game, "Raise the Alarm");
        var id = Tokens(game)[0].Id;
        if (attacking) Attack(game, id);
        Dies(game, id);
        Assert.Equal((attacking ? 1 : 0, attacking ? 20 : 19), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Vaultborn_Tyrant_comes_back_once()
    {
        var game = Start();
        var it = Put(game, "Vaultborn Tyrant"); Dies(game, it);
        var token = Tokens(game).Single(x => x.Card.Name == "Vaultborn Tyrant");
        Assert.Contains("Artifact", Now(game, token.Id).Types);
        Dies(game, token.Id);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Redoubled_Stormsinger_copies_and_sacrifices_the_copies()
    {
        var game = Start();
        var it = Put(game, "Redoubled Stormsinger"); Cast(game, "Raise the Alarm");
        Attack(game, it);
        Assert.Equal(4, Tokens(game).Count);
        Begin(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Gemini_Engine_makes_its_twin()
    {
        var game = Start();
        var it = Put(game, "Gemini Engine"); Count(game, it, "+1/+1", 2); var pt = PT(game, it);
        Attack(game, it);
        Assert.Equal((pt, "Twin"), (PT(game, Tokens(game).Single().Id), Tokens(game)[0].Card.Name));
        Begin(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Teferis_Time_Twist_grows_a_creature(bool creature)
    {
        var game = Start(new Do("It"));
        var it = Put(game, creature ? Creature("It") : Thing("It", "{1}", "Artifact"), P0);
        Cast(game, "Teferi's Time Twist");
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, creature ? 1 : 0), (In(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData("Mystic Genesis")]
    [InlineData("Metallurgic Summonings")]
    public void X_is_that_spells_mana_value(string name)
    {
        var game = Start();
        if (name == "Mystic Genesis") { Cast(game, Thing("Five", "{5}", "Instant"), P1, settle: false); Cast(game, name); }
        else { Put(game, name); Cast(game, Thing("Five", "{5}", "Sorcery")); }
        Assert.Equal("5/5", PT(game, Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData("Ghoulcaller Gisa")]
    [InlineData("Carrion")]
    [InlineData("Fruit of the First Tree")]
    [InlineData("Yannik, Scavenging Sentinel")]
    [InlineData("Twilight Prophet")]
    public void X_is_the_last_known(string name)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 4, 4), P0);
        if (name == "Ghoulcaller Gisa") { Count(game, mine, "+1/+1", 1); Use(game, Put(game, name)); Assert.Equal(5, Tokens(game).Count); }
        if (name == "Carrion") { Cast(game, name); Assert.Equal(4, Tokens(game).Count); }
        if (name[0] == 'F') { game.Emit(new Attached(Put(game, name), mine)); Dies(game, mine); Assert.Equal((24, 4), (Life(game), Hand(game))); }
        if (name[0] == 'Y') { var it = Enter(game, name); Assert.Equal((Zone.Exile, 4), (In(game, mine), Counters(game, it))); }
        if (name[0] == 'T')
        {
            foreach (var i in new int[10]) Put(game, "Forest"); Put(game, name); Top(game, Creature("Five", cost: "{5}")); Settle(game);
            Begin(game, Step.Upkeep);
            Assert.Equal((25, 15, 1), (Life(game), Life(game, P1), Hand(game)));
        }
    }

    [Theory]
    [InlineData(3, Zone.Hand)]
    [InlineData(7, Zone.Battlefield)]
    public void Aerith_raises_with_seven_gained(int gained, Zone zone)
    {
        var game = Start();
        Put(game, "Aerith, Last Ancient"); var it = Put(game, Bear, P0, Zone.Graveyard);
        game.Emit(new LifeChanged(P0, gained, "test"));
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Narsets_Rebuke_exiles_what_dies()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Narset's Rebuke");
        Dies(game, foe);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Malicious_Eclipse_exiles_theirs_only()
    {
        var game = Start();
        var foe = Put(game, Bear, P1); var mine = Put(game, Bear, P0);
        Cast(game, "Malicious Eclipse");
        Assert.Equal("Exile,Graveyard", Zones(game, foe, mine));
    }

    [Fact]
    public void Szadek_mills_instead()
    {
        var game = Start();
        var it = Put(game, "Szadek, Lord of Secrets");
        Hit(game, it, P1, 5);
        Assert.Equal((20, 5, 35), (Life(game, P1), Counters(game, it), Library(game, P1)));
    }

    [Theory]
    [InlineData("Kraken", 2)]
    [InlineData("Bear", 1)]
    public void Krothuss_doubles_for_sea_monsters(string type, int copies)
    {
        var game = Start(new Do("Mine"));
        var card = Named("Runo Stromkirk // Krothuss, Lord of the Deep");
        var it = Put(game, card, P0); var mine = Put(game, Creature("Mine", type: type), P0);
        game.Emit(new Transformed(it)); Settle(game);
        Attack(game, it, mine);
        Assert.Equal(copies, Tokens(game).Count);
    }

    [Fact]
    public void Tomorrow_replaces_each_draw()
    {
        var game = Start();
        Put(game, "Tomorrow, Azami's Familiar");
        Cast(game, "Divination");
        Assert.Equal((2, 38), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Hollow Marauder", 0)]
    [InlineData("Priest of Forgotten Gods", 0)]
    [InlineData("Tinybones Joins Up", 0)]
    public void Any_number_of_target_players(string name, int unused)
    {
        var game = Start(new Do("P0|P1|Fodder"), new Do("Test Bear"));
        foreach (var i in new int[2]) { Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P0, Zone.Hand); Put(game, Creature("Fodder"), P0); }
        var bear = Put(game, Bear, P1); Put(game, Bear, P0);
        var it = Enter(game, name);
        if (name[0] == 'H') Assert.Equal((3, 1), (Hand(game), Hand(game, P1)));
        if (name[0] == 'T') Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        if (name[0] == 'P') { Use(game, it); Assert.Equal((18, 18, Zone.Graveyard, 3, unused), (Life(game), Life(game, P1), In(game, bear), Hand(game), 0)); }
    }

    [Fact]
    public void Call_the_Coppercoats_counts_their_creatures()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, Bear, P1); Put(game, Bear, P0);
        Cast(game, "Call the Coppercoats");
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Aegis_of_Honor_turns_one_spell()
    {
        var game = Start(null, new Do("P0"));
        Use(game, Put(game, "Aegis of Honor"));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Overblaze_and_The_Rollercrusher_Ride_double()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Cast(game, "Overblaze");
        Hit(game, mine, P1, 2);
        Assert.Equal(16, Life(game, P1));
        game = Start(new Do("P1", number: 0));
        Put(game, "The Rollercrusher Ride");
        foreach (var t in new[] { "Artifact", "Creature", "Land", "Sorcery" }) Put(game, Thing("Dead " + t, "{1}", t), P0, Zone.Graveyard);
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("Shepherd of the Clouds", false)]
    [InlineData("Shepherd of the Clouds", true)]
    [InlineData("Doctor Jane Foster", false)]
    [InlineData("Doctor Jane Foster", true)]
    [InlineData("Stitch Together", false)]
    [InlineData("Stitch Together", true)]
    public void To_the_battlefield_instead_of_the_hand(string name, bool met)
    {
        var game = Start();
        var it = Put(game, Bear, P0, Zone.Graveyard);
        if (met && name[0] == 'S') Put(game, Creature("Horse", type: "Mount"), P0);
        if (met && name[0] == 'D') game.Emit(new LifeChanged(P0, 1, "test"));
        if (met && name[1] == 't') foreach (var i in new int[7]) Put(game, "Forest", P0, Zone.Graveyard);
        if (name[1] == 't') Cast(game, name); else Enter(game, name);
        Assert.Equal(met ? Zone.Battlefield : Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Divine Reckoning", 1)]
    [InlineData("Consuming Tide", 1)]
    [InlineData("Destined Confrontation", 2)]
    [InlineData("Razia's Purification", 3)]
    [InlineData("Covetous Elegy", 2)]
    [InlineData("Fall of the First Civilization", 3)]
    public void Each_player_keeps_some(string name, int kept)
    {
        var game = Start();
        foreach (var i in new int[5]) { Put(game, Bear, P0); Put(game, Bear, P1); }
        if (name[0] == 'F')
        {
            var it = Put(game, name); Count(game, it, "lore", 2 - Counters(game, it, "lore")); Settle(game); Count(game, it, "lore", 1); Settle(game);
            Assert.Equal((3, 3), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
            return;
        }
        Cast(game, name);
        Assert.Equal((kept, kept), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
    }

    [Theory]
    [InlineData("Patriarch's Bidding")]
    [InlineData("Harsh Mercy")]
    public void Each_player_chooses_a_type(string name)
    {
        var game = Start(new Do(says: "Elf"), new Do(says: "Bear"));
        var zone = name[0] == 'P' ? Zone.Graveyard : Zone.Battlefield;
        foreach (var o in new[] { P0, P1 }) { Put(game, Creature("Elf", type: "Elf"), o, zone); Put(game, Bear, o, zone); Put(game, Creature("Orc", type: "Orc"), o, zone); }
        Cast(game, name);
        Assert.Equal((2, 2, 0), (game.BattlefieldOf(0).Count(), game.BattlefieldOf(1).Count(), On(game, "Orc") + On(game, "Orc", P1)));
    }

    [Theory]
    [InlineData("Flux", 5, 2)]
    [InlineData("Molten Psyche", 4, 2)]
    [InlineData("Winds of Change", 4, 2)]
    [InlineData("Awaken the Erstwhile", 0, 0)]
    public void That_many_is_each_players_own(string name, int mine, int theirs)
    {
        var game = Start();
        foreach (var i in new int[4]) Put(game, Bear, P0, Zone.Hand); foreach (var i in new int[2]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, name);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
        if (name[0] == 'A') Assert.Equal((4, 2), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Sadistic_Shell_Game_takes_one_for_each_player()
    {
        var game = Start(new Do("A"), new Do("B"));
        foreach (var n in new[] { "A", "B", "C" }) Put(game, Creature(n), P1); Put(game, Bear, P0);
        Cast(game, "Sadistic Shell Game");
        Assert.Equal((0, 0, 1, 1), (On(game, "A", P1), On(game, "B", P1), On(game, "C", P1), On(game, "Test Bear")));
    }

    [Fact]
    public void Blastfire_Bolt_and_Starke_look_at_the_target()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 9), P1); var gear = Put(game, "Hedron Matrix", P1); game.Emit(new Attached(gear, foe));
        Cast(game, "Blastfire Bolt");
        Assert.Equal((5, Zone.Graveyard), (game.State.Object(foe).Damage, In(game, gear)));
        var starke = Put(game, "Starke of Rath");
        Use(game, starke);
        Assert.Equal((Zone.Graveyard, P1), (In(game, foe), Now(game, starke) is { } t ? game.State.Object(starke).Controller : P0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Join_the_Dead_and_Tragic_Slip_go_further(bool met)
    {
        var game = Start(new Do("Foe"));
        if (met) foreach (var i in new int[4]) Put(game, Bear, P0, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 20, 20), P1);
        Cast(game, "Join the Dead");
        Assert.Equal(met ? "10/10" : "15/15", PT(game, foe));
        game = Start(new Do("Foe"));
        foe = Put(game, Creature("Foe", 20, 20), P1); if (met) Dies(game, Put(game, Bear, P1));
        Cast(game, "Tragic Slip");
        Assert.Equal(met ? "7/7" : "19/19", PT(game, foe));
    }

    [Theory]
    [InlineData("Forest", "-2/4")]
    [InlineData("Lightning Bolt", "4/4")]
    public void Chaos_Harlequin_asks_the_card(string top, string pt)
    {
        var game = Start();
        var it = Put(game, "Chaos Harlequin"); Top(game, top);
        Use(game, it);
        Assert.Equal(pt, PT(game, it));
    }

    [Fact]
    public void Zimone_doubles_each_kind_on_two()
    {
        var game = Start(new Do("A|B"));
        var it = Put(game, "Zimone, Paradox Sculptor"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Count(game, a, "+1/+1", 2); Count(game, a, "charge", 3); Count(game, b, "+1/+1", 1);
        Use(game, it);
        Assert.Equal((4, 6, 2), (Counters(game, a), Counters(game, a, "charge"), Counters(game, b)));
    }

    [Fact]
    public void Narsets_Reversal_returns_the_spell()
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P0"));
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Narset's Reversal");
        Assert.Equal((Zone.Hand, 20, 17), (In(game, bolt), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Wings_of_Hubris_sacrifices_the_creature_it_was_on()
    {
        var game = Start();
        var it = Put(game, "Wings of Hubris"); var mine = Put(game, Bear, P0); game.Emit(new Attached(it, mine));
        Use(game, it, "sacrifice");
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, mine));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Cerebral_Vortex_counts_the_two_drawn()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Cerebral Vortex");
        Assert.Equal((2, 18), (Hand(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Expedited_Inheritance_is_for_the_controller()
    {
        var game = Start();
        Put(game, "Expedited Inheritance"); var foe = Put(game, Creature("Foe", 2, 9), P1); var top = Top(game, "Forest", P1);
        Hit(game, Put(game, Bear, P0), foe, 3);
        Assert.Equal((3, 0), (game.P1().Exile.Count, game.P0().Exile.Count));
        Next(game, P1);
        game.Emit(new PriorityGiven(P1));
        Assert.Contains(game.LegalActions(P1), x => x is PlayLand play && play.Card == top);
    }

    [Fact]
    public void Samwise_wants_a_card_from_the_battlefield()
    {
        var game = Start(new Do("Old|New"));
        var old = Put(game, Creature("Old"), P0, Zone.Graveyard); var now = Put(game, Creature("New"), P0); Dies(game, now);
        Enter(game, "Samwise the Stouthearted");
        Assert.Equal("Graveyard,Hand", Zones(game, old, now));
    }

    [Fact]
    public void Abattoir_Ghoul_gains_the_toughness()
    {
        var game = Start();
        var it = Put(game, "Abattoir Ghoul"); var foe = Put(game, Creature("Foe", 2, 6), P1); var other = Put(game, Creature("Other", 2, 6), P1);
        Hit(game, it, foe, 3); Dies(game, foe); Dies(game, other);
        Assert.Equal(26, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gruesome_Discovery_lets_you_choose_with_a_death(bool died)
    {
        var game = Start(new Do("P1|Good"), new Do("Test Bear"));
        foreach (var i in new int[2]) { Put(game, Bear, P1, Zone.Hand); Put(game, Creature("Good"), P1, Zone.Hand); }
        if (died) Dies(game, Put(game, Creature("Fodder"), P0));
        Cast(game, "Gruesome Discovery");
        Assert.Equal((2, died ? 2 : 0), (Hand(game, P1), game.P1().Graveyard.Count(x => game.State.Object(x).Card.Name == "Good")));
    }

    [Fact]
    public void Chain_Assassination_wants_another_death()
    {
        foreach (var other in new[] { true, false })
        {
            var game = Start(new Do("Foe"));
            var foe = Put(game, Creature("Foe"), P1); if (other) Dies(game, Put(game, Bear, P0));
            Cast(game, "Chain Assassination");
            Assert.Equal((Zone.Graveyard, other ? 1 : 0), (In(game, foe), Hand(game)));
        }
    }

    [Fact]
    public void Lyzolda_asks_the_sacrificed_creatures_color()
    {
        foreach (var (cost, life, cards) in new[] { ("{R}", 18, 0), ("{B}", 20, 1), ("{B}{R}", 18, 1), ("{G}", 20, 0) })
        {
            var game = Start(new Do("P1|Fodder"));
            var it = Put(game, "Lyzolda, the Blood Witch"); Put(game, Creature("Fodder", cost: cost), P0);
            Use(game, it);
            Assert.Equal((life, cards, 0), (Life(game, P1), Hand(game), On(game, "Fodder")));
        }
    }

    [Fact]
    public void Felothar_draws_then_discards()
    {
        var game = Start(new Do("Fodder"));
        var it = Put(game, "Felothar the Steadfast"); Put(game, Creature("Fodder", 1, 4), P0);
        Use(game, it);
        Assert.Equal((3, 1), (Hand(game), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Forest")));
    }

    [Fact]
    public void Break_Out_puts_the_small_one_down()
    {
        foreach (var cost in new[] { "{2}", "{3}" })
        {
            var game = Start();
            var it = Top(game, Creature("Card", cost: cost));
            Cast(game, "Break Out");
            Assert.Equal(cost == "{2}" ? Zone.Battlefield : Zone.Hand, In(game, it));
            if (cost == "{2}") Assert.True(Has(game, it, "Haste"));
        }
    }

    [Theory]
    [InlineData("Venom, Deadly Devourer")]
    [InlineData("Phyrexian Devourer")]
    [InlineData("Necropolis")]
    [InlineData("Atogatog")]
    public void The_card_paid_or_exiled_is_measured(string name)
    {
        var game = Start(new Do("Card|Sym"));
        var it = Put(game, name); var pt = Now(game, it);
        var card = name[0] == 'P' ? Top(game, Creature("Card", 1, 5, cost: "{4}")) : name[0] == 'A' ? Put(game, Creature("Card", 5, 5, "Atog"), P0) : Put(game, Creature("Card", 1, 5, cost: "{4}"), P0, Zone.Graveyard);
        var sym = Put(game, Creature("Sym", type: "Symbiote"), P0);
        Use(game, it);
        Assert.Equal(name[0] == 'A' ? Zone.Graveyard : Zone.Exile, In(game, card));
        if (name[0] == 'V') Assert.Equal(5, Counters(game, sym));
        if (name[0] == 'P') Assert.Equal(4, Counters(game, it));
        if (name[0] == 'N') Assert.Equal(pt.Toughness + 4, Now(game, it).Toughness);
        if (name[0] == 'A') Assert.Equal(pt.Power + 5, Now(game, it).Power);
    }

    [Theory]
    [InlineData("Rhys the Redeemed", 4, 2)]
    [InlineData("Parallel Evolution", 4, 4)]
    [InlineData("Clone Legion", 2, 3)]
    public void A_copy_of_each(string name, int mine, int theirs)
    {
        var game = Start(new Do("P1"));
        Cast(game, "Raise the Alarm"); game.Emit(new PriorityGiven(P1)); Cast(game, "Raise the Alarm", P1);
        if (name[0] == 'R') Use(game, Put(game, name), "for each creature token"); else Cast(game, name);
        if (name[0] == 'C') (mine, theirs) = (4, 2);
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Permeating_Mass_spreads()
    {
        var game = Start();
        var it = Put(game, "Permeating Mass"); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Attack(game, it); Block(game, (foe, it)); Clash(game);
        Assert.Equal(("1/3", "Permeating Mass"), (PT(game, foe), game.State.Object(foe).Card.Name));
    }

    [Fact]
    public void Identity_Thief_is_the_creature_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Identity Thief"); var pt = PT(game, it); var foe = Put(game, Creature("Foe", 7, 7), P1);
        Attack(game, it);
        Assert.Equal((Zone.Exile, "7/7"), (In(game, foe), PT(game, it)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
        Next(game, P1);
        Assert.Equal(pt, PT(game, it));
    }

    [Fact]
    public void Croaking_Counterpart_makes_a_Frog()
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Foe", 7, 7, cost: "{R}"), P1);
        Cast(game, "Croaking Counterpart");
        var id = Tokens(game).Single().Id;
        Assert.Equal(("1/1", "Foe", "Frog"), (PT(game, id), game.State.Object(id).Card.Name, string.Join(",", Now(game, id).Subtypes)));
    }

    [Fact]
    public void Compy_Swarm_and_Mahadi_count_the_dead()
    {
        var game = Start();
        Put(game, "Compy Swarm"); Put(game, "Mahadi, Emporium Master"); Dies(game, Put(game, Bear, P0)); Dies(game, Put(game, Bear, P1));
        Begin(game, Step.End);
        Assert.Equal((1, 2), (Tokens(game).Count(x => x.Card.Name == "Compy Swarm" && x.Tapped), Tokens(game).Count(x => x.Card.Name == "Treasure")));
    }

    [Fact]
    public void Malcolm_casts_the_discarded_card()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Malcolm, Alluring Scoundrel"); Count(game, it, "chorus", 3); var bolt = Top(game, "Lightning Bolt");
        Hit(game, it, P1, 2);
        Assert.Equal((4, Zone.Graveyard, 15), (Counters(game, it, "chorus"), In(game, bolt), Life(game, P1)));
    }

    [Fact]
    public void Deem_Worthy_and_Living_Destiny()
    {
        var game = Start();
        Put(game, Creature("Four", cost: "{4}"), P0, Zone.Hand);
        Cast(game, "Living Destiny");
        Assert.Equal((24, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Feldon_and_Sun_Droplet_count_the_damage()
    {
        var game = Start();
        var it = Put(game, "Feldon, Ronom Excavator"); var sun = Put(game, "Sun Droplet"); var foe = Put(game, Bear, P1);
        Hit(game, foe, it, 1); Hit(game, foe, P0, 3);
        Assert.Equal((1, 3), (game.P0().Exile.Count, Counters(game, sun, "charge")));
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 18), (Counters(game, sun, "charge"), Life(game)));
    }

    [Theory]
    [InlineData("Fiery Impulse", 2, 3)]
    [InlineData("Breath of Darigaaz", 1, 4)]
    [InlineData("Helicarrier Strike", 2, 4)]
    [InlineData("Raka Sanctuary", 1, 3)]
    public void It_deals_more_instead(string name, int less, int more)
    {
        foreach (var met in new[] { true, false })
        {
            var game = Start(new Do("Foe", yes: met));
            var foe = Put(game, Creature("Foe", 2, 20), P1);
            if (name[0] == 'F' && met) foreach (var i in new int[2]) Put(game, "Lightning Bolt", P0, Zone.Graveyard);
            if (name[0] == 'H') { Attack(game, foe); if (met) Put(game, Creature("Mate", 5, 5), P0); }
            if (name[0] == 'R')
            {
                Put(game, name); Put(game, Creature("W", 1, 1, cost: "{W}"), P0); if (met) Put(game, Creature("U", 1, 1, cost: "{U}"), P0);
                Begin(game, Step.Upkeep);
            }
            else Cast(game, name);
            Assert.Equal(met ? more : less, game.State.Object(foe).Damage);
        }
    }

    [Theory]
    [InlineData("Necrotic Wound")]
    [InlineData("Necromancer's Magemark")]
    public void If_it_would_die(string name)
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine"), P0); var bare = Put(game, Creature("Bare"), P0);
        if (name == "Necrotic Wound") { foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Graveyard); Cast(game, name); Assert.Equal(Zone.Exile, In(game, foe)); return; }
        game.Emit(new Attached(Put(game, name), mine));
        Dies(game, mine); Dies(game, bare); Dies(game, foe);
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, mine, bare, foe));
    }

    [Theory]
    [InlineData("Whispers of Emrakul", 1, 2)]
    [InlineData("Witch's Oven", 1, 2)]
    [InlineData("Nissa's Triumph", 2, 3)]
    [InlineData("See the Truth", 1, 1)]
    [InlineData("Kirtar's Wrath", 0, 2)]
    public void Another_effect_instead(string name, int less, int more)
    {
        foreach (var met in new[] { true, false })
        {
            var game = Start(new Do("P1|Fodder"));
            if (name[2] == 'i') { foreach (var i in new int[4]) Put(game, Bear, P1, Zone.Hand); if (met) foreach (var t in new[] { "Artifact", "Creature", "Land", "Sorcery" }) Put(game, Thing("Dead " + t, "{1}", t), P0, Zone.Graveyard); Cast(game, name); Assert.Equal(met ? 2 : 3, Hand(game, P1)); }
            if (name[0] == 'W' && name[2] == 't') { Put(game, Creature("Fodder", 1, met ? 4 : 3), P0); Use(game, Put(game, name)); Assert.Equal(met ? more : less, Tokens(game).Count); }
            if (name[0] == 'N') { if (met) Put(game, "Nissa, Who Shakes the World"); Cast(game, name); Assert.Equal(met ? more : less, Hand(game)); }
            if (name[0] == 'S') { Cast(game, name); Assert.Equal(less, Hand(game)); }
            if (name[0] == 'K')
            {
                if (met) foreach (var i in new int[7]) Put(game, "Forest", P0, Zone.Graveyard);
                Put(game, Bear, P0); Put(game, Bear, P1);
                Cast(game, name);
                Assert.Equal((met ? more : less, 0, 0), (Tokens(game).Count, On(game, "Test Bear"), On(game, "Test Bear", P1)));
            }
        }
    }

    [Fact]
    public void Relic_Axe_is_better_on_a_Warrior()
    {
        var game = Start();
        var axe = Put(game, "Relic Axe"); var bear = Put(game, Bear, P0); var war = Put(game, Creature("War", type: "Warrior"), P0);
        game.Emit(new Attached(axe, bear)); Assert.Equal("3/3", PT(game, bear));
        game.Emit(new Attached(axe, war)); Assert.Equal("4/3", PT(game, war));
    }

    [Fact]
    public void The_Destined_White_Mage_with_a_full_party()
    {
        var game = Start(new Do("Mine"));
        Put(game, "The Destined White Mage"); var mine = Put(game, Creature("Mine"), P0);
        game.Emit(new LifeChanged(P0, 2, "test")); Settle(game);
        Assert.Equal(1, Counters(game, mine));
        foreach (var type in new[] { "Cleric", "Rogue", "Warrior", "Wizard" }) Put(game, Creature(type, type: type), P0);
        game.Emit(new LifeChanged(P0, 2, "test")); Settle(game);
        Assert.Equal(4, Counters(game, mine));
    }

    [Fact]
    public void Tourachs_Canticle_discards_two()
    {
        var game = Start(new Do("P1"));
        foreach (var i in new int[4]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Tourach's Canticle");
        Assert.Equal(2, Hand(game, P1));
    }

    [Fact]
    public void MacCready_drains_the_attackers_controller()
    {
        var game = Start();
        Put(game, "MacCready, Lamplight Mayor"); var big = Put(game, Creature("Big", 4, 4), P1); var small = Put(game, Creature("Small", 1, 1), P1);
        Next(game, P1);
        Attack(game, big, small);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Verdant_Succession_fetches_the_same_name()
    {
        var game = Start();
        Put(game, "Verdant Succession"); var foe = Put(game, Creature("Foe"), P1); var next = Top(game, Creature("Foe"), P1); var mine = Top(game, Creature("Foe"));
        Dies(game, foe);
        Assert.Equal(("Battlefield,Library", P1), (Zones(game, next, mine), game.State.Object(next).Controller));
    }

    [Fact]
    public void Hubris_returns_the_Auras_to_their_owners()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1); var aura = Put(game, "Holy Strength"); game.Emit(new Attached(aura, foe));
        Cast(game, "Hubris");
        Assert.Equal(("Hand,Hand", 1, 1), (Zones(game, foe, aura), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Mist_of_Stagnation_untaps_as_many_as_the_graveyard()
    {
        var game = Start(second: new Do("Plains"));
        Put(game, "Mist of Stagnation");
        foreach (var i in new int[4]) Put(game, "Plains", P1); foreach (var i in new int[2]) Put(game, Bear, P1, Zone.Graveyard);
        foreach (var x in game.BattlefieldOf(1).ToList()) game.Emit(new Tapped(x.Id));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(2, game.BattlefieldOf(1).Count(x => !x.Tapped));
    }

    [Fact]
    public void Mires_Toll_shows_as_many_as_Swamps()
    {
        var game = Start(new Do("P1|Good"), new Do("Test Bear"));
        Put(game, "Swamp"); Put(game, Creature("Good"), P1, Zone.Hand); foreach (var i in new int[2]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Mire's Toll");
        Assert.Equal((2, 1), (Hand(game, P1), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Trial_of_Agony_burns_one_and_the_other_cant_block()
    {
        var game = Start(new Do("A|B"), new Do("B"));
        var a = Put(game, Creature("A", 2, 9), P1); var b = Put(game, Creature("B", 2, 9), P1); var mine = Put(game, Bear, P0);
        Cast(game, "Trial of Agony");
        Assert.Equal((0, 5), (game.State.Object(a).Damage, game.State.Object(b).Damage));
    }

    [Theory]
    [InlineData(2, 18)]
    [InlineData(3, 20)]
    [InlineData(4, 20)]
    [InlineData(5, 18)]
    public void Skullcage_wants_three_or_four(int hand, int life)
    {
        var game = Start();
        Put(game, "Skullcage"); for (var i = 0; i < hand; i++) Put(game, Bear, P1, Zone.Hand);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Elkin_Lair_loses_the_card_not_played()
    {
        var game = Start();
        Put(game, "Elkin Lair"); var card = Put(game, "Plains", P1, Zone.Hand);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, card));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Fact]
    public void Venarian_Glimmer_bounds_by_X()
    {
        var game = Start(new Do("P1", number: 2));
        var big = Put(game, Creature("Big", cost: "{5}"), P1, Zone.Hand); var small = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Venarian Glimmer");
        Assert.Equal("Hand,Graveyard", Zones(game, big, small));
    }

    [Fact]
    public void Moment_of_Truth_puts_one_in_each_place()
    {
        var game = Start();
        var cards = new[] { Top(game, Creature("A")), Top(game, Creature("B")), Top(game, Creature("C")) };
        Cast(game, "Moment of Truth");
        Assert.Equal("Graveyard,Hand,Library", string.Join(",", cards.Select(x => In(game, x).ToString()).Order()));
        Assert.Contains(game.P0().Library.Last(), cards);
    }

    [Fact]
    public void Commune_with_Lava_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do(number: 2));
        var bolt = Top(game, "Lightning Bolt");
        Cast(game, "Commune with Lava");
        Assert.Equal(2, game.P0().Exile.Count);
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, bolt));
        Next(game, P1);
        Assert.False(CanCast(game, bolt));
    }

    [Fact]
    public void Rakdos_the_Muscle_exiles_the_mana_value()
    {
        var game = Start(new Do("P1|Fodder"));
        var it = Put(game, "Rakdos, the Muscle"); var bolt = Top(game, "Lightning Bolt", P1); Put(game, Creature("Fodder", cost: "{4}"), P0);
        Use(game, it);
        Assert.Equal(4, game.P1().Exile.Count);
        Assert.True(CanCast(game, bolt));
    }

    [Fact]
    public void Morningtides_Light_brings_them_back_tapped()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Morningtide's Light");
        Assert.Equal("Exile,Exile", Zones(game, mine, foe));
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield", P1, true, true), (Zones(game, mine, foe), game.State.Object(foe).Controller, game.State.Object(foe).Tapped, game.State.Object(mine).Tapped));
    }

    [Theory]
    [InlineData(3, "2/2")]
    [InlineData(6, "4/4")]
    public void Dance_of_the_Manse_animates_from_six(int x, string pt)
    {
        var game = Start(new Do("Rock|Big", number: x));
        var it = Put(game, Thing("Rock", "{3}", "Artifact"), P0, Zone.Graveyard); var big = Put(game, Thing("Big", "{7}", "Artifact"), P0, Zone.Graveyard);
        Cast(game, "Dance of the Manse");
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, big));
        Assert.Equal(x == 6, Now(game, it).Types.Contains("Creature"));
        if (x == 6) Assert.Equal(pt, PT(game, it));
    }

    [Fact]
    public void Dawnbreak_Reclaimer_returns_one_of_each()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        Put(game, "Dawnbreak Reclaimer"); var mine = Put(game, Creature("Mine"), P0, Zone.Graveyard); var foe = Put(game, Creature("Foe"), P1, Zone.Graveyard); var rest = Put(game, Bear, P0, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Graveyard", P1), (Zones(game, mine, foe, rest), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Virtue_of_Loyalty_untaps_those()
    {
        var game = Start();
        Put(game, "Virtue of Loyalty // Ardenvale Fealty"); var mine = Put(game, Bear, P0); var foe = Put(game, Bear, P1); game.Emit(new Tapped(mine)); game.Emit(new Tapped(foe));
        Begin(game, Step.End);
        Assert.Equal((1, false, 0, true), (Counters(game, mine), game.State.Object(mine).Tapped, Counters(game, foe), game.State.Object(foe).Tapped));
    }

    [Fact]
    public void Vulture_grows_those_that_hit()
    {
        var game = Start();
        Put(game, "Vulture, Feathered Fiend"); var a = Put(game, "Gravebane Zombie"); var b = Put(game, "Wall of Swords"); var c = Put(game, "Storm Crow");
        Attack(game, c, a); Block(game); Clash(game);
        Assert.Equal((0, 0, 1, 1), (Counters(game, a), Counters(game, b), Counters(game, c), Hand(game)));
    }

    [Fact]
    public void Geralf_and_Extricator_take_another()
    {
        var game = Start(new Do("Fodder"));
        var it = Put(game, "Geralf, Visionary Stitcher"); Put(game, Creature("Fodder", 1, 5), P0);
        Use(game, it);
        Assert.Equal("5/5", PT(game, Tokens(game).Single().Id));
        game = Start();
        it = Enter(game, "Extricator of Sin // Extricator of Flesh");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Demonlord_of_Ashmouth_wants_another(bool other)
    {
        var game = Start();
        if (other) Put(game, Creature("Fodder"), P0);
        var it = Enter(game, "Demonlord of Ashmouth");
        Assert.Equal((other ? Zone.Battlefield : Zone.Exile, 0), (In(game, it), On(game, "Fodder")));
    }

    [Fact]
    public void Unesh_splits_four()
    {
        var game = Start();
        Enter(game, "Unesh, Criosphinx Sovereign");
        Assert.Equal((4, 36), (Hand(game) + game.P0().Graveyard.Count, Library(game)));
    }

    [Theory]
    [InlineData("Prohibit", 2, true, 0)]
    [InlineData("Prohibit", 4, false, 0)]
    [InlineData("Prohibit", 4, true, 1)]
    [InlineData("Prohibit", 5, false, 1)]
    [InlineData("Overload", 2, true, 0)]
    [InlineData("Overload", 5, false, 0)]
    [InlineData("Overload", 5, true, 1)]
    public void Kicked_reaches_further(string name, int cost, bool gone, int kicked)
    {
        var game = Start(new Do("It", yes: kicked == 1));
        if (name[0] == 'P') Next(game, P1);
        var card = Thing("It", $"{{{cost}}}", "Artifact");
        var it = name[0] == 'P' ? Cast(game, card, P1, settle: false) : Put(game, card, P1);
        Cast(game, name);
        Assert.Equal(gone ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Decree_of_Silence_counters_three()
    {
        var game = Start(second: new Do("P0"));
        var it = Put(game, "Decree of Silence");
        for (var i = 1; i <= 3; i++) { Cast(game, "Lightning Bolt", P1); if (i < 3) Assert.Equal(i, Counters(game, it, "depletion")); }
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("Thief of Hope", "Spirit")]
    [InlineData("Quill-Slinger Boggart", "Kithkin")]
    public void Whenever_that_kind_is_cast(string name, string type)
    {
        var game = Start(new Do("P1"));
        Put(game, name);
        Cast(game, Creature("Other")); Assert.Equal(20, Life(game, P1));
        Cast(game, Creature("Kind", type: type)); Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Sivvis_Valor_moves_the_damage_to_you()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Sivvi's Valor");
        Hit(game, foe, mine, 4);
        Assert.Equal((0, 16), (game.State.Object(mine).Damage, Life(game)));
    }

    [Fact]
    public void Loot_exiles_as_many_as_there_are_types()
    {
        var game = Start();
        Put(game, "Loot, the Key to Everything"); Put(game, Bear, P0); Put(game, Thing("Rock", "{1}", "Artifact"), P0); Put(game, "Forest");
        Begin(game, Step.Upkeep);
        Assert.Equal(2, game.P0().Exile.Count);
    }

    [Fact]
    public void Zukos_Conviction_kicked_puts_it_down_tapped()
    {
        foreach (var kicked in new[] { false, true })
        {
            var game = Start(new Do(yes: kicked));
            var it = Put(game, Bear, P0, Zone.Graveyard);
            Cast(game, "Zuko's Conviction");
            Assert.Equal((kicked ? Zone.Battlefield : Zone.Hand, kicked), (In(game, it), game.State.Object(it).Tapped));
        }
    }

    [Fact]
    public void White_Glove_Gourmand_wants_another_Human()
    {
        var game = Start();
        Put(game, "White Glove Gourmand");
        Begin(game, Step.End);
        Assert.DoesNotContain(Tokens(game), x => x.Card.Name == "Food");
        Dies(game, Put(game, Creature("Man", type: "Human"), P0));
        Begin(game, Step.End);
        Assert.Single(Tokens(game), x => x.Card.Name == "Food");
    }

    [Theory]
    [InlineData("Akoum Hellkite", 1, 2)]
    [InlineData("Burst Lightning", 2, 4)]
    [InlineData("Frost Bite", 2, 3)]
    [InlineData("Burning Hands", 2, 6)]
    [InlineData("Stormscale Anarch", 2, 4)]
    [InlineData("Invasive Maneuvers", 3, 5)]
    [InlineData("Unholy Heat", 2, 6)]
    public void More_damage_to_the_same_target(string name, int less, int more)
    {
        foreach (var met in new[] { false, true })
        {
            var game = Start(new Do("Foe", yes: met));
            var foe = Put(game, Creature("Foe", 2, 20, cost: met || name[0] != 'B' ? "{G}" : "{U}"), P1);
            if (name == "Burst Lightning") Cast(game, name);
            else if (name[0] == 'A') { Put(game, name); Enter(game, met ? "Mountain" : "Forest"); }
            else if (name[0] == 'S') { Put(game, Creature("Paid", cost: met ? "{R}{G}" : "{R}"), P0, Zone.Hand); Use(game, Put(game, name)); }
            else
            {
                if (met && name[0] == 'F') foreach (var i in new int[3]) Put(game, "Snow-Covered Forest");
                if (met && name[0] == 'I') Put(game, Thing("Ship", "{1}", "Artifact") with { Subtypes = ["Spacecraft"] }, P0);
                if (met && name[0] == 'U') foreach (var t in new[] { "Artifact", "Creature", "Land", "Sorcery" }) Put(game, Thing("Dead " + t, "{1}", t), P0, Zone.Graveyard);
                Cast(game, name);
            }
            Assert.Equal(met ? more : less, game.State.Object(foe).Damage);
        }
    }

    [Theory]
    [InlineData("Ana Sanctuary")]
    [InlineData("Ceta Sanctuary")]
    [InlineData("Dega Sanctuary")]
    [InlineData("Necra Sanctuary")]
    public void Sanctuaries_look_for_both_colors(string name)
    {
        var (a, b) = name[0] switch { 'A' => ("{U}", "{B}"), 'C' => ("{R}", "{G}"), 'D' => ("{B}", "{R}"), _ => ("{G}", "{W}") };
        foreach (var both in new[] { false, true })
        {
            var game = Start(new Do(name[0] == 'N' ? "P1" : "One"));
            var one = Put(game, Creature("One", cost: a), P0); if (both) Put(game, Creature("Two", cost: b), P0);
            Put(game, name);
            Begin(game, Step.Upkeep);
            if (name[0] == 'A') Assert.Equal(both ? "7/7" : "3/3", PT(game, one));
            if (name[0] == 'C') Assert.Equal((both ? 1 : 0, 1), (Hand(game), game.P0().Graveyard.Count));
            if (name[0] == 'D') Assert.Equal(both ? 24 : 22, Life(game));
            if (name[0] == 'N') Assert.Equal(both ? 17 : 19, Life(game, P1));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Embermouth_Sentinel_puts_the_land_down_with_a_Dragon(bool dragon)
    {
        var game = Start();
        if (dragon) Put(game, Creature("Drake", type: "Dragon"), P0);
        Enter(game, "Embermouth Sentinel");
        Assert.Equal((dragon ? 1 : 0, dragon ? 39 : 40), (On(game, "Forest"), Library(game)));
    }

    [Fact]
    public void Living_Laser_exiles_every_copy()
    {
        var game = Start();
        var it = Put(game, "Living Laser");
        foreach (var i in new int[2]) { Put(game, Bear, P0, Zone.Hand); }
        foreach (var x in game.P0().Hand.ToList()) game.Discard(P0, x);
        Attack(game, it);
        Assert.Equal(2, Tokens(game).Count);
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sigardian_Zealot_takes_different_powers(bool twins)
    {
        var game = Start();
        var a = Put(game, Creature("A", 1, 1), P0); var b = Put(game, Creature("B", twins ? 1 : 7, 1), P0); var c = Put(game, Creature("C", 9, 1), P0); Put(game, "Sigardian Zealot");
        Begin(game, Step.BeginCombat);
        Assert.Equal(twins ? 2 : 3, new[] { a, b, c }.Count(x => Has(game, x, "Vigilance")));
    }

    [Fact]
    public void The_Horus_Heresy_destroys_both_choices()
    {
        var game = Start(new Do("A"), new Do("B"));
        foreach (var n in new[] { "A", "B", "C" }) Put(game, Creature(n), P1);
        var it = Put(game, "The Horus Heresy"); Count(game, it, "lore", 3 - Counters(game, it, "lore")); Settle(game);
        Assert.Equal((0, 0, 1), (On(game, "A") + On(game, "A", P1), On(game, "B") + On(game, "B", P1), On(game, "C") + On(game, "C", P1)));
    }

    [Theory]
    [InlineData("Pitchstone Wall")]
    [InlineData("Heart-Shaped Herb")]
    [InlineData("Grave Peril")]
    [InlineData("Standstill")]
    public void The_card_after_a_sacrifice(string name)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, name);
        if (name[0] == 'P') { var card = Put(game, Bear, P0, Zone.Hand); game.Discard(P0, card); Settle(game); Assert.Equal("Graveyard,Hand", Zones(game, it, card)); }
        if (name[0] == 'H') { var mine = Put(game, Creature("Mine"), P0); Use(game, it); Assert.Equal((Zone.Graveyard, Zone.Battlefield, 3), (In(game, it), In(game, mine), Counters(game, mine))); }
        if (name[0] == 'G') { var foe = Put(game, Creature("Foe"), P1); Settle(game); Assert.Equal("Graveyard,Graveyard", Zones(game, it, foe)); }
        if (name[0] == 'S') { Cast(game, Creature("Foe")); Assert.Equal((Zone.Graveyard, 3), (In(game, it), Hand(game, P1))); }
    }

    [Fact]
    public void Hour_of_Glory_takes_the_Gods_name_from_the_hand()
    {
        var game = Start(new Do("Zeus"));
        var foe = Put(game, Creature("Zeus", type: "God"), P1); var held = Put(game, Creature("Zeus", type: "God"), P1, Zone.Hand); var other = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Hour of Glory");
        Assert.Equal("Exile,Exile,Hand", Zones(game, foe, held, other));
    }

    [Theory]
    [InlineData("Hazezon Tamar")]
    [InlineData("Vanish into Memory")]
    [InlineData("Force of Rage")]
    public void At_your_next_upkeep(string name)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 2), P1); Put(game, "Forest"); Put(game, "Forest");
        if (name[0] == 'H') Enter(game, name); else Cast(game, name);
        if (name[0] == 'V') Assert.Equal((Zone.Exile, 3), (In(game, foe), Hand(game)));
        Next(game, P1);
        Assert.Equal(name[0] == 'F' ? 2 : 0, Tokens(game).Count);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(name[0] == 'H' ? 2 : 0, Tokens(game).Count);
        if (name[0] == 'V') Assert.Equal((Zone.Battlefield, P1, 1), (In(game, foe), game.State.Object(foe).Controller, Hand(game)));
    }

    [Fact]
    public void Patient_Rebuilding_draws_for_lands()
    {
        var game = Start();
        Put(game, "Patient Rebuilding"); Top(game, Bear, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 3), (Hand(game), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("Descent of the Dragons")]
    [InlineData("Martyr's Cry")]
    public void Its_controller_gets_one_for_each(string name)
    {
        var game = Start();
        Put(game, Creature("Mine", cost: "{W}"), P0); foreach (var i in new int[2]) Put(game, Creature("Foe", cost: "{W}"), P1);
        Cast(game, name);
        Assert.Equal(name[0] == 'D' ? (1, 2) : (0, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal(name[0] == 'M' ? (1, 2) : (0, 0), (Hand(game), Hand(game, P1)));
        Assert.Equal((0, 0), (On(game, "Mine"), On(game, "Foe", P1)));
    }

    [Fact]
    public void Death_Begets_Life_draws_for_each()
    {
        var game = Start();
        Put(game, Bear, P0); Put(game, Bear, P1); Put(game, "Darksteel Colossus", P1); Put(game, "Harsh Judgment", P1);
        Cast(game, "Death Begets Life");
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Necron_Monolith_makes_one_for_each_creature()
    {
        var game = Start();
        var it = Put(game, "Necron Monolith"); Top(game, Bear); Top(game, "Lightning Bolt"); Top(game, Bear);
        Attack(game, it);
        Assert.Equal((2, 3), (Tokens(game).Count, game.P0().Graveyard.Count));
    }

    [Fact]
    public void Clarion_Ultimatum_searches_for_each_name()
    {
        var game = Start();
        foreach (var n in new[] { "A", "B", "C", "D", "E" }) { Put(game, Creature(n), P0); if (n != "E") Top(game, Creature(n)); }
        Cast(game, "Clarion Ultimatum");
        Assert.Equal((2, 2, 2, 2, 1), (On(game, "A"), On(game, "B"), On(game, "C"), On(game, "D"), On(game, "E")));
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Tapped));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Oath_of_Lim_Dul_takes_one_for_each_life(int cards, int left)
    {
        var game = Start();
        Put(game, "Oath of Lim-Dûl"); foreach (var i in new int[3]) Put(game, "Forest"); for (var i = 0; i < cards; i++) Put(game, Bear, P0, Zone.Hand);
        game.Emit(new LifeChanged(P0, -2, "test")); Settle(game);
        Assert.Equal((left, 0), (On(game, "Forest"), Hand(game)));
    }

    [Fact]
    public void The_Elderspell_feeds_yours()
    {
        var game = Start(new Do("Sarkhan the Mad|Nissa, Who Shakes the World"));
        var mine = Enter(game, "Saheeli Rai"); Put(game, "Sarkhan the Mad", P1); Put(game, "Nissa, Who Shakes the World", P1);
        var before = Counters(game, mine, "loyalty");
        Cast(game, "The Elderspell");
        Assert.Equal((before + 4, 0), (Counters(game, mine, "loyalty"), On(game, "Sarkhan the Mad", P1)));
    }

    [Fact]
    public void Rysorian_Badger_gains_for_each()
    {
        var game = Start();
        var it = Put(game, "Rysorian Badger"); Put(game, Bear, P1, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard);
        Attack(game, it); Block(game); Clash(game);
        Assert.Equal((22, 20, 0), (Life(game), Life(game, P1), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Together_Forever_returns_the_dead()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Together Forever"); var mine = Put(game, Creature("Mine"), P0); Count(game, mine, "+1/+1", 1); var other = Put(game, Bear, P0);
        Use(game, it);
        Dies(game, other); Dies(game, mine);
        Assert.Equal("Graveyard,Hand", Zones(game, other, mine));
    }

    [Theory]
    [InlineData("Human", "5/5", true)]
    [InlineData("Bear", "4/4", false)]
    public void Flare_of_Faith_is_better_on_a_Human(string type, string pt, bool indestructible)
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", type: type), P0);
        Cast(game, "Flare of Faith");
        Assert.Equal((pt, indestructible), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Ashnods_Transmogrant_makes_an_artifact()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Use(game, Put(game, "Ashnod's Transmogrant"));
        Assert.Equal((1, true, true), (Counters(game, mine), Now(game, mine).Types.Contains("Artifact"), Now(game, mine).Types.Contains("Creature")));
    }

    [Fact]
    public void Reluctant_Role_Model_moves_the_counters()
    {
        var game = Start(new Do("Heir"));
        Put(game, "Reluctant Role Model"); var mine = Put(game, Creature("Mine"), P0); var heir = Put(game, Creature("Heir"), P0);
        Count(game, mine, "+1/+1", 2); Count(game, mine, "charge", 1);
        Dies(game, mine);
        Assert.Equal((2, 1), (Counters(game, heir), Counters(game, heir, "charge")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ainok_Wayfarer_takes_a_land_or_grows(bool land)
    {
        var game = Start();
        if (!land) foreach (var i in new int[3]) Top(game, Bear);
        var it = Enter(game, "Ainok Wayfarer");
        Assert.Equal((land ? 1 : 0, land ? 0 : 1), (Hand(game), Counters(game, it)));
    }

    [Fact]
    public void Wick_and_Brood_Birthing_look_for_one()
    {
        var game = Start();
        Enter(game, "Wick, the Whorled Mind");
        Assert.Single(Tokens(game));
        Put(game, Creature("Rat", type: "Rat"), P0); Settle(game);
        Assert.Equal((1, 1), (Tokens(game).Count, Counters(game, Tokens(game)[0].Id)));
        game = Start();
        Cast(game, "Brood Birthing"); Assert.Single(Tokens(game));
        Cast(game, "Brood Birthing"); Assert.Equal(4, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Test Bear", 1)]
    [InlineData("Lightning Bolt", 0)]
    public void Moria_Scavenger_asks_the_discarded_card(string name, int armies)
    {
        var game = Start();
        Put(game, name == "Test Bear" ? Bear : Named(name), P0, Zone.Hand);
        Use(game, Put(game, "Moria Scavenger"));
        Assert.Equal((1, armies), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Knight_of_the_Mists_pays_or_destroys(bool pays)
    {
        var game = Start(new Do("Foe", yes: pays));
        var foe = Put(game, Creature("Foe", type: "Knight"), P1);
        if (pays) Mana(game);
        Enter(game, "Knight of the Mists");
        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Scion_of_the_Ur_Dragon_becomes_the_card()
    {
        var game = Start();
        var it = Put(game, "Scion of the Ur-Dragon"); var dragon = Top(game, Creature("Drake", 9, 9, "Dragon"));
        Use(game, it);
        Assert.Equal((Zone.Graveyard, "9/9"), (In(game, dragon), PT(game, it)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Theoretical_Duplication_copies_theirs_this_turn()
    {
        var game = Start();
        Cast(game, "Theoretical Duplication");
        Put(game, Creature("Foe", 5, 5), P1); Settle(game); Put(game, Bear, P0); Settle(game);
        Assert.Equal("5/5", PT(game, Tokens(game).Single().Id));
        Next(game, P1); Put(game, Creature("Foe", 5, 5), P1); Settle(game);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Soul_Separator_makes_two()
    {
        var game = Start();
        var dead = Put(game, Creature("Dead", 6, 7), P0, Zone.Graveyard);
        Use(game, Put(game, "Soul Separator"));
        Assert.Equal((Zone.Exile, "1/1,6/7"), (In(game, dead), string.Join(",", Tokens(game).Select(x => PT(game, x.Id)).Order())));
        var spirit = Tokens(game).Single(x => x.Card.Name == "Dead").Id;
        Assert.True(Has(game, spirit, "Flying") && Now(game, spirit).Subtypes.Contains("Spirit") && Now(game, spirit).Subtypes.Contains("Bear"));
    }

    [Fact]
    public void Genestealer_Patriarch_copies_the_infected()
    {
        var game = Start();
        Put(game, "Genestealer Patriarch"); var foe = Put(game, Creature("Foe", 5, 5), P1); Count(game, foe, "infection", 1);
        Dies(game, foe);
        var id = Tokens(game).Single().Id;
        Assert.Equal(("5/5", true, true), (PT(game, id), Now(game, id).Subtypes.Contains("Tyranid"), Now(game, id).Subtypes.Contains("Bear")));
    }

    [Fact]
    public void Supplant_Form_copies_what_left()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        Cast(game, "Supplant Form");
        Assert.Equal((Zone.Hand, "5/5"), (In(game, foe), PT(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Ondu_Spiritdancer_once_each_turn()
    {
        var game = Start();
        Put(game, "Ondu Spiritdancer");
        Enter(game, "Vassal's Duty"); Enter(game, "Harsh Judgment");
        Assert.Equal("Vassal's Duty", Tokens(game).Single().Card.Name);
    }

    [Fact]
    public void Replication_Specialist_copies_that_artifact()
    {
        var game = Start();
        Put(game, "Replication Specialist"); Mana(game);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0); Settle(game);
        Assert.Equal(2, On(game, "Rock"));
    }

    [Fact]
    public void Naga_Fleshcrafter_makes_the_others_the_same()
    {
        var game = Start(new Do("Big"));
        var it = Put(game, "Naga Fleshcrafter", P0, Zone.Graveyard); var big = Put(game, Creature("Big", 7, 7), P0); var small = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Use(game, it);
        Assert.Equal((1, "8/8", "7/7", "2/2"), (Counters(game, big), PT(game, big), PT(game, small), PT(game, foe)));
    }

    [Theory]
    [InlineData("Aid from the Cowl", "Test Bear", Zone.Battlefield)]
    [InlineData("Aid from the Cowl", "Lightning Bolt", Zone.Library)]
    public void The_top_card_goes_somewhere(string name, string top, Zone zone)
    {
        var game = Start();
        var it = Top(game, top == "Test Bear" ? Bear : Named(top));
        if (name[0] == 'A') { Put(game, name); Dies(game, Put(game, Creature("Fodder"), P0)); Begin(game, Step.End); }
        else Cast(game, name);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Balshan_Beguiler_takes_one_of_two()
    {
        var game = Start(new Do("Good"));
        var good = Top(game, Creature("Good"), P1); var bad = Top(game, Bear, P1);
        Hit(game, Put(game, "Balshan Beguiler"), P1, 1);
        Assert.Equal("Graveyard,Library", Zones(game, good, bad));
    }

    [Fact]
    public void Catch_a_Fish_transforms_with_a_card()
    {
        foreach (var hit in new[] { true, false })
        {
            var game = Start();
            var it = Put(game, "Sidequest: Catch a Fish // Cooking Campsite"); if (hit) Top(game, Bear);
            Begin(game, Step.Upkeep);
            Assert.Equal((hit ? 1 : 0, hit ? 1 : 0, hit), (Hand(game), Tokens(game).Count, game.State.Object(it).Transformed));
        }
    }

    [Theory]
    [InlineData("Zombie", Zone.Hand)]
    [InlineData("Bear", Zone.Graveyard)]
    public void Archghoul_of_Thraben_and_the_top_card(string type, Zone zone)
    {
        var game = Start();
        Put(game, "Archghoul of Thraben"); var top = Top(game, Creature("Card", type: type));
        Dies(game, Put(game, Creature("Zed", type: "Zombie"), P0));
        Assert.Equal(zone, In(game, top));
    }

    [Fact]
    public void Karn_exiles_the_other_with_a_silver_counter()
    {
        var game = Start(second: new Do("Bad"));
        var it = Enter(game, "Karn, Scion of Urza"); var good = Top(game, Creature("Good")); var bad = Top(game, Creature("Bad"));
        Use(game, it, "reveal the top two");
        Assert.Equal(("Exile,Hand", 1), (Zones(game, good, bad), Counters(game, good, "silver")));
    }

    [Fact]
    public void Valgavoths_Onslaught_counts_X_twice()
    {
        var game = Start(new Do(number: 2));
        Cast(game, "Valgavoth's Onslaught");
        Assert.Equal((2, 4), (game.BattlefieldOf(0).Count(x => x.FaceDown), game.BattlefieldOf(0).Sum(x => Counters(game, x.Id))));
    }

    [Fact]
    public void Induce_Paranoia_mills_the_controller()
    {
        var game = Start();
        Cast(game, Thing("Five", "{5}", "Instant"), P1, settle: false);
        var card = Put(game, "Induce Paranoia", P0, Zone.Hand);
        foreach (var color in Colors.All.Where(x => x.ToString() is "Blue" or "Black")) game.Emit(new ManaAdded(P0, color, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((35, 40), (Library(game, P1), Library(game)));
    }

    [Fact]
    public void Corpse_Augur_and_Voldaren_Ambusher_measure_X()
    {
        var game = Start(new Do("P1"));
        foreach (var i in new int[3]) Put(game, Bear, P1, Zone.Graveyard);
        Dies(game, Put(game, "Corpse Augur"));
        Assert.Equal((3, 17), (Hand(game), Life(game)));
        game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 9), P1); Put(game, Creature("Vamp", type: "Vampire"), P0);
        game.Emit(new LifeChanged(P1, -1, "test"));
        Enter(game, "Voldaren Ambusher");
        Assert.Equal(2, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData(3, 40)]
    [InlineData(4, 40)]
    public void Stonesplitter_Bolt_and_Rokus_Mastery(int x, int library)
    {
        var game = Start(new Do("Foe|Rock", number: x));
        var foe = Put(game, Creature("Foe", 2, 30), P1); Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Cast(game, "Roku's Mastery");
        Assert.Equal((x, library), (game.State.Object(foe).Damage, Library(game)));
        Cast(game, "Stonesplitter Bolt");
        Assert.Equal(On(game, "Rock") == 0 ? 3 * x : 2 * x, game.State.Object(foe).Damage);
        Assert.Equal(0, On(game, "Rock"));
    }

    [Fact]
    public void Lowland_Oaf_sacrifices_that_creature()
    {
        var game = Start(new Do("Gob"));
        var it = Put(game, "Lowland Oaf"); var gob = Put(game, Creature("Gob", type: "Goblin"), P0);
        Use(game, it);
        Assert.Equal(("3/2", true), (PT(game, gob), Has(game, gob, "Flying")));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, gob));
    }

    [Fact]
    public void Treasure_Nabber_keeps_it_until_your_next_turn_ends()
    {
        var game = Start();
        Put(game, "Treasure Nabber"); var rock = Put(game, "Fellwar Stone", P1);
        Next(game, P1);
        game.Emit(new Tapped(rock)); game.Emit(new TappedForMana(rock, P1)); Settle(game);
        Assert.Equal(P0, game.State.Object(rock).Controller);
        Next(game, P0); Assert.Equal(P0, game.State.Object(rock).Controller);
        Next(game, P1); Assert.Equal(P1, game.State.Object(rock).Controller);
    }

    [Fact]
    public void Lodestone_Bauble_gives_that_player_the_card()
    {
        var game = Start(new Do("Plains"));
        foreach (var i in new int[2]) Put(game, "Plains", P1, Zone.Graveyard);
        Use(game, Put(game, "Lodestone Bauble"));
        Assert.Equal((42, 0), (Library(game, P1), Hand(game, P1)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Mirror_Style_Master_exiles_both_copies()
    {
        var game = Start();
        var it = Put(game, "Mirror-Style Master"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0); Count(game, a, "+1/+1", 1); Count(game, b, "+1/+1", 1);
        Attack(game, it, a, b);
        Assert.Equal("A,B,Mirror-Style Master", string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()));
        Begin(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Test_of_Talents_has_the_player_draw_for_those_from_hand()
    {
        var game = Start(second: new Do("P0"));
        var all = new[] { Put(game, "Lightning Bolt", P1, Zone.Hand), Put(game, "Lightning Bolt", P1, Zone.Graveyard) };
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Test of Talents");
        Assert.Equal(("Exile,Exile", 1, 20), (Zones(game, all), Hand(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(1, 1, 17)]
    [InlineData(2, 0, 14)]
    public void Verazol_needs_both_counters(int counters, int left, int life)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Verazol, the Split Current");
        Put(game, "Glorious Anthem");
        Count(game, it, "+1/+1", counters - Counters(game, it));
        Cast(game, "Burst Lightning");
        Assert.True(game.Log.OfType<DamageDealt>().Any());
        Assert.Equal((left, life == 17 ? 16 : 12), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Rescue_from_the_Underworld_returns_both_at_your_next_upkeep()
    {
        var game = Start(new Do("Dead|Fodder"));
        var a = Put(game, Creature("Fodder"), P0); var b = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        var spell = Cast(game, "Rescue from the Underworld");
        Assert.Equal("Graveyard,Graveyard,Exile", Zones(game, a, b, spell));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard", Zones(game, a, b));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
    }

    [Fact]
    public void Malakir_Rebirths_creature_comes_back_tapped()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Cast(game, "Malakir Rebirth // Malakir Mire");
        Dies(game, bear);
        Assert.Equal((18, 1, true), (Life(game), On(game, "Test Bear"), game.State.Battlefield.First(x => x.Card.Name == "Test Bear").Tapped));
    }

    [Fact]
    public void Goryos_Vengeance_is_until_the_end_step()
    {
        var game = Start();
        var it = Put(game, "Hikari, Twilight Guardian", P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Goryo's Vengeance");
        Assert.Equal(("Battlefield,Graveyard", true), (Zones(game, it, bear), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Blessed_Defiance_makes_a_Spirit_when_it_dies_this_turn(bool now, int tokens)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Cast(game, "Blessed Defiance");
        Assert.True(Has(game, bear, "Lifelink"));
        if (!now) Next(game, P1);
        Dies(game, bear);
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{1}", 1)]
    [InlineData("{2}", 0)]
    public void Soul_Search_makes_a_Spirit_for_a_cheap_card(string cost, int tokens)
    {
        var game = Start();
        var it = Put(game, Thing("Rock", cost, "Artifact"), P1, Zone.Hand);
        Cast(game, "Soul Search");
        Assert.Equal((Zone.Exile, tokens), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Shimian_Specter_takes_every_copy()
    {
        var game = Start();
        var it = Put(game, "Shimian Specter");
        var all = new[] { Put(game, Creature("Foe"), P1, Zone.Hand), Put(game, Creature("Foe"), P1, Zone.Graveyard), Top(game, Creature("Foe"), P1), Put(game, Creature("Foe"), P1) };
        Hit(game, it, P1, 2);
        Assert.Equal("Exile,Exile,Exile,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Bolg_amasses_the_excess()
    {
        var game = Start(new Do("Fodder|Foe"));
        Put(game, Creature("Fodder", 5, 5), P0);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Enter(game, "Bolg of the North");
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, foe), PT(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Prowls_exiled_card_is_its_owners_to_play()
    {
        var game = Start();
        var prowl = Put(game, "Prowl, Stoic Strategist // Prowl, Pursuit Vehicle");
        var foe = Put(game, Creature("Foe"), P1);
        game.Emit(new Tapped(foe));
        Attack(game, prowl);
        Assert.Equal((Zone.Exile, false), (In(game, foe), CanCast(game, foe)));
        Next(game, P1);
        Next(game, P0);
        Next(game, P1);
        Assert.True(CanCast(game, foe, P1));
    }

    [Theory]
    [InlineData("{G}", 0)]
    [InlineData("{B}", 1)]
    public void Specters_Shriek_costs_a_card_unless_black(string cost, int left)
    {
        var game = Start();
        var it = Put(game, Thing("Card", cost, "Sorcery"), P1, Zone.Hand);
        Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Specter's Shriek");
        Assert.Equal((Zone.Exile, left), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Ego_Drain_costs_a_card_without_a_Faerie(bool faerie, int left)
    {
        var game = Start();
        if (faerie) Put(game, Creature("Fae", type: "Faerie"), P0);
        var it = Put(game, Bear, P1, Zone.Hand);
        Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Ego Drain");
        Assert.Equal((Zone.Graveyard, left), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Become_Brutes_gives_each_a_role()
    {
        var game = Start(new Do("One|Two"));
        var a = Put(game, Creature("One"), P0); var b = Put(game, Creature("Two"), P0);
        Cast(game, "Become Brutes");
        Assert.Equal(("3/3", "3/3", true, true, 2), (PT(game, a), PT(game, b), Has(game, a, "Trample"), Has(game, b, "Haste"), Tokens(game).Count));
    }

    [Fact]
    public void Ziatora_deals_the_sacrificed_creatures_power()
    {
        var game = Start(new Do("Fodder|P1"));
        Put(game, "Ziatora, the Incinerator");
        var f = Put(game, Creature("Fodder", 5, 1), P0);
        game.Emit(new CountersChanged(f, "+1/+1", 2));
        Begin(game, Step.End);
        Assert.Equal((13, 3), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Soul_Separator_makes_a_small_copy_and_a_Zombie_of_its_size()
    {
        var game = Start();
        var it = Put(game, "Soul Separator");
        var dead = Put(game, Creature("Big", 6, 5), P0, Zone.Graveyard);
        Use(game, it);
        Assert.Equal((Zone.Exile, "1/1 True,6/5 False"), (In(game, dead), string.Join(",", Tokens(game).Select(x => $"{PT(game, x.Id)} {Has(game, x.Id, "Flying")}").Order())));
    }

    [Fact]
    public void Unscythe_exiles_what_its_bearer_damaged()
    {
        var game = Start();
        var sword = Put(game, "Unscythe, Killer of Kings");
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(sword, bear));
        var foe = Put(game, Creature("Foe", 2, 1), P1); var other = Put(game, Creature("Other"), P1);
        Hit(game, bear, foe, 2);
        Dies(game, other);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, foe, other), Tokens(game).Count));
    }

    [Fact]
    public void Nahiris_Warcrafting_looks_at_as_many_as_the_excess()
    {
        var game = Start(new Do("Foe|Three|Two"));
        Put(game, Creature("Foe", 2, 3), P1);
        var c = Top(game, Creature("Three", cost: "{1}")); var b = Top(game, Creature("Two", cost: "{1}")); var a = Top(game, Creature("One"));
        Cast(game, "Nahiri's Warcrafting");
        Assert.Equal("Library,Exile,Library", Zones(game, a, b, c));
        Assert.True(CanCast(game, b));
        Next(game, P0);
        Assert.False(CanCast(game, b));
    }

    [Fact]
    public void Chaos_Wand_casts_their_spell_and_puts_the_rest_back()
    {
        var game = Start(new Do("P1"));
        var wand = Put(game, "Chaos Wand");
        var bolt = Top(game, "Lightning Bolt", P1); var bear = Top(game, Bear, P1);
        Use(game, wand);
        Assert.Equal(("Graveyard,Library", 17, bear), (Zones(game, bolt, bear), Life(game, P1), game.P1().Library.Last()));
    }

    [Theory]
    [InlineData("God", 0)]
    [InlineData("Bear", 1)]
    public void Hour_of_Glory_reaches_into_the_hand_for_a_God(string type, int hand)
    {
        var game = Start();
        Put(game, Creature("Foe", type: type), P1);
        Put(game, Creature("Foe", type: type), P1, Zone.Hand);
        Cast(game, "Hour of Glory");
        Assert.Equal((hand, 0), (Hand(game, P1), On(game, "Foe", P1)));
    }

    [Fact]
    public void Gift_of_Immortality_comes_back_on_the_same_creature()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var aura = Cast(game, "Gift of Immortality");
        Dies(game, bear);
        Assert.Equal((1, Zone.Graveyard), (On(game, "Test Bear"), In(game, aura)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, (ObjectId?)game.Find("Test Bear", Zone.Battlefield).Id), (In(game, aura), game.State.Object(aura).AttachedTo));
    }

    [Fact]
    public void Pulse_of_the_Dross_comes_back_to_who_has_fewer()
    {
        var game = Start(new Do("P1"));
        foreach (var i in new int[4]) Put(game, Bear, P1, Zone.Hand);
        var it = Cast(game, "Pulse of the Dross");
        Assert.Equal((3, Zone.Hand), (Hand(game, P1), In(game, it)));
        foreach (var i in new int[4]) Put(game, Bear, P0, Zone.Hand);
        it = Cast(game, "Pulse of the Dross");
        Assert.Equal((2, Zone.Graveyard), (Hand(game, P1), In(game, it)));
    }

    [Fact]
    public void Sin_repeats_for_lands()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, "Forest", P0, Zone.Graveyard);
        Enter(game, "Sin, Spira's Punishment");
        Assert.Equal((3, 0, true), (Tokens(game).Count, game.P0().Graveyard.Count, Tokens(game).All(x => x.Tapped)));
    }

    [Theory]
    [InlineData(2, 1, 1)]
    [InlineData(1, 1, 0)]
    public void Keeper_of_the_Accord_catches_up_in_lands(int theirs, int mine, int found)
    {
        var game = Start();
        Put(game, "Keeper of the Accord");
        for (var i = 0; i < theirs; i++) Put(game, "Forest", P1);
        for (var i = 0; i < mine; i++) Put(game, "Forest");
        Top(game, "Plains");
        Next(game, P1, Step.End);
        Assert.Equal(found, On(game, "Plains"));
    }

    [Fact]
    public void Blinkmoth_Urn_counts_the_active_players_artifacts()
    {
        var game = Start();
        var urn = Put(game, "Blinkmoth Urn");
        foreach (var i in new int[2]) Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Next(game, P1);
        Assert.Equal((2, 0), (game.P1().Pool.Total, game.P0().Pool.Total));
        Next(game, P0);
        Assert.Equal(1, game.P0().Pool.Total);
        game.Emit(new Tapped(urn));
        Next(game, P1);
        Assert.Equal(0, game.P1().Pool.Total);
    }

    [Fact]
    public void Perilous_Predicament_takes_one_of_each()
    {
        var game = Start();
        Put(game, Thing("Golem", "{1}", "Artifact", "Creature"), P1); Put(game, Thing("Golem", "{1}", "Artifact", "Creature"), P1);
        Put(game, Bear, P1); Put(game, Bear, P1); Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Cast(game, "Perilous Predicament");
        Assert.Equal((1, 1, 1), (On(game, "Golem", P1), On(game, "Test Bear", P1), On(game, "Rock", P1)));
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 14)]
    public void The_Destined_Black_Mage_wants_a_full_party(bool party, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, "The Destined Black Mage");
        if (party) foreach (var t in new[] { "Cleric", "Rogue", "Warrior" }) Put(game, Creature(t, type: t), P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Crypt_Champion_returns_one_for_each_player()
    {
        var game = Start();
        foreach (var p in new[] { P0, P1 }) { Put(game, Creature("Small", cost: "{3}"), p, Zone.Graveyard); Put(game, Creature("Large", cost: "{4}"), p, Zone.Graveyard); }
        Enter(game, "Crypt Champion");
        Assert.Equal((1, 1, 0, 0), (On(game, "Small"), On(game, "Small", P1), On(game, "Large"), On(game, "Large", P1)));
    }

    [Fact]
    public void Worlds_Within_Worlds_swaps_board_and_hand()
    {
        var game = Start();
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P1);
        var c = Put(game, Creature("C"), P0, Zone.Hand); var d = Put(game, Creature("D"), P1, Zone.Hand);
        var it = Cast(game, "Worlds Within Worlds");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield,Exile", Zones(game, a, b, c, d, it));
    }

    [Fact]
    public void Shadow_Kin_becomes_a_card_any_player_milled()
    {
        var game = Start();
        var it = Put(game, "Shadow Kin");
        Top(game, Creature("Beast", 7, 7), P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(("7/7", 37, 38), (PT(game, it), Library(game), Library(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal(34, Library(game));
    }

    [Fact]
    public void Baneful_Omen_drains_the_mana_value()
    {
        var game = Start();
        Put(game, "Baneful Omen");
        Top(game, Creature("Five", cost: "{5}"));
        Begin(game, Step.End);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Abyssal_Harvester_keeps_one_Nightmare_token()
    {
        var game = Start(new Do("Old|New"));
        var it = Put(game, "Abyssal Harvester");
        var old = Put(game, Creature("Ancient"), P1, Zone.Graveyard);
        Next(game, P0);
        Assert.Empty(Abilities(game, it));
        Dies(game, Put(game, Creature("Old"), P1));
        Use(game, it);
        Assert.Equal((1, 0), (On(game, "Old"), On(game, "New")));
        game.Emit(new Untapped(it));
        Dies(game, Put(game, Creature("New"), P0));
        Use(game, it);
        Assert.Equal((0, 1), (On(game, "Old"), On(game, "New")));
        Assert.Contains("Nightmare", Now(game, Tokens(game)[0].Id).Subtypes);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Follow_the_Lumarets_takes_two_after_life_gained(bool gained, int hand)
    {
        var game = Start();
        if (gained) game.Emit(new LifeChanged(P0, 1, "test"));
        Cast(game, "Follow the Lumarets");
        Assert.Equal((hand, 40 - hand), (Hand(game), Library(game)));
    }

    [Fact]
    public void Merchants_Dockhand_looks_at_as_many_as_it_tapped()
    {
        var game = Start(new Do("Third|Fourth|Rock", number: 3));
        var it = Put(game, "Merchant's Dockhand");
        foreach (var i in new int[4]) Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        var d = Top(game, Creature("Fourth")); var c = Top(game, Creature("Third")); var b = Top(game, Creature("Second")); var a = Top(game, Creature("First"));
        Use(game, it);
        Assert.Equal(("Library,Library,Hand,Library", d), (Zones(game, a, b, c, d), game.P0().Library[0]));
    }

    [Fact]
    public void Romana_II_copies_a_token_of_this_turn()
    {
        var game = Start();
        var it = Put(game, "Romana II");
        Cast(game, "Raise the Alarm");
        Assert.Equal(2, Tokens(game).Count);
        Use(game, it);
        Assert.Equal((3, 1), (Tokens(game).Count, Tokens(game).Count(x => x.Tapped)));
        game.Emit(new Untapped(it));
        Next(game, P0);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Protean_Thaumaturge_keeps_its_ability()
    {
        var game = Start(new Do("One|Two"));
        var it = Put(game, "Protean Thaumaturge");
        var one = Put(game, Creature("One", 5, 5), P1);
        Put(game, Creature("Two", 6, 6), P1);
        Enter(game, "Glorious Anthem");
        Assert.Equal("6/6", PT(game, it));
        Dies(game, one);
        Enter(game, "Glorious Anthem");
        Assert.Equal("8/8", PT(game, it));
    }

    [Fact]
    public void Anikthea_makes_a_Zombie_of_an_enchantment()
    {
        var game = Start();
        var card = Put(game, "Glorious Anthem", P0, Zone.Graveyard);
        Enter(game, "Anikthea, Hand of Erebos");
        Assert.Equal((Zone.Exile, "4/4"), (In(game, card), PT(game, Tokens(game).Single().Id)));
        Assert.True(Now(game, Tokens(game)[0].Id).Types.Contains("Enchantment") && Now(game, Tokens(game)[0].Id).Subtypes.Contains("Zombie"));
    }

    [Fact]
    public void Feldons_token_is_gone_after_the_end_step()
    {
        var game = Start();
        var it = Put(game, "Feldon of the Third Path");
        var dead = Put(game, Creature("Big", 6, 5), P0, Zone.Graveyard);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, "6/5", true, true), (In(game, dead), PT(game, Tokens(game).Single().Id), Has(game, Tokens(game)[0].Id, "Haste"), Now(game, Tokens(game)[0].Id).Types.Contains("Artifact")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    /// <summary>"You may (do it to so many). If you do": with fewer there is nothing done, and nothing had for it (118.3, 118.12).</summary>
    [Theory]
    [InlineData("Thrilling Discovery", 1, 1)]
    [InlineData("Thrilling Discovery", 2, 3)]
    [InlineData("Aegis Sculptor", 1, 0)]
    [InlineData("Aegis Sculptor", 2, 1)]
    [InlineData("Raff, Weatherlight Stalwart", 0, 0)]
    [InlineData("Raff, Weatherlight Stalwart", 1, 1)]
    [InlineData("Rent Is Due", 1, 0)]
    [InlineData("Rent Is Due", 2, 1)]
    [InlineData("Giant Opportunity", 1, 0)]
    [InlineData("Giant Opportunity", 2, 1)]
    [InlineData("Leviathan", 1, 0)]
    [InlineData("Leviathan", 2, 1)]
    [InlineData("Mercurial Spelldancer", 1, 0)]
    [InlineData("Mercurial Spelldancer", 2, 1)]
    public void Part_of_an_optional_price_is_no_price(string name, int have, int gets)
    {
        var game = Start(new Do("P1"));
        int got;
        switch (name)
        {
            case "Thrilling Discovery":
                for (var i = 0; i < have; i++) Put(game, Bear, P0, Zone.Hand);
                Cast(game, name);
                got = Hand(game);
                break;
            case "Aegis Sculptor":
                var it = Put(game, name);
                for (var i = 0; i < have; i++) Put(game, Bear, P0, Zone.Graveyard);
                Begin(game, Step.Upkeep);
                got = Counters(game, it);
                break;
            case "Raff, Weatherlight Stalwart":
                Put(game, name);
                for (var i = 0; i < have; i++) Put(game, Bear, P0);
                Cast(game, "Lightning Bolt");
                got = Hand(game);
                break;
            case "Rent Is Due":
                it = Put(game, name);
                for (var i = 0; i < have; i++) Put(game, Bear, P0);
                Begin(game, Step.End);
                got = Hand(game);
                Assert.Equal(have == 2 ? Zone.Battlefield : Zone.Graveyard, In(game, it));
                break;
            case "Giant Opportunity":
                for (var i = 0; i < have; i++) Put(game, Thing("Snack", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
                Cast(game, name);
                got = Tokens(game).Count(x => x.Card.Power == 7);
                Assert.Equal(have == 2 ? 1 : 3, Tokens(game).Count);
                break;
            case "Leviathan":
                it = Put(game, name);
                game.Emit(new Tapped(it));
                for (var i = 0; i < have; i++) Put(game, "Island");
                Begin(game, Step.Upkeep);
                got = game.State.Object(it).Tapped ? 0 : 1;
                break;
            default:
                it = Put(game, name);
                Count(game, it, "oil", have - Counters(game, it, "oil"));
                Hit(game, it, P1, 1);
                Cast(game, "Lightning Bolt");
                got = (19 - Life(game, P1)) / 3 - 1;
                break;
        }
        Assert.Equal(gets, got);
    }

    /// <summary>"Search its controller's graveyard, hand, and library for all cards with the same name": the controller of what was countered or exiled.</summary>
    [Theory]
    [InlineData("Counterbore")]
    [InlineData("Quash")]
    [InlineData("Eradicate")]
    [InlineData("Deicide")]
    [InlineData("Extirpate")]
    [InlineData("Lobotomy")]
    [InlineData("Reap Intellect")]
    [InlineData("Shimian Specter")]
    [InlineData("Kotose, the Silent Spider")]
    public void Every_card_of_the_name_goes(string name)
    {
        var game = Start(new Do("Lightning Bolt|Foe|P1", number: 1), new Do("P0"));
        var spell = name is "Counterbore" or "Quash";
        var card = spell ? Named("Lightning Bolt") : name == "Deicide" ? Thing("Foe", "{1}", "Enchantment") with { Subtypes = ["God"] } : Creature("Foe");
        var hand = Put(game, card, P1, Zone.Hand); var library = Top(game, card, P1);
        var other = Put(game, Bear, P1, Zone.Graveyard);
        var it = name is "Eradicate" or "Deicide" ? Put(game, card, P1) : name is "Extirpate" or "Kotose, the Silent Spider" ? Put(game, card, P1, Zone.Graveyard) : library;
        if (spell) it = Cast(game, "Lightning Bolt", P1, settle: false);
        if (name == "Shimian Specter") Hit(game, Put(game, name), P1, 2);
        else if (name[0] == 'K') Enter(game, name);
        else Cast(game, name);
        Assert.Equal(("Exile,Exile,Graveyard", spell ? it : it, Zone.Exile), (Zones(game, hand, library, other), it, In(game, it)));
    }

    [Theory]
    [InlineData("Blackmail", 3)]
    [InlineData("Noggin Whack", 2)]
    [InlineData("Klaw, Sonic Subjugator", 3)]
    [InlineData("Thieving Sprite", 3)]
    [InlineData("Bala Ged Thief", 3)]
    [InlineData("Pulse of the Dross", 3)]
    public void One_of_the_cards_shown_is_discarded(string name, int left)
    {
        var game = Start(new Do("P1"));
        foreach (var i in new int[4]) Put(game, Bear, P1, Zone.Hand);
        if (Named(name).IsCreature) Enter(game, name); else Cast(game, name);
        Assert.Equal((left, 4 - left), (Hand(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("Scythe of the Wretched")]
    [InlineData("Unscythe, Killer of Kings")]
    [InlineData("Vampiric Embrace")]
    public void What_the_bearer_damaged_dies(string name)
    {
        var game = Start();
        var it = Put(game, name);
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(it, bear));
        Settle(game);
        var foe = Put(game, Creature("Foe", 2, 1), P1);
        Hit(game, bear, foe, 2);
        if (name[0] == 'S') Assert.Equal(1, On(game, "Foe"));
        if (name[0] == 'U') Assert.Equal((Zone.Exile, 1), (In(game, foe), Tokens(game).Count));
        if (name[0] == 'V') Assert.Equal(1, Counters(game, bear));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Secrets_of_the_Golden_City_with_the_blessing(bool blessed, int drawn)
    {
        var game = Start();
        if (blessed) foreach (var i in new int[10]) Put(game, "Forest");
        Cast(game, "Secrets of the Golden City");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, 18)]
    [InlineData(false, Zone.Battlefield, 20)]
    public void Vectis_Dominator_taps_unless_they_pay(bool pays, Zone zone, int life)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Put(game, "Vectis Dominator");
        var foe = Put(game, Creature("Foe"), P1);
        Use(game, it);
        Assert.Equal((zone, life, !pays), (In(game, foe), Life(game, P1), game.State.Object(foe).Tapped));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Chart_a_Course_keeps_both_after_an_attack(bool attacked, int hand)
    {
        var game = Start();
        if (attacked) { Attack(game, Put(game, Bear, P0)); Begin(game, Step.Main2); }
        Cast(game, "Chart a Course");
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    public void Incubation_Druid_adds_three_with_a_counter(int counters, int mana)
    {
        var game = Start();
        var it = Put(game, "Incubation Druid");
        Put(game, "Forest", P0);
        if (counters > 0) Count(game, it, "+1/+1", 1);
        game.Emit(new Tapped(game.Find("Forest", Zone.Battlefield).Id));
        // Three green mana or one: what it can pay for shows it.
        var three = Put(game, Creature("Three", cost: "{G}{G}{G}"), P0, Zone.Hand); var one = Put(game, Creature("One", cost: "{G}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var legal = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((mana == 3, true), (legal.Contains(three), legal.Contains(one)));
    }

    [Theory]
    [InlineData(true, 0, 11)]
    [InlineData(false, 3, 20)]
    public void Sword_Point_Diplomacy_asks_for_each_card(bool pays, int drawn, int life)
    {
        var game = Start(second: new Do(yes: pays));
        Cast(game, "Sword-Point Diplomacy");
        Assert.Equal((drawn, life, 3 - drawn), (Hand(game), Life(game, P1), game.P0().Exile.Count));
    }

    [Theory]
    [InlineData(true, 0, 15)]
    [InlineData(false, 3, 20)]
    public void Blazing_Salvo_lets_the_controller_take_five(bool takes, int damage, int life)
    {
        var game = Start(second: new Do(yes: takes));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Blazing Salvo");
        Assert.Equal((damage, life), (game.State.Object(foe).Damage, Life(game, P1)));
    }

    [Fact]
    public void Chatterfang_adds_as_many_Squirrels()
    {
        var game = Start();
        Put(game, "Chatterfang, Squirrel General");
        Cast(game, "Raise the Alarm");
        Assert.Equal((2, 2), (Tokens(game).Count(x => x.Card.Subtypes.Contains("Soldier")), Tokens(game).Count(x => x.Card.Subtypes.Contains("Squirrel"))));
    }

    [Theory]
    [InlineData("{4}", 1)]
    [InlineData("{5}", 3)]
    public void Prismari_Pianist_makes_three_for_a_large_spell(string cost, int tokens)
    {
        var game = Start();
        Put(game, "Prismari Pianist");
        Cast(game, Thing("Spell", cost, "Sorcery"));
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Insubordination_punishes_staying_home(bool attacks, int life)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Insubordination");
        Next(game, P1);
        if (attacks) Attack(game, foe);
        Begin(game, Step.End, P1);
        Assert.Equal(life, Life(game, P1));
        Next(game, P0, Step.End);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(2, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Deep_Spawn_needs_two_cards_to_mill(int cards, Zone ends)
    {
        var game = Start();
        var it = Put(game, "Deep Spawn");
        foreach (var id in game.P0().Library.Skip(cards).ToList()) game.MoveToZone(id, Zone.Exile);
        Begin(game, Step.Upkeep);
        Assert.Equal(ends, In(game, it));
    }

    [Theory]
    [InlineData(true, 20, 0)]
    [InlineData(false, 17, 1)]
    public void Torment_of_Venom_offers_a_way_out(bool yes, int life, int rocks)
    {
        var game = Start(second: new Do(yes: yes, says: yes ? "sacrific" : null));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Cast(game, "Torment of Venom");
        Assert.Equal(("2/2", life, rocks), (PT(game, foe), Life(game, P1), On(game, "Rock", P1)));
    }

    [Fact]
    public void Fiendish_Duo_doubles_for_opponents_only()
    {
        var game = Start();
        var it = Put(game, "Fiendish Duo");
        Hit(game, it, P1, 3); Hit(game, it, P0, 3);
        Assert.Equal((14, 17), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Magmatic_Hellkites_land_comes_with_a_stun_counter()
    {
        var game = Start();
        var waste = Put(game, Thing("Waste", "", "Land"), P1);
        Enter(game, "Magmatic Hellkite");
        var plains = game.Find("Plains", Zone.Battlefield);
        Assert.Equal((Zone.Graveyard, P1, true, 1), (In(game, waste), plains.Controller, plains.Tapped, Counters(game, plains.Id, "stun")));
    }

    [Theory]
    [InlineData("Bouncer's Beatdown")]
    [InlineData("Khaaaaaaaaaaaannn!")]
    public void Dying_this_turn_is_exile(string name)
    {
        var game = Start(new Do("Foe", number: 2));
        Put(game, Creature("Mine", 4, 4), P0);
        var foe = Put(game, Creature("Foe", 2, 6), P1);
        Cast(game, name);
        Assert.Equal(4, game.State.Object(foe).Damage);
        Dies(game, foe);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Rethink_asks_for_the_spells_mana_value()
    {
        foreach (var (lands, countered) in new[] { (3, true), (4, false) })
        {
            var game = Start();
            Next(game, P1);
            var it = Cast(game, Creature("Four", cost: "{4}"), P1, settle: false);
            game.Emit(new PoolEmptied(P1));
            game.Emit(new ManaAdded(P1, Color.Red, lands));
            Cast(game, "Rethink");
            Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        }
    }

    [Fact]
    public void Zealous_Inquisitor_and_Carom_send_one_damage_elsewhere()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Zealous Inquisitor");
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Use(game, it);
        Hit(game, foe, it, 1);
        Assert.Equal((0, 1), (game.State.Object(it).Damage, game.State.Object(foe).Damage));
        var bear = Put(game, Creature("Mine", 1, 5), P0);
        game = Start(new Do("Mine|Foe"));
        bear = Put(game, Creature("Mine", 1, 5), P0); foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Carom");
        Hit(game, foe, bear, 3);
        Assert.Equal((2, 1, 1), (game.State.Object(bear).Damage, game.State.Object(foe).Damage, Hand(game)));
    }

    [Fact]
    public void Command_Bridge_taps_something_or_goes()
    {
        var game = Start();
        var it = Enter(game, "Command Bridge");
        Assert.Equal(Zone.Graveyard, In(game, it));
        var bear = Put(game, Bear, P0);
        it = Enter(game, "Command Bridge");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), game.State.Object(bear).Tapped));
    }

    [Fact]
    public void Dont_Move_lasts_until_your_next_turn()
    {
        var game = Start();
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1); var c = Put(game, Creature("C"), P1);
        game.Emit(new Tapped(a));
        Cast(game, "Don't Move");
        Assert.Equal("Graveyard,Battlefield", Zones(game, a, b));
        Next(game, P1);
        Attack(game, b);
        Assert.Equal(Zone.Graveyard, In(game, b));
        Next(game, P0);
        game.Emit(new Tapped(c));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, c));
    }

    [Fact]
    public void Back_for_More_fights()
    {
        var game = Start(new Do("Big|Foe"));
        var big = Put(game, Creature("Big", 4, 6), P0, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Back for More");
        Assert.Equal((Zone.Battlefield, 2, 4), (In(game, big), game.State.Object(big).Damage, game.State.Object(foe).Damage));
    }

    [Fact]
    public void Moonstone_plays_what_was_discarded()
    {
        var game = Start();
        Put(game, "Moonstone, Harsh Mistress");
        Put(game, "Misty Knight, Hero for Hire");
        var card = Put(game, Bear, P0, Zone.Hand);
        Use(game, game.Find("Misty Knight, Hero for Hire").Id);
        Assert.Equal(Zone.Exile, In(game, card));
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, card));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Blood_Spatter_Analysis_goes_with_the_fifth_stain()
    {
        var game = Start();
        var it = Enter(game, "Blood Spatter Analysis");
        Count(game, it, "bloodstain", 3);
        var bear = Put(game, Bear, P0);
        Dies(game, Put(game, Creature("Foe"), P1));
        Assert.Equal((Zone.Battlefield, 4, 39), (In(game, it), Counters(game, it, "bloodstain"), Library(game)));
        Dies(game, bear);
        Assert.Equal("Graveyard,Hand", Zones(game, it, bear));
    }

    [Fact]
    public void Macabre_Mockery_is_theirs_again_in_the_graveyard()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1, Zone.Graveyard);
        Cast(game, "Macabre Mockery");
        Assert.Equal((P0, "4/2", true), (game.State.Object(foe).Controller, PT(game, foe), Has(game, foe, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1), (In(game, foe), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Amplifire_is_twice_the_creature_revealed()
    {
        var game = Start();
        var it = Put(game, "Amplifire");
        Top(game, Creature("Big", 3, 4)); Top(game, "Forest");
        Begin(game, Step.Upkeep);
        Assert.Equal("6/8", PT(game, it));
        Next(game, P1);
        Assert.Equal(("6/8", 42), (PT(game, it), Library(game)));
        Next(game, P0);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Teferis_Time_Twist_gives_a_creature_a_counter(bool creature, int counters)
    {
        var game = Start();
        var it = Put(game, creature ? Bear : Thing("Rock", "{1}", "Artifact"), P0);
        Cast(game, "Teferi's Time Twist");
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, counters), (In(game, it), Counters(game, it)));
    }

    [Fact]
    public void Red_Hulk_hits_another_target()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Red Hulk");
        Hit(game, it, it, 1);
        Hit(game, it, it, 1);
        Assert.Equal((2, 17), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Incubation_Druid_tapped_with_a_counter_makes_three()
    {
        var game = Start();
        game.TapsForManaByHand = [P0];
        var it = Put(game, "Incubation Druid");
        Put(game, "Forest", P0);
        Count(game, it, "+1/+1", 1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == it), P0);
        Assert.Equal(3, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("Caparocti Sunborn", 1)]
    [InlineData("Tidal Terror", 1)]
    [InlineData("Aziza, Mage Tower Captain", 2)]
    [InlineData("Old One Eye", 1)]
    public void Too_few_to_tap_or_discard_do_nothing(string name, int have)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, name, P0, name == "Old One Eye" ? Zone.Graveyard : Zone.Battlefield);
        // (The attacker itself is tapped.)
        for (var i = 0; i < (name[0] == 'A' ? have - 1 : have); i++) Put(game, Bear, P0, name == "Old One Eye" ? Zone.Hand : Zone.Battlefield);
        if (name == "Old One Eye") Begin(game, Step.Main1);
        else if (name[0] == 'A') Cast(game, "Lightning Bolt");
        else Attack(game, it);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Test Bear" && x.Tapped);
        if (name[0] == 'O') Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        if (name[0] == 'A') Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(1, "Deny the Witch", 1)]
    [InlineData(1, "Ertai Resurrected", 0)]
    public void The_countered_spells_controller(int mine, string name, int expected)
    {
        var game = Start(new Do(says: "counter"), new Do("P0"));
        if (mine > 0) Put(game, Bear, P0);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, name);
        Assert.Equal(20, Life(game));
        if (name[0] == 'D') Assert.Equal(20 - expected, Life(game, P1));
        else Assert.Equal((1, 0), (Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Faerie_Artisans_keeps_the_new_token()
    {
        var game = Start();
        Put(game, "Faerie Artisans");
        Put(game, Creature("One"), P1); Settle(game);
        Put(game, Creature("Two"), P1); Settle(game);
        Assert.Equal((0, 1, true), (On(game, "One"), On(game, "Two"), Now(game, Tokens(game)[0].Id).Types.Contains("Artifact")));
    }

    [Fact]
    public void Touch_of_Moonglove_costs_two_life()
    {
        var game = Start();
        var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe", 2, 5), P1);
        Cast(game, "Touch of Moonglove");
        Hit(game, bear, foe, 3);
        Assert.Equal((Zone.Graveyard, 18, 20), (In(game, foe), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Kumanos_Blessing_exiles_what_the_bearer_damaged()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe", 2, 2), P1);
        Cast(game, "Kumano's Blessing");
        Hit(game, bear, foe, 3);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData("Conspiracy Theorist")]
    [InlineData("Banon, the Returners' Leader")]
    public void Paid_and_discarded_draws(string name)
    {
        var game = Start();
        var it = Put(game, name);
        var card = Put(game, "Forest", P0, Zone.Hand);
        Mana(game);
        Attack(game, it);
        Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Fact]
    public void Unnatural_Hunger_wants_another_creature()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 4, 4), P1);
        Cast(game, "Unnatural Hunger");
        Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 16), (In(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Withdraw_takes_two_creatures()
    {
        var game = Start(new Do("Foe|Two"), new Do(yes: false));
        var a = Put(game, Creature("Foe"), P1); var b = Put(game, Creature("Two"), P1);
        Cast(game, "Withdraw");
        Assert.Equal("Hand,Hand", Zones(game, a, b));
    }

    [Theory]
    [InlineData("Queen Allenal of Ruadach", "Soldier", 3)]
    [InlineData("Quina, Qu Gourmet", "Frog", 1)]
    [InlineData("Case of the Pilfered Proof", "Clue", 0)]
    public void One_more_token_however_many(string name, string type, int count)
    {
        var game = Start();
        Put(game, name);
        Cast(game, "Raise the Alarm");
        Assert.Equal(count, Tokens(game).Count(x => x.Card.Subtypes.Contains(type)));
    }

    [Fact]
    public void Isareth_returns_a_creature_of_the_X_paid()
    {
        var game = Start(new Do("Three|Two", number: 3));
        var it = Put(game, "Isareth the Awakener");
        var three = Put(game, Creature("Three", cost: "{3}"), P0, Zone.Graveyard); var two = Put(game, Creature("Two", cost: "{2}"), P0, Zone.Graveyard);
        Mana(game);
        Attack(game, it);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, three), In(game, two)));
        Assert.Equal(1, Counters(game, three, "corpse"));
        Dies(game, three);
        Assert.Equal(Zone.Exile, In(game, three));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Dreamdew_Entrancer_draws_for_your_own(bool mine, int drawn)
    {
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), mine ? P0 : P1);
        Enter(game, "Dreamdew Entrancer");
        Assert.Equal((drawn, 3, true), (Hand(game), Counters(game, it, "stun"), game.State.Object(it).Tapped));
    }

    [Theory]
    [InlineData(1, "First strike", 1)]
    [InlineData(2, "Double strike", 1)]
    public void Urdnan_gives_one_or_the_other(int counters, string keyword, int one)
    {
        var game = Start();
        Put(game, "Urdnan, Dromoka Warrior");
        var bear = Put(game, Bear, P0);
        Count(game, bear, "+1/+1", counters);
        Attack(game, bear);
        Assert.Equal((true, one), (Has(game, bear, keyword) || Has(game, bear, keyword.Replace(" s", "S")) || Now(game, bear).Keywords.Any(x => x.Replace(" ", "").Equals(keyword.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)), Now(game, bear).Keywords.Count(x => x.Contains("strike", StringComparison.OrdinalIgnoreCase))));
    }

    [Fact]
    public void Tourachs_Canticle_takes_two()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Tourach's Canticle");
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Captain_America_untaps_each_creature_once_a_turn()
    {
        var game = Start();
        Put(game, "Captain America, Living Legend");
        var bear = Put(game, Bear, P0); var two = Put(game, Creature("Two"), P0);
        game.Emit(new Tapped(bear)); Settle(game);
        Assert.False(game.State.Object(bear).Tapped);
        game.Emit(new Tapped(bear)); Settle(game);
        Assert.True(game.State.Object(bear).Tapped);
        game.Emit(new Tapped(two)); Settle(game);
        Assert.False(game.State.Object(two).Tapped);
    }

    [Fact]
    public void Mazzy_plays_the_Aura_next_turn()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Mazzy, Truesword Paladin");
        var bear = Put(game, Bear, P0);
        var aura = Cast(game, "Holy Strength");
        Dies(game, bear);
        Assert.Equal(Zone.Exile, In(game, aura));
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, aura));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, aura));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Loyal_Inventor_wants_an_Assassin(bool assassin)
    {
        var game = Start(new Do("Rock"));
        if (assassin) Put(game, Creature("Knife", type: "Assassin"), P0);
        var rock = Top(game, Thing("Rock", "{1}", "Artifact")); Top(game, "Forest");
        Enter(game, "Loyal Inventor");
        Assert.Equal((assassin ? Zone.Hand : Zone.Library, !assassin), (In(game, rock), game.P0().Library[0] == rock));
    }

    [Fact]
    public void Illuminate_with_both_kickers()
    {
        var game = Start(new Do("Foe", number: 3));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Illuminate", each: 6);
        Assert.Equal((3, 17, 3), (game.State.Object(foe).Damage, Life(game, P1), Hand(game)));
        game = Start(new Do("Foe", number: 3, yes: false));
        foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Illuminate", each: 6);
        Assert.Equal((3, 20, 0), (game.State.Object(foe).Damage, Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Scion_of_the_Ur_Dragon_is_the_card_until_end_of_turn()
    {
        var game = Start();
        var it = Put(game, "Scion of the Ur-Dragon");
        var dragon = Top(game, Creature("Wyrm", 7, 7, "Dragon"));
        Use(game, it);
        Assert.Equal((Zone.Graveyard, "7/7"), (In(game, dragon), PT(game, it)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Cruel_Deceiver_destroys_what_it_damaged()
    {
        var game = Start();
        var it = Put(game, "Cruel Deceiver");
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Hit(game, it, foe, 1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Use(game, it, "reveal the top");
        Hit(game, it, foe, 1);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Lashknife_Barrier_takes_one_off()
    {
        var game = Start();
        Put(game, "Lashknife Barrier");
        var bear = Put(game, Creature("Mine", 1, 9), P0); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Hit(game, foe, bear, 3); Hit(game, bear, foe, 3); Hit(game, foe, bear, 1);
        Assert.Equal((2, 3), (game.State.Object(bear).Damage, game.State.Object(foe).Damage));
    }

    [Fact]
    public void Curse_of_the_Swine_gives_each_controller_boars()
    {
        var game = Start(new Do("A|B|C", number: 3));
        Put(game, Creature("A"), P1); Put(game, Creature("B"), P1); Put(game, Creature("C"), P0);
        Cast(game, "Curse of the Swine");
        Assert.Equal((1, 2), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Berserk_Murlodont_counts_the_blockers()
    {
        var game = Start();
        Put(game, "Berserk Murlodont");
        var beast = Put(game, Creature("Beast", 2, 2, "Beast"), P0);
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1);
        Attack(game, beast);
        Block(game, (a, beast), (b, beast));
        Assert.Equal("4/4", PT(game, beast));
    }

    [Fact]
    public void Cheering_Crowd_pays_the_player_whose_turn_it_is()
    {
        var game = Start();
        var it = Put(game, "Cheering Crowd");
        Next(game, P1);
        Assert.Equal((1, 1, 0), (Counters(game, it), game.P1().Pool.Total, game.P0().Pool.Total));
        Next(game, P0);
        Assert.Equal((2, 2), (Counters(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Voja_counts_Elves_and_Wolves()
    {
        var game = Start();
        var it = Put(game, "Voja, Jaws of the Conclave");
        var elf = Put(game, Creature("Elf", type: "Elf"), P0); Put(game, Creature("Elf", type: "Elf"), P0);
        Attack(game, it);
        Assert.Equal((2, 2, 1), (Counters(game, elf), Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Renewed_Solidarity_copies_this_turns_tokens_of_the_type()
    {
        var game = Start(new Do(says: "Soldier"));
        Put(game, "Renewed Solidarity");
        Cast(game, "Raise the Alarm");
        Begin(game, Step.End);
        Assert.Equal(4, Tokens(game).Count);
        Next(game, P0, Step.End);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Parallel_Evolution_gives_each_controller_copies()
    {
        var game = Start();
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Cast(game, "Parallel Evolution");
        Assert.Equal((4, 4), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Sword_of_War_and_Peace_counts_both_hands()
    {
        var game = Start();
        var it = Put(game, "Sword of War and Peace"); var bear = Put(game, Bear, P0);
        game.Emit(new Attached(it, bear));
        foreach (var i in new int[3]) Put(game, Bear, P1, Zone.Hand);
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Hand);
        Hit(game, bear, P1, 4);
        Assert.Equal((13, 22), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Azula_counts_players_who_discarded()
    {
        var game = Start();
        var it = Put(game, "Azula, Ruthless Firebender");
        Put(game, Bear, P0, Zone.Hand);
        var theirs = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new Discarded(P1, theirs));
        Attack(game, it);
        Assert.Equal(2, game.P0().Counters?.GetValueOrDefault("experience") ?? 0);
    }

    [Fact]
    public void Impulsivity_exiles_the_spell()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Enter(game, "Impulsivity");
        Assert.Equal((17, Zone.Exile), (Life(game, P1), In(game, bolt)));
    }

    [Fact]
    public void Gravebane_Zombie_goes_on_top()
    {
        var game = Start();
        var it = Put(game, "Gravebane Zombie");
        Dies(game, it);
        Assert.Equal(it, game.P0().Library[0]);
    }

    [Fact]
    public void Serpentine_Spike_deals_two_three_and_four()
    {
        var game = Start(new Do("A|B|C"));
        var ids = new[] { "A", "B", "C" }.Select(x => Put(game, Creature(x, 1, 4), P1)).ToArray();
        Cast(game, "Serpentine Spike");
        Assert.Equal([0, 2, 3], ids.Select(x => game.State.Object(x).Damage).Order());
        Assert.Equal(1, ids.Count(x => In(game, x) == Zone.Exile));
        Dies(game, ids.First(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(2, ids.Count(x => In(game, x) == Zone.Exile));
    }

    [Fact]
    public void Ravenous_Slime_grows_by_the_power()
    {
        var game = Start();
        var it = Put(game, "Ravenous Slime");
        var foe = Put(game, Creature("Foe", 3, 1), P1); var mine = Put(game, Bear, P0);
        Dies(game, foe); Dies(game, mine);
        Assert.Equal(("Exile,Graveyard", 3), (Zones(game, foe, mine), Counters(game, it)));
    }

    [Fact]
    public void Kurbis_protects_another_with_a_counter()
    {
        var game = Start(new Do("Two"));
        var it = Put(game, "Kurbis, Harvest Celebrant"); var two = Put(game, Creature("Two"), P0); var foe = Put(game, Creature("Foe"), P1);
        Count(game, it, "+1/+1", 2); Count(game, two, "+1/+1", 1);
        Use(game, it);
        Hit(game, foe, two, 9);
        Assert.Equal((1, 0), (Counters(game, it), game.State.Object(two).Damage));
    }

    [Fact]
    public void Phyrexian_Vindicator_sends_the_damage_on()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Phyrexian Vindicator"); var foe = Put(game, Creature("Foe"), P1);
        Hit(game, foe, it, 6);
        Assert.Equal((0, 14), (game.State.Object(it).Damage, Life(game, P1)));
    }

    [Fact]
    public void Pursuit_of_Knowledge_takes_a_counter_for_a_draw()
    {
        var game = Start(new Do(yes: true));
        var it = Put(game, "Pursuit of Knowledge");
        Cast(game, "Divination");
        Assert.Equal((0, 2, 40), (Hand(game), Counters(game, it, "study"), Library(game)));
    }

    [Fact]
    public void Captains_Maneuver_moves_the_next_X()
    {
        var game = Start(new Do("Mine|Foe", number: 2));
        var mine = Put(game, Creature("Mine", 1, 9), P0); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, "Captain's Maneuver");
        Hit(game, foe, mine, 5);
        Assert.Equal((3, 2), (game.State.Object(mine).Damage, game.State.Object(foe).Damage));
    }

    [Fact]
    public void Kotis_casts_from_their_library()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Kotis, the Fangkeeper");
        var four = Top(game, Creature("Four", cost: "{4}"), P1); var bolt = Top(game, "Lightning Bolt", P1);
        Hit(game, it, P1, 2);
        Assert.Equal((Zone.Exile, 15), (In(game, four), Life(game, P1)));
    }

    [Fact]
    public void Anim_Pakal_counts_after_the_counter()
    {
        var game = Start();
        var it = Put(game, "Anim Pakal, Thousandth Moon"); var bear = Put(game, Bear, P0);
        Count(game, it, "+1/+1", 1);
        Attack(game, bear);
        Assert.Equal((2, 2, true), (Counters(game, it), Tokens(game).Count, Tokens(game).All(x => x.Tapped)));
    }

    [Fact]
    public void Terror_Tide_counts_permanent_cards()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        Cast(game, "Terror Tide");
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Slumbering_Trudge_sleeps_for_what_X_lacks()
    {
        foreach (var (x, stun) in new[] { (1, 2), (3, 0) })
        {
            var game = Start(new Do(number: x));
            var it = Cast(game, "Slumbering Trudge");
            Assert.Equal((stun, x < 3), (Counters(game, it, "stun"), game.State.Object(it).Tapped));
        }
    }

    [Theory]
    [InlineData(4, 0, 0)]
    [InlineData(5, 1, 0)]
    [InlineData(10, 1, 3)]
    public void Kinetic_Ooze_grows_with_X(int x, int drawn, int more)
    {
        var game = Start(new Do("Mine|Rock", number: x));
        var mine = Put(game, Creature("Mine"), P0);
        Count(game, mine, "+1/+1", 3);
        var rock = Put(game, Thing("Rock", "{4}", "Artifact"), P1);
        var it = Cast(game, "Kinetic Ooze");
        Assert.Equal((Zone.Graveyard, drawn, 3 + more), (In(game, rock), Hand(game), Counters(game, mine)));
    }

    [Fact]
    public void Kin_Tree_Invocation_measures_toughness()
    {
        var game = Start();
        Put(game, Creature("Wall", 0, 5), P0); Put(game, Creature("Foe", 9, 9), P1);
        Cast(game, "Kin-Tree Invocation");
        Assert.Equal("5/5", PT(game, Tokens(game).Single().Id));
    }

    [Fact]
    public void Sequence_Engine_exiles_a_card_of_X()
    {
        var game = Start(new Do("Three|Two", number: 3));
        var it = Put(game, "Sequence Engine");
        var three = Put(game, Creature("Three", cost: "{3}"), P1, Zone.Graveyard); Put(game, Creature("Two", cost: "{2}"), P1, Zone.Graveyard);
        Use(game, it);
        Assert.Equal((Zone.Exile, "3/3"), (In(game, three), PT(game, Tokens(game).Single().Id)));
    }

    [Theory]
    [InlineData("Incursion Specialist")]
    [InlineData("Razzle-Dazzler")]
    public void The_second_spell_each_turn(string name)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, name);
        var before = Now(game, it).Power;
        Cast(game, "Lightning Bolt");
        Assert.Equal(before, Now(game, it).Power);
        Cast(game, "Lightning Bolt");
        var after = Now(game, it).Power;
        Assert.Equal(before + (name[0] == 'I' ? 2 : 1), after);
        Cast(game, "Lightning Bolt");
        Assert.Equal(after, Now(game, it).Power);
    }

    [Fact]
    public void Sevinne_copies_the_first_from_the_graveyard()
    {
        var game = Start(new Do("P1"));
        Put(game, "Sevinne, the Chronoclasm");
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
        foreach (var expected in new[] { 11, 8 })
        {
            var card = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
            game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, Free: true)));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            Assert.Equal(expected, Life(game, P1));
        }
    }

    [Fact]
    public void Harvestrite_Host_draws_the_second_time()
    {
        var game = Start();
        Enter(game, "Harvestrite Host");
        Assert.Equal(0, Hand(game));
        Put(game, Creature("Bun", type: "Rabbit"), P0); Settle(game);
        Assert.Equal(1, Hand(game));
        Put(game, Creature("Bun", type: "Rabbit"), P0); Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Strongarm_Tactics_spares_who_discarded_a_creature(bool creature)
    {
        var game = Start();
        Put(game, creature ? Bear : Named("Forest"), P1, Zone.Hand); Put(game, "Forest", P0, Zone.Hand);
        Cast(game, "Strongarm Tactics");
        Assert.Equal((16, creature ? 20 : 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Creeping_Dread_compares_the_types(bool same, int life)
    {
        var game = Start();
        Put(game, "Creeping Dread");
        Put(game, Bear, P0, Zone.Hand); Put(game, same ? Creature("Foe") : Named("Forest"), P1, Zone.Hand);
        Begin(game, Step.Upkeep);
        Assert.Equal((life, 20, 0), (Life(game, P1), Life(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Who_cant_discard(int held, int missed)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        // Who can discards, and loses as much to its "1+" line.
        var cruiser = Put(game, "Entropic Battlecruiser");
        Count(game, cruiser, "charge", 8);
        Attack(game, cruiser);
        Assert.Equal((17, 0), (Life(game, P1), Hand(game, P1)));
        game = Start();
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Enter(game, "Cruel Grimnarch");
        Assert.Equal(20 + 4 * missed, Life(game));
        game = Start();
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Attack(game, Put(game, "Aclazotz, Deepest Betrayal // Temple of the Dead"));
        Assert.Equal((missed, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{3}", 1)]
    [InlineData("{4}", 0)]
    public void Hollow_Marauder_draws_for_a_cheap_discard(string cost, int drawn)
    {
        var game = Start();
        Put(game, Creature("Foe", cost: cost), P1, Zone.Hand);
        Enter(game, "Hollow Marauder");
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Faerie_Slumber_Party_pays_for_the_opponents_creatures()
    {
        foreach (var theirs in new[] { false, true })
        {
            var game = Start();
            Put(game, Bear, theirs ? P1 : P0);
            Cast(game, "Faerie Slumber Party");
            Assert.Equal((theirs ? 2 : 0, 0), (Tokens(game).Count, game.State.Battlefield.Count(x => x.Card.Name == "Test Bear")));
        }
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 17)]
    public void Zoyowa_Lava_Tongue_burns_who_wont(bool yes, int life)
    {
        var game = Start(second: new Do(yes: yes));
        Put(game, "Zoyowa Lava-Tongue");
        Put(game, Bear, P1); Put(game, Bear, P1, Zone.Hand);
        Dies(game, Put(game, Bear, P0));
        Begin(game, Step.End);
        Assert.Equal((life, yes ? 1 : 2), (Life(game, P1), Hand(game, P1) + On(game, "Test Bear", P1)));
    }

    [Fact]
    public void Plaguecrafter_and_Momentum_Breaker_take_a_card_from_who_cant_sacrifice()
    {
        foreach (var name in new[] { "Plaguecrafter", "Momentum Breaker" })
            foreach (var creature in new[] { true, false })
            {
                var game = Start();
                if (creature) Put(game, Bear, P1);
                Put(game, Bear, P1, Zone.Hand);
                Enter(game, name);
                Assert.Equal((creature ? 1 : 0, 0), (Hand(game, P1), On(game, "Test Bear", P1)));
            }
    }

    [Fact]
    public void Scythe_Specter_hurts_the_greatest_card()
    {
        var game = Start();
        var it = Put(game, "Scythe Specter");
        Put(game, Creature("Foe", cost: "{5}"), P1, Zone.Hand);
        Hit(game, it, P1, 4);
        Assert.Equal((11, 0), (Life(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Consuming_Tide_keeps_one_each()
    {
        var game = Start();
        Put(game, Creature("A"), P0); Put(game, Creature("B"), P0); Put(game, Creature("C"), P1); Put(game, Creature("D"), P1); Put(game, Creature("E"), P1);
        Cast(game, "Consuming Tide");
        Assert.Equal((1, 1, 2, 2), (game.BattlefieldOf(0).Count(), game.BattlefieldOf(1).Count(), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Kwain_gains_life_for_who_drew()
    {
        var game = Start(second: new Do(yes: false));
        Use(game, Put(game, "Kwain, Itinerant Meddler"));
        Assert.Equal((1, 21, 0, 20), (Hand(game), Life(game), Hand(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Who_controls_one_draws()
    {
        var game = Start();
        Put(game, Creature("Big", 4, 4), P1); Put(game, Creature("Small", 3, 9), P0);
        Cast(game, "Shatter the Sky");
        Assert.Equal((0, 1, 0), (Hand(game), Hand(game, P1), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 14)]
    public void Grim_Reminder_remembers_the_spell_cast(bool cast, int life)
    {
        var game = Start(new Do("Lightning Bolt"), new Do("P0"));
        Top(game, "Lightning Bolt");
        if (cast) Cast(game, "Lightning Bolt", P1);
        Cast(game, "Grim Reminder");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Azula_counts_your_own_discard()
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Hand);
        Attack(game, Put(game, "Azula, Ruthless Firebender"));
        Assert.Equal((0, 1), (Hand(game), game.P0().CountersOf("experience")));
    }

    [Fact]
    public void Strefan_and_Teysa_count_players_who_lost_life()
    {
        foreach (var name in new[] { "Strefan, Maurer Progenitor", "Teysa, Opulent Oligarch" })
        {
            var game = Start();
            Put(game, name);
            Hit(game, Put(game, Bear, P0), P1, 1); Hit(game, Put(game, Bear, P1), P0, 1);
            Begin(game, Step.End);
            Assert.Equal(name[0] == 'S' ? 2 : 1, Tokens(game).Count);
        }
    }

    [Fact]
    public void Danny_Pink_counts_for_each_creature()
    {
        var game = Start();
        Put(game, "Danny Pink");
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Count(game, a, "+1/+1", 1); Count(game, a, "+1/+1", 1);
        Assert.Equal(1, Hand(game));
        Count(game, b, "+1/+1", 1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Nev_counts_the_first_spell_with_X_only()
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, "Nev, the Practical Dean");
        Cast(game, Bear);
        Cast(game, "Kinetic Ooze");
        var first = Counters(game, it);
        Cast(game, "Kinetic Ooze");
        Assert.Equal((2, 2), (first, Counters(game, it)));
    }

    [Fact]
    public void New_Way_Forward_turns_the_damage_round()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "New Way Forward");
        Hit(game, foe, P0, 3);
        Assert.Equal((20, 17, 3), (Life(game), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Timothar_brings_the_Vampire_back_after_the_Bat_hits()
    {
        var game = Start();
        Put(game, "Timothar, Baron of Bats");
        var vampire = Put(game, Creature("Fang", type: "Vampire"), P0);
        Mana(game);
        Dies(game, vampire);
        Assert.Equal((Zone.Exile, 1), (In(game, vampire), Tokens(game).Count));
        Hit(game, Tokens(game)[0].Id, P1, 1);
        Assert.Equal((1, 0), (On(game, "Fang"), Tokens(game).Count));
    }

    [Fact]
    public void Kinzu_copies_the_dead_as_one_one()
    {
        var game = Start();
        Put(game, "Kinzu of the Bleak Coven");
        var it = Put(game, Creature("Big", 5, 5), P0);
        Dies(game, it);
        Assert.Equal((Zone.Exile, 18, "1/1"), (In(game, it), Life(game), PT(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Zoraline_puts_a_finality_counter()
    {
        var game = Start();
        var it = Put(game, Bear, P0, Zone.Graveyard);
        Mana(game);
        Enter(game, "Zoraline, Cosmos Caller");
        Assert.Equal((Zone.Battlefield, 18, 1), (In(game, it), Life(game), Counters(game, it, "finality")));
    }

    [Fact]
    public void Ripples_of_Undeath_picks_from_the_milled()
    {
        var game = Start(new Do("Two"));
        Put(game, "Ripples of Undeath");
        Put(game, Creature("Two"), P0, Zone.Graveyard);
        var it = Top(game, Creature("One"));
        Mana(game);
        Begin(game, Step.Main1);
        Assert.Equal((1, 17, 37 + 1), (Hand(game), Life(game), Library(game)));
        Assert.Single(game.P0().Graveyard, x => game.State.Object(x).Card.Name == "Two");
    }

    [Fact]
    public void Dreamshaper_Shaman_reveals_until_a_permanent()
    {
        var game = Start(new Do("Rock"));
        Put(game, "Dreamshaper Shaman"); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        var bear = Top(game, Bear); var bolt = Top(game, "Lightning Bolt"); var land = Top(game, "Forest");
        Mana(game);
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Battlefield,Library,Library", Zones(game, rock, bear, bolt, land));
    }

    [Fact]
    public void Byway_Barterer_needs_no_cards_to_discard()
    {
        var game = Start();
        Put(game, "Byway Barterer");
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        Cast(game, Thing("Four", "{4}", "Artifact"));
        Assert.Equal((2, 2), (Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Creeping_Inn_counts_all_it_exiled()
    {
        var game = Start();
        var it = Put(game, "Hostile Hostel // Creeping Inn");
        game.Emit(new Transformed(it));
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Graveyard);
        Attack(game, it);
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        Attack(game, it);
        Assert.Equal((17, 23), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Emrakuls_Evangel_counts_itself()
    {
        var game = Start();
        var it = Put(game, "Emrakul's Evangel");
        Put(game, Bear, P0); Put(game, Bear, P0); Put(game, Creature("Drone", type: "Eldrazi"), P0);
        Use(game, it);
        Assert.Equal((3, 1, 0), (Tokens(game).Count, On(game, "Drone"), On(game, "Test Bear")));
    }

    [Fact]
    public void Rites_of_Initiation_counts_the_cards()
    {
        var game = Start(new Do(number: 2));
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Hand);
        var it = Put(game, Bear, P0);
        Cast(game, "Rites of Initiation");
        Assert.Equal((1 + (2 - (3 - Hand(game))), $"{2 + 3 - Hand(game)}/2"), (1 + (2 - (3 - Hand(game))), PT(game, it)));
        Assert.True(Hand(game) < 3);
    }

    [Fact]
    public void Rofellos_Gift_returns_as_many_enchantments()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Hand);
        Put(game, "Lightning Bolt", P0, Zone.Hand);
        foreach (var i in new int[3]) Put(game, "Glorious Anthem", P0, Zone.Graveyard);
        Cast(game, "Rofellos's Gift");
        Assert.Equal(5, Hand(game));
    }

    [Fact]
    public void Jasmine_Seer_gains_two_a_card()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, Creature("White", cost: "{W}"), P0, Zone.Hand);
        Put(game, Bear, P0, Zone.Hand);
        Use(game, Put(game, "Jasmine Seer"));
        Assert.Equal((24, 3), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Tymaret, Chosen from Death")]
    [InlineData("The Binding of the Titans")]
    public void Creature_cards_exiled_give_life(string name)
    {
        var game = Start();
        var a = Put(game, Bear, P1, Zone.Graveyard); var b = Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        var it = Put(game, name);
        if (name[0] == 'T' && name[1] == 'y') Use(game, it);
        else { Settle(game); foreach (var id in game.P0().Graveyard.Concat(game.P1().Graveyard).Where(x => x != a && x != b).ToList()) game.MoveToZone(id, Zone.Exile); Count(game, it, "lore", 1); }
        Assert.Equal(("Exile,Exile", 21), (Zones(game, a, b), Life(game)));
    }

    [Fact]
    public void Tip_the_Scales_uses_the_toughness()
    {
        var game = Start(new Do("Fodder"));
        Put(game, Creature("Fodder", 1, 3), P0); var foe = Put(game, Creature("Foe", 5, 5), P1);
        Cast(game, "Tip the Scales");
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Painbringer_counts_what_paid()
    {
        var game = Start(new Do("Foe"));
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        Use(game, Put(game, "Painbringer"));
        Assert.Equal((0, "2/2"), (game.P0().Graveyard.Count, PT(game, foe)));
    }

    [Fact]
    public void Ruinous_Intrusion_counts_the_exiled_permanent()
    {
        var game = Start(new Do("Rock|Test Bear"));
        var bear = Put(game, Bear, P0); Put(game, Thing("Rock", "{4}", "Artifact"), P1);
        Cast(game, "Ruinous Intrusion");
        Assert.Equal((4, 0), (Counters(game, bear), On(game, "Rock", P1)));
    }

    [Fact]
    public void Aether_Mutation_and_Carrion_count_the_creature_gone()
    {
        var game = Start();
        Put(game, Creature("Foe", cost: "{5}"), P1);
        Cast(game, "Aether Mutation");
        Assert.Equal((5, 1), (Tokens(game).Count, Hand(game, P1)));
        game = Start();
        Put(game, Creature("Mine", 4, 1), P0);
        Cast(game, "Carrion");
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Contest_of_Claws_discovers_the_excess()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Put(game, Creature("Mine", 5, 5), P0); var foe = Put(game, Creature("Foe", 2, 2), P1);
        Top(game, Creature("Three", cost: "{3}")); var four = Top(game, Creature("Four", cost: "{4}"));
        Cast(game, "Contest of Claws");
        Assert.Equal((Zone.Graveyard, Zone.Library, 1), (In(game, foe), In(game, four), On(game, "Three") + Hand(game)));
    }

    [Fact]
    public void The_Kenriths_Royal_Funeral_uses_the_greatest()
    {
        var game = Start(new Do("One|Two"));
        foreach (var (n, c) in new[] { ("One", "{2}"), ("Two", "{5}") }) Put(game, Creature(n, cost: c) with { Supertypes = ["Legendary"] }, P0, Zone.Graveyard);
        Enter(game, "The Kenriths' Royal Funeral");
        Assert.Equal((5, 15, 0), (Hand(game), Life(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Kry_Shield_uses_the_creatures_mana_value()
    {
        var game = Start();
        var it = Put(game, Creature("Mine", 2, 2, cost: "{4}"), P0);
        Use(game, Put(game, "Kry Shield"));
        Hit(game, it, P1, 2);
        Assert.Equal(("2/6", 20), (PT(game, it), Life(game, P1)));
    }

    [Fact]
    public void Slumbering_Tora_is_the_size_of_the_discarded_card()
    {
        var game = Start();
        var it = Put(game, "Slumbering Tora");
        Put(game, Creature("Ghost", type: "Spirit", cost: "{5}"), P0, Zone.Hand);
        Use(game, it);
        Assert.Equal("5/5", PT(game, it));
        Next(game, P1);
        Assert.DoesNotContain("Creature", Now(game, it).Types);
    }

    [Fact]
    public void The_Meep_sets_all_to_the_sacrificed_mana_value()
    {
        var game = Start(new Do("Fodder"));
        var it = Put(game, "The Meep"); Put(game, Creature("Fodder", cost: "{4}"), P0); var bear = Put(game, Bear, P0);
        Attack(game, it);
        Assert.Equal(("4/4", "4/4"), (PT(game, it), PT(game, bear)));
    }

    [Fact]
    public void Hedron_Matrix_and_Surge_of_Strength_use_mana_value()
    {
        var game = Start();
        var it = Put(game, Creature("Mine", 1, 1, cost: "{4}"), P0);
        game.Emit(new Attached(Put(game, "Hedron Matrix"), it));
        Assert.Equal("5/5", PT(game, it));
        Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Surge of Strength");
        Assert.Equal(("9/5", true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Bishop_of_Binding_uses_the_exiled_cards_power()
    {
        var game = Start(new Do("Foe|Bishop of Binding"));
        var foe = Put(game, Creature("Foe", 4, 4), P1);
        var it = Enter(game, "Bishop of Binding");
        Assert.Equal(Zone.Exile, In(game, foe));
        var before = Now(game, it).Power;
        Attack(game, it);
        Assert.Equal(before + 4, Now(game, it).Power);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Deekah_counts_the_spells_mana_value()
    {
        var game = Start(new Do("P1"));
        Put(game, "Deekah, Fractal Theorist");
        Cast(game, Thing("Four", "{4}", "Sorcery"));
        Assert.Equal("4/4", PT(game, Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData(false, "4/4")]
    [InlineData(true, "3/3")]
    public void Marsh_Casualties_kicked(bool kicked, string pt)
    {
        var game = Start(new Do("P1", yes: kicked));
        var foe = Put(game, Creature("Foe", 5, 5), P1); var mine = Put(game, Creature("Mine", 5, 5), P0);
        Cast(game, "Marsh Casualties");
        Assert.Equal((pt, "5/5"), (PT(game, foe), PT(game, mine)));
    }

    [Fact]
    public void Kheru_Lich_Lords_creature_leaves_at_your_next_end_step()
    {
        var game = Start();
        Put(game, "Kheru Lich Lord");
        var it = Put(game, Bear, P0, Zone.Graveyard);
        Mana(game);
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, true, true), (In(game, it), Has(game, it, "Flying"), Has(game, it, "Trample")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        it = Put(game, Bear, P0, Zone.Graveyard);
        Mana(game);
        Begin(game, Step.Upkeep);
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Ghoulish_Impetus_comes_back()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Next"), P1);
        var it = Cast(game, "Ghoulish Impetus");
        Assert.Equal("3/3", PT(game, foe));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Fade_from_History_gives_each_player_a_Bear(int theirs, int unused)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Cast(game, "Fade from History");
        Assert.Equal((0, 1, 0, unused), (Tokens(game).Count, Tokens(game, P1).Count, On(game, "Rock", P1), theirs));
    }

    [Fact]
    public void Planeswalkers_Mischief_leaves_the_casting_for_later()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Planeswalker's Mischief");
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Use(game, it);
        Assert.Equal((Zone.Exile, true), (In(game, bolt), CanCast(game, bolt)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, bolt));
    }

    [Theory]
    [InlineData("Erratic Mutation")]
    [InlineData("Erratic Explosion")]
    [InlineData("Goblin Machinist")]
    public void The_card_revealed_until_gives_the_number(string name)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Top(game, Creature("Three", cost: "{3}")); Top(game, "Forest");
        if (name[0] == 'G') { var it = Put(game, name); var power = Now(game, it).Power; Use(game, it); Assert.Equal(power + 3, Now(game, it).Power); }
        else Cast(game, name);
        if (name == "Erratic Mutation") Assert.Equal("5/6", PT(game, foe));
        if (name == "Erratic Explosion") Assert.Equal(3, game.State.Object(foe).Damage);
        Assert.Equal(42, Library(game));
    }

    [Fact]
    public void Reprocess_draws_for_each_permanent()
    {
        var game = Start();
        Put(game, "Forest"); Put(game, Bear, P0); Put(game, "Glorious Anthem");
        Cast(game, "Reprocess");
        Assert.Equal((2, 1), (Hand(game), game.BattlefieldOf(0).Count()));
    }

    [Fact]
    public void Ojer_Kaslem_reveals_that_many()
    {
        var game = Start();
        var it = Put(game, "Ojer Kaslem, Deepest Growth // Temple of Cultivation");
        var bear = Top(game, Bear); var second = Top(game, Creature("Two"));
        Hit(game, it, P1, 6);
        Assert.Equal((1, 1, 40), (game.State.Battlefield.Count(x => x.Card.IsLand), On(game, "Test Bear") + On(game, "Two"), Library(game)));
    }

    [Fact]
    public void Industrial_Advancement_looks_at_the_creatures_mana_value()
    {
        var game = Start(new Do("Fodder|Third|Second"));
        Put(game, "Industrial Advancement"); Put(game, Creature("Fodder", cost: "{2}"), P0);
        var third = Top(game, Creature("Third")); var second = Top(game, Creature("Second")); Top(game, "Forest");
        Begin(game, Step.End);
        Assert.Equal("Library,Battlefield", Zones(game, third, second));
    }

    [Fact]
    public void Words_of_Wind_returns_instead_of_a_draw()
    {
        var game = Start();
        var it = Put(game, "Words of Wind");
        Put(game, Bear, P0); Put(game, Creature("Foe"), P1);
        Use(game, it);
        Cast(game, "Divination");
        Assert.Equal((1, 39), (Hand(game, P1), Library(game)));
        Assert.Equal((2, 1), (Hand(game), game.BattlefieldOf(0).Count()));
    }

    [Fact]
    public void Massacre_Girl_chains()
    {
        var game = Start();
        var one = Put(game, Creature("One", 1, 1), P1); var two = Put(game, Creature("Two", 2, 2), P1); var four = Put(game, Creature("Four", 4, 4), P1);
        var it = Enter(game, "Massacre Girl");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", "1/1", "4/4"), (Zones(game, one, two, four, it), PT(game, four), PT(game, it)));
    }

    [Fact]
    public void Ferocity_of_the_Hunt_and_Invoke_Justice()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Ferocity of the Hunt");
        Dies(game, foe);
        Assert.Equal((1, true), (On(game, "Foe", P1), game.State.Battlefield.First(x => x.Card.Name == "Foe").Tapped));
        game = Start(new Do("Dead|P0"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        Cast(game, "Invoke Justice");
        Assert.Equal((Zone.Battlefield, 4), (In(game, dead), Counters(game, dead)));
    }

    [Theory]
    [InlineData("Forest", 0)]
    [InlineData("Lightning Bolt", 3)]
    public void Rona_takes_a_card_from_the_sources_controller(string held, int damage)
    {
        var game = Start(new Do("P1"));
        var rona = Put(game, "Rona, Herald of Invasion // Rona, Tolarian Obliterator");
        game.Emit(new Transformed(rona));
        var card = Put(game, held, P1, Zone.Hand);
        Hit(game, Put(game, Creature("Foe"), P1), rona, 1);
        Assert.Equal((20 - damage, held == "Forest" ? 1 : 0), (Life(game, P1), On(game, "Forest")));
        Assert.NotEqual(Zone.Hand, In(game, card));
    }

    [Fact]
    public void Ill_Timed_Explosion_uses_the_greatest_discarded()
    {
        var game = Start(new Do("Five|Two"));
        Put(game, Creature("Five", cost: "{5}"), P0, Zone.Hand); Put(game, Creature("Two", cost: "{2}"), P0, Zone.Hand);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Ill-Timed Explosion");
        Assert.Equal((2, 5), (Hand(game), game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Waste_Management_counts_creature_cards(bool kicked, int rogues)
    {
        var game = Start(new Do("P1|Dead", yes: kicked));
        foreach (var i in new int[3]) Put(game, Creature("Dead"), P1, Zone.Graveyard);
        Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Cast(game, "Waste Management");
        Assert.Equal((rogues, kicked ? 0 : 2), (Tokens(game).Count, game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 20)]
    public void Renegade_Reaper_gains_for_an_Angel(bool angel, int life)
    {
        var game = Start();
        Top(game, Creature("Top", type: angel ? "Angel" : "Bear"));
        Enter(game, "Renegade Reaper");
        Assert.Equal((life, 4), (Life(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Desperate_Research_exiles_the_rest()
    {
        var game = Start(new Do(says: "Test Bear"));
        Put(game, Bear, P0);
        Top(game, Bear); Top(game, Creature("Other")); Top(game, Bear);
        Cast(game, "Desperate Research");
        Assert.Equal((2, 5, 36), (Hand(game), game.State.InZone(Zone.Exile, P0).Count(), Library(game)));
    }

    [Fact]
    public void Rally_the_Ancestors_until_your_next_upkeep()
    {
        var game = Start(new Do(number: 2));
        var two = Put(game, Bear, P0, Zone.Graveyard); var three = Put(game, Creature("Three", cost: "{3}"), P0, Zone.Graveyard);
        var it = Cast(game, "Rally the Ancestors");
        Assert.Equal("Battlefield,Graveyard,Exile", Zones(game, two, three, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, two));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, two));
    }

    [Fact]
    public void Devastating_Onslaught_makes_X_hasty_copies()
    {
        var game = Start(new Do(number: 2));
        Put(game, Creature("Mine", 3, 3), P0);
        Cast(game, "Devastating Onslaught");
        Assert.Equal((3, true), (On(game, "Mine"), Tokens(game).All(x => Has(game, x.Id, "Haste"))));
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Mine"));
    }

    [Fact]
    public void Najal_copies_the_next_spell_only()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Najal, the Storm Runner");
        Mana(game);
        Attack(game, it);
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Distended_Mindbender_takes_one_of_each()
    {
        var game = Start();
        Put(game, Creature("Three", cost: "{3}"), P1, Zone.Hand); Put(game, Creature("Three", cost: "{3}"), P1, Zone.Hand);
        Put(game, Creature("Four", cost: "{4}"), P1, Zone.Hand); Put(game, Creature("Four", cost: "{4}"), P1, Zone.Hand);
        Cast(game, "Distended Mindbender");
        Assert.Equal(["Four", "Three"], game.P1().Graveyard.Select(x => game.State.Object(x).Card.Name).Order());
    }

    [Theory]
    [InlineData("Forest", 2)]
    [InlineData("Mountain", 4)]
    public void Goblin_Charbelcher_doubles_for_a_Mountain(string land, int damage)
    {
        var game = Start(new Do("P1"));
        Top(game, land); Top(game, Bear); Top(game, Bear);
        Use(game, Put(game, "Goblin Charbelcher"));
        Assert.Equal((20 - damage, 43), (Life(game, P1), Library(game)));
    }

    [Fact]
    public void Rionya_counts_the_spells_cast()
    {
        var game = Start(new Do("P1|Mine"), new Do("P0"));
        Put(game, "Rionya, Fire Dancer"); Put(game, Creature("Mine"), P0);
        Cast(game, "Lightning Bolt");
        Cast(game, "Lightning Bolt", P1);
        Begin(game, Step.BeginCombat);
        Assert.Equal(3, On(game, "Mine"));
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Mine"));
    }

    [Fact]
    public void Landslide_deals_as_many()
    {
        var game = Start(new Do("P1|Mountain"));
        foreach (var i in new int[3]) Put(game, "Mountain");
        Cast(game, "Landslide");
        Assert.Equal((17, 0), (Life(game, P1), On(game, "Mountain")));
    }

    [Theory]
    [InlineData(true, 1, 39)]
    [InlineData(false, 0, 39)]
    public void Scholar_of_Combustion_lets_the_card_be_cast(bool next, int unused, int library)
    {
        var game = Start();
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Enter(game, "Scholar of Combustion");
        Assert.Equal(Zone.Exile, In(game, bolt));
        Next(game, P1); Next(game, P0);
        if (!next) { Next(game, P1); Next(game, P0); }
        Assert.Equal((next, 1), (CanCast(game, bolt), unused + (next ? 0 : 1)));
        Assert.Equal(40, library + 1);
    }

    [Fact]
    public void Cosmic_Cube_casts_within_the_greatest_power()
    {
        var game = Start(new Do("P1"));
        Put(game, "Cosmic Cube"); var bear = Put(game, Creature("Mine", 1, 1), P0);
        var big = Top(game, Creature("Big", cost: "{2}")); Top(game, "Lightning Bolt");
        Attack(game, bear);
        Assert.Equal((17, Zone.Library), (Life(game, P1), In(game, big)));
    }

    [Fact]
    public void Thunderous_Velocipede_gives_one_or_three()
    {
        var game = Start();
        Put(game, "Thunderous Velocipede");
        Assert.Equal((1, 3), (Counters(game, Cast(game, Creature("Four", cost: "{4}"))), Counters(game, Cast(game, Creature("Five", cost: "{5}")))));
    }

    [Fact]
    public void Spider_Man_strengthens_the_others()
    {
        var game = Start();
        var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Spider-Man, Miles Morales");
        Assert.Equal((1, 0, 0, true), (Counters(game, bear), Counters(game, it), Counters(game, foe), Has(game, bear, "Trample")));
    }

    [Fact]
    public void Last_Laugh_and_its_chain()
    {
        var game = Start();
        Put(game, "Last Laugh"); Put(game, Creature("One", 1, 1), P1); var big = Put(game, Creature("Big", 5, 5), P1); var bear = Put(game, Bear, P0);
        Dies(game, bear);
        Assert.Equal((18, 18, 2), (Life(game), Life(game, P1), game.State.Object(big).Damage));
    }

    [Fact]
    public void Izzet_Staticaster_hits_every_one_of_the_name()
    {
        var game = Start(new Do("Foe"));
        var a = Put(game, Creature("Foe", 1, 5), P1); var b = Put(game, Creature("Foe", 1, 5), P0); var c = Put(game, Creature("Other", 1, 5), P1);
        Use(game, Put(game, "Izzet Staticaster"));
        Assert.Equal((1, 1, 0), (game.State.Object(a).Damage, game.State.Object(b).Damage, game.State.Object(c).Damage));
    }

    [Fact]
    public void Drana_has_the_defender_choose()
    {
        var game = Start(new Do("One"), new Do("Two"));
        var one = Put(game, Creature("One"), P0, Zone.Graveyard); var two = Put(game, Creature("Two"), P0, Zone.Graveyard);
        Attack(game, Put(game, "Drana, the Last Bloodchief"));
        Assert.Equal(("Graveyard,Battlefield", 1, true, P0), (Zones(game, one, two), Counters(game, two), Now(game, two).Subtypes.Contains("Vampire"), game.State.Object(two).Controller));
    }

    [Fact]
    public void Chelonian_Tackle_and_Arena_fight()
    {
        var game = Start(new Do("Mine|Foe"), new Do("Foe"));
        var mine = Put(game, Creature("Mine", 3, 3), P0); var foe = Put(game, Creature("Foe", 4, 9), P1);
        Cast(game, "Chelonian Tackle");
        Assert.Equal((4, 3), (game.State.Object(mine).Damage, game.State.Object(foe).Damage));
        game = Start(new Do("Mine|Foe"), new Do("Foe"));
        mine = Put(game, Creature("Mine", 3, 9), P0); foe = Put(game, Creature("Foe", 4, 9), P1);
        Use(game, Put(game, "Arena"));
        Assert.Equal((4, 3, true, true), (game.State.Object(mine).Damage, game.State.Object(foe).Damage, game.State.Object(mine).Tapped, game.State.Object(foe).Tapped));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Haazda_Marshal_needs_two_more(int others, int tokens)
    {
        var game = Start();
        var all = Enumerable.Range(0, others).Select(_ => Put(game, Bear, P0)).Prepend(Put(game, "Haazda Marshal")).ToArray();
        Attack(game, all);
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Fact]
    public void Rumor_Gatherer_draws_the_second_time()
    {
        var game = Start();
        Put(game, "Rumor Gatherer");
        Put(game, Bear, P0); Settle(game);
        Assert.Equal(0, Hand(game));
        Put(game, Bear, P0); Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Martyrs_Bond_has_them_lose_one_alike()
    {
        var game = Start();
        Put(game, "Martyr's Bond"); var bear = Put(game, Bear, P0);
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Dies(game, bear);
        Assert.Equal(Zone.Battlefield, In(game, rock));
        var foe = Put(game, Creature("Foe"), P1);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal("Battlefield,Graveyard", Zones(game, rock, foe));
    }

    [Fact]
    public void Norin_lets_you_play_the_blocked_creature()
    {
        var game = Start();
        Put(game, "Norin, Swift Survivalist"); var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe"), P1);
        Attack(game, bear);
        Block(game, (foe, bear));
        Assert.Equal(Zone.Exile, In(game, bear));
        Begin(game, Step.Main2);
        Assert.True(CanCast(game, bear));
    }

    [Fact]
    public void Daredevil_takes_the_mana_value()
    {
        var game = Start();
        var it = Put(game, "Daredevil, Fearless Fighter"); var top = Top(game, Creature("Three", cost: "{3}"));
        Attack(game, it);
        Assert.Equal((17, Zone.Exile), (Life(game), In(game, top)));
        Begin(game, Step.Main2);
        Assert.True(CanCast(game, top));
    }

    [Fact]
    public void Halo_Forager_casts_a_spell_of_X_from_any_graveyard()
    {
        var game = Start(new Do("Lightning Bolt|P1", number: 1));
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard); Put(game, "Divination", P1, Zone.Graveyard);
        Mana(game);
        Enter(game, "Halo Forager");
        Assert.Equal((17, Zone.Exile), (Life(game, P1), In(game, bolt)));
    }

    [Fact]
    public void Transforming_Flourish_gives_them_a_spell()
    {
        var game = Start(new Do("Foe"), new Do("P0"));
        Put(game, Creature("Foe"), P1);
        Top(game, "Lightning Bolt", P1); Top(game, "Forest", P1);
        Cast(game, "Transforming Flourish");
        Assert.Equal((17, 0, 40), (Life(game), On(game, "Foe", P1), Library(game, P1)));
    }

    [Fact]
    public void Xanders_Pact_costs_life()
    {
        var game = Start(new Do("P1"));
        var card = Top(game, Creature("Three", cost: "{3}"), P1);
        Cast(game, "Xander's Pact");
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((17, Zone.Battlefield), (Life(game), In(game, card)));
    }

    [Fact]
    public void Knowledge_Pool_swaps_spells()
    {
        var game = Start(new Do("Three|P1"));
        Put(game, Bear, P1);
        Top(game, Creature("Three", cost: "{3}"), P1);
        Enter(game, "Knowledge Pool");
        Assert.Equal(6, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
        var bolt = Cast(game, "Lightning Bolt");
        Assert.Equal((Zone.Exile, 1, 20), (In(game, bolt), On(game, "Three"), Life(game, P1)));
    }

    [Fact]
    public void Transcendent_Dragon_casts_what_it_countered()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Transcendent Dragon");
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
        Assert.Equal(Zone.Graveyard, In(game, bolt));
    }

    [Fact]
    public void Reinterpret_casts_one_of_equal_or_less_value()
    {
        var game = Start(new Do("Two|Three"), new Do("P0"));
        Next(game, P1);
        var it = Cast(game, Creature("Foe", cost: "{2}"), P1, settle: false);
        var three = Put(game, Creature("Three", cost: "{3}"), P0, Zone.Hand); var two = Put(game, Creature("Two", cost: "{2}"), P0, Zone.Hand);
        Cast(game, "Reinterpret");
        Assert.Equal("Graveyard,Hand,Battlefield", Zones(game, it, three, two));
    }

    [Fact]
    public void March_of_Reckless_Joy_allows_two_cards()
    {
        var game = Start(new Do(number: 3));
        foreach (var i in new int[3]) Top(game, Bear);
        Cast(game, "March of Reckless Joy");
        var exiled = game.State.InZone(Zone.Exile, P0).Select(x => x.Id).ToList();
        Assert.Equal(3, exiled.Count);
        foreach (var expected in new[] { true, true, false })
        {
            var card = exiled.First(x => In(game, x) == Zone.Exile);
            Assert.Equal(expected, CanCast(game, card));
            if (!expected) break;
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
        }
    }

    [Fact]
    public void Humble_Defector_goes_over()
    {
        var game = Start();
        var it = Put(game, "Humble Defector");
        Use(game, it);
        Assert.Equal((2, P1), (Hand(game), game.State.Object(it).Controller));
        Assert.Empty(Abilities(game, it, P1));
    }

    [Fact]
    public void Haunting_Voyage_returns_two_of_the_type()
    {
        var game = Start(new Do("Cat", says: "Cat"));
        foreach (var i in new int[3]) Put(game, Creature("Cat", type: "Cat"), P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Haunting Voyage");
        Assert.Equal((2, 0), (On(game, "Cat"), On(game, "Test Bear")));
    }

    [Fact]
    public void Faunsbane_Troll_exiles_what_it_fought()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Faunsbane Troll");
        Settle(game);
        if (!game.State.Battlefield.Any(x => x.AttachedTo == it)) game.Emit(new Attached(Put(game, "Holy Strength"), it));
        var foe = Put(game, Creature("Foe", 1, 2), P1);
        Use(game, it);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    /// <summary>"Return it. It's a Zombie in addition to its other types".</summary>
    [Theory]
    [InlineData("Valkyrie's Call", "Angel")]
    [InlineData("Terror of Towashi", "Phyrexian")]
    [InlineData("Portal to Phyrexia", "Phyrexian")]
    [InlineData("Lim-Dûl the Necromancer", "Zombie")]
    [InlineData("Necromantic Selection", "Zombie")]
    [InlineData("Call a Surprise Witness", "Spirit")]
    [InlineData("Xu-Ifit, Osteoharmonist", "Skeleton")]
    [InlineData("Breach the Multiverse", "Phyrexian")]
    [InlineData("Grave Betrayal", "Zombie")]
    [InlineData("Dread Slaver", "Zombie")]
    public void What_comes_back_has_one_more_type(string name, string type)
    {
        var game = Start(new Do("It"));
        var spell = name is "Necromantic Selection" or "Call a Surprise Witness" or "Breach the Multiverse";
        var alive = name is "Valkyrie's Call" or "Lim-Dûl the Necromancer" or "Necromantic Selection" or "Grave Betrayal" or "Dread Slaver";
        var it = Put(game, Creature("It", type: "Bear"), name is "Lim-Dûl the Necromancer" or "Grave Betrayal" or "Dread Slaver" ? P1 : P0, alive ? Zone.Battlefield : Zone.Graveyard);
        if (name == "Breach the Multiverse") foreach (var id in game.P1().Library.Take(10).ToList()) game.MoveToZone(id, Zone.Exile);
        var card = spell ? Cast(game, name) : Enter(game, name);
        Mana(game);
        if (name[0] == 'T') Attack(game, card);
        if (name[0] == 'P') Begin(game, Step.Upkeep);
        if (name[0] == 'X') Use(game, card);
        if (name == "Dread Slaver") Hit(game, card, it, 2);
        else if (alive && !spell) Dies(game, it);
        if (name[0] == 'G') Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), game.State.Object(it).Controller));
        Assert.Equal((true, true), (Now(game, it).Subtypes.Contains(type), Now(game, it).Subtypes.Contains("Bear")));
    }

    /// <summary>"You may cast it for as long as it remains exiled": not only as it's exiled.</summary>
    [Theory]
    [InlineData("Spelljack")]
    [InlineData("Kheru Spellsnatcher")]
    public void The_countered_card_may_be_cast_later(string name)
    {
        var game = Start(new Do(yes: false), new Do("P0"));
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        if (name == "Spelljack") Cast(game, name, each: 6);
        else { var it = Put(game, name); game.Emit(new TurnedFace(it, false)); Settle(game); }
        Assert.Equal((Zone.Exile, true), (In(game, bolt), CanCast(game, bolt)));
        Next(game, P0);
        Assert.True(CanCast(game, bolt));
    }

    [Fact]
    public void Spark_Double_and_Semesters_End_add_counters()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 3, 3), P0);
        var it = Cast(game, "Spark Double");
        Assert.Equal(("Mine", 1), (game.State.Object(it).Card.Name, Counters(game, it)));
        game = Start();
        mine = Put(game, Creature("Mine", 3, 3), P0);
        Cast(game, "Semester's End");
        Assert.Equal(Zone.Exile, In(game, mine));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, 1), (In(game, mine), Counters(game, mine)));
    }

    [Fact]
    public void Anduril_puts_one_counter_or_two()
    {
        foreach (var blessed in new[] { false, true })
        {
            var game = Start();
            if (blessed) foreach (var i in new int[10]) Put(game, "Forest");
            var bear = Put(game, Bear, P0); var other = Put(game, Bear, P0);
            var sword = Enter(game, "Andúril, Narsil Reforged");
            game.Emit(new Attached(sword, bear));
            Attack(game, bear);
            Assert.Equal((blessed ? 2 : 1, blessed ? 2 : 1), (Counters(game, bear), Counters(game, other)));
        }
    }

    [Theory]
    [InlineData(false, 0, 1)]
    [InlineData(true, 0, 3)]
    public void Rix_Maadi_Reveler_with_spectacle(bool paid, int unused, int hand)
    {
        var game = Start(new Do(says: "spectacle"));
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Hand);
        var it = Put(game, "Rix Maadi Reveler", P0, Zone.Hand);
        if (paid) Hit(game, Put(game, Bear, P0), P1, 1);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).ToList();
        game.Take(paid ? ways.LastOrDefault(x => x.Alternative >= 0) ?? ways.Last() : ways.First(x => x.Alternative < 0), P0);
        Settle(game);
        Assert.Equal((paid ? hand : 2, unused), (Hand(game), 0));
    }

    [Fact]
    public void The_Thing_doubles_every_kind()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "The Thing"); var mine = Put(game, Creature("Mine"), P0);
        Count(game, mine, "+1/+1", 2); Count(game, mine, "charge", 3);
        Mana(game);
        Attack(game, it);
        Assert.Equal((4, 6), (Counters(game, mine), Counters(game, mine, "charge")));
    }

    [Fact]
    public void Moira_and_Teshar_return_a_permanent_for_the_turn()
    {
        var game = Start(new Do("Dead"));
        Put(game, "Moira and Teshar"); var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Assert.Equal((Zone.Battlefield, true), (In(game, dead), Has(game, dead, "Haste")));
        Dies(game, dead);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Ugins_Binding_from_the_graveyard()
    {
        var game = Start();
        var it = Put(game, "Ugin's Binding", P0, Zone.Graveyard);
        var foe = Put(game, Creature("Foe"), P1); var land = Put(game, "Plains", P1); var mine = Put(game, Bear, P0);
        Cast(game, Thing("Six", "{6}", "Artifact"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Cast(game, Thing("Seven", "{7}", "Artifact"));
        Assert.Equal("Exile,Hand,Battlefield,Battlefield", Zones(game, it, foe, land, mine));
    }

    [Fact]
    public void Mistmeadow_Vanisher_blinks_when_tapped()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Mistmeadow Vanisher"); var foe = Put(game, Creature("Foe"), P1);
        game.Emit(new Tapped(it)); Settle(game);
        Assert.Equal(Zone.Exile, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Wiccans_card_is_there_until_your_next_end_step()
    {
        var game = Start(new Do("P1"));
        Put(game, "Wiccan, Young Avenger");
        var top = Top(game, Creature("Top"));
        Cast(game, "Lightning Bolt");
        Assert.True(CanCast(game, top));
        Begin(game, Step.End);
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Theory]
    [InlineData(0, 1, 20)]
    [InlineData(0, 2, 15)]
    [InlineData(1, 2, 20)]
    public void Quest_for_the_Nihil_Stone_wants_an_empty_hand(int held, int counters, int life)
    {
        var game = Start();
        var it = Put(game, "Quest for the Nihil Stone");
        Count(game, it, "quest", counters);
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Each_players_upkeep_is_about_that_player()
    {
        var game = Start();
        Put(game, "Call to the Grave"); Put(game, "Spiritual Sanctuary");
        Put(game, "Plains", P1); Put(game, Creature("Zed", type: "Zombie"), P1); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Bear, P0);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", 1, 21, 20), (Zones(game, foe, mine), On(game, "Zed", P1), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Rhys_doubles_the_creature_tokens()
    {
        var game = Start();
        var it = Put(game, "Rhys the Redeemed");
        Cast(game, "Raise the Alarm");
        Use(game, it, "for each creature token");
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Ao_puts_down_permanents_within_four()
    {
        var game = Start(new Do("A|B|C", says: "look at the top"));
        var it = Put(game, "Ao, the Dawn Sky");
        var a = Top(game, Creature("A", cost: "{2}")); var b = Top(game, Creature("B", cost: "{2}")); var c = Top(game, Creature("C", cost: "{1}")); var bolt = Top(game, "Lightning Bolt");
        Dies(game, it);
        Assert.Equal("Library,Battlefield,Battlefield,Library", Zones(game, a, b, c, bolt)); // C and B, taken from the top: A would make five
    }

    [Fact]
    public void Zoyowas_Justice_has_the_owner_discover()
    {
        var game = Start();
        foreach (var id in game.P1().Library.ToList()) game.MoveToZone(id, Zone.Exile);
        foreach (var i in new int[5]) Top(game, Creature("Card", cost: "{3}"), P1);
        var foe = Put(game, Creature("Foe", cost: "{3}"), P1);
        Cast(game, "Zoyowa's Justice");
        Assert.Equal((1, 5, 0), (On(game, "Card", P1) + On(game, "Foe", P1), Library(game, P1), game.BattlefieldOf(0).Count()));
    }

    [Fact]
    public void Viviens_Invocation_deals_the_creatures_power()
    {
        var game = Start(new Do("Big|Foe"));
        var big = Top(game, Creature("Big", 5, 5)); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Vivien's Invocation");
        Assert.Equal((Zone.Battlefield, 5), (In(game, big), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Genesis_Hydra_with_X()
    {
        var game = Start(new Do("Four|Three", number: 3));
        var three = Top(game, Creature("Three", cost: "{3}")); var four = Top(game, Creature("Four", cost: "{4}"));
        var it = Cast(game, "Genesis Hydra");
        Assert.Equal(("Battlefield,Library", "3/3"), (Zones(game, three, four), PT(game, it)));
    }

    [Theory]
    [InlineData("P0", "Amphin Mutineer")]
    [InlineData("P1", "Amphin Mutineer")]
    public void Amphin_Mutineer_pays_the_exiled_creatures_controller(string whose, string name)
    {
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), whose == "P0" ? P0 : P1);
        Enter(game, name);
        Assert.Equal((Zone.Exile, whose == "P0" ? 1 : 0, whose == "P0" ? 0 : 1), (In(game, it), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Thunderbolts_Conspiracy_makes_a_Hero_of_it()
    {
        var game = Start();
        Put(game, "Thunderbolts Conspiracy"); var it = Put(game, Creature("Bad", type: "Villain"), P0);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1, true, true), (In(game, it), Counters(game, it, "finality"), Now(game, it).Subtypes.Contains("Hero"), Now(game, it).Subtypes.Contains("Villain")));
    }

    [Fact]
    public void Orcish_Squatters_takes_a_land_while_it_stays()
    {
        var game = Start();
        var it = Put(game, "Orcish Squatters"); var land = Put(game, "Plains", P1);
        Attack(game, it);
        Block(game);
        Assert.Equal(P0, game.State.Object(land).Controller);
        Clash(game);
        Assert.Equal(20, Life(game, P1));
        Dies(game, it);
        Assert.Equal(P1, game.State.Object(land).Controller);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Ashling_counts_the_times_it_resolved(int times)
    {
        var game = Start(new Do("P1"));
        Put(game, "Ashling, Flame Dancer"); var foe = Put(game, Creature("Foe", 2, 9), P1);
        for (var i = 0; i < times; i++) { Put(game, Bear, P0, Zone.Hand); Cast(game, Thing("Spell", "{1}", "Sorcery")); }
        Assert.Equal((times >= 2 ? 18 : 20, times >= 2 ? 2 : 0), (Life(game, P1), game.State.Object(foe).Damage));
        if (times == 3) Assert.True(game.P0().Pool.Total > 0);
    }

    [Fact]
    public void Behind_the_Mask_sets_four_three()
    {
        var game = Start(yes(false));
        var it = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Cast(game, "Behind the Mask");
        Assert.Equal(("4/3", true), (PT(game, it), Now(game, it).Types.Contains("Creature")));
        Next(game, P1);
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        static IDecisionMaker yes(bool y) => new Do("Rock", yes: y);
    }

    [Fact]
    public void Brad_Boimler_adds_one_of_each_kind()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Brad Boimler, Eager Ensign"); var mine = Put(game, Creature("Mine"), P0);
        game.Emit(new Tapped(it)); Settle(game);
        Cast(game, "Battlegrowth");
        Assert.Equal(2, Counters(game, mine));
        Next(game, P0);
        Cast(game, "Battlegrowth");
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Cruelclaws_Heist_without_the_gift()
    {
        var game = Start(new Do(yes: false));
        var card = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Cruelclaw's Heist");
        Assert.Equal((Zone.Exile, false), (In(game, card), CanCast(game, card)));
        game = Start();
        card = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Cruelclaw's Heist");
        Assert.Equal((Zone.Exile, true), (In(game, card), CanCast(game, card)));
    }

    [Fact]
    public void Mawloc_exiles_what_it_fought()
    {
        var game = Start(new Do("Foe", number: 4));
        var foe = Put(game, Creature("Foe", 1, 3), P1);
        Cast(game, "Mawloc");
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Fatal_Fissure_waits_for_the_death()
    {
        var game = Start(new Do("Foe|Forest"));
        var land = Put(game, "Forest"); var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Fatal Fissure");
        Assert.Equal(0, Counters(game, land));
        Dies(game, foe);
        Assert.Equal((4, "4/4"), (Counters(game, land), PT(game, land)));
    }

    [Fact]
    public void Vizier_of_Deferment_only_those_that_fought()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Enter(game, "Vizier of Deferment");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        game = Start(new Do("Foe"));
        Next(game, P1);
        foe = Put(game, Creature("Foe"), P1);
        Attack(game, foe);
        Enter(game, "Vizier of Deferment");
        Assert.Equal(Zone.Exile, In(game, foe));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Glademuse_rewards_the_other_players_turn()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "Glademuse");
        Cast(game, "Lightning Bolt");
        Assert.Equal(0, Hand(game));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Trygon_Prime_makes_that_creature_unblockable()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Trygon Prime"); var mine = Put(game, Creature("Mine"), P0);
        Attack(game, it, mine);
        Assert.Equal((1, 1, true, false), (Counters(game, it), Counters(game, mine), Now(game, mine).Cant("BeBlocked"), Now(game, it).Cant("BeBlocked")));
    }

    [Fact]
    public void Sita_Varma_sets_the_others()
    {
        var game = Start(new Do(number: 3));
        var it = Put(game, "Sita Varma, Masked Racer"); var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe"), P1);
        var power = Now(game, it).Power;
        Use(game, it);
        Assert.Equal((3, power + 3, $"{power + 3}/{power + 3}", "2/2"), (Counters(game, it), Now(game, it).Power, PT(game, bear), PT(game, foe)));
    }

    [Fact]
    public void Legolas_untaps_once_a_turn()
    {
        var game = Start();
        var it = Put(game, "Legolas, Counter of Kills");
        foreach (var expected in new[] { false, true })
        {
            game.Emit(new Tapped(it));
            Put(game, "New Benalia"); Settle(game);
            Assert.Equal(expected, game.State.Object(it).Tapped);
        }
    }

    [Theory]
    [InlineData("Search Party Captain", 2)]
    [InlineData("Diregraf Rebirth", 1)]
    [InlineData("Gnoll War Band", 1)]
    public void Costs_less_for_what_happened(string name, int less)
    {
        var game = Start();
        var card = Put(game, name, P0, Zone.Hand);
        var full = game.State.Object(card).Card.ManaCost.ManaValue;
        int Cost() => game.CostToCast(game.State.Object(card), P0, game.State.Object(card).Card.ManaCost, null).ManaValue;
        Assert.Equal(full, Cost());
        var a = Put(game, Bear, P0); var b = Put(game, Bear, P0);
        if (name[0] == 'S') Attack(game, a, b);
        else if (name[0] == 'D') Dies(game, Put(game, Bear, P1));
        else Hit(game, a, P1, 1);
        Assert.Equal(full - less, Cost());
    }

    [Fact]
    public void Undead_Servant_and_Karn_count_their_kin()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, "Undead Servant", P0, Zone.Graveyard);
        Put(game, "Undead Servant", P1, Zone.Graveyard);
        Enter(game, "Undead Servant");
        Assert.Equal(2, Tokens(game).Count);
        Put(game, Thing("Red", "{R}", "Artifact"), P0); Put(game, Thing("Both", "{R}{G}", "Artifact"), P0); Put(game, Thing("Blue", "{U}", "Artifact"), P1);
        Enter(game, "Karn, Gilded Guardian");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Malanthrope_counts_the_creature_cards_exiled()
    {
        var game = Start(new Do("P1"));
        Put(game, Bear, P1, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard); Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        var it = Enter(game, "Malanthrope");
        Assert.Equal((2, 0), (Counters(game, it), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Woodvine_Elemental_pumps_all_attackers()
    {
        var game = Start();
        Top(game, Bear); Top(game, Bear, P1);
        var it = Put(game, "Woodvine Elemental"); var bear = Put(game, Bear, P0); var home = Put(game, Bear, P0);
        Attack(game, it, bear);
        Assert.Equal(("4/4", "2/2", 1, 1), (PT(game, bear), PT(game, home), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Twitching_Doll_counts_the_counters_it_had()
    {
        var game = Start();
        var it = Put(game, "Twitching Doll");
        Count(game, it, "nest", 3);
        Use(game, it, "sacrifice");
        Assert.Equal((3, true), (Tokens(game).Count, Has(game, Tokens(game)[0].Id, "Reach")));
    }

    [Theory]
    [InlineData("Michelangelo's Technique", 1)]
    [InlineData("Primeval Spawn", 3)]
    [InlineData("March from the Tomb", 2)]
    [InlineData("Patch Up", 1)]
    [InlineData("Protean Hulk", 2)]
    public void The_total_mana_value_is_a_limit(string name, int down)
    {
        var game = Start();
        var each = name switch { "Michelangelo's Technique" => 4, "Patch Up" => 2, _ => 3 };
        var grave = name is "March from the Tomb" or "Patch Up";
        for (var i = 0; i < 5; i++)
            if (grave) Put(game, Creature("Card", type: "Ally", cost: $"{{{each}}}"), P0, Zone.Graveyard); else Top(game, Creature("Card", type: "Ally", cost: $"{{{each}}}"));
        if (name is "Primeval Spawn" or "Protean Hulk") Dies(game, Cast(game, name)); else Cast(game, name);
        Assert.Equal(down, On(game, "Card"));
    }

    [Fact]
    public void Death_Mutation_counts_the_mana_value()
    {
        var game = Start();
        Put(game, Creature("Foe", cost: "{5}"), P1);
        Cast(game, "Death Mutation");
        Assert.Equal((5, 0), (Tokens(game).Count, On(game, "Foe", P1)));
    }

    [Fact]
    public void Defossilize_explores_twice()
    {
        var game = Start();
        var it = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        Top(game, "Lightning Bolt"); Top(game, "Forest");
        Cast(game, "Defossilize");
        Assert.Equal((Zone.Battlefield, 1, 1), (In(game, it), Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Darigaaz_counts_the_color()
    {
        var game = Start(new Do(says: "Red"));
        var it = Put(game, "Darigaaz, the Igniter");
        Put(game, "Lightning Bolt", P1, Zone.Hand); Put(game, "Lightning Bolt", P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand);
        Mana(game);
        Hit(game, it, P1, 6);
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Reincarnation_uses_the_creatures_owner()
    {
        var game = Start(new Do("Best|Foe"));
        var foe = Put(game, Creature("Foe"), P1); var best = Put(game, Creature("Best"), P1, Zone.Graveyard); var mine = Put(game, Creature("Best"), P0, Zone.Graveyard);
        Cast(game, "Reincarnation");
        Dies(game, foe);
        Assert.Equal(("Graveyard,Battlefield,Graveyard", P1), (Zones(game, foe, best, mine), game.State.Object(best).Controller));
    }

    [Fact]
    public void The_Sibsig_Ceremony_wants_a_creature_cast()
    {
        var game = Start();
        Put(game, "The Sibsig Ceremony");
        var put = Put(game, Creature("Put"), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, put), Tokens(game).Count));
        var cast = Cast(game, Creature("Cast"));
        Assert.Equal((Zone.Graveyard, 1), (In(game, cast), Tokens(game).Count));
    }

    [Fact]
    public void Practiced_Scrollsmith_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Enter(game, "Practiced Scrollsmith");
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, bolt));
        Next(game, P1);
        Assert.False(CanCast(game, bolt));
    }

    [Fact]
    public void Hellhole_Rats_deals_the_cards_mana_value()
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("Four", cost: "{4}"), P1, Zone.Hand);
        Enter(game, "Hellhole Rats");
        Assert.Equal((16, 0), (Life(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Mordant_Dragon_deals_that_much()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Mordant Dragon"); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Hit(game, it, P1, 5);
        Assert.Equal(5, game.State.Object(foe).Damage);
    }

    [Fact]
    public void The_Frightful_Four_punishes_the_first()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "The Frightful Four");
        Next(game, P1);
        Cast(game, Creature("Beast", cost: "{5}"), P1);
        Cast(game, Thing("Four", "{4}", "Sorcery"), P1);
        Assert.Equal(16, Life(game, P1));
        Cast(game, Thing("Four", "{4}", "Sorcery"), P1);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Frightful_Delusion_discards_either_way(bool pays)
    {
        var game = Start(second: new Do("P0", yes: pays));
        Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Frightful Delusion");
        Assert.Equal((pays ? 17 : 20, 1), (Life(game), Hand(game, P1)));
    }

    [Fact]
    public void Quicksilver_Fountain_floods_the_players_land()
    {
        var game = Start(new Do("Forest|Plains"), new Do("Plains|Forest"));
        var it = Put(game, "Quicksilver Fountain"); var mine = Put(game, "Forest"); var theirs = Put(game, "Plains", P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal((0, 1, true, false), (Counters(game, mine, "flood"), Counters(game, theirs, "flood"), Now(game, theirs).Subtypes.Contains("Island"), Now(game, theirs).Subtypes.Contains("Plains")));
        Count(game, theirs, "flood", -1);
        Assert.Contains("Plains", Now(game, theirs).Subtypes);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Suspended_Sentence_suspends_itself()
    {
        var game = Start();
        Put(game, Creature("Foe"), P1);
        var it = Cast(game, "Suspended Sentence");
        Assert.Equal((17, Zone.Exile, 3), (Life(game, P1), In(game, it), Counters(game, it, "time")));
    }

    [Fact]
    public void Ovinomancer_pays_the_destroyed_creatures_controller()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Ovinomancer"); var foe = Put(game, Creature("Foe"), P1);
        Use(game, it);
        Assert.Equal(("Hand,Graveyard", 1, 0), (Zones(game, it, foe), Tokens(game, P1).Count, Tokens(game).Count));
    }

    [Fact]
    public void Virulent_Wound_poisons_the_controller()
    {
        var game = Start();
        Put(game, Creature("Foe", 1, 1), P1);
        Cast(game, "Virulent Wound");
        Assert.Equal((1, 0), (game.P1().Poison, game.P0().Poison));
    }

    [Fact]
    public void Xyris_draws_for_both()
    {
        var game = Start();
        Hit(game, Put(game, "Xyris, the Writhing Storm"), P1, 3);
        Assert.Equal((3, 3), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Absorb_Identity_copies_the_creature_gone()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 7, 7), P1); var shape = Put(game, Creature("Shape", 1, 1, "Shapeshifter"), P0); var bear = Put(game, Bear, P0);
        Cast(game, "Absorb Identity");
        Assert.Equal((Zone.Hand, "7/7", "2/2"), (In(game, foe), PT(game, shape), PT(game, bear)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, shape));
    }

    [Fact]
    public void Memory_Jar_gives_the_cards_back()
    {
        var game = Start();
        var it = Put(game, "Memory Jar"); var mine = Put(game, Bear, P0, Zone.Hand); var theirs = Put(game, Bear, P1, Zone.Hand);
        Use(game, it);
        Assert.Equal((7, 7, "Exile,Exile"), (Hand(game), Hand(game, P1), Zones(game, mine, theirs)));
        Begin(game, Step.End);
        Assert.Equal((1, 1, "Hand,Hand"), (Hand(game), Hand(game, P1), Zones(game, mine, theirs)));
    }

    [Fact]
    public void Talaras_Bane_gains_the_toughness()
    {
        var game = Start();
        var card = Put(game, Creature("Foe", 2, 6, cost: "{G}"), P1, Zone.Hand); Put(game, Creature("Red", 2, 9, cost: "{R}"), P1, Zone.Hand);
        Cast(game, "Talara's Bane");
        Assert.Equal((26, Zone.Graveyard, 1), (Life(game), In(game, card), Hand(game, P1)));
    }

    [Fact]
    public void Jhoira_takes_a_historic_permanent()
    {
        var game = Start();
        var it = Top(game, Thing("Rock", "{4}", "Artifact"), P1); Top(game, Bear, P1);
        Enter(game, "Jhoira, Weatherlight Corsair");
        Assert.Equal((Zone.Battlefield, P0, 16, 41), (In(game, it), game.State.Object(it).Controller, Life(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("Test Bear", 0, 0)]
    [InlineData("Other", 1, 1)]
    public void Brain_Pry_draws_when_they_cant(string named, int theirs, int mine)
    {
        var game = Start(new Do("P1", says: named));
        Put(game, Bear, P1, Zone.Hand); Put(game, Creature("Other"), P0);
        Put(game, Bear, P0);
        Cast(game, "Brain Pry");
        Assert.Equal((theirs, mine), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clash_of_Elements_hurts_who_put_it_on_top(bool top)
    {
        var game = Start(second: new Do(yes: top));
        var it = Put(game, Creature("Foe"), P1);
        Cast(game, "Clash of Elements");
        Assert.Equal((Zone.Library, top, top ? 18 : 20), (In(game, it), game.P1().Library[0] == it, Life(game, P1)));
        if (!top) Assert.Equal(it, game.P1().Library.Last());
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Nightsnare_offers_a_choice(bool yes, int unused)
    {
        var game = Start(new Do(yes: yes));
        foreach (var i in new int[3]) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Nightsnare");
        Assert.Equal((yes ? 2 : 1, unused), (Hand(game, P1), yes ? 1 : 0));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Gravestorm_draws_when_they_dont(bool theyDo, int drawn)
    {
        var game = Start(second: new Do(yes: theyDo));
        Put(game, "Gravestorm"); Put(game, Bear, P1, Zone.Graveyard);
        Begin(game, Step.Upkeep);
        Assert.Equal((drawn, drawn), (Hand(game), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cerebral_Eruption_comes_back_for_a_land(bool land)
    {
        var game = Start();
        if (!land) Top(game, Creature("Three", cost: "{3}"), P1);
        var foe = Put(game, Creature("Foe", 2, 9), P1); var mine = Put(game, Creature("Mine", 2, 9), P0);
        var it = Cast(game, "Cerebral Eruption");
        Assert.Equal((land ? 20 : 17, land ? 0 : 3, 0, land ? Zone.Hand : Zone.Graveyard), (Life(game, P1), game.State.Object(foe).Damage, game.State.Object(mine).Damage, In(game, it)));
    }

    [Fact]
    public void Mirko_Vosk_mills_to_the_fourth_land()
    {
        var game = Start();
        var it = Put(game, "Mirko Vosk, Mind Drinker"); Top(game, Bear, P1); Top(game, Bear, P1);
        Hit(game, it, P1, 2);
        Assert.Equal((6, 36), (game.P1().Graveyard.Count, Library(game, P1)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Consult_the_Star_Charts_kicked(bool kicked, int hand)
    {
        var game = Start(new Do(yes: kicked));
        foreach (var i in new int[4]) Put(game, "Forest");
        Cast(game, "Consult the Star Charts");
        Assert.Equal((hand, 40 - hand), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(false, "3/3", false)]
    [InlineData(true, "4/4", true)]
    public void Bold_Defense_kicked(bool kicked, string pt, bool strike)
    {
        var game = Start(new Do(yes: kicked));
        var it = Put(game, Bear, P0);
        Cast(game, "Bold Defense");
        Assert.Equal((pt, strike), (PT(game, it), Now(game, it).Keywords.Any(x => x.Contains("strike", StringComparison.OrdinalIgnoreCase))));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 15)]
    public void Sadistic_Sacrament_kicked(bool kicked, int taken)
    {
        var game = Start(new Do("P1", yes: kicked));
        Cast(game, "Sadistic Sacrament");
        Assert.Equal((40 - taken, taken), (Library(game, P1), game.State.InZone(Zone.Exile).Count(x => x.Owner == P1)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Search_for_Survivors_keeps_a_creature(bool creature, bool stays)
    {
        var game = Start();
        var it = Put(game, creature ? Bear : Named("Lightning Bolt"), P0, Zone.Graveyard);
        Cast(game, "Search for Survivors");
        Assert.Equal(stays ? Zone.Battlefield : Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brilliance_Unleashed_animates_a_rock(bool creature)
    {
        var game = Start(new Do("Card", says: "choose target artifact card"));
        var it = Put(game, creature ? Thing("Card", "{1}", "Artifact", "Creature") : Thing("Card", "{1}", "Artifact"), P0, Zone.Graveyard);
        Cast(game, "Brilliance Unleashed");
        Assert.Equal((Zone.Battlefield, creature ? "2/2" : "3/3", !creature, true), (In(game, it), PT(game, it), Has(game, it, "Flying"), Now(game, it).Types.Contains("Creature")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unyielding_Gatekeeper_asks_whose_it_was(bool mine)
    {
        var game = Start(new Do("It"));
        var gate = Put(game, "Unyielding Gatekeeper"); var it = Put(game, Creature("It"), mine ? P0 : P1);
        game.Emit(new TurnedFace(gate, false)); Settle(game);
        Assert.Equal((mine ? Zone.Battlefield : Zone.Exile, 0, mine ? 0 : 1), (In(game, it), Tokens(game).Count, Tokens(game, P1).Count));
        if (mine) Assert.True(game.State.Object(it).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sin_Prodder_lets_the_opponent_take_the_damage(bool yes)
    {
        var game = Start(second: new Do(yes: yes));
        Put(game, "Sin Prodder"); var it = Top(game, Creature("Four", cost: "{4}"));
        Begin(game, Step.Upkeep);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Hand, yes ? 16 : 20), (In(game, it), Life(game, P1)));
    }

    [Fact]
    public void Hunters_Bow_has_the_wearer_deal_damage()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Put(game, Creature("Mine", 3, 3), P0); var foe = Put(game, Creature("Foe", 2, 9), P1);
        var it = Enter(game, "Hunter's Bow");
        Assert.Equal(((ObjectId?)mine, 3), (game.State.Object(it).AttachedTo, game.State.Object(foe).Damage));
    }

    [Fact]
    public void Cemetery_Puca_becomes_the_dead()
    {
        var game = Start();
        var it = Put(game, "Cemetery Puca"); Mana(game);
        Dies(game, Put(game, Creature("Big", 7, 7), P1));
        Assert.Equal("7/7", PT(game, it));
        Dies(game, Put(game, Creature("Bigger", 8, 8), P1));
        Assert.Equal("8/8", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mind_Raker_needs_a_card_in_exile(bool there)
    {
        var game = Start();
        var it = there ? Put(game, Bear, P1, Zone.Exile) : default; Put(game, Bear, P1, Zone.Hand);
        Enter(game, "Mind Raker");
        Assert.Equal((there ? 0 : 1, there ? 2 : 0), (Hand(game, P1), game.P1().Graveyard.Count));
        if (there) Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Wilhelts_Zombies_are_made_for_those_without_decayed()
    {
        var game = Start();
        Put(game, "Wilhelt, the Rotcleaver");
        Dies(game, Put(game, Creature("Zed", type: "Zombie"), P0));
        Assert.Single(Tokens(game));
        Dies(game, Tokens(game)[0].Id);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void God_Eternal_Bontu_draws_that_many()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, "Forest");
        Enter(game, "God-Eternal Bontu");
        Assert.Equal((3, 1), (Hand(game), game.BattlefieldOf(0).Count()));
    }

    [Theory]
    [InlineData("Test Bear", 1)]
    [InlineData("God-Eternal Bontu", 0)]
    public void Sauron_and_the_exiled_card(string dead, int unused)
    {
        var game = Start(new Do(dead));
        var it = Put(game, "Sauron, the Necromancer"); var card = Put(game, dead == "Test Bear" ? Bear : Named(dead), P0, Zone.Graveyard);
        Attack(game, it);
        var token = Tokens(game).Single(x => x.Card.Name == dead);
        Assert.Equal((Zone.Exile, "3/3", true, true, unused), (In(game, card), PT(game, token.Id), Has(game, token.Id, "Menace"), token.Tapped, unused));
        Begin(game, Step.End);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token.Id);
    }

    [Fact]
    public void Plated_Pegasus_shields_from_spells_only()
    {
        var game = Start(new Do("P1"));
        Put(game, "Plated Pegasus");
        Cast(game, "Lightning Bolt");
        Assert.Equal(18, Life(game, P1));
        Hit(game, Put(game, Bear, P0), P1, 2);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Flame_of_Anor_chooses_two_with_a_Wizard()
    {
        foreach (var wizard in new[] { false, true })
        {
            var game = Start(new Do("P0"));
            if (wizard) Put(game, Creature("Wiz", type: "Wizard"), P0);
            Put(game, Thing("Rock", "{1}", "Artifact"), P1);
            Cast(game, "Flame of Anor");
            Assert.Equal((2, wizard ? 0 : 1), (Hand(game), On(game, "Rock", P1)));
        }
    }

    [Fact]
    public void Slaughter_the_Strong_keeps_a_total_of_four()
    {
        var game = Start();
        foreach (var i in new int[3]) { Put(game, Bear, P0); Put(game, Bear, P1); }
        Cast(game, "Slaughter the Strong");
        Assert.Equal((2, 2), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
    }

    [Theory]
    [InlineData("Seasons Past", 2)]
    [InlineData("Threats Undetected", 0)]
    [InlineData("Saheeli Rai", 2)]
    public void Different_from_each_other(string name, int gets)
    {
        var game = Start(new Do("Twin|Other"));
        if (name == "Seasons Past")
        {
            foreach (var n in new[] { "Twin", "Its Twin", "Other" }) Put(game, Creature(n, cost: n == "Other" ? "{3}" : "{2}"), P0, Zone.Graveyard);
            Cast(game, name);
            Assert.Equal(gets, Hand(game));
        }
        else if (name == "Saheeli Rai")
        {
            foreach (var n in new[] { "Twin", "Twin", "Other" }) Top(game, Thing(n, "{1}", "Artifact"));
            var it = Enter(game, name); Count(game, it, "loyalty", 9);
            Use(game, it, "search your library");
            Assert.Equal(gets, On(game, "Twin") + On(game, "Other"));
        }
        else
        {
            // Two different powers at most: the opponent shuffles both back.
            foreach (var n in new[] { "Twin", "Twin", "Other" }) Top(game, Creature(n, n == "Twin" ? 1 : 3));
            Cast(game, name);
            Assert.Equal(gets, Hand(game));
        }
    }

    [Fact]
    public void Evolution_Vat_gives_the_doubling()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); Count(game, mine, "+1/+1", 2);
        Use(game, Put(game, "Evolution Vat"));
        Assert.Equal((3, true), (Counters(game, mine), game.State.Object(mine).Tapped));
        Use(game, mine);
        Assert.Equal(6, Counters(game, mine));
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.Empty(Abilities(game, mine));
    }

    [Fact]
    public void Wing_Storm_and_Price_of_Progress_count_each_players_own()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, "Hikari, Twilight Guardian", i == 0 ? P1 : P0);
        Put(game, Thing("Waste", "", "Land"), P0);
        Cast(game, "Price of Progress");
        Assert.Equal((18, 20), (Life(game), Life(game, P1)));
        game = Start();
        Put(game, "Hikari, Twilight Guardian", P1); Put(game, "Gravebane Zombie"); Put(game, "Shimian Specter", P1);
        Cast(game, "Wing Storm");
        Assert.Equal((20, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 4)]
    public void Neriv_doubles_for_those_that_entered_this_turn(bool now, int damage)
    {
        var game = Start();
        Put(game, "Neriv, Heart of the Storm"); var it = Put(game, Creature("Mine", 4, 4), P0);
        if (!now) Next(game, P0);
        Hit(game, it, P1, 4);
        Assert.Equal(20 - damage, Life(game, P1));
    }

    [Fact]
    public void Level_Up_doubles_then_draws_at_ten()
    {
        var game = Start();
        var it = Put(game, Bear, P0); Count(game, it, "+1/+1", 2);
        game.Emit(new Attached(Put(game, "Level Up"), it)); Settle(game);
        Attack(game, it);
        Assert.Equal((6, 8, 0), (Counters(game, it), Now(game, it).Power, Hand(game)));
        Attack(game, it);
        Assert.Equal((12, 1), (Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Angel_of_Suffering_mills_twice()
    {
        var game = Start();
        Put(game, "Angel of Suffering");
        Hit(game, Put(game, Creature("Foe"), P1), P0, 3);
        Assert.Equal((20, 34), (Life(game), Library(game)));
    }

    [Fact]
    public void Sigardas_Vanguard_different_powers()
    {
        var game = Start();
        var a = Put(game, Creature("A", 1, 1), P0); var b = Put(game, Creature("B", 1, 1), P0); var c = Put(game, Creature("C", 5, 1), P0);
        Enter(game, "Sigarda's Vanguard");
        Assert.Equal(1, new[] { a, b }.Count(x => Now(game, x).Keywords.Any(k => k.StartsWith("Double", StringComparison.OrdinalIgnoreCase))));
        Assert.Contains(Now(game, c).Keywords, k => k.StartsWith("Double", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Lightning_staggers_the_player_until_your_next_turn()
    {
        var game = Start();
        var it = Put(game, "Lightning, Army of One"); var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Hit(game, it, P1, 3);
        Assert.Equal(17, Life(game, P1));
        Hit(game, bear, P1, 2); Hit(game, bear, foe, 2); Hit(game, bear, P0, 1);
        Assert.Equal((13, 4, 22), (Life(game, P1), game.State.Object(foe).Damage, Life(game)));
        Next(game, P1);
        Hit(game, bear, P1, 1);
        Assert.Equal(11, Life(game, P1));
        Next(game, P0);
        Hit(game, bear, P1, 1);
        Assert.Equal(10, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(6, 12)]
    public void Shatterskull_Smashing_doubles_from_six(int x, int damage)
    {
        var game = Start(new Do("Foe", number: x));
        var foe = Put(game, Creature("Foe", 2, 30), P1);
        Cast(game, "Shatterskull Smashing // Shatterskull, the Hammer Pass");
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData("Wooden Stake")]
    [InlineData("Phyrexian Reaper")]
    [InlineData("Grasping Giant")]
    [InlineData("Quagmire Lamprey")]
    [InlineData("Gloom Sower")]
    [InlineData("Talruum Champion")]
    [InlineData("Venom")]
    [InlineData("Corrosive Ooze")]
    public void What_blocks_is_that_creature(string name)
    {
        var game = Start(new Do("Mine"));
        var worn = name is "Wooden Stake" or "Venom";
        var it = Put(game, name); var mine = worn ? Put(game, Creature("Mine", 1, 9), P0) : it;
        if (worn) { game.Emit(new Attached(it, mine)); Settle(game); }
        var foe = Put(game, Creature("Foe", 1, 9, "Vampire"), P1); var idle = Put(game, Creature("Idle", 1, 9, "Vampire"), P1);
        var gear = Put(game, "Hedron Matrix", P1); game.Emit(new Attached(gear, foe));
        Attack(game, mine);
        Block(game, (foe, mine));
        if (name is "Venom" or "Corrosive Ooze") { Assert.Equal("Battlefield,Battlefield", Zones(game, foe, gear)); Begin(game, Step.EndCombat); }
        Assert.Equal((name switch { "Wooden Stake" or "Phyrexian Reaper" or "Venom" => Zone.Graveyard, "Grasping Giant" => Zone.Exile, _ => Zone.Battlefield }, Zone.Battlefield), (In(game, foe), In(game, idle)));
        if (name[0] == 'Q') Assert.Equal((1, 0), (Counters(game, foe, "-1/-1"), Counters(game, mine, "-1/-1")));
        if (name == "Gloom Sower") Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        if (name[0] == 'C') Assert.Equal(Zone.Graveyard, In(game, gear));
        if (name == "Grasping Giant") { Dies(game, it); Assert.Equal(Zone.Battlefield, In(game, foe)); }
    }

    [Fact]
    public void Attacks_alone()
    {
        foreach (var alone in new[] { true, false })
        {
            var game = Start();
            Put(game, "Spider-Man Noir"); Put(game, "Tempered in Solitude");
            var a = Put(game, Bear, P0); var b = Put(game, Bear, P0);
            if (alone) Attack(game, a); else Attack(game, a, b);
            Assert.Equal((alone ? 1 : 0, alone ? 1 : 0), (Counters(game, a), game.P0().Exile.Count));
        }
    }

    [Fact]
    public void Goblin_Vandal_and_Keeper_of_Tresserhorn_unblocked()
    {
        var game = Start();
        var it = Put(game, "Goblin Vandal"); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1); Mana(game);
        Attack(game, it); Block(game); Clash(game);
        Assert.Equal((Zone.Graveyard, 20), (In(game, rock), Life(game, P1)));
        game = Start();
        it = Put(game, "Keeper of Tresserhorn");
        Attack(game, it); Block(game); Clash(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Goblin_Swine_Rider_hits_those_in_the_combat()
    {
        var game = Start();
        var it = Put(game, "Goblin Swine-Rider"); var a = Put(game, Creature("A", 1, 9), P0); var b = Put(game, Creature("B", 1, 9), P1); var c = Put(game, Creature("C", 1, 9), P1);
        Attack(game, it, a); Block(game, (b, it));
        Assert.Equal((2, 2, 0), (game.State.Object(a).Damage, game.State.Object(b).Damage, game.State.Object(c).Damage));
    }

    [Fact]
    public void Gustcloak_Harrier_leaves_combat()
    {
        var game = Start();
        var it = Put(game, "Gustcloak Harrier"); var b = Put(game, Creature("B", 3, 1), P1);
        Attack(game, it); Block(game, (b, it)); Clash(game);
        Assert.Equal((false, 0, 0), (game.State.Object(it).Tapped, game.State.Object(b).Damage, game.State.Object(it).Damage));
    }

    [Theory]
    [InlineData("Nezahal, Primal Tide", 3)]
    [InlineData("Anurid Brushhopper", 2)]
    public void Discard_to_step_away(string name, int cards)
    {
        var game = Start();
        var it = Put(game, name);
        for (var i = 0; i < cards; i++) Put(game, Bear, P0, Zone.Hand);
        Use(game, it, "discard");
        Assert.Equal((Zone.Exile, 0), (In(game, it), Hand(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, name[0] == 'N'), (In(game, it), game.State.Object(it).Tapped));
    }

    [Fact]
    public void Vassals_Duty_takes_the_damage()
    {
        var game = Start();
        var it = Put(game, "Vassal's Duty"); var hero = Put(game, Creature("Hero", 2, 9) with { Supertypes = ["Legendary"] }, P0); var foe = Put(game, Creature("Foe"), P1);
        Use(game, it);
        Hit(game, foe, hero, 3);
        Assert.Equal((2, 19), (game.State.Object(hero).Damage, Life(game)));
    }

    [Fact]
    public void Flamehold_Grappler_copies_the_next_spell()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Flamehold Grappler");
        Cast(game, "Lightning Bolt"); Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Eerie_Interlude_brings_all_back()
    {
        var game = Start();
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Cast(game, "Eerie Interlude");
        Assert.Equal("Exile,Exile", Zones(game, a, b));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
    }

    [Fact]
    public void Valduk_exiles_only_his_tokens()
    {
        var game = Start();
        var it = Put(game, "Valduk, Keeper of the Flame");
        foreach (var n in new[] { "Hedron Matrix", "Holy Strength" }) game.Emit(new Attached(Put(game, n), it));
        Cast(game, "Raise the Alarm");
        Begin(game, Step.BeginCombat);
        Assert.Equal(4, Tokens(game).Count);
        Begin(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Impromptu_Raid_and_the_top_card(bool creature)
    {
        var game = Start();
        var top = creature ? Top(game, Bear) : Top(game, "Lightning Bolt");
        Use(game, Put(game, "Impromptu Raid"));
        Assert.Equal(creature ? Zone.Battlefield : Zone.Graveyard, In(game, top));
        if (!creature) return;
        Assert.True(Has(game, top, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, top));
    }

    [Fact]
    public void Soltari_Guerrillas_hits_a_creature_instead()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Soltari Guerrillas"); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Use(game, it);
        Hit(game, it, P1, 3);
        Assert.Equal((20, 3), (Life(game, P1), game.State.Object(foe).Damage));
        Hit(game, it, P1, 3);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Salt_Road_Skirmish_and_Swift_Warkite_are_for_the_turn()
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Salt Road Skirmish");
        Assert.Equal((Zone.Graveyard, 2), (In(game, foe), Tokens(game).Count));
        var mine = Put(game, Creature("Mine", cost: "{3}"), P0, Zone.Graveyard);
        Enter(game, "Swift Warkite");
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Has(game, mine, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Hand), (Tokens(game).Count, In(game, mine)));
    }

    [Fact]
    public void Mogg_Cannon_destroys_its_shot()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Mogg Cannon"); var mine = Put(game, Creature("Mine"), P0);
        Use(game, it);
        Assert.Equal(("3/2", true), (PT(game, mine), Has(game, mine, "Flying")));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, mine));
    }

    [Fact]
    public void Harms_Way_turns_two_damage()
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Put(game, Creature("Foe", 5, 9), P1);
        Cast(game, "Harm's Way");
        Hit(game, foe, P0, 5);
        Assert.Equal(17, Life(game));
        Assert.Equal(2, 20 - Life(game, P1) + game.State.Object(foe).Damage);
    }

    [Fact]
    public void Cho_Arrim_Alchemist_gains_what_was_prevented()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Cho-Arrim Alchemist"); var foe = Put(game, Creature("Foe", 5, 9), P1); Put(game, Bear, P0, Zone.Hand);
        Use(game, it);
        Hit(game, foe, P0, 5);
        Assert.Equal(25, Life(game));
    }

    [Fact]
    public void Monkey_Cage_counts_the_entering_creature()
    {
        var game = Start();
        var it = Put(game, "Monkey Cage");
        Put(game, Creature("Four", cost: "{4}"), P1); Settle(game);
        Assert.Equal((Zone.Graveyard, 4), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Diminishing_Returns_exiles_ten_of_yours()
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P1, Zone.Graveyard);
        Cast(game, "Diminishing Returns");
        Assert.Equal((7, 7, 10, 41 - 17, 41 - 7), (Hand(game), Hand(game, P1), game.P0().Exile.Count, Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(6, false)]
    public void Scouring_Swarm_copies_itself_with_seven_lands_dead(int lands, bool copy)
    {
        var game = Start();
        Put(game, "Scouring Swarm"); Put(game, "Mountain");
        for (var i = 0; i < lands - 1; i++) Put(game, "Forest", P0, Zone.Graveyard);
        Cast(game, "Landslide");
        Assert.Equal(copy, Tokens(game).Single().Card.Name == "Scouring Swarm");
        Assert.True(Tokens(game)[0].Tapped);
    }

    [Fact]
    public void Phyrexian_Rebirth_and_Culling_Ritual_count_the_destroyed()
    {
        var game = Start();
        foreach (var i in new int[2]) { Put(game, Bear, P0); Put(game, Bear, P1); }
        Cast(game, "Phyrexian Rebirth");
        Assert.Equal("4/4", PT(game, Tokens(game).Single().Id));
        game = Start();
        foreach (var i in new int[2]) Put(game, Bear, P1); Put(game, Creature("Three", cost: "{3}"), P1);
        var card = Put(game, "Culling Ritual", P0, Zone.Hand);
        Mana(game, 1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((5 - 4 + 2, 1), (game.P0().Pool.Total, game.BattlefieldOf(1).Count()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Feast_of_Worms_takes_another_for_a_legend(bool legend)
    {
        var game = Start(new Do("It"));
        Put(game, Thing("It", "", "Land") with { Supertypes = legend ? ["Legendary"] : [] }, P1); Put(game, "Plains", P1);
        Cast(game, "Feast of Worms");
        Assert.Equal(legend ? 0 : 1, game.BattlefieldOf(1).Count());
    }

    [Fact]
    public void Lobelia_counts_the_exiled_cards_power()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 1), P1); Dies(game, foe);
        Enter(game, "Lobelia Sackville-Baggins");
        Assert.Equal((Zone.Exile, 3), (In(game, foe), Tokens(game).Count));
    }

    [Fact]
    public void Promise_of_Tomorrow_brings_them_back()
    {
        var game = Start();
        var it = Put(game, "Promise of Tomorrow"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Dies(game, a);
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Exile,Battlefield", Zones(game, it, a, b));
        Dies(game, b);
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, it, a, b));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Egon_needs_two_cards(int cards)
    {
        var game = Start();
        var it = Put(game, "Egon, God of Death // Throne of Death");
        for (var i = 0; i < cards; i++) Put(game, Bear, P0, Zone.Graveyard);
        Begin(game, Step.Upkeep);
        Assert.Equal((cards == 2 ? Zone.Battlefield : Zone.Graveyard, cards == 2 ? 0 : 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void The_Moment_uses_its_time_counters()
    {
        var game = Start();
        var it = Put(game, "The Moment"); var two = Put(game, Bear, P1); var three = Put(game, Creature("Three", cost: "{3}"), P1);
        Count(game, it, "time", 2 - Counters(game, it, "time"));
        Use(game, it);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, it, two, three));
    }

    [Fact]
    public void Officious_Interrogation_and_Blessing_of_Frost_count()
    {
        var game = Start(new Do("P0|P1"));
        Put(game, Bear, P0); Put(game, Bear, P1); Put(game, Bear, P1);
        Cast(game, "Officious Interrogation");
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Lightning Bolt", 0)]
    [InlineData("Forest", 1)]
    public void Track_Down_draws_for_a_land(string top, int drawn)
    {
        var game = Start(new Do(top));
        foreach (var i in new int[4]) Top(game, top);
        Cast(game, "Track Down");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Devouring_Hellion_enters_with_twice_as_many()
    {
        var game = Start();
        foreach (var i in new int[2]) Put(game, Bear, P0);
        var it = Cast(game, "Devouring Hellion");
        Assert.Equal((4, 0), (Counters(game, it), On(game, "Test Bear")));
    }

    [Theory]
    [InlineData("Cabal Shrine")]
    [InlineData("Nantuko Shrine")]
    public void The_same_name_in_all_graveyards(string name)
    {
        var game = Start(new Do("P1"));
        Put(game, name); Put(game, "Lightning Bolt", P0, Zone.Graveyard); Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Lightning Bolt");
        Assert.Equal(name[0] == 'C' ? (1, 0) : (3, 2), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Legions_End_reaches_hand_and_graveyard()
    {
        var game = Start();
        var all = new[] { Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1, Zone.Hand), Put(game, Bear, P1, Zone.Graveyard) }; var mine = Put(game, Bear, P0); var other = Put(game, Creature("Other"), P1, Zone.Hand);
        Cast(game, "Legion's End");
        Assert.Equal("Exile,Exile,Exile,Exile,Battlefield,Hand", Zones(game, [.. all, mine, other]));
    }

    [Fact]
    public void Deputy_of_Detention_holds_all_of_the_name()
    {
        var game = Start(new Do("Foe"));
        var a = Put(game, Creature("Foe"), P1); var b = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Foe"), P0);
        var it = Enter(game, "Deputy of Detention");
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, a, b, mine));
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
    }

    [Fact]
    public void Sudden_Insight_and_All_Fates_Scroll_count_differences()
    {
        var game = Start();
        foreach (var c in new[] { "{1}", "{1}", "{3}" }) Put(game, Creature("Card" + c, cost: c), P0, Zone.Graveyard);
        Put(game, "Forest", P0, Zone.Graveyard);
        Cast(game, "Sudden Insight");
        Assert.Equal(2, Hand(game));
        foreach (var n in new[] { "Forest", "Forest", "Island" }) Put(game, n);
        Use(game, Put(game, "All-Fates Scroll"), "draw");
        Assert.Equal(4, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Feast_on_the_Fallen_remembers_last_turn(bool lost)
    {
        var game = Start();
        Put(game, "Feast on the Fallen"); var bear = Put(game, Bear, P0);
        if (lost) Hit(game, bear, P1, 1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(lost ? 1 : 0, Counters(game, bear));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(lost ? 1 : 0, Counters(game, bear));
    }

    [Fact]
    public void Harsh_Judgment_sends_the_spells_damage_back()
    {
        var game = Start(new Do(says: "red"), new Do("P0"));
        Cast(game, "Harsh Judgment");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Psychic_Allergy_counts_that_players_permanents()
    {
        var game = Start(new Do(says: "green"));
        Put(game, Bear, P1); Put(game, Bear, P1); Put(game, Bear, P0);
        Cast(game, "Psychic Allergy");
        Next(game, P1, Step.Upkeep);
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Pol_Jamaar_and_Banner_of_Kinship_count_the_type()
    {
        var game = Start(new Do(says: "Bear"));
        foreach (var i in new int[2]) Put(game, Bear, P0); Put(game, Bear, P1); Put(game, Creature("Elf", type: "Elf"), P0);
        Cast(game, "Pol Jamaar, Illusionist");
        Assert.Equal(2, Hand(game));
        Assert.Equal(2, Counters(game, Cast(game, "Banner of Kinship"), "fellowship"));
    }

    [Fact]
    public void Zombie_Boa_destroys_a_blocker_of_the_color()
    {
        var game = Start(new Do(says: "green"));
        var it = Put(game, "Zombie Boa"); var foe = Put(game, Creature("Foe", 1, 9), P1); var red = Put(game, Creature("Red", 1, 9, cost: "{R}"), P1);
        Use(game, it);
        Attack(game, it); Block(game, (foe, it), (red, it));
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, red));
    }

    [Fact]
    public void Cleansing_Beam_radiates()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 9), P1); var mine = Put(game, Creature("Mine", 1, 9), P0); var red = Put(game, Creature("Red", 1, 9, cost: "{R}"), P1);
        Cast(game, "Cleansing Beam");
        Assert.Equal((2, 2, 0), (game.State.Object(foe).Damage, game.State.Object(mine).Damage, game.State.Object(red).Damage));
    }

    [Fact]
    public void Curse_of_Clinging_Webs_exiles_their_dead()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Curse of Clinging Webs");
        var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Bear, P0);
        Dies(game, foe); Dies(game, mine);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, foe, mine), Tokens(game).Count));
    }

    [Fact]
    public void Diaochan_has_the_opponent_choose_too()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var it = Put(game, "Diaochan, Artful Beauty"); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine"), P0); var two = Put(game, Creature("Two"), P1);
        Use(game, it);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, foe, mine, two, it));
    }

    [Fact]
    public void Sarkhan_gives_the_controller_a_Dragon()
    {
        var game = Start(new Do("Foe"));
        var it = Enter(game, "Sarkhan the Mad"); var foe = Put(game, Creature("Foe"), P1);
        Use(game, it, "sacrifices it");
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, foe), Tokens(game, P1).Count, Tokens(game).Count));
    }

    /// <summary>"You can't become the monarch this turn" (Jared Carthalion, True Heir): not by any means, this turn.</summary>
    [Fact]
    public void Jared_leaves_the_crown_with_the_opponent_this_turn()
    {
        var game = Start();
        Enter(game, "Jared Carthalion, True Heir");
        Assert.Equal(P1, game.State.Monarch);
        Enter(game, "Palace Sentinels");
        Assert.Equal(P1, game.State.Monarch);
        game.Emit(new TemporaryEffectsExpired(1)); game.Emit(new TurnBegan(2, P1));
        Enter(game, "Palace Sentinels");
        Assert.Equal(P0, game.State.Monarch);
    }

    /// <summary>The counter goes on the creature tapped to pay, though another of yours is tapped too.</summary>
    [Fact]
    public void Swallow_Whole_feeds_the_creature_that_paid()
    {
        var game = Start(new Do("Prey"));
        var idle = Put(game, Creature("Idle"), P0); game.Emit(new Tapped(idle));
        var eater = Put(game, Creature("Eater"), P0);
        var prey = Put(game, Creature("Prey"), P1); game.Emit(new Tapped(prey));
        Cast(game, "Swallow Whole");
        Assert.Equal((Zone.Exile, 1, 0), (game.State.Object(prey).Zone, Counters(game, eater), Counters(game, idle)));
    }

    /// <summary>"You neither own nor control": not your own card in the opponent's hands.</summary>
    [Fact]
    public void Conjured_Currency_wants_what_is_not_yours_at_all()
    {
        var game = Start(new Do("Mine Lent|Theirs"));
        var it = Put(game, "Conjured Currency");
        var lent = Put(game, Creature("Mine Lent"), P0); game.Emit(new ControlChanged(lent, P1));
        var theirs = Put(game, Creature("Theirs"), P1);
        game.Emit(new StepBegan(Step.Upkeep, P0)); Settle(game);
        Assert.Equal((P1, P1, P0), (game.State.Object(it).Controller, game.State.Object(lent).Controller, game.State.Object(theirs).Controller));
    }

    /// <summary>"…, where X is …" at the end speaks for every X of the sentence.</summary>
    [Fact]
    public void Together_as_One_draws_and_burns_for_each_color_too()
    {
        var game = Start(new Do("P1"));
        var life = (game.State.Player(P0).Life, game.State.Player(P1).Life);
        Cast(game, "Together as One");
        var drawn = Hand(game) + game.State.Player(P1).Hand.Count;
        var gained = game.State.Player(P0).Life - life.Item1;
        Assert.True(gained > 0);
        Assert.Equal((gained, gained), (drawn, life.Item2 - game.State.Player(P1).Life));
    }

    [Fact]
    public void Altar_of_the_Wretched_draws_and_mills_the_power()
    {
        var game = Start(new Do("Big"));
        Put(game, Creature("Big", 3, 3), P0);
        var before = (Hand(game), game.State.Player(P0).Graveyard.Count);
        Enter(game, "Altar of the Wretched // Wretched Bonemass");
        Assert.Equal((before.Item1 + 3, before.Item2 + 4), (Hand(game), game.State.Player(P0).Graveyard.Count));
    }

    /// <summary>"If it has madness" asks what the card has.</summary>
    [Theory]
    [InlineData("Fiery Temper", false)]
    [InlineData("Lightning Bolt", true)]
    public void Anje_Falkenrath_untaps_for_madness(string discarded, bool tapped)
    {
        var game = Start(new Do(discarded, yes: false));
        var anje = Put(game, "Anje Falkenrath");
        foreach (var held in game.State.Player(P0).Hand) game.MoveToZone(held, Zone.Library, P0);
        Put(game, discarded, P0, Zone.Hand);
        Use(game, anje);
        Assert.Equal(tapped, game.State.Object(anje).Tapped);
    }

    [Fact]
    public void Jaya_makes_one_emblem_that_copies_twice()
    {
        var game = Start(new Do("P1"));
        var jaya = Put(game, "Jaya, Fiery Negotiator");
        game.Emit(new CountersChanged(jaya, "loyalty", 8));
        Use(game, jaya, "emblem");
        Assert.Single(game.State.Emblems);
        var life = game.State.Player(P1).Life;
        Cast(game, "Lightning Bolt");
        Assert.Equal(life - 9, game.State.Player(P1).Life);
    }

    /// <summary>"You may search …, put it …, then shuffle": who doesn't search doesn't shuffle.</summary>
    [Fact]
    public void Silver_Deputy_leaves_the_library_be_when_it_does_not_search()
    {
        var game = Start(new Do(yes: false));
        var before = game.State.Player(P0).Library;
        Enter(game, "Silver Deputy");
        Assert.Equal(before, game.State.Player(P0).Library);
    }

    /// <summary>"Whenever one or more creatures attack": the opponent's too, and those that attack you get nothing.</summary>
    [Fact]
    public void Roar_of_Resistance_spares_your_own_defence()
    {
        var game = Start();
        Put(game, "Roar of Resistance");
        var mine = Put(game, Creature("Mine"), P0);
        Mana(game);
        Attack(game, mine);
        Assert.Equal("4/2", PT(game, mine));
        var theirs = Put(game, Creature("Theirs"), P1);
        Attack(game, theirs);
        Assert.Equal("2/2", PT(game, theirs));
    }

    /// <summary>"Spend only mana produced by Treasures to cast it this way": two lands won't do for {R}{G}, two Treasures will.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Security_Rhox_takes_only_Treasure_mana_for_its_lower_cost(bool treasures, int ways)
    {
        var game = Start();
        if (treasures)
        { Put(game, Bear, P0, Zone.Hand); Cast(game, "Unexpected Windfall"); }
        else { Put(game, "Mountain"); Put(game, "Forest"); }
        Assert.Equal(treasures ? 2 : 0, Tokens(game).Count);
        game.Emit(new PoolEmptied(P0));
        var rhox = Put(game, "Security Rhox", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(ways, game.LegalActions(P0).OfType<CastSpell>().Count(x => x.Card == rhox));
    }

    /// <summary>"Discarded a card this turn", asked of you and of an opponent.</summary>
    [Theory]
    [InlineData(false, false, 0, 0)]
    [InlineData(true, false, 1, 0)]
    [InlineData(false, true, 0, 1)]
    public void A_card_discarded_this_turn(bool mine, bool theirs, int drawnForMine, int drawnForTheirs)
    {
        var game = Start();
        foreach (var (did, who) in new[] { (mine, P0), (theirs, P1) })
            if (did) game.Discard(who, Put(game, Bear, who, Zone.Hand));
        Put(game, Bear, P1);
        Cast(game, "Recalibrate");
        Assert.Equal(drawnForMine, Hand(game));
        Put(game, "Tinybones, Trinket Thief"); Put(game, "The Raven Man");
        Begin(game, Step.End);
        Assert.Equal((drawnForMine + drawnForTheirs, 20 - drawnForTheirs, mine || theirs ? 1 : 0), (Hand(game), Life(game), Tokens(game).Count));
    }

    /// <summary>"The first spell you cast from exile each turn has cascade": the second from there has none.</summary>
    [Fact]
    public void Wild_Magic_Sorcerer_gives_cascade_to_the_first_from_exile()
    {
        var game = Start();
        Put(game, "Wild-Magic Sorcerer");
        Cast(game, Bear);
        Top(game, Creature("Cheap", cost: "{G}")); Top(game, Creature("Cheap", cost: "{G}"));
        for (var i = 0; i < 2; i++)
        {
            var card = Put(game, Creature("Exiled", cost: "{2}{G}"), P0, Zone.Exile);
            game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, Free: true)));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            Assert.Equal((i + 1, 1), (On(game, "Exiled"), On(game, "Cheap")));
        }
    }

    /// <summary>"… at the beginning of their next draw step unless they pay {2} before that step", and a poison counter at their upkeep.</summary>
    [Theory]
    [InlineData(false, 16, 2)]
    [InlineData(true, 18, 1)]
    public void Glass_Asp_and_Sabertooth_Cobra_unless_they_pay(bool pays, int life, int poison)
    {
        var game = Start();
        Hit(game, Put(game, "Glass Asp"), P1, 1);
        Hit(game, Put(game, "Sabertooth Cobra"), P1, 1);
        for (var i = 0; i < 4; i++) Put(game, "Island", P1);
        game.Emit(new PriorityGiven(P1));
        if (pays) foreach (var offer in game.LegalActions(P1).OfType<PayBeforehand>().ToList()) game.Take(offer, P1);
        Next(game, P1, Step.Upkeep);
        Begin(game, Step.Draw, P1);
        Assert.Equal((life, poison), (Life(game, P1), game.P1().Poison));
    }

    [Fact]
    public void Test_of_Talents_has_them_draw_for_the_hands_cards_only()
    {
        var game = Start();
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        var rest = new[] { Put(game, "Lightning Bolt", P1, Zone.Hand), Put(game, "Lightning Bolt", P1, Zone.Graveyard), Top(game, "Lightning Bolt", P1) };
        Cast(game, "Test of Talents");
        Assert.Equal(("Exile,Exile,Exile,Exile", 1), (Zones(game, [bolt, .. rest]), Hand(game, P1)));
    }

    /// <summary>A type chosen by each player, where every player's choice counts for all.</summary>
    [Fact]
    public void Patriarchs_Bidding_returns_every_type_chosen()
    {
        var game = Start(new Do(says: "Elf"), new Do(says: "Bear"));
        foreach (var o in new[] { P0, P1 }) { Put(game, Creature("Elf", type: "Elf"), o, Zone.Graveyard); Put(game, Bear, o, Zone.Graveyard); Put(game, Creature("Ogre", type: "Ogre"), o, Zone.Graveyard); }
        Cast(game, "Patriarch's Bidding");
        Assert.Equal((1, 1, 1, 1, 0), (On(game, "Elf"), On(game, "Test Bear"), On(game, "Elf", P1), On(game, "Test Bear", P1), On(game, "Ogre") + On(game, "Ogre", P1)));
    }

    /// <summary>The counter is for a Dragon shown or controlled, and for nothing else.</summary>
    [Theory]
    [InlineData("none", 0)]
    [InlineData("hand", 1)]
    [InlineData("kept", 0)]
    [InlineData("play", 1)]
    public void Dragons_Disciple_wants_a_Dragon(string dragon, int counters)
    {
        var game = Start(new Do(yes: dragon != "kept"));
        if (dragon != "none")
            Put(game, Creature("Drake", type: "Dragon"), P0, dragon == "play" ? Zone.Battlefield : Zone.Hand);
        var id = Cast(game, "Dragon's Disciple");
        Assert.Equal(counters, Counters(game, id));
    }

    /// <summary>"When you discard a card this way, destroy target nonland permanent …" with that card's mana value or less.</summary>
    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Battlefield")]
    [InlineData(false, "Graveyard,Battlefield,Battlefield")]
    public void Argentum_Masticore_destroys_by_the_discarded_card(bool pays, string where)
    {
        var game = Start(new Do("Small|Large", yes: pays));
        var it = Put(game, "Argentum Masticore");
        var small = Put(game, Creature("Small", cost: "{2}"), P1); var large = Put(game, Creature("Large", cost: "{5}"), P1);
        Put(game, Creature("Fodder", cost: "{1}{G}"), P0, Zone.Hand);
        Begin(game, Step.Upkeep, P0); Settle(game);
        Assert.Equal(where, Zones(game, it, small, large));
    }

    /// <summary>Its own power and toughness, not those of what it copies: 7/7, and 3/3 as a prototype.</summary>
    [Fact]
    public void Hulking_Metamorph_keeps_its_own_size()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, Bear, P0);
        var id = Enter(game, "Hulking Metamorph");
        Assert.Equal(("Test Bear", "7/7"), (game.State.Object(id).Card.Name, PT(game, id)));
    }

    [Fact]
    public void Jaces_double_starts_with_one_loyalty()
    {
        var game = Start(new Do());
        var jace = Cast(game, "Jace, Mirror Mage");
        Assert.Equal((4, 1), (Counters(game, jace, "loyalty"), Counters(game, Assert.Single(Tokens(game)).Id, "loyalty")));
    }
}
