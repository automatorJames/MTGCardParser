using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 45: first costs of a turn that are free, what else is given to cast a spell, and ends that come early.</summary>
public sealed class CoverageUnitFortyFiveTests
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

    /// <summary>Picks what has the name given whenever it can, and pays or not as told.</summary>
    sealed class Fed(string name, bool yes = true) : IDecisionMaker
    {
        readonly Eager _else = new(yes);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).ToList() is { Count: > 0 } named
                ? DecisionResponse.Of(named.Take(1)) : _else.Decide(state, decision);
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

    static IEnumerable<CastSpell> Casts(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card);
    }

    static ObjectId Top(Game game, CardDefinition card, PlayerId of)
    {
        var id = Put(game, card, of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    /// <summary>Attacks a planeswalker with everything, or the player.</summary>
    sealed class Strikes(bool walker) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attack ? new DecisionResponse(Attacks: attack.Candidates.Select(x => (x, attack.Defenders.First(d => d.IsObject == walker))).ToImmutableList()) : _rest.Decide(state, decision);
    }

    /// <summary>Attacks with nothing and blocks with all it can.</summary>
    sealed class Blocks : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseBlockers blocks => new DecisionResponse(Blocks: blocks.LegalBlocks),
            ChooseAttackers => DecisionResponse.Of(Enumerable.Empty<ObjectId>()),
            _ => _rest.Decide(state, decision),
        };
    }

    static ObjectId Mark(Game game, string name, PlayerId of) => Put(game, Named(name), of);

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    [Theory]
    [InlineData("Test Bear", true)]
    [InlineData("Divination", false)]
    public void Helbrute_returns_for_another_creature_card(string other, bool castable)
    {
        var game = Start();
        var brute = Put(game, Named("Helbrute"), P0, Zone.Graveyard);
        var fodder = Put(game, other == "Test Bear" ? Bear : Named(other), P0, Zone.Graveyard);
        Mana(game, (Color.Black, 4), (Color.Red, 1));
        Assert.Equal(castable, Casts(game, brute).Any());
        if (!castable)
            return;
        Cast(game, brute);
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, brute), In(game, fodder)));
    }

    [Fact]
    public void Into_the_pit_takes_a_nonland_permanent()
    {
        var game = Start(new Fed("Mind Stone"));
        var pit = Mark(game, "Into the Pit", P0);
        var stone = Mark(game, "Mind Stone", P0);
        var top = Top(game, Bear, P0);
        Mana(game, (Color.Green, 2));
        Cast(game, top);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, Zone.Battlefield), (In(game, top), In(game, stone), In(game, pit)));
    }

    [Fact]
    public void Brushrazer_plays_what_it_exiled_when_something_was_given_up()
    {
        var game = Start();
        Mark(game, "Evendo Brushrazer", P0);
        var bear = Put(game, Bear, P0);
        game.Sacrifice(P0, bear);
        Settle(game);
        var exiled = Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile).Id;
        bool Playable()
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == exiled);
        }
        Assert.True(Playable());
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(Playable());
    }

    [Fact]
    public void Unstable_amulet_holds_one_card_at_a_time()
    {
        var game = Start();
        var amulet = Enter(game, "Unstable Amulet");
        game.Emit(new EnergyChanged(P0, 2));
        Assert.Equal(4, game.P0().Energy);
        bool Playable(ObjectId card)
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == card);
        }
        var (first, second) = (game.P0().Library[0], game.P0().Library[1]);
        Activate(game, amulet);
        Assert.True(Playable(first));
        game.Emit(new Untapped(amulet));
        Activate(game, amulet);
        Assert.Equal((false, true, 0), (Playable(first), Playable(second), game.P0().Energy));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Echoes_of_eternity_doubles_what_triggers(bool echoes)
    {
        var game = Start();
        if (echoes)
            Mark(game, "Echoes of Eternity", P0);
        var life = game.P0().Life;
        Enter(game, "Filigree Familiar");
        Assert.Equal(life + (echoes ? 4 : 2), game.P0().Life);
        var hand = game.P0().Hand.Count;
        var kozilek = Put(game, Named("Kozilek, Butcher of Truth"), P0, Zone.Hand);
        Mana(game, (Color.Green, 10));
        Cast(game, kozilek);
        // The one cast; the copy Echoes makes of it isn't cast.
        Assert.Equal(hand + (echoes ? 8 : 4), game.P0().Hand.Count);
    }

    [Fact]
    public void First_family_counts_colors_of_spells_and_permanents()
    {
        var game = Start();
        Put(game, Cards.Vanilla("Soldier", "{W}", 1, 1, "Soldier"), P0);
        Put(game, Cards.Vanilla("Imp", "{B}", 1, 1, "Imp"), P1);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        var hand = game.P0().Hand.Count;
        var life = game.P0().Life;
        Spell(game, "First Family", (Color.Green, 2), (Color.Blue, 2));
        // White, red, and its own green and blue.
        Assert.Equal((hand + 4, life + 4), (game.P0().Hand.Count, game.P0().Life));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Everything_comes_to_dust_but_the_convokers_kin(bool convoked)
    {
        var game = Start();
        var elf = Put(game, Cards.Vanilla("Elf", "{W}", 1, 1, "Elf"), P0);
        var kin = Put(game, Cards.Vanilla("Kin", "{G}", 1, 1, "Elf"), P1);
        var shifter = Put(game, Cards.Vanilla("Shifter", "{U}", 1, 1, "Shapeshifter") with { Keywords = ["Changeling"] }, P1);
        var bear = Put(game, Bear, P1);
        var stone = Mark(game, "Mind Stone", P1);
        var anthem = Mark(game, "Glorious Anthem", P1);
        var land = Put(game, Cards.Basic("Plains"), P1);
        if (!convoked)
            game.Emit(new Tapped(elf));
        Spell(game, "Everything Comes to Dust", (Color.White, convoked ? 9 : 10));
        var after = convoked ? Zone.Battlefield : Zone.Exile;
        Assert.Equal((after, after, after), (In(game, elf), In(game, kin), In(game, shifter)));
        Assert.Equal((Zone.Exile, Zone.Exile, Zone.Exile, Zone.Battlefield), (In(game, bear), In(game, stone), In(game, anthem), In(game, land)));
    }

    [Theory]
    [InlineData(true, "Clue")]
    [InlineData(false, "Soldier")]
    public void Flitwing_may_make_clues(bool yes, string type)
    {
        var game = Start(new Eager(yes));
        Mark(game, "Flitwing, Lyev Detective", P0);
        Spell(game, "Raise the Alarm", (Color.White, 2));
        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, x => Assert.Contains(type, x.Card.Subtypes));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Firemane_rewards_those_who_attack_elsewhere(bool walker, int drawn)
    {
        var game = Start(second: new Strikes(walker));
        Mark(game, "Firemane Commando", P0);
        Put(game, Named("Ajani Goldmane"), P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        game.PlayTurn(P1);
        Assert.Equal(2, game.Log.OfType<AttackersDeclared>().Single().Attackers.Count);
        Assert.Equal(drawn, game.Log.OfType<Drew>().Count(x => x.Player == P1 && !x.DrawStep) - game.Log.TakeWhile(x => x is not AttackersDeclared).OfType<Drew>().Count(x => x.Player == P1 && !x.DrawStep));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Tegwylls_scouring_is_quick_with_three_fliers(int fliers, bool castable)
    {
        var game = Start();
        for (var i = 0; i < fliers; i++)
            Mark(game, "Storm Crow", P0);
        Put(game, Bear, P0);
        var scouring = Put(game, Named("Tegwyll's Scouring"), P0, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Mana(game, (Color.Black, 6));
        Assert.Equal(castable, Casts(game, scouring).Any());
        // In your own main phase nothing is tapped for it.
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.True(Casts(game, scouring).Any());
        Cast(game, scouring);
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.IsToken));
        Assert.Equal(0, game.BattlefieldOf(0).Count(x => x.Card.Name == "Storm Crow"));
    }

    [Fact]
    public void Stunning_reversal_saves_you_once()
    {
        var game = Start();
        Spell(game, "Stunning Reversal", (Color.Black, 4));
        var hand = game.P0().Hand.Count;
        game.Emit(new LifeChanged(P0, -25, "lose"));
        Settle(game);
        Assert.False(game.State.Over);
        Assert.Equal((1, hand + 7), (game.P0().Life, game.P0().Hand.Count));
        game.Emit(new LifeChanged(P0, -5, "lose"));
        game.CheckStateAndTriggers();
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Stunning_reversal_is_for_the_turn()
    {
        var game = Start();
        Spell(game, "Stunning Reversal", (Color.Black, 4));
        game.Emit(new TemporaryEffectsExpired(1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new LifeChanged(P0, -25, "lose"));
        game.CheckStateAndTriggers();
        Assert.True(game.P0().Lost);
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Yurlok_burns_unspent_mana(bool yurlok, int life)
    {
        var game = Start(new Blocks());
        if (yurlok)
            Mark(game, "Yurlok of Scorch Thrash", P0);
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        game.PlayTurn(P0);
        Assert.Equal((life, 0), (game.P0().Life, game.P0().Pool.Total));
    }

    [Fact]
    public void Gavi_cycles_the_first_card_for_nothing()
    {
        var game = Start();
        Mark(game, "Gavi, Nest Warden", P0);
        var cards = Enumerable.Range(0, 2).Select(_ => Put(game, Named("Gilded Light"), P0, Zone.Hand)).ToList();
        var hand = game.P0().Hand.Count;
        Assert.Single(Abilities(game, cards[0]));
        Activate(game, cards[0]);
        Assert.Equal((Zone.Graveyard, hand), (In(game, cards[0]), game.P0().Hand.Count));
        Assert.Empty(Abilities(game, cards[1]));
        game.Emit(new TurnBegan(2, P1));
        Assert.Single(Abilities(game, cards[1]));
    }

    [Fact]
    public void Forge_anew_equips_first_for_nothing_on_your_turn()
    {
        var game = Start();
        Mark(game, "Forge Anew", P0);
        var axes = Enumerable.Range(0, 2).Select(_ => Mark(game, "Bonesplitter", P0)).ToList();
        var bear = Put(game, Bear, P0);
        Assert.Single(Abilities(game, axes[0]));
        Activate(game, axes[0]);
        Assert.Equal(bear, game.State.Object(axes[0]).AttachedTo);
        Assert.Empty(Abilities(game, axes[1]));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.Empty(Abilities(game, axes[1]));
    }

    [Fact]
    public void Advancing_the_spirit_powers_up_first_for_nothing()
    {
        var game = Start();
        var brawlers = Enumerable.Range(0, 2).Select(_ => Mark(game, "Brave Brawler", P0)).ToList();
        Assert.Empty(Abilities(game, brawlers[0]));
        Mark(game, "Advancing the Spirit", P0);
        Assert.Single(Abilities(game, brawlers[0]));
        Activate(game, brawlers[0]);
        Assert.Equal(2, Counters(game, brawlers[0]));
        Assert.Empty(Abilities(game, brawlers[1]));
        game.Emit(new TurnBegan(2, P1));
        Assert.Empty(Abilities(game, brawlers[1]));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Single(Abilities(game, brawlers[1]));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(3, 6)]
    public void Reed_draws_four_the_first_time(int count, int drawn)
    {
        var game = Start();
        Mark(game, "Reed Richards, Smartest Man", P0);
        game.Emit(new Drew(P0, null, true));
        var hand = game.P0().Hand.Count;
        game.Draw(P0, count);
        Assert.Equal(hand + drawn, game.P0().Hand.Count);
        game.Draw(P0, 1);
        Assert.Equal(hand + drawn + 1, game.P0().Hand.Count);
        game.Emit(new TurnBegan(2, P1));
        game.Draw(P0, 1);
        Assert.Equal(hand + drawn + 5, game.P0().Hand.Count);
    }

    [Fact]
    public void Fear_of_sleep_paralysis_keeps_theirs_stunned()
    {
        var game = Start();
        Mark(game, "Fear of Sleep Paralysis", P0);
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        foreach (var id in new[] { mine, theirs })
        {
            game.Emit(new CountersChanged(id, "stun", 1));
            game.Emit(new Tapped(id));
            game.Untap(id);
            game.Untap(id);
        }
        Assert.Equal((0, false), (Counters(game, mine, "stun"), game.State.Object(mine).Tapped));
        Assert.Equal((1, true), (Counters(game, theirs, "stun"), game.State.Object(theirs).Tapped));
    }

    /// <summary>Casts what it can in the step named.</summary>
    sealed class CastsIn(Step step) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction action ? action.Options.ToList().FindIndex(x => x is CastSpell) is >= 0 and var at && state.Step == step ? DecisionResponse.Choose(at) : DecisionResponse.Pass : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData(Step.DeclareAttackers)]
    [InlineData(Step.DeclareBlockers)]
    public void Mandate_of_peace_ends_the_combat(Step step)
    {
        var game = Start(new CastsIn(step));
        foreach (var id in game.P0().Hand.ToList())
            game.MoveToZone(id, Zone.Library, P0);
        var mandate = Put(game, Named("Mandate of Peace"), P0, Zone.Hand);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Plains"), P0);
        Put(game, Bear, P0);
        game.PlayTurn(P0);
        Assert.Equal(Zone.Exile, In(game, mandate));
        Assert.Single(game.Log.OfType<AttackersDeclared>());
        Assert.Equal(20, game.P1().Life);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Attacking);
        var steps = game.Log.SkipWhile(x => x is not AttackersDeclared).OfType<StepBegan>().Select(x => x.Step).ToList();
        Assert.DoesNotContain(Step.CombatDamage, steps);
        Assert.Contains(Step.Main2, steps);
        Assert.Contains(Step.End, steps);
    }

    [Fact]
    public void Eventides_shadow_draws_for_what_it_removes()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new CountersChanged(mine, "charge", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 2));
        game.Emit(new CountersChanged(theirs, "charge", 1));
        var hand = game.P0().Hand.Count;
        Spell(game, "Eventide's Shadow", (Color.Black, 5));
        Assert.Equal((0, 0, 0), (Counters(game, mine, "charge"), Counters(game, theirs), Counters(game, theirs, "charge")));
        Assert.Equal((hand + 4, 16), (game.P0().Hand.Count, game.P0().Life));
    }
}
