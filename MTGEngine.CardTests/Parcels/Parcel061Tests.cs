using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 061: triggers that deal damage, things done at the end of combat or at the next end step, and triggers that destroy.</summary>
public sealed class Parcel061Tests : CardPlay
{
    const int FaceDown = -3, Evoke = -8, Sneak = -18, Disturb = -25;

    /// <summary>A creature as "2/2 Elf,Warrior {1}{G} Flying" says.</summary>
    static CardDefinition Body(string name, string what)
    {
        var words = what.Split(' ');
        var size = words[0].Split('/');
        return Creature(name, int.Parse(size[0]), int.Parse(size[1]), cost: words.Length > 2 ? words[2] : "{1}{G}") with { Subtypes = [.. (words.Length > 1 ? words[1] : "Bear").Split(',')], Keywords = [.. words.Skip(3)] };
    }

    static ObjectId Mine(Game game, string what = "2/2", string name = "Mine", Zone zone = Zone.Battlefield) => Put(game, Body(name, what), P0, zone);

    static ObjectId Foe(Game game, string what = "2/2", string name = "Foe", Zone zone = Zone.Battlefield) => Put(game, Body(name, what), P1, zone);

    /// <summary>A card without text that is what its type line says: "Legendary Creature - Dragon".</summary>
    static CardDefinition Kind(string line, string cost = "{1}", string name = null)
    {
        var halves = line.Split(" - ");
        var words = halves[0].Split(' ').ToList();
        var legendary = words.Remove("Legendary");
        var body = words.Contains("Creature");
        return Thing(name ?? line, cost, [.. words]) with { Power = body ? 2 : null, Toughness = body ? 2 : null, Supertypes = legendary ? ["Legendary"] : [], Subtypes = halves.Length > 1 ? [.. halves[1].Split(' ')] : [] };
    }

    static CardDefinition Relic(string name = "Relic", string cost = "{2}") => Kind("Artifact", cost, name);

    static CardDefinition Charm(string name = "Charm", string cost = "{1}{W}") => Kind("Enchantment", cost, name);

    static CardDefinition Walker(string name = "Walker", int loyalty = 5) => Kind("Planeswalker", "{3}", name) with { Loyalty = loyalty };

    static CardDefinition Token(CardDefinition card) => card with { IsToken = true };

