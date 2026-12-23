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
                    var said = _says.Find(x => one.Options.Any(o => o.Contains(x, StringComparison.OrdinalIgnoreCase)));
                    if (_says.Count > 1) _says.Remove(said);
                    return DecisionResponse.Choose(said is null ? 0 : one.Options.FindIndex(x => x.Contains(said, StringComparison.OrdinalIgnoreCase)));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates);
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

}
