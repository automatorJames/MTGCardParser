using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 069: triggers that say "you may": destroy, discard, draw, exchange, exile, fight, gain and lose life, mill, move counters, cast.</summary>
public sealed class Parcel069Tests : CardPlay
{
    const int FaceDown = -3, ForetellExile = -6, Foretold = -7, Warp = -12, Mutate = -30, Emerge = -31, Offering = -37;

    /// <summary>A creature as "2/2 Elf,Warrior {1}{G} Flying" says.</summary>
    static CardDefinition Body(string name, string what)
    {
        var words = what.Split(' ');
        var size = words[0].Split('/');
        return Creature(name, int.Parse(size[0]), int.Parse(size[1]), cost: words.Length > 2 ? words[2] : "{1}{G}") with { Subtypes = [.. (words.Length > 1 ? words[1] : "Bear").Split(',')], Keywords = [.. words.Skip(3)] };
    }

    static ObjectId Mine(Game game, string what = "2/2", string name = "Mine", Zone zone = Zone.Battlefield) => Put(game, Body(name, what), P0, zone);

    static ObjectId Foe(Game game, string what = "2/2", string name = "Foe", Zone zone = Zone.Battlefield) => Put(game, Body(name, what), P1, zone);

    static CardDefinition Plain(string name, string cost, string type, string subtype = null) => Thing(name, cost, type.Split(' ')) with { Power = null, Toughness = null, Subtypes = subtype is null ? [] : [subtype] };

    static CardDefinition Relic(string name = "Relic", string cost = "{2}") => Plain(name, cost, "Artifact");

    static CardDefinition Charm(string name = "Charm", string cost = "{1}{W}") => Plain(name, cost, "Enchantment");

    static CardDefinition Gear(string name = "Gear") => Plain(name, "{1}", "Artifact", "Equipment");

    static CardDefinition Token(CardDefinition card) => card with { IsToken = true };

    static void Arrives(Game game, CardDefinition card, PlayerId? whose = null)
    {
        Put(game, card, whose ?? P0);
        Settle(game);
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string NameOf(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => string.Join(" ", new[] { Looks(game, x.Id) }.Concat(Now(game, x.Id).Keywords.Order()))));

    static void Draws(Game game, PlayerId who, int count = 1)
    {
        game.Draw(who, count);
        Settle(game);
    }

    static void Gives(Game game, ObjectId id, PlayerId by)
    {
        game.Sacrifice(by, id);
        Settle(game);
    }

    static void Moves(Game game, ObjectId id, Zone to)
    {
        game.MoveToZone(id, to);
        Settle(game);
    }

