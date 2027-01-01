using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 070: "you may" in triggers (cast from a graveyard, pump, counters, search, tap and untap, transform), phasing out, what players return, exile and put into libraries, and damage prevented.</summary>
public sealed class Parcel070Tests : CardPlay
{
    /// <summary>A player whose wishes change during a play.</summary>
    sealed class Voice : IDecisionMaker
    {
        public Game Game;
        public Do Now = new();

        public void Want(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) =>
            Now = new Do(wants, no, number, says, yes, few);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (Game is not null && decision is ChooseAttackers or ChooseBlockers && _fights.TryGetValue(Game, out var fight))
                (Now.Attacking, Now.Blocking) = (fight.Attacking, fight.Blocking);
            return Now.Decide(state, decision);
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Do> _fights = [];

    static Game Start(out Voice me, string wants = "", IDecisionMaker second = null, bool yes = true)
    {
        me = new Voice();
        var game = Start(me, second);
        me.Game = game;
        me.Want(wants, yes: yes);
        // Combat tells the "Do"s of a game what attacks and blocks: this one keeps it for the voice.
        var fight = new Do();
        _fights.Add(game, fight);
        _agents.AddOrUpdate(game, [fight, .. _agents.GetValue(game, _ => []).Where(x => x is Do)]);
        return game;
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string types = "Creature") =>
        Creature(name, power, toughness, type, cost) with { Types = [.. types.Split(' ')], Subtypes = [.. type.Split(' ', StringSplitOptions.RemoveEmptyEntries)], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string types = "Creature") =>
        Put(game, Body(name, power, toughness, type, cost, keywords, types), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string types = "Creature") =>
        Put(game, Body(name, power, toughness, type, cost, keywords, types), P1);

    static ObjectId Arrives(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0);
        Settle(game);
        return id;
    }

