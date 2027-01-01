using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 060: triggers that deal damage, by amount, by source and by whom they hit, and tokens made for damage dealt.</summary>
public sealed class Parcel060Tests : CardPlay
{
    const int FaceDown = -3, Escape = -16;

    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), the last one from then on, and shares out what is divided.</summary>
    sealed class Picks(string wants, int[] shares, int? number, bool yes, string says) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));
        readonly Queue<int> _shares = new(shares);

        public Do Rest { get; } = new(wants.Split(';')[^1], number: number, says: says, yes: yes, few: true);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets when _wants.Count > 0 => new Do(_wants.Dequeue(), few: true).Decide(state, decision),
            ChooseNumber divided when divided.Prompt.StartsWith("Divide") && _shares.Count > 0 => new(Number: _shares.Dequeue()),
            _ => Rest.Decide(state, decision),
        };
    }

    static Game Open(string wants = "P1", int[] shares = null, int? number = null, bool yes = true, Do second = null, string says = null)
    {
        var picks = new Picks(wants, shares ?? [], number, yes, says);
        second ??= new Do(few: true);
        var game = Start(picks, second);
        _agents.AddOrUpdate(game, [picks.Rest, second]);
        return game;
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 9, string keywords = "", string type = "Bear", string cost = "{1}{G}") =>
        Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 9, string keywords = "", string type = "Bear", string cost = "{1}{G}") =>
        Put(game, Body(name, power, toughness, keywords, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 9, string keywords = "", string type = "Bear", string cost = "{1}{G}") =>
        Put(game, Body(name, power, toughness, keywords, type, cost), P1);

    static CardDefinition Plain(string name, string cost, params string[] types) => Thing(name, cost, types) with { Power = null, Toughness = null };

    static CardDefinition Legend(string name, int power = 2, int toughness = 9, string keywords = "") => Body(name, power, toughness, keywords) with { Supertypes = ["Legendary"] };

    static ObjectId Oko(Game game, PlayerId? of = null) => Enter(game, "Oko, Thief of Crowns", of ?? P1);

    static ObjectId Hold(Game game, string name, PlayerId? who = null) => Put(game, name, who, Zone.Hand);

    /// <summary>Lands that pay for nothing, being tapped.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null)
    {
        var lands = Enumerable.Range(0, count).Select(_ => Put(game, name, of)).ToArray();
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static ObjectId[] Bury(Game game, int count) => [.. Enumerable.Range(0, count).Select(i => Put(game, Creature("Dead" + i), P0, Zone.Graveyard))];

    /// <summary>The damage on each creature, the loyalty of a planeswalker, or where it is if not on the battlefield.</summary>
    static string Hurt(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x =>
        In(game, x) != Zone.Battlefield ? In(game, x).ToString() : game.State.Object(x).Card.Types.Contains("Planeswalker") ? "L" + Counters(game, x, "loyalty") : game.State.Object(x).Damage.ToString()));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)));

    static void Leaves(Game game, ObjectId id, Zone to)
    {
        game.MoveToZone(id, to);
        Settle(game);
    }

    static ObjectId Returns(Game game, ObjectId id, PlayerId? to = null)
    {
        game.MoveToZone(id, Zone.Battlefield, to);
        Settle(game);
        return id;
    }

    static CastSpell Way(Game game, ObjectId card, string mana, int alternative = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative == alternative);
    }

    /// <summary>Casts a card from where it lies for exactly this mana.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, int alternative = -1, PlayerId? by = null, bool settle = true)
    {
        var way = Way(game, card, mana, alternative, by);
        Assert.True(way is not null, "not castable");
        game.Take(way, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(by ?? P0));
        return card;
    }

    static ObjectId Spend(Game game, string name, string mana, int alternative = -1, PlayerId? by = null, bool settle = true) => Spend(game, Hold(game, name, by), mana, alternative, by, settle);

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static void TurnUp(Game game, ObjectId card, string mana = "")
    {
        foreach (var less in TooLittle(mana))
            Assert.False(CanTurnUp(game, card, less));
        Assert.True(CanTurnUp(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
    }

    /// <summary>The next turn, its untap step carried out; then the steps named, or the main phase.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        foreach (var step in steps.Length == 0 ? [Step.Main1] : steps)
            Combat(game, step, []);
    }

    static void Equip(Game game, ObjectId equipment, string mana, ObjectId to, string text = "equip")
    {
        Pay(game, equipment, mana, text);
        Assert.Equal(to, game.State.Object(equipment).AttachedTo);
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by);
        game.Emit(new Attached(id, on));
        Settle(game);
        return id;
    }

    /// <summary>Attackers declared by the engine, and what triggers then.</summary>
    static void Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "doesn't attack"));
    }

    /// <summary>Attackers and blockers declared by the engine, and what triggers then, without the damage.</summary>
    static void Blocked(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Declare(game, attackers);
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        Assert.All(blocks, x => Assert.True(game.State.Object(x.Blocker).Zone != Zone.Battlefield || game.State.Object(x.Blocker).Blocks(x.Attacker), "doesn't block"));
    }

    static void AttackThing(Game game, ObjectId attacker, ObjectId thing)
    {
        var player = game.State.Object(attacker).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(thing))));
        Settle(game);
    }

    // ---- Tokens for damage, for X and on a creature ----

    [Theory]
    [InlineData("attacks", "20:14", 6)]
    [InlineData("is blocked", "20:20", 6)]
    [InlineData("burns", "20:19", 1)]
    [InlineData("is idle", "20:20", 0)]
    public void Olivias_Attendants_makes_blood_for_any_damage_it_deals(string what, string lives, int blood)
    {
        var game = Open();
        var it = Play(game, "Olivia's Attendants", "{4}{R}{R}");
        var (foe, other) = (Foe(game, toughness: 20), Foe(game, "Other", toughness: 20));
        Assert.True(Has(game, it, "Menace"));
        if (what == "burns")
            Pay(game, it, "{2}{R}", "1 damage");
        else if (what == "is idle")
            Hit(game, foe, it, 2);
        else
            Fight(game, [it], what == "attacks" ? [(foe, it)] : [(foe, it), (other, it)]);
        Assert.Equal((lives, blood), (Lives(game), On(game, "Blood")));
        if (blood == 0) return;
        var held = Hold(game, "Opt");
        Assert.Equal("Colorless Artifact Blood", Looks(game, Tokens(game)[0].Id));
        Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Assert.Equal((blood - 1, Zone.Graveyard, 1), (On(game, "Blood"), In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData("{2}{R}", 0, false, 2)]
    [InlineData("{3}{R}", 1, false, 3)]
    [InlineData("{3}{R}", 1, true, 0)]
    public void Prosperous_Bandit_brings_its_offspring_and_makes_treasure(string mana, int copies, bool blocked, int treasure)
    {
        var game = Open();
        var it = Spend(game, "Prosperous Bandit", mana);
        ObjectId[] band = [it, .. Tokens(game).Select(x => x.Id)];
        Assert.Equal((copies + 1, copies == 1 ? "1/1 Red Creature Raccoon Rogue" : ""), (band.Length, Made(game)));
        Assert.All(band, x => Assert.True(Has(game, x, "FirstStrike")));
        Fight(game, band, blocked ? [(Foe(game), band[0]), (Foe(game), band[1])] : []);
        Assert.Equal(treasure, On(game, "Treasure"));
        Assert.All(Tokens(game).Where(x => x.Card.Name == "Treasure"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Shroofus_Sproutsire_makes_saprolings_for_combat_damage_of_your_saprolings()
    {
        var game = Open();
        var it = Play(game, "Shroofus Sproutsire", "{2}{G}");
        Assert.True(Has(game, it, "Trample"));
        var (big, bear, theirs) = (Mine(game, "Big", 3, type: "Saproling"), Mine(game), Foe(game, type: "Saproling"));
        Hit(game, big, P1, 3, combat: false);
        Hit(game, theirs, P0, 2);
        Assert.Equal("", Made(game));
        Fight(game, [it, big, bear]);
        Assert.Equal((4, "1/1 Green Creature Saproling", "18:11"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), Lives(game)));
    }

    [Fact]
    public void Valors_Flagship_is_crewed_and_flies()
    {
        var game = Open("Mine");
        var it = Play(game, "Valor's Flagship", "{4}{W}{W}{W}");
        Assert.Equal("White Artifact Vehicle", Looks(game, it));
        var small = Mine(game, "Small", 2);
        Assert.False(Offered(game, it, text: "crew"));
        Mine(game, power: 1);
        Pay(game, it, "", "crew");
        Assert.True(Tapped(game, small) && Has(game, it, "Flying") && Has(game, it, "FirstStrike"));
        Fight(game, [it], (Foe(game), it));
        Assert.Equal("27:13", Lives(game));
    }

    [Theory]
    [InlineData("{5}{W}", 3)]
    [InlineData("{2}{W}", 0)]
    public void Valors_Flagship_cycled_makes_X_pilots(string mana, int pilots)
    {
        var game = Open();
        var it = Hold(game, "Valor's Flagship");
        Assert.False(Offered(game, it, "{1}{W}"));
        Pay(game, it, mana, x: true);
        Assert.Equal((Zone.Graveyard, 1, pilots), (In(game, it), Hand(game), Tokens(game).Count));
        if (pilots == 0) return;
        Assert.Equal("1/1 Colorless Creature Pilot", Looks(game, Tokens(game)[0].Id));
        Pay(game, Put(game, "Valor's Flagship"), "", "crew");
        Assert.Equal(1, Tokens(game).Count(x => x.Tapped));
    }

    [Theory]
    [InlineData("{3}{R}{W}", 2)]
    [InlineData("{1}{R}{W}", 0)]
    public void Wildfire_Awakener_makes_X_elementals_that_burn_as_they_are_tapped(string mana, int made)
    {
        var game = Open("Foe|P1");
        Foe(game);
        var it = Spend(game, "Wildfire Awakener", mana);
        Assert.Equal((made, "3/2", 20), (Tokens(game).Count, PT(game, it), Life(game, P1)));
        if (made == 0) return;
        Assert.Equal("1/1 Red Creature Elemental", Looks(game, Tokens(game)[0].Id));
        game.Emit(new Tapped(Tokens(game)[0].Id));
        Settle(game);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Wildfire_Awakener_is_convoked()
    {
        var game = Open("One|Two", number: 1);
        ObjectId[] helpers = [Mine(game, "One"), Mine(game, "Two")];
        Spend(game, "Wildfire Awakener", "{R}{W}");
        Assert.Equal((1, true, true), (Tokens(game).Count, Tapped(game, helpers[0]), Tapped(game, helpers[1])));
    }

    [Theory]
    [InlineData("Foe|Mine", 2, "2/2", "3/3")]
    [InlineData("Foe|Mine", 4, "2/4", "2/4")]
    [InlineData("Foe", 2, "2/2", "2/2")]
    public void Protective_Parents_dying_make_a_young_hero(string wants, int toughness, string size, string after)
    {
        var game = Open(wants);
        var (mine, foe) = (Mine(game, toughness: toughness), Foe(game));
        var it = Play(game, "Protective Parents", "{2}{W}");
        Dies(game, it);
        Assert.Equal((wants == "Foe" ? "" : "Colorless Enchantment Aura Role", size), (Made(game), PT(game, mine)));
        Fight(game, [mine]);
        Assert.Equal((after, "2/9"), (PT(game, mine), PT(game, foe)));
    }

    [Fact]
    public void Protective_Parents_replace_another_role_of_yours_on_it()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        Dies(game, Put(game, "Protective Parents"));
        var first = Assert.Single(Tokens(game)).Id;
        Dies(game, Put(game, "Protective Parents"));
        Assert.NotEqual(first, Assert.Single(Tokens(game)).Id);
        Assert.Equal(mine, game.State.Object(Tokens(game)[0].Id).AttachedTo);
    }

    [Theory]
    [InlineData("Instant", true, "Splashy Spellcaster|Foe|Mine", "3/10")]
    [InlineData("Sorcery", true, "Splashy Spellcaster|Foe|Mine", "3/10")]
    [InlineData("Creature", true, "Mine", "2/9")]
    [InlineData("Instant", false, "Mine", "2/9")]
    [InlineData("Instant", true, "", "2/9")]
    public void Splashy_Spellcaster_makes_another_creature_a_sorcerer(string type, bool yours, string wants, string size)
    {
        var game = Open(wants);
        var it = Play(game, "Splashy Spellcaster", "{3}{U}");
        var mine = Mine(game);
        Foe(game);
        Cast(game, Thing("Idea", "{U}", type), yours ? P0 : P1);
        Assert.Equal((size, "2/4"), (PT(game, mine), PT(game, it)));
        Fight(game, [mine]);
        Assert.Equal((size == "3/10" ? 1 : 0, size == "3/10" ? 1 : 0), (game.Log.OfType<Scryed>().Count(), Tokens(game).Count(x => x.Card.Subtypes.Contains("Role"))));
    }

    // ---- Damage divided ----

    [Theory]
    [InlineData("Foe|P1", "4", "20:18", 4)]
    [InlineData("P1", "0", "20:14")]
    public void Orca_grows_by_deaths_and_dying_divides_its_power(string wants, string hurt, string lives, params int[] shares)
    {
        var game = Open(wants, shares);
        var it = Play(game, "Orca, Siege Demon", "{5}{B}{R}");
        Assert.True(Has(game, it, "Trample"));
        var foe = Foe(game);
        Dies(game, Foe(game, "Other"));
        Assert.Equal("6/6", PT(game, it));
        Dies(game, it);
        Assert.Equal((hurt, lives), (Hurt(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(false, "4,0,L3")]
    [InlineData(true, "Hand,0,L3")]
    public void Dragonlord_Atarka_divides_five_among_their_creatures_and_planeswalkers(bool gone, string hurt)
    {
        var game = Open("P1|Mine|Foe|Oko, Thief of Crowns", [4]);
        var (foe, mine, oko) = (Foe(game), Mine(game), Oko(game));
        var it = Play(game, "Dragonlord Atarka", "{5}{R}{G}", settle: false);
        ResolveTop(game);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((hurt, "20:20"), (Hurt(game, foe, mine, oko), Lives(game)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
    }

    [Theory]
    [InlineData("Foe|Mine|P1", "1,2", "20:18", 1, 2)]
    [InlineData("P1", "0,0", "20:15")]
    public void Bogardan_Hellkite_comes_in_their_turn_and_divides_five(string wants, string hurt, string lives, params int[] shares)
    {
        var game = Open(wants, shares);
        var (foe, mine) = (Foe(game), Mine(game));
        Turn(game, P1, Step.Upkeep);
        var it = Play(game, "Bogardan Hellkite", "{6}{R}{R}");
        Assert.Equal((hurt, lives, true), (Hurt(game, foe, mine), Lives(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Inferno_Titan_divides_three_as_it_enters_and_as_it_attacks()
    {
        var game = Open("Foe|Other|Mine|P1;P1|Foe", [1]);
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        var it = Play(game, "Inferno Titan", "{4}{R}{R}");
        Assert.Equal(("1,1,1", "20:20"), (Hurt(game, foe, other, mine), Lives(game)));
        Pay(game, it, "{R}");
        Assert.Equal("7/6", PT(game, it));
        Declare(game, it);
        Assert.Equal(("3,1,1", "20:19"), (Hurt(game, foe, other, mine), Lives(game)));
    }

    [Theory]
    [InlineData("Gang of Devils", "{5}{R}", "Foe|Mine|P1", "1,1", "20:19")]
    [InlineData("Gang of Devils", "{5}{R}", "Foe|P1", "2,0", "20:19", 2)]
    [InlineData("Gang of Devils", "{5}{R}", "Foe|Other|Mine|P1", "1,1", "20:20")]
    [InlineData("Gandalf, Spark Starter", "{4}{R}{R}", "Foe|Mine|P1", "1,1", "20:19")]
    [InlineData("Gandalf, Spark Starter", "{4}{R}{R}", "P1", "0,0", "20:17")]
    [InlineData("Gandalf, Spark Starter", "{4}{R}{R}", "Foe|P1", "2,0", "20:19", 2)]
    public void Gang_of_Devils_dying_and_Gandalf_entering_divide_three_damage(string card, string mana, string wants, string hurt, string lives, params int[] shares)
    {
        var game = Open(wants, shares);
        var (foe, mine) = (Foe(game), Mine(game));
        Foe(game, "Other");
        var it = Play(game, card, mana);
        if (card == "Gang of Devils")
        {
            Assert.Equal(("0,0", "20:20"), (Hurt(game, foe, mine), Lives(game)));
            Dies(game, it);
        }
        else
            Assert.True(Has(game, it, "Reach"));
        Assert.Equal((hurt, lives), (Hurt(game, foe, mine), Lives(game)));
    }

    [Fact]
    public void Skirk_Volcanist_turned_up_for_two_Mountains_divides_three_among_creatures()
    {
        var game = Open("P1|Foe|Mine", [2]);
        var (foe, mine, forest) = (Foe(game), Mine(game), Lands(game, 1)[0]);
        var first = Lands(game, 1, "Mountain")[0];
        var it = Spend(game, "Skirk Volcanist", "{3}", FaceDown);
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Assert.False(CanTurnUp(game, it, ""));
        var second = Lands(game, 1, "Mountain")[0];
        TurnUp(game, it);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "2,1", "20:20", "3/1"), (Zones(game, first, second, forest), Hurt(game, foe, mine), Lives(game), PT(game, it)));
        Play(game, "Skirk Volcanist", "{3}{R}");
        Assert.Equal("2,1", Hurt(game, foe, mine));
    }

    // ---- Damage equal to a power or a mana value ----

    [Theory]
    [InlineData("{3}{U}", false, 4)]
    [InlineData("{X}{U}", false, 3)]
    [InlineData("{3}{U}", true, 0)]
    public void Kaervek_burns_for_the_mana_value_of_their_spell_before_it_resolves(string cost, bool yours, int damage)
    {
        var game = Open("Foe", second: new Do(number: 2));
        Play(game, "Kaervek the Merciless", "{5}{B}{R}");
        var foe = Foe(game);
        var spell = Cast(game, Plain("Idea", cost, "Instant"), yours ? P0 : P1, settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(yours ? 1 : 2, game.State.Stack.Count);
        if (!yours) ResolveTop(game);
        Assert.Equal((damage.ToString(), Zone.Stack), (Hurt(game, foe), In(game, spell)));
    }

    [Theory]
    [InlineData("player", "23:17", "L4")]
    [InlineData("planeswalker", "23:20", "L1")]
    public void Mage_Slayer_has_the_attacker_strike_whom_it_attacks_at_once(string whom, string lives, string loyalty)
    {
        var game = Open("Foe|Mine");
        var oko = Oko(game);
        Foe(game);
        var it = Play(game, "Mage Slayer", "{1}{R}{G}");
        var mine = Mine(game, power: 3, keywords: "Lifelink");
        Equip(game, it, "{3}", mine);
        if (whom == "player")
            Declare(game, mine);
        else
            AttackThing(game, mine, oko);
        Assert.Equal((lives, loyalty), (Lives(game), Hurt(game, oko)));
    }

    [Fact]
    public void Feral_Encounter_lends_a_creature_card_and_has_mine_strike_in_the_next_combat()
    {
        var game = Open("Top3|Mine|Foe");
        var (mine, foe) = (Mine(game, power: 4), Foe(game));
        var cards = Enumerable.Range(1, 6).Reverse().Select(x => Top(game, x is 2 ? Plain("Top2", "{G}", "Instant") : Body("Top" + x, cost: "{G}"))).Reverse().ToArray();
        Play(game, "Feral Encounter", "{G}{G}");
        Assert.Equal((Zone.Exile, cards[5], "0"), (In(game, cards[2]), game.P0().Library[0], Hurt(game, foe)));
        Assert.All(cards[..2], x => Assert.Contains(x, game.P0().Library.TakeLast(4)));
        Assert.Null(Way(game, cards[2], ""));
        Spend(game, cards[2], "{G}");
        Assert.Equal(Zone.Battlefield, In(game, cards[2]));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("2", "0"), (Hurt(game, foe), Hurt(game, mine)));
        Begin(game, Step.BeginCombat);
        Assert.Equal("2", Hurt(game, foe));
    }

    [Fact]
    public void Feral_Encounter_is_over_with_its_turn()
    {
        var game = Open("Top|Mine|Foe");
        var (_, foe) = (Mine(game, power: 4), Foe(game));
        var top = Top(game, Body("Top", cost: "{G}"));
        Play(game, "Feral Encounter", "{G}{G}");
        Turn(game, P1, Step.BeginCombat);
        Turn(game, P0, Step.BeginCombat, Step.Main2);
        Assert.Equal(("0", null), (Hurt(game, foe), Way(game, top, "{G}")));
    }

    [Theory]
    [InlineData("Elf", "{2}")]
    [InlineData("Bear", "{5}")]
    public void Lothlorien_Blade_has_the_attacker_strike_a_creature_of_the_defender(string type, string mana)
    {
        var game = Open("Mine|P1|Foe");
        var (mine, foe) = (Mine(game, power: 3, keywords: "Lifelink", type: type), Foe(game));
        var it = Play(game, "Lothlórien Blade", "{3}");
        Equip(game, it, mana, mine);
        Declare(game, mine);
        Assert.Equal(("0,3", "23:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(2)]
    public void Pain_for_All_strikes_another_target_and_hands_on_the_damage(int toughness)
    {
        var game = Open("Foe|Mine;Mine|Foe");
        var (mine, foe) = (Mine(game, power: 3, toughness: toughness, keywords: "Lifelink"), Foe(game));
        Play(game, "Pain for All", "{2}{R}");
        Assert.Equal(("0,3", "23:20"), (Hurt(game, mine, foe), Lives(game)));
        Hit(game, foe, mine, 4);
        Assert.Equal((toughness == 9 ? Zone.Battlefield : Zone.Graveyard, "27:16"), (In(game, mine), Lives(game)));
    }

    [Fact]
    public void Pain_for_All_has_a_creature_killed_in_response_strike_with_the_power_it_had()
    {
        var game = Open("Mine;Foe");
        var (mine, foe) = (Mine(game, power: 3, keywords: "Lifelink"), Foe(game));
        Play(game, "Pain for All", "{2}{R}", settle: false);
        ResolveTop(game);
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("3", "23:20"), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Stalking_Vengeance_has_your_dying_creatures_strike_a_player()
    {
        var game = Open("Foe|P1");
        var it = Play(game, "Stalking Vengeance", "{5}{R}{R}");
        Assert.True(Has(game, it, "Haste"));
        var (mine, foe) = (Mine(game, power: 3, keywords: "Lifelink"), Foe(game, power: 4));
        Dies(game, mine);
        Assert.Equal("23:17", Lives(game));
        Dies(game, Put(game, Body("Token", 2, keywords: "Lifelink") with { IsToken = true }, P0));
        Assert.Equal("25:15", Lives(game));
        var theirs = Put(game, Body("Stolen", 1, keywords: "Lifelink"), P1);
        game.Emit(new ControlChanged(theirs, P0));
        Dies(game, theirs);
        Assert.Equal("26:14", Lives(game));
        Dies(game, Foe(game, "Other"));
        Dies(game, it);
        Assert.Equal(("26:14", "0"), (Lives(game), Hurt(game, foe)));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Stalking_Vengeance_has_the_dead_creature_strike_as_it_last_was_wherever_its_card_goes(Zone after)
    {
        var game = Open("P1");
        Put(game, "Stalking Vengeance");
        var mine = Mine(game, power: 3, keywords: "Lifelink");
        game.MoveToZone(mine, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (after != Zone.Graveyard) game.MoveToZone(mine, after);
        Settle(game);
        Assert.Equal("23:17", Lives(game));
    }

    [Fact]
    public void Flayer_of_the_Hatebound_strikes_for_itself_as_it_comes_back()
    {
        var game = Open("P1");
        var it = Play(game, "Flayer of the Hatebound", "{5}{R}");
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "5/3", "20:15"), (In(game, it), PT(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, "20:15"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(0, Zone.Graveyard, 0, "23:17", 1)]
    [InlineData(0, Zone.Graveyard, 1, "20:20", 1)]
    [InlineData(1, Zone.Graveyard, 0, "20:20", 0)]
    [InlineData(0, Zone.Hand, 0, "20:20", 0)]
    public void Flayer_of_the_Hatebound_has_what_comes_from_your_graveyard_strike(int owner, Zone from, int controller, string lives, int strikes)
    {
        var game = Open("P1");
        Put(game, "Flayer of the Hatebound");
        var card = Put(game, Body("Risen", 3, keywords: "Lifelink"), new PlayerId(owner), from);
        Returns(game, card, new PlayerId(controller));
        // Under their control it is still the risen creature that strikes, and they who gain the life.
        Assert.Equal((lives, strikes), (Lives(game), game.Log.OfType<DamageDealt>().Count()));
    }

    [Fact]
    public void Warstorm_Surge_has_your_entering_creatures_strike()
    {
        var game = Open("Foe");
        Play(game, "Warstorm Surge", "{5}{R}");
        var foe = Foe(game);
        Settle(game);
        Assert.Equal("0", Hurt(game, foe));
        Cast(game, Body("New", 3, keywords: "Lifelink"));
        Assert.Equal(("3", "23:20"), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Pyrogoyf_counts_card_types_and_strikes_with_each_Lhurgoyf()
    {
        var game = Open("P1");
        foreach (var (card, of) in new[] { (Bear, P0), (Bear, P1), (Plain("Idea", "{U}", "Instant"), P1), (Thing("Golem", "{1}", "Artifact", "Creature"), P0) })
            Put(game, card, of, Zone.Graveyard);
        var it = Play(game, "Pyrogoyf", "{3}{R}");
        Assert.Equal(("3/4", "20:17"), (PT(game, it), Lives(game)));
        Cast(game, Body("Other", 2, type: "Lhurgoyf"));
        Assert.Equal("20:15", Lives(game));
        Cast(game, Bear);
        Put(game, Body("Theirs", 2, type: "Lhurgoyf"), P1);
        Settle(game);
        Assert.Equal("20:15", Lives(game));
    }

    [Theory]
    [InlineData(9, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Fiendlash_has_the_hurt_creature_strike_a_player(int toughness, Zone after)
    {
        var game = Open("Foe|Mine;Foe|P1");
        var (mine, foe) = (Mine(game, toughness: toughness, keywords: "Lifelink"), Foe(game));
        var it = Play(game, "Fiendlash", "{1}{R}");
        Equip(game, it, "{2}{R}", mine);
        Assert.Equal(($"4/{toughness}", true), (PT(game, mine), Has(game, mine, "Reach")));
        Hit(game, foe, mine, 1);
        Assert.Equal((after, "24:16"), (In(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Battlefield)]
    public void Champion_of_the_Path_beholds_an_Elemental_and_gives_it_back(Zone from)
    {
        var game = Open("Ember");
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Body("Spark", type: "Elemental"), P1);
        Assert.False(CanCast(game, Hold(game, "Champion of the Path")));
        var ember = Put(game, Body("Ember", type: "Elemental"), P0, from);
        var it = Play(game, "Champion of the Path", "{3}{R}");
        Assert.Equal((Zone.Exile, "7/3", "20:20"), (In(game, ember), PT(game, it), Lives(game)));
        Cast(game, Body("New", 3, keywords: "Lifelink", type: "Elemental"));
        Assert.Equal("23:17", Lives(game));
        Cast(game, Bear);
        Put(game, Body("Theirs", type: "Elemental"), P1);
        Settle(game);
        Assert.Equal("23:17", Lives(game));
        Leaves(game, it, Zone.Hand);
        Assert.Equal(Zone.Hand, In(game, ember));
    }

    [Fact]
    public void Pyrotechnic_Performer_strikes_for_each_creature_turned_face_up()
    {
        var game = Open("Foe");
        var foe = Foe(game);
        var it = Spend(game, "Pyrotechnic Performer", "{3}", FaceDown);
        Assert.Equal(("2/2 Colorless Creature", true), (Looks(game, it), Has(game, it, "Ward")));
        TurnUp(game, it, "{R}");
        Assert.Equal("20:17", Lives(game));
        var efreet = Spend(game, "Atarka Efreet", "{3}", FaceDown);
        TurnUp(game, efreet, "{2}{R}");
        Assert.Equal(("6/2", "20:11", "1"), (PT(game, efreet), Lives(game), Hurt(game, foe)));
        game.Emit(new TurnedFace(foe, FaceDown: true));
        game.Emit(new TurnedFace(foe, FaceDown: false));
        Settle(game);
        Assert.Equal("20:11", Lives(game));
        Play(game, "Pyrotechnic Performer", "{1}{R}");
        Assert.Equal("20:11", Lives(game));
    }

    [Fact]
    public void Rakdos_Joins_Up_returns_a_creature_bigger_and_burns_for_dying_legends()
    {
        var game = Open("Theirs|Idea|Dead");
        Put(game, Bear with { Name = "Theirs" }, P1, Zone.Graveyard);
        Put(game, Plain("Idea", "{U}", "Instant"), P0, Zone.Graveyard);
        var dead = Put(game, Legend("Dead", 2, 2, "Lifelink"), P0, Zone.Graveyard);
        Play(game, "Rakdos Joins Up", "{3}{B}{R}");
        Assert.Equal("4/4", PT(game, dead));
        Dies(game, Mine(game));
        Dies(game, Put(game, Legend("Foe"), P1));
        Assert.Equal("20:20", Lives(game));
        Dies(game, dead);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Dong_Zhou_turns_their_creature_on_them()
    {
        var game = Open("Mine|Foe");
        Mine(game, power: 5);
        Foe(game, power: 4);
        Play(game, "Dong Zhou, the Tyrant", "{4}{R}");
        Assert.Equal("20:16", Lives(game));
    }

    [Theory]
    [InlineData(0, "{3}{G}{G}", "0,0")]
    [InlineData(2, "{1}{G}{G}", "0,4")]
    public void Bartz_and_Boko_cost_less_for_Birds_which_strike_a_creature(int birds, string mana, string hurt)
    {
        var game = Open("Mine|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, Body("Crow", 5, type: "Bird"), P1);
        for (var i = 0; i < birds; i++) Mine(game, "Bird" + i, 1 + 2 * i, type: "Bird");
        Play(game, "Bartz and Boko", mana);
        Assert.Equal(hurt, Hurt(game, mine, foe));
    }

    [Theory]
    [InlineData(0, "0,1")]
    [InlineData(2, "0,3")]
    public void Goblin_Fireleaper_dying_strikes_with_the_power_it_had(int pumps, string hurt)
    {
        var game = Open("P1|Mine|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Goblin Fireleaper", "{1}{R}");
        for (var i = 0; i < pumps; i++) Pay(game, it, "{1}{R}");
        Assert.Equal($"{1 + pumps}/1", PT(game, it));
        Dies(game, it);
        Assert.Equal(hurt, Hurt(game, mine, foe));
    }

    [Fact]
    public void Chainweb_Aracnir_strikes_a_flier_and_escapes_bigger()
    {
        var game = Open("Walker|Lark|Dead0|Dead1|Dead2|Dead3|Wing");
        var (walker, lark, wing) = (Foe(game, "Walker"), Mine(game, "Lark", keywords: "Flying"), Foe(game, "Wing", keywords: "Flying"));
        var it = Play(game, "Chainweb Aracnir", "{G}");
        Assert.Equal(("0,0,1", "1/2", true), (Hurt(game, walker, lark, wing), PT(game, it), Has(game, it, "Reach")));
        Bury(game, 3);
        Dies(game, it);
        Assert.Null(Way(game, it, "{3}{G}{G}", Escape));
        Put(game, Creature("Dead3"), P0, Zone.Graveyard);
        Assert.Null(Way(game, it, "{2}{G}{G}", Escape));
        Spend(game, it, "{3}{G}{G}", Escape);
        Assert.Equal(("0,0,5", "4/5", 0), (Hurt(game, walker, lark, wing), PT(game, it), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("{R}{R}", "2/1", "2")]
    [InlineData("{2}{R}{R}", "3/2", "3")]
    [InlineData("{4}{R}{R}", "4/3", "4")]
    public void Flametongue_Yearling_grows_by_each_kick_and_strikes(string mana, string size, string hurt)
    {
        var game = Open("P1|Foe");
        var foe = Foe(game);
        var it = Spend(game, "Flametongue Yearling", mana);
        Assert.Equal((size, hurt), (PT(game, it), Hurt(game, foe)));
    }

    [Theory]
    [InlineData("Legolas, Master Archer", 0, 1, "0")]
    [InlineData("Foe", 0, 0, "1")]
    [InlineData("Mine", 0, 0, "0")]
    [InlineData("Foe", 1, 0, "0")]
    [InlineData("Legolas, Master Archer", 1, 0, "0")]
    public void Legolas_grows_by_your_spells_on_him_and_shoots_for_those_on_their_creatures(string target, int caster, int counters, string hurt)
    {
        var game = Open(target + ";Foe", second: new Do(target));
        var it = Play(game, "Legolas, Master Archer", "{1}{G}{G}");
        var (_, foe) = (Mine(game), Foe(game));
        Cast(game, "Giant Growth", new PlayerId(caster));
        Assert.Equal((counters, hurt, true), (Counters(game, it), Hurt(game, foe), Has(game, it, "Reach")));
    }

    [Fact]
    public void Legolas_may_shoot_no_one()
    {
        var game = Open("Foe;");
        Put(game, "Legolas, Master Archer");
        var foe = Foe(game);
        Cast(game, "Giant Growth");
        Assert.Equal(("0", "5/12"), (Hurt(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Meglonoth_strikes_the_controller_of_what_it_blocks()
    {
        var game = Open();
        var it = Play(game, "Meglonoth", "{3}{R}{G}{W}");
        Assert.True(Has(game, it, "Vigilance") && Has(game, it, "Trample"));
        var (foe, free) = (Foe(game, toughness: 20), Foe(game, "Free", toughness: 20));
        Blocked(game, [it], (foe, it));
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        Blocked(game, [foe, free], (it, foe));
        Assert.Equal("20:14", Lives(game));
    }

    [Theory]
    [InlineData("Flying", "player", "2")]
    [InlineData("Flying", "planeswalker", "2")]
    [InlineData("", "player", "0")]
    public void Palazzo_Archers_shoot_attackers_that_fly(string keywords, string whom, string hurt)
    {
        var game = Open();
        var it = Play(game, "Palazzo Archers", "{2}{G}");
        Assert.True(Has(game, it, "Reach"));
        var (oko, foe, idle, mine) = (Oko(game, P0), Foe(game, keywords: keywords), Foe(game, "Idle", keywords: "Flying"), Mine(game, keywords: "Flying"));
        Declare(game, mine);
        Turn(game, P1);
        if (whom == "player") Declare(game, foe); else AttackThing(game, foe, oko);
        Assert.Equal((hurt, "0,0"), (Hurt(game, foe), Hurt(game, idle, mine)));
    }

    [Fact]
    public void Gleeful_Arsonist_burns_who_casts_noncreature_spells_and_is_undying()
    {
        var game = Open();
        var it = Play(game, "Gleeful Arsonist", "{2}{R}");
        Cast(game, Plain("Idea", "{U}", "Instant"), P1);
        Assert.Equal("20:19", Lives(game));
        Cast(game, Plain("Idea", "{U}", "Instant"));
        Cast(game, Bear with { Keywords = ["Flash"] }, P1);
        Assert.Equal("20:19", Lives(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "2/3"), (In(game, it), PT(game, it)));
        Cast(game, Plain("Idea", "{U}", "Artifact") with { Keywords = ["Flash"] }, P1);
        Assert.Equal("20:17", Lives(game));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Foe", "20:15")]
    [InlineData("Mine", "17:20")]
    public void Creature_Bond_burns_for_the_toughness_of_the_dead_creature(string on, string lives)
    {
        var game = Open(on);
        var (mine, foe) = (Mine(game, toughness: 3), Foe(game, toughness: 5));
        Play(game, "Creature Bond", "{1}{U}");
        Assert.Equal("20:20", Lives(game));
        Dies(game, on == "Foe" ? foe : mine);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Jet_strikes_for_your_creatures_and_dying_strengthens_two()
    {
        var game = Open("Mine|Foe;Mine|Foe|Other");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        var held = Hold(game, "Jet, Freedom Fighter");
        Assert.Null(Way(game, held, "{2}{R}{W}{G}"));
        Spend(game, held, "{2}{R}{W}{R}");
        Assert.Equal(("0,3", "3/1"), (Hurt(game, mine, foe), PT(game, held)));
        Dies(game, held);
        Assert.Equal(("3/10", "3/10", "2/9"), (PT(game, mine), PT(game, foe), PT(game, other)));
    }

    [Theory]
    [InlineData("Foe", "2", "20:20")]
    [InlineData("P1", "0", "20:18")]
    public void Smaug_gathers_treasure_and_burns_for_it(string wants, string hurt, string lives)
    {
        var game = Open(wants);
        var it = Play(game, "Smaug the Magnificent", "{2}{R}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        var foe = Foe(game);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((1, 0), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Begin(game, Step.Upkeep);
        Declare(game, it);
        Assert.Equal((hurt, lives, 2), (Hurt(game, foe), Lives(game), On(game, "Treasure")));
    }

    [Fact]
    public void Honden_of_Infinite_Rage_burns_for_your_shrines()
    {
        var game = Open("Foe");
        Put(game, "Honden of Cleansing Fire", P1);
        Play(game, "Honden of Infinite Rage", "{2}{R}");
        var foe = Foe(game);
        Begin(game, Step.Upkeep);
        Assert.Equal("1", Hurt(game, foe));
        Put(game, "Honden of Seeing Winds");
        Begin(game, Step.Upkeep);
        Assert.Equal("3", Hurt(game, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("3", Hurt(game, foe));
    }

    [Fact]
    public void Thundercloud_Shaman_burns_all_but_Giants()
    {
        var game = Open();
        var (mine, giant, foe, theirs) = (Mine(game), Mine(game, "Giant", type: "Giant"), Foe(game), Foe(game, "Theirs", type: "Giant"));
        var it = Play(game, "Thundercloud Shaman", "{3}{R}{R}");
        Assert.Equal(("2,0,2,0,0", "20:20"), (Hurt(game, mine, giant, foe, theirs, it), Lives(game)));
    }

    [Fact]
    public void Dain_attacking_burns_for_your_Dwarves()
    {
        var game = Open();
        var it = Play(game, "Dáin of the Ancient Halls", "{3}{R}{W}");
        Assert.True(Has(game, it, "Vigilance") && Has(game, it, "Haste"));
        Mine(game, type: "Dwarf");
        Foe(game, type: "Dwarf");
        Declare(game, it);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Barret_Wallace_attacking_burns_for_equipped_creatures()
    {
        var game = Open();
        var it = Play(game, "Barret Wallace", "{3}{R}");
        Assert.True(Has(game, it, "Reach"));
        var (one, two, _) = (Mine(game), Mine(game), Mine(game));
        Wear(game, "Bonesplitter", one);
        Wear(game, "Bonesplitter", one);
        Wear(game, "Bonesplitter", two);
        Wear(game, "Bonesplitter", Foe(game), P1);
        Put(game, "Bonesplitter");
        Declare(game, it);
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("Ancient Runes", "{2}{R}", "Ornithopter", "Plains")]
    [InlineData("Primal Order", "{2}{G}{G}", "Ancient Tomb", "Plains")]
    public void Ancient_Runes_and_Primal_Order_burn_each_player_for_what_they_have(string card, string mana, string counted, string other)
    {
        var game = Open();
        foreach (var (name, count, of) in new[] { (counted, 1, P0), (counted, 3, P1), (other, 2, P0), (other, 1, P1) })
            Lands(game, count, name, of);
        Play(game, card, mana);
        Begin(game, Step.Upkeep);
        Assert.Equal("19:20", Lives(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Kratos_burns_each_player_for_creatures_that_stayed_home()
    {
        var game = Open();
        var it = Play(game, "Kratos, God of War", "{R}{R}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, "Other");
        Assert.Equal((true, true, true, false), (Has(game, it, "DoubleStrike"), Has(game, foe, "Haste"), Has(game, mine, "Haste"), Has(game, mine, "DoubleStrike")));
        Fight(game, [it]);
        Assert.Equal("20:16", Lives(game));
        Begin(game, Step.End);
        Assert.Equal("19:16", Lives(game));
        Turn(game, P1, Step.End);
        Assert.Equal("19:14", Lives(game));
    }

    [Fact]
    public void Magebane_Lizard_burns_by_the_noncreature_spells_cast_this_turn()
    {
        var game = Open();
        Cast(game, "Opt", P1);
        Play(game, "Magebane Lizard", "{1}{R}");
        Cast(game, Bear with { Keywords = ["Flash"] }, P1);
        Assert.Equal("20:20", Lives(game));
        Cast(game, "Opt", P1);
        Assert.Equal("20:18", Lives(game));
        Cast(game, "Opt");
        Assert.Equal("19:18", Lives(game));
        Turn(game, P1);
        Cast(game, "Opt", P1);
        Assert.Equal("19:17", Lives(game));
    }

    [Theory]
    [InlineData(false, "2,2,0")]
    [InlineData(true, "1,Hand,0")]
    public void Lightmine_Field_burns_attackers_by_their_number(bool gone, string hurt)
    {
        var game = Open();
        Play(game, "Lightmine Field", "{2}{W}{W}");
        var (one, two, idle) = (Mine(game), Mine(game, "Two"), Mine(game, "Idle"));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        ObjectId[] band = [one, two];
        game.Emit(new AttackersDeclared(P0, [.. band], band.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(two, Zone.Hand);
        Settle(game);
        Assert.Equal((hurt, "20:20"), (Hurt(game, one, two, idle), Lives(game)));
    }

    [Fact]
    public void Lightning_Reaver_charges_up_and_burns_at_your_end_step()
    {
        var game = Open();
        var it = Play(game, "Lightning Reaver", "{3}{B}{R}");
        Assert.True(Has(game, it, "Haste"));
        var foe = Foe(game);
        Begin(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Counters(game, it, "charge"));
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((2, "20:13"), (Counters(game, it, "charge"), Lives(game)));
        Begin(game, Step.End, P1);
        Assert.Equal("20:13", Lives(game));
        Begin(game, Step.End);
        Assert.Equal("20:11", Lives(game));
    }

    [Fact]
    public void Armageddon_Clock_ticks_and_burns_until_wound_back()
    {
        var game = Open();
        var it = Play(game, "Armageddon Clock", "{6}");
        Begin(game, Step.Upkeep);
        Begin(game, Step.Draw);
        Assert.Equal((1, "19:19"), (Counters(game, it, "doom"), Lives(game)));
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Draw, P1);
        Assert.Equal((1, "19:19"), (Counters(game, it, "doom"), Lives(game)));
        Begin(game, Step.Upkeep);
        Begin(game, Step.Draw);
        Assert.Equal((2, "17:17"), (Counters(game, it, "doom"), Lives(game)));
        Assert.False(Offered(game, it, "{4}"));
        Begin(game, Step.Upkeep, P1);
        Pay(game, it, "{4}", by: P1);
        Pay(game, it, "{4}");
        Assert.Equal(0, Counters(game, it, "doom"));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1, "2")]
    public void Thundering_Djinn_burns_for_the_cards_drawn(int divinations, string hurt)
    {
        var game = Open("Foe");
        var it = Play(game, "Thundering Djinn", "{3}{U}{R}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Divination");
        Turn(game, P1);
        Turn(game, P0);
        for (var i = 0; i < divinations; i++) Cast(game, "Divination");
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal((hurt, "20:20"), (Hurt(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(false, 0, "1")]
    [InlineData(false, 2, "3")]
    [InlineData(true, 2, "1")]
    public void Ember_Fist_Zubera_dying_burns_for_Zubera_dead_this_turn(bool later, int others, string hurt)
    {
        var game = Open("Foe");
        var foe = Foe(game);
        var it = Play(game, "Ember-Fist Zubera", "{1}{R}");
        for (var i = 0; i < others; i++) Dies(game, i == 0 ? Foe(game, "Other", type: "Zubera") : Mine(game, type: "Zubera"));
        Dies(game, Mine(game));
        if (later) Turn(game, P1);
        Assert.Equal("0", Hurt(game, foe));
        Dies(game, it);
        Assert.Equal(hurt, Hurt(game, foe));
    }

    [Fact]
    public void Stormbreath_Dragon_becomes_monstrous_once_and_burns_for_their_hand()
    {
        var game = Open();
        var it = Play(game, "Stormbreath Dragon", "{3}{R}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Assert.False(CanCast(game, Hold(game, "Swords to Plowshares", P1), P1));
        Hold(game, "Opt", P1);
        Hold(game, "Opt");
        Pay(game, it, "{5}{R}{R}");
        Assert.Equal(("7/7", "20:18"), (PT(game, it), Lives(game)));
        Pay(game, it, "{5}{R}{R}");
        Assert.Equal(("7/7", "20:18"), (PT(game, it), Lives(game)));
    }

    [Fact]
    public void Price_of_Knowledge_lets_hands_grow_and_burns_their_holder()
    {
        var game = Open();
        Play(game, "Price of Knowledge", "{6}{B}");
        for (var i = 0; i < 9; i++) { Hold(game, "Opt"); Hold(game, "Opt", P1); }
        Begin(game, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:11", Lives(game));
        Turn(game, P0);
        Assert.Equal((9, 9), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Fanatic_of_Mogis_burns_for_devotion_to_red()
    {
        var game = Open();
        Mine(game, cost: "{2}{R}{R}");
        Mine(game, cost: "{R/G}{G}");
        Foe(game, cost: "{R}{R}{R}");
        Play(game, "Fanatic of Mogis", "{3}{R}");
        Assert.Equal("20:16", Lives(game));
    }

    // ---- Attacking and becoming blocked ----

    [Fact]
    public void Cavalcade_of_Calamity_burns_for_each_small_attacker()
    {
        var game = Open();
        Play(game, "Cavalcade of Calamity", "{1}{R}");
        ObjectId[] band = [Mine(game, power: 1), Mine(game, power: 0), Mine(game, power: 2)];
        var (oko, foe) = (Oko(game), Foe(game, power: 1));
        Declare(game, band);
        Assert.Equal("20:18", Lives(game));
        game.Emit(new CombatEnded());
        AttackThing(game, band[0], oko);
        Assert.Equal(("20:18", "L3"), (Lives(game), Hurt(game, oko)));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Scorch_Spitter_burns_whom_it_attacks()
    {
        var game = Open();
        var it = Play(game, "Scorch Spitter", "{R}");
        var oko = Oko(game);
        Declare(game, it);
        Assert.Equal(("20:19", "L4"), (Lives(game), Hurt(game, oko)));
        game.Emit(new CombatEnded());
        AttackThing(game, it, oko);
        Assert.Equal(("20:19", "L3"), (Lives(game), Hurt(game, oko)));
    }

    [Theory]
    [InlineData(0, false, "20:20", "L4")]
    [InlineData(2, false, "20:19", "L4")]
    [InlineData(1, true, "20:20", "L3")]
    public void Rakdos_Roustabout_burns_whom_it_attacks_once_as_it_is_blocked(int blockers, bool walker, string lives, string loyalty)
    {
        var game = Open();
        var it = Play(game, "Rakdos Roustabout", "{1}{B}{R}");
        var oko = Oko(game);
        if (walker) AttackThing(game, it, oko); else Attack(game, it);
        Assert.Equal("20:20", Lives(game));
        Block(game, [.. Enumerable.Range(0, blockers).Select(_ => (Foe(game), it))]);
        Assert.Equal((lives, loyalty), (Lives(game), Hurt(game, oko)));
    }

    [Theory]
    [InlineData("P1|Foe|Mine|Other", "1,1,0")]
    [InlineData("Foe", "1,0,0")]
    [InlineData("", "0,0,0")]
    public void Smoldering_Werewolf_burns_up_to_two_creatures_and_turns_into_a_dreadwolf(string wants, string hurt)
    {
        var game = Open(wants + ";P1");
        var (foe, mine, other) = (Foe(game), Mine(game), Foe(game, "Other"));
        var it = Play(game, "Smoldering Werewolf // Erupting Dreadwolf", "{2}{R}{R}");
        Assert.Equal((hurt, "3/2 Red Creature Horror Werewolf"), (Hurt(game, foe, mine, other), Looks(game, it)));
        Declare(game, it);
        Assert.Equal("20:20", Lives(game));
        game.Emit(new CombatEnded());
        Pay(game, it, "{4}{R}{R}");
        Assert.Equal("6/4 Colorless Creature Eldrazi Werewolf", Looks(game, it));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("Mine|P1|Foe", "0,6,L9")]
    [InlineData("Oko, Thief of Crowns", "0,0,L3")]
    public void Skysovereign_fires_as_it_enters_and_as_it_attacks(string wants, string hurt)
    {
        var game = Open(wants);
        var (mine, foe, oko) = (Mine(game, power: 3), Foe(game), Oko(game));
        Count(game, oko, "loyalty", 5);
        var it = Play(game, "Skysovereign, Consul Flagship", "{5}");
        Pay(game, it, "", "crew");
        Assert.Equal((true, true, "6/5 Colorless Artifact Creature Vehicle"), (Tapped(game, mine), Has(game, it, "Flying"), Looks(game, it)));
        Declare(game, it);
        Assert.Equal((hurt, "20:20"), (Hurt(game, mine, foe, oko), Lives(game)));
    }

    [Theory]
    [InlineData("Fire-Omen Crane", "{3}{R}{R}")]
    [InlineData("Hellkite Whelp", "{4}{R}")]
    public void Fire_Omen_Crane_and_Hellkite_Whelp_attacking_burn_a_creature_of_theirs(string card, string mana)
    {
        var game = Open("Mine|P1|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, card, mana);
        Assert.Equal((true, "0,0"), (Has(game, it, "Flying"), Hurt(game, mine, foe)));
        Declare(game, it);
        Assert.Equal(("0,1", "20:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData("P1|Mine|Foe", "0,2,L4")]
    [InlineData("P1|Oko, Thief of Crowns", "0,0,L2")]
    public void Careless_Celebrant_dying_burns_a_creature_or_planeswalker_of_theirs(string wants, string hurt)
    {
        var game = Open(wants);
        var (mine, foe, oko) = (Mine(game), Foe(game), Oko(game));
        Dies(game, Play(game, "Careless Celebrant", "{1}{R}"));
        Assert.Equal((hurt, "20:20"), (Hurt(game, mine, foe, oko), Lives(game)));
    }

    [Theory]
    [InlineData("Instant", true, "0,1")]
    [InlineData("Sorcery", true, "0,1")]
    [InlineData("Artifact", true, "0,0")]
    [InlineData("Instant", false, "0,0")]
    public void Weaver_of_Lightning_burns_for_your_instants_and_sorceries(string type, bool yours, string hurt)
    {
        var game = Open("Mine|P1|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.True(Has(game, Play(game, "Weaver of Lightning", "{2}{R}"), "Reach"));
        Cast(game, Plain("Idea", "{U}", type), yours ? P0 : P1);
        Assert.Equal(hurt, Hurt(game, mine, foe));
    }

    [Theory]
    [InlineData(false, "1,0,6")]
    [InlineData(true, "0,0,0")]
    public void Unsparing_Boltcaster_burns_a_creature_of_theirs_already_hurt_this_turn(bool later, string hurt)
    {
        var game = Open("Mine|Fresh|Foe");
        var (mine, fresh, foe) = (Mine(game), Foe(game, "Fresh"), Foe(game));
        Hit(game, foe, mine, 1);
        Hit(game, mine, foe, 1);
        if (later)
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        Play(game, "Unsparing Boltcaster", "{2}{R}");
        Assert.Equal(hurt, Hurt(game, mine, fresh, foe));
    }

    [Fact]
    public void Lord_of_Shatterskull_Pass_levels_up_and_burns_every_creature_of_theirs()
    {
        var game = Open();
        var it = Play(game, "Lord of Shatterskull Pass", "{3}{R}");
        ObjectId[] all = [Mine(game), Foe(game), Foe(game)];
        Assert.Equal("3/3", PT(game, it));
        OnlyAsASorcery(game, it, "{1}{R}");
        Pay(game, it, "{1}{R}");
        Assert.Equal("6/6", PT(game, it));
        for (var i = 0; i < 4; i++) Use(game, it);
        Declare(game, it);
        Assert.Equal("0,0,0", Hurt(game, all));
        Turn(game, P0);
        Use(game, it);
        Declare(game, it);
        Assert.Equal(("0,6,6", "6/6", "20:20"), (Hurt(game, all), PT(game, it), Lives(game)));
    }

    [Fact]
    public void Heart_Piercer_Bow_itself_burns_a_creature_of_the_defender()
    {
        var game = Open("Mine|P1|Foe");
        var (mine, foe) = (Mine(game, keywords: "Lifelink"), Foe(game));
        var it = Play(game, "Heart-Piercer Bow", "{2}");
        Equip(game, it, "{1}", mine);
        Declare(game, mine);
        Assert.Equal(("0,1", "20:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    // ---- To your own ----

    [Fact]
    public void Cinder_Giant_burns_your_other_creatures_in_your_upkeep()
    {
        var game = Open();
        ObjectId[] all = [Play(game, "Cinder Giant", "{3}{R}"), Mine(game), Mine(game), Foe(game)];
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("0,0,0,0", Hurt(game, all));
        Begin(game, Step.Upkeep);
        Assert.Equal(("0,2,2,0", "20:20"), (Hurt(game, all), Lives(game)));
    }

    [Theory]
    [InlineData(true, "3,0,0")]
    [InlineData(false, "Hand,0,Graveyard")]
    public void Whiptail_Moloch_burns_a_creature_of_yours_itself_if_alone(bool mine, string hurt)
    {
        var game = Open("Foe|Mine");
        var (other, foe) = (Mine(game), Foe(game));
        if (!mine) game.MoveToZone(other, Zone.Hand);
        var it = Play(game, "Whiptail Moloch", "{4}{R}");
        Assert.Equal(hurt, Hurt(game, other, foe, it));
    }

    [Fact]
    public void Spiteful_Bully_burns_a_creature_of_yours_each_upkeep()
    {
        var game = Open("Foe|Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Spiteful Bully", "{1}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("0,0,0", Hurt(game, mine, foe, it));
        Begin(game, Step.Upkeep);
        Assert.Equal("3,0,0", Hurt(game, mine, foe, it));
        game.MoveToZone(mine, Zone.Hand);
        Begin(game, Step.Upkeep);
        Assert.Equal("0,Graveyard", Hurt(game, foe, it));
    }

    // ---- Sweeps ----

    [Fact]
    public void Dagger_Caster_burns_each_opponent_and_each_creature_of_theirs()
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game), Oko(game)];
        var it = Play(game, "Dagger Caster", "{3}{R}");
        Assert.Equal(("0,1,1,L4", "0", "20:19"), (Hurt(game, all), Hurt(game, it), Lives(game)));
    }

    [Fact]
    public void Cinderslash_Ravager_costs_less_for_oil_and_burns_their_creatures()
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game)];
        Count(game, all[0], "oil", 2);
        Count(game, all[1], "oil", 1);
        Count(game, Lands(game, 1)[0], "oil", 1);
        var it = Play(game, "Cinderslash Ravager", "{2}{R}{G}");
        Assert.Equal(("0,1,1", "0", "20:20", true), (Hurt(game, all), Hurt(game, it), Lives(game), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(false, "0,1,1")]
    [InlineData(true, "0,4,0")]
    public void Shockmaw_Dragon_burns_the_creatures_of_a_player_it_damages(bool blocked, string hurt)
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game, keywords: "Flying"), Foe(game)];
        var it = Play(game, "Shockmaw Dragon", "{4}{R}{R}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(("0,0,0", true), (Hurt(game, all), Has(game, it, "Flying")));
        Fight(game, [it], blocked ? [(all[1], it)] : []);
        Assert.Equal(hurt, Hurt(game, all));
    }

    [Fact]
    public void Huntmaster_of_the_Fells_turns_into_Ravager_and_back()
    {
        var game = Open("Mine|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Huntmaster of the Fells // Ravager of the Fells", "{2}{R}{G}");
        Assert.Equal(("2/2 Green Creature Wolf", "22:20"), (Made(game), Lives(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("4/4", true, "0,2", "22:18"), (PT(game, it), Has(game, it, "Trample"), Hurt(game, mine, foe), Lives(game)));
        Cast(game, "Opt");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Opt", P1);
        Cast(game, "Opt", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("2/2", 2, "24:18"), (PT(game, it), Tokens(game).Count, Lives(game)));
    }

    [Theory]
    [InlineData("P0|P1|Mine|Foe", 1, "0,2,L4", 18)]
    [InlineData("P1", 1, "0,0,L4", 18)]
    [InlineData("Oko, Thief of Crowns|Mine|Foe", 1, "0,2,L2", 20)]
    [InlineData("Oko, Thief of Crowns|Foe|Mine", 0, "2,0,L2", 20)]
    public void Ravager_of_the_Fells_burns_a_creature_of_the_same_side(string wants, int walkers, string hurt, int life)
    {
        var game = Open(wants);
        Put(game, "Huntmaster of the Fells // Ravager of the Fells");
        var (mine, foe, oko) = (Mine(game), Foe(game), Oko(game, new PlayerId(walkers)));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((hurt, life), (Hurt(game, mine, foe, oko), Life(game, P1)));
    }

    [Fact]
    public void Chaos_Maw_burns_each_other_creature()
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game), Oko(game)];
        var it = Play(game, "Chaos Maw", "{5}{R}{R}");
        Assert.Equal(("3,3,L4", "0", "20:20"), (Hurt(game, all), Hurt(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("Mine|Other", "Graveyard,Graveyard,3,3", "5/5")]
    [InlineData("Mine", "Graveyard,3,3,3", "4/4")]
    [InlineData("", "3,3,3,Graveyard", "3/3")]
    public void Caldera_Hellion_devours_and_burns_each_creature(string wants, string hurt, string size)
    {
        var game = Open(wants);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        var it = Play(game, "Caldera Hellion", "{3}{R}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal(size, PT(game, it));
        Settle(game);
        Assert.Equal((hurt, "20:20"), (Hurt(game, mine, other, foe, it), Lives(game)));
    }

    [Fact]
    public void Flame_Blitz_burns_each_planeswalker_at_your_end_step_and_cycles()
    {
        var game = Open();
        Play(game, "Flame Blitz", "{R}");
        var (theirs, mine, foe) = (Oko(game), Enter(game, "Sarkhan Vol"), Foe(game));
        Count(game, theirs, "loyalty", 4);
        Begin(game, Step.End, P1);
        Assert.Equal("L8,L4,0", Hurt(game, theirs, mine, foe));
        Begin(game, Step.End);
        Assert.Equal(("L3,Graveyard,0", "20:20"), (Hurt(game, theirs, mine, foe), Lives(game)));
        Begin(game, Step.Main2);
        var held = Hold(game, "Flame Blitz");
        Pay(game, held, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData("P0|P1|Mine|Foe", "3,0,L4", "20:17")]
    [InlineData("P1", "0,0,L4", "20:17")]
    [InlineData("Oko, Thief of Crowns|Foe", "0,3,L1", "20:20")]
    public void Burning_Suns_Avatar_burns_an_opponent_or_planeswalker_and_up_to_one_creature(string wants, string hurt, string lives)
    {
        var game = Open(wants);
        var (mine, foe, oko) = (Mine(game), Foe(game), Oko(game));
        Play(game, "Burning Sun's Avatar", "{3}{R}{R}{R}");
        Assert.Equal((hurt, lives), (Hurt(game, mine, foe, oko), Lives(game)));
    }

    [Theory]
    [InlineData("Foe", "2", "19:20")]
    [InlineData("P1", "0", "19:18")]
    public void Daredevils_Billy_Club_burns_any_target_and_you(string wants, string hurt, string lives)
    {
        var game = Open(wants + ";Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Daredevil's Billy Club", "{1}{R}");
        Assert.Equal((hurt, lives), (Hurt(game, foe), Lives(game)));
        Equip(game, it, "{2}", mine);
        Assert.Equal(("3/9", true), (PT(game, mine), Has(game, mine, "Menace")));
    }

    [Theory]
    [InlineData("Mine", "P1", "0", "20:18")]
    [InlineData("Foe", "Foe", "2", "20:20")]
    public void Extra_Arms_throw_as_the_creature_attacks(string on, string wants, string hurt, string lives)
    {
        var game = Open($"{on};{wants}");
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Extra Arms", "{4}{R}");
        if (on == "Foe") Turn(game, P1);
        Declare(game, on == "Foe" ? foe : mine);
        Assert.Equal((hurt, lives), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Resounding_Thunder_burns_for_three_or_cycled_for_six()
    {
        var game = Open("Foe");
        var foe = Foe(game, toughness: 20);
        Play(game, "Resounding Thunder", "{2}{R}");
        Assert.Equal(("3", 0), (Hurt(game, foe), Hand(game)));
        var held = Hold(game, "Resounding Thunder");
        Pay(game, held, "{5}{B}{R}{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("9", 0), (Hurt(game, foe), Hand(game)));
        Settle(game);
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, held)));
    }

    // ---- Sacrifices and deaths ----

    [Theory]
    [InlineData("Mayhem Devil", "{1}{B}{R}", "20:16")]
    [InlineData("Havoc Jester", "{4}{R}", "20:18")]
    public void Mayhem_Devil_and_Havoc_Jester_burn_for_sacrifices(string card, string mana, string lives)
    {
        var game = Open();
        var it = Play(game, card, mana);
        Dies(game, Mine(game));
        Assert.Equal("20:20", Lives(game));
        game.Sacrifice(P0, Lands(game, 1)[0]);
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        foreach (var _ in new[] { 1, 2 })
        {
            game.Sacrifice(P1, Foe(game));
            Settle(game);
        }
        Assert.Equal(card == "Mayhem Devil" ? "20:17" : "20:19", Lives(game));
        game.Sacrifice(P0, it);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(1, "3/10", "0", Zone.Battlefield)]
    [InlineData(2, "4/11", "0", Zone.Battlefield)]
    [InlineData(3, "5/12", "3", Zone.Graveyard)]
    public void Ordeal_of_Purphoros_strengthens_an_attacker_until_it_is_sacrificed_and_burns(int attacks, string size, string hurt, Zone after)
    {
        var game = Open("Mine;Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ordeal of Purphoros", "{1}{R}");
        for (var i = 0; i < attacks; i++)
        {
            Turn(game, P0);
            Declare(game, mine);
        }
        Assert.Equal((size, $"0,{hurt}", after), (PT(game, mine), Hurt(game, mine, foe), In(game, it)));
    }

    [Theory]
    [InlineData(true, "3")]
    [InlineData(false, "0")]
    public void Ordeal_of_Purphoros_burns_however_it_is_sacrificed_but_not_when_destroyed(bool sacrificed, string hurt)
    {
        var game = Open("Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Wear(game, "Ordeal of Purphoros", mine);
        if (sacrificed) game.Sacrifice(P0, it); else game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(hurt, Hurt(game, foe));
    }

    [Theory]
    [InlineData(true, "20:18")]
    [InlineData(false, "20:20")]
    public void Dracosaur_Auxiliary_burns_as_it_attacks_saddled(bool saddled, string lives)
    {
        var game = Open("Rider;P1");
        var it = Play(game, "Dracosaur Auxiliary", "{4}{R}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Mine(game, "Small");
        Assert.False(Offered(game, it, text: "saddle"));
        var rider = Mine(game, "Rider", 3);
        OnlyAsASorcery(game, it, "", "saddle");
        if (saddled)
        {
            Pay(game, it, "", "saddle");
            Assert.True(Tapped(game, rider));
        }
        Declare(game, it);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Close_Quarters_burns_for_each_blocked_creature_of_yours()
    {
        var game = Open();
        Play(game, "Close Quarters", "{2}{R}{R}");
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)], foes = [Foe(game), Foe(game), Foe(game)];
        Blocked(game, mine, (foes[0], mine[0]), (foes[1], mine[0]), (foes[2], mine[1]));
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0);
        Turn(game, P1);
        Blocked(game, foes, (mine[0], foes[0]));
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Goblin_Medics_burn_as_they_become_tapped()
    {
        var game = Open("Foe");
        var foe = Foe(game);
        var it = Play(game, "Goblin Medics", "{2}{R}");
        game.Emit(new Tapped(Mine(game)));
        Settle(game);
        Assert.Equal("0", Hurt(game, foe));
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal("1", Hurt(game, foe));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("1", Hurt(game, foe));
    }

    [Fact]
    public void Judith_strengthens_your_others_and_burns_as_nontoken_creatures_of_yours_die()
    {
        var game = Open("Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Judith, the Scourge Diva", "{1}{B}{R}");
        Assert.Equal(("3/9", "2/2", "2/9"), (PT(game, mine), PT(game, it), PT(game, foe)));
        Dies(game, mine);
        Assert.Equal("1", Hurt(game, foe));
        Dies(game, Foe(game, "Other"));
        Cast(game, "Dragon Fodder");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("1", Hurt(game, foe));
        Dies(game, it);
        Assert.Equal("2", Hurt(game, foe));
    }

    [Theory]
    [InlineData("Foe|P1", "0,L4", "20:16")]
    [InlineData("Oko, Thief of Crowns", "0,Graveyard", "20:20")]
    public void Rage_Thrower_burns_a_player_or_planeswalker_for_each_other_death(string wants, string hurt, string lives)
    {
        var game = Open(wants);
        var (foe, oko) = (Foe(game), Oko(game));
        var it = Play(game, "Rage Thrower", "{5}{R}");
        Dies(game, Mine(game));
        Dies(game, Foe(game, "Other"));
        Dies(game, it);
        Assert.Equal((hurt, lives), (Hurt(game, foe, oko), Lives(game)));
    }

    [Fact]
    public void Pashalik_Mons_burns_for_dying_Goblins_of_yours_and_trades_one_for_two()
    {
        var game = Open("Goblin;Foe");
        var foe = Foe(game);
        var it = Play(game, "Pashalik Mons", "{2}{R}");
        Dies(game, Mine(game));
        Dies(game, Foe(game, "Theirs", type: "Goblin"));
        Assert.Equal("0", Hurt(game, foe));
        var goblin = Mine(game, "Goblin", type: "Goblin");
        Pay(game, it, "{3}{R}");
        Assert.Equal((Zone.Graveyard, "1", "1/1 Red Creature Goblin; 1/1 Red Creature Goblin"), (In(game, goblin), Hurt(game, foe), Made(game)));
        Dies(game, it);
        Assert.Equal("2", Hurt(game, foe));
    }

    // ---- Things entering, turned face up, leaving ----

    [Fact]
    public void Vigilante_Justice_burns_for_each_Human_of_yours()
    {
        var game = Open("Foe");
        Play(game, "Vigilante Justice", "{3}{R}");
        var foe = Foe(game, type: "Human");
        Cast(game, Bear);
        Settle(game);
        Assert.Equal("0", Hurt(game, foe));
        Cast(game, Body("Knight", type: "Human"));
        Assert.Equal("1", Hurt(game, foe));
    }

    [Fact]
    public void Bonethorn_Valesk_burns_for_any_permanent_turned_face_up()
    {
        var game = Open("Target");
        var target = Foe(game, "Target");
        Play(game, "Bonethorn Valesk", "{4}{R}");
        foreach (var id in new[] { Foe(game), Put(game, "Ornithopter"), Put(game, "Forest") })
        {
            game.Emit(new TurnedFace(id, FaceDown: true));
            Settle(game);
            game.Emit(new TurnedFace(id, FaceDown: false));
            Settle(game);
        }
        Assert.Equal("3", Hurt(game, target));
    }

    [Fact]
    public void Atarka_Efreet_burns_as_it_is_turned_up_bigger()
    {
        var game = Open("Foe");
        var foe = Foe(game);
        var it = Spend(game, "Atarka Efreet", "{3}", FaceDown);
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        TurnUp(game, it, "{2}{R}");
        Assert.Equal(("6/2", "1"), (PT(game, it), Hurt(game, foe)));
        Assert.Equal(("5/1", "1"), (PT(game, Play(game, "Atarka Efreet", "{3}{R}")), Hurt(game, foe)));
    }

    /// <summary>Player 0's next upkeep with just this mana, every land of theirs tapped.</summary>
    static void Upkeep(Game game, string mana)
    {
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Pool(game, mana);
        Begin(game, Step.Upkeep);
    }

    [Theory]
    [InlineData("{5}{R}", Zone.Battlefield, "0")]
    [InlineData("{4}{R}", Zone.Graveyard, "4")]
    public void Firemaw_Kavu_burns_coming_and_going_and_has_an_echo(string mana, Zone after, string hurt)
    {
        var game = Open("P1|Foe");
        var foe = Foe(game);
        var it = Play(game, "Firemaw Kavu", "{5}{R}");
        Assert.Equal("2", Hurt(game, foe));
        Upkeep(game, mana);
        Assert.Equal((after, hurt), (In(game, it), Hurt(game, foe)));
        if (after == Zone.Graveyard) return;
        Upkeep(game, "");
        Assert.Equal(after, In(game, it));
        Leaves(game, it, Zone.Hand);
        Assert.Equal("4", Hurt(game, foe));
    }

    [Theory]
    [InlineData("{3}{R}", Zone.Battlefield, "0,0,0")]
    [InlineData("{2}{R}", Zone.Graveyard, "1,1,0")]
    public void Subterranean_Shambler_burns_the_walkers_coming_and_going_and_has_an_echo(string mana, Zone after, string hurt)
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, keywords: "Flying")];
        var it = Play(game, "Subterranean Shambler", "{3}{R}");
        Assert.Equal(("1,1,0", "1"), (Hurt(game, all), Hurt(game, it)));
        Upkeep(game, mana);
        Assert.Equal((after, hurt), (In(game, it), Hurt(game, all)));
    }

    [Fact]
    public void Magmatic_Force_burns_in_each_upkeep()
    {
        var game = Open("Foe;P1");
        var foe = Foe(game);
        Play(game, "Magmatic Force", "{5}{R}{R}{R}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("3", "20:20"), (Hurt(game, foe), Lives(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("3", "20:17"), (Hurt(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-18)]
    public void Form_of_the_Dragon_breathes_fire_keeps_five_life_and_stops_walkers(int change)
    {
        var game = Open("Foe;P1");
        var (foe, flier, mine) = (Foe(game), Foe(game, "Flier", keywords: "Flying"), Mine(game));
        Play(game, "Form of the Dragon", "{4}{R}{R}{R}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("0", Hurt(game, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal(("5", "20:20"), (Hurt(game, foe), Lives(game)));
        Begin(game, Step.Main1);
        Declare(game, mine);
        if (change != 0) game.Emit(new LifeChanged(P0, change, "set"));
        Begin(game, Step.End);
        Assert.Equal("5:20", Lives(game));
        Turn(game, P1);
        Fight(game, [foe, flier]);
        Assert.Equal("3:20", Lives(game));
        Begin(game, Step.End, P1);
        Assert.Equal("5:20", Lives(game));
    }

    [Fact]
    public void Sarkhans_Whelp_burns_as_you_use_a_Sarkhan()
    {
        var game = Open();
        var it = Play(game, "Sarkhan's Whelp", "{2}{R}");
        Assert.True(Has(game, it, "Flying"));
        var (oko, mine, theirs) = (Oko(game, P0), Enter(game, "Sarkhan Vol"), Enter(game, "Sarkhan, Dragonsoul", P1));
        game.Take(Abilities(game, oko).First(x => x.Text.StartsWith("[+2]")), P0);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        game.Take(Abilities(game, mine).First(x => x.Text.StartsWith("[+1]")), P0);
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Assert.Equal("L5", Hurt(game, theirs));
    }

    [Fact]
    public void Irencrag_Pyromancer_burns_for_the_second_card_you_draw_each_turn()
    {
        var game = Open("Foe");
        Play(game, "Irencrag Pyromancer", "{2}{R}");
        var foe = Foe(game, toughness: 20);
        Cast(game, "Opt", P1);
        Cast(game, "Opt", P1);
        Cast(game, "Opt");
        Assert.Equal("0", Hurt(game, foe));
        Cast(game, "Divination");
        Cast(game, "Opt");
        Assert.Equal("3", Hurt(game, foe));
        Turn(game, P1);
        Cast(game, "Opt");
        Assert.Equal("0", Hurt(game, foe));
        Cast(game, "Opt");
        Assert.Equal("3", Hurt(game, foe));
    }

    [Theory]
    [InlineData("P0|Foe|P1", "20:19", "L4")]
    [InlineData("Oko, Thief of Crowns", "20:20", "L3")]
    public void Ral_burns_as_you_cast_an_instant_or_sorcery(string wants, string lives, string loyalty)
    {
        var game = Open(wants);
        Foe(game);
        var oko = Oko(game);
        var ral = Play(game, "Ral, Storm Conduit", "{2}{U}{R}");
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal("20:20", Lives(game));
        Cast(game, Plain("Idea", "{U}", "Sorcery"));
        Assert.Equal((lives, loyalty), (Lives(game), Hurt(game, oko)));
        var looked = game.Log.OfType<Scryed>().Count();
        game.Take(Abilities(game, ral).First(x => x.Text.StartsWith("[+2]")), P0);
        Settle(game);
        Assert.Equal(("L6", 1), (Hurt(game, ral), game.Log.OfType<Scryed>().Count() - looked));
    }

    [Fact]
    public void Ral_copies_your_next_instant_and_burns_for_the_copy_too()
    {
        var game = Open("P1");
        var ral = Play(game, "Ral, Storm Conduit", "{2}{U}{R}");
        game.Take(Abilities(game, ral).First(x => x.Text.StartsWith("[-2]")), P0);
        Settle(game);
        Assert.Equal(("L2", "20:20"), (Hurt(game, ral), Lives(game)));
        Cast(game, "Shock");
        Assert.Equal("20:14", Lives(game));
        Cast(game, "Shock");
        Assert.Equal("20:11", Lives(game));
    }

    [Theory]
    [InlineData("Mine|Oko, Thief of Crowns", "2,0,L4")]
    [InlineData("Oko, Thief of Crowns|Foe", "0,0,L2")]
    [InlineData("P0", "0,0,L4")]
    public void Rakdos_Firewheeler_burns_the_opponent_and_up_to_one_permanent(string wants, string hurt)
    {
        var game = Open(wants);
        var (mine, foe, oko) = (Mine(game), Foe(game), Oko(game));
        Play(game, "Rakdos Firewheeler", "{B}{B}{R}{R}");
        Assert.Equal((hurt, "20:18"), (Hurt(game, mine, foe, oko), Lives(game)));
    }

    [Theory]
    [InlineData("{R}{W}{B}", true, Zone.Battlefield, "0,0,0", 20)]
    [InlineData("{R}{W}{B}", false, Zone.Graveyard, "7,0,7", 34)]
    [InlineData("{R}{W}{W}", true, Zone.Graveyard, "7,0,7", 34)]
    public void Piru_wants_upkeep_and_dying_burns_the_nonlegendary(string mana, bool pays, Zone after, string hurt, int life)
    {
        var game = Open(yes: pays);
        var (mine, legend, foe) = (Mine(game), Put(game, Legend("Hero"), P0), Foe(game));
        var it = Play(game, "Piru, the Volatile", "{2}{R}{R}{W}{W}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink"));
        Upkeep(game, mana);
        Assert.Equal((after, hurt, $"{life}:20"), (In(game, it), Hurt(game, mine, legend, foe), Lives(game)));
    }

    [Fact]
    public void Fatal_Attraction_burns_the_enchanted_creature_at_once_and_in_your_upkeep()
    {
        var game = Open("Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Fatal Attraction", "{2}{R}");
        Assert.Equal("0,2", Hurt(game, mine, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("0,2", Hurt(game, mine, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal(("0,6", "20:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    [Fact]
    public void Elite_Javelineer_blocking_burns_any_attacker()
    {
        var game = Open("Idle|Mine|Other|Foe");
        var it = Play(game, "Elite Javelineer", "{2}{W}");
        var (foe, other, idle, mine) = (Foe(game), Foe(game, "Other"), Foe(game, "Idle"), Mine(game));
        Turn(game, P1);
        Blocked(game, [foe, other], (it, foe));
        Assert.Equal("0,1,0,0", Hurt(game, foe, other, idle, mine));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("0,0,0,0", Hurt(game, foe, other, idle, mine));
    }

    [Theory]
    [InlineData(true, "0,6", "20:14")]
    [InlineData(false, "6,6", "20:20")]
    public void Tornado_Elemental_burns_fliers_and_may_strike_past_blockers(bool past, string hurt, string lives)
    {
        var game = Open(yes: past);
        var (foe, flier) = (Foe(game), Foe(game, keywords: "Flying"));
        var it = Play(game, "Tornado Elemental", "{5}{G}{G}");
        Assert.Equal(("0,6", "0"), (Hurt(game, foe, flier), Hurt(game, it)));
        Fight(game, [it], (foe, it));
        Assert.Equal((hurt, lives), (Hurt(game, foe, flier), Lives(game)));
    }

    [Theory]
    [InlineData(true, "0,0,3")]
    [InlineData(false, "0,3,Hand")]
    public void Deadshot_Minotaur_burns_a_flier_even_your_own(bool theirs, string hurt)
    {
        var game = Open("Walker|Foe|Mine");
        var (walker, mine, foe) = (Foe(game, "Walker"), Mine(game, keywords: "Flying"), Foe(game, keywords: "Flying"));
        if (!theirs) game.MoveToZone(foe, Zone.Hand);
        Play(game, "Deadshot Minotaur", "{3}{R}{G}");
        Assert.Equal(hurt, Hurt(game, walker, mine, foe));
    }

    [Theory]
    [InlineData("{R}")]
    [InlineData("{G}")]
    public void Deadshot_Minotaur_cycles_for_red_or_green(string mana)
    {
        var game = Open();
        var held = Hold(game, "Deadshot Minotaur");
        Assert.False(Offered(game, held, "{U}"));
        Pay(game, held, mana);
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData("Ryusei, the Falling Star", "{5}{R}", true, "5,5,0")]
    [InlineData("Thunder Dragon", "{5}{R}{R}", false, "3,3,0")]
    public void Ryusei_dying_and_Thunder_Dragon_entering_burn_what_doesnt_fly(string card, string mana, bool dies, string hurt)
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, keywords: "Flying")];
        var it = Play(game, card, mana);
        Assert.Equal((true, 0), (Has(game, it, "Flying"), game.State.Object(it).Damage));
        if (dies)
        {
            Assert.Equal("0,0,0", Hurt(game, all));
            Dies(game, it);
        }
        Assert.Equal((hurt, "20:20"), (Hurt(game, all), Lives(game)));
    }

    [Theory]
    [InlineData("{U}", "0,0,0", true)]
    [InlineData("{R}", "1,1,0", false)]
    [InlineData("{G}", "0,0,0", false)]
    public void Tibor_and_Lumia_lift_a_creature_for_blue_and_burn_walkers_for_red(string cost, string hurt, bool flies)
    {
        var game = Open("Foe");
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, "Flier", keywords: "Flying")];
        var it = Play(game, "Tibor and Lumia", "{2}{U}{R}");
        Cast(game, Plain("Idea", cost, "Instant") with { Colors = [Colors.OfSymbol(cost.Trim('{', '}')).Value] }, P1);
        Assert.Equal(("0,0,0", false), (Hurt(game, all), Has(game, all[1], "Flying")));
        Cast(game, Plain("Idea", cost, "Instant") with { Colors = [Colors.OfSymbol(cost.Trim('{', '}')).Value] });
        Assert.Equal((hurt, flies, cost == "{R}" ? "1" : "0"), (Hurt(game, all), Has(game, all[1], "Flying"), Hurt(game, it)));
        Turn(game, P1);
        Assert.False(Has(game, all[1], "Flying"));
    }

    [Theory]
    [InlineData("Spirit", true, "2,2,0")]
    [InlineData("Arcane", true, "2,2,0")]
    [InlineData("Bear", true, "0,0,0")]
    [InlineData("Arcane", false, "0,0,0")]
    public void Earthshaker_burns_walkers_for_your_Spirit_and_Arcane_spells(string type, bool yours, string hurt)
    {
        var game = Open();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, keywords: "Flying")];
        var it = Play(game, "Earthshaker", "{4}{R}{R}");
        Cast(game, type == "Arcane" ? Plain("Idea", "{U}", "Instant") with { Subtypes = ["Arcane"] } : Body("Cast", type: type), yours ? P0 : P1);
        Assert.Equal((hurt, hurt[..1]), (Hurt(game, all), Hurt(game, it)));
    }

    // ---- Blocked ----

    [Fact]
    public void Trailblazers_Torch_takes_the_initiative_and_has_the_blocked_creature_strike_its_blockers()
    {
        var game = Open("Mine");
        var (mine, foe, other, idle) = (Mine(game, keywords: "Lifelink"), Foe(game), Foe(game, "Other"), Foe(game, "Idle"));
        var it = Play(game, "Trailblazer's Torch", "{4}");
        Assert.Equal((P0, 1), (game.State.Initiative, game.P0().DungeonRoom));
        Equip(game, it, "{1}", mine);
        Blocked(game, [mine], (foe, mine), (other, mine));
        Assert.Equal(("2,2,0,0", "24:20"), (Hurt(game, foe, other, idle, mine), Lives(game)));
    }

    [Theory]
    [InlineData("Goblin Javelineer", "{R}", "0,1,0")]
    [InlineData("Battle-Scarred Goblin", "{1}{R}", "1,1,0")]
    public void Goblin_Javelineer_and_Battle_Scarred_Goblin_burn_their_blockers(string card, string mana, string hurt)
    {
        var game = Open("Idle|Other");
        ObjectId[] foes = [Foe(game), Foe(game, "Other"), Foe(game, "Idle")];
        var it = Play(game, card, mana);
        Assert.Equal(card == "Goblin Javelineer", Has(game, it, "Haste"));
        Declare(game, it);
        Assert.Equal("0,0,0", Hurt(game, foes));
        Combat(game, Step.DeclareBlockers, [it], (foes[0], it), (foes[1], it));
        Assert.Equal((hurt, "20:20"), (Hurt(game, foes), Lives(game)));
    }

    [Theory]
    [InlineData(0, "18:20")]
    [InlineData(1, "20:18")]
    public void Gremlin_Infestation_burns_the_artifacts_controller_and_hatches(int owner, string lives)
    {
        var game = Open("Ornithopter");
        var thopter = Put(game, "Ornithopter", new PlayerId(owner));
        Foe(game);
        Play(game, "Gremlin Infestation", "{3}{R}");
        Begin(game, Step.End, P1);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.End);
        Assert.Equal((lives, ""), (Lives(game), Made(game)));
        Dies(game, thopter);
        Assert.Equal(("2/2 Red Creature Gremlin", ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Bellowing_Fiend_burns_you_and_whoever_controls_what_it_hurt()
    {
        var game = Open();
        var it = Play(game, "Bellowing Fiend", "{4}{B}");
        var (mine, foe) = (Mine(game), Foe(game, keywords: "Flying"));
        Assert.True(Has(game, it, "Flying"));
        Hit(game, it, P1, 1);
        Assert.Equal("20:19", Lives(game));
        Hit(game, it, mine, 1);
        Assert.Equal("14:19", Lives(game));
        Fight(game, [it], (foe, it));
        Assert.Equal("11:16", Lives(game));
    }

    [Theory]
    [InlineData("Foe", "20:17")]
    [InlineData("Mine", "17:20")]
    public void Lust_for_War_drives_a_creature_to_attack_and_burns_its_controller(string on, string lives)
    {
        var game = Open(on);
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Lust for War", "{2}{R}");
        var it = on == "Foe" ? foe : mine;
        Turn(game, on == "Foe" ? P1 : P0);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, lives), (game.State.Object(it).Attacking, Lives(game)));
        game.Emit(new Untapped(it));
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal(on == "Foe" ? "20:14" : "14:20", Lives(game));
    }

    [Fact]
    public void Tetsuko_Umezawa_Pursuer_burns_for_each_small_blocker()
    {
        var game = Open();
        var it = Play(game, "Tetsuko Umezawa, Pursuer", "{3}{R}");
        Assert.True(Has(game, it, "DoubleStrike"));
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)], foes = [Foe(game, power: 1), Foe(game, power: 3, toughness: 1), Foe(game, power: 2, toughness: 2)];
        Blocked(game, mine, (foes[0], mine[0]), (foes[1], mine[1]), (foes[2], mine[2]));
        Assert.Equal("20:18", Lives(game));
        Cast(game, Bear with { Keywords = ["Flash"] });
        Assert.Equal("2/4", PT(game, it));
        Cast(game, Plain("Idea", "{U}", "Instant"));
        Assert.Equal("3/5", PT(game, it));
        Turn(game, P1);
        Blocked(game, [foes[2]], (Mine(game, power: 1), foes[2]));
        Assert.Equal(("20:18", "2/4"), (Lives(game), PT(game, it)));
    }

    [Fact]
    public void Battle_Strain_burns_for_each_blocker()
    {
        var game = Open();
        Play(game, "Battle Strain", "{1}{R}");
        ObjectId[] mine = [Mine(game), Mine(game)], foes = [Foe(game), Foe(game)];
        Blocked(game, [mine[0]], (foes[0], mine[0]), (foes[1], mine[0]));
        Assert.Equal("20:18", Lives(game));
        Turn(game, P1);
        Blocked(game, [foes[0]], (mine[1], foes[0]));
        Assert.Equal("19:18", Lives(game));
    }

    // ---- To its controller ----

    [Theory]
    [InlineData("Gimli, Counter of Kills", "{3}{R}", "20:19", "20:19")]
    [InlineData("Dingus Staff", "{4}", "18:18", "16:18")]
    public void Gimli_and_Dingus_Staff_burn_the_controller_of_what_dies(string card, string mana, string lives, string after)
    {
        var game = Open();
        var it = Play(game, card, mana);
        Assert.Equal(card != "Dingus Staff", Has(game, it, "Trample"));
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal(lives, Lives(game));
        // (Of a creature of theirs that I own, it is they who are burned.)
        var lent = Mine(game);
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, Mine(game));
        Assert.Equal(after, Lives(game));
        Dies(game, lent);
        Assert.Equal(card == "Dingus Staff" ? "16:16" : "20:18", Lives(game));
    }

    [Theory]
    [InlineData("Foe", "20:17")]
    [InlineData("Mine", "17:20")]
    public void Impending_Doom_strengthens_drives_to_attack_and_burns_the_controller(string on, string lives)
    {
        var game = Open(on);
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Impending Doom", "{2}{R}");
        var it = on == "Foe" ? foe : mine;
        Assert.Equal(("5/12", "2/9"), (PT(game, it), PT(game, on == "Foe" ? mine : foe)));
        Turn(game, on == "Foe" ? P1 : P0);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, "20:20"), (game.State.Object(it).Attacking, Lives(game)));
        Dies(game, it);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Rampaging_Ferocidon_stops_life_gain_and_burns_for_each_other_creature()
    {
        var game = Open("P1");
        var it = Play(game, "Rampaging Ferocidon", "{2}{R}");
        Assert.Equal((true, "20:20"), (Has(game, it, "Menace"), Lives(game)));
        Cast(game, Bear);
        Cast(game, Bear with { Keywords = ["Flash"] }, P1);
        Assert.Equal("19:19", Lives(game));
        Cast(game, "Lightning Helix");
        Assert.Equal("19:16", Lives(game));
    }

    [Fact]
    public void Ankh_of_Mishra_burns_who_gets_a_land()
    {
        var game = Open();
        Play(game, "Ankh of Mishra", "{2}");
        PlayLand(game, "Forest");
        Assert.Equal("18:20", Lives(game));
        var land = Put(game, "Plains", P1, Zone.Hand);
        Returns(game, land, P1);
        Cast(game, Bear);
        Assert.Equal("18:18", Lives(game));
        Leaves(game, land, Zone.Graveyard);
        Assert.Equal("18:18", Lives(game));
    }

    [Theory]
    [InlineData("Magnetic Mine", "Ornithopter", "Plains")]
    [InlineData("Dingus Egg", "Plains", "Ornithopter")]
    public void Magnetic_Mine_and_Dingus_Egg_burn_who_loses_an_artifact_or_a_land(string card, string counted, string other)
    {
        var game = Open();
        var it = Play(game, card, "{4}");
        Dies(game, Put(game, counted));
        Assert.Equal("18:20", Lives(game));
        Dies(game, Put(game, counted, P1));
        Dies(game, Put(game, counted, P1));
        Dies(game, Put(game, other, P1));
        Leaves(game, Put(game, counted, P1), Zone.Hand);
        var held = Put(game, counted, P1, Zone.Hand);
        Leaves(game, held, Zone.Graveyard);
        Dies(game, it);
        Assert.Equal("18:16", Lives(game));
    }

    [Fact]
    public void Tormentors_Helm_strengthens_and_has_the_blocked_creature_burn_the_defender()
    {
        var game = Open("Foe|Mine");
        var (mine, foe) = (Mine(game, keywords: "Lifelink"), Foe(game));
        var it = Play(game, "Tormentor's Helm", "{R}");
        Equip(game, it, "{1}", mine);
        Assert.Equal("3/10", PT(game, mine));
        Declare(game, mine);
        Assert.Equal("20:20", Lives(game));
        Combat(game, Step.DeclareBlockers, [mine], (foe, mine), (Foe(game), mine));
        Assert.Equal("21:19", Lives(game));
    }

    [Fact]
    public void Simian_Sling_burns_the_defender_as_it_or_its_bearer_is_blocked()
    {
        var game = Open("Foe|Mine", says: "Unattach");
        var (mine, foe) = (Mine(game, keywords: "Lifelink"), Foe(game));
        var it = Play(game, "Simian Sling", "{R}");
        Assert.Equal("1/1 Red Artifact Creature Equipment Monkey", Looks(game, it));
        Blocked(game, [it, mine], (foe, it), (Foe(game), mine));
        Assert.Equal("20:19", Lives(game));
        Turn(game, P0);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal((mine, "3/10", "Red Artifact Equipment"), (game.State.Object(it).AttachedTo, PT(game, mine), Looks(game, it)));
        Blocked(game, [mine], (foe, mine));
        Assert.Equal("21:18", Lives(game));
        Turn(game, P0);
        Pay(game, it, "{2}");
        Assert.Equal((null, "2/9", "1/1"), (game.State.Object(it).AttachedTo, PT(game, mine), PT(game, it)));
    }

    [Fact]
    public void Falkenrath_Perforator_burns_the_defending_player()
    {
        var game = Open();
        var it = Play(game, "Falkenrath Perforator", "{1}{R}");
        var oko = Oko(game);
        Declare(game, it);
        Assert.Equal("20:19", Lives(game));
        game.Emit(new CombatEnded());
        AttackThing(game, it, oko);
        Assert.Equal(("20:18", "L4"), (Lives(game), Hurt(game, oko)));
    }

    // ---- Siblings of what was mended ----

    [Theory]
    [InlineData("Wrathful Raptors", "Dinosaur", "24:16", 4)]
    [InlineData("Wrathful Red Dragon", "Dragon", "24:16", 4)]
    public void Wrathful_Raptors_and_Red_Dragon_have_a_hurt_creature_hand_on_the_damage_even_if_dead(string card, string type, string lives, int damage)
    {
        var game = Open("P1");
        Put(game, card);
        var mine = Mine(game, toughness: 1, keywords: "Lifelink", type: type);
        Hit(game, Foe(game), mine, damage);
        Assert.Equal((Zone.Graveyard, lives), (In(game, mine), Lives(game)));
    }

    [Fact]
    public void Blazing_Sunsteel_has_a_dead_creature_strike_with_its_deathtouch()
    {
        var game = Open("Foe");
        var (mine, foe) = (Mine(game, toughness: 1, keywords: "Deathtouch"), Foe(game));
        Wear(game, "Blazing Sunsteel", mine);
        Hit(game, Foe(game, "Other"), mine, 2);
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
    }

    [Fact]
    public void Farrels_Mantle_aims_at_another_creature_than_the_enchanted_one()
    {
        var game = Open("Mine|Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        Wear(game, "Farrel's Mantle", mine);
        Fight(game, [mine]);
        Assert.Equal(("0,4", "20:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData("P1", "0,2,L4", "20:18")]
    [InlineData("Oko, Thief of Crowns", "0,2,L2", "20:20")]
    public void Heart_of_Bogardan_burns_the_creatures_of_the_side_it_aims_at(string wants, string hurt, string lives)
    {
        var game = Open(wants, yes: false);
        var it = Put(game, "Heart of Bogardan");
        Count(game, it, "age", 1);
        var (mine, foe, oko) = (Mine(game), Foe(game), Oko(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, hurt, lives), (In(game, it), Hurt(game, mine, foe, oko), Lives(game)));
    }

    [Theory]
    [InlineData(Zone.Battlefield)]
    [InlineData(Zone.Graveyard)]
    public void Archangel_of_Wrath_strikes_with_lifelink_even_if_dead_but_its_card_has_none(Zone after)
    {
        var game = Open("P1");
        var it = Spend(game, "Archangel of Wrath", "{2}{W}{W}{B}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        if (after != Zone.Battlefield) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("24:16", Lives(game));
        // With no ability of the permanent resolving, a card in a graveyard is another object (400.7).
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal(after == Zone.Battlefield ? "26:14" : "24:14", Lives(game));
    }

    [Fact]
    public void Selfless_Exorcist_is_struck_by_a_card_which_has_no_lifelink_of_its_past()
    {
        var game = Open("Dead");
        var it = Put(game, "Selfless Exorcist");
        var dead = Foe(game, "Dead", 2, keywords: "Lifelink");
        Dies(game, dead);
        Use(game, it);
        Assert.Equal((Zone.Exile, "2", "20:20"), (In(game, dead), Hurt(game, it), Lives(game)));
    }
}
