using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of the cards of the ten Duskmourn draft decks (decks/dsk), alone and together. What must happen is taken from the card and the rules.</summary>
public sealed class DuskmournDecksTests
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

    [Fact]
    public void Terramorphic_Expanse_finds_a_basic_land_tapped()
    {
        var game = Start();
        var it = Put(game, "Terramorphic Expanse");
        var life = Life(game);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 1, 39, life), (In(game, it), On(game, "Forest"), Library(game), Life(game)));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
    }

    [Fact]
    public void Intruding_Soulrager_sacrifices_a_room_only()
    {
        var game = Start();
        var it = Put(game, "Intruding Soulrager");
        Put(game, "Growing Dread"); game.State.Stack.ToList();
        Assert.Empty(Abilities(game, it));
        var room = Put(game, "Glassworks // Shattered Yard");
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 18, 1, true), (In(game, room), Life(game, P1), Hand(game), game.State.Object(it).Tapped));
        Assert.Contains("Vigilance", Now(game, it).Keywords);
    }

    [Fact]
    public void A_room_put_face_down_isnt_a_room()
    {
        var game = Start();
        var rager = Put(game, "Intruding Soulrager");
        var room = Manifested(game, "Glassworks // Shattered Yard");
        Assert.Equal("2/2", PT(game, room));
        Assert.Empty(Abilities(game, rager));
        Assert.DoesNotContain(room, FaceUps(game));
    }

    [Fact]
    public void A_face_down_room_has_no_doors_to_unlock()
    {
        var game = Start();
        var room = Manifested(game, "Underwater Tunnel // Slimy Aquarium");
        Assert.DoesNotContain(room, Doors(game));
    }

    [Fact]
    public void Ragged_Playmate_makes_a_small_creature_unblockable()
    {
        var foe = new Do();
        var me = new Do("Small"); var game = Start(me, foe);
        var small = Put(game, Creature("Small"), P0);
        Put(game, Creature("Big", 3, 3), P0);
        Put(game, Creature("Wall"), P1);
        var it = Put(game, "Ragged Playmate");
        Use(game, it);
        Offered(game, me);
        Assert.Equal("Wall>Big", Offered(game, foe, blocks: true));
        Assert.DoesNotContain(me.Asked, x => x.StartsWith("Choose") && x.Contains("Big"));
    }

    [Fact]
    public void The_Swarmweaver_makes_insects_and_grows_them_with_delirium()
    {
        var game = Start();
        var it = Enter(game, "The Swarmweaver");
        var insects = Tokens(game);
        Assert.Equal(2, insects.Count);
        Assert.All(insects, x => Assert.Equal(("1/1", true, false), (PT(game, x.Id), Has(game, x.Id, "Flying"), Has(game, x.Id, "Deathtouch"))));
        var dead = Delirium(game);
        var spider = Put(game, "Twitching Doll");
        var theirs = Put(game, Creature("Bug", 1, 1, "Insect"), P1);
        Assert.Equal(("2/2", "3/3", "2/3", "1/1"), (PT(game, insects[0].Id), PT(game, spider), PT(game, it), PT(game, theirs)));
        Assert.True(Has(game, insects[0].Id, "Deathtouch"));
        game.MoveToZone(dead[0], Zone.Exile); Settle(game);
        Assert.Equal("1/1", PT(game, insects[0].Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cynical_Loner_entombs_a_card_if_tapped(bool tapped)
    {
        var game = Start(new Do("Prize", picks: "Prize"));
        var prize = Put(game, Creature("Prize"), P0, Zone.Library);
        var it = Put(game, "Cynical Loner");
        Survive(game, it, tapped);
        Assert.Equal(tapped ? Zone.Graveyard : Zone.Library, In(game, prize));
    }

    [Fact]
    public void Cynical_Loner_isnt_blocked_by_glimmers()
    {
        var me = new Do(); var foe = new Do();
        var game = Start(me, foe);
        Put(game, "Cynical Loner");
        Put(game, "Inquisitive Glimmer", P1);
        Put(game, Creature("Wall"), P1);
        Offered(game, me);
        Assert.Equal("Wall>Cynical Loner", Offered(game, foe, blocks: true));
    }

    [Fact]
    public void Piggy_Bank_leaves_a_treasure()
    {
        var game = Start();
        Dies(game, Put(game, "Piggy Bank"));
        Assert.Equal("Treasure", Assert.Single(Tokens(game)).Card.Name);
    }

    [Fact]
    public void Fear_of_Lost_Teeth_pings_and_gains()
    {
        var game = Start(new Do("P1"));
        Dies(game, Put(game, "Fear of Lost Teeth"));
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Dashing_Bloodsucker_sees_an_enchantment_and_a_room_opened()
    {
        var game = Start();
        var it = Put(game, "Dashing Bloodsucker");
        Put(game, "Glimmerlight"); Settle(game);
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Lifelink")));
        var room = Cast(game, "Glassworks // Shattered Yard");
        Assert.Equal("6/5", PT(game, it));
        Unlock(game, room, true);
        Assert.Equal("8/5", PT(game, it));
        Next(game, P1);
        Assert.Equal(("2/5", false), (PT(game, it), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Enduring_Courage_hastens_and_returns_as_an_enchantment_once()
    {
        var game = Start();
        var it = Put(game, "Enduring Courage");
        var bear = Put(game, Bear, P0); Settle(game);
        Assert.Equal(("4/2", true, "3/3"), (PT(game, bear), Has(game, bear, "Haste"), PT(game, it)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, false, true), (In(game, it), Now(game, it).Types.Contains("Creature"), Now(game, it).Types.Contains("Enchantment")));
        var other = Put(game, Bear, P0); Settle(game);
        Assert.Equal("4/2", PT(game, other));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        game.MoveToZone(it, Zone.Hand); Settle(game);
        game.MoveToZone(it, Zone.Battlefield); Settle(game);
        Assert.Contains("Creature", Now(game, it).Types);
    }

    [Theory]
    [InlineData("Unable to Scream")]
    [InlineData("face down")]
    public void Enduring_Courage_without_its_abilities_stays_dead(string how)
    {
        var game = Start(new Do("Enduring Courage"));
        var it = how == "face down" ? Manifested(game, "Enduring Courage") : Put(game, "Enduring Courage");
        if (how != "face down") Cast(game, how);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shrewd_Storyteller_puts_a_counter_if_tapped(bool tapped)
    {
        var game = Start(new Do("Shrewd Storyteller"));
        var it = Put(game, "Shrewd Storyteller");
        Survive(game, it, tapped);
        Assert.Equal(tapped ? 1 : 0, Counters(game, it));
    }

    [Fact]
    public void Survival_isnt_kept_if_it_untaps_or_seen_in_the_first_main_phase()
    {
        var game = Start(new Do("Shrewd Storyteller"));
        var it = Put(game, "Shrewd Storyteller");
        game.Emit(new Tapped(it));
        Begin(game, Step.Main1);
        Assert.Equal(0, Counters(game, it));
        Begin(game, Step.Main2, P1);
        Assert.Equal(0, Counters(game, it));
        game.Emit(new StepBegan(Step.Main2, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Wildfire_Wickerfolk_grows_with_delirium()
    {
        var game = Start();
        var it = Put(game, "Wildfire Wickerfolk");
        Assert.Equal(("3/2", true, false), (PT(game, it), Has(game, it, "Haste"), Has(game, it, "Trample")));
        Delirium(game, P1);
        Assert.Equal("3/2", PT(game, it));
        Delirium(game);
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Overlord_of_the_Mistmoors_impends_four_turns()
    {
        var game = Start();
        var it = CastAs(game, "Overlord of the Mistmoors", 2);
        Assert.Equal(("4 time", false, 2, 6), (Marks(game, it), Now(game, it).Types.Contains("Creature"), Tokens(game).Count, Pool(game)));
        Assert.All(Tokens(game), x => Assert.Equal(("2/1", true), (PT(game, x.Id), Has(game, x.Id, "Flying"))));
        Begin(game, Step.End, P1);
        Assert.Equal("4 time", Marks(game, it));
        for (var i = 3; i > 0; i--) { Begin(game, Step.End); Assert.Equal((i + " time", false), (Marks(game, it), Now(game, it).Types.Contains("Creature"))); }
        Begin(game, Step.End);
        Assert.Equal(("", true, "6/6"), (Marks(game, it), Now(game, it).Types.Contains("Creature"), PT(game, it)));
        Begin(game, Step.End);
        Assert.Equal("6/6", PT(game, it));
        Attack(game, it);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void An_overlord_reanimated_or_cast_whole_has_no_time_counters()
    {
        var game = Start(new Do("Overlord of the Floodpits"));
        var it = CastAs(game, "Overlord of the Floodpits");
        Assert.Equal("4 time", Marks(game, it));
        Assert.Equal(1, Hand(game));
        game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Cast(game, "Emerge from the Cocoon");
        Assert.Equal(("", "5/3", 23), (Marks(game, it), PT(game, it), Life(game)));
        var whole = Cast(game, "Overlord of the Hauntwoods");
        Assert.Equal(("", "6/5"), (Marks(game, whole), PT(game, whole)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Patchwork_Beastie_fights_only_with_delirium(bool delirious)
    {
        var me = new Do(); var foe = new Do();
        var game = Start(me, foe);
        var it = Put(game, "Patchwork Beastie");
        if (delirious) Delirium(game);
        if (!delirious) Assert.Equal("", Offered(game, me));
        Put(game, Bear, P1);
        Next(game, P1);
        Offered(game, foe);
        Assert.Equal(delirious ? "Patchwork Beastie>Test Bear" : "", Offered(game, me, blocks: true));
        var library = Library(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(library, Library(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(library - 1, Library(game));
    }

    [Fact]
    public void Shardmages_Rescue_answers_a_kill_spell_this_turn_only()
    {
        var game = Start(new Do("Test Bear"), new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Cast(game, "Murder", P1, settle: false);
        Cast(game, "Shardmage's Rescue");
        Assert.Equal((Zone.Battlefield, "3/3", true), (In(game, bear), PT(game, bear), Has(game, bear, "Hexproof")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, bear), Has(game, bear, "Hexproof")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Shroudstomper_drains_as_it_enters_and_attacks()
    {
        var game = Start();
        var it = Enter(game, "Shroudstomper");
        Attack(game, it);
        Assert.Equal((24, 16, 2), (Life(game), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Winters_Intervention_hurts_and_heals_or_does_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 3), P1);
        Cast(game, "Winter's Intervention");
        Assert.Equal((2, 22), (Hurt(game, foe), Life(game)));
        Cast(game, "Winter's Intervention", settle: false);
        game.MoveToZone(foe, Zone.Exile); Settle(game);
        Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData("alone", 0)]
    [InlineData("small", 1)]
    [InlineData("big", 0)]
    [InlineData("theirs", 0)]
    public void Splitskin_Doll_discards_without_a_small_friend(string with, int hand)
    {
        var game = Start();
        if (with != "alone") Put(game, Creature("Friend", with == "big" ? 3 : 2, 2), with == "theirs" ? P1 : P0);
        Enter(game, "Splitskin Doll");
        Assert.Equal((39, hand), (Library(game), Hand(game)));
    }

    [Fact]
    public void Midnight_Mayhem_arms_every_gremlin()
    {
        var game = Start();
        var old = Put(game, "Irreverent Gremlin");
        Cast(game, "Midnight Mayhem");
        Assert.Equal(3, Tokens(game).Count);
        Assert.All(Tokens(game).Select(x => x.Id).Append(old), x => Assert.True(Has(game, x, "Menace") && Has(game, x, "Lifelink") && Has(game, x, "Haste")));
        Next(game, P1);
        Assert.All(Tokens(game), x => Assert.False(Has(game, x.Id, "Lifelink")));
    }

    [Fact]
    public void Rip_takes_creatures_of_different_powers_among_as_many_as_its_power()
    {
        var me = new Do("Two|One|Other Two|Rock|Five", picks: "Two|One|Other Two|Rock|Five");
        var game = Start(me);
        var five = Top(game, Creature("Five", 5, 5));
        var rock = Top(game, Thing("Rock", "{1}", "Artifact"));
        var one = Top(game, Creature("One", 1, 1));
        var otherTwo = Top(game, Creature("Other Two"));
        var two = Top(game, Creature("Two"));
        var it = Put(game, "Rip, Spawn Hunter");
        Survive(game, it, tapped: false);
        Assert.Equal(0, Hand(game));
        Survive(game, it);
        Assert.Equal("Hand,Library,Hand,Library,Library", Zones(game, two, otherTwo, one, rock, five));
        Assert.Equal(five, game.State.Player(P0).Library[0]);
        Assert.Equal([otherTwo, rock], game.State.Player(P0).Library.TakeLast(2).OrderByDescending(x => x == otherTwo));
    }

    [Theory]
    [InlineData("Other Two|One", "Library,Hand,Hand")]
    [InlineData("Two|Other Two|One", "Hand,Library,Library")]
    public void Rip_offers_both_creatures_of_one_power_and_takes_the_one_picked(string picks, string zones)
    {
        var me = new Do(picks: picks);
        var game = Start(me);
        var one = Top(game, Creature("One", 1, 1));
        var otherTwo = Top(game, Creature("Other Two"));
        var two = Top(game, Creature("Two"));
        Survive(game, Put(game, "Rip, Spawn Hunter"));
        Assert.Contains(me.Asked, x => x.Contains("[0-2]") && x.EndsWith(": Two|Other Two|One"));
        Assert.Equal(zones, Zones(game, two, otherTwo, one));
    }

    [Fact]
    public void Threats_Undetected_and_Seasons_Past_offer_those_alike_too()
    {
        // Three found, two of them the opponent's to shuffle back: one stays, and never the one passed over.
        var me = new Do(picks: "Other Two|One|Five");
        var game = Start(me);
        var five = Top(game, Creature("Five", 5, 5));
        var one = Top(game, Creature("One", 1, 1));
        var otherTwo = Top(game, Creature("Other Two"));
        var two = Top(game, Creature("Two"));
        Cast(game, "Threats Undetected");
        Assert.Contains(me.Asked, x => x.EndsWith("[0-3]: Two|Other Two|One|Five"));
        Assert.Equal("Library", Zones(game, two));
        Assert.Equal(1, new[] { otherTwo, one, five }.Count(x => Zones(game, x) == "Hand"));

        me = new Do(picks: "Second|Dear");
        game = Start(me);
        var first = Put(game, Creature("First", cost: "{2}"), P0, Zone.Graveyard);
        var second = Put(game, Creature("Second", cost: "{2}"), P0, Zone.Graveyard);
        var dear = Put(game, Creature("Dear", cost: "{5}"), P0, Zone.Graveyard);
        Cast(game, "Seasons Past");
        Assert.Equal("Graveyard,Hand,Hand", Zones(game, first, second, dear));
    }

    [Fact]
    public void Turn_Inside_Out_manifests_if_it_dies_this_turn_whoever_has_it()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Turn Inside Out");
        Assert.Equal("5/2", PT(game, foe));
        Dies(game, foe);
        Assert.Single(FaceDown(game));
        var other = Put(game, Creature("Foe"), P1);
        Cast(game, "Turn Inside Out");
        Next(game, P1);
        Dies(game, other);
        Assert.Single(FaceDown(game));
    }

    [Fact]
    public void Stalked_Researcher_attacks_after_an_enchantment()
    {
        var me = new Do();
        var game = Start(me);
        var it = Put(game, "Stalked Researcher");
        Assert.Equal("", Offered(game, me));
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, "Growing Dread", P1); Settle(game);
        Assert.Equal("", Offered(game, me));
        Put(game, "Trapped in the Screen"); Settle(game);
        Assert.Equal("Stalked Researcher>P1", Offered(game, me));
        Next(game, P1); Next(game, P0);
        Assert.Equal("", Offered(game, me));
    }

    [Fact]
    public void Ticket_Booth_manifests_and_Tunnel_of_Hate_doubles_strikes()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var room = Cast(game, "Ticket Booth // Tunnel of Hate");
        Assert.Single(FaceDown(game));
        Attack(game, bear);
        Assert.False(Has(game, bear, "DoubleStrike"));
        game.Emit(new StepBegan(Step.Main2, P0));
        Unlock(game, room, true);
        Assert.Single(FaceDown(game));
        Assert.Empty(Doors(game));
        Attack(game, bear);
        Assert.True(Has(game, bear, "DoubleStrike"));
        game.Emit(new StepBegan(Step.Main2, P0));
        var back = CastAs(game, "Ticket Booth // Tunnel of Hate");
        Assert.Single(FaceDown(game));
        Unlock(game, back, false);
        Assert.Equal(2, FaceDown(game).Count);
    }

    [Theory]
    [InlineData("Return", 0)]
    [InlineData("Destroy", 1)]
    public void Live_or_Die_does_either(string mode, int which)
    {
        var game = Start(new Do("Dead|Foe", says: mode));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Live or Die");
        Assert.Equal(which == 0 ? "Battlefield,Battlefield" : "Graveyard,Graveyard", Zones(game, dead, foe));
    }

    [Fact]
    public void Fear_of_Falling_grounds_a_defender_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 3) with { Keywords = ["Flying"] }, P1);
        var it = Put(game, "Fear of Falling");
        Attack(game, it);
        Assert.Equal(("1/3", false), (PT(game, foe), Has(game, foe, "Flying")));
        Next(game, P1);
        Assert.Equal(("1/3", false), (PT(game, foe), Has(game, foe, "Flying")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("3/3", true), (PT(game, foe), Has(game, foe, "Flying")));
    }

    [Fact]
    public void Betrayers_Bargain_exiles_what_would_die()
    {
        var game = Start(new Do("Foe", says: "sacrifice", picks: "Fodder"));
        var foe = Put(game, "Bashful Beastie", P1);
        var other = Put(game, "Bashful Beastie", P1);
        var fodder = Put(game, Creature("Fodder"), P0);
        var spell = Put(game, "Betrayer's Bargain", zone: Zone.Hand);
        Mana(game, 1); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(1, new[] { foe, other }.Count(x => In(game, x) == Zone.Exile));
        Assert.Empty(FaceDown(game, P1));
        Assert.True(In(game, fodder) == Zone.Graveyard ? Pool(game) == 3 : Pool(game) == 1);
        Dies(game, In(game, foe) == Zone.Exile ? other : foe);
        Assert.Single(FaceDown(game, P1));
    }

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(2, false, true)]
    public void Betrayers_Bargain_needs_its_cost(int each, bool fodder, bool can)
    {
        var game = Start();
        Put(game, Creature("Foe"), P1);
        if (fodder) Put(game, "Growing Dread");
        var spell = Put(game, "Betrayer's Bargain", zone: Zone.Hand);
        if (each == 1) { game.Emit(new ManaAdded(P0, Color.Red, 2)); } else game.Emit(new ManaAdded(P0, Color.Red, 4));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Fact]
    public void Betrayers_Bargain_isnt_cast_without_its_cost()
    {
        var game = Start(new Do(says: "pay"));
        var foe = Put(game, Creature("Foe"), P1);
        var spell = Put(game, "Betrayer's Bargain", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(new CastSpell(spell), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Hand, 2), (In(game, foe), In(game, spell), Pool(game)));
    }

    [Fact]
    public void Final_Vengeance_needs_something_to_sacrifice()
    {
        var game = Start(new Do("Foe", picks: "Innocuous Rat"));
        var foe = Put(game, Creature("Foe"), P1);
        var spell = Put(game, "Final Vengeance", zone: Zone.Hand);
        Put(game, "Forest"); Put(game, "Glimmerlight");
        foreach (var token in Tokens(game)) game.MoveToZone(token.Id, Zone.Exile);
        Assert.False(CanCast(game, spell));
        var rat = Put(game, "Innocuous Rat");
        Cast(game, "Final Vengeance");
        Assert.Equal("Exile,Graveyard", Zones(game, foe, rat));
        Assert.Single(FaceDown(game));
    }

    [Fact]
    public void Toby_brings_a_beast_that_doesnt_fight_alone()
    {
        var me = new Do(); var foe = new Do();
        var game = Start(me, foe);
        var it = Enter(game, "Toby, Beastie Befriender");
        var beast = Assert.Single(Tokens(game));
        Assert.Equal("4/4", PT(game, beast.Id));
        game.Emit(new Tapped(it));
        Offered(game, me);
        Assert.False(game.State.Object(beast.Id).Attacking);
        Next(game, P1);
        Put(game, Bear, P1);
        game.Emit(new Untapped(it));
        for (var i = 0; i < 3; i++)
        {
            Assert.False(Has(game, beast.Id, "Flying"));
            Cast(game, "Glimmerburst");
        }
        Assert.True(Has(game, beast.Id, "Flying"));
        Assert.False(Has(game, it, "Flying"));
    }

    [Fact]
    public void Surgical_Suite_returns_a_small_creature_and_Hospital_Room_strengthens()
    {
        var me = new Do("Dead|Test Bear");
        var game = Start(me);
        var dead = Put(game, Creature("Dead", cost: "{2}{G}"), P0, Zone.Graveyard);
        Put(game, Creature("Costly", cost: "{3}{G}"), P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0);
        var room = Cast(game, "Surgical Suite // Hospital Room");
        Assert.Equal(Zone.Battlefield, In(game, dead));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Costly"));
        Attack(game, bear);
        Assert.Equal(0, Counters(game, bear));
        game.Emit(new StepBegan(Step.Main2, P0));
        Unlock(game, room, true);
        Attack(game, bear);
        Assert.Equal(1, Counters(game, bear));
    }

    [Theory]
    [InlineData(20, 20, true)]
    [InlineData(20, 13, false)]
    [InlineData(13, 20, false)]
    [InlineData(14, 14, true)]
    public void A_thirteen_life_land_enters_tapped_or_not(int mine, int theirs, bool tapped)
    {
        foreach (var name in new[] { "Strangled Cemetery", "Lakeside Shack", "Razortrap Gorge", "Raucous Carnival", "Etched Cornfield" })
        {
            var game = Start();
            game.Emit(new LifeChanged(P0, mine - 20, "x")); game.Emit(new LifeChanged(P1, theirs - 20, "x"));
            var it = Put(game, name, zone: Zone.Hand);
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == it), P0);
            Assert.Equal(tapped, game.State.Object(it).Tapped);
        }
    }

    [Theory]
    [InlineData("Strangled Cemetery", Color.Black, Color.Green)]
    [InlineData("Lakeside Shack", Color.Green, Color.Blue)]
    [InlineData("Razortrap Gorge", Color.Black, Color.Red)]
    [InlineData("Raucous Carnival", Color.Red, Color.White)]
    [InlineData("Etched Cornfield", Color.Green, Color.White)]
    public void A_thirteen_life_land_makes_its_two_colors(string name, Color one, Color two)
    {
        var game = Start();
        var it = Put(game, name);
        game.Emit(new Untapped(it));
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(new Color?[] { one, two }.Order(), game.LegalActions(P0).OfType<TapForMana>().Where(x => x.Source == it).Select(x => x.Color).Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dont_Make_a_Sound_counters_or_surveils(bool pays)
    {
        var game = Start(new Do(picks: "Forest"), new Do(yes: pays));
        Next(game, P1);
        var spell = Cast(game, Bear, P1, settle: false);
        Cast(game, "Don't Make a Sound");
        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, spell));
        Assert.Equal(pays ? 38 : 40, Library(game));
    }

    [Fact]
    public void Possessed_Goat_isnt_used_again_on_a_later_turn()
    {
        var game = Start();
        var it = Put(game, "Possessed Goat");
        Put(game, Bear, P0, Zone.Hand);
        Use(game, it);
        Next(game, P1); Next(game, P0);
        Put(game, Bear, P0, Zone.Hand);
        Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Betrayers_Bargain_isnt_offered_without_the_mana_for_its_cost()
    {
        var game = Start();
        Put(game, Creature("Foe"), P1);
        var spell = Put(game, "Betrayer's Bargain", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell);
    }

    [Fact]
    public void Possessed_Goat_turns_demon_once_and_for_good()
    {
        var game = Start();
        var it = Put(game, "Possessed Goat");
        Assert.Empty(Abilities(game, it));
        Put(game, Bear, P0, Zone.Hand);
        Use(game, it);
        Assert.Equal(("4/4", "Creature Demon Goat", 0), (PT(game, it), Types(game, it), Hand(game)));
        Assert.Equal([Color.White, Color.Black], Now(game, it).Colors.Order());
        Next(game, P1); Next(game, P0);
        Assert.Contains("Demon", Now(game, it).Subtypes);
    }

    [Fact]
    public void Rite_of_the_Moth_returns_with_a_finality_counter_from_hand_and_graveyard()
    {
        var game = Start(new Do("Bashful Beastie"));
        var beast = Put(game, "Bashful Beastie", zone: Zone.Graveyard);
        var rite = Cast(game, "Rite of the Moth");
        Assert.Equal((Zone.Battlefield, "1 finality", Zone.Graveyard), (In(game, beast), Marks(game, beast), In(game, rite)));
        Dies(game, beast);
        Assert.Equal(Zone.Exile, In(game, beast));
        Assert.Empty(FaceDown(game));
        var next = Put(game, "Bashful Beastie", zone: Zone.Graveyard);
        Mana(game); Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rite), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "1 finality", Zone.Exile), (In(game, next), Marks(game, next), In(game, rite)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vengeful_Possession_steals_and_rummages(bool discard)
    {
        var game = Start(new Do("Foe", yes: discard));
        var foe = Put(game, Creature("Foe"), P1);
        game.Emit(new Tapped(foe));
        var held = Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Vengeful Possession");
        Assert.Equal((P0, false, true), (game.State.Object(foe).Controller, game.State.Object(foe).Tapped, Has(game, foe, "Haste")));
        Assert.Equal((discard ? Zone.Graveyard : Zone.Hand, discard ? 39 : 40), (In(game, held), Library(game)));
        Next(game, P1);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("glimmer")]
    [InlineData("theirs")]
    [InlineData("untapped")]
    [InlineData("faded")]
    public void Glimmer_Seeker_draws_or_makes_a_glimmer(string how)
    {
        var game = Start();
        var it = Put(game, "Glimmer Seeker");
        if (how is "glimmer") Put(game, "Inquisitive Glimmer");
        if (how is "theirs") Put(game, "Inquisitive Glimmer", P1);
        if (how is "faded") { var courage = Put(game, "Enduring Courage"); Dies(game, courage); }
        Survive(game, it, how != "untapped");
        Assert.Equal((how == "glimmer" ? 1 : 0, how is "none" or "theirs" or "faded" ? 1 : 0), (Hand(game), Tokens(game).Count));
        if (how == "none") Assert.Equal(("1/1", "Creature Enchantment Glimmer"), (PT(game, Tokens(game)[0].Id), Types(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Horrid_Vigor_saves_from_destruction()
    {
        var game = Start(new Do("Test Bear"), new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Cast(game, "Murder", P1, settle: false);
        Cast(game, "Horrid Vigor");
        Assert.Equal((Zone.Battlefield, true), (In(game, bear), Has(game, bear, "Deathtouch")));
        Next(game, P1);
        Assert.False(Has(game, bear, "Indestructible"));
    }

    [Fact]
    public void Cautious_Survivor_gains_two()
    {
        var game = Start();
        var it = Put(game, "Cautious Survivor");
        Survive(game, it, tapped: false);
        Assert.Equal(20, Life(game));
        Survive(game, it);
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Meat_Locker_stuns_twice_and_Drowned_Diner_draws()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var room = Cast(game, "Meat Locker // Drowned Diner");
        Assert.Equal((true, "2 stun"), (game.State.Object(foe).Tapped, Marks(game, foe)));
        Unlock(game, room, true);
        Assert.Equal((37, 2), (Library(game), Hand(game)));
        Assert.Equal("2 stun", Marks(game, foe));
        CastAs(game, "Meat Locker // Drowned Diner");
        Assert.Equal((34, "2 stun"), (Library(game), Marks(game, foe)));
    }

    [Fact]
    public void Get_Out_counters_a_room_but_not_an_instant()
    {
        var game = Start(new Do("Growing Dread|Glassworks", says: "Counter"), new Do());
        Put(game, Bear, P1);
        var it = Put(game, "Get Out", zone: Zone.Hand);
        Cast(game, "Horrid Vigor", P1, settle: false);
        Assert.False(CanCast(game, it));
        Settle(game);
        var room = Put(game, "Glassworks // Shattered Yard", P1, Zone.Hand);
        Next(game, P1);
        Mana(game, 4, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == room), P1);
        Cast(game, "Get Out");
        Assert.Equal(Zone.Graveyard, In(game, room));
    }

    [Fact]
    public void Get_Out_returns_two_of_your_own_and_the_room_starts_over()
    {
        var game = Start(new Do("Glassworks // Shattered Yard|Tunnel Surveyor", says: "Return"));
        Put(game, Creature("Theirs"), P1);
        var room = Cast(game, "Glassworks // Shattered Yard");
        Unlock(game, room, true);
        var surveyor = Put(game, "Tunnel Surveyor");
        Settle(game);
        Cast(game, "Get Out");
        Assert.Equal("Hand,Hand", Zones(game, room, surveyor));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative == -1), P0);
        Settle(game);
        Assert.False(Game.FullyUnlocked(game.State.Object(room)));
        Begin(game, Step.End);
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void Glassworks_burns_and_Shattered_Yard_pings_each_end_step()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 4, 5), P1);
        var room = Cast(game, "Glassworks // Shattered Yard");
        Assert.Equal(4, Hurt(game, foe));
        Begin(game, Step.End);
        Assert.Equal(20, Life(game, P1));
        game.Emit(new StepBegan(Step.Main2, P0));
        Unlock(game, room, true);
        Assert.Equal(4, Hurt(game, foe));
        Begin(game, Step.End); Begin(game, Step.End, P1);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Glimmerburst_and_Tunnel_Surveyor_make_glimmers()
    {
        var game = Start();
        Cast(game, "Glimmerburst");
        Assert.Equal((2, 1), (Hand(game), Tokens(game).Count));
        Enter(game, "Tunnel Surveyor");
        Assert.All(Tokens(game), x => Assert.Equal("Creature Enchantment Glimmer", Types(game, x.Id)));
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Shepherding Spirits", "Plains")]
    [InlineData("Slavering Branchsnapper", "Forest")]
    [InlineData("Daggermaw Megalodon", "Island")]
    [InlineData("Spectral Snatcher", "Swamp")]
    public void A_landcycler_finds_its_land(string name, string land)
    {
        var me = new Do(picks: land);
        var game = Start(me);
        var wanted = Put(game, land, zone: Zone.Library);
        Put(game, "Mountain", zone: Zone.Library);
        var it = Put(game, name, zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == it), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), Hand(game), Pool(game)));
        Assert.Contains(land, game.State.Object(game.State.Player(P0).Hand[0]).Card.Subtypes);
    }

    [Fact]
    public void Moldering_Gym_ramps_and_Weight_Room_manifests_with_three_counters()
    {
        var game = Start();
        var room = Cast(game, "Moldering Gym // Weight Room");
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
        Unlock(game, room, true);
        Assert.Equal((1, "5/5"), (On(game, "Forest", P0) - FaceDown(game).Count, PT(game, FaceDown(game)[0].Id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Impossible_Inferno_lends_the_top_card_with_delirium(bool delirious)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 6, 6), P1);
        if (delirious) Delirium(game);
        var top = Top(game, Creature("Loan"));
        Cast(game, "Impossible Inferno");
        Assert.Equal((Zone.Graveyard, delirious ? Zone.Exile : Zone.Library), (In(game, foe), In(game, top)));
        Assert.Equal(delirious, CanCast(game, top));
        Assert.False(CanCast(game, foe));
        Next(game, P1); Next(game, P0);
        Assert.Equal(delirious, CanCast(game, top));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Most_Valuable_Slayer_helps_an_attacker()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Most Valuable Slayer");
        var bear = Put(game, Bear, P0);
        Attack(game, bear);
        Assert.Equal(("3/2", true), (PT(game, bear), Has(game, bear, "FirstStrike")));
    }

    [Fact]
    public void Commune_with_Evil_takes_one_of_four()
    {
        var game = Start(new Do(picks: "Prize"));
        Top(game, Bear); Top(game, Creature("Prize")); Top(game, Bear); Top(game, Bear);
        Cast(game, "Commune with Evil");
        Assert.Equal((1, 40, 4, 23), (Hand(game), Library(game), game.State.Player(P0).Graveyard.Count, Life(game)));
        Assert.Equal("Prize", game.State.Object(game.State.Player(P0).Hand[0]).Card.Name);
    }

    [Fact]
    public void Bottomless_Pool_bounces_and_Locker_Room_draws_once_a_combat()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var room = Cast(game, "Bottomless Pool // Locker Room");
        Assert.Equal(Zone.Hand, In(game, foe));
        Unlock(game, room, true);
        Attack(game, Put(game, Bear, P0), Put(game, Bear, P0));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Clash(game);
        Assert.Equal((16, 1), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Grasping_Longneck_gains_two_as_it_dies()
    {
        var game = Start();
        Dies(game, Put(game, "Grasping Longneck"));
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Glimmerlight_comes_with_a_bearer()
    {
        var game = Start();
        var it = Enter(game, "Glimmerlight");
        var glimmer = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1", PT(game, glimmer));
        Use(game, it);
        Assert.Equal(("2/2", 19), (PT(game, glimmer), Pool(game)));
        game.Emit(new StepBegan(Step.End, P0));
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Baseball_Bat_attaches_itself_and_taps_a_blocker()
    {
        var game = Start(new Do("Foe|Test Bear"));
        var foe = Put(game, Creature("Foe"), P1);
        var bear = Put(game, Bear, P0);
        Enter(game, "Baseball Bat");
        Assert.Equal("3/3", PT(game, bear));
        Attack(game, bear);
        Assert.True(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Broodspinner_counts_the_types_after_it_is_sacrificed()
    {
        var game = Start(new Do("nothing", few: true));
        var it = Enter(game, "Broodspinner");
        foreach (var card in game.State.Player(P0).Graveyard) game.MoveToZone(card, Zone.Exile);
        Put(game, "Growing Dread", zone: Zone.Graveyard);
        Put(game, "Inquisitive Glimmer", zone: Zone.Graveyard);
        Mana(game);
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal([Color.Black, Color.Green], Now(game, x.Id).Colors.Order()));
    }

    [Fact]
    public void Stay_Hidden_locks_a_creature_down_and_shuffles_it_away()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Cast(game, "Stay Hidden, Stay Silent");
        Assert.True(game.State.Object(foe).Tapped);
        Next(game, P1, Step.Untap);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
        Assert.True(game.State.Object(foe).Tapped);
        Next(game, P0);
        var theirs = Library(game, P1);
        Mana(game);
        Use(game, it);
        Assert.Equal((Zone.Library, theirs + 1, Zone.Graveyard, 1), (In(game, foe), Library(game, P1), In(game, it), FaceDown(game).Count));
        Next(game, P1);
        Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fear_of_Immobility_stuns_only_an_opponents(bool theirs)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), theirs ? P1 : P0);
        Enter(game, "Fear of Immobility");
        Assert.Equal((true, theirs ? "1 stun" : ""), (game.State.Object(foe).Tapped, Marks(game, foe)));
    }

    [Fact]
    public void Fear_of_Isolation_returns_a_permanent_and_needs_one()
    {
        var game = Start(new Do("Glimmerlight", picks: "Tunnel Surveyor"));
        var it = Put(game, "Fear of Isolation", zone: Zone.Hand);
        Put(game, Bear, P1);
        Assert.False(CanCast(game, it));
        game.MoveToZone(it, Zone.Library);
        var surveyor = Enter(game, "Tunnel Surveyor");
        it = Cast(game, "Fear of Isolation");
        Assert.Equal("Battlefield,Hand", Zones(game, it, surveyor));
    }

    [Fact]
    public void Flesh_Burrower_gives_deathtouch_to_another()
    {
        var me = new Do("Flesh Burrower|Test Bear");
        var game = Start(me);
        var it = Put(game, "Flesh Burrower");
        var bear = Put(game, Bear, P0);
        Put(game, Creature("Foe"), P1);
        Attack(game, it);
        Assert.True(Has(game, bear, "Deathtouch"));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Foe") || x.Contains("Flesh"));
    }

    [Fact]
    public void Defiant_Survivor_manifests()
    {
        var game = Start();
        var it = Put(game, "Defiant Survivor");
        Survive(game, it, tapped: false);
        Assert.Empty(FaceDown(game));
        Survive(game, it);
        Assert.Equal((1, 38, 1), (FaceDown(game).Count, Library(game), game.State.Player(P0).Graveyard.Count));
    }

    [Fact]
    public void Savior_of_the_Small_returns_a_cheap_creature_card()
    {
        var me = new Do("Costly|Rock|Cheap");
        var game = Start(me);
        var cheap = Put(game, Creature("Cheap", cost: "{2}{G}"), P0, Zone.Graveyard);
        Put(game, Creature("Costly", cost: "{3}{G}"), P0, Zone.Graveyard);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0, Zone.Graveyard);
        Survive(game, Put(game, "Savior of the Small"));
        Assert.Equal((Zone.Hand, 1), (In(game, cheap), Hand(game)));
    }

    [Fact]
    public void Veteran_Survivor_counts_what_it_exiled()
    {
        var game = Start(new Do("Dead Bear|Dead Rock|Swamp|Dead Trick"));
        var it = Put(game, "Veteran Survivor");
        Delirium(game, P1); 
        for (var i = 0; i < 3; i++) { Assert.Equal("2/1", PT(game, it)); Survive(game, it); }
        Assert.Equal(("5/4", true, 1), (PT(game, it), Has(game, it, "Hexproof"), game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Veteran_Survivor_forgets_what_it_exiled_in_another_life()
    {
        var game = Start(new Do("Dead Bear|Dead Rock|Swamp|Dead Trick"));
        var it = Put(game, "Veteran Survivor");
        Delirium(game, P1);
        for (var i = 0; i < 3; i++) Survive(game, it);
        game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield); Settle(game);
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void Vile_Mutilator_takes_a_nontoken_enchantment_then_a_nontoken_creature()
    {
        var foe = new Do(picks: "Inquisitive Glimmer|Test Bear");
        var game = Start(new Do(picks: "Fodder"), foe);
        var fodder = Put(game, Creature("Fodder"), P0);
        var glimmer = Put(game, "Inquisitive Glimmer", P1);
        var bear = Put(game, Bear, P1);
        Put(game, "Tunnel Surveyor", P1); Settle(game);
        var it = Cast(game, "Vile Mutilator");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, it, fodder, glimmer, bear));
        Assert.Single(Tokens(game, P1));
        Assert.Equal(1, On(game, "Tunnel Surveyor", P1));
    }

    [Fact]
    public void Underwater_Tunnel_surveils_and_Slimy_Aquarium_manifests_with_a_counter()
    {
        var game = Start(new Do(picks: "Forest"));
        var room = Cast(game, "Underwater Tunnel // Slimy Aquarium");
        Assert.Equal(38, Library(game));
        Unlock(game, room, true);
        Assert.Equal((36, "3/3"), (Library(game), PT(game, FaceDown(game)[0].Id)));
    }

    [Fact]
    public void Roaring_Furnace_counts_the_hand_and_Steaming_Sauna_draws()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        for (var i = 0; i < 9; i++) Put(game, Bear, P0, Zone.Hand);
        var room = Cast(game, "Roaring Furnace // Steaming Sauna");
        Assert.Equal((9, Zone.Graveyard, 7), (9, In(game, foe), Kept(game, P0)));
        Unlock(game, room, true);
        Begin(game, Step.End);
        Assert.Equal(10, Hand(game));
        Begin(game, Step.End, P1);
        Assert.Equal(10, Hand(game));
        var alone = CastAs(Start(), "Roaring Furnace // Steaming Sauna");
        Assert.NotEqual(default, alone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Steaming_Sauna_lifts_the_hand_size(bool castAsSauna)
    {
        var game = Start();
        var room = castAsSauna ? CastAs(game, "Roaring Furnace // Steaming Sauna") : Cast(game, "Roaring Furnace // Steaming Sauna");
        if (!castAsSauna) { Assert.Equal(7, Kept(game, P0)); Unlock(game, room, true); }
        Assert.Equal(int.MaxValue, Kept(game, P0));
        game.MoveToZone(room, Zone.Graveyard);
        Assert.Equal(7, Kept(game, P0));
    }

    [Fact]
    public void Defiled_Crypt_answers_a_card_leaving_once_a_turn()
    {
        var game = Start(new Do("Test Bear"));
        var room = Cast(game, "Defiled Crypt // Cadaver Lab");
        var bears = Enumerable.Range(0, 4).Select(_ => Put(game, Bear, P0, Zone.Graveyard)).ToList();
        var theirs = Put(game, Bear, P1, Zone.Graveyard);
        game.MoveToZone(theirs, Zone.Exile); Settle(game);
        Assert.Empty(Tokens(game));
        Unlock(game, room, true);
        Assert.Equal((1, "2/2"), (Hand(game), PT(game, Assert.Single(Tokens(game)).Id)));
        Assert.Equal("Creature Enchantment Horror", Types(game, Tokens(game)[0].Id));
        game.MoveToZone(bears.First(x => In(game, x) == Zone.Graveyard), Zone.Exile); Settle(game);
        Assert.Single(Tokens(game));
        Next(game, P1);
        game.MoveToZone(bears.First(x => In(game, x) == Zone.Graveyard), Zone.Exile); Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Floodpits_Drowner_stuns_and_drags_down()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Put(game, Creature("Free"), P1);
        var it = Enter(game, "Floodpits Drowner");
        Assert.Equal((true, "1 stun"), (game.State.Object(foe).Tapped, Marks(game, foe)));
        Use(game, it);
        Assert.Equal(("Library,Library", 41, 41), (Zones(game, it, foe), Library(game), Library(game, P1)));
    }

    [Fact]
    public void Floodpits_Drowner_stays_if_its_target_is_gone()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Floodpits Drowner");
        Mana(game);
        game.Take(Abilities(game, it).Single(), P0);
        game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Equal("Battlefield,Exile", Zones(game, it, foe));
    }

    [Fact]
    public void Cathartic_Parting_shuffles_away_and_back()
    {
        var game = Start(new Do("Growing Dread|Dead Bear|Dead Rock|Swamp"));
        var dread = Put(game, "Growing Dread", P1);
        Delirium(game);
        Cast(game, "Cathartic Parting");
        Assert.Equal((Zone.Library, 39, 43), (In(game, dread), Library(game, P1), Library(game)));
    }

    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    public void Vanish_from_Sight_lets_the_owner_choose_the_end(string end)
    {
        var game = Start(new Do("Foe", picks: "Forest"), new Do(no: end == "top" ? null : "top"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Vanish from Sight");
        Assert.Equal((Zone.Library, end == "top" ? 0 : 40), (In(game, foe), game.State.Player(P1).Library.IndexOf(foe)));
        Assert.Equal((39, 0), (Library(game), game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Bashful_Beastie_and_Innocuous_Rat_leave_a_manifest()
    {
        var game = Start();
        Dies(game, Put(game, "Bashful Beastie"));
        Dies(game, Put(game, "Innocuous Rat"));
        Assert.Equal((2, 36), (FaceDown(game).Count, Library(game)));
        var hidden = Manifested(game, "Innocuous Rat");
        Dies(game, hidden);
        Assert.Equal(2, FaceDown(game).Count);
    }

    [Theory]
    [InlineData("Counter")]
    [InlineData("Manifest")]
    public void Twist_Reality_counters_or_manifests(string mode)
    {
        var game = Start(new Do(says: mode));
        Next(game, P1);
        var spell = Cast(game, Bear, P1, settle: false);
        Cast(game, "Twist Reality");
        Assert.Equal((mode == "Counter" ? Zone.Graveyard : Zone.Battlefield, mode == "Counter" ? 0 : 1), (In(game, spell), FaceDown(game).Count));
    }

    [Fact]
    public void Arabella_counts_her_small_friends_and_herself()
    {
        var game = Start();
        var it = Put(game, "Arabella, Abandoned Doll");
        Put(game, Bear, P0); Put(game, Creature("Big", 3, 3), P0); Put(game, Bear, P1);
        Attack(game, it);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Chainsaw_revs_once_for_creatures_that_die_together()
    {
        var game = Start(new Do("Foe|Bearer"));
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        var bearer = Put(game, Creature("Bearer"), P0);
        var it = Enter(game, "Chainsaw");
        Assert.Equal((Zone.Graveyard, "1 rev"), (In(game, foe), Marks(game, it)));
        var one = Put(game, Bear, P0); var two = Put(game, Bear, P1);
        game.DealDamage(it, TargetRef.Of(one), 2, false); game.DealDamage(it, TargetRef.Of(two), 2, false);
        Settle(game);
        Assert.Equal("2 rev", Marks(game, it));
        Mana(game);
        Use(game, it);
        Assert.Equal("4/2", PT(game, bearer));
    }

    [Fact]
    public void Overlord_of_the_Floodpits_loots_as_it_enters_and_attacks()
    {
        var game = Start();
        var it = Cast(game, "Overlord of the Floodpits");
        Assert.Equal((38, 1), (Library(game), Hand(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Attack(game, it);
        Assert.Equal((36, 2), (Library(game), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drag_to_the_Roots_is_cheap_with_delirium(bool delirious)
    {
        var game = Start(new Do("Growing Dread"));
        var dread = Put(game, "Growing Dread", P1);
        if (delirious) Delirium(game);
        var it = Put(game, "Drag to the Roots", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1)); game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(delirious, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it));
        if (!delirious) return;
        game.Take(new CastSpell(it), P0); Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, dread), Pool(game)));
    }

    [Fact]
    public void Spineseeker_Centipede_fetches_and_grows()
    {
        var game = Start();
        var it = Enter(game, "Spineseeker Centipede");
        Assert.Equal((1, 39, "2/1"), (Hand(game), Library(game), PT(game, it)));
        Delirium(game);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("Conductive Machete", "4/3")]
    [InlineData("Cursed Windbreaker", "2/2")]
    [InlineData("Dissection Tools", "4/4")]
    public void An_equipment_comes_on_a_manifest(string name, string size)
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var it = Enter(game, name);
        var hidden = Assert.Single(FaceDown(game)).Id;
        Assert.Equal((size, "2/2", hidden), (PT(game, hidden), PT(game, bear), game.State.Object(it).AttachedTo));
        Assert.Equal(name == "Cursed Windbreaker", Has(game, hidden, "Flying"));
        Assert.Equal(name == "Dissection Tools", Has(game, hidden, "Deathtouch") && Has(game, hidden, "Lifelink"));
    }

    [Fact]
    public void Dissection_Tools_moves_for_a_creature()
    {
        var game = Start(new Do("Test Bear", picks: "Fodder"));
        var bear = Put(game, Bear, P0);
        var fodder = Put(game, Creature("Fodder"), P0);
        var it = Enter(game, "Dissection Tools");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "4/4"), (In(game, fodder), PT(game, bear)));
    }

    [Fact]
    public void An_equipment_with_an_empty_library_stays_off()
    {
        var game = Start();
        foreach (var card in game.State.Player(P0).Library) game.MoveToZone(card, Zone.Exile);
        var bear = Put(game, Bear, P0);
        var it = Enter(game, "Conductive Machete");
        Assert.Equal((null, "2/2"), (game.State.Object(it).AttachedTo, PT(game, bear)));
    }

    [Fact]
    public void Cryptid_Inspector_counts_faces_down_and_up()
    {
        var game = Start();
        var it = Put(game, "Cryptid Inspector");
        var hidden = Manifested(game, "Tunnel Surveyor");
        Assert.Equal(1, Counters(game, it));
        Up(game, hidden);
        Assert.Equal(2, Counters(game, it));
        Assert.Empty(Tokens(game));
        var self = Manifested(game, "Cryptid Inspector");
        Assert.Equal((3, 0), (Counters(game, it), Counters(game, self)));
        Up(game, self);
        Assert.Equal((4, 1), (Counters(game, it), Counters(game, self)));
        Put(game, Bear, P0); Settle(game);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Disturbing_Mirth_trades_a_creature_and_pays_when_sacrificed()
    {
        var game = Start(new Do(picks: "Fodder|Disturbing Mirth"));
        var fodder = Put(game, Creature("Fodder"), P0);
        Put(game, "Glimmerlight");
        var it = Cast(game, "Disturbing Mirth");
        Assert.Equal((Zone.Graveyard, 2), (In(game, fodder), Hand(game)));
        Assert.Empty(FaceDown(game));
        Put(game, Creature("Foe"), P1);
        Cast(game, "Final Vengeance");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), FaceDown(game).Count));
        game = Start();
        Dies(game, Enter(game, "Disturbing Mirth"));
        Assert.Empty(FaceDown(game));
    }

    [Fact]
    public void Disturbing_Mirth_draws_nothing_without_a_sacrifice()
    {
        var game = Start();
        Put(game, "Forest");
        var it = Cast(game, "Disturbing Mirth");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Hand(game)));
        game = Start(new Do(yes: false));
        Put(game, Bear, P0);
        Cast(game, "Disturbing Mirth");
        Assert.Equal((1, 0), (On(game, "Test Bear"), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fanatic_of_the_Harrowing_draws_only_for_your_own_discard(bool holding)
    {
        var game = Start();
        var theirs = Put(game, Bear, P1, Zone.Hand);
        if (holding) Put(game, Bear, P0, Zone.Hand);
        Enter(game, "Fanatic of the Harrowing");
        Assert.Equal((Zone.Graveyard, holding ? 39 : 40, holding ? 1 : 0), (In(game, theirs), Library(game), Hand(game)));
    }

    [Fact]
    public void Surveillers_look_once_and_stay()
    {
        var game = Start(new Do(picks: "Forest"));
        var dog = Enter(game, "Wary Watchdog");
        Assert.Equal((39, Zone.Battlefield), (Library(game), In(game, dog)));
        Dies(game, dog);
        Assert.Equal(38, Library(game));
        var amalgam = Put(game, "Appendage Amalgam"); var fear = Put(game, "Fear of Surveillance");
        Attack(game, amalgam, fear);
        Assert.Equal((36, "Battlefield,Battlefield"), (Library(game), Zones(game, amalgam, fear)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Seized_from_Slumber_is_cheap_against_a_tapped_creature(bool tapped)
    {
        var game = Start(new Do("Foe|Other"));
        var foe = Put(game, Creature("Foe"), P1);
        Put(game, Creature("Other"), P1);
        if (tapped) game.Emit(new Tapped(foe));
        var it = Put(game, "Seized from Slumber", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(tapped, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it));
        if (!tapped) return;
        game.Take(new CastSpell(it), P0); Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, foe), Pool(game)));
    }

    [Fact]
    public void Withering_Torment_costs_two_life()
    {
        var game = Start(new Do("Growing Dread"));
        var dread = Put(game, "Growing Dread", P1);
        Cast(game, "Withering Torment");
        Assert.Equal((Zone.Graveyard, 18), (In(game, dread), Life(game)));
    }

    [Fact]
    public void Mirror_Room_copies_a_creature_as_a_reflection_too()
    {
        var game = Start(new Do("Tunnel Surveyor"));
        Enter(game, "Tunnel Surveyor");
        Cast(game, "Mirror Room // Fractured Realm");
        var copy = Tokens(game).Single(x => x.Card.Name == "Tunnel Surveyor");
        Assert.Equal("Creature Detective Human Reflection", Types(game, copy.Id));
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Fractured_Realm_doubles_triggers_of_your_permanents_only()
    {
        var game = Start(new Do("P1|Test Bear"));
        var room = CastAs(game, "Mirror Room // Fractured Realm");
        Put(game, "Tunnel Surveyor"); Settle(game);
        Assert.Equal(2, Tokens(game).Count);
        Enter(game, "Tunnel Surveyor", P1);
        Assert.Single(Tokens(game, P1));
        var bear = Put(game, Bear, P0);
        Cast(game, "Turn Inside Out");
        Dies(game, bear);
        Assert.Single(FaceDown(game));
        Assert.False(Game.FullyUnlocked(game.State.Object(room)));
    }

    [Fact]
    public void Trapped_in_the_Screen_holds_a_creature_until_it_leaves()
    {
        var game = Start(new Do("Foe"), new Do("Trapped in the Screen", yes: false));
        var foe = Put(game, Creature("Foe"), P1);
        Put(game, "Forest", P1);
        var it = Enter(game, "Trapped in the Screen");
        Assert.Equal(Zone.Exile, In(game, foe));
        Next(game, P1);
        Cast(game, "Withering Torment", P1, each: 1);
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game, P1)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData("artifact")]
    [InlineData("enchantment")]
    [InlineData("Draw")]
    public void Insidious_Fungus_does_one_of_three(string mode)
    {
        var game = Start(new Do("Rock|Growing Dread", says: mode, picks: "Swamp"));
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        var dread = Put(game, "Growing Dread", P1);
        var swamp = Put(game, "Swamp", zone: Zone.Hand);
        Settle(game);
        var it = Put(game, "Insidious Fungus");
        Use(game, it);
        Assert.Equal((Zone.Graveyard, mode == "artifact" ? Zone.Graveyard : Zone.Battlefield, mode == "enchantment" ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, rock), In(game, dread)));
        Assert.Equal((mode == "Draw" ? Zone.Battlefield : Zone.Hand, mode == "Draw" ? 39 : 40), (In(game, swamp), Library(game)));
        if (mode == "Draw") Assert.True(game.State.Object(swamp).Tapped);
    }

    [Fact]
    public void Threats_Around_Every_Corner_ramps_for_each_face_down()
    {
        var game = Start();
        Top(game, Bear);
        Enter(game, "Threats Around Every Corner");
        Assert.Equal((1, 1), (FaceDown(game).Count, game.State.Battlefield.Count(x => x.Card.Name == "Forest" && !x.FaceDown && x.Tapped)));
        Manifested(game, "Tunnel Surveyor");
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Forest" && !x.FaceDown));
    }

    [Fact]
    public void Irreverent_Gremlin_rummages_once_a_turn()
    {
        var game = Start();
        Put(game, "Irreverent Gremlin");
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        Put(game, Creature("Big", 3, 3), P0); Settle(game);
        Assert.Equal(40, Library(game));
        Put(game, Creature("Small"), P0); Settle(game);
        Assert.Equal((39, 2), (Library(game), Hand(game)));
        Put(game, Creature("Small"), P0); Settle(game);
        Assert.Equal(39, Library(game));
        Next(game, P1);
        Put(game, Creature("Small"), P0); Settle(game);
        Assert.Equal(38, Library(game));
    }

    [Fact]
    public void Overlord_of_the_Hauntwoods_makes_a_land_of_every_type()
    {
        var game = Start();
        var it = CastAs(game, "Overlord of the Hauntwoods");
        var land = Assert.Single(Tokens(game));
        Assert.Equal(("Everywhere", true, "Forest Island Land Mountain Plains Swamp", 0), (land.Card.Name, land.Tapped, Types(game, land.Id), Now(game, land.Id).Colors.Count));
        game.Emit(new Untapped(land.Id));
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(5, game.LegalActions(P0).OfType<TapForMana>().Where(x => x.Source == land.Id).Select(x => x.Color).Distinct().Count());
        Assert.DoesNotContain("Creature", Now(game, it).Types);
    }

    [Fact]
    public void Sporogenic_Infection_takes_another_creature_and_kills_what_is_hurt()
    {
        var foe = new Do(picks: "Host|Spare");
        var game = Start(new Do("Host|P1"), foe);
        var host = Put(game, Creature("Host", 5, 5), P1);
        var spare = Put(game, Creature("Spare"), P1);
        Cast(game, "Sporogenic Infection");
        Assert.Equal("Battlefield,Graveyard", Zones(game, host, spare));
        Hit(game, host, host, 1);
        Assert.Equal(Zone.Graveyard, In(game, host));
        var lone = Put(game, Creature("Host"), P1);
        Cast(game, "Sporogenic Infection");
        Assert.Equal(Zone.Battlefield, In(game, lone));
    }

    [Fact]
    public void Say_Its_Name_mills_then_returns_a_creature_or_land_card()
    {
        var game = Start(new Do(picks: "Rock|Prize"));
        Top(game, Creature("Prize")); Top(game, Thing("Rock", "{1}", "Artifact"));
        Cast(game, "Say Its Name");
        Assert.Equal((39, 1), (Library(game), Hand(game)));
        Assert.Equal("Prize", game.State.Object(game.State.Player(P0).Hand[0]).Card.Name);
        Assert.Empty(Abilities(game, game.State.Player(P0).Graveyard.First(x => game.State.Object(x).Card.Name == "Say Its Name")));
    }

    [Fact]
    public void Fear_of_Burning_Alive_burns_a_creature_with_its_own_fire()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 9), P1);
        var it = Enter(game, "Fear of Burning Alive");
        Assert.Equal((16, 0), (Life(game, P1), Hurt(game, foe)));
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal(0, Hurt(game, foe));
        Delirium(game);
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal(2, Hurt(game, foe));
        Hit(game, it, P1, 2);
        Assert.Equal((2, 10), (Hurt(game, foe), Life(game, P1)));
        Enter(game, "Fear of Burning Alive");
        Assert.Equal((6, Zone.Graveyard), (Life(game, P1), In(game, foe)));
    }

    [Fact]
    public void Hand_That_Feeds_grows_only_if_delirious_as_it_attacks()
    {
        var game = Start();
        var it = Put(game, "Hand That Feeds");
        Attack(game, it);
        Delirium(game);
        Assert.Equal("2/2", PT(game, it));
        Attack(game, it);
        Assert.Equal(("4/2", true), (PT(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spectral_Snatcher_wards_with_a_discard(bool pays)
    {
        var game = Start(second: new Do("Spectral Snatcher", yes: pays));
        var it = Put(game, "Spectral Snatcher");
        var held = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Murder", P1);
        Assert.Equal((pays ? Zone.Graveyard : Zone.Battlefield, pays ? Zone.Graveyard : Zone.Hand), (In(game, it), In(game, held)));
    }

    static ObjectId Kaito(Game game, PlayerId? of = null) { var it = Put(game, "Kaito, Bane of Nightmares", of); Settle(game); return it; }

    [Fact]
    public void Kaito_is_a_ninja_on_your_turn_and_a_planeswalker_on_theirs()
    {
        var game = Start();
        var it = Kaito(game);
        Assert.Equal(("4 loyalty", "3/4", true), (Marks(game, it), PT(game, it), Has(game, it, "Hexproof")));
        Assert.Contains("Creature", Now(game, it).Types); Assert.Contains("Ninja", Now(game, it).Subtypes);
        Next(game, P1);
        Assert.False(Has(game, it, "Hexproof"));
        Assert.Equal(["Planeswalker"], Now(game, it).Types.ToArray());
    }

    [Fact]
    public void Kaito_isnt_a_planeswalker_while_he_is_a_creature()
    {
        var game = Start();
        var it = Kaito(game);
        Hit(game, it, it, 1);
        Assert.Equal((1, "4 loyalty"), (Hurt(game, it), Marks(game, it)));
        Assert.DoesNotContain("Planeswalker", Now(game, it).Types);
    }

    [Fact]
    public void Kaito_uses_one_loyalty_ability_a_turn()
    {
        var game = Start(new Do("Foe", picks: "Forest"));
        var it = Kaito(game);
        Put(game, Creature("Foe"), P1);
        Assert.Equal(3, Abilities(game, it).Count);
        game.Take(Abilities(game, it)[0], P0); Settle(game);
        Assert.Equal(("5 loyalty", "4/5"), (Marks(game, it), PT(game, it)));
        Assert.Empty(Abilities(game, it));
        Next(game, P1); Next(game, P0);
        game.Take(Abilities(game, it)[0], P0); Settle(game);
        Assert.Equal(("6 loyalty", "5/6"), (Marks(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kaito_draws_if_the_opponent_lost_life(bool lost)
    {
        var game = Start(new Do(picks: "Forest"));
        var it = Kaito(game);
        if (lost) { Hit(game, it, P1, 1); Hit(game, it, P1, 1); }
        else { game.Emit(new LifeChanged(P1, 2, "x")); game.Emit(new LifeChanged(P0, -1, "x")); }
        game.Take(Abilities(game, it)[1], P0); Settle(game);
        Assert.Equal(("4 loyalty", lost ? 1 : 0, lost ? 37 : 38), (Marks(game, it), Hand(game), Library(game)));
    }

    [Fact]
    public void Kaito_stuns_twice_over()
    {
        var game = Start(new Do("Foe"));
        var it = Kaito(game);
        var foe = Put(game, Creature("Foe"), P1);
        game.Take(Abilities(game, it)[2], P0); Settle(game);
        Assert.Equal((true, "2 stun", "2 loyalty"), (game.State.Object(foe).Tapped, Marks(game, foe), Marks(game, it)));
        for (var i = 1; i >= 0; i--)
        {
            Next(game, P1);
            typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
            Assert.Equal((true, i == 0 ? "" : "1 stun"), (game.State.Object(foe).Tapped, Marks(game, foe)));
        }
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
        Assert.False(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Kaito_comes_by_ninjutsu_attacking()
    {
        var game = Start(new Do(picks: "Test Bear"));
        var bear = Put(game, Bear, P0);
        var it = Put(game, "Kaito, Bane of Nightmares", zone: Zone.Hand);
        Assert.Empty(Abilities(game, it));
        Attack(game, bear);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, []));
        Mana(game);
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal(("Battlefield,Hand", true, true, "4 loyalty"), (Zones(game, it, bear), game.State.Object(it).Attacking, game.State.Object(it).Tapped, Marks(game, it)));
        Clash(game);
        Assert.Equal(17, Life(game, P1));
        game.Emit(new StepBegan(Step.Main2, P0));
    }

    [Fact]
    public void Twitching_Doll_hatches_a_spider_for_every_counter()
    {
        var game = Start();
        var it = Put(game, "Twitching Doll");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var tap = game.LegalActions(P0).FirstOrDefault(x => x is ActivateAbility a && a.Source == it && !a.Text.Contains("acrifice") || x is TapForMana t && t.Source == it);
        game.Take(tap, P0); Settle(game);
        Assert.Equal((1, "1 nest", true), (Pool(game), Marks(game, it), game.State.Object(it).Tapped));
        game.Emit(new Untapped(it));
        Count(game, it, "+1/+1", 2);
        game.TapsForManaByHand = [];
        Use(game, it, "sacrifice");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("2/2", true), (PT(game, x.Id), Has(game, x.Id, "Reach"))));
    }

    [Fact]
    public void Twitching_Doll_pays_for_a_spell_and_keeps_the_nest_counter()
    {
        var game = Start();
        var it = Put(game, "Twitching Doll");
        var token = Put(game, Creature("One Drop", 1, 1, cost: "{U}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == token), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, true, "1 nest"), (In(game, token), game.State.Object(it).Tapped, Marks(game, it)));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Held")]
    [InlineData("none")]
    public void Monstrous_Emergence_uses_a_creature_chosen_or_shown(string with)
    {
        var game = Start(new Do("Foe", picks: with));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        if (with == "Mine") Put(game, Creature("Mine", 4, 4), P0);
        var held = with == "Held" ? Put(game, Creature("Held", 5, 5), P0, Zone.Hand) : default;
        Put(game, "Forest", zone: Zone.Hand);
        var it = Put(game, "Monstrous Emergence", zone: Zone.Hand);
        Assert.Equal(with != "none", CanCast(game, it));
        if (with == "none") return;
        game.Take(new CastSpell(it), P0); Settle(game);
        Assert.Equal(with == "Mine" ? 4 : 5, Hurt(game, foe));
        if (with == "Held") Assert.Equal(Zone.Hand, In(game, held));
    }

    [Fact]
    public void Fear_of_Infinity_comes_back_from_the_graveyard_to_the_hand()
    {
        var game = Start(second: new Do());
        var it = Put(game, "Fear of Infinity", zone: Zone.Graveyard);
        Put(game, "Growing Dread", P1); Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var room = Cast(game, "Glassworks // Shattered Yard");
        Assert.Equal(Zone.Hand, In(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        Unlock(game, room, true);
        Assert.Equal(Zone.Hand, In(game, it));
        game.MoveToZone(it, Zone.Battlefield); Settle(game);
        Put(game, "Trapped in the Screen"); Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink"));
    }

    [Theory]
    [InlineData("nothing", 1, 0)]
    [InlineData("down", 1, 1)]
    [InlineData("up", 1, 1)]
    [InlineData("theirs", 1, 0)]
    [InlineData("before", 1, 0)]
    public void Oblivious_Bookworm_keeps_the_card_after_a_face_turned(string how, int drawn, int hand)
    {
        var game = Start();
        Put(game, "Oblivious Bookworm");
        if (how is "down") Manifested(game, "Tunnel Surveyor");
        if (how is "up") { game.Emit(new TurnBegan(1, P1)); var it = Manifested(game, "Tunnel Surveyor"); Next(game, P0); Up(game, it); }
        if (how is "before") { Manifested(game, "Tunnel Surveyor"); Next(game, P1); Next(game, P0); }
        if (how is "theirs") { game.Manifest(Put(game, "Tunnel Surveyor", P1, Zone.Library), P1); }
        var library = Library(game);
        Begin(game, Step.End);
        Assert.Equal((library - drawn, hand), (Library(game), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unnerving_Grasp_bounces_and_manifests_even_without_a_target(bool target)
    {
        var game = Start(new Do("Foe"));
        var foe = target ? Put(game, Creature("Foe"), P1) : default;
        Cast(game, "Unnerving Grasp");
        Assert.Single(FaceDown(game));
        if (target) Assert.Equal(Zone.Hand, In(game, foe));
    }

    [Theory]
    [InlineData("sacrifice")]
    [InlineData("discard")]
    [InlineData("neither")]
    [InlineData("nothing")]
    [InlineData("calm")]
    public void Osseous_Sticktwister_makes_the_opponent_pay(string how)
    {
        var foe = new Do(picks: "Foe", says: how == "neither" ? null : how, yes: how != "neither");
        var game = Start(second: foe);
        Put(game, "Forest", P1);
        var perm = how == "nothing" ? default : Put(game, Creature("Foe"), P1);
        var held = how == "nothing" ? default : Put(game, Bear, P1, Zone.Hand);
        Put(game, "Osseous Sticktwister");
        if (how != "calm") Delirium(game);
        Begin(game, Step.End, P1);
        Assert.Equal(20, Life(game, P1));
        Begin(game, Step.End);
        var hit = how is "neither" or "nothing";
        Assert.Equal((hit ? 18 : 20, hit ? 22 : 20), (Life(game, P1), Life(game)));
        if (how != "nothing") Assert.Equal((how == "sacrifice" ? Zone.Graveyard : Zone.Battlefield, how == "discard" ? Zone.Graveyard : Zone.Hand), (In(game, perm), In(game, held)));
    }

    [Fact]
    public void Painters_Studio_lends_two_cards_and_Defaced_Gallery_strengthens_attackers()
    {
        var game = Start();
        var land = Top(game, "Swamp"); var bear = Top(game, Bear);
        var room = Cast(game, "Painter's Studio // Defaced Gallery");
        Assert.Equal("Exile,Exile", Zones(game, land, bear));
        Assert.True(CanCast(game, land) && CanCast(game, bear));
        Unlock(game, room, true);
        var one = Put(game, Bear, P0); var idle = Put(game, Bear, P0);
        Attack(game, one);
        Assert.Equal(("3/2", "2/2"), (PT(game, one), PT(game, idle)));
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, land));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, land) || CanCast(game, bear));
    }

    [Fact]
    public void Clockwork_Percussionist_lends_the_top_card()
    {
        var game = Start();
        var top = Top(game, "Swamp"); 
        Dies(game, Put(game, "Clockwork Percussionist"));
        Assert.True(CanCast(game, top));
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, top));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Growing_Dread_counts_what_you_turn_up()
    {
        var game = Start();
        Enter(game, "Growing Dread");
        Assert.Single(FaceDown(game));
        var hidden = Manifested(game, "Overlord of the Mistmoors");
        Mana(game, 8);
        Up(game, hidden);
        Assert.Equal(("7/7", 1, 0), (PT(game, hidden), Counters(game, hidden), Tokens(game).Count));
        var theirs = Put(game, "Tunnel Surveyor", P1, Zone.Library);
        game.Manifest(theirs, P1); game.TurnUp(theirs, false); Settle(game);
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void Rootwise_Survivor_wakes_a_land()
    {
        var game = Start(new Do("Swamp"));
        var land = Put(game, "Swamp");
        var it = Put(game, "Rootwise Survivor");
        Survive(game, it, tapped: false);
        Assert.Equal("", Marks(game, land));
        Survive(game, it);
        Assert.Equal(("3 +1/+1", "3/3", "Creature Elemental Land Swamp", true), (Marks(game, land), PT(game, land), Types(game, land), Has(game, land, "Haste")));
        Next(game, P1);
        Assert.True(Has(game, land, "Haste"));
        Next(game, P0);
        Assert.Equal(("3/3", false), (PT(game, land), Has(game, land, "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Beastie_Beatdown_strengthens_first_with_delirium(bool delirious)
    {
        var game = Start(new Do("Test Bear|Foe"));
        var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe", 9, 9), P1);
        if (delirious) Delirium(game);
        Cast(game, "Beastie Beatdown");
        Assert.Equal((delirious ? 4 : 2, delirious ? 2 : 0, 0), (Hurt(game, foe), Counters(game, bear), Hurt(game, bear)));
    }

    [Fact]
    public void Screaming_Nemesis_passes_the_pain_on_and_stops_life_gain()
    {
        var me = new Do("P1");
        var game = Start(me);
        var it = Put(game, "Screaming Nemesis");
        Hit(game, it, it, 5);
        Assert.Equal((Zone.Graveyard, 15), (In(game, it), Life(game, P1)));
        Assert.DoesNotContain(me.Asked, x => x.Contains("Screaming"));
    }

    [Fact]
    public void Screaming_Nemesis_stops_life_gain_for_the_player_it_burned_only()
    {
        var game = Start(new Do("P1|Foe"), new Do("Foe"));
        Put(game, Creature("Foe", 1, 9), P1);
        var it = Put(game, "Screaming Nemesis");
        Hit(game, it, it, 1);
        Next(game, P1); Next(game, P0);
        Cast(game, "Winter's Intervention", P1);
        Assert.Equal(19, Life(game, P1));
        Cast(game, "Winter's Intervention");
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Screaming_Nemesis_burning_a_creature_stops_no_life()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Hit(game, Put(game, "Screaming Nemesis"), Put(game, "Screaming Nemesis"), 2);
        Assert.Equal(2, Hurt(game, foe));
        Cast(game, "Winter's Intervention", P1);
        Assert.Equal(22, Life(game, P1));
    }

    [Theory]
    [InlineData("return")]
    [InlineData("unlock")]
    public void Ghostly_Dancers_returns_or_unlocks_and_makes_spirits(string mode)
    {
        var game = Start(new Do(says: mode, picks: "Growing Dread"));
        var dread = Put(game, "Growing Dread", zone: Zone.Graveyard);
        var room = Cast(game, "Derelict Attic // Widow's Walk");
        Enter(game, "Ghostly Dancers");
        Assert.Equal((mode == "return" ? Zone.Hand : Zone.Graveyard, mode == "unlock", mode == "unlock" ? 1 : 0), (In(game, dread), Game.FullyUnlocked(game.State.Object(room)), Tokens(game).Count));
        if (mode == "unlock") Assert.Equal(("3/1", true), (PT(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Flying")));
        Put(game, "Trapped in the Screen"); Settle(game);
        Assert.Equal(mode == "unlock" ? 2 : 1, Tokens(game).Count);
    }

    [Fact]
    public void Ghostly_Dancers_lets_you_choose_the_room()
    {
        var game = Start(new Do("Moldering Gym // Weight Room", says: "unlock", picks: "Moldering Gym // Weight Room"));
        Cast(game, "Glassworks // Shattered Yard");
        var gym = Cast(game, "Moldering Gym // Weight Room");
        Enter(game, "Ghostly Dancers");
        Assert.True(Game.FullyUnlocked(game.State.Object(gym)));
    }

    [Fact]
    public void Manifest_Dread_puts_one_card_face_down_and_one_in_the_graveyard()
    {
        var me = new Do(picks: "Second");
        var game = Start(me);
        var second = Top(game, Creature("Second", 5, 5, cost: "{G}{G}")); var first = Top(game, Creature("First"));
        Cast(game, "Manifest Dread");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true, "2/2"), (In(game, first), In(game, second), game.State.Object(second).FaceDown, PT(game, second)));
        Up(game, second);
        Assert.Equal("5/5", PT(game, second));
        foreach (var card in game.State.Player(P0).Library.Skip(1)) game.MoveToZone(card, Zone.Exile);
        Cast(game, "Manifest Dread");
        Assert.Equal((0, 1), (Library(game), FaceDown(game).Count));
    }

    [Fact]
    public void Inquisitive_Glimmer_makes_enchantments_and_doors_cheaper()
    {
        var game = Start();
        Put(game, "Inquisitive Glimmer");
        var room = Put(game, "Glassworks // Shattered Yard", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == room), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, room), Pool(game)));
        game.Emit(new ManaAdded(P0, Color.Red, 4)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(), P0); Settle(game);
        Assert.Equal((true, 0), (Game.FullyUnlocked(game.State.Object(room)), Pool(game)));
        var bear = Put(game, Bear, P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1)); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
    }

    [Fact]
    public void Widows_Walk_arms_a_lone_attacker()
    {
        var game = Start();
        CastAs(game, "Derelict Attic // Widow's Walk");
        Assert.Equal((20, 0), (Life(game), Hand(game)));
        var bear = Put(game, Bear, P0); var other = Put(game, Bear, P0);
        Attack(game, bear, other);
        Assert.Equal("2/2", PT(game, bear));
        Next(game, P1); Next(game, P0);
        game.Emit(new CombatEnded());
        Attack(game, bear);
        Assert.Equal(("3/2", true), (PT(game, bear), Has(game, bear, "Deathtouch")));
    }

    [Fact]
    public void Acrobatic_Cheerleader_learns_to_fly_once_in_a_life()
    {
        var game = Start();
        var it = Put(game, "Acrobatic Cheerleader");
        Survive(game, it, tapped: false);
        Assert.Equal("", Marks(game, it));
        Survive(game, it);
        Assert.Equal(("1 flying", true), (Marks(game, it), Has(game, it, "Flying")));
        Next(game, P1); Next(game, P0);
        Survive(game, it);
        Assert.Equal("1 flying", Marks(game, it));
        game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield); Settle(game);
        Survive(game, it);
        Assert.Equal("1 flying", Marks(game, it));
    }

    [Fact]
    public void Sheltered_by_Ghosts_exiles_and_shelters()
    {
        var game = Start(new Do("Test Bear|Foe"), new Do("Test Bear", yes: false));
        var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe"), P1); Put(game, "Forest", P1);
        var it = Cast(game, "Sheltered by Ghosts");
        Assert.Equal((Zone.Exile, "3/2", true), (In(game, foe), PT(game, bear), Has(game, bear, "Lifelink")));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, bear));
        Dies(game, bear);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Sheltered_by_Ghosts_gone_before_its_trigger_exiles_nothing()
    {
        var game = Start(new Do("Test Bear|Foe"));
        var bear = Put(game, Bear, P0); var foe = Put(game, Creature("Foe"), P1);
        var it = Cast(game, "Sheltered by Ghosts", settle: false);
        game.ResolveStack(1);
        game.CheckStateAndTriggers();
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Scorching_Dragonfire_exiles_a_recurring_glimmer()
    {
        var game = Start(new Do("Enduring Courage"));
        var it = Put(game, "Enduring Courage", P1);
        Cast(game, "Scorching Dragonfire");
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("land")]
    [InlineData("land declined")]
    [InlineData("spell")]
    [InlineData("calm")]
    public void Wickerfolk_Thresher_takes_the_top_card(string how)
    {
        var game = Start(new Do(yes: how != "land declined"));
        var top = how == "spell" ? Top(game, Bear) : Top(game, "Swamp");
        if (how != "calm") Delirium(game);
        Attack(game, Put(game, "Wickerfolk Thresher"));
        Assert.Equal(how == "land" ? Zone.Battlefield : how == "calm" ? Zone.Library : Zone.Hand, In(game, top));
        if (how == "land") Assert.False(game.State.Object(top).Tapped);
    }

    [Fact]
    public void Unable_to_Scream_silences_and_seals()
    {
        var me = new Do("Fear of Falling");
        var game = Start(me);
        var fear = Put(game, "Fear of Falling", P1);
        Cast(game, "Unable to Scream");
        Assert.Equal(("0/2", false, "Artifact Creature Enchantment Nightmare Toy"), (PT(game, fear), Has(game, fear, "Flying"), Types(game, fear)));
        var hidden = Manifested(game, "Tunnel Surveyor");
        Assert.Contains(hidden, FaceUps(game));
        var aura = Put(game, "Unable to Scream", P1, Zone.Hand);
        game.MoveToZone(aura, Zone.Battlefield, P1, attachTo: hidden); Settle(game);
        Assert.Equal("0/2", PT(game, hidden));
        Assert.DoesNotContain(hidden, FaceUps(game));
        game.MoveToZone(aura, Zone.Graveyard); Settle(game);
        Assert.Contains(hidden, FaceUps(game));
    }

    [Fact]
    public void Vicious_Clown_and_Unsettling_Twins()
    {
        var game = Start();
        var clown = Put(game, "Vicious Clown");
        Enter(game, "Unsettling Twins");
        Assert.Single(FaceDown(game));
        Assert.Equal("6/3", PT(game, clown));
        Put(game, Creature("Big", 3, 3), P0); Settle(game);
        Assert.Equal("6/3", PT(game, clown));
    }

    [Theory]
    [InlineData("enchantment", true)]
    [InlineData("creature", false)]
    [InlineData("face up", true)]
    [InlineData("door", true)]
    public void Creeping_Peeper_pays_only_for_some_things(string what, bool can)
    {
        var game = Start();
        Put(game, "Creeping Peeper");
        var card = what switch { "enchantment" => Put(game, "Unable to Scream", zone: Zone.Hand), "creature" => Put(game, Creature("Blue", cost: "{U}"), P0, Zone.Hand), "face up" => ManifestedAs(game, Creature("Blue", cost: "{U}")), _ => default };
        if (what == "door")
        {
            game.Emit(new ManaAdded(P0, Color.Blue, 5)); game.Emit(new PriorityGiven(P0));
            var room = Put(game, "Bottomless Pool // Locker Room", zone: Zone.Hand);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == room && x.Alternative != -1), P0); Settle(game);
            Assert.Equal(0, Pool(game));
        }
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        Assert.Equal(can, what is "door" ? actions.OfType<UnlockDoor>().Any() : what is "face up" ? actions.OfType<TurnFaceUp>().Any() : actions.OfType<CastSpell>().Any(x => x.Card == card));
    }


    static ObjectId ManifestedAs(Game game, CardDefinition card) { var id = Put(game, card, P0, Zone.Library); game.Manifest(id, P0); Settle(game); return id; }

    [Fact]
    public void Jump_Scare_makes_a_flying_enchantment_without_setting_off_eerie()
    {
        var game = Start(new Do("Gremlin Tamer"));
        var it = Put(game, "Gremlin Tamer");
        Cast(game, "Jump Scare");
        Assert.Equal(("4/4", true, "Creature Enchantment Horror Human Scout", 0), (PT(game, it), Has(game, it, "Flying"), Types(game, it), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal(("2/2", "Creature Human Scout"), (PT(game, it), Types(game, it)));
    }

    [Fact]
    public void Erratic_Apparition_and_Gremlin_Tamer_see_each_enchantment_and_the_last_door()
    {
        var game = Start();
        var it = Put(game, "Erratic Apparition"); Put(game, "Gremlin Tamer");
        var room = Cast(game, "Glassworks // Shattered Yard");
        Assert.Equal(("2/4", 1), (PT(game, it), Tokens(game).Count));
        Unlock(game, room, true);
        Assert.Equal(("3/5", 2), (PT(game, it), Tokens(game).Count));
        Enter(game, "Inquisitive Glimmer", P1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Under_the_Skin_can_return_what_it_put_in_the_graveyard()
    {
        var game = Start(new Do(picks: "First|Second"));
        Top(game, Creature("Second")); Top(game, Creature("First"));
        Cast(game, "Under the Skin");
        Assert.Equal((1, 1), (FaceDown(game).Count, Hand(game)));
        Assert.Equal("Second", game.State.Object(game.State.Player(P0).Hand[0]).Card.Name);
    }

    // The cards together.

    static ObjectId ScreenedRoom(Game game, string name)
    {
        var room = Cast(game, name);
        var screen = Put(game, "Trapped in the Screen", P1); Settle(game);
        Assert.Equal(Zone.Exile, In(game, room));
        game.MoveToZone(screen, Zone.Graveyard); Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, room));
        return room;
    }

    [Fact]
    public void A_room_returned_by_an_effect_has_both_doors_locked_and_opens_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        ScreenedRoom(game, "Glassworks // Shattered Yard");
        Assert.Equal(4, Hurt(game, foe));
        Begin(game, Step.End);
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void A_room_with_both_doors_locked_opens_them_one_at_a_time()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        var room = ScreenedRoom(game, "Glassworks // Shattered Yard");
        Assert.Equal(2, Doors(game).Count);
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().First(x => x.Room == room), P0); Settle(game);
        Assert.False(Game.FullyUnlocked(game.State.Object(room)));
        Assert.Single(Doors(game));
    }

    [Fact]
    public void A_room_with_both_doors_locked_has_no_abilities()
    {
        var game = Start();
        ScreenedRoom(game, "Defiled Crypt // Cadaver Lab");
        game.MoveToZone(Put(game, Bear, P0, Zone.Graveyard), Zone.Exile); Settle(game);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Doors_open_only_at_sorcery_speed()
    {
        var game = Start();
        var room = Cast(game, "Glassworks // Shattered Yard");
        Assert.Single(Doors(game));
        Cast(game, "Glimmerburst", settle: false);
        Assert.Empty(Doors(game));
        Settle(game);
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        Assert.Empty(Doors(game));
        Next(game, P1);
        Assert.Empty(Doors(game));
        Assert.Equal(1, Game.UnlockedDoorsOf(game.State.Object(room)));
    }

    [Fact]
    public void Fractured_Realm_doubles_what_its_own_opening_sets_off()
    {
        var game = Start(new Do("Erratic Apparition"));
        var it = Put(game, "Erratic Apparition");
        var room = Cast(game, "Mirror Room // Fractured Realm");
        Assert.Equal(("2/4", 1), (PT(game, it), Tokens(game).Count));
        Next(game, P1); Next(game, P0);
        Unlock(game, room, true);
        Assert.Equal("3/5", PT(game, it));
        Assert.Equal("3/5", PT(game, Tokens(game)[0].Id));
        CastAs(game, "Glassworks // Shattered Yard");
        Assert.Equal("5/7", PT(game, it));
        Begin(game, Step.End);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Mirror_Room_unlocked_after_Fractured_Realm_copies_twice()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, Bear, P0);
        var room = CastAs(game, "Mirror Room // Fractured Realm");
        Unlock(game, room, false);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void A_copy_of_an_overlord_is_a_creature_and_a_copy_of_a_manifest_is_a_blank()
    {
        var game = Start(new Do("Overlord of the Floodpits"));
        Enter(game, "Overlord of the Floodpits");
        Cast(game, "Mirror Room // Fractured Realm");
        var copy = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("", "5/3", 36), (Marks(game, copy), PT(game, copy), Library(game)));
        game = Start();
        var hidden = Manifested(game, "Tunnel Surveyor");
        Cast(game, "Mirror Room // Fractured Realm");
        copy = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2", "Creature Reflection", false), (PT(game, copy), Types(game, copy), game.State.Object(copy).FaceDown));
        Assert.Equal([hidden], FaceUps(game));
    }

    [Fact]
    public void An_impending_overlord_isnt_a_target_for_a_creature_spell_but_is_an_enchantment()
    {
        var me = new Do("Overlord of the Mistmoors");
        var game = Start(me, new Do("Overlord of the Mistmoors", picks: "Overlord of the Mistmoors"));
        var it = CastAs(game, "Overlord of the Mistmoors");
        foreach (var token in Tokens(game)) game.MoveToZone(token.Id, Zone.Exile);
        Assert.False(CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1));
        Assert.False(CanCast(game, Put(game, "Unable to Scream", zone: Zone.Hand)));
        var screen = Enter(game, "Trapped in the Screen", P1);
        Assert.Equal(Zone.Exile, In(game, it));
        game.MoveToZone(screen, Zone.Graveyard); Settle(game);
        Assert.Equal(("", "6/6", 2), (Marks(game, it), PT(game, it), Tokens(game).Count));
        Attack(game, it);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void A_manifested_overlord_turned_up_neither_enters_nor_keeps_time()
    {
        var game = Start();
        var it = Manifested(game, "Overlord of the Floodpits");
        Up(game, it);
        Assert.Equal(("", "5/3", 40), (Marks(game, it), PT(game, it), Library(game)));
        Begin(game, Step.End);
        Assert.Equal("5/3", PT(game, it));
        Attack(game, it);
        Assert.Equal(38, Library(game));
    }

    [Fact]
    public void Unable_to_Scream_on_an_overlord_stops_its_attack_trigger()
    {
        var game = Start(new Do("Overlord of the Floodpits"));
        var it = Enter(game, "Overlord of the Floodpits", P1);
        Cast(game, "Unable to Scream");
        var library = Library(game, P1);
        Next(game, P1);
        Attack(game, it);
        Assert.Equal((library, "0/2", false), (Library(game, P1), PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Manifesting_an_enchantment_isnt_eerie()
    {
        var game = Start();
        Put(game, "Gremlin Tamer");
        var hidden = Manifested(game, "Inquisitive Glimmer");
        Assert.Empty(Tokens(game));
        Up(game, hidden);
        Assert.Empty(Tokens(game));
        Put(game, "Growing Dread"); Settle(game);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void A_glimmer_token_and_an_aura_set_off_eerie()
    {
        var game = Start(new Do("Gremlin Tamer"));
        Put(game, "Gremlin Tamer");
        Cast(game, "Glimmerburst");
        Assert.Equal(2, Tokens(game).Count);
        Cast(game, "Shardmage's Rescue");
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Enduring_Courage_paid_as_a_cost_comes_back()
    {
        var game = Start(new Do("Foe", picks: "Enduring Courage"));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Put(game, "Enduring Courage");
        Cast(game, "Final Vengeance");
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, foe), In(game, it)));
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Final Vengeance");
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, foe), In(game, it)));
    }

    [Fact]
    public void A_stolen_glimmer_sacrificed_goes_back_to_its_owner()
    {
        var game = Start(new Do("Enduring Courage|Foe", picks: "Enduring Courage"));
        var it = Put(game, "Enduring Courage", P1);
        Put(game, Creature("Foe"), P1);
        Cast(game, "Vengeful Possession");
        Assert.Equal(P0, game.State.Object(it).Controller);
        Cast(game, "Final Vengeance");
        Assert.Equal((Zone.Battlefield, P1, false), (In(game, it), game.State.Object(it).Controller, Now(game, it).Types.Contains("Creature")));
    }

    [Fact]
    public void Screaming_Nemesis_hurt_by_two_blockers_at_once_screams_once()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Screaming Nemesis");
        var one = Put(game, Bear, P1); var two = Put(game, Bear, P1);
        Attack(game, it);
        Block(game, (one, it), (two, it));
        var stacked = game.Log.OfType<Triggered>().Count();
        Clash(game);
        Assert.Equal((Zone.Graveyard, 16, 1), (In(game, it), Life(game, P1), game.Log.OfType<Triggered>().Count() - stacked));
    }

    [Fact]
    public void Fear_of_Lost_Teeth_wakes_the_nemesis()
    {
        var game = Start(new Do("Screaming Nemesis|P1"));
        Put(game, "Screaming Nemesis");
        Dies(game, Put(game, "Fear of Lost Teeth"));
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Shattered_Yard_feeds_Fear_of_Burning_Alive()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Put(game, "Fear of Burning Alive"); Delirium(game);
        CastAs(game, "Glassworks // Shattered Yard");
        var before = Hurt(game, foe);
        Begin(game, Step.End);
        Assert.Equal(before + 1, Hurt(game, foe));
    }

    [Fact]
    public void Arabella_and_Midnight_Mayhem_drain_for_four()
    {
        var game = Start();
        var it = Put(game, "Arabella, Abandoned Doll");
        Cast(game, "Midnight Mayhem");
        Attack(game, [it, .. Tokens(game).Select(x => x.Id)]);
        Assert.Equal((24, 16), (Life(game), Life(game, P1)));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Clash(game);
        Assert.Equal((27, 12), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Floodpits_Drowner_drags_down_what_Meat_Locker_stunned()
    {
        var game = Start(new Do("Foe|Other"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Meat Locker // Drowned Diner");
        var it = Put(game, "Floodpits Drowner");
        Use(game, it);
        Assert.Equal("Library,Library", Zones(game, it, foe));
    }

    [Fact]
    public void Stun_counters_go_one_an_untap_step()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Meat Locker // Drowned Diner");
        game.PlayTurn(P1);
        Assert.Equal((true, "1 stun"), (game.State.Object(foe).Tapped, Marks(game, foe)));
        game.PlayTurn(P0);
        Assert.Equal("1 stun", Marks(game, foe));
        game.PlayTurn(P1);
        Assert.Equal((true, ""), (game.State.Object(foe).Tapped, Marks(game, foe)));
        game.PlayTurn(P1);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Id == foe));
    }

    [Fact]
    public void A_survivor_that_attacked_survives_in_a_real_turn()
    {
        var game = Start();
        Put(game, "Cautious Survivor");
        game.PlayTurn(P0);
        Assert.Equal((22, 16), (Life(game), Life(game, P1)));
        game.PlayTurn(P1);
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void An_overlord_keeps_time_in_real_turns()
    {
        var game = Start();
        var it = CastAs(game, "Overlord of the Hauntwoods");
        for (var i = 3; i >= 0; i--)
        {
            game.PlayTurn(P1);
            game.PlayTurn(P0);
            Assert.Equal(i == 0 ? "" : i + " time", Marks(game, it));
            Assert.Equal(20, Life(game, P1));
        }
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal((14, 2), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Turn_Inside_Out_on_an_attacker_that_trades()
    {
        var game = Start(new Do("Innocuous Rat"));
        var rat = Put(game, "Innocuous Rat");
        var wall = Put(game, Creature("Wall", 2, 4), P1);
        Attack(game, rat);
        Block(game, (wall, rat));
        Cast(game, "Turn Inside Out");
        Clash(game);
        Assert.Equal(("Graveyard,Graveyard", 2), (Zones(game, rat, wall), FaceDown(game).Count));
    }

    [Fact]
    public void Broodspinner_and_the_Swarmweaver_with_a_full_graveyard()
    {
        var game = Start(new Do("nothing", few: true));
        Enter(game, "The Swarmweaver");
        var it = Put(game, "Broodspinner");
        Put(game, Thing("Rock", "{1}", "Artifact"), P0, Zone.Graveyard); Put(game, "Growing Dread", zone: Zone.Graveyard); Put(game, "Swamp", zone: Zone.Graveyard);
        Assert.Equal("2/3", PT(game, it));
        Mana(game);
        Use(game, it);
        Assert.Equal(6, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("2/2", PT(game, x.Id)));
    }

    [Fact]
    public void Delirium_lost_in_combat_kills_what_it_kept_alive()
    {
        var game = Start();
        var it = Put(game, "Wildfire Wickerfolk");
        var dead = Delirium(game);
        Hit(game, it, it, 2);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.MoveToZone(dead[3], Zone.Exile); Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void An_enchantment_creature_and_a_room_count_for_delirium()
    {
        var game = Start();
        var it = Put(game, "Wildfire Wickerfolk");
        Put(game, "Fear of Lost Teeth", zone: Zone.Graveyard); Put(game, "Glassworks // Shattered Yard", zone: Zone.Graveyard);
        Put(game, "Swamp", zone: Zone.Graveyard);
        Assert.Equal("3/2", PT(game, it));
        Put(game, "Piggy Bank", zone: Zone.Graveyard);
        Assert.Equal("4/3", PT(game, it));
    }

    [Fact]
    public void Fear_of_Isolation_picks_a_room_up_to_cast_again()
    {
        var game = Start(new Do("Foe", picks: "Bottomless Pool // Locker Room"));
        var room = Cast(game, "Bottomless Pool // Locker Room");
        Unlock(game, room, true);
        Cast(game, "Fear of Isolation");
        Assert.Equal((Zone.Hand, null), (In(game, room), game.State.Object(room).Chosen(Game.DoorsChoice)));
        var foe = Put(game, Creature("Foe"), P1);
        Mana(game); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == room && x.Alternative == -1), P0); Settle(game);
        Assert.Equal((Zone.Hand, 1), (In(game, foe), Game.UnlockedDoorsOf(game.State.Object(room))));
    }

    [Fact]
    public void A_room_sacrificed_in_answer_to_its_own_trigger_still_burns()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        var rager = Put(game, "Intruding Soulrager");
        Cast(game, "Glassworks // Shattered Yard", settle: false);
        game.ResolveStack(1); game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.Take(Abilities(game, rager).Single(), P0);
        Settle(game);
        Assert.Equal((4, 18, 1), (Hurt(game, foe), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void An_equipped_manifest_turned_up_keeps_its_equipment()
    {
        var game = Start(new Do(picks: "Tunnel Surveyor"));
        Top(game, "Swamp"); Top(game, "Tunnel Surveyor");
        var it = Enter(game, "Cursed Windbreaker");
        var hidden = Assert.Single(FaceDown(game)).Id;
        Up(game, hidden);
        Assert.Equal((hidden, true, 0), (game.State.Object(it).AttachedTo, Has(game, hidden, "Flying"), Tokens(game).Count));
    }

    [Fact]
    public void Threats_and_Growing_Dread_and_the_Inspector_all_see_one_manifest()
    {
        var game = Start(new Do(picks: "Bashful Beastie"));
        Put(game, "Threats Around Every Corner"); Settle(game);
        var inspector = Put(game, "Cryptid Inspector");
        var forests = On(game, "Forest");
        Top(game, "Bashful Beastie");
        Enter(game, "Growing Dread");
        var beast = game.State.Battlefield.Single(x => x.Card.Name == "Bashful Beastie").Id;
        Assert.Equal((forests + 1, 1), (On(game, "Forest"), Counters(game, inspector)));
        Up(game, beast);
        Assert.Equal((2, "6/5"), (Counters(game, inspector), PT(game, beast)));
    }

    [Fact]
    public void Surgical_Suite_returns_Unsettling_Twins_no_more_than_three()
    {
        var game = Start(new Do("Unsettling Twins|Glimmer Seeker"));
        var twins = Put(game, "Unsettling Twins", zone: Zone.Graveyard); var seeker = Put(game, "Glimmer Seeker", zone: Zone.Graveyard);
        Cast(game, "Surgical Suite // Hospital Room");
        Assert.Equal("Graveyard,Battlefield", Zones(game, twins, seeker));
    }

    [Fact]
    public void Emerge_and_Vile_Mutilator_and_Shroudstomper()
    {
        var foe = new Do(picks: "Foe");
        var game = Start(new Do("Vile Mutilator|Shroudstomper"), foe);
        Put(game, "Vile Mutilator", zone: Zone.Graveyard);
        var victim = Put(game, Creature("Foe"), P1);
        Cast(game, "Emerge from the Cocoon");
        Assert.Equal((Zone.Graveyard, 23), (In(game, victim), Life(game)));
        Put(game, "Shroudstomper", zone: Zone.Graveyard);
        Cast(game, "Live or Die");
        Assert.Equal((25, 18, 1), (Life(game), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Kaito_takes_the_overlords_place_and_draws_for_the_damage()
    {
        var game = Start(new Do(picks: "Fear of Infinity"));
        var fear = Put(game, "Fear of Infinity"); var other = Put(game, Bear, P0);
        var it = Put(game, "Kaito, Bane of Nightmares", zone: Zone.Hand);
        Attack(game, fear, other);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0)); game.Emit(new BlockersDeclared(P1, []));
        Mana(game); game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Clash(game);
        Assert.Equal((Zone.Hand, 15), (In(game, fear), Life(game, P1)));
        game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.Main2, P0));
        var hand = Hand(game);
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("urveil") || x.Text.Contains("KeywordAction")), P0); Settle(game);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Osseous_Sticktwister_is_fed_by_a_mirthless_opponent()
    {
        var foe = new Do(picks: "Disturbing Mirth", says: "sacrifice");
        var game = Start(second: foe);
        var mirth = Put(game, "Disturbing Mirth", P1);
        Put(game, "Osseous Sticktwister"); Delirium(game);
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 20, 1), (In(game, mirth), Life(game, P1), FaceDown(game, P1).Count));
    }

    [Fact]
    public void Veteran_Survivor_empties_the_other_graveyard_of_its_delirium()
    {
        var game = Start(new Do("Dead Rock"));
        var foe = Put(game, "Wildfire Wickerfolk", P1); Delirium(game, P1);
        Assert.Equal("4/3", PT(game, foe));
        Survive(game, Put(game, "Veteran Survivor"));
        Assert.Equal("3/2", PT(game, foe));
    }

    [Fact]
    public void Monstrous_Emergence_cant_choose_an_impending_overlord_but_can_show_one()
    {
        var game = Start(new Do("Foe", picks: "Overlord of the Hauntwoods"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        CastAs(game, "Overlord of the Hauntwoods");
        var spell = Put(game, "Monstrous Emergence", zone: Zone.Hand);
        Assert.False(CanCast(game, spell));
        Put(game, "Overlord of the Hauntwoods", zone: Zone.Hand);
        Assert.True(CanCast(game, spell));
        game.Take(new CastSpell(spell), P0); Settle(game);
        Assert.Equal(6, Hurt(game, foe));
    }

    [Fact]
    public void A_manifest_bounced_is_shown_and_starts_afresh()
    {
        var game = Start(new Do("Tunnel Surveyor"));
        var it = Manifested(game, "Tunnel Surveyor");
        Cast(game, "Unnerving Grasp");
        Assert.Equal((Zone.Hand, false), (In(game, it), game.State.Object(it).FaceDown));
        game.MoveToZone(it, Zone.Battlefield); Settle(game);
        Assert.Single(Tokens(game));
        Assert.DoesNotContain(it, FaceUps(game));
    }

    [Fact]
    public void Baseball_Bat_makes_a_lone_survivor_survive()
    {
        var game = Start(new Do("Foe|Veteran Survivor|Dead Bear"));
        var foe = Put(game, Creature("Foe"), P1); Delirium(game, P1);
        var it = Put(game, "Veteran Survivor");
        Enter(game, "Baseball Bat");
        game.PlayTurn(P0);
        Assert.Equal((17, 3, "3/2"), (Life(game, P1), game.State.Player(P1).Graveyard.Count, PT(game, it)));
        Assert.True(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Chainsaw_and_a_treasure_dog()
    {
        var game = Start(new Do("Piggy Bank"));
        var pig = Put(game, "Piggy Bank");
        var saw = Enter(game, "Chainsaw");
        Assert.Equal((Zone.Graveyard, 1, "1 rev"), (In(game, pig), Tokens(game).Count, Marks(game, saw)));
        game.MoveToZone(Tokens(game)[0].Id, Zone.Graveyard); Settle(game);
        Assert.Equal("1 rev", Marks(game, saw));
    }

    [Fact]
    public void Insidious_Fungus_and_a_shelter_give_back_what_was_taken()
    {
        var game = Start(new Do("Sheltered by Ghosts", says: "enchantment"), new Do("Test Bear|Foe"));
        var foe = Put(game, Creature("Foe"), P0); Put(game, Bear, P1);
        Next(game, P1);
        Cast(game, "Sheltered by Ghosts", P1);
        Assert.Equal(Zone.Exile, In(game, foe));
        Next(game, P0);
        Use(game, Put(game, "Insidious Fungus"));
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Toby_and_two_glimmers_and_a_gremlin_take_wing()
    {
        var game = Start();
        Put(game, "Gremlin Tamer");
        Enter(game, "Toby, Beastie Befriender");
        Cast(game, "Glimmerburst");
        Assert.False(Has(game, Tokens(game)[0].Id, "Flying"));
        Cast(game, "Glimmerburst");
        Assert.Equal(5, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        Assert.False(Has(game, Find(game, "Gremlin Tamer"), "Flying"));
    }

    static ObjectId Find(Game game, string name) => game.State.Battlefield.First(x => x.Card.Name == name).Id;

    [Fact]
    public void Screaming_Nemesis_double_blocked_in_a_real_turn_screams_once()
    {
        var game = Start(new Do("P1"), new GreedyAgent(attacks: false, blocks: true));
        Put(game, "Screaming Nemesis");
        Put(game, Bear, P1); Put(game, Bear, P1);
        game.PlayTurn(P0);
        Assert.Equal(16, Life(game, P1));
        Assert.Single(game.Log.OfType<Triggered>());
    }

    [Theory]
    [InlineData("Swamp")]
    [InlineData("Twitching Doll")]
    [InlineData("Creeping Peeper")]
    public void A_face_down_mana_source_makes_none(string name)
    {
        var game = Start();
        var it = Manifested(game, name);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is TapForMana t && t.Source == it || x is ActivateAbility a && a.Source == it);
        game.TapsForManaByHand = [];
        var cheap = Put(game, Creature("Black", cost: "{B}"), P0, Zone.Hand); var blue = Put(game, "Unable to Scream", zone: Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == cheap || x.Card == blue);
    }

    [Theory]
    [InlineData("Shardmage's Rescue")]
    [InlineData("Kaito, Bane of Nightmares")]
    [InlineData("Glimmerlight")]
    [InlineData("Murder")]
    [InlineData("Growing Dread")]
    [InlineData("Fear of Infinity")]
    [InlineData("Glassworks // Shattered Yard")]
    [InlineData("Overlord of the Mistmoors")]
    public void Any_card_face_down_is_a_plain_two_two(string name)
    {
        var game = Start();
        var it = Manifested(game, name);
        Assert.Equal((Zone.Battlefield, "2/2", "Creature", "", 1), (In(game, it), PT(game, it), Types(game, it), Marks(game, it), game.State.Battlefield.Count()));
        Begin(game, Step.End);
        Assert.Equal((20, 40, true), (Life(game, P1), Library(game), game.State.Object(it).FaceDown));
        Assert.Equal(name.StartsWith("Fear") || name.StartsWith("Overlord"), FaceUps(game, 9).Contains(it));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, false), (In(game, it), game.State.Object(it).FaceDown));
    }

    [Fact]
    public void A_card_lent_as_it_dies_on_their_turn_lasts_through_yours()
    {
        var game = Start();
        Next(game, P1);
        var top = Top(game, "Swamp"); var next = Top(game, "Swamp");
        Dies(game, Put(game, "Clockwork Percussionist")); Dies(game, Put(game, "Clockwork Percussionist"));
        Next(game, P0);
        Assert.True(CanCast(game, top) && CanCast(game, next));
        game.Take(new PlayLand(top), P0);
        Assert.False(CanCast(game, next));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, next));
    }

    [Fact]
    public void Kaito_can_be_attacked_on_their_turn_and_falls_as_a_creature_on_yours()
    {
        var foe = new Do("Kaito, Bane of Nightmares");
        var game = Start(second: foe);
        var it = Kaito(game);
        Put(game, Creature("Foe"), P1);
        Next(game, P1);
        Assert.Equal("Foe>P0|Foe>Kaito, Bane of Nightmares", string.Join("|", Offered(game, foe).Split('|').Order(StringComparer.Ordinal).Reverse()));
        game.Emit(new CombatEnded());
        Hit(game, it, it, 1);
        Assert.Equal("3 loyalty", Marks(game, it));
        Next(game, P0);
        Hit(game, it, it, 4);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Defiled_Crypt_and_Fear_of_Infinity_go_round_once()
    {
        var game = Start();
        CastAs(game, "Defiled Crypt // Cadaver Lab");
        var fear = Put(game, "Fear of Infinity", zone: Zone.Graveyard);
        var crypt = Cast(game, "Defiled Crypt // Cadaver Lab");
        Assert.Equal((Zone.Hand, 1), (In(game, fear), Tokens(game).Count));
        game.MoveToZone(fear, Zone.Graveyard);
        Enter(game, "Tunnel Surveyor");
        Assert.Equal((Zone.Hand, 2), (In(game, fear), Tokens(game).Count));
        Assert.Equal(1, Game.UnlockedDoorsOf(game.State.Object(crypt)));
    }

    [Fact]
    public void Vengeful_Possession_with_an_empty_hand_draws_nothing()
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Foe"), P1);
        Cast(game, "Vengeful Possession");
        Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Vanish_from_Sight_takes_a_token_a_room_and_nothing_if_its_target_is_gone()
    {
        var game = Start(new Do("Glimmer|Glassworks // Shattered Yard|Foe", picks: "Forest"), new Do());
        Enter(game, "Tunnel Surveyor", P1);
        var token = Tokens(game, P1).Single();
        game.State.Battlefield.Where(x => x.Card.Name == "Tunnel Surveyor").ToList().ForEach(x => game.MoveToZone(x.Id, Zone.Exile));
        Cast(game, "Vanish from Sight");
        Assert.Empty(Tokens(game, P1));
        Assert.Equal((40, 39), (Library(game, P1), Library(game)));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Vanish from Sight", settle: false);
        game.MoveToZone(foe, Zone.Exile); Settle(game);
        Assert.Equal(39, Library(game));
    }

    [Fact]
    public void Tobys_beast_doesnt_block_alone()
    {
        var game = Start(new GreedyAgent(attacks: false, blocks: true));
        var toby = Enter(game, "Toby, Beastie Befriender");
        game.MoveToZone(toby, Zone.Exile);
        Put(game, Bear, P1);
        game.PlayTurn(P1);
        Assert.Equal(18, Life(game));
        Put(game, Bear, P0); Put(game, Creature("Other"), P1);
        game.PlayTurn(P1);
        Assert.Equal(16, Life(game));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Say_Its_Name_needs_two_more_of_itself(int others, bool can)
    {
        var game = Start();
        var it = Put(game, "Say Its Name", zone: Zone.Graveyard);
        for (var i = 0; i < others; i++) Put(game, "Say Its Name", zone: Zone.Graveyard);
        Assert.Equal(can, Abilities(game, it).Count > 0);
        if (!can) return;
        game.Take(Abilities(game, it)[0], P0); Settle(game);
        Assert.Empty(game.State.Player(P0).Graveyard);
    }

    [Fact]
    public void Dont_Make_a_Sound_on_a_room_and_a_room_paid_for()
    {
        var game = Start(new Do(picks: "Forest"), new Do("Foe", yes: false));
        Put(game, Creature("Foe"), P0);
        Next(game, P1);
        var room = Cast(game, "Glassworks // Shattered Yard", P1, settle: false);
        Cast(game, "Don't Make a Sound");
        Assert.Equal((Zone.Graveyard, 40), (In(game, room), Library(game)));
    }

    [Fact]
    public void A_fresh_soulrager_cant_tap_and_a_fresh_doll_neither()
    {
        var game = Start();
        CastAs(game, "Glassworks // Shattered Yard");
        Assert.Empty(Abilities(game, Cast(game, "Intruding Soulrager")));
        Assert.Empty(Abilities(game, Cast(game, "Twitching Doll")));
    }

    [Fact]
    public void The_land_Everywhere_pays_every_color()
    {
        var game = Start();
        CastAs(game, "Overlord of the Hauntwoods");
        var land = Tokens(game)[0].Id;
        game.Emit(new Untapped(land));
        Next(game, P1); Next(game, P0);
        Assert.Equal(0, Pool(game));
        foreach (var cost in new[] { "{W}", "{U}", "{B}", "{R}", "{G}" })
        {
            var card = Put(game, Creature("Drop", cost: cost), P0, Zone.Hand);
            game.Emit(new PriorityGiven(P0));
            Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
        }
    }

    [Fact]
    public void Two_overlords_and_a_looter_in_a_real_end_step()
    {
        var game = Start();
        var one = CastAs(game, "Overlord of the Floodpits"); var two = CastAs(game, "Overlord of the Mistmoors");
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(("3 time", "3 time"), (Marks(game, one), Marks(game, two)));
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Delirium_reached_after_the_attack_is_too_late()
    {
        var game = Start(new Do(picks: "Swamp"));
        foreach (var card in Delirium(game).Where(x => game.State.Object(x).Card.Name == "Swamp")) game.MoveToZone(card, Zone.Exile);
        Top(game, "Swamp");
        var feeder = Put(game, "Hand That Feeds"); var thresher = Put(game, "Wickerfolk Thresher"); var fear = Put(game, "Fear of Surveillance");
        Attack(game, feeder, thresher, fear);
        Assert.Equal(4, game.State.Player(P0).Graveyard.Count);
        Assert.Equal(("2/2", 0), (PT(game, feeder), Hand(game)));
    }

    [Fact]
    public void Inspector_pumped_by_a_room_that_manifests_with_counters()
    {
        var game = Start();
        var inspector = Put(game, "Cryptid Inspector");
        var room = Cast(game, "Moldering Gym // Weight Room");
        Unlock(game, room, true);
        Assert.Equal((1, 3), (Counters(game, inspector), Counters(game, FaceDown(game).Single().Id)));
    }

    [Fact]
    public void A_door_costs_what_it_says()
    {
        var game = Start();
        var room = Cast(game, "Glassworks // Shattered Yard");
        Next(game, P1); Next(game, P0);
        game.Emit(new ManaAdded(P0, Color.Red, 4)); game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<UnlockDoor>());
        game.Emit(new ManaAdded(P0, Color.Red, 1)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Assert.Equal(0, Pool(game));
    }

    [Fact]
    public void Fear_of_Infinity_doesnt_block_and_one_creature_doesnt_block_menace()
    {
        var foe = new Do(); var me = new Do();
        var game = Start(me, foe);
        Put(game, "Fear of Infinity");
        Put(game, Bear, P1);
        Next(game, P1);
        Offered(game, foe);
        Assert.Equal("", Offered(game, me, blocks: true));
        game = Start(me, foe);
        Put(game, "Irreverent Gremlin"); Put(game, Bear, P1);
        Offered(game, me);
        Assert.Equal("", Offered(game, foe, blocks: true));
    }

    [Theory]
    [InlineData("Appendage Amalgam", true)]
    [InlineData("Floodpits Drowner", true)]
    [InlineData("Growing Dread", true)]
    [InlineData("Tunnel Surveyor", false)]
    [InlineData("Glassworks // Shattered Yard", false)]
    [InlineData("Say Its Name", false)]
    public void Flash_is_cast_on_their_turn(string name, bool can)
    {
        var game = Start();
        var it = Put(game, name, zone: Zone.Hand);
        Next(game, P1);
        Assert.Equal(can, CanCast(game, it));
    }

    [Theory]
    [InlineData("Say Its Name")]
    public void Say_Its_Name_finds_Altanak(string name)
    {
        var game = Start();
        var it = Put(game, name, zone: Zone.Graveyard); Put(game, name, zone: Zone.Graveyard); Put(game, name, zone: Zone.Graveyard);
        var beast = Put(game, Creature("Altanak, the Thrice-Called", 9, 9), P0, Zone.Library);
        game.Take(Abilities(game, it)[0], P0); Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, beast));
    }

    /// <summary>Whether a card in the hand can be cast with this much mana (green or red) in the pool, and if so what becomes of it and what is left; with what was asked.</summary>
    static (bool Offered, Zone Now, int Left) CastWith(Game game, string card, int mana, Color color)
    {
        var spell = Put(game, card, zone: Zone.Hand);
        if (mana > 0) game.Emit(new ManaAdded(P0, color, mana));
        game.Emit(new PriorityGiven(P0));
        var action = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell);
        if (action is not null) { game.Take(action, P0); Settle(game); }
        return (action is not null, In(game, spell), Pool(game));
    }

    // "Discard a card or pay {5}", {R}: 6 mana with nothing to discard; with a card, 1 is enough and 5 pays for the discard only.
    [Theory]
    [InlineData(6, false, false, true, 0, 0)]
    [InlineData(5, false, false, false, 5, 0)]
    [InlineData(1, true, false, true, 0, 0)]
    [InlineData(5, true, false, true, 4, 0)]
    [InlineData(5, false, true, true, 0, 0)]
    [InlineData(4, false, true, false, 4, 0)]
    [InlineData(6, true, false, true, 0, 1)]
    public void Lightning_Axe_is_offered_with_the_mana_or_a_card(int mana, bool card, bool cheaper, bool can, int left, int kept)
    {
        var agent = new Do("Foe", says: "pay|5");
        var game = Start(agent);
        var foe = Put(game, Creature("Foe", 4, 4), P1);
        if (cheaper) Put(game, "Goblin Electromancer");
        if (card) Put(game, Bear, P0, Zone.Hand);
        var (offered, now, over) = CastWith(game, "Lightning Axe", mana, Color.Red);
        Assert.Equal((can, can ? Zone.Graveyard : Zone.Hand, left), (offered, now, over));
        Assert.Equal((can ? Zone.Graveyard : Zone.Battlefield, can ? kept : 1), (In(game, foe), Hand(game)));
        Assert.Equal(mana == 6 && card, agent.Asked.Any(x => x.StartsWith("Choose an additional cost")));
    }

    // "Sacrifice a creature or pay {3}", {1}{G}.
    [Theory]
    [InlineData(5, false, true, 0)]
    [InlineData(4, false, false, 4)]
    [InlineData(2, true, true, 0)]
    [InlineData(1, true, false, 1)]
    [InlineData(4, true, true, 2)]
    public void Bayou_Groff_is_offered_with_the_mana_or_a_creature(int mana, bool fodder, bool can, int left)
    {
        var game = Start(new Do(says: "pay"));
        var it = fodder ? Put(game, Bear, P0) : default;
        Assert.Equal((can, can ? Zone.Battlefield : Zone.Hand, left), CastWith(game, "Bayou Groff", mana, Color.Green));
        if (fodder) Assert.Equal(can ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Bayou_Groff_takes_the_creature_that_made_mana_for_it()
    {
        var game = Start();
        var elves = Put(game, "Llanowar Elves");
        Put(game, "Forest");
        Assert.Equal((true, Zone.Battlefield, 0), CastWith(game, "Bayou Groff", 0, Color.Green));
        Assert.Equal(Zone.Graveyard, In(game, elves));
    }

    // "Activate only once": not on a later turn either, and again once it has left and come back.
    [Theory]
    [InlineData("Mild-Mannered Librarian", "", true)]
    [InlineData("In the Trenches", "", true)]
    [InlineData("Haunted Screen", "seven", true)]
    [InlineData("Possessed Goat", "", true)]
    public void Activated_only_once_in_its_life(string card, string text, bool can)
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Foe"), P1);
        var it = Put(game, card);
        bool Offers() { Mana(game, 8); return Abilities(game, it).Any(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)); }
        Put(game, Bear, P0, Zone.Hand);
        Assert.Equal(can, Offers());
        Mana(game, 8);
        Use(game, it, text);
        Put(game, Creature("Foe"), P1); Put(game, Bear, P0, Zone.Hand);
        Assert.False(Offers());
        Next(game, P1); Next(game, P0);
        Assert.False(Offers());
        game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Offers());
    }

    // What each half with a standing rule does: nothing while its door is locked, and the same whichever half was cast first.
    [Theory]
    [InlineData("Dazzling Theater // Prop Room", false)]
    [InlineData("Dazzling Theater // Prop Room", true)]
    [InlineData("Greenhouse // Rickety Gazebo", false)]
    [InlineData("Walk-In Closet // Forgotten Cellar", false)]
    [InlineData("Smoky Lounge // Misty Salon", false)]
    [InlineData("Secret Arcade // Dusty Parlor", false)]
    [InlineData("Spiked Corridor // Torture Pit", false)]
    [InlineData("Dollmaker's Shop // Porcelain Gallery", true)]
    [InlineData("Restricted Office // Lecture Hall", true)]
    [InlineData("Roaring Furnace // Steaming Sauna", true)]
    public void A_rooms_standing_rule_holds_once_its_door_is_open(string name, bool back)
    {
        foreach (var castFirst in new[] { true, false })
        {
            var game = Start(new Do("none"));
            var land = Put(game, "Swamp", zone: Zone.Graveyard);
            // The half with the rule is cast first, or opened second.
            var room = castFirst == back ? CastAs(game, name) : Cast(game, name);
            foreach (var token in Tokens(game)) game.MoveToZone(token.Id, Zone.Exile);
            var bear = Put(game, Bear, P0); Put(game, Bear, P0); Put(game, Bear, P0);
            var plains = Put(game, "Plains");
            var green = Put(game, Creature("Green", cost: "{G}"), P0, Zone.Hand);
            bool Castable() { game.Emit(new ManaPaid(P0, ManaPool.Empty)); game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == green); }
            bool Holds()
            {
                switch (back ? name.Split(" // ")[1] : name.Split(" // ")[0])
                {
                    case "Dazzling Theater": game.Emit(new Tapped(plains)); return Castable();
                    case "Greenhouse": return Castable();
                    case "Walk-In Closet": game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == land);
                    case "Smoky Lounge": 
                        // {R}{R} for Room spells and doors only: a Room is cast with it, a creature isn't.
                        Next(game, P1); game.Emit(new ManaPaid(P0, ManaPool.Empty)); Next(game, P0); game.Emit(new Tapped(plains));
                        var next = Put(game, "Roaring Furnace // Steaming Sauna", zone: Zone.Hand); var red = Put(game, Creature("Red", cost: "{R}"), P0, Zone.Hand);
                        game.Emit(new PriorityGiven(P0));
                        var casts = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
                        Assert.DoesNotContain(red, casts);
                        return casts.Contains(next);
                    case "Secret Arcade": return Types(game, bear).Contains("Enchantment");
                    case "Spiked Corridor": var life = Life(game, P1); Hit(game, bear, P1, 1, false); return life - Life(game, P1) == 3;
                    case "Porcelain Gallery": return PT(game, bear) == "3/3";
                    case "Lecture Hall": Assert.False(Has(game, room, "Hexproof")); return Has(game, bear, "Hexproof");
                    case "Steaming Sauna": return Kept(game, P0) > 7;
                    default:
                        Next(game, P1);
                        game.Emit(new Tapped(bear));
                        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
                        return !game.State.Object(bear).Tapped;
                }
            }
            Assert.Equal(castFirst, Holds());
            if (!castFirst)
            {
                if (game.State.ActivePlayer != P0) Next(game, P0);
                Unlock(game, room, back);
                foreach (var token in Tokens(game)) game.MoveToZone(token.Id, Zone.Exile);
                Assert.True(Holds());
            }
        }
    }

    // 709.5: a room has the name, mana cost and color of its open doors; both halves' in every zone but the stack and the battlefield.
    [Fact]
    public void A_room_is_what_its_open_doors_say()
    {
        var game = Start(new Do("none"));
        string Now(ObjectId x) => $"{string.Join("+", Filters.NamesOf(game.State.Object(x)))} {game.State.Object(x).ManaValue} {string.Concat(Characteristics.Of(game.State, game.State.Object(x)).Colors.Order())}";
        var hand = Put(game, "Roaring Furnace // Steaming Sauna", zone: Zone.Hand);
        Assert.Equal("Roaring Furnace+Steaming Sauna 7 BlueRed", Now(hand));
        var room = Cast(game, "Roaring Furnace // Steaming Sauna");
        Assert.Equal("Roaring Furnace 2 Red", Now(room));
        Unlock(game, room, true);
        Assert.Equal("Roaring Furnace+Steaming Sauna 7 BlueRed", Now(room));
        game.MoveToZone(room, Zone.Graveyard);
        Assert.Equal("Roaring Furnace+Steaming Sauna 7 BlueRed", Now(room));
        var other = CastAs(game, "Roaring Furnace // Steaming Sauna");
        Assert.Equal("Steaming Sauna 5 Blue", Now(other));
        game.MoveToZone(other, Zone.Exile);
        var shut = ScreenedRoom(game, "Roaring Furnace // Steaming Sauna");
        Assert.Equal(" 0 ", Now(shut));
    }

    [Fact]
    public void A_shut_rooms_second_door_opens_first_and_then_its_first()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        var room = ScreenedRoom(game, "Glassworks // Shattered Yard");
        var hurt = Hurt(game, foe);
        Assert.Equal(2, Doors(game).Count);
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room && x.Back), P0); Settle(game);
        Assert.Equal((1, hurt), (Game.UnlockedDoorsOf(game.State.Object(room)), Hurt(game, foe)));
        Begin(game, Step.End);
        Assert.Equal(19, Life(game, P1));
        Next(game, P1); Next(game, P0);
        Unlock(game, room, false);
        Assert.Equal((2, 4), (Game.UnlockedDoorsOf(game.State.Object(room)), Hurt(game, foe)));
        Begin(game, Step.End);
        Assert.Equal(18, Life(game, P1));
    }

    // "{T}: Lock or unlock a door of target Room you control": which door, and either, is its controller's choice.
    [Fact]
    public void Marina_Vendrell_locks_the_door_her_controller_names()
    {
        var game = Start(new Do("Glassworks // Shattered Yard", says: "Lock Glassworks|Lock Shattered Yard|Unlock Shattered Yard"));
        var room = Cast(game, "Glassworks // Shattered Yard");
        Unlock(game, room, true);
        var marina = Put(game, "Marina Vendrell");
        void Turns(string now) { Use(game, marina); game.Emit(new Untapped(marina)); Assert.Equal(now, string.Join("+", Game.UnlockedDoorNames(game.State.Object(room)))); }
        Turns("Shattered Yard");
        Begin(game, Step.End); Assert.Equal(19, Life(game, P1)); Begin(game, Step.Main1);
        Turns("");
        Begin(game, Step.End); Assert.Equal(19, Life(game, P1)); Begin(game, Step.Main1);
        Turns("Shattered Yard");
    }

    [Fact]
    public void Ghostly_Dancers_opens_the_door_you_name_of_a_shut_room()
    {
        var me = new Do("none", says: "Unlock a locked|Unlock Shattered Yard");
        var game = Start(me);
        var room = ScreenedRoom(game, "Glassworks // Shattered Yard");
        Enter(game, "Ghostly Dancers");
        Assert.True("Shattered Yard" == string.Join("+", Game.UnlockedDoorNames(game.State.Object(room))), string.Join("; ", me.Asked));
    }

    /// <summary>Both combat damage steps, as the game deals them.</summary>
    static void ClashTwice(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        foreach (var first in new[] { true, false })
        {
            typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [first]);
            Settle(game);
        }
    }

    static CardDefinition Quick(string name, string keyword, int power = 2, int toughness = 2) => Creature(name, power, toughness) with { Keywords = [keyword] };

    // Damage dealt at one time is one event: "that much" is all of it, and first-strike damage is another event than the regular.
    [Theory]
    [InlineData("", "", 1, 1, 4)]
    [InlineData("FirstStrike", "", 2, 2, 4)]
    [InlineData("DoubleStrike", "", 2, 2, 6)]
    [InlineData("DoubleStrike", "DoubleStrike", 2, 2, 8)]
    public void Damage_from_two_blockers_is_dealt_once_a_step(string one, string other, int cards, int triggers, int burn)
    {
        foreach (var card in new[] { "Ripjaw Raptor", "Boros Reckoner", "Spitemare" })
        {
            var game = Start(new Do("P1"));
            var it = Put(game, card);
            game.Emit(new CountersChanged(it, "+1/+1", 6));
            var blockers = new[] { Put(game, one == "" ? Bear : Quick("One", one, 2, 9), P1), Put(game, other == "" ? Bear : Quick("Other", other, 2, 9), P1) };
            var hand = Hand(game);
            Attack(game, it);
            Block(game, (blockers[0], it), (blockers[1], it));
            ClashTwice(game);
            Assert.Equal(triggers, game.Log.OfType<Triggered>().Count());
            if (card == "Ripjaw Raptor") Assert.Equal(cards, Hand(game) - hand);
            else Assert.Equal(20 - burn, Life(game, P1));
        }
    }

    // A trampler's damage is split over the creature that blocks it and the player: the creature's trigger tells its own part.
    [Fact]
    public void Boros_Reckoner_gives_back_only_what_it_was_dealt()
    {
        var game = Start(new Do(), new Do("P0"));
        var it = Put(game, "Boros Reckoner", P1);
        var beast = Put(game, Quick("Beast", "Trample", 5, 9), P0); var beside = Put(game, Creature("Beside", 4, 4), P0);
        Attack(game, beast, beside);
        Block(game, (it, beast));
        ClashTwice(game);
        Assert.Equal((17, 14), (Life(game), Life(game, P1)));
    }

    // Not in combat: two sources at once are one event; one source's damage twice is two.
    [Fact]
    public void Ripjaw_Raptor_draws_for_each_time_it_is_dealt_damage()
    {
        var game = Start();
        var it = Put(game, "Ripjaw Raptor");
        var one = Put(game, Bear, P1); var two = Put(game, Bear, P1);
        var hand = Hand(game);
        game.DealDamage(one, TargetRef.Of(it), 1, false); game.DealDamage(two, TargetRef.Of(it), 1, false); Settle(game);
        Assert.Equal(1, Hand(game) - hand);
        game.DealDamage(one, TargetRef.Of(it), 1, false); game.DealDamage(one, TargetRef.Of(it), 1, false); Settle(game);
        Assert.Equal(3, Hand(game) - hand);
    }

    // What a permanent exiled in an earlier life isn't exiled with it now; what the spell it was exiled for its cost is, also as it leaves.
    [Fact]
    public void Fear_of_Abduction_returns_what_this_one_exiled()
    {
        var game = Start(new Do(picks: "Fodder"));
        var fodder = Put(game, Creature("Fodder"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        var it = Cast(game, "Fear of Abduction");
        Assert.Equal("Battlefield,Exile,Exile", Zones(game, it, fodder, foe));
        // Gone and back in answer to its own trigger: the trigger is about what the one that left had exiled.
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        var other = Put(game, Creature("Other"), P1);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal("Battlefield,Hand,Hand,Exile", Zones(game, it, fodder, foe, other));
        game.MoveToZone(fodder, Zone.Exile);
        Dies(game, it);
        Assert.Equal("Graveyard,Exile,Hand,Hand", Zones(game, it, fodder, foe, other));
    }

    // "This token can't attack or block alone": with no other creature able to, it isn't offered at all.
    [Theory]
    [InlineData(false, false, "", "")]
    [InlineData(true, false, "Beast>A", "Beast>P1|Friend>P1")]
    [InlineData(true, true, "", "Beast>P1|Friend>P1")]
    public void Tobys_beast_is_offered_only_with_another(bool friend, bool menace, string blocks, string attacks)
    {
        var me = new Do(); var foe = new Do();
        var game = Start(me, foe);
        var toby = Enter(game, "Toby, Beastie Befriender");
        game.MoveToZone(toby, Zone.Exile);
        if (friend) Put(game, Creature("Friend"), P0);
        string Said(string x) => string.Join("|", x.Split('|').Where(y => y != "").Select(y => y.Replace("Beast Token", "Beast")).Order());
        Assert.Equal(attacks, Said(Offered(game, me)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        var attacker = Put(game, menace ? Quick("A", "Menace") : Creature("A"), P1);
        foreach (var x in game.State.Battlefield.Where(x => x.Controller == P0).ToList()) game.Emit(new Untapped(x.Id));
        if (menace) foreach (var x in game.State.Battlefield.Where(x => x.Card.Name == "Friend").ToList()) game.Emit(new Tapped(x.Id));
        Offered(game, foe);
        Assert.Equal(blocks == "" ? "" : "Beast>A|Friend>A", Said(Offered(game, me, blocks: true)));
    }

    // "Costs {3} less if it targets a tapped creature", {4}{U}: with two lands' worth only the tapped one can be chosen, with five any.
    [Theory]
    [InlineData(2, "Tapped One")]
    [InlineData(5, "Tapped One|Untapped One")]
    public void Seized_from_Slumber_names_only_targets_it_can_be_paid_for(int mana, string offered)
    {
        var me = new Do("Untapped One|Tapped One");
        var game = Start(me);
        var tapped = Put(game, Creature("Tapped One"), P1); game.Emit(new Tapped(tapped));
        var other = Put(game, Creature("Untapped One"), P1);
        Assert.Equal((true, Zone.Graveyard, 0), CastWith(game, "Seized from Slumber", mana, Color.White));
        Assert.Equal(offered, string.Join("|", me.Asked.Single(x => x.Contains("target")).Split(": ").Last().Split('|').Order()));
        Assert.Equal(Zone.Graveyard, In(game, mana == 2 ? tapped : other));
    }

    [Fact]
    public void A_cost_to_choose_is_said_in_words()
    {
        var me = new Do(says: "pay");
        var game = Start(me);
        var foe = Put(game, Creature("Foe"), P1); Put(game, Bear, P0);
        CastWith(game, "Betrayer's Bargain", 4, Color.Red);
        Assert.Contains(me.Asked, x => x.EndsWith("Pay {2}"));
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    // "Black creatures can't attack you. Nonblack creatures can't attack you unless their controller pays {2} for each", {2} each attacking you, {W} or 2 life at you.
    [Theory]
    [InlineData("Elephant Grass", 1, 20, "")]
    [InlineData("Elephant Grass", 2, 20, "Test Bear>P1")]
    [InlineData("Propaganda", 1, 20, "")]
    [InlineData("Propaganda", 3, 20, "Test Bear>P1")]
    [InlineData("Propaganda|Ghostly Prison", 3, 20, "")]
    [InlineData("Propaganda|Ghostly Prison", 4, 20, "Test Bear>P1")]
    [InlineData("Norn's Annex", 0, 20, "Test Bear>P1")]
    [InlineData("Norn's Annex", 0, 1, "")]
    public void An_attack_whose_tax_cant_be_paid_isnt_offered(string taxes, int lands, int life, string offered)
    {
        var me = new Do();
        var game = Start(me);
        foreach (var tax in taxes.Split('|')) Put(game, tax, P1);
        for (var i = 0; i < lands; i++) Put(game, "Forest");
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var bear = Put(game, Bear, P0);
        Assert.Equal(offered, Offered(game, me));
        Assert.Equal(offered != "", game.State.Object(bear).Attacking);
    }

    // "Can't block creatures with power 3 or greater unless you pay {1}."
    [Theory]
    [InlineData(0, "Hipparion>Small")]
    [InlineData(1, "Hipparion>Big|Hipparion>Small")]
    public void A_block_whose_tax_cant_be_paid_isnt_offered(int lands, string offered)
    {
        var foe = new Do();
        var game = Start(null, foe);
        Put(game, "Hipparion", P1);
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Put(game, Creature("Small"), P0); Put(game, Creature("Big", 3, 3), P0);
        Offered(game, new Do());
        Assert.Equal(offered, string.Join("|", Offered(game, foe, blocks: true).Split('|').Order()));
    }

    // "Flashback—sacrifice a creature" (three for Dread Return), under "spells cost {1} more to cast".
    [Theory]
    [InlineData("Cabal Therapy", 1, 0, false)]
    [InlineData("Cabal Therapy", 1, 1, true)]
    [InlineData("Dread Return", 3, 0, false)]
    [InlineData("Dread Return", 3, 1, true)]
    [InlineData("Dread Return", 2, 1, false)]
    public void Flashback_for_a_sacrifice_is_taxed_too(string spell, int creatures, int lands, bool offered)
    {
        var game = Start();
        Put(game, "Sphere of Resistance", P1);
        for (var i = 0; i < creatures; i++) Put(game, Bear, P0);
        for (var i = 0; i < lands; i++) Put(game, "Swamp");
        var it = Put(game, spell, P0, Zone.Graveyard); Put(game, Creature("Dead"), P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).ToList();
        Assert.Equal(offered, casts.Count == 1);
        if (!offered) return;
        game.Take(casts[0], P0);
        Assert.Contains(game.Log, x => x is SpellCast { Item.Spell: { } cast } && cast == it);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    // {U} and replicate {2}{U}{U} from one Island, two Heap Gates ("{1}, {T}: Add one mana of any color") and four Forests.
    [Fact]
    public void Two_filters_in_one_payment_leave_the_colors_it_needs()
    {
        var game = Start(new Do("P1", no: "another"));
        Put(game, "Island"); Put(game, "Heap Gate"); Put(game, "Heap Gate");
        for (var i = 0; i < 4; i++) Put(game, "Forest");
        var stream = Put(game, "Stream of Thought", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == stream), P0);
        Assert.Contains(game.Log, x => x is SpellCast { Item.Spell: { } cast } && cast == stream);
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Fading_of_what_has_left_does_nothing_and_is_understood()
    {
        var game = Start();
        var wave = Enter(game, "Parallax Wave");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        game.MoveToZone(wave, Zone.Graveyard);
        Settle(game);
        Assert.Empty(game.Skips);
    }

    [Fact]
    public void Nothing_to_choose_isnt_asked()
    {
        var me = new Do();
        var game = Start(me);
        var bear = TargetRef.Of(Put(game, Bear, P0));
        Assert.Empty(game.Decide(new ChooseTargets(P0, "Discard", [], 1, 1)).Targets);
        Assert.Empty(game.Decide(new ChooseTargets(P0, "Discard", [bear], 0, 0)).Targets);
        Assert.Equal(1, game.Decide(new ChooseNumber(P0, "Choose X", 1, 1)).Number);
        Assert.Empty(me.Asked);
        Assert.Equal([bear], game.Decide(new ChooseTargets(P0, "Discard", [bear], 1, 1)).Targets);
        Assert.Single(me.Asked);
    }

    // The user's report: with no cards left in its library Wickerfolk Thresher, attacking, was put into its owner's hand as "it".
    [Theory]
    [InlineData("Wickerfolk Thresher", "attack")]
    [InlineData("Augury Adept", "damage")]
    [InlineData("Coiling Oracle", "enter")]
    [InlineData("Risen Reef", "enter")]
    [InlineData("Dark Confidant", "upkeep")]
    [InlineData("Ruin Raider", "end")]
    [InlineData("Twilight Prophet", "upkeep")]
    [InlineData("Abbot of Keral Keep", "enter")]
    public void With_an_empty_library_the_top_card_is_none(string card, string when)
    {
        var game = Start(); Delirium(game);
        if (card == "Twilight Prophet") foreach (var _ in Enumerable.Range(0, 10)) Put(game, "Swamp");
        foreach (var x in game.State.Player(P0).Library.ToList()) game.MoveToZone(x, Zone.Exile);
        var (hand, mine, theirs) = (game.State.Player(P0).Hand.Count, game.State.Player(P0).Life, game.State.Player(P1).Life);
        var it = when == "enter" ? Enter(game, card) : Put(game, card);
        if (when is "attack" or "end") Attack(game, it);
        if (when == "damage") { game.Emit(new DamageDealt(it, TargetRef.Of(P1), 2, true)); Settle(game); }
        if (when is "upkeep") Begin(game, Step.Upkeep);
        if (when == "end") Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        Assert.Equal(mine, game.State.Player(P0).Life);
    }
}
