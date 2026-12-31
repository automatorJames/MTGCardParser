namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 055: abilities under an "if" that must hold both as they trigger and as they resolve.</summary>
public sealed class Parcel055Tests : CardPlay
{
    public enum When { Enters, Attacks, Upkeep, Combat, End }

    static string Tell(GameObject x, Characteristics now) => string.Join(" ", (string[])
        [.. now.IsCreature ? [$"{now.Power}/{now.Toughness}"] : Array.Empty<string>(), .. now.Colors.Select(c => c.ToString()).Order(), .. now.Types.Contains("Artifact") && now.IsCreature ? ["Artifact"] : Array.Empty<string>(), .. now.Subtypes.Order(), .. now.Keywords.Order()]);

    /// <summary>Both players' life and hands, and player 0's tokens.</summary>
    static string Sum(Game game) => string.Join(" ", (string[])[$"{Life(game)}:{Life(game, P1)}", $"{Hand(game)}:{Hand(game, P1)}", .. Tokens(game).Select(x => Tell(x, Now(game, x.Id))).Order()]);

    /// <summary>The same with the card itself before it: its size and keywords, or "gone".</summary>
    static string Sum(Game game, ObjectId id) =>
        (In(game, id) != Zone.Battlefield ? "gone" : Now(game, id).IsCreature ? string.Join(" ", (string[])[PT(game, id), .. Now(game, id).Keywords.Order()]) : "-") + " " + Sum(game);

    /// <summary>Goes to a step without resolving what triggers.</summary>
    static void Open(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        game.CheckStateAndTriggers();
    }

    static void Turn(Game game, PlayerId whose) => game.Emit(new TurnBegan(game.State.Turn + 1, whose));

    /// <summary>Resolves the top of the stack alone; what triggers waits on the stack.</summary>
    static void ResolveTop(Game game)
    {
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    static ObjectId[] PutAll(Game game, string names, PlayerId who, Zone zone = Zone.Battlefield) =>
        names == "" ? [] : [.. names.Split('|').Select(x => Put(game, x, who, zone))];

    static ObjectId[] Many(Game game, int count, PlayerId who, Zone zone) => [.. Enumerable.Range(0, count).Select(_ => Put(game, "Forest", who, zone))];

    static void Drain(Game game) => game.Emit(new PoolEmptied(P0));

    /// <summary>Casts the card where <paramref name="help"/> is there already and lets its ability trigger; with <paramref name="lost"/> the help goes away in response.</summary>
    static string Play(string card, When when, string help, PlayerId who, bool lost = false, Zone zone = Zone.Battlefield, Do agent = null)
    {
        var game = Start(agent ?? new Do("P1"));
        var there = PutAll(game, help, who, zone);
        Settle(game);
        var id = Cast(game, card, settle: false);
        ResolveTop(game);
        if (when != When.Enters)
        {
            Settle(game);
            game.Emit(new SummoningSicknessCleared(P0));
        }
        switch (when)
        {
            case When.Attacks:
                game.Emit(new StepBegan(Step.DeclareAttackers, P0));
                game.Emit(new Tapped(id));
                game.Emit(new AttackersDeclared(P0, [id], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(id, TargetRef.Of(P1))));
                game.CheckStateAndTriggers();
                break;
            case When.Upkeep:
                Turn(game, P0);
                Open(game, Step.Upkeep);
                break;
            case When.Combat:
                Open(game, Step.BeginCombat);
                break;
            case When.End:
                Open(game, Step.End);
                break;
        }
        if (lost)
            foreach (var x in there)
                game.MoveToZone(x, zone == Zone.Graveyard ? Zone.Exile : Zone.Graveyard);
        Settle(game);
        return Sum(game, id);
    }

    [Theory]
    [InlineData("Mine Raider", When.Enters, "Royal Assassin", "3/2 Trample 20:20 0:0 Treasure", "3/2 Trample 20:20 0:0")]
    [InlineData("Mine Raider", When.Enters, "Witch of the Moors", "3/2 Trample 20:20 0:0 Treasure", "3/2 Trample 20:20 0:0")]
    [InlineData("Dwynen's Elite", When.Enters, "Llanowar Elves", "2/2 20:20 0:0 1/1 Green Elf Warrior", "2/2 20:20 0:0")]
    [InlineData("Ghitu Journeymage", When.Enters, "Prodigal Sorcerer", "3/2 20:18 0:0", "3/2 20:20 0:0")]
    [InlineData("Resistance Squad", When.Enters, "Prodigal Sorcerer", "3/2 20:20 1:0", "3/2 20:20 0:0")]
    [InlineData("Apothecary Geist", When.Enters, "Spectral Sailor", "2/3 Flying 23:20 0:0", "2/3 Flying 20:20 0:0")]
    [InlineData("Donatello, Turtle Techie", When.Enters, "Sol Ring", "3/4 20:20 1:0", "3/4 20:20 0:0")]
    [InlineData("Lagonna-Band Elder", When.Enters, "Oversold Cemetery", "3/2 23:20 0:0", "3/2 20:20 0:0")]
    [InlineData("Faerie Miscreant", When.Enters, "Faerie Miscreant", "1/1 Flying 20:20 1:0", "1/1 Flying 20:20 0:0")]
    [InlineData("Dominator Drone", When.Enters, "Ornithopter", "3/2 Devoid Ingest 20:18 0:0", "3/2 Devoid Ingest 20:20 0:0")]
    [InlineData("Rhox Meditant", When.Enters, "Llanowar Elves", "2/4 20:20 1:0", "2/4 20:20 0:0")]
    [InlineData("Parasitic Strix", When.Enters, "Royal Assassin", "2/2 Flying 22:18 0:0", "2/2 Flying 20:20 0:0")]
    [InlineData("Turret Ogre", When.Enters, "Serra Angel", "4/3 Reach 20:18 0:0", "4/3 Reach 20:20 0:0")]
    [InlineData("Beastbond Outcaster", When.Enters, "Serra Angel", "3/3 Plot 20:20 1:0", "3/3 Plot 20:20 0:0")]
    [InlineData("Bull-Rush Bruiser", When.Attacks, "Sickle Dancer", "4/3 FirstStrike 20:20 0:0", "4/3 20:20 0:0")]
    [InlineData("Sickle Dancer", When.Attacks, "Bull-Rush Bruiser", "4/3 20:20 0:0", "3/2 20:20 0:0")]
    [InlineData("Tilonalli's Knight", When.Attacks, "Ornery Dilophosaur", "3/3 20:20 0:0", "2/2 20:20 0:0")]
    [InlineData("Stone Haven Pilgrim", When.Attacks, "Sol Ring", "3/3 Lifelink 20:20 0:0", "2/2 20:20 0:0")]
    [InlineData("Stone Haven Pilgrim", When.Attacks, "Oversold Cemetery", "3/3 Lifelink 20:20 0:0", "2/2 20:20 0:0")]
    [InlineData("Wildwood Tracker", When.Attacks, "Llanowar Elves", "2/2 20:20 0:0", "1/1 20:20 0:0")]
    [InlineData("Karplusan Hound", When.Attacks, "Chandra, Torch of Defiance", "3/3 20:18 0:0", "3/3 20:20 0:0")]
    [InlineData("Historian of Zhalfir", When.Attacks, "Teferi, Hero of Dominaria", "3/3 20:20 1:0", "3/3 20:20 0:0")]
    [InlineData("Iron Man, Modern Marvel", When.Attacks, "Ornithopter", "3/3 Flying 20:20 1:0", "3/3 Flying 20:20 0:0")]
    [InlineData("Vraska's Conquistador", When.Attacks, "Vraska, Golgari Queen", "2/1 22:18 0:0", "2/1 20:20 0:0")]
    [InlineData("Ornery Dilophosaur", When.Attacks, "Serra Angel", "4/4 Deathtouch 20:20 0:0", "2/2 Deathtouch 20:20 0:0")]
    [InlineData("Gaea's Courser", When.Attacks, "Royal Assassin|Royal Assassin|Llanowar Elves", "4/5 20:20 1:0", "4/5 20:20 0:0", Zone.Graveyard)]
    [InlineData("Webweaver Changeling", When.Enters, "Royal Assassin|Ornithopter|Llanowar Elves", "3/5 Changeling Reach 25:20 0:0", "3/5 Changeling Reach 20:20 0:0", Zone.Graveyard)]
    [InlineData("Pit Keeper", When.Enters, "Royal Assassin|Ornithopter|Llanowar Elves|Serra Angel", "2/1 20:20 1:0", "2/1 20:20 0:0", Zone.Graveyard)]
    [InlineData("Oversold Cemetery", When.Upkeep, "Royal Assassin|Ornithopter|Llanowar Elves|Serra Angel", "- 20:20 1:0", "- 20:20 0:0", Zone.Graveyard)]
    [InlineData("Viconia, Drow Apostate", When.Upkeep, "Royal Assassin|Ornithopter|Llanowar Elves|Serra Angel", "2/3 20:20 1:0", "2/3 20:20 0:0", Zone.Graveyard)]
    [InlineData("Gixian Skullflayer", When.Upkeep, "Royal Assassin|Ornithopter|Llanowar Elves", "3/4 20:20 0:0", "2/3 20:20 0:0", Zone.Graveyard)]
    [InlineData("Thopter Spy Network", When.Upkeep, "Sol Ring", "- 20:20 0:0 1/1 Artifact Thopter Flying", "- 20:20 0:0")]
    [InlineData("Reclusive Wight", When.Upkeep, "Sol Ring", "gone 20:20 0:0", "4/4 20:20 0:0")]
    [InlineData("Mirror-Sigil Sergeant", When.Upkeep, "Prodigal Sorcerer", "4/4 Trample 20:20 0:0 4/4 White Rhino Soldier Trample", "4/4 Trample 20:20 0:0")]
    [InlineData("Bloodhall Ooze", When.Upkeep, "Royal Assassin", "2/2 20:20 0:0", "1/1 20:20 0:0")]
    [InlineData("Bloodhall Ooze", When.Upkeep, "Llanowar Elves", "2/2 20:20 0:0", "1/1 20:20 0:0")]
    [InlineData("Bugenhagen, Wise Elder", When.Upkeep, "Riders of the Mark", "1/3 Reach 20:20 1:0", "1/3 Reach 20:20 0:0")]
    [InlineData("Adherent of Hope", When.Combat, "Basri Ket", "3/2 20:20 0:0", "2/1 20:20 0:0")]
    [InlineData("Nessian Hornbeetle", When.Combat, "Serra Angel", "3/3 20:20 0:0", "2/2 20:20 0:0")]
    [InlineData("Stampede Rider", When.Combat, "Serra Angel", "3/4 Trample 20:20 0:0", "2/3 Trample 20:20 0:0")]
    [InlineData("Exuberant Firestoker", When.End, "Baneslayer Angel", "1/1 20:18 0:0", "1/1 20:20 0:0")]
    [InlineData("Drumhunter", When.End, "Baneslayer Angel", "2/2 20:20 1:0", "2/2 20:20 0:0")]
    [InlineData("Sunseed Nurturer", When.End, "Baneslayer Angel", "1/1 22:20 0:0", "1/1 20:20 0:0")]
    public void An_ability_with_an_if_works_only_while_its_controller_has_what_it_asks_for(string card, When when, string help, string works, string nothing, Zone zone = Zone.Battlefield)
    {
        // With the help on their side it works; with the help on the other side, or gone before the ability resolves, or with one of what must be
        // several missing, nothing happens (603.4).
        Assert.Equal((works, nothing, nothing), (Play(card, when, help, P0, zone: zone), Play(card, when, help, P1, zone: zone), Play(card, when, help, P0, lost: true, zone: zone)));
        if (help.Contains('|'))
            Assert.Equal(nothing, Play(card, when, help[..help.LastIndexOf('|')] + "|Sol Ring", P0, zone: zone));
    }

    [Theory]
    [InlineData("Dominator Drone", When.Enters, "Sol Ring", "3/2 Devoid Ingest 20:20 0:0")]
    [InlineData("Turret Ogre", When.Enters, "Colossal Dreadmaw", "4/3 Reach 20:18 0:0")]
    [InlineData("Beastbond Outcaster", When.Enters, "Ornery Dilophosaur", "3/3 Plot 20:20 0:0")]
    [InlineData("Wildwood Tracker", When.Attacks, "Prodigal Sorcerer", "1/1 20:20 0:0")]
    [InlineData("Iron Man, Modern Marvel", When.Attacks, "Sol Ring", "3/3 Flying 20:20 0:0")]
    [InlineData("Karplusan Hound", When.Attacks, "Teferi, Hero of Dominaria", "3/3 20:20 0:0")]
    [InlineData("Reclusive Wight", When.Upkeep, "Forest", "4/4 20:20 0:0")]
    [InlineData("Bloodhall Ooze", When.Upkeep, "Llanowar Elves|Royal Assassin", "3/3 20:20 0:0")]
    [InlineData("Bugenhagen, Wise Elder", When.Upkeep, "Colossal Dreadmaw", "1/3 Reach 20:20 0:0")]
    [InlineData("Exuberant Firestoker", When.End, "Serra Angel", "1/1 20:20 0:0")]
    [InlineData("Drumhunter", When.End, "Serra Angel", "2/2 20:20 0:0")]
    [InlineData("Sunseed Nurturer", When.End, "Serra Angel", "1/1 20:20 0:0")]
    [InlineData("Bull-Rush Bruiser", When.Attacks, "Prodigal Sorcerer", "4/3 20:20 0:0")]
    public void An_ability_with_an_if_takes_the_words_of_its_condition_exactly(string card, When when, string help, string expected) =>
        Assert.Equal(expected, Play(card, when, help, P0));

    [Theory]
    [InlineData("Bloodhall Ooze", When.Upkeep, "Llanowar Elves", "1/1 20:20 0:0")]
    [InlineData("Mirror-Sigil Sergeant", When.Upkeep, "Prodigal Sorcerer", "4/4 Trample 20:20 0:0")]
    [InlineData("Exuberant Firestoker", When.End, "Baneslayer Angel", "1/1 20:20 0:0")]
    [InlineData("Drumhunter", When.End, "Baneslayer Angel", "2/2 20:20 0:0")]
    [InlineData("Sunseed Nurturer", When.End, "Baneslayer Angel", "1/1 20:20 0:0")]
    public void Where_the_ability_says_may_its_controller_can_say_no(string card, When when, string help, string expected) =>
        Assert.Equal(expected, Play(card, when, help, P0, agent: new Do("P1", yes: false)));

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(1, 1, false)]
    public void Catapult_Fodder_turns_into_a_Captain_beside_two_more_tough_creatures(int walls, int theirs, bool turns)
    {
        var game = Start();
        for (var i = 0; i < walls; i++)
            Put(game, Creature("Wall", 0, 3), P0);
        for (var i = 0; i < theirs; i++)
            Put(game, Creature("Wall", 0, 3), P1);
        Put(game, Bear, P0);
        var fodder = Cast(game, "Catapult Fodder // Catapult Captain");
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("1/5", PT(game, fodder));
        Begin(game, Step.BeginCombat);
        Assert.Equal((turns ? "2/6" : "1/5", turns), (PT(game, fodder), game.State.Object(fodder).Card.Name == "Catapult Captain"));
    }