    static void Arrives(Game game, CardDefinition card, PlayerId? whose = null)
    {
        Put(game, card, whose ?? P0);
        Settle(game);
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Hurt(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x) == Zone.Battlefield ? Damage(game, x).ToString() : In(game, x).ToString()));

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => string.Join(" ", new[] { Looks(game, x.Id) }.Concat(Now(game, x.Id).Keywords.Order()))));

    static void Gives(Game game, ObjectId id, PlayerId by)
    {
        game.Sacrifice(by, id);
        Settle(game);
    }

    static void Taps(Game game, ObjectId id)
    {
        game.Tap(id);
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

    /// <summary>A player casts a spell without text of this kind.</summary>
    static ObjectId Spell(Game game, string line, PlayerId? by = null, string cost = "{1}", bool settle = true) => As(game, Put(game, Kind(line, cost), by ?? P0, Zone.Hand), cost, by: by, settle: settle);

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

    /// <summary>Another turn begins, after this many spells in the one before.</summary>
    static void DayOrNight(Game game, int spells)
    {
        typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
        Settle(game);
    }

    /// <summary>A player taps a permanent for mana by hand.</summary>
    static void TapMana(Game game, ObjectId source, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == source), who);
        Assert.Equal(1, game.State.Player(who).Pool.Total);
        game.TapsForManaByHand = [];
        Settle(game);
    }

    /// <summary>Casts a card face down for {3} and turns it up for its morph cost.</summary>
    static ObjectId Unmask(Game game, string name, string mana)
    {
        var card = As(game, Put(game, name, P0, Zone.Hand), "{3}", FaceDown);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        return card;
    }

    /// <summary>A creature attacks the planeswalker.</summary>
    static void AttackWalker(Game game, ObjectId attacker, ObjectId walker)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, game.State.ActivePlayer));
        game.Emit(new AttackersDeclared(game.State.ActivePlayer, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(walker))));
        Settle(game);
    }

    // ---- Damage to each opponent ----

    [Fact]
    public void Zhur_Taa_Druid_burns_when_tapped_for_mana_and_not_when_it_attacks()
    {
        var game = Start();
        var druid = Play(game, "Zhur-Taa Druid", "{R}{G}");
        Assert.Equal("G", TapsFor(game, druid));
        TapMana(game, druid);
        Assert.Equal(("20:19", true), (Lives(game), Tapped(game, druid)));
        game.Emit(new Untapped(druid));
        var foe = Foe(game, "0/4");
        Fight(game, [druid], (foe, druid));
        Assert.Equal(("20:19", true, 1), (Lives(game), Tapped(game, druid), Damage(game, foe)));
        game.Emit(new Untapped(druid));
        Begin(game, Step.Main2);
        As(game, Put(game, Kind("Artifact", "{G}"), P0, Zone.Hand), "");
        Assert.Equal(("20:18", true), (Lives(game), Tapped(game, druid)));
    }

    [Fact]
    public void Forge_Boss_burns_for_the_first_other_creature_sacrificed_each_turn()
    {
        var game = Start();
        var boss = Play(game, "Forge Boss", "{2}{B}{R}");
        Gives(game, Put(game, Relic(), P0), P0);
        Gives(game, Foe(game), P1);
        Dies(game, Mine(game));
        Assert.Equal("20:20", Lives(game));
        Gives(game, Mine(game), P0);
        Assert.Equal("20:18", Lives(game));
        Gives(game, Mine(game), P0);
        Assert.Equal("20:18", Lives(game));
        Next(game, P1);
        Gives(game, Mine(game), P0);
        Assert.Equal("20:16", Lives(game));
        Next(game, P0);
        Gives(game, boss, P0);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Teapot_Slinger_burns_at_the_fourth_mana_spent_in_a_turn()
    {
        var game = Start();
        var it = Play(game, "Teapot Slinger", "{3}{R}");
        Assert.True(Has(game, it, "Menace"));
        Spell(game, "Artifact", cost: "{4}");
        Assert.Equal("20:20", Lives(game));
        Next(game, P0);
        Spell(game, "Artifact", cost: "{3}");
        Assert.Equal("20:20", Lives(game));
        var second = Spell(game, "Artifact", cost: "{2}", settle: false);
        ResolveTop(game);
        Assert.Equal(("20:18", Zone.Stack), (Lives(game), In(game, second)));
        Settle(game);
        Spell(game, "Artifact", cost: "{4}");
        Assert.Equal("20:18", Lives(game));
        Spell(game, "Instant", P1, "{4}");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Brimstone_Vandal_makes_it_day_and_burns_when_that_changes()
    {
        var game = Start();
        var it = Play(game, "Brimstone Vandal", "{2}{R}");
        Assert.Equal(("Day", "20:20", true), (game.State.DayNight, Lives(game), Has(game, it, "Menace")));
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Play(game, "Brimstone Vandal", "{2}{R}");
        Assert.Equal(("Night", "20:19"), (game.State.DayNight, Lives(game)));
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Spireside_Infiltrator_burns_whenever_it_becomes_tapped()
    {
        var game = Start();
        var it = Play(game, "Spireside Infiltrator", "{2}{R}");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("20:19", Lives(game));
        Taps(game, it);
        Assert.Equal("20:19", Lives(game));
        game.Emit(new Untapped(it));
        Use(game, Put(game, "Icy Manipulator", P1), by: P1);
        Assert.Equal((true, "20:18"), (Tapped(game, it), Lives(game)));
        Taps(game, Mine(game));
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("2/2 Goblin", true, 19)]
    [InlineData("2/2 Bear", true, 20)]
    [InlineData("2/2 Goblin", false, 20)]
    public void Boggart_Cursecrafter_burns_for_another_Goblin_of_yours(string what, bool mine, int life)
    {
        var game = Start();
        var it = Play(game, "Boggart Cursecrafter", "{B}{R}");
        Assert.True(Has(game, it, "Deathtouch"));
        Dies(game, mine ? Mine(game, what) : Foe(game, what));
        Assert.Equal($"20:{life}", Lives(game));
        Dies(game, it);
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 18)]
    [InlineData(Zone.Exile, 20)]
    public void Klingon_Strike_Force_burns_as_it_dies(Zone to, int life)
    {
        var game = Start();
        var it = Play(game, "Klingon Strike Force", "{3}{R}{R}");
        Assert.Equal((true, true), (Has(game, it, "Trample"), Has(game, it, "Haste")));
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Fact]
    public void Impact_Tremors_burn_for_each_creature_of_yours_that_enters()
    {
        var game = Start();
        Play(game, "Impact Tremors", "{1}{R}");
        Arrives(game, Bear, P1);
        Arrives(game, Relic());
        Assert.Equal("20:20", Lives(game));
        Spell(game, "Creature");
        Assert.Equal("20:19", Lives(game));
        Cast(game, "Raise the Alarm");
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData("Chandra, Novice Pyromancer", true, 19)]
    [InlineData("Garruk, Unleashed", true, 20)]
    [InlineData("Chandra, Novice Pyromancer", false, 20)]
    public void Keral_Keep_Disciples_burn_for_a_loyalty_ability_of_your_Chandra(string walker, bool mine, int life)
    {
        var game = Start();
        Play(game, "Keral Keep Disciples", "{2}{R}{R}");
        Mine(game);
        var (who, at) = (mine ? P0 : P1, Put(game, walker, mine ? P0 : P1));
        if (!mine) Next(game, P1);
        var before = Counters(game, at, "loyalty");
        game.Take(Abilities(game, at, who)[0], who);
        Assert.Equal(before + 1, Counters(game, at, "loyalty"));
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(($"20:{life}", life == 19 ? 1 : 0), (Lives(game), game.State.Stack.Count));
    }

    [Fact]
    public void Drannith_Stinger_burns_for_another_card_cycled()
    {
        var game = Start();
        var it = Put(game, "Drannith Stinger", P0, Zone.Hand);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, 1, "20:20"), (In(game, it), Hand(game), Lives(game)));
        Play(game, "Drannith Stinger", "{1}{R}");
        Pay(game, Put(game, "Drannith Stinger", P0, Zone.Hand), "{1}");
        Assert.Equal((2, "20:19"), (Hand(game), Lives(game)));
        game.Discard(P0, Put(game, "Drannith Stinger", P0, Zone.Hand));
        Settle(game);
        Pay(game, Put(game, "Drannith Stinger", P1, Zone.Hand), "{1}", by: P1);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Invasion_of_Karsus_burns_every_creature_and_planeswalker()
    {
        var game = Start();
        ObjectId[] bodies = [Mine(game, "2/5"), Foe(game, "2/5"), Foe(game, "2/3")];
        var (ours, theirs) = (Put(game, Walker(), P0), Put(game, Walker("Theirs"), P1));
        Play(game, "Invasion of Karsus // Refraction Elemental", "{2}{R}{R}");
        Assert.Equal(("3,3,Graveyard", 2, 2, "20:20"), (Hurt(game, bodies), Counters(game, ours, "loyalty"), Counters(game, theirs, "loyalty"), Lives(game)));
    }

    [Theory]
    [InlineData(true, 18, Zone.Graveyard)]
    [InlineData(false, 20, Zone.Battlefield)]
    public void Invasion_of_Karsus_defeated_is_the_Refraction_Elemental(bool pays, int after, Zone zone)
    {
        var game = Start(second: new Do("Invasion of Karsus", yes: pays));
        var it = Put(game, "Invasion of Karsus // Refraction Elemental");
        Settle(game);
        if (Counters(game, it, "defense") == 0) Count(game, it, "defense", 1);
        Count(game, it, "defense", -Counters(game, it, "defense"));
        Assert.Equal(("4/4 Red Creature Elemental", "20:20"), (Looks(game, it), Lives(game)));
        Spell(game, "Instant", P1);
        Assert.Equal("20:20", Lives(game));
        var spell = Spell(game, "Creature", settle: false);
        ResolveTop(game);
        Assert.Equal(("20:18", Zone.Stack), (Lives(game), In(game, spell)));
        Settle(game);
        game.Emit(new LifeChanged(P1, 2, "test"));
        game.Take(game.LegalActions(P0).Count > 0 && For(game, Put(game, "Murder", P1, Zone.Hand), "{1}{B}{B}", by: P1) ? game.LegalActions(P1).OfType<CastSpell>().First(x => game.State.Object(x.Card).Card.Name == "Murder") : null, P1);
        Settle(game);
        Assert.Equal(($"20:{after}", pays ? Zone.Graveyard : Zone.Battlefield), (Lives(game), In(game, it)));
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData("Black Waltz No. 3", "{2}{B}{R}", "Instant", 2, "Flying Deathtouch")]
    [InlineData("Black Waltz No. 3", "{2}{B}{R}", "Artifact", 2, "")]
    [InlineData("Black Waltz No. 3", "{2}{B}{R}", "Artifact Creature", 0, "")]
    [InlineData("Cabal Paladin", "{3}{B}", "Artifact", 2, "")]
    [InlineData("Cabal Paladin", "{3}{B}", "Legendary Creature", 2, "")]
    [InlineData("Cabal Paladin", "{3}{B}", "Enchantment - Saga", 2, "")]
    [InlineData("Cabal Paladin", "{3}{B}", "Enchantment", 0, "")]
    [InlineData("Firespitter Whelp", "{2}{R}", "Sorcery", 1, "Flying")]
    [InlineData("Firespitter Whelp", "{2}{R}", "Creature - Dragon", 1, "")]
    [InlineData("Firespitter Whelp", "{2}{R}", "Creature - Bear", 0, "")]
    [InlineData("Electrostatic Field", "{1}{R}", "Instant", 1, "Defender")]
    [InlineData("Electrostatic Field", "{1}{R}", "Sorcery", 1, "")]
    [InlineData("Electrostatic Field", "{1}{R}", "Artifact", 0, "")]
    public void Your_spells_of_a_kind_burn_each_opponent(string card, string cost, string spell, int damage, string keywords)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.All(keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries), x => Assert.True(Has(game, it, x)));
        Assert.Equal("20:20", Lives(game));
        var cast = Spell(game, spell, settle: false);
        if (damage > 0) ResolveTop(game);
        Assert.Equal(($"20:{20 - damage}", Zone.Stack), (Lives(game), In(game, cast)));
        Settle(game);
        Next(game, P1);
        Spell(game, spell, P1);
        Assert.Equal($"20:{20 - damage}", Lives(game));
    }

    [Fact]
    public void Rumbling_Slum_burns_everybody_in_your_upkeep()
    {
        var game = Start();
        Play(game, "Rumbling Slum", "{1}{R}{G}{G}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("19:19", Lives(game));
    }

    [Fact]
    public void Enslave_makes_the_creature_burn_its_owner()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, "3/3 Bear {1}{G} Lifelink");
        var aura = Play(game, "Enslave", "{4}{B}{B}");
        Assert.Equal((foe, P0), (game.State.Object(aura).AttachedTo.Value, Whose(game, foe)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("21:19", Lives(game));
        Dies(game, aura);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Enslave_on_your_own_creature_burns_you()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        Play(game, "Enslave", "{4}{B}{B}");
        Next(game, P0, Step.Upkeep);
        Assert.Equal("19:20", Lives(game));
    }

    // ---- Damage to a target opponent or player, to you ----

    [Fact]
    public void Biotech_Specialist_burns_for_an_artifact_sacrificed_as_its_lander()
    {
        var game = Start();
        Play(game, "Biotech Specialist", "{R}{G}");
        var lander = Assert.Single(Tokens(game)).Id;
        Gives(game, Mine(game), P0);
        Gives(game, Put(game, Relic(), P1), P1);
        Assert.Equal(("20:20", "Lander"), (Lives(game), string.Join(" ", Now(game, lander).Subtypes)));
        Pay(game, lander, "{2}{T}");
        Assert.Equal(("20:18", 1, true), (Lives(game), On(game, "Forest"), Tapped(game, game.Find("Forest", Zone.Battlefield).Id)));
    }

    [Fact]
    public void Shocking_Sharpshooter_burns_for_another_creature_of_yours()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Shocking Sharpshooter", "{1}{R}"), "Reach"));
        Arrives(game, Bear, P1);
        Arrives(game, Relic());
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Bear);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Abraded_Bluffs_burn_an_opponent_as_they_enter()
    {
        var game = Start();
        var it = PlayLand(game, "Abraded Bluffs");
        Assert.Equal(("20:19", true, "RW"), (Lives(game), Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("Hired Claw", 1)]
    [InlineData("Hired Claw|Lizard", 1)]
    [InlineData("Mine", 0)]
    public void Hired_Claw_burns_once_when_Lizards_attack(string attackers, int damage)
    {
        var game = Start();
        var it = Play(game, "Hired Claw", "{R}");
        var (lizard, other) = (Mine(game, "2/2 Lizard", "Lizard"), Mine(game));
        ObjectId[] all = [it, lizard, other];
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, [.. all.Where(x => attackers.Split('|').Contains(game.State.Object(x).Card.Name))]);
        Assert.Equal($"20:{20 - damage}", Lives(game));
    }

    [Fact]
    public void Hired_Claw_grows_once_a_turn_after_an_opponent_lost_life()
    {
        var game = Start();
        var it = Play(game, "Hired Claw", "{R}");
        Assert.False(Offered(game, it, "{1}{R}"));
        Hit(game, it, P0, 1);
        Assert.False(Offered(game, it, "{1}{R}"));
        Hit(game, it, P1, 1);
        Pay(game, it, "{1}{R}");
        Assert.Equal("2/3", PT(game, it));
        Assert.False(Offered(game, it, "{1}{R}"));
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}{R}"));
        Hit(game, it, P1, 1);
        Pay(game, it, "{1}{R}");
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Hearthborn_Battler_burns_for_the_second_spell_of_any_player()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Hearthborn Battler", "{2}{R}"), "Haste"));
        Spell(game, "Instant", P1);
        Assert.Equal("20:20", Lives(game));
        Spell(game, "Instant");
        Assert.Equal("20:18", Lives(game));
        Spell(game, "Instant", P1);
        Assert.Equal("20:16", Lives(game));
        Spell(game, "Instant", P1);
        Spell(game, "Instant");
        Assert.Equal("20:16", Lives(game));
    }

    [Theory]
    [InlineData(true, "{3}{R}", "P1", "20:19")]
    [InlineData(false, "{1}{R}", "P0", "19:20")]
    public void Steampath_Charger_burns_a_player_as_it_dies(bool offspring, string mana, string at, string after)
    {
        var game = Start(new Do(at, yes: offspring));
        var it = As(game, Put(game, "Steampath Charger", P0, Zone.Hand), mana);
        Assert.Equal(("2/1", offspring ? "Steampath Charger 1/1" : ""), (PT(game, it), string.Join(",", Tokens(game).Select(x => $"{x.Card.Name} {PT(game, x.Id)}"))));
        Dies(game, offspring ? Tokens(game)[0].Id : it);
        Assert.Equal(after, Lives(game));
    }

    [Fact]
    public void Sell_Sword_Brute_burns_you_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Sell-Sword Brute", "{1}{R}");
        Dies(game, Mine(game));
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        Assert.Equal("18:20", Lives(game));
    }

    [Fact]
    public void Jinxed_Ring_burns_its_controller_for_what_goes_to_that_graveyard()
    {
        var game = Start(new Do("Mine"));
        var ring = Play(game, "Jinxed Ring", "{2}");
        Dies(game, Foe(game));
        Dies(game, Put(game, Token(Bear), P0));
        game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Dies(game, Put(game, "Forest"));
        Assert.Equal("19:20", Lives(game));
        var stolen = Foe(game);
        game.Emit(new ControlChanged(stolen, P0));
        Dies(game, stolen);
        Assert.Equal("19:20", Lives(game));
        Mine(game);
        Pay(game, ring);
        Assert.Equal((P1, "18:20", 0), (Whose(game, ring), Lives(game), On(game, "Mine")));
        Dies(game, Put(game, "Forest"));
        Assert.Equal("18:20", Lives(game));
        Dies(game, Foe(game));
        Assert.Equal("18:19", Lives(game));
        Next(game, P0);
        Assert.Equal(P1, Whose(game, ring));
    }

    [Fact]
    public void Jinxed_Ring_burns_you_for_itself()
    {
        var game = Start();
        Dies(game, Put(game, "Jinxed Ring"));
        Assert.Equal("19:20", Lives(game));
    }

    // ---- Damage to that creature, to that player ----

    [Fact]
    public void Acolyte_of_the_Inferno_burns_each_blocker_and_becomes_renowned()
    {
        var game = Start();
        var it = Play(game, "Acolyte of the Inferno", "{2}{R}");
        var (one, two) = (Foe(game, "0/5", "One"), Foe(game, "0/5", "Two"));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Combat(game, Step.DeclareBlockers, [it], (one, it), (two, it));
        Assert.Equal("2,2", Hurt(game, one, two));
        Next(game, P0);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(("4/2", "20:17"), (PT(game, it), Lives(game)));
        game.Emit(new Untapped(it));
        Begin(game, Step.Main2);
        Fight(game, [it]);
        Assert.Equal(("4/2", "20:13"), (PT(game, it), Lives(game)));
    }

    [Fact]
    public void Spiteful_Visions_give_and_hurt_for_every_card_drawn()
    {
        var game = Start();
        Play(game, "Spiteful Visions", "{2}{B}{R}");
        Turn(game, P1);
        Assert.Equal((2, 0, "20:18"), (Hand(game, P1), Hand(game), Lives(game)));
        Turn(game, P0);
        Assert.Equal((2, 2, "18:18"), (Hand(game, P1), Hand(game), Lives(game)));
        Cast(game, "Divination");
        Assert.Equal("16:18", Lives(game));
    }

    [Fact]
    public void Vengeful_Tracker_burns_the_opponent_who_sacrifices_an_artifact()
    {
        var game = Start();
        Play(game, "Vengeful Tracker", "{1}{R}");
        Gives(game, Put(game, Relic(), P0), P0);
        Gives(game, Foe(game), P1);
        Dies(game, Put(game, Relic(), P1));
        Assert.Equal("20:20", Lives(game));
        Gives(game, Put(game, Relic(), P1), P1);
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("Manabarbs", 1, 1)]
    [InlineData("Burning Earth", 0, 1)]
    public void Lands_tapped_for_mana_burn_the_one_who_taps(string card, int basic, int nonbasic)
    {
        var game = Start();
        Play(game, card, "{3}{R}");
        TapMana(game, Put(game, "Forest", P1), P1);
        Assert.Equal($"20:{20 - basic}", Lives(game));
        TapMana(game, Put(game, "Wasteland", P1), P1);
        Assert.Equal($"20:{20 - basic - nonbasic}", Lives(game));
        TapMana(game, Put(game, "Zhur-Taa Druid", P1), P1);
        Assert.Equal($"19:{20 - basic - nonbasic}", Lives(game));
        ObjectId[] mine = [Put(game, "Wasteland"), Put(game, "Wasteland")];
        Taps(game, Put(game, "Wasteland"));
        Assert.Equal($"19:{20 - basic - nonbasic}", Lives(game));
        var spell = As(game, Put(game, Kind("Artifact", "{2}"), P0, Zone.Hand), "", settle: false);
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal(($"17:{20 - basic - nonbasic}", Zone.Stack, true, true), (Lives(game), In(game, spell), Tapped(game, mine[0]), Tapped(game, mine[1])));
    }

    [Theory]
    [InlineData("Thunderbreak Regent", "Shock", true, 17)]
    [InlineData("Drake", "Shock", true, 17)]
    [InlineData("Mine", "Shock", true, 20)]
    [InlineData("Drake", "Shock", false, 20)]
    [InlineData("Thunderbreak Regent", "Prodigal Sorcerer", true, 17)]
    public void Thunderbreak_Regent_burns_who_targets_your_Dragon(string at, string with, bool theirs, int life)
    {
        var game = Start(new Do(at), new Do(at));
        Assert.True(Has(game, Play(game, "Thunderbreak Regent", "{2}{R}{R}"), "Flying"));
        Mine(game, "2/5 Dragon", "Drake");
        Mine(game, "2/5");
        if (with == "Shock")
            Cast(game, with, theirs ? P1 : P0);
        else
            Use(game, Put(game, with, P1), by: P1);
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Fact]
    public void Powerstone_Minefield_burns_attackers_and_blockers()
    {
        var game = Start();
        Play(game, "Powerstone Minefield", "{2}{R}{W}");
        var (one, two, idle, foe, calm) = (Mine(game, "0/5"), Mine(game, "0/5"), Mine(game, "0/5"), Foe(game, "0/5"), Foe(game, "0/5"));
        Fight(game, [one, two], (foe, one));
        Assert.Equal("2,2,0,2,0", Hurt(game, one, two, idle, foe, calm));
    }

    [Fact]
    public void Circle_of_Flame_burns_ground_creatures_that_attack_you_or_your_planeswalker()
    {
        var game = Start();
        Play(game, "Circle of Flame", "{1}{R}");
        var mine = Mine(game, "0/5");
        Fight(game, [mine]);
        Assert.Equal(0, Damage(game, mine));
        var walker = Put(game, Walker(), P0);
        var (ground, air, last) = (Foe(game, "0/5"), Foe(game, "0/5 Bird {1} Flying"), Foe(game, "0/5"));
        Next(game, P1);
        Fight(game, [ground, air]);
        Assert.Equal("1,0,0", Hurt(game, ground, air, last));
        AttackWalker(game, last, walker);
        Assert.Equal("1,0,1", Hurt(game, ground, air, last));
    }

    [Fact]
    public void Raking_Canopy_burns_flyers_that_attack_you()
    {
        var game = Start();
        Play(game, "Raking Canopy", "{1}{G}{G}");
        var mine = Mine(game, "0/5 Bird {1} Flying");
        Fight(game, [mine]);
        var walker = Put(game, Walker(), P0);
        var (ground, air, last) = (Foe(game, "0/5"), Foe(game, "0/5 Bird {1} Flying"), Foe(game, "0/5 Bird {1} Flying"));
        Next(game, P1);
        Fight(game, [ground, air]);
        AttackWalker(game, last, walker);
        Assert.Equal("0,0,4,0", Hurt(game, mine, ground, air, last));
    }

    [Fact]
    public void Caltrops_burn_every_attacker()
    {
        var game = Start();
        Play(game, "Caltrops", "{3}");
        var (mine, foe, idle) = (Mine(game, "0/5"), Foe(game, "0/5"), Foe(game, "0/5"));
        Fight(game, [mine], (idle, mine));
        Assert.Equal("1,0,0", Hurt(game, mine, foe, idle));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal("0,1,0", Hurt(game, mine, foe, idle));
    }

    [Theory]
    [InlineData(true, 1, Zone.Graveyard)]
    [InlineData(false, 1, Zone.Battlefield)]
    [InlineData(true, 0, Zone.Battlefield)]
    public void Gideon_the_Oathless_has_ward_discard_a_card(bool pays, int held, Zone after)
    {
        var game = Start(second: new Do("Gideon the Oathless", yes: pays));
        var it = Play(game, "Gideon the Oathless", "{2}{B}");
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Murder", P1);
        Assert.Equal((after, pays ? 0 : held), (In(game, it), Hand(game, P1)));
    }

    [Fact]
    public void Gideon_the_Oathless_burns_for_their_creatures_and_loyalty_abilities()
    {
        var game = Start(second: new Do("Test Bear"));
        Play(game, "Gideon the Oathless", "{2}{B}");
        Arrives(game, Bear);
        Use(game, Put(game, "Garruk, Unleashed"), "-2");
        Arrives(game, Relic(), P1);
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Bear, P1);
        Assert.Equal("20:19", Lives(game));
        var garruk = Put(game, "Garruk, Unleashed", P1);
        Next(game, P1);
        game.Take(Abilities(game, garruk, P1)[0], P1);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("20:18", 1), (Lives(game), game.State.Stack.Count));
        var tim = Enter(game, "Prodigal Sorcerer", P1);
        Assert.Equal(17, Life(game, P1));
        Use(game, tim, by: P1);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Invader_Parasite_burns_for_lands_of_the_name_it_exiled()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        Play(game, "Invader Parasite", "{3}{R}{R}");
        Assert.Equal(Zone.Exile, In(game, land));
        Arrives(game, Named("Forest"), P1);
        Arrives(game, Named("Plains"));
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Named("Plains"), P1);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Pain_Distributor_gives_Treasure_and_hurts_for_it()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Pain Distributor", "{2}{R}"), "Menace"));
        Spell(game, "Instant");
        Assert.Equal((0, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Spell(game, "Instant", P1);
        Spell(game, "Instant", P1);
        Assert.Equal(("", "Colorless Artifact Treasure", "20:20"), (Made(game), Made(game, P1), Lives(game)));
        Gives(game, Tokens(game, P1)[0].Id, P1);
        Assert.Equal("20:19", Lives(game));
        Dies(game, Put(game, Relic(), P0));
        Dies(game, Foe(game));
        var gone = Put(game, Relic(), P1);
        game.MoveToZone(gone, Zone.Exile);
        Settle(game);
        game.Discard(P1, Put(game, Relic(), P1, Zone.Hand));
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Dies(game, Put(game, Relic(), P1));
        Assert.Equal("20:18", Lives(game));
        Next(game, P0);
        Spell(game, "Instant");
        Assert.Equal("Colorless Artifact Treasure", Made(game));
    }

    [Fact]
    public void Cursed_Land_burns_the_controller_of_the_land_in_that_upkeep()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var aura = Play(game, "Cursed Land", "{2}{B}{B}");
        Assert.Equal(land, game.State.Object(aura).AttachedTo);
        Next(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        game.Emit(new ControlChanged(land, P0));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("19:19", Lives(game));
    }

    [Theory]
    [InlineData("Immolation Shaman", "{1}{R}", "Prodigal Sorcerer", 1, 1)]
    [InlineData("Immolation Shaman", "{1}{R}", "Jinxed Ring", 1, 1)]
    [InlineData("Immolation Shaman", "{1}{R}", "Wasteland", 1, 1)]
    [InlineData("Immolation Shaman", "{1}{R}", "Chandra, Novice Pyromancer", 0, 0)]
    [InlineData("Avalanche of Sector 7", "{2}{R}", "Prodigal Sorcerer", 0, 0)]
    [InlineData("Avalanche of Sector 7", "{2}{R}", "Jinxed Ring", 1, 1)]
    public void Abilities_opponents_activate_burn_them(string card, string cost, string source, int damage, int waiting)
    {
        var game = Start(second: new Do("Wasteland|Foe|P1"));
        Play(game, card, cost);
        Put(game, "Wasteland");
        Foe(game);
        var (mine, theirs) = (Put(game, source), Put(game, source, P1));
        Next(game, P1);
        Mana(game, 4, P1);
        game.Take(Abilities(game, theirs, P1)[0], P1);
        game.CheckStateAndTriggers();
        // Of Jinxed Ring's the sacrificed creature is another trigger, of P1's.
        while (game.State.Stack.Count > waiting) ResolveTop(game);
        var before = Life(game, P1);
        Assert.Equal(20 - damage - (source == "Jinxed Ring" ? 1 : 0), before);
        Settle(game);
        Next(game, P0);
        Mana(game);
        Mine(game);
        before = Life(game, P1);
        Assert.NotEmpty(Abilities(game, mine));
        game.Take(Abilities(game, mine)[0], P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal(before, Life(game, P1));
    }

    [Fact]
    public void Immolation_Shaman_ignores_mana_and_cycling_and_grows()
    {
        var game = Start();
        var it = Play(game, "Immolation Shaman", "{1}{R}");
        TapMana(game, Put(game, "Zhur-Taa Druid", P1), P1);
        Pay(game, Put(game, "Drannith Stinger", P1, Zone.Hand), "{1}", by: P1);
        Assert.Equal("19:20", Lives(game));
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal(("4/6", true), (PT(game, it), Has(game, it, "Menace")));
        Next(game, P1);
        Assert.Equal(("1/3", false), (PT(game, it), Has(game, it, "Menace")));
    }

    [Fact]
    public void Avalanche_of_Sector_7_is_as_strong_as_their_artifacts_are_many()
    {
        var game = Start();
        var it = Play(game, "Avalanche of Sector 7", "{2}{R}");
        Put(game, Relic(), P0);
        Assert.Equal(("0/3", true), (PT(game, it), Has(game, it, "Menace")));
        Put(game, Relic(), P1);
        Put(game, Kind("Artifact Creature"), P1);
        Put(game, Charm(), P1);
        Assert.Equal("2/3", PT(game, it));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal(2, Now(game, it).Power);
    }

    [Fact]
    public void Mondronen_Shaman_turns_after_a_silent_turn_and_back_after_two_spells()
    {
        var game = Start();
        var it = Play(game, "Mondronen Shaman // Tovolar's Magehunter", "{3}{R}");
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, it));
        Spell(game, "Instant", P1);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0);
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("5/5 Red Creature Werewolf", Looks(game, it));
        var spell = Spell(game, "Instant", P1, settle: false);
        ResolveTop(game);
        Assert.Equal(("20:18", Zone.Stack), (Lives(game), In(game, spell)));
        Settle(game);
        Spell(game, "Instant");
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, it));
        Spell(game, "Instant");
        Spell(game, "Instant");
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, it));
    }

    [Theory]
    [InlineData("Aether Sting", "{3}{R}", "Creature", "{1}", "20:19", "20:19")]
    [InlineData("Aether Sting", "{3}{R}", "Artifact", "{1}", "20:20", "20:20")]
    [InlineData("Scalding Viper // Steam Clean", "{1}{R}", "Sorcery", "{3}", "20:19", "20:19")]
    [InlineData("Scalding Viper // Steam Clean", "{1}{R}", "Creature", "{4}", "20:20", "20:20")]
    [InlineData("Ishi-Ishi, Akki Crackshot", "{1}{R}", "Creature - Spirit", "{1}", "20:18", "20:18")]
    [InlineData("Ishi-Ishi, Akki Crackshot", "{1}{R}", "Instant - Arcane", "{1}", "20:18", "20:18")]
    [InlineData("Ishi-Ishi, Akki Crackshot", "{1}{R}", "Creature - Bear", "{1}", "20:20", "20:20")]
    [InlineData("Spellshock", "{2}{R}", "Creature", "{4}", "20:18", "18:18")]
    [InlineData("Ruric Thar, the Unbowed", "{4}{R}{G}", "Artifact", "{1}", "20:14", "14:14")]
    [InlineData("Ruric Thar, the Unbowed", "{4}{R}{G}", "Artifact Creature", "{1}", "20:20", "20:20")]
    [InlineData("Eidolon of the Great Revel", "{R}{R}", "Creature", "{3}", "20:18", "18:18")]
    [InlineData("Eidolon of the Great Revel", "{R}{R}", "Sorcery", "{4}", "20:20", "20:20")]
    public void Spells_burn_the_player_who_casts_them(string card, string cost, string spell, string mana, string theirs, string ours)
    {
        var game = Start();
        if (card.Contains("//"))
            As(game, Put(game, card, P0, Zone.Hand), cost);
        else
            Play(game, card, cost);
        Assert.Equal("20:20", Lives(game));
        Next(game, P1);
        var cast = Spell(game, spell, P1, mana, settle: false);
        if (theirs != "20:20") ResolveTop(game);
        Assert.Equal((theirs, Zone.Stack), (Lives(game), In(game, cast)));
        Settle(game);
        Next(game, P0);
        Spell(game, spell, cost: mana);
        Assert.Equal(ours, Lives(game));
    }

    [Fact]
    public void Eidolon_of_the_Great_Revel_counts_the_X_chosen()
    {
        var game = Start(new Do("P1"));
        Put(game, "Eidolon of the Great Revel");
        As(game, Put(game, "Fireball", P0, Zone.Hand), "{2}{R}");
        Assert.Equal("18:18", Lives(game));
        As(game, Put(game, "Fireball", P0, Zone.Hand), "{3}{R}");
        Assert.Equal("18:15", Lives(game));
    }

    [Fact]
    public void Steam_Clean_returns_a_permanent_and_the_Viper_comes_from_exile()
    {
        var game = Start(new Do("Relic"));
        var relic = Put(game, Relic(), P1);
        var it = Put(game, "Scalding Viper // Steam Clean", P0, Zone.Hand);
        Pool(game, "{1}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("Hand,Exile", Zones(game, relic, it));
        Pool(game, "{1}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "2/1"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Ruric_Thar_must_attack()
    {
        var game = Start();
        var it = Play(game, "Ruric Thar, the Unbowed", "{4}{R}{G}");
        Assert.Equal((true, true), (Has(game, it, "Reach"), Has(game, it, "Vigilance")));
        Fight(game, []);
        Assert.Equal(("20:14", false), (Lives(game), Tapped(game, it)));
    }

    [Fact]
    public void Ash_Zealot_burns_who_casts_from_a_graveyard()
    {
        var game = Start();
        var it = Play(game, "Ash Zealot", "{R}{R}");
        Assert.Equal((true, true), (Has(game, it, "FirstStrike"), Has(game, it, "Haste")));
        As(game, Put(game, "Think Twice", P1, Zone.Hand), "{1}{U}", by: P1);
        Assert.Equal("20:20", Lives(game));
        As(game, game.Find("Think Twice", Zone.Graveyard).Id, "{2}{U}", -2, P1);
        Assert.Equal("20:17", Lives(game));
        As(game, Put(game, "Think Twice", P0, Zone.Graveyard), "{2}{U}", -2);
        Assert.Equal("17:17", Lives(game));
    }

    // ---- Damage to creatures and players, that much damage ----

    [Fact]
    public void Wildfire_Cerberus_burns_them_once_as_it_becomes_monstrous()
    {
        var game = Start();
        var it = Play(game, "Wildfire Cerberus", "{4}{R}");
        var (mine, foe) = (Mine(game, "2/5"), Foe(game, "2/5"));
        Pay(game, it, "{5}{R}{R}");
        Assert.Equal(("5/4", "0,0,2", "20:18"), (PT(game, it), Hurt(game, it, mine, foe), Lives(game)));
        Pay(game, it, "{5}{R}{R}");
        Assert.Equal(("5/4", "0,0,2", "20:18"), (PT(game, it), Hurt(game, it, mine, foe), Lives(game)));
    }

    [Fact]
    public void Magma_Phoenix_burns_everything_as_it_dies_and_comes_back_to_hand()
    {
        var game = Start();
        var it = Play(game, "Magma Phoenix", "{3}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        var (mine, foe) = (Mine(game, "2/5"), Foe(game, "2/5"));
        Dies(game, it);
        Assert.Equal(("3,3", "17:17"), (Hurt(game, mine, foe), Lives(game)));
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Magma_Giant_burns_every_creature_and_player()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, "2/5"), Foe(game, "2/5"));
        var it = Play(game, "Magma Giant", "{5}{R}{R}");
        Assert.Equal(("2,2,2", "18:18"), (Hurt(game, it, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData(-1, "{2}{G}{G}{G}{G}", Zone.Battlefield)]
    [InlineData(Evoke, "{2}{G}{G}", Zone.Graveyard)]
    public void Cloudthresher_burns_what_flies_and_every_player(int way, string mana, Zone after)
    {
        var game = Start();
        ObjectId[] bodies = [Mine(game, "2/5"), Foe(game, "2/5"), Mine(game, "2/5 Bird {1} Flying"), Foe(game, "2/5 Bird {1} Flying")];
        Next(game, P1);
        var it = As(game, Put(game, "Cloudthresher", P0, Zone.Hand), mana, way);
        Assert.Equal(("0,0,2,2", "18:18", after), (Hurt(game, bodies), Lives(game), In(game, it)));
        if (way == -1) Assert.Equal((true, 0), (Has(game, it, "Reach"), Damage(game, it)));
    }

    [Theory]
    [InlineData("Foe", 0, 2, 5)]
    [InlineData("Foe", 1, 4, 5)]
    [InlineData("Walker", 1, 0, 1)]
    [InlineData("Mine|Foe", 0, 2, 5)]
    public void Surgehacker_Mech_hits_for_twice_your_vehicles(string at, int others, int damage, int loyalty)
    {
        var game = Start(new Do(at));
        var (mine, foe, walker) = (Mine(game, "4/9"), Foe(game, "2/9"), Put(game, Walker(), P1));
        for (var i = 0; i < others; i++) Put(game, Kind("Artifact - Vehicle"), P0);
        Put(game, Kind("Artifact - Vehicle"), P1);
        var it = Play(game, "Surgehacker Mech", "{4}");
        Assert.Equal(($"0,{damage}", loyalty, true), (Hurt(game, mine, foe), Counters(game, walker, "loyalty"), Has(game, it, "Menace")));
        Pay(game, it, text: "crew");
        Assert.Equal((true, "5/5 Colorless Artifact Creature Vehicle"), (Tapped(game, mine), Looks(game, it)));
    }

    [Theory]
    [InlineData("P1", 0, 20, 5)]
    [InlineData("P1", 2, 16, 5)]
    [InlineData("Walker", 2, 20, 1)]
    public void Deathforge_Shaman_hits_for_twice_its_kicks(string at, int kicks, int life, int loyalty)
    {
        var game = Start(new Do(at));
        var walker = Put(game, Walker(), P1);
        var it = As(game, Put(game, "Deathforge Shaman", P0, Zone.Hand), "{4}{R}" + string.Concat(Enumerable.Repeat("{R}", kicks)));
        Assert.Equal(("4/3", $"20:{life}", loyalty), (PT(game, it), Lives(game), Counters(game, walker, "loyalty")));
    }

    [Fact]
    public void Kusari_Gama_cuts_the_creatures_beside_the_blocker()
    {
        var game = Start();
        var gama = Play(game, "Kusari-Gama", "{3}");
        var (mine, other, one, two, air) = (Mine(game, "2/9"), Mine(game, "2/9", "Other"), Foe(game, "0/9", "One"), Foe(game, "0/9", "Two"), Foe(game, "0/9", "Three"));
        Equip(game, gama, "{3}", mine);
        Fight(game, [mine]);
        Assert.Equal(("0,0,0,0,0", "20:18"), (Hurt(game, mine, other, one, two, air), Lives(game)));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Pay(game, mine, "{2}");
        Assert.Equal("3/9", PT(game, mine));
        Fight(game, [mine], (one, mine));
        Assert.Equal("0,0,3,3,3", Hurt(game, mine, other, one, two, air));
        Next(game, P1);
        game.Emit(new Untapped(mine));
        Assert.Equal("2/9", PT(game, mine));
        Fight(game, [one], (mine, one));
        Assert.Equal("0,0,2,0,0", Hurt(game, mine, other, one, two, air));
    }

    [Fact]
    public void Balefire_Dragon_burns_the_creatures_of_the_player_it_hits()
    {
        var game = Start();
        var it = Play(game, "Balefire Dragon", "{5}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        var (mine, big, small) = (Mine(game, "1/9"), Foe(game, "1/9"), Foe(game, "1/6"));
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal("0,0,0", Hurt(game, mine, big, small));
        Fight(game, [it]);
        Assert.Equal(("0,6,Graveyard", "20:11"), (Hurt(game, mine, big, small), Lives(game)));
    }

    [Fact]
    public void Blazing_Sunsteel_passes_on_the_damage_its_bearer_takes()
    {
        var game = Start(new Do("P1|Mine"));
        var steel = Play(game, "Blazing Sunsteel", "{1}{R}");
        var (mine, foe) = (Mine(game, "2/9"), Foe(game, "3/9"));
        Hit(game, foe, mine, 1);
        Assert.Equal("20:20", Lives(game));
        Equip(game, steel, "{4}", mine);
        Assert.Equal("3/9", PT(game, mine));
        Hit(game, foe, mine, 4);
        Assert.Equal("20:16", Lives(game));
        Next(game, P1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal(("20:13", "3,3"), (Lives(game), Hurt(game, mine, foe)));
    }

    [Theory]
    [InlineData("P1", 17, 5)]
    [InlineData("Walker", 20, 2)]
    public void Wall_of_Souls_passes_on_combat_damage(string at, int life, int loyalty)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Wall of Souls", "{1}{B}");
        var (foe, walker) = (Foe(game, "3/9"), Put(game, Walker(), P1));
        Assert.True(Has(game, it, "Defender"));
        Hit(game, foe, it, 1);
        Assert.Equal("20:20", Lives(game));
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(($"20:{life}", loyalty, 3), (Lives(game), Counters(game, walker, "loyalty"), Damage(game, it)));
    }

    [Fact]
    public void Ill_Tempered_Loner_answers_for_itself_and_the_Avenger_for_all_of_yours()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Ill-Tempered Loner // Howlpack Avenger", "{2}{R}{R}");
        var (mine, foe, walker) = (Mine(game, "2/9"), Foe(game, "2/9"), Put(game, Walker(), P0));
        Hit(game, foe, mine, 2);
        Assert.Equal(("20:20", "Day"), (Lives(game), game.State.DayNight));
        Hit(game, foe, it, 2);
        Assert.Equal("20:18", Lives(game));
        Pay(game, it, "{1}{R}");
        Assert.Equal("5/3", PT(game, it));
        Next(game, P0);
        DayOrNight(game, 0);
        Assert.Equal(("Night", "4/4 Red Creature Werewolf"), (game.State.DayNight, Looks(game, it)));
        Hit(game, foe, mine, 2);
        Hit(game, foe, walker, 1);
        Hit(game, foe, it, 1);
        Assert.Equal("20:14", Lives(game));
        Hit(game, mine, foe, 1);
        Assert.Equal("20:14", Lives(game));
        Pay(game, it, "{1}{R}");
        Assert.Equal("6/4", PT(game, it));
        Next(game, P1);
        DayOrNight(game, 2);
        Assert.Equal(("Day", "3/3"), (game.State.DayNight, PT(game, it)));
    }

    [Fact]
    public void Spider_Man_New_Champion_throws_as_much_as_you_discard_at_once()
    {
        var game = Start(new Do("P1"));
        Assert.True(Has(game, Play(game, "Spider-Man, New Champion", "{2}{R}"), "Reach"));
        game.Discard(P1, Put(game, Bear, P1, Zone.Hand));
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Cast(game, "Faithless Looting", settle: false);
        ResolveTop(game);
        Assert.Equal(("20:19", 1), (Lives(game), game.State.Stack.Count));
        ResolveTop(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData("B", "22:14")]
    [InlineData("A", "20:18")]
    public void Saskia_has_your_creatures_hurt_the_chosen_player_too(string chosen, string after)
    {
        var game = Start(new Do(says: chosen));
        var it = Play(game, "Saskia the Unyielding", "{B}{R}{G}{W}");
        Assert.Equal((true, true), (Has(game, it, "Vigilance"), Has(game, it, "Haste")));
        var (mine, foe) = (Mine(game, "2/2 Bear {1}{G} Lifelink"), Foe(game));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal("21:19", Lives(game));
        game.Emit(new LifeChanged(P0, -1, "test"));
        game.Emit(new LifeChanged(P1, 1, "test"));
        Fight(game, [mine]);
        Assert.Equal(chosen == "B" ? "24:16" : "22:18", Lives(game));
        Assert.Equal(after, chosen == "B" ? $"{Life(game) - 2}:{Life(game, P1) - 2}" : $"{Life(game) - 2}:{Life(game, P1)}");
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(chosen == "B" ? "22:16" : "20:18", Lives(game));
    }

    [Fact]
    public void Greatbow_Doyen_has_archers_wound_the_controller_too()
    {
        var game = Start();
        var it = Play(game, "Greatbow Doyen", "{4}{G}");
        var (archer, other, foe, theirs) = (Mine(game, "1/1 Archer {G} Lifelink"), Mine(game), Foe(game, "0/9"), Foe(game, "1/1 Archer"));
        Assert.Equal(("2/4", "2/2", "2/2", "1/1"), (PT(game, it), PT(game, archer), PT(game, other), PT(game, theirs)));
        Hit(game, other, foe, 2);
        Hit(game, theirs, it, 1);
        Assert.Equal("20:20", Lives(game));
        Hit(game, archer, foe, 2);
        Assert.Equal("24:18", Lives(game));
        Hit(game, archer, P1, 1);
        Assert.Equal("25:17", Lives(game));
        Fight(game, [it], (foe, it));
        Assert.Equal("25:15", Lives(game));
    }

    [Theory]
    [InlineData("Spiteful Shadows", "{1}{B}", "", "20:17")]
    [InlineData("Spiteful Shadows", "{1}{B}", " Lifelink", "20:20")]
    [InlineData("Binding Agony", "{1}{B}", " Lifelink", "20:17")]
    public void Auras_pass_on_damage_to_the_controller(string card, string cost, string keyword, string after)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, "2/9 Bear {1}{G}" + keyword), Foe(game, "2/9", "Other"));
        var aura = Play(game, card, cost);
        Assert.Equal(foe, game.State.Object(aura).AttachedTo);
        var mine = Mine(game);
        Hit(game, mine, other, 3);
        Assert.Equal("20:20", Lives(game));
        Hit(game, mine, foe, 3);
        Assert.Equal(after, Lives(game));
    }

    [Fact]
    public void Repercussion_passes_on_damage_to_each_creatures_controller()
    {
        var game = Start();
        Play(game, "Repercussion", "{1}{R}{R}");
        var (mine, foe) = (Mine(game, "3/9"), Foe(game, "2/9"));
        Fight(game, [mine], (foe, mine));
        Assert.Equal("18:17", Lives(game));
        Hit(game, mine, P1, 1);
        Assert.Equal("18:16", Lives(game));
    }

    [Fact]
    public void Backfire_returns_the_damage_dealt_to_you()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game, "3/3"), Foe(game, "3/3", "Other"), Mine(game, "1/9"));
        var aura = Play(game, "Backfire", "{U}");
        Assert.Equal(foe, game.State.Object(aura).AttachedTo);
        Hit(game, other, P0, 1);
        Hit(game, foe, mine, 1);
        Assert.Equal("19:20", Lives(game));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal("16:17", Lives(game));
    }

    [Fact]
    public void Ingenious_Artillerist_counts_the_artifacts_that_enter_together()
    {
        var game = Start();
        Play(game, "Ingenious Artillerist", "{2}{R}");
        Arrives(game, Relic(), P1);
        Arrives(game, Charm());
        Assert.Equal("20:20", Lives(game));
        Arrives(game, Relic());
        Assert.Equal("20:19", Lives(game));
        Cast(game, "Servo Exhibition", settle: false);
        ResolveTop(game);
        Assert.Equal((1, 2), (game.State.Stack.Count, Tokens(game).Count));
        ResolveTop(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Coalhauler_Swine_passes_on_damage_to_everybody()
    {
        var game = Start();
        var it = Play(game, "Coalhauler Swine", "{4}{R}{R}");
        var foe = Foe(game, "3/3");
        Hit(game, foe, foe, 1);
        Assert.Equal("20:20", Lives(game));
        Hit(game, foe, it, 3);
        Assert.Equal("17:17", Lives(game));
    }

    [Fact]
    public void Super_State_makes_a_creature_of_yours_nine_strong()
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Foe(game);
        var mine = Mine(game);
        var aura = Play(game, "Super State", "{7}");
        Assert.Equal(mine, game.State.Object(aura).AttachedTo);
        Assert.Equal(("9/9", "2/2"), (PT(game, mine), PT(game, foe)));
        Assert.All(new[] { "Flying", "FirstStrike", "Trample", "Haste" }, x => Assert.True(Has(game, mine, x)));
        // There is no other opponent with two players.
        Fight(game, [mine]);
        Assert.Equal("20:11", Lives(game));
    }

    [Fact]
    public void Casey_Jones_strengthens_an_attacker_and_hits_for_the_counters_you_put()
    {
        var game = Start(new Do("Idle|Mine|P1|Casey Jones, Back Alley Brute"), new Do("Mine"));
        var it = Play(game, "Casey Jones, Back Alley Brute", "{3}{R}");
        Assert.True(Has(game, it, "Menace"));
        var (mine, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        Combat(game, Step.BeginCombat, [it, mine]);
        Combat(game, Step.DeclareAttackers, [it, mine]);
        Assert.Equal(("3/3", "2/2", "20:19"), (PT(game, mine), PT(game, idle), Lives(game)));
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(("4/4", "20:19"), (PT(game, mine), Lives(game)));
        Dies(game, foe);
        Cast(game, "Hunger of the Howlpack");
        Assert.Equal(("5/5", "20:16"), (PT(game, idle), Lives(game)));
    }

    [Fact]
    public void Shalai_and_Hallar_hit_for_counters_whoever_puts_them()
    {
        var game = Start(new Do("Foe|P1"), new Do("Mine"));
        var it = Play(game, "Shalai and Hallar", "{1}{R}{G}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(("3/3", "20:19"), (PT(game, mine), Lives(game)));
        Cast(game, "Battlegrowth");
        Assert.Equal(("3/3", "20:19"), (PT(game, foe), Lives(game)));
        Count(game, mine, "+1/+1", 3);
        Assert.Equal("20:16", Lives(game));
        Count(game, mine, "-1/-1", 1);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Brash_Taunter_passes_on_damage_and_picks_fights()
    {
        var game = Start(new Do("Brash Taunter|Foe"));
        var it = Play(game, "Brash Taunter", "{4}{R}");
        var foe = Foe(game, "5/5");
        Assert.True(Has(game, it, "Indestructible"));
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(("5,1", "20:15"), (Hurt(game, it, foe), Lives(game)));
    }

    [Fact]
    public void Truefire_Captain_mentors_and_passes_on_damage()
    {
        var game = Start(new Do("P0|Equal|Mine"));
        var it = Play(game, "Truefire Captain", "{R}{R}{W}{W}");
        var (mine, equal, foe) = (Mine(game, "3/3"), Mine(game, "4/4", "Equal"), Foe(game, "2/2"));
        Combat(game, Step.BeginCombat, [it, mine, equal]);
        Combat(game, Step.DeclareAttackers, [it, mine, equal]);
        Assert.Equal(("4/4", "4/4"), (PT(game, mine), PT(game, equal)));
        Hit(game, foe, it, 2);
        Assert.Equal("18:20", Lives(game));
    }

    [Fact]
    public void Guilty_Conscience_hurts_the_creature_for_all_damage_it_deals()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, "3/9 Bear {1}{G} Lifelink"), Mine(game, "1/9"));
        Play(game, "Guilty Conscience", "{W}");
        Hit(game, foe, mine, 1);
        Assert.Equal(("1", "20:21"), (Hurt(game, foe), Lives(game)));
        Hit(game, mine, foe, 1);
        Assert.Equal("2", Hurt(game, foe));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("3", "17:24"), (Hurt(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("P1", "{3}{R}", "20:17", 0)]
    [InlineData("Foe", "{2}{R}", "20:20", 2)]
    [InlineData("P1", "{R}", "20:20", 0)]
    public void Ajanis_Anguish_hits_for_X_and_gives_trample(string at, string mana, string lives, int damage)
    {
        var game = Start(new Do(at));
        var (mine, foe) = (Mine(game), Foe(game, "2/9"));
        As(game, Put(game, "Ajani's Anguish", P0, Zone.Hand), mana);
        Assert.Equal((lives, damage, true, false), (Lives(game), Damage(game, foe), Has(game, mine, "Trample"), Has(game, foe, "Trample")));
    }

    // ---- At the beginning of the next end step ----

    static void EndStep(Game game) => Begin(game, Step.End, game.State.ActivePlayer);

    static void Moves(Game game, ObjectId id, Zone to)
    {
        game.MoveToZone(id, to);
        Settle(game);
    }

    static ObjectId Stolen(Game game, string what = "2/2")
    {
        var id = Foe(game, what, "Stolen");
        game.Emit(new ControlChanged(id, P0));
        return id;
    }

    [Fact]
    public void Liesa_returns_your_dead_at_the_next_end_step_and_exiles_theirs()
    {
        var game = Start();
        var it = Play(game, "Liesa, Forgotten Archangel", "{2}{W}{W}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        var (mine, gone, stolen, foe) = (Mine(game), Mine(game), Stolen(game), Foe(game));
        foreach (var body in new[] { mine, gone, stolen, foe, Put(game, Token(Bear), P0) }) Dies(game, body);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Exile", Zones(game, mine, gone, stolen, foe));
        Moves(game, gone, Zone.Exile);
        EndStep(game);
        Assert.Equal(("Hand,Exile,Hand", 1, 1), (Zones(game, mine, gone, stolen), Hand(game), Hand(game, P1)));
        Dies(game, it);
        EndStep(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Resurrection_Orb_brings_back_its_bearer_to_the_owner()
    {
        var game = Start();
        var orb = Play(game, "Resurrection Orb", "{2}");
        var (stolen, mine) = (Stolen(game), Mine(game));
        Equip(game, orb, "{4}", stolen);
        Assert.True(Has(game, stolen, "Lifelink"));
        Dies(game, mine);
        Dies(game, stolen);
        Dies(game, orb);
        Assert.Equal(Zone.Graveyard, In(game, stolen));
        EndStep(game);
        Assert.Equal(("Battlefield,Graveyard", P1), (Zones(game, stolen, mine), Whose(game, stolen)));
    }

    [Fact]
    public void Marchesa_brings_back_creatures_that_had_counters()
    {
        var game = Start();
        var it = Play(game, "Marchesa, the Black Rose", "{1}{U}{B}{R}");
        var (plain, grown, stolen, foe) = (Mine(game), Mine(game), Stolen(game), Foe(game));
        foreach (var body in new[] { grown, stolen, foe, it }) Count(game, body, "+1/+1", 1);
        foreach (var body in new[] { plain, grown, stolen, foe, it }) Dies(game, body);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, plain, grown, stolen, foe, it));
        EndStep(game);
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Graveyard,Battlefield", P0, 0), (Zones(game, plain, grown, stolen, foe, it), Whose(game, stolen), Counters(game, grown)));
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(21, 0)]
    public void Marchesa_gives_dethrone(int myLife, int counters)
    {
        var game = Start();
        var (it, mine) = (Play(game, "Marchesa, the Black Rose", "{1}{U}{B}{R}"), Mine(game));
        game.Emit(new LifeChanged(P0, myLife - 20, "test"));
        Fight(game, [it, mine]);
        Assert.Equal((counters, counters), (Counters(game, it), Counters(game, mine)));
    }

    [Fact]
    public void Avacyn_Angel_of_Horror_brings_back_herself_and_your_dead()
    {
        var game = Start();
        var it = Play(game, "Avacyn, Angel of Horror", "{5}{B}{B}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
        var (mine, stolen, foe, relic, moved) = (Mine(game), Stolen(game), Foe(game), Put(game, Relic(), P0), Mine(game));
        foreach (var body in new[] { mine, stolen, foe, relic, moved, Put(game, Token(Bear), P0), it }) Dies(game, body);
        Moves(game, moved, Zone.Hand);
        EndStep(game);
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard,Hand,Battlefield", P0), (Zones(game, mine, stolen, foe, relic, moved, it), Whose(game, stolen)));
    }

    [Fact]
    public void Rienne_strengthens_and_returns_multicolored_creatures()
    {
        var game = Start();
        var it = Play(game, "Rienne, Angel of Rebirth", "{2}{R}{G}{W}");
        Assert.Equal(("5/4", true), (PT(game, it), Has(game, it, "Flying")));
        var (gold, green, stolen) = (Mine(game, "2/2 Elf {R}{G}"), Mine(game), Stolen(game, "2/2 Elf {U}{B}"));
        Assert.Equal(("3/2", "2/2", "3/2"), (PT(game, gold), PT(game, green), PT(game, stolen)));
        foreach (var body in new[] { gold, green, stolen, it }) Dies(game, body);
        EndStep(game);
        Assert.Equal(("Hand,Graveyard,Hand,Graveyard", 1, 1), (Zones(game, gold, green, stolen, it), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Loyal_Cathar_returns_as_the_Unhallowed_Cathar()
    {
        var game = Start();
        var it = Play(game, "Loyal Cathar // Unhallowed Cathar", "{W}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P1);
        EndStep(game);
        Assert.Equal(("2/1 Black Creature Soldier Zombie", P0), (Looks(game, it), Whose(game, it)));
        var foe = Foe(game);
        Begin(game, Step.Main2, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal("18:20", Lives(game));
        Dies(game, it);
        EndStep(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Rukh_Egg_hatches_at_the_next_end_step()
    {
        var game = Start();
        var it = Play(game, "Rukh Egg", "{3}{R}");
        Dies(game, it);
        Moves(game, it, Zone.Exile);
        Assert.Equal("", Made(game));
        EndStep(game);
        Assert.Equal("4/4 Red Creature Bird Flying", Made(game));
        Moves(game, Put(game, "Rukh Egg"), Zone.Exile);
        EndStep(game);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Bearer_of_the_Heavens_takes_everything_along()
    {
        var game = Start();
        var it = Play(game, "Bearer of the Heavens", "{7}{R}");
        ObjectId[] all = [Put(game, "Forest"), Foe(game), Put(game, Charm(), P1), Put(game, Walker(), P0), Foe(game, "2/2 Bear {1} Indestructible")];
        Dies(game, it);
        Assert.All(all, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        EndStep(game);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Brood_of_Cockroaches_returns_to_hand_for_a_life()
    {
        var game = Start();
        var it = Play(game, "Brood of Cockroaches", "{1}{B}");
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, "20:20"), (In(game, it), Lives(game)));
        EndStep(game);
        Assert.Equal((Zone.Hand, "19:20"), (In(game, it), Lives(game)));
        var other = Put(game, "Brood of Cockroaches");
        Dies(game, other);
        Moves(game, other, Zone.Exile);
        EndStep(game);
        Assert.Equal((Zone.Exile, "18:20"), (In(game, other), Lives(game)));
        var lent = Put(game, "Brood of Cockroaches", P1);
        game.Emit(new ControlChanged(lent, P0));
        Dies(game, lent);
        EndStep(game);
        Assert.Equal((Zone.Graveyard, "18:20"), (In(game, lent), Lives(game)));
    }

    [Fact]
    public void Brackwater_Elemental_goes_at_the_end_of_the_turn_it_fought_in()
    {
        var game = Start();
        var it = Play(game, "Brackwater Elemental", "{2}{U}");
        EndStep(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P0);
        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, "20:16"), (In(game, it), Lives(game)));
        EndStep(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P0);
        Pay(game, it, "{2}{U}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        EndStep(game);
        Assert.Equal(Zone.Exile, In(game, it));
        var blocker = Put(game, "Brackwater Elemental");
        var foe = Foe(game, "1/1");
        Next(game, P1);
        Fight(game, [foe], (blocker, foe));
        EndStep(game);
        Assert.Equal(Zone.Graveyard, In(game, blocker));
    }

    [Theory]
    [InlineData("Equipment", true, Zone.Hand)]
    [InlineData("Equipment", false, Zone.Graveyard)]
    [InlineData("Relic", true, Zone.Graveyard)]
    public void Tiana_may_return_your_auras_and_equipment(string what, bool yes, Zone after)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Tiana, Ship's Caretaker", "{3}{R}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "FirstStrike")));
        var thing = Put(game, what == "Relic" ? Relic() : Kind("Artifact - Equipment"), P0);
        var theirs = Put(game, Kind("Artifact - Equipment"), P1);
        Dies(game, thing);
        Dies(game, theirs);
        Assert.Equal(Zone.Graveyard, In(game, thing));
        EndStep(game);
        Assert.Equal((after, Zone.Graveyard), (In(game, thing), In(game, theirs)));
    }

    [Fact]
    public void Tiana_returns_an_aura_whose_creature_died()
    {
        var game = Start(new Do("Mine"));
        Put(game, "Tiana, Ship's Caretaker");
        var mine = Mine(game);
        var aura = Play(game, "Rancor", "{G}");
        Dies(game, mine);
        var pacifism = Put(game, "Pacifism");
        Settle(game);
        EndStep(game);
        Assert.Equal((Zone.Hand, Zone.Hand), (In(game, aura), In(game, pacifism)));
    }

    // ---- At the end of combat ----

    /// <summary>A combat up to its damage: what comes at its end hasn't yet.</summary>
    static void Battle(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, attackers, blocks);
    }

    static void EndOfCombat(Game game)
    {
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
    }

    [Fact]
    public void Aether_Membrane_returns_what_it_blocked_at_end_of_combat()
    {
        var game = Start();
        var it = Play(game, "Aether Membrane", "{1}{R}{R}");
        Assert.Equal((true, true), (Has(game, it, "Defender"), Has(game, it, "Reach")));
        var (air, other) = (Foe(game, "2/2 Bird {1} Flying"), Foe(game));
        Next(game, P1);
        Battle(game, [air, other], (it, air));
        Assert.Equal(("Battlefield", 2), (Zones(game, air), Damage(game, it)));
        EndOfCombat(game);
        Assert.Equal(("Hand,Battlefield,Battlefield", 1), (Zones(game, air, other, it), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Saprazzan Outrigger", "{3}{U}", true, true, Zone.Library)]
    [InlineData("Saprazzan Outrigger", "{3}{U}", false, true, Zone.Library)]
    [InlineData("Phantom Whelp", "{1}{U}", true, true, Zone.Hand)]
    [InlineData("Phantom Whelp", "{1}{U}", false, true, Zone.Hand)]
    [InlineData("Wall of Junk", "{2}", false, true, Zone.Hand)]
    [InlineData("Ceremonial Guard", "{2}{R}", true, true, Zone.Graveyard)]
    [InlineData("Ceremonial Guard", "{2}{R}", false, true, Zone.Graveyard)]
    [InlineData("Cinder Wall", "{R}", false, true, Zone.Graveyard)]
    [InlineData("Stoic Ephemera", "{2}{W}", false, true, Zone.Graveyard)]
    [InlineData("Phantom Whelp", "{1}{U}", true, false, Zone.Battlefield)]
    [InlineData("Ceremonial Guard", "{2}{R}", true, false, Zone.Battlefield)]
    [InlineData("Cinder Wall", "{R}", false, false, Zone.Battlefield)]
    [InlineData("Stoic Ephemera", "{2}{W}", false, false, Zone.Battlefield)]
    public void What_fought_leaves_at_end_of_combat(string card, string cost, bool attacks, bool fights, Zone after)
    {
        var game = Start();
        var it = Play(game, card, cost);
        var foe = Foe(game, "0/9");
        if (attacks)
            Battle(game, fights ? [it] : [Mine(game)]);
        else
        {
            Next(game, P1);
            Battle(game, [foe], fights ? [(it, foe)] : []);
        }
        Assert.Equal(Zone.Battlefield, In(game, it));
        EndOfCombat(game);
        Assert.Equal(after, In(game, it));
        if (after == Zone.Library) Assert.Equal(it, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("Wall of Junk", "Defender")]
    [InlineData("Cinder Wall", "Defender")]
    [InlineData("Stoic Ephemera", "Defender")]
    [InlineData("Stoic Ephemera", "Flying")]
    public void Walls_have_their_keywords(string card, string keyword) => Assert.True(Has(Start() is var game ? game : null, Enter(game, card), keyword));

    [Theory]
    [InlineData("Phantom Whelp")]
    [InlineData("Saprazzan Outrigger")]
    public void What_died_in_combat_does_not_return(string card)
    {
        var game = Start();
        var (it, foe) = (Put(game, card), Foe(game, "9/9"));
        Battle(game, [it], (foe, it));
        Assert.Equal(Zone.Graveyard, In(game, it));
        EndOfCombat(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ceremonial_Guard_is_destroyed_and_Stoic_Ephemera_sacrificed()
    {
        var game = Start();
        ObjectId[] them = [Put(game, "Ceremonial Guard"), Put(game, "Stoic Ephemera")];
        foreach (var it in them) Count(game, it, "indestructible", 1);
        var foes = new[] { Foe(game, "0/9"), Foe(game, "0/9") };
        Next(game, P1);
        Battle(game, foes, (them[0], foes[0]), (them[1], foes[1]));
        EndOfCombat(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, them));
    }

    [Fact]
    public void Contempt_returns_with_the_attacker()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var aura = Play(game, "Contempt", "{1}{U}");
        Next(game, P1);
        Battle(game, [foe]);
        Assert.Equal(("Battlefield,Battlefield", "18:20"), (Zones(game, foe, aura), Lives(game)));
        EndOfCombat(game);
        Assert.Equal(("Hand,Hand", 1, 1), (Zones(game, foe, aura), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Contempt_returns_though_the_attacker_died()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game, "9/9"));
        var aura = Play(game, "Contempt", "{1}{U}");
        Next(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        game.Emit(new Attached(aura, mine));
        Dies(game, foe);
        EndOfCombat(game);
        Assert.Equal("Graveyard,Hand,Battlefield", Zones(game, foe, aura, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sawtooth_Ogre_stings_at_end_of_combat(bool attacks)
    {
        var game = Start();
        var it = Play(game, "Sawtooth Ogre", "{2}{R}{R}");
        var (one, two, idle) = (Foe(game, "0/9"), Foe(game, "0/4"), Foe(game, "0/9"));
        if (attacks)
            Battle(game, [it], (one, it), (two, it));
        else
        {
            Next(game, P1);
            Battle(game, [one, two], (it, one));
        }
        var before = new[] { one, two }.Select(x => Damage(game, x)).ToArray();
        EndOfCombat(game);
        Assert.Equal((before[0] + 1, before[1] + (attacks ? 1 : 0), 0), (Damage(game, one), Damage(game, two), Damage(game, idle)));
    }

    [Theory]
    [InlineData("Cockatrice", "{3}{G}{G}", "0/9 Bear {1}{W} Flying", "0/9 Wall {1}{W} Flying")]
    [InlineData("Abomination", "{3}{B}{B}", "0/9 Bear {1}{W}", "0/9 Bear {1}{R}")]
    [InlineData("Abomination", "{3}{B}{B}", "0/9 Bear {1}{G}", "0/9 Bear {1}")]
    public void What_fights_it_is_destroyed_at_end_of_combat(string card, string cost, string dies, string lives)
    {
        foreach (var attacks in new[] { true, false })
        {
            var game = Start();
            var it = Play(game, card, cost);
            var (one, two) = (Foe(game, dies), Foe(game, lives));
            if (attacks)
                Battle(game, [it], (one, it), (two, it));
            else
            {
                Next(game, P1);
                Battle(game, [one, two], (it, one));
            }
            Assert.Equal("Battlefield,Battlefield", Zones(game, one, two));
            EndOfCombat(game);
            Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, it, one, two));
            if (attacks) continue;
            game.Emit(new Untapped(two));
            Next(game, P1);
            Fight(game, [two], (it, two));
            Assert.Equal(Zone.Battlefield, In(game, two));
        }
    }

    [Fact]
    public void Cockatrice_flies() => Assert.True(Has(Start() is var game ? game : null, Enter(game, "Cockatrice"), "Flying"));

    [Fact]
    public void Sosuke_has_Warriors_destroy_what_they_hurt_in_combat()
    {
        var game = Start();
        var it = Play(game, "Sosuke, Son of Seshiro", "{2}{G}{G}");
        var (snake, warrior, bear) = (Mine(game, "1/3 Snake"), Mine(game, "1/3 Warrior"), Mine(game, "1/3"));
        Assert.Equal(("3/4", "2/3", "1/3"), (PT(game, it), PT(game, snake), PT(game, warrior)));
        ObjectId[] foes = [Foe(game, "0/9"), Foe(game, "0/9"), Foe(game, "0/9"), Foe(game, "0/9")];
        Hit(game, warrior, foes[3], 1);
        Battle(game, [it, snake, warrior, bear], (foes[0], it), (foes[1], snake), (foes[2], warrior), (foes[3], bear));
        Assert.Equal("3,2,1,2", Hurt(game, foes));
        EndOfCombat(game);
        Assert.Equal("Graveyard,Battlefield,Graveyard,Battlefield", Zones(game, foes));
    }

    [Fact]
    public void Lowland_Basilisk_destroys_what_it_hurt_at_the_end_of_the_next_combat()
    {
        var game = Start();
        var it = Play(game, "Lowland Basilisk", "{2}{G}");
        var (foe, other, calm) = (Foe(game, "0/9"), Foe(game, "0/9"), Foe(game, "0/9"));
        Hit(game, it, other, 1);
        Battle(game, [it], (foe, it));
        Assert.Equal("1,1,0", Hurt(game, foe, other, calm));
        EndOfCombat(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, foe, other, calm));
    }

    [Theory]
    [InlineData("1/5", true, Zone.Graveyard)]
    [InlineData("1/5", false, Zone.Graveyard)]
    [InlineData("2/5", true, Zone.Battlefield)]
    [InlineData("2/5", false, Zone.Battlefield)]
    public void Arrogant_Bloodlord_is_destroyed_for_fighting_the_weak(string foes, bool attacks, Zone after)
    {
        var game = Start();
        var it = Play(game, "Arrogant Bloodlord", "{1}{B}{B}");
        var foe = Foe(game, foes);
        if (!attacks) Next(game, P1);
        Battle(game, [attacks ? it : foe], attacks ? (foe, it) : (it, foe));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal((Zone.Battlefield, 4), (In(game, it), Damage(game, foe)));
        EndOfCombat(game);
        Assert.Equal((after, Zone.Battlefield), (In(game, it), In(game, foe)));
    }

    [Fact]
    public void Tolarian_Entrancer_takes_the_blocker_at_end_of_combat()
    {
        var game = Start();
        var it = Play(game, "Tolarian Entrancer", "{1}{U}");
        var (foe, other) = (Foe(game, "3/3"), Foe(game));
        Battle(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, P1), (In(game, it), Whose(game, foe)));
        EndOfCombat(game);
        Assert.Equal((P0, P1), (Whose(game, foe), Whose(game, other)));
        Next(game, P1);
        Assert.Equal(P0, Whose(game, foe));
    }

    [Fact]
    public void Teferis_Veil_hides_your_attackers_until_you_untap()
    {
        var game = Start();
        Play(game, "Teferi's Veil", "{1}{U}");
        var (mine, idle, foe) = (Mine(game), Mine(game), Foe(game));
        Battle(game, [mine]);
        Assert.Equal((false, "20:18"), (game.State.Object(mine).PhasedOut, Lives(game)));
        EndOfCombat(game);
        Assert.Equal((true, false), (game.State.Object(mine).PhasedOut, game.State.Object(idle).PhasedOut));
        Turn(game, P1);
        Assert.True(game.State.Object(mine).PhasedOut);
        Fight(game, [foe]);
        Assert.Equal((false, true), (game.State.Object(foe).PhasedOut, game.State.Object(mine).PhasedOut));
        Turn(game, P0);
        Assert.Equal((false, false), (game.State.Object(mine).PhasedOut, Tapped(game, mine)));
    }

    [Theory]
    [InlineData("1/3 Bird {1} Flying", 1)]
    [InlineData("1/3", 0)]
    public void Frostweb_Spider_grows_after_blocking_a_flyer(string what, int counters)
    {
        var game = Start();
        var it = Play(game, "Frostweb Spider", "{2}{G}");
        Assert.Equal((true, true), (Has(game, it, "Reach"), Now(game, it).Supertypes.Contains("Snow")));
        var foe = Foe(game, what);
        Next(game, P1);
        Battle(game, [foe], (it, foe));
        Assert.Equal(0, Counters(game, it));
        EndOfCombat(game);
        Assert.Equal((counters, 0), (Counters(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Wicker_Warcrawler_shrinks_after_attacking_and_blocking()
    {
        var game = Start();
        var it = Play(game, "Wicker Warcrawler", "{5}");
        Battle(game, [it]);
        Assert.Equal(("6/6", "20:14"), (PT(game, it), Lives(game)));
        EndOfCombat(game);
        Assert.Equal(("5/5", 1), (PT(game, it), Counters(game, it, "-1/-1")));
        var foe = Foe(game, "0/9");
        Next(game, P1);
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("attacks", Zone.Graveyard)]
    [InlineData("blocks", Zone.Graveyard)]
    [InlineData("rests", Zone.Battlefield)]
    public void Cunning_lasts_to_the_cleanup_of_a_turn_of_fighting(string does, Zone after)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, "0/9"));
        var aura = Play(game, "Cunning", "{1}{U}");
        Assert.Equal("5/5", PT(game, mine));
        if (does != "attacks") Next(game, P1);
        Battle(game, [does == "attacks" ? mine : foe], does == "blocks" ? [(mine, foe)] : []);
        EndOfCombat(game);
        EndStep(game);
        Assert.Equal((Zone.Battlefield, "5/5"), (In(game, aura), PT(game, mine)));
        Combat(game, Step.Cleanup, []);
        Assert.Equal((after, after == Zone.Graveyard ? "2/2" : "5/5"), (In(game, aura), PT(game, mine)));
    }

    [Theory]
    [InlineData(true, false, Zone.Graveyard, "15:20")]
    [InlineData(false, false, Zone.Graveyard, "15:20")]
    [InlineData(true, true, Zone.Battlefield, "15:20")]
    public void Time_Elemental_is_sacrificed_and_hurts_you_after_fighting(bool attacks, bool taken, Zone after, string lives)
    {
        var game = Start();
        var it = Play(game, "Time Elemental", "{2}{U}");
        var foe = Foe(game, "0/9");
        if (!attacks) Next(game, P1);
        Battle(game, [attacks ? it : foe], attacks ? [] : [(it, foe)]);
        if (taken) game.Emit(new ControlChanged(it, P1));
        Assert.Equal((Zone.Battlefield, "20:20"), (In(game, it), Lives(game)));
        EndOfCombat(game);
        Assert.Equal((after, lives), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Time_Elemental_hurts_you_though_it_died_in_combat()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Time Elemental"), Foe(game));
        Battle(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, "20:20"), (In(game, it), Lives(game)));
        EndOfCombat(game);
        Assert.Equal("15:20", Lives(game));
    }

    [Fact]
    public void Time_Elemental_returns_a_permanent_without_an_aura()
    {
        var game = Start(new Do("Worn|Foe"));
        var it = Play(game, "Time Elemental", "{2}{U}");
        var (worn, foe) = (Foe(game, name: "Worn"), Foe(game));
        game.Emit(new Attached(Put(game, "Pacifism"), worn));
        Pay(game, it, "{2}{U}{U}{T}");
        Assert.Equal("Battlefield,Hand", Zones(game, worn, foe));
    }

    [Fact]
    public void Archangel_Avacyn_shields_yours_and_turns_at_the_next_upkeep()
    {
        var game = Start();
        var (mine, big, foe) = (Mine(game), Mine(game, "2/9"), Foe(game, "2/9"));
        Next(game, P1);
        var it = Play(game, "Archangel Avacyn // Avacyn, the Purifier", "{3}{W}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Assert.Equal((true, true, false), (Has(game, mine, "Indestructible"), Has(game, it, "Indestructible"), Has(game, foe, "Indestructible")));
        Dies(game, foe);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("4/4", false), (PT(game, it), Has(game, it, "Indestructible")));
        var late = Foe(game, "2/9");
        Dies(game, Mine(game, "2/2 Angel"));
        Dies(game, mine);
        Dies(game, Mine(game));
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("6/5 Red Legendary", true, "0,3,3", "20:17"), (PT(game, it) + " " + string.Join(" ", Now(game, it).Colors) + " " + string.Join(" ", Now(game, it).Supertypes), Has(game, it, "Flying"), Hurt(game, it, big, late), Lives(game)));
    }

    // ---- Destroy ----

    [Theory]
    [InlineData("A|B|C|D", false, 3)]
    [InlineData("A|B", false, 2)]
    [InlineData("None", true, 0)]
    public void Armaggon_destroys_up_to_three_creatures(string at, bool few, int destroyed)
    {
        var game = Start(new Do(at, few: few));
        ObjectId[] foes = [.. "ABCD".Select(x => Foe(game, name: $"{x}"))];
        Next(game, P1);
        if (destroyed == 0) foreach (var foe in foes) Moves(game, foe, Zone.Exile);
        Assert.Equal("9/6", PT(game, Play(game, "Armaggon, Future Shark", "{6}{B}{B}")));
        Assert.Equal(destroyed, foes.Count(x => In(game, x) == Zone.Graveyard));
    }

    [Theory]
    [InlineData("{3}{G}{G}{G}", "Two|One", "5/5", "Graveyard,Graveyard,Battlefield")]
    [InlineData("{2}{G}{G}{G}", "Five|One", "4/4", "Battlefield,Graveyard,Battlefield")]
    [InlineData("{G}{G}{G}", "Five|Two|One", "2/2", "Battlefield,Battlefield,Battlefield")]
    public void Rampaging_Yao_Guai_destroys_up_to_X_worth(string mana, string at, string size, string after)
    {
        var game = Start(new Do(at));
        ObjectId[] theirs = [Put(game, Relic("Two"), P1), Put(game, Charm("One", "{W}"), P1), Put(game, Relic("Five", "{5}"), P1)];
        var it = As(game, Put(game, "Rampaging Yao Guai", P0, Zone.Hand), mana);
        Assert.Equal((size, after, true, true), (PT(game, it), Zones(game, theirs), Has(game, it, "Vigilance"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Rampaging_Yao_Guai_keeps_to_the_total()
    {
        var game = Start(new Do("Two|Three|One"));
        ObjectId[] theirs = [Put(game, Relic("Two"), P1), Put(game, Charm("Three", "{2}{W}"), P1), Put(game, Relic("One", "{1}"), P1)];
        As(game, Put(game, "Rampaging Yao Guai", P0, Zone.Hand), "{3}{G}{G}{G}");
        var destroyed = theirs.Where(x => In(game, x) == Zone.Graveyard).Sum(x => game.State.Object(x).Card.ManaCost.ManaValue);
        Assert.InRange(destroyed, 1, 3);
    }

    [Theory]
    [InlineData("{4}{R}", 2)]
    [InlineData("{2}{R}", 0)]
    public void Rampaging_War_Mammoth_cycled_destroys_up_to_X_artifacts(string mana, int destroyed)
    {
        var game = Start();
        ObjectId[] theirs = [Put(game, Relic(), P1), Put(game, Relic(), P1), Put(game, Relic(), P1)];
        var it = Put(game, "Rampaging War Mammoth", P0, Zone.Hand);
        Pay(game, it, mana, x: true);
        Assert.Equal((Zone.Graveyard, 1, destroyed), (In(game, it), Hand(game), theirs.Count(x => In(game, x) == Zone.Graveyard)));
    }

    [Fact]
    public void Rampaging_War_Mammoth_is_cast() => Assert.True(Has(Start() is var game ? game : null, Play(game, "Rampaging War Mammoth", "{5}{R}{R}"), "Trample"));

    [Fact]
    public void Covert_Cutpurse_finishes_off_what_was_hurt_and_returns_as_a_ghost()
    {
        var game = Start(new Do("Mine|Whole|Foe"));
        var (mine, whole, foe) = (Mine(game, "2/5"), Foe(game, name: "Whole"), Foe(game, "2/5"));
        Hit(game, whole, mine, 1);
        Hit(game, mine, foe, 1);
        var it = Play(game, "Covert Cutpurse // Covetous Geist", "{2}{B}");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, mine, whole, foe));
        Dies(game, it);
        As(game, it, "{4}{B}", Disturb);
        Assert.Equal(("2/2 Black Creature Rogue Spirit", true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("Ultima Weapon", "{7}", "{7}", "9/9", "Mine|Relic|Foe", "Battlefield,Battlefield,Graveyard")]
    [InlineData("Argentum Armor", "{6}", "{6}", "8/8", "Relic|Foe", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Argentum Armor", "{6}", "{6}", "8/8", "Mine", "Graveyard,Battlefield,Battlefield")]
    public void Equipment_destroys_as_its_bearer_attacks(string card, string cost, string equip, string size, string at, string after)
    {
        var game = Start(new Do("Bearer|" + at));
        var it = Play(game, card, cost);
        var (bearer, mine, relic, foe) = (Mine(game, name: "Bearer"), Mine(game), Put(game, Relic(), P1), Foe(game));
        Equip(game, it, equip, bearer);
        Assert.Equal(size, PT(game, bearer));
        foreach (var agent in _agents.GetValue(game, _ => [])) Assert.NotNull(agent);
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, mine, relic, foe));
        Next(game, P0);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Aim(game, at);
        Combat(game, Step.BeginCombat, [bearer]);
        Combat(game, Step.DeclareAttackers, [bearer]);
        Assert.Equal(after, Zones(game, mine, relic, foe));
    }

    /// <summary>From now on player 0 answers with these wants.</summary>
    static void Aim(Game game, string wants)
    {
        var agents = _agents.GetValue(game, _ => []);
        agents[0] = new Do(wants);
        foreach (var field in typeof(Game).GetFields(Hidden).Where(x => typeof(IEnumerable<IDecisionMaker>).IsAssignableFrom(x.FieldType)))
            if (field.GetValue(game) is IDecisionMaker[] held) held[0] = agents[0];
    }

    [Theory]
    [InlineData("Ainok Survivalist", "{1}{G}", "{1}{G}", "3/2", "Mine Relic|Foe|Relic", "Relic")]
    [InlineData("Ainok Survivalist", "{1}{G}", "{1}{G}", "3/2", "Charm", "Charm")]
    [InlineData("Hidden Dragonslayer", "{1}{W}", "{2}{W}", "3/2", "Mine|Foe|Big", "Big")]
    [InlineData("Silumgar Assassin", "{1}{B}", "{2}{B}", "3/2", "Mine|Big|Foe", "Foe")]
    public void Turned_face_up_it_destroys(string card, string cost, string mana, string size, string at, string destroyed)
    {
        var game = Start(new Do(at));
        Mine(game, "4/4");
        Put(game, Relic("Mine Relic"), P0);
        ObjectId[] theirs = [Foe(game, "3/3"), Foe(game, "4/4", "Big"), Put(game, Relic(), P1), Put(game, Charm(), P1)];
        var open = Play(game, card, cost);
        Assert.All(theirs, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.Equal(("2/1", card == "Hidden Dragonslayer"), (PT(game, open), Has(game, open, "Lifelink")));
        var it = Unmask(game, card, mana);
        Assert.Equal((size, destroyed, 1, 1), (PT(game, it), string.Join(",", theirs.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name)), On(game, "Mine"), On(game, "Mine Relic")));
    }

    [Theory]
    [InlineData("2/2", "20:20")]
    [InlineData("3/3", "20:18")]
    public void Silumgar_Assassin_cannot_be_blocked_by_greater_power(string what, string lives)
    {
        var game = Start();
        var it = Play(game, "Silumgar Assassin", "{1}{B}");
        var foe = Foe(game, what);
        Fight(game, [it], (foe, it));
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Keepsake Gorgon", "{3}{B}{B}", "{5}{B}{B}", "3/6", "Deathtouch", "Mine|Gorgon|Foe", "Foe")]
    [InlineData("Arbor Colossus", "{2}{G}{G}{G}", "{3}{G}{G}{G}", "9/9", "Reach", "Mine|Foe|Flyer", "Flyer")]
    public void Becoming_monstrous_it_destroys(string card, string cost, string mana, string size, string keyword, string at, string destroyed)
    {
        var game = Start(new Do(at));
        Mine(game, "2/2 Bird {1} Flying");
        ObjectId[] theirs = [Foe(game), Foe(game, "2/2 Gorgon", "Gorgon"), Foe(game, "2/2 Bird {1} Flying", "Flyer")];
        var it = Play(game, card, cost);
        Assert.Equal((true, "Battlefield,Battlefield,Battlefield"), (Has(game, it, keyword), Zones(game, theirs)));
        Pay(game, it, mana);
        Pay(game, it, mana);
        Assert.Equal((size, destroyed, 1), (PT(game, it), string.Join(",", theirs.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name)), On(game, "Mine")));
    }

    [Theory]
    [InlineData("Mine|Plains|Five|Four", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Artifact", "Battlefield,Battlefield,Graveyard")]
    public void Thundering_Broodwagon_destroys_a_cheap_permanent_of_theirs(string at, string after)
    {
        var game = Start(new Do(at));
        var mine = Mine(game, "3/3");
        ObjectId[] theirs = [Foe(game, "2/2 Bear {5}", "Five"), Foe(game, "2/2 Bear {4}", "Four"), Put(game, Kind("Artifact"), P1)];
        var land = Put(game, "Plains", P1);
        var it = Play(game, "Thundering Broodwagon", "{2}{B}{B}{G}{G}");
        Assert.Equal((after, "Battlefield,Battlefield", true, true), (Zones(game, theirs), Zones(game, mine, land), Has(game, it, "Reach"), Has(game, it, "Menace")));
        Pay(game, it, text: "crew");
        Assert.Equal((true, "6/5"), (Now(game, it).Types.Contains("Creature"), PT(game, it)));
        Pay(game, Put(game, "Thundering Broodwagon", P0, Zone.Hand), "{2}");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{B}", "battlefield", true)]
    [InlineData("{B}", "hand", true)]
    [InlineData("{B}", "", false)]
    [InlineData("{2}{B}", "", true)]
    public void Mudbutton_Cursetosser_beholds_a_Goblin_or_costs_two_more(string mana, string goblin, bool castable)
    {
        var game = Start();
        if (goblin != "") Put(game, Body("Goblin", "1/1 Goblin {R}"), P0, goblin == "hand" ? Zone.Hand : Zone.Battlefield);
        var it = Put(game, "Mudbutton Cursetosser", P0, Zone.Hand);
        Assert.Equal(castable, For(game, it, mana));
        if (!castable) return;
        As(game, it, mana);
        var foe = Foe(game);
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(("18:20", "2/1"), (Lives(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Mine|Big|Foe", "Battlefield,Graveyard")]
    [InlineData("Big", "Battlefield,Graveyard")]
    public void Mudbutton_Cursetosser_takes_a_small_creature_along(string at, string after)
    {
        var game = Start(new Do(at));
        var it = Put(game, "Mudbutton Cursetosser");
        var (mine, big, foe) = (Mine(game), Foe(game, "3/1", "Big"), Foe(game, "2/5"));
        Dies(game, it);
        Assert.Equal((after, Zone.Battlefield), (Zones(game, big, foe), In(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elektra_destroys_a_creature_of_power_three_or_less(bool sneaks)
    {
        var game = Start(new Do("Mine|Big|Foe"));
        var (mine, big, foe) = (Mine(game, "1/1"), Foe(game, "4/1", "Big"), Foe(game, "3/5"));
        var it = Put(game, "Elektra, Daughter of the Hand", P0, Zone.Hand);
        if (sneaks)
        {
            Assert.False(For(game, it, "{1}{B}{B}", Sneak));
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [mine]);
            As(game, it, "{1}{B}{B}", Sneak);
            Combat(game, Step.CombatDamage, [mine]);
            Assert.Equal((Zone.Hand, "20:17", true), (In(game, mine), Lives(game), Tapped(game, it)));
        }
        else
            As(game, it, "{2}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", "3/3"), (Zones(game, big, foe), PT(game, it)));
    }

    [Theory]
    [InlineData("Foe", Zone.Graveyard)]
    [InlineData("Calm", Zone.Battlefield)]
    public void Red_Guardian_destroys_a_creature_that_dealt_damage_this_turn(string dealer, Zone after)
    {
        var game = Start(new Do("Mine|Calm|Foe"));
        var (mine, calm, foe) = (Mine(game, "2/9"), Foe(game, name: "Calm"), Foe(game));
        Hit(game, mine, P1, 1);
        Hit(game, foe, P0, 1);
        Next(game, P1);
        if (dealer == "Foe") Fight(game, [foe]);
        var it = Play(game, "Red Guardian, Super-Soldier", "{2}{W}");
        Assert.Equal(("2/2", after, "Battlefield,Battlefield"), (PT(game, it), In(game, foe), Zones(game, mine, calm)));
    }

    [Fact]
    public void Tetzimoc_marks_prey_from_the_hand_and_devours_theirs()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, calm) = (Mine(game), Foe(game), Foe(game, name: "Calm"));
        var it = Put(game, "Tetzimoc, Primal Death", P0, Zone.Hand);
        Pay(game, it, "{B}");
        Aim(game, "Foe");
        Pay(game, it, "{B}");
        Assert.Equal((1, 1, Zone.Hand), (Counters(game, mine, "prey"), Counters(game, foe, "prey"), In(game, it)));
        Next(game, P1);
        Assert.False(Offered(game, it, "{B}"));
        Next(game, P0);
        As(game, it, "{4}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard,Battlefield", true), (Zones(game, mine, foe, calm), Has(game, it, "Deathtouch")));
    }

    [Theory]
    [InlineData(5, false, Zone.Battlefield)]
    [InlineData(6, false, Zone.Graveyard)]
    [InlineData(6, true, Zone.Graveyard)]
    public void Deus_of_Calamity_destroys_a_land_for_six_damage(int damage, bool combat, Zone after)
    {
        var game = Start(new Do("Forest|Relic|Plains"));
        var it = Play(game, "Deus of Calamity", "{R}{R}{G}{G}{G}");
        Assert.True(Has(game, it, "Trample"));
        var (ours, land, relic, foe) = (Put(game, "Forest"), Put(game, "Plains", P1), Put(game, Relic(), P1), Foe(game, "1/1"));
        if (combat)
            Fight(game, [it]);
        else
        {
            Hit(game, it, P1, 5, combat: false);
            Assert.Equal(Zone.Battlefield, In(game, land));
            Hit(game, it, P1, damage, combat: false);
        }
        Assert.Equal((after, "Battlefield,Battlefield,Battlefield"), (In(game, land), Zones(game, ours, relic, foe)));
        Hit(game, it, P0, 6, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, ours));
    }

    [Theory]
    [InlineData("Scion of Calamity", "{3}{G}{G}", "Mine Relic|Foe|Relic", "Graveyard,Battlefield", true)]
    [InlineData("Scion of Calamity", "{3}{G}{G}", "Charm", "Battlefield,Graveyard", true)]
    [InlineData("Soltari Visionary", "{1}{W}{W}", "Relic|Charm", "Battlefield,Graveyard", false)]
    public void Hurting_a_player_it_destroys_a_thing_of_theirs(string card, string cost, string at, string after, bool combatOnly)
    {
        var game = Start(new Do(at));
        var it = Play(game, card, cost);
        var (mine, relic, charm, foe) = (Put(game, Relic("Mine Relic"), P0), Put(game, Relic(), P1), Put(game, Charm(), P1), Foe(game));
        Hit(game, it, foe, 1);
        Assert.Equal("Battlefield,Battlefield", Zones(game, relic, charm));
        if (combatOnly)
            Hit(game, it, P1, 1, combat: false);
        Assert.Equal("Battlefield,Battlefield", Zones(game, relic, charm));
        if (combatOnly)
            Fight(game, [it]);
        else
            Hit(game, it, P1, 1, combat: false);
        Assert.Equal((after, Zone.Battlefield, 0), (Zones(game, relic, charm), In(game, mine), Tokens(game).Count));
    }

    [Theory]
    [InlineData("", "20:18")]
    [InlineData(" Shadow", "20:20")]
    public void Soltari_Visionary_is_blocked_by_shadow_alone(string keyword, string lives)
    {
        var game = Start();
        var (it, foe) = (Put(game, "Soltari Visionary"), Foe(game, "0/5 Bear {1}" + keyword));
        Fight(game, [it], (foe, it));
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Feline_Sovereign_leads_Cats_to_destroy_one_thing()
    {
        var game = Start(new Do("Mine Relic|Relic|Charm"));
        var it = Play(game, "Feline Sovereign", "{2}{G}");
        var (cat, bear, dog) = (Mine(game, "2/2 Cat", "Cat"), Mine(game), Foe(game, "2/2 Dog"));
        Assert.Equal(("2/3", "3/3", "2/2"), (PT(game, it), PT(game, cat), PT(game, bear)));
        ObjectId[] theirs = [Put(game, Relic(), P1), Put(game, Charm(), P1)];
        var mine = Put(game, Relic("Mine Relic"), P0);
        Fight(game, [it, cat, bear], (dog, cat));
        Assert.Equal(("Graveyard,Battlefield", Zone.Battlefield, "20:13"), (Zones(game, theirs), In(game, mine), Lives(game)));
        game.Emit(new Untapped(bear));
        Begin(game, Step.Main2);
        Fight(game, [bear]);
        Assert.Equal(Zone.Battlefield, In(game, theirs[1]));
    }

    [Theory]
    [InlineData("Scalelord Reckoner", true, "Graveyard")]
    [InlineData("Drake", true, "Graveyard")]
    [InlineData("Mine", true, "Battlefield")]
    [InlineData("Drake", false, "Battlefield")]
    public void Scalelord_Reckoner_destroys_a_thing_of_who_targets_your_Dragon(string at, bool theirs, string after)
    {
        var game = Start(new Do(theirs ? "Mine|Plains|Relic" : at), new Do(at));
        var it = Play(game, "Scalelord Reckoner", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        var (drake, mine, relic, land) = (Mine(game, "2/5 Dragon", "Drake"), Mine(game, "2/5"), Put(game, Relic(), P1), Put(game, "Plains", P1));
        Cast(game, "Shock", theirs ? P1 : P0);
        Assert.Equal((after, "Battlefield,Battlefield"), (Zones(game, relic), Zones(game, mine, land)));
        Assert.Equal(2, Damage(game, it) + Damage(game, drake) + Damage(game, mine));
    }

    [Fact]
    public void Throat_Slitter_comes_by_ninjutsu_and_kills_what_is_not_black()
    {
        var game = Start(new Do("Mine|Black|Foe"));
        var (mine, black, foe) = (Mine(game), Foe(game, "2/2 Bear {B}", "Black"), Foe(game));
        var it = Put(game, "Throat Slitter", P0, Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [mine]);
        Pay(game, it, "{2}{B}", "ninjutsu");
        Assert.Equal(("Hand,Battlefield", true), (Zones(game, mine, it), Tapped(game, it)));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal(("Battlefield,Graveyard", "20:18"), (Zones(game, black, foe), Lives(game)));
        Begin(game, Step.Main2);
        Play(game, "Throat Slitter", "{4}{B}");
    }

    [Fact]
    public void Novablast_Wurm_destroys_all_others_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Novablast Wurm", "{3}{G}{G}{W}{W}");
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic(), P1));
        Combat(game, Step.BeginCombat, [it]);
        Assert.Equal("Battlefield,Battlefield", Zones(game, mine, foe));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, it, mine, foe, relic));
    }

    [Fact]
    public void Hulk_Always_Angry_smashes_all_artifacts_and_must_attack()
    {
        var game = Start();
        ObjectId[] things = [Put(game, Relic(), P0), Put(game, Relic(), P1), Put(game, Charm(), P1), Foe(game)];
        var it = Play(game, "Hulk, Always Angry", "{5}{R}{R}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", true), (Zones(game, things), Has(game, it, "Trample")));
        Fight(game, []);
        Assert.Equal((true, "20:11"), (Tapped(game, it), Lives(game)));
    }

    [Fact]
    public void Absolver_Thrull_destroys_as_it_enters_and_as_the_haunted_creature_dies()
    {
        var game = Start(new Do("Relic|One|Foe"));
        ObjectId[] charms = [Put(game, Charm("One"), P1), Put(game, Charm("Two"), P1)];
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Absolver Thrull", "{3}{W}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, charms));
        Dies(game, it);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, it), In(game, charms[1])));
        Dies(game, other);
        Assert.Equal(Zone.Battlefield, In(game, charms[1]));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, charms[1]));
    }

    [Fact]
    public void Alpha_Deathclaw_destroys_as_it_enters_and_becomes_monstrous()
    {
        var game = Start(new Do("One|Plains"));
        ObjectId[] theirs = [Foe(game, name: "One"), Put(game, "Plains", P1), Foe(game)];
        var it = Play(game, "Alpha Deathclaw", "{4}{B}{G}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", true, true), (Zones(game, theirs), Has(game, it, "Menace"), Has(game, it, "Trample")));
        Pay(game, it, "{5}{B}{G}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "10/10"), (Zones(game, theirs), PT(game, it)));
        Pay(game, it, "{5}{B}{G}");
        Assert.Equal((Zone.Battlefield, "10/10"), (In(game, theirs[2]), PT(game, it)));
    }

    [Fact]
    public void Fire_Snake_destroys_a_land_as_it_dies()
    {
        var game = Start(new Do("Relic|Plains"));
        var (relic, land, other) = (Put(game, Relic(), P1), Put(game, "Plains", P1), Put(game, "Wasteland"));
        Taps(game, other);
        var it = Play(game, "Fire Snake", "{4}{R}");
        Assert.Equal(Zone.Battlefield, In(game, land));
        Dies(game, it);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, relic, land, other));
    }

    // ---- Siblings of what was mended ----

    [Theory]
    [InlineData("creature")]
    [InlineData("Sappers")]
    [InlineData("none")]
    public void Goblin_Sappers_destroy_the_one_of_two_that_is_still_there(string moved)
    {
        var game = Start(new Do("Mine"));
        var (it, mine) = (Put(game, "Goblin Sappers"), Mine(game));
        Pay(game, it, "{R}{R}{T}");
        if (moved != "none") Moves(game, moved == "creature" ? mine : it, Zone.Hand);
        Battle(game, []);
        EndOfCombat(game);
        Assert.Equal((moved == "creature" ? Zone.Hand : Zone.Graveyard, moved == "Sappers" ? Zone.Hand : Zone.Graveyard), (In(game, mine), In(game, it)));
    }

    [Fact]
    public void Hazezon_Tamar_gone_still_has_the_Sand_Warriors_come()
    {
        var game = Start();
        Put(game, "Forest");
        Put(game, "Forest");
        var it = Enter(game, "Hazezon Tamar");
        Moves(game, it, Zone.Hand);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(1, "4/4")]
    [InlineData(2, "4/4")]
    public void Aang_at_the_Crossroads_transforms_once(int left, string size)
    {
        var game = Start(new Do(yes: false));
        var it = Enter(game, "Aang, at the Crossroads // Aang, Destined Savior");
        for (var i = 0; i < left; i++) Dies(game, Mine(game));
        Assert.Equal("3/3", PT(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(size, PT(game, it));
        Dies(game, Mine(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("{U}{U}", 0)]
    [InlineData("{2}{U}{U}", 2)]
    public void Lost_in_the_Maze_taps_X_creatures(string mana, int tapped)
    {
        var game = Start();
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        As(game, Put(game, "Lost in the Maze", P0, Zone.Hand), mana);
        Assert.Equal((tapped, tapped), (foes.Count(x => Tapped(game, x)), foes.Sum(x => Counters(game, x, "stun"))));
    }

    [Theory]
    [InlineData("Three|Two|One", "Battlefield,Graveyard,Graveyard")]
    [InlineData("Two|Three|One", "Graveyard,Battlefield,Battlefield")]
    public void Orcus_returns_up_to_X_worth_of_creatures(string wants, string after)
    {
        var game = Start(new Do(wants, says: "return"));
        ObjectId[] dead = [Mine(game, "3/3 Bear {3}", "Three", Zone.Graveyard), Mine(game, "2/2 Bear {2}", "Two", Zone.Graveyard), Mine(game, "1/1 Bear {1}", "One", Zone.Graveyard)];
        As(game, Put(game, "Orcus, Prince of Undeath", P0, Zone.Hand), "{5}{B}{R}");
        Assert.Equal(after, Zones(game, dead));
    }
}
