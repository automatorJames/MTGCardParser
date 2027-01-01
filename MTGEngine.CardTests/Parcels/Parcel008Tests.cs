namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 008: permanents that are sacrificed for what they do, from the Relics and Spellbombs to the Kami and the verse enchantments.</summary>
public sealed class Parcel008Tests : CardPlay
{
    static CardDefinition Plain(string name, string cost, string type, string subtype = null) => Thing(name, cost, type.Split(' ')) with { Power = null, Toughness = null, Subtypes = subtype is null ? [] : [subtype] };

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Plain(name, cost, "Artifact");

    static CardDefinition Idol(string name = "Idol", string cost = "{1}") => Plain(name, cost, "Enchantment");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Flyer(Game game, string name = "Flyer", int toughness = 2, PlayerId? of = null)
    {
        var card = Creature(name, 2, toughness);
        return Put(game, card with { Keywords = card.Keywords.Add("Flying") }, of ?? P1);
    }

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Shelve(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Library);

    static ObjectId Land(Game game, string name, PlayerId? of = null)
    {
        var id = Put(game, name, of);
        game.Emit(new Tapped(id));
        return id;
    }

    /// <summary>Puts cards on top of a library, the first named topmost.</summary>
    static ObjectId[] Deck(Game game, params CardDefinition[] cards)
    {
        var ids = cards.Reverse().Select(x => Top(game, x)).ToList();
        ids.Reverse();
        return [.. ids];
    }

