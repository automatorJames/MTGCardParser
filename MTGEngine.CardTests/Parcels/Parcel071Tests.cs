using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel071Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Arcane => Trick with { Name = "Rite", Subtypes = ["Arcane"] };

    static CardDefinition Artificial(string name, int power = 2, int toughness = 2) => Creature(name, power, toughness, "Golem", "{2}") with { Types = ["Artifact", "Creature"] };

    static CardDefinition Vehicle(string name, int power, int toughness) => Creature(name, power, toughness, "Vehicle", "{2}") with { Types = ["Artifact"] };

    static CardDefinition Flier(string name, int power = 2, int toughness = 2) => Named("Wind Drake") with { Name = name, Power = power, Toughness = toughness };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Arrives(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>Answers as <see cref="CardPlay.Do"/>, and keeps what was offered each time: "0-1 Bear|Relic".</summary>
    sealed class Watch(Do by) : IDecisionMaker
    {
        public Do By { get; } = by;

        public List<string> Offers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets x)
                Offers.Add($"{x.Min}-{x.Max} {string.Join("|", x.Candidates.Select(c => c.IsPlayer ? "P" + c.Player.Value.Value : state.Object(c.Object.Value).Card.Name).Order(StringComparer.Ordinal))}");
            return By.Decide(state, decision);
        }
    }

    static readonly ConditionalWeakTable<Game, Watch> _watches = [];

    static Game Open(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, Do them = null)
    {
        var watch = new Watch(new Do(wants, no, number, says, yes, few));
        them ??= new Do();
        var game = Start(watch, them);
        _agents.AddOrUpdate(game, [watch.By, them]);
        _watches.Add(game, watch);
        return game;
    }

    /// <summary>What player 0 was last offered to target, or null.</summary>
    static string Offer(Game game) => _watches.TryGetValue(game, out var watch) ? watch.Offers.LastOrDefault() : throw new InvalidOperationException("not opened");

    static List<string> Seen(Game game) => _watches.TryGetValue(game, out var watch) ? watch.Offers : throw new InvalidOperationException("not opened");

    static int Offers(Game game) => _watches.TryGetValue(game, out var watch) ? watch.Offers.Count : throw new InvalidOperationException("not opened");

    static IEnumerable<GameObject> Creatures(Game game) => game.State.Battlefield.Where(x => Now(game, x.Id).Types.Contains("Creature")).OrderBy(x => x.Card.Name, StringComparer.Ordinal);

    /// <summary>Every creature in play with its size: "Foe 2/2, Mine 3/3".</summary>
    static string Sizes(Game game) => string.Join(", ", Creatures(game).Select(x => $"{x.Card.Name} {PT(game, x.Id)}"));

    /// <summary>Every creature in play that has a keyword: "Foe|Mine".</summary>
    static string With(Game game, string keyword) => string.Join("|", Creatures(game).Where(x => Has(game, x.Id, keyword)).Select(x => x.Card.Name));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static void Wear(Game game, ObjectId attachment, ObjectId creature) => game.Emit(new Attached(attachment, creature));

    /// <summary>Blocks as <see cref="CardPlay.Block"/> does; what triggers waits on the stack.</summary>
    static void Waiting(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [.. blocks]));
        game.CheckStateAndTriggers();
    }

    /// <summary>The active player's combat up to its attackers.</summary>
    static void Swing(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "did not attack"));
    }

    /// <summary>The rest of it.</summary>
    static void Finish(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>A player's next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, step, player);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Discards(Game game, CardDefinition card, PlayerId? who = null)
    {
        game.Discard(who ?? P0, Held(game, card, who));
        Settle(game);
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    static CastSpell Way(Game game, ObjectId card, string how, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (how is null ? x.Alternative == -1 : how == "back" ? x.Alternative == Game.BackFaceCast : Game.AlternativeName(x.Alternative) == how));
    }

    /// <summary>Casts a card some way ("with evoke") for exactly what that costs, or with the mana of <paramref name="pool"/> after seeing that less isn't enough.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana, bool settle = true, string pool = null)
    {
        foreach (var less in TooLittle(mana))
            Assert.True(Way(game, card, how, less) is null, $"castable for {less}");
        var cast = Way(game, card, how, pool ?? mana);
        Assert.True(cast is not null, "not castable");
        game.Take(cast, P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId FaceDown(Game game, string name)
    {
        var card = As(game, Held(game, Named(name)), "face down", "{3}");
        Assert.Equal((true, "2/2 Colorless Creature"), (game.State.Object(card).FaceDown, Looks(game, card)));
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    static void FaceUp(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(CanTurnUp(game, id, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, id, mana), "can't be turned up");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal((false, 0), (game.State.Object(id).FaceDown, game.P0().Pool.Total));
        Settle(game);
    }

    /// <summary>Cycles a card from the hand for exactly its cost; a card is drawn for it.</summary>
    static ObjectId Cycle(Game game, string name, string mana, PlayerId? by = null)
    {
        var card = Held(game, Named(name), by);
        var (hand, library) = (Hand(game, by), Library(game, by));
        Pay(game, card, mana, by: by);
        Assert.Equal((Zone.Graveyard, hand, library - 1), (In(game, card), Hand(game, by), Library(game, by)));
        return card;
    }

    /// <summary>The damage their Shock does to what the second player's wants name, with just this mana in their pool: none where ward counters it.</summary>
    static int Shock(Game game, ObjectId id, string mana)
    {
        var (shock, before) = (Held(game, Named("Shock"), P1), Damage(game, id));
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, shock));
        return Damage(game, id) - before;
    }

    static void WardTwo(Game game, ObjectId id) => Assert.Equal((0, 2), (Shock(game, id, "{R}{1}"), Shock(game, id, "{R}{2}")));

    [Fact]
    public void Voice_of_the_Vermin_makes_a_creature_of_yours_a_four_four()
    {
        var game = Open("Mine");
        var it = Play(game, "Voice of the Vermin", "{3}{G}");
        var (mine, foe) = (Mine(game, power: 1, toughness: 1), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(1, Counters(game, it, "shield"));
        Swing(game, it);
        Assert.Equal(("1-1 Mine|Voice of the Vermin", "Foe 2/2, Mine 5/5, Voice of the Vermin 2/2"), (Offer(game), Sizes(game)));
        Hit(game, foe, it, 5);
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, it), Damage(game, it), Counters(game, it, "shield")));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Mine 2/2, Voice of the Vermin 2/2", Sizes(game));
    }

    [Fact]
    public void Graven_Dominator_shrinks_the_others_as_it_enters_and_as_the_haunted_creature_dies()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        Foe(game, power: 3, toughness: 3);
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Graven Dominator", "{4}{W}{W}");
        Mine(game, "Late");
        Assert.Equal(("Foe 1/1, Graven Dominator 4/4, Late 2/2, Mine 2/2", true), (Sizes(game), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal("Foe 3/3, Graven Dominator 4/4, Late 2/2, Mine 3/3", Sizes(game));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "1-1 Foe|Late|Mine", "Foe 3/3, Late 2/2, Mine 3/3"), (In(game, it), Offer(game), Sizes(game)));
        Dies(game, mine);
        Assert.Equal("Foe 1/1, Late 1/1", Sizes(game));
        Next(game, P0);
        Assert.Equal("Foe 3/3, Late 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("{5}{U}", 20, "Foe", "Chrome Host Hulk 5/5, Foe 5/5, Mine 7/7")]
    [InlineData("{5}", 18, "Mine", "Chrome Host Hulk 5/5, Foe 1/1, Mine 5/5")]
    [InlineData("{5}{U}", 20, "", "Chrome Host Hulk 5/5, Foe 1/1, Mine 7/7")]
    public void Gnottvold_Hermit_becomes_Chrome_Host_Hulk_that_makes_another_creature_five_five(string mana, int life, string wants, string sizes)
    {
        var game = Open(wants, few: true);
        var it = Play(game, "Gnottvold Hermit // Chrome Host Hulk", "{3}{G}");
        Mine(game, power: 7, toughness: 7);
        Foe(game, power: 1, toughness: 1);
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, mana));
        Begin(game, Step.Main1);
        Assert.False(Offered(game, it, "{3}{U}"));
        Assert.True(Offered(game, it, mana));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((life, 0, "5/5 Blue Green Creature Phyrexian Troll"), (Life(game), game.P0().Pool.Total, Looks(game, it)));
        Swing(game, it);
        Assert.Equal(("0-1 Foe|Mine", sizes), (Offer(game), string.Join(", ", sizes.Split(", ").Select(x => $"{x[..x.LastIndexOf(' ')]} {PT(game, x.StartsWith("Foe") ? game.Find("Foe").Id : x.StartsWith("Mine") ? game.Find("Mine").Id : it)}"))));
        Next(game, P1);
        Assert.Equal(("1/1", "7/7"), (PT(game, game.Find("Foe").Id), PT(game, game.Find("Mine").Id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shape_Stealer_takes_the_size_of_what_it_fights(bool blocks)
    {
        var game = Start();
        var it = Play(game, "Shape Stealer", "{U}{U}");
        var foe = Foe(game, power: 2, toughness: 4);
        Count(game, it, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        if (blocks) Next(game, P1);
        ObjectId[] attackers = [blocks ? foe : it];
        Swing(game, attackers);
        Assert.Equal("2/2", PT(game, it));
        Combat(game, Step.DeclareBlockers, attackers, blocks ? (it, foe) : (foe, it));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("Foe 4/6, Shape Stealer 4/6", Sizes(game));
        Next(game, blocks ? P0 : P1);
        Assert.Equal("Foe 4/6, Shape Stealer 2/2", Sizes(game));
    }

    [Fact]
    public void Shape_Stealer_blocked_by_two_takes_one_size_after_the_other_even_of_one_that_is_gone()
    {
        var game = Start();
        var it = Enter(game, "Shape Stealer");
        ObjectId[] foes = [Foe(game, "Broad", 3, 5), Foe(game, "Tall", 4, 1)];
        Swing(game, it);
        Waiting(game, [.. foes.Select(x => (x, it))]);
        Assert.Equal(2, game.State.Stack.Count);
        foreach (var foe in foes) game.MoveToZone(foe, Zone.Graveyard);
        ResolveTop(game);
        var first = PT(game, it);
        ResolveTop(game);
        Assert.Equal("3/5,4/1", string.Join(",", new[] { first, PT(game, it) }.Order()));
    }

    [Fact]
    public void Stature_Young_Avenger_is_four_four_for_a_noncreature_spell()
    {
        var game = Start();
        var it = Play(game, "Stature, Young Avenger", "{1}{R}");
        Assert.True(Has(game, it, "Reach"));
        Cast(game, Bear);
        Cast(game, Trick, P1);
        Assert.Equal("2/2", PT(game, it));
        Cast(game, Relic);
        Count(game, it, "+1/+1", 1);
        Assert.Equal("5/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData(0, true, 16, "5/5")]
    [InlineData(0, false, 18, "0/5")]
    [InlineData(1, true, 16, "0/5")]
    public void Risen_Riptide_rises_for_your_kicked_spell(int caster, bool kicked, int life, string size)
    {
        var game = Start(new Do("P1", yes: kicked), new Do("P0"));
        var it = Play(game, "Risen Riptide", "{2}{U}");
        Cast(game, "Burst Lightning", new PlayerId(caster));
        Assert.Equal((life, size), (Life(game, new PlayerId(1 - caster)), PT(game, it)));
        Next(game, P1);
        Assert.Equal("0/5", PT(game, it));
    }

    [Fact]
    public void Wall_of_Tombstones_grows_with_your_dead_and_stays_so_until_your_next_upkeep()
    {
        var game = Start();
        var it = Play(game, "Wall of Tombstones", "{1}{B}");
        ObjectId[] dead = [Buried(game, Creature("One")), Buried(game, Creature("Two"))];
        Buried(game, Relic);
        Buried(game, Creature("Theirs"), P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("0/1", true), (PT(game, it), Has(game, it, "Defender")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("0/3", PT(game, it));
        Buried(game, Creature("Three"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("0/3", PT(game, it));
        foreach (var card in dead) game.MoveToZone(card, Zone.Exile);
        Assert.Equal("0/3", PT(game, it));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("0/2", PT(game, it));
    }

    [Theory]
    [InlineData("Menace", "Mine", "")]
    [InlineData("Lifelink", "", "Mine")]
    public void Rattleback_Apothecary_gives_menace_or_lifelink_for_a_crime(string says, string menace, string lifelink)
    {
        var game = Open("Foe|Mine", says: says);
        Assert.True(Has(game, Play(game, "Rattleback Apothecary", "{2}{B}"), "Deathtouch"));
        Mine(game, toughness: 9);
        Cast(game, "Shock");
        Assert.Equal(("", ""), (With(game, "Menace"), With(game, "Lifelink")));
        Foe(game);
        Cast(game, "Shock");
        Assert.Equal(("1-1 Mine|Rattleback Apothecary", menace, lifelink), (Offer(game), With(game, "Menace"), With(game, "Lifelink")));
        Next(game, P1);
        Assert.Equal(("", ""), (With(game, "Menace"), With(game, "Lifelink")));
    }

    [Fact]
    public void Mouth_of_the_Storm_weakens_their_creatures_until_your_next_turn()
    {
        var game = Start(second: new Do("Mouth of the Storm"));
        Foe(game, power: 4, toughness: 4);
        Mine(game);
        var it = Play(game, "Mouth of the Storm", "{6}{U}");
        Foe(game, "Late", 4, 4);
        Assert.Equal(("Foe 1/4, Late 4/4, Mine 2/2, Mouth of the Storm 6/6", true), (Sizes(game), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal("Foe 1/4, Late 4/4, Mine 2/2, Mouth of the Storm 6/6", Sizes(game));
        WardTwo(game, it);
        Next(game, P0, Step.Untap);
        Assert.Equal("Foe 4/4, Late 4/4, Mine 2/2, Mouth of the Storm 6/6", Sizes(game));
    }

    [Fact]
    public void Erhnam_Djinn_gives_their_creature_forestwalk_until_your_next_upkeep()
    {
        var game = Open("Wall|Mine|Foe");
        var it = Play(game, "Erhnam Djinn", "{3}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, "Wall", type: "Wall");
        Put(game, "Forest");
        Next(game, P1, Step.Upkeep);
        Assert.Equal("", With(game, "Forestwalk"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("1-1 Foe", "Foe"), (Offer(game), With(game, "Forestwalk")));
        Dies(game, it);
        Next(game, P1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, foe)));
        Next(game, P0, Step.Untap);
        Assert.Equal("Foe", With(game, "Forestwalk"));
        Begin(game, Step.Upkeep);
        Assert.Equal("", With(game, "Forestwalk"));
    }

    [Fact]
    public void Ertais_Familiar_stays_through_the_untap_step_before_your_next_upkeep()
    {
        var game = Start();
        var it = Enter(game, "Ertai's Familiar");
        Pay(game, it, "{U}");
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.False(game.State.Object(it).PhasedOut);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(game.State.Object(it).PhasedOut);
    }

    [Fact]
    public void Iroh_Dragon_of_the_West_lets_what_has_a_counter_firebend()
    {
        var game = Open("Small");
        var (marked, small, foe) = (Mine(game, "Marked"), Mine(game, "Small", 1, 1), Foe(game));
        foreach (var id in new[] { marked, foe }) Count(game, id, "charge", 1);
        var it = Play(game, "Iroh, Dragon of the West", "{2}{R}{R}");
        Assert.True(Has(game, it, "Haste"));
        Swing(game, it, marked, small);
        Assert.Equal(("1-1 Marked|Small", 1, 2, 2), (Offer(game), Counters(game, small), game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
        Finish(game, [it, marked, small]);
        Turn(game, P1);
        Swing(game, foe);
        Assert.Equal(0, game.P1().Pool.Total);
        Finish(game, [foe]);
        Turn(game, P0);
        Dies(game, it);
        Swing(game, marked, small);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Goring_Ceratops_has_the_others_strike_twice()
    {
        var game = Start();
        var mine = Mine(game);
        Mine(game, "Home");
        Foe(game);
        var it = Play(game, "Goring Ceratops", "{5}{W}{W}");
        Assert.Equal("Goring Ceratops", With(game, "DoubleStrike"));
        Swing(game, it, mine);
        Mine(game, "Late");
        Assert.Equal("Goring Ceratops|Home|Mine", With(game, "DoubleStrike"));
        Finish(game, [it, mine]);
        Assert.Equal(10, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Goring Ceratops", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Loxodon_Sergeant_gives_your_others_vigilance_for_the_turn()
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        Play(game, "Loxodon Sergeant", "{3}{W}");
        Mine(game, "Late");
        Assert.Equal("Loxodon Sergeant|Mine", With(game, "Vigilance"));
        Swing(game, mine);
        Assert.False(Tapped(game, mine));
        Next(game, P1);
        Assert.Equal("Loxodon Sergeant", With(game, "Vigilance"));
    }

    [Fact]
    public void Cosmic_Spider_Man_shares_all_he_has_with_your_Spiders()
    {
        var game = Start();
        Mine(game, "Spider", type: "Spider");
        Mine(game);
        Foe(game, type: "Spider");
        Play(game, "Cosmic Spider-Man", "{W}{U}{B}{R}{G}");
        string[] all = ["Flying", "FirstStrike", "Trample", "Lifelink", "Haste"];
        void Have(string who) => Assert.All(all, x => Assert.Equal((x, who), (x, With(game, x))));
        Have("Cosmic Spider-Man");
        Combat(game, Step.BeginCombat, []);
        Have("Cosmic Spider-Man|Spider");
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Have("Cosmic Spider-Man");
    }

    [Fact]
    public void Shredder_Unrelenting_gives_another_deathtouch_as_he_enters_and_as_he_attacks()
    {
        var game = Open("Two|Mine");
        Mine(game);
        Foe(game);
        var it = Play(game, "Shredder, Unrelenting", "{4}{B}");
        Assert.Equal(("1-1 Mine", "Mine|Shredder, Unrelenting"), (Offer(game), With(game, "Deathtouch")));
        Mine(game, "Two");
        Swing(game, it);
        Assert.Equal(("1-1 Mine|Two", "Mine|Shredder, Unrelenting|Two"), (Offer(game), With(game, "Deathtouch")));
        Next(game, P1);
        Assert.Equal("Shredder, Unrelenting", With(game, "Deathtouch"));
    }

    [Fact]
    public void Shredder_Unrelenting_sneaks_in_for_an_unblocked_attacker()
    {
        var game = Open("Other|Mine");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        var it = Held(game, Named("Shredder, Unrelenting"));
        Swing(game, mine, other);
        Assert.Null(Way(game, it, "with sneak", "{3}{B}"));
        Combat(game, Step.DeclareBlockers, [mine, other], (foe, other));
        As(game, it, "with sneak", "{3}{B}");
        Assert.Equal(("Hand,Battlefield,Battlefield", true, "Other|Shredder, Unrelenting"), (Zones(game, mine, other, it), Tapped(game, it), With(game, "Deathtouch")));
        Combat(game, Step.CombatDamage, [mine, other], (foe, other));
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("", Zone.Battlefield)]
    [InlineData("had a counter", Zone.Graveyard)]
    [InlineData("next turn", Zone.Graveyard)]
    public void Rhys_the_Evermore_lets_another_creature_persist(string but, Zone zone)
    {
        var game = Open("Mine");
        var mine = Mine(game, power: 3, toughness: 3);
        Foe(game);
        Next(game, P1);
        Play(game, "Rhys, the Evermore", "{1}{W}");
        Assert.Equal("1-1 Mine", Offer(game));
        if (but == "had a counter") Count(game, mine, "-1/-1", 1);
        if (but == "next turn") Next(game, P0);
        Dies(game, mine);
        Assert.Equal(zone, In(game, mine));
        if (zone != Zone.Battlefield) return;
        Assert.Equal("2/2", PT(game, mine));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(1, 2)]
    [InlineData(0, 3)]
    public void Rhys_the_Evermore_takes_any_number_of_counters_off_your_creature(int number, int left)
    {
        var game = Open("Mine", number: number);
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 3);
        Count(game, foe, "+1/+1", 3);
        var it = Enter(game, "Rhys, the Evermore");
        OnlyAsASorcery(game, it, "{W}{T}");
        Pay(game, it, "{W}{T}");
        Assert.Equal(("1-1 Mine|Rhys, the Evermore", left, 3), (Offer(game), Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void Sanguine_Savior_turned_face_up_gives_another_lifelink()
    {
        var game = Open("Mine", them: new Do("Sanguine Savior"));
        Mine(game);
        Foe(game);
        var it = FaceDown(game, "Sanguine Savior");
        Assert.Equal(0, Shock(game, it, "{R}{1}"));
        FaceUp(game, it, "{W}{B}");
        Assert.Equal(("1-1 Mine", "Mine|Sanguine Savior", "Sanguine Savior"), (Offer(game), With(game, "Lifelink"), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("Sanguine Savior", With(game, "Lifelink"));
        Next(game, P0);
        Play(game, "Sanguine Savior", "{1}{W}{B}");
        Assert.Equal((1, "Sanguine Savior|Sanguine Savior"), (Offers(game), With(game, "Lifelink")));
    }

    [Fact]
    public void Ankle_Shanker_gives_all_of_yours_first_strike_and_deathtouch()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = Play(game, "Ankle Shanker", "{2}{R}{W}{B}");
        Assert.True(Has(game, it, "Haste"));
        Swing(game, it);
        Mine(game, "Late");
        Assert.Equal(("Ankle Shanker|Mine", "Ankle Shanker|Mine"), (With(game, "FirstStrike"), With(game, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(("", ""), (With(game, "FirstStrike"), With(game, "Deathtouch")));
    }

    [Theory]
    [InlineData(true, "Drover Grizzly|Mine|Weak")]
    [InlineData(false, "")]
    public void Drover_Grizzly_saddled_gives_trample(bool saddled, string trample)
    {
        var game = Open("Mine");
        var it = Play(game, "Drover Grizzly", "{2}{G}");
        Mine(game, "Weak", 0, 2);
        Foe(game);
        Assert.False(Offered(game, it, "", "saddle"));
        var mine = Mine(game, power: 1);
        OnlyAsASorcery(game, it, "", "saddle");
        if (saddled)
        {
            Use(game, it, "saddle");
            Assert.True(Tapped(game, mine));
        }
        Swing(game, it);
        Assert.Equal(trample, With(game, "Trample"));
        Next(game, P1);
        Assert.Equal("", With(game, "Trample"));
    }

    [Fact]
    public void Basri_Tomorrows_Champion_exerted_makes_a_Cat()
    {
        var game = Start();
        var it = Play(game, "Basri, Tomorrow's Champion", "{W}");
        Pay(game, it, "{W}{T}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 White Creature Cat", true), (Looks(game, token), Has(game, token, "Lifelink")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Basri_Tomorrows_Champion_cycled_guards_your_Cats()
    {
        var game = Start();
        Mine(game, "Cat", type: "Cat");
        Mine(game);
        Foe(game, type: "Cat");
        Cycle(game, "Basri, Tomorrow's Champion", "{2}{W}");
        Mine(game, "Late", type: "Cat");
        Assert.Equal(("Cat", "Cat"), (With(game, "Hexproof"), With(game, "Indestructible")));
        Next(game, P1);
        Assert.Equal(("", ""), (With(game, "Hexproof"), With(game, "Indestructible")));
    }

    [Fact]
    public void Sage_of_the_Inward_Eye_gives_all_of_yours_lifelink_for_a_noncreature_spell()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = Play(game, "Sage of the Inward Eye", "{2}{U}{R}{W}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Creature("New"));
        Cast(game, Trick, P1);
        Assert.Equal("", With(game, "Lifelink"));
        Cast(game, Trick);
        Mine(game, "Late");
        Assert.Equal("Mine|New|Sage of the Inward Eye", With(game, "Lifelink"));
        Next(game, P1);
        Assert.Equal("", With(game, "Lifelink"));
    }

    [Fact]
    public void Bruse_Tarl_Boorish_Herder_gives_double_strike_and_lifelink_as_he_enters_and_attacks()
    {
        var game = Open("Two|Mine");
        Mine(game);
        Foe(game);
        var it = Play(game, "Bruse Tarl, Boorish Herder", "{2}{R}{W}");
        Assert.Equal(("1-1 Bruse Tarl, Boorish Herder|Mine", "Mine", "Mine"), (Offer(game), With(game, "DoubleStrike"), With(game, "Lifelink")));
        var two = Mine(game, "Two");
        Swing(game, it, two);
        Assert.Equal(("Mine|Two", "Mine|Two"), (With(game, "DoubleStrike"), With(game, "Lifelink")));
        Finish(game, [it, two]);
        Assert.Equal((24, 13), Lives(game));
        Next(game, P1);
        Assert.Equal(("", ""), (With(game, "DoubleStrike"), With(game, "Lifelink")));
    }

    [Fact]
    public void Chasm_Drake_lifts_a_creature_of_yours()
    {
        var game = Open("Foe|Mine");
        Mine(game);
        Foe(game);
        var it = Play(game, "Chasm Drake", "{4}{U}");
        Assert.Equal("Chasm Drake", With(game, "Flying"));
        Swing(game, it);
        Assert.Equal(("1-1 Chasm Drake|Mine", "Chasm Drake|Mine"), (Offer(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("Chasm Drake", With(game, "Flying"));
    }

    [Fact]
    public void Angelheart_Protector_makes_a_creature_of_yours_indestructible()
    {
        var game = Open("Foe|Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Angelheart Protector", "{2}{W}");
        Assert.Equal(("1-1 Angelheart Protector|Mine", "Mine"), (Offer(game), With(game, "Indestructible")));
        Hit(game, foe, mine, 5);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Fact]
    public void Mistfire_Weaver_turned_face_up_gives_hexproof()
    {
        var game = Open("Foe|Mine");
        Mine(game);
        Foe(game);
        var it = FaceDown(game, "Mistfire Weaver");
        FaceUp(game, it, "{2}{U}");
        Assert.Equal(("1-1 Mine|Mistfire Weaver", "Mine", "Mistfire Weaver"), (Offer(game), With(game, "Hexproof"), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("", With(game, "Hexproof"));
    }

    [Fact]
    public void Mistfire_Weaver_cast_face_up_gives_nothing()
    {
        var game = Open("Mine");
        Mine(game);
        Play(game, "Mistfire Weaver", "{3}{U}");
        Assert.Equal((0, ""), (Offers(game), With(game, "Hexproof")));
    }

    [Fact]
    public void Nahiris_Machinations_guards_yours_and_burns_a_blocker()
    {
        var game = Open("Foe|Mine");
        var (mine, foe) = (Mine(game), Foe(game, toughness: 4));
        Foe(game, "Idle", toughness: 4);
        var it = Play(game, "Nahiri's Machinations", "{1}{W}");
        Swing(game, mine);
        Assert.Equal(("1-1 Mine", "Mine"), (Offer(game), With(game, "Indestructible")));
        Assert.False(Offered(game, it, "{1}{R}"));
        Combat(game, Step.DeclareBlockers, [mine], (foe, mine));
        Pay(game, it, "{1}{R}");
        Assert.Equal(("1-1 Foe", 1), (Offer(game), Damage(game, foe)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Fact]
    public void Arashin_Foremost_has_another_Warrior_strike_twice_as_it_enters_and_attacks()
    {
        var game = Open("Two|One");
        Mine(game, "One", type: "Warrior");
        Mine(game);
        Foe(game, type: "Warrior");
        var it = Play(game, "Arashin Foremost", "{1}{W}{W}");
        Assert.Equal(("1-1 One", "Arashin Foremost|One"), (Offer(game), With(game, "DoubleStrike")));
        Mine(game, "Two", type: "Warrior");
        Swing(game, it);
        Assert.Equal(("1-1 One|Two", "Arashin Foremost|One|Two"), (Offer(game), With(game, "DoubleStrike")));
        Next(game, P1);
        Assert.Equal("Arashin Foremost", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Fey_Steed_guards_a_fellow_attacker()
    {
        var game = Open("Home|Mine");
        var mine = Mine(game);
        Mine(game, "Home");
        var it = Play(game, "Fey Steed", "{2}{W}{W}");
        Swing(game, it, mine);
        Assert.Equal(("1-1 Mine", "Mine"), (Offer(game), With(game, "Indestructible")));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Theory]
    [InlineData(1, "Mine", true, 1)]
    [InlineData(1, "Mine", false, 0)]
    [InlineData(1, "Foe", true, 0)]
    [InlineData(0, "Mine", true, 0)]
    public void Fey_Steed_draws_a_card_when_they_target_yours(int by, string target, bool yes, int drawn)
    {
        var game = Start(new Do(target, yes: yes), new Do(target));
        Mine(game, toughness: 9);
        Foe(game, toughness: 9);
        Enter(game, "Fey Steed");
        Cast(game, "Shock", new PlayerId(by));
        Assert.Equal((drawn, 2), (Hand(game), Damage(game, game.Find(target).Id)));
    }

    [Fact]
    public void Blood_Chin_Rager_gives_your_Warriors_menace()
    {
        var game = Start();
        Mine(game, "Warrior", type: "Warrior");
        Mine(game);
        var foe = Foe(game, type: "Warrior");
        var it = Play(game, "Blood-Chin Rager", "{1}{B}");
        Swing(game, it);
        Mine(game, "Late", type: "Warrior");
        Assert.Equal("Blood-Chin Rager|Warrior", With(game, "Menace"));
        Finish(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal("", With(game, "Menace"));
    }

    [Fact]
    public void Silver_Sable_Mercenary_Leader_strengthens_another_and_gives_the_modified_lifelink()
    {
        var game = Open("Foe|Worn");
        var (worn, cursed, own, foe) = (Mine(game, "Worn"), Mine(game, "Cursed"), Mine(game, "Blessed"), Foe(game));
        Mine(game, "Plain");
        Wear(game, Put(game, "Bonesplitter", P1), worn);
        Wear(game, Put(game, "Pacifism", P1), cursed);
        Wear(game, Put(game, "Pacifism"), own);
        var it = Play(game, "Silver Sable, Mercenary Leader", "{2}{W}");
        Assert.Equal(("1-1 Blessed|Cursed|Foe|Plain|Worn", 1), (Offer(game), Counters(game, foe)));
        Swing(game, it);
        Assert.Equal(("1-1 Blessed|Worn", "Worn"), (Offer(game), With(game, "Lifelink")));
        Next(game, P1);
        Assert.Equal("", With(game, "Lifelink"));
    }

    [Fact]
    public void Kotori_Pilot_Prodigy_lets_two_power_crew_and_gives_lifelink_and_vigilance()
    {
        var game = Open("Mine|Car");
        var it = Play(game, "Kotori, Pilot Prodigy", "{1}{W}{U}");
        var (car, theirs) = (Put(game, Vehicle("Car", 5, 5), P0), Put(game, Vehicle("Cart", 5, 5), P1));
        var mine = Mine(game);
        Foe(game);
        Assert.False(Offered(game, theirs, "", "crew", P1));
        Use(game, car, "crew");
        Assert.Equal(("5/5", true, false), (PT(game, car), Tapped(game, mine), Tapped(game, it)));
        Swing(game, car);
        Assert.Equal(("1-1 Car", "Car", "Car", false), (Offer(game), With(game, "Lifelink"), With(game, "Vigilance"), Tapped(game, car)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((false, false), (Has(game, car, "Lifelink"), Has(game, car, "Vigilance")));
    }

    [Fact]
    public void Cactusfolk_Sureshot_gives_your_strong_ones_trample_and_haste()
    {
        var game = Start(second: new Do("Cactusfolk Sureshot"));
        Mine(game, "Strong", 4, 4);
        Mine(game, "Weak", 3, 9);
        Foe(game, power: 5);
        var it = Play(game, "Cactusfolk Sureshot", "{2}{R}{G}");
        Assert.True(Has(game, it, "Reach"));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("Strong", "Strong"), (With(game, "Trample"), With(game, "Haste")));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("", ""), (With(game, "Trample"), With(game, "Haste")));
        WardTwo(game, it);
    }

    [Fact]
    public void Chocobo_Knights_have_those_with_counters_strike_twice_when_you_attack()
    {
        var game = Start();
        var (mine, marked, foe) = (Mine(game), Mine(game, "Marked"), Foe(game));
        foreach (var id in new[] { marked, foe }) Count(game, id, "charge", 1);
        Play(game, "Chocobo Knights", "{3}{W}");
        Swing(game, mine);
        Count(game, mine, "charge", 1);
        Assert.Equal("Marked", With(game, "DoubleStrike"));
        Turn(game, P1);
        Assert.Equal("", With(game, "DoubleStrike"));
        Swing(game, foe);
        Assert.Equal("", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Baxter_Fly_in_the_Ointment_lets_what_has_a_counter_fly_and_grows_as_you_draw()
    {
        var game = Start();
        var (marked, foe) = (Mine(game, "Marked"), Foe(game));
        Mine(game);
        foreach (var id in new[] { marked, foe }) Count(game, id, "charge", 1);
        var it = Play(game, "Baxter, Fly in the Ointment", "{3}{U}");
        Assert.Equal("Marked", With(game, "Flying"));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal(("4/4", "Marked"), (PT(game, it), With(game, "Flying")));
        Swing(game, it);
        Assert.Equal("Baxter, Fly in the Ointment|Marked", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Fact]
    public void Hog_Monkey_gives_one_with_a_plus_counter_menace_and_exhausts_itself()
    {
        var game = Open("Mine");
        var (mine, charged, foe) = (Mine(game), Mine(game, "Charged"), Foe(game));
        Count(game, charged, "charge", 1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Hog-Monkey", "{2}{B}");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((0, ""), (Offers(game), With(game, "Menace")));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{5}");
        Assert.Equal(("5/4", false), (PT(game, it), Offered(game, it, "{5}")));
        Turn(game, P1);
        Turn(game, P0);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("1-1 Hog-Monkey|Mine", "Mine", false), (Offer(game), With(game, "Menace"), Offered(game, it, "{5}")));
        Next(game, P1);
        Assert.Equal("", With(game, "Menace"));
    }

    [Theory]
    [InlineData("Foe", "Foe")]
    [InlineData("", "")]
    public void Wingshield_Agent_lifts_up_to_one_other_creature(string wants, string flying)
    {
        var game = Open(wants, few: true);
        var it = Play(game, "Wingshield Agent", "{2}{U}");
        Mine(game);
        var foe = Foe(game);
        Assert.Equal(1, Counters(game, it, "shield"));
        Swing(game, it);
        Assert.Equal(("0-1 Foe|Mine", flying), (Offer(game), With(game, "Flying")));
        Hit(game, foe, it, 5);
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, it), Damage(game, it), Counters(game, it, "shield")));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rakish_Scoundrel_makes_a_creature_indestructible_entering_or_turned_face_up(bool faceDown)
    {
        var game = Open("Foe");
        Mine(game);
        Foe(game);
        if (faceDown)
        {
            var it = FaceDown(game, "Rakish Scoundrel");
            Assert.Equal((0, ""), (Offers(game), With(game, "Indestructible")));
            FaceUp(game, it, "{4}{B}{G}");
        }
        else Play(game, "Rakish Scoundrel", "{2}{B}{G}");
        Assert.Equal(("1-1 Foe|Mine|Rakish Scoundrel", "Foe", "Rakish Scoundrel"), (Offer(game), With(game, "Indestructible"), With(game, "Deathtouch")));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Fact]
    public void Thopter_Architect_lifts_a_creature_for_each_artifact_of_yours()
    {
        var game = Open("Foe");
        Foe(game);
        Play(game, "Thopter Architect", "{3}{W}");
        Arrives(game, Relic, P1);
        Arrives(game, Creature("New"));
        Assert.Equal(0, Offers(game));
        Cast(game, Relic);
        Assert.Equal(("1-1 Foe|New|Thopter Architect", "Foe"), (Offer(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Fact]
    public void Shadow_Alley_Denizen_intimidates_as_another_black_creature_enters()
    {
        var game = Open("Foe");
        Play(game, "Shadow Alley Denizen", "{B}");
        Foe(game, cost: "{B}");
        Settle(game);
        Arrives(game, Creature("Green"));
        Arrives(game, Thing("Swampish", "{B}", "Artifact"));
        Assert.Equal(0, Offers(game));
        Cast(game, Creature("Black", cost: "{1}{B}"));
        Assert.Equal(("1-1 Black|Foe|Green|Shadow Alley Denizen", "Foe"), (Offer(game), With(game, "Intimidate")));
        Next(game, P1);
        Assert.Equal("", With(game, "Intimidate"));
    }

    [Fact]
    public void Manhole_Cover_guards_a_creature_at_instant_speed_and_is_sacrificed_for_a_card()
    {
        var game = Open("Foe|P1");
        Foe(game);
        Mine(game);
        Next(game, P1);
        var it = Play(game, "Manhole Cover", "{2}");
        Assert.Equal(("1-1 Foe|Mine", "Foe"), (Offer(game), With(game, "Indestructible")));
        Next(game, P0);
        Assert.Equal("", With(game, "Indestructible"));
        Pay(game, it, "{2}");
        Assert.Equal(("1-1 P0|P1", Zone.Graveyard, 0, 1), (Offer(game), In(game, it), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Théoden_King_of_Rohan_gives_double_strike_as_he_and_other_Humans_enter()
    {
        var game = Open("Two|Foe");
        Foe(game);
        Play(game, "Théoden, King of Rohan", "{1}{R}{W}");
        Assert.Equal(("1-1 Foe|Théoden, King of Rohan", "Foe"), (Offer(game), With(game, "DoubleStrike")));
        Arrives(game, Creature("Two"));
        Arrives(game, Creature("Theirs", type: "Human"), P1);
        Assert.Equal((1, "Foe"), (Offers(game), With(game, "DoubleStrike")));
        Cast(game, Creature("Man", type: "Human"));
        Assert.Equal((2, "Foe|Two"), (Offers(game), With(game, "DoubleStrike")));
        Next(game, P1);
        Assert.Equal("", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Kolaghan_Stormsinger_turned_face_up_gives_haste()
    {
        var game = Open("New");
        Foe(game);
        var it = FaceDown(game, "Kolaghan Stormsinger");
        var sick = Cast(game, Creature("New"));
        Assert.False(Has(game, it, "Haste"));
        FaceUp(game, it, "{R}");
        Assert.Equal(("1-1 Foe|Kolaghan Stormsinger|New", "Kolaghan Stormsinger|New", 1, "2/2"), (Offer(game), With(game, "Haste"), Counters(game, it), PT(game, it)));
        Swing(game, sick);
        Next(game, P1);
        Assert.Equal("Kolaghan Stormsinger", With(game, "Haste"));
    }

    [Fact]
    public void Kolaghan_Stormsinger_cast_face_up_gives_nothing()
    {
        var game = Open();
        var it = Play(game, "Kolaghan Stormsinger", "{R}");
        Assert.Equal((0, "1/1", true), (Offers(game), PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Zenith_Seeker_lifts_a_creature_once_for_a_card_cycled_or_discarded()
    {
        var game = Open("Two|Foe");
        Foe(game);
        Assert.True(Has(game, Play(game, "Zenith Seeker", "{3}{U}"), "Flying"));
        Discards(game, Bear, P1);
        Assert.Equal(0, Offers(game));
        Cycle(game, "Howler's Heavy", "{1}{U}");
        Foe(game, "Two");
        Assert.Equal("Foe|Zenith Seeker", With(game, "Flying"));
        Discards(game, Bear);
        Assert.Equal(("1-1 Foe|Two|Zenith Seeker", "Foe|Two|Zenith Seeker"), (Offer(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("Zenith Seeker", With(game, "Flying"));
    }

    [Theory]
    [InlineData(1, "1-1 Foe|Zenith Seeker")]
    [InlineData(2, "1-1 Foe|Zenith Seeker")]
    public void Zenith_Seeker_counts_a_card_cycled_as_one(int cards, string offer)
    {
        var game = Open("Foe");
        Foe(game);
        Enter(game, "Zenith Seeker");
        foreach (var _ in Enumerable.Range(0, cards)) Cycle(game, "Basri, Tomorrow's Champion", "{2}{W}");
        Assert.Equal((cards, offer), (Offers(game), Offer(game)));
    }

    [Fact]
    public void Windcaller_Aven_cycled_lifts_a_creature()
    {
        var game = Open("Foe");
        Foe(game);
        Mine(game);
        Cycle(game, "Windcaller Aven", "{U}");
        Assert.Equal(("1-1 Foe|Mine", "Foe"), (Offer(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
        Next(game, P0);
        Assert.True(Has(game, Play(game, "Windcaller Aven", "{4}{U}{U}"), "Flying"));
        Discards(game, Named("Windcaller Aven"));
        Assert.Equal(1, Offers(game));
    }

    [Fact]
    public void Mistfire_Adept_lifts_a_creature_for_a_noncreature_spell()
    {
        var game = Open("Foe");
        Foe(game);
        var it = Play(game, "Mistfire Adept", "{3}{U}");
        Cast(game, Bear);
        Cast(game, Trick, P1);
        Assert.Equal(0, Offers(game));
        Cast(game, Trick);
        Assert.Equal(("1-1 Foe|Mistfire Adept|Test Bear", "Foe", "4/4"), (Offer(game), With(game, "Flying"), PT(game, it)));
        Next(game, P1);
        Assert.Equal(("", "3/3"), (With(game, "Flying"), PT(game, it)));
    }

    [Fact]
    public void Guardian_of_Solitude_lifts_a_creature_for_a_Spirit_or_Arcane_spell()
    {
        var game = Open("Two|Foe");
        Foe(game);
        Play(game, "Guardian of Solitude", "{1}{U}");
        Cast(game, Trick);
        Cast(game, Arcane, P1);
        Assert.Equal(0, Offers(game));
        Cast(game, Arcane);
        Assert.Equal(("1-1 Foe|Guardian of Solitude", "Foe"), (Offer(game), With(game, "Flying")));
        Foe(game, "Two");
        Cast(game, Creature("Ghost", type: "Spirit"));
        Assert.Equal("Foe|Two", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Theory]
    [InlineData("Foe", "Foe")]
    [InlineData("", "")]
    public void Wild_Pack_Squad_gives_up_to_one_creature_first_strike_and_vigilance(string wants, string who)
    {
        var game = Open(wants, few: true);
        Foe(game);
        Play(game, "Wild Pack Squad", "{2}{W}");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("0-1 Foe|Wild Pack Squad", who, who), (Offer(game), With(game, "FirstStrike"), With(game, "Vigilance")));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, "", ""), (Offers(game), With(game, "FirstStrike"), With(game, "Vigilance")));
    }

    [Fact]
    public void Smogsteed_Rider_gives_the_other_attackers_fear()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, "Home");
        var it = Play(game, "Smogsteed Rider", "{2}{B}{B}");
        Swing(game, it, mine);
        Assert.Equal("Mine", With(game, "Fear"));
        Finish(game, [it, mine], (foe, mine));
        Assert.Equal(16, Life(game, P1));
        Next(game, P1);
        Assert.Equal("", With(game, "Fear"));
    }

    [Fact]
    public void Chieftain_en_Dal_gives_the_attackers_first_strike()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, "Home");
        var it = Play(game, "Chieftain en-Dal", "{1}{W}{W}");
        Swing(game, it, mine);
        Assert.Equal("Chieftain en-Dal|Mine", With(game, "FirstStrike"));
        Finish(game, [it, mine], (foe, mine));
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, foe));
        Next(game, P1);
        Assert.Equal("", With(game, "FirstStrike"));
    }

    [Fact]
    public void Gempalm_Sorcerer_cycled_lifts_all_Wizards()
    {
        var game = Open();
        Mine(game, "Wizard", type: "Wizard");
        Mine(game);
        Foe(game, type: "Wizard");
        Cycle(game, "Gempalm Sorcerer", "{2}{U}");
        Mine(game, "Late", type: "Wizard");
        Assert.Equal("Foe|Wizard", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
        Next(game, P0);
        Play(game, "Gempalm Sorcerer", "{2}{U}");
        Assert.Equal("", With(game, "Flying"));
    }

    [Theory]
    [InlineData("Appa, Aang's Companion", "{3}{W}")]
    [InlineData("Blessed Hippogriff // Tyr's Blessing", "{3}{W}")]
    public void A_flier_attacking_lifts_a_fellow_attacker_without_flying(string name, string mana)
    {
        var game = Open("Flier|Home|Mine");
        var (mine, flier) = (Mine(game), Put(game, Flier("Flier"), P0));
        Mine(game, "Home");
        Foe(game);
        var it = Play(game, name, mana);
        var self = game.State.Object(it).Card.Name;
        Assert.Equal($"{self}|Flier", With(game, "Flying"));
        Swing(game, it, mine, flier);
        Assert.Equal(("1-1 Mine", $"{self}|Flier|Mine"), (Offer(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal($"{self}|Flier", With(game, "Flying"));
    }

    [Fact]
    public void Blessed_Hippogriff_goes_on_its_adventure_first()
    {
        var game = Open("Foe");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = As(game, Held(game, Named("Blessed Hippogriff // Tyr's Blessing")), "back", "{W}");
        Assert.Equal(("1-1 Foe|Mine", "Foe", Zone.Exile), (Offer(game), With(game, "Indestructible"), In(game, it)));
        Hit(game, mine, foe, 5);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        As(game, it, null, "{3}{W}");
        Assert.Equal((Zone.Battlefield, "2/3 White Creature Hippogriff"), (In(game, it), Looks(game, it)));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Fact]
    public void Backdraft_Hellkite_gives_your_instants_and_sorceries_flashback_for_their_mana_cost()
    {
        var game = Start(new Do("P1"));
        var (shock, sorcery, bear) = (Buried(game, Named("Shock")), Buried(game, Named("Divination")), Buried(game, Bear));
        var theirs = Buried(game, Named("Shock"), P1);
        var it = Play(game, "Backdraft Hellkite", "{3}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        Assert.Null(Way(game, shock, "with flashback", "{R}"));
        Swing(game, it);
        var late = Buried(game, Named("Shock"));
        Assert.Null(Way(game, late, "with flashback", "{R}"));
        Assert.Null(Way(game, theirs, "with flashback", "{R}"));
        Assert.Null(Way(game, sorcery, "with flashback", "{2}{U}"));
        As(game, shock, "with flashback", "{R}");
        Assert.Equal((Zone.Exile, 18), (In(game, shock), Life(game, P1)));
        Combat(game, Step.Main2, []);
        Assert.Null(Way(game, bear, "with flashback", "{1}{G}"));
        As(game, sorcery, "with flashback", "{2}{U}");
        Assert.Equal((Zone.Exile, 2), (In(game, sorcery), Hand(game)));
    }

    [Fact]
    public void Backdraft_Hellkites_flashback_ends_with_the_turn()
    {
        var game = Start(new Do("P1"));
        var shock = Buried(game, Named("Shock"));
        Swing(game, Enter(game, "Backdraft Hellkite"));
        Assert.NotNull(Way(game, shock, "with flashback", "{R}"));
        Next(game, P1);
        Assert.Null(Way(game, shock, "with flashback", "{R}"));
    }

    [Fact]
    public void Katilda_and_Lier_give_one_spell_in_your_graveyard_flashback_for_a_Human_spell()
    {
        var game = Open("Divination|Shock|P1");
        var (shock, sorcery) = (Buried(game, Named("Shock")), Buried(game, Named("Divination")));
        Buried(game, Creature("Dead", type: "Human"));
        Buried(game, Named("Opt"), P1);
        Play(game, "Katilda and Lier", "{G}{W}{U}");
        Cast(game, Bear);
        Assert.Equal(0, Offers(game));
        Cast(game, Creature("Man", type: "Human"));
        Assert.Equal("1-1 Divination|Shock", Offer(game));
        Assert.Null(Way(game, shock, "with flashback", "{R}"));
        As(game, sorcery, "with flashback", "{2}{U}");
        Assert.Equal((Zone.Exile, 2), (In(game, sorcery), Hand(game)));
        Cast(game, Creature("Man", type: "Human"));
        Assert.NotNull(Way(game, shock, "with flashback", "{R}"));
        Next(game, P1);
        Assert.Null(Way(game, shock, "with flashback", "{R}"));
        Cast(game, Creature("Theirs", type: "Human"), P1);
        Assert.Null(Way(game, shock, "with flashback", "{R}"));
    }

    [Theory]
    [InlineData(true, "Mine")]
    [InlineData(false, "")]
    public void Hedron_Blade_gives_its_bearer_deathtouch_when_a_colorless_creature_blocks_it(bool colorless, string deathtouch)
    {
        var game = Open("Mine");
        var (mine, one, two) = (Mine(game, toughness: 5), Foe(game, "One", 2, 6, cost: colorless ? "{2}" : "{G}"), Foe(game, "Two", 2, 6));
        var it = Play(game, "Hedron Blade", "{1}");
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("3/6", PT(game, mine));
        Swing(game, mine);
        Combat(game, Step.DeclareBlockers, [mine], (one, mine), (two, mine));
        Assert.Equal(deathtouch, With(game, "Deathtouch"));
        Wear(game, it, two);
        Assert.Equal(deathtouch, With(game, "Deathtouch"));
        Next(game, P1);
        Assert.Equal("", With(game, "Deathtouch"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mammoth_Harness_grounds_a_creature_and_has_the_other_strike_first(bool blocks)
    {
        var game = Open("Flier");
        var (flier, mine) = (Put(game, Flier("Flier"), P1), Mine(game));
        Mine(game, "Idle");
        Play(game, "Mammoth Harness", "{3}{G}");
        Assert.Equal("", With(game, "Flying"));
        if (!blocks) Next(game, P1);
        ObjectId[] attackers = [blocks ? mine : flier];
        Swing(game, attackers);
        Assert.Equal("", With(game, "FirstStrike"));
        Combat(game, Step.DeclareBlockers, attackers, blocks ? (flier, mine) : (mine, flier));
        Assert.Equal("Mine", With(game, "FirstStrike"));
        Combat(game, Step.CombatDamage, attackers, blocks ? (flier, mine) : (mine, flier));
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, flier));
        Next(game, blocks ? P1 : P0);
        Assert.Equal("", With(game, "FirstStrike"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Witherscale_Wurm_gives_wither_to_what_fights_it(bool blocks)
    {
        var game = Start();
        var it = Play(game, "Witherscale Wurm", "{4}{G}{G}");
        ObjectId[] foes = blocks ? [Foe(game, "One")] : [Foe(game, "One"), Foe(game, "Two", 3, 3)];
        Foe(game, "Idle");
        if (blocks) Next(game, P1);
        ObjectId[] attackers = blocks ? foes : [it];
        (ObjectId, ObjectId)[] pairs = blocks ? [(it, foes[0])] : [.. foes.Select(x => (x, it))];
        Swing(game, attackers);
        Combat(game, Step.DeclareBlockers, attackers, pairs);
        Assert.Equal(blocks ? "One" : "One|Two", With(game, "Wither"));
        Combat(game, Step.CombatDamage, attackers, pairs);
        Assert.Equal((blocks ? 2 : 5, 0, 20), (Counters(game, it, "-1/-1"), Damage(game, it), Life(game, P1)));
    }

    [Fact]
    public void Witherscale_Wurms_gift_ends_with_the_turn_and_it_sheds_its_counters_dealing_damage_to_an_opponent()
    {
        var game = Start();
        var (it, foe) = (Enter(game, "Witherscale Wurm"), Foe(game, toughness: 20));
        Fight(game, [it], (foe, it));
        Assert.Equal(("Foe", 2), (With(game, "Wither"), Counters(game, it, "-1/-1")));
        Count(game, it, "charge", 1);
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal(2, Counters(game, it, "-1/-1"));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((0, 1, "9/9"), (Counters(game, it, "-1/-1"), Counters(game, it, "charge"), PT(game, it)));
        Next(game, P1);
        Assert.Equal("", With(game, "Wither"));
    }

    [Fact]
    public void Frontier_Warmonger_gives_menace_to_what_attacks_the_opponent()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, "Home");
        Play(game, "Frontier Warmonger", "{3}{R}");
        Swing(game, mine);
        Assert.Equal("Mine", With(game, "Menace"));
        Finish(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal("", With(game, "Menace"));
        Swing(game, foe);
        Assert.Equal("", With(game, "Menace"));
    }

    [Fact]
    public void Skyboon_Evangelist_supports_six_and_lifts_what_attacks_with_a_counter()
    {
        var game = Open("One|Two|Three|Four|Five|Six|Foe");
        ObjectId[] six = [.. new[] { "One", "Two", "Three", "Four", "Five", "Six" }.Select(x => Mine(game, x))];
        var foe = Foe(game);
        var it = Play(game, "Skyboon Evangelist", "{4}{W}");
        Assert.Equal(("0-6 Five|Foe|Four|One|Six|Three|Two", 0, 0), (Offer(game), Counters(game, foe), Counters(game, it)));
        Assert.All(six, x => Assert.Equal(1, Counters(game, x)));
        Count(game, six[0], "+1/+1", -1);
        Count(game, six[1], "+1/+1", -1);
        Count(game, six[1], "charge", 1);
        Count(game, foe, "+1/+1", 1);
        Swing(game, six[0], six[1], six[2]);
        Assert.Equal("Skyboon Evangelist|Three|Two", With(game, "Flying"));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("Skyboon Evangelist", With(game, "Flying"));
    }

    [Fact]
    public void Soulblade_Corrupter_gives_deathtouch_to_what_attacks_with_a_plus_counter_and_fetches_its_partner()
    {
        var game = Open("P0");
        var (marked, charged, plain, foe) = (Mine(game, "Marked"), Mine(game, "Charged"), Mine(game, "Plain"), Foe(game));
        foreach (var id in new[] { marked, foe }) Count(game, id, "+1/+1", 1);
        Count(game, charged, "charge", 1);
        var partner = Put(game, "Soulblade Renewer", P0, Zone.Library);
        Play(game, "Soulblade Corrupter", "{4}{B}");
        Assert.Equal(("1-1 P0|P1", Zone.Hand), (Seen(game)[0], In(game, partner)));
        Swing(game, marked, charged, plain);
        Count(game, plain, "+1/+1", 1);
        Assert.Equal("Marked|Soulblade Corrupter", With(game, "Deathtouch"));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("Soulblade Corrupter", With(game, "Deathtouch"));
    }

    [Fact]
    public void Stonehoof_Chieftain_has_the_others_trample_and_last_as_they_attack()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, "Home");
        var it = Play(game, "Stonehoof Chieftain", "{7}{G}");
        Swing(game, it, mine);
        Assert.Equal(("Mine|Stonehoof Chieftain", "Mine|Stonehoof Chieftain"), (With(game, "Trample"), With(game, "Indestructible")));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal(("Stonehoof Chieftain", "Stonehoof Chieftain"), (With(game, "Trample"), With(game, "Indestructible")));
    }

    [Fact]
    public void Atarka_World_Render_has_your_Dragons_strike_twice_as_they_attack()
    {
        var game = Start();
        var (dragon, mine, foe) = (Mine(game, "Dragon", type: "Dragon"), Mine(game), Foe(game, type: "Dragon"));
        Mine(game, "Home", type: "Dragon");
        var it = Play(game, "Atarka, World Render", "{5}{R}{G}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Trample")));
        Swing(game, it, dragon, mine);
        Assert.Equal("Atarka, World Render|Dragon", With(game, "DoubleStrike"));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Master_Symmetrist_has_the_square_trample()
    {
        var game = Start();
        var (square, oblong, foe) = (Mine(game, "Square", 3, 3), Mine(game, "Oblong", 3, 2), Foe(game));
        Mine(game, "Home");
        var it = Play(game, "Master Symmetrist", "{2}{G}{G}");
        Assert.True(Has(game, it, "Reach"));
        Swing(game, it, square, oblong);
        Assert.Equal("Master Symmetrist|Square", With(game, "Trample"));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("", With(game, "Trample"));
    }

    [Fact]
    public void Reyav_Master_Smith_has_the_enchanted_and_equipped_strike_twice()
    {
        var game = Start();
        var (enchanted, equipped, plain, foe) = (Mine(game, "Enchanted"), Mine(game, "Equipped"), Mine(game, "Plain"), Foe(game));
        Wear(game, Put(game, "Holy Strength", P1), enchanted);
        Wear(game, Put(game, "Bonesplitter"), equipped);
        Wear(game, Put(game, "Bonesplitter"), foe);
        Count(game, plain, "+1/+1", 1);
        Play(game, "Reyav, Master Smith", "{R}{W}");
        Swing(game, enchanted, equipped, plain);
        Assert.Equal("Enchanted|Equipped", With(game, "DoubleStrike"));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Storm_Windrider_grounds_fliers_that_attack_you_or_block_yours()
    {
        var game = Start();
        var (mine, flier, foe) = (Put(game, Flier("Mine"), P0), Put(game, Flier("Flier"), P1), Foe(game));
        var it = Play(game, "Storm, Windrider", "{1}{G}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [mine, it], (flier, mine), (foe, it));
        Assert.Equal(14, Life(game, P1));
        Next(game, P1);
        Fight(game, [flier, foe]);
        Assert.Equal((18, false), (Life(game), Tapped(game, flier)));
    }

    [Fact]
    public void Storm_Windrider_lifts_the_creatures_your_spell_targets()
    {
        var game = Start(new Do("Mine|Foe"), new Do("Idle"));
        Mine(game, toughness: 9);
        Foe(game, toughness: 9);
        Mine(game, "Idle", toughness: 9);
        Enter(game, "Storm, Windrider");
        Cast(game, "Shock", P1);
        Assert.Equal("Storm, Windrider", With(game, "Flying"));
        Cast(game, "Forked Bolt");
        Assert.Equal("Foe|Mine|Storm, Windrider", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("Storm, Windrider", With(game, "Flying"));
    }

    [Fact]
    public void Gravity_Well_grounds_any_flier_that_attacks()
    {
        var game = Start();
        var (mine, foe, ground) = (Put(game, Flier("Mine"), P0), Put(game, Flier("Foe"), P1), Foe(game, "Ground"));
        Put(game, Flier("Home"), P0);
        Play(game, "Gravity Well", "{1}{G}{G}");
        Swing(game, mine);
        Assert.Equal("Foe|Home", With(game, "Flying"));
        Finish(game, [mine], (ground, mine));
        Assert.Equal((20, Zone.Graveyard), (Life(game, P1), In(game, mine)));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("Home", With(game, "Flying"));
        Next(game, P0);
        Assert.Equal("Foe|Home", With(game, "Flying"));
    }

    [Theory]
    [InlineData(true, "{W}", "Ghost Hounds")]
    [InlineData(false, "{W}", "Ghost Hounds")]
    [InlineData(true, "{G}", "")]
    [InlineData(false, "{G}", "")]
    public void Ghost_Hounds_strike_first_against_white(bool blocks, string cost, string first)
    {
        var game = Start();
        var it = Play(game, "Ghost Hounds", "{1}{B}");
        Assert.True(Has(game, it, "Vigilance"));
        var foe = Foe(game, cost: cost);
        if (blocks) Next(game, P1);
        ObjectId[] attackers = [blocks ? foe : it];
        Swing(game, attackers);
        Assert.Equal("", With(game, "FirstStrike"));
        Combat(game, Step.DeclareBlockers, attackers, blocks ? (it, foe) : (foe, it));
        Assert.Equal(first, With(game, "FirstStrike"));
        Next(game, P1);
        Assert.Equal("", With(game, "FirstStrike"));
    }

    [Fact]
    public void Burdened_Aerialist_brings_a_Treasure_and_flies_when_a_token_is_sacrificed()
    {
        var game = Start();
        Play(game, "Burdened Aerialist", "{2}{U}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal("Colorless Artifact Treasure", Looks(game, token));
        Sacrifices(game, Mine(game));
        Assert.Equal("", With(game, "Flying"));
        game.Take(Way(game, Held(game, Thing("White", "{W}", "Instant")), null, ""), P0);
        Settle(game);
        Assert.Equal((0, "Burdened Aerialist"), (Tokens(game).Count, With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Fact]
    public void Bark_Knuckle_Boxer_is_indestructible_as_you_spend_your_fourth_mana()
    {
        var game = Start();
        var it = Play(game, "Bark-Knuckle Boxer", "{1}{G}");
        Cast(game, Relic);
        Cast(game, Thing("Four", "{4}", "Instant"), P1);
        Assert.Equal("", With(game, "Indestructible"));
        Cast(game, Thing("Two", "{2}", "Artifact"));
        Assert.Equal("Bark-Knuckle Boxer", With(game, "Indestructible"));
        Hit(game, it, it, 5);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Fact]
    public void Dreamdrinker_Vampire_adapts_once_and_gains_menace_for_a_plus_counter()
    {
        var game = Start();
        var it = Play(game, "Dreamdrinker Vampire", "{1}{B}");
        Assert.True(Has(game, it, "Lifelink"));
        Count(game, it, "charge", 1);
        Assert.Equal("", With(game, "Menace"));
        Pay(game, it, "{1}{B}");
        Assert.Equal((1, "Dreamdrinker Vampire"), (Counters(game, it), With(game, "Menace")));
        Next(game, P1);
        Assert.Equal("", With(game, "Menace"));
        Pay(game, it, "{1}{B}");
        Assert.Equal((1, ""), (Counters(game, it), With(game, "Menace")));
    }

    [Theory]
    [InlineData(4, 4, "", "Picnic Ruiner // Stolen Goodies")]
    [InlineData(3, 9, "", "")]
    [InlineData(4, 4, "gone", "Picnic Ruiner // Stolen Goodies")]
    public void Picnic_Ruiner_strikes_twice_beside_a_creature_of_power_four(int power, int toughness, string after, string twice)
    {
        var game = Start();
        var mine = Mine(game, power: power, toughness: toughness);
        Foe(game, power: 9);
        var it = Play(game, "Picnic Ruiner // Stolen Goodies", "{1}{R}");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        if (after == "gone") game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(twice, With(game, "DoubleStrike"));
        Next(game, P1);
        Assert.Equal("", With(game, "DoubleStrike"));
    }

    [Fact]
    public void Picnic_Ruiner_steals_goodies_first()
    {
        var game = Open("One|Two");
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game));
        var it = As(game, Held(game, Named("Picnic Ruiner // Stolen Goodies")), "back", "{3}{G}");
        Assert.Equal((3, 0, true, Zone.Exile), (Counters(game, one) + Counters(game, two), Counters(game, foe), Counters(game, one) > 0 && Counters(game, two) > 0, In(game, it)));
        Assert.Equal("One|Two", Offer(game)[4..]);
        As(game, it, null, "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Weldfast_Wingsmith_flies_for_an_artifact_of_yours()
    {
        var game = Start();
        Play(game, "Weldfast Wingsmith", "{3}{U}");
        Arrives(game, Relic, P1);
        Arrives(game, Bear);
        Assert.Equal("", With(game, "Flying"));
        Cast(game, Relic);
        Assert.Equal("Weldfast Wingsmith", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Fact]
    public void Marketwatch_Phantom_flies_for_another_small_creature_of_yours()
    {
        var game = Start();
        Play(game, "Marketwatch Phantom", "{1}{W}");
        Arrives(game, Bear, P1);
        Arrives(game, Creature("Big", 3, 1));
        Assert.Equal("", With(game, "Flying"));
        Cast(game, Bear);
        Assert.Equal("Marketwatch Phantom", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Warped_Researcher_flies_shrouded_when_anyone_cycles(int cycler)
    {
        var game = Start();
        Play(game, "Warped Researcher", "{4}{U}");
        Discards(game, Bear);
        Assert.Equal(("", ""), (With(game, "Flying"), With(game, "Shroud")));
        Cycle(game, "Howler's Heavy", "{1}{U}", new PlayerId(cycler));
        Assert.Equal(("Warped Researcher", "Warped Researcher"), (With(game, "Flying"), With(game, "Shroud")));
        Next(game, P1);
        Assert.Equal(("", ""), (With(game, "Flying"), With(game, "Shroud")));
    }

    [Theory]
    [InlineData("cycles", "Pitiless Vizier")]
    [InlineData("discards", "Pitiless Vizier")]
    [InlineData("they discard", "")]
    public void Pitiless_Vizier_is_indestructible_when_you_cycle_or_discard(string how, string indestructible)
    {
        var game = Start();
        Play(game, "Pitiless Vizier", "{3}{B}");
        if (how == "cycles") Cycle(game, "Howler's Heavy", "{1}{U}");
        else Discards(game, Bear, how == "discards" ? P0 : P1);
        Assert.Equal(indestructible, With(game, "Indestructible"));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Fact]
    public void Mystic_Skyfish_flies_for_your_second_card_of_a_turn()
    {
        var game = Start();
        Play(game, "Mystic Skyfish", "{2}{U}");
        Draws(game, 2, P1);
        Draws(game, 1);
        Assert.Equal("", With(game, "Flying"));
        Draws(game, 1);
        Assert.Equal("Mystic Skyfish", With(game, "Flying"));
        Next(game, P1);
        Draws(game, 1);
        Assert.Equal("", With(game, "Flying"));
        Draws(game, 1);
        Assert.Equal("Mystic Skyfish", With(game, "Flying"));
    }

    static void Speed(Game game, int speed) => game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

    [Fact]
    public void Invasion_of_Ixalan_finds_a_permanent_card_among_five_and_becomes_Belligerent_Regisaur()
    {
        var game = Open("Deep|Found|Trick");
        Top(game, Creature("Deep"));
        foreach (var card in new[] { Named("Shock"), Trick, Bear, Creature("Found"), Trick }) Top(game, card);
        var it = Play(game, "Invasion of Ixalan // Belligerent Regisaur", "{1}{G}");
        Assert.Equal((1, Zone.Hand, 45, 4), (Hand(game), In(game, game.Find("Found").Id), Library(game), Counters(game, it, "defense")));
        Assert.Equal("Battle", Now(game, it).Types.Single());
        Cast(game, Trick);
        game.DealDamage(Mine(game), TargetRef.Of(it), 4, true);
        Settle(game);
        Assert.Equal(("4/3 Green Creature Dinosaur", true), (Looks(game, it), Has(game, it, "Trample")));
        Cast(game, Trick, P1);
        Assert.Equal("", With(game, "Indestructible"));
        Cast(game, Trick);
        Assert.True(Has(game, it, "Indestructible"));
        Hit(game, it, it, 5);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.Equal("", With(game, "Indestructible"));
    }

    [Theory]
    [InlineData("Spirit", true)]
    [InlineData("Arcane", true)]
    [InlineData("other", false)]
    [InlineData("theirs", false)]
    public void Kami_of_Tattered_Shoji_flies_for_a_Spirit_or_Arcane_spell(string spell, bool flies)
    {
        var game = Start();
        Play(game, "Kami of Tattered Shoji", "{4}{W}");
        Cast(game, spell switch { "Spirit" => Creature("Ghost", type: "Spirit"), "other" => Trick, _ => Arcane }, spell == "theirs" ? P1 : P0);
        Assert.Equal(flies ? "Kami of Tattered Shoji" : "", With(game, "Flying"));
        Next(game, P1);
        Assert.Equal("", With(game, "Flying"));
    }

    [Fact]
    public void Loyal_Gyrfalcon_loses_defender_for_a_white_spell()
    {
        var game = Start();
        var it = Play(game, "Loyal Gyrfalcon", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Trick);
        Cast(game, Thing("White", "{W}", "Instant"), P1);
        Assert.Equal("Loyal Gyrfalcon", With(game, "Defender"));
        Cast(game, Thing("White", "{W}", "Instant"));
        Assert.Equal("", With(game, "Defender"));
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Loyal Gyrfalcon", With(game, "Defender"));
    }

    static string Protections(Game game) => string.Join(", ", Creatures(game).SelectMany(x => Now(game, x.Id).Keywords.Where(k => k.StartsWith("ProtectionFrom")).Order().Select(k => $"{x.Card.Name} {k}")));

    [Theory]
    [InlineData("Red", "Mine ProtectionFromRed")]
    [InlineData("Blue", "Mine ProtectionFromBlue")]
    public void Midvast_Protector_protects_a_creature_of_yours_from_a_color(string color, string what)
    {
        var game = Open("Foe|Mine", says: color, them: new Do("Mine"));
        var mine = Mine(game, toughness: 9);
        Foe(game);
        Play(game, "Midvast Protector", "{3}{W}");
        Assert.Equal(("1-1 Midvast Protector|Mine", what), (Offer(game), Protections(game)));
        Hit(game, Foe(game, "Red", cost: "{R}"), mine, 3);
        Assert.Equal(color == "Red" ? 0 : 3, Damage(game, mine));
        Next(game, P1);
        Assert.Equal("", Protections(game));
    }

    [Fact]
    public void Aven_Liberator_turned_face_up_protects_a_creature_of_yours()
    {
        var game = Open("Foe|Mine", says: "Black");
        Mine(game);
        Foe(game);
        var it = FaceDown(game, "Aven Liberator");
        FaceUp(game, it, "{3}{W}");
        Assert.Equal(("1-1 Aven Liberator|Mine", "Mine ProtectionFromBlack", "Aven Liberator"), (Offer(game), Protections(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal("", Protections(game));
        Next(game, P0);
        Play(game, "Aven Liberator", "{2}{W}{W}");
        Assert.Equal((1, ""), (Offers(game), Protections(game)));
    }

    [Theory]
    [InlineData("Spirit", "Kami of the Painted Road ProtectionFromGreen")]
    [InlineData("Arcane", "Kami of the Painted Road ProtectionFromGreen")]
    [InlineData("other", "")]
    [InlineData("theirs", "")]
    public void Kami_of_the_Painted_Road_is_protected_for_a_Spirit_or_Arcane_spell(string spell, string what)
    {
        var game = Start(new Do(says: "Green"));
        Mine(game);
        Play(game, "Kami of the Painted Road", "{4}{W}");
        Cast(game, spell switch { "Spirit" => Creature("Ghost", type: "Spirit"), "other" => Trick, _ => Arcane }, spell == "theirs" ? P1 : P0);
        Assert.Equal(what, Protections(game));
        Next(game, P1);
        Assert.Equal("", Protections(game));
    }

    [Theory]
    [InlineData("Mine|Two", "Foe 2/2, Markov Waltzer 1/3, Mine 3/2, Three 2/2, Two 3/2")]
    [InlineData("Three", "Foe 2/2, Markov Waltzer 1/3, Mine 2/2, Three 3/2, Two 2/2")]
    [InlineData("", "Foe 2/2, Markov Waltzer 1/3, Mine 2/2, Three 2/2, Two 2/2")]
    public void Markov_Waltzer_strengthens_up_to_two_of_yours(string wants, string sizes)
    {
        var game = Open(wants, few: true);
        Mine(game);
        Mine(game, "Two");
        Mine(game, "Three");
        Foe(game);
        var it = Play(game, "Markov Waltzer", "{2}{R}{W}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("0-2 Markov Waltzer|Mine|Three|Two", sizes), (Offer(game), Sizes(game)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, "Foe 2/2, Markov Waltzer 1/3, Mine 2/2, Three 2/2, Two 2/2"), (Offers(game), Sizes(game)));
    }

    [Theory]
    [InlineData("A|B|C|D|E|F", "F 3/3, Mine 2/2, Nefashu 5/3")]
    [InlineData("B|Mine", "A 1/1, B 2/2, C 3/3, D 1/1, E 1/1, F 3/3, Mine 1/1, Nefashu 5/3")]
    [InlineData("", "A 1/1, B 3/3, C 3/3, D 1/1, E 1/1, F 3/3, Mine 2/2, Nefashu 5/3")]
    public void Nefashu_withers_up_to_five_creatures(string wants, string sizes)
    {
        var game = Open(wants, few: true);
        foreach (var name in "ABCDEF") Foe(game, name.ToString(), name is 'B' or 'C' or 'F' ? 3 : 1, name is 'B' or 'C' or 'F' ? 3 : 1);
        Mine(game);
        var it = Play(game, "Nefashu", "{4}{B}{B}");
        Swing(game, it);
        Assert.Equal(("0-5 A|B|C|D|E|F|Mine|Nefashu", wants.StartsWith("A") ? "B 2/2, C 2/2, " + sizes : sizes), (Offer(game), Sizes(game)));
        Next(game, P1);
        Assert.Contains("B 3/3, C 3/3", Sizes(game));
    }

    [Fact]
    public void Gnawing_Vermin_mills_two_and_dies_on_a_creature_you_dont_control()
    {
        var game = Open("P1|Mine|Foe");
        Mine(game);
        Foe(game);
        var it = Play(game, "Gnawing Vermin", "{B}");
        Assert.Equal(("1-1 P0|P1", 40, 38, 2), (Offer(game), Library(game), Library(game, P1), game.P1().Graveyard.Count));
        Dies(game, it);
        Assert.Equal(("1-1 Foe", "Foe 1/1, Mine 2/2"), (Offer(game), Sizes(game)));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Mine 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("Binding Geist // Spectral Binding", "{2}{U}", "attacks", "1/3")]
    [InlineData("Wanderwine Distracter", "{3}{U}", "attacks", "0/3")]
    [InlineData("Wanderwine Distracter", "{3}{U}", "is tapped", "0/3")]
    [InlineData("Front Porch Sentries", "{1}{B}", "dies", "2/2")]
    [InlineData("Arcbound Condor", "{2}{B}{B}", "artifact", "2/2")]
    [InlineData("Ominous Sphinx", "{3}{U}{U}", "cycle", "1/3")]
    [InlineData("Ominous Sphinx", "{3}{U}{U}", "discard", "1/3")]
    public void It_weakens_a_creature_of_theirs(string name, string mana, string when, string size)
    {
        var game = Open("Mine|Foe");
        var (mine, foe) = (Mine(game), Foe(game, power: 3, toughness: 3));
        var it = Play(game, name, mana);
        Assert.Equal(name is "Arcbound Condor" or "Ominous Sphinx", Has(game, it, "Flying"));
        Arrives(game, Relic, P1);
        Discards(game, Bear, P1);
        Assert.Equal((0, "3/3"), (Offers(game), PT(game, foe)));
        switch (when)
        {
            case "attacks": Swing(game, it); break;
            case "is tapped": game.Emit(new Tapped(it)); Settle(game); break;
            case "dies": Dies(game, it); break;
            case "artifact": Cast(game, Relic); break;
            case "cycle": Cycle(game, "Basri, Tomorrow's Champion", "{2}{W}"); break;
            case "discard": Discards(game, Bear); break;
        }
        Assert.Equal(("1-1 Foe", size, "2/2"), (Offer(game), PT(game, foe), PT(game, mine)));
        Assert.Equal(1, Offers(game));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("dies", true, 4)]
    [InlineData("dies", false, 1)]
    public void Arcbound_Condor_enters_with_three_counters_and_leaves_them(string _, bool yes, int counters)
    {
        var game = Open("Golem", yes: yes);
        var golem = Put(game, Artificial("Golem"), P0);
        Count(game, golem, "+1/+1", 1);
        Mine(game);
        var it = Play(game, "Arcbound Condor", "{2}{B}{B}");
        Assert.Equal(("3/3", true, 0), (PT(game, it), Has(game, it, "Flying"), Offers(game)));
        Dies(game, it);
        Assert.Equal(("1-1 Golem", counters), (Offer(game), Counters(game, golem)));
    }

    [Fact]
    public void Spectral_Binding_is_cast_from_the_graveyard_and_exiled_after()
    {
        var game = Open("Foe");
        var foe = Foe(game, power: 3);
        var it = As(game, Buried(game, Named("Binding Geist // Spectral Binding")), "with disturb", "{1}{U}");
        Assert.Equal((Zone.Battlefield, foe, "1/2"), (In(game, it), game.State.Object(it).AttachedTo.Value, PT(game, foe)));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "3/2"), (In(game, it), PT(game, foe)));
    }

    /// <summary>Mutates a card onto a Beast of yours.</summary>
    static ObjectId Mutates(Game game, string name, string mana, string onto = "Host")
    {
        var host = Mine(game, onto, type: "Beast");
        As(game, Held(game, Named(name)), "with mutate", mana);
        return host;
    }

    [Fact]
    public void Zagoth_Mamba_weakens_a_creature_of_theirs_as_it_mutates()
    {
        var game = Open("Zagoth Mamba|Foe");
        var foe = Foe(game, power: 3, toughness: 3);
        Foe(game, "Other");
        var it = Play(game, "Zagoth Mamba", "{B}");
        Assert.Equal((0, "1/1 Black Creature Nightmare Snake"), (Offers(game), Looks(game, it)));
        As(game, Held(game, Named("Regal Leosaur")), "with mutate", "{1}{R}{W}");
        Assert.Equal(("1-1 Foe|Other", "1/1"), (Offer(game), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Regal_Leosaur_mutating_strengthens_your_others()
    {
        var game = Open("Host");
        Mine(game);
        Foe(game);
        var host = Mutates(game, "Regal Leosaur", "{1}{R}{W}");
        Mine(game, "Late");
        Assert.Equal(("2/2", "Foe 2/2, Late 2/2, Mine 4/3"), (PT(game, host), string.Join(", ", Creatures(game).Where(x => x.Id != host).Select(x => $"{x.Card.Name} {PT(game, x.Id)}"))));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, game.Find("Mine").Id));
        Next(game, P0);
        Assert.Equal("2/2 White Red Creature Cat Dinosaur", Looks(game, Play(game, "Regal Leosaur", "{R}{W}")));
        Assert.Equal("2/2", PT(game, game.Find("Mine").Id));
    }

    [Theory]
    [InlineData("Foe", "0/2")]
    [InlineData("Cart", "1/5")]
    public void Howlers_Heavy_cycled_weakens_a_creature_or_Vehicle_of_theirs(string target, string size)
    {
        var game = Open(target);
        Mine(game);
        Put(game, Vehicle("Car", 4, 5), P0);
        Put(game, Vehicle("Cart", 4, 5), P1);
        Foe(game);
        Arrives(game, Relic, P1);
        Cycle(game, "Howler's Heavy", "{1}{U}");
        var id = game.Find(target).Id;
        string Size() => $"{Math.Max(0, Now(game, id).Power)}/{Now(game, id).Toughness}";
        Assert.Equal(("1-1 Cart|Foe", size), (Offer(game), Size()));
        Next(game, P1);
        Assert.Equal(target == "Foe" ? "2/2" : "4/5", Size());
        Next(game, P0);
        Assert.Equal("3/4", PT(game, Play(game, "Howler's Heavy", "{3}{U}")));
        Assert.Equal(1, Offers(game));
    }

    [Theory]
    [InlineData("Foe", "1/3")]
    [InlineData("", "3/3")]
    public void Nebelgast_Intruder_weakens_up_to_one_of_theirs_at_instant_speed(string wants, string size)
    {
        var game = Open(wants, few: true);
        Mine(game);
        var foe = Foe(game, power: 3, toughness: 3);
        Next(game, P1);
        var it = Play(game, "Nebelgast Intruder", "{2}{U}");
        Assert.Equal(("0-1 Foe", size, true), (Offer(game), PT(game, foe), Has(game, it, "Flying")));
        Next(game, P0);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Silumgar_the_Drifting_Death_weakens_theirs_for_each_Dragon_attacking()
    {
        var game = Start();
        var (dragon, mine, foe) = (Mine(game, "Dragon", type: "Dragon"), Mine(game), Foe(game, power: 4, toughness: 4, type: "Dragon"));
        var it = Play(game, "Silumgar, the Drifting Death", "{4}{U}{B}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Hexproof")));
        Swing(game, it, dragon, mine);
        Foe(game, "Late");
        Assert.Equal("Dragon 2/2, Foe 2/2, Late 2/2, Mine 2/2, Silumgar, the Drifting Death 3/7", Sizes(game));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("Dragon 2/2, Foe 4/4, Late 2/2, Mine 2/2, Silumgar, the Drifting Death 3/7", Sizes(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hamlet_Captain_strengthens_your_other_Humans_attacking_or_blocking(bool blocks)
    {
        var game = Start();
        Mine(game, "Human", type: "Human");
        Mine(game);
        var foe = Foe(game, type: "Human");
        var it = Play(game, "Hamlet Captain", "{1}{G}");
        if (blocks) Next(game, P1);
        ObjectId[] attackers = [blocks ? foe : it];
        Swing(game, attackers);
        if (blocks)
        {
            Assert.Equal("Foe 2/2, Hamlet Captain 2/2, Human 2/2, Mine 2/2", Sizes(game));
            Combat(game, Step.DeclareBlockers, attackers, (it, foe));
        }
        Mine(game, "Late", type: "Human");
        Assert.Equal("Foe 2/2, Hamlet Captain 2/2, Human 3/3, Late 2/2, Mine 2/2", Sizes(game));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Hamlet Captain 2/2, Human 2/2, Late 2/2, Mine 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("Belle of the Brawl", "{2}{B}", "Knight", "Menace", "3/2", "3/2", "3/2", "2/2")]
    [InlineData("Zhang He, Wei General", "{3}{B}{B}", "Soldier", "Horsemanship", "4/2", "4/2", "3/2", "3/2")]
    [InlineData("Dauntless Veteran", "{1}{W}{W}", "Soldier", "", "2/2", "3/3", "3/3", "3/3")]
    [InlineData("Goblin General", "{1}{R}{R}", "Goblin", "", "1/1", "2/2", "3/3", "2/2")]
    public void It_strengthens_yours_as_it_attacks(string name, string mana, string type, string keyword, string before, string own, string kin, string other)
    {
        var game = Start();
        var (fellow, mine, foe) = (Mine(game, "Kin", type: type), Mine(game), Foe(game, type: type));
        var it = Play(game, name, mana);
        if (keyword != "") Assert.Equal(name, With(game, keyword));
        Assert.Equal(before, PT(game, it));
        Swing(game, it);
        var late = Mine(game, "Late", type: type);
        Assert.Equal((own, kin, other, "2/2", "2/2"), (PT(game, it), PT(game, fellow), PT(game, mine), PT(game, foe), PT(game, late)));
        Next(game, P1);
        Assert.Equal((before, "2/2", "2/2"), (PT(game, it), PT(game, fellow), PT(game, mine)));
    }

    [Fact]
    public void Drogskol_Shieldmate_toughens_your_others_at_instant_speed()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Next(game, P1);
        Play(game, "Drogskol Shieldmate", "{2}{W}");
        Mine(game, "Late");
        Assert.Equal("Drogskol Shieldmate 2/3, Foe 2/2, Late 2/2, Mine 2/3", Sizes(game));
        Next(game, P0);
        Assert.Equal("Drogskol Shieldmate 2/3, Foe 2/2, Late 2/2, Mine 2/2", Sizes(game));
    }

    [Fact]
    public void Vinebred_Brawler_must_be_blocked_and_strengthens_another_Elf()
    {
        var game = Open("Foe|Mine|Elf");
        Mine(game, "Elf", type: "Elf");
        Mine(game);
        var foe = Foe(game, toughness: 9, type: "Elf");
        var it = Play(game, "Vinebred Brawler", "{2}{G}");
        Swing(game, it);
        Assert.Equal(("1-1 Elf", "Elf 4/3, Foe 2/9, Mine 2/2, Vinebred Brawler 4/2"), (Offer(game), Sizes(game)));
        Finish(game, [it]);
        Assert.Equal((20, 4), (Life(game, P1), Damage(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, game.Find("Elf").Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tributary_Vaulter_strengthens_another_Merfolk_as_it_is_tapped(bool attacks)
    {
        var game = Open("Foe|Mine|Fish");
        var fish = Mine(game, "Fish", type: "Merfolk");
        Mine(game);
        Foe(game, type: "Merfolk");
        var it = Play(game, "Tributary Vaulter", "{2}{W}");
        Assert.Equal((true, 0), (Has(game, it, "Flying"), Offers(game)));
        if (attacks) Swing(game, it);
        else
        {
            game.Emit(new Tapped(it));
            Settle(game);
        }
        Assert.Equal(("1-1 Fish", "4/2"), (Offer(game), PT(game, fish)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, fish));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Efreet_Weaponmaster_strengthens_another_entering_or_turned_face_up(bool faceDown)
    {
        var game = Open("Foe|Mine");
        Mine(game);
        Foe(game);
        if (faceDown)
        {
            var it = FaceDown(game, "Efreet Weaponmaster");
            Assert.Equal(0, Offers(game));
            FaceUp(game, it, "{2}{U}{R}{W}");
        }
        else Play(game, "Efreet Weaponmaster", "{3}{U}{R}{W}");
        Assert.Equal(("1-1 Mine", "Efreet Weaponmaster 4/3, Foe 2/2, Mine 5/2", "Efreet Weaponmaster"), (Offer(game), Sizes(game), With(game, "FirstStrike")));
        Next(game, P1);
        Assert.Equal("Efreet Weaponmaster 4/3, Foe 2/2, Mine 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("Mine", "4/4")]
    [InlineData("Car", "6/7")]
    public void Fang_Guardian_strengthens_another_creature_or_Vehicle_at_instant_speed(string target, string size)
    {
        var game = Open(target);
        Mine(game);
        Foe(game);
        Put(game, Vehicle("Car", 4, 5), P0);
        Put(game, Vehicle("Cart", 4, 5), P1);
        Next(game, P1);
        Play(game, "Fang Guardian", "{3}{G}");
        Assert.Equal(("1-1 Car|Mine", size), (Offer(game), PT(game, game.Find(target).Id)));
        Next(game, P0);
        Assert.Equal(target == "Mine" ? "2/2" : "4/5", PT(game, game.Find(target).Id));
    }

    [Fact]
    public void Haradrim_Spearmaster_strengthens_another_each_combat_of_yours()
    {
        var game = Open("Foe|Mine");
        var mine = Mine(game);
        Foe(game);
        Assert.True(Has(game, Play(game, "Haradrim Spearmaster", "{2}{R}"), "Reach"));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("1-1 Mine", "3/2"), (Offer(game), PT(game, mine)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, "2/2"), (Offers(game), PT(game, mine)));
    }

    [Theory]
    [InlineData(true, "Foe 2/2, Mine 3/2, Trueheart Twins 5/4")]
    [InlineData(false, "Foe 2/2, Mine 2/2, Trueheart Twins 4/4")]
    public void Trueheart_Twins_exerted_strengthen_yours(bool exerted, string sizes)
    {
        var game = Start(new Do(yes: exerted));
        Mine(game);
        Foe(game);
        var it = Play(game, "Trueheart Twins", "{4}{R}");
        Swing(game, it);
        Assert.Equal(sizes, Sizes(game));
        Finish(game, [it]);
        Turn(game, P1);
        Assert.Equal("Foe 2/2, Mine 2/2, Trueheart Twins 4/4", Sizes(game));
        Turn(game, P0);
        Assert.Equal(exerted, Tapped(game, it));
    }

    [Fact]
    public void Trueheart_Twins_see_any_creature_of_yours_exerted()
    {
        var game = Start();
        Enter(game, "Trueheart Twins");
        Pay(game, Enter(game, "Basri, Tomorrow's Champion"), "{W}{T}");
        // (Exerting is a cost: what it triggers resolves before there is a Cat.)
        Assert.Equal("Basri, Tomorrow's Champion 3/1, Cat 1/1, Trueheart Twins 5/4", Sizes(game));
    }

    [Fact]
    public void Kolaghan_the_Storms_Fury_strengthens_yours_for_each_Dragon_attacking()
    {
        var game = Start();
        var (dragon, mine, foe) = (Mine(game, "Dragon", type: "Dragon"), Mine(game), Foe(game, type: "Dragon"));
        var it = Play(game, "Kolaghan, the Storm's Fury", "{3}{B}{R}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        Swing(game, it, dragon, mine);
        Mine(game, "Late");
        Assert.Equal("Dragon 4/2, Foe 2/2, Kolaghan, the Storm's Fury 6/5, Late 2/2, Mine 4/2", Sizes(game));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal("Dragon 2/2, Foe 2/2, Kolaghan, the Storm's Fury 4/5, Late 2/2, Mine 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("Kolaghan, the Storm's Fury", "{3}{B}{R}", 15)]
    [InlineData("Treetop Ambusher", "{1}{G}", 17)]
    public void Dashed_it_attacks_at_once_and_returns_to_the_hand(string name, string dash, int life)
    {
        var game = Start(new Do(name));
        var it = As(game, Held(game, Named(name)), "with dash", dash);
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it]);
        Assert.Equal((life, Zone.Battlefield), (Life(game, P1), In(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Goldnight Commander", "{3}{W}", "Bear", "Goldnight Commander 3/3, Mine 3/3, New 3/3", "Goldnight Commander 2/2, Mine 2/2")]
    [InlineData("Valor in Akros", "{3}{W}", "Bear", "Mine 3/3, New 3/3", "Mine 2/2")]
    [InlineData("Erkenbrand, Lord of Westfold", "{3}{R}", "Human", "Erkenbrand, Lord of Westfold 5/3, Mine 4/2, New 3/2", "Erkenbrand, Lord of Westfold 4/3, Mine 3/2")]
    public void It_strengthens_yours_as_another_enters(string name, string mana, string type, string after, string before)
    {
        var game = Start();
        Mine(game);
        var foe = Foe(game);
        Play(game, name, mana);
        string Yours() => string.Join(", ", Creatures(game).Where(x => x.Controller == P0).Select(x => $"{x.Card.Name} {PT(game, x.Id)}"));
        Arrives(game, Creature("Theirs", type: type), P1);
        if (type == "Human") Arrives(game, Bear with { Name = "Other" }, P1);
        Assert.Equal(before, Yours());
        Cast(game, Creature("New", type: type));
        Assert.Equal((after, "2/2"), (Yours(), PT(game, foe)));
        Arrives(game, Relic);
        Assert.Equal(after, Yours());
        Next(game, P1);
        Assert.Equal("2/2 2/2", $"{PT(game, game.Find("Mine").Id)} {PT(game, game.Find("New").Id)}");
    }

    [Fact]
    public void Erkenbrand_Lord_of_Westfold_leaves_what_is_no_Human_alone()
    {
        var game = Start();
        var it = Enter(game, "Erkenbrand, Lord of Westfold");
        Assert.Equal("4/3", PT(game, it));
        Arrives(game, Bear);
        Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData("Ampryn Tactician", "{2}{W}{W}", "Ampryn Tactician 4/4, Foe 2/2, Late 2/2, Mine 3/3", "Ampryn Tactician 3/3, Foe 2/2, Late 2/2, Mine 2/2")]
    [InlineData("Spirit of the Hunt", "{1}{G}{G}", "Both 2/5, Foe 2/2, Late 2/2, Mine 2/2, Spirit of the Hunt 3/3, Werewolf 2/5", "Both 2/2, Foe 2/2, Late 2/2, Mine 2/2, Spirit of the Hunt 3/3, Werewolf 2/2")]
    public void It_strengthens_yours_as_it_enters(string name, string mana, string sizes, string after)
    {
        var game = Start();
        var hunt = name == "Spirit of the Hunt";
        Mine(game);
        Foe(game, type: "Wolf");
        if (hunt)
        {
            Put(game, Creature("Both") with { Subtypes = ["Wolf", "Werewolf"] }, P0);
            Mine(game, "Werewolf", type: "Werewolf");
            Next(game, P1);
        }
        Play(game, name, mana);
        Mine(game, "Late", type: "Wolf");
        Assert.Equal(sizes, Sizes(game));
        Next(game, hunt ? P0 : P1);
        Assert.Equal(after, Sizes(game));
    }

    [Theory]
    [InlineData("Defender of the Order", "{W}{W}", "{3}{W}", "Bear", "Defender of the Order 2/6, Foe 2/2, Late 2/2, Mine 2/4", "Defender of the Order 2/4, Foe 2/2, Late 2/2, Mine 2/2")]
    [InlineData("Bloodstoke Howler", "{6}{R}", "{5}{R}", "Beast", "Bloodstoke Howler 6/4, Foe 2/2, Late 2/2, Mine 5/2", "Bloodstoke Howler 3/4, Foe 2/2, Late 2/2, Mine 2/2")]
    public void Turned_face_up_it_strengthens_yours(string name, string morph, string cost, string type, string sizes, string after)
    {
        var game = Start();
        Mine(game, type: type);
        Foe(game, type: type);
        var it = FaceDown(game, name);
        var bear = name == "Bloodstoke Howler" ? Mine(game, "Zed") : default;
        FaceUp(game, it, morph);
        Mine(game, "Late", type: type);
        if (bear != default)
        {
            Assert.Equal("2/2", PT(game, bear));
            game.MoveToZone(bear, Zone.Exile);
        }
        Assert.Equal(sizes, Sizes(game));
        Next(game, P1);
        Assert.Equal(after, Sizes(game));
        Next(game, P0);
        var mine = game.Find("Mine").Id;
        Play(game, name, cost);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Master_of_Barbs_strengthens_yours_for_noncombat_damage_to_the_opponent()
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Master of Barbs", "{1}{R}");
        Assert.True(Has(game, it, "Menace"));
        Hit(game, mine, P1, 1);
        Hit(game, mine, P0, 1, combat: false);
        Assert.Equal("Foe 2/2, Master of Barbs 2/1, Mine 2/2", Sizes(game));
        Hit(game, mine, P1, 3, combat: false);
        Assert.Equal("Foe 2/2, Master of Barbs 3/1, Mine 3/2", Sizes(game));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Master of Barbs 2/1, Mine 2/2", Sizes(game));
    }

    [Fact]
    public void Zhao_Ruthless_Admiral_firebends_and_strengthens_yours_as_you_sacrifice_another_permanent()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = Play(game, "Zhao, Ruthless Admiral", "{2}{B}{R}");
        Swing(game, it);
        Assert.Equal((2, 2), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
        Sacrifices(game, Put(game, Relic, P1), P1);
        Dies(game, Mine(game, "Dead"));
        Assert.Equal("Foe 2/2, Mine 2/2, Zhao, Ruthless Admiral 3/4", Sizes(game));
        Sacrifices(game, Put(game, Relic, P0));
        Assert.Equal("Foe 2/2, Mine 3/2, Zhao, Ruthless Admiral 4/4", Sizes(game));
        Sacrifices(game, it);
        Assert.Equal("Foe 2/2, Mine 3/2", Sizes(game));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Mine 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("Opt")]
    [InlineData("Consider")]
    public void Prudent_Fateseer_strengthens_yours_once_a_turn_as_you_scry_or_surveil(string spell)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = Play(game, "Prudent Fateseer // Peer Review", "{1}{W}{U}");
        Assert.True(Game.IsPrepared(game.State.Object(it)));
        Cast(game, spell, P1);
        Assert.Equal("1/4", PT(game, it));
        Cast(game, spell);
        Assert.Equal(("2/4", "3/2", "2/2"), (PT(game, it), PT(game, game.Find("Mine").Id), PT(game, game.Find("Foe").Id)));
        Cast(game, spell);
        Assert.Equal("2/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("1/4", PT(game, it));
        Cast(game, spell);
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Peer_Review_makes_a_Cadet_and_surveils_for_its_Fateseer()
    {
        var game = Start(new Do(number: 1));
        var it = Enter(game, "Prudent Fateseer // Peer Review");
        As(game, it, "a copy of its spell", "{2}{W}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Cadet", "3/2 Colorless Creature Soldier Wizard", "2/4", false), (token.Card.Name, Looks(game, token.Id), PT(game, it), Game.IsPrepared(game.State.Object(it))));
        Assert.Single(game.Log.OfType<Scryed>(), x => x.Surveil && x.Player == P0);
    }

    [Theory]
    [InlineData("Soulblade Djinn", "{3}{U}{U}", "Artifact", "5/4", "3/3", "3/3")]
    [InlineData("Adeliz, the Cinder Wind", "{1}{U}{R}", "Sorcery", "3/3", "3/3", "2/2")]
    public void It_strengthens_yours_for_a_spell(string name, string mana, string kind, string own, string wizard, string other)
    {
        var game = Start();
        var djinn = name == "Soulblade Djinn";
        var (mage, mine, foe) = (Mine(game, "Mage", type: "Wizard"), Mine(game), Foe(game, type: "Wizard"));
        var it = Play(game, name, mana);
        Assert.Equal((true, !djinn), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        string All() => string.Join(" ", new[] { it, mage, mine, foe }.Select(x => PT(game, x)));
        var before = All();
        Cast(game, Bear);
        Cast(game, Trick, P1);
        if (!djinn) Cast(game, Relic);
        Assert.Equal(before, All());
        Cast(game, Thing("Spell", "{1}", kind));
        var late = Mine(game, "Late", type: "Wizard");
        Assert.Equal(($"{own} {wizard} {other} 2/2", "2/2"), (All(), PT(game, late)));
        Next(game, P1);
        Assert.Equal(before, All());
    }

    [Fact]
    public void Tsagan_Raider_Warlord_strengthens_yours_for_each_that_strikes_first_or_twice()
    {
        var game = Start();
        Mine(game);
        var striker = Put(game, "Ghost Hounds");
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(striker, 0, 0, ["FirstStrike", "DoubleStrike"], game.State.Turn)));
        Foe(game);
        var it = Play(game, "Tsagan, Raider Warlord", "{R}{W}{B}");
        Assert.Equal((1, true), (game.P0().Speed, Has(game, it, "DoubleStrike")));
        Swing(game, it);
        Assert.Equal("Foe 2/2, Ghost Hounds 3/1, Mine 4/2, Tsagan, Raider Warlord 3/4", Sizes(game));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Ghost Hounds 1/1, Mine 2/2, Tsagan, Raider Warlord 1/4", Sizes(game));
    }

    [Fact]
    public void Tsagan_Raider_Warlord_at_max_speed_has_deathtouch_and_the_others_strike_first()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = Enter(game, "Tsagan, Raider Warlord");
        Speed(game, 3);
        Assert.Equal(("", ""), (With(game, "Deathtouch"), With(game, "FirstStrike")));
        Speed(game, 4);
        Assert.Equal(("Tsagan, Raider Warlord", "Mine"), (With(game, "Deathtouch"), With(game, "FirstStrike")));
        Swing(game, it);
        Assert.Equal("Foe 2/2, Mine 4/2, Tsagan, Raider Warlord 3/4", Sizes(game));
    }

    [Theory]
    [InlineData("{R}{R}{R}", 1)]
    [InlineData("{R}{R}{W}{U}", 3)]
    [InlineData("{W}{U}{B}{R}{G}", 5)]
    public void Magmablood_Archaic_converges(string mana, int counters)
    {
        var game = Start();
        var it = Held(game, Named("Magmablood Archaic"));
        Assert.True(Castable(game, it, mana));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((counters, $"{2 + counters}/{2 + counters}", true, true), (Counters(game, it), PT(game, it), Has(game, it, "Reach"), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("Divination", "{U}{R}{G}", 3)]
    [InlineData("Divination", "{U}{2}", 1)]
    [InlineData("Shock", "{R}", 1)]
    [InlineData("Ornithopter", "", 0)]
    public void Magmablood_Archaic_strengthens_yours_for_each_color_spent_on_an_instant_or_sorcery(string spell, string mana, int more)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Magmablood Archaic", "{R}{R}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, Trick, P1);
        As(game, Held(game, Named(spell)), null, mana == "{U}{R}{G}" ? "{U}{1}{1}" : mana, settle: false, pool: mana);
        Settle(game);
        Assert.Equal(($"{2 + more}/2", $"{3 + more}/3", "2/2"), (PT(game, mine), PT(game, it), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/2", "3/3"), (PT(game, mine), PT(game, it)));
    }

    [Theory]
    [InlineData("Treetop Ambusher", "{1}{G}", "Mine", "Foe 2/2, Mine 3/3, Treetop Ambusher 2/1")]
    [InlineData("Treetop Ambusher", "{1}{G}", "Treetop Ambusher", "Foe 2/2, Mine 2/2, Treetop Ambusher 3/2")]
    [InlineData("Burrenton Shield-Bearers", "{4}{W}", "Foe", "Burrenton Shield-Bearers 3/3, Foe 2/5, Mine 2/2")]
    public void It_strengthens_a_creature_as_it_attacks(string name, string mana, string target, string sizes)
    {
        var game = Open(target);
        Mine(game);
        Foe(game);
        var it = Play(game, name, mana);
        var before = Sizes(game);
        Swing(game, it);
        Assert.Equal((name == "Treetop Ambusher" ? "1-1 Mine|Treetop Ambusher" : "1-1 Burrenton Shield-Bearers|Foe|Mine", sizes), (Offer(game), Sizes(game)));
        Next(game, P1);
        Assert.Equal(before, Sizes(game));
    }

    [Fact]
    public void Neighborhood_Guardian_strengthens_a_creature_of_yours_for_another_small_one()
    {
        var game = Open("Foe|Mine");
        Mine(game);
        Foe(game);
        Play(game, "Neighborhood Guardian", "{1}{W}");
        Arrives(game, Creature("Theirs"), P1);
        Arrives(game, Creature("Big", 3, 1));
        Assert.Equal(0, Offers(game));
        Cast(game, Creature("New"));
        Assert.Equal(("1-1 Big|Mine|Neighborhood Guardian|New", "3/3"), (Offer(game), PT(game, game.Find("Mine").Id)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, game.Find("Mine").Id));
    }

    [Theory]
    [InlineData("Haazda Officer", "{2}{W}", "1-1 Flier|Haazda Officer|Mine", "Mine", "3/3")]
    [InlineData("Spire Mangler", "{2}{B}", "1-1 Flier|Spire Mangler", "Flier", "4/2")]
    public void It_strengthens_a_creature_of_yours_as_it_enters(string name, string mana, string offer, string target, string size)
    {
        var game = Open("Foe|" + target);
        Mine(game);
        Put(game, Flier("Flier"), P0);
        Put(game, Flier("Foe"), P1);
        var mangler = name == "Spire Mangler";
        if (mangler) Next(game, P1);
        var it = Play(game, name, mana);
        Assert.Equal((offer, size, mangler), (Offer(game), PT(game, game.Find(target).Id), Has(game, it, "Flying")));
        Next(game, mangler ? P0 : P1);
        Assert.Equal("2/2", PT(game, game.Find(target).Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Gary_Clone_brings_a_squad_that_grows_as_one_attacks(int squad)
    {
        var game = Start(new Do(number: squad));
        Mine(game);
        Put(game, "Gary Clone", P1);
        var it = Held(game, Named("Gary Clone"));
        Pool(game, $"{{1}}{{W}}{(squad > 0 ? $"{{{2 * squad}}}" : "")}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Last(x => x.Card == it), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((squad, 0), (Tokens(game).Count(x => x.Card.Name == "Gary Clone" && PT(game, x.Id) == "1/3"), game.P0().Pool.Total));
        Swing(game, it);
        Assert.Equal(string.Concat(Enumerable.Repeat("2/3 ", squad + 1)) + "1/3 2/2", string.Join(" ", game.State.Battlefield.Where(x => x.Card.Name == "Gary Clone").OrderBy(x => x.Controller.Value).Select(x => PT(game, x.Id))) + " " + PT(game, game.Find("Mine").Id));
        Next(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Weldfast_Engineer_strengthens_an_artifact_creature_of_yours_each_combat()
    {
        var game = Open("Mine|Golem");
        var golem = Put(game, Artificial("Golem"), P0);
        Put(game, Artificial("Theirs"), P1);
        Mine(game);
        Put(game, Relic, P0);
        Play(game, "Weldfast Engineer", "{1}{B}{R}");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("1-1 Golem", "4/2"), (Offer(game), PT(game, golem)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, "2/2"), (Offers(game), PT(game, golem)));
    }

    [Fact]
    public void Boggart_Prankster_strengthens_one_attacking_Goblin_when_you_attack()
    {
        var game = Open("Home|Goblin");
        var (goblin, mine, foe) = (Mine(game, "Goblin", type: "Goblin"), Mine(game), Foe(game, type: "Goblin"));
        Mine(game, "Home", type: "Goblin");
        var it = Play(game, "Boggart Prankster", "{1}{B}");
        Swing(game, goblin, mine, it);
        Assert.Equal((1, "1-1 Boggart Prankster|Goblin", "3/2"), (Offers(game), Offer(game), PT(game, goblin)));
        Next(game, P1);
        Swing(game, foe);
        Assert.Equal((1, "2/2"), (Offers(game), PT(game, goblin)));
    }

    [Fact]
    public void Steel_Plume_Marshal_strengthens_the_other_attacking_fliers()
    {
        var game = Start();
        var (flier, mine) = (Put(game, Flier("Flier"), P0), Mine(game));
        Put(game, Flier("Home"), P0);
        Put(game, Flier("Theirs"), P1);
        var it = Play(game, "Steel-Plume Marshal", "{3}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Swing(game, it, flier, mine);
        Assert.Equal("Flier 4/4, Home 2/2, Mine 2/2, Steel-Plume Marshal 3/3, Theirs 2/2", Sizes(game));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, flier));
    }

    [Fact]
    public void Seedpod_Squire_strengthens_one_of_yours_without_flying()
    {
        var game = Open("Flier|Foe|Mine");
        Put(game, Flier("Flier"), P0);
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Seedpod Squire", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Swing(game, it);
        Assert.Equal(("1-1 Mine", "3/3"), (Offer(game), PT(game, mine)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(0, "Home 2/2, Jurin, Leading the Charge 4/6, Mine 2/2")]
    [InlineData(2, "Foe 2/2, Foe 2/2, Home 2/2, Jurin, Leading the Charge 6/6, Mine 4/2")]
    public void Jurin_Leading_the_Charge_strengthens_the_attackers_for_each_of_their_creatures(int foes, string sizes)
    {
        var game = Start();
        var mine = Mine(game);
        Mine(game, "Home");
        ObjectId[] them = [.. Enumerable.Range(0, foes).Select(_ => Foe(game))];
        Put(game, Relic, P1);
        var it = Play(game, "Jurin, Leading the Charge", "{4}{R}{R}");
        Assert.True(Has(game, it, "Haste"));
        Swing(game, it, mine);
        Assert.Equal(sizes, Sizes(game));
        Finish(game, [it, mine]);
        Assert.Equal(foes == 0 ? 14 : 16, Life(game, P1));
        Next(game, P1);
        Assert.Equal(("4/6", "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData("Fodder", true, "Foe 1/1, Late 2/2, Mine 2/2, Minister of Pain 2/3")]
    [InlineData("Minister of Pain", true, "Fodder 2/2, Foe 1/1, Late 2/2, Mine 2/2")]
    [InlineData("Fodder", false, "Fodder 2/2, Foe 2/2, Late 2/2, Mine 2/2, Minister of Pain 2/3")]
    public void Minister_of_Pain_exploits_a_creature_and_weakens_theirs(string fodder, bool yes, string sizes)
    {
        var game = Start(new Do(yes ? fodder : "", yes: yes, few: !yes));
        Mine(game);
        Mine(game, "Fodder");
        var foe = Foe(game);
        Play(game, "Minister of Pain", "{2}{B}");
        Foe(game, "Late");
        Assert.Equal(sizes, Sizes(game));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Deaths_Head_Buzzard_dying_weakens_all()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var small = Foe(game, "Small", 1, 1);
        var it = Play(game, "Death's-Head Buzzard", "{1}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Mine(game, "Late");
        Assert.Equal(("Foe 1/1, Late 2/2, Mine 1/1", Zone.Graveyard), (Sizes(game), In(game, small)));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Late 2/2, Mine 2/2", Sizes(game));
    }

    [Theory]
    [InlineData("dies")]
    [InlineData("returns")]
    [InlineData("evoked")]
    public void Night_Incarnate_leaving_weakens_all(string how)
    {
        var game = Start();
        Mine(game, power: 5, toughness: 5);
        Foe(game, power: 4, toughness: 4);
        var small = Foe(game, "Small", 3, 3);
        if (how == "evoked") Assert.Equal(Zone.Graveyard, In(game, As(game, Held(game, Named("Night Incarnate")), "with evoke", "{3}{B}")));
        else
        {
            var it = Play(game, "Night Incarnate", "{4}{B}");
            Assert.Equal((true, "3/4", "3/3"), (Has(game, it, "Deathtouch"), PT(game, it), PT(game, small)));
            game.MoveToZone(it, how == "dies" ? Zone.Graveyard : Zone.Hand);
            Settle(game);
        }
        Assert.Equal(("Foe 1/1, Mine 2/2", Zone.Graveyard), (Sizes(game), In(game, small)));
        Next(game, P1);
        Assert.Equal("Foe 4/4, Mine 5/5", Sizes(game));
    }

    [Fact]
    public void Decree_of_Pain_destroys_all_creatures_even_regenerating_and_draws_for_each()
    {
        var game = Start();
        Mine(game);
        var (foe, bones, rock) = (Foe(game), Put(game, "Drudge Skeletons", P1), Put(game, "Darksteel Myr", P1));
        Use(game, bones, by: P1);
        Play(game, "Decree of Pain", "{6}{B}{B}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 3, 0), (Zones(game, foe, bones, rock), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Decree_of_Pain_cycled_weakens_all()
    {
        var game = Start();
        Mine(game, power: 4, toughness: 4);
        var (_, small) = (Foe(game, power: 3, toughness: 3), Foe(game, "Small"));
        Cycle(game, "Decree of Pain", "{3}{B}{B}");
        Assert.Equal(("Foe 1/1, Mine 2/2", Zone.Graveyard), (Sizes(game), In(game, small)));
        Next(game, P1);
        Assert.Equal("Foe 3/3, Mine 4/4", Sizes(game));
    }

    [Fact]
    public void Disease_Carriers_dying_weaken_a_creature()
    {
        var game = Open("Mine");
        Mine(game, power: 4, toughness: 4);
        Foe(game);
        Dies(game, Play(game, "Disease Carriers", "{2}{B}{B}"));
        Assert.Equal(("1-1 Foe|Mine", "Foe 2/2, Mine 2/2"), (Offer(game), Sizes(game)));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Mine 4/4", Sizes(game));
    }

    [Theory]
    [InlineData("Boltwing Marauder", "{3}{B}{R}", "Flying", 0)]
    [InlineData("Fallaji Vanguard", "{2}{R}{W}", "FirstStrike", 1)]
    public void It_strengthens_a_creature_as_another_of_yours_enters(string name, string mana, string keyword, int first)
    {
        var game = Open("Foe");
        var foe = Foe(game);
        var it = Play(game, name, mana);
        Assert.Equal((true, first, $"{2 + 2 * first}/2"), (Has(game, it, keyword), Offers(game), PT(game, foe)));
        Arrives(game, Creature("Theirs"), P1);
        Arrives(game, Relic);
        Assert.Equal(first, Offers(game));
        Cast(game, Creature("New"));
        Assert.Equal(($"1-1 {name}|Foe|New|Theirs", $"{4 + 2 * first}/2"), (Offer(game), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    /// <summary>Player 0's creatures attack, each what is named for it.</summary>
    static void Attack(Game game, params (ObjectId Attacker, TargetRef At)[] attacks)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attacks.Select(x => x.Attacker)], attacks.ToImmutableDictionary(x => x.Attacker, x => x.At)));
        Settle(game);
    }

    [Theory]
    [InlineData("Frontier Warmonger", "Menace", "Mine")]
    [InlineData("Soulblade Corrupter", "Deathtouch", "Soulblade Corrupter")]
    [InlineData("Skyboon Evangelist", "Flying", "Skyboon Evangelist")]
    public void Of_these_only_the_Warmonger_counts_an_attack_on_a_planeswalker(string name, string keyword, string who)
    {
        var game = Start(new Do(few: true));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Enter(game, name);
        var walker = Put(game, "Chandra, Torch of Defiance", P1);
        Attack(game, (mine, TargetRef.Of(walker)));
        Assert.Equal(who, With(game, keyword));
    }

    [Fact]
    public void Jurin_Leading_the_Charge_leaves_what_attacks_a_planeswalker_as_it_is()
    {
        var game = Start();
        var (mine, it) = (Mine(game), Enter(game, "Jurin, Leading the Charge"));
        Foe(game);
        var walker = Put(game, "Chandra, Torch of Defiance", P1);
        Attack(game, (it, TargetRef.Of(P1)), (mine, TargetRef.Of(walker)));
        Assert.Equal("Foe 2/2, Jurin, Leading the Charge 5/6, Mine 2/2", Sizes(game));
    }

    [Fact]
    public void Storm_Windrider_lets_fliers_attack_your_planeswalker()
    {
        var game = Start();
        Enter(game, "Storm, Windrider");
        var (walker, flier) = (Put(game, "Chandra, Torch of Defiance"), Put(game, Flier("Flier"), P1));
        Next(game, P1);
        Swing(game, flier);
        Assert.Equal(TargetRef.Of(walker), game.State.Object(flier).AttackTarget);
    }

    [Fact]
    public void Iroh_Dragon_of_the_West_adds_to_the_firebending_Zhao_has()
    {
        var game = Start();
        Enter(game, "Iroh, Dragon of the West");
        var zhao = Enter(game, "Zhao, Ruthless Admiral");
        Count(game, zhao, "charge", 1);
        Swing(game, zhao);
        Assert.Equal(4, game.P0().Pool.Of(Color.Red));
    }

    [Fact]
    public void Wall_of_Tombstones_keeps_its_counters_over_its_new_toughness()
    {
        var game = Start();
        var it = Enter(game, "Wall of Tombstones");
        Count(game, it, "+1/+1", 1);
        Buried(game, Bear);
        Begin(game, Step.Upkeep);
        Assert.Equal("1/3", PT(game, it));
    }

    [Theory]
    [InlineData("Ancestral Vision", "{U}{U}{U}{U}")]
    [InlineData("Blessed Hippogriff // Tyr's Blessing", "{3}{W}")]
    public void Backdraft_Hellkite_helps_no_card_without_a_mana_cost_and_no_creature_card(string card, string mana)
    {
        var game = Start(new Do("P1"));
        var (it, shock) = (Buried(game, Named(card)), Buried(game, Named("Shock")));
        Swing(game, Enter(game, "Backdraft Hellkite"));
        Combat(game, Step.Main2, []);
        Assert.NotNull(Way(game, shock, "with flashback", "{R}"));
        Assert.Null(Way(game, it, "with flashback", mana));
    }

    [Theory]
    [InlineData("P1", 1)]
    [InlineData("P0", 0)]
    public void Rattleback_Apothecary_holds_it_a_crime_to_target_the_opponent(string target, int crimes)
    {
        var game = Open(target);
        Enter(game, "Rattleback Apothecary");
        Cast(game, "Shock");
        Assert.Equal(1 + crimes, Offers(game));
    }

    [Fact]
    public void Rhys_the_Evermore_takes_counters_of_every_kind()
    {
        var game = Open("Mine");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "charge", 1);
        Use(game, Enter(game, "Rhys, the Evermore"));
        Assert.Equal((0, 0), (Counters(game, mine), Counters(game, mine, "charge")));
    }
}
