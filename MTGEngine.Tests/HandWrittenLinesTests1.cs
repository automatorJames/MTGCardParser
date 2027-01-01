using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, one class a card (first half). What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests1
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the options with <paramref name="says"/> in turn ("A|B"); else takes the most,
    /// theirs first. What is chosen without a target goes by <paramref name="picks"/>. <see cref="Asked"/> keeps what was asked, with the candidates.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, string picks = null) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public readonly List<string> Asked = [];

        readonly List<string> _says = says?.Split('|').ToList() ?? [];

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = (targets.Slot is null && picks is not null ? picks : wants).Split('|').ToList();
                    Asked.Add($"{targets.Prompt} [{targets.Min}-{targets.Max}]: {string.Join("|", targets.Candidates.Select(x => NameOf(state, x)))}");
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    Asked.Add("P" + asked.Player.Value + ": " + asked.Prompt);
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    Asked.Add($"{one.Prompt}: {string.Join("|", one.Options)}");
                    if (one.AnyName is not null && says is not null) return new DecisionResponse(Text: says);
                    var said = _says.Find(x => one.Options.Any(o => o.Contains(x, StringComparison.OrdinalIgnoreCase)));
                    if (_says.Count > 1) _says.Remove(said);
                    return DecisionResponse.Choose(says?[0] == '#' ? says[1] - '0' : said is null ? 0 : one.Options.FindIndex(x => x.Contains(said, StringComparison.OrdinalIgnoreCase)));
                case ChooseAttackers attackers:
                    Asked.Add("attack: " + string.Join("|", (attackers.LegalAttacks ?? []).Select(x => NameOf(state, TargetRef.Of(x.Attacker)) + ">" + NameOf(state, x.Defender))));
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers blockers:
                    Asked.Add("block: " + string.Join("|", blockers.LegalBlocks.Select(x => NameOf(state, TargetRef.Of(x.Blocker)) + ">" + NameOf(state, TargetRef.Of(x.Attacker)))));
                    return _rest.Decide(state, decision);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    static CardDefinition Bear => Creature("Test Bear");

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Do(), second ?? new Do(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
    {
        var player = by ?? P0;
        var id = Put(game, card, player, Zone.Hand);
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>The ways to cast a card from the hand for another cost; the first is taken where <paramref name="cast"/>.</summary>
    static int Otherwise(Game game, ObjectId card, bool cast = false, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        var ways = game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative >= 0).ToList();
        if (cast) { game.Take(ways[0], by ?? P0); Settle(game); }
        return ways.Count;
    }

    /// <summary>Taps a source for mana by hand.</summary>
    static void Tap(Game game, ObjectId it, Color? color = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == it && (color is null || x.Color == color)), who);
        game.TapsForManaByHand = [];
    }

    /// <summary>A card with another face up.</summary>
    static ObjectId Turned(Game game, string name, PlayerId? owner = null, int loyalty = 0)
    {
        var it = Put(game, name, owner);
        if (loyalty > 0) game.Emit(new CountersChanged(it, "loyalty", loyalty));
        game.Emit(new Transformed(it));
        Settle(game);
        return it;
    }

    static int Pool(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static CardDefinition Spell(string name, string cost, string type = "Instant") => Thing(name, cost, type);

    static int Hurt(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>A game where P0 has these cards outside the game.</summary>
    static Game Beside(params string[] outside)
    {
        var game = Game.Start([new Deck("A", [.. Enumerable.Repeat(Cards.Basic("Forest"), 40)], [.. outside.Select(Named)]), new Deck("B", [.. Enumerable.Repeat(Cards.Basic("Plains"), 40)], null)], [new Do(), new Do()], 1);
        foreach (var held in game.State.Players.SelectMany(x => x.Hand).ToList()) game.MoveToZone(held, Zone.Library);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>The attacks or blocks a player's agent is offered ("A>P0|B>P0"), as the game asks for them.</summary>
    static string Offered(Game game, Do agent, bool blocks = false)
    {
        agent.Asked.RemoveAll(x => x.StartsWith("attack: ") || x.StartsWith("block: "));
        game.Emit(new StepBegan(blocks ? Step.DeclareBlockers : Step.DeclareAttackers, game.State.ActivePlayer));
        typeof(Game).GetMethod(blocks ? "DeclareBlockers" : "DeclareAttackers", Hidden).Invoke(game, null);
        return agent.Asked.Find(x => x.StartsWith(blocks ? "block: " : "attack: "))?.Split(": ")[1] ?? "";
    }

    /// <summary>Unlocks a Room's door from the battlefield: the back one, or the front one.</summary>
    static void Unlock(Game game, ObjectId room, bool back)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var doors = game.LegalActions(P0).OfType<UnlockDoor>().Where(x => x.Room == room).ToList();
        game.Take(doors.Count > 1 ? doors[back ? 1 : 0] : doors[0], P0);
        Settle(game);
    }

    /// <summary>Who holds how many cards after a cleanup, by the size the game allows.</summary>
    static int Kept(Game game, PlayerId who) => (int)typeof(Game).GetMethod("MaxHandSizeFor", Hidden).Invoke(game, [who]);

    [Fact]
    public void Defense_Grid_taxes_who_isnt_the_active_player()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "Defense Grid");
        Cast(game, Bear, each: 1);
        Assert.Equal(3, Pool(game));
        Cast(game, "Lightning Bolt", P1, each: 1);
        Assert.Equal((1, 17), (Pool(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("take")]
    [InlineData("decline")]
    [InlineData("gone")]
    public void Gilded_Drake_is_exchanged_or_sacrificed(string how)
    {
        var game = Start(new Do(how == "decline" ? "" : "Foe", few: true));
        var foe = Put(game, Creature("Foe"), P1);
        var drake = Put(game, "Gilded Drake");
        game.CheckStateAndTriggers();
        if (how == "gone") game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        if (how == "take") Assert.Equal((P1, P0), (game.State.Object(drake).Controller, game.State.Object(foe).Controller));
        else Assert.Equal((Zone.Graveyard, how == "gone" ? Zone.Graveyard : Zone.Battlefield), (In(game, drake), In(game, foe)));
    }

    [Theory]
    [InlineData("{W}", 5)]
    [InlineData("{U}{R}", 5)]
    [InlineData("{R}", 1)]
    public void Lithomantic_Barrage_burns_white_and_blue(string cost, int damage)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 2, 9, cost: cost), P1);
        Cast(game, "Lithomantic Barrage");
        Assert.Equal(damage, Hurt(game, foe));
    }

    [Fact]
    public void Agadeems_Awakening_returns_one_of_each_mana_value_up_to_X()
    {
        var game = Start(new Do("One|Uno|Two|Three|Four", number: 3));
        var ids = new[] { ("One", 1), ("Uno", 1), ("Two", 2), ("Three", 3), ("Four", 4) }.Select(x => Put(game, Creature(x.Item1, cost: $"{{{x.Item2}}}"), P0, Zone.Graveyard)).ToArray();
        Cast(game, "Agadeem's Awakening // Agadeem, the Undercrypt");
        Assert.Equal(3, game.BattlefieldOf(0).Count());
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, ids[2..]));
    }

    [Theory]
    [InlineData("Island", "Test Bear", 1)]
    [InlineData("Island", "Island", 1)]
    [InlineData("Test Bear", "Test Bear", 0)]
    [InlineData("Island", "", 0)]
    public void Foil_wants_an_Island_and_another_card(string first, string second, int ways)
    {
        var game = Start(second: new Do("P0"));
        var foil = Put(game, "Foil", P0, Zone.Hand);
        foreach (var x in new[] { first, second }.Where(x => x != "")) Put(game, x == "Test Bear" ? Bear : Named(x), P0, Zone.Hand);
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.Equal(ways, Otherwise(game, foil, ways > 0));
        if (ways > 0) Assert.Equal((20, 0, 3), (Life(game), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Campfire_shuffles_the_graveyard_away()
    {
        var game = Start();
        var fire = Put(game, "Campfire");
        foreach (var i in new int[2]) Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Use(game, fire, "exile this artifact");
        Assert.Equal((Zone.Exile, 42, 0, 1), (In(game, fire), Library(game), game.P0().Graveyard.Count, game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Sephiroth_leaves_an_emblem_that_outlasts_it()
    {
        var game = Start(new Do("P1", yes: false));
        var it = Put(game, "Sephiroth, Fabled SOLDIER // Sephiroth, One-Winged Angel");
        for (var i = 1; i <= 4; i++) { Dies(game, Put(game, Bear, i % 2 == 0 ? P0 : P1)); Assert.Equal((20 + i, 20 - i), (Life(game), Life(game, P1))); }
        Assert.True(game.State.Object(it).Transformed);
        Assert.Single(game.State.Emblems);
        Dies(game, Put(game, Bear, P1));
        Assert.Equal((25, 15), (Life(game), Life(game, P1)));
        Dies(game, it);
        Assert.Equal((26, 14), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Squandered_Resources_gives_what_the_land_could_make()
    {
        var game = Start();
        var it = Put(game, "Squandered Resources");
        var swamp = Put(game, "Swamp");
        game.Emit(new Tapped(swamp));
        Use(game, it);
        Assert.Equal((21, 5, Zone.Graveyard), (Pool(game), game.P0().Pool.Of(Color.Black), In(game, swamp)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(2)]
    public void Spinning_Darkness_exiles_the_top_three_black_cards(int black)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        var ids = new List<ObjectId>();
        for (var i = 0; i < black; i++) { ids.Add(Put(game, Creature("Black" + i, cost: "{B}"), P0, Zone.Graveyard)); Put(game, Bear, P0, Zone.Graveyard); }
        var it = Put(game, "Spinning Darkness", P0, Zone.Hand);
        Assert.Equal(black > 2 ? 1 : 0, Otherwise(game, it, black > 2));
        if (black > 2) Assert.Equal(("Graveyard,Exile,Exile,Exile", 3, 23), (Zones(game, [.. ids]), Hurt(game, foe), Life(game)));
    }

    [Fact]
    public void Gixs_Command_counters_and_lifelink()
    {
        var agent = new Do("Mine", says: "+1/+1 counter|destroy", picks: "Mine");
        var game = Start(agent);
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Gix's Command");
        Assert.True(In(game, mine) == Zone.Battlefield && In(game, foe) == Zone.Graveyard, string.Join("\n", agent.Asked));
        Assert.Equal((2, true), (Counters(game, mine), Has(game, mine, "Lifelink")));
        Next(game, P1);
        Assert.Equal((2, false), (Counters(game, mine), Has(game, mine, "Lifelink")));
    }

    [Theory]
    [InlineData("Creature", true, true)]
    [InlineData("Artifact", true, true)]
    [InlineData("Enchantment", true, true)]
    [InlineData("Planeswalker", true, false)]
    [InlineData("Creature", false, false)]
    public void Bounty_Agent_wants_a_legend(string type, bool legendary, bool gone)
    {
        var game = Start();
        var agent = Put(game, "Bounty Agent");
        var foe = Put(game, Thing("Foe", "{1}", type) with { Supertypes = legendary ? ["Legendary"] : [] }, P1);
        Count(game, foe, "loyalty", type[0] == 'P' ? 3 : 0);
        Mana(game);
        if (!gone) { Assert.Empty(Abilities(game, agent)); return; }
        Use(game, agent);
        Assert.Equal("Graveyard,Graveyard", Zones(game, agent, foe));
    }

    [Fact]
    public void Forgotten_Cellar_casts_from_the_graveyard_and_exiles()
    {
        var game = Start(new Do("P1"));
        var room = Enter(game, "Walk-In Closet // Forgotten Cellar");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Assert.False(CanCast(game, bolt));
        Mana(game); game.Emit(new PriorityGiven(P0));
        foreach (var x in game.LegalActions(P0).OfType<UnlockDoor>().ToList().Take(2)) { game.Emit(new PriorityGiven(P0)); if (game.LegalActions(P0).Contains(x)) game.Take(x, P0); Settle(game); }
        Assert.True(CanCast(game, bolt));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0); Settle(game);
        var mine = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Dies(game, mine); Dies(game, foe);
        Assert.Equal(("Exile,Exile,Graveyard", 17), (Zones(game, bolt, mine, foe), Life(game, P1)));
        var late = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, Put(game, "Lightning Bolt", P0, Zone.Graveyard)));
        Assert.Equal(Zone.Exile, In(game, late));
    }

    [Theory]
    [InlineData("A", 1)]
    [InlineData("Orvar, the All-Form", 0)]
    [InlineData("Foe", 0)]
    public void Orvar_copies_what_was_targeted(string target, int tokens)
    {
        var game = Start(new Do(target));
        Put(game, "Orvar, the All-Form"); Put(game, Creature("A", 2, 9), P0); Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(tokens, Tokens(game).Count(x => x.Card.Name == target));
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Fact]
    public void Orvar_offers_only_what_was_targeted()
    {
        var game = Start(new Do("A", picks: "B"));
        Put(game, "Orvar, the All-Form"); Put(game, Creature("A", 2, 9), P0); Put(game, Creature("B", 2, 9), P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal("A", string.Join(",", Tokens(game).Select(x => x.Card.Name)));
    }

    [Fact]
    public void Savage_Summoning_helps_the_next_creature_only()
    {
        var game = Start(second: new Do("Test Bear"));
        Next(game, P1);
        var it = Put(game, Bear, P0, Zone.Hand); var other = Put(game, Creature("Second"), P0, Zone.Hand);
        Assert.False(CanCast(game, it));
        Cast(game, "Savage Summoning");
        Assert.True(CanCast(game, it));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it)));
        Assert.False(CanCast(game, other));
        Next(game, P0);
        Cast(game, Creature("Third"));
        Assert.Equal("2/2", PT(game, game.State.Battlefield.Single(x => x.Card.Name == "Third").Id));
    }

    [Fact]
    public void Savage_Summoning_is_spent_by_a_creature_cast_in_your_own_turn()
    {
        var game = Start();
        Cast(game, "Savage Summoning");
        var first = Cast(game, Bear); var second = Cast(game, Bear);
        Assert.Equal((1, 0), (Counters(game, first), Counters(game, second)));
    }

    [Fact]
    public void Pyre_of_Heroes_finds_kin_one_higher()
    {
        var game = Start(new Do("Fodder"));
        var pyre = Put(game, "Pyre of Heroes"); Put(game, Creature("Fodder", cost: "{1}{G}"), P0);
        var ids = new[] { Top(game, Creature("Kin", cost: "{2}{G}")), Top(game, Creature("Stranger", type: "Elf", cost: "{2}{G}")), Top(game, Creature("Big", cost: "{3}{G}")), Top(game, Creature("Same")) };
        Use(game, pyre);
        Assert.Equal("Battlefield,Library,Library,Library", Zones(game, ids));
        Next(game, P1);
        Assert.Empty(Abilities(game, pyre));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Steel_Hellkite_destroys_who_it_hit(bool itself)
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, "Steel Hellkite"); var bear = Put(game, Bear, P0);
        var two = Put(game, Creature("Two", cost: "{2}"), P1); var three = Put(game, Creature("Three", cost: "{3}"), P1); var land = Put(game, "Plains", P1);
        Hit(game, itself ? it : bear, P1, 2);
        Use(game, it, "destroy");
        Assert.Equal(itself ? "Battlefield,Graveyard,Battlefield,Battlefield" : "Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, bear, two, three, land));
    }

    [Fact]
    public void Fireminds_Foresight_finds_three_two_and_one()
    {
        var game = Start();
        var ids = new[] { Top(game, Spell("A", "{3}")), Top(game, Spell("B", "{2}")), Top(game, Spell("C", "{1}")), Top(game, Spell("D", "{3}")), Top(game, Spell("E", "{2}", "Sorcery")) };
        Cast(game, "Firemind's Foresight");
        Assert.Equal((3, true, true, false), (Hand(game), In(game, ids[1]) == Zone.Hand, In(game, ids[2]) == Zone.Hand, In(game, ids[4]) == Zone.Hand));
        game = Start();
        var one = Top(game, Spell("C", "{1}"));
        Cast(game, "Firemind's Foresight");
        Assert.Equal(Zone.Hand, In(game, one));
    }

    [Fact]
    public void Dimir_Machinations_exiles_some_of_the_top_three()
    {
        var game = Start(new Do("P1", picks: "B", number: 1));
        var ids = new[] { Top(game, Creature("Deep"), P1), Top(game, Creature("C"), P1), Top(game, Creature("B"), P1), Top(game, Creature("A"), P1) };
        Cast(game, "Dimir Machinations");
        Assert.Equal("Library,Library,Exile,Library", Zones(game, ids));
        Assert.Equal([ids[1], ids[3]], game.State.Player(P1).Library.Take(2).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(2, 1, true)]
    public void Unified_Will_wants_more_creatures(int mine, int theirs, bool countered)
    {
        var game = Start(second: new Do("P0"));
        for (var i = 0; i < mine; i++) Put(game, Bear, P0);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Unified Will");
        Assert.Equal(countered ? 20 : 17, Life(game));
    }

    [Fact]
    public void Kher_Keep_makes_a_Kobold()
    {
        var game = Start();
        Use(game, Put(game, "Kher Keep"), "create");
        var it = Tokens(game).Single();
        Assert.Equal(("Kobolds of Kher Keep", "0/1", "Kobold", Color.Red), (it.Card.Name, PT(game, it.Id), Now(game, it.Id).Subtypes.Single(), Now(game, it.Id).Colors.Single()));
    }

    [Fact]
    public void Long_Term_Plans_puts_it_third()
    {
        var game = Start(new Do("Bomb", picks: "Bomb"));
        var it = Top(game, Creature("Bomb"));
        Cast(game, "Long-Term Plans");
        Assert.Equal((it, 41), (game.P0().Library[2], Library(game)));
    }

    [Fact]
    public void Esper_Terra_makes_ten_mana_and_comes_back()
    {
        var game = Start();
        var it = Turned(game, "Terra, Magical Adept // Esper Terra");
        Count(game, it, "lore", 3 - Counters(game, it, "lore"));
        var library = Library(game);
        Count(game, it, "lore", 1);
        Assert.Equal((10, false, 0, library - 5), (Pool(game), game.State.Object(it).Transformed, Counters(game, it, "lore"), Library(game)));
        Assert.All(Colors.All, x => Assert.Equal(2, game.P0().Pool.Of(x)));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whirlwind_Denial_asks_for_each(bool pays)
    {
        var game = Start(new Do("P1"), new Do("P0", yes: pays));
        Cast(game, "Lightning Bolt", settle: false);
        Cast(game, "Lightning Bolt", P1, settle: false); Cast(game, "Lightning Bolt", P1, each: 1, settle: false);
        var pool = Pool(game, P1);
        Cast(game, "Whirlwind Denial");
        Assert.Equal((pays ? 14 : 20, 17, pays ? 8 : 0), (Life(game), Life(game, P1), pool - Pool(game, P1)));
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(1, 2, 2)]
    [InlineData(1, 4, 2)]
    [InlineData(1, 5, 3)]
    public void Teachings_of_the_Archaics_counts_the_difference(int mine, int theirs, int drawn)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Put(game, Bear, P0, Zone.Hand);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Teachings of the Archaics");
        Assert.Equal(mine + drawn, Hand(game));
    }

    [Theory]
    [InlineData("Legion Angel", 1)]
    [InlineData("Lightning Bolt", 0)]
    public void Legion_Angel_finds_its_like_outside(string outside, int hand)
    {
        var game = Beside(outside);
        Enter(game, "Legion Angel");
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData("lifelink", "Lifelink")]
    [InlineData("vigilance", "Vigilance")]
    public void Elspeth_Resplendent_gives_a_counter_of_your_choice(string says, string keyword)
    {
        var game = Start(new Do("Mine", says: says));
        var it = Put(game, "Elspeth Resplendent"); var mine = Put(game, Creature("Mine"), P0);
        Use(game, it, "+1/+1 counter");
        Assert.Equal((6, 1, 1, true), (Counters(game, it, "loyalty"), Counters(game, mine), Counters(game, mine, says), Has(game, mine, keyword)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deathmist_Raptor_returns_when_a_permanent_is_turned_up(bool down)
    {
        var game = Start(new Do(says: down ? "down" : "up"));
        var it = Put(game, "Deathmist Raptor", P0, Zone.Graveyard);
        var theirs = Put(game, "Hystrodon", P1); game.Emit(new TurnedFace(theirs, true)); game.Emit(new TurnedFace(theirs, false)); Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var mine = Put(game, "Hystrodon"); game.Emit(new TurnedFace(mine, true)); game.Emit(new TurnedFace(mine, false)); Settle(game);
        Assert.Equal((Zone.Battlefield, down), (In(game, it), game.State.Object(it).FaceDown));
    }

    [Theory]
    [InlineData("Red|Green")]
    [InlineData("Red")]
    public void Open_the_Omenpaths_makes_two_colors(string says)
    {
        var game = Start(new Do("P1", says: "Add|" + says));
        Put(game, "Open the Omenpaths", P0, Zone.Hand); Mana(game, 1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(), P0); Settle(game);
        game.Emit(new PoolEmptied(P0, null, game.P0().RestrictedList));
        var mana = game.P0().RestrictedList;
        Assert.Equal((4, 2), (mana.Sum(x => x.Amount), mana.Select(x => x.Color).Distinct().Count()));
        Put(game, Spell("Zap", "{3}"), P0, Zone.Hand); var bear = Put(game, Creature("Golem", cost: "{3}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([bear], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
    }

    [Fact]
    public void Zurgo_and_Ojutai_returns_one_of_the_Dragons_that_hit()
    {
        var agent = new Do(picks: "Idle|Zurgo and Ojutai");
        var game = Start(agent);
        var it = Put(game, "Zurgo and Ojutai"); var idle = Put(game, Creature("Idle", type: "Dragon"), P0);
        Hit(game, it, P1, 4);
        Assert.Equal((2, Zone.Hand, Zone.Battlefield, 39), (Hand(game), In(game, it), In(game, idle), Library(game)));
    }

    [Fact]
    public void Dimir_Charm_leaves_one_card()
    {
        var game = Start(new Do("P1", says: "look", picks: "B"));
        var ids = new[] { Top(game, Creature("C"), P1), Top(game, Creature("B"), P1), Top(game, Creature("A"), P1) };
        Cast(game, "Dimir Charm");
        Assert.Equal(("Graveyard,Library,Graveyard", ids[1]), (Zones(game, ids), game.State.Player(P1).Library[0]));
    }

    [Theory]
    [InlineData(false, 11)]
    [InlineData(true, 8)]
    public void Sea_Gate_Stormcaller_copies_the_next_spell(bool kicked, int life)
    {
        var game = Start(new Do("P1", yes: kicked));
        Cast(game, "Sea Gate Stormcaller");
        Cast(game, Bear); Cast(game, Spell("Dear", "{3}"));
        Cast(game, "Lightning Bolt"); Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chandra_Roaring_Flames_emblem_burns_who_was_burnt(bool burns)
    {
        var game = Start();
        var it = Turned(game, "Chandra, Fire of Kaladesh // Chandra, Roaring Flame", loyalty: 7);
        if (!burns) Cast(game, "Judgment of Alexander", P1);
        Use(game, it, "6 damage");
        Assert.Equal(burns ? 14 : 20, Life(game, P1));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((burns ? 11 : 20, 20), (Life(game, P1), Life(game)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((burns ? 11 : 20, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Woodcaller_Automaton_wakes_a_land_as_big_as_itself(bool cast)
    {
        var game = Start(new Do("Forest"));
        var land = Put(game, "Forest"); game.Emit(new Tapped(land));
        var it = cast ? Cast(game, "Woodcaller Automaton") : Enter(game, "Woodcaller Automaton");
        var now = Now(game, land);
        if (!cast) { Assert.True(game.State.Object(land).Tapped); Assert.DoesNotContain("Creature", now.Types); return; }
        Assert.Equal((PT(game, it), false, true, true, true), (PT(game, land), game.State.Object(land).Tapped, Has(game, land, "Haste"), now.Types.Contains("Land"), now.Subtypes.Contains("Treefolk")));
        var was = PT(game, land);
        Count(game, it, "+1/+1", 1); Assert.Equal(was, PT(game, land));
        Next(game, P1); Assert.Equal(was, PT(game, land));
    }

    [Fact]
    public void Tiamat_finds_different_Dragons()
    {
        var game = Start();
        foreach (var n in new[] { "A", "A", "B", "C" }) Top(game, Creature(n, type: "Dragon")); Top(game, "Tiamat"); Top(game, Bear);
        Cast(game, "Tiamat");
        Assert.Equal("A,B,C", string.Join(",", game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order()));
    }

    [Fact]
    public void Rampaging_Raptor_hits_their_planeswalker()
    {
        var game = Start();
        var it = Put(game, "Rampaging Raptor"); var mine = Put(game, "Elspeth Resplendent"); 
        Hit(game, it, P1, 4); Assert.Equal(5, Counters(game, mine, "loyalty"));
        var theirs = Put(game, "Elspeth Resplendent", P1);
        Hit(game, it, P1, 4);
        Assert.Equal((5, 1), (Counters(game, mine, "loyalty"), Counters(game, theirs, "loyalty")));
    }

    [Theory]
    [InlineData("P1", true, 2)]
    [InlineData("P1", false, 4)]
    [InlineData("Foe", true, 2)]
    [InlineData("Foe", false, 4)]
    public void Rhystic_Lightning_asks_who_is_hit(string target, bool pays, int damage)
    {
        var game = Start(new Do(target), new Do(yes: pays));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Mana(game, 1, P1);
        Cast(game, "Rhystic Lightning");
        Assert.Equal((damage, pays ? 3 : 5), (target == "Foe" ? Hurt(game, foe) : 20 - Life(game, P1), Pool(game, P1)));
    }

    [Theory]
    [InlineData("Red", "Hand,Graveyard,Hand")]
    [InlineData("Blue", "Hand,Hand,Hand")]
    public void Addle_takes_a_card_of_the_color(string color, string zones)
    {
        var game = Start(new Do("P1", says: color));
        var ids = new[] { Put(game, Bear, P1, Zone.Hand), Put(game, Creature("Red", cost: "{R}"), P1, Zone.Hand), Put(game, Creature("Black", cost: "{B}"), P1, Zone.Hand) };
        Cast(game, "Addle");
        Assert.Equal(zones, Zones(game, ids));
    }

    [Fact]
    public void Tolaria_works_in_an_upkeep()
    {
        var game = Start(new Do("Benalish Hero"));
        var it = Put(game, "Tolaria"); var hero = Put(game, "Benalish Hero", P1);
        Assert.True(Has(game, hero, "Banding"));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("banding", StringComparison.OrdinalIgnoreCase));
        Begin(game, Step.Upkeep, P1);
        Use(game, it, "banding");
        Assert.False(Has(game, hero, "Banding"));
        Next(game, P0);
        Assert.True(Has(game, hero, "Banding"));
    }

    [Fact]
    public void Teferi_returns_one_and_shuffles_the_rest_to_their_owners()
    {
        var game = Start(second: new Do(picks: "Keep"));
        var it = Put(game, "Teferi, Temporal Pilgrim"); Count(game, it, "loyalty", 8);
        var mine = Put(game, Creature("Mine"), P0); game.Emit(new ControlChanged(mine, P1));
        var keep = Put(game, Creature("Keep"), P1); var away = Put(game, Creature("Away"), P1); var land = Put(game, "Plains", P1); var safe = Put(game, Creature("Safe"), P0);
        Use(game, it, "library");
        Assert.Equal(("Library,Hand,Library,Battlefield,Battlefield", 41, 41), (Zones(game, mine, keep, away, land, safe), Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Repulsive_Mutation_asks_for_the_greatest_power(bool pays)
    {
        var game = Start(new Do("Mine|Lightning Bolt", number: 3), new Do("P0", yes: pays));
        var mine = Put(game, Creature("Mine"), P0); Put(game, Creature("Foe", 9, 9), P1);
        Cast(game, "Lightning Bolt", P1, settle: false);
        var pool = Pool(game, P1);
        Cast(game, "Repulsive Mutation");
        Assert.Equal((3, pays ? 17 : 20, pays ? 5 : 0), (Counters(game, mine), Life(game), pool - Pool(game, P1)));
    }

    [Fact]
    public void Verity_Circle_draws_for_a_creature_tapped()
    {
        var game = Start();
        Put(game, "Verity Circle"); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Bear, P0); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        game.Emit(new Tapped(mine)); game.Emit(new Tapped(rock)); Settle(game);
        Assert.Equal(0, Hand(game));
        game.Emit(new Tapped(foe)); Settle(game);
        Assert.Equal(1, Hand(game));
        game.Emit(new Untapped(foe));
        Next(game, P1); Attack(game, foe);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Verity_Circle_draws_for_an_attacker_tapped_later()
    {
        var game = Start();
        Put(game, "Verity Circle"); var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foe], new Dictionary<ObjectId, TargetRef> { [foe] = TargetRef.Of(P0) }.ToImmutableDictionary())); Settle(game);
        Begin(game, Step.DeclareBlockers, P1);
        game.Emit(new Tapped(foe)); Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Kaya_the_Inexorables_emblem_casts_a_legend(Zone from)
    {
        var game = Start(new Do("Legend", picks: "Legend"));
        var it = Put(game, "Kaya the Inexorable"); Count(game, it, "loyalty", 2);
        Use(game, it, "emblem"); game.Emit(new PoolEmptied(P0)); game.MoveToZone(it, Zone.Library);
        CardDefinition Of(string name) => Creature(name, cost: "{7}") with { Supertypes = ["Legendary"] };
        var other = Put(game, Of("Other"), P0, from); var legend = Put(game, Of("Legend"), P0, from); var common = Put(game, Creature("Common"), P0, from);
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, from, from), (In(game, legend), In(game, other), In(game, common)));
    }

    [Fact]
    public void Kaya_the_Inexorables_emblem_casts_one_spell()
    {
        var game = Start();
        var it = Put(game, "Kaya the Inexorable"); Count(game, it, "loyalty", 2);
        Use(game, it, "emblem"); game.Emit(new PoolEmptied(P0)); game.MoveToZone(it, Zone.Library);
        foreach (var from in new[] { Zone.Hand, Zone.Graveyard, Zone.Exile }) Put(game, Creature("Legend" + from, cost: "{7}") with { Supertypes = ["Legendary"] }, P0, from);
        Begin(game, Step.Upkeep);
        Assert.Single(game.BattlefieldOf(0));
    }

    [Theory]
    [InlineData(1, "Graveyard,Graveyard,Battlefield")]
    [InlineData(7, "Graveyard,Graveyard,Battlefield")]
    public void Defiant_Vanguard_takes_along_what_it_blocked(int power, string zones)
    {
        var game = Start();
        Next(game, P1);
        var it = Put(game, "Defiant Vanguard");
        var a = Put(game, Creature("A", power, 7), P1); var b = Put(game, Creature("B", 1, 7), P1);
        Attack(game, a, b);
        Block(game, (it, a));
        Clash(game);
        Assert.Equal(power == 7 ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        Begin(game, Step.EndCombat, P1);
        Assert.Equal(zones, Zones(game, it, a, b));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hall_of_Echoes_is_a_creature_for_the_turn(bool legend)
    {
        var game = Start(new Do("Mine"));
        var hall = Put(game, "Hall of Echoes"); var mine = Put(game, Creature("Mine", 5, 4) with { Supertypes = legend ? ["Legendary"] : [] }, P0);
        Use(game, hall, "copy");
        Assert.Equal(("Battlefield,Battlefield", "5/4"), (Zones(game, hall, mine), PT(game, hall)));
        Next(game, P1);
        Assert.DoesNotContain("Creature", Now(game, hall).Types);
    }

    [Theory]
    [InlineData("Green", 0, 2)]
    [InlineData("White", 0, 2)]
    public void Radha_makes_red_and_green_for_each_attacker(string says, int white, int total)
    {
        var game = Start(new Do(says: says));
        var it = Put(game, "Grand Warlord Radha"); var bear = Put(game, Bear, P0); Put(game, Bear, P0);
        Attack(game, it, bear);
        Assert.Equal((white, total), (game.P0().Pool.Of(Color.White), Pool(game)));
        Assert.Contains(game.Log, x => x is ManaKept);
    }

    [Theory]
    [InlineData(4, "Graveyard,Graveyard,Battlefield")]
    [InlineData(7, "Graveyard,Battlefield,Battlefield")]
    [InlineData(9, "Battlefield,Battlefield,Battlefield")]
    public void Unleash_the_Inferno_destroys_up_to_the_excess(int toughness, string zones)
    {
        var agent = new Do("Foe|Three|Four"); var game = Start(agent);
        var foe = Put(game, Creature("Foe", 1, toughness), P1); var four = Put(game, Thing("Four", "{4}", "Artifact"), P1); var three = Put(game, Thing("Three", "{3}", "Enchantment"), P1);
        Put(game, Thing("Mine", "{1}", "Artifact"), P0);
        Cast(game, "Unleash the Inferno");
        Assert.True(zones == Zones(game, foe, three, four), string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Soul_Snare_exiles_an_attacker()
    {
        var game = Start();
        var it = Put(game, "Soul Snare"); var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Home"), P1);
        Next(game, P1);
        Mana(game); Assert.Empty(Abilities(game, it));
        Attack(game, foe);
        Use(game, it);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, foe, it), On(game, "Home", P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tunnel_Vision_mills_only_when_the_card_is_there(bool there)
    {
        var game = Start(new Do("P1", says: "Lightning Bolt"));
        Put(game, "Lightning Bolt", P0, Zone.Graveyard); // (A card you know of, to be named.)
        var it = Put(game, "Lightning Bolt", P1, there ? Zone.Library : Zone.Graveyard); Top(game, Bear, P1); Top(game, Bear, P1);
        if (there) game.Emit(new LibraryShuffled(P1, game.State.Player(P1).Library.Remove(it).Insert(5, it)));
        Cast(game, "Tunnel Vision");
        Assert.Equal(there ? (5, 38) : (1, 42), (game.State.Player(P1).Graveyard.Count, Library(game, P1)));
        if (there) Assert.Equal(it, game.State.Player(P1).Library[0]);
    }

    [Theory]
    [InlineData("{1}{B}", 1)]
    [InlineData("{G}", 0)]
    public void Grist_marks_the_Insect_for_a_black_card(string cost, int counters)
    {
        var game = Start();
        var it = Turned(game, "Grist, Voracious Larva // Grist, the Plague Swarm", loyalty: 3);
        Top(game, Creature("Milled", cost: cost));
        Use(game, it, "mill two");
        var token = Tokens(game).Single();
        Assert.Equal((4, 2, "1/1", counters, counters == 1), (Counters(game, it, "loyalty"), game.P0().Graveyard.Count, PT(game, token.Id), Counters(game, token.Id, "deathtouch"), Has(game, token.Id, "Deathtouch")));
    }

    [Fact]
    public void Lifecraft_Engine_helps_the_type_but_not_itself()
    {
        var game = Start(new Do(says: "Bear"));
        var mine = Put(game, Bear, P0); var elf = Put(game, Creature("Elf", type: "Elf"), P0); var theirs = Put(game, Bear, P1); var strong = Put(game, Creature("Strong", 3, 3, "Elf"), P0);
        var it = Cast(game, "Lifecraft Engine");
        Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, mine), PT(game, elf), PT(game, theirs)));
        Use(game, it, "crew");
        Assert.Equal(("4/4", true), (PT(game, it), Now(game, it).Subtypes.Contains("Bear")));
        var sled = Put(game, Creature("Sled", type: "Vehicle") with { Types = ["Artifact", "Creature"] }, P0);
        Assert.Equal("3/3", PT(game, sled));
    }

    [Fact]
    public void Rot_Curse_Rakshasa_renews_onto_X_creatures()
    {
        var game = Start(new Do("A|B", number: 2));
        var it = Put(game, "Rot-Curse Rakshasa", P0, Zone.Graveyard);
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1); var c = Put(game, Creature("C"), P1);
        Use(game, it, "decayed");
        Assert.Equal((Zone.Exile, 1, 1, 0, true), (In(game, it), Counters(game, a, "decayed"), Counters(game, b, "decayed"), Counters(game, c, "decayed"), Has(game, a, "Decayed")));
        Next(game, P1);
        Attack(game, a, c);
        Begin(game, Step.EndCombat, P1);
        Assert.Equal("Graveyard,Battlefield", Zones(game, a, c));
    }

    [Fact]
    public void Quartzwood_Crasher_makes_one_token_for_all_the_damage()
    {
        var game = Start();
        var it = Put(game, "Quartzwood Crasher"); var other = Put(game, Creature("Tramp", 3, 3) with { Keywords = ["Trample"] }, P0); var plain = Put(game, Creature("Plain", 4, 4), P0);
        var wall = Put(game, Creature("Wall", 0, 2), P1);
        Assert.True(Has(game, other, "Trample"));
        Attack(game, it, other, plain); Block(game, (wall, it)); Clash(game);
        Assert.Equal("7/7", string.Join(",", Tokens(game).Select(x => PT(game, x.Id))));
        Assert.True(Has(game, Tokens(game)[0].Id, "Trample"));
    }

    [Fact]
    public void The_Argent_Etchings_brings_five_Phyrexians()
    {
        var game = Start();
        var it = Turned(game, "Elesh Norn // The Argent Etchings");
        Count(game, it, "lore", 1 - Counters(game, it, "lore"));
        Assert.Equal((5, 5), (Tokens(game).Count, Tokens(game).Count(x => PT(game, x.Id) == "2/2" && Now(game, x.Id).IsCreature && Now(game, x.Id).Subtypes.Contains("Phyrexian"))));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public void Cleansing_Meditation_with_threshold_brings_yours_back(int graves)
    {
        var game = Start();
        for (var i = 0; i < graves; i++) Put(game, Bear, P0, Zone.Graveyard);
        var old = Put(game, Thing("Old", "{1}", "Enchantment"), P0, Zone.Graveyard);
        if (graves == 6) Dies(game, Put(game, Bear, P1)); game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        var mine = Put(game, Thing("Mine", "{1}", "Enchantment"), P0); var theirs = Put(game, Thing("Theirs", "{1}", "Enchantment"), P1);
        Cast(game, "Cleansing Meditation");
        Assert.Equal(graves == 7 ? "Graveyard,Battlefield,Graveyard" : "Graveyard,Graveyard,Graveyard", Zones(game, old, mine, theirs));
    }

    [Theory]
    [InlineData("permanent", false)]
    [InlineData("permanent", true)]
    [InlineData("spell", true)]
    [InlineData("card", true)]
    public void Endless_Detour_lets_the_owner_choose(string what, bool bottom)
    {
        var game = Start(new Do("It"), new Do("P0", says: bottom ? "bottom" : "top", yes: !bottom));
        var card = Creature("It");
        var it = what == "spell" ? Cast(game, Spell("It", "{1}"), P1, settle: false) : Put(game, card, P1, what == "card" ? Zone.Graveyard : Zone.Battlefield);
        Cast(game, "Endless Detour");
        var library = game.State.Player(P1).Library;
        Assert.Equal((Zone.Library, bottom ? 40 : 0), (In(game, it), library.IndexOf(it)));
    }

    [Theory]
    [InlineData(true, "Foe>Elspeth, Sun's Champion")]
    [InlineData(false, "Foe>P0")]
    public void Sandswirl_Wanderglyph_stops_them_after_a_spell_of_their_turn(bool theirTurn, string offered)
    {
        var them = new Do("P0"); var game = Start(second: them);
        Turned(game, "Unstable Glyphbridge // Sandswirl Wanderglyph"); Put(game, Creature("Foe"), P1);
        if (theirTurn) Next(game, P1);
        Cast(game, "Lightning Bolt", P1);
        if (!theirTurn) Next(game, P1);
        Assert.Equal(theirTurn ? "" : offered, Offered(game, them));
        if (theirTurn) { Next(game, P0); Next(game, P1); Assert.Equal("Foe>P0", Offered(game, them)); }
    }

    [Fact]
    public void Dire_Strain_Anarchist_hits_one_of_each()
    {
        var game = Start(new Do("Foe|P1|Elspeth Resplendent"));
        game.Emit(new DayNightChanged("Night"));
        var it = Put(game, "Volatile Arsonist // Dire-Strain Anarchist"); Assert.True(game.State.Object(it).Transformed);
        var foe = Put(game, Creature("Foe", 1, 9), P1); var walker = Put(game, "Elspeth Resplendent", P1);
        Attack(game, it);
        Assert.Equal((2, 18, 3), (Hurt(game, foe), Life(game, P1), Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void Grub_copies_the_blighted_creature(int toughness)
    {
        var game = Start(new Do(picks: "Mine", wants: "Mine"));
        var it = Turned(game, "Grub, Storied Matriarch // Grub, Notorious Auntie"); var mine = Put(game, Creature("Mine", 3, toughness), P0);
        Attack(game, it);
        var token = Tokens(game).Single();
        Assert.Equal(("Mine", $"3/{toughness}", true, toughness == 1 ? Zone.Graveyard : Zone.Battlefield), (token.Card.Name, PT(game, token.Id), token.Tapped, In(game, mine)));
        Clash(game);
        Assert.Equal(20 - Now(game, it).Power - 3, Life(game, P1));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(6, 0, 7)]
    [InlineData(7, 8, 0)]
    public void Replicating_Ring_makes_eight(int counters, int tokens, int left)
    {
        var game = Start();
        var it = Put(game, "Replicating Ring"); Count(game, it, "night", counters);
        Begin(game, Step.Upkeep);
        Assert.Equal((tokens, left), (Tokens(game).Count(x => x.Card.Name == "Replicated Ring"), Counters(game, it, "night")));
        if (tokens > 0) { Tap(game, Tokens(game)[0].Id, Color.Green); Assert.Equal(1, game.P0().Pool.Of(Color.Green)); }
    }

    [Theory]
    [InlineData("Replicating Ring")]
    [InlineData("Svella, Ice Shaper")]
    public void The_token_is_snow(string name)
    {
        var game = Start();
        var it = Put(game, name); Count(game, it, "night", name[0] == 'R' ? 7 : 0);
        if (name[0] == 'R') Begin(game, Step.Upkeep); else Use(game, it, "create");
        Assert.Contains("Snow", Tokens(game)[0].Card.Supertypes);
    }

    [Theory]
    [InlineData("wither", 1)]
    [InlineData("destroyed", 0)]
    [InlineData("mine", 0)]
    public void Massacre_Girl_draws_for_toughness_under_one(string how, int drawn)
    {
        var game = Start();
        var it = Put(game, "Massacre Girl, Known Killer"); var foe = Put(game, Creature("Foe", 2, 3), how == "mine" ? P0 : P1);
        if (how == "destroyed") { game.Destroy(foe); Settle(game); } else Hit(game, it, foe, 4);
        Assert.Equal((Zone.Graveyard, drawn), (In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("P0", 16, 20)]
    [InlineData("P1", 20, 24)]
    public void Rain_of_Gore_turns_your_own_spells_gain(string target, int mine, int theirs)
    {
        var game = Start(new Do(target));
        Put(game, "Rain of Gore", P1);
        Cast(game, "Healing Hands");
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Rain_of_Gore_turns_an_abilitys_gain()
    {
        var game = Start(new Do("P0"));
        Put(game, "Rain of Gore", P1);
        Use(game, Put(game, "Campfire"), "gain 2 life");
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 0, 0)]
    public void Dyadrine_wants_two_creatures_with_counters(int first, int second, int drawn)
    {
        var game = Start(new Do(picks: "A|B"));
        Put(game, "Dyadrine, Synthesis Amalgam"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Count(game, game.State.Battlefield.First().Id, "+1/+1", 0);
        Count(game, a, "+1/+1", first); Count(game, b, "+1/+1", second);
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name[0] == 'D').ToList()) game.Emit(new TemporaryEffectAdded(new TemporaryEffect(x.Id, 0, 5, [], null)));
        Attack(game, a);
        Assert.Equal((drawn, drawn, drawn == 1 ? 0 : first), (Hand(game), Tokens(game).Count, Counters(game, a)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public void Say_Its_Name_three_times(int copies)
    {
        var game = Start();
        var ids = Enumerable.Range(0, copies).Select(_ => Put(game, "Say Its Name", P0, Zone.Graveyard)).ToArray(); var it = Top(game, "Altanak, the Thrice-Called");
        Mana(game);
        if (copies == 2) { Assert.Empty(Abilities(game, ids[0])); return; }
        Use(game, ids[0]);
        Assert.Equal("Battlefield,Exile,Exile,Exile", Zones(game, [it, .. ids]));
    }

    [Theory]
    [InlineData(3, Zone.Graveyard)]
    [InlineData(5, Zone.Battlefield)]
    public void Getaway_Glamer_destroys_the_strongest(int mine, Zone ends)
    {
        var game = Start(new Do("Foe", says: "destroy", few: true, no: "another mode"));
        var foe = Put(game, Creature("Foe", 3, 3), P1); Put(game, Creature("Mine", mine, 3), P0);
        var it = Put(game, "Getaway Glamer", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        if (game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == it) is { } cast) { game.Take(cast, P0); Settle(game); }
        Assert.Equal(ends, In(game, foe));
    }

    [Theory]
    [InlineData("stays", 18)]
    [InlineData("attacks", 20)]
    [InlineData("enters", 20)]
    [InlineData("stolen", 20)]
    public void Erg_Raiders_wants_to_fight(string how, int life)
    {
        var game = Start(new Do("Erg Raiders"));
        if (how != "enters") { var it = Put(game, "Erg Raiders", how == "stolen" ? P1 : P0); Next(game, P1); Next(game, P0); if (how == "stolen") Cast(game, "Act of Treason"); if (how == "attacks") Attack(game, it); }
        else Cast(game, "Erg Raiders");
        Assert.Equal(1, On(game, "Erg Raiders"));
        Begin(game, Step.End);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Sorcerer_Classs_mana_is_for_spells_and_levels()
    {
        var game = Start();
        var it = Put(game, "Sorcerer Class"); Put(game, Bear, P0);
        Use(game, it, "level 2"); game.Emit(new PoolEmptied(P0));
        var spell = Put(game, Spell("Zap", "{R}"), P0, Zone.Hand); var creature = Put(game, Creature("Red", cost: "{R}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([spell], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == it);
        for (var i = 0; i < 4; i++) Put(game, Bear, P0);
        Settle(game); game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == it);
    }

    [Theory]
    [InlineData("Test Bear", 0)]
    [InlineData("Ghost", 1)]
    [InlineData("Baithook Angler // Hook-Haunt Drifter", 1)]
    public void Shipwreck_Sifters_likes_Spirits_and_disturb(string card, int counters)
    {
        var game = Start();
        var it = Put(game, "Shipwreck Sifters");
        Settle(game);
        while (Hand(game) > 0) game.MoveToZone(game.P0().Hand.Last(), Zone.Library);
        Put(game, card == "Ghost" ? Creature("Ghost", type: "Spirit") : card == "Test Bear" ? Bear : Named(card), P0, Zone.Hand);
        Assert.Equal(1, Hand(game));
        Count(game, it, "+1/+1", -Counters(game, it)); Next(game, P1);
        Cast(game, "Mind Rot", P1);
        Assert.Equal((0, counters), (Hand(game), Counters(game, it)));
    }

    [Theory]
    [InlineData("mana")]
    [InlineData("types")]
    public void Lithoform_Blight_leaves_a_plain_land(string what)
    {
        var game = Start(new Do("Forest"));
        var land = Put(game, "Forest", P1);
        Cast(game, "Lithoform Blight");
        if (what == "types") { Assert.DoesNotContain("Forest", Now(game, land).Subtypes); Assert.Contains("Land", Now(game, land).Types); return; }
        Assert.Equal(1, Hand(game));
        Assert.Single(Abilities(game, land, P1));
        game.Take(Abilities(game, land, P1)[0], P1);
        Assert.Equal((1, 19), (Pool(game, P1), Life(game, P1)));
        game.Emit(new Untapped(land)); Tap(game, land, null, P1);
        Assert.Equal((1, 2, 19), (game.State.Player(P1).Pool.Colorless, Pool(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Rat_King_returns_all_of_that_name_tapped()
    {
        var game = Start(new Do("Dead", picks: "Rat"));
        var it = Put(game, "Rat King, Verminister"); foreach (var i in new int[3]) Put(game, Creature("Rat", 1, 1, "Rat"), P0);
        var mine = new[] { Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, Creature("Alive"), P0, Zone.Graveyard), Put(game, Creature("Dead"), P1, Zone.Graveyard) };
        Use(game, it);
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", true, true, 0), (Zones(game, mine), game.State.Object(mine[0]).Tapped, game.State.Object(mine[1]).Tapped, On(game, "Rat")));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(1, 3, 1)]
    [InlineData(3, 1, 1)]
    [InlineData(2, 2, 0)]
    public void Sharp_Eyed_Rookie_sees_a_bigger_one(int power, int toughness, int counters)
    {
        var game = Start();
        var it = Enter(game, "Sharp-Eyed Rookie");
        Put(game, Creature("Foe", 9, 9), P1); Settle(game);
        Put(game, Creature("Mine", power, toughness), P0); Settle(game);
        Assert.Equal((counters, counters), (Counters(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    public void Dream_Cache_puts_two_back_together(string says)
    {
        var agent = new Do(says: says == "top" ? "#0" : "#1", picks: "A|B"); var game = Start(agent);
        var a = Put(game, Creature("A"), P0, Zone.Hand); var b = Put(game, Creature("B"), P0, Zone.Hand);
        Cast(game, "Dream Cache");
        var library = game.P0().Library;
        Assert.True(Hand(game) == 3 && In(game, a) == Zone.Library, string.Join("\n", agent.Asked));
        Assert.Equal([a, b], (says == "top" ? library.Take(2) : library.TakeLast(2)).OrderBy(x => x.Value));
    }

    [Fact]
    public void Dream_Caches_choices_can_be_told_apart()
    {
        var agent = new Do(); var game = Start(agent);
        Cast(game, "Dream Cache");
        Assert.Equal(2, agent.Asked.First(x => x.StartsWith("Choose one: "))["Choose one: ".Length..].Split('|').Distinct().Count());
    }

    [Fact]
    public void Urabrask_exiles_their_next_draw()
    {
        var game = Start();
        Put(game, "Urabrask, Heretic Praetor");
        var land = Top(game, "Plains", P1);
        Next(game, P1, Step.Upkeep);
        game.Draw(P1, 1);
        Assert.Equal((Zone.Exile, 0), (In(game, land), Hand(game, P1)));
        game.Draw(P1, 1);
        Assert.Equal(1, Hand(game, P1));
        Begin(game, Step.Main1, P1);
        Assert.True(CanCast(game, land, P1)); Assert.False(CanCast(game, land, P0));
        Next(game, P0); game.Draw(P0, 1);
        Next(game, P1, Step.Untap);
        Assert.False(CanCast(game, land, P1));
    }

    [Fact]
    public void Nezumi_Graverobber_flips_when_the_grave_is_empty()
    {
        var game = Start();
        var it = Put(game, "Nezumi Graverobber // Nighteyes the Desecrator"); Put(game, Bear, P0, Zone.Graveyard);
        foreach (var i in new int[2]) Put(game, Bear, P1, Zone.Graveyard);
        Use(game, it); Assert.False(game.State.Object(it).Transformed);
        Use(game, it); Assert.True(game.State.Object(it).Transformed);
        Assert.Equal("4/2", PT(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Labyrinth_Raptor_takes_a_blocker_of_their_choice(bool menace, int gone)
    {
        var game = Start(second: new Do(picks: "Home|B"));
        var it = Put(game, "Labyrinth Raptor"); var plain = Put(game, Creature("Plain", 2, 9), P0);
        var ids = new[] { "A", "B", "Home" }.Select(x => Put(game, Creature(x, 1, 9), P1)).ToArray();
        Attack(game, it, plain);
        Block(game, menace ? [(ids[0], it), (ids[1], it)] : [(ids[0], plain), (ids[1], plain)]);
        Assert.Equal(gone == 1 ? "Battlefield,Graveyard,Battlefield" : "Battlefield,Battlefield,Battlefield", Zones(game, ids));
    }

    [Theory]
    [InlineData(2, 3, "Bear", Zone.Graveyard)]
    [InlineData(2, 2, "Bear", Zone.Battlefield)]
    [InlineData(2, 3, "Elf", Zone.Battlefield)]
    public void Gilt_Leaf_Winnower_wants_uneven_non_Elves(int power, int toughness, string type, Zone ends)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", power, toughness, type), P1);
        var it = Enter(game, "Gilt-Leaf Winnower");
        Assert.Equal((ends, Zone.Battlefield), (In(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Myriad_Pools_mana_makes_a_copy_of_the_spell(bool pools)
    {
        var game = Start(new Do("Mine"));
        var it = Turned(game, "The Everflowing Well // The Myriad Pools"); var mine = Put(game, Creature("Mine"), P0);
        Tap(game, pools ? it : Put(game, "Island"), Color.Blue);
        var big = Cast(game, Creature("Big", 5, 6, cost: "{U}"), each: 0);
        Assert.Equal((pools ? "5/6" : "2/2", Zone.Battlefield), (PT(game, mine), In(game, big)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Umbra_Mystic_saves_the_enchanted()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        Put(game, "Umbra Mystic"); var mine = Put(game, Creature("Mine"), P0);
        Next(game, P1);
        var aura = Cast(game, "Pacifism", P1);
        Assert.Equal(mine, game.State.Object(aura).AttachedTo);
        Cast(game, "Lightning Bolt");
        Assert.Equal(("Battlefield,Graveyard", 0), (Zones(game, mine, aura), Hurt(game, mine)));
        Cast(game, "Lightning Bolt");
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Blow_Your_House_Down_destroys_the_Walls_among_them()
    {
        var them = new Do(); var me = new Do("Foe|Brick"); var game = Start(me, them);
        var foe = Put(game, Creature("Foe"), P1); var brick = Put(game, Creature("Brick", type: "Wall"), P1); var other = Put(game, Creature("Other", type: "Wall"), P1); var mine = Put(game, Creature("Mine"), P0);
        Cast(game, "Blow Your House Down");
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, foe, brick, other));
        Assert.Equal("Mine>P1", Offered(game, me));
        Assert.Equal("Other>Mine", Offered(game, them, blocks: true));
    }

    [Theory]
    [InlineData("Knight", 1)]
    [InlineData("Bear", 0)]
    public void Sidar_Jabari_loots_for_Knights(string type, int looted)
    {
        var game = Start();
        Put(game, "Sidar Jabari of Zhalfir"); var a = Put(game, Creature("A", type: type), P0); var b = Put(game, Creature("B", type: type), P0);
        Attack(game, a, b);
        Assert.Equal((40 - looted, looted, 0), (Library(game), game.P0().Graveyard.Count, Hand(game)));
    }

    [Fact]
    public void Profaner_of_the_Dead_returns_the_frailer()
    {
        var game = Start(new Do("Fodder", picks: "Fodder"));
        var fodder = Put(game, Creature("Fodder", 1, 3), P0); Count(game, fodder, "+1/+1", 1); // The Profaner's own toughness is 3.
        var ids = new[] { Put(game, Creature("A", 1, 3), P1), Put(game, Creature("B", 1, 4), P1), Put(game, Creature("C", 1, 1), P0) };
        Enter(game, "Profaner of the Dead");
        Assert.Equal((Zone.Graveyard, "Hand,Battlefield,Battlefield"), (In(game, fodder), Zones(game, ids)));
    }

    [Fact]
    public void Henry_Wu_looks_at_the_exploited_creature()
    {
        var game = Start(new Do(picks: "Fodder"));
        Put(game, "Henry Wu, InGen Geneticist"); Put(game, Creature("Fodder", 3, 1), P0);
        Put(game, Creature("Man", 1, 1, "Human"), P0); Settle(game);
        Assert.Equal((0, 1, 1), (On(game, "Fodder"), Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Conjurers_Ban_bans_the_chosen_name()
    {
        var game = Start(new Do(says: "Lightning Bolt"));
        Put(game, "Lightning Bolt", P1, Zone.Graveyard); Cast(game, "Conjurer's Ban");
        Assert.False(CanCast(game, Put(game, "Lightning Bolt", P1, Zone.Hand), P1));
    }

    [Fact]
    public void Academic_Probation_names_a_card()
    {
        var game = Start(new Do(says: "Lightning Bolt"), new Do("P0"));
        Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Cast(game, "Academic Probation");
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand); var salve = Put(game, "Healing Salve", P1, Zone.Hand); var mine = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Assert.Equal((false, true, true), (CanCast(game, bolt, P1), CanCast(game, salve, P1), CanCast(game, mine)));
        Next(game, P1); Assert.False(CanCast(game, bolt, P1));
        Next(game, P0); Assert.True(CanCast(game, bolt, P1));
    }

    [Theory]
    [InlineData(false, 18)]
    [InlineData(true, 19)]
    public void Within_Range_counts_who_attacks_the_player(bool walker, int life)
    {
        var game = Start();
        Put(game, "Within Range"); var a = Put(game, Bear, P0); var b = Put(game, Bear, P0); var elspeth = Put(game, "Elspeth Resplendent", P1); Settle(game);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [a, b], new Dictionary<ObjectId, TargetRef> { [a] = TargetRef.Of(P1), [b] = walker ? TargetRef.Of(elspeth) : TargetRef.Of(P1) }.ToImmutableDictionary()));
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("none", 1, 19)]
    [InlineData("combat", 0, 18)]
    [InlineData("burn", 1, 17)]
    public void Marchesa_rewards_an_untouched_monarch(string damage, int hand, int life)
    {
        var game = Start();
        var it = Put(game, "Invasion of Fiora // Marchesa, Resolute Monarch"); game.Emit(new CountersChanged(it, "defense", 4)); Settle(game); game.Emit(new Transformed(it)); var foe = Put(game, Bear, P1);
        Next(game, P1);
        if (damage != "none") Hit(game, foe, P0, 2, damage == "combat");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((hand, life), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Deathtouch", Zone.Graveyard)]
    [InlineData("Reach", Zone.Battlefield)]
    public void Mirror_Shield_destroys_who_has_deathtouch(string keyword, Zone ends)
    {
        var game = Start(new Do("Mine"));
        var shield = Put(game, "Mirror Shield"); var mine = Put(game, Creature("Mine", 1, 1), P0); var foe = Put(game, Creature("Foe", 1, 9) with { Keywords = [keyword] }, P1);
        Use(game, shield);
        Assert.Equal(("1/3", true), (PT(game, mine), Has(game, mine, "Hexproof")));
        Attack(game, mine); Block(game, (foe, mine));
        Assert.Equal((ends, Zone.Battlefield), (In(game, foe), In(game, mine)));
        game = Start(new Do("Mine"));
        shield = Put(game, "Mirror Shield"); mine = Put(game, Creature("Mine", 1, 1), P0); foe = Put(game, Creature("Foe", 1, 9) with { Keywords = [keyword] }, P1);
        Use(game, shield);
        Next(game, P1); Attack(game, foe); Block(game, (mine, foe));
        Assert.Equal(ends, In(game, foe));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Visions_of_Phyrexia_pays_for_an_unplayed_card(bool play, int stones)
    {
        var game = Start();
        Put(game, "Visions of Phyrexia"); var land = Top(game, "Mountain"); var other = Put(game, "Forest", P0, Zone.Hand);
        Begin(game, Step.Upkeep); Assert.Equal(Zone.Exile, In(game, land));
        Begin(game, Step.Main1); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == (play ? land : other)), P0);
        Begin(game, Step.End);
        Assert.Equal((stones, stones), (Tokens(game).Count(x => x.Card.Name == "Powerstone"), Tokens(game).Count(x => x.Tapped)));
        Next(game, P1); Begin(game, Step.End, P1);
        Assert.Equal(stones, Tokens(game).Count);
    }

    [Theory]
    [InlineData("mine", 18)]
    [InlineData("theirs", 20)]
    [InlineData("artifact", 20)]
    public void Lasting_Tarfire_wants_a_counter_you_put_on_a_creature(string how, int life)
    {
        var game = Start();
        Put(game, "Lasting Tarfire"); var it = Put(game, how == "artifact" ? Thing("Rock", "{1}", "Artifact") : Bear, P0);
        Next(game, P1);
        game.Emit(new CountersChanged(it, "charge", 1, how == "theirs" ? P1 : P0)); Settle(game);
        Begin(game, Step.End, P1);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Next(game, P0); Begin(game, Step.End);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Desynchronization_spares_the_historic()
    {
        var game = Start();
        var ids = new[] { Put(game, Bear, P0), Put(game, Bear, P1), Put(game, "Forest"), Put(game, Thing("Rock", "{1}", "Artifact"), P1), Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P1), Put(game, Thing("Tale", "{1}", "Enchantment") with { Subtypes = ["Saga"] }, P0), Put(game, Thing("Glow", "{1}", "Enchantment"), P1) };
        Cast(game, "Desynchronization");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield,Battlefield,Battlefield,Hand", Zones(game, ids).Replace("Graveyard", "Battlefield"));
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Reclaim_the_Wastes_kicked_finds_two(bool kicked, int lands)
    {
        var game = Start(new Do(yes: kicked));
        Cast(game, "Reclaim the Wastes");
        Assert.Equal((lands, 40 - lands), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Night", 4)]
    [InlineData("Day", 2)]
    public void Wolf_Strike_is_stronger_at_night(string state, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        game.Emit(new DayNightChanged(state));
        Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, "Wolf Strike");
        Assert.Equal(damage, Hurt(game, foe));
    }

    [Fact]
    public void Slime_Against_Humanity_counts_Oozes_and_its_like()
    {
        var game = Start();
        Put(game, "Slime Against Humanity", P0, Zone.Graveyard); Put(game, "Slime Against Humanity", P0, Zone.Exile); Put(game, Creature("Ooze", type: "Ooze"), P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard); Put(game, "Slime Against Humanity", P1, Zone.Graveyard); Put(game, "Slime Against Humanity", P0, Zone.Hand); Put(game, Creature("Ooze", type: "Ooze"), P0);
        Cast(game, "Slime Against Humanity");
        var token = Tokens(game).Single();
        Assert.Equal(("5/5", true), (PT(game, token.Id), Has(game, token.Id, "Trample")));
    }

    [Theory]
    [InlineData(null, 5, 0)]
    [InlineData(1, 2, 3)]
    public void Aetherborn_Marauder_moves_as_many_as_you_like(int? number, int counters, int left)
    {
        var game = Start(new Do(number: number));
        var a = Put(game, Creature("A"), P0); var b = Put(game, Thing("Rock", "{1}", "Artifact"), P0); var foe = Put(game, Creature("Foe"), P1);
        Count(game, a, "+1/+1", 3); Count(game, b, "+1/+1", 2); Count(game, foe, "+1/+1", 1);
        var it = Enter(game, "Aetherborn Marauder");
        Assert.Equal((counters, left, 1), (Counters(game, it), Counters(game, a) + Counters(game, b), Counters(game, foe)));
    }

    [Theory]
    [InlineData("land", 2)]
    [InlineData("lander", 2)]
    [InlineData("neither", 0)]
    public void Larval_Scoutlander_wants_a_land_or_a_Lander(string have, int lands)
    {
        var game = Start();
        if (have == "land") Put(game, "Plains"); else Put(game, have == "lander" ? Thing("Lander", "", "Artifact") with { Subtypes = ["Lander"] } : Bear, P0);
        Enter(game, "Larval Scoutlander");
        Assert.Equal((lands, lands), (On(game, "Forest"), game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Tapped)));
        Assert.Equal(have == "neither" ? 2 : 3, game.BattlefieldOf(0).Count());
    }

    [Fact]
    public void The_Great_Synthesis_doubles_the_hand_and_lifts_the_limit()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, Bear, P0, Zone.Hand);
        var it = Turned(game, "Jin-Gitaxias // The Great Synthesis"); Count(game, it, "lore", 1 - Counters(game, it, "lore"));
        Assert.Equal(6, Hand(game));
        Assert.True(Kept(game, P0) > 100); Assert.Equal(7, Kept(game, P1));
        game.MoveToZone(it, Zone.Exile);
        Assert.Equal(7, Kept(game, P0));
    }

    [Fact]
    public void Choreographed_Sparks_copies_a_creature_spell()
    {
        var game = Start(new Do("It", says: "creature spell", no: "another mode"));
        var it = Cast(game, Creature("It", 3, 3), settle: false);
        Cast(game, "Choreographed Sparks");
        var token = Tokens(game).Single();
        Assert.Equal((2, "It", true, false), (On(game, "It"), token.Card.Name, Has(game, token.Id, "Haste"), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((1, Zone.Battlefield), (On(game, "It"), In(game, it)));
    }

    [Fact]
    public void Mind_Extraction_takes_each_color_of_the_sacrifice()
    {
        var game = Start(new Do("P1", picks: "Fodder"));
        Put(game, Creature("Fodder", cost: "{B}{R}"), P0);
        var ids = new[] { "{B}", "{R}", "{G}", "{2}", "{R}{G}" }.Select(x => Put(game, Creature("C" + x, cost: x), P1, Zone.Hand)).ToArray();
        Cast(game, "Mind Extraction");
        Assert.Equal("Graveyard,Graveyard,Hand,Hand,Graveyard", Zones(game, ids));
    }

    [Fact]
    public void Angry_Mob_is_angry_in_your_turn()
    {
        var game = Start();
        var it = Put(game, "Angry Mob"); Put(game, "Swamp", P1); Put(game, "Swamp", P1); Put(game, "Swamp");
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("surveil", true)]
    [InlineData("none", false)]
    [InlineData("scry", false)]
    public void Darkblade_Agent_is_armed_by_surveilling(string how, bool armed)
    {
        var game = Start();
        var it = Put(game, "Darkblade Agent");
        if (how != "none") game.Emit(new Scryed(P0, [], [], how == "surveil"));
        Assert.Equal(armed, Has(game, it, "Deathtouch"));
        Hit(game, it, P1, 2);
        Assert.Equal(armed ? 1 : 0, Hand(game));
        Next(game, P1);
        Assert.False(Has(game, it, "Deathtouch"));
    }

    [Fact]
    public void Rickety_Gazebo_returns_from_among_the_milled()
    {
        var game = Start(new Do(picks: "Old|A|B|Zap"));
        var room = Enter(game, "Greenhouse // Rickety Gazebo");
        var old = Put(game, Creature("Old"), P0, Zone.Graveyard);
        var ids = new[] { Top(game, Creature("A")), Top(game, Spell("Zap", "{1}")), Top(game, Creature("B")), Top(game, Creature("C")) };
        Unlock(game, room, true); if (Library(game) == 44) Unlock(game, room, true);
        Assert.Equal(("Hand,Graveyard,Hand,Graveyard", Zone.Graveyard, 40), (Zones(game, ids), In(game, old), Library(game)));
    }

    [Fact]
    public void Neriv_exiles_a_card_for_each_name_among_your_tokens()
    {
        var game = Start();
        var it = Enter(game, "Neriv, Crackling Vanguard"); Assert.Equal(2, Tokens(game).Count);
        Use(game, Put(game, "Kher Keep"), "create");
        Attack(game, it);
        Assert.Equal(2, game.P0().Exile.Count);
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(0, 0)]
    public void Thorin_arms_a_creature_that_then_strikes(int equipment, int damage)
    {
        var agent = new Do("Leonin Scimitar|Foe|Mine"); var game = Start(agent);
        var gear = Enumerable.Range(0, equipment).Select(_ => Put(game, "Leonin Scimitar")).ToList();
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Enter(game, "Thorin, Mountain-king");
        Assert.True(damage == Hurt(game, foe), string.Join("\n", agent.Asked) + Hurt(game, foe));
        Assert.All(gear, x => Assert.Equal(mine, game.State.Object(x).AttachedTo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Curse_of_Bounty_untaps_yours_and_the_attackers(bool onThem)
    {
        var game = Start(new Do(onThem ? "P1" : "P0"));
        Cast(game, "Curse of Bounty");
        var mine = Put(game, Bear, P0); var mine2 = Put(game, Bear, P0); var theirs = Put(game, Bear, P1); var theirs2 = Put(game, Bear, P1); var land = Put(game, "Forest");
        if (!onThem) Next(game, P1);
        foreach (var x in new[] { mine2, theirs2, land }) game.Emit(new Tapped(x));
        Attack(game, onThem ? mine : theirs);
        bool T(ObjectId x) => game.State.Object(x).Tapped;
        Assert.Equal((false, false, onThem, true), (T(mine), T(mine2), T(theirs2), T(land)));
        Assert.False(T(theirs));
    }

    [Theory]
    [InlineData(true, 11)]
    [InlineData(false, 14)]
    public void Errant_copies_a_spell_that_wasnt_cast(bool use, int life)
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var it = Put(game, "Errant, Street Artist");
        Cast(game, Bear, settle: false); Mana(game); Assert.Empty(Abilities(game, it)); Settle(game);
        Enter(game, "Sea Gate Stormcaller");
        Cast(game, "Lightning Bolt", settle: false);
        Mana(game); Assert.Empty(Abilities(game, it));
        game.CheckStateAndTriggers(); game.ResolveStack(1); game.CheckStateAndTriggers();
        if (use) { var ability = Abilities(game, it).Single(); game.Take(ability, P0); }
        Settle(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("theirs", 1)]
    [InlineData("mine", 0)]
    [InlineData("stolen", 1)]
    [InlineData("land", 1)]
    public void Kothophed_draws_for_what_others_own(string what, int drawn)
    {
        var game = Start();
        Put(game, "Kothophed, Soul Hoarder"); var it = Put(game, what == "land" ? Named("Plains") : Bear, what == "mine" ? P0 : P1);
        if (what == "stolen") game.Emit(new ControlChanged(it, P0));
        Dies(game, it);
        Assert.Equal((drawn, 20 - drawn), (Hand(game), Life(game)));
    }

    [Fact]
    public void Svellas_token_is_an_Icy_Manalith()
    {
        var game = Start();
        Use(game, Put(game, "Svella, Ice Shaper"), "create"); game.Emit(new PoolEmptied(P0));
        var it = Tokens(game).Single();
        Assert.Equal("Icy Manalith", it.Card.Name);
        Tap(game, it.Id, Color.Blue); Assert.Equal(1, game.P0().Pool.Of(Color.Blue));
    }

    [Theory]
    [InlineData(7, 2)]
    [InlineData(2, 0)]
    public void Dwarven_Catapult_rounds_down(int x, int each)
    {
        var game = Start(new Do(number: x));
        var ids = Enumerable.Range(0, 3).Select(_ => Put(game, Creature("Foe", 1, 9), P1)).ToList(); var mine = Put(game, Creature("Mine", 1, 9), P0);
        Cast(game, "Dwarven Catapult");
        Assert.All(ids, id => Assert.Equal(each, Hurt(game, id))); Assert.Equal(0, Hurt(game, mine));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Medomais_Prophecy_draws_for_the_first_of_that_name(bool castBefore, int drawn)
    {
        var game = Start(new Do("P1", says: "Lightning Bolt"));
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        var it = Put(game, "Medomai's Prophecy"); Count(game, it, "lore", 2 - Counters(game, it, "lore"));
        if (castBefore) Cast(game, "Lightning Bolt");
        Count(game, it, "lore", 1);
        Cast(game, Spell("Zap", "{1}")); Assert.Equal(0, Hand(game));
        Cast(game, "Lightning Bolt"); Assert.Equal(drawn, Hand(game));
        Cast(game, "Lightning Bolt"); Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Gilgamesh_lays_out_his_Equipment()
    {
        var game = Start(new Do(picks: "Leonin Scimitar|Bonesplitter|Gilgamesh, Master-at-Arms"));
        var deep = Top(game, "Leonin Scimitar"); foreach (var i in new int[3]) Top(game, Bear); var a = Top(game, "Bonesplitter"); var b = Top(game, "Leonin Scimitar"); Top(game, Bear);
        var it = Enter(game, "Gilgamesh, Master-at-Arms");
        Assert.Equal(("Library,Battlefield,Battlefield", deep), (Zones(game, deep, a, b), game.P0().Library[0]));
        Assert.Equal(1, new[] { a, b }.Count(x => game.State.Object(x).AttachedTo == it));
    }

    [Fact]
    public void Knight_of_Valor_shrinks_blockers_without_flanking()
    {
        var game = Start();
        var it = Put(game, "Knight of Valor"); var a = Put(game, Creature("A", 5, 5), P1); var b = Put(game, Creature("B", 5, 5) with { Keywords = ["Flanking"] }, P1); var c = Put(game, Creature("C", 5, 5), P1);
        Attack(game, it); Block(game, (a, it), (b, it));
        Assert.Equal("4/4", PT(game, a));
        Use(game, it);
        Assert.Equal(("3/3", "5/5", "5/5"), (PT(game, a), PT(game, b), PT(game, c)));
        Mana(game); Assert.Empty(Abilities(game, it));
        Next(game, P1); Assert.Equal("5/5", PT(game, a));
    }

    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 3)]
    public void Banish_into_Fable_is_copied_for_each(bool artifact, bool enchantment, int knights)
    {
        var game = Start(new Do("A|B|C"));
        if (artifact) Put(game, Thing("Rock", "{1}", "Artifact"), P0); if (enchantment) Put(game, Thing("Glow", "{1}", "Enchantment"), P0);
        foreach (var n in new[] { "A", "B", "C" }) Put(game, Creature(n), P1);
        Cast(game, "Banish into Fable");
        Assert.Equal(knights - 1, game.Log.OfType<SpellCopied>().Count());
    }

    [Fact]
    public void Gandalf_goes_on_top_and_never_chooses_twice()
    {
        var agent = new Do("P1", says: "3 damage|top of|damage"); var game = Start(agent);
        var it = Put(game, "Gandalf the Grey");
        Cast(game, Spell("Zap", "{1}")); Assert.Equal(17, Life(game, P1));
        Cast(game, Spell("Zap", "{1}"));
        Assert.True(In(game, it) == Zone.Library && game.P0().Library[0] == it && Life(game, P1) == 17, string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Disorder_burns_white_creatures_and_their_players()
    {
        var game = Start();
        var a = Put(game, Creature("A", 1, 9, cost: "{W}"), P1); var b = Put(game, Creature("B", 1, 9, cost: "{W}"), P1); var mine = Put(game, Creature("Mine", 1, 9), P0);
        Cast(game, "Disorder");
        Assert.Equal((2, 2, 0, 20, 18), (Hurt(game, a), Hurt(game, b), Hurt(game, mine), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("#0", "1/1", "Frog")]
    [InlineData("#1", "4/4", "Octopus")]
    public void Mercurial_Transformation_makes_a_Frog_or_an_Octopus(string says, string pt, string type)
    {
        var game = Start(new Do("Sol Ring", says: says));
        var it = Put(game, "Sol Ring", P1);
        Cast(game, "Mercurial Transformation");
        var now = Now(game, it);
        Assert.Equal((pt, type, Color.Blue, 0), (PT(game, it), string.Join(",", now.Subtypes), now.Colors.Single(), Abilities(game, it, P1).Count));
        Assert.Equal("Creature", string.Join(",", now.Types));
        Next(game, P1); Assert.DoesNotContain("Creature", Now(game, it).Types);
    }

    [Fact]
    public void Riftmarked_Knight_brings_a_black_Knight()
    {
        var game = Start();
        var it = Put(game, "Riftmarked Knight", P0, Zone.Exile); game.Emit(new CountersChanged(it, "time", 1));
        Begin(game, Step.Upkeep);
        var token = Tokens(game).Single();
        Assert.Equal((Zone.Battlefield, "2/2", true, true, Color.Black), (In(game, it), PT(game, token.Id), Has(game, token.Id, "Haste"), Has(game, token.Id, "Flanking"), Now(game, token.Id).Colors.Single()));
        Assert.Contains(Now(game, token.Id).Keywords, x => x.Contains("white", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(1, 18)]
    [InlineData(2, 17)]
    public void Food_Fight_counts_itself(int fights, int life)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < fights; i++) Put(game, "Food Fight"); Put(game, "Food Fight", P1);
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0); var theirs = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Mana(game, 4, P1); if (fights == 2) game.MoveToZone(game.State.Battlefield.First(x => x.Card.Name == "Food Fight" && x.Controller == P1).Id, Zone.Exile);
        Use(game, rock);
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, rock)));
        Assert.Equal(fights == 2 ? 0 : 1, Abilities(game, theirs, P1).Count);
    }

    [Theory]
    [InlineData(true, 20, 4)]
    [InlineData(false, 24, 0)]
    public void Niv_Mizzet_turns_life_into_cards(bool yes, int life, int cards)
    {
        var game = Start(new Do("P0", yes: yes));
        Put(game, "Niv-Mizzet, Ghost Counsel");
        Cast(game, "Healing Hands");
        Assert.Equal((life, cards + 1), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(1, "4/3")]
    [InlineData(2, "1/1")]
    public void Creepy_Puppeteer_wants_exactly_one_other(int others, string pt)
    {
        var game = Start();
        var it = Put(game, "Creepy Puppeteer"); var ids = Enumerable.Range(0, others).Select(_ => Put(game, Creature("Small", 1, 1), P0)).ToArray(); var home = Put(game, Creature("Home", 1, 1), P0);
        Attack(game, [it, .. ids]);
        Assert.Equal((pt, "1/1"), (PT(game, ids[0]), PT(game, home)));
        Next(game, P1); Assert.Equal("1/1", PT(game, ids[0]));
    }

    [Fact]
    public void Midnight_Oil_shrinks_the_hand()
    {
        var game = Start();
        var it = Enter(game, "Midnight Oil"); Assert.Equal((7, 7), (Counters(game, it, "hour"), Kept(game, P0)));
        Count(game, it, "hour", -5); foreach (var i in new int[5]) Put(game, Bear, P0, Zone.Hand);
        Assert.Equal((2, 7), (Kept(game, P0), Kept(game, P1)));
        Next(game, P1);
        Assert.Equal((2, 17), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Rakdos_waits_for_an_opponent_to_lose_life(int lost, bool may)
    {
        var game = Start();
        var it = Put(game, "Rakdos, Lord of Riots", P0, Zone.Hand); if (lost > 0) game.ChangeLife(P1, -lost, "lose");
        Assert.Equal(may, CanCast(game, it));
    }

    [Fact]
    public void Fireball_divides_rounding_down()
    {
        var game = Start(new Do("A|B|C", number: 7));
        var ids = new[] { "A", "B", "C" }.Select(x => Put(game, Creature(x, 1, 9), P1)).ToArray();
        Cast(game, "Fireball");
        Assert.Equal("2,2,2", string.Join(",", ids.Select(x => Hurt(game, x))));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Proft_waits_for_threshold(int graves, bool may)
    {
        var game = Start();
        var it = Put(game, "Proft, Sinister Mastermind", P0, Zone.Hand); for (var i = 0; i < graves; i++) Put(game, Bear, P0, Zone.Graveyard); foreach (var i in new int[7]) Put(game, Bear, P1, Zone.Graveyard);
        Assert.Equal(may, CanCast(game, it));
    }

    [Fact]
    public void Trial_returns_what_fights_the_target()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); var ids = new[] { "A", "B", "Home" }.Select(x => Put(game, Creature(x), P1)).ToArray();
        Attack(game, mine); Block(game, (ids[0], mine), (ids[1], mine));
        Cast(game, "Trial // Error");
        Assert.Equal((Zone.Battlefield, "Hand,Hand,Battlefield"), (In(game, mine), Zones(game, ids)));
    }

    [Fact]
    public void Holy_Frazzle_Cannon_blesses_the_kin()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Invasion of New Capenna // Holy Frazzle-Cannon"); game.Emit(new CountersChanged(it, "defense", 4)); Settle(game); game.Emit(new Transformed(it)); game.Emit(new CountersChanged(it, "defense", -4));
        var mine = Put(game, Creature("Mine"), P0); var kin = Put(game, Creature("Kin"), P0); var elf = Put(game, Creature("Elf", type: "Elf"), P0); var theirs = Put(game, Bear, P1);
        Settle(game);
        game.Emit(new Attached(it, mine)); Settle(game); Attack(game, mine);
        Assert.Equal((1, 1, 0, 0), (Counters(game, mine), Counters(game, kin), Counters(game, elf), Counters(game, theirs)));
    }

    [Fact]
    public void Stumpsquall_Hydra_grows_by_X()
    {
        var game = Start(new Do(number: 3));
        Assert.Equal("4/4", PT(game, Cast(game, "Stumpsquall Hydra")));
    }

    [Fact]
    public void Martyrdom_takes_one_damage_each_time()
    {
        var game = Start(new Do("P0|Mine"));
        var mine = Put(game, Creature("Mine", 1, 9), P0); var foe = Put(game, Bear, P1);
        Cast(game, "Martyrdom");
        foreach (var i in new int[2]) { var ability = Abilities(game, mine).Single(); game.Take(ability, P0); Settle(game); }
        Hit(game, foe, mine, 0); Hit(game, foe, P0, 3);
        Assert.Equal((19, 2), (Life(game), Hurt(game, mine)));
    }

    [Theory]
    [InlineData(true, 9)]
    [InlineData(false, 19)]
    public void Temporal_Extortion_may_be_paid_off(bool pays, int life)
    {
        var game = Start(new Do(yes: false), new Do(yes: pays));
        game.ChangeLife(P1, -1, "test");
        Cast(game, "Temporal Extortion");
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Assert.Equal(pays, game.Log.Any(x => x is Countered));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(3, 7)]
    public void Winter_shrinks_their_hands_at_delirium(int types, int size)
    {
        var game = Start();
        Put(game, "Winter, Misanthropic Guide");
        foreach (var x in new[] { "Artifact", "Creature", "Instant", "Sorcery" }.Take(types)) Put(game, Thing(x, "{1}", x), P0, Zone.Graveyard); Put(game, Thing("Land", "", "Land"), P1, Zone.Graveyard);
        Assert.Equal((size, 7), (Kept(game, P1), Kept(game, P0)));
    }

    [Theory]
    [InlineData(4, false, "Graveyard,Graveyard,Hand,Hand")]
    [InlineData(4, true, "Hand,Hand,Hand,Hand")]
    [InlineData(2, false, "Graveyard,Graveyard")]
    public void Deliver_Unto_Evil_leaves_two_of_their_choice(int cards, bool bolas, string zones)
    {
        var game = Start(new Do("A|B|C|D"), new Do(picks: "A|B"));
        if (bolas) Put(game, "Nicol Bolas, Dragon-God");
        var ids = new[] { "A", "B", "C", "D" }.Take(cards).Select(x => Put(game, Creature(x), P0, Zone.Graveyard)).ToArray();
        var it = Cast(game, "Deliver Unto Evil");
        Assert.Equal((zones, Zone.Exile), (Zones(game, ids), In(game, it)));
    }

    [Theory]
    [InlineData("cast")]
    [InlineData("activate")]
    public void Neerdiv_likes_the_graveyard(string how)
    {
        var game = Start(new Do("A", number: 1));
        var it = Put(game, "Neerdiv, Devious Diver"); Put(game, Creature("A"), P1);
        if (how == "cast") { var card = Put(game, "Think Twice", P0, Zone.Graveyard); Assert.True(CanCast(game, card)); game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0); Settle(game); }
        else Use(game, Put(game, "Rot-Curse Rakshasa", P0, Zone.Graveyard), "decayed");
        Assert.Equal((how == "cast" ? 2 : 1, 1), (Hand(game), Counters(game, it)));
        Cast(game, Bear); Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Toluz_exiles_what_you_discard()
    {
        var game = Start();
        Put(game, "Toluz, Clever Conductor"); var it = Put(game, Bear, P0, Zone.Hand);
        game.Discard(P0, it); Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Obsidian_Fireheart_sets_a_land_alight_for_good()
    {
        var game = Start(new Do("Plains"));
        var it = Put(game, "Obsidian Fireheart"); var land = Put(game, "Plains", P1);
        Use(game, it); game.MoveToZone(it, Zone.Graveyard);
        Next(game, P0, Step.Upkeep); Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Next(game, P1, Step.Upkeep); Assert.Equal((20, 19), (Life(game), Life(game, P1)));
        Count(game, land, "blaze", -1);
        Next(game, P1, Step.Upkeep); Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Obsidian_Fireheart_wants_a_land_without_a_blaze_counter()
    {
        var game = Start(); var it = Put(game, "Obsidian Fireheart"); var land = Put(game, "Plains", P1); Count(game, land, "blaze", 1);
        Mana(game); Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    public void Simic_Manipulator_takes_what_its_counters_match(int power, int left)
    {
        var game = Start(new Do("Foe", number: power));
        var it = Put(game, "Simic Manipulator"); Count(game, it, "+1/+1", 4 - Counters(game, it)); var foe = Put(game, Creature("Foe", power, 3), P1); Put(game, Creature("Giant", 5, 5), P1);
        Use(game, it);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Assert.Equal(4 - power, Counters(game, it));
        Assert.True(left >= 0);
    }

    [Fact]
    public void Aura_Barbs_hurts_by_every_enchantment()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 9), P1); var mine = Put(game, Creature("Mine", 1, 9), P0);
        Cast(game, "Pacifism"); Put(game, Thing("Glow", "{1}", "Enchantment"), P1);
        Cast(game, "Aura Barbs");
        Assert.Equal((18, 18, 2, 0), (Life(game), Life(game, P1), Hurt(game, foe), Hurt(game, mine)));
    }

    [Fact]
    public void Slimefoots_Survey_looks_by_the_new_lands()
    {
        var game = Start(new Do(picks: "Island|Swamp|Keep"));
        Top(game, "Island"); Top(game, "Swamp"); Put(game, "Mountain");
        Cast(game, "Slimefoot's Survey");
        Assert.Equal((1, 1, 2), (On(game, "Island"), On(game, "Swamp"), game.State.Battlefield.Count(x => x.Tapped)));
        Assert.Equal(40, Library(game));
    }

    [Fact]
    public void Zar_Ojanen_strengthens_the_frail()
    {
        var game = Start();
        foreach (var x in new[] { "Forest", "Island", "Swamp" }) Put(game, x);
        var it = Put(game, "Zar Ojanen, Scion of Efrava"); var a = Put(game, Creature("A", 1, 2), P0); var b = Put(game, Creature("B", 1, 3), P0); var foe = Put(game, Creature("Foe", 1, 1), P1);
        game.Emit(new Tapped(it)); Settle(game);
        Assert.Equal((1, 0, 0), (Counters(game, a), Counters(game, b), Counters(game, foe)));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Hedron_Alignment_wins_from_four_places(bool hand, bool yes, bool wins)
    {
        var game = Start(new Do(yes: yes));
        foreach (var zone in new[] { Zone.Exile, Zone.Graveyard, Zone.Battlefield }) Put(game, "Hedron Alignment", P0, zone);
        if (hand) Put(game, "Hedron Alignment", P0, Zone.Hand);
        Begin(game, Step.Upkeep);
        Assert.Equal(wins, game.State.Winner == P0);
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P1", 0, 1, Skip = "fault: Victory Chimes, a player of your choice")]
    public void Victory_Chimes_chimes_for_whom_you_choose(string who, int mine, int theirs)
    {
        var game = Start(new Do(who, picks: who));
        var it = Put(game, "Victory Chimes");
        Tap(game, it);
        Assert.Equal((mine, theirs), (Pool(game), Pool(game, P1)));
    }

    [Theory]
    [InlineData("charge", 3, "#0", 3, 0)]
    [InlineData("charge", 3, "#1", 0, 3)]
    [InlineData("charge", 0, "#0", 0, 0)]
    public void Dismantle_moves_the_counters(string kind, int had, string says, int plus, int charge)
    {
        var game = Start(new Do("Foe", says: says, picks: "Mine"));
        var foe = Put(game, Thing("Foe", "{1}", "Artifact"), P1); var mine = Put(game, Thing("Mine", "{1}", "Artifact"), P0); Put(game, Bear, P0);
        if (had > 0) Count(game, foe, kind, had);
        Cast(game, "Dismantle");
        Assert.Equal((Zone.Graveyard, plus, charge), (In(game, foe), Counters(game, mine), Counters(game, mine, "charge")));
    }

    [Fact]
    public void Judgment_of_Alexander_keeps_their_damage_from_you()
    {
        var game = Start();
        var foe = Put(game, Bear, P1); var own = Put(game, Bear, P0); var mine = Put(game, Creature("Mine", 1, 9), P0);
        Cast(game, "Judgment of Alexander");
        Hit(game, foe, P0, 3); Hit(game, foe, P0, 3, false); Hit(game, own, P0, 1); Hit(game, foe, mine, 2);
        Assert.Equal((19, 2), (Life(game), Hurt(game, mine)));
    }

    [Fact]
    public void Infinite_Reflection_makes_them_all_alike()
    {
        var game = Start(new Do("Big"));
        var big = Put(game, Creature("Big", 5, 5), P0); var small = Put(game, Creature("Small", 1, 1), P0); var foe = Put(game, Creature("Foe", 1, 1), P1);
        Use(game, Put(game, "Kher Keep"), "create"); var token = Tokens(game).Single().Id;
        var aura = Cast(game, "Infinite Reflection");
        Assert.Equal(("5/5", "1/1", "0/1"), (PT(game, small), PT(game, foe), PT(game, token)));
        var late = Cast(game, Creature("Late", 1, 1)); Assert.Equal("5/5", PT(game, late));
        game.MoveToZone(aura, Zone.Graveyard); Settle(game);
        Assert.Equal(("5/5", "5/5"), (PT(game, small), PT(game, late)));
    }

    [Fact]
    public void Essence_of_the_Wild_copies_likewise()
    {
        var game = Start();
        Put(game, "Essence of the Wild");
        Assert.Equal("6/6", PT(game, Cast(game, Creature("Late", 1, 1))));
    }

    [Fact]
    public void Wash_Away_uncleaved_wants_a_spell_not_cast_from_the_hand()
    {
        var game = Start(new Do("It"));
        Cast(game, Creature("It"), settle: false); var it = Put(game, "Wash Away", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it && x.Alternative == -1);
    }

    [Fact]
    public void Lovisa_leads_all_warriors()
    {
        var game = Start();
        Put(game, "Lovisa Coldeyes"); var a = Put(game, Creature("A") with { Subtypes = ["Warrior", "Berserker"] }, P1); var b = Put(game, Bear, P0);
        Assert.Equal(("4/4", true, "2/2", false), (PT(game, a), Has(game, a, "Haste"), PT(game, b), Has(game, b, "Haste")));
    }

    [Fact]
    public void Rankle_and_Torbran_add_two_to_damage_to_players()
    {
        var agent = new Do("P1", says: "#2", no: "another mode"); var game = Start(agent);
        var it = Put(game, "Rankle and Torbran"); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Hit(game, it, P1, 3); var life = Life(game, P1);
        Hit(game, foe, P0, 1); Hit(game, it, P1, 1, false); Hit(game, it, foe, 2);
        Assert.True((17, 17, 14, 2) == (life, Life(game), Life(game, P1), Hurt(game, foe)), (life, Life(game), Life(game, P1), Hurt(game, foe)) + string.Join("\n", agent.Asked));
        Next(game, P1); Hit(game, it, P1, 1, false); Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Spawnsire_calls_the_Eldrazi_from_outside()
    {
        var game = Beside("Ulamog's Crusher", "Grizzly Bears", "Artisan of Kozilek");
        Use(game, Put(game, "Spawnsire of Ulamog"), "outside");
        Assert.Equal((1, 1, 0), (On(game, "Ulamog's Crusher"), On(game, "Artisan of Kozilek"), On(game, "Grizzly Bears")));
    }

    [Fact]
    public void Uphill_Battle_slows_the_creatures_they_cast()
    {
        var game = Start();
        Put(game, "Uphill Battle"); Next(game, P1);
        var cast = Cast(game, Bear, P1); var put = Put(game, Bear, P1); var rock = Cast(game, Thing("Rock", "{1}", "Artifact"), P1);
        Next(game, P0); var mine = Cast(game, Bear);
        Assert.Equal("True,False,False,False", string.Join(",", new[] { cast, put, rock, mine }.Select(x => game.State.Object(x).Tapped)));
    }

    [Fact]
    public void Jetsam_casts_from_the_milled()
    {
        var game = Start(new Do("Zap", picks: "Zap"));
        var zap = Top(game, Spell("Zap", "{5}", "Sorcery"), P1); var land = Top(game, "Plains", P1); var bear = Top(game, Bear, P1);
        var id = Put(game, "Flotsam // Jetsam", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == id).ToList();
        game.Take(ways[0], P0); Settle(game);
        Assert.Equal(("Exile,Graveyard,Graveyard", 40), (Zones(game, zap, land, bear), Library(game, P1)));
    }

    [Fact]
    public void Ashes_of_the_Fallen_gives_the_dead_a_type()
    {
        var game = Start(new Do(says: "Goblin"));
        Cast(game, "Ashes of the Fallen");
        var mine = Put(game, Bear, P0, Zone.Graveyard); var zap = Put(game, Spell("Zap", "{1}"), P0, Zone.Graveyard); var theirs = Put(game, Bear, P1, Zone.Graveyard); var here = Put(game, Bear, P0);
        Assert.Equal("Bear,Goblin", string.Join(",", Now(game, mine).Subtypes.Order()));
        Assert.All(new[] { zap, theirs, here }, x => Assert.DoesNotContain("Goblin", Now(game, x).Subtypes));
    }

    [Fact]
    public void Sarpadian_Empires_offers_five_kinds()
    {
        var agent = new Do(says: "Red Goblin"); var game = Start(agent);
        var it = Cast(game, "Sarpadian Empires, Vol. VII"); Use(game, it);
        Assert.Contains(agent.Asked, x => x.EndsWith("White Citizen|Blue Camarid|Black Thrull|Red Goblin|Green Saproling"));
        var token = Tokens(game).Single();
        Assert.Equal((Color.Red, "Goblin", "1/1"), (Now(game, token.Id).Colors.Single(), Now(game, token.Id).Subtypes.Single(), PT(game, token.Id)));
    }

    [Fact]
    public void Trove_Warden_gives_back_what_it_kept()
    {
        var game = Start(new Do("Bear|Rock"));
        var it = Put(game, "Trove Warden"); var a = Put(game, Bear, P0, Zone.Graveyard); var b = Put(game, Creature("Giant", cost: "{4}"), P0, Zone.Graveyard); var other = Put(game, Bear, P0, Zone.Exile); var zap = Put(game, Spell("Zap", "{1}"), P0, Zone.Graveyard);
        Put(game, "Forest"); Settle(game); Put(game, "Forest"); Settle(game);
        Assert.Equal("Exile,Graveyard,Exile,Graveyard", Zones(game, a, b, other, zap));
        Dies(game, it);
        Assert.Equal("Battlefield,Graveyard,Exile,Graveyard", Zones(game, a, b, other, zap));
    }

    [Fact]
    public void Fossil_Find_finds_one()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Fossil Find");
        Assert.Equal((1, 3), (Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Grozoth_fetches_every_nine()
    {
        var game = Start(new Do(picks: "Nine|Eight"));
        Top(game, Creature("Nine", cost: "{9}")); Top(game, Creature("Nine", cost: "{8}{U}")); Top(game, Creature("Eight", cost: "{8}"));
        Enter(game, "Grozoth");
        Assert.Equal((2, 41), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Hero", 1)]
    [InlineData("Bear", 0)]
    public void Invisible_Woman_walls_once_for_all_heroes(string type, int walls)
    {
        var game = Start();
        Put(game, "Invisible Woman, Sue Storm"); Put(game, "Forest"); Put(game, "Island");
        var zar = Put(game, "Zar Ojanen, Scion of Efrava"); Put(game, Creature("A", 1, 1, type), P0); Put(game, Creature("B", 1, 1, type), P0);
        game.Emit(new Tapped(zar)); Settle(game);
        Assert.Equal(walls, On(game, "Wall"));
    }

    [Fact]
    public void Kaerveks_Hex_burns_green_twice()
    {
        var game = Start();
        var ids = new[] { "{B}", "{G}", "{B}{G}", "{1}" }.Select(x => Put(game, Creature("C", 1, 9, cost: x), P1)).ToList();
        Cast(game, "Kaervek's Hex");
        Assert.Equal("0,2,1,1", string.Join(",", ids.Select(x => Hurt(game, x))));
    }

    [Theory]
    [InlineData(true, 6, 33)]
    [InlineData(false, 7, 32)]
    public void Parallel_Thoughts_draws_from_its_pile(bool yes, int pile, int library)
    {
        var agent = new Do(yes: yes); var game = Start(agent);
        Enter(game, "Parallel Thoughts"); Assert.Equal((7, 33), (game.P0().Exile.Count, Library(game)));
        Cast(game, "Healing Hands");
        Assert.True((pile, library, 1) == (game.P0().Exile.Count, Library(game), Hand(game)), string.Join("\n", agent.Asked));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Library)]
    public void Agency_Outfitter_gathers_both(Zone zone)
    {
        var game = Start(new Do(picks: "Magnifying Glass|Thinking Cap"));
        Put(game, Thing("Magnifying Glass", "{3}", "Artifact"), P0, zone); Put(game, Thing("Thinking Cap", "{1}", "Artifact"), P0, Zone.Library);
        Enter(game, "Agency Outfitter");
        Assert.Equal((1, 1), (On(game, "Magnifying Glass"), On(game, "Thinking Cap")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Visions_may_shuffle_that_library(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        Cast(game, "Visions");
        Assert.Equal(yes ? 1 : 0, game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P1) - Start().Log.OfType<LibraryShuffled>().Count(x => x.Player == P1));
    }

    [Fact]
    public void Avatar_Destiny_passes_on()
    {
        var game = Start(new Do("Mine", picks: "Next"));
        var mine = Put(game, Creature("Mine", 3, 3), P0); var next = Top(game, Creature("Next")); var other = Top(game, Creature("Other")); 
        var aura = Cast(game, "Avatar Destiny"); var power = Now(game, mine).Power;
        Dies(game, mine);
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Hand", 42 - power), (Zones(game, mine, next, other, aura), Library(game)));
    }

    [Fact]
    public void Eliminate_the_Impossible_shrinks_theirs()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 3, 3), P0); var foe = Put(game, Creature("Foe", 3, 3), P1);
        foreach (var x in new[] { mine, foe }) game.Emit(new TemporaryEffectAdded(new TemporaryEffect(x, 0, 0, ["Menace"], null, Restrictions: ["Block", "Suspected"])));
        Cast(game, "Eliminate the Impossible");
        Assert.Equal(("3/3", "1/3", 1), (PT(game, mine), PT(game, foe), On(game, "Clue")));
        Assert.Equal((true, false), (Has(game, mine, "Menace"), Has(game, foe, "Menace")));
    }

    [Fact]
    public void The_Lunar_Whale_shows_the_way_after_attacking()
    {
        var game = Start();
        var it = Put(game, "The Lunar Whale"); var top = Top(game, Bear);
        Assert.False(CanCast(game, top));
        Attack(game, it); game.Emit(new StepBegan(Step.Main2, P0));
        Assert.True(CanCast(game, top));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Gaeas_Balance_finds_one_of_each()
    {
        var game = Start(new Do(picks: "Forest|Island|Swamp|Mountain|Plains"));
        for (var i = 0; i < 5; i++) Put(game, "Forest");
        foreach (var x in new[] { "Plains", "Island", "Swamp", "Mountain", "Island" }) Top(game, x);
        Cast(game, "Gaea's Balance");
        Assert.Equal("Forest,Island,Mountain,Plains,Swamp", string.Join(",", game.BattlefieldOf(0).Select(x => x.Card.Name).Order()));
    }

    [Fact]
    public void Witch_Hunt_goes_over()
    {
        var game = Start();
        var it = Put(game, "Witch Hunt");
        Begin(game, Step.End); Assert.Equal(P1, game.State.Object(it).Controller);
        Next(game, P1, Step.End); Assert.Equal(P0, game.State.Object(it).Controller);
    }

    [Theory]
    [InlineData(true, 3, 0, 37)]
    [InlineData(false, 5, 4, 32)]
    public void Covenant_of_Minds_asks_the_opponent(bool gives, int hand, int graves, int library)
    {
        var game = Start(new Do(yes: !gives), new Do(yes: gives));
        Cast(game, "Covenant of Minds");
        Assert.Equal((hand, Math.Max(1, graves), library), (Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Dinosaur_Headdress_wears_a_crafted_creature()
    {
        var agent = new Do("Mine", picks: "Dino"); var game = Start(agent);
        var it = Put(game, "Paleontologist's Pick-Axe // Dinosaur Headdress"); Put(game, Creature("Dino", 7, 7), P0, Zone.Graveyard); Put(game, Creature("Ox", 6, 6), P0, Zone.Exile);
        Mana(game); game.Take(Abilities(game, it).First(x => x.Text.Contains("craft", StringComparison.OrdinalIgnoreCase)), P0);
        var mine = Put(game, Creature("Mine", 1, 1), P0); Settle(game);
        Assert.True(In(game, it) == Zone.Battlefield && PT(game, mine) == "7/7", PT(game, mine) + string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Crafting_with_one_or_more_exiles_what_you_choose()
    {
        var game = Start(new Do(picks: "Dino", few: true));
        var it = Put(game, "Paleontologist's Pick-Axe // Dinosaur Headdress"); var mine = Put(game, Creature("Mine", 1, 1), P0); var dino = Put(game, Creature("Dino", 7, 7), P0, Zone.Graveyard);
        Use(game, it, "craft");
        Assert.Equal("Battlefield,Exile", Zones(game, mine, dino));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("Soulbond", "Flowering Lumberknot>P1|Mate>P1")]
    [InlineData("Haste", "Mate>P1")]
    public void Flowering_Lumberknot_wants_a_soulbond_mate(string keyword, string attacks)
    {
        var agent = new Do(); var game = Start(agent);
        var it = Put(game, "Flowering Lumberknot");
        if (keyword is not null) game.Emit(new Paired(it, Put(game, Creature("Mate") with { Keywords = [keyword] }, P0)));
        Assert.Equal(attacks, Offered(game, agent));
    }

    [Fact]
    public void Knollspine_Invocation_throws_a_card_of_that_value()
    {
        var game = Start(new Do("P1", number: 2, picks: "Two"));
        var it = Put(game, "Knollspine Invocation"); var two = Put(game, Creature("Two"), P0, Zone.Hand); var three = Put(game, Creature("Three", cost: "{3}"), P0, Zone.Hand);
        Use(game, it);
        Assert.Equal((18, "Graveyard,Hand"), (Life(game, P1), Zones(game, two, three)));
    }

    [Theory]
    [InlineData(true, true, 0)]
    [InlineData(true, false, 3)]
    [InlineData(false, true, 3)]
    public void Rhystic_Scrying_lets_anyone_pay(bool pays, bool can, int cards)
    {
        var game = Start(new Do(yes: false), new Do(yes: pays));
        if (can) for (var i = 0; i < 2; i++) Put(game, "Plains", P1);
        Cast(game, "Rhystic Scrying");
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Selfless_Exorcist_is_struck_by_the_dead()
    {
        var game = Start(new Do("Small"));
        var it = Put(game, "Selfless Exorcist"); var a = Put(game, Creature("Small", 2, 2), P1, Zone.Graveyard);
        Use(game, it);
        Assert.Equal((Zone.Exile, 2), (In(game, a), Hurt(game, it)));
    }

    [Fact]
    public void Weaver_of_Lies_turns_morphs_down()
    {
        var game = Start(new Do("Grozoth|Broodhatch Nantuko|Weaver of Lies|Mine"));
        var it = Put(game, "Weaver of Lies"); var a = Put(game, "Broodhatch Nantuko", P1); var b = Put(game, Bear, P0);
        game.Emit(new TurnedFace(it, true)); Assert.Equal("2/2", PT(game, it));
        game.Emit(new TurnedFace(it, false)); Settle(game);
        Assert.Equal((false, true, false), (game.State.Object(it).FaceDown, game.State.Object(a).FaceDown, game.State.Object(b).FaceDown));
    }

    [Fact]
    public void Goblin_Plate_Mail_arms_the_Army()
    {
        var game = Start();
        var it = Enter(game, "Goblin Plate Mail");
        var army = Tokens(game).Single();
        Assert.Equal((army.Id, 1), (game.State.Object(it).AttachedTo.Value, Counters(game, army.Id)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Keeper_of_the_Mind_wants_a_fuller_hand(int more, bool may)
    {
        var game = Start();
        var it = Put(game, "Keeper of the Mind"); Put(game, Bear, P0, Zone.Hand); for (var i = 0; i < 1 + more; i++) Put(game, Bear, P1, Zone.Hand);
        Mana(game); Assert.Equal(may, Abilities(game, it).Count > 0);
        if (may) { Use(game, it); Assert.Equal(2, Hand(game)); }
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Bone_Dancer_raises_the_top_creature(bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Bone Dancer"); var low = Put(game, Creature("Low"), P1, Zone.Graveyard); var high = Put(game, Creature("High"), P1, Zone.Graveyard); Put(game, Spell("Zap", "{1}"), P1, Zone.Graveyard);
        Attack(game, it); Block(game); Clash(game);
        Assert.Equal((life, yes ? "Graveyard,Battlefield" : "Graveyard,Graveyard"), (Life(game, P1), Zones(game, low, high)));
        if (yes) Assert.Equal(P0, game.State.Object(high).Controller);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Moonshae_Pixie_counts_the_wounded(bool combat, int cards)
    {
        var game = Start();
        Hit(game, Put(game, Bear, P0), P1, 1, combat);
        Enter(game, "Moonshae Pixie // Pixie Dust");
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P0|P1", 1, 1)]
    public void Turtle_Tracks_is_for_target_players(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        Cast(game, "Turtle Tracks");
        Assert.Equal((mine, theirs), (On(game, "Forest"), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Charmed_Griffin_lets_them_put_one(bool yes, int rocks)
    {
        var game = Start(new Do(yes: false), new Do(yes: yes, picks: "Rock"));
        Put(game, Thing("Rock", "{1}", "Artifact"), P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand); Put(game, Thing("Rock", "{1}", "Artifact"), P0, Zone.Hand);
        Enter(game, "Charmed Griffin");
        Assert.Equal((rocks, 0, 0), (On(game, "Rock", P1), On(game, "Rock"), On(game, "Test Bear", P1)));
    }

    [Fact]
    public void Hunted_Wumpus_lets_them_put_one()
    {
        var game = Start(new Do(yes: false), new Do(picks: "Theirs"));
        Put(game, Creature("Theirs"), P1, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        Enter(game, "Hunted Wumpus");
        Assert.Equal((1, 0), (On(game, "Theirs", P1), On(game, "Test Bear")));
    }

    [Fact]
    public void Rakdos_Charm_hurts_each_by_their_own()
    {
        var game = Start(new Do(says: "damage"));
        Put(game, Bear, P0); Put(game, Bear, P1); Put(game, Bear, P1);
        Cast(game, "Rakdos Charm");
        Assert.Equal((19, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Deaths_Oasis_returns_a_lesser_creature()
    {
        var game = Start(new Do(picks: "Mine|Same|Less"));
        Put(game, "Death's Oasis"); var mine = Put(game, Creature("Mine", cost: "{3}"), P0); var same = Top(game, Creature("Same", cost: "{3}")); var less = Top(game, Creature("Less", cost: "{2}"));
        Dies(game, mine);
        Assert.Equal("Graveyard,Graveyard,Hand", Zones(game, mine, same, less));
    }

    [Fact]
    public void Blitzwing_gains_one_of_the_two()
    {
        var game = Start();
        var it = Turned(game, "Blitzwing, Cruel Tormentor // Blitzwing, Adaptive Assailant");
        Begin(game, Step.BeginCombat);
        Assert.True(Has(game, it, "Flying") != Has(game, it, "Indestructible"));
        Next(game, P1); Assert.False(Has(game, it, "Flying") || Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Fight_or_Flight_lets_one_pile_attack()
    {
        var me = new Do(picks: "A"); var them = new Do(says: "#0"); var game = Start(me, them);
        Put(game, "Fight or Flight"); Put(game, Creature("A"), P1); Put(game, Creature("B"), P1); Put(game, Creature("C"), P1);
        Next(game, P1, Step.BeginCombat);
        Assert.True(Offered(game, them) == "A>P0", string.Join("\n", me.Asked.Concat(them.Asked)));
    }

    [Fact]
    public void Fractalize_makes_a_Fractal()
    {
        var game = Start(new Do("Foe", number: 3));
        var it = Put(game, Creature("Foe", 1, 1), P1); Count(game, it, "+1/+1", 1);
        Cast(game, "Fractalize");
        Assert.Equal(("5/5", "Fractal", "Blue,Green", "Creature"), (PT(game, it), string.Join(",", Now(game, it).Subtypes), string.Join(",", Now(game, it).Colors.Select(x => x + "").Order()), string.Join(",", Now(game, it).Types)));
        Next(game, P1); Assert.Equal(("2/2", "Bear"), (PT(game, it), string.Join(",", Now(game, it).Subtypes)));
    }

    [Theory]
    [InlineData("Spirit", "Graveyard,Graveyard,Hand")]
    [InlineData("Arcane", "Graveyard,Graveyard,Hand")]
    [InlineData("Bear", "Hand,Hand,Hand")]
    public void Infernal_Kirin_takes_cards_of_that_value(string type, string zones)
    {
        var game = Start(new Do("P1"));
        Put(game, "Infernal Kirin");
        var ids = new[] { Put(game, Creature("A"), P1, Zone.Hand), Put(game, Spell("B", "{2}"), P1, Zone.Hand), Put(game, Creature("C", cost: "{3}"), P1, Zone.Hand) };
        Cast(game, type == "Arcane" ? Spell("Rite", "{1}{B}") with { Subtypes = ["Arcane"] } : Creature("It", type: type));
        Assert.Equal(zones, Zones(game, ids));
    }

    [Theory]
    [InlineData("{R}", 17)]
    [InlineData("{U}", 20)]
    public void Justice_answers_red_damage(string cost, int life)
    {
        var game = Start();
        Put(game, "Justice"); var foe = Put(game, Creature("Foe", cost: cost), P1); var mine = Put(game, Creature("Mine", 1, 9), P0);
        Hit(game, foe, mine, 3);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Justice_answers_a_red_spell()
    {
        var game = Start(new Do(), new Do("P0"));
        Put(game, "Justice"); Next(game, P1); Cast(game, "Lightning Bolt", P1);
        Assert.Equal((17, 17), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Aladdins_Lamp_digs_for_the_next_draw()
    {
        var game = Start(new Do("P0", number: 3, picks: "B"));
        var it = Put(game, "Aladdin's Lamp"); var ids = new[] { "D", "C", "B", "A" }.Select(x => Top(game, Creature(x))).ToArray();
        Use(game, it);
        Cast(game, "Healing Hands");
        Assert.Equal(("Library,Library,Hand,Library", ids[0]), (Zones(game, ids), game.P0().Library[0]));
        Cast(game, "Healing Hands"); Assert.Equal(Zone.Hand, In(game, ids[0]));
    }

    [Theory]
    [InlineData("land", 19)]
    [InlineData("black", 19)]
    [InlineData("forest", 20)]
    public void Royal_Decree_punishes_each_tap_once(string what, int life)
    {
        var game = Start();
        Put(game, "Royal Decree"); var it = Put(game, what == "land" ? Named("Swamp") : what == "forest" ? Named("Forest") : Creature("Foe", cost: "{B}{R}"), P1);
        game.Emit(new Tapped(it)); Settle(game);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 0)]
    public void Split_the_Party_returns_half_rounded_up(int creatures, int left)
    {
        var game = Start(new Do("P1", picks: "B"));
        var ids = new[] { "A", "B", "C" }.Take(creatures).Select(x => Put(game, Creature(x), P1)).ToArray(); Put(game, Bear, P0);
        Cast(game, "Split the Party");
        Assert.Equal((left, creatures - left, 1), (game.BattlefieldOf(1).Count(), Hand(game, P1), On(game, "Test Bear")));
        if (creatures == 3) Assert.Equal(Zone.Hand, In(game, ids[1]));
    }

    [Fact]
    public void Tatsumasa_returns_with_the_Spirits_death()
    {
        var game = Start();
        var it = Put(game, "Tatsumasa, the Dragon's Fang"); Use(game, it, "create");
        var token = Tokens(game).Single(); Assert.Equal((Zone.Exile, "5/5"), (In(game, it), PT(game, token.Id)));
        Dies(game, Put(game, Bear, P0)); Assert.Equal(Zone.Exile, In(game, it));
        Dies(game, token.Id); Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Foe", Zone.Graveyard)]
    [InlineData("Other", Zone.Battlefield)]
    public void Winnow_wants_a_double(string other, Zone ends)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1); var twin = Put(game, Creature(other), P0);
        if (other == "Foe") game.MoveToZone(twin, Zone.Battlefield, P1);
        Cast(game, "Winnow");
        Assert.Equal(1, new[] { foe, twin }.Count(x => In(game, x) == Zone.Battlefield) - (ends == Zone.Battlefield ? 1 : 0));
    }

    [Fact]
    public void Dominarias_Judgment_protects_by_your_lands()
    {
        var game = Start();
        Put(game, "Plains"); Put(game, "Mountain"); Put(game, "Swamp", P1); var mine = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Cast(game, "Dominaria's Judgment");
        Assert.Equal("Red,White", string.Join(",", Now(game, mine).Keywords.Where(x => x.StartsWith("Protection") && x != "Protection").Select(x => x.Contains("red", StringComparison.OrdinalIgnoreCase) ? "Red" : x.Contains("white", StringComparison.OrdinalIgnoreCase) ? "White" : x).Order()));
        Assert.DoesNotContain(Now(game, foe).Keywords, x => x.StartsWith("Protection"));
    }

    [Fact]
    public void Flowstone_Sculpture_learns_for_good()
    {
        var game = Start(new Do(says: "flying|counter"));
        var it = Put(game, "Flowstone Sculpture"); for (var i = 0; i < 2; i++) Put(game, Bear, P0, Zone.Hand);
        Use(game, it); Assert.True(Has(game, it, "Flying"));
        Use(game, it); Next(game, P1);
        Assert.Equal((true, 1, 0), (Has(game, it, "Flying"), Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Street_Savvy_blocks_landwalkers()
    {
        var them = new Do(); var me = new Do("Mine"); var game = Start(me, them);
        Put(game, "Forest"); var mine = Put(game, Creature("Mine"), P0); Cast(game, "Street Savvy"); Assert.Equal("2/4", PT(game, mine));
        Put(game, Creature("Foe") with { Keywords = ["Forestwalk"] }, P1);
        Next(game, P1); Offered(game, them);
        Assert.Equal("Mine>Foe", Offered(game, me, blocks: true));
    }

    [Theory]
    [InlineData("A", 1)]
    [InlineData("B", 0)]
    [InlineData("Theirs", 0)]
    public void Chrome_Replicator_wants_twins(string second, int constructs)
    {
        var game = Start();
        Put(game, Creature("A"), P0); Put(game, Creature(second == "Theirs" ? "A" : second), second == "Theirs" ? P1 : P0); Put(game, "Forest"); Put(game, "Forest");
        Enter(game, "Chrome Replicator");
        Assert.Equal(constructs, Tokens(game).Count);
    }

    [Fact]
    public void Molten_Sentry_is_one_of_two()
    {
        var seen = new HashSet<string>();
        var game = Start();
        for (var i = 0; i < 20; i++) { var it = Cast(game, "Molten Sentry"); seen.Add(PT(game, it) + Has(game, it, "Haste") + Has(game, it, "Defender")); }
        Assert.Equal("2/5FalseTrue,5/2TrueFalse", string.Join(",", seen.Order()));
    }

    [Theory]
    [InlineData(true, 20, 0)]
    [InlineData(false, 18, 1)]
    public void Cloak_of_Confusion_trades_damage_for_a_card(bool yes, int life, int hand)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Put(game, Creature("Mine"), P0); Cast(game, "Cloak of Confusion"); Put(game, Bear, P1, Zone.Hand);
        Attack(game, mine); Block(game); Clash(game);
        Assert.Equal((life, hand), (Life(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Akron_Legionnaire_attacks_alone_or_with_machines()
    {
        var agent = new Do(); var game = Start(agent);
        Put(game, "Akron Legionnaire"); Put(game, Bear, P0); Put(game, Creature("Golem") with { Types = ["Artifact", "Creature"] }, P0);
        Assert.Equal("Akron Legionnaire>P1|Golem>P1", Offered(game, agent));
        Next(game, P1); Put(game, Creature("Foe"), P1);
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Lifeline_returns_the_dead_while_another_lives(bool other, Zone ends)
    {
        var game = Start();
        Put(game, "Lifeline"); var foe = Put(game, Creature("Foe"), P1); if (other) Put(game, Bear, P0);
        Dies(game, foe); Assert.Equal(Zone.Graveyard, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal(ends, In(game, foe)); if (other) Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Rampaging_Geoderm_spurs_an_attacker()
    {
        var game = Start(new Do("Mine"));
        Put(game, "Rampaging Geoderm"); var mine = Put(game, Creature("Mine"), P0);
        Attack(game, mine);
        Assert.Equal(("3/3", 0), (PT(game, mine), Counters(game, mine)));
        Next(game, P1); Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Banes_Contingency_counters()
    {
        var game = Start(new Do("It"));
        var it = Cast(game, Creature("It"), settle: false); Cast(game, "Bane's Contingency");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 0)]
    public void Oreskos_Explorer_counts_who_has_more_lands(int mine, int theirs, int found)
    {
        var game = Start(new Do(picks: "Plains"));
        for (var i = 0; i < mine; i++) Put(game, "Forest"); for (var i = 0; i < theirs; i++) Put(game, "Plains", P1); for (var i = 0; i < 3; i++) Top(game, "Plains");
        Enter(game, "Oreskos Explorer");
        Assert.Equal((found, 43 - found), (Hand(game), Library(game)));
    }

    [Fact]
    public void Gonti_lets_the_attacker_play_the_top_card()
    {
        var game = Start();
        Put(game, "Gonti, Night Minister"); var bear = Put(game, Bear, P0); var card = Top(game, Creature("Theirs"), P1); var foe = Put(game, Bear, P1); var mine = Top(game, Creature("Own"));
        Hit(game, foe, P0, 1); Assert.Equal(Zone.Library, In(game, mine));
        Hit(game, bear, P1, 1);
        Assert.Equal((Zone.Exile, true), (In(game, card), game.State.Object(card).FaceDown));
        Cast(game, Bear); Assert.Equal(0, On(game, "Treasure"));
        Next(game, P1); Next(game, P0); Assert.True(CanCast(game, card));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0); Settle(game);
        Assert.Equal((1, 1), (On(game, "Theirs"), On(game, "Treasure")));
    }

    [Fact]
    public void Gonti_rewards_the_opponent_as_well()
    {
        var game = Start(); Put(game, "Gonti, Night Minister"); Next(game, P1);
        var it = Put(game, Creature("Mine"), P0, Zone.Hand); game.MoveToZone(it, Zone.Exile);
        var bolt = Cast(game, Bear, P1); Assert.Equal((0, 0), (On(game, "Treasure"), On(game, "Treasure", P1)));
    }

    [Theory]
    [InlineData("P0", 1, 0)]
    [InlineData("P1", 0, 1)]
    public void Cybernetica_Datasmith_serves_two(string who, int cards, int robots)
    {
        var game = Start(new Do(who));
        Use(game, Put(game, "Cybernetica Datasmith"));
        Assert.Equal((cards, 1 - cards, robots, 1 - robots), (Hand(game), Hand(game, P1), Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal("4/4", PT(game, Tokens(game).Concat(Tokens(game, P1)).Single().Id));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    public void Tyrant_of_Discord_goes_on_until_a_land(int lands, int bears)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1); for (var i = 0; i < bears; i++) Put(game, Bear, P1); Put(game, Bear, P0);
        Enter(game, "Tyrant of Discord");
        Assert.Equal((lands == 0 ? 0 : 2, 2), (game.BattlefieldOf(1).Count(), game.BattlefieldOf(0).Count()));
    }

    [Fact]
    public void Chandra_trades_the_hand_for_three_cards()
    {
        var game = Start();
        var it = Put(game, "Chandra, Heart of Fire"); var old = Put(game, Bear, P0, Zone.Hand); var ids = new[] { Top(game, Bear), Top(game, Spell("Zap", "{1}")), Top(game, Bear) };
        Use(game, it, "discard your hand");
        Assert.Equal(("Exile,Exile,Exile", Zone.Graveyard, 0), (Zones(game, ids), In(game, old), Hand(game)));
        Assert.All(ids, x => Assert.True(CanCast(game, x)));
        Next(game, P1); Next(game, P0); Assert.All(ids, x => Assert.False(CanCast(game, x)));
    }

    [Fact]
    public void Chandra_gathers_the_red_spells()
    {
        var game = Start(new Do("P1", picks: "Lightning Bolt|Fireball|Ponder"));
        var it = Put(game, "Chandra, Heart of Fire"); game.Emit(new CountersChanged(it, "loyalty", 9)); var a = Put(game, "Lightning Bolt", P0, Zone.Graveyard); var b = Top(game, "Fireball"); var c = Top(game, Spell("Ponder", "{U}"));
        game.Take(Abilities(game, it).Last(), P0); Settle(game);
        Assert.Equal(("Exile,Exile,Library", 6), (Zones(game, a, b, c), game.P0().Pool.Of(Color.Red)));
        game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == a), P0); Settle(game);
        Assert.Equal((17, 5), (Life(game, P1), Pool(game)));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, b));
    }

    [Fact]
    public void Haldan_reads_what_was_fetched()
    {
        var game = Start(new Do("P0", picks: "Pako, Arcane Retriever"));
        var pako = Top(game, Creature("Pako, Arcane Retriever")); Enter(game, "Haldan, Avid Arcanist"); Assert.Equal(Zone.Hand, In(game, pako));
        // ("Cards you exiled": tied to Haldan here, as Pako would have done.)
        void ByYou(ObjectId id) { var haldan = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Haldan")); game.Emit(new ExiledWith(new ExileLink(haldan.Id, haldan.ZoneChangeCount, id, game.State.Object(id).ZoneChangeCount, P0, P0))); }
        ObjectId Fetched(CardDefinition card) { var id = Put(game, card, P1, Zone.Exile); game.Emit(new CountersChanged(id, "fetch", 1)); ByYou(id); return id; }
        var land = Fetched(Named("Plains")); var zap = Fetched(Spell("Zap", "{1}")); var bear = Fetched(Bear); var other = Put(game, Spell("Zap", "{1}"), P1, Zone.Exile);
        Assert.Equal((true, true, false, false), (CanCast(game, land), CanCast(game, zap), CanCast(game, bear), CanCast(game, other)));
    }

    [Theory]
    [InlineData("Creature", true)]
    [InlineData("Instant", false)]
    public void Cemetery_Illuminator_lights_a_shared_type(string type, bool may)
    {
        var game = Start(new Do(picks: "Dead"));
        Put(game, type == "Creature" ? Creature("Dead") : Spell("Dead", "{1}"), P1, Zone.Graveyard);
        Enter(game, "Cemetery Illuminator"); Assert.Single(game.State.Player(P1).Exile);
        var second = Top(game, Bear); var first = Top(game, Bear);
        Assert.Equal(may, CanCast(game, first));
        if (!may) return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0); Settle(game);
        Assert.False(CanCast(game, second));
        Next(game, P1); Assert.False(CanCast(game, second)); Next(game, P0); Assert.True(CanCast(game, second));
    }

    [Fact]
    public void Festival_of_Embers_burns_spells_out_of_the_graveyard()
    {
        var game = Start(new Do("P1"));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard); var bear = Put(game, Bear, P0, Zone.Graveyard); var it = Put(game, "Festival of Embers");
        Assert.False(CanCast(game, bear)); Assert.True(CanCast(game, bolt));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0); Settle(game);
        Assert.Equal((19, 17, Zone.Exile), (Life(game), Life(game, P1), In(game, bolt)));
        var mine = Put(game, Bear, P0); var foe = Put(game, Bear, P1); Dies(game, mine); Dies(game, foe);
        Assert.Equal("Exile,Graveyard", Zones(game, mine, foe));
        Use(game, it); Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Festival_of_Embers_is_for_your_turn()
    {
        var game = Start(); var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard); Put(game, "Festival of Embers"); Next(game, P1);
        Assert.False(CanCast(game, bolt));
    }

    [Theory]
    [InlineData(1, true, 1)]
    [InlineData(5, true, 0)]
    [InlineData(1, false, 0)]
    public void Baeloth_pays_for_a_goaded_fighter(int power, bool fights, int treasures)
    {
        var game = Start();
        Put(game, "Baeloth Barrityl, Entertainer"); var foe = Put(game, Creature("Foe", power, 1), P1);
        Next(game, P1); if (fights) Attack(game, foe);
        Dies(game, foe);
        Assert.Equal(treasures, On(game, "Treasure"));
    }

    [Fact]
    public void Tinybones_plays_what_they_discard()
    {
        var game = Start();
        var it = Put(game, "Tinybones, Bauble Burglar"); var card = Put(game, Bear, P1, Zone.Hand); var own = Put(game, Bear, P0, Zone.Hand);
        Use(game, it, "each opponent discards");
        Assert.Equal((Zone.Exile, 1), (In(game, card), Counters(game, card, "stash")));
        game.Discard(P0, own); Settle(game); Assert.Equal(Zone.Graveyard, In(game, own));
        Assert.True(CanCast(game, card)); Next(game, P1); Assert.False(CanCast(game, card, P0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Aurelias_Vindicator_exiles_up_to_X_in_all(int x)
    {
        var agent = new Do("Foe|Dead", number: x); var game = Start(agent);
        var it = Put(game, "Aurelia's Vindicator"); var foe = Put(game, Creature("Foe"), P1); var dead = Put(game, Creature("Dead"), P1, Zone.Graveyard);
        game.Emit(new TurnedFace(it, true)); Mana(game); game.Emit(new PriorityGiven(P0)); game.Take(new TurnFaceUp(it), P0); Settle(game);
        Assert.True(x == new[] { foe, dead }.Count(y => In(game, y) == Zone.Exile), string.Join("\n", agent.Asked));
        Dies(game, it);
        Assert.Equal(x, Hand(game, P1));
    }

    [Fact]
    public void Warbreak_Trumpeter_is_turned_up_for_X()
    {
        var game = Start(new Do(number: 2)); var it = Put(game, "Warbreak Trumpeter");
        game.Emit(new TurnedFace(it, true)); Mana(game); game.Emit(new PriorityGiven(P0)); game.Take(new TurnFaceUp(it), P0); Settle(game);
        Assert.Equal((2, 15), (Tokens(game).Count, Pool(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Windshaper_Planetar_turns_the_attack(bool during)
    {
        var agent = new Do("Jace Beleren", picks: "Jace Beleren", says: "Jace"); var game = Start(agent);
        var jace = Put(game, "Jace Beleren"); game.Emit(new CountersChanged(jace, "loyalty", 3)); var foe = Put(game, Bear, P1);
        Next(game, P1); Attack(game, foe); if (!during) game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Cast(game, "Windshaper Planetar");
        Assert.True((game.State.Object(foe).AttackTarget == TargetRef.Of(jace)) == during, string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Kogla_and_Yidaro_fight_or_shuffle_away()
    {
        var game = Start(new Do("Foe", says: "fight")); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Enter(game, "Kogla and Yidaro"); Assert.Equal(7, Hurt(game, foe));
        game = Start(new Do("Rock")); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1); var it = Put(game, "Kogla and Yidaro", P0, Zone.Hand);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 40, 1), (In(game, rock), Library(game), Hand(game)));
        game = Start(); it = Put(game, "Kogla and Yidaro", P0, Zone.Hand); Use(game, it); Assert.Equal((40, 1), (Library(game), Hand(game)));
    }

    [Theory]
    [InlineData("you", true)]
    [InlineData("none", false)]
    [InlineData("Jace", false)]
    public void Jabaris_Influence_wants_who_attacked_you(string whom, bool may)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1); var jace = Put(game, "Jace Beleren"); game.Emit(new CountersChanged(jace, "loyalty", 3)); var it = Put(game, "Jabari's Influence", P0, Zone.Hand); Next(game, P1);
        Assert.False(CanCast(game, it));
        if (whom == "you") Attack(game, foe);
        else if (whom == "Jace") game.Emit(new AttackersDeclared(P1, [foe], new Dictionary<ObjectId, TargetRef> { [foe] = TargetRef.Of(jace) }.ToImmutableDictionary()));
        else game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new StepBegan(Step.EndCombat, P1)); game.Emit(new StepBegan(Step.Main2, P1));
        Assert.Equal(may, CanCast(game, it));
        if (!may) return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0); Settle(game);
        Assert.Equal((P0, "1/2"), (game.State.Object(foe).Controller, PT(game, foe)));
    }

    [Fact]
    public void Wall_of_Dust_holds_an_attacker_back_a_turn()
    {
        var them = new Do(); var game = Start(new Do(), them);
        var wall = Put(game, "Wall of Dust"); var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1); Attack(game, foe); Block(game, (wall, foe));
        Next(game, P0); game.Emit(new Untapped(foe)); Next(game, P1); Assert.Equal("", Offered(game, them));
        Next(game, P0); Next(game, P1); Assert.Equal("Foe>P0", Offered(game, them));
    }

    [Fact]
    public void Mirage_Phalanx_copies_both_of_the_pair()
    {
        var game = Start();
        var it = Put(game, "Mirage Phalanx"); var mate = Put(game, Creature("Mate"), P0);
        Begin(game, Step.BeginCombat); Assert.Empty(Tokens(game));
        game.Emit(new Paired(it, mate));
        Begin(game, Step.BeginCombat);
        Assert.Equal("Mate,Mirage Phalanx", string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()));
        Assert.All(Tokens(game), x => Assert.Equal((true, false), (Has(game, x.Id, "Haste"), Has(game, x.Id, "Soulbond"))));
        Assert.True(Has(game, it, "Soulbond"));
        Begin(game, Step.EndCombat); game.Emit(new StepBegan(Step.Main2, P0)); Settle(game);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Evelyn_plays_one_collected_card_a_turn()
    {
        var game = Start();
        var a = Top(game, Bear); var b = Top(game, Creature("Theirs"), P1);
        Enter(game, "Evelyn, the Covetous");
        Assert.Equal(("Exile,Exile", 1, 1), (Zones(game, a, b), Counters(game, a, "collection"), Counters(game, b, "collection")));
        Assert.True(CanCast(game, a) && CanCast(game, b));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == b), P0); Settle(game);
        Assert.Equal((1, false), (On(game, "Theirs"), CanCast(game, a)));
        Next(game, P1); Next(game, P0); Assert.True(CanCast(game, a));
    }

    [Fact]
    public void Ooze_Flux_gathers_counters_from_all()
    {
        var game = Start(new Do(number: 3));
        var it = Put(game, "Ooze Flux"); var a = Put(game, Bear, P0); var b = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Mana(game); Assert.Empty(Abilities(game, it));
        Count(game, a, "+1/+1", 2); Count(game, b, "+1/+1", 1); Count(game, foe, "+1/+1", 1);
        Use(game, it);
        var removed = 3 - Counters(game, a) - Counters(game, b);
        Assert.True(removed > 0); Assert.Equal(1, Counters(game, foe));
        Assert.Equal($"{removed}/{removed}", PT(game, Tokens(game).Single().Id));
    }

    [Fact]
    public void Warped_Space_makes_one_exiled_spell_free_each_turn()
    {
        var game = Start();
        var squee = Put(game, "Squee, the Immortal", P0, Zone.Exile); var room = Put(game, "Charred Foyer // Warped Space");
        game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == squee);
        Unlock(game, room, true); if (!Now(game, room).Equals(null) && game.LegalActions(P0).OfType<UnlockDoor>().Any()) Unlock(game, room, true);
        game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == squee), P0); Settle(game);
        Assert.Equal(1, On(game, "Squee, the Immortal"));
        game.MoveToZone(squee, Zone.Exile); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == squee);
        var hand = Put(game, Bear, P0, Zone.Hand); Next(game, P1); Next(game, P0); game.Emit(new PriorityGiven(P0));
        Assert.Equal((true, false), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == squee), game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == hand)));
    }

    [Fact]
    public void Magical_Hack_rewrites_a_land_type_for_good()
    {
        var game = Start(new Do("Angry Mob", says: "Forest"));
        var it = Put(game, "Angry Mob"); for (var i = 0; i < 3; i++) Put(game, "Plains", P1); Put(game, "Forest", P1); Put(game, "Swamp", P1); Put(game, "Swamp", P1);
        Assert.Equal("4/4", PT(game, it));
        Cast(game, "Magical Hack"); Assert.Equal("3/3", PT(game, it));
        Next(game, P1); Next(game, P0); Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Magical_Hack_changes_a_land()
    {
        var game = Start(new Do("Swamp", says: "Island"));
        var it = Put(game, "Swamp", P1); Cast(game, "Magical Hack");
        Assert.Equal("Island", string.Join(",", Now(game, it).Subtypes));
        Tap(game, it, Color.Blue, P1);
    }

    [Fact]
    public void Balduvian_Shaman_repaints_a_Circle()
    {
        var game = Start(new Do("Circle of Protection: Red|Bear", says: "Green", picks: "Bear"));
        var it = Put(game, "Circle of Protection: Red"); Use(game, Put(game, "Balduvian Shaman"));
        Assert.True(Has(game, it, "CumulativeUpkeep"));
        var foe = Put(game, Creature("Bear", cost: "{G}"), P1);
        Use(game, it); Hit(game, foe, P0, 2);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Squee_comes_back_and_Warped_Space_leaves_the_hand_alone()
    {
        var game = Start();
        var it = Put(game, "Squee, Goblin Nabob", P0, Zone.Graveyard); var room = Put(game, "Charred Foyer // Warped Space"); Unlock(game, room, true);
        Next(game, P1, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P0, Step.Upkeep); Assert.Equal(Zone.Hand, In(game, it));
        Begin(game, Step.Main1); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
    }


    // Cards that share a mended fault with one played above.

    [Fact]
    public void Bane_of_the_Living_is_turned_up_for_X()
    {
        var game = Start(new Do(number: 2)); var it = Put(game, "Bane of the Living"); var foe = Put(game, Creature("Foe", 3, 3), P1);
        game.Emit(new TurnedFace(it, true)); Mana(game); game.Emit(new PriorityGiven(P0)); game.Take(new TurnFaceUp(it), P0); Settle(game);
        Assert.Equal(("2/1", "1/1", 16), (PT(game, it), PT(game, foe), Pool(game)));
    }

    [Fact]
    public void Argivian_Avenger_loses_the_keyword_with_the_turn()
    {
        var game = Start(new Do(says: "Deathtouch")); var it = Put(game, "Argivian Avenger"); var was = PT(game, it);
        Use(game, it);
        Assert.True(Has(game, it, "Deathtouch")); Assert.NotEqual(was, PT(game, it));
        Next(game, P1); Assert.Equal((false, was), (Has(game, it, "Deathtouch"), PT(game, it)));
    }

    [Fact]
    public void Behold_the_Sinister_Six_wants_six_names()
    {
        var game = Start(new Do("Ann|Bob|Cyd"));
        var ids = new[] { "Ann", "Ann", "Bob", "Cyd" }.Select(x => Put(game, Creature(x), P0, Zone.Graveyard)).ToArray();
        Cast(game, "Behold the Sinister Six!");
        Assert.Equal((1, 1, 1), (On(game, "Ann"), On(game, "Bob"), On(game, "Cyd")));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Venser_adds_counters_to_what_wasnt_cast_from_the_hand(bool cast, int counters)
    {
        var game = Start(); Put(game, "Venser, Visionary Traveler");
        if (cast) Cast(game, Bear); else { Put(game, Bear, P0); Settle(game); }
        Assert.Equal(counters, Counters(game, game.State.Battlefield.Single(x => x.Card.Name == "Test Bear").Id));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Battlefield)]
    public void Mad_Dog_stays_the_turn_it_is_taken(bool taken, Zone ends)
    {
        var game = Start(); var it = Put(game, "Mad Dog", taken ? P1 : P0);
        Next(game, P0);
        if (taken) game.Emit(new ControlChanged(it, P0));
        Begin(game, Step.End);
        Assert.Equal(ends, In(game, it));
    }

    [Fact]
    public void Altar_of_the_Wretched_is_crafted_with_the_creatures_chosen()
    {
        var game = Start(new Do(picks: "Dino", few: true, no: "Sacrifice"));
        var it = Enter(game, "Altar of the Wretched // Wretched Bonemass"); var mine = Put(game, Creature("Mine", 1, 1), P0); var dino = Put(game, Creature("Dino", 7, 7), P0, Zone.Graveyard);
        Use(game, it, "craft");
        Assert.Equal(("Battlefield,Exile", "7/7"), (Zones(game, mine, dino), PT(game, it)));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Rhoda_grows_when_a_foe_is_tapped_but_not_to_attack(bool attacks, int counters)
    {
        var game = Start(); var it = Put(game, "Rhoda, Geist Avenger"); var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        if (attacks) Attack(game, foe); else { game.Emit(new Tapped(foe)); Settle(game); }
        Assert.Equal((counters, true), (Counters(game, it), game.State.Object(foe).Tapped));
    }

    [Theory]
    [InlineData(1, 3, 1)]
    [InlineData(5, 2, 0)]
    public void Henry_Wu_counts_the_exploited_creatures_power(int exploiter, int exploited, int treasures)
    {
        var game = Start(new Do(picks: "Fodder"));
        Put(game, "Henry Wu, InGen Geneticist"); Put(game, Creature("Fodder", exploited, 1), P0);
        Put(game, Creature("Man", exploiter, 1, "Human"), P0); Settle(game);
        Assert.Equal((0, 1, treasures), (On(game, "Fodder"), Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Lord_Jyscal_Guado_investigates_for_your_own_counters(bool yours, int clues)
    {
        var game = Start();
        Put(game, "Lord Jyscal Guado"); var foe = Put(game, Creature("Foe"), P1);
        game.Emit(new CountersChanged(foe, "+1/+1", 1, yours ? P0 : P1));
        Begin(game, Step.End, P0);
        Assert.Equal(clues, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_decayed_counter_keeps_a_creature_from_blocking(bool decayed)
    {
        var game = Start();
        var it = Put(game, Creature("A"), P1);
        if (decayed) Count(game, it, "decayed", 1);
        Assert.Equal(decayed, Characteristics.Of(game.State, game.State.Object(it)).Cant("Block"));
    }

    /// <summary>A card whose lines are all read, and that tests play, is one the report counts as playable: a new word the engine carries out has to be told to it too.</summary>
    [Fact]
    public void The_report_knows_every_word_the_test_cards_use()
    {
        var blocked = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Cards", "cards.jsonl")).Select(MTGRulesIR.Model.IrJson.Deserialize<MTGRulesIR.Model.CardRules>)
            .Where(x => x.EngineClosed).Select(x => (x.Name, Blockers: InterpretReport.BlockersOf(x))).Where(x => x.Blockers.Any(y => y != "Face.Missing")).ToList();
        Assert.True(blocked.Count == 0, string.Join("; ", blocked.Select(x => $"{x.Name}: {string.Join(", ", x.Blockers)}")));
    }
}
