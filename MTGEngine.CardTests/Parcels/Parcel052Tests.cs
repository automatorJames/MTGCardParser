using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel052Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Clue => Thing("Clue", "{1}", "Artifact") with { Subtypes = ["Clue"] };

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Bear") => Creature(name, power, toughness, type) with { Supertypes = ["Legendary"] };

    static CardDefinition Vehicle(string name, int power, int toughness) => Creature(name, power, toughness, "Vehicle", "{2}") with { Types = ["Artifact"] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Buried(Game game, string name, int power, int toughness, string type = "Bear", string cost = "{1}{G}") => Buried(game, Creature(name, power, toughness, type, cost));

    /// <summary>A permanent that enters while the game looks on.</summary>
    static ObjectId Arrives(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>Answers as <see cref="CardPlay.Do"/> (options "A|B" one after the other), and keeps what was offered each time: "0-1 Bear|Relic".</summary>
    sealed class Watch(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        public Do By { get; } = new(wants, no, number, says?.Contains('|') == true ? null : says, yes, few);

        readonly Queue<string> _says = new(says?.Contains('|') == true ? says.Split('|') : []);

        public List<string> Offers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets x)
                Offers.Add($"{x.Min}-{x.Max} {string.Join("|", x.Candidates.Select(c => c.IsPlayer ? "P" + c.Player.Value.Value : c.IsAbility ? "ability" : state.Object(c.Object.Value).Card.Name).Order(StringComparer.Ordinal))}");
            if (decision is ChooseOne one && _says.TryDequeue(out var say))
                return DecisionResponse.Choose(one.Options.FindIndex(o => o.Contains(say, StringComparison.OrdinalIgnoreCase)));
            return By.Decide(state, decision);
        }
    }

    static readonly ConditionalWeakTable<Game, Watch> _watches = [];

    static Game Open(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, Do them = null)
    {
        var watch = new Watch(wants, no, number, says, yes, few);
        them ??= new Do();
        var game = Start(watch, them);
        _agents.AddOrUpdate(game, [watch.By, them]);
        _watches.Add(game, watch);
        return game;
    }

    static List<string> Seen(Game game) => _watches.TryGetValue(game, out var watch) ? watch.Offers : [];

    static ObjectId? Bearer(Game game, ObjectId id) => game.State.Object(id).AttachedTo;

    static void Wear(Game game, ObjectId equipment, ObjectId creature) => game.Emit(new Attached(equipment, creature));

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static bool Prepared(Game game, ObjectId id) => Game.IsPrepared(game.State.Object(id));

    static int Scried(Game game) => game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>What waits to be put on the stack is, and its top resolves.</summary>
    static void Respond(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

    /// <summary>A player's next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, step, player);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Gains(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Discards(Game game, ObjectId card, PlayerId? who = null)
    {
        game.Discard(who ?? P0, card);
        Settle(game);
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    static void PlaysLand(Game game, CardDefinition card, PlayerId who)
    {
        var id = Held(game, card, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<PlayLand>().First(x => x.Card == id), who);
        Settle(game);
    }

    static CastSpell Way(Game game, ObjectId card, string how, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (how is null ? x.Alternative == -1 : how == "back" ? x.Alternative == Game.BackFaceCast : Game.AlternativeName(x.Alternative) == how));
    }

    /// <summary>Casts a card some way ("with evoke") for exactly what that costs; with an x, less is not tried.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana, bool settle = true, bool x = false)
    {
        foreach (var less in x ? [] : TooLittle(mana))
            Assert.True(Way(game, card, how, less) is null, $"castable for {less}");
        var cast = Way(game, card, how, mana);
        Assert.True(cast is not null, "not castable");
        game.Take(cast, P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Casts a copy of the spell of a prepared creature for exactly its cost; then the creature is prepared no more.</summary>
    static void Copy(Game game, ObjectId from, string mana, bool x = false, bool settle = true)
    {
        Assert.True(Prepared(game, from));
        As(game, from, "a copy of its spell", mana, settle, x);
        Assert.Equal((false, Zone.Battlefield), (Prepared(game, from), In(game, from)));
    }

    static ObjectId FaceDown(Game game, string name)
    {
        var card = As(game, Held(game, Named(name)), "face down", "{3}");
        Assert.Equal((true, "2/2 Colorless Creature"), (game.State.Object(card).FaceDown, Looks(game, card)));
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    static void FaceUp(Game game, ObjectId id, string mana, bool settle = true)
    {
        foreach (var less in mana == "{0}" ? [] : TooLittle(mana))
            Assert.False(CanTurnUp(game, id, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, id, mana), "can't be turned up");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal((false, 0), (game.State.Object(id).FaceDown, game.P0().Pool.Total));
        if (settle)
            Settle(game);
    }

    static CardDefinition Kind(string name) => name switch { "Artifact" or "Enchantment" or "Sorcery" or "Instant" => Thing("Some " + name, "{1}", name), _ => Named(name) };

    [Fact]
    public void Halcyon_Glaze_is_an_illusion_for_a_turn_when_you_cast_a_creature_spell()
    {
        var game = Start();
        var it = Play(game, "Halcyon Glaze", "{1}{U}{U}");
        Cast(game, Trick);
        Assert.Equal("Blue Enchantment", Looks(game, it));
        var bear = Cast(game, Bear, settle: false);
        Respond(game);
        Assert.Equal(("4/4 Blue Creature Enchantment Illusion", true, Zone.Stack), (Looks(game, it), Has(game, it, "Flying"), In(game, bear)));
        Turn(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal(("Blue Enchantment", false), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Tangletrove_Kelp_makes_plants_of_your_other_clues_in_each_combat()
    {
        var game = Start();
        ObjectId[] all = [Put(game, Clue, P0), Put(game, Clue, P1), Put(game, Relic, P0)];
        var it = Play(game, "Tangletrove Kelp", "{5}{U}{U}");
        Assert.True(Has(game, it, "Ward"));
        string[] plain = ["Colorless Artifact Clue", "Colorless Artifact Clue", "Colorless Artifact"], grown = ["6/6 Colorless Artifact Creature Clue Plant", .. plain[1..]];
        Assert.Equal(plain, all.Select(x => Looks(game, x)));
        Begin(game, Step.BeginCombat);
        Assert.Equal(grown, all.Select(x => Looks(game, x)));
        Turn(game, P1);
        Assert.Equal(plain, all.Select(x => Looks(game, x)));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(grown, all.Select(x => Looks(game, x)));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void The_Thanos_Copter_drives_your_vehicles_for_a_turn_and_draws_for_their_hits()
    {
        var game = Start();
        var (cart, van, bear) = (Put(game, Vehicle("Cart", 3, 3), P0), Put(game, Vehicle("Van", 3, 3), P1), Mine(game));
        var it = Play(game, "The Thanos-Copter", "{6}");
        var late = Put(game, Vehicle("Late", 4, 4), P0);
        Assert.Equal(["5/5 Colorless Artifact Creature Vehicle", "3/3 Colorless Artifact Creature Vehicle", "Colorless Artifact Vehicle", "Colorless Artifact Vehicle"], new[] { it, cart, van, late }.Select(x => Looks(game, x)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Fight(game, [it, cart, bear]);
        Assert.Equal((10, 2), (Life(game, P1), Hand(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        Pay(game, it, "", "crew");
        Assert.Equal((true, true), (Now(game, it).IsCreature, Tapped(game, bear)));
    }

    [Fact]
    public void Cyberdrive_Awakener_wakes_your_artifacts_for_a_turn()
    {
        var game = Start();
        ObjectId[] all = [Put(game, Relic, P0), Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P0), Put(game, Relic, P1), Mine(game)];
        var it = Play(game, "Cyberdrive Awakener", "{5}{U}");
        Assert.Equal(["4/4 Colorless Artifact Creature", "2/2 Colorless Artifact Creature", "Colorless Artifact", "2/2 Green Creature Bear"], all.Select(x => Looks(game, x)));
        Assert.Equal([true, true, false, false], all.Select(x => Has(game, x, "Flying")));
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal((true, false), (Now(game, all[0]).IsCreature, Has(game, all[0], "Flying")));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, all[0]));
    }

    [Fact]
    public void Eye_of_Malcator_scries_and_opens_when_another_artifact_enters()
    {
        var game = Start();
        var it = Play(game, "Eye of Malcator", "{2}{U}");
        Arrives(game, Relic, P1);
        Arrives(game, Idol);
        Assert.Equal((2, "Blue Artifact"), (Scried(game), Looks(game, it)));
        Arrives(game, Relic);
        Assert.Equal("4/4 Blue Artifact Creature Eye Phyrexian", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("Blue Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData("Creature", "Spirit", true)]
    [InlineData("Instant", "Arcane", true)]
    [InlineData("Creature", "Bear", false)]
    public void Jade_Idol_wakes_for_a_spirit_or_arcane_spell(string type, string subtype, bool wakes)
    {
        var game = Start();
        var it = Play(game, "Jade Idol", "{4}");
        Cast(game, Thing("Spell", "{1}", type) with { Subtypes = [subtype] });
        Assert.Equal(wakes ? "4/4 Colorless Artifact Creature Spirit" : "Colorless Artifact", Looks(game, it));
        Turn(game, P1);
        Cast(game, Thing("Spell", "{1}", type) with { Subtypes = [subtype] }, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Doc_Ock_makes_a_robot_villain_of_an_artifact_for_good()
    {
        var game = Open("Clue");
        ObjectId[] all = [Put(game, Clue, P0), Put(game, Relic, P0), Put(game, Thing("Theirs", "{1}", "Artifact"), P1), Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P0)];
        Play(game, "Doc Ock, Evil Inventor", "{5}{U}{B}");
        Begin(game, Step.BeginCombat);
        Assert.Equal("1-1 Clue|Relic", Assert.Single(Seen(game)));
        Assert.Equal(["8/8 Colorless Artifact Creature Clue Robot Villain", "Colorless Artifact", "Colorless Artifact", "2/2 Colorless Artifact Creature"], all.Select(x => Looks(game, x)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("8/8 Colorless Artifact Creature Clue Robot Villain", 1), (Looks(game, all[0]), Seen(game).Count));
    }

    [Theory]
    [InlineData("Veil of Birds", "{U}", null, "Opt", "1/1 Blue Creature Bird", "Flying")]
    [InlineData("Hidden Guerrillas", "{G}", "Enchantment", "Artifact", "5/3 Green Creature Soldier", "Trample")]
    [InlineData("Hidden Spider", "{G}", "Elvish Visionary", "Wind Drake", "3/5 Green Creature Spider", "Reach")]
    [InlineData("Hidden Ancients", "{1}{G}", "Artifact", "Enchantment", "5/5 Green Creature Treefolk", null)]
    public void Veil_of_Birds_and_the_Hidden_ones_come_out_when_an_opponent_casts_a_spell(string name, string cost, string other, string spell, string looks, string keyword)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Cast(game, Kind(spell));
        Turn(game, P1);
        if (other is not null) Cast(game, Kind(other), P1);
        Assert.Equal(Now(game, it).Colors.Single() + " Enchantment", Looks(game, it));
        var cast = Cast(game, Kind(spell), P1, settle: false);
        Respond(game);
        Assert.Equal((looks, Zone.Stack), (Looks(game, it), In(game, cast)));
        Turn(game, P0);
        Assert.Equal(looks, Looks(game, it));
        if (keyword is not null) Assert.True(Has(game, it, keyword));
        Turn(game, P1);
        Cast(game, Kind(spell), P1, settle: false);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
    }

    [Fact]
    public void Lurking_Jackals_come_when_an_opponent_has_ten_life_and_stay()
    {
        var game = Start();
        var it = Play(game, "Lurking Jackals", "{B}");
        Gains(game, -12);
        Gains(game, -9, P1);
        Assert.Equal("Black Enchantment", Looks(game, it));
        Gains(game, -1, P1);
        Assert.Equal("3/2 Black Creature Jackal", Looks(game, it));
        Gains(game, 10, P1);
        Turn(game, P1);
        Assert.Equal("3/2 Black Creature Jackal", Looks(game, it));
    }

    [Fact]
    public void Hidden_Predators_come_when_an_opponents_creature_has_power_four()
    {
        var game = Start();
        Mine(game, power: 5);
        var foe = Foe(game, power: 3, toughness: 5);
        var it = Play(game, "Hidden Predators", "{G}");
        Assert.Equal("Green Enchantment", Looks(game, it));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("4/4 Green Creature Beast", Looks(game, it));
        Dies(game, foe);
        Turn(game, P1);
        Assert.Equal("4/4 Green Creature Beast", Looks(game, it));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Veiled_Crocodile_comes_when_any_hand_is_empty(int whose)
    {
        var game = Start();
        ObjectId[] held = [Held(game, Trick), Held(game, Trick, P1)];
        var it = Play(game, "Veiled Crocodile", "{2}{U}");
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Discards(game, held[whose], new PlayerId(whose));
        Assert.Equal("4/4 Blue Creature Crocodile", Looks(game, it));
        Draws(game, 1, new PlayerId(whose));
        Turn(game, P1);
        Assert.Equal("4/4 Blue Creature Crocodile", Looks(game, it));
    }

    [Fact]
    public void Hidden_Herd_comes_when_an_opponent_plays_a_nonbasic_land()
    {
        var game = Start();
        var it = Play(game, "Hidden Herd", "{G}");
        PlaysLand(game, Named("Savannah"), P0);
        Turn(game, P1);
        PlaysLand(game, Cards.Basic("Plains"), P1);
        Arrives(game, Named("Savannah"), P1);
        Assert.Equal("Green Enchantment", Looks(game, it));
        Turn(game, P0);
        Turn(game, P1);
        PlaysLand(game, Named("Savannah"), P1);
        Assert.Equal("3/3 Green Creature Beast", Looks(game, it));
        Turn(game, P0);
        Assert.Equal("3/3 Green Creature Beast", Looks(game, it));
    }

    [Fact]
    public void Vulshok_Battlemaster_takes_up_all_equipment_on_the_battlefield()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] arms = [Put(game, "Bonesplitter"), Put(game, "Leonin Scimitar", P1), Put(game, "Leonin Scimitar")];
        var aura = Put(game, "Holy Strength");
        Wear(game, arms[1], foe); Wear(game, arms[2], mine); Wear(game, aura, mine);
        var it = Play(game, "Vulshok Battlemaster", "{4}{R}");
        Assert.All(arms, x => Assert.Equal(it, Bearer(game, x)));
        Assert.Equal(("6/4", "3/4", "2/2", mine, P1, true), (PT(game, it), PT(game, mine), PT(game, foe), Bearer(game, aura).Value, Controller(game, arms[1]), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Iron_Hills_Stalwart_hands_an_equipment_to_up_to_one_creature(bool few)
    {
        var game = Open(few ? "Bonesplitter" : "Bonesplitter|Mine", few: few);
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Foe(game);
        var (arm, _, _) = (Put(game, "Bonesplitter"), Put(game, "Leonin Scimitar"), Put(game, "Leonin Scimitar", P1));
        Wear(game, arm, other);
        var it = Play(game, "Iron Hills Stalwart", "{4}{R}");
        Assert.Equal(["1-1 Bonesplitter|Leonin Scimitar", "0-1 Iron Hills Stalwart|Mine|Other"], Seen(game));
        Assert.Equal((few ? other : mine, few ? "4/2" : "2/2"), (Bearer(game, arm).Value, PT(game, other)));
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Trample"));
    }

    [Fact]
    public void Blacksmiths_Talent_forges_a_sword_hands_it_over_and_makes_it_deadly()
    {
        var game = Open("Sword|Mine");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Wear(game, Put(game, "Bonesplitter", P1), foe);
        var it = Play(game, "Blacksmith's Talent", "{R}");
        var sword = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Sword", "Colorless Artifact Equipment"), (Name(game, sword), Looks(game, sword)));
        Pay(game, sword, "{2}");
        Assert.Equal((mine, "3/3"), (Bearer(game, sword).Value, PT(game, mine)));
        Wear(game, sword, other);
        Begin(game, Step.BeginCombat);
        Assert.Equal(other, Bearer(game, sword));
        OnlyAsASorcery(game, it, "{2}{R}", "level 2");
        Assert.False(Offered(game, it, "{3}{R}", "level 3"));
        Pay(game, it, "{2}{R}", "level 2");
        Begin(game, Step.BeginCombat);
        Assert.Equal((mine, false), (Bearer(game, sword).Value, Has(game, mine, "Haste")));
        Assert.Equal(["1-1 Sword", "0-1 Mine|Other"], Seen(game)[^2..]);
        Begin(game, Step.Main2);
        Pay(game, it, "{3}{R}", "level 3");
        Assert.Equal((true, true, false, false), (Has(game, mine, "Haste"), Has(game, mine, "DoubleStrike"), Has(game, other, "Haste"), Has(game, foe, "DoubleStrike")));
        Wear(game, sword, other);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((other, false, false), (Bearer(game, sword).Value, Has(game, other, "Haste"), Has(game, other, "DoubleStrike")));
    }

    [Fact]
    public void Swordsman_arms_a_creature_for_each_other_villain()
    {
        var game = Open("Bonesplitter|Mine");
        var mine = Mine(game);
        Foe(game);
        var (arm, _) = (Put(game, "Bonesplitter"), Put(game, "Leonin Scimitar", P1));
        Play(game, "Swordsman, Sharp Scoundrel", "{1}{B}");
        Arrives(game, Creature("Hero", type: "Hero"));
        Arrives(game, Creature("Theirs", type: "Villain"), P1);
        Assert.Equal((0, (ObjectId?)null), (Seen(game).Count, Bearer(game, arm)));
        Arrives(game, Creature("Rogue", type: "Villain"));
        Assert.Equal(["0-1 Bonesplitter", "1-1 Hero|Mine|Rogue|Swordsman, Sharp Scoundrel"], Seen(game));
        Assert.Equal(mine, Bearer(game, arm));
    }

    [Fact]
    public void Swordsman_has_each_equipped_attacker_connive()
    {
        var game = Open("Trick");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Wear(game, Put(game, "Bonesplitter"), mine);
        Wear(game, Put(game, "Bonesplitter", P1), foe);
        var it = Play(game, "Swordsman, Sharp Scoundrel", "{1}{B}");
        var trick = Held(game, Trick);
        Fight(game, [mine, other, it]);
        Assert.Equal((1, 0, 0, Zone.Graveyard, 1), (Counters(game, mine), Counters(game, other), Counters(game, it), In(game, trick), Hand(game)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((0, 1), (Counters(game, foe), Hand(game)));
    }

    [Fact]
    public void Barret_calls_a_rebel_for_each_equipment_and_arms_one()
    {
        var game = Open("Bonesplitter|Rebel");
        Mine(game);
        Foe(game, type: "Rebel");
        var it = Play(game, "Barret, Avalanche Leader", "{2}{R}{G}");
        Arrives(game, Relic);
        Arrives(game, Named("Leonin Scimitar"), P1);
        Assert.Equal("", Made(game));
        var arm = Arrives(game, Named("Bonesplitter"));
        Assert.Equal(("2/2 Red Creature Rebel", true), (Made(game), Has(game, it, "Reach")));
        Begin(game, Step.BeginCombat);
        Assert.Equal(["0-1 Bonesplitter", "1-1 Barret, Avalanche Leader|Rebel"], Seen(game));
        Assert.Equal(Tokens(game)[0].Id, Bearer(game, arm));
        Wear(game, arm, it);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(it, Bearer(game, arm));
    }

    [Fact]
    public void Raubahn_arms_an_attacking_creature()
    {
        var game = Open("Bonesplitter|Mine");
        var (mine, _) = (Mine(game), Mine(game, "Idle"));
        var (arm, _) = (Put(game, "Bonesplitter"), Put(game, "Leonin Scimitar", P1));
        var it = Play(game, "Raubahn, Bull of Ala Mhigo", "{1}{R}");
        Fight(game, [it, mine]);
        Assert.Equal(["0-1 Bonesplitter", "1-1 Mine|Raubahn, Bull of Ala Mhigo"], Seen(game));
        Assert.Equal((mine, 14), (Bearer(game, arm).Value, Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(2, Seen(game).Count);
    }

    [Theory]
    [InlineData(true, 17, 2)]
    [InlineData(false, 20, 0)]
    public void Raubahn_is_warded_by_as_much_life_as_he_has_power(bool pays, int life, int damage)
    {
        var game = Open(them: new Do("Raubahn, Bull of Ala Mhigo", yes: pays));
        var it = Put(game, "Raubahn, Bull of Ala Mhigo");
        Count(game, it, "+1/+1", 1);
        Cast(game, "Shock", P1);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, it)));
    }

    [Fact]
    public void Kemba_arms_each_cat_that_enters_and_strengthens_the_armed()
    {
        var game = Start();
        var (arm, foe) = (Put(game, "Bonesplitter"), Foe(game));
        Wear(game, Put(game, "Bonesplitter", P1), foe);
        var it = Play(game, "Kemba, Kha Enduring", "{1}{W}");
        Assert.Equal((it, "5/3", "4/2"), (Bearer(game, arm).Value, PT(game, it), PT(game, foe)));
        Arrives(game, Bear);
        Arrives(game, Creature("Theirs", type: "Cat"), P1);
        Assert.Equal(it, Bearer(game, arm));
        Pay(game, it, "{3}{W}{W}");
        Assert.Equal(("5/3 White Creature Cat", "2/2", Tokens(game)[0].Id), (Made(game), PT(game, it), Bearer(game, arm).Value));
    }

    [Fact]
    public void Kemba_need_not_hand_over_the_equipment()
    {
        var game = Open(few: true);
        var (arm, mine) = (Put(game, "Bonesplitter"), Mine(game));
        Wear(game, arm, mine);
        Play(game, "Kemba, Kha Enduring", "{1}{W}");
        Assert.Equal(("0-1 Bonesplitter", mine), (Assert.Single(Seen(game)), Bearer(game, arm).Value));
    }

    [Fact]
    public void Carry_Away_takes_an_equipment_off_and_away()
    {
        var game = Open("Bonesplitter");
        var (mine, foe, arm) = (Mine(game), Foe(game), Put(game, "Bonesplitter", P1));
        Wear(game, arm, foe);
        var it = Play(game, "Carry Away", "{U}{U}");
        Assert.Equal((arm, null, P0, "2/2"), (Bearer(game, it).Value, Bearer(game, arm), Controller(game, arm), PT(game, foe)));
        Pay(game, arm, "{1}");
        Assert.Equal((mine, "4/2"), (Bearer(game, arm).Value, PT(game, mine)));
        Dies(game, it);
        Assert.Equal((P1, mine), (Controller(game, arm), Bearer(game, arm).Value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Forebears_Blade_passes_on_when_its_bearer_dies(bool heir)
    {
        var game = Open("Mine|Other");
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Forebear's Blade", "{3}");
        Pay(game, it, "{3}");
        Assert.Equal(("5/2", true, true), (PT(game, mine), Has(game, mine, "Vigilance"), Has(game, mine, "Trample")));
        var other = heir ? Mine(game, "Other") : (ObjectId?)null;
        if (heir) Mine(game, "Third");
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, other), (In(game, it), Bearer(game, it)));
        if (heir) Assert.Equal("1-1 Other|Third", Seen(game)[^1]);
    }

    [Fact]
    public void Concealed_Weapon_is_turned_up_into_a_hand()
    {
        var game = Open("Mine");
        var (mine, _, _) = (Mine(game), Mine(game, "Other"), Foe(game));
        var it = FaceDown(game, "Concealed Weapon");
        Assert.True(Has(game, it, "Ward"));
        FaceUp(game, it, "{2}{R}");
        Assert.Equal(("Red Artifact Equipment", mine, "5/2", "1-1 Mine|Other"), (Looks(game, it), Bearer(game, it).Value, PT(game, mine), Assert.Single(Seen(game))));
    }

    [Fact]
    public void Concealed_Weapon_is_cast_and_equipped_as_well()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        var it = Play(game, "Concealed Weapon", "{1}{R}");
        Assert.Null(Bearer(game, it));
        Pay(game, it, "{1}{R}");
        Assert.Equal("5/2", PT(game, mine));
    }

    [Fact]
    public void Mantle_of_Tides_goes_to_a_creature_with_the_second_card_drawn()
    {
        var game = Open("Mine");
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Foe(game);
        var it = Play(game, "Mantle of Tides", "{U}");
        Draws(game, 1);
        Draws(game, 2, P1);
        Assert.Null(Bearer(game, it));
        Draws(game, 1);
        Assert.Equal((mine, "3/4", "1-1 Mine|Other"), (Bearer(game, it).Value, PT(game, mine), Assert.Single(Seen(game))));
        Wear(game, it, other);
        Draws(game, 2);
        Assert.Equal(other, Bearer(game, it));
        Turn(game, P1);
        Draws(game, 2);
        Assert.Equal(mine, Bearer(game, it));
        Turn(game, P0);
        Wear(game, it, other);
        Pay(game, it, "{3}");
        Assert.Equal(mine, Bearer(game, it));
    }

    [Fact]
    public void Rosethorn_Halberd_goes_to_a_nonhuman_and_is_dear_to_others()
    {
        var game = Open("Mine|Human");
        var human = Mine(game, "Human", type: "Human");
        var (mine, _, _) = (Mine(game), Mine(game, "Other"), Foe(game));
        var it = Play(game, "Rosethorn Halberd", "{G}");
        Assert.Equal((mine, "4/3", "1-1 Mine|Other"), (Bearer(game, it).Value, PT(game, mine), Assert.Single(Seen(game))));
        Dies(game, mine);
        Pay(game, it, "{5}");
        Assert.Equal("4/3", PT(game, human));
    }

    [Theory]
    [InlineData("Slippery Bogle", true)]
    [InlineData("Bloated Toad", false)]
    public void Illusory_Gains_moves_on_to_the_opponents_next_creature(string next, bool goes)
    {
        var game = Open("Foe");
        var foe = Foe(game);
        var it = Play(game, "Illusory Gains", "{3}{U}{U}");
        Assert.Equal((foe, P0), (Bearer(game, it).Value, Controller(game, foe)));
        Arrives(game, Bear);
        Assert.Equal(foe, Bearer(game, it));
        var late = Arrives(game, Named(next), P1);
        Assert.Equal((goes ? late : foe, goes ? P1 : P0, goes ? P0 : P1), (Bearer(game, it).Value, Controller(game, foe), Controller(game, late)));
    }

    [Fact]
    public void Ronin_Warclub_goes_to_each_creature_of_yours_that_enters()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        var it = Play(game, "Ronin Warclub", "{3}");
        Arrives(game, Bear, P1);
        Assert.Null(Bearer(game, it));
        var bogle = Arrives(game, Named("Slippery Bogle"));
        Assert.Equal((bogle, "3/2", 0), (Bearer(game, it).Value, PT(game, bogle), Seen(game).Count));
        Pay(game, it, "{5}");
        Assert.Equal("4/3", PT(game, mine));
    }

    [Theory]
    [InlineData(false, "Mine", "4/5", true)]
    [InlineData(true, "Muddle, the Ever-Changing", "3/3", false)]
    public void Muddle_is_another_creature_with_myriad_for_a_turn(bool few, string name, string size, bool myriad)
    {
        var game = Open(few ? "" : "Mine", few: few);
        Mine(game, power: 4, toughness: 5); Mine(game, "Other"); Foe(game); Put(game, Legend("Legend"), P0);
        var it = Play(game, "Muddle, the Ever-Changing", "{2}{U}{R}");
        Cast(game, Bear);
        Assert.Empty(Seen(game));
        var spell = Cast(game, Trick, settle: false);
        Respond(game);
        Assert.Equal("0-1 Mine|Other|Test Bear", Assert.Single(Seen(game)));
        Assert.Equal((name, size, myriad, Zone.Stack), (Name(game, it), PT(game, it), Has(game, it, "Myriad"), In(game, spell)));
        Cast(game, Trick);
        Assert.Equal(few ? 2 : 1, Seen(game).Count);
        Turn(game, P1);
        Assert.Equal(("Muddle, the Ever-Changing", "3/3", false), (Name(game, it), PT(game, it), Has(game, it, "Myriad")));
    }

    [Fact]
    public void Tilonallis_Skinshifter_attacks_as_another_attacker()
    {
        var game = Open("Beast");
        var (beast, legend, _) = (Mine(game, "Beast", 5, 5), Put(game, Legend("Legend", 6, 6), P0), Mine(game, "Idle", 7, 7));
        var it = Play(game, "Tilonalli's Skinshifter", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it, beast, legend]);
        Assert.Equal(("1-1 Beast", 4, "Beast", "5/5"), (Assert.Single(Seen(game)), Life(game, P1), Name(game, it), PT(game, it)));
        Turn(game, P1);
        Assert.Equal(("Tilonalli's Skinshifter", "0/1"), (Name(game, it), PT(game, it)));
    }

    [Fact]
    public void Tilonallis_Skinshifter_alone_stays_what_it_is()
    {
        var game = Start();
        var it = Play(game, "Tilonalli's Skinshifter", "{2}{R}");
        Fight(game, [it]);
        Assert.Equal((20, "0/1"), (Life(game, P1), PT(game, it)));
    }

    [Fact]
    public void Unstable_Shapeshifter_becomes_each_creature_that_enters()
    {
        var game = Start();
        var it = Play(game, "Unstable Shapeshifter", "{3}{U}");
        Assert.Equal("0/1 Blue Creature Shapeshifter", Looks(game, it));
        Arrives(game, Named("Elvish Visionary"));
        Assert.Equal(("Elvish Visionary", "1/1", 1), (Name(game, it), PT(game, it), Hand(game)));
        Turn(game, P1);
        Arrives(game, Named("Wind Drake"), P1);
        Assert.Equal(("Wind Drake", "2/2", true), (Name(game, it), PT(game, it), Has(game, it, "Flying")));
        Turn(game, P0);
        Arrives(game, Creature("Big", 7, 7));
        Assert.Equal(("Big", "7/7", false), (Name(game, it), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Kolodin_saddles_mounts_and_crews_vehicles_as_they_enter()
    {
        var game = Start();
        ObjectId[] before = [Put(game, "Bridled Bighorn"), Put(game, Vehicle("Old", 3, 3), P0)];
        var it = Play(game, "Kolodin, Triumph Caster", "{R}{W}");
        var (ram, cart, van) = (Arrives(game, Named("Bridled Bighorn")), Arrives(game, Vehicle("Cart", 3, 3)), Arrives(game, Vehicle("Van", 3, 3), P1));
        Assert.Equal(["3/3 Colorless Artifact Creature Vehicle", "Colorless Artifact Vehicle", "Colorless Artifact Vehicle"], new[] { cart, van, before[1] }.Select(x => Looks(game, x)));
        Assert.Equal([true, true, true, false, false], new[] { ram, cart, before[0], van, it }.Select(x => Has(game, x, "Haste")));
        Fight(game, [ram, cart]);
        Assert.Equal((20 - 3 - Now(game, ram).Power, 1), (Life(game, P1), Tokens(game).Count));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, cart));
        Turn(game, P0);
        Fight(game, [ram]);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Sealock_Monster_floods_a_land_and_attacks_where_there_is_an_island()
    {
        var game = Open("Plains");
        var plains = Put(game, "Plains", P1);
        var it = Play(game, "Sealock Monster", "{3}{U}{U}");
        game.Emit(new Tapped(Put(game, "Island")));
        Fight(game, [it]);
        Assert.Equal((20, "W"), (Life(game, P1), TapsFor(game, plains)));
        Begin(game, Step.Main2);
        Pay(game, it, "{5}{U}{U}");
        Assert.Equal(("8/8", "UW", "1-1 Island|Plains"), (PT(game, it), TapsFor(game, plains), Assert.Single(Seen(game))));
        Pay(game, it, "{5}{U}{U}");
        Assert.Equal(("8/8", 1), (PT(game, it), Seen(game).Count));
        Dies(game, Put(game, "Island"));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((12, "Colorless Land Island Plains"), (Life(game, P1), Looks(game, plains)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aisling_Leprechaun_makes_what_it_meets_green_for_good(bool blocks)
    {
        var game = Start();
        ObjectId[] all = [Foe(game, toughness: 3, cost: "{1}{R}"), Foe(game, "Far", toughness: 3, cost: "{1}{R}")];
        var it = Play(game, "Aisling Leprechaun", "{G}");
        if (blocks)
        {
            Turn(game, P1);
            Fight(game, all, (it, all[0]));
        }
        else
            Fight(game, [it], (all[0], it));
        Turn(game, P0);
        Assert.Equal(["2/3 Green Creature Bear", "2/3 Red Creature Bear"], all.Select(x => Looks(game, x)));
    }

    [Theory]
    [InlineData("Red", "2/2 Red Creature Bear")]
    [InlineData("Red|White|No other", "2/2 White Red Creature Bear")]
    public void Prismwake_Merrow_recolors_a_permanent_for_a_turn(string says, string looks)
    {
        var game = Open("Foe", says: says);
        var foe = Foe(game);
        Turn(game, P1);
        game.Emit(new Tapped(Put(game, "Forest")));
        var it = Play(game, "Prismwake Merrow", "{2}{U}");
        Assert.Equal((looks, "1-1 Foe|Forest|Prismwake Merrow", true), (Looks(game, foe), Assert.Single(Seen(game)), Has(game, it, "Flash")));
        Turn(game, P0);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Inspired_Skypainter_paints_a_copy_and_is_prepared_by_its_hit()
    {
        var game = Open("Ogre");
        var ogre = Mine(game, "Ogre", 3, 3, "Ogre");
        var it = Play(game, "Inspired Skypainter // Maestro's Gift", "{U}{R}");
        Assert.True(Has(game, it, "Flying"));
        Copy(game, it, "{3}{U}{R}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3 Green Creature Ogre", true, false), (Looks(game, token), Has(game, token, "Haste"), Has(game, ogre, "Haste")));
        Fight(game, [ogre, it]);
        Assert.Equal((15, false), (Life(game, P1), Prepared(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Has(game, token, "Haste"));
        Fight(game, [token]);
        Assert.Equal((12, true), (Life(game, P1), Prepared(game, it)));
    }

    [Fact]
    public void Encouraging_Aviator_has_a_jump_ready_when_it_attacks()
    {
        var game = Open("Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Encouraging Aviator // Jump", "{2}{U}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Prepared(game, it)));
        Combat(game, Step.BeginCombat, [it, mine]);
        Combat(game, Step.DeclareAttackers, [it, mine]);
        Copy(game, it, "{U}");
        Assert.True(Has(game, mine, "Flying"));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage }) Combat(game, step, [it, mine], (foe, mine));
        Assert.Equal(16, Life(game, P1));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stensian_Sanguinist_is_prepared_when_the_chosen_creature_hits(bool blocked)
    {
        var game = Open("Sooner|Mine");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game, power: 0, toughness: 9));
        var it = Play(game, "Stensian Sanguinist // Exsanguinate", "{1}{B}");
        Fight(game, [mine, other], blocked ? [(foe, mine)] : []);
        Assert.Equal(("1-1 Foe|Mine|Other|Stensian Sanguinist // Exsanguinate", !blocked), (Assert.Single(Seen(game)), Prepared(game, it)));
        Assert.Equal((blocked ? Zone.Graveyard : Zone.Battlefield, blocked ? 18 : 16), (In(game, foe), Life(game, P1)));
        Begin(game, Step.Main2);
        if (!blocked)
        {
            Copy(game, it, "{3}{B}{B}", x: true);
            Assert.Equal((23, 13), Lives(game));
        }
        Turn(game, P1);
        Assert.False(Has(game, mine, "Deathtouch"));
        Turn(game, P0);
        var sooner = Mine(game, "Sooner");
        Fight(game, [mine]);
        Assert.Equal((true, false), (Has(game, sooner, "Deathtouch"), Prepared(game, it)));
    }

    [Fact]
    public void Striding_Shotcaller_runs_the_play_after_a_hit()
    {
        var game = Open("Mine|Other");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        var it = Play(game, "Striding Shotcaller // Run the Play", "{G}{U}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((false, true), (Prepared(game, it), Has(game, it, "Reach")));
        Turn(game, P1);
        Turn(game, P0);
        mine = Mine(game);
        Fight(game, [mine, other]);
        Begin(game, Step.Main2);
        Copy(game, it, "{2}{G}{U}", x: true);
        Assert.Equal(("0-2 Mine|Other|Striding Shotcaller // Run the Play", "3/3 3/3 0/4", 1), (Assert.Single(Seen(game)), PTs(game, mine, other, it), Hand(game)));
        Assert.True(Has(game, mine, "Flying") && Has(game, other, "Flying") && !Has(game, it, "Flying"));
        Turn(game, P1);
        Assert.Equal(("3/3", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData(false, "4/4 4/4")]
    [InlineData(true, "4/4 2/2")]
    public void Spiritcall_Enthusiast_has_a_scroll_ready_for_each_token(bool few, string sizes)
    {
        var game = Open(few ? "" : "Mine|Other", few: few);
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Play(game, "Spiritcall Enthusiast // Scrollboost", "{2}{W}");
        Arrives(game, Bear);
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((2, false), (Tokens(game, P1).Count, Prepared(game, it)));
        foreach (var token in Tokens(game, P1)) game.MoveToZone(token.Id, Zone.Exile);
        Cast(game, "Raise the Alarm");
        Copy(game, it, "{1}{W}");
        Assert.StartsWith("1-2 Mine|Other|Soldier", Assert.Single(Seen(game)));
        Assert.Equal(sizes, PTs(game, mine, other));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, other));
    }

    [Fact]
    public void Proteus_Machine_is_turned_up_for_nothing_as_any_creature_type()
    {
        var game = Open(says: "Goblin");
        Assert.Equal("2/2 Colorless Artifact Creature Shapeshifter", Looks(game, Play(game, "Proteus Machine", "{3}")));
        var it = FaceDown(game, "Proteus Machine");
        FaceUp(game, it, "{0}");
        Assert.Equal("2/2 Colorless Artifact Creature Goblin", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("2/2 Colorless Artifact Creature Goblin", Looks(game, it));
    }

    [Fact]
    public void Kirol_packs_a_punch_when_cards_leave_your_graveyard()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        ObjectId[] dead = [Buried(game, Trick), Buried(game, Trick, P1)];
        var it = Play(game, "Kirol, History Buff // Pack a Punch", "{R}{W}");
        Buried(game, Trick);
        game.MoveToZone(dead[1], Zone.Exile);
        Settle(game);
        Assert.False(Prepared(game, it));
        game.MoveToZone(dead[0], Zone.Hand);
        Settle(game);
        Copy(game, it, "{1}{R}{W}");
        Assert.Equal((39, 2, "4/4", true), (Library(game), game.P0().Graveyard.Count, PT(game, mine), Has(game, mine, "Trample")));
        Turn(game, P1);
        Assert.Equal(("4/4", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Eiganjo_Dynastorian_replenishes_after_an_attack_of_two()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        ObjectId[] dead = [Buried(game, Idol), Buried(game, Named("Holy Strength")), Buried(game, Relic), Buried(game, Idol, P1)];
        var it = Play(game, "Eiganjo Dynastorian // Replenish", "{2}{W}");
        Fight(game, [it]);
        Assert.Equal((false, false), (Prepared(game, it), Tapped(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [mine, other]);
        Assert.Null(Way(game, it, "a copy of its spell", "{3}{W}"));
        Begin(game, Step.Main2);
        Copy(game, it, "{3}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, dead));
        Assert.True(Now(game, Bearer(game, dead[1]).Value).IsCreature);
    }

    [Fact]
    public void Defacing_Duskmage_answers_an_opponents_second_card()
    {
        var game = Start();
        var it = Play(game, "Defacing Duskmage // Vandal's Edit", "{W}{B}");
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((false, true), (Prepared(game, it), Has(game, it, "Deathtouch")));
        Draws(game, 1, P1);
        Copy(game, it, "{1}{W}{B}");
        Assert.Equal((4, 2, (18, 18)), (Hand(game), Hand(game, P1), Lives(game)));
        Draws(game, 1, P1);
        Assert.False(Prepared(game, it));
        Turn(game, P1);
        Draws(game, 2, P1);
        Assert.True(Prepared(game, it));
    }

    [Fact]
    public void Leech_Collector_lets_blood_after_the_first_life_gained_each_turn()
    {
        var game = Start();
        var it = Play(game, "Leech Collector // Bloodletting", "{1}{B}");
        Gains(game, 1, P1);
        Assert.False(Prepared(game, it));
        Gains(game, 1);
        Copy(game, it, "{B}");
        Assert.Equal((21, 19), Lives(game));
        Gains(game, 1);
        Assert.False(Prepared(game, it));
        Turn(game, P1);
        Gains(game, 1);
        Assert.True(Prepared(game, it));
    }

    [Fact]
    public void Abigale_writes_a_stanza_for_a_creature_spell()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        var it = Play(game, "Abigale, Poet Laureate // Heroic Stanza", "{1}{W}{B}");
        Cast(game, Trick);
        Assert.Equal((false, true), (Prepared(game, it), Has(game, it, "Flying")));
        Cast(game, Bear);
        Copy(game, it, "{1}{B}");
        Assert.Equal(("3/3", 1), (PT(game, mine), Counters(game, mine)));
    }

    [Theory]
    [InlineData("Sorcery", "{4}{G}", "{3}{G}", true)]
    [InlineData("Instant", "{3}{G}", "{2}{G}", false)]
    [InlineData("Creature", "{4}{G}", "{4}{G}", false)]
    public void Dirgur_Focusmage_cheapens_spells_and_is_prepared_by_a_dear_one(string type, string cost, string paid, bool prepared)
    {
        var game = Start();
        var it = Play(game, "Dirgur Focusmage // Braingeyser", "{2}{U}");
        As(game, Held(game, Thing("Spell", cost, type)), null, paid);
        Assert.Equal(prepared, Prepared(game, it));
    }

    [Fact]
    public void Dirgur_Focusmages_own_copy_is_not_cast_from_the_hand()
    {
        var game = Open("P1");
        var it = Put(game, "Dirgur Focusmage // Braingeyser");
        Cast(game, Thing("Spell", "{5}", "Sorcery"));
        Copy(game, it, "{2}{U}{U}", x: true);
        Assert.Equal((3, false), (Hand(game, P1), Prepared(game, it)));
    }

    [Fact]
    public void Steelclad_Spirit_attacks_in_the_turn_an_enchantment_enters()
    {
        var game = Start();
        var it = Play(game, "Steelclad Spirit", "{1}{U}");
        Arrives(game, Idol, P1);
        Arrives(game, Relic);
        Fight(game, [it]);
        Assert.Equal((20, true), (Life(game, P1), Has(game, it, "Defender")));
        Combat(game, Step.Main2, []);
        Arrives(game, Idol);
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("Lim-Dûl's Cohort", false, Zone.Graveyard)]
    [InlineData("Lim-Dûl's Cohort", true, Zone.Graveyard)]
    [InlineData("Wind Drake", false, Zone.Battlefield)]
    public void Lim_Duls_Cohort_keeps_what_it_meets_from_regenerating(string name, bool blocks, Zone zone)
    {
        var game = Start();
        var (foe, far) = (Put(game, "Drudge Skeletons", P1), Put(game, "Drudge Skeletons", P1));
        var it = name == "Wind Drake" ? Mine(game, power: 2, toughness: 3) : Play(game, name, "{1}{B}{B}");
        ObjectId[] attackers = blocks ? [foe] : [it];
        (ObjectId, ObjectId) block = blocks ? (it, foe) : (foe, it);
        if (blocks) Turn(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, attackers, block);
        foreach (var skeleton in new[] { foe, far }) Pay(game, skeleton, "{B}", by: P1);
        Combat(game, Step.CombatDamage, attackers, block);
        game.Destroy(far);
        Settle(game);
        Assert.Equal((zone, Zone.Battlefield), (In(game, foe), In(game, far)));
    }

    [Fact]
    public void Stigma_Lasher_ends_all_healing_of_the_player_it_hits()
    {
        var game = Start();
        var foe = Foe(game, power: 1, toughness: 5);
        var it = Play(game, "Stigma Lasher", "{R}{R}");
        Fight(game, [it], (foe, it));
        Assert.Equal(("-1/3", 2, 0), (PT(game, foe), Counters(game, foe, "-1/-1"), Damage(game, foe)));
        Cast(game, "Revitalize", P1);
        Assert.Equal(23, Life(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        Dies(game, it);
        Turn(game, P1);
        Cast(game, "Revitalize", P1);
        Cast(game, "Revitalize");
        Assert.Equal((23, 21), Lives(game));
    }

    [Fact]
    public void Xantid_Swarm_silences_the_defender_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Xantid Swarm", "{G}");
        var (mine, theirs) = (Held(game, Trick), Held(game, Trick, P1));
        Assert.True(CanCast(game, theirs, P1) && Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((false, true), (CanCast(game, theirs, P1), CanCast(game, mine)));
        Turn(game, P1);
        Assert.True(CanCast(game, theirs, P1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Willbender_bends_a_spell_or_ability_with_a_single_target(bool ability)
    {
        var game = Open("Shock|ability|Foe", them: new Do("Mine"));
        var (mine, foe) = (Mine(game, toughness: 5), Foe(game, toughness: 5));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        var it = FaceDown(game, "Willbender");
        Cast(game, "Seeds of Strength", P1, settle: false);
        if (ability) Pay(game, pinger, "{T}", by: P1, settle: false);
        else Cast(game, "Shock", P1, settle: false);
        FaceUp(game, it, "{1}{U}", settle: false);
        Settle(game);
        Assert.Equal(ability ? "1-1 ability" : "1-1 Shock", Seen(game)[0]);
        Assert.Equal((0, ability ? 1 : 2, "5/8"), (Damage(game, mine), Damage(game, foe), PT(game, mine)));
    }

    [Fact]
    public void Muck_Drubb_takes_a_spell_aimed_at_one_creature_upon_itself()
    {
        var game = Open("Shock", them: new Do("Mine"));
        var mine = Mine(game);
        Cast(game, "Shock", P1, settle: false);
        var it = Play(game, "Muck Drubb", "{3}{B}{B}");
        Assert.Equal((0, 2, true), (Damage(game, mine), Damage(game, it), Has(game, it, "Flash")));
    }

    [Fact]
    public void Muck_Drubb_leaves_a_spell_aimed_at_a_player()
    {
        var game = Open("Shock", them: new Do("P0"));
        Mine(game);
        Cast(game, "Shock", P1, settle: false);
        var it = Cast(game, "Muck Drubb");
        Assert.Equal((18, 0), (Life(game), Damage(game, it)));
    }

    [Theory]
    [InlineData(true, "{2}{B}", Zone.Battlefield)]
    [InlineData(true, "{3}", Zone.Graveyard)]
    [InlineData(false, "{2}{B}", Zone.Graveyard)]
    public void Muck_Drubb_has_madness(bool yes, string mana, Zone zone)
    {
        var game = Open(yes: yes);
        var it = Held(game, Named("Muck Drubb"));
        Pool(game, mana);
        Discards(game, it);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 3), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 1)]
    public void Sea_Drake_returns_two_lands_or_none(int lands, int left)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) game.Emit(new Tapped(Put(game, "Forest")));
        Put(game, "Plains", P1);
        Assert.True(Has(game, Play(game, "Sea Drake", "{2}{U}"), "Flying"));
        Assert.Equal((left, 1, lands - left), (On(game, "Forest"), On(game, "Plains", P1), Hand(game)));
    }

    [Fact]
    public void Resounding_Wave_returns_one_permanent_or_two_when_cycled()
    {
        var game = Open("Plains|Foe");
        var (foe, plains, mine) = (Foe(game), Put(game, "Plains", P1), Mine(game));
        Play(game, "Resounding Wave", "{2}{U}");
        Assert.Equal("Battlefield,Hand,Battlefield", Zones(game, foe, plains, mine));
        plains = Put(game, "Plains", P1);
        var it = Held(game, Named("Resounding Wave"));
        Pay(game, it, "{5}{W}{U}{B}");
        Assert.Equal(("2-2 Foe|Mine|Plains", "Hand,Hand,Battlefield,Graveyard", 1), (Seen(game)[^1], Zones(game, foe, plains, mine, it), Hand(game)));
    }

    [Fact]
    public void Marang_River_Regent_washes_away_two_other_nonland_permanents()
    {
        var game = Open("Mine|Relic");
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P1));
        Put(game, "Plains", P1);
        var it = Play(game, "Marang River Regent // Coil and Catch", "{4}{U}{U}");
        Assert.Equal(("0-2 Foe|Mine|Relic", true, "6/7"), (Assert.Single(Seen(game)), Has(game, it, "Flying"), PT(game, it)));
        Assert.Equal("Hand,Battlefield,Hand", Zones(game, mine, foe, relic));
    }

    [Fact]
    public void Coil_and_Catch_draws_three_discards_one_and_goes_into_the_library()
    {
        var game = Start();
        var it = As(game, Held(game, Named("Marang River Regent // Coil and Catch")), "back", "{3}{U}");
        Assert.Equal((Zone.Library, 2, 1, 38), (In(game, it), Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Theory]
    [InlineData("Theirs")]
    [InlineData("Three")]
    public void Bilbo_finds_a_cheap_permanent_card_in_any_graveyard(string pick)
    {
        var game = Open(pick);
        ObjectId[] dead = [Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "Four", 1, 1, cost: "{3}{G}"), Buried(game, Thing("Theirs", "{2}", "Artifact"), P1), Buried(game, Trick), Buried(game, Named("Forest"))];
        var (big, small) = (Foe(game, "Big", 3, 3), Foe(game, "Small", 1, 1));
        var it = Play(game, "Bilbo, Unexpected Adventurer", "{3}{W}");
        Fight(game, [it], (small, it));
        Assert.Equal((Zone.Graveyard, 20), (In(game, small), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it], (big, it));
        Assert.Equal((18, "0-1 Small|Theirs|Three"), (Life(game, P1), Assert.Single(Seen(game))));
        var found = dead[pick == "Three" ? 0 : 2];
        Assert.Equal((Zone.Battlefield, pick == "Three" ? P0 : P1, 1), (In(game, found), Controller(game, found), dead.Count(x => In(game, x) == Zone.Battlefield)));
    }

    [Fact]
    public void Specimen_Freighter_returns_creatures_and_mills_once_it_is_stationed()
    {
        var game = Open("Foe|Mine|Pilot");
        var (mine, foe, ship) = (Mine(game), Foe(game), Foe(game, "Ship", type: "Spacecraft"));
        var (_, it) = (Mine(game, "Pilot", 8, 8), Play(game, "Specimen Freighter", "{5}{U}"));
        Assert.Equal(("0-2 Foe|Mine|Pilot", "Hand,Hand,Battlefield"), (Assert.Single(Seen(game)), Zones(game, mine, foe, ship)));
        Pay(game, it, "", "station");
        Assert.Equal((8, false), (Counters(game, it, "charge"), Now(game, it).IsCreature));
        Mine(game, "Pilot", 1, 1);
        Pay(game, it, "", "station");
        Assert.Equal((9, "4/7 Blue Artifact Creature Spacecraft", true), (Counters(game, it, "charge"), Looks(game, it), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal((16, 36, 40), (Life(game, P1), Library(game, P1), Library(game)));
    }

    [Fact]
    public void Monastery_Messenger_puts_a_spell_card_back_on_top()
    {
        var game = Open("Trick");
        ObjectId[] dead = [Buried(game, Trick), Buried(game, Relic), Buried(game, Bear), Buried(game, Named("Forest")), Buried(game, Thing("Theirs", "{1}", "Instant"), P1)];
        var other = Held(game, Named("Monastery Messenger"));
        Assert.Equal((true, false), (Castable(game, other, "{6}"), Castable(game, other, "{5}")));
        var it = Play(game, "Monastery Messenger", "{U}{R}{W}");
        Assert.Equal(("0-1 Relic|Trick", dead[0]), (Assert.Single(Seen(game)), game.P0().Library[0]));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
    }

    [Fact]
    public void Repulsor_Bots_push_back_two_other_artifacts_or_creatures()
    {
        var game = Open("Relic|Foe");
        ObjectId[] all = [Put(game, Relic, P1), Foe(game), Mine(game), Put(game, Idol, P1)];
        var it = Play(game, "Repulsor Bots", "{4}{U}{U}");
        Assert.Equal(("0-2 Foe|Mine|Relic", "Hand,Hand,Battlefield,Battlefield", true), (Assert.Single(Seen(game)), Zones(game, all), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reveillark_returns_two_small_creature_cards_as_it_leaves(bool evoked)
    {
        var game = Start();
        ObjectId[] dead = [Buried(game, "One", 1, 5), Buried(game, "Two", 2, 2, cost: "{6}"), Buried(game, "Three", 3, 1), Buried(game, Creature("Theirs"), P1)];
        ObjectId it;
        if (evoked)
            it = As(game, Held(game, Named("Reveillark")), "with evoke", "{5}{W}");
        else
        {
            it = Play(game, "Reveillark", "{4}{W}");
            Assert.Equal(("Graveyard", true), (Zones(game, dead[0]), Has(game, it, "Flying")));
            game.MoveToZone(it, Zone.Hand);
            Settle(game);
        }
        Assert.Equal((evoked ? Zone.Graveyard : Zone.Hand, "Battlefield,Battlefield,Graveyard,Graveyard"), (In(game, it), Zones(game, dead)));
    }

    [Fact]
    public void Reveillark_offers_up_to_two()
    {
        var game = Open("Two", few: true);
        ObjectId[] dead = [Buried(game, "One", 1, 5), Buried(game, "Two", 2, 2)];
        Dies(game, Put(game, "Reveillark"));
        Assert.Equal(("0-2 One|Two", "Graveyard,Battlefield"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void Carmen_grows_with_each_sacrifice_and_returns_what_her_power_allows()
    {
        var game = Open("Four");
        ObjectId[] dead = [Buried(game, "Four", 1, 1, cost: "{3}{G}"), Buried(game, "Five", 1, 1, cost: "{4}{G}"), Buried(game, Trick), Buried(game, Named("Forest"))];
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Carmen, Cruel Skymarcher", "{3}{W}{B}");
        Dies(game, mine);
        Assert.Equal(("2/2", 20), (PT(game, it), Life(game)));
        Sacrifices(game, foe, P1);
        Sacrifices(game, Mine(game));
        Assert.Equal(("4/4", 22, true), (PT(game, it), Life(game), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal(("0-1 Forest|Four|Mine|Mine", "Battlefield,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void Trailtracker_Scout_recovers_a_permanent_card_with_the_eighth_mana()
    {
        var game = Open("Forest");
        ObjectId[] dead = [Buried(game, Named("Forest")), Buried(game, Thing("Spell", "{1}", "Sorcery"))];
        var it = Play(game, "Trailtracker Scout", "{1}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Tapped(it));
        void Spends(string cost) => As(game, Held(game, Thing("Spell", cost, "Sorcery")), null, cost);
        Spends("{5}");
        Assert.Equal(Zone.Graveyard, In(game, dead[0]));
        Spends("{2}");
        Assert.Equal(("0-1 Forest", "Hand,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
        Spends("{8}");
        Assert.Single(Seen(game));
        Turn(game, P1);
        Turn(game, P0);
        Buried(game, Bear);
        game.Emit(new Tapped(it));
        Spends("{9}");
        Assert.Equal(2, Seen(game).Count);
    }

    [Fact]
    public void Slogurk_grows_with_lands_and_slides_home_with_three_of_them()
    {
        var game = Start();
        var it = Play(game, "Slogurk, the Overslime", "{1}{G}{U}");
        Buried(game, Trick);
        Buried(game, Named("Forest"), P1);
        Assert.False(Offered(game, it));
        for (var i = 0; i < 4; i++) Buried(game, Named("Forest"));
        Settle(game);
        Assert.Equal(("7/7", true), (PT(game, it), Has(game, it, "Trample")));
        Count(game, it, "+1/+1", -2);
        Assert.False(Offered(game, it));
        Count(game, it, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal((Zone.Hand, 4, 2), (In(game, it), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Salvation_Engine_strengthens_artifact_creatures_and_returns_an_artifact_card()
    {
        var game = Open("Relic|Crew");
        ObjectId[] dead = [Buried(game, Relic), Buried(game, Idol), Buried(game, Thing("Theirs", "{1}", "Artifact"), P1)];
        ObjectId[] all = [Put(game, "Ornithopter"), Put(game, "Ornithopter", P1), Mine(game, "Crew", 6, 6)];
        var it = Play(game, "Salvation Engine", "{4}{W}");
        Assert.Equal("2/4 0/2 6/6", PTs(game, all));
        Pay(game, it, "", "crew");
        Assert.Equal(("6/10", true), (PT(game, it), Tapped(game, all[2])));
        Fight(game, [it]);
        Assert.Equal(("0-1 Relic", "Battlefield,Graveyard,Graveyard", 14), (Seen(game)[^1], Zones(game, dead), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Metamorphosis_Fanatic_returns_a_creature_card_with_a_lifelink_counter(bool miracle)
    {
        var game = Open("Ogre");
        ObjectId[] dead = [Buried(game, "Ogre", 5, 5), Buried(game, Relic), Buried(game, Creature("Theirs"), P1)];
        ObjectId it;
        if (miracle)
        {
            it = Top(game, "Metamorphosis Fanatic");
            Pool(game, "{1}{B}");
            Draws(game, 1);
            Assert.Equal(0, game.P0().Pool.Total);
        }
        else
            it = Play(game, "Metamorphosis Fanatic", "{4}{B}{B}");
        Assert.Equal((Zone.Battlefield, true, "0-1 Ogre", "Battlefield,Graveyard,Graveyard"), (In(game, it), Has(game, it, "Lifelink"), Seen(game)[^1], Zones(game, dead)));
        Assert.Equal((1, true), (Counters(game, dead[0], "lifelink"), Has(game, dead[0], "Lifelink")));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [dead[0]]);
        Assert.Equal((25, 15), Lives(game));
    }

    [Fact]
    public void Super_Mutant_Scavenger_finds_an_aura_or_equipment_as_it_enters_and_as_it_dies()
    {
        var game = Open("Holy Strength|Bonesplitter");
        ObjectId[] dead = [Buried(game, Named("Bonesplitter")), Buried(game, Named("Holy Strength")), Buried(game, Relic), Buried(game, Idol)];
        var it = Play(game, "Super Mutant Scavenger", "{4}{G}");
        Assert.Equal(("0-1 Bonesplitter|Holy Strength", "Graveyard,Hand,Graveyard,Graveyard", true), (Assert.Single(Seen(game)), Zones(game, dead), Has(game, it, "Trample")));
        Dies(game, it);
        Assert.Equal("Hand,Hand,Graveyard,Graveyard", Zones(game, dead));
    }

    [Fact]
    public void Cormela_makes_mana_for_spells_and_leaves_one_behind()
    {
        var game = Open("Trick");
        ObjectId[] dead = [Buried(game, Trick), Buried(game, Thing("Song", "{1}", "Sorcery")), Buried(game, Bear), Buried(game, Named("Forest"))];
        var (spell, creature) = (Held(game, Thing("Spell", "{U}{B}{R}", "Sorcery")), Held(game, Creature("Beast", cost: "{U}{B}{R}")));
        var it = Play(game, "Cormela, Glamour Thief", "{1}{U}{B}{R}");
        Assert.Equal((false, true), (Castable(game, spell, ""), Has(game, it, "Haste")));
        Pool(game, "{1}");
        game.Take(Assert.Single(Abilities(game, it)), P0);
        var castable = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((true, false, true), (castable.Contains(spell), castable.Contains(creature), Tapped(game, it)));
        Dies(game, it);
        Assert.Equal(("0-1 Song|Trick", "Hand,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void Swiftgear_Drake_puts_a_card_of_any_graveyard_under_its_owners_library()
    {
        var game = Open("Theirs");
        var (mine, theirs) = (Buried(game, Trick), Buried(game, Thing("Theirs", "{1}", "Instant"), P1));
        var it = Play(game, "Swiftgear Drake", "{5}");
        Assert.Equal(("0-1 Theirs|Trick", theirs, Zone.Graveyard), (Assert.Single(Seen(game)), game.P1().Library[^1], In(game, mine)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
    }

    [Fact]
    public void Voidwing_Hybrid_poisons_and_returns_when_you_proliferate()
    {
        var game = Start();
        var it = Play(game, "Voidwing Hybrid", "{U}{B}");
        Fight(game, [it]);
        Assert.Equal((18, 1, true), (Life(game, P1), game.P1().Poison, Has(game, it, "Flying")));
        Dies(game, it);
        Cast(game, "Steady Progress", P1);
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), game.P1().Poison));
        Cast(game, "Steady Progress");
        Assert.Equal((Zone.Hand, 3), (In(game, it), game.P1().Poison));
    }

    [Fact]
    public void Curious_Cadaver_follows_a_sacrificed_clue()
    {
        var game = Start();
        var it = Play(game, "Curious Cadaver", "{2}{U}{B}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Sacrifices(game, Put(game, Relic, P0));
        Sacrifices(game, Put(game, Clue, P1), P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Cast(game, "Thraben Inspector");
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((Zone.Hand, 2), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Deathless_Knight_returns_with_the_first_life_gained_each_turn()
    {
        var game = Start();
        var it = Play(game, "Deathless Knight", "{B}{B}{G}{G}");
        Assert.True(Has(game, it, "Haste"));
        Dies(game, it);
        Gains(game, 1, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Gains(game, 1);
        Assert.Equal(Zone.Hand, In(game, it));
        Discards(game, it);
        Gains(game, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1);
        Gains(game, 1);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Screams_from_Within_goes_on_to_the_next_creature()
    {
        var game = Open("Foe|Next");
        var (foe, next, mine) = (Foe(game), Foe(game, "Next", 3, 3), Mine(game));
        var it = Play(game, "Screams from Within", "{1}{B}{B}");
        Assert.Equal("1/1 3/3", PTs(game, foe, next));
        Dies(game, mine);
        Assert.Equal(foe, Bearer(game, it));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, next, "2/2"), (In(game, it), Bearer(game, it).Value, PT(game, next)));
    }

    static ObjectId Mutates(Game game, string name, string mana)
    {
        var mine = Mine(game, type: "Beast");
        Mine(game, "Human", type: "Human");
        As(game, Held(game, Named(name)), "with mutate", mana);
        return mine;
    }

    [Theory]
    [InlineData("Six|Four|Zero", "Battlefield,Battlefield,Battlefield,Graveyard,Graveyard")]
    [InlineData("Six|Nine|Five", "Battlefield,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Nethroi_returns_creature_cards_of_power_ten_together(string wants, string zones)
    {
        var game = Open(wants + "|Mine");
        ObjectId[] dead = [Buried(game, "Six", 6, 6), Buried(game, "Four", 4, 4), Buried(game, "Zero", 0, 4), Buried(game, "Nine", 9, 9), Buried(game, "Five", 5, 5)];
        Buried(game, Relic);
        var it = Mutates(game, "Nethroi, Apex of Death", "{4}{G}{B}{B}");
        Assert.Equal(("5/5", true, true, zones), (PT(game, it), Has(game, it, "Deathtouch"), Has(game, it, "Lifelink"), Zones(game, dead)));
    }

    [Fact]
    public void Nethroi_cast_plainly_returns_nothing()
    {
        var game = Start();
        var dead = Buried(game, Bear);
        var it = Play(game, "Nethroi, Apex of Death", "{2}{W}{B}{G}");
        Assert.Equal(("5/5", Zone.Graveyard), (PT(game, it), In(game, dead)));
    }

    [Theory]
    [InlineData(false, "Battlefield,Battlefield,Hand,Hand")]
    [InlineData(true, "Battlefield,Hand,Hand,Hand")]
    public void Ghalta_brings_any_number_of_creatures_from_your_hand(bool few, string zones)
    {
        var game = Open(few ? "One" : "", few: few);
        ObjectId[] held = [Held(game, Creature("One")), Held(game, Creature("Two")), Held(game, Relic), Held(game, Creature("Theirs"), P1)];
        var it = Play(game, "Ghalta, Stampede Tyrant", "{5}{G}{G}{G}");
        Assert.Equal((zones, "12/12", true), (Zones(game, held), PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Mantle_of_the_Ancients_dresses_the_creature_from_your_graveyard()
    {
        var game = Open("Mine|Holy Strength|Bonesplitter");
        var (mine, _) = (Mine(game), Foe(game));
        ObjectId[] dead = [Buried(game, Named("Holy Strength")), Buried(game, Named("Bonesplitter")), Buried(game, Named("Abundant Growth")), Buried(game, Named("Leonin Scimitar"), P1), Buried(game, Relic)];
        var it = Play(game, "Mantle of the Ancients", "{3}{W}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, dead));
        Assert.Equal((mine, mine, mine, "8/7"), (Bearer(game, it).Value, Bearer(game, dead[0]).Value, Bearer(game, dead[1]).Value, PT(game, mine)));
    }

    [Theory]
    [InlineData("{1}{C}", "Battlefield,Battlefield,Battlefield")]
    [InlineData("{1}{C}{G}", "Exile,Battlefield,Battlefield")]
    [InlineData("{1}{C}{1}{U}", "Battlefield,Hand,Battlefield")]
    [InlineData("{1}{C}{G}{1}{U}", "Exile,Hand,Battlefield")]
    public void Wastescape_Battlemage_does_what_it_was_kicked_for(string mana, string zones)
    {
        var game = Open("Relic|Foe");
        ObjectId[] all = [Put(game, Relic, P1), Foe(game), Mine(game)];
        var it = Held(game, Named("Wastescape Battlemage"));
        Assert.False(Castable(game, it, "{G}{G}"));
        Assert.True(Castable(game, it, mana));
        game.Take(Way(game, it, null, mana), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal((zones, Zone.Stack, 0), (Zones(game, all), In(game, it), game.P0().Pool.Total));
        Settle(game);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(0, "{4}{U}")]
    [InlineData(1, "{3}{U}")]
    [InlineData(2, "{3}{U}")]
    public void Academy_Journeymage_is_cheaper_beside_a_wizard_and_returns_their_creature(int wizards, string mana)
    {
        var game = Open("Foe");
        var (foe, mine) = (Foe(game, type: "Wizard"), Mine(game));
        Foe(game, "Far");
        for (var i = 0; i < wizards; i++) Mine(game, "Mage", type: "Wizard");
        Play(game, "Academy Journeymage", mana);
        Assert.Equal(("1-1 Far|Foe", "Hand,Battlefield"), (Assert.Single(Seen(game)), Zones(game, foe, mine)));
    }

    [Fact]
    public void Hammerhead_Tyrant_returns_what_costs_no_more_than_the_spell()
    {
        var game = Open("Foe");
        var (foe, _, _, _) = (Foe(game), Put(game, Relic, P1), Foe(game, "Dear", cost: "{3}{G}"), Mine(game));
        Put(game, "Plains", P1);
        Assert.True(Has(game, Play(game, "Hammerhead Tyrant", "{4}{U}{U}"), "Flying"));
        Assert.Empty(Seen(game));
        var spell = Cast(game, Thing("Spell", "{3}", "Instant"), settle: false);
        Respond(game);
        Assert.Equal(("0-1 Foe|Relic", Zone.Hand, Zone.Stack), (Assert.Single(Seen(game)), In(game, foe), In(game, spell)));
        Settle(game);
        Turn(game, P1);
        Cast(game, Trick, P1);
        Assert.Single(Seen(game));
    }

    /// <summary>What sets off the ability of a card, on its controller's turn.</summary>
    static void SetOff(Game game, ObjectId it, string how)
    {
        if (how == "attacks") { Combat(game, Step.BeginCombat, [it]); Combat(game, Step.DeclareAttackers, [it]); }
        if (how == "hits") Fight(game, [it]);
        if (how == "upkeep") Begin(game, Step.Upkeep);
        if (how == "end") Begin(game, Step.End);
    }

    [Theory]
    [InlineData("Havengul Skaab", "{5}{U}", "attacks", "Mine", "1-1 Blue|Mine")]
    [InlineData("Ambush Krotiq", "{5}{G}", "enters", "Mine", "1-1 Blue|Mine")]
    [InlineData("Exosuit Savior", "{2}{W}", "enters", "Mine", "0-1 Blue|Forest|Idol|Mine|Relic")]
    [InlineData("Shimmerwing Chimera", "{3}{U}", "upkeep", "Idol", "0-1 Idol")]
    [InlineData("Nulltread Gargantuan", "{1}{G}{U}", "enters", "Mine", "1-1 Blue|Mine|Nulltread Gargantuan", Zone.Library)]
    [InlineData("Salvage Scuttler", "{4}{U}", "attacks", "Relic", "1-1 Clue|Relic")]
    [InlineData("Wayward Guide-Beast", "{R}", "hits", "Forest", "1-1 Forest|Plains")]
    [InlineData("Zell Dincht", "{2}{R}", "end", "Forest", "1-1 Forest|Plains")]
    [InlineData("Cache Raiders", "{3}{U}{U}", "upkeep", "Idol", "1-1 Blue|Cache Raiders|Clue|Forest|Idol|Mine|Plains|Relic")]
    [InlineData("Ancestral Statue", "{4}", "enters", "Relic", "1-1 Ancestral Statue|Blue|Idol|Mine|Relic")]
    [InlineData("Trusted Advisor", "{U}", "upkeep", "Blue", "1-1 Blue|Trusted Advisor")]
    public void These_return_something_of_yours(string name, string cost, string how, string pick, string offer, Zone to = Zone.Hand)
    {
        var game = Open(pick);
        var all = new List<ObjectId> { Mine(game), Mine(game, "Blue", cost: "{U}"), Put(game, Relic, P0), Put(game, Idol, P0), Foe(game), Put(game, Relic, P1), Put(game, Idol, P1), Put(game, "Plains", P1) };
        var it = Held(game, Named(name));
        void Lands(params string[] lands) { foreach (var land in lands) { all.Add(Put(game, land)); game.Emit(new Tapped(all[^1])); } }
        if (offer.Contains("Forest")) Lands("Forest");
        if (offer.Contains("Forest|Plains") || offer.Contains("|Plains|")) Lands("Plains");
        if (offer.Contains("Clue")) all.Add(Put(game, Clue, P0));
        As(game, it, null, cost);
        game.Emit(new SummoningSicknessCleared(P0));
        if (how != "enters")
        {
            Assert.Empty(Seen(game));
            SetOff(game, it, how);
        }
        Assert.Equal(offer, Assert.Single(Seen(game)));
        var gone = Assert.Single(all, x => In(game, x) != Zone.Battlefield);
        Assert.Equal((pick, to, P0, Zone.Battlefield), (Name(game, gone), In(game, gone), game.State.Object(gone).Owner, In(game, it)));
        if (to == Zone.Library) Assert.Equal(gone, game.P0().Library[0]);
        if (how is "upkeep" or "end")
        {
            Turn(game, P1, how == "end" ? Step.End : Step.Upkeep);
            Assert.Single(Seen(game));
        }
    }

    [Theory]
    [InlineData("Havengul Skaab", "attacks", Zone.Battlefield)]
    [InlineData("Ambush Krotiq", "enters", Zone.Battlefield)]
    [InlineData("Exosuit Savior", "enters", Zone.Battlefield)]
    [InlineData("Shimmerwing Chimera", "upkeep", Zone.Battlefield)]
    [InlineData("Nulltread Gargantuan", "enters", Zone.Library)]
    [InlineData("Salvage Scuttler", "attacks", Zone.Battlefield)]
    [InlineData("Cache Raiders", "upkeep", Zone.Hand)]
    [InlineData("Ancestral Statue", "enters", Zone.Hand)]
    [InlineData("Trusted Advisor", "upkeep", Zone.Hand)]
    public void Alone_these_return_themselves_or_nothing(string name, string how, Zone zone)
    {
        var game = Start();
        ObjectId[] theirs = [Foe(game), Put(game, Relic, P1), Put(game, Idol, P1)];
        var it = Cast(game, name);
        game.Emit(new SummoningSicknessCleared(P0));
        SetOff(game, it, how);
        Assert.Equal((zone, "Battlefield,Battlefield,Battlefield"), (In(game, it), Zones(game, theirs)));
    }

    [Theory]
    [InlineData("Havengul Skaab", "4/5", "")]
    [InlineData("Ambush Krotiq", "5/5", "Trample")]
    [InlineData("Exosuit Savior", "2/2", "Flying")]
    [InlineData("Shimmerwing Chimera", "3/2", "Flying")]
    [InlineData("Wayward Guide-Beast", "2/2", "Trample,Haste")]
    public void Their_keywords_are_as_printed(string name, string size, string keywords)
    {
        var game = Start();
        var it = Put(game, name);
        Assert.Equal((size, keywords), (PT(game, it), string.Join(",", new[] { "Flying", "Trample", "Haste" }.Where(x => Has(game, it, x)))));
    }

    [Fact]
    public void Denizen_of_the_Deep_sends_each_other_creature_of_yours_home()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, "Other"), Foe(game), Put(game, Relic, P0)];
        var it = Play(game, "Denizen of the Deep", "{6}{U}{U}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", "11/11"), (Zones(game, all), PT(game, it)));
    }

    [Fact]
    public void Zell_Dincht_plays_two_lands_and_hits_as_hard_as_he_has_lands()
    {
        var game = Start();
        var it = Play(game, "Zell Dincht", "{2}{R}");
        Put(game, "Plains", P1);
        Assert.Equal("0/3", PT(game, it));
        PlaysLand(game, Cards.Basic("Forest"), P0);
        PlaysLand(game, Cards.Basic("Forest"), P0);
        var third = Held(game, Cards.Basic("Forest"));
        Assert.Equal(("2/3", false), (PT(game, it), CanCast(game, third)));
    }

    [Fact]
    public void Trusted_Advisor_keeps_nine_cards()
    {
        var game = Start();
        Play(game, "Trusted Advisor", "{U}");
        for (var i = 0; i < 12; i++) { Held(game, Relic); Held(game, Relic, P1); }
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((9, 7), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Clement_sends_back_a_cheaper_creature_for_each_that_enters()
    {
        var game = Open("Mine|Clement, the Worrywort");
        var mine = Mine(game);
        Mine(game, "Three", cost: "{2}{G}"); Foe(game, "Theirs", cost: "{G}"); Put(game, Relic, P0);
        var it = Play(game, "Clement, the Worrywort", "{1}{G}{U}");
        Assert.Equal(("0-1 Mine", Zone.Hand, true), (Assert.Single(Seen(game)), In(game, mine), Has(game, it, "Vigilance")));
        Arrives(game, Creature("Foreign", cost: "{5}"), P1);
        Assert.Single(Seen(game));
        Arrives(game, Creature("Five", cost: "{4}{G}"));
        Assert.Equal(("0-1 Clement, the Worrywort|Three", Zone.Hand), (Seen(game)[^1], In(game, it)));
    }

    [Fact]
    public void Clements_frogs_make_mana_for_creature_spells()
    {
        var game = Start();
        var (frog, _) = (Mine(game, type: "Frog"), Mine(game));
        Foe(game, type: "Frog");
        Put(game, "Clement, the Worrywort");
        bool Pays(string cost, string type = "Creature") => Castable(game, Held(game, Thing("Spell", cost, type)), "");
        Assert.Equal((true, true, true, false, false), (Pays("{G}{U}"), Pays("{G}{G}"), Pays("{U}{U}"), Pays("{2}{G}"), Pays("{G}", "Sorcery")));
        game.Emit(new Tapped(frog));
        Assert.Equal((true, false), (Pays("{U}"), Pays("{G}{U}")));
    }

    [Fact]
    public void Llawan_washes_their_blue_creatures_away_and_keeps_them_out()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, cost: "{U}"), Foe(game, "Green"), Mine(game, cost: "{U}"), Put(game, Thing("Blue", "{U}", "Artifact"), P1)];
        Play(game, "Llawan, Cephalid Empress", "{3}{U}");
        Assert.Equal("Hand,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Assert.True(CanCast(game, Held(game, Creature("Mine", cost: "{U}"))));
        Turn(game, P1);
        Assert.Equal((false, true, true), (CanCast(game, all[0], P1), CanCast(game, Held(game, Bear, P1), P1), CanCast(game, Held(game, Thing("Opt", "{U}", "Instant"), P1), P1)));
    }

    [Fact]
    public void Noetic_Scales_weigh_each_players_creatures_against_their_hand()
    {
        var game = Start();
        for (var i = 0; i < 2; i++) Held(game, Relic);
        var stolen = Foe(game, "Stolen", 3);
        game.Emit(new ControlChanged(stolen, P0));
        ObjectId[] all = [Mine(game, "A", 3), Mine(game, "B", 3), Mine(game, "C", 2), Foe(game, "D", 1)];
        Play(game, "Noetic Scales", "{4}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Hand, 1, "Hand,Hand,Battlefield,Battlefield"), (In(game, stolen), Hand(game, P1), Zones(game, all)));
        Discards(game, stolen, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Hand,Hand,Battlefield,Hand", Zones(game, all));
    }

    [Fact]
    public void Exit_Specialist_slips_past_the_strong_and_sends_another_creature_home()
    {
        var game = Open("Foe");
        var (foe, big, small) = (Foe(game), Foe(game, "Big", 3, 3), Foe(game, "Small", 1, 1));
        var it = FaceDown(game, "Exit Specialist");
        Assert.True(Has(game, it, "Ward"));
        FaceUp(game, it, "{1}{U}");
        Assert.Equal(("1-1 Big|Foe|Small", Zone.Hand), (Assert.Single(Seen(game)), In(game, foe)));
        Fight(game, [it], (big, it));
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it], (small, it));
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, small)));
        Begin(game, Step.Main2);
        Assert.Equal("2/1 Blue Creature Detective Human", Looks(game, Play(game, "Exit Specialist", "{1}{U}")));
        Assert.Single(Seen(game));
    }

    [Fact]
    public void Looming_Hoverguard_puts_an_artifact_on_top_of_its_owners_library()
    {
        var game = Open("Theirs");
        var theirs = Put(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Put(game, Relic, P0); Mine(game); Put(game, Idol, P1);
        var it = Play(game, "Looming Hoverguard", "{4}{U}{U}");
        Assert.Equal(("1-1 Relic|Theirs", theirs, true), (Assert.Single(Seen(game)), game.P1().Library[0], Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Mine", true, "Graveyard,Hand,Battlefield")]
    [InlineData("Sidisi's Faithful", true, "Battlefield,Hand,Graveyard")]
    [InlineData("Mine", false, "Battlefield,Battlefield,Battlefield")]
    public void Sidisis_Faithful_exploits_a_creature_to_return_another(string victim, bool yes, string zones)
    {
        var game = Open(yes ? victim + "|Foe" : "", yes: yes, few: !yes);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sidisi's Faithful", "{U}");
        Assert.Equal(zones, Zones(game, mine, foe, it));
    }

    [Fact]
    public void Tidespout_Tyrant_returns_a_permanent_with_every_spell()
    {
        var game = Open("Plains");
        var plains = Put(game, "Plains", P1);
        var it = Play(game, "Tidespout Tyrant", "{5}{U}{U}{U}");
        Assert.Equal((Zone.Battlefield, true), (In(game, plains), Has(game, it, "Flying")));
        var spell = Cast(game, Trick, settle: false);
        Respond(game);
        Assert.Equal(("1-1 Plains|Tidespout Tyrant", Zone.Hand, Zone.Stack), (Assert.Single(Seen(game)), In(game, plains), In(game, spell)));
        Settle(game);
        Turn(game, P1);
        Cast(game, Trick, P1);
        Assert.Single(Seen(game));
    }

    [Fact]
    public void Invasion_of_Xerex_returns_a_creature_and_becomes_a_paladin_of_your_creatures()
    {
        var game = Open("Foe");
        var (foe, mine) = (Foe(game), Mine(game));
        Foe(game, "Far");
        var it = Play(game, "Invasion of Xerex // Vertex Paladin", "{2}{W}{U}");
        Assert.Equal(("0-1 Far|Foe|Mine", Zone.Hand, 4), (Assert.Single(Seen(game)), In(game, foe), Counters(game, it, "defense")));
        game.DealDamage(mine, TargetRef.Of(it), 4, true);
        Settle(game);
        Assert.Equal(("Vertex Paladin", "2/2 White Blue Creature Angel Knight", true), (Name(game, it), Looks(game, it), Has(game, it, "Flying")));
        Mine(game);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Wayspeaker_Bodyguard_recovers_a_cheap_card_and_taps_with_the_second_spell()
    {
        var game = Open("Two|Foe");
        ObjectId[] dead = [Buried(game, "Two", 1, 1), Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, Relic), Buried(game, Trick), Buried(game, Named("Forest"))];
        var foe = Foe(game);
        Mine(game);
        Play(game, "Wayspeaker Bodyguard", "{3}{W}");
        Assert.Equal(("1-1 Relic|Two", "Hand,Graveyard,Graveyard,Graveyard,Graveyard", false), (Assert.Single(Seen(game)), Zones(game, dead), Tapped(game, foe)));
        Cast(game, Trick);
        Assert.Equal(("1-1 Foe", true), (Seen(game)[^1], Tapped(game, foe)));
        game.Emit(new Untapped(foe));
        Cast(game, Trick);
        Turn(game, P1);
        Cast(game, Trick, P1);
        Cast(game, Trick, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Fiendish_Panda_grows_with_life_and_leaves_what_costs_no_more_than_its_power()
    {
        var game = Open("Four");
        var it = Play(game, "Fiendish Panda", "{2}{W}{B}");
        Gains(game, 3);
        Gains(game, 2, P1);
        Assert.Equal("4/3", PT(game, it));
        ObjectId[] dead = [Buried(game, "Four", 1, 1, "Elf", "{3}{G}"), Buried(game, "Five", 1, 1, "Elf", "{4}{G}"), Buried(game, "Cub", 1, 1), Buried(game, "One", 9, 9, "Elf", "{G}")];
        Dies(game, it);
        Assert.Equal(("1-1 Four|One", "Battlefield,Graveyard,Graveyard,Graveyard", Zone.Graveyard), (Assert.Single(Seen(game)), Zones(game, dead), In(game, it)));
    }

    [Fact]
    public void Body_Launderer_connives_over_your_dead_and_leaves_one_no_stronger()
    {
        var game = Open("Trick|Four");
        var (mine, foe, token) = (Mine(game), Foe(game), Put(game, Bear with { IsToken = true }, P0));
        var it = Play(game, "Body Launderer", "{2}{B}{B}");
        var trick = Held(game, Trick);
        Dies(game, foe);
        Dies(game, token);
        Assert.Equal((0, Zone.Hand, true), (Counters(game, it), In(game, trick), Has(game, it, "Deathtouch")));
        Dies(game, mine);
        Assert.Equal((1, Zone.Graveyard, 1), (Counters(game, it), In(game, trick), Hand(game)));
        ObjectId[] dead = [Buried(game, "Four", 4, 1), Buried(game, "Five", 5, 1), Buried(game, "Rogue", 1, 1, "Rogue"), Buried(game, Relic)];
        Dies(game, it);
        Assert.Equal(("1-1 Four|Mine", "Battlefield,Graveyard,Graveyard,Graveyard"), (Seen(game)[^1], Zones(game, dead)));
    }

    [Fact]
    public void Invasion_of_Tolvada_returns_a_permanent_card_and_becomes_the_Broken_Sky()
    {
        var game = Open("Relic");
        ObjectId[] dead = [Buried(game, Relic), Buried(game, Trick), Buried(game, Named("Invasion of Xerex // Vertex Paladin")), Buried(game, Named("Forest"))];
        var (mine, theirs) = (Mine(game), Put(game, Bear with { IsToken = true }, P1));
        var it = Play(game, "Invasion of Tolvada // The Broken Sky", "{3}{W}{B}");
        Assert.Equal(("1-1 Forest|Relic", "Battlefield,Graveyard,Graveyard,Graveyard", 5), (Assert.Single(Seen(game)), Zones(game, dead), Counters(game, it, "defense")));
        game.DealDamage(mine, TargetRef.Of(it), 5, true);
        Settle(game);
        Assert.Equal(("The Broken Sky", "White Black Enchantment"), (Name(game, it), Looks(game, it)));
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.End);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/1 White Black Creature Spirit", true, true), (Looks(game, token), Has(game, token, "Flying"), Has(game, token, "Lifelink")));
        Assert.Equal(("2/2 2/2", false, false), (PTs(game, mine, theirs), Has(game, mine, "Lifelink"), Has(game, theirs, "Lifelink")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Kederekt_Leviathan_sweeps_the_board_and_again_unearthed(bool unearthed)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Put(game, Relic, P1), Put(game, Idol, P0), Put(game, "Plains", P1)];
        var it = unearthed ? Buried(game, Named("Kederekt Leviathan")) : Play(game, "Kederekt Leviathan", "{6}{U}{U}");
        if (unearthed) { OnlyAsASorcery(game, it, "{6}{U}"); Pay(game, it, "{6}{U}"); }
        Assert.Equal(("Hand,Hand,Hand,Hand,Battlefield", Zone.Battlefield, unearthed), (Zones(game, all), In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(unearthed ? Zone.Exile : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nevermaker_puts_a_nonland_permanent_on_its_owners_library_as_it_leaves(bool evoked)
    {
        var game = Open("Foe");
        var foe = Foe(game);
        Put(game, Relic, P0); Put(game, "Plains", P1);
        if (evoked)
            Assert.Equal(Zone.Graveyard, In(game, As(game, Held(game, Named("Nevermaker")), "with evoke", "{3}{U}")));
        else
        {
            var it = Put(game, "Nevermaker");
            Assert.True(Has(game, it, "Flying"));
            game.MoveToZone(it, Zone.Hand);
            Settle(game);
        }
        Assert.Equal(("1-1 Foe|Relic", foe), (Assert.Single(Seen(game)), game.P1().Library[0]));
    }

    [Fact]
    public void Renet_sends_back_what_entered_this_turn()
    {
        var game = Start();
        ObjectId[] old = [Mine(game), Foe(game)];
        Turn(game, P1);
        ObjectId[] young = [Mine(game), Foe(game), Put(game, Relic, P1), Put(game, "Plains", P1)];
        var it = Play(game, "Renet, Temporal Apprentice", "{3}{U}{U}");
        Assert.Equal(("Battlefield,Battlefield", "Hand,Hand,Hand,Battlefield", Zone.Battlefield, true), (Zones(game, old), Zones(game, young), In(game, it), Has(game, it, "Flash")));
    }

    [Theory]
    [InlineData(false, "3/3")]
    [InlineData(true, "4/3")]
    public void Warden_of_the_Eye_and_Monastery_Loremaster_recover_a_noncreature_nonland_card(bool turned, string size)
    {
        var game = Open("Idol");
        ObjectId[] dead = [Buried(game, Idol), Buried(game, Trick), Buried(game, Bear), Buried(game, Named("Forest")), Buried(game, Relic, P1)];
        var it = turned ? FaceDown(game, "Monastery Loremaster") : Play(game, "Warden of the Eye", "{2}{U}{R}{W}");
        if (turned)
        {
            Assert.Empty(Seen(game));
            FaceUp(game, it, "{5}{U}");
        }
        Assert.Equal(("1-1 Idol|Trick", "Hand,Graveyard,Graveyard,Graveyard,Graveyard", size), (Assert.Single(Seen(game)), Zones(game, dead), PT(game, it)));
    }

    [Fact]
    public void Monastery_Loremaster_cast_face_up_recovers_nothing()
    {
        var game = Start();
        var dead = Buried(game, Trick);
        Assert.Equal(("3/2", Zone.Graveyard), (PT(game, Play(game, "Monastery Loremaster", "{3}{U}")), In(game, dead)));
    }

    [Fact]
    public void Thousand_Winds_blow_all_other_tapped_creatures_home()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, "Awake"), Foe(game, "Awake"), Put(game, Relic, P1)];
        foreach (var x in new[] { all[0], all[1], all[4] }) game.Emit(new Tapped(x));
        var it = FaceDown(game, "Thousand Winds");
        game.Emit(new Tapped(it));
        FaceUp(game, it, "{5}{U}{U}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield,Battlefield", Zone.Battlefield, "5/6", true), (Zones(game, all), In(game, it), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Peerless_Ropemaster_returns_a_tapped_creature()
    {
        var game = Open("Foe");
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, "Awake"), Put(game, Relic, P1)];
        foreach (var x in new[] { all[0], all[1], all[3] }) game.Emit(new Tapped(x));
        Play(game, "Peerless Ropemaster", "{4}{U}");
        Assert.Equal(("0-1 Foe|Mine", "Hand,Battlefield,Battlefield,Battlefield"), (Assert.Single(Seen(game)), Zones(game, all)));
    }

    [Theory]
    [InlineData("{5}{W}", 20)]
    [InlineData("{5}", 18)]
    public void Nezumi_Freewheeler_mills_all_and_turns_to_bring_back_a_cheap_card(string mana, int life)
    {
        var game = Open("Theirs");
        var it = Play(game, "Nezumi Freewheeler // Hideous Fleshwheeler", "{3}{B}");
        Assert.Equal((3, 3, true), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, Has(game, it, "Menace")));
        ObjectId[] dead = [Buried(game, Creature("Theirs"), P1), Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, Trick), Buried(game, Relic)];
        OnlyAsASorcery(game, it, mana);
        Assert.False(Offered(game, it, "{4}"));
        Pay(game, it, mana, x: true);
        Assert.Equal(("Hideous Fleshwheeler", "4/5", true, life), (Name(game, it), PT(game, it), Has(game, it, "Menace"), Life(game)));
        Assert.Equal(("1-1 Forest|Forest|Forest|Plains|Plains|Plains|Relic|Theirs", "Battlefield,Graveyard,Graveyard,Graveyard", P0), (Assert.Single(Seen(game)), Zones(game, dead), Controller(game, dead[0])));
    }

    [Fact]
    public void Gixian_Puppeteer_drains_with_the_second_card_and_leaves_a_cheap_creature()
    {
        var game = Open("Three");
        var it = Play(game, "Gixian Puppeteer", "{3}{B}");
        Draws(game, 1);
        Draws(game, 2, P1);
        Assert.Equal((20, 20), Lives(game));
        Draws(game, 2);
        Assert.Equal((22, 18), Lives(game));
        ObjectId[] dead = [Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "Four", 1, 1, cost: "{3}{G}"), Buried(game, "One", 1, 1, cost: "{G}"), Buried(game, Relic)];
        Dies(game, it);
        Assert.Equal(("1-1 One|Three", "Battlefield,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void Bereaved_Survivor_avenges_and_brings_one_back_into_the_fight()
    {
        var game = Open("Two");
        var (mine, foe) = (Mine(game, cost: "{3}{G}"), Foe(game));
        var it = Play(game, "Bereaved Survivor // Dauntless Avenger", "{2}{W}");
        Dies(game, foe);
        Assert.Equal("2/1", PT(game, it));
        Dies(game, mine);
        Assert.Equal(("Dauntless Avenger", "3/2 White Creature Human Soldier"), (Name(game, it), Looks(game, it)));
        ObjectId[] dead = [Buried(game, "Two", 2, 2), Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "One", 1, 1, cost: "{G}"), Buried(game, Relic)];
        Fight(game, [it]);
        Assert.Equal(("1-1 One|Two", "Battlefield,Graveyard,Graveyard,Graveyard", true, 15), (Assert.Single(Seen(game)), Zones(game, dead), Tapped(game, dead[0]), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 15)]
    public void Squall_doubles_the_strikes_of_a_lone_attacker(bool alone, int life)
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, "Other", 3));
        Play(game, "Squall, SeeD Mercenary", "{2}{W}{B}");
        Fight(game, alone ? [mine] : [mine, other]);
        Assert.Equal((life, alone), (Life(game, P1), Has(game, mine, "DoubleStrike")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void Squall_returns_a_cheap_permanent_card_with_his_hit()
    {
        var game = Open("Relic");
        var mine = Mine(game);
        ObjectId[] dead = [Buried(game, Relic), Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "Four", 1, 1, cost: "{3}{G}"), Buried(game, Trick), Buried(game, Named("Forest"))];
        var it = Play(game, "Squall, SeeD Mercenary", "{2}{W}{B}");
        Fight(game, [it, mine]);
        Assert.Equal(("1-1 Forest|Relic|Three", "Battlefield,Graveyard,Graveyard,Graveyard,Graveyard", 15), (Assert.Single(Seen(game)), Zones(game, dead), Life(game, P1)));
    }

    [Fact]
    public void Necropanther_returns_a_cheap_creature_card_when_it_mutates()
    {
        var game = Open("Three|Mine");
        ObjectId[] dead = [Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "Four", 1, 1, cost: "{3}{G}"), Buried(game, "One", 1, 1, cost: "{G}"), Buried(game, Relic)];
        Play(game, "Necropanther", "{1}{W}{B}");
        Assert.Empty(Seen(game));
        var it = Mutates(game, "Necropanther", "{2}{W}{B}");
        Assert.Equal(("3/3", "Battlefield,Graveyard,Graveyard,Graveyard"), (PT(game, it), Zones(game, dead)));
        Assert.Equal("1-1 One|Three", Seen(game)[^1]);
    }

    [Theory]
    [InlineData("artifact", true)]
    [InlineData("legend", true)]
    [InlineData("saga", true)]
    [InlineData("plain", false)]
    public void Teshar_returns_a_cheap_creature_card_for_a_historic_spell(string kind, bool returns)
    {
        var game = Open("Three");
        ObjectId[] dead = [Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "Four", 1, 1, cost: "{3}{G}"), Buried(game, "One", 1, 1, cost: "{G}"), Buried(game, Relic)];
        var it = Play(game, "Teshar, Ancestor's Apostle", "{3}{W}");
        Assert.True(Has(game, it, "Flying") && Seen(game).Count == 0);
        var spell = Cast(game, kind switch { "artifact" => Relic, "legend" => Legend("Hero"), "saga" => Idol with { Subtypes = ["Saga"] }, _ => Bear }, settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(returns ? 2 : 1, game.State.Stack.Count);
        if (!returns) return;
        ResolveTop(game);
        Assert.Equal(("1-1 One|Three", "Battlefield,Graveyard,Graveyard,Graveyard", Zone.Stack), (Assert.Single(Seen(game)), Zones(game, dead), In(game, spell)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vesperlark_returns_the_weakest_as_it_leaves(bool evoked)
    {
        var game = Open("One");
        ObjectId[] dead = [Buried(game, "One", 1, 7, cost: "{7}"), Buried(game, "Two", 2, 2), Buried(game, "Zero", 0, 1), Buried(game, Relic)];
        if (evoked)
            Assert.Equal(Zone.Graveyard, In(game, As(game, Held(game, Named("Vesperlark")), "with evoke", "{1}{W}")));
        else
        {
            var it = Play(game, "Vesperlark", "{2}{W}");
            Assert.True(Has(game, it, "Flying") && Seen(game).Count == 0);
            game.MoveToZone(it, Zone.Exile);
            Settle(game);
        }
        Assert.Equal(("1-1 One|Zero", "Battlefield,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void Gurgling_Anointer_grows_with_the_second_card_and_leaves_what_costs_no_more_than_its_power()
    {
        var game = Open("Two");
        var it = Play(game, "Gurgling Anointer", "{2}{B}");
        Draws(game, 1);
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Flying")));
        Draws(game, 2);
        Assert.Equal("2/4", PT(game, it));
        ObjectId[] dead = [Buried(game, "Two", 5, 5), Buried(game, "Three", 1, 1, cost: "{2}{G}"), Buried(game, "One", 1, 1, cost: "{G}"), Buried(game, Relic)];
        Dies(game, it);
        Assert.Equal(("1-1 One|Two", "Battlefield,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void From_the_Rubble_returns_one_of_the_chosen_type_each_turn_for_good()
    {
        var game = Open("Goblin", says: "Goblin");
        ObjectId[] dead = [Buried(game, "Goblin", 2, 2, "Goblin"), Buried(game, Bear), Buried(game, "Other", 1, 1, "Goblin"), Buried(game, Creature("Theirs", type: "Goblin"), P1)];
        Play(game, "From the Rubble", "{4}{W}{W}");
        Begin(game, Step.End, P1);
        Assert.Empty(Seen(game));
        Begin(game, Step.End);
        Assert.Equal(("1-1 Goblin|Other", "Battlefield,Graveyard,Graveyard,Graveyard", 1), (Assert.Single(Seen(game)), Zones(game, dead), Counters(game, dead[0], "finality")));
        Dies(game, dead[0]);
        Assert.Equal(Zone.Exile, In(game, dead[0]));
    }

    [Fact]
    public void Crypt_Angel_recovers_a_blue_or_red_creature_card()
    {
        var game = Open("Blue");
        ObjectId[] dead = [Buried(game, "Blue", 1, 1, cost: "{U}"), Buried(game, "Red", 1, 1, cost: "{R}"), Buried(game, Bear), Buried(game, Thing("Spell", "{U}", "Instant"))];
        var it = Play(game, "Crypt Angel", "{4}{B}");
        Assert.Equal(("1-1 Blue|Red", "Hand,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "ProtectionFromWhite"));
    }

    [Theory]
    [InlineData(false, "1-1 One|Order")]
    [InlineData(true, "1-1 One|Order|Three")]
    public void Orah_returns_a_cheaper_cleric_card_for_each_cleric_that_dies(bool herself, string offer)
    {
        var game = Open("Order");
        ObjectId[] dead = [Buried(game, Thing("Order", "{1}{W}", "Enchantment") with { Subtypes = ["Cleric"] }), Buried(game, "Three", 1, 1, "Cleric", "{2}{W}"), Buried(game, "One", 1, 1, "Cleric", "{W}"), Buried(game, Bear), Buried(game, "Four", 1, 1, "Cleric", "{3}{W}")];
        var (cleric, bear, foe) = (Mine(game, type: "Cleric", cost: "{2}{W}"), Mine(game), Foe(game, type: "Cleric", cost: "{5}"));
        var it = Play(game, "Orah, Skyclave Hierophant", "{2}{W}{B}");
        Dies(game, bear);
        Dies(game, foe);
        Assert.True(Has(game, it, "Lifelink") && Seen(game).Count == 0);
        Dies(game, herself ? it : cleric);
        Assert.Equal((offer, "Battlefield,Graveyard,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Theory]
    [InlineData(false, "0-1 One")]
    [InlineData(true, "0-1 One|Three")]
    public void Colfenor_recovers_a_frailer_creature_card_for_each_that_dies(bool himself, string offer)
    {
        var game = Open("One");
        ObjectId[] dead = [Buried(game, "One", 9, 2), Buried(game, "Three", 1, 3), Buried(game, "Seven", 1, 7), Buried(game, Relic)];
        var (mine, foe) = (Mine(game, toughness: 2), Foe(game, toughness: 9));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Colfenor, the Last Yew", "{3}{W}{B}{G}");
        Dies(game, foe);
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Vigilance") && Seen(game).Count == 0);
        Dies(game, himself ? it : mine);
        Assert.Equal((offer, "Hand,Graveyard,Graveyard,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    /// <summary>A graveyard with an old creature card, one discarded this turn, one that died this turn and a dead artifact; and one of theirs that died.</summary>
    static ObjectId[] Graves(Game game)
    {
        var old = Mine(game, "Old");
        Dies(game, old);
        Turn(game, P1);
        Turn(game, P0);
        ObjectId[] all = [old, Buried(game, Creature("Discarded")), Mine(game, "Dead"), Put(game, Relic, P0), Foe(game)];
        foreach (var x in all[2..]) Dies(game, x);
        return all;
    }

    [Fact]
    public void Gleancrawler_gleans_what_died_this_turn()
    {
        var game = Start();
        var dead = Graves(game);
        var it = Play(game, "Gleancrawler", "{3}{B}{G}{B}");
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Graveyard, true), (In(game, dead[2]), Has(game, it, "Trample")));
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Graveyard,Hand,Graveyard,Graveyard", Zones(game, dead));
    }

    [Fact]
    public void Moira_returns_a_creature_that_died_this_turn()
    {
        var game = Open("Old|Discarded|Dead");
        var dead = Graves(game);
        var it = Play(game, "Moira, Urborg Haunt", "{2}{B}");
        Fight(game, [it]);
        Assert.Equal(("1-1 Dead", "Graveyard,Graveyard,Battlefield,Graveyard,Graveyard", true), (Assert.Single(Seen(game)), Zones(game, dead), Has(game, it, "Menace")));
    }

    [Fact]
    public void Moira_returns_a_creature_that_fell_beside_her()
    {
        var game = Start();
        var (mine, foe, it) = (Mine(game), Foe(game, power: 3, toughness: 5), Put(game, "Moira, Urborg Haunt"));
        Fight(game, [it, mine], (foe, mine));
        Assert.Equal((17, Zone.Battlefield, false), (Life(game, P1), In(game, mine), game.State.Object(mine).Attacking));
        Assert.Contains(game.Log, x => x is ZoneMoved { To: Zone.Graveyard } moved && moved.Object == mine);
    }

    [Fact]
    public void Garna_recovers_every_creature_card_of_this_turn_and_hastens_the_others()
    {
        var game = Start();
        var dead = Graves(game);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Garna, the Bloodflame", "{3}{B}{R}");
        Assert.Equal("Graveyard,Hand,Hand,Graveyard,Graveyard", Zones(game, dead));
        Assert.Equal((true, false, false, true), (Has(game, mine, "Haste"), Has(game, foe, "Haste"), Has(game, it, "Haste"), Has(game, it, "Flash")));
    }

    [Fact]
    public void Rakshasa_Debaser_takes_a_creature_card_of_the_defender()
    {
        var game = Open("Theirs");
        ObjectId[] dead = [Buried(game, Creature("Theirs"), P1), Buried(game, Creature("Other"), P1), Buried(game, Relic, P1), Buried(game, Bear)];
        var it = Play(game, "Rakshasa Debaser", "{4}{B}{B}");
        Fight(game, [it]);
        Assert.Equal(("1-1 Other|Theirs", "Battlefield,Graveyard,Graveyard,Graveyard", P0, 14), (Assert.Single(Seen(game)), Zones(game, dead), Controller(game, dead[0]), Life(game, P1)));
    }

    [Fact]
    public void Rakshasa_Debaser_has_an_encore()
    {
        var game = Open("Theirs");
        var (it, theirs) = (Buried(game, Named("Rakshasa Debaser")), Buried(game, Creature("Theirs"), P1));
        OnlyAsASorcery(game, it, "{6}{B}{B}");
        Pay(game, it, "{6}{B}{B}");
        Assert.Equal((Zone.Exile, "6/6 Black Creature Demon", true), (In(game, it), Made(game), Has(game, Tokens(game)[0].Id, "Haste")));
        Fight(game, []);
        Assert.Equal((14, Zone.Battlefield), (Life(game, P1), In(game, theirs)));
        Combat(game, Step.End, []);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Infernal_Caretaker_sends_every_zombie_card_back_to_its_owner()
    {
        var game = Start();
        ObjectId[] dead = [Buried(game, Creature("A", type: "Zombie")), Buried(game, Creature("B", type: "Zombie"), P1), Buried(game, Thing("Rite", "{1}", "Sorcery") with { Subtypes = ["Zombie"] }), Buried(game, Bear)];
        var it = FaceDown(game, "Infernal Caretaker");
        FaceUp(game, it, "{3}{B}");
        Assert.Equal(("Hand,Hand,Hand,Graveyard", 2, 1, "2/2 Black Creature Cleric Human"), (Zones(game, dead), Hand(game), Hand(game, P1), Looks(game, it)));
    }

    [Fact]
    public void Debtors_Knell_raises_any_creature_card_each_upkeep_of_yours()
    {
        var game = Open("Theirs");
        ObjectId[] dead = [Buried(game, Creature("Theirs"), P1), Buried(game, Bear), Buried(game, Relic, P1)];
        Play(game, "Debtors' Knell", "{4}{W}{B}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Seen(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("1-1 Test Bear|Theirs", "Battlefield,Graveyard,Graveyard", P0), (Assert.Single(Seen(game)), Zones(game, dead), Controller(game, dead[0])));
    }

    [Theory]
    [InlineData("Holy Strength", "3/4")]
    [InlineData("Abundant Growth", "2/2")]
    public void Iridescent_Drake_wears_an_aura_out_of_any_graveyard(string aura, string size)
    {
        var game = Open(aura);
        Put(game, "Plains", P1);
        var (dead, other) = (Buried(game, Named(aura), P1), Buried(game, Idol));
        var it = Play(game, "Iridescent Drake", "{3}{U}");
        Assert.Equal((size, true, Zone.Graveyard), (PT(game, it), Has(game, it, "Flying"), In(game, other)));
        if (size == "2/2") Assert.Equal(Zone.Graveyard, In(game, dead));
        else Assert.Equal((it, P0), (Bearer(game, dead).Value, Controller(game, dead)));
    }

    [Fact]
    public void Dutiful_Attendant_recovers_another_creature_card_as_it_dies()
    {
        var game = Open("Dutiful Attendant|Bear");
        ObjectId[] dead = [Buried(game, Creature("Bear")), Buried(game, Creature("Theirs"), P1), Buried(game, Relic)];
        var it = Play(game, "Dutiful Attendant", "{2}{B}");
        Dies(game, it);
        Assert.Equal(("1-1 Bear", "Hand,Graveyard,Graveyard", Zone.Graveyard), (Assert.Single(Seen(game)), Zones(game, dead), In(game, it)));
    }

    [Fact]
    public void Body_Launderer_exiled_in_response_still_measures_by_its_last_power()
    {
        var game = Open("Four");
        var it = Put(game, "Body Launderer");
        Count(game, it, "+1/+1", 1);
        ObjectId[] dead = [Buried(game, "Four", 4, 1), Buried(game, "One", 1, 1)];
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(("1-1 Four|One", "Battlefield,Graveyard"), (Assert.Single(Seen(game)), Zones(game, dead)));
    }

    [Fact]
    public void Colfenor_finds_one_that_died_together_with_another()
    {
        var game = Open("Frail");
        var (tough, frail) = (Mine(game, "Tough", toughness: 4), Mine(game, "Frail", toughness: 1));
        Put(game, "Colfenor, the Last Yew");
        Cast(game, "Wrath of God");
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, frail), In(game, tough)));
        Assert.Equal(["0-1 Frail", "0-1 Frail|Tough"], Seen(game).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("{2}{R}", "0-1 Foe")]
    [InlineData("{3}{R}", "0-1 Dear|Foe")]
    public void Hammerhead_Tyrant_counts_the_x_of_the_spell(string mana, string offer)
    {
        var game = Open("Foe|P1");
        Foe(game); Foe(game, "Dear", cost: "{3}{G}");
        Put(game, "Hammerhead Tyrant");
        As(game, Held(game, Named("Blaze")), null, mana, x: true);
        Assert.Contains(offer, Seen(game));
    }

    [Fact]
    public void Muck_Drubb_takes_every_target_of_a_spell_aimed_at_one_creature_throughout()
    {
        var game = Open("Seeds of Strength", them: new Do("Mine"));
        var mine = Mine(game);
        Cast(game, "Seeds of Strength", P1, settle: false);
        var it = Cast(game, "Muck Drubb");
        Assert.Equal(("2/2", "6/6"), (PT(game, mine), PT(game, it)));
    }

    [Fact]
    public void Bilbo_finds_a_card_when_he_hits_a_battle()
    {
        var game = Start();
        var (dead, siege) = (Buried(game, Relic), Put(game, "Invasion of Tolvada // The Broken Sky", P1));
        var it = Put(game, "Bilbo, Unexpected Adventurer");
        game.DealDamage(it, TargetRef.Of(siege), 2, false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, dead));
        game.DealDamage(it, TargetRef.Of(siege), 1, true);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, dead));
    }

    [Fact]
    public void Sandbender_Scavengers_exiled_measure_by_their_last_power()
    {
        var game = Open("Four");
        var it = Put(game, "Sandbender Scavengers");
        var printed = Now(game, it).Power;
        Sacrifices(game, Mine(game));
        ObjectId[] dead = [Buried(game, "Four", 1, 1, cost: $"{{{printed + 1}}}"), Buried(game, "Five", 1, 1, cost: $"{{{printed + 2}}}")];
        Dies(game, it);
        Assert.Equal((Zone.Exile, "Battlefield,Graveyard"), (In(game, it), Zones(game, dead)));
    }

    [Theory]
    [InlineData(1, Zone.Battlefield)]
    [InlineData(0, Zone.Hand)]
    public void Bane_replaces_the_dead_with_one_no_tougher_than_it_last_was(int counters, Zone zone)
    {
        var game = Open("Three", them: new Do(yes: false));
        Put(game, "Bane, Lord of Darkness");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", counters);
        var held = Held(game, Creature("Three", 3, 3));
        Dies(game, mine);
        Assert.Equal(zone, In(game, held));
    }

    [Fact]
    public void Lena_guards_those_weaker_than_she_last_was()
    {
        var game = Start();
        var it = Put(game, "Lena, Selfless Champion");
        var printed = Now(game, it).Power;
        Count(game, it, "+1/+1", 1);
        ObjectId[] all = [Mine(game, power: printed), Mine(game, power: printed + 1), Foe(game, power: 0)];
        Pay(game, it);
        Assert.Equal([true, false, false], all.Select(x => Has(game, x, "Indestructible")));
    }

    [Fact]
    public void Ribbons_out_of_the_graveyard_has_its_x_reduced_too()
    {
        var game = Start();
        Put(game, "Dirgur Focusmage // Braingeyser");
        var it = Buried(game, Named("Cut // Ribbons"));
        As(game, it, "back", "{2}{B}{B}", x: true);
        Assert.Equal((17, Zone.Exile), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Stensian_Sanguinist_does_not_look_to_the_creature_of_an_earlier_combat_of_the_turn()
    {
        var game = Open("Later|Mine");
        var (mine, foe) = (Mine(game), Foe(game, power: 0, toughness: 9));
        var it = Put(game, "Stensian Sanguinist // Exsanguinate");
        Fight(game, [mine], (foe, mine));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        var later = Mine(game, "Later");
        Fight(game, [mine]);
        Assert.Equal((18, true, false), (Life(game, P1), Has(game, later, "Deathtouch"), Prepared(game, it)));
    }

    [Fact]
    public void Melee_takes_the_unblocked_out_of_this_combat_alone()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] attackers = [mine];
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) Combat(game, step, attackers);
        Cast(game, "Melee");
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, attackers);
        game.Emit(new CombatEnded());
        Assert.Equal((20, false), (Life(game, P1), Tapped(game, mine)));
        Fight(game, attackers);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Radiate", "5/5 5/5 5/5")]
    [InlineData("Willbender", "5/5 2/2 2/2")]
    public void A_spell_aimed_at_one_creature_throughout_targets_only_that_but_has_no_single_target(string name, string sizes)
    {
        var game = Open("Seeds of Strength", them: new Do("Mine"));
        ObjectId[] all = [Mine(game), Mine(game, "Other"), Foe(game)];
        var it = name == "Willbender" ? FaceDown(game, name) : Held(game, Named(name));
        Cast(game, "Seeds of Strength", P1, settle: false);
        if (name == "Willbender")
            FaceUp(game, it, "{1}{U}");
        else
            Assert.Equal(Zone.Graveyard, In(game, As(game, it, null, "{3}{R}{R}")));
        Settle(game);
        Assert.Equal(sizes, PTs(game, all));
    }

    [Fact]
    public void Ivy_is_every_target_of_her_copy()
    {
        var game = Open("Mine");
        var (mine, ivy) = (Mine(game), Put(game, "Ivy, Gleeful Spellthief"));
        var printed = Now(game, ivy).Power;
        Cast(game, "Seeds of Strength");
        Assert.Equal((5, printed + 3), (Now(game, mine).Power, Now(game, ivy).Power));
    }

    [Theory]
    [InlineData("Seeds of Strength", false)]
    [InlineData("Giant Growth", true)]
    public void Meddle_changes_a_target_only_of_a_spell_that_has_one(string spell, bool changed)
    {
        var game = Open(spell + "|Foe", them: new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, spell, P1, settle: false);
        Cast(game, "Meddle");
        Assert.Equal(changed ? "2/2 5/5" : "5/5 2/2", PTs(game, mine, foe));
    }
}
