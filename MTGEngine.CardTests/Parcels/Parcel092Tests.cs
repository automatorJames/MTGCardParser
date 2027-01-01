using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 092: a hundred cards drawn at random from those with no play of their own.</summary>
public sealed class Parcel092Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest = rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>What an attacker attacks, if not the other player.</summary>
        public readonly Dictionary<ObjectId, ObjectId> Against = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAttackers attack && Against.Count > 0)
                return new DecisionResponse(Attacks: [.. attack.LegalAttacks.Where(x => Rest.Attacking?.Contains(x.Attacker) != false && (Against.TryGetValue(x.Attacker, out var aim) ? x.Defender.Object == aim : x.Defender.IsPlayer))]);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, pick.Split('|').Select(x => one.Options.FindIndex(o => o.Contains(x, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(x => x >= 0)));
                    }
            return Rest.Decide(state, decision);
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

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, Do what, PlayerId? who = null)
    {
        Of(game, who).Rest = what;
        _agents.AddOrUpdate(game, [Of(game, P0).Rest, Of(game, P1).Rest]);
    }

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order(StringComparer.Ordinal)) : null;

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Idol(string name = "Idol", string cost = "{1}") => Thing(name, cost, "Enchantment");

    static CardDefinition Trick(string name = "Trick", string cost = "{1}", string type = "Instant") => Thing(name, cost, type);

    static CardDefinition Walker(string name = "Walker") => Thing(name, "{3}", "Planeswalker") with { Loyalty = 4 };

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static void Empty(Game game, PlayerId? of = null) => game.Emit(new LibraryShuffled(of ?? P0, []));

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Sorted(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Library.TakeLast(count));

    static string HandOf(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Hand);

    static string GraveOf(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Graveyard);

    static string ExileOf(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Exile);

    static string Board(Game game, PlayerId? of = null) => Sorted(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    /// <summary>What tokens a player has, each with its keywords.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => string.Join(" ", new[] { Looks(game, x.Id) }.Concat(Now(game, x.Id).Keywords.Order()))).Order());

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null, bool tapped = true)
    {
        ObjectId[] lands = [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];
        if (tapped) Tap(game, lands);
        return lands;
    }

    const string Back = "as its back face";

    static CastSpell Way(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (how is null || (how == Back ? Game.CastsBack(x.Alternative) : Game.AlternativeName(x.Alternative) == how)));
    }

    /// <summary>Casts a card that stands somewhere already, in the way named or whatever is offered, with this mana and no other.</summary>
    static ObjectId CastIt(Game game, ObjectId card, string mana, string how = null, PlayerId? by = null, bool settle = true)
    {
        var way = Way(game, card, mana, how, by);
        Assert.NotNull(way);
        game.Take(way, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    /// <summary>Casts a card in another way ("with surge") for exactly what that costs.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana, bool settle = true)
    {
        foreach (var less in TooLittle(mana)) Assert.Null(Way(game, card, less, how));
        return CastIt(game, card, mana, how, settle: settle);
    }

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static void TurnUp(Game game, ObjectId card, string mana)
    {
        foreach (var less in TooLittle(mana)) Assert.False(CanTurnUp(game, card, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
    }

    static ObjectId Cycle(Game game, string name, string mana, int drawn = 1)
    {
        var card = Hold(game, Named(name));
        var (hand, library) = (Hand(game), Library(game));
        Pay(game, card, mana);
        Assert.Equal((Zone.Graveyard, hand - 1 + drawn, library - drawn), (In(game, card), Hand(game), Library(game)));
        return card;
    }

    /// <summary>Ends the turn and begins the next one, its untap step carried out by the engine.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        game.Emit(new CombatEnded());
        Next(game, player, Step.Cleanup);
        Combat(game, Step.Untap, []);
        if (step == Step.Draw || step == Step.Upkeep) Combat(game, Step.Upkeep, []);
        if (step != Step.Untap && step != Step.Upkeep) Begin(game, step, player);
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>Names those of these blocks that the engine allowed.</summary>
    static string Blocked(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        return string.Join(",", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    /// <summary>A spell of theirs in response to nothing, in whoever's turn it is.</summary>
    static ObjectId Theirs(Game game, string card, string aim = null, bool settle = true)
    {
        if (aim is not null) Wants(game, new Do(aim), P1);
        return Cast(game, card, P1, settle: settle);
    }

    /// <summary>Whether this spell of a player may be aimed at it.</summary>
    static bool Aimable(Game game, ObjectId id, string spell, PlayerId by)
    {
        var name = game.State.Object(id).Card.Name;
        var asked = Of(game, by).Asked.Count;
        Put(game, Body("Decoy", 1, 9), P1);
        Wants(game, new Do("Decoy"), by);
        Cast(game, spell, by);
        return Of(game, by).Asked.Skip(asked).OfType<ChooseTargets>().Last().Candidates.Any(x => Name(game.State, x) == name);
    }

    [Fact]
    public void Locthwain_Gargoyle_takes_wing_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Locthwain Gargoyle", "{1}");
        Assert.Equal(("0/3", false), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{4}");
        Assert.Equal(("2/3", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{4}");
        Assert.Equal("4/3", PT(game, it));
        Next(game, P1);
        Assert.Equal(("0/3", false), (PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Ikiral_Outrider_levels_up()
    {
        var game = Start();
        var it = Play(game, "Ikiral Outrider", "{1}{W}");
        foreach (var (level, pt, vigilant) in new[] { (1, "2/6", true), (2, "2/6", true), (3, "2/6", true), (4, "3/10", true), (5, "3/10", true) })
        {
            if (level == 1) Assert.Equal(("1/2", false), (PT(game, it), Has(game, it, "Vigilance")));
            Pay(game, it, "{4}", "level up");
            Assert.Equal((level, pt, vigilant), (Counters(game, it, "level"), PT(game, it), Has(game, it, "Vigilance")));
        }
        OnlyAsASorcery(game, it, "{4}", "level up");
        Fight(game, [it]);
        Assert.Equal((17, false), (Life(game, P1), Tapped(game, it)));
    }

    [Fact]
    public void Xenobotanist_makes_any_color_once_it_has_been_there()
    {
        var game = Start();
        var spell = Hold(game, Trick(cost: "{B}"));
        var it = CastIt(game, Hold(game, Named("Xenobotanist")), "{1}{G}");
        Assert.Null(Way(game, spell, ""));
        Assert.Equal("1/3", PT(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("BGRUW", TapsFor(game, it));
        CastIt(game, spell, "");
        Assert.Equal((true, Zone.Graveyard), (Tapped(game, it), In(game, spell)));
    }

    [Fact]
    public void Vessel_of_Ephemera_becomes_two_Spirits()
    {
        var game = Start();
        var it = Play(game, "Vessel of Ephemera", "{1}{W}");
        Pay(game, it, "{2}{W}");
        Assert.Equal((Zone.Graveyard, "1/1 White Creature Spirit Flying, 1/1 White Creature Spirit Flying", 0), (In(game, it), Made(game), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Preordain", 40, "A|B|C", "1,1,0")]
    [InlineData("Opt", 40, "A|B|C", "1,0,0")]
    [InlineData("Preordain", 1, "A|B|C", "1,0,0")]
    [InlineData("Preordain", 40, "C", "0,0,1")]
    [InlineData("Divination", 40, "A|B|C", "0,0,0")]
    public void Elrond_Master_of_Healing_strengthens_as_many_as_were_looked_at(string spell, int library, string aims, string counters)
    {
        var game = Start(new Do(aims));
        Play(game, "Elrond, Master of Healing", "{2}{G}{U}");
        ObjectId[] three = [Mine(game, name: "A"), Foe(game, name: "B"), Mine(game, name: "C")];
        if (library == 1)
        {
            Empty(game);
            Top(game, "Forest");
        }
        Cast(game, spell);
        Assert.Equal(counters, string.Join(",", three.Select(x => Counters(game, x))));
    }

    [Theory]
    [InlineData("Shock", "Marked", true, 1)]
    [InlineData("Shock", "Marked", false, 0)]
    [InlineData("Shock", "Bare", true, 0)]
    [InlineData("Shock", "Foe", true, 0)]
    [InlineData("Dual Shot", "Marked|Also", true, 2)]
    public void Elrond_Master_of_Healing_draws_when_they_aim_at_a_strengthened_creature(string spell, string aims, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Elrond, Master of Healing");
        foreach (var id in new[] { Mine(game, 2, 5, "Marked"), Mine(game, 2, 5, "Also"), Foe(game, 2, 5) }) Count(game, id, "+1/+1", 1);
        Mine(game, 2, 5, "Bare");
        Theirs(game, spell, aims);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
        Wants(game, new Do("Marked"));
        Cast(game, "Shock");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Weatherseed_Faeries_fly_past_red()
    {
        var game = Start();
        var it = Play(game, "Weatherseed Faeries", "{2}{U}");
        var (red, blue, ground) = (Foe(game, name: "Red", cost: "{R}", keywords: "Flying"), Foe(game, name: "Blue", cost: "{U}", keywords: "Flying"), Foe(game, name: "Ground", cost: "{U}"));
        Assert.Equal((false, false, true), (Aimable(game, it, "Shock", P1), Aimable(game, it, "Shock", P0), Aimable(game, it, "Unsummon", P1)));
        Declare(game, it);
        Assert.Equal("Blue", Blocked(game, [it], (red, it), (ground, it), (blue, it)));
        Hit(game, red, it, 5);
        Assert.Equal(0, Damage(game, it));
    }

    [Theory]
    [InlineData(true, "20:16", Zone.Graveyard)]
    [InlineData(false, "20:18", Zone.Exile)]
    public void Staggershock_rebounds_in_your_next_upkeep(bool again, string lives, Zone zone)
    {
        var game = Start(new Do("P1", yes: again));
        var it = Play(game, "Staggershock", "{2}{R}");
        Assert.Equal(("20:18", Zone.Exile), (Lives(game), In(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:18", Zone.Exile), (Lives(game), In(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, zone), (Lives(game), In(game, it)));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, zone), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Staggershock_countered_or_cast_from_the_graveyard_does_not_rebound()
    {
        var game = Start(new Do("P1"));
        var it = Cast(game, "Staggershock", settle: false);
        Theirs(game, "Counterspell", "Staggershock");
        Assert.Equal((Zone.Graveyard, 20), (In(game, it), Life(game, P1)));
        Cast(game, "Past in Flames");
        CastIt(game, it, "{2}{R}", "with flashback");
        Assert.Equal((Zone.Exile, 18), (In(game, it), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Cateran_Summons_finds_a_Mercenary()
    {
        var game = Start(new Do("Sellsword"));
        Top(game, Creature("Sellsword", type: "Mercenary"));
        Top(game, Creature("Bandit", type: "Rogue"));
        var it = Play(game, "Cateran Summons", "{B}");
        Assert.Equal(("Sellsword", "Sellsword", Zone.Graveyard, 41), (HandOf(game), Offer(game), In(game, it), Library(game)));
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player.Value: 0 });
    }

    [Theory]
    [InlineData("dominion", "dominion", "Mine", 1, 0, 1)]
    [InlineData("guidance", "guidance", "Mine", 0, 1, 0)]
    [InlineData("dominion", "guidance", "Mine", 0, 1, 0)]
    [InlineData("guidance", "dominion", "Mine", 0, 1, 0)]
    [InlineData("dominion", "dominion", "Galadriel, Elven-Queen", 1, 0, 0)]
    public void Galadriel_Elven_Queen_puts_the_Ring_or_a_card_to_the_vote(string mine, string theirs, string bearer, int tempted, int drawn, int counters)
    {
        var game = Start(new Do(bearer, says: mine), new Do(says: theirs));
        var it = Play(game, "Galadriel, Elven-Queen", "{2}{G}{U}");
        var (elf, old) = (Mine(game, type: "Elf"), Mine(game, name: "Old"));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((tempted, drawn, counters, tempted - counters, 0), (game.P0().RingTempted, Hand(game), Counters(game, elf), Counters(game, it), Counters(game, old)));
        var votes = game.Log.OfType<VotesCast>().Single().Votes;
        Assert.Equal((P0, mine, P1, theirs), (votes[0].Voter, votes[0].Choice, votes[1].Voter, votes[1].Choice));
        Turn(game, P1);
        Mine(game, name: "Late", type: "Elf");
        Combat(game, Step.BeginCombat, []);
        Turn(game, P0);
        Combat(game, Step.BeginCombat, []);
        Assert.Single(game.Log.OfType<VotesCast>());
    }

    [Theory]
    [InlineData("Elf", "P0", true)]
    [InlineData("Bear", "P0", false)]
    [InlineData("Elf", "P1", false)]
    public void Galadriel_Elven_Queen_needs_another_Elf_of_yours(string type, string whose, bool votes)
    {
        var game = Start();
        Play(game, "Galadriel, Elven-Queen", "{2}{G}{U}");
        Put(game, Creature("Comer", type: type), whose == "P0" ? P0 : P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(votes ? 1 : 0, game.Log.OfType<VotesCast>().Count());
    }

    [Fact]
    public void Sage_Aven_orders_the_top_four()
    {
        var game = Start();
        Deck(game, "A:1 B:1 C:1 D:1 E:1");
        Say(game, "on top of the library", "D|B|A|C");
        Say(game, "under that one", "B|A|C");
        var it = Play(game, "Sage Aven", "{3}{U}");
        Assert.Equal(("D,B,A,C,E", 0, true, "1/3"), (Tops(game, 5), Hand(game), Has(game, it, "Flying"), PT(game, it)));
    }

    [Theory]
    [InlineData("before", "{1}{G}", false)]
    [InlineData("their turn", "{1}{G}", true)]
    [InlineData("my turn", "{1}{G}", true)]
    [InlineData("their turn", "{1}{B}", false)]
    [InlineData("my last turn", "{1}{G}", false)]
    public void Premature_Burial_destroys_what_has_only_just_come(string when, string cost, bool dies)
    {
        var game = Start(new Do("Foe"));
        ObjectId foe = default;
        void At(string now)
        {
            if (when == now) foe = Foe(game, cost: cost);
        }
        At("before");
        Next(game, P1);
        Next(game, P0);
        At("my last turn");
        Next(game, P1);
        At("their turn");
        Next(game, P0);
        At("my turn");
        var it = Hold(game, Named("Premature Burial"));
        Assert.Equal(dies, Castable(game, it, "{1}{B}"));
        if (!dies) return;
        game.MoveToZone(it, Zone.Exile);
        Play(game, "Premature Burial", "{1}{B}");
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Rummaging_Goblin_discards_first()
    {
        var game = Start();
        var it = Play(game, "Rummaging Goblin", "{2}{R}");
        Assert.False(Offered(game, it));
        var old = Hold(game, Bear);
        Top(game, Creature("New"));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, "New"), (In(game, old), HandOf(game)));
    }

    [Theory]
    [InlineData("Ox:7", true, Zone.Battlefield)]
    [InlineData("Ox:7", false, Zone.Exile)]
    [InlineData("Forest", true, Zone.Battlefield)]
    [InlineData("Forest", false, Zone.Exile)]
    public void Djinn_of_Wishes_plays_the_top_card_for_nothing_or_exiles_it(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Djinn of Wishes", "{3}{U}{U}");
        Assert.Equal((3, true, "4/4"), (Counters(game, it, "wish"), Has(game, it, "Flying"), PT(game, it)));
        var top = Deck(game, card)[0];
        Pay(game, it, "{2}{U}{U}");
        Assert.Equal((zone, 2), (In(game, top), Counters(game, it, "wish")));
        Assert.Equal(card == "Forest" && yes ? 1 : 0, game.P0().LandsPlayedThisTurn);
        foreach (var _ in new[] { 1, 2 }) Use(game, it);
        Assert.Equal(0, Counters(game, it, "wish"));
        Assert.False(Offered(game, it, "{2}{U}{U}"));
    }

    [Fact]
    public void Djinn_of_Wishes_casts_a_sorcery_in_their_turn_but_exiles_a_land()
    {
        var game = Start();
        var it = Put(game, "Djinn of Wishes");
        Count(game, it, "wish", 3 - Counters(game, it, "wish"));
        var (spell, land) = (Top(game, "Divination"), Put(game, "Forest", zone: Zone.Hand));
        Next(game, P1);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 3), (In(game, spell), Hand(game)));
        var top = Top(game, "Forest");
        Use(game, it);
        Assert.Equal((Zone.Exile, Zone.Hand), (In(game, top), In(game, land)));
    }

    [Fact]
    public void Blasted_Landscape_is_a_land_or_a_card()
    {
        var game = Start();
        var it = PlayLand(game, "Blasted Landscape");
        Assert.Equal("C", TapsFor(game, it));
        Tap(game, it);
        Cycle(game, "Blasted Landscape", "{2}");
    }

    [Theory]
    [InlineData("Vulshok Berserker", "{3}{R}", 17)]
    [InlineData("Vampire Revenant", "{3}{B}", 20)]
    public void Vulshok_Berserker_attacks_at_once_as_Vampire_Revenant_does_not(string name, string mana, int life)
    {
        var game = Start();
        var it = CastIt(game, Hold(game, Named(name)), mana);
        Fight(game, [it]);
        Assert.Equal((life, life < 20), (Life(game, P1), Has(game, it, "Haste")));
    }

    [Fact]
    public void Vampire_Revenant_flies()
    {
        var game = Start();
        var it = Play(game, "Vampire Revenant", "{3}{B}");
        var (ground, bird) = (Foe(game), Foe(game, name: "Bird", keywords: "Flying"));
        Declare(game, it);
        Assert.Equal(("Bird", "3/1"), (Blocked(game, [it], (ground, it), (bird, it)), PT(game, it)));
    }

    [Theory]
    [InlineData(false, "3/2")]
    [InlineData(true, "2/1")]
    public void Deputized_Protester_is_stronger_against_the_opponent_but_not_their_planeswalker(bool walker, string pt)
    {
        var game = Start();
        var it = Play(game, "Deputized Protester", "{2}{R}");
        var (a, b, aim) = (Foe(game, name: "A"), Foe(game, name: "B"), Put(game, Walker(), P1));
        if (walker) Of(game).Against[it] = aim;
        Assert.Equal("Deputized Protester", Declare(game, it));
        Assert.Equal(pt, PT(game, it));
        Assert.Equal("", Blocked(game, [it], (a, it)));
        Assert.Equal("A,B", Blocked(game, [it], (a, it), (b, it)));
        Next(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    const string Journal = "Tarrian's Journal // The Tomb of Aclazotz";

    [Fact]
    public void Tarrians_Journal_eats_another_artifact_or_creature_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Tarrian's Journal // The Tomb of Aclazotz", "{1}{B}");
        Put(game, Idol(), P0);
        Foe(game);
        Assert.False(Offered(game, it, "", "sacrifice"));
        var relic = Put(game, Relic(), P0);
        OnlyAsASorcery(game, it, "", "sacrifice");
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, 1), (In(game, relic), Hand(game)));
        game.Emit(new Untapped(it));
        var bear = Mine(game);
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, 2), (In(game, bear), Hand(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void The_Tomb_of_Aclazotz_raises_a_Vampire_for_good_or_exile(int held)
    {
        var game = Start();
        var it = Play(game, "Tarrian's Journal // The Tomb of Aclazotz", "{1}{B}");
        for (var i = 0; i < held; i++) Hold(game, Trick());
        Pay(game, it, "{2}{T}", "transform");
        Assert.Equal((0, held, "Colorless Land Cave", "The Tomb of Aclazotz"), (Hand(game), game.P0().Graveyard.Count, Looks(game, it), game.State.Object(it).Card.Name));
        Assert.Equal("B", TapsFor(game, it));
        var (one, two, rune) = (Bury(game, Creature("One")), Bury(game, Creature("Two")), Bury(game, Trick("Rune", type: "Sorcery")));
        Assert.Null(Way(game, one, "{1}{G}"));
        game.Emit(new Untapped(it));
        Pool(game, "");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("graveyard")), P0);
        Settle(game);
        Assert.Null(Way(game, rune, "{1}{G}"));
        Assert.Null(Way(game, one, "{1}"));
        CastIt(game, one, "{1}{G}");
        Assert.Equal(("2/2 Green Creature Bear Vampire", 1), (Looks(game, one), Counters(game, one, "finality")));
        Assert.Null(Way(game, two, "{1}{G}"));
        Dies(game, one);
        Assert.Equal(Zone.Exile, In(game, one));
    }

    [Fact]
    public void The_Tomb_of_Aclazotz_casts_it_as_a_Vampire_spell()
    {
        var game = Start();
        var it = Put(game, Journal);
        game.Transform(it);
        var one = Bury(game, Creature("One"));
        Use(game, it, "graveyard");
        CastIt(game, one, "{1}{G}", settle: false);
        Assert.Equal((Zone.Stack, "Bear,Vampire"), (In(game, one), string.Join(",", Now(game, one).Subtypes.Order())));
    }

    [Fact]
    public void The_Tomb_of_Aclazotz_permits_it_for_the_turn_alone()
    {
        var game = Start();
        var it = Put(game, Journal);
        game.Transform(it);
        var one = Bury(game, Creature("One"));
        Use(game, it, "graveyard");
        Assert.NotNull(Way(game, one, "{1}{G}"));
        Next(game, P1);
        Next(game, P0);
        Assert.Null(Way(game, one, "{1}{G}"));
    }

    [Theory]
    [InlineData("Villain Hero Bear", "Hero,Villain")]
    [InlineData("Villain Bear", "Villain")]
    [InlineData("Hero Bear", "Hero")]
    public void Decoy_Ploy_returns_a_Villain_a_Hero_or_both(string buried, string back)
    {
        var game = Start();
        foreach (var type in buried.Split(' ')) Bury(game, Creature(type, type: type));
        Bury(game, Creature("Theirs", type: "Hero"), P1);
        Play(game, "Decoy Ploy", "{1}{B}");
        Assert.Equal((back, 0), (HandOf(game), Hand(game, P1)));
    }

    [Fact]
    public void Phyrexian_Debaser_gives_itself_to_weaken_another()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Phyrexian Debaser", "{3}{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        var foe = Foe(game, 5, 5);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, it), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Smite_the_Monstrous_destroys_the_strong(int power, bool dies)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power, 1);
        if (dies) Play(game, "Smite the Monstrous", "{3}{W}");
        else Assert.False(Castable(game, Hold(game, Named("Smite the Monstrous")), "{3}{W}"));
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Battering Craghorn|Theirs", true, true)]
    [InlineData("Battering Craghorn", true, false)]
    [InlineData("none", false, false)]
    public void Weaver_of_Lies_turns_morphs_face_down(string wants, bool mine, bool theirs)
    {
        var game = Start(new Do(wants, few: true));
        var it = Hold(game, Named("Weaver of Lies"));
        As(game, it, "face down", "{3}");
        Assert.Equal((true, "2/2"), (game.State.Object(it).FaceDown, PT(game, it)));
        var (craghorn, other) = (Put(game, "Battering Craghorn"), Put(game, Named("Battering Craghorn") with { Name = "Theirs" }, P1));
        Mine(game);
        Say(game, "target", wants);
        TurnUp(game, it, "{4}{U}");
        Assert.Equal(("4/4", mine, theirs), (PT(game, it), game.State.Object(craghorn).FaceDown, game.State.Object(other).FaceDown));
        Assert.Equal("Battering Craghorn,Theirs", Offer(game));
        if (!mine) return;
        Assert.Equal("2/2 Colorless Creature", Looks(game, craghorn));
        TurnUp(game, craghorn, "{1}{R}{R}");
        Assert.Equal("3/1", PT(game, craghorn));
    }

    [Fact]
    public void Weaver_of_Lies_counts_megamorph_as_morph()
    {
        var game = Start(new Do("Den Protector"));
        var (protector, it) = (Put(game, "Den Protector", P1), Hold(game, Named("Weaver of Lies")));
        As(game, it, "face down", "{3}");
        TurnUp(game, it, "{4}{U}");
        Assert.True(game.State.Object(protector).FaceDown);
    }

    [Fact]
    public void Weaver_of_Lies_cast_face_up_turns_nothing()
    {
        var game = Start();
        var craghorn = Put(game, "Battering Craghorn", P1);
        Play(game, "Weaver of Lies", "{5}{U}{U}");
        Assert.False(game.State.Object(craghorn).FaceDown);
    }

    [Fact]
    public void Ritual_of_Subdual_drains_all_lands_of_color_and_costs_more_each_turn()
    {
        var game = Start();
        var it = Play(game, "Ritual of Subdual", "{4}{G}{G}");
        Assert.Equal(("C", "C", "G"), (TapsFor(game, Put(game, "Forest")), TapsFor(game, Put(game, "Plains", P1)), TapsFor(game, Put(game, "Llanowar Elves"))));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name != "Ritual of Subdual")) game.MoveToZone(land.Id, Zone.Exile);
        foreach (var age in new[] { 1, 2 })
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Untap);
            Pool(game, $"{{{2 * age}}}");
            Combat(game, Step.Upkeep, []);
            Assert.Equal((Zone.Battlefield, age, 0), (In(game, it), Counters(game, it, "age"), game.P0().Pool.Total));
        }
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Pool(game, "{5}");
        Combat(game, Step.Upkeep, []);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ritual_of_Subdual_keeps_the_amount()
    {
        var game = Start();
        Put(game, "Ritual of Subdual");
        Put(game, "Ancient Tomb");
        game.Emit(new Untapped(Put(game, "Azorius Chancery")));
        var (blue, big) = (Hold(game, Trick(cost: "{W}")), Hold(game, Trick(cost: "{4}")));
        Assert.Null(Way(game, blue, ""));
        CastIt(game, big, "");
        Assert.Equal(Zone.Graveyard, In(game, big));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 2)]
    [InlineData(Zone.Exile, 1)]
    public void Ichor_Wellspring_draws_coming_and_dying(Zone to, int drawn)
    {
        var game = Start();
        var it = Play(game, "Ichor Wellspring", "{2}");
        Assert.Equal(1, Hand(game));
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Defiant_Salvager_eats_an_artifact_or_a_creature()
    {
        var game = Start(new Do("Relic|Mine"));
        var it = Play(game, "Defiant Salvager", "{2}{B}");
        Put(game, Idol(), P0);
        var (relic, mine) = (Put(game, Relic(), P0), Mine(game));
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("Defiant Salvager,Mine,Relic", Zone.Graveyard, "3/3"), (Offer(game), In(game, relic), PT(game, it)));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 2), (In(game, mine), Counters(game, it)));
    }

    [Fact]
    public void Supreme_Verdict_cannot_be_countered()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Put(game, "Darksteel Myr", P1), Put(game, Relic(), P1)];
        var it = Play(game, "Supreme Verdict", "{1}{W}{W}{U}", settle: false);
        Theirs(game, "Counterspell", "Supreme Verdict");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", Zone.Graveyard), (Zones(game, all), In(game, it)));
    }

    [Fact]
    public void Genestealer_Patriarch_infects_and_gets_the_children()
    {
        var game = Start(new Do("Prodigal Sorcerer"));
        var it = Play(game, "Genestealer Patriarch", "{4}{U}");
        Mine(game);
        var (foe, clean) = (Put(game, "Prodigal Sorcerer", P1), Foe(game));
        Declare(game, it);
        Assert.Equal(("Foe,Prodigal Sorcerer", 1, 0), (Offer(game), Counters(game, foe, "infection"), Counters(game, it, "infection")));
        Dies(game, clean);
        Assert.Empty(Tokens(game));
        Count(game, foe, "+1/+1", 2);
        Dies(game, foe);
        var made = Tokens(game).Single();
        Assert.Equal(("1/1 Blue Creature Human Sorcerer Tyranid Wizard", "Prodigal Sorcerer", 0), (Looks(game, made.Id), made.Card.Name, Tokens(game, P1).Count));
        game.Emit(new SummoningSicknessCleared(P0));
        Wants(game, new Do("P1"));
        Use(game, made.Id);
        Assert.Equal(19, Life(game, P1));
        var mine = Mine(game, name: "Sick");
        Count(game, mine, "infection", 1);
        Dies(game, mine);
        Assert.Equal(1, On(game, "Sick"));
    }

    [Fact]
    public void Endrider_Catalyzer_needs_max_speed_for_its_mana()
    {
        var game = Start();
        var it = Play(game, "Endrider Catalyzer", "{1}{R}");
        Assert.Equal((1, 0), (game.P0().Speed, game.P1().Speed));
        var spell = Hold(game, Trick(cost: "{R}{R}"));
        foreach (var speed in new[] { 2, 3, 4 })
        {
            Assert.False(Offered(game, it));
            game.ChangeLife(P1, -1, "test");
            Settle(game);
            game.ChangeLife(P1, -1, "test");
            Settle(game);
            Assert.Equal(speed, game.P0().Speed);
            Turn(game, P1);
            game.ChangeLife(P1, -1, "test");
            Settle(game);
            Turn(game, P0);
        }
        Pay(game, it, "{T}", left: 2);
        Assert.Equal((2, 2), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((4, Zone.Graveyard, true), (game.P0().Speed, In(game, spell), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Bear", true, 1)]
    [InlineData("Human", true, 0)]
    [InlineData("Bear", false, 0)]
    public void Animal_Attendants_mana_strengthens_a_creature_that_is_no_Human(string type, bool its, int counters)
    {
        var game = Start();
        var it = Play(game, "Animal Attendant", "{1}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        if (!its) Tap(game, it);
        var beast = CastIt(game, Hold(game, Creature("Cub", type: type, cost: "{1}{U}")), its ? "{1}" : "{1}{U}");
        Assert.Equal((counters, true, 0), (Counters(game, beast), Tapped(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(1, 2, "")]
    [InlineData(2, 2, "Foe")]
    [InlineData(2, 3, "")]
    public void Den_Protector_passes_the_weaker(int theirs, int its, string blocks)
    {
        var game = Start();
        var it = Play(game, "Den Protector", "{1}{G}");
        if (its == 3) Count(game, it, "+1/+1", 1);
        var (foe, other) = (Foe(game, theirs), Mine(game));
        Declare(game, it, other);
        Assert.Equal(blocks, Blocked(game, [it, other], (foe, it)));
    }

    [Fact]
    public void Den_Protector_turned_up_returns_a_card()
    {
        var game = Start(new Do("Trick"));
        var (trick, _, theirs) = (Bury(game, Trick()), Bury(game, Bear), Bury(game, Trick("Other"), P1));
        var it = Hold(game, Named("Den Protector"));
        As(game, it, "face down", "{3}");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        TurnUp(game, it, "{1}{G}");
        Assert.Equal(("3/2", 1, Zone.Hand, "Test Bear,Trick"), (PT(game, it), Counters(game, it), In(game, trick), Offer(game)));
    }

    [Fact]
    public void Treetop_Sentinel_is_safe_from_green()
    {
        var game = Start();
        var it = Play(game, "Treetop Sentinel", "{2}{U}{U}");
        var (green, blue, ground) = (Foe(game, name: "Green", cost: "{G}", keywords: "Reach"), Foe(game, name: "Blue", cost: "{U}", keywords: "Flying"), Foe(game, name: "Ground", cost: "{U}"));
        Assert.Equal((false, true), (Aimable(game, it, "Giant Growth", P0), Aimable(game, it, "Shock", P1)));
        Declare(game, it);
        Assert.Equal(("Blue", "2/3"), (Blocked(game, [it], (green, it), (ground, it), (blue, it)), PT(game, it)));
        Hit(game, green, it, 5);
        Assert.Equal((0, true), (Damage(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ulamog_the_Infinite_Gyre_destroys_as_it_is_cast(bool countered)
    {
        var game = Start(new Do("Plains"));
        var (land, _) = (Put(game, "Plains", P1), Lands(game, 2));
        var it = Play(game, "Ulamog, the Infinite Gyre", "{11}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal((Zone.Battlefield, 2), (In(game, land), game.State.Stack.Count));
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, Zone.Stack), (In(game, land), In(game, it)));
        if (countered) Theirs(game, "Counterspell", "Ulamog, the Infinite Gyre");
        Settle(game);
        Assert.Equal(countered ? Zone.Library : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Ulamog_the_Infinite_Gyre_annihilates_four_and_withstands_destruction()
    {
        var game = Start();
        var it = Put(game, "Ulamog, the Infinite Gyre");
        Assert.Equal("10/10", PT(game, it));
        var lands = Lands(game, 6, "Plains", P1);
        Lands(game, 3);
        Declare(game, it);
        Assert.Equal((4, 3), (lands.Count(x => In(game, x) == Zone.Graveyard), On(game, "Forest")));
        Theirs(game, "Murder", "Ulamog, the Infinite Gyre");
        Hit(game, lands[0], it, 12);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("dies", 2, 0)]
    [InlineData("discarded", 2, 0)]
    [InlineData("milled", 2, 0)]
    [InlineData("exiled", 0, 2)]
    public void Ulamog_the_Infinite_Gyre_shuffles_the_graveyard_back(string how, int back, int stay)
    {
        var game = Start();
        var it = Put(game, "Ulamog, the Infinite Gyre", zone: how switch { "milled" => Zone.Library, "discarded" => Zone.Hand, _ => Zone.Battlefield });
        Bury(game, Trick());
        Bury(game, Bear);
        Bury(game, Bear, P1);
        var library = Library(game) - (how == "milled" ? 1 : 0);
        if (how == "discarded") game.Discard(P0, it);
        else game.MoveToZone(it, how == "exiled" ? Zone.Exile : Zone.Graveyard);
        Settle(game);
        Assert.Equal((how == "exiled" ? Zone.Exile : Zone.Library, library + back + (back > 0 ? 1 : 0), stay, 1), (In(game, it), Library(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Ramirez_DePietro_strikes_first()
    {
        var game = Start();
        var it = Play(game, "Ramirez DePietro", "{3}{U}{B}{B}");
        var foe = Foe(game, 5, 4);
        Fight(game, [it], (foe, it));
        Assert.Equal(("Graveyard,Battlefield", 0, "4/3"), (Zones(game, foe, it), Damage(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(0, "{4}{W}")]
    [InlineData(1, "{3}{W}")]
    [InlineData(5, "{W}")]
    public void Static_Snare_is_cheaper_in_an_attack(int attackers, string mana)
    {
        var game = Start(new Do("Foe"));
        Next(game, P1);
        var foes = Enumerable.Range(0, Math.Max(1, attackers)).Select(_ => Foe(game)).ToArray();
        Mine(game);
        Put(game, Idol(), P1);
        if (attackers > 0) Declare(game, foes);
        var it = Play(game, "Static Snare", mana);
        Assert.Equal((Zone.Exile, string.Join(",", foes.Select(_ => "Foe"))), (In(game, foes[0]), Offer(game)));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((foes.Length, P1), (On(game, "Foe", P1), game.State.Battlefield.First(x => x.Card.Name == "Foe").Controller));
    }

    [Fact]
    public void Static_Snare_takes_an_artifact_too()
    {
        var game = Start();
        var relic = Put(game, Relic(), P1);
        Play(game, "Static Snare", "{4}{W}");
        Assert.Equal(Zone.Exile, In(game, relic));
    }

    [Theory]
    [InlineData("P1", 1, 0, "17:17", 0)]
    [InlineData("P1", 0, 1, "20:17", 0)]
    [InlineData("P1", 1, 1, "17:14", 0)]
    [InlineData("Foe", 1, 0, "17:20", 3)]
    [InlineData("Foe", 0, 0, "20:20", 3)]
    public void Chain_of_Plasma_goes_back_and_forth_while_cards_are_discarded(string aim, int theirs, int mine, string lives, int damage)
    {
        var game = Start(new Do(aim == "Foe" ? "Foe|P1" : "P1"), new Do("P0"));
        var foe = Foe(game, 2, 9);
        for (var i = 0; i < theirs; i++) Hold(game, Trick(), P1);
        for (var i = 0; i < mine; i++) Hold(game, Trick());
        Play(game, "Chain of Plasma", "{1}{R}");
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
        Assert.Equal((0, aim == "P1" && theirs == 0 ? mine : 0), (Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Chain_of_Plasma_asks_the_controller_of_what_it_killed()
    {
        var game = Start(new Do("Foe"), new Do("P0"));
        var foe = Foe(game);
        Hold(game, Trick(), P1);
        Play(game, "Chain of Plasma", "{1}{R}");
        Assert.Equal((Zone.Graveyard, "17:20", 0), (In(game, foe), Lives(game), Hand(game, P1)));
    }

    [Fact]
    public void Chain_of_Plasma_ends_where_nobody_wants_to_discard()
    {
        var game = Start(new Do("P1"), new Do("P0", yes: false));
        Hold(game, Trick(), P1);
        Play(game, "Chain of Plasma", "{1}{R}");
        Assert.Equal(("20:17", 1), (Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Write_into_Being_manifests_one_and_places_the_other(bool top)
    {
        var game = Start(new Do("Ox", yes: top, says: top ? "top" : "bottom"));
        var cards = Deck(game, "Rune:1:Instant Ox:3 Cat:1");
        Play(game, "Write into Being", "{2}{U}");
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature", P0), (In(game, cards[1]), game.State.Object(cards[1]).FaceDown, Looks(game, cards[1]), game.State.Object(cards[1]).Controller));
        Assert.Equal(top ? "Rune,Cat" : "Cat,Forest", Tops(game, 2));
        Assert.Equal(!top, Bottoms(game, 1) == "Rune");
        TurnUp(game, cards[1], "{3}");
        Assert.Equal("Ox", game.State.Object(cards[1]).Card.Name);
    }

    [Fact]
    public void Wandering_Fumarole_walks_and_turns_over()
    {
        var game = Start();
        var it = PlayLand(game, "Wandering Fumarole");
        Assert.Equal((true, "RU"), (Tapped(game, it), TapsFor(game, it)));
        Tap(game, it);
        Pay(game, it, "{2}{U}{R}");
        Assert.Equal("1/4 Blue Red Creature Land Elemental", Looks(game, it));
        Pay(game, it, "", "switch");
        Assert.Equal("4/1", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("5/2", PT(game, it));
        Pay(game, it, "", "switch");
        Assert.Equal("2/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
        Assert.False(Offered(game, it, "", "switch"));
    }

    [Theory]
    [InlineData("Terramorphic Expanse", false, "Plains", "Plains", true)]
    [InlineData("Grasslands", true, "Savannah", "Forest,Plains,Savannah", false)]
    [InlineData("Grasslands", true, "Plains", "Forest,Plains,Savannah", false)]
    public void Terramorphic_Expanse_and_Grasslands_fetch_a_land(string name, bool tapped, string land, string among, bool enters)
    {
        var game = Start(new Do(land));
        Empty(game);
        foreach (var card in new[] { "Savannah", "Plains", "Forest", "Island" }.Where(x => name == "Grasslands" || x is "Savannah" or "Plains")) Top(game, card);
        Top(game, Bear);
        var it = PlayLand(game, name);
        Assert.Equal(tapped, Tapped(game, it));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        var found = game.State.Battlefield.Single();
        Assert.Equal((Zone.Graveyard, land, among, enters, 1), (In(game, it), found.Card.Name, Offer(game), found.Tapped, game.P0().LandsPlayedThisTurn));
        Assert.Contains(game.Log, x => x is LibraryShuffled);
    }

    [Theory]
    [InlineData(true, "Foe")]
    [InlineData(false, "")]
    public void Loathsome_Catoblepas_must_be_blocked_once_it_has_called(bool used, string blocks)
    {
        var game = Start();
        var it = Play(game, "Loathsome Catoblepas", "{5}{B}");
        var foe = Foe(game);
        if (used) Pay(game, it, "{2}{G}");
        Declare(game, it);
        Combat(game, Step.DeclareBlockers, [it]);
        Assert.Equal((blocks, "3/3"), (game.State.Object(foe).Blocks(it) ? "Foe" : "", PT(game, it)));
    }

    [Fact]
    public void Loathsome_Catoblepas_sickens_as_it_dies()
    {
        var game = Start();
        var it = Put(game, "Loathsome Catoblepas");
        var (foe, mine) = (Foe(game, 5, 5), Mine(game, 5, 5));
        Dies(game, it);
        Assert.Equal(("2/2", "5/5", "Foe"), (PT(game, foe), PT(game, mine), Offer(game)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("Forest", false, Zone.Hand, 0)]
    [InlineData("Ox:3", false, Zone.Library, 1)]
    [InlineData("Ox:3", true, Zone.Graveyard, 1)]
    public void Tomb_Robber_explores_for_a_card(string top, bool away, Zone zone, int counters)
    {
        var game = Start(new Do(yes: away));
        var it = Play(game, "Tomb Robber", "{2}{B}");
        Assert.Equal(("1/1", true), (PT(game, it), Has(game, it, "Menace")));
        Assert.False(Offered(game, it, "{1}"));
        var (held, card) = (Hold(game, Trick()), Deck(game, top)[0]);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, zone, counters), (In(game, held), In(game, card), Counters(game, it)));
        if (zone == Zone.Library) Assert.Equal("Ox", Tops(game, 1));
    }

    [Fact]
    public void Tomb_Robber_slips_by_a_single_blocker()
    {
        var game = Start();
        var it = Put(game, "Tomb Robber");
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        Declare(game, it);
        Assert.Equal(("", "A,B"), (Blocked(game, [it], (a, it)), Blocked(game, [it], (a, it), (b, it))));
    }

    [Fact]
    public void Anger_of_the_Gods_exiles_what_it_hurt_if_it_dies_this_turn()
    {
        var game = Start();
        var (small, big, mine, bird) = (Foe(game, 3, 3), Foe(game, 4, 4, "Big"), Mine(game), Put(game, "Weatherseed Faeries", P1));
        Play(game, "Anger of the Gods", "{1}{R}{R}");
        Assert.Equal(("Exile,Battlefield,Exile,Battlefield", 3, 0), (Zones(game, small, big, mine, bird), Damage(game, big), Damage(game, bird)));
        var late = Foe(game, name: "Late");
        Dies(game, big);
        Dies(game, bird);
        Dies(game, late);
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, big, bird, late));
        var next = Foe(game, 4, 4, "Next");
        Cast(game, "Anger of the Gods");
        Next(game, P1);
        Dies(game, next);
        Assert.Equal(Zone.Graveyard, In(game, next));
    }

    [Theory]
    [InlineData("Plains|Island|Swamp", "Island,Plains,Swamp")]
    [InlineData("Swamp", "Swamp")]
    public void Nissas_Renewal_finds_up_to_three_basics_and_gives_seven_life(string wants, string found)
    {
        var game = Start(new Do(wants));
        Empty(game);
        foreach (var card in new[] { "Plains", "Island", "Swamp", "Mountain", "Savannah" }) Top(game, card);
        Play(game, "Nissa's Renewal", "{5}{G}");
        Assert.Equal((found, 27, 5 - found.Split(',').Length, "Island,Mountain,Plains,Swamp"), (Board(game), Life(game), Library(game), Offer(game)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Favor_of_the_Mighty_protects_the_greatest_alone()
    {
        var game = Start();
        Play(game, "Favor of the Mighty", "{1}{W}");
        var (four, tie, three) = (Mine(game, name: "Four", cost: "{4}"), Foe(game, name: "Tie", cost: "{2}{G}{G}"), Mine(game, name: "Three", cost: "{3}"));
        Put(game, Idol("Ten", "{10}"), P0);
        bool Open(ObjectId id, string spell) => Aimable(game, id, spell, P1);
        Assert.Equal((false, false, false, false, true), (Open(four, "Shock"), Open(four, "Giant Growth"), Open(four, "Doom Blade"), Open(tie, "Shock"), Open(three, "Shock")));
        Assert.False(Open(four, "Unsummon") || Open(four, "Swords to Plowshares"));
        var five = Foe(game, name: "Five", cost: "{5}");
        Assert.Equal((true, true, false), (Open(four, "Shock"), Open(tie, "Shock"), Open(five, "Shock")));
        Dies(game, five);
        Assert.False(Open(four, "Shock"));
    }

    [Theory]
    [InlineData("{2}{R}{G}")]
    [InlineData("{2}{W}{G}")]
    public void Marisis_Twinclaws_strike_twice(string mana)
    {
        var game = Start();
        var it = Play(game, "Marisi's Twinclaws", mana);
        Fight(game, [it]);
        Assert.Equal((16, "2/4"), (Life(game, P1), PT(game, it)));
        var foe = Foe(game, 3, 4);
        game.Emit(new Untapped(it));
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, 3), (In(game, foe), Damage(game, it)));
    }

    [Fact]
    public void Knights_of_Dol_Amroth_grow_with_the_second_card_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Knights of Dol Amroth", "{3}{U}");
        string Seen(PlayerId who, int cards)
        {
            game.Draw(who, cards);
            Settle(game);
            return PT(game, it);
        }
        Assert.Equal(["3/3", "4/4", "4/4"], new[] { Seen(P0, 1), Seen(P0, 1), Seen(P0, 2) });
        Next(game, P1);
        Assert.Equal(["4/4", "5/5"], new[] { Seen(P1, 2), Seen(P0, 2) });
    }

    [Fact]
    public void Young_Blue_Dragon_follows_Sand_Augury()
    {
        var game = Start();
        var it = Hold(game, Named("Young Blue Dragon // Sand Augury"));
        Deck(game, "A:1 B:1 C:1");
        Assert.Null(Way(game, it, "{U}", Back));
        CastIt(game, it, "{1}{U}", Back);
        Assert.Equal((Zone.Exile, "B", "C", "A"), (In(game, it), HandOf(game), Tops(game, 1), Bottoms(game, 1)));
        Assert.Null(Way(game, it, "{1}{U}"));
        CastIt(game, it, "{4}{U}");
        Assert.Equal((Zone.Battlefield, "3/3 Blue Creature Dragon", true), (In(game, it), Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Refocus_untaps_and_draws()
    {
        var game = Start();
        var mine = Mine(game);
        Tap(game, mine);
        Play(game, "Refocus", "{1}{U}");
        Assert.Equal((false, 1), (Tapped(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("Golem:Artifact+Creature", 2)]
    [InlineData("Golem:Artifact+Creature Ox:Creature Trick:Instant Island:Land", 4)]
    public void Lucid_Dreams_draws_for_each_card_type(string buried, int drawn)
    {
        var game = Start();
        foreach (var card in buried.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':'))) Bury(game, Thing(card[0], "{1}", card[1].Split('+')));
        Bury(game, Idol(), P1);
        Play(game, "Lucid Dreams", "{3}{U}{U}");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Sanctified_Charge_strengthens_all_and_quickens_the_white()
    {
        var game = Start();
        var (white, green, foe) = (Mine(game, cost: "{W}"), Mine(game, name: "Green"), Foe(game, cost: "{W}"));
        Play(game, "Sanctified Charge", "{4}{W}");
        Assert.Equal(("4/3 4/3 2/2", true, false, false), (PTs(game, white, green, foe), Has(game, white, "FirstStrike"), Has(game, green, "FirstStrike"), Has(game, foe, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("2/2 2/2", false), (PTs(game, white, green), Has(game, white, "FirstStrike")));
    }

    [Fact]
    public void Minecart_Daredevil_gives_a_ride_first()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Hold(game, Named("Minecart Daredevil // Ride the Rails"));
        CastIt(game, it, "{1}{R}", Back);
        Assert.Equal(("4/3", Zone.Exile), (PT(game, mine), In(game, it)));
        CastIt(game, it, "{2}{R}");
        Assert.Equal("4/2 Red Creature Dwarf Knight", Looks(game, it));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Play(Start(), "Minecart Daredevil // Ride the Rails", "{2}{R}");
    }

    const string Jadzi = "Jadzi, Oracle of Arcavios // Journey to the Oracle";

    [Theory]
    [InlineData("Ox:7", true, 1, Zone.Battlefield, 0)]
    [InlineData("Ox:7", false, 1, Zone.Library, 1)]
    [InlineData("Ox:7", true, 0, Zone.Library, 0)]
    [InlineData("Forest", true, 1, Zone.Battlefield, 1)]
    public void Jadzi_Oracle_of_Arcavios_casts_what_she_sees_for_one_mana(string top, bool yes, int mana, Zone zone, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Jadzi, Oracle of Arcavios // Journey to the Oracle", "{6}{U}{U}");
        Assert.Equal("5/5", PT(game, it));
        var card = Deck(game, top)[0];
        CastIt(game, Hold(game, Trick()), "{1}", settle: false);
        Pool(game, $"{{{mana}}}");
        Settle(game);
        Assert.Equal((zone, left, 0), (In(game, card), game.P0().Pool.Total, game.P0().LandsPlayedThisTurn));
        if (top == "Forest") Assert.False(Tapped(game, card));
    }

    [Theory]
    [InlineData("Trick", "P0", 1)]
    [InlineData("Trick", "P1", 0)]
    [InlineData("Ox", "P0", 0)]
    public void Jadzi_Oracle_of_Arcavios_sees_your_instants_and_sorceries(string spell, string whose, int lands)
    {
        var game = Start();
        Put(game, Jadzi);
        Cast(game, spell == "Ox" ? Creature("Ox") : Trick(), whose == "P0" ? P0 : P1);
        Assert.Equal(lands, On(game, "Forest"));
    }

    [Fact]
    public void Jadzi_Oracle_of_Arcavios_sees_a_copy_too()
    {
        var game = Start(new Do("Shock|P1"));
        Put(game, Jadzi);
        Cast(game, "Shock", settle: false);
        game.CheckStateAndTriggers();
        Cast(game, "Twincast");
        Assert.Equal((3, 16), (On(game, "Forest"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Jadzi", Zone.Battlefield)]
    [InlineData("Journey", Zone.Graveyard)]
    public void Jadzi_Oracle_of_Arcavios_may_cast_either_face_of_what_she_sees(string face, Zone zone)
    {
        var game = Start(new Do(says: face));
        Put(game, Named(Jadzi) with { Supertypes = [] }, P0);
        var card = Top(game, Jadzi);
        CastIt(game, Hold(game, Trick()), "{1}", settle: false);
        Pool(game, "{1}");
        Settle(game);
        Assert.Equal((zone, 0), (In(game, card), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Sand Augury", "{1}{U}", Zone.Exile)]
    [InlineData("Young Blue Dragon", "{4}{U}", Zone.Battlefield)]
    public void Chandra_Torch_of_Defiance_casts_an_adventurer_either_way(string face, string mana, Zone zone)
    {
        var game = Start(new Do(says: face));
        var it = Put(game, "Chandra, Torch of Defiance");
        var card = Top(game, "Young Blue Dragon // Sand Augury");
        Pool(game, mana);
        game.Take(Abilities(game, it).First(x => x.Text.Contains("exile the top card", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((zone, 0, 20), (In(game, card), game.P0().Pool.Total, Life(game, P1)));
    }

    [Fact]
    public void Jadzi_Oracle_of_Arcavios_goes_home_for_a_card()
    {
        var game = Start();
        var it = Put(game, Jadzi);
        Assert.False(Offered(game, it));
        var held = Hold(game, Trick());
        Pay(game, it);
        Assert.Equal("Hand,Graveyard", Zones(game, it, held));
    }

    [Theory]
    [InlineData(5, 3, true, Zone.Hand, 0)]
    [InlineData(5, 3, false, Zone.Graveyard, 1)]
    [InlineData(4, 3, true, Zone.Graveyard, 1)]
    [InlineData(8, 0, true, Zone.Hand, 0)]
    public void Journey_to_the_Oracle_puts_lands_down_and_comes_back_with_eight(int there, int held, bool yes, Zone zone, int left)
    {
        var game = Start(new Do("Island|Trick"));
        Lands(game, there);
        Say(game, "discard", yes ? "yes" : "no");
        for (var i = 0; i < held; i++) Put(game, "Island", zone: Zone.Hand);
        var trick = Hold(game, Trick());
        var it = Hold(game, Named("Jadzi, Oracle of Arcavios // Journey to the Oracle"));
        As(game, it, Back, "{2}{G}{G}");
        Assert.Equal((held, zone, left == 1 ? Zone.Hand : Zone.Graveyard), (On(game, "Island"), In(game, it), In(game, trick)));
        if (zone == Zone.Hand) Assert.Equal(Jadzi, HandOf(game));
    }

    [Fact]
    public void Journey_to_the_Oracle_may_keep_a_land()
    {
        var game = Start(new Do("Island"));
        foreach (var land in new[] { "Island", "Swamp" }) Put(game, land, zone: Zone.Hand);
        As(game, Hold(game, Named(Jadzi)), Back, "{2}{G}{G}");
        Assert.Equal(("Island", "Swamp", 0), (Board(game), HandOf(game), game.P0().LandsPlayedThisTurn));
    }

    [Fact]
    public void Yshtola_Rhul_flickers_twice_in_her_two_end_steps()
    {
        var game = Start(new Do("Coiling Oracle") { Attacking = [] }, new Do { Attacking = [] });
        Empty(game);
        foreach (var _ in Enumerable.Range(0, 9)) Top(game, Trick());
        var it = Play(game, "Y'shtola Rhul", "{4}{U}{U}");
        Assert.Equal("3/5", PT(game, it));
        var (oracle, foe) = (Put(game, "Coiling Oracle"), Foe(game));
        Settle(game);
        var hand = Hand(game);
        Count(game, oracle, "+1/+1", 1);
        game.PlayTurn(P0);
        Assert.Equal((2, 3, 0), (game.Log.OfType<StepBegan>().Count(x => x.Step == Step.End), Hand(game) - hand, Counters(game, oracle)));
        Assert.Equal("Coiling Oracle,Y'shtola Rhul", Offer(game, "target"));
        hand = Hand(game);
        game.PlayTurn(P1);
        Assert.Equal((3, hand), (game.Log.OfType<StepBegan>().Count(x => x.Step == Step.End), Hand(game)));
    }

    [Fact]
    public void Yshtola_Rhul_gives_a_stolen_creature_back()
    {
        var game = Start(new Do("Foe") { Attacking = [] }, new Do { Attacking = [] });
        Put(game, "Y'shtola Rhul");
        var foe = Foe(game);
        Cast(game, "Control Magic");
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    public void Solar_Blast_burns(string aim, int life, int damage)
    {
        var game = Start(new Do(aim));
        var foe = Foe(game, 1, 4);
        Play(game, "Solar Blast", "{3}{R}");
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, 19)]
    [InlineData(false, 20)]
    public void Solar_Blast_cycled_burns_a_little(bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        Cycle(game, "Solar Blast", "{1}{R}{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Baseball_Bat_is_taken_up_and_knocks_a_creature_down()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Baseball Bat", "{G}{W}");
        Assert.Equal(((ObjectId?)mine, "3/3", "Mine,Other"), (game.State.Object(it).AttachedTo, PT(game, mine), Offer(game)));
        Declare(game, other);
        Assert.False(Tapped(game, foe));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(other));
        Declare(game, mine);
        Assert.True(Tapped(game, foe));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Wants(game, new Do("Other"));
        Pay(game, it, "{3}");
        Assert.Equal("2/2 3/3", PTs(game, mine, other));
        OnlyAsASorcery(game, it, "{3}");
    }

    [Fact]
    public void Baseball_Bat_may_tap_nothing()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Baseball Bat");
        Wants(game, new Do("none", few: true));
        Declare(game, mine);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData(true, "Plains")]
    [InlineData(false, "")]
    public void Borderland_Ranger_may_find_a_basic(bool yes, string hand)
    {
        var game = Start(new Do("Plains", yes: yes));
        Top(game, "Plains");
        Top(game, "Savannah");
        var it = Play(game, "Borderland Ranger", "{2}{G}");
        Assert.Equal((hand, "2/2"), (HandOf(game), PT(game, it)));
        if (yes) Assert.DoesNotContain("Savannah", Offer(game));
    }

    [Fact]
    public void Shimmerscale_Drake_flies_or_cycles()
    {
        var game = Start();
        var it = Play(game, "Shimmerscale Drake", "{4}{U}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Flying")));
        Cycle(game, "Shimmerscale Drake", "{2}");
    }

    [Fact]
    public void Dakmor_Sorceress_is_as_strong_as_your_Swamps()
    {
        var game = Start();
        Lands(game, 2, "Swamp");
        Tap(game, Put(game, "Overgrown Tomb"), Put(game, "Forest"));
        Lands(game, 2, "Swamp", P1);
        var it = Play(game, "Dakmor Sorceress", "{5}{B}");
        Assert.Equal("3/4", PT(game, it));
        Put(game, "Swamp");
        Assert.Equal(("4/4", "4/4"), (PT(game, it), PT(game, Put(game, "Dakmor Sorceress", zone: Zone.Graveyard))));
    }

    [Fact]
    public void Mmmenon_Uthros_Exile_strengthens_for_each_artifact()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Mm'menon, Uthros Exile", "{1}{U}{R}");
        Assert.Equal(("1/3", true, 0), (PT(game, it), Has(game, it, "Flying"), Counters(game, mine)));
        Put(game, Relic(), P0);
        Settle(game);
        Assert.Equal((1, "Foe,Mine,Mm'menon, Uthros Exile"), (Counters(game, mine), Offer(game)));
        Put(game, Relic() with { IsToken = true }, P0);
        Settle(game);
        Put(game, Relic(), P1);
        Put(game, Idol(), P0);
        Settle(game);
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Bulls_Strength_untaps_and_tramples()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Tap(game, mine);
        Play(game, "Bull's Strength", "{1}{G}");
        Assert.Equal(("4/4", true, false), (PT(game, mine), Has(game, mine, "Trample"), Tapped(game, mine)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData(false, 17, Zone.Exile)]
    [InlineData(true, 20, Zone.Hand)]
    public void Anguished_Unmaking_costs_three_life_if_it_resolves(bool gone, int life, Zone zone)
    {
        var game = Start(new Do("Idol"));
        var idol = Put(game, Idol(), P1);
        Put(game, "Plains", P1);
        Play(game, "Anguished Unmaking", "{1}{W}{B}", settle: false);
        if (gone) game.MoveToZone(idol, Zone.Hand);
        Settle(game);
        Assert.Equal((life, 20, zone), (Life(game), Life(game, P1), In(game, idol)));
        Assert.DoesNotContain("Plains", Offer(game));
    }

    [Fact]
    public void Svyelunite_Temple_gives_one_or_all()
    {
        var game = Start();
        var it = PlayLand(game, "Svyelunite Temple");
        Assert.Equal((true, "U"), (Tapped(game, it), TapsFor(game, it)));
        CastIt(game, Hold(game, Trick(cost: "{U}")), "");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.Emit(new Untapped(it));
        Assert.Null(Way(game, Hold(game, Trick(cost: "{U}{U}{U}")), ""));
        CastIt(game, Hold(game, Trick(cost: "{U}{U}")), "");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("", "{4}{B}")]
    [InlineData("Cleric", "{3}{B}")]
    [InlineData("Cleric|Cleric", "{3}{B}")]
    [InlineData("Cleric|Cleric Wizard", "{2}{B}")]
    [InlineData("Cleric|Rogue|Warrior|Wizard|Bear", "{B}")]
    public void Deadly_Alliance_is_cheaper_with_a_party(string party, string mana)
    {
        var game = Start(new Do("Walker"));
        var (walker, foe) = (Put(game, Walker(), P1), Foe(game, type: "Rogue"));
        foreach (var type in party.Split('|', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        Play(game, "Deadly Alliance", mana);
        Assert.Equal("Graveyard,Battlefield", Zones(game, walker, foe));
    }

    [Fact]
    public void Sunweb_ignores_the_small()
    {
        var game = Start();
        var it = Play(game, "Sunweb", "{3}{W}");
        Assert.Equal(("5/6", true, ""), (PT(game, it), Has(game, it, "Flying"), Declare(game, it)));
        Next(game, P1);
        var (two, three) = (Foe(game, 2, 2, "Two"), Foe(game, 3, 3, "Three", keywords: "Flying"));
        Declare(game, two, three);
        Assert.Equal(("", "Sunweb"), (Blocked(game, [two, three], (it, two)), Blocked(game, [two, three], (it, three))));
    }

    [Fact]
    public void Golgari_Keyrune_wakes_as_an_Insect()
    {
        var game = Start();
        var it = Play(game, "Golgari Keyrune", "{3}");
        Assert.Equal(("BG", "Colorless Artifact"), (TapsFor(game, it), Looks(game, it)));
        Tap(game, it);
        Pay(game, it, "{B}{G}");
        Assert.Equal(("2/2 Black Green Artifact Creature Insect", true), (Looks(game, it), Has(game, it, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(("Colorless Artifact", false), (Looks(game, it), Has(game, it, "Deathtouch")));
    }

    const string Emet = "Emet-Selch, Unsundered // Hades, Sorcerer of Eld";

    [Fact]
    public void Emet_Selch_Unsundered_loots_coming_and_attacking()
    {
        var game = Start(new Do("Trick"));
        Hold(game, Trick());
        var it = Play(game, "Emet-Selch, Unsundered // Hades, Sorcerer of Eld", "{1}{U}{B}");
        Assert.Equal(("Forest", "Trick", "2/4"), (HandOf(game), GraveOf(game), PT(game, it)));
        Hold(game, Trick());
        Fight(game, [it]);
        Assert.Equal(("Forest,Forest", "Trick,Trick", false), (HandOf(game), GraveOf(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData(14, true, true)]
    [InlineData(13, true, false)]
    [InlineData(14, false, false)]
    public void Emet_Selch_Unsundered_becomes_Hades_over_fourteen_cards(int buried, bool yes, bool turned)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, Emet);
        Settle(game);
        while (game.P0().Graveyard.Count < buried) Bury(game, Trick());
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(turned ? ("Hades, Sorcerer of Eld", "6/6", true) : (Emet, "2/4", true), (game.State.Object(it).Card.Name, PT(game, it), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Hades_Sorcerer_of_Eld_plays_from_the_graveyard_and_leaves_nothing_there()
    {
        var game = Start();
        var it = Put(game, Emet);
        var (spell, land, ox, theirs) = (Bury(game, Trick()), Bury(game, Named("Forest")), Bury(game, Creature("Ox")), Bury(game, Trick("Other"), P1));
        game.Transform(it);
        Assert.Null(Way(game, theirs, "{1}"));
        Assert.Null(Way(game, spell, ""));
        CastIt(game, spell, "{1}");
        Assert.Equal(Zone.Exile, In(game, spell));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Tap(game, land);
        CastIt(game, ox, "{1}{G}");
        Assert.Equal("Battlefield,Battlefield", Zones(game, land, ox));
        var (foe, token) = (Foe(game), Put(game, Creature("Mite") with { IsToken = true }, P0));
        Dies(game, ox);
        Dies(game, foe);
        Dies(game, token);
        game.Discard(P0, Hold(game, Trick("Held")));
        Settle(game);
        game.MoveToZone(game.P0().Library[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(("", "Foe,Other"), (GraveOf(game), GraveOf(game, P1)));
        Assert.Equal(Zone.Exile, In(game, ox));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("Murder", Zone.Graveyard)]
    [InlineData("Searing Wind", Zone.Exile)]
    public void Hades_Sorcerer_of_Eld_sees_a_spell_go_only_while_he_is_there(string spell, Zone zone)
    {
        var game = Start(new Do(Emet + "|Hades, Sorcerer of Eld"));
        var it = Put(game, Emet);
        game.Transform(it);
        var cast = Cast(game, spell, each: 9);
        Assert.Equal((Zone.Exile, zone), (In(game, it), In(game, cast)));
    }

    [Fact]
    public void Hades_Sorcerer_of_Eld_waits_for_your_turn_and_strikes_with_vigilance()
    {
        var game = Start();
        var it = Put(game, Emet);
        var spell = Bury(game, Trick());
        game.Transform(it);
        Fight(game, [it]);
        Assert.Equal((14, false), (Life(game, P1), Tapped(game, it)));
        Next(game, P1);
        Assert.Null(Way(game, spell, "{1}"));
        Next(game, P0);
        Assert.NotNull(Way(game, spell, "{1}"));
    }

    static ObjectId Wanderer(Game game, string text, int loyalty = 5)
    {
        var it = Put(game, "The Eternal Wanderer");
        Use(game, it, text);
        Assert.Equal(loyalty, Counters(game, it, "loyalty"));
        return it;
    }

    [Theory]
    [InlineData("Foe", "P1")]
    [InlineData("Mine", "P0")]
    public void The_Eternal_Wanderer_sends_one_away_until_its_owners_end_step(string aim, string whose)
    {
        var game = Start(new Do(aim));
        var id = aim == "Foe" ? Foe(game) : Mine(game);
        Count(game, id, "+1/+1", 1);
        Put(game, Idol(), P1);
        Wanderer(game, "[+1]", 6);
        Assert.Equal((Zone.Exile, aim), (In(game, id), Offer(game)));
        Begin(game, Step.End);
        Assert.Equal(whose == "P0" ? Zone.Battlefield : Zone.Exile, In(game, id));
        Next(game, P1);
        Assert.Equal(whose == "P0" ? Zone.Battlefield : Zone.Exile, In(game, id));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Battlefield, 0, whose), (In(game, id), Counters(game, id), game.State.Object(id).Controller == P0 ? "P0" : "P1"));
    }

    [Fact]
    public void The_Eternal_Wanderer_calls_a_Samurai()
    {
        var game = Start();
        var it = Play(game, "The Eternal Wanderer", "{4}{W}{W}");
        Assert.Equal(5, Counters(game, it, "loyalty"));
        Use(game, it, "[0]");
        Assert.Equal(("2/2 White Creature Samurai DoubleStrike", 5), (Made(game), Counters(game, it, "loyalty")));
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void The_Eternal_Wanderer_leaves_each_player_the_creature_you_choose()
    {
        var game = Start(new Do("Mine|Foe"), new Do("Other"));
        ObjectId[] all = [Mine(game), Mine(game, name: "More"), Foe(game), Foe(game, name: "Other"), Foe(game, name: "Shy", keywords: "Hexproof"), Put(game, Relic(), P1)];
        Wanderer(game, "choose a creature", 1);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, all));
    }

    [Fact]
    public void The_Eternal_Wanderer_is_attacked_by_one_creature_alone()
    {
        var game = Start();
        var it = Put(game, "The Eternal Wanderer");
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        Next(game, P1);
        Of(game, P1).Against[a] = it;
        Of(game, P1).Against[b] = it;
        Fight(game, [a, b]);
        Assert.Equal((3, 20), (Counters(game, it, "loyalty"), Life(game)));
        Next(game, P0);
        Next(game, P1);
        foreach (var id in new[] { a, b }) game.Emit(new Untapped(id));
        Of(game, P1).Against.Remove(b);
        Fight(game, [a, b]);
        Assert.Equal((1, 18), (Counters(game, it, "loyalty"), Life(game)));
    }

    [Fact]
    public void Megantic_Sliver_makes_your_Slivers_huge()
    {
        var game = Start();
        var it = Play(game, "Megantic Sliver", "{5}{G}");
        Assert.Equal("6/6 4/4 2/2 2/2", PTs(game, it, Mine(game, 1, 1, type: "Sliver"), Foe(game, type: "Sliver"), Mine(game)));
    }

    [Theory]
    [InlineData("Relic:1:Artifact Ox:2 Forest", true, "Relic", 0)]
    [InlineData("Relic:1:Artifact Ox:2 Forest", false, "", 1)]
    [InlineData("Rune:1:Instant Ox:2 Forest", true, "", 1)]
    public void Tomakul_Scrapsmith_mills_for_an_artifact_or_grows(string top, bool yes, string hand, int counters)
    {
        var game = Start(yes ? new Do() : new Do("none", yes: false, few: true));
        Deck(game, top);
        var it = Play(game, "Tomakul Scrapsmith", "{2}{R}");
        Assert.Equal((hand, counters, 37 + 3, hand == "" ? 3 : 2), (HandOf(game), Counters(game, it), Library(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Mine|Car", 1, 1)]
    [InlineData("Car", 0, 2)]
    [InlineData("Mine", 2, 0)]
    public void Cloudspire_Skycycle_deals_out_two_counters(string wants, int onMine, int onCar)
    {
        var game = Start(new Do(wants));
        var (mine, car) = (Mine(game), Put(game, Relic("Car") with { Subtypes = ["Vehicle"], Power = 3, Toughness = 3 }, P0));
        Put(game, Relic(), P0);
        Foe(game);
        var it = Play(game, "Cloudspire Skycycle", "{2}{R}{W}");
        Assert.Equal((onMine, onCar, "Car,Mine"), (Counters(game, mine), Counters(game, car), Offer(game, "target")));
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        Pay(game, it);
        Assert.Equal(("2/3", true, true, Zone.Battlefield), (PT(game, it), Has(game, it, "Flying"), Now(game, it).Types.Contains("Creature"), In(game, mine)));
        Assert.True(Tapped(game, mine));
    }

    [Theory]
    [InlineData("Car", "{2}", "{3}", true)]
    [InlineData("Sword", "{2}", "{2}", false)]
    [InlineData("Car", "{3}", "{2}", false)]
    public void Anchor_to_Reality_trades_a_permanent_for_a_ride_or_a_blade(string wanted, string cost, string eaten, bool scries)
    {
        var game = Start(new Do($"Golem|{wanted}"));
        Assert.False(Castable(game, Hold(game, Named("Anchor to Reality")), "{2}{U}{U}"));
        Put(game, Idol(), P0);
        var golem = Put(game, Relic("Golem", eaten), P0);
        Top(game, Relic("Car", cost) with { Subtypes = ["Vehicle"] });
        Top(game, Relic("Sword", cost) with { Subtypes = ["Equipment"] });
        Top(game, Relic());
        Play(game, "Anchor to Reality", "{2}{U}{U}");
        Assert.Equal((Zone.Graveyard, $"{wanted}", "Car,Sword"), (In(game, golem), Board(game).Replace("Idol", "").Trim(','), Offer(game, "search")));
        Assert.Equal(scries ? [2] : [], game.Log.OfType<Scryed>().Select(x => x.Top.Count + x.Bottom.Count));
    }

    [Theory]
    [InlineData("A|B|C", "1,1,1,0", "False,False,False,True")]
    [InlineData("B", "0,1,0,0", "True,False,True,True")]
    public void Leos_Guidance_strengthens_and_untaps_up_to_three(string aims, string counters, string tapped)
    {
        var game = Start(new Do(aims));
        ObjectId[] all = [Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "C"), Mine(game, name: "D")];
        Tap(game, all);
        Play(game, "Leo's Guidance", "{2}{W}");
        Assert.Equal((counters, tapped), (string.Join(",", all.Select(x => Counters(game, x))), string.Join(",", all.Select(x => Tapped(game, x)))));
    }

    [Theory]
    [InlineData("Ox", "Ox", "Island,Relic,Rune")]
    [InlineData("Island", "Island", "Ox,Relic,Rune")]
    [InlineData("Rune", "", "Island,Ox,Relic,Rune")]
    public void Seek_the_Wilds_takes_a_creature_or_a_land(string wants, string hand, string bottom)
    {
        var game = Start(new Do(wants, few: true, yes: wants != "Rune"));
        Deck(game, "Rune:1:Instant Ox:2 Island Relic:1:Artifact Cat:1");
        Play(game, "Seek the Wilds", "{1}{G}");
        Assert.Equal((hand, "Cat", bottom), (HandOf(game), Tops(game, 1), Bottoms(game, bottom.Split(',').Length)));
        if (hand != "") Assert.Equal("Island,Ox", Offer(game));
    }

    [Fact]
    public void Bloodmark_Mentor_teaches_the_red()
    {
        var game = Start();
        var it = Play(game, "Bloodmark Mentor", "{1}{R}");
        Assert.Equal([true, true, false, false], new[] { it, Mine(game, cost: "{R}"), Mine(game), Foe(game, cost: "{R}") }.Select(x => Has(game, x, "FirstStrike")));
        var (red, foe) = (Mine(game, 3, 3, "Red", cost: "{R}"), Foe(game, 3, 3));
        Fight(game, [red], (foe, red));
        Assert.Equal("Battlefield,Graveyard", Zones(game, red, foe));
    }

    const string Trawler = "Boggart Trawler // Boggart Bog";

    [Theory]
    [InlineData("P1", 2, 0)]
    [InlineData("P0", 0, 1)]
    public void Boggart_Trawler_empties_a_graveyard(string whose, int mine, int theirs)
    {
        var game = Start(new Do(whose));
        foreach (var of in new[] { P0, P0, P1 }) Bury(game, Trick(), of);
        var it = Play(game, "Boggart Trawler // Boggart Bog", "{2}{B}");
        Assert.Equal((mine, theirs, "P0,P1", "3/1"), (game.P0().Graveyard.Count, game.P1().Graveyard.Count, Offer(game), PT(game, it)));
    }

    [Theory]
    [InlineData(true, 17, false)]
    [InlineData(false, 20, true)]
    public void Boggart_Bog_enters_tapped_unless_three_life_are_paid(bool pays, int life, bool tapped)
    {
        var game = Start(new Do(yes: pays));
        var it = Hold(game, Named(Trawler));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it && x.Back), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "Boggart Bog", life, tapped, "B"), (In(game, it), game.State.Object(it).Card.Name, Life(game), Tapped(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Humble_Budoka_cannot_be_aimed_at()
    {
        var game = Start();
        var it = Play(game, "Humble Budoka", "{1}{G}");
        Assert.Equal((false, false, "2/2"), (Aimable(game, it, "Shock", P1), Aimable(game, it, "Giant Growth", P0), PT(game, it)));
    }

    [Fact]
    public void Toggo_Goblin_Weaponsmith_makes_Rocks_to_throw()
    {
        var game = Start(new Do("Thrower|P1"));
        var it = Play(game, "Toggo, Goblin Weaponsmith", "{2}{R}");
        var (thrower, other) = (Mine(game, name: "Thrower", keywords: "Lifelink"), Foe(game));
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Empty(Tokens(game));
        Tap(game, PlayLand(game, "Forest"));
        Tap(game, Lands(game, 1));
        Settle(game);
        Assert.Equal(("Colorless Artifact Equipment, Colorless Artifact Equipment", "Rock,Rock"), (Made(game), string.Join(",", Tokens(game).Select(x => x.Card.Name))));
        var rock = Tokens(game)[0].Id;
        Assert.Empty(Abilities(game, thrower));
        Pay(game, rock, "{1}");
        Assert.Equal((ObjectId?)thrower, game.State.Object(rock).AttachedTo);
        Wants(game, new Do("P1"));
        Pay(game, thrower, "{1}{T}");
        Assert.Equal(("22:18", 1, true), (Lives(game), Tokens(game).Count, Tapped(game, thrower)));
        Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData("P1", 2, 0, 2)]
    [InlineData("P0", 1, 1, 0)]
    public void Screaming_Swarm_mills_for_each_attacker(string aim, int attackers, int me, int them)
    {
        var game = Start(new Do(aim));
        var it = Play(game, "Screaming Swarm", "{5}{U}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        ObjectId[] others = [Mine(game, name: "A"), Mine(game, name: "B")];
        Declare(game, others[..attackers]);
        Assert.Equal((me, them), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        Next(game, P1);
        Declare(game, Foe(game));
        Assert.Equal((me, them), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Screaming_Swarm_goes_back_beneath_the_top_card()
    {
        var game = Start();
        Assert.False(Offered(game, Put(game, "Screaming Swarm"), "{2}{U}"));
        Deck(game, "A:1 B:1");
        var it = Put(game, "Screaming Swarm", zone: Zone.Graveyard);
        Pay(game, it, "{2}{U}");
        Assert.Equal("A,Screaming Swarm,B", Tops(game, 3));
    }

    [Fact]
    public void Shamans_Trance_opens_their_graveyard_only_as_yours_would_be()
    {
        var game = Start(new Do("P1"));
        var (twice, bolt, ox, land) = (Put(game, "Think Twice", P1, Zone.Graveyard), Put(game, "Lightning Bolt", P1, Zone.Graveyard), Bury(game, Creature("Ox"), P1), Bury(game, Named("Forest"), P1));
        Assert.Equal((false, true), (CanCast(game, twice), CanCast(game, twice, P1)));
        Play(game, "Shaman's Trance", "{2}{R}");
        Assert.Equal((false, false, false, false), (CanCast(game, twice, P1), CanCast(game, bolt), CanCast(game, ox), CanCast(game, land)));
        As(game, twice, "with flashback", "{2}{U}");
        Assert.Equal((Zone.Exile, 1, 0), (In(game, twice), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Shamans_Trance_lets_Yawgmoths_Will_reach_their_graveyard_for_the_turn()
    {
        var game = Start(new Do("P1"));
        var (ox, land, fox) = (Bury(game, Creature("Ox"), P1), Bury(game, Named("Forest"), P1), Bury(game, Creature("Fox"), P1));
        Cast(game, "Yawgmoth's Will");
        Assert.False(CanCast(game, ox));
        Play(game, "Shaman's Trance", "{2}{R}");
        CastIt(game, ox, "{1}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Assert.Equal(("Battlefield,Battlefield", P0, P0), (Zones(game, ox, land), game.State.Object(ox).Controller, game.State.Object(land).Controller));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, fox));
    }

    [Fact]
    public void March_from_the_Tomb_brings_allies_back_up_to_eight()
    {
        var game = Start(new Do("Five|Three|One"));
        CardDefinition Ally(string name, int value) => Creature(name, type: "Ally", cost: $"{{{value}}}");
        ObjectId[] all = [Bury(game, Ally("Five", 5)), Bury(game, Ally("Three", 3)), Bury(game, Ally("One", 1)), Bury(game, Creature("Ox")), Bury(game, Ally("Nine", 9)), Bury(game, Ally("Theirs", 1), P1)];
        Play(game, "March from the Tomb", "{3}{W}{B}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, all));
    }

    const string Cat = "Mischievous Catgeist // Catlike Curiosity";

    [Fact]
    public void Mischievous_Catgeist_draws_and_haunts_another()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Mischievous Catgeist // Catlike Curiosity", "{1}{U}");
        Assert.Equal("1/1 Blue Creature Cat Spirit", Looks(game, it));
        Fight(game, [it]);
        Assert.Equal((19, 1), (Life(game, P1), Hand(game)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(1, Hand(game));
        Dies(game, it);
        Begin(game, Step.Main2);
        var mine = Mine(game);
        As(game, it, "with disturb", "{2}{U}");
        Assert.Equal((Zone.Battlefield, (ObjectId?)mine, "Blue Enchantment Aura", "Catlike Curiosity"), (In(game, it), game.State.Object(it).AttachedTo, Looks(game, it), game.State.Object(it).Card.Name));
        Fight(game, [mine]);
        Assert.Equal((16, 2), (Life(game, P1), Hand(game)));
        Dies(game, mine);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Catlike_Curiosity_on_their_creature_lets_them_draw()
    {
        var game = Start(new Do("Foe"));
        var (foe, it) = (Foe(game), Put(game, Cat, zone: Zone.Graveyard));
        CastIt(game, it, "{2}{U}", "with disturb");
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal((18, 0, 1), (Life(game), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Catlike_Curiosity_countered_is_exiled()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        var it = CastIt(game, Put(game, "Mischievous Catgeist // Catlike Curiosity", zone: Zone.Graveyard), "{2}{U}", "with disturb", settle: false);
        var counter = Hold(game, Named("Counterspell"), P1);
        Wants(game, new Do("Catlike Curiosity|" + Cat), P1);
        CastIt(game, counter, "{U}{U}", by: P1);
        Assert.Equal("Exile,Graveyard", Zones(game, it, counter));
    }

    static CardDefinition Town => Thing("Town", "{0}", "Land") with { Subtypes = ["Town"] };

    [Theory]
    [InlineData("Island", true, Zone.Battlefield)]
    [InlineData("Island", false, Zone.Hand)]
    public void PuPu_UFO_drops_a_land_and_counts_towns(string land, bool yes, Zone zone)
    {
        var game = Start(new Do(land, yes: yes));
        var it = Play(game, "PuPu UFO", "{2}");
        Assert.Equal(("0/4", true), (PT(game, it), Has(game, it, "Flying")));
        var held = Hold(game, Named(land));
        Hold(game, Trick());
        Pay(game, it, "{T}");
        Assert.Equal((zone, 0), (In(game, held), game.P0().LandsPlayedThisTurn));
        game.MoveToZone(held, Zone.Exile);
        foreach (var of in new[] { P0, P0, P0, P1 }) Put(game, Town, of);
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{3}");
        Assert.Equal("4/5", PT(game, it));
        Put(game, Town, P0);
        Assert.Equal("4/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("1/5", PT(game, it));
    }

    [Fact]
    public void Basalt_Monolith_stays_tapped_until_paid_for()
    {
        var game = Start();
        var it = Play(game, "Basalt Monolith", "{3}");
        var beside = Mine(game);
        CastIt(game, Hold(game, Trick(cost: "{3}")), "");
        Tap(game, beside);
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((true, false), (Tapped(game, it), Tapped(game, beside)));
        Pay(game, it, "{3}");
        Assert.False(Tapped(game, it));
        Assert.Null(Way(game, Hold(game, Trick(cost: "{U}")), ""));
    }

    [Fact]
    public void Amulet_of_Vigor_untaps_what_enters_tapped()
    {
        var game = Start();
        Play(game, "Amulet of Vigor", "{1}");
        var land = PlayLand(game, "Svyelunite Temple");
        Assert.False(Tapped(game, land));
        var theirs = Put(game, "Svyelunite Temple", P1);
        Settle(game);
        var late = Mine(game);
        Settle(game);
        Tap(game, late);
        Settle(game);
        Assert.Equal((true, true), (Tapped(game, theirs), Tapped(game, late)));
        Top(game, "Plains");
        Wants(game, new Do("Plains"));
        Use(game, Put(game, "Terramorphic Expanse"));
        Assert.False(game.State.Battlefield.Single(x => x.Card.Name == "Plains").Tapped);
    }

    [Theory]
    [InlineData("Foe", 2, 3, 4)]
    [InlineData("Walker", 2, 0, 2)]
    public void Charge_of_the_Mites_strikes_for_each_creature(string aim, int mine, int damage, int loyalty)
    {
        var game = Start(new Do(aim, says: "damage"));
        var (foe, walker) = (Foe(game, 2, 9), Put(game, Walker(), P1));
        for (var i = 0; i < mine + (aim == "Foe" ? 1 : 0); i++) Mine(game);
        Play(game, "Charge of the Mites", "{2}{W}");
        Assert.Equal((damage, loyalty, 0), (Damage(game, foe), Counters(game, walker, "loyalty"), Tokens(game).Count));
    }

    [Fact]
    public void Charge_of_the_Mites_makes_two_that_poison_and_cannot_block()
    {
        var game = Start(new Do(says: "create"));
        Foe(game);
        Play(game, "Charge of the Mites", "{2}{W}");
        var mites = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal(("1/1 Colorless Artifact Creature Mite Phyrexian", 2), (Looks(game, mites[0]), mites.Length));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, mites);
        Assert.Equal((18, 2), (Life(game, P1), game.P1().CountersOf("poison")));
        Next(game, P1);
        var foe = Foe(game, name: "Late");
        Declare(game, foe);
        Assert.Equal("", Blocked(game, [foe], (mites[0], foe)));
    }

    [Fact]
    public void Cursed_Courtier_is_small_while_cursed()
    {
        var game = Start();
        var it = Play(game, "Cursed Courtier", "{2}{W}");
        var role = Tokens(game).Single();
        Assert.Equal(("1/1", (ObjectId?)it, "Colorless Enchantment Aura Role"), (PT(game, it), role.AttachedTo, Looks(game, role.Id)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("2/2", PT(game, it));
        Fight(game, [it]);
        Assert.Equal("22:18", Lives(game));
        Dies(game, role.Id);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Blistering_Firecat_burns_out_at_the_end_step(string whose)
    {
        var game = Start();
        var it = CastIt(game, Hold(game, Named("Blistering Firecat")), "{1}{R}{R}{R}");
        var foe = Foe(game);
        Fight(game, [it], (foe, it));
        Assert.Equal((15, Zone.Graveyard), (Life(game, P1), In(game, it)));
        it = Put(game, "Blistering Firecat");
        Assert.Equal("7/1", PT(game, it));
        if (whose == "P1") Next(game, P1);
        Begin(game, Step.End, whose == "P0" ? P0 : P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Blistering_Firecat_waits_face_down()
    {
        var game = Start();
        var it = Hold(game, Named("Blistering Firecat"));
        As(game, it, "face down", "{3}");
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, "2/2", false), (In(game, it), PT(game, it), Has(game, it, "Haste")));
        Turn(game, P1);
        Turn(game, P0);
        TurnUp(game, it, "{R}{R}");
        Assert.Equal(("7/1", true), (PT(game, it), Has(game, it, "Trample")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Foe Sword", "Graveyard,Graveyard")]
    [InlineData("Foe", "Graveyard")]
    [InlineData("Walker", "Graveyard")]
    [InlineData("Sword", "Graveyard")]
    public void Molten_Rebuke_burns_or_breaks_or_both(string there, string zones)
    {
        var game = Start();
        var ids = there.Split(' ').Select(x => x switch { "Foe" => Foe(game, 5, 5), "Walker" => Put(game, Walker(), P1), _ => Put(game, Relic("Sword") with { Subtypes = ["Equipment"] }, P1) }).ToArray();
        var relic = Put(game, Relic(), P1);
        Play(game, "Molten Rebuke", "{4}{R}");
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, ids), In(game, relic)));
    }

    [Fact]
    public void Flaying_Tendrils_shrinks_all_and_exiles_who_dies_this_turn()
    {
        var game = Start();
        var (small, big, mine, pro) = (Foe(game), Foe(game, 5, 5, "Big"), Mine(game), Put(game, "Weatherseed Faeries"));
        var it = Play(game, "Flaying Tendrils", "{1}{B}{B}", settle: false);
        Assert.Empty(Now(game, it).Colors);
        Settle(game);
        Assert.Equal(("Exile,Battlefield,Exile,Exile", "3/3"), (Zones(game, small, big, mine, pro), PT(game, big)));
        var late = Foe(game, name: "Late");
        Assert.Equal("2/2", PT(game, late));
        Dies(game, late);
        Assert.Equal(Zone.Exile, In(game, late));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, big));
        Dies(game, big);
        Assert.Equal(Zone.Graveyard, In(game, big));
    }

    [Theory]
    [InlineData("haste", "4/4", 16)]
    [InlineData("counter", "5/5", 20)]
    public void Rampaging_Rendhorn_riots(string choice, string pt, int life)
    {
        var game = Start(new Do(says: choice, yes: choice == "counter"));
        var it = CastIt(game, Hold(game, Named("Rampaging Rendhorn")), "{4}{G}");
        Assert.Equal((pt, choice == "haste"), (PT(game, it), Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Callaphe_Beloved_of_the_Sea_is_as_strong_as_your_devotion()
    {
        var game = Start();
        var it = Play(game, "Callaphe, Beloved of the Sea", "{1}{U}{U}");
        Assert.Equal("2/3", PT(game, it));
        Put(game, Idol(cost: "{U}{U/B}"), P0);
        Mine(game);
        Foe(game, cost: "{U}");
        Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData("Doom Blade", "Callaphe, Beloved of the Sea", "P1", "{1}{B}", 1)]
    [InlineData("Doom Blade", "Mine", "P1", "{1}{B}", 1)]
    [InlineData("Doom Blade", "Foe", "P1", "{1}{B}", 0)]
    [InlineData("Doom Blade", "Mine", "P0", "{1}{B}", 0)]
    [InlineData("Disenchant", "Idol", "P1", "{1}{W}", 1)]
    [InlineData("Disenchant", "Relic", "P1", "{1}{W}", 0)]
    [InlineData("Seeds of Strength", "Mine", "P1", "{G}{W}", 1)]
    [InlineData("Dual Shot", "Mine|Callaphe, Beloved of the Sea", "P1", "{R}", 2)]
    public void Callaphe_Beloved_of_the_Sea_makes_their_aim_costly(string spell, string aim, string whose, string cost, int more)
    {
        var who = whose == "P0" ? P0 : P1;
        var game = Start(new Do(aim), new Do(aim));
        Put(game, "Callaphe, Beloved of the Sea");
        Mine(game, 2, 9);
        Foe(game);
        Put(game, Idol(), P0);
        Put(game, Relic(), P0);
        var card = Hold(game, Named(spell), who);
        Pool(game, $"{{9}}{cost}", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card), who);
        Assert.Equal((Zone.Stack, 9 - more), (In(game, card), game.State.Player(who).Pool.Total));
    }

    [Theory]
    [InlineData(true, true, 18)]
    [InlineData(false, true, 20)]
    [InlineData(true, false, 20)]
    public void Brazen_Cannonade_answers_for_attackers_that_die(bool attacks, bool mine, int life)
    {
        var game = Start();
        Play(game, "Brazen Cannonade", "{3}{R}");
        if (!mine) Next(game, P1);
        var (one, other) = mine ? (Mine(game), Mine(game, name: "Other")) : (Foe(game), Foe(game, name: "Other"));
        Declare(game, one);
        Dies(game, attacks ? one : other);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brazen_Cannonade_raids_a_card_until_the_end_of_your_next_combat(bool raided)
    {
        var game = Start();
        Put(game, "Brazen Cannonade");
        var top = Deck(game, "Trick:1:Instant Next:1:Instant")[0];
        if (raided) Fight(game, [Mine(game)]);
        Combat(game, Step.Main2, []);
        Assert.Equal(raided ? Zone.Exile : Zone.Library, In(game, top));
        if (!raided) return;
        Assert.NotNull(Way(game, top, "{1}"));
        Assert.Null(Way(game, top, ""));
        Turn(game, P1);
        Assert.NotNull(Way(game, top, "{1}"));
        Turn(game, P0);
        Assert.NotNull(Way(game, top, "{1}"));
        Combat(game, Step.BeginCombat, []);
        Assert.NotNull(Way(game, top, "{1}"));
        Combat(game, Step.EndCombat, []);
        Combat(game, Step.Main2, []);
        Assert.Null(Way(game, top, "{1}"));
        Assert.Equal("Next", Tops(game, 1));
    }

    [Theory]
    [InlineData("P0", "23:20")]
    [InlineData("P1", "20:23")]
    public void Aven_Shrine_gives_the_caster_life_for_each_namesake_buried(string whose, string lives)
    {
        var game = Start();
        Play(game, "Aven Shrine", "{1}{W}{W}");
        foreach (var of in new[] { P0, P0, P1 }) Bury(game, Trick(), of);
        Bury(game, Trick("Other"));
        Cast(game, Trick(), whose == "P0" ? P0 : P1);
        Assert.Equal(lives, Lives(game));
        Cast(game, Creature("Ox"), P0);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Dimir_Strandcatcher_surveils_when_the_opponent_is_attacked(bool walker, int looked)
    {
        var game = Start();
        var it = Play(game, "Dimir Strandcatcher", "{2}{U}{B}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
        var (a, b, aim) = (Mine(game, name: "A"), Mine(game, name: "B"), Put(game, Walker(), P1));
        if (walker) (Of(game).Against[a], Of(game).Against[b]) = (aim, aim);
        Declare(game, a, b);
        Assert.Equal(looked, game.Log.OfType<Scryed>().Where(x => x.Surveil).Sum(x => x.Top.Count + x.Bottom.Count));
        Assert.Equal(looked, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData(3, 0, "P0", 1)]
    [InlineData(3, 0, "P1", 1)]
    [InlineData(2, 1, "P0", 0)]
    public void Dimir_Strandcatcher_draws_after_three_cards_went_to_the_graveyard(int milled, int died, string whose, int drawn)
    {
        var game = Start();
        Put(game, "Dimir Strandcatcher");
        if (whose == "P1") Next(game, P1);
        for (var i = 0; i < died; i++) Dies(game, Mine(game));
        for (var i = 1; i < milled; i++) game.MoveToZone(game.P0().Library[0], Zone.Graveyard);
        game.Discard(P0, Hold(game, Trick()));
        Settle(game);
        Begin(game, Step.End, game.State.ActivePlayer);
        Assert.Equal(drawn, Hand(game));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Dimir_Strandcatcher_is_cast_with_either_color()
    {
        foreach (var mana in new[] { "{2}{U}{U}", "{2}{B}{B}" })
        {
            var game = Start();
            Assert.Equal(Zone.Battlefield, In(game, Play(game, "Dimir Strandcatcher", mana)));
        }
    }

    [Fact]
    public void Shelob_Child_of_Ungoliant_and_her_kin_are_deadly_and_warded()
    {
        var game = Start();
        var it = Play(game, "Shelob, Child of Ungoliant", "{4}{B}{G}");
        var (spider, bear, foe) = (Mine(game, 1, 1, "Spider", "Spider"), Mine(game), Foe(game, 1, 1, type: "Spider"));
        Assert.Equal("8/8", PT(game, it));
        Assert.Equal([true, true, false, false], new[] { it, spider, bear, foe }.Select(x => Has(game, x, "Deathtouch")));
        foreach (var (name, id, mana, left) in new[] { ("Shelob, Child of Ungoliant", it, "{R}{1}", 2), ("Spider", spider, "{R}{1}", 2), ("Spider", spider, "{R}{2}", 0) })
        {
            Wants(game, new Do(name), P1);
            TheirsFor(game, "Shock", mana);
            Assert.Equal((left == 0 ? 2 : 0, left == 0), (id == spider && In(game, id) == Zone.Graveyard ? 2 : Damage(game, id), In(game, id) == Zone.Graveyard));
        }
    }

    /// <summary>Their spell with just this mana to pay for it and for ward.</summary>
    static void TheirsFor(Game game, string spell, string mana)
    {
        var card = Hold(game, Named(spell), P1);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
        Settle(game);
    }

    [Theory]
    [InlineData("Shelob", 1)]
    [InlineData("Spider", 1)]
    [InlineData("Bear", 0)]
    [InlineData("Theirs", 0)]
    public void Shelob_Child_of_Ungoliant_wraps_up_what_her_spiders_bit(string biter, int food)
    {
        var game = Start();
        var it = Put(game, "Shelob, Child of Ungoliant");
        var source = biter switch { "Shelob" => it, "Spider" => Mine(game, type: "Spider"), "Bear" => Mine(game), _ => Foe(game, type: "Spider") };
        var prey = Put(game, "Coiling Oracle", P1);
        Settle(game);
        var hand = Hand(game) + On(game, "Forest");
        Hit(game, source, prey, 1);
        Assert.Equal((Zone.Graveyard, food), (In(game, prey), Tokens(game).Count));
        if (food == 0) return;
        var token = Tokens(game).Single();
        Assert.Equal(("Blue Green Artifact Food", "Coiling Oracle", hand + 1), (Looks(game, token.Id), token.Card.Name, Hand(game) + On(game, "Forest")));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand)) Tap(game, land.Id);
        Pay(game, token.Id, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Fact]
    public void Shelob_Child_of_Ungoliant_forgets_by_the_next_turn()
    {
        var game = Start();
        var it = Put(game, "Shelob, Child of Ungoliant");
        var (foe, mine) = (Foe(game, 2, 9), Mine(game));
        game.DealDamage(Mine(game, 1, 1, "Spider", "Spider"), TargetRef.Of(mine), 1, false);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "Mine"), (In(game, mine), Tokens(game).Single().Card.Name));
        Next(game, P1);
        Dies(game, foe);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Reckless_Bushwhacker_surges_with_the_rest()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Hold(game, Named("Reckless Bushwhacker"));
        Assert.Null(Way(game, it, "{1}{R}"));
        Cast(game, Trick());
        As(game, it, "with surge", "{1}{R}");
        Assert.Equal(("2/1 3/2 2/2", true, true, false), (PTs(game, it, mine, foe), Has(game, it, "Haste"), Has(game, mine, "Haste"), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Reckless_Bushwhacker_at_full_price_runs_alone()
    {
        var game = Start();
        var mine = Mine(game);
        Cast(game, Trick());
        var it = CastIt(game, Hold(game, Named("Reckless Bushwhacker")), "{2}{R}", how: null);
        Assert.Equal(("2/2", false, true), (PT(game, mine), Has(game, mine, "Haste"), Has(game, it, "Haste")));
    }

    [Fact]
    public void Living_Wall_stands_up_again()
    {
        var game = Start();
        var it = Play(game, "Living Wall", "{4}");
        Assert.Equal(("0/6", ""), (PT(game, it), Declare(game, it)));
        Pay(game, it, "{1}");
        game.DestroyTogether([it]);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.DestroyTogether([it]);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Accelerated_Evolution_saves_your_creature_from_their_spell()
    {
        var game = Start(new Do("Mine"));
        var (mine, _) = (Mine(game), Foe(game));
        Next(game, P1);
        var murder = Theirs(game, "Murder", "Mine", settle: false);
        var it = Play(game, "Accelerated Evolution", "{2}{G}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, "4/4", true, "Mine"), (In(game, mine), In(game, murder), PT(game, mine), Has(game, mine, "Hexproof"), Offer(game)));
        Assert.Equal((ObjectId?)mine, game.State.Object(it).AttachedTo);
        Next(game, P0);
        Assert.Equal(("4/4", false), (PT(game, mine), Has(game, mine, "Hexproof")));
    }

    static bool Suspected(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Suspected") == true && x.ActiveIn(game.State));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Frantic_Scapegoat_passes_the_blame(bool yes, bool still)
    {
        var game = Start(new Do(yes: yes));
        var it = CastIt(game, Hold(game, Named("Frantic Scapegoat")), "{R}");
        Assert.Equal((true, true, true), (Suspected(game, it), Has(game, it, "Menace"), Has(game, it, "Haste")));
        var foe = Foe(game);
        Settle(game);
        Assert.Equal((true, false), (Suspected(game, it), Suspected(game, foe)));
        Cast(game, "Raise the Alarm");
        Assert.Equal((still, yes ? 1 : 0), (Suspected(game, it), Tokens(game).Count(x => Suspected(game, x.Id) && Has(game, x.Id, "Menace"))));
        var late = Mine(game);
        Settle(game);
        Assert.Equal((still, false), (Suspected(game, it), Suspected(game, late)));
        Next(game, P1);
        Declare(game, foe);
        Assert.Equal(still ? "" : "Frantic Scapegoat", Blocked(game, [foe], (it, foe)));
    }

    [Theory]
    [InlineData("Snow-Covered Island", "Foe", true)]
    [InlineData("Island", "Foe", false)]
    [InlineData("Snow-Covered Island", "Relic", true)]
    public void Berg_Strider_freezes_with_snow_mana(string land, string aim, bool frozen)
    {
        var game = Start(new Do(aim));
        var (foe, relic) = (Foe(game), Put(game, Relic(), P1));
        Mine(game);
        Lands(game, 5, land, tapped: false);
        var it = CastIt(game, Hold(game, Named("Berg Strider")), "");
        var hit = aim == "Foe" ? foe : relic;
        Assert.Equal((true, "4/4", "Foe,Relic"), (Tapped(game, hit), PT(game, it), Offer(game)));
        Turn(game, P1);
        Assert.Equal(frozen, Tapped(game, hit));
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(Tapped(game, hit));
    }
}
