using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of the Duskmourn cards that are in none of the ten curated decks, the first half. What must happen is taken from the card and the rules.</summary>
public sealed class DuskmournSetTests1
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
        game.Take(game.LegalActions(player).OfType<CastSpell>().Where(x => x.Card == id).MinBy(x => x.Alternative == -1 ? 0 : 1), player);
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
        typeof(Game).GetField("_defender", Hidden).SetValue(game, player == P0 ? P1 : P0);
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
        var ways = game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative != -1).ToList();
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

    /// <summary>Four card types in a player's graveyard: creature, artifact, land and instant.</summary>
    static List<ObjectId> Delirium(Game game, PlayerId? whose = null) =>
        [.. new[] { Creature("Dead Bear"), Thing("Dead Rock", "{1}", "Artifact"), Named("Swamp"), Thing("Dead Trick", "{1}", "Instant") }.Select(x => Put(game, x, whose ?? P0, Zone.Graveyard))];

    /// <summary>The second main phase, with this creature tapped or not.</summary>
    static void Survive(Game game, ObjectId id, bool tapped = true)
    {
        if (tapped) game.Emit(new Tapped(id));
        Begin(game, Step.Main2);
    }

    /// <summary>Casts a card's back half, or by another of its costs, from the hand.</summary>
    static ObjectId CastAs(Game game, string name, int each = 4, PlayerId? by = null)
    {
        var id = Put(game, name, by ?? P0, Zone.Hand);
        Mana(game, each, by);
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == id && x.Alternative != -1), by ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>The rooms this player is offered a door of.</summary>
    static List<ObjectId> Doors(Game game)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<UnlockDoor>().Select(x => x.Room).ToList();
    }

    static List<ObjectId> FaceUps(Game game, int each = 4)
    {
        Mana(game, each);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Select(x => x.Permanent).ToList();
    }

    static void Up(Game game, ObjectId id)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == id), P0);
        Settle(game);
    }

    static ObjectId Manifested(Game game, string name)
    {
        var id = Put(game, name, zone: Zone.Library);
        game.Manifest(id, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Settle(game);
        return id;
    }

    static List<GameObject> FaceDown(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.FaceDown && x.Controller == (of ?? P0)).ToList();

    static string Marks(Game game, ObjectId id) => string.Join(",", (game.State.Object(id).Counters ?? []).Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => x.Value + " " + x.Key));

    static string Types(Game game, ObjectId id) => string.Join(" ", Now(game, id).Types.Concat(Now(game, id).Subtypes).Order(StringComparer.Ordinal));

    static string Said(params Do[] agents) => string.Join("\n", agents.SelectMany(x => x.Asked));

    /// <summary>A Room that a tested card enters beside: cheap, both doors harmless to the plays here.</summary>
    const string Room = "Smoky Lounge // Misty Salon";

    static ObjectId Attacker(Game game, string name, int power = 2, int toughness = 2, PlayerId? of = null) => Put(game, Creature(name, power, toughness), of ?? P0);

    /// <summary>Casts a card in hand (or wherever it may be cast from) the usual way.</summary>
    static void CastIt(Game game, ObjectId id, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().Where(x => x.Card == id).MinBy(x => x.Alternative == -1 ? 0 : 1), who);
        if (settle) Settle(game);
    }

    static void Bare(Game game, PlayerId? of = null)
    {
        foreach (var card in game.State.Player(of ?? P0).Library.ToList()) game.MoveToZone(card, Zone.Exile);
    }

    static string GraveNames(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name));

    static string HandNames(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("Abandoned Campground", 20, 20, true)]
    [InlineData("Abandoned Campground", 20, 13, false)]
    [InlineData("Neglected Manor", 13, 20, false)]
    [InlineData("Neglected Manor", 14, 14, true)]
    public void Thirteen_lands_look_at_either_players_life(string name, int mine, int theirs, bool tapped)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, mine - 20, "test")); game.Emit(new LifeChanged(P1, theirs - 20, "test"));
        var it = Put(game, name, zone: Zone.Hand);
        game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == it), P0); Settle(game);
        Assert.Equal(tapped, game.State.Object(it).Tapped);
        if (tapped) return;
        Tap(game, it, name.StartsWith("Ab") ? Color.Blue : Color.Black);
        Assert.Equal(1, Pool(game));
    }

    [Fact]
    public void Balemurk_Leech_drains_for_enchantments_and_rooms_opened()
    {
        var game = Start();
        Put(game, "Balemurk Leech"); Settle(game);
        var room = Cast(game, Room); Assert.Equal(19, Life(game, P1));
        Unlock(game, room, true); Assert.Equal(18, Life(game, P1));
        Put(game, "Growing Dread", P1); Settle(game); Assert.Equal(18, Life(game, P1));
        Manifested(game, "Growing Dread"); Assert.Equal(18, Life(game, P1));
        Enter(game, "Inquisitive Glimmer"); Assert.Equal((17, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Bedhead_Beastie_finds_any_mountain()
    {
        var agent = new Do("Badlands", picks: "Badlands"); var game = Start(agent);
        var dual = Put(game, "Badlands", zone: Zone.Library); Put(game, "Mountain", zone: Zone.Library);
        var it = Put(game, "Bedhead Beastie", zone: Zone.Hand);
        Use(game, it);
        Assert.Equal("Graveyard,Hand", Zones(game, it, dual));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("Forest"));
        var foe = new Do(); game = Start(new Do(), foe); Put(game, "Bedhead Beastie"); Put(game, Creature("Lone"), P1);
        Offered(game, (Do)null ?? new Do()); Assert.True(Has(game, game.State.Battlefield.First(x => x.Card.Name == "Bedhead Beastie").Id, "Menace"));
    }

    [Theory]
    [InlineData("Snack", "Graveyard", 18)]
    [InlineData(Room, "Graveyard", 18)]
    [InlineData("none", "Battlefield", 20)]
    public void Boilerbilges_Ripper_eats_another_and_then_aims(string what, string zone, int life)
    {
        var agent = new Do(what + "|P1", yes: what != "none", few: what == "none", picks: what); var game = Start(agent);
        var food = what == Room ? Put(game, Room) : Attacker(game, "Snack");
        Put(game, "Forest"); Put(game, Bear, P1);
        var it = Cast(game, "Boilerbilges Ripper");
        Assert.True((zone, life, "Battlefield") == (In(game, food).ToString(), Life(game, P1), In(game, it).ToString()), Said(agent));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("acrifice") && (x.Contains("Ripper|") || x.Contains("Forest")));
    }

    [Fact]
    public void Clammy_Prowler_hides_another_attacker()
    {
        var agent = new Do(); var foe = new Do(); var game = Start(agent, foe);
        var it = Put(game, "Clammy Prowler"); var pal = Attacker(game, "Pal"); Attacker(game, "Home"); Attacker(game, "Wall", of: P1);
        Attack(game, it, pal);
        Assert.DoesNotContain(agent.Asked, x => x.Contains("Home") || x.Contains("Wall"));
        Assert.True("Wall>Clammy Prowler" == Offered(game, foe, true), Said(agent, foe) + string.Join(" ", game.State.Battlefield.Select(x => x.Card.Name + x.Controller + x.Attacking + string.Join("+", Now(game, x.Id).Restrictions))));
        game = Start(agent, foe); pal = Attacker(game, "Pal"); Put(game, "Clammy Prowler"); Attacker(game, "Wall", of: P1); Attack(game, pal);
        Assert.Equal("Wall>Pal", Offered(game, foe, true));
    }

    [Fact]
    public void Cult_Healer_links_life_for_the_turn()
    {
        var game = Start();
        var it = Put(game, "Cult Healer"); var room = Put(game, Room); Settle(game);
        Assert.True(Has(game, it, "Lifelink"));
        Next(game, P1); Assert.False(Has(game, it, "Lifelink"));
        Next(game, P0); Unlock(game, room, false); Assert.False(Has(game, it, "Lifelink"));
        Unlock(game, room, true); Assert.True(Has(game, it, "Lifelink"));
        Hit(game, it, P1, 3); Assert.Equal(23, Life(game));
    }

    [Theory]
    [InlineData("none", true)]
    [InlineData("glimmer", false)]
    [InlineData("mine", true)]
    [InlineData("returned", true)]
    public void Fear_of_the_Dark_fears_a_glimmer(string how, bool scary)
    {
        var game = Start();
        var it = Put(game, "Fear of the Dark");
        if (how == "glimmer") Put(game, "Inquisitive Glimmer", P1);
        if (how == "mine") Put(game, "Inquisitive Glimmer");
        if (how == "returned") Dies(game, Put(game, "Enduring Curiosity", P1));
        Settle(game); Attack(game, it);
        Assert.Equal((scary, scary), (Has(game, it, "Menace"), Has(game, it, "Deathtouch")));
        Next(game, P1); Assert.False(Has(game, it, "Menace"));
    }

    [Fact]
    public void Frantic_Strength_flashes_onto_a_creature()
    {
        var game = Start(new Do("Mine")); Next(game, P1);
        var mine = Attacker(game, "Mine");
        var it = Cast(game, "Frantic Strength");
        Assert.Equal(("4/4", true, Zone.Battlefield), (PT(game, mine), Has(game, mine, "Trample"), In(game, it)));
        Dies(game, mine); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Friendly_Teddy_gives_each_a_card()
    {
        var game = Start(); Dies(game, Put(game, "Friendly Teddy", P1)); Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Forest", 20)]
    [InlineData("Shock", 18)]
    [InlineData(Room, 18)]
    public void Grab_the_Prize_burns_for_a_nonland(string discard, int life)
    {
        var agent = new Do(discard, picks: discard); var game = Start(agent);
        var other = Put(game, discard, zone: Zone.Hand); Put(game, "Divination", zone: Zone.Hand); Put(game, "Plains", zone: Zone.Hand);
        Cast(game, "Grab the Prize");
        Assert.True((life, 4, Zone.Graveyard) == (Life(game, P1), Hand(game), In(game, other)), Said(agent));
        game = Start(); var alone = Put(game, "Grab the Prize", zone: Zone.Hand); Assert.False(CanCast(game, alone));
    }

    [Fact]
    public void Hardened_Escort_guards_another()
    {
        var agent = new Do("Home"); var game = Start(agent);
        var it = Put(game, "Hardened Escort"); var home = Attacker(game, "Home"); Attacker(game, "Foe", of: P1);
        Attack(game, it);
        Assert.Equal(("3/2", "2/4"), (PT(game, home), PT(game, it)));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("Escort") || x.Contains("Foe"));
        game.Destroy(home); Settle(game); Assert.Equal(Zone.Battlefield, In(game, home));
        Next(game, P1); Assert.Equal("2/2", PT(game, home)); game.Destroy(home); Settle(game); Assert.Equal(Zone.Graveyard, In(game, home));
    }

    [Fact]
    public void Malevolent_Chandelier_buries_cards_at_sorcery_speed()
    {
        var game = Start(new Do("Dead")); var it = Put(game, "Malevolent Chandelier");
        var dead = Put(game, Creature("Dead"), P1, Zone.Graveyard);
        Use(game, it); Assert.Equal((Zone.Library, dead, P1), (In(game, dead), game.State.Player(P1).Library.Last(), game.State.Object(dead).Owner));
        var mine = Put(game, Creature("Dead"), P0, Zone.Graveyard); Use(game, it); Assert.Equal((Zone.Library, false), (In(game, mine), game.State.Object(it).Tapped));
        Assert.Empty(Abilities(game, it)); Put(game, Creature("Dead"), P0, Zone.Graveyard); Assert.Single(Abilities(game, it));
        Next(game, P1); Mana(game); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Piranha_Fly_enters_tapped()
    {
        var game = Start(); var it = Cast(game, "Piranha Fly"); Assert.Equal((true, true), (game.State.Object(it).Tapped, Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Resurrected Cultist")]
    [InlineData("Balustrade Wurm")]
    public void Delirium_brings_it_back_once(string name)
    {
        var game = Start(); var it = Put(game, name, zone: Zone.Graveyard);
        Put(game, "Swamp", zone: Zone.Graveyard); Put(game, "Shock", zone: Zone.Graveyard);
        Mana(game); Assert.Empty(Abilities(game, it));
        Put(game, Room, zone: Zone.Graveyard); Mana(game); Assert.Single(Abilities(game, it));
        Next(game, P1); Assert.Empty(Abilities(game, it)); Next(game, P0);
        Use(game, it);
        Assert.Equal((Zone.Battlefield, "1 finality"), (In(game, it), Marks(game, it)));
        Dies(game, it); Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Balustrade_Wurm_cant_be_countered_and_hastes()
    {
        var game = Start(); var it = Cast(game, "Balustrade Wurm", settle: false); Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, true, true), (In(game, it), Has(game, it, "Haste"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Altanak_draws_when_they_aim_at_it()
    {
        var game = Start(new Do("Altanak, the Thrice-Called|Swamp"), new Do("Altanak, the Thrice-Called"));
        var it = Put(game, "Altanak, the Thrice-Called");
        Cast(game, "Giant Growth"); Assert.Equal(0, Hand(game));
        Cast(game, "Shock", P1); Assert.Equal(1, Hand(game));
        var tim = Put(game, "Prodigal Sorcerer", P1); Use(game, tim, by: P1); Assert.Equal(2, Hand(game));
        var held = Put(game, "Altanak, the Thrice-Called", zone: Zone.Hand); Assert.Empty(Abilities(game, held));
        var land = Put(game, "Swamp", zone: Zone.Graveyard); Use(game, held);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, held), In(game, land), game.State.Object(land).Tapped));
    }

    [Theory]
    [InlineData("artifact", "Exile,Battlefield", 0)]
    [InlineData("enchantment", "Battlefield,Exile", 0)]
    [InlineData("manifest", "Battlefield,Battlefield", 1)]
    public void Break_Down_the_Door_has_three_ways(string mode, string zones, int faceDown)
    {
        var agent = new Do("Mind Stone|" + Room, says: mode); var game = Start(agent);
        var rock = Put(game, "Mind Stone", P1); var room = Put(game, Room, P1); Settle(game);
        Cast(game, "Break Down the Door");
        Assert.True((zones, faceDown) == (Zones(game, rock, room), FaceDown(game).Count), Said(agent));
        if (faceDown == 1) Assert.Equal((38, "Forest,Break Down the Door"), (Library(game), GraveNames(game)));
        agent = new Do(says: "artifact"); game = Start(agent); Cast(game, "Break Down the Door");
        Assert.True(FaceDown(game).Count == 1, Said(agent));
    }

    [Fact]
    public void Diversion_Specialist_plays_the_card_this_turn_only()
    {
        var agent = new Do(Room, picks: Room); var game = Start(agent); var it = Put(game, "Diversion Specialist");
        Mana(game); Assert.Empty(Abilities(game, it));
        var room = Put(game, Room); Settle(game); var top = Top(game, "Forest"); Use(game, it);
        Assert.Equal("Graveyard,Exile", Zones(game, room, top)); Assert.True(CanCast(game, top));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Ethereal_Armor_counts_your_enchantments()
    {
        var game = Start(new Do("Foe")); var foe = Attacker(game, "Foe", of: P1);
        Put(game, "Growing Dread", P1); Cast(game, "Ethereal Armor"); Assert.Equal(("3/3", true), (PT(game, foe), Has(game, foe, "First strike") || Has(game, foe, "FirstStrike") || Now(game, foe).Keywords.Any(x => x.StartsWith("First"))));
        var room = Cast(game, Room); Unlock(game, room, true); Enter(game, "Inquisitive Glimmer"); Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Fear_of_Abduction_returns_both_cards()
    {
        var agent = new Do("Foe|Mine", picks: "Mine"); var game = Start(agent); var held = Put(game, "Fear of Abduction", zone: Zone.Hand); Assert.False(CanCast(game, held));
        var mine = Attacker(game, "Mine"); var foe = Attacker(game, "Foe", of: P1);
        Assert.True(CanCast(game, held)); CastIt(game, held);
        Assert.Equal("Battlefield,Exile,Exile", Zones(game, held, mine, foe));
        Dies(game, held); Assert.Equal(("Graveyard,Hand,Hand", P1), (Zones(game, held, mine, foe), game.State.Object(foe).Owner)); Assert.Contains(foe, game.State.Player(P1).Hand);
    }

    [Fact]
    public void Fear_of_Abduction_gone_first_keeps_the_foe_exiled()
    {
        var game = Start(new Do("Foe|Mine", picks: "Mine")); var mine = Attacker(game, "Mine"); var foe = Attacker(game, "Foe", of: P1);
        var it = Cast(game, "Fear of Abduction", settle: false); game.ResolveStack(1); game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.Equal("Graveyard,Hand,Exile", Zones(game, it, mine, foe));
    }

    [Fact]
    public void Fear_of_Exposure_taps_two()
    {
        var game = Start(new Do(picks: "One|Forest")); var it = Put(game, "Fear of Exposure", zone: Zone.Hand); var one = Attacker(game, "One");
        Assert.False(CanCast(game, it)); var land = Put(game, "Forest"); var rock = Put(game, "Mind Stone"); Attacker(game, "Foe", of: P1);
        Assert.True(CanCast(game, it)); CastIt(game, it);
        Assert.Equal((true, true, false, Zone.Battlefield), (game.State.Object(one).Tapped, game.State.Object(land).Tapped, game.State.Object(rock).Tapped, In(game, it)));
        Assert.True(Has(game, it, "Trample"));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Fear_of_Exposure_cant_tap_the_lands_that_pay(int forests, bool may)
    {
        var game = Start(); var it = Put(game, "Fear of Exposure", zone: Zone.Hand); for (var i = 0; i < forests; i++) Put(game, "Forest");
        game.Emit(new PriorityGiven(P0)); Assert.Equal(may, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it));
        if (!may) return;
        CastIt(game, it); Assert.Equal((Zone.Battlefield, 5), (In(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Divination", "Graveyard")]
    [InlineData("Carnage Tyrant", "Battlefield")]
    public void Fear_of_Impostors_counters_and_they_manifest(string spell, string zone)
    {
        var game = Start(new Do(spell)); Next(game, P1);
        var it = Cast(game, spell, P1, settle: false); var fear = Cast(game, "Fear of Impostors");
        Assert.Equal((zone, 1, 0, Zone.Battlefield), (In(game, it).ToString(), FaceDown(game, P1).Count, FaceDown(game).Count, In(game, fear)));
        Assert.Equal(0, Hand(game, P1));
    }

    [Fact]
    public void Greenhouse_gives_lands_every_color_while_open()
    {
        var game = Start(); var room = Put(game, "Greenhouse // Rickety Gazebo"); var land = Put(game, "Plains"); var theirs = Put(game, "Plains", P1);
        int Blue(PlayerId who, ObjectId from) { game.TapsForManaByHand = [who]; game.Emit(new PriorityGiven(who)); var n = game.LegalActions(who).OfType<TapForMana>().Count(x => x.Source == from && x.Color == Color.Blue); game.TapsForManaByHand = []; return n; }
        Assert.Equal(0, Blue(P0, land)); Unlock(game, room, false); Assert.Equal((1, 0), (Blue(P0, land), Blue(P1, theirs)));
        Tap(game, land, Color.Blue); Assert.True(game.State.Object(land).Tapped);
    }

    [Fact]
    public void Rickety_Gazebo_returns_two_permanents_of_the_four_milled()
    {
        var agent = new Do(picks: "Old|Bear A|" + Room); var game = Start(agent);
        var old = Put(game, Creature("Old"), P0, Zone.Graveyard);
        var spell = Top(game, "Divination"); var a = Top(game, Creature("Bear A")); var b = Top(game, Room); var c = Top(game, "Forest");
        CastAs(game, "Greenhouse // Rickety Gazebo");
        Assert.True("Graveyard,Graveyard,Hand,Hand,Graveyard" == Zones(game, old, spell, a, b, c), Said(agent));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("Old") || x.Contains("Divination"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void House_Cartographer_finds_the_next_land_if_tapped(bool tapped)
    {
        var game = Start(); var it = Put(game, "House Cartographer"); var land = Top(game, "Swamp"); var one = Top(game, "Shock"); var two = Top(game, "Divination");
        Survive(game, it, tapped);
        Assert.Equal(tapped ? "Hand,Library,Library" : "Library,Library,Library", Zones(game, land, one, two));
        if (tapped) Assert.True(game.State.Player(P0).Library.TakeLast(2).ToHashSet().SetEquals([one, two]));
    }

    [Fact]
    public void Keys_to_the_House_finds_a_basic_and_opens_or_shuts_a_door()
    {
        var agent = new Do(Room, says: "Unlock Misty", picks: "Forest"); var game = Start(agent);
        var it = Put(game, "Keys to the House"); Use(game, it, "search"); Assert.Equal((1, 39, Zone.Graveyard), (Hand(game), Library(game), In(game, it)));
        Put(game, "Balemurk Leech"); it = Put(game, "Keys to the House"); Mana(game); Assert.Single(Abilities(game, it));
        Put(game, Room, P1); Settle(game); Assert.Single(Abilities(game, it));
        var room = Cast(game, Room); Assert.Equal(19, Life(game, P1)); agent.Asked.Clear();
        Use(game, it, "lock");
        Assert.True("Smoky Lounge+Misty Salon" == string.Join("+", Game.UnlockedDoorNames(game.State.Object(room))), Said(agent));
        Assert.True((18, 1) == (Life(game, P1), Tokens(game).Count), Said(agent));
        it = Put(game, "Keys to the House"); Next(game, P1); Mana(game); Assert.Single(Abilities(game, it));
    }

    [Theory]
    [InlineData(3, "1/1", 0, 20, 20)]
    [InlineData(4, "1/1", 2, 17, 23)]
    public void Lets_Play_a_Game_plays_all_with_delirium(int types, string size, int discarded, int theirs, int mine)
    {
        var agent = new Do(says: "-1/-1|discard|lose"); var game = Start(agent); Delirium(game).Skip(types).ToList().ForEach(x => game.MoveToZone(x, Zone.Exile));
        var foe = Attacker(game, "Foe", of: P1); var own = Attacker(game, "Own"); foreach (var _ in new int[3]) Put(game, "Shock", P1, Zone.Hand);
        Cast(game, "Let's Play a Game");
        Assert.True((size, "2/2", 3 - discarded, theirs, mine) == (PT(game, foe), PT(game, own), Hand(game, P1), Life(game, P1), Life(game)), Said(agent));
        Next(game, P1); Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData(2, "0/2,0/2,2/4")]
    [InlineData(0, "2/4,2/4,2/4")]
    public void Miasma_Demon_shrinks_as_many_as_you_discard(int cards, string sizes)
    {
        var agent = new Do("A|B", picks: "Shock", yes: cards > 0); var game = Start(agent);
        ObjectId[] ids = [Attacker(game, "A", 2, 4, P1), Attacker(game, "B", 2, 4, P0), Attacker(game, "C", 2, 4, P1)];
        foreach (var _ in new int[2]) Put(game, "Shock", zone: Zone.Hand);
        Cast(game, "Miasma Demon");
        Assert.True((sizes, 2 - cards) == (string.Join(",", ids.Select(x => PT(game, x))), Hand(game)), Said(agent));
        Next(game, P1); Assert.Equal("2/4", PT(game, ids[0]));
    }

    [Fact]
    public void Miasma_Demon_takes_some_and_aims_at_fewer()
    {
        var agent = new Do("A", picks: "Shock"); var game = Start(agent); var a = Attacker(game, "A", 2, 4, P1); var b = Attacker(game, "B", 2, 4, P1);
        Put(game, "Shock", zone: Zone.Hand); Put(game, "Shock", zone: Zone.Hand); Put(game, "Divination", zone: Zone.Hand);
        Cast(game, "Miasma Demon"); Assert.True(("0/2", "2/4", "Divination") == (PT(game, a), PT(game, b), HandNames(game)), Said(agent));
        Assert.Contains(agent.Asked, x => x.Contains("[0-2]") && x.Contains("A|"));
    }

    [Fact]
    public void Nowhere_to_Run_hits_a_hexproof_creature_as_it_enters()
    {
        var agent = new Do("Sly"); var game = Start(agent); var sly = Put(game, Creature("Sly", 4, 4) with { Keywords = ["Hexproof"] }, P1); var own = Attacker(game, "Own");
        Cast(game, "Nowhere to Run"); Assert.Equal("1/1", PT(game, sly)); Assert.DoesNotContain(agent.Asked, x => x.Contains("Own"));
        Next(game, P1); Assert.Equal("4/4", PT(game, sly));
        var it = game.State.Battlefield.First(x => x.Card.Name == "Nowhere to Run").Id; Next(game, P0); Dies(game, it); var bolt = Put(game, "Shock", zone: Zone.Hand); Cast(game, "Shock"); Assert.Equal(0, Hurt(game, sly));
    }

    [Fact]
    public void Orphans_of_the_Wheat_taps_the_crowd()
    {
        var agent = new Do(picks: "A|B"); var game = Start(agent); var it = Put(game, "Orphans of the Wheat"); game.Emit(new Tapped(it));
        ObjectId[] ids = [Attacker(game, "A"), Attacker(game, "B"), Attacker(game, "C"), Attacker(game, "Foe", of: P1)]; Attack(game, it);
        Assert.True(("4/3", "True,True,False,False") == (PT(game, it), string.Join(",", ids.Select(x => game.State.Object(x).Tapped))), Said(agent));
        Assert.DoesNotContain(agent.Asked, x => x.Contains("Foe") || x.Contains("Orphans"));
        Next(game, P1); Assert.Equal("2/1", PT(game, it));
        game = Start(new Do(yes: false, few: true, picks: "none", number: 0)); it = Put(game, "Orphans of the Wheat"); Attack(game, it); Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void Paranormal_Analyst_takes_the_card_left_over()
    {
        var agent = new Do(picks: "One"); var game = Start(agent); Put(game, "Paranormal Analyst"); var old = Put(game, "Shock", zone: Zone.Graveyard);
        var two = Top(game, Creature("Two")); var one = Top(game, Creature("One")); var spell = Put(game, "Break Down the Door", zone: Zone.Hand); Mana(game);
        CastIt(game, spell);
        Assert.True("Battlefield,Hand,Graveyard" == Zones(game, one, two, old) || "Hand,Battlefield,Graveyard" == Zones(game, one, two, old), Said(agent));
        var foe = Attacker(game, "Foe", of: P1); game = Start(new Do("Foe")); Put(game, "Paranormal Analyst"); Attacker(game, "Foe", of: P1); Cast(game, "Unwanted Remake");
        Assert.Equal((0, 0, 1), (Hand(game), Hand(game, P1), FaceDown(game, P1).Count));
    }

    [Fact]
    public void Popular_Egotist_drains_for_each_sacrifice()
    {
        var game = Start(new Do(picks: "Food")); var it = Put(game, "Popular Egotist"); Mana(game); Assert.Empty(Abilities(game, it));
        Attacker(game, "Food"); Use(game, it);
        Assert.Equal((19, 21, true), (Life(game, P1), Life(game), game.State.Object(it).Tapped)); game.Destroy(it); Settle(game); Assert.Equal(Zone.Battlefield, In(game, it));
        Use(game, Put(game, "Terramorphic Expanse")); Assert.Equal((18, 22), (Life(game, P1), Life(game)));
        Use(game, Put(game, "Terramorphic Expanse", P1), by: P1); Assert.Equal(18, Life(game, P1));
        game.Sacrifice(P0, it); Settle(game); Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Razorkin_Hordecaller_calls_one_gremlin_an_attack()
    {
        var game = Start(); var it = Put(game, "Razorkin Hordecaller"); var (a, b) = (Attacker(game, "A"), Attacker(game, "B")); Attack(game, a, b);
        var gremlin = Assert.Single(Tokens(game)); Assert.Equal(("1/1", "Creature Gremlin", false, Color.Red), (PT(game, gremlin.Id), Types(game, gremlin.Id), gremlin.Attacking, Now(game, gremlin.Id).Colors.Single()));
        Next(game, P1); Attack(game, Attacker(game, "Foe", of: P1)); Assert.Single(Tokens(game)); Assert.Empty(Tokens(game, P1)); Assert.True(Has(game, it, "Haste"));
    }

    [Fact]
    public void Sawblade_Skinripper_counts_what_you_sacrificed()
    {
        var agent = new Do("P1", picks: "Food"); var game = Start(agent); Use(game, Put(game, "Terramorphic Expanse")); Use(game, Put(game, "Terramorphic Expanse", P1), by: P1);
        var it = Put(game, "Sawblade Skinripper"); Mana(game); Assert.Empty(Abilities(game, it)); Attacker(game, "Food"); Use(game, it); Assert.Equal(1, Counters(game, it));
        Begin(game, Step.End); Assert.True(18 == Life(game, P1), Said(agent));
        Next(game, P1); Attacker(game, "Food"); Use(game, it); Begin(game, Step.End, P1); Assert.Equal(18, Life(game, P1));
        Next(game, P0); agent.Asked.Clear(); Begin(game, Step.End); Assert.Equal(18, Life(game, P1)); Assert.Empty(agent.Asked);
    }

    [Fact]
    public void Skullsnap_Nuisance_surveils()
    {
        var game = Start(new Do(picks: "Forest")); Put(game, "Skullsnap Nuisance"); var room = Cast(game, Room);
        Assert.Equal(1, game.Log.OfType<Scryed>().Count(x => x.Surveil)); Unlock(game, room, true); Assert.Equal(2, game.Log.OfType<Scryed>().Count(x => x.Surveil));
    }

    [Fact]
    public void Trial_of_Agony_needs_two_of_theirs()
    {
        var me = new Do("A|B"); var them = new Do(picks: "A"); var game = Start(me, them); var it = Put(game, "Trial of Agony", zone: Zone.Hand);
        var a = Attacker(game, "A", 2, 9, P1); Attacker(game, "Mine"); Attacker(game, "Mine"); Assert.False(CanCast(game, it));
        Attacker(game, "B", 2, 9, P1); Assert.True(CanCast(game, it)); CastIt(game, it); Assert.True(5 == Hurt(game, a), Said(me, them)); Assert.DoesNotContain(me.Asked, x => x.Contains("Mine"));
        Assert.Contains(them.Asked, x => x.Contains("A|B") || x.Contains("B|A"));
    }

    [Theory]
    [InlineData("theirs", "Graveyard", 1, 0)]
    [InlineData("mine", "Graveyard", 0, 1)]
    [InlineData("tough", "Battlefield", 1, 0)]
    public void Unwanted_Remake_lets_its_controller_manifest(string how, string zone, int theirs, int mine)
    {
        var game = Start(new Do("It")); var it = Put(game, Creature("It") with { Keywords = how == "tough" ? ["Indestructible"] : [] }, how == "mine" ? P0 : P1);
        Cast(game, "Unwanted Remake"); Assert.Equal((zone, theirs, mine), (In(game, it).ToString(), FaceDown(game, P1).Count, FaceDown(game).Count));
    }

    [Fact]
    public void Valgavoths_Faithful_isnt_her_own_target()
    {
        var game = Start(new Do("Big")); var it = Put(game, "Valgavoth's Faithful"); Mana(game); Assert.Empty(Abilities(game, it));
        var big = Put(game, Creature("Big", 9, 9), P0, Zone.Graveyard); Next(game, P1); Mana(game); Assert.Empty(Abilities(game, it)); Next(game, P0); Use(game, it);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, big));
    }

    [Fact]
    public void Central_Elevator_finds_a_room_with_another_name()
    {
        const string elevator = "Central Elevator // Promising Stairs";
        var agent = new Do(picks: elevator + "|" + Room + "|Glassworks // Shattered Yard"); var game = Start(agent);
        var same = Put(game, elevator, zone: Zone.Library); var other = Put(game, Room, zone: Zone.Library); var third = Put(game, "Glassworks // Shattered Yard", zone: Zone.Library); Put(game, "Glimmerlight", zone: Zone.Library);
        Cast(game, Room); Cast(game, elevator);
        Assert.True("Library,Library,Hand" == Zones(game, same, other, third), Said(agent)); Assert.DoesNotContain(agent.Asked, x => x.Contains("Glimmerlight") || x.Contains(elevator + "|"));
    }

    [Fact]
    public void Central_Elevator_shut_has_no_name()
    {
        var game = Start(new Do(picks: Room)); Put(game, Room); var other = Put(game, Room, zone: Zone.Library); Cast(game, "Central Elevator // Promising Stairs"); Assert.Equal(Zone.Hand, In(game, other));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Promising_Stairs_counts_open_doors_by_name(int others, bool wins)
    {
        // Two copies count once; a shut door doesn't count.
        var game = Start(); var names = new[] { "Smoky Lounge // Misty Salon", "Glassworks // Shattered Yard", "Underwater Tunnel // Slimy Aquarium", "Greenhouse // Rickety Gazebo" };
        void Both(string name) { game.Emit(new ChoiceRecorded(Put(game, name), "Doors", "Both")); }
        Both(names[0]); foreach (var x in names.Take(others)) Both(x); Put(game, "Charred Foyer // Warped Space");
        CastAs(game, "Central Elevator // Promising Stairs"); if (others == 4) Dies(game, game.State.Battlefield.First(x => x.Card.Name == names[1]).Id);
        Begin(game, Step.Upkeep); Assert.Null(game.State.Winner);
        if (!wins) return;
        Begin(game, Step.Main1); Cast(game, "Glassworks // Shattered Yard"); Begin(game, Step.Upkeep); Assert.True(P0 == game.State.Winner, string.Join("|", game.State.Battlefield.Select(x => string.Join("+", Game.UnlockedDoorNames(x)))));
    }

    [Fact]
    public void Cursed_Recording_copies_the_next_and_blows_at_seven()
    {
        var agent = new Do("P1"); var game = Start(agent); var it = Put(game, "Cursed Recording"); Use(game, it);
        Cast(game, Bear); Assert.Equal(0, Counters(game, it, "time")); Cast(game, "Shock", P1); Assert.Equal(0, Counters(game, it, "time"));
        var life = Life(game, P1); Cast(game, "Shock"); Assert.Equal((life - 4, 1), (Life(game, P1), Counters(game, it, "time")));
        Cast(game, "Shock"); Assert.Equal(life - 6, Life(game, P1));
        game.Emit(new Untapped(it)); Use(game, it); Next(game, P1); Next(game, P0); Cast(game, "Shock"); Assert.Equal(life - 8, Life(game, P1));
        Count(game, it, "time", 3); Assert.Equal(6, Counters(game, it, "time")); var mine = Life(game); Cast(game, "Divination"); Assert.True((0, mine - 20) == (Counters(game, it, "time"), Life(game)), Marks(game, it) + Life(game) + GraveNames(game) + HandNames(game) + Said(agent));
    }

    [Fact]
    public void Demonic_Counsel_finds_one_card_only()
    {
        var agent = new Do(picks: "Shock"); var game = Start(agent); Put(game, "Shock", zone: Zone.Library); Put(game, "Miasma Demon", zone: Zone.Library); Delirium(game); Cast(game, "Demonic Counsel");
        Assert.Equal("Shock", HandNames(game));
        game = Start(agent = new Do(picks: "Shock")); Put(game, "Shock", zone: Zone.Library); Put(game, "Miasma Demon", zone: Zone.Library); Cast(game, "Demonic Counsel"); Assert.Equal("Miasma Demon", HandNames(game));
    }

    [Theory]
    [InlineData("Enduring Curiosity")]
    [InlineData("Enduring Tenacity")]
    public void Enduring_glimmers_come_back_as_enchantments(string name)
    {
        var game = Start(new Do("P1")); var it = Put(game, name); var bear = Put(game, Bear, P0); var other = Put(game, Bear, P0); Settle(game);
        game.Emit(new ControlChanged(it, P1)); Settle(game); Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0, "Enchantment"), (In(game, it), game.State.Object(it).Controller, Types(game, it)));
        Hit(game, bear, P1, 2); Hit(game, other, P1, 2, combat: false);
        Assert.Equal(name.EndsWith("ty") && name.Contains("Cur") ? 1 : 0, Hand(game));
        game.Emit(new LifeChanged(P0, 3, "gain")); Settle(game); Assert.Equal(name.Contains("Ten") ? 13 : 16, Life(game, P1));
        Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Entity_Tracker_draws_by_flash_and_door()
    {
        var game = Start(); Next(game, P1); Cast(game, "Entity Tracker"); Assert.Equal(1, On(game, "Entity Tracker")); Next(game, P0); var hand = Hand(game);
        var room = Cast(game, Room); Assert.Equal(hand + 1, Hand(game)); Unlock(game, room, true); Assert.Equal(hand + 2, Hand(game));
    }

    [Theory]
    [InlineData("Floodfarm Verge", "Island", Color.White, Color.Blue)]
    [InlineData("Floodfarm Verge", "Tundra", Color.White, Color.Blue)]
    [InlineData("Gloomlake Verge", "Swamp", Color.Blue, Color.Black)]
    [InlineData("Thornspire Verge", "Mountain", Color.Red, Color.Green)]
    public void Verges_want_a_basic_type_of_yours(string name, string land, Color always, Color then)
    {
        var game = Start(); var it = Put(game, name); Put(game, land, P1); Put(game, "Meandering River");
        string Of() { game.TapsForManaByHand = [P0]; game.Emit(new PriorityGiven(P0)); var s = string.Join(",", game.LegalActions(P0).OfType<TapForMana>().Where(x => x.Source == it).Select(x => x.Color).Distinct()); game.TapsForManaByHand = []; return s; }
        Assert.Equal(always.ToString(), Of()); Put(game, land); Assert.Equal($"{always},{then}", Of());
    }

    [Theory]
    [InlineData("Floodfarm Verge", "{U}", "Plains", true)]
    [InlineData("Floodfarm Verge", "{U}", "Forest", false)]
    public void A_verge_pays_only_when_it_may(string name, string cost, string land, bool may)
    {
        var game = Start(); Put(game, name); Put(game, land); var spell = Put(game, Creature("Blue", cost: cost), P0, Zone.Hand); game.Emit(new PriorityGiven(P0));
        Assert.Equal(may, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Fact]
    public void Hedge_Shredder_plants_the_lands_it_mills()
    {
        var game = Start(new Do(picks: "One")); var it = Put(game, "Hedge Shredder"); var crew = Attacker(game, "Crew"); Mana(game); Use(game, it); Assert.Equal((true, "5/5"), (Now(game, it).IsCreature, PT(game, it)));
        var spell = Top(game, "Shock"); var land = Top(game, "Swamp"); Attack(game, it); Assert.Equal(("Graveyard,Battlefield", true), (Zones(game, spell, land), game.State.Object(land).Tapped));
        var held = Put(game, "Swamp", zone: Zone.Hand); game.MoveToZone(held, Zone.Graveyard); Settle(game); Assert.Equal(Zone.Graveyard, In(game, held));
        var theirs = Top(game, "Swamp", P1); game.MoveToZone(theirs, Zone.Graveyard); Settle(game); Assert.Equal(Zone.Graveyard, In(game, theirs));
        
    }

    [Theory]
    [InlineData(Room, true)]
    [InlineData("Swamp", true)]
    [InlineData("Shock", false)]
    public void Kona_brings_a_permanent(string card, bool comes)
    {
        var game = Start(new Do(picks: card)); var it = Put(game, "Kona, Rescue Beastie"); var held = Put(game, card, zone: Zone.Hand); Survive(game, it);
        Assert.Equal(comes ? Zone.Battlefield : Zone.Hand, In(game, held)); if (card == Room) Assert.Empty(Game.UnlockedDoorNames(game.State.Object(held)));
        game = Start(new Do(picks: card)); it = Put(game, "Kona, Rescue Beastie"); held = Put(game, card, zone: Zone.Hand); Survive(game, it, false); Assert.Equal(Zone.Hand, In(game, held));
    }

    [Fact]
    public void Leyline_of_Mutation_casts_for_one_of_each()
    {
        var game = Start(); Put(game, "Leyline of Mutation"); var big = Put(game, Creature("Big", 9, 9, cost: "{9}{G}{G}"), P0, Zone.Hand); var theirs = Put(game, Creature("Big", 9, 9, cost: "{9}{G}{G}"), P1, Zone.Hand);
        Mana(game, 1); Mana(game, 1, P1); Assert.Equal(0, Otherwise(game, theirs, by: P1)); Assert.Equal(1, Otherwise(game, big, true)); Assert.Equal((Zone.Battlefield, 0), (In(game, big), Pool(game)));
        var room = Put(game, "Restricted Office // Lecture Hall", zone: Zone.Hand); Mana(game, 1); game.Emit(new PriorityGiven(P0)); Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == room);
        game = Start(new Do("P1")); Put(game, "Leyline of Mutation"); var x = Put(game, "Fireball", zone: Zone.Hand); Mana(game, 1); game.Emit(new PriorityGiven(P0)); var ways = game.LegalActions(P0).OfType<CastSpell>().Where(c => c.Card == x && c.Alternative >= 0).ToList(); Assert.All(ways, w => Assert.Equal(0, w.MaxX));
    }

    [Theory]
    [InlineData("Leyline of Mutation")]
    [InlineData("Leyline of Transformation")]
    public void Leylines_begin_the_game_in_play(string name)
    {
        var agent = new Do(says: "Goblin"); var game = GameExtensions.Started(Cards.DeckOf("A", (Named(name), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), agent, new Do(), 7);
        Assert.True(On(game, name) >= 1, Said(agent) + game.State.Player(P0).Hand.Count); if (name.EndsWith("Transformation")) Assert.Contains(agent.Asked, x => x.Contains("type", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Leyline_of_Transformation_types_your_creatures_everywhere()
    {
        var agent = new Do(says: "Demon", picks: "Beast"); var game = Start(agent); Put(game, "Miasma Demon", P1); Settle(game); Cast(game, "Leyline of Transformation"); var bear = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Assert.True(("Bear Creature Demon", "Bear Creature") == (Types(game, bear), Types(game, foe)), Said(agent));
        Put(game, Creature("Beast"), P0, Zone.Library); Cast(game, "Demonic Counsel"); Assert.Equal("Beast", HandNames(game));
        var annex = Cast(game, "Unholy Annex // Ritual Chamber"); Begin(game, Step.End); Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        var hidden = Manifested(game, "Shock"); Assert.Equal("Creature Demon", Types(game, hidden));
    }

    [Fact]
    public void Marina_Vendrell_takes_the_enchantments()
    {
        var game = Start(); var deep = Top(game, "Growing Dread"); Top(game, "Shock"); Top(game, "Shock"); Top(game, "Forest"); var bear = Top(game, Bear); var a = Top(game, Room); var b = Top(game, "Enduring Curiosity"); var c = Top(game, "Mind Stone");
        Cast(game, "Marina Vendrell"); Assert.Equal("Library,Library,Hand,Hand,Library", Zones(game, deep, bear, a, b, c)); Assert.Equal((deep, 2), (game.State.Player(P0).Library[0], Hand(game)));
    }

    [Fact]
    public void Marvin_mimics_other_creatures()
    {
        var game = Start(new Do("P1|Dead", picks: "Dead")); var it = Put(game, "Marvin, Murderous Mimic"); Assert.Empty(Abilities(game, it));
        Put(game, "Prodigal Sorcerer", P1); Assert.Empty(Abilities(game, it)); var tim = Put(game, "Prodigal Sorcerer"); Put(game, "Mind Stone"); Assert.Single(Abilities(game, it));
        Use(game, it); Assert.Equal((19, true, false), (Life(game, P1), game.State.Object(it).Tapped, game.State.Object(tim).Tapped));
        game.Emit(new Untapped(it)); Dies(game, tim); Assert.Empty(Abilities(game, it));
        var elf = Put(game, "Llanowar Elves"); Tap(game, it, Color.Green); Assert.Equal((1, true), (Pool(game) > 0 ? 1 : 0, game.State.Object(it).Tapped));
        game.Emit(new Untapped(it)); Put(game, "Valgavoth's Faithful"); var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); Use(game, it, "return"); Assert.Equal("Graveyard,Battlefield", Zones(game, it, dead));
    }

    [Theory]
    [InlineData(4, 1, "2,0")]
    [InlineData(4, 2, "1,1")]
    [InlineData(6, 1, "6,0")]
    [InlineData(3, 1, "0,0")]
    public void Omnivorous_Flytrap_distributes_and_doubles(int types, int targets, string counters)
    {
        var agent = new Do(targets == 1 ? "A" : "A|B"); var game = Start(agent); Delirium(game).Skip(types).ToList().ForEach(x => game.MoveToZone(x, Zone.Exile));
        if (types == 6) { Put(game, "Growing Dread", zone: Zone.Graveyard); Put(game, "Divination", zone: Zone.Graveyard); }
        var (a, b) = (Attacker(game, "A"), Attacker(game, "B")); if (types == 6) Count(game, a, "+1/+1", 1);
        Cast(game, "Omnivorous Flytrap"); Assert.True(counters == $"{Counters(game, a)},{Counters(game, b)}", Said(agent));
        if (types == 4) { Attack(game, game.State.Battlefield.First(x => x.Card.Name == "Omnivorous Flytrap").Id); Assert.Equal(4, Counters(game, a) + Counters(game, b)); }
    }

    [Fact]
    public void Razorkin_Needlehead_punishes_draws()
    {
        var game = Start(); var it = Put(game, "Razorkin Needlehead"); bool First() => Now(game, it).Keywords.Any(x => x.StartsWith("First", StringComparison.OrdinalIgnoreCase));
        Assert.True(First()); Cast(game, "Divination"); Next(game, P1); Cast(game, "Divination", P1); Assert.Equal((2, 18, 20), (Hand(game, P1), Life(game, P1), Life(game))); Next(game, P1); Assert.False(First());
    }

    [Fact]
    public void Restricted_Office_clears_and_Lecture_Hall_guards()
    {
        var foe = new Do("Mine|Restricted Office // Lecture Hall"); var game = Start(new Do(), foe); ObjectId[] ids = [Attacker(game, "Mine"), Attacker(game, "BigMine", 3, 1), Attacker(game, "Foe", 4, 4, P1), Attacker(game, "Small", 2, 9, P1)];
        var room = Cast(game, "Restricted Office // Lecture Hall"); Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, ids)); Assert.False(Has(game, ids[0], "Hexproof"));
        Unlock(game, room, true); var land = Put(game, "Forest"); Assert.Equal((true, true, false, false), (Has(game, ids[0], "Hexproof"), Has(game, land, "Hexproof"), Has(game, room, "Hexproof"), Has(game, ids[3], "Hexproof")));
    }

    [Theory]
    [InlineData("destroy all tapped", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("untapped", "Battlefield,Battlefield,Graveyard,Graveyard")]
    public void Split_Up_splits(string mode, string zones)
    {
        var agent = new Do(says: mode); var game = Start(agent); ObjectId[] ids = [Attacker(game, "A"), Attacker(game, "B", of: P1), Attacker(game, "C"), Attacker(game, "D", of: P1)]; game.Emit(new Tapped(ids[0])); game.Emit(new Tapped(ids[1]));
        Cast(game, "Split Up"); Assert.True(zones == Zones(game, ids), Said(agent));
    }

    [Fact]
    public void The_Mindskinner_mills_instead_of_hurting()
    {
        var foe = new Do(); var game = Start(new Do("P1"), foe); var it = Put(game, "The Mindskinner"); var wall = Attacker(game, "Wall", of: P1); var link = Put(game, Creature("Link") with { Keywords = ["Lifelink"] }, P0);
        Attack(game, it); Assert.Equal("", Offered(game, foe, true)); Clash(game); Assert.Equal((20, 30), (Life(game, P1), Library(game, P1)));
        Cast(game, "Shock"); Assert.Equal((20, 28), (Life(game, P1), Library(game, P1))); Hit(game, link, P1, 2); Assert.Equal((20, 20, 26), (Life(game), Life(game, P1), Library(game, P1)));
        Hit(game, link, wall, 1); Assert.Equal(1, Hurt(game, wall)); Hit(game, wall, P1, 3); Hit(game, wall, P0, 3); Assert.Equal((17, 18), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Unholy_Annex_wants_a_demon()
    {
        var game = Start(); var room = Cast(game, "Unholy Annex // Ritual Chamber"); Begin(game, Step.End); Assert.Equal((1, 18, 20), (Hand(game), Life(game), Life(game, P1)));
        Put(game, "Miasma Demon", P1); Settle(game); Begin(game, Step.Main1); Unlock(game, room, true); var demon = Assert.Single(Tokens(game)); Assert.Equal(("6/6", true, Color.Black), (PT(game, demon.Id), Has(game, demon.Id, "Flying"), Now(game, demon.Id).Colors.Single()));
        Begin(game, Step.End); Assert.Equal((2, 20, 18), (Hand(game), Life(game), Life(game, P1))); Dies(game, demon.Id); Put(game, "Changeling Outcast"); Begin(game, Step.End); Assert.Equal((3, 22, 16), (Hand(game), Life(game), Life(game, P1)));
        Next(game, P1, Step.End); Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Unstoppable_Slasher_halves_and_returns()
    {
        var game = Start(); var it = Put(game, "Unstoppable Slasher"); Attack(game, it); Clash(game); Assert.Equal(9, Life(game, P1)); Hit(game, it, P1, 2, false); Assert.Equal(7, Life(game, P1));
        game.Emit(new ControlChanged(it, P1)); Dies(game, it); Assert.Equal((Zone.Battlefield, P0, true, "2 stun"), (In(game, it), game.State.Object(it).Controller, game.State.Object(it).Tapped, Marks(game, it))); Assert.True(Has(game, it, "Deathtouch"));
        Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, "4/4,4/4")]
    [InlineData(0, "")]
    public void Valgavoths_Onslaught_manifests_x_times(int x, string sizes)
    {
        var game = Start(new Do(number: x)); Cast(game, "Valgavoth's Onslaught"); Assert.Equal((sizes, x), (string.Join(",", FaceDown(game).Select(c => PT(game, c.Id))), game.State.Player(P0).Graveyard.Count(c => game.State.Object(c).Card.Name == "Forest")));
    }

    [Fact]
    public void Waltz_of_Rage_pays_for_your_dead_until_your_next_turn_ends()
    {
        var game = Start(new Do("Big")); var big = Attacker(game, "Big", 5, 5); var small = Attacker(game, "Small"); var foe = Attacker(game, "Foe", 2, 6, P1); var weak = Attacker(game, "Weak", of: P1); var top = Top(game, "Shock");
        Cast(game, "Waltz of Rage"); Assert.Equal(("Battlefield,Graveyard,Battlefield,Graveyard,Exile", 5, 0, 40), (Zones(game, big, small, foe, weak, top), Hurt(game, foe), Hurt(game, big), Library(game)));
        Assert.True(CanCast(game, top)); Next(game, P1); Assert.True(CanCast(game, top)); Dies(game, big); Assert.Equal(40, Library(game)); Next(game, P0); Assert.True(CanCast(game, top)); Next(game, P1); Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Zimone_makes_Primo_by_lands()
    {
        var game = Start(); Put(game, "Zimone, All-Questioning"); foreach (var _ in new int[5]) Put(game, "Forest"); Begin(game, Step.End); var primo = Assert.Single(Tokens(game)); Assert.Equal(("5/5", "Creature Fractal", "Primo, the Indivisible", 2, 5), (PT(game, primo.Id), Types(game, primo.Id), primo.Card.Name, Now(game, primo.Id).Colors.Count, Counters(game, primo.Id)));
        Assert.Contains("Legendary", primo.Card.Supertypes);
    }

    [Fact]
    public void Charred_Foyer_and_Warped_Space_together()
    {
        var game = Start(); var room = Cast(game, "Charred Foyer // Warped Space"); game.Emit(new PoolEmptied(P0)); var top = Top(game, Creature("Big", 9, 9, cost: "{9}")); Next(game, P0, Step.Upkeep); Assert.Equal(Zone.Exile, In(game, top)); Begin(game, Step.Main1);
        game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == top); Unlock(game, room, true); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        CastIt(game, top); Assert.Equal(Zone.Battlefield, In(game, top)); var land = Top(game, "Swamp"); Next(game, P0, Step.Upkeep); Assert.Equal(Zone.Exile, In(game, land)); Begin(game, Step.Main1); Assert.True(CanCast(game, land)); Next(game, P1); Next(game, P0); Assert.False(CanCast(game, land));
    }

    [Fact]
    public void Funeral_Room_and_Awakening_Hall()
    {
        var game = Start(); var room = Cast(game, "Funeral Room // Awakening Hall"); var a = Attacker(game, "A"); var foe = Attacker(game, "Foe", of: P1); Dies(game, a); Dies(game, foe); Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        var b = Put(game, Creature("B"), P0, Zone.Graveyard); var rock = Put(game, "Mind Stone", zone: Zone.Graveyard); var cur = Put(game, "Enduring Curiosity", zone: Zone.Graveyard); foreach (var _ in new int[2]) Mana(game); Unlock(game, room, true);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Graveyard,Battlefield", Zones(game, a, foe, b, rock, cur));
    }

    [Theory]
    [InlineData(true, 20, "Battlefield", "Graveyard", 17, 17)]
    [InlineData(false, 20, "Graveyard", "Battlefield", 20, 20)]
    [InlineData(true, 2, "Graveyard", "Battlefield", 2, 2)]
    public void Meathook_Massacre_II_sells_the_dead(bool pay, int life, string mineGoes, string foeGoes, int mine, int theirs)
    {
        var me = new Do(yes: pay); var them = new Do(yes: pay); var game = Start(me, them); game.Emit(new LifeChanged(P0, life - 20, "test")); game.Emit(new LifeChanged(P1, life - 20, "test")); Put(game, "Meathook Massacre II"); Settle(game);
        var a = Attacker(game, "A"); var foe = Attacker(game, "Foe", of: P1); Dies(game, a); Dies(game, foe);
        Assert.True((mineGoes, foeGoes, mine, theirs) == (In(game, a).ToString(), In(game, foe).ToString(), Life(game), Life(game, P1)), Said(me) + "\n--\n" + Said(them) + (In(game, a), In(game, foe), Life(game), Life(game, P1)));
        if (foeGoes == "Battlefield") { Assert.Equal((P0, "1 finality"), (game.State.Object(foe).Controller, Marks(game, foe))); Dies(game, foe); Assert.Equal(Zone.Exile, In(game, foe)); }
        else { Assert.Equal((P0, "1 finality"), (game.State.Object(a).Controller, Marks(game, a))); }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Meathook_Massacre_II_sacrifices_x_each(int x)
    {
        var me = new Do(picks: "B|C", number: x, no: "3 life"); var them = new Do(no: "3 life", yes: false); var game = Start(me, them); foreach (var n in new[] { "A", "B", "C" }) { Attacker(game, n); } Attacker(game, "X", of: P1); Attacker(game, "Y", of: P1); Attacker(game, "Z", of: P1);
        Mana(game, 8); Cast(game, "Meathook Massacre II"); Assert.True((x == 2 ? "A" : "A,B,C") == string.Join(",", game.State.Battlefield.Where(c => c.Owner == P0 && c.Card.Types.Contains("Creature")).Select(c => c.Card.Name).Order()), Said(me));
        Assert.Equal((x == 2 ? 2 : 0, x == 2 ? 1 : 3), (game.State.Battlefield.Count(c => c.Owner == P1 && c.Controller == P0), game.State.Battlefield.Count(c => c.Controller == P1)));
    }

    [Fact]
    public void Overlord_of_the_Balemurk_impends_and_digs()
    {
        var agent = new Do(picks: "Old|Dead"); var game = Start(agent); var old = Put(game, Creature("Old"), P0, Zone.Graveyard); Put(game, Creature("Ava", type: "Avatar"), P0, Zone.Graveyard); Put(game, "Shock", zone: Zone.Graveyard); var it = CastAs(game, "Overlord of the Balemurk");
        Assert.Equal((false, "5 time", 36, Zone.Hand), (Now(game, it).IsCreature, Marks(game, it), Library(game), In(game, old))); Assert.DoesNotContain(agent.Asked, x => x.Contains("Ava") || x.Contains("Shock"));
        for (var i = 5; i > 0; i--) { Next(game, P1, Step.End); Assert.Equal(i, Counters(game, it, "time")); Assert.False(Now(game, it).IsCreature); Next(game, P0, Step.End); }
        Assert.Equal((true, "5/5", 36), (Now(game, it).IsCreature, PT(game, it), Library(game))); Next(game, P0); Attack(game, it); Assert.Equal(32, Library(game));
        game = Start(new Do(yes: false, few: true, picks: "none")); old = Put(game, Creature("Old"), P0, Zone.Graveyard); it = Cast(game, "Overlord of the Balemurk"); Assert.True(Now(game, it).IsCreature); Assert.Equal((Zone.Graveyard, ""), (In(game, old), Marks(game, it)));
    }

    [Theory]
    [InlineData(false, 2, "2,2,0", 18)]
    [InlineData(true, 2, "4,4,0", 16)]
    [InlineData(true, 0, "0,0,0", 16)]
    public void The_Rollercrusher_Ride_rides(bool delirium, int x, string hurt, int life)
    {
        var agent = new Do("A|B|P1", number: x); var game = Start(agent); if (delirium) Delirium(game); ObjectId[] ids = [Attacker(game, "A", 2, 9, P1), Attacker(game, "B", 2, 9, P1), Attacker(game, "C", 2, 9, P1)];
        var it = Cast(game, "The Rollercrusher Ride"); Assert.True(hurt == string.Join(",", ids.Select(c => Hurt(game, c))), Said(agent)); Hit(game, it, P1, 2, false); Assert.Equal(life, Life(game, P1));
        Hit(game, ids[0], P1, 2, false); Assert.Equal(life - 2, Life(game, P1)); Hit(game, Attacker(game, "Mine"), P1, 2, true); Assert.Equal(life - 4, Life(game, P1)); Hit(game, it, P0, 1, false); Assert.Equal(delirium ? 18 : 19, Life(game));
    }

    [Fact]
    public void Tyvar_the_Pummeler_taps_friends_and_pumps_once()
    {
        var game = Start(new Do(picks: "Big")); var it = Put(game, "Tyvar, the Pummeler"); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("indestructible", StringComparison.OrdinalIgnoreCase));
        var big = new ObjectId(game.State.NextObjectId); game.Emit(new ObjectCreated(new GameObject(big, Creature("Big", 5, 5), P0, P0, Zone.Hand))); game.MoveToZone(big, Zone.Battlefield, P0); Attacker(game, "Huge", 9, 9, P1);
        Use(game, it, "indestructible"); Assert.Equal((true, true, true), (game.State.Object(big).Tapped, game.State.Object(it).Tapped, Has(game, it, "Indestructible")));
        Use(game, it, "+x/+x"); Assert.Equal(("8/8", "10/10"), (PT(game, it), PT(game, big))); var late = Attacker(game, "Late"); Dies(game, big); Assert.Equal(("8/8", "2/2"), (PT(game, it), PT(game, late))); Next(game, P1); Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Walk_In_Closet_plays_one_land_a_turn()
    {
        var game = Start(); var a = Put(game, "Swamp", zone: Zone.Graveyard); var b = Put(game, "Swamp", zone: Zone.Graveyard); Assert.False(CanCast(game, a)); Cast(game, "Walk-In Closet // Forgotten Cellar"); Assert.True(CanCast(game, a));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == a), P0); Settle(game); Assert.Equal((Zone.Battlefield, false), (In(game, a), CanCast(game, b))); Next(game, P1); Assert.False(CanCast(game, b)); Next(game, P0); Assert.True(CanCast(game, b));
    }

    [Fact]
    public void Forgotten_Cellar_with_the_sets_own_cards()
    {
        var game = Start(new Do("P1")); var it = CastAs(game, "Walk-In Closet // Forgotten Cellar"); var land = Put(game, "Swamp", zone: Zone.Graveyard); game.MoveToZone(land, Zone.Library); game.MoveToZone(land, Zone.Graveyard); Settle(game); Assert.Equal(Zone.Exile, In(game, land));
        game = Start(new Do("P1")); land = Put(game, "Swamp", zone: Zone.Graveyard); var overlord = Put(game, "Overlord of the Balemurk", zone: Zone.Graveyard); var room = Put(game, Room, zone: Zone.Graveyard); var bolt = Put(game, "Shock", zone: Zone.Graveyard); CastAs(game, "Walk-In Closet // Forgotten Cellar");
        Assert.Equal((false, true, true, true), (CanCast(game, land), CanCast(game, overlord), CanCast(game, room), CanCast(game, bolt))); Assert.Equal((1, 1), (Otherwise(game, overlord), Otherwise(game, room)));
        CastIt(game, bolt); Assert.Equal((Zone.Exile, 18), (In(game, bolt), Life(game, P1))); var held = Put(game, "Shock", zone: Zone.Hand); game.MoveToZone(held, Zone.Graveyard); Settle(game); Assert.Equal(Zone.Exile, In(game, held));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, room)); var late = Attacker(game, "Late"); Dies(game, late); Assert.Equal(Zone.Graveyard, In(game, late));
    }

    [Fact]
    public void Hedge_Shredder_plants_both_lands()
    {
        var game = Start(); var it = Put(game, "Hedge Shredder"); var a = Top(game, "Swamp"); var b = Top(game, "Island"); Attack(game, it); Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
    }

    [Fact]
    public void Hedge_Shredder_plants_the_land_of_a_manifest_dread()
    {
        var game = Start(new Do(picks: "One", says: "manifest")); Put(game, "Hedge Shredder"); var land = Top(game, "Swamp"); Top(game, Creature("One")); Cast(game, "Break Down the Door"); Assert.Equal(Zone.Battlefield, In(game, land));
    }

    [Fact]
    public void Paranormal_Analyst_takes_each_of_an_Onslaught()
    {
        var game = Start(new Do(number: 2)); Put(game, "Paranormal Analyst"); Cast(game, "Valgavoth's Onslaught"); Assert.Equal((2, 2), (FaceDown(game).Count, Hand(game)));
    }

    [Theory]
    [InlineData("Overlord of the Balemurk")]
    [InlineData("Unholy Annex // Ritual Chamber")]
    public void Diversion_Specialist_casts_the_exiled_card_any_of_its_ways(string name)
    {
        var game = Start(new Do(picks: "Food")); var it = Put(game, "Diversion Specialist"); Attacker(game, "Food"); var top = Top(game, name); Use(game, it); Assert.Equal(Zone.Exile, In(game, top)); Mana(game); Assert.Equal(1, Otherwise(game, top));
    }

    [Theory]
    [InlineData("Shock", 16)]
    [InlineData("Forest", 20)]
    public void Cursed_Recording_copies_Grab_the_Prize_with_its_discard(string discard, int life)
    {
        var game = Start(new Do(picks: discard)); Use(game, Put(game, "Cursed Recording")); Put(game, discard, zone: Zone.Hand); Cast(game, "Grab the Prize"); Assert.Equal((4, life), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Marvin_has_no_use_of_abilities_from_other_zones()
    {
        var game = Start(new Do(picks: "Food")); var it = Put(game, "Marvin, Murderous Mimic"); Put(game, "Bedhead Beastie"); Put(game, "Balustrade Wurm"); Delirium(game); Mana(game); Assert.Empty(Abilities(game, it));
        Put(game, "Sawblade Skinripper"); Attacker(game, "Food"); Use(game, it); Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Warped_Space_opens_an_exiled_room_for_nothing()
    {
        var game = Start(); var hall = Put(game, "Charred Foyer // Warped Space"); Unlock(game, hall, true); var room = Top(game, Room); Unlock(game, hall, false); Next(game, P0, Step.Upkeep); Begin(game, Step.Main1); game.Emit(new PoolEmptied(P0)); Assert.Equal(Zone.Exile, In(game, room)); CastIt(game, room); Assert.Equal(Zone.Battlefield, In(game, room));
    }

    [Fact]
    public void Leyline_of_Mutation_pays_for_either_half()
    {
        var game = Start(); Put(game, "Leyline of Mutation"); var room = Put(game, "Restricted Office // Lecture Hall", zone: Zone.Hand); Mana(game, 1); game.Emit(new PriorityGiven(P0)); Assert.Equal(2, game.LegalActions(P0).OfType<CastSpell>().Count(x => x.Card == room));
    }

    // Siblings of the faults found.

    [Fact]
    public void Impulse_offers_a_card_every_way_it_can_be_played()
    {
        // The front, the back land, the adventure, and the cost a spell may be cast for instead; each once, and not after the turn.
        var game = Start(); var rebirth = Top(game, "Malakir Rebirth // Malakir Mire"); var giant = Top(game, "Bonecrusher Giant // Stomp"); var force = Top(game, "Force of Will"); Put(game, Thing("Blue", "{U}", "Instant") with { Colors = [Color.Blue] }, P0, Zone.Hand);
        Cast(game, "Act on Impulse"); Assert.Equal("Exile,Exile,Exile", Zones(game, rebirth, giant, force)); Mana(game); Attacker(game, "Foe", of: P1); game.Emit(new PriorityGiven(P0));
        var ways = game.LegalActions(P0); Assert.Equal((1, 2, 1), (ways.OfType<PlayLand>().Count(x => x.Card == rebirth), ways.OfType<CastSpell>().Count(x => x.Card == giant), ways.OfType<CastSpell>().Count(x => x.Card == rebirth)));
        game.Take(ways.OfType<CastSpell>().First(x => x.Card == giant && x.Alternative != -1), P0); Settle(game); Assert.Equal(Zone.Exile, In(game, giant));
        game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == rebirth), P0); Settle(game); Assert.Equal((Zone.Battlefield, true), (In(game, rebirth), Now(game, rebirth).Types.Contains("Land")));
        Next(game, P1); Next(game, P0); Assert.False(CanCast(game, force)); Assert.True(CanCast(game, giant));
    }

    [Fact]
    public void Force_of_Will_from_exile_for_a_blue_card()
    {
        var game = Start(new Do("Test Bear")); var force = Top(game, "Force of Will"); var blue = Put(game, Thing("Blue", "{U}", "Instant") with { Colors = [Color.Blue] }, P0, Zone.Hand); Cast(game, "Act on Impulse");
        foreach (var id in new[] { P0, P1 }) game.Emit(new ManaPaid(id, ManaPool.Empty)); var bear = Cast(game, Bear, settle: false); foreach (var id in new[] { P0, P1 }) game.Emit(new ManaPaid(id, ManaPool.Empty));
        Assert.Equal(1, Otherwise(game, force, cast: true)); Assert.Equal(("Graveyard,Exile,Graveyard", 19), (Zones(game, bear, blue, force), Life(game)));
    }

    [Theory]
    [InlineData("Warlord's Elite", 3, 1, false)]
    [InlineData("Warlord's Elite", 3, 2, true)]
    [InlineData("Swallow Whole", 1, 0, false)]
    [InlineData("Swallow Whole", 1, 1, true)]
    public void What_is_tapped_for_the_cost_makes_no_mana(string name, int lands, int bears, bool may)
    {
        var agent = new Do("Foe"); var game = Start(agent); game.Emit(new Tapped(Attacker(game, "Foe", 4, 4, P1))); for (var i = 0; i < lands; i++) Put(game, "Plains"); for (var i = 0; i < bears; i++) Attacker(game, "Mine " + i);
        var it = Put(game, name, zone: Zone.Hand); game.Emit(new PriorityGiven(P0)); Assert.Equal(may, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it)); if (!may) return;
        CastIt(game, it); Assert.True((lands + bears, name == "Swallow Whole" ? Zone.Graveyard : Zone.Battlefield) == (game.State.Battlefield.Count(x => x.Tapped && x.Controller == P0), In(game, it)), Said(agent));
    }

    [Fact]
    public void Colossal_Grave_Reaver_puts_one_of_those_milled()
    {
        var agent = new Do(picks: "Two"); var game = Start(agent); var three = Top(game, Creature("Three")); var two = Top(game, Creature("Two")); var one = Top(game, Creature("One")); Cast(game, "Colossal Grave-Reaver");
        Assert.True("Graveyard,Battlefield,Graveyard" == Zones(game, one, two, three), Said(agent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wandering_Archaic_copies_unless_they_pay(bool pay)
    {
        var them = new Do("P0", yes: pay); var game = Start(new Do("P1"), them); Put(game, "Wandering Archaic // Explore the Vastlands"); Cast(game, "Shock", P1);
        Assert.True((18, pay ? 20 : 18) == (Life(game), Life(game, P1)), Said(them)); Assert.Contains(them.Asked, x => x.Contains("You may pay {2}. If you don't, your opponent may copy that spell", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Serra_Paragon_lets_one_a_turn_be_cast_as_the_half_that_costs_three()
    {
        // Smoky Lounge costs three and Misty Salon four; the land back of a card is a land to play; one of them all told.
        var game = Start(); Put(game, "Serra Paragon"); var room = Put(game, Room, zone: Zone.Graveyard); var mire = Put(game, "Malakir Rebirth // Malakir Mire", zone: Zone.Graveyard); Mana(game); game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == room).ToList(); Assert.True(casts.Count == 1 && casts[0].Alternative == -1, string.Join("|", casts.Select(x => x.Alternative))); Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == mire);
        game.Take(casts[0], P0); Settle(game); Assert.Equal(Zone.Battlefield, In(game, room)); game.Emit(new PriorityGiven(P0)); Assert.False(CanCast(game, mire));
    }
}
