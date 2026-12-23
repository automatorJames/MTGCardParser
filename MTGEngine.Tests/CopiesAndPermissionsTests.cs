using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Copies that differ in several ways, cards cast from elsewhere for a price, and counts of cards of several sorts, as the rules read them.</summary>
public sealed class CopiesAndPermissionsTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the option with <paramref name="says"/>; else takes the most, theirs first.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = wants.Split('|').ToList();
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    return DecisionResponse.Choose(Math.Max(0, says is null ? 0 : one.Options.FindIndex(x => x.Contains(says, StringComparison.OrdinalIgnoreCase))));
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

    [Theory]
    [InlineData(1, "4/4")]
    [InlineData(0, "2/2")]
    public void Warden_of_the_Beyond_looks_at_what_they_own_in_exile(int owner, string size)
    {
        var game = Start();
        var warden = Put(game, "Warden of the Beyond");
        Put(game, Bear, new(owner), Zone.Exile);
        Assert.Equal(size, PT(game, warden));
    }

    [Theory]
    [InlineData("Bonecrusher Giant // Stomp", 0, true)]
    [InlineData("Bonecrusher Giant // Stomp", 1, false)]
    [InlineData("Grizzly Bears", 0, false)]
    public void Howling_Galefang_wants_an_adventure_of_yours_in_exile(string card, int owner, bool haste)
    {
        var game = Start();
        var galefang = Put(game, "Howling Galefang");
        Put(game, card, new(owner), Zone.Exile);
        Assert.Equal(haste, Has(game, galefang, "Haste"));
    }

    /// <summary>Two and one for each card that is an instant, a sorcery or has an adventure: the land and the plain creature don't count.</summary>
    [Fact]
    public void Frantic_Firebolt_counts_three_sorts_of_cards()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Put(game, "Bonecrusher Giant // Stomp", P0, Zone.Graveyard);
        Put(game, Thing("Lesson", "{U}", "Sorcery"), P0, Zone.Graveyard);
        Put(game, Thing("Trick", "{U}", "Instant"), P0, Zone.Graveyard);
        Put(game, Thing("Theirs", "{U}", "Instant"), P1, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Forest", P0, Zone.Graveyard);
        Cast(game, "Frantic Firebolt");
        Assert.Equal(5, game.State.Object(foe).Damage);
    }

    /// <summary>Once each turn, power 2 or less, and only creatures.</summary>
    [Fact]
    public void Assemble_the_Players_casts_one_small_creature_a_turn()
    {
        var game = Start();
        Put(game, "Assemble the Players");
        Assert.False(CanCast(game, Top(game, Creature("Big", 3, 3))));
        Assert.False(CanCast(game, Top(game, Thing("Relic", "{1}", "Artifact"))));
        var second = Top(game, Creature("Second"));
        var first = Top(game, Creature("First"));
        Assert.True(CanCast(game, first));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, first));
        Assert.False(CanCast(game, second));
        Next(game, P1);
        Next(game, P0);
        Assert.True(CanCast(game, second));
    }

    /// <summary>X is 2: two of the five are dealt to the target, whoever of the two said is hit.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shining_Shoal_turns_what_is_dealt_to_you_or_your_creatures(bool toYou)
    {
        var game = Start(new Do("Foe|P1", number: 2));
        var foe = Put(game, Creature("Foe", 5, 9), P1);
        var mine = Put(game, Creature("Mine", 1, 9), P0);
        Cast(game, "Shining Shoal");
        if (toYou) Hit(game, foe, P0, 5); else Hit(game, foe, mine, 5);
        Assert.Equal((toYou ? 17 : 20, toYou ? 0 : 3), (Life(game), game.State.Object(mine).Damage));
        Assert.Equal(2, 20 - Life(game, P1) + game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Squee_is_cast_from_the_graveyard_with_four_others(int others, bool may)
    {
        var game = Start();
        var squee = Put(game, "Squee, Dubious Monarch", P0, Zone.Graveyard);
        for (var i = 0; i < others; i++) Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal(may, CanCast(game, squee));
        if (!may)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == squee), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 4), (In(game, squee), game.P0().Exile.Count));
        // {3}{R} of the twenty: not the mana cost.
        Assert.Equal(16, game.P0().Pool.Total);
    }

    /// <summary>A copy of a copy copies what the first differs in (rule 707.9a), its granted ability too: the second is an illusion and dies to being targeted.</summary>
    [Fact]
    public void A_copy_of_a_copy_that_differs_differs_too()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var image = Cast(game, "Phantasmal Image");
        Assert.Contains("Illusion", Now(game, image).Subtypes);
        game.MoveToZone(bear, Zone.Graveyard);
        var clone = Cast(game, "Clone");
        Assert.Contains("Illusion", Now(game, clone).Subtypes);
        game.Emit(new PriorityGiven(P0));
        var growth = Put(game, "Giant Growth", P0, Zone.Hand);
        Mana(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
        Settle(game);
        Assert.Equal(1, new[] { image, clone }.Count(x => In(game, x) == Zone.Graveyard));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cephalid_Facetaker_is_a_one_four_nobody_blocks(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Put(game, "Cephalid Facetaker");
        Put(game, Creature("Foe", 5, 5), P1);
        var before = PT(game, it);
        Begin(game, Step.BeginCombat);
        Assert.Equal((yes ? "Foe" : "Cephalid Facetaker", yes ? "1/4" : before), (game.State.Object(it).Card.Name, PT(game, it)));
        Next(game, P1);
        Assert.Equal(("Cephalid Facetaker", before), (game.State.Object(it).Card.Name, PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quicksilver_begins_on_the_battlefield_if_you_like(bool yes)
    {
        var game = GameExtensions.Started(new("Q", [Cards.Named("Quicksilver, Brash Blur"), .. Enumerable.Repeat(Cards.Basic("Mountain"), 29)]), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Do(yes: yes), new Do(yes: yes));
        Assert.Equal(yes ? 1 : 0, On(game, "Quicksilver, Brash Blur"));
    }

    /// <summary>Two tokens of the target, each of which fights.</summary>
    [Fact]
    public void Aggressive_Biomancy_makes_copies_that_fight()
    {
        var game = Start(new Do("Mine|Foe", number: 2));
        Put(game, Creature("Mine", 2, 5), P0);
        var foe = Put(game, Creature("Foe", 0, 9), P1);
        Cast(game, "Aggressive Biomancy");
        Assert.Equal((2, 4), (Tokens(game).Count, game.State.Object(foe).Damage));
    }

    /// <summary>Legendary, an alien and nothing else, and of its own name.</summary>
    [Fact]
    public void The_Eleventh_Hour_makes_Prisoner_Zero()
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Foe", 3, 4, "Elf"), P1);
        var saga = Enter(game, "The Eleventh Hour");
        Count(game, saga, "lore", 3 - Counters(game, saga, "lore"));
        var zero = Now(game, Tokens(game).Single(x => x.Card.Name == "Prisoner Zero").Id);
        Assert.Equal((3, 4, "Alien", true), (zero.Power, zero.Toughness, string.Join(",", zero.Subtypes), zero.Supertypes.Contains("Legendary")));
    }
}
