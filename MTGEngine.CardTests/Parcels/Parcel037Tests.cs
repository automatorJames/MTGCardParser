using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel037Tests : CardPlay
{
    /// <summary>Answers each choice of targets with the next of <paramref name="wants"/>, and the rest like <see cref="Do"/>.</summary>
    sealed class InTurn(params string[] wants) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var want = decision is ChooseTargets && _asked < wants.Length ? wants[_asked++] : "";
            // (Do reads the names of players and objects only.)
            return decision is ChooseTargets { Candidates: var offered } && offered.Any(x => x.IsAbility)
                ? DecisionResponse.Of(offered.Where(x => x.IsAbility).Take(1))
                : new Do(want).Decide(state, decision);
        }
    }

    static int Pool(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static IEnumerable<CastSpell> Ways(Game game, ObjectId id, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == id);
    }

    static bool Is(CastSpell cast, string how) =>
        how is null ? cast.Alternative == -1 : how == "back" ? cast.Alternative == Game.BackFaceCast : Game.AlternativeName(cast.Alternative) == how;

    static bool Offered(Game game, ObjectId id, string how = null, PlayerId? by = null) => Ways(game, id, by).Any(x => Is(x, how));

    /// <summary>Casts a card from where it lies, the ordinary way or as <paramref name="how"/> says, and tells how much mana went into it.</summary>
    static int Spend(Game game, ObjectId id, string how = null, PlayerId? by = null, bool settle = true)
    {
        var way = Ways(game, id, by).First(x => Is(x, how));
        var before = Pool(game, by);
        game.Take(way, by ?? P0);
        var spent = before - Pool(game, by);
        if (settle)
            Settle(game);
        return spent;
    }

    static int Spend(Game game, string card, PlayerId? by = null, bool settle = true) => Spend(game, InHand(game, card, by), null, by, settle);

    static ObjectId InHand(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Hand);

    static ObjectId Buried(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Graveyard);

    static bool Castable(Game game, string card, PlayerId? by = null) => CanCast(game, InHand(game, card, by), by);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string HandNames(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string Shapes(Game game, PlayerId? of = null) => string.Join(",", Tokens(game, of).Select(x => PT(game, x.Id)));

    /// <summary>A game in the main phase of the opponent's turn.</summary>
    static Game Theirs(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = Start(first, second);
        Next(game, P1);
        return game;
    }

    static Do Kick(bool kicked, string wants = "", int? number = null) => new(wants, kicked ? null : "kicker", number);

    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Legend(string name) => Creature(name) with { Supertypes = ["Legendary"] };

    /// <summary>The top of the stack resolves, and what that triggers goes on the stack.</summary>
    static void Resolve(Game game)
    {
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    static void UntapStep(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
    }

    [Fact]
    public void Increasing_Ambition_finds_one_card_from_the_hand_and_two_from_the_graveyard()
    {
        var game = Start(new Do("Lightning Bolt|Shock|Opt"));
        foreach (var name in new[] { "Opt", "Shock", "Lightning Bolt" })
            Top(game, name);
        var ambition = InHand(game, "Increasing Ambition");
        Assert.Equal((5, "Lightning Bolt", 42), (Spend(game, ambition), HandNames(game), Library(game)));
        Assert.Equal((8, "Lightning Bolt,Opt,Shock", 40, Zone.Exile), (Spend(game, ambition, "with flashback"), HandNames(game), Library(game), In(game, ambition)));
    }

    [Theory]
    [InlineData(false, 3, Zone.Graveyard, Zone.Graveyard)]
    [InlineData(true, 5, Zone.Battlefield, Zone.Exile)]
    public void Sevinnes_Reclamation_returns_one_and_from_the_graveyard_its_copy_a_second_but_no_third(bool flashback, int mana, Zone second, Zone spell)
    {
        var game = Start(new Do("Serra Angel|First|Second|Third"));
        var angel = Buried(game, "Serra Angel");
        var ids = new[] { "First", "Second", "Third" }.Select(x => Put(game, Creature(x, cost: "{2}{G}"), P0, Zone.Graveyard)).ToArray();
        var reclamation = Put(game, "Sevinne's Reclamation", zone: flashback ? Zone.Graveyard : Zone.Hand);
        Assert.Equal(mana, Spend(game, reclamation, flashback ? "with flashback" : null));
        Assert.Equal($"Battlefield,{second},Graveyard,Graveyard,{spell}", Zones(game, [.. ids, angel, reclamation]));
    }

    [Fact]
    public void Retrieve_the_Esper_makes_a_robot_and_from_the_graveyard_a_bigger_one()
    {
        var game = Start();
        var retrieve = InHand(game, "Retrieve the Esper");
        Assert.Equal((4, "3/3"), (Spend(game, retrieve), Shapes(game)));
        var robot = Now(game, Tokens(game)[0].Id);
        Assert.Equal("Artifact,Creature Robot,Warrior Blue", $"{string.Join(",", robot.Types.Order())} {string.Join(",", robot.Subtypes.Order())} {string.Join(",", robot.Colors)}");
        Assert.Equal((6, "3/3,5/5", Zone.Exile), (Spend(game, retrieve, "with flashback"), Shapes(game), In(game, retrieve)));
    }

    [Fact]
    public void Twinned_Vision_draws_one_from_the_hand_and_two_instead_from_the_graveyard()
    {
        var game = Start();
        var vision = InHand(game, "Twinned Vision");
        Assert.Equal((2, 1), (Spend(game, vision), Hand(game)));
        Assert.Equal((3, 2, Zone.Exile, 1), (Spend(game, vision, "with flashback"), Hand(game), In(game, vision), game.State.Player(P0).Graveyard.Count));
    }

    [Fact]
    public void Antiquities_on_the_Loose_from_the_graveyard_strengthens_every_spirit_of_yours()
    {
        var game = Start();
        var mine = Put(game, Creature("Old Spirit", type: "Spirit"), P0);
        var theirs = Put(game, Creature("Their Spirit", type: "Spirit"), P1);
        var bear = Put(game, Bear, P0);
        var loose = InHand(game, "Antiquities on the Loose");
        Assert.Equal((3, "2/2,2/2", 0), (Spend(game, loose), Shapes(game), Counters(game, mine)));
        Assert.Equal((6, "3/3,3/3,3/3,3/3", 1, 0, 0), (Spend(game, loose, "with flashback"), Shapes(game), Counters(game, mine), Counters(game, theirs), Counters(game, bear)));
    }

    [Fact]
    public void Otterball_Antics_gives_a_counter_to_the_otter_cast_from_the_graveyard()
    {
        var game = Start();
        var antics = InHand(game, "Otterball Antics");
        Assert.Equal((2, "1/1"), (Spend(game, antics), Shapes(game)));
        Assert.Equal((4, "2/2,2/2"), (Spend(game, antics, "with flashback"), Shapes(game)));
        Assert.Equal("0,1", string.Join(",", Tokens(game).Select(x => Counters(game, x.Id))));
        Cast(game, "Opt");
        Assert.Equal("3/3,3/3", Shapes(game));
    }

    [Theory]
    [InlineData("hand", 3, 2)]
    [InlineData("foretold", 6, 5)]
    [InlineData("exile", 3, 5)]
    public void Delayed_Blast_Fireball_deals_five_from_exile_however_it_came_there(string from, int mana, int damage)
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Creature("Mine", 9, 9), P0), Put(game, Creature("Theirs", 9, 9), P1));
        var ball = from == "exile" ? Top(game, "Delayed Blast Fireball") : InHand(game, "Delayed Blast Fireball");
        if (from == "exile")
            Cast(game, "Light Up the Stage");
        else if (from == "foretold")
        {
            Assert.Equal((2, Zone.Exile, true), (Spend(game, ball, "foretell"), In(game, ball), game.State.Object(ball).FaceDown));
            Assert.False(Offered(game, ball, "foretold"));
            Next(game, P1);
        }
        Assert.Equal(mana, Spend(game, ball, from == "foretold" ? "foretold" : null));
        Assert.Equal((0, damage, 20, 20 - damage), (Damage(game, mine), Damage(game, theirs), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, 17)]
    [InlineData(true, 20)]
    public void Ultimate_Magic_Holy_also_prevents_all_damage_to_you_from_exile(bool foretold, int life)
    {
        var game = Start();
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        var holy = InHand(game, "Ultimate Magic: Holy");
        if (foretold)
        {
            Assert.Equal(2, Spend(game, holy, "foretell"));
            Next(game, P1);
        }
        Assert.Equal(3, Spend(game, holy, foretold ? "foretold" : null));
        Hit(game, foe, P0, 3);
        Hit(game, foe, mine, 5);
        Assert.Equal((life, 5, Zone.Battlefield, false), (Life(game), Damage(game, mine), In(game, mine), Has(game, foe, "Indestructible")));
        Next(game, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal((life - 1, false), (Life(game), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Ertais_Trickery_counters_only_a_kicked_spell(bool kicked, int drawn)
    {
        var game = Theirs(null, Kick(kicked));
        Cast(game, "Field Research", P1, settle: false);
        Assert.Equal((1, drawn), (Spend(game, "Ertai's Trickery"), Hand(game, P1)));
    }

    [Theory]
    [InlineData(false, 6, "")]
    [InlineData(true, 5, "8/8")]
    public void Crush_of_Tentacles_returns_everything_and_surged_leaves_an_octopus(bool surge, int mana, string tokens)
    {
        var game = Start();
        var crush = InHand(game, "Crush of Tentacles");
        Assert.False(Offered(game, crush, "with surge"));
        var (mine, theirs, relic, land) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Relic, P1), Put(game, "Forest"));
        Cast(game, "Dragon Fodder");
        Assert.Equal((mana, tokens), (Spend(game, crush, surge ? "with surge" : null), Shapes(game)));
        Assert.Equal("Hand,Hand,Hand,Battlefield", Zones(game, mine, theirs, relic, land));
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Rogue", true)]
    [InlineData("Bear", false)]
    public void Morsel_Theft_draws_a_card_when_prowled_after_a_rogues_hit(string type, bool prowl)
    {
        var game = Start(new Do("P1"));
        var (thief, theft) = (Put(game, Creature("Thief", type: type), P0), InHand(game, "Morsel Theft"));
        Assert.False(Offered(game, theft, "with prowl"));
        Fight(game, [thief]);
        Begin(game, Step.Main2);
        Assert.Equal(prowl, Offered(game, theft, "with prowl"));
        Assert.Equal((prowl ? 2 : 4, 23, 15, prowl ? 1 : 0), (Spend(game, theft, prowl ? "with prowl" : null), Life(game), Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2, 17, Zone.Hand)]
    [InlineData(false, 4, 18, Zone.Battlefield)]
    public void The_Last_Ronins_Technique_sneaked_in_has_its_tokens_attacking(bool sneak, int mana, int life, Zone back)
    {
        var game = Start();
        var (free, held, foe) = (Put(game, Creature("Free"), P0), Put(game, Creature("Held"), P0), Put(game, Creature("Foe", 0, 9), P1));
        var technique = InHand(game, "The Last Ronin's Technique");
        Assert.False(Offered(game, technique, "with sneak"));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [free, held], (foe, held));
        Assert.Equal((mana, back, Zone.Battlefield), (Spend(game, technique, sneak ? "with sneak" : null), In(game, free), In(game, held)));
        Assert.All(Tokens(game), x => Assert.Equal((sneak, "Ninja,Spirit,Turtle"), (x.Tapped, string.Join(",", Now(game, x.Id).Subtypes.Order()))));
        Combat(game, Step.CombatDamage, [free, held], (foe, held));
        Assert.Equal(("1/1,1/1,1/1", life), (Shapes(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1, 22)]
    [InlineData(false, 0, 20)]
    public void Requiting_Hex_gains_life_if_you_blighted(bool blight, int counters, int life)
    {
        var game = Start(new Do("Foe", blight ? null : "additional cost"));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Assert.Equal((1, counters, life, Zone.Graveyard), (Spend(game, "Requiting Hex"), Counters(game, mine, "-1/-1"), Life(game), In(game, foe)));
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{2}{G}", false)]
    public void Requiting_Hex_needs_a_creature_of_mana_value_two_or_less(string cost, bool castable)
    {
        var game = Start();
        Put(game, Creature("Foe", cost: cost), P1);
        Assert.Equal(castable, Castable(game, "Requiting Hex"));
    }

    [Theory]
    [InlineData(2, null, true)]
    [InlineData(3, null, false)]
    [InlineData(4, 4, true)]
    [InlineData(5, 4, false)]
    [InlineData(2, 1, false)]
    public void Welcome_to_the_Fold_takes_toughness_two_or_with_madness_x(int toughness, int? x, bool taken)
    {
        var game = Start(new Do("Victim", number: x));
        var victim = Put(game, Creature("Victim", 1, toughness), P1);
        var fold = InHand(game, "Welcome to the Fold");
        if (x is null)
            Assert.Equal(4, Spend(game, fold));
        else
            Use(game, Put(game, "Wild Mongrel"));
        Next(game, P1);
        Assert.Equal((taken ? P0 : P1, Zone.Graveyard), (Controller(game, victim), In(game, fold)));
    }

    [Theory]
    [InlineData(true, 1, 4)]
    [InlineData(false, 0, 2)]
    public void Cinder_Strike_deals_four_instead_if_you_blighted(bool blight, int counters, int damage)
    {
        var game = Start(new Do("Foe", blight ? null : "additional cost"));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe", 2, 9), P1));
        Assert.Equal((1, counters, damage), (Spend(game, "Cinder Strike"), Counters(game, mine, "-1/-1"), Damage(game, foe)));
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(2, 2)]
    [InlineData(5, 5)]
    [InlineData(0, 0)]
    public void From_Under_the_Floorboards_makes_three_zombies_or_with_madness_x(int? x, int count)
    {
        var game = Start(new Do(number: x));
        var boards = InHand(game, "From Under the Floorboards");
        if (x is null)
            Assert.Equal(5, Spend(game, boards));
        else
            Use(game, Put(game, "Wild Mongrel"));
        Assert.Equal((count, 20 + count, Zone.Graveyard), (Tokens(game).Count, Life(game), In(game, boards)));
        Assert.All(Tokens(game), t => Assert.Equal((true, "2/2", true), (t.Tapped, PT(game, t.Id), Now(game, t.Id).Subtypes.Contains("Zombie"))));
    }

    [Theory]
    [InlineData(true, Zone.Hand, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield, Zone.Battlefield)]
    public void Rushing_River_returns_another_if_a_land_was_sacrificed(bool kicked, Zone second, Zone forest)
    {
        var game = Start(Kick(kicked, "One|Two"));
        var (one, two, land) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1), Put(game, "Forest"));
        Assert.Equal((3, $"Hand,{second},{forest}"), (Spend(game, "Rushing River"), Zones(game, one, two, land)));
    }

    [Theory]
    [InlineData(true, 3, Zone.Hand)]
    [InlineData(false, 1, Zone.Graveyard)]
    public void Urborg_Repossession_kicked_returns_another_permanent_card_too(bool kicked, int mana, Zone second)
    {
        var game = Start(Kick(kicked, "Shock|Test Bear|Relic"));
        var (bear, relic, shock) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Relic, P0, Zone.Graveyard), Buried(game, "Shock"));
        Assert.Equal((mana, $"Hand,{second},Graveyard", 22), (Spend(game, "Urborg Repossession"), Zones(game, bear, relic, shock), Life(game)));
    }

    [Theory]
    [InlineData(true, 2, 20)]
    [InlineData(false, 1, 18)]
    public void Orims_Chant_silences_a_player_and_kicked_stops_all_attacks(bool kicked, int mana, int life)
    {
        var game = Start(Kick(kicked, "P1"));
        var (bear, shock) = (Put(game, Bear, P0), InHand(game, "Shock", P1));
        Assert.True(CanCast(game, shock, P1));
        Assert.Equal((mana, false, true), (Spend(game, "Orim's Chant"), CanCast(game, shock, P1), Castable(game, "Shock")));
        Fight(game, [bear]);
        Assert.Equal(life, Life(game, P1));
        UntapStep(game, P0);
        Assert.True(CanCast(game, shock, P1));
        Fight(game, [bear]);
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Crossover_Collaboration_lends_two_cards_and_with_teamwork_makes_a_treasure(int power, bool teamwork)
    {
        var game = Start();
        var hero = Put(game, Creature("Hero", power), P0);
        var (shock, forest) = (Top(game, "Shock"), Top(game, "Forest"));
        Assert.Equal((3, teamwork, teamwork ? 1 : 0), (Spend(game, "Crossover Collaboration"), Tapped(game, hero), On(game, "Treasure")));
        Assert.Equal((Zone.Exile, true, true), (In(game, shock), CanCast(game, shock), CanCast(game, forest)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((true, true), (CanCast(game, shock), CanCast(game, forest)));
        Next(game, P1);
        Assert.False(CanCast(game, shock));
    }

    [Theory]
    [InlineData(true, 6, 16)]
    [InlineData(false, 4, 20)]
    public void Agonizing_Demise_kicked_also_burns_the_controller_for_the_power(bool kicked, int mana, int life)
    {
        var game = Start(Kick(kicked));
        var troll = Put(game, "Cudgel Troll", P1);
        Use(game, troll, "", P1);
        Assert.Equal((mana, Zone.Graveyard, life, 20), (Spend(game, "Agonizing Demise"), In(game, troll), Life(game, P1), Life(game)));
        Put(game, Creature("Shade", cost: "{B}"), P1);
        Assert.False(Castable(game, "Agonizing Demise"));
    }

    [Theory]
    [InlineData("Goblin", "Victim", 16)]
    [InlineData("Relic", "Victim", 16)]
    [InlineData("Goblin", "Goblin", 16)]
    [InlineData("", "Victim", 20)]
    public void Goblin_Barrage_kicked_also_hits_a_player_even_if_its_goblin_target_paid_for_it(string kick, string target, int life)
    {
        var game = Start(new Do($"{target}|P1", kick == "" ? "kicker" : null));
        var fodder = kick == "Relic" ? Put(game, Relic, P0) : Put(game, Creature("Goblin", type: "Goblin"), P0);
        var victim = Put(game, Creature("Victim", 2, 9), P1);
        Assert.Equal((4, life, target == "Victim" ? 4 : 0, kick == "" ? Zone.Battlefield : Zone.Graveyard), (Spend(game, "Goblin Barrage"), Life(game, P1), Damage(game, victim), In(game, fodder)));
    }

    [Theory]
    [InlineData(true, 4, 17)]
    [InlineData(false, 3, 20)]
    public void Aggressive_Sabotage_kicked_burns_as_well(bool kicked, int mana, int life)
    {
        var game = Start(Kick(kicked, "P1"));
        foreach (var name in new[] { "Opt", "Shock", "Murder" })
            InHand(game, name, P1);
        Assert.Equal((mana, 1, life), (Spend(game, "Aggressive Sabotage"), Hand(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 7, Zone.Graveyard)]
    [InlineData(false, 4, Zone.Battlefield)]
    public void In_Thrall_to_the_Pit_kicked_sacrifices_what_it_borrowed(bool kicked, int mana, Zone after)
    {
        var game = Start(Kick(kicked, "Victim"));
        var victim = Put(game, Creature("Victim"), P1);
        game.Emit(new Tapped(victim));
        Assert.Equal((mana, P0, false, true), (Spend(game, "In Thrall to the Pit"), Controller(game, victim), Tapped(game, victim), Has(game, victim, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(after, In(game, victim));
        Next(game, P1);
        Assert.Equal((P1, false), (Controller(game, victim), Has(game, victim, "Haste")));
    }

    [Theory]
    [InlineData(true, 5, 1)]
    [InlineData(false, 3, 2)]
    public void Phyrexian_Espionage_kicked_has_the_opponent_discard(bool kicked, int mana, int left)
    {
        var game = Start(Kick(kicked));
        InHand(game, "Opt", P1);
        InHand(game, "Shock", P1);
        Assert.Equal((mana, 2, left), (Spend(game, "Phyrexian Espionage"), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(5, 3, 5)]
    [InlineData(4, 1, 7)]
    public void Earths_Mightiest_Heroes_puts_one_creature_or_with_teamwork_all_of_them(int power, int entered, int buried)
    {
        var game = Start();
        var leader = Put(game, Creature("Leader", power), P0);
        var ninth = Top(game, Creature("Ninth"));
        foreach (var name in new[] { "Shock", "Opt", "Murder", "Forest", "Relic" })
            Top(game, name == "Relic" ? Relic : Named(name));
        var ids = new[] { "Able", "Baker", "Charlie" }.Select(x => Top(game, Creature(x))).ToArray();
        Assert.Equal((6, entered, power == 5), (Spend(game, "Earth's Mightiest Heroes"), ids.Count(x => In(game, x) == Zone.Battlefield), Tapped(game, leader)));
        Assert.Equal((buried + 1, Zone.Library, 41), (game.State.Player(P0).Graveyard.Count, In(game, ninth), Library(game)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Ronas_Vortex_returns_it_to_its_owner_or_kicked_to_the_bottom_of_their_library(bool kicked, bool stolen)
    {
        var game = Theirs(Kick(kicked), new Do("Victim"));
        Assert.False(Castable(game, "Rona's Vortex"));
        var owner = stolen ? P0 : P1;
        var victim = Put(game, Creature("Victim"), owner);
        if (stolen)
        {
            Assert.False(Castable(game, "Rona's Vortex"));
            Cast(game, "Act of Treason", P1);
        }
        Assert.Equal((kicked ? 4 : 1, kicked ? Zone.Library : Zone.Hand), (Spend(game, "Rona's Vortex"), In(game, victim)));
        Assert.Equal(victim, kicked ? game.State.Player(owner).Library[^1] : game.State.Player(owner).Hand[^1]);
    }

    [Theory]
    [InlineData("Opt", 1, true)]
    [InlineData("Divination", 1, false)]
    [InlineData("Divination", 2, true)]
    public void Highly_Illogical_kicked_counters_any_spell(string spell, int each, bool offered)
    {
        var game = Theirs();
        Cast(game, spell, P1, settle: false);
        var illogical = InHand(game, "Highly Illogical");
        Mana(game, each);
        game.Emit(new PriorityGiven(P0));
        var way = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == illogical);
        Assert.Equal(offered, way is not null);
        if (way is not null)
            game.Take(way, P0);
        Settle(game);
        Assert.Equal((offered ? 0 : 2, each * 5 - (offered ? each * 2 : 0)), (Hand(game, P1), Pool(game)));
    }

    [Fact]
    public void Starnheim_Unleashed_makes_an_angel_or_foretold_x()
    {
        var game = Start(new Do(number: 3));
        var (first, second) = (InHand(game, "Starnheim Unleashed"), InHand(game, "Starnheim Unleashed"));
        Assert.Equal((4, "4/4"), (Spend(game, first), Shapes(game)));
        Assert.Equal((true, true), (Has(game, Tokens(game)[0].Id, "Flying"), Has(game, Tokens(game)[0].Id, "Vigilance")));
        Assert.Equal(2, Spend(game, second, "foretell"));
        Next(game, P1);
        Assert.False(Offered(game, second, "foretold"));
        Next(game, P0);
        Assert.Equal((7, "4/4,4/4,4/4,4/4"), (Spend(game, second, "foretold"), Shapes(game)));
    }

    [Fact]
    public void Fight_with_Fire_burns_a_creature_or_kicked_divides_ten()
    {
        var game = Start(Kick(false, "P1|Victim"));
        var victim = Put(game, Creature("Victim", 2, 12), P1);
        Assert.Equal((3, 5, 20), (Spend(game, "Fight with Fire"), Damage(game, victim), Life(game, P1)));

        game = Start(new Do("P1|Victim|Mine", number: 4));
        var mine = Put(game, Creature("Mine", 2, 12), P0);
        victim = Put(game, Creature("Victim", 2, 12), P1);
        Assert.Equal(9, Spend(game, "Fight with Fire"));
        var shares = new[] { 20 - Life(game, P1), Damage(game, victim), Damage(game, mine) };
        Assert.True(shares.Sum() == 10 && shares.All(x => x > 0), string.Join(",", shares));
    }

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(false, 2, 1)]
    public void Cinderclasm_deals_one_or_kicked_two_to_each_creature(bool kicked, int mana, int damage)
    {
        var game = Start(Kick(kicked));
        var (mine, theirs) = (Put(game, Creature("Mine", 9, 9), P0), Put(game, Creature("Theirs", 9, 9), P1));
        Assert.Equal((mana, damage, damage, 20), (Spend(game, "Cinderclasm"), Damage(game, mine), Damage(game, theirs), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 4, 4)]
    [InlineData(false, 2, 1)]
    public void Canopy_Surge_hits_fliers_and_players(bool kicked, int mana, int damage)
    {
        var game = Start(Kick(kicked));
        var (dragon, bear) = (Put(game, "Shivan Dragon", P1), Put(game, Bear, P1));
        Assert.Equal((mana, damage, 0, 20 - damage, 20 - damage), (Spend(game, "Canopy Surge"), Damage(game, dragon), Damage(game, bear), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public void Bog_Down_takes_three_cards_if_two_lands_were_sacrificed(int lands, int left)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < lands; i++)
            Put(game, "Forest");
        for (var i = 0; i < 4; i++)
            InHand(game, "Opt", P1);
        Assert.Equal((3, left, lands == 2 ? 0 : 1), (Spend(game, "Bog Down"), Hand(game, P1), On(game, "Forest")));
    }

    [Theory]
    [InlineData(true, 6, 3)]
    [InlineData(false, 3, 2)]
    public void Field_Research_draws_two_or_kicked_three(bool kicked, int mana, int drawn)
    {
        var game = Start(Kick(kicked));
        Assert.Equal((mana, drawn), (Spend(game, "Field Research"), Hand(game)));
    }

    [Theory]
    [InlineData(true, 4, "Exile,Battlefield,Battlefield")]
    [InlineData(false, 2, "Battlefield,Exile,Battlefield")]
    public void Tear_Asunder_kicked_exiles_any_nonland_permanent(bool kicked, int mana, string zones)
    {
        var game = Start(Kick(kicked, "Forest|Test Bear|Relic"));
        var (bear, relic, land) = (Put(game, Bear, P1), Put(game, Relic, P1), Put(game, "Forest", P1));
        Assert.Equal((mana, zones), (Spend(game, "Tear Asunder"), Zones(game, bear, relic, land)));
    }

    [Theory]
    [InlineData(true, 6, 20)]
    [InlineData(false, 2, 33)]
    public void Maddening_Cacophony_mills_eight_or_kicked_half_rounded_up(bool kicked, int mana, int left)
    {
        var game = Start(Kick(kicked));
        Top(game, "Plains", P1);
        Assert.Equal((mana, left, 40), (Spend(game, "Maddening Cacophony"), Library(game, P1), Library(game)));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    public void Galadriels_Dismissal_phases_out_one_creature_or_kicked_all_of_a_player(bool kicked, int mana)
    {
        var game = Start(Kick(kicked, "Able|P1"));
        var (able, baker, mine) = (Put(game, Creature("Able"), P1), Put(game, Creature("Baker"), P1), Put(game, Bear, P0));
        var pacifism = Cast(game, "Pacifism");
        bool Gone(ObjectId id) => game.State.Object(id).PhasedOut;
        Assert.Equal(mana, Spend(game, "Galadriel's Dismissal"));
        Assert.Equal((true, kicked, false, true), (Gone(able), Gone(baker), Gone(mine), Gone(pacifism)));
        UntapStep(game, P1);
        Assert.Equal((false, false, false), (Gone(able), Gone(baker), Gone(pacifism)));
        Assert.Equal(able, game.State.Object(pacifism).AttachedTo);
    }

    [Theory]
    [InlineData("P0", true, 2, 1)]
    [InlineData("P0", false, 1, 3)]
    [InlineData("Mine", true, 2, 1)]
    [InlineData("Mine", false, 1, 3)]
    public void Orims_Touch_prevents_the_next_two_or_kicked_four(string target, bool kicked, int mana, int through)
    {
        var game = Start(Kick(kicked, target));
        var (mine, foe) = (Put(game, Creature("Mine", 2, 9), P0), Put(game, Bear, P1));
        Assert.Equal(mana, Spend(game, "Orim's Touch"));
        foreach (var amount in new[] { 3, 2 })
        {
            Hit(game, foe, P0, amount);
            Hit(game, foe, mine, amount);
        }
        Assert.Equal(target == "P0" ? (through, 5) : (5, through), (20 - Life(game), Damage(game, mine)));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    public void Divine_Resilience_kicked_protects_any_number(bool kicked, int mana)
    {
        var game = Start(Kick(kicked, "Foe|Able|Baker"));
        var ids = new[] { "Able", "Baker", "Charlie" }.Select(x => Put(game, Creature(x), P0)).Append(Put(game, Creature("Foe"), P1)).ToArray();
        Assert.Equal((mana, $"True,{kicked},False,False"), (Spend(game, "Divine Resilience"), string.Join(",", ids.Select(x => Has(game, x, "Indestructible")))));
        Next(game, P1);
        Assert.False(Has(game, ids[0], "Indestructible"));
    }

    [Theory]
    [InlineData(true, 8, 2)]
    [InlineData(false, 4, 1)]
    public void Wild_Onslaught_puts_one_counter_on_each_or_kicked_two(bool kicked, int mana, int counters)
    {
        var game = Start(Kick(kicked));
        var (able, baker, foe) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        Assert.Equal((mana, counters, counters, 0), (Spend(game, "Wild Onslaught"), Counters(game, able), Counters(game, baker), Counters(game, foe)));
    }

    [Theory]
    [InlineData(true, true, 4, "Forest,Honden of Cleansing Fire")]
    [InlineData(true, false, 4, "Forest")]
    [InlineData(false, true, 2, "Forest")]
    public void Aangs_Journey_kicked_finds_a_shrine_as_well(bool kicked, bool shrine, int mana, string found)
    {
        var game = Start(Kick(kicked, "Honden of Cleansing Fire|Forest"));
        if (shrine)
            Top(game, "Honden of Cleansing Fire");
        Assert.Equal((mana, found, 22), (Spend(game, "Aang's Journey"), HandNames(game), Life(game)));
    }

    [Theory]
    [InlineData(2, "Exile,Battlefield", 23)]
    [InlineData(1, "Battlefield,Exile", 20)]
    public void Cruel_Alliance_with_teamwork_exiles_any_creature_and_gains_life(int power, string zones, int life)
    {
        var game = Start(new Do("Big|Small"));
        Put(game, Creature("Friend", power), P0);
        var (big, small) = (Put(game, Creature("Big", cost: "{3}{G}"), P1), Put(game, Creature("Small", cost: "{2}{G}"), P1));
        Assert.Equal((3, zones, life), (Spend(game, "Cruel Alliance"), Zones(game, big, small), Life(game)));
    }

    [Theory]
    [InlineData(true, 3, "6/6")]
    [InlineData(false, 2, "5/5")]
    public void Colossal_Growth_kicked_gives_more_instead_with_trample_and_haste(bool kicked, int mana, string size)
    {
        var game = Start(Kick(kicked));
        var bear = Put(game, Bear, P0);
        Assert.Equal((mana, size, kicked, kicked), (Spend(game, "Colossal Growth"), PT(game, bear), Has(game, bear, "Trample"), Has(game, bear, "Haste")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Trample")));
    }

    [Theory]
    [InlineData(true, 3, 20)]
    [InlineData(false, 1, 17)]
    public void Timely_Interference_kicked_forces_a_block(bool kicked, int mana, int life)
    {
        var game = Start(Kick(kicked, "Foe"));
        var (attacker, foe) = (Put(game, Creature("Attacker", 3, 3), P0), Put(game, Creature("Foe"), P1));
        Assert.Equal((mana, "1/2", 1), (Spend(game, "Timely Interference"), PT(game, foe), Hand(game)));
        Fight(game, [attacker]);
        Assert.Equal((life, kicked ? 1 : 0), (Life(game, P1), Damage(game, attacker)));
    }

    [Theory]
    [InlineData(true, 3, 1)]
    [InlineData(false, 2, 0)]
    public void Joint_Exploration_kicked_puts_a_land_from_the_hand_down(bool kicked, int mana, int lands)
    {
        var game = Start(Kick(kicked, "Mountain"));
        var mountain = InHand(game, "Mountain");
        Assert.Equal((mana, lands, 2 - lands), (Spend(game, "Joint Exploration"), On(game, "Mountain"), Hand(game)));
        Assert.False(Tapped(game, mountain));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Falling_Timber_prevents_the_combat_damage_of_one_or_kicked_two_creatures(bool kicked, int life)
    {
        var game = Theirs(Kick(kicked, "Able|Baker"));
        Put(game, "Forest");
        ObjectId[] foes = [Put(game, Creature("Able", 3), P1), Put(game, Creature("Baker"), P1)];
        Combat(game, Step.BeginCombat, foes);
        Combat(game, Step.DeclareAttackers, foes);
        Assert.Equal((3, kicked ? 0 : 1), (Spend(game, "Falling Timber"), On(game, "Forest")));
        Combat(game, Step.DeclareBlockers, foes);
        Combat(game, Step.CombatDamage, foes);
        Assert.Equal(life, Life(game));
        Hit(game, foes[0], P0, 1, combat: false);
        Assert.Equal(life - 1, Life(game));
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 4)]
    public void Heroic_Charge_kicked_gives_trample_as_well(bool kicked, int mana)
    {
        var game = Start(Kick(kicked));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Assert.Equal((mana, "4/3", kicked, "2/2", false), (Spend(game, "Heroic Charge"), PT(game, mine), Has(game, mine, "Trample"), PT(game, foe), Has(game, foe, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData(true, 4, "5/5")]
    [InlineData(false, 3, "3/3")]
    public void Strength_of_Night_kicked_gives_zombies_two_more(bool kicked, int mana, string zombies)
    {
        var game = Start(Kick(kicked));
        var (bear, zombie, foe) = (Put(game, Bear, P0), Put(game, Creature("Zombie", type: "Zombie"), P0), Put(game, Creature("Foe", type: "Zombie"), P1));
        Assert.Equal((mana, "3/3", zombies, "2/2"), (Spend(game, "Strength of Night"), PT(game, bear), PT(game, zombie), PT(game, foe)));
    }

    [Theory]
    [InlineData(true, 9, "14/1")]
    [InlineData(false, 4, "7/1")]
    public void Elemental_Appeal_makes_an_elemental_for_the_turn(bool kicked, int mana, string size)
    {
        var game = Start(Kick(kicked));
        Assert.Equal((mana, size), (Spend(game, "Elemental Appeal"), Shapes(game)));
        var token = Tokens(game)[0].Id;
        Assert.Equal((true, true), (Has(game, token, "Trample"), Has(game, token, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true, 4, "5/5")]
    [InlineData(false, 2, "7/7")]
    public void Tribute_to_Urborg_kicked_counts_your_instants_and_sorceries(bool kicked, int mana, string size)
    {
        var game = Start(Kick(kicked));
        foreach (var name in new[] { "Shock", "Divination", "Serra Angel" })
            Buried(game, name);
        Buried(game, "Shock", P1);
        var victim = Put(game, Creature("Victim", 9, 9), P1);
        Assert.Equal((mana, size), (Spend(game, "Tribute to Urborg"), PT(game, victim)));
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 4)]
    public void Molten_Disaster_kicked_cant_be_answered(bool kicked, int mana)
    {
        var game = Start(Kick(kicked, number: 2));
        var (ground, flier, pinger, shock) = (Put(game, Creature("Ground", 9, 9), P0), Put(game, "Shivan Dragon", P1), Put(game, "Prodigal Sorcerer", P1), InHand(game, "Shock", P1));
        Assert.Equal((mana, !kicked, kicked ? 0 : 1), (Spend(game, "Molten Disaster", settle: false), CanCast(game, shock, P1), Abilities(game, pinger, P1).Count));
        Settle(game);
        Assert.Equal((2, 0, Zone.Graveyard, 18, 18, true), (Damage(game, ground), Damage(game, flier), In(game, pinger), Life(game), Life(game, P1), CanCast(game, shock, P1)));
    }

    [Theory]
    [InlineData(true, 4, Zone.Battlefield)]
    [InlineData(false, 3, Zone.Graveyard)]
    public void Choking_Miasma_kicked_saves_a_creature_of_yours_first(bool kicked, int mana, Zone zone)
    {
        var game = Start(Kick(kicked));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe", 3, 3), P1));
        Assert.Equal((mana, zone, "1/1"), (Spend(game, "Choking Miasma"), In(game, mine), PT(game, foe)));
        if (kicked)
            Assert.Equal(("1/1", 1), (PT(game, mine), Counters(game, mine)));
    }

    [Theory]
    [InlineData(true, 4, "5/5", "3/3")]
    [InlineData(false, 1, "4/4", "2/2")]
    public void Strength_of_the_Coalition_kicked_puts_a_counter_on_each_of_yours(bool kicked, int mana, string target, string other)
    {
        var game = Start(Kick(kicked, "Foe|Able"));
        var (able, baker, foe) = (Put(game, Creature("Able"), P0), Put(game, Creature("Baker"), P0), Put(game, Creature("Foe"), P1));
        Assert.Equal((mana, target, other, "2/2"), (Spend(game, "Strength of the Coalition"), PT(game, able), PT(game, baker), PT(game, foe)));
    }

    [Theory]
    [InlineData(true, "5/5", "3/3")]
    [InlineData(false, "4/4", "2/2")]
    public void Beast_Mode_with_teamwork_leaves_a_counter(bool teamwork, string now, string later)
    {
        var game = Start(new Do(no: teamwork ? null : "teamwork"));
        var bear = Put(game, Bear, P0);
        Assert.Equal((2, now, true, teamwork), (Spend(game, "Beast Mode"), PT(game, bear), Has(game, bear, "Trample"), Tapped(game, bear)));
        Next(game, P1);
        Assert.Equal((later, false), (PT(game, bear), Has(game, bear, "Trample")));
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 3)]
    public void Stall_for_Time_kicked_keeps_them_tapped_through_the_next_untap_step(bool kicked, int mana)
    {
        var game = Start(Kick(kicked, "Able|Baker"));
        var (able, baker, other) = (Put(game, Creature("Able"), P1), Put(game, Creature("Baker"), P1), Put(game, Creature("Charlie"), P1));
        Assert.Equal((mana, 1, true, true, false), (Spend(game, "Stall for Time"), Hand(game), Tapped(game, able), Tapped(game, baker), Tapped(game, other)));
        Assert.Equal(kicked ? 1 : 0, Counters(game, baker, "stun"));
        UntapStep(game, P1);
        Assert.Equal((kicked, kicked, 0), (Tapped(game, able), Tapped(game, baker), Counters(game, able, "stun")));
        UntapStep(game, P1);
        Assert.False(Tapped(game, able));
    }

    [Theory]
    [InlineData("Grow from the Ashes", true, 5, 2)]
    [InlineData("Grow from the Ashes", false, 3, 1)]
    [InlineData("Primal Growth", true, 3, 2)]
    [InlineData("Primal Growth", false, 3, 1)]
    public void Grow_from_the_Ashes_and_Primal_Growth_kicked_find_two_lands(string card, bool kicked, int mana, int lands)
    {
        var game = Start(Kick(kicked));
        var bear = Put(game, Bear, P0);
        Assert.Equal((mana, lands, 40 - lands), (Spend(game, card), On(game, "Forest"), Library(game)));
        Assert.Equal(card == "Primal Growth" && kicked ? Zone.Graveyard : Zone.Battlefield, In(game, bear));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Tapped);
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    public void Jets_Brainwashing_stops_a_block_or_kicked_borrows_the_creature(bool kicked, int mana)
    {
        var game = Start(Kick(kicked, "Foe"));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        game.Emit(new Tapped(foe));
        Assert.Equal((mana, kicked ? P0 : P1, !kicked, kicked), (Spend(game, "Jet's Brainwashing"), Controller(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        game.Emit(new Untapped(foe));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Use(game, game.Find("Clue").Id);
        Assert.Equal((1, 0), (Hand(game), On(game, "Clue")));
        Next(game, P1);
        Assert.Equal(P1, Controller(game, foe));
    }

    [Fact]
    public void Virtue_of_Knowledge_doubles_only_your_permanents_triggers_of_something_entering()
    {
        var game = Theirs();
        Assert.False(Castable(game, "Virtue of Knowledge // Vantress Visions"));
        game = Start();
        Assert.Equal(5, Spend(game, "Virtue of Knowledge // Vantress Visions"));
        Cast(game, "Elvish Visionary");
        Assert.Equal(2, Hand(game));
        Put(game, "Soul Warden");
        Next(game, P1);
        Cast(game, "Elvish Visionary", P1);
        Assert.Equal((22, 1), (Life(game), Hand(game, P1)));
    }

    [Fact]
    public void Vantress_Visions_copies_your_ability_with_a_new_target_and_goes_on_an_adventure()
    {
        var game = Start(new InTurn("P1", "", "Victim"));
        var (pinger, victim) = (Put(game, "Prodigal Sorcerer"), Put(game, Creature("Victim", 2, 9), P1));
        var virtue = InHand(game, "Virtue of Knowledge // Vantress Visions");
        Assert.False(Offered(game, virtue, "back"));
        game.Take(Abilities(game, pinger).Single(), P0);
        Assert.Equal(2, Spend(game, virtue, "back"));
        Assert.Equal((19, 1, Zone.Exile), (Life(game, P1), Damage(game, victim), In(game, virtue)));
        Assert.Equal((5, Zone.Battlefield), (Spend(game, virtue), In(game, virtue)));
    }

    [Fact]
    public void Vantress_Visions_copies_a_triggered_ability_but_not_an_opponents()
    {
        var game = Theirs();
        Cast(game, "Elvish Visionary", P1, settle: false);
        Resolve(game);
        Assert.False(Offered(game, InHand(game, "Virtue of Knowledge // Vantress Visions"), "back"));

        game = Start(new InTurn());
        Cast(game, "Elvish Visionary", settle: false);
        Resolve(game);
        Spend(game, InHand(game, "Virtue of Knowledge // Vantress Visions"), "back");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Expansion_copies_a_bolt_and_sends_the_copy_elsewhere()
    {
        var game = Start(new InTurn("", "P1"), new Do("P0"));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.Equal((2, 17, 17), (Spend(game, "Expansion // Explosion"), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Expansion_counts_x_in_the_mana_value_it_may_copy(int x, bool offered)
    {
        var game = Theirs(null, new Do("P0", number: x));
        Cast(game, "Blaze", P1, settle: false);
        Assert.Equal(offered, Offered(game, InHand(game, "Expansion // Explosion")));
    }

    [Fact]
    public void Explosion_burns_and_draws_x()
    {
        var game = Start(new Do("Victim|P0", number: 3));
        var victim = Put(game, Creature("Victim", 2, 9), P1);
        Assert.Equal((7, 3, 3), (Spend(game, InHand(game, "Expansion // Explosion"), "back"), Damage(game, victim), Hand(game)));
    }

    [Theory]
    [InlineData("Human|Bear", 0, 1)]
    [InlineData("Human", 0, 3)]
    [InlineData("Bear", 0, 3)]
    [InlineData("Human|Bear", 1, 3)]
    public void Of_One_Mind_is_cheaper_with_a_human_and_another_kind(string types, int whose, int mana)
    {
        var game = Start();
        foreach (var type in types.Split('|'))
            Put(game, Creature($"A {type}", type: type), new(whose));
        Assert.Equal((mana, 2), (Spend(game, "Of One Mind"), Hand(game)));
    }

    [Theory]
    [InlineData("Serra Angel|Shock", true, 2, Zone.Exile)]
    [InlineData("Serra Angel|Shock", false, 4, Zone.Graveyard)]
    [InlineData("Serra Angel", true, 4, Zone.Graveyard)]
    public void Bite_Down_on_Crime_is_cheaper_with_evidence(string graveyard, bool collect, int mana, Zone zone)
    {
        var game = Start(new Do("Mine|Foe", collect ? null : "evidence"));
        var cards = graveyard.Split('|').Select(x => Buried(game, x)).ToArray();
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 2, 9), P1));
        Assert.Equal((mana, zone, "4/2", 4, 0), (Spend(game, "Bite Down on Crime"), In(game, cards[0]), PT(game, mine), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData(1, 10, 3)]
    [InlineData(1, 9, 5)]
    [InlineData(0, 10, 3)]
    public void Game_Over_is_cheaper_once_a_player_is_down_to_half(int player, int damage, int mana)
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Hit(game, mine, new PlayerId(player), damage);
        Assert.Equal((mana, "Graveyard,Graveyard"), (Spend(game, "Game Over"), Zones(game, mine, theirs)));
    }

    [Theory]
    [InlineData(2, 0, 3)]
    [InlineData(1, 1, 4)]
    public void Arwens_Gift_is_cheaper_with_two_legendary_creatures(int mine, int theirs, int mana)
    {
        var game = Start();
        for (var i = 0; i < mine + theirs; i++)
            Put(game, Legend($"Legend {i}"), i < mine ? P0 : P1);
        Put(game, Thing("Seat", "{2}", "Artifact") with { Supertypes = ["Legendary"] }, P0);
        Assert.Equal((mana, 2), (Spend(game, "Arwen's Gift"), Hand(game)));
    }

    [Theory]
    [InlineData("{R}{G}", 1, 1)]
    [InlineData("{1}{G}", 1, 3)]
    [InlineData("{R}{G}", 0, 3)]
    public void Ghostfire_Slice_is_cheaper_against_a_multicolored_permanent(string cost, int whose, int mana)
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("Someone", cost: cost), new(whose));
        var slice = InHand(game, "Ghostfire Slice");
        Assert.Empty(Now(game, slice).Colors);
        Assert.Equal((mana, 16), (Spend(game, slice), Life(game, P1)));
    }

    [Theory]
    [InlineData("Ornithopter", 1)]
    [InlineData("Mind Stone", 2)]
    [InlineData("Serra Angel", 2)]
    public void Machine_Over_Matter_is_cheaper_with_an_artifact_creature(string mine, int mana)
    {
        var game = Start(new Do("Forest|Foe"));
        Put(game, mine);
        Put(game, "Forest", P1);
        var foe = Put(game, Creature("Foe"), P1);
        Assert.Equal((mana, Zone.Hand), (Spend(game, "Machine Over Matter"), In(game, foe)));
    }

    [Theory]
    [InlineData("{3}{G}", "Able|Baker|Foe", 2, 7)]
    [InlineData("{2}{G}", "Able|Baker|Foe", 4, 7)]
    [InlineData("{2}{G}", "Able|Foe", 4, 3)]
    public void Terrific_Team_Up_has_one_or_two_of_yours_hit_a_creature(string cost, string targets, int mana, int damage)
    {
        var game = Start(new Do(targets));
        var able = Put(game, Creature("Able"), P0);
        var baker = Put(game, Creature("Baker", 3, 3, cost: cost), P0);
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Assert.Equal((mana, damage, "3/2", targets.Contains("Baker") ? "4/3" : "3/3"), (Spend(game, "Terrific Team-Up"), Damage(game, foe), PT(game, able), PT(game, baker)));
        Assert.Equal((0, Zone.Battlefield), (Damage(game, able), In(game, able)));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 4)]
    public void Bolt_Bend_turns_a_bolt_round(int power, int mana)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, Creature("Mine", power, 4), P0);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.Equal((mana, 20, 17), (Spend(game, "Bolt Bend"), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("P0", true)]
    [InlineData("P0|Mine", false)]
    public void Bolt_Bend_wants_a_spell_or_ability_with_a_single_target(string targets, bool offered)
    {
        var game = Start(null, new Do(targets));
        Put(game, Creature("Mine"), P0);
        Cast(game, "Electrolyze", P1, settle: false);
        Assert.Equal(offered, Castable(game, "Bolt Bend"));
        Settle(game);
        game.Take(Abilities(game, Put(game, "Prodigal Sorcerer", P1), P1).Single(), P1);
        Assert.True(Castable(game, "Bolt Bend"));
    }

    [Theory]
    [InlineData("Air Elemental", 2)]
    [InlineData("Giant Spider", 4)]
    public void Gust_of_Wind_is_cheaper_with_a_flier(string mine, int mana)
    {
        var game = Start();
        Put(game, mine);
        Assert.False(Castable(game, "Gust of Wind"));
        var foe = Put(game, Relic, P1);
        Assert.Equal((mana, Zone.Hand, 2), (Spend(game, "Gust of Wind"), In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("Boggart Brute", 0, 1)]
    [InlineData("Giant Spider", 0, 4)]
    [InlineData("Boggart Brute", 1, 4)]
    public void Tentative_Connection_is_cheaper_with_menace(string helper, int whose, int mana)
    {
        var game = Start(new Do("Victim"));
        Put(game, helper, new PlayerId(whose));
        var victim = Put(game, Creature("Victim"), P1);
        game.Emit(new Tapped(victim));
        Assert.Equal((mana, P0, false, true), (Spend(game, "Tentative Connection"), Controller(game, victim), Tapped(game, victim), Has(game, victim, "Haste")));
        Next(game, P1);
        Assert.Equal((P1, false), (Controller(game, victim), Has(game, victim, "Haste")));
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData("Plains", 4)]
    [InlineData("Karplusan Forest", 3)]
    public void Hagra_Mauling_is_cheaper_against_no_basic_lands(string land, int mana)
    {
        var game = Start();
        Put(game, "Swamp");
        if (land is not null)
            Put(game, land, P1);
        var foe = Put(game, Bear, P1);
        Assert.Equal((mana, Zone.Graveyard), (Spend(game, "Hagra Mauling // Hagra Broodpit"), In(game, foe)));
    }

    [Fact]
    public void Hagra_Broodpit_is_played_tapped_and_gives_black_mana()
    {
        var game = Start();
        var pit = InHand(game, "Hagra Mauling // Hagra Broodpit");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == pit && x.Back), P0);
        Assert.Equal((Zone.Battlefield, true, true), (In(game, pit), Tapped(game, pit), Now(game, pit).Types.Contains("Land")));
        var spitter = InHand(game, "Fume Spitter");
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == spitter);
        UntapStep(game, P0);
        Begin(game, Step.Main1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == spitter), P0);
        Assert.True(Tapped(game, pit));
    }

    [Theory]
    [InlineData(7, 1, 4)]
    [InlineData(6, 1, 7)]
    [InlineData(7, 0, 7)]
    public void Into_the_Story_is_cheaper_against_a_full_graveyard(int cards, int whose, int mana)
    {
        var game = Start();
        for (var i = 0; i < cards; i++)
            Buried(game, "Opt", new PlayerId(whose));
        Assert.Equal((mana, 4), (Spend(game, "Into the Story"), Hand(game)));
    }

    [Theory]
    [InlineData("Night", 1)]
    [InlineData("Day", 3)]
    [InlineData(null, 3)]
    public void Moonragers_Slash_is_cheaper_by_night(string time, int mana)
    {
        var game = Start(new Do("P1"));
        if (time is not null)
            game.SetDayNight(time);
        Assert.Equal((mana, 17), (Spend(game, "Moonrager's Slash"), Life(game, P1)));
    }

    [Theory]
    [InlineData("P1", 2)]
    [InlineData("Foe", 2)]
    [InlineData("P0", 3)]
    public void Seize_the_Secrets_is_cheaper_after_a_crime(string target, int mana)
    {
        var game = Start(new Do(target));
        Put(game, Creature("Foe"), P1);
        Cast(game, "Shock");
        Assert.Equal((mana, 2), (Spend(game, "Seize the Secrets"), Hand(game)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 4)]
    [InlineData(null, 4)]
    public void Mortality_Spear_is_cheaper_after_you_gained_life(int? gainer, int mana)
    {
        var game = Start(new Do("Plains|Relic"));
        if (gainer == 1)
            Next(game, P1);
        if (gainer is { } who)
            Cast(game, "Angel's Mercy", new PlayerId(who));
        Put(game, "Plains", P1);
        var relic = Put(game, Relic, P1);
        Assert.Equal((mana, Zone.Graveyard), (Spend(game, "Mortality Spear"), In(game, relic)));
    }

    [Theory]
    [InlineData(0, Zone.Library, 1)]
    [InlineData(1, Zone.Library, 3)]
    [InlineData(null, Zone.Graveyard, 3)]
    public void Tale_of_Momo_finds_an_ally_and_is_cheaper_after_a_creature_left(int? whose, Zone from, int mana)
    {
        var game = Start(new Do("Leaver|Hada Freeblade"));
        if (whose is { } who)
        {
            Put(game, Creature("Leaver"), new PlayerId(who));
            Cast(game, "Unsummon");
        }
        var ally = from == Zone.Library ? Top(game, "Hada Freeblade") : Buried(game, "Hada Freeblade");
        Assert.Equal((mana, Zone.Hand), (Spend(game, "Tale of Momo"), In(game, ally)));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    public void Ertais_Scorn_is_cheaper_after_two_spells_of_an_opponent(int spells, int mana)
    {
        var game = Theirs();
        if (spells == 2)
            Cast(game, "Angel's Mercy", P1);
        Cast(game, "Divination", P1, settle: false);
        Assert.Equal((mana, 0), (Spend(game, "Ertai's Scorn"), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Shock", 1)]
    [InlineData("Elvish Visionary", 3)]
    [InlineData(null, 3)]
    public void Mage_Duel_is_cheaper_after_another_instant_or_sorcery(string first, int mana)
    {
        var game = Start(new Do("P1|Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 3, 3), P1));
        if (first is not null)
            Cast(game, first);
        Assert.Equal((mana, "3/4", 3, Zone.Graveyard), (Spend(game, "Mage Duel"), PT(game, mine), Damage(game, mine), In(game, foe)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 5)]
    public void Even_the_Score_is_cheaper_after_an_opponent_drew_four(int recalls, int mana)
    {
        var game = Start(new Do("P1", number: 2));
        for (var i = 0; i < recalls; i++)
            Cast(game, "Ancestral Recall");
        Assert.Equal((mana, 2), (Spend(game, "Even the Score"), Hand(game)));
    }

    [Theory]
    [InlineData("Revitalize", 1)]
    [InlineData("Aang's Journey", 4)]
    public void Sanguine_Indulgence_is_cheaper_after_three_life(string gain, int mana)
    {
        var game = Start(Kick(false));
        var ids = new[] { Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard), Buried(game, "Opt") };
        Cast(game, gain);
        Assert.Equal((mana, "Hand,Hand,Graveyard"), (Spend(game, "Sanguine Indulgence"), Zones(game, ids)));
    }

    [Theory]
    [InlineData("Mind Stone", 2)]
    [InlineData("Fume Spitter", 5)]
    public void Suspicious_Detonation_is_cheaper_after_an_artifact_was_sacrificed_and_cant_be_countered(string sacrificed, int mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Use(game, Put(game, sacrificed), "sacrifice");
        Assert.Equal(mana, Spend(game, "Suspicious Detonation", settle: false));
        Cast(game, "Cancel", P1);
        Assert.Equal(4, Damage(game, foe));
    }

    [Theory]
    [InlineData(true, 2, Zone.Graveyard)]
    [InlineData(false, 3, Zone.Battlefield)]
    public void Ice_Out_is_cheaper_when_bargained(bool bargain, int mana, Zone relic)
    {
        var game = Theirs(new Do(no: bargain ? null : "bargain"));
        var id = Put(game, Relic, P0);
        Cast(game, "Divination", P1, settle: false);
        Assert.Equal((mana, relic, 0), (Spend(game, "Ice Out"), In(game, id), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{1}{G}", "{1}{U}", 1)]
    [InlineData("{1}{U}", "{1}{G}", 4)]
    public void Hunters_Mark_is_cheaper_against_a_blue_permanent_and_cant_be_countered(string mine, string theirs, int mana)
    {
        var game = Start(new Do("Mine|Foe"));
        var (hunter, foe) = (Put(game, Creature("Mine", cost: mine), P0), Put(game, Creature("Foe", 9, 9, cost: theirs), P1));
        Assert.Equal(mana, Spend(game, "Hunter's Mark", settle: false));
        Cast(game, "Cancel", P1);
        Assert.Equal(("3/3", 3, 0), (PT(game, hunter), Damage(game, foe), Damage(game, hunter)));
    }

    [Theory]
    [InlineData("Mine|Foe", 2, "Hand,Hand,Battlefield")]
    [InlineData("Foe|Other", 5, "Battlefield,Hand,Hand")]
    public void This_Town_Aint_Big_Enough_is_cheaper_for_your_own_permanent(string targets, int mana, string zones)
    {
        var game = Start(new Do(targets));
        var ids = new[] { Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1) };
        Assert.Equal((mana, zones), (Spend(game, "This Town Ain't Big Enough"), Zones(game, ids)));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 2)]
    public void Titanic_Brawl_is_cheaper_for_a_creature_with_a_counter(bool mine, bool theirs, int mana)
    {
        var game = Start(new Do("Mine|Foe"));
        var (fighter, foe) = (Put(game, Creature("Mine", 3, 6), P0), Put(game, Creature("Foe", 2, 9), P1));
        if (mine)
            Count(game, fighter, "+1/+1", 1);
        if (theirs)
            Count(game, foe, "+1/+1", 1);
        Assert.Equal((mana, mine ? 4 : 3, theirs ? 3 : 2), (Spend(game, "Titanic Brawl"), Damage(game, foe), Damage(game, fighter)));
    }

    [Theory]
    [InlineData("Spider", 1)]
    [InlineData("Bear", 2)]
    public void Grow_Extra_Arms_is_cheaper_on_a_spider(string type, int mana)
    {
        var game = Start(new Do("Target"));
        Put(game, "Giant Spider");
        var target = Put(game, Creature("Target", type: type), P0);
        Assert.Equal((mana, "6/6"), (Spend(game, "Grow Extra Arms"), PT(game, target)));
    }

    [Theory]
    [InlineData("nontoken", true, 3)]
    [InlineData("token", true, 4)]
    [InlineData("nontoken", false, 4)]
    public void Uneasy_Partings_is_cheaper_for_an_attacking_nontoken_creature(string kind, bool attacks, int mana)
    {
        var game = Theirs();
        if (kind == "token")
            Cast(game, "Raise the Alarm", P1);
        var foe = kind == "token" ? Tokens(game, P1)[0].Id : Put(game, Bear, P1);
        foreach (var token in Tokens(game, P1).Skip(1))
            Dies(game, token.Id);
        if (attacks)
            Attack(game, foe);
        Assert.Equal((mana, 0), (Spend(game, "Uneasy Partings"), game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Uneasy_Partings_lets_the_owner_choose_top_or_bottom(bool top)
    {
        var game = Start(null, new Do(says: top ? "top" : "bottom", yes: top));
        var foe = Put(game, Bear, P1);
        Spend(game, "Uneasy Partings");
        Assert.Equal(foe, game.State.Player(P1).Library[top ? 0 : ^1]);
    }

    [Theory]
    [InlineData("{G}", 1)]
    [InlineData("{1}{G}", 3)]
    [InlineData("vehicle", 3)]
    public void Roadside_Blowout_is_cheaper_against_mana_value_one(string cost, int mana)
    {
        var game = Start();
        Put(game, Relic, P1);
        Put(game, Bear, P0);
        Assert.False(Castable(game, "Roadside Blowout"));
        var foe = cost == "vehicle" ? Put(game, "Smuggler's Copter", P1) : Put(game, Creature("Foe", cost: cost), P1);
        Assert.Equal((mana, Zone.Hand, 2), (Spend(game, "Roadside Blowout"), In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("Divination", 2)]
    [InlineData("Opt", 2)]
    [InlineData("Serra Angel", 4)]
    public void Brush_Off_is_cheaper_against_an_instant_or_sorcery(string spell, int mana)
    {
        var game = Theirs();
        var id = Cast(game, spell, P1, settle: false);
        Assert.Equal((mana, Zone.Graveyard, 0), (Spend(game, "Brush Off"), In(game, id), Hand(game, P1)));
    }

    [Theory]
    [InlineData(10, 3)]
    [InlineData(9, 6)]
    public void Hour_of_Revelation_is_cheaper_with_ten_nonland_permanents(int permanents, int mana)
    {
        var game = Start();
        for (var i = 0; i < permanents; i++)
            Put(game, i % 2 == 0 ? Bear : Relic, new PlayerId(i % 3 == 0 ? 1 : 0));
        Put(game, "Forest");
        Put(game, "Forest", P1);
        Assert.Equal((mana, 2), (Spend(game, "Hour of Revelation"), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(0, false, 3, 0)]
    [InlineData(2, false, 1, 0)]
    [InlineData(5, false, 1, 0)]
    [InlineData(1, true, 2, 2)]
    public void Spectral_Denial_is_cheaper_for_each_strong_creature(int strong, bool pays, int mana, int drawn)
    {
        var game = Theirs(new Do(number: 2), new Do(yes: pays));
        for (var i = 0; i < strong; i++)
            Put(game, Creature("Strong", 4, 4), P0);
        Put(game, Creature("Weak", 3, 4), P0);
        Put(game, Creature("Theirs", 4, 4), P1);
        Cast(game, "Divination", P1, settle: false);
        var before = Pool(game, P1);
        Assert.Equal((mana, drawn, pays ? 2 : 0), (Spend(game, "Spectral Denial"), Hand(game, P1), before - Pool(game, P1)));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(2, 2)]
    [InlineData(5, 1)]
    public void Wall_Off_is_cheaper_for_each_creature_against_you(int creatures, int mana)
    {
        var game = Start();
        Put(game, Bear, P0);
        for (var i = 0; i < creatures; i++)
            Put(game, Bear, P1);
        Assert.Equal((mana, "0/4", 24), (Spend(game, "Wall Off"), Shapes(game), Life(game)));
        var wall = Now(game, Tokens(game)[0].Id);
        Assert.True(wall.Colors.Count == 0 && wall.Subtypes.Contains("Wall") && wall.Keywords.Contains("Defender"));
    }

    [Theory]
    [InlineData(1, 2, 6)]
    [InlineData(5, 5, 1)]
    public void Blasphemous_Act_is_cheaper_for_every_creature(int mine, int theirs, int mana)
    {
        var game = Start();
        var ids = Enumerable.Range(0, mine + theirs).Select(i => Put(game, Creature("Someone", 1, 14), i < mine ? P0 : P1)).ToArray();
        Assert.Equal(mana, Spend(game, "Blasphemous Act"));
        Assert.All(ids, x => Assert.Equal(13, Damage(game, x)));
    }

    [Fact]
    public void Stone_Idol_Trap_is_cheaper_for_each_attacker_and_its_construct_stays_until_your_end_step()
    {
        var game = Theirs();
        ObjectId[] foes = [Put(game, Creature("Able"), P1), Put(game, Creature("Baker"), P1)];
        Put(game, Creature("Charlie"), P1);
        Combat(game, Step.BeginCombat, foes);
        Combat(game, Step.DeclareAttackers, foes);
        Assert.Equal((4, "6/12"), (Spend(game, "Stone Idol Trap"), Shapes(game)));
        var construct = Tokens(game)[0].Id;
        Assert.True(Has(game, construct, "Trample") && Now(game, construct).Types.Contains("Artifact"));
        Combat(game, Step.DeclareBlockers, foes, (construct, foes[0]));
        Combat(game, Step.CombatDamage, foes, (construct, foes[0]));
        Assert.Equal((Zone.Graveyard, 18), (In(game, foes[0]), Life(game)));
        Begin(game, Step.End, P1);
        Assert.Single(Tokens(game));
        Next(game, P0);
        Assert.Single(Tokens(game));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true, 4, 18)]
    [InlineData(false, 5, 20)]
    public void Fast_Forward_goads_and_is_cheaper_after_an_attack(bool attacked, int mana, int theirs)
    {
        var game = Start();
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe", 3, 3), P1));
        if (attacked)
            Fight(game, [mine]);
        Begin(game, Step.Main2);
        Assert.Equal((mana, theirs), (Spend(game, "Fast Forward"), Life(game, P1)));
        UntapStep(game, P1);
        Fight(game, []);
        Assert.Equal((17, true), (Life(game), Tapped(game, foe)));
        UntapStep(game, P0);
        UntapStep(game, P1);
        Fight(game, []);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(2, 3)]
    [InlineData(6, 1)]
    public void Delightful_Discovery_is_cheaper_for_each_spell_of_the_opponent(int spells, int mana)
    {
        var game = Theirs();
        for (var i = 0; i < spells; i++)
            Cast(game, "Angel's Mercy", P1);
        Assert.Equal((mana, 2), (Spend(game, "Delightful Discovery"), Hand(game)));
    }

    [Theory]
    [InlineData(0, true, 4)]
    [InlineData(1, true, 2)]
    [InlineData(1, false, 2)]
    public void Deem_Inferior_is_cheaper_for_each_card_drawn_and_the_owner_chooses(int divinations, bool second, int mana)
    {
        var game = Start(null, new Do(says: second ? "second" : "bottom", yes: second));
        for (var i = 0; i < divinations; i++)
            Cast(game, "Divination");
        var foe = Put(game, Bear, P1);
        Assert.Equal((mana, foe), (Spend(game, "Deem Inferior"), game.State.Player(P1).Library[second ? 1 : ^1]));
    }

    [Fact]
    public void Rowdy_Research_is_cheaper_for_each_creature_that_attacked_even_a_dead_one()
    {
        var game = Start();
        ObjectId[] mine = [Put(game, Creature("Able"), P0), Put(game, Creature("Baker"), P0)];
        Put(game, Creature("Charlie"), P0);
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Fight(game, mine, (foe, mine[0]));
        Assert.Equal(Zone.Graveyard, In(game, mine[0]));
        Assert.Equal((5, 3), (Spend(game, "Rowdy Research"), Hand(game)));
        Next(game, P1);
        Assert.Equal(7, Spend(game, "Rowdy Research"));
    }

    [Theory]
    [InlineData("Dragon", 5)]
    [InlineData("Bear", 3)]
    public void Dragons_Prey_costs_more_against_a_dragon(string type, int mana)
    {
        var game = Start(new Do("Foe"));
        Put(game, "Shivan Dragon", P1);
        var foe = Put(game, Creature("Foe", type: type), P1);
        Assert.Equal((mana, Zone.Graveyard), (Spend(game, "Dragon's Prey"), In(game, foe)));
    }

    [Theory]
    [InlineData(null, 3, 2)]
    [InlineData("with overload", 4, 0)]
    public void Counterflux_counters_one_or_overloaded_each_spell_you_dont_control(string how, int mana, int drawn)
    {
        var game = Theirs(new Do("Opt|P1"), new Do("Counterflux"));
        Cast(game, "Divination", P1, settle: false);
        Cast(game, "Opt", P1, settle: false);
        Cast(game, "Shock", settle: false);
        var flux = InHand(game, "Counterflux");
        Assert.Equal(mana, Spend(game, flux, how, settle: false));
        Cast(game, "Cancel", P1);
        Assert.Equal((drawn, 18), (Hand(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Swift_Silence_counters_all_other_spells_and_draws_for_those_it_countered()
    {
        var game = Theirs(new Do("P1"));
        var tyrant = Cast(game, "Carnage Tyrant", P1, settle: false);
        Cast(game, "Opt", P1, settle: false);
        Cast(game, "Shock", settle: false);
        Assert.Equal((5, 2, 0, 20, Zone.Battlefield), (Spend(game, "Swift Silence"), Hand(game), Hand(game, P1), Life(game, P1), In(game, tyrant)));
    }

    [Theory]
    [InlineData("Horribly Awry", "Creature", "{3}{G}", 5, 5, true, Zone.Exile)]
    [InlineData("Horribly Awry", "Creature", "{4}{G}", 5, 5, false, Zone.Battlefield)]
    [InlineData("Horribly Awry", "Artifact", "{1}", 5, 5, false, Zone.Battlefield)]
    [InlineData("Stern Scolding", "Creature", "{4}{G}", 5, 2, true, Zone.Graveyard)]
    [InlineData("Stern Scolding", "Creature", "{4}{G}", 2, 5, true, Zone.Graveyard)]
    [InlineData("Stern Scolding", "Creature", "{G}", 3, 3, false, Zone.Battlefield)]
    [InlineData("Disdainful Stroke", "Creature", "{3}{G}", 1, 1, true, Zone.Graveyard)]
    [InlineData("Disdainful Stroke", "Creature", "{2}{G}", 1, 1, false, Zone.Battlefield)]
    public void Horribly_Awry_Stern_Scolding_and_Disdainful_Stroke_counter_what_fits(string counter, string type, string cost, int power, int toughness, bool legal, Zone zone)
    {
        var game = Theirs();
        var spell = Cast(game, Creature("Spell", power, toughness, cost: cost) with { Types = [type] }, P1, settle: false);
        var id = InHand(game, counter);
        Assert.Equal(legal, CanCast(game, id));
        if (legal)
            Assert.Equal(counter == "Stern Scolding" ? 1 : 2, Spend(game, id));
        Settle(game);
        Assert.Equal((zone, counter == "Horribly Awry"), (In(game, spell), Now(game, id).Colors.Count == 0));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(2, true)]
    public void Disdainful_Stroke_counts_x_of_the_spell(int x, bool resolves)
    {
        var game = Theirs(null, new Do("P0", number: x));
        Cast(game, "Blaze", P1, settle: false);
        Assert.Equal(!resolves, Castable(game, "Disdainful Stroke"));
        if (!resolves)
            Cast(game, "Disdainful Stroke");
        Settle(game);
        Assert.Equal(resolves ? 20 - x : 20, Life(game));
    }

    [Theory]
    [InlineData("Divination", 0, 3, 4)]
    [InlineData("Blaze", 4, 5, 6)]
    public void Spell_Blast_needs_x_to_be_the_spells_mana_value(string spell, int their, int x, int mana)
    {
        var game = Theirs(new Do(number: x), new Do("P0", number: their));
        Cast(game, spell, P1, settle: false);
        Assert.Equal((mana, 0, 20), (Spend(game, "Spell Blast"), Hand(game, P1), Life(game)));

        game = Theirs(null, new Do("P0", number: their));
        Cast(game, spell, P1, settle: false);
        var blast = InHand(game, "Spell Blast");
        game.Emit(new ManaAdded(P0, Color.Blue, mana - 1));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), a => a is CastSpell cast && cast.Card == blast);
    }

    [Theory]
    [InlineData("Avoid Fate", "Shock", "Mine", true)]
    [InlineData("Avoid Fate", "Pacifism", "Mine", true)]
    [InlineData("Avoid Fate", "Act of Treason", "Mine", false)]
    [InlineData("Avoid Fate", "Shock", "Foe", false)]
    [InlineData("Avoid Fate", "Shock", "P0", false)]
    [InlineData("Confound", "Shock", "Mine", true)]
    [InlineData("Confound", "Act of Treason", "Foe", true)]
    [InlineData("Confound", "Shock", "P0", false)]
    [InlineData("Confound", "Divination", "", false)]
    [InlineData("Outwit", "Shock", "P0", true)]
    [InlineData("Outwit", "Shock", "P1", true)]
    [InlineData("Outwit", "Shock", "Mine", false)]
    [InlineData("Outwit", "Divination", "", false)]
    [InlineData("Hindering Light", "Shock", "P0", true)]
    [InlineData("Hindering Light", "Act of Treason", "Mine", true)]
    [InlineData("Hindering Light", "Shock", "P1", false)]
    [InlineData("Hindering Light", "Shock", "Foe", false)]
    public void Avoid_Fate_Confound_Outwit_and_Hindering_Light_look_at_what_the_spell_targets(string counter, string spell, string target, bool legal)
    {
        var game = Theirs(null, new Do(target));
        Put(game, Creature("Mine", 9, 9), P0);
        Put(game, Creature("Foe", 9, 9), P1);
        var id = Cast(game, spell, P1, settle: false);
        Assert.Equal(target == "" ? 0 : 1, game.State.Stack[^1].Targets.Count);
        var answer = InHand(game, counter);
        Assert.Equal(legal, CanCast(game, answer));
        if (!legal)
            return;
        Assert.Equal((counter is "Avoid Fate" or "Outwit" ? 1 : 2, Zone.Graveyard, counter is "Confound" or "Hindering Light" ? 1 : 0), (Spend(game, answer), In(game, id), Hand(game)));
        Assert.Equal((20, 20, 2), (Life(game), Life(game, P1), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData("Lacerate Flesh", "Blood", 5, false)]
    [InlineData("Hell to Pay", "Treasure", 5, true)]
    [InlineData("Goblin Negotiation", "Goblin", 6, false)]
    public void Lacerate_Flesh_Hell_to_Pay_and_Goblin_Negotiation_make_tokens_for_the_excess(string card, string token, int mana, bool tapped)
    {
        var game = Start(new Do("Victim", number: 4));
        var (foe, victim) = (Put(game, Bear, P1), Put(game, Creature("Victim", 2, 3), P1));
        Hit(game, foe, victim, 1);
        Assert.Equal((mana, Zone.Graveyard, 2), (Spend(game, card), In(game, victim), On(game, token)));
        Assert.All(Tokens(game), x => Assert.Equal(tapped, x.Tapped));

        game = Start(new Do("Victim", number: 4));
        victim = Put(game, Creature("Victim", 2, 5), P1);
        Spend(game, card);
        Assert.Equal((4, 0), (Damage(game, victim), Tokens(game).Count));
    }

    [Fact]
    public void Lacerate_Fleshs_blood_draws_for_a_discard()
    {
        var game = Start(new Do("Victim"));
        Put(game, Creature("Victim", 1, 3), P1);
        Spend(game, "Lacerate Flesh");
        InHand(game, "Shock");
        Use(game, Tokens(game).Single().Id);
        Assert.Equal((0, "Forest"), (Tokens(game).Count, HandNames(game)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 4)]
    public void Goblin_Gathering_counts_its_namesakes_in_your_graveyard(int buried, int goblins)
    {
        var game = Start();
        for (var i = 0; i < buried; i++)
            Buried(game, "Goblin Gathering");
        Buried(game, "Goblin Gathering", P1);
        Buried(game, "Shock");
        Assert.Equal((3, goblins), (Spend(game, "Goblin Gathering"), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("1/1", "Goblin", Color.Red), (PT(game, x.Id), Now(game, x.Id).Subtypes.Single(), Now(game, x.Id).Colors.Single())));
    }

    [Fact]
    public void Tyranid_Invasion_makes_one_warrior_for_the_one_opponent()
    {
        var game = Start();
        Assert.Equal((4, "3/3", 0), (Spend(game, "Tyranid Invasion"), Shapes(game), Tokens(game, P1).Count));
        var token = Now(game, Tokens(game)[0].Id);
        Assert.Equal("Tyranid,Warrior True Green", $"{string.Join(",", token.Subtypes.Order())} {token.Keywords.Contains("Trample")} {token.Colors.Single()}");
    }

    [Fact]
    public void The_Battle_of_Bywater_destroys_the_strong_and_feeds_those_left()
    {
        var game = Start();
        var strong = new[] { Put(game, Creature("Mine", 3, 3), P0), Put(game, Creature("Theirs", 5, 5), P1) };
        Put(game, Bear, P0);
        Put(game, Creature("Runt", 1, 9), P0);
        var spared = Put(game, Bear, P1);
        Assert.Equal((3, "Graveyard,Graveyard", 2, Zone.Battlefield), (Spend(game, "The Battle of Bywater"), Zones(game, strong), On(game, "Food"), In(game, spared)));
        Use(game, Tokens(game)[0].Id);
        Assert.Equal((23, 1), (Life(game), On(game, "Food")));
    }

    [Fact]
    public void Crash_the_Party_makes_a_tapped_rhino_for_each_tapped_creature_of_yours()
    {
        var game = Start();
        foreach (var (card, who, tapped) in new[] { (Bear, P0, true), (Bear, P0, true), (Bear, P0, false), (Relic, P0, true), (Bear, P1, true) })
            if (Put(game, card, who) is var id && tapped)
                game.Emit(new Tapped(id));
        Assert.Equal((6, "4/4,4/4"), (Spend(game, "Crash the Party"), Shapes(game)));
        Assert.All(Tokens(game), x => Assert.Equal((true, "Rhino,Warrior"), (x.Tapped, string.Join(",", Now(game, x.Id).Subtypes.Order()))));
    }

    [Fact]
    public void Waiting_in_the_Weeds_counts_each_players_own_untapped_forests()
    {
        var game = Start();
        foreach (var (land, who, tapped) in new[] { ("Forest", P0, false), ("Forest", P0, false), ("Forest", P0, true), ("Island", P0, false), ("Forest", P1, false), ("Plains", P1, false) })
            if (Put(game, land, who) is var id && tapped)
                game.Emit(new Tapped(id));
        Assert.Equal((3, "1/1,1/1", "1/1"), (Spend(game, "Waiting in the Weeds"), Shapes(game), Shapes(game, P1)));
        Assert.All(Tokens(game, P1), x => Assert.Contains("Cat", Now(game, x.Id).Subtypes));
    }

    [Fact]
    public void Rise_from_the_Nether_counts_cards_neither_creature_nor_land()
    {
        var game = Start();
        foreach (var name in new[] { "Shock", "Mind Stone", "Ornithopter", "Serra Angel", "Forest" })
            Buried(game, name);
        Buried(game, "Shock", P1);
        Assert.Equal((7, "3/1,3/1"), (Spend(game, "Rise from the Nether"), Shapes(game)));
        Assert.Equal(Color.Black, Now(game, Tokens(game)[0].Id).Colors.Single());
    }

    [Theory]
    [InlineData(2, true, 1)]
    [InlineData(0, true, 0)]
    [InlineData(2, false, 0)]
    public void Shellshock_makes_a_mutagen_for_a_creature_dealt_damage(int x, bool target, int mutagens)
    {
        var game = Start(new Do("Foe|Mine", number: x));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = target ? Put(game, Creature("Foe", 9, 9), P1) : default;
        Assert.Equal((1 + x, mutagens, 0), (Spend(game, "Shellshock"), On(game, "Mutagen"), Damage(game, mine)));
        if (target)
            Assert.Equal(x, Damage(game, foe));
        if (mutagens == 0)
            return;
        Use(game, game.Find("Mutagen").Id);
        Assert.Equal((1, 0), (Counters(game, foe), On(game, "Mutagen")));
    }

    [Theory]
    [InlineData("Creature", 4)]
    [InlineData("Artifact", 4)]
    [InlineData("Instant", 2)]
    [InlineData("Land", 0)]
    public void Fertile_Imagination_makes_two_saprolings_for_each_card_of_the_type(string type, int tokens)
    {
        var game = Start(new Do("P1", says: type));
        foreach (var name in new[] { "Ornithopter", "Serra Angel", "Mind Stone", "Shock" })
            InHand(game, name, P1);
        Assert.Equal((4, tokens, 4), (Spend(game, "Fertile Imagination"), Tokens(game).Count, Hand(game, P1)));
        Assert.All(Tokens(game), x => Assert.Equal(("1/1", "Saproling"), (PT(game, x.Id), Now(game, x.Id).Subtypes.Single())));
    }

    [Theory]
    [InlineData("Spider Spawning", 5, 7, "1/2", false)]
    [InlineData("Revenge of the Rats", 4, 4, "1/1", true)]
    public void Spider_Spawning_and_Revenge_of_the_Rats_count_the_creatures_in_your_graveyard(string card, int mana, int flashback, string size, bool tapped)
    {
        var game = Start();
        foreach (var name in new[] { "Ornithopter", "Serra Angel", "Shock" })
            Buried(game, name);
        Buried(game, "Serra Angel", P1);
        var id = InHand(game, card);
        Assert.Equal((mana, $"{size},{size}"), (Spend(game, id), Shapes(game)));
        Assert.All(Tokens(game), x => Assert.Equal((tapped, !tapped), (x.Tapped, Has(game, x.Id, "Reach"))));
        Assert.Equal((flashback, 4, Zone.Exile), (Spend(game, id, "with flashback"), Tokens(game).Count, In(game, id)));
    }

    [Fact]
    public void Worm_Harvest_counts_the_land_discarded_for_its_retrace()
    {
        var game = Start();
        Buried(game, "Forest");
        Buried(game, "Island");
        Buried(game, "Shock");
        var harvest = InHand(game, "Worm Harvest");
        Assert.Equal((5, "1/1,1/1", Zone.Graveyard), (Spend(game, harvest), Shapes(game), In(game, harvest)));
        InHand(game, "Shock");
        Assert.False(Offered(game, harvest, "with retrace"));
        InHand(game, "Mountain");
        Assert.Equal((5, 5, Zone.Graveyard, "Shock"), (Spend(game, harvest, "with retrace"), Tokens(game).Count, In(game, harvest), HandNames(game)));
    }

    [Fact]
    public void Fresh_Meat_counts_your_own_dead_tokens_too_whoever_controlled_them()
    {
        var game = Theirs(null, new Do("Lent"));
        var (mine, lent, theirs) = (Put(game, Bear, P0), Put(game, Creature("Lent"), P0), Put(game, Bear, P1));
        Dies(game, Put(game, Bear, P0));
        Next(game, P1);
        Cast(game, "Raise the Alarm");
        Cast(game, "Act of Treason", P1);
        foreach (var id in new[] { mine, lent, theirs, Tokens(game)[0].Id })
            Dies(game, id);
        Buried(game, "Serra Angel");
        Assert.Equal((4, "1/1,3/3,3/3,3/3"), (Spend(game, "Fresh Meat"), Shapes(game)));
    }

    [Fact]
    public void Afterlife_destroys_past_regeneration_and_leaves_its_controller_a_spirit()
    {
        var game = Start();
        var troll = Put(game, "Cudgel Troll", P1);
        Use(game, troll, "", P1);
        Assert.Equal((3, Zone.Graveyard, "1/1", 0), (Spend(game, "Afterlife"), In(game, troll), Shapes(game, P1), Tokens(game).Count));
        Assert.True(Has(game, Tokens(game, P1)[0].Id, "Flying"));
    }

    [Fact]
    public void An_Offer_You_Cant_Refuse_pays_the_countered_player_two_treasures()
    {
        var game = Theirs();
        Cast(game, "Elvish Visionary", P1, settle: false);
        Assert.False(Castable(game, "An Offer You Can't Refuse"));
        Settle(game);
        var hand = Hand(game, P1);
        Cast(game, "Divination", P1, settle: false);
        Assert.Equal((1, hand, 2, 0), (Spend(game, "An Offer You Can't Refuse"), Hand(game, P1), On(game, "Treasure", P1), Tokens(game).Count));
        var pool = Pool(game, P1);
        Use(game, Tokens(game, P1)[0].Id, "", P1);
        Assert.Equal((pool + 21, 1), (Pool(game, P1), On(game, "Treasure", P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Funeral_Pyre_gives_the_cards_owner_a_spirit(int owner)
    {
        var game = Start();
        var card = Buried(game, "Shock", new PlayerId(owner));
        Assert.Equal((1, Zone.Exile, owner == 0 ? 1 : 0, owner), (Spend(game, "Funeral Pyre"), In(game, card), Tokens(game).Count, Tokens(game, P1).Count));
        var spirit = Now(game, Tokens(game, new PlayerId(owner))[0].Id);
        Assert.Equal((true, Color.White), (spirit.Keywords.Contains("Flying"), spirit.Colors.Single()));
    }

    [Fact]
    public void Echocasting_Symposium_gives_a_player_a_copy_again_each_turn()
    {
        var game = Start(new Do("P1|Mine"));
        Put(game, Creature("Foe", 7, 7), P1);
        Put(game, Creature("Mine", 3, 4), P0);
        var symposium = InHand(game, "Echocasting Symposium");
        Assert.Equal((6, "3/4", 0, Zone.Exile), (Spend(game, symposium), Shapes(game, P1), Tokens(game).Count, In(game, symposium)));
        Next(game, P1);
        Assert.Single(Tokens(game, P1));
        Next(game, P0, Step.Upkeep);
        Combat(game, Step.Main1, []);
        Assert.Equal(("3/4,3/4", Zone.Exile), (Shapes(game, P1), In(game, symposium)));
        Combat(game, Step.Main2, []);
        Assert.Equal(2, Tokens(game, P1).Count);
        Next(game, P0, Step.Upkeep);
        Combat(game, Step.Main1, []);
        Assert.Equal(3, Tokens(game, P1).Count);
    }

    [Fact]
    public void Sylvan_Offering_gives_both_players_a_treefolk_and_elves()
    {
        var game = Start(new Do(number: 3));
        Assert.Equal((4, "3/3,1/1,1/1,1/1", "3/3,1/1,1/1,1/1"), (Spend(game, "Sylvan Offering"), Shapes(game), Shapes(game, P1)));
        Assert.Equal(("Treefolk", "Elf,Warrior"), (Now(game, Tokens(game)[0].Id).Subtypes.Single(), string.Join(",", Now(game, Tokens(game, P1)[1].Id).Subtypes.Order())));
    }

    [Theory]
    [InlineData("Elvish Visionary", "Artifact,Creature", 1)]
    [InlineData("Mind Stone", "Artifact", 0)]
    public void Molten_Duplication_copies_as_an_artifact_for_the_turn(string card, string types, int drawn)
    {
        var game = Start();
        Put(game, "Ornithopter", P1);
        var original = Enter(game, card);
        Assert.Equal((2, 2 * drawn), (Spend(game, "Molten Duplication"), Hand(game)));
        var token = Tokens(game).Single();
        Assert.Equal((card, types, true), (token.Card.Name, string.Join(",", Now(game, token.Id).Types.Order()), Has(game, token.Id, "Haste")));
        Assert.False(Now(game, original).Types.Contains("Artifact") && card != "Mind Stone");
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, original)));
    }

    [Theory]
    [InlineData("Mind Stone", "Artifact,Creature", "Fractal")]
    [InlineData("Serra Angel", "Creature", "Angel,Fractal")]
    [InlineData("Forest", "Creature,Land", "Forest,Fractal")]
    public void Applied_Geometry_makes_a_fractal_copy_of_a_permanent(string card, string types, string subtypes)
    {
        var game = Start();
        Put(game, card);
        Assert.Equal((4, "6/6"), (Spend(game, "Applied Geometry"), Shapes(game)));
        var token = Tokens(game).Single();
        Assert.Equal((card, 6, types, subtypes, card == "Serra Angel"), (token.Card.Name, Counters(game, token.Id), string.Join(",", Now(game, token.Id).Types.Order()), string.Join(",", Now(game, token.Id).Subtypes.Order()), Has(game, token.Id, "Flying")));
    }

    [Fact]
    public void Applied_Geometry_cant_copy_an_aura_or_an_opponents_permanent()
    {
        var game = Start();
        Put(game, Bear, P1);
        var pacifism = Cast(game, "Pacifism");
        Assert.Equal((Zone.Battlefield, false), (In(game, pacifism), Castable(game, "Applied Geometry")));
    }

    [Theory]
    [InlineData("Irenicus's Vile Duplication", true)]
    [InlineData("Multiversal Recruitment", false)]
    public void Irenicuss_Vile_Duplication_and_Multiversal_Recruitment_copy_without_the_legend(string card, bool flying)
    {
        var game = Start();
        Put(game, Legend("Foe"), P1);
        var hero = Put(game, Legend("Hero"), P0);
        var id = InHand(game, card);
        Assert.Equal((4, 2, Zone.Battlefield), (Spend(game, id), On(game, "Hero"), In(game, hero)));
        var token = Tokens(game).Single().Id;
        Assert.Equal((flying, false, false), (Has(game, token, "Flying"), Has(game, hero, "Flying"), Now(game, token).Supertypes.Contains("Legendary")));
        if (!flying)
            Assert.Equal((7, 3, Zone.Exile), (Spend(game, id, "with flashback"), On(game, "Hero"), In(game, id)));
    }

    // Of the faults mended here, other cards that had them.

    static bool Payable(Game game, ObjectId id, params (Color Color, int Amount)[] mana)
    {
        foreach (var (color, amount) in mana)
            game.Emit(new ManaAdded(P0, color, amount));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Johanns_Stopgap_is_bargained_where_the_mana_is_enough_for_that_alone(bool relic)
    {
        var game = Start(new Do("Test Bear", no: "bargain"));
        var bear = Put(game, Bear, P1);
        var paid = relic ? Put(game, Relic, P0) : bear;
        var stopgap = InHand(game, "Johann's Stopgap");
        Assert.Equal(relic, Payable(game, stopgap, (Color.Blue, 2)));
        if (!relic)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == stopgap), P0);
        Settle(game);
        Assert.Equal((Zone.Hand, Zone.Graveyard, 0, 1), (In(game, bear), In(game, paid), Pool(game), Hand(game)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Bloodchiefs_Thirst_is_kicked_at_what_it_couldnt_be_cast_at_else(int black, bool offered)
    {
        var game = Start(new Do(no: "kicker"));
        var angel = Put(game, "Serra Angel", P1);
        var thirst = InHand(game, "Bloodchief's Thirst");
        Assert.Equal(offered, Payable(game, thirst, (Color.Black, black)));
        if (!offered)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == thirst), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, angel), Pool(game)));
    }

    [Theory]
    [InlineData(true, 3, "Forest,Serra Angel")]
    [InlineData(false, 1, "Serra Angel")]
    public void Urborg_Repossession_isnt_kicked_without_a_second_card(bool forest, int mana, string hand)
    {
        var game = Start(new InTurn("Serra Angel", "Forest"));
        Buried(game, "Serra Angel");
        if (forest)
            Buried(game, "Forest");
        Assert.Equal((mana, hand, 22), (Spend(game, "Urborg Repossession"), HandNames(game), Life(game)));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    public void Witchstalker_Frenzy_is_cheaper_for_a_dead_attacker_too(int attackers, int mana)
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim", 9, 5), P1);
        var mine = new[] { "Able", "Baker" }.Take(attackers).Select(x => Put(game, Creature(x), P0)).ToArray();
        if (attackers > 0)
            Fight(game, mine, (victim, mine[0]));
        Assert.Equal(attackers > 0 ? Zone.Graveyard : Zone.Battlefield, In(game, attackers > 0 ? mine[0] : victim));
        Assert.Equal((mana, Zone.Graveyard), (Spend(game, "Witchstalker Frenzy"), In(game, victim)));
    }

    [Fact]
    public void Tombstone_Stairwell_gives_each_player_zombies_for_their_own_graveyard()
    {
        var game = Start();
        Put(game, "Tombstone Stairwell");
        Buried(game, "Serra Angel");
        Buried(game, "Shock");
        Buried(game, "Serra Angel", P1);
        Buried(game, "Shivan Dragon", P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("2/2", "2/2,2/2"), (Shapes(game), Shapes(game, P1)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(6, true)]
    public void Detonate_takes_the_x_that_is_the_artifacts_mana_value(int red, bool offered)
    {
        var game = Start();
        var relic = Put(game, Thing("Engine", "{2}", "Artifact"), P1);
        var detonate = InHand(game, "Detonate");
        Assert.Equal(offered, Payable(game, detonate, (Color.Red, red)));
        if (!offered)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == detonate), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 18, red - 3), (In(game, relic), Life(game, P1), Pool(game)));
    }

    [Fact]
    public void Haunting_Voyage_foretold_returns_all_of_the_type()
    {
        var game = Start(new Do(says: "Angel"));
        ObjectId[] angels = [Buried(game, "Serra Angel"), Buried(game, "Serra Angel"), Buried(game, "Serra Angel")];
        var (first, second) = (InHand(game, "Haunting Voyage"), InHand(game, "Haunting Voyage"));
        Assert.Equal((6, 2), (Spend(game, first), On(game, "Serra Angel")));
        foreach (var id in angels.Where(x => In(game, x) == Zone.Battlefield).ToList())
            Dies(game, id);
        Assert.Equal(2, Spend(game, second, "foretell"));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((7, 3), (Spend(game, second, "foretold"), On(game, "Serra Angel")));
    }

    [Fact]
    public void Glen_Elendras_Answer_makes_no_faerie_for_what_cant_be_countered()
    {
        var game = Theirs(null, new Do("P0|Target"));
        Put(game, Creature("Target", cost: "{W}"), P0);
        Cast(game, "Divination", P1, settle: false);
        Cast(game, "Shock", P1, settle: false);
        Cast(game, "Rending Volley", P1, settle: false);
        Assert.Equal((4, 2, 0), (Spend(game, "Glen Elendra's Answer"), Tokens(game).Count, Hand(game, P1)));
    }

    [Fact]
    public void Asmira_grows_for_your_dead_tokens_and_cards_and_not_for_theirs()
    {
        var game = Start();
        var asmira = Put(game, "Asmira, Holy Avenger");
        Cast(game, "Raise the Alarm");
        foreach (var id in new[] { Tokens(game)[0].Id, Put(game, Bear, P0), Put(game, Bear, P1) })
            Dies(game, id);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal((2, "4/5"), (Counters(game, asmira), PT(game, asmira)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Skeletonize_remembers_the_creature_it_dealt_damage(bool struck, int skeletons)
    {
        var game = Start(new Do("Victim"));
        ObjectId[] foes = [Put(game, Creature("Victim", 2, 9), P1), Put(game, Creature("Other", 2, 9), P1)];
        Cast(game, "Skeletonize");
        Assert.Equal(3, Damage(game, foes[0]));
        Dies(game, foes[struck ? 0 : 1]);
        Assert.Equal(skeletons, Tokens(game).Count);
    }

    [Fact]
    public void Skeletonize_sees_its_creature_die_while_another_spell_resolves()
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim", 2, 9), P1);
        Cast(game, "Skeletonize");
        Cast(game, "Murder");
        Assert.Equal((Zone.Graveyard, 1), (In(game, victim), Tokens(game).Count));
    }

    [Fact]
    public void Inflame_burns_what_was_dealt_damage_earlier_in_the_turn()
    {
        var game = Start(new Do("Victim"));
        ObjectId[] foes = [Put(game, Creature("Victim", 2, 9), P1), Put(game, Creature("Other", 2, 9), P1)];
        Cast(game, "Shock");
        Cast(game, "Inflame");
        Assert.Equal((4, 0), (Damage(game, foes[0]), Damage(game, foes[1])));
    }
}
