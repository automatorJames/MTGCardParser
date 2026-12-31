using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 057: abilities under an "if" about how a spell was cast, what a permanent wears or was, deserts, and spells copied or countered.</summary>
public sealed class Parcel057Tests : CardPlay
{
    const int FaceDownWay = -3, MadnessWay = -4, EvokeWay = -8, PrototypeWay = -23, MayhemWay = -29, EmergeWay = -31, WebWay = -34, ConvertedWay = -39, AnyWay = int.MinValue;

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Rock(Game game, string name = "Rock", PlayerId? owner = null, string type = "Artifact", string cost = "{2}") => Put(game, Thing(name, cost, type), owner ?? P0);

    static void Hold(Game game, PlayerId? who = null, int count = 1, string name = "Held")
    {
        for (var i = 0; i < count; i++) Put(game, Creature(name), who ?? P0, Zone.Hand);
    }

    static ObjectId Dead(Game game, string name, PlayerId? owner = null) => Put(game, name.StartsWith("Test") ? Creature(name) : Named(name), owner ?? P0, Zone.Graveyard);

    static ObjectId[] Lands(Game game, string name, int count, PlayerId? owner = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Move(Game game, ObjectId id, Zone zone)
    {
        game.MoveToZone(id, zone);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string Tell(Game game, ObjectId id) => string.Join(" ", new[] { Looks(game, id) }.Concat(Now(game, id).Keywords.Order()));

    /// <summary>What tokens a player has, each with its keywords.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Tell(game, x.Id)).Order());

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    static bool Open(Game game, ObjectId card, string mana, int way, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (x.Alternative == way || way == AnyWay && x.Alternative is not (EmergeWay or PrototypeWay)));
    }

    /// <summary>Casts a card for just this mana, all of which must be spent, in the way named.</summary>
    static ObjectId CastFor(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true)
    {
        Assert.True(Open(game, card, mana, way, by), "not castable");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (x.Alternative == way || way == AnyWay && x.Alternative is not (EmergeWay or PrototypeWay))), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId CastFor(Game game, string card, string mana, int way = -1, PlayerId? by = null, bool settle = true) => CastFor(game, Put(game, card, by, Zone.Hand), mana, way, by, settle);

    /// <summary>Cast from the hand for its cost, cast from the graveyard under Yawgmoth's Will, or put onto the battlefield.</summary>
    static ObjectId Come(Game game, string card, string mana, string how)
    {
        if (how == "hand") return CastFor(game, card, mana);
        if (how == "put") return Enter(game, card);
        var id = Put(game, card, P0, Zone.Graveyard);
        Cast(game, "Yawgmoth's Will");
        return CastFor(game, id, mana, AnyWay);
    }

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
    }

    /// <summary>Goes to a step and leaves what triggers on the stack.</summary>
    static void Wait(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        game.CheckStateAndTriggers();
    }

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

    /// <summary>A game in which what player 0 is asked is kept.</summary>
    static (Game Game, Asked Asked) Heard(Do first, Do second = null)
    {
        var asked = new Asked(first);
        second ??= new Do();
        var game = Start(asked, second);
        _agents.AddOrUpdate(game, [first, second]);
        return (game, asked);
    }

