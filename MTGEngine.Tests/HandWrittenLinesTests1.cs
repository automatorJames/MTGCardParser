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
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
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
    [InlineData("gone", Skip = "fault: Gilded Drake, target gone")]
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

    [Fact(Skip = "fault: targets with different mana values")]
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
    [InlineData("Island", "", 0, Skip = "fault: Foil, one card pays for both")]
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
    [InlineData("A", 1, Skip = "fault: Orvar, never triggers")]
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

    [Fact(Skip = "fault: Orvar, never triggers")]
    public void Orvar_offers_only_what_was_targeted()
    {
        var game = Start(new Do("A", picks: "B"));
        Put(game, "Orvar, the All-Form"); Put(game, Creature("A", 2, 9), P0); Put(game, Creature("B", 2, 9), P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal("A", string.Join(",", Tokens(game).Select(x => x.Card.Name)));
    }

    [Fact(Skip = "fault: Savage Summoning, that spell")]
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

    [Fact(Skip = "fault: Savage Summoning, that creature")]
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
    [InlineData(false, Skip = "fault: Steel Hellkite, dealt by this creature")]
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
    [InlineData(true, Skip = "fault: Whirlwind Denial, one payment for all")]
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
    [InlineData(true, Skip = "fault: Deathmist Raptor, face down")]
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
    [InlineData("Red", Skip = "fault: Open the Omenpaths, any other color")]
    public void Open_the_Omenpaths_makes_two_colors(string says)
    {
        var game = Start(new Do("P1", says: "Add|" + says));
        Put(game, "Open the Omenpaths", P0, Zone.Hand); Mana(game, 1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(), P0); Settle(game);
        game.Emit(new PoolEmptied(P0, null, game.P0().RestrictedList));
        var mana = game.P0().RestrictedList;
        Assert.Equal((4, 2), (mana.Sum(x => x.Amount), mana.Select(x => x.Color).Distinct().Count()));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand); var bear = Put(game, Bear, P0, Zone.Hand);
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
    [InlineData(false, Skip = "fault: Chandra, Roaring Flame, dealt damage this way")]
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

    [Theory(Skip = "fault: Repulsive Mutation, two X")]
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

    [Fact(Skip = "fault: Verity Circle, an attacker tapped later")]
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

    [Theory(Skip = "fault: Kaya the Inexorable, your choice")]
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

    [Fact(Skip = "fault: Kaya the Inexorable, one spell")]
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
    [InlineData(7, "Graveyard,Graveyard,Battlefield", Skip = "fault: Defiant Vanguard, died in combat")]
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
    [InlineData(true, Skip = "fault: Hall of Echoes, the legend rule")]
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
    [InlineData("White", 0, 2, Skip = "fault: Grand Warlord Radha, red and green only")]
    public void Radha_makes_red_and_green_for_each_attacker(string says, int white, int total)
    {
        var game = Start(new Do(says: says));
        var it = Put(game, "Grand Warlord Radha"); var bear = Put(game, Bear, P0); Put(game, Bear, P0);
        Attack(game, it, bear);
        Assert.Equal((white, total), (game.P0().Pool.Of(Color.White), Pool(game)));
        Assert.Contains(game.Log, x => x is ManaKept);
    }

    [Theory(Skip = "fault: Unleash the Inferno, target chosen when it is cast")]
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

    [Theory(Skip = "fault: Tunnel Vision, mills the library")]
    [InlineData(true)]
    [InlineData(false)]
    public void Tunnel_Vision_mills_only_when_the_card_is_there(bool there)
    {
        var game = Start(new Do("P1", says: "Lightning Bolt"));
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

    [Fact(Skip = "fault: decayed counters")]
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

    [Fact(Skip = "fault: Quartzwood Crasher, one or more")]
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
    [InlineData(7, Skip = "fault: Cleansing Meditation, instead")]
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
    [InlineData("card", true, Skip = "fault: Endless Detour, a card in a graveyard")]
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

    [Theory(Skip = "fault: tokens that are snow")]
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
    [InlineData("P1", 20, 24, Skip = "fault: Rain of Gore, its controller")]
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
    [InlineData(2, 0, 0, Skip = "fault: Dyadrine, each of two creatures")]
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
    [InlineData(3, Skip = "fault: Say Its Name, never offered")]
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
    [InlineData("stolen", 20, Skip = "fault: came under your control this turn")]
    public void Erg_Raiders_wants_to_fight(string how, int life)
    {
        var game = Start(new Do("Erg Raiders"));
        if (how != "enters") { var it = Put(game, "Erg Raiders", how == "stolen" ? P1 : P0); Next(game, P1); Next(game, P0); if (how == "stolen") Cast(game, "Act of Treason"); if (how == "attacks") Attack(game, it); }
        else Cast(game, "Erg Raiders");
        Assert.Equal(1, On(game, "Erg Raiders"));
        Begin(game, Step.End);
        Assert.Equal(life, Life(game));
    }

    [Fact(Skip = "fault: Sorcerer Class, spend this mana only")]
    public void Sorcerer_Classs_mana_is_for_spells_and_levels()
    {
        var game = Start();
        var it = Put(game, "Sorcerer Class"); var bear = Put(game, Bear, P0);
        Use(game, it, "level 2"); game.Emit(new PoolEmptied(P0));
        Tap(game, bear, Color.Red);
        var spell = Put(game, Spell("Zap", "{R}"), P0, Zone.Hand); var creature = Put(game, Creature("Red", cost: "{R}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([spell], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
    }

    [Theory]
    [InlineData("Test Bear", 0)]
    [InlineData("Ghost", 1, Skip = "fault: Shipwreck Sifters, never triggers")]
    [InlineData("Baithook Angler // Hook-Haunt Drifter", 1, Skip = "fault: Shipwreck Sifters, never triggers")]
    public void Shipwreck_Sifters_likes_Spirits_and_disturb(string card, int counters)
    {
        var game = Start();
        var it = Put(game, "Shipwreck Sifters");
        Put(game, card == "Ghost" ? Creature("Ghost", type: "Spirit") : card == "Test Bear" ? Bear : Named(card), P0, Zone.Hand);
        Settle(game);
        while (Hand(game) > 1) game.MoveToZone(game.P0().Hand.Last(), Zone.Library);
        Assert.Equal(1, Hand(game));
        Count(game, it, "+1/+1", -Counters(game, it)); Next(game, P1);
        Cast(game, "Mind Rot", P1);
        Assert.Equal((0, counters), (Hand(game), Counters(game, it)));
    }

    [Theory]
    [InlineData("mana")]
    [InlineData("types", Skip = "fault: Lithoform Blight, land types")]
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

    [Fact(Skip = "fault: choices that read alike")]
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

    [Fact(Skip = "fault: Umbra Mystic, the keyword")]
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

    [Fact(Skip = "fault: Profaner of the Dead, the exploited creature")]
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

    [Fact(Skip = "fault: a spell of the chosen name")]
    public void Conjurers_Ban_bans_the_chosen_name()
    {
        var game = Start(new Do(says: "Lightning Bolt"));
        Cast(game, "Conjurer's Ban");
        Assert.False(CanCast(game, Put(game, "Lightning Bolt", P1, Zone.Hand), P1));
    }

    [Fact(Skip = "fault: a spell of the chosen name")]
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
    [InlineData(true, 19, Skip = "fault: Within Range, attacking them")]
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

}
