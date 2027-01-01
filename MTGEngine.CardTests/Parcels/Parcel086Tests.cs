using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 086: triggers that do two or three things in a row (drain, grow and gain, scry, goad), and looking at the top cards of a library to keep some.</summary>
public sealed class Parcel086Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static string Surveiled(Game game) => Scried(game, surveil: true);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Unmask(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    [Theory]
    [InlineData("Fodder", "22:18", "Battlefield,Graveyard")]
    [InlineData("Qarsi Sadist", "22:18", "Graveyard,Battlefield")]
    [InlineData(null, "20:20", "Battlefield,Battlefield")]
    public void Qarsi_Sadist_drains_two_when_it_exploits_a_creature(string eaten, string lives, string zones)
    {
        var game = Start(new Do(eaten ?? "", eaten is null ? "Exploit" : null));
        var fodder = Mine(game, name: "Fodder");
        var it = Play(game, "Qarsi Sadist", "{1}{B}");
        Assert.Equal((lives, zones), (Lives(game), Zones(game, it, fodder)));
    }

    [Fact]
    public void Alley_Assailant_drains_three_when_it_is_turned_face_up()
    {
        var game = Start();
        var it = As(game, "Alley Assailant", "{3}", "face down");
        Assert.Equal((false, "2/2", "20:20"), (Tapped(game, it), PT(game, it), Lives(game)));
        Unmask(game, it, "{4}{B}{B}");
        Assert.Equal(("3/3 Black Creature Rogue Vampire", "23:17"), (Looks(game, it), Lives(game)));
        var open = Play(game, "Alley Assailant", "{2}{B}");
        Assert.Equal((true, false, "23:17"), (Tapped(game, open), Tapped(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("P1", "22:18")]
    [InlineData("P0", "20:20")]
    public void Bloodhunter_Bat_drains_any_player(string who, string lives)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Bloodhunter Bat", "{3}{B}");
        Assert.Equal((lives, true, 2), (Lives(game), Has(game, it, "Flying"), game.Log.OfType<LifeChanged>().Count()));
    }

    [Fact]
    public void Curse_of_Fools_Wisdom_drains_two_for_each_card_the_enchanted_player_draws()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Curse of Fool's Wisdom", "{4}{B}{B}");
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        game.Draw(P1, 2);
        Settle(game);
        Assert.Equal(("24:16", Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Curse_of_Fools_Wisdom_discarded_is_cast_for_its_madness_cost()
    {
        var game = Start(new Do("P1"));
        var it = Held(game, "Curse of Fool's Wisdom");
        Pool(game, "{3}{B}");
        game.Discard(P0, it);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), game.P0().Pool.Total));
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Polluted_Bonds_drains_two_for_an_opponents_land()
    {
        var game = Start();
        Play(game, "Polluted Bonds", "{3}{B}{B}");
        PlayLand(game, "Forest");
        Come(game, Bear, P1);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        Land(game, Held(game, "Plains", P1), P1);
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Trespassers_Curse_drains_one_for_each_creature_of_the_enchanted_player()
    {
        var game = Start(new Do("P1"));
        Play(game, "Trespasser's Curse", "{1}{B}");
        Come(game, Bear);
        Come(game, Thing("Stone", "{2}", "Artifact"), P1);
        Assert.Equal("20:20", Lives(game));
        Come(game, Bear, P1);
        Come(game, Bear, P1);
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData("Kambal, Consul of Allocation", "{1}{W}{B}", "{1}{R}", "Instant", false, "22:18")]
    [InlineData("Kambal, Consul of Allocation", "{1}{W}{B}", "{2}", "Artifact", false, "22:18")]
    [InlineData("Kambal, Consul of Allocation", "{1}{W}{B}", "{2}", "Artifact+Creature", false, "20:20")]
    [InlineData("Kambal, Consul of Allocation", "{1}{W}{B}", "{1}{R}", "Instant", true, "20:20")]
    [InlineData("Yawgmoth's Edict", "{1}{B}", "{1}{W}", "Creature", false, "21:19")]
    [InlineData("Yawgmoth's Edict", "{1}{B}", "{W}{B}", "Instant", false, "21:19")]
    [InlineData("Yawgmoth's Edict", "{1}{B}", "{1}{B}", "Instant", false, "20:20")]
    [InlineData("Yawgmoth's Edict", "{1}{B}", "{1}{W}", "Instant", true, "20:20")]
    public void Kambal_and_Yawgmoths_Edict_drain_for_an_opponents_noncreature_or_white_spell(string name, string cost, string spell, string types, bool mine, string lives)
    {
        var game = Start();
        Play(game, name, cost);
        if (!mine) Turn(game, P1);
        As(game, Thing("Spell", spell, types.Split('+')), spell, by: mine ? P0 : P1);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("P1", "0:2")]
    [InlineData("P0", "2:0")]
    public void Watcher_of_the_Wayside_mills_a_player_for_two_and_gains_two(string who, string buried)
    {
        var game = Start(new Do(who));
        Play(game, "Watcher of the Wayside", "{3}");
        Assert.Equal((buried, "22:20"), ($"{Buried(game)}:{Buried(game, P1)}", Lives(game)));
    }

    [Fact]
    public void Dooms_Servo_Guards_gain_two_and_mill_two()
    {
        var game = Start();
        Play(game, "Doom's Servo-Guards", "{1}{B}");
        Assert.Equal((2, 0, "22:20"), (Buried(game), Buried(game, P1), Lives(game)));
    }

    /// <summary>Which of four spells of these colors the other player may cast, where all they could aim at is one creature.</summary>
    static string Open(Game game) => string.Concat(new[] { ("W", "Swords to Plowshares"), ("U", "Unsummon"), ("B", "Murder"), ("G", "Giant Growth") }.Where(x => CanCast(game, Held(game, x.Item2, P1), P1)).Select(x => x.Item1));

    [Theory]
    [InlineData("Dead", 23, Zone.Hand)]
    [InlineData("", 23, Zone.Graveyard)]
    public void Sword_of_Light_and_Shadow_gains_three_and_may_return_a_creature_card(string back, int life, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var (dead, rune, theirs) = (Grave(game, Creature("Dead")), Grave(game, Trick()), Grave(game, Creature("Dead"), P1));
        var sword = Play(game, "Sword of Light and Shadow", "{3}");
        Assert.Equal(("2/2", "WUBG"), (PT(game, mine), Open(game)));
        Pay(game, sword, "{2}");
        Assert.Equal(("4/4", "UG"), (PT(game, mine), Open(game)));
        Say(game, "", back);
        Fight(game, [mine]);
        Assert.Equal((life, 16, zone), (Life(game), Life(game, P1), In(game, dead)));
        Assert.Equal("Graveyard,Graveyard", Zones(game, rune, theirs));
    }

    [Theory]
    [InlineData(true, true, "24:20", 2)]
    [InlineData(true, false, "24:20", 0)]
    [InlineData(false, true, "20:20", 0)]
    public void Spiritual_Focus_repays_each_card_an_opponent_makes_you_discard(bool theirs, bool draw, string lives, int hand)
    {
        var game = Start(new Do("P0", draw ? null : "draw"), new Do("P0"));
        Play(game, "Spiritual Focus", "{1}{W}");
        Deck(game, "Forest Forest");
        Held(game, Trick());
        Held(game, Trick());
        if (theirs) Turn(game, P1);
        As(game, "Mind Rot", "{2}{B}", by: theirs ? P1 : P0);
        Assert.Equal((lives, hand, theirs ? 2 : 3), (Lives(game), Hand(game), Buried(game)));
    }

    [Theory]
    [InlineData(true, "Island", 1)]
    [InlineData(false, "Forest", 0)]
    public void Old_Thrush_gains_two_and_may_put_a_basic_land_on_top(bool search, string top, int shuffled)
    {
        var game = Start(new Do("Island", search ? null : "search"));
        var (island, tower) = (Put(game, "Island", P0, Zone.Library), Put(game, Thing("Tower", "", "Land"), P0, Zone.Library));
        var before = game.Log.OfType<LibraryShuffled>().Count();
        var it = Play(game, "Old Thrush", "{2}");
        Assert.Equal(("22:20", top, true), (Lives(game), Tops(game, 1), Has(game, it, "Flying")));
        Assert.Equal((Zone.Library, Zone.Library, 42), (In(game, island), In(game, tower), Library(game)));
        Assert.Equal(shuffled > 0, game.Log.OfType<LibraryShuffled>().Count() > before);
        if (search) Assert.DoesNotContain("Tower", Offer(game, "Search"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gift_of_the_Woods_stiffens_a_creature_that_blocks_or_is_blocked(bool mine)
    {
        var game = Start(new Do("Worn"));
        var (worn, one, two) = (Put(game, Creature("Worn"), mine ? P0 : P1), Put(game, Creature("One"), mine ? P1 : P0), Put(game, Creature("Two"), mine ? P1 : P0));
        Play(game, "Gift of the Woods", "{G}");
        if (mine)
        {
            Declare(game, worn);
            Assert.Equal(("20:20", "2/2"), (Lives(game), PT(game, worn)));
            Blocks(game, (one, worn), (two, worn));
        }
        else
        {
            Declare(game, one);
            Blocks(game, (worn, one));
        }
        Assert.Equal(("21:20", "2/5"), (Lives(game), PT(game, worn)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, worn));
    }

    [Theory]
    [InlineData("Emergency Medical Hologram", "1/2", "2/2")]
    [InlineData("Mine", "0/1", "3/3")]
    public void Emergency_Medical_Hologram_grows_any_creature_and_gains_one(string target, string it, string mine)
    {
        var game = Start(new Do(target));
        var bear = Mine(game);
        var hologram = Play(game, "Emergency Medical Hologram", "{W}");
        Assert.Equal((it, mine, "21:20"), (PT(game, hologram), PT(game, bear), Lives(game)));
    }

    [Fact]
    public void Emergency_Medical_Hologram_gains_nothing_without_its_target()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Cast(game, "Emergency Medical Hologram", settle: false);
        ResolveTop(game);
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Essence_Symbiote_grows_what_mutates_and_gains_two()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Essence Symbiote", "{1}{G}");
        var mine = Mine(game);
        As(game, "Everquill Phoenix", "{2}{R}{R}");
        Assert.Equal((0, "20:20"), (Counters(game, mine), Lives(game)));
        As(game, "Everquill Phoenix", "{3}{R}", "with mutate");
        Assert.Equal(("5/5", 1, "2/2", "22:20"), (PT(game, mine), Counters(game, mine), PT(game, it), Lives(game)));
    }

    [Fact]
    public void Wildgrowth_Walker_grows_by_each_exploring_of_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Wildgrowth Walker", "{1}{G}");
        Turn(game, P1);
        As(game, "Merfolk Branchwalker", "{1}{G}", by: P1);
        Assert.Equal(("1/3", "20:20"), (PT(game, it), Lives(game)));
        Turn(game, P0);
        As(game, "Merfolk Branchwalker", "{1}{G}");
        Assert.Equal(("2/4", "23:20", 1), (PT(game, it), Lives(game), Hand(game)));
        As(game, "Jadelight Ranger", "{1}{G}{G}");
        Assert.Equal(("4/6", "29:20"), (PT(game, it), Lives(game)));
    }

    [Fact]
    public void Moonstone_Eulogist_makes_Blood_of_the_opponents_dead_and_grows_by_each_artifact_sacrificed()
    {
        var game = Start();
        var it = Play(game, "Moonstone Eulogist", "{3}{B}{B}");
        Dies(game, Mine(game));
        Dies(game, Stone(game, P1));
        Assert.Equal("", Made(game));
        Dies(game, Foe(game));
        Assert.Equal(("Colorless Artifact Blood", "", "4/4", true), (Made(game), Made(game, P1), PT(game, it), Has(game, it, "Flying")));
        var spare = Held(game, Trick());
        Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Assert.Equal((Zone.Graveyard, "Forest", "5/5", "21:20"), (In(game, spare), HandOf(game), PT(game, it), Lives(game)));
        game.Sacrifice(P0, Mine(game));
        game.Sacrifice(P1, Stone(game, P1));
        Settle(game);
        Assert.Equal(("5/5", "21:20"), (PT(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("P1", "23:17", 0)]
    [InlineData("Foe", "23:20", 3)]
    public void Invasion_of_Ulgrotha_drains_any_other_target_and_turns_into_Grandmother_Ravi_Sengir(string target, string lives, int damage)
    {
        var game = Start(new Do(target));
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 5, 5));
        var it = Play(game, "Invasion of Ulgrotha // Grandmother Ravi Sengir", "{4}{B}");
        Assert.Equal((lives, damage, "Foe,Mine,P0,P1", 5), (Lives(game), Damage(game, foe), Offer(game), Counters(game, it, "defense")));
        game.DealDamage(mine, TargetRef.Of(it), 5, true);
        Settle(game);
        Assert.Equal(("3/3 Black Creature Human Wizard", true), (Looks(game, it), Has(game, it, "Flying")));
        Dies(game, mine);
        Assert.Equal(("3/3", lives), (PT(game, it), Lives(game)));
        Dies(game, foe);
        Assert.Equal(("4/4", 24), (PT(game, it), Life(game)));
    }

    [Fact]
    public void Sunscorch_Regent_grows_and_gains_one_for_each_spell_of_an_opponent()
    {
        var game = Start();
        var it = Play(game, "Sunscorch Regent", "{3}{W}{W}");
        As(game, Trick(), "{1}");
        Assert.Equal(("4/3", "20:20"), (PT(game, it), Lives(game)));
        Turn(game, P1);
        As(game, Trick(), "{1}", by: P1);
        As(game, Bear, "{1}{G}", by: P1);
        Assert.Equal(("6/5", "22:20", true), (PT(game, it), Lives(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Clay_Fired_Bricks_fetch_a_Plains_and_are_crafted_into_the_Cosmium_Kiln()
    {
        var game = Start(new Do("Plains"));
        Put(game, "Plains", P0, Zone.Library);
        Put(game, "Island", P0, Zone.Library);
        var mine = Mine(game);
        var it = Play(game, "Clay-Fired Bricks // Cosmium Kiln", "{1}{W}");
        Assert.Equal(("Plains", "22:20", "Plains"), (HandOf(game), Lives(game), Offer(game, "Search")));
        Assert.False(Offered(game, it, "{5}{W}{W}"));
        var stone = Stone(game);
        Pay(game, it, "{5}{W}{W}");
        Assert.Equal(("Cosmium Kiln", Zone.Exile, "22:20"), (game.State.Object(it).Card.Name, In(game, stone), Lives(game)));
        Assert.Equal(("2/2 Colorless Artifact Creature Gnome, 2/2 Colorless Artifact Creature Gnome", "3/3", "2/2"), (Made(game), PT(game, mine), PT(game, Foe(game))));
    }

    [Theory]
    [InlineData("Ox:3 Rune:1 Forest Elk:2", 22)]
    [InlineData("Rune:1:Sorcery Forest Forest Forest Elk:2", 20)]
    public void Gorging_Vulture_gains_one_for_each_creature_card_it_mills(string deck, int life)
    {
        var game = Start();
        Deck(game, deck.Replace("Rune:1 ", "Rune:1:Sorcery "));
        Grave(game, Creature("Old"));
        var it = Play(game, "Gorging Vulture", "{2}{B}");
        Assert.Equal((life, 5, true), (Life(game), Buried(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Mine|Jaddi Lifestrider", 24, true, true, false)]
    [InlineData("Other", 22, false, false, true)]
    [InlineData("", 20, false, false, false)]
    public void Jaddi_Lifestrider_taps_as_many_as_you_like_for_two_life_each(string tapped, int life, bool mine, bool itself, bool other)
    {
        var game = Start(new Do());
        var (a, b, idle, foe) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Idle"), Foe(game));
        game.Tap(idle);
        Say(game, "", tapped == "" ? "no" : tapped);
        var it = Play(game, "Jaddi Lifestrider", "{4}{G}");
        Assert.Equal((life, mine, itself, other, false), (Life(game), Tapped(game, a), Tapped(game, it), Tapped(game, b), Tapped(game, foe)));
        if (tapped != "") Assert.Equal("Jaddi Lifestrider,Mine,Other", Offer(game));
    }

    [Theory]
    [InlineData(true, "4/7 4/4 2/2", 22)]
    [InlineData(false, "4/7 3/3 1/1", 20)]
    public void Bounding_Felidar_saddled_grows_the_others_and_gains_one_for_each(bool saddled, string pts, int life)
    {
        var game = Start(new Do("Rider"));
        var (rider, small, foe) = (Mine(game, 3, 3, "Rider"), Mine(game, 1, 1, "Small"), Foe(game));
        var it = Play(game, "Bounding Felidar", "{5}{W}");
        game.Tap(rider);
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(rider));
        if (saddled) Pay(game, it);
        Assert.Equal(saddled, Tapped(game, rider));
        Declare(game, it);
        Assert.Equal((pts, life, "2/2"), (PTs(game, it, rider, small), Life(game), PT(game, foe)));
    }

    [Fact]
    public void Souls_of_the_Faultless_turn_combat_damage_on_the_attacking_player()
    {
        var game = Start();
        var it = Play(game, "Souls of the Faultless", "{W}{B}{B}");
        var foe = Foe(game, 3, 3);
        Assert.Equal("", Declare(game, it));
        Hit(game, foe, it, 1);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Strike(game);
        Assert.Equal(("23:17", Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData(0, 2, 0, "Battlefield")]
    [InlineData(1, 1, 1, "Battlefield")]
    [InlineData(2, 0, 2, "Graveyard")]
    public void Territorial_Aetherkite_deals_the_energy_paid_to_each_other_creature(int paid, int left, int damage, string small)
    {
        var game = Start(new Do(no: paid == 0 ? "pay" : null, number: paid));
        var (mine, foe, tiny) = (Mine(game, 4, 4), Foe(game, 4, 4), Foe(game, 2, 2, "Tiny"));
        var it = Play(game, "Territorial Aetherkite", "{4}{R}{R}");
        Assert.Equal((left, damage, damage, 0, small), (game.P0().Energy, Damage(game, mine), Damage(game, foe), Damage(game, it), Zones(game, tiny)));
        Assert.Equal("Flying,Haste", All(game, it, "Flying", "Haste"));
    }

    [Theory]
    [InlineData("", "0/0", Zone.Graveyard, "Ox")]
    [InlineData("Ox", "1/1", Zone.Battlefield, "Elk")]
    public void Putrid_Cyclops_shrinks_by_the_card_it_reveals_after_scrying(string away, string pt, Zone zone, string top)
    {
        var game = Start();
        Deck(game, "Ox:3 Elk:2");
        Say(game, "Scry", away);
        var it = Play(game, "Putrid Cyclops", "{2}{B}");
        Assert.Equal((zone, top, "1"), (In(game, it), Tops(game, 1), Scried(game)));
        if (zone != Zone.Battlefield) return;
        Assert.Equal(pt, PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("counter", "2/4", "")]
    [InlineData("Create", "1/3", "1/1 White Creature Spirit")]
    public void Sinkhole_Surveyor_loses_one_and_endures_as_it_attacks(string way, string pt, string made)
    {
        var game = Start(new Do(says: way));
        var it = Play(game, "Sinkhole Surveyor", "{1}{B}");
        Declare(game, it);
        Assert.Equal((pt, made, "19:20", true), (PT(game, it), Made(game), Lives(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Overwhelmed_Apprentice_mills_the_opponent_two_and_scries_two()
    {
        var game = Start();
        Deck(game, "Ox:3 Elk:2 Yak:1");
        Say(game, "Scry", "Ox");
        Play(game, "Overwhelmed Apprentice", "{U}");
        Assert.Equal((0, 2, "2", "Elk,Yak", "Forest,Ox"), (Buried(game), Buried(game, P1), Scried(game), Tops(game, 2), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData(true, "1", "Plains", "Gnu,Plains")]
    [InlineData(false, "", "Gnu", "Plains,Plains")]
    public void Myr_Custodian_scries_two_and_lets_the_opponent_scry_one(bool yes, string theirs, string top, string bottom)
    {
        var game = Start(null, new Do(yes: yes));
        Deck(game, "Ox:3 Elk:2 Yak:1");
        Deck(game, "Gnu:3", P1);
        Say(game, "Scry", "Elk");
        Play(game, "Myr Custodian", "{3}");
        Assert.Equal(("2", "Ox,Yak", theirs, top, bottom), (Scried(game), Tops(game, 2), Scried(game, P1), Tops(game, 1, P1), Bottoms(game, 2, P1)));
    }

    [Theory]
    [InlineData("Island", "Island", "Graveyard", "Battlefield", "Library")]
    [InlineData("Ox", "Island", "Graveyard", "Battlefield", "Graveyard")]
    [InlineData("Ox", "", "Graveyard", "Graveyard", "Graveyard")]
    public void Deeproot_Wayfinder_surveils_and_may_return_a_land_tapped(string away, string back, string forest, string island, string ox)
    {
        var game = Start();
        var it = Play(game, "Deeproot Wayfinder", "{1}{G}");
        var old = Grave(game, "Forest");
        var deck = away == "Ox" ? Deck(game, "Ox:3") : Deck(game, "Island");
        var (top, land) = (deck[0], away == "Ox" ? Grave(game, "Island") : deck[0]);
        Say(game, "Surveil", away);
        Say(game, "", back == "" ? "no" : back);
        Fight(game, [it]);
        Assert.Equal((18, "1", forest, island), (Life(game, P1), Surveiled(game), Zones(game, old), Zones(game, land)));
        if (away == "Ox") Assert.Equal(ox, Zones(game, top));
        if (back != "") Assert.True(Tapped(game, land));
    }

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    static bool Suspected(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Suspected") == true && x.ActiveIn(game.State));

    static string Keyed(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Order());

    [Theory]
    [InlineData("Lightning Bolt|P1", "", 13, "Exile,Graveyard,Graveyard", "Ox,Elk")]
    [InlineData("no", "Ox", 16, "Graveyard,Graveyard,Graveyard", "Elk,Forest")]
    public void Sword_of_Once_and_Future_surveils_two_and_casts_a_small_spell_from_the_graveyard(string cast, string away, int life, string zones, string top)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var (bolt, rot, theirs) = (Grave(game, "Lightning Bolt"), Grave(game, "Mind Rot"), Grave(game, "Lightning Bolt", P1));
        var sword = Play(game, "Sword of Once and Future", "{3}");
        Pay(game, sword, "{2}");
        Assert.Equal(("4/4", "WG"), (PT(game, mine), Open(game)));
        Deck(game, "Ox:1 Elk:2");
        Say(game, "Surveil", away);
        Say(game, "", cast);
        Pool(game, "");
        Fight(game, [mine]);
        Assert.Equal((life, zones, "2", top), (Life(game, P1), Zones(game, bolt, rot, theirs), Surveiled(game), Tops(game, 2)));
    }

    [Theory]
    [InlineData(true, "1", "FirstStrike,Saddle")]
    [InlineData(false, "", "Saddle")]
    public void Trained_Arynx_saddled_strikes_first_and_scries(bool saddled, string scried, string keyword)
    {
        var game = Start(new Do("Rider"));
        var (rider, small) = (Mine(game, 2, 2, "Rider"), Mine(game, 1, 1, "Small"));
        var it = Play(game, "Trained Arynx", "{1}{W}");
        game.Tap(rider);
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(rider));
        if (saddled) Pay(game, it);
        Declare(game, it);
        Assert.Equal((scried, keyword, "", false), (Scried(game), Keyed(game, it), Keyed(game, rider), Tapped(game, small)));
        if (!saddled) return;
        game.Emit(new CombatEnded());
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(("1", "Saddle"), (Scried(game), Keyed(game, it)));
    }

    [Theory]
    [InlineData(6, 4)]
    [InlineData(2, 2)]
    public void Gandalf_White_Rider_rallies_for_each_spell_and_may_go_fifth_from_the_top(int library, int place)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Gandalf, White Rider", "{3}{W}");
        Assert.Equal(("3/3 2/2", "", "Vigilance"), (PTs(game, it, mine), Scried(game), Keyed(game, it)));
        var late = As(game, Body("Late"), "{1}{G}");
        Assert.Equal(("4/3 3/2 2/2", "1", "2/2"), (PTs(game, it, mine, late), Scried(game), PT(game, Foe(game))));
        Turn(game, P1);
        As(game, Trick(), "{1}", by: P1);
        Assert.Equal(("3/3 2/2", "1"), (PTs(game, it, mine), Scried(game)));
        game.Emit(new LibraryShuffled(P0, [.. game.P0().Library.Take(library)]));
        Dies(game, it);
        Assert.Equal((Zone.Library, place), (In(game, it), game.P0().Library.IndexOf(it)));
    }

    [Fact]
    public void Gandalf_White_Rider_may_stay_dead()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Gandalf, White Rider");
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Burning_Prophet_grows_and_scries_for_your_noncreature_spells()
    {
        var game = Start();
        var it = Play(game, "Burning Prophet", "{1}{R}");
        As(game, Bear, "{1}{G}");
        Assert.Equal(("1/3", ""), (PT(game, it), Scried(game)));
        As(game, Trick(), "{1}");
        As(game, Trick(), "{1}");
        Assert.Equal(("3/3", "1,1"), (PT(game, it), Scried(game)));
        Turn(game, P1);
        As(game, Trick(), "{1}", by: P1);
        Assert.Equal(("1/3", "1,1"), (PT(game, it), Scried(game)));
    }

    [Fact]
    public void Syr_Ginger_hunts_a_planeswalker_grows_by_dead_artifacts_and_is_eaten_for_its_power()
    {
        var game = Start();
        ObjectId Walker(PlayerId who)
        {
            var id = Put(game, Thing("Walker", "{3}", "Planeswalker"), who);
            Count(game, id, "loyalty", 3);
            return id;
        }
        var it = Play(game, "Syr Ginger, the Meal Ender", "{2}");
        Walker(P0);
        Assert.Equal("", Keyed(game, it));
        var theirs = Walker(P1);
        Assert.Equal("Haste,Hexproof,Trample", Keyed(game, it));
        Dies(game, theirs);
        Assert.Equal("", Keyed(game, it));
        Dies(game, Stone(game, P1));
        Dies(game, Mine(game));
        game.MoveToZone(Stone(game), Zone.Exile);
        Settle(game);
        Assert.Equal(("3/1", ""), (PT(game, it), Scried(game)));
        Dies(game, Stone(game));
        Assert.Equal(("4/2", "1"), (PT(game, it), Scried(game)));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, 24, "1"), (In(game, it), Life(game), Scried(game)));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Rite")]
    public void Neva_brings_a_creature_or_enchantment_card_back_and_grows_by_dead_enchantments(string back)
    {
        var game = Start(new Do(back));
        Grave(game, Creature("Dead"));
        Grave(game, Thing("Rite", "{2}", "Enchantment"));
        Grave(game, Trick());
        var it = Play(game, "Neva, Stalked by Nightmares", "{2}{W}{B}");
        Assert.Equal((back, "Dead,Rite", "Menace"), (HandOf(game), Offer(game), Keyed(game, it)));
        Dies(game, Charm(game, P1));
        Dies(game, Stone(game));
        Assert.Equal(("2/2", ""), (PT(game, it), Scried(game)));
        Dies(game, Charm(game));
        Assert.Equal(("3/3", "1"), (PT(game, it), Scried(game)));
    }

    [Fact]
    public void Trelasarra_grows_and_scries_once_each_time_you_gain_life()
    {
        var game = Start();
        var it = Play(game, "Trelasarra, Moon Dancer", "{G}{W}");
        Gain(game, 3, P1);
        Gain(game, -1);
        Assert.Equal(("2/2", ""), (PT(game, it), Scried(game)));
        Gain(game, 3);
        Assert.Equal(("3/3", "1"), (PT(game, it), Scried(game)));
        Gain(game, 1);
        Assert.Equal(("4/4", "1,1"), (PT(game, it), Scried(game)));
    }

    [Theory]
    [InlineData("Hawkeye, Bowslinger", "{2}{W}", "Foe", "4/4", "1")]
    [InlineData("Hawkeye, Bowslinger", "{2}{W}", "P1", "3/3", "")]
    [InlineData("Tenth District Legionnaire", "{R}{W}", "Foe", "2/2", "")]
    [InlineData("Tenth District Legionnaire", "{R}{W}", "P1", "2/2", "")]
    public void Hawkeye_and_Tenth_District_Legionnaire_mind_what_your_spells_target(string name, string cost, string target, string pt, string scried)
    {
        var game = Start(new Do(target), new Do("Foe"));
        Foe(game, 1, 5);
        var it = Play(game, name, cost);
        As(game, "Lightning Bolt", "{R}");
        As(game, Trick(), "{1}");
        As(game, "Giant Growth", "{G}", by: P1);
        Assert.Equal((pt, scried, name[0] == 'H' ? "Reach,Vigilance" : "Haste"), (PT(game, it), Scried(game), Keyed(game, it)));
    }

    [Fact]
    public void Tenth_District_Legionnaire_grows_before_the_spell_that_targets_it_and_scries_without_it()
    {
        var game = Start(new Do("Tenth District Legionnaire"));
        var it = Play(game, "Tenth District Legionnaire", "{R}{W}");
        As(game, "Lightning Strike", "{1}{R}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("3/3", "1", 1), (PT(game, it), Scried(game), game.State.Stack.Count));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var second = Put(game, "Tenth District Legionnaire");
        As(game, "Lightning Bolt", "{R}", settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(second, Zone.Hand);
        Settle(game);
        Assert.Equal("1,1", Scried(game));
    }

    [Fact]
    public void Norns_Wellspring_scries_for_your_dead_and_turns_two_oil_into_a_card()
    {
        var game = Start();
        var it = Play(game, "Norn's Wellspring", "{1}{W}");
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        Assert.Equal((0, ""), (Counters(game, it, "oil"), Scried(game)));
        Dies(game, Mine(game));
        Assert.Equal((1, "1", false), (Counters(game, it, "oil"), Scried(game), Offered(game, it, "{1}")));
        Dies(game, Mine(game));
        Dies(game, Mine(game));
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, "1,1,1", 1), (Counters(game, it, "oil"), Scried(game), Hand(game)));
    }

    [Fact]
    public void Heirloom_Auntie_sheds_a_counter_for_each_other_creature_of_yours_that_dies()
    {
        var game = Start();
        var it = Play(game, "Heirloom Auntie", "{2}{B}");
        Assert.Equal(("2/2", 2), (PT(game, it), Counters(game, it, "-1/-1")));
        Dies(game, Foe(game));
        Assert.Equal(("2/2", ""), (PT(game, it), Surveiled(game)));
        Dies(game, Mine(game));
        Assert.Equal(("3/3", "1", "Forest,Mine"), (PT(game, it), Surveiled(game), GraveOf(game)));
        Dies(game, Mine(game));
        Dies(game, Mine(game));
        Assert.Equal(("4/4", "1,1,1"), (PT(game, it), Surveiled(game)));
        Dies(game, it);
        Assert.Equal("1,1,1", Surveiled(game));
    }

    [Theory]
    [InlineData(true, false, "1")]
    [InlineData(false, true, "")]
    public void SHIELD_Spy_Kit_untaps_a_lone_attacker_and_scries(bool alone, bool tapped, string scried)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var kit = Play(game, "S.H.I.E.L.D. Spy Kit", "{W}");
        Pay(game, kit, "{1}");
        Assert.Equal("3/3 2/2", PTs(game, mine, other));
        Declare(game, alone ? [mine] : [mine, other]);
        Assert.Equal((tapped, scried), (Tapped(game, mine), Scried(game)));
        if (!alone) return;
        game.Emit(new CombatEnded());
        Declare(game, other);
        Assert.Equal(("1", true), (Scried(game), Tapped(game, other)));
    }

    [Fact]
    public void Avatar_Kyoshi_earthbends_eight_and_untaps_the_land()
    {
        var game = Start(new Do("Island"));
        var it = Play(game, "Avatar Kyoshi, Earthbender", "{5}{G}{G}{G}");
        Assert.Equal("Hexproof", Keyed(game, it));
        var (land, other, theirs) = (Put(game, "Island"), Put(game, "Forest"), Put(game, "Island", P1));
        game.Tap(land);
        game.Tap(other);
        Go(game, Step.BeginCombat);
        Assert.Equal(("8/8", "Haste", false, true, "Forest,Island"), (PT(game, land), Keyed(game, land), Tapped(game, land), Tapped(game, other), Offer(game)));
        Assert.True(Now(game, land).Types.Contains("Land") && !Now(game, theirs).IsCreature);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("", 8), (Keyed(game, it), Counters(game, land)));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, false), (In(game, land), Tapped(game, land), Now(game, land).IsCreature));
    }

    [Theory]
    [InlineData("Foe", "Hand", "Ox,Yak")]
    [InlineData("no", "Battlefield", "Ox,Yak")]
    public void Dream_Eater_surveils_four_and_may_return_a_nonland_permanent(string target, string zone, string buried)
    {
        var game = Start();
        var (mine, foe, land) = (Mine(game), Foe(game), Put(game, "Plains", P1));
        Stone(game, P1);
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        Turn(game, P1);
        Say(game, "Surveil", "Ox|Yak");
        Say(game, "", target);
        var it = As(game, "Dream Eater", "{4}{U}{U}");
        Assert.Equal((zone, "4", buried, "Elk,Gnu", "Flash,Flying"), (Zones(game, foe), Surveiled(game), GraveOf(game), string.Join(",", Tops(game, 2).Split(',').Order()), Keyed(game, it)));
        if (target != "no") Assert.Equal("Foe,Stone", Offer(game));
    }

    [Fact]
    public void Roalesk_grows_another_and_proliferates_twice_when_it_dies()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, foe, "+1/+1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        var it = Play(game, "Roalesk, Apex Hybrid", "{2}{G}{G}{U}");
        Assert.Equal(("4/5 4/4", "Mine", "Flying,Trample"), (PTs(game, it, mine), Offer(game), Keyed(game, it)));
        Say(game, "", "Mine|P1");
        Dies(game, it);
        Assert.Equal(("6/6", "3/3", 3), (PT(game, mine), PT(game, foe), game.P1().Poison));
    }

    [Fact]
    public void Sword_of_Truth_and_Justice_grows_a_creature_and_proliferates()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var sword = Play(game, "Sword of Truth and Justice", "{3}");
        Pay(game, sword, "{2}");
        Assert.Equal(("4/4", "BG"), (PT(game, mine), Open(game)));
        var (other, foe) = (Mine(game, name: "Other"), Foe(game));
        Count(game, other, "charge", 1);
        Say(game, "", "Other|Mine");
        Fight(game, [mine]);
        Assert.Equal(("4/4", "4/4", 2, "2/2"), (PT(game, mine), PT(game, other), Counters(game, other, "charge"), PT(game, foe)));
    }

    [Fact]
    public void Elmar_untaps_a_creature_and_investigates_for_your_second_spell()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        game.Tap(mine);
        var it = Play(game, "Elmar, Ulvenwald Informant", "{1}{R}{G}");
        Assert.Equal((true, "", "Haste"), (Tapped(game, mine), Made(game), string.Join(",", Keyed(game, it).Split(',').Where(x => x == "Haste"))));
        As(game, Trick(), "{1}");
        Assert.Equal((false, "Colorless Artifact Clue"), (Tapped(game, mine), Made(game)));
        game.Tap(mine);
        As(game, Trick(), "{1}");
        Assert.Equal((true, 1), (Tapped(game, mine), Tokens(game).Count));
        Turn(game, P1);
        As(game, Trick(), "{1}", by: P1);
        As(game, Trick(), "{1}", by: P1);
        Assert.Equal((true, 1), (Tapped(game, mine), Tokens(game).Count));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Forest Ox:3", "yes", "3/2", "Forest", "Ox", "Forest")]
    [InlineData("Ox:3 Elk:2", "no", "4/3", "", "", "Ox")]
    [InlineData("Ox:3 Elk:2", "yes", "4/3", "", "Elk,Ox", "Forest")]
    public void Jadelight_Ranger_explores_twice(string deck, string bury, string pt, string hand, string grave, string top)
    {
        var game = Start();
        Deck(game, deck);
        Say(game, "Explore", bury);
        var it = Play(game, "Jadelight Ranger", "{1}{G}{G}");
        Assert.Equal((pt, hand, grave, top), (PT(game, it), HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Renegade_Silent_goads_one_grows_and_phases_out(bool aimed)
    {
        var game = Start(new Do("Foe", few: !aimed));
        if (!aimed) Say(game, "", "");
        var foe = Foe(game);
        var it = Play(game, "Renegade Silent", "{3}{U}");
        Turn(game, P1, Step.End);
        Assert.False(Goaded(game, foe));
        Turn(game, P0, Step.End);
        Assert.Equal((aimed, true, 1), (Goaded(game, foe), game.State.Object(it).PhasedOut, Counters(game, it)));
        Turn(game, P1);
        Assert.Equal(aimed ? "Foe" : "", Declare(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, false, "4/4"), (Goaded(game, foe), game.State.Object(it).PhasedOut, PT(game, it)));
    }

    [Fact]
    public void Nelly_Borca_suspects_one_and_goads_all_suspected()
    {
        var game = Start(new Do("Foe"));
        var (foe, second, calm) = (Foe(game), Foe(game, name: "Second"), Foe(game, name: "Calm"));
        var it = Play(game, "Nelly Borca, Impulsive Accuser", "{2}{R}{W}");
        Declare(game, it);
        Assert.Equal((true, true, "Menace", false, "Vigilance"), (Suspected(game, foe), Goaded(game, foe), Keyed(game, foe), Goaded(game, calm), Keyed(game, it)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game));
        Turn(game, P0);
        Assert.Equal((true, false), (Suspected(game, foe), Goaded(game, foe)));
        game.Emit(new Untapped(it));
        Say(game, "", "Second");
        Declare(game, it);
        Assert.Equal((true, true, false), (Goaded(game, foe), Goaded(game, second), Goaded(game, calm)));
    }

    [Theory]
    [InlineData(true, "4/4", "Trample")]
    [InlineData(false, "2/2", "")]
    public void Kitt_Kanto_taps_two_to_push_a_creature_of_the_player_in_combat(bool tap, string pt, string keyword)
    {
        var game = Start(new Do("Citizen|Aide|Foe", tap ? null : "tap"));
        var it = Play(game, "Kitt Kanto, Mayhem Diva", "{1}{R}{G}{W}");
        Assert.Equal("1/1 White Green Creature Citizen", Made(game));
        var (aide, foe) = (Mine(game, name: "Aide"), Foe(game));
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal((pt, keyword, tap, tap, tap, false), (PT(game, foe), Keyed(game, foe), Goaded(game, foe), Tapped(game, aide), Tapped(game, Tokens(game)[0].Id), Tapped(game, it)));
        if (!tap) return;
        Assert.Equal("Foe", Offer(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal("2/2", PT(game, foe));
        Say(game, "", "Kitt Kanto, Mayhem Diva|Aide");
        Go(game, Step.BeginCombat);
        Assert.Equal((true, true, true), (Tapped(game, it), Goaded(game, it), Has(game, it, "Trample")));
        Assert.Equal("Aide,Citizen,Kitt Kanto, Mayhem Diva", Offer(game));
    }

    [Fact]
    public void Kros_shields_an_enemy_taps_and_goads_it()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Kros, Defense Contractor", "{1}{G}{W}{U}");
        Count(game, other, "+1/+1", 1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, true, true, "Trample", false), (Counters(game, foe, "shield"), Tapped(game, foe), Goaded(game, foe), Keyed(game, foe), Goaded(game, mine)));
        Assert.Equal("Foe,Other", Offer(game));
        Assert.False(Goaded(game, other));
        Turn(game, P1, Step.Untap, Step.Main1);
        Assert.Equal(("Foe", "Trample"), (Declare(game), Keyed(game, foe)));
        Say(game, "", "no");
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, ""), (Goaded(game, foe), Keyed(game, foe)));
    }

    [Fact]
    public void Seasoned_Dungeoneer_takes_the_initiative_and_covers_an_attacker_of_the_party()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, type: "Human Rogue"), Mine(game, name: "Other"), Foe(game));
        Mine(game, name: "Home", type: "Cleric");
        var it = Play(game, "Seasoned Dungeoneer", "{3}{W}");
        Assert.Equal(P0, game.State.Initiative);
        Deck(game, "Ox:3");
        Declare(game, mine, other, it);
        Assert.Equal("Mine,Seasoned Dungeoneer", Offer(game, "target"));
        Assert.Equal(("3/3", "3/4", "Ox"), (PT(game, mine), PT(game, it), GraveOf(game)));
        Assert.Equal("", Blocks(game, (foe, mine)));
        Assert.Equal("Foe", Blocks(game, (foe, other)));
    }

    [Fact]
    public void Bhaal_grows_and_goads_for_your_nontoken_dead_and_cant_be_destroyed_at_half_life()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Bhaal, Lord of Murder", "{2}{B}{R}{G}");
        As(game, "Dragon Fodder", "{1}{R}");
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Foe(game, name: "Second"));
        Assert.Equal(("2/2", false), (PT(game, foe), Goaded(game, foe)));
        Dies(game, Mine(game));
        Assert.Equal(("3/3", true, "4/4"), (PT(game, foe), Goaded(game, foe), PT(game, it)));
        Gain(game, -9);
        Assert.Equal((11, ""), (Life(game), Keyed(game, it)));
        Gain(game, -1);
        Assert.Equal("Indestructible", Keyed(game, it));
        Gain(game, 1);
        Dies(game, it);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Oceanus_Dragon_taps_and_goads_an_enemy()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Oceanus Dragon", "{4}{U}{U}");
        Assert.Equal((true, true, "Foe", "Flying"), (Tapped(game, foe), Goaded(game, foe), Offer(game), Keyed(game, it)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe", Declare(game));
        Turn(game, P0);
        Assert.Equal((false, false), (Goaded(game, foe), Goaded(game, mine)));
    }

    [Fact]
    public void Rocco_lets_each_player_play_the_card_they_exiled_until_your_next_end_step()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Rocco, Street Chef", "{R}{G}{W}");
        var forest = game.P0().Library[0];
        var gnu = Deck(game, "Gnu:1:Sorcery", P1)[0];
        Go(game, Step.End);
        Assert.Equal(("Forest", "Gnu", "2/2"), (ExileOf(game), ExileOf(game, P1), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal((false, false, true), (Playable(game, gnu, "{1}"), Playable(game, forest), Playable(game, gnu, "{1}", P1)));
        Assert.False(Playable(game, gnu, "", P1));
        As(game, gnu, "{1}", by: P1);
        Assert.Equal(("3/3", "Colorless Artifact Food", ""), (PT(game, mine), Made(game), Made(game, P1)));
        As(game, Trick(), "{1}", by: P1);
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, mine));
        Land(game, forest);
        Assert.Equal(("4/4", 2, Zone.Battlefield), (PT(game, mine), Tokens(game).Count, In(game, forest)));
        var ox = Deck(game, "Ox:3")[0];
        Go(game, Step.End);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Playable(game, ox, "{3}"));
        Go(game, Step.End);
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal((false, Zone.Exile), (Playable(game, ox, "{3}"), In(game, ox)));
    }

    [Fact]
    public void Hydro_Man_grows_by_blue_spells_and_is_a_land_from_your_end_step_to_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Hydro-Man, Fluid Felon", "{U}{U}");
        As(game, Trick("{1}{R}"), "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        As(game, Trick("{1}{U}", "Instant"), "{1}{U}");
        Assert.Equal("3/3", PT(game, it));
        game.Tap(it);
        Go(game, Step.End);
        Assert.Equal((false, "Blue Land", "U"), (Tapped(game, it), Looks(game, it), TapsFor(game, it)));
        Turn(game, P1);
        As(game, Trick("{1}{U}", "Instant"), "{1}{U}");
        Assert.Equal(("Blue Land", "U"), (Looks(game, it), TapsFor(game, it)));
        Turn(game, P0);
        Assert.Equal(("2/2 Blue Creature Elemental Villain", ""), (Looks(game, it), TapsFor(game, it)));
        Turn(game, P1, Step.End);
        Assert.True(Now(game, it).IsCreature);
    }

    [Fact]
    public void Warkite_Marauder_leaves_a_defender_without_abilities_at_0_1()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5, keywords: "Flying Deathtouch");
        Mine(game);
        var it = Play(game, "Warkite Marauder", "{1}{U}");
        Count(game, foe, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal(("1/2", "", "Foe", "Flying"), (PT(game, foe), Keyed(game, foe), Offer(game), Keyed(game, it)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P1);
        Assert.Equal(("6/6", "Deathtouch,Flying"), (PT(game, foe), Keyed(game, foe)));
    }

    [Theory]
    [InlineData("Mine|Foe", "3/3", 2, "Graveyard")]
    [InlineData("Mine", "3/3", 0, "Battlefield")]
    public void Invasion_of_Muraganda_grows_one_to_fight_and_turns_into_the_Primordial_Plasm(string targets, string pt, int damage, string foes)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Say(game, "", targets);
        var it = Play(game, "Invasion of Muraganda // Primordial Plasm", "{4}{G}");
        Assert.Equal((pt, damage, foes), (PT(game, mine), Damage(game, mine), Zones(game, foe)));
        game.DealDamage(mine, TargetRef.Of(it), Counters(game, it, "defense"), true);
        Settle(game);
        Assert.Equal("4/4 Green Creature Ooze", Looks(game, it));
        var flier = Foe(game, name: "Flier", keywords: "Flying");
        Say(game, "", "Flier");
        Go(game, Step.BeginCombat);
        Assert.Equal(("4/4", "", "4/4"), (PT(game, flier), Keyed(game, flier), PT(game, it)));
        Assert.DoesNotContain("Plasm", Offer(game));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("2/2", "Flying"), (PT(game, flier), Keyed(game, flier)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Barrow_Blade_strips_what_fights_its_bearer(bool attacking)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, keywords: "Vigilance"), Mine(game, name: "Other"));
        var (foe, second, free) = (Foe(game, 1, 1, keywords: "Deathtouch"), Foe(game, 1, 1, "Second", keywords: "Deathtouch"), Foe(game, 1, 1, "Free", keywords: "Deathtouch"));
        var blade = Play(game, "Barrow-Blade", "{1}");
        Pay(game, blade, "{1}");
        Assert.Equal("3/3", PT(game, mine));
        if (attacking)
        {
            Declare(game, mine, other);
            Blocks(game, (foe, mine), (second, mine), (free, other));
            Assert.Equal(("", "", "Deathtouch", "Vigilance"), (Keyed(game, foe), Keyed(game, second), Keyed(game, free), Keyed(game, mine)));
            Strike(game);
            Assert.Equal("Battlefield,Graveyard", Zones(game, mine, other));
            return;
        }
        Turn(game, P1);
        Declare(game, foe, second);
        Blocks(game, (mine, foe));
        Assert.Equal(("", "Deathtouch", "Vigilance"), (Keyed(game, foe), Keyed(game, second), Keyed(game, mine)));
        Turn(game, P0);
        Assert.Equal("Deathtouch", Keyed(game, foe));
    }

    [Fact]
    public void Fallen_Shinobi_comes_by_ninjutsu_and_plays_the_top_two_cards_for_nothing()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Held(game, "Fallen Shinobi");
        var ids = Deck(game, "Plains Ox:3 Gnu:2", P1);
        Declare(game, mine);
        Blocks(game);
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal(("Battlefield,Hand", true, true), (Zones(game, it, mine), Tapped(game, it), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal((15, "Ox,Plains", "Gnu"), (Life(game, P1), ExileOf(game, P1), Tops(game, 1, P1)));
        game.Emit(new StepBegan(Step.Main2, P0));
        Land(game, ids[0]);
        As(game, ids[1], "");
        Assert.Equal((1, 1), (On(game, "Plains"), On(game, "Ox")));
    }

    [Fact]
    public void Fallen_Shinobi_leaves_what_isnt_played_this_turn_in_exile()
    {
        var game = Start();
        var it = Play(game, "Fallen Shinobi", "{3}{U}{B}");
        var ox = Deck(game, "Ox:3 Gnu:2", P1)[0];
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(Zone.Library, In(game, ox));
        Hit(game, it, P1, 5);
        Assert.True(Playable(game, ox));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, Zone.Exile), (Playable(game, ox, "{3}"), In(game, ox)));
    }

    [Theory]
    [InlineData("Creature", "Otter", 1)]
    [InlineData("Creature", "Bear", 0)]
    [InlineData("Sorcery", "", 1)]
    public void Harnesser_of_Storms_exiles_a_card_once_a_turn_for_a_noncreature_or_Otter_spell(string type, string kind, int exiled)
    {
        var game = Start();
        Play(game, "Harnesser of Storms", "{2}{R}");
        CardDefinition Spell() => type == "Creature" ? Creature("Spell", type: kind, cost: "{1}") : Trick();
        var ids = Deck(game, "Ox:3 Elk:2");
        As(game, Spell(), "{1}");
        Assert.Equal(exiled, game.P0().Exile.Count);
        if (exiled == 0) return;
        Assert.Equal((true, false), (Playable(game, ids[0], "{3}"), Playable(game, ids[0], "{2}")));
        As(game, Spell(), "{1}");
        Assert.Single(game.P0().Exile);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, ids[0], "{3}"));
        As(game, Spell(), "{1}");
        Assert.Equal("Elk,Ox", ExileOf(game));
    }

    [Fact]
    public void Harnesser_of_Storms_need_not_exile()
    {
        var game = Start(new Do(no: "exile"));
        Play(game, "Harnesser of Storms", "{2}{R}");
        As(game, Trick(), "{1}");
        Assert.Equal((0, 40), (game.P0().Exile.Count, Library(game)));
    }

    [Fact]
    public void Thada_Adel_steals_an_artifact_card_for_the_turn()
    {
        var game = Start(new Do("Rock"));
        var foe = Foe(game);
        var it = Play(game, "Thada Adel, Acquisitor", "{1}{U}{U}");
        var (rock, ox) = (Put(game, Thing("Rock", "{2}", "Artifact"), P1, Zone.Library), Put(game, Creature("Ox"), P1, Zone.Library));
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Put(game, "Island", P1);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        var shuffles = game.Log.OfType<LibraryShuffled>().Count();
        Strike(game);
        Assert.Equal((18, "Rock", "Rock", true), (Life(game, P1), ExileOf(game, P1), Offer(game, "Search"), game.Log.OfType<LibraryShuffled>().Count() > shuffles));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal((false, true), (Playable(game, rock, "{1}"), Playable(game, rock, "{2}")));
        As(game, rock, "{2}");
        Assert.Equal((1, Zone.Library), (On(game, "Rock"), In(game, ox)));
    }

    [Fact]
    public void Thada_Adel_leaves_the_card_in_exile_when_the_turn_ends()
    {
        var game = Start(new Do("Rock"));
        var it = Play(game, "Thada Adel, Acquisitor", "{1}{U}{U}");
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1, Zone.Library);
        Fight(game, [it]);
        Turn(game, P1);
        Assert.False(Playable(game, rock, "{2}", P1));
        Turn(game, P0);
        Assert.Equal((false, Zone.Exile), (Playable(game, rock, "{2}"), In(game, rock)));
    }

    [Fact]
    public void Scuttling_Sentinel_grows_another_into_a_blue_Crab_with_hexproof()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        Turn(game, P1);
        var it = As(game, "Scuttling Sentinel", "{1}{G}{U}");
        Assert.Equal(("3/3 Blue Creature Bear Crab", "Hexproof", "Mine"), (Looks(game, mine), Keyed(game, mine), Offer(game)));
        Assert.Equal(("Flash,Vigilance", "3/2"), (Keyed(game, it), PT(game, it)));
        Turn(game, P0);
        Assert.Equal(("3/3 Green Creature Bear", ""), (Looks(game, mine), Keyed(game, mine)));
    }

    [Theory]
    [InlineData("hand", "Colorless Artifact Treasure")]
    [InlineData("battlefield", "Colorless Artifact Treasure")]
    [InlineData("none", "")]
    [InlineData("no", "")]
    public void Sarkhan_Dragon_Ascendant_beholds_a_Dragon_for_a_Treasure(string where, string made)
    {
        var game = Start(new Do(yes: where != "no"));
        var drake = Creature("Drake", type: "Dragon");
        if (where is "hand" or "no") Held(game, drake);
        if (where == "battlefield") Put(game, drake, P0);
        Held(game, Bear);
        Put(game, drake, P1);
        Play(game, "Sarkhan, Dragon Ascendant", "{1}{R}");
        Assert.Equal((made, where == "battlefield" ? 1 : where == "none" ? 1 : 2), (Made(game), Hand(game)));
    }

    [Fact]
    public void Sarkhan_Dragon_Ascendant_grows_into_a_flying_Dragon_with_each_of_yours()
    {
        var game = Start();
        var it = Play(game, "Sarkhan, Dragon Ascendant", "{1}{R}");
        Come(game, Creature("Drake", type: "Dragon"), P1);
        Come(game, Bear);
        Assert.Equal(("2/2 Red Creature Druid Human", ""), (Looks(game, it), Keyed(game, it)));
        Come(game, Creature("Drake", type: "Dragon"));
        Assert.Equal(("3/3 Red Creature Dragon Druid Human", "Flying"), (Looks(game, it), Keyed(game, it)));
        Turn(game, P1);
        Assert.Equal(("3/3 Red Creature Druid Human", ""), (Looks(game, it), Keyed(game, it)));
    }

    [Fact]
    public void Taranika_untaps_another_and_makes_it_an_indestructible_4_4()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, 1, 1), Mine(game, name: "Other"));
        Foe(game);
        Count(game, mine, "+1/+1", 1);
        game.Tap(mine);
        var it = Play(game, "Taranika, Akroan Veteran", "{1}{W}{W}");
        Declare(game, it);
        Assert.Equal((false, "5/5", "Indestructible", "Mine,Other", "Vigilance", "2/2"), (Tapped(game, mine), PT(game, mine), Keyed(game, mine), Offer(game), Keyed(game, it), PT(game, other)));
        Turn(game, P1);
        Assert.Equal(("2/2", ""), (PT(game, mine), Keyed(game, mine)));
    }

    [Theory]
    [InlineData(2, 2, "Elk,Yak", "Gnu,Ox", "Roc")]
    [InlineData(1, 0, "Ox", "Forest,Forest", "Elk")]
    [InlineData(0, 0, "", "Forest,Forest", "Ox")]
    public void Sinuous_Benthisaur_digs_as_deep_as_your_Caves(int here, int buried, string hand, string bottom, string top)
    {
        var game = Start(new Do("Elk|Yak"));
        var cave = Thing("Cave", "", "Land") with { Subtypes = ["Cave"] };
        for (var i = 0; i < here; i++) Put(game, cave, P0);
        for (var i = 0; i < buried; i++) Grave(game, cave);
        Put(game, cave, P1);
        Grave(game, cave, P1);
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4 Roc:5");
        Play(game, "Sinuous Benthisaur", "{5}{U}");
        Assert.Equal((hand, bottom, top), (HandOf(game), Bottoms(game, 2), Tops(game, 1)));
    }

    [Fact]
    public void Ovika_makes_hasty_Goblins_by_the_mana_value_of_your_noncreature_spells()
    {
        var game = Start(null, new Do("Ovika, Enigma Goliath"));
        var it = Play(game, "Ovika, Enigma Goliath", "{5}{U}{R}");
        As(game, Bear, "{1}{G}");
        Assert.Equal("", Made(game));
        As(game, Trick("{2}{R}"), "{2}{R}");
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 Red Creature Goblin Phyrexian", 3)), 3), (Made(game), Tokens(game).Count(x => Has(game, x.Id, "Haste"))));
        Turn(game, P1);
        Assert.Equal(0, Tokens(game).Count(x => Has(game, x.Id, "Haste")));
        As(game, Trick(), "{1}", by: P1);
        Assert.Equal(3, Tokens(game).Count);
        As(game, Held(game, "Murder", P1), "{1}{B}{B}{3}", by: P1, settle: false, left: 3);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 17), (In(game, it), Life(game, P1)));
    }

    [Fact]
    public void Ovika_is_warded_by_mana_and_life()
    {
        var game = Start(null, new Do("Ovika, Enigma Goliath"));
        var it = Put(game, "Ovika, Enigma Goliath");
        Turn(game, P1);
        As(game, Held(game, "Murder", P1), "{1}{B}{B}{2}", by: P1, left: 2);
        Assert.Equal((Zone.Battlefield, 20, "Flying"), (In(game, it), Life(game, P1), string.Join(",", Keyed(game, it).Split(',').Where(x => x == "Flying"))));
    }

    [Fact]
    public void Infernal_Genesis_mills_each_player_a_card_for_as_many_Minions()
    {
        var game = Start();
        Play(game, "Infernal Genesis", "{4}{B}{B}");
        Deck(game, "Ox:3 Forest");
        Deck(game, "Elk:2", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("", "1/1 Black Creature Minion, 1/1 Black Creature Minion", "Elk", ""), (Made(game), Made(game, P1), GraveOf(game, P1), GraveOf(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 2), (Tokens(game).Count, Tokens(game, P1).Count));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 2), (Tokens(game).Count, Buried(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Necrosynthesis_feeds_on_the_dead_and_digs_by_the_last_power(bool mine)
    {
        var game = Start(new Do("Worn|Yak"));
        var worn = Put(game, Creature("Worn", 1, 1), mine ? P0 : P1);
        Play(game, "Necrosynthesis", "{1}{B}");
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        Assert.Equal("3/3", PT(game, worn));
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        Dies(game, worn);
        Assert.Equal(("Yak", "Elk,Ox", "Gnu"), (HandOf(game), Bottoms(game, 2), Tops(game, 1)));
    }

    [Theory]
    [InlineData(true, 23, 3)]
    [InlineData(false, 20, 0)]
    public void Disciple_of_Bolas_trades_another_creature_for_life_and_cards(bool other, int life, int hand)
    {
        var game = Start(new Do("Mine"));
        var mine = other ? Mine(game, 2, 2) : default;
        if (other) Count(game, mine, "+1/+1", 1);
        Foe(game);
        var it = Play(game, "Disciple of Bolas", "{3}{B}");
        Assert.Equal((life, hand, Zone.Battlefield, other ? 1 : 0), (Life(game), Hand(game), In(game, it), Buried(game)));
    }

    [Fact]
    public void Obuun_wakes_a_land_as_big_as_itself_and_grows_one_for_each_land()
    {
        var game = Start(new Do("Obuun, Mul Daya Ancestor"));
        var it = Play(game, "Obuun, Mul Daya Ancestor", "{1}{R}{G}{W}");
        var land = PlayLand(game, "Forest");
        Assert.Equal("4/4", PT(game, it));
        Say(game, "", "Forest");
        Go(game, Step.BeginCombat);
        Assert.Equal(("4/4 Colorless Creature Land Elemental Forest", "Haste,Trample", "G"), (Looks(game, land), Keyed(game, land), TapsFor(game, land)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("4/4", PT(game, land));
        Turn(game, P1, Step.BeginCombat);
        Assert.False(Now(game, land).IsCreature);
        Say(game, "", "");
        Turn(game, P0, Step.BeginCombat);
        Assert.False(Now(game, land).IsCreature);
    }

    [Fact]
    public void Halana_and_Alena_grow_another_by_their_power_and_hasten_it()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Halana and Alena, Partners", "{2}{R}{G}");
        Go(game, Step.BeginCombat);
        Assert.Equal(("4/4", 2, "Haste", "Mine", "FirstStrike,Reach"), (PT(game, mine), Counters(game, mine), Keyed(game, mine), Offer(game), Keyed(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("4/4", ""), (PT(game, mine), Keyed(game, mine)));
        Count(game, it, "+1/+1", 1);
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("7/7", PT(game, mine));
    }

    [Fact]
    public void Stirring_Honormancer_digs_as_deep_as_your_creatures_are_many()
    {
        var game = Start(new Do("Elk"));
        Mine(game);
        Mine(game);
        Foe(game);
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        As(game, "Stirring Honormancer", "{2}{W}{W}{B}");
        Assert.Equal(("Elk", "Ox,Yak", "Gnu"), (HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Fact]
    public void Kyoshi_Island_Plaza_fetches_basic_lands_for_your_Shrines()
    {
        var game = Start(new Do("Island"));
        var shrine = Thing("Shrine", "{1}", "Enchantment") with { Subtypes = ["Shrine"] };
        for (var i = 0; i < 4; i++) Put(game, "Island", P0, Zone.Library);
        Put(game, shrine, P0);
        Put(game, shrine, P1);
        Play(game, "Kyoshi Island Plaza", "{3}{G}");
        Assert.Equal((2, 0), (On(game, "Island"), On(game, "Forest")));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Island"), x => Assert.True(x.Tapped));
        Come(game, shrine, P1);
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Assert.Equal(2, On(game, "Island"));
        Come(game, shrine);
        Assert.Equal((3, 3), (On(game, "Island"), game.State.Battlefield.Count(x => x.Card.Name == "Island" && x.Tapped)));
    }

    [Theory]
    [InlineData("Mine", 18, "3/3", "3/3")]
    [InlineData("Thundering Raiju", 19, "4/4", "2/2")]
    public void Thundering_Raiju_grows_one_and_hurts_by_your_other_modified_creatures(string target, int life, string it, string mine)
    {
        var game = Start(new Do(target));
        var (bear, worn, foe) = (Mine(game), Mine(game, name: "Worn"), Foe(game));
        Wear(game, "Barrow-Blade", worn);
        Count(game, foe, "+1/+1", 1);
        var raiju = Play(game, "Thundering Raiju", "{2}{R}{R}");
        Declare(game, raiju);
        Assert.Equal((life, 20, it, mine, "Haste"), (Life(game, P1), Life(game), PT(game, raiju), PT(game, bear), Keyed(game, raiju)));
    }

    [Fact]
    public void Descent_into_Avernus_gives_each_player_Treasures_and_damage_that_mount()
    {
        var game = Start();
        var it = Play(game, "Descent into Avernus", "{2}{R}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:20", 0), (Lives(game), Counters(game, it, "descent")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("18:18", 2, 2, 2), (Lives(game), Counters(game, it, "descent"), On(game, "Treasure"), On(game, "Treasure", P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("14:14", 4, 6, 6), (Lives(game), Counters(game, it, "descent"), On(game, "Treasure"), On(game, "Treasure", P1)));
    }

    [Theory]
    [InlineData("P1", "3/3 Black Creature Army Orc")]
    [InlineData("P0", "2/2 Black Creature Army Orc")]
    public void The_Mouth_of_Sauron_amasses_Orcs_by_the_spells_in_the_graveyard_it_mills_into(string who, string made)
    {
        var game = Start(new Do(who));
        Deck(game, "Rune:1:Sorcery Ox:2 Spark:1:Instant");
        Deck(game, "Rune:1:Sorcery Spark:1:Instant Ox:2", P1);
        Grave(game, Trick(), P1);
        Play(game, "The Mouth of Sauron", "{3}{U}{B}");
        Assert.Equal((made, who == "P0" ? 3 : 0, who == "P1" ? 4 : 1), (Made(game), Buried(game), Buried(game, P1)));
    }

    [Fact]
    public void Blight_Titan_mills_two_and_incubates_by_the_creature_cards_buried()
    {
        var game = Start();
        Grave(game, Creature("Old"));
        Deck(game, "Ox:3 Forest Elk:1 Yak:2");
        var it = Play(game, "Blight Titan", "{4}{B}{B}");
        var egg = Tokens(game).Single().Id;
        Assert.Equal((3, "Colorless Artifact Incubator", 2, "Deathtouch"), (Buried(game), Looks(game, egg), Counters(game, egg), Keyed(game, it)));
        Pay(game, egg, "{2}");
        Assert.Equal("2/2 Colorless Artifact Creature Phyrexian", Looks(game, egg));
        Declare(game, it);
        Assert.Equal((5, 2, 4), (Buried(game), Tokens(game).Count, Counters(game, Tokens(game).Single(x => x.Id != egg).Id)));
    }

    [Fact]
    public void Savanti_Romero_draws_and_pays_for_every_counter_on_it()
    {
        var game = Start();
        var it = Play(game, "Savanti Romero, Time's Exile", "{3}{B}{B}");
        Count(game, it, "charge", 1);
        Go(game, Step.BeginCombat);
        Assert.Equal(("5/5", 2, "18:20", "Trample"), (PT(game, it), Hand(game), Lives(game), Keyed(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((2, "18:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Jolrael_wakes_a_land_by_your_hand_and_draws_as_land_creatures_strike()
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Jolrael, Voice of Zhalfir", "{2}{G}{U}");
        var land = Put(game, "Forest");
        Held(game, Bear);
        Held(game, Bear);
        Go(game, Step.BeginCombat);
        Assert.Equal(("2/2 Blue Green Creature Land Bird Forest", "Flying,Haste", "G"), (Looks(game, land), Keyed(game, land), TapsFor(game, land)));
        Held(game, Bear);
        Assert.Equal("2/2", PT(game, land));
        Fight(game, [land, it]);
        Assert.Equal(("3/3", 14, 4), (PT(game, land), Life(game, P1), Hand(game)));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
    }

    [Fact]
    public void Florian_digs_by_the_life_lost_this_turn_and_plays_the_card_it_exiles()
    {
        var game = Start(new Do("Yak"));
        var it = Play(game, "Florian, Voldaren Scion", "{1}{B}{R}");
        var ids = Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4 Roc:5");
        Gain(game, -2);
        Gain(game, 5, P1);
        Fight(game, [it]);
        Go(game, Step.Main2);
        Assert.Equal(("Yak", "Gnu", "Elk,Ox", "FirstStrike"), (ExileOf(game), Tops(game, 1), Bottoms(game, 2), Keyed(game, it)));
        Assert.Equal((false, true), (Playable(game, ids[2]), Playable(game, ids[2], "{1}")));
        Turn(game, P1, Step.Main2);
        Assert.Equal("Yak", ExileOf(game));
        Turn(game, P0);
        Assert.Equal((false, "Yak"), (Playable(game, ids[2], "{1}"), ExileOf(game)));
        Go(game, Step.Main2);
        Assert.Equal(("Yak", "Gnu"), (ExileOf(game), Tops(game, 1)));
    }

    [Fact]
    public void Siegfried_mills_three_and_grows_by_twice_the_creature_cards()
    {
        var game = Start();
        Grave(game, Creature("Old"));
        Grave(game, Creature("Old"), P1);
        Deck(game, "Ox:3 Forest Elk:1");
        var it = Play(game, "Siegfried, Famed Swordsman", "{3}{B}");
        Assert.Equal(("8/8", 4, "Menace"), (PT(game, it), Buried(game), Keyed(game, it)));
    }

    [Theory]
    [InlineData("down", "Ox", "Elk,Yak")]
    [InlineData("Elk", "Elk,Yak", "Ox")]
    public void Atris_lets_an_opponent_split_three_cards_and_you_take_a_pile(string pile, string hand, string grave)
    {
        var game = Start(new Do(says: pile), new Do("Ox"));
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        var it = Play(game, "Atris, Oracle of Half-Truths", "{2}{U}{B}");
        Assert.Equal((hand, grave, "Gnu", "Menace"), (HandOf(game), GraveOf(game), Tops(game, 1), Keyed(game, it)));
    }

    [Theory]
    [InlineData(false, true, "Elk", "Ox,Plains")]
    [InlineData(false, false, "Ox", "Plains,Plains")]
    [InlineData(true, true, "Ox", "Plains,Plains")]
    public void Coral_Fighters_unblocked_may_sink_the_defenders_top_card(bool blocked, bool sink, string top, string bottom)
    {
        var game = Start(new Do(yes: sink));
        var it = Play(game, "Coral Fighters", "{1}{U}");
        var foe = Foe(game);
        Deck(game, "Ox:3 Elk:2", P1);
        Declare(game, it);
        Blocks(game, blocked ? [(foe, it)] : []);
        Assert.Equal((top, bottom, "Forest"), (Tops(game, 1, P1), Bottoms(game, 2, P1), Tops(game, 1)));
    }

    [Theory]
    [InlineData("P1", true, "", "Gnu")]
    [InlineData("P1", false, "", "")]
    [InlineData("P0", true, "Ox", "")]
    public void Draugr_Thought_Thief_may_bury_a_players_top_card(string who, bool bury, string mine, string theirs)
    {
        var game = Start(new Do(who, yes: bury));
        Deck(game, "Ox:3");
        Deck(game, "Gnu:4", P1);
        Play(game, "Draugr Thought-Thief", "{2}{U}");
        Assert.Equal((mine, theirs), (GraveOf(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Polygraph_Orb_keeps_two_of_four_for_two_life()
    {
        var game = Start(new Do("Elk|Gnu"));
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4 Roc:5");
        Play(game, "Polygraph Orb", "{4}{B}");
        Assert.Equal(("Elk,Gnu", "Ox,Yak", "Roc", "18:20"), (HandOf(game), GraveOf(game), Tops(game, 1), Lives(game)));
    }

    [Theory]
    [InlineData("discard", 20, "Hand,Battlefield,Graveyard")]
    [InlineData("sacrifice", 20, "Hand,Graveyard,Hand")]
    [InlineData("none", 17, "Hand,Battlefield,Hand")]
    [InlineData("empty", 17, "")]
    public void Polygraph_Orb_collects_evidence_to_cost_an_opponent_three_life_a_card_or_a_creature(string way, int life, string zones)
    {
        var game = Start(null, new Do(says: way, yes: way != "none"));
        var it = Put(game, "Polygraph Orb");
        ObjectId[] ids = way == "empty" ? [] : [Held(game, Bear), Foe(game), Held(game, Trick(), P1)];
        Mine(game);
        Grave(game, Creature("Two", cost: "{2}"));
        Assert.False(Offered(game, it, "{2}"));
        Grave(game, Creature("One", cost: "{1}"));
        Pay(game, it, "{2}{T}");
        Assert.Equal((life, zones, "One,Two", 1), (Life(game, P1), Zones(game, ids), ExileOf(game), On(game, "Mine")));
    }

    [Fact]
    public void Planetarium_casts_the_top_card_for_nothing_once_a_turn_after_scrying_or_surveilling()
    {
        var game = Start();
        var it = Play(game, "Planetarium of Wan Shi Tong", "{6}");
        var ids = Deck(game, "Sink:9 Keep:9 Ox:3 Elk:2 Yak:1");
        Say(game, "Scry", "Sink|Keep");
        Say(game, "Surveil", "");
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Battlefield, "Elk", "2"), (In(game, ids[2]), Tops(game, 1), Scried(game)));
        As(game, "Opt", "{U}");
        Assert.Equal((Zone.Hand, "Yak"), (In(game, ids[3]), Tops(game, 1)));
        Turn(game, P1);
        As(game, "Opt", "{U}", by: P1);
        Assert.Equal(Zone.Library, In(game, ids[4]));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}");
        Assert.Equal(Zone.Battlefield, In(game, ids[4]));
    }

    [Fact]
    public void Planetarium_declined_may_still_cast_later_in_the_turn()
    {
        var game = Start(new Do(no: "cast"));
        var it = Put(game, "Planetarium of Wan Shi Tong");
        var ox = Deck(game, "Ox:3 Elk:2")[0];
        Say(game, "Scry", "");
        Pay(game, it, "{1}{T}");
        Assert.Equal(Zone.Library, In(game, ox));
        Say(game, "cast", "yes");
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}");
        Assert.Equal(Zone.Battlefield, In(game, ox));
    }

    [Theory]
    [InlineData("Codecracker Hound", "{2}{U}")]
    [InlineData("Sibsig Appraiser", "{2}{U}")]
    public void Codecracker_Hound_and_Sibsig_Appraiser_keep_one_of_two_and_bury_the_other(string name, string cost)
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Ox:3 Elk:2 Yak:1");
        var it = Play(game, name, cost);
        Assert.Equal(("Elk", "Ox", "Yak", "2/1"), (HandOf(game), GraveOf(game), Tops(game, 1), PT(game, it)));
    }

    [Fact]
    public void Codecracker_Hound_warped_is_exiled_at_the_end_and_cast_again_later()
    {
        var game = Start();
        var it = As(game, "Codecracker Hound", "{2}{U}", "with warp");
        Assert.Equal((Zone.Battlefield, 1, 1), (In(game, it), Hand(game), Buried(game)));
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P1);
        Turn(game, P0);
        As(game, it, "{2}{U}");
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Battlefield, 2, 2), (In(game, it), Hand(game), Buried(game)));
    }

    [Fact]
    public void Faerie_Snoop_unmasked_keeps_one_of_two()
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Ox:3 Elk:2 Yak:1");
        var open = Play(game, "Faerie Snoop", "{1}{U}{B}");
        Assert.Equal(("1/4", "Disguise,Flying", 0), (PT(game, open), Keyed(game, open), Hand(game)));
        var it = As(game, "Faerie Snoop", "{3}", "face down");
        Assert.Equal("2/2", PT(game, it));
        Pool(game, "{1}{U}{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal(("1/4", 0, "Elk", "Ox", "Yak"), (PT(game, it), game.P0().Pool.Total, HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Fact]
    public void Dragonlord_Ojutai_hides_while_untapped_and_keeps_one_of_three_when_it_strikes()
    {
        var game = Start(new Do("Elk"));
        var it = Play(game, "Dragonlord Ojutai", "{3}{W}{U}");
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        Assert.Equal("Flying,Hexproof", Keyed(game, it));
        Declare(game, it);
        Assert.Equal("Flying", Keyed(game, it));
        Strike(game);
        Assert.Equal(("Elk", "Ox,Yak", "Gnu", 0), (HandOf(game), Bottoms(game, 2), Tops(game, 1), Buried(game)));
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Interdisciplinary_Mascot_is_convoked_warded_and_keeps_one_of_four()
    {
        var game = Start(new Do("Elk"), new Do("Interdisciplinary Mascot"));
        for (var i = 0; i < 2; i++) Mine(game, cost: "{U}");
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4 Roc:5");
        var it = Held(game, "Interdisciplinary Mascot");
        Assert.Equal((false, true), (For(game, it, "{5}"), For(game, it, "{6}")));
        As(game, it, "{6}");
        Assert.Equal(("Elk", "Ox,Yak", "Roc", 2), (HandOf(game), string.Join(",", Bottoms(game, 3).Split(',').Where(x => x != "Gnu")), Tops(game, 1), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P1);
        As(game, Held(game, "Murder", P1), "{1}{B}{B}{2}", by: P1, left: 2);
        Assert.Equal(Zone.Battlefield, In(game, it));
        As(game, Held(game, "Murder", P1), "{1}{B}{B}{3}", by: P1, left: 3, settle: false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Sea_Gate_Oracle_keeps_one_of_two_and_sinks_the_other()
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Ox:3 Elk:2 Yak:1");
        Play(game, "Sea Gate Oracle", "{2}{U}");
        Assert.Equal(("Elk", 0, "Yak", "Forest,Ox"), (HandOf(game), Buried(game), Tops(game, 1), Bottoms(game, 2)));
    }

    [Fact]
    public void Warlock_Class_drains_for_the_dead_digs_and_doubles_the_life_lost()
    {
        var game = Start(new Do("Elk"));
        var it = Play(game, "Warlock Class", "{B}");
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0);
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Go(game, Step.End);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P0);
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        Assert.False(Offered(game, it, "{6}{B}", "level 3"));
        Pay(game, it, "{1}{B}", "level 2");
        Assert.Equal(("Elk", "Mine,Ox,Yak", "Gnu"), (HandOf(game), GraveOf(game), Tops(game, 1)));
        Pay(game, it, "{6}{B}", "level 3");
        Gain(game, -3, P1);
        Gain(game, 1, P1);
        Gain(game, -5);
        Go(game, Step.End);
        Assert.Equal("15:14", Lives(game));
        Turn(game, P1);
        Gain(game, -3, P1);
        Go(game, Step.End);
        Assert.Equal("15:11", Lives(game));
    }

    [Fact]
    public void Talas_Lookout_keeps_one_of_two_as_it_dies()
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Ox:3 Elk:2 Yak:1");
        var it = Play(game, "Talas Lookout", "{2}{U}{U}");
        Assert.Equal(("3/2", "Flying", 0), (PT(game, it), Keyed(game, it), Hand(game)));
        Dies(game, it);
        Assert.Equal(("Elk", "Ox,Talas Lookout", "Yak"), (HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData(true, "Elk", "Gnu,Mine,Ox,Yak", "Roc")]
    [InlineData(false, "", "", "Ox")]
    public void Gurmag_Drowner_exploits_to_keep_one_of_four(bool exploit, string hand, string grave, string top)
    {
        var game = Start(new Do("Mine|Elk", yes: exploit));
        Mine(game);
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4 Roc:5");
        Play(game, "Gurmag Drowner", "{3}{U}");
        Assert.Equal((hand, grave, top), (HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Fact]
    public void Firja_keeps_one_of_three_for_your_second_spell_each_turn()
    {
        var game = Start(new Do("Elk"));
        var it = Play(game, "Firja, Judge of Valor", "{2}{W}{B}{B}");
        Assert.Equal("Flying,Lifelink", Keyed(game, it));
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        As(game, Trick(), "{1}");
        Assert.Equal(("Elk", "Ox,Trick,Yak", "Gnu"), (HandOf(game), GraveOf(game), Tops(game, 1)));
        As(game, Trick(), "{1}");
        Turn(game, P0);
        As(game, Trick(), "{1}");
        Assert.Equal((1, "Gnu"), (Hand(game), Tops(game, 1)));
        As(game, Trick(), "{1}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(3, "Elk", "Ox,Yak", "Gnu")]
    [InlineData(1, "Ox", "Forest,Forest", "Elk")]
    [InlineData(0, "", "Forest,Forest", "Ox")]
    public void Geometers_Arthropod_digs_as_deep_as_the_X_of_your_spell(int x, string hand, string bottom, string top)
    {
        var game = Start(new Do("Elk|P1", number: x));
        Play(game, "Geometer's Arthropod", "{G}{U}");
        Deck(game, "Ox:3 Elk:2 Yak:1 Gnu:4");
        As(game, Trick(), "{1}");
        Assert.Equal("Ox", Tops(game, 1));
        As(game, "Blaze", $"{{{x}}}{{R}}");
        Assert.Equal((hand, bottom, top, 20 - x), (HandOf(game), Bottoms(game, 2), Tops(game, 1), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "Exile,Hand")]
    [InlineData(false, "Hand,Hand")]
    public void Deep_Cavern_Bat_holds_a_nonland_card_until_it_leaves(bool take, string zones)
    {
        var game = Start(new Do("Plains|Ox"));
        if (!take) Say(game, "exile", "no");
        var (ox, land) = (Held(game, Creature("Ox"), P1), Held(game, "Plains", P1));
        var it = Play(game, "Deep-Cavern Bat", "{1}{B}");
        Assert.Equal((zones, "Flying,Lifelink"), (Zones(game, ox, land), Keyed(game, it)));
        Dies(game, it);
        Assert.Equal("Hand,Hand", Zones(game, ox, land));
    }

    [Fact]
    public void Deep_Cavern_Bat_gone_before_its_trigger_resolves_takes_nothing()
    {
        var game = Start(new Do("Ox"));
        var ox = Held(game, Creature("Ox"), P1);
        var it = Cast(game, "Deep-Cavern Bat", settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, ox));
    }

    [Theory]
    [InlineData(true, "Hand,Battlefield,Hand")]
    [InlineData(false, "Hand,Hand,Hand")]
    public void Silent_Blade_Oni_comes_by_ninjutsu_and_casts_a_spell_from_the_hand_it_hit(bool cast, string zones)
    {
        var game = Start(new Do("Plains|Ox|Elk|Mine", no: cast ? null : "cast"));
        var mine = Mine(game);
        var (land, ox, elk) = (Held(game, "Plains", P1), Held(game, Creature("Ox", cost: "{7}"), P1), Held(game, Creature("Elk"), P1));
        var it = Held(game, "Silent-Blade Oni");
        Declare(game, mine);
        Blocks(game);
        Pay(game, it, "{4}{U}{B}");
        Strike(game);
        Assert.Equal((14, zones, cast ? 1 : 0), (Life(game, P1), Zones(game, land, ox, elk), On(game, "Ox")));
    }

    [Fact]
    public void Silent_Blade_Oni_is_cast_for_its_mana_cost()
    {
        var game = Start();
        Assert.Equal("6/5", PT(game, Play(game, "Silent-Blade Oni", "{3}{U}{U}{B}{B}")));
    }

    [Theory]
    [InlineData("P1", "20:17")]
    [InlineData("P0", "18:20")]
    public void Singe_Mind_Ogre_burns_a_player_by_a_card_of_their_hand(string who, string lives)
    {
        var game = Start(new Do(who));
        Held(game, Creature("Elk", cost: "{2}"));
        var ox = Held(game, Creature("Ox", cost: "{3}"), P1);
        Play(game, "Singe-Mind Ogre", "{2}{B}{R}");
        Assert.Equal((lives, Zone.Hand), (Lives(game), In(game, ox)));
    }

    [Fact]
    public void Aatchik_hatches_an_Insect_for_each_artifact_or_creature_card_and_feeds_on_dead_Insects()
    {
        var game = Start();
        Grave(game, Creature("Ox"));
        Grave(game, Thing("Rock", "{2}", "Artifact"));
        Grave(game, Thing("Golem", "{2}", "Artifact", "Creature"));
        Grave(game, Trick());
        Grave(game, Creature("Ox"), P1);
        var it = Play(game, "Aatchik, Emerald Radian", "{3}{B}{B}{G}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Green Creature Insect", 3)), Made(game));
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Insect"));
        Assert.Equal(("3/3", "20:20"), (PT(game, it), Lives(game)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(("4/4", "20:19"), (PT(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Fretwork_Colony_grows_for_a_life_each_upkeep_and_cant_block()
    {
        var game = Start();
        var it = Play(game, "Fretwork Colony", "{1}{B}");
        var foe = Foe(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("1/1", "20:20"), (PT(game, it), Lives(game)));
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2/2", "19:20"), (PT(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(false, "12:20")]
    [InlineData(true, "20:12")]
    public void Measure_of_Wickedness_is_passed_on_by_a_buried_card_before_it_takes_eight_life(bool pass, string lives)
    {
        var game = Start();
        var it = Play(game, "Measure of Wickedness", "{3}{B}");
        if (pass)
        {
            Grave(game, Trick(), P1);
            Settle(game);
            Assert.Equal(P0, game.State.Object(it).Controller);
            Grave(game, Trick());
            Settle(game);
            Assert.Equal(P1, game.State.Object(it).Controller);
            Go(game, Step.End);
            Assert.Equal(("20:20", Zone.Battlefield), (Lives(game), In(game, it)));
            Turn(game, P1);
        }
        Go(game, Step.End);
        Assert.Equal((lives, "Measure of Wickedness"), (Lives(game), GraveOf(game).Replace(",Trick", "")));
    }

    [Fact]
    public void Nightshade_Harvester_grows_as_an_opponents_land_costs_them_a_life()
    {
        var game = Start();
        var it = Play(game, "Nightshade Harvester", "{3}{B}");
        PlayLand(game, "Forest");
        Assert.Equal(("2/2", "20:20"), (PT(game, it), Lives(game)));
        Come(game, Named("Plains"), P1);
        Assert.Equal(("3/3", "20:19"), (PT(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("Foe", "1/1")]
    [InlineData("", "2/2")]
    public void Persistent_Constrictor_squeezes_an_opponent_each_upkeep_of_theirs(string target, string pt)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Persistent Constrictor", "{4}{B}");
        Say(game, "", target);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:19", pt, "2/2", "Foe"), (Lives(game), PT(game, foe), PT(game, mine), Offer(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "4/2"), (In(game, it), PT(game, it)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Vengeful_Strangler_returns_as_a_grasp_on_an_enemy_that_eats_their_permanents()
    {
        var game = Start(new Do("Foe"), new Do("Stone"));
        var (foe, second, land, stone, mine) = (Foe(game), Foe(game, name: "Second"), Put(game, "Plains", P1), Stone(game, P1), Mine(game));
        var it = Play(game, "Vengeful Strangler // Strangling Grasp", "{1}{B}");
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Dies(game, it);
        Assert.Equal(("Strangling Grasp", "Foe,Second"), (game.State.Object(it).Card.Name, Offer(game)));
        Assert.Equal((foe, P0), (game.State.Object(it).AttachedTo, game.State.Object(it).Controller));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, stone));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Battlefield", "20:19", "Foe,Second,Stone"), (Zones(game, stone, land, second, mine), Lives(game), Offer(game, "", P1)));
    }

    [Fact]
    public void Strangling_Grasp_falls_off_what_its_controller_takes()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Vengeful Strangler // Strangling Grasp");
        Dies(game, it);
        Assert.Equal((foe, Zone.Battlefield), (game.State.Object(it).AttachedTo, In(game, it)));
        As(game, "Act of Treason", "{2}{R}");
        Assert.Equal((P0, Zone.Graveyard), (game.State.Object(foe).Controller, In(game, it)));
    }

    [Fact]
    public void Vengeful_Strangler_stays_dead_without_an_enemy()
    {
        var game = Start();
        Mine(game);
        var it = Put(game, "Vengeful Strangler // Strangling Grasp");
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, "Graveyard", 20)]
    [InlineData(false, "Battlefield", 16)]
    public void Fandaniel_takes_a_nontoken_creature_or_two_life_for_each_spell_buried(bool give, string zone, int life)
    {
        var game = Start(null, new Do(yes: give));
        var foe = Foe(game);
        Turn(game, P1);
        As(game, "Dragon Fodder", "{1}{R}", by: P1);
        Turn(game, P0);
        Play(game, "Fandaniel, Telophoroi Ascian", "{4}{B}");
        Say(game, "Surveil", "");
        As(game, Trick(), "{1}");
        As(game, Thing("Rock", "{1}", "Artifact"), "{1}");
        Assert.Equal("1", Surveiled(game));
        Grave(game, Trick(type: "Instant"));
        Grave(game, Bear);
        Grave(game, Trick(), P1);
        Go(game, Step.End);
        Assert.Equal((zone, life, 2, 20), (Zones(game, foe), Life(game, P1), Tokens(game, P1).Count, Life(game)));
    }

    [Fact]
    public void Fandaniel_cannot_be_paid_with_tokens()
    {
        var game = Start();
        Turn(game, P1);
        As(game, "Dragon Fodder", "{1}{R}", by: P1);
        Put(game, "Fandaniel, Telophoroi Ascian");
        Grave(game, Trick());
        Turn(game, P0, Step.End);
        Assert.Equal((18, 2), (Life(game, P1), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Foe", "1/3", 0, 2)]
    [InlineData("Mine", "3/3", 2, 0)]
    [InlineData("", "3/3", 0, 0)]
    public void Zulaport_Duelist_weakens_one_whose_controller_mills_two(string target, string pt, int mine, int theirs)
    {
        var game = Start();
        var foe = Foe(game, 3, 3);
        Mine(game, 3, 3);
        Turn(game, P1);
        Say(game, "", target);
        var it = As(game, "Zulaport Duelist", "{U}");
        Assert.Equal((pt, mine, theirs, "Flash"), (PT(game, foe), Buried(game), Buried(game, P1), Keyed(game, it)));
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("Spark", "Spark", "Forest,Ox,Siege")]
    [InlineData("Siege", "Siege", "Forest,Ox,Spark")]
    [InlineData("no", "Gnu", "Forest,Ox,Siege,Spark")]
    public void Halo_Charged_Skaab_mills_all_and_may_put_a_spell_or_battle_card_on_top(string pick, string top, string grave)
    {
        var game = Start();
        Grave(game, Thing("Siege", "{2}", "Battle"));
        Grave(game, "Forest");
        Deck(game, "Ox:3 Spark:1:Instant Gnu:4");
        Say(game, "", pick);
        Play(game, "Halo-Charged Skaab", "{4}{U}");
        Assert.Equal((top, grave, 2), (Tops(game, 1), GraveOf(game), Buried(game, P1)));
        if (pick != "no") Assert.Equal("Siege,Spark", Offer(game));
    }

    [Theory]
    [InlineData(true, "Ox", "Exile", "Spark")]
    [InlineData(false, "Gnu", "Graveyard", "Flitting Guerrilla,Ox,Spark")]
    public void Flitting_Guerrilla_mills_all_and_may_leave_for_a_creature_card_on_top(bool leave, string top, string zone, string grave)
    {
        var game = Start(new Do("Flitting Guerrilla|Spark|Ox", yes: leave));
        Deck(game, "Ox:3 Spark:1:Instant Gnu:4");
        var it = Play(game, "Flitting Guerrilla", "{2}{B}");
        Assert.Equal("Flying", Keyed(game, it));
        Dies(game, it);
        Assert.Equal((top, zone, grave, 2), (Tops(game, 1), Zones(game, it), GraveOf(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Jaces_Mindseeker_casts_a_spell_from_among_the_five_it_mills(bool cast, int life)
    {
        var game = Start(new Do("Old|Lightning Bolt|P1", no: cast ? null : "cast"));
        Grave(game, Trick(name: "Old"), P1);
        Deck(game, "Ox:3 Spark:1:Instant Elk:2 Plains Plains Gnu:4", P1);
        var bolt = Top(game, "Lightning Bolt", P1);
        var it = Play(game, "Jace's Mindseeker", "{4}{U}{U}");
        Assert.Equal((life, "Plains", "Flying", 0), (Life(game, P1), Tops(game, 1, P1), Keyed(game, it), Buried(game)));
        Assert.Equal((Zone.Graveyard, 6), (In(game, bolt), Buried(game, P1)));
        if (cast) Assert.DoesNotContain("Old", Of(game).Asked.OfType<ChooseTargets>().SelectMany(x => x.Candidates).Select(x => Name(game.State, x)));
    }

    [Theory]
    [InlineData("Rock", "Rock")]
    [InlineData("no", "")]
    public void The_Fifteenth_Doctor_mills_three_for_a_small_artifact_and_attacks_to_do_it_again(string pick, string hand)
    {
        var game = Start();
        Grave(game, Thing("Old", "{2}", "Artifact"));
        Deck(game, "Rock:3:Artifact Pin:1:Artifact Ox:2 Cog:2:Artifact Dynamo:4:Artifact Elk:1");
        Say(game, "", pick);
        var it = Play(game, "The Fifteenth Doctor", "{2}{U}{R}");
        Assert.Equal((hand, hand == "" ? 4 : 3), (HandOf(game), Buried(game)));
        Say(game, "", "Cog");
        Declare(game, it);
        Assert.Equal((hand == "" ? "Cog" : "Cog,Rock", "Forest"), (HandOf(game), Tops(game, 1)));
    }

    [Fact]
    public void The_Fifteenth_Doctor_improvises_your_first_nonartifact_spell_each_turn()
    {
        var game = Start();
        var it = Put(game, "The Fifteenth Doctor");
        for (var i = 0; i < 2; i++) Stone(game);
        var (rock, ox, elk) = (Held(game, Thing("Rock", "{3}", "Artifact")), Held(game, Creature("Ox", cost: "{3}")), Held(game, Creature("Elk", cost: "{3}")));
        Assert.Equal((false, true, false), (For(game, rock, "{1}"), For(game, ox, "{1}"), For(game, ox, "")));
        As(game, rock, "{3}");
        game.Tap(rock);
        As(game, ox, "{1}");
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Tapped));
        foreach (var x in game.State.Battlefield.Where(x => x.Tapped).ToList()) game.Emit(new Untapped(x.Id));
        Assert.False(For(game, elk, "{1}"));
        Turn(game, P0);
        Assert.True(For(game, elk, "{1}"));
    }

    [Theory]
    [InlineData("Ox", "Ox", 3)]
    [InlineData("Forest", "Forest", 3)]
    [InlineData("no", "", 4)]
    public void Mole_Module_digs_up_a_permanent_when_it_strikes(string pick, string found, int buried)
    {
        var game = Start(new Do("Rider"));
        Mine(game, 2, 2, "Rider");
        var it = Play(game, "Mole Module", "{5}");
        Deck(game, "Ox:3 Spark:1:Instant Forest Rune:2:Sorcery Gnu:4");
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it);
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Menace")));
        Say(game, "", pick);
        Fight(game, [it]);
        Assert.Equal((14, buried, "Gnu", found == "" ? 0 : 1), (Life(game, P1), Buried(game), Tops(game, 1), On(game, found)));
    }

    [Theory]
    [InlineData("Ox", "Ox", 3)]
    [InlineData("Forest", "Forest", 3)]
    [InlineData("no", "Gnu", 4)]
    public void Lluwen_mills_four_and_may_put_a_creature_or_land_back(string pick, string top, int buried)
    {
        var game = Start();
        Deck(game, "Ox:3 Spark:1:Instant Forest Rune:2:Sorcery Gnu:4");
        Say(game, "", pick);
        As(game, "Lluwen, Imperfect Naturalist", "{B}{G}");
        Assert.Equal((top, buried), (Tops(game, 1), Buried(game)));
        if (pick != "no") Assert.Equal("Forest,Ox", Offer(game));
    }

    [Fact]
    public void Lluwen_turns_a_discarded_land_into_a_Worm_for_each_land_buried()
    {
        var game = Start();
        Deck(game, "Ox:3 Ox:3 Ox:3 Ox:3");
        Say(game, "", "no");
        var it = Enter(game, "Lluwen, Imperfect Naturalist");
        game.Emit(new SummoningSicknessCleared(P0));
        Of(game).Picks.Clear();
        Grave(game, "Forest");
        Grave(game, Bear);
        Held(game, Bear);
        Assert.False(Offered(game, it, "{2}{B}{G}{G}"));
        var land = Held(game, "Forest");
        Assert.False(Offered(game, it, "{2}{B}{G}"));
        Assert.True(Offered(game, it, "{2}{B}{G}{G}"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "1/1 Black Green Creature Worm, 1/1 Black Green Creature Worm", true), (In(game, land), Made(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Rock", "Rock", 21)]
    [InlineData("no", "", 20)]
    public void Dredgers_Insight_takes_one_of_four_and_gains_as_cards_leave_the_graveyard(string pick, string hand, int life)
    {
        var game = Start();
        Deck(game, "Rock:3:Artifact Spark:1:Instant Ox:2 Forest");
        Say(game, "", pick);
        Play(game, "Dredger's Insight", "{1}{G}");
        Assert.Equal((hand, life), (HandOf(game), Life(game)));
        if (pick != "no") Assert.Equal("Forest,Ox,Rock", Offer(game));
        game.MoveToZone(game.P0().Graveyard.First(x => game.State.Object(x).Card.Name == "Spark"), Zone.Exile);
        game.MoveToZone(Grave(game, Bear, P1), Zone.Exile);
        Settle(game);
        Assert.Equal(life, Life(game));
        game.MoveToZone(game.P0().Graveyard.First(x => game.State.Object(x).Card.Name == "Ox"), Zone.Exile);
        Settle(game);
        Assert.Equal(life + 1, Life(game));
    }

    [Theory]
    [InlineData("Forest", 2, true, "2/2 Black Creature Druid Zombie")]
    [InlineData("no", 3, false, "")]
    public void Teval_mills_three_and_may_return_a_land_for_a_Zombie(string pick, int buried, bool back, string made)
    {
        var game = Start();
        var it = Play(game, "Teval, the Balanced Scale", "{1}{B}{G}{U}");
        Deck(game, "Ox:3 Forest Spark:1:Instant Gnu:4");
        Say(game, "", pick);
        Declare(game, it);
        Assert.Equal((buried, back ? 1 : 0, made, "Flying"), (Buried(game), On(game, "Forest"), Made(game), Keyed(game, it)));
        if (back) Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
    }

    [Theory]
    [InlineData("Island", "Island", "Forest,Ox,Spark")]
    [InlineData("no", "Gnu", "Forest,Island,Ox,Spark")]
    public void Glowspore_Shaman_mills_three_and_may_put_a_land_on_top(string pick, string top, string grave)
    {
        var game = Start();
        Grave(game, "Island");
        Deck(game, "Ox:3 Forest Spark:1:Instant Gnu:4");
        Say(game, "", pick);
        Play(game, "Glowspore Shaman", "{B}{G}");
        Assert.Equal((top, grave), (Tops(game, 1), GraveOf(game)));
    }

    [Theory]
    [InlineData("Ox|Forest", "Forest,Ox", "Elk,Island,Spark")]
    [InlineData("Forest|Island", "Forest", "Elk,Island,Ox,Spark")]
    [InlineData("Ox|Elk", "Ox", "Elk,Forest,Island,Spark")]
    [InlineData("no", "", "Elk,Forest,Island,Ox,Spark")]
    public void Sludge_Titan_mills_five_for_a_creature_and_a_land_card(string pick, string hand, string grave)
    {
        var game = Start();
        Deck(game, "Ox:3 Forest Spark:1:Instant Elk:4 Island Gnu:5");
        Say(game, "", pick);
        var it = As(game, "Sludge Titan", "{4}{B}{G}");
        Assert.Equal((hand, grave, "Gnu", "Trample"), (HandOf(game), GraveOf(game), Tops(game, 1), Keyed(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(40 + 6 - 10, Library(game));
    }

    [Fact]
    public void Tablet_of_Discovery_mills_a_card_to_play_this_turn_and_makes_red_mana()
    {
        var game = Start();
        var old = Grave(game, Creature("Old", cost: "{1}"));
        var ox = Deck(game, "Ox:3")[0];
        var it = Play(game, "Tablet of Discovery", "{2}{R}");
        Assert.Equal((Zone.Graveyard, false, true, false), (In(game, ox), Playable(game, ox, "{1}"), Playable(game, ox, "{2}"), Playable(game, old, "{1}")));
        Assert.Contains("R", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var (spell, body) = (Held(game, Trick("{1}{R}")), Held(game, Creature("Body", cost: "{1}{R}")));
        Assert.Equal((true, false), (Playable(game, spell), Playable(game, body)));
        Assert.True(Playable(game, body, "{1}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, ox, "{2}"));
    }

    [Fact]
    public void Primal_Witchstalker_mills_four_and_returns_a_land_tapped()
    {
        var game = Start(new Do("Ox|Forest"));
        var old = Grave(game, "Island");
        Deck(game, "Ox:3 Forest Spark:1:Instant Elk:4 Gnu:5");
        var it = Play(game, "Primal Witchstalker", "{1}{B}{G}");
        Assert.Equal((1, "Elk,Island,Ox,Spark", "Forest,Island", "Menace"), (On(game, "Forest"), GraveOf(game), Offer(game), Keyed(game, it)));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
    }

    [Theory]
    [InlineData(3, "Ox:1", "3/3", "Deathtouch")]
    [InlineData(2, "Ox:1", "2/2", "")]
    [InlineData(3, "Forest", "2/2", "")]
    public void Sigil_of_Myrkul_mills_a_card_and_grows_one_with_four_creature_cards_buried(int buried, string top, string pt, string keyword)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        for (var i = 0; i < buried; i++) Grave(game, Bear);
        Deck(game, top);
        Play(game, "Sigil of Myrkul", "{2}{B}");
        Go(game, Step.BeginCombat);
        Assert.Equal((pt, keyword, buried + 1), (PT(game, mine), Keyed(game, mine), Buried(game)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((pt, "", buried + 1), (PT(game, mine), Keyed(game, mine), Buried(game)));
    }

    [Fact]
    public void Wicks_Patrol_mills_three_and_shrinks_an_enemy_by_the_greatest_mana_value_buried()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 9, 9));
        Grave(game, Creature("Old", cost: "{7}"), P1);
        Deck(game, "Ox:3 Forest Elk:5");
        Play(game, "Wick's Patrol", "{4}{B}{B}");
        Assert.Equal(("4/4", "9/9", 3), (PT(game, foe), PT(game, mine), Buried(game)));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Fact]
    public void Cephalid_Vandal_mills_one_more_each_upkeep()
    {
        var game = Start();
        var it = Play(game, "Cephalid Vandal", "{1}{U}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, 0), (Counters(game, it, "shred"), Buried(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 1), (Counters(game, it, "shred"), Buried(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 3, 0), (Counters(game, it, "shred"), Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("P1", true, 4, 1, 0)]
    [InlineData("P0|P1", true, 4, 1, 4)]
    [InlineData("P1", false, 5, 0, 0)]
    public void Memory_Vampire_mills_players_and_collects_evidence_to_cast_from_the_defenders_graveyard(string who, bool evidence, int theirs, int stolen, int milled)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Memory Vampire", "{4}{U}{B}");
        var big = Grave(game, Creature("Nine", cost: "{9}"));
        Grave(game, Creature("Ox"), P1);
        if (!evidence) Say(game, "evidence", "no");
        Say(game, "", who + "|Ox|Nine");
        Fight(game, [it]);
        Assert.Equal((16, theirs, stolen, evidence ? Zone.Exile : Zone.Graveyard, "Flying"), (Life(game, P1), Buried(game, P1), On(game, "Ox"), In(game, big), Keyed(game, it)));
        Assert.Equal(40 - milled, Library(game));
    }

    [Fact]
    public void Memory_Vampire_collects_no_evidence_without_nine()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Memory Vampire");
        Grave(game, Creature("Eight", cost: "{8}"));
        Grave(game, Creature("Ox"), P1);
        Fight(game, [it]);
        Assert.Equal((1, 5, 0), (Buried(game), Buried(game, P1), On(game, "Ox")));
    }

    [Fact]
    public void Destiny_Spinner_Vastwood_Animist_and_Druid_Class_wake_lands_that_stay_lands()
    {
        var game = Start(new Do("Forest"));
        var spinner = Put(game, "Destiny Spinner");
        var land = Put(game, "Forest");
        Charm(game);
        game.Tap(land);
        Pay(game, spinner, "{3}{G}");
        Assert.Equal(("2/2 Colorless Creature Land Elemental Forest", "Haste,Trample", "G"), (Looks(game, land), Keyed(game, land), TapsFor(game, land)));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
        Turn(game, P0);
        Pay(game, Put(game, "Vastwood Animist"), "{T}");
        Assert.Equal("1/1 Colorless Creature Land Elemental Forest", Looks(game, land));
        Turn(game, P0);
        game.Tap(land);
        var druid = Put(game, "Druid Class");
        Pay(game, druid, "{2}{G}", "level 2");
        Pay(game, druid, "{4}{G}", "level 3");
        Assert.Equal(("1/1 Colorless Creature Land Forest", "Haste"), (Looks(game, land), Keyed(game, land)));
        Put(game, "Plains");
        Assert.Equal("2/2", PT(game, land));
    }

    [Theory]
    [InlineData(true, "4/4", 2, 2)]
    [InlineData(false, "2/2", 0, 2)]
    public void Ledev_Champion_Guild_Summit_and_Balin_count_nothing_when_declined(bool yes, string pt, int drawn, int held)
    {
        var game = Start(new Do(yes: yes));
        var champion = Put(game, "Ledev Champion");
        Mine(game);
        Mine(game);
        Declare(game, champion);
        Assert.Equal(pt, PT(game, champion));
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        var gate = Thing("Gate", "", "Land") with { Subtypes = ["Gate"] };
        Put(game, gate, P0);
        Put(game, gate, P0);
        Cast(game, "Guild Summit");
        Assert.Equal(drawn, Hand(game));
        while (Hand(game) < held) Held(game, Bear);
        Enter(game, "Balin, Loremaster");
        Assert.Equal((held, yes ? held : 0), (Hand(game), Buried(game)));
    }

    [Fact]
    public void Six_takes_a_land_card_from_among_the_three_it_mills()
    {
        var game = Start();
        Grave(game, "Island");
        Deck(game, "Ox:3 Forest Elk:2 Gnu:1");
        Say(game, "", "Island|Ox|Forest");
        Declare(game, Put(game, "Six"));
        Assert.Equal(("Forest", "Elk,Island,Ox"), (HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(0, "", "Ox")]
    [InlineData(2, "Elk", "Yak")]
    public void Nessian_Game_Warden_looks_at_as_many_cards_as_you_have_Forests(int forests, string hand, string top)
    {
        var game = Start(new Do("Elk|Nessian Game Warden"));
        for (var i = 0; i < forests; i++) Put(game, "Forest");
        Deck(game, "Ox:3 Elk:2 Yak:1");
        var it = Cast(game, "Nessian Game Warden");
        Assert.Equal((hand, top, Zone.Battlefield), (HandOf(game), Tops(game, 1), In(game, it)));
    }
}