    [Fact]
    public void Catapult_Captain_throws_another_creature_for_the_toughness_it_had()
    {
        var game = Start(new Do("Wall|P1"));
        var wall = Put(game, Creature("Wall", 0, 3), P0);
        Put(game, Creature("Other Wall", 0, 3), P0);
        var captain = Put(game, "Catapult Fodder // Catapult Captain");
        Begin(game, Step.BeginCombat);
        Count(game, wall, "+1/+1", 2);
        Pay(game, captain, "{2}{B}{T}", "sacrifice");
        Assert.Equal((20, 15, Zone.Graveyard, true), (Life(game), Life(game, P1), In(game, wall), game.State.Object(captain).Tapped));
        Assert.Empty(Abilities(game, captain));
    }

    [Theory]
    [InlineData("Plains|Island|Swamp|Mountain|Seat of the Synod|Volcanic Island", 1)]
    [InlineData("Plains|Island|Swamp|Mountain|Seat of the Synod|Island", 0)]
    public void Field_of_the_Dead_counts_the_names_of_lands_itself_among_them(string lands, int zombies)
    {
        var game = Start();
        PutAll(game, lands, P0);
        var field = PlayLand(game, "Field of the Dead");
        Assert.True(game.State.Object(field).Tapped);
        Assert.Equal(Enumerable.Repeat("2/2 Black Zombie", zombies), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
        Enter(game, "Forest", P1);
        Enter(game, "Sol Ring");
        Assert.Equal(zombies, Tokens(game).Count);
        Enter(game, "Swamp");
        Assert.Equal(2 * zombies, Tokens(game).Count);
        Enter(game, "Forest");
        Assert.Equal(2 * zombies + 1, Tokens(game).Count);
    }

    static ManaPool PoolAfterTapping(Game game, ObjectId source, Color? color = null)
    {
        Drain(game);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new PriorityGiven(P0));
        game.TapsForManaByHand = [P0];
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == source && x.Color == color), P0);
        game.TapsForManaByHand = [];
        return game.P0().Pool;
    }

    [Theory]
    [InlineData("Field of the Dead", null)]
    [InlineData("Exuberant Firestoker", null)]
    [InlineData("Drumhunter", null)]
    [InlineData("Sunseed Nurturer", null)]
    [InlineData("Bugenhagen, Wise Elder", Color.Blue)]
    public void It_taps_for_one_mana(string card, Color? color)
    {
        var game = Start();
        var id = Enter(game, card);
        game.Emit(new Untapped(id));
        var pool = PoolAfterTapping(game, id, color);
        Assert.Equal((1, 1, true), (pool.Total, color is { } c ? pool.Of(c) : pool.Colorless, game.State.Object(id).Tapped));
    }

    [Theory]
    [InlineData("A|B|C|D", true)]
    [InlineData("A|B|C|C", false)]
    public void Lilianas_Contract_wins_with_four_demons_of_different_names(string names, bool won)
    {
        var game = Start();
        var contract = Cast(game, "Liliana's Contract");
        Assert.Equal("- 16:20 4:0", Sum(game, contract));
        foreach (var name in names.Split('|'))
            Put(game, Creature(name, 2, 2, "Demon"), P0);
        Put(game, Creature("E", 2, 2, "Demon"), P1);
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Null(game.State.Winner);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(won ? P0 : null, game.State.Winner);
    }

    [Theory]
    [InlineData("Gilded Lotus", "Sol Ring", 1)]
    [InlineData("Sol Ring", "Sol Ring", 1)]
    [InlineData("Sol Ring", "Gilded Lotus", 0)]
    [InlineData("Sol Ring", "Colossal Dreadmaw", 1)]
    [InlineData("", "Sol Ring", 0)]
    [InlineData("", "", 0)]
    public void Padeem_Consul_of_Innovation_draws_for_the_dearest_artifact(string mine, string theirs, int cards)
    {
        var game = Start();
        PutAll(game, mine, P0);
        PutAll(game, theirs, P1);
        Cast(game, "Padeem, Consul of Innovation");
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Padeem_Consul_of_Innovation_keeps_artifacts_from_opponents()
    {
        var game = Start(second: new Do("Sol Ring"));
        var ring = Put(game, "Sol Ring");
        var disenchant = Put(game, "Disenchant", P1, Zone.Hand);
        Assert.True(CanCast(game, disenchant, P1));
        Put(game, "Padeem, Consul of Innovation");
        Assert.False(CanCast(game, disenchant, P1));
        Assert.True(CanCast(game, Put(game, "Disenchant", P0, Zone.Hand)));
        Assert.True(Has(game, ring, "Hexproof"));
    }

    [Theory]
    [InlineData("Siren Stormtamer", 2)]
    [InlineData("Llanowar Elves", 0)]
    public void Dreamcaller_Siren_comes_at_instant_speed_and_taps_two_beside_another_pirate(string beside, int tapped)
    {
        var game = Start();
        Put(game, beside);
        Put(game, Bear, P1);
        Put(game, "Sol Ring", P1);
        var land = Put(game, "Forest", P1);
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        var siren = Cast(game, "Dreamcaller Siren");
        Assert.Equal((tapped, false, "3/3 Flash Flying 20:20 0:0"), (game.State.Battlefield.Count(x => x.Tapped), game.State.Object(land).Tapped, Sum(game, siren)));
    }

    [Theory]
    [InlineData("Serra Angel", 20)]
    [InlineData("Colossal Dreadmaw", 14)]
    public void Dreamcaller_Siren_blocks_only_fliers(string attacker, int life)
    {
        var game = Start();
        var siren = Put(game, "Dreamcaller Siren");
        var foe = Put(game, attacker, P1);
        Turn(game, P1);
        Fight(game, [foe], (siren, foe));
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("Llanowar Elves", true)]
    [InlineData("Prodigal Sorcerer", false)]
    public void Wildwood_Tracker_grows_as_it_blocks_too(string beside, bool grows)
    {
        var game = Start();
        Put(game, beside);
        var tracker = Put(game, "Wildwood Tracker");
        var foe = Put(game, Creature("Foe", 1, 2), P1);
        Turn(game, P1);
        Fight(game, [foe], (tracker, foe));
        Assert.Equal((20, grows ? "Battlefield,Graveyard" : "Graveyard,Battlefield"), (Life(game), Zones(game, tracker, foe)));
    }

    [Theory]
    [InlineData("Vraska, Golgari Queen", 22, 18)]
    [InlineData("Liliana of the Veil", 20, 20)]
    public void Vraskas_Conquistador_drains_as_it_blocks_too(string walker, int mine, int theirs)
    {
        var game = Start();
        Put(game, walker);
        var vampire = Put(game, "Vraska's Conquistador");
        var foe = Put(game, Bear, P1);
        Turn(game, P1);
        Fight(game, [foe], (vampire, foe));
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Captain America, First Avenger", 18)]
    [InlineData("Prodigal Sorcerer", 20)]
    public void Human_Torch_Johnny_Storm_burns_for_each_card_drawn_beside_another_hero(string beside, int life)
    {
        var game = Start();
        var torch = Cast(game, "Human Torch, Johnny Storm");
        Put(game, beside);
        Cast(game, "Divination");
        Assert.Equal($"2/2 Flying 20:{life} 2:0", Sum(game, torch));
        game.Draw(P1, 2);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(false, 4, true)]
    [InlineData(false, 3, false)]
    [InlineData(true, 6, false)]
    [InlineData(true, 7, true)]
    public void Human_Torch_Johnny_Storm_powers_up_once_cheaper_on_the_turn_he_came(bool later, int mana, bool can)
    {
        var game = Start();
        var torch = Cast(game, "Human Torch, Johnny Storm");
        if (later)
            Next(game, P0);
        Drain(game);
        game.Emit(new ManaAdded(P0, later ? Color.Red : null, mana));
        var offered = Abilities(game, torch);
        Assert.Equal(can, offered.Count == 1);
        if (!can)
            return;
        game.Take(offered[0], P0);
        Settle(game);
        Assert.Equal("5/5", PT(game, torch));
        Mana(game);
        Assert.Empty(Abilities(game, torch));
    }

    [Theory]
    [InlineData("Sol Ring", true)]
    [InlineData("Oversold Cemetery", true)]
    [InlineData("Llanowar Elves", false)]
    public void Moonlit_Scavengers_return_an_opponents_creature_with_an_artifact_or_enchantment(string beside, bool returned)
    {
        var game = Start();
        Put(game, beside);
        var bear = Put(game, Bear, P1);
        Cast(game, "Moonlit Scavengers");
        Assert.Equal((returned ? Zone.Hand : Zone.Battlefield, returned ? 1 : 0), (In(game, bear), Hand(game, P1)));
    }

    [Fact]
    public void Moonlit_Scavengers_cant_return_their_own_side()
    {
        var game = Start();
        Put(game, "Ornithopter");
        var scavengers = Cast(game, "Moonlit Scavengers");
        Assert.Equal("4/5 20:20 0:0", Sum(game, scavengers));
    }

    [Theory]
    [InlineData("Ornithopter|Iron Man, Modern Marvel", 1)]
    [InlineData("Serra Angel", 0)]
    public void Thopter_Spy_Network_draws_once_for_artifact_creatures_that_hit(string attackers, int cards)
    {
        var game = Start();
        Put(game, "Thopter Spy Network");
        var all = PutAll(game, attackers, P0);
        if (all.Length > 1)
            Count(game, all[1], "-1/-1", 1);
        var before = Hand(game);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, all);
        var drawn = Hand(game);
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, all);
        Assert.Equal((0, cards), (before, Hand(game) - drawn));
        Assert.True(Life(game, P1) < 20);
    }

    [Fact]
    public void Iron_Man_Modern_Marvel_strengthens_the_other_artifact_creatures()
    {
        var game = Start();
        var mine = Put(game, "Ornithopter");
        var theirs = Put(game, "Ornithopter", P1);
        var bear = Put(game, Bear, P0);
        var iron = Cast(game, "Iron Man, Modern Marvel");
        Assert.Equal("1/3 0/2 2/2 3/3", string.Join(" ", new[] { mine, theirs, bear, iron }.Select(x => PT(game, x))));
    }

    [Theory]
    [InlineData("Slavering Nulls", "Watery Grave", true, "20:18 0:1")]
    [InlineData("Slavering Nulls", "Watery Grave", false, "20:18 0:2")]
    [InlineData("Slavering Nulls", "Island", true, "20:18 0:2")]
    [InlineData("Shoreline Salvager", "Volcanic Island", true, "20:17 1:2")]
    [InlineData("Shoreline Salvager", "Volcanic Island", false, "20:17 0:2")]
    [InlineData("Shoreline Salvager", "Swamp", true, "20:17 0:2")]
    public void A_hit_pays_with_the_right_land_type(string card, string land, bool yes, string expected)
    {
        var game = Start(new Do(yes: yes));
        Put(game, land);
        Many(game, 2, P1, Zone.Hand);
        var id = Cast(game, card);
        game.Emit(new SummoningSicknessCleared(P0));
        var life = Life(game);
        Fight(game, [id]);
        Assert.Equal(expected, Sum(game).Replace($"{life}:", "20:"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void So_Shiny_taps_and_scries_only_beside_a_token_and_always_keeps_its_creature_tapped(bool token)
    {
        var game = Start(new Do("Foe"));
        if (token)
            Cast(game, "Raise the Alarm");
        var foe = Put(game, Creature("Foe"), P1);
        var shiny = Cast(game, "So Shiny");
        Assert.Equal((foe, token), (game.State.Object(shiny).AttachedTo.Value, game.State.Object(foe).Tapped));
        Assert.Equal(token ? [2] : [], game.Log.OfType<Scryed>().Select(x => x.Top.Count + x.Bottom.Count));
        game.Emit(new Tapped(foe));
        var other = Put(game, Bear, P1);
        game.Emit(new Tapped(other));
        Turn(game, P1);
        Combat(game, Step.Untap, []);
        Assert.Equal((true, false), (game.State.Object(foe).Tapped, game.State.Object(other).Tapped));
    }

    [Theory]
    [InlineData("Sol Ring", true)]
    [InlineData("Llanowar Elves", false)]
    public void Waylaying_Pirates_stun_with_an_artifact(string beside, bool stunned)
    {
        var game = Start();
        Put(game, beside);
        var foe = Put(game, Bear, P1);
        Cast(game, "Waylaying Pirates");
        Assert.Equal((stunned, stunned ? 1 : 0), (game.State.Object(foe).Tapped, Counters(game, foe, "stun")));
        Turn(game, P1);
        Combat(game, Step.Untap, []);
        Assert.Equal((stunned, 0), (game.State.Object(foe).Tapped, Counters(game, foe, "stun")));
        Turn(game, P1);
        Combat(game, Step.Untap, []);
        Assert.False(game.State.Object(foe).Tapped);
    }

    [Theory]
    [InlineData("Test Bear", true, true, 1)]
    [InlineData("Liliana of the Veil", true, true, 1)]
    [InlineData("Test Bear", true, false, 0)]
    [InlineData("Test Bear", false, true, 0)]
    [InlineData("Sol Ring", true, true, 0)]
    public void Ajanis_Last_Stand_is_given_up_for_an_avatar_as_a_creature_or_planeswalker_dies(string dead, bool mine, bool yes, int avatars)
    {
        var game = Start(new Do(yes: yes));
        var stand = Cast(game, "Ajani's Last Stand");
        var card = dead == "Test Bear" ? Bear : Named(dead);
        Dies(game, Put(game, card, mine ? P0 : P1));
        Assert.Equal((avatars == 1 ? Zone.Graveyard : Zone.Battlefield, avatars), (In(game, stand), On(game, Tokens(game).FirstOrDefault()?.Card.Name ?? "")));
        Assert.All(Tokens(game), x => Assert.Equal("4/4 White Avatar Flying", Tell(x, Now(game, x.Id))));
    }

    [Theory]
    [InlineData("Plains", true, 1)]
    [InlineData("Forest", true, 0)]
    [InlineData("Plains", false, 0)]
    public void Ajanis_Last_Stand_discarded_to_an_opponent_makes_an_avatar_beside_a_plains(string land, bool theirs, int avatars)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Put(game, land);
        var stand = Put(game, "Ajani's Last Stand", P0, Zone.Hand);
        if (theirs)
            Turn(game, P1);
        Begin(game, Step.Main1, theirs ? P1 : P0);
        Cast(game, "Mind Rot", theirs ? P1 : P0);
        Assert.Equal((Zone.Graveyard, avatars), (In(game, stand), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Island", true, 2, Zone.Exile)]
    [InlineData("Island", false, 1, Zone.Graveyard)]
    [InlineData("Swamp", true, 1, Zone.Graveyard)]
    public void Councils_Deliberation_comes_back_as_a_card_when_its_owner_scries_with_an_island(string land, bool yes, int more, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        Put(game, land);
        var council = Cast(game, "Council's Deliberation");
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, council)));
        Cast(game, "Opt", P1);
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, council)));
        Cast(game, "Opt");
        Assert.Equal((1 + more, zone), (Hand(game), In(game, council)));
    }

    [Theory]
    [InlineData("Llanowar Elves", "Royal Assassin", 19, 20)]
    [InlineData("Royal Assassin|Forest", "Sol Ring", 20, 19)]
    public void Urborg_Stalker_hurts_each_player_in_their_upkeep_for_what_isnt_black(string mine, string theirs, int left, int right)
    {
        var game = Start();
        PutAll(game, mine, P0);
        PutAll(game, theirs, P1);
        Cast(game, "Urborg Stalker");
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal((left, right), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Snow-Covered Forest", true, false)]
    [InlineData("Snow-Covered Forest", true, true)]
    [InlineData("Forest", false, false)]
    public void Blizzard_Strix_blinks_a_permanent_until_the_next_end_step_whoever_has_the_turn(string land, bool blinks, bool theirTurn)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, land);
        var bear = Put(game, Bear, P1);
        game.Emit(new ControlChanged(bear, P0));
        if (theirTurn)
        {
            Turn(game, P1);
            Begin(game, Step.Upkeep, P1);
        }
        var strix = Cast(game, "Blizzard Strix");
        Assert.Equal((blinks ? Zone.Exile : Zone.Battlefield, "3/2 Flash Flying 20:20 0:0"), (In(game, bear), Sum(game, strix)));
        Begin(game, Step.End, theirTurn ? P1 : P0);
        Assert.Equal((Zone.Battlefield, blinks ? P1 : P0), (In(game, bear), game.State.Object(bear).Controller));
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", Zone.Hand)]
    [InlineData("Llanowar Elves", Zone.Battlefield)]
    public void Sedraxis_Alchemist_returns_a_nonland_permanent_beside_a_blue_one(string beside, Zone zone)
    {
        var game = Start(new Do("Forest|Sol Ring"));
        Put(game, beside);
        var land = Put(game, "Forest", P1);
        var ring = Put(game, "Sol Ring", P1);
        Cast(game, "Sedraxis Alchemist");
        Assert.Equal((zone, Zone.Battlefield), (In(game, ring), In(game, land)));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    public void Supply_Caravan_brings_a_warrior_if_a_creature_of_its_side_is_tapped(bool mine, bool creature, int warriors)
    {
        var game = Start();
        game.Emit(new Tapped(Put(game, creature ? Bear : Named("Sol Ring"), mine ? P0 : P1)));
        Cast(game, "Supply Caravan");
        Assert.Equal(Enumerable.Repeat("1/1 White Warrior Vigilance", warriors), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
    }

    [Theory]
    [InlineData("Vraska, Golgari Queen", 25)]
    [InlineData("Liliana of the Veil", 20)]
    public void Attendant_of_Vraska_dies_for_life_equal_to_the_power_it_had(string walker, int life)
    {
        var game = Start();
        Put(game, walker);
        var attendant = Cast(game, "Attendant of Vraska");
        Count(game, attendant, "+1/+1", 2);
        Dies(game, attendant);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Mirror_Sigil_Sergeants_copies_copy_themselves()
    {
        var game = Start();
        Put(game, "Prodigal Sorcerer");
        var sergeant = Put(game, "Mirror-Sigil Sergeant");
        Count(game, sergeant, "+1/+1", 1);
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P0);
            Begin(game, Step.Upkeep);
        }
        Assert.Equal(Enumerable.Repeat("4/4 White Rhino Soldier Trample", 3), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
    }

    [Theory]
    [InlineData("Mirror-Sigil Sergeant", "gone 20:20 0:0 4/4 White Rhino Soldier Trample")]
    [InlineData("Kjeldoran Home Guard", "gone 20:20 0:0 0/1 White Deserter")]
    public void Its_token_comes_even_when_the_creature_is_gone_before_the_ability_resolves(string card, string expected)
    {
        var game = Start();
        Put(game, "Prodigal Sorcerer");
        var id = Put(game, card);
        Turn(game, P0);
        if (card == "Kjeldoran Home Guard")
        {
            var foe = Put(game, Creature("Foe", 0, 5), P1);
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage })
                Combat(game, step, [id], (foe, id));
            Open(game, Step.EndCombat);
        }
        else
            Open(game, Step.Upkeep);
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(expected, Sum(game, id));
    }

    [Theory]
    [InlineData("Virtus the Veiled", 18, "2/3")]
    [InlineData("Royal Assassin", 20, "1/3")]
    public void Brotherhood_Spy_slips_past_beside_a_legendary_assassin(string beside, int life, string size)
    {
        var game = Start();
        Put(game, beside);
        var foe = Put(game, Creature("Foe", 0, 5), P1);
        var spy = Cast(game, "Brotherhood Spy");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [spy], (foe, spy));
        Assert.Equal((life, size), (Life(game, P1), PT(game, spy)));
        Next(game, P1);
        Assert.Equal("1/3", PT(game, spy));
    }

    [Theory]
    [InlineData("Sickle Dancer", true)]
    [InlineData("Prodigal Sorcerer", false)]
    public void Aurora_Champion_taps_a_creature_beside_another_warrior(string beside, bool taps)
    {
        var game = Start();
        Put(game, beside);
        var foe = Put(game, Bear, P1);
        var champion = Cast(game, "Aurora Champion");
        Attack(game, champion);
        Assert.Equal(taps, game.State.Object(foe).Tapped);
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", true, 18)]
    [InlineData("Prodigal Sorcerer", false, 20)]
    [InlineData("Llanowar Elves", true, 20)]
    public void Kederekt_Parasite_may_sting_an_opponent_for_each_card_beside_a_red_permanent(string beside, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        Cast(game, "Kederekt Parasite");
        Put(game, beside == "Prodigal Sorcerer" ? Creature("Red", cost: "{R}") : Named(beside), P0);
        Cast(game, "Divination");
        Assert.Equal(20, Life(game));
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        Cast(game, "Divination", P1);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Lord_Skitters_Blessing_gives_a_role_and_a_card_a_turn_while_a_creature_is_enchanted()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Cast(game, "Lord Skitter's Blessing");
        Assert.Equal("3/3", PT(game, bear));
        Turn(game, P1);
        Combat(game, Step.Draw, []);
        Assert.Equal("20:20 0:1", string.Join(" ", Sum(game).Split(' ').Take(2)));
        Turn(game, P0);
        Combat(game, Step.Draw, []);
        Assert.Equal("19:20 2:1", string.Join(" ", Sum(game).Split(' ').Take(2)));
        Dies(game, bear);
        Assert.Equal("19:19 2:1", Sum(game));
        Turn(game, P0);
        Combat(game, Step.Draw, []);
        Assert.Equal("19:19 3:1", Sum(game));
    }

    [Theory]
    [InlineData("Serra Angel", 1)]
    [InlineData("Test Bear", 0)]
    public void Hunters_Talent_bites_then_helps_an_attacker_then_draws(string mine, int drawn)
    {
        var game = Start(new Do("Foe|" + mine));
        var hunter = Put(game, mine == "Test Bear" ? Bear : Named(mine), P0);
        var foe = Put(game, Creature("Foe", 1, 7), P1);
        var talent = Cast(game, "Hunter's Talent");
        var power = Now(game, hunter).Power;
        Assert.Equal((power, 0), (game.State.Object(foe).Damage, game.State.Object(hunter).Damage));
        Attack(game, hunter);
        Assert.Equal(power, Now(game, hunter).Power);
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.DoesNotContain(Abilities(game, talent), x => x.Text.Contains("level 3", StringComparison.OrdinalIgnoreCase));
        Pay(game, talent, "{1}{G}", "level 2");
        Attack(game, hunter);
        Assert.Equal((power + 1, true), (Now(game, hunter).Power, Has(game, hunter, "Trample")));
        Next(game, P0);
        Assert.Equal((power, false), (Now(game, hunter).Power, Has(game, hunter, "Trample")));
        Begin(game, Step.End);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.Main2);
        Pay(game, talent, "{3}{G}", "level 3");
        Begin(game, Step.End, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Stampede_Rider_grows_in_each_combat_also_the_opponents()
    {
        var game = Start();
        Put(game, "Serra Angel");
        var rider = Put(game, "Stampede Rider");
        Turn(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("3/4", PT(game, rider));
        Next(game, P0);
        Assert.Equal("2/3", PT(game, rider));
    }

    [Theory]
    [InlineData("Serra Angel", 17)]
    [InlineData("Ornery Dilophosaur", 20)]
    public void Territorial_Witchstalker_attacks_beside_a_strong_creature(string beside, int life)
    {
        var game = Start();
        Put(game, beside);
        var wolf = Cast(game, "Territorial Witchstalker");
        Assert.True(Has(game, wolf, "Defender"));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [wolf]);
        Assert.Equal(life, Life(game, P1));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, wolf));
    }

    [Theory]
    [InlineData("", "", 1)]
    [InlineData("", "Shivan Dragon", 1)]
    [InlineData("", "Colossal Dreadmaw", 0)]
    [InlineData("Colossal Dreadmaw", "Colossal Dreadmaw", 1)]
    public void Éomer_of_the_Riddermark_brings_a_soldier_if_the_strongest_creature_is_his_sides(string mine, string theirs, int soldiers)
    {
        var game = Start();
        PutAll(game, mine, P0);
        PutAll(game, theirs, P1);
        var eomer = Cast(game, "Éomer of the Riddermark");
        Combat(game, Step.DeclareAttackers, [eomer]);
        Assert.True(game.State.Object(eomer).Attacking);
        Assert.Equal(Enumerable.Repeat("1/1 White Human Soldier", soldiers), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
    }

    [Theory]
    [InlineData(true, "stun", 19)]
    [InlineData(true, "+1/+1", 19)]
    [InlineData(true, null, 20)]
    [InlineData(false, "+1/+1", 20)]
    public void Delta_Bloodflies_drain_beside_a_creature_with_any_counter(bool mine, string counter, int life)
    {
        var game = Start();
        var bear = Put(game, Bear, mine ? P0 : P1);
        var flies = Cast(game, "Delta Bloodflies");
        if (counter is not null)
            Count(game, bear, counter, 1);
        Attack(game, flies);
        Assert.Equal((life, true), (Life(game, P1), Has(game, flies, "Flying")));
    }

    [Theory]
    [InlineData(true, "+1/+1", 1)]
    [InlineData(true, "stun", 0)]
    [InlineData(false, "+1/+1", 0)]
    public void Zegana_Utopian_Speaker_draws_beside_a_grown_creature_and_adapts(bool mine, string counter, int cards)
    {
        var game = Start();
        var bear = Put(game, Bear, mine ? P0 : P1);
        Count(game, bear, counter, 1);
        var zegana = Cast(game, "Zegana, Utopian Speaker");
        Assert.Equal((cards, cards == 1, false), (Hand(game), Has(game, bear, "Trample"), Has(game, zegana, "Trample")));
        Pay(game, zegana, "{4}{G}{U}", "adapt");
        Assert.Equal(("8/8", true), (PT(game, zegana), Has(game, zegana, "Trample")));
        Pay(game, zegana, "{4}{G}{U}", "adapt");
        Assert.Equal("8/8", PT(game, zegana));
    }

    [Theory]
    [InlineData(true, "+1/+1", "3/3 1/1")]
    [InlineData(false, "+1/+1", "2/2 3/3")]
    [InlineData(true, "stun", "2/2 2/2")]
    public void Foundry_Hornet_shrinks_the_other_side_beside_a_grown_creature(bool mine, string counter, string sizes)
    {
        var game = Start();
        var (bear, foe, small) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Creature("Small", 1, 1), P1));
        Count(game, mine ? bear : foe, counter, 1);
        var hornet = Cast(game, "Foundry Hornet");
        var shrunk = sizes == "3/3 1/1";
        Assert.Equal((sizes, shrunk ? Zone.Graveyard : Zone.Battlefield, "2/3", true), ($"{PT(game, bear)} {PT(game, foe)}", In(game, small), PT(game, hornet), Has(game, hornet, "Flying")));
        Next(game, P1);
        Assert.Equal(sizes.Replace("1/1", "2/2"), $"{PT(game, bear)} {PT(game, foe)}");
    }

    [Theory]
    [InlineData("Pit Keeper", When.Enters, "2/1 20:20 0:0")]
    [InlineData("Oversold Cemetery", When.Upkeep, "- 20:20 0:0")]
    public void What_may_return_a_creature_card_can_leave_it(string card, When when, string expected) =>
        Assert.Equal(expected, Play(card, when, "Royal Assassin|Ornithopter|Llanowar Elves|Serra Angel", P0, zone: Zone.Graveyard, agent: new Do(yes: false)));

    [Theory]
    [InlineData("Sol Ring|Forest|Llanowar Elves|Oversold Cemetery|Liliana of the Veil|Ornithopter", "6/3 Trample 23:20 0:0")]
    [InlineData("Sol Ring|Forest|Llanowar Elves|Oversold Cemetery|Liliana of the Veil|Lightning Bolt", "3/3 23:20 0:0")]
    public void Exdeath_Void_Warlock_becomes_as_strong_as_the_permanent_cards_in_the_graveyard(string graveyard, string expected)
    {
        var game = Start();
        PutAll(game, graveyard, P0, Zone.Graveyard);
        var exdeath = Cast(game, "Exdeath, Void Warlock // Neo Exdeath, Dimension's End");
        Begin(game, Step.End, P1);
        Assert.Equal("3/3 23:20 0:0", Sum(game, exdeath));
        Begin(game, Step.End);
        Assert.Equal(expected, Sum(game, exdeath));
        if (!expected.StartsWith('6'))
            return;
        PutAll(game, "Lightning Bolt|Forest", P0, Zone.Graveyard);
        Assert.Equal("7/3", PT(game, exdeath));
    }

    /// <summary>Casts the card another way than from the hand for its cost: a prepared creature's copy, an adventure, a plot, a blitz; or, with none named, from where it is.</summary>
    static bool CastAs(Game game, ObjectId id, int? alternative = null, bool settle = true)
    {
        game.Emit(new PriorityGiven(P0));
        if (game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == id && (alternative is null || x.Alternative == alternative)) is not { } cast)
            return false;
        game.Take(cast, P0);
        if (settle)
            Settle(game);
        return true;
    }

    [Theory]
    [InlineData("Ornithopter|Sol Ring|Llanowar Elves", true)]
    [InlineData("Ornithopter|Sol Ring|Lightning Bolt", false)]
    public void Lorehold_Archivist_prepares_and_restores_a_relic_once(string graveyard, bool prepared)
    {
        var game = Start(new Do("Ornithopter"));
        var relic = PutAll(game, graveyard, P0, Zone.Graveyard)[0];
        var archivist = Cast(game, "Lorehold Archivist // Restore Relic");
        Assert.True(Has(game, archivist, "FirstStrike"));
        Mana(game);
        Assert.False(CastAs(game, archivist, Game.PreparedCopyCast));
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Main1);
        Mana(game);
        Assert.Equal(prepared, CastAs(game, archivist, Game.PreparedCopyCast));
        if (!prepared)
            return;
        Assert.Equal((Zone.Exile, Zone.Battlefield, "0/2 Artifact Thopter Flying"), (In(game, relic), In(game, archivist), Tokens(game).Select(x => Tell(x, Now(game, x.Id))).Single()));
        Mana(game);
        Assert.False(CastAs(game, archivist, Game.PreparedCopyCast));
    }

    static bool Affords(Game game, ObjectId id, Color color, int mana)
    {
        Drain(game);
        if (mana > 0)
            game.Emit(new ManaAdded(P0, color, mana));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id);
    }

    [Fact]
    public void Curious_Homunculus_pays_only_for_instants_and_sorceries()
    {
        var game = Start();
        var homunculus = Cast(game, "Curious Homunculus // Voracious Reader");
        game.Emit(new SummoningSicknessCleared(P0));
        var divination = Put(game, "Divination", P0, Zone.Hand);
        var sorcerer = Put(game, "Prodigal Sorcerer", P0, Zone.Hand);
        Assert.Equal((false, true), (Affords(game, sorcerer, Color.Blue, 2), Affords(game, divination, Color.Blue, 2)));
        CastAs(game, divination);
        Assert.Equal((true, 3), (game.State.Object(homunculus).Tapped, Hand(game)));
    }

    [Theory]
    [InlineData("Divination|Lightning Bolt|Opt", true)]
    [InlineData("Divination|Lightning Bolt|Ornithopter", false)]
    public void Curious_Homunculus_reads_itself_into_a_cheaper_caster(string graveyard, bool turns)
    {
        var game = Start();
        PutAll(game, graveyard, P0, Zone.Graveyard);
        var reader = Put(game, "Curious Homunculus // Voracious Reader");
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(turns ? "3/4" : "1/1", PT(game, reader));
        if (!turns)
            return;
        Begin(game, Step.Main1);
        var divination = Put(game, "Divination", P0, Zone.Hand);
        var sorcerer = Put(game, "Prodigal Sorcerer", P0, Zone.Hand);
        Assert.Equal((false, false, true), (Affords(game, sorcerer, Color.Blue, 2), Affords(game, divination, Color.Blue, 1), Affords(game, divination, Color.Blue, 2)));
        CastAs(game, divination);
        Assert.Equal("4/5", PT(game, reader));
        Cast(game, Bear);
        Assert.Equal("4/5", PT(game, reader));
    }

    [Theory]
    [InlineData(null, "Exile,Battlefield", "Battlefield,Battlefield")]
    [InlineData("Serra Angel", "Battlefield,Exile", "Battlefield,Battlefield")]
    [InlineData("", "Exile,Exile", "Exile,Exile")]
    public void Evercoat_Ursine_hides_two_cards_and_plays_one_free_for_each_hit(string refused, string first, string second)
    {
        var game = Start(new Do("Darksteel Colossus|Serra Angel", refused));
        foreach (var name in new[] { "Forest", "Serra Angel", "Forest", "Forest", "Darksteel Colossus", "Forest" })
            Top(game, name);
        var size = Library(game);
        var ursine = Cast(game, "Evercoat Ursine");
        var (colossus, angel) = (game.Find("Darksteel Colossus").Id, game.Find("Serra Angel").Id);
        Assert.Equal((Zone.Exile, Zone.Exile, size - 2, true), (In(game, colossus), In(game, angel), Library(game), game.State.Object(colossus).FaceDown));
        Drain(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [ursine], []);
        Assert.Equal(first, Zones(game, colossus, angel));
        Hit(game, ursine, P1, 1, combat: false);
        Assert.Equal(first, Zones(game, colossus, angel));
        Hit(game, ursine, P1, 1);
        Assert.Equal(second, Zones(game, colossus, angel));
        Assert.True(Has(game, ursine, "Trample"));
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(199, false)]
    public void Battle_of_Wits_wins_with_two_hundred_cards_in_the_library(int cards, bool won)
    {
        var game = Start();
        Cast(game, "Battle of Wits");
        Many(game, cards - Library(game), P0, Zone.Library);
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Null(game.State.Winner);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(won ? P0 : null, game.State.Winner);
    }

    [Fact]
    public void Shadowborn_Demon_destroys_a_creature_that_isnt_a_demon_even_ones_own()
    {
        var game = Start();
        var demon = Put(game, "Rakdos the Defiler", P1);
        var bear = Put(game, Bear, P0);
        var shadowborn = Cast(game, "Shadowborn Demon");
        Assert.Equal(("Battlefield,Graveyard,Battlefield", true), (Zones(game, demon, bear, shadowborn), Has(game, shadowborn, "Flying")));
    }

    [Theory]
    [InlineData(5, 0, true)]
    [InlineData(6, 0, false)]
    [InlineData(5, 1, false)]
    public void Shadowborn_Demon_eats_a_creature_each_upkeep_until_six_lie_in_the_graveyard(int dead, int more, bool eats)
    {
        var game = Start(new Do("Test Bear"));
        var shadowborn = Put(game, "Shadowborn Demon");
        Settle(game);
        var bear = Put(game, Bear, P0);
        foreach (var _ in Enumerable.Range(0, dead - game.P0().Graveyard.Count))
            Put(game, "Llanowar Elves", P0, Zone.Graveyard);
        Many(game, 3, P0, Zone.Graveyard);
        Turn(game, P0);
        Open(game, Step.Upkeep);
        foreach (var _ in Enumerable.Range(0, more))
            Put(game, "Llanowar Elves", P0, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Battlefield, eats ? Zone.Graveyard : Zone.Battlefield), (In(game, shadowborn), In(game, bear)));
    }

    [Theory]
    [InlineData("Serra Angel|Forest", "Royal Assassin", 21)]
    [InlineData("Sol Ring", "", 20)]
    [InlineData("Captain America, First Avenger", "", 21)]
    [InlineData("Royal Assassin", "", 20)]
    public void Zealots_en_Dal_reward_a_side_all_in_white(string mine, string theirs, int life)
    {
        var game = Start();
        PutAll(game, mine, P0);
        PutAll(game, theirs, P1);
        Cast(game, "Zealots en-Dal");
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(life, Life(game));
    }

    static void Hands(Game game, string hands)
    {
        var counts = hands.Split(':').Select(int.Parse).ToArray();
        foreach (var (player, count) in new[] { (P0, counts[0]), (P1, counts[1]) })
        {
            while (Hand(game, player) > count)
                game.MoveToZone(game.State.Player(player).Hand[0], Zone.Library, player);
            Many(game, count - Hand(game, player), player, Zone.Hand);
        }
    }

    [Theory]
    [InlineData("Thumbscrews", Step.Upkeep, 0, "5:0", "- 20:19 5:0")]
    [InlineData("Thumbscrews", Step.Upkeep, 0, "4:9", "- 20:20 4:9")]
    [InlineData("Thumbscrews", Step.Upkeep, 0, "5:0", "- 20:20 4:0", "4:0")]
    [InlineData("Thumbscrews", Step.Upkeep, 1, "5:5", "- 20:20 5:5")]
    [InlineData("Scalding Tongs", Step.Upkeep, 0, "3:9", "- 20:19 3:9")]
    [InlineData("Scalding Tongs", Step.Upkeep, 0, "4:0", "- 20:20 4:0")]
    [InlineData("Scalding Tongs", Step.Upkeep, 0, "3:0", "- 20:20 4:0", "4:0")]
    [InlineData("Ivory Crane Netsuke", Step.Upkeep, 0, "7:0", "- 24:20 7:0")]
    [InlineData("Ivory Crane Netsuke", Step.Upkeep, 0, "6:7", "- 20:20 6:7")]
    [InlineData("Ivory Crane Netsuke", Step.Upkeep, 1, "7:7", "- 20:20 7:7")]
    [InlineData("Ebony Owl Netsuke", Step.Upkeep, 1, "0:7", "- 20:16 0:7")]
    [InlineData("Ebony Owl Netsuke", Step.Upkeep, 1, "7:6", "- 20:20 7:6")]
    [InlineData("Ebony Owl Netsuke", Step.Upkeep, 0, "7:7", "- 20:20 7:7")]
    [InlineData("Ebony Owl Netsuke", Step.Upkeep, 1, "0:7", "- 20:20 0:6", "0:6")]
    [InlineData("Doctor Octopus, Master Planner", Step.End, 0, "3:0", "4/8 20:20 8:0")]
    [InlineData("Doctor Octopus, Master Planner", Step.End, 0, "3:0", "4/8 20:20 8:0", "5:0")]
    [InlineData("Doctor Octopus, Master Planner", Step.End, 0, "9:0", "4/8 20:20 9:0")]
    [InlineData("Doctor Octopus, Master Planner", Step.End, 1, "3:3", "4/8 20:20 3:3")]
    [InlineData("Damia, Sage of Stone", Step.Upkeep, 0, "2:0", "4/4 Deathtouch 20:20 7:0")]
    [InlineData("Damia, Sage of Stone", Step.Upkeep, 0, "2:0", "4/4 Deathtouch 20:20 7:0", "6:0")]
    [InlineData("Damia, Sage of Stone", Step.Upkeep, 0, "2:0", "4/4 Deathtouch 20:20 8:0", "8:0")]
    [InlineData("Damia, Sage of Stone", Step.Upkeep, 0, "8:0", "4/4 Deathtouch 20:20 8:0")]
    [InlineData("Hollowborn Barghest", Step.Upkeep, 0, "0:3", "7/6 20:18 0:3")]
    [InlineData("Hollowborn Barghest", Step.Upkeep, 0, "1:0", "7/6 20:20 1:0")]
    [InlineData("Hollowborn Barghest", Step.Upkeep, 1, "1:0", "7/6 20:18 1:0")]
    [InlineData("Hollowborn Barghest", Step.Upkeep, 1, "0:1", "7/6 20:20 0:1")]
    [InlineData("Brink of Madness", Step.Upkeep, 0, "0:3", "gone 20:20 0:0")]
    [InlineData("Brink of Madness", Step.Upkeep, 0, "1:3", "- 20:20 1:3")]
    [InlineData("Brink of Madness", Step.Upkeep, 0, "0:3", "- 20:20 1:3", "1:3")]
    [InlineData("Imaginary Pet", Step.Upkeep, 0, "1:0", "gone 20:20 2:0")]
    [InlineData("Imaginary Pet", Step.Upkeep, 0, "0:3", "4/4 20:20 0:3")]
    [InlineData("Imaginary Pet", Step.Upkeep, 1, "3:3", "4/4 20:20 3:3")]
    [InlineData("Davriel, Rogue Shadowmage", Step.Upkeep, 1, "5:1", "- 20:18 5:1")]
    [InlineData("Davriel, Rogue Shadowmage", Step.Upkeep, 1, "0:2", "- 20:20 0:2")]
    [InlineData("Davriel, Rogue Shadowmage", Step.Upkeep, 1, "0:1", "- 20:20 0:2", "0:2")]
    [InlineData("Davriel, Rogue Shadowmage", Step.Upkeep, 0, "0:0", "- 20:20 0:0")]
    [InlineData("Asylum Visitor", Step.Upkeep, 0, "0:3", "3/1 Madness 19:20 1:3")]
    [InlineData("Asylum Visitor", Step.Upkeep, 0, "1:0", "3/1 Madness 20:20 1:0")]
    [InlineData("Asylum Visitor", Step.Upkeep, 1, "3:0", "3/1 Madness 19:20 4:0")]
    [InlineData("Asylum Visitor", Step.Upkeep, 1, "0:1", "3/1 Madness 20:20 0:1")]
    [InlineData("Death of a Thousand Stings", Step.Upkeep, 0, "3:2", "gone 21:19 4:2")]
    [InlineData("Death of a Thousand Stings", Step.Upkeep, 0, "2:2", "gone 21:19 2:2")]
    [InlineData("Death of a Thousand Stings", Step.Upkeep, 1, "3:2", "gone 21:19 3:2")]
    [InlineData("Rekindled Flame", Step.Upkeep, 0, "0:0", "gone 20:16 1:0")]
    [InlineData("Rekindled Flame", Step.Upkeep, 0, "0:1", "gone 20:16 0:1")]
    [InlineData("Rekindled Flame", Step.Upkeep, 0, "0:0", "gone 20:16 0:1", "0:1")]
    public void An_ability_that_counts_hands_counts_them_as_it_triggers_and_as_it_resolves(string card, Step step, int whose, string hands, string expected, string later = null)
    {
        // The hands (mine:theirs) as the step begins, and with "later" as they are when the ability resolves.
        var game = Start(new Do("P1"));
        var id = Cast(game, card);
        Hands(game, hands);
        var turn = whose == 0 ? P0 : P1;
        Turn(game, turn);
        Open(game, step, turn);
        if (later is not null)
            Hands(game, later);
        Settle(game);
        Assert.Equal(expected, Sum(game, id));
        if (card is "Death of a Thousand Stings" or "Rekindled Flame")
            Assert.Equal(Hand(game) > int.Parse(hands.Split(':')[0]) ? Zone.Hand : Zone.Graveyard, In(game, id));
    }

    [Theory]
    [InlineData("Death of a Thousand Stings", "3:2")]
    [InlineData("Rekindled Flame", "0:0")]
    public void A_card_that_may_come_back_can_stay_in_the_graveyard(string card, string hands)
    {
        var game = Start(new Do("P1", yes: false));
        var id = Cast(game, card);
        Hands(game, hands);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, id));
    }

    [Theory]
    [InlineData("Thumbscrews", 5)]
    [InlineData("Scalding Tongs", 3)]
    public void An_artifact_that_burns_an_opponent_or_planeswalker_can_burn_the_planeswalker(string card, int hand)
    {
        var game = Start(new Do("Liliana of the Veil"));
        var walker = Put(game, "Liliana of the Veil", P1);
        Put(game, card);
        Hands(game, $"{hand}:0");
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 20), (Counters(game, walker, "loyalty"), Life(game, P1)));
    }

    [Theory]
    [InlineData("1:3", 1)]
    [InlineData("3:1", 0)]
    [InlineData("2:2", 0)]
    public void Sokenzan_Renegade_joins_the_player_with_the_most_cards(string hands, int whose)
    {
        var game = Start();
        var ogre = Cast(game, "Sokenzan Renegade");
        Hands(game, hands);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(whose, game.State.Object(ogre).Controller.Value);
        if (whose == 0)
            return;
        Hands(game, "4:1");
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(P0, game.State.Object(ogre).Controller);
    }

    [Fact]
    public void Sokenzan_Renegade_has_bushido()
    {
        var game = Start();
        var ogre = Put(game, "Sokenzan Renegade");
        var foe = Put(game, Creature("Foe", 3, 4), P1);
        Fight(game, [ogre], (foe, ogre));
        Assert.Equal("Battlefield,Graveyard", Zones(game, ogre, foe));
    }

    [Theory]
    [InlineData("1:3", true)]
    [InlineData("3:0", true)]
    [InlineData("2:2", false)]
    public void Naktamun_Lorespinner_prepares_its_wheel_when_any_hand_is_nearly_empty(string hands, bool prepared)
    {
        var game = Start();
        var jackal = Cast(game, "Naktamun Lorespinner // Wheel of Fortune");
        Hands(game, hands);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Main1);
        Mana(game);
        Assert.Equal(prepared, CastAs(game, jackal, Game.PreparedCopyCast));
        Assert.Equal(prepared ? "3/3 20:20 7:7" : $"3/3 20:20 {hands}", Sum(game, jackal));
        Mana(game);
        Assert.False(CastAs(game, jackal, Game.PreparedCopyCast));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Reaper_of_Night_flies_at_a_player_with_few_cards(int cards, bool flies)
    {
        var game = Start();
        var reaper = Put(game, "Reaper of Night // Harvest Fear");
        Hands(game, $"5:{cards}");
        Attack(game, reaper);
        Assert.Equal(flies, Has(game, reaper, "Flying"));
        Next(game, P1);
        Assert.False(Has(game, reaper, "Flying"));
    }

    [Fact]
    public void Reaper_of_Night_goes_on_its_adventure_first()
    {
        var game = Start();
        var reaper = Put(game, "Reaper of Night // Harvest Fear", P0, Zone.Hand);
        Hands(game, "1:3");
        Mana(game);
        Assert.True(CastAs(game, reaper, Game.BackFaceCast));
        Assert.Equal((Zone.Exile, 1), (In(game, reaper), Hand(game, P1)));
        Mana(game);
        Assert.True(CastAs(game, reaper));
        Assert.Equal("4/5 20:20 0:1", Sum(game, reaper));
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(13, true)]
    [InlineData(14, false)]
    public void Triskaidekaphile_wins_with_exactly_thirteen_cards_in_hand(int cards, bool won)
    {
        var game = Start();
        var wizard = Cast(game, "Triskaidekaphile");
        Pay(game, wizard, "{3}{U}", "draw");
        Assert.Equal(1, Hand(game));
        Hands(game, $"{cards}:13");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(($"{cards}:7", null), ($"{Hand(game)}:{Math.Min(7, Hand(game, P1))}", game.State.Winner));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(won ? P0 : null, game.State.Winner);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(4, 4)]
    [InlineData(5, 5)]
    public void Krang_Master_Mind_fills_the_hand_to_four_and_counts_artifacts(int hand, int after)
    {
        var game = Start();
        PutAll(game, "Sol Ring|Ornithopter|Gilded Lotus", P0);
        foreach (var artifact in game.State.Battlefield)
            game.Emit(new Tapped(artifact.Id));
        Put(game, "Sol Ring", P1);
        var krang = Put(game, "Krang, Master Mind", P0, Zone.Hand);
        Many(game, hand, P0, Zone.Hand);
        Assert.Equal((false, true), (Affords(game, krang, Color.Blue, 4), Affords(game, krang, Color.Blue, 5)));
        CastAs(game, krang);
        Assert.Equal((after, "4/4"), (Hand(game), PT(game, krang)));
    }

    [Fact]
    public void Doctor_Octopus_Master_Planner_leads_villains_and_keeps_eight_cards()
    {
        var game = Start();
        var octopus = Cast(game, "Doctor Octopus, Master Planner");
        var (mine, theirs) = (Put(game, "Scorpion, Seething Striker"), Put(game, "Scorpion, Seething Striker", P1));
        Assert.Equal("4/8 5/5 3/3", $"{PT(game, octopus)} {PT(game, mine)} {PT(game, theirs)}");
        Hands(game, "10:0");
        Next(game, P1);
        Assert.Equal(8, Hand(game));
    }

    [Fact]
    public void Damia_Sage_of_Stone_skips_the_draw_step()
    {
        var game = Start();
        var damia = Cast(game, "Damia, Sage of Stone");
        Turn(game, P0);
        Combat(game, Step.Draw, []);
        Assert.Equal((0, true), (Hand(game), Has(game, damia, "Deathtouch")));
        Turn(game, P1);
        Combat(game, Step.Draw, []);
        Assert.Equal(1, Hand(game, P1));
    }

    [Theory]
    [InlineData(0, 18, 16)]
    [InlineData(1, 20, 20)]
    public void Bloodhall_Priest_burns_as_it_enters_and_as_it_attacks_with_an_empty_hand(int hand, int entered, int attacked)
    {
        var game = Start(new Do("P1"));
        Many(game, hand, P0, Zone.Hand);
        var priest = Cast(game, "Bloodhall Priest");
        Assert.Equal(entered, Life(game, P1));
        Attack(game, priest);
        Assert.Equal(attacked, Life(game, P1));
    }

    [Theory]
    [InlineData("Bloodhall Priest", true, 18)]
    [InlineData("Bloodhall Priest", false, 20)]
    [InlineData("Asylum Visitor", true, 20)]
    [InlineData("Asylum Visitor", false, 20)]
    public void Discarded_with_madness_it_can_be_cast(string card, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var id = Put(game, card, P0, Zone.Hand);
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Drain(game);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        if (card == "Bloodhall Priest")
            game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Discard(P0, id);
        Settle(game);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Graveyard, life, yes ? 0 : card == "Asylum Visitor" ? 2 : 3), (In(game, id), Life(game, P1), game.P0().Pool.Total));
    }

    [Fact]
    public void Davriel_Rogue_Shadowmage_makes_a_player_discard_for_a_loyalty()
    {
        var game = Start(new Do("P1"));
        var davriel = Cast(game, "Davriel, Rogue Shadowmage");
        Hands(game, "1:2");
        Use(game, davriel, "discard");
        Assert.Equal((2, "- 20:20 1:1"), (Counters(game, davriel, "loyalty"), Sum(game, davriel)));
    }

    /// <summary>Lets one of the things happen that the abilities below look back at.</summary>
    static void Happen(Game game, string what)
    {
        var words = what.Split(' ');
        var who = words[0] is "my" or "I" ? P0 : P1;
        switch (string.Join(' ', words[1..]))
        {
            case "creature died": Dies(game, Put(game, Bear, who)); break;
            case "artifact died": Dies(game, Put(game, "Sol Ring", who)); break;
            case "permanent left": game.MoveToZone(Put(game, "Sol Ring", who), Zone.Exile); break;
            case "land was milled": game.MoveToZone(Put(game, "Forest", who, Zone.Library), Zone.Graveyard); break;
            case "instant was milled": game.MoveToZone(Put(game, "Opt", who, Zone.Library), Zone.Graveyard); break;
            case "token died": Dies(game, Put(game, Bear with { IsToken = true }, who)); break;
            case "life was lost": game.ChangeLife(who, -1, "lose"); break;
            case "life was gained": game.ChangeLife(who, 1, "gain"); break;
            case "creature attacked":
                var attacker = Put(game, Bear, who);
                Fight(game, [attacker]);
                game.MoveToZone(attacker, Zone.Library, who);
                Begin(game, Step.Main2, who);
                break;
            default: throw new ArgumentException(what);
        }
        Settle(game);
    }

    /// <summary>
    /// Lets it happen this turn (or last turn), casts the card afterwards and goes to the end step where it isn't about entering. Life is
    /// what the card itself changed.
    /// </summary>
    static string After(string what, string card, When when, bool lastTurn = false, PlayerId? whose = null)
    {
        var game = Start(new Do("P1"));
        Happen(game, what);
        if (lastTurn)
        {
            Turn(game, P0);
            Begin(game, Step.Main1);
        }
        var (mine, theirs) = (Life(game), Life(game, P1));
        var id = Cast(game, card);
        if (whose == P1)
        {
            Turn(game, P1);
            Happen(game, what);
            (mine, theirs) = (Life(game), Life(game, P1));
        }
        if (when != When.Enters)
            Begin(game, Step.End, whose);
        var told = Sum(game, id).Split(' ').ToList();
        var life = told.FindIndex(x => x.Contains(':'));
        told[life] = $"{Life(game) - mine:+0;-0;0}:{Life(game, P1) - theirs:+0;-0;0}";
        return string.Join(" ", told);
    }

    const string Died = "my creature died|their creature died|my token died", NotDied = "my artifact died|my permanent left|their life was lost|my land was milled";
    const string TheyLost = "their life was lost", TheyDidnt = "my life was lost|their life was gained|their creature died";
    const string Left = "my permanent left|my creature died|my token died", NotLeft = "their permanent left|their creature died|my land was milled";
    const string Descended = "my land was milled|my creature died|my artifact died", NotDescended = "their land was milled|my instant was milled|my token died|my permanent left";
    const string Gained = "my life was gained", NotGained = "their life was gained|my life was lost";

    [Theory]
    [InlineData("Emissary of the Sleepless", When.Enters, Died, NotDied, "2/4 Flying 0:0 0:0", " 1/1 White Spirit Flying")]
    [InlineData("Rictus Robber", When.Enters, Died, NotDied, "4/3 Plot 0:0 0:0", " 2/2 Black Blue Rogue Zombie")]
    [InlineData("Old Flitterfang", When.End, Died, NotDied, "3/4 Flying 0:0 0:0", " Food", true)]
    [InlineData("Twinblade Assassins", When.End, Died, NotDied, "5/4 0:0 0:0", "5/4 0:0 1:0")]
    [InlineData("Bulette", When.End, Died, NotDied, "3/3 0:0 0:0", "4/4 0:0 0:0")]
    [InlineData("Sabertooth Mauler", When.End, Died, NotDied, "3/3 0:0 0:0", "4/4 0:0 0:0")]
    [InlineData("Bat Whisperer", When.Enters, TheyLost, TheyDidnt, "4/2 0:0 0:0", " 1/1 Black Bat Flying")]
    [InlineData("Arrogant Outlaw", When.Enters, TheyLost, TheyDidnt, "3/2 0:0 0:0", "3/2 +2:-2 0:0")]
    [InlineData("Savage Gorger", When.End, TheyLost, TheyDidnt, "1/1 Flying 0:0 0:0", "2/2 Flying 0:0 0:0")]
    [InlineData("Lion Vulture", When.End, TheyLost, TheyDidnt, "2/2 Flying 0:0 0:0", "3/3 Flying 0:0 1:0")]
    [InlineData("Stromkirk Bloodthief", When.End, TheyLost, TheyDidnt, "2/2 0:0 0:0", "3/3 0:0 0:0")]
    [InlineData("Pegasus Guardian // Rescue the Foal", When.End, Left, NotLeft, "3/3 Flying 0:0 0:0", " 1/1 White Pegasus Flying")]
    [InlineData("Broodrage Mycoid", When.End, Descended, NotDescended, "4/3 0:0 0:0", " 1/1 Black Fungus")]
    [InlineData("Enterprising Scallywag", When.End, Descended, NotDescended, "2/2 0:0 0:0", " Treasure")]
    [InlineData("Crested Sunmare", When.End, Gained, NotGained, "5/5 0:0 0:0", " 5/5 White Horse Indestructible", true)]
    [InlineData("Tippy-Toe, Terrific Partner", When.End, Gained, NotGained, "2/4 0:0 0:0", "2/4 0:0 1:0")]
    [InlineData("Lucky the Pizza Dog", When.End, Gained, NotGained, "2/2 0:0 0:0", "3/3 0:0 0:0", true)]
    [InlineData("Nightsquad Commando", When.Enters, "my creature attacked", "my life was lost", "2/3 0:0 0:0", " 1/1 White Human Soldier")]
    [InlineData("Trynn, Champion of Freedom", When.End, "my creature attacked", "my life was lost", "3/3 Partner 0:0 0:0", " 1/1 White Human Soldier")]
    public void An_ability_that_looks_back_at_the_turn_counts_only_what_it_names(string card, When when, string counts, string doesnt, string nothing, string works, bool eachEndStep = false)
    {
        // It counts whatever happened this turn, also before the card came; not what happened the turn before, or to the wrong side.
        if (works.StartsWith(' '))
            works = nothing + works;
        foreach (var what in counts.Split('|'))
        {
            Assert.Equal((what, works), (what, After(what, card, when)));
            Assert.Equal((what, nothing), (what, After(what, card, when, lastTurn: true)));
            if (when == When.End && !what.EndsWith("attacked"))
                Assert.Equal((what, eachEndStep ? works : nothing), (what, After(what, card, when, whose: P1)));
        }
        foreach (var what in doesnt.Split('|'))
            Assert.Equal((what, nothing), (what, After(what, card, when)));
    }

    /// <summary>The same for what a line of life and hands doesn't show: tells whether the ability did its work.</summary>
    static void LooksBack(string counts, string doesnt, Func<string, bool> works)
    {
        foreach (var what in counts.Split('|'))
            Assert.Equal((what, true), (what, works(what)));
        foreach (var what in doesnt.Split('|'))
            Assert.Equal((what, false), (what, works(what)));
    }

    [Fact]
    public void Old_Flitterfang_eats_its_food_to_grow()
    {
        var game = Start();
        var rat = Cast(game, "Old Flitterfang");
        Mana(game);
        Assert.Empty(Abilities(game, rat));
        Happen(game, "their creature died");
        Begin(game, Step.End);
        Pay(game, rat, "{2}{B}", "sacrifice");
        Assert.Equal(("5/6", 0), (PT(game, rat), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, rat));
    }

    [Fact]
    public void Zombie_Ogre_ventures_after_a_death() =>
        LooksBack(Died, NotDied, what =>
        {
            var game = Start();
            Cast(game, "Zombie Ogre");
            Happen(game, what);
            Begin(game, Step.End, P1);
            Assert.Equal(0, game.P0().DungeonRoom);
            Begin(game, Step.End);
            Assert.Equal(0, game.P1().DungeonRoom);
            return game.P0().DungeonRoom == 1;
        });

    [Theory]
    [InlineData("Test Bear", "their creature died", 1)]
    [InlineData("Forest", "their creature died", 0)]
    [InlineData("Test Bear", "my permanent left", null)]
    public void Scorpion_Seething_Striker_lets_a_creature_connive_after_a_death(string top, string what, int? grows)
    {
        var game = Start(new Do("Scorpion, Seething Striker|Foe"));
        var scorpion = Cast(game, "Scorpion, Seething Striker");
        Put(game, Creature("Foe"), P1);
        Happen(game, what);
        var card = Top(game, top == "Forest" ? Named(top) : Bear);
        Begin(game, Step.End);
        Assert.Equal((grows ?? 0, grows is null ? Zone.Library : Zone.Graveyard, true), (Counters(game, scorpion), In(game, card), Has(game, scorpion, "Deathtouch")));
    }

    [Theory]
    [InlineData("their creature died", true, 0, 4)]
    [InlineData("their creature died", true, 1, 4)]
    [InlineData("their creature died", false, 0, 3)]
    [InlineData("my permanent left", true, 0, 3)]
    public void Lilianas_Scrounger_feeds_a_Liliana_after_a_death(string what, bool yes, int whose, int loyalty)
    {
        var game = Start(new Do(yes: yes));
        Cast(game, "Liliana's Scrounger");
        var liliana = Put(game, "Liliana of the Veil");
        var (vraska, theirs) = (Put(game, "Vraska, Golgari Queen"), Put(game, "Liliana of the Veil", P1));
        var before = Counters(game, vraska, "loyalty");
        Happen(game, what);
        Begin(game, Step.End, whose == 0 ? P0 : P1);
        Assert.Equal((loyalty, before, 3), (Counters(game, liliana, "loyalty"), Counters(game, vraska, "loyalty"), Counters(game, theirs, "loyalty")));
    }

    [Fact]
    public void Osai_Vultures_gather_one_carrion_counter_a_turn_and_spend_two()
    {
        var game = Start();
        var birds = Cast(game, "Osai Vultures");
        Happen(game, "my permanent left");
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, birds, "carrion"));
        Happen(game, "my creature died");
        Happen(game, "their creature died");
        Begin(game, Step.End);
        Assert.Equal((1, 0), (Counters(game, birds, "carrion"), Abilities(game, birds).Count));
        Turn(game, P1);
        Happen(game, "their creature died");
        Begin(game, Step.End, P1);
        Assert.Equal(2, Counters(game, birds, "carrion"));
        Pay(game, birds, text: "carrion");
        Assert.Equal((0, "2/2", true), (Counters(game, birds, "carrion"), PT(game, birds), Has(game, birds, "Flying")));
        Next(game, P0);
        Assert.Equal("1/1", PT(game, birds));
    }

    [Theory]
    [InlineData("my creature died", false)]
    [InlineData("my permanent left", true)]
    public void Sabertooth_Mauler_untaps_after_a_death(string what, bool tapped)
    {
        var game = Start();
        var cat = Put(game, "Sabertooth Mauler");
        game.Emit(new Tapped(cat));
        Happen(game, what);
        Begin(game, Step.End);
        Assert.Equal(tapped, game.State.Object(cat).Tapped);
    }

    [Fact]
    public void Famished_Foragers_find_red_mana_when_an_opponent_was_hurt()
    {
        LooksBack(TheyLost, TheyDidnt, what =>
        {
            var game = Start();
            Happen(game, what);
            Cast(game, "Famished Foragers", settle: false);
            Drain(game);
            Settle(game);
            var pool = game.P0().Pool;
            Assert.Equal(pool.Total, pool.Of(Color.Red));
            return pool.Total == 3;
        });
        var other = Start();
        var foragers = Put(other, "Famished Foragers");
        Mana(other);
        Assert.Empty(Abilities(other, foragers));
        var land = Put(other, "Forest", P0, Zone.Hand);
        Pay(other, foragers, "{2}{R}", "discard");
        Assert.Equal((Zone.Graveyard, 1), (In(other, land), Hand(other)));
    }

    [Fact]
    public void Bloodtithe_Collector_takes_a_card_when_an_opponent_was_hurt() =>
        LooksBack(TheyLost, TheyDidnt, what =>
        {
            var game = Start();
            Hands(game, "2:2");
            Happen(game, what);
            var vampire = Cast(game, "Bloodtithe Collector");
            Assert.True(Has(game, vampire, "Flying"));
            Assert.Equal(2, Hand(game));
            return Hand(game, P1) == 1;
        });

    [Fact]
    public void Stromkirk_Bloodthief_feeds_any_vampire_of_its_side()
    {
        var game = Start(new Do("Savage Gorger|Test Bear|Bat Whisperer"));
        var ids = new[] { Put(game, "Savage Gorger", P1), Put(game, Bear, P0), Put(game, "Bat Whisperer"), Put(game, "Stromkirk Bloodthief") };
        game.ChangeLife(P1, -1, "lose");
        game.ChangeLife(P1, 1, "gain");
        Begin(game, Step.End);
        Assert.Equal([0, 0, 1, 0], ids.Select(x => Counters(game, x)));
    }

    [Fact]
    public void Pegasus_Guardian_rescues_a_foal_then_comes_and_sees_a_pegasus()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P1);
        game.Emit(new ControlChanged(bear, P0));
        Count(game, bear, "+1/+1", 1);
        var guardian = Put(game, "Pegasus Guardian // Rescue the Foal", P0, Zone.Hand);
        Mana(game);
        Assert.True(CastAs(game, guardian, Game.BackFaceCast));
        Assert.Equal((Zone.Exile, Zone.Battlefield, 0, P1), (In(game, guardian), In(game, bear), Counters(game, bear), game.State.Object(bear).Controller));
        Mana(game);
        Assert.True(CastAs(game, guardian));
        Begin(game, Step.End);
        Assert.Equal("3/3 Flying 20:20 0:0 1/1 White Pegasus Flying", Sum(game, guardian));
    }

    [Fact]
    public void Shortcut_to_Mushrooms_tempts_and_grows_a_creature_after_a_loss() =>
        LooksBack(Left, NotLeft, what =>
        {
            var game = Start(new Do("Friend"));
            var (friend, foe) = (Put(game, Creature("Friend"), P0), Put(game, Creature("Friend"), P1));
            Cast(game, "Shortcut to Mushrooms");
            Assert.Equal((1, friend), (game.P0().RingTempted, game.P0().RingBearer.Value));
            Happen(game, what);
            Begin(game, Step.End, P1);
            Assert.Equal(0, Counters(game, friend));
            Begin(game, Step.End);
            Assert.Equal(0, Counters(game, foe));
            return Counters(game, friend) == 1;
        });

    [Fact]
    public void Minthara_Merciless_Soul_learns_from_losses_for_her_whole_side() =>
        LooksBack(Left, NotLeft, what =>
        {
            var game = Start();
            var minthara = Cast(game, "Minthara, Merciless Soul");
            var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
            Happen(game, what);
            Begin(game, Step.End, P1);
            Assert.Equal("2/2", PT(game, minthara));
            Begin(game, Step.End);
            var grown = game.P0().CountersOf("experience") == 1;
            Assert.Equal((grown ? "3/2 3/2 2/2" : "2/2 2/2 2/2", 0), ($"{PT(game, minthara)} {PT(game, mine)} {PT(game, theirs)}", game.P1().CountersOf("experience")));
            return grown;
        });

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(2, 2, false)]
    [InlineData(2, 3, true)]
    public void Minthara_Merciless_Soul_is_warded_by_her_experience(int experience, int mana, bool dies)
    {
        var game = Start(second: new Do("Minthara, Merciless Soul"));
        var minthara = Put(game, "Minthara, Merciless Soul");
        if (experience > 0)
            game.Emit(new PlayerCountersChanged(P0, "experience", experience));
        Assert.Equal($"{2 + experience}/2", PT(game, minthara));
        var shock = Put(game, "Shock", P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, mana));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal((dies ? Zone.Graveyard : Zone.Battlefield, Zone.Graveyard, dies ? 0 : mana - 1), (In(game, minthara), In(game, shock), game.P1().Pool.Total));
    }

    [Fact]
    public void Lulu_Loyal_Hollyphant_strengthens_and_untaps_the_tapped_after_a_loss() =>
        LooksBack(Left, NotLeft, what =>
        {
            var game = Start();
            var lulu = Cast(game, "Lulu, Loyal Hollyphant");
            Assert.True(Has(game, lulu, "Flying"));
            var (tapped, untapped, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
            game.Emit(new Tapped(tapped));
            game.Emit(new Tapped(theirs));
            Happen(game, what);
            Begin(game, Step.End);
            Assert.Equal((0, 0, true), (Counters(game, untapped), Counters(game, theirs), game.State.Object(theirs).Tapped));
            Assert.Equal(Counters(game, tapped) == 1, !game.State.Object(tapped).Tapped);
            return Counters(game, tapped) == 1;
        });

    [Theory]
    [InlineData("P0", "Silvar, Devourer of the Free", Zone.Hand)]
    [InlineData("P1", "Silvar, Devourer of the Free", Zone.Library)]
    [InlineData("P0", "Serra Angel", Zone.Library)]
    public void Trynn_Champion_of_Freedom_brings_her_partner_from_the_library(string target, string name, Zone zone)
    {
        var game = Start(new Do(target));
        Top(game, "Forest");
        var card = Put(game, name, P0, Zone.Library);
        Cast(game, "Trynn, Champion of Freedom");
        Assert.Equal(zone, In(game, card));
    }

    [Fact]
    public void Bennie_Bracks_Zoologist_is_cast_with_the_help_of_creatures()
    {
        var game = Start();
        var bennie = Put(game, "Bennie Bracks, Zoologist", P0, Zone.Hand);
        Assert.False(Affords(game, bennie, Color.White, 2));
        var bears = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        Assert.True(Affords(game, bennie, Color.White, 2));
        CastAs(game, bennie);
        Assert.Equal((Zone.Battlefield, 0), (In(game, bennie), game.P0().Pool.Total));
        Assert.All(bears, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 0)]
    [InlineData(false, false, 0)]
    public void Bennie_Bracks_Zoologist_draws_in_each_end_step_after_making_a_token(bool mine, bool lastTurn, int cards)
    {
        var game = Start();
        Cast(game, "Bennie Bracks, Zoologist");
        for (var i = 1; i <= 2; i++)
        {
            var turn = i == 1 ? P0 : P1;
            Cast(game, "Raise the Alarm", mine ? P0 : P1);
            if (lastTurn)
                Turn(game, turn);
            Begin(game, Step.End, turn);
            Assert.Equal(i * cards, Hand(game));
            Turn(game, P1);
        }
    }

    [Fact]
    public void Broodrage_Mycoids_fungus_cant_block()
    {
        var game = Start();
        Put(game, "Broodrage Mycoid");
        Happen(game, "my land was milled");
        Begin(game, Step.End);
        var fungus = Tokens(game).Single().Id;
        var foe = Put(game, Bear, P1);
        Turn(game, P1);
        Fight(game, [foe], (fungus, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, fungus)));
    }

    [Fact]
    public void Ruin_Lurker_Bat_scries_after_descending() =>
        LooksBack(Descended, NotDescended, what =>
        {
            var game = Start();
            var bat = Cast(game, "Ruin-Lurker Bat");
            Assert.Equal("1/1 Flying Lifelink", string.Join(" ", Sum(game, bat).Split(' ').Take(3)));
            Happen(game, what);
            Begin(game, Step.End, P1);
            Assert.Empty(game.Log.OfType<Scryed>());
            Begin(game, Step.End);
            return game.Log.OfType<Scryed>().SingleOrDefault() is { Surveil: false } scryed && scryed.Player == P0 && scryed.Top.Count + scryed.Bottom.Count == 1;
        });

    [Fact]
    public void Canonized_in_Blood_grows_a_creature_after_descending_and_becomes_a_demon()
    {
        LooksBack(Descended, NotDescended, what =>
        {
            var game = Start(new Do("Friend"));
            var (friend, foe) = (Put(game, Creature("Friend"), P0), Put(game, Creature("Friend"), P1));
            Cast(game, "Canonized in Blood");
            Happen(game, what);
            Begin(game, Step.End);
            Assert.Equal(0, Counters(game, foe));
            return Counters(game, friend) == 1;
        });
        var other = Start();
        var blood = Put(other, "Canonized in Blood");
        Pay(other, blood, "{5}{B}{B}", "sacrifice");
        Assert.Equal("gone 20:20 0:0 4/3 Black White Demon Vampire Flying", Sum(other, blood));
    }

    [Fact]
    public void Courier_Bat_fetches_a_creature_card_after_a_gain_of_life() =>
        LooksBack(Gained, NotGained, what =>
        {
            var game = Start();
            var (elves, ring, theirs) = (Put(game, "Llanowar Elves", P0, Zone.Graveyard), Put(game, "Sol Ring", P0, Zone.Graveyard), Put(game, "Llanowar Elves", P1, Zone.Graveyard));
            Happen(game, what);
            var bat = Cast(game, "Courier Bat");
            Assert.Equal(("Graveyard,Graveyard", true), (Zones(game, ring, theirs), Has(game, bat, "Flying")));
            return In(game, elves) == Zone.Hand;
        });

    [Fact]
    public void Crested_Sunmare_protects_other_horses_only()
    {
        var game = Start();
        var first = Put(game, "Crested Sunmare");
        Assert.False(Has(game, first, "Indestructible"));
        var horse = Put(game, Creature("Pony", type: "Horse"), P0);
        var (bear, theirs) = (Put(game, Bear, P0), Put(game, Creature("Pony", type: "Horse"), P1));
        Assert.Equal((true, false, false, false), (Has(game, horse, "Indestructible"), Has(game, bear, "Indestructible"), Has(game, theirs, "Indestructible"), game.Destroy(horse)));
    }

    [Fact]
    public void Tippy_Toe_Terrific_Partner_adds_a_food_to_tokens()
    {
        var game = Start();
        Put(game, "Tippy-Toe, Terrific Partner");
        Cast(game, "Raise the Alarm");
        Assert.Equal("20:20 0:0 1/1 White Soldier 1/1 White Soldier Food", Sum(game));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((3, 2), (Tokens(game).Count, Tokens(game, P1).Count));
        var food = Tokens(game).Single(x => x.Card.Subtypes.Contains("Food")).Id;
        Use(game, food, "sacrifice");
        Assert.Equal((23, 2), (Life(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(4, 4, false)]
    [InlineData(4, 5, true)]
    [InlineData(9, 1, false)]
    [InlineData(9, 2, true)]
    [InlineData(0, 8, false)]
    public void Sproutback_Trudge_costs_less_for_the_life_gained(int gained, int mana, bool can)
    {
        var game = Start();
        if (gained > 0)
            game.ChangeLife(P0, gained, "gain");
        game.ChangeLife(P0, -3, "lose");
        game.ChangeLife(P1, 5, "gain");
        var trudge = Put(game, "Sproutback Trudge", P0, Zone.Hand);
        Assert.Equal(can, Affords(game, trudge, Color.Green, mana));
        if (!can)
            return;
        CastAs(game, trudge);
        Assert.Equal(("9/7", true), (PT(game, trudge), Has(game, trudge, "Trample")));
    }

    [Theory]
    [InlineData(7, 2, true, Zone.Battlefield)]
    [InlineData(7, 1, true, Zone.Graveyard)]
    [InlineData(7, 2, false, Zone.Graveyard)]
    [InlineData(0, 9, true, Zone.Graveyard)]
    public void Sproutback_Trudge_grows_again_from_the_graveyard_for_its_cost(int gained, int mana, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var trudge = Put(game, "Sproutback Trudge", P0, Zone.Graveyard);
        if (gained > 0)
            game.ChangeLife(P0, gained, "gain");
        game.Emit(new ManaAdded(P0, Color.Green, mana));
        Begin(game, Step.End);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : mana), (In(game, trudge), game.P0().Pool.Total));
        if (zone == Zone.Graveyard)
            Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == trudge);
    }

    [Theory]
    [InlineData("Sabertooth Mauler", 0, 1)]
    [InlineData("Karplusan Hound", 0, 1)]
    [InlineData("Captain America, First Avenger", 0, 1)]
    [InlineData("Llanowar Elves", 0, 0)]
    [InlineData("Karplusan Hound", 1, 0)]
    public void Lucky_the_Pizza_Dog_gets_food_for_each_cat_dog_or_hero_spell(string spell, int by, int foods)
    {
        var game = Start();
        Cast(game, "Lucky the Pizza Dog");
        Assert.Empty(Tokens(game));
        if (by == 1)
        {
            Turn(game, P1);
            Begin(game, Step.Main1, P1);
        }
        Cast(game, spell, by == 0 ? P0 : P1);
        Assert.Equal(Enumerable.Repeat("Food", foods), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
    }

    [Fact]
    public void Witch_of_the_Moors_takes_a_creature_and_returns_one_after_a_gain_of_life() =>
        LooksBack(Gained, NotGained, what =>
        {
            var game = Start(second: new Do("Lesser"));
            var witch = Cast(game, "Witch of the Moors");
            Assert.True(Has(game, witch, "Deathtouch"));
            var (lesser, greater) = (Put(game, Creature("Lesser"), P1), Put(game, "Serra Angel", P1));
            var elves = Put(game, "Llanowar Elves", P0, Zone.Graveyard);
            Happen(game, what);
            Begin(game, Step.End);
            var worked = In(game, elves) == Zone.Hand;
            Assert.Equal((worked ? Zone.Graveyard : Zone.Battlefield, "Battlefield,Battlefield"), (In(game, lesser), Zones(game, greater, witch)));
            return worked;
        });

    [Fact]
    public void Witch_of_the_Moors_takes_a_creature_also_with_none_to_return()
    {
        var game = Start();
        Put(game, "Witch of the Moors");
        var foe = Put(game, Bear, P1);
        Happen(game, "my life was gained");
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 0), (In(game, foe), Hand(game)));
    }

    [Fact]
    public void Starlit_Soothsayer_surveils_after_life_was_gained_or_lost() =>
        LooksBack("my life was gained|my life was lost", "their life was gained|their life was lost|my creature died", what =>
        {
            var game = Start();
            var bat = Cast(game, "Starlit Soothsayer");
            Assert.True(Has(game, bat, "Flying"));
            Happen(game, what);
            Begin(game, Step.End);
            return game.Log.OfType<Scryed>().SingleOrDefault() is { Surveil: true } seen && seen.Player == P0 && seen.Top.Count + seen.Bottom.Count == 1;
        });

    [Theory]
    [InlineData("my life was lost", 0, "2/2", 22)]
    [InlineData("my life was lost", 1, "2/2", 22)]
    [InlineData("their life was lost", 1, "1/1", 21)]
    public void Paladin_of_Atonement_atones_each_upkeep_for_life_lost_last_turn(string what, int next, string size, int life)
    {
        var game = Start();
        var paladin = Cast(game, "Paladin of Atonement");
        Happen(game, what);
        game.ChangeLife(P0, 20 - Life(game), "gain");
        Begin(game, Step.Upkeep);
        Assert.Equal("1/1", PT(game, paladin));
        Turn(game, next == 0 ? P0 : P1);
        Begin(game, Step.Upkeep, next == 0 ? P0 : P1);
        Assert.Equal(size, PT(game, paladin));
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(size, PT(game, paladin));
        Dies(game, paladin);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("attacks", "1/5", 1)]
    [InlineData("blocks", "1/5", 1)]
    [InlineData("stays", "1/6", 0)]
    [InlineData("dies", null, 0)]
    public void Kjeldoran_Home_Guard_loses_a_deserter_after_each_combat_it_was_in(string does, string size, int deserters)
    {
        var game = Start();
        var guard = Cast(game, "Kjeldoran Home Guard");
        game.Emit(new SummoningSicknessCleared(P0));
        var other = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        if (does is "attacks" or "dies")
        {
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
                Combat(game, step, [guard]);
            if (does == "dies")
                Dies(game, guard);
            foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
                Combat(game, step, [guard]);
        }
        else if (does == "blocks")
        {
            Turn(game, P1);
            Fight(game, [foe], (guard, foe));
        }
        else
            Fight(game, [other]);
        Assert.Equal((size, size is null ? 0 : does == "stays" ? 0 : 1), (size is null ? null : PT(game, guard), Counters(game, guard, "-0/-1")));
        Assert.Equal(Enumerable.Repeat("0/1 White Deserter", deserters), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
    }

    [Theory]
    [InlineData(0, 6, false)]
    [InlineData(2, 5, true)]
    [InlineData(2, 4, false)]
    public void Riders_of_the_Mark_cost_less_for_each_human(int humans, int mana, bool can)
    {
        var game = Start();
        for (var i = 0; i < humans; i++)
            Put(game, "Resistance Squad");
        Put(game, "Resistance Squad", P1);
        var riders = Put(game, "Riders of the Mark", P0, Zone.Hand);
        Assert.Equal(can, Affords(game, riders, Color.Red, mana));
    }

    [Theory]
    [InlineData(true, 0, 4)]
    [InlineData(true, 1, 5)]
    [InlineData(false, 0, 0)]
    public void Riders_of_the_Mark_go_home_after_attacking_and_leave_soldiers_for_their_toughness(bool attacks, int counters, int soldiers)
    {
        var game = Start();
        var riders = Cast(game, "Riders of the Mark");
        if (counters > 0)
            Count(game, riders, "+1/+1", counters);
        Assert.Equal((true, true), (Has(game, riders, "Haste"), Has(game, riders, "Trample")));
        if (attacks)
            Fight(game, [riders]);
        Begin(game, Step.End);
        Assert.Equal((attacks ? Zone.Hand : Zone.Battlefield, attacks ? 13 - counters : 20), (In(game, riders), Life(game, P1)));
        Assert.Equal(Enumerable.Repeat("1/1 White Human Soldier", soldiers), Tokens(game).Select(x => Tell(x, Now(game, x.Id))));
    }

    [Fact]
    public void Riders_of_the_Mark_leave_no_soldiers_when_they_are_gone_before()
    {
        var game = Start();
        var riders = Put(game, "Riders of the Mark");
        Fight(game, [riders]);
        Open(game, Step.End);
        game.MoveToZone(riders, Zone.Hand);
        Settle(game);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true, false, Zone.Battlefield)]
    [InlineData(false, false, Zone.Graveyard)]
    [InlineData(true, true, Zone.Graveyard)]
    public void Wave_of_Rats_returns_if_it_hit_a_player_this_turn(bool hits, bool later, Zone zone)
    {
        var game = Start();
        var rats = Cast(game, "Wave of Rats");
        game.Emit(new SummoningSicknessCleared(P0));
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Fight(game, [rats], hits ? [] : [(wall, rats)]);
        Assert.Equal(hits ? 16 : 20, Life(game, P1));
        if (later)
            Next(game, P1);
        Dies(game, rats);
        Assert.Equal(zone, In(game, rats));
    }

    [Fact]
    public void Wave_of_Rats_cast_with_blitz_draws_and_comes_back()
    {
        var game = Start();
        var rats = Put(game, "Wave of Rats", P0, Zone.Hand);
        Mana(game);
        Assert.True(CastAs(game, rats, -22));
        Assert.Equal((true, true), (Has(game, rats, "Haste"), Has(game, rats, "Trample")));
        Fight(game, [rats]);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, false, 1), (In(game, rats), Has(game, rats, "Haste"), Hand(game)));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, rats));
    }

    [Theory]
    [InlineData(true, "2/2")]
    [InlineData(false, "3/3")]
    public void Air_Nomad_Student_grows_in_a_turn_without_attacking(bool attacks, string size)
    {
        var game = Start();
        var student = Cast(game, "Air Nomad Student");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, attacks ? [student] : []);
        Begin(game, Step.End, P1);
        Assert.Equal("2/2", PT(game, student));
        Begin(game, Step.End);
        Assert.Equal((size, true), (PT(game, student), Has(game, student, "Flying")));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(3, 1, true)]
    [InlineData(2, 0, false)]
    public void Bloodline_Recollector_prepares_after_three_deaths_in_any_turn(int deaths, int whose, bool prepared)
    {
        var game = Start(new Do("P1"));
        var vampire = Cast(game, "Bloodline Recollector // Ancestral Craving");
        var turn = whose == 0 ? P0 : P1;
        Turn(game, turn);
        for (var i = 0; i < deaths; i++)
            Happen(game, i == 0 ? "my creature died" : "their creature died");
        Happen(game, "my artifact died");
        Begin(game, Step.End, turn);
        Mana(game);
        Assert.Equal(prepared, CastAs(game, vampire, Game.PreparedCopyCast));
        Assert.Equal(prepared ? "20:17 0:3" : "20:20 0:0", Sum(game));
        Mana(game);
        Assert.False(CastAs(game, vampire, Game.PreparedCopyCast));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Emeritus_of_Woe_enters_prepared_and_is_again_after_two_deaths(int deaths, bool again)
    {
        var game = Start(new Do("Serra Angel"));
        var angel = Put(game, "Serra Angel", P0, Zone.Library);
        var emeritus = Cast(game, "Emeritus of Woe // Demonic Tutor");
        Mana(game);
        Assert.True(CastAs(game, emeritus, Game.PreparedCopyCast));
        Assert.Equal((Zone.Hand, 1), (In(game, angel), Hand(game)));
        Mana(game);
        Assert.False(CastAs(game, emeritus, Game.PreparedCopyCast));
        for (var i = 0; i < deaths; i++)
            Happen(game, "their creature died");
        Begin(game, Step.End, P1);
        Assert.False(Game.IsPrepared(game.State.Object(emeritus)));
        Begin(game, Step.End);
        Assert.Equal(again, Game.IsPrepared(game.State.Object(emeritus)));
        Next(game, P0);
        Mana(game);
        Assert.Equal(again, CastAs(game, emeritus, Game.PreparedCopyCast));
    }

    [Theory]
    [InlineData(1, false, Zone.Battlefield)]
    [InlineData(0, false, Zone.Graveyard)]
    [InlineData(2, true, Zone.Graveyard)]
    public void Darklight_Phoenix_rises_in_combat_after_two_deaths_its_own_among_them(int others, bool lastTurn, Zone zone)
    {
        var game = Start();
        var phoenix = Cast(game, "Darklight Phoenix");
        Assert.Equal((true, true), (Has(game, phoenix, "Flying"), Has(game, phoenix, "Haste")));
        Dies(game, phoenix);
        for (var i = 0; i < others; i++)
            Happen(game, "their creature died");
        Happen(game, "my artifact died");
        if (lastTurn)
            Turn(game, P0);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(Zone.Graveyard, In(game, phoenix));
        Begin(game, Step.BeginCombat);
        Assert.Equal(zone, In(game, phoenix));
    }

    [Theory]
    [InlineData("Beastbond Outcaster", "Serra Angel", "3/3 Plot 20:20 1:0")]
    [InlineData("Rictus Robber", "", "4/3 Plot 20:20 0:0")]
    public void Plotted_it_is_cast_free_on_a_later_turn(string card, string beside, string expected)
    {
        var game = Start();
        PutAll(game, beside, P0);
        var id = Put(game, card, P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        Assert.True(CastAs(game, id, Game.PlotExile));
        Assert.Equal((Zone.Exile, card == "Rictus Robber" ? 0 : 1), (In(game, id), game.P0().Pool.Total));
        Drain(game);
        Assert.False(CastAs(game, id));
        Next(game, P0);
        Assert.True(CastAs(game, id));
        Assert.Equal(expected, Sum(game, id));
    }

    [Fact]
    public void Dominator_Drone_ingests()
    {
        var game = Start();
        var drone = Put(game, "Dominator Drone");
        Assert.Empty(Now(game, drone).Colors);
        Fight(game, [drone]);
        Assert.Equal((17, 1), (Life(game, P1), game.P1().Exile.Count));
    }

    [Theory]
    [InlineData(true, 5, true)]
    [InlineData(false, 5, false)]
    [InlineData(true, 3, false)]
    public void Syrix_Carrier_of_the_Flame_is_cast_as_another_phoenix_dies_or_not_at_all(bool yes, int mana, bool rises)
    {
        var game = Start(new Do(yes: yes));
        var syrix = Put(game, "Syrix, Carrier of the Flame", P0, Zone.Graveyard);
        var other = Put(game, "Darklight Phoenix");
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        game.Emit(new ManaAdded(P0, Color.Red, mana - 2));
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        Dies(game, other);
        Assert.Equal((rises ? Zone.Battlefield : Zone.Graveyard, rises ? mana - 4 : mana), (In(game, syrix), game.P0().Pool.Total));
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.False(CanCast(game, syrix));
    }
}
