using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 091: a hundred cards drawn at random from those without a play of their own, every line of each.</summary>
public sealed class Parcel091Tests : CardPlay
{
    /// <summary>Answers as <see cref="Says"/> does where it has an answer, else as its <see cref="Do"/>, and keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest { get; set; } = rest;

        public Func<GameState, Decision, DecisionResponse> Says { get; set; }

        public readonly List<Decision> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return Says?.Invoke(state, decision) ?? Rest.Decide(state, decision);
        }
    }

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

    /// <summary>From now on this player answers so.</summary>
    static void Tell(Game game, Do answers, PlayerId? who = null)
    {
        Of(game, who).Rest = answers;
        _agents.AddOrUpdate(game, [Of(game, P0).Rest, Of(game, P1).Rest]);
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part; null if none was asked.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    /// <summary>Chooses the modes with these words, and no more.</summary>
    static Func<GameState, Decision, DecisionResponse> Modes(params string[] words)
    {
        var left = new Queue<string>(words);
        return (_, decision) => decision switch
        {
            ChooseOne { Prompt: "Choose a mode" } one => DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(left.Peek(), StringComparison.OrdinalIgnoreCase) && left.Dequeue() != null)),
            YesNo { Prompt: "Choose another mode?" } => new DecisionResponse(Yes: left.Count > 0),
            _ => null,
        };
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    static CardDefinition Walker(int loyalty, string cost = "{3}") => Thing("Walker", cost, "Planeswalker") with { Loyalty = loyalty };

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone", string cost = "{2}") => Put(game, Thing(name, cost, "Artifact"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and "Forest" or "Lightning_Bolt" the card itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0].Replace('_', ' ')) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>The names of the cards a library ends with.</summary>
    static string Bottom(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static int Loyalty(Game game, ObjectId id) => Counters(game, id, "loyalty");

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static (int, int) Lives(Game game) => (Life(game), Life(game, P1));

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
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name).Order());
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

    /// <summary>Casts the card from where it is for this mana, in the way named ("foretold").</summary>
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

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    /// <summary>Taps it without anything else.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static void Bounce(Game game, ObjectId id) => game.MoveToZone(id, Zone.Hand);

    static void Lands(Game game, string name, int count, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++) Put(game, name, of);
    }

    static int Drawn(Game game, PlayerId? of = null) => game.Log.OfType<Drew>().Count(x => x.Player == (of ?? P0) && x.Card is not null);

    /// <summary>A permanent changes its controller for good.</summary>
    static void Taken(Game game, ObjectId id, PlayerId by)
    {
        game.Emit(new ControlChanged(id, by));
        Settle(game);
    }

    /// <summary>"4/4 Flying,Trample": size, and which of these keywords it has.</summary>
    static string Is(Game game, ObjectId id, params string[] keywords) => $"{PT(game, id)} {string.Join(",", keywords.Where(x => Has(game, id, x)))}".Trim();

    /// <summary>Taps a source by hand and tells what is in the pool then: "GG", "CCR".</summary>
    static string Makes(Game game, ObjectId source, PlayerId? by = null, Color? color = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new Untapped(source));
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == source && (color is null || x.Color == color)), who);
        game.TapsForManaByHand = [];
        Settle(game);
        return Pooled(game, who);
    }

    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        var colored = string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x)))));
        return string.Concat(Enumerable.Repeat("C", pool.Total - Colors.All.Sum(x => pool.Of(x)))) + colored;
    }

    static List<TurnFaceUp> Unmaskable(Game game, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return [.. game.LegalActions(P0).OfType<TurnFaceUp>()];
    }

    /// <summary>A creature attacks this player or permanent.</summary>
    static void At(Game game, ObjectId attacker, TargetRef what)
    {
        var who = game.State.Object(attacker).Controller;
        Of(game, who).Says = (_, decision) => decision is ChooseAttackers ? new DecisionResponse(Attacks: [(attacker, what)]) : null;
        Declare(game, attacker);
        Of(game, who).Says = null;
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Raging_Regisaur_deals_one_damage_to_any_target_as_it_attacks(string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Raging Regisaur", "{2}{R}{G}");
        var (foe, other) = (Foe(game), Mine(game));
        Declare(game, it, other);
        Assert.Equal((life, damage, "Foe,Mine,P0,P1,Raging Regisaur", "4/4"), (Life(game, P1), Damage(game, foe), Offer(game), PT(game, it)));
        Strike(game);
        Assert.Equal(life - 6, Life(game, P1));
    }

    [Fact]
    public void Fiery_Temper_deals_three_damage()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Play(game, "Fiery Temper", "{1}{R}{R}");
        Assert.Equal(3, Damage(game, foe));
    }

    [Theory]
    [InlineData("{R}", true, 17)]
    [InlineData("{1}", true, 20)]
    [InlineData("{R}", false, 20)]
    public void Fiery_Temper_discarded_is_cast_for_its_madness_cost_or_put_into_the_graveyard(string mana, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var dog = Put(game, "Wild Mongrel");
        var it = Held(game, "Fiery Temper");
        Pool(game, mana);
        game.Take(Abilities(game, dog).Single(), P0);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Exile, In(game, it));
        ResolveTop(game);
        if (life == 17) ResolveTop(game);
        Assert.Equal((Zone.Graveyard, life, "2/2", life == 17 ? 0 : 1), (In(game, it), Life(game, P1), PT(game, dog), game.P0().Pool.Total));
        Settle(game);
        Assert.Equal("3/3", PT(game, dog));
    }

    [Fact]
    public void Sublime_Epiphany_does_all_five_things_and_copies_the_creature_it_returned()
    {
        var game = Start(new Do("Mine|P0"), new Do("P0"));
        var pinger = Put(game, "Prodigal Pyromancer", P1);
        var mine = Mine(game);
        var shock = As(game, "Shock", "{R}", by: P1, settle: false);
        game.Take(Abilities(game, pinger, P1).Single(), P1);
        Of(game).Says = Modes("counter target spell", "counter target activated", "return target", "create a token", "draws a card");
        As(game, "Sublime Epiphany", "{4}{U}{U}");
        Assert.Equal((20, Zone.Graveyard, Zone.Hand), (Life(game), In(game, shock), In(game, mine)));
        Assert.Equal(("2/2 Green Creature Bear", 1, 2), (Made(game), On(game, "Mine"), Hand(game)));
    }

    [Theory]
    [InlineData("return target", "Foe,Mine,Stone", 0, 1, 0)]
    [InlineData("create a token", "Mine", 1, 0, 0)]
    [InlineData("draws a card", "P0,P1", 0, 0, 1)]
    public void Sublime_Epiphany_does_one_thing_alone(string mode, string offer, int tokens, int returned, int drawn)
    {
        var game = Start(new Do("Foe|Mine|P1"));
        var (foe, _, _) = (Foe(game), Mine(game), Stone(game));
        Tire(game, Put(game, "Forest"));
        Of(game).Says = Modes(mode);
        Play(game, "Sublime Epiphany", "{4}{U}{U}");
        Assert.Equal((offer, tokens, returned, drawn, 0), (Offer(game), Tokens(game).Count, In(game, foe) == Zone.Hand ? 1 : 0, Drawn(game, P1), Drawn(game)));
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "Foe,Shade")]
    public void Shadow_Rift_gives_shadow_for_the_turn_and_a_card(bool right, string blocking)
    {
        var game = Start(new Do("Mine"));
        var (mine, bare, foe, shade) = (Mine(game), Mine(game, name: "Bare"), Foe(game), Foe(game, name: "Shade", keywords: "Shadow"));
        Play(game, "Shadow Rift", "{U}");
        Assert.Equal((true, false, 1), (Has(game, mine, "Shadow"), Has(game, bare, "Shadow"), Drawn(game)));
        Declare(game, mine, bare);
        Assert.Equal(blocking, right ? Blocks(game, (foe, bare), (shade, mine)) : Blocks(game, (foe, mine), (shade, bare)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Shadow"));
    }

    [Theory]
    [InlineData("Shadow Rift", "{U}")]
    [InlineData("Defiant Strike", "{W}")]
    [InlineData("Slay", "{2}{B}")]
    [InlineData("Dark Nourishment", "{4}{B}")]
    public void Nothing_is_drawn_or_gained_when_the_only_target_is_gone(string card, string mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = As(game, card, mana, settle: false);
        Bounce(game, foe);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0, 20), (In(game, it), Drawn(game), Life(game)));
    }

    [Fact]
    public void Checkpoint_Officer_taps_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Checkpoint Officer", "{1}{W}");
        var (foe, _) = (Foe(game), Stone(game));
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal((true, "Checkpoint Officer,Foe"), (Tapped(game, foe), Offer(game)));
    }

    [Fact]
    public void Quick_Draw_Dagger_comes_at_instant_speed_onto_your_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, _) = (Mine(game), Foe(game));
        Turn(game, P1);
        As(game, "Quick-Draw Dagger", "{3}");
        Assert.Equal(("Mine", "3/3 FirstStrike"), (Offer(game), Is(game, mine, "FirstStrike")));
        Turn(game, P0);
        Assert.Equal("3/3", Is(game, mine, "FirstStrike"));
    }

    [Fact]
    public void Quick_Draw_Dagger_moved_leaves_the_first_strike_behind()
    {
        var game = Start(new Do("Mine"));
        var (mine, bare) = (Mine(game), Mine(game, name: "Bare"));
        var it = Play(game, "Quick-Draw Dagger", "{3}");
        OnlyAsASorcery(game, it, "{1}", "equip");
        Tell(game, new Do("Bare"));
        Pay(game, it, "{1}", "equip");
        Assert.Equal(("2/2 FirstStrike", "3/3"), (Is(game, mine, "FirstStrike"), Is(game, bare, "FirstStrike")));
    }

    [Theory]
    [InlineData(true, "Bear", true)]
    [InlineData(true, "Wall", true)]
    [InlineData(false, "Bear", true)]
    [InlineData(false, "Wall", false)]
    public void Infernal_Medusa_destroys_at_end_of_combat_what_it_blocks_or_what_blocks_it_but_a_Wall(bool blocks, string type, bool dies)
    {
        var game = Start();
        var it = Play(game, "Infernal Medusa", "{3}{B}{B}");
        var (foe, idle) = (Foe(game, 1, 6, type: type), Foe(game, name: "Idle"));
        if (blocks) Turn(game, P1);
        Declare(game, blocks ? foe : it);
        Blocks(game, blocks ? (it, foe) : (foe, it));
        Go(game, Step.CombatDamage);
        Assert.Equal((Zone.Battlefield, 2), (In(game, foe), Damage(game, foe)));
        Go(game, Step.EndCombat);
        Assert.Equal($"{(dies ? "Graveyard" : "Battlefield")},Battlefield,Battlefield", Zones(game, foe, idle, it));
    }

    [Fact]
    public void The_Moment_keeps_a_creature_phased_out_until_it_leaves()
    {
        var game = Start();
        var it = Play(game, "The Moment", "{2}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(1, Counters(game, it, "time"));
        var (mine, _) = (Mine(game), Foe(game));
        var aura = Wear(game, "Holy Strength", mine);
        Tire(game, mine);
        Pay(game, it, "{2}{T}", "untap");
        Assert.Equal(("Mine", true, true, false), (Offer(game), game.State.Object(mine).PhasedOut, game.State.Object(aura).PhasedOut, Tapped(game, mine)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.True(game.State.Object(mine).PhasedOut);
        Dies(game, it);
        Assert.Equal((false, false, "3/4"), (game.State.Object(mine).PhasedOut, game.State.Object(aura).PhasedOut, PT(game, mine)));
    }

    [Fact]
    public void The_Moment_gone_before_its_ability_resolves_only_untaps()
    {
        var game = Start();
        var it = Put(game, "The Moment");
        var mine = Mine(game);
        Tire(game, mine);
        Pay(game, it, "{2}{T}", "untap", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((false, false), (Tapped(game, mine), game.State.Object(mine).PhasedOut));
    }

    [Theory]
    [InlineData(0, "Battlefield,Battlefield,Battlefield,Battlefield", true)]
    [InlineData(1, "Graveyard,Battlefield,Battlefield,Battlefield", true)]
    [InlineData(2, "Graveyard,Graveyard,Battlefield,Battlefield", false)]
    public void The_Moment_destroys_what_is_worth_no_more_than_its_counters_and_gives_back_what_it_hid(int counters, string zones, bool sacrificed)
    {
        var game = Start(new Do("Hidden"));
        var it = Put(game, "The Moment");
        var hidden = Mine(game, name: "Hidden", cost: "{1}");
        Pay(game, it, "{2}{T}", "untap");
        game.Emit(new Untapped(it));
        Count(game, it, "time", counters);
        var (one, foe, big, land) = (Stone(game, cost: "{1}"), Foe(game), Foe(game, name: "Big", cost: "{2}{G}"), Put(game, "Forest"));
        OnlyAsASorcery(game, it, "{3}", "destroy");
        Count(game, it, "time", counters - Counters(game, it, "time"));
        Tire(game, land);
        Pay(game, it, "{3}{T}", "destroy");
        Assert.Equal((zones, Zone.Graveyard, sacrificed), (Zones(game, one, foe, big, land), In(game, it), game.Log.OfType<Sacrificed>().Any()));
        Assert.Equal((Zone.Battlefield, false), (In(game, hidden), game.State.Object(hidden).PhasedOut));
    }

    [Fact]
    public void Defiant_Strike_strengthens_for_the_turn_and_draws()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Defiant Strike", "{W}");
        Assert.Equal(("3/2", 1), (PT(game, mine), Drawn(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Stronghold_Discipline_costs_each_player_a_life_for_each_of_their_creatures()
    {
        var game = Start();
        Mine(game);
        for (var i = 0; i < 3; i++) Foe(game);
        Stone(game);
        Play(game, "Stronghold Discipline", "{2}{B}{B}");
        Assert.Equal((19, 17), Lives(game));
    }

    [Theory]
    [InlineData("return", "Dead", "Battlefield,Graveyard,Battlefield")]
    [InlineData("destroy", "Foe,Mine", "Graveyard,Graveyard,Graveyard")]
    public void Live_or_Die_returns_a_creature_card_of_yours_or_destroys_a_creature(string mode, string offer, string zones)
    {
        var game = Start(new Do("Foe|Theirs"));
        var (dead, theirs, foe) = (Grave(game, Creature("Dead")), Grave(game, Creature("Theirs"), P1), Foe(game));
        Mine(game);
        Stone(game);
        Grave(game, Trick(name: "Rune"));
        Of(game).Says = Modes(mode);
        Play(game, "Live or Die", "{3}{B}{B}");
        Assert.Equal((offer, zones), (Offer(game), Zones(game, dead, theirs, foe)));
    }

    [Theory]
    [InlineData("Forest", 2, true, true)]
    [InlineData("Forest", 2, false, false)]
    [InlineData("Forest", 1, true, false)]
    [InlineData("Plains", 2, true, false)]
    public void Pendrell_Flux_has_the_creatures_controller_pay_its_mana_cost_or_sacrifice_it(string land, int lands, bool pays, bool stays)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Pendrell Flux", "{1}{U}");
        Lands(game, land, lands, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1, Step.Upkeep);
        var zone = stays ? "Battlefield" : "Graveyard";
        Assert.Equal(($"{zone},{zone}", stays ? 2 : 0, !stays), (Zones(game, foe, it), game.State.Battlefield.Count(x => x.Card.Name == land && x.Tapped), game.Log.OfType<Sacrificed>().Any(x => x.Player == P1)));
    }

    [Theory]
    [InlineData(0, 1, true, true)]
    [InlineData(0, 2, true, false)]
    [InlineData(0, 2, false, true)]
    [InlineData(2, 3, true, true)]
    [InlineData(2, 4, true, false)]
    public void Spell_Stutter_asks_for_two_and_one_more_for_each_Faerie_of_yours(int faeries, int lands, bool pays, bool countered)
    {
        var game = Start(null, new Do("P0", yes: pays));
        for (var i = 0; i < faeries; i++) Mine(game, type: "Faerie");
        Foe(game, type: "Faerie");
        Lands(game, "Plains", lands, P1);
        As(game, "Shock", "{R}", by: P1, settle: false);
        Play(game, "Spell Stutter", "{1}{U}");
        Assert.Equal((countered ? 20 : 18, countered ? 0 : lands), (Life(game), game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped)));
    }

    [Theory]
    [InlineData(true, "Ox", "Forest,Midnight Tilling,Old,Rune,Spark")]
    [InlineData(false, "", "Forest,Midnight Tilling,Old,Ox,Rune,Spark")]
    public void Midnight_Tilling_mills_four_and_returns_a_permanent_card_among_them(bool takes, string hand, string grave)
    {
        var game = Start(new Do(takes ? "Old|Ox" : "", yes: takes, few: true));
        Grave(game, Creature("Old"));
        var cow = Deck(game, "Rune:1:Instant Ox:2 Forest Spark:1:Sorcery Cow:1")[4];
        Play(game, "Midnight Tilling", "{1}{G}");
        Assert.Equal((hand, grave, Zone.Library), (HandOf(game), GraveOf(game), In(game, cow)));
        if (takes) Assert.Equal("Forest,Ox", Offer(game));
    }

    [Fact]
    public void Sensory_Deprivation_takes_three_power()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 4);
        Play(game, "Sensory Deprivation", "{U}");
        Assert.Equal("1/4", PT(game, foe));
    }

    [Fact]
    public void Semblance_Anvil_makes_your_spells_of_the_exiled_cards_types_cost_two_less()
    {
        var game = Start(new Do("Golem"));
        var golem = Held(game, Golem());
        var (bear, rock, mech, rune) = (Held(game, Creature("Ox", cost: "{2}{G}")), Held(game, Trick("{3}", "Artifact")), Held(game, Golem("Mech", cost: "{5}")), Held(game, Trick("{3}", "Instant")));
        var small = Held(game, Creature("Small", cost: "{1}{U}"));
        var theirs = Held(game, Trick("{3}", "Artifact"), P1);
        Held(game, "Forest");
        Assert.False(Castable(game, bear, "{G}"));
        var it = Play(game, "Semblance Anvil", "{3}");
        Assert.Equal((Zone.Exile, "Golem,Mech,Ox,Small,Trick,Trick"), (In(game, golem), Offer(game)));
        Assert.Equal((true, true, false), (Castable(game, bear, "{G}"), Castable(game, rock, "{1}"), Castable(game, rock, "")));
        Assert.Equal((true, false, false, true), (Castable(game, mech, "{3}"), Castable(game, mech, "{2}"), Castable(game, rune, "{2}"), Castable(game, rune, "{3}")));
        Assert.Equal((true, false), (Castable(game, small, "{U}"), Castable(game, small, "{1}")));
        Turn(game, P1);
        Assert.Equal((false, true), (Castable(game, theirs, "{1}", P1), Castable(game, theirs, "{3}", P1)));
        Turn(game, P0);
        Dies(game, it);
        Assert.False(Castable(game, rock, "{1}"));
    }

    [Fact]
    public void Semblance_Anvil_may_exile_nothing()
    {
        var game = Start(new Do(yes: false, few: true));
        var (golem, rock) = (Held(game, Golem()), Held(game, Trick("{3}", "Artifact")));
        Play(game, "Semblance Anvil", "{3}");
        Assert.Equal((Zone.Hand, false), (In(game, golem), Castable(game, rock, "{1}")));
    }

    [Fact]
    public void Intuition_finds_three_cards_and_the_opponent_says_which_you_keep()
    {
        var game = Start(new Do("Ox|Cow|Sow"), new Do("Cow"));
        Deck(game, "Ox:1 Forest Cow:2 Ram:3 Sow:4");
        var library = Library(game);
        Play(game, "Intuition", "{2}{U}");
        Assert.Equal(("Cow", "Intuition,Ox,Sow", library - 3, "Cow,Ox,Sow"), (HandOf(game), GraveOf(game), Library(game), Offer(game, who: P1)));
    }

    [Fact]
    public void Celestial_Colonnade_wakes_for_the_turn()
    {
        var game = Start();
        var it = PlayLand(game, "Celestial Colonnade");
        Assert.True(Tapped(game, it));
        Assert.Equal("UW", TapsFor(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Tire(game, it);
        Pay(game, it, "{3}{W}{U}", "4/4");
        Assert.Equal(("4/4 White Blue Creature Land Elemental", "4/4 Flying,Vigilance"), (Looks(game, it), Is(game, it, "Flying", "Vigilance")));
        game.Emit(new Untapped(it));
        Assert.Equal(("Celestial Colonnade", false), (Declare(game, it), Tapped(game, it)));
        Strike(game);
        Assert.Equal(16, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Theory]
    [InlineData("{1}{G}{G}{W}", 4, 20)]
    [InlineData("{1}{G}{W}{W}", 4, 20)]
    [InlineData("{1}{G}{W}", 2, 18)]
    public void Ajani_Sleeper_Agent_comes_with_two_fewer_loyalty_for_life(string mana, int loyalty, int life)
    {
        var game = Start();
        Of(game).Says = (_, asked) => asked is YesNo { LifeCost: > 0 } ? new DecisionResponse(Yes: loyalty == 2) : null;
        var card = Held(game, "Ajani, Sleeper Agent");
        Assert.Equal((false, false), (For(game, card, "{1}{G}"), For(game, card, "{1}{W}{U}")));
        As(game, card, mana);
        Assert.Equal((loyalty, life), (Loyalty(game, card), Life(game)));
    }

    [Theory]
    [InlineData("Ox:2", true, "Hand")]
    [InlineData("Gideon:4:Planeswalker", true, "Hand")]
    [InlineData("Rune:1:Sorcery", true, "bottom")]
    [InlineData("Rune:1:Sorcery", false, "top")]
    public void Ajani_Sleeper_Agent_reveals_the_top_card(string top, bool yes, string where)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Ajani, Sleeper Agent");
        var card = Deck(game, top)[0];
        Use(game, it, "reveal");
        var library = game.State.Player(P0).Library;
        Assert.Equal((where, 5), (library[0] == card ? "top" : library[^1] == card ? "bottom" : $"{In(game, card)}", Loyalty(game, it)));
    }

    [Theory]
    [InlineData("Mine|Foe|Bare", 1)]
    [InlineData("Mine", 3)]
    public void Ajani_Sleeper_Agent_distributes_three_counters_with_vigilance(string at, int each)
    {
        var game = Start(new Do(at));
        var it = Put(game, "Ajani, Sleeper Agent");
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Bare")];
        Use(game, it, "distribute");
        var named = at.Split('|');
        Assert.Equal(named, all.Select(x => game.State.Object(x)).Where(x => x.CountersOf("+1/+1") == each && Has(game, x.Id, "Vigilance")).Select(x => x.Card.Name));
        Assert.Equal((1, 3), (Loyalty(game, it), all.Sum(x => Counters(game, x))));
        Turn(game, P1);
        Assert.Equal((false, each), (Has(game, all[0], "Vigilance"), Counters(game, all[0])));
    }

    [Fact]
    public void Ajani_Sleeper_Agents_emblem_poisons_for_each_creature_or_planeswalker_spell()
    {
        var game = Start();
        var it = Put(game, "Ajani, Sleeper Agent");
        Count(game, it, "loyalty", 2);
        Use(game, it, "emblem");
        Assert.Equal(Zone.Graveyard, In(game, it));
        int Poison(CardDefinition card, string mana, PlayerId? by = null)
        {
            As(game, card, mana, by: by);
            return game.State.Player(P1).Poison;
        }
        Assert.Equal((0, 2, 4), (Poison(Trick(), "{1}"), Poison(Bear, "{1}{G}"), Poison(Walker(3), "{3}")));
        Turn(game, P1);
        Assert.Equal((4, 0), (Poison(Bear, "{1}{G}", P1), game.P0().Poison));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Yuyan_Archers_trade_a_card_for_another(bool held, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        if (held) Junk(game);
        var it = Play(game, "Yuyan Archers", "{1}{R}");
        Assert.Equal((drawn, drawn == 1 ? "Junk" : "", "3/1 Reach"), (Drawn(game), GraveOf(game), Is(game, it, "Reach")));
    }

    [Fact]
    public void Brisela_is_melded_at_your_end_step()
    {
        var game = Start();
        var (bruna, gisela) = (Put(game, "Bruna, the Fading Light // Brisela, Voice of Nightmares"), Put(game, "Gisela, the Broken Blade // Brisela, Voice of Nightmares"));
        Begin(game, Step.End);
        var it = game.State.Battlefield.Single(x => x.Id == bruna || x.Id == gisela).Id;
        Assert.Equal(("9/10 Colorless Creature Angel Eldrazi", "9/10 Flying,FirstStrike,Vigilance,Lifelink"), (Looks(game, it), Is(game, it, "Flying", "FirstStrike", "Vigilance", "Lifelink")));
        Assert.Equal("Brisela, Voice of Nightmares", game.State.Object(it).Card.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Brisela_keeps_opponents_from_cheap_spells(bool melded)
    {
        var game = Start();
        if (melded)
        {
            Put(game, "Bruna, the Fading Light // Brisela, Voice of Nightmares");
            Put(game, "Gisela, the Broken Blade // Brisela, Voice of Nightmares");
            Begin(game, Step.End);
        }
        var it = melded ? game.State.Battlefield.Single().Id : Put(game, "Brisela, Voice of Nightmares");
        var (foe, mine) = (Foe(game, 3, 3), Held(game, Trick()));
        Turn(game, P1);
        var (three, four, blaze) = (Held(game, Trick("{3}"), P1), Held(game, Trick("{4}"), P1), Held(game, "Blaze", P1));
        Assert.Equal((false, true), (For(game, three, "{5}", by: P1), For(game, four, "{4}", by: P1)));
        Assert.Equal((false, true), (For(game, blaze, "{2}{R}", by: P1), For(game, blaze, "{3}{R}", by: P1)));
        Turn(game, P0);
        Assert.True(For(game, mine, "{1}"));
        Assert.Equal("Brisela, Voice of Nightmares", Declare(game, it));
        Assert.Equal(("", false), (Blocks(game, (foe, it)), Tapped(game, it)));
        Strike(game);
        Assert.Equal((29, 11, "9/10 Flying,FirstStrike,Vigilance,Lifelink"), (Life(game), Life(game, P1), Is(game, it, "Flying", "FirstStrike", "Vigilance", "Lifelink")));
    }

    [Fact]
    public void Exocomp_flies()
    {
        var game = Start();
        var it = Play(game, "Exocomp", "{2}{U}");
        Assert.Equal("3/1 Blue Artifact Creature Construct", Looks(game, it));
        var (foe, bird) = (Foe(game), Foe(game, name: "Bird", keywords: "Flying"));
        Declare(game, it);
        Assert.Equal("Bird", Blocks(game, (foe, it), (bird, it)));
    }

    [Fact]
    public void Angus_Mackenzie_prevents_the_turns_combat_damage_before_it_is_dealt()
    {
        var game = Start();
        var it = Play(game, "Angus Mackenzie", "{G}{W}{U}");
        Assert.True(Offered(game, it, "{G}{W}{U}"));
        var (foe, mine, attacker) = (Foe(game), Mine(game), Foe(game, name: "Attacker"));
        Turn(game, P1);
        Declare(game, foe, attacker);
        Blocks(game, (mine, foe));
        Pay(game, it, "{G}{W}{U}{T}");
        Go(game, Step.CombatDamage);
        game.Emit(new Untapped(it));
        Assert.Equal((20, 0, 0, false), (Life(game), Damage(game, mine), Damage(game, foe), Offered(game, it, "{G}{W}{U}")));
        Go(game, Step.EndCombat);
        Assert.False(Offered(game, it, "{G}{W}{U}"));
        Go(game, Step.Main2);
        Assert.False(Offered(game, it, "{G}{W}{U}"));
        Hit(game, foe, P0, 1, combat: false);
        Hit(game, foe, P0, 5);
        Assert.Equal(19, Life(game));
        Turn(game, P0);
        Hit(game, foe, P0, 5);
        Assert.Equal(14, Life(game));
    }

    [Fact]
    public void Slay_destroys_a_green_creature_past_its_regeneration_and_draws()
    {
        var game = Start(new Do("Albino Troll|Red"));
        var troll = Put(game, "Albino Troll", P1);
        Foe(game, name: "Red", cost: "{1}{R}");
        Use(game, troll, "regenerate", P1);
        Play(game, "Slay", "{2}{B}");
        Assert.Equal(("Albino Troll", Zone.Graveyard, 1), (Offer(game), In(game, troll), Drawn(game)));
    }

    [Fact]
    public void Lifestreams_Blessing_draws_for_the_greatest_power_as_it_was_cast()
    {
        var game = Start();
        var mine = Mine(game, 3, 3);
        Mine(game);
        Foe(game, 5, 5);
        As(game, "Lifestream's Blessing", "{4}{G}{G}", settle: false);
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal((3, 20), (Drawn(game), Life(game)));
    }

    [Theory]
    [InlineData(3, 26)]
    [InlineData(0, 20)]
    public void Lifestreams_Blessing_foretold_gains_twice_as_much_life(int power, int life)
    {
        var game = Start();
        if (power > 0) Mine(game, power);
        var it = Held(game, "Lifestream's Blessing");
        Assert.False(For(game, it, "{1}", "foretell"));
        As(game, it, "{2}", "foretell");
        Assert.Equal((Zone.Exile, true, false), (In(game, it), game.State.Object(it).FaceDown, For(game, it, "{4}{G}")));
        Turn(game, P1);
        Assert.False(For(game, it, "{5}"));
        As(game, it, "{4}{G}", "foretold");
        Assert.Equal((power, life, Zone.Graveyard), (Drawn(game), Life(game), In(game, it)));
    }

    [Fact]
    public void Prowling_Felidar_grows_with_each_land_of_yours()
    {
        var game = Start();
        var it = Play(game, "Prowling Felidar", "{3}{W}");
        PlayLand(game, "Forest");
        Settle(game);
        Assert.Equal("3/4 Vigilance", Is(game, it, "Vigilance"));
        Put(game, "Forest", P1);
        Settle(game);
        Stone(game);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Put(game, "Forest");
        Settle(game);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Springleaf_Drum_taps_a_creature_for_any_color()
    {
        var game = Start();
        var it = Play(game, "Springleaf Drum", "{1}");
        Foe(game);
        Assert.False(Offered(game, it));
        var bear = As(game, Bear, "{1}{G}");
        Assert.Equal((true, true), (game.State.Object(bear).EnteredThisTurn, Offered(game, it)));
        Assert.All(new[] { "{W}", "{U}", "{B}", "{R}", "{G}" }, color => Assert.True(For(game, Held(game, Trick(color)), "")));
        As(game, Trick("{U}"), "");
        Assert.Equal((true, true), (Tapped(game, it), Tapped(game, bear)));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(bear));
        Tell(game, new Do(says: "Red"));
        Pay(game, it, "{T}", left: 1);
        Assert.Equal(("R", true), (Pooled(game), Tapped(game, bear)));
    }

    [Fact]
    public void Ogre_Shaman_throws_a_card_at_random_for_two_damage()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Ogre Shaman", "{3}{R}{R}");
        Assert.False(Offered(game, it, "{2}"));
        Junk(game);
        Junk(game);
        Pay(game, it, "{2}");
        Assert.Equal((1, "Junk", 18, "3/3"), (Hand(game), GraveOf(game), Life(game, P1), PT(game, it)));
    }

    [Fact]
    public void Qarsi_Deceiver_pays_for_face_down_spells_and_for_turning_them_up_alone()
    {
        var game = Start();
        var craghorn = Held(game, "Battering Craghorn");
        Assert.False(For(game, craghorn, "{2}", "face down"));
        var it = Play(game, "Qarsi Deceiver", "{1}{U}");
        Assert.Equal("0/4", PT(game, it));
        Assert.Equal((true, false, false), (For(game, craghorn, "{2}", "face down"), Castable(game, craghorn, "{1}{R}{R}"), For(game, Held(game, Trick("{3}", "Artifact")), "{2}")));
        As(game, craghorn, "{2}", "face down");
        Assert.True(Tapped(game, it));
        Assert.Empty(Unmaskable(game, "{R}{R}"));
        game.Emit(new Untapped(it));
        Assert.Empty(Unmaskable(game, "{R}"));
        game.Take(Assert.Single(Unmaskable(game, "{R}{R}")), P0);
        Assert.Equal((true, false), (Tapped(game, it), game.State.Object(craghorn).FaceDown));
    }

    [Fact]
    public void Qarsi_Deceiver_turns_a_manifested_creature_up_but_manifests_none()
    {
        var game = Start();
        var it = Put(game, "Qarsi Deceiver");
        var ox = Deck(game, "Ox:2")[0];
        Assert.False(For(game, Held(game, "Soul Summons"), "{W}"));
        As(game, "Soul Summons", "{1}{W}");
        Assert.True(game.State.Object(ox).FaceDown);
        game.Take(Assert.Single(Unmaskable(game, "{1}")), P0);
        Assert.Equal((false, true), (game.State.Object(ox).FaceDown, Tapped(game, it)));
    }

    [Fact]
    public void Skyline_Predator_flies_in_at_instant_speed()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Skyline Predator", "{4}{U}{U}");
        Assert.Equal("3/4 Flying", Is(game, it, "Flying"));
    }

    [Fact]
    public void Elder_Brain_takes_the_hand_for_good()
    {
        var game = Start();
        var it = Play(game, "Elder Brain", "{5}{B}{B}");
        ObjectId[] hand = [Held(game, Trick("{U}{U}"), P1), Held(game, "Plains", P1), Held(game, Creature("Ox", cost: "{W}"), P1)];
        var foe = Foe(game);
        Assert.False(For(game, hand[0], "{R}{R}"));
        Declare(game, it);
        Assert.Equal(("Exile,Exile,Exile", 3, 3), (Zones(game, hand), Drawn(game, P1), Hand(game, P1)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
        Go(game, Step.Main2);
        Assert.Equal((true, false), (For(game, hand[0], "{R}{R}"), For(game, hand[0], "{R}")));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(CanCast(game, hand[2], P1));
        Turn(game, P0);
        Assert.True(CanCast(game, hand[1]));
        As(game, hand[2], "{1}");
        Assert.Equal(1, On(game, "Ox"));
        As(game, hand[0], "{G}{B}");
        Assert.Equal(Zone.Graveyard, In(game, hand[0]));
    }

    [Fact]
    public void Elder_Brain_attacking_a_planeswalker_leaves_the_hand()
    {
        var game = Start();
        var it = Put(game, "Elder Brain");
        var jace = Put(game, Walker(5), P1);
        var junk = Junk(game, P1);
        At(game, it, TargetRef.Of(jace));
        Assert.Equal((true, Zone.Hand), (game.State.Object(it).Attacking, In(game, junk)));
    }

    [Fact]
    public void Infernal_Reckoning_exiles_a_colorless_creature_for_its_power_in_life()
    {
        var game = Start(new Do("Foe|Golem"));
        var golem = Put(game, Golem(power: 4), P1);
        Foe(game);
        Stone(game, P1);
        Count(game, golem, "+1/+1", 1);
        Play(game, "Infernal Reckoning", "{B}");
        Assert.Equal(("Golem", Zone.Exile, 25, 20), (Offer(game), In(game, golem), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Hatchery Sliver", "{1}{G}", 1)]
    [InlineData("Hatchery Sliver", "{1}{G}{1}{G}", 2)]
    [InlineData("Hatchery Sliver", "{2}{G}{G}{1}{G}", 3)]
    public void Hatchery_Sliver_is_replicated(string card, string mana, int slivers)
    {
        var game = Start();
        As(game, card, mana);
        Assert.Equal((slivers, slivers - 1), (On(game, card), Tokens(game).Count));
    }

    [Fact]
    public void Hatchery_Sliver_lets_your_other_Slivers_be_replicated_for_their_mana_cost()
    {
        var game = Start();
        Put(game, "Hatchery Sliver");
        var metal = Body("Metal", 1, 1, "Sliver", "{1}") with { Types = ["Artifact", "Creature"] };
        var it = Held(game, metal);
        As(game, it, "{3}");
        Assert.Equal((3, "1/1 Colorless Artifact Creature Sliver, 1/1 Colorless Artifact Creature Sliver"), (On(game, "Metal"), Made(game)));
        As(game, Held(game, Bear), "{2}{G}{G}", left: 2);
        Assert.Equal(2, Tokens(game).Count);
        Tell(game, new Do(no: "replicate"));
        As(game, Held(game, metal), "{2}", left: 1);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        As(game, Held(game, metal, P1), "{2}", by: P1, left: 1);
        Assert.Empty(Tokens(game, P1));
    }

    [Fact]
    public void Font_of_Fertility_finds_a_basic_land()
    {
        var game = Start(new Do("Taiga|Swamp"));
        var it = Play(game, "Font of Fertility", "{G}");
        var deck = Deck(game, "Taiga Swamp");
        Pay(game, it, "{1}{G}");
        Assert.Equal(("Library,Battlefield,Graveyard", true), (Zones(game, deck[0], deck[1], it), Tapped(game, deck[1])));
    }

    [Fact]
    public void Glittering_Frost_makes_a_land_snow_and_its_controller_richer()
    {
        var game = Start(new Do("Island|Foe"), new Do(says: "Red"));
        var (land, _) = (Put(game, "Island", P1), Foe(game));
        Play(game, "Glittering Frost", "{2}{G}");
        Assert.Equal(("Island", true, "Basic,Snow"), (Offer(game), Now(game, land).Subtypes.Contains("Island"), string.Join(",", Now(game, land).Supertypes.Order())));
        Assert.Equal(("UR", ""), (Makes(game, land, P1), Pooled(game)));
        Assert.Equal("W", Makes(game, Put(game, "Plains", P1), P1));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    public void Dark_Nourishment_deals_three_and_gains_three(string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, 4, 4);
        Play(game, "Dark Nourishment", "{4}{B}");
        Assert.Equal((23, life, damage), (Life(game), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Wurms_Tooth_may_gain_a_life_for_each_green_spell_of_anyone()
    {
        var game = Start();
        Play(game, "Wurm's Tooth", "{2}");
        As(game, Trick("{G}", "Instant"), "{G}");
        Assert.Equal(21, Life(game));
        As(game, Trick("{G}", "Instant"), "{G}", by: P1);
        Assert.Equal((22, 20), Lives(game));
        As(game, Trick("{R}", "Instant"), "{R}", by: P1);
        Tell(game, new Do(yes: false));
        As(game, Trick("{G}", "Instant"), "{G}");
        Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData(Step.Main1)]
    [InlineData(Step.Main2)]
    public void World_at_War_adds_a_combat_after_the_second_main_phase_and_rebounds(Step cast)
    {
        var game = Start();
        Lands(game, "Mountain", 5);
        Mine(game);
        var idle = Mine(game, name: "Idle", keywords: "Defender");
        var card = Held(game, "World at War");
        Of(game).Says = (state, asked) =>
        {
            if (asked is not ChooseAction act) return null;
            var at = state.Step == cast ? act.Options.FindIndex(x => x is CastSpell) : -1;
            if (at >= 0) Tire(game, idle);
            return DecisionResponse.Choose(Math.Max(at, act.Options.FindIndex(x => x is PassPriority)));
        };
        string Phases() => string.Join(",", game.Log.Skip(game.Log.ToList().FindLastIndex(x => x is TurnBegan)).OfType<StepBegan>().Select(x => x.Step).Where(x => x is Step.Main1 or Step.BeginCombat or Step.Main2 or Step.End));
        game.PlayTurn(P0);
        Assert.Equal(("Main1,BeginCombat,Main2,BeginCombat,Main2,End", 16, Zone.Exile, true), (Phases(), Life(game, P1), In(game, card), Tapped(game, idle)));
        game.PlayTurn(P1);
        Assert.Equal("Main1,BeginCombat,Main2,End", Phases());
        game.PlayTurn(P0);
        Assert.Equal(("Main1,BeginCombat,Main2,BeginCombat,Main2,End", 12, Zone.Graveyard), (Phases(), Life(game, P1), In(game, card)));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void Nim_Grotesque_counts_your_artifacts()
    {
        var game = Start();
        var it = Play(game, "Nim Grotesque", "{6}{B}");
        Assert.Equal("3/6", PT(game, it));
        Stone(game);
        Put(game, Golem(), P0);
        Stone(game, P1);
        Assert.Equal("5/6", PT(game, it));
    }

    [Theory]
    [InlineData("Snow-Covered Plains", 2, "5/5", "8/8")]
    [InlineData("Snow-Covered Plains", 1, "5/5", "2/2")]
    [InlineData("Plains", 2, "2/2", "2/2")]
    public void Glacial_Plating_grows_with_age_for_snow_mana(string land, int lands, string first, string second)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Glacial Plating", "{2}{W}{W}");
        Assert.Equal("2/2", PT(game, mine));
        Lands(game, land, lands);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "age"));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(first, PT(game, mine));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((second, second == "8/8" ? Zone.Battlefield : Zone.Graveyard), (PT(game, mine), In(game, it)));
    }

    [Fact]
    public void Gaelicat_wants_two_artifacts()
    {
        var game = Start();
        var it = Play(game, "Gaelicat", "{2}{W}");
        Stone(game);
        Stone(game, P1);
        Assert.Equal("1/3 Flying,Vigilance", Is(game, it, "Flying", "Vigilance"));
        Stone(game);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Hooded_Kavu_has_fear_for_a_black_mana()
    {
        var game = Start();
        var it = Play(game, "Hooded Kavu", "{2}{R}");
        var (foe, black, golem) = (Foe(game), Foe(game, name: "Black", cost: "{B}"), Put(game, Golem(), P1));
        Pay(game, it, "{B}");
        Declare(game, it);
        Assert.Equal("Black,Golem", Blocks(game, (foe, it), (black, it), (golem, it)));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Hand")]
    public void Elvish_Piper_puts_a_creature_from_the_hand_into_play(bool yes, string zone)
    {
        var game = Start(new Do(yes ? "Junk|Ox" : "", yes: yes, few: !yes));
        var it = Play(game, "Elvish Piper", "{3}{G}");
        var ox = Held(game, Creature("Ox", 7, 7, cost: "{7}"));
        Held(game, Creature("Cow"));
        Junk(game);
        Pay(game, it, "{G}{T}");
        Assert.Equal((zone, "1/1", 0), ($"{In(game, ox)}", PT(game, it), game.State.Stack.Count));
        if (yes) Assert.Equal("Cow,Ox", Offer(game));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Viashino_Fangtail_pings_any_target(string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Viashino Fangtail", "{2}{R}{R}");
        var foe = Foe(game);
        Pay(game, it, "{T}");
        Assert.Equal((life, damage, "Foe,P0,P1,Viashino Fangtail", "3/3"), (Life(game, P1), Damage(game, foe), Offer(game), PT(game, it)));
    }

    [Fact]
    public void Illusory_Wrappings_set_the_base_and_leave_what_is_added()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Illusory Wrappings", "{2}{U}");
        Assert.Equal("1/3", PT(game, foe));
        Dies(game, it);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Chaos_Lord_goes_over_when_the_permanents_are_even(int lands, bool goes)
    {
        var game = Start();
        var it = Play(game, "Chaos Lord", "{4}{R}{R}{R}");
        Assert.Equal("7/7 FirstStrike", Is(game, it, "FirstStrike"));
        Lands(game, "Forest", lands - 1);
        Put(game, "Plains", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, game.State.Object(it).Controller);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(goes ? P1 : P0, game.State.Object(it).Controller);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, game.State.Object(it).Controller);
    }

    [Fact]
    public void Chaos_Lord_attacks_as_though_it_had_haste_except_on_the_turn_it_enters()
    {
        var game = Start();
        var it = As(game, "Chaos Lord", "{4}{R}{R}{R}");
        Assert.Equal("", Declare(game, it));
        Turn(game, P1);
        Taken(game, it, P1);
        var mine = Mine(game);
        Taken(game, mine, P1);
        Assert.Equal((true, true, "Chaos Lord"), (game.State.Object(it).EnteredThisTurn, game.State.Object(mine).EnteredThisTurn, Declare(game, it, mine)));
    }

    [Fact]
    public void Pain_101_brings_a_creature_that_dies_back_tapped_to_its_owner()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Taken(game, foe, P0);
        Play(game, "Pain 101", "{1}{B}");
        Assert.True(Has(game, foe, "Deathtouch"));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P1, true, false), (In(game, foe), game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Deathtouch")));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Pain_101_lasts_a_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Pain 101", "{1}{B}");
        Turn(game, P1);
        Assert.False(Has(game, mine, "Deathtouch"));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Saproling_Cluster_serves_any_player()
    {
        var game = Start();
        var it = Play(game, "Saproling Cluster", "{1}{G}");
        Assert.False(Offered(game, it, "{1}"));
        Junk(game);
        Junk(game, P1);
        Pay(game, it, "{1}");
        Assert.Equal(("1/1 Green Creature Saproling", "", "Junk", 1), (Made(game), Made(game, P1), GraveOf(game), Hand(game, P1)));
        Pay(game, it, "{1}", by: P1);
        Assert.Equal(("1/1 Green Creature Saproling", 1, "Junk"), (Made(game, P1), Tokens(game).Count, GraveOf(game, P1)));
    }

    [Fact]
    public void Vibranium_Mining_Mech_makes_vibranium_as_it_enters_and_attacks()
    {
        var game = Start();
        var it = Play(game, "Vibranium Mining Mech", "{4}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Colorless Artifact Vibranium", true, true), (Looks(game, token), Tapped(game, token), Has(game, token, "Indestructible")));
        var (stone, trick) = (Held(game, Trick("{1}", "Artifact")), Held(game, Trick()));
        Assert.False(Castable(game, stone, ""));
        game.Emit(new Untapped(token));
        Assert.Equal((true, false, true), (Castable(game, stone, ""), Castable(game, trick, ""), Offered(game, it, "{1}", "+1/+0")));
        Tire(game, token);
        Pay(game, it, "{2}", "+1/+0");
        var weak = Mine(game, 1, 1, "Weak");
        Assert.False(Offered(game, it, "", "crew"));
        var mine = Mine(game);
        Tell(game, new Do("Mine"));
        Pay(game, it, "", "crew");
        Assert.Equal(("7/6 Trample", true), (Is(game, it, "Trample"), Tapped(game, mine)));
        Declare(game, it);
        Assert.Equal((2, 2), (Tokens(game).Count, Tokens(game).Count(x => x.Tapped)));
        Turn(game, P1);
        Assert.False(Now(game, it).IsCreature);
    }

    [Theory]
    [InlineData(true, "4/4", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData(false, "2/2", "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Caprichrome_devours_artifacts_at_instant_speed(bool eats, string size, string zones)
    {
        var game = Start(new Do(eats ? "Stone|Golem" : "", few: !eats));
        ObjectId[] all = [Stone(game), Put(game, Golem(), P0), Mine(game), Stone(game, P1)];
        Turn(game, P1);
        var it = As(game, "Caprichrome", "{3}{W}");
        Assert.Equal((size, zones, true, "Golem,Stone"), (PT(game, it), Zones(game, all), Has(game, it, "Vigilance"), Offer(game)));
    }

    [Fact]
    public void Final_Judgment_exiles_all_creatures()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Put(game, Golem(), P1), Stone(game)];
        Play(game, "Final Judgment", "{4}{W}{W}");
        Assert.Equal("Exile,Exile,Exile,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData(4, "Exile", "Exile")]
    [InlineData(5, "Battlefield", "Exile")]
    public void Obliterating_Bolt_exiles_what_would_die_this_turn(int toughness, string at, string later)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, toughness);
        Play(game, "Obliterating Bolt", "{1}{R}");
        Assert.Equal(at, $"{In(game, foe)}");
        if (at == "Battlefield") Dies(game, foe);
        Assert.Equal(later, $"{In(game, foe)}");
    }

    [Theory]
    [InlineData(4, "Exile", 0)]
    [InlineData(5, "Battlefield", 1)]
    public void Obliterating_Bolt_burns_a_planeswalker(int loyalty, string zone, int left)
    {
        var game = Start(new Do("Stone|Walker"));
        var walker = Put(game, Walker(loyalty), P1);
        Stone(game, P1);
        As(game, "Obliterating Bolt", "{1}{R}");
        Assert.Equal((zone, "Walker"), ($"{In(game, walker)}", Offer(game)));
        if (left == 0) return;
        Assert.Equal(left, Loyalty(game, walker));
        Turn(game, P1);
        Dies(game, walker);
        Assert.Equal(Zone.Graveyard, In(game, walker));
    }

    [Theory]
    [InlineData("Hieromancer's Cage")]
    [InlineData("Lassoed by the Law")]
    public void Hieromancers_Cage_and_Lassoed_by_the_Law_hold_an_opponents_permanent_while_they_stay(string card)
    {
        var game = Start(new Do("Plains|Mine|Foe"));
        var foe = Foe(game);
        var aura = Wear(game, "Holy Strength", foe, P1);
        Mine(game);
        Put(game, "Plains", P1);
        var it = Play(game, card, "{3}{W}");
        Assert.Equal(("Foe,Holy Strength", "Exile,Graveyard"), (Offer(game), Zones(game, foe, aura)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData("Hieromancer's Cage")]
    [InlineData("Lassoed by the Law")]
    public void Hieromancers_Cage_and_Lassoed_by_the_Law_gone_at_once_take_nothing(string card)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Cast(game, card, settle: false);
        ResolveTop(game);
        Assert.NotEmpty(game.State.Stack);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Lassoed_by_the_Law_brings_a_Mercenary()
    {
        var game = Start(new Do("Foe|Mine"));
        Foe(game, name: "Held");
        Play(game, "Lassoed by the Law", "{3}{W}");
        Assert.Equal("1/1 Red Creature Mercenary", Made(game));
        var (token, mine) = (Tokens(game).Single().Id, Mine(game));
        Foe(game);
        OnlyAsASorcery(game, token, "");
        Pay(game, token, "{T}");
        Assert.Equal(("3/2", "Mercenary,Mine"), (PT(game, mine), Offer(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Petrified_Plating_is_cast_or_suspended_for_two_turns()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Petrified Plating", "{2}{G}");
        Assert.Equal("4/4", PT(game, mine));
        var it = Held(game, "Petrified Plating");
        Assert.False(For(game, it, "{1}", "suspend"));
        As(game, it, "{G}", "suspend");
        Assert.Equal((Zone.Exile, 2), (In(game, it), Counters(game, it, "time")));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1, "4/4"), (In(game, it), Counters(game, it, "time"), PT(game, mine)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "6/6"), (In(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard")]
    [InlineData(false, "Graveyard,Graveyard")]
    public void Sharuum_the_Hegemon_returns_an_artifact_card(bool yes, string zones)
    {
        var game = Start(new Do("Theirs|Ox|Stone", yes: yes));
        var (stone, theirs) = (Grave(game, Trick("{2}", "Artifact", "Stone")), Grave(game, Trick("{2}", "Artifact", "Theirs"), P1));
        Grave(game, Creature("Ox"));
        var it = Play(game, "Sharuum the Hegemon", "{3}{W}{U}{B}");
        Assert.Equal((zones, "Stone", "5/5 Flying"), (Zones(game, stone, theirs), Offer(game), Is(game, it, "Flying")));
    }

    [Fact]
    public void Crosswinds_weaken_what_flies()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 3, 3, keywords: "Flying"), Foe(game, 3, 3, keywords: "Flying"), Foe(game, 3, 3)];
        Play(game, "Crosswinds", "{1}{G}");
        Assert.Equal("1/3 1/3 3/3", string.Join(" ", all.Select(x => PT(game, x))));
    }

    [Fact]
    public void Plargg_trades_a_card()
    {
        var game = Start();
        var it = Play(game, "Plargg, Dean of Chaos // Augusta, Dean of Order", "{1}{R}");
        Assert.Equal(("2/2", false), (PT(game, it), Offered(game, it, "", "discard")));
        Junk(game);
        Pay(game, it, "{T}", "discard");
        Assert.Equal((1, "Junk"), (Drawn(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(true, "Battlefield", "Big,Forest,Ragavan, Nimble Pilferer")]
    [InlineData(false, "Library", "Big,Forest,Ox,Ragavan, Nimble Pilferer")]
    public void Plargg_reveals_until_a_cheap_spell_and_casts_it_free(bool yes, string zone, string bottom)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Plargg, Dean of Chaos // Augusta, Dean of Order");
        var deck = Deck(game, "Forest Big:4 Ragavan,_Nimble_Pilferer Ox:3 Cow:1");
        Pay(game, it, "{4}{R}{T}", "reveal");
        Assert.Equal((zone, bottom, deck[4]), ($"{In(game, deck[3])}", Bottom(game, yes ? 3 : 4), game.P0().Library[0]));
    }

    [Theory]
    [InlineData(true, "3/2", "3/2")]
    [InlineData(false, "2/3", "2/3")]
    public void Augusta_untaps_all_as_you_attack_and_taps_whom_you_will(bool taps, string attacker, string other)
    {
        var game = Start(new Do(few: !taps));
        var card = Held(game, "Plargg, Dean of Chaos // Augusta, Dean of Order");
        Pool(game, "{2}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        var (mine, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        Tire(game, idle, foe);
        Assert.Equal("2/3 3/2 2/2 1/3", string.Join(" ", new[] { mine, idle, foe, card }.Select(x => PT(game, x))));
        if (!taps) Of(game).Says = (_, asked) => asked is ChooseTargets { Min: 0 } ? DecisionResponse.Of(Array.Empty<TargetRef>()) : null;
        Assert.Equal("Mine", Declare(game, mine));
        Assert.Equal((attacker, other, "1/3", true, "Augusta, Dean of Order,Idle,Mine"), (PT(game, mine), PT(game, idle), PT(game, card), Tapped(game, foe), Offer(game)));
    }

    [Theory]
    [InlineData(false, "Foe")]
    [InlineData(true, "")]
    public void Guise_of_Fire_sends_the_creature_into_each_combat(bool tapped, string attacking)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Foe(game, name: "Calm");
        Play(game, "Guise of Fire", "{R}");
        Assert.Equal("3/1", PT(game, foe));
        Turn(game, P1);
        if (tapped) Tire(game, foe);
        Assert.Equal(attacking, Declare(game));
    }

    [Fact]
    public void Auger_Spree_strengthens_and_withers_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Play(game, "Auger Spree", "{1}{B}{R}");
        Assert.Equal("9/1", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(false, "B")]
    [InlineData(true, "G")]
    public void Darkbore_Pathway_is_played_on_either_side(bool back, string mana)
    {
        var game = Start();
        var card = Held(game, "Darkbore Pathway // Slitherbore Pathway");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == card && x.Back == back), P0);
        Settle(game);
        Assert.Equal((false, mana), (Tapped(game, card), TapsFor(game, card)));
    }

    [Theory]
    [InlineData("Plains")]
    [InlineData("Swamp")]
    public void Realmbreaker_mills_an_opponent_and_takes_a_land_for_good(string land)
    {
        var game = Start(new Do(land));
        var it = Play(game, "Realmbreaker, the Invasion Tree", "{3}");
        var old = Grave(game, Named("Swamp"), P1);
        Grave(game, Named("Forest"));
        var deck = Deck(game, "Ox:1 Plains Cow:1 Ram:1", P1);
        Pay(game, it, "{2}{T}");
        var taken = land == "Plains" ? deck[1] : old;
        Assert.Equal(("Plains,Swamp", Zone.Battlefield, P0, true, Zone.Library), (Offer(game), In(game, taken), game.State.Object(taken).Controller, Tapped(game, taken), In(game, deck[3])));
        game.MoveToZone(taken, land == "Plains" ? Zone.Hand : Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, taken));
    }

    [Fact]
    public void Realmbreaker_calls_the_Praetors()
    {
        var game = Start(new Do("Ox|Elesh Norn, Grand Cenobite|Vorinclex, Voice of Hunger"));
        var it = Put(game, "Realmbreaker, the Invasion Tree");
        var deck = Deck(game, "Ox:1 Elesh_Norn,_Grand_Cenobite Vorinclex,_Voice_of_Hunger");
        Pay(game, it, "{10}{T}", "praetor");
        Assert.Equal("Graveyard,Library,Battlefield,Battlefield", Zones(game, [it, .. deck]));
    }

    [Fact]
    public void Slash_the_Ranks_destroys_creatures_and_planeswalkers()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Put(game, Walker(4), P1), Put(game, Walker(4), P0), Stone(game, P1)];
        Play(game, "Slash the Ranks", "{3}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Sacred_Peaks_enter_tapped_and_are_a_Mountain_and_a_Plains()
    {
        var game = Start();
        var it = PlayLand(game, "Sacred Peaks");
        Assert.Equal((true, "Colorless Land Mountain Plains"), (Tapped(game, it), Looks(game, it)));
        Assert.Equal("RW", TapsFor(game, it));
    }

    static CardDefinition Legend(string name, int power, int toughness, string cost) => Body(name, power, toughness, cost: cost) with { Supertypes = ["Legendary"] };

    [Theory]
    [InlineData("{B}", true)]
    [InlineData("{R}", false)]
    public void Unholy_Citadel_lets_black_legends_band_with_other_legends(string cost, bool bands)
    {
        var game = Start();
        PlayLand(game, "Unholy Citadel");
        ObjectId[] mine = [Put(game, Legend("Lord", 1, 1, cost), P0), Put(game, Legend("Knight", 2, 3, "{W}"), P0), Mine(game, 2, 2, "Page", cost: "{B}")];
        var theirs = Put(game, Legend("Rival", 3, 3, "{B}"), P1);
        const string banding = "BandsWithOtherLegendaryCreatures";
        Assert.Equal((bands, false, false, false), (Has(game, mine[0], banding), Has(game, mine[1], banding), Has(game, mine[2], banding), Has(game, theirs, banding)));
        Of(game).Says = (_, asked) => asked is DivideDamage all ? new DecisionResponse(Amounts: [.. all.Among.Select(x => x.Creature == mine[1] ? 2 : 1)]) : null;
        Declare(game, mine);
        Blocks(game, (theirs, mine[0]));
        Strike(game);
        Assert.Equal(("Graveyard,Battlefield,Battlefield", bands ? Zone.Graveyard : Zone.Battlefield), (Zones(game, mine), In(game, theirs)));
        Assert.Equal((bands ? 2 : 0, bands ? 18 : 16), (Damage(game, mine[1]), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "1,3", 20)]
    [InlineData(false, "1,3", 20)]
    public void Unholy_Citadel_has_damage_divided_among_banded_blockers_by_their_controller(bool tramples, string dealt, int life)
    {
        var game = Start();
        Put(game, "Unholy Citadel");
        ObjectId[] mine = [Put(game, Legend("Lord", 1, 5, "{B}"), P0), Put(game, Legend("Knight", 2, 5, "{W}"), P0)];
        var foe = Foe(game, 4, 9, keywords: tramples ? "Trample" : "");
        Of(game).Says = (_, asked) => asked is DivideDamage all ? new DecisionResponse(Amounts: [.. all.Among.Select(x => x.Creature == mine[0] ? 1 : 3)]) : null;
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (mine[0], foe), (mine[1], foe));
        Strike(game);
        Assert.Equal((dealt, life), ($"{Damage(game, mine[0])},{Damage(game, mine[1])}", Life(game)));
    }

    [Theory]
    [InlineData("Benalish Hero", 1, 2)]
    [InlineData("Shield Bearer", 0, 3)]
    public void A_blocker_with_banding_takes_what_its_controller_says_even_of_a_trampler(string card, int onIt, int onMine)
    {
        var game = Start();
        var (it, mine, foe) = (Put(game, card), Mine(game, 2, 5), Foe(game, 3, 3, keywords: "Trample"));
        Of(game).Says = (_, asked) => asked is DivideDamage all ? new DecisionResponse(Amounts: [.. all.Among.Select(x => x.Creature == it ? onIt : onMine)]) : null;
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe), (mine, foe));
        Strike(game);
        Assert.Equal((onIt > 0 ? Zone.Graveyard : Zone.Battlefield, onMine, 20), (In(game, it), Damage(game, mine), Life(game)));
    }

    [Fact]
    public void Unholy_Citadel_leaves_it_to_you_whether_they_band()
    {
        var game = Start(new Do(no: "band"));
        Put(game, "Unholy Citadel");
        ObjectId[] mine = [Put(game, Legend("Lord", 1, 1, "{B}"), P0), Put(game, Legend("Knight", 2, 2, "{W}"), P0)];
        var foe = Foe(game);
        Declare(game, mine);
        Blocks(game, (foe, mine[0]));
        Strike(game);
        Assert.Equal(("Graveyard,Battlefield", 18), (Zones(game, mine), Life(game, P1)));
    }

    [Theory]
    [InlineData("Graf Rats // Chittering Host", "Midnight Scavengers // Chittering Host", "5/6 Colorless Creature Eldrazi Horror")]
    [InlineData("Urza, Lord Protector // Urza, Planeswalker", "The Mightstone and Weakstone // Urza, Planeswalker", "White Blue Planeswalker Urza")]
    public void Melded_permanents_have_the_colors_of_their_own_face(string half, string other, string looks)
    {
        var game = Start();
        var (one, two) = (Put(game, half), Put(game, other));
        Assert.True(game.MeldPair(one, two, half.Split(" // ")[1]));
        Assert.Equal(looks, Looks(game, one));
    }

    [Fact]
    public void Mage_Ring_Bully_must_attack_and_grows_with_spells()
    {
        var game = Start();
        var it = Play(game, "Mage-Ring Bully", "{1}{R}");
        Mine(game);
        As(game, Bear, "{1}{G}");
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Assert.Equal("2/2", PT(game, it));
        As(game, Trick("{1}", "Artifact"), "{1}");
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal("Mage-Ring Bully", Declare(game));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Precursor_Golem_has_a_spell_on_one_Golem_copied_for_each_other()
    {
        var game = Start(new Do("Golem"));
        var it = Play(game, "Precursor Golem", "{5}");
        Assert.Equal(("3/3 Colorless Artifact Creature Golem, 3/3 Colorless Artifact Creature Golem", "3/3"), (Made(game), PT(game, it)));
        var theirs = Put(game, Golem("Rival"), P1);
        var hidden = Put(game, Golem("Hidden") with { Keywords = ["Shroud"] }, P1);
        var mine = Mine(game);
        As(game, "Giant Growth", "{G}");
        Assert.Equal("6/6 6/6 6/6 5/5 2/2 2/2", string.Join(" ", Tokens(game).Select(x => x.Id).Concat([it, theirs, hidden, mine]).Select(x => PT(game, x))));
    }

    [Theory]
    [InlineData("Mine", 4)]
    [InlineData("Rival", 0)]
    public void Precursor_Golem_minds_no_other_target_and_serves_the_opponent_too(string at, int golems)
    {
        var game = Start(null, new Do(at));
        Put(game, "Precursor Golem");
        Settle(game);
        Put(game, Golem("Rival"), P1);
        Mine(game);
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal((golems, golems == 4 ? 3 : 0), (game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Golem")), game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Subtypes.Contains("Golem"))));
    }

    [Theory]
    [InlineData("Precursor Golem|Mine", "4/4 3/3 3/3 3/3")]
    [InlineData("Precursor Golem", "6/6 6/6 6/6 2/2")]
    public void Precursor_Golem_counts_what_a_spell_of_three_targets_aims_at(string at, string sizes)
    {
        var game = Start(new Do());
        var it = Put(game, "Precursor Golem");
        Settle(game);
        var mine = Mine(game);
        var names = at.Split('|');
        var asked = 0;
        Of(game).Says = (state, decision) => decision is ChooseTargets targets && targets.Max == 1 && asked < 3
            && names[Math.Min(asked++, names.Length - 1)] is var name ? DecisionResponse.Of([targets.Candidates.First(x => Name(state, x) == name)]) : null;
        As(game, "Seeds of Strength", "{G}{W}");
        if (names.Length == 2) sizes = "4/4 3/3 3/3 4/4";
        Assert.Equal(sizes, string.Join(" ", new[] { it }.Concat(Tokens(game).Select(x => x.Id)).Append(mine).Select(x => PT(game, x))));
    }

    [Theory]
    [InlineData(3, 20, 2)]
    [InlineData(1, 18, 0)]
    public void Ashiok_exiles_cards_instead_of_paying_life(int library, int life, int exiled)
    {
        var game = Start();
        var greed = Put(game, "Greed");
        var theirs = Put(game, "Greed", P1);
        Play(game, "Ashiok, Wicked Manipulator", "{3}{B}{B}");
        foreach (var card in game.P0().Library.Skip(library).ToList()) game.MoveToZone(card, Zone.Graveyard);
        Use(game, greed);
        Assert.Equal((life, exiled, library - exiled - 1, 1), (Life(game), game.State.All.Count(x => x.Zone == Zone.Exile && x.Owner == P0), Library(game), Drawn(game)));
        Use(game, theirs, by: P1);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Ashiok_exiles_cards_for_Phyrexian_mana_and_for_a_land_that_asks_for_life_too()
    {
        var game = Start(new Do("P1"));
        Put(game, "Ashiok, Wicked Manipulator");
        var library = Library(game);
        As(game, "Gut Shot", "");
        Assert.Equal((20, 19, library - 2), (Life(game), Life(game, P1), Library(game)));
        Assert.False(Tapped(game, PlayLand(game, "Watery Grave")));
        Assert.Equal((20, library - 4), (Life(game), Library(game)));
        game.DealDamage(null, TargetRef.Of(P0), 3, false);
        Assert.Equal((17, library - 4), (Life(game), Library(game)));
    }

    [Fact]
    public void Ashiok_keeps_one_of_two_cards()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Ashiok, Wicked Manipulator", "{3}{B}{B}");
        var deck = Deck(game, "Ox:1 Cow:1 Ram:1");
        Assert.Equal(5, Loyalty(game, it));
        Use(game, it, "look at");
        Assert.Equal(("Exile,Hand,Library", "Cow,Ox", 6), (Zones(game, deck), Offer(game), Loyalty(game, it)));
    }

    [Fact]
    public void Ashiok_makes_Nightmares_that_grow_when_a_card_was_exiled()
    {
        var game = Start();
        var it = Put(game, "Ashiok, Wicked Manipulator");
        Use(game, it, "nightmare");
        Assert.Equal(("1/1 Black Creature Nightmare, 1/1 Black Creature Nightmare", 3), (Made(game), Loyalty(game, it)));
        string Sizes() => string.Join(",", Tokens(game).Select(x => PT(game, x.Id)));
        Begin(game, Step.BeginCombat);
        Assert.Equal("1/1,1/1", Sizes());
        game.MoveToZone(Junk(game, P1), Zone.Exile);
        Begin(game, Step.BeginCombat);
        Assert.Equal("2/2,2/2", Sizes());
        Turn(game, P1);
        game.MoveToZone(Junk(game, P1), Zone.Exile);
        Begin(game, Step.BeginCombat, P1);
        Turn(game, P0);
        Begin(game, Step.BeginCombat);
        Assert.Equal("2/2,2/2", Sizes());
    }

    [Fact]
    public void Ashiok_exiles_as_many_cards_as_your_exiled_cards_are_worth()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Ashiok, Wicked Manipulator");
        Count(game, it, "loyalty", 3);
        Put(game, Creature("Ox", cost: "{2}"), P0, Zone.Exile);
        Put(game, Creature("Cow", cost: "{2}{G}"), P0, Zone.Exile);
        Put(game, Creature("Ram", cost: "{4}"), P1, Zone.Exile);
        var (mine, theirs) = (Library(game), Library(game, P1));
        Use(game, it, "target player");
        Assert.Equal((mine, theirs - 5, 1), (Library(game), Library(game, P1), Loyalty(game, it)));
    }

    [Theory]
    [InlineData("Foe", "tap", true, true)]
    [InlineData("Mine", "untap", true, false)]
    [InlineData("Foe", "tap", false, false)]
    public void Curse_of_Inertia_on_them_taps_or_untaps_as_you_attack(string at, string says, bool yes, bool tapped)
    {
        var game = Start(new Do("P1"), new Do("Bare"));
        Play(game, "Curse of Inertia", "{2}{U}");
        var (mine, bare, foe) = (Mine(game), Mine(game, name: "Bare"), Foe(game));
        Tell(game, new Do(at, says: says, yes: yes));
        Declare(game, mine, bare);
        Assert.Equal((tapped, true), (Tapped(game, at == "Foe" ? foe : mine), Tapped(game, bare)));
        Strike(game);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData("Foe", "untap", true)]
    [InlineData("Mine", "tap", true)]
    [InlineData("Mine", "tap", false)]
    public void Curse_of_Inertia_on_yourself_is_the_attacking_opponents_to_use(string at, string says, bool yes)
    {
        var game = Start(new Do("P0", yes: !yes));
        Play(game, "Curse of Inertia", "{2}{U}");
        var (mine, foe) = (Mine(game, keywords: "Hexproof"), Foe(game));
        Tell(game, new Do("Forest", yes: !yes, says: says == "tap" ? "untap" : "tap"));
        Tell(game, new Do(at, yes: yes, says: says == "tap" ? "Tap" : "Untap"), P1);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal((at == "Mine" && yes, at != "Foe"), (Tapped(game, mine), Tapped(game, foe)));
    }

    [Fact]
    public void Curse_of_Inertia_does_not_mind_an_attack_on_a_planeswalker()
    {
        var game = Start(new Do("P1"));
        Play(game, "Curse of Inertia", "{2}{U}");
        var (mine, walker, foe) = (Mine(game), Put(game, Walker(4), P1), Foe(game));
        Tell(game, new Do("Foe", says: "Tap"));
        At(game, mine, TargetRef.Of(walker));
        Assert.Equal((true, false), (Tapped(game, mine), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("Dragon", "", false, 1)]
    [InlineData("Dragon", "", true, 1)]
    [InlineData("Dragon", "{G}", false, 0)]
    [InlineData("Bear", "", false, 0)]
    public void Jade_Orb_of_Dragonkind_grows_and_shields_a_Dragon_its_mana_was_spent_on(string type, string pool, bool gone, int counters)
    {
        var game = Start();
        var it = Play(game, "Jade Orb of Dragonkind", "{2}{G}");
        Assert.Equal("G", TapsFor(game, it));
        var dragon = As(game, Body("Whelp", type: type, cost: "{G}"), pool, settle: false);
        Assert.Equal(pool == "", Tapped(game, it));
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((counters, counters == 1), (Counters(game, dragon), Has(game, dragon, "Hexproof")));
        Turn(game, P1);
        Assert.Equal(counters == 1, Has(game, dragon, "Hexproof"));
        Turn(game, P0);
        Assert.Equal((counters, false), (Counters(game, dragon), Has(game, dragon, "Hexproof")));
    }

    [Fact]
    public void Jade_Orb_of_Dragonkind_tapped_by_hand_beside_another_gives_a_counter_for_each()
    {
        var game = Start();
        ObjectId[] orbs = [Put(game, "Jade Orb of Dragonkind"), Put(game, "Jade Orb of Dragonkind")];
        var dragon = Held(game, Body("Whelp", type: "Dragon", cost: "{1}{G}"));
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        foreach (var orb in orbs) game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == orb), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == dragon), P0);
        Settle(game);
        Assert.Equal((2, true, 0), (Counters(game, dragon), Has(game, dragon, "Hexproof"), game.P0().Pool.Total));
    }

    [Fact]
    public void Nashi_slips_in_for_an_unblocked_attacker()
    {
        var game = Start();
        var it = Held(game, "Nashi, Moon Sage's Scion");
        var (mine, blocked, foe) = (Mine(game), Mine(game, name: "Blocked"), Foe(game));
        Assert.False(Offered(game, it, "{3}{B}"));
        Declare(game, mine, blocked);
        Assert.False(Offered(game, it, "{3}{B}"));
        Blocks(game, (foe, blocked));
        Pay(game, it, "{3}{B}");
        Assert.Equal(("Hand,Battlefield,Battlefield", true, true), (Zones(game, mine, blocked, it), Tapped(game, it), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("theirs")]
    [InlineData("mine")]
    [InlineData("none")]
    public void Nashi_lets_you_play_one_of_the_two_cards_for_life(string pick)
    {
        var game = Start();
        var it = Play(game, "Nashi, Moon Sage's Scion", "{1}{B}{B}");
        Assert.Equal("3/2", PT(game, it));
        var (mine, theirs) = (Deck(game, "Swamp")[0], Deck(game, "Ox:5", P1)[0]);
        Declare(game, it);
        Strike(game);
        Assert.Equal("Exile,Exile", Zones(game, mine, theirs));
        Go(game, Step.Main2);
        Assert.Equal((true, true), (CanCast(game, mine), CanCast(game, theirs)));
        Pool(game, "");
        if (pick == "theirs")
        {
            As(game, theirs, "");
            Assert.Equal((15, P0, false), (Life(game), game.State.Object(theirs).Controller, CanCast(game, mine)));
        }
        else if (pick == "mine")
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == mine), P0);
            Settle(game);
            Assert.Equal((20, Zone.Battlefield, false), (Life(game), In(game, mine), CanCast(game, theirs)));
        }
        else
        {
            Turn(game, P1);
            Turn(game, P0);
            Assert.Equal((false, false), (CanCast(game, mine), CanCast(game, theirs)));
        }
    }

    [Fact]
    public void Nashi_wants_the_life_it_cannot_pay_around()
    {
        var game = Start();
        var it = Put(game, "Nashi, Moon Sage's Scion");
        var ox = Deck(game, "Ox:5", P1)[0];
        game.ChangeLife(P0, -16, "test");
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, false), (In(game, ox), CanCast(game, ox)));
    }

    [Fact]
    public void Viridian_Longbow_makes_an_archer()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Viridian Longbow", "{1}");
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{3}", "equip");
        Pay(game, it, "{3}", "equip");
        Tell(game, new Do("P1"));
        Pay(game, mine, "{T}", "damage");
        Assert.Equal((19, mine), (Life(game, P1), game.Log.OfType<DamageDealt>().Last().Source));
        Dies(game, it);
        game.Emit(new Untapped(mine));
        Assert.Empty(Abilities(game, mine));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, false)]
    public void Kruin_Outlaw_turns_after_a_turn_without_spells(int mine, int theirs, bool turns)
    {
        var game = Start();
        var it = Play(game, "Kruin Outlaw // Terror of Kruin Pass", "{1}{R}{R}");
        Assert.Equal("2/2 FirstStrike", Is(game, it, "FirstStrike", "DoubleStrike"));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal("2/2", PT(game, it));
        for (var i = 0; i < mine; i++) As(game, Trick("{1}", "Instant"), "{1}");
        for (var i = 0; i < theirs; i++) As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(turns ? "3/3 DoubleStrike" : "2/2 FirstStrike", Is(game, it, "FirstStrike", "DoubleStrike"));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(0, 2, true)]
    [InlineData(2, 0, true)]
    public void Terror_of_Kruin_Pass_gives_Werewolves_menace_and_turns_back_after_two_spells_of_one_player(int mine, int theirs, bool turns)
    {
        var game = Start();
        var it = Put(game, "Kruin Outlaw // Terror of Kruin Pass");
        var (wolf, bear, foe) = (Mine(game, type: "Werewolf"), Mine(game), Foe(game, type: "Werewolf"));
        game.Transform(it);
        Assert.Equal((true, true, false, false), (Has(game, it, "Menace"), Has(game, wolf, "Menace"), Has(game, bear, "Menace"), Has(game, foe, "Menace")));
        for (var i = 0; i < mine; i++) As(game, Trick("{1}", "Instant"), "{1}");
        for (var i = 0; i < theirs; i++) As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(turns ? "2/2 FirstStrike" : "3/3 DoubleStrike", Is(game, it, "FirstStrike", "DoubleStrike"));
    }

    [Fact]
    public void Celestial_Dawn_makes_all_of_yours_white_and_your_lands_Plains()
    {
        var game = Start();
        var (land, theirs, bear, foe, held, other) = (Put(game, "Reliquary Tower"), Put(game, "Island", P1), Mine(game), Foe(game), Held(game, Bear), Held(game, Bear, P1));
        var (dead, spell) = (Grave(game, Creature("Dead")), Held(game, Trick("{R}", "Instant")));
        var card = Held(game, "Forest");
        Tire(game, land);
        Play(game, "Celestial Dawn", "{1}{W}{W}");
        Assert.Equal(("Colorless Land Plains", "Colorless Land Island"), (Looks(game, land), Looks(game, theirs)));
        Assert.Equal(("W", "U"), (TapsFor(game, land), TapsFor(game, theirs)));
        string Hue(ObjectId id) => string.Join(" ", Now(game, id).Colors);
        Assert.Equal(("White", "Green", "White", "Green", "White", "", "Green"), (Hue(bear), Hue(foe), Hue(held), Hue(other), Hue(dead), Hue(card), string.Join(" ", Now(game, card).Subtypes) == "Forest" ? "Green" : "changed"));
        Tire(game, land);
        As(game, spell, "{W}", settle: false);
        Assert.Equal("White", Hue(spell));
    }

    [Fact]
    public void Celestial_Dawn_lets_white_mana_pay_for_any_color_and_others_for_none()
    {
        var game = Start();
        Put(game, "Celestial Dawn");
        var (black, generic, white, both) = (Held(game, Trick("{B}{B}")), Held(game, Trick("{1}")), Held(game, Trick("{W}")), Held(game, Trick("{1}{R}")));
        Assert.Equal((true, false), (For(game, black, "{W}{W}"), For(game, black, "{B}{B}")));
        Assert.Equal((true, true, false), (For(game, generic, "{R}"), For(game, white, "{W}"), For(game, white, "{G}")));
        Assert.Equal((true, false), (For(game, both, "{W}{R}"), For(game, both, "{R}{R}")));
        var eldrazi = Held(game, Trick("{1}{C}{C}"));
        Assert.Equal((true, false, true), (For(game, eldrazi, "{R}{W}{U}"), For(game, eldrazi, "{R}{W}{W}"), For(game, eldrazi, "{C}{W}{G}")));
        Lands(game, "Mox Ruby", 1);
        Assert.Equal((true, false), (For(game, eldrazi, "{1}{W}"), For(game, eldrazi, "{W}{W}")));
        var kavu = Put(game, "Drudge Skeletons");
        Assert.Equal((true, false), (Offered(game, kavu, "{W}"), Offered(game, kavu, "{B}")));
        var theirs = Held(game, Trick("{B}", "Instant"), P1);
        Assert.Equal((true, false), (For(game, theirs, "{B}", by: P1), For(game, theirs, "{W}", by: P1)));
    }

    [Fact]
    public void Shaman_of_Forgotten_Ways_pays_for_creatures_in_any_two_colors()
    {
        var game = Start();
        var it = Play(game, "Shaman of Forgotten Ways", "{2}{G}");
        Assert.False(For(game, Held(game, Trick("{2}")), ""));
        As(game, Creature("Ox", cost: "{U}{B}"), "");
        Assert.Equal((1, true, "2/3"), (On(game, "Ox"), Tapped(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(6, 20, 2, 3)]
    [InlineData(5, 20, 0, 0)]
    public void Shaman_of_Forgotten_Ways_evens_life_with_creatures_when_formidable(int power, int life, int mine, int theirs)
    {
        var game = Start();
        var it = Put(game, "Shaman of Forgotten Ways");
        Mine(game, power);
        Foe(game, 9, 9);
        Foe(game);
        Foe(game);
        if (mine == 0)
        {
            Assert.False(Offered(game, it, "{9}{G}{G}", "life total"));
            return;
        }
        Assert.Equal((life, life), Lives(game));
        Pay(game, it, "{9}{G}{G}{T}", "life total");
        Assert.Equal((mine, theirs), Lives(game));
    }

    [Fact]
    public void Resurrection_returns_a_creature_of_yours()
    {
        var game = Start(new Do("Theirs|Rune|Dead"));
        var dead = Grave(game, Creature("Dead"));
        Grave(game, Creature("Theirs"), P1);
        Grave(game, Trick(name: "Rune"));
        Play(game, "Resurrection", "{2}{W}{W}");
        Assert.Equal(("Dead", Zone.Battlefield), (Offer(game), In(game, dead)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Azorius_Chancery_returns_a_land_and_taps_for_two(bool other)
    {
        var game = Start(new Do("Plains|Forest"));
        ObjectId? land = other ? Put(game, "Forest") : null;
        Put(game, "Plains", P1);
        var it = PlayLand(game, "Azorius Chancery");
        Assert.Equal((other ? "Forest" : "Azorius Chancery"), HandOf(game));
        if (!other) return;
        Assert.Equal((true, Zone.Hand), (Tapped(game, it), In(game, land.Value)));
        Assert.Equal("WU", Makes(game, it));
    }

    [Theory]
    [InlineData("", "", "C")]
    [InlineData("Urza's Mine", "", "C")]
    [InlineData("Urza's Mine", "Urza's Tower", "C")]
    [InlineData("Urza's Mine|Urza's Tower", "", "CC")]
    public void Urzas_Power_Plant_wants_the_Mine_and_the_Tower(string mine, string theirs, string mana)
    {
        var game = Start();
        foreach (var land in mine.Split('|').Where(x => x != "")) Put(game, land);
        if (theirs != "") Put(game, theirs, P1);
        Assert.Equal(mana, Makes(game, PlayLand(game, "Urza's Power Plant")));
    }

    [Fact]
    public void Dwarven_Ruins_give_one_red_or_two_at_the_last()
    {
        var game = Start();
        var it = PlayLand(game, "Dwarven Ruins");
        Assert.True(Tapped(game, it));
        Assert.Equal("R", Makes(game, it));
        game.Emit(new Untapped(it));
        Assert.False(For(game, Held(game, Trick("{R}{G}")), ""));
        As(game, Trick("{R}{R}"), "");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Fruition_counts_every_Forest()
    {
        var game = Start();
        Lands(game, "Forest", 2);
        Put(game, "Taiga", P1);
        Put(game, "Plains", P1);
        foreach (var land in game.State.Battlefield) Tire(game, land.Id);
        Play(game, "Fruition", "{G}");
        Assert.Equal(23, Life(game));
    }

    [Theory]
    [InlineData(0, 0, "3/3")]
    [InlineData(1, 0, "3/3")]
    [InlineData(1, 1, "5/5")]
    [InlineData(2, 2, "3/3")]
    public void Goham_Djinn_dwindles_while_black_is_most_common(int mine, int theirs, string size)
    {
        var game = Start();
        var it = Put(game, "Goham Djinn");
        for (var i = 0; i < mine; i++) Mine(game);
        for (var i = 0; i < theirs; i++) Foe(game);
        for (var i = 0; i < mine * theirs / 4 * 3; i++) Foe(game, cost: "{B}");
        Lands(game, "Swamp", 1);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Goham_Djinn_regenerates()
    {
        var game = Start();
        var it = Play(game, "Goham Djinn", "{5}{B}");
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{1}{B}");
        game.Destroy(it);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.Destroy(it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Slinking_Skirge_flies_and_is_given_up_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Slinking Skirge", "{3}{B}");
        Assert.Equal("2/1 Flying", Is(game, it, "Flying"));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Drawn(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Romana_II_copies_a_token_that_entered_this_turn(int whose)
    {
        var game = Start();
        var it = Play(game, "Romana II", "{3}{W}");
        Assert.Equal("3/3 Vigilance", Is(game, it, "Vigilance"));
        Mine(game);
        Assert.False(Offered(game, it, "{1}"));
        As(game, "Raise the Alarm", "{1}{W}", by: whose == 0 ? P0 : P1);
        var before = Tokens(game).Select(x => x.Id).ToList();
        Pay(game, it, "{1}{T}");
        var copy = Tokens(game).Single(x => !before.Contains(x.Id));
        Assert.Equal(("1/1 White Creature Soldier", true, "Soldier,Soldier"), (Looks(game, copy.Id), copy.Tapped, Offer(game)));
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}"));
    }

    [Fact]
    public void Umara_Entangler_has_prowess()
    {
        var game = Start();
        var it = Play(game, "Umara Entangler", "{1}{U}");
        As(game, Bear, "{1}{G}");
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Assert.Equal("2/1", PT(game, it));
        As(game, Trick(), "{1}");
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Theory]
    [InlineData("{1}{W}{U}", "Battlefield")]
    [InlineData("{2}{U}", "Graveyard")]
    [InlineData("", "Graveyard")]
    public void Court_Hussar_looks_at_three_and_stays_for_white_mana(string mana, string zone)
    {
        var game = Start(new Do("Cow"));
        var deck = Deck(game, "Ox:1 Cow:1 Ram:1 Sow:1");
        var it = mana == "" ? Enter(game, "Court Hussar") : As(game, "Court Hussar", mana);
        Assert.Equal((zone, "Cow", "Ox,Ram", deck[3]), ($"{In(game, it)}", HandOf(game), Bottom(game, 2), game.P0().Library[0]));
        if (zone == "Battlefield") Assert.Equal("1/3 Vigilance", Is(game, it, "Vigilance"));
    }

    [Fact]
    public void Enormous_Energy_Blade_taps_whom_it_strengthens()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Enormous Energy Blade", "{2}{B}");
        var (mine, next) = (Mine(game), Mine(game, name: "Next"));
        OnlyAsASorcery(game, it, "{2}", "equip");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("6/2", true, false), (PT(game, mine), Tapped(game, mine), Tapped(game, next)));
        Tell(game, new Do("Next"));
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("2/2", "6/2", true), (PT(game, mine), PT(game, next), Tapped(game, next)));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("P0")]
    public void Barrenton_Medic_prevents_one_damage_and_wakes_by_withering(string at)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Barrenton Medic", "{4}{W}");
        var (mine, foe) = (Mine(game, 5, 5), Foe(game));
        Pay(game, it, "{T}", "prevent");
        Assert.Equal("Barrenton Medic,Foe,Mine,P0,P1", Offer(game));
        for (var i = 0; i < 2; i++)
            if (at == "Mine") Hit(game, foe, mine, 2);
            else Hit(game, foe, P0, 2);
        Assert.Equal(at == "Mine" ? (20, 3) : (17, 0), (Life(game), Damage(game, mine)));
        Pay(game, it, "", "untap");
        Assert.Equal((false, 1, "-1/3"), (Tapped(game, it), Counters(game, it, "-1/-1"), PT(game, it)));
        Count(game, it, "-1/-1", 2);
        Pay(game, it, "", "untap");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Endure_prevents_all_damage_to_you_and_yours_this_turn()
    {
        var game = Start();
        var (mine, foe, walker) = (Mine(game), Foe(game, 5, 5), Put(game, Walker(4), P0));
        Play(game, "Endure", "{3}{W}{W}");
        var late = Mine(game, name: "Late");
        foreach (var id in new[] { mine, late, walker }) Hit(game, foe, id, 3);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((20, 0, 0, 4), (Life(game), Damage(game, mine), Damage(game, late), Loyalty(game, walker)));
        Hit(game, mine, foe, 3);
        Hit(game, mine, P1, 3);
        Assert.Equal((17, 3), (Life(game, P1), Damage(game, foe)));
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Halls_of_Mist_keep_back_what_attacked_in_its_controllers_last_turn()
    {
        var game = Start();
        PlayLand(game, "Halls of Mist");
        var (mine, rested, foe) = (Mine(game), Mine(game, name: "Rested"), Foe(game));
        Assert.Equal("Mine", Declare(game, mine));
        Strike(game);
        Turn(game, P1);
        game.Emit(new Untapped(mine));
        Assert.Equal("Foe", Declare(game, foe));
        Strike(game);
        Turn(game, P0);
        Assert.Equal("Rested", Declare(game, mine, rested));
        Strike(game);
        Turn(game, P1);
        game.Emit(new Untapped(foe));
        Assert.Equal("", Declare(game, foe));
        Turn(game, P0);
        game.Emit(new Untapped(rested));
        Assert.Equal("Mine", Declare(game, mine, rested));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Theory]
    [InlineData(2, "Battlefield")]
    [InlineData(1, "Graveyard")]
    public void Halls_of_Mist_cost_more_each_upkeep(int lands, string zone)
    {
        var game = Start();
        var it = Put(game, "Halls of Mist");
        Lands(game, "Forest", lands);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 1), (In(game, it), Counters(game, it, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(zone, $"{In(game, it)}");
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Wisecrack_turns_a_creature_on_itself_and_stings_an_attackers_controller(bool attacks, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 5);
        Turn(game, P1);
        if (attacks) Declare(game, foe);
        As(game, "Wisecrack", "{2}{R}");
        Assert.Equal((3, 20, life, foe), (Damage(game, foe), Life(game), Life(game, P1), game.Log.OfType<DamageDealt>().First().Source));
    }

    [Theory]
    [InlineData("Giant Growth", "{G}", 0)]
    [InlineData("Shock", "{R}", 1)]
    public void Illusionary_Servant_vanishes_when_targeted(string spell, string mana, int by)
    {
        var game = Start(new Do("Illusionary Servant"), new Do("Illusionary Servant"));
        var it = Play(game, "Illusionary Servant", "{1}{U}{U}");
        Assert.Equal("3/4 Flying", Is(game, it, "Flying"));
        As(game, spell, mana, by: by == 0 ? P0 : P1);
        Assert.Equal((Zone.Graveyard, true), (In(game, it), game.Log.OfType<Sacrificed>().Any()));
    }

    [Fact]
    public void Illusionary_Servant_vanishes_for_an_ability_too()
    {
        var game = Start(new Do("Illusionary Servant"));
        var (it, sword) = (Put(game, "Illusionary Servant"), Put(game, "Leonin Scimitar"));
        Use(game, sword, "equip");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Stony_Silence_stills_all_artifacts()
    {
        var game = Start();
        var (stone, theirs, pinger) = (Put(game, "Mind Stone"), Put(game, "Mind Stone", P1), Put(game, "Prodigal Pyromancer"));
        Assert.Equal((true, "C"), (Offered(game, stone, "{1}"), TapsFor(game, stone)));
        Tire(game, stone);
        var it = Play(game, "Stony Silence", "{1}{W}");
        Assert.Equal((false, "", false, ""), (Offered(game, stone, "{1}"), TapsFor(game, stone), Offered(game, theirs, "{1}", by: P1), TapsFor(game, theirs)));
        Assert.True(Offered(game, pinger));
        Assert.True(Offered(game, Held(game, "Hollow One"), "{2}", "cycling"));
        game.Emit(new Untapped(stone));
        Assert.False(For(game, Held(game, Trick()), ""));
        Dies(game, it);
        Assert.True(Offered(game, stone, "{1}"));
    }

    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(2, 0, false)]
    public void Dreamroot_Cascade_wants_two_other_lands(int mine, int theirs, bool tapped)
    {
        var game = Start();
        Lands(game, "Plains", mine);
        Lands(game, "Plains", theirs, P1);
        var it = PlayLand(game, "Dreamroot Cascade");
        Assert.Equal(tapped, Tapped(game, it));
        Assert.Equal("GU", TapsFor(game, it));
    }

    [Theory]
    [InlineData("", "2/2", "3/3")]
    [InlineData("Flanking", "2/2", "4/4")]
    public void SuqAta_Lancer_charges_at_once_and_flanks(string keywords, string own, string blocker)
    {
        var game = Start();
        var it = As(game, "Suq'Ata Lancer", "{2}{R}");
        var foe = Foe(game, 4, 4, keywords: keywords);
        Assert.Equal("Suq'Ata Lancer", Declare(game, it));
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        Assert.Equal((own, blocker), (PT(game, it), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Fact]
    public void Spike_Jester_charges_at_once()
    {
        var game = Start();
        var it = As(game, "Spike Jester", "{B}{R}");
        Assert.Equal("Spike Jester", Declare(game, it));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "Graveyard")]
    [InlineData(false, "Battlefield")]
    public void Reclamation_Sage_may_destroy_an_artifact_or_enchantment(bool yes, string zone)
    {
        var game = Start(new Do("Foe|Stone", yes: yes));
        var stone = Stone(game, P1);
        Put(game, Trick("{1}", "Enchantment", "Charm"), P0);
        Foe(game);
        var it = Play(game, "Reclamation Sage", "{2}{G}");
        Assert.Equal((zone, "Charm,Stone", "2/1"), ($"{In(game, stone)}", Offer(game), PT(game, it)));
    }

    [Theory]
    [InlineData(true, 2, false, "Graveyard", 20)]
    [InlineData(true, 2, true, "Battlefield", 18)]
    [InlineData(false, 2, false, "Battlefield", 20)]
    [InlineData(true, 1, false, "Battlefield", 20)]
    public void Giant_Albatross_drags_down_what_hurt_it_unless_life_is_paid(bool pays, int lands, bool saves, string zone, int life)
    {
        var game = Start(new Do(yes: pays), new Do(yes: saves));
        var it = Play(game, "Giant Albatross", "{1}{U}");
        Assert.Equal("1/1 Flying", Is(game, it, "Flying"));
        Lands(game, "Island", lands);
        var (troll, idle) = (Put(game, "Albino Troll", P1), Foe(game));
        Use(game, troll, "regenerate", P1);
        Pool(game, "", P1);
        Turn(game, P1);
        Use(game, troll, "regenerate", P1);
        Pool(game, "");
        Declare(game, troll);
        Blocks(game, (it, troll));
        Strike(game);
        Assert.Equal((Zone.Graveyard, zone, Zone.Battlefield, life), (In(game, it), $"{In(game, troll)}", In(game, idle), Life(game, P1)));
    }

    [Fact]
    public void Giant_Albatross_asks_for_life_for_each_creature_that_hurt_it()
    {
        var game = Start(null, new Do());
        var it = Put(game, "Giant Albatross");
        Count(game, it, "+1/+1", 2);
        Lands(game, "Island", 2);
        var (one, two) = (Foe(game, name: "One"), Foe(game, name: "Two"));
        Of(game, P1).Says = (state, asked) => asked is YesNo ? new DecisionResponse(Yes: Of(game, P1).Asked.OfType<YesNo>().Count() == 1) : null;
        Hit(game, one, it, 1);
        Hit(game, two, it, 2);
        Assert.Equal((Zone.Graveyard, 18, 1, 1), (In(game, it), Life(game, P1), On(game, "One", P1) + On(game, "Two", P1), game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Warriors_Sword_comes_with_a_Hero_and_makes_a_Warrior()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Warrior's Sword", "{3}{R}");
        var hero = Tokens(game).Single().Id;
        Assert.Equal(("4/3 Colorless Creature Hero Warrior", "2/2"), (Looks(game, hero), PT(game, mine)));
        OnlyAsASorcery(game, it, "{5}", "equip");
        Pay(game, it, "{5}", "equip");
        Assert.Equal(("1/1 Colorless Creature Hero", "5/4 Green Creature Bear Warrior"), (Looks(game, hero), Looks(game, mine)));
    }

    [Fact]
    public void Showdown_of_the_Skalds_lends_four_cards_until_your_next_turn_ends()
    {
        var game = Start(new Do("Mine"));
        var deck = Deck(game, "Forest Ox:2 Cow:3 Ram:1 Sow:1");
        var it = Play(game, "Showdown of the Skalds", "{2}{R}{W}");
        Assert.Equal("Exile,Exile,Exile,Exile,Library", Zones(game, deck));
        Assert.False(For(game, deck[1], "{1}"));
        As(game, deck[1], "{2}");
        Assert.True(CanCast(game, deck[0]));
        Turn(game, P1);
        Turn(game, P0, Step.Main1);
        Assert.Equal((2, true), (Counters(game, it, "lore"), CanCast(game, deck[2])));
        As(game, deck[2], "{3}");
        Turn(game, P1);
        Assert.False(CanCast(game, deck[3]));
        Turn(game, P0);
        Assert.False(CanCast(game, deck[3]));
    }

    [Fact]
    public void Showdown_of_the_Skalds_grows_a_creature_for_each_spell_of_two_turns()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, _) = (Mine(game), Foe(game));
        var it = Play(game, "Showdown of the Skalds", "{2}{R}{W}");
        As(game, Trick(), "{1}");
        Assert.Equal(0, Counters(game, mine));
        Turn(game, P0, Step.Main1);
        As(game, Trick(), "{1}");
        As(game, Trick(), "{1}");
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Assert.Equal((2, "Mine"), (Counters(game, mine), Offer(game)));
        Turn(game, P1);
        As(game, Trick("{1}", "Instant"), "{1}");
        Assert.Equal(2, Counters(game, mine));
        Turn(game, P0, Step.Main1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        As(game, Trick(), "{1}");
        Assert.Equal(3, Counters(game, mine));
    }

    [Theory]
    [InlineData(0, "Battlefield", "6/5")]
    [InlineData(1, "Graveyard", "")]
    public void Vorapede_comes_back_once_undying(int counters, string zone, string size)
    {
        var game = Start();
        var it = Play(game, "Vorapede", "{2}{G}{G}{G}");
        Assert.Equal("5/4 Vigilance,Trample", Is(game, it, "Vigilance", "Trample"));
        Count(game, it, "+1/+1", counters);
        Dies(game, it);
        Assert.Equal((zone, size), ($"{In(game, it)}", zone == "Battlefield" ? PT(game, it) : ""));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }
}
