using System.Reflection;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 048: abilities in quotation marks, given to what an Aura or an Equipment is on, to Slivers, to a pair, and to all that is of a kind.</summary>
public sealed class Parcel048Tests : CardPlay
{
    /// <summary>From now on this player answers so; an Aura is cast on one thing, and what it gives aims at another.</summary>
    static void Wants(Game game, string wants, PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var agent = new Do(wants, no, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    static ObjectId Mine(Game game, int power = 3, int toughness = 4, string type = "Bear", string cost = "{1}{G}", string name = "Mine") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 4, int toughness = 5, string type = "Bear", string cost = "{1}{G}", string name = "Foe") => Put(game, Creature(name, power, toughness, type, cost), P1);

    /// <summary>What the other player casts in this turn of player 0's.</summary>
    static ObjectId Flash(Game game, string type = "Bear", string name = "Theirs", PlayerId? who = null) =>
        Cast(game, Creature(name, 1, 1, type) with { Keywords = ["Flash"] }, who ?? P1);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static ObjectId? Wearer(Game game, ObjectId id) => game.State.Object(id).AttachedTo;

    static void Tap(Game game, ObjectId id) => game.Emit(new Tapped(id));

    static ObjectId Hold(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Hand);

    /// <summary>An Aura cast for exactly its cost on a 3/4 creature or a land, with a 4/5 of the other player's about.</summary>
    static (Game Game, ObjectId Host, ObjectId Foe, ObjectId It) Enchant(string card, string mana, string on = "Mine", string wants = "Foe|P1", int hand = 0)
    {
        var game = Start(new Do(on));
        var host = on == "Mine" ? Mine(game) : Put(game, on);
        Tap(game, host);
        var it = Play(game, card, mana);
        Assert.Equal((host, hand), (Wearer(game, it), Hand(game)));
        game.Emit(new Untapped(host));
        var foe = Foe(game);
        Wants(game, wants);
        return (game, host, foe, it);
    }

    /// <summary>An Equipment cast, and put on a 3/4 creature, for exactly what these cost.</summary>
    static (Game Game, ObjectId Host, ObjectId Foe, ObjectId It) Equip(string card, string mana, string equip, string wants = "Foe|P1")
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, card, mana);
        var host = Mine(game);
        Pay(game, it, equip, "equip", x: equip == "{0}");
        Assert.Equal(host, Wearer(game, it));
        var foe = Foe(game);
        Wants(game, wants);
        return (game, host, foe, it);
    }

    static void Wear(Game game, ObjectId it, ObjectId on)
    {
        game.Emit(new Attached(it, on));
        Settle(game);
    }

    static ObjectId Wear(Game game, string card, ObjectId on, PlayerId? of = null)
    {
        var it = Put(game, card, of);
        Wear(game, it, on);
        return it;
    }

    /// <summary>The untap step of a new turn, as the turn does it.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
    }

    static bool Attacks(Game game, ObjectId attacker)
    {
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        return game.State.Object(attacker).Attacking;
    }

    /// <summary>Attackers declared and these blocks asked for; which happened, by the blockers' names.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        return string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    /// <summary>Whether all that player 0 has untapped, and nothing in the pool, pays for a creature of this cost.</summary>
    static bool Affords(Game game, string mana) => Castable(game, Put(game, Creature("Wish", cost: mana), P0, Zone.Hand), "");

    static string Made(Game game, PlayerId? of = null) => string.Join("|", Tokens(game, of).Select(x => $"{Looks(game, x.Id)} {string.Join(" ", Now(game, x.Id).Keywords)}".Trim()));

    static void Kill(Game game, string name)
    {
        Wants(game, name);
        Cast(game, "Murder");
    }

    static string Both(Game game) => $"life {Life(game)}:{Life(game, P1)} hand {Hand(game)}:{Hand(game, P1)} tokens {Tokens(game).Count}:{Tokens(game, P1).Count}";

    [Theory]
    [InlineData("Surestrike Trident", "life 16:20 hand 0:2 tokens 0:0")]
    [InlineData("Leonin Bola", "life 20:20 hand 0:2 tokens 0:0")]
    [InlineData("Blinding Powder", "life 20:20 hand 0:2 tokens 0:0")]
    [InlineData("Psychic Overload", "life 20:20 hand 0:0 tokens 0:0")]
    [InlineData("Epiphany Storm", "life 20:20 hand 0:2 tokens 0:0")]
    [InlineData("Immobilizing Ink", "life 20:20 hand 0:1 tokens 0:0")]
    [InlineData("Prophetic Ravings", "life 20:20 hand 0:2 tokens 0:0")]
    [InlineData("Tin Street Market", "life 20:20 hand 0:2 tokens 0:0")]
    [InlineData("Chamber of Manipulation", "life 20:20 hand 0:1 tokens 0:0")]
    [InlineData("Oblivion Crown", "life 20:20 hand 0:1 tokens 0:0")]
    [InlineData("Underworld Connections", "life 20:19 hand 0:3 tokens 0:0")]
    [InlineData("Sinking Feeling", "life 20:20 hand 0:2 tokens 0:0")]
    [InlineData("Animal Boneyard", "life 20:25 hand 0:2 tokens 0:0")]
    [InlineData("Fallen Ideal", "life 20:20 hand 1:2 tokens 0:0")]
    [InlineData("Leafdrake Roost", "life 20:20 hand 0:2 tokens 0:1")]
    [InlineData("Claim of Erebos", "life 18:20 hand 0:2 tokens 0:0")]
    [InlineData("Spawning Grounds", "life 20:20 hand 0:2 tokens 0:1")]
    [InlineData("Presence of Gond", "life 20:20 hand 0:2 tokens 0:1")]
    [InlineData("Burning Anger", "life 16:20 hand 0:2 tokens 0:0")]
    [InlineData("Lightning Prowess", "life 19:20 hand 0:2 tokens 0:0")]
    [InlineData("Ocular Halo", "life 20:20 hand 0:3 tokens 0:0")]
    [InlineData("Caustic Tar", "life 17:20 hand 0:2 tokens 0:0")]
    [InlineData("Oracle's Insight", "life 20:20 hand 0:3 tokens 0:0")]
    [InlineData("Noxious Field", "life 19:19 hand 0:2 tokens 0:0")]
    public void What_is_given_to_their_permanent_is_theirs_to_use(string card, string after)
    {
        var game = Start(new Do("Foe"), new Do("P0|Foe"));
        var (foe, land) = (Foe(game), Put(game, "Plains", P1));
        Hold(game, "Sol Ring", P1); Hold(game, "Mox Ruby", P1);
        var it = Put(game, card);
        Wear(game, it, foe);
        if (Wearer(game, it) != foe)
            Wear(game, it = Put(game, card), land);
        var host = Wearer(game, it).Value;
        Mana(game);
        Assert.Empty(Abilities(game, host));
        Use(game, host, by: P1);
        Assert.Equal(after, Both(game));
    }

    [Theory]
    [InlineData("Hibernation Sliver", 1, 1)]
    [InlineData("Necrotic Sliver", 1, 1)]
    [InlineData("Mindlash Sliver", 1, 1)]
    [InlineData("Victual Sliver", 1, 1)]
    [InlineData("Cautery Sliver", 2, 2)]
    [InlineData("Firewake Sliver", 1, 1)]
    [InlineData("Basal Sliver", 1, 1)]
    [InlineData("Poultice Sliver", 1, 1)]
    [InlineData("Mistform Sliver", 1, 1)]
    [InlineData("Armor Sliver", 1, 1)]
    [InlineData("Psionic Sliver", 1, 1)]
    [InlineData("Screeching Sliver", 1, 1)]
    [InlineData("Crypt Sliver", 1, 1)]
    [InlineData("Magma Sliver", 1, 1)]
    [InlineData("Telekinetic Sliver", 1, 1)]
    [InlineData("Sedge Sliver", 1, 1)]
    [InlineData("Hollowhead Sliver", 1, 0)]
    [InlineData("Scuttling Sliver", 1, 0)]
    public void A_Sliver_shares_with_all_Slivers_or_with_its_controllers(string card, int mine, int theirs)
    {
        var game = Start();
        var (other, bear, foe) = (Mine(game, type: "Sliver"), Mine(game), Foe(game, type: "Sliver"));
        var it = Enter(game, card);
        Hold(game, "Shock"); Hold(game, "Shock", P1);
        Mana(game); Mana(game, 4, P1);
        Assert.Equal((mine, mine, 0, theirs), (Abilities(game, it).Count, Abilities(game, other).Count, Abilities(game, bear).Count, Abilities(game, foe, P1).Count));
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Empty(Abilities(game, other));
    }

    [Fact]
    public void Mirran_Safehouse_has_the_activated_abilities_of_lands_in_all_graveyards()
    {
        var game = Start();
        var it = Play(game, "Mirran Safehouse", "{3}");
        Put(game, "Prodigal Sorcerer", P0, Zone.Graveyard);
        Assert.Equal(("", 0), (TapsFor(game, it), Abilities(game, it).Count));
        Put(game, "Forest", P0, Zone.Graveyard);
        var center = Put(game, "Mikokoro, Center of the Sea", P1, Zone.Graveyard);
        Assert.Equal("CG", TapsFor(game, it));
        Pay(game, it, "{2}{T}", "draws a card");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        game.MoveToZone(center, Zone.Exile);
        Assert.Equal(("G", 0), (TapsFor(game, it), Abilities(game, it).Count));
        // "Sacrifice this land" is Safehouse itself, which isn't what lies in the graveyard.
        var canopy = Put(game, "Horizon Canopy", P1, Zone.Graveyard);
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal((2, Zone.Graveyard, Zone.Graveyard), (Hand(game), In(game, it), In(game, canopy)));
    }

    [Fact]
    public void Surestrike_Trident_is_unattached_for_damage_equal_to_the_wearers_power()
    {
        var (game, mine, foe, it) = Equip("Surestrike Trident", "{2}", "{4}");
        Assert.True(Has(game, mine, "FirstStrike"));
        Pay(game, mine, "{T}", settle: false);
        Assert.Equal((null, Zone.Battlefield, false), (Wearer(game, it), In(game, it), Has(game, mine, "FirstStrike")));
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        Settle(game);
        Assert.Equal((16, 0), (Life(game, P1), Damage(game, foe)));
        game.Emit(new Untapped(mine));
        Assert.Empty(Abilities(game, mine));
    }

    [Fact]
    public void Leonin_Bola_is_unattached_to_tap_a_creature()
    {
        var (game, mine, foe, it) = Equip("Leonin Bola", "{1}", "{1}");
        Pay(game, mine, "{T}");
        Assert.Equal((true, null, Zone.Battlefield), (Tapped(game, foe), Wearer(game, it), In(game, it)));
        game.Emit(new Untapped(mine));
        Assert.Empty(Abilities(game, mine));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 4)]
    public void Blinding_Powder_keeps_combat_damage_from_who_wore_it(bool used, int damage)
    {
        var (game, mine, foe, it) = Equip("Blinding Powder", "{1}", "{2}");
        Count(game, mine, "+1/+1", 5);
        Blocks(game, [mine], (foe, mine));
        if (used)
        {
            Pay(game, mine);
            Assert.Null(Wearer(game, it));
        }
        Combat(game, Step.CombatDamage, [mine], (foe, mine));
        Assert.Equal((damage, Zone.Graveyard), (Damage(game, mine), In(game, foe)));
        Hit(game, it, mine, 1);
        Assert.Equal(damage + 1, Damage(game, mine));
    }

    [Fact]
    public void Psychic_Overload_holds_a_permanent_down_until_two_artifact_cards_are_discarded()
    {
        var game = Start(new Do("Millstone"));
        var stone = Put(game, "Millstone");
        var it = Play(game, "Psychic Overload", "{3}{U}");
        Assert.Equal((stone, true), (Wearer(game, it), Tapped(game, stone)));
        Untaps(game, P0);
        Assert.True(Tapped(game, stone));
        Begin(game, Step.Main1);
        var shock = Hold(game, "Shock"); Hold(game, "Sol Ring");
        Assert.False(Offered(game, stone));
        Hold(game, "Mox Ruby");
        Pay(game, stone);
        Assert.Equal((false, 1, Zone.Hand), (Tapped(game, stone), Hand(game), In(game, shock)));
    }

    [Theory]
    [InlineData("Epiphany Storm", "{R}", "Mine", "{R}{T}")]
    [InlineData("Prophetic Ravings", "{R}", "Mine", "{T}")]
    [InlineData("Tin Street Market", "{4}{R}", "Forest", "{T}")]
    public void Epiphany_Storm_Prophetic_Ravings_and_Tin_Street_Market_discard_to_draw(string card, string mana, string on, string cost)
    {
        var (game, host, _, _) = Enchant(card, mana, on);
        Assert.False(Offered(game, host, cost));
        var shock = Hold(game, "Shock");
        Pay(game, host, cost, settle: false);
        Assert.Equal((0, Zone.Graveyard), (Hand(game), In(game, shock)));
        Settle(game);
        Assert.Equal((1, 39), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Prophetic Ravings", "{R}", 1)]
    [InlineData("Lightning Prowess", "{2}{R}", 1)]
    [InlineData("Ocular Halo", "{3}{U}", 0)]
    public void Prophetic_Ravings_and_Lightning_Prowess_give_haste_for_the_tap_ability(string card, string mana, int offered)
    {
        var game = Start(new Do("Mine"));
        Hold(game, "Shock");
        var it = Hold(game, card);
        var mine = Cast(game, Creature("Mine"));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((mine, offered == 1, offered), (Wearer(game, it), Has(game, mine, "Haste"), Abilities(game, mine).Count));
    }

    [Fact]
    public void Immobilizing_Ink_holds_a_creature_down_until_a_card_is_discarded()
    {
        var (game, mine, _, _) = Enchant("Immobilizing Ink", "{1}{U}");
        Tap(game, mine);
        Untaps(game, P0);
        Assert.True(Tapped(game, mine));
        Begin(game, Step.Main1);
        Assert.False(Offered(game, mine, "{1}"));
        var shock = Hold(game, "Shock");
        Pay(game, mine, "{1}");
        Assert.Equal((false, Zone.Graveyard), (Tapped(game, mine), In(game, shock)));
    }

    [Fact]
    public void Hollowhead_Sliver_lets_your_Slivers_rummage()
    {
        var game = Start();
        var other = Mine(game, type: "Sliver");
        var it = Play(game, "Hollowhead Sliver", "{2}{R}");
        Assert.False(Offered(game, other));
        Hold(game, "Shock");
        Pay(game, other, "{T}");
        Hold(game, "Shock");
        Pay(game, it, "{T}");
        Assert.Equal((2, 2), (Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Chamber_of_Manipulation_takes_a_creature_until_end_of_turn()
    {
        var (game, land, foe, _) = Enchant("Chamber of Manipulation", "{2}{U}{U}", "Forest");
        Assert.False(Offered(game, land));
        Hold(game, "Shock");
        Pay(game, land, "{T}");
        Assert.Equal((P0, 0), (game.State.Object(foe).Controller, Hand(game)));
        Next(game, P1);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Oblivion_Crown_is_cast_in_their_turn_and_pumps_for_each_card_discarded()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Next(game, P1);
        Play(game, "Oblivion Crown", "{1}{B}");
        Assert.False(Offered(game, mine));
        Hold(game, "Shock"); Hold(game, "Shock");
        Pay(game, mine);
        Pay(game, mine);
        Assert.Equal(("5/6", 0), (PT(game, mine), Hand(game)));
        Next(game, P0);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Forgotten_Monument_lets_other_Caves_make_any_color_for_a_life()
    {
        var game = Start();
        var it = PlayLand(game, "Forgotten Monument");
        var (cave, plains, theirs) = (Put(game, "Hidden Courtyard"), Put(game, "Plains"), Put(game, "Hidden Courtyard", P1));
        Assert.Equal(("C", "W", "W"), (TapsFor(game, it), TapsFor(game, plains), TapsFor(game, theirs)));
        foreach (var id in new[] { it, plains })
            Tap(game, id);
        game.Emit(new Untapped(cave));
        Assert.True(Affords(game, "{W}"));
        var wish = Put(game, Creature("Wish", cost: "{B}"), P0, Zone.Hand);
        Assert.True(Castable(game, wish, ""));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wish), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, 19), (In(game, wish), Tapped(game, cave), Life(game)));
    }

    [Fact]
    public void Underworld_Connections_draws_for_a_life()
    {
        var (game, land, _, _) = Enchant("Underworld Connections", "{1}{B}{B}", "Forest");
        Pay(game, land, "{T}", settle: false);
        Assert.Equal((19, 0), (Life(game), Hand(game)));
        Settle(game);
        Assert.Equal((19, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Hibernation_Sliver_returns_a_Sliver_to_its_owner_for_two_life()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, type: "Sliver");
        var it = Play(game, "Hibernation Sliver", "{U}{B}");
        Cast(game, "Act of Treason");
        Pay(game, foe, settle: false);
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, foe)));
        Settle(game);
        Assert.Contains(foe, game.P1().Hand);
        Pay(game, it);
        Assert.Contains(it, game.P0().Hand);
        Assert.Equal((16, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Sinking_Feeling_untaps_the_creature_for_a_minus_counter()
    {
        var (game, mine, _, _) = Enchant("Sinking Feeling", "{2}{U}");
        Tap(game, mine);
        Untaps(game, P0);
        Assert.True(Tapped(game, mine));
        Begin(game, Step.Main1);
        Pay(game, mine, "{1}", settle: false);
        Assert.Equal(("2/3", true), (PT(game, mine), Tapped(game, mine)));
        Settle(game);
        Assert.Equal((1, false), (Counters(game, mine, "-1/-1"), Tapped(game, mine)));
    }

    [Fact]
    public void Sporoloth_Ancient_grows_spores_and_lets_your_creatures_turn_two_into_a_Saproling()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sporoloth Ancient", "{3}{G}{G}");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, false), (Counters(game, it, "spore"), Offered(game, it)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "spore"));
        Count(game, mine, "spore", 3);
        Count(game, foe, "spore", 3);
        Assert.False(Offered(game, foe, by: P1));
        Pay(game, mine);
        Assert.Equal((1, "1/1 Green Creature Saproling", false), (Counters(game, mine, "spore"), Made(game), Offered(game, mine)));
    }

    [Fact]
    public void Animal_Boneyard_gains_the_toughness_of_what_was_sacrificed()
    {
        var (game, land, _, _) = Enchant("Animal Boneyard", "{2}{W}", "Forest");
        Assert.False(Offered(game, land));
        var mine = Mine(game, 1, 4);
        Count(game, mine, "+1/+1", 1);
        Pay(game, land, "{T}");
        Assert.Equal((25, Zone.Graveyard), (Life(game), In(game, mine)));
    }

    [Fact]
    public void Fallen_Ideal_flies_eats_creatures_and_returns_to_hand()
    {
        var (game, mine, _, it) = Enchant("Fallen Ideal", "{2}{B}");
        var runt = Mine(game, 1, 1, name: "Runt");
        Assert.True(Has(game, mine, "Flying"));
        Wants(game, "Runt|Mine");
        Pay(game, mine);
        Assert.Equal(("5/5", Zone.Graveyard), (PT(game, mine), In(game, runt)));
        Pay(game, mine);
        Assert.Equal((Zone.Graveyard, Zone.Hand), (In(game, mine), In(game, it)));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    public void Ninjas_Kunai_is_thrown_and_deals_the_damage_itself(string at, int life, int damage)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Ninja's Kunai", "{1}");
        var mine = Put(game, Creature("Mine", 3, 4) with { Keywords = ["Lifelink"] }, P0);
        var foe = Foe(game);
        Pay(game, it, "{1}", "equip");
        Wants(game, at);
        Pay(game, mine, "{1}{T}");
        Assert.Equal((Zone.Graveyard, life, damage, 20), (In(game, it), Life(game, P1), Damage(game, foe), Life(game)));
    }

    [Fact]
    public void Ninjas_Kunai_on_their_creature_can_be_thrown_by_nobody()
    {
        var game = Start();
        var foe = Foe(game);
        Wear(game, "Ninja's Kunai", foe);
        Assert.False(Offered(game, foe, "{4}") || Offered(game, foe, "{4}", by: P1));
    }

    [Fact]
    public void Necrotic_Sliver_trades_a_Sliver_for_any_permanent()
    {
        var game = Start(new Do("Plains"));
        var (other, plains) = (Mine(game, type: "Sliver"), Put(game, "Plains", P1));
        var it = Play(game, "Necrotic Sliver", "{1}{W}{B}");
        Pay(game, other, "{3}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, other), In(game, plains), In(game, it)));
    }

    [Fact]
    public void Mindwhip_Sliver_makes_a_player_discard_at_random_at_sorcery_speed()
    {
        var game = Start(new Do("P1"));
        var other = Mine(game, type: "Sliver");
        var it = Play(game, "Mindwhip Sliver", "{2}{B}");
        Hold(game, "Shock", P1); Hold(game, "Opt", P1); Hold(game, "Shock");
        OnlyAsASorcery(game, other, "{2}");
        Pay(game, other, "{2}");
        Assert.Equal((1, 1, Zone.Graveyard, Zone.Battlefield), (Hand(game), Hand(game, P1), In(game, other), In(game, it)));
        Next(game, P1);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Fact]
    public void Mindlash_Sliver_makes_each_player_discard()
    {
        var game = Start();
        var it = Play(game, "Mindlash Sliver", "{B}");
        foreach (var who in new[] { P0, P0, P1, P1 })
            Hold(game, "Shock", who);
        Pay(game, it, "{1}");
        Assert.Equal((1, 1, Zone.Graveyard), (Hand(game), Hand(game, P1), In(game, it)));
    }

    [Fact]
    public void Victual_Sliver_gains_four_for_a_Sliver()
    {
        var game = Start();
        var it = Play(game, "Victual Sliver", "{G}{W}");
        Pay(game, it, "{2}");
        Assert.Equal((24, 20, Zone.Graveyard), (Life(game), Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Cautery_Sliver_pings_or_prevents()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var (one, two, three) = (Mine(game, type: "Sliver", name: "One"), Mine(game, type: "Sliver", name: "Two"), Mine(game, type: "Sliver", name: "Three"));
        Play(game, "Cautery Sliver", "{R}{W}");
        Pay(game, one, "{1}", "any target");
        Assert.Equal((Zone.Graveyard, 1), (In(game, one), Damage(game, foe)));
        // Neither of the creatures wanted most is a Sliver.
        Mine(game);
        Wants(game, "Foe|Mine|Three");
        Pay(game, two, "{1}", "prevent");
        Hit(game, foe, three, 2);
        Hit(game, foe, three, 1);
        Assert.Equal((Zone.Graveyard, 2), (In(game, two), Damage(game, three)));
        Wants(game, "P0");
        Pay(game, three, "{1}", "prevent");
        Hit(game, foe, P0, 3);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Firewake_Sliver_gives_haste_to_all_and_a_Slivers_strength_to_another()
    {
        var game = Start(new Do("Mine|Other"));
        var (other, foe) = (Mine(game, type: "Sliver", name: "Other"), Foe(game, type: "Sliver"));
        Mine(game);
        var it = Play(game, "Firewake Sliver", "{1}{R}{G}");
        Assert.Equal((true, true, true), (Has(game, it, "Haste"), Has(game, other, "Haste"), Has(game, foe, "Haste")));
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, "5/6", false), (In(game, it), PT(game, other), Has(game, other, "Haste")));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, other));
    }

    [Fact]
    public void Basal_Sliver_makes_two_black_mana_of_a_Sliver()
    {
        var game = Start();
        var other = Mine(game, type: "Sliver");
        Play(game, "Basal Sliver", "{2}{B}");
        Pay(game, other, left: 2);
        Assert.Equal((Zone.Graveyard, 2, 0), (In(game, other), game.P0().Pool.Of(Color.Black), game.State.Stack.Count));
    }

    [Fact]
    public void Mask_of_Immolation_comes_on_an_Elemental_that_deals_the_damage_itself()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Mask of Immolation", "{1}{R}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Red Creature Elemental", token), (Made(game), Wearer(game, it)));
        var mine = Put(game, Creature("Mine", 3, 4) with { Keywords = ["Lifelink"] }, P0);
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, 0), (Wearer(game, it), Abilities(game, token).Count));
        Wants(game, "P1");
        Pay(game, mine);
        Assert.Equal((Zone.Graveyard, 19, 21, null), (In(game, mine), Life(game, P1), Life(game), Wearer(game, it)));
    }

    [Theory]
    [InlineData("Leafdrake Roost", "{3}{G}{U}", "Forest", "{G}{U}{T}", "2/2 Blue Green Creature Drake Flying")]
    [InlineData("Spawning Grounds", "{6}{G}{G}", "Forest", "{T}", "5/5 Green Creature Beast Trample")]
    [InlineData("Presence of Gond", "{2}{G}", "Mine", "{T}", "1/1 Green Creature Elf Warrior")]
    public void Leafdrake_Roost_Spawning_Grounds_and_Presence_of_Gond_make_creatures(string card, string mana, string on, string cost, string made)
    {
        var (game, host, _, _) = Enchant(card, mana, on);
        Pay(game, host, cost);
        Assert.Equal((made, 0), (Made(game), Tokens(game, P1).Count));
    }

    [Fact]
    public void Titan_of_Eternal_Fire_arms_your_Humans()
    {
        var game = Start(new Do("P1"));
        var (human, bear, theirs) = (Mine(game, type: "Human"), Mine(game), Foe(game, type: "Human"));
        var it = Play(game, "Titan of Eternal Fire", "{5}{R}");
        Assert.False(Offered(game, bear, "{R}") || Offered(game, it, "{R}") || Offered(game, theirs, "{R}", by: P1));
        Pay(game, human, "{R}{T}");
        Assert.Equal(19, Life(game, P1));
    }

    [Theory]
    [InlineData("Shock", 0)]
    [InlineData("", 40)]
    public void Witches_Eye_scries_one(string away, int left)
    {
        var (game, mine, _, _) = Equip("Witches' Eye", "{1}", "{1}");
        var shock = Top(game, "Shock");
        Wants(game, away == "" ? "Nothing" : away, few: true, yes: away != "");
        Pay(game, mine, "{1}{T}");
        Assert.Equal(1, game.Log.OfType<Scryed>().Single().Top.Count + game.Log.OfType<Scryed>().Single().Bottom.Count);
        Assert.Equal(40 - left, game.P0().Library.IndexOf(shock));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dragon_Throne_of_Tarkir_pumps_the_others_by_the_power_it_last_had(bool gone)
    {
        var (game, mine, foe, _) = Equip("Dragon Throne of Tarkir", "{4}", "{3}");
        var other = Mine(game, 1, 1, name: "Other");
        Assert.True(Has(game, mine, "Defender"));
        Pay(game, mine, "{2}{T}", settle: false);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        if (gone)
            game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("5/5", true, "4/5", false), (PT(game, other), Has(game, other, "Trample"), PT(game, foe), Has(game, foe, "Trample")));
        if (!gone)
        {
            game.Emit(new Untapped(mine));
            Assert.Equal(("4/5", false, false), (PT(game, mine), Has(game, mine, "Trample"), Attacks(game, mine)));
        }
        Next(game, P1);
        Assert.Equal(("1/1", false), (PT(game, other), Has(game, other, "Trample")));
    }

    [Theory]
    [InlineData("Claim of Erebos", "{1}{B}", "Mine", "{1}{B}{T}", 18, 40)]
    [InlineData("Evanescent Intellect", "{U}", "Mine", "{1}{U}{T}", 20, 37)]
    [InlineData("Caustic Tar", "{4}{B}{B}", "Forest", "{T}", 17, 40)]
    public void Claim_of_Erebos_Evanescent_Intellect_and_Caustic_Tar_wear_a_player_down(string card, string mana, string on, string cost, int life, int library)
    {
        var (game, host, _, _) = Enchant(card, mana, on);
        Pay(game, host, cost);
        Assert.Equal((life, library, 20, 40), (Life(game, P1), Library(game, P1), Life(game), Library(game)));
    }

    [Fact]
    public void Friendly_Neighborhood_counts_your_creatures_as_the_ability_resolves()
    {
        var (game, land, foe, _) = Enchant("Friendly Neighborhood", "{3}{W}", "Forest");
        Assert.Equal(string.Join("|", Enumerable.Repeat("1/1 White Green Creature Citizen Human", 3)), Made(game));
        OnlyAsASorcery(game, land, "{1}");
        Pay(game, land, "{1}{T}", settle: false);
        game.MoveToZone(Tokens(game)[0].Id, Zone.Exile);
        Settle(game);
        Assert.Equal("6/7", PT(game, foe));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Sadistic_Obsession_shrinks_a_creature()
    {
        var (game, mine, foe, _) = Enchant("Sadistic Obsession", "{3}{B}");
        Pay(game, mine, "{B}{T}");
        Assert.Equal((1, "3/4"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
    }

    [Theory]
    [InlineData("Poultice Sliver", "{2}{W}", "{2}{T}")]
    [InlineData("Crypt Sliver", "{1}{B}", "{T}")]
    public void Poultice_Sliver_and_Crypt_Sliver_regenerate_a_Sliver(string card, string mana, string cost)
    {
        var game = Start(new Do("Mine|Other"));
        var other = Mine(game, type: "Sliver", name: "Other");
        Mine(game);
        var it = Play(game, card, mana);
        Pay(game, it, cost);
        Kill(game, "Other");
        Assert.Equal((Zone.Battlefield, true), (In(game, other), Tapped(game, other)));
        Kill(game, "Other");
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Trusty_Boomerang_comes_back_unless_its_target_is_gone(bool gone)
    {
        var (game, mine, foe, it) = Equip("Trusty Boomerang", "{1}", "{1}");
        Pay(game, mine, "{1}{T}", settle: false);
        if (gone)
            game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal(gone ? Zone.Battlefield : Zone.Hand, In(game, it));
        Assert.Equal(!gone, Tapped(game, foe));
    }

    [Theory]
    [InlineData("{2}", true)]
    [InlineData("{1}{G}", false)]
    public void Pathway_Arrows_tap_a_colorless_creature_they_hit(string cost, bool tapped)
    {
        var (game, mine, _, _) = Equip("Pathway Arrows", "{1}", "{2}", "Target");
        var target = Foe(game, cost: cost, name: "Target");
        Pay(game, mine, "{2}{T}");
        Assert.Equal((1, tapped), (Damage(game, target), Tapped(game, target)));
    }

    [Fact]
    public void Pathway_Arrows_tap_nothing_when_the_damage_is_prevented()
    {
        var (game, mine, _, _) = Equip("Pathway Arrows", "{1}", "{2}", "Target");
        var target = Foe(game, cost: "{2}", name: "Target");
        Pay(game, mine, "{2}{T}", settle: false);
        Wants(game, "Target", says: "prevent");
        var stack = game.State.Stack.Count;
        Cast(game, "Healing Salve", settle: false);
        Assert.Equal(stack + 1, game.State.Stack.Count);
        Settle(game);
        Assert.Equal((0, false), (Damage(game, target), Tapped(game, target)));
    }

    [Fact]
    public void Dual_Casting_copies_your_instant_with_a_new_target()
    {
        var (game, mine, foe, _) = Enchant("Dual Casting", "{1}{R}", wants: "P1");
        Assert.False(Offered(game, mine, "{R}"));
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, mine, "{R}"));
        Settle(game);
        var life = Life(game);
        Cast(game, "Shock", settle: false);
        Wants(game, "Shock|Foe");
        Pay(game, mine, "{R}{T}");
        Assert.Equal((18, 2, life), (Life(game, P1), Damage(game, foe), Life(game)));
    }

    [Fact]
    public void Frondland_Felidar_lets_the_vigilant_tap_creatures()
    {
        var game = Start(new Do("Foe"));
        var (bear, foe) = (Mine(game), Foe(game));
        var guard = Put(game, Creature("Guard") with { Keywords = ["Vigilance"] }, P0);
        var it = Play(game, "Frondland Felidar", "{2}{G}{W}");
        Assert.Equal((true, false), (Has(game, it, "Vigilance"), Offered(game, bear, "{1}")));
        Pay(game, guard, "{1}{T}");
        Assert.True(Tapped(game, foe));
        game.Emit(new Untapped(foe));
        Pay(game, it, "{1}{T}");
        Assert.True(Tapped(game, foe));
    }

    [Fact]
    public void Siren_Song_Lyre_taps_a_creature()
    {
        var (game, mine, foe, it) = Equip("Siren Song Lyre", "{2}", "{2}");
        Pay(game, mine, "{2}{T}");
        Assert.Equal((true, mine), (Tapped(game, foe), Wearer(game, it)));
    }

    [Fact]
    public void Umbral_Mantle_pumps_what_untaps_for_it()
    {
        var (game, mine, _, _) = Equip("Umbral Mantle", "{3}", "{0}");
        Assert.False(Offered(game, mine, "{3}"));
        Tap(game, mine);
        Pay(game, mine, "{3}", settle: false);
        Assert.False(Tapped(game, mine));
        Settle(game);
        Assert.Equal(("5/6", false), (PT(game, mine), Offered(game, mine, "{3}")));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Umbral_Mantle_does_nothing_for_a_creature_that_just_came()
    {
        var game = Start();
        var mine = Cast(game, Creature("Mine"));
        Tap(game, mine);
        var it = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(it, Named("Umbral Mantle"), P0, P0, Zone.Battlefield)));
        Wear(game, it, mine);
        Assert.False(Offered(game, mine, "{3}"));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Offered(game, mine, "{3}"));
    }

    [Fact]
    public void Mistform_Sliver_adds_a_creature_type_until_end_of_turn()
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Mistform Sliver", "{1}{U}");
        Pay(game, it, "{1}");
        Assert.Equal("1/1 Blue Creature Goblin Illusion Sliver", Looks(game, it));
        Next(game, P1);
        Assert.Equal("1/1 Blue Creature Illusion Sliver", Looks(game, it));
    }

    [Fact]
    public void Sisays_Ingenuity_draws_and_colors_a_creature()
    {
        var (game, mine, foe, _) = Enchant("Sisay's Ingenuity", "{U}", hand: 1);
        Wants(game, "Foe", says: "Black");
        Pay(game, mine, "{2}{U}");
        Assert.Equal("4/5 Black Creature Bear", Looks(game, foe));
        Next(game, P1);
        Assert.Equal("4/5 Green Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Arc_Spitter_shoots_what_blocks_the_wearer()
    {
        var (game, mine, foe, _) = Equip("Arc Spitter", "{1}", "{1}", "Bystander|Foe");
        var (other, bystander) = (Mine(game, name: "Other"), Foe(game, name: "Bystander"));
        Assert.False(Offered(game, mine, "{1}"));
        Assert.Equal("Foe Bystander", Blocks(game, [mine, other], (foe, mine), (bystander, other)));
        Pay(game, mine, "{1}");
        Pay(game, mine, "{1}");
        Assert.Equal((2, 0), (Damage(game, foe), Damage(game, bystander)));
    }

    /// <summary>A soulbond creature cast and paired with a 3/4.</summary>
    static (Game Game, ObjectId It, ObjectId Mine, ObjectId Other, ObjectId Foe) Pair(string card, string mana)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, card, mana);
        Assert.Equal((mine, it), (game.State.Object(it).PairedWith, game.State.Object(mine).PairedWith));
        Wants(game, "Foe|P1");
        return (game, it, mine, other, foe);
    }

    [Fact]
    public void Stonewright_fires_up_the_pair()
    {
        var (game, it, mine, other, _) = Pair("Stonewright", "{R}");
        Pay(game, mine, "{R}");
        Pay(game, mine, "{R}");
        Pay(game, it, "{R}");
        Assert.Equal(("5/4", "2/1", false), (PT(game, mine), PT(game, it), Offered(game, other, "{R}")));
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.False(Offered(game, it, "{R}"));
    }

    [Fact]
    public void Galvanic_Alchemist_lets_the_pair_untap()
    {
        var (game, it, mine, other, _) = Pair("Galvanic Alchemist", "{2}{U}");
        foreach (var id in new[] { it, mine })
        {
            Tap(game, id);
            Pay(game, id, "{2}{U}");
            Assert.False(Tapped(game, id));
        }
        Assert.False(Offered(game, other, "{2}{U}"));
    }

    [Fact]
    public void Stern_Mentor_lets_the_pair_mill()
    {
        var (game, it, mine, other, _) = Pair("Stern Mentor", "{3}{U}");
        Pay(game, it, "{T}");
        Pay(game, mine, "{T}");
        Assert.Equal((36, false), (Library(game, P1), Offered(game, other)));
    }

    [Fact]
    public void Deadeye_Navigator_blinks_either_of_the_pair_and_pairs_again()
    {
        var game = Start(new Do("Elvish Visionary"));
        var elf = Enter(game, "Elvish Visionary");
        var it = Play(game, "Deadeye Navigator", "{4}{U}{U}");
        Count(game, elf, "+1/+1", 1);
        Assert.Equal(1, Hand(game));
        Pay(game, elf, "{1}{U}");
        Assert.Equal((2, 0, it), (Hand(game), Counters(game, elf), game.State.Object(elf).PairedWith));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{1}{U}");
        Assert.Equal((0, elf, Zone.Battlefield), (Counters(game, it), game.State.Object(it).PairedWith, In(game, it)));
        Wants(game, "", yes: false);
        Pay(game, it, "{1}{U}");
        Assert.Equal((null, false, false), (game.State.Object(it).PairedWith, Offered(game, it, "{1}{U}"), Offered(game, elf, "{1}{U}")));
    }

    [Fact]
    public void Deadeye_Navigator_returns_a_stolen_creature_under_your_control()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Cast(game, "Act of Treason");
        Play(game, "Deadeye Navigator", "{4}{U}{U}");
        Pay(game, foe, "{1}{U}");
        Next(game, P1);
        Assert.Equal(P0, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Armor_Sliver_hardens_Slivers()
    {
        var game = Start();
        var other = Mine(game, type: "Sliver");
        Play(game, "Armor Sliver", "{2}{W}");
        Pay(game, other, "{2}");
        Pay(game, other, "{2}");
        Assert.Equal("3/6", PT(game, other));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, other));
    }

    [Fact]
    public void Zombie_Master_leads_other_Zombies_whoever_has_them()
    {
        var game = Start();
        var (other, foe) = (Mine(game, type: "Zombie", name: "Other"), Foe(game, type: "Zombie"));
        var it = Play(game, "Zombie Master", "{1}{B}{B}");
        Assert.Equal((false, true), (Offered(game, it, "{B}"), Offered(game, foe, "{B}", by: P1)));
        Pay(game, other, "{B}");
        Kill(game, "Other");
        Assert.Equal((Zone.Battlefield, true), (In(game, other), Tapped(game, other)));
        game.Emit(new Untapped(other));
        Assert.Equal("Foe", Blocks(game, [other], (foe, other)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(other));
        Put(game, "Swamp", P1);
        Assert.Equal("Foe", Blocks(game, [other, it], (foe, other), (foe, it)));
        Assert.True(game.State.Object(foe).Blocks(it));
    }

    [Fact]
    public void Villainous_Ogre_regenerates_with_a_Demon_and_never_blocks()
    {
        var game = Start();
        var foe = Foe(game, type: "Demon");
        var it = Play(game, "Villainous Ogre", "{2}{B}");
        Assert.False(Offered(game, it, "{B}"));
        var demon = Mine(game, type: "Demon", name: "Demon");
        Pay(game, it, "{B}");
        Kill(game, "Villainous Ogre");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Next(game, P1);
        game.Emit(new Untapped(it));
        Assert.Equal("", Blocks(game, [foe], (it, foe)));
        Kill(game, "Demon");
        Assert.Equal((Zone.Graveyard, false), (In(game, demon), Offered(game, it, "{B}")));
    }

    [Fact]
    public void Scuttling_Sliver_untaps_your_Slivers()
    {
        var game = Start();
        var other = Mine(game, type: "Sliver");
        var it = Play(game, "Scuttling Sliver", "{2}{U}");
        Tap(game, other); Tap(game, it);
        Pay(game, other, "{2}");
        Assert.Equal((false, true), (Tapped(game, other), Tapped(game, it)));
    }

    [Fact]
    public void Thranduil_lets_other_Elves_make_mana_and_calls_one_for_each_land()
    {
        var game = Start();
        var (elf, bear, foe) = (Mine(game, type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        var it = Play(game, "Thranduil the Strategist", "{3}{G}{U}");
        PlayLand(game, "Island");
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal("1/1 Green Creature Elf", Made(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("GU", "GU", "", "", ""), (TapsFor(game, elf), TapsFor(game, Tokens(game)[0].Id), TapsFor(game, it), TapsFor(game, bear), TapsFor(game, foe)));
    }

    [Fact]
    public void Rishkar_grows_two_and_lets_those_with_any_counter_make_mana()
    {
        var game = Start(new Do("Mine|Rishkar, Peema Renegade"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Rishkar, Peema Renegade", "{2}{G}");
        Count(game, foe, "+1/+1", 1);
        Assert.Equal(("3/3", "4/5", "3/4"), (PT(game, it), PT(game, mine), PT(game, other)));
        Assert.Equal(("G", "G", "", ""), (TapsFor(game, it), TapsFor(game, mine), TapsFor(game, other), TapsFor(game, foe)));
        Count(game, other, "stun", 1);
        Assert.Equal("G", TapsFor(game, other));
    }

    [Fact]
    public void Rishkar_may_grow_nobody()
    {
        var game = Start(new Do(few: true));
        Mine(game);
        Assert.Equal("2/2", PT(game, Play(game, "Rishkar, Peema Renegade", "{2}{G}")));
    }

    [Fact]
    public void Find_the_Path_ventures_and_doubles_the_land()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains");
        Assert.False(Affords(game, "{G}"));
        Tap(game, land);
        Play(game, "Find the Path", "{2}{G}");
        Assert.Equal(1, game.P0().DungeonRoom);
        Assert.Equal("GW", TapsFor(game, land));
        Assert.Equal((true, false, false), (Affords(game, "{G}{G}"), Affords(game, "{G}{G}{G}"), Affords(game, "{G}{W}")));
    }

    [Fact]
    public void Petrified_Hamlet_shuts_a_land_off_and_gives_it_colorless_mana()
    {
        var game = Start(new Do(says: "Diamond Valley"));
        Mine(game); Foe(game);
        var (mine, theirs) = (Put(game, "Diamond Valley"), Put(game, "Diamond Valley", P1));
        Assert.Equal((true, true, ""), (Offered(game, mine), Offered(game, theirs, by: P1), TapsFor(game, mine)));
        var it = PlayLand(game, "Petrified Hamlet");
        Assert.Equal((false, false, "C", "C", "C"), (Offered(game, mine), Offered(game, theirs, by: P1), TapsFor(game, mine), TapsFor(game, theirs), TapsFor(game, it)));
    }

    [Fact]
    public void Petrified_Hamlet_leaves_mana_abilities_alone()
    {
        var game = Start(new Do(says: "Mikokoro"));
        var (center, other) = (Put(game, "Mikokoro, Center of the Sea"), Put(game, "Diamond Valley"));
        Mine(game);
        Assert.True(Offered(game, center, "{2}"));
        PlayLand(game, "Petrified Hamlet");
        Assert.Equal((false, "C", true, ""), (Offered(game, center, "{4}"), TapsFor(game, center), Offered(game, other), TapsFor(game, other)));
    }

    [Theory]
    [InlineData("", true, false)]
    [InlineData("Rancor", true, true)]
    [InlineData("Pacifism", false, false)]
    [InlineData("Bonesplitter", false, true)]
    public void Orochi_Merge_Keeper_makes_two_mana_when_modified(string by, bool yours, bool two)
    {
        var game = Start();
        var it = Play(game, "Orochi Merge-Keeper", "{1}{G}");
        if (by != "")
            Wear(game, by, it, yours ? P0 : P1);
        Assert.Equal((true, two, false), (Affords(game, "{G}"), Affords(game, "{G}{G}"), Affords(game, "{G}{G}{G}")));
    }

    [Fact]
    public void Orochi_Merge_Keeper_is_modified_by_any_counter()
    {
        var game = Start();
        var it = Play(game, "Orochi Merge-Keeper", "{1}{G}");
        Count(game, it, "charge", 1);
        Assert.Equal((true, false), (Affords(game, "{G}{G}"), Affords(game, "{G}{G}{G}")));
    }

    [Theory]
    [InlineData(false, "2/2", true, "BGRUW")]
    [InlineData(true, "1/1", false, "")]
    public void Honored_Hierarch_makes_any_color_once_renowned(bool blocked, string size, bool vigilant, string mana)
    {
        var game = Start();
        var foe = Foe(game, 0, 5);
        var it = Play(game, "Honored Hierarch", "{G}");
        Assert.Equal(("", false), (TapsFor(game, it), Has(game, it, "Vigilance")));
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((size, vigilant, mana), (PT(game, it), Has(game, it, "Vigilance"), TapsFor(game, it)));
    }

    [Fact]
    public void A_Realm_Reborn_makes_every_other_permanent_of_yours_a_source_of_any_color()
    {
        var game = Start();
        var (mine, foe, stone, plains) = (Mine(game), Foe(game), Put(game, "Millstone"), Put(game, "Plains"));
        Tap(game, plains);
        var it = Play(game, "A Realm Reborn", "{4}{G}{G}");
        Assert.Equal(("BGRUW", "BGRUW", "BGRUW", "", ""), (TapsFor(game, mine), TapsFor(game, stone), TapsFor(game, plains), TapsFor(game, it), TapsFor(game, foe)));
    }

    [Fact]
    public void The_World_Tree_colors_six_lands()
    {
        var game = Start();
        var plains = Enumerable.Range(0, 4).Select(_ => Put(game, "Plains")).ToArray();
        var theirs = Put(game, "Plains", P1);
        var it = PlayLand(game, "The World Tree");
        Assert.Equal((true, "G", "W"), (Tapped(game, it), TapsFor(game, it), TapsFor(game, plains[0])));
        Put(game, "Plains");
        Assert.Equal(("BGRUW", "BGRUW", "W"), (TapsFor(game, it), TapsFor(game, plains[0]), TapsFor(game, theirs)));
    }

    [Fact]
    public void The_World_Tree_brings_all_the_Gods()
    {
        var game = Start();
        ObjectId[] gods = [Put(game, "Phenax, God of Deception", P0, Zone.Library), Put(game, "Heliod, God of the Sun", P0, Zone.Library), Put(game, "Shivan Dragon", P0, Zone.Library)];
        var it = Put(game, "The World Tree");
        Pay(game, it, "{W}{W}{U}{U}{B}{B}{R}{R}{G}{G}{T}");
        Assert.Equal(("Battlefield,Battlefield,Library", Zone.Graveyard), (Zones(game, gods), In(game, it)));
    }

    [Fact]
    public void Jiang_Yanggu_grows_a_creature_and_draws_mana_from_the_grown()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Jiang Yanggu, Wildcrafter", "{2}{G}");
        Assert.Equal(3, Counters(game, it, "loyalty"));
        Pay(game, it, text: "+1/+1");
        Count(game, other, "charge", 1);
        Count(game, foe, "+1/+1", 1);
        Assert.Equal((2, "4/5", "BGRUW", "", ""), (Counters(game, it, "loyalty"), PT(game, mine), TapsFor(game, mine), TapsFor(game, other), TapsFor(game, foe)));
    }

    [Fact]
    public void Gemhide_Sliver_lets_all_Slivers_make_any_color()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, type: "Sliver"));
        var it = Play(game, "Gemhide Sliver", "{1}{G}");
        Assert.Equal(("BGRUW", "BGRUW", ""), (TapsFor(game, it), TapsFor(game, foe), TapsFor(game, mine)));
    }

    [Fact]
    public void Hostile_Realm_keeps_a_creature_from_blocking_this_turn()
    {
        var (game, land, foe, _) = Enchant("Hostile Realm", "{2}{R}", "Forest");
        var (mine, other) = (Mine(game), Foe(game, name: "Other"));
        Pay(game, land, "{T}");
        Assert.Equal("Other", Blocks(game, [mine], (foe, mine), (other, mine)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
    }

    [Fact]
    public void Ghired_lets_nontoken_creatures_copy_a_token_of_this_turn()
    {
        var game = Start(new Do("Soldier"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ghired, Mirror of the Wilds", "{R}{G}{W}");
        Assert.Equal((true, false), (Has(game, it, "Haste"), Offered(game, mine)));
        Cast(game, "Raise the Alarm", P1);
        Assert.False(Offered(game, mine));
        Cast(game, "Raise the Alarm");
        var soldier = Tokens(game)[0].Id;
        Count(game, soldier, "+1/+1", 2);
        Assert.Equal((false, false), (Offered(game, soldier), Offered(game, foe, by: P1)));
        Pay(game, mine, "{T}");
        Assert.Equal(("1/1 White Creature Soldier", 3), (Looks(game, Tokens(game)[^1].Id), Tokens(game).Count));
        Next(game, P0);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Bootleggers_Stash_turns_your_lands_to_Treasure()
    {
        var game = Start();
        var theirs = Put(game, "Plains", P1);
        Play(game, "Bootleggers' Stash", "{5}{G}");
        var land = Put(game, "Plains");
        Assert.False(Offered(game, theirs, by: P1));
        Pay(game, land, "{T}");
        Assert.Equal(("Treasure", true, false), (Tokens(game).Single().Card.Name, Affords(game, "{B}"), Affords(game, "{B}{B}")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Burning_Anger_deals_the_creatures_power_as_it_last_was(bool gone)
    {
        var (game, mine, foe, _) = Enchant("Burning Anger", "{4}{R}");
        Pay(game, mine, "{T}", settle: false);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        if (gone)
            game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(4, Damage(game, foe));
    }

    [Theory]
    [InlineData("Sinstriker's Will", "{3}{W}", 3)]
    [InlineData("Quilled Sliver", "{1}{W}", 1)]
    [InlineData("Freewind Equenaut", "{2}{W}", 2)]
    public void Sinstrikers_Will_Quilled_Sliver_and_Freewind_Equenaut_shoot_attackers_and_blockers(string card, string mana, int damage)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: "Sliver");
        var it = Play(game, card, mana);
        if (card == "Freewind Equenaut")
        {
            Assert.True(Has(game, mine = it, "Flying"));
            Wear(game, "Pacifism", it, P1);
        }
        var (foe, idle, helper) = (Foe(game), Foe(game, name: "Idle"), Mine(game, name: "Helper"));
        Wants(game, "Idle|Foe");
        Assert.False(Offered(game, mine));
        Blocks(game, [helper], (foe, helper));
        Pay(game, mine, "{T}");
        Assert.Equal((damage, 0), (Damage(game, foe), Damage(game, idle)));
        Wants(game, "Idle|Helper");
        game.Emit(new Untapped(mine));
        Pay(game, mine, "{T}");
        Assert.Equal(damage, Damage(game, helper));
    }

    [Fact]
    public void Quilled_Sliver_arms_their_Slivers_and_Freewind_Equenaut_only_itself_enchanted()
    {
        var game = Start();
        var (sliver, foe) = (Mine(game, type: "Sliver"), Foe(game, type: "Sliver"));
        var quilled = Enter(game, "Quilled Sliver");
        var bird = Enter(game, "Freewind Equenaut");
        Combat(game, Step.BeginCombat, [sliver]);
        Combat(game, Step.DeclareAttackers, [sliver]);
        Assert.Equal((true, true, false), (Offered(game, quilled), Offered(game, foe, by: P1), Offered(game, bird)));
    }

    [Fact]
    public void Psionic_Sliver_hurts_itself_more()
    {
        var game = Start(new Do("P1"));
        var other = Mine(game, type: "Sliver");
        var it = Play(game, "Psionic Sliver", "{4}{U}");
        Pay(game, other, "{T}");
        Assert.Equal((18, 3), (Life(game, P1), Damage(game, other)));
        Pay(game, it, "{T}");
        Assert.Equal((16, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Lightning_Prowess_pings()
    {
        var (game, mine, foe, _) = Enchant("Lightning Prowess", "{2}{R}");
        Pay(game, mine, "{T}");
        Assert.Equal(1, Damage(game, foe));
    }

    [Fact]
    public void Noxious_Field_hurts_everyone()
    {
        var (game, land, foe, _) = Enchant("Noxious Field", "{1}{B}{B}", "Forest");
        var mine = Mine(game);
        Pay(game, land, "{T}");
        Assert.Equal((19, 19, 1, 1), (Life(game), Life(game, P1), Damage(game, mine), Damage(game, foe)));
        Assert.All(game.Log.OfType<DamageDealt>(), x => Assert.Equal(land, x.Source));
    }

    [Fact]
    public void Ocular_Halo_draws_and_grants_vigilance_for_white()
    {
        var (game, mine, _, it) = Enchant("Ocular Halo", "{3}{U}");
        Pay(game, mine, "{T}");
        Assert.Equal((1, false), (Hand(game), Has(game, mine, "Vigilance")));
        Pay(game, it, "{W}");
        Assert.True(Has(game, mine, "Vigilance"));
        Next(game, P1);
        Assert.False(Has(game, mine, "Vigilance"));
    }

    [Fact]
    public void Resplendent_Mentor_lets_your_white_creatures_gain_life()
    {
        var game = Start();
        var (white, green, theirs) = (Mine(game, cost: "{W}"), Mine(game), Foe(game, cost: "{W}"));
        var it = Play(game, "Resplendent Mentor", "{4}{W}");
        Assert.False(Offered(game, green) || Offered(game, theirs, by: P1));
        Pay(game, white, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Phenax_mills_by_toughness_and_is_a_creature_with_devotion_seven()
    {
        var game = Start(new Do("P1"));
        var (mine, theirs) = (Mine(game), Foe(game));
        var it = Play(game, "Phenax, God of Deception", "{3}{U}{B}");
        Assert.Equal(("Blue Black Enchantment", false, true, false), (Looks(game, it), Offered(game, it), Has(game, it, "Indestructible"), Offered(game, theirs, by: P1)));
        Pay(game, mine, "{T}", settle: false);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        Settle(game);
        Assert.Equal(35, Library(game, P1));
        var devout = Mine(game, cost: "{U}{U}{B}{B}{U/B}", name: "Devout");
        Assert.Equal("4/7", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal(28, Library(game, P1));
        // No creature as its ability resolves, it has no toughness.
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(devout, Zone.Exile);
        Settle(game);
        Assert.Equal((28, Zone.Battlefield), (Library(game, P1), In(game, it)));
    }

    [Fact]
    public void Magma_Sliver_adds_as_much_power_as_there_are_Slivers()
    {
        var game = Start(new Do("Mine|Other"));
        var other = Mine(game, type: "Sliver", name: "Other");
        Mine(game); Foe(game, type: "Sliver");
        var it = Play(game, "Magma Sliver", "{3}{R}");
        Pay(game, it, "{T}");
        Assert.Equal("6/4", PT(game, other));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, other));
    }

    [Fact]
    public void Archery_Training_shoots_with_its_own_arrows()
    {
        var (game, mine, foe, it) = Enchant("Archery Training", "{W}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "arrow"));
        Next(game, P0, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Wants(game, "Foe", yes: false);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "arrow"));
        Count(game, Wear(game, "Archery Training", mine), "arrow", 1);
        Next(game, P1);
        Assert.False(Offered(game, mine));
        Assert.True(Attacks(game, foe));
        var both = Abilities(game, mine);
        Assert.Equal(2, both.Count);
        game.Take(both[0], P0);
        Settle(game);
        var first = Damage(game, foe);
        game.Emit(new Untapped(mine));
        game.Take(Abilities(game, mine)[1], P0);
        Settle(game);
        Assert.Equal((3, true), (Damage(game, foe), first is 1 or 2));
        Assert.Equal(2, Counters(game, it, "arrow"));
    }

    [Fact]
    public void Screeching_Sliver_mills_one()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Screeching Sliver", "{U}");
        Pay(game, it, "{T}");
        Assert.Equal((39, 40), (Library(game, P1), Library(game)));
    }

    [Fact]
    public void Flowering_Field_prevents_one_damage_to_anything()
    {
        var (game, land, foe, _) = Enchant("Flowering Field", "{1}{W}", "Forest", "Foe");
        Pay(game, land, "{T}");
        Hit(game, land, foe, 2);
        Hit(game, land, foe, 1);
        Assert.Equal(2, Damage(game, foe));
        Wants(game, "P1");
        Pay(game, land, "{T}");
        Hit(game, foe, P0, 2);
        Hit(game, foe, P1, 2);
        Assert.Equal((18, 19), (Life(game), Life(game, P1)));
        Pay(game, land, "{T}");
        Next(game, P1);
        Hit(game, foe, P1, 1);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Security_Blockade_brings_a_Knight_and_prevents_one_damage_to_you()
    {
        var (game, land, foe, _) = Enchant("Security Blockade", "{2}{W}", "Forest");
        Assert.Equal("2/2 White Creature Knight Vigilance", Made(game));
        Pay(game, land, "{T}");
        Hit(game, foe, P1, 1);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 1);
        Assert.Equal((17, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Footfall_Crater_gives_trample_and_haste_and_cycles()
    {
        var (game, land, foe, _) = Enchant("Footfall Crater", "{R}", "Forest");
        Pay(game, land, "{T}");
        Assert.Equal((true, true), (Has(game, foe, "Trample"), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal((false, false), (Has(game, foe, "Trample"), Has(game, foe, "Haste")));
        Tap(game, land);
        var other = Hold(game, "Footfall Crater");
        Pay(game, other, "{1}", "cycling");
        Assert.Equal((Zone.Graveyard, 1), (In(game, other), Hand(game)));
    }

    [Fact]
    public void Forbidden_Lore_pumps_a_creature()
    {
        var (game, land, foe, _) = Enchant("Forbidden Lore", "{2}{G}", "Forest");
        Pay(game, land, "{T}");
        Assert.Equal("6/6", PT(game, foe));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Samite_Blessing_stops_the_next_damage_of_one_source_to_one_creature()
    {
        var (game, mine, foe, _) = Enchant("Samite Blessing", "{W}", wants: "Other");
        var (other, rival) = (Mine(game, 3, 9, name: "Other"), Foe(game, name: "Rival"));
        Pay(game, mine, "{T}", settle: false);
        Wants(game, "Foe");
        Settle(game);
        Hit(game, foe, mine, 1);
        Hit(game, rival, other, 1);
        Hit(game, foe, other, 4);
        Assert.Equal((1, 1), (Damage(game, mine), Damage(game, other)));
        Hit(game, foe, other, 4);
        Assert.Equal(5, Damage(game, other));
    }

    [Theory]
    [InlineData("Foe", false, 3, Zone.Graveyard)]
    [InlineData("Foe", true, 3, Zone.Graveyard)]
    [InlineData("Mine", false, 0, Zone.Graveyard)]
    public void Predatory_Urge_has_the_two_creatures_hurt_each_other(string at, bool gone, int damage, Zone where)
    {
        var (game, mine, foe, _) = Enchant("Predatory Urge", "{3}{G}", wants: at);
        Pay(game, mine, "{T}", settle: false);
        if (gone)
            game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal((damage, where), (Damage(game, foe), In(game, mine)));
    }

    [Fact]
    public void Predatory_Urge_does_nothing_when_its_target_is_gone()
    {
        var (game, mine, foe, _) = Enchant("Predatory Urge", "{3}{G}");
        Pay(game, mine, "{T}", settle: false);
        game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal(0, Damage(game, mine));
    }

    [Theory]
    [InlineData("Shock", "Opt")]
    [InlineData("Nothing", "Shock")]
    public void Oracles_Insight_scries_before_it_draws(string away, string drawn)
    {
        var (game, mine, _, _) = Enchant("Oracle's Insight", "{3}{U}");
        Top(game, "Opt"); Top(game, "Shock");
        Wants(game, away, few: away != "Nothing");
        if (away == "Nothing")
            SetAgent(game, new PassiveAgent());
        Pay(game, mine, "{T}");
        Assert.Equal(drawn, game.State.Object(game.P0().Hand.Single()).Card.Name);
    }

    static void SetAgent(Game game, IDecisionMaker agent) => ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = agent;

    [Fact]
    public void The_Odd_Acorn_Gang_pumps_Squirrels_and_draws_once_for_their_damage()
    {
        var game = Start(new Do("Mine|Other"));
        var (other, bear, theirs) = (Mine(game, type: "Squirrel", name: "Other"), Mine(game), Foe(game, type: "Squirrel"));
        var it = Play(game, "The Odd Acorn Gang", "{3}{B}{G}");
        Assert.Equal((true, true, true), (Has(game, it, "Reach"), Has(game, it, "Menace"), Has(game, it, "Trample")));
        Assert.False(Offered(game, bear) || Offered(game, theirs, by: P1));
        OnlyAsASorcery(game, it, "");
        Pay(game, other, "{T}");
        Assert.Equal(("5/6", true), (PT(game, other), Has(game, other, "Trample")));
        game.Emit(new Untapped(other));
        Fight(game, [bear]);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.Main2);
        Fight(game, [it, other]);
        Assert.Equal((1, 7), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Telekinetic_Sliver_taps_any_permanent()
    {
        var game = Start(new Do("Plains"));
        var plains = Put(game, "Plains", P1);
        var it = Play(game, "Telekinetic Sliver", "{2}{U}{U}");
        Pay(game, it, "{T}");
        Assert.True(Tapped(game, plains));
    }

    [Fact]
    public void Debtors_Pulpit_taps_a_creature()
    {
        var (game, land, foe, _) = Enchant("Debtor's Pulpit", "{4}{W}", "Forest");
        Pay(game, land, "{T}");
        Assert.True(Tapped(game, foe));
    }

    [Theory]
    [InlineData(0, true, 20)]
    [InlineData(1, true, 18)]
    [InlineData(1, false, 20)]
    public void Sunken_Field_counters_what_isnt_paid_for(int mana, bool pays, int life)
    {
        var (game, land, _, _) = Enchant("Sunken Field", "{1}{U}", "Forest", "Shock");
        Assert.False(Offered(game, land));
        Wants(game, "P0", P1, yes: pays);
        Cast(game, "Shock", P1, settle: false);
        Pool(game, $"{{{mana}}}", P1);
        Pay(game, land, "{T}");
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("Trample", true, 17, 0, 13)]
    [InlineData("Trample", false, 20, 3, 20)]
    [InlineData("Flying", true, 20, 3, 16)]
    public void Proud_Wildbonder_lets_tramplers_ignore_their_blockers(string keyword, bool ignores, int life, int damage, int after)
    {
        var game = Start(new Do(yes: ignores));
        var foe = Put(game, Creature("Foe", 0, 9) with { Keywords = ["Reach"] }, P1);
        var other = Put(game, Creature("Other", 3, 3) with { Keywords = [keyword] }, P0);
        var it = Play(game, "Proud Wildbonder", "{2}{R}{G}");
        Assert.True(Has(game, it, "Trample"));
        Fight(game, [other], (foe, other));
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
        Begin(game, Step.Main2);
        game.Emit(new DamageRemoved());
        Fight(game, [it], (foe, it));
        Assert.Equal(after, Life(game, P1));
    }

    [Fact]
    public void Proud_Wildbonder_does_nothing_for_their_tramplers()
    {
        var game = Start();
        var wall = Mine(game, 0, 9);
        Play(game, "Proud Wildbonder", "{2}{R}{G}");
        var foe = Put(game, Creature("Foe", 3, 3) with { Keywords = ["Trample"] }, P1);
        Next(game, P1);
        Fight(game, [foe], (wall, foe));
        Assert.Equal((20, 3), (Life(game), Damage(game, wall)));
    }

    [Theory]
    [InlineData("Hexing Squelcher", true, 18, 2)]
    [InlineData("Hexing Squelcher", false, 20, 0)]
    [InlineData("Mine", true, 18, 2)]
    [InlineData("Mine", false, 20, 0)]
    public void Hexing_Squelcher_wards_itself_and_your_other_creatures(string at, bool pays, int life, int damage)
    {
        var game = Start();
        var mine = Mine(game, 3, 9);
        var it = Play(game, "Hexing Squelcher", "{1}{R}");
        Count(game, it, "+1/+1", 3);
        Wants(game, at, P1, yes: pays);
        Cast(game, "Shock", P1);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, at == "Mine" ? mine : it)));
    }

    [Fact]
    public void Hexing_Squelcher_wards_none_of_theirs()
    {
        var game = Start(new Do("Foe"));
        Enter(game, "Hexing Squelcher");
        var foe = Foe(game);
        Cast(game, "Shock");
        Assert.Equal((20, 2), (Life(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Hexing Squelcher", false, Zone.Battlefield)]
    [InlineData("Test Bear", true, Zone.Battlefield)]
    [InlineData("Test Bear", false, Zone.Graveyard)]
    public void Hexing_Squelcher_and_your_spells_cant_be_countered(string card, bool with, Zone where)
    {
        var game = Start();
        if (with)
            Enter(game, "Hexing Squelcher");
        var spell = Cast(game, card == "Test Bear" ? Bear : Named(card), settle: false);
        Wants(game, card, P1);
        Cast(game, "Counterspell", P1);
        Assert.Equal(where, In(game, spell));
    }

    [Theory]
    [InlineData("Mishra, Tamer of Mak Fawa", true)]
    [InlineData("Forest", true)]
    [InlineData("Forest", false)]
    public void Mishra_wards_your_permanents_with_a_sacrifice(string at, bool pays)
    {
        var game = Start();
        var (land, plains) = (Put(game, "Forest"), Put(game, "Plains", P1));
        Tap(game, land);
        var it = Play(game, "Mishra, Tamer of Mak Fawa", "{3}{B}{R}");
        Wants(game, at + "|Plains", P1, yes: pays);
        Cast(game, "Assassin's Trophy", P1);
        Assert.Equal((pays ? Zone.Graveyard : Zone.Battlefield, pays ? Zone.Graveyard : Zone.Battlefield), (In(game, plains), In(game, at == "Forest" ? land : it)));
    }

    [Fact]
    public void Mishra_unearths_your_artifact_cards()
    {
        var game = Start(new Do("Millstone"));
        Enter(game, "Mishra, Tamer of Mak Fawa");
        var (stone, second, theirs, bear) = (Put(game, "Millstone", P0, Zone.Graveyard), Put(game, "Sol Ring", P0, Zone.Graveyard), Put(game, "Millstone", P1, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        Assert.False(Offered(game, theirs, "{1}{B}{R}") || Offered(game, theirs, "{1}{B}{R}", by: P1) || Offered(game, bear, "{1}{B}{R}"));
        OnlyAsASorcery(game, stone, "{1}{B}{R}");
        Pay(game, stone, "{1}{B}{R}");
        Assert.Equal((Zone.Battlefield, true), (In(game, stone), Has(game, stone, "Haste")));
        Cast(game, "Shatter");
        Assert.Equal(Zone.Exile, In(game, stone));
        Pay(game, second, "{1}{B}{R}");
        Assert.Equal(Zone.Battlefield, In(game, second));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, second));
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, true, false)]
    [InlineData(2, true, true)]
    public void Breath_of_Dreams_must_be_paid_for_and_so_must_green_creatures(int islands, bool breath, bool mine)
    {
        var game = Start(new Do(no: islands == 1 ? "Mine" : null));
        var (green, white) = (Mine(game), Mine(game, cost: "{W}", name: "White"));
        var it = Play(game, "Breath of Dreams", "{2}{U}{U}");
        for (var i = 0; i < islands; i++)
            Put(game, "Island");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((breath ? Zone.Battlefield : Zone.Graveyard, mine ? Zone.Battlefield : Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, green), In(game, white)));
        if (mine)
            Assert.Equal((1, 1), (Counters(game, it, "age"), Counters(game, green, "age")));
    }

    [Fact]
    public void Breath_of_Dreams_weighs_on_their_green_creatures_in_their_upkeep()
    {
        var game = Start();
        var (foe, white) = (Foe(game), Foe(game, cost: "{W}"));
        Enter(game, "Breath of Dreams");
        Put(game, "Island");
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, foe), In(game, white)));
    }

    [Fact]
    public void Mana_Chains_cost_the_creatures_controller_more_each_upkeep()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Mana Chains", "{U}");
        var plains = Put(game, "Plains", P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(0, Counters(game, foe, "age"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, true), (In(game, foe), Counters(game, foe, "age"), Tapped(game, plains)));
        game.Emit(new Untapped(plains));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData("{7}", 16)]
    [InlineData("{6}", 20)]
    [InlineData("{6}{G}", 20)]
    public void Zhulodok_gives_big_colorless_spells_cascade_twice(string cost, int life)
    {
        var game = Start(new Do("P1"));
        var it = Hold(game, "Zhulodok, Void Gorger");
        Assert.False(Castable(game, it, "{G}{G}{G}{G}{G}{G}") || Castable(game, it, "{4}{C}"));
        Assert.True(Castable(game, it, "{5}{C}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("7/4", PT(game, it));
        for (var i = 0; i < 3; i++)
            Top(game, "Shock");
        var big = Cast(game, Creature("Big", cost: cost));
        Assert.Equal((Zone.Battlefield, life), (In(game, big), Life(game, P1)));
    }

    [Fact]
    public void Zhulodok_gives_nothing_to_a_spell_cast_from_exile()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Zhulodok, Void Gorger");
        for (var i = 0; i < 4; i++)
            Top(game, "Shock");
        var big = Top(game, Creature("Big", cost: "{8}"));
        Cast(game, Creature("Bigger", cost: "{10}"));
        Assert.Equal((Zone.Battlefield, 18), (In(game, big), Life(game, P1)));
    }

    static ObjectId Jace(Game game, int loyalty)
    {
        var jace = Tokens(game).Single(x => Now(game, x.Id).Types.Contains("Planeswalker")).Id;
        Assert.Equal(("Blue Planeswalker Jace", loyalty), (Looks(game, jace), Counters(game, jace, "loyalty")));
        return jace;
    }

    [Fact]
    public void Way_of_the_Pyromancer_gives_planeswalkers_a_loyalty_ability_for_red_mana()
    {
        var game = Start();
        Play(game, "Way of the Pyromancer", "{1}{R}");
        var jace = Jace(game, 2);
        var theirs = Put(game, "Jace, the Mind Sculptor", P1);
        Next(game, P1);
        Assert.False(Offered(game, theirs, by: P1, text: "add {r}"));
        Next(game, P0);
        Assert.Equal(2, Abilities(game, jace).Count);
        Pay(game, jace, text: "[+1]", settle: false, left: 0);
        Assert.Single(game.State.Stack);
        game.ResolveStack();
        Assert.Equal((1, 3, false), (game.P0().Pool.Of(Color.Red), Counters(game, jace, "loyalty"), Offered(game, jace)));
        Next(game, P0);
        Pay(game, jace, text: "[-3]");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Foe|P1", 2)]
    [InlineData("P1", 0)]
    public void Way_of_the_Warlord_lets_planeswalkers_hit_a_creature_and_a_player(string wants, int damage)
    {
        var game = Start();
        Play(game, "Way of the Warlord", "{2}{R}");
        var (jace, foe) = (Jace(game, 5), Foe(game));
        Wants(game, wants, few: damage == 0);
        if (damage == 0)
            game.MoveToZone(foe, Zone.Exile);
        Pay(game, jace, text: "[-4]");
        Assert.Equal((damage, 18, 1), (damage == 0 ? 0 : Damage(game, foe), Life(game, P1), Counters(game, jace, "loyalty")));
    }

    [Fact]
    public void Way_of_the_Warlord_empowers_the_Jace_you_have()
    {
        var game = Start();
        Play(game, "Way of the Pyromancer", "{1}{R}");
        Play(game, "Way of the Warlord", "{2}{R}");
        Assert.Equal("[-1] [-3] [-4] [+1]", string.Join(" ", Abilities(game, Jace(game, 7)).Select(x => x.Text.Split(' ')[0]).Order()));
    }

    [Theory]
    [InlineData("Surestrike Trident", "{t}, unattach Surestrike Trident: this creature deals damage equal to its power to target player or planeswalker")]
    [InlineData("Leonin Bola", "{t}, unattach Leonin Bola: tap target creature")]
    [InlineData("Blinding Powder", "unattach Blinding Powder: prevent all combat damage that would be dealt to this creature this turn")]
    [InlineData("Psychic Overload", "discard two artifact cards: untap this permanent")]
    [InlineData("Immobilizing Ink", "{1}, discard a card: untap this creature")]
    [InlineData("Chamber of Manipulation", "{t}, discard a card: gain control of target creature until end of turn")]
    [InlineData("Hibernation Sliver", "pay 2 life: return this permanent to its owner's hand")]
    [InlineData("Sinking Feeling", "{1}, put a -1/-1 counter on this creature: untap this creature")]
    [InlineData("Sporoloth Ancient", "remove two spore counters from this creature: create a 1/1 green saproling creature token")]
    [InlineData("Animal Boneyard", "{t}, sacrifice a creature: you gain life equal to the sacrificed creature's toughness")]
    [InlineData("Ninja's Kunai", "{1}, {t}, sacrifice Ninja's Kunai: Ninja's Kunai deals 3 damage to any target")]
    [InlineData("Necrotic Sliver", "{3}, sacrifice this permanent: destroy target permanent")]
    [InlineData("Mindwhip Sliver", "{2}, sacrifice this permanent: target player discards a card at random. activate only as a sorcery")]
    [InlineData("Mindlash Sliver", "{1}, sacrifice this permanent: each player discards a card")]
    [InlineData("Victual Sliver", "{2}, sacrifice this permanent: you gain 4 life")]
    [InlineData("Cautery Sliver", "{1}, sacrifice this permanent: this permanent deals 1 damage to any target")]
    [InlineData("Cautery Sliver", "{1}, sacrifice this permanent: prevent the next 1 damage that would be dealt to target player, planeswalker, or sliver creature this turn")]
    [InlineData("Firewake Sliver", "{1}, sacrifice this permanent: target sliver creature gets +2/+2 until end of turn")]
    [InlineData("Basal Sliver", "sacrifice this permanent: add {b}{b}")]
    [InlineData("Leafdrake Roost", "{g}{u}, {t}: create a 2/2 green and blue drake creature token with flying")]
    [InlineData("Dragon Throne of Tarkir", "{2}, {t}: other creatures you control gain trample and get +x/+x until end of turn, where x is this creature's power")]
    [InlineData("Evanescent Intellect", "{1}{u}, {t}: target player mills three cards")]
    [InlineData("Poultice Sliver", "{2}, {t}: regenerate target sliver")]
    [InlineData("Trusty Boomerang", "{1}, {t}: tap target creature. return Trusty Boomerang to its owner's hand")]
    [InlineData("Pathway Arrows", "{2}, {t}: this creature deals 1 damage to target creature. if a colorless creature is dealt damage this way, tap it")]
    [InlineData("Frondland Felidar", "{1}, {t}: tap target creature")]
    [InlineData("Siren Song Lyre", "{2}, {t}: tap target creature")]
    [InlineData("Mistform Sliver", "{1}: this permanent becomes the creature type of your choice in addition to its other types until end of turn")]
    [InlineData("Sisay's Ingenuity", "{2}{u}: target creature becomes the color of your choice until end of turn")]
    [InlineData("Scuttling Sliver", "{2}: untap this creature")]
    [InlineData("Hostile Realm", "{t}: target creature can't block this turn")]
    [InlineData("Spawning Grounds", "{t}: create a 5/5 green beast creature token with trample")]
    [InlineData("Bootleggers' Stash", "{t}: create a treasure token")]
    [InlineData("Presence of Gond", "{t}: create a 1/1 green elf warrior creature token")]
    [InlineData("Burning Anger", "{t}: this creature deals damage equal to its power to any target")]
    [InlineData("Psionic Sliver", "{t}: this creature deals 2 damage to any target and 3 damage to itself")]
    [InlineData("Phenax, God of Deception", "{t}: target player mills x cards, where x is this creature's toughness")]
    [InlineData("Magma Sliver", "{t}: target sliver creature gets +x/+0 until end of turn, where x is the number of slivers on the battlefield")]
    [InlineData("Screeching Sliver", "{t}: target player mills a card")]
    [InlineData("Flowering Field", "{t}: prevent the next 1 damage that would be dealt to any target this turn")]
    [InlineData("Security Blockade", "{t}: prevent the next 1 damage that would be dealt to you this turn")]
    [InlineData("Crypt Sliver", "{t}: regenerate target sliver")]
    [InlineData("Samite Blessing", "{t}: the next time a source of your choice would deal damage to target creature this turn, prevent that damage")]
    [InlineData("Predatory Urge", "{t}: this creature deals damage equal to its power to target creature. that creature deals damage equal to its power to this creature")]
    [InlineData("Telekinetic Sliver", "{t}: tap target permanent")]
    [InlineData("Debtor's Pulpit", "{t}: tap target creature")]
    [InlineData("Sedge Sliver", "{b}: regenerate this permanent")]
    public void What_is_given_is_offered_in_the_words_of_the_card(string card, string words)
    {
        var game = Start(new Do("Mine"));
        var (mine, land) = (Put(game, Creature("Mine", 3, 4, "Sliver") with { Keywords = ["Vigilance"] }, P0), Put(game, "Forest"));
        Foe(game);
        Hold(game, "Sol Ring"); Hold(game, "Mox Ruby");
        Count(game, mine, "spore", 2);
        var it = Put(game, card);
        if (game.State.Object(it).Card.Subtypes.Overlaps(["Aura", "Equipment"]))
        {
            Wear(game, it, mine);
            if (Wearer(game, it) != mine)
                Wear(game, it = Put(game, card), land);
        }
        Mana(game);
        Assert.Contains(words, Abilities(game, mine).Concat(Abilities(game, land)).Select(x => x.Text), StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Archery Training", "{t}: this creature deals x damage to target attacking or blocking creature, where x is the number of arrow counters on Archery Training.")]
    [InlineData("Dual Casting", "{r}, {t}: copy target instant or sorcery spell you control. you may choose new targets for the copy.")]
    [InlineData("Freewind Equenaut", "{t}: this creature deals 2 damage to target attacking or blocking creature.")]
    [InlineData("Galvanic Alchemist", "{2}{u}: untap this creature.")]
    [InlineData("Sinstriker's Will", "{t}: this creature deals damage equal to its power to target attacking or blocking creature.")]
    [InlineData("Stern Mentor", "{t}: target player mills two cards.")]
    [InlineData("Stonewright", "{r}: this creature gets +1/+0 until end of turn.")]
    [InlineData("Sunken Field", "{t}: counter target spell unless its controller pays {1}.")]
    [InlineData("Titan of Eternal Fire", "{r}, {t}: this creature deals 1 damage to any target.")]
    [InlineData("Villainous Ogre", "{b}: regenerate this creature.")]
    [InlineData("Zombie Master", "{b}: regenerate this permanent.")]
    [InlineData("Arc Spitter", "{1}: this creature deals 1 damage to target creature that's blocking it.")]
    [InlineData("Way of the Deathbringer", "[−2]: you may sacrifice a creature. if you do, create a 4/4 green beast creature token with trample.")]
    [InlineData("Way of the Warlord", "[−4]: this planeswalker deals 2 damage to up to one target creature or planeswalker and 2 damage to target player.")]
    [InlineData("Ghired, Mirror of the Wilds", "{t}: create a token that's a copy of target token you control that entered this turn.")]
    [InlineData("Quilled Sliver", "{t}: this permanent deals 1 damage to target attacking or blocking creature.")]
    public void What_a_card_gives_at_times_has_the_words_of_the_card(string card, string words) =>
        Assert.Contains(words, Named(card).Abilities.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<Effect>().Select(Interpreter.Printed), StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Giants_Amulet_gives_hexproof_while_the_creature_is_untapped()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, toughness: 9);
        Wear(game, "Giant's Amulet", mine);
        Assert.Equal((true, "3/10"), (Has(game, mine, "Hexproof"), PT(game, mine)));
        Wants(game, "Mine", P1);
        Assert.DoesNotContain(mine, Aims(game, "Shock"));
        Tap(game, mine);
        Assert.False(Has(game, mine, "Hexproof"));
        Assert.Contains(mine, Aims(game, "Shock"));
    }

    /// <summary>What the other player's spell of one target could be aimed at.</summary>
    static List<ObjectId> Aims(Game game, string card)
    {
        var spell = Hold(game, card, P1);
        var slot = Assert.Single(TargetSlots.Of(game.State.Object(spell).Card.SpellEffects));
        return TargetSlots.Candidates(slot, game, P1, spell).Where(x => x.IsObject).Select(x => x.Object.Value).ToList();
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Garruk_Savage_Herald_has_your_creatures_ignore_their_blockers_for_a_turn(bool ignores, int life)
    {
        var game = Start(new Do(yes: ignores));
        var (mine, foe, garruk) = (Mine(game), Foe(game), Enter(game, "Garruk, Savage Herald"));
        Count(game, garruk, "loyalty", 7);
        Pay(game, garruk, text: "[-7]");
        Fight(game, [mine], (foe, mine));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Restless_Spire_strikes_first_in_your_turn_only()
    {
        var game = Start();
        var it = Put(game, "Restless Spire");
        Pay(game, it, "{U}{R}");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "FirstStrike")));
        Next(game, P1);
        Pay(game, it, "{U}{R}");
        Assert.Equal(("2/1", false), (PT(game, it), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData("P1", 0)]
    [InlineData("prevented", 1)]
    public void Sonic_Shrieker_has_only_a_player_it_dealt_damage_discard(string how, int left)
    {
        var game = Start(new Do("P1"), new Do("P1", says: "prevent"));
        Hold(game, "Forest", P1);
        if (how == "prevented")
            Cast(game, "Healing Salve", P1);
        Enter(game, "Sonic Shrieker");
        Assert.Equal((left == 1 ? 20 : 18, 22, left), (Life(game, P1), Life(game), Hand(game, P1)));
    }

    [Fact]
    public void Mogg_Fanatic_sacrificed_deals_its_damage_with_what_Basilisk_Collar_gave_it()
    {
        var game = Start(new Do("Foe"));
        var (goblin, foe) = (Put(game, "Mogg Fanatic"), Foe(game));
        Wear(game, "Basilisk Collar", goblin);
        Pay(game, goblin);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 21), (In(game, goblin), In(game, foe), Life(game)));
    }

    [Fact]
    public void Silverblade_Paladin_is_paired_no_more_with_what_left_and_came_back()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Silverblade Paladin", "{1}{W}{W}");
        Assert.True(Has(game, mine, "DoubleStrike") && Has(game, it, "DoubleStrike"));
        Wants(game, "Mine", yes: false);
        Cast(game, "Cloudshift");
        Assert.False(Has(game, mine, "DoubleStrike") || Has(game, it, "DoubleStrike"));
    }

    [Fact]
    public void Farmstead_Gleaner_untaps_for_its_counter_once_it_has_been_there_for_a_turn()
    {
        var game = Start();
        var it = Cast(game, "Farmstead Gleaner");
        Tap(game, it);
        Assert.False(Offered(game, it, "{2}"));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{2}");
        Assert.Equal((1, false), (Counters(game, it, "+1/+1"), Tapped(game, it)));
    }

    [Fact]
    public void Manascape_Refractor_taps_as_the_basic_lands_do()
    {
        var game = Start();
        var it = Enter(game, "Manascape Refractor");
        game.Emit(new Untapped(it));
        Put(game, "Forest");
        Put(game, "Island", P1);
        Assert.Equal("GU", string.Concat(TapsFor(game, it).Order()));
    }

    [Fact]
    public void Guiltfeeder_drains_for_the_defenders_graveyard()
    {
        var game = Start();
        var it = Put(game, "Guiltfeeder");
        Put(game, "Shock", zone: Zone.Graveyard);
        for (var i = 0; i < 3; i++)
            Put(game, "Shock", P1, Zone.Graveyard);
        Blocks(game, [it]);
        Settle(game);
        Assert.Equal((17, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("Alpharael, Stonechosen", 4, 9)]
    [InlineData("Terisian Mindbreaker", 9, 4)]
    [InlineData("Lord Xander, the Collector", 9, 5)]
    public void Half_of_what_is_the_defenders_is_counted_for_them(string card, int life, int library)
    {
        var game = Start();
        var it = Put(game, card);
        Dies(game, Foe(game));
        game.Emit(new LifeChanged(P1, -11, "lose"));
        while (game.P1().Library.Count > 9)
            game.MoveToZone(game.P1().Library[0], Zone.Exile);
        Assert.True(Attacks(game, it));
        Settle(game);
        Assert.Equal((life, 20, library), (Life(game, P1), Life(game), game.P1().Library.Count));
    }

    [Fact]
    public void Expedition_Diviners_that_die_together_each_draw()
    {
        var game = Start();
        var (one, two) = (Put(game, "Expedition Diviner"), Put(game, "Expedition Diviner"));
        Cast(game, "Wrath of God");
        Assert.Equal((2, Zone.Graveyard, Zone.Graveyard), (Hand(game), In(game, one), In(game, two)));
        Dies(game, Put(game, "Expedition Diviner"));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Way_of_the_Cryomancer_copies_the_next_instant_only()
    {
        var game = Start(new Do("P1"));
        Play(game, "Way of the Cryomancer", "{2}{U}");
        var jace = Jace(game, 5);
        Pay(game, jace, text: "copy");
        Assert.Equal(2, Counters(game, jace, "loyalty"));
        Cast(game, Bear);
        Wants(game, "P1");
        Cast(game, "Shock", settle: false);
        Wants(game, "P0");
        Settle(game);
        Assert.Equal((18, 18), (Life(game), Life(game, P1)));
        Wants(game, "P1");
        Cast(game, "Shock");
        Assert.Equal((18, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1, 4)]
    [InlineData(false, 0, 0)]
    public void Way_of_the_Deathbringer_trades_a_creature_for_a_Beast(bool with, int beasts, int power)
    {
        var game = Start(new Do("Mine"));
        Play(game, "Way of the Deathbringer", "{2}{B}");
        var jace = Jace(game, 5);
        var mine = Mine(game);
        if (!with)
            Wants(game, "", yes: false, few: true);
        Pay(game, jace, text: "[-2]");
        Assert.Equal((with ? Zone.Graveyard : Zone.Battlefield, 3, beasts), (In(game, mine), Counters(game, jace, "loyalty"), Tokens(game).Count - 1));
        if (with)
            Assert.EndsWith("4/4 Green Creature Beast Trample", Made(game));
        Assert.Equal(power, Tokens(game).Sum(x => Now(game, x.Id).Power));
    }

    [Theory]
    [InlineData("Opt|Shock|Test Bear|Shock", 1)]
    [InlineData("Shock|Forest|Shock|Shock", 1)]
    [InlineData("Shock|Shock|Opt|Shock|Test Bear", 0)]
    public void Viviens_Talent_digs_for_a_creature_or_land(string library, int found)
    {
        var game = Start(new Do("Jace, the Mind Sculptor"));
        var walker = Enter(game, "Jace, the Mind Sculptor");
        var it = Play(game, "Vivien's Talent", "{1}{G}{G}");
        Assert.Equal((walker, 3), (Wearer(game, it), Counters(game, walker, "loyalty")));
        foreach (var name in library.Split('|').Reverse())
            Top(game, name == "Test Bear" ? Bear : Named(name));
        Wants(game, "Opt|Test Bear|Forest");
        Pay(game, walker, text: "top four");
        Assert.Equal((found, 4), (Hand(game), Counters(game, walker, "loyalty")));
        if (found == 1)
            Assert.True(game.State.Object(game.P0().Hand[0]).Card.Name is "Test Bear" or "Forest");
        else
            Assert.Equal("Test Bear", game.State.Object(game.P0().Library[0]).Card.Name);
        Assert.Empty(Abilities(game, walker));
    }

    [Fact]
    public void Viviens_Talent_adds_loyalty_for_each_nontoken_creature_of_yours()
    {
        var game = Start();
        var walker = Enter(game, "Jace, the Mind Sculptor");
        Wear(game, "Vivien's Talent", walker);
        Cast(game, Bear);
        Assert.Equal(4, Counters(game, walker, "loyalty"));
        Cast(game, "Raise the Alarm");
        Flash(game);
        Assert.Equal(4, Counters(game, walker, "loyalty"));
    }

    [Theory]
    [InlineData("Swamp", null, "3/3", "4/5", "4/5")]
    [InlineData(null, "Swamp", "2/2", "3/4", "5/6")]
    public void Sedge_Sliver_strengthens_each_Sliver_whose_controller_has_a_Swamp(string mine, string theirs, string size, string other, string foes)
    {
        var game = Start(new Do("Other"));
        var (sliver, foe) = (Mine(game, type: "Sliver", name: "Other"), Foe(game, type: "Sliver"));
        var it = Play(game, "Sedge Sliver", "{2}{R}");
        if (mine is not null) Tap(game, Put(game, mine));
        if (theirs is not null) Put(game, theirs, P1);
        Assert.Equal((size, other, foes), (PT(game, it), PT(game, sliver), PT(game, foe)));
        Pay(game, sliver, "{B}");
        Kill(game, "Other");
        Assert.Equal((Zone.Battlefield, true), (In(game, sliver), Tapped(game, sliver)));
    }

    [Fact]
    public void Urban_Burgeoning_untaps_the_land_in_the_other_players_untap_step()
    {
        var game = Start(new Do("Forest"));
        var (land, other) = (Put(game, "Forest"), Put(game, "Plains"));
        Tap(game, land); Tap(game, other);
        Play(game, "Urban Burgeoning", "{G}");
        Untaps(game, P1);
        Assert.Equal((false, true), (Tapped(game, land), Tapped(game, other)));
        Tap(game, land);
        Untaps(game, P0);
        Assert.False(Tapped(game, land));
        var theirs = Put(game, "Plains", P1);
        Wear(game, "Urban Burgeoning", theirs);
        Tap(game, theirs);
        Untaps(game, P0);
        Assert.False(Tapped(game, theirs));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Instill_Furor_costs_a_creature_that_didnt_attack_in_its_controllers_turn(bool attacks, Zone after)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Instill Furor", "{1}{R}");
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Next(game, P1);
        if (attacks)
            Fight(game, [foe]);
        Begin(game, Step.End, P1);
        Assert.Equal(after, In(game, foe));
    }

    [Fact]
    public void Sticky_Fingers_steals_Treasure_and_draws_when_the_thief_dies()
    {
        var (game, mine, foe, it) = Enchant("Sticky Fingers", "{R}");
        Assert.True(Has(game, mine, "Menace"));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((17, "Treasure", 0), (Life(game, P1), Tokens(game).Single().Card.Name, Hand(game)));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Single(Tokens(game));
        Dies(game, mine);
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Cathar's Call", "{2}{W}", Step.End)]
    [InlineData("Commander's Authority", "{4}{W}", Step.Upkeep)]
    public void Cathars_Call_and_Commanders_Authority_bring_Humans_to_the_creatures_controller(string card, string mana, Step step)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, card, mana);
        Assert.Equal(card == "Cathar's Call", Has(game, foe, "Vigilance"));
        Begin(game, step);
        Assert.Empty(Tokens(game).Concat(Tokens(game, P1)));
        Next(game, P1, step);
        Assert.Equal(("1/1 White Creature Human", ""), (Made(game, P1), Made(game)));
    }

    [Fact]
    public void Thorncaster_Sliver_has_each_attacking_Sliver_ping()
    {
        var game = Start(new Do("P1"));
        var (other, bear) = (Mine(game, 0, 4, type: "Sliver"), Mine(game, 0, 4));
        var it = Play(game, "Thorncaster Sliver", "{4}{R}");
        Combat(game, Step.BeginCombat, [other, it, bear]);
        Combat(game, Step.DeclareAttackers, [other, it, bear]);
        Assert.Equal(18, Life(game, P1));
        var foe = Foe(game, type: "Sliver");
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.True(Attacks(game, foe));
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Black_Mages_Rod_comes_with_a_Hero_and_pings_for_noncreature_spells()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Black Mage's Rod", "{1}{B}");
        var hero = Tokens(game).Single().Id;
        Assert.Equal((hero, "2/1 Colorless Creature Hero Wizard"), (Wearer(game, it), Looks(game, hero)));
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal(20, Life(game, P1));
        var stone = Cast(game, "Millstone", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((19, Zone.Stack), (Life(game, P1), In(game, stone)));
        Settle(game);
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == hero);
        var mine = Mine(game);
        Pay(game, it, "{3}", "equip");
        Assert.Equal(("4/4 Green Creature Bear Wizard", "1/1 Colorless Creature Hero"), (Looks(game, mine), Looks(game, hero)));
    }

    [Fact]
    public void White_Mages_Staff_comes_with_a_Hero_and_heals_as_it_attacks()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "White Mage's Staff", "{1}{W}");
        var hero = Tokens(game).Single().Id;
        Assert.Equal((hero, "2/2 Colorless Creature Cleric Hero"), (Wearer(game, it), Looks(game, hero)));
        var mine = Mine(game);
        Combat(game, Step.BeginCombat, [hero, mine]);
        Combat(game, Step.DeclareAttackers, [hero, mine]);
        Assert.Equal(21, Life(game));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Pay(game, it, "{3}", "equip");
        Assert.Equal(("4/5 Green Creature Bear Cleric", "1/1"), (Looks(game, mine), PT(game, hero)));
    }

    [Fact]
    public void Plague_Sliver_has_each_Sliver_hurt_its_controller()
    {
        var game = Start();
        Mine(game, type: "Sliver"); Mine(game); Foe(game, type: "Sliver");
        Play(game, "Plague Sliver", "{2}{B}{B}");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((18, 20), (Life(game), Life(game, P1)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((18, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Spiteful_Sliver_passes_all_the_damage_on_even_dying()
    {
        var game = Start(new Do("P1"));
        var (other, theirs) = (Mine(game, 0, 3, type: "Sliver"), Foe(game, 0, 9, type: "Sliver"));
        var it = Play(game, "Spiteful Sliver", "{2}{R}");
        var (big, small) = (Foe(game, 4, 5, name: "Big"), Foe(game, 1, 1, name: "Small"));
        Fight(game, [other], (big, other), (small, other));
        Assert.Equal((15, Zone.Graveyard), (Life(game, P1), In(game, other)));
        Assert.Equal(1, game.Log.OfType<DamageDealt>().Count(x => x.Target == TargetRef.Of(P1)));
        Hit(game, big, theirs, 1);
        Hit(game, big, it, 7);
        Assert.Equal((8, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Harmonic_Sliver_has_each_Sliver_that_enters_destroy_an_artifact_or_enchantment()
    {
        var game = Start(new Do("Millstone"), new Do("Sol Ring"));
        var (stone, ring) = (Put(game, "Millstone", P1), Put(game, "Sol Ring"));
        Tap(game, ring);
        Play(game, "Harmonic Sliver", "{1}{G}{W}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, stone), In(game, ring)));
        Flash(game);
        Assert.Equal(Zone.Battlefield, In(game, ring));
        Flash(game, "Sliver");
        Assert.Equal(Zone.Graveyard, In(game, ring));
    }

    [Fact]
    public void Doom_Weaver_draws_the_power_of_whichever_of_the_pair_dies()
    {
        var (game, it, mine, other, _) = Pair("Doom Weaver", "{4}{B}{B}");
        Assert.True(Has(game, it, "Reach"));
        Dies(game, other);
        Assert.Equal(0, Hand(game));
        Count(game, mine, "+1/+1", 1);
        Dies(game, mine);
        Assert.Equal(4, Hand(game));
        Dies(game, it);
        Assert.Equal(4, Hand(game));
    }

    [Fact]
    public void Doom_Weaver_draws_for_both_that_die_together()
    {
        var (game, it, mine, _, _) = Pair("Doom Weaver", "{4}{B}{B}");
        Cast(game, "Wrath of God");
        Assert.Equal((4, Zone.Graveyard, Zone.Graveyard), (Hand(game), In(game, it), In(game, mine)));
    }

    [Theory]
    [InlineData(true, "4/9", 1)]
    [InlineData(false, "3/8", 0)]
    public void Combat_Research_draws_and_wards_a_legend(bool legend, string size, int asked)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, legend ? Creature("Mine", 3, 8) with { Supertypes = ["Legendary"] } : Creature("Mine", 3, 8), P0);
        Play(game, "Combat Research", "{U}");
        Assert.Equal(size, PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal(1, Hand(game));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(1, Hand(game));
        Wants(game, "Mine", P1, yes: false);
        Cast(game, "Shock", P1);
        Assert.Equal(asked == 1 ? 0 : 2, Damage(game, mine));
        Wants(game, "Mine", P1);
        Cast(game, "Shock", P1);
        Assert.Equal(asked == 1 ? 2 : 4, Damage(game, mine));
    }

    [Fact]
    public void Tandem_Lookout_draws_for_any_damage_of_the_pair_to_an_opponent()
    {
        var (game, it, mine, other, foe) = Pair("Tandem Lookout", "{2}{U}");
        Fight(game, [mine, other]);
        Assert.Equal(1, Hand(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(2, Hand(game));
        Hit(game, it, P0, 1, combat: false);
        Hit(game, it, foe, 1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Dormant_Sliver_makes_defenders_and_each_entering_Sliver_draws_for_its_controller()
    {
        var game = Start();
        var foe = Foe(game, type: "Sliver");
        var it = Play(game, "Dormant Sliver", "{2}{G}{U}");
        Assert.Equal((1, 0, true, true), (Hand(game), Hand(game, P1), Has(game, it, "Defender"), Has(game, foe, "Defender")));
        Flash(game, "Sliver");
        Cast(game, Bear);
        Assert.Equal((1, 1, false), (Hand(game), Hand(game, P1), Attacks(game, it)));
    }

    [Fact]
    public void Taunting_Sliver_goads_for_each_Sliver_of_yours_that_enters()
    {
        var game = Start(new Do("Foe"));
        var (foe, idle) = (Foe(game, 1, 5), Foe(game, 1, 5, name: "Idle"));
        Play(game, "Taunting Sliver", "{3}{U}");
        Next(game, P1);
        Fight(game, []);
        Assert.Equal((true, false, 19), (Tapped(game, foe), Tapped(game, idle), Life(game)));
        Untaps(game, P0);
        Wants(game, "Idle");
        Begin(game, Step.Main1);
        Cast(game, Creature("Other", type: "Sliver"));
        Untaps(game, P1);
        Fight(game, []);
        Assert.Equal((false, true, 18), (Tapped(game, foe), Tapped(game, idle), Life(game)));
    }

    [Theory]
    [InlineData(true, 13)]
    [InlineData(false, 14)]
    public void Idolized_grows_what_attacks_alone_by_your_nonland_permanents(bool alone, int life)
    {
        var (game, mine, _, _) = Enchant("Idolized", "{1}{W}");
        var other = Mine(game, name: "Other");
        Put(game, "Plains"); Put(game, "Millstone");
        ObjectId[] raid = alone ? [mine] : [mine, other];
        Fight(game, raid);
        Assert.Equal((life, alone ? "7/8" : "3/4"), (Life(game, P1), PT(game, mine)));
    }

    [Fact]
    public void Unquenchable_Fury_burns_for_the_defenders_hand_and_returns()
    {
        var (game, mine, _, it) = Enchant("Unquenchable Fury", "{2}{R}");
        Hold(game, "Shock"); Hold(game, "Shock", P1); Hold(game, "Shock", P1);
        Assert.True(Attacks(game, mine));
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
        Dies(game, mine);
        Assert.Contains(it, game.P0().Hand);
    }

    [Fact]
    public void Field_Tested_Frying_Pan_brings_dinner_and_a_Halfling_who_grows_by_life_gained()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Field-Tested Frying Pan", "{2}{W}");
        var (food, halfling) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Assert.Equal(("Food", "1/1 White Creature Halfling", halfling), (game.State.Object(food).Card.Name, Looks(game, halfling), Wearer(game, it)));
        Pay(game, food, "{2}{T}");
        Assert.Equal((23, "4/4"), (Life(game), PT(game, halfling)));
        Wants(game, "P1", P1);
        Cast(game, "Healing Salve", P1);
        Assert.Equal((23, "4/4"), (Life(game, P1), PT(game, halfling)));
        var mine = Mine(game);
        Pay(game, it, "{2}", "equip");
        Assert.Equal(mine, Wearer(game, it));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, halfling));
    }

    [Fact]
    public void Clawing_Torment_weakens_a_creature_and_drains_its_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Clawing Torment", "{B}");
        Assert.Equal("3/4", PT(game, foe));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Assert.Equal("", Blocks(game, [Mine(game)], (foe, game.Find("Mine").Id)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Clawing_Torment_only_drains_for_an_artifact()
    {
        var game = Start(new Do("Millstone"));
        var stone = Put(game, "Millstone", P1);
        var it = Play(game, "Clawing Torment", "{B}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal((stone, 19, Zone.Battlefield), (Wearer(game, it), Life(game, P1), In(game, stone)));
    }

    [Fact]
    public void Imperious_Mindbreaker_mills_by_the_toughness_of_the_pair()
    {
        var (game, it, mine, other, _) = Pair("Imperious Mindbreaker", "{1}{U}{U}");
        Count(game, mine, "+1/+1", 1);
        Combat(game, Step.BeginCombat, [it, mine, other]);
        Combat(game, Step.DeclareAttackers, [it, mine, other]);
        Assert.Equal((31, 40), (Library(game, P1), Library(game)));
    }

    [Theory]
    [InlineData("Shock", 1, true, 1)]
    [InlineData("Shock", 1, false, 0)]
    [InlineData("Shock", 0, true, 0)]
    [InlineData("Prodigal Sorcerer", 1, true, 0)]
    public void Opaline_Sliver_draws_when_an_opponents_spell_aims_at_a_Sliver(string by, int whose, bool yes, int drawn)
    {
        var game = Start();
        var other = Mine(game, 0, 9, type: "Sliver", name: "Other");
        Play(game, "Opaline Sliver", "{1}{W}{U}");
        Wants(game, "Other", yes: yes);
        Wants(game, "Other", P1);
        var who = new PlayerId(whose);
        if (by == "Shock")
            Cast(game, by, who);
        else
            Use(game, Put(game, by, who), by: who);
        Assert.Equal((drawn, by == "Shock" ? 2 : 1), (Hand(game), Damage(game, other)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Sixth_Sense_may_draw_for_combat_damage(bool yes, int drawn)
    {
        var (game, mine, _, _) = Enchant("Sixth Sense", "{G}");
        Wants(game, "", yes: yes);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [mine]);
        Assert.Equal((drawn, 17 - 1), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Constricting_Sliver_has_each_entering_Sliver_hold_a_creature_until_it_leaves()
    {
        var game = Start(new Do("Foe"));
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        var it = Play(game, "Constricting Sliver", "{5}{W}");
        Assert.Equal(Zone.Exile, In(game, foe));
        Wants(game, "Second");
        var other = Cast(game, Creature("Other", type: "Sliver"));
        Assert.Equal(Zone.Exile, In(game, second));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1, Zone.Exile), (In(game, foe), game.State.Object(foe).Controller, In(game, second)));
        Dies(game, other);
        Assert.Equal(Zone.Battlefield, In(game, second));
        Wants(game, "Foe", yes: false);
        Cast(game, "Constricting Sliver");
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Plains", "Tap", true)]
    [InlineData("Rock", "Untap", false)]
    public void Ghostly_Touch_taps_or_untaps_a_permanent_on_attack(string at, string says, bool tapped)
    {
        var (game, mine, _, _) = Enchant("Ghostly Touch", "{1}{U}");
        var target = Put(game, at == "Plains" ? Named("Plains") : Thing("Rock", "{1}", "Artifact"), P1);
        if (!tapped)
            Tap(game, target);
        Wants(game, at, says: says);
        Assert.True(Attacks(game, mine));
        Assert.Equal(tapped, Tapped(game, target));
    }

    [Fact]
    public void Retaliation_grows_a_creature_for_each_blocker()
    {
        var game = Start();
        var (mine, other, one, two, three) = (Mine(game), Mine(game, name: "Other"), Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game, name: "Three"));
        Play(game, "Retaliation", "{2}{G}");
        Blocks(game, [mine, other], (one, mine), (two, mine), (three, other));
        Assert.Equal(("5/6", "4/5", "4/5"), (PT(game, mine), PT(game, other), PT(game, one)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Nurturing_Presence_grows_a_creature_as_its_own_Spirit_enters()
    {
        var (game, mine, _, _) = Enchant("Nurturing Presence", "{1}{W}");
        Assert.Equal(("1/1 White Creature Spirit Flying", "4/5"), (Made(game), PT(game, mine)));
        Flash(game);
        Assert.Equal("4/5", PT(game, mine));
        Cast(game, Bear);
        Assert.Equal("5/6", PT(game, mine));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Veterans_Armaments_count_attackers_and_go_to_Soldiers()
    {
        var game = Start();
        var it = Play(game, "Veteran's Armaments", "{2}");
        var (one, two) = (Mine(game, name: "One"), Mine(game, name: "Two"));
        Settle(game);
        Assert.Null(Wearer(game, it));
        var soldier = Flash(game, "Soldier", "Mine");
        Assert.Equal(soldier, Wearer(game, it));
        Blocks(game, [one, two], (soldier, one));
        Assert.Equal("3/3", PT(game, soldier));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Wants(game, "One");
        Pay(game, it, "{2}", "equip");
        game.Emit(new Untapped(one)); game.Emit(new Untapped(two));
        Combat(game, Step.BeginCombat, [one, two]);
        Combat(game, Step.DeclareAttackers, [one, two]);
        Assert.Equal(("5/6", "3/4"), (PT(game, one), PT(game, two)));
        Wants(game, "", yes: false);
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Cast(game, Creature("Mine", 1, 1, "Soldier"));
        Assert.Equal(one, Wearer(game, it));
    }

    [Fact]
    public void Tempered_Sliver_grows_your_Slivers_that_hit_a_player()
    {
        var game = Start();
        var (other, bear, foe) = (Mine(game, type: "Sliver"), Mine(game), Foe(game, type: "Sliver"));
        var it = Play(game, "Tempered Sliver", "{2}{G}");
        Hit(game, it, P1, 1, combat: false);
        Hit(game, foe, P0, 1);
        Fight(game, [other, bear, it], (foe, it));
        Assert.Equal((1, 0, 0), (Counters(game, other), Counters(game, bear), Counters(game, foe)));
    }

    [Fact]
    public void Eternal_Thirst_drinks_life_and_grows_as_their_creatures_die()
    {
        var (game, mine, foe, _) = Enchant("Eternal Thirst", "{1}{B}");
        Fight(game, [mine]);
        Assert.Equal(23, Life(game));
        Dies(game, Mine(game, name: "Other"));
        Assert.Equal(0, Counters(game, mine));
        Dies(game, foe);
        Assert.Equal(1, Counters(game, mine));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Vampiric_Sliver_grows_the_Sliver_whose_victim_dies(bool hit, int counters)
    {
        var game = Start();
        var (other, theirs, foe) = (Mine(game, type: "Sliver"), Foe(game, type: "Sliver", name: "Theirs"), Foe(game));
        var it = Play(game, "Vampiric Sliver", "{3}{B}");
        if (hit)
        {
            Hit(game, other, foe, 1);
            Hit(game, theirs, foe, 1);
        }
        Dies(game, foe);
        Assert.Equal((counters, counters, 0), (Counters(game, other), Counters(game, theirs), Counters(game, it)));
    }

    [Fact]
    public void Vampiric_Sliver_remembers_no_damage_of_another_turn()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Enter(game, "Vampiric Sliver");
        Hit(game, it, foe, 1);
        Next(game, P1);
        Dies(game, foe);
        Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Fungus_Sliver_grows_Slivers_that_survive_damage()
    {
        var game = Start();
        var (other, bear) = (Mine(game, 0, 9, type: "Sliver"), Mine(game));
        var it = Play(game, "Fungus Sliver", "{3}{G}");
        var (one, two) = (Foe(game, 1, 1, name: "One"), Foe(game, 1, 1, type: "Sliver", name: "Two"));
        Fight(game, [other], (one, other), (two, other));
        Hit(game, one, bear, 1);
        Hit(game, one, two, 1);
        Assert.Equal((1, 0, Zone.Graveyard), (Counters(game, other), Counters(game, bear), In(game, two)));
        Hit(game, one, it, 1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Thundering_Mightmare_grows_the_pair_for_each_of_their_spells()
    {
        var (game, it, mine, other, _) = Pair("Thundering Mightmare", "{4}{G}");
        Cast(game, "Opt");
        Assert.Equal(0, Counters(game, mine));
        Cast(game, "Opt", P1);
        Assert.Equal((1, 1, 0), (Counters(game, mine), Counters(game, it), Counters(game, other)));
    }
}
