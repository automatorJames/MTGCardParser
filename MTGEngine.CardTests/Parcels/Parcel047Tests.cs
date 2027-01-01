using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 047: who can't attack, block or be blocked and when, what spells and abilities cost more or less, and what doesn't untap.</summary>
public sealed class Parcel047Tests : CardPlay
{
    /// <summary>"white 2/2 Cleric", "1/1 Cleric-Wizard" (green unless a color is said), or a card's name.</summary>
    static CardDefinition Card(string name)
    {
        var made = Regex.Match(name, @"^(?:(white|blue|black|red|green|colorless) )?(\d+)/(\d+) (\S+)$");
        if (!made.Success)
            return Named(name);
        var cost = made.Groups[1].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", "colorless" => "{2}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[4].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Value.Split('-'));
    }

    /// <summary>
    /// Puts down what is listed, in this order: "2 tapped Forest|their 2/2 Bear with Pacifism|grave Shock|their hand Forest|exiled Opt|grown 1/1 Runt" (with a +1/+1
    /// counter), "worn Short Sword" (on <paramref name="it"/>), and what happens: "cast Shock", "their cast Shock", "their poison", "their crown" (the monarch).
    /// </summary>
    static ObjectId[] Lay(Game game, string board, ObjectId? it = null)
    {
        List<ObjectId> all = [];
        foreach (var item in board.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, grown, worn, cast, rest) = (P0, Zone.Battlefield, 1, false, 0, false, false, item);
            while (true)
            {
                var word = rest.Split(' ')[0];
                if (int.TryParse(word, out var number)) times = number;
                else if (word == "their") who = P1;
                else if (word == "grave") zone = Zone.Graveyard;
                else if (word == "exiled") zone = Zone.Exile;
                else if (word == "hand") zone = Zone.Hand;
                else if (word == "tapped") tapped = true;
                else if (word == "grown") grown++;
                else if (word == "worn") worn = true;
                else if (word == "cast") cast = true;
                else break;
                rest = rest[(word.Length + 1)..];
            }
            for (var i = 0; i < times; i++)
            {
                if (rest == "poison")
                    game.Emit(new PoisonChanged(who, 1));
                else if (rest == "crown")
                    game.Emit(new BecameMonarch(who));
                else if (cast)
                    all.Add(Cast(game, Card(rest), who));
                else
                {
                    var parts = rest.Split(" with ");
                    var id = Put(game, Card(parts[0]), who, zone);
                    if (tapped) game.Emit(new Tapped(id));
                    if (grown > 0) game.Emit(new CountersChanged(id, "+1/+1", grown));
                    if (worn) game.Emit(new Attached(id, it));
                    if (parts.Length > 1) game.Emit(new Attached(Put(game, parts[1], P0), id));
                    all.Add(id);
                }
            }
        }
        Settle(game);
        return [.. all];
    }

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(" ", ids.Select(x => game.State.Object(x).Card.Name));

    static void Leave(Game game, IEnumerable<ObjectId> attackers)
    {
        game.Emit(new CombatEnded());
        foreach (var x in attackers.Where(x => In(game, x) == Zone.Battlefield))
            game.Emit(new Untapped(x));
        Begin(game, Step.Main2, game.State.ActivePlayer);
    }

    /// <summary>Which of these the engine lets attack, when all are to; then they leave combat, before blocks.</summary>
    static string Attacks(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        var did = Names(game, attackers.Where(x => game.State.Object(x).Attacking));
        Leave(game, attackers);
        return did;
    }

    /// <summary>Which of these the engine lets block, each its attacker, when all are to.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        ObjectId[] attackers = [.. blocks.Select(x => x.Attacker).Distinct()];
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        var did = Names(game, blocks.Where(x => game.State.Object(x.Blocker).Blocking == x.Attacker).Select(x => x.Blocker));
        Leave(game, attackers);
        return did;
    }

    static string BlocksOf(Game game, ObjectId attacker, params ObjectId[] blockers) => Blocks(game, [.. blockers.Select(x => (x, attacker))]);

    static Game Aimed(string aim = "P1", string says = null, int? number = null) => Start(new Do(aim, says: says, number: number), new Do("P0"));

    /// <summary>The card cast for exactly this mana, or with none said put down.</summary>
    static ObjectId Bring(Game game, string card, string mana) => mana == "" ? Enter(game, card) : Play(game, card, mana);

    [Theory]
    [InlineData("Oketra the True", "{3}{W}", "3 1/1 Runt", "attacks blocks")]
    [InlineData("Oketra the True", "{3}{W}", "2 1/1 Runt|their 1/1 Runt", "")]
    [InlineData("Blind-Spot Giant", "{2}{R}", "2/2 Giant", "attacks blocks")]
    [InlineData("Blind-Spot Giant", "{2}{R}", "their 2/2 Giant|2/2 Bear", "")]
    [InlineData("The Lion-Turtle", "{1}{G}{U}", "3 grave Pest Summoning", "attacks blocks")]
    [InlineData("The Lion-Turtle", "{1}{G}{U}", "2 grave Pest Summoning|their grave Pest Summoning|grave Shock", "")]
    [InlineData("Relic Golem", "{3}", "8 their grave Forest", "attacks blocks")]
    [InlineData("Relic Golem", "{3}", "7 their grave Forest|8 grave Forest", "")]
    [InlineData("Lupine Prototype", "{2}", "their hand Forest", "attacks blocks")]
    [InlineData("Lupine Prototype", "{2}", "hand Forest", "attacks blocks")]
    [InlineData("Lupine Prototype", "{2}", "hand Forest|their hand Forest", "")]
    [InlineData("Wayward Swordtooth", "{2}{G}", "9 Forest", "attacks blocks")]
    [InlineData("Wayward Swordtooth", "{2}{G}", "8 Forest|their Forest", "")]
    [InlineData("Training Drone", "{3}", "worn Short Sword", "attacks blocks")]
    [InlineData("Training Drone", "{3}", "Short Sword|worn Rancor", "")]
    [InlineData("Wirecat", "{4}", "Sol Ring", "attacks blocks")]
    [InlineData("Wirecat", "{4}", "Oversold Cemetery", "")]
    [InlineData("Wirecat", "{4}", "their Nyx-Fleece Ram", "")]
    [InlineData("Chief Warg's Company", "{1}{B}{G}", "2 2/2 Wolf", "attacks blocks")]
    [InlineData("Chief Warg's Company", "{1}{B}{G}", "2/2 Wolf|their 2/2 Wolf", "blocks")]
    [InlineData("Mouser Mark III", "{1}{U}", "Sol Ring", "attacks blocks")]
    [InlineData("Mouser Mark III", "{1}{R}", "their Sol Ring", "blocks")]
    [InlineData("Desperate Castaways", "{1}{B}", "Sol Ring", "attacks blocks")]
    [InlineData("Desperate Castaways", "{1}{B}", "their Sol Ring", "blocks")]
    [InlineData("Branded Brawlers", "{R}", "tapped Forest|their tapped Plains", "attacks blocks")]
    [InlineData("Branded Brawlers", "{R}", "tapped Forest|their Plains", "blocks")]
    [InlineData("Branded Brawlers", "{R}", "Forest|their tapped Plains", "attacks")]
    [InlineData("Goblin Mutant", "{2}{R}{R}", "3/3 Ogre|their tapped 3/3 Ogre|their 2/2 Bear", "attacks blocks")]
    [InlineData("Goblin Mutant", "{2}{R}{R}", "their 3/3 Ogre", "blocks")]
    [InlineData("Mogg Jailer", "{1}{R}", "2/2 Bear|their tapped 2/2 Bear|their 3/3 Ogre", "attacks blocks")]
    [InlineData("Mogg Jailer", "{1}{R}", "their 2/2 Bear", "blocks")]
    [InlineData("Lovestruck Beast // Heart's Desire", "{2}{G}", "1/1 Runt", "attacks blocks")]
    [InlineData("Lovestruck Beast // Heart's Desire", "{2}{G}", "1/2 Runt|2/1 Runt|their 1/1 Runt", "blocks")]
    [InlineData("Warden of the Chained", "{1}{R}{G}", "4/4 Ogre", "attacks blocks")]
    [InlineData("Warden of the Chained", "{1}{R}{G}", "3/5 Ogre|their 4/4 Ogre", "blocks")]
    [InlineData("Lambholt Pacifist // Lambholt Butcher", "{1}{G}", "4/4 Ogre", "attacks blocks")]
    [InlineData("Lambholt Pacifist // Lambholt Butcher", "{1}{G}", "worn Short Sword", "attacks blocks")]
    [InlineData("Lambholt Pacifist // Lambholt Butcher", "{1}{G}", "3/5 Ogre|their 4/4 Ogre", "blocks")]
    [InlineData("Lurking Green Dragon", "{3}{G}", "their Ornithopter", "attacks blocks")]
    [InlineData("Lurking Green Dragon", "{3}{G}", "Ornithopter|their Giant Spider", "blocks")]
    [InlineData("Godhunter Octopus", "{5}{U}", "their Oversold Cemetery", "attacks blocks")]
    [InlineData("Godhunter Octopus", "{5}{U}", "their Plains with Wild Growth", "attacks blocks")]
    [InlineData("Godhunter Octopus", "{5}{U}", "their 2/2 Bear with Curiosity", "attacks blocks")]
    [InlineData("Godhunter Octopus", "{5}{U}", "Oversold Cemetery|2/2 Bear with Curiosity|their 2/2 Bear with Short Sword", "blocks")]
    [InlineData("War Falcon", "{W}", "2/2 Knight", "attacks blocks")]
    [InlineData("War Falcon", "{W}", "2/2 Soldier", "attacks blocks")]
    [InlineData("War Falcon", "{W}", "2/2 Bear|their 2/2 Knight", "blocks")]
    [InlineData("Chained Throatseeker", "{5}{U}", "their poison", "attacks blocks")]
    [InlineData("Chained Throatseeker", "{5}{U}", "poison", "blocks")]
    [InlineData("Deep-Sea Terror", "{4}{U}{U}", "7 grave Forest", "attacks blocks")]
    [InlineData("Deep-Sea Terror", "{4}{U}{U}", "6 grave Forest|their grave Forest|exiled Forest", "blocks")]
    [InlineData("Silburlind Snapper", "{5}{U}", "cast Opt", "attacks blocks")]
    [InlineData("Silburlind Snapper", "{5}{U}", "cast Llanowar Elves|their cast Opt", "blocks")]
    [InlineData("Goblin Cohort", "{R}", "", "attacks blocks")]
    [InlineData("Goblin Cohort", "", "cast Ambush Viper", "attacks blocks")]
    [InlineData("Goblin Cohort", "", "cast Opt|their cast Ambush Viper", "blocks")]
    [InlineData("Bloodcrazed Goblin", "{R}", "cast Shock", "attacks blocks")]
    [InlineData("Bloodcrazed Goblin", "{R}", "cast Bump in the Night|their cast Shock", "blocks")]
    [InlineData("Crown-Hunter Hireling", "{4}{R}", "their crown", "attacks blocks")]
    [InlineData("Crown-Hunter Hireling", "{4}{R}", "", "blocks")]
    [InlineData("Crown-Hunter Hireling", "", "", "blocks")]
    [InlineData("Harbor Serpent", "{4}{U}{U}", "4 Island|their Tropical Island", "attacks blocks")]
    [InlineData("Harbor Serpent", "{4}{U}{U}", "4 Island|their Forest", "blocks")]
    [InlineData("Glacial Crasher", "{4}{U}{U}", "Mountain", "attacks blocks")]
    [InlineData("Glacial Crasher", "{4}{U}{U}", "their Mountain", "attacks blocks")]
    [InlineData("Glacial Crasher", "{4}{U}{U}", "Island", "blocks")]
    [InlineData("Felhide Brawler", "{1}{B}", "2/2 Minotaur", "attacks blocks")]
    [InlineData("Felhide Brawler", "{1}{B}", "their 2/2 Minotaur", "attacks")]
    [InlineData("Mindless Null", "{2}{B}", "2/2 Vampire", "attacks blocks")]
    [InlineData("Mindless Null", "{2}{B}", "their 2/2 Vampire", "attacks")]
    public void A_creature_attacks_and_blocks_only_where_its_own_text_lets_it(string card, string mana, string board, string expected)
    {
        var game = Aimed();
        var it = Bring(game, card, mana);
        Lay(game, board, it);
        var does = Attacks(game, it) != "" ? "attacks" : "";
        Next(game, P1);
        var raider = Put(game, Card("colorless 1/1 Raider"), P1);
        if (BlocksOf(game, raider, it) != "")
            does += " blocks";
        Assert.Equal(expected, does.Trim());
    }

    [Fact]
    public void Oketra_the_True_makes_a_warrior()
    {
        var game = Start();
        var it = Enter(game, "Oketra the True");
        Assert.True(Has(game, it, "DoubleStrike") && Has(game, it, "Indestructible"));
        Pay(game, it, "{3}{W}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal("1/1 White Creature Warrior", Looks(game, token.Id));
        Assert.True(Has(game, token.Id, "Vigilance"));
    }

    [Fact]
    public void The_Lion_Turtle_gains_life_and_taps_for_any_color()
    {
        var game = Start();
        var it = Play(game, "The Lion-Turtle", "{1}{G}{U}");
        Assert.Equal(23, Life(game));
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Vigilance"));
        Assert.Equal("BGRUW", TapsFor(game, it));
    }

    [Fact]
    public void Relic_Golem_mills_two()
    {
        var game = Aimed();
        var it = Enter(game, "Relic Golem");
        Pay(game, it, "{2}{T}");
        Assert.Equal((38, 40), (Library(game, P1), Library(game)));
        Assert.Equal(2, game.State.Player(P1).Graveyard.Count);
    }

    [Fact]
    public void Wayward_Swordtooth_lets_its_controller_play_one_more_land_each_turn()
    {
        var game = Start();
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Put(game, "Forest", P0, Zone.Hand)));
        Enter(game, "Wayward Swordtooth");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Put(game, "Forest", P0, Zone.Hand)));
    }

    [Theory]
    [InlineData("Bonded Horncrest", "{3}{R}", "Bonded Horncrest", "", "")]
    [InlineData("Bonded Horncrest", "{3}{R}", "Bonded Horncrest|2/2 Bear", "Bonded Horncrest Bear", "Bonded Horncrest Bear")]
    [InlineData("Bonded Horncrest", "{3}{R}", "Bonded Horncrest|Bonded Horncrest", "Bonded Horncrest Bonded Horncrest", "Bonded Horncrest Bonded Horncrest")]
    [InlineData("Craven Hulk", "{3}{R}", "Craven Hulk", "Craven Hulk", "")]
    [InlineData("Craven Hulk", "{3}{R}", "Craven Hulk|2/2 Bear", "Craven Hulk Bear", "Craven Hulk Bear")]
    [InlineData("Craven Hulk", "{3}{R}", "Craven Hulk|Craven Hulk", "Craven Hulk Craven Hulk", "Craven Hulk Craven Hulk")]
    [InlineData("Pipsqueak, Rebel Strongarm", "{2}{W}", "Pipsqueak, Rebel Strongarm", "", "Pipsqueak, Rebel Strongarm")]
    [InlineData("Pipsqueak, Rebel Strongarm", "{2}{W}", "Pipsqueak, Rebel Strongarm|2/2 Bear", "Pipsqueak, Rebel Strongarm Bear", "Pipsqueak, Rebel Strongarm Bear")]
    public void One_that_cant_attack_or_block_alone_does_with_another(string card, string mana, string all, string attack, string block)
    {
        var game = Start();
        ObjectId[] ours = [Play(game, card, mana), .. Lay(game, string.Join('|', all.Split('|').Skip(1)))];
        // One that stays home doesn't make it company.
        var idle = Put(game, Card("2/2 Idler"), P0);
        Assert.Equal(attack, Attacks(game, ours));
        Next(game, P1);
        var raiders = Lay(game, "2 their colorless 1/1 Raider");
        Assert.Equal(block, Blocks(game, [.. ours.Select((x, i) => (x, raiders[i]))]));
        Assert.Equal(Zone.Battlefield, In(game, idle));
    }

    [Fact]
    public void Pipsqueak_Rebel_Strongarm_attacks_alone_with_a_counter()
    {
        var game = Start();
        var it = Enter(game, "Pipsqueak, Rebel Strongarm");
        Count(game, it, "oil", 1);
        Assert.Equal("", Attacks(game, it));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("Pipsqueak, Rebel Strongarm", Attacks(game, it));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("2/2 Bear", "Scarred Puma Bear")]
    [InlineData("black 2/2 Rat", "Scarred Puma Rat")]
    [InlineData("white 2/2 Cleric", "Cleric")]
    [InlineData("Scarred Puma", "")]
    public void Scarred_Puma_attacks_only_beside_a_black_or_green_creature(string beside, string expected)
    {
        var game = Start();
        var it = Play(game, "Scarred Puma", "{R}");
        var others = Lay(game, beside);
        Put(game, Card("black 2/2 Idler"), P0);
        Assert.Equal(expected, Attacks(game, [it, .. others]));
    }

    [Theory]
    [InlineData("Light of Day", "{3}{W}", "black 2/2 Rat|white 2/2 Cleric", "Cleric", "Cleric", "Cleric", "Cleric")]
    [InlineData("Bedlam", "{2}{R}{R}", "2/2 Bear|Ornithopter", "Bear Ornithopter", "", "Bear Ornithopter", "")]
    [InlineData("Razorjaw Oni", "{3}{B}", "black 2/2 Rat|white 2/2 Cleric", "Rat Cleric", "Cleric", "Rat Cleric", "Cleric")]
    [InlineData("Magistrate's Veto", "{2}{R}", "white 2/2 Cleric|blue 2/2 Crab|2/2 Bear", "Cleric Crab Bear", "Bear", "Cleric Crab Bear", "Bear")]
    [InlineData("Reverence", "{2}{W}{W}", "2/5 Bear|3/3 Ogre", "Bear Ogre", "Bear Ogre", "Ogre", "Bear Ogre")]
    [InlineData("Queen Mother Ramonda", "{3}{W}{W}", "2/5 Bear|3/3 Ogre", "Bear Ogre", "Bear Ogre", "Ogre", "Bear Ogre")]
    [InlineData("Sandwurm Convergence", "{6}{G}{G}", "Ornithopter|2/2 Bear", "Ornithopter Bear", "Ornithopter Bear", "Bear", "Ornithopter Bear")]
    [InlineData("Teferi's Moat", "{3}{W}{U}", "2/2 Bear|Birds of Paradise|white 2/2 Cleric", "Bear Birds of Paradise Cleric", "Bear Birds of Paradise Cleric", "Birds of Paradise Cleric", "Bear Birds of Paradise Cleric")]
    [InlineData("Kulrath Knight", "{3}{B}{R}", "grown 2/2 Bear|2/2 Ogre", "Bear Ogre", "Ogre", "Ogre", "Bear Ogre")]
    public void A_rule_for_creatures_holds_for_those_it_names_on_the_side_it_names(string card, string mana, string creatures, string attack, string theyBlock, string theyAttack, string block)
    {
        var game = Start(new Do("", says: "Green"));
        Play(game, card, mana);
        var ours = Lay(game, creatures);
        var theirs = Lay(game, string.Join('|', creatures.Split('|').Select(x => "their " + x)));
        Assert.Equal(attack, Attacks(game, ours));
        Assert.Equal(theyBlock, BlocksOf(game, Put(game, Card("colorless 5/5 Raider"), P0), theirs));
        Next(game, P1);
        Assert.Equal(theyAttack, Attacks(game, theirs));
        Assert.Equal(block, BlocksOf(game, Put(game, Card("colorless 5/5 Raider"), P1), ours));
    }

    [Fact]
    public void Razorjaw_Oni_is_black_and_cant_block_either()
    {
        var game = Start();
        var it = Enter(game, "Razorjaw Oni");
        Next(game, P1);
        Assert.Equal("", BlocksOf(game, Put(game, Card("colorless 5/5 Raider"), P1), it));
    }

    [Fact]
    public void Kulrath_Knight_minds_any_counter_and_its_damage_withers()
    {
        var game = Start();
        var it = Enter(game, "Kulrath Knight");
        var ogre = Put(game, Card("4/4 Ogre"), P1);
        Assert.True(Has(game, it, "Flying"));
        Hit(game, it, ogre, 3);
        Assert.Equal(3, Counters(game, ogre, "-1/-1"));
        var slimy = Put(game, Card("4/4 Slime"), P1);
        Count(game, slimy, "oil", 1);
        Next(game, P1);
        Assert.Equal("", Attacks(game, ogre, slimy));
        Count(game, slimy, "oil", -1);
        Assert.Equal("Slime", Attacks(game, ogre, slimy));
    }

    [Theory]
    [InlineData("Reverence", "2/2 Bear", true)]
    [InlineData("Teferi's Moat", "2/2 Bear", true)]
    [InlineData("Queen Mother Ramonda", "2/2 Bear", true)]
    [InlineData("Sandwurm Convergence", "Ornithopter", false)]
    public void What_cant_attack_you_may_attack_a_planeswalker_unless_the_card_says_so(string card, string creature, bool may)
    {
        var game = Start(new Do("", says: "Green"));
        Cast(game, card);
        var walker = Put(game, "Chandra, Torch of Defiance", P0);
        var foe = Put(game, Card(creature), P1);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.Equal(may, game.State.Object(foe).Attacking);
        if (may)
            Assert.Equal(TargetRef.Of(walker), game.State.Object(foe).AttackTarget);
    }

    [Fact]
    public void Queen_Mother_Ramonda_protects_only_the_monarch()
    {
        var game = Start();
        Play(game, "Queen Mother Ramonda", "{3}{W}{W}");
        Assert.Equal(P0, game.State.Monarch);
        var foe = Put(game, Card("2/2 Bear"), P1);
        Next(game, P1);
        Assert.Equal("", Attacks(game, foe));
        game.Emit(new BecameMonarch(P1));
        Assert.Equal("Bear", Attacks(game, foe));
    }

    [Fact]
    public void Peacekeeper_keeps_everyone_from_attacking_while_its_upkeep_is_paid()
    {
        var game = Start(new Do(), new Do());
        var it = Play(game, "Peacekeeper", "{2}{W}");
        var (mine, theirs) = (Put(game, Card("2/2 Bear"), P0), Put(game, Card("2/2 Bear"), P1));
        Assert.Equal("", Attacks(game, mine));
        Next(game, P1);
        Assert.Equal("", Attacks(game, theirs));
        Next(game, P0, Step.Untap);
        Pool(game, "{1}{W}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), game.P0().Pool.Total));
        Next(game, P1);
        Next(game, P0, Step.Untap);
        Pool(game, "{2}");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal("Bear", Attacks(game, mine));
    }

    [Fact]
    public void Chief_Wargs_Company_calls_a_wolf_each_upkeep_until_it_may_attack()
    {
        var game = Start();
        var it = Play(game, "Chief Warg's Company", "{1}{B}{G}");
        Assert.True(Has(game, it, "Trample"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("2/2 Green Creature Wolf", Looks(game, Assert.Single(Tokens(game)).Id));
        Assert.Equal("", Attacks(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Single(Tokens(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
        Assert.Equal("Chief Warg's Company", Attacks(game, it));
    }

    [Fact]
    public void Sandwurm_Convergence_makes_a_wurm_at_the_end_of_its_controllers_turn()
    {
        var game = Start();
        Enter(game, "Sandwurm Convergence");
        Begin(game, Step.End);
        Assert.Equal("5/5 Green Creature Wurm", Looks(game, Assert.Single(Tokens(game)).Id));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("2/2 Bear", "Goblin Mutant")]
    [InlineData("3/1 Ogre", "")]
    public void Goblin_Mutant_blocks_only_what_has_little_power(string attacker, string expected)
    {
        var game = Start();
        var it = Play(game, "Goblin Mutant", "{2}{R}{R}");
        Assert.True(Has(game, it, "Trample"));
        Next(game, P1);
        Assert.Equal(expected, BlocksOf(game, Put(game, Card(attacker), P1), it));
    }

    [Fact]
    public void Hearts_Desire_makes_the_human_Lovestruck_Beast_attacks_for()
    {
        var game = Start();
        var card = Put(game, "Lovestruck Beast // Heart's Desire", P0, Zone.Hand);
        Pool(game, "{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card), P0);
        Settle(game);
        Assert.Equal("1/1 White Creature Human", Looks(game, Assert.Single(Tokens(game)).Id));
        Assert.Equal(Zone.Exile, In(game, card));
        Pool(game, "{2}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "5/5"), (In(game, card), PT(game, card)));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("Lovestruck Beast // Heart's Desire", Attacks(game, card));
    }

    [Fact]
    public void Lambholt_Pacifist_turns_with_the_moon_and_the_Butcher_attacks_freely()
    {
        var game = Start();
        var it = Play(game, "Lambholt Pacifist // Lambholt Butcher", "{1}{G}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal("3/3", PT(game, it));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Assert.NotEqual("", Attacks(game, it));
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Opt");
        Cast(game, "Opt");
        Next(game, P0, Step.Upkeep);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Lurking Green Dragon", "Flying")]
    [InlineData("War Falcon", "Flying")]
    [InlineData("Chained Throatseeker", "Infect")]
    [InlineData("Glacial Crasher", "Trample")]
    [InlineData("Warden of the Chained", "Trample")]
    public void Its_keywords_are_there(string card, string keyword)
    {
        var game = Start();
        Assert.True(Has(game, Enter(game, card), keyword));
    }

    [Fact]
    public void Chained_Throatseeker_deals_its_damage_as_poison()
    {
        var game = Start();
        var it = Enter(game, "Chained Throatseeker");
        game.Emit(new PoisonChanged(P1, 1));
        Fight(game, [it]);
        Assert.Equal((20, 6), (Life(game, P1), game.State.Player(P1).Poison));
    }

    [Theory]
    [InlineData("their Island", "")]
    [InlineData("Island|their Forest", "Bear")]
    public void Harbor_Serpent_walks_past_blockers_over_islands(string board, string blocked)
    {
        var game = Start();
        var it = Enter(game, "Harbor Serpent");
        Lay(game, "5 Island|" + board);
        Assert.Equal(blocked, BlocksOf(game, it, Put(game, Card("2/2 Bear"), P1)));
    }

    [Fact]
    public void Crown_Hunter_Hireling_makes_its_controller_the_monarch()
    {
        var game = Start();
        Play(game, "Crown-Hunter Hireling", "{4}{R}");
        Assert.Equal(P0, game.State.Monarch);
    }

    [Theory]
    [InlineData("Elven Riders", "{3}{G}{G}", "", "0/4 Wall|Ornithopter|Giant Spider|2/2 Bear", "Wall Ornithopter")]
    [InlineData("Rampart Smasher", "{R}{R}{G}{G}", "", "0/4 Wall|2/2 Knight|2/2 Bear|Ornithopter", "Bear Ornithopter")]
    [InlineData("Amrou Seekers", "{2}{W}", "", "Ornithopter|white 2/2 Cleric|2/2 Bear|Birds of Paradise", "Ornithopter Cleric")]
    [InlineData("Temple Thief", "{1}{B}", "", "2/2 Rat with Curiosity|Nyx-Fleece Ram|2/2 Bear|2/2 Ogre with Short Sword", "Bear Ogre")]
    [InlineData("Bouncing Beebles", "{2}{U}", "their Sol Ring", "2/2 Bear", "")]
    [InlineData("Bouncing Beebles", "{2}{U}", "Sol Ring", "2/2 Bear", "Bear")]
    [InlineData("Tanglewalker", "{2}{G}", "their Seat of the Synod", "2/2 Bear", "")]
    [InlineData("Tanglewalker", "{2}{G}", "Seat of the Synod|their Sol Ring|their Plains", "2/2 Bear", "Bear")]
    [InlineData("Hazy Homunculus", "{1}{U}", "their Plains", "2/2 Bear", "")]
    [InlineData("Hazy Homunculus", "{1}{U}", "Forest|their tapped Plains|their Sol Ring", "2/2 Bear", "Bear")]
    [InlineData("Nimble Brigand", "{2}{U}", "cast Shock", "2/2 Bear", "")]
    [InlineData("Nimble Brigand", "{2}{U}", "grave Llanowar Elves|cast Raise Dead|their cast Shock", "2/2 Bear", "Bear")]
    [InlineData("Illvoi Infiltrator", "{2}{U}", "cast Opt", "2/2 Bear", "")]
    [InlineData("Illvoi Infiltrator", "{2}{U}", "their cast Opt", "2/2 Bear", "Bear")]
    [InlineData("Illvoi Infiltrator", "", "cast Opt", "2/2 Bear", "Bear")]
    [InlineData("Sword Coast Serpent // Capsizing Wave", "{5}{U}{U}", "cast Sol Ring", "2/2 Bear", "")]
    [InlineData("Sword Coast Serpent // Capsizing Wave", "{5}{U}{U}", "cast Llanowar Elves|their cast Opt", "2/2 Bear", "Bear")]
    [InlineData("Relic Runner", "{1}{U}", "cast Sol Ring", "2/2 Bear", "")]
    [InlineData("Relic Runner", "{1}{U}", "cast Azusa, Lost but Seeking", "2/2 Bear", "")]
    [InlineData("Relic Runner", "{1}{U}", "cast History of Benalia", "2/2 Bear", "")]
    [InlineData("Relic Runner", "{1}{U}", "cast Llanowar Elves|cast Opt|cast Oversold Cemetery", "2/2 Bear", "Bear")]
    [InlineData("Haunting Figment", "{1}{U}", "cast Opt", "2/2 Bear", "")]
    [InlineData("Haunting Figment", "{1}{U}", "cast Divination", "2/2 Bear", "")]
    [InlineData("Haunting Figment", "{1}{U}", "cast Sol Ring|their cast Opt", "2/2 Bear", "Bear")]
    [InlineData("Nightkin Ambusher", "{2}{U}{B}", "", "2/2 Bear", "")]
    [InlineData("The Balrog, Durin's Bane", "{5}{B}{R}", "", "2/2 Bear|Azusa, Lost but Seeking", "Azusa, Lost but Seeking")]
    public void A_creature_is_blocked_only_by_what_may(string card, string mana, string board, string blockers, string expected)
    {
        var game = Aimed();
        var it = Bring(game, card, mana);
        Lay(game, board);
        Assert.Equal(expected, BlocksOf(game, it, Lay(game, string.Join('|', blockers.Split('|').Select(x => "their " + x)))));
    }

    [Fact]
    public void Seeker_lets_only_artifact_and_white_creatures_block_the_enchanted_creature()
    {
        var game = Start(new Do("Bear"));
        var ours = Lay(game, "2/2 Bear|2/2 Ogre");
        Play(game, "Seeker", "{2}{W}{W}");
        var theirs = Lay(game, "their Ornithopter|their white 2/2 Cleric|their 2/2 Elk");
        Assert.Equal("Ornithopter Cleric", BlocksOf(game, ours[0], theirs));
        Assert.Equal("Ornithopter Cleric Elk", BlocksOf(game, ours[1], theirs));
    }

    [Fact]
    public void Stature_Size_Shifter_powers_up_once_and_can_be_blocked_then()
    {
        var game = Start();
        var it = Play(game, "Stature, Size Shifter", "{U}");
        var foe = Put(game, Card("2/9 Bear"), P1);
        Assert.Equal("", BlocksOf(game, it, foe));
        // The {U} of her mana cost less, for she entered this turn: {X}{U}, X = 2.
        Pay(game, it, "{2}{U}", x: true);
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal("Bear", BlocksOf(game, it, foe));
        Assert.False(Offered(game, it, "{4}{U}{U}"));
        Next(game, P1);
        Next(game, P0);
        Assert.False(Offered(game, it, "{4}{U}{U}"));
    }

    [Fact]
    public void Stature_Size_Shifter_powers_up_for_the_full_cost_in_a_later_turn()
    {
        var game = Start();
        var it = Enter(game, "Stature, Size Shifter");
        Next(game, P1);
        Next(game, P0);
        Assert.False(Offered(game, it, "{3}{U}"));
        Pay(game, it, "{1}{U}{U}", x: true);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("Azorius Guildgate", "")]
    [InlineData("Island|their Azorius Guildgate", "Ogre")]
    public void Way_of_the_Thief_makes_the_enchanted_creature_unblockable_with_a_gate(string board, string blocked)
    {
        var game = Start(new Do("Bear"));
        var bear = Put(game, Card("2/2 Bear"), P0);
        Play(game, "Way of the Thief", "{3}{U}");
        Lay(game, board);
        Assert.Equal("4/4", PT(game, bear));
        Assert.Equal(blocked, BlocksOf(game, bear, Put(game, Card("2/2 Ogre"), P1)));
    }

    [Theory]
    [InlineData("Tanglewalker", "{2}{G}", "their Seat of the Synod|Seat of the Synod", "2/2 Bear", "")]
    [InlineData("Detective of the Month", "{2}{U}", "9 Forest", "2/2 Detective|2/2 Bear", "Bear")]
    [InlineData("Detective of the Month", "{2}{U}", "6 Forest", "2/2 Detective|2/2 Bear", "Detective Bear")]
    [InlineData("Deepchannel Mentor", "{5}{U}", "", "blue 2/2 Crab|2/2 Bear", "Bear")]
    [InlineData("Tetsuko Umezawa, Fugitive", "{1}{U}", "", "1/5 Crab|5/1 Imp|2/2 Bear", "Bear")]
    [InlineData("Herald of Secret Streams", "{3}{U}", "", "grown 2/2 Crab|2/2 Bear", "Bear")]
    public void Creatures_it_names_cant_be_blocked_on_its_controllers_side_alone(string card, string mana, string board, string creatures, string blocked)
    {
        var game = Start();
        Play(game, card, mana);
        Lay(game, board);
        var ours = Lay(game, creatures);
        var theirs = Lay(game, string.Join('|', creatures.Split('|').Select(x => "their " + x)));
        string Blocked(ObjectId[] attackers, PlayerId defender) =>
            string.Join(" ", attackers.Where(x => BlocksOf(game, x, Put(game, Card("9/9 Guard"), defender)) != "").Select(x => game.State.Object(x).Card.Name));
        Assert.Equal(blocked, Blocked(ours, P1));
        Next(game, P1);
        Assert.Equal(Names(game, theirs), Blocked(theirs, P0));
    }

    [Theory]
    [InlineData("Nimble Brigand")]
    [InlineData("Illvoi Infiltrator")]
    [InlineData("Oakhame Adversary")]
    public void Its_combat_damage_to_a_player_draws_a_card(string card)
    {
        var game = Start();
        var it = Enter(game, card);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [it]);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Capsizing_Wave_returns_a_creature_and_leaves_Sword_Coast_Serpent_to_cast()
    {
        var game = Start(new Do("Bear"));
        var bear = Put(game, Card("2/2 Bear"), P1);
        var card = Put(game, "Sword Coast Serpent // Capsizing Wave", P0, Zone.Hand);
        Pool(game, "{1}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Hand, Zone.Exile), (In(game, bear), In(game, card)));
        Assert.True(CanCast(game, card));
        // The Adventure was a noncreature spell cast this turn.
        var serpent = Enter(game, "Sword Coast Serpent // Capsizing Wave");
        Assert.Equal("", BlocksOf(game, serpent, Put(game, Card("2/2 Ogre"), P1)));
    }

    [Theory]
    [InlineData("P1", 4, 0, "")]
    [InlineData("P0", 0, 4, "Bear")]
    public void Nightkin_Ambusher_irradiates_a_player_and_slips_past_that_one(string aim, int theirs, int ours, string blocked)
    {
        var game = Aimed(aim);
        var it = Play(game, "Nightkin Ambusher", "{2}{U}{B}");
        Assert.Equal((theirs, ours), (game.State.Player(P1).CountersOf("rad"), game.State.Player(P0).CountersOf("rad")));
        Assert.Equal(blocked, BlocksOf(game, it, Put(game, Card("2/2 Bear"), P1)));
    }

    [Theory]
    [InlineData("{R}", Zone.Battlefield)]
    [InlineData("{2}{R}", Zone.Graveyard)]
    public void Nightkin_Ambusher_wards_itself_for_two(string mana, Zone after)
    {
        var game = Start(new Do("P1"), new Do("Nightkin Ambusher"));
        var it = Enter(game, "Nightkin Ambusher");
        game.Emit(new CountersChanged(it, "-1/-1", 2));
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Assert.True(Castable(game, shock, mana, P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(after, In(game, it));
    }

    [Fact]
    public void Detective_of_the_Month_finds_a_detective_with_the_second_card_of_a_turn()
    {
        var game = Start();
        Enter(game, "Detective of the Month");
        Cast(game, "Opt");
        Assert.Empty(Tokens(game));
        Cast(game, "Divination");
        Assert.Equal("2/2 White Blue Creature Detective", Looks(game, Assert.Single(Tokens(game)).Id));
        Next(game, P1);
        Cast(game, "Divination", P1);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("black 2/2 Rat", "")]
    [InlineData("white 2/2 Cleric", "Cleric")]
    public void Hobble_draws_a_card_and_holds_a_creature_from_attacking_and_a_black_one_from_blocking(string creature, string blocks)
    {
        var game = Start();
        var foe = Put(game, Card(creature), P1);
        Play(game, "Hobble", "{2}{W}");
        Assert.Equal(1, Hand(game));
        Assert.Equal(blocks, BlocksOf(game, Put(game, Card("colorless 1/1 Raider"), P0), foe));
        Next(game, P1);
        Assert.Equal("", Attacks(game, foe));
    }

    /// <summary>Casts a card from the hand for exactly this mana, after seeing that less isn't enough; {C} is colorless mana, and "" nothing.</summary>
    static ObjectId Buy(Game game, string card, string mana, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        if (game.State.ActivePlayer != who)
            Next(game, who);
        var id = Put(game, Card(card), who, Zone.Hand);
        foreach (var less in TooLittle(mana))
            Assert.False(Castable(game, id, less, who), $"castable for {less}");
        Assert.True(Castable(game, id, mana, who), "not castable");
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == id && x.Alternative == -1), who);
        Assert.Equal((Zone.Stack, 0), (In(game, id), game.State.Player(who).Pool.Total));
        if (settle)
            Settle(game);
        return id;
    }

    /// <summary>What a spell cost, paid from plenty of mana: for one that would cost less with another target.</summary>
    static int Spent(Game game, string card, PlayerId? by = null)
    {
        var who = by ?? P0;
        if (game.State.ActivePlayer != who)
            Next(game, who);
        game.Emit(new PoolEmptied(who));
        Cast(game, card, who, settle: false);
        var spent = 20 - game.State.Player(who).Pool.Total;
        Settle(game);
        return spent;
    }

    [Theory]
    [InlineData("Orysa, Tide Choreographer", "2 1/5 Wall", "{1}{U}")]
    [InlineData("Orysa, Tide Choreographer", "1/5 Wall|5/4 Ogre|their 1/5 Wall", "{4}{U}")]
    [InlineData("Lashwhip Predator", "3 their 1/1 Runt", "{2}{G}{G}")]
    [InlineData("Lashwhip Predator", "2 their 1/1 Runt|2 1/1 Runt|their Sol Ring", "{4}{G}{G}")]
    [InlineData("Oakhame Adversary", "their 2/2 Bear", "{1}{G}")]
    [InlineData("Oakhame Adversary", "2/2 Bear|their Forest|their grave Llanowar Elves", "{3}{G}")]
    [InlineData("Prehistoric Turtlesaurus", "2 grown 2/2 Bear", "{3}{G}")]
    [InlineData("Prehistoric Turtlesaurus", "their grown 2/2 Bear|2/2 Bear", "{4}{G}")]
    [InlineData("Avatar of Will", "", "{U}{U}")]
    [InlineData("Avatar of Will", "their hand Forest", "{6}{U}{U}")]
    [InlineData("Gigastorm Titan", "cast Opt", "{1}{U}")]
    [InlineData("Gigastorm Titan", "2 cast Opt", "{1}{U}")]
    [InlineData("Gigastorm Titan", "their cast Opt", "{4}{U}")]
    [InlineData("Traxos, Academy Guardian", "cast Millstone", "{1}{U}")]
    [InlineData("Traxos, Academy Guardian", "cast Ambush Viper|their cast Opt", "{3}{U}")]
    [InlineData("Stormwing Entity", "2 cast Opt", "{1}{U}")]
    [InlineData("Stormwing Entity", "cast Divination", "{1}{U}")]
    [InlineData("Stormwing Entity", "cast Oversold Cemetery|their cast Opt", "{3}{U}{U}")]
    [InlineData("Gwaihir the Windlord", "cast Divination", "{2}{W}{U}")]
    [InlineData("Gwaihir the Windlord", "cast Opt|their cast Opt", "{4}{W}{U}")]
    [InlineData("Count Nefaria", "2/2 Bear|cast Village Rites", "{3}{B}")]
    [InlineData("Count Nefaria", "their 2/2 Bear|their cast Village Rites", "{6}{B}")]
    [InlineData("Hollow One", "", "{5}")]
    [InlineData("Hollow One", "hand Forest|cast Tormenting Voice", "{3}")]
    [InlineData("Hollow One", "2 hand Forest|cast Cathartic Reunion", "{1}")]
    [InlineData("The Balrog, Durin's Bane", "2/2 Bear|cast Village Rites|their 2/2 Bear|their cast Village Rites", "{3}{B}{R}")]
    [InlineData("The Balrog, Durin's Bane", "2/2 Bear", "{5}{B}{R}")]
    [InlineData("Chitin Gravestalker", "grave Ornithopter|grave Sol Ring|grave Llanowar Elves|grave Shock|their grave Sol Ring", "{2}{B}")]
    [InlineData("Chitin Gravestalker", "8 grave Sol Ring", "{B}")]
    [InlineData("Gargantuan Leech", "tapped Captivating Cave|grave Captivating Cave|their Captivating Cave|grave Forest", "{5}{B}")]
    [InlineData("Huskburster Swarm", "2 exiled Llanowar Elves|grave Llanowar Elves|exiled Shock|their exiled Llanowar Elves|their grave Llanowar Elves|2/2 Bear", "{4}{B}")]
    [InlineData("Eris, Roar of the Storm", "grave Shock|grave Opt|grave Divination|grave Murder|grave Counterspell|grave Sledge-Class Seedship|their grave Zombify", "{2}{U}{R}")]
    [InlineData("Eris, Roar of the Storm", "grave Zombify|exiled Shock", "{6}{U}{R}")]
    [InlineData("Hamza, Guardian of Arashin", "grown grown 2/2 Bear|grown 2/2 Ogre|2/2 Elk|their grown 2/2 Elk", "{2}{G}{W}")]
    [InlineData("Hamlet Glutton", "tapped Sol Ring", "{3}{G}{G}")]
    [InlineData("Hamlet Glutton", "2/2 Bear|their Sol Ring", "{5}{G}{G}")]
    [InlineData("Ancient Stone Idol", "3 2/2 Bear", "{10}")]
    [InlineData("The Mary Janes", "3 2/2 Bear", "{3}{R}")]
    [InlineData("Blizzard", "tapped Snow-Covered Forest", "{G}{G}")]
    public void A_spell_costs_what_its_text_makes_of_the_game(string card, string board, string mana)
    {
        var game = Aimed();
        Lay(game, board);
        var it = Buy(game, card, mana);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Orysa, Tide Choreographer", 2, 20, "")]
    [InlineData("Lashwhip Predator", 0, 20, "Reach")]
    [InlineData("Oakhame Adversary", 0, 20, "Deathtouch")]
    [InlineData("Prehistoric Turtlesaurus", 0, 20, "Vigilance")]
    [InlineData("Avatar of Will", 0, 20, "Flying")]
    [InlineData("Traxos, Academy Guardian", 0, 20, "Flying Vigilance Prowess")]
    [InlineData("Stormwing Entity", 0, 20, "Flying Prowess")]
    [InlineData("Gwaihir the Windlord", 0, 20, "Flying Vigilance")]
    [InlineData("Count Nefaria", 0, 20, "Flying")]
    [InlineData("Hamlet Glutton", 0, 23, "Trample")]
    [InlineData("Gargantuan Leech", 0, 20, "Lifelink")]
    [InlineData("Huskburster Swarm", 0, 20, "Menace Deathtouch")]
    [InlineData("Eris, Roar of the Storm", 0, 20, "Flying Prowess")]
    [InlineData("The Mary Janes", 0, 20, "Menace")]
    [InlineData("The Balrog, Durin's Bane", 0, 20, "Haste")]
    [InlineData("Ancient Stone Idol", 0, 20, "Trample")]
    public void What_the_cheaper_creature_brings_with_it(string card, int hand, int life, string keywords)
    {
        var game = Start();
        var it = Enter(game, card);
        Assert.Equal((hand, life), (Hand(game), Life(game)));
        Assert.All(keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries), x => Assert.True(Has(game, it, x), x));
    }

    [Fact]
    public void Hamlet_Glutton_costs_its_full_price_when_the_bargain_is_refused()
    {
        var game = Start(new Do(yes: false));
        var ring = Lay(game, "tapped Sol Ring")[0];
        var card = Put(game, "Hamlet Glutton", P0, Zone.Hand);
        Assert.True(Castable(game, card, "{5}{G}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Assert.Equal((0, Zone.Battlefield), (game.P0().Pool.Total, In(game, ring)));
        game = Start();
        ring = Lay(game, "tapped Sol Ring")[0];
        Buy(game, "Hamlet Glutton", "{3}{G}{G}");
        Assert.Equal((Zone.Graveyard, 23), (In(game, ring), Life(game)));
    }

    [Fact]
    public void Hollow_One_counts_a_cycled_card_once_and_wherever_it_is_now()
    {
        var game = Start();
        var cave = Put(game, "Forgotten Cave", P0, Zone.Hand);
        Pay(game, cave, "{R}", "cycling");
        Assert.Equal(1, Hand(game));
        game.MoveToZone(cave, Zone.Exile);
        Buy(game, "Hollow One", "{3}");
        var other = Put(game, "Hollow One", P0, Zone.Hand);
        Pay(game, other, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, 2), (In(game, other), Hand(game)));
        Buy(game, "Hollow One", "{1}");
        Next(game, P1);
        Next(game, P0);
        Buy(game, "Hollow One", "{5}");
    }

    [Fact]
    public void Chitin_Gravestalker_cycles_for_two()
    {
        var game = Start();
        var it = Put(game, "Chitin Gravestalker", P0, Zone.Hand);
        Pay(game, it, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Ancient_Stone_Idol_is_cheaper_for_everyones_attackers_and_leaves_a_construct()
    {
        var game = Start();
        var foes = Lay(game, "4 their 2/2 Bear");
        Next(game, P1);
        Combat(game, Step.BeginCombat, foes[..3]);
        Combat(game, Step.DeclareAttackers, foes[..3]);
        var it = Put(game, "Ancient Stone Idol", P0, Zone.Hand);
        Assert.False(Castable(game, it, "{6}"));
        Assert.True(Castable(game, it, "{7}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("12/12", PT(game, it));
        Dies(game, it);
        var token = Assert.Single(Tokens(game));
        Assert.Equal("6/12 Colorless Artifact Creature Construct", Looks(game, token.Id));
        Assert.True(Has(game, token.Id, "Trample"));
        game.Emit(new CombatEnded());
        Next(game, P0);
        var ours = Lay(game, "2 2/2 Bear");
        Combat(game, Step.BeginCombat, ours);
        Combat(game, Step.DeclareAttackers, ours);
        var second = Put(game, "Ancient Stone Idol", P0, Zone.Hand);
        Assert.False(Castable(game, second, "{7}"));
        Assert.True(Castable(game, second, "{8}"));
    }

    [Fact]
    public void The_Mary_Janes_are_cheaper_for_each_creature_that_attacked_though_it_died()
    {
        var game = Start();
        var ours = Lay(game, "2 2/2 Bear|2/2 Idler");
        Attacks(game, ours[..2]);
        Dies(game, ours[0]);
        Buy(game, "The Mary Janes", "{1}{R}");
        Next(game, P1);
        Next(game, P0);
        Buy(game, "The Mary Janes", "{3}{R}");
    }

    [Fact]
    public void The_Balrog_Durins_Bane_destroys_something_of_an_opponent_as_it_dies()
    {
        var game = Start(new Do("Sol Ring|Bear"));
        var it = Enter(game, "The Balrog, Durin's Bane");
        var board = Lay(game, "Sol Ring|their Oversold Cemetery|their 2/2 Bear");
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, board));
    }

    [Fact]
    public void Stormwing_Entity_scries_two()
    {
        var asked = new Asked(new Do());
        var game = Start(asked);
        Enter(game, "Stormwing Entity");
        Assert.Contains(asked.Prompts, x => x.Contains("scry", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Gwaihir_the_Windlord_gives_other_birds_vigilance()
    {
        var game = Start();
        Enter(game, "Gwaihir the Windlord");
        var others = Lay(game, "Birds of Paradise|2/2 Bear|their Birds of Paradise");
        Assert.Equal((true, false, false), (Has(game, others[0], "Vigilance"), Has(game, others[1], "Vigilance"), Has(game, others[2], "Vigilance")));
    }

    [Fact]
    public void Eris_Roar_of_the_Storm_makes_a_dragon_for_the_second_spell_itself_counted()
    {
        var game = Start();
        Cast(game, "Eris, Roar of the Storm");
        Cast(game, "Opt");
        var token = Assert.Single(Tokens(game));
        Assert.Equal("4/4 Red Creature Dragon Elemental", Looks(game, token.Id));
        Assert.True(Has(game, token.Id, "Flying") && Has(game, token.Id, "Prowess"));
        Cast(game, "Opt");
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("their Ornithopter", "{1}{B}", Zone.Graveyard)]
    [InlineData("their 6/6 Ogre", "{2}{B}", Zone.Battlefield)]
    public void Swampsnare_Trap_is_cheaper_on_a_flyer(string foe, string mana, Zone after)
    {
        var game = Start();
        var it = Lay(game, foe)[0];
        Buy(game, "Swampsnare Trap", mana);
        Assert.Equal(after, In(game, it));
        if (after == Zone.Battlefield)
            Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Swampsnare_Trap_costs_its_full_price_on_a_walker_beside_a_flyer()
    {
        var game = Start(new Do("Ogre"));
        Lay(game, "their Ornithopter|their 6/6 Ogre");
        Assert.Equal(3, Spent(game, "Swampsnare Trap"));
        game = Start(new Do("Ornithopter"));
        Lay(game, "their Ornithopter|their 6/6 Ogre");
        Assert.Equal(2, Spent(game, "Swampsnare Trap"));
    }

    [Fact]
    public void Blizzard_is_cast_only_with_a_snow_land()
    {
        var game = Start();
        Lay(game, "Forest|their Snow-Covered Forest");
        var card = Put(game, "Blizzard", P0, Zone.Hand);
        Assert.False(CanCast(game, card));
        Put(game, "Snow-Covered Forest");
        Assert.True(CanCast(game, card));
    }

    [Fact]
    public void Blizzard_asks_two_more_each_upkeep()
    {
        var game = Start();
        var it = Enter(game, "Blizzard");
        void Upkeep(string mana)
        {
            Next(game, P1);
            Next(game, P0, Step.Untap);
            Pool(game, mana);
            Begin(game, Step.Upkeep);
        }
        Upkeep("{2}");
        Assert.Equal((Zone.Battlefield, 0, 1), (In(game, it), game.P0().Pool.Total, Counters(game, it, "age")));
        Upkeep("{4}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), game.P0().Pool.Total));
        Upkeep("{5}");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Gran-Gran", "{U}", "3 grave Pest Summoning", "Divination", "{1}{U}")]
    [InlineData("Gran-Gran", "{U}", "3 grave Pest Summoning", "Giant Spider", "{3}{G}")]
    [InlineData("Gran-Gran", "{U}", "3 grave Pest Summoning", "their Divination", "{2}{U}")]
    [InlineData("Gran-Gran", "{U}", "2 grave Pest Summoning|their grave Pest Summoning", "Divination", "{2}{U}")]
    [InlineData("Sokka, Swordmaster", "{2}{W}", "2/2 Ally|their 2/2 Ally", "Whispersilk Cloak", "{1}")]
    [InlineData("Sokka, Swordmaster", "{2}{W}", "2/2 Ally", "Millstone", "{2}")]
    [InlineData("Sokka, Swordmaster", "{2}{W}", "2/2 Ally", "their Whispersilk Cloak", "{3}")]
    [InlineData("Hamza, Guardian of Arashin", "{4}{G}{W}", "grown 2/2 Bear|grown grown 2/2 Elk", "Giant Spider", "{1}{G}")]
    [InlineData("Hamza, Guardian of Arashin", "{4}{G}{W}", "grown 2/2 Bear", "Divination", "{2}{U}")]
    [InlineData("Hamza, Guardian of Arashin", "{4}{G}{W}", "grown 2/2 Bear|their grown 2/2 Bear", "their Giant Spider", "{3}{G}")]
    [InlineData("Locket of Yesterdays", "{1}", "2 grave Divination|their grave Divination|exiled Divination", "Divination", "{U}")]
    [InlineData("Locket of Yesterdays", "{1}", "3 grave Zombify", "Divination", "{2}{U}")]
    [InlineData("Locket of Yesterdays", "{1}", "2 grave Divination|2 their grave Divination", "their Divination", "{2}{U}")]
    [InlineData("Helm of Awakening", "{2}", "", "Divination", "{1}{U}")]
    [InlineData("Helm of Awakening", "{2}", "", "their Giant Spider", "{2}{G}")]
    [InlineData("Helm of Awakening", "{2}", "Helm of Awakening", "Sol Ring", "")]
    [InlineData("Arcane Melee", "{4}{U}", "", "Divination", "{U}")]
    [InlineData("Arcane Melee", "{4}{U}", "", "their Reach Through Mists", "{U}")]
    [InlineData("Arcane Melee", "{4}{U}", "", "their Divination", "{U}")]
    [InlineData("Arcane Melee", "{4}{U}", "", "Giant Spider", "{3}{G}")]
    [InlineData("Warden of Evos Isle", "{2}{U}", "", "Serra Angel", "{2}{W}{W}")]
    [InlineData("Warden of Evos Isle", "{2}{U}", "", "Giant Spider", "{3}{G}")]
    [InlineData("Warden of Evos Isle", "{2}{U}", "", "their Serra Angel", "{3}{W}{W}")]
    [InlineData("Melek, Reforged Researcher", "{3}{U}{R}", "", "Divination", "{U}")]
    [InlineData("Melek, Reforged Researcher", "{3}{U}{R}", "cast Ambush Viper|cast Millstone|their cast Opt", "Divination", "{U}")]
    [InlineData("Melek, Reforged Researcher", "{3}{U}{R}", "cast Opt", "Divination", "{2}{U}")]
    [InlineData("Melek, Reforged Researcher", "{3}{U}{R}", "", "Giant Spider", "{3}{G}")]
    [InlineData("Melek, Reforged Researcher", "{3}{U}{R}", "", "their Divination", "{2}{U}")]
    [InlineData("Mistform Warchief", "{2}{U}", "", "Haunting Figment", "{U}")]
    [InlineData("Mistform Warchief", "{2}{U}", "", "Giant Spider", "{3}{G}")]
    [InlineData("Mistform Warchief", "{2}{U}", "", "their Haunting Figment", "{1}{U}")]
    [InlineData("Urza's Incubator", "{3}", "", "Elven Riders", "{1}{G}{G}")]
    [InlineData("Urza's Incubator", "{3}", "", "their Elven Riders", "{1}{G}{G}")]
    [InlineData("Urza's Incubator", "{3}", "", "Giant Spider", "{3}{G}")]
    [InlineData("Cunning Nightbonder", "{U}{B}", "", "Mindsplice Apparatus", "{2}{U}")]
    [InlineData("Cunning Nightbonder", "{B}{B}", "", "Divination", "{2}{U}")]
    [InlineData("Cunning Nightbonder", "{U}{U}", "", "their Mindsplice Apparatus", "{3}{U}")]
    [InlineData("Thalia, the Survivor", "{3}{W}", "", "their Divination", "{3}{U}")]
    [InlineData("Thalia, the Survivor", "{3}{W}", "", "their Giant Spider", "{3}{G}")]
    [InlineData("Thalia, the Survivor", "{3}{W}", "", "Divination", "{2}{U}")]
    [InlineData("Alabaster Leech", "{W}", "", "Serra Angel", "{3}{W}{W}{W}")]
    [InlineData("Alabaster Leech", "{W}", "", "Giant Spider", "{3}{G}")]
    [InlineData("Alabaster Leech", "{W}", "", "their Serra Angel", "{3}{W}{W}")]
    [InlineData("Aura of Silence", "{1}{W}{W}", "", "their Sol Ring", "{3}")]
    [InlineData("Aura of Silence", "{1}{W}{W}", "", "their Oversold Cemetery", "{3}{B}")]
    [InlineData("Aura of Silence", "{1}{W}{W}", "", "their Divination", "{2}{U}")]
    [InlineData("Aura of Silence", "{1}{W}{W}", "", "Sol Ring", "{1}")]
    [InlineData("God-Pharaoh's Statue", "{6}", "", "their Giant Spider", "{5}{G}")]
    [InlineData("God-Pharaoh's Statue", "{6}", "", "Giant Spider", "{3}{G}")]
    [InlineData("High Seas", "{2}{U}", "", "Goblin Cohort", "{1}{R}")]
    [InlineData("High Seas", "{2}{U}", "", "their Giant Spider", "{4}{G}")]
    [InlineData("High Seas", "{2}{U}", "", "Warden of the Chained", "{2}{R}{G}")]
    [InlineData("High Seas", "{2}{U}", "", "Haunting Figment", "{1}{U}")]
    [InlineData("High Seas", "{2}{U}", "", "Dragon Fodder", "{1}{R}")]
    [InlineData("Bladegraft Aspirant", "{2}{R}", "", "Whispersilk Cloak", "{2}")]
    [InlineData("Bladegraft Aspirant", "{2}{R}", "", "Millstone", "{2}")]
    [InlineData("Bladegraft Aspirant", "{2}{R}", "", "their Whispersilk Cloak", "{3}")]
    [InlineData("It That Heralds the End", "", "", "Relic Golem", "{3}")]
    [InlineData("It That Heralds the End", "", "", "Gargantuan Leech", "{7}{B}")]
    [InlineData("It That Heralds the End", "", "", "Loreseeker's Stone", "{6}")]
    [InlineData("It That Heralds the End", "", "", "Ancient Stone Idol", "{9}")]
    [InlineData("It That Heralds the End", "", "", "Accomplished Automaton", "{6}")]
    [InlineData("It That Heralds the End", "", "", "their Ancient Stone Idol", "{10}")]
    [InlineData("Herald of War", "{3}{W}{W}", "", "Serra Angel", "{3}{W}{W}")]
    public void A_permanent_changes_what_the_spells_it_names_cost(string card, string mana, string board, string spell, string price)
    {
        var game = Aimed("Bear", says: "Elf");
        // Melek is no bigger than the instants and sorceries there.
        Put(game, "Shock", P0, Zone.Graveyard);
        Bring(game, card, mana);
        Lay(game, board);
        var theirs = spell.StartsWith("their ");
        Buy(game, theirs ? spell[6..] : spell, price, theirs ? P1 : P0);
    }

    [Fact]
    public void Gran_Gran_loots_whenever_she_becomes_tapped()
    {
        var game = Start();
        var it = Enter(game, "Gran-Gran");
        Put(game, "Shock", P0, Zone.Hand);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((39, 1, 1), (Library(game), Hand(game), game.P0().Graveyard.Count));
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal(39, Library(game));
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal((38, 1, 2), (Library(game), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Short Sword", true)]
    [InlineData("their Short Sword", false)]
    [InlineData("Millstone", false)]
    public void Sokka_Swordmaster_picks_up_an_equipment_as_combat_begins(string thing, bool takes)
    {
        var game = Start();
        var it = Enter(game, "Sokka, Swordmaster");
        var sword = Lay(game, thing)[0];
        Assert.True(Has(game, it, "Vigilance"));
        Begin(game, Step.BeginCombat);
        Assert.Equal((takes ? it : (ObjectId?)null, takes ? "4/4" : "3/3"), (game.State.Object(sword).AttachedTo, PT(game, it)));
    }

    [Fact]
    public void Mindsplice_Apparatus_gathers_oil_and_makes_instants_and_sorceries_cheaper()
    {
        var game = Start();
        Next(game, P1);
        Pool(game, "{3}{U}");
        var it = Put(game, "Mindsplice Apparatus", P0, Zone.Hand);
        Assert.True(Castable(game, it, "{3}{U}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "oil"));
        Next(game, P0, Step.Upkeep);
        Begin(game, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "oil"));
        Begin(game, Step.Main1);
        Buy(game, "Divination", "{U}");
        Lay(game, "grave Ornithopter");
        Buy(game, "Zombify", "{1}{B}");
        Buy(game, "Giant Spider", "{3}{G}");
        Buy(game, "Divination", "{2}{U}", P1);
    }

    [Fact]
    public void Herald_of_War_grows_as_it_attacks_and_leads_angels_and_humans()
    {
        var game = Start();
        var it = Enter(game, "Herald of War");
        Assert.True(Has(game, it, "Flying"));
        Attacks(game, it);
        Assert.Equal(1, Counters(game, it));
        Count(game, it, "+1/+1", 1);
        Buy(game, "Serra Angel", "{1}{W}{W}");
        Buy(game, "Kamahl, Pit Fighter", "{2}{R}{R}");
        Buy(game, "Giant Spider", "{3}{G}");
        Buy(game, "Serra Angel", "{3}{W}{W}", P1);
    }

    [Fact]
    public void Locket_of_Yesterdays_doesnt_count_the_spell_itself_cast_from_the_graveyard()
    {
        var game = Aimed();
        Enter(game, "Locket of Yesterdays");
        var card = Put(game, "Bump in the Night", P0, Zone.Graveyard);
        bool For(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        }
        Assert.Equal((false, true), (For("{4}{R}"), For("{5}{R}")));
        Put(game, "Bump in the Night", P0, Zone.Graveyard);
        Assert.Equal((false, true), (For("{3}{R}"), For("{4}{R}")));
    }

    [Fact]
    public void It_That_Heralds_the_End_makes_other_colorless_creatures_bigger()
    {
        var game = Start();
        var card = Put(game, "It That Heralds the End", P0, Zone.Hand);
        Assert.False(Castable(game, card, "{G}{G}"));
        Assert.True(Castable(game, card, "{C}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        var others = Lay(game, "Ornithopter|2/2 Bear|their Ornithopter");
        Assert.Equal("2/2 1/3 2/2 0/2", $"{PT(game, card)} {string.Join(" ", others.Select(x => PT(game, x)))}");
    }

    [Fact]
    public void Melek_Reforged_Researcher_is_twice_the_instants_and_sorceries_of_its_controllers_graveyard()
    {
        var game = Start();
        Lay(game, "grave Shock|grave Divination|grave Sol Ring|their grave Shock");
        var it = Enter(game, "Melek, Reforged Researcher");
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1);
        Pool(game, "{U}{U}");
        var cancel = Put(game, "Beast Within", P0, Zone.Hand);
        Assert.True(Castable(game, cancel, "{G}"));
    }

    [Fact]
    public void Mistform_Warchief_changes_what_it_shares_until_end_of_turn()
    {
        var game = Start(new Do(says: "Spider"));
        Lay(game, "hand Giant Spider");
        var it = Enter(game, "Mistform Warchief");
        Pay(game, it, "{T}");
        Assert.Equal("1/3 Blue Creature Spider", Looks(game, it));
        Buy(game, "Giant Spider", "{2}{G}");
        Buy(game, "Haunting Figment", "{1}{U}");
        Next(game, P1);
        Assert.Equal("1/3 Blue Creature Illusion", Looks(game, it));
    }

    [Theory]
    [InlineData("Killian, Ink Duelist", "{W}{B}", "Bear", 1, 3)]
    [InlineData("Killian, Ink Duelist", "{W}{B}", "Killian, Ink Duelist", 1, 3)]
    [InlineData("Killian, Ink Duelist", "{W}{B}", "Sol Ring", 3, 3)]
    [InlineData("Elderwood Scion", "{3}{G}{W}", "Elderwood Scion", 1, 5)]
    [InlineData("Elderwood Scion", "{3}{G}{W}", "Bear", 3, 3)]
    [InlineData("Spellwild Ouphe", "{1}{G}", "Spellwild Ouphe", 1, 1)]
    [InlineData("Spellwild Ouphe", "{1}{G}", "Bear", 3, 3)]
    public void A_spell_costs_less_or_more_for_what_it_targets(string card, string mana, string aim, int ours, int theirs)
    {
        // Beast Within costs {2}{G} and may target any permanent.
        foreach (var (who, price) in new[] { (P0, ours), (P1, theirs) })
        {
            var game = Start(new Do(aim), new Do(aim));
            var it = Play(game, card, mana);
            Lay(game, "their 2/2 Bear|their tapped Sol Ring");
            Assert.Equal(price, Spent(game, "Beast Within", who));
            Assert.Equal(aim == card ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        }
    }

    [Theory]
    [InlineData("Killian, Ink Duelist", "Lifelink Menace")]
    [InlineData("Elderwood Scion", "Trample Lifelink")]
    [InlineData("Thalia, the Survivor", "Lifelink")]
    [InlineData("Warden of Evos Isle", "Flying")]
    [InlineData("Bladegraft Aspirant", "Menace")]
    [InlineData("Mutagen Man, Living Ooze", "Trample")]
    public void The_keywords_of_one_that_changes_costs(string card, string keywords)
    {
        var game = Start();
        var it = Enter(game, card);
        Count(game, it, "+1/+1", 1);
        Assert.All(keywords.Split(' '), x => Assert.True(Has(game, it, x), x));
    }

    [Theory]
    [InlineData("Ambush Viper", true, Zone.Battlefield)]
    [InlineData("Llanowar Elves", true, Zone.Graveyard)]
    [InlineData("Ambush Viper", false, Zone.Graveyard)]
    public void Cunning_Nightbonder_keeps_spells_with_flash_from_being_countered(string spell, bool there, Zone after)
    {
        var game = Start(null, new Do(spell));
        if (there)
        {
            Next(game, P1);
            var card = Put(game, "Cunning Nightbonder", P0, Zone.Hand);
            Assert.True(CanCast(game, card));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            Next(game, P0);
        }
        var cast = Cast(game, spell, settle: false);
        var counter = Cast(game, "Counterspell", P1);
        Settle(game);
        Assert.Equal((after, Zone.Graveyard), (In(game, cast), In(game, counter)));
    }

    [Fact]
    public void Aura_of_Silence_is_sacrificed_to_destroy_an_artifact_or_enchantment()
    {
        var game = Start();
        var it = Enter(game, "Aura of Silence");
        var foes = Lay(game, "their Sol Ring|their 2/2 Bear");
        Pay(game, it);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, it, foes[0], foes[1]));
    }

    [Fact]
    public void God_Pharaohs_Statue_drains_at_its_controllers_end_step()
    {
        var game = Start();
        Enter(game, "God-Pharaoh's Statue");
        Begin(game, Step.End);
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Disruptor_Flute_makes_the_named_card_dearer_and_silences_it()
    {
        var game = Start(new Do("Bear", says: "Vulshok Morningstar"));
        Lay(game, "2/2 Bear|their hand Vulshok Morningstar|their hand Sol Ring");
        var (named, other) = (Put(game, "Vulshok Morningstar"), Put(game, "Whispersilk Cloak"));
        Assert.True(Offered(game, named, "{2}"));
        Next(game, P1);
        var it = Put(game, "Disruptor Flute", P0, Zone.Hand);
        Assert.True(Castable(game, it, "{2}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Next(game, P0);
        Assert.Equal((false, true), (Offered(game, named, "{5}"), Offered(game, other, "{2}")));
        Buy(game, "Vulshok Morningstar", "{5}");
        Buy(game, "Whispersilk Cloak", "{3}");
        Buy(game, "Vulshok Morningstar", "{5}", P1);
    }

    [Fact]
    public void Disruptor_Flute_leaves_the_mana_ability_of_the_named_card()
    {
        var game = Start(new Do(says: "Llanowar Elves"));
        Lay(game, "hand Llanowar Elves");
        var elves = Lay(game, "tapped Llanowar Elves")[0];
        Enter(game, "Disruptor Flute");
        Buy(game, "Llanowar Elves", "{3}{G}");
        Assert.Equal("G", TapsFor(game, elves));
    }

    [Theory]
    [InlineData("Kaervek's Torch", 4)]
    [InlineData("Opt", 2)]
    public void Kaerveks_Torch_costs_two_more_to_target_on_the_stack(string aim, int price)
    {
        var game = Start(new Do("P1"), new Do(aim));
        Mana(game);
        var torch = Cast(game, "Kaervek's Torch", settle: false);
        var opt = Cast(game, "Opt", settle: false);
        game.Emit(new PoolEmptied(P1));
        Cast(game, "Counterspell", P1, settle: false);
        Assert.Equal(20 - price, game.State.Player(P1).Pool.Total);
        ResolveTop(game);
        Assert.Equal((aim != "Opt", aim == "Opt"), (In(game, opt) == Zone.Stack, In(game, torch) == Zone.Stack));
    }

    [Fact]
    public void Kaerveks_Torch_deals_x()
    {
        var game = Start(new Do("P1", number: 3));
        var card = Put(game, "Kaervek's Torch", P0, Zone.Hand);
        Pool(game, "{3}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((17, 0), (Life(game, P1), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Power Artifact", "{U}{U}", "Hedron Matrix", "{2}")]
    [InlineData("Power Artifact", "{U}{U}", "Whispersilk Cloak", "{1}")]
    [InlineData("Power Artifact", "{U}{U}", "Short Sword", "{1}")]
    [InlineData("Power Artifact", "{U}{U}", "Simian Sling", "{1}")]
    [InlineData("Strong Back", "{2}{G}", "Hedron Matrix", "{1}")]
    [InlineData("Strong Back", "{2}{G}", "Whispersilk Cloak", "")]
    [InlineData("Strong Back", "{2}{G}", "Simian Sling", "{2}")]
    [InlineData("Bladegraft Aspirant", "{2}{R}", "Hedron Matrix", "{3}")]
    [InlineData("Bladegraft Aspirant", "{2}{R}", "Simian Sling", "{1}")]
    public void Equipping_costs_less_with_the_help_of(string card, string mana, string equipment, string price)
    {
        // Strong Back lowers what equip abilities cost, not reconfigure; Power Artifact leaves one mana.
        var who = card == "Bladegraft Aspirant" ? card : "Bear";
        var game = Start(new Do(card == "Power Artifact" ? equipment + "|Bear" : who));
        var thing = Put(game, equipment);
        Put(game, Card("2/2 Bear"), P0);
        var it = Play(game, card, mana);
        Pay(game, thing, price);
        Assert.Equal(who, Names(game, [game.State.Object(thing).AttachedTo.Value]));
    }

    [Fact]
    public void Power_Artifact_lowers_only_the_enchanted_artifacts_abilities()
    {
        var game = Start(new Do("Millstone|P1"));
        var (stone, other) = (Put(game, "Millstone"), Put(game, "Relic Golem"));
        Play(game, "Power Artifact", "{U}{U}");
        Pay(game, stone, "{1}{T}");
        Pay(game, other, "{2}{T}");
        Assert.Equal(36, Library(game, P1));
    }

    [Theory]
    [InlineData("Strong Back", "Bear", "Hedron Matrix", "{4}")]
    [InlineData("Bladegraft Aspirant", "", "Hedron Matrix", "{4}")]
    public void Equipping_another_creature_costs_what_is_printed(string card, string on, string equipment, string price)
    {
        var game = Start(new Do(on == "" ? "Ogre" : "Ogre|Bear"));
        Put(game, Card("2/2 Ogre"), P0);
        if (on == "")
            Put(game, card);
        else
        {
            var bear = Put(game, Card("2/2 Bear"), P0);
            game.Emit(new Attached(Put(game, card), bear));
        }
        var thing = Put(game, equipment);
        Pool(game, price);
        game.Take(Abilities(game, thing).First(x => x.Text.Contains("equip", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal("Ogre", Names(game, [game.State.Object(thing).AttachedTo.Value]));
    }

    [Fact]
    public void Strong_Back_grows_its_creature_for_each_aura_and_equipment_and_makes_auras_cheaper()
    {
        var game = Start(new Do("Bear"));
        var ours = Lay(game, "2/2 Bear|2/2 Ogre");
        Play(game, "Strong Back", "{2}{G}");
        Assert.Equal("4/4", PT(game, ours[0]));
        Buy(game, "Animal Friend", "{G}");
        Assert.Equal("6/6", PT(game, ours[0]));
        Lay(game, "worn Heavy Arbalest", ours[0]);
        Assert.Equal("8/8", PT(game, ours[0]));
        // Not a spell that isn't an aura, nor an opponent's aura.
        Assert.Equal(3, Spent(game, "Beast Within"));
        game = Start(new Do("Bear"), new Do("Bear"));
        Lay(game, "2/2 Bear with Strong Back");
        Assert.Equal(2, Spent(game, "Animal Friend", P1));
        game = Start(new Do("Ogre"));
        Lay(game, "2/2 Bear with Strong Back|2/2 Ogre");
        Assert.Equal(2, Spent(game, "Animal Friend"));
    }

    [Theory]
    [InlineData("Sewer Crocodile", "{5}{U}", "grave Forest|grave Shock|grave Millstone|grave Divination|grave Zombify", "{U}")]
    [InlineData("Sewer Crocodile", "{5}{U}", "2 grave Forest|2 grave Shock|grave Millstone|grave Divination|their grave Zombify", "{3}{U}")]
    [InlineData("Seafloor Stalker", "{2}{U}", "", "{3}{U}")]
    [InlineData("Seafloor Stalker", "{2}{U}", "2/2 Cleric|2/2 Cleric-Wizard|2/2 Rogue|their 2/2 Warrior", "{1}{U}")]
    [InlineData("Seafloor Stalker", "{2}{U}", "2/2 Cleric|2/2 Wizard|2/2 Warrior", "{U}")]
    public void It_slips_past_blockers_this_turn_for_less(string card, string mana, string board, string price)
    {
        var game = Start();
        var it = Play(game, card, mana);
        Lay(game, board);
        var foe = Put(game, Card("2/2 Bear"), P1);
        Assert.Equal("Bear", BlocksOf(game, it, foe));
        var power = Now(game, it).Power;
        Pay(game, it, price);
        Assert.Equal(card == "Seafloor Stalker" ? power + 1 : power, Now(game, it).Power);
        Assert.Equal("", BlocksOf(game, it, foe));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("Bear", power), (BlocksOf(game, it, foe), Now(game, it).Power));
    }

    [Theory]
    [InlineData("4 their Azorius Guildgate", "{B}{B}")]
    [InlineData("3 their Azorius Guildgate|their Plains|their Snow-Covered Forest|4 tapped Azorius Guildgate", "{4}{B}{B}")]
    public void Razorlash_Transmogrant_returns_for_less_against_nonbasic_lands(string board, string price)
    {
        var game = Start();
        var it = Play(game, "Razorlash Transmogrant", "{2}");
        Lay(game, board);
        Dies(game, it);
        Pay(game, it, price);
        Assert.Equal((Zone.Battlefield, "4/2"), (In(game, it), PT(game, it)));
        Next(game, P1);
        Assert.Equal("", BlocksOf(game, Put(game, Card("2/2 Bear"), P1), it));
    }

    [Theory]
    [InlineData("Azusa, Lost but Seeking", "{2}{W}{T}")]
    [InlineData("their Azusa, Lost but Seeking|tapped Urborg, Tomb of Yawgmoth", "{4}{W}{T}")]
    public void Esquire_of_the_King_rallies_for_less_beside_a_legend(string board, string price)
    {
        var game = Start();
        var it = Play(game, "Esquire of the King", "{W}");
        Lay(game, board);
        var both = Lay(game, "2/2 Bear|their 2/2 Bear");
        Pay(game, it, price);
        Assert.Equal("2/2 3/3 2/2", $"{PT(game, it)} {PT(game, both[0])} {PT(game, both[1])}");
        Next(game, P1);
        Assert.Equal("2/2", PT(game, both[0]));
    }

    [Theory]
    [InlineData("grown 2/2 Bear", "{1}{W}{T}")]
    [InlineData("2/2 Bear|their grown 2/2 Bear", "{3}{W}{T}")]
    public void Starport_Security_taps_another_creature_for_less_beside_a_counter(string board, string price)
    {
        var game = Start(new Do("Starport Security|Ogre"));
        var it = Play(game, "Starport Security", "{W}");
        Lay(game, board);
        var foe = Put(game, Card("2/2 Ogre"), P1);
        Pay(game, it, price);
        Assert.True(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Ornithopter", false, "{T}")]
    [InlineData("their Ornithopter|2/2 Bear", false, "{1}{U}{T}")]
    [InlineData("Ornithopter", true, "{1}{U}{T}")]
    public void Flying_Drone_loots_for_nothing_when_another_flyer_has_entered(string board, bool later, string price)
    {
        var game = Start();
        var it = Play(game, "Flying Drone", "{1}{U}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
        Lay(game, board);
        if (later)
        {
            Next(game, P1);
            Next(game, P0);
        }
        Pay(game, it, price);
        Assert.Equal((39, 0, 1), (Library(game), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Divination|Opt", "", 18, 22)]
    [InlineData("Divination", "{4}{B}", 18, 22)]
    public void Kami_of_Jealous_Thirst_drains_for_nothing_after_three_cards(string cast, string price, int theirs, int ours)
    {
        var game = Start();
        var it = Enter(game, "Kami of Jealous Thirst");
        Lay(game, string.Join('|', cast.Split('|').Select(x => "cast " + x)));
        Pay(game, it, price);
        Assert.Equal((theirs, ours), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("ship", false, "{3}{T}")]
    [InlineData("ship", true, "{6}{T}")]
    [InlineData("bear", false, "{6}{T}")]
    public void Thaumaton_Torpedo_is_cheaper_after_a_spacecraft_attacked(string attacker, bool later, string price)
    {
        var game = Start(new Do("Azorius Guildgate|Sol Ring"));
        var it = Play(game, "Thaumaton Torpedo", "{1}");
        var ship = Put(game, "Warmaker Gunship");
        Count(game, ship, "charge", 12);
        var board = Lay(game, "2/2 Bear|their Azorius Guildgate|their Sol Ring");
        Assert.NotEqual("", Attacks(game, attacker == "ship" ? ship : board[0]));
        if (later)
        {
            Next(game, P1);
            Next(game, P0);
        }
        Pay(game, it, price);
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, it, board[1], board[2]));
    }

    [Theory]
    [InlineData("grown grown 2/2 Bear|their grown 2/2 Bear", "{2}{G}{T}")]
    [InlineData("their grown 2/2 Bear", "{4}{G}{T}")]
    public void Deepwood_Denizen_draws_for_less_with_counters_on_its_side(string board, string price)
    {
        var game = Start();
        var it = Play(game, "Deepwood Denizen", "{2}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        Lay(game, board);
        // One on itself counts as well.
        Count(game, it, "+1/+1", 1);
        Count(game, it, "oil", 3);
        Pay(game, it, price);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Mutagen_Man_Living_Ooze_comes_with_x_tokens_that_cost_nothing_to_use()
    {
        var game = Start(new Do("Mutagen Man, Living Ooze"));
        var card = Put(game, "Mutagen Man, Living Ooze", P0, Zone.Hand);
        Assert.True(Castable(game, card, "{2}{G}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((0, 2), (game.P0().Pool.Total, Tokens(game).Count));
        var token = Tokens(game)[0].Id;
        Assert.Equal("Colorless Artifact Mutagen", Looks(game, token));
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, token));
        Begin(game, Step.Main1);
        Pay(game, token, "{T}");
        Assert.Equal(("3/4", 1), (PT(game, card), Tokens(game).Count));
        // An artifact that isn't a token costs what it costs.
        Pay(game, Put(game, "Millstone"), "{2}{T}");
    }

    [Fact]
    public void Mutagen_Man_Living_Ooze_leaves_an_opponents_tokens_dear()
    {
        var game = Start();
        Enter(game, "Mutagen Man, Living Ooze");
        Count(game, game.State.Battlefield.Single().Id, "+1/+1", 1);
        Next(game, P1);
        var card = Put(game, "Mutagen Man, Living Ooze", P1, Zone.Hand);
        Assert.True(Castable(game, card, "{1}{G}{G}", P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == card), P1);
        Settle(game);
        Dies(game, card);
        Pay(game, Assert.Single(Tokens(game, P1)).Id, "{1}{T}", by: P1);
    }

    [Fact]
    public void Embalmers_Tools_lower_what_creature_cards_in_their_controllers_graveyard_cost_to_use()
    {
        var game = Start();
        Play(game, "Embalmer's Tools", "{2}");
        var cards = Lay(game, "grave Anointer Priest|grave Drudge Beetle|2/2 Bear");
        Pay(game, cards[0], "{2}{W}");
        Assert.Equal((Zone.Exile, 1), (In(game, cards[0]), Tokens(game).Count));
        Pay(game, cards[1], "{4}{G}");
        // Not a creature on the battlefield, nor another player's cards.
        Pay(game, Put(game, "Hermitic Nautilus"), "{1}{U}");
        Next(game, P1);
        Pay(game, Put(game, "Anointer Priest", P1, Zone.Graveyard), "{3}{W}", by: P1);
    }

    [Fact]
    public void Embalmers_Tools_tap_a_zombie_to_mill_a_card()
    {
        var game = Aimed();
        var it = Enter(game, "Embalmer's Tools");
        var board = Lay(game, "2/2 Bear|their 2/2 Zombie|tapped 2/2 Zombie");
        Assert.False(Offered(game, it));
        var zombie = Cast(game, Card("2/2 Zombie"));
        Pay(game, it);
        Assert.Equal((true, false, 39), (Tapped(game, zombie), Tapped(game, board[0]), Library(game, P1)));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("their hand Forest", "{3}{T}", 3)]
    [InlineData("2 hand Forest", "{5}{T}", 5)]
    public void Loreseekers_Stone_asks_more_for_each_card_in_hand(string board, string price, int hand)
    {
        var game = Start();
        var it = Play(game, "Loreseeker's Stone", "{6}");
        Lay(game, board);
        Pay(game, it, price);
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData("Crackdown", "{2}{W}", "3/3 Ogre|white 3/3 Knight|2/5 Bear", "Ogre")]
    [InlineData("Marble Titan", "{3}{W}", "3/3 Ogre|white 4/4 Knight|2/5 Bear", "Ogre Knight")]
    [InlineData("Juntu Stakes", "{2}", "1/5 Ogre|0/4 Wall|2/1 Bear", "Ogre Wall")]
    [InlineData("Blizzard", "", "Ornithopter|Giant Spider|2/1 Bear", "Ornithopter")]
    [InlineData("An-Zerrin Ruins", "{2}{R}{R}", "1/1 Elf|2/1 Bear|Elven Riders", "Elf Elven Riders")]
    public void Creatures_it_names_stay_tapped_on_both_sides(string card, string mana, string creatures, string held)
    {
        var game = Start(new Do(says: "Elf"));
        Lay(game, "their hand Llanowar Elves");
        var it = Bring(game, card, mana);
        var ours = Lay(game, string.Join('|', creatures.Split('|').Select(x => "tapped " + x)));
        var theirs = Lay(game, string.Join('|', creatures.Split('|').Select(x => "their tapped " + x)));
        foreach (var (who, all) in new[] { (P1, theirs), (P0, ours) })
        {
            Next(game, who, Step.Untap);
            Combat(game, Step.Untap, []);
            Assert.Equal(held, Names(game, all.Where(x => Tapped(game, x))));
        }
        Dies(game, it);
        Combat(game, Step.Untap, []);
        Assert.Equal("", Names(game, ours.Where(x => Tapped(game, x))));
    }

    [Fact]
    public void Marble_Titan_holds_itself_too()
    {
        var game = Start();
        var it = Lay(game, "tapped Marble Titan")[0];
        Next(game, P0, Step.Untap);
        Combat(game, Step.Untap, []);
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void Robaran_Mercenaries_have_the_activated_abilities_of_their_legends()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Robaran Mercenaries", "{3}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        var board = Lay(game, "Prodigal Sorcerer|their Kamahl, Pit Fighter");
        Assert.Empty(Abilities(game, it));
        var ours = Lay(game, "tapped Kamahl, Pit Fighter|tapped Oketra the True");
        Assert.False(Has(game, it, "Haste"));
        Pay(game, it, "{T}", "3 damage");
        Assert.Equal(17, Life(game, P1));
        Pay(game, it, "{3}{W}", "Warrior");
        Assert.Single(Tokens(game));
        game.Emit(new Untapped(it));
        Dies(game, ours[0]);
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("3 damage", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(Zone.Battlefield, In(game, board[0]));
    }

    [Theory]
    [InlineData("Count Nefaria", "{3}{B}")]
    [InlineData("The Balrog, Durin's Bane", "{4}{B}{R}")]
    public void A_sacrificed_token_was_a_permanent_too(string card, string mana)
    {
        var game = Aimed();
        Lay(game, "cast Dragon Fodder|cast Village Rites");
        Assert.Single(Tokens(game));
        Buy(game, card, mana);
    }

    [Theory]
    [InlineData("Rowdy Research", "2 2/2 Bear", "{4}{U}")]
    [InlineData("Witchstalker Frenzy", "3 2/2 Bear", "{R}")]
    public void Its_siblings_count_each_creature_that_attacked(string card, string attackers, string mana)
    {
        var game = Aimed("Idler");
        var ours = Lay(game, attackers);
        Lay(game, "their 2/2 Idler");
        Attacks(game, ours);
        Dies(game, ours[0]);
        Buy(game, card, mana);
    }

    [Fact]
    public void Johanns_Stopgap_costs_less_bargained()
    {
        var game = Start(new Do("Ogre"));
        var board = Lay(game, "tapped Sol Ring|their 2/2 Ogre");
        Buy(game, "Johann's Stopgap", "{1}{U}");
        Assert.Equal(("Graveyard,Hand", 1), (Zones(game, board), Hand(game)));
        // Refused with mana enough for either, it costs {3}{U}; agreed to, {1}{U}.
        foreach (var yes in new[] { true, false })
        {
            game = Start(new Do("Ogre", yes: yes));
            board = Lay(game, "tapped Sol Ring|their 2/2 Ogre");
            Assert.Equal(yes ? 2 : 4, Spent(game, "Johann's Stopgap"));
            Assert.Equal(yes ? Zone.Graveyard : Zone.Battlefield, In(game, board[0]));
        }
    }

    [Fact]
    public void Haunting_Figment_attacks_without_tapping()
    {
        var game = Start();
        var figment = Enter(game, "Haunting Figment");
        Fight(game, [figment]);
        Assert.Equal((18, false), (Life(game, P1), Tapped(game, figment)));
    }

    [Fact]
    public void An_adventure_was_an_instant_spell_though_its_creature_was_cast_since()
    {
        var game = Start(new Do("Ogre"));
        Lay(game, "their 2/2 Ogre");
        var figment = Enter(game, "Haunting Figment");
        var card = Put(game, "Sword Coast Serpent // Capsizing Wave", P0, Zone.Hand);
        foreach (var mana in new[] { "{1}{U}", "{5}{U}{U}" })
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card), P0);
            Settle(game);
        }
        Assert.Equal(Zone.Battlefield, In(game, card));
        Assert.Equal("", BlocksOf(game, figment, Put(game, Card("2/2 Bear"), P1)));
        // The creature half alone is neither.
        game = Start();
        figment = Enter(game, "Haunting Figment");
        Cast(game, "Giant Spider");
        Assert.Equal("Bear", BlocksOf(game, figment, Put(game, Card("2/2 Bear"), P1)));
    }
}
