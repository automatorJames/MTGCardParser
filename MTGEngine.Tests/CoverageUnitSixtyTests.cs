using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 60: attack taxes held for a time, cards crafted from many, plays allowed on each player's turn, and votes for a player.</summary>
public sealed class CoverageUnitSixtyTests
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

    static void Upkeep(Game game, PlayerId whose, int turn)
    {
        game.Emit(new TurnBegan(turn, whose));
        Begin(game, Step.Upkeep, whose);
    }

    /// <summary>Says no once, after so many yeses, to a question that mentions the words given; else as <see cref="Eager"/>.</summary>
    sealed class Upto(int times, string about, int number = 0) : IDecisionMaker
    {
        readonly Eager _else = new();
        int _left = times;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo asked && asked.Prompt.Contains(about, StringComparison.OrdinalIgnoreCase) ? new DecisionResponse(Yes: _left-- != 0)
            : decision is ChooseNumber && number > 0 ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    static bool CanAttack(Game game, ObjectId attacker, PlayerId player) =>
        !Characteristics.Of(game.State, game.State.Object(attacker)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(game, [Characteristics.Of(game.State, game.State.Object(attacker)), attacker, null, (TargetRef?)TargetRef.Of(player)]);

    static void Raid(Game game, params ObjectId[] attackers)
    {
        Attack(game, attackers);
        Settle(game);
    }

    static CardDefinition Of(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    /// <summary>Chooses the option given where it's offered.</summary>
    sealed class Named_(string option) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(option) is >= 0 and var at ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    /// <summary>Casts <paramref name="card"/> from the hand with <paramref name="mana"/> red mana.</summary>
    static ObjectId Buy(Game game, CardDefinition card, int mana)
    {
        Mana(game, (Color.Red, mana));
        var id = Put(game, card, P0, Zone.Hand);
        Cast(game, id, P0);
        return id;
    }

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
    }

    /// <summary>Says yes, picks the highest number and every target there is.</summary>
    sealed class Most : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseTargets targets => new DecisionResponse(Targets: targets.Candidates.Take(targets.Max).ToImmutableList()),
                _ => _else.Decide(state, decision),
            };
    }

    /// <summary>Takes away <paramref name="player"/>'s lands, so only the mana given pays.</summary>
    static void Landless(Game game, PlayerId player)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == player).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        game.Emit(new PoolEmptied(player));
    }

    /// <summary>P1's untap step, taken as the game takes it.</summary>
    static void Untaps(Game game)
    {
        Next(game, P1);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
    }

    /// <summary>The ways P0 may cast <paramref name="card"/> now.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Chooses <paramref name="number"/> whenever a number is asked for.</summary>
    sealed class Says(int number) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseNumber ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    /// <summary>Targets <paramref name="player"/> whenever they can be.</summary>
    sealed class Aims(PlayerId player) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(player)) ? DecisionResponse.Of([TargetRef.Of(player)]) : _else.Decide(state, decision);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    [Theory]
    [InlineData("Forbidding Spirit", 2)]
    [InlineData("War Tax", 1)]
    public void A_tax_for_a_time_is_paid_as_attackers_are_declared(string name, int each)
    {
        var game = Start();
        Landless(game, P1);
        if (name == "War Tax")
        {
            var tax = Mark(game, name, P0);
            Mana(game, (Color.Blue, 2));
            Activate(game, tax);
        }
        else
            Enter(game, name);
        var taxed = Taxes(game);
        Assert.Equal((1, $"{{{each}}}"), (taxed.Count, string.Concat(((MTGRulesIR.Model.PayMana)taxed[0].Payment.Cost).Symbols)));
        Next(game, P1);
        Next(game, P0);
        Assert.Empty(Taxes(game));
    }

    static List<MTGRulesIR.Model.UnlessPaid> Taxes(Game game) =>
        ((System.Collections.IEnumerable)typeof(Game).GetMethod("CombatTaxes", Hidden).Invoke(game, ["Attack"])).Cast<System.Runtime.CompilerServices.ITuple>().Select(x => (MTGRulesIR.Model.UnlessPaid)x[0]).ToList();

    [Fact]
    public void Sivitri_asks_life_for_each_attacker()
    {
        var game = Start();
        Turn(game, Mark(game, "Sivitri, Dragon Master", P0), "1");
        var tax = Assert.Single(Taxes(game));
        Assert.IsType<MTGRulesIR.Model.PayLife>(tax.Payment.Cost);
        Next(game, P1);
        Assert.Single(Taxes(game));
        Next(game, P0);
        Assert.Empty(Taxes(game));
    }

    [Fact]
    public void Grell_philosopher_shares_their_artifacts_abilities()
    {
        var game = Start();
        var rock = Mark(game, "Sol Ring", P1);
        var grell = Enter(game, "Grell Philosopher");
        Assert.True(Is(game, grell, "Horror"));
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(grell)), x => x is MTGRulesIR.Model.ActivatedAbility);
        Next(game, P1);
        Assert.DoesNotContain(Characteristics.AbilitiesOf(game.State, game.State.Object(grell)), x => x is MTGRulesIR.Model.ActivatedAbility);
    }

    [Fact]
    public void Mairsil_uses_each_caged_ability_once_a_turn()
    {
        var game = Start(new Eager());
        Landless(game, P0);
        var caged = Put(game, Cards.Named("Prodigal Pyromancer"), P0, Zone.Hand);
        var mairsil = Enter(game, "Mairsil, the Pretender");
        Assert.Equal((Zone.Exile, 1), (In(game, caged), Counters(game, caged, "cage")));
        Next(game, P1);
        Next(game, P0);
        var life = Life(game, P1);
        Activate(game, mairsil);
        game.Emit(new Untapped(mairsil));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == mairsil);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Swindlers_scheme_swaps_a_spell_for_the_top_card(bool shares)
    {
        var game = Start();
        Mark(game, "Swindler's Scheme", P0);
        var top = Top(game, shares ? Bear : Cards.Basic("Plains"), P0);
        Next(game, P1);
        Begin(game, Step.Main1, P1);
        var spell = Put(game, Cards.Vanilla("Theirs", "{2}", 3, 3), P1, Zone.Hand);
        Mana(game, P1, 2);
        Cast(game, spell, P1);
        Assert.Equal((shares ? Zone.Graveyard : Zone.Battlefield, shares ? Zone.Battlefield : Zone.Library), (In(game, spell), In(game, top)));
        if (shares)
            Assert.Equal(P1, game.State.Object(top).Controller);
    }

    static void Mana(Game game, PlayerId who, int amount) => game.Emit(new ManaAdded(who, Color.Red, amount, null));

    [Fact]
    public void Tetzin_mills_for_double_faced_artifacts_and_is_crafted_with_six()
    {
        var game = Start();
        EmptyHand(game, P0);
        var tetzin = Mark(game, "Tetzin, Gnome Champion // The Golden-Gear Colossus", P0);
        Settle(game);
        var library = game.State.Player(P0).Library.Count;
        Enter(game, "Sol Ring");
        Assert.Equal(library, game.State.Player(P0).Library.Count);
        Enter(game, "Ore-Rich Stalactite // Cosmium Catalyst");
        Assert.Equal(library - 3, game.State.Player(P0).Library.Count);
        for (var i = 0; i < 4; i++)
            Mark(game, "Sol Ring", P0);
        Mana(game, (Color.Red, 4));
        Activate(game, tetzin);
        Assert.True(game.State.Object(tetzin).Transformed);
        Assert.Equal(2, On(game, P0, x => x.Card.IsToken));
    }

    [Fact]
    public void Ore_rich_stalactite_casts_what_it_was_crafted_with()
    {
        var game = Start(new Eager(face: true));
        Landless(game, P0);
        var rock = Mark(game, "Ore-Rich Stalactite // Cosmium Catalyst", P0);
        var bolts = Enumerable.Range(0, 3).Select(_ => Put(game, Bolt, P0, Zone.Graveyard)).ToList();
        Mark(game, "Lightning Bolt", P0);
        Mana(game, (Color.Red, 5));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == rock && x.Index != 0);
        bolts.Add(Put(game, Bolt, P0, Zone.Graveyard));
        Activate(game, rock);
        Assert.True(game.State.Object(rock).Transformed);
        Assert.All(bolts, x => Assert.Equal(Zone.Exile, In(game, x)));
        var life = Life(game, P1);
        Mana(game, (Color.Red, 2));
        game.Emit(new Untapped(rock));
        Activate(game, rock);
        Assert.Equal((life - 3, 1), (Life(game, P1), bolts.Count(x => In(game, x) == Zone.Graveyard)));
    }

    [Fact]
    public void Gandalf_suspends_what_he_casts_on_their_turn()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Gandalf of the Secret Fire", P0);
        var mine = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Next(game, P1);
        var life = Life(game, P1);
        var theirs = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, theirs);
        Assert.Equal((life - 3, Zone.Exile, 3, true), (Life(game, P1), In(game, theirs), Counters(game, theirs, "time"), Game.IsSuspended(game.State, game.State.Object(theirs))));
    }

    [Fact]
    public void Laezel_adds_one_more_counter()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Mark(game, "Lae'zel, Vlaakith's Champion", P0);
        Spell(game, "Battlegrowth", (Color.Green, 1));
        Assert.Equal(2, Counters(game, bear, "+1/+1"));
    }

    [Fact]
    public void The_unluckiest_planeswalker_passes_curses_on()
    {
        var game = Start();
        EmptyHand(game, P0);
        Put(game, Bear, P0, Zone.Hand);
        var curse = Put(game, Cards.Named("Curse of the Pierced Heart"), P0, Zone.Hand);
        game.MoveToZone(curse, Zone.Battlefield, P0, attachToPlayer: P0);
        Put(game, Bear, P0, Zone.Hand);
        Turn(game, Mark(game, "The Unluckiest Planeswalker", P0), "3");
        Assert.Equal((2, P1), (Hand(game), game.State.Object(curse).AttachedToPlayer));
    }

    [Fact]
    public void Ian_malcolm_lends_each_player_the_others_cards()
    {
        var game = Start();
        Landless(game, P0);
        var ian = Mark(game, "Ian Malcolm, Chaotician", P0);
        var (own, theirs) = (Link(game, ian, Bear, P0), Link(game, ian, Bear, P1));
        var second = Link(game, ian, Bear, P1);
        Mana(game, (Color.Red, 4));
        Assert.Equal((false, true, true), (CanCast(game, own), CanCast(game, theirs), CanCast(game, second)));
        Cast(game, theirs);
        Assert.Equal((Zone.Battlefield, P0, false), (In(game, theirs), game.State.Object(theirs).Controller, CanCast(game, second)));
    }

    static ObjectId Link(Game game, ObjectId source, CardDefinition card, PlayerId owner)
    {
        var id = Put(game, card, owner, Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, id, game.State.Object(id).ZoneChangeCount)));
        return id;
    }

    [Fact]
    public void Share_the_spoils_replaces_what_is_played()
    {
        var game = Start();
        Landless(game, P0);
        var (mine, theirs) = (Top(game, Bear, P0), Top(game, Bear, P1));
        var spoils = Enter(game, "Share the Spoils");
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, mine), In(game, theirs)));
        var next = Top(game, Bear, P0);
        Mana(game, (Color.Red, 4));
        Assert.True(CanCast(game, mine));
        Cast(game, theirs);
        Assert.Equal((Zone.Battlefield, Zone.Exile, false), (In(game, theirs), In(game, next), CanCast(game, mine)));
    }

    [Fact]
    public void Alaundo_counts_his_cards_down()
    {
        var game = Start(new Fed("Test Bear"));
        EmptyHand(game, P0);
        var alaundo = Mark(game, "Alaundo the Seer", P0);
        var waiting = Put(game, Bear, P0, Zone.Exile);
        game.Emit(new CountersChanged(waiting, "time", 2));
        var bear = Put(game, Bear, P0, Zone.Hand);
        Activate(game, alaundo);
        var cost = game.State.Object(bear).ManaValue;
        Assert.Equal((Zone.Exile, cost, 1), (In(game, bear), Counters(game, bear, "time"), Counters(game, waiting, "time")));
        for (var i = 0; i < cost; i++)
            game.Emit(new CountersChanged(bear, "time", -1));
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, bear), Has(game, bear, "Haste")));
    }

    [Fact]
    public void The_face_of_boe_pays_the_suspend_cost()
    {
        var game = Start();
        Landless(game, P0);
        EmptyHand(game, P0);
        var boe = Mark(game, "The Face of Boe", P0);
        var vision = Put(game, Cards.Named("Ancestral Vision"), P0, Zone.Hand);
        Activate(game, boe);
        Assert.Equal(Zone.Hand, In(game, vision));
        game.Emit(new Untapped(boe));
        Mana(game, (Color.Blue, 1));
        Activate(game, boe);
        Assert.Equal((Zone.Graveyard, 3), (In(game, vision), Math.Max(Hand(game), game.State.Player(P1).Hand.Count)));
    }

    [Fact]
    public void Cirdan_counts_votes_for_each_player()
    {
        var game = Start(new Eager(option: 0), new Eager(option: 0));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var bear = Put(game, Bear, P1, Zone.Hand);
        Enter(game, "Círdan the Shipwright");
        Assert.Equal((2, 0, Zone.Battlefield, P1), (Hand(game), game.State.Player(P1).Hand.Count, In(game, bear), game.State.Object(bear).Controller));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_master_keeps_his_tokens_from_his_own_triggers(bool here)
    {
        var game = Start();
        if (here)
            Mark(game, "The Master, Multiplied", P0);
        var token = Put(game, Bear with { IsToken = true }, P0);
        Enter(game, "Fleshbag Marauder");
        Assert.Equal(here || On(game, P0, x => x.Card.Name == "Fleshbag Marauder") == 0, game.State.Battlefield.Any(x => x.Id == token));
    }

    [Fact]
    public void Aminatou_gives_enchantments_miracle()
    {
        var game = Start();
        Mark(game, "Aminatou, Veil Piercer", P0);
        var held = Put(game, Cards.Named("Glorious Anthem"), P0, Zone.Hand);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Assert.Equal((true, false), (Has(game, held, "Miracle"), Has(game, bear, "Miracle")));
    }
}
