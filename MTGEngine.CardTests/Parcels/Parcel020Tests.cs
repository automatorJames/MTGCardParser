namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 020: dice, opening hands, amounts x, creatures that enter as copies, other places to cast from, and damage prevented.</summary>
public sealed class Parcel020Tests : CardPlay
{
    /// <summary>The next die rolled shows <paramref name="number"/>.</summary>
    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    /// <summary>A step as the engine runs it: the untapping, the draw, the triggers.</summary>
    static void Run(Game game, Step step) => Combat(game, step, []);

    /// <summary>Who attacks when the player means just these to.</summary>
    static string Attackers(Game game, params ObjectId[] wanted)
    {
        Combat(game, Step.BeginCombat, wanted);
        Combat(game, Step.DeclareAttackers, wanted);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());
    }

    static string Blockers(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name).Order());
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Names(Game game, Zone zone, PlayerId? of = null) =>
        string.Join(",", game.State.Objects.Values.Where(x => x.Zone == zone && x.Owner == (of ?? P0)).Select(x => x.Card.Name).Order());

    /// <summary>The cards on the bottom of the library, whatever their order.</summary>
    static string Bottom(Game game, int count, PlayerId? of = null) =>
        string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string TopName(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    static void Tops(Game game, params string[] names)
    {
        foreach (var name in names.Reverse()) Top(game, name.StartsWith("Test") ? Creature(name) : Named(name));
    }

    /// <summary>The way a card may be cast for just this mana, or null.</summary>
    static CastSpell Way(Game game, ObjectId card, string mana, Func<CastSpell, bool> which = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (which is null || which(x)));
    }

    static ObjectId CastFor(Game game, ObjectId card, string mana, Func<CastSpell, bool> which = null, PlayerId? by = null, bool settle = true)
    {
        var way = Way(game, card, mana, which, by);
        Assert.True(way is not null, "not castable");
        game.Take(way, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId CastFor(Game game, string card, string mana, Func<CastSpell, bool> which = null) => CastFor(game, Put(game, card, P0, Zone.Hand), mana, which);

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    /// <summary>A game in which <paramref name="holder"/> has just the card for an opening hand, before the first turn.</summary>
    static Game Open(string card, PlayerId? holder = null, IDecisionMaker first = null, IDecisionMaker second = null)
    {
        IDecisionMaker[] agents = [first ?? new Do(), second ?? new Do()];
        var mine = (holder ?? P0) == P0;
        var game = Game.Start([Cards.DeckOf("A", (Named(mine ? card : "Forest"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Named(mine ? "Plains" : card), 1), (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 1, shuffle: false);
        _agents.Add(game, agents);
        return game;
    }

    static void Turn(Game game, PlayerId whose, Step upTo)
    {
        if (game.State.Turn > 0) Run(game, Step.Cleanup);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        foreach (var step in new[] { Step.Untap, Step.Upkeep, Step.Draw, Step.Main1 }.Where(x => x <= upTo))
            Run(game, step);
    }

    static int Artifacts(Game game, string subtype) => Tokens(game).Count(x => Now(game, x.Id).Subtypes.Contains(subtype));

    [Theory]
    [InlineData(1, Zone.Graveyard, "Keep,Test Junk")]
    [InlineData(9, Zone.Graveyard, "Keep,Test Junk")]
    [InlineData(10, Zone.Battlefield, "Keep,Test Junk")]
    [InlineData(19, Zone.Battlefield, "Keep,Test Junk")]
    [InlineData(20, Zone.Battlefield, "Keep")]
    public void Earth_Cult_Elemental_has_the_players_sacrifice_as_the_die_says(int roll, Zone bear, string left)
    {
        var game = Start(new Do("Test Bear"), new Do("Test Junk"));
        var mine = Put(game, Bear, P0);
        Put(game, Creature("Keep"), P1);
        Put(game, Creature("Test Junk"), P1);
        Put(game, Creature("Test Junk"), P1);
        Roll(game, roll);
        var elemental = Play(game, "Earth-Cult Elemental", "{4}{R}{R}");
        Assert.Equal((bear, left, Zone.Battlefield), (In(game, mine), Names(game, Zone.Battlefield, P1), In(game, elemental)));
    }

    [Theory]
    [InlineData(1, "1/1")]
    [InlineData(9, "1/1")]
    [InlineData(10, "2/1")]
    [InlineData(20, "2/1")]
    public void Goblin_Morningstar_brings_a_goblin_that_holds_it_on_a_high_roll(int roll, string looks)
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Roll(game, roll);
        var star = Play(game, "Goblin Morningstar", "{1}{R}");
        var goblin = Assert.Single(Tokens(game)).Id;
        Assert.Equal(($"{looks} Red Creature Goblin", looks == "2/1"), (Looks(game, goblin), Has(game, goblin, "Trample")));
        Pay(game, star, "{1}{R}");
        Assert.Equal(("1/1", "3/2", true), (PT(game, goblin), PT(game, bear), Has(game, bear, "Trample")));
    }

    [Theory]
    [InlineData(1, "Test A", "Forest,Forest")]
    [InlineData(9, "Test A", "Forest,Forest")]
    [InlineData(10, "Test B", "Test A,Test C")]
    [InlineData(20, "Test B", "Test A,Test C")]
    public void Arcane_Investigator_searches_the_room(int roll, string hand, string bottom)
    {
        var game = Start(new Do("Test B"));
        var elf = Play(game, "Arcane Investigator", "{1}{U}");
        Tops(game, "Test A", "Test B", "Test C");
        Roll(game, roll);
        Pay(game, elf, "{5}{U}");
        Assert.Equal((hand, bottom, 42), (Names(game, Zone.Hand), Bottom(game, 2), Library(game)));
    }

    [Theory]
    [InlineData(1, 17, 0, 0)]
    [InlineData(2, 20, 5, 0)]
    [InlineData(9, 20, 5, 0)]
    [InlineData(10, 23, 0, 3)]
    [InlineData(19, 23, 0, 3)]
    public void Treasure_Chest_is_opened_for_what_the_die_says(int roll, int life, int treasures, int cards)
    {
        var game = Start();
        var chest = Play(game, "Treasure Chest", "{3}");
        Roll(game, roll);
        Pay(game, chest, "{4}");
        Assert.Equal((Zone.Graveyard, life, treasures, cards), (In(game, chest), Life(game), Artifacts(game, "Treasure"), Hand(game)));
    }

    [Theory]
    [InlineData("Ornithopter", true, Zone.Battlefield)]
    [InlineData("Ornithopter", false, Zone.Hand)]
    [InlineData("Llanowar Elves", true, Zone.Hand)]
    public void Treasure_Chest_finds_any_card_on_a_20_and_puts_an_artifact_into_play(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(card, yes: yes));
        var chest = Put(game, "Treasure Chest");
        var wanted = Put(game, card, P0, Zone.Library);
        Roll(game, 20);
        Pay(game, chest, "{4}");
        Assert.Equal((zone, 40, 20), (In(game, wanted), Library(game), Life(game)));
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player: var who } && who == P0);
    }

    [Theory]
    [InlineData(1, 20, 0)]
    [InlineData(9, 20, 0)]
    [InlineData(10, 22, 0)]
    [InlineData(19, 22, 0)]
    [InlineData(20, 22, 2)]
    public void Herald_of_Hadar_drains_as_the_die_says(int roll, int life, int treasures)
    {
        var game = Start();
        var herald = Play(game, "Herald of Hadar", "{4}{B}");
        Roll(game, roll);
        Pay(game, herald, "{5}{B}");
        Assert.Equal((18, life, treasures, treasures), (Life(game, P1), Life(game), Artifacts(game, "Treasure"), Tokens(game).Count));
    }

    [Theory]
    [InlineData(1, "Test A,Test B")]
    [InlineData(9, "Test A,Test B")]
    [InlineData(10, "Test C,Test D")]
    [InlineData(19, "Test C,Test D")]
    [InlineData(20, "Forest,Forest,Test D")]
    public void Contact_Other_Plane_scries_before_it_draws(int roll, string hand)
    {
        var game = Start(new Do("Test A|Test B|Test C"));
        Tops(game, "Test A", "Test B", "Test C", "Test D");
        Roll(game, roll);
        Play(game, "Contact Other Plane", "{3}{U}");
        Assert.Equal(hand, Names(game, Zone.Hand));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(19, 2)]
    [InlineData(20, 7)]
    public void Nothic_draws_and_loses_life_as_it_dies(int roll, int cards)
    {
        var game = Start();
        var nothic = Play(game, "Nothic", "{4}{B}");
        Roll(game, roll);
        Dies(game, nothic);
        Assert.Equal((cards, 20 - cards, 0, 20), (Hand(game), Life(game), Hand(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData(1, "2/1", false)]
    [InlineData(9, "2/1", false)]
    [InlineData(10, "3/1", false)]
    [InlineData(19, "3/1", false)]
    [InlineData(20, "5/1", true)]
    public void Lightfoot_Rogue_sneaks_an_attack(int roll, string looks, bool first)
    {
        var game = Start();
        var rogue = Play(game, "Lightfoot Rogue", "{1}{B}");
        Roll(game, roll);
        Assert.Equal("Lightfoot Rogue", Attackers(game, rogue));
        Assert.Equal((looks, true, first), (PT(game, rogue), Has(game, rogue, "Deathtouch"), Has(game, rogue, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("2/1", false, false), (PT(game, rogue), Has(game, rogue, "Deathtouch"), Has(game, rogue, "FirstStrike")));
    }

    [Theory]
    [InlineData("nothing", false)]
    [InlineData("counter", true)]
    [InlineData("my aura", true)]
    [InlineData("their aura", false)]
    [InlineData("their equipment", true)]
    public void Guardians_of_Oboro_let_modified_creatures_attack_in_spite_of_defender(string how, bool attacks)
    {
        var game = Start();
        var guardians = Play(game, "Guardians of Oboro", "{2}{U}");
        var bank = Put(game, "Fog Bank");
        foreach (var id in new[] { guardians, bank })
            if (how == "counter") Count(game, id, "charge", 1);
            else if (how != "nothing") Wear(game, how.EndsWith("aura") ? "Unholy Strength" : "Bonesplitter", id, how.StartsWith("their") ? P1 : P0);
        Assert.True(Has(game, guardians, "Defender"));
        Assert.Equal(attacks ? "Fog Bank,Guardians of Oboro" : "", Attackers(game, guardians, bank));
    }

    [Fact]
    public void Guardians_of_Oboro_do_nothing_for_the_other_player()
    {
        var game = Start();
        Put(game, "Guardians of Oboro");
        var bank = Put(game, "Fog Bank", P1);
        Count(game, bank, "+1/+1", 1);
        Next(game, P1);
        Assert.Equal("", Attackers(game, bank));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Rolling_Stones_let_anyones_walls_attack(int whose)
    {
        var game = Start();
        var player = new PlayerId(whose);
        var wall = Put(game, "Aetherflame Wall", player);
        var other = Put(game, "Guardians of Oboro", player);
        Play(game, "Rolling Stones", "{1}{W}");
        if (whose == 1) Next(game, P1);
        Assert.Equal("Aetherflame Wall", Attackers(game, wall, other));
    }

    [Fact]
    public void Animate_Wall_enchants_a_wall_which_can_attack()
    {
        var game = Start(new Do("Fog Bank"));
        Put(game, Bear, P0);
        var held = Put(game, "Animate Wall", P0, Zone.Hand);
        Assert.False(Castable(game, held, "{W}"));
        var bank = Put(game, "Fog Bank");
        var wall = Put(game, "Aetherflame Wall");
        var aura = Play(game, "Animate Wall", "{W}");
        Assert.Equal(bank, game.State.Object(aura).AttachedTo);
        Assert.Equal("Fog Bank", Attackers(game, bank, wall));
    }

    [Fact]
    public void Aetherflame_Wall_blocks_shadow_and_others()
    {
        var game = Start();
        var wall = Play(game, "Aetherflame Wall", "{1}{R}");
        var bank = Put(game, "Fog Bank");
        var shadow = Put(game, "Dauthi Slayer", P1);
        var bear = Put(game, Bear, P1);
        Pay(game, wall, "{R}");
        Assert.Equal(("1/4", true), (PT(game, wall), Has(game, wall, "Defender")));
        Next(game, P1);
        Assert.Equal("0/4", PT(game, wall));
        Assert.Equal("Aetherflame Wall", Blockers(game, [shadow], (wall, shadow), (bank, shadow)));
        game.Emit(new CombatEnded());
        game.Untap(shadow);
        Assert.Equal("Aetherflame Wall", Blockers(game, [bear], (wall, bear)));
    }

    [Theory]
    [InlineData(0, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Chimil_keeps_your_spells_from_being_countered(int whose, Zone zone)
    {
        var game = Start(new Do("Test Bear"), new Do("Test Bear"));
        Play(game, "Chimil, the Inner Sun", "{6}");
        if (whose == 1) Next(game, P1);
        var bear = Cast(game, Bear, new PlayerId(whose), settle: false);
        var counter = Cast(game, "Counterspell", new PlayerId(1 - whose));
        Assert.Equal((zone, Zone.Graveyard), (In(game, bear), In(game, counter)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Chimil_discovers_5_at_your_end_step(bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Chimil, the Inner Sun");
        Begin(game, Step.End, P1);
        Assert.Equal(40, Library(game));
        Tops(game, "Forest", "Colossal Dreadmaw", "Serra Angel");
        Begin(game, Step.End);
        Assert.Equal((zone, 42, "Colossal Dreadmaw,Forest"), (In(game, game.Find("Serra Angel").Id), Library(game), Bottom(game, 2)));
    }

    [Theory]
    [InlineData("Forest", "Lightning Bolt,Test Bear")]
    [InlineData("Lightning Bolt", "Forest,Test Bear")]
    [InlineData("Test Bear", "Lightning Bolt,Test Bear")]
    public void Entomber_Exarch_picks_a_noncreature_card_to_discard(string wanted, string left)
    {
        var game = Start(new Do(wanted, says: "opponent"));
        Put(game, Bear, P1, Zone.Hand);
        Put(game, "Forest", P1, Zone.Hand);
        Put(game, "Lightning Bolt", P1, Zone.Hand);
        Put(game, Bear, P0, Zone.Graveyard);
        Play(game, "Entomber Exarch", "{2}{B}{B}");
        Assert.Equal((left, ""), (Names(game, Zone.Hand, P1), Names(game, Zone.Hand)));
    }

    [Fact]
    public void Entomber_Exarch_takes_no_creature_and_may_return_one_instead()
    {
        var game = Start(new Do(says: "opponent"));
        var theirs = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Entomber Exarch");
        Assert.Equal(Zone.Hand, In(game, theirs));
        game = Start(new Do(says: "return"));
        theirs = Put(game, Bear, P1, Zone.Hand);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        var mine = Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Entomber Exarch");
        Assert.Equal(("Hand,Hand", "Test Bear"), (Zones(game, theirs, mine), Names(game, Zone.Hand)));
    }

    [Theory]
    [InlineData("Plains", 0, false, true)]
    [InlineData("Plains", 0, true, false)]
    [InlineData("Plains", 1, false, false)]
    [InlineData("Forest", 0, false, false)]
    public void Lashknife_may_be_cast_by_tapping_a_creature_if_you_control_a_plains(string land, int whose, bool tapped, bool offered)
    {
        var game = Start();
        game.Emit(new Tapped(Put(game, land, new PlayerId(whose))));
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe"), P1);
        if (tapped) game.Emit(new Tapped(bear));
        var knife = Put(game, "Lashknife", P0, Zone.Hand);
        Assert.Equal(offered, Way(game, knife, "") is not null);
        if (!offered) return;
        CastFor(game, knife, "");
        Assert.Equal((true, false, true), (Tapped(game, bear), Tapped(game, foe), Has(game, game.State.Object(knife).AttachedTo.Value, "FirstStrike")));
    }

    [Fact]
    public void Lashknife_costs_its_mana_otherwise()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Play(game, "Lashknife", "{1}{W}");
        Assert.Equal((true, false), (Has(game, bear, "FirstStrike"), Tapped(game, bear)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_Rock_Sled_stays_tapped_the_turn_after_it_attacked(bool attacks)
    {
        var game = Start();
        var sled = Play(game, "Goblin Rock Sled", "{1}{R}");
        Assert.Equal("", Attackers(game, sled));
        Put(game, "Mountain", P1);
        if (attacks) Fight(game, [sled]); else game.Emit(new Tapped(sled));
        Assert.Equal((attacks ? 17 : 20, true, true), (Life(game, P1), Tapped(game, sled), Has(game, sled, "Trample")));
        Turn(game, P1, Step.Main1);
        Turn(game, P0, Step.Main1);
        Assert.Equal(attacks, Tapped(game, sled));
        Turn(game, P1, Step.Main1);
        Turn(game, P0, Step.Main1);
        Assert.False(Tapped(game, sled));
    }

    [Theory]
    [InlineData(1, "True,True,False")]
    [InlineData(0, "False,False,True")]
    public void Wars_Toll_taps_all_lands_of_an_opponent_who_taps_one_for_mana(int whose, string tapped)
    {
        var game = Start();
        Play(game, "War's Toll", "{3}{R}");
        ObjectId[] lands = [Put(game, "Plains", P1), Put(game, "Plains", P1), Put(game, "Forest"), Put(game, "Forest")];
        var elves = Put(game, "Llanowar Elves", P1);
        var player = new PlayerId(whose);
        game.TapsForManaByHand = [player];
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<TapForMana>().First(x => x.Source == lands[whose == 1 ? 0 : 2]), player);
        Settle(game);
        Assert.Equal((tapped, false, false), (string.Join(",", lands.Take(3).Select(x => Tapped(game, x))), Tapped(game, lands[3]), Tapped(game, elves)));
    }

    [Theory]
    [InlineData(1, true, "Test A,Test B")]
    [InlineData(1, false, "")]
    [InlineData(0, true, "Test A")]
    public void Wars_Toll_has_all_of_an_opponents_creatures_attack_or_none(int whose, bool any, string attackers)
    {
        var game = Start();
        Put(game, "War's Toll");
        var player = new PlayerId(whose);
        var one = Put(game, Creature("Test A"), player);
        Put(game, Creature("Test B"), player);
        if (whose == 1) Next(game, P1);
        Assert.Equal(attackers, any ? Attackers(game, one) : Attackers(game));
    }

    [Theory]
    [InlineData(true, "Ekundu Cyclops,Test Bear")]
    [InlineData(false, "")]
    public void Ekundu_Cyclops_attacks_along_with_any_other(bool any, string attackers)
    {
        var game = Start();
        Play(game, "Ekundu Cyclops", "{3}{R}");
        var bear = Put(game, Bear, P0);
        Put(game, Creature("Test B"), P0);
        Assert.Equal(attackers, any ? Attackers(game, bear) : Attackers(game));
    }

    [Fact]
    public void Magnetic_Web_draws_marked_creatures_into_attack_and_block()
    {
        var game = Start(new Do("Test Bear"));
        var web = Play(game, "Magnetic Web", "{2}");
        var bear = Put(game, Bear, P0);
        Pay(game, web, "{1}{T}");
        Assert.Equal(1, Counters(game, bear, "magnet"));
        var marked = Put(game, Creature("Marked"), P0);
        Put(game, Creature("Plain"), P0);
        Count(game, marked, "magnet", 1);
        var guard = Put(game, Creature("Guard"), P1);
        Put(game, Creature("Idler"), P1);
        Count(game, guard, "magnet", 1);
        Assert.Equal("", Attackers(game));
        Assert.Equal("Marked,Test Bear", Attackers(game, bear));
        Combat(game, Step.DeclareBlockers, []);
        Assert.Equal("Guard", string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name)));
    }

    [Fact]
    public void Magnetic_Web_leaves_creatures_alone_when_an_unmarked_one_attacks()
    {
        var game = Start();
        Put(game, "Magnetic Web");
        var bear = Put(game, Bear, P0);
        Count(game, Put(game, Creature("Marked"), P0), "magnet", 1);
        Count(game, Put(game, Creature("Guard"), P1), "magnet", 1);
        Assert.Equal("Test Bear", Attackers(game, bear));
        Combat(game, Step.DeclareBlockers, []);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Blocking is not null);
    }

    [Theory]
    [InlineData("Bear", 0, "Reckless Cohort")]
    [InlineData("Ally", 1, "Reckless Cohort")]
    [InlineData("Ally", 0, "")]
    public void Reckless_Cohort_must_attack_unless_you_control_another_ally(string type, int whose, string attackers)
    {
        var game = Start();
        Put(game, Creature("Other", type: type), new PlayerId(whose));
        Play(game, "Reckless Cohort", "{1}{R}");
        Assert.Equal(attackers, Attackers(game));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Bombur_stays_tapped_until_you_have_an_enduring_story(int artifacts, bool tapped)
    {
        var game = Start();
        var bombur = Play(game, "Bombur, Gentle Dreamer", "{2}{R}");
        var things = Enumerable.Range(0, artifacts).Select(_ => Put(game, "Ornithopter")).ToList();
        for (var i = 0; i < 3; i++) Put(game, "Ornithopter", P1);
        Settle(game);
        things.ForEach(x => Dies(game, x));
        game.Emit(new Tapped(bombur));
        Turn(game, P1, Step.Main1);
        Turn(game, P0, Step.Untap);
        Assert.Equal(tapped, Tapped(game, bombur));
    }

    [Theory]
    [InlineData(0, true, "1,0,0")]
    [InlineData(1, true, "0,1,0")]
    [InlineData(0, false, "0,0,0")]
    public void Chancellor_of_the_Tangle_revealed_gives_g_in_your_first_main_phase(int holder, bool yes, string green)
    {
        var player = new PlayerId(holder);
        var game = Open("Chancellor of the Tangle", player, new Do(yes: yes), new Do(yes: yes));
        List<int> made = [];
        foreach (var whose in new[] { P0, P1, player })
        {
            var before = game.Log.Count;
            Turn(game, whose, Step.Main1);
            made.Add(game.Log.Skip(before).OfType<ManaAdded>().Where(x => x.Player == player && x.Color == Color.Green).Sum(x => x.Amount));
        }
        Assert.Equal((green, Zone.Hand), (string.Join(",", made), In(game, game.Find("Chancellor of the Tangle").Id)));
    }

    [Fact]
    public void Chancellor_of_the_Tangle_is_a_creature_with_reach_and_vigilance()
    {
        var game = Start();
        var beast = Play(game, "Chancellor of the Tangle", "{4}{G}{G}{G}");
        Assert.Equal(("6/7", true), (PT(game, beast), Has(game, beast, "Reach")));
        Fight(game, [beast]);
        Assert.Equal((14, false), (Life(game, P1), Tapped(game, beast)));
    }

    [Theory]
    [InlineData(0, true, "Test D", "Test A,Test B,Test C")]
    [InlineData(1, true, "Test D", "Test A,Test B,Test C")]
    [InlineData(0, false, "Test A", "Forest,Forest,Forest")]
    public void Sphinx_of_Foresight_revealed_scries_3_at_your_first_upkeep(int holder, bool yes, string top, string bottom)
    {
        var player = new PlayerId(holder);
        var game = Open("Sphinx of Foresight", player, new Do("Test A|Test B|Test C", yes: yes), new Do("Test A|Test B|Test C", yes: yes));
        foreach (var name in new[] { "Test D", "Test C", "Test B", "Test A" }) Top(game, Creature(name), player);
        if (holder == 1)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal("Test A", TopName(game, P1));
        }
        Turn(game, player, Step.Upkeep);
        Assert.Equal((top, bottom), (TopName(game, player), Bottom(game, 3, player)));
        Turn(game, player, Step.Upkeep);
        Assert.Equal(top, TopName(game, player));
    }

    [Fact]
    public void Sphinx_of_Foresight_in_play_scries_1_in_your_upkeep()
    {
        var game = Start(new Do("Test A|Test B"));
        var sphinx = Play(game, "Sphinx of Foresight", "{2}{U}{U}");
        Tops(game, "Test A", "Test B");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Test A", true), (TopName(game), Has(game, sphinx, "Flying")));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Test B", "Test A"), (TopName(game), Bottom(game, 1)));
    }

    [Theory]
    [InlineData("Test C", "Test C", "Test A,Test B,Test D")]
    [InlineData("none", "Test E", "Test A,Test B,Test C,Test D")]
    public void Devourer_of_Destiny_revealed_keeps_one_of_four_cards(string keep, string top, string exiled)
    {
        var game = Open("Devourer of Destiny", first: new Do(keep, no: keep == "none" ? "top" : null));
        Tops(game, "Test A", "Test B", "Test C", "Test D", "Test E");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((top, exiled), (TopName(game), Names(game, Zone.Exile)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(exiled, Names(game, Zone.Exile));
    }

    [Fact]
    public void Devourer_of_Destiny_exiles_a_colored_permanent_as_it_is_cast()
    {
        var game = Start(new Do("Ornithopter|Llanowar Elves"));
        var thopter = Put(game, "Ornithopter", P1);
        var elves = Put(game, "Llanowar Elves", P1);
        var held = Put(game, "Devourer of Destiny", P0, Zone.Hand);
        Assert.Null(Way(game, held, "{1}{G}{G}{G}{G}{G}{G}"));
        CastFor(game, held, "{2}{G}{G}{G}{G}{G}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        game.ResolveStack();
        Assert.Equal("Battlefield,Exile", Zones(game, thopter, elves));
        Settle(game);
        Assert.Equal("6/6", PT(game, held));
    }

    [Theory]
    [InlineData(0, true, 23, 17)]
    [InlineData(1, true, 17, 23)]
    [InlineData(1, false, 20, 20)]
    public void Chancellor_of_the_Dross_revealed_drains_at_the_very_first_upkeep(int holder, bool yes, int mine, int theirs)
    {
        var game = Open("Chancellor of the Dross", new PlayerId(holder), new Do(yes: yes), new Do(yes: yes));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Chancellor_of_the_Dross_is_a_flier_with_lifelink()
    {
        var game = Start();
        var vampire = Play(game, "Chancellor of the Dross", "{4}{B}{B}{B}");
        var bear = Put(game, Bear, P1);
        Fight(game, [vampire], (bear, vampire));
        Assert.Equal((26, 14), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{1}{W}", "1/3", "")]
    [InlineData("{2}{W}{W}", "2/4", "Prison Barricade")]
    public void Prison_Barricade_can_attack_if_kicked(string mana, string looks, string attackers)
    {
        var game = Start();
        var wall = CastFor(game, "Prison Barricade", mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((looks, true, attackers), (PT(game, wall), Has(game, wall, "Defender"), Attackers(game, wall)));
    }

    [Theory]
    [InlineData("{1}{G}{G}", 2)]
    [InlineData("{5}{G}{G}", 5)]
    public void Ravaging_Riftwurm_stays_three_turns_longer_if_kicked(string mana, int counters)
    {
        var game = Start();
        var wurm = CastFor(game, "Ravaging Riftwurm", mana);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("6/6", counters), (PT(game, wurm), Counters(game, wurm, "time")));
        for (var i = 1; i < counters; i++) Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1), (In(game, wurm), Counters(game, wurm, "time")));
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, wurm));
    }

    [Theory]
    [InlineData("{1}{R}", "3/1", 0, "")]
    [InlineData("{3}{C}{R}", "5/3", 1, "Voidpouncer")]
    public void Voidpouncer_kicked_is_bigger_tramples_and_attacks_at_once(string mana, string looks, int trample, string attackers)
    {
        var game = Start();
        var beast = CastFor(game, "Voidpouncer", mana);
        Assert.Equal(($"{looks} Colorless Creature Eldrazi", trample, trample == 1, trample == 1), (Looks(game, beast), Counters(game, beast, "trample"), Has(game, beast, "Trample"), Has(game, beast, "Haste")));
        Assert.Equal(attackers, Attackers(game, beast));
    }

    [Fact]
    public void Voidpouncer_isnt_kicked_without_colorless_mana()
    {
        var game = Start();
        Assert.Equal("3/1", PT(game, Cast(game, "Voidpouncer")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Kykar_exiles_another_creature_until_the_next_end_step_for_its_owner(int owner)
    {
        var game = Start(new Do("Kykar, Zephyr Awakener|Test Bear", says: "exile"));
        var kykar = Play(game, "Kykar, Zephyr Awakener", "{2}{W}{U}");
        var bear = Put(game, Bear, new PlayerId(owner));
        Give(game, bear, P0);
        Count(game, bear, "+1/+1", 1);
        Cast(game, "Sol Ring");
        Assert.Equal("Exile,Battlefield", Zones(game, bear, kykar));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, "2/2", new PlayerId(owner), true), (In(game, bear), PT(game, bear), game.State.Object(bear).Controller, Has(game, kykar, "Flying")));
    }

    [Fact]
    public void Kykar_brings_a_spirit_for_your_noncreature_spells_only()
    {
        var game = Start(new Do("P1", says: "create"), new Do("P1"));
        Put(game, "Kykar, Zephyr Awakener");
        Cast(game, Bear);
        Cast(game, "Lightning Bolt", P1);
        Assert.Empty(Tokens(game));
        Cast(game, "Lightning Bolt");
        var spirit = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 White Creature Spirit", true), (Looks(game, spirit), Has(game, spirit, "Flying")));
    }

    [Theory]
    [InlineData(0, Zone.Exile)]
    [InlineData(1, Zone.Battlefield)]
    public void Charming_Prince_returns_a_creature_you_own_under_your_control(int owner, Zone zone)
    {
        var game = Start(new Do("Test Bear|Charming Prince", says: "exile"));
        var bear = Put(game, Bear, new PlayerId(owner));
        Give(game, bear, new PlayerId(1 - owner));
        var prince = Play(game, "Charming Prince", "{1}{W}");
        Assert.Equal((zone, Zone.Battlefield), (In(game, bear), In(game, prince)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0), (In(game, bear), game.State.Object(bear).Controller));
    }

    [Theory]
    [InlineData("gain", 23, "Test A")]
    [InlineData("scry", 20, "Test C")]
    public void Charming_Prince_may_gain_life_or_scry(string mode, int life, string top)
    {
        var game = Start(new Do("Test A|Test B|Test C", says: mode));
        Tops(game, "Test A", "Test B", "Test C");
        Cast(game, "Charming Prince");
        Assert.Equal((life, top), (Life(game), TopName(game)));
    }

    [Theory]
    [InlineData("+1/+1", "5/5", Zone.Battlefield, "Test A")]
    [InlineData("exile", "", Zone.Exile, "Test A")]
    [InlineData("scry", "4/4", Zone.Battlefield, "Test B")]
    public void Djinn_of_the_Fountain_does_one_thing_for_your_instant(string mode, string looks, Zone zone, string top)
    {
        var game = Start(new Do("P1|Test A|Test B", says: mode), new Do("P0"));
        var djinn = Play(game, "Djinn of the Fountain", "{4}{U}{U}");
        Tops(game, "Test A", "Test B");
        Cast(game, "Sol Ring");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(("4/4", "Test A", true), (PT(game, djinn), TopName(game), Has(game, djinn, "Flying")));
        Cast(game, "Lightning Bolt");
        Assert.Equal((zone, top), (In(game, djinn), TopName(game)));
        if (looks != "") Assert.Equal(looks, PT(game, djinn));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, djinn));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, djinn));
    }

    [Fact]
    public void Djinn_of_the_Fountain_returns_to_its_owner()
    {
        var game = Start(new Do("P1", says: "exile"));
        var djinn = Put(game, "Djinn of the Fountain", P1);
        Give(game, djinn, P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal(Zone.Exile, In(game, djinn));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, djinn), game.State.Object(djinn).Controller));
    }

    [Fact]
    public void Temur_Battlecrier_makes_your_spells_cheaper_on_your_turn()
    {
        var game = Start();
        Play(game, "Temur Battlecrier", "{G}{U}{R}");
        Put(game, Creature("Four", 4, 1), P0);
        Put(game, Creature("Three", 3, 9), P0);
        Put(game, Creature("Theirs", 9, 9), P1);
        var mine = Put(game, "Contact Other Plane", P0, Zone.Hand);
        var theirs = Put(game, "Contact Other Plane", P1, Zone.Hand);
        Assert.Equal((false, true), (Castable(game, mine, "{U}"), Castable(game, mine, "{1}{U}")));
        Assert.False(Castable(game, theirs, "{2}{U}", P1));
        Next(game, P1);
        Assert.Equal((false, true, false), (Castable(game, mine, "{2}{U}"), Castable(game, mine, "{3}{U}"), Castable(game, theirs, "{2}{U}", P1)));
    }

    [Fact]
    public void Gourmands_Talent_makes_your_artifacts_food_on_your_turn()
    {
        var game = Start();
        Play(game, "Gourmand's Talent", "{G}");
        var thopter = Put(game, "Ornithopter");
        var theirs = Put(game, "Ornithopter", P1);
        Assert.Equal(("0/2 Colorless Artifact Creature Food Thopter", "0/2 Colorless Artifact Creature Thopter"), (Looks(game, thopter), Looks(game, theirs)));
        Next(game, P1);
        Assert.Equal("0/2 Colorless Artifact Creature Thopter", Looks(game, thopter));
        Assert.False(Offered(game, thopter, "{2}"));
        Next(game, P0);
        Pay(game, thopter, "{2}{T}");
        Assert.Equal((23, Zone.Graveyard), (Life(game), In(game, thopter)));
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Gourmands_Talent_levels_up_for_a_raccoon_and_then_counters()
    {
        var game = Start();
        var talent = Put(game, "Gourmand's Talent");
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Bear, P1);
        Assert.False(Offered(game, talent, "{3}{G}", "level 3"));
        OnlyAsASorcery(game, talent, "{2}{G}", "level 2");
        Pay(game, talent, "{2}{G}", "level 2");
        void Gain(PlayerId who) { game.ChangeLife(who, 1, "test"); Settle(game); }
        Gain(P1);
        Assert.Empty(Tokens(game));
        Gain(P0);
        Gain(P0);
        Assert.Equal(("3/3 Green Creature Raccoon", "2/2"), (Looks(game, Assert.Single(Tokens(game)).Id), PT(game, bear)));
        Pay(game, talent, "{3}{G}", "level 3");
        Gain(P0);
        Assert.Equal("2/2", PT(game, bear));
        Next(game, P1);
        Gain(P0);
        Gain(P0);
        Assert.Equal((2, "3/3", "2/2"), (Tokens(game).Count, PT(game, bear), PT(game, foe)));
    }

    [Fact]
    public void Street_Riot_strengthens_your_creatures_on_your_turn()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Bear, P1);
        Play(game, "Street Riot", "{4}{R}");
        Assert.Equal(("3/2", true, "2/2", false), (PT(game, bear), Has(game, bear, "Trample"), PT(game, foe), Has(game, foe, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false, "2/2"), (PT(game, bear), Has(game, bear, "Trample"), PT(game, foe)));
    }

    [Theory]
    [InlineData("{3}{W}", 20)]
    [InlineData("{3}", 18)]
    public void Mite_Overseer_makes_mites_for_mana_or_life_and_strengthens_tokens_on_your_turn(string mana, int life)
    {
        var game = Start();
        var overseer = Play(game, "Mite Overseer", "{3}{W}");
        var bear = Put(game, Bear, P0);
        var theirs = game.CreateCopyToken(Bear, P1);
        Assert.False(Offered(game, overseer, "{2}"));
        Assert.True(Offered(game, overseer, mana));
        game.Take(Abilities(game, overseer).First(), P0);
        Settle(game);
        var mite = Assert.Single(Tokens(game)).Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((life, 0, "2/1 Colorless Artifact Creature Mite Phyrexian", true, true), (Life(game), game.P0().Pool.Total, Looks(game, mite), Has(game, mite, "FirstStrike"), Has(game, overseer, "FirstStrike")));
        Assert.Equal(("4/2", "2/2", false, "2/2", false), (PT(game, overseer), PT(game, bear), Has(game, bear, "FirstStrike"), PT(game, theirs), Has(game, theirs, "FirstStrike")));
        Fight(game, [mite]);
        Assert.Equal((18, 1), (Life(game, P1), game.P1().Poison));
        Next(game, P1);
        Assert.Equal(("1/1", false), (PT(game, mite), Has(game, mite, "FirstStrike")));
        game.Emit(new SummoningSicknessCleared(P1));
        Assert.Equal("Test Bear", Blockers(game, [theirs], (mite, theirs), (bear, theirs)));
    }

    [Theory]
    [InlineData("attack", 17)]
    [InlineData("their spell", 17)]
    [InlineData("my spell", 20)]
    [InlineData("their ability", 20)]
    public void Tectonic_Giant_burns_when_it_attacks_or_an_opponents_spell_targets_it(string what, int life)
    {
        var game = Start(new Do("Tectonic Giant", says: "damage"), new Do("Tectonic Giant"));
        var giant = Play(game, "Tectonic Giant", "{2}{R}{R}");
        if (what == "attack") Attackers(game, giant);
        else if (what == "their ability") Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        else Cast(game, "Giant Growth", what == "my spell" ? P0 : P1);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Tectonic_Giant_lets_you_play_one_of_two_cards_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do("Test B", says: "exile"));
        var giant = Put(game, "Tectonic Giant");
        Tops(game, "Test A", "Test B", "Test C");
        Fight(game, [giant]);
        Assert.Equal(("Test A,Test B", 20 - 3), (Names(game, Zone.Exile), Life(game, P1)));
        var (a, b) = (game.Find("Test A").Id, game.Find("Test B").Id);
        bool May(ObjectId id) => Way(game, id, "{1}{G}") is not null;
        Begin(game, Step.Main2);
        Assert.Equal((false, true), (May(a), May(b)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((false, true), (May(a), May(b)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((false, false), (May(a), May(b)));
    }

    [Fact]
    public void Tectonic_Giant_lets_you_play_a_land_or_a_spell_from_exile_for_its_cost()
    {
        var game = Start(new Do("Mountain", says: "exile"));
        var giant = Put(game, "Tectonic Giant");
        Tops(game, "Mountain", "Test B");
        Fight(game, [giant]);
        var land = game.Find("Mountain").Id;
        Begin(game, Step.Main2);
        Assert.True(CanCast(game, land));
    }

    [Theory]
    [InlineData("Test Foe", "Test Foe")]
    [InlineData("Other", "Other")]
    public void Grenzo_goads_a_creature_of_the_player_hurt(string wanted, string attackers)
    {
        var game = Start(new Do(wanted, says: "goad"));
        Play(game, "Grenzo, Havoc Raiser", "{R}{R}");
        var bear = Put(game, Bear, P0);
        Put(game, Creature("Test Foe"), P1);
        Put(game, Creature("Other"), P1);
        Fight(game, [bear]);
        Next(game, P1);
        Assert.Equal(attackers, Attackers(game));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Next(game, P1);
        Assert.Equal("", Attackers(game));
    }

    [Theory]
    [InlineData("Test Prize", true)]
    [InlineData("Plains", false)]
    public void Grenzo_steals_the_top_card_for_a_turn_with_any_mana(string card, bool castable)
    {
        var game = Start(new Do("P1", says: "exile"));
        Put(game, "Grenzo, Havoc Raiser");
        var top = card == "Plains" ? Top(game, card, P1) : Top(game, Creature(card, cost: "{W}{U}"), P1);
        var bear = Put(game, Bear, P0);
        Fight(game, [bear]);
        Begin(game, Step.Main2);
        Assert.Equal((Zone.Exile, castable), (In(game, top), CanCast(game, top)));
        if (!castable) return;
        Assert.Null(Way(game, top, "{B}"));
        Assert.NotNull(Way(game, top, "{B}{B}"));
        Next(game, P1);
        Next(game, P0);
        Assert.Null(Way(game, top, "{W}{U}"));
        Assert.Equal(Zone.Exile, In(game, top));
    }

    [Fact]
    public void Grenzo_lets_you_cast_the_stolen_card_with_mana_of_another_color()
    {
        var game = Start(new Do(says: "exile"));
        Put(game, "Grenzo, Havoc Raiser");
        var top = Top(game, Creature("Test Prize", cost: "{W}{U}"), P1);
        Fight(game, [Put(game, Bear, P0)]);
        Begin(game, Step.Main2);
        CastFor(game, top, "{B}{B}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, top), game.State.Object(top).Controller));
    }

    [Fact]
    public void Graywaters_Fixer_gives_encore_to_outlaws_in_your_graveyard()
    {
        var game = Start();
        var rogue = Put(game, "Lightfoot Rogue", P0, Zone.Graveyard);
        Assert.False(Offered(game, rogue, "{9}"));
        var fixer = Play(game, "Graywater's Fixer", "{2}{B}{R}");
        var elf = Put(game, "Arcane Investigator", P0, Zone.Graveyard);
        var theirs = Put(game, "Lightfoot Rogue", P1, Zone.Graveyard);
        Assert.Equal((false, false, false), (Offered(game, elf, "{9}"), Offered(game, theirs, "{9}"), Offered(game, theirs, "{9}", by: P1)));
        OnlyAsASorcery(game, rogue, "{2}");
        Pay(game, rogue, "{2}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, "Lightfoot Rogue", true), (In(game, rogue), token.Card.Name, Has(game, token.Id, "Haste")));
        Assert.Equal("Lightfoot Rogue", Attackers(game));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, fixer)));
    }

    [Fact]
    public void Glamdring_makes_instants_and_sorceries_cheaper_by_the_bearers_power()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var sword = Play(game, "Glamdring, Foe-hammer // Gleam of Death", "{2}");
        var instant = Put(game, "Contact Other Plane", P0, Zone.Hand);
        var creature = Put(game, "Djinn of the Fountain", P0, Zone.Hand);
        Assert.False(Castable(game, instant, "{2}{U}"));
        Pay(game, sword, "{2}");
        Assert.Equal((false, true, false), (Castable(game, instant, "{U}"), Castable(game, instant, "{1}{U}"), Castable(game, creature, "{3}{U}{U}")));
        Count(game, bear, "+1/+1", 5);
        Assert.Equal((true, false), (Castable(game, instant, "{U}"), Castable(game, instant, "{7}")));
    }

    [Fact]
    public void Gleam_of_Death_mills_six_for_the_instants_and_sorceries_and_leaves_the_sword_to_cast()
    {
        var game = Start();
        Tops(game, "Lightning Bolt", "Test A", "Divination", "Forest", "Sol Ring", "Lightning Bolt", "Divination");
        var card = CastFor(game, "Glamdring, Foe-hammer // Gleam of Death", "{3}{U}", x => x.Alternative != -1);
        Assert.Equal((Zone.Exile, "Divination,Lightning Bolt,Lightning Bolt", "Forest,Sol Ring,Test A", "Divination"), (In(game, card), Names(game, Zone.Hand), Names(game, Zone.Graveyard), TopName(game)));
        CastFor(game, card, "{2}");
        Assert.Equal((Zone.Battlefield, "Colorless Artifact Equipment"), (In(game, card), Looks(game, card)));
    }

    [Theory]
    [InlineData(1, 2, 3)]
    [InlineData(0, 0, 0)]
    public void Custodi_Soulbinders_have_a_counter_for_each_other_creature_and_spend_them_for_spirits(int mine, int theirs, int counters)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Put(game, Bear, P0);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        var cleric = Play(game, "Custodi Soulbinders", "{3}{W}");
        if (counters == 0)
        {
            Assert.Equal(Zone.Graveyard, In(game, cleric));
            return;
        }
        Assert.Equal((counters, "3/3"), (Counters(game, cleric), PT(game, cleric)));
        Pay(game, cleric, "{2}{W}");
        var spirit = Assert.Single(Tokens(game)).Id;
        Assert.Equal((2, "1/1 White Creature Spirit", true), (Counters(game, cleric), Looks(game, spirit), Has(game, spirit, "Flying")));
    }

    [Fact]
    public void Nighthowler_counts_the_creature_cards_in_all_graveyards()
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        var horror = Play(game, "Nighthowler", "{1}{B}{B}");
        Assert.Equal("2/2 Black Creature Enchantment Horror", Looks(game, horror));
        Put(game, Bear, P1, Zone.Graveyard);
        Assert.Equal("3/3", PT(game, horror));
    }

    [Fact]
    public void Nighthowler_bestowed_strengthens_the_creature_and_stays_when_it_dies()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        var horror = Put(game, "Nighthowler", P0, Zone.Hand);
        Assert.Null(Way(game, horror, "{1}{B}{B}", x => x.Alternative != -1));
        CastFor(game, horror, "{2}{B}{B}", x => x.Alternative != -1);
        Assert.Equal((bear, "4/4", false), (game.State.Object(horror).AttachedTo, PT(game, bear), Now(game, horror).Types.Contains("Creature")));
        Dies(game, bear);
        Assert.Equal((Zone.Battlefield, "3/3 Black Creature Enchantment Horror"), (In(game, horror), Looks(game, horror)));
    }

    [Fact]
    public void Wreath_of_Geists_counts_the_creature_cards_in_its_controllers_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        for (var i = 0; i < 2; i++) Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Play(game, "Wreath of Geists", "{G}");
        Assert.Equal("4/4", PT(game, foe));
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Knowledge_Is_Power_counts_the_cards_you_drew_this_turn()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Bear, P1);
        game.Draw(P0, 2);
        game.Draw(P1, 1);
        Play(game, "Knowledge Is Power", "{3}{W}{U}");
        Assert.Equal(("4/4", "2/2"), (PT(game, bear), PT(game, foe)));
        game.Draw(P0, 1);
        Assert.Equal("5/5", PT(game, bear));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bear));
    }

    [Fact]
    public void Hancock_strengthens_other_zombies_and_mutants_for_each_counter_on_him()
    {
        var game = Start();
        var hancock = Play(game, "Hancock, Ghoulish Mayor", "{2}{B}");
        var zombie = Put(game, Creature("Zombie", type: "Zombie"), P0);
        var mutant = Put(game, Creature("Mutant", type: "Mutant"), P0);
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Zombie", type: "Zombie"), P1);
        Assert.Equal("2/2", PT(game, zombie));
        Count(game, hancock, "charge", 2);
        Count(game, hancock, "+1/+1", 1);
        Assert.Equal(("5/5", "5/5", "2/2", "2/2", "3/2"), (PT(game, zombie), PT(game, mutant), PT(game, bear), PT(game, foe), PT(game, hancock)));
    }

    [Fact]
    public void Hancock_comes_back_once()
    {
        var game = Start();
        var hancock = Put(game, "Hancock, Ghoulish Mayor");
        Dies(game, hancock);
        Assert.Equal((Zone.Battlefield, "3/2"), (In(game, hancock), PT(game, hancock)));
        Dies(game, hancock);
        Assert.Equal(Zone.Graveyard, In(game, hancock));
    }

    [Fact]
    public void Disturbing_Conversion_counts_the_graveyard_of_the_creatures_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Put(game, Bear, P0, Zone.Graveyard);
        Next(game, P1);
        Play(game, "Disturbing Conversion", "{1}{U}");
        Assert.Equal((38, 38, "7/9"), (Library(game), Library(game, P1), PT(game, foe)));
        Put(game, Bear, P1, Zone.Graveyard);
        Assert.Equal("6/9", PT(game, foe));
        Give(game, foe, P0);
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal("5/9", PT(game, foe));
    }

    [Fact]
    public void Fear_of_Death_counts_your_own_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        for (var i = 0; i < 4; i++) Put(game, Bear, P1, Zone.Graveyard);
        Play(game, "Fear of Death", "{1}{U}");
        Assert.Equal((38, 40, "7/9"), (Library(game), Library(game, P1), PT(game, foe)));
    }

    [Fact]
    public void Meishin_weakens_all_creatures_by_your_hand()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        Put(game, Bear, P1, Zone.Hand);
        Play(game, "Meishin, the Mind Cage", "{4}{U}{U}{U}");
        Assert.Equal("5/5", PT(game, foe));
        for (var i = 0; i < 3; i++) Put(game, Bear, P0, Zone.Hand);
        Assert.Equal(("-1/2", "2/5"), (PT(game, bear), PT(game, foe)));
    }

    [Fact]
    public void Kagemaros_Clutch_shrinks_the_creature_by_your_hand()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        for (var i = 0; i < 2; i++) Put(game, Bear, P0, Zone.Hand);
        for (var i = 0; i < 4; i++) Put(game, Bear, P1, Zone.Hand);
        Play(game, "Kagemaro's Clutch", "{3}{B}");
        Assert.Equal("3/3", PT(game, foe));
        for (var i = 0; i < 3; i++) Put(game, Bear, P0, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Ezzaroot_Channeler_makes_creatures_cheaper_by_the_life_gained_this_turn()
    {
        var game = Start();
        var treefolk = Play(game, "Ezzaroot Channeler", "{5}{G}");
        var creature = Put(game, "Colossal Dreadmaw", P0, Zone.Hand);
        var instant = Put(game, "Contact Other Plane", P0, Zone.Hand);
        Assert.False(Castable(game, creature, "{3}{G}{G}"));
        Pay(game, treefolk, "{T}");
        game.ChangeLife(P0, -5, "test");
        game.ChangeLife(P1, 5, "test");
        Assert.Equal((17, true), (Life(game), Has(game, treefolk, "Reach")));
        Assert.Equal((false, true, false), (Castable(game, creature, "{1}{G}{G}"), Castable(game, creature, "{2}{G}{G}"), Castable(game, instant, "{2}{U}")));
        Next(game, P1);
        Next(game, P0);
        Assert.False(Castable(game, creature, "{3}{G}{G}"));
    }

    [Theory]
    [InlineData(0, "{3}{W}{W}")]
    [InlineData(1, "{1}{W}{W}")]
    [InlineData(2, "{W}{W}")]
    public void Daybreak_Chimera_costs_less_for_devotion_to_white(int angels, string mana)
    {
        var game = Start();
        for (var i = 0; i < angels; i++) Put(game, "Serra Angel");
        Put(game, "Serra Angel", P1);
        Assert.True(Has(game, Play(game, "Daybreak Chimera", mana), "Flying"));
    }

    [Fact]
    public void Fungal_Colossus_costs_less_for_differently_named_lands()
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Forest", "Plains" }) game.Emit(new Tapped(Put(game, land)));
        Put(game, "Island", P1);
        Assert.Equal("5/5", PT(game, Play(game, "Fungal Colossus", "{4}{G}")));
    }

    [Fact]
    public void Emissary_Escort_has_the_greatest_mana_value_among_your_other_artifacts_for_power()
    {
        var game = Start();
        var escort = Play(game, "Emissary Escort", "{1}{U}");
        Put(game, "Aettir and Priwen", P1);
        Assert.Equal("0/4", PT(game, escort));
        Put(game, "Treasure Chest");
        Put(game, "Mystic Forge");
        Put(game, "Serra Angel");
        Assert.Equal("4/4", PT(game, escort));
    }

    [Theory]
    [InlineData(true, "5/5", 5)]
    [InlineData(false, "1/1", 1)]
    public void Prime_Speaker_Zegana_grows_by_your_greatest_power_and_draws_her_own(bool others, string looks, int cards)
    {
        var game = Start();
        if (others)
        {
            Put(game, Creature("Four", 4, 1), P0);
            Put(game, Creature("Three", 3, 9), P0);
        }
        Put(game, Creature("Theirs", 7, 7), P1);
        var speaker = Play(game, "Prime Speaker Zegana", "{2}{G}{G}{U}{U}");
        Assert.Equal((looks, cards), (PT(game, speaker), Hand(game)));
    }

    [Theory]
    [InlineData(4, "{4}{W}")]
    [InlineData(9, "{W}")]
    public void Ghalta_the_Immovable_costs_less_by_toughness_and_fights_with_it(int toughness, string mana)
    {
        var game = Start();
        var other = Put(game, Creature("Other", 3, toughness), P0);
        Put(game, Creature("Theirs", 1, 6), P1);
        var strong = Put(game, Creature("Strong", 3, 2), P0);
        var ghalta = Play(game, "Ghalta the Immovable", mana);
        Fight(game, [ghalta, other, strong]);
        Assert.Equal((20 - 7 - toughness - 3, "0/7", true), (Life(game, P1), PT(game, ghalta), Has(game, ghalta, "Defender") is false && Tapped(game, ghalta)));
    }

    [Fact]
    public void Ghalta_the_Immovable_lets_your_defenders_attack()
    {
        var game = Start();
        var wall = Put(game, "Aetherflame Wall");
        Assert.Equal("", Attackers(game, wall));
        Put(game, "Ghalta the Immovable");
        Fight(game, [wall]);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Tangleweave_Armor_is_worth_nothing_without_a_commander()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Put(game, "Serra Angel");
        var armor = Play(game, "Tangleweave Armor", "{2}{G}{G}");
        Assert.Contains(game.Log, x => x is ObjectCreated { Object: { IsToken: true, Card.Power: 0, Card.Toughness: 0 } germ } && germ.Card.Subtypes.Contains("Germ"));
        Assert.Empty(Tokens(game));
        Pay(game, armor, "{4}");
        Assert.Equal((bear, "2/2"), (game.State.Object(armor).AttachedTo, PT(game, bear)));
    }

    [Fact]
    public void Carrion_Grub_has_the_greatest_power_in_your_graveyard()
    {
        var game = Start();
        Tops(game, "Test A", "Serra Angel", "Forest", "Lightning Bolt", "Colossal Dreadmaw");
        Put(game, "Colossal Dreadmaw", P1, Zone.Graveyard);
        var grub = Play(game, "Carrion Grub", "{3}{B}");
        Assert.Equal(("4/5", 41), (PT(game, grub), Library(game)));
    }

    [Fact]
    public void Aettir_and_Priwen_set_base_power_and_toughness_to_your_life()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Count(game, bear, "+1/+1", 1);
        var arms = Play(game, "Aettir and Priwen", "{6}");
        Pay(game, arms, "{5}");
        Assert.Equal("21/21", PT(game, bear));
        game.ChangeLife(P0, -13, "test");
        game.ChangeLife(P1, 5, "test");
        Assert.Equal("8/8", PT(game, bear));
    }

    [Theory]
    [InlineData(5, "8/8", Zone.Battlefield)]
    [InlineData(20, "", Zone.Graveyard)]
    public void Deaths_Shadow_shrinks_by_your_life(int life, string looks, Zone zone)
    {
        var game = Start();
        game.ChangeLife(P0, life - 20, "test");
        var shadow = Play(game, "Death's Shadow", "{B}");
        Assert.Equal(zone, In(game, shadow));
        if (looks != "") Assert.Equal(looks, PT(game, shadow));
    }

    [Fact]
    public void Earthquake_Dragon_costs_less_for_dragons_and_returns_for_a_land()
    {
        var game = Start();
        Put(game, "Shivan Dragon");
        Put(game, "Serra Angel");
        Put(game, "Shivan Dragon", P1);
        var dragon = Play(game, "Earthquake Dragon", "{8}{G}");
        Assert.Equal(("10/10", true, true), (PT(game, dragon), Has(game, dragon, "Flying"), Has(game, dragon, "Trample")));
        Assert.False(Offered(game, dragon, "{2}{G}"));
        Dies(game, dragon);
        Assert.False(Offered(game, dragon, "{2}{G}"));
        var land = Put(game, "Plains");
        game.Emit(new Tapped(land));
        Pay(game, dragon, "{2}{G}");
        Assert.Equal("Hand,Graveyard", Zones(game, dragon, land));
    }

    [Fact]
    public void Excalibur_costs_less_for_historic_permanents_and_arms_a_legend()
    {
        var game = Start(new Do("Test Bear|Hancock, Ghoulish Mayor"));
        var hancock = Put(game, "Hancock, Ghoulish Mayor");
        Put(game, "The Eldest Reborn");
        game.Emit(new Tapped(Put(game, "Treasure Chest")));
        Put(game, "Shivan Dragon");
        Put(game, "Treasure Chest", P1);
        var bear = Put(game, Bear, P0);
        var sword = Play(game, "Excalibur, Sword of Eden", "{1}");
        Pay(game, sword, "{2}");
        Assert.Equal(("12/1", true, "2/2"), (PT(game, hancock), Has(game, hancock, "Vigilance"), PT(game, bear)));
    }

    [Fact]
    public void The_Lord_of_the_Eagles_costs_less_for_the_power_of_your_fliers_and_comes_at_any_time()
    {
        var game = Start();
        Put(game, "Serra Angel");
        Put(game, "Wind Drake");
        Put(game, Bear, P0);
        Put(game, "Serra Angel", P1);
        Next(game, P1);
        var lord = Play(game, "The Lord of the Eagles", "{1}{U}{U}");
        Assert.Equal(("8/8", true), (PT(game, lord), Has(game, lord, "Flying")));
    }

    [Fact]
    public void Iron_Golem_attacks_or_blocks_whether_you_like_it_or_not()
    {
        var game = Start();
        var golem = Play(game, "Iron Golem", "{4}");
        Assert.Equal("Iron Golem", Attackers(game));
        Assert.Equal(("5/3", false), (PT(game, golem), Tapped(game, golem)));
        game.Emit(new CombatEnded());
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        Assert.Equal("Iron Golem", Blockers(game, [bear]));
    }

    [Theory]
    [InlineData("P1", 1, "Test Bear")]
    [InlineData("P1", 0, "")]
    [InlineData("P0", 0, "Test Bear")]
    public void Curse_of_the_Nightly_Hunt_drives_the_enchanted_players_creatures_to_attack(string cursed, int whose, string attackers)
    {
        var game = Start(new Do(cursed));
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Play(game, "Curse of the Nightly Hunt", "{2}{R}");
        if (whose == 1) Next(game, P1);
        Assert.Equal(attackers, Attackers(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Grand_Melee_has_everything_attack_and_block(int whose)
    {
        var game = Start();
        foreach (var player in new[] { P0, P1 })
            foreach (var name in new[] { "One", "Two" })
                Put(game, Creature($"{name}{player.Value}"), player);
        Play(game, "Grand Melee", "{3}{R}");
        if (whose == 1) Next(game, P1);
        Assert.Equal($"One{whose},Two{whose}", Attackers(game));
        Combat(game, Step.DeclareBlockers, []);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Blocking is not null));
    }

    [Fact]
    public void Experimental_Armor_lets_a_new_creature_fly_and_attack_at_once()
    {
        var game = Start(new Do("Test Bear"));
        var armor = Play(game, "Experimental Armor", "{2}{R}");
        var bear = Cast(game, Bear);
        Assert.Equal("", Attackers(game, bear));
        Begin(game, Step.Main1);
        Pay(game, armor, "{2}");
        Assert.Equal(("3/3", true, true), (PT(game, bear), Has(game, bear, "Flying"), Has(game, bear, "Haste")));
        Fight(game, [bear], (Put(game, Bear, P1), bear));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Tidal_Barracuda_lets_anyone_cast_at_any_time_but_opponents_not_in_your_turn()
    {
        var game = Start();
        ObjectId[] mine = [Put(game, "Divination", P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand)];
        ObjectId[] theirs = [Put(game, "Divination", P1, Zone.Hand), Put(game, Bear, P1, Zone.Hand), Put(game, "Contact Other Plane", P1, Zone.Hand)];
        Next(game, P1, Step.Upkeep);
        Assert.Equal((false, false), (CanCast(game, mine[0]), CanCast(game, theirs[1], P1)));
        Next(game, P0);
        Assert.True(CanCast(game, theirs[2], P1));
        Play(game, "Tidal Barracuda", "{3}{U}");
        Assert.DoesNotContain(theirs, x => CanCast(game, x, P1));
        Begin(game, Step.Upkeep);
        Assert.All(mine, x => Assert.True(CanCast(game, x)));
        Next(game, P1, Step.Upkeep);
        Assert.All(mine, x => Assert.True(CanCast(game, x)));
        Assert.All(theirs, x => Assert.True(CanCast(game, x, P1)));
    }

    [Theory]
    [InlineData("Test Bear", true)]
    [InlineData("Rolling Stones", true)]
    [InlineData("Divination", false)]
    [InlineData("Ornithopter", true)]
    [InlineData("Sol Ring", false)]
    public void Vernal_Equinox_lets_anyone_cast_creatures_and_enchantments_at_any_time(string card, bool castable)
    {
        var game = Start();
        CardDefinition it = card == "Test Bear" ? Bear : Named(card);
        var mine = Put(game, it, P0, Zone.Hand);
        var theirs = Put(game, it, P1, Zone.Hand);
        Assert.False(CanCast(game, theirs, P1));
        Play(game, "Vernal Equinox", "{3}{G}");
        Assert.Equal(castable, CanCast(game, theirs, P1));
        Next(game, P1);
        Assert.Equal((castable, true), (CanCast(game, mine), CanCast(game, theirs, P1)));
    }

    [Theory]
    [InlineData(true, 15, Zone.Battlefield)]
    [InlineData(false, 20, Zone.Graveyard)]
    public void Indomitable_Might_lets_the_creature_strike_past_its_blocker(bool yes, int life, Zone zone)
    {
        var game = Start(new Do("Test Bear", yes: yes));
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        Play(game, "Indomitable Might", "{3}{G}");
        Assert.Equal("5/5", PT(game, bear));
        Next(game, P0);
        Fight(game, [bear], (foe, bear));
        Assert.Equal((life, zone), (Life(game, P1), In(game, foe)));
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 20)]
    public void Indomitable_Might_asks_the_creatures_controller(bool yes, int life)
    {
        var game = Start(new Do("Foe", yes: !yes), new Do(yes: yes));
        var foe = Put(game, Creature("Foe"), P1);
        var bear = Put(game, Bear, P0);
        Cast(game, "Indomitable Might");
        Next(game, P1);
        Fight(game, [foe], (bear, foe));
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("Colossal Dreadmaw", 0, true, "6/6 Green Creature Dinosaur Dragon", true)]
    [InlineData("Colossal Dreadmaw", 0, false, "1/1 Blue Creature Dragon", false)]
    [InlineData("Colossal Dreadmaw", 1, true, "1/1 Blue Creature Dragon", false)]
    [InlineData("Llanowar Elves", 0, true, "1/1 Blue Creature Dragon", false)]
    public void Deceptive_Frostkite_copies_your_creature_with_power_4_or_more(string name, int whose, bool yes, string looks, bool trample)
    {
        var game = Start(new Do(name, yes: yes));
        Put(game, name, new PlayerId(whose));
        var kite = Play(game, "Deceptive Frostkite", "{U}{U}");
        Assert.Equal((looks, true, trample), (Looks(game, kite), Has(game, kite, "Flying"), Has(game, kite, "Trample")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Synth_Infiltrator_copies_a_creature_as_a_synth_and_artifacts_help_cast_it(int whose)
    {
        var game = Start(new Do("Serra Angel"));
        Put(game, "Serra Angel", new PlayerId(whose));
        ObjectId[] things = [Put(game, "Ornithopter"), Put(game, "Ornithopter")];
        var synth = Put(game, "Synth Infiltrator", P0, Zone.Hand);
        Assert.Null(Way(game, synth, "{U}{U}"));
        CastFor(game, synth, "{1}{U}{U}");
        Assert.Equal(("4/4 White Artifact Creature Angel Synth", true), (Looks(game, synth), Has(game, synth, "Flying")));
        Assert.All(things, x => Assert.True(Tapped(game, x)));
    }

    [Theory]
    [InlineData("Synth Infiltrator", "{3}{U}{U}")]
    [InlineData("Phyrexian Metamorph", "{3}{U}")]
    [InlineData("Evil Twin", "{2}{U}{B}")]
    [InlineData("Mercurial Pretender", "{4}{U}")]
    [InlineData("Gigantoplasm", "{3}{U}")]
    [InlineData("Copycrook", "{2}{U}{U}")]
    [InlineData("Dack's Duplicate", "{2}{U}{R}")]
    [InlineData("Mirror Image", "{2}{U}")]
    [InlineData("Clever Impersonator", "{2}{U}{U}")]
    [InlineData("Jwari Shapeshifter", "{1}{U}")]
    [InlineData("Body Double", "{4}{U}")]
    public void A_shapeshifter_that_copies_nothing_dies(string name, string mana)
    {
        var game = Start(new Do(yes: false));
        Put(game, "Reckless Cohort");
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal(Zone.Graveyard, In(game, CastFor(game, name, mana)));
    }

    [Theory]
    [InlineData("Serra Angel", "{3}{U}", 20, "4/4 White Artifact Creature Angel")]
    [InlineData("Sol Ring", "{3}", 18, "Colorless Artifact")]
    public void Phyrexian_Metamorph_copies_an_artifact_or_creature_and_is_an_artifact(string name, string mana, int life, string looks)
    {
        var game = Start(new Do($"Forest|Rolling Stones|{name}"));
        Put(game, "Rolling Stones");
        Put(game, name, P1);
        var held = Put(game, "Phyrexian Metamorph", P0, Zone.Hand);
        Assert.Null(Way(game, held, "{2}"));
        CastFor(game, held, mana);
        Assert.Equal((life, looks), (Life(game), Looks(game, held)));
    }

    [Theory]
    [InlineData("Ornithopter", "0/2 Colorless Artifact Creature Enchantment Thopter")]
    [InlineData("Sol Ring", "Colorless Artifact Enchantment")]
    [InlineData("Serra Angel", "Blue Enchantment")]
    public void Copy_Artifact_copies_an_artifact_and_is_an_enchantment_too(string name, string looks)
    {
        var game = Start(new Do(name));
        Put(game, name, P1);
        Assert.Equal(looks, Looks(game, Play(game, "Copy Artifact", "{1}{U}")));
    }

    [Fact]
    public void Evil_Twin_destroys_the_creature_it_copied()
    {
        var game = Start(new Do("Serra Angel|Test Bear"));
        var angel = Put(game, "Serra Angel", P1);
        var twin = Play(game, "Evil Twin", "{2}{U}{B}");
        var bear = Put(game, Bear, P1);
        Assert.Equal("4/4 White Creature Angel", Looks(game, twin));
        Pay(game, twin, "{U}{B}{T}");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, angel, twin, bear));
    }

    [Fact]
    public void Evil_Twin_may_destroy_itself()
    {
        var game = Start(new Do("Serra Angel"));
        var angel = Put(game, "Serra Angel", P1);
        var twin = Play(game, "Evil Twin", "{2}{U}{B}");
        game.MoveToZone(angel, Zone.Exile);
        Pay(game, twin, "{U}{B}{T}");
        Assert.Equal(Zone.Graveyard, game.State.Object(twin).Zone);
    }

    [Fact]
    public void Mercurial_Pretender_copies_your_own_creature_and_can_return()
    {
        var game = Start(new Do("Serra Angel|Storm Crow"));
        Put(game, "Serra Angel", P1);
        Put(game, "Storm Crow");
        var pretender = Play(game, "Mercurial Pretender", "{4}{U}");
        Assert.Equal("1/2 Blue Creature Bird", Looks(game, pretender));
        Pay(game, pretender, "{2}{U}{U}");
        Assert.Equal((Zone.Hand, "Mercurial Pretender"), (In(game, pretender), game.State.Object(pretender).Card.Name));
    }

    [Fact]
    public void Gigantoplasm_copies_a_creature_and_takes_any_size()
    {
        var game = Start(new Do("Serra Angel"));
        Put(game, "Serra Angel", P1);
        var plasm = Play(game, "Gigantoplasm", "{3}{U}");
        Assert.Equal(("4/4 White Creature Angel", true), (Looks(game, plasm), Has(game, plasm, "Flying")));
        Pay(game, plasm, "{7}", x: true);
        Assert.Equal("7/7", PT(game, plasm));
        Count(game, plasm, "+1/+1", 1);
        Next(game, P1);
        Assert.Equal("8/8", PT(game, plasm));
        Pay(game, plasm, "{2}", x: true);
        Assert.Equal("3/3", PT(game, plasm));
    }

    [Theory]
    [InlineData("Test Bear", "5/5", "Forest")]
    [InlineData("Forest", "4/4", "Test Bear")]
    public void Copycrook_connives_when_it_attacks(string discard, string looks, string hand)
    {
        var game = Start(new Do($"Serra Angel|{discard}"));
        Put(game, "Serra Angel", P1);
        var crook = Play(game, "Copycrook", "{2}{U}{U}");
        Put(game, Bear, P0, Zone.Hand);
        Attackers(game, crook);
        Assert.Equal((looks, hand, discard), (PT(game, crook), Names(game, Zone.Hand), Names(game, Zone.Graveyard)));
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(21, 1)]
    [InlineData(19, 0)]
    public void Dacks_Duplicate_attacks_at_once_and_grows_against_the_most_life(int life, int counters)
    {
        var game = Start(new Do("Serra Angel"));
        Put(game, "Serra Angel", P1);
        game.ChangeLife(P1, life - 20, "test");
        var copy = CastFor(game, "Dack's Duplicate", "{2}{U}{R}");
        Assert.Equal(("4/4", "Serra Angel"), (PT(game, copy), Attackers(game, copy)));
        Assert.Equal(counters, Counters(game, copy));
    }

    [Fact]
    public void Mirror_Image_copies_only_your_own_creature_and_its_entering()
    {
        var game = Start(new Do("Serra Angel|Elvish Visionary"));
        Put(game, "Serra Angel", P1);
        Enter(game, "Elvish Visionary");
        var image = Play(game, "Mirror Image", "{2}{U}");
        Assert.Equal(("1/1 Green Creature Elf Shaman", 2), (Looks(game, image), Hand(game)));
    }

    [Theory]
    [InlineData("Jace Beleren", 3)]
    [InlineData("Rolling Stones", 0)]
    [InlineData("Serra Angel", 0)]
    [InlineData("Sol Ring", 0)]
    public void Clever_Impersonator_copies_any_nonland_permanent(string name, int loyalty)
    {
        var game = Start(new Do($"Forest|{name}"));
        Put(game, "Forest", P1);
        Put(game, name, P1);
        Settle(game);
        var copy = Play(game, "Clever Impersonator", "{2}{U}{U}");
        Assert.Equal((name, Zone.Battlefield, loyalty), (game.State.Object(copy).Card.Name, In(game, copy), Counters(game, copy, "loyalty")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Jwari_Shapeshifter_copies_any_ally(int whose)
    {
        var game = Start(new Do("Serra Angel|Reckless Cohort"));
        Put(game, "Serra Angel");
        Put(game, "Reckless Cohort", new PlayerId(whose));
        Assert.Equal("2/2 Red Creature Ally Human Warrior", Looks(game, Play(game, "Jwari Shapeshifter", "{1}{U}")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Body_Double_copies_a_creature_card_in_any_graveyard(int whose)
    {
        var game = Start(new Do("Serra Angel|Lightning Bolt|Elvish Visionary"));
        Put(game, "Serra Angel", P1);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        var card = Put(game, "Elvish Visionary", new PlayerId(whose), Zone.Graveyard);
        var copy = Play(game, "Body Double", "{4}{U}");
        Assert.Equal(("1/1 Green Creature Elf Shaman", 1, Zone.Graveyard), (Looks(game, copy), Hand(game), In(game, card)));
    }

    [Fact]
    public void Valley_Floodcaller_gives_noncreature_spells_flash_and_rouses_small_animals()
    {
        var game = Start();
        var held = Put(game, "Valley Floodcaller", P0, Zone.Hand);
        var sorcery = Put(game, "Divination", P0, Zone.Hand);
        var creature = Put(game, Bear, P0, Zone.Hand);
        var theirs = Put(game, "Divination", P1, Zone.Hand);
        var crow = Put(game, "Storm Crow");
        var bear = Put(game, Bear, P0);
        var foe = Put(game, "Storm Crow", P1);
        foreach (var id in new[] { crow, bear, foe }) game.Emit(new Tapped(id));
        Next(game, P1);
        Assert.False(CanCast(game, sorcery));
        CastFor(game, held, "{2}{U}");
        Assert.Equal(("1/2", true), (PT(game, crow), Tapped(game, crow)));
        Assert.Equal((true, false), (CanCast(game, sorcery), CanCast(game, creature)));
        CastFor(game, sorcery, "{2}{U}");
        Assert.Equal(("2/3", "3/3", "2/2", "1/2"), (PT(game, crow), PT(game, held), PT(game, bear), PT(game, foe)));
        Assert.Equal((false, true, true), (Tapped(game, crow), Tapped(game, bear), Tapped(game, foe)));
        Next(game, P0);
        Assert.Equal(("1/2", false), (PT(game, crow), CanCast(game, theirs, P1)));
    }

    [Theory]
    [InlineData("destroy", 20, Zone.Graveyard, "Test A")]
    [InlineData("gain", 24, Zone.Battlefield, "Test A")]
    [InlineData("look", 20, Zone.Battlefield, "Test E")]
    public void Silverback_Elder_does_one_thing_for_your_creature_spell(string mode, int life, Zone ring, string top)
    {
        var game = Start(new Do("Sol Ring|Mountain", says: mode));
        Play(game, "Silverback Elder", "{2}{G}{G}{G}");
        var artifact = Put(game, "Sol Ring", P1);
        Tops(game, "Test A", "Test B", "Mountain", "Test C", "Test D", "Test E");
        Cast(game, "Rolling Stones");
        Cast(game, "Valley Floodcaller", P1);
        Assert.Equal((20, "Test A"), (Life(game), TopName(game)));
        Cast(game, Bear);
        Assert.Equal((life, ring, top), (Life(game), In(game, artifact), TopName(game)));
        var mountain = game.State.Battlefield.Where(x => x.Card.Name == "Mountain").ToList();
        Assert.Equal(mode == "look" ? 1 : 0, mountain.Count);
        if (mode != "look") return;
        Assert.True(mountain[0].Tapped);
        Assert.Equal("Test A,Test B,Test C,Test D", Bottom(game, 4));
    }

    [Fact]
    public void The_Indomitable_is_crewed_tramples_and_draws_for_combat_damage()
    {
        var game = Start();
        var ship = Play(game, "The Indomitable", "{2}{U}{U}");
        Assert.False(Offered(game, ship));
        var crew = Put(game, Creature("Crew", 3, 3), P0);
        Pay(game, ship, "", "crew");
        Assert.True(Tapped(game, crew));
        var foe = Put(game, Creature("Foe", 1, 2), P1);
        var bear = Put(game, Bear, P0);
        Fight(game, [ship, bear], (foe, ship));
        Assert.Equal((14, 2), (Life(game, P1), Hand(game)));
        Fight(game, []);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(3, 0, 0, true)]
    [InlineData(2, 0, 0, false)]
    [InlineData(2, 1, 0, false)]
    [InlineData(2, 0, 1, false)]
    public void The_Indomitable_sails_from_the_graveyard_with_three_tapped_pirates_or_vehicles(int tapped, int untapped, int theirs, bool castable)
    {
        var game = Start();
        var ship = Put(game, "The Indomitable", P0, Zone.Graveyard);
        Put(game, Bear, P0);
        game.Emit(new Tapped(Put(game, Bear, P0)));
        for (var i = 0; i < tapped; i++) game.Emit(new Tapped(i == 0 ? Put(game, "Smuggler's Copter") : Put(game, Creature("Pirate", type: "Pirate"), P0)));
        for (var i = 0; i < untapped; i++) Put(game, Creature("Pirate", type: "Pirate"), P0);
        for (var i = 0; i < theirs; i++) game.Emit(new Tapped(Put(game, Creature("Pirate", type: "Pirate"), P1)));
        Assert.Equal((castable, false), (Way(game, ship, "{2}{U}{U}") is not null, Way(game, ship, "{1}{U}{U}") is not null));
        if (castable) Assert.Equal(Zone.Battlefield, In(game, CastFor(game, ship, "{2}{U}{U}")));
    }

    [Theory]
    [InlineData("Llanowar Elves", 0, true)]
    [InlineData("Nothic", 0, true)]
    [InlineData("Llanowar Elves", 1, false)]
    [InlineData("Serra Angel", 0, false)]
    public void Marang_River_Prowler_comes_back_with_a_black_or_green_permanent(string permanent, int whose, bool castable)
    {
        var game = Start();
        var prowler = Play(game, "Marang River Prowler", "{2}{U}");
        Dies(game, prowler);
        game.Emit(new Tapped(Put(game, permanent, new PlayerId(whose))));
        Assert.Equal((castable, false), (Way(game, prowler, "{2}{U}") is not null, Way(game, prowler, "{1}{U}") is not null));
        if (castable) Assert.Equal(Zone.Battlefield, In(game, CastFor(game, prowler, "{2}{U}")));
    }

    [Fact]
    public void Marang_River_Prowler_neither_blocks_nor_is_blocked()
    {
        var game = Start();
        var prowler = Put(game, "Marang River Prowler");
        var foe = Put(game, Bear, P1);
        Fight(game, [prowler], (foe, prowler));
        Assert.Equal(18, Life(game, P1));
        game.Untap(prowler);
        Next(game, P1);
        Fight(game, [foe], (prowler, foe));
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("Errant and Giada")]
    [InlineData("Glarb, Calamity's Augur")]
    [InlineData("Madame Web, Clairvoyant")]
    [InlineData("Mystic Forge")]
    [InlineData("Traveling Chocobo")]
    public void You_see_the_top_card_of_your_library_while_you_have_it(string name)
    {
        var game = Start();
        var theirs = Top(game, Creature("Theirs"), P1);
        ObjectId[] cards = [Top(game, Creature("Third")), Top(game, Creature("Second")), Top(game, Creature("First")), theirs];
        string Seen(PlayerId by) => string.Join(",", cards.Select(game.State.Object).Where(x => x.Zone == Zone.Library && x.IsKnownTo(by)).Select(x => x.Card.Name));
        Settle(game);
        Assert.Equal("", Seen(P0));
        var it = Enter(game, name);
        Assert.Equal(("First", ""), (Seen(P0), Seen(P1)));
        game.MoveToZone(cards[2], Zone.Hand);
        Settle(game);
        Assert.Equal(("Second", ""), (Seen(P0), Seen(P1)));
        Dies(game, it);
        game.MoveToZone(cards[1], Zone.Hand);
        Settle(game);
        Assert.Equal(("", ""), (Seen(P0), Seen(P1)));
    }

    [Theory]
    [InlineData("Traveling Chocobo", "Forest,Storm Crow", "Llanowar Elves,Lightning Bolt")]
    [InlineData("Glarb, Calamity's Augur", "Forest,Serra Angel,Contact Other Plane", "Storm Crow,Lightning Bolt,Cancel")]
    [InlineData("Madame Web, Clairvoyant", "Giant Spider,Lightning Bolt,Sol Ring", "Forest,Serra Angel,Ornithopter")]
    [InlineData("Mystic Forge", "Sol Ring,Ornithopter,Devourer of Destiny", "Forest,Serra Angel,Lightning Bolt,Darksteel Citadel")]
    [InlineData("Errant and Giada", "Serra Angel,Valley Floodcaller,Storm Crow", "Forest,Llanowar Elves,Lightning Bolt,Sol Ring")]
    public void The_top_card_of_your_library_can_be_played_if_it_is_of_the_kind(string name, string can, string cannot)
    {
        foreach (var card in can.Split(',').Concat(cannot.Split(',')))
        {
            var game = Start(new Do("P1"));
            var second = Top(game, card);
            var top = Top(game, card);
            var theirs = Top(game, card, P1);
            bool Can(ObjectId id)
            {
                Pool(game, "{9}{W}{W}{U}{U}{B}{B}{R}{R}{G}{G}");
                game.Emit(new PriorityGiven(P0));
                return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == id || x is PlayLand land && land.Card == id);
            }
            Assert.False(Can(top));
            Put(game, name);
            Assert.True((can.Split(',').Contains(card), false, false) == (Can(top), Can(second), Can(theirs)), card);
            if (!Can(top)) continue;
            game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == top || x is PlayLand land && land.Card == top), P0);
            Settle(game);
            Assert.NotEqual(Zone.Library, In(game, top));
        }
    }

    [Fact]
    public void Traveling_Chocobo_doubles_what_your_lands_and_birds_trigger()
    {
        var game = Start();
        Play(game, "Traveling Chocobo", "{2}{G}");
        Put(game, "Jaddi Offshoot");
        Put(game, "Soul Warden");
        Settle(game);
        game.ChangeLife(P0, 20 - Life(game), "test");
        PlayLand(game, "Forest");
        Assert.Equal(22, Life(game));
        Cast(game, "Storm Crow");
        Assert.Equal(24, Life(game));
        Cast(game, Bear);
        Assert.Equal(25, Life(game));
        Next(game, P1);
        Cast(game, "Storm Crow", P1);
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Traveling_Chocobo_doubles_no_trigger_of_the_opponent()
    {
        var game = Start();
        Put(game, "Traveling Chocobo");
        Settle(game);
        Put(game, "Soul Warden", P1);
        Settle(game);
        var life = Life(game, P1);
        Cast(game, "Storm Crow");
        Assert.Equal(life + 1, Life(game, P1));
    }

    [Fact]
    public void Glarb_surveils_and_is_deadly()
    {
        var game = Start(new Do("Test A|Test B|Test C"));
        var frog = Play(game, "Glarb, Calamity's Augur", "{B}{G}{U}");
        Tops(game, "Test A", "Test B", "Test C");
        Pay(game, frog, "{T}");
        Assert.Equal(("Test A,Test B", "Test C", true), (Names(game, Zone.Graveyard), TopName(game), Has(game, frog, "Deathtouch")));
    }

    [Theory]
    [InlineData(true, "Test A")]
    [InlineData(false, "")]
    public void Madame_Web_may_mill_a_card_when_you_attack(bool yes, string milled)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Madame Web, Clairvoyant", "{4}{U}{U}");
        Tops(game, "Test A", "Test B");
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Attackers(game, one, two);
        Assert.Equal(milled, Names(game, Zone.Graveyard));
    }

    [Fact]
    public void Mystic_Forge_exiles_the_top_card_for_a_life()
    {
        var game = Start();
        var forge = Play(game, "Mystic Forge", "{4}");
        var top = Top(game, "Lightning Bolt");
        Pay(game, forge, "{T}");
        Assert.Equal((Zone.Exile, 19), (In(game, top), Life(game)));
    }

    [Fact]
    public void Errant_and_Giada_fly_in_at_any_time_and_let_the_top_flash_spell_do_so()
    {
        var game = Start();
        Next(game, P1);
        var pair = Play(game, "Errant and Giada", "{1}{W}{U}");
        Assert.True(Has(game, pair, "Flying"));
        Assert.False(CanCast(game, Top(game, "Serra Angel")));
        CastFor(game, Top(game, "Valley Floodcaller"), "{2}{U}");
        Assert.Equal(1, On(game, "Valley Floodcaller"));
    }

    [Fact]
    public void Demonic_Embrace_makes_a_demon_and_returns_for_life_and_a_card()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var aura = Play(game, "Demonic Embrace", "{1}{B}{B}");
        Assert.Equal(("5/3 Green Creature Bear Demon", true), (Looks(game, bear), Has(game, bear, "Flying")));
        Dies(game, bear);
        Assert.Equal(Zone.Graveyard, In(game, aura));
        var other = Put(game, Bear, P0);
        Assert.Null(Way(game, aura, "{1}{B}{B}"));
        var card = Put(game, "Forest", P0, Zone.Hand);
        Assert.Null(Way(game, aura, "{B}{B}"));
        CastFor(game, aura, "{1}{B}{B}");
        Assert.Equal((17, "Battlefield,Graveyard", "5/3"), (Life(game), Zones(game, aura, card), PT(game, other)));
        Dies(game, aura);
        game.ChangeLife(P0, -15, "test");
        Put(game, "Forest", P0, Zone.Hand);
        Assert.Null(Way(game, aura, "{1}{B}{B}"));
    }

    [Fact]
    public void Dracogenesis_makes_your_dragons_free()
    {
        var game = Start();
        var dragon = Put(game, "Shivan Dragon", P0, Zone.Hand);
        var angel = Put(game, "Serra Angel", P0, Zone.Hand);
        var theirs = Put(game, "Shivan Dragon", P1, Zone.Hand);
        Play(game, "Dracogenesis", "{6}{R}{R}");
        Assert.Null(Way(game, angel, ""));
        Next(game, P1);
        Assert.Equal((null, null), (Way(game, dragon, ""), Way(game, theirs, "", by: P1)));
        Next(game, P0);
        CastFor(game, dragon, "");
        Assert.Equal(Zone.Battlefield, In(game, dragon));
    }

    [Fact]
    public void Omnipresence_frees_spells_no_dearer_than_your_creatures_are_many()
    {
        var game = Start();
        ObjectId[] cards = [Put(game, "Shivan Dragon", P0, Zone.Hand), Put(game, "Divination", P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand)];
        Put(game, Bear, P0);
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Play(game, "Omnipresence", "{5}{G}{G}{G}");
        Assert.Equal((true, true, false), (Way(game, cards[0], "") is null, Way(game, cards[1], "") is null, Way(game, cards[2], "") is null));
        Dies(game, Put(game, Bear, P0));
        var buried = game.State.Objects.Values.First(x => x.Zone == Zone.Graveyard).Id;
        Assert.Null(Way(game, buried, ""));
        CastFor(game, cards[2], "");
        CastFor(game, cards[1], "");
        Assert.Equal((Zone.Graveyard, 3), (In(game, cards[1]), Hand(game)));
    }

    [Fact]
    public void Surging_Might_ripples_into_another()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Tops(game, "Test A", "Surging Might", "Test B", "Test C", "Test D", "Test E", "Test F", "Test G", "Surging Might");
        Play(game, "Surging Might", "{2}{G}");
        Assert.Equal(("6/6", 2, "Surging Might"), (PT(game, bear), On(game, "Surging Might"), TopName(game)));
        Assert.Equal("Test A,Test B,Test C,Test D,Test E,Test F,Test G", Bottom(game, 7));
    }

    [Fact]
    public void Surging_Might_need_not_ripple()
    {
        var game = Start(new Do("Test Bear", yes: false));
        var bear = Put(game, Bear, P0);
        Tops(game, "Surging Might");
        Cast(game, "Surging Might");
        Assert.Equal(("4/4", 41), (PT(game, bear), Library(game)));
    }

    [Fact]
    public void Unwelcome_Sprite_surveils_for_your_spells_in_the_opponents_turn()
    {
        var game = Start(new Do("P1|Test A|Test B|Test C"), new Do("P0"));
        var sprite = Play(game, "Unwelcome Sprite", "{1}{U}");
        Tops(game, "Test A", "Test B", "Test C");
        Cast(game, "Lightning Bolt");
        Next(game, P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(("Test A", true), (TopName(game), Has(game, sprite, "Flying")));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("Test C", "Lightning Bolt,Lightning Bolt,Test A,Test B"), (TopName(game), Names(game, Zone.Graveyard)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Enchanted_Being_is_safe_in_combat_from_enchanted_creatures(bool enchanted, Zone zone)
    {
        var game = Start();
        var being = Play(game, "Enchanted Being", "{1}{W}{W}");
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Wear(game, enchanted ? "Unholy Strength" : "Bonesplitter", foe, P1);
        Fight(game, [being], (foe, being));
        Assert.Equal(zone, In(game, being));
        if (!enchanted) return;
        Hit(game, foe, being, 2);
        Assert.Equal(Zone.Graveyard, In(game, being));
    }

    [Theory]
    [InlineData(0, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Armored_Transport_is_safe_from_its_blockers_only(int turn, Zone zone)
    {
        var game = Start();
        var transport = Play(game, "Armored Transport", "{3}");
        ObjectId[] foes = [Put(game, Creature("Foe", 3, 3), P1), Put(game, Creature("Foe", 3, 3), P1)];
        if (turn == 1) Next(game, P1);
        if (turn == 0) Fight(game, [transport], (foes[0], transport), (foes[1], transport)); else Fight(game, [foes[0]], (transport, foes[0]));
        Assert.Equal(zone, In(game, transport));
    }

    [Fact]
    public void Statecraft_takes_your_creatures_out_of_combat_damage_both_ways()
    {
        var game = Start(new Do("P1"));
        Play(game, "Statecraft", "{3}{U}");
        var (bear, other) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var foe = Put(game, Bear, P1);
        Fight(game, [bear, other], (foe, bear));
        Assert.Equal(("Battlefield,Battlefield", 20), (Zones(game, bear, foe), Life(game, P1)));
        Hit(game, bear, P1, 1, combat: false);
        Assert.Equal(19, Life(game, P1));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(18, Life(game));
        Hit(game, foe, bear, 2);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Generals_Kabuto_shields_its_bearer_in_combat()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe", 3, 2), P1);
        var helmet = Play(game, "General's Kabuto", "{4}");
        Pay(game, helmet, "{2}");
        Assert.True(Has(game, bear, "Shroud"));
        Fight(game, [bear], (foe, bear));
        Assert.Equal("Battlefield,Graveyard", Zones(game, bear, foe));
        Hit(game, foe, bear, 2);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Everdawn_Champion_takes_no_combat_damage()
    {
        var game = Start();
        var champion = Play(game, "Everdawn Champion", "{1}{W}{W}");
        var foe = Put(game, Creature("Foe", 5, 2), P1);
        Fight(game, [champion], (foe, champion));
        Assert.Equal("Battlefield,Graveyard", Zones(game, champion, foe));
        Hit(game, foe, champion, 2);
        Assert.Equal(Zone.Graveyard, In(game, champion));
    }

    [Fact]
    public void Fog_Bank_neither_takes_nor_deals_combat_damage()
    {
        var game = Start();
        var bank = Play(game, "Fog Bank", "{1}{U}");
        Count(game, bank, "+1/+1", 2);
        var foe = Put(game, Creature("Foe", 5, 2), P1);
        Assert.Equal(("2/4", true, ""), (PT(game, bank), Has(game, bank, "Flying"), Attackers(game, bank)));
        Next(game, P1);
        Fight(game, [foe], (bank, foe));
        Assert.Equal("Battlefield,Battlefield", Zones(game, bank, foe));
        Hit(game, foe, bank, 4);
        Assert.Equal(Zone.Graveyard, In(game, bank));
    }

    [Fact]
    public void Energy_Field_wards_off_the_opponents_damage()
    {
        var game = Start();
        var field = Play(game, "Energy Field", "{1}{U}");
        var foe = Put(game, Bear, P1);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal(20, Life(game));
        Hit(game, Put(game, Bear, P0), P0, 2, combat: false);
        Hit(game, foe, P1, 1, combat: false);
        Assert.Equal((18, 19, Zone.Battlefield), (Life(game), Life(game, P1), In(game, field)));
    }

    [Theory]
    [InlineData("my card", Zone.Graveyard)]
    [InlineData("milled", Zone.Graveyard)]
    [InlineData("my token", Zone.Battlefield)]
    [InlineData("their card", Zone.Battlefield)]
    public void Energy_Field_is_sacrificed_when_a_card_reaches_your_graveyard(string what, Zone zone)
    {
        var game = Start();
        var field = Put(game, "Energy Field");
        Dies(game, what switch
        {
            "my card" => Put(game, Bear, P0),
            "milled" => game.P0().Library[0],
            "my token" => game.CreateCopyToken(Bear, P0),
            _ => Put(game, Bear, P1),
        });
        Assert.Equal(zone, In(game, field));
    }

    [Theory]
    [InlineData(0, 0, Zone.Battlefield)]
    [InlineData(0, 1, Zone.Graveyard)]
    [InlineData(1, 0, Zone.Graveyard)]
    public void Light_of_Sanction_keeps_your_creatures_safe_from_your_own_sources(int source, int target, Zone zone)
    {
        var game = Start();
        Play(game, "Light of Sanction", "{1}{W}{W}");
        var from = Put(game, Creature("Source"), new PlayerId(source));
        var to = Put(game, Bear, new PlayerId(target));
        Hit(game, from, to, 2);
        Hit(game, from, P0, 1, combat: false);
        Assert.Equal((zone, 19), (In(game, to), Life(game)));
    }

    [Fact]
    public void Energy_Storm_stops_spells_damage_and_holds_fliers_down()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Energy Storm", "{1}{W}");
        Cast(game, "Lightning Bolt");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Use(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal(19, Life(game, P1));
        ObjectId[] all = [Put(game, "Serra Angel"), Put(game, Bear, P0), Put(game, "Storm Crow", P1), Put(game, Bear, P1)];
        foreach (var id in all) game.Emit(new Tapped(id));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("True,False,True,False", string.Join(",", all.Select(x => Tapped(game, x))));
    }

    [Fact]
    public void Energy_Storm_costs_more_each_upkeep()
    {
        var game = Start();
        var storm = Put(game, "Energy Storm");
        Put(game, "Plains");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1), (In(game, storm), Counters(game, storm, "age")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, storm));
    }

    [Theory]
    [InlineData("Artifact", Zone.Battlefield, 18)]
    [InlineData("Enchantment", Zone.Graveyard, 20)]
    public void Argothian_Pixies_dont_fear_artifact_creatures(string type, Zone zone, int life)
    {
        var game = Start();
        var pixies = Play(game, "Argothian Pixies", "{1}{G}");
        var foe = Put(game, Thing("Foe", "{3}", type, "Creature"), P1);
        Fight(game, [pixies], (foe, pixies));
        Assert.Equal(life, Life(game, P1));
        if (In(game, pixies) == Zone.Battlefield)
        {
            Hit(game, foe, pixies, 3);
            game.Untap(pixies);
            Next(game, P1);
            Fight(game, [foe], (pixies, foe));
        }
        Assert.Equal(zone, In(game, pixies));
        if (type == "Artifact") Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Defang_takes_all_damage_from_the_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        var bear = Put(game, Bear, P0);
        Play(game, "Defang", "{1}{W}");
        Hit(game, foe, P0, 2, combat: false);
        Next(game, P1);
        Fight(game, [foe], (bear, foe));
        Assert.Equal((20, Zone.Battlefield, 2), (Life(game), In(game, bear), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Tresserhorn_Skyknight_is_safe_from_first_strikers()
    {
        var game = Start();
        var rider = Play(game, "Tresserhorn Skyknight", "{5}{B}{B}");
        var knight = Put(game, "Mite Overseer", P1);
        Count(game, knight, "+1/+1", 4);
        Next(game, P1);
        Fight(game, [knight], (rider, knight));
        Hit(game, knight, rider, 5);
        Assert.Equal((Zone.Battlefield, 5, true), (In(game, rider), game.State.Object(knight).Damage, Has(game, rider, "Flying")));
        Hit(game, Put(game, Bear, P1), rider, 3);
        Assert.Equal(Zone.Graveyard, In(game, rider));
    }

    [Fact]
    public void Gideons_Intervention_bans_the_named_card_and_its_damage()
    {
        var game = Start(new Do("P1", says: "Prodigal Sorcerer"), new Do("P0|Test Bear"));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        var theirs = Put(game, "Prodigal Sorcerer", P1, Zone.Hand);
        var angel = Put(game, "Serra Angel", P1, Zone.Hand);
        var mine = Put(game, "Prodigal Sorcerer", P0, Zone.Hand);
        var bear = Put(game, Bear, P0);
        Play(game, "Gideon's Intervention", "{2}{W}{W}");
        Assert.True(CanCast(game, mine));
        Next(game, P1);
        Assert.Equal((false, true), (CanCast(game, theirs, P1), CanCast(game, angel, P1)));
        Use(game, pinger, by: P1);
        Hit(game, pinger, bear, 5);
        Hit(game, pinger, P1, 1, combat: false);
        Assert.Equal((20, 19, Zone.Battlefield), (Life(game), Life(game, P1), In(game, bear)));
        Hit(game, Put(game, Bear, P1), P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Providence_revealed_sets_your_life_at_the_first_upkeep()
    {
        var game = Open("Providence", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((20, 26), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Providence_cast_sets_your_life_once()
    {
        var game = Start();
        CastFor(game, "Providence", "{5}{W}{W}");
        Assert.Equal(26, Life(game));
        game.ChangeLife(P0, -10, "test");
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Sliver_Gravemother_gives_slivers_an_encore_for_their_mana_value()
    {
        var game = Start();
        Put(game, "Sliver Gravemother");
        var sliver = Put(game, "Acidic Sliver", P0, Zone.Graveyard);
        Pay(game, sliver, "{2}");
        Assert.Equal("Acidic Sliver", Assert.Single(Tokens(game)).Card.Name);
    }

    [Fact]
    public void Chancellor_of_the_Spires_revealed_mills_the_opponent_at_the_first_upkeep()
    {
        var game = Open("Chancellor of the Spires", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((33, 40), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("draw", 3, 0, 2)]
    [InlineData("destroy", 0, 3, 0)]
    public void Fatal_Lore_is_what_the_opponent_chooses(string mode, int mine, int theirs, int left)
    {
        var game = Start(new Do("Foe"), new Do(says: mode));
        Put(game, Creature("Foe"), P1);
        Put(game, Creature("Foe"), P1);
        CastFor(game, "Fatal Lore", "{2}{B}{B}");
        Assert.Equal((mine, theirs, left), (Hand(game), Hand(game, P1), On(game, "Foe", P1)));
    }

    [Fact]
    public void Cylian_Sunsinger_pumps_itself_once_and_its_namesake()
    {
        var game = Start();
        var one = Put(game, "Cylian Sunsinger");
        var other = Put(game, "Cylian Sunsinger", P1);
        Pay(game, one, "{R}{G}{W}");
        Assert.Equal(("5/5 Green Creature Elf Shaman", "5/5 Green Creature Elf Shaman"), (Looks(game, one), Looks(game, other)));
    }

    [Theory]
    [InlineData("Serra Angel", "Graveyard,Battlefield")]
    [InlineData("Slippery Bogle", "Battlefield,Battlefield")]
    public void Callidus_Assassin_destroys_another_of_the_name_never_itself(string copied, string ends)
    {
        var game = Start(new Do(copied));
        var original = Put(game, copied, P1);
        var assassin = Play(game, "Callidus Assassin", "{4}{U}{B}");
        Assert.DoesNotContain("Assassin", Looks(game, assassin));
        Assert.Equal(ends, Zones(game, original, assassin));
    }
}
