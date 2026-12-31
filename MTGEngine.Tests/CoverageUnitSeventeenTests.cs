using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 17: longer triggers and activated abilities.</summary>
public sealed class CoverageUnitSeventeenTests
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

    [Fact]
    public void Keen_duelist_trades_the_two_cards()
    {
        var game = Start(new Eager(face: true));
        var duelist = Put(game, Cards.Named("Keen Duelist"), P0);
        var mine = OnLibrary(game, "Hill Giant", P0);
        var theirs = OnLibrary(game, "Grizzly Bears", P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((18, 16), (game.P0().Life, game.P1().Life));
        Assert.Contains(mine, game.P0().Hand);
        Assert.Contains(theirs, game.P1().Hand);
    }

    [Theory]
    [InlineData("Serra Angel", "Flying Vigilance")]
    [InlineData("Boros Swiftblade", "DoubleStrike")]
    [InlineData("Youthful Knight", "FirstStrike")]
    [InlineData("Grizzly Bears", "")]
    public void Bleeding_effect_shares_the_graveyards_keywords(string buried, string keywords)
    {
        var game = Start();
        Put(game, Cards.Named("Bleeding Effect"), P0);
        var bear = Put(game, Bear, P0);
        Put(game, Cards.Named(buried), P0, Zone.Graveyard);
        Begin(game, Step.BeginCombat);
        Assert.Equal(keywords, string.Join(" ", new[] { "Flying", "FirstStrike", "DoubleStrike", "Lifelink", "Trample", "Vigilance" }.Where(k => Has(game, bear, k))));
    }

    [Fact]
    public void Gogo_copies_keeping_its_name()
    {
        var game = Start();
        var gogo = Put(game, Cards.Named("Gogo, Mysterious Mime"), P0);
        var giant = Put(game, Creature("Giant", 5, 5), P0);
        Begin(game, Step.BeginCombat);
        var now = Characteristics.Of(game.State, game.State.Object(gogo));
        Assert.Equal((7, 5, 7), (now.Power, now.Toughness, Power(game, giant)));
        Assert.True(Filters.HasName(game.State.Object(gogo), "Gogo, Mysterious Mime"));
        Assert.True(Has(game, gogo, "Haste") && Has(game, giant, "Haste"));
        Assert.True(now.Cant("MustAttack"));
    }

    [Fact]
    public void Loki_makes_the_others_copies()
    {
        var game = Start();
        var loki = Put(game, Cards.Named("Loki, Lord of Misrule"), P0);
        var bear = Put(game, Bear, P0);
        var theirs = Put(game, Creature("Giant", 5, 5), P1);
        Use(game, loki, (Color.Blue, 1));
        var names = game.BattlefieldOf(0).Select(x => Characteristics.Of(game.State, x).Power).Distinct().ToList();
        Assert.Single(names);
        Assert.Equal(5, Power(game, theirs));
        Assert.Contains(game.BattlefieldOf(0), x => !Characteristics.Of(game.State, x).Supertypes.Contains("Legendary"));
        Assert.Equal(2, game.BattlefieldOf(0).Count());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Sorins_thrall_gets_lifelink_beside_another_white_permanent(bool white, int lifelink)
    {
        var game = Start();
        var sorin = Put(game, Cards.Named("Sorin of House Markov // Sorin, Ravenous Neonate"), P0);
        game.Transform(sorin, toBack: true);
        if (white)
            Put(game, Cards.Named("Glorious Anthem"), P0);
        var lions = Put(game, Cards.Named("Savannah Lions"), P1);
        Turn(game, sorin, "6");
        Assert.Equal((P0, lifelink), (game.State.Object(lions).Controller, game.State.Object(lions).CountersOf("lifelink")));
        Assert.Contains("Vampire", Characteristics.Of(game.State, game.State.Object(lions)).Subtypes);
        Assert.Contains("Cat", Characteristics.Of(game.State, game.State.Object(lions)).Subtypes);
    }

    [Fact]
    public void Bag_of_tricks_finds_the_mana_value_rolled()
    {
        var game = Start();
        var bag = Put(game, Cards.Named("Bag of Tricks"), P0);
        foreach (var name in Enumerable.Range(1, 8))
            Put(game, Cards.Vanilla($"Beast {name}", $"{{{name}}}", 1, 1, "Beast"), P0, Zone.Library);
        Use(game, bag, (Color.Green, 5));
        var rolled = game.LastDieRoll;
        Assert.Equal(rolled, Assert.Single(game.BattlefieldOf(0), x => x.Id != bag).ManaValue);
    }

    [Fact]
    public void Magus_of_the_mind_plays_what_it_exiled()
    {
        var game = Start();
        var magus = Put(game, Cards.Named("Magus of the Mind"), P0);
        Mana(game, (Color.Green, 2));
        Cast(game, Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand));
        foreach (var id in game.P0().Library.ToList())
            game.Emit(new ZoneMoved(id, Zone.Library, Zone.Graveyard, P0));
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Named("Hill Giant"), P0, Zone.Library);
        Use(game, magus, (Color.Blue, 1));
        var exiled = game.P0().Exile.ToList();
        Assert.Equal(2, exiled.Count);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(2, game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Free && exiled.Any(e => e.Equals(x.Card))).Select(x => x.Card).Distinct().Count());
    }

    /// <summary>"The number of spells cast this turn": whoever cast them.</summary>
    [Fact]
    public void Magus_of_the_mind_counts_their_spells_too()
    {
        var game = Start();
        var magus = Put(game, Cards.Named("Magus of the Mind"), P0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Hand);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, theirs, StackKind.Spell, [], [], Spell: theirs)));
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Named("Hill Giant"), P0, Zone.Library);
        var before = game.P0().Exile.Count;
        Use(game, magus, (Color.Blue, 1));
        Assert.Equal(before + 2, game.P0().Exile.Count);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Spectral_arcanist_casts_up_to_the_spirits(int others, bool cast)
    {
        var game = Start(new Eager(face: true));
        for (var n = 0; n < others; n++)
            Put(game, Creature($"Ghost {n}", 1, 1, "Spirit"), P0);
        var bolt = Put(game, Bolt, P1, Zone.Graveyard);
        var arcanist = Put(game, Cards.Named("Spectral Arcanist"), P0, Zone.Hand);
        var spirit = game.State.Object(arcanist).Card.Subtypes.Contains("Spirit") ? 1 : 0;
        game.MoveToZone(arcanist, Zone.Battlefield, P0);
        Settle(game);
        var expected = cast || spirit > 0;
        Assert.Equal(expected ? Zone.Exile : Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(expected ? 17 : 20, game.P1().Life);
    }

    [Theory]
    [InlineData(true, 2, 1, 20)]
    [InlineData(false, 1, 0, 19)]
    public void Wernog_counts_who_investigated(bool they, int mine, int theirs, int life)
    {
        var game = Start(new Eager(), new Eager(yes: they));
        Enter(game, "Wernog, Rider's Chaplain");
        Assert.Equal((mine, theirs, life), (game.BattlefieldOf(0).Count(x => x.IsToken), game.BattlefieldOf(1).Count(x => x.IsToken), game.P1().Life));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Mog_looks_at_what_was_discarded(bool mine, bool theirs)
    {
        var game = Start(new Eager(yes: mine), new Eager(yes: theirs));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Bolt, P1, Zone.Hand);
        var mog = Put(game, Cards.Named("Mog, Moogle Warrior"), P0);
        Begin(game, Step.End);
        Assert.Equal((mine ? 1 : 0, theirs ? 1 : 0), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        Assert.Equal((1, 1), (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal((mine ? 1 : 0, theirs ? 1 : 0), (game.BattlefieldOf(0).Count(x => x.IsToken), game.State.Object(mog).CountersOf("+1/+1")));
    }

    [Fact]
    public void Perrie_counts_kinds_of_counters()
    {
        var game = Start();
        var perrie = Put(game, Cards.Named("Perrie, the Pulverizer"), P0);
        game.Emit(new CountersChanged(perrie, "+1/+1", 2));
        game.Emit(new CountersChanged(perrie, "shield", 1));
        var before = Power(game, perrie);
        Attack(game, perrie);
        Assert.Equal((before + 2, true), (Power(game, perrie), Has(game, perrie, "Trample")));
    }

    [Fact]
    public void Ozai_keeps_the_mana_through_combat()
    {
        var game = Start();
        var ozai = Put(game, Cards.Named("Fire Lord Ozai"), P0);
        Put(game, Creature("Giant", 5, 5), P0);
        Attack(game, ozai);
        Assert.Equal(5, game.P0().Pool.Total);
        Assert.True(Assert.Single(game.P0().KeptManaList).Combat);
    }

    [Theory]
    [InlineData("Grizzly Bears", true)]
    [InlineData("Shivan Dragon", false)]
    public void Ryan_casts_what_his_power_allows(string found, bool cast)
    {
        var game = Start();
        var ryan = Put(game, Cards.Named("Ryan Sinclair"), P0);
        var card = OnLibrary(game, found, P0);
        var land = OnLibrary(game, "Forest", P0);
        Attack(game, ryan);
        Settle(game);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Library, Zone.Library), (game.State.Object(card).Zone, game.State.Object(land).Zone));
        Assert.NotEqual(land, game.P0().Library[0]);
    }

    [Fact]
    public void Faerie_artisans_keeps_only_the_last_copy()
    {
        var game = Start();
        Put(game, Cards.Named("Faerie Artisans"), P0);
        foreach (var name in new[] { "First", "Second" })
        {
            var creature = Put(game, Creature(name, 2, 2), P1, Zone.Hand);
            game.MoveToZone(creature, Zone.Battlefield, P1);
            Settle(game);
        }
        var token = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal("Second", token.Card.Name);
        Assert.Contains("Artifact", Characteristics.Of(game.State, token).Types);
    }

    [Fact]
    public void The_rani_marks_another_creature()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Enter(game, "The Rani");
        var mark = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal(((ObjectId?)bear, 4), (mark.AttachedTo, Power(game, bear)));
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).Cant("MustAttack"));
    }

    [Theory]
    [InlineData("Bolt", true)]
    [InlineData("Grizzly Bears", false)]
    public void Powerbalance_casts_an_equal_card(string top, bool cast)
    {
        var game = Start(new Eager(face: true), new Eager(face: true));
        Put(game, Cards.Named("Powerbalance"), P0);
        var card = Put(game, top == "Bolt" ? Bolt : Cards.Named(top), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(card).Insert(0, card)));
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        Assert.Equal((17, cast ? 17 : 20), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void Polluted_cistern_counts_the_types_milled()
    {
        var game = Start();
        // (Its first door open: a room put onto the battlefield without being cast has both locked, and no abilities, 709.5.)
        game.Emit(new ChoiceRecorded(Put(game, Cards.Named("Polluted Cistern // Dim Oubliette"), P0), Game.DoorsChoice, "Front"));
        OnLibrary(game, "Forest", P0);
        OnLibrary(game, "Grizzly Bears", P0);
        OnLibrary(game, "Hill Giant", P0);
        Interpreter.Execute(new MTGRulesIR.Model.Mill(new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You), new MTGRulesIR.Model.Fixed(3)), new EffectContext(game, P0, null, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void Witch_king_punishes_only_combat_damage()
    {
        var game = Start();
        Put(game, Cards.Named("Witch-king of Angmar"), P0);
        var pinger = Put(game, Creature("Pinger", 1, 1), P1);
        var hitter = Put(game, Creature("Hitter", 5, 5), P1);
        game.DealDamage(pinger, TargetRef.Of(P0), 1, combat: false);
        Settle(game);
        Hit(game, hitter, P0, 5, true);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 1), (game.State.Object(pinger).Zone, game.State.Object(hitter).Zone, game.P0().RingTempted));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Each_player_may_wheel_for_themselves(bool mine, bool theirs)
    {
        var game = Start(new Eager(yes: mine), new Eager(yes: theirs));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        Spell(game, "Raphael's Technique", (Color.Red, 6));
        Assert.Equal((mine ? 7 : 1, theirs ? 7 : 1), (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal(theirs ? 1 : 0, game.P1().Graveyard.Count);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Only_those_who_kept_their_card_lose_life(bool mine, bool theirs)
    {
        var game = Start(new Eager(yes: mine), new Eager(yes: theirs));
        var saga = Put(game, Cards.Named("The Death of Gwen Stacy"), P0);
        Settle(game);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        var life = (game.P0().Life, game.P1().Life);
        game.Emit(new CountersChanged(saga, "lore", 2 - game.State.Object(saga).CountersOf("lore")));
        Settle(game);
        Assert.Equal((mine ? 0 : 1, theirs ? 0 : 1), (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal((life.Item1 - (mine ? 0 : 3), life.Item2 - (theirs ? 0 : 3)), (game.P0().Life, game.P1().Life));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Only_those_who_shuffled_draw_seven(bool mine, bool theirs)
    {
        var game = Start(new Eager(yes: mine), new Eager(yes: theirs));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Spell(game, "Step Between Worlds", (Color.Blue, 5));
        Assert.Equal((mine ? 7 : 0, theirs ? 7 : 0), (game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Theory]
    [InlineData("Grizzly Bears", "Forest", 2)]
    [InlineData("Bonesplitter", "Grizzly Bears", 1)]
    public void Lukka_looks_at_the_discard_and_not_the_draw(string discarded, string drawn, int cards)
    {
        var game = Start();
        EmptyHand(game, P0);
        Put(game, Cards.Named(discarded), P0, Zone.Hand);
        OnLibrary(game, drawn, P0);
        OnLibrary(game, drawn, P0);
        var lukka = Put(game, Cards.Named("Mila, Crafty Companion // Lukka, Wayward Bonder").Back, P0);
        Turn(game, lukka, "1");
        Assert.Equal((cards, 1), (game.P0().Hand.Count, game.P0().Graveyard.Count));
    }
}
