namespace MTGEngine.CardTests.Parcels;

/// <summary>Sagas chapter by chapter, and the four cards that roll a d20.</summary>
public sealed class Parcel019Tests : CardPlay
{
    /// <summary>The turn's lore counter, given by the engine as the first main phase begins, and the chapter it brings.</summary>
    static void Page(Game game, int times = 1)
    {
        for (; times > 0; times--)
            Combat(game, Step.Main1, null);
    }

    static void Ready(Game game, PlayerId? who = null) => game.Emit(new SummoningSicknessCleared(who ?? P0));

    /// <summary>Casts or plays a card from where it is, with the mana in the pool.</summary>
    static void Play(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), by ?? P0);
        Settle(game);
    }

    static bool Offered(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static ObjectId Token(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).First(x => x.Card.Subtypes.Contains(subtype)).Id;

    static int Kind(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).Count(x => Now(game, x.Id).Subtypes.Contains(subtype));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Controls(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId? Bearer(Game game) => Game.RingBearerOf(game.State, P0)?.Id;

    /// <summary>How many cards were looked at to scry.</summary>
    static int Scried(Game game) => game.Log.OfType<Scryed>().Where(x => !x.Surveil).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>Picks the named targets one choice after the other, and says yes.</summary>
    sealed class InTurn(params string[] names) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets && _next < names.Length ? new Do(names[_next++]).Decide(state, decision) : new Do().Decide(state, decision);
    }

    static CardDefinition Food => Thing("Pie", "{1}", "Artifact") with { Subtypes = ["Food"] };

    static CardDefinition Lions => Creature("Savannah Lions", 2, 1, "Cat", "{W}");

    static CardDefinition Rock => Thing("Rock", "{1}", "Artifact");

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Summon_Primal_Odin_destroys_a_creature_then_kills_by_combat_damage_alone(bool combat, bool lost)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        var odin = Cast(game, "Summon: Primal Odin");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, "5/3"), (In(game, mine), In(game, foe), PT(game, odin)));
        Page(game);
        // What it gained lasts beyond the turn.
        Next(game, P1);
        Next(game, P0);
        Ready(game);
        if (combat)
            Fight(game, [odin]);
        else
        {
            Hit(game, odin, P1, 1, combat: false);
            Fight(game, [mine]);
        }
        Assert.Equal(lost, game.P1().Lost);
        if (lost)
            return;
        var hand = Hand(game);
        Page(game);
        Assert.Equal((hand + 2, 18, 15, Zone.Graveyard), (Hand(game), Life(game), Life(game, P1), In(game, odin)));
    }

    [Fact]
    public void Summon_Good_King_Mog_XII_copies_tokens_for_noncreature_spells_and_grows_the_moogles()
    {
        var game = Start(new Do("Summon: Good King Mog XII"));
        var bear = Put(game, Bear, P0);
        var king = Cast(game, "Summon: Good King Mog XII");
        Assert.Equal((2, "1/2", true), (Kind(game, "Moogle"), PT(game, Token(game, "Moogle")), Has(game, Token(game, "Moogle"), "Lifelink")));
        Assert.True(Has(game, king, "Flying") && Has(game, king, "Lifelink"));
        Page(game);
        Cast(game, Creature("Other Bear"));
        Assert.Equal(2, Kind(game, "Moogle"));
        // The trigger makes a third, then the spell a king that is a saga token (and a moogle), whose first chapter makes two more.
        Cast(game, "Cackling Counterpart");
        Assert.Equal((2, 6), (On(game, "Summon: Good King Mog XII"), Kind(game, "Moogle")));
        Cast(game, Rock);
        Assert.Equal((2, 7), (On(game, "Summon: Good King Mog XII"), Kind(game, "Moogle")));
        Next(game, P0);
        Cast(game, Rock);
        Assert.Equal(7, Kind(game, "Moogle"));
        // The third chapter of the one, the second of the other: a copy for each.
        Page(game);
        Cast(game, Rock);
        Assert.Equal(9, Kind(game, "Moogle"));
        var foe = Put(game, Creature("Foe Moogle", 1, 1, "Moogle"), P1);
        var copy = Tokens(game).Single(x => x.Card.IsSaga).Id;
        Count(game, king, "lore", 1);
        Assert.Equal((Zone.Graveyard, "6/6", "2/2", "1/1"), (In(game, king), PT(game, copy), PT(game, bear), PT(game, foe)));
        Assert.All(Tokens(game).Where(x => !x.Card.IsSaga), x => Assert.Equal("3/4", PT(game, x.Id)));
    }

    [Fact]
    public void Origin_of_the_Hidden_Ones_sends_more_assassins_with_those_that_attack()
    {
        var game = Start(new Do("P1"));
        var bear = Put(game, Bear, P0);
        var saga = Cast(game, "Origin of the Hidden Ones");
        Assert.Equal(16, Life(game, P1));
        Page(game);
        var assassins = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal(2, Kind(game, "Assassin"));
        Assert.True(Has(game, assassins[0], "Menace") && PT(game, assassins[0]) == "1/1" && Now(game, assassins[0]).Colors.SetEquals([Color.Black]));
        Ready(game);
        Page(game);
        Assert.Equal(Zone.Graveyard, In(game, saga));
        Combat(game, Step.BeginCombat, null);
        Combat(game, Step.DeclareAttackers, [.. assassins, bear]);
        Assert.Equal((4, 4), (Kind(game, "Assassin"), Tokens(game).Count(x => x.Tapped && x.Attacking && Has(game, x.Id, "Menace"))));
        Combat(game, Step.CombatDamage, null);
        Combat(game, Step.EndCombat, null);
        game.Emit(new CombatEnded());
        Assert.Equal(10, Life(game, P1));
        Next(game, P1);
        Next(game, P0);
        foreach (var assassin in assassins) game.Emit(new Untapped(assassin));
        Fight(game, assassins);
        Assert.Equal((4, 8), (Kind(game, "Assassin"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Add", 4)]
    [InlineData("Remove", 2)]
    [InlineData("Leave", 3)]
    public void The_Girl_in_the_Fireplace_gives_a_noble_a_horse_and_time_travel(string says, int time)
    {
        var game = Start(new Do(says: says));
        var (doctor, theirs) = (Put(game, Creature("Mine", type: "Doctor"), P0), Put(game, Creature("Theirs", type: "Doctor"), P1));
        Cast(game, "The Girl in the Fireplace");
        var girl = Token(game, "Noble");
        Assert.Equal(("1/1", 3, true), (PT(game, girl), Counters(game, girl, "time"), Now(game, girl).Subtypes.SetEquals(["Human", "Noble"])));
        Hit(game, theirs, girl, 5);
        Assert.Equal((Zone.Battlefield, 0), (In(game, girl), Damage(game, girl)));
        Page(game);
        var horse = Token(game, "Horse");
        Assert.Equal(("2/2", true, false, false), (PT(game, horse), Has(game, doctor, "Horsemanship"), Has(game, theirs, "Horsemanship"), Has(game, horse, "Horsemanship")));
        Page(game);
        Ready(game);
        // Unblockable for creatures without horsemanship; the horse is blocked and deals its damage to a creature.
        Fight(game, [doctor, horse], (theirs, doctor), (theirs, horse));
        Assert.Equal((18, time), (Life(game, P1), Counters(game, girl, "time")));
        Next(game, P0);
        game.Emit(new Untapped(doctor));
        Fight(game, [doctor]);
        Assert.Equal((16, time), (Life(game, P1), Counters(game, girl, "time")));
        Begin(game, Step.Upkeep);
        Assert.Equal(time - 1, Counters(game, girl, "time"));
    }

    [Fact]
    public void Roads_Go_Ever_Ever_On_exiles_plains_hands_them_over_and_counts_those_in_play()
    {
        var game = Start(new Do("Test Bear|Savannah|Plains"));
        for (var i = 0; i < 3; i++) Put(game, "Plains", P0, Zone.Library);
        Put(game, "Savannah", P0, Zone.Library);
        var stray = Put(game, Bear, P0, Zone.Exile);
        Cast(game, "Roads Go Ever, Ever On");
        Assert.Equal((22, 3, 2), (Life(game), game.P0().Exile.Count, game.P0().Exile.Count(x => game.State.Object(x).Card.Name == "Plains")));
        Page(game);
        Assert.Equal((1, 2), (Hand(game), game.P0().Exile.Count));
        Page(game);
        Assert.Equal((2, Zone.Exile), (Hand(game), In(game, stray)));
        var (bear, other) = (Put(game, Bear, P0), Put(game, Creature("Other"), P0));
        for (var i = 0; i < 2; i++) Put(game, "Plains");
        Put(game, "Savannah");
        Put(game, "Plains", P1);
        Page(game);
        Combat(game, Step.BeginCombat, null);
        Combat(game, Step.DeclareAttackers, [bear, other]);
        Assert.Equal(("5/5", "2/2"), (PT(game, bear), PT(game, other)));
        Next(game, P0);
        Attack(game, bear);
        Assert.Equal("2/2", PT(game, bear));
    }

    [Fact]
    public void The_Akroan_War_takes_a_creature_goads_the_rest_and_hurts_the_tapped()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other", 3, 3), P1), Put(game, Creature("Mine", 1, 4), P0));
        var saga = Cast(game, "The Akroan War");
        Assert.Equal((P0, P1), (Controls(game, foe), Controls(game, other)));
        Page(game);
        Next(game, P1);
        Ready(game, P1);
        Fight(game, []);
        Assert.Equal(17, Life(game));
        Next(game, P0);
        // Mine needn't attack on my own turn.
        Fight(game, []);
        Assert.Equal(20, Life(game, P1));
        game.Emit(new Tapped(mine));
        Assert.True(Tapped(game, other));
        Page(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 1, 0), (In(game, other), In(game, mine), Damage(game, mine), Damage(game, foe)));
        Assert.Equal((Zone.Graveyard, P1), (In(game, saga), Controls(game, foe)));
        Next(game, P1);
        Ready(game, P1);
        Fight(game, []);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void The_Sea_Devils_deal_their_combat_damage_to_a_creature_of_that_player_too()
    {
        var game = Start(new Do("Mine|Foe"));
        Put(game, "Island", P1);
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 1, 9), P1));
        Cast(game, "The Sea Devils");
        Page(game);
        var devils = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal((2, "2/2"), (Kind(game, "Salamander"), PT(game, devils[0])));
        Ready(game);
        Page(game);
        Fight(game, [.. devils, mine], (foe, devils[0]));
        Assert.Equal((14, 4, 0), (Life(game, P1), Damage(game, foe), Damage(game, mine)));
        Next(game, P0);
        foreach (var devil in devils) game.Emit(new Untapped(devil));
        Fight(game, devils);
        Assert.Equal((10, 0), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Summon_Leviathan_bounces_landlubbers_draws_for_the_sea_and_wards(bool pays, Zone after)
    {
        var game = Start(null, new Do("Summon: Leviathan", yes: pays));
        var (mine, foe, serpent) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Creature("Serpent", type: "Serpent"), P0));
        var leviathan = Cast(game, "Summon: Leviathan");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield", Zones(game, mine, foe, serpent, leviathan));
        mine = Put(game, Bear, P0);
        var hand = Hand(game);
        Page(game);
        Ready(game);
        Fight(game, [leviathan, serpent, mine]);
        Assert.Equal((hand + 2, 10), (Hand(game), Life(game, P1)));
        Next(game, P0);
        hand = Hand(game);
        Fight(game, [leviathan]);
        Assert.Equal(hand, Hand(game));
        Cast(game, "Murder", P1);
        Assert.Equal(after, In(game, leviathan));
    }

    [Fact]
    public void The_Mirari_Conjecture_regrows_both_kinds_then_copies_them()
    {
        var game = Start(new Do("Test Bear|Divination|Lightning Bolt|P1"));
        var (bear, sorcery, instant) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, "Divination", P0, Zone.Graveyard), Put(game, "Lightning Bolt", P0, Zone.Graveyard));
        Cast(game, "The Mirari Conjecture");
        Assert.Equal("Graveyard,Graveyard,Hand", Zones(game, bear, sorcery, instant));
        Page(game);
        Assert.Equal("Graveyard,Hand,Hand", Zones(game, bear, sorcery, instant));
        Page(game);
        Mana(game);
        Play(game, instant);
        Assert.Equal(14, Life(game, P1));
        Play(game, sorcery);
        Assert.Equal(4, Hand(game));
        Cast(game, Creature("Other"));
        Assert.Equal(1, On(game, "Other"));
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void The_Mirari_Conjecture_lets_the_copy_aim_elsewhere()
    {
        var game = Start(new InTurn("Foe", "P1"));
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Cast(game, "The Mirari Conjecture");
        Page(game, 2);
        Cast(game, "Lightning Bolt");
        Assert.Equal((Zone.Graveyard, 17), (In(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Firja_s_Retribution_lets_angels_destroy_the_weaker()
    {
        var game = Start(new Do("Equal|Small"));
        var (equal, small) = (Put(game, Creature("Equal", 4, 4), P1), Put(game, Creature("Small", 3, 3), P1));
        Cast(game, "Firja's Retribution");
        var angel = Token(game, "Angel");
        Assert.True(PT(game, angel) == "4/4" && Has(game, angel, "Flying") && Has(game, angel, "Vigilance") && Now(game, angel).Subtypes.Contains("Warrior"));
        Page(game);
        var late = Put(game, "Serra Angel");
        Ready(game);
        Assert.Empty(Abilities(game, late));
        Use(game, angel, "destroy");
        Assert.Equal("Battlefield,Graveyard", Zones(game, equal, small));
        Next(game, P0);
        game.Emit(new Untapped(angel));
        Assert.Empty(Abilities(game, angel));
        Page(game);
        Assert.True(Has(game, angel, "DoubleStrike") && Has(game, late, "DoubleStrike") && !Has(game, equal, "DoubleStrike"));
        Next(game, P0);
        Assert.False(Has(game, angel, "DoubleStrike"));
    }

    [Fact]
    public void King_Narfi_s_Betrayal_casts_from_both_graveyards_with_any_mana_on_its_two_turns()
    {
        var game = Start(new Do("Lightning Bolt|Savannah Lions|Serra Angel"));
        var (bolt, angel, lions, stray) = (Put(game, "Lightning Bolt", P0, Zone.Graveyard), Put(game, "Serra Angel", P0, Zone.Graveyard), Put(game, Lions, P1, Zone.Graveyard), Put(game, Lions, P0, Zone.Exile));
        Cast(game, "King Narfi's Betrayal");
        Assert.Equal((36, 36), (Library(game), Library(game, P1)));
        Assert.Equal("Graveyard,Exile,Exile", Zones(game, bolt, angel, lions));
        Assert.False(CanCast(game, angel));
        Next(game, P1);
        Next(game, P0);
        Page(game);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        Assert.True(Offered(game, lions) && !Offered(game, stray) && !Offered(game, angel));
        Play(game, lions);
        Assert.Equal((Zone.Battlefield, P0), (In(game, lions), Controls(game, lions)));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, angel));
        Page(game);
        Assert.True(CanCast(game, angel));
    }

    [Theory]
    [InlineData(0, "4/4")]
    [InlineData(2, "6/6")]
    public void Welcome_to_Sweettooth_counts_one_and_the_foods(int more, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Put(game, Food, P1);
        Cast(game, "Welcome to Sweettooth");
        Assert.Equal((1, "1/1"), (Kind(game, "Human"), PT(game, Token(game, "Human"))));
        Page(game);
        Assert.Equal(1, Kind(game, "Food"));
        for (var i = 0; i < more; i++) Put(game, Food, P0);
        Page(game);
        Assert.Equal((size, 2 + more), (PT(game, mine), Counters(game, mine)));
    }

    [Fact]
    public void Summon_Titan_mills_returns_the_lands_and_lends_their_number()
    {
        var game = Start(new Do("Summon: Titan|Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var dead = Top(game, Creature("Dead"));
        var theirs = Put(game, "Plains", P1, Zone.Graveyard);
        var titan = Cast(game, "Summon: Titan");
        Assert.Equal((5, "7/7", true, true), (game.P0().Graveyard.Count, PT(game, titan), Has(game, titan, "Reach"), Has(game, titan, "Trample")));
        Page(game);
        Assert.Equal((4, 4, Zone.Graveyard, Zone.Graveyard), (On(game, "Forest"), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped), In(game, dead), In(game, theirs)));
        Page(game);
        Put(game, "Forest");
        Assert.Equal(("6/6", true, Zone.Graveyard), (PT(game, mine), Has(game, mine, "Trample"), In(game, titan)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void The_Triumph_of_Anax_grows_with_its_lore_and_ends_in_a_fight()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine", 2, 4), P0), Put(game, Creature("Foe", 3, 9), P1));
        Cast(game, "The Triumph of Anax");
        Assert.Equal(("3/4", true), (PT(game, mine), Has(game, mine, "Trample")));
        Next(game, P0);
        Assert.Equal(("2/4", false), (PT(game, mine), Has(game, mine, "Trample")));
        Page(game);
        Assert.Equal("4/4", PT(game, mine));
        Page(game);
        Assert.Equal("7/4", PT(game, mine));
        Page(game);
        Assert.Equal((3, 7, "7/4"), (Damage(game, mine), Damage(game, foe), PT(game, mine)));
    }

    [Theory]
    [InlineData("Tapped", 4, 1)]
    [InlineData("Relic", 3, 0)]
    [InlineData("Shrine", 5, 1)]
    public void Summon_Yojimbo_exiles_taxes_attackers_and_counts_strong_opponents(string prey, int power, int treasures)
    {
        var game = Start(new Do("Untapped|" + prey));
        var untapped = Put(game, Creature("Untapped", power, 9), P1);
        var target = Put(game, prey switch { "Tapped" => Creature(prey), "Relic" => Thing(prey, "{1}", "Artifact"), _ => Thing(prey, "{1}", "Enchantment") }, P1);
        if (prey == "Tapped")
            game.Emit(new Tapped(target));
        var yojimbo = Cast(game, "Summon: Yojimbo");
        Assert.Equal("Battlefield,Exile", Zones(game, untapped, target));
        Assert.Equal(("5/5", true), (PT(game, yojimbo), Has(game, yojimbo, "Vigilance")));
        Page(game);
        var second = Put(game, Creature("Second", 1, 1), P1);
        Next(game, P1);
        Ready(game, P1);
        Fight(game, [untapped]);
        Assert.Equal(20, Life(game));
        for (var i = 0; i < 6; i++) Put(game, "Plains", P1);
        int Spent() => game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped);
        Fight(game, [second]);
        Assert.Equal((19, 2), (Life(game), Spent()));
        game.Emit(new Untapped(second));
        Fight(game, [untapped, second]);
        Assert.Equal((18 - power, 6), (Life(game), Spent()));
        Next(game, P0);
        Next(game, P1);
        game.Emit(new Untapped(second));
        Fight(game, [second]);
        Assert.Equal(17 - power, Life(game));
        Next(game, P0);
        Page(game, 2);
        Assert.Equal((treasures, Zone.Graveyard), (Kind(game, "Treasure"), In(game, yojimbo)));
    }

    [Theory]
    [InlineData(1, 1, 0, "2/2")]
    [InlineData(2, 0, 1, "2/2")]
    [InlineData(3, 0, 0, "4/4")]
    public void The_Weatherseed_Treaty_is_read_ahead_from_the_chosen_chapter(int chapter, int forests, int saprolings, string size)
    {
        var game = Start(new Do("Mine|Forest", number: chapter));
        var mine = Put(game, Creature("Mine"), P0);
        Put(game, "Island");
        Put(game, "Tropical Island");
        var saga = Cast(game, "The Weatherseed Treaty");
        Assert.Equal((forests, saprolings, size, chapter == 3), (On(game, "Forest"), Kind(game, "Saproling"), PT(game, mine), Has(game, mine, "Trample")));
        Assert.Equal(chapter == 3 ? Zone.Graveyard : Zone.Battlefield, In(game, saga));
        if (chapter == 1)
        {
            Assert.True(Tapped(game, game.Find("Forest", Zone.Battlefield).Id));
            Page(game);
            Assert.Equal((1, "1/1"), (Kind(game, "Saproling"), PT(game, Token(game, "Saproling"))));
        }
    }

    [Fact]
    public void Fall_of_the_Thran_destroys_all_lands_and_returns_them_by_twos()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, "Forest");
        Put(game, "Plains", P1);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Fall of the Thran");
        Assert.Equal((0, 0, 1), (On(game, "Forest"), On(game, "Plains", P1), game.P1().Graveyard.Count));
        Page(game);
        Assert.Equal((2, 1), (On(game, "Forest"), On(game, "Plains", P1)));
        Page(game);
        Assert.Equal((3, 1, Zone.Graveyard), (On(game, "Forest"), On(game, "Plains", P1), In(game, bear)));
    }

    [Theory]
    [InlineData(1, true, Zone.Graveyard, Zone.Battlefield)]
    [InlineData(1, false, Zone.Hand, Zone.Graveyard)]
    [InlineData(0, true, Zone.Battlefield, Zone.Graveyard)]
    public void The_Long_Reach_of_Night_takes_a_card_or_a_creature_of_their_choice(int held, bool yes, Zone card, Zone creature)
    {
        var game = Start(new Do(), new Do("Weak|Card", yes: yes));
        var (strong, weak, mine) = (Put(game, Creature("Strong", 5, 5), P1), Put(game, Creature("Weak", 1, 1), P1), Put(game, Bear, P0));
        var kept = held > 0 ? Put(game, Creature("Card"), P1, Zone.Hand) : strong;
        Cast(game, "The Long Reach of Night // Animus of Night's Reach");
        Assert.Equal((card, creature, Zone.Battlefield, Zone.Battlefield), (In(game, kept), In(game, weak), In(game, strong), In(game, mine)));
        Page(game);
        // With the only card gone, the second time costs a creature whatever they say.
        Assert.Equal(held == 1 && yes ? 1 : 0, game.State.Battlefield.Count(x => x.Controller == P1));
        Page(game);
        var animus = game.Find("Animus of Night's Reach", Zone.Battlefield).Id;
        Assert.Equal(("0/4", P0, true), (PT(game, animus), Controls(game, animus), Has(game, animus, "Menace")));
        for (var i = 0; i < 2; i++) Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Plains", P1, Zone.Graveyard);
        var creatures = game.P1().Graveyard.Count(x => game.State.Object(x).Card.IsCreature);
        Ready(game);
        Combat(game, Step.BeginCombat, null);
        Combat(game, Step.DeclareAttackers, [animus]);
        Assert.Equal($"{creatures}/4", PT(game, animus));
        Assert.True(creatures > 0);
        Next(game, P1);
        Assert.Equal("0/4", PT(game, animus));
    }

    [Fact]
    public void Crystal_Fragments_equips_and_turns_into_Alexander_who_shields_and_taps()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 2, 9), P1));
        var fragments = Cast(game, "Crystal Fragments // Summon: Alexander");
        Use(game, fragments, "equip {1}");
        Assert.Equal("3/3", PT(game, mine));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Mana(game);
        Assert.Empty(Abilities(game, fragments));
        game.Emit(new StepBegan(Step.Main1, P0));
        Use(game, fragments, "{5}{W}{W}");
        var alexander = game.Find("Summon: Alexander", Zone.Battlefield).Id;
        Assert.Equal(("4/3", 1, true, "2/2"), (PT(game, alexander), Counters(game, alexander, "lore"), Has(game, alexander, "Flying"), PT(game, mine)));
        var late = Put(game, Creature("Late"), P0);
        foreach (var id in new[] { mine, late, alexander, foe })
            Hit(game, foe, id, 5);
        Hit(game, foe, P0, 1);
        Assert.Equal((0, 0, 0, 5, 19), (Damage(game, mine), Damage(game, late), Damage(game, alexander), Damage(game, foe), Life(game)));
        Next(game, P0);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Page(game);
        Hit(game, foe, mine, 5);
        Assert.Equal(1, Damage(game, mine));
        Page(game);
        Assert.Equal((true, false, Zone.Graveyard), (Tapped(game, foe), Tapped(game, mine), In(game, alexander)));
    }

    [Fact]
    public void Triumph_of_Gerrard_targets_only_my_strongest()
    {
        var game = Start(new Do("Foe|Small|Big"));
        var (small, big, foe) = (Put(game, Creature("Small"), P0), Put(game, Creature("Big", 3, 3), P0), Put(game, Creature("Foe", 5, 5), P1));
        Cast(game, "Triumph of Gerrard");
        Page(game);
        Assert.Equal((0, 2, 0), (Counters(game, small), Counters(game, big), Counters(game, foe)));
        Page(game);
        foreach (var keyword in new[] { "Flying", "FirstStrike", "Lifelink" })
            Assert.True(Has(game, big, keyword) && !Has(game, small, keyword) && !Has(game, foe, keyword));
        Next(game, P0);
        Assert.False(Has(game, big, "Flying"));
    }

    [Fact]
    public void Summon_Choco_Mog_stampedes_four_times()
    {
        var game = Start();
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        var choco = Cast(game, "Summon: Choco/Mog");
        var late = Put(game, Bear, P0);
        Assert.Equal(("3/2", "3/3", "2/2", "2/2"), (PT(game, mine), PT(game, choco), PT(game, late), PT(game, foe)));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, mine));
        Page(game, 2);
        Assert.Equal(("4/2", Zone.Battlefield), (PT(game, mine), In(game, choco)));
        Page(game);
        Assert.Equal(("5/2", Zone.Graveyard), (PT(game, mine), In(game, choco)));
    }

    [Fact]
    public void Michiko_s_Reign_of_Truth_counts_each_artifact_or_enchantment_once()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Put(game, Rock, P0);
        Put(game, Thing("Both", "{1}", "Artifact", "Enchantment"), P0);
        Put(game, Rock, P1);
        Cast(game, "Michiko's Reign of Truth // Portrait of Michiko");
        Assert.Equal("5/5", PT(game, mine));
        Put(game, Rock, P0);
        Assert.Equal("5/5", PT(game, mine));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, mine));
        Page(game);
        Assert.Equal("6/6", PT(game, mine));
        Page(game);
        var portrait = game.Find("Portrait of Michiko", Zone.Battlefield).Id;
        Assert.Equal((P0, "4/4"), (Controls(game, portrait), PT(game, portrait)));
        Put(game, Rock, P0);
        Assert.Equal("5/5", PT(game, portrait));
    }

    [Fact]
    public void Tale_of_Tinuviel_protects_while_it_is_there_and_brings_one_back()
    {
        var game = Start(new Do("Foe|Mine|Dead"));
        var (mine, foe, dead) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1), Put(game, Creature("Dead"), P0, Zone.Graveyard));
        Cast(game, "Tale of Tinúviel");
        Assert.True(Has(game, mine, "Indestructible") && !Has(game, foe, "Indestructible"));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Has(game, mine, "Indestructible"));
        Page(game);
        Assert.Equal((Zone.Battlefield, false), (In(game, dead), Has(game, dead, "Indestructible")));
        Page(game);
        Assert.True(Has(game, mine, "Lifelink") && Has(game, dead, "Lifelink") && !Has(game, foe, "Lifelink"));
        Assert.False(Has(game, mine, "Indestructible"));
        Next(game, P0);
        Assert.False(Has(game, mine, "Lifelink"));
    }

    [Fact]
    public void The_Aesir_Escape_Valhalla_trades_on_the_exiled_card_s_mana_value()
    {
        var game = Start(new Do("Lightning Bolt|Dead|Mine"));
        var (mine, bolt, dead) = (Put(game, Creature("Mine"), P0), Put(game, "Lightning Bolt", P0, Zone.Graveyard), Put(game, Creature("Dead", cost: "{3}{R}"), P0, Zone.Graveyard));
        var saga = Cast(game, "The Aesir Escape Valhalla");
        Assert.Equal(("Graveyard,Exile", 24), (Zones(game, bolt, dead), Life(game)));
        Page(game);
        Assert.Equal((4, "6/6"), (Counters(game, mine), PT(game, mine)));
        Page(game);
        Assert.Equal("Hand,Hand,Graveyard", Zones(game, saga, dead, bolt));
    }

    [Fact]
    public void Song_of_Earendil_scries_makes_two_tokens_and_teaches_flight()
    {
        var game = Start(new Do("Away"));
        Top(game, Creature("Under"));
        var keep = Top(game, Creature("Keep"));
        var away = Top(game, Creature("Away"));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Cast(game, "Song of Eärendil");
        Assert.Equal((2, Zone.Hand, away), (Hand(game), In(game, keep), game.P0().Library[^1]));
        Page(game);
        var bird = Token(game, "Bird");
        Assert.Equal((1, "2/2", true, true), (Kind(game, "Treasure"), PT(game, bird), Has(game, bird, "Flying"), Now(game, bird).Colors.SetEquals([Color.Blue])));
        Page(game);
        Assert.Equal((1, 0, 0), (Counters(game, mine, "flying"), Counters(game, bird, "flying"), Counters(game, foe, "flying")));
        Next(game, P1);
        Assert.True(Has(game, mine, "Flying"));
    }

    [Fact]
    public void The_Flame_of_Keld_burns_the_hand_and_then_burns_hotter()
    {
        var game = Start(new Do("P1"));
        var (first, second, theirs) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Cast(game, "The Flame of Keld");
        Assert.Equal("Graveyard,Graveyard,Hand", Zones(game, first, second, theirs));
        Page(game);
        Assert.Equal(2, Hand(game));
        Page(game);
        var (red, green, foe) = (Put(game, Creature("Red", cost: "{R}"), P0), Put(game, Bear, P0), Put(game, Creature("Foe", 2, 9, cost: "{R}"), P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(15, Life(game, P1));
        Hit(game, green, foe, 1);
        Hit(game, red, foe, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal((4, 19), (Damage(game, foe), Life(game)));
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Binding_the_Old_Gods_destroys_fetches_and_makes_deadly()
    {
        var game = Start(new Do("Plains|Mine|Relic|Bayou"));
        var (land, mine, relic) = (Put(game, "Plains", P1), Put(game, Creature("Mine"), P0), Put(game, Thing("Relic", "{1}", "Artifact"), P1));
        var bayou = Put(game, "Bayou", P0, Zone.Library);
        Cast(game, "Binding the Old Gods");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, land, mine, relic));
        Page(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, bayou), Tapped(game, bayou)));
        Page(game);
        Assert.True(Has(game, mine, "Deathtouch"));
        Next(game, P0);
        Assert.False(Has(game, mine, "Deathtouch"));
    }

    [Fact]
    public void There_and_Back_Again_keeps_one_from_blocking_and_leads_to_Smaug()
    {
        var game = Start(new Do("Foe|Mine|Badlands"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 0, 9), P1));
        var badlands = Put(game, "Badlands", P0, Zone.Library);
        Cast(game, "There and Back Again");
        Assert.Equal(((ObjectId?)mine, 1), (Bearer(game), game.P0().RingTempted));
        Next(game, P1);
        Next(game, P0);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Page(game);
        Assert.Equal((Zone.Battlefield, false), (In(game, badlands), Tapped(game, badlands)));
        Page(game);
        var smaug = Token(game, "Dragon");
        var now = Now(game, smaug);
        Assert.True(now is { Power: 6, Toughness: 6 } && now.Supertypes.Contains("Legendary") && now.Colors.SetEquals([Color.Red]) && Has(game, smaug, "Flying") && Has(game, smaug, "Haste"));
        game.Emit(new Untapped(mine));
        var other = Put(game, Creature("Other"), P0);
        Fight(game, [other], (foe, other));
        Assert.Equal(18, Life(game, P1));
        Dies(game, smaug);
        Assert.Equal(14, Kind(game, "Treasure"));
    }

    [Fact]
    public void Boseiju_Reaches_Skyward_finds_forests_saves_a_land_and_grows_a_branch()
    {
        var game = Start(new Do("Bayou|Forest|Dead|Plains"));
        Put(game, "Bayou", P0, Zone.Library);
        var (dead, plains) = (Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, "Plains", P0, Zone.Graveyard));
        Cast(game, "Boseiju Reaches Skyward // Branch of Boseiju");
        Assert.Equal((2, 39), (game.P0().Hand.Count(x => game.State.Object(x).Card.Name == "Forest"), Library(game)));
        Page(game);
        Assert.Equal((plains, Zone.Graveyard), (game.P0().Library[0], In(game, dead)));
        Put(game, "Forest");
        Put(game, "Plains", P1);
        Page(game);
        var branch = game.Find("Branch of Boseiju", Zone.Battlefield).Id;
        Assert.Equal(("1/1", true), (PT(game, branch), Has(game, branch, "Reach")));
        Put(game, "Forest");
        Assert.Equal("2/2", PT(game, branch));
    }

    [Theory]
    [InlineData("Badlands")]
    [InlineData("Sunken Citadel")]
    public void The_Cave_of_Two_Lovers_finds_a_mountain_or_a_cave_and_bends_earth(string found)
    {
        var game = Start(new Do("Forest|" + found));
        var land = Put(game, "Forest");
        var sought = Put(game, found, P0, Zone.Library);
        Cast(game, "The Cave of Two Lovers");
        Assert.Equal((2, "1/1"), (Kind(game, "Ally"), PT(game, Token(game, "Ally"))));
        Page(game);
        Assert.Equal((Zone.Hand, 1), (In(game, sought), Hand(game)));
        Page(game);
        Assert.True(PT(game, land) == "3/3" && Has(game, land, "Haste") && Now(game, land).Types.IsSupersetOf(["Land", "Creature"]));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, false), (In(game, land), Tapped(game, land), Now(game, land).IsCreature));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void The_Bath_Song_shuffles_away_any_number_and_adds_two_blue(bool few, int gone)
    {
        var game = Start(new Do(few ? "nothing" : "Test Bear|Lightning Bolt", few: few));
        var song = Cast(game, "The Bath Song");
        Assert.Equal((1, 1), (Hand(game), game.P0().Graveyard.Count));
        Page(game);
        Assert.Equal((2, 2), (Hand(game), game.P0().Graveyard.Count));
        foreach (var name in new[] { "Test Bear", "Lightning Bolt" })
            Put(game, name == "Test Bear" ? Bear : Named(name), P0, Zone.Graveyard);
        Next(game, P0);
        var library = Library(game);
        Count(game, song, "lore", 1);
        Assert.Equal((library + gone, 2, 2), (Library(game), game.P0().Pool.Of(Color.Blue), game.P0().Pool.Total));
    }

    [Fact]
    public void Death_in_Heaven_raises_the_exiled_creatures_as_face_down_cybermen()
    {
        var game = Start(new Do("P1"));
        var (angel, stray) = (Put(game, "Serra Angel", P1, Zone.Graveyard), Put(game, Creature("Stray"), P1, Zone.Exile));
        var top = Top(game, Bear, P1);
        Cast(game, "Death in Heaven");
        Assert.Equal((0, 38 + 1, "Exile,Exile"), (game.P1().Graveyard.Count, Library(game, P1), Zones(game, angel, top)));
        Page(game);
        Assert.Equal((0, 37), (game.P1().Graveyard.Count, Library(game, P1)));
        Page(game);
        Assert.Equal((2, 3 + 1, Zone.Exile), (game.State.Battlefield.Count(x => x.Controller == P0), game.P1().Exile.Count, In(game, stray)));
        foreach (var id in new[] { angel, top })
        {
            var now = Now(game, id);
            Assert.True(game.State.Object(id).FaceDown && now is { Power: 2, Toughness: 2 } && now.Subtypes.SetEquals(["Cyberman"]) && now.Types.SetEquals(["Artifact", "Creature"]) && !Has(game, id, "Flying") && now.Colors.IsEmpty);
        }
    }

    [Fact]
    public void The_Legend_of_Kyoshi_draws_bends_an_island_and_becomes_her()
    {
        var game = Start(new Do("Forest", says: "Red"));
        Put(game, Creature("Mine", 3, 1), P0);
        Put(game, Creature("Foe", 5, 5), P1);
        var (land, other, theirs) = (Put(game, "Forest"), Put(game, "Swamp"), Put(game, "Plains", P1));
        Cast(game, "The Legend of Kyoshi // Avatar Kyoshi");
        Assert.Equal(3, Hand(game));
        Page(game);
        var now = Now(game, land);
        Assert.True(now is { Power: 3, Toughness: 3 } && Has(game, land, "Haste") && now.Subtypes.IsSupersetOf(["Forest", "Island"]) && !Now(game, other).Subtypes.Contains("Island"));
        Page(game);
        var kyoshi = game.Find("Avatar Kyoshi", Zone.Battlefield).Id;
        Assert.True(PT(game, kyoshi) == "5/4" && Has(game, land, "Trample") && Has(game, other, "Hexproof") && !Has(game, theirs, "Hexproof") && !Has(game, kyoshi, "Hexproof"));
        Next(game, P0);
        Ready(game);
        Count(game, land, "+1/+1", 4);
        game.Take(Abilities(game, kyoshi).Single(), P0);
        Settle(game);
        Assert.Equal((7, 7), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
    }

    [Fact]
    public void Vault_87_Forced_Evolution_takes_a_creature_and_mutates_it()
    {
        var game = Start(new Do("Mutie|Foe"));
        var (mutie, foe) = (Put(game, Creature("Mutie", 6, 6, "Mutant"), P1), Put(game, Creature("Foe", 3, 3), P1));
        Put(game, Creature("Mine", 5, 5), P0);
        Cast(game, "Vault 87: Forced Evolution");
        Assert.Equal((P1, P0), (Controls(game, mutie), Controls(game, foe)));
        Page(game);
        Assert.True(PT(game, foe) == "4/4" && Now(game, foe).Subtypes.SetEquals(["Bear", "Mutant"]));
        Page(game);
        Assert.Equal((4, P1), (Hand(game), Controls(game, foe)));
        Next(game, P1);
        Assert.Contains("Mutant", Now(game, foe).Subtypes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void The_World_Spell_finds_permanents_that_arent_sagas_and_puts_two_in(int chapter)
    {
        var game = Start(new Do("Fall of the Thran|Lightning Bolt|Prize|Second|Third", number: chapter));
        if (chapter == 1)
        {
            var (saga, bolt, prize) = (Top(game, "Fall of the Thran"), Top(game, "Lightning Bolt"), Top(game, Creature("Prize")));
            Cast(game, "The World Spell");
            Assert.Equal("Library,Library,Hand", Zones(game, saga, bolt, prize));
            Assert.All([saga, bolt], x => Assert.Contains(x, game.P0().Library.TakeLast(6)));
            return;
        }
        var held = new[] { Named("Fall of the Thran"), Named("Lightning Bolt"), Creature("Prize"), Rock with { Name = "Second" }, Creature("Third") }.Select(x => Put(game, x, P0, Zone.Hand)).ToArray();
        var spell = Cast(game, "The World Spell");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield,Hand", Zones(game, held));
        Assert.Equal(Zone.Graveyard, In(game, spell));
    }

    [Fact]
    public void The_Antiquities_War_finds_an_artifact_and_makes_them_fives()
    {
        var game = Start(new Do("Test Bear|Relic"));
        var deep = Top(game, Rock with { Name = "Deep" });
        for (var i = 0; i < 3; i++) Top(game, "Forest");
        var (bear, relic) = (Top(game, Bear), Top(game, Rock with { Name = "Relic" }));
        Cast(game, "The Antiquities War");
        Assert.Equal((Zone.Library, Zone.Hand, deep), (In(game, bear), In(game, relic), game.P0().Library[0]));
        Page(game);
        Assert.Equal(Zone.Hand, In(game, deep));
        var (rock, small, theirs) = (Put(game, Rock, P0), Put(game, Creature("Small", 1, 1) with { Types = ["Artifact", "Creature"] }, P0), Put(game, Rock, P1));
        Count(game, small, "+1/+1", 1);
        Page(game);
        var late = Put(game, Rock, P0);
        Assert.True(PT(game, rock) == "5/5" && Now(game, rock).Types.SetEquals(["Artifact", "Creature"]) && PT(game, small) == "6/6");
        Assert.False(Now(game, late).IsCreature || Now(game, theirs).IsCreature);
        Next(game, P1);
        Assert.False(Now(game, rock).IsCreature);
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void The_Mending_of_Dominaria_mills_regrows_and_restores_the_lands(bool yes, Zone after)
    {
        var game = Start(new Do(yes ? "Lightning Bolt|Dead" : "nothing", yes: yes, few: !yes));
        var (bolt, dead) = (Put(game, "Lightning Bolt", P0, Zone.Graveyard), Top(game, Creature("Dead")));
        var theirs = Put(game, "Plains", P1, Zone.Graveyard);
        Cast(game, "The Mending of Dominaria");
        Assert.Equal((after, Zone.Graveyard, 39), (In(game, dead), In(game, bolt), Library(game)));
        if (!yes)
            return;
        Page(game);
        Assert.Equal((3, 37), (game.P0().Graveyard.Count(x => game.State.Object(x).Card.IsLand), Library(game)));
        Page(game);
        Assert.Equal((3, 0, 38), (On(game, "Forest"), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped), Library(game)));
        Assert.Equal((Zone.Library, Zone.Graveyard, 1), (In(game, bolt), In(game, theirs), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Kardur_s_Vicious_Return_sacrifices_discards_and_brings_back(bool yes, int life)
    {
        var game = Start(new Do("Mine|P1", yes: yes));
        var mine = Put(game, Creature("Mine"), P0);
        Cast(game, "Kardur's Vicious Return");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, life), (In(game, mine), Life(game, P1)));
        var (one, two) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Page(game);
        Assert.Equal("Graveyard,Graveyard", Zones(game, one, two));
        if (!yes)
            return;
        Page(game);
        Assert.Equal((Zone.Battlefield, "3/3", true), (In(game, mine), PT(game, mine), Has(game, mine, "Haste")));
        Next(game, P1);
        Assert.True(Has(game, mine, "Haste"));
        Next(game, P0);
        Assert.Equal((false, 1), (Has(game, mine, "Haste"), Counters(game, mine)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Down_Down_to_Goblin_town_robs_amasses_and_drains(bool army)
    {
        var game = Start(new Do("Plains|Foe"));
        var (land, foe) = (Put(game, "Plains", P1, Zone.Hand), Put(game, Creature("Foe"), P1, Zone.Hand));
        var orcs = army ? Put(game, Creature("Orcs", 1, 1, "Army"), P0) : default;
        Cast(game, "Down, Down to Goblin-town");
        Assert.Equal("Hand,Graveyard", Zones(game, land, foe));
        Page(game);
        if (army)
            Assert.True(Tokens(game).Count == 0 && PT(game, orcs) == "2/2" && Now(game, orcs).Subtypes.SetEquals(["Army", "Goblin"]));
        else
            Assert.True(PT(game, Token(game, "Army")) == "1/1" && Counters(game, Token(game, "Army")) == 1 && Now(game, Token(game, "Army")).Subtypes.SetEquals(["Army", "Goblin"]));
        Page(game);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Page(game);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void The_Cruelty_of_Gix_is_read_ahead_to_rob_tutor_or_reanimate(int chapter)
    {
        var game = Start(new Do("Lightning Bolt|Serra Angel", number: chapter));
        var (bolt, angel) = (Put(game, "Lightning Bolt", P1, Zone.Hand), Put(game, "Serra Angel", P1, chapter == 3 ? Zone.Graveyard : Zone.Hand));
        var sought = Put(game, "Lightning Bolt", P0, Zone.Library);
        Cast(game, "The Cruelty of Gix");
        Assert.Equal((Zone.Hand, chapter switch { 1 => Zone.Graveyard, 2 => Zone.Hand, _ => Zone.Battlefield }), (In(game, bolt), In(game, angel)));
        Assert.Equal((chapter == 2 ? Zone.Hand : Zone.Library, chapter == 2 ? 17 : 20), (In(game, sought), Life(game)));
        if (chapter == 3)
            Assert.Equal(P0, Controls(game, angel));
        if (chapter != 1)
            return;
        Page(game);
        Assert.Equal((Zone.Hand, 17), (In(game, sought), Life(game)));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 5)]
    [InlineData(2, 4)]
    public void Behold_the_Unspeakable_shrinks_draws_by_the_hand_and_becomes_a_vision(int held, int hand)
    {
        var game = Start();
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Cast(game, "Behold the Unspeakable // Vision of the Unspeakable");
        var late = Put(game, Bear, P1);
        Assert.Equal(("2/2", "0/2", "2/2"), (PT(game, mine), PT(game, foe), PT(game, late)));
        Next(game, P1);
        Assert.Equal("0/2", PT(game, foe));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, foe));
        for (var i = 0; i < held; i++) Put(game, Bear, P0, Zone.Hand);
        Page(game);
        Assert.Equal((hand, held == 2 ? 1 : 0), (Hand(game), game.Log.OfType<Scryed>().Count()));
        Page(game);
        var vision = game.Find("Vision of the Unspeakable", Zone.Battlefield).Id;
        Assert.True(PT(game, vision) == $"{hand}/{hand}" && Has(game, vision, "Flying") && Has(game, vision, "Trample"));
        Put(game, Bear, P0, Zone.Hand);
        Assert.Equal($"{hand + 1}/{hand + 1}", PT(game, vision));
    }

    [Fact]
    public void The_Parting_of_the_Ways_suspends_travels_in_time_and_breaks_an_artifact()
    {
        var game = Start(new Do("P1|Rock", says: "Remove"));
        var (angel, bolt, bears) = (Top(game, "Serra Angel"), Top(game, "Lightning Bolt"), Top(game, Bear));
        var forest = Top(game, "Forest");
        var (mine, theirs) = (Put(game, Rock, P0), Put(game, Rock, P1));
        Cast(game, "The Parting of the Ways");
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, angel, bolt, bears, forest));
        Assert.Equal((5, 1, 2, 0, 5), (Counters(game, angel, "time"), Counters(game, bolt, "time"), Counters(game, bears, "time"), Counters(game, forest, "time"), game.P0().Exile.Count));
        Begin(game, Step.Upkeep);
        Assert.Equal((4, 1, 17), (Counters(game, angel, "time"), Counters(game, bears, "time"), Life(game, P1)));
        Page(game);
        Assert.Equal((2, Zone.Battlefield), (Counters(game, angel, "time"), In(game, bears)));
        Assert.True(Has(game, bears, "Haste"));
        Page(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, theirs));
    }

    [Theory]
    [InlineData("Forest", Zone.Hand)]
    [InlineData("Lightning Bolt", Zone.Library)]
    public void Esper_Origins_comes_back_from_the_graveyard_as_Maduin(string top, Zone revealed)
    {
        var game = Start(new Do("Dead"));
        var mine = Put(game, Bear, P0);
        var next = Top(game, top);
        var dead = Top(game, Creature("Dead"));
        var origins = Cast(game, "Esper Origins // Summon: Esper Maduin");
        Assert.Equal((22, "Graveyard,Library,Graveyard"), (Life(game), Zones(game, dead, next, origins)));
        Mana(game);
        Top(game, Creature("Dead"));
        Play(game, origins);
        var maduin = game.Find("Summon: Esper Maduin", Zone.Battlefield);
        Assert.Equal((24, 1, 1, "4/4", P0), (Life(game), maduin.CountersOf("finality"), maduin.CountersOf("lore"), PT(game, maduin.Id), maduin.Controller));
        Assert.Equal(revealed, In(game, next));
        Next(game, P0);
        Count(game, maduin.Id, "lore", 1);
        Assert.Equal((2, 2), (game.P0().Pool.Of(Color.Green), game.P0().Pool.Total));
        Page(game);
        Assert.Equal(("4/4", true, Zone.Exile), (PT(game, mine), Has(game, mine, "Trample"), In(game, maduin.Id)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Serra Angel", true, 15, Zone.Battlefield)]
    [InlineData("Serra Angel", false, 15, Zone.Hand)]
    [InlineData("Lightning Bolt", true, 20, Zone.Hand)]
    [InlineData("Sol Ring", true, 20, Zone.Hand)]
    public void The_Creation_of_Avacyn_hides_a_card_and_makes_her(string card, bool yes, int life, Zone after)
    {
        var game = Start(new Do(card, yes: yes));
        var hidden = Put(game, card, P0, Zone.Library);
        Cast(game, "The Creation of Avacyn");
        Assert.Equal((Zone.Exile, true, 20), (In(game, hidden), game.State.Object(hidden).FaceDown, Life(game)));
        Page(game);
        Assert.Equal((Zone.Exile, false, life), (In(game, hidden), game.State.Object(hidden).FaceDown, Life(game)));
        Page(game);
        Assert.Equal((after, life), (In(game, hidden), Life(game)));
    }

    [Theory]
    [InlineData(20, 3)]
    [InlineData(19, 1)]
    public void Nightmares_and_Daydreams_mills_by_mana_value_and_draws_by_the_graveyard(int grave, int drawn)
    {
        var game = Start(new Do("P1"));
        Cast(game, "Nightmares and Daydreams");
        Cast(game, "Divination");
        Assert.Equal(37, Library(game, P1));
        Cast(game, Bear);
        Assert.Equal(37, Library(game, P1));
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(36, Library(game, P1));
        Next(game, P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal(36, Library(game, P1));
        Page(game, 2);
        // Two chapters now, each with its own trigger.
        Cast(game, "Lightning Bolt");
        Assert.Equal(34, Library(game, P1));
        while (game.P1().Graveyard.Count < grave) Put(game, Bear, P1, Zone.Graveyard);
        var hand = Hand(game);
        Page(game);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Theory]
    [InlineData("Creature", true, 1)]
    [InlineData("Enchantment", true, 1)]
    [InlineData("Artifact", true, 0)]
    [InlineData("Creature", false, 0)]
    public void Tymaret_Calls_the_Dead_trades_a_card_for_a_zombie(string type, bool yes, int zombies)
    {
        var game = Start(new Do("Dead", yes: yes, few: !yes));
        var dead = Put(game, Thing("Dead", "{1}", type), P0, Zone.Graveyard);
        Put(game, Creature("Foe", type: "Zombie"), P1);
        Cast(game, "Tymaret Calls the Dead");
        Assert.Equal((37, zombies, zombies == 1 ? Zone.Exile : Zone.Graveyard), (Library(game), Kind(game, "Zombie"), In(game, dead)));
        Page(game);
        Assert.Equal((34, zombies), (Library(game), Kind(game, "Zombie")));
        Put(game, Creature("Mine", type: "Zombie"), P0);
        Page(game);
        Assert.Equal((21 + zombies, 1 + zombies), (Life(game), Scried(game)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void The_First_Eruption_needs_a_mountain_for_its_last(bool mountain, int damage)
    {
        var game = Start(new Do());
        var (walker, flier, foe) = (Put(game, Creature("Walker", 2, 9), P0), Put(game, "Serra Angel"), Put(game, Creature("Foe", 2, 9), P1));
        var lands = mountain ? new[] { Put(game, "Mountain"), Put(game, "Mountain") } : [];
        var saga = Cast(game, "The First Eruption");
        Assert.Equal((1, 0, 1), (Damage(game, walker), Damage(game, flier), Damage(game, foe)));
        Next(game, P0);
        Count(game, saga, "lore", 1);
        Assert.Equal((2, 2), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
        Page(game);
        Assert.Equal((damage, damage, damage, lands.Length / 2), (Damage(game, walker), Damage(game, flier), Damage(game, foe), On(game, "Mountain")));
    }

    [Theory]
    [InlineData("Mine", Zone.Exile)]
    [InlineData("Forest", Zone.Exile)]
    [InlineData("Lent", Zone.Exile)]
    [InlineData("Rock", Zone.Battlefield)]
    [InlineData("Foe", Zone.Battlefield)]
    public void Roll_Roll_Roll_Roll_sends_mine_away_until_the_end_step(string wanted, Zone away)
    {
        var game = Start(new Do(wanted, few: true));
        var lent = Put(game, Creature("Lent"), P1, Zone.Hand);
        game.MoveToZone(lent, Zone.Battlefield, P0);
        var ids = new Dictionary<string, ObjectId>
        {
            ["Lent"] = lent, ["Mine"] = Put(game, Creature("Mine"), P0), ["Forest"] = Put(game, "Forest"), ["Rock"] = Put(game, Rock, P0), ["Foe"] = Put(game, Creature("Foe"), P1),
        };
        Count(game, ids[wanted], "+1/+1", 1);
        var saga = Cast(game, "Roll-Roll-Roll-Roll");
        Assert.Equal(away, In(game, ids[wanted]));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, away == Zone.Exile ? 0 : 1, wanted is "Lent" or "Foe" ? P1 : P0), (In(game, ids[wanted]), Counters(game, ids[wanted]), Controls(game, ids[wanted])));
        Page(game, 2);
        Assert.Equal(Zone.Battlefield, In(game, saga));
        Page(game);
        Assert.Equal(Zone.Graveyard, In(game, saga));
    }

    [Theory]
    [InlineData("Hero", "{3}", true, true)]
    [InlineData("Hero", "{3}", false, false)]
    [InlineData("Hero", "{4}", true, false)]
    [InlineData("Bear", "{3}", true, false)]
    public void Origin_of_the_Avengers_puts_in_a_small_hero_or_draws(string type, string cost, bool yes, bool enters)
    {
        var game = Start(new Do("Held", yes: yes, few: true));
        var (held, foe) = (Put(game, Creature("Held", 2, 2, type, cost), P0, Zone.Hand), Put(game, Bear, P1));
        Cast(game, "Origin of the Avengers");
        Assert.Equal(2, Scried(game));
        Page(game);
        Assert.Equal((enters ? Zone.Battlefield : Zone.Hand, enters ? 0 : 2), (In(game, held), Hand(game)));
        var mine = Put(game, Bear, P0);
        Page(game);
        Assert.Equal((1, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void Of_Herbs_and_Stewed_Rabbit_feeds_halflings()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Put(game, Food, P1);
        Put(game, Food, P0);
        Cast(game, "Of Herbs and Stewed Rabbit");
        Assert.Equal((1, 1), (Counters(game, mine), Kind(game, "Food")));
        Page(game);
        Assert.Equal((1, 2), (Hand(game), Kind(game, "Food")));
        Page(game);
        Assert.Equal((3, "1/1", true), (Kind(game, "Halfling"), PT(game, Token(game, "Halfling")), Now(game, Token(game, "Halfling")).Colors.SetEquals([Color.White])));
    }

    [Fact]
    public void Of_Herbs_and_Stewed_Rabbit_needs_no_creature_for_its_food()
    {
        var game = Start();
        Cast(game, "Of Herbs and Stewed Rabbit");
        Assert.Equal(1, Kind(game, "Food"));
    }

    [Fact]
    public void Ajani_Fells_the_Godsire_and_puts_a_cat_on_watch()
    {
        var game = Start(new Do("Small|Mine|Foe"));
        var (mine, small, foe) = (Put(game, Creature("Mine", 3, 3), P0), Put(game, Creature("Small", 2, 5), P1), Put(game, Creature("Foe", 3, 3), P1));
        Cast(game, "Ajani Fells the Godsire");
        Assert.Equal("Battlefield,Battlefield,Exile", Zones(game, mine, small, foe));
        Page(game);
        var cat = Token(game, "Cat");
        Assert.Equal(("2/1", 1, 0, true), (PT(game, cat), Counters(game, mine, "vigilance"), Counters(game, cat, "vigilance"), Now(game, cat).Subtypes.Contains("Warrior")));
        Next(game, P0);
        Assert.True(Has(game, mine, "Vigilance"));
        Page(game);
        Assert.True(Has(game, mine, "DoubleStrike") && !Has(game, cat, "DoubleStrike"));
    }

    [Theory]
    [InlineData(1, 11)]
    [InlineData(0, 14)]
    public void Summon_Kujata_strikes_two_freezes_three_and_burns_a_card(int held, int life)
    {
        var game = Start(new Do("One|Two|Three|Card"));
        var foes = new[] { "One", "Two", "Three", "Four" }.Select(x => Put(game, Creature(x, 1, 9), P1)).ToArray();
        var kujata = Cast(game, "Summon: Kujata");
        Assert.Equal((3, 3, 0, 0), (Damage(game, foes[0]), Damage(game, foes[1]), Damage(game, foes[2]), Damage(game, foes[3])));
        Assert.True(Has(game, kujata, "Haste") && PT(game, kujata) == "7/5");
        Page(game);
        // None of the three can block; the fourth does, and trample goes through.
        Fight(game, [kujata], [.. foes.Select(x => (x, kujata)).Take(3)]);
        Assert.Equal(13, Life(game, P1));
        game.Emit(new Untapped(kujata));
        Combat(game, Step.BeginCombat, null);
        Combat(game, Step.DeclareAttackers, [kujata]);
        Combat(game, Step.DeclareBlockers, [kujata], (foes[3], kujata));
        Assert.True(game.State.Object(foes[3]).Blocks(kujata));
        Combat(game, Step.EndCombat, null);
        game.Emit(new LifeChanged(P1, 1, "gain"));
        if (held > 0)
            Put(game, Creature("Card", cost: "{2}{G}"), P0, Zone.Hand);
        Page(game);
        Assert.Equal((2, life), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Origin_of_Iron_Man_holds_a_creature_while_it_stays()
    {
        var game = Start(new Do("Foe|Heavy|Relic"));
        var (foe, other) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1));
        Cast(game, "Origin of Iron Man");
        Assert.True(Tapped(game, foe) && !Tapped(game, other));
        game.Emit(new Tapped(other));
        void Untaps()
        {
            Next(game, P1, Step.Upkeep);
            Combat(game, Step.Untap, null);
        }
        Untaps();
        Assert.True(Tapped(game, foe) && !Tapped(game, other));
        Next(game, P0);
        var hand = Hand(game);
        Page(game);
        Assert.Equal(hand + 2, Hand(game));
        Untaps();
        Assert.True(Tapped(game, foe));
        Next(game, P0);
        var (heavy, relic) = (Put(game, Thing("Heavy", "{6}", "Artifact"), P0, Zone.Hand), Put(game, Thing("Relic", "{5}", "Artifact"), P0, Zone.Hand));
        Page(game);
        Assert.Equal("Hand,Battlefield", Zones(game, heavy, relic));
        Untaps();
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Giant", true, 18)]
    [InlineData("Giant", false, 20)]
    [InlineData("Bear", true, 20)]
    public void Invasion_of_the_Giants_reveals_one_to_hurt_and_cheapens_the_next(string type, bool yes, int life)
    {
        var game = Start(new Do("Held", yes: yes, few: !yes));
        var held = Put(game, Creature("Held", 4, 4, type, "{3}{R}"), P0, Zone.Hand);
        Cast(game, "Invasion of the Giants");
        Assert.Equal(2, Scried(game));
        Page(game);
        Assert.Equal((2, 20, life, Zone.Hand), (Hand(game), Life(game), Life(game, P1), In(game, held)));
        Next(game, P0);
        Page(game);
        var second = Put(game, Creature("Second", 4, 4, "Giant", "{3}{R}"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        Assert.Equal((type == "Giant", true), (Offered(game, held), Offered(game, second)));
        Play(game, second);
        Assert.Equal((Zone.Battlefield, 0), (In(game, second), game.P0().Pool.Total));
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        Assert.False(Offered(game, held));
    }

    [Fact]
    public void Korvold_and_the_Noble_Thief_plays_what_it_stole_this_turn()
    {
        var game = Start(new Do("P1"));
        var (bolt, bears, plains) = (Top(game, "Lightning Bolt", P1), Top(game, Lions, P1), Top(game, "Plains", P1));
        Cast(game, "Korvold and the Noble Thief");
        Assert.Equal(1, Kind(game, "Treasure"));
        Page(game);
        Assert.Equal(2, Kind(game, "Treasure"));
        Page(game);
        Assert.Equal("Exile,Exile,Exile", Zones(game, bolt, bears, plains));
        Mana(game);
        Play(game, plains);
        Assert.Equal((Zone.Battlefield, P0), (In(game, plains), Controls(game, plains)));
        Play(game, bolt);
        Assert.Equal((17, Zone.Graveyard, P1), (Life(game, P1), In(game, bolt), game.State.Object(bolt).Owner));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, bears));
    }

    [Fact]
    public void Fall_of_Gil_galad_sells_a_life_for_two_cards()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 5, 9), P1));
        Cast(game, "Fall of Gil-galad");
        Assert.Single(game.Log.OfType<Scryed>());
        Page(game);
        Assert.Equal("4/4", PT(game, mine));
        Page(game);
        Assert.Equal((Zone.Graveyard, 4, 2), (In(game, mine), Damage(game, foe), Hand(game)));
    }

    [Fact]
    public void Fall_of_Gil_galad_needs_nobody_to_fight_and_lasts_the_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 5), P0);
        Cast(game, "Fall of Gil-galad");
        Page(game, 2);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Damage(game, mine)));
        Next(game, P1);
        Dies(game, mine);
        Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Summon_Esper_Valigarmanda_pays_for_the_spells_it_took()
    {
        var game = Start(new Do("Dead|Lightning Bolt|Divination|P1"));
        var (dead, bolt, sorcery) = (Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, "Lightning Bolt", P0, Zone.Graveyard), Put(game, "Divination", P1, Zone.Graveyard));
        var drake = Cast(game, "Summon: Esper Valigarmanda");
        Assert.Equal("Graveyard,Exile,Exile", Zones(game, dead, bolt, sorcery));
        Assert.True(Has(game, drake, "Flying") && Has(game, drake, "Haste") && PT(game, drake) == "3/3");
        Next(game, P0);
        Count(game, drake, "lore", 1);
        Assert.Equal((17, 1, Zone.Graveyard), (Life(game, P1), game.P0().Pool.Of(Color.Red), In(game, bolt)));
        Next(game, P0);
        Count(game, drake, "lore", 1);
        Assert.Equal((2, 0, Zone.Graveyard), (Hand(game), game.P0().Pool.Total, In(game, sorcery)));
        Next(game, P0);
        Count(game, drake, "lore", 1);
        Assert.Equal((4, Zone.Graveyard), (game.P0().Pool.Of(Color.Red), In(game, drake)));
    }

    [Fact]
    public void The_Shattered_States_Era_borrows_cheers_and_conquers()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        game.Emit(new Tapped(foe));
        Cast(game, "The Shattered States Era // Nameless Conqueror");
        Assert.Equal((P0, false, true), (Controls(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal((P1, false), (Controls(game, foe), Has(game, foe, "Haste")));
        Next(game, P0);
        Page(game);
        Assert.Equal(("3/2", "2/2"), (PT(game, mine), PT(game, foe)));
        Page(game);
        var conqueror = game.Find("Nameless Conqueror", Zone.Battlefield).Id;
        Assert.True(PT(game, conqueror) == "3/3" && Has(game, conqueror, "Trample") && Has(game, conqueror, "Haste") && Controls(game, conqueror) == P0);
    }

    [Fact]
    public void Scroll_of_Isildur_steals_stuns_and_counts_the_tapped()
    {
        var game = Start(new Do("Relic|One|Two"));
        var (relic, mine) = (Put(game, Rock with { Name = "Relic" }, P1), Put(game, Creature("Mine"), P0));
        var foes = new[] { "One", "Two", "Three", "Four" }.Select(x => Put(game, Creature(x), P1)).ToArray();
        Cast(game, "Scroll of Isildur");
        Assert.Equal((P0, (ObjectId?)mine), (Controls(game, relic), Bearer(game)));
        Page(game);
        Assert.Equal("True1,True1,False0,False0", string.Join(",", foes.Select(x => $"{Tapped(game, x)}{Counters(game, x, "stun")}")));
        game.Emit(new Tapped(foes[2]));
        game.Emit(new Tapped(mine));
        Page(game);
        Assert.Equal((3, P1), (Hand(game), Controls(game, relic)));
    }

    [Fact]
    public void Okiba_Reckoner_Raid_drains_twice_and_leaves_a_captain()
    {
        var game = Start();
        var (car, theirs) = (Put(game, "Smuggler's Copter"), Put(game, "Smuggler's Copter", P1));
        Cast(game, "Okiba Reckoner Raid // Nezumi Road Captain");
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Page(game);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        Page(game);
        var captain = game.Find("Nezumi Road Captain", Zone.Battlefield).Id;
        Assert.True(PT(game, captain) == "2/2" && Has(game, captain, "Menace") && Has(game, car, "Menace") && !Has(game, theirs, "Menace"));
    }

    [Fact]
    public void Summon_Ixion_holds_a_creature_and_strengthens_two()
    {
        var game = Start(new Do("Mine|Foe|Summon: Ixion"));
        var (mine, other, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Other"), P0), Put(game, Creature("Foe"), P1));
        var ixion = Cast(game, "Summon: Ixion");
        Assert.Equal(("Battlefield,Exile", true), (Zones(game, mine, foe), Has(game, ixion, "FirstStrike")));
        Page(game);
        Assert.Equal((1, 1, 0, 22), (Counters(game, mine), Counters(game, ixion), Counters(game, other), Life(game)));
        Page(game);
        Assert.Equal((2, 24, Zone.Graveyard), (Counters(game, mine), Life(game), In(game, ixion)));
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Controls(game, foe)));
    }

    [Fact]
    public void War_of_the_Last_Alliance_calls_legends_and_strikes_twice()
    {
        var game = Start(new Do("Common|Jhoira|Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Bear, P1);
        Put(game, Creature("Common"), P0, Zone.Library);
        var hero = Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0, Zone.Library);
        Cast(game, "War of the Last Alliance");
        Assert.Equal((1, Zone.Hand), (Hand(game), In(game, hero)));
        Page(game);
        Assert.Equal(1, Hand(game));
        Page(game);
        Assert.True(Has(game, mine, "DoubleStrike") && !Has(game, foe, "DoubleStrike") && Bearer(game) == mine);
        Next(game, P0);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void Oath_of_Eorl_musters_and_crowns()
    {
        var game = Start(new Do("Bear|Mine"));
        var (mine, bear) = (Put(game, Creature("Mine", type: "Human"), P0), Put(game, Creature("Bear"), P0));
        Cast(game, "Oath of Eorl");
        Assert.Equal((2, "1/1"), (Kind(game, "Soldier"), PT(game, Token(game, "Soldier"))));
        Page(game);
        var knight = Token(game, "Knight");
        Assert.True(Kind(game, "Knight") == 2 && PT(game, knight) == "2/2" && Has(game, knight, "Trample") && Has(game, knight, "Haste") && Now(game, knight).Colors.SetEquals([Color.Red]) && Now(game, knight).Subtypes.Contains("Human"));
        Page(game);
        Assert.Equal((1, 0, P0), (Counters(game, mine, "indestructible"), Counters(game, bear, "indestructible"), game.State.Monarch));
        Next(game, P1);
        Assert.True(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void Summon_Anima_draws_in_pain_and_ends_in_oblivion()
    {
        var game = Start(new Do(), new Do("Weak"));
        var (mine, weak, strong) = (Put(game, Bear, P0), Put(game, Creature("Weak"), P1), Put(game, Creature("Strong"), P1));
        var anima = Cast(game, "Summon: Anima");
        Assert.Equal((1, 19, true, "4/4"), (Hand(game), Life(game), Has(game, anima, "Menace"), PT(game, anima)));
        Page(game, 2);
        Assert.Equal((3, 17, 20), (Hand(game), Life(game), Life(game, P1)));
        Page(game);
        Assert.Equal((3, 17, 17, "Battlefield,Graveyard,Battlefield,Graveyard"), (Hand(game), Life(game), Life(game, P1), Zones(game, mine, weak, strong, anima)));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Legend", true)]
    [InlineData("Saga", true)]
    [InlineData("Creature", false)]
    public void Ballad_of_the_Black_Flag_keeps_the_historic_and_cheapens_it(string kind, bool taken)
    {
        var card = kind switch
        {
            "Artifact" => Thing("Prize", "{3}", "Artifact"),
            "Legend" => Creature("Prize", cost: "{3}") with { Supertypes = ["Legendary"] },
            "Saga" => Thing("Prize", "{3}", "Enchantment") with { Subtypes = ["Saga"] },
            _ => Creature("Prize", cost: "{3}"),
        };
        var game = Start(new Do("Prize"));
        var old = Put(game, card, P0, Zone.Graveyard);
        var prize = Top(game, card);
        Cast(game, "Ballad of the Black Flag");
        Assert.Equal((37 + 1, taken ? Zone.Hand : Zone.Graveyard, Zone.Graveyard), (Library(game), In(game, prize), In(game, old)));
        Page(game, 2);
        Next(game, P0);
        Page(game);
        var held = Enumerable.Range(0, 2).Select(_ => Put(game, card, P0, Zone.Hand)).ToArray();
        foreach (var id in held)
        {
            game.Emit(new ManaAdded(P0, Color.Red, 1));
            Assert.Equal(taken, Offered(game, id));
            if (taken)
                Play(game, id);
        }
    }

    [Fact]
    public void Kraven_s_Last_Hunt_hits_with_the_greatest_power_in_the_graveyard()
    {
        var game = Start(new Do("Foe|Mine|Giant"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe", 9, 9), P1));
        Put(game, Creature("Theirs", 8, 8), P1, Zone.Graveyard);
        Put(game, Creature("Rat", 1, 1), P0, Zone.Graveyard);
        var giant = Top(game, Creature("Giant", 5, 5));
        Cast(game, "Kraven's Last Hunt");
        Assert.Equal((36, 5), (Library(game), Damage(game, foe)));
        Page(game);
        Assert.Equal(("4/4", "9/9"), (PT(game, mine), PT(game, foe)));
        Page(game);
        Assert.Equal(Zone.Hand, In(game, giant));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Restoration_of_Eiganjo_rebuilds_for_a_discard(bool yes)
    {
        var game = Start(new Do("Plains|Heavy|Lightning Bolt|Small", yes: yes));
        Put(game, "Plains", P0, Zone.Library);
        var (small, heavy, bolt) = (Put(game, Creature("Small"), P0, Zone.Graveyard), Put(game, Creature("Heavy", cost: "{3}"), P0, Zone.Graveyard), Put(game, "Lightning Bolt", P0, Zone.Graveyard));
        Cast(game, "The Restoration of Eiganjo // Architect of Restoration");
        Assert.Equal((1, "Plains"), (Hand(game), game.State.Object(game.P0().Hand[0]).Card.Name));
        var plains = game.P0().Hand[0];
        Put(game, Bear, P0, Zone.Hand);
        Page(game);
        // The discarded land is itself a permanent card of mana value 0, and wanted first.
        Assert.Equal(yes ? "Battlefield,Graveyard,Graveyard,Graveyard" : "Hand,Graveyard,Graveyard,Graveyard", Zones(game, plains, small, heavy, bolt));
        Assert.Equal(yes, Tapped(game, plains));
        Page(game);
        var architect = game.Find("Architect of Restoration", Zone.Battlefield).Id;
        Assert.Equal(("3/4", true), (PT(game, architect), Has(game, architect, "Vigilance")));
        Ready(game);
        Fight(game, [architect]);
        Assert.Equal((1, "1/1", true), (Kind(game, "Spirit"), PT(game, Token(game, "Spirit")), Now(game, Token(game, "Spirit")).Colors.IsEmpty));
        Next(game, P1);
        var foe = Put(game, Bear, P1);
        Fight(game, [foe], (architect, foe));
        Assert.Equal(2, Kind(game, "Spirit"));
    }

    [Theory]
    [InlineData("Dead", true, Zone.Hand)]
    [InlineData("Lightning Bolt", true, Zone.Graveyard)]
    [InlineData("Dead", false, Zone.Graveyard)]
    public void Awaken_the_Honored_Dead_destroys_mills_and_awakens_for_a_discard(string wanted, bool yes, Zone after)
    {
        var game = Start(new Do($"Plains|Relic|Card|{wanted}", yes: yes));
        var (land, relic) = (Put(game, "Plains", P1), Put(game, Rock with { Name = "Relic" }, P1));
        Cast(game, "Awaken the Honored Dead");
        Assert.Equal("Battlefield,Graveyard", Zones(game, land, relic));
        Page(game);
        Assert.Equal((37, 3), (Library(game), game.P0().Graveyard.Count));
        var dead = Put(game, wanted == "Dead" ? Creature("Dead") : Named(wanted), P0, Zone.Graveyard);
        var card = Put(game, "Divination", P0, Zone.Hand);
        Page(game);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Hand, after, 1), (In(game, card), In(game, dead), Hand(game)));
    }

    [Fact]
    public void Summon_Primal_Garuda_strikes_the_tapped_and_lifts_another()
    {
        var game = Start(new Do("Untapped|Tapped|Summon: Primal Garuda|Mine"));
        var (untapped, foe, mine) = (Put(game, Creature("Untapped", 2, 9), P1), Put(game, Creature("Tapped", 2, 9), P1), Put(game, Creature("Mine"), P0));
        game.Emit(new Tapped(foe));
        var garuda = Cast(game, "Summon: Primal Garuda");
        Assert.Equal((0, 4, true), (Damage(game, untapped), Damage(game, foe), Has(game, garuda, "Flying")));
        Page(game);
        Assert.Equal(("3/2", true, "3/3"), (PT(game, mine), Has(game, mine, "Flying"), PT(game, garuda)));
        Next(game, P0);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
        Page(game);
        Assert.Equal(("3/2", Zone.Graveyard), (PT(game, mine), In(game, garuda)));
    }

    [Fact]
    public void The_Princess_Takes_Flight_and_the_exiled_one_comes_home()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        Cast(game, "The Princess Takes Flight");
        Assert.Equal("Battlefield,Exile", Zones(game, mine, foe));
        Page(game);
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Flying")));
        Next(game, P0);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
        Page(game);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Controls(game, foe)));
    }

    [Fact]
    public void Origin_of_Captain_America_trains_shields_and_stuns()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        Cast(game, "Origin of Captain America");
        Assert.True(PT(game, mine) == "3/3" && Has(game, mine, "FirstStrike") && Has(game, mine, "Vigilance"));
        Next(game, P0);
        Assert.True(PT(game, mine) == "3/3" && !Has(game, mine, "FirstStrike") && !Has(game, mine, "Vigilance"));
        Page(game);
        var shield = Tokens(game).Single();
        Assert.True(shield.Card.Name == "Sturdy Shield" && Now(game, shield.Id).Types.SetEquals(["Artifact"]) && Now(game, shield.Id).Subtypes.Contains("Equipment") && Now(game, shield.Id).Colors.IsEmpty);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Take(Abilities(game, shield.Id).Single(), P0);
        Settle(game);
        Assert.Equal(("4/5", 0), (PT(game, mine), game.P0().Pool.Total));
        Dies(game, mine);
        Page(game);
        Assert.Equal((true, 1), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Fact]
    public void Summon_Knights_of_Round_musters_twelve_and_makes_them_last()
    {
        var game = Start();
        var foe = Put(game, Bear, P1);
        var knights = Cast(game, "Summon: Knights of Round");
        Assert.Equal((3, "2/2", true), (Kind(game, "Knight"), PT(game, Token(game, "Knight")), Has(game, knights, "Indestructible")));
        Page(game, 3);
        Assert.Equal((12, Zone.Battlefield), (Kind(game, "Knight"), In(game, knights)));
        Page(game);
        Assert.Equal(("2/2", 0, Zone.Graveyard), (PT(game, foe), Counters(game, foe, "indestructible"), In(game, knights)));
        Assert.All(Tokens(game), x => Assert.Equal(("4/4", 1), (PT(game, x.Id), x.CountersOf("indestructible"))));
        Next(game, P1);
        Assert.All(Tokens(game), x => Assert.Equal(("2/2", true), (PT(game, x.Id), Has(game, x.Id, "Indestructible"))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Yotia_Declares_War_is_read_ahead_to_build_shoot_or_wake(int chapter)
    {
        var game = Start(new Do("Rock|Foe", number: chapter));
        var (one, two, spent, foe) = (Put(game, Rock, P0), Put(game, Rock with { Name = "Other Rock" }, P0), Put(game, Rock, P0), Put(game, Creature("Foe", 1, 9), P1));
        game.Emit(new Tapped(spent));
        Cast(game, "Yotia Declares War");
        if (chapter == 1)
        {
            var thopter = Tokens(game).Single();
            Assert.True(thopter.Card.Name == "Ornithopter" && PT(game, thopter.Id) == "0/2" && Has(game, thopter.Id, "Flying") && Now(game, thopter.Id).Types.SetEquals(["Artifact", "Creature"]) && Now(game, thopter.Id).Subtypes.Contains("Thopter"));
            Page(game);
        }
        else
            Assert.Empty(Tokens(game));
        if (chapter < 3)
            Assert.Equal((1, true, false), (Damage(game, foe), Tapped(game, one), Tapped(game, two)));
        else
        {
            Assert.Equal(("4/4", false, false), (PT(game, one), Now(game, two).IsCreature, Tapped(game, one)));
            Next(game, P1);
            Assert.False(Now(game, one).IsCreature);
        }
    }

    [Fact]
    public void Yotia_Declares_War_deals_as_much_as_was_tapped()
    {
        var game = Start(new Do("Rock|Foe", number: 2));
        for (var i = 0; i < 3; i++) Put(game, Rock, P0);
        Put(game, Rock, P1);
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, "Yotia Declares War");
        Assert.Equal(3, Damage(game, foe));
    }

    [Fact]
    public void An_enchantment_that_enters_as_a_copy_of_a_saga_has_its_first_chapter()
    {
        var game = Start(new Do("The Triumph of Anax|Mine"), new Do("Theirs"));
        var mine = Put(game, Creature("Mine"), P0);
        Put(game, Creature("Theirs"), P1);
        Put(game, "The Triumph of Anax", P1);
        Settle(game);
        Assert.Equal("2/2", PT(game, mine));
        var copy = Cast(game, "Copy Enchantment");
        Assert.Equal((1, "3/2", true), (Counters(game, copy, "lore"), PT(game, mine), Has(game, mine, "Trample")));
        Page(game);
        Assert.Equal((2, "5/2"), (Counters(game, copy, "lore"), PT(game, mine)));
    }

    [Fact]
    public void A_copied_saga_spell_becomes_a_token_with_its_first_chapter()
    {
        var game = Start(new Do("The Triumph of Anax|Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Put(game, "The Sixth Doctor");
        Cast(game, "The Triumph of Anax");
        var token = Tokens(game).Single(x => x.Card.Name == "The Triumph of Anax").Id;
        Assert.Equal((2, 1, "4/2"), (On(game, "The Triumph of Anax"), Counters(game, token, "lore"), PT(game, mine)));
    }

    [Fact]
    public void The_Ancient_One_mills_by_the_card_discarded_not_the_one_drawn()
    {
        var game = Start(new Do("P1|Dear"));
        var one = Put(game, "The Ancient One");
        Put(game, Creature("Dear", cost: "{4}{G}"), P0, Zone.Hand);
        Top(game, Creature("Cheap", cost: "{G}"));
        for (var i = 0; i < 8; i++)
            Top(game, Bear, P1);
        var library = Library(game, P1);
        Mana(game);
        Use(game, one);
        Assert.Equal((1, library - 5), (Hand(game), Library(game, P1)));
    }

    [Fact]
    public void Tetravites_cant_be_enchanted()
    {
        var game = Start(new Do("Tetravite|Tetravus", no: "exile"));
        Cast(game, "Tetravus");
        Begin(game, Step.Upkeep);
        var tetravite = Token(game, "Tetravite");
        game.Emit(new StepBegan(Step.Main1, P0));
        var aura = Cast(game, "Pacifism");
        Assert.NotEqual(tetravite, game.State.Object(aura).AttachedTo);
        Assert.True(Has(game, tetravite, "Flying"));
    }

    /// <summary>Plays a card that rolls a d20 in game after game until every row of its table has come up, and checks each by what was rolled.</summary>
    static void EveryRow(Func<Game> start, Action<Game, int> play, params int[] rows)
    {
        var seen = new HashSet<int>();
        for (var before = 0; before < 200 && seen.Count < rows.Length; before++)
        {
            var game = start();
            for (var i = 0; i < before; i++)
                Rolls(game).Next(20);
            play(game, -1);
            var rolled = Assert.Single(game.LastDice);
            play(game, rolled);
            seen.Add(rows.Last(x => x <= rolled));
        }
        Assert.Equal(rows.Length, seen.Count);
    }

    static GameRandom Rolls(Game game) => (GameRandom)typeof(Game).GetFields(Hidden).First(x => x.FieldType == typeof(GameRandom)).GetValue(game);

    [Fact]
    public void Swarming_Goblins_brings_one_two_or_three()
    {
        EveryRow(() => Start(), (game, rolled) =>
        {
            if (rolled < 0)
                Cast(game, "Swarming Goblins");
            else
                Assert.Equal((rolled == 20 ? 3 : rolled >= 10 ? 2 : 1, 1, "1/1", true), (Kind(game, "Goblin"), On(game, "Swarming Goblins"), PT(game, Token(game, "Goblin")), Now(game, Token(game, "Goblin")).Colors.SetEquals([Color.Red])));
        }, 1, 10, 20);
    }

    [Fact]
    public void Farideh_s_Fireball_burns_both_or_only_them()
    {
        EveryRow(() => Start(new Do("Foe")), (game, rolled) =>
        {
            if (rolled < 0)
            {
                Put(game, Creature("Foe", 1, 9), P1);
                Cast(game, "Farideh's Fireball");
            }
            else
                Assert.Equal((5, rolled >= 10 ? 20 : 18, 18), (Damage(game, game.Find("Foe").Id), Life(game), Life(game, P1)));
        }, 1, 10);
    }

    [Fact]
    public void Djinni_Windseer_scries_by_the_roll()
    {
        EveryRow(() => Start(), (game, rolled) =>
        {
            if (rolled < 0)
                Assert.True(Has(game, Cast(game, "Djinni Windseer"), "Flying"));
            else
                Assert.Equal(rolled == 20 ? 3 : rolled >= 10 ? 2 : 1, Scried(game));
        }, 1, 10, 20);
    }

    [Fact]
    public void Overwhelming_Encounter_pumps_or_puts_counters()
    {
        EveryRow(() => Start(), (game, rolled) =>
        {
            if (rolled < 0)
            {
                Put(game, Creature("Mine"), P0);
                Put(game, Creature("Foe"), P1);
                Cast(game, "Overwhelming Encounter");
                return;
            }
            var (mine, foe) = (game.Find("Mine").Id, game.Find("Foe").Id);
            Assert.True(Has(game, mine, "Vigilance") && Has(game, mine, "Trample") && !Has(game, foe, "Trample"));
            Assert.Equal((rolled == 20 ? "6/6" : "4/4", rolled == 20 ? 4 : rolled >= 10 ? 2 : 0, "2/2"), (PT(game, mine), Counters(game, mine), PT(game, foe)));
            Next(game, P1);
            Assert.Equal((rolled == 20 ? "6/6" : rolled >= 10 ? "4/4" : "2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
        }, 1, 10, 20);
    }
}
