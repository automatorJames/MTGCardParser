using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 40: what emerged, what was left unchosen, and permanents that can't phase in.</summary>
public sealed class CoverageUnitFortyTests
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

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    public void Adipose_offspring_multiplies_as_it_emerges(bool emerged, int tokens)
    {
        var game = Start();
        var ox = Put(game, Creature("Ox", 1, 4, "Ox"), P0);
        var adipose = Put(game, Named("Adipose Offspring"), P0, Zone.Hand);
        Mana(game, (Color.White, 6));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == adipose).ToList();
        Assert.Equal(2, casts.Count);
        game.Take(casts.Single(x => (x.Alternative != -1) == emerged), P0);
        Settle(game);
        Assert.Equal(tokens, Tokens(game, 0).Count);
        Assert.All(Tokens(game, 0), x => Assert.Equal(2, Power(game, x.Id)));
        Assert.Equal(emerged ? Zone.Graveyard : Zone.Battlefield, In(game, ox));
    }

    [Fact]
    public void Mirror_of_the_forebears_stays_an_artifact()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var mirror = Enter(game, "Mirror of the Forebears");
        game.Emit(new ChoiceRecorded(mirror, "CreatureType", "Bear"));
        Mana(game, (Color.Green, 1));
        Activate(game, mirror);
        Assert.Equal((2, true), (Power(game, mirror), Is(game, mirror, "Bear")));
        Assert.True(Is(game, mirror, "Artifact") && Is(game, mirror, "Creature"));
        game.Emit(new TemporaryEffectsExpired(1));
        Assert.False(Is(game, mirror, "Creature"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Regnas_sanction_builds_or_taps(int option)
    {
        var game = Start(new Eager(option: option));
        var mine = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        var theirs = new[] { Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1) };
        Spell(game, "Regna's Sanction", (Color.White, 4));
        foreach (var side in new[] { mine, theirs })
        {
            Assert.All(side, x => Assert.Equal(option == 0 ? 1 : 0, Counters(game, x)));
            Assert.Equal(option == 0 ? side.Length : 1, side.Count(x => !game.State.Object(x).Tapped));
        }
    }

    [Fact]
    public void Kozilek_manifests_and_draws()
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        var kozilek = Put(game, Named("Kozilek, the Broken Reality"), P0, Zone.Hand);
        Mana(game, (Color.Green, 9));
        var library = game.State.Player(P0).Library.Count;
        Cast(game, kozilek);
        Assert.Equal(2, On(game, P0, x => x.FaceDown));
        Assert.Equal(1, On(game, P1, x => x.FaceDown));
        Assert.Equal(library - 3, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void Disciple_of_caelus_nin_leaves_five_each()
    {
        var game = Start();
        for (var i = 0; i < 7; i++)
            Put(game, Bear, P1);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, P0);
        var disciple = Enter(game, "Disciple of Caelus Nin");
        Assert.Equal(5, On(game, P1, x => true));
        Assert.Equal(4, On(game, P0, x => true));
        Assert.Equal(Zone.Battlefield, In(game, disciple));
        var gone = game.State.Objects.Values.Where(x => x.PhasedOut).Select(x => x.Id).ToList();
        Assert.Equal(2, gone.Count);
        Assert.False(game.PhaseIn(gone[0]));
        game.MoveToZone(disciple, Zone.Graveyard, P0);
        Assert.True(game.PhaseIn(gone[0]));
    }

    [Fact]
    public void Smelting_vat_melts_one_into_two()
    {
        var game = Start();
        var vat = Put(game, Named("Smelting Vat"), P0);
        var food = Put(game, Rock("Slab", 5, "Artifact"), P0);
        var (a, b, big, golem) = (Put(game, Rock("Two", 2, "Artifact"), P0, Zone.Library), Put(game, Rock("Three", 3, "Artifact"), P0, Zone.Library),
            Put(game, Rock("Six", 6, "Artifact"), P0, Zone.Library), Put(game, Rock("Golem", 1, "Artifact", "Creature"), P0, Zone.Library));
        OnTop(game, P0, a, b, big, golem);
        Mana(game, (Color.Green, 1));
        Activate(game, vat);
        Assert.Equal((Zone.Graveyard, Zone.Library, Zone.Library), (In(game, food), In(game, big), In(game, golem)));
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, a), In(game, b)));
    }

    [Fact]
    public void Negan_and_the_opponent_each_name_one()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, P1);
        Enter(game, "Negan, the Cold-Blooded");
        var left = On(game, P1, x => true);
        Assert.InRange(left, 1, 2);
        Assert.Equal(3 - left, Tokens(game, 0).Count);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Sculpted_sunburst_leaves_the_two_chosen()
    {
        var game = Start();
        var (small, big) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var (giant, elf, other) = (Put(game, Creature("Giant", 5, 5, "Giant"), P1), Put(game, Creature("Elf", 1, 1, "Elf"), P1), Put(game, Creature("Elf", 1, 1, "Elf"), P1));
        Spell(game, "Sculpted Sunburst", (Color.White, 5));
        Assert.Equal(1, new[] { small, big }.Count(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(1, new[] { elf, other }.Count(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(Zone.Exile, In(game, giant));
    }

    [Fact]
    public void Sculpted_sunburst_does_nothing_without_one_of_yours()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Spell(game, "Sculpted Sunburst", (Color.White, 5));
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void Fraying_line_holds_while_paid_for(int mana, bool holds)
    {
        var game = Start();
        var line = Put(game, Named("Fraying Line"), P0);
        var (roped, loose, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        Settle(game);
        foreach (var bear in new[] { roped, loose, theirs })
            game.Emit(new CountersChanged(bear, "rope", -Counters(game, bear, "rope")));
        game.Emit(new CountersChanged(roped, "rope", 1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        if (mana > 0)
            Mana(game, (Color.Green, mana));
        Settle(game);
        Assert.Equal(holds ? Zone.Battlefield : Zone.Exile, In(game, line));
        Assert.Equal(holds ? Zone.Battlefield : Zone.Exile, In(game, loose));
        Assert.Equal(holds ? Zone.Battlefield : Zone.Exile, In(game, theirs));
        Assert.Equal(Zone.Battlefield, In(game, roped));
        Assert.Equal(holds ? 2 : 0, new[] { roped, loose, theirs }.Where(x => In(game, x) == Zone.Battlefield).Sum(x => Counters(game, x, "rope")));
    }

    [Fact]
    public void Serene_master_trades_powers()
    {
        var game = Start();
        var master = Put(game, Named("Serene Master"), P0);
        var ogre = Put(game, Creature("Ogre", 5, 5, "Ogre"), P1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Attack(game, ogre);
        game.Emit(new BlockersDeclared(P0, [(master, ogre)]));
        Settle(game);
        Assert.Equal((5, 0), (Power(game, master), Power(game, ogre)));
        To(game, Step.Main2, P1);
        Assert.Equal((0, 5), (Power(game, master), Power(game, ogre)));
    }

    [Theory]
    [InlineData("Forest", 0)]
    [InlineData("Desert", 1)]
    public void Wonderscape_sage_keeps_the_card_for_an_odd_land(string type, int kept)
    {
        var game = Start();
        var sage = Put(game, Named("Wonderscape Sage"), P0);
        var land = Put(game, Cards.Basic("Forest") with { Name = "Test Land", Subtypes = [type], Supertypes = [] }, P0);
        var hand = Hand(game);
        Activate(game, sage);
        Assert.Equal(1, game.State.Player(P0).Graveyard.Count + kept);
        // The land and the card drawn, less the one discarded.
        Assert.Equal(hand + 1 + kept, Hand(game));
    }
}
