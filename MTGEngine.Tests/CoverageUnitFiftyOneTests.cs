using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 51: cards revealed for everyone to use, spells paid for in energy, and a library with one more card on top.</summary>
public sealed class CoverageUnitFiftyOneTests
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

    [Fact]
    public void Zevlor_and_the_magmarch_find_no_other_opponent()
    {
        var game = Start(new Eager(face: true));
        var zevlor = Mark(game, "Zevlor, Elturel Exile", P0);
        Mark(game, "Exterminator Magmarch", P0);
        Use(game, zevlor, (Color.Red, 2));
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(1, 12)]
    public void Prisoners_dilemma_is_the_opponents_choice(int option, int life)
    {
        var game = Start(new Eager(option: 1 - option), new Eager(option: option));
        Spell(game, "Prisoner's Dilemma", (Color.Red, 5));
        Assert.Equal((life, 20), (Life(game, P1), Life(game, P0)));
    }

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    public void Haunting_imitation_makes_spirits_of_what_was_shown(bool mine, bool theirs, int tokens)
    {
        var game = Start();
        Top(game, mine ? Creature("Mine", 5, 5) : Bolt, P0);
        Top(game, theirs ? Creature("Theirs", 4, 4) : Bolt, P1);
        var spell = Put(game, Named("Haunting Imitation"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 3));
        Cast(game, spell);
        var made = Tokens(game, 0);
        Assert.Equal((tokens, tokens == 0 ? Zone.Hand : Zone.Graveyard), (made.Count, In(game, spell)));
        Assert.All(made, x => Assert.True(Power(game, x.Id) == 1 && Is(game, x.Id, "Spirit") && Is(game, x.Id, "Bear") && Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lady_of_otaria_calls_dwarves_when_a_land_is_lost(bool lost)
    {
        var game = Start();
        Mark(game, "The Lady of Otaria", P0);
        var dwarves = Enumerable.Range(0, 2).Select(_ => Top(game, Cards.Vanilla("Dwarf", "{R}", 1, 1, "Dwarf"), P0)).ToList();
        var bear = Top(game, Bear, P0);
        var land = Put(game, Cards.Basic("Mountain"), P0);
        game.MoveToZone(lost ? land : Put(game, Bear, P0), Zone.Graveyard);
        Begin(game, Step.End);
        Assert.All(dwarves, x => Assert.Equal(lost ? Zone.Hand : Zone.Library, In(game, x)));
        Assert.Equal((Zone.Library, !lost), (In(game, bear), game.P0().Library[0] == bear));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Negative_zone_portal_may_burst(int held)
    {
        var (kept, burst) = (0, 0);
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Seeded(seed);
            var portal = Mark(game, "Negative Zone Portal", P0);
            var cards = Enumerable.Range(0, held).Select(_ => Put(game, Bear, P1, Zone.Graveyard)).ToList();
            for (var i = 0; i < held; i++)
            {
                Use(game, portal, (Color.Red, 2));
                game.Emit(new Untapped(portal));
            }
            Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
            Upkeep(game, P0, 3);
            Settle(game);
            var back = cards.Count(x => In(game, x) == Zone.Hand);
            Assert.Equal(In(game, portal) == Zone.Graveyard ? 1 : 0, back);
            (kept, burst) = (kept + 1 - back, burst + back);
        }
        Assert.True(held == 3 ? burst == 0 : kept > 0 && burst > 0);
    }

    [Fact]
    public void Wild_magic_surge_swaps_for_one_of_its_kind()
    {
        var game = Start();
        var angel = Mark(game, "Serra Angel", P1);
        var bear = Top(game, Bear, P1);
        var (bolt, stone) = (Top(game, Bolt, P1), Top(game, Named("Mind Stone"), P1));
        Spell(game, "Wild Magic Surge", (Color.Red, 6));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, P1), (In(game, angel), In(game, bear), game.State.Object(bear).Controller));
        Assert.True(new[] { bolt, stone }.All(x => game.P1().Library.TakeLast(2).Contains(x)));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Eisenhorn_summons_for_a_spell_drawn_first(bool yes, bool spell, int demons)
    {
        var game = Start(new Eager(yes));
        Mark(game, "Inquisitor Eisenhorn", P0);
        Top(game, Bolt, P0);
        Top(game, spell ? Bolt : Bear, P0);
        game.Draw(P0, 1);
        Settle(game);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal(demons, Tokens(game, 0).Count(x => x.Card.Name == "Cherubael" && Power(game, x.Id) == 4));
    }

    [Theory]
    [InlineData(true, true, 0)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 2)]
    public void Amped_raptor_pays_in_energy(bool cast, bool cheap, int energy)
    {
        var game = Start();
        var card = Top(game, Cards.Vanilla("Find", cheap ? "{1}{G}" : "{2}{G}", 2, 2, "Bear"), P0);
        var land = Top(game, Cards.Basic("Island"), P0);
        if (cast)
            Spell(game, "Amped Raptor", (Color.Red, 2));
        else
            Enter(game, "Amped Raptor");
        Settle(game);
        Assert.Equal((energy, cast ? Zone.Exile : Zone.Library, !cast ? Zone.Library : cheap ? Zone.Battlefield : Zone.Exile), (game.P0().CountersOf("energy"), In(game, land), In(game, card)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mindrender_casts_then_and_there_or_not_at_all(bool yes)
    {
        var game = Start(new Eager(yes));
        var card = Top(game, Cards.Vanilla("Find", "{2}{G}", 2, 2, "Bear"), P1);
        Hit(game, Mark(game, "Bismuth Mindrender", P0), P1, 1);
        Settle(game);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Exile, yes ? 17 : 20), (In(game, card), Life(game, P0)));
        Assert.Empty(Casts(game, card));
    }

    [Fact]
    public void Necropolis_raises_spawn_of_any_size()
    {
        var game = Start();
        var necropolis = Mark(game, "Necropolis of Azar", P0);
        game.Emit(new CountersChanged(necropolis, "husk", 12));
        for (var i = 0; i < 12; i++)
            Use(game, necropolis, (Color.Black, 5));
        var made = Tokens(game, 0);
        Assert.Equal((12, 0), (made.Count, Counters(game, necropolis, "husk")));
        Assert.All(made, x => Assert.True(Power(game, x.Id) is >= 1 and <= 3 && Traits(game, x.Id).Toughness is >= 1 and <= 3 && Has(game, x.Id, "Swampwalk")));
        Assert.True(made.Select(x => Power(game, x.Id)).Distinct().Count() > 1);
        Assert.Contains(made, x => Power(game, x.Id) != Traits(game, x.Id).Toughness);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(0, false)]
    public void Thijarian_witness_mourns_the_one_alone(int attackers, bool mourned)
    {
        var game = Start();
        Mark(game, "Thijarian Witness", P0);
        var bears = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, P0)).ToArray();
        if (attackers > 0)
            Attack(game, bears.Take(attackers).ToArray());
        game.Destroy(bears[0]);
        Settle(game);
        Assert.Equal((mourned ? Zone.Exile : Zone.Graveyard, mourned ? 1 : 0), (In(game, bears[0]), Tokens(game, 0).Count));
    }

    [Fact]
    public void Thijarian_witness_knows_two_who_fall_together_were_not_alone()
    {
        var game = Start();
        Mark(game, "Thijarian Witness", P0);
        var bears = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, P0)).ToArray();
        Attack(game, bears);
        Spell(game, "Wrath of God", (Color.White, 4));
        Assert.All(bears, x => Assert.Equal(Zone.Graveyard, In(game, x)));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 19)]
    public void Garna_draws_for_one_that_was_attacking(bool attacking, int life)
    {
        var game = Start();
        Mark(game, "Garna, Bloodfist of Keld", P0);
        var bear = Put(game, Bear, P0);
        if (attacking)
            Attack(game, bear);
        var hand = game.P0().Hand.Count;
        game.Destroy(bear);
        Settle(game);
        Assert.Equal((life, attacking ? 1 : 0), (Life(game, P1), game.P0().Hand.Count - hand));
    }

    [Fact]
    public void Berserkers_frenzy_is_too_late_once_blocks_are_made()
    {
        var game = Start();
        var frenzy = Put(game, Named("Berserker's Frenzy"), P0, Zone.Hand);
        Mana(game, (Color.Red, 3));
        Assert.NotEmpty(Casts(game, frenzy));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Mana(game, (Color.Red, 3));
        Assert.NotEmpty(Casts(game, frenzy));
        foreach (var late in new[] { Step.DeclareBlockers, Step.Main2 })
        {
            game.Emit(new StepBegan(late, P0));
            Mana(game, (Color.Red, 3));
            Assert.Empty(Casts(game, frenzy));
        }
    }

    [Fact]
    public void Berserkers_frenzy_keeps_the_higher_roll()
    {
        var chooses = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            var game = Seeded(seed);
            Spell(game, "Berserker's Frenzy", (Color.Red, 3));
            chooses += game.Log.OfType<BlockChooserSet>().Count();
        }
        // One in two rolls keep a 15 or more of two dice; three in ten would of one.
        Assert.InRange(chooses, 14, 30);
    }

    [Fact]
    public void Glimpse_of_tomorrow_lays_out_as_many_again()
    {
        var game = Start();
        foreach (var x in game.P0().Library.ToList())
            game.Emit(new ZoneMoved(x, Zone.Library, Zone.Exile, P0));
        var mine = Enumerable.Range(0, 4).Select(_ => Put(game, Bear, P0)).ToList();
        var theirs = Put(game, Bear, P1);
        var pacifism = Put(game, Named("Pacifism"), P0, Zone.Library);
        var bolt = Put(game, Bolt, P0, Zone.Library);
        Spell(game, "Glimpse of Tomorrow", (Color.Red, 4));
        var bears = mine.Count(x => In(game, x) == Zone.Battlefield);
        var aura = In(game, pacifism) == Zone.Battlefield;
        Assert.InRange(bears, 2, 4);
        Assert.Equal((Zone.Library, Zone.Battlefield), (In(game, bolt), In(game, theirs)));
        Assert.True(!aura || game.State.Object(pacifism).AttachedTo is not null);
        Assert.Equal(6 - bears - (aura ? 1 : 0), game.P0().Library.Count);
    }

    [Fact]
    public void Saint_katherine_hides_near_the_top()
    {
        var places = new HashSet<int>();
        for (var seed = 0; seed < 8; seed++)
        {
            var game = Seeded(seed);
            var before = game.P0().Library.Take(6).ToHashSet();
            var saint = Mark(game, "Triumph of Saint Katherine", P0);
            game.Destroy(saint);
            Settle(game);
            var top = game.P0().Library.Take(7).ToList();
            Assert.Contains(saint, top);
            Assert.True(before.All(top.Contains));
            places.Add(top.IndexOf(saint));
        }
        Assert.True(places.Count > 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Canoptek_wraith_finds_two_like_the_chosen_land(bool pays)
    {
        var game = Start(new Eager(pays));
        foreach (var x in game.P0().Library.ToList())
            game.Emit(new ZoneMoved(x, Zone.Library, Zone.Exile, P0));
        Put(game, Cards.Basic("Island"), P0);
        var islands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Island"), P0, Zone.Library)).ToList();
        var swamp = Put(game, Cards.Basic("Swamp"), P0, Zone.Library);
        var wraith = Mark(game, "Canoptek Wraith", P0);
        Mana(game, (Color.Red, 3));
        Hit(game, wraith, P1, 2);
        Settle(game);
        Assert.Equal((pays ? 2 : 0, Zone.Library, pays ? Zone.Graveyard : Zone.Battlefield), (islands.Count(x => In(game, x) == Zone.Battlefield && game.State.Object(x).Tapped), In(game, swamp), In(game, wraith)));
    }

    [Fact]
    public void Soulfire_eruption_burns_each_for_its_own_card()
    {
        var game = Start(new Eager(face: true));
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        var cards = new[] { Top(game, Cards.Vanilla("Two", "{1}{G}", 2, 2, "Bear"), P0), Top(game, Cards.Vanilla("Five", "{4}{G}", 5, 5, "Bear"), P0) };
        Spell(game, "Soulfire Eruption", (Color.Red, 9));
        var dealt = game.Log.OfType<DamageDealt>().Select(x => x.Amount).ToList();
        Assert.Equal(5, dealt[0]);
        Assert.Equal(2, dealt[1]);
        Assert.Equal(dealt.Count, game.Log.OfType<DamageDealt>().Select(x => x.Target).Distinct().Count());
        Assert.Contains(TargetRef.Of(P1), game.Log.OfType<DamageDealt>().Select(x => x.Target));
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
        Mana(game, (Color.Green, 5));
        Assert.All(cards, x => Assert.NotEmpty(Casts(game, x)));
        game.Emit(new TemporaryEffectsExpired(1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Green, 5));
        Assert.All(cards, x => Assert.NotEmpty(Casts(game, x)));
    }
}