    /// <summary>Takes an ability on the stack wherever one is offered, and names these colors in turn.</summary>
    sealed class Odd(Do rest, params string[] colors) : IDecisionMaker
    {
        readonly Queue<string> _colors = new(colors);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets offered when offered.Candidates.Any(x => x.IsAbility) => DecisionResponse.Of(offered.Candidates.Where(x => x.IsAbility).Take(1)),
            ChooseOne { Prompt: "Choose a color" } one when _colors.Count > 0 => DecisionResponse.Choose(one.Options.IndexOf(_colors.Dequeue())),
            _ => rest.Decide(state, decision),
        };
    }

    static string InPool(Game game, PlayerId? of = null) => string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[^1] == '}' ? ManaCost.Symbol(x)[^2] : ManaCost.Symbol(x)[0], game.State.Player(of ?? P0).Pool.Of(x))));

    // ---- The mana that was spent --------------------------------------------------------------------------------

    [Theory]
    [InlineData("{W}{G}{B}", 0)]
    [InlineData("{2}{W}", 1)]
    public void Shrieking_Grotesque_makes_a_player_discard_if_black_mana_was_spent(string mana, int left)
    {
        var game = Start(new Do("P1"));
        Hold(game, P1);
        Hold(game);
        var it = CastFor(game, "Shrieking Grotesque", mana);
        Assert.Equal(($"1:{left}", "2/1 White Creature Gargoyle Flying"), (Hands(game), Tell(game, it)));
    }

    [Theory]
    [InlineData("{3}{G}{G}", Zone.Exile, 0)]
    [InlineData("{3}{U}{U}", Zone.Battlefield, 1)]
    [InlineData("{3}{G}{U}", Zone.Battlefield, 0)]
    [InlineData("{1}{G}{G}{U}{U}", Zone.Exile, 1)]
    public void Wistfulness_does_what_the_mana_spent_allows(string mana, Zone theirs, int cards)
    {
        var game = Start(new Do("Own|Theirs"));
        var (own, relic) = (Rock(game, "Own"), Rock(game, "Theirs", P1, "Enchantment"));
        var it = CastFor(game, "Wistfulness", mana);
        Assert.Equal((Zone.Battlefield, theirs, cards, cards, "6/5"), (In(game, own), In(game, relic), Hand(game), game.P0().Graveyard.Count, PT(game, it)));
    }

    [Fact]
    public void Wistfulness_evoked_for_blue_draws_and_is_sacrificed()
    {
        var game = Start();
        var relic = Rock(game, "Theirs", P1);
        var it = CastFor(game, "Wistfulness", "{U}{U}", EvokeWay);
        Assert.Equal((Zone.Battlefield, 1, 2, Zone.Graveyard), (In(game, relic), Hand(game), game.P0().Graveyard.Count, In(game, it)));
    }

    [Theory]
    [InlineData("{4}{W}{W}", 2, "2/2", false)]
    [InlineData("{4}{R}{R}", 0, "3/3", true)]
    [InlineData("{4}{R}{W}", 0, "2/2", false)]
    [InlineData("{2}{R}{R}{W}{W}", 2, "3/3", true)]
    public void Catharsis_does_what_the_mana_spent_allows(string mana, int kithkin, string size, bool haste)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        CastFor(game, "Catharsis", mana);
        Assert.Equal((kithkin, size, haste, "2/2"), (On(game, "Kithkin"), PT(game, mine), Has(game, mine, "Haste"), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal(("2/2", false, string.Join(", ", Enumerable.Repeat("1/1 White Green Creature Kithkin", kithkin))), (PT(game, mine), Has(game, mine, "Haste"), Made(game)));
    }

    [Fact]
    public void Catharsis_evoked_for_red_strengthens_the_others_and_is_sacrificed()
    {
        var game = Start();
        var mine = Mine(game);
        var it = CastFor(game, "Catharsis", "{R}{R}", EvokeWay);
        Assert.Equal((Zone.Graveyard, "3/3", true, 0), (In(game, it), PT(game, mine), Has(game, mine, "Haste"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{3}{W}{B}", 20)]
    [InlineData("{4}{B}", 18)]
    public void Revenant_Patriarch_has_a_player_skip_one_combat_and_cannot_block(string mana, int life)
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game);
        var it = CastFor(game, "Revenant Patriarch", mana);
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(life, Life(game));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
        Turn(game, P1, Step.Untap);
        Fight(game, [foe], (it, foe));
        Assert.Equal(life - 2, Life(game));
    }

    // ---- The monarch and the initiative ---------------------------------------------------------------------------

    [Theory]
    [InlineData("mine", 0)]
    [InlineData("plain", -1)]
    [InlineData("theirs", -1)]
    [InlineData("they reign", 1)]
    [InlineData("they reign in response", 1)]
    public void Crown_of_Gondor_makes_you_the_monarch_if_there_is_none(string how, int monarch)
    {
        var game = Start();
        Put(game, "Crown of Gondor");
        if (how == "they reign") game.Emit(new BecameMonarch(P1));
        Put(game, Bear with { Supertypes = how == "plain" ? [] : ["Legendary"] }, how == "theirs" ? P1 : P0);
        game.CheckStateAndTriggers();
        if (how.EndsWith("response")) game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(monarch, game.State.Monarch?.Value ?? -1);
    }

    [Theory]
    [InlineData(false, "{4}")]
    [InlineData(true, "{1}")]
    public void Crown_of_Gondor_counts_your_creatures_and_is_cheap_for_the_monarch(bool monarch, string cost)
    {
        var game = Start(new Do("Mine"));
        var (mine, _, _) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        game.Emit(new BecameMonarch(monarch ? P0 : P1));
        var crown = Play(game, "Crown of Gondor", "{3}");
        Pay(game, crown, cost, "equip");
        Assert.Equal("4/4", PT(game, mine));
        Mine(game);
        Assert.Equal("5/5", PT(game, mine));
    }

    const string Starscream = "Starscream, Power Hungry // Starscream, Seeker Leader";

    [Theory]
    [InlineData(0, 0, 18)]
    [InlineData(1, 0, 20)]
    [InlineData(-1, 0, 20)]
    [InlineData(0, 1, 20)]
    public void Starscream_Power_Hungry_drains_when_the_monarch_draws(int monarch, int draws, int life)
    {
        var game = Start();
        var it = CastFor(game, Starscream, "{3}{B}");
        Assert.Equal(("2/3 Black Artifact Creature Robot", true), (Looks(game, it), Has(game, it, "Flying")));
        if (monarch >= 0) game.Emit(new BecameMonarch(new PlayerId(monarch)));
        game.Draw(new PlayerId(draws), 1);
        Settle(game);
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Fact]
    public void Starscream_Power_Hungry_converts_once_when_creatures_hit_you()
    {
        var game = Start();
        var (one, two) = (Foe(game), Foe(game));
        var it = CastFor(game, Starscream, "{3}{B}");
        Hit(game, one, P0, 1, false);
        Assert.Equal("2/3 Black Artifact Creature Robot", Looks(game, it));
        Turn(game, P1);
        Fight(game, [one, two]);
        Assert.Equal((15, "Black Artifact Vehicle"), (Life(game), Looks(game, it)));
        Turn(game, P0);
        Assert.Equal(("2/3 Black Artifact Creature Vehicle", true, true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Haste"), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData(-1, 1, "Starscream, Seeker Leader")]
    [InlineData(0, 0, "Starscream, Seeker Leader")]
    [InlineData(1, 0, Starscream)]
    public void Starscream_Seeker_Leader_crowns_who_it_hits_and_converts_as_you_are_crowned(int monarch, int then, string face)
    {
        var game = Start();
        if (monarch >= 0) game.Emit(new BecameMonarch(new PlayerId(monarch)));
        var it = CastFor(game, Starscream, "{2}{B}", ConvertedWay);
        Assert.Equal("Starscream, Seeker Leader", game.State.Object(it).Card.Name);
        Fight(game, [it]);
        Assert.Equal((18, then, face), (Life(game, P1), game.State.Monarch?.Value ?? -1, game.State.Object(it).Card.Name));
    }

    // ---- What it is, was, or wears --------------------------------------------------------------------------------

    [Fact]
    public void Gruff_Triplets_are_three_and_leave_their_strength_to_the_others()
    {
        var game = Start();
        var (mine, theirs) = (Mine(game), Put(game, "Gruff Triplets", P1));
        Settle(game);
        var it = Play(game, "Gruff Triplets", "{3}{G}{G}{G}");
        Assert.Equal("3/3 Green Creature Satyr Warrior Trample, 3/3 Green Creature Satyr Warrior Trample", Made(game));
        var tokens = Tokens(game).Select(x => x.Id).ToArray();
        Count(game, tokens[0], "+1/+1", 2);
        Dies(game, tokens[0]);
        Assert.Equal((5, 5, "8/8", 0, 0), (Counters(game, it), Counters(game, tokens[1]), PT(game, it), Counters(game, mine), Counters(game, theirs)));
    }

    [Theory]
    [InlineData(true, 1, 18)]
    [InlineData(false, 2, 20)]
    public void Rubblebelt_Braggart_may_be_suspected_as_it_attacks(bool yes, int asked, int life)
    {
        var (game, heard) = Heard(new Do(yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Rubblebelt Braggart", "{4}{R}");
        Fight(game, [it]);
        Assert.Equal(yes, Has(game, it, "Menace"));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal((asked, 10), (heard.Prompts.Count(x => x.Contains("suspect", StringComparison.OrdinalIgnoreCase)), Life(game, P1)));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("killed", 1)]
    [InlineData("attacking", 1)]
    [InlineData("blocking", 0)]
    [InlineData("after blocking", 1)]
    public void Guildsworn_Prowler_draws_unless_it_died_blocking(string how, int cards)
    {
        var game = Start();
        var foe = Foe(game, how == "after blocking" ? 0 : 2, 5);
        var it = Play(game, "Guildsworn Prowler", "{1}{B}");
        if (how == "attacking") Fight(game, [it], (foe, it));
        if (how.EndsWith("blocking"))
        {
            Turn(game, P1);
            Fight(game, [foe], (it, foe));
        }
        if (how is "killed" or "after blocking") Dies(game, it);
        Assert.Equal((Zone.Graveyard, cards, how == "killed" ? Zone.Battlefield : Zone.Graveyard), (In(game, it), Hand(game), In(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Infernal_Vessel_comes_back_once_as_a_demon_for_its_owner(bool stolen)
    {
        var game = Start();
        var it = Play(game, "Infernal Vessel", "{2}{B}");
        if (stolen) Give(game, it, P1);
        Dies(game, it);
        Assert.Equal(("4/3 Black Creature Cleric Demon Human", 2, P0), (Looks(game, it), Counters(game, it), game.State.Object(it).Controller));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void Narcolepsy_taps_its_creature_in_each_upkeep(int whose, bool tapped)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        CastFor(game, "Narcolepsy", "{1}{U}");
        if (tapped) game.Emit(new Tapped(foe));
        Wait(game, Step.Upkeep, new PlayerId(whose));
        Assert.Equal((tapped ? 0 : 1, tapped), (game.State.Stack.Count, Tapped(game, foe)));
        Settle(game);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
    }

    [Theory]
    [InlineData("Wolf", false)]
    [InlineData("Werewolf", false)]
    [InlineData("Bear", true)]
    public void Howl_of_the_Hunt_untaps_a_wolf_or_werewolf(string type, bool tapped)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: type);
        Next(game, P1);
        game.Emit(new Tapped(mine));
        CastFor(game, "Howl of the Hunt", "{2}{G}");
        Assert.Equal((tapped, "4/4", true), (Tapped(game, mine), PT(game, mine), Has(game, mine, "Vigilance")));
    }

    [Theory]
    [InlineData("Human", true, "1/1 White Creature Spirit Flying")]
    [InlineData("Human", false, "")]
    [InlineData("Bear", true, "")]
    public void Avacyns_Collar_leaves_a_spirit_for_a_human_who_wore_it(string type, bool worn, string made)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: type);
        var collar = Play(game, "Avacyn's Collar", "{1}");
        if (worn) Pay(game, collar, "{2}", "equip");
        Assert.Equal((worn ? "3/2" : "2/2", worn), (PT(game, mine), Has(game, mine, "Vigilance")));
        Dies(game, mine);
        Assert.Equal((made, Zone.Battlefield), (Made(game), In(game, collar)));
    }

    [Theory]
    [InlineData("theirs", true)]
    [InlineData("mine", false)]
    [InlineData("theirs under my control", true)]
    [InlineData("mine under their control", false)]
    [InlineData("their artifact", false)]
    [InlineData("their discarded card", false)]
    public void Lurking_Skirge_wakes_when_a_creature_goes_to_an_opponents_graveyard(string which, bool wakes)
    {
        var game = Start();
        var it = Play(game, "Lurking Skirge", "{1}{B}");
        var dying = which.Contains("artifact") ? Rock(game, owner: P1) : which.Contains("discarded") ? Put(game, Bear, P1, Zone.Hand) : which.StartsWith("their") ? Foe(game) : Mine(game);
        if (which.EndsWith("control")) Give(game, dying, which.Contains("my") ? P0 : P1);
        Move(game, dying, Zone.Graveyard);
        Turn(game, P1);
        Assert.Equal(wakes ? "3/2 Black Creature Imp Phyrexian Flying" : "Black Enchantment", Tell(game, it));
        if (!wakes) return;
        Wait(game, Step.Main1, P1);
        game.MoveToZone(Foe(game), Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("Unholy Strength", 1)]
    [InlineData("Bonesplitter", 1)]
    [InlineData("Bonesplitter|Unholy Strength", 1)]
    [InlineData("Bonesplitter in response", 0)]
    public void Warchanter_Skald_brings_a_dwarf_when_tapped_wearing_something(string worn, int dwarves)
    {
        var game = Start();
        var it = Play(game, "Warchanter Skald", "{2}{W}");
        var things = worn.Replace(" in response", "").Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => Wear(game, x, it)).ToArray();
        game.Tap(it);
        game.CheckStateAndTriggers();
        if (worn.EndsWith("response")) game.MoveToZone(things[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("2/1 Red Creature Berserker Dwarf", dwarves)), Made(game));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(worn.EndsWith("response") ? 0 : 2 * dwarves, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Unholy Strength", "", 1)]
    [InlineData("Bonesplitter", "", 0)]
    [InlineData("Unholy Strength", "aura", 0)]
    [InlineData("Unholy Strength", "druid", 1)]
    public void Dreampod_Druid_makes_a_saproling_each_upkeep_while_enchanted(string worn, string gone, int saprolings)
    {
        var game = Start();
        var it = Play(game, "Dreampod Druid", "{1}{G}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        var aura = Wear(game, worn, it, P1);
        Wait(game, Step.Upkeep, P1);
        if (gone != "") game.MoveToZone(gone == "aura" ? aura : it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Green Creature Saproling", saprolings)), Made(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(gone == "" ? 2 * saprolings : saprolings, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, "Divination", 1, "20:16")]
    [InlineData(true, "Llanowar Elves", 1, "20:18")]
    [InlineData(true, "Divination", 0, "20:18")]
    [InlineData(false, "Divination", 1, "20:20")]
    public void Scab_Clan_Berserker_once_renowned_punishes_noncreature_spells(bool hits, string spell, int by, string lives)
    {
        var game = Start();
        var it = CastFor(game, "Scab-Clan Berserker", "{1}{R}{R}");
        if (hits) Fight(game, [it]);
        Assert.Equal(hits ? "3/3" : "2/2", PT(game, it));
        if (by == 1) Turn(game, P1, Step.Main1);
        else Begin(game, Step.Main2);
        Cast(game, spell, new PlayerId(by));
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(true, "7/7", Zone.Graveyard, 13)]
    [InlineData(false, "4/4", Zone.Battlefield, 16)]
    public void Polis_Crusher_monstrous_destroys_an_enchantment_of_who_it_hits(bool monstrous, string size, Zone theirs, int life)
    {
        var game = Start(new Do("Own|Theirs"));
        var (own, their) = (Rock(game, "Own", type: "Enchantment"), Rock(game, "Theirs", P1, "Enchantment"));
        var it = Play(game, "Polis Crusher", "{2}{R}{G}");
        if (monstrous) Pay(game, it, "{4}{R}{G}");
        Assert.True(Has(game, it, "Trample"));
        Assert.False(CanCast(game, Put(game, "Unholy Strength", P0, Zone.Hand)));
        Fight(game, [it]);
        Assert.Equal((size, Zone.Battlefield, theirs, life), (PT(game, it), In(game, own), In(game, their), Life(game, P1)));
        if (monstrous) Use(game, it);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("Holy Strength", false, Zone.Exile)]
    [InlineData("Holy Strength", true, Zone.Battlefield)]
    [InlineData("Bonesplitter", false, Zone.Battlefield)]
    public void Krond_exiles_a_permanent_when_it_attacks_enchanted(string worn, bool gone, Zone foe)
    {
        var game = Start(new Do("Foe"));
        var target = Foe(game);
        var it = Play(game, "Krond the Dawn-Clad", "{G}{G}{G}{W}{W}{W}");
        var thing = Wear(game, worn, it);
        Combat(game, Step.BeginCombat, [it]);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(thing, Zone.Graveyard);
        Settle(game);
        Assert.Equal((foe, true, true), (In(game, target), Has(game, it, "Flying"), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("Bonesplitter|Bonesplitter|Holy Strength", "22:11")]
    [InlineData("Holy Strength", "20:17")]
    public void Whiplash_drains_for_each_equipment_it_wears(string worn, string lives)
    {
        var game = Start();
        var it = Play(game, "Whiplash, Vengeful Engineer", "{B}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        foreach (var thing in worn.Split('|')) Wear(game, thing, it);
        Put(game, "Bonesplitter");
        Fight(game, [it]);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("", 2)]
    [InlineData("tapped", 0)]
    [InlineData("declined", 0)]
    [InlineData("my own", 0)]
    public void Farsight_Mask_draws_for_each_source_that_hurts_you(string how, int cards)
    {
        var game = Start(new Do(yes: how != "declined"));
        var (one, two) = (Foe(game), Foe(game));
        var mask = Play(game, "Farsight Mask", "{5}");
        if (how == "tapped") game.Emit(new Tapped(mask));
        if (how == "my own") Hit(game, mask, P0, 4, false);
        else
        {
            Turn(game, P1);
            Fight(game, [one, two]);
        }
        Assert.Equal((cards, 16), (Hand(game), Life(game)));
    }

    [Fact]
    public void Farsight_Mask_tapped_in_response_draws_nothing()
    {
        var game = Start();
        var foe = Foe(game);
        var mask = Put(game, "Farsight Mask");
        game.DealDamage(foe, TargetRef.Of(P0), 3, false);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.Emit(new Tapped(mask));
        Settle(game);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(false, 0, 0)]
    [InlineData(true, 1, 0)]
    public void Katara_Bending_Prodigy_grows_at_your_end_step_if_tapped(bool tapped, int whose, int counters)
    {
        var game = Start();
        var it = Play(game, "Katara, Bending Prodigy", "{2}{U}");
        if (tapped) game.Emit(new Tapped(it));
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Katara_Bending_Prodigy_waterbends_with_herself_and_others()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Rock(game);
        var foe = Foe(game);
        var it = Play(game, "Katara, Bending Prodigy", "{2}{U}");
        Assert.False(Offered(game, it, "{1}"));
        var bear = Cast(game, Bear);
        Assert.True(Offered(game, it, "{1}"));
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal((1, true, true, false, 0), (Hand(game), Tapped(game, it), Tapped(game, bear), Tapped(game, foe), game.P0().Pool.Total));
        Pay(game, it, "{6}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Voodoo_Doll_gathers_pins_and_goes_off_on_you_if_untapped()
    {
        var game = Start();
        var it = Play(game, "Voodoo Doll", "{6}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "pin"));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "pin"));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, "18:20"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Voodoo_Doll_used_costs_twice_its_pins_and_stays()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        var it = Put(game, "Voodoo Doll");
        Count(game, it, "pin", 2);
        Pay(game, it, "{4}{T}");
        Begin(game, Step.End);
        Assert.Equal((2, Zone.Battlefield, "20:20"), (Damage(game, foe), In(game, it), Lives(game)));
        game.Emit(new Untapped(it));
        Pool(game, "{4}");
        game.Take(Abilities(game, it)[0], P0);
        game.Emit(new CountersChanged(it, "pin", 1));
        Settle(game);
        Assert.Equal(5, Damage(game, foe));
    }

    [Theory]
    [InlineData("Bonesplitter", 0, true, "6/4 White Creature Cleric Human", Zone.Exile)]
    [InlineData("Bonesplitter", 0, false, "6/4 White Creature Cleric Human", Zone.Battlefield)]
    [InlineData("Bonesplitter", 1, true, "5/3 White Creature Cleric Human", Zone.Battlefield)]
    [InlineData("Holy Strength", 0, true, "4/5 White Creature Cleric Human", Zone.Battlefield)]
    public void Avacynian_Missionaries_transform_equipped_and_exile_a_creature_while_they_stay(string worn, int whose, bool yes, string looks, Zone zone)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Avacynian Missionaries // Lunarch Inquisitors", "{3}{W}");
        var thing = Wear(game, worn, it);
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal((looks, zone, it), (Looks(game, it), In(game, foe), game.State.Object(thing).AttachedTo));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    // ---- Bargained --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Artifact", true, "WUBB")]
    [InlineData("Artifact", false, "")]
    [InlineData("Creature", true, "")]
    public void Realm_Scorcher_Hellkite_bargained_makes_four_mana_of_any_colors(string fodder, bool yes, string pool)
    {
        var game = Start(new Odd(new Do("Fodder|P1", yes ? null : "bargain"), "White", "Blue", "Black", "Black"));
        var given = Rock(game, fodder == "Creature" ? "Other" : "Fodder", type: fodder);
        var it = CastFor(game, "Realm-Scorcher Hellkite", "{4}{R}{R}");
        Assert.Equal((pool, pool == "" ? Zone.Battlefield : Zone.Graveyard, "4/6"), (InPool(game), In(game, given), PT(game, it)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Pay(game, it, "{1}{R}");
        Assert.Equal(19, Life(game, P1));
    }

    [Theory]
    [InlineData("Enchantment", Zone.Hand)]
    [InlineData("token", Zone.Hand)]
    [InlineData("Land", Zone.Graveyard)]
    public void Tenacious_Tomeseeker_bargained_returns_an_instant_or_sorcery(string fodder, Zone zone)
    {
        var game = Start(new Do("Fodder|Test Dead|Shock"));
        var (creature, shock) = (Dead(game, "Test Dead"), Dead(game, "Shock"));
        var given = Put(game, fodder == "token" ? Creature("Fodder") with { IsToken = true } : Thing("Fodder", "{2}", fodder), P0);
        var it = CastFor(game, "Tenacious Tomeseeker", "{2}{U}");
        Assert.Equal((Zone.Graveyard, zone, zone == Zone.Graveyard, "3/2"), (In(game, creature), In(game, shock), game.State.Object(given)?.Zone == Zone.Battlefield, PT(game, it)));
    }

    [Theory]
    [InlineData("", "2/2", 0)]
    [InlineData("Unholy Strength", "5/4", 1)]
    [InlineData("Bonesplitter", "5/3", 1)]
    [InlineData("Bonesplitter|Unholy Strength", "8/5", 2)]
    [InlineData("Bonesplitter|Bonesplitter", "8/4", 1)]
    public void Gunner_Conscript_leaves_junk_for_what_it_wore(string worn, string size, int junk)
    {
        var game = Start();
        var it = Play(game, "Gunner Conscript", "{1}{G}");
        foreach (var thing in worn.Split('|', StringSplitOptions.RemoveEmptyEntries)) Wear(game, thing, it);
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Trample")));
        Dies(game, it);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("Colorless Artifact Junk", junk)), Made(game));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Battlefield)]
    public void Troublemaker_Ouphe_bargained_exiles_an_opponents_artifact_or_enchantment(bool bargain, Zone zone)
    {
        var game = Start(new Do("Fodder|Own|Theirs", bargain ? null : "bargain"));
        var (own, theirs, fodder) = (Rock(game, "Own"), Rock(game, "Theirs", P1, "Enchantment"), Rock(game, "Fodder"));
        CastFor(game, "Troublemaker Ouphe", "{1}{G}");
        Assert.Equal((Zone.Battlefield, zone, bargain ? Zone.Graveyard : Zone.Battlefield), (In(game, own), In(game, theirs), In(game, fodder)));
    }

    [Theory]
    [InlineData(true, true, Zone.Graveyard, 3)]
    [InlineData(false, true, Zone.Battlefield, 0)]
    [InlineData(true, false, Zone.Hand, 0)]
    public void Agathas_Champion_bargained_fights_up_to_one_creature_you_dont_control(bool bargain, bool there, Zone zone, int damage)
    {
        var game = Start(new Do("Fodder|Mine|Foe", bargain ? null : "bargain"));
        Rock(game, "Fodder");
        var (mine, foe) = (Mine(game), Put(game, Creature("Foe", 3, 3), P1, there ? Zone.Battlefield : Zone.Hand));
        var it = CastFor(game, "Agatha's Champion", "{4}{G}");
        Assert.Equal((zone, Zone.Battlefield, damage, true), (In(game, foe), In(game, mine), Damage(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(true, "23:17")]
    [InlineData(false, "20:20")]
    public void High_Fae_Negotiator_bargained_drains_three(bool bargain, string lives)
    {
        var game = Start(new Do(no: bargain ? null : "bargain"));
        Rock(game);
        var it = CastFor(game, "High Fae Negotiator", "{3}{B}{B}");
        Assert.Equal((lives, "3/5", true), (Lives(game), PT(game, it), Has(game, it, "Flying")));
    }

    // ---- Deserts ----------------------------------------------------------------------------------------------------

    /// <summary>A desert where it's told, or none that counts.</summary>
    static void Oasis(Game game, string where)
    {
        if (where == "none") Put(game, "Forest");
        else Put(game, "Desert", where.StartsWith("their") ? P1 : P0, where.EndsWith("graveyard") ? Zone.Graveyard : Zone.Battlefield);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).ToArray()) game.Emit(new Tapped(land.Id));
    }

    [Theory]
    [InlineData("battlefield", 16)]
    [InlineData("graveyard", 16)]
    [InlineData("their battlefield", 20)]
    [InlineData("their graveyard", 20)]
    [InlineData("none", 20)]
    public void Gilded_Cerodon_keeps_a_creature_from_blocking_with_a_desert(string where, int life)
    {
        var game = Start(new Do("Foe"));
        Oasis(game, where);
        var foe = Foe(game);
        var it = Play(game, "Gilded Cerodon", "{4}{R}");
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("battlefield", 0)]
    [InlineData("graveyard", 0)]
    [InlineData("none", 1)]
    [InlineData("sacrificed", 0)]
    public void Wretched_Camel_has_a_player_discard_as_it_dies(string where, int hand)
    {
        var game = Start(new Do("P1"));
        Oasis(game, where == "sacrificed" ? "battlefield" : where);
        Hold(game, P1);
        Hold(game);
        var it = Play(game, "Wretched Camel", "{1}{B}");
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (where == "sacrificed") game.MoveToZone(game.State.Battlefield.Single(x => x.Card.Name == "Desert").Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal($"1:{hand}", Hands(game));
    }

    [Theory]
    [InlineData("battlefield", 23)]
    [InlineData("graveyard", 23)]
    [InlineData("none", 20)]
    public void Deserts_Hold_stops_a_creature_and_gains_life_with_a_desert(string where, int life)
    {
        var game = Start(new Do("Prodigal Sorcerer"));
        Oasis(game, where);
        var (foe, mine) = (Put(game, "Prodigal Sorcerer", P1), Mine(game));
        CastFor(game, "Desert's Hold", "{2}{W}");
        Assert.Equal((life, 0), (Life(game), Abilities(game, foe, P1).Count));
        Assert.Equal("", Blockers(game, [mine], (foe, mine)));
        Turn(game, P1);
        Assert.Equal("", Attackers(game, foe));
    }

    [Theory]
    [InlineData("battlefield", true, 3)]
    [InlineData("graveyard", true, 3)]
    [InlineData("graveyard", false, 0)]
    [InlineData("none", true, 0)]
    public void Sand_Strangler_may_deal_three_with_a_desert(string where, bool yes, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        Oasis(game, where);
        var foe = Foe(game, 2, 9);
        Play(game, "Sand Strangler", "{3}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("battlefield", true)]
    [InlineData("graveyard", true)]
    [InlineData("none", false)]
    public void Unquenchable_Thirst_taps_with_a_desert_and_keeps_tapped(string where, bool taps)
    {
        var game = Start(new Do("Foe"));
        Oasis(game, where);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        CastFor(game, "Unquenchable Thirst", "{1}{U}");
        Assert.Equal(taps, Tapped(game, foe));
        game.Emit(new Tapped(foe));
        game.Emit(new Tapped(other));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
    }

    // ---- What happened this turn, and what there is on the battlefield ------------------------------------------------

    [Theory]
    [InlineData("", 0, 0)]
    [InlineData("entered", 0, 1)]
    [InlineData("entered", 1, 1)]
    [InlineData("attacked", 0, 1)]
    [InlineData("attacked and died", 0, 1)]
    [InlineData("a bear attacked", 0, 0)]
    [InlineData("theirs entered", 0, 0)]
    public void Avengers_Assemble_draws_if_a_hero_attacked_or_came(string how, int whose, int cards)
    {
        var game = Start();
        var hero = Mine(game, type: "Hero");
        var bear = Mine(game);
        Turn(game, P1);
        CastFor(game, "Avengers Assemble!", "{4}{W}");
        Assert.Equal(("4/4", "2/2"), (PT(game, hero), PT(game, bear)));
        Turn(game, new PlayerId(whose));
        if (how.EndsWith("entered")) Put(game, Creature("New", type: "Hero"), how == "entered" ? P0 : P1);
        if (how.Contains("attacked")) Fight(game, [how.StartsWith("a bear") ? bear : hero]);
        if (how.EndsWith("died")) Dies(game, hero);
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("mine", 2, 16)]
    [InlineData("theirs", 2, 16)]
    [InlineData("nobody", 0, 18)]
    public void Undercellar_Sweep_brings_attacking_soldiers_where_the_initiative_is(string whose, int soldiers, int life)
    {
        var game = Start(new Odd(new Do()));
        var bear = Mine(game);
        var it = CastFor(game, "Undercellar Sweep", "{4}{W}", settle: false);
        ResolveTop(game);
        if (whose == "nobody") Cast(game, "Stifle");
        Settle(game);
        Assert.Equal(whose == "nobody" ? null : P0, game.State.Initiative);
        Assert.Equal(whose == "nobody" ? 0 : 1, game.P0().DungeonRoom);
        if (whose == "theirs") game.Emit(new TookInitiative(P1));
        Combat(game, Step.BeginCombat, [bear]);
        Combat(game, Step.DeclareAttackers, [bear]);
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 White Creature Soldier", soldiers)), soldiers), (Made(game), Tokens(game).Count(x => x.Tapped && x.Attacking)));
        Combat(game, Step.DeclareBlockers, [bear]);
        Combat(game, Step.CombatDamage, [bear]);
        Assert.Equal((life, Zone.Battlefield), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Undercellar_Sweep_does_nothing_when_you_are_attacked()
    {
        var game = Start();
        Enter(game, "Undercellar Sweep");
        var foe = Foe(game);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((18, 0, 0), (Life(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(Zone.Battlefield, 0, 21)]
    [InlineData(Zone.Graveyard, 0, 21)]
    [InlineData(Zone.Graveyard, 1, 20)]
    [InlineData(Zone.Hand, 0, 20)]
    [InlineData(Zone.Exile, 0, 20)]
    public void Firemane_Angel_may_gain_life_from_the_battlefield_or_the_graveyard(Zone zone, int whose, int life)
    {
        var game = Start();
        var it = Play(game, "Firemane Angel", "{3}{R}{W}{W}");
        Assert.Equal("4/3 White Red Creature Angel FirstStrike Flying", Tell(game, it));
        if (zone != Zone.Battlefield) Move(game, it, zone);
        Begin(game, Step.Upkeep, new PlayerId(whose));
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Firemane_Angel_gains_nothing_if_it_changed_places_in_response()
    {
        var game = Start();
        var it = Put(game, "Firemane Angel");
        Wait(game, Step.Upkeep);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Firemane_Angel_returns_in_your_upkeep_only()
    {
        var game = Start();
        var it = Dead(game, "Firemane Angel");
        Assert.False(Offered(game, it, "{6}{R}{R}{W}{W}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{6}{R}{R}{W}{W}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{6}{R}{R}{W}{W}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(4, 0, true)]
    [InlineData(3, 0, false)]
    [InlineData(4, 1, false)]
    public void Planar_Collapse_destroys_all_creatures_once_there_are_four(int count, int whose, bool falls)
    {
        var game = Start();
        var it = Play(game, "Planar Collapse", "{1}{W}");
        var skeletons = Put(game, "Drudge Skeletons");
        ObjectId[] others = [Mine(game), .. Enumerable.Range(2, count - 2).Select(_ => Foe(game))];
        var rock = Rock(game);
        Use(game, skeletons, "regenerate");
        Begin(game, Step.Upkeep, new PlayerId(whose));
        var zone = falls ? Zone.Graveyard : Zone.Battlefield;
        Assert.Equal((zone, zone, Zone.Battlefield), (In(game, it), In(game, skeletons), In(game, rock)));
        Assert.All(others, x => Assert.Equal(zone, In(game, x)));
    }

    [Fact]
    public void Planar_Collapse_stays_if_a_creature_leaves_in_response()
    {
        var game = Start();
        var it = Put(game, "Planar Collapse");
        var creatures = Enumerable.Range(0, 4).Select(_ => Foe(game)).ToArray();
        Wait(game, Step.Upkeep);
        game.MoveToZone(creatures[0], Zone.Hand);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, it), In(game, creatures[1])));
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(6, false)]
    public void Impending_Disaster_destroys_all_lands_once_there_are_seven(int count, bool falls)
    {
        var game = Start();
        var it = Play(game, "Impending Disaster", "{1}{R}");
        ObjectId[] lands = [.. Lands(game, "Forest", 3), .. Lands(game, "Plains", count - 3, P1)];
        var bear = Mine(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.Upkeep);
        var zone = falls ? Zone.Graveyard : Zone.Battlefield;
        Assert.Equal((zone, Zone.Battlefield), (In(game, it), In(game, bear)));
        Assert.All(lands, x => Assert.Equal(zone, In(game, x)));
    }

    [Theory]
    [InlineData("alive", 20)]
    [InlineData("dead", 19)]
    [InlineData("theirs", 20)]
    public void Sarcomancy_hurts_when_there_is_no_zombie(string zombie, int life)
    {
        var game = Start();
        Play(game, "Sarcomancy", "{B}");
        Assert.Equal("2/2 Black Creature Zombie", Made(game));
        if (zombie != "alive") Dies(game, Tokens(game)[0].Id);
        if (zombie == "theirs") Foe(game, type: "Zombie");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Fact]
    public void Spirit_Mirror_makes_a_reflection_while_there_is_none_and_breaks_it()
    {
        var game = Start(new Do("Mine|Reflection"));
        var mine = Mine(game);
        var it = Play(game, "Spirit Mirror", "{2}{W}{W}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep);
        Assert.Equal("2/2 White Creature Reflection", Made(game));
        Pay(game, it);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, mine)));
        Assert.False(Offered(game, it));
        Put(game, Creature("Reflection", type: "Reflection"), P1);
        Begin(game, Step.Upkeep);
        Assert.Single(Tokens(game));
    }

    static CardDefinition Lesson => Thing("Lesson", "{1}", "Sorcery") with { Subtypes = ["Lesson"] };

    [Theory]
    [InlineData("mine", 1)]
    [InlineData("", 0)]
    [InlineData("theirs", 0)]
    [InlineData("gone", 0)]
    public void Dragonfly_Swarm_counts_noncreature_cards_and_draws_for_a_lesson(string lesson, int cards)
    {
        var game = Start();
        var it = Play(game, "Dragonfly Swarm", "{1}{U}{R}");
        foreach (var card in new[] { "Shock", "Sol Ring", "Forest", "Ornithopter" }) Dead(game, card);
        Dead(game, "Shock", P1);
        Assert.Equal(("2/3", true), (PT(game, it), Has(game, it, "Flying")));
        var there = lesson == "" ? it : Put(game, Lesson, lesson == "theirs" ? P1 : P0, Zone.Graveyard);
        Assert.Equal(lesson is "mine" or "gone" ? "3/3" : "2/3", PT(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (lesson == "gone") game.MoveToZone(there, Zone.Exile);
        Settle(game);
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("{R}", 0)]
    [InlineData("{1}{R}", 2)]
    public void Dragonfly_Swarm_wards_off_an_opponents_spell(string mana, int damage)
    {
        var game = Start(second: new Do("Dragonfly Swarm"));
        var it = Put(game, "Dragonfly Swarm");
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal((damage, Zone.Graveyard), (Damage(game, it), In(game, shock)));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Walltop_Sentries_gain_life_for_a_lesson(bool lesson, int life)
    {
        var game = Start();
        var it = Play(game, "Walltop Sentries", "{2}{G}");
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Deathtouch"));
        Put(game, lesson ? Lesson : Thing("Spell", "{1}", "Sorcery"), P0, Zone.Graveyard);
        Dies(game, it);
        Assert.Equal(life, Life(game));
    }

    // ---- Cast from the hand, or cast at all ---------------------------------------------------------------------------

    [Theory]
    [InlineData("hand", "RRR")]
    [InlineData("graveyard", "")]
    [InlineData("put", "")]
    public void Coal_Stoker_makes_red_mana_if_cast_from_the_hand(string how, string pool)
    {
        var game = Start();
        var it = Come(game, "Coal Stoker", "{3}{R}", how);
        Assert.Equal((pool, "3/3"), (InPool(game), PT(game, it)));
    }

    [Theory]
    [InlineData("hand", Zone.Hand)]
    [InlineData("graveyard", Zone.Battlefield)]
    [InlineData("put", Zone.Battlefield)]
    public void Cyclone_Summoner_returns_all_but_giants_wizards_and_lands(string how, Zone zone)
    {
        var game = Start();
        ObjectId[] kept = [Mine(game, type: "Giant"), Foe(game, type: "Wizard"), .. Lands(game, "Plains", 1, P1)];
        ObjectId[] blown = [Mine(game), Foe(game), Rock(game, owner: P1), Rock(game, type: "Enchantment")];
        var it = Come(game, "Cyclone Summoner", "{5}{U}{U}", how);
        Assert.All(kept, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.All(blown, x => Assert.Equal(zone, In(game, x)));
        Assert.Equal((Zone.Battlefield, zone == Zone.Hand ? "2:2" : "0:0"), (In(game, it), Hands(game)));
    }

    [Theory]
    [InlineData("hand", 3)]
    [InlineData("graveyard", 0)]
    [InlineData("put", 0)]
    public void Feasting_Troll_King_brings_food_if_cast_from_the_hand(string how, int food)
    {
        var game = Start();
        var it = Come(game, "Feasting Troll King", "{2}{G}{G}{G}{G}", how);
        Assert.Equal((string.Join(", ", Enumerable.Repeat("Colorless Artifact Food", food)), true, true), (Made(game), Has(game, it, "Vigilance"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Feasting_Troll_King_returns_for_three_foods_on_your_turn()
    {
        var game = Start();
        var it = Play(game, "Feasting Troll King", "{2}{G}{G}{G}{G}");
        Assert.False(Offered(game, it, text: "return"));
        Dies(game, it);
        Next(game, P1);
        Assert.False(Offered(game, it, text: "return"));
        Next(game, P0);
        Pay(game, it, text: "return");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Tokens(game).Count));
        Dies(game, it);
        Assert.False(Offered(game, it, text: "return"));
    }

    [Theory]
    [InlineData("hand", Zone.Graveyard)]
    [InlineData("graveyard", Zone.Battlefield)]
    [InlineData("put", Zone.Battlefield)]
    public void Wakening_Suns_Avatar_destroys_all_but_dinosaurs(string how, Zone zone)
    {
        var game = Start();
        var (mine, foe, dino) = (Mine(game), Foe(game), Foe(game, type: "Dinosaur"));
        var it = Come(game, "Wakening Sun's Avatar", "{5}{W}{W}{W}", how);
        Assert.Equal((zone, zone, Zone.Battlefield, Zone.Battlefield), (In(game, mine), In(game, foe), In(game, dino), In(game, it)));
    }

    [Theory]
    [InlineData("hand", 0)]
    [InlineData("graveyard", 2)]
    [InlineData("put", 2)]
    public void Hypnox_holds_an_opponents_hand_while_it_stays(string how, int left)
    {
        var game = Start();
        Hold(game, P1, 2);
        Hold(game);
        var it = Come(game, "Hypnox", "{8}{B}{B}{B}", how);
        Assert.Equal(($"1:{left}", 2 - left, true), (Hands(game), game.P1().Exile.Count, Has(game, it, "Flying")));
        Move(game, it, Zone.Library);
        Assert.Equal(("1:2", 0), (Hands(game), game.P1().Exile.Count));
    }

    [Fact]
    public void Hypnox_gone_in_response_keeps_the_hand_in_exile()
    {
        var game = Start();
        Hold(game, P1, 2);
        var it = CastFor(game, "Hypnox", "{8}{B}{B}{B}", settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((0, 2), (Hand(game, P1), game.P1().Exile.Count));
    }

    [Theory]
    [InlineData("hand", Zone.Exile)]
    [InlineData("graveyard", Zone.Battlefield)]
    [InlineData("put", Zone.Battlefield)]
    public void Furnace_Dragon_exiles_all_artifacts_and_is_cheaper_for_yours(string how, Zone zone)
    {
        var game = Start();
        ObjectId[] rocks = [Rock(game), Rock(game), Rock(game, owner: P1)];
        var bear = Mine(game);
        Assert.False(Open(game, Put(game, "Furnace Dragon", P0, Zone.Hand), "{3}{R}{R}{R}", -1));
        var it = Come(game, "Furnace Dragon", "{4}{R}{R}{R}", how);
        Assert.All(rocks, x => Assert.Equal(zone, In(game, x)));
        Assert.Equal((Zone.Battlefield, "5/5", true), (In(game, bear), PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("hand", Zone.Exile)]
    [InlineData("put", Zone.Battlefield)]
    public void Angel_of_the_Dire_Hour_exiles_all_attackers(string how, Zone zone)
    {
        var game = Start();
        var (one, two, home) = (Foe(game), Foe(game), Foe(game));
        Turn(game, P1);
        Assert.Equal("Foe,Foe", Attackers(game, one, two));
        var it = Come(game, "Angel of the Dire Hour", "{5}{W}{W}", how);
        Assert.Equal((zone, zone, Zone.Battlefield, true), (In(game, one), In(game, two), In(game, home), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("hand", 17)]
    [InlineData("graveyard", 20)]
    [InlineData("put", 20)]
    public void Soulhunter_Rakshasa_burns_for_each_swamp(string how, int life)
    {
        var game = Start();
        foreach (var land in (ObjectId[])[.. Lands(game, "Swamp", 3), .. Lands(game, "Swamp", 1, P1), .. Lands(game, "Forest", 1)]) game.Emit(new Tapped(land));
        var it = Come(game, "Soulhunter Rakshasa", "{3}{B}{B}", how);
        Assert.Equal($"20:{life}", Lives(game));
        var foe = Foe(game);
        Turn(game, P1);
        Assert.Equal("", Blockers(game, [foe], (it, foe)));
    }

    [Theory]
    [InlineData("hand", true, Zone.Battlefield)]
    [InlineData("hand", false, Zone.Library)]
    [InlineData("graveyard", true, Zone.Library)]
    [InlineData("put", true, Zone.Library)]
    public void Iname_as_One_may_fetch_a_spirit_permanent(string how, bool yes, Zone zone)
    {
        var game = Start(new Do("Bear|Chant|Ghost", yes: yes));
        var ghost = Put(game, Creature("Ghost", type: "Spirit"), P0, Zone.Library);
        Put(game, Creature("Bear"), P0, Zone.Library);
        Put(game, Thing("Chant", "{1}", "Sorcery") with { Subtypes = ["Spirit"] }, P0, Zone.Library);
        var it = Come(game, "Iname as One", "{8}{B}{B}{G}{G}", how);
        Assert.Equal((zone, "8/8", 0), (In(game, ghost), PT(game, it), On(game, "Bear")));
    }

    [Theory]
    [InlineData("ghost", true, Zone.Exile, Zone.Battlefield)]
    [InlineData("ghost", false, Zone.Graveyard, Zone.Graveyard)]
    [InlineData("itself", true, Zone.Exile, Zone.Graveyard)]
    public void Iname_as_One_may_be_exiled_for_a_spirit_as_it_dies(string target, bool yes, Zone it, Zone other)
    {
        var game = Start(new Do(target == "ghost" ? "Bear|Ghost" : "Iname as One", yes: yes));
        var ghost = Put(game, Creature("Ghost", type: "Spirit"), P0, Zone.Graveyard);
        Put(game, Creature("Bear"), P0, Zone.Graveyard);
        var iname = Put(game, "Iname as One");
        Dies(game, iname);
        Assert.Equal((it, other), (In(game, iname), In(game, ghost)));
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("graveyard", false)]
    [InlineData("put", false)]
    public void Reiver_Demon_destroys_nonartifact_nonblack_creatures_for_good(string how, bool falls)
    {
        var game = Start();
        ObjectId[] kept = [Foe(game, cost: "{B}"), Put(game, Thing("Myr", "{2}", "Artifact", "Creature"), P1)];
        var (mine, boa) = (Mine(game), Put(game, "River Boa"));
        Use(game, boa, "regenerate");
        var it = Come(game, "Reiver Demon", "{4}{B}{B}{B}{B}", how);
        Assert.All(kept, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        var zone = falls ? Zone.Graveyard : Zone.Battlefield;
        Assert.Equal((zone, zone, true), (In(game, mine), In(game, boa), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("hand", "Bird", "1/1 White Creature Bird Flying, 1/1 White Creature Bird Flying, 4/4 Green Creature Beast")]
    [InlineData("hand", "Beast", "1/1 White Creature Bird Flying, 4/4 Green Creature Beast, 4/4 Green Creature Beast")]
    [InlineData("graveyard", "Bird", "4/4 Green Creature Beast")]
    [InlineData("put", "Bird", "4/4 Green Creature Beast")]
    public void Scion_of_Vitu_Ghazi_brings_a_bird_and_populates(string how, string copied, string made)
    {
        var game = Start(new Do(copied));
        Put(game, Creature("Beast", 4, 4, "Beast", "{G}") with { IsToken = true }, P0);
        Come(game, "Scion of Vitu-Ghazi", "{3}{W}{W}", how);
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData("hand", Zone.Graveyard, true)]
    [InlineData("graveyard", Zone.Battlefield, false)]
    [InlineData("put", Zone.Battlefield, false)]
    public void Dread_Cacodemon_destroys_theirs_and_taps_yours(string how, Zone zone, bool tapped)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 9, 9));
        var it = Come(game, "Dread Cacodemon", "{7}{B}{B}{B}", how);
        Assert.Equal((zone, Zone.Battlefield, tapped, false), (In(game, foe), In(game, mine), Tapped(game, mine), Tapped(game, it)));
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("graveyard", false)]
    [InlineData("put", false)]
    public void Breaching_Leviathan_taps_nonblue_creatures_through_their_next_untap_step(string how, bool taps)
    {
        var game = Start();
        ObjectId[] others = [Mine(game), Foe(game)];
        var blue = Foe(game, cost: "{U}");
        var it = Come(game, "Breaching Leviathan", "{7}{U}{U}", how);
        string All() => string.Concat(others.Select(x => Tapped(game, x) ? 'T' : 'F'));
        Assert.Equal((taps ? "TT" : "FF", false, false), (All(), Tapped(game, blue), Tapped(game, it)));
        if (!taps) return;
        Turn(game, P1, Step.Untap);
        Assert.Equal("TT", All());
        Turn(game, P0, Step.Untap);
        Assert.Equal("TT", All());
        Turn(game, P1, Step.Untap);
        Assert.Equal("TF", All());
        Turn(game, P0, Step.Untap);
        Assert.Equal("FF", All());
    }

    [Theory]
    [InlineData("hand", "WUBRG")]
    [InlineData("graveyard", "WUBRG")]
    [InlineData("put", "")]
    public void Iridescent_Tiger_makes_mana_of_each_color_if_cast(string how, string pool)
    {
        var game = Start();
        Come(game, "Iridescent Tiger", "{4}{R}", how);
        Assert.Equal(pool, InPool(game));
    }

    [Theory]
    [InlineData("hand", 2)]
    [InlineData("graveyard", 2)]
    [InlineData("put", 0)]
    public void Sigardian_Savior_returns_two_small_creatures_if_cast(string how, int back)
    {
        var game = Start(new Do("Big|Small"));
        Put(game, Creature("Big", cost: "{2}{G}"), P0, Zone.Graveyard);
        for (var i = 0; i < 3; i++) Put(game, Creature("Small"), P0, Zone.Graveyard);
        var it = Come(game, "Sigardian Savior", "{3}{W}{W}", how);
        Assert.Equal((back, 0, true), (On(game, "Small"), On(game, "Big"), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("hand", Zone.Hand)]
    [InlineData("graveyard", Zone.Hand)]
    [InlineData("put", Zone.Battlefield)]
    public void Sunderflock_is_cheaper_for_your_greatest_elemental_and_returns_the_others(string how, Zone zone)
    {
        var game = Start();
        ObjectId[] kept = [Mine(game, type: "Elemental", cost: "{2}{R}"), Mine(game, type: "Elemental", cost: "{4}{R}"), Foe(game, type: "Elemental", cost: "{6}{R}")];
        ObjectId[] blown = [Mine(game), Foe(game)];
        Assert.False(Open(game, Put(game, "Sunderflock", P0, Zone.Hand), "{1}{U}{U}", -1));
        var it = Come(game, "Sunderflock", "{2}{U}{U}", how);
        Assert.All(kept, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.All(blown, x => Assert.Equal(zone, In(game, x)));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData("hand", Zone.Hand)]
    [InlineData("graveyard", Zone.Hand)]
    [InlineData("emerge", Zone.Hand)]
    [InlineData("put", Zone.Battlefield)]
    public void Cresting_Mosasaurus_returns_all_but_dinosaurs_if_cast(string how, Zone zone)
    {
        var game = Start(new Do("Fodder"));
        var (dino, foe, fodder) = (Mine(game, type: "Dinosaur"), Foe(game), Mine(game, name: "Fodder"));
        if (how == "emerge")
        {
            Assert.False(Open(game, Put(game, "Cresting Mosasaurus", P0, Zone.Hand), "{3}{U}", EmergeWay));
            CastFor(game, "Cresting Mosasaurus", "{4}{U}", EmergeWay);
        }
        else Come(game, "Cresting Mosasaurus", "{6}{U}{U}", how);
        Assert.Equal((Zone.Battlefield, zone, how == "emerge" ? Zone.Graveyard : zone, 1), (In(game, dino), In(game, foe), In(game, fodder), On(game, "Cresting Mosasaurus")));
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("put", false)]
    public void Annie_Flash_returns_a_cheap_permanent_card_tapped_if_cast(string how, bool returns)
    {
        var game = Start(new Do("Big|Shock|Small"));
        Put(game, Creature("Big", cost: "{3}{G}"), P0, Zone.Graveyard);
        Dead(game, "Shock");
        var small = Put(game, Creature("Small", cost: "{2}{G}"), P0, Zone.Graveyard);
        Turn(game, P1);
        Come(game, "Annie Flash, the Veteran", "{3}{R}{G}{W}", how);
        Assert.Equal((returns ? Zone.Battlefield : Zone.Graveyard, returns, 0), (In(game, small), Tapped(game, small), On(game, "Big")));
    }

    [Fact]
    public void Annie_Flash_tapped_lets_you_play_two_cards_this_turn()
    {
        var game = Start();
        var it = Put(game, "Annie Flash, the Veteran");
        var (third, land, shock) = (Top(game, "Opt"), Top(game, "Mountain"), Top(game, "Shock"));
        Fight(game, [it]);
        Assert.Equal("Library,Exile,Exile", Zones(game, third, land, shock));
        Begin(game, Step.Main2);
        Assert.True(CanCast(game, land) && CanCast(game, shock));
        CastFor(game, shock, "{R}");
        Turn(game, P0, Step.Main1);
        Assert.False(CanCast(game, land));
    }

    [Theory]
    [InlineData("hand", 2)]
    [InlineData("graveyard", 2)]
    [InlineData("prototype", 2)]
    [InlineData("put", 0)]
    public void Skitterbeam_Battalion_is_copied_twice_as_it_was_cast(string how, int count)
    {
        var game = Start();
        var it = how == "prototype" ? CastFor(game, "Skitterbeam Battalion", "{3}{R}{R}", PrototypeWay) : Come(game, "Skitterbeam Battalion", "{9}", how);
        var looks = how == "prototype" ? "2/2 Red Artifact Creature Construct" : "4/4 Colorless Artifact Creature Construct";
        Assert.Equal(looks, Looks(game, it));
        Assert.Equal(count, Tokens(game).Count(x => Looks(game, x.Id) == looks && Has(game, x.Id, "Trample") && Has(game, x.Id, "Haste") && x.ManaValue == (how == "prototype" ? 5 : 9)));
        Assert.Equal(count, Tokens(game).Count);
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("graveyard", true)]
    [InlineData("put", false)]
    public void Territory_Forge_takes_the_abilities_of_an_artifact(string how, bool taken)
    {
        var game = Start(new Do("Bear|Rod of Ruin"));
        var bear = Foe(game, name: "Bear");
        var rod = Put(game, "Rod of Ruin", P1);
        var it = Come(game, "Territory Forge", "{4}{R}", how);
        Assert.Equal(taken ? Zone.Exile : Zone.Battlefield, In(game, rod));
        if (taken)
        {
            Pay(game, it, "{3}{T}");
            Assert.Equal(1, Damage(game, bear) + (In(game, bear) == Zone.Graveyard ? 1 : 0));
        }
        else Assert.False(Offered(game, it, "{3}"));
    }

    [Theory]
    [InlineData("Forest", "G")]
    [InlineData("Bloodfell Caves", "BR")]
    public void Territory_Forge_taps_for_the_mana_of_a_land(string land, string mana)
    {
        var game = Start(new Do(land));
        Put(game, land, P1);
        var it = CastFor(game, "Territory Forge", "{4}{R}");
        Assert.Equal(mana, TapsFor(game, it));
    }

    [Theory]
    [InlineData("hand", true, Zone.Hand)]
    [InlineData("graveyard", true, Zone.Hand)]
    [InlineData("hand", false, Zone.Outside)]
    [InlineData("put", true, Zone.Outside)]
    public void North_Wind_Avatar_may_fetch_a_card_from_outside_the_game(string how, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var card = new ObjectId(GameState.OutsideIds);
        game.Emit(new ObjectCreated(new GameObject(card, Named("Shock"), P0, P0, Zone.Outside)));
        var it = Come(game, "North Wind Avatar", "{2}{U}{U}{R}", how);
        Assert.Equal((zone, zone == Zone.Hand ? 1 : 0, true), (In(game, card), Hand(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("hand", 14)]
    [InlineData("put", 18)]
    public void Crackling_Spellslinger_gives_the_next_instant_storm(string how, int life)
    {
        var game = Start(new Do("P1"));
        Come(game, "Crackling Spellslinger", "{3}{R}{R}", how);
        Cast(game, Bear);
        Cast(game, "Shock");
        Assert.Equal(life, Life(game, P1));
        Cast(game, "Shock");
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void Crackling_Spellslinger_comes_in_an_opponents_turn()
    {
        var game = Start();
        var (it, bear) = (Put(game, "Crackling Spellslinger", P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand));
        Turn(game, P1);
        Assert.False(Open(game, bear, "{3}{R}{R}{G}", -1));
        Assert.True(Open(game, it, "{3}{R}{R}", -1));
    }

    [Theory]
    [InlineData("hand", "{2}{R}{G}{W}", true, 1, 0)]
    [InlineData("hand", "{1}{R}{G}{W}", true, 0, 0)]
    [InlineData("hand", "{3}{R}{G}{W}", true, 0, 1)]
    [InlineData("hand", "{2}{R}{G}{W}", false, 0, 0)]
    [InlineData("graveyard", "{2}{R}{G}{W}", true, 1, 0)]
    [InlineData("put", "", true, 0, 0)]
    public void Rocco_may_fetch_a_creature_of_mana_value_x(string how, string mana, bool yes, int two, int three)
    {
        var game = Start(new Do("Relic|Three|Two", yes: yes));
        foreach (var card in new[] { Creature("Two"), Creature("Three", cost: "{2}{G}"), Thing("Relic", "{1}", "Artifact") }) Put(game, card, P0, Zone.Library);
        Come(game, "Rocco, Cabaretti Caterer", mana, how);
        Assert.Equal((two, three, 0), (On(game, "Two"), On(game, "Three"), On(game, "Relic")));
    }

    [Theory]
    [InlineData("hand", true, "4/3 Colorless Artifact Creature Wizard", "2:20", Zone.Exile)]
    [InlineData("hand", false, "4/3 Colorless Artifact Creature Wizard", "0:20", Zone.Exile)]
    [InlineData("prototype", true, "2/1 Blue Artifact Creature Wizard", "0:18", Zone.Graveyard)]
    [InlineData("put", true, "4/3 Colorless Artifact Creature Wizard", "0:20", Zone.Graveyard)]
    public void Arcane_Proxy_casts_a_copy_of_a_spell_up_to_its_power(string how, bool yes, string looks, string sum, Zone zone)
    {
        var game = Start(new Do("Test Dead|Divination|Shock|P1", yes: yes));
        Dead(game, "Test Dead");
        var (divination, shock) = (Dead(game, "Divination"), Dead(game, "Shock"));
        var it = how == "prototype" ? CastFor(game, "Arcane Proxy", "{1}{U}{U}", PrototypeWay) : Come(game, "Arcane Proxy", "{7}", how);
        Assert.Equal((looks, sum, zone, how == "prototype" ? Zone.Exile : Zone.Graveyard), (Looks(game, it), $"{Hand(game)}:{Life(game, P1)}", In(game, divination), In(game, shock)));
    }

    [Theory]
    [InlineData("hand", false)]
    [InlineData("graveyard", false)]
    [InlineData("put", true)]
    public void Zacama_untaps_your_lands_if_cast(string how, bool tapped)
    {
        var game = Start();
        ObjectId[] lands = [.. Lands(game, "Forest", 2), .. Lands(game, "Forest", 1, P1), Rock(game)];
        foreach (var land in lands) game.Emit(new Tapped(land));
        var it = Come(game, "Zacama, Primal Calamity", "{6}{R}{G}{W}", how);
        Assert.Equal((tapped, tapped, true, true), (Tapped(game, lands[0]), Tapped(game, lands[1]), Tapped(game, lands[2]), Tapped(game, lands[3])));
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Vigilance") && Has(game, it, "Trample"));
    }

    [Fact]
    public void Zacama_burns_breaks_and_heals()
    {
        var game = Start(new Do("Foe|Relic"));
        var (foe, relic) = (Foe(game, 2, 9), Rock(game, "Relic", P1, "Enchantment"));
        var it = Put(game, "Zacama, Primal Calamity");
        Pay(game, it, "{2}{R}");
        Pay(game, it, "{2}{G}");
        Pay(game, it, "{2}{W}");
        Assert.Equal((3, Zone.Graveyard, "23:20"), (Damage(game, foe), In(game, relic), Lives(game)));
    }

    [Theory]
    [InlineData("hand", false)]
    [InlineData("graveyard", true)]
    [InlineData("mayhem", true)]
    public void Rocket_Powered_Goblin_Glider_attaches_itself_from_the_graveyard(string how, bool worn)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, _) = (Mine(game), Foe(game));
        ObjectId it;
        if (how == "mayhem")
        {
            it = Put(game, "Rocket-Powered Goblin Glider", P0, Zone.Graveyard);
            Assert.False(Open(game, it, "{2}", MayhemWay));
            it = Put(game, "Rocket-Powered Goblin Glider", P0, Zone.Hand);
            game.Discard(P0, it);
            Settle(game);
            Assert.False(Open(game, it, "{1}", MayhemWay));
            CastFor(game, it, "{2}", MayhemWay);
        }
        else it = Come(game, "Rocket-Powered Goblin Glider", "{3}", how);
        Assert.Equal((worn ? "4/2" : "2/2", worn, worn), (PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Haste")));
        if (worn) return;
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("4/2", true, true), (PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Haste")));
    }

    [Theory]
    [InlineData("hand", Zone.Battlefield)]
    [InlineData("graveyard", Zone.Battlefield)]
    [InlineData("put", Zone.Graveyard)]
    public void Anti_Venom_returns_a_creature_if_cast(string how, Zone zone)
    {
        var game = Start(new Do("Shock|Test Dead"));
        var (dead, _, theirs) = (Dead(game, "Test Dead"), Dead(game, "Shock"), Dead(game, "Test Dead", P1));
        Come(game, "Anti-Venom, Horrifying Healer", "{W}{W}{W}{W}{W}", how);
        Assert.Equal((zone, Zone.Graveyard), (In(game, dead), In(game, theirs)));
    }

    [Fact]
    public void Anti_Venom_grows_by_the_damage_it_would_be_dealt()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Anti-Venom, Horrifying Healer"), Foe(game, 7, 5));
        Hit(game, foe, it, 3);
        Assert.Equal((0, "8/8"), (Damage(game, it), PT(game, it)));
        Fight(game, [it], (foe, it));
        Assert.Equal((0, "15/15", Zone.Graveyard), (Damage(game, it), PT(game, it), In(game, foe)));
    }

    // ---- Kicked -----------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{3}{R}", 0, Zone.Graveyard)]
    [InlineData("{3}{R}{R}", 0, Zone.Battlefield)]
    [InlineData("{3}{R}", 1, Zone.Graveyard)]
    public void Skizzik_is_sacrificed_at_the_end_unless_kicked(string mana, int whose, Zone zone)
    {
        var game = Start();
        var it = CastFor(game, "Skizzik", mana);
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Alchemists_Talent_doubles_treasures_and_then_burns_for_what_they_buy()
    {
        var game = Start();
        var it = Play(game, "Alchemist's Talent", "{3}{R}");
        Assert.Equal(("Colorless Artifact Treasure, Colorless Artifact Treasure", 2), (Made(game), Tokens(game).Count(x => x.Tapped)));
        var treasures = Tokens(game).Select(x => x.Id).ToArray();
        Assert.False(Offered(game, it, "{4}{R}", "level 3"));
        var bear = Put(game, Bear, P0, Zone.Hand);
        game.Emit(new Untapped(treasures[0]));
        Assert.False(Open(game, bear, "", -1));
        game.Emit(new Tapped(treasures[0]));
        Pay(game, it, "{1}{R}", "level 2");
        game.Emit(new Untapped(treasures[0]));
        CastFor(game, bear, "");
        Assert.Equal((Zone.Battlefield, 1, 20), (In(game, bear), Tokens(game).Count, Life(game, P1)));
        Pay(game, it, "{4}{R}", "level 3");
        game.Emit(new Untapped(treasures[1]));
        CastFor(game, Put(game, Creature("Second", cost: "{3}{G}"), P0, Zone.Hand), "{2}");
        Assert.Equal((0, "20:16"), (Tokens(game).Count, Lives(game)));
        Cast(game, Bear);
        Assert.Equal("20:16", Lives(game));
    }

    [Theory]
    [InlineData("{1}{B}", 20, 20, "20:20", "gone")]
    [InlineData("{5}{B}{B}", 20, 15, "10:7", "10/10")]
    [InlineData("{1}{B}", 6, 5, "6:5", "14/14")]
    public void Scourge_of_the_Skyclaves_kicked_halves_life_and_is_as_big_as_that_is_low(string mana, int mine, int theirs, string lives, string size)
    {
        var game = Start();
        game.ChangeLife(P0, mine - 20, "test");
        game.ChangeLife(P1, theirs - 20, "test");
        var it = CastFor(game, "Scourge of the Skyclaves", mana);
        Assert.Equal((lives, size), (Lives(game), In(game, it) == Zone.Battlefield ? PT(game, it) : "gone"));
    }

    [Fact]
    public void Hallar_grows_and_burns_for_your_kicked_spells_only()
    {
        var game = Start();
        var it = Play(game, "Hallar, the Firefletcher", "{1}{R}{G}");
        CastFor(game, "Skizzik", "{3}{R}");
        Assert.Equal((0, 20, true), (Counters(game, it), Life(game, P1), Has(game, it, "Trample")));
        CastFor(game, "Skizzik", "{3}{R}{R}");
        CastFor(game, "Skizzik", "{3}{R}{R}");
        Assert.Equal((2, "20:17"), (Counters(game, it), Lives(game)));
    }

    [Fact]
    public void Hallar_gone_burns_for_the_counters_it_had()
    {
        var game = Start();
        var it = Put(game, "Hallar, the Firefletcher");
        Count(game, it, "+1/+1", 2);
        CastFor(game, "Skizzik", "{3}{R}{R}", settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((18, 0), (Life(game, P1), Counters(game, it)));
    }

    [Theory]
    [InlineData("{2}{B}", Zone.Battlefield, Zone.Battlefield)]
    [InlineData("{4}{B}{U}", Zone.Hand, Zone.Battlefield)]
    [InlineData("{4}{B}{R}", Zone.Battlefield, Zone.Graveyard)]
    [InlineData("{6}{B}{U}{R}", Zone.Hand, Zone.Graveyard)]
    public void Nightscape_Battlemage_does_what_its_kickers_say(string mana, Zone creatures, Zone lands)
    {
        var game = Start(new Do("Black|One|Two|Plains"));
        var (black, one, two, land) = (Foe(game, name: "Black", cost: "{B}"), Foe(game, name: "One"), Mine(game, name: "Two"), Put(game, "Plains", P1));
        CastFor(game, "Nightscape Battlemage", mana);
        Assert.Equal((Zone.Battlefield, creatures, creatures, lands), (In(game, black), In(game, one), In(game, two), In(game, land)));
    }

    [Theory]
    [InlineData("{1}{R}", Zone.Battlefield)]
    [InlineData("{3}{R}{U}", Zone.Hand)]
    public void Ghitu_Amplifier_kicked_returns_an_opponents_creature(string mana, Zone zone)
    {
        var game = Start(new Do("Mine|Foe|P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = CastFor(game, "Ghitu Amplifier", mana);
        Assert.Equal((Zone.Battlefield, zone), (In(game, mine), In(game, foe)));
        Cast(game, Bear);
        Assert.Equal("1/2", PT(game, it));
        Cast(game, "Divination");
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Theory]
    [InlineData("{2}{U}", true, Zone.Battlefield)]
    [InlineData("{4}{U}{U}", true, Zone.Hand)]
    [InlineData("{4}{U}{U}", false, Zone.Hand)]
    public void Cunning_Geysermage_kicked_returns_another_creature(string mana, bool there, Zone zone)
    {
        var game = Start(new Do("Cunning Geysermage|Foe"));
        var foe = Put(game, Creature("Foe"), P1, there ? Zone.Battlefield : Zone.Hand);
        var it = CastFor(game, "Cunning Geysermage", mana);
        Assert.Equal((Zone.Battlefield, zone), (In(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("{2}{B}", Zone.Battlefield)]
    [InlineData("{3}{B}{U}", Zone.Hand)]
    public void Urborg_Emissary_kicked_returns_any_permanent(string mana, Zone zone)
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = CastFor(game, "Urborg Emissary", mana);
        Assert.Equal((zone, "3/1"), (In(game, land), PT(game, it)));
    }

    [Theory]
    [InlineData("Sun-Blessed Healer", "{1}{W}", "{2}{W}{W}", "Forest|Three|Shock|Two", "Two", Zone.Battlefield)]
    [InlineData("Excavation Elephant", "{4}{W}", "{5}{W}{W}", "Forest|Three|Shock|Two|Relic", "Relic", Zone.Hand)]
    [InlineData("Nullpriest of Oblivion", "{1}{B}", "{4}{B}{B}", "Forest|Shock|Relic|Three", "Three", Zone.Battlefield)]
    [InlineData("Ghitu Chronicler", "{1}{R}", "{4}{R}{R}", "Forest|Three|Two|Relic|Shock", "Shock", Zone.Hand)]
    public void Kicked_these_return_a_card_of_their_kind(string card, string plain, string kicked, string wants, string returned, Zone to)
    {
        foreach (var mana in new[] { plain, kicked })
        {
            var game = Start(new Do(wants));
            var there = new[] { Named("Forest"), Named("Shock"), Creature("Two"), Creature("Three", cost: "{2}{G}"), Thing("Relic", "{4}", "Artifact") }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToArray();
            CastFor(game, card, mana);
            Assert.Equal(mana == plain ? "" : $"{returned} {to}", string.Join(",", there.Where(x => In(game, x) != Zone.Graveyard).Select(x => $"{game.State.Object(x).Card.Name} {In(game, x)}")));
        }
    }

    [Fact]
    public void Sun_Blessed_Healer_and_Nullpriest_of_Oblivion_have_their_keywords()
    {
        var game = Start();
        var (healer, priest) = (Enter(game, "Sun-Blessed Healer"), Enter(game, "Nullpriest of Oblivion"));
        Assert.Equal((true, true, true), (Has(game, healer, "Lifelink"), Has(game, priest, "Lifelink"), Has(game, priest, "Menace")));
    }

    [Theory]
    [InlineData("{6}{U}{U}", Zone.Battlefield)]
    [InlineData("{7}{U}{U}{U}", Zone.Hand)]
    public void Slinn_Voda_kicked_returns_all_but_the_creatures_of_the_deep(string mana, Zone zone)
    {
        var game = Start();
        var kept = new[] { "Merfolk", "Kraken", "Leviathan", "Octopus", "Serpent" }.Select((x, i) => i % 2 == 0 ? Mine(game, type: x) : Foe(game, type: x)).ToArray();
        ObjectId[] others = [Mine(game), Foe(game)];
        var rock = Rock(game);
        var it = CastFor(game, "Slinn Voda, the Rising Deep", mana);
        Assert.All(kept.Append(rock).Append(it), x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.All(others, x => Assert.Equal(zone, In(game, x)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Marut_gives_back_the_treasures_spent_on_it(int treasures)
    {
        var game = Start();
        var maker = Put(game, "Treasure Vault");
        if (treasures > 0)
        {
            Pool(game, "{4}");
            game.Take(Abilities(game, maker).Single(), P0);
            Settle(game);
        }
        var before = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal(treasures, before.Length);
        if (treasures == 0) game.Emit(new Tapped(maker));
        var it = CastFor(game, "Marut", $"{{{8 - treasures}}}");
        Assert.Equal((string.Join(", ", Enumerable.Repeat("Colorless Artifact Treasure", treasures)), true, "7/7"), (Made(game), Has(game, it, "Trample"), PT(game, it)));
        Assert.DoesNotContain(Tokens(game), x => before.Contains(x.Id));
    }

    [Theory]
    [InlineData("{3}", 0)]
    [InlineData("{6}", 2)]
    public void Skyclave_Relic_kicked_brings_two_tapped_copies(string mana, int copies)
    {
        var game = Start();
        var it = CastFor(game, "Skyclave Relic", mana);
        Assert.Equal((copies, copies, false), (On(game, "Skyclave Relic") - 1, Tokens(game).Count(x => x.Tapped && Has(game, x.Id, "Indestructible")), Tapped(game, it)));
        Assert.Equal(("BGRUW", true), (TapsFor(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("Verix Bladewing", "{2}{R}{R}", "{5}{R}{R}", "4/4 Red Creature Dragon Flying", 1)]
    [InlineData("Josu Vess, Lich Knight", "{2}{B}{B}", "{7}{B}{B}{B}", "2/2 Black Creature Knight Zombie Menace", 8)]
    [InlineData("Keldon Strike Team", "{2}{R}", "{3}{R}{W}", "1/1 White Creature Soldier", 2)]
    public void Kicked_these_bring_tokens(string card, string plain, string kicked, string token, int count)
    {
        foreach (var mana in new[] { plain, kicked })
        {
            var game = Start();
            var it = CastFor(game, card, mana);
            Turn(game, P1);
            Assert.Equal(string.Join(", ", Enumerable.Repeat(token, mana == plain ? 0 : count)), Made(game));
            if (card.StartsWith("Verix")) Assert.Equal((mana == kicked ? 1 : 0, true), (game.State.Battlefield.Count(x => x.Card.Name == "Karox Bladewing" && x.Card.Supertypes.Contains("Legendary")), Has(game, it, "Flying")));
            if (card.StartsWith("Josu")) Assert.True(Has(game, it, "Menace"));
        }
    }

    [Fact]
    public void Keldon_Strike_Team_gives_haste_the_turn_it_enters()
    {
        var game = Start();
        var (before, foe) = (Mine(game), Foe(game));
        var it = CastFor(game, "Keldon Strike Team", "{2}{R}");
        var after = Cast(game, Bear);
        Assert.Equal((true, true, true, false), (Has(game, it, "Haste"), Has(game, before, "Haste"), Has(game, after, "Haste"), Has(game, foe, "Haste")));
        Turn(game, P1);
        Assert.False(Has(game, before, "Haste"));
    }

    [Theory]
    [InlineData("{2}{R}", Zone.Battlefield)]
    [InlineData("{2}{R}{R}", Zone.Graveyard)]
    public void Goblin_Ruinblaster_kicked_destroys_a_nonbasic_land(string mana, Zone zone)
    {
        var game = Start(new Do("Plains|Rogue's Passage"));
        var (plains, passage) = (Put(game, "Plains", P1), Put(game, "Rogue's Passage", P1));
        var it = CastFor(game, "Goblin Ruinblaster", mana);
        Assert.Equal((Zone.Battlefield, zone, true), (In(game, plains), In(game, passage), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("{2}{W}", Zone.Battlefield, 0)]
    [InlineData("{3}{W}{G}", Zone.Graveyard, 0)]
    [InlineData("{4}{W}{U}", Zone.Battlefield, 2)]
    [InlineData("{5}{W}{G}{U}", Zone.Graveyard, 2)]
    public void Sunscape_Battlemage_does_what_its_kickers_say(string mana, Zone flier, int cards)
    {
        var game = Start(new Do("Foe|Wind Drake"));
        var (foe, drake) = (Foe(game), Put(game, "Wind Drake", P1));
        CastFor(game, "Sunscape Battlemage", mana);
        Assert.Equal((Zone.Battlefield, flier, cards), (In(game, foe), In(game, drake), Hand(game)));
    }

    [Theory]
    [InlineData("{1}{B}", 3, 0)]
    [InlineData("{1}{B}{B}{B}", 1, 2)]
    public void Tourach_kicked_makes_an_opponent_discard_and_grows(string mana, int left, int counters)
    {
        var game = Start();
        Hold(game, P1, 3);
        Hold(game, P0, 3);
        var it = CastFor(game, "Tourach, Dread Cantor", mana);
        Assert.Equal(($"3:{left}", counters), (Hands(game), Counters(game, it)));
        game.Discard(P0, game.P0().Hand[0]);
        Settle(game);
        Assert.Equal(counters, Counters(game, it));
        Assert.False(CanCast(game, Put(game, "Holy Strength", P0, Zone.Hand)));
    }

    [Theory]
    [InlineData("{2}{G}{G}", Zone.Battlefield, 0)]
    [InlineData("{4}{G}{G}{G}", Zone.Graveyard, 4)]
    public void Territorial_Allosaurus_kicked_fights_another_creature(string mana, Zone zone, int damage)
    {
        var game = Start(new Do("Territorial Allosaurus|Foe"));
        var foe = Foe(game, 4, 5);
        var it = CastFor(game, "Territorial Allosaurus", mana);
        Assert.Equal((zone, damage), (In(game, foe), Damage(game, it)));
    }

    [Theory]
    [InlineData("{2}{W}", 0)]
    [InlineData("{4}{W}{R}", 2)]
    public void Cleaving_Skyrider_kicked_deals_damage_for_each_attacker(string mana, int damage)
    {
        var game = Start(new Do("Home"));
        var (one, two, home) = (Foe(game), Foe(game), Foe(game, 2, 9, "Home"));
        Turn(game, P1);
        Attackers(game, one, two);
        var it = CastFor(game, "Cleaving Skyrider", mana);
        Assert.Equal((damage, true), (Damage(game, home), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("{2}{G}", "")]
    [InlineData("{5}{G}", "Foe,Foe")]
    public void Taunting_Arbormage_kicked_has_all_that_can_block_a_creature(string mana, string blockers)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var (_, _, tapped) = (Foe(game), Foe(game), Foe(game, name: "Tapped"));
        game.Emit(new Tapped(tapped));
        CastFor(game, "Taunting Arbormage", mana);
        Assert.Equal(blockers, Blockers(game, [mine, other]));
        Assert.All(game.State.Battlefield.Where(x => x.Blocking is not null), x => Assert.Equal(mine, x.Blocking));
    }

    [Theory]
    [InlineData("cast", true, Zone.Graveyard)]
    [InlineData("madness", true, Zone.Hand)]
    public void Grave_Scrabbler_cast_for_madness_returns_a_creature_card(string how, bool yes, Zone zone)
    {
        var game = Start(new Do("Shock|Test Dead", yes: yes));
        var (dead, _) = (Dead(game, "Test Dead", P1), Dead(game, "Shock", P1));
        ObjectId it;
        if (how == "cast") it = CastFor(game, "Grave Scrabbler", "{3}{B}");
        else
        {
            it = Put(game, "Grave Scrabbler", P0, Zone.Hand);
            Pool(game, "{1}{B}");
            game.Discard(P0, it);
            Settle(game);
            Assert.Equal(0, game.P0().Pool.Total);
        }
        Assert.Equal((Zone.Battlefield, zone, zone == Zone.Hand ? 1 : 0), (In(game, it), In(game, dead), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{2}{G}", false)]
    [InlineData("{2}{G}{B}", true)]
    public void Bog_Badger_kicked_gives_your_creatures_menace(string mana, bool menace)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = CastFor(game, "Bog Badger", mana);
        Assert.Equal((menace, menace, false), (Has(game, it, "Menace"), Has(game, mine, "Menace"), Has(game, foe, "Menace")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Menace"));
    }

    [Theory]
    [InlineData("{W}{W}", false)]
    [InlineData("{1}{W}{W}{W}", true)]
    public void Kor_Aeronaut_kicked_gives_a_creature_flying(string mana, bool flying)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = CastFor(game, "Kor Aeronaut", mana);
        Assert.Equal((flying, true), (Has(game, mine, "Flying"), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData("{1}{W}", 0)]
    [InlineData("{1}{W}{G}", 1)]
    public void Juniper_Order_Rootweaver_kicked_puts_a_counter_on_a_creature_of_yours(string mana, int counters)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        CastFor(game, "Juniper Order Rootweaver", mana);
        Assert.Equal((counters, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData("{2}{W}{U}", 0, "2/2")]
    [InlineData("{7}{W}{U}", 3, "5/5")]
    public void Kangee_kicked_for_x_strengthens_other_birds(string mana, int feathers, string size)
    {
        var game = Start();
        var (mine, foe, bear) = (Mine(game, type: "Bird"), Foe(game, type: "Bird"), Mine(game));
        var it = CastFor(game, "Kangee, Aerie Keeper", mana);
        Assert.Equal((feathers, "2/2", size, size, "2/2", true), (Counters(game, it, "feather"), PT(game, it), PT(game, mine), PT(game, foe), PT(game, bear), Has(game, it, "Flying")));
        Count(game, it, "feather", 1);
        Assert.Equal($"{feathers + 3}/{feathers + 3}", PT(game, mine));
    }

    [Theory]
    [InlineData("{1}{W}", Zone.Battlefield, Zone.Battlefield)]
    [InlineData("{1}{W}{B}", Zone.Graveyard, Zone.Graveyard)]
    public void Benalish_Sleeper_kicked_has_each_player_sacrifice(string mana, Zone mine, Zone theirs)
    {
        var game = Start(new Do("Mine"), new Do("Small"));
        var (bear, small, big) = (Mine(game), Foe(game, name: "Small"), Foe(game, name: "Big"));
        var it = CastFor(game, "Benalish Sleeper", mana);
        Assert.Equal((mine, theirs, Zone.Battlefield, Zone.Battlefield), (In(game, bear), In(game, small), In(game, big), In(game, it)));
    }

    [Theory]
    [InlineData("{B}{B}", Zone.Battlefield)]
    [InlineData("{B}{B}{B}", Zone.Graveyard)]
    public void Gatekeeper_of_Malakir_kicked_has_a_player_sacrifice(string mana, Zone zone)
    {
        var game = Start(new Do("P1"), new Do("Small"));
        var (mine, small, big) = (Mine(game), Foe(game, name: "Small"), Foe(game, name: "Big"));
        CastFor(game, "Gatekeeper of Malakir", mana);
        Assert.Equal((Zone.Battlefield, zone, Zone.Battlefield), (In(game, mine), In(game, small), In(game, big)));
    }

    [Theory]
    [InlineData("{3}{G}{G}", true, false)]
    [InlineData("{7}{G}{G}", true, true)]
    [InlineData("{7}{G}{G}", false, false)]
    public void Gigantiform_kicked_may_fetch_another(string mana, bool yes, bool two)
    {
        var game = Start(new Do("Gigantiform|Mine", no: yes ? null : "search"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var second = Put(game, "Gigantiform", P0, Zone.Library);
        Count(game, mine, "+1/+1", 1);
        CastFor(game, "Gigantiform", mana);
        Assert.Equal(("9/9", true, two ? Zone.Battlefield : Zone.Library), (PT(game, mine), Has(game, mine, "Trample"), In(game, second)));
        Assert.Equal((two, "2/2"), (game.State.Object(second).AttachedTo is not null, PT(game, other)));
    }

    [Theory]
    [InlineData("{1}{R}", Zone.Library)]
    [InlineData("{1}{R}{G}", Zone.Hand)]
    public void Sprouting_Goblin_kicked_finds_a_land_with_a_basic_type(string mana, Zone zone)
    {
        var game = Start(new Do("Desert|Dryad Arbor"));
        var (desert, arbor) = (Put(game, "Desert", P0, Zone.Library), Put(game, "Dryad Arbor", P0, Zone.Library));
        CastFor(game, "Sprouting Goblin", mana);
        Assert.Equal((Zone.Library, zone, zone == Zone.Hand), (In(game, desert), In(game, arbor), game.Log.Any(x => x is Revealed { Objects: var shown } && shown.Contains(arbor))));
    }

    [Fact]
    public void Sprouting_Goblin_draws_for_a_land()
    {
        var game = Start();
        var it = Put(game, "Sprouting Goblin");
        Assert.False(Offered(game, it, "{R}"));
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Pay(game, it, "{R}{T}");
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, land)));
    }

    [Theory]
    [InlineData("{2}{G}", Zone.Battlefield)]
    [InlineData("{3}{G}{R}", Zone.Graveyard)]
    public void Verduran_Emissary_kicked_destroys_an_artifact_past_regeneration(string mana, Zone zone)
    {
        var game = Start(new Do("Foe|Clay Statue"));
        var (foe, statue) = (Foe(game), Put(game, "Clay Statue", P1));
        Use(game, statue, "regenerate", P1);
        CastFor(game, "Verduran Emissary", mana);
        Assert.Equal((Zone.Battlefield, zone), (In(game, foe), In(game, statue)));
    }

    [Theory]
    [InlineData("{3}{U}{U}", Zone.Battlefield, "1,0")]
    [InlineData("{3}{U}{U}{U}", Zone.Hand, "1,1")]
    public void Waterspout_Elemental_kicked_returns_the_others_and_costs_a_turn(string mana, Zone zone, string turns)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = CastFor(game, "Waterspout Elemental", mana);
        Assert.Equal((zone, zone, Zone.Battlefield, true), (In(game, mine), In(game, foe), In(game, it), Has(game, it, "Flying")));
        foreach (var held in game.State.Players.SelectMany(x => x.Hand).ToArray()) game.MoveToZone(held, Zone.Exile);
        var from = game.Log.Count();
        game.Run(3);
        Assert.Equal(turns, string.Join(",", game.Log.Skip(from).OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    [Theory]
    [InlineData("{2}{B}", Zone.Graveyard)]
    [InlineData("{2}{B}{R}", Zone.Battlefield)]
    public void Balduvian_Atrocity_kicked_returns_a_creature_until_the_end_step(string mana, Zone zone)
    {
        var game = Start(new Do("Big|Small"));
        var (big, small) = (Put(game, Creature("Big", cost: "{3}{G}"), P0, Zone.Graveyard), Put(game, Creature("Small", cost: "{2}{G}"), P0, Zone.Graveyard));
        var it = CastFor(game, "Balduvian Atrocity", mana);
        Assert.Equal((Zone.Graveyard, zone, true), (In(game, big), In(game, small), Has(game, it, "Menace")));
        Assert.Equal(zone == Zone.Battlefield, Has(game, small, "Haste"));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, small), In(game, it)));
    }

    [Theory]
    [InlineData(false, "20:20", "")]
    [InlineData(true, "23:20", "2/1 Green Creature Spider Reach, 2/1 Green Creature Spider Reach")]
    public void Spiders_Man_cast_by_web_slinging_brings_spiders(bool web, string lives, string made)
    {
        var game = Start();
        var mine = Mine(game);
        var card = Put(game, "Spiders-Man, Heroic Horde", P0, Zone.Hand);
        Assert.False(Open(game, card, "{4}{G}{G}", WebWay));
        game.Emit(new Tapped(mine));
        Assert.False(Open(game, card, "{4}{G}", WebWay));
        CastFor(game, card, web ? "{4}{G}{G}" : "{1}{G}", web ? WebWay : -1);
        Assert.Equal((lives, made, web ? Zone.Hand : Zone.Battlefield), (Lives(game), Made(game), In(game, mine)));
    }

    [Theory]
    [InlineData("{1}{U}", 3, 0)]
    [InlineData("{1}{U}{R}", 2, 3)]
    public void Battlewing_Mystic_kicked_trades_the_hand_for_two_cards(string mana, int hand, int graveyard)
    {
        var game = Start();
        Hold(game, count: 3);
        var it = CastFor(game, "Battlewing Mystic", mana);
        Assert.Equal((hand, graveyard, true), (Hand(game), game.P0().Graveyard.Count, Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("{2}{R}", false)]
    [InlineData("{5}{R}{R}", true)]
    public void Keldon_Overseer_kicked_takes_a_creature_for_the_turn(string mana, bool taken)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        var it = CastFor(game, "Keldon Overseer", mana);
        Assert.Equal((taken ? P0 : P1, !taken, taken, true), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste"), Has(game, it, "Haste")));
        Turn(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("{R}", "2/2", "1/1", false)]
    [InlineData("{R}{R}", "3/2", "2/1", true)]
    public void Goblin_Bushwhacker_kicked_strengthens_your_creatures_with_haste(string mana, string bear, string own, bool haste)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = CastFor(game, "Goblin Bushwhacker", mana);
        Assert.Equal((bear, own, haste, haste, "2/2"), (PT(game, mine), PT(game, it), Has(game, mine, "Haste"), Has(game, it, "Haste"), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Theory]
    [InlineData("{1}{G}", "3/2", false)]
    [InlineData("{1}{G}{R}", "4/3", true)]
    public void Yavimaya_Iconoclast_kicked_grows_with_haste(string mana, string size, bool haste)
    {
        var game = Start();
        var mine = Mine(game);
        var it = CastFor(game, "Yavimaya Iconoclast", mana);
        Assert.Equal((size, haste, true, "2/2"), (PT(game, it), Has(game, it, "Haste"), Has(game, it, "Trample"), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal(("3/2", false), (PT(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("{W}", 0)]
    [InlineData("{2}{W}{W}", 2)]
    public void Kitesail_Cleric_kicked_taps_up_to_two_creatures(string mana, int tapped)
    {
        var game = Start(new Do("Foe"));
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        var it = CastFor(game, "Kitesail Cleric", mana);
        Assert.Equal((tapped, true, false), (foes.Count(x => Tapped(game, x)), Has(game, it, "Flying"), Tapped(game, it)));
    }

    [Theory]
    [InlineData("{U}", false)]
    [InlineData("{2}{U}{U}", true)]
    public void Bubble_Snare_kicked_taps_its_creature_and_keeps_it_tapped(string mana, bool tapped)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        CastFor(game, "Bubble Snare", mana);
        Assert.Equal(tapped, Tapped(game, foe));
        game.Emit(new Tapped(foe));
        game.Emit(new Tapped(other));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
    }

    // ---- Spells copied, made cheaper or countered -----------------------------------------------------------------------------

    [Theory]
    [InlineData("Assassin", 2)]
    [InlineData("Mercenary", 2)]
    [InlineData("Pirate", 2)]
    [InlineData("Rogue", 2)]
    [InlineData("Warlock", 2)]
    [InlineData("Wizard", 1)]
    public void Double_Down_copies_outlaw_spells(string type, int count)
    {
        var game = Start();
        CastFor(game, "Double Down", "{3}{U}");
        Cast(game, Creature("New", type: type));
        Assert.Equal((count, count - 1), (On(game, "New"), Tokens(game).Count));
        Turn(game, P1, Step.Main1);
        Cast(game, Creature("Theirs", type: type), P1);
        Assert.Equal((1, count - 1), (On(game, "Theirs", P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Faerie", "Creature", 2)]
    [InlineData("Wizard", "Creature", 2)]
    [InlineData("Faerie", "Enchantment", 2)]
    [InlineData("Bear", "Creature", 1)]
    [InlineData("Faerie", "Sorcery", 0)]
    public void Archmage_of_Echoes_copies_faerie_and_wizard_permanent_spells(string subtype, string type, int count)
    {
        var game = Start();
        var it = Play(game, "Archmage of Echoes", "{4}{U}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Thing("New", "{1}{U}", type) with { Subtypes = [subtype] });
        Assert.Equal((count, Math.Max(0, count - 1)), (On(game, "New"), Tokens(game).Count));
        Assert.Equal(count == 0 ? 0 : count - 1, game.Log.Count(x => x is SpellCopied));
    }

    [Theory]
    [InlineData("{R}", 0)]
    [InlineData("{2}{R}", 2)]
    public void Archmage_of_Echoes_wards_off_a_spell_for_two(string mana, int damage)
    {
        var game = Start(second: new Do("Archmage of Echoes"));
        var it = Put(game, "Archmage of Echoes");
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(damage, Damage(game, it));
    }

    [Theory]
    [InlineData("Goblin", 2)]
    [InlineData("Elf", 1)]
    public void Reflections_of_Littjara_copy_spells_of_the_chosen_type(string type, int count)
    {
        var game = Start(new Do(says: "Goblin"));
        CastFor(game, "Reflections of Littjara", "{4}{U}");
        Cast(game, Creature("New", type: type));
        Assert.Equal((count, count - 1), (On(game, "New"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("mine", 2)]
    [InlineData("theirs", 1)]
    [InlineData("", 1)]
    public void Sage_of_the_Skies_is_copied_after_another_spell(string before, int count)
    {
        var game = Start();
        if (before != "") Cast(game, "Opt", before == "mine" ? P0 : P1);
        CastFor(game, "Sage of the Skies", "{2}{W}");
        Assert.Equal((count, count - 1), (On(game, "Sage of the Skies"), Tokens(game).Count));
        Assert.All(game.State.Battlefield, x => Assert.Equal("2/3 White Creature Human Monk Flying Lifelink", Tell(game, x.Id)));
    }

    [Fact]
    public void Goblin_Maskmaker_makes_face_down_spells_cheaper_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Goblin Maskmaker", "{R}");
        var (morph, bear) = (Put(game, "Voidmage Apprentice", P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand));
        Assert.False(Open(game, morph, "{2}", FaceDownWay));
        Fight(game, [it]);
        Begin(game, Step.Main2);
        Assert.False(Open(game, bear, "{G}", -1));
        Assert.False(Open(game, morph, "{1}", FaceDownWay));
        CastFor(game, morph, "{2}", FaceDownWay);
        Assert.Equal("2/2 Colorless Creature", Looks(game, morph));
        var second = Put(game, "Voidmage Apprentice", P0, Zone.Hand);
        Assert.True(Open(game, second, "{2}", FaceDownWay));
        Turn(game, P0, Step.Main1);
        Assert.False(Open(game, second, "{2}", FaceDownWay));
    }

    [Theory]
    [InlineData("Samurai", false, true)]
    [InlineData("Warrior", false, true)]
    [InlineData("Bear", false, false)]
    [InlineData("Samurai", true, false)]
    public void Peerless_Samurai_makes_the_next_spell_cheaper_when_one_attacks_alone(string type, bool company, bool cheaper)
    {
        var game = Start();
        var (mine, other) = (Mine(game, type: type), Mine(game, name: "Other"));
        var it = Play(game, "Peerless Samurai", "{2}{R}");
        Assert.True(Has(game, it, "Menace"));
        Fight(game, company ? [mine, other] : [mine]);
        Begin(game, Step.Main2);
        var (one, two) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand));
        Assert.Equal(cheaper, Open(game, one, "{G}", -1));
        CastFor(game, one, cheaper ? "{G}" : "{1}{G}");
        Assert.False(Open(game, two, "{G}", -1));
    }

    [Fact]
    public void Nimble_Obstructionist_cycled_counters_an_ability_you_dont_control()
    {
        var game = Start(new Odd(new Do("P1")), new Do("P0"));
        var (mine, theirs) = (Put(game, "Prodigal Sorcerer"), Put(game, "Prodigal Sorcerer", P1));
        var it = Put(game, "Nimble Obstructionist", P0, Zone.Hand);
        game.Take(Abilities(game, theirs, P1).Single(), P1);
        game.Take(Abilities(game, mine).Single(), P0);
        Pay(game, it, "{2}{U}");
        Assert.Equal(("20:19", 1, Zone.Graveyard), (Lives(game), Hand(game), In(game, it)));
    }

    [Fact]
    public void Nimble_Obstructionist_flies_in_at_instant_speed()
    {
        var game = Start();
        Next(game, P1);
        var it = Play(game, "Nimble Obstructionist", "{2}{U}");
        Assert.Equal("3/1 Blue Creature Bird Wizard", Looks(game, it));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData("Shock", true, true)]
    [InlineData("Shock", false, false)]
    [InlineData("Prodigal Sorcerer", true, true)]
    public void Overcharged_Amalgam_counters_a_spell_or_ability_as_it_exploits(string what, bool exploits, bool countered)
    {
        var game = Start(new Do("Fodder", exploits ? null : "exploit"), new Do("P0"));
        var fodder = Mine(game, name: "Fodder");
        Next(game, P1);
        if (what == "Shock") Cast(game, "Shock", P1, settle: false);
        else game.Take(Abilities(game, Put(game, what, P1), P1).Single(), P1);
        Assert.Single(game.State.Stack);
        var it = CastFor(game, "Overcharged Amalgam", "{2}{U}{U}");
        Assert.Equal((countered ? 20 : 18, exploits ? Zone.Graveyard : Zone.Battlefield, true), (Life(game), In(game, fodder), Has(game, it, "Flying")));
    }

    [Fact]
    public void Voidmage_Apprentice_turned_up_counters_a_spell()
    {
        var game = Start(second: new Do("P0"));
        var it = CastFor(game, "Voidmage Apprentice", "{3}", FaceDownWay);
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        var shock = Cast(game, "Shock", P1, settle: false);
        Pool(game, "{1}{U}{U}");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is TurnFaceUp);
        Pool(game, "{2}{U}{U}");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0);
        Settle(game);
        Assert.Equal((20, Zone.Graveyard, "1/1 Blue Creature Human Wizard"), (Life(game), In(game, shock), Looks(game, it)));
    }

    [Fact]
    public void Voidmage_Apprentice_cast_face_up_counters_nothing()
    {
        var game = Start(second: new Do("P0"));
        Play(game, "Voidmage Apprentice", "{1}{U}");
        Cast(game, "Shock", P1);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Glyph_Keeper_counters_the_first_to_target_it_each_turn(int by)
    {
        var game = Start(new Do("Glyph Keeper"), new Do("Glyph Keeper"));
        var it = Play(game, "Glyph Keeper", "{3}{U}{U}");
        var sorcerer = Put(game, "Prodigal Sorcerer", new PlayerId(by));
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Shock", new PlayerId(by));
        Assert.Equal(0, Damage(game, it));
        Use(game, sorcerer, by: new PlayerId(by));
        Assert.Equal(1, Damage(game, it));
        Turn(game, P1, Step.Main1);
        game.Emit(new Untapped(sorcerer));
        Use(game, sorcerer, by: new PlayerId(by));
        Assert.Equal(0, Damage(game, it));
        Cast(game, "Shock", new PlayerId(by));
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Glyph_Keeper_is_embalmed_as_a_white_zombie()
    {
        var game = Start();
        var it = Dead(game, "Glyph Keeper");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{5}{U}{U}"));
        Begin(game, Step.Main1);
        Pay(game, it, "{5}{U}{U}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, "5/3 White Creature Sphinx Zombie", 0), (In(game, it), Looks(game, token.Id), token.ManaValue));
        Cast(game, "Shock");
        Assert.Equal(0, Damage(game, token.Id));
    }

    [Theory]
    [InlineData("Shock", 16, 14)]
    [InlineData("Lightning Bolt", 14, 11)]
    public void Jin_Gitaxias_Progress_Tyrant_copies_your_first_spell_each_turn(string spell, int first, int second)
    {
        var game = Start(new Do("P1"));
        Play(game, "Jin-Gitaxias, Progress Tyrant", "{5}{U}{U}");
        Cast(game, Bear);
        Assert.Empty(Tokens(game));
        Cast(game, spell);
        Assert.Equal(first, Life(game, P1));
        Cast(game, spell);
        Assert.Equal(second, Life(game, P1));
        Turn(game, P0, Step.Main1);
        Cast(game, "Sol Ring");
        Assert.Equal((2, 1), (On(game, "Sol Ring"), Tokens(game).Count));
    }

    [Fact]
    public void Jin_Gitaxias_Progress_Tyrant_counters_their_first_spell_each_turn()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "Jin-Gitaxias, Progress Tyrant");
        Turn(game, P1, Step.Main1);
        Cast(game, Creature("Theirs"), P1);
        Assert.Equal(1, On(game, "Theirs", P1));
        Cast(game, "Shock", P1);
        Assert.Equal(20, Life(game));
        Cast(game, "Shock", P1);
        Assert.Equal(18, Life(game));
        Turn(game, P0, Step.Main1);
        Cast(game, "Shock", P1);
        Assert.Equal(18, Life(game));
    }

    // Siblings of what was mended.

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Phage_the_Untouchable_gone_in_response_knows_how_she_came(bool cast)
    {
        var game = Start();
        var it = CastFor(game, "Phage the Untouchable", "{3}{B}{B}{B}{B}", settle: false);
        ResolveTop(game);
        if (cast) game.MoveToZone(it, Zone.Hand);
        else
        {
            Settle(game);
            Assert.False(game.State.Over);
            game.MoveToZone(it, Zone.Hand);
            game.MoveToZone(it, Zone.Battlefield, P0);
        }
        Settle(game);
        Assert.Equal((!cast, cast ? null : P1), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Crystalline_Entity_gone_in_response_still_destroys()
    {
        var game = Start();
        var bear = Foe(game);
        var it = Put(game, "Crystalline Entity", P0, Zone.Hand);
        CastFor(game, it, Named("Crystalline Entity").ManaCost.ToString(), settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Theory]
    [InlineData("Rancor", Zone.Hand)]
    [InlineData("Bonesplitter", Zone.Hand)]
    [InlineData("", Zone.Graveyard)]
    public void Koll_the_Forgemaster_saves_what_wore_something(string worn, Zone zone)
    {
        var game = Start();
        Enter(game, "Koll, the Forgemaster");
        var bear = Mine(game);
        if (worn != "") Wear(game, worn, bear);
        Dies(game, bear);
        Assert.Equal(zone, In(game, bear));
    }

    [Theory]
    [InlineData("Dream Chisel", "{2}", "{1}")]
    [InlineData("Kadena, Slinking Sorcerer", "", "-")]
    [InlineData("Sphere of Resistance", "{4}", "{3}")]
    [InlineData("Glowrider", "{3}", "{2}")]
    public void What_a_face_down_spell_costs_is_changed_as_for_any_other(string by, string enough, string tooLittle)
    {
        var game = Start();
        Enter(game, by);
        var morph = Put(game, "Voidmage Apprentice", P0, Zone.Hand);
        if (tooLittle != "-") Assert.False(Open(game, morph, tooLittle, FaceDownWay));
        CastFor(game, morph, enough, FaceDownWay);
        Assert.Equal("2/2", PT(game, morph));
        if (tooLittle == "-") Assert.False(Open(game, Put(game, "Voidmage Apprentice", P0, Zone.Hand), "{2}", FaceDownWay));
    }

    [Fact]
    public void Goldspan_Dragon_has_one_treasure_pay_for_two()
    {
        var game = Start();
        Enter(game, "Goldspan Dragon");
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        var bear = CastFor(game, Put(game, Bear, P0, Zone.Hand), "");
        Assert.Equal((Zone.Battlefield, 0), (In(game, bear), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Hand)]
    public void Greenwarden_of_Murasa_cant_bring_itself_back(bool itself, Zone zone)
    {
        var game = Start(new Do(itself ? "Greenwarden of Murasa" : "Shock", yes: true));
        var it = Enter(game, "Greenwarden of Murasa");
        var other = Dead(game, "Shock");
        Dies(game, it);
        Assert.Equal((Zone.Exile, itself ? Zone.Graveyard : zone), (In(game, it), In(game, other)));
    }

    [Fact]
    public void Clone_of_a_prototype_is_the_prototype()
    {
        var game = Start();
        var it = CastFor(game, "Blitz Automaton", "{2}{R}", PrototypeWay);
        var clone = Enter(game, "Clone");
        Assert.Equal((PT(game, it), Tell(game, it)), (PT(game, clone), Tell(game, clone)));
        Assert.Equal("3/2", PT(game, clone));
    }

    [Theory]
    [InlineData("Heartfire Hero")]
    [InlineData("Packsong Pup")]
    [InlineData("Goldvein Hydra")]
    [InlineData("Faerie Bladecrafter")]
    public void What_a_token_does_by_its_power_as_it_dies_goes_by_the_power_it_had(string card)
    {
        var game = Start();
        var it = Put(game, Named(card) with { IsToken = true, Power = 2, Toughness = 2 }, P0);
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(card switch { "Heartfire Hero" => "20:17", "Packsong Pup" => "23:20", "Faerie Bladecrafter" => "23:17", _ => "20:20" }, Lives(game));
        Assert.Equal(card == "Goldvein Hydra" ? 3 : 0, Tokens(game).Count);
    }
}