    static CardDefinition Stone(string name = "Stone", string cost = "{2}") => Thing(name, cost, "Artifact");

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? of = null) => Held(game, Named(card), of);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? of = null) => Dead(game, Named(card), of);

    static ObjectId Wear(Game game, string card, ObjectId on, PlayerId? of = null)
    {
        var it = Put(game, card, of, Zone.Hand);
        game.MoveToZone(it, Zone.Battlefield, of ?? P0, attachTo: on);
        Settle(game);
        return it;
    }

    static ObjectId? Worn(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    /// <summary>The next turn as the engine begins it: untap step, upkeep, and then the main phase.</summary>
    static void Turn(Game game, PlayerId player, Step upTo = Step.Main1)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        foreach (var step in new[] { Step.Untap, Step.Upkeep, Step.Main1 }.Where(x => x <= upTo)) Combat(game, step, []);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Counts(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => Counters(game, x)));

    static string Which(Game game, string keyword, params ObjectId[] ids) => string.Join(" ", ids.Where(x => Has(game, x, keyword)).Select(x => game.State.Object(x).Card.Name));

    static string Taps(Game game, params ObjectId[] ids) => string.Join("", ids.Select(x => Tapped(game, x) ? "T" : "u"));

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} {x.Key}").Order());

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string TopOf(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    /// <summary>Casts a card where it lies, the ordinary way or as <paramref name="how"/> says, for this mana, of which <paramref name="left"/> stays.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        var who = by ?? P0;
        var way = Ways(game, card, mana, how, who).FirstOrDefault();
        Assert.True(way is not null, "not offered");
        game.Take(way, who);
        Assert.Equal(left, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        else game.CheckStateAndTriggers();
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, string how = null, PlayerId? by = null, bool settle = true, int left = 0) => Spend(game, Held(game, card, by), mana, how, by, settle, left);

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && (how is null ? x.Alternative == -1 : Game.AlternativeName(x.Alternative) == how))];
    }

    static ObjectId Cycle(Game game, string name, string mana, PlayerId? by = null)
    {
        var card = Put(game, name, by ?? P0, Zone.Hand);
        var held = Hand(game, by);
        Pay(game, card, mana, by: by);
        Assert.Equal((Zone.Graveyard, held), (In(game, card), Hand(game, by)));
        return card;
    }

    /// <summary>Casts a card face down for {3} and turns it up for its morph cost.</summary>
    static ObjectId Morph(Game game, string name, string mana)
    {
        var card = Spend(game, name, "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, card));
        bool Up(string with)
        {
            Pool(game, with);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Up(less), $"turned up for {less}");
        Assert.True(Up(mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
        return card;
    }

    // ---- "You may cast target card from a graveyard" ----

    [Theory]
    [InlineData("Bear", "Creature", true, 13, "Exile")]
    [InlineData("Bear", "Creature", false, 16, "Graveyard")]
    [InlineData("Vehicle", "Artifact Creature", true, 20, "Graveyard")]
    public void Deluxe_Dragster_casts_what_the_player_it_hits_has_buried(string type, string types, bool yes, int life, string zone)
    {
        var game = Start(out var me, "Lightning Bolt|P1", yes: yes);
        var foe = Foe(game, "Foe", 0, 5, type, types: types);
        var (bolt, body, own) = (Dead(game, "Lightning Bolt", P1), Dead(game, Bear, P1), Dead(game, "Shock"));
        var it = Play(game, "Deluxe Dragster", "{4}{U}");
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        var crew = Mine(game);
        Pay(game, it, "", "crew");
        Assert.Equal(("4/3", true), (PT(game, it), Tapped(game, crew)));
        Fight(game, [it], (foe, it));
        Assert.Equal((life, zone, "Graveyard,Graveyard"), (Life(game, P1), Zones(game, bolt), Zones(game, body, own)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Dawning_Archaic_casts_a_buried_sorcery_as_it_attacks(bool yes)
    {
        var game = Start(out var me, "Divination", yes: yes);
        var (divination, shock, theirs) = (Dead(game, "Divination"), Dead(game, "Shock"), Dead(game, "Lightning Bolt", P1));
        Dead(game, Bear);
        var it = Play(game, "The Dawning Archaic", "{8}");
        Assert.True(Has(game, it, "Reach"));
        Fight(game, [it]);
        Assert.Equal((yes ? 2 : 0, 13, yes ? "Exile,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard"), (Hand(game), Life(game, P1), Zones(game, divination, shock, theirs)));
    }

    [Fact]
    public void Efreet_Flamepainter_casts_a_spell_with_each_of_its_two_strikes()
    {
        var game = Start(out var me, "Lightning Bolt|Divination|P1");
        var (bolt, divination, theirs) = (Dead(game, "Lightning Bolt"), Dead(game, "Divination"), Dead(game, "Shock", P1));
        var it = Play(game, "Efreet Flamepainter", "{3}{R}");
        Assert.True(Has(game, it, "DoubleStrike"));
        var (hand, drawn) = (Hand(game), Library(game));
        // The engine's own turn: a step of damage for each strike, and what triggers in the first is done before the second.
        game.PlayTurn(P0);
        Assert.Equal((15, 3, "Exile,Exile,Graveyard"), (Life(game, P1), Hand(game) - hand, Zones(game, bolt, divination, theirs)));
        Assert.Equal(3, drawn - Library(game));
    }

    [Fact]
    public void Emet_Selch_makes_what_is_cast_from_the_graveyard_cheaper()
    {
        var game = Start();
        Play(game, "Emet-Selch of the Third Seat", "{2}{U}{B}");
        var (dead, held) = (Dead(game, "Think Twice"), Held(game, "Think Twice"));
        Assert.Empty(Ways(game, held, "{U}"));
        Assert.Empty(Ways(game, dead, "{2}", "with flashback"));
        Spend(game, dead, "{U}", "with flashback");
        Assert.Equal((2, Zone.Exile), (Hand(game), In(game, dead)));
    }

    [Fact]
    public void Emet_Selch_casts_one_buried_spell_a_turn_when_an_opponent_loses_life()
    {
        var game = Start(out var me, "Divination|P1");
        Play(game, "Emet-Selch of the Third Seat", "{2}{U}{B}");
        var first = Dead(game, "Divination");
        Pool(game, "{U}");
        Hit(game, Foe(game), P0, 1);
        Assert.Equal(Zone.Graveyard, In(game, first));
        me.Want("Divination|P1", yes: false);
        Spend(game, "Shock", "{R}{U}", left: 1);
        Assert.Equal((Zone.Graveyard, 1), (In(game, first), game.P0().Pool.Total));
        me.Want("Divination|P1");
        Spend(game, "Shock", "{R}{U}", left: 1);
        Assert.Equal((Zone.Exile, 2, 0), (In(game, first), Hand(game), game.P0().Pool.Total));
        var second = Dead(game, "Divination");
        Spend(game, "Shock", "{R}{U}", left: 1);
        Assert.Equal((Zone.Graveyard, 2), (In(game, second), Hand(game)));
        Next(game, P1);
        Spend(game, "Shock", "{R}{U}", left: 1);
        Assert.Equal((Zone.Exile, 4, "19:12"), (In(game, second), Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("Lightning Bolt", "{R}{R}{R}", true, 1, 14)]
    [InlineData("Lightning Bolt", "{R}", true, 0, 17)]
    [InlineData("Lightning Bolt", "{R}{R}", false, 1, 17)]
    [InlineData("Shock", "{R}{R}", true, 1, 17)]
    public void Harness_the_Storm_casts_the_buried_namesake_for_its_cost(string buried, string mana, bool yes, int left, int life)
    {
        var game = Start(out var me, "Lightning Bolt|Shock|P1", yes: yes);
        Play(game, "Harness the Storm", "{2}{R}");
        var (dead, other) = (Dead(game, buried), Dead(game, buried));
        Spend(game, "Lightning Bolt", mana, left: Symbols(mana).Count - 1);
        Assert.Equal((life, left, "Graveyard,Graveyard"), (Life(game, P1), game.P0().Pool.Total, Zones(game, dead, other)));
        Pool(game, "{R}{R}");
        Spend(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(2, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("", "{3}{U}{B}")]
    [InlineData("Lightning Bolt|Shock", "{2}{U}{B}")]
    [InlineData("Forest|Lightning Bolt|Shock|Divination", "{U}{B}")]
    [InlineData("Forest|Lightning Bolt|Think Twice|Divination|The Dawning Archaic", "{U}{B}")]
    public void Oskar_costs_less_for_each_mana_value_among_buried_cards(string buried, string cost)
    {
        var game = Start();
        foreach (var card in buried.Split('|', StringSplitOptions.RemoveEmptyEntries)) Dead(game, card);
        var it = Play(game, "Oskar, Rubbish Reclaimer", cost);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Lightning Bolt", "{R}", true, "Graveyard", 17)]
    [InlineData("Lightning Bolt", "{U}", true, "Graveyard", 20)]
    [InlineData("Lightning Bolt", "{R}", false, "Graveyard", 20)]
    [InlineData("Ornithopter", "", true, "Battlefield", 20)]
    [InlineData("Forest", "", true, "Graveyard", 20)]
    public void Oskar_casts_a_discarded_nonland_card_for_its_cost(string card, string mana, bool yes, string zone, int life)
    {
        var game = Start(out var me, "P1", yes: yes);
        Put(game, "Oskar, Rubbish Reclaimer");
        var mongrel = Put(game, "Wild Mongrel");
        var id = Held(game, card);
        Pool(game, mana);
        game.Take(Abilities(game, mongrel).Single(), P0);
        Settle(game);
        Assert.Equal((zone, life, life == 17 || mana == "" ? 0 : 1), (Zones(game, id), Life(game, P1), game.P0().Pool.Total));
        var theirs = Held(game, "Ornithopter", P1);
        game.Discard(P1, theirs);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    // ---- "You may have it ... until end of turn" ----

    [Fact]
    public void Sunfire_Balm_prevents_the_next_damage_cast_or_cycled()
    {
        var game = Start(out var me, "P0");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Play(game, "Sunfire Balm", "{2}{W}");
        Hit(game, foe, mine, 1);
        Hit(game, foe, P0, 3);
        Assert.Equal((20, 1), (Life(game), Damage(game, mine)));
        Hit(game, foe, P0, 3);
        Assert.Equal(18, Life(game));
        me.Want("Mine");
        Cycle(game, "Sunfire Balm", "{1}{W}");
        Hit(game, foe, mine, 2);
        Hit(game, foe, mine, 2);
        Assert.Equal(4, Damage(game, mine));
        me.Want("Mine", yes: false);
        Cycle(game, "Sunfire Balm", "{1}{W}");
        Hit(game, foe, mine, 1);
        Assert.Equal(5, Damage(game, mine));
        me.Want("P0");
        Cycle(game, "Sunfire Balm", "{1}{W}");
        Next(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(15, Life(game));
    }

    [Theory]
    [InlineData("Human", 0, true, "6/6")]
    [InlineData("Human", 0, false, "2/2")]
    [InlineData("Human", 1, true, "2/2")]
    [InlineData("Bear", 0, true, "2/2")]
    public void Exuberant_Wolfbear_makes_a_Human_of_yours_as_large_as_it_is(string type, int whose, bool yes, string size)
    {
        var game = Start(out var me, yes: yes);
        var human = Put(game, Body("Person", 1, 1, type), new PlayerId(whose));
        Count(game, human, "+1/+1", 1);
        var it = Play(game, "Exuberant Wolfbear", "{3}{G}");
        Count(game, it, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal((size, "5/5", 15), (PT(game, human), PT(game, it), Life(game, P1)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(size, PT(game, human));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, human));
    }

    [Theory]
    [InlineData("Dinosaur", 0, true, "6/3")]
    [InlineData("Dinosaur", 0, false, "4/3")]
    [InlineData("Dinosaur", 1, true, "4/3")]
    [InlineData("Bear", 0, true, "4/3")]
    public void Belligerent_Yearling_takes_the_power_of_another_Dinosaur(string type, int whose, bool yes, string size)
    {
        var game = Start(out var me, yes: yes);
        var it = Play(game, "Belligerent Yearling", "{1}{R}");
        Count(game, it, "+1/+1", 1);
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Trample")));
        var big = Arrives(game, Body("Big", 5, 6, type), new PlayerId(whose));
        Assert.Equal((size, "5/6"), (PT(game, it), PT(game, big)));
        Next(game, P1);
        Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData("{4}", 0, true, "4/5")]
    [InlineData("{4}", 0, false, "2/1")]
    [InlineData("{4}", 1, true, "2/1")]
    [InlineData("{3}{G}", 0, true, "2/1")]
    public void Eldrazi_Mimic_takes_the_size_of_another_colorless_creature(string cost, int whose, bool yes, string size)
    {
        var game = Start(out var me, yes: yes);
        var it = Play(game, "Eldrazi Mimic", "{2}");
        Assert.Equal("2/1", PT(game, it));
        Arrives(game, Body("Big", 4, 5, "Golem", cost), new PlayerId(whose));
        Assert.Equal(size, PT(game, it));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Theory]
    [InlineData(true, "Ally Highland Berserker", "Ally Highland Berserker New")]
    [InlineData(false, "", "")]
    public void Highland_Berserker_gives_Allies_first_strike(bool yes, string first, string second)
    {
        var game = Start(out var me, yes: yes);
        var (ally, bear, foe) = (Mine(game, "Ally", type: "Ally"), Mine(game), Foe(game, type: "Ally"));
        var it = Play(game, "Highland Berserker", "{1}{R}");
        Assert.Equal(first, Which(game, "FirstStrike", ally, it, bear, foe));
        Next(game, P1);
        Assert.Equal("", Which(game, "FirstStrike", ally, it, bear, foe));
        var theirs = Arrives(game, Body("Theirs", type: "Ally"), P1);
        Assert.Equal("", Which(game, "FirstStrike", ally, it, theirs));
        var another = Arrives(game, Body("New", type: "Ally"));
        Assert.Equal(second, Which(game, "FirstStrike", ally, it, another, bear, foe, theirs));
    }

    [Theory]
    [InlineData(true, "Akoum 2/1, 3/2, 2/2, 2/2", "3/1")]
    [InlineData(false, "Akoum 1/1, 2/2, 2/2, 2/2", "1/1")]
    public void Akoum_Battlesinger_strengthens_Allies(bool yes, string sizes, string later)
    {
        var game = Start(out var me, yes: yes);
        var (ally, bear, foe) = (Mine(game, "Ally", type: "Ally"), Mine(game), Foe(game, type: "Ally"));
        var it = Play(game, "Akoum Battlesinger", "{1}{R}");
        Assert.True(Has(game, it, "Haste"));
        Assert.Equal(sizes, "Akoum " + string.Join(", ", new[] { it, ally, bear, foe }.Select(x => PT(game, x))));
        Arrives(game, Body("New", type: "Ally"));
        Assert.Equal(later, PT(game, it));
        Arrives(game, Body("Other"));
        Arrives(game, Body("Theirs", type: "Ally"), P1);
        Assert.Equal(later, PT(game, it));
        Next(game, P1);
        Assert.Equal("1/1 2/2", PTs(game, it, ally));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 18)]
    public void Kinsbaile_Balloonist_lifts_a_creature_over_the_blockers(bool yes, int life)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Kinsbaile Balloonist", "{3}{W}");
        Assert.Equal("Kinsbaile Balloonist", Which(game, "Flying", it, mine));
        Fight(game, [it, mine], (foe, mine));
        Assert.Equal((life, yes), (Life(game, P1), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.Equal("Kinsbaile Balloonist", Which(game, "Flying", it, mine));
    }

    [Fact]
    public void Dirge_of_Dread_frightens_for_all_or_for_one()
    {
        var game = Start(out var me, "Mine");
        var (mine, other, white, black, stone) = (Mine(game), Mine(game, "Other"), Foe(game, cost: "{W}"), Foe(game, "Black", cost: "{B}"), Foe(game, "Golem", cost: "{3}", types: "Artifact Creature"));
        Cycle(game, "Dirge of Dread", "{1}{B}");
        Assert.Equal("Mine", Which(game, "Fear", mine, other, white, black, stone));
        Fight(game, [mine, other], (white, mine), (black, other));
        Assert.Equal((18, "Graveyard,Graveyard"), (Life(game, P1), Zones(game, other, black)));
        Turn(game, P0);
        Assert.False(Has(game, mine, "Fear"));
        me.Want("Mine", yes: false);
        Cycle(game, "Dirge of Dread", "{1}{B}");
        Assert.False(Has(game, mine, "Fear"));
        Play(game, "Dirge of Dread", "{2}{B}");
        Assert.Equal("Mine Foe Golem", Which(game, "Fear", mine, white, stone));
        Fight(game, [mine], (white, mine));
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Kinscaer_Harpoonist_grounds_a_flier(bool yes, int life)
    {
        var game = Start(out var me, "Foe", yes: yes);
        var foe = Foe(game, toughness: 5, keywords: "Flying");
        var it = Play(game, "Kinscaer Harpoonist", "{3}{U}");
        Fight(game, [it], (foe, it));
        Assert.Equal((life, !yes), (Life(game, P1), Has(game, foe, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, foe, "Flying"));
    }

    [Theory]
    [InlineData(0, true, "20:14")]
    [InlineData(1, true, "14:20")]
    [InlineData(1, false, "16:20")]
    public void Duelists_Heritage_gives_any_attacker_double_strike(int whose, bool yes, string lives)
    {
        var who = new PlayerId(whose);
        var game = Start(out var me, "Idle|First", yes: yes);
        Play(game, "Duelist's Heritage", "{2}{W}");
        if (whose == 1) Next(game, P1);
        var (first, second, idle) = (Put(game, Body("First"), who), Put(game, Body("Second"), who), Put(game, Body("Idle"), who));
        Fight(game, [first, second]);
        Assert.Equal((lives, yes ? "First" : ""), (Lives(game), Which(game, "DoubleStrike", first, second, idle)));
        Next(game, P0);
        Assert.False(Has(game, first, "DoubleStrike"));
    }

    [Theory]
    [InlineData(true, "1/1")]
    [InlineData(false, "3/3")]
    public void Undead_Executioner_shrinks_a_creature_as_it_dies(bool yes, string size)
    {
        var game = Start(out var me, "Undead Executioner|Foe", yes: yes);
        var foe = Foe(game, power: 3, toughness: 3);
        var it = Play(game, "Undead Executioner", "{3}{B}");
        Spend(game, "Murder", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, size), (In(game, it), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData(true, "1/1")]
    [InlineData(false, "2/2")]
    public void Fourth_Bridge_Prowler_shrinks_a_creature_as_it_enters(bool yes, string size)
    {
        var game = Start(out var me, "Foe", yes: yes);
        var foe = Foe(game);
        var it = Play(game, "Fourth Bridge Prowler", "{B}");
        Assert.Equal((size, "1/1"), (PT(game, foe), PT(game, it)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Foe", true, "3/3 4/2")]
    [InlineData("Anointed Deacon", true, "5/3 2/2")]
    [InlineData("Bear|Foe", true, "3/3 4/2")]
    [InlineData("Foe", false, "3/3 2/2")]
    public void Anointed_Deacon_strengthens_a_Vampire_in_your_combats(string wants, bool yes, string sizes)
    {
        var game = Start(out var me, wants, yes: yes);
        var (foe, bear) = (Foe(game, type: "Vampire"), Mine(game, "Bear"));
        var it = Play(game, "Anointed Deacon", "{4}{B}");
        Begin(game, Step.BeginCombat);
        Assert.Equal(sizes + " 2/2", PTs(game, it, foe, bear));
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("3/3 2/2 2/2", PTs(game, it, foe, bear));
    }

    [Fact]
    public void Death_Pulse_shrinks_a_little_or_a_lot()
    {
        var game = Start(out var me, "Foe");
        var foe = Foe(game, power: 6, toughness: 6);
        Cycle(game, "Death Pulse", "{1}{B}{B}");
        Assert.Equal("5/5", PT(game, foe));
        me.Want("Foe", yes: false);
        Cycle(game, "Death Pulse", "{1}{B}{B}");
        Assert.Equal("5/5", PT(game, foe));
        Play(game, "Death Pulse", "{2}{B}{B}");
        Assert.Equal("1/1", PT(game, foe));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Theory]
    [InlineData("Glorious Anthem", 0, true, "1/1")]
    [InlineData("Glorious Anthem", 0, false, "3/3")]
    [InlineData("Glorious Anthem", 1, true, "3/3")]
    [InlineData("Divination", 0, true, "3/3")]
    public void Blightcaster_shrinks_a_creature_for_an_enchantment_spell(string card, int whose, bool yes, string size)
    {
        var game = Start(out var me, "Foe", yes: yes);
        var foe = Foe(game, power: 3, toughness: 3);
        Play(game, "Blightcaster", "{3}{B}");
        if (whose == 1) Next(game, P1);
        Cast(game, card, new PlayerId(whose), settle: false);
        game.CheckStateAndTriggers();
        if (size == "1/1") Assert.Equal(2, game.State.Stack.Count);
        ResolveTop(game);
        Assert.Equal(whose == 1 ? "4/4" : size, PT(game, foe));
    }

    // ---- "You may put a +1/+1 counter" ----

    [Fact]
    public void Leonardo_rewards_one_token_each_turn()
    {
        var game = Start(out var me);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Leonardo, the Balance", "{3}{W}");
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal("0 0", Counts(game, it, mine));
        me.Want(yes: false);
        Cast(game, "Raise the Alarm");
        Assert.Equal("0 0", Counts(game, it, mine));
        me.Want();
        Cast(game, "Raise the Alarm");
        Assert.Equal(("1 1 0", "4 2/2 White Creature Soldier"), (Counts(game, it, mine, foe), Made(game)));
        Cast(game, "Raise the Alarm");
        Assert.Equal(("1 1", "2 1/1 White Creature Soldier; 4 2/2 White Creature Soldier"), (Counts(game, it, mine), Made(game)));
        Next(game, P1);
        Arrives(game, Body("Card"));
        Assert.Equal("1 1", Counts(game, it, mine));
        Cast(game, "Raise the Alarm");
        Assert.Equal("2 2 0", Counts(game, it, mine, foe));
        Pay(game, it, "{W}{U}{B}{R}{G}");
        foreach (var keyword in new[] { "Menace", "Trample", "Lifelink" }) Assert.Equal("Leonardo, the Balance Mine", Which(game, keyword, it, mine, foe));
        Next(game, P0);
        Assert.Equal("", Which(game, "Menace", it, mine));
    }

    [Theory]
    [InlineData(true, "1 1 0 0", "2 2 0 0 1")]
    [InlineData(false, "0 0 0 0", "0 0 0 0 0")]
    public void Kazuul_Warlord_puts_a_counter_on_each_Ally(bool yes, string first, string second)
    {
        var game = Start(out var me, yes: yes);
        var (ally, bear, foe) = (Mine(game, "Ally", type: "Ally"), Mine(game), Foe(game, type: "Ally"));
        var it = Play(game, "Kazuul Warlord", "{4}{R}");
        Assert.Equal(first, Counts(game, it, ally, bear, foe));
        Arrives(game, Body("Theirs", type: "Ally"), P1);
        Arrives(game, Body("Other"));
        Assert.Equal(first, Counts(game, it, ally, bear, foe));
        var another = Arrives(game, Body("New", type: "Ally"));
        Assert.Equal(second, Counts(game, it, ally, bear, foe, another));
    }

    [Theory]
    [InlineData(true, "0 1")]
    [InlineData(false, "0 0")]
    public void Living_Totem_is_convoked_and_strengthens_another_creature(bool yes, string counts)
    {
        var game = Start(out var me, "Living Totem|Mine", yes: yes);
        var (mine, red) = (Mine(game), Mine(game, "Red", cost: "{R}"));
        Assert.Empty(Ways(game, Held(game, "Living Totem"), "{1}"));
        var it = Spend(game, "Living Totem", "{2}");
        Assert.Equal((counts, "TT"), (Counts(game, it, mine), Taps(game, mine, red)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Naya_Sojourners_strengthens_a_creature_cycled_or_dead(bool yes)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var mine = Mine(game);
        Cycle(game, "Naya Sojourners", "{2}{G}");
        Assert.Equal(yes ? 1 : 0, Counters(game, mine));
        var it = Play(game, "Naya Sojourners", "{2}{R}{G}{W}");
        Assert.Equal(("5/3", yes ? 1 : 0), (PT(game, it), Counters(game, mine)));
        Dies(game, it);
        Assert.Equal(yes ? 2 : 0, Counters(game, mine));
        game.Discard(P0, Held(game, "Naya Sojourners"));
        Settle(game);
        Assert.Equal(yes ? 2 : 0, Counters(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Oath_of_the_Ancient_Wood_counts_itself_and_other_enchantments(bool yes)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var mine = Mine(game);
        Play(game, "Oath of the Ancient Wood", "{2}{G}");
        Assert.Equal(yes ? 1 : 0, Counters(game, mine));
        Arrives(game, Named("Glorious Anthem"), P1);
        Arrives(game, Body("Other"));
        Assert.Equal(yes ? 1 : 0, Counters(game, mine));
        Arrives(game, Named("Glorious Anthem"));
        Assert.Equal(yes ? 2 : 0, Counters(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Invigorating_Boon_grows_a_creature_for_any_players_cycling(bool yes)
    {
        var game = Start(out var me, "Mine", new Do("Foe"), yes);
        var (mine, foe) = (Mine(game), Foe(game, toughness: 9));
        Play(game, "Invigorating Boon", "{1}{G}");
        Cycle(game, "Dirge of Dread", "{1}{B}");
        Assert.Equal(yes ? 1 : 0, Counters(game, mine));
        Cycle(game, "Dirge of Dread", "{1}{B}", P1);
        Assert.Equal(yes ? "2 0" : "0 0", Counts(game, mine, foe));
        game.Discard(P0, Held(game, "Dirge of Dread"));
        Settle(game);
        Assert.Equal(yes ? 2 : 0, Counters(game, mine));
    }

    [Fact]
    public void Decree_of_Savagery_puts_four_counters_on_all_or_on_one()
    {
        var game = Start(out var me, "Foe");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Play(game, "Decree of Savagery", "{7}{G}{G}");
        Assert.Equal("4 4 0", Counts(game, mine, other, foe));
        Cycle(game, "Decree of Savagery", "{4}{G}{G}");
        Assert.Equal("4 4 4", Counts(game, mine, other, foe));
        me.Want("Foe", yes: false);
        Cycle(game, "Decree of Savagery", "{4}{G}{G}");
        Assert.Equal("4 4 4", Counts(game, mine, other, foe));
    }

    [Theory]
    [InlineData(true, 1, 2)]
    [InlineData(false, 0, 0)]
    public void Ferocity_grows_its_creature_in_every_block(bool yes, int first, int second)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var (mine, other, foe, next) = (Mine(game, toughness: 9), Mine(game, "Other"), Foe(game, power: 0, toughness: 9), Foe(game, "Next", 0, 9));
        Assert.Equal(mine, Worn(game, Play(game, "Ferocity", "{1}{G}")));
        Fight(game, [mine, other], (foe, other));
        Assert.Equal(0, Counters(game, mine));
        Turn(game, P0);
        Fight(game, [mine, other], (foe, mine), (next, mine));
        Assert.Equal((first, 0), (Counters(game, mine), Counters(game, other)));
        Turn(game, P1);
        game.Emit(new Untapped(mine));
        Fight(game, [foe], (mine, foe));
        Assert.Equal((second, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Mighty Emergence", "{2}{G}", 2)]
    [InlineData("Godtracker of Jund", "{1}{R}{G}", 1)]
    public void Something_grows_when_a_creature_with_power_five_enters(string card, string cost, int grows)
    {
        var game = Start(out var me);
        var it = Play(game, card, cost);
        int Grown(ObjectId comer) => Counters(game, card == "Mighty Emergence" ? comer : it);
        Assert.Equal(0, Grown(Arrives(game, Body("Four", 4, 4))));
        Assert.Equal(0, Grown(Arrives(game, Body("Theirs", 5, 5), P1)));
        var five = Arrives(game, Body("Five", 5, 5));
        Assert.Equal(grows, Grown(five));
        if (card == "Godtracker of Jund") Assert.Equal(0, Counters(game, five));
        Arrives(game, Named("Glorious Anthem"));
        Assert.Equal(2, Grown(Arrives(game, Body("Four", 4, 4))));
        me.Want(yes: false);
        Assert.Equal(card == "Mighty Emergence" ? 0 : 2, Grown(Arrives(game, Body("Five", 5, 5))));
    }

    [Fact]
    public void Mortician_Beetle_grows_when_any_player_sacrifices_a_creature()
    {
        var game = Start(out var me, "Mine");
        var it = Play(game, "Mortician Beetle", "{B}");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Foe(game);
        Spend(game, "Village Rites", "{B}", by: P1);
        Assert.Equal((1, 0), (Counters(game, it), On(game, "Foe", P1)));
        Dies(game, other);
        game.Sacrifice(P0, Put(game, Stone(), P0));
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Spend(game, "Village Rites", "{B}", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        ResolveTop(game);
        Assert.Equal((2, 0), (Counters(game, it), Hand(game)));
        Settle(game);
        me.Want("Mine", yes: false);
        Mine(game);
        Spend(game, "Village Rites", "{B}");
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Enduring_Scalelord_grows_for_each_other_creature_that_gets_counters()
    {
        var game = Start(out var me, "Foe");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Foe(game);
        var it = Play(game, "Enduring Scalelord", "{4}{G}{W}");
        Assert.True(Has(game, it, "Flying"));
        Cycle(game, "Decree of Savagery", "{4}{G}{G}");
        Assert.Equal(0, Counters(game, it));
        Play(game, "Decree of Savagery", "{7}{G}{G}");
        Assert.Equal("6 4 4", Counts(game, it, mine, other));
        Cast(game, "Servant of the Scale");
        Assert.Equal(7, Counters(game, it));
        Count(game, mine, "charge", 1);
        Assert.Equal(7, Counters(game, it));
        me.Want(yes: false);
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(7, Counters(game, it));
    }

    [Fact]
    public void Veteran_of_the_Depths_grows_as_it_becomes_tapped()
    {
        var game = Start(out var me, "Veteran of the Depths");
        var it = Play(game, "Veteran of the Depths", "{3}{W}");
        var mine = Mine(game);
        Fight(game, [it, mine]);
        Assert.Equal(("1 0", 15), (Counts(game, it, mine), Life(game, P1)));
        Turn(game, P0);
        Assert.Equal((2, true), (Tapping("Twiddle"), Tapped(game, it)));
        me.Want("Veteran of the Depths", no: "counter");
        game.Emit(new Untapped(it));
        Assert.Equal((2, true), (Tapping("Twiddle"), Tapped(game, it)));

        int Tapping(string card)
        {
            Cast(game, card);
            return Counters(game, it);
        }
    }

    [Fact]
    public void Indebted_Samurai_grows_for_fallen_Samurai()
    {
        var game = Start(out var me);
        var it = Play(game, "Indebted Samurai", "{3}{W}");
        var (samurai, bear, foe) = (Mine(game, "Ronin", type: "Samurai"), Mine(game), Foe(game, power: 1, toughness: 9, type: "Samurai"));
        Dies(game, bear);
        Dies(game, Foe(game, "Dead", type: "Samurai"));
        Assert.Equal(0, Counters(game, it));
        Dies(game, samurai);
        Assert.Equal("3/4", PT(game, it));
        Fight(game, [it], (foe, it));
        Assert.Equal(("4/5", 4), (PT(game, it), Damage(game, foe)));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal(("4/5", 4), (PT(game, it), Damage(game, foe)));
        me.Want(yes: false);
        Dies(game, Mine(game, "Ronin", type: "Samurai"));
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Algae_Gharial_is_out_of_reach_and_grows_with_every_death()
    {
        var game = Start(out var me);
        var it = Play(game, "Algae Gharial", "{3}{G}");
        var murder = Held(game, "Murder");
        Assert.Empty(Ways(game, murder, "{1}{B}{B}"));
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.NotEmpty(Ways(game, murder, "{1}{B}{B}"));
        Dies(game, mine);
        Dies(game, foe);
        Dies(game, Put(game, Stone(), P0));
        Assert.Equal("3/3", PT(game, it));
        me.Want(yes: false);
        Dies(game, Mine(game));
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Knucklebone_Witch_grows_for_Goblins_of_yours()
    {
        var game = Start(out var me);
        var it = Play(game, "Knucklebone Witch", "{B}");
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Goblin"));
        game.MoveToZone(Mine(game, type: "Goblin"), Zone.Exile);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Dies(game, Mine(game, type: "Goblin"));
        var borrowed = Foe(game, type: "Goblin");
        game.Emit(new ControlChanged(borrowed, P0));
        Dies(game, borrowed);
        Assert.Equal("3/3", PT(game, it));
        me.Want(yes: false);
        Dies(game, Mine(game, type: "Goblin"));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Moriok_Rigger_grows_for_every_lost_artifact()
    {
        var game = Start(out var me);
        var it = Play(game, "Moriok Rigger", "{2}{B}");
        game.Discard(P0, Held(game, Stone()));
        Dies(game, Mine(game));
        game.MoveToZone(Put(game, Stone(), P0), Zone.Hand);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Dies(game, Put(game, Stone(), P0));
        Dies(game, Put(game, Stone(), P1));
        Assert.Equal("4/4", PT(game, it));
        me.Want(yes: false);
        Dies(game, Put(game, Stone(), P1));
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData("Taurean Mauler", "{2}{R}", "Think Twice", 1, 1)]
    [InlineData("Taurean Mauler", "{2}{R}", "Ornithopter", 0, 0)]
    [InlineData("Mold Adder", "{G}", "Think Twice", 1, 1)]
    [InlineData("Mold Adder", "{G}", "Dark Ritual", 1, 1)]
    [InlineData("Mold Adder", "{G}", "Lightning Bolt", 1, 0)]
    [InlineData("Mold Adder", "{G}", "Think Twice", 0, 0)]
    public void Something_grows_when_an_opponent_casts_a_spell(string card, string cost, string spell, int whose, int counters)
    {
        var game = Start(out var me, "P0", new Do("P0|Foe"));
        Foe(game);
        var it = Play(game, card, cost);
        Assert.Equal(card == "Taurean Mauler", Now(game, it).Subtypes.Contains("Goblin") || Has(game, it, "Changeling"));
        Cast(game, spell, new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
        me.Want(yes: false);
        Cast(game, spell, new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("Giant", 0, true, 1)]
    [InlineData("Giant", 1, true, 1)]
    [InlineData("Giant", 0, false, 0)]
    [InlineData("Bear", 0, true, 0)]
    public void Elvish_Handservant_grows_for_any_Giant_spell(string type, int whose, bool yes, int counters)
    {
        var game = Start(out var me, yes: yes);
        var it = Play(game, "Elvish Handservant", "{G}");
        if (whose == 1) Next(game, P1);
        Arrives(game, Body("Giant", type: "Giant"));
        Assert.Equal(0, Counters(game, it));
        Cast(game, Creature("Comer", type: type), new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
    }

    // ---- Counters of other kinds ----

    [Fact]
    public void Hapatra_poisons_and_hatches_snakes()
    {
        const string snake = "1 1/1 Green Creature Snake";
        var game = Start(out var me, "Foe", new Do("Foe"));
        var foe = Foe(game, toughness: 9);
        var it = Play(game, "Hapatra, Vizier of Poisons", "{B}{G}");
        Fight(game, [it]);
        Assert.Equal((1, snake, 18), (Counters(game, foe, "-1/-1"), Made(game), Life(game, P1)));
        Assert.True(Has(game, Assert.Single(Tokens(game)).Id, "Deathtouch"));
        Dies(game, Put(game, "Festering Mummy", P1));
        Assert.Equal((2, snake, ""), (Counters(game, foe, "-1/-1"), Made(game), Made(game, P1)));
        Combat(game, Step.Main2, []);
        Cast(game, "Skinrender");
        Assert.Equal((5, "2 1/1 Green Creature Snake"), (Counters(game, foe, "-1/-1"), Made(game)));
        me.Want("Foe", yes: false);
        Hit(game, it, P1, 2);
        Assert.Equal(5, Counters(game, foe, "-1/-1"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Festering_Mummy_leaves_a_counter(bool yes, int counters)
    {
        var game = Start(out var me, "Festering Mummy|Foe", yes: yes);
        var foe = Foe(game);
        var it = Play(game, "Festering Mummy", "{B}");
        Spend(game, "Murder", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, counters), (In(game, it), Counters(game, foe, "-1/-1")));
    }

    [Fact]
    public void Vedalken_Infuser_charges_an_artifact_each_upkeep_of_yours()
    {
        var game = Start(out var me, "Mine|Stone");
        var (mine, stone) = (Mine(game), Put(game, Stone(), P1));
        Play(game, "Vedalken Infuser", "{3}{U}");
        Turn(game, P1);
        Assert.Equal(0, Counters(game, stone, "charge"));
        Turn(game, P0);
        Assert.Equal((1, 0), (Counters(game, stone, "charge"), Counters(game, mine, "charge")));
        me.Want(yes: false);
        Turn(game, P0);
        Assert.Equal(1, Counters(game, stone, "charge"));
    }

    [Fact]
    public void Golem_Foundry_turns_three_artifact_spells_into_a_Golem()
    {
        var game = Start(out var me);
        var it = Play(game, "Golem Foundry", "{3}");
        Next(game, P1);
        Cast(game, "Ornithopter", P1);
        Next(game, P0);
        Cast(game, Bear);
        Arrives(game, Stone());
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, "Ornithopter");
        Cast(game, Stone());
        Assert.Equal((2, false), (Counters(game, it, "charge"), Offered(game, it)));
        me.Want(yes: false);
        Cast(game, Stone());
        Assert.Equal(2, Counters(game, it, "charge"));
        me.Want();
        Cast(game, Stone());
        Cast(game, Stone());
        Pay(game, it);
        Assert.Equal((1, "1 3/3 Colorless Artifact Creature Golem"), (Counters(game, it, "charge"), Made(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Momentum_grows_its_creature_each_upkeep_of_yours(int whose)
    {
        var game = Start(out var me, "Bearer");
        var bearer = Put(game, Body("Bearer"), new PlayerId(whose));
        var it = Play(game, "Momentum", "{2}{G}");
        Assert.Equal("2/2", PT(game, bearer));
        Turn(game, P1);
        Assert.Equal((0, "2/2"), (Counters(game, it, "growth"), PT(game, bearer)));
        Turn(game, P0);
        Turn(game, P0);
        Assert.Equal((2, "4/4"), (Counters(game, it, "growth"), PT(game, bearer)));
        me.Want(yes: false);
        Turn(game, P0);
        Assert.Equal("4/4", PT(game, bearer));
        Dies(game, it);
        Assert.Equal("2/2", PT(game, bearer));
    }

    [Fact]
    public void Hoofprints_of_the_Stag_counts_cards_drawn_and_calls_an_Elemental_in_your_turn()
    {
        var game = Start(out var me);
        var it = Play(game, "Hoofprints of the Stag", "{1}{W}");
        Cast(game, "Divination");
        Cast(game, "Think Twice", P1);
        Assert.Equal(2, Counters(game, it, "hoofprint"));
        me.Want(yes: false);
        Cast(game, "Think Twice");
        Assert.Equal(2, Counters(game, it, "hoofprint"));
        me.Want();
        Cast(game, "Think Twice");
        Assert.False(Offered(game, it, "{2}{W}"));
        Cast(game, "Divination");
        Next(game, P1);
        Assert.False(Offered(game, it, "{2}{W}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{2}{W}");
        Assert.Equal((1, "1 4/4 White Creature Elemental"), (Counters(game, it, "hoofprint"), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void Lotus_Blossom_gives_as_much_mana_of_one_color_as_it_has_petals()
    {
        var game = Start(out var me);
        var it = Play(game, "Lotus Blossom", "{2}");
        Turn(game, P1);
        Assert.Equal(0, Counters(game, it, "petal"));
        Turn(game, P0);
        Turn(game, P0);
        me.Want(yes: false);
        Turn(game, P0);
        Assert.Equal(2, Counters(game, it, "petal"));
        me.Want();
        ObjectId Spell(string cost) => Held(game, Body("Spell", cost: cost));
        Assert.Empty(Ways(game, Spell("{U}{R}"), ""));
        Assert.Empty(Ways(game, Spell("{U}{U}{U}"), ""));
        var spell = Spend(game, Spell("{U}{U}"), "");
        Assert.Equal("Battlefield,Graveyard", Zones(game, spell, it));
    }

    [Fact]
    public void Glittering_Stockpile_pays_with_its_stash()
    {
        var game = Start(out var me);
        var it = Put(game, "Glittering Stockpile");
        Count(game, it, "stash", 3);
        ObjectId Spell(string cost) => Held(game, Body("Spell", cost: cost));
        Assert.Empty(Ways(game, Spell("{U}{U}{U}{U}"), ""));
        var spell = Spend(game, Spell("{U}{U}{U}"), "");
        Assert.Equal("Battlefield,Graveyard", Zones(game, spell, it));
    }

    [Fact]
    public void Beastmaster_Ascension_counts_attackers_to_seven()
    {
        var game = Start(out var me);
        var it = Play(game, "Beastmaster Ascension", "{2}{G}");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Fight(game, [mine, other]);
        Assert.Equal(2, Counters(game, it, "quest"));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(2, Counters(game, it, "quest"));
        Count(game, it, "quest", 4);
        Assert.Equal("2/2 2/2 2/2", PTs(game, mine, other, foe));
        Turn(game, P0);
        me.Want(yes: false);
        Fight(game, [mine]);
        Assert.Equal("2/2", PT(game, mine));
        me.Want();
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal((7, "7/7 7/7 2/2"), (Counters(game, it, "quest"), PTs(game, mine, other, foe)));
        Count(game, it, "quest", -1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Quest_for_the_Goblin_Lord_counts_Goblins_to_five()
    {
        var game = Start(out var me);
        var it = Play(game, "Quest for the Goblin Lord", "{R}");
        var bear = Arrives(game, Body("Mine"));
        var foe = Arrives(game, Body("Foe", type: "Goblin"), P1);
        Assert.Equal(0, Counters(game, it, "quest"));
        for (var i = 0; i < 4; i++) Arrives(game, Body("Goblin", type: "Goblin"));
        me.Want(yes: false);
        Arrives(game, Body("Goblin", type: "Goblin"));
        Assert.Equal((4, "2/2"), (Counters(game, it, "quest"), PT(game, bear)));
        me.Want();
        var goblin = Arrives(game, Body("Goblin", type: "Goblin"));
        Assert.Equal((5, "4/2 4/2 2/2"), (Counters(game, it, "quest"), PTs(game, bear, goblin, foe)));
    }

    [Fact]
    public void Nykthos_Paragon_turns_life_into_counters_once_each_turn()
    {
        var game = Start(out var me);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Nykthos Paragon", "{4}{W}{W}");
        Cast(game, "Angel's Mercy", P1);
        me.Want(yes: false);
        Cast(game, "Angel's Mercy");
        Assert.Equal("0 0 0", Counts(game, it, mine, foe));
        me.Want();
        Cast(game, "Angel's Mercy");
        Assert.Equal("7 7 0", Counts(game, it, mine, foe));
        Cast(game, "Angel's Mercy");
        Assert.Equal("7 7 0", Counts(game, it, mine, foe));
        Next(game, P1);
        Cast(game, "Angel's Mercy");
        Assert.Equal("14 14 0", Counts(game, it, mine, foe));
    }

    [Fact]
    public void Retaliator_Griffin_grows_by_the_damage_opponents_sources_deal()
    {
        var game = Start(out var me, "P0", new Do("P0"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Retaliator Griffin", "{1}{R}{G}{W}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, mine, P0, 2);
        Cast(game, "Shock");
        Hit(game, foe, mine, 1);
        Hit(game, mine, P1, 2);
        Assert.Equal(0, Counters(game, it));
        Hit(game, foe, P0, 3);
        Cast(game, "Shock", P1);
        Assert.Equal(5, Counters(game, it));
        me.Want(yes: false);
        Hit(game, foe, P0, 3);
        Assert.Equal(5, Counters(game, it));
    }

    [Fact]
    public void Blood_Hound_grows_with_damage_to_you_and_calms_at_your_end_step()
    {
        var game = Start(out var me, "P0");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Blood Hound", "{2}{R}");
        Hit(game, foe, P1, 3);
        Hit(game, foe, mine, 1);
        Assert.Equal(0, Counters(game, it));
        Hit(game, mine, P0, 2);
        Hit(game, foe, P0, 3);
        me.Want(yes: false);
        Hit(game, foe, P0, 3);
        Assert.Equal("6/6", PT(game, it));
        Count(game, it, "charge", 1);
        Count(game, mine, "+1/+1", 1);
        Begin(game, Step.End, P1);
        Assert.Equal(5, Counters(game, it));
        Begin(game, Step.End);
        Assert.Equal((0, 1, 1), (Counters(game, it), Counters(game, it, "charge"), Counters(game, mine)));
    }

    [Theory]
    [InlineData("{1}{W}", 1, true, 1, 1)]
    [InlineData("{1}{G}", 0, true, 2, 0)]
    [InlineData("{1}{G}", 0, false, 2, 1)]
    public void Medicine_Runner_takes_one_counter_of_the_chosen_kind(string mana, int plusses, bool yes, int plus, int charge)
    {
        var game = Start(out var me);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 1);
        me.Want("Foe", number: plusses, yes: yes);
        var card = Held(game, "Medicine Runner");
        Assert.Empty(Ways(game, card, "{1}{U}"));
        Spend(game, card, mana);
        Assert.Equal((plus, charge), (Counters(game, foe), Counters(game, foe, "charge")));
    }

    [Fact]
    public void Medicine_Runner_may_heal_a_land()
    {
        var game = Start(out var me, "Forest");
        var land = Put(game, "Forest");
        Count(game, land, "blight", 2);
        Spend(game, "Medicine Runner", "{1}{W}");
        Assert.Equal(1, Counters(game, land, "blight"));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard")]
    [InlineData(false, "Battlefield,Battlefield")]
    public void Predatory_Nightstalker_has_the_opponent_choose_what_is_lost(bool yes, string zones)
    {
        var game = Start(out var me, "Strong|P1", new Do("Weak"), yes);
        var (strong, weak, mine) = (Foe(game, "Strong", 6, 6), Foe(game, "Weak"), Mine(game));
        Play(game, "Predatory Nightstalker", "{3}{B}{B}");
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, strong, weak), In(game, mine)));
    }

    // ---- "You may search your library, reveal it, then shuffle and put that card on top" ----

    [Theory]
    [InlineData("Compass Gnome", "{2}", "Tower|Ridge|Island", true, "Ridge")]
    [InlineData("Compass Gnome", "{2}", "Tower|Island|Ridge", true, "Island")]
    [InlineData("Compass Gnome", "{2}", "Ridge", false, "First")]
    [InlineData("Forerunner of the Coalition", "{2}{B}", "Comer|Sailor|Island", true, "Sailor")]
    [InlineData("Forerunner of the Coalition", "{2}{B}", "Sailor", false, "First")]
    [InlineData("Treefolk Harbinger", "{G}", "Comer|Sailor|Island|Oak", true, "Oak")]
    [InlineData("Treefolk Harbinger", "{G}", "Comer|Ridge|Grove", true, "Grove")]
    [InlineData("Treefolk Harbinger", "{G}", "Oak", false, "First")]
    public void Something_searches_for_a_card_and_puts_it_on_top(string card, string cost, string wants, bool yes, string top)
    {
        var game = Start(out var me, wants, yes: yes);
        foreach (var body in new[] { Body("Oak", type: "Treefolk"), Body("Sailor", type: "Pirate"), Body("Comer"), Named("Island"), Body("Tower", type: "", types: "Land"), Body("Ridge", type: "Cave", types: "Land"), Body("Grove", type: "Forest", types: "Land") })
            Put(game, body, P0, Zone.Library);
        Top(game, Body("First"));
        var count = Library(game);
        Play(game, card, cost);
        Assert.Equal((top, count, 0, yes), (TopOf(game, 1), Library(game), Hand(game), game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(game.P0().Library[0]))));
    }

    [Fact]
    public void Forerunner_of_the_Coalition_drains_for_each_other_Pirate()
    {
        var game = Start(out var me);
        Play(game, "Forerunner of the Coalition", "{2}{B}");
        Arrives(game, Body("Theirs", type: "Pirate"), P1);
        Arrives(game, Body("Mine"));
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Body("Sailor", type: "Pirate"));
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Momir_Vig_fetches_for_green_and_draws_for_blue_creatures()
    {
        var game = Start(out var me, "Giant Growth|Wanted");
        var wanted = Put(game, Body("Wanted"), P0, Zone.Library);
        Put(game, "Giant Growth", P0, Zone.Library);
        Play(game, "Momir Vig, Simic Visionary", "{3}{G}{U}");
        Cast(game, Creature("Blue", cost: "{U}"));
        Assert.Equal((0, "Forest", true), (Hand(game), TopOf(game, 1), game.State.Object(game.P0().Library[0]).IsKnownTo(P1)));
        Cast(game, Creature("Red", cost: "{R}"));
        Cast(game, "Think Twice");
        Assert.Equal((1, "Forest"), (Hand(game), TopOf(game, 1)));
        game.Discard(P0, game.P0().Hand[0]);
        me.Want("Wanted", yes: false);
        Cast(game, Creature("Green", cost: "{G}"));
        Assert.Equal("Forest", TopOf(game, 1));
        me.Want("Giant Growth|Wanted");
        Cast(game, Creature("Green", cost: "{G}"));
        Assert.Equal((0, "Wanted"), (Hand(game), TopOf(game, 1)));
        Cast(game, Creature("Blue", cost: "{U}"));
        Assert.Equal((1, Zone.Hand), (Hand(game), In(game, wanted)));
    }

    [Theory]
    [InlineData("Beast", true, "1 4/3 Green Artifact Creature Beast")]
    [InlineData("Bird", true, "1 4/3 Green Artifact Creature Bird")]
    [InlineData("Bear", true, "")]
    [InlineData("Beast", false, "")]
    public void Tawnos_copies_a_Beast_or_Bird_as_an_artifact(string type, bool yes, string made)
    {
        var game = Start(out var me, yes: yes);
        Play(game, "Tawnos, the Toymaker", "{3}{G}{U}");
        var comer = Cast(game, Creature("Comer", 4, 3, type));
        Assert.Equal((made, $"4/3 Green Creature {type}"), (Made(game), Looks(game, comer)));
        var theirs = Made(game);
        Next(game, P1);
        Cast(game, Creature("Theirs", type: "Beast"), P1);
        Assert.Equal((theirs, ""), (Made(game), Made(game, P1)));
    }

    // ---- Life and death, hand and library ----

    [Theory]
    [InlineData("Spell|Big", true, "Battlefield", true)]
    [InlineData("Spell|Big", false, "Hand", false)]
    [InlineData("Tel-Jilad Chosen", true, "Hand", false)]
    public void Deathrender_brings_the_next_bearer_when_one_dies(string wants, bool yes, string zone, bool worn)
    {
        var game = Start(out var me, "Mine");
        var mine = Mine(game);
        var it = Play(game, "Deathrender", "{4}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, "4/4"), (Worn(game, it), PT(game, mine)));
        var (big, shock, chosen) = (Held(game, Body("Big", 5, 5)), Held(game, "Shock"), Held(game, "Tel-Jilad Chosen"));
        me.Want(wants, yes: yes);
        Dies(game, mine);
        Assert.Equal((zone, Zone.Hand, wants == "Tel-Jilad Chosen" ? Zone.Battlefield : Zone.Hand), (Zones(game, big), In(game, shock), In(game, chosen)));
        Assert.Equal(worn ? big : null, Worn(game, it));
        if (worn) Assert.Equal("7/7", PT(game, big));
    }

    [Fact]
    public void Equipment_falls_off_what_gains_protection_from_artifacts()
    {
        var game = Start(out var me, "Mine");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var (sword, aura) = (Wear(game, "Short Sword", mine), Wear(game, "Holy Strength", mine));
        Assert.Equal("4/5", PT(game, mine));
        Cast(game, "Tel-Jilad Defiance");
        Assert.Equal((null, mine, "3/4"), (Worn(game, sword), Worn(game, aura), PT(game, mine)));
        me.Want("Other");
        Use(game, sword, "equip");
        Assert.Equal(other, Worn(game, sword));
    }

    [Theory]
    [InlineData(true, "C,A,B")]
    [InlineData(false, "A,B,C")]
    public void Mirris_Guile_reorders_three_cards_each_upkeep_of_yours(bool yes, string order)
    {
        var game = Start(out var me);
        me.Want(says: "C", yes: yes);
        foreach (var name in new[] { "D", "C", "B", "A" }) Top(game, Body(name));
        Play(game, "Mirri's Guile", "{G}");
        Turn(game, P1);
        Assert.Equal("A,B,C,D", TopOf(game, 4));
        Turn(game, P0);
        Assert.Equal((order + ",D", 0), (TopOf(game, 4), Hand(game)));
    }

    [Theory]
    [InlineData(5, true, 5, 2)]
    [InlineData(0, true, 0, 2)]
    [InlineData(5, false, 2, 0)]
    public void Knollspine_Dragon_trades_the_hand_for_the_damage_dealt(int dealt, bool yes, int hand, int buried)
    {
        var game = Start(out var me, yes: yes);
        var (mine, foe) = (Mine(game), Foe(game));
        Hit(game, mine, P1, 3);
        Next(game, P0);
        Hit(game, foe, P0, 4);
        Hit(game, mine, foe, 1);
        if (dealt > 0)
        {
            Hit(game, mine, P1, 2);
            Hit(game, foe, P1, dealt - 2, combat: false);
        }
        Held(game, "Forest");
        Held(game, "Shock");
        var it = Play(game, "Knollspine Dragon", "{5}{R}{R}");
        Assert.Equal((hand, buried, true), (Hand(game), Buried(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, "4/2")]
    [InlineData(false, "2/2")]
    public void Painsmith_sharpens_a_creature_for_an_artifact_spell(bool yes, string size)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var mine = Mine(game);
        Play(game, "Painsmith", "{1}{B}");
        Cast(game, Bear);
        Arrives(game, Stone());
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Deathtouch")));
        Cast(game, Stone());
        Assert.Equal((size, yes), (PT(game, mine), Has(game, mine, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Deathtouch")));
    }

    [Theory]
    [InlineData(0, true, 9)]
    [InlineData(18, true, 9)]
    [InlineData(18, false, 2)]
    public void Loxodon_Lifechanter_makes_life_of_toughness_and_size_of_life(int lost, bool yes, int life)
    {
        var game = Start(out var me, yes: yes);
        var (mine, foe) = (Mine(game, toughness: 3), Foe(game, toughness: 7));
        if (lost > 0) Hit(game, foe, P0, lost);
        var it = Play(game, "Loxodon Lifechanter", "{5}{W}");
        Assert.Equal($"{life}:20", Lives(game));
        Pay(game, it, "{5}{W}");
        Hit(game, foe, P0, 1);
        Assert.Equal($"{4 + life}/{6 + life} 2/3", PTs(game, it, mine));
        Next(game, P1);
        Assert.Equal("4/6", PT(game, it));
    }

    [Fact]
    public void Covetous_Castaway_mills_and_comes_back_as_Ghostly_Castigator()
    {
        const string name = "Covetous Castaway // Ghostly Castigator";
        var game = Start(out var me, "One|Two|Three|Four");
        var it = Play(game, name, "{1}{U}");
        Assert.Equal("1/3 Blue Creature Human", Looks(game, it));
        var library = Library(game);
        Dies(game, it);
        Assert.Equal((library - 3, 4), (Library(game), Buried(game)));
        ObjectId[] dead = [Dead(game, Body("One")), Dead(game, Body("Two")), Dead(game, Body("Three")), Dead(game, Body("Four"))];
        var theirs = Dead(game, Body("One"), P1);
        Assert.Empty(Ways(game, it, "{4}{U}", "with disturb"));
        Spend(game, it, "{3}{U}{U}", "with disturb");
        Assert.Equal(("3/4 Blue Creature Spirit", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal(("Library,Library,Library,Graveyard", Zone.Graveyard, library), (Zones(game, dead), In(game, theirs), Library(game)));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("One", true, "Library,Graveyard")]
    [InlineData("", true, "Graveyard,Graveyard")]
    [InlineData("One", false, "Graveyard,Graveyard")]
    public void Ghostly_Castigator_may_take_fewer_cards(string wants, bool yes, string zones)
    {
        var game = Start(out var me);
        me.Want(wants, yes: yes, few: true);
        var (one, two) = (Dead(game, Body("One")), Dead(game, Body("Two")));
        Spend(game, Dead(game, "Covetous Castaway // Ghostly Castigator"), "{3}{U}{U}", "with disturb");
        Assert.Equal(zones, Zones(game, one, two));
    }

    [Theory]
    [InlineData(0, true, true, Zone.Library)]
    [InlineData(0, false, true, Zone.Graveyard)]
    [InlineData(1, true, false, Zone.Library)]
    [InlineData(1, false, true, Zone.Graveyard)]
    public void Angel_of_Fury_may_be_shuffled_away_by_its_controller(int controller, bool yes, bool others, Zone zone)
    {
        var (mine, theirs) = controller == 0 ? (yes, others) : (others, yes);
        var game = Start(out var me, yes: mine, second: new Do(yes: theirs));
        var it = Play(game, "Angel of Fury", "{4}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        if (controller == 1) game.Emit(new ControlChanged(it, P1));
        var library = Library(game);
        Dies(game, it);
        Assert.Equal((zone, library + (zone == Zone.Library ? 1 : 0)), (In(game, it), Library(game)));
        if (zone == Zone.Library) Assert.NotEqual("Angel of Fury", TopOf(game, 1));
    }

    [Fact]
    public void Fluxcharger_switches_its_size_for_instants_and_sorceries()
    {
        var game = Start(out var me, "Fluxcharger");
        var it = Play(game, "Fluxcharger", "{2}{U}{R}");
        Cast(game, Bear);
        Cast(game, "Think Twice", P1);
        Assert.Equal(("1/5", true), (PT(game, it), Has(game, it, "Flying")));
        Cast(game, "Giant Growth");
        Assert.Equal("8/4", PT(game, it));
        me.Want("Fluxcharger", yes: false);
        Cast(game, "Divination");
        Assert.Equal("8/4", PT(game, it));
        me.Want("Fluxcharger");
        Cast(game, "Divination");
        Assert.Equal("4/8", PT(game, it));
        Cast(game, "Divination");
        Next(game, P1);
        Assert.Equal("1/5", PT(game, it));
    }

    // ---- "You may tap" ----

    [Theory]
    [InlineData("Foe|Next|Last", true, "TTu")]
    [InlineData("Foe", true, "Tuu")]
    [InlineData("Foe|Next|Last", false, "uuu")]
    public void Cho_Arrim_Bruiser_taps_up_to_two_creatures(string wants, bool yes, string taps)
    {
        var game = Start(out var me, wants, yes: yes);
        var (foe, next, last) = (Foe(game), Foe(game, "Next"), Foe(game, "Last"));
        var it = Play(game, "Cho-Arrim Bruiser", "{5}{W}");
        Fight(game, [it], (foe, it));
        Assert.Equal((taps, yes ? 17 : 20), (Taps(game, foe, next, last), Life(game, P1)));
    }

    [Theory]
    [InlineData(1, true, "3/3", "Tu")]
    [InlineData(1, false, "3/3", "uu")]
    [InlineData(2, true, "2/2", "uu")]
    public void Angelic_Benediction_exalts_a_lone_attacker_and_taps_a_creature(int attackers, bool yes, string size, string taps)
    {
        var game = Start(out var me, "Foe", yes: yes);
        Play(game, "Angelic Benediction", "{3}{W}");
        var (mine, other, foe, next) = (Mine(game), Mine(game, "Other"), Foe(game), Foe(game, "Next"));
        Fight(game, attackers == 1 ? [mine] : [mine, other]);
        Assert.Equal((size, taps), (PT(game, mine), Taps(game, foe, next)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("2/2", "u"), (PT(game, foe), Taps(game, next)));
    }

    [Theory]
    [InlineData(true, "Tu", 18)]
    [InlineData(false, "uu", 20)]
    public void Alaborn_Cavalier_taps_a_creature_as_it_attacks(bool yes, string taps, int life)
    {
        var game = Start(out var me, "Foe", yes: yes);
        var (foe, next) = (Foe(game), Foe(game, "Next"));
        var it = Play(game, "Alaborn Cavalier", "{2}{W}{W}");
        Fight(game, [it], (foe, it));
        Assert.Equal((taps, life), (Taps(game, foe, next), Life(game, P1)));
    }

    [Theory]
    [InlineData("Binding Mummy", "{1}{W}", "Plains|Foe", "uTu")]
    [InlineData("Binding Mummy", "{1}{W}", "Plains|Stone", "uuT")]
    [InlineData("Lumengrid Sentinel", "{2}{U}", "Plains|Foe", "Tuu")]
    public void Something_taps_when_its_kind_enters(string card, string cost, string wants, string taps)
    {
        var mummy = card == "Binding Mummy";
        var game = Start(out var me, wants);
        var (land, foe, stone) = (Put(game, "Plains", P1), Foe(game), Put(game, Stone(), P1));
        var it = Play(game, card, cost);
        Assert.Equal(!mummy, Has(game, it, "Flying"));
        var kind = mummy ? Body("Comer", type: "Zombie") : Stone("Comer");
        Arrives(game, kind, P1);
        Arrives(game, Body("Other"));
        me.Want(wants, yes: false);
        Arrives(game, kind);
        Assert.Equal("uuu", Taps(game, land, foe, stone));
        me.Want(wants);
        Arrives(game, kind);
        Assert.Equal(taps, Taps(game, land, foe, stone));
    }

    [Fact]
    public void Choking_Tethers_taps_four_or_one()
    {
        var game = Start(out var me, "A|B|C|D|E");
        var all = "ABCDE".Select(x => Foe(game, x.ToString())).ToArray();
        Cycle(game, "Choking Tethers", "{1}{U}");
        Assert.Equal("Tuuuu", Taps(game, all));
        me.Want("E", yes: false);
        Cycle(game, "Choking Tethers", "{1}{U}");
        Assert.Equal("Tuuuu", Taps(game, all));
        me.Want("B|C|D|E|A");
        Play(game, "Choking Tethers", "{3}{U}");
        Assert.Equal("TTTTT", Taps(game, all));
        Turn(game, P1);
        me.Want("B|C", few: true);
        Play(game, "Choking Tethers", "{3}{U}");
        Assert.Equal("uTTuu", Taps(game, all));
    }

    // ---- "You may tap or untap" ----

    [Fact]
    public void Derevi_taps_and_untaps_as_it_enters_and_as_creatures_connect()
    {
        var game = Start(out var me, "Plains");
        var (land, mine, other, foe) = (Put(game, "Plains", P1), Mine(game), Mine(game, "Other"), Foe(game));
        var it = Play(game, "Derevi, Empyrial Tactician", "{G}{W}{U}");
        Assert.Equal(("T", true), (Taps(game, land), Has(game, it, "Flying")));
        me.Want("Mine", says: "Untap");
        Fight(game, [mine, it], (foe, it));
        Assert.Equal("uTT", Taps(game, mine, it, land));
        game.Emit(new Tapped(mine));
        Hit(game, foe, P1, 1);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal("T", Taps(game, mine));
        me.Want("Mine", says: "Untap", yes: false);
        Hit(game, other, P1, 1);
        Assert.Equal("T", Taps(game, mine));
    }

    [Theory]
    [InlineData("Plains", "Tap", "Foe", "Untap", true, "TT", "Tu")]
    [InlineData("Foe", "Untap", "Plains", "Tap", true, "uu", "Tu")]
    [InlineData("Plains", "Tap", "Foe", "Untap", false, "uT", "uT")]
    public void Esper_Sojourners_taps_or_untaps_cycled_or_dead(string first, string does, string second, string then, bool yes, string cycled, string dead)
    {
        var game = Start(out var me);
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        game.Emit(new Tapped(foe));
        me.Want(first, says: does, yes: yes);
        Cycle(game, "Esper Sojourners", "{2}{U}");
        Assert.Equal(cycled, Taps(game, land, foe));
        me.Want(second, says: then, yes: yes);
        var it = Play(game, "Esper Sojourners", "{W}{U}{B}");
        Assert.Equal(("2/3", cycled), (PT(game, it), Taps(game, land, foe)));
        Dies(game, it);
        Assert.Equal(dead, Taps(game, land, foe));
    }

    [Fact]
    public void Inverted_Iceberg_is_crafted_into_a_Titan_that_taps_or_untaps()
    {
        var game = Start(out var me, "Stone");
        var library = Library(game);
        var it = Play(game, "Inverted Iceberg // Iceberg Titan", "{1}{U}");
        Assert.Equal((library - 2, 1, 1), (Library(game), Buried(game), Hand(game)));
        Assert.False(Offered(game, it, "{4}{U}{U}", "craft"));
        var stone = Put(game, Stone(), P0);
        Pay(game, it, "{4}{U}{U}", "craft");
        Assert.Equal(("6/6 Blue Artifact Creature Golem", Zone.Exile), (Looks(game, it), In(game, stone)));
        game.Emit(new SummoningSicknessCleared(P0));
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        me.Want("Plains|Foe", says: "Tap");
        Fight(game, [it], (foe, it));
        Assert.Equal(("uT", 14), (Taps(game, land, foe), Life(game, P1)));
        Turn(game, P0);
        me.Want("Iceberg Titan", says: "Untap");
        Fight(game, [it]);
        Assert.Equal("u", Taps(game, it));
        Turn(game, P0);
        me.Want("Iceberg Titan", says: "Untap", yes: false);
        Fight(game, [it]);
        Assert.Equal("T", Taps(game, it));
    }

    [Theory]
    [InlineData("Foe", "Tap", true, "TTu")]
    [InlineData("Plains|Mine", "Untap", true, "uuu")]
    [InlineData("Foe", "Tap", false, "uTu")]
    public void Bounding_Krasis_arrives_in_their_turn_and_taps_or_untaps_a_creature(string wants, string says, bool yes, string taps)
    {
        var game = Start(out var me);
        var (foe, mine, land) = (Foe(game), Mine(game), Put(game, "Plains", P1));
        Next(game, P1);
        game.Emit(new Tapped(mine));
        me.Want(wants, says: says, yes: yes);
        Spend(game, "Bounding Krasis", "{1}{G}{U}");
        Assert.Equal(taps, Taps(game, foe, mine, land));
    }

    [Theory]
    [InlineData("Tap", true, "T")]
    [InlineData("Untap", true, "u")]
    [InlineData("Tap", false, "u")]
    public void Coral_Trickster_taps_or_untaps_as_it_is_turned_up(string says, bool yes, string taps)
    {
        var game = Start(out var me);
        me.Want("Plains", says: says, yes: yes);
        var land = Put(game, "Plains", P1);
        Play(game, "Coral Trickster", "{1}{U}");
        Assert.Equal("u", Taps(game, land));
        if (says == "Untap") game.Emit(new Tapped(land));
        var it = Morph(game, "Coral Trickster", "{U}");
        Assert.Equal(("2/1", taps), (PT(game, it), Taps(game, land)));
    }

    [Fact]
    public void Tidal_Force_moves_a_permanent_each_upkeep()
    {
        var game = Start(out var me);
        me.Want("Plains", says: "Tap");
        var land = Put(game, "Plains", P1);
        Play(game, "Tidal Force", "{5}{U}{U}{U}");
        Turn(game, P0);
        Assert.Equal("T", Taps(game, land));
        game.Emit(new Untapped(land));
        Turn(game, P1);
        Assert.Equal("T", Taps(game, land));
        me.Want("Plains", says: "Untap");
        Turn(game, P0);
        Assert.Equal("u", Taps(game, land));
        me.Want("Plains", says: "Tap", yes: false);
        Turn(game, P0);
        Assert.Equal("u", Taps(game, land));
    }

    [Fact]
    public void Merrow_Reejerey_leads_Merfolk_and_their_spells_move_a_permanent()
    {
        var game = Start(out var me);
        me.Want("Plains", says: "Tap");
        var (land, fish, theirs, bear) = (Put(game, "Plains", P1), Mine(game, type: "Merfolk"), Foe(game, type: "Merfolk"), Mine(game));
        var it = Play(game, "Merrow Reejerey", "{2}{U}");
        Assert.Equal("2/2 3/3 2/2 2/2", PTs(game, it, fish, theirs, bear));
        Cast(game, Bear);
        Arrives(game, Body("Comer", type: "Merfolk"));
        Assert.Equal("u", Taps(game, land));
        Cast(game, Creature("Comer", type: "Merfolk"));
        Assert.Equal("T", Taps(game, land));
        me.Want("Plains", says: "Untap", yes: false);
        Cast(game, Creature("Comer", type: "Merfolk"));
        Assert.Equal("T", Taps(game, land));
        me.Want("Plains", says: "Untap");
        Cast(game, Creature("Comer", type: "Merfolk"));
        Assert.Equal("u", Taps(game, land));
    }

    [Fact]
    public void Teller_of_Tales_moves_a_creature_for_Spirits_and_Arcane()
    {
        var game = Start(out var me);
        me.Want("Plains|Foe", says: "Tap");
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        Assert.True(Has(game, Play(game, "Teller of Tales", "{3}{U}{U}"), "Flying"));
        Cast(game, Bear);
        Cast(game, "Divination");
        Assert.Equal("uu", Taps(game, land, foe));
        Cast(game, Creature("Comer", type: "Spirit"));
        Assert.Equal("uT", Taps(game, land, foe));
        me.Want("Foe|P1", says: "Untap");
        Cast(game, "Lava Spike");
        Assert.Equal("uu", Taps(game, land, foe));
        me.Want("Foe|P1", says: "Tap", yes: false);
        Cast(game, "Lava Spike");
        Assert.Equal("uu", Taps(game, land, foe));
    }

    [Fact]
    public void Component_Collector_brings_the_day_and_moves_a_permanent_at_each_change()
    {
        var game = Start(out var me);
        me.Want("Plains|Foe", says: "Tap");
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        Assert.Null(game.State.DayNight);
        Play(game, "Component Collector", "{2}{U}");
        Assert.Equal(("Day", "uu"), (game.State.DayNight, Taps(game, land, foe)));
        game.PlayTurn(P1);
        Assert.Equal(("Day", "u"), (game.State.DayNight, Taps(game, land)));
        game.PlayTurn(P0);
        Assert.Equal(("Night", "uT"), (game.State.DayNight, Taps(game, land, foe)));
        me.Want("Foe", says: "Untap");
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal("u", Taps(game, foe));
        me.Want("Foe", says: "Tap", yes: false);
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal("u", Taps(game, foe));
    }

    [Fact]
    public void Component_Collector_keeps_the_night_that_is()
    {
        var game = Start(out var me, "Foe");
        game.SetDayNight("Night");
        var foe = Foe(game);
        Play(game, "Component Collector", "{2}{U}");
        Assert.Equal(("Night", "u"), (game.State.DayNight, Taps(game, foe)));
    }

    [Fact]
    public void Stinging_Lionfish_moves_a_permanent_for_the_first_spell_in_their_turn()
    {
        var game = Start(out var me);
        me.Want("Plains|Foe", says: "Tap");
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        Play(game, "Stinging Lionfish", "{1}{U}");
        Cast(game, "Think Twice");
        Next(game, P0);
        Cast(game, "Think Twice");
        Assert.Equal("uu", Taps(game, land, foe));
        Next(game, P1);
        Cast(game, "Think Twice", P1);
        Assert.Equal("uu", Taps(game, land, foe));
        Cast(game, "Think Twice");
        Assert.Equal("uT", Taps(game, land, foe));
        me.Want("Foe", says: "Untap");
        Cast(game, "Think Twice");
        Assert.Equal("uT", Taps(game, land, foe));
        Next(game, P1);
        Cast(game, "Think Twice");
        Assert.Equal("uu", Taps(game, land, foe));
        Next(game, P1);
        me.Want("Foe", says: "Tap", yes: false);
        Cast(game, "Think Twice");
        Assert.Equal("uu", Taps(game, land, foe));
    }

    // ---- "You may transform", "you may untap" ----

    [Fact]
    public void Geier_Reach_Bandit_turns_by_night_and_turns_others()
    {
        const string name = "Geier Reach Bandit // Vildin-Pack Alpha";
        var game = Start(out var me);
        var it = Play(game, name, "{2}{R}");
        Assert.Equal(("3/2 Red Creature Human Rogue Werewolf", true), (Looks(game, it), Has(game, it, "Haste")));
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P0);
        Assert.Equal(("4/3 Red Creature Werewolf", false), (Looks(game, it), Has(game, it, "Haste")));
        var another = Arrives(game, Named(name));
        Assert.Equal("4/3 Red Creature Werewolf", Looks(game, another));
        var theirs = Arrives(game, Named(name), P1);
        me.Want(yes: false);
        var left = Arrives(game, Named(name));
        Assert.Equal("3/2 3/2", PTs(game, theirs, left));
        Cast(game, "Ornithopter");
        Turn(game, P1);
        Assert.Equal("4/3 4/3 3/2", PTs(game, it, another, left));
        Cast(game, "Ornithopter", P1);
        Cast(game, "Ornithopter", P1);
        Turn(game, P0);
        Assert.Equal("3/2 3/2", PTs(game, it, another));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dowsing_Dagger_finds_the_Lost_Vale(bool yes)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var mine = Mine(game);
        var it = Play(game, "Dowsing Dagger // Lost Vale", "{2}");
        Assert.Equal(("2 0/2 Green Creature Plant", ""), (Made(game, P1), Made(game)));
        var plants = Tokens(game, P1);
        Assert.All(plants, x => Assert.True(Has(game, x.Id, "Defender")));
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, "4/3"), (Worn(game, it), PT(game, mine)));
        Fight(game, [mine], (plants[0].Id, mine));
        Assert.Equal("Colorless Artifact Equipment", Looks(game, it));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal((16, yes ? "Colorless Land" : "Colorless Artifact Equipment", yes ? "2/2" : "4/3"), (Life(game, P1), Looks(game, it), PT(game, mine)));
        if (!yes) return;
        Assert.Equal((null, "BGRUW"), (Worn(game, it), TapsFor(game, it)));
        ObjectId Spell(string cost) => Held(game, Body("Spell", cost: cost));
        Assert.Empty(Ways(game, Spell("{U}{R}{R}"), ""));
        Assert.Empty(Ways(game, Spell("{U}{U}{U}{U}"), ""));
        Combat(game, Step.Main2, []);
        Spend(game, Spell("{U}{U}{U}"), "");
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void Thraben_Sentry_becomes_a_Militia_when_a_comrade_dies()
    {
        var game = Start(out var me);
        var it = Play(game, "Thraben Sentry // Thraben Militia", "{3}{W}");
        Assert.Equal(("2/2 White Creature Human Soldier", true), (Looks(game, it), Has(game, it, "Vigilance")));
        Dies(game, Foe(game));
        me.Want(yes: false);
        Dies(game, Mine(game));
        Assert.Equal("2/2", PT(game, it));
        me.Want();
        Dies(game, Mine(game));
        Assert.Equal(("5/4 White Creature Human Soldier", true, false), (Looks(game, it), Has(game, it, "Trample"), Has(game, it, "Vigilance")));
        Dies(game, Mine(game));
        Assert.Equal("5/4", PT(game, it));
    }

    [Theory]
    [InlineData(true, "uT")]
    [InlineData(false, "TT")]
    public void Beacon_Hawk_untaps_a_creature_as_it_connects(bool yes, string taps)
    {
        var game = Start(out var me, "Mine", yes: yes);
        var mine = Mine(game);
        var it = Play(game, "Beacon Hawk", "{1}{W}");
        game.Emit(new Tapped(mine));
        Pay(game, it, "{W}");
        Assert.Equal(("1/2", true), (PT(game, it), Has(game, it, "Flying")));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("T", Taps(game, mine));
        Fight(game, [it]);
        Assert.Equal((taps, 18), (Taps(game, mine, it), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Dross_Scorpion_untaps_an_artifact_when_an_artifact_creature_dies()
    {
        var game = Start(out var me, "Mine|Stone");
        var (mine, stone) = (Mine(game), Put(game, Stone(), P0));
        var it = Play(game, "Dross Scorpion", "{4}");
        void Tap()
        {
            game.Emit(new Tapped(mine));
            game.Emit(new Tapped(stone));
        }
        Tap();
        Dies(game, Mine(game, "Other"));
        Dies(game, Put(game, Stone("Other"), P0));
        me.Want("Stone", yes: false);
        Dies(game, Put(game, "Ornithopter", P1));
        Assert.Equal("TT", Taps(game, mine, stone));
        me.Want("Mine|Stone");
        Dies(game, Put(game, "Ornithopter", P1));
        Assert.Equal("Tu", Taps(game, mine, stone));
        Tap();
        Dies(game, it);
        Assert.Equal("Tu", Taps(game, mine, stone));
    }

    [Fact]
    public void Mirran_Spy_untaps_a_creature_for_an_artifact_spell()
    {
        var game = Start(out var me, "Stone|Mine");
        var (mine, stone) = (Mine(game), Put(game, Stone(), P0));
        Assert.True(Has(game, Play(game, "Mirran Spy", "{2}{U}"), "Flying"));
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(stone));
        Cast(game, Bear);
        Arrives(game, Stone("Other"));
        me.Want("Mine", yes: false);
        Cast(game, "Ornithopter");
        Assert.Equal("TT", Taps(game, mine, stone));
        me.Want("Stone|Mine");
        Cast(game, "Ornithopter");
        Assert.Equal("uT", Taps(game, mine, stone));
    }

    [Theory]
    [InlineData(5, true, "Battlefield", 1)]
    [InlineData(4, true, "Graveyard", 5)]
    [InlineData(5, false, "Graveyard", 6)]
    public void Jokulmorder_wants_five_lands_and_wakes_for_Islands(int lands, bool yes, string zone, int kept)
    {
        var game = Start(out var me, yes: yes);
        ObjectId[] all = [.. Enumerable.Range(0, lands).Select(_ => Put(game, "Plains"))];
        foreach (var land in all) game.Emit(new Tapped(land));
        var it = Play(game, "Jokulmorder", "{4}{U}{U}{U}");
        Assert.Equal((zone, kept - 1), (Zones(game, it), On(game, "Plains")));
        if (zone != "Battlefield") return;
        Assert.Equal(("T", true), (Taps(game, it), Has(game, it, "Trample")));
        Turn(game, P0);
        Assert.Equal("T", Taps(game, it));
        Put(game, "Island");
        PlayLand(game, "Forest");
        Assert.Equal("T", Taps(game, it));
        Turn(game, P0);
        me.Want(yes: false);
        PlayLand(game, "Island");
        Assert.Equal("T", Taps(game, it));
        Turn(game, P0);
        me.Want();
        PlayLand(game, "Island");
        Assert.Equal("u", Taps(game, it));
    }

    [Fact]
    public void Dormant_Gomazoa_wakes_when_its_player_is_the_target_of_a_spell()
    {
        var game = Start(out var me, "P0", new Do("P0"));
        var it = Play(game, "Dormant Gomazoa", "{1}{U}{U}");
        Assert.Equal(("T", true), (Taps(game, it), Has(game, it, "Flying")));
        Turn(game, P0);
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        Use(game, pinger, by: P1);
        me.Want("P1");
        Cast(game, "Shock");
        Assert.Equal("T", Taps(game, it));
        me.Want(yes: false);
        Cast(game, "Shock", P1);
        Assert.Equal("T", Taps(game, it));
        me.Want();
        Cast(game, "Shock", P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("u", 17), (Taps(game, it), Life(game)));
        game.Emit(new Tapped(it));
        Settle(game);
        me.Want("P0");
        Cast(game, "Shock");
        Assert.Equal("u", Taps(game, it));
    }

    [Theory]
    [InlineData(1, 1, "20:20")]
    [InlineData(1, 0, "18:20")]
    [InlineData(0, 0, "18:20")]
    public void Amulet_of_Safekeeping_counters_what_an_opponent_aims_at_its_player(int whose, int countered, string lives)
    {
        var game = Start(out var me, "P0", new Do("P0", yes: countered == 0));
        Put(game, "Amulet of Safekeeping");
        Cast(game, "Shock", new PlayerId(whose));
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Summoning_Station_makes_Pinchers_and_wakes_for_lost_artifacts()
    {
        var game = Start(out var me);
        var it = Play(game, "Summoning Station", "{7}");
        Pay(game, it, "{T}");
        Assert.Equal("1 2/2 Colorless Creature Pincher", Made(game));
        Dies(game, Mine(game));
        game.Discard(P0, Held(game, Stone()));
        me.Want(yes: false);
        Dies(game, Put(game, Stone(), P1));
        Assert.Equal("T", Taps(game, it));
        me.Want();
        Dies(game, Put(game, Stone(), P1));
        Assert.Equal("u", Taps(game, it));
    }

    [Fact]
    public void Pristine_Angel_is_safe_while_untapped_and_wakes_for_its_players_spells()
    {
        var game = Start(out var me, "Pristine Angel", new Do("Pristine Angel"));
        var it = Play(game, "Pristine Angel", "{4}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, Foe(game), it, 2);
        Hit(game, Put(game, "Ornithopter", P1), it, 2);
        Assert.Equal(0, Damage(game, it));
        Hit(game, Foe(game, cost: "{2}"), it, 1);
        Assert.Equal(1, Damage(game, it));
        foreach (var creature in game.State.Battlefield.Where(x => x.Id != it).ToList()) game.MoveToZone(creature.Id, Zone.Exile);
        var murder = Held(game, "Murder", P1);
        Assert.Empty(Ways(game, murder, "{1}{B}{B}", by: P1));
        game.Emit(new Tapped(it));
        Hit(game, Foe(game), it, 1);
        Assert.Equal(2, Damage(game, it));
        Assert.NotEmpty(Ways(game, murder, "{1}{B}{B}", by: P1));
        me.Want(yes: false);
        Cast(game, "Ornithopter");
        Cast(game, "Think Twice", P1);
        Assert.Equal("T", Taps(game, it));
        me.Want();
        Spend(game, murder, "{1}{B}{B}", by: P1, settle: false);
        Cast(game, "Think Twice", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("u", Taps(game, it));
        Settle(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, murder));
    }

    [Fact]
    public void Ballynock_Trapper_taps_and_wakes_for_white_spells()
    {
        var game = Start(out var me, "Plains|Foe");
        var (land, foe) = (Put(game, "Plains", P1), Foe(game));
        var it = Play(game, "Ballynock Trapper", "{3}{W}");
        Pay(game, it, "{T}");
        Assert.Equal("uTT", Taps(game, land, foe, it));
        Cast(game, Bear);
        me.Want(yes: false);
        Cast(game, Creature("White", cost: "{W}"));
        Assert.Equal("T", Taps(game, it));
        me.Want();
        Cast(game, Creature("White", cost: "{W}"));
        Assert.Equal("u", Taps(game, it));
    }

    [Fact]
    public void Gelectrode_pings_and_wakes_for_instants_and_sorceries()
    {
        var game = Start(out var me, "P1");
        var it = Play(game, "Gelectrode", "{1}{U}{R}");
        Pay(game, it, "{T}");
        Assert.Equal((19, "0/1"), (Life(game, P1), PT(game, it)));
        Cast(game, Bear);
        Cast(game, "Think Twice", P1);
        me.Want(yes: false);
        Cast(game, "Divination");
        Assert.Equal("T", Taps(game, it));
        me.Want();
        Cast(game, "Divination");
        Assert.Equal("u", Taps(game, it));
        game.Emit(new Tapped(it));
        Cast(game, "Think Twice");
        Assert.Equal("u", Taps(game, it));
    }

    // ---- Each player's upkeep, and what shares a type ----

    [Fact]
    public void Braids_lets_each_player_put_a_permanent_down_in_their_upkeep()
    {
        var game = Start(out var me, "Shock|Glorious Anthem|Mine", new Do("Plains"));
        Play(game, "Braids, Conjurer Adept", "{2}{U}{U}");
        ObjectId[] mine = [Held(game, "Shock"), Held(game, "Glorious Anthem"), Held(game, Body("Mine"))];
        ObjectId[] theirs = [Held(game, Body("Foe"), P1), Held(game, "Plains", P1)];
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("Hand,Battlefield", "Hand,Hand,Hand", P1), (Zones(game, theirs), Zones(game, mine), game.State.Object(theirs[1]).Controller));
        Begin(game, Step.Main1, P1);
        Assert.True(CanCast(game, Held(game, "Plains", P1), P1));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Hand,Hand,Battlefield", Zones(game, mine));
        var stone = Held(game, Stone());
        me.Want(yes: false);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Hand, In(game, stone));
        me.Want();
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, stone));
    }

    [Fact]
    public void Ley_Line_lets_each_player_grow_a_creature_of_their_choice()
    {
        var game = Start(out var me, "Mine", new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Ley Line", "{3}{G}");
        Turn(game, P1);
        Assert.Equal("0 1", Counts(game, mine, foe));
        Turn(game, P0);
        Assert.Equal("1 1", Counts(game, mine, foe));
        me.Want("Mine", yes: false);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("1 2", Counts(game, mine, foe));
    }

    [Theory]
    [InlineData("Untap all", "uuuT")]
    [InlineData("Tap all", "TTTT")]
    public void Faces_of_the_Past_moves_all_that_share_a_type_with_the_dead(string says, string taps)
    {
        var game = Start(out var me);
        me.Want(says: says);
        Play(game, "Faces of the Past", "{2}{U}");
        ObjectId[] all = [Mine(game, type: "Goblin Scout"), Foe(game, type: "Goblin"), Foe(game, "Warrior", type: "Warrior"), Mine(game, "Bear")];
        game.Emit(new Tapped(all[1]));
        game.Emit(new Tapped(all[3]));
        Dies(game, Foe(game, "Dead", type: "Goblin Warrior"));
        Assert.Equal(taps, Taps(game, all));
    }

    [Theory]
    [InlineData("Jinxed Choker", "{3}", "charge")]
    [InlineData("Plague Boiler", "{1}{B}{G}", "plague")]
    public void An_artifact_gains_or_loses_a_counter_as_its_player_says(string card, string mana, string kind)
    {
        var game = Start(out var me);
        var it = Put(game, card);
        Count(game, it, kind, 1);
        me.Want(says: "Remove");
        Pay(game, it, mana);
        Assert.Equal(0, Counters(game, it, kind));
        me.Want(says: "Put");
        Pay(game, it, mana);
        Pay(game, it, mana);
        Assert.Equal(2, Counters(game, it, kind));
    }

    [Fact]
    public void Faces_of_the_Past_leaves_strangers_alone()
    {
        var game = Start(out var me);
        me.Want(says: "Tap");
        Play(game, "Faces of the Past", "{2}{U}");
        var (mine, foe) = (Mine(game, type: "Goblin"), Foe(game, type: "Elf"));
        Dies(game, Put(game, Stone(), P0));
        Dies(game, Foe(game, "Dead", type: "Orc"));
        Assert.Equal("uu", Taps(game, mine, foe));
    }

    // ---- Phasing out ----

    static string Out(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => game.State.Object(x) is { Zone: Zone.Battlefield, PhasedOut: true } ? "o" : "i"));

    [Fact]
    public void Guardian_of_Faith_hides_any_number_of_your_other_creatures()
    {
        var game = Start(out var me, "Foe|Mine|Other|Guardian of Faith", new Do("Mine"));
        var (mine, other, third, foe) = (Mine(game), Mine(game, "Other"), Mine(game, "Third"), Foe(game));
        var aura = Wear(game, "Holy Strength", mine);
        Count(game, mine, "+1/+1", 1);
        Next(game, P1);
        game.Emit(new Tapped(mine));
        var it = Spend(game, "Guardian of Faith", "{1}{W}{W}");
        Assert.Equal(("oooiii", true), (Out(game, mine, aura, other, third, foe, it), Has(game, it, "Vigilance")));
        Cast(game, "Pyroclasm", P1);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, mine, other, third, it));
        Turn(game, P1);
        Assert.Equal("ooo", Out(game, mine, aura, other));
        Turn(game, P0);
        Assert.Equal(("iii", "4/5", mine, "u"), (Out(game, mine, aura, other), PT(game, mine), Worn(game, aura), Taps(game, mine)));
        Fight(game, [mine]);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Guardian_of_Faith_may_hide_nobody()
    {
        var game = Start(out var me);
        me.Want(few: true);
        var mine = Mine(game);
        Play(game, "Guardian of Faith", "{1}{W}{W}");
        Assert.Equal("i", Out(game, mine));
    }

    [Fact]
    public void Taniwha_takes_turns_with_its_players_lands()
    {
        var game = Start(out var me);
        var it = Play(game, "Taniwha", "{3}{U}{U}");
        Assert.True(Has(game, it, "Trample"));
        ObjectId[] all = [Put(game, "Island"), Put(game, "Forest"), Mine(game), Put(game, "Plains", P1), it];
        Turn(game, P1);
        Assert.Equal("iiiii", Out(game, all));
        Turn(game, P0);
        Assert.Equal("iiiio", Out(game, all));
        Turn(game, P1);
        Assert.Equal("iiiio", Out(game, all));
        Turn(game, P0);
        Assert.Equal(("ooiii", false), (Out(game, all), Castable(game, Held(game, Body("Cheap", cost: "{G}")), "")));
        Turn(game, P1);
        Assert.Equal("ooiii", Out(game, all));
        Turn(game, P0);
        Assert.Equal("iiiio", Out(game, all));
    }

    [Fact]
    public void Crystal_Golem_hides_from_your_end_step_to_your_untap_step()
    {
        var game = Start();
        var it = Play(game, "Crystal Golem", "{4}");
        Begin(game, Step.End, P1);
        Assert.Equal("i", Out(game, it));
        Begin(game, Step.End);
        Assert.Equal("o", Out(game, it));
        Turn(game, P1);
        Assert.Equal("o", Out(game, it));
        Turn(game, P0);
        Assert.Equal(("i", "3/3"), (Out(game, it), PT(game, it)));
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dream_Fighter_vanishes_with_what_it_fights(bool attacks)
    {
        var game = Start();
        var it = Play(game, "Dream Fighter", "{2}{U}");
        var (foe, next) = (Foe(game), Foe(game, "Next"));
        if (attacks) Fight(game, [it], (foe, it));
        else
        {
            Turn(game, P1);
            Fight(game, [foe, next], (it, foe));
        }
        Assert.Equal(("ooi", attacks ? 20 : 18, 20), (Out(game, it, foe, next), Life(game), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("oii", Out(game, it, foe, next));
        Turn(game, P0);
        Assert.Equal(("iii", "00"), (Out(game, it, foe, next), $"{Damage(game, it)}{Damage(game, foe)}"));
        if (!attacks) return;
        Fight(game, [it], (foe, it), (next, it));
        Assert.Equal("ooo", Out(game, it, foe, next));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal(("iii", 19), (Out(game, it, foe, next), Life(game, P1)));
    }

    [Fact]
    public void Traveling_Plague_moves_on_as_the_dead_creatures_player_says()
    {
        var game = Start(out var me, "Foe", new Do("Mine"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, "Other"));
        var it = Play(game, "Traveling Plague", "{3}{B}{B}");
        Assert.Equal((foe, "2/2"), (Worn(game, it), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal((1, "1/1"), (Counters(game, it, "plague"), PT(game, foe)));
        Turn(game, P0);
        Assert.Equal((Zone.Graveyard, mine, 0, P1, "2/2 2/2"), (In(game, foe), Worn(game, it), Counters(game, it, "plague"), game.State.Object(it).Controller, PTs(game, mine, other)));
        me.Want("Other");
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal((other, P0, P0), (Worn(game, it), game.State.Object(it).Controller, game.State.Object(it).Owner));
    }

    // ---- What players return, exile and put into libraries ----

    [Fact]
    public void Parallax_Nexus_takes_cards_until_it_fades()
    {
        var game = Start(out var me, "Two", new Do("One|Two"));
        ObjectId[] hand = [Held(game, Body("Two"), P1), Held(game, Body("One"), P1), Held(game, Body("Three"), P1)];
        var it = Play(game, "Parallax Nexus", "{2}{B}");
        Assert.Equal(5, Counters(game, it, "fade"));
        OnlyAsASorcery(game, it, "");
        Assert.Equal(4, Counters(game, it, "fade"));
        Pay(game, it);
        Assert.Equal(("Hand,Exile,Hand", 3), (Zones(game, hand), Counters(game, it, "fade")));
        Pay(game, it);
        Assert.Equal("Exile,Exile,Hand", Zones(game, hand));
        Turn(game, P1);
        Assert.Equal(2, Counters(game, it, "fade"));
        Turn(game, P0);
        Turn(game, P0);
        Assert.Equal((0, Zone.Battlefield, false), (Counters(game, it, "fade"), In(game, it), Offered(game, it)));
        Turn(game, P0);
        Assert.Equal((Zone.Graveyard, "Hand,Hand,Hand"), (In(game, it), Zones(game, hand)));
    }

    [Fact]
    public void Sunken_Hope_returns_a_creature_of_the_players_choice_each_upkeep()
    {
        var game = Start(out var me, "Foe|Other", new Do("Next|Mine"));
        Play(game, "Sunken Hope", "{3}{U}{U}");
        ObjectId[] all = [Mine(game), Mine(game, "Other"), Foe(game), Foe(game, "Next")];
        Turn(game, P1);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Hand", Zones(game, all));
        var borrowed = Foe(game, "Borrowed");
        game.Emit(new ControlChanged(borrowed, P0));
        Turn(game, P0);
        Assert.Equal("Battlefield,Hand,Battlefield,Hand", Zones(game, all));
        me.Want("Borrowed");
        Turn(game, P0);
        Assert.Equal((Zone.Hand, 2, 1), (In(game, borrowed), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Mana_Breach_returns_a_land_of_the_caster()
    {
        var game = Start(out var me, "Plains|Forest", new Do("P0|Swamp"));
        Play(game, "Mana Breach", "{2}{U}");
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Island"), Put(game, "Swamp", P1), Put(game, "Plains", P1)];
        Cast(game, "Shock", P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("Battlefield,Battlefield,Hand,Battlefield", 20), (Zones(game, all), Life(game)));
        Settle(game);
        Cast(game, Bear);
        Assert.Equal("Hand,Battlefield,Hand,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Bloodbond_March_returns_every_buried_namesake()
    {
        var game = Start();
        Play(game, "Bloodbond March", "{2}{B}{G}");
        ObjectId[] dead = [Dead(game, Body("Twin")), Dead(game, Body("Twin")), Dead(game, Body("Twin"), P1), Dead(game, Body("Other")), Dead(game, "Shock")];
        Arrives(game, Body("Twin"));
        Cast(game, "Shock");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, dead));
        Cast(game, Creature("Twin"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, dead));
        Assert.Equal((P1, 3, 1), (game.State.Object(dead[2]).Controller, On(game, "Twin"), On(game, "Twin", P1)));
        Settle(game);
        Assert.Equal(4, On(game, "Twin"));
        Next(game, P1);
        Cast(game, Creature("Other"), P1);
        Assert.Equal((Zone.Battlefield, P0), (In(game, dead[3]), game.State.Object(dead[3]).Controller));
    }

    [Theory]
    [InlineData("Sadistic Augermage", "{2}{B}", "Hand,Library", "One")]
    [InlineData("Chimney Imp", "{4}{B}", "Hand,Hand", "Forest")]
    public void Dying_it_puts_cards_from_hands_on_top_of_libraries(string card, string cost, string mine, string top)
    {
        var game = Start(out var me, "One", new Do("Two"));
        ObjectId[] own = [Held(game, Body("Two")), Held(game, Body("One"))];
        ObjectId[] theirs = [Held(game, Body("One"), P1), Held(game, Body("Two"), P1)];
        var it = Play(game, card, cost);
        Assert.Equal(card == "Chimney Imp", Has(game, it, "Flying"));
        Dies(game, it);
        Assert.Equal((mine, top, "Hand,Library", "Two"), (Zones(game, own), TopOf(game, 1), Zones(game, theirs), TopOf(game, 1, P1)));
    }

    [Theory]
    [InlineData(1, true, 1)]
    [InlineData(1, false, 42)]
    [InlineData(0, true, 1)]
    public void Happy_Hogan_sends_a_creature_second_from_the_top_or_to_the_bottom(int owner, bool top, int at)
    {
        // The owner decides: the other player would have said the opposite.
        var who = new PlayerId(owner);
        var game = Start(out var me, "Mine|Foe", new Do(yes: owner == 1 ? top : !top), yes: owner == 0 ? top : !top);
        var mine = Mine(game);
        var foe = Put(game, Body("Foe"), who);
        game.Emit(new ControlChanged(foe, P1));
        Top(game, Body("First"), who);
        for (var i = 41; i > Library(game, who); ) Put(game, Body("More"), who, Zone.Library);
        Top(game, Body("Second"), who);
        var it = Play(game, "Happy Hogan, Bodyguard", "{5}{U}");
        Assert.Equal((Zone.Library, Zone.Battlefield, true), (In(game, foe), In(game, mine), Has(game, it, "Vigilance")));
        Assert.Equal(at, game.State.Player(who).Library.IndexOf(foe));
    }

    [Theory]
    [InlineData(true, true, true, 0)]
    [InlineData(true, false, true, 40)]
    [InlineData(false, true, false, -1)]
    public void Diver_Skaab_exploits_to_put_a_creature_into_its_owners_library(bool exploits, bool top, bool dies, int at)
    {
        var game = Start(out var me, "Mine|Foe", new Do(yes: top), yes: exploits);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Diver Skaab", "{3}{U}{U}");
        Assert.Equal((dies ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield, at), (In(game, mine), In(game, it), game.P1().Library.IndexOf(foe)));
    }

    [Theory]
    [InlineData("Plains|Stone", true, 0)]
    [InlineData("Plains|Stone", false, 40)]
    [InlineData("", true, -1)]
    public void Plan_for_All_Outcomes_sends_a_permanent_to_its_owners_library(string wants, bool top, int at)
    {
        var game = Start(out var me, second: new Do(yes: top));
        me.Want(wants, yes: !top, few: true);
        var (land, stone) = (Put(game, "Plains", P1), Put(game, Stone(), P1));
        var it = Play(game, "Plan for All Outcomes", "{3}{U}");
        Assert.Equal((at, Zone.Battlefield, Zone.Battlefield, ""), (game.P1().Library.IndexOf(stone), In(game, land), In(game, it), Made(game)));
    }

    [Fact]
    public void Plan_for_All_Outcomes_empowers_one_Jace()
    {
        var game = Start(out var me);
        me.Want(few: true);
        Play(game, "Plan for All Outcomes", "{3}{U}");
        Cast(game, "Think Twice");
        Assert.Equal("", Made(game));
        Next(game, P1);
        Cast(game, "Think Twice", P1);
        Cast(game, "Think Twice", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("1 Blue Planeswalker Jace", Made(game));
        var jace = Tokens(game)[0].Id;
        Settle(game);
        Assert.Equal(1, Counters(game, jace, "loyalty"));
        Cast(game, "Think Twice");
        Assert.Equal(1, Counters(game, jace, "loyalty"));
        Next(game, P0);
        Cast(game, Bear);
        Assert.Equal(1, Counters(game, jace, "loyalty"));
        foreach (var _ in new[] { 1, 2, 3 })
        {
            Cast(game, "Think Twice");
            Next(game, P0);
        }
        Assert.Equal((4, "1 Blue Planeswalker Jace"), (Counters(game, jace, "loyalty"), Made(game)));
        var held = Hand(game);
        Use(game, jace, "draw");
        Assert.Equal((1, held + 1), (Counters(game, jace, "loyalty"), Hand(game)));
        Next(game, P0);
        me.Want();
        Top(game, Body("First"));
        var (buried, library) = (Buried(game), Library(game));
        Use(game, jace, "surveil");
        Assert.Equal(("", library), (Made(game), Library(game) + Buried(game) - buried));
    }

    [Fact]
    public void Kheru_Mind_Eater_takes_a_card_of_their_choice_and_plays_it()
    {
        var game = Start(out var me, "P1", new Do("Lightning Bolt|Forest"));
        ObjectId[] hand = [Held(game, Body("Kept"), P1), Held(game, "Lightning Bolt", P1), Held(game, "Forest", P1)];
        var it = Play(game, "Kheru Mind-Eater", "{2}{B}");
        Assert.True(Has(game, it, "Menace"));
        Fight(game, [it]);
        Assert.Equal(("Hand,Exile,Hand", true, true), (Zones(game, hand), game.State.Object(hand[1]).FaceDown, game.State.Object(hand[1]).IsKnownTo(P0)));
        Combat(game, Step.Main2, []);
        Assert.Empty(Ways(game, hand[1], ""));
        Assert.Empty(Ways(game, hand[1], "{R}", by: P1));
        Spend(game, hand[1], "{R}");
        Assert.Equal((16, Zone.Graveyard, P1), (Life(game, P1), In(game, hand[1]), game.State.Object(hand[1]).Owner));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal("Hand,Graveyard,Exile", Zones(game, hand));
        Combat(game, Step.Main2, []);
        Assert.True(CanCast(game, hand[2]));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == hand[2]), P0);
        Assert.Equal((Zone.Battlefield, P0), (In(game, hand[2]), game.State.Object(hand[2]).Controller));
        Turn(game, P0);
        Fight(game, [it]);
        Dies(game, it);
        Assert.Equal((Zone.Exile, false), (In(game, hand[0]), CanCast(game, hand[0])));
    }

    [Fact]
    public void Kheru_Mind_Eater_shows_what_it_holds_to_its_new_controller()
    {
        var game = Start(new Do(), new Do("Lightning Bolt"));
        var it = Put(game, "Kheru Mind-Eater", P1);
        var mine = Held(game, "Shock");
        Hit(game, it, P0, 1);
        Assert.Equal((Zone.Exile, true), (In(game, mine), game.State.Object(mine).IsKnownTo(P1)));
        var theirs = Held(game, Body("Secret"), P1);
        game.Emit(new ControlChanged(it, P0));
        Hit(game, it, P1, 1);
        Assert.Equal((Zone.Exile, true), (In(game, theirs), game.State.Object(theirs).IsKnownTo(P0)));
        Assert.NotEmpty(Ways(game, mine, "{R}"));
        Assert.Empty(Ways(game, mine, "{R}", by: P1));
    }

    [Fact]
    public void Ulamog_exiles_two_permanents_as_it_is_cast_and_a_library_as_it_attacks()
    {
        var game = Start(out var me, "Foe|Plains");
        var (foe, land, mine) = (Foe(game), Put(game, "Plains", P1), Mine(game));
        var it = Play(game, "Ulamog, the Ceaseless Hunger", "{10}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("Exile,Exile,Battlefield", Zone.Stack), (Zones(game, foe, land, mine), In(game, it)));
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Has(game, it, "Indestructible"));
        var exiled = game.P1().Exile.Count;
        Fight(game, [it]);
        Assert.Equal((20, 40, 20, 10), (Library(game, P1), Library(game), game.P1().Exile.Count - exiled, Life(game, P1)));
    }

    [Theory]
    [InlineData("Ornithopter", 0, 39)]
    [InlineData("Ornithopter", 1, 40)]
    [InlineData("Thought Harvester", 0, 39)]
    [InlineData("Divination", 0, 40)]
    public void Thought_Harvester_eats_a_card_for_each_colorless_spell(string card, int whose, int library)
    {
        var game = Start();
        var it = Play(game, "Thought Harvester", "{3}{U}");
        Assert.Equal(("2/4 Colorless Creature Drone Eldrazi", true, 40), (Looks(game, it), Has(game, it, "Flying"), Library(game, P1)));
        PlayLand(game, "Forest");
        if (whose == 1) Next(game, P1);
        var first = game.P1().Library[0];
        Cast(game, card, new PlayerId(whose));
        Assert.Equal((library, library == 39 ? Zone.Exile : Zone.Library), (Library(game, P1), In(game, first)));
    }

    [Fact]
    public void Curse_of_Oblivion_empties_a_graveyard_two_cards_a_turn()
    {
        var game = Start(out var me, "P1", new Do("A|C"));
        ObjectId[] dead = [Dead(game, Body("A"), P1), Dead(game, Body("B"), P1), Dead(game, Body("C"), P1)];
        var own = Dead(game, Body("A"));
        var it = Play(game, "Curse of Oblivion", "{3}{B}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        Turn(game, P0);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, dead));
        Turn(game, P1);
        Assert.Equal("Exile,Graveyard,Exile", Zones(game, dead));
        Turn(game, P1);
        Assert.Equal(("Exile,Exile,Exile", Zone.Graveyard), (Zones(game, dead), In(game, own)));
    }

    [Theory]
    [InlineData("Mindleech Ghoul", "{1}{B}", true, "Hand,Exile", "Graveyard")]
    [InlineData("Mindleech Ghoul", "{1}{B}", false, "Hand,Hand", "Battlefield")]
    [InlineData("Skullcap Snail", "{1}{B}", true, "Hand,Exile", "Battlefield")]
    public void Entering_it_has_the_opponent_exile_a_card_of_their_choice(string card, string cost, bool yes, string zones, string mine)
    {
        var game = Start(out var me, "Mine|First", new Do("Second"), yes);
        ObjectId[] hand = [Held(game, Body("First"), P1), Held(game, Body("Second"), P1)];
        var (own, bear) = (Held(game, Body("Second")), Mine(game));
        var it = Play(game, card, cost);
        Assert.Equal((zones, mine, "Hand,Battlefield"), (Zones(game, hand), Zones(game, bear), Zones(game, own, it)));
    }

    [Fact]
    public void Kyoki_has_the_opponent_exile_a_card_for_Spirits_and_Arcane()
    {
        var game = Start(out var me, "P1|First", new Do("Second|Third"));
        ObjectId[] hand = [Held(game, Body("First"), P1), Held(game, Body("Second"), P1), Held(game, Body("Third"), P1)];
        var it = Play(game, "Kyoki, Sanity's Eclipse", "{4}{B}{B}");
        Assert.Equal("6/4", PT(game, it));
        Cast(game, Bear);
        Cast(game, "Shock");
        Assert.Equal("Hand,Hand,Hand", Zones(game, hand));
        Cast(game, Creature("Ghost", type: "Spirit"));
        Assert.Equal("Hand,Exile,Hand", Zones(game, hand));
        Cast(game, "Lava Spike");
        Assert.Equal("Hand,Exile,Exile", Zones(game, hand));
    }

    [Fact]
    public void Hunted_Nightmare_arms_a_creature_the_opponent_chooses()
    {
        var game = Start(out var me, "Foe", new Do("Mine|Next"));
        var (mine, foe, next) = (Mine(game), Foe(game), Foe(game, "Next"));
        var it = Play(game, "Hunted Nightmare", "{1}{B}{B}");
        Assert.Equal(("Next", true), (Which(game, "Deathtouch", mine, foe, next, it), Has(game, it, "Menace")));
        Assert.Equal(1, Counters(game, next, "deathtouch"));
    }

    [Theory]
    [InlineData("P1|One|Two", "Library,Library,Graveyard", "Graveyard")]
    [InlineData("P0|One|Two", "Graveyard,Graveyard,Graveyard", "Library")]
    [InlineData("P1", "Graveyard,Graveyard,Graveyard", "Graveyard")]
    public void Loaming_Shaman_shuffles_chosen_cards_of_one_graveyard_back(string wants, string zones, string own)
    {
        var game = Start(out var me);
        me.Want(wants, few: true);
        ObjectId[] dead = [Dead(game, Body("One"), P1), Dead(game, "Shock", P1), Dead(game, Body("Three"), P1)];
        dead = [dead[0], Dead(game, Body("Two"), P1), dead[2]];
        var mine = Dead(game, Body("One"));
        Play(game, "Loaming Shaman", "{2}{G}");
        Assert.Equal((zones, own), (Zones(game, dead), Zones(game, mine)));
        var shuffled = game.Log.OfType<LibraryShuffled>().Select(x => x.Player).Last();
        Assert.Equal(wants[..2] == "P1" ? P1 : P0, shuffled);
    }

    [Fact]
    public void Lembas_feeds_and_goes_back_into_its_owners_library()
    {
        var game = Start(out var me);
        var it = Play(game, "Lembas", "{2}");
        Assert.Equal((1, 39), (Hand(game), Library(game)));
        Assert.Equal(1, Assert.Single(game.Log.OfType<Scryed>()) is var scry ? scry.Top.Count + scry.Bottom.Count : 0);
        Pay(game, it, "{2}{T}", "life");
        Assert.Equal((23, Zone.Library, 40), (Life(game), In(game, it), Library(game)));
        game.Discard(P0, Held(game, "Lembas"));
        Settle(game);
        Assert.Equal(1, Buried(game));
        var lent = Enter(game, "Lembas");
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, lent);
        Assert.Equal((Zone.Library, true), (In(game, lent), game.P0().Library.Contains(lent)));
    }

    [Fact]
    public void Bellowing_Mauler_takes_four_life_or_a_nontoken_creature_from_each_player()
    {
        var game = Start(out var me, "Mine", new Do("Foe"));
        Play(game, "Bellowing Mauler", "{4}{B}");
        var (mine, foe, next, token) = (Mine(game), Foe(game), Foe(game, "Next"), Put(game, Body("Token") with { IsToken = true }, P1));
        Begin(game, Step.End, P1);
        Assert.Equal(("20:20", "Battlefield,Battlefield"), (Lives(game), Zones(game, mine, foe)));
        Begin(game, Step.End);
        Assert.Equal(("20:20", "Graveyard,Graveyard,Battlefield,Battlefield"), (Lives(game), Zones(game, mine, foe, next, token)));
        Dies(game, next);
        me.Want(yes: false);
        Begin(game, Step.End);
        Assert.Equal(("16:16", Zone.Battlefield, 1), (Lives(game), In(game, token), On(game, "Bellowing Mauler")));
    }

    [Fact]
    public void Hokori_lets_each_player_untap_one_land_an_upkeep()
    {
        var game = Start(out var me, "Plains|Island", new Do("Forest|Swamp"));
        Play(game, "Hokori, Dust Drinker", "{2}{W}{W}");
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Island"), Put(game, "Plains", P1), Put(game, "Swamp", P1), Mine(game), Foe(game)];
        foreach (var id in all) game.Emit(new Tapped(id));
        Turn(game, P1);
        Assert.Equal("TTTuTu", Taps(game, all));
        Turn(game, P0);
        Assert.Equal("TuTuuu", Taps(game, all));
    }

    // ---- Damage prevented ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dawnfluke_prevents_three_damage_even_evoked(bool evoked)
    {
        var game = Start(out var me, "Mine");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Next(game, P1);
        var it = Spend(game, "Dawnfluke", evoked ? "{W}" : "{3}{W}", evoked ? "with evoke" : null);
        Assert.Equal(evoked ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        Hit(game, foe, P0, 1);
        Hit(game, foe, mine, 2);
        Hit(game, foe, mine, 2);
        Assert.Equal((19, 1), (Life(game), Damage(game, mine)));
    }

    [Fact]
    public void Leery_Fogbeast_ends_the_fighting_once_blocked()
    {
        var game = Start();
        var it = Play(game, "Leery Fogbeast", "{2}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Fight(game, [it, mine], (foe, mine));
        Assert.Equal((16, "Graveyard,Graveyard"), (Life(game, P1), Zones(game, mine, foe)));
        Turn(game, P0);
        var (other, next) = (Mine(game, "Other"), Foe(game, "Next"));
        Fight(game, [it, other], (next, it));
        Assert.Equal((16, 0, 0), (Life(game, P1), Damage(game, it), Damage(game, next)));
        Hit(game, other, P1, 1, combat: false);
        Assert.Equal(15, Life(game, P1));
        Turn(game, P0);
        Fight(game, [other]);
        Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Haze_Frog_alone_deals_combat_damage()
    {
        var game = Start();
        var (foe, next) = (Foe(game), Foe(game, "Next", toughness: 5));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        var it = Spend(game, "Haze Frog", "{3}{G}{G}");
        var late = Foe(game, "Late");
        Fight(game, [foe, next, late], (it, next));
        Assert.Equal((20, 0, 2), (Life(game), Damage(game, it), Damage(game, next)));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(19, Life(game));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Frontline_Strategist_turned_up_lets_only_Soldiers_fight()
    {
        var game = Start();
        var (soldier, mine) = (Mine(game, type: "Elf Soldier"), Mine(game));
        Play(game, "Frontline Strategist", "{W}");
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P0);
        var it = Morph(game, "Frontline Strategist", "{W}");
        var late = Mine(game, "Late");
        Fight(game, [soldier, mine, late]);
        Assert.Equal(("1/1", 16), (PT(game, it), Life(game, P1)));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(15, Life(game, P1));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Ignoble_Soldier_deals_no_combat_damage_once_blocked()
    {
        var game = Start();
        var it = Play(game, "Ignoble Soldier", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game, power: 0, toughness: 5));
        Fight(game, [it, mine], (foe, it));
        Assert.Equal((18, 0), (Life(game, P1), Damage(game, foe)));
        Hit(game, it, foe, 1);
        Assert.Equal(1, Damage(game, foe));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal(15, Life(game, P1));
        var strong = Foe(game, "Strong", 2, 5);
        Turn(game, P0);
        Fight(game, [it], (strong, it));
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Damage(game, strong)));
    }

    [Fact]
    public void Pack_Leader_shields_Dogs_in_the_combat_it_leads()
    {
        var game = Start();
        var it = Play(game, "Pack Leader", "{1}{W}");
        var (dog, bear, theirs) = (Mine(game, "Dog", type: "Dog"), Mine(game), Foe(game, type: "Dog"));
        var (big, next) = (Foe(game, "Big", 5, 9), Foe(game, "Next", 5, 9));
        Assert.Equal("2/2 3/3 2/2 2/2", PTs(game, it, dog, bear, theirs));
        Fight(game, [it, dog, bear], (big, dog), (next, bear), (theirs, it));
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, it, dog, bear, theirs));
        Assert.Equal((0, 0, 3), (Damage(game, it), Damage(game, dog), Damage(game, big)));
        Hit(game, big, dog, 1);
        Assert.Equal(1, Damage(game, dog));
        Turn(game, P0);
        Fight(game, [dog], (big, dog));
        Assert.Equal(Zone.Graveyard, In(game, dog));
    }

    [Fact]
    public void Ethersworn_Shieldmage_shields_artifact_creatures_from_all_damage()
    {
        var game = Start();
        var (golem, theirs, bear, foe) = (Mine(game, "Golem", types: "Artifact Creature", type: "Golem"), Foe(game, "Thopter", 1, 3, types: "Artifact Creature"), Mine(game), Foe(game));
        Next(game, P1);
        var it = Spend(game, "Ethersworn Shieldmage", "{1}{W}{U}");
        foreach (var id in new[] { golem, theirs, it, bear }) Hit(game, foe, id, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal((0, 0, 0, 1, 19), (Damage(game, golem), Damage(game, theirs), Damage(game, it), Damage(game, bear), Life(game)));
        Fight(game, [foe, theirs], (golem, foe));
        Assert.Equal((0, Zone.Graveyard, 18), (Damage(game, golem), In(game, foe), Life(game)));
        var late = Mine(game, "Late", types: "Artifact Creature");
        Hit(game, theirs, late, 1);
        Assert.Equal(0, Damage(game, late));
        Next(game, P0);
        Hit(game, theirs, golem, 1);
        Assert.Equal(1, Damage(game, golem));
    }
}
