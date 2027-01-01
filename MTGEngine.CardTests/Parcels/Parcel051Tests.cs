using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 051: what Auras and Equipment grant in quotation marks, sizes with keywords for a kind of creature or "as long as" something holds, power and toughness that count, station, and mana that triggers bring.</summary>
public sealed class Parcel051Tests : CardPlay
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

    static Game Start(out Voice me, string wants = "", IDecisionMaker second = null)
    {
        me = new Voice();
        var game = Start(me, second);
        me.Game = game;
        me.Now = new Do(wants);
        // Combat tells the "Do"s of a game what attacks and blocks: this one keeps it for the voice.
        var fight = new Do();
        _fights.Add(game, fight);
        _agents.AddOrUpdate(game, [fight, .. _agents.GetValue(game, _ => []).Where(x => x is Do)]);
        return game;
    }

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, string card, PlayerId? of = null) => Put(game, Named(card), of ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? of = null) => Dead(game, Named(card), of);

    static ObjectId Wear(Game game, string card, ObjectId on, PlayerId? of = null)
    {
        var it = Put(game, card, of);
        game.Emit(new Attached(it, on));
        Settle(game);
        return it;
    }

    static ObjectId On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo ?? default;

    static void Equip(Game game, ObjectId equipment, string mana, ObjectId to, string text = "equip")
    {
        Pay(game, equipment, mana, text);
        Assert.Equal(to, On(game, equipment));
    }

    /// <summary>The next turn, begun with its untap step and upkeep.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Cleanup);
        Combat(game, Step.Untap, []);
        Begin(game, Step.Upkeep, player);
        Begin(game, Step.Main1, player);
    }

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} {x.Key}").Order());

    /// <summary>Casts a card where it lies, the ordinary way or as <paramref name="how"/> says, for exactly this mana, X as large as that allows.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        var who = by ?? P0;
        var way = Ways(game, card, mana, how, who).FirstOrDefault();
        Assert.True(way is not null, "not offered");
        game.Take(way, who);
        Assert.Equal(left, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, string how = null, PlayerId? by = null, bool settle = true, int left = 0) => Spend(game, Held(game, card, by), mana, how, by, settle, left);

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && (how is null ? x.Alternative == -1 : Game.AlternativeName(x.Alternative) == how))];
    }

    // ---- What an Aura or Equipment grants in quotation marks: activated ----

    [Fact]
    public void Diviners_Wand_grows_its_bearer_with_each_card_its_player_draws()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var wand = Play(game, "Diviner's Wand", "{3}");
        Assert.Equal(default, On(game, wand));
        Equip(game, wand, "{3}", mine);
        Pay(game, mine, "{4}", "draw");
        Assert.Equal((1, "3/3", true, "2/2", false), (Hand(game), PT(game, mine), Has(game, mine, "Flying"), PT(game, other), Has(game, other, "Flying")));
        Pay(game, mine, "{4}", "draw");
        Assert.Equal((2, "4/4"), (Hand(game), PT(game, mine)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
        Cast(game, "Divination", P1);
        Assert.Equal((2, "2/2"), (Hand(game, P1), PT(game, mine)));
    }

    [Theory]
    [InlineData("Wizard", 0, true, true)]
    [InlineData("Wizard", 0, false, false)]
    [InlineData("Wizard", 1, true, true)]
    [InlineData("Bear", 0, true, false)]
    public void Diviners_Wand_may_go_to_any_Wizard_that_enters(string type, int whose, bool yes, bool goes)
    {
        var who = new PlayerId(whose);
        var game = Start(new Do(yes: yes));
        var mine = Mine(game);
        var wand = Wear(game, "Diviner's Wand", mine);
        if (whose == 1)
            Next(game, P1);
        var comer = Cast(game, Creature("Comer", type: type), who);
        Assert.Equal((goes ? comer : mine, P0), (On(game, wand), game.State.Object(wand).Controller));
        if (whose == 0)
            return;
        Assert.False(Offered(game, comer, "{4}", "draw"));
        Pay(game, comer, "{4}", "draw", P1);
        Assert.Equal((1, "3/3"), (Hand(game, P1), PT(game, comer)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Deviant_Glee_lets_the_creatures_controller_pay_for_trample(int whose)
    {
        var (who, other) = (new PlayerId(whose), new PlayerId(1 - whose));
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), who);
        Assert.False(Offered(game, it, "{R}", "trample", who));
        var glee = Play(game, "Deviant Glee", "{B}");
        Assert.Equal((it, "4/3", false, false), (On(game, glee), PT(game, it), Has(game, it, "Trample"), Offered(game, it, "{R}", "trample", other)));
        Pay(game, it, "{R}", "trample", who);
        Assert.True(Has(game, it, "Trample"));
        Next(game, P1);
        Assert.Equal(("4/3", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("{R}", "3/3", false, true)]
    [InlineData("{W}", "3/3", true, false)]
    [InlineData("{R}{W}", "4/4", true, true)]
    [InlineData("{G}", "2/2", false, false)]
    public void Scourge_of_the_Nobilis_looks_at_the_creatures_colors(string cost, string size, bool lifelink, bool breathes)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: cost);
        var scourge = Play(game, "Scourge of the Nobilis", "{2}{W}");
        Assert.Equal((size, lifelink, breathes), (PT(game, mine), Has(game, mine, "Lifelink"), Offered(game, mine, "{R}")));
        if (!breathes)
            return;
        Pay(game, mine, "{R}");
        Pay(game, mine, "{W}");
        var grown = Now(game, mine).Power;
        Dies(game, scourge);
        Assert.Equal((cost == "{R}" ? 5 : 6, "4/2"), (grown, PT(game, mine)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Molting_Snakeskin_regenerates_its_creature_once_for_each_payment()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Molting Snakeskin", "{B}");
        Assert.Equal("4/2", PT(game, mine));
        Pay(game, mine, "{2}{B}", "regenerate");
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Tapped(game, mine)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Summoning_Materia_casts_creatures_off_the_library_only_while_attached()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var top = Top(game, Creature("Top", 3, 3));
        var materia = Play(game, "Summoning Materia", "{2}{G}");
        Assert.Equal((false, true), (HiddenInformation.Hidden(game.State, P0).Contains(top), HiddenInformation.Hidden(game.State, P1).Contains(top)));
        Assert.Empty(Ways(game, top, "{1}{G}"));
        Equip(game, materia, "{2}", mine);
        Assert.Equal(("4/4", true, "G"), (PT(game, mine), Has(game, mine, "Vigilance"), TapsFor(game, mine)));
        Assert.Empty(Ways(game, top, ""));
        Spend(game, top, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, top));
        var spell = Top(game, "Divination");
        Assert.False(CanCast(game, spell));
        var beast = Top(game, Creature("Beast"));
        Assert.True(CanCast(game, beast));
        Dies(game, mine);
        Assert.False(CanCast(game, beast));
    }

    [Fact]
    public void Wolfhunters_Quiver_shoots_anything_for_one_and_Werewolves_for_three()
    {
        var game = Start(out var me, "Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        var quiver = Play(game, "Wolfhunter's Quiver", "{1}");
        Equip(game, quiver, "{5}", mine);
        Assert.Equal("2/2", PT(game, mine));
        Assert.False(Offered(game, mine, "", "3 damage"));
        me.Want("P1");
        Pay(game, mine, "{T}", "1 damage");
        Assert.Equal(19, Life(game, P1));
        var wolf = Foe(game, "Wolf", 4, 4, "Werewolf");
        game.Emit(new Untapped(mine));
        me.Want("Foe|Wolf");
        Pay(game, mine, "{T}", "3 damage");
        Assert.Equal((0, 3, 19), (Damage(game, foe), Damage(game, wolf), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 1, "20:20")]
    [InlineData(1, 0, "19:20")]
    public void Arcane_Teachings_gives_the_shot_to_the_creatures_controller(int whose, int damage, string lives)
    {
        var who = new PlayerId(whose);
        var game = Start(new Do("It"), new Do("P0"));
        var it = Put(game, Creature("It"), who);
        Play(game, "Arcane Teachings", "{2}{R}");
        Assert.Equal(("4/4", false), (PT(game, it), Offered(game, it, "", "1 damage", new PlayerId(1 - whose))));
        Pay(game, it, "{T}", "1 damage", who);
        Assert.Equal((damage, lives), (Damage(game, it), Lives(game)));
    }

    [Fact]
    public void Manriki_Gusari_breaks_Equipment_even_itself()
    {
        var game = Start(new Do("Mine|Stone|Sword|Manriki-Gusari"));
        var mine = Mine(game);
        var stone = Put(game, Thing("Stone", "{1}", "Artifact"), P1);
        var sword = Put(game, Thing("Sword", "{1}", "Artifact") with { Subtypes = ["Equipment"] }, P1);
        var gusari = Play(game, "Manriki-Gusari", "{2}");
        Equip(game, gusari, "{1}", mine);
        Assert.Equal("3/4", PT(game, mine));
        Pay(game, mine, "{T}", "destroy");
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, stone, sword, gusari));
        game.Emit(new Untapped(mine));
        Pay(game, mine, "{T}", "destroy");
        Assert.Equal(("Battlefield,Graveyard,Graveyard", "2/2"), (Zones(game, stone, sword, gusari), PT(game, mine)));
    }

    [Fact]
    public void Healers_Headdress_shields_for_one_and_jumps_for_two_white()
    {
        var game = Start(out var me, "Mine");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        var hat = Play(game, "Healer's Headdress", "{2}");
        Equip(game, hat, "{1}", mine);
        Assert.Equal("2/4", PT(game, mine));
        me.Want("P0");
        Pay(game, mine, "{T}", "prevent");
        Hit(game, foe, P0, 3, false);
        Assert.Equal(18, Life(game));
        Hit(game, foe, P0, 3, false);
        Assert.Equal(15, Life(game));
        Next(game, P1);
        me.Want("Foe|Other");
        Pay(game, hat, "{W}{W}", "attach");
        Assert.Equal((other, "2/4", "2/2"), (On(game, hat), PT(game, other), PT(game, mine)));
        me.Want("Mine");
        Pay(game, other, "{T}", "prevent");
        Hit(game, foe, mine, 2);
        Assert.Equal((1, Zone.Battlefield), (Damage(game, mine), In(game, mine)));
        me.Want("P0");
        game.Emit(new Untapped(other));
        Pay(game, other, "{T}", "prevent");
        Next(game, P0);
        Hit(game, foe, P0, 1, false);
        Assert.Equal(14, Life(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Foul_Presence_weakens_and_teaches_to_weaken(int whose)
    {
        var (who, other) = (new PlayerId(whose), new PlayerId(1 - whose));
        var game = Start(new Do("It|Prey"), new Do("Prey"));
        var (it, prey) = (Put(game, Creature("It", 3, 3), who), Put(game, Creature("Prey", 3, 3), other));
        Play(game, "Foul Presence", "{2}{B}");
        Assert.Equal(("2/2", false), (PT(game, it), Offered(game, it, "", "until end of turn", other)));
        if (whose == 0)
        {
            Pay(game, it, "{T}", "until end of turn");
            Assert.Equal(("1/1", "3/3"), (PT(game, it), PT(game, prey)));
        }
        else
        {
            Pay(game, it, "{T}", "until end of turn", P1);
            Assert.Equal(("2/2", "2/2"), (PT(game, it), PT(game, prey)));
        }
        Next(game, P1);
        Assert.Equal(("2/2", "3/3"), (PT(game, it), PT(game, prey)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Hard_Cover_lets_the_creatures_controller_loot(int whose)
    {
        var (who, other) = (new PlayerId(whose), new PlayerId(1 - whose));
        var game = Start(new Do("It|Junk"), new Do("Junk"));
        var it = Put(game, Creature("It"), who);
        Play(game, "Hard Cover", "{U}");
        var junk = Put(game, Creature("Junk"), who, Zone.Hand);
        Assert.Equal(("2/4", false), (PT(game, it), Offered(game, it, "", "draw", other)));
        Pay(game, it, "{T}", "draw", who);
        Assert.Equal((Zone.Graveyard, 1, 39, 0), (In(game, junk), Hand(game, who), Library(game, who), Hand(game, other)));
    }

    // ---- ... triggered ----

    [Fact]
    public void Creeping_Crystal_Coating_feeds_whoever_attacks_with_it()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Next(game, P1);
        Play(game, "Creeping Crystal Coating", "{2}{G}");
        Assert.Equal("2/5", PT(game, mine));
        Next(game, P0);
        Fight(game, [other]);
        Assert.Equal("", Made(game));
        Fight(game, [mine]);
        Assert.Equal("1 Colorless Artifact Food", Made(game));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, ""), (Life(game), Made(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ceremonial_Knife_draws_blood_in_combat(bool blocked)
    {
        var game = Start(new Do("Mine|Junk"));
        var (mine, foe) = (Mine(game), Foe(game, toughness: 5));
        var knife = Play(game, "Ceremonial Knife", "{1}");
        Equip(game, knife, "{2}", mine);
        Assert.Equal("3/2", PT(game, mine));
        Hit(game, mine, P1, 1, false);
        Assert.Equal("", Made(game));
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal(("1 Colorless Artifact Blood", blocked ? 19 : 16), (Made(game), Life(game, P1)));
        var blood = Tokens(game)[0].Id;
        Assert.False(Offered(game, blood, "{1}"));
        var junk = Put(game, Creature("Junk"), P0, Zone.Hand);
        Pay(game, blood, "{1}{T}");
        Assert.Equal((Zone.Graveyard, 1, 39, ""), (In(game, junk), Hand(game), Library(game), Made(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commanding_Presence_recruits_as_it_hits_a_player(bool blocked)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, power: 4, toughness: 4));
        Play(game, "Commanding Presence", "{3}{W}");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "FirstStrike")));
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal((blocked ? "" : "1 1/1 White Creature Human Soldier", blocked ? 20 : 16, Zone.Battlefield), (Made(game), Life(game, P1), In(game, mine)));
        Assert.Equal(blocked ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Verdant_Embrace_sprouts_for_the_creatures_controller_each_upkeep(int whose)
    {
        var (who, other) = (new PlayerId(whose), new PlayerId(1 - whose));
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), who);
        Play(game, "Verdant Embrace", "{3}{G}{G}");
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal(("1 1/1 Green Creature Saproling", ""), (Made(game, who), Made(game, other)));
        Turn(game, P0);
        Assert.Equal(("2 1/1 Green Creature Saproling", ""), (Made(game, who), Made(game, other)));
    }

    [Fact]
    public void The_Reaver_Cleaver_makes_a_Treasure_for_each_damage_that_gets_through()
    {
        const string treasure = "Colorless Artifact Treasure";
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, power: 3), Foe(game, toughness: 1, power: 0));
        var cleaver = Play(game, "The Reaver Cleaver", "{2}{R}");
        Equip(game, cleaver, "{3}", mine);
        Assert.Equal(("4/3", true), (PT(game, mine), Has(game, mine, "Trample")));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((17, "3 " + treasure), (Life(game, P1), Made(game)));
        Hit(game, mine, P1, 2, false);
        Assert.Equal("3 " + treasure, Made(game));
        var domri = Enter(game, "Domri Rade", P1);
        game.DealDamage(mine, TargetRef.Of(domri), 2, true);
        Settle(game);
        Assert.Equal((1, "5 " + treasure), (game.State.Object(domri).CountersOf("loyalty"), Made(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Giant_Inheritance_gives_an_attacker_a_Monster_Role_and_returns(bool role)
    {
        var game = Start(out var me, "Mine");
        var (mine, other, idle) = (Mine(game), Mine(game, "Other"), Mine(game, "Idle"));
        var aura = Play(game, "Giant Inheritance", "{4}{G}");
        Assert.Equal("7/7", PT(game, mine));
        me.Want(role ? "Idle|Other" : "", few: true);
        Fight(game, [mine, other]);
        Assert.Equal((role ? "3/3" : "2/2", role, "2/2", role ? 10 : 11), (PT(game, other), Has(game, other, "Trample"), PT(game, idle), Life(game, P1)));
        Assert.Equal(role ? "1 Colorless Enchantment Aura Role" : "", Made(game));
        Dies(game, mine);
        Assert.Equal(Zone.Hand, In(game, aura));
    }

    [Fact]
    public void Livewire_Lash_strikes_back_for_spells_but_not_abilities()
    {
        var game = Start(out var me, "Child of Night", new Do("Child of Night|P0"));
        var child = Put(game, "Child of Night");
        var lash = Play(game, "Livewire Lash", "{2}");
        Equip(game, lash, "{2}", child);
        Assert.Equal("4/1", PT(game, child));
        Equip(game, lash, "{2}", child);
        Assert.Equal("20:20", Lives(game));
        me.Want("P1");
        Cast(game, "Unsummon", P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        // The creature deals it, so that its lifelink counts, and before the spell resolves.
        Assert.Equal(("22:18", Zone.Battlefield), (Lives(game), In(game, child)));
        Settle(game);
        Assert.Equal(("22:18", Zone.Hand), (Lives(game), In(game, child)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Staggering_Insight_draws_for_damage_to_a_player(bool blocked)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Staggering Insight", "{W}{U}");
        Assert.Equal(("3/3", true), (PT(game, mine), Has(game, mine, "Lifelink")));
        Hit(game, mine, P1, 1, false);
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal((blocked ? "24:19" : "24:16", blocked ? 0 : 1), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Infernal_Scarring_draws_for_the_dead_creatures_controller(int whose)
    {
        var (who, other) = (new PlayerId(whose), new PlayerId(1 - whose));
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), who);
        Play(game, "Infernal Scarring", "{1}{B}");
        Assert.Equal("4/2", PT(game, it));
        Cast(game, "Murder");
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), Hand(game, who), Hand(game, other)));
    }

    [Fact]
    public void Biorganic_Carapace_draws_for_each_modified_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, counted, cursed, armed, foe) = (Mine(game), Mine(game, "Counted"), Mine(game, "Cursed"), Mine(game, "Armed"), Foe(game));
        Mine(game, "Plain");
        Count(game, counted, "stun", 1);
        Count(game, foe, "+1/+1", 1);
        Wear(game, "Infernal Scarring", cursed, P1);
        Wear(game, "Medic's Kitesail", armed, P1);
        var carapace = Play(game, "Biorganic Carapace", "{2}{W}{U}");
        Assert.Equal((mine, "4/4"), (On(game, carapace), PT(game, mine)));
        Fight(game, [mine]);
        Assert.Equal((16, 3), (Life(game, P1), Hand(game)));
        Combat(game, Step.Main2, []);
        Assert.True(Offered(game, carapace, "{2}", "equip"));
    }

    [Theory]
    [InlineData("Medic's Kitesail", "{2}", "{2}", "3/2", true, 21)]
    [InlineData("Infinity Formula", "{2}{W}", "{2}", "3/4", false, 22)]
    public void Medics_Kitesail_and_Infinity_Formula_heal_as_their_bearer_attacks(string card, string cost, string equip, string size, bool flying, int life)
    {
        var game = Start(out var me, "Mine");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Play(game, card, cost);
        if (flying)
            Equip(game, it, equip, mine);
        Assert.Equal((mine, size, flying), (On(game, it), PT(game, mine), Has(game, mine, "Flying")));
        Fight(game, [other]);
        Assert.Equal(20, Life(game));
        Fight(game, [mine]);
        Assert.Equal(life, Life(game));
        me.Want("Other");
        Combat(game, Step.Main2, []);
        Equip(game, it, equip, other);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Candlestick_surveils_as_its_bearer_attacks_and_is_a_clue(bool bury)
    {
        var game = Start(out var me, "Mine");
        var mine = Mine(game);
        var (second, first) = (Top(game, Creature("Second")), Top(game, Creature("First")));
        var stick = Play(game, "Candlestick", "{U}");
        Equip(game, stick, "{2}", mine, "equip {2}");
        Assert.Equal("3/3", PT(game, mine));
        me.Want(few: !bury);
        Fight(game, [mine]);
        Assert.Equal(bury ? "Graveyard,Graveyard" : "Library,Library", Zones(game, first, second));
        Pay(game, stick, "{2}", "draw");
        Assert.Equal((Zone.Graveyard, 1, "2/2"), (In(game, stick), Hand(game), PT(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Curious_Inquiry_investigates_for_damage_to_a_player(bool blocked)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Curious Inquiry", "{U}");
        Assert.Equal("3/3", PT(game, mine));
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal(blocked ? "" : "1 Colorless Artifact Clue", Made(game));
        if (blocked)
            return;
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, ""), (Hand(game), Made(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Snake_Umbra_may_draw_for_any_damage_to_an_opponent_and_dies_for_its_creature(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes), new Do("Mine"));
        var mine = Mine(game);
        var umbra = Play(game, "Snake Umbra", "{2}{G}");
        Assert.Equal("3/3", PT(game, mine));
        Hit(game, mine, P0, 1, false);
        Assert.Equal(0, Hand(game));
        Hit(game, mine, P1, 1, false);
        Assert.Equal(yes ? 1 : 0, Hand(game));
        Hit(game, mine, mine, 2);
        Cast(game, "Murder", P1);
        Assert.Equal(("Battlefield,Graveyard", "2/2", 0), (Zones(game, mine, umbra), PT(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Octopus_Umbra_makes_an_eight_eight_that_taps_the_not_too_large()
    {
        var game = Start(new Do("Mine|Big|Foe"), new Do("Mine"));
        var (mine, foe, big) = (Mine(game), Foe(game), Foe(game, "Big", 9, 9));
        Count(game, mine, "+1/+1", 1);
        var umbra = Play(game, "Octopus Umbra", "{3}{U}{U}");
        Assert.Equal("9/9", PT(game, mine));
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, big)));
        Cast(game, "Murder", P1);
        Assert.Equal(("Battlefield,Graveyard", "3/3"), (Zones(game, mine, umbra), PT(game, mine)));
    }

    [Theory]
    [InlineData("trample", "Trample")]
    [InlineData("deathtouch", "Deathtouch")]
    public void Hunters_Axe_lets_its_player_choose(string says, string gained)
    {
        var game = Start(new Do("Mine", says: says));
        var mine = Mine(game);
        var axe = Play(game, "Hunter's Axe", "{G}");
        Equip(game, axe, "{2}", mine);
        Assert.Equal(("4/2", ""), (PT(game, mine), All(game, mine, "Trample", "Deathtouch")));
        Fight(game, [mine]);
        Assert.Equal(gained, All(game, mine, "Trample", "Deathtouch"));
        Next(game, P1);
        Assert.Equal("", All(game, mine, "Trample", "Deathtouch"));
    }

    [Fact]
    public void Iconic_Shield_guards_another_attacker()
    {
        var game = Start(out var me, "Mine", new Do("Other"));
        var (mine, other, idle) = (Mine(game), Mine(game, "Other"), Mine(game, "Idle"));
        var shield = Play(game, "Iconic Shield", "{W}");
        Equip(game, shield, "{3}", mine);
        Assert.Equal("3/4", PT(game, mine));
        me.Want("Mine|Idle|Other");
        Fight(game, [mine, other]);
        Assert.Equal("False,True,False", string.Join(",", new[] { mine, other, idle }.Select(x => Has(game, x, "Indestructible"))));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, other));
        Next(game, P1);
        Assert.False(Has(game, other, "Indestructible"));
    }

    [Fact]
    public void Lost_in_Memories_gives_flashback_for_the_mana_cost()
    {
        var game = Start(new Do("Foe|Mine|Dead Bear|Divination"));
        var (mine, _) = (Mine(game), Foe(game));
        var (spell, other, bear) = (Dead(game, "Divination"), Dead(game, "Murder"), Dead(game, Creature("Dead Bear")));
        var held = Held(game, "Lost in Memories");
        Next(game, P1);
        Assert.True(Castable(game, held, "{1}{R}"));
        Next(game, P0);
        var aura = Play(game, "Lost in Memories", "{1}{R}");
        Assert.Equal((mine, "3/3"), (On(game, aura), PT(game, mine)));
        Assert.Empty(Ways(game, spell, "{2}{U}", "with flashback"));
        Fight(game, [mine]);
        Begin(game, Step.Main2);
        Assert.Empty(Ways(game, spell, "{1}{U}", "with flashback"));
        Assert.Empty(Ways(game, other, "{1}{B}{B}", "with flashback"));
        Assert.Empty(Ways(game, bear, "{1}{G}", "with flashback"));
        Assert.Single(Ways(game, spell, "{2}{U}", "with flashback"));
        var drawn = Hand(game);
        Spend(game, spell, "{2}{U}", "with flashback");
        Assert.Equal((Zone.Exile, drawn + 2, Zone.Battlefield), (In(game, spell), Hand(game), In(game, aura)));
    }

    [Fact]
    public void Lost_in_Memories_lets_go_of_the_card_as_the_turn_ends()
    {
        var game = Start(new Do("Mine|Shock"));
        var mine = Mine(game);
        var spell = Dead(game, "Shock");
        Wear(game, "Lost in Memories", mine);
        Fight(game, [mine]);
        Assert.Single(Ways(game, spell, "{R}", "with flashback"));
        Next(game, P1);
        Assert.Empty(Ways(game, spell, "{R}", "with flashback"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Consuming_Fervor_eats_at_its_creature_in_its_controllers_upkeep(int whose)
    {
        var (who, other) = (new PlayerId(whose), new PlayerId(1 - whose));
        var game = Start(new Do("It"));
        var it = Put(game, Creature("It"), who);
        var fervor = Play(game, "Consuming Fervor", "{R}");
        Assert.Equal("5/5", PT(game, it));
        Begin(game, Step.Upkeep, other);
        Assert.Equal("5/5", PT(game, it));
        Begin(game, Step.Upkeep, who);
        Assert.Equal(("4/4", 1), (PT(game, it), Counters(game, it, "-1/-1")));
        Dies(game, fervor);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Crystalline_Nautilus_shatters_when_targeted()
    {
        var game = Start(new Do("Crystalline Nautilus"));
        var it = Play(game, "Crystalline Nautilus", "{2}{U}");
        Assert.Equal("4/4 Blue Creature Enchantment Nautilus", Looks(game, it));
        Cast(game, "Giant Growth");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Giant Growth", "Mine", "Graveyard,Battlefield")]
    [InlineData("Naturalize", "Crystalline Nautilus", "Battlefield,Graveyard")]
    public void Crystalline_Nautilus_bestowed_makes_its_creature_shatter(string spell, string aim, string zones)
    {
        var game = Start(out var me, "Mine");
        var mine = Mine(game);
        Assert.Empty(Ways(game, Held(game, "Crystalline Nautilus"), "{2}{U}{U}", "with bestow"));
        var it = Spend(game, "Crystalline Nautilus", "{3}{U}{U}", "with bestow");
        Assert.Equal((mine, "6/6", "Blue Enchantment Aura"), (On(game, it), PT(game, mine), Looks(game, it)));
        me.Want(aim);
        Cast(game, spell, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Settle(game);
        Assert.Equal(zones, Zones(game, mine, it));
        if (aim == "Mine")
            Assert.Equal("4/4 Blue Creature Enchantment Nautilus", Looks(game, it));
    }

    [Theory]
    [InlineData("Pirate", "{1}")]
    [InlineData("Bear", "{2}")]
    public void Pirate_Hat_is_cheaper_for_Pirates_and_loots(string type, string cost)
    {
        var game = Start(out var me, "Mine");
        var mine = Mine(game, type: type);
        var hat = Play(game, "Pirate Hat", "{1}{U}");
        Equip(game, hat, cost, mine);
        Assert.Equal("3/3", PT(game, mine));
        var junk = Put(game, Creature("Junk"), P0, Zone.Hand);
        me.Want("Junk");
        Fight(game, [mine]);
        Assert.Equal((Zone.Graveyard, 1, 39), (In(game, junk), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assassin_Gauntlet_taps_the_opponents_creatures_attached_or_not(bool attach)
    {
        var game = Start(out var me, attach ? "P1|Mine" : "P1", new Do());
        var (one, two) = (Foe(game), Foe(game, "Two"));
        var mine = attach ? Mine(game) : default;
        var gauntlet = Play(game, "Assassin Gauntlet", "{2}{U}");
        Assert.Equal((true, true, mine), (Tapped(game, one), Tapped(game, two), On(game, gauntlet)));
        if (!attach)
        {
            mine = Mine(game);
            me.Want("Mine");
            Equip(game, gauntlet, "{2}", mine);
        }
        Assert.Equal(("3/3", false), (PT(game, mine), Tapped(game, mine)));
        var junk = Put(game, Creature("Junk"), P0, Zone.Hand);
        me.Want("Junk");
        Fight(game, [mine]);
        Assert.Equal((17, Zone.Graveyard, 1, 39), (Life(game, P1), In(game, junk), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard", 18)]
    [InlineData(false, "Battlefield,Battlefield", 17)]
    public void Spare_Dagger_may_be_thrown_as_its_bearer_attacks(bool yes, string zones, int life)
    {
        var game = Start(out var me, "Mine");
        var (mine, foe) = (Mine(game), Foe(game, toughness: 1));
        var dagger = Play(game, "Spare Dagger", "{1}");
        Equip(game, dagger, "{1}", mine);
        Assert.Equal("3/2", PT(game, mine));
        me.Want("Foe", yes: yes);
        Fight(game, [mine]);
        Assert.Equal((zones, life, Zone.Battlefield), (Zones(game, dagger, foe), Life(game, P1), In(game, mine)));
    }

    [Theory]
    [InlineData("Web-Shooters", "{1}{W}", "{2}", true)]
    [InlineData("Grasp of the Hieromancer", "{1}{W}", null, false)]
    public void Web_Shooters_and_Grasp_of_the_Hieromancer_tap_a_defender(string card, string cost, string equip, bool reach)
    {
        var game = Start(out var me, "Mine");
        var (mine, foe, idle) = (Mine(game), Foe(game), Foe(game, "Idle"));
        var it = Play(game, card, cost);
        if (equip is not null)
            Equip(game, it, equip, mine);
        Assert.Equal((mine, "3/3", reach), (On(game, it), PT(game, mine), Has(game, mine, "Reach")));
        me.Want("Mine|Foe");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((true, false, 17), (Tapped(game, foe), Tapped(game, idle), Life(game, P1)));
    }

    [Fact]
    public void Grasp_of_the_Hieromancer_on_the_opponents_creature_taps_mine()
    {
        var game = Start(new Do("Foe"), new Do("Other|Mine"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, "Other"));
        Play(game, "Grasp of the Hieromancer", "{1}{W}");
        Next(game, P1);
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.Equal((true, false), (Tapped(game, mine), Tapped(game, other)));
    }

    [Fact]
    public void Cement_Shoes_hold_their_bearer_down()
    {
        var game = Start(out var me, "Mine");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var shoes = Play(game, "Cement Shoes", "{1}");
        Equip(game, shoes, "{2}", mine);
        Assert.Equal("5/5", PT(game, mine));
        Begin(game, Step.End, P1);
        Assert.False(Tapped(game, mine));
        Begin(game, Step.End);
        Assert.Equal((true, false), (Tapped(game, mine), Tapped(game, other)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Tapped(game, mine));
        me.Want("Other");
        Equip(game, shoes, "{2}", other);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, mine));
    }

    [Theory]
    [InlineData(true, 18, "Battlefield")]
    [InlineData(false, 20, "Exile")]
    public void Morgul_Knife_Wound_asks_the_creatures_controller_for_two_life(bool pays, int life, string zone)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game, power: 4);
        Play(game, "Morgul-Knife Wound", "{1}{B}");
        Assert.Equal("1/2", PT(game, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal(("20:20", Zone.Battlefield), (Lives(game), In(game, foe)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, life, zone), (Life(game), Life(game, P1), In(game, foe).ToString()));
    }

    [Theory]
    [InlineData(true, 20, "Graveyard")]
    [InlineData(false, 19, "Battlefield")]
    public void Withercrown_empties_base_power_and_drains_the_creatures_controller(bool gives, int life, string zone)
    {
        var game = Start(new Do("Foe"), new Do(yes: gives));
        var foe = Foe(game, power: 4);
        Count(game, foe, "+1/+1", 1);
        Play(game, "Withercrown", "{1}{B}");
        Assert.Equal("1/3", PT(game, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal(("20:20", Zone.Battlefield), (Lives(game), In(game, foe)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, life, zone), (Life(game), Life(game, P1), In(game, foe).ToString()));
    }

    // ---- Abilities lost, and sizes with keywords for a kind of creature ----

    /// <summary>What a play says stands around its card: "Wolf", "P1 token Zombie", "dead Bear {3}{G}" (in the graveyard), "Enchantment {W}", "Desert", "Domri" …</summary>
    static ObjectId Some(Game game, string what)
    {
        var words = what.Split(' ');
        var who = words.Contains("P1") ? P1 : P0;
        var cost = words.FirstOrDefault(x => x.StartsWith('{'));
        var kind = words.Last(x => !x.StartsWith('{'));
        CardDefinition card = kind switch
        {
            "Forest" or "Island" or "Mountain" or "Swamp" or "Plains" => Named(kind),
            "Gate" or "Desert" => Thing(kind, "", "Land") with { Subtypes = [kind] },
            "Domri" => Named("Domri Rade"),
            "Artifact" or "Enchantment" or "Instant" or "Sorcery" or "Planeswalker" => Thing(kind, cost ?? "{1}", kind),
            _ => Creature(kind, type: kind, cost: cost ?? "{1}{G}"),
        };
        var id = Put(game, card with { IsToken = words.Contains("token"), Supertypes = words.Contains("legendary") ? ["Legendary"] : card.Supertypes }, who, words.Contains("dead") ? Zone.Graveyard : Zone.Battlefield);
        if (kind is "Planeswalker")
            Count(game, id, "loyalty", 3);
        return id;
    }

    static List<ObjectId> Every(Game game, string things) => [.. things.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => Some(game, x))];

    static string Sizes(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => PT(game, x)));

    static string Which(Game game, IEnumerable<ObjectId> ids, string keyword) => string.Join("", ids.Select(x => Has(game, x, keyword) ? "+" : "-"));

    /// <summary>The other player aims Unsummon at a creature with a ward of this much generic mana: one mana too little counters it.</summary>
    static void Warded(Game game, Voice foe, string name, ObjectId it, int ward)
    {
        foe.Want(name);
        Spend(game, "Unsummon", ward > 1 ? $"{{{ward - 1}}}{{U}}" : "{U}", by: P1, left: ward - 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Spend(game, "Unsummon", $"{{{ward}}}{{U}}", by: P1, left: ward);
        Assert.Equal((Zone.Hand, 0), (In(game, it), game.P1().Pool.Total));
    }

    [Fact]
    public void Dress_Down_takes_every_creatures_abilities_until_the_end_step()
    {
        var game = Start();
        var (drake, elves) = (Put(game, "Wind Drake", P1), Put(game, "Llanowar Elves"));
        var (before, after) = (Mine(game), Mine(game, "After"));
        Wear(game, "Medic's Kitesail", before);
        Assert.Equal((true, true, "G"), (Has(game, drake, "Flying"), Has(game, before, "Flying"), TapsFor(game, elves)));
        Next(game, P1);
        game.Emit(new Tapped(elves));
        var it = Play(game, "Dress Down", "{1}{U}");
        Assert.Equal((1, false, false, ""), (Hand(game), Has(game, drake, "Flying"), Has(game, before, "Flying"), TapsFor(game, elves)));
        Wear(game, "Medic's Kitesail", after);
        Assert.Equal((true, "3/2,3/2,2/2"), (Has(game, after, "Flying"), Sizes(game, [before, after, drake])));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Graveyard, true, "G"), (In(game, it), Has(game, drake, "Flying"), TapsFor(game, elves)));
    }

    [Fact]
    public void Sludge_Monster_slimes_as_it_enters_and_attacks()
    {
        var game = Start(out var me, "Wind Drake");
        var (drake, other, horror) = (Put(game, "Wind Drake", P1), Foe(game, power: 5, toughness: 5), Foe(game, "Horror", 5, 5, "Horror"));
        var it = Play(game, "Sludge Monster", "{3}{U}{U}");
        Assert.Equal((1, "2/2", false), (Counters(game, drake, "slime"), PT(game, drake), Has(game, drake, "Flying")));
        me.Want("Foe");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((1, "2/2"), (Counters(game, other, "slime"), PT(game, other)));
        Count(game, other, "+1/+1", 1);
        Count(game, horror, "slime", 1);
        Count(game, it, "slime", 1);
        Assert.Equal("3/3,5/5,5/5", Sizes(game, [other, horror, it]));
        Dies(game, it);
        Assert.Equal(("6/6", true), (PT(game, other), Has(game, drake, "Flying")));
    }

    [Theory]
    [InlineData("Sludge Monster", 0)]
    [InlineData("Foe", 1)]
    public void Sludge_Monster_slimes_another_creature_or_none(string wants, int slimed)
    {
        var game = Start(new Do(wants, few: true));
        var foe = Foe(game);
        var it = Cast(game, "Sludge Monster");
        Assert.Equal((slimed, 0), (Counters(game, foe, "slime"), Counters(game, it, "slime")));
    }

    [Fact]
    public void Kasminas_Transmutation_leaves_a_one_one_without_abilities()
    {
        var game = Start(new Do("Wind Drake"));
        var (drake, other) = (Put(game, "Wind Drake", P1), Put(game, "Wind Drake"));
        Count(game, drake, "+1/+1", 1);
        var it = Play(game, "Kasmina's Transmutation", "{1}{U}");
        Assert.Equal((drake, "2/2", false, "2/2", true), (On(game, it), PT(game, drake), Has(game, drake, "Flying"), PT(game, other), Has(game, other, "Flying")));
        Wear(game, "Medic's Kitesail", drake, P1);
        Assert.Equal(("3/2", true), (PT(game, drake), Has(game, drake, "Flying")));
        Dies(game, it);
        Assert.Equal("4/3", PT(game, drake));
    }

    [Theory]
    [InlineData("{B}", "3/3", true, false)]
    [InlineData("{G}", "3/3", false, true)]
    [InlineData("{B}{G}", "4/4", true, true)]
    [InlineData("{W}", "2/2", false, false)]
    public void Gift_of_the_Deity_looks_at_the_creatures_colors(string cost, string size, bool deathtouch, bool lures)
    {
        var game = Start(new Do("Mine"));
        var (mine, one, two) = (Mine(game, cost: cost), Foe(game, toughness: 9, power: 0), Foe(game, "Two", 0, 9));
        var (third, sleeper) = (Mine(game, "Third"), Foe(game, "Sleeper"));
        game.Emit(new Tapped(sleeper));
        Play(game, "Gift of the Deity", "{4}{G}");
        Assert.Equal((size, deathtouch), (PT(game, mine), Has(game, mine, "Deathtouch")));
        Fight(game, [mine, third], lures ? [(one, third)] : []);
        Assert.Equal(lures ? 18 : 18 - Now(game, mine).Power, Life(game, P1));
        if (lures)
            Assert.Equal(deathtouch ? "Graveyard,Graveyard" : "Battlefield,Battlefield", Zones(game, one, two));
    }

    [Fact]
    public void Coppercoat_Vanguard_wards_other_Humans()
    {
        var foe = new Voice();
        var game = Start(second: foe);
        var ids = Every(game, "Human|Bear|P1 Human");
        var it = Play(game, "Coppercoat Vanguard", "{1}{W}");
        Assert.Equal(("3/2,2/2,2/2,2/2", "+---"), (Sizes(game, [.. ids, it]), Which(game, [.. ids, it], "Ward")));
        Dies(game, ids[2]);
        Warded(game, foe, "Human", ids[0], 1);
    }

    [Fact]
    public void Flowering_of_the_White_Tree_tells_the_legendary_from_the_others()
    {
        var foe = new Voice();
        var game = Start(second: foe);
        var ids = Every(game, "legendary Elf|Bear|P1 legendary Human|P1 Bear");
        Play(game, "Flowering of the White Tree", "{W}{W}");
        Assert.Equal(("4/3,3/3,2/2,2/2", "+---"), (Sizes(game, ids), Which(game, ids, "Ward")));
        Warded(game, foe, "Elf", ids[0], 1);
    }

    [Fact]
    public void Thran_Power_Suit_counts_the_Auras_and_Equipment_on_its_bearer()
    {
        var foe = new Voice();
        var game = Start(new Do("Mine"), foe);
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var suit = Play(game, "Thran Power Suit", "{2}");
        Equip(game, suit, "{2}", mine);
        Assert.Equal(("3/3", true), (PT(game, mine), Has(game, mine, "Ward")));
        Wear(game, "Hard Cover", mine, P1);
        Wear(game, "Diviner's Wand", mine);
        Wear(game, "Diviner's Wand", other);
        Assert.Equal("5/7,2/2", Sizes(game, [mine, other]));
        Warded(game, foe, "Mine", mine, 2);
    }

    [Fact]
    public void Hold_the_Gates_gives_toughness_for_Gates_and_vigilance_without()
    {
        var game = Start();
        var ids = Every(game, "Bear|P1 Bear");
        Every(game, "P1 Gate|Desert");
        Play(game, "Hold the Gates", "{2}{W}");
        Assert.Equal(("2/2,2/2", "+-"), (Sizes(game, ids), Which(game, ids, "Vigilance")));
        Every(game, "Gate|Gate");
        Assert.Equal("2/4,2/2", Sizes(game, ids));
    }

    [Fact]
    public void Ferocity_of_the_Wilds_helps_my_attackers_that_arent_Human()
    {
        var game = Start();
        var ids = Every(game, "Bear|Human|Wolf|P1 Bear");
        Play(game, "Ferocity of the Wilds", "{2}{R}");
        Assert.Equal("2/2,2/2,2/2,2/2", Sizes(game, ids));
        Combat(game, Step.DeclareAttackers, [ids[0], ids[1]]);
        Assert.Equal(("3/2,2/2,2/2,2/2", "+---"), (Sizes(game, ids), Which(game, ids, "Trample")));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Combat(game, Step.DeclareAttackers, [ids[3]]);
        Assert.Equal("2/2", PT(game, ids[3]));
    }

    [Fact]
    public void Mikaeus_returns_my_others_that_arent_Human_once()
    {
        var game = Start();
        var ids = Every(game, "Bear|Human|P1 Bear");
        var it = Play(game, "Mikaeus, the Unhallowed", "{3}{B}{B}{B}");
        Assert.Equal(("3/3,2/2,2/2,5/5", "+---", true), (Sizes(game, [.. ids, it]), Which(game, [.. ids, it], "Undying"), Has(game, it, "Intimidate")));
        Dies(game, ids[0]);
        Assert.Equal((Zone.Battlefield, 1, "4/4"), (In(game, ids[0]), Counters(game, ids[0]), PT(game, ids[0])));
        Dies(game, ids[0]);
        Dies(game, ids[1]);
        Assert.Equal("Graveyard,Graveyard", Zones(game, ids[0], ids[1]));
        var last = Some(game, "Wolf");
        Cast(game, "Day of Judgment");
        Assert.Equal(("Battlefield,Graveyard,Graveyard", "3/3"), (Zones(game, last, it, ids[2]), PT(game, last)));
    }

    [Fact]
    public void Mikaeus_destroys_a_Human_that_hurts_his_player()
    {
        var game = Start();
        var it = Put(game, "Mikaeus, the Unhallowed");
        var ids = Every(game, "P1 Human|P1 Bear|Human|P1 Human");
        Hit(game, ids[0], P1, 1, false);
        Hit(game, ids[1], P0, 1, false);
        Hit(game, ids[0], it, 1);
        Assert.Equal("Battlefield,Battlefield", Zones(game, ids[0], ids[1]));
        Hit(game, ids[2], P0, 1, false);
        Assert.Equal(Zone.Graveyard, In(game, ids[2]));
        var giant = Foe(game, "Giant", 9, 9);
        Next(game, P1);
        Fight(game, [giant, ids[0]], (it, giant));
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Battlefield", 16), (Zones(game, ids[0], ids[3], it, giant), Life(game)));
    }

    [Theory]
    [InlineData("Always Watching", "{1}{W}{W}", "Bear|token Bear|P1 Bear", "3/3,2/2,2/2", "+--")]
    [InlineData("Captain of the Watch", "{4}{W}{W}", "Soldier|Bear|P1 Soldier", "3/3,2/2,2/2", "+--")]
    public void Always_Watching_and_Captain_of_the_Watch_keep_their_kind_awake(string card, string cost, string things, string sizes, string awake)
    {
        var game = Start();
        var ids = Every(game, things);
        var it = Play(game, card, cost);
        Assert.Equal((sizes, awake), (Sizes(game, ids), Which(game, ids, "Vigilance")));
        if (card != "Captain of the Watch")
            return;
        Assert.Equal(("3 2/2 White Creature Soldier", "3/3", true), (Made(game), PT(game, it), Has(game, it, "Vigilance")));
        Assert.Equal("+++", Which(game, Tokens(game).Select(x => x.Id), "Vigilance"));
        Dies(game, it);
        Assert.Equal("3 1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Raksha_Golden_Cub_leads_Cats_while_equipped()
    {
        var game = Start();
        var ids = Every(game, "Cat|Bear|P1 Cat");
        var it = Play(game, "Raksha Golden Cub", "{5}{W}{W}");
        Assert.Equal(("2/2,2/2,2/2,3/4", true), (Sizes(game, [.. ids, it]), Has(game, it, "Vigilance")));
        Wear(game, "Hard Cover", it);
        Assert.Equal("2/2", PT(game, ids[0]));
        var knife = Wear(game, "Diviner's Wand", it);
        Assert.Equal(("4/4,2/2,2/2,5/8", "+--+"), (Sizes(game, [.. ids, it]), Which(game, [.. ids, it], "DoubleStrike")));
        Dies(game, knife);
        Assert.Equal(("2/2", false), (PT(game, ids[0]), Has(game, it, "DoubleStrike")));
    }

    [Fact]
    public void Chronicle_of_Victory_leads_a_type_and_draws_for_its_spells()
    {
        var game = Start(new Do("P1", says: "Goblin"), new Do("P0"));
        var ids = Every(game, "Goblin|Bear|P1 Goblin");
        Play(game, "Chronicle of Victory", "{6}");
        Assert.Equal(("4/4,2/2,2/2", "+--", "+--"), (Sizes(game, ids), Which(game, ids, "FirstStrike"), Which(game, ids, "Trample")));
        Cast(game, Creature("Cub"));
        Cast(game, "Tarfire", P1);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Cast(game, "Tarfire");
        Assert.Equal(1, Hand(game));
        var goblin = Cast(game, Creature("Runt", type: "Goblin"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((2, Zone.Stack), (Hand(game), In(game, goblin)));
    }

    [Fact]
    public void On_Wings_of_Gold_lifts_Zombies_and_tokens_and_makes_one_when_cards_leave_the_graveyard()
    {
        const string zombie = " 2/2 White Creature Zombie";
        var game = Start(new Do("P0"));
        var ids = Every(game, "Zombie|token Bear|token Zombie|Bear|P1 token Zombie");
        Play(game, "On Wings of Gold", "{3}{W}");
        Assert.Equal(("3/3,3/3,3/3,2/2,2/2", "+++--"), (Sizes(game, ids), Which(game, ids, "Flying")));
        Every(game, "dead Bear|dead Bear|dead Bear|P1 dead Bear");
        foreach (var id in ids[..3])
            Dies(game, id);
        game.MoveToZone(game.P1().Graveyard[0], Zone.Exile);
        Settle(game);
        Assert.Equal("", Made(game));
        PlayLand(game, "Bojuka Bog");
        Assert.Equal((0, "1" + zombie), (Buried(game), Made(game)));
        var card = Some(game, "dead Bear");
        game.MoveToZone(card, Zone.Hand);
        Settle(game);
        Assert.Equal(("2" + zombie, "++"), (Made(game), Which(game, Tokens(game).Select(x => x.Id), "Flying")));
    }

    [Fact]
    public void Elvish_Champion_leads_all_other_Elves_through_the_forest()
    {
        var game = Start();
        var ids = Every(game, "Elf|P1 Elf|Bear|P1 Bear");
        var it = Play(game, "Elvish Champion", "{1}{G}{G}");
        Assert.Equal(("3/3,3/3,2/2,2/2,2/2", "++---"), (Sizes(game, [.. ids, it]), Which(game, [.. ids, it], "Forestwalk")));
        Fight(game, [ids[0]], (ids[3], ids[0]));
        Assert.Equal(20, Life(game, P1));
        game.Emit(new Untapped(ids[0]));
        ids[3] = Some(game, "P1 Bear");
        Some(game, "P1 Forest");
        Fight(game, [ids[0]], (ids[3], ids[0]));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Sky_Tether_grounds_and_holds_back_its_creature()
    {
        var game = Start(new Do("Wind Drake"));
        var drake = Put(game, "Wind Drake");
        Play(game, "Sky Tether", "{W}");
        Assert.Equal(("2/2", false, true), (PT(game, drake), Has(game, drake, "Flying"), Has(game, drake, "Defender")));
        Fight(game, [drake]);
        Assert.Equal(20, Life(game, P1));
        Wear(game, "Medic's Kitesail", drake);
        Assert.True(Has(game, drake, "Flying"));
    }

    [Fact]
    public void Auramancers_Guise_counts_every_Aura_on_its_creature()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Auramancer's Guise", "{2}{U}{U}");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        Wear(game, "Hard Cover", mine, P1);
        Wear(game, "Diviner's Wand", mine);
        Wear(game, "Hard Cover", Mine(game, "Other"));
        Assert.Equal("6/8", PT(game, mine));
    }

    [Theory]
    [InlineData("P1 Rogue|Elf", "2/2")]
    [InlineData("Cleric|Cleric", "3/2")]
    [InlineData("Cleric|Rogue|Warrior|Wizard|Wizard", "6/2")]
    public void Ravagers_Mace_counts_the_party(string things, string size)
    {
        var game = Start(out var me, "Mine");
        var mine = Mine(game);
        Every(game, things);
        var mace = Play(game, "Ravager's Mace", "{1}{B}{R}");
        Assert.Equal((mine, size, true), (On(game, mace), PT(game, mine), Has(game, mine, "Menace")));
        me.Want("Other");
        var other = Mine(game, "Other");
        Equip(game, mace, "{2}{B}{R}", other);
    }

    [Fact]
    public void Ravagers_Mace_counts_a_Cleric_Wizard_where_it_is_missing()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine") with { Subtypes = ["Cleric", "Wizard"] }, P0);
        Wear(game, "Ravager's Mace", mine);
        Assert.Equal("3/2", PT(game, mine));
        Some(game, "Cleric");
        Assert.Equal("4/2", PT(game, mine));
    }

    [Fact]
    public void Short_Circuit_weakens_what_is_a_creature()
    {
        var game = Start(new Do("Smuggler's Copter"));
        var copter = Put(game, "Smuggler's Copter", P1);
        Mine(game);
        Foe(game);
        var land = Put(game, "Forest", P1);
        Next(game, P1);
        Assert.True(Has(game, copter, "Flying"));
        var it = Play(game, "Short Circuit", "{1}{U}");
        Assert.Equal((copter, true), (On(game, it), Has(game, copter, "Flying")));
        Use(game, copter, "crew", P1);
        Assert.Equal(("0/3", false, Zone.Battlefield), (PT(game, copter), Has(game, copter, "Flying"), In(game, land)));
    }

    // ---- "As long as" something holds, this creature is larger and has a keyword ----

    /// <summary>"Close" is what almost fulfils the condition; the last of "right" fulfils it, until it is gone.</summary>
    [Theory]
    [InlineData("Hungry Ridgewolf", "{1}{R}", "2/2", "3/2", "Trample", "P1 Wolf|Bear", "Wolf")]
    [InlineData("Hungry Ridgewolf", "{1}{R}", "2/2", "3/2", "Trample", "P1 Werewolf", "Werewolf")]
    [InlineData("Aerial Engineer", "{2}{W}{U}", "2/4", "4/4", "Flying", "P1 Artifact|Enchantment", "Artifact")]
    [InlineData("Bant Sureblade", "{G}{W}", "2/1", "3/2", "FirstStrike", "P1 Bear {G}{W}|Bear {1}{G}|Artifact", "Enchantment {U}{R}")]
    [InlineData("Charging War Boar", "{1}{R}{G}", "3/1", "4/2", "Trample", "P1 Domri|Planeswalker", "Domri")]
    [InlineData("Battle Brawler", "{1}{B}", "2/2", "3/2", "FirstStrike", "P1 Bear {R}|Bear {U}|Mountain", "Enchantment {W}")]
    [InlineData("Battle Brawler", "{1}{B}", "2/2", "3/2", "FirstStrike", "", "Bear {R}")]
    [InlineData("Sidewinder Naga", "{2}{G}", "3/2", "4/2", "Trample", "P1 Desert|P1 dead Desert|dead Forest|Forest", "Desert")]
    [InlineData("Sidewinder Naga", "{2}{G}", "3/2", "4/2", "Trample", "", "dead Desert")]
    [InlineData("Woodborn Behemoth", "{3}{G}{G}", "4/4", "8/8", "Trample", "Forest|Forest|Forest|Forest|Forest|Forest|Forest|P1 Forest|Bear", "Desert")]
    [InlineData("Ghitu Lavarunner", "{R}", "1/2", "2/2", "Haste", "dead Instant|dead Bear|P1 dead Sorcery", "dead Sorcery")]
    [InlineData("Ghitu Lavarunner", "{R}", "1/2", "2/2", "Haste", "dead Sorcery", "dead Sorcery")]
    [InlineData("Aven Heartstabber", "{U}{B}", "1/1", "3/3", "Deathtouch", "dead Forest|dead Bear {G}|dead Artifact {1}|dead Bear {1}{G}|dead Bear {2}{G}|P1 dead Bear {7}", "dead Bear {3}{G}")]
    public void A_creature_is_larger_with_a_keyword_as_long_as_Hungry_Ridgewolf_Aerial_Engineer_Bant_Sureblade_and_others_say(string card, string cost, string small, string large, string keyword, string close, string right)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.Equal((small, false), (PT(game, it), Has(game, it, keyword)));
        Every(game, close);
        Assert.Equal((small, false), (PT(game, it), Has(game, it, keyword)));
        var that = Some(game, right);
        Assert.Equal((large, true), (PT(game, it), Has(game, it, keyword)));
        game.MoveToZone(that, Zone.Exile);
        Settle(game);
        Assert.Equal((small, false), (PT(game, it), Has(game, it, keyword)));
    }

    [Theory]
    [InlineData("Ghitu Lavarunner", true)]
    [InlineData("Ghitu Lavarunner", false)]
    public void Ghitu_Lavarunner_attacks_at_once_with_two_spells_behind_it(string card, bool two)
    {
        var game = Start();
        Every(game, two ? "dead Instant|dead Sorcery" : "dead Instant");
        var it = Cast(game, card);
        Fight(game, [it]);
        Assert.Equal(two ? 18 : 20, Life(game, P1));
    }

    [Fact]
    public void Aven_Heartstabber_mills_two_and_draws_as_it_dies()
    {
        var game = Start();
        var (third, second, first) = (Top(game, Creature("Third")), Top(game, Creature("Second")), Top(game, Creature("First")));
        var it = Play(game, "Aven Heartstabber", "{U}{B}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Assert.Equal("Graveyard,Graveyard,Hand", Zones(game, first, second, third));
    }

    [Theory]
    [InlineData("Blood Baron of Vizkopa", "{3}{W}{B}", 30, 10, true)]
    [InlineData("Blood Baron of Vizkopa", "{3}{W}{B}", 29, 10, false)]
    [InlineData("Blood Baron of Vizkopa", "{3}{W}{B}", 30, 11, false)]
    [InlineData("Serra Ascendant", "{W}", 30, 20, true)]
    [InlineData("Serra Ascendant", "{W}", 29, 30, false)]
    [InlineData("Guul Draz Vampire", "{B}", 20, 10, true)]
    [InlineData("Guul Draz Vampire", "{B}", 5, 11, false)]
    public void Blood_Baron_of_Vizkopa_Serra_Ascendant_and_Guul_Draz_Vampire_look_at_life(string card, string cost, int mine, int theirs, bool grown)
    {
        var game = Start();
        var it = Play(game, card, cost);
        game.Emit(new LifeChanged(P0, mine - 20, "test"));
        game.Emit(new LifeChanged(P1, theirs - 20, "test"));
        var (small, large, keyword) = card switch { "Blood Baron of Vizkopa" => ("4/4", "10/10", "Flying"), "Serra Ascendant" => ("1/1", "6/6", "Flying"), _ => ("1/1", "3/2", "Intimidate") };
        Assert.Equal((grown ? large : small, grown, card != "Guul Draz Vampire"), (PT(game, it), Has(game, it, keyword), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData("{B}", true)]
    [InlineData("{W}", true)]
    [InlineData("{G}", false)]
    public void Blood_Baron_of_Vizkopa_is_protected_from_white_and_from_black(string cost, bool safe)
    {
        var game = Start();
        var it = Put(game, "Blood Baron of Vizkopa");
        Hit(game, Foe(game, cost: cost), it, 2);
        Assert.Equal(safe ? 0 : 2, Damage(game, it));
    }

    [Theory]
    [InlineData("{1}{G}", 17)]
    [InlineData("{1}{B}", 20)]
    public void Guul_Draz_Vampire_intimidates_all_but_black_creatures(string cost, int life)
    {
        var game = Start();
        game.Emit(new LifeChanged(P1, -10, "test"));
        var (it, foe) = (Put(game, "Guul Draz Vampire"), Foe(game, cost: cost));
        Fight(game, [it], (foe, it));
        Assert.Equal(life - 10, Life(game, P1));
    }

    [Fact]
    public void Secretkeeper_wants_more_cards_in_hand_than_the_opponent()
    {
        var game = Start();
        var it = Play(game, "Secretkeeper", "{3}{U}");
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Flying")));
        Held(game, "Shock");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        Held(game, "Shock", P1);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Cloister_Gargoyle_flies_once_a_dungeon_is_completed()
    {
        var game = Start(new Do(says: "Phandelver"));
        var it = Play(game, "Cloister Gargoyle", "{2}{W}");
        Assert.Equal((1, "0/4", false), (game.P0().DungeonRoom, PT(game, it), Has(game, it, "Flying")));
        for (var i = 0; i < 2; i++)
            Cast(game, "Cloister Gargoyle");
        // (A room may have put a +1/+1 counter on it.)
        Assert.Equal((0, false), (Now(game, it).Power - Counters(game, it), Has(game, it, "Flying")));
        Cast(game, "Cloister Gargoyle");
        Assert.Equal((0, 3, true), (game.P0().DungeonRoom, Now(game, it).Power - Counters(game, it), Has(game, it, "Flying")));
        Assert.Equal("0/4", PT(game, Enter(game, "Cloister Gargoyle", P1)));
    }

    [Fact]
    public void Evangel_of_Synthesis_grows_with_the_second_card_drawn_in_a_turn()
    {
        var game = Start(new Do("Junk"));
        var junk = Put(game, Creature("Junk"), P0, Zone.Hand);
        var it = Play(game, "Evangel of Synthesis", "{U}{B}");
        Assert.Equal((Zone.Graveyard, 1, "2/3", false), (In(game, junk), Hand(game), PT(game, it), Has(game, it, "Menace")));
        Cast(game, "Opt");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Menace")));
        Next(game, P1);
        Cast(game, "Divination", P1);
        Assert.Equal(("2/3", false), (PT(game, it), Has(game, it, "Menace")));
    }

    [Fact]
    public void Armed_Assailant_is_larger_while_equipped()
    {
        var game = Start();
        var it = Play(game, "Armed Assailant", "{2}{B}");
        Wear(game, "Deviant Glee", it);
        Assert.Equal(("3/4", "Deathtouch"), (PT(game, it), All(game, it, "Deathtouch", "Menace")));
        Wear(game, "Diviner's Wand", it, P1);
        Assert.Equal(("5/4", "Deathtouch,Menace"), (PT(game, it), All(game, it, "Deathtouch", "Menace")));
    }

    [Fact]
    public void Vampire_Nocturnus_shows_the_top_card_and_rises_while_it_is_black()
    {
        var game = Start();
        var ids = Every(game, "Vampire|Bear|P1 Vampire");
        var it = Play(game, "Vampire Nocturnus", "{1}{B}{B}{B}");
        Assert.Equal("2/2,2/2,2/2,3/3", Sizes(game, [.. ids, it]));
        Assert.DoesNotContain(game.P0().Library[0], HiddenInformation.Hidden(game.State, P1));
        Top(game, Creature("Night", cost: "{B}"));
        Settle(game);
        Assert.Equal(("4/3,2/2,2/2,5/4", "+--+"), (Sizes(game, [.. ids, it]), Which(game, [.. ids, it], "Flying")));
        Assert.DoesNotContain(game.P0().Library[0], HiddenInformation.Hidden(game.State, P1));
        Assert.Contains(game.P0().Library[1], HiddenInformation.Hidden(game.State, P1));
        Top(game, Creature("Day", cost: "{W}"));
        Top(game, Creature("Night", cost: "{B}"), P1);
        Assert.Equal("2/2,2/2,2/2,3/3", Sizes(game, [.. ids, it]));
    }

    [Theory]
    [InlineData("Wingrattle Scarecrow", true, "Battlefield")]
    [InlineData("Wingrattle Scarecrow", false, "Battlefield")]
    [InlineData("Rattleblaze Scarecrow", true, "Battlefield")]
    public void Wingrattle_and_Rattleblaze_Scarecrow_persist_beside_a_black_creature_that_dies_with_them(string card, bool first, string zone)
    {
        var game = Start();
        var black = first ? Some(game, "Bear {B}") : default;
        var it = Put(game, card);
        if (!first)
            black = Some(game, "Bear {B}");
        Cast(game, "Day of Judgment");
        Assert.Equal((zone, 1, Zone.Graveyard), (In(game, it).ToString(), Counters(game, it, "-1/-1"), In(game, black)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    // ---- Power and toughness that count ----

    static void TapLands(Game game)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList())
            game.Emit(new Tapped(land.Id));
    }

    [Theory]
    [InlineData("Dauntless Dourbark", "{3}{G}", "Forest|P1 Forest|Bear|P1 Treefolk", "2/2", "Treefolk", "3/3")]
    [InlineData("Dauntless Dourbark", "{3}{G}", "Desert", "1/1", "Forest", "2/2")]
    [InlineData("Abomination of Llanowar", "{1}{B}{G}", "P1 Elf|dead Elf|P1 dead Elf|Bear", "2/2", "Elf", "3/3")]
    [InlineData("Soulless One", "{3}{B}", "P1 Zombie|dead Zombie|P1 dead Zombie|dead Bear|Bear", "4/4", "Zombie", "5/5")]
    [InlineData("Lost Order of Jarkeld", "{2}{W}{W}", "Bear|P1 Bear|P1 Artifact", "2/2", "P1 Human", "3/3")]
    [InlineData("Allosaurus Rider", "{5}{G}{G}", "Forest|Desert|P1 Forest", "3/3", "Gate", "4/4")]
    [InlineData("Gaea's Avenger", "{1}{G}{G}", "Artifact|P1 Artifact|P1 Bear", "2/2", "P1 Artifact", "3/3")]
    [InlineData("An-Havva Constable", "{1}{G}{G}", "Bear {G}|P1 Bear {G}|Bear {W}|Enchantment {G}", "2/4", "Bear {G}{W}", "2/5")]
    [InlineData("Haunting Apparition", "{1}{U}{B}", "P1 dead Bear {G}|dead Bear {G}|P1 dead Sorcery {G}|P1 dead Bear {R}", "2/2", "P1 dead Elf {G}", "3/2")]
    [InlineData("Nighthawk Scavenger", "{1}{B}{B}", "P1 dead Bear|P1 dead Elf|dead Artifact", "2/3", "P1 dead Sorcery", "3/3")]
    [InlineData("Skyshroud War Beast", "{1}{G}", "P1 Desert|Desert|P1 Forest", "1/1", "P1 Gate", "2/2")]
    [InlineData("Keldon Warlord", "{2}{R}{R}", "Bear|Wall|P1 Bear", "2/2", "Elf", "3/3")]
    [InlineData("Wilderness Elemental", "{1}{R}{G}", "P1 Desert|Desert|P1 Forest", "1/3", "P1 Gate", "2/3")]
    [InlineData("Chameleon Spirit", "{3}{U}", "P1 Bear {R}|Bear {R}|P1 Enchantment {R}{W}|P1 Bear {G}", "2/2", "P1 Bear {R}", "3/3", "Red")]
    [InlineData("Detritivore", "{2}{R}{R}", "P1 dead Desert|dead Desert|P1 dead Forest|P1 Desert", "1/1", "P1 dead Gate", "2/2")]
    [InlineData("Necrogoyf", "{3}{B}{B}", "dead Bear|P1 dead Elf|dead Sorcery", "2/4", "dead Human", "3/4")]
    [InlineData("Caller of the Hunt", "{2}{G}", "Goblin|P1 Goblin|Bear|dead Goblin", "2/2", "Goblin", "3/3", "Goblin")]
    [InlineData("Lord of Extinction", "{3}{B}{G}", "dead Bear|P1 dead Sorcery|Bear", "2/2", "P1 dead Desert", "3/3")]
    public void Dauntless_Dourbark_Soulless_One_Lost_Order_Allosaurus_Rider_and_others_are_as_large_as_what_they_count(string card, string cost, string things, string size, string more, string larger, string says = null)
    {
        var game = Start(new Do(says: says));
        Every(game, things);
        TapLands(game);
        var it = Play(game, card, cost);
        Assert.Equal(size, PT(game, it));
        var that = Some(game, more);
        Assert.Equal(larger, PT(game, it));
        game.MoveToZone(that, Zone.Exile);
        Settle(game);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("Haunting Apparition", "Flying")]
    [InlineData("Nighthawk Scavenger", "Flying,Deathtouch,Lifelink")]
    [InlineData("Wilderness Elemental", "Trample")]
    [InlineData("Skyshroud War Beast", "Trample")]
    [InlineData("Abomination of Llanowar", "Vigilance,Menace")]
    [InlineData("Charging War Boar", "Haste")]
    public void The_keywords_of_Haunting_Apparition_Charging_War_Boar_and_others(string card, string keywords)
    {
        var game = Start();
        Some(game, "P1 Desert");
        Assert.Equal(keywords, All(game, Put(game, card), "Flying", "Deathtouch", "Lifelink", "Trample", "Vigilance", "Menace", "Haste"));
    }

    [Fact]
    public void Abomination_of_Llanowar_and_Lord_of_Extinction_count_themselves_in_the_graveyard()
    {
        var game = Start();
        var (elf, lord) = (Dead(game, "Abomination of Llanowar"), Dead(game, "Lord of Extinction"));
        Some(game, "Elf");
        Assert.Equal(("2/2", "2/2"), (PT(game, elf), PT(game, lord)));
    }

    [Fact]
    public void Dauntless_Dourbark_tramples_beside_another_Treefolk_and_counts_a_Forest_Treefolk_twice()
    {
        var game = Start();
        var it = Put(game, "Dauntless Dourbark");
        Every(game, "P1 Treefolk|Bear");
        Assert.Equal(("1/1", false), (PT(game, it), Has(game, it, "Trample")));
        Put(game, Creature("Grove") with { Types = ["Land", "Creature"], Subtypes = ["Forest", "Treefolk"] }, P0);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("{G}", "{1}{G}", true)]
    [InlineData("{G}", "{W}", false)]
    public void Allosaurus_Rider_may_cost_two_green_cards(string one, string two, bool can)
    {
        var game = Start();
        Some(game, "Forest");
        TapLands(game);
        var held = Held(game, "Allosaurus Rider");
        var (first, second) = (Put(game, Creature("One", cost: one), P0, Zone.Hand), Put(game, Creature("Two", cost: two), P0, Zone.Hand));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var way = game.LegalActions(P0).OfType<CastSpell>().SingleOrDefault(x => x.Card == held);
        Assert.Equal(can, way is not null);
        if (!can)
            return;
        game.Take(way, P0);
        Settle(game);
        Assert.Equal(("Battlefield,Exile,Exile", "2/2"), (Zones(game, held, first, second), PT(game, held)));
    }

    [Fact]
    public void Mwonvuli_Ooze_grows_by_two_an_age_until_it_isnt_paid_for()
    {
        var game = Start();
        var it = Play(game, "Mwonvuli Ooze", "{G}");
        Every(game, "Forest|Forest|Forest|Forest|Forest");
        Assert.Equal("1/1", PT(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(("3/3", 1, 2), (PT(game, it), Counters(game, it, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("5/5", 2, 4), (PT(game, it), Counters(game, it, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Pallimud_counts_the_opponents_tapped_lands()
    {
        var game = Start();
        Every(game, "Forest|P1 Bear");
        TapLands(game);
        var theirs = Every(game, "P1 Forest|P1 Desert");
        var it = Play(game, "Pallimud", "{2}{R}");
        Assert.Equal("0/3", PT(game, it));
        game.Emit(new Tapped(theirs[0]));
        game.Emit(new Tapped(theirs[1]));
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Gaeas_Liege_counts_my_forests_until_it_attacks()
    {
        var game = Start();
        Every(game, "Forest|Forest|Forest|P1 Forest|P1 Desert|P1 Desert");
        TapLands(game);
        var it = Play(game, "Gaea's Liege", "{3}{G}{G}{G}");
        Assert.Equal("3/3", PT(game, it));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("1/1", PT(game, it));
        game.Emit(new CombatEnded());
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Gaeas_Liege_makes_a_land_a_Forest_while_it_stays()
    {
        var game = Start(new Do("Desert"));
        Some(game, "Forest");
        TapLands(game);
        var (it, land) = (Put(game, "Gaea's Liege"), Put(game, "Island", P1));
        var desert = Some(game, "P1 Desert");
        Pay(game, it, "{T}");
        Assert.Equal(("Colorless Land Forest", "G", "U"), (Looks(game, desert), TapsFor(game, desert), TapsFor(game, land)));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, desert));
        Dies(game, it);
        Assert.Equal(("Colorless Land Desert", ""), (Looks(game, desert), TapsFor(game, desert)));
    }

    [Theory]
    [InlineData("Detritivore")]
    [InlineData("Fungal Behemoth")]
    public void Detritivore_and_Fungal_Behemoth_cant_be_suspended_for_nothing(string card)
    {
        var game = Start();
        var held = Held(game, card);
        Assert.Empty(Ways(game, held, card == "Detritivore" ? "{3}{R}" : "{G}{G}", "suspend"));
        Assert.NotEmpty(Ways(game, held, card == "Detritivore" ? "{4}{R}" : "{1}{G}{G}", "suspend"));
    }

    [Fact]
    public void Detritivore_eats_a_nonbasic_land_with_each_counter_gone()
    {
        var game = Start();
        var (basic, one, two) = (Some(game, "P1 Forest"), Some(game, "P1 Desert"), Some(game, "P1 Gate"));
        var it = Spend(game, "Detritivore", "{5}{R}", "suspend");
        Assert.Equal((Zone.Exile, 2), (In(game, it), Counters(game, it, "time")));
        Turn(game, P1);
        Assert.Equal((2, 0), (Counters(game, it, "time"), Buried(game, P1)));
        Turn(game, P0);
        Assert.Equal((1, 1, Zone.Exile), (Counters(game, it, "time"), Buried(game, P1), In(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", "2/2", true), (Zones(game, basic, one, two), PT(game, it), Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Fungal_Behemoth_is_as_large_as_my_counters_twice_its_own()
    {
        var game = Start();
        var ids = Every(game, "Bear|P1 Bear");
        Count(game, ids[0], "+1/+1", 2);
        Count(game, ids[1], "+1/+1", 1);
        var it = Play(game, "Fungal Behemoth", "{3}{G}");
        Assert.Equal("2/2", PT(game, it));
        Count(game, it, "+1/+1", 2);
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fungal_Behemoth_may_put_a_counter_as_its_time_runs(bool puts)
    {
        var game = Start(new Do("Bear", no: puts ? null : "counter"));
        var bear = Some(game, "Bear");
        var it = Spend(game, "Fungal Behemoth", "{2}{G}{G}", "suspend");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((puts ? 1 : 0, 1), (Counters(game, bear), Counters(game, it, "time")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((puts ? 2 : 0, puts ? Zone.Battlefield : Zone.Graveyard), (Counters(game, bear), In(game, it)));
        if (puts)
            Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Necrogoyf_has_each_player_discard_in_their_own_upkeep()
    {
        var game = Start();
        Put(game, "Necrogoyf");
        var (mine, theirs) = (Held(game, "Shock"), Held(game, "Shock", P1));
        Held(game, "Shock", P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((1, 1, Zone.Hand), (Hand(game, P1), Buried(game, P1), In(game, mine)));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((Zone.Graveyard, 1), (In(game, mine), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{1}{B}{B}", "Battlefield")]
    [InlineData("{2}{B}", "Graveyard")]
    public void Necrogoyf_discarded_may_be_cast_with_madness(string mana, string zone)
    {
        var game = Start();
        var held = Held(game, "Necrogoyf");
        Pool(game, mana);
        game.Discard(P0, held);
        Settle(game);
        Assert.Equal(zone, In(game, held).ToString());
    }

    [Fact]
    public void Dauthi_Warlord_counts_creatures_with_shadow()
    {
        var game = Start();
        var (slayer, bear) = (Put(game, "Dauthi Slayer", P1), Foe(game));
        Dead(game, "Dauthi Slayer");
        var it = Play(game, "Dauthi Warlord", "{1}{B}");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "Shadow")));
        Dies(game, slayer);
        Assert.Equal("1/1", PT(game, it));
        Fight(game, [it], (bear, it));
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Entropic_Specter_is_as_large_as_the_opponents_hand_and_thins_it()
    {
        var game = Start();
        Held(game, "Shock");
        foreach (var _ in new int[3])
            Held(game, "Shock", P1);
        var it = Play(game, "Entropic Specter", "{3}{B}{B}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal((17, 2, 1, "2/2"), (Life(game, P1), Hand(game, P1), Hand(game), PT(game, it)));
        Hit(game, it, P0, 1, false);
        Assert.Equal((2, 0), (Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Dragon_Man_takes_the_greatest_value_of_my_noncreatures_and_returns_for_a_card()
    {
        var game = Start(new Do("Junk"));
        Every(game, "Bear {7}|dead Bear {6}|P1 Artifact {9}|P1 dead Sorcery {9}");
        var it = Play(game, "Dragon Man, Reformed Robot", "{2}{W}{U}");
        Assert.Equal(("0/5", true), (PT(game, it), Has(game, it, "Flying")));
        Every(game, "Artifact {3}|Enchantment {1}");
        Assert.Equal("3/5", PT(game, it));
        Some(game, "dead Sorcery {5}");
        Assert.Equal("5/5", PT(game, it));
        Dies(game, it);
        bool Returns(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it);
        }
        Assert.False(Returns("{2}{W}{U}"));
        var junk = Put(game, Creature("Junk"), P0, Zone.Hand);
        Assert.Equal((false, true), (Returns("{1}{W}{U}"), Returns("{2}{W}{U}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(("Battlefield,Graveyard", 0), (Zones(game, it, junk), game.P0().Pool.Total));
    }

    [Fact]
    public void Masumaro_is_twice_as_large_as_the_hand()
    {
        var game = Start();
        Held(game, "Shock");
        Held(game, "Shock", P1);
        Held(game, "Shock", P1);
        var it = Play(game, "Masumaro, First to Live", "{3}{G}{G}{G}");
        Assert.Equal("2/2", PT(game, it));
        Held(game, "Shock");
        Assert.Equal("4/4", PT(game, it));
    }

    // ---- Untapping in the other player's untap step ----

    [Fact]
    public void Murkfiend_Liege_leads_green_and_blue_and_untaps_them_in_the_others_untap_step()
    {
        var game = Start();
        var ids = Every(game, "Bear {G}|Elf {U}|Wolf {G}{U}|Goblin {R}|P1 Bear {G}");
        var stone = Some(game, "Artifact");
        var it = Play(game, "Murkfiend Liege", "{2}{G}{U}{G}");
        Assert.Equal("3/3,3/3,4/4,2/2,2/2,4/4", Sizes(game, [.. ids, it]));
        ObjectId[] all = [.. ids, stone, it];
        foreach (var id in all)
            game.Emit(new Tapped(id));
        Turn(game, P1);
        Assert.Equal("False,False,False,True,False,True,False", string.Join(",", all.Select(x => Tapped(game, x))));
    }

    [Fact]
    public void Ivorytusk_Fortress_untaps_creatures_with_a_counter_in_the_others_untap_step()
    {
        var game = Start();
        var ids = Every(game, "Bear|Elf|Wolf|P1 Bear");
        var it = Play(game, "Ivorytusk Fortress", "{2}{W}{B}{G}");
        Count(game, ids[0], "+1/+1", 1);
        Count(game, ids[1], "-1/-1", 1);
        foreach (var id in ids.Append(it))
            game.Emit(new Tapped(id));
        Turn(game, P1);
        Assert.Equal(("False,True,True,False,True", "5/7"), (string.Join(",", ids.Append(it).Select(x => Tapped(game, x))), PT(game, it)));
        Turn(game, P0);
        Assert.False(Tapped(game, it));
    }

    // ---- Station ----

    /// <summary>Taps the creature named Crew (power 3) for its charge, then brings the charge up to this.</summary>
    static void Station(Game game, Voice me, ObjectId it, int charge)
    {
        me.Want("Crew");
        var crew = Mine(game, "Crew", 3, 3);
        Pay(game, it, text: "station");
        Assert.Equal((true, 3), (Tapped(game, crew), Counters(game, it, "charge")));
        Count(game, it, "charge", charge - 3);
        me.Want();
    }

    /// <summary>A Planet of this name played: tapped as it enters, tapping for one color.</summary>
    static ObjectId Planet(Game game, string name, string color)
    {
        var it = PlayLand(game, name);
        Assert.True(Tapped(game, it));
        Assert.Equal(color, TapsFor(game, it));
        return it;
    }

    [Fact]
    public void Susur_Secundi_draws_for_the_power_of_what_is_sacrificed()
    {
        var game = Start(out var me);
        var it = Planet(game, "Susur Secundi, Void Altar", "B");
        Station(game, me, it, 11);
        var beast = Mine(game, "Beast", 5, 1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}{B}", "draw"));
        Count(game, it, "charge", 1);
        OnlyAsASorcery(game, it, "{1}{B}", "draw");
        me.Want("Beast");
        Pay(game, it, "{1}{B}{T}", "draw");
        Assert.Equal((Zone.Graveyard, 5, 18, "20"), (In(game, beast), Hand(game), Life(game), $"{Life(game, P1)}"));
    }

    [Fact]
    public void Hearthhull_trades_lands_for_cards_and_then_drains_for_them()
    {
        var game = Start(out var me);
        var it = Play(game, "Hearthhull, the Worldseed", "{1}{B}{R}{G}");
        PlayLand(game, "Forest");
        Assert.False(Offered(game, it, "{1}", "draw"));
        Station(game, me, it, 3);
        var lands = Every(game, "Desert|Desert");
        TapLands(game);
        var next = Held(game, "Forest");
        Assert.False(CanCast(game, next));
        me.Want("Desert");
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal((Zone.Graveyard, 3, 20, true), (In(game, lands[0]), Hand(game), Life(game, P1), CanCast(game, next)));
        Assert.False(Now(game, it).IsCreature);
        Count(game, it, "charge", 5);
        Assert.Equal(("6/7", "Flying,Vigilance,Haste"), (PT(game, it), All(game, it, "Flying", "Vigilance", "Haste")));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal((Zone.Graveyard, 18, 20), (In(game, lands[1]), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Kavaron_builds_a_hasty_Robot_for_a_land()
    {
        var game = Start(out var me);
        var it = Planet(game, "Kavaron, Memorial World", "R");
        Station(game, me, it, 11);
        var (land, mine, foe) = (Some(game, "Desert"), Mine(game), Foe(game));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}{R}", "robot"));
        Count(game, it, "charge", 1);
        me.Want("Desert");
        Pay(game, it, "{1}{R}{T}", "robot");
        var robot = Tokens(game).Single().Id;
        Assert.Equal((Zone.Graveyard, "3/2 Colorless Artifact Creature Robot", "3/2", "2/2"), (In(game, land), Looks(game, robot), PT(game, mine), PT(game, foe)));
        Assert.Equal("++-", Which(game, [robot, mine, foe], "Haste"));
        Next(game, P1);
        Assert.Equal(("2/2", "--"), (PT(game, robot), Which(game, [robot, mine], "Haste")));
    }

    [Fact]
    public void Adagia_copies_an_artifact_or_enchantment_as_a_legendary_token()
    {
        var game = Start(out var me);
        var it = Planet(game, "Adagia, Windswept Bastion", "W");
        Station(game, me, it, 11);
        var presence = Put(game, "Always Watching");
        Every(game, "P1 Artifact|Bear");
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{3}{W}", "copy"));
        Count(game, it, "charge", 1);
        OnlyAsASorcery(game, it, "{3}{W}", "copy");
        me.Want("Artifact|Bear|Always Watching");
        Pay(game, it, "{3}{W}{T}", "copy");
        var token = Tokens(game).Single();
        Assert.Equal(("Always Watching", true, false, Zone.Battlefield), (token.Card.Name, Now(game, token.Id).Supertypes.Contains("Legendary"), Now(game, presence).Supertypes.Contains("Legendary"), In(game, presence)));
        Assert.Equal("4/4", PT(game, Mine(game)));
    }

    [Fact]
    public void Evendo_makes_green_mana_for_each_creature()
    {
        var game = Start(out var me);
        var it = Planet(game, "Evendo, Waking Haven", "G");
        Station(game, me, it, 11);
        Every(game, "Bear|Elf|P1 Bear");
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{G}", "each creature"));
        Count(game, it, "charge", 1);
        Pay(game, it, "{G}{T}", "each creature", left: 3);
        Assert.Equal(3, game.P0().Pool.Of(Color.Green));
    }

    [Fact]
    public void Uthros_Titanic_Godcore_makes_blue_mana_for_each_artifact()
    {
        var game = Start();
        var it = Planet(game, "Uthros, Titanic Godcore", "U");
        Every(game, "Artifact|Artifact|P1 Artifact");
        Count(game, it, "charge", 12);
        Pay(game, it, "{U}{T}", "for each artifact", left: 2);
        Assert.Equal("UU", Wealth(game));
    }

    [Fact]
    public void The_Eternity_Elevator_makes_as_much_mana_as_its_charge()
    {
        var game = Start(out var me);
        var it = Play(game, "The Eternity Elevator", "{5}");
        Assert.Equal("CCC", Taps(game, it, null));
        game.Emit(new Untapped(it));
        Station(game, me, it, 19);
        Assert.Equal("", Taps(game, it, Color.Red));
        Count(game, it, "charge", 2);
        Assert.Equal(new string('R', 21), Taps(game, it, Color.Red));
    }

    [Fact]
    public void Lumen_Class_Frigate_leads_others_and_then_flies()
    {
        var game = Start(out var me);
        var ids = Every(game, "Bear|P1 Bear");
        var it = Play(game, "Lumen-Class Frigate", "{1}{W}");
        Count(game, it, "charge", 1);
        Assert.Equal("2/2,2/2", Sizes(game, ids));
        Count(game, it, "charge", -1);
        Station(game, me, it, 11);
        Assert.Equal(("3/3,2/2", false), (Sizes(game, ids), Now(game, it).IsCreature));
        Count(game, it, "charge", 1);
        Assert.Equal(("3/5", "Flying,Lifelink"), (PT(game, it), All(game, it, "Flying", "Lifelink")));
    }

    [Theory]
    [InlineData("+1/+1", 1, 0)]
    [InlineData("charge", 0, 2)]
    public void Inspirit_charges_another_artifact_and_shields_them_all(string says, int plus, int charge)
    {
        var game = Start(out var me);
        var (stone, bear, foe) = (Some(game, "Artifact"), Some(game, "Bear"), Some(game, "P1 Artifact"));
        var it = Play(game, "Inspirit, Flagship Vessel", "{U}{R}{W}");
        me.Want("Artifact", says: says);
        Begin(game, Step.BeginCombat);
        Assert.Equal((0, 0), (Counters(game, stone), Counters(game, stone, "charge")));
        Begin(game, Step.Main1);
        Station(game, me, it, 7);
        game.MoveToZone(foe, Zone.Exile);
        me.Want("Inspirit, Flagship Vessel|Artifact", says: says);
        Begin(game, Step.BeginCombat);
        Assert.Equal((plus, charge, 7, "--"), (Counters(game, stone), Counters(game, stone, "charge"), Counters(game, it, "charge"), Which(game, [stone, it], "Hexproof")));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((plus, charge), (Counters(game, stone), Counters(game, stone, "charge")));
        Count(game, it, "charge", 1);
        foe = Some(game, "P1 Artifact");
        Assert.Equal(("5/5", true, "+---", "+---"), (PT(game, it), Has(game, it, "Flying"), Which(game, [stone, it, bear, foe], "Hexproof"), Which(game, [stone, it, bear, foe], "Indestructible")));
    }

    [Fact]
    public void Uthros_Research_Craft_draws_and_charges_for_artifact_spells()
    {
        var game = Start(out var me);
        var it = Play(game, "Uthros Research Craft", "{2}{U}");
        Cast(game, Thing("Stone", "{1}", "Artifact"));
        Assert.Equal((0, 0), (Hand(game), Counters(game, it, "charge")));
        Station(game, me, it, 3);
        Cast(game, Creature("Cub"));
        Assert.Equal(0, Hand(game));
        Cast(game, Thing("Stone", "{1}", "Artifact"));
        Assert.Equal((1, 4), (Hand(game), Counters(game, it, "charge")));
        Assert.False(Now(game, it).IsCreature);
        Count(game, it, "charge", 8);
        Some(game, "P1 Artifact");
        Assert.Equal(("3/8", true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Artifact", "2/2 Colorless Artifact Creature", "Colorless Artifact")]
    [InlineData("Giant", "2/2 Green Artifact Creature Giant", "7/7 Green Artifact Creature Giant")]
    public void Synthesizer_Labship_makes_an_artifact_a_flier_each_combat(string what, string during, string after)
    {
        var game = Start(out var me);
        Every(game, "P1 Artifact|Bear");
        var it = Play(game, "Synthesizer Labship", "{U}");
        Station(game, me, it, 8);
        var one = what == "Giant" ? Put(game, Creature("Giant", 7, 7, "Giant") with { Types = ["Artifact", "Creature"] }, P0) : Some(game, "Artifact");
        me.Want("Synthesizer Labship|Bear|" + what);
        Begin(game, Step.BeginCombat);
        Assert.Equal((during, true, false), (Looks(game, one), Has(game, one, "Flying"), Now(game, it).IsCreature));
        Next(game, P1);
        Assert.Equal((after, false), (Looks(game, one), Has(game, one, "Flying")));
        Count(game, it, "charge", 1);
        Assert.Equal(("4/4", "Flying,Vigilance"), (PT(game, it), All(game, it, "Flying", "Vigilance")));
    }

    // ---- Mana that triggers bring ----

    /// <summary>The mana in a pool, as symbols, and "C" for what has no color.</summary>
    static string Wealth(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        var colored = string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x)))));
        return colored + new string('C', pool.Total - colored.Length);
    }

    /// <summary>Taps a permanent for mana by hand, in this color, and says all that came of it ("" where it can't).</summary>
    static string Taps(Game game, ObjectId source, Color? color, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        if (game.LegalActions(who).OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color) is { } tap)
            game.Take(tap, who);
        game.TapsForManaByHand = [];
        return Wealth(game, who);
    }

    [Fact]
    public void Autumn_Willow_plants_a_land_creature_and_doubles_their_green()
    {
        var game = Start();
        var it = Play(game, "Autumn Willow, Harmony", "{3}{G}{G}");
        var dryad = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Green Creature Land Dryad Forest", true), (Looks(game, dryad), Has(game, it, "Hexproof")));
        Assert.Equal("GG", Taps(game, dryad, Color.Green));
        Assert.Equal("G", Taps(game, Some(game, "Forest"), Color.Green));
        Assert.Equal("G", Taps(game, Put(game, "Llanowar Elves"), Color.Green));
    }

    [Fact]
    public void Mishra_makes_two_red_for_the_first_artifact_discarded_each_turn()
    {
        var game = Start(out var me, "Junk|Stone");
        var it = Play(game, "Mishra, Excavation Prodigy", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        Assert.False(Offered(game, it, "{1}"));
        var junk = Put(game, Creature("Junk"), P0, Zone.Hand);
        Put(game, Thing("Stone", "{1}", "Artifact"), P0, Zone.Hand);
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal((Zone.Graveyard, 2, ""), (In(game, junk), Hand(game), Wealth(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal("RR", Wealth(game));
        game.Discard(P0, Put(game, Thing("Stone", "{1}", "Artifact"), P0, Zone.Hand));
        Settle(game);
        Assert.Equal("RR", Wealth(game));
        Next(game, P1);
        Pool(game, "");
        game.Discard(P1, Put(game, Thing("Stone", "{1}", "Artifact"), P1, Zone.Hand));
        Settle(game);
        Assert.Equal("", Wealth(game) + Wealth(game, P1));
        game.Discard(P0, Put(game, Thing("Stone", "{1}", "Artifact"), P0, Zone.Hand));
        Settle(game);
        Assert.Equal("RR", Wealth(game));
    }

    [Fact]
    public void Groundchuck_and_Dirtbag_add_green_for_each_land_tapped()
    {
        var game = Start();
        var it = Play(game, "Groundchuck & Dirtbag", "{4}{G}{G}");
        Assert.Equal(("8/8", true), (PT(game, it), Has(game, it, "Trample")));
        Assert.Equal("UG", Taps(game, Some(game, "Island"), Color.Blue));
        Assert.Equal("G", Taps(game, Put(game, "Llanowar Elves"), Color.Green));
        Assert.Equal("R", Taps(game, Some(game, "P1 Mountain"), Color.Red, P1));
        Some(game, "Island");
        Assert.Single(Ways(game, Put(game, Creature("Cub"), P0, Zone.Hand), ""));
    }

    [Fact]
    public void Reckless_Blaze_pays_red_for_my_creatures_it_burned_that_die_this_turn()
    {
        var game = Start(new Do(), new Do("Giant"));
        var (small, giant, foe) = (Mine(game), Mine(game, "Giant", 9, 9), Foe(game));
        Play(game, "Reckless Blaze", "{3}{R}{R}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", 5, "R"), (Zones(game, small, giant, foe), Damage(game, giant), Wealth(game)));
        Dies(game, Mine(game, "Late"));
        Assert.Equal("R", Wealth(game));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Graveyard, "RR"), (In(game, giant), Wealth(game)));
    }

    [Theory]
    [InlineData("Cathodion", "{3}", "", "CCC")]
    [InlineData("Akki Rockspeaker", "{1}{R}", "R", "")]
    public void Cathodion_pays_as_it_dies_and_Akki_Rockspeaker_as_it_enters(string card, string cost, string entering, string dying)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.Equal(entering, Wealth(game));
        Pool(game, "");
        Dies(game, it);
        Assert.Equal(dying, Wealth(game));
    }

    [Fact]
    public void Rattleclaw_Mystic_pays_three_colors_as_it_is_turned_up()
    {
        var game = Start();
        var up = Play(game, "Rattleclaw Mystic", "{1}{G}");
        Assert.Equal(("GRU", ""), (TapsFor(game, up), Wealth(game)));
        game.Emit(new Tapped(up));
        var it = Spend(game, "Rattleclaw Mystic", "{3}", "face down");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("2/2 Colorless Creature", ""), (Looks(game, it), TapsFor(game, it)));
        TurnFaceUp Turned(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<TurnFaceUp>().SingleOrDefault(x => x.Permanent == it);
        }
        Assert.Null(Turned("{1}"));
        game.Take(Turned("{2}"), P0);
        Settle(game);
        Assert.Equal(("2/1 Green Creature Human Shaman", "URG"), (Looks(game, it), Wealth(game)));
    }

    [Fact]
    public void Rodeo_Pyromancers_pay_for_their_players_first_spell_each_turn()
    {
        var game = Start();
        var it = Play(game, "Rodeo Pyromancers", "{3}{R}");
        Assert.Equal(("3/4", ""), (PT(game, it), Wealth(game)));
        Spend(game, "Opt", "{U}");
        Assert.Equal("", Wealth(game));
        Next(game, P1);
        Spend(game, "Opt", "{U}", by: P1);
        Assert.Equal("", Wealth(game) + Wealth(game, P1));
        Spend(game, "Opt", "{U}");
        Assert.Equal("RR", Wealth(game));
        Spend(game, "Opt", "{U}");
        Assert.Equal("", Wealth(game));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Mana_Drain_pays_the_spells_mana_value_in_the_next_main_phase(int whoseTurn)
    {
        var game = Start(new Do("Prey"));
        if (whoseTurn == 1)
            Next(game, P1);
        var prey = Put(game, Creature("Prey", cost: "{2}{G}"), new PlayerId(whoseTurn), Zone.Hand);
        Spend(game, prey, "{2}{G}", by: new PlayerId(whoseTurn), settle: false);
        Spend(game, "Mana Drain", "{U}{U}");
        Assert.Equal((Zone.Graveyard, ""), (In(game, prey), Wealth(game)));
        if (whoseTurn == 1)
        {
            Begin(game, Step.Main2, P1);
            Assert.Equal("", Wealth(game));
            Next(game, P0);
            Assert.Equal("CCC", Wealth(game));
            Pool(game, "");
        }
        Begin(game, Step.Main2);
        Assert.Equal(whoseTurn == 1 ? "" : "CCC", Wealth(game));
        Pool(game, "");
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("", Wealth(game));
    }

    [Fact]
    public void Mana_Drain_pays_for_a_spell_that_cant_be_countered()
    {
        var game = Start(new Do("Carnage Tyrant"));
        Next(game, P1);
        var tyrant = Spend(game, "Carnage Tyrant", "{4}{G}{G}", by: P1, settle: false);
        Spend(game, "Mana Drain", "{U}{U}");
        Assert.Equal(Zone.Battlefield, In(game, tyrant));
        Next(game, P0);
        Assert.Equal("CCCCCC", Wealth(game));
    }

    [Theory]
    [InlineData("Mana Drain", "{U}{U}", "CCCC")]
    [InlineData("Plasm Capture", "{G}{G}{U}{U}", "4")]
    [InlineData("Scattering Stroke", "{2}{U}{U}", "CCCC")]
    [InlineData("Mana Sculpt", "{1}{U}{U}", "CCCC")]
    public void Mana_Drain_Plasm_Capture_and_Scattering_Stroke_count_the_x_of_the_spell(string card, string cost, string mana)
    {
        var game = Start(new Do("Blaze"));
        Some(game, "Wizard");
        Top(game, Creature("Heavy", cost: "{7}"));
        Next(game, P1);
        Assert.Equal(Zone.Stack, In(game, Spend(game, "Blaze", "{3}{R}", by: P1, settle: false)));
        Spend(game, card, cost);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0);
        Assert.Equal(mana, card == "Plasm Capture" ? $"{game.P0().Pool.Total}" : Wealth(game));
    }

    [Fact]
    public void Lavaleaper_hurries_everyone_and_doubles_basic_lands()
    {
        var game = Start();
        var ids = Every(game, "Bear|P1 Bear");
        var it = Play(game, "Lavaleaper", "{3}{R}");
        Assert.Equal(("4/4", "+++"), (PT(game, it), Which(game, [.. ids, it], "Haste")));
        Assert.Equal("UU", Taps(game, Some(game, "Island"), Color.Blue));
        Assert.Equal("RR", Taps(game, Some(game, "P1 Mountain"), Color.Red, P1));
        Assert.Equal("", Wealth(game).Replace("U", ""));
        var haven = Put(game, "Evendo, Waking Haven");
        game.Emit(new Untapped(haven));
        Assert.Equal("G", Taps(game, haven, Color.Green));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Extraplanar_Lens_doubles_lands_named_like_the_one_it_exiled(bool yes)
    {
        var game = Start(new Do("Forest", yes: yes));
        var ids = Every(game, "Forest|Forest|Island|P1 Forest");
        foreach (var id in ids)
            game.Emit(new Tapped(id));
        Play(game, "Extraplanar Lens", "{3}");
        Assert.Equal(yes ? 1 : 0, ids.Count(x => In(game, x) == Zone.Exile));
        foreach (var id in ids)
            if (In(game, id) == Zone.Battlefield)
                game.Emit(new Untapped(id));
        var mine = ids.First(x => In(game, x) == Zone.Battlefield);
        Assert.Equal((yes ? "GG" : "G", "U"), (Taps(game, mine, Color.Green), Taps(game, ids[2], Color.Blue)));
        Assert.Equal(yes ? "GG" : "G", Taps(game, ids[3], Color.Green, P1));
    }

    // ---- What becomes a creature ----

    [Fact]
    public void Unctuss_Retrofitter_animates_an_artifact_while_it_stays()
    {
        var game = Start(new Do("Stone"));
        var stone = Put(game, Thing("Stone", "{1}", "Artifact"), P0);
        Put(game, Thing("Stone", "{1}", "Artifact"), P1);
        var it = Play(game, "Unctus's Retrofitter", "{2}{U}");
        Assert.Equal("4/4 Colorless Artifact Creature", Looks(game, stone));
        Fight(game, [it, stone]);
        Assert.Equal((14, 1), (Life(game, P1), game.P1().CountersOf("poison")));
        Next(game, P1);
        Assert.Equal("4/4 Colorless Artifact Creature", Looks(game, stone));
        Dies(game, it);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
    }

    [Fact]
    public void Unctuss_Retrofitter_gone_before_its_trigger_resolves_animates_nothing()
    {
        var game = Start(new Do("Stone"));
        var stone = Put(game, Thing("Stone", "{1}", "Artifact"), P0);
        var it = Cast(game, "Unctus's Retrofitter", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), game.State.Stack.Count));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
    }

    [Fact]
    public void Veiled_Sentry_becomes_an_Illusion_as_large_as_the_opponents_spell()
    {
        var game = Start();
        var it = Play(game, "Veiled Sentry", "{U}");
        Cast(game, "Divination");
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Next(game, P1);
        Cast(game, Creature("Cub", cost: "{2}{G}"), P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("3/3 Blue Creature Illusion", 1), (Looks(game, it), game.State.Stack.Count));
        Settle(game);
        Next(game, P0);
        Next(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal("3/3 Blue Creature Illusion", Looks(game, it));
    }

    // ---- Corners the rulings speak of ----

    [Fact]
    public void Veiled_Sentry_remembers_the_value_of_a_spell_that_was_countered()
    {
        var game = Start(new Do("Blaze"));
        var it = Put(game, "Veiled Sentry");
        Next(game, P1);
        Spend(game, "Blaze", "{3}{R}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        Spend(game, "Counterspell", "{U}{U}");
        Assert.Equal(("20:20", "4/4 Blue Creature Illusion"), (Lives(game), Looks(game, it)));
    }

    [Fact]
    public void Infernal_Scarring_draws_when_it_is_destroyed_with_its_creature()
    {
        var game = Start(new Do("Mine"));
        Wear(game, "Infernal Scarring", Mine(game));
        Cast(game, "Planar Cleansing");
        Assert.Equal((3, 1), (Buried(game), Hand(game)));
    }

    [Fact]
    public void Reckless_Blaze_pays_for_a_token_too_and_not_after_the_turn()
    {
        var game = Start();
        Every(game, "token Bear|P1 token Bear");
        var giant = Mine(game, "Giant", 9, 9);
        Play(game, "Reckless Blaze", "{3}{R}{R}");
        Assert.Equal("R", Wealth(game));
        Next(game, P1);
        Pool(game, "");
        Dies(game, giant);
        Assert.Equal("", Wealth(game));
    }

    [Fact]
    public void Adagia_copies_an_Aura_onto_a_creature_its_player_chooses()
    {
        var game = Start(out var me);
        var it = Put(game, "Adagia, Windswept Bastion");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Wear(game, "Verdant Embrace", mine);
        Count(game, it, "charge", 12);
        game.Emit(new Untapped(it));
        me.Want("Verdant Embrace|Other");
        Pay(game, it, "{3}{W}{T}", "copy");
        Assert.Equal(("5/5", "5/5", other), (PT(game, mine), PT(game, other), On(game, Tokens(game).Single().Id)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lumen_Class_Frigate_is_charged_by_a_crew_that_has_died_since(bool token)
    {
        var game = Start(new Do("Crew"));
        var it = Put(game, "Lumen-Class Frigate");
        var crew = Put(game, Creature("Crew", 3, 3) with { IsToken = token }, P0);
        Count(game, crew, "+1/+1", 1);
        Pay(game, it, text: "station", settle: false);
        game.MoveToZone(crew, Zone.Graveyard);
        Settle(game);
        Assert.Equal(4, Counters(game, it, "charge"));
    }

    [Fact]
    public void Lost_in_Memories_gives_a_spell_with_x_its_x()
    {
        var game = Start(new Do("Mine|Blaze|P1"));
        var mine = Mine(game);
        var spell = Dead(game, "Blaze");
        Wear(game, "Lost in Memories", mine);
        Fight(game, [mine]);
        Begin(game, Step.Main2);
        Dies(game, mine);
        Spend(game, spell, "{3}{R}", "with flashback");
        Assert.Equal((14, Zone.Exile), (Life(game, P1), In(game, spell)));
    }

    [Fact]
    public void Nighthawk_Scavenger_counts_both_types_of_an_artifact_creature()
    {
        var game = Start();
        Dead(game, "Ornithopter", P1);
        Assert.Equal("3/3", PT(game, Put(game, "Nighthawk Scavenger")));
    }

    [Fact]
    public void Aven_Heartstabber_counts_a_split_card_once_with_both_halves()
    {
        var game = Start();
        var it = Put(game, "Aven Heartstabber");
        Every(game, "dead Forest|dead Bear {G}|dead Bear {1}{G}");
        Dead(game, "Fire // Ice");
        Assert.Equal("1/1", PT(game, it));
        Some(game, "dead Bear {2}{G}");
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Lavaleaper", "Forest")]
    [InlineData("Autumn Willow, Harmony", "Dryad")]
    public void Lavaleaper_and_Autumn_Willow_pay_for_a_spell_with_one_land(string card, string land)
    {
        var game = Start();
        Enter(game, card);
        game.Emit(new SummoningSicknessCleared(P0));
        var cub = Put(game, Creature("Cub"), P0, Zone.Hand);
        if (land == "Forest")
            Some(game, land);
        Spend(game, cub, "");
        Assert.Equal(Zone.Battlefield, In(game, cub));
    }

    [Fact]
    public void Kaervek_the_Merciless_deals_as_much_for_a_spell_countered_since()
    {
        var game = Start(new Do("Blaze|P1"));
        Put(game, "Kaervek the Merciless");
        Next(game, P1);
        Spend(game, "Blaze", "{3}{R}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        Spend(game, "Counterspell", "{U}{U}");
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Snapcaster_Mage_gives_a_spell_with_x_its_x()
    {
        var game = Start(new Do("Blaze|P1"));
        var spell = Dead(game, "Blaze");
        Enter(game, "Snapcaster Mage");
        Spend(game, spell, "{3}{R}", "with flashback");
        Assert.Equal((17, Zone.Exile), (Life(game, P1), In(game, spell)));
    }
}
