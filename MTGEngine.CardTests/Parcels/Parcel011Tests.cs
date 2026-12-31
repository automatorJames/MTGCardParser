namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of abilities paid for with mana and the tapping of their source.</summary>
public sealed class Parcel011Tests : CardPlay
{
    /// <summary>Tapped lands, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Island", PlayerId? owner = null)
    {
        var lands = Enumerable.Range(0, count).Select(_ => Put(game, name, owner)).ToArray();
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string cost = "{1}{G}", string type = "Bear") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string cost = "{1}{G}", string type = "Bear") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Hold(Game game, CardDefinition card = null, PlayerId? who = null) => Put(game, card ?? Thing("Held", "{2}", "Enchantment"), who ?? P0, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static CardDefinition Legend(string name, string cost = "{2}", params string[] types) => Thing(name, cost, types.Length > 0 ? types : ["Creature"]) with { Supertypes = ["Legendary"] };

    static CardDefinition Artifact(string name, string cost = "{2}", params string[] subtypes) => Thing(name, cost, "Artifact") with { Subtypes = [.. subtypes] };

    static CardDefinition Robot(string name) => Thing(name, "{2}", "Artifact", "Creature");

    static PlayerId Holder(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static void Attach(Game game, ObjectId what, ObjectId to)
    {
        game.Emit(new Attached(what, to));
        Settle(game);
    }

    static void Kill(Game game, string spell = "Murder") => Cast(game, spell, P1);

    /// <summary>The next turn, of this player, from its untap step on.</summary>
    static void Untaps(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, player);
    }

    static void Declare(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        if (blocks.Length > 0)
            Combat(game, Step.DeclareBlockers, attackers, blocks);
    }

    static void Finish(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        Combat(game, Step.CombatDamage, attackers, blocks);
        Combat(game, Step.EndCombat, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>Their life after a creature attacked and these tried to block it.</summary>
    static int Attacked(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Fight(game, [attacker], [.. blockers.Select(x => (x, attacker))]);
        return Life(game, P1);
    }

    /// <summary>Activates for this mana without looking whether less would do.</summary>
    static void Activate(Game game, ObjectId source, string mana, string text = "")
    {
        Assert.True(Offered(game, source, mana, text), "not offered");
        game.Take(Abilities(game, source).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
    }

    /// <summary>Takes the first action it wants when it has priority, and otherwise answers as another does.</summary>
    sealed class Acting(IDecisionMaker by, Func<GameState, LegalAction, bool> wants) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction action ? DecisionResponse.Choose(Math.Max(0, action.Options.FindIndex(x => wants(state, x)))) : by.Decide(state, decision);
    }

    [Theory]
    [InlineData("Mistrise Village", "Mountain", true, false, "U")]
    [InlineData("Mistrise Village", "Forest", true, false, "U")]
    [InlineData("Mistrise Village", "Forest", false, true, "U")]
    [InlineData("Mistrise Village", "Island", true, true, "U")]
    [InlineData("Realm of Koh", "Island", true, false, "B")]
    [InlineData("Realm of Koh", "Watery Grave", true, true, "B")]
    [InlineData("Realm of Koh", "Swamp", false, true, "B")]
    [InlineData("Chocobo Camp", "Adun Oakenshield", true, false, "G")]
    [InlineData("Chocobo Camp", "Aven Archer", true, true, "G")]
    [InlineData("Barad-dûr", "Adun Oakenshield", true, false, "B")]
    [InlineData("Barad-dûr", "Adun Oakenshield", false, true, "B")]
    [InlineData("Barad-dûr", "Predator, Flagship", true, true, "B")]
    [InlineData("Spymaster's Vault", "Watery Grave", true, false, "B")]
    [InlineData("Spymaster's Vault", "Forest", true, true, "B")]
    [InlineData("Crypt of Agadeem", "Swamp", true, true, "B")]
    [InlineData("Moonring Island", "Island", true, true, "U")]
    [InlineData("Mosswort Bridge", "Forest", true, true, "G")]
    [InlineData("Howltooth Hollow", "Swamp", true, true, "B")]
    [InlineData("Shelldock Isle", "Island", true, true, "U")]
    [InlineData("Hidden Hideout", "Forest", true, true, "")]
    public void A_land_enters_tapped_or_not(string name, string with, bool mine, bool tapped, string makes)
    {
        var game = Start();
        Put(game, with, mine ? P0 : P1);
        var land = PlayLand(game, name);
        Assert.Equal(tapped, Tapped(game, land));
        Assert.Equal(makes, TapsFor(game, land));
    }

    [Theory]
    [InlineData("Hexhaven Dueling Arena", "C")]
    [InlineData("Rix Maadi, Dungeon Palace", "C")]
    [InlineData("Mikokoro, Center of the Sea", "C")]
    [InlineData("Contested Cliffs", "C")]
    [InlineData("Cabal Stronghold", "C")]
    [InlineData("Tomb of the Spirit Dragon", "C")]
    [InlineData("Dragon-Cursed Halls", "C")]
    [InlineData("Basilisk Gate", "C")]
    [InlineData("Baldur's Gate", "C")]
    [InlineData("Trenchpost", "C")]
    [InlineData("Nesting Grounds", "C")]
    [InlineData("Alchemist's Refuge", "C")]
    [InlineData("Winding Canyons", "C")]
    [InlineData("Eiganjo Castle", "W")]
    [InlineData("Prahv, Spires of Order", "C")]
    public void A_land_enters_untapped_and_taps_for(string name, string makes)
    {
        var game = Start();
        var land = PlayLand(game, name);
        Assert.False(Tapped(game, land));
        Assert.Equal(makes, TapsFor(game, land));
    }

    [Theory]
    [InlineData("Bonder's Ornament")]
    [InlineData("Laser Screwdriver")]
    [InlineData("Charisma Bobblehead")]
    [InlineData("Intelligence Bobblehead")]
    [InlineData("Strength Bobblehead")]
    public void An_artifact_for_three_taps_for_any_color(string name)
    {
        var game = Start();
        Assert.Equal("BGRUW", TapsFor(game, Play(game, name, "{3}")));
    }

    [Fact]
    public void Hexhaven_Dueling_Arena_prepares_a_creature_that_attacked()
    {
        var game = Start(new Do("Idle|Bloodline Recollector|Bloodline Recollector // Ancestral Craving|P0"));
        var arena = PlayLand(game, "Hexhaven Dueling Arena");
        Mine(game, name: "Idle");
        var one = Put(game, "Bloodline Recollector // Ancestral Craving");
        Assert.False(Offered(game, arena, "{2}", "attacked"));
        Fight(game, [one]);
        OnlyAsASorcery(game, arena, "{2}", "attacked");
        Assert.False(Game.IsPrepared(game.State.Object(one)));
        Pay(game, arena, "{2}{T}", "attacked");
        Assert.True(Game.IsPrepared(game.State.Object(one)));
        Mana(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == one), P0);
        Settle(game);
        Assert.Equal((3, 17, false), (Hand(game), Life(game), Game.IsPrepared(game.State.Object(one))));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(arena));
        Assert.False(Offered(game, arena, "{2}", "attacked"));
    }

    [Theory]
    [InlineData("Bloodline Recollector // Ancestral Craving", true)]
    [InlineData("Aven Archer", false)]
    [InlineData("Bonecrusher Giant // Stomp", false)]
    public void Hexhaven_Dueling_Arena_prepares_only_what_has_a_prepare_spell(string name, bool prepared)
    {
        var game = Start();
        var arena = Put(game, "Hexhaven Dueling Arena");
        var one = Put(game, name);
        Pay(game, arena, "{4}{T}", "{4}");
        Assert.Equal(prepared, Game.IsPrepared(game.State.Object(one)));
    }

    [Theory]
    [InlineData(true, false, Zone.Battlefield)]
    [InlineData(false, false, Zone.Graveyard)]
    [InlineData(true, true, Zone.Graveyard)]
    public void Mistrise_Village_protects_the_next_spell_of_the_turn(bool used, bool later, Zone zone)
    {
        var game = Start();
        var village = Put(game, "Mistrise Village");
        if (used) Pay(game, village, "{U}{T}");
        if (later) Next(game, P0);
        var first = Cast(game, Bear, settle: false);
        Cast(game, "Counterspell", P1);
        var second = Cast(game, Bear, settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((zone, Zone.Graveyard), (In(game, first), In(game, second)));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Ajani Goldmane", 20, 1)]
    public void Witch_Hunter_pings_a_player_or_planeswalker(string wants, int life, int loyalty)
    {
        var game = Start(new Do("Foe|" + wants));
        var hunter = Play(game, "Witch Hunter", "{2}{W}{W}");
        Foe(game);
        var ajani = Put(game, "Ajani Goldmane", P1);
        var before = Counters(game, ajani, "loyalty");
        Pay(game, hunter, "{T}", "damage");
        Assert.Equal((life, loyalty), (Life(game, P1), before - Counters(game, ajani, "loyalty")));
    }

    [Fact]
    public void Witch_Hunter_returns_an_opponents_creature_to_its_owner()
    {
        var game = Start(new Do("Mine|Borrowed"));
        var hunter = Put(game, "Witch Hunter");
        var mine = Mine(game);
        Assert.False(Offered(game, hunter, "{1}{W}{W}", "return"));
        var borrowed = Mine(game, name: "Borrowed");
        game.Emit(new ControlChanged(borrowed, P1));
        Pay(game, hunter, "{1}{W}{W}{T}", "return");
        Assert.Equal(("Battlefield,Hand", 1, 0), (Zones(game, mine, borrowed), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Shadow_Guildmage_puts_a_creature_of_yours_on_top()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Shadow Guildmage", "{B}");
        Foe(game);
        var mine = Mine(game);
        Pay(game, it, "{U}{T}", "library");
        Assert.Equal(mine, game.P0().Library[0]);
    }

    [Fact]
    public void Shadow_Guildmage_hurts_you_too()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Shadow Guildmage");
        var foe = Foe(game);
        Pay(game, it, "{R}{T}", "damage");
        Assert.Equal((1, 19, 20), (Damage(game, foe), Life(game), Life(game, P1)));
    }

    [Fact]
    public void King_Crab_puts_a_green_creature_on_its_owners_library()
    {
        var game = Start(new Do("Red|Foe"));
        var it = Play(game, "King Crab", "{4}{U}{U}");
        Foe(game, name: "Red", cost: "{R}");
        Assert.False(Offered(game, it, "{1}{U}"));
        var foe = Foe(game);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal(foe, game.P1().Library[0]);
    }

    [Theory]
    [InlineData("Rebel", "{5}", true, true)]
    [InlineData("Rebel", "{6}", true, false)]
    [InlineData("Rebel", "{5}", false, false)]
    [InlineData("Bear", "{5}", true, false)]
    public void Ramosian_Revivalist_returns_a_Rebel_of_five_or_less(string type, string cost, bool mine, bool found)
    {
        var game = Start();
        var it = Play(game, "Ramosian Revivalist", "{3}{W}");
        var card = Grave(game, Creature("Card", type: type, cost: cost), mine ? P0 : P1);
        if (found) Pay(game, it, "{6}{T}");
        else Assert.False(Offered(game, it, "{6}"));
        Assert.Equal(found ? Zone.Battlefield : Zone.Graveyard, In(game, card));
    }

    [Fact]
    public void Ramosian_Revivalist_returns_an_enchantment_too()
    {
        var game = Start();
        var it = Put(game, "Ramosian Revivalist");
        var card = Grave(game, Thing("Rising", "{3}", "Enchantment") with { Subtypes = ["Rebel"] });
        var instant = Grave(game, Thing("Trick", "{1}", "Instant") with { Subtypes = ["Rebel"] });
        Pay(game, it, "{6}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, card, instant));
    }

    [Fact]
    public void Nomad_Mythmaker_takes_their_Aura_for_a_creature_it_can_enchant()
    {
        var game = Start(new Do("Unholy Strength|White Knight|Foe|Mine"));
        var it = Play(game, "Nomad Mythmaker", "{2}{W}");
        Foe(game);
        var (knight, mine) = (Put(game, "White Knight"), Mine(game));
        var aura = Grave(game, Named("Unholy Strength"), P1);
        Pay(game, it, "{W}{T}");
        Assert.Equal((mine, P0, "4/3", "2/2"), (game.State.Object(aura).AttachedTo, Holder(game, aura), PT(game, mine), PT(game, knight)));
    }

    [Fact]
    public void Nomad_Mythmaker_leaves_the_Aura_where_nothing_can_be_enchanted()
    {
        var game = Start(new Do("Unholy Strength|White Knight|Foe"));
        var it = Put(game, "Nomad Mythmaker");
        Put(game, "White Knight");
        Foe(game);
        var aura = Grave(game, Named("Unholy Strength"));
        Pay(game, it, "{W}{T}", settle: false);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, aura));
    }

    [Fact]
    public void Adun_Oakenshield_returns_your_creature_card()
    {
        var game = Start(new Do("Theirs|Spell|Card"));
        var it = Play(game, "Adun Oakenshield", "{B}{R}{G}");
        Grave(game, Creature("Theirs"), P1);
        Grave(game, Thing("Spell", "{2}", "Sorcery"));
        Assert.False(Offered(game, it, "{B}{R}{G}"));
        var card = Grave(game, Creature("Card"));
        Pay(game, it, "{B}{R}{G}{T}");
        Assert.Equal((Zone.Hand, 1), (In(game, card), Hand(game)));
    }

    [Theory]
    [InlineData("Equipment", true)]
    [InlineData("Vehicle", true)]
    [InlineData("Food", false)]
    public void Cid_Freeflier_Pilot_makes_gear_cheaper_and_brings_it_back(string kind, bool gear)
    {
        var game = Start();
        var cid = Play(game, "Cid, Freeflier Pilot", "{1}{W}");
        var held = Hold(game, Artifact("Gear", "{3}", kind));
        Assert.Equal((gear, true), (Castable(game, held, "{2}"), Castable(game, held, "{3}")));
        Assert.False(Castable(game, held, "{1}"));
        var card = Grave(game, Artifact("Old", "{3}", kind));
        if (gear) Pay(game, cid, "{2}{T}");
        else Assert.False(Offered(game, cid, "{2}"));
        Assert.Equal(gear ? Zone.Hand : Zone.Graveyard, In(game, card));
        Assert.True(Has(game, cid, "Flying"));
        Next(game, P1);
        Assert.False(Has(game, cid, "Flying"));
    }

    [Fact]
    public void Razorfin_Abolisher_returns_a_creature_with_any_counter()
    {
        var game = Start(new Do("Foe|Marked"));
        var it = Play(game, "Razorfin Abolisher", "{2}{U}");
        Foe(game);
        var marked = Foe(game, name: "Marked");
        Assert.False(Offered(game, it, "{1}{U}"));
        Count(game, marked, "charge", 1);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal(Zone.Hand, In(game, marked));
    }

    [Fact]
    public void Razorfin_Abolisher_fails_when_the_counter_is_gone()
    {
        var game = Start();
        var it = Put(game, "Razorfin Abolisher");
        var foe = Foe(game);
        Count(game, foe, "charge", 1);
        Pay(game, it, "{1}{U}{T}", settle: false);
        Count(game, foe, "charge", -1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Chrome_Companion_gains_life_each_time_it_taps()
    {
        var game = Start(new Do("Theirs"));
        var it = Play(game, "Chrome Companion", "{2}");
        Fight(game, [it]);
        Assert.Equal((21, 18), (Life(game), Life(game, P1)));
        game.Emit(new Untapped(it));
        Grave(game, Creature("Ours"));
        var card = Grave(game, Creature("Theirs"), P1);
        Assert.False(Offered(game, it, "{1}"));
        Activate(game, it, "{2}");
        Assert.Equal((card, 22, true), (game.P1().Library[^1], Life(game), Tapped(game, it)));
    }

    [Fact]
    public void Cybernetic_Specialist_surveils_and_puts_a_card_of_yours_below()
    {
        var game = Start(new Do("Theirs|Card"));
        var card = Top(game, Creature("Card"));
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Cybernetic Specialist", "{2}");
        Assert.Equal(Zone.Graveyard, In(game, card));
        Pay(game, it, "{1}{T}");
        Assert.Equal(card, game.P0().Library[^1]);
    }

    [Fact]
    public void Portal_of_Sanctuary_returns_a_creature_and_its_Auras_to_their_owners()
    {
        var game = Start(new Do("Foe|Mine"));
        var portal = Play(game, "Portal of Sanctuary", "{2}{U}");
        Foe(game);
        var mine = Mine(game);
        var (pacifism, strength, splitter) = (Put(game, "Pacifism", P1), Put(game, "Holy Strength"), Put(game, "Bonesplitter"));
        foreach (var x in new[] { pacifism, strength, splitter })
            game.Emit(new Attached(x, mine));
        Next(game, P1);
        Assert.False(Offered(game, portal, "{1}"));
        Next(game, P0);
        Pay(game, portal, "{1}{T}");
        Assert.Equal(("Hand,Hand,Hand,Battlefield", 2, 1), (Zones(game, mine, pacifism, strength, splitter), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{G}", true)]
    [InlineData("{U}", true)]
    [InlineData("{R}", false)]
    public void Snow_Hound_goes_home_with_a_green_or_blue_creature(string cost, bool goes)
    {
        var game = Start(new Do("Foe|Mine"));
        var hound = Play(game, "Snow Hound", "{2}{W}");
        Foe(game);
        var mine = Mine(game, cost: cost);
        if (goes) Pay(game, hound, "{1}{T}");
        else Assert.False(Offered(game, hound, "{1}"));
        Assert.Equal(goes ? "Hand,Hand" : "Battlefield,Battlefield", Zones(game, hound, mine));
    }

    [Fact]
    public void Snow_Hound_stays_when_the_other_is_gone()
    {
        var game = Start(new Do("Mine"));
        var hound = Put(game, "Snow Hound");
        var mine = Mine(game);
        Pay(game, hound, "{1}{T}", settle: false);
        Dies(game, mine);
        Assert.Equal("Battlefield,Graveyard", Zones(game, hound, mine));
    }

    [Theory]
    [InlineData(false, Zone.Battlefield)]
    [InlineData(true, Zone.Graveyard)]
    public void Cryptek_brings_back_another_artifact_creature_that_dies_this_turn(bool later, Zone zone)
    {
        var game = Start(new Do("Cryptek|Theirs|Robot"));
        var it = Play(game, "Cryptek", "{3}{B}");
        Put(game, Robot("Theirs"), P1);
        Mine(game);
        Assert.False(Offered(game, it, "{1}{B}"));
        var robot = Put(game, Robot("Robot"), P1);
        game.Emit(new ControlChanged(robot, P0));
        Pay(game, it, "{1}{B}{T}");
        if (later) Next(game, P1);
        Dies(game, robot);
        Assert.Equal((zone, zone == Zone.Battlefield), (In(game, robot), Tapped(game, robot)));
        if (later) return;
        Assert.Equal(P0, Holder(game, robot));
        Dies(game, robot);
        Assert.Equal(Zone.Graveyard, In(game, robot));
    }

    [Theory]
    [InlineData("Wall", 20)]
    [InlineData("Bear", 18)]
    public void Jovens_Tools_leave_only_Walls_to_block(string type, int life)
    {
        var game = Start(new Do("Mine"));
        var tools = Play(game, "Joven's Tools", "{6}");
        var (mine, foe) = (Mine(game), Foe(game, 1, 5, type: type));
        Pay(game, tools, "{4}{T}");
        Assert.Equal(life, Attacked(game, mine, foe));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Assert.Equal(life, Attacked(game, mine, foe));
    }

    [Fact]
    public void Endbringer_wants_colorless_mana_and_untaps_in_their_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Endbringer", zone: Zone.Hand);
        Assert.Equal((false, true), (Castable(game, it, "{B}{B}{B}{B}{B}{B}"), Castable(game, it, "{B}{B}{B}{B}{B}{1}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game);
        Assert.Equal((false, false), (Offered(game, it, "{B}", "attack"), Offered(game, it, "{1}{B}", "draw")));
        Activate(game, it, "", "damage");
        Assert.Equal((1, true), (Damage(game, foe), Tapped(game, it)));
        Untaps(game, P1);
        Assert.False(Tapped(game, it));
        Activate(game, it, "{2}", "draw");
        Assert.Equal((1, true), (Hand(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Endbringer_keeps_a_creature_from_attacking(bool used, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Endbringer");
        var foe = Foe(game);
        Next(game, P1);
        if (used) Activate(game, it, "{1}", "attack");
        Fight(game, [foe]);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Endbringer_keeps_a_creature_from_blocking_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Endbringer");
        var (foe, mine) = (Foe(game, 0, 9), Mine(game));
        Activate(game, it, "{1}", "attack");
        Assert.Equal(18, Attacked(game, mine, foe));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Assert.Equal(18, Attacked(game, mine, foe));
    }

    [Theory]
    [InlineData("{1}{G}", 18)]
    [InlineData("{2}{G}", 20)]
    [InlineData("{G}", 20)]
    public void Droning_Bureaucrats_stop_blockers_of_mana_value_X(string cost, int life)
    {
        var game = Start();
        var it = Play(game, "Droning Bureaucrats", "{3}{W}");
        var mine = Mine(game, cost: "{5}");
        Pay(game, it, "{2}{T}", x: true);
        var foe = Foe(game, 0, 9, cost: cost);
        Assert.Equal(life, Attacked(game, mine, foe));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Assert.Equal(life, Attacked(game, mine, foe));
    }

    [Fact]
    public void Droning_Bureaucrats_stop_your_own_attackers_too()
    {
        var game = Start();
        var it = Put(game, "Droning Bureaucrats");
        var (two, three) = (Mine(game), Mine(game, 3, 3, "Three", "{2}{G}"));
        Pay(game, it, "{2}{T}", x: true);
        Fight(game, [two, three]);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("Eardrum Rattler", "{1}{R}", "{1}", 2)]
    [InlineData("Underfoot Underdogs", "{2}{R}", "{1}", 2)]
    [InlineData("Minamo Sightbender", "{1}{U}", "{3}", 3)]
    public void A_small_creature_cant_be_blocked_even_once_it_has_grown(string name, string cost, string mana, int most)
    {
        var game = Start(new Do("Big|Mine"));
        var it = Play(game, name, cost);
        var big = Mine(game, most + 1, 9, "Big");
        var mine = Mine(game, most, 2);
        Pay(game, it, mana + "{T}", x: name == "Minamo Sightbender");
        Count(game, mine, "+1/+1", 3);
        var wall = Foe(game, 0, 9);
        Fight(game, [big, mine], (wall, mine));
        Assert.Equal(20 - (most + 1) - (most + 3), Life(game, P1));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Assert.Equal(20 - (most + 1) - (most + 3), Attacked(game, mine, wall));
    }

    [Fact]
    public void Eardrum_Rattler_is_for_another_creature_of_yours()
    {
        var game = Start();
        var it = Put(game, "Eardrum Rattler");
        Foe(game);
        Assert.False(Offered(game, it, "{1}"));
        Mine(game, 1, 1);
        Assert.True(Offered(game, it, "{1}"));
    }

    [Fact]
    public void Underfoot_Underdogs_bring_a_Goblin()
    {
        var game = Start(new Do("Foe|Underfoot Underdogs"));
        Foe(game);
        var it = Play(game, "Underfoot Underdogs", "{2}{R}");
        Assert.Equal("1/1 Red Creature Goblin", Looks(game, Assert.Single(Tokens(game)).Id));
        Dies(game, Tokens(game)[0].Id);
        Pay(game, it, "{1}{T}", settle: false);
        Count(game, it, "+1/+1", 2);
        game.Emit(new Untapped(it));
        Assert.Equal(20, Attacked(game, it, Foe(game, 0, 9)));
    }

    /// <summary>Plays a hideaway land over four cards; the one named Hidden is exiled face down, the others go below.</summary>
    static (ObjectId Land, ObjectId Hidden) Hideaway(Game game, string land, CardDefinition card)
    {
        var others = Enumerable.Range(0, 2).Select(x => Top(game, Creature("Other" + x))).ToList();
        var hidden = Top(game, card);
        others.Add(Top(game, Creature("Other2")));
        var it = PlayLand(game, land);
        Assert.Equal((Zone.Exile, true, Zone.Library), (In(game, hidden), game.State.Object(hidden).FaceDown, In(game, others[0])));
        Assert.Equal(others.OrderBy(x => x.Value), game.P0().Library.TakeLast(3).OrderBy(x => x.Value));
        game.Emit(new Untapped(it));
        return (it, hidden);
    }

    [Theory]
    [InlineData(10, Zone.Battlefield)]
    [InlineData(9, Zone.Exile)]
    public void Mosswort_Bridge_wants_total_power_ten(int power, Zone zone)
    {
        var game = Start(new Do("Hidden"));
        var (bridge, hidden) = Hideaway(game, "Mosswort Bridge", Creature("Hidden", cost: "{9}"));
        Foe(game, 9, 9);
        Mine(game, power - 4, 1);
        Mine(game, 4, 1, "Four");
        Pay(game, bridge, "{G}{T}");
        Assert.Equal((zone, zone == Zone.Exile), (In(game, hidden), game.State.Object(hidden).FaceDown));
    }

    [Theory]
    [InlineData(0, true, Zone.Battlefield)]
    [InlineData(1, true, Zone.Exile)]
    [InlineData(0, false, Zone.Exile)]
    public void Howltooth_Hollow_plays_a_hidden_land_when_no_one_holds_a_card(int theirs, bool later, Zone zone)
    {
        var game = Start(new Do("Hidden"));
        var (hollow, hidden) = Hideaway(game, "Howltooth Hollow", Cards.Basic("Island") with { Name = "Hidden" });
        for (var i = 0; i < theirs; i++) Hold(game, who: P1);
        if (later)
        {
            Next(game, P1);
            Next(game, P0);
        }
        Pay(game, hollow, "{B}{T}");
        Assert.Equal(zone, In(game, hidden));
    }

    [Theory]
    [InlineData(10, 11, false)]
    [InlineData(11, 10, false)]
    [InlineData(10, 10, true)]
    public void Cryptolith_Fragment_waits_for_each_players_life(int mine, int theirs, bool turns)
    {
        var game = Start();
        var it = Put(game, "Cryptolith Fragment // Aurora of Emrakul");
        game.Emit(new LifeChanged(P0, mine - 20, "test"));
        game.Emit(new LifeChanged(P1, theirs - 20, "test"));
        Begin(game, Step.Upkeep);
        Assert.Equal(turns, game.State.Object(it).Transformed);
    }

    [Theory]
    [InlineData(20, Zone.Battlefield)]
    [InlineData(21, Zone.Exile)]
    public void Shelldock_Isle_wants_a_library_of_twenty(int left, Zone zone)
    {
        var game = Start(new Do("Hidden"));
        var (isle, hidden) = Hideaway(game, "Shelldock Isle", Creature("Hidden", cost: "{9}"));
        while (Library(game, P1) > left)
            game.MoveToZone(game.P1().Library[0], Zone.Exile);
        Pay(game, isle, "{U}{T}");
        Assert.Equal(zone, In(game, hidden));
    }

    [Theory]
    [InlineData(6, 6)]
    [InlineData(7, 8)]
    public void Scroll_of_Origins_draws_for_seven_cards(int held, int hand)
    {
        var game = Start();
        var scroll = Play(game, "Scroll of Origins", "{2}");
        for (var i = 0; i < held; i++) Hold(game);
        Pay(game, scroll, "{2}{T}");
        Assert.Equal(hand, Hand(game));
    }

    [Fact]
    public void Ertai_Wizard_Adept_counters_a_spell()
    {
        var game = Start(second: new Do("P0"));
        var ertai = Play(game, "Ertai, Wizard Adept", "{2}{U}");
        Assert.False(Offered(game, ertai, "{2}{U}{U}"));
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, ertai, "{2}{U}{U}{T}");
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, bolt)));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Mine", true)]
    [InlineData("Lightning Bolt", "P0", false)]
    [InlineData("Lightning Bolt", "Foe", false)]
    [InlineData("Flame Slash", "Mine", false)]
    [InlineData("Pacifism", "Mine", true)]
    [InlineData("Pacifism", "Foe", false)]
    public void Ring_of_Immortals_guards_your_permanents_from_instants_and_Auras(string spell, string at, bool counters)
    {
        var game = Start(second: new Do(at));
        var ring = Play(game, "Ring of Immortals", "{5}");
        var mine = Mine(game);
        Foe(game);
        Next(game, P1);
        var cast = Cast(game, spell, P1, settle: false);
        if (counters) Pay(game, ring, "{3}{T}");
        else Assert.False(Offered(game, ring, "{3}"));
        Settle(game);
        if (counters) Assert.Equal((Zone.Graveyard, Zone.Battlefield, 0), (In(game, cast), In(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Big_Apple_3_am_makes_a_Rat_and_mana_of_the_chosen_color()
    {
        var game = Start(new Do(says: "Red"));
        var land = PlayLand(game, "Big Apple, 3 a.m.");
        Assert.True(Tapped(game, land));
        Assert.Equal("R", TapsFor(game, land));
        Pay(game, land, "{5}{T}");
        Assert.Equal("1/1 Black Creature Rat", Looks(game, Assert.Single(Tokens(game)).Id));
    }

    [Theory]
    [InlineData("{4}", 2)]
    [InlineData("{6}", 3)]
    public void Orochi_Hatchery_makes_a_Snake_for_each_charge_counter(string mana, int count)
    {
        var game = Start();
        var it = Hold(game, Named("Orochi Hatchery"));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((count, 0), (Counters(game, it, "charge"), game.P0().Pool.Total));
        Pay(game, it, "{5}{T}");
        Assert.Equal(count, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Snake", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Myr_Propagator_makes_another_even_when_it_is_gone(bool dies)
    {
        var game = Start();
        var it = Play(game, "Myr Propagator", "{3}");
        Pay(game, it, "{3}{T}", settle: false);
        if (dies) Dies(game, it);
        Settle(game);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 Colorless Artifact Creature Myr", dies ? Zone.Graveyard : Zone.Battlefield), (Looks(game, token), In(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, token, "{3}{T}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Spirit", 20)]
    [InlineData("Bear", 19)]
    public void Realm_of_Kohs_Spirit_meets_only_Spirits(string type, int life)
    {
        var game = Start();
        var land = Put(game, "Realm of Koh");
        Pay(game, land, "{3}{B}{T}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Colorless Creature Spirit", Looks(game, token));
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game, 1, 5, type: type);
        Assert.Equal(life, Attacked(game, token, foe));
        Next(game, P1);
        if (life == 20) token = Copied(game, land);
        game.Emit(new Untapped(token));
        Fight(game, [foe], (token, foe));
        Assert.Equal(life == 20 ? 20 : 19, Life(game));
    }

    static ObjectId Copied(Game game, ObjectId land)
    {
        game.Emit(new Untapped(land));
        Pay(game, land, "{3}{B}{T}");
        return Tokens(game)[^1].Id;
    }

    [Fact]
    public void Mirrex_makes_colors_only_on_its_first_turn_and_then_Mites()
    {
        var game = Start();
        var mirrex = PlayLand(game, "Mirrex");
        Assert.Equal("BCGRUW", TapsFor(game, mirrex));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("C", TapsFor(game, mirrex));
        Pay(game, mirrex, "{3}{T}");
        var mite = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Colorless Artifact Creature Mite Phyrexian", Looks(game, mite));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [mite]);
        Assert.Equal((19, 1), (Life(game, P1), game.P1().Poison));
        Next(game, P1);
        game.Emit(new Untapped(mite));
        var foe = Foe(game);
        Fight(game, [foe], (mite, foe));
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("Bird", "tap", false, 1)]
    [InlineData("Bird", "use", false, 1)]
    [InlineData("Bird", "pay", false, 1)]
    [InlineData("Bear", "tap", false, 0)]
    [InlineData("Bird", "tap", true, 0)]
    public void Chocobo_Camps_next_Bird_is_stronger(string type, string how, bool later, int counters)
    {
        var game = Start();
        var camp = Put(game, "Chocobo Camp");
        game.Emit(new Untapped(camp));
        var first = Hold(game, Creature("First", type: type, cost: "{G}"));
        if (how != "pay")
        {
            game.TapsForManaByHand = [P0];
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).Single(x => how == "tap" ? x is TapForMana tap && tap.Source == camp : x is ActivateAbility use && use.Source == camp), P0);
            Assert.Equal((1, 0), (game.P0().Pool.Of(Color.Green), game.State.Stack.Count));
            game.TapsForManaByHand = [];
        }
        if (later)
        {
            Next(game, P0);
            Mana(game);
        }
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == first), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, first), Tapped(game, camp)));
        Assert.Equal(counters, Counters(game, first));
        var second = Cast(game, Creature("Second", type: "Bird"));
        Assert.Equal(type == "Bear" ? 1 : 0, Counters(game, second));
    }

    [Fact]
    public void Chocobo_Camps_token_grows_with_each_land_of_yours()
    {
        var game = Start();
        var camp = Put(game, "Chocobo Camp");
        Pay(game, camp, "{2}{G}{G}{T}", "create");
        var bird = Assert.Single(Tokens(game)).Id;
        Assert.Equal("2/2 Green Creature Bird", Looks(game, bird));
        Enter(game, "Forest", P1);
        Assert.Equal("2/2", PT(game, bird));
        PlayLand(game, "Forest");
        Assert.Equal("3/2", PT(game, bird));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bird));
    }

    [Fact]
    public void Serpent_Generators_Snake_poisons_a_player()
    {
        var game = Start();
        var it = Play(game, "Serpent Generator", "{6}");
        Pay(game, it, "{4}{T}");
        var snake = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Colorless Artifact Creature Snake", Looks(game, snake));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [snake]);
        Assert.Equal((19, 1), (Life(game, P1), game.P1().Poison));
        Hit(game, snake, P1, 1, combat: false);
        Assert.Equal((2, 0), (game.P1().Poison, game.P0().Poison));
    }

    [Fact]
    public void Arnim_Zola_waits_for_two_creature_cards()
    {
        var game = Start();
        var it = Play(game, "Arnim Zola, Bio-Fanatic", "{2}{B}");
        Grave(game, Bear);
        Grave(game, Artifact("Rock"));
        Grave(game, Bear, P1);
        Assert.False(Offered(game, it, "{3}"));
        Grave(game, Bear);
        Pay(game, it, "{3}{T}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("2/1 Black Creature Villain", true, true), (Looks(game, token.Id), token.Tapped, Has(game, token.Id, "Menace")));
    }

    [Theory]
    [InlineData(3, 5, Zone.Battlefield, 3)]
    [InlineData(3, 3, Zone.Graveyard, 0)]
    public void Kiku_turns_a_creatures_power_against_it(int power, int toughness, Zone zone, int damage)
    {
        var game = Start(new Do("Foe"));
        var kiku = Play(game, "Kiku, Night's Flower", "{B}{B}");
        var foe = Foe(game, power, toughness);
        Pay(game, kiku, "{2}{B}{B}{T}");
        Assert.Equal((zone, damage), (In(game, foe), Damage(game, foe)));
    }

    [Fact]
    public void Kiku_makes_the_creature_itself_the_source()
    {
        var game = Start(new Do("Deadly Recluse"));
        var kiku = Put(game, "Kiku, Night's Flower");
        var recluse = Put(game, "Deadly Recluse", P1);
        Count(game, recluse, "+0/+1", 5);
        Pay(game, kiku, "{2}{B}{B}{T}");
        Assert.Equal(Zone.Graveyard, In(game, recluse));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Spikeshot_Goblin_deals_its_power_even_when_it_is_gone(bool dies)
    {
        var game = Start(new Do("P1"));
        var goblin = Play(game, "Spikeshot Goblin", "{2}{R}");
        Pay(game, goblin, "{R}{T}", settle: false);
        Count(game, goblin, "+1/+1", dies ? 0 : 2);
        if (dies) Dies(game, goblin);
        Settle(game);
        Assert.Equal(dies ? 19 : 17, Life(game, P1));
        if (dies) return;
        game.Emit(new Untapped(goblin));
        Pay(game, goblin, "{R}{T}", settle: false);
        Dies(game, goblin);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Runebound_Wolf_counts_Wolves_and_Werewolves_once_each()
    {
        var game = Start(new Do("P0"));
        var wolf = Play(game, "Runebound Wolf", "{1}{R}");
        Mine(game, type: "Werewolf");
        Put(game, Creature("Both") with { Subtypes = ["Wolf", "Werewolf"] }, P0);
        Mine(game);
        Foe(game, type: "Wolf");
        Pay(game, wolf, "{3}{R}{T}");
        Assert.Equal((17, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("P1", 18, 0)]
    [InlineData("Ajani Goldmane", 20, 2)]
    public void Vent_Sentinel_counts_your_creatures_with_defender(string at, int life, int loyalty)
    {
        var game = Start(new Do("Foe|" + at));
        var sentinel = Play(game, "Vent Sentinel", "{3}{R}");
        Put(game, "Wall of Air");
        Put(game, "Wall of Air", P1);
        Mine(game);
        Foe(game);
        var ajani = Put(game, "Ajani Goldmane", P1);
        var before = Counters(game, ajani, "loyalty");
        Pay(game, sentinel, "{1}{R}{T}");
        Assert.Equal((life, loyalty, true), (Life(game, P1), before - Counters(game, ajani, "loyalty"), Has(game, sentinel, "Defender")));
    }

    /// <summary>Casts a card face down for {3} and turns it up for its morph cost.</summary>
    static ObjectId Morphed(Game game, string name, string morph)
    {
        var card = Hold(game, Named(name));
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        foreach (var less in TooLittle(morph))
        {
            Pool(game, less);
            Assert.DoesNotContain(game.LegalActions(P0), x => x is TurnFaceUp);
        }
        Pool(game, morph);
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    [Theory]
    [InlineData("Venomspout Brackus", "{6}{G}", "{1}{G}", 5, false)]
    [InlineData("Aven Archer", "{3}{W}{W}", "{2}{W}", 2, true)]
    [InlineData("Ballista Squad", "{3}{W}", "{3}{W}", 3, true)]
    [InlineData("Harpoon Sniper", "{2}{W}", "{W}", 2, true)]
    public void An_archer_hits_an_attacker_or_blocker(string name, string cost, string mana, int damage, bool ground)
    {
        var game = Start(new Do("Idle|Ground|Flier"));
        var it = Play(game, name, cost);
        Mine(game, type: "Merfolk");
        Foe(game, type: "Merfolk", name: "Idle");
        var flier = Put(game, Creature("Flier", 1, 9), P1);
        game.Emit(new CountersChanged(flier, "Flying", 1));
        Next(game, P1);
        Assert.False(Offered(game, it, mana));
        Declare(game, [flier]);
        Pay(game, it, mana + "{T}", x: name == "Ballista Squad");
        Assert.Equal(damage, Damage(game, flier));
        Finish(game, [flier]);
        Next(game, P0);
        var walker = Mine(game, 1, 9, "Walker");
        var blocker = Foe(game, 0, 9, "Ground");
        game.Emit(new Untapped(it));
        Declare(game, [walker], (blocker, walker));
        Assert.Equal(ground, Offered(game, it, mana));
        if (!ground) return;
        Pay(game, it, mana + "{T}", x: name == "Ballista Squad");
        Assert.Equal(damage, Damage(game, blocker));
    }

    [Fact]
    public void Venomspout_Brackus_turns_up_for_its_morph_cost()
    {
        var game = Start();
        Assert.Equal("5/5", PT(game, Morphed(game, "Venomspout Brackus", "{3}{G}{G}")));
    }

    [Fact]
    public void Aven_Archer_flies_over()
    {
        var game = Start();
        Assert.Equal(18, Attacked(game, Put(game, "Aven Archer"), Foe(game)));
    }

    [Fact]
    public void Deadeye_Duelist_pings_an_opponent()
    {
        var game = Start(new Do("P0|Foe"));
        var it = Play(game, "Deadeye Duelist", "{1}{R}");
        Foe(game);
        Pay(game, it, "{1}{T}");
        Assert.Equal((20, 19, true), (Life(game), Life(game, P1), Has(game, it, "Reach")));
    }

    [Fact]
    public void Loki_Laufeyson_copies_the_next_spell_his_power_reaches()
    {
        var game = Start(new Do("P1"));
        var loki = Play(game, "Loki Laufeyson", "{1}{R}");
        Pay(game, loki, "{1}{T}", "copy");
        Cast(game, "Open Fire");
        Assert.Equal(17, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(8, Life(game, P1));
    }

    [Fact]
    public void Loki_Laufeysons_promise_ends_with_the_turn()
    {
        var game = Start(new Do("P1"));
        Pay(game, Put(game, "Loki Laufeyson"), "{1}{T}", "copy");
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(false, "{3}")]
    [InlineData(true, "{4}{R}")]
    public void Loki_Laufeyson_powers_up_once_and_cheaper_on_his_first_turn(bool later, string mana)
    {
        var game = Start();
        var loki = Play(game, "Loki Laufeyson", "{1}{R}");
        if (later) Next(game, P0);
        Pay(game, loki, mana, "power-up");
        Assert.Equal("4/3", PT(game, loki));
        Next(game, P0);
        Assert.False(Offered(game, loki, "{4}{R}", "power-up"));
    }

    [Fact]
    public void Magus_of_the_Disk_enters_tapped_and_destroys_nearly_everything()
    {
        var game = Start();
        var it = Play(game, "Magus of the Disk", "{2}{W}{W}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        var rest = new[] { Foe(game), Mine(game), Put(game, Artifact("Rock"), P1), Put(game, "Glorious Anthem"), Put(game, "Ajani Goldmane", P1), Lands(game, 1)[0] };
        Pay(game, it, "{1}{T}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, [it, .. rest]));
    }

    [Theory]
    [InlineData("Foe", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Glorious Anthem", "Battlefield,Graveyard,Battlefield")]
    public void Ethersworn_Adjudicator_destroys_and_untaps(string wants, string zones)
    {
        var game = Start(new Do("Rock|" + wants));
        var it = Play(game, "Ethersworn Adjudicator", "{4}{U}");
        ObjectId[] rest = [Foe(game), Put(game, "Glorious Anthem", P1), Put(game, Artifact("Rock"), P1)];
        Pay(game, it, "{1}{W}{B}{T}", "destroy");
        Assert.Equal((zones, true), (Zones(game, rest), Has(game, it, "Flying")));
        Pay(game, it, "{2}{U}", "untap");
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Rathi_Assassin_destroys_a_tapped_nonblack_creature()
    {
        var game = Start(new Do("Awake|Black|Foe"));
        var it = Play(game, "Rathi Assassin", "{2}{B}{B}");
        Foe(game, name: "Awake");
        var (black, foe) = (Foe(game, name: "Black", cost: "{B}"), Foe(game));
        game.Emit(new Tapped(black));
        Assert.False(Offered(game, it, "{1}{B}{B}", "destroy"));
        game.Emit(new Tapped(foe));
        Pay(game, it, "{1}{B}{B}{T}", "destroy");
        Assert.Equal("Battlefield,Graveyard", Zones(game, black, foe));
    }

    [Fact]
    public void Rathi_Assassin_finds_a_small_Mercenary()
    {
        var game = Start(new Do("Four|Bear|Three"));
        var it = Put(game, "Rathi Assassin");
        ObjectId[] cards = [Top(game, Creature("Four", type: "Mercenary", cost: "{4}")), Top(game, Creature("Bear", cost: "{1}")), Top(game, Creature("Three", type: "Mercenary", cost: "{3}"))];
        Pay(game, it, "{3}{T}", "search");
        Assert.Equal(("Library,Library,Battlefield", false), (Zones(game, cards), Tapped(game, cards[2])));
    }

    [Fact]
    public void Dwarven_Blastminer_destroys_a_nonbasic_land()
    {
        var game = Start(new Do("Plains|Mirrex"));
        var it = Morphed(game, "Dwarven Blastminer", "{R}");
        Assert.Equal("1/1", PT(game, it));
        Put(game, "Plains", P1);
        Assert.False(Offered(game, it, "{2}{R}"));
        var land = Lands(game, 1, "Mirrex", P1)[0];
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(Zone.Graveyard, In(game, land));
        Play(game, "Dwarven Blastminer", "{1}{R}");
    }

    [Fact]
    public void Chandler_destroys_an_artifact_creature()
    {
        var game = Start(new Do("Foe|Rock|Robot"));
        var it = Play(game, "Chandler", "{4}{R}");
        Foe(game);
        Put(game, Artifact("Rock"), P1);
        Assert.False(Offered(game, it, "{R}{R}{R}"));
        var robot = Put(game, Robot("Robot"), P1);
        Pay(game, it, "{R}{R}{R}{T}");
        Assert.Equal(Zone.Graveyard, In(game, robot));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Battlefield)]
    public void Unliving_Psychopath_kills_what_is_weaker_then_and_later(bool grows, Zone zone)
    {
        var game = Start(new Do("Two|One"));
        var it = Play(game, "Unliving Psychopath", "{2}{B}{B}");
        Foe(game, 2, 2, "Two");
        var one = Foe(game, 1, 1, "One");
        Pay(game, it, "{B}", "gets");
        Assert.Equal("1/3", PT(game, it));
        Assert.False(Offered(game, it, "{B}", "destroy"));
        Pay(game, it, "{B}", "gets");
        Pay(game, it, "{B}{T}", "destroy", settle: false);
        if (grows) Count(game, one, "+1/+1", 1);
        Settle(game);
        Assert.Equal(zone, In(game, one));
        Next(game, P1);
        Assert.Equal("0/4", PT(game, it));
    }

    [Fact]
    public void Predator_Flagship_lifts_a_creature_and_shoots_it()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Predator, Flagship", "{5}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{5}", "destroy"));
        Pay(game, it, "{2}", "gains");
        Assert.True(Has(game, foe, "Flying"));
        Pay(game, it, "{5}{T}", "destroy");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        var other = Foe(game);
        Pay(game, it, "{2}", "gains");
        Next(game, P1);
        Assert.False(Has(game, other, "Flying"));
    }

    [Fact]
    public void Dauthi_Cutthroat_fights_in_the_shadows()
    {
        var game = Start(new Do("Foe|Dauthi Slayer"));
        var it = Play(game, "Dauthi Cutthroat", "{1}{B}");
        var foe = Foe(game);
        Assert.Equal(19, Attacked(game, it, foe));
        game.Emit(new Untapped(it));
        var slayer = Put(game, "Dauthi Slayer", P1);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, slayer));
    }

    [Fact]
    public void Tetsuo_Umezawa_cant_be_the_target_of_Aura_spells()
    {
        var game = Start(second: new Do("Tetsuo Umezawa|Mine"));
        var tetsuo = Play(game, "Tetsuo Umezawa", "{U}{B}{R}");
        Next(game, P1);
        var held = Hold(game, Named("Pacifism"), P1);
        Assert.False(CanCast(game, held, P1));
        var mine = Mine(game);
        var pacifism = Cast(game, "Pacifism", P1);
        Assert.Equal(mine, game.State.Object(pacifism).AttachedTo);
        var moved = Put(game, "Holy Strength");
        Attach(game, moved, tetsuo);
        Assert.Equal(("4/5", Zone.Battlefield), (PT(game, tetsuo), In(game, moved)));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(3, Damage(game, tetsuo));
    }

    [Fact]
    public void Tetsuo_Umezawa_destroys_a_tapped_or_blocking_creature()
    {
        var game = Start(new Do("Idle|Foe|Blocker"));
        var it = Put(game, "Tetsuo Umezawa");
        Foe(game, name: "Idle");
        var (foe, blocker, mine) = (Foe(game), Foe(game, name: "Blocker"), Mine(game));
        Assert.False(Offered(game, it, "{U}{B}{B}{R}"));
        game.Emit(new Tapped(foe));
        Pay(game, it, "{U}{B}{B}{R}{T}");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        game.Emit(new Untapped(it));
        Declare(game, [mine], (blocker, mine));
        Activate(game, it, "{U}{B}{B}{R}");
        Assert.Equal(Zone.Graveyard, In(game, blocker));
    }

    [Fact]
    public void Savaen_Elves_destroy_an_Aura_on_a_land()
    {
        var game = Start(new Do("Holy Strength|Wild Growth"));
        var it = Play(game, "Savaen Elves", "{G}");
        var strength = Put(game, "Holy Strength", P1);
        Attach(game, strength, Foe(game));
        Assert.False(Offered(game, it, "{G}{G}"));
        var growth = Put(game, "Wild Growth", P1);
        Attach(game, growth, Put(game, "Forest", P1));
        Pay(game, it, "{G}{G}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, strength, growth));
    }

    [Fact]
    public void Spear_of_Heliod_strikes_back_at_what_hurt_you()
    {
        var game = Start(new Do("Idle|Foe"));
        var spear = Play(game, "Spear of Heliod", "{1}{W}{W}");
        var (idle, foe, mine) = (Foe(game, name: "Idle"), Foe(game), Mine(game));
        Assert.Equal(("3/3", "2/2"), (PT(game, mine), PT(game, foe)));
        Hit(game, idle, mine, 1);
        Hit(game, idle, P1, 1);
        Assert.False(Offered(game, spear, "{1}{W}{W}"));
        Hit(game, foe, P0, 1);
        Pay(game, spear, "{1}{W}{W}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, idle, foe));
        Hit(game, idle, P0, 1);
        Next(game, P0);
        game.Emit(new Untapped(spear));
        Assert.False(Offered(game, spear, "{1}{W}{W}"));
    }

    [Fact]
    public void Witchs_Mist_destroys_what_was_dealt_damage_this_turn()
    {
        var game = Start(new Do("Fine|Foe"));
        var mist = Play(game, "Witch's Mist", "{2}{B}");
        Foe(game, name: "Fine");
        var foe = Foe(game, 2, 5);
        Assert.False(Offered(game, mist, "{2}{B}"));
        Hit(game, mist, foe, 1);
        game.Emit(new DamageRemovedFrom(foe));
        Pay(game, mist, "{2}{B}{T}");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Hit(game, mist, Foe(game, 2, 5), 1);
        Next(game, P0);
        game.Emit(new Untapped(mist));
        Assert.False(Offered(game, mist, "{2}{B}"));
    }

    [Fact]
    public void Rix_Maadi_makes_each_player_discard()
    {
        var game = Start();
        var land = Put(game, "Rix Maadi, Dungeon Palace");
        for (var i = 0; i < 2; i++)
        {
            Hold(game);
            Hold(game, who: P1);
        }
        OnlyAsASorcery(game, land, "{1}{B}{R}");
        Pay(game, land, "{1}{B}{R}{T}");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void The_Earth_Crystal_makes_green_cheaper_and_doubles_counters_on_yours()
    {
        var game = Start(new Do("Mine|Other"));
        var crystal = Play(game, "The Earth Crystal", "{2}{G}{G}");
        var (green, white) = (Hold(game, Creature("Green", cost: "{2}{G}")), Hold(game, Creature("White", cost: "{2}{W}")));
        Assert.Equal((true, false), (Castable(game, green, "{1}{G}"), Castable(game, white, "{1}{W}")));
        Assert.False(Castable(game, green, "{G}"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Count(game, foe, "+1/+1", 1);
        Pay(game, crystal, "{4}{G}{G}{T}");
        Assert.Equal((2, 2), (Counters(game, mine), Counters(game, other)));
        Cast(game, "Battlegrowth");
        Assert.Equal((4, 1), (Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void The_Earth_Crystal_may_give_one_creature_both_counters()
    {
        var game = Start(new Do("Foe|Mine"));
        var crystal = Put(game, "The Earth Crystal");
        Foe(game);
        var mine = Mine(game);
        Pay(game, crystal, "{4}{G}{G}{T}");
        Assert.Equal(4, Counters(game, mine));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Elvish_Hunter_keeps_a_creature_tapped_for_one_untap_step(bool used, bool ready)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Elvish Hunter", "{1}{G}");
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        if (used) Pay(game, it, "{1}{G}{T}");
        Untaps(game, P1);
        Assert.Equal(ready, !Tapped(game, foe));
        Untaps(game, P0);
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("creature")]
    [InlineData("artifact")]
    [InlineData("land")]
    [InlineData("enchantment")]
    public void Vorel_doubles_each_kind_of_counter(string kind)
    {
        var game = Start(new Do("Thing"));
        var vorel = Play(game, "Vorel of the Hull Clade", "{1}{G}{U}");
        var thing = Put(game, kind switch { "creature" => Creature("Thing"), "artifact" => Artifact("Thing"), "land" => Cards.Basic("Forest") with { Name = "Thing" }, _ => Thing("Thing", "{2}", "Enchantment") }, P1);
        Count(game, thing, "+1/+1", 3);
        Count(game, thing, "charge", 1);
        Pay(game, vorel, "{G}{U}{T}");
        var doubled = kind != "enchantment";
        Assert.Equal((doubled ? 6 : 3, doubled ? 2 : 1), (Counters(game, thing), Counters(game, thing, "charge")));
    }

    [Theory]
    [InlineData(1, 0, 1, 0)]
    [InlineData(2, 1, 1, 1)]
    public void Bonders_Ornament_draws_one_for_each_player_who_has_one(int mine, int theirs, int drawn, int drawnByThem)
    {
        var game = Start();
        var it = Put(game, "Bonder's Ornament");
        for (var i = 1; i < mine; i++) game.Emit(new Tapped(Put(game, "Bonder's Ornament")));
        for (var i = 0; i < theirs; i++) Put(game, "Bonder's Ornament", P1);
        Pay(game, it, "{4}{T}");
        Assert.Equal((drawn, drawnByThem), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Mikokoro_draws_for_each_player()
    {
        var game = Start();
        Pay(game, Put(game, "Mikokoro, Center of the Sea"), "{2}{T}");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P1", 0, 1)]
    public void Xira_Arien_has_a_player_draw(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Xira Arien", "{B}{R}{G}");
        Pay(game, it, "{B}{R}{G}{T}");
        Assert.Equal((mine, theirs, true), (Hand(game), Hand(game, P1), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sundial_of_the_Infinite_ends_the_turn(bool used)
    {
        var game = Start(new Acting(new Do(), (state, x) => used && !state.StackIsEmpty && x is ActivateAbility), new Acting(new Do("P0"), (state, x) => state.Step == Step.Main1 && x is CastSpell));
        var sundial = Play(game, "Sundial of the Infinite", "{2}");
        var forest = Put(game, "Forest");
        Mine(game);
        Put(game, "Mountain", P1);
        for (var i = 0; i < 8; i++) Hold(game, Cards.Basic("Plains"));
        var bolt = Hold(game, Named("Lightning Bolt"), P1);
        game.PlayTurn(P0);
        Assert.Equal(used ? (20, 20, Zone.Exile) : (17, 18, Zone.Graveyard), (Life(game), Life(game, P1), In(game, bolt)));
        Assert.Equal((7, used), (Hand(game), Tapped(game, sundial)));
        Next(game, P1);
        game.Emit(new Untapped(sundial));
        Assert.False(Offered(game, sundial, "{1}"));
        Next(game, P0);
        game.Emit(new Tapped(forest));
        Pay(game, sundial, "{1}{T}");
    }

    [Fact]
    public void Carrion_Beetles_exile_from_one_graveyard()
    {
        var game = Start(new Do("One|Ours|Two|Three|Four"));
        var it = Play(game, "Carrion Beetles", "{B}");
        var ours = Grave(game, Creature("Ours"));
        var theirs = new[] { "One", "Two", "Three", "Four" }.Select(x => Grave(game, Creature(x), P1)).ToArray();
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Graveyard, 3), (In(game, ours), theirs.Count(x => In(game, x) == Zone.Exile)));
    }

    [Theory]
    [InlineData("Skeleton", true)]
    [InlineData("Vampire", true)]
    [InlineData("Zombie", true)]
    [InlineData("Bear", false)]
    public void Undead_Slayer_exiles_the_undead(string type, bool exiled)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Undead Slayer", "{2}{W}");
        Grave(game, Creature("Foe", type: type), P1);
        Assert.False(Offered(game, it, "{W}"));
        var foe = Foe(game, type: type);
        if (exiled) Pay(game, it, "{W}{T}");
        else Assert.False(Offered(game, it, "{W}"));
        Assert.Equal(exiled ? Zone.Exile : Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Giant_Trap_Door_Spider_takes_an_attacker_with_it(bool gone)
    {
        var game = Start(new Do("Idle|Flier|Foe"));
        var it = Play(game, "Giant Trap Door Spider", "{1}{R}{G}");
        var flier = Foe(game, name: "Flier");
        Count(game, flier, "Flying", 1);
        Foe(game, name: "Idle");
        var foe = Foe(game);
        Next(game, P1);
        Declare(game, [flier]);
        Assert.False(Offered(game, it, "{1}{R}{G}"));
        Finish(game, [flier]);
        game.Emit(new Untapped(flier));
        Declare(game, [flier, foe]);
        Pay(game, it, "{1}{R}{G}{T}", settle: false);
        if (gone) Dies(game, foe);
        Settle(game);
        Assert.Equal(gone ? "Battlefield,Graveyard,Battlefield" : "Exile,Exile,Battlefield", Zones(game, it, foe, flier));
    }

    [Fact]
    public void Contested_Cliffs_have_a_Beast_fight()
    {
        var game = Start(new Do("Mine|Beast|Foe"));
        var land = Put(game, "Contested Cliffs");
        Mine(game);
        var foe = Foe(game, 2, 5);
        Assert.False(Offered(game, land, "{R}{G}"));
        var beast = Mine(game, 3, 5, "Beast", type: "Beast");
        Pay(game, land, "{R}{G}{T}");
        Assert.Equal((2, 3), (Damage(game, beast), Damage(game, foe)));
    }

    [Fact]
    public void Riptide_Director_draws_for_each_Wizard_of_yours()
    {
        var game = Start();
        var it = Play(game, "Riptide Director", "{2}{U}{U}");
        Mine(game, type: "Wizard");
        Mine(game);
        Foe(game, type: "Wizard");
        Pay(game, it, "{2}{U}{U}{T}");
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Cabal_Stronghold_counts_only_basic_Swamps_of_yours()
    {
        var game = Start();
        var it = Put(game, "Cabal Stronghold");
        Lands(game, 3, "Swamp");
        Lands(game, 1, "Watery Grave");
        Lands(game, 1);
        Lands(game, 2, "Swamp", P1);
        Pay(game, it, "{3}{T}", "{3}", settle: false, left: 3);
        Assert.Equal((3, 0), (game.P0().Pool.Of(Color.Black), game.State.Stack.Count));
    }

    [Fact]
    public void Crypt_of_Agadeem_counts_black_creature_cards()
    {
        var game = Start();
        var it = Put(game, "Crypt of Agadeem");
        Grave(game, Creature("One", cost: "{B}"));
        Grave(game, Creature("Two", cost: "{1}{B}"));
        Grave(game, Bear);
        Grave(game, Named("Murder"));
        Grave(game, Creature("Theirs", cost: "{B}"), P1);
        Pay(game, it, "{2}{T}", "{2}", settle: false, left: 2);
        Assert.Equal(2, game.P0().Pool.Of(Color.Black));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Vedalken_Shackles_hold_a_creature_while_tapped(bool untap, bool held)
    {
        var game = Start(new Do("Three|Foe", no: untap ? null : "untap"));
        var it = Play(game, "Vedalken Shackles", "{3}");
        Foe(game, 3, 3, "Three");
        var foe = Foe(game);
        Lands(game, 1);
        Lands(game, 5, "Forest");
        Lands(game, 5, "Island", P1);
        Assert.False(Offered(game, it, "{2}"));
        Lands(game, 1);
        Pay(game, it, "{2}{T}");
        Assert.Equal(P0, Holder(game, foe));
        Count(game, foe, "+1/+1", 5);
        Untaps(game, P1);
        Assert.Equal(P0, Holder(game, foe));
        Untaps(game, P0);
        Assert.Equal((held, held ? P0 : P1), (Tapped(game, it), Holder(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vedalken_Shackles_take_nothing_once_untapped_or_the_creature_has_grown(bool untapped)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Vedalken Shackles");
        var foe = Foe(game);
        Lands(game, 2);
        Pay(game, it, "{2}{T}", settle: false);
        if (untapped) game.Emit(new Untapped(it));
        else Count(game, foe, "+1/+1", 1);
        Settle(game);
        Assert.Equal(P1, Holder(game, foe));
    }

    [Fact]
    public void Cytoplast_Manipulator_grafts_a_counter_and_takes_the_creature()
    {
        var game = Start(new Do("Plain|Foe"));
        var plain = Foe(game, name: "Plain");
        var it = Play(game, "Cytoplast Manipulator", "{2}{U}{U}");
        Assert.Equal(("2/2", 2), (PT(game, it), Counters(game, it)));
        var foe = Foe(game);
        Settle(game);
        Assert.Equal(("1/1", 1, 0), (PT(game, it), Counters(game, foe), Counters(game, plain)));
        Pay(game, it, "{U}{T}");
        Assert.Equal((P0, P1), (Holder(game, foe), Holder(game, plain)));
        Count(game, foe, "+1/+1", -1);
        game.Emit(new Untapped(it));
        Next(game, P1);
        Assert.Equal(P0, Holder(game, foe));
        Dies(game, it);
        Assert.Equal(P1, Holder(game, foe));
    }

    [Fact]
    public void Cytoplast_Manipulator_takes_nothing_when_it_left_first()
    {
        var game = Start(new Do("Foe", no: "counter"));
        var it = Put(game, "Cytoplast Manipulator");
        var foe = Foe(game);
        Settle(game);
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{U}{T}", settle: false);
        Dies(game, it);
        Assert.Equal(P1, Holder(game, foe));
    }

    [Theory]
    [InlineData("Creature")]
    [InlineData("Land")]
    [InlineData("Artifact")]
    public void Empress_Galina_takes_a_legendary_permanent_for_good(string type)
    {
        var game = Start(new Do("Foe|Legend"));
        var it = Play(game, "Empress Galina", "{3}{U}{U}");
        Foe(game);
        var legend = Put(game, Legend("Legend", "{2}", type), P1);
        Pay(game, it, "{U}{U}{T}");
        Assert.Equal(P0, Holder(game, legend));
        Dies(game, it);
        Next(game, P1);
        Assert.Equal(P0, Holder(game, legend));
    }

    [Theory]
    [InlineData("P0", 21, 20)]
    [InlineData("P1", 20, 21)]
    public void Mournful_Zombie_gives_a_player_a_life(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Mournful Zombie", "{2}{B}");
        Pay(game, it, "{W}{T}");
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Tomb_of_the_Spirit_Dragon_counts_your_colorless_creatures()
    {
        var game = Start();
        var it = Put(game, "Tomb of the Spirit Dragon");
        Put(game, Robot("Robot"), P0);
        Put(game, Robot("Theirs"), P1);
        Put(game, Artifact("Rock"), P0);
        Mine(game);
        var hidden = Mine(game, name: "Hidden");
        game.Emit(new TurnedFace(hidden, true));
        Pay(game, it, "{2}{T}", "life");
        Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData("{2}{G}", "{3}{T}", 23)]
    [InlineData("{2}{W}", "{1}{T}", 21)]
    public void Oracle_of_Nectars_gains_X_life(string cost, string mana, int life)
    {
        var game = Start();
        var held = Hold(game, Named("Oracle of Nectars"));
        Assert.False(Castable(game, held, "{3}"));
        Assert.True(Castable(game, held, cost));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == held), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, held, mana, x: true);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Barad_dur_amasses_X_once_a_creature_died()
    {
        var game = Start();
        var it = Put(game, "Barad-dûr");
        Assert.False(Offered(game, it, "{4}{B}", "amass"));
        Dies(game, Foe(game));
        Assert.False(Offered(game, it, "{5}", "amass"));
        Pay(game, it, "{4}{B}{T}", "amass", x: true);
        var army = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 Black Creature Army Orc", 2), (Looks(game, army), Counters(game, army)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{B}{T}", "amass", x: true);
        Assert.Equal((1, "3/3"), (Tokens(game).Count, PT(game, army)));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{4}{B}", "amass"));
    }

    [Fact]
    public void Laser_Screwdriver_taps_an_artifact_and_surveils()
    {
        var game = Start(new Do("Foe|Rock"));
        var it = Put(game, "Laser Screwdriver");
        Foe(game);
        var (rock, card) = (Put(game, Artifact("Rock"), P1), Top(game, Creature("Card")));
        Pay(game, it, "{1}{T}", "tap target");
        Assert.True(Tapped(game, rock));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}", "surveil");
        Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Laser_Screwdriver_goads_a_creature(bool used, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Laser Screwdriver");
        var foe = Foe(game);
        if (used) Pay(game, it, "{3}{T}", "goad");
        Next(game, P1);
        Fight(game, []);
        Assert.Equal(life, Life(game));
        Next(game, P0);
        Next(game, P1);
        game.Emit(new Untapped(foe));
        Fight(game, []);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Dragon_Cursed_Halls_give_a_creature_Treasure_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Dragon-Cursed Halls");
        var mine = Mine(game);
        Pay(game, it, "{1}{T}");
        Hit(game, mine, P1, 1, combat: false);
        Assert.Empty(Tokens(game));
        Fight(game, [mine]);
        Assert.Equal("Treasure", Assert.Single(Tokens(game)).Card.Name);
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Chariot_of_the_Sun_lifts_a_creature_and_makes_it_frail()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Chariot of the Sun", "{3}");
        Foe(game);
        var mine = Mine(game, 3, 4);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{2}{T}");
        Assert.Equal(("4/2", true), (PT(game, mine), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.Equal(("4/5", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("Lightning Bolt", "{1}", 17)]
    [InlineData("Open Fire", "{3}", 17)]
    [InlineData("Flame Slash", null, 20)]
    public void Elite_Arcanist_casts_copies_of_the_exiled_instant(string name, string mana, int life)
    {
        var game = Start(new Do(name + "|P1"));
        var card = Hold(game, Named(name));
        var it = Play(game, "Elite Arcanist", "{3}{U}");
        Assert.Equal(mana is null ? Zone.Hand : Zone.Exile, In(game, card));
        if (mana is null)
        {
            Assert.False(Offered(game, it, "{4}"));
            return;
        }
        Pay(game, it, mana + "{T}");
        Assert.Equal((life, Zone.Exile), (Life(game, P1), In(game, card)));
        game.Emit(new Untapped(it));
        Pay(game, it, mana + "{T}");
        Assert.Equal((life - 3, Zone.Exile), (Life(game, P1), In(game, card)));
    }

    [Fact]
    public void Elite_Arcanist_may_exile_nothing()
    {
        var game = Start(new Do(no: "exile", few: true));
        var card = Hold(game, Named("Lightning Bolt"));
        var it = Play(game, "Elite Arcanist", "{3}{U}");
        Assert.Equal((Zone.Hand, false, false), (In(game, card), Offered(game, it), Offered(game, it, "{1}")));
    }

    [Theory]
    [InlineData("Bonesplitter", "{1}", "Colorless Artifact Equipment")]
    [InlineData("Chrome Companion", "{2}", "2/1 Colorless Artifact Creature Dog")]
    public void Prototype_Portal_copies_the_exiled_artifact_for_its_mana_value(string name, string mana, string looks)
    {
        var game = Start();
        Hold(game);
        var card = Hold(game, Named(name));
        var it = Play(game, "Prototype Portal", "{4}");
        Assert.Equal((Zone.Exile, 1), (In(game, card), Hand(game)));
        Pay(game, it, mana + "{T}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((name, looks, Zone.Exile), (token.Card.Name, Looks(game, token.Id), In(game, card)));
    }

    [Fact]
    public void Soul_Foundry_copies_the_exiled_creature_for_its_mana_value()
    {
        var game = Start();
        var it = Play(game, "Soul Foundry", "{4}");
        Assert.False(Offered(game, it, "{4}"));
        it = Put(game, "Soul Foundry", zone: Zone.Hand);
        Hold(game, Named("Aven Archer"));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Pay(game, it, "{5}{T}");
        Assert.Equal("2/2 White Creature Archer Bird Soldier", Looks(game, Assert.Single(Tokens(game)).Id));
    }

    [Fact]
    public void Prototype_Portal_does_nothing_without_an_exiled_card()
    {
        var game = Start();
        Hold(game);
        var it = Play(game, "Prototype Portal", "{4}");
        Assert.Equal((false, false), (Offered(game, it), Offered(game, it, "{4}")));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Hadanas_Climb_turns_with_the_third_counter(int had, bool turns)
    {
        var game = Start(new Do("Foe|Mine"));
        var climb = Play(game, "Hadana's Climb // Winged Temple of Orazca", "{1}{G}{U}");
        Foe(game);
        var mine = Mine(game);
        Count(game, mine, "+1/+1", had);
        Begin(game, Step.BeginCombat);
        Assert.Equal((had + 1, turns), (Counters(game, mine), game.State.Object(climb).Transformed));
        if (!turns)
        {
            Next(game, P1, Step.BeginCombat);
            Assert.Equal(had + 1, Counters(game, mine));
            return;
        }
        Assert.Equal(("Colorless Land", "BGRUW"), (Looks(game, climb), TapsFor(game, climb)));
        Begin(game, Step.Main2);
        Pay(game, climb, "{1}{G}{U}{T}");
        Assert.Equal(("10/10", true), (PT(game, mine), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.Equal(("5/5", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Picard_lends_his_power_to_another()
    {
        var game = Start(new Do("Picard, Leading by Example|Mine"));
        var picard = Play(game, "Picard, Leading by Example", "{1}{W}");
        Assert.False(Offered(game, picard, "{1}"));
        var mine = Mine(game);
        Count(game, picard, "+1/+1", 1);
        OnlyAsASorcery(game, picard, "{1}");
        Pay(game, picard, "{1}{T}");
        Dies(game, picard);
        Assert.Equal("5/5", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, "2/2", 12)]
    [InlineData(false, "1/1", 14)]
    public void Rabble_Rouser_adds_its_power_to_attackers(bool blood, string size, int life)
    {
        var game = Start();
        if (blood) Hit(game, Foe(game), P1, 1);
        else Hit(game, Mine(game, name: "Hurts you"), P0, 1);
        var it = Play(game, "Rabble-Rouser", "{3}{R}");
        Assert.Equal(size, PT(game, it));
        ObjectId[] two = [Mine(game), Mine(game)];
        var home = Mine(game);
        var before = Life(game, P1);
        Declare(game, two);
        Pay(game, it, "{R}{T}");
        Assert.Equal((blood ? "4/2" : "3/2", "2/2"), (PT(game, two[0]), PT(game, home)));
        Finish(game, two);
        Assert.Equal(blood ? 8 : 6, before - Life(game, P1));
        Assert.Equal(blood ? life - 1 : life, Life(game, P1));
    }

    [Fact]
    public void Oviya_Pashiri_builds_a_Construct_as_large_as_your_crowd()
    {
        var game = Start();
        var it = Play(game, "Oviya Pashiri, Sage Lifecrafter", "{G}");
        Foe(game);
        Pay(game, it, "{2}{G}{T}", "servo");
        Assert.Equal("1/1 Colorless Artifact Creature Servo", Looks(game, Assert.Single(Tokens(game)).Id));
        Mine(game);
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{G}{T}", "construct");
        var construct = Tokens(game)[^1].Id;
        Assert.Equal("3/3 Colorless Artifact Creature Construct", Looks(game, construct));
        Mine(game);
        Assert.Equal("3/3", PT(game, construct));
    }

    /// <summary>A second Bobblehead of yours and one of theirs.</summary>
    static ObjectId Bobbleheads(Game game, string name)
    {
        var it = Put(game, name);
        Put(game, Artifact("Head", "{3}", "Bobblehead"), P0);
        Put(game, Artifact("Head", "{3}", "Bobblehead"), P1);
        Put(game, Artifact("Rock"), P0);
        return it;
    }

    [Fact]
    public void Charisma_Bobblehead_makes_a_Soldier_for_each_Bobblehead()
    {
        var game = Start();
        var it = Bobbleheads(game, "Charisma Bobblehead");
        OnlyAsASorcery(game, it, "{4}");
        Pay(game, it, "{4}{T}");
        Assert.Equal(2, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Creature Soldier", Looks(game, x.Id)));
    }

    [Fact]
    public void Intelligence_Bobblehead_draws_for_each_Bobblehead()
    {
        var game = Start();
        Pay(game, Bobbleheads(game, "Intelligence Bobblehead"), "{5}{T}");
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Strength_Bobblehead_puts_a_counter_for_each_Bobblehead()
    {
        var game = Start(new Do("Mine"));
        var it = Bobbleheads(game, "Strength Bobblehead");
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Basilisk_Gate_strengthens_for_each_Gate()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Basilisk Gate");
        Lands(game, 1, "Boros Guildgate");
        Lands(game, 1, "Boros Guildgate", P1);
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal("4/4", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Tromell_proliferates_for_each_nontoken_creature_that_entered()
    {
        var game = Start(new Do("Mine|First"));
        var old = Mine(game);
        Count(game, old, "+1/+1", 1);
        Next(game, P0);
        var it = Play(game, "Tromell, Seymour's Butler", "{2}{G}");
        Assert.Equal(0, Counters(game, it));
        var first = Cast(game, Creature("First"));
        Assert.Equal(1, Counters(game, first));
        Cast(game, "Raise the Alarm");
        Assert.All(Tokens(game), x => Assert.Equal("1/1", PT(game, x.Id)));
        Foe(game);
        Pay(game, it, "{1}{T}");
        Assert.Equal((3, 3), (Counters(game, old), Counters(game, first)));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}");
        Assert.Equal((3, 3), (Counters(game, old), Counters(game, first)));
    }

    [Fact]
    public void Tromell_gives_nothing_to_their_creatures()
    {
        var game = Start();
        Put(game, "Tromell, Seymour's Butler");
        Next(game, P1);
        Assert.Equal(0, Counters(game, Cast(game, Creature("Foe"), P1)));
    }

    [Fact]
    public void Baldurs_Gate_counts_your_other_Gates_in_one_color()
    {
        var game = Start(new Do(says: "red"));
        var it = Put(game, "Baldur's Gate");
        Lands(game, 2, "Boros Guildgate");
        Lands(game, 1, "Boros Guildgate", P1);
        Lands(game, 1);
        Pay(game, it, "{2}{T}", "{2}", settle: false, left: 2);
        Assert.Equal((2, 0), (game.P0().Pool.Of(Color.Red), game.State.Stack.Count));
    }

    [Fact]
    public void Blight_Pile_counts_your_defenders()
    {
        var game = Start();
        var it = Play(game, "Blight Pile", "{1}{B}");
        Put(game, "Wall of Air");
        Put(game, "Wall of Air", P1);
        Mine(game);
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((20, 18, true), (Life(game), Life(game, P1), Has(game, it, "Defender")));
    }

    [Theory]
    [InlineData("P1", 0, 2)]
    [InlineData("P0", 2, 0)]
    public void Coral_Colony_mills_for_your_defenders(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Coral Colony", "{1}{U}");
        Put(game, "Wall of Air");
        Put(game, "Wall of Air", P1);
        Mine(game);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((mine, theirs, true), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, Has(game, it, "Defender")));
    }

    [Fact]
    public void Viridian_Lorebearers_count_their_artifacts()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Viridian Lorebearers", "{3}{G}");
        var mine = Mine(game);
        Put(game, Artifact("Ours"), P0);
        Put(game, Artifact("One"), P1);
        Put(game, Robot("Two"), P1);
        Pay(game, it, "{3}{G}{T}");
        Assert.Equal("4/4", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Font_of_Progress_mills_for_its_oil()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Font of Progress", "{U}");
        Assert.Equal(2, Counters(game, it, "oil"));
        Count(game, it, "oil", 1);
        Pay(game, it, "{3}{T}");
        Assert.Equal((0, 3), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("", 2, 2, 2)]
    [InlineData("target gone", 2, 0, 0)]
    [InlineData("shaman gone", 1, 0, 2)]
    public void Sunflare_Shaman_burns_itself_too(string what, int cards, int itself, int damage)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Sunflare Shaman", "{1}{R}");
        var foe = Foe(game, 2, 9);
        for (var i = 0; i < cards; i++) Grave(game, Creature("Element", type: "Elemental"));
        Grave(game, Bear);
        Grave(game, Creature("Element", type: "Elemental"), P1);
        Count(game, it, "+1/+1", 5);
        Pay(game, it, "{1}{R}{T}", settle: false);
        if (what == "target gone") Dies(game, foe);
        if (what == "shaman gone") Dies(game, it);
        Settle(game);
        Assert.Equal((itself, damage), (Damage(game, it), Damage(game, foe)));
    }

    [Fact]
    public void Pyre_Sledge_Arsonist_counts_what_you_sacrificed_this_turn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Pyre-Sledge Arsonist", "{2}{R}");
        for (var i = 0; i < 2; i++) Pay(game, Put(game, "Mind Stone"), "{1}{T}");
        Pay(game, Put(game, "Mind Stone", P1), "{1}{T}", by: P1);
        Dies(game, Mine(game));
        Pay(game, it, "{1}{T}");
        Assert.Equal(18, Life(game, P1));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}");
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public void Spymasters_Vault_has_a_creature_connive_for_the_dead(int dead, int counters)
    {
        var game = Start(new Do("Foe|Mine|Nonland|Forest"));
        var it = Put(game, "Spymaster's Vault");
        Foe(game);
        var mine = Mine(game);
        for (var i = 0; i < dead; i++) Dies(game, Put(game, Creature("Dead"), i == 0 ? P0 : P1));
        var card = Top(game, Creature("Nonland"));
        var held = Hold(game);
        Pay(game, it, "{B}{T}");
        Assert.Equal((counters, 40 + 1 - dead, 1), (Counters(game, mine), Library(game), Hand(game)));
        Assert.Equal(dead > 0 ? "Hand,Graveyard" : "Hand,Library", Zones(game, held, card));
    }

    [Theory]
    [InlineData(3, 6)]
    [InlineData(0, 0)]
    public void Keening_Stone_doubles_a_graveyard(int had, int then)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Keening Stone", "{6}");
        Grave(game, Bear);
        for (var i = 0; i < had; i++) Grave(game, Bear, P1);
        Pay(game, it, "{5}{T}");
        Assert.Equal((1, then), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Moonring_Island_looks_with_two_blue_permanents()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Moonring Island");
        var (first, second) = (Top(game, Bear, P1), game.P1().Library[1]);
        Mine(game, cost: "{U}");
        Foe(game, cost: "{U}");
        Lands(game, 2);
        Assert.False(Offered(game, it, "{U}"));
        Put(game, Thing("Blue", "{U}", "Enchantment"), P0);
        Assert.False(game.State.Object(first).IsKnownTo(P0));
        Pay(game, it, "{U}{T}");
        Assert.Equal((true, false, false), (game.State.Object(first).IsKnownTo(P0), game.State.Object(first).IsKnownTo(P1), game.State.Object(second).IsKnownTo(P0)));
        Assert.Equal(first, game.P1().Library[0]);
    }

    [Theory]
    [InlineData("Archers' Parapet", "{1}{G}", true)]
    [InlineData("Acolyte of Xathrid", "{B}", false)]
    public void A_life_is_lost_for_a_tap(string name, string cost, bool defender)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, name, cost);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((20, 19, defender), (Life(game), Life(game, P1), Has(game, it, "Defender")));
    }

    [Fact]
    public void Acolyte_of_Xathrid_may_target_you()
    {
        var game = Start(new Do("P0"));
        Pay(game, Put(game, "Acolyte of Xathrid"), "{1}{B}{T}");
        Assert.Equal((19, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Folio_of_Fancies_draws_for_all_mills_and_lifts_the_hand_limit()
    {
        var game = Start();
        var it = Play(game, "Folio of Fancies", "{1}{U}");
        Hold(game, who: P1);
        Pay(game, it, "{4}{T}", "draws", x: true);
        Assert.Equal((2, 3), (Hand(game), Hand(game, P1)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{U}{T}", "mills");
        Assert.Equal((0, 3, 3), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, Hand(game, P1)));
        for (var i = 0; i < 9; i++)
        {
            Hold(game);
            Hold(game, who: P1);
        }
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((11, 12), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Excavated_Wall_mills_you()
    {
        var game = Start();
        var it = Play(game, "Excavated Wall", "{1}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, 0, true), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, Has(game, it, "Defender")));
    }

    [Fact]
    public void Trenchpost_mills_for_each_Locus_of_yours()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Trenchpost");
        Lands(game, 1, "Cloudpost");
        Lands(game, 1, "Cloudpost", P1);
        Lands(game, 1);
        Pay(game, it, "{3}{T}");
        Assert.Equal(2, game.P1().Graveyard.Count);
    }

    [Fact]
    public void Sands_of_Delirium_mill_X_or_all_there_is()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Sands of Delirium", "{3}");
        Pay(game, it, "{4}{T}", x: true);
        Assert.Equal(4, game.P1().Graveyard.Count);
        while (Library(game, P1) > 3)
            game.MoveToZone(game.P1().Library[0], Zone.Graveyard);
        game.Emit(new Untapped(it));
        Pay(game, it, "{5}{T}", x: true);
        Assert.Equal((40, 0, false), (game.P1().Graveyard.Count, Library(game, P1), game.P1().Lost));
    }

    [Theory]
    [InlineData(0, 1, 0, 0, 1)]
    [InlineData(1, 0, 1, 1, 0)]
    public void Nesting_Grounds_move_a_counter_of_your_choice(int first, int leftPlus, int leftCharge, int gotPlus, int gotCharge)
    {
        var game = Start(new Do("Mine|Land", number: first));
        var it = Put(game, "Nesting Grounds");
        var mine = Mine(game);
        var land = Put(game, Cards.Basic("Plains") with { Name = "Land" }, P1);
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "charge", 1);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((leftPlus, leftCharge, gotPlus, gotCharge), (Counters(game, mine), Counters(game, mine, "charge"), Counters(game, land), Counters(game, land, "charge")));
    }

    [Fact]
    public void Leech_Bonder_steals_the_counter_you_choose()
    {
        var game = Start(new Do("Foe|Mine", number: 0));
        var it = Put(game, "Leech Bonder");
        var (foe, mine) = (Foe(game), Mine(game));
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "shield", 1);
        game.Emit(new Tapped(it));
        Activate(game, it, "{U}");
        Assert.Equal((2, 0, 0, 1), (Counters(game, foe), Counters(game, foe, "shield"), Counters(game, mine), Counters(game, mine, "shield")));
    }

    [Theory]
    [InlineData(null, 0, 0, 3, 1)]
    [InlineData(1, 2, 0, 1, 1)]
    [InlineData(0, 3, 0, 0, 1)]
    public void Goldberry_gives_away_one_or_more_counters(int? number, int plus, int charge, int gotPlus, int gotCharge)
    {
        var game = Start(new Do("Mine", number: number));
        var it = Put(game, "Goldberry, River-Daughter");
        var mine = Mine(game);
        Count(game, it, "+1/+1", 3);
        Count(game, it, "charge", 1);
        Pay(game, it, "{U}{T}", "one or more");
        Assert.Equal((plus, charge, gotPlus, gotCharge, 1), (Counters(game, it), Counters(game, it, "charge"), Counters(game, mine), Counters(game, mine, "charge"), Hand(game)));
    }

    [Fact]
    public void Simic_Fluxmage_evolves_and_gives_its_counter_away()
    {
        var game = Start(new Do("Big"));
        var it = Play(game, "Simic Fluxmage", "{2}{U}");
        Cast(game, Creature("Small", 1, 2));
        Next(game, P1);
        Cast(game, Creature("Foe", 9, 9), P1);
        Next(game, P0);
        Assert.Equal(0, Counters(game, it));
        var big = Cast(game, Creature("Big", 1, 3));
        Assert.Equal((1, 0), (Counters(game, it), Counters(game, big)));
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((0, 1), (Counters(game, it), Counters(game, big)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((0, 1), (Counters(game, it), Counters(game, big)));
    }

    [Fact]
    public void Simic_Fluxmage_keeps_its_counter_when_the_target_is_gone()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Simic Fluxmage");
        Count(game, it, "+1/+1", 1);
        var foe = Foe(game);
        Pay(game, it, "{1}{U}{T}", settle: false);
        Dies(game, foe);
        Assert.Equal(1, Counters(game, it));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Walking_Desecration_drives_a_type_to_attack(bool used, int life)
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Walking Desecration", "{2}{B}");
        Next(game, P1);
        var (goblin, bear) = (Foe(game, type: "Goblin"), Foe(game));
        if (used) Pay(game, it, "{B}{T}");
        Fight(game, []);
        Assert.Equal((life, used, false), (Life(game), Tapped(game, goblin), Tapped(game, bear)));
    }

    [Theory]
    [InlineData("{R}", true, 18)]
    [InlineData("{G}", false, 20)]
    [InlineData(null, false, 18)]
    public void Nacatl_Hunt_Pride_forbids_or_forces_a_block(string mana, bool tries, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Nacatl Hunt-Pride", "{5}{W}");
        var (foe, mine) = (Foe(game, 0, 9), Mine(game));
        if (mana is not null) Pay(game, it, mana + "{T}", mana);
        Fight(game, [mine], tries ? [(foe, mine)] : []);
        Assert.Equal(life, Life(game, P1));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Alchemist's Refuge", "{G}{U}", true)]
    [InlineData("Winding Canyons", "{2}", false)]
    public void Spells_as_though_they_had_flash(string name, string mana, bool all)
    {
        var game = Start();
        var it = Put(game, name);
        var (bear, sorcery, land) = (Hold(game, Bear), Hold(game, Named("Flame Slash")), Hold(game, Cards.Basic("Forest")));
        Foe(game);
        Next(game, P1);
        Assert.Equal((false, false), (CanCast(game, bear), CanCast(game, sorcery)));
        Pay(game, it, mana + "{T}");
        Assert.Equal((true, all, false), (CanCast(game, bear), CanCast(game, sorcery), CanCast(game, land)));
        Mana(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, false), (In(game, bear), CanCast(game, Hold(game, Bear, P1), P0)));
        var second = Hold(game, Bear);
        Assert.True(CanCast(game, second));
        Next(game, P1);
        Assert.False(CanCast(game, second));
    }

    [Theory]
    [InlineData(true, "Hand,Battlefield")]
    [InlineData(false, "Hand,Hand")]
    public void Belbes_Portal_brings_creatures_of_the_chosen_type(bool yes, string zones)
    {
        var game = Start(new Do("Other|Gob", says: "Goblin", yes: yes, few: !yes));
        ObjectId[] cards = [Hold(game, Creature("Other")), Hold(game, Creature("Gob", type: "Goblin", cost: "{9}"))];
        var it = Play(game, "Belbe's Portal", "{5}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(zones, Zones(game, cards));
    }

    [Fact]
    public void Kaho_exiles_instants_and_casts_one_of_mana_value_X()
    {
        var game = Start(new Do("Volcanic Hammer|Lightning Bolt|Searing Spear|Open Fire|P1"));
        ObjectId[] cards = [Top(game, "Volcanic Hammer"), Top(game, "Lightning Bolt"), Top(game, "Searing Spear"), Top(game, "Open Fire"), Top(game, "Shock")];
        var kaho = Play(game, "Kaho, Minamo Historian", "{2}{U}{U}");
        Assert.Equal("Library,Exile,Exile,Exile,Library", Zones(game, cards));
        Pay(game, kaho, "{2}{T}", x: true);
        Assert.Equal((17, "Exile,Graveyard,Exile"), (Life(game, P1), Zones(game, cards[1..4])));
        game.Emit(new Untapped(kaho));
        Pay(game, kaho, "{2}{T}", x: true);
        Assert.Equal((17, "Exile,Graveyard,Exile"), (Life(game, P1), Zones(game, cards[1..4])));
    }

    [Theory]
    [InlineData("Flame Slash", true)]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Aven Archer", false)]
    public void Omnispell_Adept_casts_from_the_hand_for_nothing(string name, bool cast)
    {
        var game = Start(new Do(name + "|Foe"));
        var it = Play(game, "Omnispell Adept", "{4}{U}");
        Foe(game, 1, 3);
        var card = Hold(game, Named(name));
        Next(game, P1);
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((cast ? Zone.Graveyard : Zone.Hand, cast ? 0 : 1), (In(game, card), On(game, "Foe", P1)));
    }

    [Theory]
    [InlineData("Tap", false, true)]
    [InlineData("Untap", true, false)]
    public void Tideforce_Elemental_taps_or_untaps_another_and_readies_itself(string says, bool before, bool after)
    {
        var game = Start(new Do("Tideforce Elemental|Foe", says: says));
        var it = Play(game, "Tideforce Elemental", "{2}{U}");
        Assert.False(Offered(game, it, "{U}"));
        var foe = Foe(game);
        if (before) game.Emit(new Tapped(foe));
        Pay(game, it, "{U}{T}");
        Assert.Equal((after, true), (Tapped(game, foe), Tapped(game, it)));
        Enter(game, "Forest", P1);
        Assert.True(Tapped(game, it));
        PlayLand(game, "Forest");
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Haystack", "{1}{W}", "{2}", true)]
    [InlineData("Vodalian Illusionist", "{2}{U}", "{U}{U}", false)]
    public void A_creature_phases_out_until_its_controllers_untap_step(string name, string cost, string mana, bool mine)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, name, cost);
        var target = mine ? Mine(game) : Foe(game);
        if (mine) Foe(game);
        var aura = Put(game, "Holy Strength", P1);
        Attach(game, aura, target);
        game.Emit(new Tapped(target));
        Pay(game, it, mana + "{T}");
        Assert.Equal((true, true), (game.State.Object(target).PhasedOut, game.State.Object(aura).PhasedOut));
        Untaps(game, P1);
        Assert.Equal(mine, game.State.Object(target).PhasedOut);
        if (mine) Untaps(game, P0);
        Assert.Equal((false, false, "3/4", false), (game.State.Object(target).PhasedOut, game.State.Object(aura).PhasedOut, PT(game, target), Tapped(game, target)));
    }

    [Theory]
    [InlineData("Amulet of Kroog", "{2}", "{2}", 1)]
    [InlineData("Conservator", "{4}", "{3}", 2)]
    [InlineData("Panacea", "{4}", "{4}", 2)]
    public void The_next_damage_to_you_is_prevented_once(string name, string cost, string mana, int prevented)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Play(game, name, cost);
        var foe = Foe(game);
        Pay(game, it, mana + "{T}", x: name == "Panacea");
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(20, Life(game));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(20 - (4 - prevented), Life(game));
        game.Emit(new Untapped(it));
        Pay(game, it, mana + "{T}", x: name == "Panacea");
        Next(game, P1);
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(20 - (4 - prevented) - 1, Life(game));
    }

    [Theory]
    [InlineData("Amulet of Kroog", "{2}", 2)]
    [InlineData("Panacea", "{4}", 1)]
    public void Damage_to_a_creature_is_prevented_as_well(string name, string mana, int damage)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, name);
        var mine = Mine(game, 2, 9);
        Pay(game, it, mana + "{T}", x: name == "Panacea");
        Hit(game, Foe(game), mine, 3);
        Assert.Equal(damage, Damage(game, mine));
    }

    [Fact]
    public void Eiganjo_Castle_shields_a_legendary_creature()
    {
        var game = Start(new Do("Mine|Legend"));
        var it = Put(game, "Eiganjo Castle");
        Mine(game);
        Put(game, Legend("Relic", "{2}", "Artifact"), P0);
        Assert.False(Offered(game, it, "{W}"));
        var legend = Put(game, Legend("Legend") with { Toughness = 9 }, P0);
        Pay(game, it, "{W}{T}");
        Hit(game, Foe(game), legend, 3);
        Assert.Equal(1, Damage(game, legend));
        Hit(game, Foe(game), legend, 3);
        Assert.Equal(4, Damage(game, legend));
    }

    [Fact]
    public void Horn_of_Deafening_stills_a_creatures_combat_damage()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Horn of Deafening", "{4}");
        var (foe, other) = (Foe(game), Foe(game, 3, 3, "Other"));
        Next(game, P1);
        Pay(game, it, "{2}{T}");
        Fight(game, [foe, other]);
        Assert.Equal(17, Life(game));
        Hit(game, foe, P0, 2, combat: false);
        Assert.Equal(15, Life(game));
        Next(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal(13, Life(game));
    }

    [Fact]
    public void Benalish_Missionary_stills_a_blocked_creature()
    {
        var game = Start(new Do("Free|Foe"));
        var it = Play(game, "Benalish Missionary", "{W}");
        var (free, foe, mine) = (Foe(game, name: "Free"), Foe(game), Mine(game, 1, 1));
        Next(game, P1);
        Declare(game, [free, foe]);
        Assert.False(Offered(game, it, "{1}{W}"));
        Combat(game, Step.DeclareBlockers, [free, foe], (mine, foe));
        Pay(game, it, "{1}{W}{T}");
        Combat(game, Step.CombatDamage, [free, foe], (mine, foe));
        Assert.Equal((18, Zone.Battlefield, 1), (Life(game), In(game, mine), Damage(game, foe)));
    }

    [Fact]
    public void Cephalid_Illusionist_mills_when_targeted_and_shields_both_ways()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Cephalid Illusionist"));
        var it = Play(game, "Cephalid Illusionist", "{1}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{2}{U}{T}");
        Assert.Empty(game.P0().Graveyard);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((0, 0), (Damage(game, mine), Damage(game, foe)));
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Cast(game, "Giant Growth", P1);
        Assert.Equal((3, 1, "4/4"), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, PT(game, it)));
    }

    [Fact]
    public void Cephalid_Illusionist_mills_for_its_own_ability()
    {
        var game = Start(new Do("Cephalid Illusionist"));
        var it = Put(game, "Cephalid Illusionist");
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal(3, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData("Red", 20)]
    [InlineData("Green", 17)]
    public void Mourners_Shield_stops_a_source_of_the_exiled_cards_color(string color, int life)
    {
        var game = Start(new Do("Card|Lightning Bolt"), new Do("P0"));
        var card = Grave(game, Creature("Card", cost: color == "Red" ? "{R}" : "{G}"), P1);
        var it = Play(game, "Mourner's Shield", "{4}");
        Assert.Equal(Zone.Exile, In(game, card));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(true, 20, 20)]
    [InlineData(false, 17, 15)]
    public void Prahv_stops_all_damage_of_one_source_for_the_turn(bool used, int life, int then)
    {
        var game = Start(new Do("Foe"), new Do("P0"));
        var it = Put(game, "Prahv, Spires of Order");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        if (used) Pay(game, it, "{4}{W}{U}{T}");
        Hit(game, foe, P0, 3);
        Assert.Equal(life, Life(game));
        Hit(game, foe, P0, 2, combat: false);
        var mine = Mine(game, 2, 9);
        Hit(game, foe, mine, 1);
        Assert.Equal((then, used ? 0 : 1), (Life(game), Damage(game, mine)));
        Hit(game, other, P0, 1);
        Assert.Equal(then - 1, Life(game));
        Next(game, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal(then - 2, Life(game));
    }

    [Fact]
    public void Scarecrow_keeps_fliers_off_you()
    {
        var game = Start();
        var it = Play(game, "Scarecrow", "{5}");
        var (flier, foe, mine) = (Put(game, "Wall of Air", P1), Foe(game), Mine(game, 2, 9));
        Pay(game, it, "{6}{T}");
        Hit(game, flier, P0, 2);
        Hit(game, flier, P0, 2, combat: false);
        Assert.Equal(20, Life(game));
        Hit(game, flier, mine, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal((19, 1), (Life(game), Damage(game, mine)));
        Next(game, P1);
        Hit(game, flier, P0, 2);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("shrinks first", 3)]
    [InlineData("shrinks later", 0)]
    public void Godtoucher_shields_a_creature_of_power_five(string what, int damage)
    {
        var game = Start(new Do("Four|Five"));
        var it = Play(game, "Godtoucher", "{3}{G}");
        Mine(game, 4, 9, "Four");
        Assert.False(Offered(game, it, "{1}{W}"));
        var five = Mine(game, 5, 9, "Five");
        Pay(game, it, "{1}{W}{T}", settle: false);
        if (what == "shrinks first") Count(game, five, "-1/-1", 1);
        Settle(game);
        if (what == "shrinks later") Count(game, five, "-1/-1", 1);
        Hit(game, Foe(game), five, 2);
        Hit(game, Foe(game), five, 1);
        Assert.Equal(damage, Damage(game, five));
    }

    [Fact]
    public void Conclave_Guildmage_gives_trample_and_makes_a_Knight()
    {
        var game = Start();
        var it = Play(game, "Conclave Guildmage", "{G}{W}");
        var (mine, foe) = (Mine(game, 5, 5), Foe(game, 2, 2));
        Pay(game, it, "{G}{T}", "trample");
        Assert.Equal((true, false), (Has(game, it, "Trample"), Has(game, foe, "Trample")));
        Assert.Equal(17, Attacked(game, mine, foe));
        game.Emit(new Untapped(it));
        Pay(game, it, "{5}{W}{T}", "create");
        var knight = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 White Green Creature Elf Knight", true, false), (Looks(game, knight), Has(game, knight, "Vigilance"), Has(game, knight, "Trample")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Trample"));
    }

    [Fact]
    public void Paragon_of_Eternal_Wilds_leads_other_green_creatures()
    {
        var game = Start(new Do("Paragon of Eternal Wilds|Red|Foe|Mine"));
        var it = Play(game, "Paragon of Eternal Wilds", "{3}{G}");
        var (red, foe) = (Mine(game, name: "Red", cost: "{R}"), Foe(game));
        Assert.False(Offered(game, it, "{G}"));
        var mine = Mine(game);
        Assert.Equal(("2/2", "2/2", "2/2", "3/3"), (PT(game, it), PT(game, red), PT(game, foe), PT(game, mine)));
        Pay(game, it, "{G}{T}");
        Assert.True(Has(game, mine, "Trample"));
        Next(game, P1);
        Assert.False(Has(game, mine, "Trample"));
    }

    [Fact]
    public void Ravenous_Robots_build_more_and_hurry_the_tokens()
    {
        var game = Start();
        var it = Play(game, "Ravenous Robots", "{1}{R}");
        Cast(game, Bear);
        Assert.Empty(Tokens(game));
        var rock = Cast(game, Artifact("Rock"), settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(("1/1 Colorless Artifact Creature Robot", Zone.Graveyard), (Looks(game, Assert.Single(Tokens(game)).Id), In(game, rock)));
        var token = Tokens(game)[0].Id;
        var mine = Mine(game);
        Pay(game, it, "{R}{T}");
        Assert.Equal((true, false), (Has(game, token, "Haste"), Has(game, mine, "Haste")));
        Fight(game, [token]);
        Assert.Equal(19, Life(game, P1));
        Next(game, P1);
        Assert.False(Has(game, token, "Haste"));
    }

    [Fact]
    public void Hidden_Hideout_gives_lifelink_to_a_creature_with_a_counter()
    {
        var game = Start(new Do("Foe|Plain|Mine"));
        var it = Put(game, "Hidden Hideout");
        Mine(game, name: "Plain");
        Count(game, Foe(game), "+1/+1", 1);
        Assert.False(Offered(game, it, "{2}"));
        var mine = Mine(game);
        Count(game, mine, "charge", 1);
        Pay(game, it, "{2}{T}");
        Fight(game, [mine]);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Lifelink"));
    }

    [Fact]
    public void Lord_of_the_Accursed_makes_all_Zombies_menacing()
    {
        var game = Start();
        var it = Play(game, "Lord of the Accursed", "{2}{B}");
        var (mine, foe, bear) = (Mine(game, type: "Zombie"), Foe(game, type: "Zombie"), Mine(game));
        Assert.Equal(("2/3", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe), PT(game, bear)));
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((true, true, true, false), (Has(game, it, "Menace"), Has(game, mine, "Menace"), Has(game, foe, "Menace"), Has(game, bear, "Menace")));
        Assert.Equal(17, Attacked(game, mine, Foe(game)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Menace"));
    }
}
