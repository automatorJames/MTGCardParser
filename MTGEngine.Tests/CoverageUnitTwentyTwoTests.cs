using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 22: older hand-written lines that named a field their record does not have, and so said less than the card.</summary>
public sealed class CoverageUnitTwentyTwoTests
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

    static CardDefinition Kind(string name, int power, string type) => Creature(name, power, power, type);

    [Theory]
    [InlineData("Elf", 20)]
    [InlineData("Bear", 19)]
    public void Thornbow_archer_spares_those_with_an_elf(string type, int life)
    {
        var game = Start();
        Put(game, Kind("Theirs", 1, type), P1);
        Attack(game, Put(game, Cards.Named("Thornbow Archer"), P0));
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData("Creature", true, false)]
    [InlineData("Creature", false, true)]
    [InlineData("Planeswalker", true, false)]
    [InlineData("Artifact", true, true)]
    public void Nicol_bolas_asks_for_a_legendary_creature_or_planeswalker(string type, bool legendary, bool loses)
    {
        var game = Start();
        Put(game, Rock("Theirs", 3, type) with { Supertypes = legendary ? ["Legendary"] : [] }, P1);
        foreach (var walker in game.BattlefieldOf(1).Where(x => x.Card.Types.Contains("Planeswalker")).ToList())
            game.Emit(new CountersChanged(walker.Id, "loyalty", 3));
        Turn(game, Put(game, Cards.Named("Nicol Bolas, Dragon-God"), P0), "8");
        Assert.Equal(loses, game.State.Over);
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 16)]
    public void Strongarm_tactics_asks_for_a_creature_card(bool creature, int life)
    {
        var game = Start();
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Put(game, Bear, P0, Zone.Hand);
        Put(game, creature ? Bear : Bolt, P1, Zone.Hand);
        Spell(game, "Strongarm Tactics", (Color.Black, 2));
        Assert.Equal((20, life), (game.P0().Life, game.P1().Life));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Keeper_of_the_dead_counts_creature_cards(int mine, bool legal)
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        for (var n = 0; n < mine; n++)
            Put(game, Bear, P0, Zone.Graveyard);
        for (var n = 0; n < 3; n++)
            Put(game, Bolt, P0, Zone.Graveyard);
        var keeper = Put(game, Cards.Named("Keeper of the Dead"), P0);
        Mana(game, (Color.Black, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(legal, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == keeper));
        if (!legal)
            return;
        Activate(game, keeper);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Gyruda_takes_an_even_creature()
    {
        var game = Start();
        OnLibrary(game, "Hill Giant", P0);
        var bear = OnLibrary(game, "Grizzly Bears", P0);
        Put(game, Rock("Even Rock", 2, "Artifact"), P0, Zone.Library);
        var rock = OnLibrary(game, "Mind Stone", P0);
        Enter(game, "Gyruda, Doom of Depths");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, bear), In(game, rock)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apprentices_folly_copies_what_has_no_token_yet(bool had)
    {
        var game = Start();
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        if (had)
        {
            var twin = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(twin, Cards.Named("Grizzly Bears") with { IsToken = true }, P0, P0, Zone.Battlefield)));
        }
        Enter(game, "The Apprentice's Folly");
        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Single(tokens);
        Assert.Equal(!had, Now(game, tokens[0].Id).Subtypes.Contains("Reflection"));
    }

    [Fact]
    public void Death_or_glory_leaves_other_cards_alone()
    {
        var game = Start();
        var bears = Enumerable.Range(0, 2).Select(n => Put(game, Creature($"Dead {n}", 2, 2), P0, Zone.Graveyard)).ToList();
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        var land = Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard);
        Spell(game, "Death or Glory", (Color.White, 5));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, bolt), In(game, land)));
        Assert.All(bears, x => Assert.Contains(In(game, x), new[] { Zone.Battlefield, Zone.Exile }));
    }

    [Fact]
    public void Boneyard_parley_exiles_creature_cards()
    {
        var game = Start();
        var bears = Enumerable.Range(0, 2).Select(n => Put(game, Creature($"Dead {n}", 2, 2), P1, Zone.Graveyard)).ToList();
        var land = Put(game, Cards.Basic("Forest"), P1, Zone.Graveyard);
        Spell(game, "Boneyard Parley", (Color.Black, 7));
        Assert.Equal(Zone.Graveyard, In(game, land));
        Assert.All(bears.Where(x => In(game, x) == Zone.Battlefield), x => Assert.Equal(P0, game.State.Object(x).Controller));
        Assert.All(bears, x => Assert.Contains(In(game, x), new[] { Zone.Battlefield, Zone.Graveyard }));
    }

    [Theory]
    [InlineData("Villain", 6, true)]
    [InlineData("Bear", 6, false)]
    [InlineData("Villain", 1, false)]
    public void Evils_thrall_lasts_longer_with_a_greater_villain(string type, int value, bool kept)
    {
        var game = Start();
        Put(game, Cards.Vanilla("Mine", $"{{{value}}}", 1, 1, type), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P1);
        Spell(game, "Evil's Thrall", (Color.Red, 3));
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(2, P1));
        Settle(game);
        Assert.Equal(kept ? P0 : P1, game.State.Object(bear).Controller);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 2)]
    public void Klaw_reveals_one_more_for_each_creature_card(int creatures, int others)
    {
        var game = Start(new Eager(face: true));
        for (var n = 0; n < creatures; n++)
            Put(game, Bear, P0, Zone.Graveyard);
        for (var n = 0; n < others; n++)
            Put(game, Bolt, P0, Zone.Graveyard);
        for (var n = 0; n < 5; n++)
            Put(game, Bolt, P1, Zone.Hand);
        var hand = game.P1().Hand.Count;
        Enter(game, "Klaw, Sonic Subjugator");
        Assert.Equal(hand - 1, game.P1().Hand.Count);
        Assert.Equal(1 + creatures, game.Log.OfType<Revealed>().Last().Objects.Count);
    }

    [Fact]
    public void Gideons_sacrifice_takes_it_on_a_creature()
    {
        var game = Start();
        Put(game, Cards.Named("Mind Stone"), P0);
        var shield = Put(game, Cards.Vanilla("Shield", "{1}", 0, 9), P0);
        var hitter = Put(game, Bear, P1);
        Spell(game, "Gideon's Sacrifice", (Color.White, 1));
        Hit(game, hitter, P0, 3);
        Assert.Equal((20, 3), (game.P0().Life, game.State.Object(shield).Damage));
    }

    [Fact]
    public void Dubious_challenge_exiles_creature_cards()
    {
        var game = Start();
        var giant = OnLibrary(game, "Hill Giant", P0);
        var stone = OnLibrary(game, "Mind Stone", P0);
        var bear = OnLibrary(game, "Grizzly Bears", P0);
        Spell(game, "Dubious Challenge", (Color.Green, 4));
        Assert.Equal(Zone.Library, In(game, stone));
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, giant), In(game, bear)));
        Assert.NotEqual(game.State.Object(giant).Controller, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Purphoros_sacrifices_what_it_put_down()
    {
        var game = Start();
        EmptyHand(game, P0);
        var giant = Put(game, Cards.Named("Hill Giant"), P0, Zone.Hand);
        var purphoros = Put(game, Cards.Named("Purphoros, Bronze-Blooded"), P0);
        Mana(game, (Color.Red, 3));
        Activate(game, purphoros);
        Assert.Equal(Zone.Battlefield, In(game, giant));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, giant), In(game, purphoros)));
    }

    [Fact]
    public void Reins_of_power_gives_all_of_them_haste()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(theirs));
        Spell(game, "Reins of Power", (Color.Blue, 4));
        Assert.Equal((P1, P0), (game.State.Object(mine).Controller, game.State.Object(theirs).Controller));
        Assert.All(new[] { mine, theirs }, x => Assert.True(Has(game, x, "Haste") && !game.State.Object(x).Tapped));
    }

    [Fact]
    public void Relive_the_past_makes_all_of_them_creatures()
    {
        var game = Start();
        var cards = new[] { Rock("Relic", 2, "Artifact"), Rock("Charm", 2, "Enchantment"), Cards.Basic("Forest") }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToList();
        Spell(game, "Relive the Past", (Color.Green, 6), (Color.White, 1));
        Assert.All(cards, x => Assert.Equal((Zone.Battlefield, 5, true), (In(game, x), Power(game, x), Now(game, x).Subtypes.Contains("Elemental"))));
    }

    [Fact]
    public void Rohgahh_goes_over_with_his_kobolds()
    {
        var game = Start(new Eager(yes: false));
        var rohgahh = Put(game, Cards.Named("Rohgahh of Kher Keep"), P0);
        var kobold = Put(game, Cards.Vanilla("Kobolds of Kher Keep", "{0}", 0, 1, "Kobold"), P0);
        var bear = Put(game, Bear, P0);
        Begin(game, Step.Upkeep);
        Assert.All(new[] { rohgahh, kobold }, x => Assert.Equal((P1, true), (game.State.Object(x).Controller, game.State.Object(x).Tapped)));
        Assert.Equal((P0, false), (game.State.Object(bear).Controller, game.State.Object(bear).Tapped));
    }

    [Fact]
    public void Remembrance_shuffles_itself_and_the_cards_away()
    {
        var game = Start();
        var cards = Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P1, Zone.Graveyard)).ToList();
        var spell = Put(game, Cards.Named("Serene Remembrance"), P0, Zone.Hand);
        Mana(game, (Color.Green, 1));
        Cast(game, spell);
        Assert.Equal(Zone.Library, In(game, spell));
        Assert.All(cards, x => Assert.Contains(x, game.P1().Library));
    }

    [Fact]
    public void Blitzball_stadium_gives_it_for_the_turn()
    {
        var game = Start();
        var stadium = Put(game, Cards.Named("Blitzball Stadium"), P0);
        var bear = Put(game, Bear, P1);
        Mana(game, (Color.Blue, 3));
        Activate(game, stadium);
        Assert.NotEmpty(Now(game, bear).Abilities);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Empty(Now(game, bear).Abilities);
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.Upkeep, false)]
    public void Illusionary_mask_works_only_as_a_sorcery(Step step, bool legal)
    {
        var game = Start();
        var mask = Put(game, Cards.Named("Illusionary Mask"), P0);
        Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Blue, 3));
        game.Emit(new StepBegan(step, P0));
        Mana(game, (Color.Blue, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(legal, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == mask));
    }

    [Fact]
    public void Gather_specimens_takes_what_would_enter_for_them()
    {
        var game = Start();
        Spell(game, "Gather Specimens", (Color.Blue, 6));
        var bear = Put(game, Bear, P1, Zone.Hand);
        game.MoveToZone(bear, Zone.Battlefield, P1);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Isperia_searches_when_the_named_card_is_there(bool there)
    {
        var game = Start();
        EmptyHand(game, P1);
        var isperia = Put(game, Cards.Named("Isperia the Inscrutable"), P0);
        var angel = OnLibrary(game, "Serra Angel", P0);
        if (there)
            Put(game, Cards.Named("Forest"), P1, Zone.Hand);
        Hit(game, isperia, P1, 3);
        var named = game.State.Object(isperia).Chosen("CardName") ?? game.State.Object(isperia).Chosen("Name");
        Assert.Equal(("Forest", there ? Zone.Hand : Zone.Library), (named, In(game, angel)));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Graveyard)]
    public void Keeper_of_the_dead_leaves_black_creatures(bool black, Zone where)
    {
        var game = Start();
        var target = Put(game, Bear with { Colors = black ? [Color.Black] : [Color.Green] }, P1);
        var other = Put(game, Bear, P1);
        for (var n = 0; n < 2; n++)
            Put(game, Bear, P0, Zone.Graveyard);
        var keeper = Put(game, Cards.Named("Keeper of the Dead"), P0);
        Mana(game, (Color.Black, 1));
        Activate(game, keeper);
        Assert.Equal(where, In(game, black ? other : target));
        Assert.Equal(Zone.Battlefield, In(game, black ? target : other));
    }
}