    static bool For(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == way);
    }

    /// <summary>Casts the card from where it is for just this mana, in this way.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == way), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game); else game.CheckStateAndTriggers();
        return card;
    }

    static ObjectId Cycle(Game game, string name, string mana)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Pay(game, card, mana);
        Assert.Equal(Zone.Graveyard, In(game, card));
        return card;
    }

    static void Equip(Game game, ObjectId equipment, string mana, ObjectId to)
    {
        Pay(game, equipment, mana, "equip");
        Assert.Equal(to, game.State.Object(equipment).AttachedTo);
    }

    /// <summary>The next turn from its untap step, with its upkeep and draw.</summary>
    static void Turn(Game game, PlayerId whose, Step upTo = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        foreach (var step in new[] { Step.Untap, Step.Upkeep, Step.Draw, Step.Main1 }.Where(x => x <= upTo))
            Combat(game, step, []);
    }

    /// <summary>Casts a card face down for {3} and turns it up for its morph cost.</summary>
    static ObjectId Unmask(Game game, string name, string mana, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        var card = As(game, Put(game, name, who, Zone.Hand), "{3}", FaceDown, who);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TurnFaceUp>().Single(x => x.Permanent == card), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game); else game.CheckStateAndTriggers();
        return card;
    }

    /// <summary>Answers as it is told to at the time.</summary>
    sealed class Mood(IDecisionMaker by) : IDecisionMaker
    {
        public IDecisionMaker By { get; set; } = by;

        public DecisionResponse Decide(GameState state, Decision decision) => By.Decide(state, decision);
    }

    // ---- Destroy ----

    [Theory]
    [InlineData("Kavu Titan", null, 1)]
    [InlineData("Quag Vampires", null, 3)]
    [InlineData("Kavu Titan", "kicker", 0)]
    [InlineData("Kavu Titan", "damage", 0)]
    public void Rumbling_Aftershocks_deals_damage_for_each_kick(string card, string no, int dealt)
    {
        var game = Start(new Do("P1", no));
        Play(game, "Rumbling Aftershocks", "{4}{R}");
        var spell = Cast(game, card, settle: false);
        game.CheckStateAndTriggers();
        if (dealt > 0)
            ResolveTop(game);
        Assert.Equal((20 - dealt, Zone.Stack), (Life(game, P1), In(game, spell)));
        Settle(game);
        Assert.Equal($"20:{20 - dealt}", Lives(game));
        Next(game, P1);
        Cast(game, "Kavu Titan", P1);
        Assert.Equal($"20:{20 - dealt}", Lives(game));
    }

    [Theory]
    [InlineData(1, true, 1)]
    [InlineData(2, true, 1)]
    [InlineData(0, true, 0)]
    [InlineData(1, false, 0)]
    public void Rust_Scarab_destroys_one_thing_of_the_defending_player_when_blocked(int blockers, bool yes, int destroyed)
    {
        var game = Start(new Do("Mine|Foe|Relic|Charm", yes: yes));
        var scarab = Play(game, "Rust Scarab", "{4}{G}");
        var mine = Put(game, Relic("Mine"), P0);
        ObjectId[] theirs = [Put(game, Relic(), P1), Put(game, Charm(), P1)], foes = [Foe(game), Foe(game)];
        Fight(game, [scarab], [.. foes.Take(blockers).Select(x => (x, scarab))]);
        Assert.Equal((destroyed, Zone.Battlefield, blockers == 0 ? 16 : 20), (theirs.Count(x => In(game, x) == Zone.Graveyard), In(game, mine), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, false, Zone.Battlefield)]
    [InlineData(true, true, Zone.Battlefield)]
    public void Hammer_of_Ruin_destroys_an_equipment_of_the_player_hurt(bool yes, bool blocked, Zone after)
    {
        var game = Start(new Do("Hammer of Ruin|My Gear|Relic|Gear|Mine", yes: yes));
        var hammer = Play(game, "Hammer of Ruin", "{2}");
        var (bearer, relic, gear, foe) = (Mine(game), Put(game, Relic(), P1), Put(game, Gear(), P1), Foe(game));
        Put(game, Gear("My Gear"), P0);
        Equip(game, hammer, "{2}", bearer);
        Assert.Equal("4/2", PT(game, bearer));
        Fight(game, [bearer], blocked ? [(foe, bearer)] : []);
        Assert.Equal((after, Zone.Battlefield, 1, 1, blocked ? 20 : 16), (In(game, gear), In(game, relic), On(game, "My Gear"), On(game, "Hammer of Ruin"), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Caustic_Wasps_destroy_an_artifact_of_the_player_hurt(bool yes, Zone after)
    {
        var game = Start(new Do("My Relic|Charm|Relic", yes: yes));
        var wasps = Play(game, "Caustic Wasps", "{2}{G}");
        var (relic, mine, charm, foe) = (Put(game, Relic(), P1), Put(game, Relic("My Relic"), P0), Put(game, Charm(), P1), Foe(game));
        Hit(game, wasps, P1, 1, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, relic));
        Fight(game, [wasps], (foe, wasps));
        Assert.Equal((18, after, Zone.Battlefield, Zone.Battlefield), (Life(game, P1), In(game, relic), In(game, mine), In(game, charm)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Mockery_of_Nature_destroys_as_it_is_cast(bool emerge, bool yes)
    {
        var game = Start(new Do("Host|Charm|Relic", yes: yes));
        var (host, charm) = (Mine(game, "3/3 Bear {2}{G}", "Host"), Put(game, Charm(), P1));
        var it = emerge ? As(game, Put(game, "Mockery of Nature", P0, Zone.Hand), "{4}{G}", Emerge, settle: false) : Play(game, "Mockery of Nature", "{9}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, yes ? Zone.Graveyard : Zone.Battlefield, emerge ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, charm), In(game, host)));
        Settle(game);
        Assert.Equal((Zone.Battlefield, "6/5"), (In(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("mine", true, 1)]
    [InlineData("mine", false, 0)]
    [InlineData("theirs", true, 0)]
    public void Aura_Shards_destroy_for_each_creature_you_bring(string whose, bool yes, int destroyed)
    {
        var game = Start(new Do("Foe|Charm|Relic", yes: yes));
        Play(game, "Aura Shards", "{1}{G}{W}");
        ObjectId[] theirs = [Put(game, Charm(), P1), Put(game, Relic(), P1)];
        Arrives(game, Relic("Other"));
        Arrives(game, Bear, whose == "mine" ? P0 : P1);
        Assert.Equal((destroyed, 1), (theirs.Count(x => In(game, x) == Zone.Graveyard), On(game, "Aura Shards")));
    }

    [Theory]
    [InlineData("2/2 Cat", true, true, 2)]
    [InlineData("2/2 Bear", true, true, 1)]
    [InlineData("2/2 Cat", false, true, 1)]
    [InlineData("2/2 Cat", true, false, 0)]
    public void Qasali_Slingers_destroy_for_themselves_and_for_other_Cats(string other, bool mine, bool yes, int destroyed)
    {
        var game = Start(new Do("Foe|Charm|Relic", yes: yes));
        ObjectId[] theirs = [Put(game, Charm(), P1), Put(game, Relic(), P1)];
        var it = Play(game, "Qasali Slingers", "{4}{G}");
        Assert.True(Has(game, it, "Reach"));
        Assert.Equal(yes ? 1 : 0, theirs.Count(x => In(game, x) == Zone.Graveyard));
        Arrives(game, Body("Other", other), mine ? P0 : P1);
        Assert.Equal(destroyed, theirs.Count(x => In(game, x) == Zone.Graveyard));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Kindly_Stranger_turns_Demon_Possessed_Witch_and_destroys(bool yes, Zone after)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Kindly Stranger // Demon-Possessed Witch", "{2}{B}");
        var foe = Foe(game, "5/5");
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Plain("Robot", "{2}", "Artifact Creature"), P0, Zone.Graveyard);
        Put(game, Plain("Trick", "{2}", "Instant"), P0, Zone.Graveyard);
        Assert.False(Offered(game, it, "{2}{B}"));
        Put(game, Plain("Ruse", "{2}", "Sorcery"), P1, Zone.Graveyard);
        Assert.False(Offered(game, it, "{2}{B}"));
        Put(game, "Forest", P0, Zone.Graveyard);
        Pay(game, it, "{2}{B}");
        Assert.Equal(("4/3", true, after), (PT(game, it), Now(game, it).Subtypes.Contains("Shaman"), In(game, foe)));
        Assert.False(Offered(game, it, "{2}{B}"));
    }

    [Theory]
    [InlineData("Serpent Assassin", "{3}{B}{B}", "2/2 Bear {1}{B}", "2/2 Bear {1}{G}", "")]
    [InlineData("Bala Ged Scorpion", "{3}{B}", "2/1", "1/4", "")]
    [InlineData("Fleshpulper Giant", "{5}{R}{R}", "1/3", "4/2", "")]
    [InlineData("Stingerfling Spider", "{4}{G}", "2/2 Bear {1}{G} Reach", "2/2 Bear {1}{G} Flying", "Reach")]
    public void Serpent_Assassin_Bala_Ged_Scorpion_Fleshpulper_Giant_and_Stingerfling_Spider_destroy_what_they_may_as_they_enter(string name, string mana, string bad, string good, string keyword)
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do("Bad|Good", yes: yes));
            var (one, other) = (Foe(game, bad, "Bad"), Foe(game, good, "Good"));
            var it = Play(game, name, mana);
            Assert.Equal((Zone.Battlefield, yes ? Zone.Graveyard : Zone.Battlefield), (In(game, one), In(game, other)));
            Assert.True(keyword == "" || Has(game, it, keyword));
            Assert.Equal(Zone.Battlefield, In(game, it));
        }
    }

    [Fact]
    public void Fleshpulper_Giant_spares_a_target_that_has_grown_meanwhile()
    {
        var game = Start(new Do("Good"), new Do("Good"));
        var foe = Foe(game, "2/2", "Good");
        Put(game, "Fleshpulper Giant");
        game.CheckStateAndTriggers();
        Cast(game, "Giant Growth", P1, settle: false);
        ResolveTop(game);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "5/5"), (In(game, foe), PT(game, foe)));
    }

    [Theory]
    [InlineData(1, true, 1)]
    [InlineData(2, true, 1)]
    [InlineData(1, false, 0)]
    public void High_Priest_of_Penance_destroys_a_nonland_permanent_when_dealt_damage(int blockers, bool yes, int destroyed)
    {
        var game = Start(new Do("Plains|Relic", yes: yes));
        var priest = Play(game, "High Priest of Penance", "{W}{B}");
        Put(game, "Plains", P1);
        ObjectId[] relics = [Put(game, Relic(), P1), Put(game, Relic(), P1)], foes = [Foe(game, "1/5"), Foe(game, "1/5")];
        Fight(game, [priest], [.. foes.Take(blockers).Select(x => (x, priest))]);
        Assert.Equal((Zone.Graveyard, destroyed, 1), (In(game, priest), relics.Count(x => In(game, x) == Zone.Graveyard), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("Creature", "Spirit", true, 1)]
    [InlineData("Instant", "Arcane", true, 1)]
    [InlineData("Creature", "Bear", true, 0)]
    [InlineData("Instant", "Arcane", false, 0)]
    public void Ore_Gorger_destroys_a_nonbasic_land_for_a_Spirit_or_Arcane_spell(string type, string subtype, bool yes, int destroyed)
    {
        var game = Start(new Do("Plains|Evolving Wilds", yes: yes));
        Play(game, "Ore Gorger", "{3}{R}{R}");
        Put(game, "Plains", P1);
        Put(game, "Evolving Wilds", P1);
        var spell = Cast(game, Plain("Spell", "{1}", type, subtype) with { Power = 1, Toughness = 1 }, settle: false);
        game.CheckStateAndTriggers();
        if (destroyed > 0)
            ResolveTop(game);
        Assert.Equal((1, 1 - destroyed, Zone.Stack), (On(game, "Plains", P1), On(game, "Evolving Wilds", P1), In(game, spell)));
        Settle(game);
        Cast(game, Plain("Theirs", "{1}", "Instant", "Arcane"), P1);
        Assert.Equal((1, 1 - destroyed), (On(game, "Plains", P1), On(game, "Evolving Wilds", P1)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Noxious_Dragon_dying_destroys_a_creature_of_mana_value_three_or_less(bool yes, Zone after)
    {
        var game = Start(new Do("Big|Small", yes: yes));
        var dragon = Play(game, "Noxious Dragon", "{4}{B}{B}");
        var (big, small) = (Foe(game, "1/1 Bear {3}{G}", "Big"), Foe(game, "9/9 Bear {2}{G}", "Small"));
        Assert.True(Has(game, dragon, "Flying"));
        Dies(game, dragon);
        Assert.Equal((Zone.Battlefield, after), (In(game, big), In(game, small)));
    }

    // ---- Discard ----

    [Fact]
    public void Nath_of_the_Gilt_Leaf_has_the_opponent_discard_at_random_and_makes_Elves_of_their_discards()
    {
        const string elf = "1/1 Green Creature Elf Warrior";
        var theirs = new Asked(new Do(yes: false));
        var game = Start(new Do("P1"), theirs);
        Play(game, "Nath of the Gilt-Leaf", "{3}{B}{G}");
        for (var i = 0; i < 4; i++) Foe(game, zone: Zone.Hand);
        Mine(game, zone: Zone.Hand);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("1:4", ""), (Hands(game), Made(game)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("1:3", elf), (Hands(game), Made(game)));
        Assert.DoesNotContain(theirs.Prompts, x => x.Contains("discard", StringComparison.OrdinalIgnoreCase));
        Begin(game, Step.Main1);
        Cast(game, "Mind Rot");
        Assert.Equal(("1:1", $"{elf}; {elf}; {elf}"), (Hands(game), Made(game)));
        game.Discard(P0, game.P0().Hand[0]);
        Settle(game);
        Assert.Equal(("0:1", 3, 0), (Hands(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("discard", 1, 0)]
    [InlineData("create", 0, 0)]
    public void Nath_of_the_Gilt_Leaf_may_leave_either_undone(string no, int hand, int made)
    {
        var game = Start(new Do("P1", no));
        Put(game, "Nath of the Gilt-Leaf");
        Foe(game, zone: Zone.Hand);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((hand, made), (Hand(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Hand)]
    public void Brutal_Nightstalker_has_the_opponent_discard_what_they_choose(bool yes, Zone after)
    {
        var game = Start(new Do(yes: yes), new Do("Junk", yes: !yes));
        var (gem, junk) = (Foe(game, name: "Gem", zone: Zone.Hand), Foe(game, name: "Junk", zone: Zone.Hand));
        Play(game, "Brutal Nightstalker", "{3}{B}{B}");
        Assert.Equal((Zone.Hand, after), (In(game, gem), In(game, junk)));
    }

    [Theory]
    [InlineData(true, "P1", true, "1:0")]
    [InlineData(true, "P0", true, "0:1")]
    [InlineData(false, "P1", true, "1:1")]
    [InlineData(true, "P1", false, "1:1")]
    public void Hollowsage_has_a_player_discard_when_it_untaps(bool tapped, string who, bool yes, string hands)
    {
        var game = Start(new Do(who, yes: yes));
        var it = Play(game, "Hollowsage", "{3}{B}");
        Mine(game, zone: Zone.Hand);
        Foe(game, zone: Zone.Hand);
        if (tapped) game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal("1:1", Hands(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((hands, false), (Hands(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData("{1}{U}", true, true, 2, 0)]
    [InlineData("{1}{B}", true, true, 0, 1)]
    [InlineData("{U}{B}", true, true, 1, 1)]
    [InlineData("{1}{G}", true, true, 1, 0)]
    [InlineData("{U}{B}", false, true, 1, 0)]
    [InlineData("{U}{B}", true, false, 1, 0)]
    public void Dire_Undercurrents_draw_for_blue_and_discard_for_black(string cost, bool mine, bool yes, int hand, int buried)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Dire Undercurrents", "{3}{U}{B}");
        Foe(game, zone: Zone.Hand);
        Arrives(game, Creature("Guest", cost: cost), mine ? P0 : P1);
        Assert.Equal((0, hand, buried), (Hand(game), Hand(game, P1), Buried(game, P1)));
    }

    [Theory]
    [InlineData("A|B", true, false, "2,3")]
    [InlineData("A", true, false, "5,0")]
    [InlineData("A|B", true, true, "2,0")]
    [InlineData("A|B", false, false, "0,0")]
    public void Jugan_dying_distributes_five_counters(string wants, bool yes, bool gone, string counters)
    {
        var game = Start(new Do(wants, number: 2, yes: yes));
        var jugan = Play(game, "Jugan, the Rising Star", "{3}{G}{G}{G}");
        var (a, b) = (Mine(game, name: "A"), Foe(game, name: "B"));
        Assert.True(Has(game, jugan, "Flying"));
        game.MoveToZone(jugan, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(b, Zone.Hand);
        Settle(game);
        Assert.Equal(counters, $"{Counters(game, a)},{Counters(game, b)}");
    }

    // ---- Draw ----

    [Theory]
    [InlineData(0, true, 0)]
    [InlineData(1, true, 2)]
    [InlineData(2, true, 4)]
    [InlineData(2, false, 0)]
    public void Infiltration_Lens_draws_two_for_each_blocker(int blockers, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var bearer = Mine(game, "2/9");
        Equip(game, Play(game, "Infiltration Lens", "{1}"), "{1}", bearer);
        ObjectId[] foes = [Foe(game), Foe(game)];
        Fight(game, [bearer], [.. foes.Take(blockers).Select(x => (x, bearer))]);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Consecrated_Sphinx_draws_two_for_each_card_an_opponent_draws(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Consecrated Sphinx", "{4}{U}{U}");
        Draws(game, P1, 2);
        Assert.Equal((true, $"{drawn}:2"), (Has(game, it, "Flying"), Hands(game)));
        Draws(game, P0);
        Assert.Equal($"{drawn + 1}:2", Hands(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Psychic_Possession_trades_your_draw_step_for_their_draws(bool yes, int each)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Psychic Possession", "{2}{U}{U}");
        Draws(game, P1, 2);
        Assert.Equal($"{2 * each}:2", Hands(game));
        Turn(game, P1);
        Assert.Equal($"{3 * each}:3", Hands(game));
        Turn(game, P0);
        Assert.Equal($"{3 * each}:3", Hands(game));
        Draws(game, P0);
        Assert.Equal($"{3 * each + 1}:3", Hands(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Dragon_Appeasement_trades_your_draw_step_for_sacrifices(bool yes, int each)
    {
        var game = Start(new Do("Mine", yes: yes));
        Play(game, "Dragon Appeasement", "{3}{B}{R}{G}");
        var feeder = Put(game, "Carrion Feeder");
        Mine(game);
        Pay(game, feeder);
        Assert.Equal((1, each), (Counters(game, feeder), Hand(game)));
        Gives(game, Put(game, Relic(), P0), P0);
        Gives(game, Foe(game), P1);
        Dies(game, Mine(game));
        Assert.Equal(each, Hand(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal($"{each}:1", Hands(game));
    }

    [Theory]
    [InlineData("Giant Growth", false, true, 1)]
    [InlineData("Prodigal Sorcerer", false, true, 1)]
    [InlineData("Giant Growth", true, true, 0)]
    [InlineData("Giant Growth", false, false, 0)]
    public void Tenured_Concocter_draws_when_an_opponent_aims_at_it(string what, bool mine, bool yes, int drawn)
    {
        var game = Start(new Do("Tenured Concocter", yes: yes), new Do("Tenured Concocter"));
        var it = Play(game, "Tenured Concocter", "{4}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        if (what == "Giant Growth") Cast(game, what, mine ? P0 : P1);
        else Use(game, Put(game, what, P1), by: P1);
        Assert.Equal((drawn, what == "Giant Growth" ? "7/8" : "4/5"), (Hand(game), PT(game, it)));
    }

    [Fact]
    public void Tenured_Concocter_is_stronger_while_you_have_gained_life_this_turn()
    {
        var game = Start(new Do("P0"), new Do("P1"));
        var it = Enter(game, "Tenured Concocter");
        Cast(game, "Healing Salve", P1);
        Assert.Equal(("20:23", "4/5"), (Lives(game), PT(game, it)));
        Cast(game, "Healing Salve");
        Assert.Equal(("23:23", "6/5"), (Lives(game), PT(game, it)));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, it));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Isperia_draws_for_each_creature_that_attacks_you(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Isperia, Supreme Judge", "{2}{W}{W}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it, Mine(game)]);
        Assert.Equal("0:0", Hands(game));
        Next(game, P1);
        Fight(game, [Foe(game), Foe(game)]);
        Assert.Equal(($"{drawn}:0", "16:12"), (Hands(game), Lives(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Isperia_draws_for_an_attack_on_your_planeswalker_alone(bool mine, int drawn)
    {
        var game = Start();
        Enter(game, "Isperia, Supreme Judge");
        var walker = Put(game, Plain("Walker", "{3}", "Planeswalker"), mine ? P0 : P1);
        game.Emit(new CountersChanged(walker, "Loyalty", 5));
        var attacker = mine ? Foe(game) : Mine(game);
        game.Emit(new TurnBegan(2, mine ? P1 : P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, mine ? P1 : P0));
        game.Emit(new AttackersDeclared(mine ? P1 : P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(walker))));
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Flying", true, 2, 3)]
    [InlineData("Reach", true, 1, 1)]
    [InlineData("Flying", false, 0, 0)]
    public void Windreader_Sphinx_draws_for_every_flier_that_attacks(string keyword, bool yes, int first, int second)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Windreader Sphinx", "{5}{U}{U}");
        Fight(game, [it, Mine(game, "2/2 Bird {1}{U} " + keyword)]);
        Assert.Equal((true, first), (Has(game, it, "Flying"), Hand(game)));
        Next(game, P1);
        Fight(game, [Foe(game, "2/2 Bird {1}{U} " + keyword)]);
        Assert.Equal($"{second}:0", Hands(game));
    }

    [Theory]
    [InlineData(0, true, 0)]
    [InlineData(1, true, 1)]
    [InlineData(2, true, 1)]
    [InlineData(1, false, 0)]
    public void Chambered_Nautilus_draws_once_when_blocked(int blockers, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Chambered Nautilus", "{2}{U}");
        ObjectId[] foes = [Foe(game), Foe(game)];
        Fight(game, [it], [.. foes.Take(blockers).Select(x => (x, it))]);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Fallowsage_draws_when_it_becomes_tapped(bool yes, int drawn)
    {
        var game = Start(new Do("Fallowsage", yes: yes));
        var it = Play(game, "Fallowsage", "{3}{U}");
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal((true, drawn), (Tapped(game, it), Hand(game)));
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal(drawn, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((false, drawn), (Tapped(game, it), Hand(game)));
        Fight(game, [it]);
        Assert.Equal((18, 2 * drawn), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Psychic_Membrane_draws_when_it_blocks(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Psychic Membrane", "{2}{U}");
        Fight(game, [it]);
        Assert.Equal("20:20", Lives(game));
        Next(game, P1);
        var foe = Foe(game);
        Fight(game, [foe]);
        Assert.Equal((18, 0), (Life(game), Hand(game)));
        Next(game, P1);
        game.Emit(new Untapped(foe));
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, drawn), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Bident_of_Thassa_draws_for_each_creature_that_hits_a_player(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Bident of Thassa", "{2}{U}{U}");
        var (stopped, foe) = (Mine(game), Foe(game));
        Fight(game, [Mine(game), Mine(game), stopped], (foe, stopped));
        Assert.Equal((16, $"{drawn}:0"), (Life(game, P1), Hands(game)));
        Next(game, P1);
        Fight(game, [Foe(game)]);
        Assert.Equal((18, $"{drawn}:0"), (Life(game), Hands(game)));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Bident_of_Thassa_makes_their_creatures_attack(bool used, int life)
    {
        var game = Start();
        var it = Enter(game, "Bident of Thassa");
        Foe(game);
        Next(game, P1);
        if (used) Pay(game, it, "{1}{U}{T}");
        Fight(game, []);
        Assert.Equal(life, Life(game));
        Next(game, P0);
        Mine(game);
        Fight(game, []);
        Assert.Equal(20, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Bred_for_the_Hunt_draws_for_creatures_with_a_counter(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Bred for the Hunt", "{1}{G}{U}");
        var grown = Mine(game);
        Count(game, grown, "+1/+1", 2);
        Hit(game, grown, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [grown, Mine(game)]);
        Assert.Equal((13, drawn), (Life(game, P1), Hand(game)));
        Next(game, P1);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Fight(game, [foe]);
        Assert.Equal((17, drawn), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("{1}{G}", true, 18, 1)]
    [InlineData("{1}{B}", true, 20, 0)]
    [InlineData("{1}{G}", false, 18, 0)]
    public void Mask_of_Riddles_gives_fear_and_draws(string blocker, bool yes, int life, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var (bearer, foe) = (Mine(game), Foe(game, "2/2 Bear " + blocker));
        Equip(game, Play(game, "Mask of Riddles", "{U}{B}"), "{2}", bearer);
        Hit(game, bearer, P1, 0);
        Fight(game, [bearer], (foe, bearer));
        Assert.Equal((life, drawn), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Mine", "{1}{G}", true, "20:18", 1)]
    [InlineData("Mine", "{1}{B}", true, "20:20", 0)]
    [InlineData("Mine", "{1}{G}", false, "20:18", 0)]
    [InlineData("Foe", "{1}{G}", true, "18:20", 0)]
    public void Sleepers_Robe_gives_fear_and_draws_for_damage_to_an_opponent(string on, string blocker, bool yes, string lives, int drawn)
    {
        var game = Start(new Do(on, yes: yes));
        var (mine, foe) = (Mine(game), Foe(game, "2/2 Bear " + blocker));
        Play(game, "Sleeper's Robe", "{U}{B}");
        var (bearer, other) = on == "Mine" ? (mine, foe) : (foe, mine);
        Assert.True(Has(game, bearer, "Fear"));
        if (on == "Foe") Next(game, P1);
        Fight(game, [bearer], (other, bearer));
        Assert.Equal((lives, $"{drawn}:0"), (Lives(game), Hands(game)));
    }

    [Theory]
    [InlineData("P1", true, "20:19", 0, 1)]
    [InlineData("P0", true, "19:20", 0, 1)]
    [InlineData("Foe", true, "20:20", 1, 0)]
    [InlineData("P1", false, "20:19", 0, 0)]
    public void Niv_Mizzet_Dracogenius_draws_for_damage_to_a_player(string target, bool yes, string lives, int damage, int drawn)
    {
        var game = Start(new Do(target, yes: yes));
        var it = Play(game, "Niv-Mizzet, Dracogenius", "{2}{U}{U}{R}{R}");
        var foe = Foe(game);
        Pay(game, it, "{U}{R}");
        Assert.Equal((true, lives, damage, drawn), (Has(game, it, "Flying"), Lives(game), Damage(game, foe), Hand(game)));
        Fight(game, [it], (foe, it));
        Assert.Equal(yes ? drawn + 1 : 0, Hand(game));
    }

    [Theory]
    [InlineData("Mine", true, false, true, 1)]
    [InlineData("Mine", true, true, true, 1)]
    [InlineData("Mine", false, false, true, 0)]
    [InlineData("Foe", false, true, true, 0)]
    [InlineData("Foe", true, false, true, 1)]
    [InlineData("Mine", true, true, false, 0)]
    public void Curiosity_draws_for_any_damage_to_your_opponent(string on, bool toThem, bool combat, bool yes, int drawn)
    {
        var game = Start(new Do(on, yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Curiosity", "{U}");
        Hit(game, on == "Mine" ? mine : foe, toThem ? P1 : P0, 3, combat);
        Assert.Equal((toThem ? "20:17" : "17:20", $"{drawn}:0"), (Lives(game), Hands(game)));
        Hit(game, on == "Mine" ? foe : mine, P1, 3);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Flying", true, 19, 1)]
    [InlineData("Horsemanship", true, 20, 0)]
    [InlineData("Flying", false, 19, 0)]
    public void Lu_Xun_rides_past_blockers_and_draws(string keyword, bool yes, int life, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Lu Xun, Scholar General", "{2}{U}{U}");
        var foe = Foe(game, "1/5 Bear {1}{G} " + keyword);
        Fight(game, [it], (foe, it));
        Assert.Equal((life, drawn), (Life(game, P1), Hand(game)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(yes ? drawn + 1 : 0, Hand(game));
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal(yes ? drawn + 1 : 0, Hand(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Harvester_of_Souls_draws_for_other_nontoken_creatures_that_die(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Harvester of Souls", "{4}{B}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal($"{2 * each}:0", Hands(game));
        Dies(game, Put(game, Token(Bear), P0));
        Dies(game, Put(game, Relic(), P0));
        Moves(game, Mine(game), Zone.Exile);
        Dies(game, it);
        Assert.Equal($"{2 * each}:0", Hands(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Rot_Wolf_infects_and_draws_for_what_it_has_bitten(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Rot Wolf", "{2}{G}");
        var (small, big) = (Foe(game), Foe(game, "1/5"));
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal((2, 20), (game.P1().Poison, Life(game, P1)));
        Fight(game, [it], (small, it));
        Assert.Equal((Zone.Graveyard, drawn), (In(game, small), Hand(game)));
        Dies(game, Foe(game));
        Assert.Equal(drawn, Hand(game));
        Hit(game, Enter(game, "Rot Wolf"), big, 1);
        Assert.Equal((1, "0/4"), (Counters(game, big, "-1/-1"), PT(game, big)));
        Next(game, P1);
        Dies(game, big);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Elf", true, 2, 2)]
    [InlineData("Elf", false, 0, 0)]
    [InlineData("Human", true, 0, 1)]
    public void Species_Specialist_draws_for_the_dead_of_the_chosen_type(string type, bool yes, int drawn, int withItself)
    {
        var game = Start(new Do(says: type, yes: yes));
        Mine(game, "2/2 Elf", "Reminder");
        var it = Play(game, "Species Specialist", "{2}{B}{B}");
        Dies(game, Mine(game, "2/2 Elf,Warrior"));
        Dies(game, Foe(game, "2/2 Elf"));
        Dies(game, Foe(game, "2/2 Bear"));
        Assert.Equal(drawn, Hand(game));
        Dies(game, it);
        Assert.Equal(withItself, Hand(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Aven_Fisher_draws_when_it_dies(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Aven Fisher", "{3}{U}");
        var (it, other) = (game.Find("Aven Fisher").Id, Enter(game, "Aven Fisher"));
        Assert.True(Has(game, it, "Flying"));
        Moves(game, other, Zone.Exile);
        Assert.Equal(0, Hand(game));
        Dies(game, it);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Beck_draws_for_every_creature_that_enters_this_turn(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        Arrives(game, Bear);
        Play(game, "Beck // Call", "{G}{U}");
        Arrives(game, Bear);
        Arrives(game, Bear, P1);
        Arrives(game, Relic());
        Assert.Equal($"{2 * each}:0", Hands(game));
        Next(game, P1);
        Arrives(game, Bear);
        Assert.Equal($"{2 * each}:0", Hands(game));
    }

    [Fact]
    public void Beck_and_Call_fused_draw_for_the_four_Birds()
    {
        const string bird = "1/1 White Creature Bird Flying";
        var game = Start();
        As(game, Put(game, "Beck // Call", P0, Zone.Hand), "{4}{W}{U}", Game.BackFaceCast);
        Assert.Equal((0, $"{bird}; {bird}; {bird}; {bird}"), (Hand(game), Made(game)));
        As(game, Put(game, "Beck // Call", P0, Zone.Hand), "{4}{W}{U}{G}{U}", Game.FusedCast);
        Assert.Equal((4, 8), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Mister_Fantastic_draws_once_for_tokens_that_enter_together(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Mister Fantastic, Reed Richards", "{3}{U}");
        Assert.True(Has(game, it, "Reach"));
        Cast(game, "Raise the Alarm");
        Assert.Equal((2, each), (Tokens(game).Count, Hand(game)));
        Arrives(game, Bear);
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal($"{each}:0", Hands(game));
        Arrives(game, Token(Relic()));
        Assert.Equal($"{2 * each}:0", Hands(game));
    }

    [Theory]
    [InlineData("Soul of the Harvest", "{4}{G}{G}", "6/6 Trample", "1/1", "token 9/9", true)]
    [InlineData("Soul of the Harvest", "{4}{G}{G}", "6/6 Trample", "1/1", "P1 1/1", true)]
    [InlineData("Soul of the Harvest", "{4}{G}{G}", "6/6 Trample", "1/1", "relic", false)]
    [InlineData("Garruk's Packleader", "{4}{G}", "4/4", "3/1", "2/5", true)]
    [InlineData("Garruk's Packleader", "{4}{G}", "4/4", "token 3/3", "P1 3/3", false)]
    [InlineData("Temur Ascendancy", "{G}{U}{R}", "", "4/1", "3/5", true)]
    [InlineData("Temur Ascendancy", "{G}{U}{R}", "", "4/4", "P1 4/4", false)]
    [InlineData("Wirewood Savage", "{2}{G}", "2/2", "2/2 Beast", "2/2 Bear", true)]
    [InlineData("Wirewood Savage", "{2}{G}", "2/2", "P1 2/2 Beast", "relic", true)]
    [InlineData("Wirewood Savage", "{2}{G}", "2/2", "token 2/2 Beast", "token 2/2 Bear", false)]
    public void Soul_of_the_Harvest_Garruks_Packleader_Temur_Ascendancy_and_Wirewood_Savage_draw_for_what_enters(string name, string mana, string looks, string good, string bad, bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, name, mana);
        Assert.Equal(looks.Split(' ')[0], looks == "" ? "" : PT(game, it));
        Assert.Equal(looks.Contains("Trample"), Has(game, it, "Trample"));
        Enters(bad);
        Assert.Equal("0:0", Hands(game));
        Enters(good);
        Assert.Equal(yes ? "1:0" : "0:0", Hands(game));

        void Enters(string what)
        {
            var card = what == "relic" ? Relic() : Body("Guest", what[(what[0] is 't' or 'P' ? what.IndexOf(' ') + 1 : 0)..]);
            Arrives(game, what[0] == 't' ? Token(card) : card, what[0] == 'P' ? P1 : P0);
        }
    }

    [Fact]
    public void Temur_Ascendancy_gives_your_creatures_haste()
    {
        var game = Start();
        Enter(game, "Temur Ascendancy");
        Assert.Equal((true, false), (Has(game, Mine(game), "Haste"), Has(game, Foe(game), "Haste")));
    }

    [Theory]
    [InlineData("theirs", "graveyard", true, 1)]
    [InlineData("their token", "graveyard", true, 1)]
    [InlineData("theirs under my control", "graveyard", true, 1)]
    [InlineData("mine under their control", "graveyard", true, 0)]
    [InlineData("mine", "graveyard", true, 0)]
    [InlineData("theirs", "exile", true, 0)]
    [InlineData("their charm", "graveyard", true, 0)]
    [InlineData("theirs", "graveyard", false, 0)]
    public void Viridian_Revel_draws_for_artifacts_put_into_their_graveyard(string what, string to, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Viridian Revel", "{1}{G}{G}");
        var card = what.Contains("charm") ? Charm() : what.Contains("token") ? Token(Relic()) : Relic();
        var id = Put(game, card, what.StartsWith("their") ? P1 : P0);
        if (what.Contains("under")) game.Emit(new ControlChanged(id, what.StartsWith("theirs") ? P0 : P1));
        game.Discard(P1, Put(game, Relic(), P1, Zone.Hand));
        Settle(game);
        Assert.Equal(0, Hand(game));
        Moves(game, id, to == "exile" ? Zone.Exile : Zone.Graveyard);
        Assert.Equal($"{drawn}:0", Hands(game));
    }

    [Theory]
    [InlineData("Kithkin", true, true, true, 1)]
    [InlineData("Elf,Kithkin", true, true, true, 1)]
    [InlineData("Bear", true, true, true, 0)]
    [InlineData("Elf", false, true, true, 0)]
    [InlineData("Elf", true, false, true, 0)]
    [InlineData("Elf", true, true, false, 0)]
    public void Kithkin_Mourncaller_draws_for_your_attacking_Kithkin_and_Elves_that_die(string type, bool attacks, bool mine, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Kithkin Mourncaller", "{2}{G}");
        if (!mine) Next(game, P1);
        var (attacker, blocker) = (Put(game, Body("Attacker", $"2/2 {type}"), mine ? P0 : P1), Put(game, Body("Blocker", "3/3"), mine ? P1 : P0));
        if (attacks) Fight(game, [attacker], (blocker, attacker)); else Dies(game, attacker);
        Assert.Equal((Zone.Graveyard, $"{drawn}:0"), (In(game, attacker), Hands(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Aphetto_Runecaster_draws_when_anything_is_turned_face_up(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Aphetto Runecaster", "{3}{U}");
        Unmask(game, "Battering Craghorn", "{1}{R}{R}");
        Assert.Equal($"{each}:0", Hands(game));
        Next(game, P1);
        Unmask(game, "Battering Craghorn", "{1}{R}{R}", P1);
        Assert.Equal($"{2 * each}:0", Hands(game));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Bringer_of_the_Blue_Dawn_draws_two_in_your_upkeep(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Bringer of the Blue Dawn", "{7}{U}{U}");
        var other = Put(game, "Bringer of the Blue Dawn", P0, Zone.Hand);
        foreach (var less in new[] { "{1}{U}{B}{R}{G}", "{W}{U}{B}{R}", "{U}{U}{B}{R}{G}" })
        {
            Pool(game, less);
            Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
        }
        Pool(game, "{W}{U}{B}{R}{G}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == other), P0);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield, "5/5", true), (game.P0().Pool.Total, In(game, other), PT(game, other), Has(game, other, "Trample")));
        Moves(game, other, Zone.Exile);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("0:0", Hands(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal($"{drawn}:0", Hands(game));
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", false, true, 1)]
    [InlineData("Evolving Wilds", false, true, 1)]
    [InlineData("Icy Manipulator", false, true, 0)]
    [InlineData("Prodigal Sorcerer", true, true, 0)]
    [InlineData("Prodigal Sorcerer", false, false, 0)]
    public void Runic_Armasaur_draws_when_an_opponent_uses_a_creature_or_land(string card, bool mine, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Runic Armasaur", "{1}{G}{G}");
        var who = mine ? P0 : P1;
        var it = Put(game, card, who);
        Mana(game, 4, who);
        game.Take(Abilities(game, it, who).Single(), who);
        game.CheckStateAndTriggers();
        if (drawn > 0)
        {
            ResolveTop(game);
            Assert.Equal((1, 1), (Hand(game), game.State.Stack.Count));
        }
        Settle(game);
        Assert.Equal($"{drawn}:0", Hands(game));
    }

    [Fact]
    public void Runic_Armasaur_lets_mana_abilities_pass()
    {
        var game = Start();
        Enter(game, "Runic Armasaur");
        var (elves, bear) = (Put(game, "Llanowar Elves", P1), Put(game, Creature("Cheap", cost: "{G}"), P1, Zone.Hand));
        Next(game, P1);
        As(game, bear, "", by: P1);
        Assert.Equal((true, Zone.Battlefield, "0:0"), (Tapped(game, elves), In(game, bear), Hands(game)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Geths_Grimoire_draws_for_each_card_an_opponent_discards(bool yes, int drawn)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Geth's Grimoire", "{4}");
        for (var i = 0; i < 3; i++) Foe(game, zone: Zone.Hand);
        game.Discard(P0, Mine(game, zone: Zone.Hand));
        Settle(game);
        Assert.Equal("0:3", Hands(game));
        Cast(game, "Mind Rot");
        Assert.Equal($"{drawn}:1", Hands(game));
    }

    [Theory]
    [InlineData("Creature", "Spirit", true, true, 1)]
    [InlineData("Instant", "Arcane", true, true, 1)]
    [InlineData("Creature", "Bear", true, true, 0)]
    [InlineData("Instant", "Arcane", false, true, 0)]
    [InlineData("Instant", "Arcane", true, false, 0)]
    public void Sire_of_the_Storm_draws_for_your_Spirit_and_Arcane_spells(string type, string subtype, bool mine, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Sire of the Storm", "{4}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Plain("Spell", "{1}", type, subtype) with { Power = 1, Toughness = 1 }, mine ? P0 : P1);
        Assert.Equal($"{drawn}:0", Hands(game));
    }

    [Theory]
    [InlineData("Dragonscale Boon", true, "Mine", true, 2)]
    [InlineData("Dragonscale Boon", false, "Mine", true, 0)]
    [InlineData("Dragonscale Boon", true, "Foe", true, 0)]
    [InlineData("Dragonscale Boon", true, "Mine", false, 0)]
    [InlineData("Kavu Titan", true, "", true, 3)]
    public void Terrasymbiosis_draws_as_many_cards_as_you_put_counters(string spell, bool mine, string on, bool yes, int drawn)
    {
        var game = Start(new Do(on, yes ? null : "draw"), new Do(on));
        Play(game, "Terrasymbiosis", "{2}{G}");
        Mine(game);
        Foe(game);
        Cast(game, spell, mine ? P0 : P1);
        Assert.Equal($"{drawn}:0", Hands(game));
    }

    [Fact]
    public void Terrasymbiosis_draws_once_each_turn_and_not_when_you_say_no()
    {
        var mood = new Mood(new Do("Mine", "draw"));
        var game = Start(mood);
        Enter(game, "Terrasymbiosis");
        Mine(game);
        Cast(game, "Battlegrowth");
        Assert.Equal(0, Hand(game));
        mood.By = new Do("Mine");
        Cast(game, "Dragonscale Boon");
        Assert.Equal(2, Hand(game));
        Cast(game, "Battlegrowth");
        Assert.Equal(2, Hand(game));
        Next(game, P1);
        Cast(game, "Battlegrowth");
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(true, 7, 10)]
    [InlineData(false, 0, 0)]
    public void Starwinder_draws_as_many_cards_as_damage_was_dealt(bool yes, int first, int second)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Starwinder", "{5}{U}{U}");
        Fight(game, [it]);
        Assert.Equal((13, first), (Life(game, P1), Hand(game)));
        Hit(game, it, P1, 1, combat: false);
        Combat(game, Step.Main2, []);
        Fight(game, [Mine(game, "3/3")]);
        Assert.Equal((9, $"{second}:0"), (Life(game, P1), Hands(game)));
        Next(game, P1);
        Fight(game, [Foe(game)]);
        Assert.Equal($"{Math.Min(second, 7)}:0", Hands(game));
    }

    [Fact]
    public void Starwinder_warps_in_for_a_turn_and_is_cast_from_exile_later()
    {
        var game = Start();
        var it = As(game, Put(game, "Starwinder", P0, Zone.Hand), "{2}{U}{U}", Warp);
        Assert.Equal((Zone.Battlefield, "7/7"), (In(game, it), PT(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Next(game, P1);
        Next(game, P0);
        As(game, it, "{5}{U}{U}");
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    // ---- Exchange ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kitsune_exchanges_two_other_creatures_as_she_enters_and_when_she_hits(bool yes)
    {
        var game = Start(new Do("Kitsune, Dragon's Daughter|Mine|Foe", yes: yes));
        var (mine, second, foe) = (Mine(game), Mine(game, name: "Second"), Foe(game));
        var it = Play(game, "Kitsune, Dragon's Daughter", "{4}{U}{U}");
        Assert.Equal((P0, P0, true), (Whose(game, it), Whose(game, second), Has(game, it, "Vigilance")));
        Assert.Equal(yes ? (P1, P0) : (P0, P1), (Whose(game, mine), Whose(game, foe)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(yes ? (P1, P0) : (P0, P1), (Whose(game, mine), Whose(game, foe)));
        Fight(game, [it]);
        Assert.Equal((13, P0, P0), (Life(game, P1), Whose(game, it), Whose(game, second)));
        Assert.Equal((P0, P1), (Whose(game, mine), Whose(game, foe)));
    }

    [Fact]
    public void Kitsune_exchanges_nothing_when_all_others_have_one_controller()
    {
        var game = Start(new Do("Mine"));
        var (one, two) = (Mine(game), Mine(game));
        var it = Cast(game, "Kitsune, Dragon's Daughter");
        Assert.Equal((P0, P0, P0), (Whose(game, one), Whose(game, two), Whose(game, it)));
    }

    [Theory]
    [InlineData("Mine|Foe", true, false)]
    [InlineData("Chromeshell Crab|Foe", true, false)]
    [InlineData("Mine|Foe", false, false)]
    [InlineData("Mine|Foe", true, true)]
    public void Chromeshell_Crab_turned_face_up_exchanges_two_creatures(string wants, bool yes, bool gone)
    {
        var game = Start(new Do(wants, yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var crab = Unmask(game, "Chromeshell Crab", "{4}{U}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        var given = wants.StartsWith("Mine") ? mine : crab;
        Assert.Equal("3/3", PT(game, crab));
        Assert.Equal(yes && !gone ? P1 : P0, Whose(game, given));
        Assert.Equal(P0, Whose(game, given == mine ? crab : mine));
        if (!gone) Assert.Equal(yes ? P0 : P1, Whose(game, foe));
    }

    [Theory]
    [InlineData("3/3", true, false, true)]
    [InlineData("4/1", true, false, false)]
    [InlineData("3/3", false, false, false)]
    [InlineData("3/3", true, true, false)]
    public void Spawnbroker_exchanges_for_a_creature_no_stronger(string theirs, bool yes, bool shrunk, bool exchanged)
    {
        var game = Start(new Do("Mine|Foe", yes: yes), new Do("Mine"));
        var (mine, foe) = (Mine(game, "3/5"), Foe(game, theirs));
        var it = Cast(game, "Spawnbroker", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        if (shrunk)
        {
            Cast(game, "Disfigure", P1, settle: false);
            ResolveTop(game);
        }
        Settle(game);
        Assert.Equal(exchanged ? (P1, P0) : (P0, P1), (Whose(game, mine), Whose(game, foe)));
        Assert.Equal(P0, Whose(game, it));
    }

    [Theory]
    [InlineData(true, "20:13")]
    [InlineData(false, "13:20")]
    public void Axis_of_Mortality_exchanges_life_totals_in_your_upkeep(bool yes, string lives)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Axis of Mortality", "{4}{W}{W}");
        game.Emit(new LifeChanged(P0, -7, "test"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("13:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(lives, Lives(game));
    }

    // ---- Exile ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kyren_Archive_keeps_cards_face_down_until_it_is_given_up(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Kyren Archive", "{3}");
        var (second, first) = (Top(game, Creature("Second")), Top(game, Creature("First")));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, first));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((yes ? Zone.Exile : Zone.Library, yes), (In(game, first), game.State.Object(first).FaceDown));
        Next(game, P0, Step.Upkeep);
        var held = Mine(game, zone: Zone.Hand);
        var exiled = Put(game, Bear, P0, Zone.Exile);
        Pay(game, it, "{5}");
        Assert.Equal($"Graveyard,Graveyard,Exile,{(yes ? "Hand,Hand" : "Library,Library")}", Zones(game, it, held, exiled, first, second));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Godsend_exiles_one_creature_fought_and_bars_its_name(bool blocks, bool yes)
    {
        var game = Start(new Do("Second", yes: yes));
        var bearer = Mine(game, "1/1");
        Equip(game, Play(game, "Godsend", "{1}{W}{W}"), "{3}", bearer);
        Assert.Equal("4/4", PT(game, bearer));
        var (one, two) = (Foe(game, "1/1", "First"), Foe(game, "1/1", "Second"));
        if (blocks) Next(game, P1);
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers })
            if (blocks) Combat(game, step, [two], (bearer, two)); else Combat(game, step, [bearer], (one, bearer), (two, bearer));
        Assert.Equal((yes ? Zone.Exile : Zone.Battlefield, Zone.Battlefield), (In(game, two), In(game, one)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.Equal((!yes, true), (CanCast(game, Foe(game, name: "Second", zone: Zone.Hand), P1), CanCast(game, Foe(game, name: "First", zone: Zone.Hand), P1)));
        Next(game, P0);
        Assert.True(CanCast(game, Mine(game, name: "Second", zone: Zone.Hand)));
        Moves(game, game.Find("Godsend").Id, Zone.Graveyard);
        Next(game, P1);
        Assert.True(CanCast(game, Foe(game, name: "Second", zone: Zone.Hand), P1));
    }

    [Theory]
    [InlineData("A|B", true, "Exile,Exile,Battlefield,Battlefield")]
    [InlineData("A", true, "Exile,Battlefield,Battlefield,Battlefield")]
    [InlineData("A|B", false, "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Glorious_Protector_hides_your_creatures_while_it_stays(string wants, bool yes, string zones)
    {
        var game = Start(new Do("Seraph|Foe|" + wants, yes: yes));
        ObjectId[] all = [Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, "2/2 Angel", "Seraph"), Foe(game)];
        Next(game, P1);
        var it = Play(game, "Glorious Protector", "{2}{W}{W}");
        Assert.Equal((zones, true, true), (Zones(game, all), Has(game, it, "Flying"), Has(game, it, "Flash")));
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Glorious_Protector_is_foretold_and_cast_later()
    {
        var game = Start(new Do("A"));
        var hidden = Mine(game, name: "A");
        var it = As(game, Put(game, "Glorious Protector", P0, Zone.Hand), "{2}", ForetellExile);
        Assert.Equal((Zone.Exile, true), (In(game, it), game.State.Object(it).FaceDown));
        Assert.False(For(game, it, "{2}{W}", Foretold));
        Next(game, P1);
        As(game, it, "{2}{W}", Foretold);
        Assert.Equal("Battlefield,Exile", Zones(game, it, hidden));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Angel_of_Sanctions_holds_a_permanent_and_comes_back_embalmed(bool yes, bool early)
    {
        var game = Start(new Do("Plains|Mine|Relic|Foe", yes: yes));
        Put(game, "Plains", P1);
        var (mine, relic, foe) = (Mine(game), Put(game, Relic(), P1), Foe(game));
        var it = Play(game, "Angel of Sanctions", "{3}{W}{W}", settle: false);
        ResolveTop(game);
        if (early) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((1, Zone.Battlefield, yes && !early ? Zone.Exile : Zone.Battlefield), (On(game, "Plains", P1), In(game, mine), In(game, relic)));
        if (!early) Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, relic), Whose(game, relic)));
        OnlyAsASorcery(game, it, "{5}{W}");
        Pay(game, it, "{5}{W}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, "3/4 White Creature Angel Zombie", true, 0), (In(game, it), Looks(game, token.Id), Has(game, token.Id, "Flying"), token.Card.ManaCost.ManaValue));
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, relic));
        Dies(game, token.Id);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, relic), In(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Colossal_Whale_swallows_a_creature_as_it_attacks(bool yes)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var it = Play(game, "Colossal Whale", "{5}{U}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, "Island", P1);
        Fight(game, [it], (foe, it));
        Assert.Equal((15, yes ? Zone.Exile : Zone.Battlefield, Zone.Battlefield, true), (Life(game, P1), In(game, foe), In(game, mine), Has(game, it, "Islandwalk")));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    [Theory]
    [InlineData("{1}{B}", true, Zone.Exile)]
    [InlineData("{1}{R}", true, Zone.Exile)]
    [InlineData("{1}{G}", true, Zone.Battlefield)]
    [InlineData("{1}{B}", false, Zone.Battlefield)]
    public void Lightwielder_Paladin_exiles_a_black_or_red_permanent(string cost, bool yes, Zone after)
    {
        var game = Start(new Do("My Charm|Charm", yes: yes));
        var it = Play(game, "Lightwielder Paladin", "{3}{W}{W}");
        var (mine, theirs) = (Put(game, Charm("My Charm", "{B}"), P0), Put(game, Charm(cost: cost), P1));
        Hit(game, it, P1, 4, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, theirs));
        Fight(game, [it]);
        Assert.Equal((12, after, Zone.Battlefield, true), (Life(game, P1), In(game, theirs), In(game, mine), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Legendary", true)]
    [InlineData("Saga", true)]
    [InlineData("Creature", false)]
    public void Rona_exiles_a_historic_card_and_lets_you_cast_it(string kind, bool historic)
    {
        var card = kind switch
        {
            "Artifact" => Relic("Past"),
            "Saga" => Plain("Past", "{2}", "Enchantment", "Saga"),
            "Legendary" => Creature("Past", cost: "{2}") with { Supertypes = ["Legendary"] },
            _ => Creature("Past", cost: "{2}"),
        };
        var game = Start(new Do("Past"));
        var (past, theirs) = (Put(game, card, P0, Zone.Graveyard), Put(game, Relic("Past"), P1, Zone.Graveyard));
        var it = Play(game, "Rona, Disciple of Gix", "{1}{U}{B}");
        Assert.Equal((historic ? Zone.Exile : Zone.Graveyard, Zone.Graveyard), (In(game, past), In(game, theirs)));
        Assert.Equal(historic, For(game, past, "{2}"));
        if (!historic) return;
        Assert.False(For(game, past, "{1}"));
        Moves(game, it, Zone.Hand);
        Assert.False(For(game, past, "{2}"));
    }

    [Fact]
    public void Rona_exiles_the_top_card_and_casts_it()
    {
        var game = Start(new Do(yes: false));
        var past = Put(game, Relic("Past"), P0, Zone.Graveyard);
        var it = Play(game, "Rona, Disciple of Gix", "{1}{U}{B}");
        Assert.Equal(Zone.Graveyard, In(game, past));
        var (land, top, stray) = (Top(game, "Forest"), Top(game, Bear), Put(game, Bear, P0, Zone.Exile));
        Pay(game, it, "{4}{T}");
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{T}");
        Assert.Equal("Exile,Exile", Zones(game, land, top));
        Assert.Equal((false, false), (CanCast(game, stray), CanCast(game, land)));
        As(game, top, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, top));
    }

    [Theory]
    [InlineData("1/3", true, Zone.Exile)]
    [InlineData("5/2", true, Zone.Battlefield)]
    [InlineData("1/3", false, Zone.Battlefield)]
    public void Suspension_Field_holds_a_creature_of_toughness_three_or_more(string size, bool yes, Zone after)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, size);
        Count(game, foe, "charge", 1);
        var it = Play(game, "Suspension Field", "{1}{W}");
        Assert.Equal(after, In(game, foe));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1, after == Zone.Exile ? 0 : 1), (In(game, foe), Whose(game, foe), Counters(game, foe, "charge")));
    }

    [Theory]
    [InlineData(true, "Mine", true, "Exile,Graveyard")]
    [InlineData(false, "Foe", true, "Graveyard,Exile")]
    [InlineData(true, "Foe", false, "Graveyard,Graveyard")]
    public void Grixis_Sojourners_exile_a_card_from_a_graveyard_when_cycled_and_when_they_die(bool cycled, string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes));
        var (mine, theirs) = (Mine(game, zone: Zone.Graveyard), Foe(game, zone: Zone.Graveyard));
        if (cycled) Cycle(game, "Grixis Sojourners", "{2}{B}");
        else Dies(game, Play(game, "Grixis Sojourners", "{1}{U}{B}{R}"));
        Assert.Equal((zones, cycled ? 1 : 0), (Zones(game, mine, theirs), Hand(game)));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Graveyard)]
    public void Zombie_Cannibal_eats_a_card_from_the_graveyard_of_the_player_hurt(bool yes, Zone after)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var it = Play(game, "Zombie Cannibal", "{B}");
        var (mine, theirs) = (Mine(game, zone: Zone.Graveyard), Foe(game, zone: Zone.Graveyard));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(Zone.Graveyard, In(game, theirs));
        Fight(game, [it]);
        Assert.Equal((18, Zone.Graveyard, after), (Life(game, P1), In(game, mine), In(game, theirs)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Detention_Sphere_holds_all_permanents_of_a_name(bool yes)
    {
        var game = Start(new Do("Detention Sphere|Twin", yes: yes));
        Put(game, Charm("Detention Sphere"), P1);
        ObjectId[] twins = [Foe(game, name: "Twin"), Mine(game, name: "Twin"), Put(game, Plain("Twin", "", "Land"), P1)];
        var (token, other) = (Put(game, Token(Creature("Twin")), P1), Foe(game));
        var it = Play(game, "Detention Sphere", "{1}{W}{U}");
        var held = yes ? "Exile,Exile,Exile" : "Battlefield,Battlefield,Battlefield";
        Assert.Equal((held, Zone.Battlefield, yes ? 0 : 1, 2), (Zones(game, twins), In(game, other), Tokens(game, P1).Count, On(game, "Detention Sphere") + On(game, "Detention Sphere", P1)));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield,Battlefield", yes ? 0 : 1), (Zones(game, twins), Tokens(game, P1).Count));
        Assert.Equal("P1,P0,P1", string.Join(",", twins.Select(x => "P" + Whose(game, x).Value)));
    }

    // ---- Fight ----

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(false, 0, 0)]
    public void Cartouche_of_Strength_has_its_bearer_fight(bool yes, int dealt, int taken)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var (mine, second, foe) = (Mine(game), Mine(game, name: "Second"), Foe(game, "2/5"));
        Play(game, "Cartouche of Strength", "{2}{G}");
        Assert.Equal(("3/3", true, taken, dealt, 0), (PT(game, mine), Has(game, mine, "Trample"), Damage(game, mine), Damage(game, foe), Damage(game, second)));
    }

    [Fact]
    public void Cartouche_of_Strength_enchants_only_your_creatures()
    {
        var game = Start();
        Foe(game);
        var aura = Put(game, "Cartouche of Strength", P0, Zone.Hand);
        Assert.False(CanCast(game, aura));
        Mine(game);
        Assert.True(CanCast(game, aura));
    }

    [Fact]
    public void Ulrich_of_the_Krallenhorde_strengthens_a_creature_and_turns_with_the_moon()
    {
        var game = Start(new Do("Mine|Wolf|Foe"));
        var (mine, wolf, foe) = (Mine(game), Foe(game, "1/1 Werewolf", "Wolf"), Foe(game, "2/2"));
        var it = Play(game, "Ulrich of the Krallenhorde // Ulrich, Uncontested Alpha", "{3}{R}{G}");
        Assert.Equal(("4/4", "6/6"), (PT(game, it), PT(game, mine)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("4/4", "2/2"), (PT(game, it), PT(game, mine)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("6/6", 2, "Battlefield,Battlefield,Graveyard"), (PT(game, it), Damage(game, it), Zones(game, mine, wolf, foe)));
        Cast(game, Plain("One", "{1}", "Instant"));
        Cast(game, Plain("Two", "{1}", "Instant"), P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("6/6", PT(game, it));
        Cast(game, Plain("One", "{1}", "Instant"), P1);
        Cast(game, Plain("Two", "{1}", "Instant"), P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("4/4", "6/6"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Ulrich_Uncontested_Alpha_may_leave_the_fight()
    {
        var game = Start(new Do("Foe", yes: false));
        var foe = Foe(game);
        var it = Enter(game, "Ulrich of the Krallenhorde // Ulrich, Uncontested Alpha");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("6/6", 0, Zone.Battlefield), (PT(game, it), Damage(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("Foe", true, false, "1 2 0")]
    [InlineData("Atzocan Archer|Mine", true, false, "0 2 1")]
    [InlineData("Foe", false, false, "0 0 0")]
    [InlineData("Foe", true, true, "0 0 0")]
    public void Atzocan_Archer_fights_another_creature_as_it_enters(string wants, bool yes, bool gone, string damages)
    {
        var game = Start(new Do(wants, yes: yes));
        var (foe, mine) = (Foe(game, "2/5"), Mine(game, "2/5"));
        var it = Play(game, "Atzocan Archer", "{2}{G}", settle: false);
        ResolveTop(game);
        Assert.True(Has(game, it, "Reach"));
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(damages, $"{Damage(game, foe)} {Damage(game, it)} {Damage(game, mine)}");
    }

    // ---- Life ----

    [Theory]
    [InlineData("Creature", "Spirit", "{3}{G}", true, true, 4)]
    [InlineData("Instant", "Arcane", "{X}{G}", true, true, 3)]
    [InlineData("Instant", "Bear", "{3}{G}", true, true, 0)]
    [InlineData("Instant", "Arcane", "{3}{G}", false, true, 0)]
    [InlineData("Instant", "Arcane", "{3}{G}", true, false, 0)]
    public void Bounteous_Kirin_gains_the_mana_value_of_a_Spirit_or_Arcane_spell(string type, string subtype, string cost, bool mine, bool yes, int gained)
    {
        var game = Start(new Do(number: 2, yes: yes));
        var it = Play(game, "Bounteous Kirin", "{5}{G}{G}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Plain("Spell", cost, type, subtype) with { Power = 1, Toughness = 1 }, mine ? P0 : P1);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 0)]
    public void Wall_of_Reverence_gains_the_power_of_your_creature_at_your_end_step(bool yes, int gained)
    {
        var game = Start(new Do("Foe|Mine", yes: yes));
        var it = Play(game, "Wall of Reverence", "{3}{W}");
        var mine = Mine(game, "5/5");
        Foe(game, "9/9");
        Assert.Equal((true, true), (Has(game, it, "Defender"), Has(game, it, "Flying")));
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Count(game, mine, "+1/+1", 3);
        Assert.Equal($"{20 + gained}:20", Lives(game));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData("4/1 Bird {1}{W} Flying", true, 7)]
    [InlineData("4/1 Bird {1}{W} Reach", true, 3)]
    [InlineData("4/1 Bird {1}{W} Flying", false, 3)]
    public void Archon_of_Redemption_gains_the_power_of_fliers_that_enter(string other, bool mine, int gained)
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do(yes: yes));
            var it = Play(game, "Archon of Redemption", "{3}{W}{W}");
            Assert.Equal((true, yes ? "23:20" : "20:20"), (Has(game, it, "Flying"), Lives(game)));
            Arrives(game, Body("Other", other), mine ? P0 : P1);
            Assert.Equal(yes ? $"{20 + gained}:20" : "20:20", Lives(game));
        }
    }

    [Theory]
    [InlineData("1/5 Treefolk", true, true, 5)]
    [InlineData("1/5 Treefolk", false, true, 0)]
    [InlineData("1/5 Bear", true, true, 0)]
    [InlineData("1/5 Treefolk", true, false, 0)]
    public void Orchard_Warden_gains_the_toughness_of_other_Treefolk(string other, bool mine, bool yes, int gained)
    {
        foreach (var gone in new[] { false, true })
        {
            var game = Start(new Do(yes: yes));
            Play(game, "Orchard Warden", "{4}{G}{G}");
            Assert.Equal("20:20", Lives(game));
            var id = Put(game, Body("Other", other), mine ? P0 : P1);
            game.CheckStateAndTriggers();
            if (gone) game.MoveToZone(id, Zone.Hand);
            Settle(game);
            Assert.Equal($"{20 + gained}:20", Lives(game));
        }
    }

    [Theory]
    [InlineData("Ally", true, true, "21:20", "27:20")]
    [InlineData("Bear", true, true, "21:20", "21:20")]
    [InlineData("Ally", false, true, "21:20", "21:20")]
    [InlineData("Ally", true, false, "20:20", "20:20")]
    public void Ondu_Cleric_gains_life_for_each_Ally_as_it_resolves(string type, bool mine, bool yes, string first, string second)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Ondu Cleric", "{1}{W}");
        Assert.Equal(first, Lives(game));
        Put(game, Body("Other", $"2/2 {type}"), mine ? P0 : P1);
        game.CheckStateAndTriggers();
        if (mine && type == "Ally") Put(game, Plain("Late", "{1}", "Enchantment", "Ally"), P0);
        Settle(game);
        Assert.Equal(second, Lives(game));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}", true, 5)]
    [InlineData("{W}{W}{U}{2}", true, 2)]
    [InlineData("{5}", true, 0)]
    [InlineData("{W}{U}{B}{R}{G}", false, 0)]
    public void Clearwater_Goblet_gains_life_for_the_colors_it_was_paid_with(string mana, bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, Put(game, "Clearwater Goblet", P0, Zone.Hand), mana);
        Assert.Equal(yes ? gained : 5, Counters(game, it, "charge"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Patron_of_the_Kitsune_gains_life_for_every_attacker(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Patron of the Kitsune", "{4}{W}{W}");
        Fight(game, [Mine(game), Mine(game)]);
        Assert.Equal($"{20 + 2 * each}:16", Lives(game));
        Next(game, P1);
        Fight(game, [Foe(game)]);
        Assert.Equal($"{18 + 3 * each}:16", Lives(game));
    }

    [Fact]
    public void Patron_of_the_Kitsune_is_offered_a_Fox_at_any_time()
    {
        var game = Start(new Do("Fox"));
        var patron = Put(game, "Patron of the Kitsune", P0, Zone.Hand);
        Mine(game);
        Next(game, P1);
        Assert.False(For(game, patron, "{4}{W}{W}", Offering));
        var fox = Mine(game, "2/2 Fox {1}{W}", "Fox");
        Assert.False(For(game, patron, "{2}{W}", Offering));
        Assert.False(For(game, patron, "{4}", Offering));
        Assert.False(For(game, patron, "{4}{W}{W}"));
        As(game, patron, "{3}{W}", Offering);
        Assert.Equal("Battlefield,Graveyard", Zones(game, patron, fox));
    }

    [Theory]
    [InlineData("Island", false, true, 1)]
    [InlineData("Island", true, true, 0)]
    [InlineData("Swamp", false, true, 0)]
    [InlineData("Island", false, false, 0)]
    public void Thoughtleech_gains_life_when_their_Islands_are_tapped(string land, bool mine, bool yes, int gained)
    {
        var game = Start(new Do(land, yes: yes));
        Play(game, "Thoughtleech", "{G}{G}");
        var it = Put(game, land, mine ? P0 : P1);
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal((true, $"{20 + gained}:20"), (Tapped(game, it), Lives(game)));
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData("Judge of Currents", true, true, 1)]
    [InlineData("Merfolk", true, true, 1)]
    [InlineData("Merfolk", false, true, 0)]
    [InlineData("Bear", true, true, 0)]
    [InlineData("Merfolk", true, false, 0)]
    public void Judge_of_Currents_gains_life_when_your_Merfolk_are_tapped(string who, bool mine, bool yes, int gained)
    {
        var game = Start(new Do(who, yes: yes));
        Play(game, "Judge of Currents", "{1}{W}");
        if (who != "Judge of Currents") Put(game, Body(who, $"2/2 {who}"), mine ? P0 : P1);
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal($"{20 + gained}:20", Lives(game));
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Perimeter_Captain_gains_life_for_each_defender_that_blocks(bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Perimeter Captain", "{W}");
        var (wall, bear) = (Mine(game, "0/4 Wall {W} Defender"), Mine(game));
        Fight(game, [it]);
        Assert.Equal(("20:20", false), (Lives(game), Tapped(game, it)));
        Next(game, P1);
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        Fight(game, foes, (it, foes[0]), (wall, foes[1]), (bear, foes[2]));
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Goldenglow_Moth_gains_four_life_when_it_blocks(bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Goldenglow Moth", "{W}");
        var other = Mine(game);
        Next(game, P1);
        ObjectId[] foes = [Foe(game, "2/2 Bird {1}{U} Flying"), Foe(game)];
        Fight(game, [foes[1]], (other, foes[1]));
        Assert.Equal("20:20", Lives(game));
        Combat(game, Step.Main2, []);
        Fight(game, [foes[0]], (it, foes[0]));
        Assert.Equal(($"{20 + gained}:20", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Sangromancer_gains_life_for_their_dead_and_their_discards(bool yes, int each)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Sangromancer", "{2}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, Mine(game));
        game.Discard(P0, Mine(game, zone: Zone.Hand));
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Foe(game, zone: Zone.Hand);
        Foe(game, zone: Zone.Hand);
        Cast(game, "Mind Rot");
        Assert.Equal($"{20 + 2 * each}:20", Lives(game));
        game.DestroyTogether([it, Foe(game), Mine(game)]);
        Settle(game);
        Assert.Equal($"{20 + 3 * each}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Deathgreeter_gains_life_for_each_other_creature_that_dies(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Deathgreeter", "{B}");
        Dies(game, Mine(game));
        Dies(game, Put(game, Token(Bear), P1));
        Dies(game, Put(game, Relic(), P0));
        Assert.Equal($"{20 + 2 * each}:20", Lives(game));
        game.DestroyTogether([it, Foe(game)]);
        Settle(game);
        Assert.Equal($"{20 + 3 * each}:20", Lives(game));
    }

    [Theory]
    [InlineData("{2}{G}", true, 3)]
    [InlineData("{2}{W}", false, 0)]
    public void Centaur_Safeguard_gains_three_life_when_it_dies(string mana, bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Centaur Safeguard", mana);
        Dies(game, Mine(game));
        Moves(game, Enter(game, "Centaur Safeguard"), Zone.Exile);
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData("5/1", true, true, true, 10)]
    [InlineData("4/9", true, true, true, 5)]
    [InlineData("5/1", false, true, true, 5)]
    [InlineData("5/1", true, false, true, 5)]
    [InlineData("5/1", true, true, false, 0)]
    public void Mycoid_Shepherd_gains_five_life_for_itself_and_for_strong_creatures_of_yours(string other, bool mine, bool together, bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Mycoid Shepherd", "{1}{G}{G}{W}");
        var id = Put(game, Body("Other", other), mine ? P0 : P1);
        if (together)
        {
            Count(game, it, "-1/-1", 3);
            game.DestroyTogether([it, id]);
            Settle(game);
        }
        else Dies(game, id);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Shattered_Angel_gains_three_life_for_their_lands(bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Shattered Angel", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        PlayLand(game, "Forest");
        Arrives(game, Bear, P1);
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Named("Plains"), P1);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, "21:20", "21:19")]
    [InlineData(false, "20:20", "20:20")]
    public void Suture_Priest_gains_for_your_creatures_and_drains_for_theirs(bool yes, string mine, string both)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Suture Priest", "{1}{W}");
        Arrives(game, Relic());
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Bear);
        Assert.Equal(mine, Lives(game));
        Arrives(game, Bear, P1);
        Assert.Equal(both, Lives(game));
    }

    /// <summary>A game in which the first player has just this card for an opening hand, before the first turn.</summary>
    static Game Open(string card, IDecisionMaker first = null)
    {
        IDecisionMaker[] agents = [first ?? new Do(), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named(card), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 41))], agents, seed: 1, handSize: 1, shuffle: false);
        _agents.Add(game, agents);
        return game;
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Leyline_of_Vitality_toughens_and_gains_life_for_your_creatures(bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Leyline of Vitality", "{2}{G}{G}");
        var (mine, foe) = (Mine(game, "1/1"), Foe(game, "1/1"));
        Settle(game);
        Assert.Equal(("1/2", "1/1", $"{20 + gained}:20"), (PT(game, mine), PT(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Leyline_of_Vitality_begins_the_game_on_the_battlefield(bool yes, int there) =>
        Assert.Equal(there, On(Open("Leyline of Vitality", new Do(no: yes ? null : "begin", yes: yes || false)), "Leyline of Vitality"));

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Auriok_Champion_gains_life_for_every_other_creature_and_is_safe_from_black_and_red(bool yes, int each)
    {
        var game = Start(new Do("Auriok Champion", yes: yes), new Do("Auriok Champion"));
        var it = Play(game, "Auriok Champion", "{W}{W}");
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Bear);
        Arrives(game, Bear, P1);
        Arrives(game, Relic(), P1);
        Assert.Equal($"{20 + 2 * each}:20", Lives(game));
        Assert.Equal((false, false, true), (Aims("Shock"), Aims("Murder"), Aims("Unsummon")));
        Hit(game, Foe(game, "2/2 Bear {1}{R}"), it, 5);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));

        bool Aims(string spell)
        {
            var seen = Cast(game, spell, P1, settle: false);
            var aimed = game.State.Stack[^1].Targets.Contains(TargetRef.Of(it));
            game.MoveToZone(seen, Zone.Exile);
            return aimed;
        }
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 0)]
    public void Fangren_Marauder_gains_five_life_for_every_artifact_that_dies(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Fangren Marauder", "{5}{G}");
        Dies(game, Put(game, Relic(), P0));
        Dies(game, Put(game, Token(Relic()), P1));
        Assert.Equal($"{20 + 2 * each}:20", Lives(game));
        game.Discard(P0, Put(game, Relic(), P0, Zone.Hand));
        Dies(game, Mine(game));
        Moves(game, Put(game, Relic(), P0), Zone.Exile);
        Assert.Equal($"{20 + 2 * each}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Ajanis_Mantra_gains_a_life_in_your_upkeep(bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Ajani's Mantra", "{1}{W}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Renewed_Faith_gains_six_life_or_two_when_cycled(bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Renewed Faith", "{2}{W}");
        Assert.Equal(("26:20", 0), (Lives(game), Hand(game)));
        Cycle(game, "Renewed Faith", "{1}{W}");
        Assert.Equal(($"{26 + gained}:20", 1), (Lives(game), Hand(game)));
        game.Discard(P0, Put(game, "Renewed Faith", P0, Zone.Hand));
        Settle(game);
        Assert.Equal($"{26 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Confessor_gains_life_for_each_card_any_player_discards(bool yes, int each)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Confessor", "{W}");
        Foe(game, zone: Zone.Hand);
        Foe(game, zone: Zone.Hand);
        Cast(game, "Mind Rot");
        Assert.Equal($"{20 + 2 * each}:20", Lives(game));
        game.Discard(P0, Mine(game, zone: Zone.Hand));
        Settle(game);
        Assert.Equal($"{20 + 3 * each}:20", Lives(game));
    }

    [Theory]
    [InlineData("Angel's Feather", "{2}", "{1}{W}", true, true, 1)]
    [InlineData("Angel's Feather", "{2}", "{W}{U}", false, true, 1)]
    [InlineData("Angel's Feather", "{2}", "{1}{U}", true, true, 0)]
    [InlineData("Angel's Feather", "{2}", "{1}{W}", true, false, 0)]
    [InlineData("Paradise Plume", "{4}", "{1}{R}", true, true, 1)]
    [InlineData("Paradise Plume", "{4}", "{R}{U}", false, true, 1)]
    [InlineData("Paradise Plume", "{4}", "{1}{W}", true, true, 0)]
    [InlineData("Paradise Plume", "{4}", "{1}{R}", true, false, 0)]
    public void Angels_Feather_and_Paradise_Plume_gain_life_for_spells_of_a_color(string name, string mana, string cost, bool mine, bool yes, int gained)
    {
        var game = Start(new Do(says: "red", yes: yes));
        var it = Play(game, name, mana);
        Cast(game, Plain("Spell", cost, "Instant"), mine ? P0 : P1);
        Assert.Equal($"{20 + gained}:20", Lives(game));
        if (name == "Paradise Plume") Assert.Equal("R", TapsFor(game, it));
    }

    [Theory]
    [InlineData("{1}{W}", true, true, 1)]
    [InlineData("{W}{U}{B}{R}{G}{G}", true, true, 5)]
    [InlineData("{3}", true, true, 0)]
    [InlineData("{1}{W}", false, true, 0)]
    [InlineData("{1}{W}", true, false, 0)]
    public void Ancient_Cornucopia_gains_life_for_the_colors_of_your_spell(string cost, bool mine, bool yes, int gained)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Ancient Cornucopia", "{2}{G}");
        Cast(game, Plain("Spell", cost, "Instant"), mine ? P0 : P1);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Fact]
    public void Ancient_Cornucopia_gains_life_once_each_turn_when_you_say_so()
    {
        var mood = new Mood(new Do(yes: false));
        var game = Start(mood);
        var it = Enter(game, "Ancient Cornucopia");
        Cast(game, Plain("Spell", "{1}{W}", "Instant"));
        Assert.Equal("20:20", Lives(game));
        mood.By = new Do();
        Cast(game, Plain("Spell", "{W}{U}", "Instant"));
        Assert.Equal("22:20", Lives(game));
        Cast(game, Plain("Spell", "{W}{U}", "Instant"));
        Assert.Equal("22:20", Lives(game));
        Next(game, P1);
        Cast(game, Plain("Spell", "{W}{U}", "Instant"));
        Assert.Equal(("24:20", "BGRUW"), (Lives(game), TapsFor(game, it)));
    }

    // ---- Other things done ----

    [Theory]
    [InlineData("{3}{G}", true, true, 1)]
    [InlineData("{2}{G}", true, true, 0)]
    [InlineData("{3}{G}", false, true, 0)]
    [InlineData("{3}{G}", true, false, 0)]
    public void Evidence_Examiner_collects_evidence_and_finds_a_clue(string dead, bool mine, bool yes, int clues)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Evidence Examiner", "{G}{U}");
        var card = Put(game, Creature("Dead", cost: dead), P0, Zone.Graveyard);
        if (!mine) Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((clues, clues == 1 ? Zone.Exile : Zone.Graveyard), (Tokens(game).Count, In(game, card)));
        if (clues == 0) return;
        Pay(game, Assert.Single(Tokens(game)).Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("itself", true, 1)]
    [InlineData("Artifact Creature", true, 1)]
    [InlineData("their Artifact Creature", true, 0)]
    [InlineData("Artifact", true, 0)]
    [InlineData("Creature", true, 0)]
    [InlineData("itself", false, 0)]
    public void Nick_Valentine_investigates_when_he_or_another_artifact_creature_dies(string what, bool yes, int clues)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Nick Valentine, Private Eye", "{2}{U}");
        Dies(game, what == "itself" ? it : Put(game, Plain("Other", "{1}", what.Replace("their ", "")) with { Power = 1, Toughness = 1 }, what.StartsWith("their") ? P1 : P0));
        Assert.Equal((clues, clues), (Tokens(game).Count, Tokens(game).Count(x => Looks(game, x.Id) == "Colorless Artifact Clue")));
    }

    [Theory]
    [InlineData("Creature", 18)]
    [InlineData("Artifact Creature", 20)]
    public void Nick_Valentine_is_blocked_only_by_artifact_creatures(string types, int life)
    {
        var game = Start();
        var it = Enter(game, "Nick Valentine, Private Eye");
        var foe = Put(game, Plain("Foe", "{1}", types) with { Power = 1, Toughness = 1 }, P1);
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("2/2 Villain {2}{B}", "Junk", true, true, "3/3", "Junk")]
    [InlineData("2/2 Villain {2}{B}", "Forest", true, true, "2/2", "Forest")]
    [InlineData("2/2 Hero {2}{B}", "Junk", true, true, "2/2", "")]
    [InlineData("2/2 Villain {2}{B}", "Junk", false, true, "2/2", "")]
    [InlineData("2/2 Villain {2}{B}", "Junk", true, false, "2/2", "")]
    public void Baron_Strucker_has_another_Villain_connive(string guest, string discards, bool mine, bool yes, string size, string buried)
    {
        var game = Start(new Do(discards, yes: yes));
        Mine(game, name: "Junk", zone: Zone.Hand);
        var it = Play(game, "Baron Strucker, HYDRA Overlord", "{2}{B}");
        Assert.Equal(("2/2", 1), (PT(game, it), Hand(game)));
        var id = Put(game, Body("Guest", guest), mine ? P0 : P1);
        Settle(game);
        Assert.Equal((size, buried, 1), (PT(game, id), string.Join(",", game.P0().Graveyard.Select(x => NameOf(game, x))), Hand(game)));
        var second = Put(game, Body("Second", "1/1 Villain"), P0);
        Settle(game);
        Assert.Equal(buried == "" && yes ? 1 : buried == "" ? 0 : 1, Buried(game));
        Assert.Equal(yes ? 1 : 0, Counters(game, id) + Counters(game, second) + (discards == "Forest" ? 1 : 0));
    }

    [Fact]
    public void Baron_Strucker_makes_your_Villains_cheaper()
    {
        var game = Start();
        Enter(game, "Baron Strucker, HYDRA Overlord");
        var (villain, hero, theirs) = (Mine(game, "2/2 Villain {2}{B}", zone: Zone.Hand), Mine(game, "2/2 Hero {2}{B}", zone: Zone.Hand), Foe(game, "2/2 Villain {2}{B}", zone: Zone.Hand));
        Assert.Equal((true, false, false), (For(game, villain, "{1}{B}"), For(game, villain, "{B}"), For(game, hero, "{1}{B}")));
        Next(game, P1);
        Assert.False(For(game, theirs, "{1}{B}", by: P1));
    }

    [Fact]
    public void Veiled_Ascension_lifts_face_down_creatures()
    {
        var game = Start();
        ObjectId Hidden(PlayerId who) => As(game, Put(game, "Battering Craghorn", who, Zone.Hand), "{3}", FaceDown, who);
        var (first, open) = (Hidden(P0), Mine(game));
        Next(game, P1);
        var theirs = Hidden(P1);
        Next(game, P0);
        Play(game, "Veiled Ascension", "{3}{W}");
        var second = Hidden(P0);
        Assert.Equal((1, 1, 0, 0), (Counters(game, first, "flying"), Counters(game, second, "flying"), Counters(game, open, "flying"), Counters(game, theirs, "flying")));
        Assert.Equal((true, true, false), (Has(game, first, "Flying"), Has(game, second, "Flying"), Has(game, theirs, "Flying")));
        Next(game, P1);
        Assert.Equal(0, Counters(game, Hidden(P1), "flying"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Veiled_Ascension_cloaks_the_top_card_in_your_upkeep(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Enter(game, "Veiled Ascension");
        var top = Top(game, Creature("Hidden", 5, 5, cost: "{3}{G}"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, top));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(yes ? Zone.Battlefield : Zone.Library, In(game, top));
        if (!yes) return;
        Assert.Equal((true, "2/2 Colorless Creature", 1, true), (game.State.Object(top).FaceDown, Looks(game, top), Counters(game, top, "flying"), Has(game, top, "Ward")));
        Pool(game, "{3}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0);
        Settle(game);
        Assert.Equal(("5/5", true, false), (PT(game, top), Has(game, top, "Flying"), Has(game, top, "Ward")));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Coveted_Peacock_goads_a_creature_as_it_attacks(bool yes, int life)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var it = Play(game, "Coveted Peacock", "{3}{U}{U}");
        Mine(game);
        Foe(game);
        Foe(game, "9/9", "Other");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Next(game, P1);
        Fight(game, []);
        Assert.Equal($"{life}:17", Lives(game));
        Next(game, P0);
        Next(game, P1);
        Fight(game, []);
        Assert.Equal($"{life}:17", Lives(game));
    }

    [Theory]
    [InlineData("Foe", true, "18:20")]
    [InlineData("Mine", true, "20:18")]
    [InlineData("Foe", false, "20:20")]
    public void Jeering_Homunculus_goads_a_creature_as_it_enters(string wants, bool yes, string lives)
    {
        var game = Start(new Do(wants, yes: yes));
        Mine(game);
        Foe(game);
        Play(game, "Jeering Homunculus", "{1}{U}");
        Fight(game, []);
        Next(game, P1);
        Fight(game, []);
        Assert.Equal(lives, Lives(game));
        Next(game, P0);
        Fight(game, []);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Mine", true, true, Zone.Exile)]
    [InlineData("Mine", false, true, Zone.Exile)]
    [InlineData("Foe", false, true, Zone.Battlefield)]
    [InlineData("Monk Gyatso", true, true, Zone.Battlefield)]
    [InlineData("Mine", true, false, Zone.Battlefield)]
    public void Monk_Gyatso_airbends_your_creature_out_of_harm(string target, bool theirs, bool yes, Zone after)
    {
        var game = Start(new Do(target, yes: yes), new Do(target));
        var it = Play(game, "Monk Gyatso", "{3}{W}");
        var (mine, foe) = (Mine(game, "2/5 Bear {3}{G}"), Foe(game, "2/5"));
        Cast(game, "Giant Growth", theirs ? P1 : P0);
        var aimed = target == "Mine" ? mine : target == "Foe" ? foe : it;
        Assert.Equal(after, In(game, aimed));
        if (after != Zone.Exile)
        {
            Assert.Equal(target == "Monk Gyatso" ? "6/6" : "5/8", PT(game, aimed));
            return;
        }
        Pool(game, "{1}");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
        Pool(game, "{2}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == mine), P0);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield, "2/5"), (game.P0().Pool.Total, In(game, mine), PT(game, mine)));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Port_Inspector_looks_at_their_hand_when_blocked(bool blocked, bool yes, bool seen)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Port Inspector", "{1}{U}");
        var (held, foe) = (Foe(game, name: "Held", zone: Zone.Hand), Foe(game));
        Assert.False(game.State.Object(held).IsKnownTo(P0));
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((Zone.Hand, seen), (In(game, held), game.State.Object(held).IsKnownTo(P0)));
    }

    [Theory]
    [InlineData("P1", "Ally", true, true, "20:17")]
    [InlineData("P0", "Ally", true, true, "17:20")]
    [InlineData("P1", "Bear", true, true, "20:19")]
    [InlineData("P1", "Ally", false, true, "20:19")]
    [InlineData("P1", "Ally", true, false, "20:20")]
    public void Hagra_Diabolist_has_a_player_lose_life_for_each_Ally(string target, string type, bool mine, bool yes, string lives)
    {
        var game = Start(new Do(target, yes: yes));
        Play(game, "Hagra Diabolist", "{4}{B}");
        Arrives(game, Body("Other", $"2/2 {type}"), mine ? P0 : P1);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("P1", true, "20:17")]
    [InlineData("P0", true, "17:20")]
    [InlineData("P1", false, "20:20")]
    public void Gempalm_Polluter_cycled_counts_every_Zombie(string target, bool yes, string lives)
    {
        var game = Start(new Do(target, yes: yes));
        Mine(game, "2/2 Zombie");
        Foe(game, "2/2 Zombie");
        Foe(game, "2/2 Zombie,Bear");
        Foe(game);
        Mine(game, "2/2 Zombie", zone: Zone.Graveyard);
        Cycle(game, "Gempalm Polluter", "{B}{B}");
        Assert.Equal((lives, 1), (Lives(game), Hand(game)));
        Assert.Equal("4/3", PT(game, Play(game, "Gempalm Polluter", "{5}{B}")));
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(true, 19)]
    [InlineData(false, 20)]
    public void Faerie_Tauntings_drains_for_your_spells_in_their_turn(bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Faerie Tauntings", "{2}{B}");
        Cast(game, Plain("Spell", "{1}", "Instant"));
        Assert.Equal("20:20", Lives(game));
        Next(game, P1);
        Cast(game, Plain("Spell", "{1}", "Instant"), P1);
        Assert.Equal("20:20", Lives(game));
        Cast(game, Plain("Spell", "{1}", "Instant"));
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Disciple_of_the_Vault_drains_for_every_artifact_that_dies(bool yes, int each)
    {
        var game = Start(new Do("P0", yes: yes));
        var it = Play(game, "Disciple of the Vault", "{B}");
        Dies(game, Put(game, Relic(), P1));
        game.Discard(P0, Put(game, Relic(), P0, Zone.Hand));
        Dies(game, Mine(game));
        Assert.Equal($"20:{20 - each}", Lives(game));
        game.DestroyTogether([it, Put(game, Relic(), P0), Put(game, Token(Relic()), P0)]);
        Settle(game);
        Assert.Equal($"20:{20 - 3 * each}", Lives(game));
    }

    // ---- Mill ----

    static ObjectId Snow(Game game, PlayerId whose, bool snow = true)
    {
        var id = Put(game, Relic() with { Supertypes = snow ? ["Snow"] : [] }, whose);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData("P1", true, true, true, 0, 2)]
    [InlineData("P0", true, true, true, 2, 0)]
    [InlineData("P1", false, true, true, 0, 0)]
    [InlineData("P1", true, false, true, 0, 0)]
    [InlineData("P1", true, true, false, 0, 0)]
    public void Iceberg_Cancrix_mills_two_for_another_snow_permanent(string target, bool snow, bool mine, bool yes, int me, int them)
    {
        var game = Start(new Do(target, yes: yes));
        Play(game, "Iceberg Cancrix", "{1}{U}");
        Assert.Equal((0, 0), (Buried(game), Buried(game, P1)));
        Snow(game, mine ? P0 : P1, snow);
        Assert.Equal((me, them), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Extractor_Demon_mills_two_when_another_creature_leaves(bool yes, int each)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Extractor Demon", "{4}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Moves(game, Mine(game), Zone.Exile);
        Moves(game, Mine(game), Zone.Hand);
        Moves(game, Put(game, Token(Bear), P1), Zone.Graveyard);
        Moves(game, Put(game, Relic(), P0), Zone.Exile);
        Assert.Equal((3 * each, 0), (40 - Library(game, P1), 40 - Library(game)));
        Moves(game, it, Zone.Exile);
        Assert.Equal(3 * each, 40 - Library(game, P1));
    }

    [Fact]
    public void Extractor_Demon_is_unearthed_for_a_turn()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Extractor Demon", P0, Zone.Graveyard);
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Fight(game, [it]);
        Begin(game, Step.End);
        Assert.Equal((15, Zone.Exile, 40), (Life(game, P1), In(game, it), Library(game, P1)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Shard_of_Broken_Glass_mills_its_owner_when_its_bearer_attacks(bool yes, int milled)
    {
        var game = Start(new Do(yes: yes));
        var bearer = Mine(game);
        Equip(game, Play(game, "Shard of Broken Glass", "{1}"), "{1}", bearer);
        Assert.Equal("3/2", PT(game, bearer));
        Fight(game, [Mine(game)]);
        Assert.Equal(0, Buried(game));
        Combat(game, Step.Main2, []);
        Fight(game, [bearer]);
        Assert.Equal((15, milled, 0), (Life(game, P1), Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Titania_replays_Forests_for_Elementals_and_mills_when_they_die(bool yes, int milled)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Titania, Nature's Force", "{4}{G}{G}");
        var (forest, mountain) = (Put(game, "Forest", P0, Zone.Graveyard), Put(game, "Mountain", P0, Zone.Graveyard));
        Assert.Equal((true, false), (CanCast(game, forest), CanCast(game, mountain)));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == forest), P0);
        Settle(game);
        Arrives(game, Named("Mountain"));
        Arrives(game, Named("Forest"), P1);
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Battlefield, "5/3 Green Creature Elemental"), (In(game, forest), Looks(game, token.Id)));
        Dies(game, Mine(game));
        Dies(game, Foe(game, "2/2 Elemental"));
        Assert.Equal(40, Library(game));
        Dies(game, token.Id);
        Assert.Equal((40 - milled, 40), (Library(game), Library(game, P1)));
    }

    // ---- Counters moved ----

    [Theory]
    [InlineData("Foe", true, 4, 1)]
    [InlineData("Foe", false, 3, 2)]
    [InlineData("Arcbound Fiend", true, 3, 2)]
    public void Arcbound_Fiend_takes_a_counter_in_your_upkeep(string wants, bool yes, int its, int theirs)
    {
        var game = Start(new Do(wants, yes: yes));
        var it = Play(game, "Arcbound Fiend", "{6}");
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 2);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Fear")));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((3, 2), (Counters(game, it), Counters(game, foe)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((its, theirs), (Counters(game, it), Counters(game, foe)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Arcbound_Fiend_leaves_its_counters_to_an_artifact_creature(bool yes, int moved)
    {
        var game = Start(new Do("Bear|Robot", yes: yes));
        var it = Enter(game, "Arcbound Fiend");
        var (bear, robot) = (Mine(game, name: "Bear"), Put(game, Plain("Robot", "{2}", "Artifact Creature") with { Power = 1, Toughness = 1 }, P0));
        Dies(game, it);
        Assert.Equal((0, moved), (Counters(game, bear), Counters(game, robot)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Steel_Dromedary_stays_tapped_until_it_has_given_its_counters_away(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Steel Dromedary", "{3}");
        Assert.Equal((true, "4/4"), (Tapped(game, it), PT(game, it)));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(yes ? (1, 1) : (2, 0), (Counters(game, it), Counters(game, mine)));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Turn(game, P0);
        Assert.Equal((true, yes ? 1 : 2), (Tapped(game, it), Counters(game, it)));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(yes ? (0, 2) : (2, 0), (Counters(game, it), Counters(game, mine)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(!yes, Tapped(game, it));
    }

    [Theory]
    [InlineData(true, true, 1, 0)]
    [InlineData(false, true, 1, 0)]
    [InlineData(true, false, 0, 1)]
    public void Llanowar_Reborn_grafts_its_counter_onto_a_creature_that_enters(bool mine, bool yes, int given, int kept)
    {
        var game = Start(new Do(yes: yes));
        var it = PlayLand(game, "Llanowar Reborn");
        Assert.Equal((true, 1, "G"), (Tapped(game, it), Counters(game, it), TapsFor(game, it)));
        Arrives(game, Relic());
        Assert.Equal(1, Counters(game, it));
        var id = Put(game, Bear, mine ? P0 : P1);
        Settle(game);
        Assert.Equal((given, kept), (Counters(game, id), Counters(game, it)));
        var second = Put(game, Bear, P0);
        Settle(game);
        Assert.Equal(0, Counters(game, second));
    }

    [Theory]
    [InlineData(1, true, 1, 1)]
    [InlineData(2, true, 0, 2)]
    [InlineData(0, true, 2, 0)]
    [InlineData(2, false, 2, 0)]
    public void Scrounging_Bandar_moves_any_number_of_its_counters(int number, bool yes, int kept, int given)
    {
        var game = Start(new Do("Scrounging Bandar|Foe", number: number, yes: yes));
        var it = Play(game, "Scrounging Bandar", "{1}{G}");
        var foe = Foe(game);
        Assert.Equal("2/2", PT(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, foe));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((given, kept == 0 ? Zone.Graveyard : Zone.Battlefield), (Counters(game, foe), In(game, it)));
        if (kept > 0) Assert.Equal(kept, Counters(game, it));
    }

    // ---- Combat ----

    [Theory]
    [InlineData(true, 20, 4)]
    [InlineData(false, 16, 0)]
    public void Grappling_Hook_pulls_a_blocker_before_its_bearer(bool yes, int life, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        var bearer = Mine(game);
        Equip(game, Play(game, "Grappling Hook", "{4}"), "{4}", bearer);
        Assert.True(Has(game, bearer, "DoubleStrike"));
        var (foe, other) = (Foe(game, "1/9"), Foe(game, "1/9", "Other"));
        Fight(game, [bearer]);
        Assert.Equal((life, damage, 0), (Life(game, P1), Damage(game, foe), Damage(game, other)));
    }

    // ---- Cast ----

    [Theory]
    [InlineData("Ally {1}{R}", true, true, true)]
    [InlineData("Ally {2}{R}", true, true, false)]
    [InlineData("Bear {1}{R}", true, true, false)]
    [InlineData("Ally {1}{R}", false, true, false)]
    [InlineData("Ally {1}{R}", true, false, false)]
    public void Boiling_Rock_Rioter_casts_an_Ally_it_has_exiled_for_its_cost(string what, bool mine, bool yes, bool cast)
    {
        var game = Start(new Do("Helper|Dead", yes: yes));
        var it = Play(game, "Boiling Rock Rioter", "{2}{B}");
        var (helper, bear) = (Mine(game, "1/1 Ally", "Helper"), Mine(game));
        var dead = Put(game, Body("Dead", $"2/2 {what}"), mine ? P0 : P1, Zone.Graveyard);
        var stray = Mine(game, "2/2 Ally {R}", "Stray", Zone.Exile);
        Pay(game, it);
        Assert.Equal((Zone.Exile, true, false, false), (In(game, dead), Tapped(game, helper), Tapped(game, bear), Tapped(game, it)));
        Assert.False(CanCast(game, dead));
        Pool(game, "{1}");
        Combat(game, Step.BeginCombat, [it]);
        Pool(game, "{1}");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Exile, Zone.Exile), (In(game, dead), In(game, stray)));
        if (cast) Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Boiling_Rock_Rioter_bends_a_red_mana_that_lasts_for_the_combat()
    {
        var game = Start();
        var it = Enter(game, "Boiling Rock Rioter");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(1, game.P0().Pool.Total);
        Combat(game, Step.DeclareBlockers, [it]);
        Assert.Equal(1, game.P0().Pool.Total);
        Combat(game, Step.CombatDamage, [it]);
        Combat(game, Step.EndCombat, [it]);
        game.Emit(new CombatEnded());
        Combat(game, Step.Main2, []);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void Maelstrom_Archangel_casts_any_spell_for_nothing(bool blocked, bool yes, bool cast)
    {
        var game = Start(new Do("Forest|Gift", yes: yes));
        var it = Play(game, "Maelstrom Archangel", "{W}{U}{B}{R}{G}");
        Put(game, "Forest", P0, Zone.Hand);
        var (gift, foe) = (Mine(game, "9/9 Bear {8}{G}", "Gift", Zone.Hand), Foe(game, "1/9 Bird {1}{W} Flying"));
        Assert.True(Has(game, it, "Flying"));
        Pool(game, "");
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Hand, 1, blocked ? 20 : 15), (In(game, gift), game.P0().Hand.Count(x => NameOf(game, x) == "Forest"), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, "Divination", true, 2, 19)]
    [InlineData(true, "Divination", true, 0, 16)]
    [InlineData(false, "Creature", true, 0, 19)]
    [InlineData(false, "Divination", false, 0, 19)]
    public void Wildfire_Eternal_casts_an_instant_or_sorcery_when_unblocked_and_burns_when_blocked(bool blocked, string spell, bool yes, int drawn, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Wildfire Eternal", "{3}{R}");
        var (held, foe) = (Put(game, spell == "Creature" ? Bear : Named(spell), P0, Zone.Hand), Foe(game, "1/9"));
        Pool(game, "");
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((drawn > 0 ? Zone.Graveyard : Zone.Hand, drawn > 0 ? 2 : 1, life), (In(game, held), Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Giant", "{5}{U}{U}", "{4}{U}{U}")]
    [InlineData("Bear", "{7}{U}{U}", "{6}{U}{U}")]
    public void Surtland_Elementalist_shows_a_Giant_or_costs_two_more(string held, string enough, string less)
    {
        var game = Start();
        var giant = Mine(game, $"4/4 {held} {{3}}{{R}}", "Held", Zone.Hand);
        var it = Put(game, "Surtland Elementalist", P0, Zone.Hand);
        Assert.False(For(game, it, less));
        As(game, it, enough);
        Assert.Equal(("8/8", Zone.Hand, held == "Giant"), (PT(game, it), In(game, giant), game.State.Object(giant).IsKnownTo(P1)));
    }

    [Theory]
    [InlineData("Divination", true, 2)]
    [InlineData("Divination", false, 0)]
    [InlineData("Creature", true, 0)]
    public void Surtland_Elementalist_casts_an_instant_or_sorcery_as_it_attacks(string spell, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Enter(game, "Surtland Elementalist");
        var held = Put(game, spell == "Creature" ? Bear : Named(spell), P0, Zone.Hand);
        Pool(game, "");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((drawn > 0 ? Zone.Graveyard : Zone.Hand, drawn > 0 ? 2 : 1), (In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Kyloxs_Voltstrider_casts_the_evidence_it_has_collected(bool yes, int drawn)
    {
        var game = Start(new Do("Divination", yes: yes));
        Put(game, "Evidence Examiner", P0);
        var it = Play(game, "Kylox's Voltstrider", "{1}{U}{R}");
        var (spell, dead) = (Put(game, "Divination", P0, Zone.Graveyard), Mine(game, "2/2 Bear {1}{G}", "Dead", Zone.Graveyard));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("evidence", StringComparison.OrdinalIgnoreCase));
        var more = Mine(game, "2/2 Bear {G}", "Dead", Zone.Graveyard);
        Put(game, "Divination", P0, Zone.Exile);
        Pay(game, it, text: "evidence");
        Assert.Equal(("Exile,Exile,Exile", "4/4 Blue Red Artifact Creature Vehicle", 1), (Zones(game, spell, dead, more), Looks(game, it), Tokens(game).Count));
        Pool(game, "{2}{U}");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((yes ? Zone.Library : Zone.Exile, drawn), (In(game, spell), Hand(game)));
        if (yes) Assert.Equal(spell, game.P0().Library[^1]);
        Next(game, P1);
        Assert.DoesNotContain("Creature", Now(game, it).Types);
    }

    [Fact]
    public void Kyloxs_Voltstrider_is_crewed()
    {
        var game = Start();
        var it = Enter(game, "Kylox's Voltstrider");
        var weak = Mine(game, "1/1");
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("crew", StringComparison.OrdinalIgnoreCase));
        var crew = Mine(game, "2/2", "Crew");
        game.Emit(new Tapped(weak));
        Pay(game, it, text: "crew");
        Assert.Equal((true, true, "4/4"), (Tapped(game, crew), Now(game, it).Types.Contains("Creature"), PT(game, it)));
    }

    [Theory]
    [InlineData("Divination", true, 2)]
    [InlineData("Divination", false, 0)]
    [InlineData("Creature", true, 0)]
    [InlineData("Tidings", true, 0)]
    public void Vadrok_mutating_casts_a_cheap_noncreature_card_from_the_graveyard(string card, bool yes, int drawn)
    {
        var game = Start(new Do("Human|Mine|Dead|Tidings|Divination", no: yes ? null : "cast"));
        var (human, mine) = (Mine(game, "2/2 Human", "Human"), Mine(game));
        var dead = Put(game, card == "Creature" ? Creature("Dead") : Named(card), P0, Zone.Graveyard);
        var it = As(game, Put(game, "Vadrok, Apex of Thunder", P0, Zone.Hand), "{1}{U}{R}{R}", Mutate);
        Assert.Equal(("3/3", "2/2", true, true), (PT(game, mine), PT(game, human), Has(game, mine, "Flying"), Has(game, mine, "FirstStrike")));
        Assert.Equal((drawn, Zone.Graveyard), (Hand(game), In(game, dead)));
        Assert.Equal(40 - drawn, Library(game));
    }

    [Fact]
    public void Vadrok_cast_for_its_mana_cost_casts_nothing_else()
    {
        var game = Start();
        Put(game, "Divination", P0, Zone.Graveyard);
        var it = Play(game, "Vadrok, Apex of Thunder", "{U}{R}{W}");
        Assert.Equal(("3/3", 0), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Warrior", false, true, true)]
    [InlineData("Samurai", false, true, true)]
    [InlineData("Bear", false, true, false)]
    [InlineData("Warrior", true, true, false)]
    public void Heiko_Yamazaki_lets_you_cast_an_artifact_when_one_attacks_alone(string type, bool both, bool yes, bool castable)
    {
        var game = Start(new Do("Bear|Relic", yes: yes));
        var it = Play(game, "Heiko Yamazaki, the General", "{3}{R}");
        Assert.True(Has(game, it, "Trample"));
        Mine(game, name: "Bear", zone: Zone.Graveyard);
        var (relic, second) = (Put(game, Relic(), P0, Zone.Graveyard), Put(game, Relic("Second"), P0, Zone.Graveyard));
        var attacker = Mine(game, $"2/2 {type}", "Attacker");
        Fight(game, both ? [attacker, it] : [attacker]);
        Combat(game, Step.Main2, []);
        Assert.Equal((castable, false, false), (For(game, relic, "{2}"), For(game, relic, "{1}"), For(game, second, "{2}")));
        if (!castable) return;
        As(game, relic, "{2}");
        Assert.Equal(Zone.Battlefield, In(game, relic));
    }

    [Fact]
    public void Heiko_Yamazaki_lends_the_artifact_for_one_turn()
    {
        var game = Start();
        var it = Enter(game, "Heiko Yamazaki, the General");
        var relic = Put(game, Relic(), P0, Zone.Graveyard);
        Fight(game, [it]);
        Combat(game, Step.Main2, []);
        Assert.True(For(game, relic, "{2}"));
        Next(game, P1);
        Next(game, P0);
        Assert.False(For(game, relic, "{2}"));
    }

    [Theory]
    [InlineData("Shock", 0, true, Zone.Exile, 18)]
    [InlineData("Lightning Bolt", 0, false, Zone.Graveyard, 20)]
    [InlineData("Divination", 0, true, Zone.Graveyard, 20)]
    [InlineData("Divination", 2, true, Zone.Exile, 20)]
    [InlineData("Kavu Titan", 2, true, Zone.Graveyard, 20)]
    public void Dreadhorde_Arcanist_casts_a_spell_no_dearer_than_its_power(string card, int counters, bool yes, Zone after, int life)
    {
        var game = Start(new Do($"{card}|P1", yes: yes));
        var it = Play(game, "Dreadhorde Arcanist", "{1}{R}");
        Assert.True(Has(game, it, "Trample"));
        Count(game, it, "+1/+1", counters);
        var dead = Put(game, card, P0, Zone.Graveyard);
        Pool(game, "");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((after, life, card == "Divination" && counters > 0 ? 2 : 0), (In(game, dead), Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 7)]
    [InlineData(false, 0)]
    public void Chancellor_of_the_Spires_shown_in_an_opening_hand_mills_seven(bool yes, int milled)
    {
        var game = Open("Chancellor of the Spires", new Do(yes: yes));
        game.Emit(new TurnBegan(1, P0));
        Combat(game, Step.Untap, []);
        Assert.Equal(0, Buried(game, P1));
        Combat(game, Step.Upkeep, []);
        Assert.Equal((milled, 0, 1), (Buried(game, P1), Buried(game), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(milled, Buried(game, P1));
    }

    [Theory]
    [InlineData("Divination", true, 2)]
    [InlineData("Divination", false, 0)]
    [InlineData("Creature", true, 0)]
    public void Chancellor_of_the_Spires_casts_a_spell_from_their_graveyard(string card, bool yes, int drawn)
    {
        var game = Start(new Do("My own|Divination", yes: yes));
        Put(game, Plain("My own", "{R}", "Sorcery"), P0, Zone.Graveyard);
        var dead = Put(game, card == "Creature" ? Bear : Named(card), P1, Zone.Graveyard);
        var it = Play(game, "Chancellor of the Spires", "{4}{U}{U}{U}");
        Assert.Equal(("5/7", true, $"{drawn}:0", Zone.Graveyard), (PT(game, it), Has(game, it, "Flying"), Hands(game), In(game, dead)));
        Assert.Contains(dead, game.P1().Graveyard);
    }

    // ---- Siblings of what was mended ----

    [Fact]
    public void Rumbling_Aftershocks_counts_the_kicks_of_a_spell_countered_meanwhile()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Rumbling Aftershocks");
        var spell = Cast(game, "Quag Vampires", settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(spell, Zone.Graveyard);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("Dwarven Soldier", "1/4 Orc {1}{G}", "2/3")]
    [InlineData("Amphibious Kavu", "1/4 Bear {1}{U}", "5/5")]
    [InlineData("Serra Inquisitors", "1/4 Bear {1}{B}", "5/3")]
    public void Dwarven_Soldier_Amphibious_Kavu_and_Serra_Inquisitors_grow_once_however_many_block(string name, string foe, string size)
    {
        var game = Start();
        var it = Enter(game, name);
        game.Emit(new SummoningSicknessCleared(P0));
        ObjectId[] foes = [Foe(game, foe), Foe(game, foe)];
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it], (foes[0], it), (foes[1], it));
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Surveillance_Monitor_makes_one_Thopter_for_evidence_collected_as_a_cost()
    {
        var game = Start(new Do(no: "evidence"));
        var it = Enter(game, "Kylox's Voltstrider");
        Put(game, "Surveillance Monitor");
        Mine(game, "9/9 Bear {5}{G}", "Dead", Zone.Graveyard);
        Pay(game, it, text: "evidence");
        Assert.Equal("1/1 Colorless Artifact Creature Thopter Flying", Made(game));
    }
}
