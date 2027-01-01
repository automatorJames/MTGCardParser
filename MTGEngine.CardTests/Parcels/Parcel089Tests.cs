using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 089: permanents tapped and untapped by what triggers, power and toughness switched, untap steps skipped, and what happens unless a player pays.</summary>
public sealed class Parcel089Tests : CardPlay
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

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Crew" or "Suspend" or "Unearth" or "Madness")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static void Fresh(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Untapped(id));
    }

    static CardDefinition Legend => Creature("Legend", type: "Dog", cost: "{W}") with { Supertypes = ["Legendary"] };

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, who))];

    /// <summary>Puts down "my Creature,their Charm,grave Forest,hand Trick,tapped Island": kinds that do nothing, or cards of the corpus.</summary>
    static ObjectId[] Lay(Game game, string things) => [.. things.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(thing =>
    {
        var (where, what) = (thing[..thing.IndexOf(' ')], thing[(thing.IndexOf(' ') + 1)..]);
        var card = what switch
        {
            "Creature" => Creature("Creature"),
            "Stone" => Thing("Stone", "{2}", "Artifact"),
            "Charm" => Thing("Charm", "{1}{W}", "Enchantment"),
            "Trick" => Trick("{1}", "Instant"),
            "Lair" => Thing("Lair", "", "Land") with { Subtypes = ["Lair"] },
            _ => Named(what),
        };
        var id = Put(game, card, where == "their" ? P1 : P0, where switch { "hand" => Zone.Hand, "grave" => Zone.Graveyard, _ => Zone.Battlefield });
        if (where == "tapped") Tire(game, id);
        return id;
    })];

    /// <summary>Where each is: "in", "tapped", "hand", "grave", "exile", "library" or "stack".</summary>
    static string Where(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x) switch
    {
        Zone.Battlefield => Tapped(game, x) ? "tapped" : "in",
        Zone.Graveyard => "grave",
        var zone => zone.ToString().ToLowerInvariant(),
    }));

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    /// <summary>A creature spell of the other player waits on the stack in that player's turn.</summary>
    static ObjectId Waiting(Game game)
    {
        Turn(game, P1);
        return As(game, Body("Spell"), "{1}{G}", by: P1, settle: false);
    }

    static ObjectId Clue(Game game)
    {
        Enter(game, "Thraben Inspector");
        return Tokens(game).Single(x => x.Card.Name == "Clue").Id;
    }

    // ---- Untap steps skipped, power and toughness switched --------------------------------------------------------

    [Theory]
    [InlineData(0, "UUU")]
    [InlineData(1, "TUU")]
    [InlineData(2, "TTU")]
    public void Brine_Elemental_turned_face_up_has_the_opponent_skip_that_many_untap_steps(int up, string foes)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        if (up == 0) Assert.Equal("5/4", PT(game, Play(game, "Brine Elemental", "{4}{U}{U}")));
        for (var i = 0; i < up; i++) Unmask(game, Way(game, "Brine Elemental", "{3}", "face down"), "{5}{U}{U}");
        var seen = "";
        for (var i = 0; i < 3; i++)
        {
            Tire(game, foe, mine);
            Turn(game, P1, Step.Untap);
            seen += Turned(game, foe);
            Assert.True(Tapped(game, mine));
            Turn(game, P0, Step.Untap);
            Assert.False(Tapped(game, mine));
        }
        Assert.Equal(foes, seen);
    }

    [Theory]
    [InlineData(false, "TU")]
    [InlineData(true, "UU")]
    public void Shisato_Whispering_Hunter_that_hits_a_player_takes_their_next_untap_step(bool blocked, string land)
    {
        var game = Start();
        var it = Play(game, "Shisato, Whispering Hunter", "{3}{G}");
        var (foe, plains, forest) = (Foe(game, 0, 9), Put(game, "Plains", P1), Put(game, "Forest"));
        Fight(game, [it], blocked ? [(foe, it)] : []);
        var seen = "";
        for (var i = 0; i < 2; i++)
        {
            Tire(game, plains, forest);
            Turn(game, P1, Step.Untap);
            seen += Turned(game, plains);
            Turn(game, P0, Step.Untap);
            Assert.False(Tapped(game, forest));
        }
        Assert.Equal(land, seen);
    }

    [Fact]
    public void Shisato_Whispering_Hunter_has_a_Snake_sacrificed_in_your_upkeep()
    {
        var game = Start(new Do("Mine|Snakeling"));
        var it = Put(game, "Shisato, Whispering Hunter");
        var (mine, snake, theirs) = (Mine(game), Mine(game, name: "Snakeling", type: "Snake"), Foe(game, type: "Snake"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("in,in", Where(game, it, snake));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("in,in,grave,in", Where(game, it, mine, snake, theirs));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("grave,in,in", Where(game, it, mine, theirs));
    }

    [Theory]
    [InlineData(1, 4, "4/1", "5/4", "in")]
    [InlineData(0, 3, "3/0", "", "grave")]
    public void Crookclaw_Transmuter_switches_power_and_toughness_after_everything_else(int power, int toughness, string now, string later, string where)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power, toughness);
        Turn(game, P1);
        var it = Play(game, "Crookclaw Transmuter", "{3}{U}");
        Assert.Equal(("3/1 Flash,Flying", where), (Is(game, it), Where(game, foe)));
        if (where == "grave") return;
        Assert.Equal(now, PT(game, foe));
        Cast(game, "Brute Strength");
        Assert.Equal(later, PT(game, foe));
        Turn(game, P0);
        Assert.Equal("1/4", PT(game, foe));
    }

    [Fact]
    public void Valakut_Fireboar_attacks_as_a_seven_one()
    {
        var game = Start();
        var it = Play(game, "Valakut Fireboar", "{4}{R}");
        Assert.Equal("1/7", PT(game, it));
        Declare(game, it);
        Assert.Equal("7/1", PT(game, it));
        Blocks(game);
        Strike(game);
        Assert.Equal("20:13", Lives(game));
        Turn(game, P1);
        Assert.Equal("1/7", PT(game, it));
    }

    // ---- Tapped by what is cast or enters --------------------------------------------------------------------------

    [Fact]
    public void Supernatural_Rescue_is_cast_at_any_time_with_a_Spirit_and_taps_two_before_it_resolves()
    {
        var game = Start(new Do("A|C|Mine"));
        var (mine, a, b, c) = (Mine(game), Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"));
        Turn(game, P1);
        var it = Held(game, "Supernatural Rescue");
        Assert.False(For(game, it, "{3}{W}"));
        Mine(game, name: "Ghost", type: "Spirit");
        Assert.False(For(game, it, "{4}"));
        As(game, it, "{3}{W}", settle: false);
        Top1(game);
        Assert.Equal(("stack", "TUTU", "A,B,C", "2/2"), (Where(game, it), Turned(game, a, b, c, mine), Offer(game), PT(game, mine)));
        Settle(game);
        Assert.Equal(("in", "3/4", "2/2"), (Where(game, it), PT(game, mine), PT(game, a)));
    }

    [Fact]
    public void Intrusive_Packbeast_taps_two_of_the_opponents_creatures()
    {
        var game = Start(new Do("Mine|A|C"));
        var (mine, a, b, c) = (Mine(game), Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"));
        var it = Play(game, "Intrusive Packbeast", "{4}{W}");
        Assert.Equal(("UTUT", "A,B,C", "3/3 Vigilance"), (Turned(game, mine, a, b, c), Offer(game), Is(game, it)));
        Fight(game, [it]);
        Assert.Equal(("20:17", "U"), (Lives(game), Turned(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elder_Deep_Fiend_cast_in_the_opponents_turn_taps_four_permanents_of_any_kind(bool emerge)
    {
        var game = Start(new Do("Fodder|Foe|Stone|Charm|Mine"));
        var fodder = emerge ? Mine(game, name: "Fodder") : default;
        ObjectId[] all = [Foe(game), Stone(game, P1), Charm(game), Mine(game), Foe(game, name: "Spare")];
        Turn(game, P1);
        var it = emerge ? Way(game, "Elder Deep-Fiend", "{3}{U}{U}", "with emerge", settle: false) : Play(game, "Elder Deep-Fiend", "{8}", settle: false);
        Top1(game);
        Assert.Equal(("stack", "TTTTU"), (Where(game, it), Turned(game, all)));
        if (emerge) Assert.Equal("grave", Where(game, fodder));
        Settle(game);
        Assert.Equal("5/6", PT(game, it));
    }

    [Theory]
    [InlineData(true, "in")]
    [InlineData(false, "tapped")]
    public void Eddymurk_Crab_enters_tapped_only_in_the_other_players_turn_and_taps_two(bool mineIsTheTurn, string where)
    {
        var game = Start(new Do("Foe|Mine"));
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, name: "Other")];
        Grave(game, Trick("{1}", "Instant"));
        Grave(game, Trick());
        Grave(game, Bear);
        Grave(game, Trick(), P1);
        Turn(game, mineIsTheTurn ? P0 : P1);
        var it = Play(game, "Eddymurk Crab", "{3}{U}{U}");
        Assert.Equal((where, "TTU", "5/5 Flash"), (Where(game, it), Turned(game, all), Is(game, it)));
    }

    [Fact]
    public void Tempest_Caller_taps_even_what_cannot_be_targeted()
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Foe(game), Foe(game, keywords: "Hexproof"), Stone(game, P1), Mine(game)];
        var it = Play(game, "Tempest Caller", "{2}{U}{U}");
        Assert.Equal(("TTUUU", "P1"), (Turned(game, [.. all, it]), Offer(game)));
    }

    [Theory]
    [InlineData("P0", "UUTT")]
    [InlineData("P1", "TUUU")]
    public void Gulf_Squid_taps_the_lands_of_the_player_it_targets(string player, string turned)
    {
        var game = Start(new Do(player));
        var it = Play(game, "Gulf Squid", "{3}{U}", settle: false);
        ObjectId[] all = [Put(game, "Plains", P1), Foe(game), Put(game, "Forest"), Put(game, "Island")];
        Settle(game);
        Assert.Equal((turned, "P0,P1", "2/2"), (Turned(game, all), Offer(game), PT(game, it)));
    }

    [Fact]
    public void Silt_Crawler_taps_all_your_lands()
    {
        var game = Start();
        var it = Play(game, "Silt Crawler", "{2}{G}", settle: false);
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Island"), Put(game, "Plains", P1), Mine(game)];
        Settle(game);
        Assert.Equal(("TTUU", "3/3"), (Turned(game, all), PT(game, it)));
    }

    [Fact]
    public void Troublesome_Spirit_taps_your_lands_in_your_end_step()
    {
        var game = Start();
        var it = Play(game, "Troublesome Spirit", "{2}{U}{U}");
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Island"), Put(game, "Plains", P1), it];
        Turn(game, P1, Step.End);
        Assert.Equal("UUUU", Turned(game, all));
        Turn(game, P0, Step.End);
        Assert.Equal(("TTUU", "3/4 Flying"), (Turned(game, all), Is(game, it)));
    }

    [Fact]
    public void Subjugator_Angel_taps_the_opponents_creatures()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Foe(game, keywords: "Hexproof"), Stone(game, P1), Mine(game)];
        var it = Play(game, "Subjugator Angel", "{4}{W}{W}");
        Assert.Equal(("TTUUU", "4/3 Flying"), (Turned(game, [.. all, it]), Is(game, it)));
    }

    [Fact]
    public void Shrieking_Mogg_taps_every_other_creature()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Mine(game), Stone(game), Foe(game)];
        var it = Play(game, "Shrieking Mogg", "{1}{R}");
        Assert.Equal(("TTUTU", "1/1 Haste"), (Turned(game, [.. all, it]), Is(game, it)));
    }

    [Fact]
    public void Curse_of_Marit_Lage_taps_the_Islands_and_holds_them()
    {
        var game = Start();
        Play(game, "Curse of Marit Lage", "{3}{R}{R}", settle: false);
        var (mine, theirs, forest, plains) = (Put(game, "Island"), Put(game, "Island", P1), Put(game, "Forest"), Put(game, "Plains", P1));
        Settle(game);
        Assert.Equal("TTUU", Turned(game, mine, theirs, forest, plains));
        Tire(game, forest, plains);
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TTUU", Turned(game, mine, theirs, forest, plains));
    }

    [Fact]
    public void Harrier_Strix_taps_a_permanent_and_loots()
    {
        var game = Start(new Do("Stone"));
        var (stone, foe) = (Stone(game, P1), Foe(game));
        var it = Play(game, "Harrier Strix", "{U}");
        Assert.Equal(("TUU", "1/1 Flying", "Foe,Harrier Strix,Stone"), (Turned(game, stone, foe, it), Is(game, it), Offer(game)));
        Held(game, Bear);
        Pay(game, it, "{2}{U}");
        Assert.Equal((1, 39, 1, "U"), (Hand(game), Library(game), Buried(game), Turned(game, it)));
    }

    [Theory]
    [InlineData("{U}", 5)]
    [InlineData("", 0)]
    public void Ivory_Giant_taps_the_nonwhite_creatures_cast_or_suspended(string suspended, int upkeeps)
    {
        var game = Start();
        ObjectId[] all = [Foe(game, cost: "{W}"), Foe(game), Mine(game), Mine(game, cost: "{2}"), Stone(game)];
        ObjectId it;
        if (upkeeps == 0) it = Play(game, "Ivory Giant", "{5}{W}{W}");
        else
        {
            it = Held(game, "Ivory Giant");
            Assert.False(For(game, it, suspended, "suspend"));
            As(game, it, "{W}", "suspend");
            Assert.Equal(("exile", 5), (Where(game, it), Counters(game, it, "time")));
            for (var i = 1; i < upkeeps; i++) Turn(game, P0, Step.Upkeep);
            Turn(game, P1, Step.Upkeep);
            Assert.Equal(("exile", 1, "UUUUU"), (Where(game, it), Counters(game, it, "time"), Turned(game, all)));
            Turn(game, P0, Step.Upkeep);
        }
        Assert.Equal(("UTTTUU", upkeeps > 0 ? "3/4 Haste" : "3/4"), (Turned(game, [.. all, it]), Is(game, it)));
    }

    [Fact]
    public void Arena_of_the_Ancients_taps_legendary_creatures_and_holds_them()
    {
        var game = Start();
        ObjectId[] all = [Put(game, Legend, P0), Put(game, Legend, P1), Mine(game), Put(game, "Captain America's Shield")];
        Play(game, "Arena of the Ancients", "{3}");
        Assert.Equal("TTUU", Turned(game, all));
        Tire(game, all);
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TTUU", Turned(game, all));
    }

    // ---- Tapped whenever something happens -------------------------------------------------------------------------

    [Theory]
    [InlineData("itself", "T")]
    [InlineData("Warrior", "T")]
    [InlineData("Bear", "U")]
    [InlineData("itself and Warrior", "U")]
    public void Imperial_Subduer_taps_for_a_Samurai_or_Warrior_that_attacks_alone(string who, string foe)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Imperial Subduer", "{2}{W}");
        var (warrior, bear, theirs) = (Mine(game, name: "Warrior", type: "Warrior"), Mine(game, name: "Bear"), Foe(game));
        Declare(game, who switch { "itself" => [it], "Warrior" => [warrior], "Bear" => [bear], _ => [it, warrior] });
        Assert.Equal(foe, Turned(game, theirs));
        if (foe == "T") Assert.Equal("Foe", Offer(game));
    }

    const string Journeys = "Azusa's Many Journeys // Likeness of the Seeker";

    const string Keeper = "Devoted Grafkeeper // Departed Soulkeeper";

    [Fact]
    public void Devoted_Grafkeeper_taps_for_a_spell_cast_from_your_graveyard_and_comes_back_as_a_Soulkeeper()
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Devoted Grafkeeper // Departed Soulkeeper", "{W}{U}");
        Assert.Equal((38, 2, "2/1"), (Library(game), Buried(game), PT(game, it)));
        Spell(game, "{1}");
        Assert.Equal("UU", Turned(game, foe, mine));
        var second = Grave(game, Keeper);
        Assert.DoesNotContain(TooLittle("{1}{W}{U}"), x => For(game, second, x));
        As(game, second, "{1}{W}{U}", "with disturb", settle: false);
        Top1(game);
        Assert.Equal(("TU", "stack", "Foe"), (Turned(game, foe, mine), Where(game, second), Offer(game)));
        Settle(game);
        Assert.Equal(("3/1 Flying", true), (Is(game, second), Now(game, second).Subtypes.Contains("Spirit")));
        var (ground, bird) = (Foe(game, name: "Ground"), Foe(game, name: "Bird", keywords: "Flying"));
        Turn(game, P1);
        Assert.Equal("Ground,Bird", Declare(game, ground, bird));
        Combat(game, Step.DeclareBlockers, [], (second, ground));
        Assert.Null(game.State.Object(second).Blocking);
        Combat(game, Step.DeclareBlockers, [], (second, bird));
        Assert.Equal(bird, game.State.Object(second).Blocking);
        Strike(game);
        Assert.Equal("exile", Where(game, second));
    }

    [Theory]
    [InlineData(true, "Vizier of the True", "T", "TU")]
    [InlineData(false, "Vizier of the True", "U", "UU")]
    [InlineData(true, "Gust Walker", "T", "TU")]
    public void Vizier_of_the_True_taps_a_creature_whenever_you_exert_one(bool exert, string who, string foe, string untaps)
    {
        var game = Start(new Do("Mine|Foe", yes: exert));
        var it = Play(game, "Vizier of the True", "{3}{W}");
        var (theirs, mine) = (Foe(game), Mine(game));
        var one = who == "Gust Walker" ? Put(game, who) : it;
        Declare(game, one);
        Assert.Equal(foe + "U", Turned(game, theirs, mine));
        Strike(game);
        var seen = "";
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1, Step.Untap);
            Turn(game, P0, Step.Untap);
            seen += Turned(game, one);
        }
        Assert.Equal(untaps, seen);
    }

    [Theory]
    [InlineData("itself", "itself", "T")]
    [InlineData("Mine", "Mine", "T")]
    [InlineData("Mine", "Other", "U")]
    [InlineData("Theirs", "Theirs", "T")]
    public void Heliods_Emissary_taps_a_creature_as_it_or_the_creature_it_enchants_attacks(string on, string attacks, string foe)
    {
        var game = Start(new Do(on == "itself" ? "Foe" : on + "|Foe"));
        var (mine, other, theirs, victim) = (Mine(game), Mine(game, name: "Other"), Foe(game, name: "Theirs"), Foe(game));
        var it = on == "itself" ? Play(game, "Heliod's Emissary", "{3}{W}") : Way(game, "Heliod's Emissary", "{6}{W}", "with bestow");
        if (on == "itself") Assert.Equal("3/3", PT(game, it));
        else Assert.Equal("5/5", PT(game, on == "Mine" ? mine : theirs));
        Say(game, "", "Foe");
        if (on == "Theirs") Turn(game, P1);
        Declare(game, attacks switch { "itself" => it, "Mine" => mine, "Other" => other, _ => theirs });
        Assert.Equal(foe, Turned(game, victim));
        if (foe == "T") Assert.Equal("Foe,Theirs", Offer(game));
    }

    [Fact]
    public void Rimefur_Reindeer_taps_for_each_enchantment_of_yours()
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Rimefur Reindeer", "{3}{W}");
        Come(game, Thing("Relic", "{1}", "Artifact"));
        Come(game, Thing("Charm", "{1}", "Enchantment"), P1);
        Assert.Equal("UU", Turned(game, foe, mine));
        As(game, Thing("Charm", "{1}", "Enchantment"), "{1}");
        Assert.Equal(("TU", "Foe"), (Turned(game, foe, mine), Offer(game)));
    }

    [Fact]
    public void Court_Street_Denizen_taps_for_another_white_creature_of_yours()
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Court Street Denizen", "{2}{W}");
        Come(game, Creature("Green", cost: "{G}"));
        Come(game, Creature("White", cost: "{W}"), P1);
        Come(game, Thing("Charm", "{W}", "Enchantment"));
        Assert.Equal("UU", Turned(game, foe, mine));
        As(game, Creature("White", cost: "{W}"), "{W}");
        Assert.Equal(("TU", "Foe,White"), (Turned(game, foe, mine), Offer(game)));
    }

    [Fact]
    public void Kapsho_Kitefins_taps_for_itself_and_each_other_creature_of_yours()
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Kapsho Kitefins", "{4}{U}{U}");
        Assert.Equal(("TU", "Foe", "3/3 Flying"), (Turned(game, foe, mine), Offer(game), Is(game, it)));
        Fresh(game, foe);
        Come(game, Creature("Late"), P1);
        Come(game, Thing("Relic", "{1}", "Artifact"));
        Assert.Equal("UU", Turned(game, foe, mine));
        Come(game, Bear);
        Assert.Equal("TU", Turned(game, foe, mine));
    }

    [Fact]
    public void Snare_Tactician_taps_as_you_cycle()
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Snare Tactician", "{2}{W}");
        game.Discard(P0, Held(game, "Cloud of Faeries"));
        Settle(game);
        Pay(game, Held(game, "Cloud of Faeries", P1), "{2}", "cycling", P1);
        Assert.Equal("UU", Turned(game, foe, mine));
        Pay(game, Held(game, "Cloud of Faeries"), "{2}", "cycling");
        Assert.Equal(("TU", "Foe", 1), (Turned(game, foe, mine), Offer(game), Hand(game)));
    }

    [Theory]
    [InlineData("artifact", "T")]
    [InlineData("legend", "T")]
    [InlineData("saga", "T")]
    [InlineData("instant", "U")]
    [InlineData("theirs", "U")]
    [InlineData("put", "U")]
    public void D_Avenant_Trapper_taps_as_you_cast_something_historic(string what, string foe)
    {
        var game = Start(new Do("Mine|Foe"));
        var (theirs, mine) = (Foe(game), Mine(game));
        Play(game, "D'Avenant Trapper", "{2}{W}");
        var spell = what switch
        {
            "artifact" => As(game, Thing("Relic", "{1}", "Artifact"), "{1}", settle: false),
            "legend" => As(game, Legend, "{W}", settle: false),
            "saga" => As(game, Journeys, "{1}{G}", settle: false),
            "instant" => As(game, Trick("{1}", "Instant"), "{1}", settle: false),
            "theirs" => Cast(game, Thing("Relic", "{1}", "Artifact") with { Keywords = ["Flash"] }, P1, settle: false),
            _ => Come(game, Thing("Relic", "{1}", "Artifact")),
        };
        if (foe == "T")
        {
            Top1(game);
            Assert.Equal(("stack", "Foe"), (Where(game, spell), Offer(game)));
        }
        else Settle(game);
        Assert.Equal(foe + "U", Turned(game, theirs, mine));
    }

    [Theory]
    [InlineData("{U}{U}{U}", 0)]
    [InlineData("{3}{U}{U}{U}", 3)]
    public void Gadwick_the_Wizened_draws_x_and_taps_for_blue_spells(string mana, int cards)
    {
        var game = Start(new Do("Plains|Stone"));
        var (stone, plains, mine) = (Stone(game, P1), Put(game, "Plains", P1), Stone(game, name: "Own"));
        var it = As(game, "Gadwick, the Wizened", mana);
        Assert.Equal((cards, 40 - cards, "3/3", "U"), (Hand(game), Library(game), PT(game, it), Turned(game, stone)));
        Spell(game, "{R}");
        Spell(game, "{U}", by: P1);
        Assert.Equal("UUU", Turned(game, stone, plains, mine));
        Spell(game, "{U}", settle: false);
        Top1(game);
        Assert.Equal(("TUU", "Stone", 1), (Turned(game, stone, plains, mine), Offer(game), game.State.Stack.Count));
    }

    [Fact]
    public void Gadwick_the_Wizened_put_onto_the_battlefield_draws_nothing()
    {
        var game = Start();
        Enter(game, "Gadwick, the Wizened");
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(true, "TUTU")]
    [InlineData(false, "UTTU")]
    public void Tectonic_Instability_taps_all_lands_of_the_player_a_land_enters_for(bool mine, string turned)
    {
        var game = Start();
        Play(game, "Tectonic Instability", "{2}{R}");
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Plains", P1), default, Stone(game, mine ? P0 : P1)];
        Settle(game);
        Fresh(game, all[0], all[1]);
        all[2] = mine ? PlayLand(game, "Island") : Put(game, "Island", P1);
        Settle(game);
        Assert.Equal(turned, Turned(game, all));
    }

    [Theory]
    [InlineData("Mine", true, "UTU")]
    [InlineData("Mine", false, "UUU")]
    [InlineData("Foe", true, "TUU")]
    public void Pretenders_Claim_taps_the_defending_players_lands_as_the_creature_is_blocked(string on, bool blocked, string turned)
    {
        var game = Start(new Do(on));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Pretender's Claim", "{1}{B}");
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Plains", P1), Stone(game, P1)];
        var (attacker, blocker) = on == "Mine" ? (mine, foe) : (foe, mine);
        if (on == "Foe") Turn(game, P1);
        Declare(game, attacker);
        Blocks(game, blocked ? [(blocker, attacker)] : []);
        Assert.Equal(turned, Turned(game, all));
    }

    [Theory]
    [InlineData("Small", "T")]
    [InlineData("Big", "U")]
    public void Elite_Scaleguard_bolsters_the_least_and_taps_for_attackers_with_a_counter(string attacks, string foe)
    {
        var game = Start(new Do("Small|Foe"));
        var (small, big, theirs) = (Mine(game, 1, 1, "Small"), Mine(game, 4, 4, "Big"), Foe(game));
        var it = Play(game, "Elite Scaleguard", "{4}{W}");
        Assert.Equal("3/3 4/4 2/3", PTs(game, small, big, it));
        Say(game, "", "Small|Foe");
        Declare(game, attacks == "Small" ? small : big);
        Assert.Equal(foe, Turned(game, theirs));
        if (foe == "T") Assert.Equal("Foe", Offer(game));
    }

    [Fact]
    public void Captain_Americas_Shield_guards_and_taps_as_its_bearer_attacks()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Captain America's Shield", "{2}");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Assert.True(Has(game, it, "Indestructible"));
        Pay(game, it, "{2}", "equip");
        Assert.Equal("2/10 Vigilance; 2/2", Is(game, mine, other));
        Declare(game, other);
        Assert.Equal("TUU", Turned(game, other, mine, foe));
        Strike(game);
        Declare(game, mine);
        Assert.Equal(("UT", "Foe"), (Turned(game, mine, foe), Offer(game)));
    }

    [Fact]
    public void Sentinel_of_the_Eternal_Watch_taps_a_creature_of_the_opponent_in_each_combat_of_theirs()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Sentinel of the Eternal Watch", "{5}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Fight(game, [it]);
        Assert.Equal(("UUU", "20:16"), (Turned(game, it, mine, foe), Lives(game)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("UUT", "Foe"), (Turned(game, it, mine, foe), Offer(game)));
    }

    [Fact]
    public void Roaring_Slagwurm_taps_all_artifacts_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Roaring Slagwurm", "{5}{G}{G}");
        ObjectId[] all = [Stone(game), Stone(game, P1), Charm(game), Foe(game)];
        Assert.Equal("UUUU", Turned(game, all));
        Declare(game, it);
        Assert.Equal(("TTUU", "6/4"), (Turned(game, all), PT(game, it)));
    }

    [Theory]
    [InlineData(true, "UT")]
    [InlineData(false, "TU")]
    public void Harrier_Griffin_must_tap_a_creature_in_your_upkeep_if_need_be_itself(bool other, string turned)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Harrier Griffin", "{5}{W}");
        var foe = other ? Foe(game) : Stone(game, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("UU", Turned(game, it, foe));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((turned, "3/3 Flying"), (Turned(game, it, foe), Is(game, it)));
    }

    [Theory]
    [InlineData(true, "TU", "Foe,Mine")]
    [InlineData(false, "T", "Mine")]
    public void Onslaught_taps_a_creature_for_each_creature_spell_of_yours(bool theirs, string turned, string among)
    {
        var game = Start(new Do("Foe"));
        Play(game, "Onslaught", "{R}");
        var mine = Mine(game);
        ObjectId[] all = theirs ? [Foe(game), mine] : [mine];
        Spell(game, "{1}");
        Cast(game, Creature("Quick") with { Keywords = ["Flash"] }, P1);
        Assert.Equal((theirs ? "UU" : "U", null), (Turned(game, all), Offer(game)));
        foreach (var quick in game.State.Battlefield.Where(x => x.Card.Name == "Quick").ToList()) game.MoveToZone(quick.Id, Zone.Exile);
        var spell = As(game, Creature("Late"), "{1}{G}", settle: false);
        Top1(game);
        Assert.Equal((turned, among, "stack"), (Turned(game, all), Offer(game), Where(game, spell)));
    }

    [Theory]
    [InlineData("{3}{W}", "T")]
    [InlineData("{3}{U}", "U")]
    public void War_Machine_James_Rhodes_may_tap_a_creature_as_he_attacks(string mana, string foe)
    {
        var game = Start(new Do(foe == "T" ? "Foe" : "", few: true));
        var it = Play(game, "War Machine, James Rhodes", mana);
        var theirs = Foe(game);
        Declare(game, it);
        Assert.Equal((foe, "3/2 Flying", "Foe,War Machine, James Rhodes"), (Turned(game, theirs), Is(game, it), Offer(game)));
    }

    [Fact]
    public void High_Speed_Hoverbike_comes_at_any_time_taps_a_creature_and_is_crewed()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game, 1, 1));
        Turn(game, P1);
        var it = Play(game, "High-Speed Hoverbike", "{2}");
        Assert.Equal(("TU", "Colorless Artifact Vehicle"), (Turned(game, foe, mine), Looks(game, it)));
        Turn(game, P0);
        Pay(game, it, "", "crew");
        Assert.Equal(("T", "2/2 Colorless Artifact Creature Vehicle"), (Turned(game, mine), Looks(game, it)));
        Assert.Equal("2/2 Flash,Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P1);
        Assert.False(Now(game, it).IsCreature);
    }

    [Theory]
    [InlineData("P0", "Foe", "TU")]
    [InlineData("P1", "", "UU")]
    public void Timin_Youthful_Geist_may_tap_a_creature_in_each_combat_and_has_a_partner(string finds, string aim, string turned)
    {
        var game = Start(new Do(aim + "|" + finds + "|Rhoda, Geist Avenger", few: true), new Do("Rhoda, Geist Avenger"));
        Top(game, "Rhoda, Geist Avenger", finds == "P0" ? P0 : P1);
        Top(game, "Forest", finds == "P0" ? P0 : P1);
        var it = Play(game, "Timin, Youthful Geist", "{4}{U}");
        Assert.Equal(("Rhoda, Geist Avenger", "3/4 Flying"), (HandOf(game, finds == "P0" ? P0 : P1), Is(game, it)));
        var (foe, mine) = (Foe(game), Mine(game));
        foreach (var who in new[] { P0, P1 })
        {
            Turn(game, who, Step.BeginCombat);
            Assert.Equal(turned, Turned(game, foe, mine));
            Fresh(game, foe);
        }
    }

    [Fact]
    public void Breath_of_the_Sleepless_lets_Spirits_come_in_the_opponents_turn_and_taps_then()
    {
        var game = Start(new Do("Foe"));
        Play(game, "Breath of the Sleepless", "{3}{U}");
        var foe = Foe(game);
        var ghost = Creature("Ghost", type: "Spirit");
        As(game, ghost, "{1}{G}");
        Assert.Equal("U", Turned(game, foe));
        Turn(game, P1);
        Spell(game, "{1}");
        As(game, Bear, "{1}{G}", by: P1);
        Assert.Equal(("U", false), (Turned(game, foe), For(game, Held(game, Bear), "{1}{G}")));
        As(game, ghost, "{1}{G}", settle: false);
        Top1(game);
        Assert.Equal("T", Turned(game, foe));
    }

    [Theory]
    [InlineData("{1}{W}")]
    [InlineData("{1}{U}")]
    public void Curse_of_Chains_taps_the_creature_in_every_upkeep(string mana)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Curse of Chains", mana);
        foreach (var who in new[] { P1, P0 })
        {
            Turn(game, who, Step.Untap);
            Fresh(game, foe);
            Go(game, Step.Upkeep);
            Assert.Equal("TU", Turned(game, foe, other));
        }
    }

    [Fact]
    public void Fleshmad_Steed_is_tapped_as_another_creature_dies()
    {
        var game = Start();
        var it = Play(game, "Fleshmad Steed", "{1}{B}");
        Dies(game, Stone(game));
        game.MoveToZone(Mine(game), Zone.Exile);
        Settle(game);
        Assert.Equal("U", Turned(game, it));
        Dies(game, Foe(game));
        Assert.Equal("T", Turned(game, it));
        Fresh(game, it);
        Dies(game, Mine(game));
        Assert.Equal("T", Turned(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ogre_Recluse_is_tapped_as_any_player_casts_a_spell(bool mine)
    {
        var game = Start();
        var it = Play(game, "Ogre Recluse", "{3}{R}");
        PlayLand(game, "Forest");
        Assert.Equal(("U", "5/4"), (Turned(game, it), PT(game, it)));
        Spell(game, "{1}", by: mine ? P0 : P1);
        Assert.Equal("T", Turned(game, it));
    }

    // ---- Transformed ------------------------------------------------------------------------------------------------

    const string Sleuth = "Daring Sleuth // Bearer of Overwhelming Truths", Landing = "Legion's Landing // Adanto, the First Fort";

    [Fact]
    public void Daring_Sleuth_learns_from_a_Clue_sacrificed()
    {
        var game = Start();
        var it = Play(game, "Daring Sleuth // Bearer of Overwhelming Truths", "{1}{U}");
        Sacrifices(game, Stone(game));
        var clue = Clue(game);
        Assert.Equal("2/1", PT(game, it));
        Pay(game, clue, "{2}");
        Assert.Equal("3/2 Prowess", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal("4/3", PT(game, it));
        As(game, Creature("Late"), "{1}{G}");
        Assert.Equal("4/3", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(("20:16", "Colorless Artifact Clue"), (Lives(game), Made(game)));
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, it));
    }

    [Theory]
    [InlineData(true, "6/5 FirstStrike")]
    [InlineData(false, "3/3")]
    public void Neglected_Heirloom_transforms_with_the_creature_that_bears_it(bool worn, string size)
    {
        var game = Start(new Do(worn ? Sleuth + "|Daring Sleuth" : "Mine"));
        var it = Play(game, "Neglected Heirloom // Ashmouth Blade", "{1}");
        var (sleuth, mine) = (Put(game, Sleuth), Mine(game));
        Pay(game, it, "{1}", "equip");
        Assert.Equal(worn ? "3/2; 2/2" : "2/1; 3/3", Is(game, sleuth, mine));
        Pay(game, Clue(game), "{2}");
        Assert.Equal(size, Is(game, worn ? sleuth : mine).Replace(",Prowess", ""));
        Assert.Equal(!worn, Offered(game, it, "{1}", "equip"));
        if (!worn) return;
        Say(game, "", "Mine");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("3/2 Prowess; 5/5 FirstStrike", Is(game, sleuth, mine));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Legions_Landing_becomes_a_land_as_three_attack(int attackers, bool land)
    {
        var game = Start();
        var it = Play(game, "Legion's Landing // Adanto, the First Fort", "{W}");
        Assert.Equal(("1/1 White Creature Vampire", true), (Made(game), Has(game, Tokens(game)[0].Id, "Lifelink")));
        Declare(game, [.. Enumerable.Range(0, attackers).Select(x => Mine(game, name: $"M{x}"))]);
        Assert.Equal(land, Now(game, it).Types.Contains("Land"));
        if (!land) return;
        Assert.Equal("W", TapsFor(game, it));
        Strike(game);
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal(("1/1 White Creature Vampire, 1/1 White Creature Vampire", true), (Made(game), Tokens(game).All(x => Has(game, x.Id, "Lifelink"))));
    }

    // ---- Unless oil is removed ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Magmatic Sprinter", true, "in", 0, 0)]
    [InlineData("Magmatic Sprinter", false, "hand", 0, 0)]
    [InlineData("Stone", true, "hand", 0, 2)]
    public void Magmatic_Sprinter_goes_home_in_your_end_step_unless_its_own_oil_is_removed(string aim, bool pays, string where, int oil, int other)
    {
        var game = Start(new Do(aim, yes: pays));
        var (stone, foe) = (Stone(game), Foe(game));
        var it = Play(game, "Magmatic Sprinter", "{2}{R}");
        Assert.Equal(("Magmatic Sprinter,Stone", "3/2 Haste", aim == "Stone" ? "2,0" : "0,2"), (Offer(game), Is(game, it), Counted(game, "oil", stone, it)));
        Turn(game, P1, Step.End);
        Assert.Equal("in", Where(game, it));
        Turn(game, P0, Step.End);
        Assert.Equal((where, oil, other), (Where(game, it), Counters(game, it, "oil"), Counters(game, stone, "oil")));
        if (!pays) return;
        Turn(game, P0, Step.End);
        Assert.Equal("hand", Where(game, it));
    }

    // ---- Countered unless someone pays ------------------------------------------------------------------------------

    [Theory]
    [InlineData("{1}", true, "in")]
    [InlineData("{1}", false, "grave")]
    [InlineData("", true, "grave")]
    public void Hope_Ender_Coatl_counters_an_opponents_spell_before_it_resolves_unless_they_pay_one(string mana, bool pays, string where)
    {
        var game = Start(second: new Do(yes: pays));
        var spell = Waiting(game);
        Spell(game, "{1}", settle: false);
        Pool(game, mana, P1);
        var it = Play(game, "Hope-Ender Coatl", "{2}{U}", settle: false);
        Top1(game);
        Assert.Equal(("stack", where == "in" ? "stack" : "grave", "Spell"), (Where(game, it), Where(game, spell), Offer(game)));
        if (where == "in") Assert.Equal(0, game.P1().Pool.Total);
        Settle(game);
        Assert.Equal((where, "2/2 Colorless Creature Eldrazi Snake", "2/2 Flash,Flying"), (Where(game, spell), Looks(game, it), Is(game, it).Replace("Devoid,", "")));
    }

    [Theory]
    [InlineData("{3}", true, "in")]
    [InlineData("{3}", false, "grave")]
    [InlineData("{2}", true, "grave")]
    public void Silumgar_Spell_Eater_turned_face_up_counters_a_spell_unless_its_controller_pays_three(string mana, bool pays, string where)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Way(game, "Silumgar Spell-Eater", "{3}", "face down");
        var spell = Waiting(game);
        Pool(game, mana, P1);
        Unmask(game, it, "{4}{U}");
        Assert.Equal((where, "3/4", 1), (Where(game, spell), PT(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, true, "in", "grave")]
    [InlineData(true, false, "grave", "in")]
    [InlineData(false, true, "grave", "")]
    public void Blood_Funnel_makes_noncreature_spells_cheap_and_wants_a_creature_for_each(bool creature, bool pays, string relic, string fodder)
    {
        var game = Start(new Do(yes: pays));
        Play(game, "Blood Funnel", "{1}{B}");
        var mine = creature ? Lay(game, "my Creature") : [];
        var foe = Foe(game);
        var card = Held(game, Thing("Relic", "{3}", "Artifact"));
        Assert.False(For(game, card, ""));
        As(game, card, "{1}");
        Assert.Equal((relic, fodder, "in"), (Where(game, card), Where(game, mine), Where(game, foe)));
    }

    [Fact]
    public void Blood_Funnel_leaves_creature_spells_and_the_opponents_alone()
    {
        var game = Start(new Do(yes: false));
        Play(game, "Blood Funnel", "{1}{B}");
        var bear = Held(game, Bear);
        Assert.False(For(game, bear, "{G}"));
        As(game, bear, "{1}{G}");
        Turn(game, P1);
        var relic = Held(game, Thing("Relic", "{3}", "Artifact"), P1);
        Assert.False(For(game, relic, "{2}", by: P1));
        As(game, relic, "{3}", by: P1);
        Assert.Equal("in,in", Where(game, bear, relic));
    }

    [Theory]
    [InlineData("Diffusion Sliver", false, "{2}", true, "grave")]
    [InlineData("Diffusion Sliver", false, "{2}", false, "in")]
    [InlineData("Other", false, "{1}", true, "in")]
    [InlineData("Bear", false, "{2}", false, "grave")]
    [InlineData("Other", true, "{2}", false, "grave")]
    public void Diffusion_Sliver_guards_your_Slivers_against_the_opponents_spells(string aim, bool own, string mana, bool pays, string where)
    {
        var game = Start(new Do(aim, yes: false), new Do(aim, yes: pays));
        var it = Play(game, "Diffusion Sliver", "{1}{U}");
        ObjectId[] all = [it, Mine(game, name: "Other", type: "Sliver"), Mine(game, name: "Bear")];
        var bolt = As(game, "Lightning Bolt", "{R}", by: own ? P0 : P1, settle: false);
        Pool(game, mana, own ? P0 : P1);
        Settle(game);
        Assert.Equal((where, "grave"), (Where(game, all.Single(x => game.State.Object(x).Card.Name == aim)), Where(game, bolt)));
    }

    [Theory]
    [InlineData(2, true, "grave", 2)]
    [InlineData(2, false, "in", 0)]
    [InlineData(1, true, "in", 0)]
    public void Diffusion_Sliver_guards_against_abilities_too(int lands, bool pays, string where, int spent)
    {
        var game = Start(second: new Do("Diffusion Sliver", yes: pays));
        var it = Play(game, "Diffusion Sliver", "{1}{U}");
        var (archer, plains) = (Put(game, "Prodigal Pyromancer", P1), Lands(game, lands, "Plains", P1));
        Pay(game, archer, "{T}", by: P1);
        Assert.Equal((where, spent), (Where(game, it), plains.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData("{1}", true, 17)]
    [InlineData("{1}", false, 20)]
    [InlineData("", true, 20)]
    public void Amulet_of_Safekeeping_guards_you_and_weakens_creature_tokens(string mana, bool pays, int life)
    {
        var game = Start(second: new Do("P0", yes: pays));
        Play(game, "Amulet of Safekeeping", "{2}");
        Enter(game, Landing);
        Enter(game, Landing, P1);
        var mine = Mine(game);
        Assert.Equal("0/1,0/1,2/2", string.Join(",", PT(game, Tokens(game)[0].Id), PT(game, Tokens(game, P1)[0].Id), PT(game, mine)));
        Turn(game, P1);
        As(game, "Lava Spike", "{R}", by: P1, settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("P0", 2, 19)]
    [InlineData("P0", 0, 20)]
    [InlineData("P1", 0, 20)]
    public void Amulet_of_Safekeeping_counters_an_ability_aimed_at_you_but_not_one_at_another(string aim, int lands, int life)
    {
        var game = Start(second: new Do(aim));
        Play(game, "Amulet of Safekeeping", "{2}");
        var archer = Put(game, "Prodigal Pyromancer", P1);
        Lands(game, lands, "Plains", P1);
        Pay(game, archer, "{T}", by: P1);
        Assert.Equal((life, aim == "P1" ? 19 : 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, true, "in", 1)]
    [InlineData(2, false, "grave", 2)]
    [InlineData(0, true, "grave", 0)]
    public void Mana_Vortex_is_countered_unless_you_sacrifice_a_land(int lands, bool pays, string where, int left)
    {
        var game = Start(new Do(yes: pays));
        Put(game, "Plains", P1);
        var it = Play(game, "Mana Vortex", "{1}{U}{U}", settle: false);
        Lands(game, lands);
        Settle(game);
        Assert.Equal((where, left, 1), (Where(game, it), On(game, "Forest"), On(game, "Plains", P1)));
    }

    [Fact]
    public void Mana_Vortex_drains_a_land_of_each_player_until_there_is_none()
    {
        var game = Start(new Do("Forest"), new Do("Plains"));
        Lands(game, 2);
        Lands(game, 1, "Plains", P1);
        Lands(game, 1, "Island", P1);
        var it = Put(game, "Mana Vortex");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((2, 0, 1), (On(game, "Forest"), On(game, "Plains", P1), On(game, "Island", P1)));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0, "in"), (On(game, "Forest"), On(game, "Island", P1), Where(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, "grave"), (On(game, "Forest"), Where(game, it)));
    }

    // ---- Damage or life, unless someone pays ------------------------------------------------------------------------

    [Theory]
    [InlineData(2, true, 20, 2)]
    [InlineData(2, false, 17, 0)]
    [InlineData(1, true, 17, 0)]
    public void Hasran_Ogress_hurts_you_as_it_attacks_unless_you_pay_two(int lands, bool pays, int life, int spent)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Hasran Ogress", "{B}{B}");
        var swamps = Lands(game, lands, "Swamp");
        Declare(game, it);
        Assert.Equal((life, spent, "3/2"), (Life(game), swamps.Count(x => Tapped(game, x)), PT(game, it)));
    }

    [Theory]
    [InlineData("Forest", 4, true, 20, 4)]
    [InlineData("Forest", 4, false, 12, 0)]
    [InlineData("Forest", 3, true, 12, 0)]
    [InlineData("Island", 5, true, 12, 0)]
    public void Force_of_Nature_hurts_you_in_your_upkeep_unless_you_pay_four_green(string land, int lands, bool pays, int life, int spent)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Force of Nature", "{2}{G}{G}{G}{G}");
        var all = Lands(game, lands, land);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, "8/8 Trample"), (Life(game), Is(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, spent), (Life(game), all.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData(3, 3, true, 20, 3)]
    [InlineData(3, 3, false, 17, 0)]
    [InlineData(3, 2, true, 17, 0)]
    [InlineData(0, 2, true, 20, 0)]
    [InlineData(0, 2, false, 17, 0)]
    public void Energy_Vortex_hurts_the_opponent_unless_they_pay_for_each_counter(int counters, int lands, bool pays, int life, int spent)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Play(game, "Energy Vortex", "{3}{U}{U}");
        Assert.False(Offered(game, it, "{3}"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(20, Life(game));
        if (counters > 0) Pay(game, it, $"{{{counters}}}", x: true);
        Assert.Equal(counters, Counters(game, it, "vortex"));
        var all = Lands(game, lands, "Plains", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, life, spent, counters, false), (Life(game), Life(game, P1), all.Count(x => Tapped(game, x)), Counters(game, it, "vortex"), Offered(game, it, "{3}")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, life), (Counters(game, it, "vortex"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Soul Barrier", "{2}{U}", 2, true, 20, 2)]
    [InlineData("Soul Barrier", "{2}{U}", 2, false, 18, 0)]
    [InlineData("Soul Barrier", "{2}{U}", 1, true, 18, 0)]
    [InlineData("Isolation Cell", "{4}", 2, true, 20, 2)]
    [InlineData("Isolation Cell", "{4}", 2, false, 18, 0)]
    [InlineData("Isolation Cell", "{4}", 1, true, 18, 0)]
    public void Soul_Barrier_and_Isolation_Cell_tax_the_opponents_creature_spells(string card, string cost, int lands, bool pays, int life, int spent)
    {
        var game = Start(new Do(yes: false), new Do(yes: pays));
        Play(game, card, cost);
        As(game, Bear, "{1}{G}");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:20", Lives(game));
        var spell = As(game, Creature("Spell"), "{1}{G}", by: P1, settle: false);
        var all = Lands(game, lands, "Plains", P1);
        Top1(game);
        Assert.Equal(("stack", 20, life, spent), (Where(game, spell), Life(game), Life(game, P1), all.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData(true, false, "grave,in", 0)]
    [InlineData(true, true, "grave,grave", 1)]
    [InlineData(false, false, "grave,tapped", 0)]
    [InlineData(false, true, "grave,grave", 1)]
    public void Goblin_Flotilla_gives_its_foe_first_strike_unless_you_pay_red(bool attacks, bool pays, string after, int spent)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Goblin Flotilla", "{2}{R}");
        var (foe, mountain) = (Foe(game), Put(game, "Mountain"));
        if (!attacks) Turn(game, P1);
        Fight(game, [attacks ? it : foe], attacks ? (foe, it) : (it, foe));
        Assert.Equal((after, spent, "20:20"), (Where(game, it, foe), Tapped(game, mountain) ? 1 : 0, Lives(game)));
    }

    [Fact]
    public void Goblin_Flotilla_gives_first_strike_to_each_creature_that_blocks_it()
    {
        var game = Start();
        var it = Play(game, "Goblin Flotilla", "{2}{R}");
        var (one, two, idle) = (Foe(game), Foe(game), Foe(game));
        Declare(game, it);
        Blocks(game, (one, it), (two, it));
        Assert.Equal("2/2 FirstStrike; 2/2 FirstStrike; 2/2; 2/2 Islandwalk", Is(game, one, two, idle, it));
    }

    [Theory]
    [InlineData("Island", "")]
    [InlineData("Plains", "Foe")]
    public void Goblin_Flotilla_walks_over_Islands(string land, string blockers)
    {
        var game = Start();
        var it = Play(game, "Goblin Flotilla", "{2}{R}");
        Put(game, land, P1);
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal(blockers, Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData(true, 0, "in", 16)]
    [InlineData(true, 1, "in", 15)]
    [InlineData(false, 0, "grave", 20)]
    public void Combustion_Man_destroys_a_permanent_unless_its_controller_takes_his_power(bool takes, int counters, string where, int life)
    {
        var game = Start(new Do("Stone", yes: false), new Do(yes: takes));
        var it = Play(game, "Combustion Man", "{3}{R}{R}");
        Count(game, it, "+1/+1", counters);
        var stone = Stone(game, P1);
        Declare(game, it);
        Assert.Equal((where, $"20:{life}"), (Where(game, stone), Lives(game)));
    }

    [Theory]
    [InlineData("Plague Fiend", "{1}{B}", 2, true, "in", 20, 2)]
    [InlineData("Plague Fiend", "{1}{B}", 2, false, "grave", 20, 0)]
    [InlineData("Plague Fiend", "{1}{B}", 1, true, "grave", 20, 0)]
    [InlineData("Soul Charmer", "{2}{W}", 2, true, "in", 20, 2)]
    [InlineData("Soul Charmer", "{2}{W}", 2, false, "in", 22, 0)]
    [InlineData("Soul Charmer", "{2}{W}", 1, true, "in", 22, 0)]
    public void Plague_Fiend_and_Soul_Charmer_want_two_of_the_controller_of_what_they_hit(string card, string cost, int lands, bool pays, string where, int life, int spent)
    {
        var game = Start(new Do(yes: !pays), new Do(yes: pays));
        var it = Play(game, card, cost);
        var (foe, own) = (Foe(game, 0, 9), Lands(game, 2));
        var all = Lands(game, lands, "Plains", P1);
        Hit(game, it, foe, 1);
        Assert.Equal(("in", 20), (Where(game, foe), Life(game)));
        Fight(game, [it], (foe, it));
        Assert.Equal((where, life, spent, "UU"), (Where(game, foe), Life(game), all.Count(x => Tapped(game, x)), Turned(game, own)));
    }

    [Theory]
    [InlineData(2, true, 15, 1)]
    [InlineData(2, false, 13, 2)]
    [InlineData(0, true, 15, 0)]
    public void Tomb_Blade_drains_for_each_creature_unless_one_is_sacrificed(int creatures, bool pays, int life, int left)
    {
        var game = Start(second: new Do(yes: pays));
        for (var i = 0; i < creatures; i++) Foe(game);
        Mine(game);
        var it = Play(game, "Tomb Blade", "{4}{B}{B}");
        Fight(game, [it]);
        Assert.Equal(($"20:{life}", left, 1, "5/4 Flying"), (Lives(game), On(game, "Foe", P1), On(game, "Mine"), Is(game, it)));
    }

    [Fact]
    public void Tomb_Blade_is_unearthed_for_a_turn()
    {
        var game = Start();
        var it = Grave(game, "Tomb Blade");
        Pay(game, it, "{6}{B}{B}");
        Assert.Equal(("in", true), (Where(game, it), Has(game, it, "Haste")));
        Go(game, Step.End);
        Assert.Equal("exile", Where(game, it));
    }

    [Theory]
    [InlineData("Sacrifice", true, 20, "grave,in,hand")]
    [InlineData("Discard", true, 20, "in,in,grave")]
    [InlineData("", false, 17, "in,in,hand")]
    public void Thornplate_Intimidator_drains_three_unless_the_opponent_gives_something_up(string says, bool pays, int life, string after)
    {
        var game = Start(new Do(yes: false), new Do("Stone|Trick", says: says, yes: pays));
        ObjectId[] all = [Stone(game, P1), Put(game, "Plains", P1), Held(game, Trick(), P1)];
        var it = Play(game, "Thornplate Intimidator", "{3}{B}");
        Assert.Equal(($"20:{life}", after, "4/3", ""), (Lives(game), Where(game, all), PT(game, it), Made(game)));
    }

    [Fact]
    public void Thornplate_Intimidator_with_its_offspring_drains_twice_and_a_land_is_not_enough()
    {
        var game = Start();
        Put(game, "Plains", P1);
        var it = As(game, "Thornplate Intimidator", "{6}{B}");
        Assert.Equal(("20:14", "1/1 Black Creature Rat Rogue", 1, "4/3"), (Lives(game), Made(game), On(game, "Plains", P1), PT(game, it)));
    }

    [Theory]
    [InlineData(true, 2, true, "18:20")]
    [InlineData(true, 2, false, "16:20")]
    [InlineData(false, 2, true, "20:18")]
    [InlineData(false, 4, true, "20:20")]
    public void Phyrexian_Tyranny_wants_two_mana_or_two_life_for_each_card_drawn(bool mine, int lands, bool pays, string lives)
    {
        var game = Start(new Do(yes: mine && pays), new Do(yes: !mine && pays));
        Play(game, "Phyrexian Tyranny", "{U}{B}{R}");
        var who = mine ? P0 : P1;
        var all = Lands(game, lands, "Plains", who);
        Draws(game, 2, who);
        Assert.Equal((lives, pays ? lands : 0), (Lives(game), all.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData("their Charm", 2, true, "20:20")]
    [InlineData("their Charm", 2, false, "20:18")]
    [InlineData("their Charm", 1, true, "20:18")]
    [InlineData("my Charm", 2, true, "20:20")]
    [InlineData("my Charm", 0, true, "18:20")]
    public void Power_Taint_drains_the_controller_of_the_enchantment_in_their_upkeep(string charm, int lands, bool pays, string lives)
    {
        var mine = charm.StartsWith("my");
        var game = Start(new Do("Charm", yes: mine && pays), new Do(yes: !mine && pays));
        Lay(game, charm);
        Play(game, "Power Taint", "{1}{U}");
        var (who, other) = mine ? (P0, P1) : (P1, P0);
        var all = Lands(game, lands, "Plains", who);
        Turn(game, other, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, who, Step.Upkeep);
        Assert.Equal((lives, lives == "20:20" ? 2 : 0), (Lives(game), all.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Power_Taint_has_cycling()
    {
        var game = Start();
        var it = Held(game, "Power Taint");
        Pay(game, it, "{2}", "cycling");
        Assert.Equal(("grave", 1, 39), (Where(game, it), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(3, true, 20, 0)]
    [InlineData(3, false, 17, 3)]
    [InlineData(2, true, 17, 2)]
    public void Archfiend_of_Spite_costs_as_many_permanents_or_as_much_life_as_it_was_hurt(int stones, bool pays, int life, int left)
    {
        var game = Start(second: new Do(yes: pays));
        var (foe, mine) = (Foe(game, 3, 3), Mine(game));
        for (var i = 0; i < stones; i++) Stone(game, P1);
        var it = Play(game, "Archfiend of Spite", "{5}{B}{B}");
        Hit(game, mine, it, 2);
        Assert.Equal(("20:20", "6/6 Flying"), (Lives(game), Is(game, it)));
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(($"20:{life}", "in,in,grave", left), (Lives(game), Where(game, it, mine, foe), On(game, "Stone", P1)));
    }

    [Fact]
    public void Archfiend_of_Spite_has_its_price_even_as_it_dies()
    {
        var game = Start(second: new Do(yes: false));
        var (foe, it) = (Foe(game, 7, 7), Put(game, "Archfiend of Spite"));
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(("grave", "20:13"), (Where(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(true, "{3}{B}{B}", "in")]
    [InlineData(true, "{4}{B}", "grave")]
    [InlineData(false, "{3}{B}{B}", "grave")]
    public void Archfiend_of_Spite_has_madness(bool yes, string mana, string where)
    {
        var game = Start(new Do(yes: yes));
        var it = Held(game, "Archfiend of Spite");
        Pool(game, mana);
        game.Discard(P0, it);
        Settle(game);
        Assert.Equal((where, where == "in" ? 0 : 5), (Where(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("{3}", true, "in")]
    [InlineData("{3}", false, "grave")]
    [InlineData("{2}", true, "grave")]
    public void Complicate_counters_a_spell_unless_its_controller_pays_three(string mana, bool pays, string where)
    {
        var game = Start(new Do("Spell"), new Do(yes: pays));
        var spell = Waiting(game);
        Pool(game, mana, P1);
        Play(game, "Complicate", "{2}{U}");
        Assert.Equal(where, Where(game, spell));
    }

    [Theory]
    [InlineData("{1}", true, true, "in")]
    [InlineData("{1}", false, true, "grave")]
    [InlineData("", true, true, "grave")]
    [InlineData("", true, false, "in")]
    public void Complicate_cycled_may_counter_a_spell_unless_its_controller_pays_one(string mana, bool pays, bool may, string where)
    {
        var game = Start(new Do("Spell", yes: may), new Do(yes: pays));
        var spell = Waiting(game);
        Pool(game, mana, P1);
        Pay(game, Held(game, "Complicate"), "{2}{U}", "cycling");
        Assert.Equal((where, 1), (Where(game, spell), Hand(game)));
    }

    // ---- Sacrificed or tapped, unless something is done -----------------------------------------------------------

    static readonly Dictionary<string, (string Cost, string Is)> _printed = new()
    {
        ["Faerie Impostor"] = ("{U}", "2/1 Flying"), ["Glint Hawk"] = ("{W}", "2/2 Flying"), ["Bull Elephant"] = ("{3}{G}", "4/4"), ["Drake Familiar"] = ("{1}{U}", "2/1 Flying"),
        ["Harvest Wurm"] = ("{1}{G}", "3/2"), ["Crosis's Catacombs"] = ("", "0/0"), ["Archway Commons"] = ("", "0/0"), ["Balduvian Horde"] = ("{2}{R}{R}", "5/5"), ["Drekavac"] = ("{1}{B}", "3/3"),
        ["Fallow Wurm"] = ("{2}{G}", "4/4"), ["Hecatomb"] = ("{1}{B}{B}", "0/0"), ["Plant Elemental"] = ("{1}{G}", "3/4"), ["Megatherium"] = ("{2}{G}", "4/4 Trample"),
        ["Gurzigost"] = ("{3}{G}{G}", "6/8"), ["Living Tsunami"] = ("{2}{U}{U}", "4/4 Flying"), ["Waterspout Djinn"] = ("{2}{U}{U}", "4/4 Flying"), ["Anurid Scavenger"] = ("{2}{G}", "3/3"),
        ["Cosmic Larva"] = ("{1}{R}{R}", "7/6 Trample"), ["Koskun Falls"] = ("{2}{B}{B}", "0/0"), ["Fettergeist"] = ("{2}{U}", "3/4 Flying"), ["Extravagant Spirit"] = ("{3}{U}", "4/4 Flying"),
        ["Heavyweight Demolisher"] = ("{7}", "8/6 Menace"), ["Thing from the Deep"] = ("{6}{U}{U}{U}", "9/9"),
    };

    static void Sized(Game game, ObjectId id)
    {
        if (In(game, id) == Zone.Battlefield)
            Assert.Equal(_printed[game.State.Object(id).Card.Name].Is, Is(game, id).Replace(" Protection,ProtectionFromBlack", ""));
    }

    [Theory]
    [InlineData("Faerie Impostor", "my Creature", true, "in,hand")]
    [InlineData("Faerie Impostor", "my Creature", false, "grave,in")]
    [InlineData("Faerie Impostor", "their Creature,my Stone", true, "grave,in,in")]
    [InlineData("Glint Hawk", "my Stone", true, "in,hand")]
    [InlineData("Glint Hawk", "my Stone", false, "grave,in")]
    [InlineData("Glint Hawk", "their Stone,my Charm", true, "grave,in,in")]
    [InlineData("Bull Elephant", "my Forest,my Forest", true, "in,hand,hand")]
    [InlineData("Bull Elephant", "my Forest,my Forest", false, "grave,in,in")]
    [InlineData("Bull Elephant", "my Forest,my Island,their Forest", true, "grave,in,in,in")]
    [InlineData("Drake Familiar", "their Charm", true, "in,hand")]
    [InlineData("Drake Familiar", "my Charm", true, "in,hand")]
    [InlineData("Drake Familiar", "my Charm", false, "grave,in")]
    [InlineData("Drake Familiar", "my Stone", true, "grave,in")]
    [InlineData("Harvest Wurm", "grave Forest,grave Creature", true, "in,hand,grave")]
    [InlineData("Harvest Wurm", "grave Forest", false, "grave,grave")]
    [InlineData("Harvest Wurm", "grave Archway Commons,my Forest", true, "grave,grave,in")]
    [InlineData("Crosis's Catacombs", "tapped Forest", true, "in,hand")]
    [InlineData("Crosis's Catacombs", "my Forest", false, "grave,in")]
    [InlineData("Crosis's Catacombs", "my Lair,their Plains", true, "grave,in,in")]
    [InlineData("Balduvian Horde", "hand Trick", true, "in,grave")]
    [InlineData("Balduvian Horde", "hand Trick", false, "grave,hand")]
    [InlineData("Balduvian Horde", "", true, "grave")]
    [InlineData("Drekavac", "hand Creature,hand Trick", true, "in,hand,grave")]
    [InlineData("Drekavac", "hand Forest", true, "in,grave")]
    [InlineData("Drekavac", "hand Creature", true, "grave,hand")]
    [InlineData("Drekavac", "hand Trick", false, "grave,hand")]
    [InlineData("Fallow Wurm", "hand Trick,hand Forest", true, "in,hand,grave")]
    [InlineData("Fallow Wurm", "hand Trick", true, "grave,hand")]
    [InlineData("Fallow Wurm", "hand Forest", false, "grave,hand")]
    [InlineData("Hecatomb", "my Creature,my Creature,my Creature,my Creature,their Creature", true, "in,grave,grave,grave,grave,in")]
    [InlineData("Hecatomb", "my Creature,my Creature,my Creature,my Creature", false, "grave,in,in,in,in")]
    [InlineData("Hecatomb", "my Creature,my Creature,my Creature,their Creature", true, "grave,in,in,in,in")]
    [InlineData("Plant Elemental", "my Island,my Forest", true, "in,in,grave")]
    [InlineData("Plant Elemental", "my Forest", false, "grave,in")]
    [InlineData("Plant Elemental", "my Island,their Forest", true, "grave,in,in")]
    [InlineData("Archway Commons", "my Forest", true, "tapped,tapped")]
    [InlineData("Archway Commons", "my Forest", false, "grave,in")]
    [InlineData("Archway Commons", "tapped Forest", true, "grave,tapped")]
    [InlineData("Megatherium", "hand Trick,hand Trick,my Forest,my Forest", true, "in,hand,hand,tapped,tapped")]
    [InlineData("Megatherium", "hand Trick,hand Trick,my Forest,my Forest", false, "grave,hand,hand,in,in")]
    [InlineData("Megatherium", "hand Trick,hand Trick,my Forest", true, "grave,hand,hand,in")]
    [InlineData("Megatherium", "my Forest", true, "in,in")]
    public void What_enters_is_sacrificed_unless_its_price_is_paid(string card, string things, bool pays, string after)
    {
        var game = Start(new Do(yes: pays));
        ObjectId it;
        if (_printed[card].Cost != "") it = Play(game, card, _printed[card].Cost, settle: false);
        else
        {
            it = Held(game, card);
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it), P0);
        }
        var all = Lay(game, things);
        Settle(game);
        Assert.Equal(after, Where(game, [it, .. all]));
        Sized(game, it);
    }

    [Theory]
    [InlineData("Gurzigost", "grave Trick,grave Creature", true, "in,library,library")]
    [InlineData("Gurzigost", "grave Trick,grave Creature", false, "grave,grave,grave")]
    [InlineData("Gurzigost", "grave Trick,hand Trick", true, "grave,grave,hand")]
    [InlineData("Living Tsunami", "my Forest", true, "in,hand")]
    [InlineData("Living Tsunami", "my Forest", false, "grave,in")]
    [InlineData("Living Tsunami", "their Plains,my Stone", true, "grave,in,in")]
    [InlineData("Waterspout Djinn", "my Island", true, "in,hand")]
    [InlineData("Waterspout Djinn", "my Island", false, "grave,in")]
    [InlineData("Waterspout Djinn", "tapped Island,my Forest,their Island", true, "grave,tapped,in,in")]
    [InlineData("Anurid Scavenger", "grave Trick", true, "in,library")]
    [InlineData("Anurid Scavenger", "grave Trick", false, "grave,grave")]
    [InlineData("Anurid Scavenger", "hand Trick", true, "grave,hand")]
    [InlineData("Cosmic Larva", "my Forest,my Island", true, "in,grave,grave")]
    [InlineData("Cosmic Larva", "my Forest,my Island", false, "grave,in,in")]
    [InlineData("Cosmic Larva", "my Forest,their Plains", true, "grave,in,in")]
    [InlineData("Koskun Falls", "my Creature", true, "in,tapped")]
    [InlineData("Koskun Falls", "my Creature", false, "grave,in")]
    [InlineData("Koskun Falls", "tapped Creature,their Creature", true, "grave,tapped,in")]
    [InlineData("Fettergeist", "my Creature,my Creature,their Creature,my Forest,my Forest", true, "in,in,in,in,tapped,tapped")]
    [InlineData("Fettergeist", "my Creature,my Forest", false, "grave,in,in")]
    [InlineData("Fettergeist", "my Creature,my Creature,my Forest", true, "grave,in,in,in")]
    [InlineData("Extravagant Spirit", "hand Trick,hand Trick,my Forest,my Forest,my Forest", true, "in,hand,hand,tapped,tapped,in")]
    [InlineData("Extravagant Spirit", "hand Trick,my Forest", false, "grave,hand,in")]
    [InlineData("Extravagant Spirit", "hand Trick,hand Trick,my Forest", true, "grave,hand,hand,in")]
    [InlineData("Heavyweight Demolisher", "my Forest,my Forest,my Forest", true, "in,tapped,tapped,tapped")]
    [InlineData("Heavyweight Demolisher", "my Forest,my Forest,my Forest", false, "tapped,in,in,in")]
    [InlineData("Heavyweight Demolisher", "my Forest,my Forest", true, "tapped,in,in")]
    public void In_your_upkeep_it_is_sacrificed_or_tapped_unless_its_price_is_paid(string card, string things, bool pays, string after)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, card, _printed[card].Cost);
        var all = Lay(game, things);
        var before = Where(game, [it, .. all]);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(before, Where(game, [it, .. all]));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(after, Where(game, [it, .. all]));
        Sized(game, it);
    }

    [Theory]
    [InlineData("my Island,my Forest", true, "tapped,grave,in")]
    [InlineData("my Island", false, "grave,in")]
    [InlineData("my Forest,their Island", true, "grave,in,in")]
    public void Thing_from_the_Deep_is_sacrificed_as_it_attacks_unless_an_Island_is(string things, bool pays, string after)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Thing from the Deep", _printed["Thing from the Deep"].Cost);
        var all = Lay(game, things);
        Declare(game, it);
        Assert.Equal(after, Where(game, [it, .. all]));
        Sized(game, it);
    }

    [Theory]
    [InlineData("dies", true, "grave,grave")]
    [InlineData("dies", false, "grave,hand")]
    [InlineData("taken", true, "in,grave")]
    [InlineData("taken", false, "in,hand")]
    public void Fallow_Wurm_gone_or_taken_may_still_cost_its_card(string what, bool pays, string after)
    {
        var game = Start(new Do(yes: pays), new Do(yes: !pays));
        var it = Play(game, "Fallow Wurm", "{2}{G}", settle: false);
        var land = Held(game, "Forest");
        Held(game, "Forest", P1);
        ResolveTop(game);
        Assert.Equal(("in", 1), (Where(game, it), game.State.Stack.Count));
        if (what == "dies") game.MoveToZone(it, Zone.Graveyard);
        else game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal((after, 1), (Where(game, it, land), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Crosis's Catacombs", "BRU", "Land Lair")]
    [InlineData("Archway Commons", "BGRUW", "Land")]
    public void Crosiss_Catacombs_and_Archway_Commons_tap_for_their_colors(string card, string colors, string type)
    {
        var game = Start(new Do());
        var it = Put(game, card);
        Assert.Equal((colors, $"Colorless {type}"), (TapsFor(game, it), Looks(game, it)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Bebop_and_Rocksteady_cost_a_permanent_or_a_card_as_they_attack_or_block(bool attack, bool discard)
    {
        var game = Start(new Do("Stone", yes: discard));
        var it = Play(game, "Bebop & Rocksteady", attack ? "{1}{B}{G}" : "{1}{G}{G}");
        var (stone, card, foe) = (Stone(game), Held(game, Trick()), Foe(game));
        Assert.Equal("7/5", PT(game, it));
        if (attack) Declare(game, it);
        else
        {
            Turn(game, P1);
            Declare(game, foe);
            Assert.Equal(("in", "hand"), (Where(game, stone), Where(game, card)));
            Assert.Equal("Bebop & Rocksteady", Blocks(game, (it, foe)));
        }
        Assert.Equal(discard ? "in,grave" : "grave,hand", Where(game, stone, card));
    }

    [Theory]
    [InlineData(3, true, "in", 3)]
    [InlineData(3, false, "grave", 0)]
    [InlineData(2, true, "grave", 0)]
    public void Rishadan_Brigand_costs_the_opponent_a_permanent_unless_they_pay_three(int lands, bool pays, string stone, int spent)
    {
        var game = Start(new Do("Foe"), new Do("Stone", yes: pays));
        var it = Play(game, "Rishadan Brigand", "{4}{U}", settle: false);
        var (thing, foe, mine) = (Stone(game, P1), Foe(game), Stone(game));
        var all = Lands(game, lands, "Plains", P1);
        Settle(game);
        Assert.Equal((stone, "in,in", spent, "3/2 Flying"), (Where(game, thing), Where(game, foe, mine), all.Count(x => Tapped(game, x)), Is(game, it)));
        var bird = Foe(game, name: "Bird", keywords: "Flying");
        Turn(game, P1);
        Declare(game, foe, bird);
        Combat(game, Step.DeclareBlockers, [], (it, foe));
        Assert.Null(game.State.Object(it).Blocking);
        Combat(game, Step.DeclareBlockers, [], (it, bird));
        Assert.Equal(bird, game.State.Object(it).Blocking);
    }

    [Theory]
    [InlineData(1, true, "in", 1)]
    [InlineData(1, false, "grave", 0)]
    [InlineData(0, true, "grave", 0)]
    public void Spelltithe_Enforcer_costs_the_opponent_a_permanent_for_each_spell_unless_they_pay_one(int lands, bool pays, string stone, int spent)
    {
        var game = Start(new Do(yes: false), new Do("Stone", yes: pays));
        var it = Play(game, "Spelltithe Enforcer", "{3}{W}{W}");
        var (thing, foe, mine) = (Stone(game, P1), Foe(game), Stone(game));
        Spell(game, "{1}");
        Assert.Equal(("in,in,in", "3/3"), (Where(game, thing, foe, mine), PT(game, it)));
        Spell(game, "{1}", by: P1, settle: false);
        var all = Lands(game, lands, "Plains", P1);
        Settle(game);
        Assert.Equal((stone, "in,in", spent), (Where(game, thing), Where(game, foe, mine), all.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 20)]
    public void Gurzigost_may_strike_as_though_it_were_not_blocked(bool may, int life)
    {
        var game = Start(new Do(yes: may));
        var it = Play(game, "Gurzigost", "{3}{G}{G}");
        var foe = Foe(game, 0, 9);
        Assert.False(Offered(game, it, "{G}{G}"));
        var card = Held(game, Trick());
        Pay(game, it, "{G}{G}");
        Assert.Equal("grave", Where(game, card));
        Fight(game, [it], (foe, it));
        Assert.Equal(($"20:{life}", may ? 0 : 6), (Lives(game), Damage(game, foe)));
        if (!may) return;
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Fight(game, [it], (foe, it));
        Assert.Equal((14, 6), (Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Gurzigost_puts_the_two_cards_on_the_bottom()
    {
        var game = Start();
        Put(game, "Gurzigost");
        Lay(game, "grave Trick,grave Creature");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Creature,Trick", Bottoms(game, 2));
    }

    [Fact]
    public void Anurid_Scavenger_is_protected_from_black_and_its_card_goes_to_the_bottom()
    {
        var game = Start();
        var it = Put(game, "Anurid Scavenger");
        var (black, green) = (Foe(game, name: "Black", cost: "{B}"), Foe(game));
        Hit(game, black, it, 2);
        Assert.Equal(0, Damage(game, it));
        Hit(game, green, it, 2);
        Assert.Equal(2, Damage(game, it));
        Lay(game, "grave Trick");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Trick", Bottoms(game, 1));
    }

    [Theory]
    [InlineData("mine", "Forest", true, "in", "grave")]
    [InlineData("mine", "Forest", false, "grave", "hand")]
    [InlineData("mine", "Trick", true, "grave", "hand")]
    [InlineData("theirs", "Forest", true, "in", "grave")]
    [InlineData("theirs", "Forest", false, "grave", "hand")]
    public void Cursed_Monstrosity_targeted_is_sacrificed_unless_a_land_card_is_discarded(string whose, string card, bool pays, string where, string held)
    {
        var game = Start(new Do("Cursed Monstrosity", yes: pays), new Do("Cursed Monstrosity"));
        var it = Play(game, "Cursed Monstrosity", "{4}{B}");
        var inHand = Lay(game, "hand " + card)[0];
        Assert.Equal("4/3 Flying", Is(game, it));
        if (whose == "mine") Cast(game, "Brute Strength");
        else Pay(game, Put(game, "Prodigal Pyromancer", P1), "{T}", by: P1);
        Assert.Equal((where, held), (Where(game, it), Where(game, inHand)));
        if (where == "in") Assert.Equal(whose == "mine" ? (7, 0) : (4, 1), (Now(game, it).Power, Damage(game, it)));
    }

    [Theory]
    [InlineData("my Stone", true, "in", 1)]
    [InlineData("my Stone", false, "grave", 2)]
    [InlineData("their Stone", true, "grave", 2)]
    public void Chisei_Heart_of_Oceans_is_kept_for_a_counter_of_any_kind(string on, bool pays, string where, int left)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Chisei, Heart of Oceans", "{2}{U}{U}");
        var stone = Lay(game, on)[0];
        Count(game, stone, "charge", 2);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((2, "4/4 Flying"), (Counters(game, stone, "charge"), Is(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((where, left), (Where(game, it), Counters(game, stone, "charge")));
    }

    [Theory]
    [InlineData(true, "in", 3)]
    [InlineData(false, "grave", 0)]
    public void Junk_Golem_lives_on_its_counters(bool pays, string where, int left)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Junk Golem", "{4}");
        Assert.Equal(("3/3", 3, false), (PT(game, it), Counters(game, it), Offered(game, it, "{1}")));
        Held(game, Trick());
        Pay(game, it, "{1}");
        Assert.Equal((4, 0), (Counters(game, it), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((where, left), (Where(game, it), Counters(game, it)));
    }

    [Fact]
    public void Hecatomb_taps_Swamps_for_damage()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Hecatomb", "{1}{B}{B}", settle: false);
        Lay(game, "my Creature,my Creature,my Creature,my Creature");
        Settle(game);
        var others = Lay(game, "my Forest,their Swamp,tapped Swamp");
        Assert.False(Offered(game, it));
        var swamp = Put(game, "Swamp");
        Pay(game, it);
        Assert.Equal(("20:19", "tapped", "in,in,tapped"), (Lives(game), Where(game, swamp), Where(game, others)));
    }

    [Theory]
    [InlineData(2, 4, true, 2, 4)]
    [InlineData(2, 4, false, 0, 0)]
    [InlineData(1, 1, true, 0, 0)]
    public void Koskun_Falls_taxes_each_creature_that_attacks_you(int creatures, int lands, bool pays, int attacking, int spent)
    {
        var game = Start(second: new Do(yes: pays));
        Play(game, "Koskun Falls", "{2}{B}{B}");
        var foes = Enumerable.Range(0, creatures).Select(x => Foe(game, name: $"F{x}")).ToArray();
        var all = Lands(game, lands, "Plains", P1);
        Turn(game, P1);
        Declare(game, foes);
        Assert.Equal((attacking, spent), (game.State.Battlefield.Count(x => x.Attacking), all.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Koskun_Falls_leaves_its_own_player_free_and_falls_to_a_newer_world()
    {
        var game = Start();
        var it = Put(game, "Koskun Falls");
        Assert.Equal("Mine", Declare(game, Mine(game)));
        var newer = Put(game, "Koskun Falls", P1);
        Settle(game);
        Assert.Equal("grave,in", Where(game, it, newer));
    }

    [Theory]
    [InlineData(true, "in", 0)]
    [InlineData(false, "grave", 2)]
    public void Lathnu_Hellion_is_fed_energy_in_your_end_step(bool pays, string where, int left)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Lathnu Hellion", "{2}{R}");
        Assert.Equal(("4/4 Haste", 2), (Is(game, it), game.P0().Energy));
        Turn(game, P1, Step.End);
        Assert.Equal(("in", 2), (Where(game, it), game.P0().Energy));
        Turn(game, P0, Step.End);
        Assert.Equal((where, left), (Where(game, it), game.P0().Energy));
        if (!pays) return;
        Turn(game, P0, Step.End);
        Assert.Equal("grave", Where(game, it));
    }

    [Theory]
    [InlineData("my Island,my Forest", true, "in,grave,in", 20)]
    [InlineData("my Island", false, "grave,in", 14)]
    [InlineData("my Forest", true, "grave,in", 14)]
    public void Elder_Spawn_wants_an_Island_or_turns_on_you(string things, bool pays, string after, int life)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Elder Spawn", "{4}{U}{U}{U}");
        var all = Lay(game, things);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((after, $"{life}:20"), (Where(game, [it, .. all]), Lives(game)));
    }

    [Theory]
    [InlineData("{R}", "")]
    [InlineData("{G}", "Foe")]
    public void Elder_Spawn_is_not_blocked_by_red_creatures(string cost, string blockers)
    {
        var game = Start();
        var it = Put(game, "Elder Spawn");
        var foe = Foe(game, cost: cost);
        Declare(game, it);
        Assert.Equal((blockers, "6/6"), (Blocks(game, (foe, it)), PT(game, it)));
    }

    [Theory]
    [InlineData(3, true, "in,tapped,tapped,tapped", "in,in")]
    [InlineData(3, false, "tapped,in,in,in", "grave,in")]
    [InlineData(2, true, "tapped,in,in", "grave,in")]
    public void Demonic_Hordes_unpaid_are_tapped_and_take_a_land_the_opponent_chooses(int swamps, bool pays, string after, string others)
    {
        var game = Start(new Do("Swamp", yes: pays), new Do("Island|Swamp"));
        var it = Play(game, "Demonic Hordes", "{3}{B}{B}{B}");
        var (all, rest) = (Lands(game, swamps, "Swamp"), Lay(game, "my Island,their Plains"));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((after, others, "5/5"), (Where(game, [it, .. all]), Where(game, rest), PT(game, it)));
    }

    [Fact]
    public void Demonic_Hordes_destroy_a_land()
    {
        var game = Start(new Do("Foe|Plains"));
        var it = Put(game, "Demonic Hordes");
        var (foe, plains) = (Foe(game), Put(game, "Plains", P1));
        Pay(game, it, "{T}");
        Assert.Equal("in,grave", Where(game, foe, plains));
    }

    [Theory]
    [InlineData("my Creature", true, "in,grave", "3/3")]
    [InlineData("my Creature", false, "tapped,in", "2/2")]
    [InlineData("their Creature", true, "tapped,in", "2/2")]
    public void Apocalypse_Demon_is_as_big_as_your_graveyard_and_wants_a_creature(string things, bool pays, string after, string size)
    {
        var game = Start(new Do(yes: pays));
        Lay(game, "grave Trick,grave Creature");
        Grave(game, Trick(), P1);
        var it = Play(game, "Apocalypse Demon", "{4}{B}{B}");
        Assert.Equal(("2/2 Flying", "2/2"), (Is(game, it), PT(game, Held(game, "Apocalypse Demon"))));
        var all = Lay(game, things);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((after, size), (Where(game, [it, .. all]), PT(game, it)));
    }

    [Theory]
    [InlineData(20, true, "in", 19)]
    [InlineData(20, false, "tapped", 20)]
    public void Carnophage_is_fed_a_life_or_tapped(int life, bool pays, string after, int left)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Carnophage", "{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("in", life, "2/2"), (Where(game, it), Life(game), PT(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((after, left), (Where(game, it), Life(game)));
    }

    [Theory]
    [InlineData(true, "in", 1)]
    [InlineData(false, "tapped", 2)]
    public void Electrozoa_is_fed_energy_in_your_first_main_phase_or_tapped(bool pays, string after, int left)
    {
        var game = Start(new Do(yes: pays));
        Turn(game, P1);
        var it = Play(game, "Electrozoa", "{2}{U}");
        Assert.Equal(("3/1 Flash,Flying", 2), (Is(game, it), game.P0().Energy));
        Turn(game, P1, Step.Main1);
        Assert.Equal(("in", 2), (Where(game, it), game.P0().Energy));
        Turn(game, P0, Step.Main1);
        Assert.Equal((after, left), (Where(game, it), game.P0().Energy));
        Fresh(game, it);
        Go(game, Step.Main2);
        Assert.Equal(("in", left), (Where(game, it), game.P0().Energy));
    }

    [Fact]
    public void Heavyweight_Demolisher_is_unearthed_for_a_turn()
    {
        var game = Start();
        var it = Grave(game, "Heavyweight Demolisher");
        Pay(game, it, "{6}{R}{R}");
        Assert.Equal(("in", "8/6 Haste,Menace"), (Where(game, it), Is(game, it)));
        Go(game, Step.End);
        Assert.Equal("exile", Where(game, it));
    }

    // ---- A saga and a siege ---------------------------------------------------------------------------------------

    [Fact]
    public void Azusas_Many_Journeys_gives_a_land_then_life_then_the_Seeker()
    {
        var game = Start();
        Tire(game, PlayLand(game, "Forest"));
        var late = Held(game, "Forest");
        Assert.False(Playable(game, late));
        var it = Way(game, "Azusa's Many Journeys // Likeness of the Seeker", "{1}{G}", null);
        Assert.Equal((1, true), (Counters(game, it, "lore"), Playable(game, late)));
        Land(game, late);
        Assert.False(Playable(game, Held(game, "Forest")));
        Turn(game, P1, Step.Main1);
        Assert.Equal((1, 20), (Counters(game, it, "lore"), Life(game)));
        Turn(game, P0, Step.Main1);
        Assert.Equal((2, 23), (Counters(game, it, "lore"), Life(game)));
        PlayLand(game, "Forest");
        Assert.False(Playable(game, Held(game, "Forest")));
        Turn(game, P0, Step.Main1);
        Assert.Equal((23, "3/3 Green Creature Enchantment Human Monk"), (Life(game), Looks(game, it)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 4)]
    public void Likeness_of_the_Seeker_blocked_untaps_three_lands(bool blocked, int tapped)
    {
        var game = Start(new Do("Forest"));
        var it = Put(game, "Azusa's Many Journeys // Likeness of the Seeker");
        for (var i = 0; i < 3; i++) Turn(game, P0, Step.Main1);
        Assert.Equal("3/3", PT(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        var (lands, stone, plains, foe) = (Lands(game, 4), Stone(game), Put(game, "Plains", P1), Foe(game));
        Tire(game, [.. lands, stone, plains]);
        Declare(game, it);
        Blocks(game, blocked ? [(foe, it)] : []);
        Assert.Equal((tapped, "TTT"), (lands.Count(x => Tapped(game, x)), Turned(game, it, stone, plains)));
    }

    [Fact]
    public void Invasion_of_Segovia_brings_two_Krakens()
    {
        var game = Start();
        var it = Play(game, "Invasion of Segovia // Caetus, Sea Tyrant of Segovia", "{2}{U}");
        Assert.Equal(("in", "1/1 Blue Creature Kraken, 1/1 Blue Creature Kraken", true), (Where(game, it), Made(game), Tokens(game).All(x => Has(game, x.Id, "Trample"))));
    }

    [Fact]
    public void Caetus_Sea_Tyrant_of_Segovia_has_noncreature_spells_convoked_and_untaps_four()
    {
        var game = Start(new Do("Kraken|Other|Mine"));
        var it = Play(game, "Invasion of Segovia // Caetus, Sea Tyrant of Segovia", "{2}{U}");
        game.DealDamage(Mine(game, 9, 9), TargetRef.Of(it), 4, true);
        Settle(game);
        Assert.Equal(("3/3", true), (PT(game, it), Now(game, it).Subtypes.Contains("Serpent")));
        foreach (var x in game.State.Battlefield.Where(x => !x.IsToken).ToList()) Tire(game, x.Id);
        Assert.False(For(game, Held(game, Body("Late")), ""));
        Assert.False(For(game, Held(game, Trick("{1}{G}")), "{1}"));
        Assert.False(For(game, Held(game, Trick("{3}")), ""));
        As(game, Trick("{1}{U}"), "");
        Assert.True(Tokens(game).All(x => x.Tapped));
        Turn(game, P1);
        Assert.False(For(game, Held(game, Trick("{1}"), P1), "", by: P1));
        Turn(game, P0);
        var (stone, others) = (Stone(game), new[] { Mine(game, name: "Other"), Mine(game, name: "Other"), Foe(game) });
        Tire(game, [stone, .. others]);
        Turn(game, P1, Step.End);
        Assert.True(Tokens(game).All(x => x.Tapped));
        Turn(game, P0, Step.End);
        Assert.Equal(("UU", "UUT", "T"), (Turned(game, [.. Tokens(game).Select(x => x.Id)]), Turned(game, others), Turned(game, stone)));
    }

    // ---- Untapped ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Cloud_of_Faeries_untaps_two_lands_of_anyones()
    {
        var game = Start(new Do("Stone|Forest|Plains"));
        var it = Play(game, "Cloud of Faeries", "{1}{U}", settle: false);
        var all = Lay(game, "my Stone,my Forest,their Plains,my Island");
        Tire(game, all);
        Settle(game);
        Assert.Equal(("TUUT", "1/1 Flying"), (Turned(game, all), Is(game, it)));
        Tire(game, all);
        Pay(game, Held(game, "Cloud of Faeries"), "{2}", "cycling");
        Assert.Equal((1, 39), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Jangling Automaton", "{3}", "3/2", "UTTT")]
    [InlineData("Copperhorn Scout", "{G}", "1/1", "TUTT")]
    [InlineData("Roaring Slagwurm", "{5}{G}{G}", "6/4", "TTTT")]
    public void Jangling_Automaton_and_Copperhorn_Scout_untap_creatures_as_they_attack(string card, string cost, string size, string turned)
    {
        var game = Start();
        var it = Play(game, card, cost);
        ObjectId[] all = [Foe(game), Mine(game), Stone(game), it];
        Tire(game, all[..3]);
        Declare(game, it);
        Assert.Equal((turned, size), (Turned(game, all), PT(game, it)));
    }

    [Theory]
    [InlineData("Stone", "UTTT")]
    [InlineData("Mine", "TUTT")]
    public void Mobile_Garrison_crewed_untaps_another_artifact_or_creature_of_yours(string aim, string turned)
    {
        var game = Start(new Do(aim == "Mine" ? "Mine" : "Stone|Mine"));
        var it = Play(game, "Mobile Garrison", "{3}");
        var all = new[] { Stone(game), Mine(game), Charm(game) };
        Tire(game, all[1]);
        Assert.False(Offered(game, it, "", "crew"));
        Fresh(game, all[1]);
        Pay(game, it, "", "crew");
        Assert.Equal(("T", "3/4 Colorless Artifact Creature Vehicle"), (Turned(game, all[1]), Looks(game, it)));
        Foe(game);
        Tire(game, all);
        Declare(game, it);
        Assert.Equal((turned, "Mine,Stone"), (Turned(game, [.. all, it]), Offer(game)));
    }

    [Fact]
    public void Breaching_Hippocamp_untaps_another_creature_of_yours_at_any_time()
    {
        var game = Start(new Do("Foe|Breaching Hippocamp|Mine"));
        var all = new[] { Foe(game), Mine(game) };
        Tire(game, all);
        Turn(game, P1);
        var it = Play(game, "Breaching Hippocamp", "{3}{U}");
        Assert.Equal(("TU", "Mine", "3/2 Flash"), (Turned(game, all), Offer(game), Is(game, it)));
    }

    [Fact]
    public void Emrakul_the_Exigent_Doom_untaps_your_lands_as_it_is_cast()
    {
        var game = Start();
        var it = Held(game, "Emrakul, the Exigent Doom");
        var all = Lay(game, "my Forest,my Island,their Plains,my Stone");
        Tire(game, all);
        Assert.False(For(game, it, "{9}"));
        As(game, it, "{10}", settle: false);
        Top1(game);
        Assert.Equal(("stack", "UUTT"), (Where(game, it), Turned(game, all)));
        Settle(game);
        Assert.Equal("12/12 Flying,Trample,Ward", Is(game, it));
    }

    [Theory]
    [InlineData(3, true, "hand", 0)]
    [InlineData(3, false, "in", 3)]
    [InlineData(2, true, "in", 2)]
    public void Emrakul_the_Exigent_Doom_is_warded_by_three_permanents(int stones, bool pays, string where, int left)
    {
        var game = Start(second: new Do("Emrakul, the Exigent Doom|Stone", yes: pays));
        var it = Put(game, "Emrakul, the Exigent Doom");
        for (var i = 0; i < stones; i++) Stone(game, P1);
        As(game, "Unsummon", "{U}", by: P1);
        Assert.Equal((where, left), (Where(game, it), On(game, "Stone", P1)));
    }

    [Fact]
    public void Emrakul_the_Exigent_Doom_in_exile_feeds_a_land_until_it_is_cast()
    {
        var game = Start(new Do("Forest"));
        var it = Held(game, "Emrakul, the Exigent Doom");
        var (forest, island) = (Put(game, "Forest"), Put(game, "Island"));
        Tire(game, forest, island);
        Pay(game, it, "{3}");
        Assert.Equal(("exile", "CG", "U"), (Where(game, it), TapsFor(game, forest), TapsFor(game, island)));
        Tire(game, island);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, it, "{7}"));
        As(game, it, "{8}", settle: false);
        Assert.Equal("stack", Where(game, it));
        Settle(game);
        Assert.Equal(("in", "G"), (Where(game, it), TapsFor(game, forest)));
    }

    [Fact]
    public void Jiang_Yanggu_Never_Alone_brings_Mowu_and_untaps_your_tokens()
    {
        var game = Start();
        var it = Play(game, "Jiang Yanggu, Never Alone", "{3}{G}");
        Assert.Equal(("3/3 Green Creature Dog", "2/2"), (Made(game), PT(game, it)));
        var mowu = Tokens(game)[0];
        Assert.Equal(("Mowu", true), (mowu.Card.Name, Now(game, mowu.Id).Supertypes.Contains("Legendary")));
        var theirs = Put(game, Creature("Token") with { IsToken = true }, P1);
        Tire(game, mowu.Id, it, theirs);
        Turn(game, P1, Step.End);
        Assert.Equal("TTT", Turned(game, mowu.Id, it, theirs));
        Turn(game, P0, Step.End);
        Assert.Equal("UTT", Turned(game, mowu.Id, it, theirs));
    }

    [Fact]
    public void Urtet_Remnant_of_Memnarch_makes_untaps_and_grows_Myr()
    {
        var game = Start();
        var it = Play(game, "Urtet, Remnant of Memnarch", "{3}");
        As(game, Bear, "{1}{G}");
        Assert.Equal("", Made(game));
        var myr = As(game, Creature("Myr", type: "Myr"), "{1}{G}");
        Assert.Equal("1/1 Colorless Artifact Creature Myr", Made(game));
        ObjectId[] all = [it, myr, Tokens(game)[0].Id, Mine(game), Foe(game, type: "Myr")];
        Tire(game, all);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("TTTTT", Turned(game, all));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("UUUTT", Turned(game, all));
        Pay(game, it, "{W}{U}{B}{R}{G}{T}");
        Assert.Equal("3,3,3,0,0", Counted(game, "+1/+1", all));
        Fresh(game, it);
        Turn(game, P1);
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}"));
    }

    /// <summary>Plays it, taps these, sees that the other player's end step does nothing, and says what is still tapped after your own.</summary>
    static string AtYourEnd(Game game, ObjectId[] all)
    {
        Tire(game, all);
        Turn(game, P1, Step.End);
        Assert.Equal(new string('T', all.Length), Turned(game, all));
        Turn(game, P0, Step.End);
        return Turned(game, all);
    }

    [Fact]
    public void Veteran_Beastrider_untaps_and_strengthens_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Veteran Beastrider", "{1}{G}{W}");
        ObjectId[] all = [it, Mine(game), Foe(game), Stone(game)];
        Assert.Equal("UUTT", AtYourEnd(game, all));
        Pay(game, it, "{2}{G}{W}");
        Assert.Equal("4/5 3/3 2/2", PTs(game, all[..3]));
        Turn(game, P1);
        Assert.Equal("3/4 2/2", PTs(game, all[..2]));
    }

    [Fact]
    public void Deepchannel_Duelist_leads_Merfolk_and_untaps_one()
    {
        var game = Start(new Do("Mine|Foe|Fish"));
        var it = Play(game, "Deepchannel Duelist", "{W}{U}");
        ObjectId[] all = [it, Mine(game, name: "Fish", type: "Merfolk"), Mine(game), Foe(game, type: "Merfolk")];
        Assert.Equal("2/2 3/3 2/2 2/2", PTs(game, all));
        Assert.Equal(("TUTT", "Deepchannel Duelist,Fish"), (AtYourEnd(game, all), Offer(game)));
    }

    [Fact]
    public void Unstoppable_Plan_untaps_your_nonland_permanents()
    {
        var game = Start();
        var it = Play(game, "Unstoppable Plan", "{2}{U}");
        Assert.Equal("UUUTT", AtYourEnd(game, [it, Mine(game), Stone(game), Put(game, "Forest"), Foe(game)]));
    }

    [Fact]
    public void Lita_Mechanical_Engineer_untaps_other_artifact_creatures_and_builds_a_Zeppelin()
    {
        var game = Start(new Do("Crew"));
        var it = Play(game, "Lita, Mechanical Engineer", "{2}{W}");
        var robot = Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P0);
        ObjectId[] all = [robot, it, Mine(game), Stone(game), Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P1)];
        Assert.Equal("UTTTT", AtYourEnd(game, all));
        Assert.True(Has(game, it, "Vigilance"));
        Turn(game, P0, Step.Untap);
        Pay(game, it, "{3}{W}{T}");
        var ship = Tokens(game).Single();
        Assert.Equal(("zeppelin", "Colorless Artifact Vehicle"), (ship.Card.Name.ToLowerInvariant(), Looks(game, ship.Id)));
        foreach (var x in all) game.MoveToZone(x, Zone.Exile);
        var crew = Mine(game, 2, 2, "Crew");
        Assert.False(Offered(game, ship.Id, "", "crew"));
        game.MoveToZone(crew, Zone.Exile);
        Mine(game, 3, 3, "Crew");
        Pay(game, ship.Id, "", "crew");
        Assert.Equal(("5/5 Colorless Artifact Creature Vehicle", true), (Looks(game, ship.Id), Has(game, ship.Id, "Flying")));
    }

    [Fact]
    public void Voltaic_Servant_untaps_an_artifact_in_your_end_step()
    {
        var game = Start(new Do("Mine|Stone"));
        var it = Play(game, "Voltaic Servant", "{2}");
        ObjectId[] all = [it, Stone(game), Mine(game), Charm(game)];
        Assert.Equal(("TUTT", "Stone,Voltaic Servant", "1/3"), (AtYourEnd(game, all), Offer(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Dauntless Aven", "{2}{W}", "2/1 Flying", "Foe|Mine", "UTTT", "Dauntless Aven,Mine")]
    [InlineData("Thistledown Players", "{2}{W}", "3/3", "Forest|Stone", "TUTT", "Foe,Mine,Stone,Thistledown Players")]
    [InlineData("Merfolk Skyscout", "{2}{U}{U}", "2/3 Flying", "Forest", "TTUT", "Foe,Forest,Merfolk Skyscout,Mine,Stone")]
    public void Dauntless_Aven_Thistledown_Players_and_Merfolk_Skyscout_untap_something_as_they_attack(string card, string cost, string size, string aim, string turned, string among)
    {
        var game = Start(new Do(aim));
        var it = Play(game, card, cost);
        ObjectId[] all = [Mine(game), Stone(game), Put(game, "Forest"), Foe(game)];
        Tire(game, all);
        Declare(game, it);
        Assert.Equal((turned, among, size), (Turned(game, all), Offer(game), Is(game, it)));
    }

    [Fact]
    public void Merfolk_Skyscout_untaps_as_it_blocks()
    {
        var game = Start(new Do("Forest"));
        var it = Put(game, "Merfolk Skyscout");
        var (foe, forest) = (Foe(game), Put(game, "Forest"));
        Tire(game, forest);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("T", Turned(game, forest));
        Blocks(game, (it, foe));
        Assert.Equal("U", Turned(game, forest));
    }

    [Fact]
    public void Militia_Rallier_needs_company_and_untaps_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Militia Rallier", "{2}{W}");
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        Tire(game, foe, stone);
        Assert.Equal("", Declare(game, it));
        Assert.Equal("Militia Rallier,Mine", Declare(game, it, mine));
        Assert.Equal(("UT", "Foe,Militia Rallier,Mine", "3/3"), (Turned(game, foe, stone), Offer(game), PT(game, it)));
    }

    [Fact]
    public void Corridor_Monitor_untaps_an_artifact_or_creature_of_yours()
    {
        var game = Start(new Do("Foe|Charm|Stone"));
        ObjectId[] all = [Stone(game), Mine(game), Foe(game), Charm(game)];
        Tire(game, all);
        var it = Play(game, "Corridor Monitor", "{1}{U}");
        Assert.Equal(("UTTT", "Corridor Monitor,Mine,Stone", "1/4"), (Turned(game, all), Offer(game), PT(game, it)));
    }

    [Fact]
    public void Hyrax_Tower_Scout_untaps_any_creature()
    {
        var game = Start(new Do("Stone|Foe"));
        ObjectId[] all = [Stone(game), Mine(game), Foe(game)];
        Tire(game, all);
        var it = Play(game, "Hyrax Tower Scout", "{2}{G}");
        Assert.Equal(("TTU", "Foe,Hyrax Tower Scout,Mine", "3/3"), (Turned(game, all), Offer(game), PT(game, it)));
    }

    [Fact]
    public void Paradox_Engine_untaps_your_nonland_permanents_for_each_spell_of_yours()
    {
        var game = Start();
        var it = Play(game, "Paradox Engine", "{5}");
        ObjectId[] all = [it, Mine(game), Put(game, "Forest"), Foe(game)];
        Tire(game, all);
        Spell(game, "{1}", by: P1);
        Assert.Equal("TTTT", Turned(game, all));
        var spell = Spell(game, "{1}", settle: false);
        Top1(game);
        Assert.Equal(("UUTT", "stack"), (Turned(game, all), Where(game, spell)));
    }

    [Fact]
    public void Nanoform_Sentinel_untaps_another_permanent_once_each_turn()
    {
        var game = Start(new Do("Nanoform Sentinel|Stone"));
        var it = Play(game, "Nanoform Sentinel", "{2}{U}");
        var (stone, foe) = (Stone(game), Foe(game));
        Tire(game, stone, foe);
        Declare(game, it);
        Assert.Equal(("UT", "Foe,Stone", "3/2"), (Turned(game, stone, foe), Offer(game), PT(game, it)));
        Tire(game, stone);
        Fresh(game, it);
        Tire(game, it);
        Settle(game);
        Assert.Equal("T", Turned(game, stone));
        Turn(game, P1);
        Fresh(game, it);
        Tire(game, it);
        Settle(game);
        Assert.Equal("U", Turned(game, stone));
    }

    [Fact]
    public void Intruder_Alarm_holds_creatures_until_one_enters()
    {
        var game = Start();
        Play(game, "Intruder Alarm", "{2}{U}");
        ObjectId[] all = [Mine(game), Foe(game), Stone(game), Stone(game, P1)];
        Settle(game);
        Tire(game, all);
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TTUU", Turned(game, all));
        Tire(game, all);
        Come(game, Thing("Relic", "{1}", "Artifact"));
        Assert.Equal("TTTT", Turned(game, all));
        Come(game, Bear, P1);
        Assert.Equal("UUTT", Turned(game, all));
    }

    [Fact]
    public void Awakening_untaps_all_creatures_and_lands_in_every_upkeep()
    {
        var game = Start();
        var it = Play(game, "Awakening", "{2}{G}{G}");
        ObjectId[] all = [Mine(game), Foe(game), Put(game, "Forest"), Put(game, "Plains", P1), Stone(game), it];
        foreach (var who in new[] { P1, P0 })
        {
            Tire(game, all);
            Turn(game, who, Step.Upkeep);
            Assert.Equal("UUUUTT", Turned(game, all));
        }
    }

    [Theory]
    [InlineData(false, "TU")]
    [InlineData(true, "TT")]
    public void Initiates_Companion_untaps_a_creature_or_land_as_it_hits_a_player(bool blocked, string turned)
    {
        var game = Start(new Do("Stone|Forest"));
        var it = Play(game, "Initiate's Companion", "{1}{G}");
        var (foe, stone, forest) = (Foe(game, 0, 9), Stone(game), Put(game, "Forest"));
        Tire(game, stone, forest);
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((turned, blocked ? 20 : 17, blocked ? null : "Foe,Forest,Initiate's Companion"), (Turned(game, stone, forest), Life(game, P1), Offer(game)));
    }

    [Theory]
    [InlineData("Mine", "UT")]
    [InlineData("", "TT")]
    public void Zephyr_Winder_may_untap_a_creature_as_it_hits_a_player(string aim, string turned)
    {
        var game = Start(new Do(aim, few: true));
        var it = Play(game, "Zephyr Winder", "{1}{U}");
        var (mine, stone) = (Mine(game), Stone(game));
        Tire(game, mine, stone);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("TT", Turned(game, mine, stone));
        Fight(game, [it]);
        Assert.Equal((turned, "Mine,Zephyr Winder", "2/1 Flying", 17), (Turned(game, mine, stone), Offer(game), Is(game, it), Life(game, P1)));
    }

    [Fact]
    public void Vizier_of_Tumbling_Sands_untaps_another_permanent_or_cycled_any()
    {
        var game = Start(new Do("Vizier of Tumbling Sands|Stone"));
        var it = Play(game, "Vizier of Tumbling Sands", "{2}{U}");
        var (stone, foe) = (Stone(game), Foe(game));
        Tire(game, stone, foe);
        Pay(game, it, "{T}");
        Assert.Equal(("TUT", "Foe,Stone", "1/3"), (Turned(game, it, stone, foe), Offer(game), PT(game, it)));
        Tire(game, stone);
        Pay(game, Held(game, "Vizier of Tumbling Sands"), "{1}{U}", "cycling", settle: false);
        Top1(game);
        Assert.Equal(("UTT", 0), (Turned(game, it, stone, foe), Hand(game)));
        Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Chakram_Retriever_finds_its_partner_and_untaps_for_spells_in_your_turn()
    {
        var game = Start(new Do("P0|Chakram Slinger|Mine"));
        Top(game, "Chakram Slinger");
        Top(game, "Forest");
        var it = Play(game, "Chakram Retriever", "{4}{U}");
        Assert.Equal(("Chakram Slinger", "2/4"), (HandOf(game), PT(game, it)));
        var (mine, foe) = (Mine(game), Foe(game));
        Tire(game, mine, foe);
        Spell(game, "{1}", by: P1);
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.Equal("TT", Turned(game, mine, foe));
        Turn(game, P0);
        Spell(game, "{1}");
        Assert.Equal("UT", Turned(game, mine, foe));
    }

    [Fact]
    public void Pine_Walker_untaps_what_is_turned_face_up()
    {
        var game = Start();
        var it = Way(game, "Pine Walker", "{3}", "face down");
        var (other, mine) = (Way(game, "Brine Elemental", "{3}", "face down"), Mine(game));
        Tire(game, it, other, mine);
        Unmask(game, it, "{4}{G}");
        Assert.Equal(("UTT", "5/5"), (Turned(game, it, other, mine), PT(game, it)));
        Tire(game, it);
        Unmask(game, other, "{5}{U}{U}");
        Assert.Equal("TUT", Turned(game, it, other, mine));
    }

    [Theory]
    [InlineData(true, "U")]
    [InlineData(false, "T")]
    public void Silkenfist_Fighter_untaps_as_it_is_blocked(bool blocked, string turned)
    {
        var game = Start();
        var it = Play(game, "Silkenfist Fighter", "{1}{W}");
        var foe = Foe(game);
        Declare(game, it);
        Blocks(game, blocked ? [(foe, it)] : []);
        Assert.Equal((turned, "1/3"), (Turned(game, it), PT(game, it)));
    }

    [Fact]
    public void Galvanic_Juggernaut_must_attack_and_untaps_only_for_a_death()
    {
        var game = Start();
        var it = Play(game, "Galvanic Juggernaut", "{4}");
        var mine = Mine(game);
        Assert.Equal(("Galvanic Juggernaut", "5/5"), (Declare(game), PT(game, it)));
        Strike(game);
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Dies(game, Stone(game));
        Assert.Equal("T", Turned(game, it));
        Dies(game, mine);
        Assert.Equal("U", Turned(game, it));
        Tire(game, it);
        Dies(game, Foe(game));
        Assert.Equal("U", Turned(game, it));
    }
}
