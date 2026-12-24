using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 41: attackers let through, what crewed, and abilities that resolve a third time.</summary>
public sealed class CoverageUnitFortyOneTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes (or no), attacking with all it can.</summary>
    sealed class Eager(bool yes = true, int option = 0, bool face = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // Theirs first, creatures before players.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => face && x.IsPlayer && x.Player != targets.Player ? -1 : x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: yes),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            ChooseOne one => DecisionResponse.Choose(Math.Min(option, one.Options.Count - 1)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            _ => _rest.Decide(state, decision),
        };
    }

    static readonly CardDefinition Bear = Cards.Vanilla("Test Bear", "{1}{G}", 2, 2, "Bear");

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Eager(), second ?? new Eager(), 0);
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

    static ObjectId Enter(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        Settle(game);
        return id;
    }

    static void Mana(Game game, params (Color Color, int Count)[] mana)
    {
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
    }

    /// <summary>Activates the source's ability numbered <paramref name="nth"/> among those legal now, the mana already in the pool.</summary>
    static void Activate(Game game, ObjectId source, int nth = 0, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(nth), player);
        Settle(game);
    }

    static void To(Game game, Step step, PlayerId player)
    {
        game.Emit(new StepBegan(step, player));
        Settle(game);
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static CardDefinition Creature(string name, int power, int toughness, string type = "Bear") => Cards.Vanilla(name, "{1}{G}", power, toughness, type);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        var other = player == P0 ? P1 : P0;
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(other))));
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Cast(Game game, ObjectId card, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.Contains(keyword);

    static CardDefinition Bolt => Cards.Named("Lightning Bolt");

    static int Cost(Game game, ObjectId card) => game.CostToCast(game.State.Object(card), P0, game.State.Object(card).Card.ManaCost, null).ManaValue;

    static void Spell(Game game, string name, params (Color, int)[] mana)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        Mana(game, mana);
        Cast(game, card);
    }

    static void Turn(Game game, ObjectId planeswalker, string change)
    {
        game.Emit(new CountersChanged(planeswalker, "loyalty", 9));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == planeswalker && x.Text.Contains(change)), P0);
        Settle(game);
    }

    static ObjectId OnLibrary(Game game, string name, PlayerId of)
    {
        var id = Put(game, Cards.Named(name), of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static void Play(Game game, ObjectId card)
    {
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), P0);
        Settle(game);
    }

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    static void EmptyHand(Game game, PlayerId of)
    {
        foreach (var held in game.State.Player(of).Hand.ToList())
            game.Emit(new ZoneMoved(held, Zone.Hand, Zone.Library, of));
    }

    static void Use(Game game, ObjectId source, params (Color, int)[] mana)
    {
        Mana(game, mana);
        game.Emit(new PriorityGiven(P0));
        Activate(game, source);
    }

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Rock(string name, int value, params string[] types) => Cards.Vanilla(name, $"{{{value}}}", 1, 1) with { Types = [.. types], Subtypes = [] };

    /// <summary>A creature of player zero's hits player one for its power, as combat damage.</summary>
    static ObjectId Hit(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.DealDamage(id, TargetRef.Of(P1), Characteristics.Of(game.State, game.State.Object(id)).Power, true);
        Settle(game);
        return id;
    }

    static List<GameObject> Tokens(Game game, int player) => game.BattlefieldOf(player).Where(x => x.IsToken).ToList();

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Whether the declare blockers step would offer the block.</summary>
    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [its, b, theirs, a]);
    }

    /// <summary>The creature attacks player one, and what that sets off resolves.</summary>
    static ObjectId Attack(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [id], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(id, TargetRef.Of(P1))));
        Settle(game);
        return id;
    }

    static void OnTop(Game game, PlayerId player, params ObjectId[] cards) =>
        game.Emit(new LibraryShuffled(player, game.State.Player(player).Library.RemoveRange(cards).InsertRange(0, cards)));

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static bool Playable(Game game, ObjectId card)
    {
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static ObjectId[] Deck(Game game, PlayerId player, params string[] names)
    {
        var ids = names.Select(x => Put(game, x is "Forest" or "Mountain" ? Cards.Basic(x) : Cards.Named(x), player, Zone.Library)).ToArray();
        OnTop(game, player, ids);
        return ids;
    }

    static bool Is(Game game, ObjectId id, string type) => Traits(game, id) is var traits && (traits.Types.Contains(type) || traits.Subtypes.Contains(type));

    static Game Seeded(int seed, IDecisionMaker first = null)
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [first ?? new Eager(), new Eager()], seed: seed, handSize: 0, shuffle: false);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static List<ActivateAbility> Uses(Game game, ObjectId source)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Link(Game game, ObjectId source, ObjectId card) => game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    static bool CanCast(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card);
    }

    static ObjectId Wear(Game game, string name, PlayerId owner, ObjectId host)
    {
        var id = Put(game, Cards.Named(name), owner);
        game.Emit(new Attached(id, host));
        return id;
    }

    static ObjectId Marked(Game game, CardDefinition card, PlayerId owner, string counter)
    {
        var id = Put(game, card, owner, Zone.Exile);
        game.Emit(new CountersChanged(id, counter, 1));
        return id;
    }

    static CardDefinition Named(string name) => Cards.Named(name);

    static int On(Game game, PlayerId player, Func<GameObject, bool> which) => game.State.Battlefield.Count(x => x.Controller == player && which(x));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    [Fact]
    public void Enterprise_plays_a_card_once_a_turn()
    {
        var game = Start();
        var ship = Put(game, Named("U.S.S. Enterprise-D, Galaxy-Class"), P0);
        var bolt = OnLibrary(game, "Lightning Bolt", P0);
        game.Emit(new CountersChanged(ship, "charge", 2));
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, bolt));
        Mana(game, (Color.Red, 1));
        Assert.True(Playable(game, bolt));
        var library = game.State.Player(P0).Library.Count;
        game.Emit(new CountersChanged(ship, "charge", 2));
        Settle(game);
        Assert.Equal(library, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void Sanwell_casts_a_vehicle_or_an_artifact_creature()
    {
        var game = Start();
        var sanwell = Put(game, Named("Sanwell, Avenger Ace"), P0);
        var bear = Put(game, Bear, P0, Zone.Library);
        var golem = Put(game, Rock("Golem", 3, "Artifact", "Creature"), P0, Zone.Library);
        var slab = Put(game, Rock("Slab", 1, "Artifact"), P0, Zone.Library);
        OnTop(game, P0, bear, slab, golem);
        var library = game.State.Player(P0).Library.Count;
        Mana(game, (Color.Green, 5));
        game.Emit(new Tapped(sanwell));
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Library, Zone.Library), (In(game, golem), In(game, bear), In(game, slab)));
        Assert.Equal(library - 1, game.State.Player(P0).Library.Count);
        // Paid for.
        Assert.Equal(2, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Gimli_fights_at_the_third_death()
    {
        var game = Start();
        var gimli = Put(game, Named("Gimli, Mournful Avenger"), P0);
        var ogre = Put(game, Creature("Ogre", 1, 9, "Ogre"), P1);
        for (var i = 1; i <= 4; i++)
        {
            game.MoveToZone(Put(game, Bear, P0), Zone.Graveyard, P0);
            Settle(game);
            Assert.Equal(i, Counters(game, gimli));
            Assert.Equal(i < 3 ? 0 : 6, game.State.Object(ogre).Damage);
        }
    }

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Welcome the Dead", false)]
    public void Helmut_zemo_casts_up_to_his_power(string name, bool casts)
    {
        var game = Start(new Eager(face: true));
        var zemo = Put(game, Named("Helmut Zemo, Mastermind"), P0);
        var spell = Put(game, Named(name), P0, Zone.Graveyard);
        Mana(game, (Color.Red, 1), (Color.Black, 4));
        Attack(game, zemo);
        Assert.Equal(casts ? Zone.Exile : Zone.Graveyard, In(game, spell));
        Assert.Equal(casts ? 1 : 0, Counters(game, zemo));
        Assert.Equal(casts ? 4 : 5, game.State.Player(P0).Pool.Total);
    }

    [Theory]
    [InlineData(3, 0, 3)]
    [InlineData(0, 1, 0)]
    public void Mr_foxglove_catches_up_or_brings_one(int theirs, int mine, int drawn)
    {
        var game = Start();
        var fox = Put(game, Named("Mr. Foxglove"), P0);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        for (var i = 0; i < theirs; i++)
            Put(game, Bear, P1, Zone.Hand);
        var bear = mine > 0 ? Put(game, Bear, P0, Zone.Hand) : default;
        Attack(game, fox);
        Assert.Equal(drawn, Hand(game));
        if (mine > 0)
            Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData("Assassin", 1)]
    [InlineData("Bear", 0)]
    public void Adrestia_draws_for_an_assassin(string type, int drawn)
    {
        var game = Start();
        var ship = Put(game, Named("Adrestia"), P0);
        var crew = Put(game, Creature("Sailor", 2, 2, type), P0);
        Activate(game, ship);
        Assert.True(game.State.Object(crew).Tapped);
        var hand = Hand(game);
        Attack(game, ship);
        Assert.Equal(hand + drawn, Hand(game));
        // Ruling: with no Assassin among its crew the ability doesn't trigger, so it doesn't become one either.
        Assert.Equal(drawn > 0, Is(game, ship, "Assassin"));
    }

    [Fact]
    public void Grime_gorger_eats_one_of_each_type()
    {
        var game = Start();
        var gorger = Put(game, Named("Grime Gorger"), P0);
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, Bolt, P1, Zone.Graveyard);
        Put(game, Named("Shuko"), P1, Zone.Graveyard);
        Put(game, Bolt, P0, Zone.Graveyard);
        Attack(game, gorger);
        Assert.Equal(3, Counters(game, gorger));
        Assert.Equal((1, 1), (game.State.Player(P1).Graveyard.Count, game.State.Player(P0).Graveyard.Count));
    }

    [Fact]
    public void Whispersteel_dagger_lends_one_creature()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Wear(game, "Whispersteel Dagger", P0, bear);
        var (a, b) = (Put(game, Creature("Ogre", 3, 3, "Ogre"), P1, Zone.Graveyard), Put(game, Creature("Elf", 1, 1, "Elf"), P1, Zone.Graveyard));
        Hit(game, bear, P1, 4);
        // With mana of any color, and paid for.
        Mana(game, (Color.Red, 6));
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == a || x.Card == b).ToList();
        Assert.NotEmpty(casts);
        game.Take(casts[0], P0);
        Settle(game);
        Assert.Equal(1, On(game, P0, x => x.Id == a || x.Id == b));
        Assert.Equal(4, game.State.Player(P0).Pool.Total);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == a || x.Card == b);
    }

    [Fact]
    public void Iron_man_copies_one_artifact_a_turn()
    {
        var game = Start();
        Put(game, Named("Iron Man, Bleeding Edge"), P0);
        for (var i = 0; i < 2; i++)
        {
            var relic = Put(game, Rock("Relic", 1, "Artifact") with { Supertypes = ["Legendary"], Name = $"Relic {i}" }, P0, Zone.Hand);
            Mana(game, (Color.Blue, 1));
            Cast(game, relic);
        }
        Assert.Equal(2, On(game, P0, x => !x.IsToken && x.Card.Name.StartsWith("Relic")));
        var copy = Tokens(game, 0).Single();
        Assert.Equal("Relic 0", copy.Card.Name);
        Assert.DoesNotContain("Legendary", Traits(game, copy.Id).Supertypes);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public void Eumidian_wastewaker_draws_for_lands(int option, int drawn)
    {
        var game = Start(new Eager(option: option), new Eager(option: option));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var waker = Put(game, Named("Eumidian Wastewaker"), P0);
        if (option == 0)
            foreach (var player in new[] { P0, P1 })
                Put(game, Cards.Basic("Forest"), player, Zone.Hand);
        else
            Put(game, Cards.Basic("Forest"), P1);
        var library = game.State.Player(P0).Library.Count;
        Attack(game, waker);
        Assert.Equal(drawn, library - game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void Lara_croft_plays_what_she_finds()
    {
        var game = Start();
        var lara = Put(game, Named("Lara Croft, Tomb Raider"), P0);
        var relic = Put(game, Rock("Relic", 2, "Artifact") with { Supertypes = ["Legendary"] }, P1, Zone.Graveyard);
        var junk = Put(game, Rock("Junk", 2, "Artifact"), P1, Zone.Graveyard);
        Attack(game, lara);
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, relic), In(game, junk)));
        Assert.Equal(1, Counters(game, relic, "discovery"));
        game.Emit(new StepBegan(Step.Main2, P0));
        Mana(game, (Color.Red, 2));
        Assert.True(Playable(game, relic));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 0)]
    public void Coveted_jewel_goes_to_who_gets_through(bool blocked, int drawn)
    {
        var game = Start();
        var jewel = Put(game, Named("Coveted Jewel"), P0);
        Settle(game);
        game.Emit(new Tapped(jewel));
        var (blocker, a, b) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        ObjectId[] attackers = blocked ? [a] : [a, b];
        Attack(game, attackers);
        var theirs = game.State.Player(P1).Hand.Count;
        game.Emit(new BlockersDeclared(P0, blocked ? [(blocker, a)] : []));
        Settle(game);
        Assert.Equal(theirs + drawn, game.State.Player(P1).Hand.Count);
        Assert.Equal(blocked ? P0 : P1, game.State.Object(jewel).Controller);
        Assert.Equal(blocked, game.State.Object(jewel).Tapped);
    }

    static bool MayAttack(Game game, ObjectId id, TargetRef at) =>
        !Characteristics.Of(game.State, game.State.Object(id)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", Hidden).Invoke(game, [Characteristics.Of(game.State, game.State.Object(id)), id, null, (TargetRef?)at]);

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Welcome the Dead", true)]
    [InlineData("Shivan Dragon", false)]
    public void Elsha_casts_the_top_card_at_any_time(string name, bool castable)
    {
        var game = Start();
        Put(game, Named("Elsha of the Infinite"), P0);
        var top = OnLibrary(game, name, P0);
        Mana(game, (Color.Red, 6), (Color.Black, 6));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Mana(game, (Color.Red, 6), (Color.Black, 6));
        Assert.Equal(castable, Playable(game, top));
        // Only from there: a sorcery in hand waits.
        Assert.False(Playable(game, Put(game, Named("Welcome the Dead"), P0, Zone.Hand)));
    }

    [Theory]
    [InlineData(Zone.Hand, false)]
    [InlineData(Zone.Graveyard, true)]
    public void Ignite_the_future_is_free_from_the_graveyard(Zone from, bool free)
    {
        var game = Start();
        var bolt = OnLibrary(game, "Lightning Bolt", P0);
        var ignite = Put(game, Named("Ignite the Future"), P0, from);
        Mana(game, (Color.Red, from == Zone.Hand ? 4 : 8));
        Cast(game, ignite);
        Assert.Equal(Zone.Exile, In(game, bolt));
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(free, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bolt));
        Mana(game, (Color.Red, 1));
        Assert.True(Playable(game, bolt));
    }

    [Theory]
    [InlineData(2, 15)]
    [InlineData(1, 20)]
    public void Olorins_light_sears_with_mastery(int spells, int life)
    {
        var game = Start();
        for (var i = 0; i < spells; i++)
            Put(game, Bolt, P0, Zone.Graveyard);
        var (giant, elf) = (Put(game, Creature("Giant", 5, 5, "Giant"), P1), Put(game, Creature("Elf", 1, 1, "Elf"), P1));
        Spell(game, "Olórin's Searing Light", (Color.Red, 2), (Color.White, 2));
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, giant), In(game, elf)));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    public void Sigurd_turns_a_page_either_way(int option, int lore)
    {
        var game = Start(new Eager(option: option));
        var sigurd = Put(game, Named("Sigurd, Jarl of Ravensthorpe"), P0);
        var saga = Put(game, Named("Kang Dynasty"), P0);
        Settle(game);
        Assert.Equal(1, Counters(game, saga, "lore"));
        Attack(game, sigurd);
        Mana(game, (Color.Red, 1));
        Activate(game, sigurd);
        Assert.Equal(lore, Counters(game, saga, "lore"));
    }

    [Fact]
    public void Call_for_aid_borrows_them_all()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var theirs = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        game.Emit(new Tapped(theirs[0]));
        Spell(game, "Call for Aid", (Color.Red, 5));
        Assert.All(theirs, x => Assert.Equal((P0, false, true), (game.State.Object(x).Controller, game.State.Object(x).Tapped, Has(game, x, "Haste"))));
        Assert.All(theirs.Append(mine), x => Assert.False(MayAttack(game, x, TargetRef.Of(P1))));
        Assert.True(Now(game, theirs[1]).Cant("BeSacrificed"));
        Assert.False(Now(game, mine).Cant("BeSacrificed"));
    }

    [Fact]
    public void Illusionists_gambit_sends_them_elsewhere()
    {
        var game = Start();
        var (a, b) = (Put(game, Bear, P1), Put(game, Bear, P1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Attack(game, a);
        Spell(game, "Illusionist's Gambit", (Color.Blue, 4));
        Assert.Equal((false, false), (game.State.Object(a).Attacking, game.State.Object(a).Tapped));
        Assert.False(MayAttack(game, a, TargetRef.Of(P0)));
        Assert.True(MayAttack(game, b, TargetRef.Of(P0)));
    }

    [Theory]
    [InlineData("Rose Noble", true)]
    [InlineData("The Second Doctor", true)]
    [InlineData("Smuggler's Copter", true)]
    [InlineData("Shivan Dragon", false)]
    public void An_unearthly_child_looks_for_the_doctors_company(string name, bool found)
    {
        var game = Start();
        var card = OnLibrary(game, name, P0);
        Put(game, Named("An Unearthly Child"), P0);
        Settle(game);
        Assert.Equal(found ? Zone.Hand : Zone.Library, In(game, card));
    }

    [Fact]
    public void Kang_dynasty_taps_goads_and_draws()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Put(game, Named("Kang Dynasty"), P0);
        Settle(game);
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Contains(game.State.Temporary, t => t.Target == bear && t.Restrictions?.Contains("Goaded") == true);
        var hand = Hand(game);
        game.Emit(new TurnBegan(2, P1));
        Hit(game, bear, P0, 2);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Sudden_salvation_brings_back_the_fallen(int theirs, int drawn)
    {
        var game = Start();
        var old = Put(game, Bear, P0, Zone.Graveyard);
        var mine = Put(game, Bear, P0);
        game.MoveToZone(mine, Zone.Graveyard, P0);
        var other = Put(game, Bear, P1);
        if (theirs > 0)
            game.MoveToZone(other, Zone.Graveyard, P1);
        var library = game.State.Player(P0).Library.Count;
        Spell(game, "Sudden Salvation", (Color.White, 4));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, old), In(game, mine), game.State.Object(mine).Tapped));
        Assert.Equal((Zone.Battlefield, P1), (In(game, other), game.State.Object(other).Controller));
        Assert.Equal(drawn, library - game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void Pirated_copy_draws_for_its_original_too()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var copy = Enter(game, "Pirated Copy");
        Assert.Equal((2, true, true), (Power(game, copy), Is(game, copy, "Pirate"), Is(game, copy, "Bear")));
        var hand = Hand(game);
        Hit(game, copy, P1, 2);
        Assert.Equal(hand + 1, Hand(game));
        Hit(game, bear, P0, 2);
        Assert.Equal(hand + 2, Hand(game));
        Hit(game, Put(game, Creature("Ogre", 3, 3, "Ogre"), P0), P1, 2);
        Assert.Equal(hand + 2, Hand(game));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(8, 2)]
    public void Mizzixs_mastery_casts_a_copy_of_one_or_all(int mana, int bolts)
    {
        var game = Start(new Eager(face: true));
        var (a, b) = (Put(game, Bolt, P0, Zone.Graveyard), Put(game, Bolt, P0, Zone.Graveyard));
        var mastery = Put(game, Named("Mizzix's Mastery"), P0, Zone.Hand);
        Mana(game, (Color.Red, mana));
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == mastery).ToList();
        game.Take(mana == 8 ? casts.Single(x => x.Alternative != -1) : casts.Single(), P0);
        Settle(game);
        Assert.Equal(20 - 3 * bolts, Life(game, P1));
        Assert.Equal(Zone.Exile, In(game, mastery));
        Assert.Equal(bolts, new[] { a, b }.Count(x => In(game, x) == Zone.Exile));
    }

    [Fact]
    public void Lifestreams_blessing_remembers_the_strongest()
    {
        var game = Start();
        var giant = Put(game, Creature("Giant", 5, 5, "Giant"), P0);
        var blessing = Put(game, Named("Lifestream's Blessing"), P0, Zone.Hand);
        Mana(game, (Color.Green, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == blessing && x.Alternative == -1), P0);
        var library = game.State.Player(P0).Library.Count;
        // Gone before it resolves.
        game.MoveToZone(giant, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((5, 20), (library - game.State.Player(P0).Library.Count, Life(game, P0)));
    }

    [Fact]
    public void Impact_resonance_echoes_the_greatest_blow()
    {
        var game = Start();
        var bear = Put(game, Creature("Ox", 2, 9, "Ox"), P0);
        var giant = Put(game, Creature("Giant", 5, 9, "Giant"), P1);
        Hit(game, bear, P1, 4);
        Hit(game, bear, P1, 2);
        Spell(game, "Impact Resonance", (Color.Red, 2));
        Assert.Equal(4, game.State.Battlefield.Sum(x => x.Damage));
        Assert.NotEqual(0, game.State.Object(giant).Damage);
    }

    [Theory]
    [InlineData("Assassin", true)]
    [InlineData("Bear", false)]
    public void Mari_pays_for_a_hit(string type, bool paid)
    {
        var game = Start();
        Put(game, Named("Mari, the Killing Quill"), P0);
        var victim = Put(game, Bear, P1);
        game.MoveToZone(victim, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal((Zone.Exile, 1), (In(game, victim), Counters(game, victim, "hit")));
        var killer = Put(game, Creature("Killer", 2, 2, type), P0);
        Assert.Equal(paid, Has(game, killer, "Deathtouch"));
        var hand = Hand(game);
        for (var i = 0; i < 2; i++)
            Hit(game, killer, P1, 2);
        Assert.Equal(paid ? 0 : 1, Counters(game, victim, "hit"));
        Assert.Equal((hand + (paid ? 1 : 0), paid ? 2 : 0), (Hand(game), Tokens(game, 0).Count));
    }

    [Fact]
    public void Vault_112_plays_one_for_energy()
    {
        var game = Start();
        foreach (var _ in Enumerable.Range(0, 40))
            Put(game, Bear, P0, Zone.Library);
        var vault = Put(game, Named("Vault 112: Sadistic Simulation"), P0);
        Settle(game);
        for (var i = 0; i < 2; i++)
        {
            game.Emit(new CountersChanged(vault, "lore", 1));
            Settle(game);
        }
        // Two energy from each of the first two chapters: four cards, one of them played.
        Assert.Equal(0, game.State.Player(P0).CountersOf("energy"));
        Assert.Equal(4, game.State.Objects.Values.Count(x => x.Owner == P0 && x.Zone == Zone.Exile) + On(game, P0, x => true));
        Assert.Equal(1, On(game, P0, x => true));
    }

    // "You may cast it. If you don't, create a treasure token": cast there and then for its costs, a creature in combat too, or not at all.
    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void Vaan_casts_what_was_stolen_or_takes_a_treasure(int mana, bool cast)
    {
        var game = Start();
        var vaan = Put(game, Named("Vaan, Street Thief"), P0);
        var bear = Put(game, Bear, P1, Zone.Library);
        OnTop(game, P1, bear);
        if (mana > 0)
            Mana(game, (Color.Green, mana));
        Hit(game, vaan, P1, 2);
        Assert.Equal(cast ? Zone.Battlefield : Zone.Exile, In(game, bear));
        Assert.Equal(cast ? 0 : 1, Tokens(game, 0).Count);
        Assert.False(Playable(game, bear));
    }

    // "For as long as it remains tapped" asked what the permanent is, which hangs on that very effect: the engine never came back.
    [Fact]
    public void Braided_net_holds_what_stays_tapped()
    {
        var game = Start();
        var net = Put(game, Named("Braided Net // Braided Quipu"), P0);
        game.Emit(new CountersChanged(net, "net", 3));
        var rock = Put(game, Named("Millstone"), P1);
        Activate(game, net);
        Assert.True(game.State.Object(rock).Tapped);
        Assert.Contains(game.State.Temporary, t => t.Target == rock && t.ActiveIn(game.State));
        Assert.Contains("Artifact", Traits(game, rock).Types);
        game.Emit(new Untapped(rock));
        Assert.DoesNotContain(game.State.Temporary, t => t.Target == rock && t.ActiveIn(game.State));
    }
}
