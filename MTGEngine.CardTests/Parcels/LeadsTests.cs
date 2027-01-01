using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Cards that castcheck or abilitycheck could not cast or use on their boards, or that did nothing there, each played by hand.</summary>
public sealed class LeadsTests : CardPlay
{
    /// <summary>Whether a colorless artifact of that cost can be cast with nothing in the pool.</summary>
    static bool Affords(Game game, string cost) =>
        Castable(game, Put(game, Thing("Probe " + cost, cost, "Artifact"), P0, Zone.Hand), "");

    /// <summary>Names that card where any may be named, and answers as another does otherwise.</summary>
    sealed class Names(string name, IDecisionMaker by) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne { AnyName: not null } ? new DecisionResponse(Text: name) : by.Decide(state, decision);
    }

    /// <summary>A card of player 0's outside the game.</summary>
    static ObjectId Outside(Game game, string name)
    {
        var id = new ObjectId(GameState.OutsideIds + game.Log.Count);
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), P0, P0, Zone.Outside)));
        return id;
    }

    [Fact]
    public void Time_Lord_Regeneration_finds_the_next_Time_Lord_as_a_real_one_dies()
    {
        var game = Start();
        var doctor = Enter(game, "The Third Doctor");
        var next = Top(game, "The Sixth Doctor");
        var passed = Top(game, "Lightning Bolt");
        Cast(game, "Time Lord Regeneration");
        Dies(game, doctor);
        Assert.Equal("Battlefield,Library", Zones(game, next, passed));
    }

    [Theory]
    [InlineData("Alter Reality")]
    [InlineData("Sleight of Mind")]
    [InlineData("Glamerdye")]
    public void Alter_Reality_Sleight_of_Mind_and_Glamerdye_change_a_color_word(string name)
    {
        var game = Start(new Do("White Knight|P1", says: "red"));
        var knight = Put(game, "White Knight", P1);
        var terror = Put(game, "Terror", P0, Zone.Hand);
        Assert.False(CanCast(game, terror));
        // Protection from black becomes protection from red: Terror may now be aimed at it, Lightning Bolt no longer.
        Cast(game, name);
        Assert.True(CanCast(game, terror));
        Cast(game, "Lightning Bolt");
        Assert.Equal(Zone.Battlefield, In(game, knight));
        Assert.Equal(17, Life(game, P1));
        Cast(game, "Terror");
        Assert.Equal(Zone.Graveyard, In(game, knight));
    }

    [Theory]
    [InlineData(20, 15, 15, 20)]
    [InlineData(20, 14, 20, 14)]
    [InlineData(15, 20, 20, 15)]
    [InlineData(7, 7, 7, 7)]
    public void Psychic_Transfer_exchanges_life_totals_no_more_than_five_apart(int mine, int theirs, int after, int others)
    {
        var game = Start(new Do("P1"));
        game.Emit(new LifeChanged(P0, mine - 20, "test"));
        game.Emit(new LifeChanged(P1, theirs - 20, "test"));
        Cast(game, "Psychic Transfer");
        Assert.Equal((after, others), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Extrapolate_the_Impossible_gives_the_card_the_opponent_chooses_of_two_from_outside_the_game()
    {
        var game = Start(new Do("Shock|Terror"), new Do("Terror", says: "Terror"));
        var (shock, terror) = (Outside(game, "Shock"), Outside(game, "Terror"));
        Cast(game, "Extrapolate the Impossible");
        Assert.Equal(1, Hand(game));
        Assert.Equal("Outside,Hand", Zones(game, shock, terror));
    }

    [Fact]
    public void Wish_lets_one_card_from_outside_the_game_be_played_this_turn_for_its_cost()
    {
        var game = Start(new Do("P1"));
        var (shock, bolt) = (Outside(game, "Shock"), Outside(game, "Lightning Bolt"));
        Assert.False(CanCast(game, bolt));
        Cast(game, "Wish");
        Assert.Equal(0, Hand(game));
        Assert.True(CanCast(game, shock));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
        Pool(game, "{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        Assert.False(CanCast(game, shock));
    }

    [Fact]
    public void Wish_ends_with_the_turn()
    {
        var game = Start();
        var bolt = Outside(game, "Lightning Bolt");
        Cast(game, "Wish");
        Next(game, P1);
        Assert.False(CanCast(game, bolt));
    }

    [Fact]
    public void Empty_City_Ruse_takes_all_combats_of_the_opponent_s_next_turn_alone()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Cast(game, "Empty City Ruse");
        Next(game, P1);
        Fight(game, [bear]);
        Assert.Equal(20, Life(game));
        Next(game, P0);
        Next(game, P1);
        Fight(game, [bear]);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Rebound_turns_a_spell_that_targets_only_a_player_to_another_player()
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P0"));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Rebound");
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Rebound_finds_no_target_in_a_spell_aimed_at_a_creature_or_at_none()
    {
        var game = Start(null, new Do("Test Bear"));
        Put(game, Bear, P0);
        var rebound = Put(game, "Rebound", P0, Zone.Hand);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Opt", P1, settle: false);
        Assert.False(CanCast(game, rebound));
    }

    [Theory]
    [InlineData("remove", 1)]
    [InlineData("put", 3)]
    public void Clockspinning_removes_a_counter_or_puts_another_on_a_permanent(string does, int left)
    {
        var game = Start(new Do("Ornithopter", no: "buyback", says: does));
        var thing = Put(game, "Ornithopter");
        Count(game, thing, "charge", 2);
        Cast(game, "Clockspinning");
        Assert.Equal(left, Counters(game, thing, "charge"));
    }

    [Theory]
    [InlineData("remove", 2)]
    [InlineData("put", 4)]
    public void Clockspinning_turns_the_time_of_a_suspended_card(string does, int left)
    {
        var game = Start(new Do("Ancestral Vision", says: does));
        var card = Put(game, "Ancestral Vision", P0, Zone.Exile);
        Count(game, card, "time", 3);
        var spell = Cast(game, "Clockspinning");
        Assert.Equal(left, Counters(game, card, "time"));
        Assert.Equal(Zone.Hand, In(game, spell));
    }

    [Fact]
    public void Haakon_is_cast_from_the_graveyard_alone_and_lets_Knights_follow()
    {
        var game = Start();
        var held = Put(game, "Haakon, Stromgald Scourge", P0, Zone.Hand);
        var knight = Put(game, "White Knight", P0, Zone.Graveyard);
        var elf = Put(game, "Llanowar Elves", P0, Zone.Graveyard);
        Assert.False(CanCast(game, held));
        Assert.False(CanCast(game, knight));
        game.Emit(new PoolEmptied(P0));
        var haakon = Put(game, "Haakon, Stromgald Scourge", P0, Zone.Graveyard);
        Assert.True(CanCast(game, haakon));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == haakon), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, haakon));
        Assert.True(CanCast(game, knight));
        Assert.False(CanCast(game, elf));
        Dies(game, haakon);
        Assert.Equal(18, Life(game));
        Assert.False(CanCast(game, knight));
    }

    [Fact]
    public void Transcendent_Message_draws_X_with_creatures_paying_for_some_of_it()
    {
        var game = Start(new Do(number: 3));
        for (var i = 0; i < 2; i++)
            Put(game, Bear, P0);
        var card = Put(game, "Transcendent Message", P0, Zone.Hand);
        Pool(game, "{U}{U}{U}{U}{1}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(3, Hand(game));
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("Forest", 2, 20)]
    [InlineData("Terror", 1, 17)]
    public void Keranos_reveals_the_first_card_drawn_in_your_turn(string top, int drawn, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, "Keranos, God of Storms");
        Settle(game);
        Assert.DoesNotContain("Creature", Looks(game, game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Keranos")).Id));
        Next(game, P0, Step.Upkeep);
        Top(game, "Terror");
        Top(game, top);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((drawn, life), (Hand(game), Life(game, P1)));
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((drawn + 1, life), (Hand(game), Life(game, P1)));
        // (Not in the other player's turn.)
        Next(game, P1, Step.Upkeep);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((drawn + 2, life), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("P0", 1, 0, 0, 1)]
    [InlineData("P1", 0, 1, 1, 0)]
    public void Cybernetica_Datasmith_gives_one_player_a_card_and_the_other_a_Robot(string drawing, int mine, int theirs, int myRobots, int theirRobots)
    {
        var game = Start(new Do(drawing));
        var smith = Put(game, "Cybernetica Datasmith");
        Pay(game, smith, "{U}{T}");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
        Assert.Equal((myRobots, theirRobots), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal("4/4 Colorless Artifact Creature Robot", Looks(game, Tokens(game, myRobots == 1 ? P0 : P1)[0].Id));
    }

    [Fact]
    public void Glowing_One_gives_rad_counters_in_combat_and_life_for_each_nonland_card_milled()
    {
        var game = Start();
        var one = Put(game, "Glowing One");
        Assert.True(Has(game, one, "Deathtouch"));
        Top(game, "Terror", P1);
        Top(game, "Forest", P1);
        Top(game, "Shock", P1);
        Fight(game, [one]);
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
        Assert.Equal(4, game.State.Player(P1).CountersOf("rad"));
        game.Emit(new TurnBegan(2, P1));
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Main1]);
        Settle(game);
        // (Four milled, two of them no lands: 2 life lost, 2 counters gone, and 2 life for the player of Glowing One.)
        Assert.Equal((22, 16), (Life(game), Life(game, P1)));
        Assert.Equal(2, game.State.Player(P1).CountersOf("rad"));
    }

    [Fact]
    public void Taigam_copies_the_second_spell_of_the_turn_and_suspends_it()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Taigam, Master Opportunist");
        var bolt = Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Exile, In(game, bolt));
        Assert.Equal(4, Counters(game, bolt, "time"));
        for (var left = 3; left >= 0; left--)
        {
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
            if (left > 0)
                Assert.Equal(left, Counters(game, bolt, "time"));
        }
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Garth_casts_copies_of_the_cards_named_each_once()
    {
        var game = Start(new Do("P1", says: "Shivan Dragon"));
        game.CardNamed = Named;
        var garth = Put(game, "Garth One-Eye");
        Use(game, garth);
        Assert.Equal("Shivan Dragon", Assert.Single(Tokens(game)).Card.Name);
        game.Emit(new Untapped(garth));
        Use(game, garth);
        Assert.Equal(1, Tokens(game).Count(x => x.Card.Name == "Shivan Dragon"));
    }

    [Fact]
    public void Gluttonous_Hellkite_enters_with_two_counters_for_each_creature_sacrificed()
    {
        var game = Start(new Do(number: 2));
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        var dragon = Cast(game, "Gluttonous Hellkite");
        Assert.Equal((0, 1), (On(game, "Test Bear"), On(game, "Test Bear", P1)));
        Assert.Equal("9/9", PT(game, dragon));
        Assert.True(Has(game, dragon, "Flying") && Has(game, dragon, "Trample"));
    }

    [Theory]
    [InlineData("Ornithopter", 2, 12)]
    [InlineData("Ornithopter", 1, 20)]
    [InlineData("Terror", 2, 20)]
    public void Mindblaze_deals_8_for_the_exact_number_of_the_named_card(string named, int number, int life)
    {
        var game = Start(new Names(named, new Do("P1", number: number)));
        game.CardNamed = Named;
        for (var i = 0; i < 2; i++)
            Top(game, "Ornithopter", P1);
        Cast(game, "Mindblaze");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Shock", 3)]
    [InlineData("Terror", 0)]
    public void Mise_draws_three_for_the_right_name(string named, int drawn)
    {
        var game = Start(new Names(named, new Do()));
        game.CardNamed = Named;
        Top(game, "Shock");
        Cast(game, "Mise");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Visions_shows_five_cards_and_may_shuffle_that_library(bool shuffle)
    {
        var asked = new Asked(new Do("P1", yes: shuffle));
        var game = Start(asked);
        var top = Enumerable.Range(0, 5).Select(_ => Top(game, "Shock", P1)).ToList();
        var before = game.Log.Count;
        Cast(game, "Visions");
        Assert.All(top, x => Assert.True(game.State.Object(x).IsKnownTo(P0) || shuffle));
        Assert.Equal(shuffle, game.Log.Skip(before).OfType<LibraryShuffled>().Any(x => x.Player == P1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Cabal_Therapy_takes_every_card_of_the_named_name(int shocks)
    {
        var game = Start(new Names("Shock", new Do("P1")));
        game.CardNamed = Named;
        for (var i = 0; i < shocks; i++)
            Put(game, "Shock", P1, Zone.Hand);
        Put(game, "Terror", P1, Zone.Hand);
        Cast(game, "Cabal Therapy");
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Cabal_Therapy_flashes_back_for_a_creature()
    {
        var game = Start(new Names("Shock", new Do("P1|Test Bear")));
        game.CardNamed = Named;
        var shock = Put(game, "Shock", P1, Zone.Hand);
        var therapy = Put(game, "Cabal Therapy", P0, Zone.Graveyard);
        Assert.False(CanCast(game, therapy));
        var bear = Put(game, Bear, P0);
        Assert.True(CanCast(game, therapy));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == therapy), P0);
        Settle(game);
        Assert.Equal("Graveyard,Graveyard,Exile", Zones(game, shock, bear, therapy));
    }

    [Fact]
    public void Trapfinder_s_Trick_discards_Traps_alone()
    {
        var game = Start(new Do("P1"));
        var trap = Put(game, "Mindbreak Trap", P1, Zone.Hand);
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Cast(game, "Trapfinder's Trick");
        Assert.Equal("Graveyard,Hand", Zones(game, trap, shock));
    }

    [Theory]
    [InlineData("Shivan Dragon", "Terror", 1, 0, Zone.Graveyard)]
    [InlineData("Shivan Dragon", "Goblin King", 1, 1, Zone.Graveyard)]
    [InlineData("Terror", "Terror", 0, 0, Zone.Hand)]
    public void Haunting_Imitation_makes_Spirits_of_the_creature_cards_on_top(string mine, string theirs, int dragons, int kings, Zone then)
    {
        var game = Start();
        Top(game, mine);
        Top(game, theirs, P1);
        var spell = Cast(game, "Haunting Imitation");
        Assert.Equal(dragons, On(game, "Shivan Dragon"));
        Assert.Equal(kings, On(game, "Goblin King"));
        Assert.Equal(then, In(game, spell));
        foreach (var token in Tokens(game).Where(x => x.Card.Name == "Shivan Dragon"))
        {
            Assert.Equal("1/1 Red Creature Dragon Spirit", Looks(game, token.Id));
            Assert.True(Has(game, token.Id, "Flying"));
        }
    }

    [Theory]
    [InlineData("Shock", 19, 1, Zone.Graveyard)]
    [InlineData("Forest", 20, 0, Zone.Hand)]
    public void Cerebral_Eruption_burns_for_the_card_revealed_and_returns_for_a_land(string top, int life, int damage, Zone then)
    {
        var game = Start();
        Top(game, top, P1);
        var theirs = Put(game, Bear, P1);
        var mine = Put(game, Bear, P0);
        var spell = Cast(game, "Cerebral Eruption");
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        Assert.Equal((0, damage), (game.State.Object(mine).Damage, game.State.Object(theirs).Damage));
        Assert.Equal(then, In(game, spell));
    }

    [Theory]
    [InlineData(true, 1, 1)]
    [InlineData(false, 2, 0)]
    public void Dubious_Challenge_offers_the_opponent_one_of_two_creatures(bool takes, int mine, int theirs)
    {
        var game = Start(null, new Do(takes ? "Shivan Dragon" : "", yes: takes, few: !takes));
        var dragon = Top(game, "Shivan Dragon");
        Top(game, "Goblin King");
        Cast(game, "Dubious Challenge");
        Assert.Equal((mine, theirs), (game.State.Battlefield.Count(x => x.Controller == P0), game.State.Battlefield.Count(x => x.Controller == P1)));
        Assert.Equal(takes ? P1 : P0, game.State.Object(dragon).Controller);
    }

    [Fact]
    public void Encroach_takes_a_nonbasic_land_card()
    {
        var game = Start(new Do("P1"));
        var (wastes, land, shock) = (Put(game, "Forest", P1, Zone.Hand), Put(game, "Mirrorpool", P1, Zone.Hand), Put(game, "Shock", P1, Zone.Hand));
        Cast(game, "Encroach");
        Assert.Equal("Hand,Graveyard,Hand", Zones(game, wastes, land, shock));
    }

    [Fact]
    public void Hint_of_Insanity_discards_nonland_cards_held_twice()
    {
        var game = Start(new Do("P1"));
        ObjectId[] held = [.. new[] { "Shock", "Shock", "Terror", "Forest", "Forest" }.Select(x => Put(game, x, P1, Zone.Hand))];
        Cast(game, "Hint of Insanity");
        Assert.Equal("Graveyard,Graveyard,Hand,Hand,Hand", Zones(game, held));
    }

    [Fact]
    public void Rebound_turns_a_Lava_Spike_too()
    {
        var game = Start(new Do("Lava Spike|P1"), new Do("P0"));
        Next(game, P1);
        Cast(game, "Lava Spike", P1, settle: false);
        Cast(game, "Rebound");
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Human", 1)]
    [InlineData("Bear", 0)]
    public void White_Glove_Gourmand_makes_Food_where_another_Human_died(string type, int food)
    {
        var game = Start();
        Cast(game, "White Glove Gourmand");
        Assert.Equal(2, Tokens(game).Count);
        Dies(game, Put(game, Creature("Lost", type: type), P0));
        Begin(game, Step.End);
        Assert.Equal(food, On(game, "Food"));
    }

    [Theory]
    [InlineData("Goblin", "Goblin", 4, true)]
    [InlineData("Goblin", "Human", 1, false)]
    public void A_Killer_Among_Us_grows_an_attacking_token_of_the_chosen_type(string chosen, string attacker, int power, bool deadly)
    {
        var agent = new Do(attacker, says: chosen);
        var game = Start(agent);
        var killer = Cast(game, "A Killer Among Us");
        Assert.Equal(3, Tokens(game).Count);
        Assert.Empty(Abilities(game, killer));
        Next(game, P0);
        var token = Tokens(game).Single(x => x.Card.Subtypes.Contains(attacker)).Id;
        Attack(game, token);
        Use(game, killer);
        Assert.Equal(Zone.Graveyard, In(game, killer));
        Assert.Equal(power, Now(game, token).Power);
        Assert.Equal(deadly, Has(game, token, "Deathtouch"));
    }

    [Fact]
    public void Afterburner_Expert_returns_from_the_graveyard_for_another_exhaust_ability()
    {
        var game = Start();
        var buried = Put(game, "Afterburner Expert", P0, Zone.Graveyard);
        var expert = Put(game, "Afterburner Expert");
        Mana(game);
        Use(game, expert);
        Assert.Equal(Zone.Battlefield, In(game, buried));
        Assert.Equal(2, Counters(game, expert));
        Assert.Empty(Abilities(game, expert));
        Assert.Equal(0, Counters(game, buried));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gorex_returns_a_card_exiled_with_it_as_it_attacks_or_dies(bool dies)
    {
        var game = Start();
        ObjectId[] old = [Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard)];
        var other = Put(game, Bear, P0, Zone.Exile);
        var gorex = Cast(game, "Gorex, the Tombshell");
        Assert.Equal("Exile,Exile", Zones(game, old));
        Next(game, P0);
        if (dies)
            Dies(game, gorex);
        else
            Attack(game, gorex);
        Settle(game);
        Assert.Single(old, x => In(game, x) == Zone.Hand);
        Assert.Equal(Zone.Exile, In(game, other));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Scrying_Glass_draws_for_the_exact_number_of_the_chosen_color(int number, int drawn)
    {
        var game = Start(new Do(number: number, says: "Red"));
        foreach (var name in new[] { "Shock", "Lava Spike", "Opt", "Mountain" })
            Put(game, name, P1, Zone.Hand);
        var glass = Put(game, "Scrying Glass");
        var held = Hand(game);
        Pay(game, glass, "{3}");
        Assert.Equal(held + drawn, Hand(game));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Hand, false)]
    public void Prized_Amalgam_returns_tapped_at_the_end_for_a_creature_from_the_graveyard(Zone from, bool returns)
    {
        var game = Start();
        var amalgam = Put(game, "Prized Amalgam", P0, Zone.Graveyard);
        game.MoveToZone(Put(game, Bear, P0, from), Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, amalgam));
        Begin(game, Step.End);
        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, In(game, amalgam));
        Assert.Equal(returns, Tapped(game, amalgam));
    }

    [Theory]
    [InlineData("Chandra, Pyromaster", 18)]
    [InlineData("Jace Beleren", 20)]
    public void Chandra_s_Regulator_copies_a_loyalty_ability_of_a_Chandra(string walker, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, "Chandra's Regulator");
        var chandra = Put(game, walker);
        Mana(game);
        game.Take(Abilities(game, chandra)[0], P0);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Mountain", true)]
    [InlineData("Shock", true)]
    [InlineData("Shivan Reef", false)]
    [InlineData("Opt", false)]
    public void Chandra_s_Regulator_discards_a_Mountain_or_a_red_card(string held, bool may)
    {
        var game = Start();
        var regulator = Put(game, "Chandra's Regulator");
        foreach (var card in game.State.Player(P0).Hand)
            game.MoveToZone(card, Zone.Library, P0);
        var card1 = Put(game, held, P0, Zone.Hand);
        Mana(game);
        Assert.Equal(may ? 1 : 0, Abilities(game, regulator).Count);
        if (!may)
            return;
        Use(game, regulator);
        Assert.Equal(Zone.Graveyard, In(game, card1));
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(2, 0, 15)]
    [InlineData(1, 0, 20)]
    [InlineData(2, 1, 20)]
    public void Quest_for_the_Nihil_Stone_takes_5_life_of_an_opponent_with_an_empty_hand(int discards, int kept, int life)
    {
        var game = Start();
        foreach (var card in game.State.Player(P1).Hand)
            game.MoveToZone(card, Zone.Library, P1);
        Put(game, "Quest for the Nihil Stone");
        for (var i = 0; i < discards; i++)
            game.Discard(P1, Put(game, Bear, P1, Zone.Hand));
        Settle(game);
        for (var i = 0; i < kept; i++)
            Put(game, Bear, P1, Zone.Hand);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(3, 1)]
    public void Muraganda_Raceway_adds_two_at_max_speed(int speed, int mana)
    {
        var game = Start();
        var raceway = Put(game, "Muraganda Raceway");
        Settle(game);
        Assert.Equal(1, game.State.Player(P0).Speed);
        game.Emit(new SpeedChanged(P0, speed, 1));
        var ornament = Put(game, Thing("Ornament", $"{{{mana}}}", "Artifact"), P0, Zone.Hand);
        var heavier = Put(game, Thing("Heavy Ornament", $"{{{mana + 1}}}", "Artifact"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var offered = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Contains(ornament, offered);
        Assert.DoesNotContain(heavier, offered);
    }

    [Fact]
    public void Pendant_of_Prosperity_enters_under_the_opponent_and_serves_both()
    {
        var game = Start();
        var pendant = Cast(game, "Pendant of Prosperity");
        Assert.Equal(P1, game.State.Object(pendant).Controller);
        // (Each puts the land drawn.)
        ObjectId mine = Put(game, "Forest", P0, Zone.Hand), theirs = Put(game, "Island", P1, Zone.Hand);
        int held = Hand(game), others = Hand(game, P1);
        Next(game, P1);
        Mana(game, 4, P1);
        Use(game, pendant, by: P1);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.IsLand));
        Assert.Equal("Hand,Hand", Zones(game, mine, theirs));
        Assert.Equal(held, Hand(game));
        Assert.True(Hand(game, P1) >= others);
    }

    [Fact]
    public void Illusionist_s_Bracers_copy_the_abilities_of_the_creature_that_wears_them()
    {
        var game = Start(new Do("P1"));
        var pinger = Put(game, "Prodigal Sorcerer");
        var bracers = Put(game, "Illusionist's Bracers");
        Use(game, pinger);
        Assert.Equal(19, Life(game, P1));
        Next(game, P0);
        game.Untap(pinger);
        game.Emit(new Attached(bracers, pinger));
        Use(game, pinger);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(0, 2, false)]
    public void Gorex_costs_two_less_for_each_creature_card_exiled(int creatures, int mana, bool may)
    {
        var game = Start();
        Put(game, "Shock", P0, Zone.Graveyard);
        for (var i = 0; i < creatures; i++)
            Put(game, Bear, P0, Zone.Graveyard);
        var gorex = Put(game, "Gorex, the Tombshell", P0, Zone.Hand);
        Pool(game, "{6}{B}{B}");
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == gorex);
        Pool(game, string.Concat(Enumerable.Repeat("{B}", 2 + mana)));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(may, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == gorex));
    }

    [Theory]
    [InlineData("Muraganda Raceway", 4, "{C}{C}")]
    [InlineData("Muraganda Raceway", 3, "{C}")]
    [InlineData("Endrider Catalyzer", 4, "{R}{R}")]
    [InlineData("Endrider Catalyzer", 3, "")]
    [InlineData("Howlsquad Heavy", 4, "{R}{R}{R}")]
    [InlineData("Howlsquad Heavy", 3, "")]
    public void Mana_behind_max_speed_pays_for_a_spell(string name, int speed, string most)
    {
        var game = Start();
        var it = Put(game, name);
        Put(game, Creature("Friend", type: "Goblin"), P0);
        Put(game, Creature("Another", type: "Goblin"), P0);
        Settle(game);
        game.Emit(new SpeedChanged(P0, speed, 1));
        foreach (var mana in new[] { most, most + "{1}" })
        {
            if (mana == "")
                continue;
            var spell = Put(game, Thing("Ornament " + mana, mana, "Artifact"), P0, Zone.Hand);
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            var offer = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell);
            Assert.Equal(mana == most, offer is not null);
            if (offer is null)
                continue;
            game.Take(offer, P0);
            Settle(game);
            Assert.Equal(Zone.Battlefield, In(game, spell));
            Assert.True(Tapped(game, it));
            game.Untap(it);
        }
    }

    static ObjectId CastAs(Game game, string name, Func<CastSpell, bool> way, PlayerId? by = null, Zone from = Zone.Hand)
    {
        var player = by ?? P0;
        var id = Put(game, name, player, from);
        Mana(game, 4, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id && way(x)), player);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData("Caldaia Strongarm")]
    [InlineData("Jaxis, the Troublemaker")]
    [InlineData("Mayhem Patrol")]
    [InlineData("Night Clubber")]
    [InlineData("Plasma Jockey")]
    [InlineData("Riveteers Decoy")]
    [InlineData("Riveteers Requisitioner")]
    [InlineData("Sabin, Master Monk")]
    [InlineData("Star Athlete")]
    [InlineData("Tenacious Underdog")]
    [InlineData("Workshop Warchief")]
    [InlineData("Ziatora's Envoy")]
    public void A_creature_cast_for_its_blitz_cost_is_hasty_and_draws_as_it_goes_at_the_end(string name)
    {
        var game = Start();
        Put(game, "Shock", P0, Zone.Hand);
        var plain = CastAs(game, name, x => x.Alternative == -1);
        Assert.False(Has(game, plain, "Haste"));
        var held = Hand(game);
        Dies(game, plain);
        Assert.Equal(held, Hand(game));
        var blitzed = CastAs(game, name, x => x.Alternative == -22);
        Assert.True(Has(game, blitzed, "Haste"));
        held = Hand(game);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, blitzed));
        Assert.Equal(held + 1, Hand(game));
    }

    [Theory]
    [InlineData("Armor of Thorns")]
    [InlineData("Lightning Reflexes")]
    [InlineData("Mystic Veil")]
    [InlineData("Necromancy")]
    [InlineData("Parapet")]
    [InlineData("Soar")]
    [InlineData("Spider Climb")]
    [InlineData("Ward of Lights")]
    public void An_enchantment_cast_as_an_instant_is_sacrificed_at_the_cleanup(string name)
    {
        var game = Start();
        Put(game, Bear, P0);
        Put(game, Bear, P0, Zone.Graveyard);
        var early = Cast(game, name);
        Begin(game, Step.Cleanup);
        Assert.Equal(Zone.Battlefield, In(game, early));
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P0);
        Next(game, P1);
        var late = Cast(game, name);
        Assert.Equal(Zone.Battlefield, In(game, late));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, late));
        Begin(game, Step.Cleanup);
        Assert.Equal(Zone.Graveyard, In(game, late));
        Assert.Equal(Zone.Battlefield, In(game, early));
    }

    static bool Solved(Game game, ObjectId id) => game.State.Object(id).Chosen("Solved") == "true";

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Case_of_the_Burning_Masks_is_solved_by_three_sources_of_damage(int sources, bool solved)
    {
        var game = Start();
        var it = Put(game, "Case of the Burning Masks");
        for (var i = 0; i < 2; i++)
            Hit(game, Put(game, "Prodigal Sorcerer"), P1, 1, combat: false);
        Hit(game, sources == 3 ? Put(game, "Prodigal Sorcerer") : game.State.Battlefield.First(x => x.Card.Name == "Prodigal Sorcerer").Id, P1, 1, combat: false);
        Assert.Empty(Abilities(game, it));
        Begin(game, Step.End);
        Assert.Equal(solved, Solved(game, it));
        if (!solved)
            return;
        Top(game, "Shock");
        Use(game, it);
        Assert.Equal(3, game.State.All.Count(x => x.Zone == Zone.Exile && x.Owner == P0));
        Next(game, P0);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Case_of_the_Crimson_Pulse_is_solved_with_no_hand_and_draws_two_each_upkeep(int held, bool solved)
    {
        var game = Start();
        var it = Enter(game, "Case of the Crimson Pulse");
        foreach (var card in game.State.Player(P0).Hand)
            game.MoveToZone(card, Zone.Library, P0);
        for (var i = 0; i < held; i++)
            Put(game, "Shock", P0, Zone.Hand);
        Begin(game, Step.End);
        Assert.Equal(solved, Solved(game, it));
        Put(game, "Opt", P0, Zone.Hand);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Hand(game));
        Assert.Equal(solved, !game.State.Player(P0).Hand.Any(x => game.State.Object(x).Card.Name == "Opt"));
    }

    [Theory]
    [InlineData(3, "3/2")]
    [InlineData(2, "2/2")]
    public void Case_of_the_Gateway_Express_is_solved_by_three_attackers(int attackers, string after)
    {
        var game = Start();
        ObjectId[] bears = [Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P0)];
        var wall = Put(game, Creature("Wall", 0, 4), P1);
        var it = Cast(game, "Case of the Gateway Express");
        Assert.Equal(3, game.State.Object(wall).Damage);
        Attack(game, bears[..attackers]);
        Begin(game, Step.End);
        Assert.Equal(attackers == 3, Solved(game, it));
        Assert.Equal(after, PT(game, bears[0]));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Case_of_the_Gorgon_s_Kiss_is_solved_by_three_creature_cards_put_into_graveyards(int cards, bool solved)
    {
        var game = Start();
        var hurt = Put(game, Creature("Hurt", 2, 5), P1);
        Put(game, Creature("Whole", 2, 5), P1);
        Hit(game, Put(game, "Prodigal Sorcerer"), hurt, 1);
        var it = Cast(game, "Case of the Gorgon's Kiss");
        Assert.Equal(Zone.Graveyard, In(game, hurt));
        if (cards == 3)
            game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        game.Discard(P1, Put(game, Bear, P1, Zone.Hand));
        Begin(game, Step.End);
        Assert.Equal(solved, Solved(game, it));
        Assert.Equal(solved, Now(game, it).IsCreature);
        if (solved)
            Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Case_of_the_Pilfered_Proof_is_solved_by_three_Detectives(int detectives, int clues)
    {
        var game = Start();
        var it = Put(game, "Case of the Pilfered Proof");
        for (var i = 0; i < detectives; i++)
            Assert.Equal(1, Counters(game, Cast(game, Creature("Sleuth", type: "Detective"))));
        Begin(game, Step.End);
        Assert.Equal(detectives == 3, Solved(game, it));
        Next(game, P0);
        Cast(game, "Raise the Alarm");
        Assert.Equal(2 + clues, Tokens(game).Count);
        Assert.Equal(clues, On(game, "Clue"));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Case_of_the_Ransacked_Lab_is_solved_by_four_instants_and_sorceries(int spells, bool solved)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Case of the Ransacked Lab");
        for (var i = 0; i < spells; i++)
            Cast(game, "Shock");
        Begin(game, Step.End);
        Assert.Equal(solved, Solved(game, it));
        Next(game, P0);
        var held = Hand(game);
        Cast(game, "Shock");
        Assert.Equal(held + (solved ? 1 : 0), Hand(game));
        Cast(game, Bear);
        Assert.Equal(held + (solved ? 1 : 0), Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Case_of_the_Shattered_Pact_is_solved_by_five_colors(bool solved)
    {
        var game = Start();
        var it = Cast(game, "Case of the Shattered Pact");
        foreach (var cost in new[] { "{W}{U}", "{B}", "{R}", solved ? "{G}" : "{R}" })
            Put(game, Thing("Relic " + cost, cost, "Enchantment"), P0);
        Begin(game, Step.End);
        Assert.Equal(solved, Solved(game, it));
        var bear = Put(game, Bear, P0);
        Next(game, P0);
        Begin(game, Step.BeginCombat);
        foreach (var keyword in new[] { "Flying", "Double strike", "Vigilance" })
            Assert.Equal(solved, Now(game, bear).HasKeyword(keyword));
    }

    [Fact]
    public void Case_of_the_Stashed_Skeleton_is_solved_once_its_Skeleton_is_gone()
    {
        var game = Start(new Do("Shock"));
        var it = Cast(game, "Case of the Stashed Skeleton");
        var skeleton = Tokens(game).Single().Id;
        Assert.True(Now(game, skeleton).HasKeyword("Menace"));
        Begin(game, Step.End);
        Assert.False(Solved(game, it));
        Dies(game, skeleton);
        Begin(game, Step.End);
        Assert.True(Solved(game, it));
        Next(game, P0);
        Put(game, "Shock", P0, Zone.Library);
        Mana(game);
        Use(game, it);
        Assert.Contains(game.State.Player(P0).Hand, x => game.State.Object(x).Card.Name == "Shock");
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Case_of_the_Uneaten_Feast_is_solved_by_five_life_and_lets_the_dead_be_cast(int creatures, bool solved)
    {
        var game = Start();
        var it = Put(game, "Case of the Uneaten Feast");
        for (var i = 0; i < creatures; i++)
            Cast(game, Bear);
        Assert.Equal(20 + creatures, Life(game));
        Begin(game, Step.End);
        Assert.Equal(solved, Solved(game, it));
        if (!solved)
            return;
        Next(game, P0);
        var old = Put(game, Bear, P0, Zone.Graveyard);
        Assert.False(CanCast(game, old));
        Use(game, it);
        Assert.True(CanCast(game, old));
    }

    [Theory]
    [InlineData("Nazar, the Velvet Fang", "feeding", 3, 0, 0)]
    [InlineData("Nazar, the Velvet Fang", "feeding", 3, 2, 0)]
    [InlineData("Nazar, the Velvet Fang", "feeding", 3, 3, 3)]
    public void Nazar_draws_only_for_three_counters_removed(string name, string kind, int needed, int there, int drawn)
    {
        var game = Start();
        var it = Put(game, name);
        if (there > 0)
            Count(game, it, kind, there);
        var held = Hand(game);
        Attack(game, it);
        Settle(game);
        Assert.Equal(held + drawn, Hand(game));
        Assert.Equal(20 - drawn, Life(game));
        Assert.Equal(there >= needed ? 0 : there, Counters(game, it, kind));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Forgehammer_Centurion_bars_a_blocker_only_for_two_oil_counters(int oil, bool barred)
    {
        var game = Start();
        var it = Put(game, "Forgehammer Centurion");
        var wall = Put(game, Creature("Wall", 0, 4), P1);
        if (oil > 0)
            Count(game, it, "oil", oil);
        Fight(game, [it], (wall, it));
        Assert.Equal(barred ? 17 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    public void Mercurial_Spelldancer_copies_the_next_spell_only_for_two_oil_counters(int oil, int shocks)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Mercurial Spelldancer");
        if (oil > 0)
            Count(game, it, "oil", oil);
        Hit(game, it, P1, 2);
        Settle(game);
        var life = Life(game, P1);
        Cast(game, "Lava Spike");
        Assert.Equal(life - 3 * shocks, Life(game, P1));
    }

    [Theory]
    [InlineData("Triarch Stalker", 2, true)]
    [InlineData("Beckoning Will-o'-Wisp", 3, false)]
    public void Creatures_attacking_the_last_chosen_player_are_helped_and_others_before_any_choice_are_not(string name, int power, bool menace)
    {
        var game = Start();
        Put(game, name);
        var bear = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        Next(game, P1);
        Attack(game, theirs);
        Assert.Equal("2/2", PT(game, theirs));
        Assert.False(Has(game, theirs, "Menace"));
        Next(game, P0);
        Begin(game, Step.BeginCombat);
        Attack(game, bear);
        Assert.Equal(power, Now(game, bear).Power);
        Assert.Equal(menace, Has(game, bear, "Menace"));
    }

    [Fact]
    public void Baru_discards_another_Baru_for_a_Wurm_as_large_as_the_lands_you_control()
    {
        var game = Start();
        var baru = Put(game, "Baru, Fist of Krosa");
        for (var i = 0; i < 3; i++)
            Put(game, "Forest");
        Assert.Empty(Abilities(game, baru));
        var other = Put(game, "Baru, Fist of Krosa", P0, Zone.Hand);
        Use(game, baru, "grandeur");
        var wurm = Assert.Single(Tokens(game));
        Assert.Equal("3/3", PT(game, wurm.Id));
        Assert.Contains("Wurm", Now(game, wurm.Id).Subtypes);
        Assert.Equal(Zone.Graveyard, In(game, other));
        // A Forest enters: green creatures, the Wurm too, get +1/+1 and trample.
        Enter(game, "Forest");
        Assert.Equal("4/4", PT(game, wurm.Id));
        Assert.True(Has(game, wurm.Id, "Trample"));
    }

    [Fact]
    public void Page_Loose_Leaf_discards_another_to_dig_for_an_instant_or_sorcery()
    {
        var game = Start();
        var page = Put(game, "Page, Loose Leaf");
        var (below, bolt, bear) = (Top(game, "Shock"), Top(game, "Lightning Bolt"), Top(game, Bear));
        Assert.Empty(Abilities(game, page));
        Put(game, "Page, Loose Leaf", P0, Zone.Hand);
        Use(game, page, "grandeur");
        Assert.Equal("Library,Hand,Library", Zones(game, below, bolt, bear));
        Assert.Equal(below, game.State.Player(P0).Library[0]);
        Assert.Equal(bear, game.State.Player(P0).Library[^1]);
    }

    [Fact]
    public void Mechtitan_Core_is_exiled_with_four_others_for_Mechtitan_and_they_return_tapped_as_it_leaves()
    {
        var game = Start();
        var core = Put(game, "Mechtitan Core");
        var others = Enumerable.Range(0, 3).Select(_ => Put(game, "Ornithopter")).ToList();
        Assert.False(Offered(game, core, "{5}", "exile this"));
        others.Add(Put(game, "Smuggler's Copter"));
        Pay(game, core, "{5}", "exile this");
        Assert.All(others, x => Assert.Equal(Zone.Exile, In(game, x)));
        var titan = Assert.Single(Tokens(game)).Id;
        Assert.Equal("10/10", PT(game, titan));
        Assert.All(new[] { "Flying", "Vigilance", "Trample", "Lifelink", "Haste" }, x => Assert.True(Has(game, titan, x), x));
        Assert.Equal(5, Now(game, titan).Colors.Count);
        game.Destroy(titan);
        Settle(game);
        Assert.All(others, x => Assert.True(In(game, x) == Zone.Battlefield && Tapped(game, x)));
        Assert.Equal(Zone.Exile, In(game, core));
    }

    [Fact]
    public void Aetherflux_Conduit_gives_the_mana_spent_in_energy_and_for_fifty_draws_seven_and_casts_for_nothing()
    {
        var game = Start(new Do("P1"));
        var conduit = Put(game, "Aetherflux Conduit");
        Cast(game, "Lightning Bolt");
        Assert.Equal(1, game.State.Player(P0).Energy);
        game.Emit(new EnergyChanged(P0, 48));
        Assert.Empty(Abilities(game, conduit));
        game.Emit(new EnergyChanged(P0, 1));
        var bolt = Top(game, "Lightning Bolt");
        var life = Life(game, P1);
        Pool(game, "");
        game.Take(Abilities(game, conduit)[0], P0);
        Settle(game);
        Assert.Equal(0, game.State.Player(P0).Energy);
        Assert.Equal(6, Hand(game));
        Assert.Equal(Zone.Graveyard, In(game, bolt));
        Assert.Equal(life - 3, Life(game, P1));
    }

    [Fact]
    public void Ice_Cauldron_keeps_the_mana_for_the_card_exiled_with_it()
    {
        var game = Start(new Do("Lightning Bolt|P1", number: 2));
        var cauldron = Put(game, "Ice Cauldron");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Assert.Single(Abilities(game, cauldron));
        Pool(game, "{R}{R}");
        game.Take(Abilities(game, cauldron)[0], P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, bolt));
        Assert.Equal(1, Counters(game, cauldron, "charge"));
        game.Emit(new Untapped(cauldron));
        // With a counter on it the first ability can't be used again; the mana noted is two red, for the exiled card alone.
        Assert.DoesNotContain(Abilities(game, cauldron), x => x.Text.Contains("{x}", StringComparison.OrdinalIgnoreCase));
        var held = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Pool(game, "");
        game.Take(Assert.Single(Abilities(game, cauldron)), P0);
        Settle(game);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(bolt, Assert.Single(game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).Distinct()));
        Assert.Equal(Zone.Hand, In(game, held));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(0, Counters(game, cauldron, "charge"));
    }

    [Fact]
    public void Glass_Cast_Heart_is_sacrificed_with_thirteen_Blood()
    {
        var game = Start();
        var heart = Put(game, "Glass-Cast Heart");
        Use(game, heart, "pay 1 life");
        Assert.Equal(19, Life(game));
        var vampire = Assert.Single(Tokens(game)).Id;
        game.Emit(new Untapped(heart));
        for (var i = 0; i < 12; i++)
            Attack(game, vampire);
        Assert.Equal(13, Tokens(game).Count);
        Begin(game, Step.Main2);
        Assert.DoesNotContain(Abilities(game, heart), x => x.Text.Contains("thirteen"));
        Attack(game, vampire);
        Begin(game, Step.Main2);
        Use(game, heart, "thirteen");
        Assert.Equal((32, 7), (Life(game), Life(game, P1)));
        Assert.Equal(vampire, Assert.Single(Tokens(game)).Id);
        Assert.Equal(Zone.Graveyard, In(game, heart));
    }

    [Fact]
    public void Shieldmage_Elder_taps_two_Clerics_for_a_creature_and_two_Wizards_for_a_spell()
    {
        var game = Start(new Do("Shivan Dragon|Lightning Bolt"));
        var elders = Enumerable.Range(0, 2).Select(_ => Put(game, "Shieldmage Elder")).ToList();
        var dragon = Put(game, "Shivan Dragon", P1);
        Next(game, P1);
        Pool(game, "");
        game.Take(Abilities(game, elders[0]).First(x => x.Text.Contains("cleric", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.All(elders, x => Assert.True(Tapped(game, x)));
        Hit(game, dragon, P0, 5);
        Assert.Equal(20, Life(game));
        elders.ForEach(x => game.Emit(new Untapped(x)));
        Cast(game, "Lightning Bolt", P1, settle: false);
        game.Take(Abilities(game, elders[0]).First(x => x.Text.Contains("wizard", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Capricopian_grows_for_the_player_it_attacks_alone_and_only_as_attackers_are_declared()
    {
        var game = Start();
        var goat = Put(game, "Capricopian", P0, Zone.Hand);
        Pool(game, "{G}{G}{G}{G}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == goat), P0);
        Settle(game);
        var had = Counters(game, goat);
        Assert.InRange(had, 3, 4);
        Assert.False(Offered(game, goat, "{2}", "", P1));
        Attack(game, goat);
        Assert.False(Offered(game, goat, "{2}", "", P0));
        Pay(game, goat, "{2}", "", P1);
        Assert.Equal(had + 1, Counters(game, goat));
        Block(game);
        Assert.False(Offered(game, goat, "{2}", "", P1));
    }

    [Fact]
    public void Mimeoplasm_exiles_creature_cards_for_counters_and_becomes_one_of_them()
    {
        var game = Start(new Do("Shivan Dragon|Storm Crow", number: 2));
        var (dragon, bears) = (Put(game, "Shivan Dragon", P0, Zone.Graveyard), Put(game, "Storm Crow", P0, Zone.Graveyard));
        var plasm = Cast(game, "Mimeoplasm, Revered One");
        Assert.Equal("Exile,Exile", Zones(game, dragon, bears));
        Assert.Equal("6/6", PT(game, plasm));
        Use(game, plasm);
        Assert.Equal("Shivan Dragon", game.State.Object(plasm).Card.Name);
        Assert.Equal("6/6", PT(game, plasm));
        Assert.True(Has(game, plasm, "Flying"));
        // It has the ability still.
        Assert.Contains(Abilities(game, plasm), x => x.Text.Contains("becomes a copy"));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}{C}{C}", 5)]
    [InlineData("{G}{G}{G}{G}{G}{G}{G}", 1)]
    public void Solarion_enters_with_a_counter_for_each_color_spent_and_doubles_them(string mana, int colors)
    {
        var game = Start();
        var card = Put(game, "Solarion", P0, Zone.Hand);
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(colors, Counters(game, card));
        Assert.Empty(Abilities(game, card));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Take(Abilities(game, card)[0], P0);
        Settle(game);
        Assert.Equal($"{2 * colors}/{2 * colors}", PT(game, card));
    }

    [Fact]
    public void Wrens_Run_Packmaster_champions_an_elf_and_gives_Wolves_deathtouch()
    {
        var game = Start(new Do("Llanowar Elves"));
        var elf = Put(game, "Llanowar Elves");
        var master = Enter(game, "Wren's Run Packmaster");
        Assert.Equal("Exile,Battlefield", Zones(game, elf, master));
        Pay(game, master, "{2}{G}");
        var wolf = Assert.Single(Tokens(game)).Id;
        Assert.Equal("2/2", PT(game, wolf));
        Assert.True(Has(game, wolf, "Deathtouch"));
        Assert.False(Has(game, master, "Deathtouch"));
        Dies(game, master);
        Assert.Equal(Zone.Battlefield, In(game, elf));
        // Without an Elf it is sacrificed.
        Dies(game, elf);
        Assert.Equal(Zone.Graveyard, In(game, Enter(game, "Wren's Run Packmaster")));
    }

    [Theory]
    [InlineData("", 20)]
    [InlineData("{W}", 19)]
    public void Ayesha_Tanaka_counters_an_artifacts_ability_unless_W_is_paid(string left, int life)
    {
        var game = Start(null, new Do("P0"));
        var ayesha = Put(game, "Ayesha Tanaka");
        var (rod, pinger) = (Put(game, "Rod of Ruin", P1), Put(game, "Prodigal Sorcerer", P1));
        Next(game, P1);
        game.Take(Abilities(game, pinger, P1)[0], P1);
        Assert.Empty(Abilities(game, ayesha));
        Settle(game);
        Assert.Equal(19, Life(game));
        game.Emit(new LifeChanged(P0, 1, "test"));
        Pool(game, "{3}" + left, P1);
        game.Take(Abilities(game, rod, P1)[0], P1);
        game.Take(Assert.Single(Abilities(game, ayesha)), P0);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Weaver_of_Harmony_copies_an_ability_of_an_enchantment_and_not_of_an_artifact()
    {
        var game = Start(new Do("P1"));
        var weaver = Put(game, "Weaver of Harmony");
        var (rod, hex) = (Put(game, "Rod of Ruin"), Put(game, "Seal of Fire"));
        Pool(game, "{3}{G}");
        game.Take(Abilities(game, rod)[0], P0);
        Assert.Empty(Abilities(game, weaver));
        Settle(game);
        Assert.Equal(19, Life(game, P1));
        // (Sacrificed as its cost, the Seal is an enchantment as it last was.)
        game.Take(Abilities(game, hex)[0], P0);
        Pay(game, weaver, "{G}{T}");
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Mishras_Foundry_pumps_another_attacking_Assembly_Worker()
    {
        var game = Start();
        var (one, two) = (Put(game, "Mishra's Foundry"), Put(game, "Mishra's Foundry"));
        Use(game, one, "assembly-worker");
        Assert.Equal("2/2", PT(game, one));
        Assert.Contains("Land", Now(game, one).Types);
        Assert.DoesNotContain(Abilities(game, two), x => x.Text.Contains("+2/+2"));
        Attack(game, one);
        Pay(game, two, "{1}{T}", "+2/+2");
        Assert.Equal("4/4", PT(game, one));
    }

    [Fact]
    public void Crowd_of_True_Believers_and_Viper_help_a_creature_attacking_alone()
    {
        var game = Start();
        var (crowd, viper) = (Put(game, "Crowd of True Believers"), Put(game, "Viper, Cruel Conspirator"));
        var (bear, other) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Attack(game, bear, other);
        Mana(game);
        Assert.Empty(Abilities(game, crowd));
        Assert.Empty(Abilities(game, viper));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Attack(game, bear);
        Use(game, crowd);
        Assert.Equal("3/2", PT(game, bear));
        Assert.Equal(21, Life(game));
        Use(game, viper, "+1/+1");
        Assert.Equal("4/3", PT(game, bear));
        Use(game, viper, "lifelink");
        Assert.True(Has(game, bear, "Deathtouch") ^ Has(game, bear, "Lifelink"));
    }

    [Theory]
    [InlineData("Kaust, Eyes of the Glade")]
    public void Kaust_turns_a_face_down_attacker_up_and_draws_for_its_damage(string name)
    {
        var game = Start();
        var kaust = Put(game, name);
        var hidden = Put(game, "Battering Craghorn");
        game.Emit(new TurnedFace(hidden, true));
        Assert.Empty(Abilities(game, kaust));
        Attack(game, hidden);
        Pay(game, kaust, "{T}");
        Assert.False(game.State.Object(hidden).FaceDown);
        var held = Hand(game);
        Hit(game, hidden, P1, 3);
        Assert.Equal(held + 1, Hand(game));
        Hit(game, kaust, P1, 2);
        Assert.Equal(held + 1, Hand(game));
    }

    [Fact]
    public void Whip_Vine_holds_down_the_flier_it_blocks_while_it_stays_tapped()
    {
        var game = Start(new Do(no: "untap"));
        var vine = Put(game, "Whip Vine");
        var flier = Put(game, "Storm Crow", P1);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [flier]);
        Combat(game, Step.DeclareAttackers, [flier]);
        Assert.Empty(Abilities(game, vine));
        Combat(game, Step.DeclareBlockers, [flier], (vine, flier));
        Use(game, vine);
        Assert.True(Tapped(game, vine));
        game.Emit(new CombatEnded());
        Next(game, P0, Step.Untap);
        Begin(game, Step.Untap, P1);
        Assert.True(Tapped(game, flier));
    }

    [Fact]
    public void Kjeldoran_Javelineer_deals_its_age_to_an_attacker()
    {
        var game = Start();
        var it = Put(game, "Kjeldoran Javelineer");
        Count(game, it, "age", 3);
        var wall = Put(game, Creature("Wall", 2, 4), P1);
        Next(game, P1);
        Assert.Empty(Abilities(game, it));
        Attack(game, wall);
        Pay(game, it, "{T}");
        Assert.Equal(3, game.State.Object(wall).Damage);
    }

    [Fact]
    public void The_Master_and_Tato_Farmer_take_only_what_was_milled_this_turn()
    {
        var game = Start(new Do("P1|Shivan Dragon|Forest"));
        var old = Put(game, "Storm Crow", P0, Zone.Graveyard);
        var master = Enter(game, "The Master, Transcendent");
        Assert.Equal(2, game.State.Player(P1).CountersOf("rad"));
        game.Emit(new SummoningSicknessCleared(P0));
        var farmer = Put(game, "Tato Farmer");
        Mana(game);
        Assert.Empty(Abilities(game, master));
        Assert.Empty(Abilities(game, farmer));
        var dragon = Top(game, "Shivan Dragon", P1);
        Top(game, "Forest", P1);
        Cast(game, "Mind Sculpt");
        Pay(game, master, "{T}");
        Assert.Equal((Zone.Battlefield, P0, "3/3"), (In(game, dragon), game.State.Object(dragon).Controller, PT(game, dragon)));
        Assert.Contains("Mutant", Now(game, dragon).Subtypes);
        Pay(game, farmer, "{T}");
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "Forest" && x.Tapped);
        Assert.Equal(Zone.Graveyard, In(game, old));
    }

    [Theory]
    [InlineData("Norritt", false)]
    [InlineData("Norritt", true)]
    [InlineData("Nettling Imp", false)]
    [InlineData("Nettling Imp", true)]
    public void Norritt_and_Nettling_Imp_make_a_creature_attack_or_die(string name, bool attacks)
    {
        var game = Start();
        var it = Put(game, name);
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], null));
        var late = Put(game, Creature("Late"), P1);
        var use = Assert.Single(Abilities(game, it), x => x.Text.Contains("non-wall", StringComparison.OrdinalIgnoreCase));
        game.Take(use, P0);
        Settle(game);
        if (attacks)
            Fight(game, [bear]);
        else
            Begin(game, Step.DeclareAttackers, P1);
        Begin(game, Step.End, P1);
        Settle(game);
        Assert.Equal(attacks ? Zone.Battlefield : Zone.Graveyard, In(game, bear));
        Assert.Equal(Zone.Battlefield, In(game, late));
    }

    [Theory]
    [InlineData("Clockwork Avian", 4)]
    [InlineData("Clockwork Beast", 7)]
    [InlineData("Clockwork Steed", 4)]
    [InlineData("Clockwork Swarm", 4)]
    public void The_Clockworks_wind_down_and_are_wound_up_no_further_than_they_were(string name, int full)
    {
        var game = Start(new Do(number: 3));
        var it = Enter(game, name);
        Assert.Equal(full, Counters(game, it, "+1/+0"));
        Assert.Empty(Abilities(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal(full - 1, Counters(game, it, "+1/+0"));
        game.Emit(new Untapped(it));
        Next(game, P1, Step.Upkeep);
        Mana(game);
        Assert.Empty(Abilities(game, it));
        Next(game, P0, Step.Upkeep);
        Use(game, it);
        Assert.Equal(full, Counters(game, it, "+1/+0"));
    }

    [Fact]
    public void Desert_hits_an_attacker_only_as_the_combat_ends()
    {
        var game = Start();
        var desert = Put(game, "Desert");
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        Combat(game, Step.DeclareAttackers, [bear]);
        Assert.Empty(Abilities(game, desert));
        Combat(game, Step.CombatDamage, [bear]);
        Assert.Empty(Abilities(game, desert));
        Combat(game, Step.EndCombat, [bear]);
        Pay(game, desert, "{T}");
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Theory]
    [InlineData(1, 2, false)]
    [InlineData(1, 4, true)]
    public void Izzet_Generatorium_gets_one_more_energy_and_draws_after_four_were_paid(int get, int paid, bool draws)
    {
        var game = Start();
        var it = Put(game, "Izzet Generatorium");
        game.Emit(new EnergyChanged(P0, 5));
        Assert.Empty(Abilities(game, it));
        game.Emit(new EnergyChanged(P0, -paid));
        Assert.Equal(draws, Offered(game, it));
        if (draws)
            Pay(game, it, "{T}");
        Assert.Equal(draws ? 1 : 0, Hand(game));
        var before = game.State.Player(P0).Energy;
        Cast(game, "Attune with Aether");
        Assert.Equal(before + 2 * get + 1, game.State.Player(P0).Energy);
    }

    [Fact]
    public void Boxing_Ring_makes_creatures_of_one_mana_value_fight_and_pays_for_the_fight()
    {
        var game = Start();
        var ring = Put(game, "Boxing Ring");
        var (same, other) = (Put(game, Creature("Same", 1, 3, cost: "{3}{G}"), P1), Put(game, Creature("Other", 1, 3, cost: "{2}"), P1));
        Assert.Empty(Abilities(game, ring));
        var giant = Cast(game, Creature("Giant", 3, 3, "Giant", "{3}{R}"));
        Assert.Equal(Zone.Graveyard, In(game, same));
        Assert.Equal(0, game.State.Object(other).Damage);
        Assert.Equal(1, game.State.Object(giant).Damage);
        Pay(game, ring, "{T}");
        Assert.Equal("Treasure", Assert.Single(Tokens(game)).Card.Name);
        Next(game, P0);
        game.Emit(new Untapped(ring));
        Assert.Empty(Abilities(game, ring));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void Magus_of_the_Library_draws_with_exactly_seven_cards(int held, bool offered)
    {
        var game = Start();
        var magus = Put(game, "Magus of the Library");
        for (var i = 0; i < held; i++)
            Put(game, "Forest", P0, Zone.Hand);
        Assert.Equal(offered, Offered(game, magus));
        if (!offered)
            return;
        Pay(game, magus, "{T}");
        Assert.Equal(8, Hand(game));
    }

    [Fact]
    public void Sea_Gate_Wreckage_draws_with_an_empty_hand_for_true_colorless_mana()
    {
        var game = Start();
        var land = Put(game, "Sea Gate Wreckage");
        Assert.False(Offered(game, land, "{R}{R}{R}"));
        var held = Put(game, "Forest", P0, Zone.Hand);
        Assert.False(Offered(game, land, "{C}{C}{C}"));
        Dies(game, held);
        Assert.True(Offered(game, land, "{C}{R}{R}"));
        game.Take(Abilities(game, land)[0], P0);
        Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Jhoira of the Ghitu", true, true)]
    [InlineData("Jhoira of the Ghitu", false, false)]
    [InlineData("Storm Crow", true, false)]
    public void Blitzball_scores_after_combat_damage_by_a_legendary_creature(string by, bool combat, bool scores)
    {
        var game = Start();
        var ball = Put(game, "Blitzball");
        Hit(game, Put(game, by), P1, 2, combat);
        Assert.Equal(scores, Offered(game, ball, "", "draw two"));
        if (!scores)
            return;
        Pay(game, ball, "{T}", "draw two");
        Assert.Equal(2, Hand(game));
        Assert.Equal(Zone.Graveyard, In(game, ball));
    }

    [Fact]
    public void Idol_of_Oblivion_draws_after_a_token_was_made_this_turn()
    {
        var game = Start();
        var idol = Put(game, "Idol of Oblivion");
        Cast(game, "Raise the Alarm", P1);
        Pool(game, "");
        Assert.Empty(Abilities(game, idol));
        Cast(game, "Raise the Alarm");
        Pool(game, "");
        Pay(game, idol, "{T}", "draw");
        Assert.Equal(1, Hand(game));
        game.Emit(new Untapped(idol));
        Use(game, idol, "{8}");
        Assert.Contains(Tokens(game), x => PT(game, x.Id) == "10/10");
    }

    [Fact]
    public void Chronatog_Totem_grows_once_a_turn_as_a_creature_and_costs_the_next_turn()
    {
        var game = Start();
        var totem = Put(game, "Chronatog Totem");
        Assert.DoesNotContain(Abilities(game, totem), x => x.Text.Contains("{0}"));
        Use(game, totem, "atog");
        Assert.Equal("1/2", PT(game, totem));
        Use(game, totem, "{0}");
        Assert.Equal("4/5", PT(game, totem));
        Assert.DoesNotContain(Abilities(game, totem), x => x.Text.Contains("{0}"));
        Assert.Equal(1, game.TurnsToSkip[P0]);
    }

    [Fact]
    public void Kellan_becomes_a_detective_and_then_a_double_striking_rogue()
    {
        var game = Start();
        var it = Put(game, "Kellan, Planar Trailblazer");
        Use(game, it, "{2}{R}");
        Assert.False(Has(game, it, "DoubleStrike"));
        Use(game, it, "{1}{R}");
        Assert.Contains("Detective", Now(game, it).Subtypes);
        var top = Top(game, "Storm Crow");
        Hit(game, it, P1, 1);
        Assert.Equal(Zone.Exile, In(game, top));
        Assert.True(CanCast(game, top));
        Use(game, it, "{2}{R}");
        Assert.Equal("3/2", PT(game, it));
        Assert.True(Has(game, it, "DoubleStrike"));
        Assert.Equal("Faerie,Human,Rogue", string.Join(",", Now(game, it).Subtypes.Order()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Steel_Hellkite_destroys_what_costs_X_of_the_player_it_hit(bool hit)
    {
        var game = Start(new Do(number: 2));
        var kite = Put(game, "Steel Hellkite");
        var (two, three, land, mine) = (Put(game, Creature("Two"), P1), Put(game, Creature("Three", cost: "{2}{G}"), P1), Put(game, "Forest", P1), Put(game, Creature("Two"), P0));
        if (hit)
            Hit(game, kite, P1, 5);
        Use(game, kite, "{X}");
        Assert.Equal(hit ? Zone.Graveyard : Zone.Battlefield, In(game, two));
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, three, land, mine));
        Mana(game);
        Assert.DoesNotContain(Abilities(game, kite), x => x.Text.Contains("{x}", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("green", true)]
    [InlineData("white", false)]
    public void Zombie_Boa_destroys_blockers_of_the_chosen_color(string color, bool dies)
    {
        var game = Start(new Do(says: color));
        var boa = Put(game, "Zombie Boa");
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        OnlyAsASorcery(game, boa, "{1}{B}");
        Use(game, boa);
        Fight(game, [boa], (wall, boa));
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, In(game, wall));
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("Storm Crow", false)]
    public void Brutal_Deceiver_looks_and_is_stronger_for_a_land(string top, bool land)
    {
        var game = Start();
        var it = Put(game, "Brutal Deceiver");
        var (had, card) = (PT(game, it), Top(game, top));
        Use(game, it, "look at");
        Assert.Contains(game.Log, x => x is Revealed { To: { } seer } seen && seer == P0 && seen.Objects.Contains(card));
        Assert.Equal(Zone.Library, In(game, card));
        Use(game, it, "{2}");
        Assert.Equal(land, had != PT(game, it));
        Assert.Equal(land, Has(game, it, "FirstStrike"));
        Mana(game);
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("{2}"));
    }

    [Theory]
    [InlineData(3, 20)]
    [InlineData(4, 17)]
    public void Clives_Hideaway_plays_its_card_for_four_legendary_creatures(int legends, int life)
    {
        var game = Start(new Do("Lightning Bolt|P1", says: "Lightning Bolt"));
        var bolt = Top(game, "Lightning Bolt");
        var land = PlayLand(game, "Clive's Hideaway");
        Assert.Equal(Zone.Exile, In(game, bolt));
        game.Emit(new Untapped(land));
        foreach (var name in new[] { "Jhoira of the Ghitu", "Baru, Fist of Krosa", "Ayesha Tanaka", "Norritt" }.Take(legends))
            Put(game, name is "Norritt" ? "Linessa, Zephyr Mage" : name);
        Use(game, land, "{2}");
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(legends == 4 ? Zone.Graveyard : Zone.Exile, In(game, bolt));
    }

    [Theory]
    [InlineData("Cursed Scroll", "Forest")]
    [InlineData("Cursed Scroll", "Shock")]
    [InlineData("Magus of the Scroll", "Forest")]
    [InlineData("Magus of the Scroll", "Shock")]
    public void Cursed_Scroll_and_its_Magus_deal_two_for_a_card_named_right(string name, string said)
    {
        var game = Start(new Do("P1", says: said));
        var it = Put(game, name);
        foreach (var held in new[] { "Forest", "Shock" })
            Put(game, held, P0, Zone.Hand);
        // The card is revealed at random: seven times, each is as it was named or not.
        for (var i = 0; i < 7; i++)
        {
            var (before, from) = (Life(game, P1), game.Log.Count);
            Use(game, it);
            var shown = Assert.Single(game.Log.Skip(from).OfType<Revealed>()).Objects.Single();
            Assert.Equal(before - (game.State.Object(shown).Card.Name == said ? 2 : 0), Life(game, P1));
            game.Emit(new Untapped(it));
        }
        Assert.InRange(Life(game, P1), 7, 19);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Figure_of_Destiny_grows_step_by_step()
    {
        var game = Start();
        var it = Put(game, "Figure of Destiny");
        Pay(game, it, "{R}{R}{R}{R}{R}{R}", "avatar", left: 0);
        Assert.Equal("1/1", PT(game, it));
        Pay(game, it, "{R}", "2/2");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{R}{W}{R}", "4/4");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it, "{R}{W}{R}{W}{W}{W}", "avatar");
        Assert.Equal("8/8", PT(game, it));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "FirstStrike"));
        // Not until end of turn.
        Next(game, P1);
        Assert.Equal("8/8", PT(game, it));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard)]
    [InlineData(3, Zone.Battlefield)]
    public void Glissa_Sunseeker_destroys_an_artifact_of_the_unspent_mana(int mana, Zone zone)
    {
        var game = Start();
        var glissa = Put(game, "Glissa Sunseeker");
        var thing = Put(game, Thing("Thing", "{2}", "Artifact"), P1);
        Pool(game, $"{{{mana}}}");
        game.Take(Assert.Single(Abilities(game, glissa)), P0);
        Settle(game);
        Assert.Equal(zone, In(game, thing));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gusthas_Scepter_hides_cards_and_loses_them_with_its_control(bool lost)
    {
        var game = Start();
        var scepter = Put(game, "Gustha's Scepter");
        var (one, two) = (Put(game, "Shock", P0, Zone.Hand), Put(game, "Opt", P0, Zone.Hand));
        for (var i = 0; i < 2; i++)
        {
            Use(game, scepter, "from your hand");
            game.Emit(new Untapped(scepter));
        }
        Assert.Equal("Exile,Exile", Zones(game, one, two));
        Use(game, scepter, "return");
        Assert.Equal(1, Hand(game));
        var left = In(game, one) == Zone.Exile ? one : two;
        if (lost)
            game.Emit(new ControlChanged(scepter, P1));
        else
            game.MoveToZone(scepter, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, left));
    }

    [Theory]
    [InlineData("Lost in Thought", 3)]
    [InlineData("Volrath's Curse", 1)]
    public void Lost_in_Thought_and_Volraths_Curse_are_ignored_for_a_price_until_end_of_turn(string name, int price)
    {
        var game = Start(null, new Do("Forest|Plains"));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        var cards = Enumerable.Range(0, 3).Select(_ => Put(game, "Forest", P1, price == 3 ? Zone.Graveyard : Zone.Battlefield)).ToList();
        var aura = Cast(game, name);
        Assert.Equal(pinger, game.State.Object(aura).AttachedTo);
        Next(game, P1);
        Assert.Empty(Abilities(game, pinger, P1));
        Assert.True(Now(game, pinger).Cant("Attack"));
        Pool(game, "");
        Assert.DoesNotContain(Abilities(game, aura, P0), x => x.Text.Contains("ignore"));
        game.Take(Assert.Single(Abilities(game, aura, P1)), P1);
        Settle(game);
        Assert.Equal(price, cards.Count(x => In(game, x) != (price == 3 ? Zone.Graveyard : Zone.Battlefield)));
        Assert.False(Now(game, pinger).Cant("Attack"));
        Assert.Single(Abilities(game, pinger, P1));
        Next(game, P0);
        Assert.True(Now(game, pinger).Cant("Attack"));
    }

    [Theory]
    [InlineData("Soldier of Fortune")]
    [InlineData("Myr Mindservant")]
    public void Soldier_of_Fortune_and_Myr_Mindservant_shuffle(string name)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, name);
        Use(game, it);
        Assert.Equal(name == "Soldier of Fortune" ? P1 : P0, Assert.Single(game.Log.OfType<LibraryShuffled>()).Player);
    }

    [Fact]
    public void The_Face_of_Boe_casts_a_suspend_spell_for_its_suspend_cost()
    {
        var game = Start(new Do("P0"));
        var face = Put(game, "The Face of Boe");
        var (vision, bolt) = (Put(game, "Ancestral Vision", P0, Zone.Hand), Put(game, "Lightning Bolt", P0, Zone.Hand));
        Pool(game, "{U}");
        game.Take(Assert.Single(Abilities(game, face)), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, vision));
        Assert.Equal(Zone.Hand, In(game, bolt));
        Assert.Equal(0, game.P0().Pool.Total);
        Assert.Equal(4, Hand(game));
    }

    [Fact]
    public void Valki_exiles_a_revealed_creature_card_and_becomes_it_for_its_mana_value()
    {
        var game = Start(new Do("Shivan Dragon", number: 6));
        var dragon = Put(game, "Shivan Dragon", P1, Zone.Hand);
        var valki = Put(game, "Valki, God of Lies // Tibalt, Cosmic Impostor", P0, Zone.Hand);
        Pool(game, "{1}{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == valki), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dragon));
        Use(game, valki);
        Assert.Equal("5/5", PT(game, valki));
        Assert.Equal("Shivan Dragon", game.State.Object(valki).Card.Name);
        Dies(game, valki);
        Assert.Equal(Zone.Hand, In(game, dragon));
    }

    [Fact]
    public void Frodo_becomes_a_scout_and_then_a_rogue_the_Ring_tempts()
    {
        var game = Start();
        var it = Put(game, "Frodo, Sauron's Bane");
        Use(game, it, "{B}{B}{B}");
        Assert.DoesNotContain("Rogue", Now(game, it).Subtypes);
        Use(game, it, "{W/B}{W/B}");
        Assert.Equal("2/3", PT(game, it));
        Assert.True(Has(game, it, "Lifelink"));
        Use(game, it, "{B}{B}{B}");
        Assert.Contains("Rogue", Now(game, it).Subtypes);
        for (var i = 0; i < 4; i++)
            Hit(game, it, P1, 1);
        Assert.Equal(4, game.Log.OfType<RingTempted>().Count());
        Assert.DoesNotContain(P1, game.State.Players.Where(x => x.Lost).Select(x => x.Id));
        Hit(game, it, P1, 1);
        Assert.True(game.State.Player(P1).Lost);
    }

    [Fact]
    public void Frontline_Medic_counters_a_spell_with_X_unless_three_is_paid_and_no_other()
    {
        var game = Start(null, new Do("P0"));
        var medic = Put(game, "Frontline Medic");
        Next(game, P1);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.Empty(Abilities(game, medic));
        Settle(game);
        var life = Life(game);
        var blaze = Put(game, "Blaze", P1, Zone.Hand);
        Pool(game, "{R}{R}{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == blaze), P1);
        game.Take(Assert.Single(Abilities(game, medic)), P0);
        Settle(game);
        Assert.Equal(life, Life(game));
        Assert.Equal("Graveyard,Graveyard", Zones(game, medic, blaze));
    }

    [Theory]
    [InlineData("Quicksilver Dragon", "{U}")]
    [InlineData("Silver Wyvern", "{U}")]
    public void Quicksilver_Dragon_and_Silver_Wyvern_send_a_spell_on_to_another_creature(string name, string cost)
    {
        var game = Start(new Do("Test Bear"), new Do(name));
        var it = Put(game, name);
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, it, cost);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, bear));
        Assert.Equal(0, game.State.Object(it).Damage);
    }

    [Fact]
    public void Spellskite_draws_a_spell_to_itself_if_it_may_be_its_target()
    {
        var game = Start(null, new Do("Test Bear"));
        var kite = Put(game, "Spellskite");
        var bear = Put(game, Bear, P0);
        Next(game, P1);
        Cast(game, "Shock", P1, settle: false);
        Use(game, kite);
        Assert.Equal((0, 2), (game.State.Object(bear).Damage, game.State.Object(kite).Damage));
        // Terror can't be aimed at an artifact creature: nothing changes.
        Cast(game, "Terror", P1, settle: false);
        Use(game, kite);
        Assert.Equal("Graveyard,Battlefield", Zones(game, bear, kite));
    }

    [Fact]
    public void Magewrights_Stone_untaps_only_a_creature_with_a_tap_ability()
    {
        var game = Start(new Do("Prodigal Sorcerer|Test Bear"));
        var stone = Put(game, "Magewright's Stone");
        var bear = Put(game, Bear, P0);
        game.Emit(new Tapped(bear));
        Assert.False(Offered(game, stone, "{1}"));
        var pinger = Put(game, "Prodigal Sorcerer");
        game.Emit(new Tapped(pinger));
        Pay(game, stone, "{1}{T}");
        Assert.True(Tapped(game, bear));
        Assert.False(Tapped(game, pinger));
    }

    [Fact]
    public void Smoke_Teller_looks_at_a_face_down_creature()
    {
        var game = Start();
        var teller = Put(game, "Smoke Teller");
        var hidden = Put(game, "Battering Craghorn", P1);
        Mana(game);
        Assert.Empty(Abilities(game, teller));
        game.Emit(new TurnedFace(hidden, true));
        Use(game, teller);
        Assert.Contains(game.Log, x => x is Revealed { To: { } seer } seen && seer == P0 && seen.Objects.Contains(hidden));
    }

    [Fact]
    public void Errant_copies_a_spell_that_wasnt_cast()
    {
        var game = Start(new Do("P1"));
        var errant = Put(game, "Errant, Street Artist");
        Cast(game, "Lightning Bolt", settle: false);
        Mana(game);
        Assert.Empty(Abilities(game, errant));
        Cast(game, "Twincast", settle: false);
        ResolveTop(game);
        Use(game, errant);
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Sorrows_Path_swaps_two_blockers_and_hurts_its_side()
    {
        var game = Start(new Do("First|Second"));
        var path = Put(game, "Sorrow's Path");
        var (big, small) = (Put(game, Creature("Big", 5, 9), P0), Put(game, Creature("Small", 1, 9), P0));
        var (first, second) = (Put(game, Creature("First", 1, 8), P1), Put(game, Creature("Second", 1, 8), P1));
        Combat(game, Step.DeclareAttackers, [big, small]);
        Assert.Empty(Abilities(game, path));
        Combat(game, Step.DeclareBlockers, [big, small], (first, big), (second, small));
        Use(game, path);
        // Tapped, it deals 2 to its controller and each creature they control.
        Assert.Equal(18, Life(game));
        Assert.Equal((2, 2), (game.State.Object(big).Damage, game.State.Object(small).Damage));
        Combat(game, Step.CombatDamage, [big, small]);
        Assert.Equal((1, 5), (game.State.Object(first).Damage, game.State.Object(second).Damage));
    }

    [Fact]
    public void Portent_Tracker_winds_a_battle_down_or_up()
    {
        var game = Start(new Do("Invasion of Zendikar // Awakened Skyclave|Forest"));
        var tracker = Put(game, "Portent Tracker");
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Use(game, tracker, "untap");
        Assert.False(Tapped(game, land));
        game.Emit(new Untapped(tracker));
        var siege = Put(game, "Invasion of Zendikar // Awakened Skyclave");
        // Its protector is an opponent: a defense counter less.
        var had = Counters(game, siege, "defense");
        Assert.True(had > 0);
        Use(game, tracker, "battle");
        Assert.Equal(had - 1, Counters(game, siege, "defense"));
    }

    [Fact]
    public void The_Animus_makes_a_legend_into_one_remembered_until_your_next_turn()
    {
        var game = Start(new Do("Jhoira of the Ghitu|Linessa, Zephyr Mage"));
        var animus = Put(game, "The Animus");
        var dead = Put(game, "Jhoira of the Ghitu", P1, Zone.Graveyard);
        Assert.Empty(Abilities(game, animus));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dead));
        Assert.Equal(1, Counters(game, dead, "memory"));
        Assert.Empty(Abilities(game, animus));
        var legend = Put(game, "Linessa, Zephyr Mage");
        Next(game, P0);
        Pay(game, animus, "{T}");
        Assert.Equal("Jhoira of the Ghitu", game.State.Object(legend).Card.Name);
        Next(game, P1);
        Assert.Equal("Jhoira of the Ghitu", game.State.Object(legend).Card.Name);
        Next(game, P0);
        Settle(game);
        Assert.Equal("Linessa, Zephyr Mage", game.State.Object(legend).Card.Name);
    }

    [Theory]
    [InlineData("Marina Vendrell")]
    [InlineData("Keys to the House")]
    public void Marina_and_the_Keys_unlock_a_door_of_a_room_and_lock_one(string name)
    {
        var game = Start(new Do("Unholy Annex // Ritual Chamber", says: "unlock"));
        var it = Put(game, name);
        var room = Put(game, "Unholy Annex // Ritual Chamber");
        game.Emit(new ChoiceRecorded(room, "Doors", "Front"));
        Use(game, it, "door");
        Assert.Equal("6/6", PT(game, Assert.Single(Tokens(game)).Id));
        Assert.Equal(name == "Keys to the House" ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        // Both open: one can only be locked.
        var again = Put(game, name);
        Use(game, again, "door");
        Assert.Equal(1, Game.UnlockedDoorsOf(game.State.Object(room)));
    }

    [Fact]
    public void Baron_Zemo_copies_black_cards_with_fifteen_black_symbols_and_casts_up_to_three()
    {
        var game = Start(new Do("P1"));
        var zemo = Put(game, "Baron Helmut Zemo");
        var few = Enumerable.Range(0, 4).Select(_ => Put(game, Thing("Black Thing", "{B}{B}{B}", "Creature"), P0, Zone.Graveyard)).ToList();
        Attack(game, zemo);
        Assert.Empty(Abilities(game, zemo));
        few.Add(Put(game, Thing("Black Thing", "{B}{B}{B}", "Creature"), P0, Zone.Graveyard));
        Use(game, zemo, "boast");
        Assert.All(few, x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.Equal(3, On(game, "Black Thing"));
        Assert.Empty(Abilities(game, zemo));
    }

    [Fact]
    public void Karn_Scion_exiles_a_card_with_silver_and_takes_it_back()
    {
        var game = Start(null, new Do(says: "Shock"));
        var karn = Enter(game, "Karn, Scion of Urza");
        var (shock, bolt) = (Top(game, "Shock"), Top(game, "Lightning Bolt"));
        Use(game, karn, "reveal the top two");
        var (held, silver) = In(game, shock) == Zone.Hand ? (shock, bolt) : (bolt, shock);
        Assert.Equal("Hand,Exile", Zones(game, held, silver));
        Assert.Equal(1, Counters(game, silver, "silver"));
        var other = Put(game, "Opt", P0, Zone.Exile);
        Next(game, P0);
        Use(game, karn, "silver counter on it from exile");
        Assert.Equal("Hand,Exile", Zones(game, silver, other));
        Next(game, P0);
        Use(game, karn, "construct");
        Assert.Equal("1/1", PT(game, Assert.Single(Tokens(game)).Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Karn_the_Great_Creator_fetches_an_artifact_from_outside_or_from_exile(bool exiled)
    {
        var game = Start(new Do("Ornithopter", says: "Ornithopter"));
        var karn = Enter(game, "Karn, the Great Creator");
        var it = exiled ? Put(game, "Ornithopter", P0, Zone.Exile) : Outside(game, "Ornithopter");
        var shock = exiled ? Put(game, "Shock", P0, Zone.Exile) : Outside(game, "Shock");
        Use(game, karn, "outside");
        Assert.Equal(Zone.Hand, In(game, it));
        Assert.NotEqual(Zone.Hand, In(game, shock));
        // Their artifacts' abilities can't be used, a mana ability neither; yours can.
        var (theirs, mine) = (Put(game, "Rod of Ruin", P1), Put(game, "Rod of Ruin"));
        Mana(game); Mana(game, 4, P1);
        Assert.Empty(Abilities(game, theirs, P1));
        Assert.Single(Abilities(game, mine));
    }

    [Fact]
    public void Nebuchadnezzar_takes_every_card_of_the_named_name_revealed()
    {
        var game = Start(new Names("Shock", new Do("P1", number: 3)));
        game.CardNamed = Named;
        var it = Put(game, "Nebuchadnezzar");
        foreach (var name in new[] { "Shock", "Shock", "Opt" })
            Put(game, name, P1, Zone.Hand);
        Pool(game, "{3}");
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Settle(game);
        Assert.Equal(1, Hand(game, P1));
        game.Emit(new Untapped(it));
        Next(game, P1);
        Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Parallax_Inhibitor_adds_a_fade_counter_to_what_has_fading()
    {
        var game = Start();
        var it = Put(game, "Parallax Inhibitor");
        var (wave, theirs, bear) = (Put(game, "Parallax Wave"), Put(game, "Parallax Wave", P1), Put(game, Bear, P0));
        Settle(game);
        var (had, others) = (Counters(game, wave, "fade"), Counters(game, theirs, "fade"));
        Pay(game, it, "{1}{T}");
        Assert.Equal((had + 1, others, 0), (Counters(game, wave, "fade"), Counters(game, theirs, "fade"), Counters(game, bear, "fade")));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Plague_Nurse_adds_to_the_toxic_of_others_until_end_of_turn()
    {
        var game = Start();
        var nurse = Put(game, "Plague Nurse");
        var (toxic, plain) = (Put(game, "Bloodroot Apothecary"), Put(game, Bear, P0));
        Pay(game, nurse, "{2}{G}");
        Assert.False(Offered(game, nurse, "{2}{G}"));
        Hit(game, toxic, P1, 1);
        Assert.Equal(3, game.State.Player(P1).Poison);
        Hit(game, nurse, P1, 1);
        Assert.Equal(5, game.State.Player(P1).Poison);
        Hit(game, plain, P1, 1);
        Assert.Equal(5, game.State.Player(P1).Poison);
        Next(game, P0);
        Hit(game, toxic, P1, 1);
        Assert.Equal(7, game.State.Player(P1).Poison);
    }

    [Fact]
    public void Serpents_Soul_Jar_keeps_dead_Elves_to_be_cast()
    {
        var game = Start();
        var jar = Put(game, "Serpent's Soul-Jar");
        var (elf, bear) = (Put(game, "Llanowar Elves"), Put(game, Bear, P0));
        Dies(game, elf);
        Dies(game, bear);
        Assert.Equal("Exile,Graveyard", Zones(game, elf, bear));
        Assert.False(CanCast(game, elf));
        Pool(game, "");
        Pay(game, jar, "{T}");
        Assert.Equal(18, Life(game));
        Assert.True(CanCast(game, elf));
        Next(game, P0);
        Assert.False(CanCast(game, elf));
    }

    [Fact]
    public void Teyo_draws_for_two_and_his_chosen_direction_is_the_one_opponents()
    {
        var game = Start(new Do("P1"));
        var teyo = Enter(game, "Teyo, Geometric Tactician");
        var wall = Assert.Single(Tokens(game)).Id;
        Assert.Equal("0/4", PT(game, wall));
        Assert.True(Has(game, wall, "Flying") && Has(game, wall, "Defender"));
        Use(game, teyo, "each draw");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Next(game, P0);
        Use(game, teyo, "left or right");
        // Of two players each is the other's nearest opponent either way: the attack goes on as always.
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        Fight(game, [bear]);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("The Sixth Doctor", true)]
    [InlineData("Storm Crow", false)]
    public void Trenzalore_Clocktower_renews_the_hand_with_twelve_time_counters_and_a_Time_Lord(string companion, bool offered)
    {
        var game = Start();
        var tower = Put(game, "Trenzalore Clocktower");
        var (held, dead) = (Put(game, "Shock", P0, Zone.Hand), Put(game, "Opt", P0, Zone.Graveyard));
        Put(game, companion);
        Count(game, tower, "time", 11);
        Assert.False(Offered(game, tower, "{1}{U}", "twelve"));
        Count(game, tower, "time", 1);
        Assert.Equal(offered, Offered(game, tower, "{1}{U}", "twelve"));
        if (!offered)
            return;
        var library = Library(game);
        Pay(game, tower, "{1}{U}{T}", "twelve");
        Assert.Equal(Zone.Exile, In(game, tower));
        Assert.Equal(7, Hand(game));
        Assert.Equal(library + 2 - 7, Library(game));
        Assert.DoesNotContain(Zone.Graveyard, new[] { In(game, held), In(game, dead) });
    }

    [Fact]
    public void Ugins_Labyrinth_returns_its_imprinted_card_and_taps_for_two_while_it_has_one()
    {
        var game = Start(new Do("Emrakul, the Promised End"));
        var (big, small) = (Put(game, "Emrakul, the Promised End", P0, Zone.Hand), Put(game, "Ornithopter", P0, Zone.Hand));
        var land = PlayLand(game, "Ugin's Labyrinth");
        Assert.Equal("Exile,Hand", Zones(game, big, small));
        var two = Put(game, Thing("Two", "{2}", "Artifact"), P0, Zone.Hand);
        Assert.True(Castable(game, two, ""));
        Use(game, land, "return");
        Assert.Equal(Zone.Hand, In(game, big));
        game.Emit(new Untapped(land));
        Assert.False(Castable(game, two, ""));
        Assert.True(Castable(game, two, "{1}"));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void Damping_Engine_stops_the_one_with_more_permanents_until_it_sacrifices_one(int theirs, bool stopped)
    {
        var game = Start(new Do("Forest"));
        var engine = Put(game, "Damping Engine");
        for (var i = 0; i < 4; i++)
            Put(game, "Forest");
        for (var i = 0; i < theirs; i++)
            Put(game, "Plains", P1);
        var (bear, bolt, land) = (Put(game, "Storm Crow", P0, Zone.Hand), Put(game, "Lightning Bolt", P0, Zone.Hand), Put(game, "Forest", P0, Zone.Hand));
        Assert.Equal((!stopped, true, !stopped), (CanCast(game, bear), CanCast(game, bolt), CanCast(game, land)));
        if (!stopped)
            return;
        game.Take(Assert.Single(Abilities(game, engine)), P0);
        Settle(game);
        Assert.Equal(3, On(game, "Forest"));
        for (var i = 0; i < 3; i++)
            Put(game, "Forest");
        Assert.True(CanCast(game, bear) && CanCast(game, land));
        Next(game, P0);
        Assert.False(CanCast(game, bear));
    }

    [Theory]
    [InlineData("Dementia Sliver", "Shock", true)]
    [InlineData("Dementia Sliver", "Opt", false)]
    [InlineData("Diviner's Lockbox", "Shock", true)]
    [InlineData("Diviner's Lockbox", "Opt", false)]
    public void Dementia_Sliver_and_Diviners_Lockbox_name_the_card(string name, string said, bool right)
    {
        var game = Start(new Names(said, new Do("P1")));
        game.CardNamed = Named;
        var it = Put(game, name);
        var card = name == "Dementia Sliver" ? Put(game, "Shock", P1, Zone.Hand) : Top(game, "Shock");
        Use(game, it);
        if (name == "Dementia Sliver")
            Assert.Equal(right ? Zone.Graveyard : Zone.Hand, In(game, card));
        else
            Assert.Equal((right ? 3 : 0, right ? Zone.Graveyard : Zone.Battlefield), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Uthros_makes_a_blue_for_each_artifact_once_twelve_counters_are_on_it()
    {
        var game = Start();
        var land = Put(game, "Uthros, Titanic Godcore");
        for (var i = 0; i < 3; i++)
            Put(game, "Ornithopter");
        game.Emit(new Untapped(land));
        Count(game, land, "charge", 11);
        Assert.False(Offered(game, land, "{U}", "{U}, {T}"));
        Count(game, land, "charge", 1);
        Pool(game, "{U}");
        game.Take(Abilities(game, land).First(x => x.Text.Contains("for each", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(3, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("Giant Growth", true)]
    [InlineData("Lightning Bolt", false)]
    public void Orvar_copies_another_permanent_of_yours_that_a_spell_targets(string spell, bool copied)
    {
        var game = Start(new Do("Storm Crow|P1"));
        Put(game, "Orvar, the All-Form");
        if (copied)
            Put(game, "Storm Crow");
        Cast(game, spell);
        Assert.Equal(copied ? 2 : 0, On(game, "Storm Crow"));
    }

    [Fact]
    public void Orvar_discarded_by_an_opponent_copies_a_permanent()
    {
        var game = Start(new Do("Storm Crow"), new Do("P0"));
        Put(game, "Storm Crow", P1);
        var orvar = Put(game, "Orvar, the All-Form", P0, Zone.Hand);
        Next(game, P1);
        Cast(game, "Mind Rot", P1);
        Assert.Equal(Zone.Graveyard, In(game, orvar));
        Assert.Equal((1, 1), (On(game, "Storm Crow"), On(game, "Storm Crow", P1)));
    }

    [Theory]
    [InlineData(true, 17, 16)]
    [InlineData(false, 20, 20)]
    public void Parnesse_taxes_what_is_aimed_at_you_four_life(bool pays, int life, int theirs)
    {
        var game = Start(null, new Do("P0", yes: pays));
        Put(game, "Parnesse, the Subtle Brush");
        Next(game, P1);
        // Paid, it resolves and deals its 3; not paid, it is countered.
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Parnesse_lets_an_opponent_copy_the_spell_you_copied()
    {
        var game = Start(new Do("P1|Lightning Bolt"), new Do("P0"));
        Put(game, "Parnesse, the Subtle Brush");
        Cast(game, "Lightning Bolt", settle: false);
        Cast(game, "Twincast");
        // (The opponent's copy is aimed at Parnesse's player, and taxed in turn: 4 life paid.)
        Assert.Equal((17, 20 - 3 - 3 - 4), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void The_Twelfth_Doctor_gives_demonstrate_to_the_first_spell_from_elsewhere_and_grows_for_copies()
    {
        var game = Start(new Do("P1"));
        var doctor = Put(game, "The Twelfth Doctor");
        Cast(game, "Lightning Bolt");
        Assert.Equal((17, 0), (Life(game, P1), Counters(game, doctor)));
        var looting = Put(game, "Faithless Looting", P0, Zone.Graveyard);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == looting), P0);
        Settle(game);
        Assert.Equal(1, Counters(game, doctor));
        Assert.Contains(game.Log, x => x is Drew { Player.Value: 1 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mirrodin_Besieged_makes_Myr_or_loots_toward_fifteen_artifacts(bool phyrexian)
    {
        var game = Start(new Do("P1", says: phyrexian ? "Phyrexian" : "Mirran"));
        Cast(game, "Mirrodin Besieged");
        Cast(game, "Ornithopter");
        Assert.Equal(phyrexian ? 0 : 1, Tokens(game).Count);
        for (var i = 0; i < 14; i++)
            Put(game, "Ornithopter", P0, Zone.Graveyard);
        Begin(game, Step.End);
        Settle(game);
        Assert.False(game.State.Player(P1).Lost);
        Assert.Equal(phyrexian ? 1 : 0, game.Log.OfType<Drew>().Count());
        Put(game, "Ornithopter", P0, Zone.Graveyard);
        Next(game, P0, Step.End);
        Settle(game);
        Assert.Equal(phyrexian, game.State.Player(P1).Lost);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Phenomenon_Investigators_believe_or_doubt(bool doubt)
    {
        var game = Start(new Do("Storm Crow", says: doubt ? "Doubt" : "Believe"));
        Cast(game, "Phenomenon Investigators");
        var (crow, bear) = (Put(game, "Storm Crow"), Put(game, Bear, P0));
        Dies(game, bear);
        Assert.Equal(doubt ? 0 : 1, Tokens(game).Count);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(doubt ? Zone.Hand : Zone.Battlefield, In(game, crow));
        Assert.Equal(doubt ? 2 : 0, Hand(game));
    }

    [Fact]
    public void Battlemages_Bracers_copy_an_ability_of_the_equipped_creature_for_one()
    {
        var game = Start(new Do("P1"));
        var pinger = Put(game, "Prodigal Sorcerer");
        var bracers = Put(game, "Battlemage's Bracers");
        Use(game, bracers, "equip");
        Assert.Equal(pinger, game.State.Object(bracers).AttachedTo);
        Assert.True(Has(game, pinger, "Haste"));
        var life = Life(game, P1);
        Pool(game, "{1}");
        game.Take(Abilities(game, pinger)[0], P0);
        Settle(game);
        Assert.Equal(life - 2, Life(game, P1));
        Use(game, Put(game, "Anaba Shaman"));
        Assert.Equal(life - 3, Life(game, P1));
    }

    [Fact]
    public void Verrak_pays_the_life_again_to_copy()
    {
        var game = Start(new Do("P1"));
        Put(game, "Verrak, Warped Sengir");
        var (heart, pinger) = (Put(game, "Glass-Cast Heart"), Put(game, "Prodigal Sorcerer"));
        Use(game, pinger);
        Assert.Equal(19, Life(game, P1));
        Use(game, heart, "pay 1 life");
        Assert.Equal((18, 2), (Life(game), Tokens(game).Count));
    }

    [Fact]
    public void Ashnod_copies_an_ability_a_permanent_was_sacrificed_for()
    {
        var game = Start(new Do("P1"));
        Put(game, "Ashnod the Uncaring");
        Use(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal(19, Life(game, P1));
        var (seal, fireworks) = (Put(game, "Seal of Fire"), Put(game, "Pyrite Spellbomb"));
        Use(game, fireworks, "damage");
        Assert.Equal(15, Life(game, P1));
        // (An enchantment's ability isn't copied.)
        Use(game, seal);
        Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Custodi_Soulcaller_returns_a_creature_of_mana_value_one_for_one_player_attacked()
    {
        var game = Start(new Do("Shivan Dragon|Storm Crow|Llanowar Elves"));
        var (crow, elf) = (Put(game, "Storm Crow", P0, Zone.Graveyard), Put(game, "Llanowar Elves", P0, Zone.Graveyard));
        var it = Put(game, "Custodi Soulcaller");
        var power = Now(game, it).Power;
        Attack(game, it);
        Assert.Equal("Graveyard,Battlefield", Zones(game, crow, elf));
        Assert.Equal(power + 1, Now(game, it).Power);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brimaz_incubates_and_proliferates_after_a_Phyrexian_died(bool phyrexian)
    {
        var game = Start();
        Put(game, "Brimaz, Blight of Oreskos");
        Cast(game, Creature("Golem", 3, 3, "Golem", "{3}") with { Types = ["Artifact", "Creature"] });
        var incubator = Assert.Single(Tokens(game)).Id;
        Assert.Equal(3, Counters(game, incubator));
        var body = Put(game, Creature("Body", 1, 1, phyrexian ? "Phyrexian" : "Bear"), P0);
        Dies(game, body);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(phyrexian ? 4 : 3, Counters(game, incubator));
    }

    [Theory]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 2)]
    [InlineData(false, false, 0)]
    public void Lasting_Tarfire_deals_two_if_you_put_a_counter_on_a_creature(bool counter, bool theirTurn, int damage)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Lasting Tarfire");
        Put(game, Bear, P0);
        if (theirTurn)
            Next(game, P1);
        if (counter)
            Cast(game, "Burst of Strength");
        Begin(game, Step.End, game.State.ActivePlayer);
        Settle(game);
        Assert.Equal(20 - damage, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wolverine_doubles_his_damage_and_grows_for_hurting_a_creature(bool creature)
    {
        var game = Start();
        var it = Put(game, "Wolverine, Best There Is");
        var wall = Put(game, Creature("Wall", 0, 20), P1);
        if (creature)
            Hit(game, it, wall, 3);
        else
            Hit(game, it, P1, 3);
        Assert.Equal(6, creature ? game.State.Object(wall).Damage : 20 - Life(game, P1));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(creature ? 1 : 0, Counters(game, it));
        Pay(game, it, "{1}{G}");
        game.Destroy(it);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Belltower_Sphinx_mills_the_sources_controller_as_much()
    {
        var game = Start();
        var sphinx = Put(game, "Belltower Sphinx");
        var bear = Put(game, Bear, P1);
        var (mine, theirs) = (Library(game), Library(game, P1));
        Hit(game, bear, sphinx, 4);
        Assert.Equal((mine, theirs - 4), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Skophos_Maze_Warden_fights_what_the_Labyrinth_targets()
    {
        var game = Start(new Do("Foe"));
        var (warden, maze) = (Put(game, "Skophos Maze-Warden"), Put(game, "Labyrinth of Skophos"));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Next(game, P1);
        Attack(game, foe);
        Use(game, maze, "remove");
        Assert.Equal(Now(game, warden).Power, game.State.Object(foe).Damage);
        Assert.Equal(1, game.State.Object(warden).Damage);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Admiral_Beckett_Brass_takes_a_permanent_after_three_Pirates_hit(int pirates, bool takes)
    {
        var game = Start();
        Put(game, "Admiral Beckett Brass");
        var theirs = Put(game, "Ornithopter", P1);
        for (var i = 0; i < pirates; i++)
        {
            var pirate = Put(game, Creature("Pirate", 1, 1, "Pirate"), P0);
            Assert.Equal("2/2", PT(game, pirate));
            Hit(game, pirate, P1, 1);
        }
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(takes ? P0 : P1, game.State.Object(theirs).Controller);
    }

    [Theory]
    [InlineData("Storm Crow", Zone.Hand)]
    [InlineData("Shock", Zone.Graveyard)]
    public void Krovikan_Horror_returns_with_a_creature_card_directly_above_it(string above, Zone zone)
    {
        var game = Start();
        var horror = Put(game, "Krovikan Horror", P0, Zone.Graveyard);
        Put(game, above, P0, Zone.Graveyard);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(zone, In(game, horror));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Demonic_Rising_makes_a_Demon_beside_exactly_one_creature(int creatures, int demons)
    {
        var game = Start();
        Put(game, "Demonic Rising");
        for (var i = 0; i < creatures; i++)
            Put(game, Bear, P0);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(demons, Tokens(game).Count(x => PT(game, x.Id) == "5/5" && Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(29, 20)]
    [InlineData(30, 10)]
    public void Lux_Artillery_fires_at_thirty_counters(int counters, int life)
    {
        var game = Start();
        Put(game, "Lux Artillery");
        Count(game, Put(game, Bear, P0), "+1/+1", 10);
        Count(game, Put(game, "Ornithopter"), "charge", counters - 10);
        Count(game, Put(game, Bear, P1), "+1/+1", 10);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Lux_Artillery_gives_an_artifact_creature_sunburst()
    {
        var game = Start();
        Put(game, "Lux Artillery");
        var golem = Put(game, Creature("Golem", 1, 1, "Golem", "{3}") with { Types = ["Artifact", "Creature"] }, P0, Zone.Hand);
        Pool(game, "{W}{U}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == golem), P0);
        Settle(game);
        Assert.Equal("4/4", PT(game, golem));
    }

    [Fact]
    public void Colfenors_Urn_returns_three_big_creatures_at_the_end()
    {
        var game = Start();
        var urn = Put(game, "Colfenor's Urn");
        var big = Enumerable.Range(0, 3).Select(_ => Put(game, Creature("Big", 1, 4), P0)).ToList();
        var small = Put(game, Bear, P0);
        Dies(game, small);
        Dies(game, big[0]);
        Dies(game, big[1]);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal("Battlefield,Graveyard,Exile,Exile,Battlefield", Zones(game, urn, small, big[0], big[1], big[2]));
        Dies(game, big[2]);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, urn, small, big[0], big[1], big[2]));
    }

    [Fact]
    public void Krovikan_Vampire_takes_what_it_killed_for_as_long_as_it_is_yours()
    {
        var game = Start();
        var vampire = Put(game, "Krovikan Vampire");
        var (bear, other) = (Put(game, Bear, P1), Put(game, Bear, P1));
        Hit(game, vampire, bear, 3);
        Dies(game, other);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, bear, other));
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Dies(game, vampire);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Kitsune_Mystic_flips_with_two_Auras_and_moves_them(int auras, bool flips)
    {
        var game = Start(new Do("Kitsune Mystic // Autumn-Tail, Kitsune Sage"));
        var fox = Put(game, "Kitsune Mystic // Autumn-Tail, Kitsune Sage");
        var first = Cast(game, "Holy Strength");
        if (auras == 2)
            Cast(game, "Holy Strength");
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(flips, game.State.Object(fox).Card.Name.StartsWith("Autumn"));
        var bear = Put(game, Bear, P0);
        Assert.Equal(flips, Offered(game, fox, "{1}"));
        if (!flips)
            return;
        Use(game, fox);
        Assert.Contains(bear, game.State.Battlefield.Where(x => x.Card.Name == "Holy Strength").Select(x => x.AttachedTo));
    }

    [Fact]
    public void Quicksilver_Fountain_floods_land_after_land_until_all_are_Islands()
    {
        var game = Start(new Do("Forest"), new Do("Plains"));
        Put(game, "Quicksilver Fountain");
        var (mine, theirs, second) = (Put(game, "Forest"), Put(game, "Plains", P1), Put(game, "Plains", P1));
        Next(game, P0, Step.Upkeep);
        Settle(game);
        Assert.Equal("Island", string.Join(",", Now(game, mine).Subtypes));
        Next(game, P1, Step.Upkeep);
        Settle(game);
        Begin(game, Step.End, P1);
        Settle(game);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.CountersOf("flood") == 1));
        Next(game, P1, Step.Upkeep);
        Settle(game);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.CountersOf("flood") == 1));
        Begin(game, Step.End, P1);
        Settle(game);
        Assert.Equal(0, game.State.Battlefield.Count(x => x.CountersOf("flood") == 1));
        Assert.Equal("Forest", string.Join(",", Now(game, mine).Subtypes));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void Rith_makes_a_Dragon_after_excess_damage(int damage, int dragons)
    {
        var game = Start();
        Put(game, "Rith, Liberated Primeval");
        var pinger = Put(game, "Prodigal Sorcerer");
        Hit(game, pinger, Put(game, Bear, P1), damage);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(dragons, Tokens(game).Count(x => PT(game, x.Id) == "4/4"));
    }

    [Fact]
    public void Spiny_Starfish_spawns_for_each_time_it_regenerated()
    {
        var game = Start();
        var fish = Put(game, "Spiny Starfish");
        for (var i = 0; i < 2; i++)
        {
            Pay(game, fish, "{U}");
            game.Destroy(fish);
            Settle(game);
        }
        Assert.Equal(Zone.Battlefield, In(game, fish));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count(x => PT(game, x.Id) == "0/1"));
        Next(game, P1, Step.End);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Barrin_draws_after_a_permanent_came_back_to_your_hand(bool mine, int drawn)
    {
        var game = Start(new Do("Storm Crow"));
        Put(game, "Storm Crow", mine ? P0 : P1);
        Cast(game, "Barrin, Tolarian Archmage");
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(drawn, game.Log.OfType<Drew>().Count());
        Assert.Equal(mine ? 2 : 0, Hand(game));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Gollum_drains_whom_a_Gollum_ever_hit_for_the_life_you_gained(bool hit, int loss)
    {
        var game = Start();
        var gollum = Put(game, "Gollum, Obsessed Stalker");
        if (hit)
            Hit(game, gollum, P1, 1);
        Next(game, P0);
        var life = Life(game, P1);
        game.Emit(new LifeChanged(P0, 4, "test"));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(life - loss, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Lady_of_Otaria_looks_for_Dwarves_after_a_land_died(bool land)
    {
        var game = Start();
        Put(game, "The Lady of Otaria");
        var (dwarf, other) = (Top(game, Creature("Dwarf", 1, 1, "Dwarf")), Top(game, Bear));
        Dies(game, land ? Put(game, "Forest") : Put(game, "Ornithopter"));
        Next(game, P1, Step.End);
        Settle(game);
        Assert.Equal(Zone.Library, In(game, dwarf));
        Dies(game, land ? Put(game, "Forest") : Put(game, "Ornithopter"));
        Begin(game, Step.End, P1);
        Settle(game);
        Assert.Equal(land ? Zone.Hand : Zone.Library, In(game, dwarf));
        Assert.Equal(Zone.Library, In(game, other));
    }

    [Theory]
    [InlineData("Havengul Laboratory // Havengul Mystery")]
    [InlineData("Hawkins National Laboratory // The Upside Down")]
    public void The_Laboratories_transform_after_three_Clues_and_back_when_the_creature_leaves(string name)
    {
        var game = Start(new Do("Shivan Dragon"));
        var lab = Put(game, name);
        var dragon = Put(game, "Shivan Dragon", P0, Zone.Graveyard);
        for (var i = 0; i < 3; i++)
        {
            Use(game, lab, "investigate");
            game.Emit(new Untapped(lab));
            if (i == 2)
            {
                Use(game, Tokens(game)[0].Id);
                Use(game, Tokens(game)[0].Id);
                Begin(game, Step.End);
                Settle(game);
                Assert.Equal(Zone.Graveyard, In(game, dragon));
            }
        }
        Use(game, Tokens(game)[0].Id);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, dragon));
        Assert.True(game.State.Object(lab).Transformed);
        Assert.Equal("B", TapsFor(game, lab).Replace("{", "").Replace("}", ""));
        game.Emit(new Untapped(lab));
        Dies(game, dragon);
        Assert.False(game.State.Object(lab).Transformed);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Briarbridge_Patrol_puts_a_creature_in_after_three_Clues(int clues, bool put)
    {
        var game = Start(new Do("Shivan Dragon"));
        var patrol = Put(game, "Briarbridge Patrol");
        var wall = Put(game, Creature("Wall", 0, 20), P1);
        var dragon = Put(game, "Shivan Dragon", P0, Zone.Hand);
        for (var i = 0; i < clues; i++)
        {
            Hit(game, patrol, wall, 1);
            Use(game, Assert.Single(Tokens(game)).Id);
        }
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(put ? Zone.Battlefield : Zone.Hand, In(game, dragon));
    }

    [Theory]
    [InlineData("Near-Death Experience", 1, true)]
    [InlineData("Near-Death Experience", 2, false)]
    [InlineData("Test of Endurance", 50, true)]
    [InlineData("Test of Endurance", 49, false)]
    public void Near_Death_Experience_and_Test_of_Endurance_win_by_life(string name, int life, bool wins)
    {
        var game = Start();
        Put(game, name);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Next(game, P1, Step.Upkeep);
        Settle(game);
        Assert.False(game.State.Player(P1).Lost);
        Next(game, P0, Step.Upkeep);
        Settle(game);
        Assert.Equal(wins ? P0 : null, game.State.Winner);
    }

    [Theory]
    [InlineData("Revel in Riches", 9, false)]
    [InlineData("Revel in Riches", 10, true)]
    [InlineData("Mortal Combat", 19, false)]
    [InlineData("Mortal Combat", 20, true)]
    [InlineData("Barren Glory", 1, false)]
    [InlineData("Barren Glory", 0, true)]
    public void Revel_in_Riches_Mortal_Combat_and_Barren_Glory_win_by_what_there_is(string name, int count, bool wins)
    {
        var game = Start();
        Put(game, name);
        for (var i = 0; i < count; i++)
            if (name == "Revel in Riches")
                Dies(game, Put(game, Bear, P1));
            else if (name == "Mortal Combat")
                Put(game, Bear, P0, Zone.Graveyard);
            else
                Put(game, "Shock", P0, Zone.Hand);
        Assert.Equal(name == "Revel in Riches" ? count : 0, Tokens(game).Count);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(wins ? P0 : null, game.State.Winner);
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Kami_of_Transience_grows_and_returns_after_an_enchantment_died(bool enchantment, Zone zone)
    {
        var game = Start();
        var kami = Put(game, "Kami of Transience");
        Cast(game, "Glorious Anthem");
        Assert.Equal(1, Counters(game, kami));
        Dies(game, kami);
        Dies(game, enchantment ? game.State.Battlefield.First(x => x.Card.Name == "Glorious Anthem").Id : Put(game, "Ornithopter"));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(zone, In(game, kami));
    }

    [Theory]
    [InlineData("Zombie", true)]
    [InlineData("Bear", false)]
    public void Lost_Monarch_gives_Zombies_afflict_and_digs_after_a_Zombie_hit(string type, bool digs)
    {
        var game = Start(new Do("Storm Crow"));
        Put(game, "Lost Monarch of Ifnir");
        var (body, wall) = (Put(game, Creature("Body", 2, 2, type), P0), Put(game, Creature("Wall", 0, 9), P1));
        var crow = Top(game, "Storm Crow");
        Combat(game, Step.DeclareAttackers, [body]);
        Combat(game, Step.DeclareBlockers, [body], (wall, body));
        Assert.Equal(digs ? 17 : 20, Life(game, P1));
        game.Emit(new CombatEnded());
        Hit(game, body, P1, 2);
        Begin(game, Step.Main2);
        Settle(game);
        Assert.Equal(digs ? Zone.Hand : Zone.Library, In(game, crow));
    }

    [Theory]
    [InlineData(3, 21)]
    [InlineData(4, 20)]
    public void Sheltered_Valley_gains_with_three_lands_or_fewer_and_stands_alone(int lands, int life)
    {
        var game = Start();
        var first = Put(game, "Sheltered Valley");
        var second = PlayLand(game, "Sheltered Valley");
        Assert.Equal("Graveyard,Battlefield", Zones(game, first, second));
        for (var i = 1; i < lands; i++)
            Put(game, "Forest");
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void Goliath_Hatchery_draws_for_toxic_once_corrupted(int poison, int drawn)
    {
        var game = Start();
        Cast(game, "Goliath Hatchery");
        Assert.Equal(2, Tokens(game).Count(x => PT(game, x.Id) == "3/3"));
        game.Emit(new PoisonChanged(P1, poison));
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Darigaaz_hatches_again_after_three_upkeeps()
    {
        var game = Start();
        var dragon = Put(game, "Darigaaz Reincarnated");
        game.Destroy(dragon);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dragon));
        for (var left = 2; left >= 0; left--)
        {
            Assert.Equal(Zone.Exile, In(game, dragon));
            Next(game, P0, Step.Upkeep);
            Settle(game);
            if (left > 0)
                Assert.Equal(left, Counters(game, dragon, "egg"));
        }
        Assert.Equal(Zone.Battlefield, In(game, dragon));
    }

    [Theory]
    [InlineData("Fiery Temper", false)]
    [InlineData("Lightning Bolt", true)]
    public void Anje_untaps_for_a_discarded_card_with_madness(string card, bool tapped)
    {
        var game = Start(new Do("P1", yes: false));
        var anje = Put(game, "Anje Falkenrath");
        Put(game, card, P0, Zone.Hand);
        Pool(game, "");
        game.Take(Abilities(game, anje)[0], P0);
        Settle(game);
        Assert.Equal(1, Hand(game));
        Assert.Equal(tapped, Tapped(game, anje));
    }

    [Fact]
    public void Wedding_Ring_shares_draws_and_life_of_the_others_own_turn()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Wedding Ring");
        Assert.Equal((1, 1), (On(game, "Wedding Ring"), On(game, "Wedding Ring", P1)));
        // In your own turn your draws and life are the other ring's, whose player shares them; theirs are not shared.
        Cast(game, "Opt");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Cast(game, "Opt", P1);
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
        Next(game, P1);
        game.Emit(new LifeChanged(P1, 3, "test"));
        Settle(game);
        Assert.Equal((23, 23), (Life(game), Life(game, P1)));
        // Ceased by leaving.
        Cast(game, "Opt", P1);
        Assert.Equal((2, 3), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Shock", 10)]
    [InlineData("Opt", 20)]
    public void Booby_Trap_springs_as_the_named_card_is_drawn(string named, int life)
    {
        var game = Start(new Names(named, new Do("P1")), new Do());
        game.CardNamed = Named;
        var trap = Cast(game, "Booby Trap");
        Top(game, "Shock", P1);
        Next(game, P1);
        Cast(game, "Divination", P1);
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(life == 10 ? Zone.Graveyard : Zone.Battlefield, In(game, trap));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thijarian_Witness_exiles_what_died_fighting_alone(bool alone)
    {
        var game = Start();
        Put(game, "Thijarian Witness");
        var (bear, other) = (Put(game, Bear, P1), Put(game, Bear, P1));
        Next(game, P1);
        Attack(game, alone ? [bear] : [bear, other]);
        Dies(game, bear);
        Assert.Equal(alone ? Zone.Exile : Zone.Graveyard, In(game, bear));
        Assert.Equal(alone ? 1 : 0, Tokens(game).Count);
    }

    [Fact]
    public void Wild_Pair_finds_a_creature_of_the_same_total_for_one_cast_from_hand()
    {
        var game = Start(new Do("Partner"));
        Put(game, "Wild Pair");
        var (partner, big) = (Top(game, Creature("Partner", 1, 3)), Top(game, Creature("Big", 3, 3)));
        Put(game, Bear, P0);
        Settle(game);
        Assert.Equal(Zone.Library, In(game, partner));
        Cast(game, Bear);
        Assert.Equal("Battlefield,Library", Zones(game, partner, big));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Sacred_Ground_returns_a_land_an_opponent_destroyed(bool theirs, Zone zone)
    {
        var game = Start(new Do("Forest"), new Do("Forest"));
        Put(game, "Sacred Ground");
        var land = Put(game, "Forest");
        if (theirs)
            Next(game, P1);
        Cast(game, "Stone Rain", theirs ? P1 : P0);
        Assert.Equal(zone, In(game, land));
    }

    [Fact]
    public void Bridge_from_Below_makes_Zombies_from_the_graveyard_until_theirs_dies()
    {
        var game = Start();
        var bridge = Put(game, "Bridge from Below", P0, Zone.Graveyard);
        Dies(game, Put(game, Bear, P0));
        var zombie = Assert.Single(Tokens(game)).Id;
        Assert.Equal("2/2", PT(game, zombie));
        Dies(game, zombie);
        Assert.Empty(Tokens(game));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(Zone.Exile, In(game, bridge));
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Unbound_Flourishing_doubles_X_of_a_permanent_and_copies_other_things_with_X()
    {
        var game = Start(new Do("P1", number: 2));
        Put(game, "Unbound Flourishing");
        Cast(game, "Blaze");
        Assert.Equal(16, Life(game, P1));
        var hydra = Cast(game, "Capricopian");
        Assert.Equal(4, Counters(game, hydra));
        Cast(game, "Lightning Bolt");
        Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Vizier_of_the_Anointed_fetches_one_to_embalm_and_draws_for_it()
    {
        var game = Start(new Do("Sacred Cat"));
        var cat = Top(game, "Sacred Cat");
        Cast(game, "Vizier of the Anointed");
        Assert.Equal(Zone.Graveyard, In(game, cat));
        Use(game, cat);
        Assert.Equal(1, Hand(game));
        Assert.Equal(Zone.Exile, In(game, cat));
        Assert.Equal("Sacred Cat", Assert.Single(Tokens(game)).Card.Name);
    }

    [Fact]
    public void Vazi_hands_out_Treasures_and_gains_by_their_use()
    {
        var game = Start(new Do("P1|Test Bear"), new Do("P0"));
        var vazi = Put(game, "Vazi, Keen Negotiator");
        var bear = Put(game, Bear, P0);
        Cast(game, "Strike It Rich");
        Use(game, vazi);
        var theirs = Assert.Single(Tokens(game, P1)).Id;
        Next(game, P1);
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Pool(game, "{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        Assert.Equal((0, 0), (Counters(game, bear), Hand(game)));
        bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Pool(game, "", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs)?.Zone ?? Zone.Graveyard);
        Assert.Equal((1, 1), (Counters(game, bear), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Imprison_counters_a_tap_ability_for_one_or_is_destroyed(bool pays)
    {
        var game = Start(new Do("Prodigal Sorcerer", yes: pays), new Do("P0"));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        var aura = Cast(game, "Imprison");
        Next(game, P1);
        Pool(game, "{1}");
        game.Take(Abilities(game, pinger, P1)[0], P1);
        Settle(game);
        Assert.Equal(pays ? 20 : 19, Life(game));
        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, aura));
    }

    [Theory]
    [InlineData("Assassin", 1)]
    [InlineData("Bear", 0)]
    public void Adrestia_draws_when_an_Assassin_crewed_it(string type, int drawn)
    {
        var game = Start();
        var ship = Put(game, "Adrestia");
        Put(game, Creature("Crew", 2, 2, type), P0);
        Use(game, ship, "crew");
        Attack(game, ship);
        Assert.Equal(drawn, Hand(game));
        Assert.Equal(drawn == 1, Now(game, ship).Subtypes.Contains("Assassin"));
    }

    [Fact]
    public void Coveted_Falcon_gives_permanents_away_to_draw_and_takes_one_back()
    {
        var game = Start(new Do("P1|Test Bear|Ornithopter"));
        var falcon = Put(game, "Coveted Falcon");
        var (bear, thopter) = (Put(game, Bear, P0), Put(game, "Ornithopter"));
        game.Emit(new TurnedFace(falcon, true));
        game.Emit(new TurnedFace(falcon, false));
        Settle(game);
        var given = new[] { bear, thopter, falcon }.Count(x => game.State.Object(x).Controller == P1);
        Assert.Equal((2, 2), (given, Hand(game)));
        Attack(game, falcon);
        Assert.Equal(1, new[] { bear, thopter }.Count(x => game.State.Object(x).Controller == P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Redemptor_Dreadnought_attacks_with_the_power_of_the_exiled_card(bool exiles)
    {
        var game = Start(new Do("Shivan Dragon", yes: exiles));
        var dragon = Put(game, "Shivan Dragon", P0, Zone.Graveyard);
        var it = Put(game, "Redemptor Dreadnought", P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).ToList();
        game.Take(casts[0], P0);
        Settle(game);
        var power = Now(game, it).Power;
        var took = In(game, dragon) == Zone.Exile;
        Assert.Equal(exiles, took);
        Attack(game, it);
        Assert.Equal(power + (took ? 5 : 0), Now(game, it).Power);
    }

    [Theory]
    [InlineData(1, "4/3")]
    [InlineData(2, "2/2")]
    public void Creepy_Puppeteer_moves_the_one_other_attacker(int others, string becomes)
    {
        var game = Start();
        var it = Put(game, "Creepy Puppeteer");
        var bears = Enumerable.Range(0, others).Select(_ => Put(game, Bear, P0)).ToList();
        Attack(game, [it, .. bears]);
        Assert.All(bears, x => Assert.Equal(becomes, PT(game, x)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ravenloft_Adventurer_marks_the_dead_and_drains_after_a_dungeon(bool dungeon)
    {
        var game = Start();
        var it = Put(game, "Ravenloft Adventurer");
        var (one, two) = (Put(game, Bear, P1), Put(game, Bear, P1));
        game.Destroy(one);
        game.Destroy(two);
        Settle(game);
        Assert.Equal("Exile,Exile", Zones(game, one, two));
        Assert.Equal(1, Counters(game, one, "hit"));
        if (dungeon)
            game.Emit(new DungeonCompleted(P0, "Lost Mine of Phandelver"));
        Attack(game, it);
        Assert.Equal(dungeon ? 18 : 20, Life(game, P1));
    }

    [Fact]
    public void Otrimi_returns_a_creature_card_with_mutate()
    {
        var game = Start(new Do("Shivan Dragon|Migratory Greathorn"));
        var it = Put(game, "Otrimi, the Ever-Playful");
        var (horn, dragon) = (Put(game, "Migratory Greathorn", P0, Zone.Graveyard), Put(game, "Shivan Dragon", P0, Zone.Graveyard));
        Hit(game, it, P1, 3);
        Assert.Equal("Hand,Graveyard", Zones(game, horn, dragon));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Phage_loses_for_you_unless_cast_from_hand_and_for_whom_it_hits(bool cast)
    {
        var game = Start();
        var phage = cast ? Cast(game, "Phage the Untouchable") : Enter(game, "Phage the Untouchable");
        Assert.Equal(!cast, game.State.Player(P0).Lost);
        if (!cast)
            return;
        var bear = Put(game, Creature("Wall", 0, 9), P1);
        Pool(game, "");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [phage], (bear, phage));
        Assert.Equal(Zone.Graveyard, In(game, bear));
        Hit(game, phage, P1, 1);
        Assert.True(game.State.Player(P1).Lost);
    }

    [Theory]
    [InlineData("Burning-Eye Zubera", 4)]
    [InlineData("Burning-Eye Zubera", 3)]
    [InlineData("Rushing-Tide Zubera", 4)]
    [InlineData("Rushing-Tide Zubera", 3)]
    public void The_Zuberas_answer_four_damage(string name, int damage)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, name);
        Hit(game, Put(game, Bear, P1), it, damage);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal(damage == 4 && name[0] == 'B' ? 17 : 20, Life(game, P1));
        Assert.Equal(damage == 4 && name[0] == 'R' ? 3 : 0, Hand(game));
    }

    [Fact]
    public void Oft_Nabbed_Goat_is_passed_about_and_its_death_pays_its_owner()
    {
        var game = Start();
        var goat = Put(game, "Oft-Nabbed Goat");
        Mana(game);
        Assert.Empty(Abilities(game, goat));
        Next(game, P1);
        Pool(game, "{1}", P1);
        game.Take(Assert.Single(Abilities(game, goat, P1)), P1);
        Settle(game);
        Assert.Equal((P1, 1, 1), (game.State.Object(goat).Controller, Counters(game, goat, "-1/-1"), Hand(game, P1)));
        Dies(game, goat);
        Assert.Equal((1, 19, 20), (Hand(game), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("Human", 1)]
    [InlineData("Bear", 0)]
    public void Slayers_Plate_leaves_a_Spirit_for_a_Human(string type, int spirits)
    {
        var game = Start();
        var body = Put(game, Creature("Body", 1, 1, type), P0);
        Use(game, Put(game, "Slayer's Plate"), "equip");
        Assert.Equal("5/3", PT(game, body));
        Dies(game, body);
        Assert.Equal(spirits, Tokens(game).Count(x => Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("Ornithopter", 2)]
    [InlineData("Storm Crow", 0)]
    public void Curators_Ward_draws_for_a_historic_permanent(string name, int drawn)
    {
        var game = Start(new Do(name));
        var it = Put(game, name);
        Cast(game, "Curator's Ward");
        Assert.True(Has(game, it, "Hexproof"));
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Horror", Zone.Hand)]
    [InlineData("Bear", Zone.Graveyard)]
    public void Endless_Evil_copies_small_and_returns_for_a_Horror(string type, Zone zone)
    {
        var game = Start(new Do("Body"));
        var body = Put(game, Creature("Body", 4, 4, type), P0);
        var aura = Cast(game, "Endless Evil");
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal("1/1", PT(game, Assert.Single(Tokens(game)).Id));
        Dies(game, body);
        Assert.Equal(zone, In(game, aura));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    public void The_Ozolith_keeps_counters_and_gives_them_on(int counters, bool tokens)
    {
        var game = Start(new Do("Storm Crow"));
        var stone = Put(game, "The Ozolith");
        var bear = Put(game, Bear, P0);
        Count(game, bear, "+1/+1", counters);
        Dies(game, bear);
        Assert.Equal(counters, Counters(game, stone));
        var crow = Put(game, "Storm Crow");
        Begin(game, Step.BeginCombat);
        Settle(game);
        Assert.Equal((0, counters), (Counters(game, stone), Counters(game, crow)));
        Assert.Equal(tokens, counters == 4);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void Might_Makes_Right_takes_a_creature_for_the_greatest_power(int power, bool takes)
    {
        var game = Start();
        Put(game, "Might Makes Right");
        Put(game, Creature("Mine", power, 2), P0);
        var bear = Put(game, Bear, P1);
        game.Emit(new Tapped(bear));
        Begin(game, Step.BeginCombat);
        Settle(game);
        Assert.Equal((takes ? P0 : P1, !takes), (game.State.Object(bear).Controller, Tapped(game, bear)));
        Assert.Equal(takes, Has(game, bear, "Haste"));
        Next(game, P1);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Deep_Sea_Kraken_hurries_for_an_opponents_spells()
    {
        var game = Start();
        var kraken = Put(game, "Deep-Sea Kraken", P0, Zone.Exile);
        Count(game, kraken, "time", 2);
        Cast(game, "Opt");
        Assert.Equal(2, Counters(game, kraken, "time"));
        Cast(game, "Opt", P1);
        Assert.Equal(1, Counters(game, kraken, "time"));
        Cast(game, "Opt", P1);
        Assert.Equal(Zone.Battlefield, In(game, kraken));
    }

    [Fact]
    public void Corrosive_Ooze_destroys_the_Equipment_of_what_it_fights()
    {
        var game = Start();
        var ooze = Put(game, "Corrosive Ooze");
        var body = Put(game, Creature("Body", 1, 9), P1);
        var plate = Put(game, "Slayer's Plate", P1);
        game.Emit(new Attached(plate, body));
        Fight(game, [ooze], (body, ooze));
        Assert.Equal(Zone.Graveyard, In(game, plate));
    }

    [Fact]
    public void Smaug_counts_their_artifacts_and_draws_for_Treasure_mana()
    {
        var game = Start(new Do("P1"));
        Put(game, "Ornithopter", P1);
        Cast(game, "Smaug, Wicked Worm");
        Assert.True(Assert.Single(Tokens(game)).Tapped);
        game.Emit(new Untapped(Tokens(game)[0].Id));
        Pool(game, "{R}");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal((0, 20), (Hand(game), Life(game)));
        bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal((1, 19), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Migratory Greathorn", 1)]
    [InlineData("Storm Crow", 0)]
    public void Pollywog_Symbiote_loots_for_a_creature_with_mutate(string name, int drawn)
    {
        var game = Start();
        Put(game, "Pollywog Symbiote");
        var card = Put(game, name, P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Settle(game);
        Assert.Equal(drawn, game.Log.OfType<Drew>().Count());
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(2, 20)]
    [InlineData(7, 23)]
    public void Ivory_Tower_gains_nothing_for_four_cards_or_fewer(int held, int life)
    {
        var game = Start();
        Put(game, "Ivory Tower");
        for (var i = 0; i < held; i++)
            Put(game, "Shock", P0, Zone.Hand);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Shang_Chi_doubles_his_own_counters_and_powers_up_once_for_less_as_he_enters()
    {
        var game = Start();
        var it = Cast(game, "Shang-Chi, Martial Mentor");
        var cost = game.State.Object(it).Card.ManaCost.ManaValue;
        Assert.False(Offered(game, it, string.Concat(Enumerable.Repeat("{G}", 7 - cost - 1))));
        Pool(game, string.Concat(Enumerable.Repeat("{G}", 7 - cost)));
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Settle(game);
        Assert.Equal(6, Counters(game, it));
        Next(game, P0);
        Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData("charge")]
    [InlineData("+1/+1")]
    public void Animation_Module_adds_a_counter_of_a_kind_that_is_there(string kind)
    {
        var game = Start(new Do("Ornithopter", says: kind));
        var (module, thopter) = (Put(game, "Animation Module"), Put(game, "Ornithopter"));
        Count(game, thopter, kind, 2);
        foreach (var token in Tokens(game))
            Dies(game, token.Id);
        Use(game, module);
        Assert.Equal(3, Counters(game, thopter, kind));
        // A +1/+1 counter put on a permanent of yours: {1} for a Servo.
        Assert.Equal(kind == "+1/+1" ? 1 : 0, Tokens(game).Count);
    }

    [Fact]
    public void Aboleth_Spawn_copies_what_their_creature_triggers_as_it_enters()
    {
        var game = Start(null, new Do("P0"));
        Put(game, "Aboleth Spawn");
        Next(game, P1);
        Cast(game, "Elvish Visionary", P1);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Giant", 3, 1)]
    [InlineData("Giant", 2, 0)]
    [InlineData("Bear", 3, 0)]
    public void Aegar_draws_for_excess_damage_by_a_Giant(string type, int damage, int drawn)
    {
        var game = Start();
        Put(game, "Aegar, the Freezing Flame");
        Hit(game, Put(game, Creature("Hitter", 5, 5, type), P0), Put(game, Bear, P1), damage);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(4, 1, 5)]
    [InlineData(1, 1, 2)]
    public void Attentive_Skywarden_turns_an_Incubator(int counters, int hits, int power)
    {
        var game = Start();
        var it = Put(game, "Attentive Skywarden");
        Put(game, "Brimaz, Blight of Oreskos");
        Cast(game, Creature("Golem", 1, 1, "Golem", $"{{{counters}}}") with { Types = ["Artifact", "Creature"] });
        var egg = Assert.Single(Tokens(game)).Id;
        Assert.DoesNotContain("Creature", Now(game, egg).Types);
        Hit(game, it, P1, hits);
        Assert.Contains("Creature", Now(game, egg).Types);
        Assert.Equal(power - 1, Now(game, egg).Power);
    }

    [Fact]
    public void Brine_Hag_shrinks_for_good_what_hurt_it()
    {
        var game = Start();
        var hag = Put(game, "Brine Hag");
        var (bear, other) = (Put(game, Creature("Big", 5, 5), P1), Put(game, Creature("Big", 5, 5), P1));
        Hit(game, bear, hag, 5);
        Assert.Equal(("0/2", "5/5"), (PT(game, bear), PT(game, other)));
        Next(game, P1);
        Assert.Equal("0/2", PT(game, bear));
    }

    [Fact]
    public void Fastbond_hurts_from_the_second_land_on()
    {
        var game = Start();
        Put(game, "Fastbond");
        PlayLand(game, "Forest");
        Assert.Equal(20, Life(game));
        PlayLand(game, "Forest");
        PlayLand(game, "Forest");
        Assert.Equal(18, Life(game));
        Next(game, P0);
        PlayLand(game, "Forest");
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(1, 18)]
    [InlineData(2, 20)]
    public void Furnace_Punisher_hurts_who_lacks_two_basics(int basics, int life)
    {
        var game = Start();
        Put(game, "Furnace Punisher");
        for (var i = 0; i < basics; i++)
            Put(game, "Plains", P1);
        Next(game, P1, Step.Upkeep);
        Settle(game);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        Next(game, P0, Step.Upkeep);
        Settle(game);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("Gargantos, the Endbringer")]
    [InlineData("Grenzo's Ruffians")]
    [InlineData("Hydra Omnivore")]
    public void Each_other_opponent_is_nobody_with_two_players(string name)
    {
        var game = Start();
        Hit(game, Put(game, name), P1, 3);
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Ghostly_Keybearer_opens_the_locked_door()
    {
        var game = Start(new Do("Unholy Annex // Ritual Chamber"));
        var it = Put(game, "Ghostly Keybearer");
        var room = Put(game, "Unholy Annex // Ritual Chamber");
        game.Emit(new ChoiceRecorded(room, "Doors", "Front"));
        Hit(game, it, P1, 3);
        Assert.Equal(2, Game.UnlockedDoorsOf(game.State.Object(room)));
        Assert.Equal("6/6", PT(game, Assert.Single(Tokens(game)).Id));
    }

    [Theory]
    [InlineData("Shock", true)]
    [InlineData("Storm Crow", false)]
    public void God_Eternal_Kefnet_copies_the_first_card_drawn_if_it_is_an_instant(string card, bool copies)
    {
        var game = Start(new Do("P1"));
        Put(game, "God-Eternal Kefnet");
        Next(game, P0);
        var top = Top(game, card);
        Mana(game);
        game.Emit(new StepBegan(Step.Draw, P0));
        typeof(Game).GetMethods(Hidden | System.Reflection.BindingFlags.Public).First(x => x.Name == "Draw" && x.GetParameters().Length >= 2).Invoke(game, [P0, 1, .. typeof(Game).GetMethods(Hidden | System.Reflection.BindingFlags.Public).First(x => x.Name == "Draw" && x.GetParameters().Length >= 2).GetParameters().Skip(2).Select(x => x.DefaultValue)]);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, top));
        Assert.Equal(copies ? 18 : 20, Life(game, P1));
    }

    [Fact]
    public void Grothama_is_fought_by_attackers_and_pays_cards_for_the_damage()
    {
        var game = Start(null, new Do("Grothama, All-Devouring"));
        var grothama = Put(game, "Grothama, All-Devouring");
        var big = Put(game, Creature("Big", 4, 20), P1);
        Next(game, P1);
        Attack(game, big);
        Assert.Equal(4, game.State.Object(grothama).Damage);
        Hit(game, Put(game, Bear, P0), grothama, 2);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Dies(game, grothama);
        Assert.Equal((2, 4), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Hedge_Shredder_keeps_the_lands_it_mills()
    {
        var game = Start();
        var it = Put(game, "Hedge Shredder");
        var (land, crow) = (Top(game, "Forest"), Top(game, "Storm Crow"));
        Attack(game, it);
        Assert.Equal("Battlefield,Graveyard", Zones(game, land, crow));
        Assert.True(Tapped(game, land));
        // From elsewhere it stays.
        var held = Put(game, "Forest", P0, Zone.Hand);
        Dies(game, held);
        Assert.Equal(Zone.Graveyard, In(game, held));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hedron_Alignment_wins_from_four_zones(bool all)
    {
        var game = Start();
        foreach (var zone in new[] { Zone.Battlefield, Zone.Hand, Zone.Exile, Zone.Graveyard }.Take(all ? 4 : 3))
            Put(game, "Hedron Alignment", P0, zone);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(all ? P0 : null, game.State.Winner);
    }

    [Fact]
    public void Hidden_Stag_wakes_for_their_land_and_sleeps_for_yours()
    {
        var game = Start();
        var it = Put(game, "Hidden Stag");
        PlayLand(game, "Forest");
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        Next(game, P1);
        var land = Put(game, "Plains", P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == land), P1);
        Settle(game);
        Assert.Equal("3/2", PT(game, it));
        Assert.DoesNotContain("Enchantment", Now(game, it).Types);
        Next(game, P0);
        PlayLand(game, "Forest");
        Assert.Equal("Enchantment", string.Join(",", Now(game, it).Types));
    }

    [Theory]
    [InlineData("Storm Crow", "Llanowar Elves", Zone.Battlefield)]
    [InlineData("Storm Crow", "Shivan Dragon", Zone.Graveyard)]
    [InlineData("Llanowar Elves", "Ornithopter", Zone.Graveyard)]
    public void Jackdaw_Savior_returns_a_lesser_creature_for_a_flier(string dies, string back, Zone zone)
    {
        var game = Start(new Do(back));
        Put(game, "Jackdaw Savior");
        var card = Put(game, back, P0, Zone.Graveyard);
        Dies(game, Put(game, dies));
        Assert.Equal(zone, In(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Keldon_Twilight_costs_a_creature_when_nothing_attacked(bool attacked)
    {
        var game = Start();
        Put(game, "Keldon Twilight");
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], null));
        var late = Put(game, Bear, P1);
        if (attacked)
            Fight(game, [bear]);
        Begin(game, Step.End, P1);
        Settle(game);
        Assert.Equal(attacked ? "Battlefield,Battlefield" : "Graveyard,Battlefield", Zones(game, bear, late));
    }

    [Fact]
    public void Legolas_untaps_for_a_scry_once_a_turn_and_counts_the_dead()
    {
        var game = Start();
        var it = Put(game, "Legolas, Counter of Kills");
        game.Emit(new Tapped(it));
        Cast(game, "Opt");
        Assert.False(Tapped(game, it));
        game.Emit(new Tapped(it));
        Cast(game, "Opt");
        Assert.True(Tapped(game, it));
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Light_Paws_finds_a_cheaper_Aura_of_another_name()
    {
        var game = Start(new Do("Light-Paws, Emperor's Voice|Pacifism|Holy Strength"));
        var fox = Put(game, "Light-Paws, Emperor's Voice");
        var (same, other) = (Top(game, "Holy Strength"), Top(game, "Unholy Strength"));
        Cast(game, "Holy Strength");
        Assert.Equal("Library,Battlefield", Zones(game, same, other));
        Assert.Equal(fox, game.State.Object(other).AttachedTo);
    }

    [Fact]
    public void Mana_Web_taps_every_land_that_makes_the_same_mana()
    {
        var game = Start();
        Put(game, "Mana Web");
        var (one, two, other, mine) = (Put(game, "Mountain", P1), Put(game, "Mountain", P1), Put(game, "Island", P1), Put(game, "Mountain"));
        Next(game, P1);
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, "", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal((true, true, false, false), (Tapped(game, one), Tapped(game, two), Tapped(game, other), Tapped(game, mine)));
    }

    [Theory]
    [InlineData("black", "{B}", 3, 3)]
    [InlineData("red", "{B}", 3, 0)]
    public void Mangaras_Equity_returns_the_damage_of_the_chosen_color(string chosen, string cost, int damage, int back)
    {
        var game = Start(new Do(says: chosen));
        Cast(game, "Mangara's Equity");
        var body = Put(game, Creature("Body", 1, 9, cost: cost), P1);
        Hit(game, body, P0, damage);
        Assert.Equal(back, game.State.Object(body).Damage);
        Hit(game, body, Put(game, Creature("White", 2, 2, cost: "{W}"), P0), 1);
        Assert.Equal(back == 0 ? 0 : back + 1, game.State.Object(body).Damage);
        Hit(game, body, Put(game, Bear, P0), 1);
        Assert.Equal(back == 0 ? 0 : back + 1, game.State.Object(body).Damage);
    }

    [Fact]
    public void Maulfist_Revolutionary_adds_one_of_each_kind()
    {
        var game = Start(new Do("Ornithopter"));
        var thopter = Put(game, "Ornithopter");
        Count(game, thopter, "charge", 1);
        Count(game, thopter, "+1/+1", 2);
        var it = Cast(game, "Maulfist Revolutionary");
        Assert.Equal((2, 3), (Counters(game, thopter, "charge"), Counters(game, thopter)));
        Dies(game, it);
        Assert.Equal((3, 4), (Counters(game, thopter, "charge"), Counters(game, thopter)));
    }

    [Fact]
    public void Myr_Servitor_brings_back_all_Servitors()
    {
        var game = Start();
        var (here, mine, theirs) = (Put(game, "Myr Servitor"), Put(game, "Myr Servitor", P0, Zone.Graveyard), Put(game, "Myr Servitor", P1, Zone.Graveyard));
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, here, mine, theirs));
        Assert.Equal(P1, game.State.Object(theirs).Controller);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Mystic_Sanctuary_enters_untapped_beside_three_Islands_and_recalls_a_spell(int islands, bool tapped)
    {
        var game = Start(new Do("Shock"));
        for (var i = 0; i < islands; i++)
            Put(game, "Island");
        var shock = Put(game, "Shock", P0, Zone.Graveyard);
        var land = PlayLand(game, "Mystic Sanctuary");
        Assert.Equal(tapped, Tapped(game, land));
        Assert.Equal(tapped ? Zone.Graveyard : Zone.Library, In(game, shock));
    }

    [Theory]
    [InlineData("Nalfeshnee", Zone.Exile)]
    [InlineData("Melek, Izzet Paragon", Zone.Library)]
    public void Nalfeshnee_and_Melek_copy_what_is_cast_from_their_zone(string name, Zone zone)
    {
        var game = Start(new Do("P1"));
        Put(game, name);
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
        ObjectId bolt;
        if (zone == Zone.Library)
            bolt = Top(game, "Lightning Bolt");
        else
        {
            bolt = Top(game, "Lightning Bolt");
            Cast(game, "Act on Impulse");
        }
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Narcomoeba_comes_from_the_library_alone()
    {
        var game = Start(new Do("P0"));
        var (milled, held) = (Top(game, "Narcomoeba"), Put(game, "Narcomoeba", P0, Zone.Hand));
        Dies(game, held);
        Assert.Equal(Zone.Graveyard, In(game, held));
        Dies(game, milled);
        Assert.Equal(Zone.Battlefield, In(game, milled));
    }

    [Theory]
    [InlineData("Shivan Dragon", 6)]
    [InlineData("Forest", 0)]
    public void Narset_deals_the_mana_value_of_the_nonland_card_discarded(string card, int damage)
    {
        var game = Start(new Do("Wall"));
        var narset = Enter(game, "Narset of the Ancient Way");
        var wall = Put(game, Creature("Wall", 0, 20), P1);
        Top(game, card);
        Use(game, narset, "draw a card");
        Assert.Equal(0, Hand(game));
        Assert.Equal(damage, game.State.Object(wall).Damage);
    }

    [Theory]
    [InlineData("Llanowar Elves", true)]
    [InlineData("Shivan Dragon", false)]
    public void Next_of_Kin_follows_with_a_lesser_creature(string held, bool follows)
    {
        var game = Start(new Do("Test Bear|" + held));
        var bear = Put(game, Bear, P0);
        var aura = Cast(game, "Next of Kin");
        var heir = Put(game, held, P0, Zone.Hand);
        Dies(game, bear);
        Assert.Equal(follows ? Zone.Battlefield : Zone.Hand, In(game, heir));
        Assert.Equal(Zone.Graveyard, In(game, aura));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(follows ? Zone.Battlefield : Zone.Graveyard, In(game, aura));
        if (follows)
            Assert.Equal(heir, game.State.Object(aura).AttachedTo);
    }

    [Fact]
    public void One_with_the_Kami_leaves_Spirits_for_the_power_of_a_modified_creature()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Cast(game, "One with the Kami");
        Dies(game, Put(game, Bear, P0));
        Assert.Empty(Tokens(game));
        var grown = Put(game, Bear, P0);
        Count(game, grown, "+1/+1", 2);
        Dies(game, grown);
        Assert.Equal(4, Tokens(game).Count);
        Dies(game, bear);
        Assert.Equal(6, Tokens(game).Count);
    }

    [Fact]
    public void Paranormal_Analyst_keeps_the_other_card_of_manifest_dread()
    {
        var game = Start();
        Put(game, "Paranormal Analyst");
        var (one, two) = (Top(game, "Storm Crow"), Top(game, "Shock"));
        Cast(game, "Manifest Dread");
        Assert.Equal("Battlefield,Hand", string.Join(",", new[] { In(game, one), In(game, two) }.Order().Select(x => x.ToString()).OrderBy(x => x)));
    }

    [Fact]
    public void Prowling_Geistcatcher_gathers_the_sacrificed_and_returns_them()
    {
        var game = Start(new Do("Storm Crow|P1"));
        var it = Put(game, "Prowling Geistcatcher");
        var (crow, altar) = (Put(game, "Storm Crow", P1), Put(game, "Ashnod's Altar"));
        game.Emit(new ControlChanged(crow, P0));
        Use(game, altar);
        Assert.Equal(Zone.Exile, In(game, crow));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0), (In(game, crow), game.State.Object(crow).Controller));
    }

    [Fact]
    public void Psychogenic_Probe_hurts_whoever_shuffles()
    {
        var game = Start(new Do("P1"));
        Put(game, "Psychogenic Probe");
        Use(game, Put(game, "Soldier of Fortune"));
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
        Use(game, Put(game, "Myr Mindservant"));
        Assert.Equal((18, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Reluctant_Role_Model_passes_the_counters_on()
    {
        var game = Start(new Do("Storm Crow"));
        var it = Put(game, "Reluctant Role Model");
        var (bear, crow) = (Put(game, Bear, P0), Put(game, "Storm Crow"));
        Count(game, bear, "+1/+1", 2);
        Count(game, bear, "Flying", 1);
        Dies(game, bear);
        Assert.Equal((2, 1), (Counters(game, crow), Counters(game, crow, "Flying")));
        game.Emit(new Tapped(it));
        Begin(game, Step.Main2);
        Settle(game);
        Assert.Equal(1, game.State.Object(it).CountersInAll);
    }

    [Fact]
    public void Renewed_Solidarity_doubles_this_turns_tokens_of_the_type()
    {
        var game = Start(new Do(says: "Soldier"));
        Cast(game, "Renewed Solidarity");
        Cast(game, "Raise the Alarm");
        Assert.Equal("2/1", PT(game, Tokens(game)[0].Id));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(4, Tokens(game).Count);
        Next(game, P0, Step.End);
        Settle(game);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Riftmarked_Knight_sends_a_black_Knight_ahead_as_it_arrives()
    {
        var game = Start();
        var knight = Put(game, "Riftmarked Knight", P0, Zone.Exile);
        Count(game, knight, "time", 1);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, knight));
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal("2/2", PT(game, token));
        Assert.True(Has(game, token, "Haste") && Has(game, token, "Flanking"));
        Assert.Contains(Color.Black, Now(game, token).Colors);
    }

    [Theory]
    [InlineData("Ring of Evos Isle", "{U}", "{R}")]
    [InlineData("Ring of Thune", "{W}", "{R}")]
    [InlineData("Ring of Valkas", "{R}", "{U}")]
    [InlineData("Ring of Xathrid", "{B}", "{R}")]
    public void The_Rings_feed_a_creature_of_their_color(string name, string color, string other)
    {
        foreach (var (cost, counters) in new[] { (color, 1), (other, 0) })
        {
            var game = Start();
            var body = Put(game, Creature("Body", cost: cost), P0);
            Use(game, Put(game, name), "equip {");
            Begin(game, Step.Upkeep);
            Settle(game);
            Assert.Equal(counters, Counters(game, body));
        }
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Ringwraiths_shrink_and_return_for_the_Ring(bool legendary, int life)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 3, 4) with { Supertypes = legendary ? ["Legendary"] : [] }, P1);
        var wraith = Cast(game, "Ringwraiths");
        Assert.Equal("0/1", PT(game, foe));
        Assert.Equal(life, Life(game, P1));
        Dies(game, wraith);
        Cast(game, "Birthday Escape");
        Assert.Equal(Zone.Hand, In(game, wraith));
    }

    [Theory]
    [InlineData("Shivan Dragon", true)]
    [InlineData("Storm Crow", false)]
    public void Runo_turns_for_a_creature_card_of_six(string top, bool turns)
    {
        var game = Start();
        var runo = Put(game, "Runo Stromkirk // Krothuss, Lord of the Deep");
        var card = Top(game, top);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(turns, game.State.Object(runo).Transformed);
        Assert.Equal(Zone.Library, In(game, card));
    }

    [Fact]
    public void Saproling_Burst_takes_its_Saprolings_with_it()
    {
        var game = Start();
        var burst = Cast(game, "Saproling Burst");
        Pool(game, "");
        game.Take(Abilities(game, burst)[0], P0);
        Settle(game);
        game.Take(Abilities(game, burst)[0], P0);
        Settle(game);
        Assert.All(Tokens(game), x => Assert.Equal("5/5", PT(game, x.Id)));
        Cast(game, "Raise the Alarm");
        Dies(game, burst);
        Assert.Equal(2, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Contains("Soldier", x.Card.Subtypes));
    }

    [Fact]
    public void Scythe_of_the_Wretched_raises_what_its_bearer_hurt()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var scythe = Put(game, "Scythe of the Wretched");
        Use(game, scythe, "equip");
        var (foe, other) = (Put(game, "Storm Crow", P1), Put(game, "Storm Crow", P1));
        Dies(game, other);
        Hit(game, bear, foe, 2);
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, other));
        Assert.Equal((P0, foe), (game.State.Object(foe).Controller, game.State.Object(scythe).AttachedTo.Value));
    }

    [Fact]
    public void Search_the_City_returns_cards_and_wins_a_turn_with_the_last()
    {
        var game = Start(new Do("P1"));
        var names = new[] { "Shock", "Opt", "Lightning Bolt", "Divination", "Raise the Alarm" };
        var cards = names.Select(x => Top(game, x)).ToList();
        var city = Cast(game, "Search the City");
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
        for (var i = 0; i < names.Length; i++)
        {
            Assert.Equal(Zone.Battlefield, In(game, city));
            Cast(game, names[i]);
            Assert.Equal(Zone.Hand, In(game, cards[i]));
        }
        Assert.Equal(Zone.Graveyard, In(game, city));
        Assert.NotEmpty(game.ExtraTurns);
    }

    [Fact]
    public void Shadow_Urchin_lends_cards_for_the_counters_of_the_dead()
    {
        var game = Start();
        Put(game, "Shadow Urchin");
        var bear = Put(game, Bear, P0);
        Count(game, bear, "charge", 2);
        var (deep, two, one) = (Top(game, "Shock"), Top(game, "Opt"), Top(game, "Storm Crow"));
        Dies(game, bear);
        Assert.Equal("Library,Exile,Exile", Zones(game, deep, two, one));
        Assert.True(CanCast(game, one));
        Next(game, P1);
        Next(game, P0);
        Assert.True(CanCast(game, two));
        Begin(game, Step.End);
        Settle(game);
        Next(game, P0);
        Assert.False(CanCast(game, two));
    }

    [Fact]
    public void Spellweaver_Helix_casts_the_other_sorcery()
    {
        var game = Start(new Do("Divination|Lava Spike|P1"));
        var (one, two) = (Put(game, "Divination", P0, Zone.Graveyard), Put(game, "Lava Spike", P0, Zone.Graveyard));
        Cast(game, "Spellweaver Helix");
        Assert.Equal("Exile,Exile", Zones(game, one, two));
        Cast(game, "Divination");
        Assert.Equal((2, 17), (Hand(game), Life(game, P1)));
        Cast(game, "Shock");
        Assert.Equal((2, 15), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Strict_Proctor_taxes_what_entering_triggers(bool pays, int drawn)
    {
        var game = Start(new Do(yes: pays));
        Put(game, "Strict Proctor");
        Cast(game, "Elvish Visionary");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Struggle_for_Project_Purity_makes_attackers_glow()
    {
        var game = Start(new Do(says: "Enclave"));
        Cast(game, "Struggle for Project Purity");
        var bears = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        Next(game, P1);
        Attack(game, bears);
        Assert.Equal(4, game.State.Player(P1).CountersOf("rad"));
    }

    [Fact]
    public void Sword_of_the_Squeak_leaps_to_a_Mouse()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var sword = Put(game, "Sword of the Squeak");
        Use(game, sword, "equip");
        Assert.Equal("2/2", PT(game, bear));
        Cast(game, Creature("Ox", 1, 4, "Ox"));
        Assert.Equal((bear, "3/3"), (game.State.Object(sword).AttachedTo.Value, PT(game, bear)));
        var mouse = Cast(game, Creature("Mouse", 1, 1, "Mouse"));
        Assert.Equal((mouse, "3/3"), (game.State.Object(sword).AttachedTo.Value, PT(game, mouse)));
    }

    [Fact]
    public void Tangled_Colony_leaves_a_Rat_for_each_damage()
    {
        var game = Start();
        var it = Put(game, "Tangled Colony");
        Hit(game, Put(game, Bear, P1), it, 5);
        Assert.Equal(5, Tokens(game).Count);
        var bear = Put(game, Bear, P1);
        Next(game, P1);
        Fight(game, [bear], (Tokens(game)[0].Id, bear));
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Thalisse_makes_a_Spirit_for_each_token_of_the_turn()
    {
        var game = Start();
        Put(game, "Thalisse, Reverent Medium");
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal(4, Tokens(game).Count);
        Assert.Equal(2, Tokens(game).Count(x => Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Warbreak_Trumpeter_sounds_for_X()
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, "Warbreak Trumpeter");
        game.Emit(new TurnedFace(it, true));
        Pool(game, "{R}{R}{R}{R}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x.GetType().Name.Contains("Face")), P0);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count(x => PT(game, x.Id) == "1/1"));
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Yidaro_stays_at_the_fourth_cycling()
    {
        var game = Start();
        for (var i = 1; i <= 4; i++)
        {
            var it = Put(game, "Yidaro, Wandering Monster", P0, Zone.Hand);
            Pool(game, "{1}{R}");
            game.Take(Abilities(game, it)[0], P0);
            Settle(game);
            Assert.Equal(i == 4 ? Zone.Battlefield : Zone.Library, In(game, it));
            Assert.Equal(i, Hand(game));
        }
    }

    [Fact]
    public void Zagras_gives_deathtouch_that_reaches_planeswalkers()
    {
        var game = Start();
        Put(game, "Zagras, Thief of Heartbeats");
        var bear = Put(game, Bear, P0);
        Assert.True(Has(game, bear, "Deathtouch"));
        var karn = Enter(game, "Karn, Scion of Urza", P1);
        game.DealDamage(bear, TargetRef.Of(karn), 1, true);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, karn));
    }

    [Fact]
    public void Wall_of_Caltrops_bands_with_a_Wall_blocking_the_same()
    {
        var game = Start();
        var it = Put(game, "Wall of Caltrops");
        var (wall, bear) = (Put(game, Creature("Wall", 0, 4, "Wall"), P0), Put(game, Bear, P0));
        var foe = Put(game, Creature("Foe", 5, 9), P1);
        Next(game, P1);
        Attack(game, foe);
        Block(game, (it, foe), (wall, foe));
        Assert.True(Has(game, it, "Banding"));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Attack(game, foe);
        Block(game, (it, foe), (wall, foe), (bear, foe));
        Assert.False(Has(game, it, "Banding"));
    }

    [Fact]
    public void Zethi_casts_the_kicked_instants_at_each_attack()
    {
        var game = Start(new Do("Lightning Bolt|P1", number: 1));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        var zethi = Put(game, "Zethi, Arcane Blademaster");
        game.MoveToZone(bolt, Zone.Exile);
        Count(game, bolt, "kick", 1);
        Mana(game);
        Attack(game, zethi);
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Exile, In(game, bolt));
    }

    [Fact]
    public void Botanical_Brawler_grows_for_the_first_counters_on_each()
    {
        var game = Start();
        var it = Enter(game, "Botanical Brawler");
        Assert.Equal(2, Counters(game, it));
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Count(game, one, "+1/+1", 2);
        Count(game, one, "+1/+1", 1);
        Assert.Equal(3, Counters(game, it));
        Count(game, two, "+1/+1", 1);
        Assert.Equal(4, Counters(game, it));
    }

    [Theory]
    [InlineData("Shock", true)]
    [InlineData("Opt", false)]
    public void Bloodfeather_Phoenix_rises_for_a_spell_that_hurt_them(string spell, bool rises)
    {
        var game = Start(new Do("P1"));
        var bird = Put(game, "Bloodfeather Phoenix", P0, Zone.Graveyard);
        Cast(game, spell);
        Assert.Equal(rises ? Zone.Battlefield : Zone.Graveyard, In(game, bird));
        if (rises)
            Assert.True(Has(game, bird, "Haste"));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void Alex_Wilder_speeds_what_is_cast_from_elsewhere(bool elsewhere, int power)
    {
        var game = Start();
        Put(game, "Alex Wilder, Runaway");
        var bear = elsewhere ? Top(game, Bear) : Put(game, Bear, P0, Zone.Hand);
        if (elsewhere)
            Cast(game, "Act on Impulse");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal((power, elsewhere), (Now(game, bear).Power, Has(game, bear, "Haste")));
    }

    [Theory]
    [InlineData("Bloodbraid Elf", Zone.Hand)]
    [InlineData("Shock", Zone.Graveyard)]
    public void Aurora_Phoenix_returns_for_cascade(string spell, Zone zone)
    {
        var game = Start(new Do("P1"));
        var bird = Put(game, "Aurora Phoenix", P0, Zone.Graveyard);
        Cast(game, spell);
        Assert.Equal(zone, In(game, bird));
    }

    [Fact]
    public void Basris_Lieutenant_leaves_Knights_for_countered_creatures()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var it = Cast(game, "Basri's Lieutenant");
        Assert.Equal(1, Counters(game, bear));
        Dies(game, Put(game, Bear, P0));
        Assert.Empty(Tokens(game));
        Dies(game, bear);
        Assert.True(Has(game, Assert.Single(Tokens(game)).Id, "Vigilance"));
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Bleeding_Effect_lends_the_keywords_of_the_dead()
    {
        var game = Start();
        Put(game, "Bleeding Effect");
        var bear = Put(game, Bear, P0);
        Put(game, "Shivan Dragon", P0, Zone.Graveyard);
        Put(game, "Giant Spider", P0, Zone.Graveyard);
        Begin(game, Step.BeginCombat);
        Settle(game);
        Assert.Equal((true, true, false), (Has(game, bear, "Flying"), Has(game, bear, "Reach"), Has(game, bear, "Vigilance")));
        Next(game, P1);
        Assert.False(Has(game, bear, "Flying"));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 3)]
    public void Blight_Herder_processes_two_cards_for_three_Scions(int cards, int scions)
    {
        var game = Start();
        var theirs = Enumerable.Range(0, cards).Select(_ => Put(game, "Shock", P1, Zone.Exile)).ToList();
        Cast(game, "Blight Herder");
        Assert.Equal(scions, Tokens(game).Count);
        Assert.All(theirs, x => Assert.Equal(cards == 2 ? Zone.Graveyard : Zone.Exile, In(game, x)));
    }

    [Theory]
    [InlineData("Champion of the Clachan", "Kithkin")]
    [InlineData("Champion of the Weird", "Goblin")]
    [InlineData("Champions of the Perfect", "Elf")]
    public void The_Champions_give_back_what_they_beheld(string name, string type)
    {
        var game = Start(new Do("Kin"));
        var kin = Put(game, Creature("Kin", type: type), P0, Zone.Hand);
        var it = Cast(game, name);
        Assert.Equal("Exile,Battlefield", Zones(game, kin, it));
        Dies(game, it);
        Assert.Equal(Zone.Hand, In(game, kin));
    }

    [Fact]
    public void Corrosion_rusts_away_and_leaves_no_rust()
    {
        var game = Start(new Do("P1", no: "zzz"));
        var it = Put(game, "Corrosion");
        var (one, three) = (Put(game, Thing("One", "{1}", "Artifact"), P1), Put(game, Thing("Three", "{3}", "Artifact"), P1));
        Mana(game);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal("Graveyard,Battlefield", Zones(game, one, three));
        Assert.Equal(1, Counters(game, three, "rust"));
        Dies(game, it);
        Assert.Equal(0, Counters(game, three, "rust"));
    }

    [Theory]
    [InlineData("{W}", false)]
    [InlineData("{B}", true)]
    public void Deathbringer_Liege_taps_for_white_and_destroys_the_tapped_for_black(string cost, bool tapped)
    {
        var game = Start(new Do("Foe"));
        Put(game, "Deathbringer Liege");
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        if (tapped)
            game.Emit(new Tapped(foe));
        var body = Cast(game, Creature("Body", cost: cost));
        Assert.Equal("3/3", PT(game, body));
        Assert.Equal(tapped ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
        if (!tapped)
            Assert.True(Tapped(game, foe));
    }

    [Fact]
    public void Dermoplasm_trades_places_with_a_morph()
    {
        var game = Start(new Do("Battering Craghorn|Shivan Dragon"));
        var it = Put(game, "Dermoplasm");
        var (morph, dragon) = (Put(game, "Battering Craghorn", P0, Zone.Hand), Put(game, "Shivan Dragon", P0, Zone.Hand));
        game.Emit(new TurnedFace(it, true));
        game.Emit(new TurnedFace(it, false));
        Settle(game);
        Assert.Equal("Hand,Battlefield,Hand", Zones(game, it, morph, dragon));
        Assert.False(game.State.Object(morph).FaceDown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fearless_Swashbuckler_draws_beside_a_Vehicle(bool vehicle)
    {
        var game = Start();
        var it = Put(game, "Fearless Swashbuckler");
        var car = Put(game, "Adrestia");
        Attack(game, vehicle ? [it, car] : [it]);
        Assert.Equal(vehicle ? 3 : 0, game.Log.OfType<Drew>().Count());
        Assert.Equal(vehicle ? 1 : 0, Hand(game));
    }

    [Fact]
    public void Fractal_Harness_doubles_its_Fractal()
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, "Fractal Harness", P0, Zone.Hand);
        Pool(game, "{G}{G}{G}{G}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        var fractal = Assert.Single(Tokens(game)).Id;
        Assert.Equal(fractal, game.State.Object(it).AttachedTo);
        var had = Counters(game, fractal);
        Assert.Equal(2, had);
        Attack(game, fractal);
        Assert.Equal(4, Counters(game, fractal));
    }

    [Fact]
    public void Ghost_Ark_unearths_the_artifact_creatures()
    {
        var game = Start();
        var ark = Put(game, "Ghost Ark");
        var (thopter, bear) = (Put(game, "Ornithopter", P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        Put(game, Bear, P0);
        Assert.Empty(Abilities(game, thopter));
        Use(game, ark, "crew");
        Assert.Empty(Abilities(game, bear));
        Mana(game);
        Assert.Single(Abilities(game, thopter));
        Use(game, thopter);
        Assert.Equal(Zone.Battlefield, In(game, thopter));
    }

    [Fact]
    public void Gonti_steals_a_card_to_play_and_pays_for_it_in_Treasure()
    {
        var game = Start(new Do("P1"));
        Put(game, "Gonti, Night Minister");
        var bear = Put(game, Bear, P0);
        var top = Top(game, "Lightning Bolt", P1);
        Hit(game, bear, P1, 2);
        Assert.Equal(Zone.Exile, In(game, top));
        // Mana of any type pays for it.
        Pool(game, "{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == top), P0);
        Settle(game);
        Assert.Equal(15, Life(game, P1));
        Assert.Equal("Treasure", Assert.Single(Tokens(game)).Card.Name);
        Cast(game, "Shock");
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Shock", Zone.Hand)]
    [InlineData("Forest", Zone.Graveyard)]
    public void Infesting_Radroach_returns_for_their_milled_nonland(string card, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Infesting Radroach");
        Hit(game, it, P1, 2);
        Assert.Equal(2, game.State.Player(P1).CountersOf("rad"));
        Dies(game, it);
        for (var i = 0; i < 7; i++)
            Top(game, "Forest", P1);
        Top(game, card, P1);
        Cast(game, "Mind Sculpt");
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Kinnan_adds_to_a_nonland_permanents_mana()
    {
        var game = Start();
        Put(game, "Kinnan, Bonder Prodigy");
        Put(game, "Llanowar Elves");
        var (two, three) = (Put(game, Thing("Two", "{G}{G}", "Artifact"), P0, Zone.Hand), Put(game, Thing("Three", "{G}{G}{G}", "Artifact"), P0, Zone.Hand));
        Assert.True(Castable(game, two, ""));
        Assert.False(Castable(game, three, ""));
        Put(game, "Forest");
        Assert.True(Castable(game, three, ""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kiora_untaps_an_attacker_after_a_loyalty_ability(bool used)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Kiora of Salt and Sand");
        var karn = Enter(game, "Karn, Scion of Urza");
        Assert.Contains(Abilities(game, karn), x => x.Text.Contains("leviathan", StringComparison.OrdinalIgnoreCase)
            || game.State.Object(karn).CountersOf("loyalty") < 8);
        if (used)
            Use(game, karn, "construct");
        var bear = Put(game, Bear, P0);
        Attack(game, bear);
        Assert.Equal(!used, Tapped(game, bear));
        Assert.Equal(used, Now(game, bear).Cant("BeBlocked"));
    }

    [Fact]
    public void Kozilek_manifests_from_the_hands_and_draws()
    {
        var game = Start(new Do("P0|P1"));
        for (var i = 0; i < 2; i++)
        {
            Put(game, "Shock", P0, Zone.Hand);
            Put(game, "Shock", P1, Zone.Hand);
        }
        for (var i = 0; i < 9; i++)
            Put(game, "Forest");
        Cast(game, "Kozilek, the Broken Reality");
        Assert.Equal((2, 2), (game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P0), game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P1)));
        Assert.Equal((4, 0), (Hand(game), Hand(game, P1)));
        Assert.Equal("5/4", PT(game, game.State.Battlefield.First(x => x.FaceDown && x.Controller == P0).Id));
    }

    [Theory]
    [InlineData("{2}{R}", "Battering Craghorn")]
    public void Leaf_Crowned_Elder_plays_a_kin_from_the_top_for_nothing(string cost, string other)
    {
        foreach (var (top, plays) in new[] { (Creature("Kin", 3, 3, "Treefolk", cost), true), (Named(other), false) })
        {
            var game = Start();
            Put(game, "Leaf-Crowned Elder");
            var card = Top(game, top);
            Pool(game, "");
            Begin(game, Step.Upkeep);
            Settle(game);
            Assert.Equal(plays ? Zone.Battlefield : Zone.Library, In(game, card));
        }
    }

    [Fact]
    public void Mizzix_copies_a_spell_from_elsewhere_for_two()
    {
        var game = Start(new Do("P1"));
        Put(game, "Mizzix, Replica Rider");
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
        var bolt = Top(game, "Lightning Bolt");
        Cast(game, "Act on Impulse");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Narci_draws_for_enchantments_and_drains_for_a_finished_Saga()
    {
        var game = Start();
        Put(game, "Narci, Fable Singer");
        var saga = Put(game, "History of Benalia");
        Count(game, saga, "lore", 1);
        Assert.Equal((20, 20), (Life(game, P1), Life(game)));
        Count(game, saga, "lore", 1);
        Assert.Equal((17, 23), (Life(game, P1), Life(game)));
        // Sacrificed after its last chapter: a card.
        Assert.Equal((Zone.Graveyard, 1), (In(game, saga), Hand(game)));
    }

    [Fact]
    public void Sphinx_of_the_Second_Sun_and_the_Ninth_Doctor_add_an_upkeep()
    {
        foreach (var name in new[] { "Sphinx of the Second Sun", "The Ninth Doctor" })
        {
            var game = Start();
            var it = Put(game, name);
            game.Emit(new Tapped(it));
            for (var i = 0; i < 9; i++)
                Put(game, "Forest", P0, Zone.Graveyard);
            var n = game.Log.Count;
            game.PlayTurn(P0);
            var upkeeps = game.Log.Skip(n).OfType<StepBegan>().Count(x => x.Step == Step.Upkeep);
            Assert.True(upkeeps == 2, $"{name}: {upkeeps} upkeeps");
        }
    }

    [Fact]
    public void Obeka_gives_as_many_upkeeps_as_damage()
    {
        var game = Start();
        var power = Now(game, Put(game, "Obeka, Splitter of Seconds")).Power;
        var n = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Equal(20 - power, Life(game, P1));
        Assert.Equal(1 + power, game.Log.Skip(n).OfType<StepBegan>().Count(x => x.Step == Step.Upkeep));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thousand_Faced_Shadow_copies_an_attacker_only_from_ninjutsu(bool ninjutsu)
    {
        var game = Start(new Do("Shivan Dragon"));
        var (bear, dragon) = (Put(game, Bear, P0), Put(game, "Shivan Dragon"));
        var shadow = Put(game, "Thousand-Faced Shadow", P0, Zone.Hand);
        if (!ninjutsu)
        {
            Dies(game, shadow);
            Cast(game, "Thousand-Faced Shadow");
            Assert.Empty(Tokens(game));
            return;
        }
        Combat(game, Step.DeclareAttackers, [bear, dragon]);
        Combat(game, Step.DeclareBlockers, [bear, dragon], (Put(game, "Storm Crow", P1), dragon));
        Mana(game);
        Use(game, shadow, "ninjutsu");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Shivan Dragon", true, true), (token.Card.Name, token.Tapped, token.Attacking));
    }

    [Fact]
    public void Skycoach_Waypoint_prepares_a_creature_with_a_prepare_spell()
    {
        var game = Start(new Do("P1|Emeritus of Conflict // Lightning Bolt"));
        var land = Put(game, "Skycoach Waypoint");
        var it = Put(game, "Emeritus of Conflict // Lightning Bolt");
        Use(game, land, "prepared");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var spell = Assert.Single(game.LegalActions(P0).OfType<CastSpell>());
        game.Take(spell, P0);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Emeritus_of_Conflict_is_prepared_by_the_third_spell()
    {
        var game = Start(new Do("P1"));
        Put(game, "Emeritus of Conflict // Lightning Bolt");
        for (var i = 1; i <= 3; i++)
        {
            Cast(game, "Opt");
            foreach (var held in game.State.Player(P0).Hand.ToList())
                Dies(game, held);
            Mana(game);
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(i == 3 ? 1 : 0, game.LegalActions(P0).OfType<CastSpell>().Count());
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Porcuparrot_deals_one_for_each_mutation(int times)
    {
        var game = Start(new Do("Test Bear|Porcuparrot|P1"));
        var bear = Put(game, Bear, P0);
        for (var i = 0; i < times; i++)
        {
            var it = Put(game, "Porcuparrot", P0, Zone.Hand);
            Mana(game);
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative != -1), P0);
            Settle(game);
        }
        var merged = Assert.Single(game.State.Battlefield).Id;
        var theirs = Put(game, Creature("Foe", 1, 9), P1);
        Mana(game);
        game.Take(Abilities(game, merged)[0], P0);
        Settle(game);
        Assert.Equal(times, 20 - Life(game, P1) + game.State.Object(theirs).Damage + game.State.Object(merged).Damage);
    }

    [Fact]
    public void Negative_Zone_Portal_collects_creatures_and_may_let_one_go()
    {
        var game = Start(new Do("Storm Crow|Shock"));
        var portal = Put(game, "Negative Zone Portal");
        foreach (var name in new[] { "Storm Crow", "Storm Crow", "Storm Crow", "Shock", "Storm Crow" })
        {
            var (held, card) = (Hand(game), Put(game, name, P1, Zone.Graveyard));
            Use(game, portal);
            game.Emit(new Untapped(portal));
            Assert.Equal((Zone.Exile, held + (name == "Shock" ? 0 : 1)), (In(game, card), Hand(game)));
            if (game.State.All.Count(x => x.Zone == Zone.Exile && x.Card.Name == "Storm Crow") < 4)
            {
                Begin(game, Step.Upkeep);
                Settle(game);
                Assert.DoesNotContain(game.Log, x => x is Core.ChoiceMade { Prompt: "flip" });
                Begin(game, Step.Main1);
            }
        }
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Single(game.Log, x => x is Core.ChoiceMade { Prompt: "flip" });
        // A lost flip sacrifices it, and one card goes back to its owner's hand.
        Assert.Equal(In(game, portal) == Zone.Battlefield ? 0 : 1, Hand(game, P1));
    }

    [Fact]
    public void Lynde_hands_a_Curse_over_and_gets_it_back()
    {
        var game = Start(new Do("P0"));
        Put(game, "Lynde, Cheerful Tormentor");
        var curse = Cast(game, "Curse of the Pierced Heart");
        Assert.Equal(P0, game.State.Object(curse).AttachedToPlayer);
        Next(game, P0, Step.Upkeep);
        Settle(game);
        Assert.Equal(P1, game.State.Object(curse).AttachedToPlayer);
        Assert.Equal(2, Hand(game));
        Dies(game, curse);
        Assert.Equal(Zone.Graveyard, In(game, curse));
        Begin(game, Step.End);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, curse), game.State.Object(curse).AttachedToPlayer.Value));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Bandits_Talent_robs_and_punishes_an_empty_hand(int held, int extra)
    {
        var game = Start();
        for (var i = 0; i < held + 2; i++)
            Put(game, "Shock", P1, Zone.Hand);
        var it = Cast(game, "Bandit's Talent");
        // (A nonland card discarded instead of two.)
        var left = Hand(game, P1);
        Assert.InRange(left, held, held + 1);
        while (Hand(game, P1) > held)
            Dies(game, game.State.Player(P1).Hand[0]);
        Use(game, it, "level 2");
        Next(game, P1, Step.Upkeep);
        Settle(game);
        Assert.Equal(20 - 2 * extra, Life(game, P1));
        Next(game, P0);
        Use(game, it, "level 3");
        var mine = Hand(game);
        Begin(game, Step.Draw);
        Settle(game);
        Assert.InRange(Hand(game) - mine, extra, extra + 1);
    }

    [Fact]
    public void Aurelias_Vindicator_exiles_X_and_gives_them_back()
    {
        var game = Start(new Do("Shivan Dragon|Storm Crow", number: 2));
        var it = Put(game, "Aurelia's Vindicator");
        game.Emit(new TurnedFace(it, true));
        var (dragon, crow, bear) = (Put(game, "Shivan Dragon", P1), Put(game, "Storm Crow", P1, Zone.Graveyard), Put(game, Bear, P1));
        Pool(game, "{W}{W}{W}{W}{W}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x.GetType().Name.Contains("Face")), P0);
        Settle(game);
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, dragon, crow, bear));
        Dies(game, it);
        Assert.Equal("Hand,Hand", Zones(game, dragon, crow));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Barbarian_Class_rolls_one_more_and_keeps_the_best(int level, int menace)
    {
        var game = Start(new Do("Test Bear"));
        var it = Cast(game, "Barbarian Class");
        if (level == 2)
            Use(game, it, "level 2");
        var bear = Put(game, Bear, P0);
        Use(game, Put(game, "Mr. House, President and CEO"), "roll");
        Assert.Equal(menace * 2 + 2, Now(game, bear).Power);
        Assert.Equal(menace == 1, Has(game, bear, "Menace"));
        // The better of two dice is 4.47 on average, one die 3.5.
        int Rolled(bool better) => Enumerable.Range(0, 120).Sum(skip =>
        {
            var one = Start();
            for (var i = 0; i < skip; i++)
                one.Rng.Next();
            if (better)
                Put(one, "Barbarian Class");
            Use(one, Put(one, "Mr. House, President and CEO"), "roll");
            var result = int.Parse(one.Log.OfType<Core.ChoiceMade>().First(x => x.Prompt == "d6").Choice);
            // A Robot for 4 or more, and a Treasure besides for a 6.
            Assert.Equal(result switch { >= 6 => 2, >= 4 => 1, _ => 0 }, Tokens(one).Count);
            return result;
        });
        Assert.InRange(Rolled(true) - Rolled(false), 60, 180);
    }

    [Fact]
    public void Dance_of_the_Dead_raises_a_creature_tapped_for_as_long_as_it_stays()
    {
        var game = Start(new Do("Shivan Dragon"));
        var dragon = Put(game, "Shivan Dragon", P1, Zone.Graveyard);
        var dance = Cast(game, "Dance of the Dead");
        Assert.Equal((Zone.Battlefield, P0, true, "6/6"), (In(game, dragon), game.State.Object(dragon).Controller, Tapped(game, dragon), PT(game, dragon)));
        Next(game, P0, Step.Untap);
        Assert.True(Tapped(game, dragon));
        Pool(game, "{1}{B}");
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.False(Tapped(game, dragon));
        Dies(game, dance);
        Assert.Equal(Zone.Graveyard, In(game, dragon));
    }

    [Fact]
    public void Galea_casts_Equipment_from_the_top_that_attaches_itself()
    {
        var game = Start(new Do("Galea, Kindler of Hope"));
        var galea = Put(game, "Galea, Kindler of Hope");
        var (crow, plate) = (Top(game, "Storm Crow"), Top(game, "Slayer's Plate"));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == plate), P0);
        Settle(game);
        Assert.Equal(galea, game.State.Object(plate).AttachedTo);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == crow);
        // From the hand it lies about.
        Dies(game, crow);
        var held = Cast(game, "Leonin Scimitar");
        Assert.Null(game.State.Object(held).AttachedTo);
    }

    [Fact]
    public void Heart_of_Bogardan_erupts_when_its_upkeep_isnt_paid()
    {
        var game = Start(new Do("P1", yes: false));
        var heart = Put(game, "Heart of Bogardan");
        Count(game, heart, "age", 2);
        var bear = Put(game, Creature("Foe", 1, 9), P1);
        Begin(game, Step.Upkeep);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, heart));
        // Three age counters: twice that minus two.
        Assert.Equal((16, 4, 20), (Life(game, P1), game.State.Object(bear).Damage, Life(game)));
    }

    [Theory]
    [InlineData("Saiba Cryptomancer")]
    public void Mirror_Shield_Hoplite_copies_a_backup_ability_once(string backup)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Mirror-Shield Hoplite");
        var bear = Put(game, Bear, P0);
        Cast(game, backup);
        Assert.Equal(2, Counters(game, bear));
        Cast(game, backup);
        Assert.Equal(3, Counters(game, bear));
    }

    [Fact]
    public void Psychic_Paper_disguises_its_wearer()
    {
        var game = Start(new Names("Shivan Dragon", new Do("Test Bear", says: "Dragon")));
        game.CardNamed = Named;
        var bear = Put(game, Bear, P0);
        Use(game, Put(game, "Psychic Paper"), "equip");
        Assert.Equal("Dragon", string.Join(",", Now(game, bear).Subtypes));
        Assert.Equal("2/2", PT(game, bear));
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Fight(game, [bear], (wall, bear));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Risky_Move_goes_round_and_may_cost_a_creature()
    {
        var game = Start(null, new Do("Test Bear"));
        var move = Put(game, "Risky Move");
        var bear = Put(game, Bear, P1);
        Next(game, P1, Step.Upkeep);
        Settle(game);
        Assert.Equal(P1, game.State.Object(move).Controller);
        Assert.Single(game.Log, x => x is Core.ChoiceMade { Prompt: "flip" });
        Next(game, P0, Step.Upkeep);
        Settle(game);
        Assert.Equal(P0, game.State.Object(move).Controller);
        Assert.Equal(2, game.Log.Count(x => x is Core.ChoiceMade { Prompt: "flip" }));
    }

    [Fact]
    public void Serene_Sleuth_investigates_for_the_goaded_and_calms_them()
    {
        var game = Start(null, new Do("Test Bear"));
        Put(game, "Serene Sleuth");
        Settle(game);
        Put(game, Bear, P0);
        Next(game, P1);
        Cast(game, "Jeering Homunculus", P1);
        Next(game, P0);
        Assert.Single(Tokens(game));
        // Goaded no longer after the first combat, so none the next time.
        foreach (var _ in "12")
        {
            Begin(game, Step.BeginCombat);
            Settle(game);
            Assert.Equal(["Clue", "Clue"], Tokens(game).Select(x => x.Card.Name));
            Begin(game, Step.Main2);
        }
    }

    [Fact]
    public void Titania_and_Argoth_meld_with_four_lands_buried()
    {
        var game = Start();
        var titania = Put(game, "Titania, Voice of Gaea // Titania, Gaea Incarnate");
        var argoth = Put(game, "Argoth, Sanctum of Nature // Titania, Gaea Incarnate");
        for (var i = 0; i < 3; i++)
            Dies(game, Put(game, "Forest", P0, Zone.Hand));
        Assert.Equal(26, Life(game));
        Next(game, P0, Step.Upkeep);
        Settle(game);
        Assert.Equal("Battlefield,Battlefield", Zones(game, titania, argoth));
        Dies(game, Put(game, "Forest", P0, Zone.Hand));
        // (A land to live by until hers return.)
        Put(game, "Forest");
        Next(game, P0, Step.Upkeep);
        Settle(game);
        var one = Assert.Single(game.State.Battlefield, x => x.Id == titania || x.Id == argoth).Id;
        Assert.Equal(("5/5", 5), (PT(game, one), game.State.Battlefield.Count(x => x.Card.IsLand && x.Id != one)));
    }

    [Fact]
    public void Zndrsplt_draws_for_every_flip_won_until_one_is_lost()
    {
        var game = Start();
        Put(game, "Zndrsplt, Eye of Wisdom");
        Begin(game, Step.BeginCombat);
        Settle(game);
        var flips = game.Log.Count(x => x is Core.ChoiceMade { Prompt: "flip" });
        Assert.True(flips >= 1);
        Assert.Equal(flips - 1, Hand(game));
    }

    [Fact]
    public void Flamewar_converts_and_collects_intel()
    {
        var game = Start();
        var it = Put(game, "Flamewar, Brash Veteran // Flamewar, Streetwise Operative");
        Put(game, "Ornithopter");
        Use(game, it, "sacrifice another");
        Assert.True(game.State.Object(it).Transformed);
        Assert.Equal(1, Counters(game, it));
        var (one, two) = (Top(game, "Shock"), Top(game, "Opt"));
        Hit(game, it, P1, 2);
        Assert.Equal("Exile,Exile", Zones(game, one, two));
        Assert.Equal(1, Counters(game, one, "intel"));
        Assert.False(game.State.Object(it).Transformed);
        var held = Put(game, "Storm Crow", P0, Zone.Hand);
        Use(game, it, "intel");
        Assert.Equal("Hand,Hand,Graveyard", Zones(game, one, two, held));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(4)]
    public void Auspicious_Starrix_digs_for_a_permanent_for_each_mutation(int _)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, Bear, P0);
        var (crow, shock) = (Top(game, "Storm Crow"), Top(game, "Shock"));
        var it = Put(game, "Auspicious Starrix", P0, Zone.Hand);
        Pool(game, "{G}{G}{G}{G}{G}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative != -1), P0);
        Settle(game);
        Assert.Equal("Battlefield,Exile", Zones(game, crow, shock));
    }

    [Fact]
    public void Pako_fetches_for_Haldan()
    {
        var game = Start(new Do("P1"));
        var pako = Put(game, "Pako, Arcane Retriever");
        Put(game, "Haldan, Avid Arcanist");
        // (Each fetches the other, and their searchers shuffle.)
        Settle(game);
        var (mine, theirs) = (Top(game, Bear), Top(game, "Lightning Bolt", P1));
        Attack(game, pako);
        Assert.Equal("Exile,Exile", Zones(game, mine, theirs));
        Assert.Equal((1, 1, 0, 1), (Counters(game, mine, "fetch"), Counters(game, theirs, "fetch"), Counters(game, pako, "fetch"), Counters(game, pako)));
        Begin(game, Step.Main2);
        Pool(game, "{G}");
        game.Emit(new PriorityGiven(P0));
        var spell = Assert.Single(game.LegalActions(P0).OfType<CastSpell>());
        Assert.Equal(theirs, spell.Card);
        var life = Life(game, P1);
        game.Take(spell, P0);
        Settle(game);
        Assert.Equal(life - 3, Life(game, P1));
    }

    [Fact]
    public void Chrome_Mox_gives_the_colors_of_the_card_exiled_with_it()
    {
        var game = Start(new Do("Shock|Storm Crow"));
        Put(game, "Shock", P0, Zone.Hand);
        Cast(game, "Chrome Mox");
        Pool(game, "");
        Assert.Equal((true, false), (Affords(game, "{R}"), Affords(game, "{U}")));
        var empty = Start();
        Cast(empty, "Chrome Mox");
        Assert.False(Affords(empty, "{1}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mox_Diamond_stays_for_a_land_discarded(bool land)
    {
        var game = Start();
        var held = Put(game, land ? "Forest" : "Shock", P0, Zone.Hand);
        var mox = Cast(game, "Mox Diamond");
        Pool(game, "");
        Assert.Equal(land ? "Battlefield,Graveyard" : "Graveyard,Hand", Zones(game, mox, held));
        Assert.Equal(land, Affords(game, "{U}"));
    }

    [Theory]
    [InlineData("Petalmane Baku", "ki", 3, "{C}", 3)]
    [InlineData("Dreadship Reef", "storage", 3, "{C}", 3)]
    [InlineData("Kyren Toy", "charge", 2, "", 3)]
    [InlineData("Crucible of the Spirit Dragon", "storage", 3, "", 0)]
    [InlineData("Mana Cache", "charge", 2, "", 1)]
    [InlineData("Utopia Mycon", "", 0, "", 1)]
    public void Counters_or_a_creature_give_mana(string name, string kind, int counters, string pays, int mana)
    {
        var game = Start(new Do(number: counters));
        var it = Put(game, name);
        if (counters > 0)
            Count(game, it, kind, counters);
        else
            Put(game, Creature("Sprout", 1, 1, "Saproling"), P0);
        Pool(game, pays);
        game.Emit(new PriorityGiven(P0));
        var abilities = Abilities(game, it);
        Use(game, it, name is "Utopia Mycon" ? "add one mana" : name is "Mana Cache" ? "add {c}" : "x ");
        // (Use has 20 of its own beside.)
        Assert.Equal(20 + mana, game.State.Player(P0).Pool.Total);
        Assert.Equal(name == "Mana Cache" ? 1 : 0, counters > 0 ? Counters(game, it, kind) : Tokens(game).Count);
        Assert.NotEmpty(abilities);
        if (name.StartsWith("Crucible"))
            Assert.Equal(3, game.State.Player(P0).RestrictedList.Sum(x => x.Amount));
    }

    [Fact]
    public void Jeweled_Amulet_notes_the_type_of_mana_paid()
    {
        var game = Start();
        var amulet = Put(game, "Jeweled Amulet");
        Pool(game, "{R}");
        game.Take(Abilities(game, amulet)[0], P0);
        Settle(game);
        game.Emit(new Untapped(amulet));
        Assert.Equal(1, Counters(game, amulet, "charge"));
        game.Take(Assert.Single(Abilities(game, amulet)), P0);
        Settle(game);
        Assert.Equal((1, 1, 0), (game.State.Player(P0).Pool.Of(Color.Red), game.State.Player(P0).Pool.Total, Counters(game, amulet, "charge")));
    }

    [Fact]
    public void Gond_Gate_gives_what_a_Gate_could()
    {
        var game = Start();
        Put(game, "Gond Gate");
        Assert.False(Affords(game, "{U}"));
        game.Emit(new Tapped(Put(game, "Azorius Guildgate")));
        Assert.Equal((true, false), (Affords(game, "{U}"), Affords(game, "{R}")));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Glistening_Sphere_adds_three_to_the_corrupted(int poison, bool three)
    {
        var game = Start();
        Put(game, "Glistening Sphere");
        game.Emit(new Untapped(game.State.Battlefield.Single().Id));
        game.Emit(new PoisonChanged(P1, poison));
        Assert.Equal((true, three, false), (Affords(game, "{U}"), Affords(game, "{U}{U}{U}"), Affords(game, "{U}{U}{R}")));
    }

    [Fact]
    public void Benthic_Explorers_untap_a_land_of_theirs_for_its_mana()
    {
        var game = Start();
        Put(game, "Benthic Explorers");
        var explorers = game.State.Battlefield.Single().Id;
        var island = Put(game, "Island", P1);
        Assert.Empty(Abilities(game, explorers));
        game.Emit(new Tapped(island));
        game.Take(Assert.Single(Abilities(game, explorers)), P0);
        Settle(game);
        Assert.Equal((1, 1), (game.State.Player(P0).Pool.Of(Color.Blue), game.State.Player(P0).Pool.Total));
        Assert.False(Tapped(game, island));
    }

    [Fact]
    public void Pit_of_Offerings_gives_the_colors_of_the_cards_it_exiled()
    {
        var game = Start(new Do("Shock|Opt"));
        var (shock, opt) = (Put(game, "Shock", P1, Zone.Graveyard), Put(game, "Opt", P0, Zone.Graveyard));
        var pit = Enter(game, "Pit of Offerings");
        Settle(game);
        game.Emit(new Untapped(pit));
        Assert.Equal("Exile,Exile", Zones(game, shock, opt));
        Assert.Equal((true, true, true, false), (Affords(game, "{1}"), Affords(game, "{R}"), Affords(game, "{U}"), Affords(game, "{W}")));
    }

    [Fact]
    public void Soldevi_Machinist_pays_for_abilities_of_artifacts_alone()
    {
        var game = Start();
        Put(game, "Soldevi Machinist");
        var it = Put(game, "Sisay's Ring");
        game.Emit(new Tapped(it));
        var (toy, wizard) = (Put(game, "Jeweled Amulet"), Put(game, "Azure Mage"));
        Assert.False(Affords(game, "{1}"));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == toy);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == wizard);
    }

    [Fact]
    public void Overgrown_Zealot_turns_permanents_face_up()
    {
        var game = Start();
        var it = Put(game, "Overgrown Zealot");
        Assert.Equal((true, false), (Affords(game, "{U}"), Affords(game, "{2}")));
        // Zoetic Cavern turns up for {2}, Battering Craghorn for {1}{R}{R}.
        var (cavern, craghorn) = (Put(game, "Zoetic Cavern"), Put(game, "Battering Craghorn"));
        foreach (var x in new[] { cavern, craghorn })
            game.Emit(new TurnedFace(x, true));
        game.Emit(new PriorityGiven(P0));
        var up = game.LegalActions(P0).Where(x => x.GetType().Name.Contains("Face")).Select(x => x.ToString()).ToList();
        Assert.Single(up);
        Assert.Contains(cavern.ToString(), up[0]);
    }

    [Theory]
    [InlineData("Storm Crow", 0)]
    [InlineData("Selfless Spirit", 1)]
    [InlineData("Consider", 0)]
    [InlineData("Chaplain of Alms // Chapel Shieldgeist", 1)]
    public void Shipwreck_Sifters_grow_for_a_Spirit_or_a_disturb_card_discarded(string card, int counters)
    {
        var game = Start(new Do(card.Split(" // ")[0]));
        Put(game, card, P0, Zone.Hand);
        var it = Cast(game, "Shipwreck Sifters");
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("Taeko, the Patient Avalanche", "{U}")]
    [InlineData("Thousand Moons Crackshot", "{2}{W}")]
    [InlineData("Icewrought Sentry", "{1}{U}")]
    [InlineData("Isareth the Awakener", "{2}")]
    [InlineData("Terror of Towashi", "{3}{B}")]
    [InlineData("The Thing", "{R}{G}{W}{U}")]
    public void What_is_paid_as_it_attacks_does_what_follows(string name, string cost)
    {
        foreach (var pays in new[] { true, false })
        {
            var game = Start(new Do(name == "The Thing" ? "The Thing" : name.StartsWith("Taeko") ? name : "Foe|Test Bear", number: 2));
            var it = Put(game, name);
            game.Emit(new Untapped(it));
            var foe = Put(game, Creature("Foe", 2, 2), P1);
            var bear = Put(game, Bear, P0, Zone.Graveyard);
            if (name == "The Thing")
                Count(game, it, "+1/+1", 2);
            if (pays)
                Pool(game, cost);
            Attack(game, it);
            switch (name)
            {
                case "Taeko, the Patient Avalanche":
                    Assert.Equal(pays, Now(game, it).Cant("BeBlocked"));
                    break;
                case "Isareth the Awakener" or "Terror of Towashi":
                    Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, bear));
                    if (pays && name[0] == 'I')
                    {
                        Assert.Equal(1, Counters(game, bear, "corpse"));
                        Dies(game, bear);
                        Assert.Equal(Zone.Exile, In(game, bear));
                    }
                    else if (pays)
                        Assert.Contains("Phyrexian", Now(game, bear).Subtypes);
                    break;
                case "The Thing":
                    Assert.Equal(pays ? 4 : 2, Counters(game, it));
                    break;
                default:
                    Assert.Equal(pays, Tapped(game, foe));
                    if (name[0] == 'I')
                        Assert.Equal(pays ? 2 : 0, Now(game, it).Power - Named(name).Power);
                    break;
            }
        }
    }

    [Theory]
    [InlineData("Wildborn Preserver", 2)]
    [InlineData("Electro, Assaulting Battery", 3)]
    [InlineData("Leyline Tyrant", 3)]
    public void Mana_paid_when_something_comes_or_goes_counts(string name, int mana)
    {
        var game = Start(new Do("P1", number: mana));
        var it = Put(game, name);
        Pool(game, string.Concat(Enumerable.Repeat("{R}", mana)));
        if (name[0] == 'W')
        {
            Put(game, Creature("Human", type: "Human"), P0);
            Settle(game);
            Assert.Equal(0, Counters(game, it));
            Put(game, Bear, P0);
        }
        else
            Dies(game, it);
        Settle(game);
        if (name[0] == 'W')
            Assert.Equal(mana, Counters(game, it));
        else
            Assert.Equal(20 - mana, Life(game, P1));
    }

    [Fact]
    public void Icatian_Skirmishers_give_first_strike_to_those_banded_with_them()
    {
        var game = Start();
        var (it, bear, other) = (Put(game, "Icatian Skirmishers"), Put(game, Bear, P0), Put(game, Creature("Other", 1, 1), P0));
        Band(game, [it, bear], other);
        Assert.Equal((true, false), (Has(game, bear, "FirstStrike"), Has(game, other, "FirstStrike")));
    }

    static void Band(Game game, ImmutableList<ObjectId> band, ObjectId alone)
    {
        var all = band.Add(alone);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new BandFormed(band));
        game.Emit(new AttackersDeclared(P0, all, all.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    [Fact]
    public void Urzas_Engine_gives_its_band_trample()
    {
        var game = Start();
        var (it, bear, other) = (Put(game, "Urza's Engine"), Put(game, Bear, P0), Put(game, Creature("Other", 1, 1), P0));
        Use(game, it, "gains banding");
        Assert.True(Has(game, it, "Banding"));
        Band(game, [it, bear], other);
        Use(game, it, "banded with");
        Assert.Equal((true, false), (Has(game, bear, "Trample"), Has(game, other, "Trample")));
    }

    [Fact]
    public void NivMizzet_trades_the_life_gained_for_cards()
    {
        var game = Start();
        var it = Put(game, "Niv-Mizzet, Ghost Counsel");
        Use(game, it);
        Assert.Equal((20, 19, 1), (Life(game), Life(game, P1), Hand(game)));
        var no = Start(new Do(yes: false));
        Use(no, Put(no, "Niv-Mizzet, Ghost Counsel"));
        Assert.Equal((21, 19, 0), (Life(no), Life(no, P1), Hand(no)));
    }

    [Fact]
    public void Asmodeus_binds_cards_for_seven_and_sells_them_back()
    {
        var game = Start();
        var it = Put(game, "Asmodeus the Archfiend");
        Use(game, it, "draw seven");
        var bound = game.State.All.Count(x => x.Zone == Zone.Exile && x.FaceDown);
        Assert.Equal((0, 7), (Hand(game), bound));
        Use(game, it, "return all");
        Assert.Equal((7, 13), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Forest", 2)]
    [InlineData("Shock", 1)]
    [InlineData("Azorius Guildgate", 1)]
    public void Rowen_draws_for_a_basic_land_drawn_first(string top, int cards)
    {
        var game = Start();
        Put(game, "Rowen");
        Top(game, "Forest");
        Top(game, top);
        Next(game, P0, Step.Draw);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grave_Shell_Scarab_may_dredge_itself(bool dredge)
    {
        var game = Start(new Do(yes: dredge));
        var it = Put(game, "Grave-Shell Scarab");
        Use(game, it);
        Assert.Equal((dredge ? Zone.Hand : Zone.Graveyard, 1), (In(game, it), Hand(game)));
        Assert.Equal(dredge ? 1 : 0, game.State.Player(P0).Graveyard.Count(x => x != it));
    }

    [Fact]
    public void Implement_of_Examination_draws_as_it_is_used_and_as_it_goes()
    {
        var game = Start();
        Use(game, Put(game, "Implement of Examination"));
        Assert.Equal(2, Hand(game));
        var other = Put(game, "Implement of Examination");
        Dies(game, other);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Last_Laugh_rolls_on_until_no_creature_is_left()
    {
        var game = Start();
        var laugh = Put(game, "Last Laugh");
        var bears = new[] { Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Creature("Big", 3, 3), P1) };
        var stone = Put(game, "Sol Ring");
        Dies(game, stone);
        // One each: no bear is dead yet.
        Assert.Equal((19, 19), (Life(game), Life(game, P1)));
        Dies(game, Put(game, "Sol Ring"));
        // The bears die together (two more), and the third of them kills the big one (one more); then it goes too.
        Assert.All(bears, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal((15, 15), (Life(game), Life(game, P1)));
        Assert.Equal(Zone.Graveyard, In(game, laugh));
    }

    [Fact]
    public void Ozolith_the_Shattered_Spire_adds_one_to_its_own_counter()
    {
        var game = Start(new Do("Test Bear"));
        var it = Put(game, "Ozolith, the Shattered Spire");
        var (bear, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Use(game, it, "+1/+1 counter");
        Assert.Equal((2, 0), (Counters(game, bear), Counters(game, theirs)));
        Count(game, theirs, "+1/+1", 1);
        Assert.Equal(1, Counters(game, theirs));
    }

    [Fact]
    public void Polukranos_pays_with_his_counters_for_damage()
    {
        var game = Start(new Do("Foe"));
        var it = Cast(game, "Polukranos, Unchained");
        Assert.Equal(6, Counters(game, it));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Use(game, it, "fights");
        Assert.Equal((4, 0, 6), (Counters(game, it), game.State.Object(it).Damage, game.State.Object(foe).Damage));
        Use(game, it, "fights");
        Assert.Equal((2, Zone.Graveyard), (Counters(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Balthier_and_Fran_buy_another_combat_for_a_Vehicle_they_crewed(bool theirs)
    {
        var game = Start(new Do(theirs ? "Balthier and Fran" : "Test Bear"));
        var pair = Put(game, "Balthier and Fran");
        Put(game, Creature("Test Bear", 4, 4), P0);
        var car = Put(game, "Adrestia");
        Use(game, car, "crew");
        Assert.Equal(theirs, Tapped(game, pair));
        Pool(game, "{1}{R}{G}");
        Attack(game, car);
        Assert.Equal(theirs ? 0 : 3, game.State.Player(P0).Pool.Total);
    }

    [Theory]
    [InlineData("taxes", 2)]
    [InlineData("death", 0)]
    public void Grudge_Keeper_resents_another_vote(string vote, int lost)
    {
        var game = Start(new Do(says: "death"), new Do(says: vote));
        Put(game, "Grudge Keeper");
        var (mine, theirs) = (Life(game), Life(game, P1));
        Cast(game, "Capital Punishment");
        Assert.Equal((mine, theirs - lost), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Blazing_Hope_exiles_what_has_power_enough(int power, bool gone)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", power, 9), P1);
        game.Emit(new LifeChanged(P0, -16, "damage"));
        var it = Put(game, "Blazing Hope", P0, Zone.Hand);
        Assert.Equal(gone, Castable(game, it, "{W}"));
        if (!gone)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jabaris_Influence_takes_what_attacked(bool attacked)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Next(game, P1);
        var it = Put(game, "Jabari's Influence", P0, Zone.Hand);
        // Before combat it can't be cast.
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
        Fight(game, attacked ? [foe] : []);
        Begin(game, Step.Main2, P1);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var spell = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == it);
        Assert.Equal(attacked, spell is not null);
        if (!attacked)
            return;
        game.Take(spell, P0);
        Settle(game);
        Assert.Equal((P0, "1/2"), (game.State.Object(foe).Controller, PT(game, foe)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Squees_Revenge_draws_two_for_each_flip_when_all_are_won(int flips)
    {
        var drawn = new HashSet<int>();
        for (var i = 0; i < 60; i++)
        {
            var game = Start(new Do(number: flips));
            for (var skip = 0; skip < i; skip++)
                game.Rng.Next(2);
            Cast(game, "Squee's Revenge");
            drawn.Add(Hand(game));
            var flipped = game.Log.Count(x => x is Core.ChoiceMade { Prompt: "flip" });
            Assert.True(Hand(game) == 0 ? flipped <= flips : flipped == flips);
        }
        Assert.Equal([0, 2 * flips], drawn.Order());
    }

    [Theory]
    [InlineData("Forest", 2)]
    [InlineData("Shock", 1)]
    public void Callous_Deceiver_reads_the_top_card_and_grows_for_a_land(string top, int power)
    {
        var game = Start();
        var it = Put(game, "Callous Deceiver");
        Top(game, top);
        Use(game, it, "look at");
        Assert.Contains(game.Log, x => x is Revealed);
        Use(game, it, "reveal the top");
        Assert.Equal((power, top == "Forest"), (Now(game, it).Power, Has(game, it, "Flying")));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("reveal", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Cruel Deceiver", "Deathtouch")]
    [InlineData("Feral Deceiver", "Trample")]
    public void Deceivers_read_the_top_card_and_gain_for_a_land(string name, string keyword)
    {
        foreach (var land in new[] { true, false })
        {
            var game = Start();
            var it = Put(game, name);
            var power = Now(game, it).Power;
            Top(game, land ? "Forest" : "Shock");
            Use(game, it, "look at");
            Assert.Contains(game.Log, x => x is Revealed { To: { } to } && to == P0);
            Use(game, it, "reveal the top");
            if (name[0] == 'C')
            {
                // (It destroys what it deals damage to.)
                var foe = Put(game, Creature("Foe", 0, 9), P1);
                Fight(game, [it], (foe, it));
                Assert.Equal(land ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
            }
            else
                Assert.Equal((land ? power + 2 : power, land), (Now(game, it).Power, Has(game, it, keyword)));
            Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("reveal", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    public void Mighty_Servant_draws_when_two_crewed_it(int crew, int drawn)
    {
        var game = Start(new Do(string.Join("|", Enumerable.Range(1, crew).Select(x => $"Hand {x}"))));
        var it = Put(game, "Mighty Servant of Leuk-o");
        for (var i = 1; i <= 3; i++)
            Put(game, Creature($"Hand {i}", crew == 1 ? 4 : 2, 4), P0);
        Use(game, it, "crew");
        Assert.Equal(crew, game.State.Battlefield.Count(x => x.Tapped && x.Card.Name.StartsWith("Hand")));
        Fight(game, [it]);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Transcendence_lives_below_zero_and_dies_at_twenty()
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, -12, "damage"));
        Put(game, "Transcendence");
        game.Emit(new LifeChanged(P0, -10, "lose"));
        game.CheckStateAndTriggers();
        Assert.Equal((-2, false), (Life(game), game.State.Player(P0).Lost));
        // Two life for each one lost: 18, which is less than 20.
        Settle(game);
        Assert.Equal((18, false), (Life(game), game.State.Player(P0).Lost));
        game.Emit(new LifeChanged(P0, 2, "gain"));
        Settle(game);
        Assert.Equal(P1, game.State.Winner);
    }
}
