using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of lines read by the rules where a hand-written reading stood before, and no test had named the card. What must happen is taken from the card.</summary>
public sealed class ReadAsPrintedTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the option with <paramref name="says"/>; else takes the most, theirs first.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public List<string> Asked { get; } = [];

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision.Prompt);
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

    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [its, b, theirs, a]);
    }

    static void Wear(Game game, ObjectId equipment, ObjectId creature)
    {
        game.Emit(new Attached(equipment, creature));
        Settle(game);
    }

    /// <summary>Whether a card can be cast with just this mana.</summary>
    static bool CastableWith(Game game, ObjectId card, params (Color Color, int Amount)[] mana)
    {
        foreach (var (color, amount) in mana)
            game.Emit(new ManaAdded(P0, color, amount));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static void CastWith(Game game, ObjectId card, params (Color Color, int Amount)[] mana)
    {
        Assert.True(CastableWith(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
    }

    /// <summary>"Choose up to one target creature. That creature … has base power and toughness 1/1": the one chosen, not the one wearing it.</summary>
    [Fact]
    public void Atomic_Microsizer_shrinks_the_chosen_one()
    {
        var game = Start(new Do("Giant"));
        var (bearer, giant, guard) = (Put(game, Bear, P0), Put(game, Creature("Giant", 5, 5), P0), Put(game, Bear, P1));
        Wear(game, Put(game, "Atomic Microsizer"), bearer);
        Attack(game, bearer);
        Assert.Equal(("3/2", "1/1", true, false), (PT(game, bearer), PT(game, giant), CanBlock(game, bearer, guard), CanBlock(game, giant, guard)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, giant));
    }

    [Theory]
    [InlineData(1, 3, 16)]
    [InlineData(5, 1, 15)]
    public void Bark_of_Doran_fights_with_toughness_when_it_is_greater(int power, int toughness, int life)
    {
        var game = Start();
        var bearer = Put(game, Creature("Bearer", power, toughness), P0);
        Wear(game, Put(game, "Bark of Doran"), bearer);
        Attack(game, bearer);
        Clash(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Bride's Gown", "Groom's Finery", "FirstStrike")]
    [InlineData("Groom's Finery", "Bride's Gown", "Deathtouch")]
    public void The_wedding_clothes_go_together(string worn, string other, string keyword)
    {
        var game = Start();
        var (one, two, foe) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        Wear(game, Put(game, worn), one);
        var second = Put(game, other);
        Assert.Equal(("4/2", false), (PT(game, one), Has(game, one, keyword)));
        Wear(game, second, two);
        Assert.Equal(("4/4", true, "4/4", false), (PT(game, one), Has(game, one, keyword), PT(game, two), Has(game, two, keyword)));
        Wear(game, second, foe);
        Assert.Equal(("4/2", false), (PT(game, one), Has(game, one, keyword)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Cloudspire_Skycycle_gives_its_counters_to_others(int others)
    {
        var game = Start();
        var mine = Enumerable.Range(0, others).Select(_ => Put(game, Bear, P0)).ToList();
        var foe = Put(game, Bear, P1);
        var cycle = Enter(game, "Cloudspire Skycycle");
        Assert.Equal((2, 0, 0), (mine.Sum(x => Counters(game, x)), Counters(game, foe), Counters(game, cycle)));
        Assert.All(mine, x => Assert.True(Counters(game, x) > 0));
    }

    [Theory]
    [InlineData(false, "4/4")]
    [InlineData(true, "1/1")]
    public void Festering_Newt_is_worse_with_the_witch(bool witch, string left)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        if (witch) Put(game, Creature("Bogbrew Witch"), P0);
        Dies(game, Enter(game, "Festering Newt"));
        Assert.Equal(left, PT(game, foe));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Flay_takes_a_second_card_unless_paid(bool pays, int left)
    {
        var game = Start(new Do("P1"), new Do(yes: pays));
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        Mana(game, 1, P1);
        Cast(game, "Flay");
        Assert.Equal(left, Hand(game, P1));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Flummoxed_Cyclops_cant_block_two(int attackers, bool blocks)
    {
        var game = Start();
        var cyclops = Put(game, "Flummoxed Cyclops");
        Next(game, P1);
        var theirs = Enumerable.Range(0, attackers).Select(_ => Put(game, Bear, P1)).ToArray();
        Attack(game, theirs);
        Assert.Equal(blocks, CanBlock(game, theirs[0], cyclops));
    }

    [Theory]
    [InlineData(true, "{1}", "Battlefield,Battlefield,Battlefield")]
    [InlineData(false, "{3}", "Graveyard,Battlefield,Battlefield")]
    public void Argentum_Masticore_destroys_no_more_than_was_discarded(bool pays, string held, string zones)
    {
        var game = Start(new Do("Cheap", yes: pays));
        var masticore = Put(game, "Argentum Masticore");
        var (cheap, dear) = (Put(game, Thing("Cheap", "{2}", "Artifact"), P1), Put(game, Thing("Dear", "{5}", "Artifact"), P1));
        Put(game, Thing("Held", held, "Artifact"), P0, Zone.Hand);
        Begin(game, Step.Upkeep);
        Assert.Equal((zones, pays ? 0 : 1), (Zones(game, masticore, cheap, dear), Hand(game)));
    }

    [Fact]
    public void Champion_of_Dusan_renews()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var champion = Put(game, "Champion of Dusan", zone: Zone.Graveyard);
        Use(game, champion);
        Assert.Equal((1, 1, true, Zone.Exile), (Counters(game, bear), Counters(game, bear, "trample"), Has(game, bear, "Trample"), In(game, champion)));
        var other = Put(game, "Champion of Dusan");
        Assert.Empty(Abilities(game, other));
    }

    [Fact]
    public void Chandra_casts_the_red_spells_she_found()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var (dead, deep, blue) = (Put(game, "Lightning Bolt", zone: Zone.Graveyard), Top(game, "Lightning Bolt"), Put(game, "Counterspell", zone: Zone.Graveyard));
        var chandra = Enter(game, "Chandra, Heart of Fire");
        Count(game, chandra, "loyalty", 9);
        game.Take(Abilities(game, chandra).First(x => x.Text.Contains("search your graveyard", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, dead, deep, blue));
        foreach (var bolt in new[] { dead, deep })
            CastWith(game, bolt);
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData(Zone.Hand, true)]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Hand, false)]
    public void Danitha_is_handed_her_equipment(Zone from, bool yes)
    {
        var game = Start(new Do(yes: yes));
        var husk = Put(game, "Bark of Doran", zone: from);
        var danitha = Enter(game, "Danitha, Benalia's Hope");
        Assert.Equal((yes ? Zone.Battlefield : from, yes ? danitha : null), (In(game, husk), game.State.Object(husk).AttachedTo));
    }

    [Fact]
    public void Endless_Whispers_gives_the_dead_to_the_opponent()
    {
        var game = Start();
        Put(game, "Endless Whispers");
        var bear = Put(game, Bear, P0);
        Dies(game, bear);
        Assert.Equal(Zone.Graveyard, In(game, bear));
        Begin(game, Step.End);
        Assert.Equal((0, 1), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
    }

    /// <summary>"Devour land 3": lands, and never creatures.</summary>
    [Fact]
    public void Famished_Worldsire_eats_lands()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        for (var i = 0; i < 3; i++) Put(game, "Forest");
        var worldsire = Cast(game, "Famished Worldsire");
        Assert.Equal((9, Zone.Battlefield, 3), (Counters(game, worldsire), In(game, bear), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Galion_lends_his_size()
    {
        var game = Start();
        var (small, foe) = (Put(game, Creature("Small", 1, 1), P0), Put(game, Creature("Foe", 1, 1), P1));
        var galion = Put(game, "Galion, Elvenking's Butler");
        Count(game, galion, "+1/+1", 1);
        Attack(game, galion);
        Assert.Equal(("5/5", "1/1"), (PT(game, small), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, small));
    }

    [Fact]
    public void Grimoire_of_the_Dead_raises_everyone()
    {
        var game = Start();
        var (mine, theirs, land) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P1, Zone.Graveyard), Put(game, "Swamp", zone: Zone.Graveyard));
        var book = Put(game, "Grimoire of the Dead");
        Count(game, book, "study", 3);
        Use(game, book, "remove three study");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", 2), (Zones(game, mine, theirs, land, book), On(game, "Test Bear")));
        Assert.All(new[] { mine, theirs }, x => Assert.True(Now(game, x).Subtypes.Contains("Zombie") && Now(game, x).Subtypes.Contains("Bear") && Now(game, x).Colors.Contains(Color.Black) && Now(game, x).Colors.Contains(Color.Green)));
    }

    [Theory]
    [InlineData(Zone.Battlefield, "Knight", true)]
    [InlineData(Zone.Battlefield, "Bear", false)]
    [InlineData(Zone.Hand, "Knight", false)]
    public void Haakon_calls_knights_from_the_grave(Zone where, string type, bool castable)
    {
        var game = Start();
        Put(game, "Haakon, Stromgald Scourge", zone: where);
        Assert.Equal(castable, CanCast(game, Put(game, Creature("Rider", type: type), P0, Zone.Graveyard)));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Kaya_gains_for_a_creature_card(bool creature, int life)
    {
        var game = Start();
        var one = Put(game, creature ? Bear : Named("Forest"), P1, Zone.Graveyard);
        var two = Put(game, "Forest", P1, Zone.Graveyard);
        Use(game, Enter(game, "Kaya, Orzhov Usurper"), "a single graveyard");
        Assert.Equal(("Exile,Exile", life), (Zones(game, one, two), Life(game)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Kraken_of_the_Straits_is_blocked_by_the_strong(int power, bool blocks)
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, "Island");
        Assert.Equal(blocks, CanBlock(game, Put(game, "Kraken of the Straits"), Put(game, Creature("Guard", power, 3), P1)));
    }

    [Fact]
    public void Leeches_hurt_as_they_cure()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Caress of Phyrexia");
        Assert.Equal((3, 17), (game.State.Player(P1).Poison, Life(game, P1)));
        Cast(game, "Leeches");
        Assert.Equal((0, 14), (game.State.Player(P1).Poison, Life(game, P1)));
    }

    [Theory]
    [InlineData("Foe", Zone.Graveyard, 20)]
    [InlineData("Liliana of the Veil", Zone.Graveyard, 17)]
    public void Lilianas_Defeat_hurts_the_one_who_has_her(string name, Zone ends, int life)
    {
        var game = Start(new Do(name));
        var it = name == "Foe" ? Put(game, Creature("Foe", cost: "{B}"), P1) : Enter(game, name, P1);
        Cast(game, "Liliana's Defeat");
        Assert.Equal((ends, life, 20), (In(game, it), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Moon_Girl_rides_the_dinosaur_until_end_of_turn()
    {
        var game = Start();
        var girl = Put(game, "Moon Girl and Devil Dinosaur");
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal("2/2", PT(game, girl));
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(("6/6", true), (PT(game, girl), Has(game, girl, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, girl), Has(game, girl, "Trample")));
    }

    [Theory]
    [InlineData("Creature", false, Zone.Graveyard)]
    [InlineData("Artifact", false, Zone.Battlefield)]
    [InlineData("Artifact", true, Zone.Graveyard)]
    public void Mythos_of_Nethroi_destroys_a_noncreature_for_green_and_white(string type, bool both, Zone ends)
    {
        var game = Start();
        var it = Put(game, Thing("It", "{1}", type), P1);
        CastWith(game, Put(game, "Mythos of Nethroi", zone: Zone.Hand), both ? [(Color.Black, 1), (Color.Green, 1), (Color.White, 1)] : [(Color.Black, 3)]);
        Assert.Equal(ends, In(game, it));
    }

    [Theory]
    [InlineData("Uvilda, Dean of Perfection // Nassari, Dean of Expression")]
    [InlineData("Stolen Strategy")]
    public void What_is_stolen_is_cast_with_any_mana_this_turn(string card)
    {
        var game = Start(new Do("P1"));
        Put(game, card.Contains("//") ? Named(card).Back : Named(card), P0);
        var bolt = Top(game, "Lightning Bolt", P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, bolt));
        CastWith(game, bolt, (Color.Green, 1));
        Assert.Equal(17, Life(game, P1));
        var land = Top(game, "Plains", P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, land));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand play && play.Card == land);
    }

    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(1, 1, 0)]
    public void Oreskos_Explorer_catches_up(int theirs, int mine, int found)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Put(game, "Forest", P1);
        for (var i = 0; i < mine; i++) Put(game, "Forest");
        for (var i = 0; i < 3; i++) Top(game, "Plains");
        Enter(game, "Oreskos Explorer");
        Assert.Equal((found, 43 - found), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Preferred_Selection_keeps_one_for_its_price(bool pays)
    {
        var game = Start(new Do("Better", yes: pays));
        var selection = Put(game, "Preferred Selection");
        var (better, worse) = (Top(game, Creature("Better")), Top(game, Creature("Worse")));
        Mana(game);
        Begin(game, Step.Upkeep);
        Assert.Equal(pays ? "Graveyard,Hand,Library" : "Battlefield,Library,Library", Zones(game, selection, better, worse));
        if (!pays)
            Assert.Equal((worse, better), (game.P0().Library[0], game.P0().Library[^1]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pucas_Mischief_trades_down(bool yes)
    {
        var game = Start(new Do("Mine|Dear|Cheap", yes: yes));
        Put(game, "Puca's Mischief");
        var mine = Put(game, Thing("Mine", "{3}", "Artifact"), P0);
        Put(game, Thing("Dear", "{4}", "Artifact"), P1);
        Put(game, Thing("Cheap", "{3}", "Artifact"), P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(yes ? (0, 1, 1, 0) : (1, 0, 0, 0), (On(game, "Mine"), On(game, "Mine", P1), On(game, "Cheap"), On(game, "Dear")));
        _ = mine;
    }

    [Theory]
    [InlineData(1, true, Zone.Battlefield)]
    [InlineData(2, true, Zone.Graveyard)]
    [InlineData(1, false, Zone.Graveyard)]
    public void Shirei_brings_back_the_weak_while_there(int power, bool stays, Zone ends)
    {
        var game = Start();
        var shirei = Put(game, "Shirei, Shizo's Caretaker");
        var small = Put(game, Creature("Small", power, 1), P0);
        Dies(game, small);
        Assert.Equal(Zone.Graveyard, In(game, small));
        if (!stays)
            game.MoveToZone(shirei, Zone.Exile);
        Begin(game, Step.End);
        Assert.Equal(ends, In(game, small));
    }

    [Theory]
    [InlineData("Forest", Zone.Battlefield)]
    [InlineData("Lightning Bolt", Zone.Graveyard)]
    public void Silvan_Reveler_plays_the_land_discarded(string drawn, Zone ends)
    {
        var game = Start();
        var card = Top(game, drawn);
        var reveler = Enter(game, "Silvan Reveler");
        Assert.Equal((ends, ends == Zone.Battlefield, Zone.Battlefield, false), (In(game, card), game.State.Object(card).Tapped, In(game, reveler), game.State.Object(reveler).Tapped));
    }

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    public void Sword_of_the_Meek_comes_back_to_the_small(int size, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes));
        var sword = Put(game, "Sword of the Meek", zone: Zone.Graveyard);
        var small = Put(game, Creature("Small", size, size), P0);
        Settle(game);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? small : null), (In(game, sword), game.State.Object(sword).AttachedTo));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Tovolar_calls_the_night_with_three(int others, bool night)
    {
        var game = Start();
        var tovolar = Put(game, "Tovolar, Dire Overlord // Tovolar, the Midnight Scourge");
        for (var i = 0; i < others; i++) Put(game, Creature("Pack", type: "Wolf"), P0);
        Settle(game);
        Begin(game, Step.Upkeep);
        Assert.Equal((night ? "Night" : "Day", night), ($"{game.State.DayNight}", Now(game, tovolar).Power == 4));
    }

    [Fact]
    public void US_Agent_carries_his_shield()
    {
        var game = Start();
        var agent = Enter(game, "U.S.Agent, John Walker");
        var shield = Assert.Single(Tokens(game));
        Assert.Equal((agent, "4/4"), (shield.AttachedTo, PT(game, agent)));
        var bear = Put(game, Bear, P0);
        Wear(game, shield.Id, bear);
        Assert.Equal(("3/2", "3/4"), (PT(game, agent), PT(game, bear)));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Exile, true)]
    [InlineData(Zone.Library, false)]
    public void Squee_comes_back_from_grave_and_exile(Zone from, bool castable)
    {
        var game = Start();
        var squee = from == Zone.Library ? Top(game, "Squee, the Immortal") : Put(game, "Squee, the Immortal", zone: from);
        Assert.Equal((false, castable), (CastableWith(game, squee), CanCast(game, squee)));
        if (castable)
            CastWith(game, squee);
        Assert.Equal(castable ? Zone.Battlefield : from, In(game, squee));
    }

    [Fact]
    public void Vivien_strengthens_two()
    {
        var game = Start(new Do("Test Bear"));
        var (one, two, other) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Creature("Other"), P0));
        Use(game, Enter(game, "Vivien, Arkbow Ranger"), "distribute two");
        Assert.Equal((1, 1, 0, true, true, false), (Counters(game, one), Counters(game, two), Counters(game, other), Has(game, one, "Trample"), Has(game, two, "Trample"), Has(game, other, "Trample")));
    }

    [Fact]
    public void Void_Stalker_goes_with_its_prey()
    {
        var game = Start();
        var (stalker, foe) = (Put(game, "Void Stalker"), Put(game, Bear, P1));
        var (mine, theirs) = (game.P0().Library, game.State.Player(P1).Library);
        Use(game, stalker);
        Assert.Equal(("Library,Library", 41, 41), (Zones(game, stalker, foe), Library(game), Library(game, P1)));
        // Both were shuffled.
        Assert.False(game.P0().Library.Where(x => x != stalker).SequenceEqual(mine));
        Assert.False(game.State.Player(P1).Library.Where(x => x != foe).SequenceEqual(theirs));
    }

    /// <summary>The owner chooses, and not the caster.</summary>
    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    public void Sudden_Setback_lets_the_owner_choose(string where)
    {
        var game = Start(new Do(yes: where != "top"), new Do(yes: where == "top"));
        var foe = Put(game, Bear, P1);
        Cast(game, "Sudden Setback");
        Assert.Equal(foe, where == "top" ? game.State.Player(P1).Library[0] : game.State.Player(P1).Library[^1]);
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Sundering_Stroke_strikes_each_in_full_for_seven_red(int red, bool each)
    {
        var game = Start(new Do("P1|One|Two"));
        var (one, two) = (Put(game, Creature("One", 1, 8), P1), Put(game, Creature("Two", 1, 8), P1));
        CastWith(game, Put(game, "Sundering Stroke", zone: Zone.Hand), (Color.Red, red), (Color.Green, 7 - red));
        var dealt = new[] { 20 - Life(game, P1), game.State.Object(one).Damage, game.State.Object(two).Damage };
        Assert.Equal(each ? 21 : 7, dealt.Sum());
        Assert.All(dealt, x => Assert.True(each ? x == 7 : x > 0));
    }

    [Theory]
    [InlineData(4, Zone.Library, true)]
    [InlineData(2, Zone.Library, false)]
    [InlineData(4, Zone.Graveyard, true)]
    public void Vision_Quest_finds_a_machine(int x, Zone from, bool haste)
    {
        var game = Start(new Do(number: x));
        var machine = Put(game, Thing("Machine", "{2}", "Artifact", "Creature"), P0, from);
        var dear = Put(game, Thing("Dear", "{5}", "Artifact", "Creature"), P0, from);
        Cast(game, "Vision Quest");
        Assert.Equal((Zone.Battlefield, x, haste, from), (In(game, machine), Counters(game, machine), Has(game, machine, "Haste"), In(game, dear)));
    }

    [Theory]
    [InlineData(false, false, 3)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 2)]
    [InlineData(true, true, 1)]
    public void Geistlight_Snare_is_cheaper_for_each(bool spirit, bool enchantment, int cost)
    {
        var game = Start();
        if (spirit) Put(game, Creature("Ghost", type: "Spirit"), P0);
        if (enchantment) Put(game, Thing("Glow", "{1}", "Enchantment"), P0);
        var snare = Put(game, "Geistlight Snare", zone: Zone.Hand);
        Assert.Equal(cost, game.CostToCast(game.State.Object(snare), P0, game.State.Object(snare).Card.ManaCost, null).ManaValue);
    }

    [Theory]
    [InlineData("{3}", 2, true)]
    [InlineData("{4}", 2, false)]
    [InlineData("{4}", 5, true)]
    public void No_One_Left_Behind_is_cheap_for_the_cheap(string cost, int mana, bool castable)
    {
        var game = Start();
        var dead = Put(game, Creature("Dead", cost: cost), P0, Zone.Graveyard);
        var spell = Put(game, "No One Left Behind", zone: Zone.Hand);
        Assert.Equal(castable, CastableWith(game, spell, (Color.Black, mana)));
        if (!castable)
            return;
        CastWith(game, spell);
        Assert.Equal(Zone.Battlefield, In(game, dead));
    }

    [Theory]
    [InlineData("Golem", 0)]
    [InlineData("Test Bear", 3)]
    public void Precursor_Golem_shares_the_bolt(string target, int golems)
    {
        var game = Start(new Do($"{target}|Precursor Golem"));
        Enter(game, "Precursor Golem", P1);
        var bear = Put(game, Bear, P1);
        Assert.Equal(3, game.State.Battlefield.Count(x => Now(game, x.Id).Subtypes.Contains("Golem")));
        Cast(game, "Lightning Bolt");
        Assert.Equal((golems, golems == 0 ? Zone.Battlefield : Zone.Graveyard), (game.State.Battlefield.Count(x => Now(game, x.Id).Subtypes.Contains("Golem")), In(game, bear)));
    }

    [Fact]
    public void Ooze_Flux_makes_one_as_big_as_what_was_removed()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Count(game, bear, "+1/+1", 3);
        Use(game, Put(game, "Ooze Flux"));
        var ooze = Assert.Single(Tokens(game));
        var removed = 3 - Counters(game, bear);
        Assert.Equal((true, $"{removed}/{removed}"), (removed > 0, PT(game, ooze.Id)));
    }

    [Fact]
    public void Okinec_Ahau_adds_the_difference()
    {
        var game = Start();
        var (grown, plain) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Count(game, grown, "+1/+1", 2);
        Attack(game, Put(game, "Sovereign Okinec Ahau"));
        Assert.Equal((4, 0), (Counters(game, grown), Counters(game, plain)));
    }

    [Fact]
    public void Mystic_Subdual_takes_everything()
    {
        var game = Start();
        var bird = Put(game, "Storm Crow", P1);
        Assert.True(Has(game, bird, "Flying"));
        Wear(game, Put(game, "Mystic Subdual"), bird);
        Assert.Equal(("-1/2", false), (PT(game, bird), Has(game, bird, "Flying")));
    }

    [Fact]
    public void Concerted_Effort_shares_what_one_has()
    {
        var game = Start();
        Put(game, "Concerted Effort");
        var (bird, bear, foe) = (Put(game, "Storm Crow"), Put(game, Bear, P0), Put(game, Bear, P1));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((true, true, false, false), (Has(game, bird, "Flying"), Has(game, bear, "Flying"), Has(game, foe, "Flying"), Has(game, bear, "Trample")));
        Next(game, P0);
        Assert.False(Has(game, bear, "Flying"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Gonti_shows_the_hitters_controller(int hitter)
    {
        var game = Start(new Do("P1"));
        Put(game, "Gonti, Night Minister");
        var bolt = Top(game, "Lightning Bolt", P1);
        Hit(game, Put(game, Bear, new(hitter)), hitter == 0 ? P1 : P0, 2);
        Assert.Equal(hitter == 0 ? Zone.Exile : Zone.Library, In(game, bolt));
        if (hitter == 0)
            CastWith(game, bolt, (Color.Green, 1));
        Assert.Equal(hitter == 0 ? 15 : 20, Life(game, P1));
    }

    [Fact]
    public void Thrasta_tramples()
    {
        var game = Start();
        var (thrasta, guard) = (Put(game, "Thrasta, Tempest's Roar"), Put(game, Bear, P1));
        Attack(game, thrasta);
        Block(game, (guard, thrasta));
        Clash(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("shown", 1)]
    [InlineData("controlled", 1)]
    public void Dragons_Disciple_reveres_dragons(string dragon, int counters)
    {
        var game = Start();
        if (dragon != "none") Put(game, Creature("Wyrm", type: "Dragon"), P0, dragon == "shown" ? Zone.Hand : Zone.Battlefield);
        Assert.Equal(counters, Counters(game, Cast(game, "Dragon's Disciple")));
    }

    [Theory]
    [InlineData("Artifact", "Artifact", "Graveyard,Graveyard")]
    [InlineData("Land", "Land", "Graveyard,Battlefield")]
    public void Tyrant_of_Discord_goes_on_until_a_land(string one, string two, string zones)
    {
        var game = Start();
        var (first, second) = (Put(game, Thing("One", "{1}", one), P1), Put(game, Thing("Two", "{1}", two), P1));
        var mine = Put(game, Bear, P0);
        Enter(game, "Tyrant of Discord");
        Assert.Equal((zones, Zone.Battlefield), (string.Join(",", new[] { In(game, first), In(game, second) }.OrderByDescending(x => x == Zone.Graveyard)), In(game, mine)));
    }

    /// <summary>"Loses 2 life, gets a poison counter, then mills six cards": all of it the opponent.</summary>
    [Fact]
    public void Decimator_Web_poisons_the_opponent()
    {
        var game = Start();
        Use(game, Put(game, "Decimator Web"));
        Assert.Equal((18, 1, 34, 0), (Life(game, P1), game.State.Player(P1).Poison, Library(game, P1), game.P0().Poison));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conduit_and_Deputy_leave_the_library_alone_if_declined(bool yes)
    {
        foreach (var (name, found) in new[] { ("Silver Deputy", Named("Mountain")), ("Conduit of Ruin", Thing("Titan", "{9}", "Creature")) })
        {
            var game = Start(new Do("Mountain|Titan", yes: yes));
            var card = Put(game, found, P0, Zone.Library);
            var before = game.P0().Library;
            Cast(game, name);
            Assert.Equal(yes, game.P0().Library[0] == card);
            if (!yes)
                Assert.Equal(before, game.P0().Library);
        }
    }

    [Theory]
    [InlineData("{5}", true)]
    [InlineData("{1}", false)]
    public void Anchor_to_Reality_looks_ahead_for_a_dear_sacrifice(string cost, bool scries)
    {
        var agent = new Do("Given|Bark of Doran");
        var game = Start(agent);
        Put(game, Thing("Given", cost, "Artifact"), P0);
        var bark = Put(game, "Bark of Doran", zone: Zone.Library);
        Cast(game, "Anchor to Reality");
        Assert.Equal((Zone.Battlefield, scries), (In(game, bark), agent.Asked.Any(x => x.Contains("scry", StringComparison.OrdinalIgnoreCase) || x.Contains("bottom", StringComparison.OrdinalIgnoreCase))));
    }
}