    static ObjectId Wear(Game game, string aura, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, aura, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Make(Game game, string token, int count = 1, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++)
            game.CreateToken(new TokenSpec(Predefined: token), of ?? P0);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => Damage(game, x)));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string Words(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static bool Shuffled(Game game, PlayerId? whose = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (whose ?? P0) && x.EffectOf is not null);

    static bool Showed(Game game, ObjectId card) => game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(card));

    static string OnTop(Game game, int count = 1, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    /// <summary>How many cards were looked at in each scry (or surveil).</summary>
    static string Scried(Game game, bool surveil = false) => string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil).Select(x => x.Top.Count + x.Bottom.Count));

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false) =>
        Answers(game, new Do(wants, no, number, says, yes, few), who);

    static void Answers(Game game, IDecisionMaker agent, PlayerId? who = null)
    {
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>Answers each choice of targets in turn with the next of these names, "" being none.</summary>
    sealed class Aims(params string[] wants) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(decision is ChooseTargets && _wants.Count > 0 ? _wants.Dequeue() : "", few: true).Decide(state, decision);
    }

    /// <summary>Uses an ability for exactly its mana, its source being sacrificed as it is paid.</summary>
    static void Give(Game game, ObjectId it, string mana, string text = "", bool settle = true, bool x = false, PlayerId? by = null)
    {
        Pay(game, it, mana, text, by, settle: false, x: x);
        Assert.NotEqual(Zone.Battlefield, In(game, it));
        if (settle)
            Settle(game);
    }

    /// <summary>Casts a card from the hand with just this mana, all of which it must take: what X or sunburst is for.</summary>
    static ObjectId Spending(Game game, string name, string mana)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Assert.True(Castable(game, card, mana), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    /// <summary>The other player casts a card in any step of any turn.</summary>
    static ObjectId Theirs(Game game, CardDefinition card, bool settle = true) => Cast(game, card with { Keywords = card.Keywords.Add("Flash") }, P1, settle: settle);

    /// <summary>Goes as far as the declared attack; <see cref="Finish"/> fights it out.</summary>
    static void Charge(Game game, params ObjectId[] attackers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking));
    }

    static void Meet(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        Assert.All(blocks, x => Assert.Equal(x.Attacker, game.State.Object(x.Blocker).Blocking));
    }

    static void Finish(Game game)
    {
        foreach (var step in new[] { Step.CombatDamage, Step.EndCombat })
            Combat(game, step, []);
        game.Emit(new CombatEnded());
    }

    static bool Attacks(Game game, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [attacker]);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    /// <summary>Whether these creatures of the other player may all block an attacker.</summary>
    static bool Blocks(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], [.. blockers.Select(x => (x, attacker))]);
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = blockers.All(x => game.State.Object(x).Blocking == attacker);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>Makes mana of a source with this much in the pool, nothing using the stack: what is in the pool then, or null if it can't.</summary>
    static string Makes(Game game, ObjectId source, Color? color = null, string mana = "", string text = "add")
    {
        Pool(game, mana);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = (LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color)
            ?? actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        if (action is not null)
            Assert.Empty(game.State.Stack);
        return action is null ? null : Pooled(game);
    }

    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>A land played that comes tapped and makes one color of mana; untapped for what follows.</summary>
    static ObjectId Slow(Game game, string name, string makes)
    {
        var it = PlayLand(game, name);
        Assert.True(Tapped(game, it));
        Assert.Equal(makes, TapsFor(game, it));
        game.Emit(new Untapped(it));
        return it;
    }

    [Fact]
    public void Conch_Horn_draws_two_and_puts_one_of_the_hand_on_top()
    {
        var game = Start(new Do("Kept"));
        var it = Play(game, "Conch Horn", "{2}");
        var kept = Hold(game, Creature("Kept"));
        var cards = Deck(game, Creature("A"), Creature("B"));
        Give(game, it, "{1}{T}");
        Assert.Equal(("Hand,Hand,Library", "Kept", 2, 41), (Zones(game, [.. cards, kept]), OnTop(game), Hand(game), Library(game)));
    }

    [Fact]
    public void Conch_Horn_may_put_back_a_card_just_drawn()
    {
        var game = Start(new Do("B"));
        var it = Enter(game, "Conch Horn");
        Deck(game, Creature("A"), Creature("B"));
        Give(game, it, "{1}{T}");
        Assert.Equal(("B", 1), (OnTop(game), Hand(game)));
    }

    [Fact]
    public void Pilfering_Imp_takes_a_nonland_card_of_your_choice()
    {
        var game = Start(new Do("Plains|Prize"));
        var it = Play(game, "Pilfering Imp", "{B}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId[] held = [Hold(game, Creature("Junk"), P1), Hold(game, Cards.Basic("Plains"), P1), Hold(game, Creature("Prize"), P1)];
        OnlyAsASorcery(game, it, "{1}{B}{T}");
        Give(game, it, "{1}{B}{T}");
        Assert.Equal("Hand,Hand,Graveyard", Zones(game, held));
        Assert.All(held, x => Assert.True(Showed(game, x)));
    }

    [Theory]
    [InlineData("Shock", "Bolt")]
    [InlineData("Bolt", "Shock")]
    public void Mishras_Research_Desk_lends_the_chosen_card_until_the_end_of_your_next_turn(string chosen, string other)
    {
        var game = Start(new Do(chosen));
        var it = Play(game, "Mishra's Research Desk", "{1}");
        ObjectId shock = Top(game, Named("Shock")), bolt = Top(game, Named("Shock") with { Name = "Bolt" });
        var (mine, left) = chosen == "Shock" ? (shock, bolt) : (bolt, shock);
        Give(game, it, "{1}{T}");
        Assert.Equal(("Exile,Exile", 0), (Zones(game, mine, left), Hand(game)));
        Assert.False(Castable(game, mine, ""));
        foreach (var turn in new[] { P0, P1, P0 })
        {
            if (turn != P0 || game.State.Turn > 1) Next(game, turn);
            Assert.Equal((true, false, false), (CanCast(game, mine), CanCast(game, left), CanCast(game, mine, P1)));
        }
        Next(game, P1);
        Assert.False(CanCast(game, mine) || CanCast(game, left), other);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mishras_Research_Desk_unearthed_is_exiled_however_it_goes(bool used)
    {
        var game = Start();
        var it = Bury(game, Named("Mishra's Research Desk"));
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{1}{R}"));
        Begin(game, Step.Main1);
        Pay(game, it, "{1}{R}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        if (used)
        {
            var top = Deck(game, Creature("A"), Creature("B"));
            Give(game, it, "{1}{T}");
            Assert.Equal("Exile,Exile", Zones(game, top));
        }
        else
            Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 1)]
    [InlineData(20, 1)]
    public void Spiked_Pit_Trap_deals_5_and_from_ten_on_makes_a_Treasure(int roll, int treasures)
    {
        var game = Start(new Do("Foe"));
        Next(game, P1);
        var it = Play(game, "Spiked Pit Trap", "{1}");
        ObjectId foe = Foe(game, "Foe", 2, 6), other = Foe(game, "Other");
        Roll(game, roll);
        Give(game, it, "{5}{T}");
        Assert.Equal(("5 0", treasures, treasures), (Damages(game, foe, other), On(game, "Treasure"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("Artifact", 1)]
    [InlineData("Enchantment", 1)]
    [InlineData("Artifact|Enchantment", 2)]
    [InlineData("Artifact Enchantment", 2)]
    public void Roadside_Reliquary_draws_for_an_artifact_and_for_an_enchantment(string things, int drawn)
    {
        var game = Start();
        var it = PlayLand(game, "Roadside Reliquary");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Put(game, Relic(), P1);
        Put(game, Idol(), P1);
        foreach (var thing in things.Split('|').Where(x => x != ""))
            Put(game, Plain("Thing", "{1}", thing), P0);
        Give(game, it, "{2}{T}");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Werewolf", false, Zone.Graveyard, 0)]
    [InlineData("Bear", false, Zone.Battlefield, 3)]
    [InlineData("Werewolf", true, Zone.Battlefield, 0)]
    public void Silver_Bolt_deals_3_and_destroys_a_Werewolf_it_has_hurt(string type, bool shielded, Zone zone, int damage)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Silver Bolt", "{1}");
        ObjectId foe = Foe(game, "Foe", 3, 6, type), other = Foe(game, "Other", 3, 6, "Werewolf");
        if (shielded) Wear(game, "Inviolability", foe, P1);
        Give(game, it, "{3}{T}");
        Assert.Equal((zone, Zone.Battlefield, 0), (In(game, foe), In(game, other), Damage(game, other)));
        if (zone == Zone.Battlefield) Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void Invasion_of_Vryn_draws_three_and_discards_one_and_turns_into_a_Mage_Ring_that_copies_spells()
    {
        var game = Start(new Do("Junk"));
        Hold(game, Creature("Junk"));
        var it = Play(game, "Invasion of Vryn // Overloaded Mage-Ring", "{3}{U}");
        Assert.Equal((3, 37, 1, 4), (Hand(game), Library(game), Buried(game), Counters(game, it, "defense")));
        Count(game, it, "defense", -4);
        Assert.Equal("Colorless Artifact", Looks(game, it).Replace("Blue", "Colorless"));
        Assert.False(Offered(game, it, "{1}{T}"));
        Cast(game, Creature("Hound"), settle: false);
        Give(game, it, "{1}{T}", settle: false);
        ResolveTop(game);
        Assert.Equal((0, 2), (On(game, "Hound"), game.State.Stack.Count));
        Settle(game);
        Assert.Equal((2, 1), (On(game, "Hound"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Foe", 18, 2)]
    [InlineData("P1", 16, 0)]
    public void Overloaded_Mage_Ring_copies_your_spell_with_new_targets_but_not_theirs(string anew, int life, int damage)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Invasion of Vryn // Overloaded Mage-Ring");
        Settle(game);
        Count(game, it, "defense", -4);
        var foe = Foe(game, "Foe", 2, 6);
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, it, "{1}{T}"));
        Settle(game);
        Cast(game, "Shock", settle: false);
        Give(game, it, "{1}{T}", settle: false);
        Wants(game, anew);
        Settle(game);
        Assert.Equal((18, life, damage), (Life(game), Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Foe", 18, 2)]
    [InlineData("P1", 16, 0)]
    public void Mirrorpool_copies_your_instant_or_sorcery(string anew, int life, int damage)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Slow(game, "Mirrorpool", "C");
        var foe = Foe(game, "Foe", 2, 6);
        Cast(game, Creature("Hound"), settle: false);
        Assert.False(Offered(game, it, "{3}", "spell"));
        Settle(game);
        Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, it, "{3}", "spell"));
        Settle(game);
        Cast(game, "Shock", settle: false);
        Assert.False(Offered(game, it, "{R}{R}{R}", "spell"));
        Pool(game, "{3}");
        Give(game, it, "{3}{T}", "spell", settle: false);
        Wants(game, anew);
        Settle(game);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Mirrorpool_copies_your_creature_as_printed()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Slow(game, "Mirrorpool", "C");
        Foe(game);
        Assert.False(Offered(game, it, "{5}", "creature"));
        var mine = Mine(game, "Mine", 3, 1, "Elk");
        Count(game, mine, "+1/+1", 2);
        game.Emit(new Tapped(mine));
        Assert.False(Offered(game, it, "{G}{G}{G}{G}{G}", "creature"));
        Give(game, it, "{5}{T}", "creature");
        Assert.Equal(("3/1 Green Creature Elk", false, 2), (Made(game), Tapped(game, Tokens(game)[0].Id), On(game, "Mine")));
    }

    [Fact]
    public void Gnottvold_Slumbermound_trades_a_land_for_a_Troll()
    {
        var game = Start(new Do("Plains"));
        var it = Slow(game, "Gnottvold Slumbermound", "R");
        ObjectId plains = Land(game, "Plains", P1), island = Land(game, "Island", P1);
        Give(game, it, "{3}{R}{G}{G}{T}");
        Assert.Equal(("Graveyard,Battlefield", "4/4 Green Creature Troll Warrior", true), (Zones(game, plains, island), Made(game), Has(game, Tokens(game)[0].Id, "Trample")));
    }

    [Fact]
    public void Mardu_Monument_finds_a_basic_land_and_makes_three_Warriors()
    {
        var game = Start(new Do("Forest|Blood Crypt|Swamp"));
        ObjectId dual = Shelve(game, Named("Blood Crypt")), swamp = Shelve(game, Cards.Basic("Swamp"));
        var it = Play(game, "Mardu Monument", "{2}");
        Assert.Equal(("Library,Hand", 1, true, true), (Zones(game, dual, swamp), Hand(game), Showed(game, swamp), Shuffled(game)));
        OnlyAsASorcery(game, it, "{2}{R}{W}{B}{T}");
        var old = Mine(game, type: "Warrior");
        Give(game, it, "{2}{R}{W}{B}{T}");
        Assert.Equal("1/1 Red Creature Warrior; 1/1 Red Creature Warrior; 1/1 Red Creature Warrior", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal("Menace,Haste", Words(game, x.Id, "Menace", "Haste")));
        Assert.Equal("", Words(game, old, "Menace", "Haste"));
        Next(game, P1);
        Assert.All(Tokens(game), x => Assert.Equal("", Words(game, x.Id, "Menace", "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skemfar_Elderhall_withers_a_creature_not_yours_if_there_is_one(bool there)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Slow(game, "Skemfar Elderhall", "G");
        var mine = Mine(game);
        var foe = there ? Foe(game, "Foe", 3, 3) : default;
        OnlyAsASorcery(game, it, "{2}{B}{B}{G}{T}");
        Give(game, it, "{2}{B}{B}{G}{T}");
        Assert.Equal(("2/2", "1/1 Green Creature Elf Warrior; 1/1 Green Creature Elf Warrior"), (PT(game, mine), Made(game)));
        if (!there) return;
        Assert.Equal("1/1", PT(game, foe));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Surtland_Frostpyre_scries_2_and_burns_each_creature()
    {
        var game = Start();
        var it = Slow(game, "Surtland Frostpyre", "R");
        ObjectId mine = Mine(game, "Mine", 2, 3), foe = Foe(game, "Foe", 2, 3), small = Foe(game, "Small");
        OnlyAsASorcery(game, it, "{2}{U}{U}{R}{T}");
        Give(game, it, "{2}{U}{U}{R}{T}");
        Assert.Equal(("2", "2 2", Zone.Graveyard, "20:20"), (Scried(game), Damages(game, mine, foe), In(game, small), Lives(game)));
    }

    [Theory]
    [InlineData("P0", "P1", "Mine", "23:17", "2:1", "5/5", 0)]
    [InlineData("P1", "Foe", "", "20:23", "1:2", "2/2", 3)]
    public void Everything_Pizza_has_something_for_everybody(string fed, string hit, string grown, string lives, string hands, string size, int damage)
    {
        var game = Start(new Aims("Blood Crypt|Forest", fed, hit, grown));
        Shelve(game, Named("Blood Crypt"));
        var it = Play(game, "Everything Pizza", "{2}");
        Assert.Equal((1, 0, true), (Hand(game), game.P0().Hand.Count(x => game.State.Object(x).Card.Name != "Forest"), Now(game, it).Subtypes.Contains("Food")));
        ObjectId mine = Mine(game), foe = Foe(game, "Foe", 2, 6);
        Hold(game, Creature("A"), P1);
        Hold(game, Creature("B"), P1);
        Give(game, it, "{2}{W}{U}{B}{R}{G}{T}");
        Assert.Equal((lives, hands, size, damage), (Lives(game), Hands(game), PT(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData("P0", "P1", "20:17", 0)]
    [InlineData("P1", "Foe", "20:20", 3)]
    public void Denethor_Stone_Seer_crowns_a_player_and_burns(string crowned, string hit, string lives, int damage)
    {
        var game = Start(new Aims(crowned, hit));
        var it = Play(game, "Denethor, Stone Seer", "{1}{U}");
        Assert.Equal("2", Scried(game));
        var foe = Foe(game, "Foe", 2, 6);
        Answers(game, new Aims(crowned, hit));
        Give(game, it, "{3}{R}{T}");
        Assert.Equal((crowned, lives, damage), ("P" + game.State.Monarch?.Value, Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("P1", "20:17", "1:0")]
    [InlineData("P0", "17:20", "0:1")]
    public void Immersturm_Skullcairn_deals_3_and_strips_a_card(string who, string lives, string hands)
    {
        var game = Start(new Do(who));
        var it = Slow(game, "Immersturm Skullcairn", "B");
        Hold(game, Creature("A"));
        Hold(game, Creature("B"), P1);
        OnlyAsASorcery(game, it, "{1}{B}{R}{R}{T}");
        Give(game, it, "{1}{B}{R}{R}{T}");
        Assert.Equal((lives, hands), (Lives(game), Hands(game)));
    }

    [Theory]
    [InlineData("Blood Crypt", true, true, Zone.Graveyard)]
    [InlineData("Blood Crypt", false, true, Zone.Graveyard)]
    [InlineData("Blood Crypt", true, false, Zone.Graveyard)]
    [InlineData("Darksteel Citadel", true, true, Zone.Battlefield)]
    public void Demolition_Field_trades_a_nonbasic_land_for_basics(string land, bool mine, bool theirs, Zone zone)
    {
        var game = Start(new Do(land, yes: mine), new Do(yes: theirs));
        var it = PlayLand(game, "Demolition Field");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Land(game, "Plains", P1);
        Land(game, land);
        Assert.False(Offered(game, it, "{2}"));
        var target = Land(game, land, P1);
        Give(game, it, "{2}{T}");
        Assert.Equal((zone, mine ? 1 : 0, theirs ? 2 : 1), (In(game, target), On(game, "Forest"), On(game, "Plains", P1)));
        Assert.Equal((mine, theirs), (Shuffled(game), Shuffled(game, P1)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest"), x => Assert.False(x.Tapped));
    }

    [Fact]
    public void Magus_of_the_Wheel_gives_everyone_a_new_seven()
    {
        var game = Start();
        var it = Play(game, "Magus of the Wheel", "{2}{R}");
        ObjectId[] held = [Hold(game, Creature("A")), Hold(game, Creature("B")), Hold(game, Creature("C"), P1)];
        Give(game, it, "{1}{R}{T}");
        Assert.Equal(("7:7", 33, 33, "Graveyard,Graveyard,Graveyard"), (Hands(game), Library(game), Library(game, P1), Zones(game, held)));
    }

    [Theory]
    [InlineData("Theirs", "Exile,Graveyard")]
    [InlineData("Ours", "Graveyard,Exile")]
    [InlineData("", "Graveyard,Graveyard")]
    public void Jack_o_Lantern_exiles_up_to_one_card_and_draws(string aim, string zones)
    {
        var game = Start(new Do(aim, few: true));
        var it = Play(game, "Jack-o'-Lantern", "{1}");
        ObjectId theirs = Bury(game, Creature("Theirs"), P1), ours = Bury(game, Creature("Ours"));
        Assert.Null(Makes(game, it, Color.Red, "{1}"));
        Give(game, it, "{1}{T}");
        Assert.Equal((zones, 1), (Zones(game, theirs, ours), Hand(game)));
        Wants(game, says: "red");
        Assert.Null(Makes(game, it, Color.Red));
        Assert.Equal(("R", Zone.Exile), (Makes(game, it, Color.Red, "{1}"), In(game, it)));
    }

    [Theory]
    [InlineData("P1", "Exile,Graveyard")]
    [InlineData("P0", "Graveyard,Exile")]
    public void Stone_of_Erech_denies_the_dead_and_empties_a_graveyard(string who, string zones)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Stone of Erech", "{1}");
        ObjectId foe = Put(game, "Solemn Simulacrum", P1), mine = Mine(game), relic = Put(game, Relic(), P1);
        Settle(game);
        var hand = Hand(game, P1);
        Dies(game, foe);
        Dies(game, mine);
        Dies(game, relic);
        Assert.Equal(("Exile,Graveyard,Graveyard", hand), (Zones(game, foe, mine, relic), Hand(game, P1)));
        Give(game, it, "{2}{T}");
        Assert.Equal((zones, 1), (Zones(game, relic, mine), Hand(game)));
        Assert.Equal(who == "P0" ? Zone.Exile : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Candy_Trail_scries_and_is_eaten_for_3_life_and_a_card()
    {
        var game = Start();
        var it = Play(game, "Candy Trail", "{1}");
        Assert.Equal(("2", "Colorless Artifact Clue Food"), (Scried(game), Looks(game, it)));
        Give(game, it, "{2}{T}");
        Assert.Equal(("23:20", 1), (Lives(game), Hand(game)));
    }

    [Fact]
    public void Infernal_Idol_makes_black_mana_and_draws_two_for_2_life()
    {
        var game = Start();
        var it = Play(game, "Infernal Idol", "{3}");
        Assert.Equal("B", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Give(game, it, "{1}{B}{B}{T}");
        Assert.Equal(("18:20", "2:0"), (Lives(game), Hands(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Savage_Gorilla_shrinks_a_creature_and_draws_if_it_is_still_there(bool there)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Savage Gorilla", "{4}{G}");
        ObjectId foe = Foe(game, "Foe", 5, 5), other = Foe(game, "Other");
        Give(game, it, "{U}{B}{T}", settle: false);
        if (!there) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((there ? 1 : 0, "2/2"), (Hand(game), PT(game, other)));
        if (!there) return;
        Assert.Equal("2/2", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("Away", 2)]
    [InlineData("", 0)]
    [InlineData("Away|Kept", 3)]
    public void Credit_Voucher_trades_any_number_of_cards(string wants, int traded)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Credit Voucher", "{2}");
        ObjectId kept = Hold(game, Creature("Kept")), one = Hold(game, Creature("Away")), two = Hold(game, Creature("Away"));
        Give(game, it, "{2}{T}");
        var returned = game.Log.OfType<LibraryShuffled>().LastOrDefault(x => x.EffectOf is not null)?.Order ?? [];
        Assert.Equal((3, 40), (Hand(game), Library(game)));
        Assert.Equal((traded, traded == 3), (new[] { kept, one, two }.Count(returned.Contains), returned.Contains(kept)));
    }

    [Fact]
    public void Blight_Keeper_drains_4()
    {
        var game = Start();
        var it = Play(game, "Blight Keeper", "{B}");
        Assert.True(Has(game, it, "Flying"));
        Give(game, it, "{7}{B}{T}");
        Assert.Equal("24:16", Lives(game));
    }

    [Theory]
    [InlineData("A", "Hand,Graveyard,Library")]
    [InlineData("B", "Graveyard,Hand,Library")]
    public void Orazca_Puzzle_Door_keeps_one_of_two_and_buries_the_other(string kept, string zones)
    {
        var game = Start(new Do(kept));
        var it = Play(game, "Orazca Puzzle-Door", "{U}");
        var cards = Deck(game, Creature("A"), Creature("B"), Creature("C"));
        Give(game, it, "{1}{T}");
        Assert.Equal(zones, Zones(game, cards));
    }

    [Theory]
    [InlineData(true, "Relic", 41)]
    [InlineData(false, "Forest", 40)]
    public void Sequestered_Stash_mills_five_and_may_put_an_artifact_back(bool yes, string top, int left)
    {
        var game = Start(new Do("Hound|Relic", yes: yes));
        var it = PlayLand(game, "Sequestered Stash");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Deck(game, Creature("Hound"), Relic(), Creature("C"), Creature("D"), Creature("E"));
        Give(game, it, "{4}{T}");
        Assert.Equal((top, left, yes ? 5 : 6), (OnTop(game), Library(game), Buried(game)));
    }

    [Fact]
    public void Ixallis_Keeper_makes_a_creature_huge_for_the_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Ixalli's Keeper", "{1}{G}");
        ObjectId mine = Mine(game), other = Mine(game, "Other");
        Give(game, it, "{7}{G}{T}");
        Assert.Equal(("7/7 2/2", true, false), (PTs(game, mine, other), Has(game, mine, "Trample"), Has(game, other, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Bretagard_Stronghold_builds_up_to_two_of_your_creatures()
    {
        var game = Start(new Do("Foe|A|B"));
        var it = Slow(game, "Bretagard Stronghold", "G");
        ObjectId a = Mine(game, "A"), b = Mine(game, "B"), c = Mine(game, "C"), foe = Foe(game);
        OnlyAsASorcery(game, it, "{G}{W}{W}{T}");
        Give(game, it, "{G}{W}{W}{T}");
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, a, b, c, foe));
        Assert.Equal(["Vigilance,Lifelink", "Vigilance,Lifelink", "", ""], new[] { a, b, c, foe }.Select(x => Words(game, x, "Vigilance", "Lifelink")));
        Next(game, P1);
        Assert.Equal(("3/3", "", 1), (PT(game, a), Words(game, a, "Vigilance", "Lifelink"), Counters(game, a)));
    }

    [Theory]
    [InlineData("P1", 40)]
    [InlineData("P1", 2)]
    [InlineData("P0", 40)]
    public void Jesters_Cap_exiles_three_cards_of_a_library(string whose, int size)
    {
        var game = Start(new Do(whose + "|X|Y|Z"));
        var it = Play(game, "Jester's Cap", "{4}");
        var who = whose == "P1" ? P1 : P0;
        if (size == 2)
            foreach (var card in game.State.Player(who).Library) game.MoveToZone(card, Zone.Hand);
        ObjectId[] cards = [.. new[] { "X", "Y", "Z" }.Take(size).Select(x => Shelve(game, Creature(x), who))];
        Give(game, it, "{2}{T}");
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.Equal((size == 2 ? 0 : 40, size == 2 ? 2 : 3), (Library(game, who), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
        if (size > 2) Assert.True(Shuffled(game, who));
    }

    [Theory]
    [InlineData("Island|Swamp|Mountain", 3)]
    [InlineData("Island|Mountain", 2)]
    public void Gem_of_Becoming_finds_an_Island_a_Swamp_and_a_Mountain(string there, int found)
    {
        var game = Start(new Do("Island|Swamp|Mountain"));
        var it = Play(game, "Gem of Becoming", "{3}");
        List<ObjectId> cards = [.. there.Split('|').Select(x => Shelve(game, Cards.Basic(x))), .. there.Split('|').Select(x => Shelve(game, Cards.Basic(x)))];
        Give(game, it, "{3}{T}");
        var held = game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order();
        Assert.Equal((found, string.Join("|", there.Split('|').Order()), true), (Hand(game), string.Join("|", held), Shuffled(game)));
        Assert.All(game.P0().Hand, x => Assert.True(Showed(game, x)));
    }

    [Fact]
    public void Wintermoon_Mesa_taps_two_lands()
    {
        var game = Start(new Do("Plains"));
        var it = Slow(game, "Wintermoon Mesa", "C");
        Assert.False(Offered(game, it, "{2}"));
        ObjectId a = Put(game, "Plains", P1), b = Put(game, "Plains", P1), c = Put(game, "Island", P1);
        Give(game, it, "{2}{T}");
        Assert.Equal((true, true, false), (Tapped(game, a), Tapped(game, b), Tapped(game, c)));
    }

    [Fact]
    public void Wave_Elemental_taps_up_to_three_that_dont_fly()
    {
        var game = Start(new Do("Flyer|A|B|C|D"));
        var it = Play(game, "Wave Elemental", "{2}{U}{U}");
        ObjectId[] foes = [Foe(game, "A"), Foe(game, "B"), Foe(game, "C"), Foe(game, "D"), Flyer(game)];
        Give(game, it, "{U}{T}");
        Assert.Equal([true, true, true, false, false], foes.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Coal_Golem_burns_down_to_red_mana()
    {
        var game = Start();
        var it = Play(game, "Coal Golem", "{5}");
        Assert.Null(Makes(game, it, mana: "{2}"));
        Assert.Equal(("RRR", Zone.Graveyard), (Makes(game, it, mana: "{3}"), In(game, it)));
    }

    [Fact]
    public void Verdant_Eidolon_becomes_three_mana_of_one_color()
    {
        var game = Start(new Do(says: "blue"));
        var it = Play(game, "Verdant Eidolon", "{3}{G}");
        Assert.Null(Makes(game, it, mana: "{1}"));
        Assert.Equal(("UUU", Zone.Graveyard), (Makes(game, it, mana: "{G}"), In(game, it)));
    }

    [Theory]
    [InlineData("Verdant Eidolon")]
    [InlineData("Sandstorm Eidolon")]
    [InlineData("Enigma Eidolon")]
    public void Verdant_Sandstorm_and_Enigma_Eidolon_come_back_for_your_multicolored_spells(string name)
    {
        var game = Start(new Do(yes: false));
        var it = Bury(game, Named(name));
        Cast(game, Creature("Gold", cost: "{W}{U}"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Wants(game);
        Cast(game, Creature("Plain", cost: "{W}"));
        Theirs(game, Creature("Gold", cost: "{W}{U}"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Cast(game, Creature("Gold", cost: "{W}{U}"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Hand, 1), (In(game, it), game.State.Stack.Count));
    }

    [Fact]
    public void Sandstorm_Eidolon_keeps_a_creature_from_blocking_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Sandstorm Eidolon", "{3}{R}");
        ObjectId mine = Mine(game), foe = Foe(game), other = Foe(game, "Other");
        Give(game, it, "{R}");
        Assert.Equal((false, true), (Blocks(game, mine, foe), Blocks(game, mine, other)));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, mine, foe));
    }

    [Theory]
    [InlineData("P1", 43, 37)]
    [InlineData("P0", 37, 43)]
    public void Enigma_Eidolon_mills_a_player_three(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Enigma Eidolon", "{3}{U}");
        Give(game, it, "{U}");
        Assert.Equal((mine > 40 ? 40 : mine, theirs > 40 ? 40 : theirs), (Library(game), Library(game, P1)));
        Assert.Equal(who == "P1" ? (1, 3) : (4, 0), (Buried(game), Buried(game, P1)));
    }

    [Fact]
    public void Lifespark_Spellbomb_wakes_a_land_for_the_turn()
    {
        var game = Start(new Do("Plains"));
        var it = Play(game, "Lifespark Spellbomb", "{1}");
        ObjectId plains = Land(game, "Plains"), other = Land(game, "Island");
        Give(game, it, "{G}", "land");
        Assert.Equal(("3/3 Colorless Creature Land Plains", "Colorless Land Island"), (Looks(game, plains), Looks(game, other)));
        game.Emit(new Untapped(plains));
        Assert.True(Attacks(game, plains));
        Next(game, P1);
        Assert.Equal("Colorless Land Plains", Looks(game, plains));
    }

    [Theory]
    [InlineData("Lifespark Spellbomb", "{1}", "{1}")]
    [InlineData("Aether Spellbomb", "{1}", "{1}")]
    [InlineData("Surgical Skullbomb", "{1}", "{1}")]
    [InlineData("Dross Skullbomb", "{1}", "{1}")]
    public void Lifespark_and_Aether_Spellbomb_and_Surgical_and_Dross_Skullbomb_draw_a_card(string name, string cost, string mana)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Foe(game);
        Give(game, it, mana, ": draw a card");
        Assert.Equal(("1:0", 1), (Hands(game), On(game, "Foe", P1)));
    }

    [Fact]
    public void Theorists_Proxy_empowers_a_Jace()
    {
        var game = Start();
        Next(game, P1);
        Play(game, "Theorist's Proxy", "{1}{U}");
        var jace = Tokens(game).Single().Id;
        Assert.Equal(("Blue Planeswalker Jace", 3), (Looks(game, jace), Counters(game, jace, "loyalty")));
        Enter(game, "Theorist's Proxy");
        Assert.Equal((1, 6), (Tokens(game).Count, Counters(game, jace, "loyalty")));
        Next(game, P0);
        Use(game, jace, "surveil");
        Assert.Equal(("1", 5), (Scried(game, true), Counters(game, jace, "loyalty")));
        Next(game, P1);
        Next(game, P0);
        Use(game, jace, "draw a card");
        Assert.Equal((2, 1), (Counters(game, jace, "loyalty"), Hand(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Theorists_Proxy_guards_just_the_next_spell(bool another)
    {
        var game = Start(second: new Do("Hound"));
        var it = Enter(game, "Theorist's Proxy");
        if (another)
        {
            Cast(game, Creature("Hound"), settle: false);
            Give(game, it, "{U}", settle: false);
            ResolveTop(game);
            Cast(game, "Counterspell", P1);
            Assert.Equal(0, On(game, "Hound"));
        }
        else
            Give(game, it, "{U}");
        Cast(game, Creature("Hound"), settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(1, On(game, "Hound"));
        Cast(game, Creature("Hound"), settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(1, On(game, "Hound"));
    }

    [Fact]
    public void Savage_Summoning_helps_the_next_creature_spell_not_the_one_already_cast()
    {
        var game = Start(second: new Do("First|Second"));
        ObjectId first = Cast(game, Creature("First"), settle: false), summoning = Cast(game, "Savage Summoning", settle: false);
        ResolveTop(game);
        Assert.Equal(("Stack", "Graveyard"), (Zones(game, first), Zones(game, summoning)));
        Settle(game);
        Assert.Equal(0, Counters(game, first));
        var second = Cast(game, Creature("Second"), settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, 1), (In(game, second), Counters(game, second)));
    }

    [Fact]
    public void Theorists_Proxy_guards_nothing_next_turn()
    {
        var game = Start(second: new Do("Hound"));
        Give(game, Enter(game, "Theorist's Proxy"), "{U}");
        Next(game, P0);
        Cast(game, Creature("Hound"), settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(0, On(game, "Hound"));
    }

    [Fact]
    public void Font_of_Return_brings_back_up_to_three_creatures()
    {
        var game = Start(new Do("Junk|Theirs|A|B|C"));
        var it = Play(game, "Font of Return", "{1}{B}");
        ObjectId[] cards = [Bury(game, Creature("A")), Bury(game, Creature("B")), Bury(game, Creature("C")), Bury(game, Creature("D")), Bury(game, Relic("Junk")), Bury(game, Creature("Theirs"), P1)];
        Give(game, it, "{3}{B}");
        Assert.Equal("Hand,Hand,Hand,Graveyard,Graveyard,Graveyard", Zones(game, cards));
    }

    [Fact]
    public void Rootrunner_sets_a_land_back_and_calls_a_lesser_Spirit()
    {
        var game = Start(new Do("Plains|Big|Bear|Small"));
        var it = Play(game, "Rootrunner", "{2}{G}{G}");
        ObjectId plains = Land(game, "Plains", P1), island = Land(game, "Island", P1);
        ObjectId big = Bury(game, Creature("Big", type: "Spirit", cost: "{3}{G}")), bear = Bury(game, Creature("Bear")), small = Bury(game, Creature("Small", type: "Spirit", cost: "{2}{G}"));
        Give(game, it, "{G}{G}");
        Assert.Equal("Library,Battlefield,Graveyard,Graveyard,Hand", Zones(game, plains, island, big, bear, small));
        Assert.Equal(plains, game.P1().Library[0]);
    }

    [Fact]
    public void Aether_Spellbomb_returns_a_creature_to_its_owner()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Aether Spellbomb", "{1}");
        var foe = Foe(game);
        Wear(game, "Control Magic", foe);
        Assert.Equal(P0, Whose(game, foe));
        Give(game, it, "{U}", "owner's hand");
        Assert.Equal((Zone.Hand, "0:1"), (In(game, foe), Hands(game)));
    }

    [Fact]
    public void Aftermath_Analyst_mills_three_and_returns_all_your_lands()
    {
        var game = Start();
        var cards = Deck(game, Cards.Basic("Forest"), Creature("Hound"), Named("Blood Crypt"), Cards.Basic("Forest"));
        var it = Play(game, "Aftermath Analyst", "{1}{G}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Library", Zones(game, cards));
        var theirs = Bury(game, Cards.Basic("Plains"), P1);
        Give(game, it, "{3}{G}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Library,Graveyard", Zones(game, [.. cards, theirs]));
        Assert.True(Tapped(game, cards[0]) && Tapped(game, cards[2]));
    }

    [Theory]
    [InlineData("Hound")]
    [InlineData("Ship")]
    public void Seedship_Broodtender_raises_a_creature_or_a_Spacecraft(string aim)
    {
        var game = Start(new Do("Relic|Theirs|" + aim));
        var cards = Deck(game, Creature("Hound"), Plain("Ship", "{4}", "Artifact", "Spacecraft"), Relic());
        var it = Play(game, "Seedship Broodtender", "{B}{G}");
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, cards));
        Bury(game, Creature("Theirs"), P1);
        OnlyAsASorcery(game, it, "{3}{B}{G}");
        Give(game, it, "{3}{B}{G}");
        Assert.Equal((1, aim, Zone.Graveyard), (game.State.Battlefield.Count(), game.State.Battlefield.Single().Card.Name, In(game, cards[2])));
    }

    [Fact]
    public void Synod_Sanctum_keeps_your_permanents_and_gives_them_back_to_you()
    {
        var game = Start(new Do("Foe|Mine|Stolen"));
        var it = Play(game, "Synod Sanctum", "{1}");
        ObjectId foe = Foe(game), mine = Mine(game), stolen = Foe(game, "Stolen"), elsewhere = Put(game, Creature("Elsewhere"), P0, Zone.Exile);
        Wear(game, "Control Magic", stolen);
        Pay(game, it, "{2}{T}", "exile target");
        Assert.Equal("Battlefield,Exile,Battlefield", Zones(game, foe, mine, stolen));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}", "exile target");
        Assert.Equal(Zone.Exile, In(game, stolen));
        Give(game, it, "{2}", "return");
        Assert.Equal(("Battlefield,Battlefield,Exile", P0, P0), (Zones(game, mine, stolen, elsewhere), Whose(game, mine), Whose(game, stolen)));
    }

    [Fact]
    public void Grazing_Kelpie_buries_a_card_deep_and_persists_once()
    {
        var game = Start(new Do("Theirs|Ours"));
        var it = Play(game, "Grazing Kelpie", "{3}{U}");
        ObjectId theirs = Bury(game, Creature("Theirs"), P1), ours = Bury(game, Creature("Ours"));
        Give(game, it, "{G}");
        Assert.Equal((Zone.Library, theirs, Zone.Battlefield, 1, "1/2"), (In(game, theirs), game.P1().Library[^1], In(game, it), Counters(game, it, "-1/-1"), PT(game, it)));
        Give(game, it, "{U}");
        Assert.Equal((ours, Zone.Graveyard), (game.P0().Library[^1], In(game, it)));
    }

    [Theory]
    [InlineData("Relic|Idol", "Hand,Hand,Graveyard")]
    [InlineData("Idol", "Graveyard,Hand,Graveyard")]
    [InlineData("Relic", "Hand,Graveyard,Graveyard")]
    public void Restoration_Specialist_recovers_an_artifact_and_an_enchantment(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Restoration Specialist", "{1}{W}");
        ObjectId[] cards = [Bury(game, Relic()), Bury(game, Idol()), Bury(game, Creature("Hound"))];
        Give(game, it, "{W}");
        Assert.Equal(zones, Zones(game, cards));
    }

    [Fact]
    public void Glen_Elendra_Archmage_counters_noncreature_spells_and_persists_once()
    {
        var game = Start(new Do("Hound|Divination"));
        var it = Play(game, "Glen Elendra Archmage", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Theirs(game, Creature("Hound"), settle: false);
        Assert.False(Offered(game, it, "{U}"));
        Settle(game);
        for (var i = 1; i < 3; i++)
        {
            Theirs(game, Named("Divination"), settle: false);
            Give(game, it, "{U}");
            Assert.Equal((0, i == 1 ? Zone.Battlefield : Zone.Graveyard), (Hand(game, P1), In(game, it)));
        }
        Assert.Equal(2, Buried(game, P1));
    }

    [Fact]
    public void Soulsworn_Jury_counters_a_creature_spell_and_cannot_attack()
    {
        var game = Start(new Do("Divination|Hound"));
        var it = Play(game, "Soulsworn Jury", "{2}{W}");
        Assert.False(Attacks(game, it));
        Begin(game, Step.Main2);
        Theirs(game, Named("Divination"), settle: false);
        Assert.False(Offered(game, it, "{1}{U}"));
        Settle(game);
        var hound = Theirs(game, Creature("Hound"), settle: false);
        Give(game, it, "{1}{U}");
        Assert.Equal(Zone.Graveyard, In(game, hound));
    }

    [Fact]
    public void Fugitive_Droid_slips_past_when_an_artifact_has_come()
    {
        var game = Start();
        var it = Play(game, "Fugitive Droid", "{U}");
        var foe = Foe(game);
        Next(game, P1);
        Next(game, P0);
        Theirs(game, Relic());
        Cast(game, Idol());
        Assert.True(Blocks(game, it, foe));
        Begin(game, Step.Main2);
        Cast(game, Relic());
        Assert.False(Blocks(game, it, foe));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, it, foe));
    }

    [Theory]
    [InlineData("Shock", "Mine", true)]
    [InlineData("Electrolyze", "Foe|Mine", true)]
    [InlineData("Shatter", "Relic", true)]
    [InlineData("Shock", "P0", false)]
    [InlineData("Shock", "Foe", false)]
    [InlineData("Divination", "", false)]
    public void Fugitive_Droid_counters_what_targets_your_artifact_or_creature(string spell, string aim, bool counters)
    {
        var game = Start(new Do(spell), new Do(aim));
        var it = Play(game, "Fugitive Droid", "{U}");
        ObjectId mine = Mine(game), relic = Put(game, Relic(), P0);
        Foe(game);
        var cast = Cast(game, Named(spell) with { Keywords = Named(spell).Keywords.Add("Flash") }, P1, settle: false);
        Assert.Equal(counters, Offered(game, it, "{U}"));
        if (!counters) return;
        Give(game, it, "{U}");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, cast, mine, relic));
    }

    [Theory]
    [InlineData("Shock", "P0", true)]
    [InlineData("Shock", "Mine", true)]
    [InlineData("Electrolyze", "Foe|Mine", true)]
    [InlineData("Prodigal Pyromancer", "P0", true)]
    [InlineData("Prodigal Pyromancer", "Mine", true)]
    [InlineData("Prodigal Pyromancer", "P1", false)]
    [InlineData("Shock", "Foe", false)]
    [InlineData("Shatter", "Relic", false)]
    public void Siren_Stormtamer_counters_what_targets_you_or_your_creature(string by, string aim, bool counters)
    {
        var game = Start(new Do(by), new Do(aim));
        var it = Play(game, "Siren Stormtamer", "{U}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId mine = Mine(game, "Mine", 2, 1), relic = Put(game, Relic(), P0);
        Foe(game);
        if (by == "Prodigal Pyromancer")
        {
            var pinger = Put(game, by, P1);
            Pay(game, pinger, "{T}", by: P1, settle: false);
        }
        else
            Cast(game, by, P1, settle: false);
        Assert.Equal((1, counters), (game.State.Stack.Count, Offered(game, it, "{U}")));
        if (!counters) return;
        Give(game, it, "{U}");
        Assert.Equal(("20:20", "Battlefield,Battlefield"), (Lives(game), Zones(game, mine, relic)));
    }

    [Theory]
    [InlineData("P1", "23:17", 0)]
    [InlineData("Foe", "23:20", 3)]
    public void Dragonbroods_Relic_makes_mana_and_a_burning_Dragon(string aim, string lives, int damage)
    {
        var game = Start(new Do(aim + "|Mine", says: "red"));
        var it = Play(game, "Dragonbroods' Relic", "{1}{G}");
        Assert.Null(Makes(game, it, Color.Red));
        var mine = Mine(game);
        Assert.Equal(("R", true, true), (Makes(game, it, Color.Red), Tapped(game, it), Tapped(game, mine)));
        var foe = Foe(game, "Foe", 2, 6);
        OnlyAsASorcery(game, it, "{3}{W}{U}{B}{R}{G}", "create");
        Give(game, it, "{3}{W}{U}{B}{R}{G}", "create");
        var dragon = Tokens(game).Single();
        Assert.Equal(("reliquary dragon", "4/4 White Blue Black Red Green Creature Dragon", "Flying,Lifelink"), (dragon.Card.Name.ToLowerInvariant(), Looks(game, dragon.Id), Words(game, dragon.Id, "Flying", "Lifelink")));
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Renowned_Weaver_becomes_an_enchanted_Spider()
    {
        var game = Start();
        var it = Play(game, "Renowned Weaver", "{G}");
        Give(game, it, "{1}{G}");
        Assert.Equal(("1/3 Green Creature Enchantment Spider", true), (Made(game), Has(game, Tokens(game)[0].Id, "Reach")));
    }

    [Theory]
    [InlineData(true, true, "2:0", 1)]
    [InlineData(false, true, "1:0", 0)]
    [InlineData(true, false, "0:0", 0)]
    public void Melded_Moxite_rummages_and_becomes_a_tapped_Robot(bool yes, bool card, string hands, int buried)
    {
        var game = Start(new Do(yes: yes));
        if (card) Hold(game, Creature("Junk"));
        var it = Play(game, "Melded Moxite", "{1}{R}");
        Assert.Equal((hands, buried), (Hands(game), Buried(game)));
        Give(game, it, "{3}");
        Assert.Equal(("2/2 Colorless Artifact Creature Robot", true), (Made(game), Tapped(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Cogworkers_Puzzleknot_makes_a_Servo_twice()
    {
        var game = Start();
        var it = Play(game, "Cogworker's Puzzleknot", "{2}");
        Assert.Equal("1/1 Colorless Artifact Creature Servo", Made(game));
        Give(game, it, "{1}{W}");
        Assert.Equal("1/1 Colorless Artifact Creature Servo; 1/1 Colorless Artifact Creature Servo", Made(game));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Snake_Basket_lets_out_x_Snakes(int x)
    {
        var game = Start();
        var it = Play(game, "Snake Basket", "{4}");
        OnlyAsASorcery(game, it, "{3}");
        Give(game, it, $"{{{x}}}", x: true);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 Green Creature Snake", x)), Made(game));
    }

    [Theory]
    [InlineData("Mine", 3, 1)]
    [InlineData("Mine", 4, 0)]
    [InlineData("Foe", 3, 1)]
    public void Embereth_Veteran_makes_a_Young_Hero(string aim, int toughness, int grown)
    {
        var game = Start(new Do(aim));
        var it = Play(game, "Embereth Veteran", "{R}");
        Assert.False(Offered(game, it, "{1}"));
        ObjectId mine = Mine(game, "Mine", 2, toughness), foe = Foe(game, "Foe", 2, toughness);
        var hero = aim == "Mine" ? mine : foe;
        Give(game, it, "{1}");
        var role = Tokens(game).Single();
        Assert.Equal((hero, "Colorless Enchantment Aura Role"), (role.AttachedTo.Value, Looks(game, role.Id)));
        if (aim == "Foe") Next(game, P1);
        Fight(game, [hero]);
        Assert.Equal((grown, 0), (Counters(game, hero), Counters(game, aim == "Mine" ? foe : mine)));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(0, 1)]
    public void Cinder_Shade_burns_with_the_power_it_had(int pumped, int damage)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Cinder Shade", "{1}{B}{R}");
        var foe = Foe(game, "Foe", 2, 6);
        for (var i = 0; i < pumped; i++) Pay(game, it, "{B}");
        Assert.Equal($"{1 + pumped}/{1 + pumped}", PT(game, it));
        Give(game, it, "{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void Cinder_Shade_is_small_again_next_turn()
    {
        var game = Start();
        var it = Enter(game, "Cinder Shade");
        Pay(game, it, "{B}");
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Stadium_Headliner_mobilizes_and_deals_damage_for_each_creature_left()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Stadium Headliner", "{R}");
        var foe = Foe(game, "Foe", 2, 9);
        Charge(game, it);
        Assert.Equal(("1/1 Red Creature Warrior", true, true), (Made(game), Tapped(game, Tokens(game)[0].Id), Tokens(game)[0].Attacking));
        Mine(game);
        var late = Mine(game, "Late");
        Give(game, it, "{1}{R}", settle: false);
        Dies(game, late);
        Assert.Equal(2, Damage(game, foe));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("{W}{W}{U}{B}{1}", "P1", 3)]
    [InlineData("{W}{U}{B}{R}{G}", "Foe", 5)]
    [InlineData("{5}", "Foe", 0)]
    public void Heliophial_shines_as_bright_as_its_colors(string mana, string aim, int charges)
    {
        var game = Start(new Do(aim));
        var it = Spending(game, "Heliophial", mana);
        Assert.Equal(charges, Counters(game, it, "charge"));
        var foe = Foe(game, "Foe", 2, 9);
        Give(game, it, "{2}");
        Assert.Equal(aim == "P1" ? (20 - charges, 0) : (20, charges), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Foe", 2)]
    [InlineData("", 0)]
    public void Dragonspark_Reactor_charges_up_for_artifacts_and_blows(string second, int damage)
    {
        var game = Start();
        var it = Play(game, "Dragonspark Reactor", "{1}{R}");
        Assert.Equal(1, Counters(game, it, "charge"));
        Cast(game, Relic());
        Theirs(game, Relic());
        Cast(game, Idol());
        Assert.Equal(2, Counters(game, it, "charge"));
        var foe = Foe(game, "Foe", 2, 9);
        Answers(game, new Aims("P1", second));
        Give(game, it, "{4}");
        Assert.Equal(("20:18", damage), (Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Bloodfire_Kavu_burns_each_creature()
    {
        var game = Start();
        var it = Play(game, "Bloodfire Kavu", "{2}{R}{R}");
        ObjectId mine = Mine(game, "Mine", 2, 3), foe = Foe(game, "Foe", 2, 3);
        Give(game, it, "{R}");
        Assert.Equal(("2 2", "20:20"), (Damages(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mouser_Foundry_makes_a_Robot_coming_and_going(bool used)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Mouser Foundry", "{1}{R}");
        const string robot = "1/1 Colorless Artifact Creature Robot";
        Assert.Equal(robot, Made(game));
        var foe = Foe(game, "Foe", 2, 6);
        if (used) Give(game, it, "{4}{R}");
        else game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(($"{robot}; {robot}", used ? 3 : 0), (Made(game), Damage(game, foe)));
    }

    [Fact]
    public void War_Torch_Goblin_burns_a_blocker()
    {
        var game = Start(new Do("Mine|Idle|Foe"));
        var it = Play(game, "War-Torch Goblin", "{R}");
        ObjectId mine = Mine(game, "Mine", 1, 9), foe = Foe(game, "Foe", 1, 9), idle = Foe(game, "Idle", 1, 9);
        Charge(game, mine);
        Assert.False(Offered(game, it, "{R}"));
        Meet(game, (foe, mine));
        Give(game, it, "{R}");
        Assert.Equal("0 2 0", Damages(game, mine, foe, idle));
    }

    [Fact]
    public void Leonin_Bladetrap_cuts_attackers_on_the_ground()
    {
        var game = Start();
        ObjectId a = Foe(game, "A", 1, 4), b = Foe(game, "B", 1, 4), idle = Foe(game, "Idle", 1, 4), flyer = Flyer(game, toughness: 4);
        Next(game, P1);
        Charge(game, a, b, flyer);
        var it = Play(game, "Leonin Bladetrap", "{3}");
        Give(game, it, "{2}");
        Assert.Equal("2 2 0 0", Damages(game, a, b, idle, flyer));
    }

    [Fact]
    public void Viridian_Scout_shoots_down_a_flyer()
    {
        var game = Start(new Do("Foe|Flyer"));
        var it = Play(game, "Viridian Scout", "{3}{G}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{2}{G}"));
        var flyer = Flyer(game, toughness: 4);
        Give(game, it, "{2}{G}");
        Assert.Equal("0 2", Damages(game, foe, flyer));
    }

    [Fact]
    public void Tinder_Wall_burns_what_it_blocks_or_makes_mana()
    {
        var game = Start(new Do("Other|Foe"));
        var it = Play(game, "Tinder Wall", "{G}");
        Assert.False(Attacks(game, it));
        ObjectId foe = Foe(game, "Foe", 1, 4), other = Foe(game, "Other", 1, 4), mine = Mine(game);
        Next(game, P1);
        Charge(game, foe, other);
        Assert.False(Offered(game, it, "{R}", "damage"));
        Meet(game, (it, foe), (mine, other));
        Give(game, it, "{R}", "damage");
        Assert.Equal("2 0", Damages(game, foe, other));
        it = Put(game, "Tinder Wall");
        Assert.Equal(("RR", Zone.Graveyard), (Makes(game, it), In(game, it)));
    }

    [Theory]
    [InlineData("Mine", "3 0 0")]
    [InlineData("Foe", "0 3 0")]
    public void Soldier_Replica_strikes_an_attacker_or_a_blocker(string aim, string damages)
    {
        var game = Start(new Do("Idle|" + aim));
        var it = Play(game, "Soldier Replica", "{3}");
        ObjectId mine = Mine(game, "Mine", 1, 9), foe = Foe(game, "Foe", 1, 9), idle = Foe(game, "Idle", 1, 9);
        Assert.False(Offered(game, it, "{1}{W}"));
        Charge(game, mine);
        Meet(game, (foe, mine));
        Give(game, it, "{1}{W}");
        Assert.Equal(damages, Damages(game, mine, foe, idle));
    }

    [Fact]
    public void Festering_Evil_gnaws_every_upkeep_of_yours_and_goes_out_with_3()
    {
        var game = Start();
        var it = Play(game, "Festering Evil", "{3}{B}{B}");
        ObjectId mine = Mine(game, "Mine", 2, 5), foe = Foe(game, "Foe", 2, 5);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("19:19", "1 1"), (Lives(game), Damages(game, mine, foe)));
        Give(game, it, "{B}{B}");
        Assert.Equal(("16:16", "4 4"), (Lives(game), Damages(game, mine, foe)));
    }

    [Fact]
    public void Blockbuster_burns_the_tapped_and_the_players()
    {
        var game = Start();
        var it = Play(game, "Blockbuster", "{3}{R}{R}");
        ObjectId mine = Mine(game, "Mine", 2, 5), foe = Foe(game, "Foe", 2, 5), awake = Foe(game, "Awake", 2, 5);
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(foe));
        Give(game, it, "{1}{R}");
        Assert.Equal(("17:17", "3 3 0"), (Lives(game), Damages(game, mine, foe, awake)));
    }

    [Theory]
    [InlineData(0, "{R}")]
    [InlineData(4, "{4}{R}")]
    public void Pain_Kami_deals_x(int x, string mana)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Pain Kami", "{2}{R}");
        var foe = Foe(game, "Foe", 2, 9);
        Assert.False(Offered(game, it, "{4}"));
        Give(game, it, mana, x: true);
        Assert.Equal(x, Damage(game, foe));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Giant_Caterpillar_hatches_once_at_the_next_end_step(bool late)
    {
        var game = Start();
        var it = Play(game, "Giant Caterpillar", "{3}{G}");
        if (late) Begin(game, Step.End);
        Give(game, it, "{G}");
        Assert.Empty(Tokens(game));
        if (late) Next(game, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.End, late ? P1 : P0);
        var made = Tokens(game).Single();
        Assert.Equal(("butterfly", "1/1 Green Creature Insect", true), (made.Card.Name.ToLowerInvariant(), Looks(game, made.Id), Has(game, made.Id, "Flying")));
        Next(game, P0, Step.End);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Relic", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Idol", "Battlefield,Graveyard,Battlefield")]
    [InlineData("", "Battlefield,Battlefield,Battlefield")]
    public void Curious_Farm_Animals_gain_3_and_destroy_up_to_one_thing(string aim, string zones)
    {
        var game = Start(new Do(aim == "" ? "" : "Foe|" + aim, few: true));
        var it = Play(game, "Curious Farm Animals", "{W}");
        ObjectId[] things = [Put(game, Relic(), P1), Put(game, Idol(), P1), Foe(game)];
        Give(game, it, "{2}");
        Assert.Equal((zones, "23:20"), (Zones(game, things), Lives(game)));
    }

    [Fact]
    public void Pus_Kami_destroys_a_nonblack_creature_and_calls_a_Spirit()
    {
        var game = Start(new Do("Black|Foe|Seven|Six"));
        var it = Play(game, "Pus Kami", "{5}{B}{B}");
        var black = Foe(game, "Black", cost: "{B}");
        Assert.False(Now(game, it).Colors.IsEmpty || Offered(game, it, "{B}"));
        ObjectId foe = Foe(game), seven = Bury(game, Creature("Seven", type: "Spirit", cost: "{6}{B}")), six = Bury(game, Creature("Six", type: "Spirit", cost: "{5}{B}"));
        Give(game, it, "{B}");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Hand", Zones(game, black, foe, seven, six));
    }

    [Theory]
    [InlineData("{W}{U}", 2, "Battlefield,Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("{W}{W}", 1, "Graveyard,Battlefield,Battlefield,Battlefield,Battlefield")]
    [InlineData("", 0, "Battlefield,Battlefield,Battlefield,Battlefield,Exile")]
    public void Engineered_Explosives_destroys_what_costs_as_much_as_it_has_charges(string mana, int charges, string zones)
    {
        var game = Start();
        ObjectId[] things = [Put(game, Relic(), P0), Foe(game), Put(game, Idol("Idol", "{W}{W}"), P0), Land(game, "Plains", P1), default];
        Make(game, "Treasure", 1, P1);
        things[4] = Tokens(game, P1)[0].Id;
        var it = Spending(game, "Engineered Explosives", mana);
        Assert.Equal(charges, Counters(game, it, "charge"));
        Give(game, it, "{2}");
        Assert.Equal(zones.Replace(",Exile", ""), Zones(game, charges == 0 ? things[..4] : things));
        Assert.Equal(charges == 0 ? 0 : 1, Tokens(game, P1).Count);
    }

    [Fact]
    public void Dauthi_Jackal_kills_a_blocker_from_the_shadow()
    {
        var game = Start(new Do("Mine|Idle|Foe"));
        var it = Play(game, "Dauthi Jackal", "{2}{B}");
        ObjectId mine = Mine(game, "Mine", 1, 9), foe = Foe(game, "Foe", 1, 9), idle = Foe(game, "Idle", 1, 9);
        Assert.False(Blocks(game, it, foe));
        Assert.False(Offered(game, it, "{B}{B}"));
        game.Emit(new StepBegan(Step.Main1, P0));
        Charge(game, mine);
        Meet(game, (foe, mine));
        Give(game, it, "{B}{B}");
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, mine, foe, idle));
    }

    [Theory]
    [InlineData(2, "{4}{W}", "Battlefield,Graveyard,Graveyard,Battlefield")]
    [InlineData(1, "{2}{W}", "Graveyard,Battlefield,Battlefield,Battlefield")]
    public void Dauntless_Dismantler_slows_their_artifacts_and_destroys_those_of_one_cost(int x, string mana, string zones)
    {
        var game = Start(new Do(number: x));
        var it = Play(game, "Dauntless Dismantler", "{1}{W}");
        ObjectId one = Theirs(game, Relic("One")), two = Theirs(game, Relic("Two", "{2}")), mine = Cast(game, Relic("Mine", "{2}")), foe = Theirs(game, Creature("Foe"));
        Assert.Equal((true, true, false, false), (Tapped(game, one), Tapped(game, two), Tapped(game, mine), Tapped(game, foe)));
        Give(game, it, mana, x: true);
        Assert.Equal(zones, Zones(game, one, two, mine, foe));
    }

    [Fact]
    public void Hearth_Kami_destroys_an_artifact_of_that_cost()
    {
        var game = Start(new Do("One|Three|Two", number: 2));
        var it = Play(game, "Hearth Kami", "{1}{R}");
        ObjectId[] relics = [Put(game, Relic("One"), P1), Put(game, Relic("Two", "{2}"), P1), Put(game, Relic("Three", "{3}"), P1)];
        Give(game, it, "{2}", x: true);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, relics));
    }

    [Fact]
    public void Banewhip_Punisher_marks_and_kills()
    {
        var game = Start(new Do("Foe"));
        var clean = Foe(game, "Clean");
        var foe = Foe(game, "Foe", 2, 4);
        var it = Play(game, "Banewhip Punisher", "{2}{B}");
        Assert.Equal((1, "1/3"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
        Wants(game, "Clean|Foe");
        Give(game, it, "{B}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, clean, foe));
        Wants(game, yes: false);
        it = Play(game, "Banewhip Punisher", "{2}{B}");
        Assert.Equal((0, false), (Counters(game, clean, "-1/-1"), Offered(game, it, "{B}")));
    }

    [Fact]
    public void Urborg_Mindsucker_takes_a_card_at_random()
    {
        var asked = new Asked(new Do());
        var game = Start(new Do("P1"), asked);
        var it = Play(game, "Urborg Mindsucker", "{2}{B}");
        foreach (var name in new[] { "A", "B", "C" }) Hold(game, Creature(name), P1);
        Hold(game, Creature("Mine"));
        OnlyAsASorcery(game, it, "{B}");
        Give(game, it, "{B}");
        Assert.Equal(("1:2", 1), (Hands(game), Buried(game, P1)));
        Assert.DoesNotContain(asked.Prompts, x => x.Contains("discard", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("P1", "Hand,Graveyard,Graveyard", "1:1")]
    [InlineData("P0", "Hand,Hand,Hand", "0:3")]
    public void Dementia_Bat_makes_a_player_discard_two_of_their_choice(string who, string zones, string hands)
    {
        var game = Start(new Do(who), new Do("B|C"));
        var it = Play(game, "Dementia Bat", "{4}{B}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId[] held = [Hold(game, Creature("A"), P1), Hold(game, Creature("B"), P1), Hold(game, Creature("C"), P1)];
        Hold(game, Creature("Mine"));
        Give(game, it, "{4}{B}");
        Assert.Equal((zones, hands), (Zones(game, held), Hands(game)));
    }

    [Theory]
    [InlineData("A|B", 2)]
    [InlineData("A|Ours", 1)]
    [InlineData("A", 1)]
    public void Famished_Ghoul_eats_up_to_two_cards_of_one_graveyard(string wants, int eaten)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Famished Ghoul", "{3}{B}");
        ObjectId[] cards = [Bury(game, Creature("A"), P1), Bury(game, Creature("B"), P1), Bury(game, Creature("C"), P1), Bury(game, Creature("Ours"))];
        Give(game, it, "{1}{B}");
        Assert.Equal(eaten, cards.Count(x => In(game, x) == Zone.Exile));
        Assert.Equal("Exile", Zones(game, cards[0]));
    }

    [Fact]
    public void Silverchase_Fox_exiles_an_enchantment()
    {
        var game = Start(new Do("Relic|Idol"));
        var it = Play(game, "Silverchase Fox", "{1}{W}");
        var relic = Put(game, Relic(), P1);
        Assert.False(Offered(game, it, "{1}{W}"));
        var idol = Put(game, Idol(), P1);
        Give(game, it, "{1}{W}");
        Assert.Equal("Battlefield,Exile", Zones(game, relic, idol));
    }

    [Fact]
    public void Major_Teroh_exiles_all_black_creatures()
    {
        var game = Start();
        var it = Play(game, "Major Teroh", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId[] all = [Foe(game, "A", cost: "{B}"), Mine(game, "B", cost: "{B}{G}"), Foe(game), Put(game, Idol("Dark", "{B}"), P1), Bury(game, Creature("Dead", cost: "{B}"), P1)];
        Give(game, it, "{3}{W}{W}");
        Assert.Equal("Exile,Exile,Battlefield,Battlefield,Graveyard", Zones(game, all));
    }

    [Theory]
    [InlineData("Choking Restraints", "{2}{W}", "{3}{W}{W}", "")]
    [InlineData("Path to Redemption", "{1}{W}", "{5}", "1/1 White Creature Ally")]
    public void Choking_Restraints_and_Path_to_Redemption_hold_a_creature_and_then_exile_it(string name, string cost, string mana, string made)
    {
        var game = Start(new Do("Foe"));
        ObjectId foe = Foe(game), mine = Mine(game), other = Foe(game, "Other");
        var it = Play(game, name, cost);
        Assert.False(Blocks(game, mine, foe));
        Next(game, P1);
        Assert.Equal((false, true), (Attacks(game, foe), Attacks(game, other)));
        Assert.Equal(name == "Choking Restraints", Offered(game, it, mana));
        Next(game, P0, Step.Upkeep);
        Give(game, it, mana);
        Assert.Equal(("Exile,Battlefield", made, ""), (Zones(game, foe, other), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Lieutenant_Kirtar_exiles_an_attacker()
    {
        var game = Start(new Do("Idle|Foe"));
        var it = Play(game, "Lieutenant Kirtar", "{1}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId foe = Foe(game), idle = Foe(game, "Idle");
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}{W}"));
        Charge(game, foe);
        Give(game, it, "{1}{W}");
        Assert.Equal("Exile,Battlefield", Zones(game, foe, idle));
    }

    [Theory]
    [InlineData(true, "3 2")]
    [InlineData(false, "0")]
    public void Triangle_of_War_makes_yours_fight_theirs(bool there, string damages)
    {
        var game = Start(new Aims("Mine", "Foe"));
        var it = Play(game, "Triangle of War", "{1}");
        var foe = Foe(game, "Foe", 3, 6);
        Assert.False(Offered(game, it, "{2}"));
        var mine = Mine(game, "Mine", 2, 6);
        Give(game, it, "{2}", settle: false);
        if (!there) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(damages, there ? Damages(game, mine, foe) : Damages(game, mine));
    }

    [Fact]
    public void Culling_Dais_counts_the_culled_and_draws_for_them()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Culling Dais", "{2}");
        Assert.False(Offered(game, it, "", "charge counter on"));
        for (var i = 1; i < 3; i++)
        {
            Mine(game);
            Pay(game, it, "{T}", "sacrifice a creature");
            Assert.Equal((i, 0), (Counters(game, it, "charge"), On(game, "Mine")));
            game.Emit(new Untapped(it));
        }
        Mine(game);
        Give(game, it, "{1}", "draw");
        Assert.Equal((2, 1), (Hand(game), On(game, "Mine")));
    }

    [Fact]
    public void Dedicated_Martyr_gives_3_life()
    {
        var game = Start();
        Give(game, Play(game, "Dedicated Martyr", "{W}"), "{W}");
        Assert.Equal("23:20", Lives(game));
    }

    [Theory]
    [InlineData("card", 1, "3/3")]
    [InlineData("token", 0, "4/4")]
    [InlineData("theirs", 0, "4/4")]
    [InlineData("spell", 0, "4/4")]
    public void Stalactite_Stalker_grows_when_you_descended_and_shrinks_a_creature_by_its_power(string died, int grown, string size)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Stalactite Stalker", "{B}");
        Assert.True(Has(game, it, "Menace"));
        if (died == "spell") Bury(game, Named("Shock"));
        else Dies(game, Put(game, Creature("Dead") with { IsToken = died == "token" }, died == "theirs" ? P1 : P0));
        Begin(game, Step.End);
        Assert.Equal(grown, Counters(game, it));
        var foe = Foe(game, "Foe", 5, 5);
        Give(game, it, "{2}{B}");
        Assert.Equal(size, PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Stalactite_Stalker_does_not_grow_in_their_end_step()
    {
        var game = Start();
        var it = Enter(game, "Stalactite Stalker");
        Next(game, P1);
        Bury(game, Creature("Dead"));
        Begin(game, Step.End, P1);
        Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Night_of_the_Sweets_Revenge_feeds_mana_and_an_army()
    {
        var game = Start();
        var it = Play(game, "Night of the Sweets' Revenge", "{3}{G}");
        Assert.Equal("Colorless Artifact Food", Made(game));
        var food = Put(game, Plain("Snack", "{1}", "Artifact", "Food"), P0);
        var theirs = Put(game, Plain("Snack", "{1}", "Artifact", "Food"), P1);
        Assert.Equal(("G", "G", ""), (TapsFor(game, food), TapsFor(game, Tokens(game)[0].Id), TapsFor(game, theirs)));
        ObjectId mine = Mine(game), foe = Foe(game);
        game.Emit(new Tapped(food));
        game.Emit(new Tapped(Tokens(game)[0].Id));
        OnlyAsASorcery(game, it, "{5}{G}{G}");
        Give(game, it, "{5}{G}{G}");
        var late = Mine(game, "Late");
        game.MoveToZone(food, Zone.Graveyard);
        Assert.Equal("4/4 2/2 2/2", PTs(game, mine, foe, late));
        Assert.Equal("", TapsFor(game, Tokens(game)[0].Id));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Recantation", "{3}{U}{U}")]
    [InlineData("Midsummer Revel", "{3}{G}{G}")]
    [InlineData("Torch Song", "{2}{R}")]
    [InlineData("Rumbling Crescendo", "{3}{R}{R}")]
    public void Recantation_Midsummer_Revel_Torch_Song_and_Rumbling_Crescendo_may_gain_a_verse_in_your_upkeep(string name, string cost)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "verse"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "verse"));
        Wants(game, yes: false);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "verse"));
    }

    [Theory]
    [InlineData(2, "Hand,Hand,Battlefield,Battlefield")]
    [InlineData(0, "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Recantation_returns_up_to_a_permanent_for_each_verse(int verses, string zones)
    {
        var game = Start(new Do("Foe|Plains|Relic|Mine"));
        ObjectId[] things = [Foe(game), Land(game, "Plains", P1), Put(game, Relic(), P1), Mine(game)];
        var it = Enter(game, "Recantation");
        Count(game, it, "verse", verses);
        Give(game, it, "{U}");
        Assert.Equal(zones, Zones(game, things));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Midsummer_Revel_makes_a_Beast_for_each_verse(int verses)
    {
        var game = Start();
        var it = Enter(game, "Midsummer Revel");
        Count(game, it, "verse", verses);
        Give(game, it, "{G}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("3/3 Green Creature Beast", verses)), Made(game));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    public void Torch_Song_burns_for_its_verses(string aim, int life, int damage)
    {
        var game = Start(new Do(aim));
        var it = Enter(game, "Torch Song");
        var foe = Foe(game, "Foe", 2, 9);
        Count(game, it, "verse", 3);
        Give(game, it, "{2}{R}");
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(2, "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData(0, "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Rumbling_Crescendo_destroys_up_to_a_land_for_each_verse(int verses, string zones)
    {
        var game = Start(new Do("Foe|Plains|Island"));
        var it = Enter(game, "Rumbling Crescendo");
        ObjectId[] things = [Land(game, "Plains", P1), Land(game, "Plains", P1), Land(game, "Island", P1), Foe(game)];
        Count(game, it, "verse", verses);
        Give(game, it, "{R}");
        Assert.Equal(zones, Zones(game, things));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void Morcants_Eyes_makes_an_Elf_for_each_in_the_graveyard_itself_among_them(int dead, int made)
    {
        var game = Start();
        var it = Play(game, "Morcant's Eyes", "{1}{G}");
        Assert.Equal("Green Enchantment Kindred Elf", Looks(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("", Scried(game, true));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1", Scried(game, true));
        for (var i = 0; i < dead; i++) Bury(game, Creature("Dead", type: "Elf"));
        Bury(game, Creature("Hound"));
        Bury(game, Creature("Theirs", type: "Elf"), P1);
        OnlyAsASorcery(game, it, "{4}{G}{G}");
        var extra = game.P0().Graveyard.Count(x => game.State.Object(x).Card.Subtypes.Contains("Elf")) - dead;
        Assert.Equal(0, extra);
        Give(game, it, "{4}{G}{G}");
        Assert.Equal(string.Join("; ", Enumerable.Repeat("2/2 Black Green Creature Elf", made)), Made(game));
    }

    [Fact]
    public void Kagemaro_is_as_big_as_your_hand_and_shrinks_all_by_it()
    {
        var game = Start();
        var held = Enumerable.Range(0, 4).Select(_ => Hold(game, Creature("Card"))).ToList();
        var it = Play(game, "Kagemaro, First to Suffer", "{3}{B}{B}");
        Hold(game, Creature("Theirs"), P1);
        Assert.Equal("4/4", PT(game, it));
        ObjectId mine = Mine(game, "Mine", 5, 5), foe = Foe(game, "Foe", 6, 6), small = Foe(game, "Small", 2, 3);
        Give(game, it, "{B}", settle: false);
        game.MoveToZone(held[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(("2/2 3/3", Zone.Graveyard), (PTs(game, mine, foe), In(game, small)));
        Next(game, P1);
        Assert.Equal("5/5 6/6", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData(true, "Battlefield,Hand")]
    [InlineData(false, "Hand,Hand")]
    public void Copper_Gnomes_may_bring_in_an_artifact(bool yes, string zones)
    {
        var game = Start(new Do(yes ? "Hound|Gear" : "", yes: yes, few: !yes));
        var it = Play(game, "Copper Gnomes", "{2}");
        ObjectId gear = Hold(game, Relic("Gear", "{9}")), hound = Hold(game, Creature("Hound"));
        Give(game, it, "{4}");
        Assert.Equal(zones, Zones(game, gear, hound));
    }

    [Fact]
    public void Vessel_of_Malignity_makes_them_exile_two_cards_they_choose()
    {
        var game = Start(new Do("A"), new Do("B|C"));
        var it = Play(game, "Vessel of Malignity", "{1}{B}");
        ObjectId[] held = [Hold(game, Creature("A"), P1), Hold(game, Creature("B"), P1), Hold(game, Creature("C"), P1), Hold(game, Creature("Mine"))];
        OnlyAsASorcery(game, it, "{1}{B}");
        Give(game, it, "{1}{B}");
        Assert.Equal("Hand,Exile,Exile,Hand", Zones(game, held));
    }

    [Fact]
    public void Whirlpool_Warrior_swaps_your_hand_and_then_everyones()
    {
        var game = Start();
        ObjectId[] mine = [Hold(game, Creature("A")), Hold(game, Creature("B"))], theirs = [Hold(game, Creature("C"), P1), Hold(game, Creature("D"), P1), Hold(game, Creature("E"), P1)];
        var it = Play(game, "Whirlpool Warrior", "{2}{U}");
        int Back(ObjectId[] cards, PlayerId who) => game.Log.OfType<LibraryShuffled>().Where(x => x.Player == who && x.EffectOf is not null).Select(x => cards.Count(x.Order.Contains)).LastOrDefault(-1);
        Assert.Equal(("2:3", 40, 2, -1), (Hands(game), Library(game), Back(mine, P0), Back(theirs, P1)));
        mine = [.. game.P0().Hand];
        Hold(game, Creature("F"));
        Give(game, it, "{R}");
        Assert.Equal(("3:3", 40, 40, 2, 3), (Hands(game), Library(game), Library(game, P1), Back(mine, P0), Back(theirs, P1)));
    }

    [Fact]
    public void Samite_Censer_Bearer_shields_each_of_your_creatures_from_1_damage()
    {
        var game = Start();
        var it = Play(game, "Samite Censer-Bearer", "{W}");
        ObjectId a = Mine(game, "A", 2, 9), b = Mine(game, "B", 2, 9), foe = Foe(game, "Foe", 2, 9);
        Give(game, it, "{W}");
        var late = Mine(game, "Late", 2, 9);
        foreach (var hit in new[] { a, b, foe, late }) Hit(game, foe, hit, 3);
        Assert.Equal("2 2 3 3", Damages(game, a, b, foe, late));
        Hit(game, foe, a, 3);
        Hit(game, foe, P0, 1);
        Assert.Equal((5, 19), (Damage(game, a), Life(game)));
    }

    [Fact]
    public void Samite_Censer_Bearer_shields_only_this_turn()
    {
        var game = Start();
        ObjectId mine = Mine(game, "Mine", 2, 9), foe = Foe(game);
        Give(game, Enter(game, "Samite Censer-Bearer"), "{W}");
        Next(game, P1);
        Hit(game, foe, mine, 3);
        Assert.Equal(3, Damage(game, mine));
    }

    [Fact]
    public void Auriok_Replica_holds_off_one_source_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Auriok Replica", "{3}");
        ObjectId other = Foe(game, "Other"), foe = Foe(game), mine = Mine(game, "Mine", 2, 9);
        Give(game, it, "{W}");
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 3);
        Assert.Equal(20, Life(game));
        Hit(game, foe, mine, 3);
        Hit(game, foe, P1, 1);
        Hit(game, other, P0, 1);
        Assert.Equal((3, "19:19"), (Damage(game, mine), Lives(game)));
        Next(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(16, Life(game));
    }

    [Theory]
    [InlineData(true, true, "2:0", 1)]
    [InlineData(false, true, "1:0", 0)]
    [InlineData(true, false, "0:0", 0)]
    public void Bitter_Reunion_rummages_and_hurries_your_creatures(bool yes, bool card, string hands, int buried)
    {
        var game = Start(new Do(yes: yes));
        if (card) Hold(game, Creature("Junk"));
        var it = Play(game, "Bitter Reunion", "{1}{R}");
        Assert.Equal((hands, buried), (Hands(game), Buried(game)));
        ObjectId mine = Mine(game), foe = Foe(game);
        Give(game, it, "{1}");
        Assert.Equal((true, false), (Has(game, mine, "Haste"), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
    }

    [Fact]
    public void Resolute_Watchdog_makes_your_creature_indestructible_for_the_turn()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Resolute Watchdog", "{W}");
        Assert.False(Attacks(game, it));
        ObjectId mine = Mine(game), foe = Foe(game);
        Give(game, it, "{1}");
        Hit(game, foe, mine, 9);
        Assert.Equal((Zone.Battlefield, false), (In(game, mine), Has(game, foe, "Indestructible")));
        Next(game, P1);
        Hit(game, foe, mine, 9);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Dusk_Legion_Sergeant_lets_your_Vampires_persist_this_turn()
    {
        var game = Start();
        var it = Play(game, "Dusk Legion Sergeant", "{1}{B}");
        Assert.True(Has(game, it, "Menace"));
        ObjectId mine = Mine(game, type: "Vampire"), token = Put(game, Creature("Token", type: "Vampire") with { IsToken = true }, P0), bear = Mine(game, "Bear"), foe = Foe(game, type: "Vampire"), later = Mine(game, "Later", type: "Vampire");
        Give(game, it, "{1}{B}");
        Assert.Equal([true, false, false, false], new[] { mine, token, bear, foe }.Select(x => Has(game, x, "Persist")));
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, 1, Zone.Graveyard), (In(game, mine), Counters(game, mine, "-1/-1"), In(game, it)));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Next(game, P1);
        Dies(game, later);
        Assert.Equal(Zone.Graveyard, In(game, later));
    }

    [Fact]
    public void Vial_of_Poison_makes_any_damage_deadly_this_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Vial of Poison", "{1}");
        ObjectId mine = Mine(game), other = Mine(game, "Other"), a = Foe(game, "A", 2, 9), b = Foe(game, "B", 2, 9);
        Give(game, it, "{1}");
        Hit(game, mine, a, 1);
        Hit(game, other, b, 1);
        Assert.Equal("Graveyard,Battlefield", Zones(game, a, b));
        Next(game, P1);
        Hit(game, mine, b, 1);
        Assert.Equal(Zone.Battlefield, In(game, b));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Idol")]
    public void Alseid_of_Lifes_Bounty_protects_a_creature_or_an_enchantment_from_a_color(string aim)
    {
        var game = Start(new Do("Foe|Relic|" + aim, says: "red"));
        var it = Play(game, "Alseid of Life's Bounty", "{W}");
        Assert.True(Has(game, it, "Lifelink"));
        Put(game, Relic(), P0);
        ObjectId red = Foe(game, cost: "{R}"), green = Foe(game, "Green"), own = aim == "Mine" ? Mine(game, "Mine", 2, 9) : Put(game, Idol(), P0);
        Give(game, it, "{1}");
        if (aim == "Mine")
        {
            Hit(game, red, own, 3);
            Assert.Equal(0, Damage(game, own));
            Hit(game, green, own, 2);
            Assert.Equal(2, Damage(game, own));
            Next(game, P1);
            Hit(game, red, own, 3);
            Assert.Equal(3, Damage(game, own));
            return;
        }
        Wants(game, "Idol", P1);
        Cast(game, "Chaos Warp", P1);
        Assert.Equal(Zone.Battlefield, In(game, own));
        Cast(game, "Naturalize", P1);
        Assert.Equal(Zone.Graveyard, In(game, own));
    }

    [Fact]
    public void Twigwalker_pumps_two_creatures()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Twigwalker", "{2}{G}");
        Assert.False(Offered(game, it, "{1}{G}"));
        ObjectId mine = Mine(game), foe = Foe(game), other = Foe(game, "Other");
        Give(game, it, "{1}{G}");
        Assert.Equal("4/4 4/4 2/2", PTs(game, mine, foe, other));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Selfless_Cathar_raises_your_creatures_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Selfless Cathar", "{W}");
        ObjectId a = Mine(game), b = Mine(game, "Other"), foe = Foe(game);
        Give(game, it, "{1}{W}");
        Assert.Equal("3/3 3/3 2/2", PTs(game, a, b, foe));
        Next(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, a, b));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Implement_of_Ferocity_grows_a_creature_and_draws_whenever_it_dies(bool used)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Implement of Ferocity", "{1}");
        Assert.False(Offered(game, it, "{G}"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{G}");
        if (used) Give(game, it, "{G}");
        else Dies(game, it);
        Assert.Equal((used ? 1 : 0, 1), (Counters(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("")]
    public void Cryogen_Relic_draws_coming_and_going_and_stuns_a_tapped_creature(string aim)
    {
        var game = Start(new Do(aim == "" ? "" : "Awake|Foe", few: true));
        var it = Play(game, "Cryogen Relic", "{1}{U}");
        Assert.Equal(1, Hand(game));
        ObjectId foe = Foe(game), awake = Foe(game, "Awake");
        game.Emit(new Tapped(foe));
        Give(game, it, "{1}{U}");
        Assert.Equal((2, aim == "" ? 0 : 1, 0), (Hand(game), Counters(game, foe, "stun"), Counters(game, awake, "stun")));
        Next(game, P1, Step.Untap);
        Combat(game, Step.Untap, []);
        Assert.Equal((aim != "", 0), (Tapped(game, foe), Counters(game, foe, "stun")));
        Next(game, P1, Step.Untap);
        Combat(game, Step.Untap, []);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Cryogen_Relic_draws_when_it_leaves_for_the_hand()
    {
        var game = Start();
        var it = Enter(game, "Cryogen Relic");
        Assert.Equal(1, Hand(game));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(3, Hand(game));
    }

    /// <summary>Whether a destroying blow only taps this creature, and the next one buries it.</summary>
    static bool RegeneratesOnce(Game game, ObjectId by, ObjectId id)
    {
        Hit(game, by, id, 9);
        var lives = In(game, id) == Zone.Battlefield && Tapped(game, id) && Damage(game, id) == 0;
        Hit(game, by, id, 9);
        return lives && In(game, id) == Zone.Graveyard;
    }

    [Fact]
    public void Loxodon_Hierarch_gains_4_life_and_regenerates_each_of_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Loxodon Hierarch", "{2}{G}{W}");
        Assert.Equal("24:20", Lives(game));
        ObjectId a = Mine(game), b = Mine(game, "Other"), foe = Foe(game), strong = Foe(game, "Strong", 9, 9);
        Give(game, it, "{G}{W}");
        Assert.Equal((true, true, false), (RegeneratesOnce(game, strong, a), RegeneratesOnce(game, strong, b), RegeneratesOnce(game, strong, foe)));
    }

    [Fact]
    public void Herbal_Poultice_regenerates_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Spending(game, "Herbal Poultice", "");
        ObjectId foe = Foe(game), other = Foe(game, "Other"), strong = Foe(game, "Strong", 9, 9);
        Give(game, it, "{3}");
        Assert.Equal((true, false), (RegeneratesOnce(game, strong, foe), RegeneratesOnce(game, strong, other)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Pilgrim_of_Justice_stops_a_red_source_once(string hit)
    {
        var game = Start(new Do("Green|Foe"));
        ObjectId green = Foe(game, "Green"), other = Foe(game, "Other", cost: "{R}"), foe = Foe(game, cost: "{R}"), mine = Mine(game, "Mine", 2, 9);
        var it = Play(game, "Pilgrim of Justice", "{2}{W}");
        Hit(game, foe, it, 2);
        Assert.Equal(0, Damage(game, it));
        Give(game, it, "{W}");
        int Taken() => 20 - Life(game) + Damage(game, mine);
        void Strike(ObjectId by)
        {
            if (hit == "P0") Hit(game, by, P0, 2);
            else Hit(game, by, mine, 2);
        }
        Strike(other);
        Strike(green);
        Assert.Equal(4, Taken());
        Strike(foe);
        Assert.Equal(4, Taken());
        Strike(foe);
        Assert.Equal(6, Taken());
    }

    [Theory]
    [InlineData("Burnished Hart", "{3}", "{3}", "Battlefield,Battlefield,Library")]
    [InlineData("Wild-Field Scarecrow", "{3}", "{2}", "Hand,Hand,Library")]
    public void Burnished_Hart_and_Wild_Field_Scarecrow_find_two_basic_lands(string name, string cost, string mana, string zones)
    {
        var game = Start(new Do("Blood Crypt|Island|Swamp"));
        var it = Play(game, name, cost);
        Assert.Equal(name == "Burnished Hart", Attacks(game, it));
        ObjectId[] cards = [Shelve(game, Cards.Basic("Island")), Shelve(game, Cards.Basic("Swamp")), Shelve(game, Named("Blood Crypt"))];
        Give(game, it, mana);
        Assert.Equal((zones, 41, true), (Zones(game, cards), Library(game), Shuffled(game)));
        if (name == "Burnished Hart") Assert.True(Tapped(game, cards[0]) && Tapped(game, cards[1]));
        else Assert.True(Showed(game, cards[0]) && Showed(game, cards[1]));
    }

    [Fact]
    public void Honored_Knight_Captain_brings_a_Soldier_and_an_Equipment()
    {
        var game = Start(new Do("Relic|Blade"));
        var it = Play(game, "Honored Knight-Captain", "{1}{W}");
        Assert.Equal("1/1 White Creature Human Soldier", Made(game));
        ObjectId relic = Shelve(game, Relic()), blade = Shelve(game, Plain("Blade", "{5}", "Artifact", "Equipment"));
        Give(game, it, "{4}{W}{W}");
        Assert.Equal(("Library,Battlefield", false, true), (Zones(game, relic, blade), Tapped(game, blade), Shuffled(game)));
    }

    [Fact]
    public void From_Beyond_brings_a_Scion_each_upkeep_and_then_an_Eldrazi_card()
    {
        var game = Start(new Do("Hound|Horror"));
        var it = Play(game, "From Beyond", "{3}{G}");
        Assert.Equal("Colorless Enchantment", Looks(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1/1 Colorless Creature Eldrazi Scion", Made(game));
        var scion = Tokens(game)[0].Id;
        Assert.Equal(("C", 0), (Makes(game, scion), Tokens(game).Count));
        ObjectId hound = Shelve(game, Creature("Hound")), horror = Shelve(game, Creature("Horror", type: "Eldrazi"));
        Give(game, it, "{1}{G}");
        Assert.Equal(("Library,Hand", true, true), (Zones(game, hound, horror), Showed(game, horror), Shuffled(game)));
    }

    [Fact]
    public void Sterling_Grove_shrouds_other_enchantments_and_finds_one()
    {
        var game = Start(new Do("Relic|Found"), new Do("Idol|Sterling Grove"));
        var it = Play(game, "Sterling Grove", "{G}{W}");
        ObjectId idol = Put(game, Idol(), P0), theirs = Put(game, Idol("Theirs"), P1), relic = Put(game, Relic("Mine"), P0);
        Assert.Equal([false, true, false, false], new[] { it, idol, theirs, relic }.Select(x => Has(game, x, "Shroud")));
        Shelve(game, Relic());
        var found = Shelve(game, Idol("Found"));
        Cast(game, "Naturalize", P1, settle: false);
        Give(game, it, "{1}");
        Assert.Equal((found, 42, true, true, Zone.Battlefield, false), (game.P0().Library[0], Library(game), Showed(game, found), Shuffled(game), In(game, idol), Has(game, idol, "Shroud")));
    }

    [Fact]
    public void Surgical_Skullbomb_returns_a_creature_and_draws()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Surgical Skullbomb", "{1}");
        Assert.False(Offered(game, it, "{2}{U}", "return target"));
        var foe = Foe(game);
        OnlyAsASorcery(game, it, "{2}{U}", "return target");
        Give(game, it, "{2}{U}", "return target");
        Assert.Equal((Zone.Hand, "1:1"), (In(game, foe), Hands(game)));
    }

    [Fact]
    public void Dross_Skullbomb_returns_a_dead_creature_and_draws()
    {
        var game = Start(new Do("Theirs|Junk|Hound"));
        var it = Play(game, "Dross Skullbomb", "{1}");
        ObjectId junk = Bury(game, Relic("Junk")), theirs = Bury(game, Creature("Theirs"), P1);
        Assert.False(Offered(game, it, "{2}{B}", "return target"));
        var hound = Bury(game, Creature("Hound"));
        OnlyAsASorcery(game, it, "{2}{B}", "return target");
        Give(game, it, "{2}{B}", "return target");
        Assert.Equal(("Graveyard,Graveyard,Hand", "2:0"), (Zones(game, junk, theirs, hound), Hands(game)));
    }

    [Theory]
    [InlineData("Shock|Hound", "Graveyard,Hand,Graveyard,Graveyard,Library")]
    [InlineData("Shock|Forest", "Graveyard,Graveyard,Hand,Graveyard,Library")]
    [InlineData("Shock|Relic", "Graveyard,Graveyard,Graveyard,Hand,Library")]
    [InlineData("", "Graveyard,Graveyard,Graveyard,Graveyard,Library")]
    public void Vessel_of_Nascency_keeps_a_permanent_card_of_the_top_four(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true, yes: wants != ""));
        var it = Play(game, "Vessel of Nascency", "{G}");
        var cards = Deck(game, Named("Shock"), Creature("Hound"), Cards.Basic("Forest"), Relic(), Creature("Fifth"));
        Give(game, it, "{1}{G}");
        Assert.Equal(zones, Zones(game, cards));
        Assert.All(cards[..4], x => Assert.True(Showed(game, x)));
    }

    [Theory]
    [InlineData("P1", "Hand,Graveyard,Hand")]
    [InlineData("P0", "Hand,Hand,Graveyard")]
    public void Thrull_Surgeon_cuts_a_card_of_your_choice_out_of_a_hand(string who, string zones)
    {
        var game = Start(new Do(who + "|Plains|Mine"), new Do("A"));
        var it = Play(game, "Thrull Surgeon", "{1}{B}");
        ObjectId[] held = [Hold(game, Creature("A"), P1), Hold(game, Cards.Basic("Plains"), P1), Hold(game, Creature("Mine"))];
        OnlyAsASorcery(game, it, "{1}{B}");
        Give(game, it, "{1}{B}");
        Assert.Equal(zones, Zones(game, held));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Lent")]
    [InlineData("Jace Beleren")]
    public void Living_Library_shelves_a_creature_or_planeswalker_with_its_owner(string aim)
    {
        var game = Start(new Do("Mine|Relic|" + aim));
        ObjectId mine = Mine(game), lent = Mine(game, "Lent"), foe = Foe(game), jace = Enter(game, "Jace Beleren", P1), relic = Put(game, Relic(), P1);
        Wear(game, "Control Magic", lent, P1);
        var it = Play(game, "Living Library", "{2}");
        Give(game, it, "{6}");
        var owner = aim == "Lent" ? P0 : P1;
        Assert.Equal((41, true, "Battlefield,Battlefield"), (Library(game, owner), Shuffled(game, owner), Zones(game, mine, relic)));
        Assert.Equal(Zone.Library, In(game, aim == "Lent" ? lent : aim == "Foe" ? foe : jace));
    }

    [Theory]
    [InlineData("Angel", "P0", 25)]
    [InlineData("Angel", "P1", 20)]
    [InlineData("Bear", "P0", 20)]
    public void Scroll_of_Avacyn_draws_and_an_Angel_gives_5_life(string type, string whose, int life)
    {
        var game = Start();
        var it = Play(game, "Scroll of Avacyn", "{1}");
        Put(game, Creature("Guard", type: type), whose == "P0" ? P0 : P1);
        Give(game, it, "{1}");
        Assert.Equal((1, life), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Demon", "P0", 1, "20:17")]
    [InlineData("Demon", "P0", 0, "20:17")]
    [InlineData("Demon", "P1", 1, "20:20")]
    [InlineData("Bear", "P0", 1, "20:20")]
    public void Scroll_of_Griselbrand_strips_a_card_and_a_Demon_takes_3_life(string type, string whose, int held, string lives)
    {
        var game = Start();
        var it = Play(game, "Scroll of Griselbrand", "{1}");
        Put(game, Creature("Guard", type: type), whose == "P0" ? P0 : P1);
        for (var i = 0; i < held; i++) Hold(game, Creature("Card"), P1);
        Give(game, it, "{1}");
        Assert.Equal((lives, "0:0", held), (Lives(game), Hands(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(true, 20, "5/5 Colorless Artifact Creature Djinn")]
    [InlineData(false, 15, "")]
    public void Bottle_of_Suleiman_holds_a_Djinn_or_5_damage(bool won, int life, string made)
    {
        var game = Start();
        var it = Play(game, "Bottle of Suleiman", "{4}");
        Toss(game, won);
        Give(game, it, "{1}");
        Assert.Equal((life, made, won), (Life(game), Made(game), Tokens(game).Any(x => Has(game, x.Id, "Flying"))));
    }

    [Fact]
    public void Reckless_Lackey_leaves_a_card_and_a_Treasure()
    {
        var game = Start();
        var it = Play(game, "Reckless Lackey", "{R}");
        Assert.Equal("FirstStrike,Haste", Words(game, it, "FirstStrike", "Haste"));
        Give(game, it, "{2}{R}");
        Assert.Equal((1, "Colorless Artifact Treasure"), (Hand(game), Made(game)));
    }

    [Theory]
    [InlineData("Foe", 2)]
    [InlineData("", 0)]
    public void Path_to_the_World_Tree_finds_a_land_and_ends_in_cool_stuff(string aim, int damage)
    {
        var game = Start(new Do("Blood Crypt|Island|" + aim, few: true));
        ObjectId dual = Shelve(game, Named("Blood Crypt")), island = Shelve(game, Cards.Basic("Island"));
        var it = Play(game, "Path to the World Tree", "{1}{G}");
        Assert.Equal(("Library,Hand", true, true), (Zones(game, dual, island), Showed(game, island), Shuffled(game)));
        var foe = Foe(game, "Foe", 2, 6);
        if (aim == "") Answers(game, new Aims("P1", ""));
        Give(game, it, "{2}{W}{U}{B}{R}{G}");
        Assert.Equal(("22:18", "3:0", damage, "2/2 Green Creature Bear"), (Lives(game), Hands(game), Damage(game, foe), Made(game)));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("")]
    public void Living_Lectern_draws_and_teaches_another_creature_sorcery(string aim)
    {
        var game = Start(new Do(aim == "" ? "" : "Living Lectern|Foe|" + aim, few: true));
        var it = Play(game, "Living Lectern", "{1}{U}");
        ObjectId mine = Mine(game), foe = Foe(game);
        OnlyAsASorcery(game, it, "{1}");
        if (aim == "") Answers(game, new Aims(""));
        Give(game, it, "{1}");
        Assert.Equal((1, aim == "" ? "2/2" : "3/3", aim == "" ? "" : "Colorless Enchantment Aura Role", "2/2"), (Hand(game), PT(game, mine), Made(game), PT(game, foe)));
        Fight(game, [mine]);
        Assert.Equal(aim == "" ? "" : "1", Scried(game));
    }

    [Theory]
    [InlineData("P1", "P0", "{8}", "23:17", "3:0", 0)]
    [InlineData("Foe", "P1", "{8}", "20:23", "0:3", 3)]
    public void Survey_Mechan_costs_less_for_each_land_name(string hit, string helped, string mana, string lives, string hands, int damage)
    {
        var game = Start(new Aims(hit, helped));
        var it = Play(game, "Survey Mechan", "{4}");
        Assert.Equal("Flying,Hexproof", Words(game, it, "Flying", "Hexproof"));
        Assert.Equal((false, true), (Offered(game, it, "{9}"), Offered(game, it, "{10}")));
        foreach (var land in new[] { "Forest", "Forest", "Island" }) Land(game, land);
        Land(game, "Swamp", P1);
        var foe = Foe(game, "Foe", 2, 6);
        Give(game, it, mana);
        Assert.Equal((lives, hands, damage), (Lives(game), Hands(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Idol", Zone.Graveyard, "20:18")]
    [InlineData("Darksteel Citadel", Zone.Battlefield, "20:18")]
    [InlineData("Relic", Zone.Graveyard, "18:20")]
    public void Cindervines_destroys_a_thing_and_burns_its_controller(string aim, Zone zone, string lives)
    {
        var game = Start(new Do("Foe|" + aim));
        var it = Play(game, "Cindervines", "{R}{G}");
        ObjectId[] things = [Put(game, Idol(), P1), Put(game, "Darksteel Citadel", P1), Put(game, Relic(), P0), Foe(game)];
        Give(game, it, "{1}");
        Assert.Equal((zone, lives, Zone.Battlefield), (In(game, things[aim == "Idol" ? 0 : aim == "Relic" ? 2 : 1]), Lives(game), In(game, things[3])));
    }

    [Fact]
    public void Cindervines_burns_opponents_for_noncreature_spells()
    {
        var game = Start();
        Play(game, "Cindervines", "{R}{G}");
        Cast(game, Relic());
        Theirs(game, Creature("Hound"));
        Assert.Equal("20:20", Lives(game));
        Theirs(game, Relic());
        Assert.Equal("20:19", Lives(game));
    }

    [Theory]
    [InlineData(true, "20:18")]
    [InlineData(false, "20:20")]
    public void Grotag_Siege_Runner_breaks_a_defender_and_burns_its_controller(bool there, string lives)
    {
        var game = Start(new Do("Foe|Wall"));
        var it = Play(game, "Grotag Siege-Runner", "{1}{R}");
        Foe(game);
        Assert.False(Offered(game, it, "{R}"));
        var card = Creature("Wall", 0, 4, "Wall");
        var wall = Put(game, card with { Keywords = card.Keywords.Add("Defender") }, P1);
        Give(game, it, "{R}", settle: false);
        if (!there) game.MoveToZone(wall, Zone.Hand);
        Settle(game);
        Assert.Equal((there ? Zone.Graveyard : Zone.Hand, lives, 1), (In(game, wall), Lives(game), On(game, "Foe", P1)));
    }

    [Fact]
    public void Ill_Gotten_Inheritance_drains_each_upkeep_and_then_4()
    {
        var game = Start();
        var it = Play(game, "Ill-Gotten Inheritance", "{3}{B}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("21:19", Lives(game));
        Give(game, it, "{5}{B}");
        Assert.Equal("25:15", Lives(game));
    }

    [Fact]
    public void Voyager_Staff_sends_a_creature_away_until_the_end_step()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Voyager Staff", "{1}");
        var foe = Foe(game);
        Wear(game, "Control Magic", foe);
        Give(game, it, "{2}");
        Assert.Equal(Zone.Exile, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Voyager_Staff_loses_a_token_for_good()
    {
        var game = Start(new Do("Token"));
        var it = Enter(game, "Voyager Staff");
        Put(game, Creature("Token") with { IsToken = true }, P1);
        Give(game, it, "{2}");
        Begin(game, Step.End);
        Assert.Equal(0, On(game, "Token", P1));
    }
}
