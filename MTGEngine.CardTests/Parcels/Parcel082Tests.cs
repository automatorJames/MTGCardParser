namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 082: "you may …; if you do, …", "if you don't", and what an effect's own result decides.</summary>
public sealed class Parcel082Tests : CardPlay
{
    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId[] Lands(Game game, string name, int count, PlayerId? owner = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
    }

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>Whether the card may be played with the mana there is.</summary>
    static bool Offered(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Terastodon_declined_makes_no_Elephants(bool yes, int elephants)
    {
        var game = Start(new Do("Mind Stone", yes: yes));
        var stone = Put(game, "Mind Stone", P1);
        Cast(game, "Terastodon");
        Assert.Equal((elephants, yes ? Zone.Graveyard : Zone.Battlefield), (On(game, "Elephant", P1), In(game, stone)));
    }

    [Theory]
    [InlineData("One|Two", 4, "TT", 0)]
    [InlineData("One|Two", 8, "FF", 8)]
    [InlineData("One", 4, "FT", 4)]
    public void Magnetic_Mountain_wakes_only_what_is_paid_for(string wakes, int lands, string tapped, int spent)
    {
        var game = Start(null, new Do(wakes));
        Cast(game, "Magnetic Mountain");
        var them = new[] { Put(game, Creature("One", cost: "{U}"), P1), Put(game, Creature("Two", cost: "{U}"), P1) };
        var plains = Lands(game, "Plains", lands, P1);
        Tap(game, them);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((tapped, spent), (string.Concat(them.Select(x => Tapped(game, x) ? 'T' : 'F')), plains.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Aligned_Heart_gone_makes_as_many_Monks_as_it_had_counters()
    {
        var game = Start();
        var it = Put(game, "Aligned Heart");
        Count(game, it, "rally", 2);
        Cast(game, Bear);
        Cast(game, Bear, settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((2, 0), (Tokens(game).Count, Counters(game, it, "rally")));
    }

    [Fact]
    public void Mimic_Vat_lets_go_of_the_card_it_held()
    {
        var game = Start();
        Put(game, "Mimic Vat");
        var (one, two) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1));
        Dies(game, one);
        Assert.Equal(Zone.Exile, In(game, one));
        Dies(game, two);
        Assert.Equal("Graveyard,Exile", Zones(game, one, two));
    }

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    public void Haazda_Snare_Squad_taps_a_blocker_for_white_mana(int plains, bool yes, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, "Haazda Snare Squad");
        var (foe, mine) = (Put(game, Creature("Foe"), P1), Put(game, Bear, P0));
        Turn(game, P0);
        var land = Lands(game, plains == 1 ? "Plains" : "Forest", 1)[0];
        Fight(game, [it], (foe, it));
        Assert.Equal((tapped, false, tapped, tapped ? 19 : 20), (Tapped(game, foe), Tapped(game, mine), Tapped(game, land), Life(game, P1)));
    }

    [Theory]
    [InlineData("Tangle Wire")]
    [InlineData("Confounding Conundrum")]
    public void They_choose_which_of_their_own_permanents(string name)
    {
        var game = Start(new Do("Keep"), new Do("Give"));
        var it = Put(game, name);
        Settle(game);
        var keep = Put(game, Thing("Keep", "{0}", "Land"), P1);
        Settle(game);
        var give = Put(game, Thing("Give", "{0}", "Land"), P1);
        if (name == "Tangle Wire")
        {
            Count(game, it, "fade", 1 - Counters(game, it, "fade"));
            Begin(game, Step.Upkeep, P1);
            Assert.Equal((false, true), (Tapped(game, keep), Tapped(game, give)));
            return;
        }
        Settle(game);
        Assert.Equal("Battlefield,Hand", Zones(game, keep, give));
    }

    [Fact]
    public void Web_of_Inertia_doesnt_guard_your_planeswalkers()
    {
        var game = Start();
        Cast(game, "Web of Inertia");
        var (foe, jace) = (Put(game, Creature("Foe"), P1), Put(game, "Jace Beleren"));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((20, 1), (Life(game), Counters(game, jace, "loyalty")));
    }

    [Theory]
    [InlineData("Wasitora, Nekoru Queen")]
    [InlineData("Lucille")]
    [InlineData("Gisa's Favorite Shovel")]
    [InlineData("Cruel Reality")]
    [InlineData("Woebringer Demon")]
    [InlineData("Pillar Tombs of Aku")]
    [InlineData("Umbilicus")]
    public void Who_gives_up_a_permanent_chooses_it(string name)
    {
        var game = Start(new Do("Keep|P1|Test Bear"), new Do("Give", yes: name != "Umbilicus"));
        var (keep, give) = (Put(game, Creature("Keep"), P1), Put(game, Creature("Give"), P1));
        var it = Cast(game, name);
        if (name is "Lucille" or "Gisa's Favorite Shovel")
        {
            it = Put(game, Bear, P0);
            Use(game, game.Find(name).Id);
        }
        if (name[0] is 'W' or 'L' or 'G' && name != "Woebringer Demon") { Turn(game, P0); Fight(game, [it]); }
        else Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Battlefield", name == "Umbilicus" ? "Hand" : "Graveyard"), (Zones(game, keep), Zones(game, give)));
    }

    [Fact]
    public void Rakdos_lets_them_choose_which_two()
    {
        var game = Start(new Do("Keep|P1"), new Do("Give"));
        Cast(game, "Rakdos, Patron of Chaos");
        var them = new[] { "Keep", "Give", "Give" }.Select(x => Put(game, Creature(x), P1)).ToArray();
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", 0), (Zones(game, them), Hand(game)));
    }

    [Fact]
    public void Revealing_Eye_leaves_the_choice_to_its_controller()
    {
        var game = Start(new Do("Best"), new Do("Worst"));
        var (worst, best) = (Held(game, Creature("Worst"), P1), Held(game, Creature("Best"), P1));
        var it = Cast(game, "Concealing Curtains // Revealing Eye");
        Use(game, it);
        Assert.Equal("Hand,Graveyard", Zones(game, worst, best));
    }

    [Fact]
    public void Graveyard_Trespasser_turns_when_a_turn_goes_by_without_a_spell()
    {
        var game = Start();
        var it = Cast(game, "Graveyard Trespasser // Graveyard Glutton");
        game.PlayTurn(P1);
        Assert.Equal("3/3", PT(game, it));
        game.PlayTurn(P0);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(1, "4/4")]
    [InlineData(2, "3/3")]
    public void Graveyard_Glutton_turns_back_after_a_turn_with_two_spells(int spells, string pt)
    {
        var game = Start();
        var it = Cast(game, "Graveyard Trespasser // Graveyard Glutton");
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        for (var i = 0; i < spells; i++) Cast(game, Spell(type: "Instant"));
        Assert.Equal("4/4", PT(game, it));
        game.PlayTurn(P1);
        Assert.Equal(pt, PT(game, it));
    }

    static int Looked(Game game, bool surveil = false) => game.State.ThisTurnEventList.OfType<Scryed>().Where(x => x.Surveil == surveil).Sum(x => x.Top.Count + x.Bottom.Count);

    static CardDefinition Spell(string name = "Trick", string cost = "{1}", string type = "Sorcery") => Thing(name, cost, type);

    [Theory]
    [InlineData("Card", true, Zone.Graveyard, 39)]
    [InlineData("Card", false, Zone.Hand, 40)]
    [InlineData("Forest", true, Zone.Hand, 40)]
    public void Concealing_Curtains_becomes_an_Eye_that_takes_a_nonland_card(string held, bool take, Zone zone, int library)
    {
        var game = Start(new Do(yes: take, few: !take));
        var card = Held(game, held == "Forest" ? Named("Forest") : Creature("Card"), P1);
        var curtains = Cast(game, "Concealing Curtains // Revealing Eye");
        Assert.True(Has(game, curtains, "Defender"));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.Empty(Abilities(game, curtains));
        game.Emit(new StepBegan(Step.Main1, P0));
        Use(game, curtains);
        Assert.Equal(("3/4", true, zone, library), (PT(game, curtains), Has(game, curtains, "Menace"), In(game, card), Library(game, P1)));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void Lorthos_taps_eight_permanents_that_miss_their_next_untap_step(int lands, bool paid)
    {
        var game = Start(new Do("Mine|Foe|Plains"));
        var lorthos = Cast(game, "Lorthos, the Tidemaker");
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        var plains = Lands(game, "Plains", 7, P1);
        Turn(game, P1);
        Turn(game, P0);
        Lands(game, "Island", lands);
        Fight(game, [lorthos]);
        Assert.Equal((paid ? 8 : 0, 12), (new[] { mine, foe }.Concat(plains).Count(x => Tapped(game, x)), Life(game, P1)));
        if (!paid) return;
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 6), (Tapped(game, foe), plains.Count(x => Tapped(game, x))));
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, mine), Tapped(game, lorthos)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, false), (Tapped(game, mine), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("Artifact", true, true)]
    [InlineData("Artifact", false, false)]
    [InlineData("Creature", true, false)]
    public void Quiet_Contemplation_taps_a_creature_for_each_noncreature_spell(string type, bool pays, bool tapped)
    {
        var game = Start(new Do(yes: pays));
        Cast(game, "Quiet Contemplation");
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, Spell(type: type));
        Assert.Equal(tapped, Tapped(game, foe));
        Turn(game, P1, Step.Untap);
        Assert.Equal(tapped, Tapped(game, foe));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData(true, 3, 14, 9)]
    [InlineData(false, 0, 16, 11)]
    public void Greven_is_bigger_by_life_lost_and_eats_a_creature_as_it_attacks(bool eats, int drawn, int life, int theirs)
    {
        var game = Start(new Do(yes: eats));
        var greven = Cast(game, "Greven, Predator Captain");
        Turn(game, P0);
        var fodder = Put(game, Creature("Fodder", 3, 2), P0);
        game.ChangeLife(P1, -3, "test");
        game.ChangeLife(P1, 3, "test");
        Assert.Equal(("5/5", true), (PT(game, greven), Has(game, greven, "Menace")));
        game.ChangeLife(P0, -4, "test");
        game.ChangeLife(P0, 6, "test");
        Assert.Equal("9/5", PT(game, greven));
        Fight(game, [greven]);
        Assert.Equal((drawn, life + 6, theirs, eats ? Zone.Graveyard : Zone.Battlefield), (Hand(game), Life(game), Life(game, P1), In(game, fodder)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, greven));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Bitter_Chill_holds_a_creature_and_gives_a_card_when_it_goes(bool pays, int drawn)
    {
        var game = Start(new Do("Foe", yes: pays));
        var foe = Put(game, Creature("Foe"), P1);
        var chill = Cast(game, "Bitter Chill");
        Assert.True(Tapped(game, foe));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Mana(game);
        Dies(game, foe);
        Assert.Equal((Zone.Graveyard, drawn, drawn), (In(game, chill), Hand(game), Looked(game)));
    }

    [Theory]
    [InlineData(true, 1, 19)]
    [InlineData(false, 0, 20)]
    public void Oloro_gains_life_and_draws_for_it(bool pays, int drawn, int theirs)
    {
        var game = Start(new Do(yes: pays));
        Cast(game, "Oloro, Ageless Ascetic");
        Begin(game, Step.Upkeep);
        Assert.Equal((22, drawn, theirs), (Life(game), Hand(game), Life(game, P1)));
        Mana(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Blighted_Blackthorn_blights_as_it_enters_and_attacks(bool blights)
    {
        var game = Start(new Do("Test Bear|Blighted Blackthorn", yes: blights));
        var bear = Put(game, Bear, P0);
        var tree = Cast(game, "Blighted Blackthorn");
        Assert.Equal(blights ? (Zone.Graveyard, 1, 19) : (Zone.Battlefield, 0, 20), (In(game, bear), Hand(game), Life(game)));
        Attack(game, tree);
        Assert.Equal(blights ? ("1/5", 2, 18) : ("3/7", 0, 20), (PT(game, tree), Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("artifact", true, 1, "2/3", Zone.Graveyard)]
    [InlineData("card", true, 1, "2/3", Zone.Graveyard)]
    [InlineData("card", false, 1, "0/3", Zone.Hand)]
    [InlineData("creature", true, 0, "0/3", Zone.Battlefield)]
    public void Reckless_Detective_trades_an_artifact_or_a_card(string has, bool yes, int hand, string size, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var devil = Cast(game, "Reckless Detective");
        var it = has switch { "artifact" => Put(game, Thing("Relic", "{1}", "Artifact"), P0), "card" => Held(game, Bear), _ => Put(game, Bear, P0) };
        Attack(game, devil);
        Assert.Equal((hand, size, zone), (Hand(game), PT(game, devil), In(game, it)));
        Turn(game, P1);
        Assert.Equal("0/3", PT(game, devil));
    }

    [Theory]
    [InlineData(true, "6/6", 1, 19)]
    [InlineData(false, "5/5", 0, 20)]
    public void Seymour_Flux_grows_for_a_life(bool pays, string size, int hand, int life)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, "Seymour Flux");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("5/5", PT(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal((size, hand, life), (PT(game, it), Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Preordain", true, "3/3", 2)]
    [InlineData("Consider", true, "3/3", 2)]
    [InlineData("Preordain", false, "2/2", 1)]
    [InlineData("Divination", true, "2/2", 2)]
    public void Proft_grows_and_draws_for_a_scry_or_a_surveil(string spell, bool pays, string size, int hand)
    {
        var game = Start(new Do(yes: pays));
        var proft = Cast(game, "Proft, Consulting Detective");
        Cast(game, spell);
        Assert.Equal((size, hand), (PT(game, proft), Hand(game)));
    }

    [Theory]
    [InlineData("Artifact", "6/5", 1)]
    [InlineData("Creature", "6/5", 1)]
    [InlineData("Enchantment", "5/4", 0)]
    public void Beetle_Headed_Merchants_sell_another_creature_or_artifact(string type, string size, int hand)
    {
        var game = Start();
        var it = Cast(game, "Beetle-Headed Merchants");
        var sold = Put(game, Thing("Goods", "{1}", type), P0);
        Attack(game, it);
        Assert.Equal((size, hand, hand == 1 ? Zone.Graveyard : Zone.Battlefield), (PT(game, it), Hand(game), In(game, sold)));
    }

    [Theory]
    [InlineData(true, "5/5", 1, 0)]
    [InlineData(false, "4/4", 0, 1)]
    public void Wedding_Security_drinks_a_Blood(bool yes, string size, int hand, int blood)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, "Wedding Security");
        Enter(game, "Voldaren Epicure");
        var relic = Put(game, Thing("Relic", "{1}", "Artifact"), P0);
        Attack(game, it);
        Assert.Equal((size, hand, blood, Zone.Battlefield), (PT(game, it), Hand(game), Tokens(game).Count, In(game, relic)));
        Attack(game, it);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(1, true, Zone.Battlefield, 0)]
    [InlineData(1, false, Zone.Graveyard, 2)]
    [InlineData(0, true, Zone.Graveyard, 1)]
    public void Lim_Duls_Paladin_wants_a_card_each_upkeep(int held, bool yes, Zone zone, int hand)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, "Lim-Dûl's Paladin");
        for (var i = 0; i < held; i++) Held(game, Bear);
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, hand), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 16)]
    public void Lim_Duls_Paladin_tramples_when_blocked_and_drains_when_not(bool blocked, int life)
    {
        var game = Start();
        var it = Put(game, "Lim-Dûl's Paladin");
        Count(game, it, "+1/+1", 2);
        var foe = Put(game, Creature("Foe"), P1);
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((life, blocked ? "8/8" : "2/5"), (Life(game, P1), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Redcap_Gutter_Dweller_feeds_on_its_rats_for_a_card_to_play(bool eats)
    {
        var game = Start(new Do("Rat", yes: eats));
        var it = Cast(game, "Redcap Gutter-Dweller");
        var rats = Tokens(game);
        Assert.Equal((2, "1/1", true), (rats.Count, PT(game, rats[0].Id), Has(game, it, "Menace")));
        var foe = Put(game, Creature("Foe"), P1);
        Turn(game, P1);
        Fight(game, [foe], (rats[0].Id, foe));
        Assert.Equal(18, Life(game));
        var top = Top(game, Creature("Topmost"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((eats ? "4/4" : "3/3", eats ? 1 : 2, eats ? Zone.Exile : Zone.Library), (PT(game, it), Tokens(game).Count, In(game, top)));
        Begin(game, Step.Main1);
        Assert.Equal(eats, CanCast(game, top));
        Turn(game, P1);
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.False(CanCast(game, top));
    }

    [Theory]
    [InlineData("Instant", true)]
    [InlineData("Creature", false)]
    public void Ardent_Dustspeaker_buries_a_spell_for_two_cards_to_play(string type, bool does)
    {
        var game = Start();
        var it = Cast(game, "Ardent Dustspeaker");
        var spell = Dead(game, Spell(type: type));
        var (second, first) = (Top(game, Creature("Second")), Top(game, "Forest"));
        Attack(game, it);
        Assert.Equal(does ? "Library,Exile,Exile" : "Graveyard,Library,Library", Zones(game, spell, first, second));
        if (!does) return;
        Assert.Equal(spell, game.P0().Library[^1]);
        Assert.False(CanCast(game, second));
        Begin(game, Step.Main2);
        Assert.Equal((true, true), (CanCast(game, first), CanCast(game, second)));
        Turn(game, P1);
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.Equal((false, false), (CanCast(game, first), CanCast(game, second)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(0, false)]
    public void Eldrazi_Obligator_takes_a_creature_for_colorless_mana(int colorless, bool taken)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Tap(game, foe);
        game.Emit(new ManaAdded(P0, null, colorless));
        var it = Cast(game, "Eldrazi Obligator");
        Assert.Equal((taken ? P0 : P1, !taken, taken), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Assert.Equal((true, 0), (Has(game, it, "Haste"), Now(game, it).Colors.Count));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(4, false, 2, 4)]
    [InlineData(3, true, 0, 0)]
    public void Rogue_Skycaptain_leaves_when_all_his_wages_arent_paid(int lands, bool left, int wages, int tapped)
    {
        var game = Start();
        var it = Cast(game, "Rogue Skycaptain");
        var islands = Lands(game, "Island", lands);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((P0, 1, 2, true), (Whose(game, it), Counters(game, it, "wage"), islands.Count(x => Tapped(game, x)), Has(game, it, "Flying")));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((left ? P1 : P0, wages, tapped), (Whose(game, it), Counters(game, it, "wage"), islands.Count(x => Tapped(game, x))));
        Turn(game, P0);
        Assert.Equal(left ? P1 : P0, Whose(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Underhanded_Designs_drains_for_an_artifact_and_kills(bool pays)
    {
        var game = Start(new Do("Foe", yes: pays));
        var it = Cast(game, "Underhanded Designs");
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, Thing("Relic", "{1}", "Artifact"));
        Assert.Equal(pays ? (21, 19) : (20, 20), (Life(game), Life(game, P1)));
        Mana(game);
        Enter(game, "Mind Stone", P1);
        Assert.Equal(pays ? (21, 19) : (20, 20), (Life(game), Life(game, P1)));
        Assert.Empty(Abilities(game, it));
        Enter(game, "Mind Stone");
        Use(game, it);
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, foe));
    }

    [Theory]
    [InlineData("cycle", true, 22, 18)]
    [InlineData("discard", true, 22, 18)]
    [InlineData("discard", false, 20, 20)]
    [InlineData("theirs", true, 20, 20)]
    public void Faith_of_the_Devoted_drains_once_for_a_card_cycled_or_discarded(string how, bool pays, int life, int theirs)
    {
        var game = Start(new Do(yes: pays));
        Cast(game, "Faith of the Devoted");
        Mana(game);
        var card = Held(game, Named("Desert Cerodon"), how == "theirs" ? P1 : P0);
        if (how == "cycle") Use(game, card);
        else game.Discard(how == "theirs" ? P1 : P0, card);
        Settle(game);
        Assert.Equal((Zone.Graveyard, life, theirs), (In(game, card), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true, 18, 19)]
    [InlineData("Lightning Bolt", false, 17, 20)]
    [InlineData("Psionic Blast", true, 16, 18)]
    public void Circle_of_Affliction_answers_the_chosen_color(string spell, bool pays, int life, int theirs)
    {
        var game = Start(new Do("P1", yes: pays, says: "Red"), new Do("P0"));
        Cast(game, "Circle of Affliction");
        Cast(game, spell, P1);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("itself", true, 22, 18)]
    [InlineData("Vampire", true, 22, 18)]
    [InlineData("Vampire", false, 20, 20)]
    [InlineData("Bear", true, 20, 20)]
    [InlineData("theirs", true, 20, 20)]
    public void Kalastria_Highborn_drains_for_each_dead_Vampire(string who, bool pays, int life, int theirs)
    {
        var game = Start(new Do("P1", yes: pays));
        var it = Cast(game, "Kalastria Highborn");
        Mana(game);
        Dies(game, who == "itself" ? it : Put(game, Creature("Dead", type: who == "Bear" ? "Bear" : "Vampire"), who == "theirs" ? P1 : P0));
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 21, 22)]
    [InlineData(false, 20, 20)]
    public void Sludge_Strider_drains_for_artifacts_that_come_and_go(bool pays, int once, int twice)
    {
        var game = Start(new Do("P1", yes: pays));
        Cast(game, "Sludge Strider");
        Enter(game, "Mind Stone", P1);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Mana(game);
        var stone = Enter(game, "Mind Stone");
        Assert.Equal((once, 40 - once), (Life(game), Life(game, P1)));
        game.MoveToZone(stone, Zone.Exile);
        Settle(game);
        Assert.Equal((twice, 40 - twice), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, true, "5/5", 2)]
    [InlineData(true, false, "3/3", 0)]
    [InlineData(false, true, "3/3", 0)]
    public void Undercity_Scavenger_eats_another_creature(bool bear, bool yes, string size, int looked)
    {
        var game = Start(new Do(yes: yes));
        if (bear) Put(game, Bear, P0);
        var it = Cast(game, "Undercity Scavenger");
        Assert.Equal((size, looked, looked / 2), (PT(game, it), Looked(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Artifact", true, "6/6", 18)]
    [InlineData("Artifact", false, "4/4", 20)]
    [InlineData("Creature", true, "4/4", 20)]
    public void Ironclad_Revolutionary_breaks_an_artifact(string type, bool yes, string size, int theirs)
    {
        var game = Start(new Do(yes: yes));
        var relic = Put(game, Thing("Relic", "{1}", type), P0);
        var it = Cast(game, "Ironclad Revolutionary");
        Assert.Equal((size, theirs, theirs == 18 ? Zone.Graveyard : Zone.Battlefield), (PT(game, it), Life(game, P1), In(game, relic)));
    }

    [Theory]
    [InlineData(true, false, 20)]
    [InlineData(false, true, 16)]
    public void Rust_Elemental_must_have_another_artifact(bool relic, bool tapped, int life)
    {
        var game = Start(new Do(yes: false, few: true));
        var it = Cast(game, "Rust Elemental");
        Put(game, Bear, P0);
        var stone = Put(game, "Mind Stone", relic ? P0 : P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, true), (Life(game), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep);
        Assert.Equal((relic ? Zone.Graveyard : Zone.Battlefield, tapped, life, 20), (In(game, stone), Tapped(game, it), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 2)]
    public void Conduit_Goblin_quickens_another_creature_for_an_energy(bool bear, bool yes, int energy)
    {
        var game = Start(new Do("Foe|Conduit Goblin", yes: yes));
        var goblin = Cast(game, "Conduit Goblin");
        Assert.Equal(2, game.P0().Energy);
        var other = Put(game, Bear, bear ? P0 : P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(2, game.P0().Energy);
        Begin(game, Step.BeginCombat);
        Assert.Equal((energy, energy == 1 ? "3/2" : "2/2", energy == 1, "2/2"), (game.P0().Energy, PT(game, other), Has(game, other, "Haste"), PT(game, goblin)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, other), Has(game, other, "Haste")));
    }

    [Theory]
    [InlineData("Sorcery", true, "4/3")]
    [InlineData("Sorcery", false, "2/2")]
    [InlineData("Creature", true, "2/2")]
    public void Moku_drums_for_a_noncreature_spell(string type, bool pays, string size)
    {
        var game = Start(new Do(yes: pays));
        var moku = Cast(game, "Moku, Meandering Drummer");
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Cast(game, Spell(type: type));
        var late = Put(game, Creature("Late"), P0);
        var up = size == "4/3";
        Assert.Equal((size, up, up, false, false), (PT(game, moku), Has(game, moku, "Haste"), Has(game, bear, "Haste"), Has(game, foe, "Haste"), Has(game, late, "Haste")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, moku), Has(game, bear, "Haste")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Smelted_Chargebug_shoves_another_attacker(bool both, int energy)
    {
        var game = Start();
        var bug = Cast(game, "Smelted Chargebug");
        var bear = Put(game, Bear, P0);
        Attack(game, both ? [bug, bear] : [bug]);
        Assert.Equal((energy, both ? "3/2" : "2/2", both, "1/3", true), (game.P0().Energy, PT(game, bear), Has(game, bear, "Menace"), PT(game, bug), Has(game, bug, "Menace")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Provisions_Merchant_feeds_the_attackers(bool feeds)
    {
        var game = Start(new Do(yes: feeds));
        var it = Cast(game, "Provisions Merchant");
        Assert.Equal("Food", Tokens(game).Single().Card.Name);
        var (ally, home) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Attack(game, it, ally);
        Assert.Equal((feeds ? "4/4" : "3/3", feeds ? "3/3" : "2/2", "2/2", feeds, false, feeds ? 0 : 1), (PT(game, it), PT(game, ally), PT(game, home), Has(game, ally, "Trample"), Has(game, home, "Trample"), Tokens(game).Count));
        if (!feeds) Use(game, Tokens(game).Single().Id);
        Assert.Equal(feeds ? 20 : 23, Life(game));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("Foe", false)]
    [InlineData("Mine", true)]
    public void Dominus_of_Fealty_borrows_a_permanent(string who, bool yes)
    {
        var game = Start(new Do(who, yes: yes));
        var it = Cast(game, "Dominus of Fealty");
        var target = Put(game, Thing(who, "{1}", "Artifact"), who == "Foe" ? P1 : P0);
        Tap(game, target);
        Begin(game, Step.Upkeep);
        Assert.Equal((who == "Foe" && !yes ? P1 : P0, !yes, yes, true), (Whose(game, target), Tapped(game, target), Has(game, target, "Haste"), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.Equal((who == "Foe" ? P1 : P0, false), (Whose(game, target), Has(game, target, "Haste")));
    }

    [Theory]
    [InlineData(true, "5/5", 15)]
    [InlineData(false, "4/4", 20)]
    public void Skyclaw_Thrash_flies_on_heads(bool won, string size, int life)
    {
        var game = Start();
        var it = Cast(game, "Skyclaw Thrash");
        Turn(game, P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Toss(game, won);
        Fight(game, [it], (wall, it));
        Assert.Equal((size, won, life), (PT(game, it), Has(game, it, "Flying"), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Voltaic_Brawler_spends_an_energy_an_attack(bool pays)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, "Voltaic Brawler");
        for (var left = 1; left >= 0; left--)
        {
            Attack(game, it);
            Assert.Equal((pays ? left : 2, pays ? "4/3" : "3/2", pays), (game.P0().Energy, PT(game, it), Has(game, it, "Trample")));
            Turn(game, P0);
        }
        Attack(game, it);
        Assert.Equal(("3/2", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(true, true, "5/5")]
    [InlineData(true, false, "3/3")]
    [InlineData(false, true, "3/3")]
    public void Dire_Fleet_Warmonger_throws_a_mate_overboard(bool mate, bool yes, string size)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, "Dire Fleet Warmonger");
        if (mate) Put(game, Bear, P0);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("3/3", PT(game, it));
        Begin(game, Step.BeginCombat);
        Assert.Equal((size, size == "5/5", size == "5/5" ? 1 : 0), (PT(game, it), Has(game, it, "Trample"), game.P0().Graveyard.Count));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Redcap Raiders", "Bear", true, "4/3", "Trample")]
    [InlineData("Redcap Raiders", "Human", true, "3/2", "Trample")]
    [InlineData("Redcap Raiders", "Bear", false, "3/2", "Trample")]
    [InlineData("Civil Servant", "Citizen", true, "3/3", "Lifelink")]
    [InlineData("Civil Servant", "Bear", true, "2/3", "Lifelink")]
    public void An_untapped_ally_of_the_right_kind_is_tapped_for_the_attacker(string name, string type, bool yes, string size, string keyword)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, name);
        var ally = Put(game, Creature("Ally", type: type), P0);
        var before = PT(game, it);
        Attack(game, it);
        var done = PT(game, it) != before;
        Assert.Equal((size, done, done), (PT(game, it), Has(game, it, keyword), Tapped(game, ally)));
        Turn(game, P1);
        Turn(game, P0);
        Attack(game, it);
        Assert.Equal((before, false), (PT(game, it), Has(game, it, keyword)));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Creature", true)]
    [InlineData("Creature", false)]
    public void Mukotai_Soulripper_is_crewed_and_eats(string type, bool yes)
    {
        var game = Start(new Do("Goods", yes: yes));
        var it = Cast(game, "Mukotai Soulripper");
        var crew = Put(game, Bear, P0);
        Assert.False(Now(game, it).IsCreature);
        Use(game, it);
        Assert.Equal((true, true, "4/3"), (Now(game, it).IsCreature, Tapped(game, crew), PT(game, it)));
        var goods = Put(game, Thing("Goods", "{1}", type), P0);
        Attack(game, it);
        Assert.Equal((yes ? "5/4" : "4/3", yes, yes ? Zone.Graveyard : Zone.Battlefield), (PT(game, it), Has(game, it, "Menace"), In(game, goods)));
        Turn(game, P1);
        Assert.Equal((yes ? 1 : 0, false), (Counters(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData("{5}", true, true, 15)]
    [InlineData("{1}", true, false, 20)]
    [InlineData("{5}", false, false, 20)]
    public void Sentry_Oak_attacks_after_a_clash_won(string mine, bool yes, bool won, int life)
    {
        var game = Start(new Do(yes: yes));
        var oak = Cast(game, "Sentry Oak");
        Turn(game, P0);
        Top(game, Creature("Mine", cost: mine));
        Top(game, Creature("Theirs", cost: "{1}"), P1);
        Fight(game, [oak]);
        Assert.Equal((life, won ? "5/5" : "3/5", !won), (Life(game, P1), PT(game, oak), Has(game, oak, "Defender")));
        Turn(game, P1);
        Assert.Equal(("3/5", true), (PT(game, oak), Has(game, oak, "Defender")));
    }

    [Fact]
    public void Lattice_Blade_Mantis_untaps_for_each_oil()
    {
        var game = Start();
        var it = Cast(game, "Lattice-Blade Mantis");
        Assert.Equal(2, Counters(game, it, "oil"));
        for (var left = 1; left >= 0; left--)
        {
            Turn(game, P0);
            Attack(game, it);
            Assert.Equal((left, "5/4", false, true), (Counters(game, it, "oil"), PT(game, it), Tapped(game, it), game.State.Object(it).Attacking));
        }
        Turn(game, P0);
        Attack(game, it);
        Assert.Equal((0, "4/3", true), (Counters(game, it, "oil"), PT(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Cocoon_opens_when_its_pupae_are_gone()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var cocoon = Cast(game, "Cocoon");
        Assert.Equal((true, 3), (Tapped(game, bear), Counters(game, cocoon, "pupa")));
        for (var left = 2; left >= 0; left--)
        {
            Turn(game, P0, Step.Untap, Step.Upkeep);
            Assert.Equal((true, left, "2/2"), (Tapped(game, bear), Counters(game, cocoon, "pupa"), PT(game, bear)));
        }
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, bear));
        Combat(game, Step.Upkeep, []);
        Turn(game, P1);
        Assert.Equal((Zone.Graveyard, "3/3", true), (In(game, cocoon), PT(game, bear), Has(game, bear, "Flying")));
    }

    [Theory]
    [InlineData(3, true, "3/3")]
    [InlineData(3, false, "6/6")]
    [InlineData(0, true, null)]
    public void Trench_Gorger_is_as_big_as_the_lands_it_swallows(int islands, bool yes, string size)
    {
        var game = Start(new Do("Island", yes: yes, few: true));
        for (var i = 0; i < islands; i++) Top(game, "Island");
        var it = Cast(game, "Trench Gorger");
        if (size is null) Assert.Equal(Zone.Graveyard, In(game, it));
        else Assert.Equal((size, true, yes ? 3 : 0), (PT(game, it), Has(game, it, "Trample"), game.P0().Exile.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Monstrosity_of_the_Lake_stuns_their_creatures(bool pays)
    {
        var game = Start(new Do(yes: pays));
        var (one, two, mine) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1), Put(game, Bear, P0));
        Cast(game, "Monstrosity of the Lake");
        Assert.Equal((pays, pays, false, pays ? 1 : 0, 0), (Tapped(game, one), Tapped(game, two), Tapped(game, mine), Counters(game, two, "stun"), Counters(game, mine, "stun")));
        Turn(game, P1, Step.Untap);
        Assert.Equal((pays, 0), (Tapped(game, one), Counters(game, one, "stun")));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, one));
    }

    [Fact]
    public void Monstrosity_of_the_Lake_cycles_for_an_Island()
    {
        var game = Start();
        var island = Put(game, "Island", P0, Zone.Library);
        var it = Held(game, Named("Monstrosity of the Lake"));
        Use(game, it);
        Assert.Equal(("Graveyard,Hand", 1), (Zones(game, it, island), Hand(game)));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 20)]
    public void Mijae_Djinn_goes_home_on_tails(bool won, int life)
    {
        var game = Start();
        var it = Cast(game, "Mijae Djinn");
        Turn(game, P0);
        Toss(game, won);
        Fight(game, [it]);
        Assert.Equal((life, true), (Life(game, P1), Tapped(game, it)));
    }

    [Theory]
    [InlineData(true, 40)]
    [InlineData(false, 41)]
    public void Rootwater_Thief_steals_from_the_library(bool pays, int library)
    {
        var game = Start(new Do("Prize", yes: pays));
        var it = Cast(game, "Rootwater Thief");
        Use(game, it);
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P0);
        var prize = Put(game, Creature("Prize"), P1, Zone.Library);
        Lands(game, "Island", 2);
        Fight(game, [it]);
        Assert.Equal((pays ? Zone.Exile : Zone.Library, library, 19), (In(game, prize), Library(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("exiled", "Exile,Library,Graveyard")]
    [InlineData("declined", "Graveyard,Graveyard,Graveyard")]
    [InlineData("gone", "Hand,Graveyard,Graveyard")]
    public void Rooting_Kavu_goes_to_exile_for_the_creatures(string how, string zones)
    {
        var game = Start(new Do(yes: how != "declined"));
        var it = Cast(game, "Rooting Kavu");
        var (bear, spell) = (Dead(game, Bear), Dead(game, Spell()));
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (how == "gone") game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(zones, Zones(game, it, bear, spell));
    }

    [Theory]
    [InlineData(true, "Island", 1, Zone.Hand)]
    [InlineData(true, "None", 0, Zone.Library)]
    [InlineData(false, "Island", 1, Zone.Library)]
    public void Elfhame_Sanctuary_finds_a_land_instead_of_the_draw(bool yes, string finds, int hand, Zone zone)
    {
        var game = Start(new Do(finds, yes: yes, few: true));
        var island = Put(game, "Island", P0, Zone.Library);
        var it = Cast(game, "Elfhame Sanctuary");
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Draw);
        Assert.Equal((hand, zone), (Hand(game), In(game, island)));
        Dies(game, it);
        Turn(game, P0, Step.Draw);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(8, true, true)]
    [InlineData(8, false, false)]
    [InlineData(7, true, false)]
    public void Ultimecia_takes_a_turn_for_eight_dead_cards(int dead, bool pays, bool turned)
    {
        var game = Start(new Do(yes: pays, few: true));
        for (var i = 0; i < dead; i++) Dead(game, Bear);
        var it = Cast(game, "Ultimecia, Time Sorceress // Ultimecia, Omnipotent");
        Assert.Equal(2, Looked(game, surveil: true));
        Attack(game, it);
        Assert.Equal(4, Looked(game, surveil: true));
        Mana(game);
        Begin(game, Step.End, P1);
        Assert.Equal(("4/5", dead), (PT(game, it), game.P0().Graveyard.Count));
        Begin(game, Step.End);
        Assert.Equal((turned ? "7/7" : "4/5", turned, turned ? 0 : dead, turned ? 1 : 0), (PT(game, it), Has(game, it, "Menace"), game.P0().Graveyard.Count, game.ExtraTurns.Count(x => x == P0)));
    }

    [Theory]
    [InlineData(true, 16, "4/4")]
    [InlineData(false, 20, "0/1")]
    public void Elusive_Tormentor_slips_by_as_mist_and_strikes(bool pays, int life, string size)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, "Elusive Tormentor // Insidious Mist");
        Mana(game);
        Assert.Empty(Abilities(game, it));
        var card = Held(game, Bear);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, "0/1", true, true), (In(game, card), PT(game, it), Has(game, it, "Hexproof"), Has(game, it, "Indestructible")));
        var foe = Put(game, Creature("Foe"), P1);
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
        Turn(game, P0);
        Lands(game, "Swamp", 3);
        Fight(game, [it], (foe, it));
        Assert.Equal((life, size), (Life(game, P1), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Screeching_Bat_and_Stalking_Vampire_turn_for_mana(bool pays)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, "Screeching Bat // Stalking Vampire");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("2/2", PT(game, it));
        Mana(game);
        Begin(game, Step.Upkeep);
        Assert.Equal((pays ? "5/5" : "2/2", !pays), (PT(game, it), Has(game, it, "Flying")));
        Mana(game);
        Begin(game, Step.Upkeep);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skittish_Valesk_hides_on_tails(bool won)
    {
        var game = Start();
        var it = Cast(game, "Skittish Valesk");
        Toss(game, won);
        Begin(game, Step.Upkeep);
        Assert.Equal((!won, won ? "5/5" : "2/2"), (game.State.Object(it).FaceDown, PT(game, it)));
        if (won) return;
        Toss(game, false);
        Begin(game, Step.Upkeep);
        Mana(game);
        Begin(game, Step.Main1);
        FaceUp(game, it);
        Assert.Equal((false, "5/5"), (game.State.Object(it).FaceDown, PT(game, it)));
    }

    static void FaceUp(Game game, ObjectId id)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Settle(game);
    }

    static ObjectId CastDown(Game game, string card)
    {
        var id = Held(game, Named(card));
        foreach (var _ in Enumerable.Range(0, 3)) game.Emit(new ManaAdded(P0, null, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == id), P0);
        Settle(game);
        Assert.Equal((true, "2/2"), (game.State.Object(id).FaceDown, PT(game, id)));
        return id;
    }

    [Fact]
    public void Skittish_Valesk_is_cast_face_down()
    {
        var game = Start();
        var it = CastDown(game, "Skittish Valesk");
        FaceUp(game, it);
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData("Lightning Bolt", 1, true, false)]
    [InlineData("Lightning Bolt", 0, true, false)]
    [InlineData("Lightning Bolt", 1, false, true)]
    [InlineData("Consider", 1, true, true)]
    public void Hematite_Talisman_untaps_for_a_red_spell(string spell, int by, bool pays, bool tapped)
    {
        var game = Start(new Do("Mine|P1", yes: pays), new Do("P0"));
        Cast(game, "Hematite Talisman");
        var mine = Put(game, Bear with { Name = "Mine" }, P0);
        Tap(game, mine);
        Cast(game, spell, new PlayerId(by));
        Assert.Equal(tapped, Tapped(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assault_Suit_lends_its_wearer_who_cant_be_sacrificed(bool lends)
    {
        var game = Start(new Do("P1|Test Bear", yes: lends));
        var bear = Put(game, Bear, P0);
        var jace = Put(game, "Jace Beleren");
        var suit = Cast(game, "Assault Suit");
        Use(game, suit);
        Assert.Equal(("4/4", true), (PT(game, bear), Has(game, bear, "Haste")));
        Tap(game, bear);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((lends ? P1 : P0, !lends), (Whose(game, bear), Tapped(game, bear)));
        Fight(game, [bear]);
        Assert.Equal((20, 20, 3), (Life(game), Life(game, P1), Counters(game, jace, "loyalty")));
        Cast(game, "Diabolic Edict");
        Assert.Equal(Zone.Battlefield, In(game, bear));
        Turn(game, P0, Step.Untap);
        Assert.Equal((P0, "4/4"), (Whose(game, bear), PT(game, bear)));
        Fight(game, [bear]);
        Assert.Equal(16, Life(game, P1));
        Begin(game, Step.Main2);
        Cast(game, "Innocent Blood");
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData(1, true, false)]
    [InlineData(1, false, true)]
    [InlineData(0, true, true)]
    public void Elaborate_Firecannon_is_reloaded_with_a_card(int cards, bool yes, bool tapped)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Cast(game, "Elaborate Firecannon");
        Use(game, it);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        for (var i = 0; i < cards; i++) Held(game, Bear);
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Combat(game, Step.Upkeep, []);
        Assert.Equal((tapped, cards == 1 && !yes ? 1 : 0), (Tapped(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(4, true, false, 20)]
    [InlineData(4, false, true, 19)]
    [InlineData(3, true, true, 19)]
    public void Mana_Vault_burns_while_it_stays_tapped(int lands, bool pays, bool tapped, int life)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, "Mana Vault", each: 1);
        game.Emit(new PoolEmptied(P0));
        var relic = Cast(game, Thing("Relic", "{3}", "Artifact"), each: 0);
        Assert.Equal((true, Zone.Battlefield), (Tapped(game, it), In(game, relic)));
        Lands(game, "Island", lands);
        Turn(game, P1, Step.Untap, Step.Upkeep, Step.Draw);
        Assert.Equal((20, true), (Life(game), Tapped(game, it)));
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Draw);
        Assert.Equal((tapped, life), (Tapped(game, it), Life(game)));
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void Soldevi_Golem_wakes_with_an_enemy(bool asleep, bool yes, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var it = Cast(game, "Soldevi Golem");
        var (foe, mine) = (Put(game, Creature("Foe"), P1), Put(game, Bear, P0));
        Tap(game, it);
        if (asleep) Tap(game, foe);
        Turn(game, P0, Step.Untap);
        Tap(game, mine);
        Combat(game, Step.Upkeep, []);
        Assert.Equal((tapped, asleep && !yes, true), (Tapped(game, it), Tapped(game, foe), Tapped(game, mine)));
    }

    [Theory]
    [InlineData(20, true, 18, Zone.Battlefield)]
    [InlineData(20, false, 20, Zone.Hand)]
    [InlineData(1, true, 1, Zone.Hand)]
    public void Umbilicus_costs_life_or_a_permanent(int life, bool yes, int left, Zone zone)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Umbilicus");
        game.ChangeLife(P1, life - 20, "test");
        var lent = Put(game, Bear, P0);
        game.Emit(new ControlChanged(lent, P1));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((left, 20, zone, Zone.Battlefield), (Life(game, P1), Life(game), In(game, lent), In(game, it)));
        Assert.Equal(zone == Zone.Hand ? 1 : 0, Hand(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(true, true, 18)]
    [InlineData(true, false, 20)]
    [InlineData(false, true, 20)]
    public void Web_of_Inertia_holds_who_exiles_no_card(bool dead, bool yes, int life)
    {
        var game = Start(null, new Do(yes: yes));
        Cast(game, "Web of Inertia");
        var foe = Put(game, Creature("Foe"), P1);
        var mine = Put(game, Bear, P0);
        Dead(game, Bear);
        if (dead) Dead(game, Bear, P1);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((life, life == 18 ? 1 : 0), (Life(game), game.P1().Exile.Count));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData(4, true, 20)]
    [InlineData(4, false, 16)]
    [InlineData(3, true, 16)]
    public void Shrouded_Serpent_is_blocked_only_by_who_pays(int lands, bool yes, int life)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Shrouded Serpent");
        var foe = Put(game, Creature("Foe"), P1);
        Lands(game, "Plains", lands, P1);
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Academy_Loremaster_taxes_who_draws_more(bool draws)
    {
        var game = Start(new Do(yes: false), new Do(yes: draws));
        Cast(game, "Academy Loremaster");
        Lands(game, "Plains", 3, P1);
        Lands(game, "Island", 1);
        var (two, one, mine) = (Held(game, Spell(cost: "{2}"), P1), Held(game, Spell(cost: "{1}"), P1), Held(game, Spell(type: "Instant")));
        Turn(game, P1, Step.Draw);
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.Equal((draws ? 4 : 3, 1), (Hand(game, P1), Hand(game)));
        Assert.Equal((!draws, true, true), (Offered(game, two, P1), Offered(game, one, P1), Offered(game, mine)));
        Turn(game, P1);
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.True(Offered(game, two, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Planar_Chaos_leaves_or_counters_on_tails(bool won)
    {
        var game = Start(null, new Do("P0"));
        var it = Cast(game, "Planar Chaos");
        var bear = Held(game, Bear);
        Toss(game, won);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal(won ? Zone.Battlefield : Zone.Graveyard, In(game, bear));
        Toss(game, won);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((won ? 17 : 20, P1), (Life(game), game.State.ThisTurnEventList.OfType<MTGEngine.Core.ChoiceMade>().Last(x => x.Prompt == "flip").Player));
        Toss(game, won);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(won ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("taps", true, 0)]
    [InlineData("doesn't", false, 1)]
    [InlineData("already", true, 1)]
    [InlineData("gone", true, 1)]
    [InlineData("tapped", false, 0)]
    [InlineData("mine", false, 0)]
    [InlineData("enchantment", false, 0)]
    public void Charismatic_Conqueror_makes_a_Vampire_unless_they_tap(string how, bool yes, int tokens)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Charismatic Conqueror");
        var foe = Held(game, how == "enchantment" ? Thing("Charm", "{1}", "Enchantment") : Creature("Foe"), how == "mine" ? P0 : P1);
        game.MoveToZone(foe, Zone.Battlefield, how == "mine" ? P0 : P1, tapped: how == "tapped");
        game.CheckStateAndTriggers();
        if (how == "already") Tap(game, foe);
        if (how == "gone") game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((tokens, true, how is "taps" or "already" or "tapped"), (Tokens(game).Count, Has(game, it, "Vigilance"), Tapped(game, foe)));
        if (tokens == 1) Assert.Equal(("1/1", true), (PT(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Lifelink")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wasitora_takes_a_creature_or_makes_a_Cat_Dragon(bool has)
    {
        var game = Start();
        var it = Cast(game, "Wasitora, Nekoru Queen");
        Turn(game, P0);
        var foe = Put(game, Creature("Foe"), has ? P1 : P0);
        Fight(game, [it], (foe, it));
        Assert.Equal((15, has ? Zone.Graveyard : Zone.Battlefield, has ? 0 : 1, true), (Life(game, P1), In(game, foe), Tokens(game).Count, Has(game, it, "Trample")));
        if (has) return;
        var token = Tokens(game).Single().Id;
        Assert.Equal(("3/3", true, 3), (PT(game, token), Has(game, token, "Flying"), Now(game, token).Colors.Count));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Smothering_Tithe_makes_a_Treasure_for_each_card_not_paid_for(bool pays, int treasures)
    {
        var game = Start(null, new Do(yes: pays));
        Cast(game, "Smothering Tithe");
        Lands(game, "Plains", 3, P1);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Empty(Tokens(game));
        game.Draw(P1, 2);
        Settle(game);
        Assert.Equal(treasures, On(game, "Treasure"));
    }

    [Theory]
    [InlineData("Lucille", true)]
    [InlineData("Lucille", false)]
    [InlineData("Gisa's Favorite Shovel", true)]
    [InlineData("Gisa's Favorite Shovel", false)]
    public void The_defender_sacrifices_a_creature_and_a_Walker_rises(string name, bool has)
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe"), has ? P1 : P0);
        var it = Cast(game, name);
        Use(game, it);
        Assert.Equal(("4/2", true), (PT(game, bear), Has(game, bear, "Menace")));
        Attack(game, bear);
        Assert.Equal((has ? Zone.Graveyard : Zone.Battlefield, has ? 1 : 0, 0), (In(game, foe), Tokens(game).Count, Tokens(game, P1).Count));
        if (has) Assert.Equal(("Walker", "2/2"), (Tokens(game)[0].Card.Name, PT(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData(1, true, 0, 1)]
    [InlineData(1, false, 0, 0)]
    [InlineData(0, true, 1, 0)]
    public void Horn_of_Plenty_gives_a_card_at_the_end_step(int by, bool pays, int mine, int theirs)
    {
        var game = Start(new Do("P1", yes: pays), new Do("P0", yes: pays));
        Cast(game, "Horn of Plenty");
        Cast(game, "Lightning Bolt", new PlayerId(by));
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Begin(game, Step.End);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
        Begin(game, Step.End, P1);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, true, 0, 1)]
    [InlineData(1, false, 0, 0)]
    [InlineData(0, true, 1, 0)]
    public void Unifying_Theory_sells_a_card_for_a_spell(int by, bool pays, int mine, int theirs)
    {
        var game = Start(new Do("P1", yes: pays), new Do("P0", yes: pays));
        Cast(game, "Unifying Theory");
        Cast(game, "Lightning Bolt", new PlayerId(by));
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void Urgoros_takes_a_card_or_draws(int held, int drawn)
    {
        var game = Start();
        var it = Cast(game, "Urgoros, the Empty One");
        Turn(game, P0);
        for (var i = 0; i < held; i++) Held(game, Bear, P1);
        Fight(game, [it]);
        Assert.Equal((16, held, 0, drawn, true), (Life(game, P1), game.P1().Graveyard.Count, Hand(game, P1), Hand(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(2, true, 0)]
    [InlineData(2, false, 2)]
    [InlineData(1, true, 2)]
    public void Rakdos_draws_unless_two_nonland_nontokens_go(int bears, bool yes, int drawn)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Rakdos, Patron of Chaos");
        if (bears == 1) Enter(game, "Voldaren Epicure", P1);
        else for (var i = 0; i < 2; i++) Put(game, Creature("Foe"), P1);
        Lands(game, "Plains", 2, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.End);
        Assert.Equal((drawn, drawn == 0 ? 2 : 0, true, true), (Hand(game), game.P1().Graveyard.Count, Has(game, it, "Flying"), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("creature", Zone.Graveyard, 20)]
    [InlineData("planeswalker", Zone.Graveyard, 20)]
    [InlineData("artifact", Zone.Battlefield, 15)]
    public void Cruel_Reality_eats_a_creature_or_planeswalker_or_five_life(string what, Zone zone, int life)
    {
        var game = Start(new Do("P1"), new Do(yes: false, few: true));
        Cast(game, "Cruel Reality");
        var it = Put(game, what switch { "creature" => Bear, "planeswalker" => Named("Jace Beleren"), _ => Named("Mind Stone") }, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game, P1)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((zone, life, 20), (In(game, it), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true, "2/1", 2)]
    [InlineData(false, "4/3", 0)]
    public void Terrapact_Intimidator_grows_or_brings_Landers(bool yes, string size, int landers)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Terrapact Intimidator");
        Assert.Equal((size, landers), (PT(game, it), On(game, "Lander")));
        if (!yes) return;
        Use(game, Tokens(game)[0].Id);
        Assert.Equal((1, 1, true), (On(game, "Lander"), On(game, "Forest"), Tapped(game, game.Find("Forest", Zone.Battlefield).Id)));
    }

    [Theory]
    [InlineData(1, true, Zone.Battlefield)]
    [InlineData(1, false, Zone.Graveyard)]
    [InlineData(0, false, Zone.Graveyard)]
    public void Woebringer_Demon_dies_when_nobody_is_left_to_feed_it(int turn, bool foe, Zone zone)
    {
        var game = Start(null, new Do(yes: false, few: true));
        var it = Cast(game, "Woebringer Demon");
        Assert.True(Has(game, it, "Flying"));
        if (foe) Put(game, Creature("Foe"), P1);
        Begin(game, Step.Upkeep, new PlayerId(turn));
        Assert.Equal((zone, foe ? 1 : 0), (In(game, it), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Kain_flies_on_your_turn_and_sells_himself()
    {
        var game = Start();
        var it = Cast(game, "Kain, Traitorous Dragoon");
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((18, P1, 2, 2, 18, true), (Life(game, P1), Whose(game, it), Hand(game), On(game, "Treasure"), Life(game), Tokens(game).All(x => x.Tapped)));
        Turn(game, P1);
        Assert.Equal((P1, true), (Whose(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Kain_gives_nothing_when_he_is_gone()
    {
        var game = Start();
        var it = Put(game, "Kain, Traitorous Dragoon");
        game.DealDamage(it, TargetRef.Of(P1), 2, true);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((0, 0, 20), (Hand(game), Tokens(game).Count, Life(game)));
    }

    [Theory]
    [InlineData(3, true, 20, false)]
    [InlineData(3, false, 18, true)]
    [InlineData(2, true, 18, true)]
    public void Mind_Whip_hurts_who_doesnt_pay(int lands, bool yes, int life, bool tapped)
    {
        var game = Start(new Do("Foe"), new Do(yes: yes));
        var foe = Put(game, Creature("Foe"), P1);
        Lands(game, "Plains", lands, P1);
        Cast(game, "Mind Whip");
        Begin(game, Step.Upkeep);
        Assert.False(Tapped(game, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((life, tapped, 20), (Life(game, P1), Tapped(game, foe), Life(game)));
    }

    [Theory]
    [InlineData(true, 3, 0, 20)]
    [InlineData(false, 0, 3, 12)]
    public void Combustible_Gearhulk_draws_or_burns(bool yes, int hand, int milled, int life)
    {
        var game = Start(null, new Do(yes: yes));
        Top(game, "Forest");
        Top(game, Creature("Five", cost: "{4}{G}"));
        Top(game, Spell("Three", "{X}{R}{R}{R}"));
        var it = Cast(game, "Combustible Gearhulk");
        Assert.Equal((hand, milled, life, 20, true), (Hand(game), game.P0().Graveyard.Count, Life(game, P1), Life(game), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData(1, true, 20, Zone.Battlefield)]
    [InlineData(1, false, 15, Zone.Graveyard)]
    [InlineData(0, true, 15, Zone.Graveyard)]
    public void Pillar_Tombs_of_Aku_wants_a_creature(int creatures, bool yes, int life, Zone zone)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Pillar Tombs of Aku");
        for (var i = 0; i < creatures; i++) Put(game, Creature("Foe"), P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((life, 20, zone, life == 20 ? 1 : 0), (Life(game, P1), Life(game), In(game, it), game.P1().Graveyard.Count));
        if (zone == Zone.Graveyard) return;
        Enter(game, "Mystic Decree", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 1, 20, false)]
    [InlineData(false, 0, 14, true)]
    public void Shakedown_Heavy_is_paid_off_with_a_card(bool yes, int hand, int life, bool tapped)
    {
        var game = Start(null, new Do(yes: yes));
        var it = Cast(game, "Shakedown Heavy");
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((hand, life, tapped, true), (Hand(game), Life(game, P1), Tapped(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData("Dream Tides", "One|Two|Green", "FFTT", 4)]
    [InlineData("Dream Tides", "One", "FTTT", 2)]
    [InlineData("Dream Tides", "", "TTTT", 0)]
    [InlineData("Mudslide", "One|Two|Green", "TTTF", 0)]
    [InlineData("Mudslide", "One|Two", "FFTF", 4)]
    [InlineData("Mudslide", "Green", "TTFF", 2)]
    public void Tapped_creatures_are_woken_for_two_mana_each(string name, string wakes, string tapped, int spent)
    {
        var game = Start(null, new Do(wakes, few: true, yes: wakes != ""));
        Cast(game, name);
        var them = new[] { Put(game, Creature("One", cost: "{W}"), P1), Put(game, Creature("Two", cost: "{W}"), P1), Put(game, Creature("Green"), P1), Put(game, "Storm Crow", P1) };
        var plains = Lands(game, "Plains", 4, P1);
        Tap(game, them);
        Turn(game, P1, Step.Untap);
        Assert.Equal(name == "Mudslide" ? 3 : 4, them.Count(x => Tapped(game, x)));
        Combat(game, Step.Upkeep, []);
        Assert.Equal((tapped, spent), (string.Concat(them.Select(x => Tapped(game, x) ? 'T' : 'F')), plains.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData("Bear", "5/3", false)]
    [InlineData("Rat", "5/3", true)]
    [InlineData("Rat at home", "4/3", false)]
    public void Charging_Hooligan_counts_the_attackers(string ally, string size, bool trample)
    {
        var game = Start();
        var it = Cast(game, "Charging Hooligan");
        var other = Put(game, Creature("Ally", type: ally.Split(' ')[0]), P0);
        Attack(game, ally.Contains("home") ? [it] : [it, other]);
        Assert.Equal((size, trample, "2/2"), (PT(game, it), Has(game, it, "Trample"), PT(game, other)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("milled", 22, 18)]
    [InlineData("dead", 22, 18)]
    [InlineData("theirs", 20, 20)]
    public void Dawnhand_Eulogist_speaks_over_a_dead_Elf(string where, int life, int theirs)
    {
        var game = Start();
        if (where == "milled") Top(game, "Llanowar Elves");
        else Dead(game, Named("Llanowar Elves"), where == "theirs" ? P1 : P0);
        var it = Cast(game, "Dawnhand Eulogist");
        Assert.Equal((life, theirs, where == "dead" ? 4 : 3, true), (Life(game), Life(game, P1), game.P0().Graveyard.Count, Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData(true, 21, 23)]
    [InlineData(false, 20, 20)]
    public void Pious_Kitsune_prays_with_Eight_and_a_Half_Tails(bool there, int first, int second)
    {
        var game = Start();
        var it = Cast(game, "Pious Kitsune");
        if (there) Put(game, "Eight-and-a-Half-Tails", P1);
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((1, first), (Counters(game, it, "devotion"), Life(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal((2, second), (Counters(game, it, "devotion"), Life(game)));
        Turn(game, P0);
        Use(game, it);
        Assert.Equal((1, second + 1, true), (Counters(game, it, "devotion"), Life(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Dragon", Zone.Graveyard)]
    [InlineData("Bear", Zone.Battlefield)]
    public void The_Black_Arrow_fells_a_Dragon(string type, Zone zone)
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Put(game, Creature("Foe", 5, 5, type), P1);
        var (mine, other) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Other", 5, 5, "Dragon"), P1));
        Turn(game, P1);
        var it = Cast(game, "The Black Arrow");
        Assert.Equal((zone, zone == Zone.Graveyard ? 0 : 1, Zone.Battlefield), (In(game, foe), game.State.Object(foe).Damage, In(game, other)));
        Turn(game, P0);
        Begin(game, Step.Main1);
        Use(game, it);
        Assert.Equal(("3/3", true), (PT(game, mine), Has(game, mine, "Reach")));
    }

    [Theory]
    [InlineData("P1", 18, 0)]
    [InlineData("P0", 20, 1)]
    [InlineData("Foe", 20, 1)]
    public void Sonic_Shrieker_shocks_and_a_player_hurt_discards(string target, int theirs, int held)
    {
        var game = Start(new Do(target));
        var foe = Put(game, Creature("Foe"), P1);
        Held(game, Bear, P1);
        var mine = Held(game, Bear);
        var it = Cast(game, "Sonic Shrieker");
        Assert.Equal((target == "P0" ? 20 : 22, theirs, held, true), (Life(game), Life(game, P1), Hand(game, P1), Has(game, it, "Flying")));
        Assert.Equal((target == "Foe" ? Zone.Graveyard : Zone.Battlefield, target == "P0" ? Zone.Graveyard : Zone.Hand), (In(game, foe), In(game, mine)));
    }

    [Theory]
    [InlineData("Wall of Omens", true, Zone.Graveyard, 24)]
    [InlineData("Wall of Omens", false, Zone.Battlefield, 20)]
    [InlineData("Darksteel Myr", true, Zone.Battlefield, 20)]
    public void Noxious_Gearhulk_eats_a_creature_for_its_toughness(string victim, bool yes, Zone zone, int life)
    {
        var game = Start(new Do($"Noxious Gearhulk|{victim}", yes: yes));
        var foe = Enter(game, victim, P1);
        var it = Cast(game, "Noxious Gearhulk");
        Assert.Equal((zone, life, Zone.Battlefield, true), (In(game, foe), Life(game), In(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData(6, false, Zone.Battlefield, 20)]
    [InlineData(5, false, Zone.Graveyard, 13)]
    [InlineData(5, true, Zone.Battlefield, 20)]
    public void Cosmic_Horror_burns_you_only_when_destroyed(int swamps, bool indestructible, Zone zone, int life)
    {
        var game = Start();
        var it = Cast(game, "Cosmic Horror");
        game.Emit(new PoolEmptied(P0));
        Lands(game, "Swamp", swamps);
        if (indestructible) Count(game, it, "Indestructible", 1);
        Assert.Equal((indestructible, true), (Has(game, it, "Indestructible"), Has(game, it, "FirstStrike")));
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, life, 20), (In(game, it), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Creature", true, 22, "3/2")]
    [InlineData("Sorcery", true, 20, "4/3")]
    [InlineData("Artifact", true, 22, "3/2")]
    [InlineData("Creature", false, 20, "3/2")]
    public void Deathgorge_Scavenger_eats_the_dead(string type, bool yes, int life, string size)
    {
        var game = Start(new Do("Dead|Later", yes: yes, few: true));
        var dead = Dead(game, type == "Artifact" ? Thing("Dead", "{1}", "Artifact", "Creature") : Thing("Dead", "{1}", type), P1);
        var it = Cast(game, "Deathgorge Scavenger");
        Assert.Equal((yes ? Zone.Exile : Zone.Graveyard, life, size), (In(game, dead), Life(game), PT(game, it)));
        Turn(game, P0);
        Dead(game, Spell("Later"));
        Attack(game, it);
        Assert.Equal((yes ? "4/3" : "3/2", life), (PT(game, it), Life(game)));
    }

    [Theory]
    [InlineData("Creature", 1)]
    [InlineData("Sorcery", 0)]
    public void Raven_Eagle_finds_a_Clue_by_a_dead_creature(string type, int clues)
    {
        var game = Start(new Do("Dead"));
        var first = Dead(game, Thing("Dead", "{1}", type), P1);
        var it = Cast(game, "Raven Eagle");
        Assert.Equal((Zone.Exile, clues), (In(game, first), On(game, "Clue")));
        var second = Dead(game, Thing("Dead", "{1}", type));
        Attack(game, it);
        Assert.Equal((Zone.Exile, 2 * clues), (In(game, second), On(game, "Clue")));
        Attack(game, it);
        Assert.Equal((2 * clues, true), (On(game, "Clue"), Has(game, it, "Flying")));
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        game.Draw(P0, 2);
        Settle(game);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Artifact", 1)]
    [InlineData("Creature", 0)]
    public void Mastermind_Plum_takes_a_Treasure_and_spends_it(string type, int treasures)
    {
        var game = Start(new Do("Dead"));
        var it = Cast(game, "Mastermind Plum");
        var dead = Dead(game, Thing("Dead", "{1}", type), P1);
        Attack(game, it);
        Assert.Equal((Zone.Exile, treasures), (In(game, dead), On(game, "Treasure")));
        Begin(game, Step.Main2);
        game.Emit(new PoolEmptied(P0));
        if (treasures == 0) Lands(game, "Swamp", 1);
        Cast(game, Thing("Relic", "{1}", "Artifact"), each: 0);
        Assert.Equal((treasures, 20 - treasures, 0, 1), (Hand(game), Life(game), On(game, "Treasure"), On(game, "Relic")));
    }

    [Theory]
    [InlineData("P1", "Serra Angel", true, "5/5", Zone.Exile)]
    [InlineData("P1", "Serra Angel", false, "2/5", Zone.Graveyard)]
    [InlineData("P1", "Divination", true, "2/5", Zone.Exile)]
    [InlineData("P0", "Serra Angel", true, "1/4", Zone.Graveyard)]
    public void Lazav_becomes_a_dead_creature_for_a_crime(string target, string dead, bool yes, string size, Zone zone)
    {
        var game = Start(new Do($"{target}|{dead}", yes: yes, few: true));
        var it = Cast(game, "Lazav, Familiar Stranger");
        var card = Dead(game, Named(dead));
        Cast(game, "Lightning Bolt");
        Assert.Equal((size, zone, size == "5/5"), (PT(game, it), In(game, card), Has(game, it, "Flying")));
        Cast(game, "Lightning Bolt");
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal((target == "P1" ? "2/5" : "1/4", "Lazav, Familiar Stranger"), (PT(game, it), game.State.Object(it).Card.Name));
        Cast(game, "Lightning Bolt");
        if (target == "P1") Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Deathbonnet_Sprout_grows_on_three_dead_creatures(int dead, bool grows)
    {
        var game = Start(new Do("Dead|Land"));
        var it = Cast(game, "Deathbonnet Sprout // Deathbonnet Hulk");
        for (var i = 0; i < dead; i++) Dead(game, Creature("Dead"));
        Dead(game, Creature("Theirs"), P1);
        Top(game, Creature("Dead"));
        Begin(game, Step.Upkeep);
        Assert.Equal((grows ? "3/3" : "1/1", dead + 1), (PT(game, it), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Creature", true, "4/4", Zone.Exile)]
    [InlineData("Sorcery", true, "3/3", Zone.Exile)]
    [InlineData("Creature", false, "3/3", Zone.Graveyard)]
    public void Deathbonnet_Hulk_eats_the_dead(string type, bool yes, string size, Zone zone)
    {
        var game = Start(new Do("Dead", yes: yes, few: true));
        var it = Put(game, "Deathbonnet Sprout // Deathbonnet Hulk");
        game.Transform(it);
        var dead = Dead(game, Thing("Dead", "{1}", type), P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((size, zone), (PT(game, it), In(game, dead)));
    }

    [Theory]
    [InlineData("Creature", "Sorcery", false, 22, "Exile,Exile")]
    [InlineData("Creature", "Creature", false, 22, "Exile,Exile")]
    [InlineData("Sorcery", "Artifact", false, 20, "Exile,Exile")]
    [InlineData("Creature", "Creature", true, 22, "Exile,Graveyard")]
    public void Soul_Shackled_Zombie_empties_a_single_graveyard(string first, string second, bool apart, int life, string zones)
    {
        var game = Start(new Do("One|Two"));
        var (one, two) = (Dead(game, Thing("One", "{1}", first), P1), Dead(game, Thing("Two", "{1}", second), apart ? P0 : P1));
        Cast(game, "Soul-Shackled Zombie");
        Assert.Equal((zones, life, 40 - life), (Zones(game, one, two), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Diregraf Scavenger", "Creature", 2)]
    [InlineData("Diregraf Scavenger", "Sorcery", 0)]
    [InlineData("Graveyard Trespasser // Graveyard Glutton", "Creature", 1)]
    [InlineData("Graveyard Trespasser // Graveyard Glutton", "Sorcery", 0)]
    public void A_dead_creature_exiled_drains(string name, string type, int drained)
    {
        var game = Start(new Do("Dead"));
        var dead = Dead(game, Thing("Dead", "{1}", type), P1);
        var it = Cast(game, name);
        Assert.Equal((Zone.Exile, 20 + drained, 20 - drained), (In(game, dead), Life(game), Life(game, P1)));
        if (drained != 1) return;
        Dead(game, Creature("Dead"));
        Dead(game, Creature("Dead"));
        Attack(game, it);
        Assert.Equal((22, 18, 1), (Life(game), Life(game, P1), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Diregraf_Scavenger_may_find_no_card_and_is_deadly()
    {
        var game = Start();
        var it = Cast(game, "Diregraf Scavenger");
        Assert.Equal((20, true), (Life(game), Has(game, it, "Deathtouch")));
    }

    [Theory]
    [InlineData("Creature", "Creature", 2)]
    [InlineData("Creature", "Sorcery", 1)]
    [InlineData("Artifact", "Sorcery", 0)]
    public void Graveyard_Glutton_drains_for_each_creature_card(string first, string second, int drained)
    {
        var game = Start(new Do("One|Two"));
        var it = Cast(game, "Graveyard Trespasser // Graveyard Glutton");
        Assert.Equal("Day", game.State.DayNight, ignoreCase: true);
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal("4/4", PT(game, it));
        var (one, two) = (Dead(game, Thing("One", "{1}", first), P1), Dead(game, Thing("Two", "{1}", second)));
        Attack(game, it);
        Assert.Equal(("Exile,Exile", 20 + drained, 20 - drained), (Zones(game, one, two), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, 1, Zone.Battlefield, 0)]
    [InlineData(false, 0, Zone.Battlefield, 0)]
    [InlineData(true, 1, Zone.Battlefield, 0)]
    [InlineData(true, 2, Zone.Battlefield, 1)]
    public void Graveyard_Trespasser_is_warded_by_a_discard(bool night, int cards, Zone zone, int left)
    {
        var game = Start(null, new Do("Graveyard Trespasser|Graveyard Glutton"));
        var it = Cast(game, "Graveyard Trespasser // Graveyard Glutton");
        if (night) game.SetDayNight("Night");
        for (var i = 0; i < cards; i++) Held(game, Bear, P1);
        Cast(game, "Shock", P1);
        Assert.Equal((zone, cards == 0 ? 0 : 2, left), (In(game, it), game.State.Object(it).Damage, Hand(game, P1)));
    }

    [Theory]
    [InlineData("Forest", "Treasure")]
    [InlineData("Llanowar Elves", "Insect")]
    [InlineData("Divination", "Blood")]
    [InlineData("Dryad Arbor", "Insect,Treasure")]
    [InlineData("Mind Stone", "Blood")]
    public void Old_Rutstein_makes_of_a_milled_card_what_it_is(string card, string tokens)
    {
        var game = Start();
        Top(game, card);
        Cast(game, "Old Rutstein");
        Assert.Equal(tokens, string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()));
        Top(game, card);
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((2 * tokens.Split(',').Length, 2), (Tokens(game).Count, game.P0().Graveyard.Count));
        if (tokens == "Insect") Assert.Equal("1/1", PT(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("Forest", 21, 20)]
    [InlineData("Test Bear", 20, 19)]
    public void Lorehold_Excavation_digs_life_or_damage(string card, int life, int theirs)
    {
        var game = Start();
        var it = Cast(game, "Lorehold Excavation");
        Top(game, card == "Forest" ? Named(card) : Bear);
        Begin(game, Step.End, P1);
        Begin(game, Step.End);
        Assert.Equal((life, theirs, 1), (Life(game), Life(game, P1), game.P0().Graveyard.Count));
        Begin(game, Step.Main1);
        if (card == "Forest")
        {
            Mana(game);
            Assert.Empty(Abilities(game, it));
            return;
        }
        Use(game, it);
        var token = Tokens(game).Single();
        Assert.Equal((1, "3/2", true, 2, "Spirit"), (game.P0().Exile.Count, PT(game, token.Id), token.Tapped, Now(game, token.Id).Colors.Count, token.Card.Name));
    }

    [Theory]
    [InlineData("Forest", 0)]
    [InlineData("Test Bear", 4)]
    public void Loafing_Giant_does_nothing_over_a_land(string card, int damage)
    {
        var game = Start();
        var it = Cast(game, "Loafing Giant");
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        var top = card == "Forest" ? Named(card) : Bear;
        Turn(game, P0);
        Top(game, top);
        Fight(game, [it]);
        Assert.Equal((20 - damage, 1), (Life(game, P1), game.P0().Graveyard.Count));
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        Top(game, top);
        Fight(game, [foe], (it, foe));
        Assert.Equal((damage, 5, 2), (game.State.Object(foe).Damage, game.State.Object(it).Damage, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Divination", "5/4")]
    [InlineData("Lightning Bolt", "5/4")]
    [InlineData("Llanowar Elves", "3/2")]
    public void Aberrant_Researcher_is_perfected_by_a_spell(string card, string size)
    {
        var game = Start();
        var it = Cast(game, "Aberrant Researcher // Perfected Form");
        Top(game, card);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("3/2", PT(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal((size, true, 1), (PT(game, it), Has(game, it, "Flying"), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Mind Stone", true, 19, 17)]
    [InlineData("Mind Stone", false, 20, 20)]
    [InlineData("Darksteel Ingot", true, 20, 20)]
    public void Tuktuk_Scrapper_burns_for_each_Ally_when_the_artifact_dies(string artifact, bool yes, int first, int second)
    {
        var game = Start(new Do(artifact, yes: yes));
        var one = Put(game, artifact, P1);
        Cast(game, "Tuktuk Scrapper");
        Assert.Equal((yes && first == 19 ? Zone.Graveyard : Zone.Battlefield, first), (In(game, one), Life(game, P1)));
        if (first == 19) Put(game, artifact, P1);
        Put(game, Bear, P0);
        Settle(game);
        Assert.Equal(first, Life(game, P1));
        Put(game, Creature("Friend", type: "Ally"), P0);
        Settle(game);
        Assert.Equal(second, Life(game, P1));
    }

    [Theory]
    [InlineData("Mind Stone", true, 17)]
    [InlineData("Mind Stone", false, 20)]
    [InlineData("Darksteel Ingot", true, 20)]
    public void Afflicted_Deserter_ransacks_as_it_turns(string artifact, bool yes, int life)
    {
        var game = Start(new Do(artifact, yes: yes));
        var it = Cast(game, "Afflicted Deserter // Werewolf Ransacker");
        var stone = Put(game, artifact, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("5/4", life, life == 17 ? Zone.Graveyard : Zone.Battlefield), (PT(game, it), Life(game, P1), In(game, stone)));
        Begin(game, Step.Main1);
        Cast(game, Bear);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P0);
        Begin(game, Step.Main1);
        Cast(game, Bear);
        Cast(game, Bear);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("3/2", life), (PT(game, it), Life(game, P1)));
    }

    [Fact]
    public void Mysterious_Limousine_swaps_its_passenger()
    {
        var game = Start(new Do("One|Two"));
        var one = Put(game, Creature("One"), P1);
        var it = Cast(game, "Mysterious Limousine");
        var two = Put(game, Creature("Two"), P1);
        Assert.Equal("Exile,Battlefield", Zones(game, one, two));
        Put(game, Bear, P0);
        Turn(game, P0);
        Begin(game, Step.Main1);
        Use(game, it);
        Attack(game, it);
        Assert.Equal(("Battlefield,Exile", P1), (Zones(game, one, two), Whose(game, one)));
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield", Zones(game, one, two));
    }

    [Fact]
    public void Mysterious_Limousine_keeps_its_passenger_when_nobody_gets_in()
    {
        var game = Start(new Do("One", few: true));
        var one = Put(game, Creature("One"), P1);
        var it = Cast(game, "Mysterious Limousine");
        Attack(game, it);
        Assert.Equal(Zone.Exile, In(game, one));
    }

    [Theory]
    [InlineData("Test Bear", true, 3, 1)]
    [InlineData("Test Bear", false, 3, 0)]
    [InlineData("Galadriel of Lothlórien", true, 0, 0)]
    public void Galadriel_scries_for_another_Ring_bearer_and_finds_land(string bearer, bool yes, int looked, int lands)
    {
        var game = Start(new Do(bearer, yes: yes, few: true));
        Cast(game, "Galadriel of Lothlórien");
        Put(game, Bear, P0);
        Cast(game, "Birthday Escape");
        Assert.Equal((looked, lands, 1), (Looked(game), On(game, "Forest"), Hand(game)));
        if (lands == 1) Assert.True(Tapped(game, game.Find("Forest", Zone.Battlefield).Id));
    }

    [Fact]
    public void Galadriel_leaves_a_card_that_is_no_land()
    {
        var game = Start(new Do(few: true));
        Cast(game, "Galadriel of Lothlórien");
        var top = Top(game, Creature("Topmost"));
        Cast(game, "Eyes Everywhere");
        Begin(game, Step.Upkeep);
        Assert.Equal((1, top, 0), (Looked(game), game.P0().Library[0], On(game, "Forest")));
    }

    [Theory]
    [InlineData("{2}{G}", true, Zone.Battlefield)]
    [InlineData("{3}{G}", true, Zone.Graveyard)]
    [InlineData("{2}{G}", false, Zone.Library)]
    public void Yathan_Roadwatcher_brings_a_milled_creature_when_cast(string cost, bool cast, Zone zone)
    {
        var game = Start();
        var top = Top(game, Creature("Topmost", cost: cost));
        if (cast) Cast(game, "Yathan Roadwatcher");
        else Enter(game, "Yathan Roadwatcher");
        Assert.Equal((zone, cast ? 36 : 41, zone == Zone.Graveyard ? 4 : cast ? 3 : 0), (In(game, top), Library(game) - (cast ? 1 : 0), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Desolation Giant", true, "Graveyard,Graveyard")]
    [InlineData("Desolation Giant", false, "Graveyard,Battlefield")]
    [InlineData("Desolation Angel", true, "Graveyard,Graveyard")]
    [InlineData("Desolation Angel", false, "Graveyard,Battlefield")]
    public void Desolation_spares_theirs_unless_kicked(string name, bool kicked, string zones)
    {
        var game = Start(new Do(yes: kicked));
        var giant = name == "Desolation Giant";
        var (mine, theirs, other) = giant ? (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, "Plains", P1)) : (Put(game, "Plains"), Put(game, "Plains", P1), Put(game, Bear, P0));
        var it = Cast(game, name);
        Assert.Equal((zones + ",Battlefield,Battlefield", !giant), (Zones(game, mine, theirs, other, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Vineshaper_Prodigy_picks_one_of_three_when_kicked(bool kicked, int hand)
    {
        var game = Start(new Do("Two", yes: kicked));
        var (three, two, one) = (Top(game, Creature("Three")), Top(game, Creature("Two")), Top(game, Creature("One")));
        Cast(game, "Vineshaper Prodigy");
        Assert.Equal((hand, kicked ? Zone.Hand : Zone.Library, 43 - hand), (Hand(game), In(game, two), Library(game)));
        Assert.Equal(kicked, new[] { three, one }.All(game.P0().Library.TakeLast(2).Contains));
    }

    [Theory]
    [InlineData("Naru Meha, Master Wizard", 0, 20, 14)]
    [InlineData("Dualcaster Mage", 0, 20, 14)]
    [InlineData("Naru Meha, Master Wizard", 1, 17, 20)]
    [InlineData("Dualcaster Mage", 1, 17, 17)]
    public void A_flashed_wizard_copies_a_spell_on_the_stack(string name, int by, int life, int theirs)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Cast(game, "Lightning Bolt", new PlayerId(by), settle: false);
        Cast(game, name);
        Assert.Equal((life, theirs, 1), (Life(game), Life(game, P1), On(game, name)));
    }

    [Fact]
    public void Naru_Meha_leads_other_Wizards()
    {
        var game = Start();
        var (mine, theirs, bear) = (Put(game, Creature("Mine", type: "Wizard"), P0), Put(game, Creature("Theirs", type: "Wizard"), P1), Put(game, Bear, P0));
        var it = Cast(game, "Naru Meha, Master Wizard");
        Assert.Equal(("3/3", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, mine), PT(game, theirs), PT(game, bear)));
    }

    [Fact]
    public void Renegade_Bull_charges_with_an_old_spell()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var it = Cast(game, "Renegade Bull");
        Cast(game, Spell(cost: "{3}{R}"));
        Assert.Equal("4/5", PT(game, it));
        Cast(game, Bear);
        Assert.Equal("4/5", PT(game, it));
        Turn(game, P0);
        Assert.Equal(("0/5", true), (PT(game, it), Has(game, it, "Trample")));
        var bolt = Dead(game, Named("Lightning Bolt"));
        Attack(game, it);
        Assert.Equal((17, "1/5", Zone.Exile), (Life(game, P1), PT(game, it), In(game, bolt)));
    }

    [Theory]
    [InlineData(true, 17, 1)]
    [InlineData(false, 20, 0)]
    public void Wondrous_Crucible_casts_a_card_from_the_dead(bool yes, int life, int bears)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Cast(game, "Wondrous Crucible");
        var bolt = Dead(game, Named("Lightning Bolt"));
        Begin(game, Step.End, P1);
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, life, 2), (In(game, bolt), Life(game, P1), game.P0().Graveyard.Count));
        var bear = Dead(game, Bear);
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, bears, 4, Zone.Battlefield), (In(game, bear), Tokens(game).Count(x => x.Card.Name == "Test Bear"), game.P0().Graveyard.Count, In(game, it)));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(2, 17)]
    public void Wondrous_Crucible_wards_your_permanents(int lands, int damage)
    {
        var game = Start(null, new Do("Mine"));
        Put(game, "Wondrous Crucible");
        var mine = Put(game, Creature("Mine", 5, 5), P0);
        Lands(game, "Mountain", lands + 1, P1);
        Cast(game, "Lightning Bolt", P1, each: 0);
        Assert.Equal(20 - damage, game.State.Object(mine).Damage);
    }

    [Theory]
    [InlineData("Lightning Bolt", 1, Zone.Exile, 17, "4/5")]
    [InlineData("Lightning Bolt", 0, Zone.Exile, 17, "4/5")]
    [InlineData("Lightning Strike", 1, Zone.Exile, 17, "4/5")]
    [InlineData("Jaya's Greeting", 1, Zone.Exile, 17, "4/5")]
    [InlineData("Fiery Temper", 1, Zone.Graveyard, 20, "3/4")]
    [InlineData("Llanowar Elves", 1, Zone.Graveyard, 20, "3/4")]
    public void Narset_casts_a_small_spell_from_any_graveyard(string card, int whose, Zone zone, int life, string size)
    {
        var game = Start(new Do($"{card}|P1|Foe"));
        var it = Cast(game, "Narset, Enlightened Exile");
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        var dead = Dead(game, Named(card), new PlayerId(whose));
        Attack(game, it);
        Assert.Equal((zone, life - 20, size, zone == Zone.Exile ? "3/3" : "2/2"), (In(game, dead), Life(game, P1) - 20 - game.State.Object(foe).Damage, PT(game, it), PT(game, bear)));
    }

    [Theory]
    [InlineData("Shatter", "Artifact", 2, true)]
    [InlineData("Stone Rain", "Land", 2, true)]
    [InlineData("Lightning Bolt", "Creature", 0, false)]
    public void Fin_Fang_Foom_copies_what_hits_an_artifact_or_land(string spell, string type, int counters, bool copied)
    {
        var game = Start(type == "Creature" ? new Do("P1") : new Turns("One", "Two"));
        var it = Cast(game, "Fin Fang Foom");
        foreach (var name in new[] { "One", "Two", "Three" }) Put(game, Thing(name, "{1}", type), P1);
        Cast(game, spell);
        Assert.Equal((counters, copied ? 2 : 0, copied ? 20 : 17, true), (Counters(game, it), game.P1().Graveyard.Count, Life(game, P1), Has(game, it, "Flying")));
    }

    [Fact]
    public void Double_Vision_sees_only_the_first_spell_of_each_turn()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Double Vision");
        Cast(game, Bear);
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
        Turn(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(5, Life(game, P1));
    }

    [Fact]
    public void Double_Vision_comes_too_late_for_a_second_spell()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Lightning Bolt");
        Cast(game, "Double Vision");
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Photon_Blast_Barrage_strikes_once_more_for_each_X(int x, int damage)
    {
        var game = Start(new Do("Foe", number: x));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Cast(game, "Photon Blast Barrage");
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Fact]
    public void Photon_Blast_Barrage_finds_new_targets()
    {
        var game = Start(new Turns("One", "Two", "Three"));
        var foes = new[] { "One", "Two", "Three", "Four" }.Select(x => Put(game, Creature(x, 1, 1), P1)).ToArray();
        game.Emit(new ManaAdded(P0, Color.Red, 4));
        Cast(game, "Photon Blast Barrage", each: 0);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield", Zones(game, foes));
    }

    /// <summary>Takes the first of these for its first choice of targets, the next for its next one, and so on.</summary>
    sealed class Turns(params string[] wants) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(wants[Math.Min(decision is ChooseTargets ? _next++ : 0, wants.Length - 1)]).Decide(state, decision);
    }

    [Fact]
    public void Mischievous_Quanar_copies_as_it_turns_up()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = CastDown(game, "Mischievous Quanar");
        Cast(game, "Lightning Bolt", settle: false);
        FaceUp(game, it);
        Assert.Equal((14, "3/3"), (Life(game, P1), PT(game, it)));
        Use(game, it);
        Assert.Equal((true, "2/2"), (game.State.Object(it).FaceDown, PT(game, it)));
        Cast(game, "Lightning Bolt", P1, settle: false);
        FaceUp(game, it);
        Assert.Equal((11, 17), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 14)]
    public void Surge_to_Victory_copies_the_card_for_each_creature_that_hits(bool yes, int life)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes));
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var bolt = Dead(game, Named("Lightning Bolt"));
        Cast(game, "Surge to Victory");
        Assert.Equal((Zone.Exile, "3/2"), (In(game, bolt), PT(game, one)));
        Fight(game, [one, two]);
        Assert.Equal(life, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Assert.Equal("2/2", PT(game, one));
        Fight(game, [one]);
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Theory]
    [InlineData("Lightning Bolt", 1, "2/2", 20)]
    [InlineData("Fight with Fire", 0, "4/4", 20)]
    [InlineData("Volcanic Geyser", 0, "6/6", 20)]
    [InlineData("Carnage Tyrant", 0, "7/7", 20)]
    public void Draining_Whelk_drinks_a_spell(string spell, int by, string size, int life)
    {
        var game = Start(new Do("Foe", number: 3), new Do("P0"));
        Put(game, Creature("Foe", 9, 9), P1);
        var card = Cast(game, spell, new PlayerId(by), settle: false);
        var it = Cast(game, "Draining Whelk");
        Assert.Equal((size, life, spell[0] == 'C' ? Zone.Battlefield : Zone.Graveyard, true), (PT(game, it), Life(game), In(game, card), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("{2}{U}", 3)]
    [InlineData("{X}{U}", 4)]
    public void Grandmother_Goby_turns_the_mana_of_a_spell_into_Merfolk(string cost, int merfolk)
    {
        var game = Start(new Do(number: 3));
        Cast(game, "Grandmother Goby");
        var bear = Cast(game, Bear);
        var spell = Cast(game, Spell(cost: cost, type: "Artifact"));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, merfolk), (In(game, bear), In(game, spell), On(game, "Merfolk")));
        var token = Tokens(game)[0].Id;
        Assert.Equal(("1/1", Color.Blue), (PT(game, token), Now(game, token).Colors.Single()));
        Cast(game, Spell(type: "Instant"), P1);
        Assert.Equal(merfolk, On(game, "Merfolk"));
    }

    [Theory]
    [InlineData("Lunar Force", 1, true)]
    [InlineData("Lunar Force", 0, false)]
    [InlineData("Hesitation", 1, true)]
    [InlineData("Hesitation", 0, true)]
    public void A_waiting_enchantment_counters_a_spell_and_goes(string name, int by, bool counters)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Cast(game, name);
        Cast(game, "Lightning Bolt", new PlayerId(by));
        Assert.Equal((counters ? Zone.Graveyard : Zone.Battlefield, counters ? 40 : 37), (In(game, it), Life(game) + Life(game, P1)));
        Cast(game, "Lightning Bolt", new PlayerId(by));
        Assert.Equal(counters ? 37 : 34, Life(game) + Life(game, P1));
    }

    [Fact]
    public void Lunar_Force_counters_even_when_it_is_gone()
    {
        var game = Start(null, new Do("P0"));
        var it = Cast(game, "Lunar Force");
        Cast(game, "Lightning Bolt", P1, settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Krenko_brings_as_many_Goblins_as_he_is_strong()
    {
        var game = Start();
        var it = Cast(game, "Krenko, Tin Street Kingpin");
        Attack(game, it);
        Assert.Equal(("2/3", 2), (PT(game, it), On(game, "Goblin")));
        Assert.DoesNotContain(Tokens(game), x => x.Attacking);
        Attack(game, it);
        Assert.Equal(("3/4", 5, "1/1"), (PT(game, it), On(game, "Goblin"), PT(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Krenko_gone_still_brings_his_last_power_in_Goblins()
    {
        var game = Start();
        var it = Put(game, "Krenko, Tin Street Kingpin");
        Count(game, it, "+1/+1", 2);
        game.Emit(new AttackersDeclared(P0, [it], new Dictionary<ObjectId, TargetRef> { [it] = TargetRef.Of(P1) }.ToImmutableDictionary()));
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(3, On(game, "Goblin"));
    }

    [Fact]
    public void Grizzlegom_counts_each_kind_of_land()
    {
        var game = Start();
        var it = Cast(game, "Grizzlegom, Hurloon Hero");
        var kinds = new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" };
        for (var i = 0; i < 5; i++) Lands(game, kinds[i], i + 1);
        Lands(game, "Swamp", 2, P1);
        Attack(game, it);
        Assert.Equal((1, "1/1", 2, 17, 4, 25), (On(game, "Soldier"), PT(game, Tokens(game)[0].Id), Hand(game), Life(game, P1), Counters(game, it), Life(game)));
    }

    [Fact]
    public void Otharri_gathers_Rebels_and_rises_again()
    {
        var game = Start();
        var it = Cast(game, "Otharri, Suns' Glory");
        Assert.Equal((true, true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink"), Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal((1, 1, 15, 23), (game.P0().CountersOf("experience"), On(game, "Rebel"), Life(game, P1), Life(game)));
        Assert.Equal(("2/2", true), (PT(game, Tokens(game)[0].Id), Tokens(game)[0].Tapped));
        Turn(game, P0);
        Attack(game, it);
        Assert.Equal((2, 3), (game.P0().CountersOf("experience"), On(game, "Rebel")));
        Dies(game, it);
        Mana(game);
        Assert.Empty(Abilities(game, it));
        Turn(game, P0, Step.Untap);
        Begin(game, Step.Main1);
        Use(game, it);
        Assert.Equal((Zone.Battlefield, true, 1), (In(game, it), Tapped(game, it), Tokens(game).Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("P1", 2)]
    [InlineData("P0", 1)]
    public void Necromancers_Covenant_raises_a_whole_graveyard(string whose, int zombies)
    {
        var game = Start(new Do(whose));
        var dead = new[] { Dead(game, Bear, P1), Dead(game, Bear, P1), Dead(game, Spell(), P1), Dead(game, Bear) };
        var (mine, theirs) = (Put(game, Creature("Mine", type: "Zombie"), P0), Put(game, Creature("Theirs", type: "Zombie"), P1));
        Cast(game, "Necromancer's Covenant");
        Assert.Equal((whose == "P1" ? "Exile,Exile,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard,Exile", zombies), (Zones(game, dead), On(game, "Zombie")));
        Assert.Equal(("2/2", true, true, false), (PT(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Lifelink"), Has(game, mine, "Lifelink"), Has(game, theirs, "Lifelink")));
    }

    [Fact]
    public void Abdel_Adrian_trades_permanents_for_Soldiers_until_he_leaves()
    {
        var game = Start(new Do("Test Bear|Mind Stone|Blood|Forest|Theirs"));
        var (bear, stone, land, theirs) = (Put(game, Bear, P0), Put(game, "Mind Stone"), Put(game, "Forest"), Put(game, Creature("Theirs"), P1));
        Put(game, "Voldaren Epicure");
        Settle(game);
        var it = Cast(game, "Abdel Adrian, Gorion's Ward");
        Assert.Equal(("Exile,Exile,Battlefield,Battlefield", 3, 0, "1/1"), (Zones(game, bear, stone, land, theirs), On(game, "Soldier"), On(game, "Blood"), PT(game, Tokens(game)[0].Id)));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", 3, 0), (Zones(game, bear, stone), On(game, "Soldier"), On(game, "Blood")));
    }

    [Fact]
    public void Abdel_Adrian_gone_first_exiles_nothing()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var it = Put(game, "Abdel Adrian, Gorion's Ward");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, bear), Tokens(game).Count));
    }

    [Fact]
    public void Assemble_the_Legion_musters_one_more_each_turn()
    {
        var game = Start();
        var it = Cast(game, "Assemble the Legion");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 1), (Counters(game, it, "muster"), Tokens(game).Count));
        Begin(game, Step.Upkeep);
        var token = Tokens(game)[0].Id;
        Assert.Equal((2, 3, "1/1", true, 2), (Counters(game, it, "muster"), Tokens(game).Count, PT(game, token), Has(game, token, "Haste"), Now(game, token).Colors.Count));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(5, Tokens(game).Count);
    }
}
