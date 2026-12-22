using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 33: what was milled this turn, dice as it enters, and what two creatures share or do not.</summary>
public sealed class CoverageUnitThirtyThreeTests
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

    static ObjectId Mill(Game game, CardDefinition card, PlayerId of)
    {
        var id = Put(game, card, of, Zone.Library);
        game.Emit(new ZoneMoved(id, Zone.Library, Zone.Graveyard, of));
        game.Emit(new Milled(of, id));
        return id;
    }

    static bool Castable(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    [Fact]
    public void Raul_casts_one_card_milled_this_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Raul, Trouble Shooter"), P0);
        var old = Put(game, Bear, P0, Zone.Graveyard);
        var (one, two) = (Mill(game, Bear, P0), Mill(game, Bear, P0));
        Mana(game, (Color.Green, 6));
        Assert.False(Castable(game, old));
        Assert.True(Castable(game, one));
        Cast(game, one);
        Assert.Equal(Zone.Battlefield, In(game, one));
        Assert.False(Castable(game, two));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sister_of_silence_counters_an_instant_and_not_a_creature(bool instant)
    {
        var game = Start();
        var bolt = Put(game, instant ? Bolt : Creature("Flashy", 1, 1) with { Keywords = ["Flash"] }, P1, Zone.Hand);
        foreach (var color in new[] { Color.Red, Color.Green, Color.Green })
            game.Emit(new ManaAdded(P1, color, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Put(game, Cards.Named("Sister of Silence"), P0);
        Settle(game);
        Assert.Equal(instant ? Zone.Graveyard : Zone.Battlefield, In(game, bolt));
        Assert.Equal(20, game.P0().Life);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Neverwinter_hydra_enters_with_what_x_dice_total(int x)
    {
        var game = Start();
        var hydra = Put(game, Cards.Named("Neverwinter Hydra"), P0, Zone.Hand);
        Mana(game, (Color.Green, 2 + 2 * x));
        Cast(game, hydra);
        Assert.Equal(Zone.Battlefield, In(game, hydra));
        Assert.InRange(Counters(game, hydra), x, 6 * x);
        Assert.Equal(x, game.LastDice.Count);
        Assert.Equal(game.LastDice.Sum(), Counters(game, hydra));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Trench_behemoth_makes_a_creature_attack_on_its_own_turn(bool land)
    {
        var game = Start(second: new PassiveAgent());
        Put(game, Cards.Named("Trench Behemoth"), P0);
        var theirs = Put(game, Creature("Theirs", 1, 1), P1);
        game.Emit(new SummoningSicknessCleared(P1));
        Settle(game);
        if (land)
            Enter(game, "Forest");
        game.PlayTurn(P1);
        Assert.Equal(land, game.Log.OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(theirs)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Twins_of_discord_keep_the_chosen_half_from_blocking(int option)
    {
        var game = Start(new Eager(option: option));
        var odd = Put(game, Rock("Odd", 3, "Creature"), P1);
        var even = Put(game, Rock("Even", 2, "Creature"), P1);
        var twins = Attack(game, "Twins of Discord");
        Assert.NotEqual(CanBlock(game, twins, odd), CanBlock(game, twins, even));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Asgardian_inspiration_returns_for_two(bool pays, bool combat, bool back)
    {
        var game = Start(new Eager(pays));
        var card = Put(game, Cards.Named("Asgardian Inspiration"), P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0);
        Mana(game, (Color.Red, 2));
        Hit(game, bear, P1, 1, combat);
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, card));
    }

    [Theory]
    [InlineData(true, true, 15)]
    [InlineData(true, false, 20)]
    [InlineData(false, true, 15)]
    public void Snort_burns_only_who_discarded(bool mine, bool theirs, int life)
    {
        var game = Start(new Eager(mine), new Eager(theirs));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var (held, other) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Spell(game, "Snort", (Color.Red, 4));
        Assert.Equal(mine ? 5 : 1, game.P0().Hand.Count);
        Assert.Equal(theirs ? 5 : 1, game.State.Player(P1).Hand.Count);
        Assert.Equal(life, game.State.Player(P1).Life);
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(mine ? Zone.Graveyard : Zone.Hand, In(game, held));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Virtual_assistant_asks_for_teamwork(bool team)
    {
        var game = Start(new Eager(team));
        Put(game, Cards.Named("Virtual Assistant"), P0);
        Put(game, Creature("Big", 5, 5), P0);
        Put(game, Creature("Target", 5, 9), P1);
        Put(game, Rock("Relic", 1, "Artifact"), P1);
        Spell(game, "HULK SMASH!", (Color.Red, 2));
        Assert.Equal(team, game.Log.Any(x => x is CastOptionsChosen { Options: var options } && options.Contains("Teamwork")));
        Assert.Equal(team ? 1 : 0, Tokens(game, 0).Count(x => x.Card.Subtypes.Contains("Robot")));
    }

    [Fact]
    public void Scrap_mastery_trades_the_artifacts_for_the_dead_ones()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Rock("A", 1, "Artifact"), P0), Put(game, Rock("B", 1, "Artifact"), P1));
        var (dead, gone) = (Put(game, Rock("C", 1, "Artifact"), P0, Zone.Graveyard), Put(game, Rock("D", 1, "Artifact"), P1, Zone.Graveyard));
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Spell(game, "Scrap Mastery", (Color.Red, 5));
        Assert.All(new[] { mine, theirs, bear }, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.All(new[] { dead, gone }, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.Equal(P1, game.State.Object(gone).Controller);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Alandra_grows_on_the_fifth_card(int cards, bool grown)
    {
        var game = Start();
        var alandra = Put(game, Cards.Named("Alandra, Sky Dreamer"), P0);
        var (drake, bear) = (Put(game, Creature("Drake", 2, 2, "Drake"), P0), Put(game, Bear, P0));
        EmptyHand(game, P0);
        var before = Power(game, alandra);
        for (var i = 0; i < cards; i++)
        {
            game.Emit(new Drew(P0, game.P0().Library[0]));
            Settle(game);
        }
        var x = grown ? game.P0().Hand.Count : 0;
        Assert.Equal(before + x, Power(game, alandra));
        Assert.Equal(2 + x, Power(game, drake));
        Assert.Equal(2, Power(game, bear));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Preston_copies_what_was_not_cast(bool cast)
    {
        var game = Start();
        Put(game, Cards.Named("Preston, the Vanisher"), P0);
        Settle(game);
        var card = Put(game, Bear, P0, cast ? Zone.Hand : Zone.Battlefield);
        if (cast)
        {
            Mana(game, (Color.Green, 2));
            Cast(game, card);
        }
        Settle(game);
        if (cast)
        {
            Assert.Empty(Tokens(game, 0));
            return;
        }
        var token = Assert.Single(Tokens(game, 0));
        var now = Now(game, token.Id);
        Assert.Equal((0, 1), (now.Power, now.Toughness));
        Assert.Contains(Color.White, now.Colors);
        Assert.DoesNotContain(Color.Green, now.Colors);
        Assert.Contains("Illusion", now.Subtypes);
        Assert.DoesNotContain("Bear", now.Subtypes);
        Assert.Equal("Test Bear", token.Card.Name);
    }

    [Theory]
    [InlineData("Cleric", "Lifelink")]
    [InlineData("Rogue", "Deathtouch")]
    [InlineData("Warrior", "Haste")]
    [InlineData("Wizard", "Flying")]
    [InlineData("Bear", null)]
    public void Multiclass_baldric_gives_by_class(string type, string keyword)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var baldric = Put(game, Cards.Named("Multiclass Baldric"), P0);
        game.Emit(new Attached(baldric, bear));
        Put(game, Creature("Friend", 1, 1, type), P0);
        foreach (var each in new[] { "Lifelink", "Deathtouch", "Haste", "Flying" })
            Assert.Equal(each == keyword, Has(game, bear, each));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Ravenloft_adventurer_counts_the_hits(bool dungeon, int life)
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
        {
            var card = Put(game, Bear, P1, Zone.Exile);
            if (i < 2)
                game.Emit(new CountersChanged(card, "hit", 1));
        }
        if (dungeon)
            game.Emit(new DungeonCompleted(P0));
        Attack(game, "Ravenloft Adventurer");
        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Seifer_sharpens_what_two_block(int blockers)
    {
        var game = Start();
        Put(game, Cards.Named("Seifer, Balamb Rival"), P0);
        var bear = Put(game, Bear, P0);
        Attack(game, bear);
        game.Emit(new BlockersDeclared(P1, [.. Enumerable.Range(0, blockers).Select(_ => (Put(game, Bear, P1), bear))]));
        Settle(game);
        Assert.Equal(blockers == 2, Has(game, bear, "Deathtouch"));
    }

    [Fact]
    public void Profane_transfusion_makes_the_difference()
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, -13, "test"));
        Spell(game, "Profane Transfusion", (Color.Black, 9));
        Assert.Equal((20, 7), (game.P0().Life, game.State.Player(P1).Life));
        var horror = Now(game, Assert.Single(Tokens(game, 0)).Id);
        Assert.Equal((13, 13), (horror.Power, horror.Toughness));
        Assert.True(horror.IsCreature && horror.Types.Contains("Artifact") && horror.Colors.Count == 0);
    }

    [Fact]
    public void Hiveheart_shaman_finds_a_new_land_type()
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0);
        Attack(game, "Hiveheart Shaman");
        Assert.Single(game.BattlefieldOf(0), x => x.Card.Types.Contains("Land"));
        var island = Put(game, Cards.Basic("Island"), P0, Zone.Library);
        Attack(game, "Hiveheart Shaman");
        Assert.Equal(Zone.Battlefield, In(game, island));
    }

    [Theory]
    [InlineData("Elf", true)]
    [InlineData("Bear", false)]
    public void Rivals_duel_wants_strangers(string type, bool fights)
    {
        var game = Start();
        var (one, two) = (Put(game, Creature("One", 2, 5), P0), Put(game, Creature("Two", 3, 5, type), P1));
        var duel = Put(game, Cards.Named("Rivals' Duel"), P0, Zone.Hand);
        Mana(game, (Color.Red, 4));
        Assert.Equal(fights, Castable(game, duel));
        if (!fights)
            return;
        Cast(game, duel);
        Assert.Equal((3, 2), (game.State.Object(one).Damage, game.State.Object(two).Damage));
    }

    [Theory]
    [InlineData("Bear", true)]
    [InlineData("Elf", false)]
    public void Weight_of_conscience_wants_kin(string type, bool can)
    {
        var game = Start();
        var victim = Put(game, Creature("Victim", 3, 3, "Ogre"), P1);
        var weight = Put(game, Cards.Named("Weight of Conscience"), P0);
        game.Emit(new Attached(weight, victim));
        var (goat, one, two) = (Put(game, Creature("Goat", 1, 1, "Goat"), P0), Put(game, Bear, P0), Put(game, Creature("Two", 1, 1, type), P0));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == weight));
        if (!can)
            return;
        Activate(game, weight);
        Assert.Equal(Zone.Exile, In(game, victim));
        Assert.True(game.State.Object(one).Tapped && game.State.Object(two).Tapped);
        Assert.False(game.State.Object(goat).Tapped);
    }

    /// <summary>Player one's artifact creature, its "{1}: draw a card" on the stack, and player zero to answer.</summary>
    static ObjectId Activated(Game game, string name = "Arcane Encyclopedia")
    {
        var book = Put(game, Cards.Named(name), P1);
        game.Emit(new ManaAdded(P1, Color.Green, 5));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == book), P1);
        return book;
    }

    [Theory]
    [InlineData("Interdict", true)]
    [InlineData("Louisoix's Sacrifice", true)]
    [InlineData("Spider-Sense", false)]
    public void An_ability_on_the_stack_is_a_target(string name, bool can)
    {
        var game = Start();
        Activated(game);
        var held = game.State.Player(P1).Hand.Count;
        Put(game, Cards.Vanilla("Legend", "{1}", 1, 1) with { Supertypes = ["Legendary"] }, P0);
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        Mana(game, (Color.Blue, 6));
        Assert.Equal(can, Castable(game, card));
        if (!can)
            return;
        Cast(game, card);
        Assert.Empty(game.State.Stack);
        Assert.Equal(held, game.State.Player(P1).Hand.Count);
    }

    [Fact]
    public void Ouphe_vandals_break_what_they_stop()
    {
        var game = Start();
        var ouphe = Put(game, Cards.Named("Ouphe Vandals"), P0);
        var book = Activated(game);
        var held = game.State.Player(P1).Hand.Count;
        Mana(game, (Color.Green, 1));
        Activate(game, ouphe);
        Assert.Equal(held, game.State.Player(P1).Hand.Count);
        Assert.Equal(Zone.Graveyard, In(game, book));
    }

    [Fact]
    public void Peter_parkers_camera_copies_an_ability()
    {
        var game = Start();
        var book = Put(game, Cards.Named("Arcane Encyclopedia"), P0);
        var camera = Put(game, Cards.Named("Peter Parker's Camera"), P0);
        game.Emit(new CountersChanged(camera, "film", 3));
        EmptyHand(game, P0);
        Mana(game, (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == book), P0);
        Activate(game, camera);
        Assert.Equal(2, game.P0().Hand.Count);
    }

    [Fact]
    public void Interdict_silences_the_permanent_for_the_turn()
    {
        var game = Start();
        var book = Activated(game);
        Spell(game, "Interdict", (Color.Blue, 2));
        game.Emit(new Untapped(book));
        game.Emit(new ManaAdded(P1, Color.Green, 5));
        game.Emit(new PriorityGiven(P1));
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == book);
    }

    /// <summary>Whether player one's pinger could be used, on the turn that began.</summary>
    static bool Pings(Game game, ObjectId pinger, PlayerId whose)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        game.Emit(new StepBegan(Step.Main1, whose));
        game.Emit(new Untapped(pinger));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Emit(new PriorityGiven(P1));
        return game.LegalActions(P1).OfType<ActivateAbility>().Any(x => x.Source == pinger);
    }

    [Fact]
    public void Dovin_baan_silences_through_their_turn()
    {
        var game = Start();
        var pinger = Put(game, Cards.Named("Prodigal Sorcerer"), P1);
        Turn(game, Put(game, Cards.Named("Dovin Baan"), P0), "gets -3/-0");
        Assert.False(Pings(game, pinger, P1));
    }

    [Fact]
    public void Xathrid_gorgon_petrifies_for_good()
    {
        var game = Start();
        var pinger = Put(game, Cards.Named("Prodigal Sorcerer"), P1);
        Use(game, Put(game, Cards.Named("Xathrid Gorgon"), P0), (Color.Black, 3));
        Assert.False(Pings(game, pinger, P1));
        Assert.False(Pings(game, pinger, P0));
        Assert.False(Pings(game, pinger, P1));
    }

    [Fact]
    public void Deadlock_trap_silences_for_the_turn_alone()
    {
        var game = Start();
        var pinger = Put(game, Cards.Named("Prodigal Sorcerer"), P1);
        game.Emit(new EnergyChanged(P0, 3));
        var trap = Put(game, Cards.Named("Deadlock Trap"), P0);
        Settle(game);
        game.Emit(new Untapped(trap));
        Use(game, trap);
        game.Emit(new Untapped(pinger));
        game.Emit(new PriorityGiven(P1));
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == pinger);
        Assert.True(Pings(game, pinger, P1));
    }
}
