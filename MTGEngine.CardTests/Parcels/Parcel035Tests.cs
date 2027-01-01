namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 035: spells that forbid attacks and blocks for a turn, promise gifts, and ask as they resolve what you control, what the other player has or what has happened this turn.</summary>
public sealed class Parcel035Tests : CardPlay
{
    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Aura(string name = "Aurora", string cost = "{2}{W}") => Thing(name, cost, "Enchantment");

    static CardDefinition Walker(string name = "Walker", string type = "", string cost = "{3}", int loyalty = 6) => Thing(name, cost, "Planeswalker") with { Subtypes = [.. type.Split(' ', StringSplitOptions.RemoveEmptyEntries)], Loyalty = loyalty };

    /// <summary>An instant that does nothing, to be cast at any time.</summary>
    static CardDefinition Spark(string name = "Spark", string cost = "{1}") => Thing(name, cost, "Instant") with { Colors = [.. ManaCost.Parse(cost).Colored.Keys] };

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    /// <summary>Lands that are tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? who = null)
    {
        ObjectId[] lands = [.. Enumerable.Range(0, count).Select(_ => Put(game, name, who))];
        foreach (var land in lands) game.Emit(new Tapped(land));
        return lands;
    }

    /// <summary>Puts these on top of a library, the first of them topmost.</summary>
    static ObjectId[] Stack(Game game, PlayerId who, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, who)).ToList().AsEnumerable().Reverse()];

    static string Sorted(Game game, IEnumerable<ObjectId> ids) => string.Join("|", ids.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    static string InHand(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Hand);

    static string Graveyard(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Graveyard);

    static string Board(Game game, PlayerId? of = null) => Sorted(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    static bool Shuffled(Game game) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P0 && x.EffectOf is not null);

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    static void At(Game game, PlayerId who, int life) => game.Emit(new LifeChanged(who, life - Life(game, who), "set"));

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false) =>
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[(who ?? P0).Value] = new Do(wants, no, number, says, yes, few);

    /// <summary>Answers as another does, and keeps the names of what was offered at each choice among objects.</summary>
    sealed class Noting(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
                Offered.Add(string.Join("|", targets.Candidates.Select(x => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value).Card.Name).Order(StringComparer.Ordinal)));
            return by.Decide(state, decision);
        }
    }

    /// <summary>Divides damage among targets as told.</summary>
    sealed class Dividing(IDecisionMaker by, params (string Name, int Count)[] shares) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseNumber { Prompt: var asked } && shares.FirstOrDefault(x => asked.Contains(x.Name)) is { Name: not null } share ? new DecisionResponse(Number: share.Count) : by.Decide(state, decision);
    }

    /// <summary>Promises the gift or not.</summary>
    static Do Gift(bool promised, string wants = "") => new(wants, promised ? null : "gift");

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps.DefaultIfEmpty(Step.Main1)) Combat(game, step, []);
    }

    /// <summary>A way to cast a card for just this mana: for its mana cost, or "alt" for another cost its text offers, "free", "back", or by a keyword ("with escape").</summary>
    static CastSpell Way(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card
            && (way switch { null => x.Alternative == -1 && !x.Free, "alt" => x.Alternative >= 0, "free" => x.Free, "back" => x.Alternative == Game.BackFaceCast, _ => Game.AlternativeName(x.Alternative) == way }));
    }

    /// <summary>Casts a card so, all the mana being spent; <paramref name="exact"/> also sees that less isn't enough.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool exact = false)
    {
        var who = by ?? P0;
        if (exact)
            foreach (var less in TooLittle(mana)) Assert.Null(Way(game, card, less, way, who));
        var cast = Way(game, card, mana, way, who);
        Assert.NotNull(cast);
        game.Take(cast, who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool exact = false) => Spend(game, Hold(game, Named(card), by), mana, way, by, settle, exact);

    /// <summary>Of these blocks of an attack by these creatures, those the engine allows, by the blockers' names; no damage is dealt.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        var made = string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
        game.Emit(new CombatEnded());
        foreach (var attacker in attackers) game.Emit(new Untapped(attacker));
        return made;
    }

    /// <summary>Whether the engine lets each of them attack now, by name; no damage is dealt.</summary>
    static string Attackers(Game game, params ObjectId[] attackers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, attackers);
        var went = Sorted(game, attackers.Where(x => game.State.Object(x).Attacking));
        game.Emit(new CombatEnded());
        foreach (var attacker in attackers) game.Emit(new Untapped(attacker));
        return went;
    }

    // ---- Who may attack and block ---------------------------------------------------------------------------

    [Theory]
    [InlineData(false, "{1}{W}", "Foe", "Foe|Mine", "20:23")]
    [InlineData(true, "{3}{W}{W}", "Big", "Big|Foe|Mine", "20:24")]
    public void Expel_the_Unworthy_exiles_a_small_creature_or_kicked_any(bool kicked, string mana, string wants, string offered, string lives)
    {
        var notes = new Noting(new Do(wants, kicked ? null : "kicker"));
        var game = Start(notes);
        ObjectId[] all = [Foe(game, cost: "{2}{G}"), Foe(game, name: "Big", cost: "{3}{G}"), Mine(game)];
        Spend(game, "Expel the Unworthy", mana, exact: !kicked);
        Assert.Equal((offered, lives), (notes.Offered[0], Lives(game)));
        Assert.Equal(kicked ? "Battlefield,Exile,Battlefield" : "Exile,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Expel_the_Unworthy_needs_the_kicker_for_a_large_creature_and_rewards_its_controller()
    {
        var game = Start(new Do("Big"));
        var big = Foe(game, name: "Big", cost: "{5}{G}");
        Give(game, big, P0);
        var it = Hold(game, Named("Expel the Unworthy"));
        Assert.Null(Way(game, it, "{1}{W}"));
        Spend(game, it, "{3}{W}{W}");
        Assert.Equal((Zone.Exile, "26:20"), (In(game, big), Lives(game)));
    }

    [Fact]
    public void Dread_Charge_lets_only_black_creatures_block_your_black_ones_this_turn()
    {
        var game = Start();
        var (black, green) = (Mine(game, name: "Black", cost: "{B}"), Mine(game, name: "Green"));
        var (foe, dark) = (Foe(game), Foe(game, name: "Dark", cost: "{B}"));
        Play(game, "Dread Charge", "{3}{B}");
        var late = Mine(game, name: "Late", cost: "{B}");
        Assert.Equal("Dark", Blocks(game, [black, late], (foe, black), (dark, black)));
        Assert.Equal("Dark", Blocks(game, [black, late], (foe, late), (dark, late)));
        Assert.Equal("Foe Dark", Blocks(game, [green], (foe, green), (dark, green)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe", Blocks(game, [black], (foe, black)));
    }

    [Fact]
    public void Squeak_By_sends_a_creature_past_the_strong_and_the_House_Mouse_follows()
    {
        var notes = new Noting(new Do("Mine"));
        var game = Start(notes);
        var (mine, weak, strong) = (Mine(game), Foe(game), Foe(game, 3, 3, "Strong"));
        var it = Hold(game, Named("Cheeky House-Mouse // Squeak By"));
        Spend(game, it, "{W}", "back", exact: true);
        Assert.Equal(("Mine", "3/3", Zone.Exile), (notes.Offered[0], PT(game, mine), In(game, it)));
        Assert.Equal("Foe", Blocks(game, [mine], (weak, mine), (strong, mine)));
        Combat(game, Step.Main2, []);
        Spend(game, it, "{W}", exact: true);
        Assert.Equal((Zone.Battlefield, "2/1 White Creature Mouse"), (In(game, it), Looks(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("2/2", "Strong"), (PT(game, mine), Blocks(game, [mine], (strong, mine))));
    }

    [Theory]
    [InlineData("One|Two", "Quick", "Quick")]
    [InlineData("One", "Quick", "Foe Quick")]
    public void Run_for_Your_Life_gives_one_or_two_haste_and_only_hasty_creatures_block_them(string wants, string one, string two)
    {
        var game = Start(new Do(wants));
        ObjectId[] runners = [Hold(game, Body("One")), Hold(game, Body("Two"))];
        var it = Hold(game, Named("Run for Your Life"));
        foreach (var runner in runners) Spend(game, runner, "{1}{G}");
        var (foe, quick) = (Foe(game), Foe(game, name: "Quick", keywords: "Haste"));
        Assert.Equal("", Attackers(game, runners));
        Spend(game, it, "{U}{R}", exact: true);
        Assert.Equal(wants, Attackers(game, runners));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(one, Blocks(game, runners, (foe, runners[0]), (quick, runners[0])));
        Assert.Equal(two, Blocks(game, runners, (foe, runners[1]), (quick, runners[1])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, "Foe"), (Has(game, runners[0], "Haste"), Blocks(game, runners, (foe, runners[0]))));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Run_for_Your_Life_escapes_for_four_other_cards(int others, bool escapes)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Bury(game, Named("Run for Your Life"));
        var fuel = Enumerable.Range(0, others).Select(_ => Bury(game, Rock())).ToArray();
        if (!escapes)
        {
            Assert.Null(Way(game, it, "{2}{U}{R}", "with escape"));
            return;
        }
        Spend(game, it, "{2}{U}{R}", "with escape", exact: true);
        Assert.Equal((true, "Exile,Exile,Exile,Exile"), (Has(game, mine, "Haste"), Zones(game, fuel)));
    }

    [Fact]
    public void Off_Balance_keeps_a_creature_from_attacking_or_blocking_for_a_turn()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Play(game, "Off Balance", "{W}");
        Assert.Equal("Other", Blocks(game, [mine], (foe, mine), (other, mine)));
        Turn(game, P1);
        Assert.Equal("Foe|Other", Attackers(game, foe, other));
        Play(game, "Off Balance", "{W}");
        Assert.Equal("Other", Attackers(game, foe, other));
        Turn(game, P0);
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
    }

    [Fact]
    public void Festival_is_cast_in_their_upkeep_and_nobody_attacks_that_turn()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Hold(game, Named("Festival"));
        Assert.False(CanCast(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.False(CanCast(game, it));
        Turn(game, P1);
        Assert.False(CanCast(game, it));
        Turn(game, P1, Step.Upkeep);
        Spend(game, it, "{W}", exact: true);
        Combat(game, Step.Main1, []);
        var late = Foe(game, name: "Late");
        Assert.Equal("", Attackers(game, foe, late));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("Foe|Late", Attackers(game, foe, late));
    }

    [Theory]
    [InlineData("{W}", Zone.Graveyard)]
    [InlineData("{3}{W}", Zone.Hand)]
    public void Change_of_Heart_keeps_a_creature_from_attacking_and_may_be_bought_back(string mana, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        var it = Spend(game, "Change of Heart", mana);
        Assert.Equal(("Other", zone), (Attackers(game, foe, other), In(game, it)));
        Turn(game, P0);
        Spend(game, "Change of Heart", "{W}", exact: true);
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
        Turn(game, P1);
        Assert.Equal("Foe", Attackers(game, foe));
    }

    [Fact]
    public void Ghostform_makes_up_to_two_creatures_unblockable_for_a_turn()
    {
        var game = Start(new Do("One|Two"));
        ObjectId[] mine = [Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Three")];
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        Play(game, "Ghostform", "{1}{U}");
        (ObjectId, ObjectId)[] blocks = [(foes[0], mine[0]), (foes[1], mine[1]), (foes[2], mine[2])];
        Assert.Equal("C", Blocks(game, mine, blocks));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("A B C", Blocks(game, mine, blocks));
    }

    [Theory]
    [InlineData("Blinding Flare", "{R}", "A", "B C")]
    [InlineData("Blinding Flare", "{R}{R}", "A|B", "C")]
    [InlineData("Blinding Flare", "{R}{R}{R}", "A|B|C", "")]
    [InlineData("Wave of Indifference", "{R}", "", "A B C")]
    [InlineData("Wave of Indifference", "{2}{R}", "A|B", "C")]
    public void As_many_as_are_paid_for_cannot_block_this_turn(string card, string mana, string wants, string blocking)
    {
        var game = Start(new Do(wants));
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        Spend(game, card, mana);
        (ObjectId, ObjectId)[] blocks = [.. foes.Select(x => (x, mine))];
        Assert.Equal(blocking, Blocks(game, [mine], blocks));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("A B C", Blocks(game, [mine], blocks));
    }

    [Fact]
    public void Blinding_Flare_has_no_more_targets_than_the_mana_allows()
    {
        var game = Start(new Do("A|B|C"));
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        Spend(game, "Blinding Flare", "{R}{R}");
        Assert.Equal("C", Blocks(game, [mine], [.. foes.Select(x => (x, mine))]));
    }

    [Fact]
    public void Cosmotronic_Wave_burns_their_creatures_and_none_of_them_block_not_even_later_ones()
    {
        var game = Start();
        var (mine, small, foe) = (Mine(game, 1, 1), Foe(game, 1, 1), Foe(game));
        Play(game, "Cosmotronic Wave", "{3}{R}");
        Assert.Equal(("Battlefield,Graveyard", 1, "20:20"), (Zones(game, mine, small), Damage(game, foe), Lives(game)));
        var late = Foe(game, name: "Late");
        Assert.Equal("", Blocks(game, [mine], (foe, mine), (late, mine)));
        Turn(game, P1);
        Assert.Equal("Mine", Blocks(game, [foe], (mine, foe)));
        Turn(game, P0);
        Assert.Equal("Foe Late", Blocks(game, [mine], (foe, mine), (late, mine)));
    }

    [Fact]
    public void Order_exiles_an_attacking_creature()
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        Mine(game);
        var (foe, other) = (Foe(game), Foe(game, name: "Home"));
        Turn(game, P1);
        Assert.Null(Way(game, Hold(game, Named("Order // Chaos")), "{3}{W}"));
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Play(game, "Order // Chaos", "{3}{W}");
        Assert.Equal(("Foe", "Exile,Battlefield"), (notes.Offered[^1], Zones(game, foe, other)));
    }

    [Fact]
    public void Chaos_keeps_all_creatures_from_blocking_this_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Spend(game, "Order // Chaos", "{2}{R}", "back", exact: true);
        var late = Foe(game, name: "Late");
        Assert.Equal("", Blocks(game, [mine], (foe, mine), (late, mine)));
        Turn(game, P1);
        Assert.Equal("Mine", Blocks(game, [foe], (mine, foe)));
        Spend(game, "Order // Chaos", "{2}{R}", "back");
        Assert.Equal("", Blocks(game, [foe], (mine, foe)));
    }

    [Theory]
    [InlineData("{3}{R}", 20)]
    [InlineData("{3}", 18)]
    public void Ruthless_Invasion_keeps_all_but_artifact_creatures_from_blocking(string mana, int life)
    {
        var game = Start();
        var (mine, foe, golem) = (Mine(game), Foe(game), Put(game, Thing("Golem", "{3}", "Artifact", "Creature"), P1));
        Spend(game, "Ruthless Invasion", mana);
        var late = Foe(game, name: "Late");
        Assert.Equal((life, "Golem"), (Life(game), Blocks(game, [mine], (foe, mine), (golem, mine), (late, mine))));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe Golem", Blocks(game, [mine], (foe, mine), (golem, mine)));
    }

    [Fact]
    public void Ground_Rift_storms_over_creatures_without_flying()
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other"), Foe(game, name: "Third"), Foe(game, name: "Flier", keywords: "Flying")];
        Cast(game, Spark());
        Spend(game, "Ground Rift", "{R}", settle: false, exact: true);
        Assert.Equal("Foe|Mine|Other|Third", notes.Offered[0]);
        Wants(game, "Other");
        Settle(game);
        (ObjectId, ObjectId)[] blocks = [.. foes.Select(x => (x, mine))];
        Assert.Equal("Third Flier", Blocks(game, [mine], blocks));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe Other Third Flier", Blocks(game, [mine], blocks));
    }

    [Fact]
    public void Blindblast_burns_a_creature_that_then_cannot_block_and_draws()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Play(game, "Blindblast", "{2}{R}");
        Assert.Equal((1, 1, "Other"), (Damage(game, foe), Hand(game), Blocks(game, [mine], (foe, mine), (other, mine))));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe Other", Blocks(game, [mine], (foe, mine), (other, mine)));
    }

    [Fact]
    public void Flash_of_Defiance_keeps_green_and_white_creatures_from_blocking_and_flashes_back_for_life()
    {
        var game = Start();
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game), Foe(game, name: "White", cost: "{W}"), Foe(game, name: "Red", cost: "{R}"), Foe(game, name: "Gold", cost: "{R}{W}")];
        (ObjectId, ObjectId)[] blocks = [.. foes.Select(x => (x, mine))];
        var it = Play(game, "Flash of Defiance", "{1}{R}");
        Assert.Equal("Red", Blocks(game, [mine], blocks));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe White Red Gold", Blocks(game, [mine], blocks));
        Combat(game, Step.Main2, []);
        Spend(game, it, "{1}{R}", "with flashback", exact: true);
        Assert.Equal((17, Zone.Exile, "Red"), (Life(game), In(game, it), Blocks(game, [mine], blocks)));
    }

    // ---- An artifact and an enchantment, and the mana that was spent ----------------------------------------

    [Theory]
    [InlineData("both in one", true)]
    [InlineData("two", true)]
    [InlineData("no enchantment", false)]
    [InlineData("theirs", false)]
    public void When_We_Were_Young_gives_lifelink_for_an_artifact_and_an_enchantment(string with, bool lifelink)
    {
        var game = Start(new Do("One|Two"));
        ObjectId[] mine = [Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Three")];
        Put(game, with == "both in one" ? Thing("Shrine", "{2}", "Artifact", "Enchantment") : Rock(), P0);
        if (with is "two" or "theirs") Put(game, Aura(), with == "two" ? P0 : P1);
        Play(game, "When We Were Young", "{3}{W}");
        Assert.Equal("4/4 4/4 2/2", string.Join(" ", mine.Select(x => PT(game, x))));
        Assert.Equal((lifelink, lifelink, false), (Has(game, mine[0], "Lifelink"), Has(game, mine[1], "Lifelink"), Has(game, mine[2], "Lifelink")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine[0]), Has(game, mine[0], "Lifelink")));
    }

    [Theory]
    [InlineData("Dead", "Rock", 0)]
    [InlineData("Dead", "Rock|Aurora", 2)]
    [InlineData("Car", "Aurora", 2)]
    [InlineData("Dead", "Aurora", 0)]
    public void Okiba_Salvage_returns_a_creature_or_Vehicle_which_may_itself_be_the_artifact(string wants, string with, int counters)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var name in with.Split('|')) Put(game, name == "Rock" ? Rock() : Aura(), P0);
        Put(game, Rock(), P1);
        Put(game, Aura(), P1);
        ObjectId[] dead = [Bury(game, Body("Dead")), Bury(game, Thing("Car", "{2}", "Artifact") with { Subtypes = ["Vehicle"] })];
        Bury(game, Rock());
        Bury(game, Body("Theirs"), P1);
        Play(game, "Okiba Salvage", "{4}{B}");
        var it = dead[wants == "Dead" ? 0 : 1];
        Assert.Equal(("Car|Dead", Zone.Battlefield, counters), (notes.Offered[0], In(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData("{W}{U}{R}{R}", true)]
    [InlineData("{1}{W}{R}{R}", false)]
    public void Mythos_of_Vadrok_burns_and_with_white_and_blue_mana_binds_until_your_next_turn(string mana, bool bound)
    {
        var game = Start(new Dividing(new Do("Prodigal Sorcerer|Jace Beleren"), ("Prodigal Sorcerer", 3), ("Jace Beleren", 2)));
        var mine = Mine(game);
        var (tim, jace, free) = (Put(game, "Prodigal Sorcerer", P1), Put(game, "Jace Beleren", P1), Foe(game, name: "Free"));
        Count(game, tim, "+1/+1", 5);
        Count(game, jace, "loyalty", 3);
        var loyalty = Counters(game, jace, "loyalty");
        Spend(game, "Mythos of Vadrok", mana);
        Assert.Equal((3, loyalty - 2), (Damage(game, tim), Counters(game, jace, "loyalty")));
        Assert.Equal((bound ? "Free" : "Prodigal Sorcerer Free", !bound), (Blocks(game, [mine], (tim, mine), (free, mine)), Abilities(game, tim, P1).Count > 0));
        Turn(game, P1);
        Assert.Equal((bound ? "Free" : "Free|Prodigal Sorcerer", !bound), (Attackers(game, tim, free), Abilities(game, tim, P1).Count > 0));
        Combat(game, Step.Main2, []);
        Assert.Equal(!bound, Abilities(game, jace, P1).Count > 0);
        Turn(game, P0);
        Assert.Equal(("Prodigal Sorcerer", true), (Blocks(game, [mine], (tim, mine)), Abilities(game, tim, P1).Count > 0));
    }

    [Theory]
    [InlineData("{U}{B}{G}{G}", "Deep|Old", "Mythos of Brokkos|Other|Spark")]
    [InlineData("{1}{U}{G}{G}", "Old|Other", "Mythos of Brokkos|Spark")]
    public void Mythos_of_Brokkos_returns_two_permanent_cards_and_with_blue_and_black_mana_finds_one_first(string mana, string hand, string graveyard)
    {
        var notes = new Noting(new Do("Deep|Old|Other"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Old"), Rock("Other"), Spark() }) Bury(game, card);
        Put(game, Body("Deep"), P0, Zone.Library);
        Spend(game, "Mythos of Brokkos", mana);
        Assert.Equal((hand, graveyard, 40 + (hand.Contains("Deep") ? 0 : 1)), (InHand(game), Graveyard(game), Library(game)));
        Assert.DoesNotContain("Spark", notes.Offered[^1]);
    }

    // ---- Gifts ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, "Foe", "20:17", 1)]
    [InlineData(true, "Mine", "17:20", 1)]
    [InlineData(false, "Foe", "20:20", 0)]
    public void Blooming_Blast_also_burns_the_creatures_controller_for_a_Treasure(bool promised, string wants, string lives, int treasures)
    {
        var game = Start(Gift(promised, wants));
        var creature = wants == "Foe" ? Foe(game, 3, 3) : Mine(game, 3, 3);
        Play(game, "Blooming Blast", "{1}{R}");
        Assert.Equal((2, lives, treasures, 0), (Damage(game, creature), Lives(game), On(game, "Treasure", P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, "Old|Rock", 1)]
    [InlineData(false, "Old", 0)]
    public void Peerless_Recycling_returns_a_permanent_card_or_two_for_a_card(bool promised, string hand, int theirs)
    {
        var notes = new Noting(Gift(promised, "Old|Rock"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Old"), Rock(), Spark() }) Bury(game, card);
        Bury(game, Body("Theirs"), P1);
        Play(game, "Peerless Recycling", "{1}{G}");
        Assert.Equal(("Old|Rock", hand, theirs), (notes.Offered[0], InHand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, false, true, 1)]
    [InlineData(true, true, true, 1)]
    [InlineData(false, true, true, 0)]
    public void Long_Rivers_Pull_counters_a_creature_spell_or_any_for_a_card(bool promised, bool creature, bool countered, int theirs)
    {
        var game = Start(Gift(promised));
        Turn(game, P1);
        var spell = Cast(game, creature ? Bear : Rock(), P1, settle: false);
        Play(game, "Long River's Pull", "{U}{U}");
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, theirs), (In(game, spell), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "20:19", "Graveyard,Graveyard,Battlefield", 1)]
    [InlineData(false, "20:20", "Graveyard,Graveyard,Battlefield", 0)]
    public void Wildfire_Howl_burns_each_creature_and_for_a_card_any_target_too(bool promised, string lives, string zones, int theirs)
    {
        var game = Start(Gift(promised, "P1"));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, 3, 3, "Big")];
        Play(game, "Wildfire Howl", "{1}{R}{R}");
        Assert.Equal((lives, zones, 2, theirs), (Lives(game), Zones(game, all), Damage(game, all[2]), Hand(game, P1)));
    }

    [Fact]
    public void Wildfire_Howl_does_nothing_when_its_target_is_gone()
    {
        var game = Start(Gift(true, "Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Wildfire Howl", "{1}{R}{R}", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, 1), (In(game, mine), Damage(game, mine), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard,Battlefield", 1)]
    [InlineData(false, "Graveyard,Battlefield,Battlefield", 0)]
    public void Wear_Down_destroys_an_artifact_or_enchantment_or_two_for_a_card(bool promised, string zones, int theirs)
    {
        var notes = new Noting(Gift(promised, "Rock|Aurora"));
        var game = Start(notes);
        ObjectId[] all = [Put(game, Rock(), P1), Put(game, Aura(), P1), Foe(game)];
        Play(game, "Wear Down", "{1}{G}");
        Assert.Equal(("Aurora|Rock", zones, theirs), (notes.Offered[0], Zones(game, all), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "20:20", 1)]
    [InlineData(false, "18:20", 0)]
    public void Nocturnal_Hunger_costs_two_life_or_a_Food(bool promised, string lives, int foods)
    {
        var game = Start(Gift(promised, "Foe"));
        var foe = Foe(game);
        Play(game, "Nocturnal Hunger", "{2}{B}");
        Assert.Equal((Zone.Graveyard, lives, foods), (In(game, foe), Lives(game), On(game, "Food", P1)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, 1)]
    [InlineData(false, Zone.Graveyard, 0)]
    public void Dawns_Truce_shields_you_and_what_you_control_for_a_turn(bool promised, Zone zone, int theirs)
    {
        var game = Start(Gift(promised));
        var (mine, land, foe) = (Mine(game), Lands(game, 1)[0], Foe(game));
        Turn(game, P1);
        ObjectId[] theirSpells = [Hold(game, Named("Duress"), P1), Hold(game, Named("Stone Rain"), P1)];
        Assert.True(CanCast(game, theirSpells[0], P1) && CanCast(game, theirSpells[1], P1));
        Play(game, "Dawn's Truce", "{1}{W}");
        Assert.False(CanCast(game, theirSpells[0], P1) || CanCast(game, theirSpells[1], P1));
        Assert.Equal((true, promised, true, promised, false), (Has(game, mine, "Hexproof"), Has(game, mine, "Indestructible"), Has(game, land, "Hexproof"), Has(game, land, "Indestructible"), Has(game, foe, "Hexproof")));
        Assert.Equal(2 + theirs, Hand(game, P1));
        Cast(game, "Wrath of God", P1);
        Assert.Equal((zone, Zone.Graveyard), (In(game, mine), In(game, foe)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.True(CanCast(game, theirSpells[0], P1) && CanCast(game, theirSpells[1], P1));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Valley_Rally_pumps_your_creatures_and_for_a_Food_one_strikes_first(bool promised, int foods)
    {
        var game = Start(Gift(promised, "Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Play(game, "Valley Rally", "{2}{R}");
        Assert.Equal(("4/2", "4/2", "2/2", foods), (PT(game, mine), PT(game, other), PT(game, foe), On(game, "Food", P1)));
        Assert.Equal((promised, false), (Has(game, mine, "FirstStrike"), Has(game, other, "FirstStrike")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData(true, "P0", 2, 0)]
    [InlineData(false, "P1", 0, 2)]
    public void Sazacaps_Brew_draws_two_for_a_discard_and_for_a_Fish_pumps_a_creature(bool promised, string who, int mine, int theirs)
    {
        var game = Start(Gift(promised, $"{who}|Mine|Rock"));
        var body = Mine(game);
        var it = Hold(game, Named("Sazacap's Brew"));
        Assert.Null(Way(game, it, "{1}{R}"));
        var rock = Hold(game, Rock());
        Spend(game, it, "{1}{R}", exact: true);
        Assert.Equal((Zone.Graveyard, mine, theirs, promised ? "4/2" : "2/2"), (In(game, rock), Hand(game), Hand(game, P1), PT(game, body)));
        Assert.Equal((promised ? "1/1 Blue Creature Fish" : "", promised), (Made(game, P1), Tokens(game, P1).Any(x => x.Tapped)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, body));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard", 1, 2)]
    [InlineData(false, "Graveyard,Battlefield", 0, 0)]
    public void Longstalk_Brawl_makes_two_creatures_fight_and_grows_yours_for_a_Fish(bool promised, string zones, int counters, int damage)
    {
        var game = Start(Gift(promised, "Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 2, 3));
        Play(game, "Longstalk Brawl", "{G}");
        Assert.Equal((zones, counters, promised ? "1/1 Blue Creature Fish" : ""), (Zones(game, mine, foe), Counters(game, mine), Made(game, P1)));
        if (promised) Assert.Equal(damage, Damage(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mind_Spiral_draws_three_and_for_a_Fish_stuns_a_creature(bool promised)
    {
        var game = Start(Gift(promised, "P0|Foe"));
        var foe = Foe(game);
        Play(game, "Mind Spiral", "{4}{U}");
        Assert.Equal((3, 0, promised, promised ? 1 : 0), (Hand(game), Hand(game, P1), Tapped(game, foe), Counters(game, foe, "stun")));
        Assert.Equal(promised ? "1/1 Blue Creature Fish" : "", Made(game, P1));
        Turn(game, P1, Step.Untap);
        Assert.Equal((promised, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    // ---- What the other player has --------------------------------------------------------------------------

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Peer_Pressure_takes_all_of_a_type_you_have_more_of(int mine, bool taken)
    {
        var game = Start(new Do(says: "Goblin"));
        for (var i = 0; i < mine; i++) Mine(game, type: "Goblin");
        ObjectId[] theirs = [Foe(game, type: "Goblin"), Foe(game, type: "Elf Goblin"), Foe(game)];
        Play(game, "Peer Pressure", "{3}{U}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((taken ? P0 : P1, taken ? P0 : P1, P1), (Whose(game, theirs[0]), Whose(game, theirs[1]), Whose(game, theirs[2])));
    }

    [Theory]
    [InlineData(2, Zone.Hand)]
    [InlineData(1, Zone.Graveyard)]
    public void Pulse_of_the_Tangle_comes_back_while_they_have_more_creatures(int theirs, Zone zone)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Foe(game);
        var it = Play(game, "Pulse of the Tangle", "{1}{G}{G}");
        Assert.Equal(("3/3 Green Creature Beast", zone), (Made(game), In(game, it)));
    }

    [Theory]
    [InlineData("life", 24, 0, 0)]
    [InlineData("creatures", 20, 2, 0)]
    [InlineData("cards", 20, 0, 1)]
    [InlineData("nothing", 20, 0, 0)]
    public void Sunset_Revelry_catches_up_in_what_they_have_more_of(string more, int life, int tokens, int cards)
    {
        var game = Start();
        if (more == "life") At(game, P1, 21);
        if (more == "creatures") Foe(game);
        if (more == "cards") Hold(game, Rock(), P1);
        Play(game, "Sunset Revelry", "{1}{W}");
        Assert.Equal((life, tokens, cards), (Life(game), Tokens(game).Count, Hand(game)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Creature Human", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("{2}{U}{U}", 2, true)]
    [InlineData("{2}{U}{U}", 1, false)]
    [InlineData("{2}{U}{U}", 3, false)]
    public void Disrupting_Shoal_counters_a_spell_of_mana_value_X(string mana, int value, bool countered)
    {
        var game = Start();
        Turn(game, P1);
        var spell = Cast(game, Rock(cost: $"{{{value}}}"), P1, settle: false);
        Spend(game, "Disrupting Shoal", mana);
        Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, In(game, spell));
    }

    [Theory]
    [InlineData("Two", true)]
    [InlineData("One", false)]
    public void Disrupting_Shoal_is_free_for_a_blue_card_whose_mana_value_is_X(string exiled, bool countered)
    {
        var notes = new Noting(new Do(exiled + "|Rock"));
        var game = Start(notes);
        Turn(game, P1);
        var spell = Cast(game, Rock(cost: "{2}"), P1, settle: false);
        var it = Hold(game, Named("Disrupting Shoal"));
        Hold(game, Body("Green"));
        Assert.Null(Way(game, it, "", "alt"));
        ObjectId[] blue = [Hold(game, Body("One", cost: "{U}")), Hold(game, Body("Two", cost: "{1}{U}"))];
        Spend(game, it, "", "alt");
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, Zone.Exile), (In(game, spell), In(game, blue[exiled == "One" ? 0 : 1])));
        Assert.Contains("One|Two", notes.Offered);
    }

    [Theory]
    [InlineData(10, "20:0")]
    [InlineData(11, "20:11")]
    [InlineData(9, "20:9")]
    public void Hidetsugus_Second_Rite_kills_a_player_with_exactly_ten_life(int life, string lives)
    {
        var game = Start(new Do("P1"));
        At(game, P1, life);
        Play(game, "Hidetsugu's Second Rite", "{3}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(25, Zone.Hand)]
    [InlineData(24, Zone.Graveyard)]
    public void Pulse_of_the_Fields_comes_back_while_they_have_more_life(int theirs, Zone zone)
    {
        var game = Start();
        At(game, P1, theirs);
        var it = Play(game, "Pulse of the Fields", "{1}{W}{W}");
        Assert.Equal((24, zone), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData(29, "5/5 White Creature Giant Warrior")]
    [InlineData(30, "")]
    public void Feudkillers_Verdict_raises_a_giant_when_you_then_have_more_life(int theirs, string made)
    {
        var game = Start();
        At(game, P1, theirs);
        Play(game, "Feudkiller's Verdict", "{4}{W}{W}");
        Assert.Equal((30, made), (Life(game), Made(game)));
    }

    [Theory]
    [InlineData(21, 1, 2)]
    [InlineData(22, 0, 1)]
    [InlineData(24, 0, 0)]
    public void Survival_Cache_draws_when_you_then_have_more_life_and_rebounds(int theirs, int first, int second)
    {
        var game = Start();
        At(game, P1, theirs);
        var it = Play(game, "Survival Cache", "{2}{W}");
        Assert.Equal((22, first, Zone.Exile), (Life(game), Hand(game), In(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(22, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((24, second, Zone.Graveyard), (Life(game), Hand(game), In(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(24, Life(game));
    }

    // ---- What became of the creature, and how large it is ---------------------------------------------------

    [Theory]
    [InlineData(3, 0, 1)]
    [InlineData(4, 0, 0)]
    [InlineData(5, 2, 1)]
    public void Torch_the_Witness_deals_twice_X_and_investigates_for_excess(int toughness, int damaged, int clues)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, toughness);
        if (damaged > 0) Hit(game, foe, foe, damaged);
        Spend(game, "Torch the Witness", "{2}{R}");
        Assert.Equal((Zone.Graveyard, clues), (In(game, foe), On(game, "Clue")));
    }

    [Theory]
    [InlineData(4, "{1}{R}", 1, 5)]
    [InlineData(3, "{1}{G}", 0, 3)]
    public void Hog_Monkey_Rampage_grows_a_strong_creature_before_it_fights(int power, string mana, int counters, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, power, 9), Foe(game, 1, 9));
        Spend(game, "Hog-Monkey Rampage", mana);
        Assert.Equal((counters, damage, 1), (Counters(game, mine), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData(6, "6/2")]
    [InlineData(5, "6/1")]
    [InlineData(3, "6/1")]
    [InlineData(1, "6/1")]
    public void Blood_Lust_leaves_toughness_one_to_what_has_less_than_five(int toughness, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, toughness);
        Play(game, "Blood Lust", "{1}{R}");
        Assert.Equal(size, PT(game, foe));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal($"7/{int.Parse(size[2..]) + 1}", PT(game, foe));
        Turn(game, P1);
        Assert.Equal($"3/{toughness + 1}", PT(game, foe));
    }

    [Theory]
    [InlineData(1, 0, Zone.Graveyard)]
    [InlineData(0, 1, Zone.Battlefield)]
    public void Corrupted_Resolve_counters_the_spell_of_a_poisoned_player(int theirs, int mine, Zone zone)
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, theirs));
        game.Emit(new PoisonChanged(P0, mine));
        Turn(game, P1);
        var spell = Cast(game, Bear, P1, settle: false);
        Play(game, "Corrupted Resolve", "{1}{U}");
        Assert.Equal(zone, In(game, spell));
    }

    [Theory]
    [InlineData(2, "C0|C1", 5)]
    [InlineData(7, "C0|C1|C2|C3|C4|C5|C6", 5)]
    [InlineData(8, "C0|C1|C2|C3|C4|C5|C6|C7", 20)]
    public void Long_Rest_returns_X_cards_and_eight_restore_your_life(int x, string hand, int life)
    {
        var game = Start(new Do(hand));
        At(game, P0, 5);
        for (var i = 0; i < 9; i++) Bury(game, Rock($"C{i}", $"{{{i}}}"));
        var it = Spend(game, "Long Rest", $"{{{x}}}{{G}}{{G}}{{G}}");
        Assert.Equal((hand, life, Zone.Exile), (InHand(game), Life(game), In(game, it)));
    }

    [Fact]
    public void Long_Rest_takes_no_two_cards_of_one_mana_value()
    {
        var game = Start(new Do("A|B|C"));
        Bury(game, Rock("A"));
        Bury(game, Rock("B"));
        Bury(game, Rock("C", "{2}"));
        Spend(game, "Long Rest", "{2}{G}{G}{G}");
        Assert.Equal(("A|C", "B"), (InHand(game), Graveyard(game)));
    }

    [Fact]
    public void Coveted_Prize_costs_less_for_a_party_and_finds_any_card()
    {
        var game = Start(new Do("Deep"));
        Put(game, Body("Deep"), P0, Zone.Library);
        foreach (var type in new[] { "Cleric", "Cleric Wizard", "Cleric" }) Mine(game, type: type);
        Foe(game, type: "Rogue");
        Spend(game, "Coveted Prize", "{2}{B}", exact: true);
        Assert.Equal("Deep", InHand(game));
    }

    [Theory]
    [InlineData("Cleric|Rogue|Warrior|Wizard", "{B}", 4, true)]
    [InlineData("Cleric|Rogue|Warrior|Wizard", "{B}", 5, false)]
    [InlineData("Cleric|Rogue|Warrior", "{1}{B}", 4, false)]
    public void Coveted_Prize_lets_a_full_party_cast_a_spell_for_free(string party, string mana, int value, bool cast)
    {
        var game = Start(new Do("Deep"));
        var deep = Put(game, Body("Deep", cost: $"{{{value}}}"), P0, Zone.Library);
        foreach (var type in party.Split('|')) Mine(game, type: type);
        Spend(game, "Coveted Prize", mana, exact: true);
        Assert.Equal(cast ? Zone.Battlefield : Zone.Hand, In(game, deep));
    }

    [Theory]
    [InlineData("Plains|Island", 1)]
    [InlineData("Plains|Plains", 0)]
    [InlineData("Plains|Wastes", 0)]
    public void Path_to_the_Festival_finds_a_land_and_scries_for_three_basic_types(string lands, int scries)
    {
        var game = Start(new Do("Forest"));
        foreach (var land in lands.Split('|')) Lands(game, 1, land);
        foreach (var land in new[] { "Island", "Swamp" }) Put(game, land, P1);
        var it = Play(game, "Path to the Festival", "{2}{G}");
        Assert.True(Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Forest").Id));
        Assert.Equal(scries, game.State.ThisTurnEventList.Count(x => x is Scryed { Surveil: false }));
        Spend(game, it, "{4}{G}", "with flashback", exact: true);
        Assert.Equal((2, Zone.Exile), (On(game, "Forest"), In(game, it)));
    }

    // ---- X large enough -------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{4}{B}", "Foe", "3/2", false)]
    [InlineData("{5}{B}", "Foe", "2/1", true)]
    [InlineData("{5}{B}", "", "7/6", true)]
    public void Black_Suns_Twilight_weakens_a_creature_and_returns_one_from_five_up(string mana, string target, string size, bool returns)
    {
        var notes = new Noting(new Do(target + "|Dead", few: true));
        var game = Start(notes);
        var foe = Foe(game, 7, 6);
        var dead = Bury(game, Body("Dead", cost: "{5}"));
        Bury(game, Body("Old", cost: "{1}"));
        Bury(game, Body("Large", cost: "{6}"));
        Bury(game, Rock());
        Spend(game, "Black Sun's Twilight", mana);
        Assert.Equal((size, returns ? Zone.Battlefield : Zone.Graveyard), (PT(game, foe), In(game, dead)));
        if (!returns) return;
        Assert.Equal(("Dead|Old", true), (notes.Offered[^1], Tapped(game, dead)));
        Turn(game, P1);
        Assert.Equal("7/6", PT(game, foe));
    }

    [Theory]
    [InlineData(3, "Graveyard,Graveyard,Battlefield,Graveyard", "Graveyard")]
    [InlineData(9, "Graveyard,Graveyard,Graveyard,Battlefield", "Graveyard")]
    [InlineData(10, "Graveyard,Graveyard,Graveyard,Battlefield", "Battlefield")]
    public void Finale_of_Eternity_destroys_three_and_from_ten_up_returns_your_dead(int x, string zones, string mine)
    {
        var game = Start(new Do("A|B|Big|Mine"));
        ObjectId[] all = [Foe(game, 3, 3, "A"), Foe(game, 3, 3, "B"), Foe(game, 4, 4, "Big"), Mine(game)];
        ObjectId[] dead = [Bury(game, Body("Dead")), Bury(game, Rock()), Bury(game, Body("Theirs"), P1)];
        Spend(game, "Finale of Eternity", $"{{{x}}}{{B}}{{B}}");
        Assert.Equal((zones, $"{mine},Graveyard,Graveyard"), (Zones(game, all), Zones(game, dead)));
    }

    [Fact]
    public void Finale_of_Eternity_returns_what_it_destroyed_of_yours()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Spend(game, "Finale of Eternity", "{10}{B}{B}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Counters(game, mine)));
    }

    [Theory]
    [InlineData(3, 3, "Battlefield", "")]
    [InlineData(4, 4, "Graveyard", "")]
    [InlineData(8, 8, "Graveyard", "8/8 Red Creature Lizard")]
    public void Subterranean_Tremors_shakes_the_ground_then_artifacts_then_a_Lizard_out(int x, int damage, string artifacts, string made)
    {
        var game = Start();
        ObjectId[] ground = [Mine(game, 1, 9), Foe(game, 1, 9)];
        var flier = Foe(game, 1, 9, "Flier", keywords: "Flying");
        ObjectId[] rocks = [Put(game, Rock(), P0), Put(game, Rock(), P1)];
        Spend(game, "Subterranean Tremors", $"{{{x}}}{{R}}");
        Assert.Equal((damage, damage, 0, "20:20"), (Damage(game, ground[0]), Damage(game, ground[1]), Damage(game, flier), Lives(game)));
        Assert.Equal(($"{artifacts},{artifacts}", made), (Zones(game, rocks), Made(game)));
    }

    [Theory]
    [InlineData(5, "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield")]
    [InlineData(6, "Graveyard,Graveyard,Graveyard,Battlefield,Battlefield")]
    public void Blot_Out_the_Sky_makes_X_Inklings_and_from_six_up_destroys_the_rest(int x, string zones)
    {
        var game = Start();
        ObjectId[] all = [Put(game, Rock(), P0), Put(game, Aura(), P1), Put(game, Walker(), P1), Put(game, "Forest", P1), Put(game, Thing("Golem", "{3}", "Artifact", "Creature"), P1)];
        Spend(game, "Blot Out the Sky", $"{{{x}}}{{W}}{{B}}");
        Assert.Equal((x, zones), (Tokens(game).Count, Zones(game, all)));
        Assert.All(Tokens(game), token => Assert.Equal(("2/1 White Black Creature Inkling", true, true), (Looks(game, token.Id), token.Tapped, Has(game, token.Id, "Flying"))));
    }

    [Theory]
    [InlineData(4, "Hero", false)]
    [InlineData(5, "Hero", true)]
    [InlineData(5, "Villain", false)]
    public void West_Coast_Expansion_draws_X_and_from_five_up_casts_a_Hero(int x, string type, bool cast)
    {
        var game = Start();
        var it = Hold(game, Named("West Coast Expansion"));
        var held = Hold(game, Body("Held", type: type, cost: "{9}"));
        Spend(game, it, $"{{{x}}}{{U}}{{U}}");
        Assert.Equal((cast ? Zone.Battlefield : Zone.Hand, cast ? x : x + 1), (In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData("Deep", 2, true, "2/2")]
    [InlineData("Dead", 2, false, "2/2")]
    [InlineData("Deep", 10, true, "12/12")]
    public void Finale_of_Devastation_finds_a_creature_and_from_ten_up_pumps_all(string wants, int x, bool shuffles, string size)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game), Foe(game));
        var (deep, dead) = (Put(game, Body("Deep"), P0, Zone.Library), Bury(game, Body("Dead")));
        Bury(game, Body("Large", cost: "{11}"));
        Bury(game, Body("Theirs"), P1);
        Spend(game, "Finale of Devastation", $"{{{x}}}{{G}}{{G}}");
        var found = wants == "Deep" ? deep : dead;
        Assert.Equal((Zone.Battlefield, size, size, x == 10, x == 10, "2/2"), (In(game, found), PT(game, found), PT(game, mine), Has(game, found, "Haste"), Has(game, mine, "Haste"), PT(game, foe)));
        if (shuffles) Assert.True(Shuffled(game));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Finale_of_Devastation_does_not_find_a_creature_dearer_than_X()
    {
        var game = Start(new Do("Dear"));
        var dear = Bury(game, Body("Dear", cost: "{3}"));
        Spend(game, "Finale of Devastation", "{2}{G}{G}");
        Assert.Equal(Zone.Graveyard, In(game, dear));
    }

    // ---- The mana value, power or toughness of what it's aimed at -------------------------------------------

    [Theory]
    [InlineData(2, Zone.Graveyard)]
    [InlineData(3, Zone.Battlefield)]
    public void Rending_Vines_destroys_what_costs_no_more_than_the_cards_in_your_hand(int value, Zone zone)
    {
        var game = Start(new Do("Rock"));
        var it = Hold(game, Named("Rending Vines"));
        Hold(game, Bear);
        Hold(game, Bear);
        Foe(game);
        var rock = Put(game, Rock(cost: $"{{{value}}}"), P1);
        Spend(game, it, "{1}{G}{G}", exact: true);
        Assert.Equal((zone, 3), (In(game, rock), Hand(game)));
    }

    [Theory]
    [InlineData(3, Zone.Graveyard)]
    [InlineData(4, Zone.Battlefield)]
    public void Dispersal_Shield_counters_what_costs_no_more_than_your_dearest_permanent(int value, Zone zone)
    {
        var game = Start();
        Mine(game, cost: "{3}");
        Mine(game, cost: "{1}");
        Foe(game, cost: "{7}");
        Turn(game, P1);
        var spell = Cast(game, Rock(cost: $"{{{value}}}"), P1, settle: false);
        Play(game, "Dispersal Shield", "{1}{U}");
        Assert.Equal(zone, In(game, spell));
    }

    [Theory]
    [InlineData("Rock", 2, "", Zone.Graveyard, true)]
    [InlineData("Rock", 3, "", Zone.Graveyard, false)]
    [InlineData("Rock", 2, "Indestructible", Zone.Battlefield, true)]
    [InlineData("Aurora", 1, "", Zone.Graveyard, true)]
    public void Containment_Breach_leaves_a_Pest_for_something_cheap(string wants, int value, string keyword, Zone zone, bool pest)
    {
        var game = Start(new Do(wants));
        var it = Put(game, (wants == "Rock" ? Rock(cost: $"{{{value}}}") : Aura(cost: $"{{{value}}}")) with { Keywords = keyword == "" ? [] : [keyword] }, P1);
        Play(game, "Containment Breach", "{2}{G}");
        Assert.Equal((zone, pest ? "1/1 Black Green Creature Pest" : ""), (In(game, it), Made(game)));
        if (!pest) return;
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal("21:20", Lives(game));
    }

    [Theory]
    [InlineData("{2}", true)]
    [InlineData("{3}", false)]
    public void Seedship_Impact_leaves_a_Lander_for_something_cheap(string cost, bool lander)
    {
        var game = Start(new Do("Rock|Forest"));
        var rock = Put(game, Rock(cost: cost), P1);
        Play(game, "Seedship Impact", "{1}{G}");
        Assert.Equal((Zone.Graveyard, lander ? 1 : 0), (In(game, rock), On(game, "Lander")));
        if (!lander) return;
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal(("Forest", true), (Board(game), game.State.Battlefield.Single().Tapped));
    }

    [Theory]
    [InlineData("{1}", 1)]
    [InlineData("{2}", 0)]
    public void Raze_to_the_Ground_cannot_be_countered_and_draws_for_something_cheap(string cost, int cards)
    {
        var game = Start(new Do("Rock"));
        var rock = Put(game, Rock(cost: cost), P1);
        Play(game, "Raze to the Ground", "{2}{R}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Graveyard, cards), (In(game, rock), Hand(game)));
    }

    [Theory]
    [InlineData("Foe", "{3}", "23:20")]
    [InlineData("Foe", "{4}", "20:20")]
    [InlineData("Walker", "{3}", "23:20")]
    public void Extinguish_the_Light_destroys_and_gains_life_for_something_cheap(string wants, string cost, string lives)
    {
        var game = Start(new Do(wants));
        var it = Put(game, wants == "Foe" ? Body("Foe", cost: cost) : Walker(cost: cost), P1);
        Play(game, "Extinguish the Light", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, lives), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("{3}", "Library,Graveyard,Library")]
    [InlineData("{4}", "Library,Library,Library")]
    public void Consuming_Ashes_exiles_and_surveils_two_for_something_cheap(string cost, string zones)
    {
        var game = Start(new Do("Foe|Second|Third"));
        var foe = Foe(game, cost: cost);
        var top = Stack(game, P0, Rock("First"), Rock("Second"), Rock("Third"));
        Play(game, "Consuming Ashes", "{2}{B}{B}");
        Assert.Equal((Zone.Exile, zones), (In(game, foe), Zones(game, top)));
    }

    [Theory]
    [InlineData("Foe", "{3}", true)]
    [InlineData("Foe", "{4}", false)]
    [InlineData("Walker", "{3}", true)]
    public void Vindictive_Triumph_borrows_something_cheap_until_the_end_step(string wants, string cost, bool returns)
    {
        var game = Start(new Do(wants));
        var it = Put(game, wants == "Foe" ? Body("Foe", cost: cost) : Walker(cost: cost), P1);
        Play(game, "Vindictive Triumph", "{W}{B}{B}");
        Assert.Equal(returns ? Zone.Battlefield : Zone.Exile, In(game, it));
        if (returns) Assert.Equal((P0, true), (Whose(game, it), Tapped(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(2, Zone.Exile)]
    [InlineData(3, Zone.Battlefield)]
    public void Unified_Strike_exiles_an_attacker_no_stronger_than_there_are_Soldiers(int power, Zone zone)
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        Mine(game, type: "Soldier");
        Foe(game, name: "Home", type: "Human Soldier");
        var foe = Foe(game, power);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Play(game, "Unified Strike", "{W}");
        Assert.Equal(("Foe", zone), (notes.Offered[0], In(game, foe)));
    }

    [Theory]
    [InlineData(3, Zone.Graveyard)]
    [InlineData(4, Zone.Battlefield)]
    public void Depressurize_destroys_a_creature_left_without_power(int power, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power, 5);
        Play(game, "Depressurize", "{1}{B}");
        Assert.Equal(zone, In(game, foe));
        if (zone == Zone.Graveyard) return;
        Assert.Equal("1/5", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard)]
    [InlineData(3, Zone.Battlefield)]
    public void Ghastly_Demise_destroys_what_is_no_tougher_than_your_graveyard_is_full(int toughness, Zone zone)
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        Bury(game, Rock());
        Bury(game, Rock());
        for (var i = 0; i < 3; i++) Bury(game, Rock(), P1);
        Foe(game, name: "Dark", cost: "{B}{G}");
        var foe = Foe(game, 1, toughness);
        Mine(game);
        Play(game, "Ghastly Demise", "{B}");
        Assert.Equal(("Foe|Mine", zone), (notes.Offered[0], In(game, foe)));
    }

    [Theory]
    [InlineData(true, 4, 4, 0)]
    [InlineData(false, 3, 3, 0)]
    [InlineData(false, 4, 3, 1)]
    public void Silver_Scrutiny_is_an_instant_for_X_of_three_at_most(bool yours, int mana, int cards, int left)
    {
        var game = Start();
        if (!yours) Turn(game, P1);
        var it = Hold(game, Named("Silver Scrutiny"));
        game.Take(Way(game, it, $"{{{mana}}}{{U}}{{U}}"), P0);
        Assert.Equal(left, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal(cards, Hand(game));
    }

    // ---- What you control -----------------------------------------------------------------------------------

    [Theory]
    [InlineData("Dragon", "P1", "20:15")]
    [InlineData("Bear", "P1", "18:15")]
    [InlineData("Dragon", "Foe", "20:20")]
    public void Sarkhans_Rage_burns_you_too_without_a_Dragon(string type, string wants, string lives)
    {
        var game = Start(new Do(wants));
        Mine(game, type: type);
        var foe = Foe(game, 2, 6, type: "Dragon");
        Play(game, "Sarkhan's Rage", "{4}{R}");
        Assert.Equal((lives, wants == "Foe" ? 5 : 0), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Artificers_Epiphany_costs_a_card_without_an_artifact(bool artifact, int cards)
    {
        var game = Start();
        Put(game, Rock(), artifact ? P0 : P1);
        Play(game, "Artificer's Epiphany", "{2}{U}");
        Assert.Equal((cards, 3 - cards), (Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Foe", "Human Wizard", "20:20")]
    [InlineData("Foe", "Bear", "15:20")]
    [InlineData("Mine", "Human", "18:20")]
    public void Dire_Tactics_costs_life_without_a_Human_left(string wants, string type, string lives)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game, type: type), Foe(game, 3, 5, type: "Human"));
        Play(game, "Dire Tactics", "{W}{B}");
        Assert.Equal((Zone.Exile, lives), (In(game, wants == "Foe" ? foe : mine), Lives(game)));
    }

    [Theory]
    [InlineData(4, 2, true)]
    [InlineData(4, 1, false)]
    public void Tend_the_Sprigs_raises_a_Treefolk_for_seven_lands_and_Treefolk(int lands, int folk, bool raised)
    {
        var game = Start(new Do("Forest"));
        Lands(game, lands, "Island");
        for (var i = 0; i < folk; i++) Mine(game, type: "Treefolk");
        Foe(game, type: "Treefolk");
        Play(game, "Tend the Sprigs", "{2}{G}");
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
        Assert.Equal(raised ? "3/4 Green Creature Treefolk" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Reach")));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 0)]
    public void Hour_of_Promise_finds_two_lands_and_raises_Zombies_for_three_Deserts(int deserts, int zombies)
    {
        var game = Start(new Do("Desert"));
        Lands(game, deserts, "Desert");
        Put(game, "Desert", P1);
        ObjectId[] found = [Put(game, "Desert", P0, Zone.Library), Put(game, "Desert", P0, Zone.Library)];
        Play(game, "Hour of Promise", "{4}{G}");
        Assert.Equal(("Battlefield,Battlefield", true, zombies), (Zones(game, found), found.All(x => Tapped(game, x)), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("2/2 Black Creature Zombie", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(3, "6/6")]
    [InlineData(2, "4/4")]
    public void For_the_Family_gives_four_with_four_creatures(int others, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        for (var i = 0; i < others; i++) Mine(game, name: "Other");
        Foe(game);
        Play(game, "For the Family", "{G}");
        Assert.Equal(size, PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(3, "Battlefield,Graveyard", "3/2")]
    [InlineData(2, "Graveyard,Battlefield", "")]
    public void Blizzard_Brawl_hardens_your_fighter_for_three_snow_permanents(int snow, string zones, string size)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 3, 3));
        Lands(game, snow, "Snow-Covered Forest");
        Lands(game, 3, "Snow-Covered Plains", P1);
        Play(game, "Blizzard Brawl", "{G}");
        Assert.Equal(zones, Zones(game, mine, foe));
        if (snow < 3)
        {
            Assert.Equal(2, Damage(game, foe));
            return;
        }
        Assert.Equal((size, true), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(5, 0)]
    public void Edge_of_Autumn_finds_a_land_for_four_or_fewer(int lands, int found)
    {
        var game = Start(new Do("Forest"));
        Lands(game, lands, "Island");
        Play(game, "Edge of Autumn", "{1}{G}");
        Assert.Equal((found, found), (On(game, "Forest"), game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Tapped)));
    }

    [Fact]
    public void Edge_of_Autumn_is_cycled_for_a_land()
    {
        var game = Start();
        var it = Hold(game, Named("Edge of Autumn"));
        Assert.Empty(Abilities(game, it));
        var land = Put(game, "Island");
        Pay(game, it);
        Assert.Equal(("Graveyard,Graveyard", 1), (Zones(game, it, land), Hand(game)));
    }

    [Theory]
    [InlineData("Swamp", true)]
    [InlineData("Forest", false)]
    public void Rouse_costs_two_life_with_a_Swamp(string land, bool free)
    {
        var game = Start(new Do("Mine"));
        game.Emit(new Tapped(Put(game, land)));
        Put(game, "Swamp", P1);
        var mine = Mine(game);
        var it = Hold(game, Named("Rouse"));
        Assert.Equal(free, Way(game, it, "", "alt") is not null);
        Spend(game, it, free ? "" : "{1}{B}", free ? "alt" : null);
        Assert.Equal(("4/2", free ? 18 : 20), (PT(game, mine), Life(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Foe|Rock", true, "Hand,Hand,Battlefield", 2)]
    [InlineData("Foe", true, "Hand,Battlefield,Battlefield", 1)]
    [InlineData("Foe|Rock", false, "Hand,Hand,Battlefield", 0)]
    [InlineData("Foe|Mine", true, "Hand,Battlefield,Hand", 0)]
    public void Wanderwine_Farewell_returns_one_or_two_and_a_Merfolk_makes_as_many(string wants, bool merfolk, string zones, int tokens)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        ObjectId[] all = [Foe(game), Put(game, Rock(), P1), Mine(game, type: merfolk ? "Merfolk" : "Bear")];
        game.Emit(new Tapped(all[2]));
        Put(game, "Forest", P1);
        Play(game, "Wanderwine Farewell", "{5}{U}{U}");
        Assert.Equal(("Foe|Mine|Rock", zones, tokens), (notes.Offered[0], Zones(game, all), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Blue Creature Merfolk", Looks(game, x.Id)));
    }

    [Fact]
    public void Wanderwine_Farewell_is_convoked()
    {
        var game = Start(new Do("Foe"));
        ObjectId[] helpers = [Mine(game, name: "Blue", cost: "{U}"), Mine(game)];
        var foe = Foe(game);
        Spend(game, "Wanderwine Farewell", "{4}{U}");
        Assert.Equal((Zone.Hand, true), (In(game, foe), helpers.All(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData(true, "1/1 White Creature Human Soldier")]
    [InlineData(false, "")]
    public void Strength_of_Arms_raises_a_Soldier_with_an_Equipment(bool mine, string made)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Put(game, Rock("Sword") with { Subtypes = ["Equipment"] }, mine ? P0 : P1);
        Play(game, "Strength of Arms", "{W}");
        Assert.Equal(("4/4", made), (PT(game, foe), Made(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Wizard", 4)]
    [InlineData("Bear", 0)]
    public void Mana_Sculpt_gives_a_Wizard_the_mana_spent_in_the_next_main_phase(string type, int mana)
    {
        var game = Start();
        Mine(game, type: type);
        Foe(game, type: "Wizard");
        Turn(game, P1);
        var spell = Spend(game, Hold(game, Rock(cost: "{4}"), P1), "{4}", by: P1, settle: false);
        Play(game, "Mana Sculpt", "{1}{U}{U}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, spell), game.P0().Pool.Total));
        var before = Added(game);
        Combat(game, Step.Main2, []);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(before, Added(game));
        Combat(game, Step.Main1, []);
        Assert.Equal(before + mana, Added(game));
        Combat(game, Step.Main2, []);
        Assert.Equal(before + mana, Added(game));
    }

    [Fact]
    public void Mana_Sculpt_in_your_main_phase_waits_for_the_second_one()
    {
        var game = Start();
        Mine(game, type: "Wizard");
        Spend(game, Hold(game, Spark(cost: "{2}{R}"), P1), "{2}{R}", by: P1, settle: false);
        Play(game, "Mana Sculpt", "{1}{U}{U}");
        var before = Added(game);
        Combat(game, Step.Main2, []);
        Assert.Equal(before + 3, Added(game));
    }

    /// <summary>The colorless mana this player's pool has been given so far: what a beginning phase adds is gone by the time everybody has passed.</summary>
    static int Added(Game game) => game.Log.OfType<ManaAdded>().Where(x => x.Player == P0 && x.Color is null).Sum(x => x.Amount);

    [Theory]
    [InlineData("Swamp", Zone.Graveyard)]
    [InlineData("Forest", Zone.Battlefield)]
    public void Horobis_Whisper_destroys_a_nonblack_creature_with_a_Swamp(string land, Zone zone)
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        game.Emit(new Tapped(Put(game, land)));
        Put(game, "Swamp", P1);
        var foe = Foe(game);
        Foe(game, name: "Dark", cost: "{B}");
        Mine(game);
        Play(game, "Horobi's Whisper", "{1}{B}{B}");
        Assert.Equal(("Foe|Mine", zone), (notes.Offered[0], In(game, foe)));
    }

    [Theory]
    [InlineData("Lava Spike", "{R}", 4, true)]
    [InlineData("Lava Spike", "{R}", 3, false)]
    [InlineData("Lightning Bolt", "{R}", 4, false)]
    public void Horobis_Whisper_is_spliced_onto_Arcane_for_four_cards_of_the_graveyard(string onto, string mana, int buried, bool spliced)
    {
        var game = Start(new Do("P1|Foe"));
        game.Emit(new Tapped(Put(game, "Swamp")));
        var foe = Foe(game);
        var fuel = Enumerable.Range(0, buried).Select(_ => Bury(game, Rock())).ToArray();
        var it = Hold(game, Named("Horobi's Whisper"));
        Spend(game, onto, mana);
        Assert.Equal(("20:17", Zone.Hand, spliced ? Zone.Graveyard : Zone.Battlefield), (Lives(game), In(game, it), In(game, foe)));
        Assert.All(fuel, x => Assert.Equal(spliced ? Zone.Exile : Zone.Graveyard, In(game, x)));
    }

    [Theory]
    [InlineData("Zombie", 1)]
    [InlineData("Bear", 2)]
    public void Compelling_Deterrence_returns_something_and_with_a_Zombie_its_owner_discards(string type, int cards)
    {
        var game = Start(new Do("Foe"));
        Mine(game, type: type);
        var foe = Foe(game, type: "Zombie");
        Give(game, foe, P0);
        Hold(game, Rock(), P1);
        Hold(game, Rock());
        Play(game, "Compelling Deterrence", "{1}{U}");
        Assert.Equal((false, cards, 1), (In(game, foe) == Zone.Battlefield, Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Merfolk", 1)]
    [InlineData("Bear", 0)]
    public void Aquitects_Will_floods_a_land_for_as_long_as_the_counter_stays(string type, int cards)
    {
        var game = Start(new Do("Forest"));
        Mine(game, type: type);
        var land = Put(game, "Forest", P1);
        Play(game, "Aquitect's Will", "{U}");
        Turn(game, P1);
        Assert.Equal((1, "Colorless Land Forest Island", "GU", cards), (Counters(game, land, "flood"), Looks(game, land), TapsFor(game, land), Hand(game)));
        Count(game, land, "flood", -1);
        Assert.Equal(("Colorless Land Forest", "G"), (Looks(game, land), TapsFor(game, land)));
    }

    [Theory]
    [InlineData("Foe", "Eldrazi", 23)]
    [InlineData("Walker", "Bear", 20)]
    public void Horrific_Assault_strikes_with_a_creature_and_an_Eldrazi_gains_life(string wants, string type, int life)
    {
        var notes = new Noting(new Do("Mine|" + wants));
        var game = Start(notes);
        var (mine, foe, walker) = (Mine(game, 3, 2, type: type), Foe(game, 5, 5), Put(game, Walker(), P1));
        var loyalty = Counters(game, walker, "loyalty");
        Play(game, "Horrific Assault", "{G}");
        Assert.Equal(["Mine", "Foe|Walker"], notes.Offered);
        Assert.Equal(life, Life(game));
        Assert.Equal((0, wants == "Foe" ? 3 : 0, wants == "Foe" ? 0 : 3), (Damage(game, mine), Damage(game, foe), loyalty - Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData("Human Pirate", "1/2")]
    [InlineData("Warlock", "1/2")]
    [InlineData("Bear", "4/2")]
    public void Take_the_Fall_takes_four_power_with_an_outlaw_and_draws(string type, string size)
    {
        var game = Start(new Do("Foe"));
        Mine(game, type: type);
        var foe = Foe(game, 5, 2, type: "Rogue");
        Play(game, "Take the Fall", "{U}");
        Assert.Equal((size, 1), (PT(game, foe), Hand(game)));
        Turn(game, P1);
        Assert.Equal("5/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Bear", "{1}", Zone.Graveyard, 1)]
    [InlineData("Bear", "{2}", Zone.Battlefield, 0)]
    [InlineData("Bird", "{3}", Zone.Graveyard, 3)]
    [InlineData("Bird", "{4}", Zone.Battlefield, 0)]
    public void Dazzling_Denial_asks_two_mana_and_with_a_Bird_four(string type, string has, Zone zone, int left)
    {
        var game = Start();
        Mine(game, type: type);
        Foe(game, type: "Bird");
        Turn(game, P1);
        var spell = Cast(game, Rock(), P1, settle: false);
        Pool(game, has, P1);
        Play(game, "Dazzling Denial", "{1}{U}");
        Assert.Equal((zone, left), (In(game, spell), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Library)]
    public void Failed_Fording_returns_something_and_with_a_Desert_surveils(bool mine, Zone zone)
    {
        var game = Start(new Do("Foe|Deep"));
        game.Emit(new Tapped(Put(game, "Desert", mine ? P0 : P1)));
        var (foe, deep) = (Foe(game), Top(game, Body("Deep")));
        Play(game, "Failed Fording", "{1}{U}");
        Assert.Equal((Zone.Hand, zone), (In(game, foe), In(game, deep)));
    }

    [Theory]
    [InlineData("Warrior", true, "20:18")]
    [InlineData("Warrior", false, "20:18")]
    [InlineData("Bear", true, "20:20")]
    public void Diplomacy_of_the_Wastes_takes_a_nonland_card_and_a_Warrior_two_life(string type, bool cards, string lives)
    {
        var notes = new Noting(new Do("P1|Rock"));
        var game = Start(notes);
        Mine(game, type: type);
        Foe(game, type: "Warrior");
        if (cards) foreach (var card in new[] { Rock(), Bear, Named("Forest") }) Hold(game, card, P1);
        Play(game, "Diplomacy of the Wastes", "{2}{B}");
        Assert.Equal((lives, cards ? "Forest|Test Bear" : "", cards ? "Rock" : ""), (Lives(game), InHand(game, P1), Graveyard(game, P1)));
        if (cards) Assert.Equal("Rock|Test Bear", notes.Offered[^1]);
    }

    [Theory]
    [InlineData("Raccoon", true, "Forest", Zone.Graveyard)]
    [InlineData("Raccoon", false, "Rock", Zone.Hand)]
    [InlineData("Bear", true, "Rock", Zone.Hand)]
    public void Take_Out_the_Trash_lets_a_Raccoon_trade_a_card(string type, bool yes, string hand, Zone zone)
    {
        var game = Start(new Do("Foe", yes: yes));
        Mine(game, type: type);
        Foe(game, name: "Other", type: "Raccoon");
        var (foe, rock) = (Foe(game, 5, 5), Hold(game, Rock()));
        Play(game, "Take Out the Trash", "{1}{R}");
        Assert.Equal((3, hand, zone), (Damage(game, foe), InHand(game), In(game, rock)));
    }

    [Fact]
    public void Take_Out_the_Trash_burns_a_planeswalker()
    {
        var game = Start(new Do("Walker"));
        var walker = Put(game, Walker(), P1);
        var loyalty = Counters(game, walker, "loyalty");
        Play(game, "Take Out the Trash", "{1}{R}");
        Assert.Equal(3, loyalty - Counters(game, walker, "loyalty"));
    }

    [Theory]
    [InlineData("Mouse", "3/2")]
    [InlineData("Bear", "2/2")]
    public void Might_of_the_Meek_gives_trample_and_with_a_Mouse_power(string type, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Mine(game, name: "Other", type: type);
        Foe(game, type: "Mouse");
        Play(game, "Might of the Meek", "{R}");
        Assert.Equal((size, true, 1), (PT(game, mine), Has(game, mine, "Trample"), Hand(game)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData("Assassin", true)]
    [InlineData("Bear", false)]
    public void Outlaws_Fury_pumps_and_lends_a_card_until_the_end_of_your_next_turn(string type, bool lends)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, type: type), Foe(game, type: "Pirate"));
        var top = Top(game, Rock());
        Play(game, "Outlaws' Fury", "{2}{R}");
        Assert.Equal(("4/2", "2/2", lends ? Zone.Exile : Zone.Library, lends), (PT(game, mine), PT(game, foe), In(game, top), CanCast(game, top)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("2/2", lends), (PT(game, mine), CanCast(game, top)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Theory]
    [InlineData("Vampire", 3, 1, "22:18")]
    [InlineData("Vampire", 1, 0, "22:18")]
    [InlineData("Bear", 3, 1, "20:20")]
    public void Arterial_Flow_makes_them_discard_two_and_a_Vampire_drains(string type, int held, int left, string lives)
    {
        var game = Start();
        Mine(game, type: type);
        Foe(game, type: "Vampire");
        for (var i = 0; i < held; i++) Hold(game, Rock(), P1);
        Hold(game, Rock());
        Play(game, "Arterial Flow", "{1}{B}{B}");
        Assert.Equal((left, 1, lives), (Hand(game, P1), Hand(game), Lives(game)));
    }

    /// <summary>Modifies a creature of player 0's: with a counter, or with an Aura or Equipment of this player's; or a creature of player 1's.</summary>
    static void Modify(Game game, ObjectId mine, ObjectId foe, string with)
    {
        if (with is "counter" or "their creature") Count(game, with == "counter" ? mine : foe, "charge", 1);
        else if (with != "nothing")
        {
            var what = Rock("Worn") with { Types = [with.Contains("Aura") ? "Enchantment" : "Artifact"], Subtypes = [with.Contains("Aura") ? "Aura" : "Equipment"] };
            game.Emit(new Attached(Put(game, what, with.StartsWith("their") ? P1 : P0), mine));
        }
    }

    [Theory]
    [InlineData("counter", true)]
    [InlineData("Aura", true)]
    [InlineData("Equipment", true)]
    [InlineData("their Equipment", true)]
    [InlineData("their Aura", false)]
    [InlineData("their creature", false)]
    public void Kamis_Flare_also_burns_its_controller_with_a_modified_creature(string with, bool burns)
    {
        var game = Start(new Do("Foe"));
        var (mine, other, foe) = (Mine(game), Foe(game, name: "Other"), Foe(game));
        Modify(game, mine, other, with);
        Play(game, "Kami's Flare", "{1}{R}");
        Assert.Equal((Zone.Graveyard, burns ? "20:18" : "20:20"), (In(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("counter", 1)]
    [InlineData("their Aura", 0)]
    [InlineData("their creature", 0)]
    public void Ambitious_Assault_pumps_and_with_a_modified_creature_draws(string with, int cards)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Modify(game, mine, foe, with);
        Play(game, "Ambitious Assault", "{2}{R}");
        Assert.Equal(("4/2", "2/2", cards), (PT(game, mine), PT(game, foe), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, false, "Battlefield,Graveyard")]
    [InlineData(false, true, "Graveyard,Graveyard")]
    public void Calming_Verse_destroys_their_enchantments_and_with_an_untapped_land_yours(bool tapped, bool both, string zones)
    {
        var game = Start();
        ObjectId[] all = [Put(game, Aura(), P0), Put(game, Aura(), P1)];
        var land = Put(game, "Evolving Wilds");
        Put(game, "Evolving Wilds", P1);
        if (tapped) game.Emit(new Tapped(land));
        Play(game, "Calming Verse", "{3}{G}");
        Assert.Equal((zones, !both), (Zones(game, all), Tapped(game, land)));
    }

    [Theory]
    [InlineData("Liliana", true, 1)]
    [InlineData("Jace", true, 2)]
    [InlineData("Liliana", false, 2)]
    public void Lilianas_Triumph_takes_a_creature_and_with_Liliana_a_card(string type, bool mine, int cards)
    {
        var game = Start(null, new Do("Other"));
        Put(game, Walker(type: type), mine ? P0 : P1);
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, name: "Other")];
        Hold(game, Rock(), P1);
        Hold(game, Rock(), P1);
        Play(game, "Liliana's Triumph", "{1}{B}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard", cards), (Zones(game, all), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "Chandra", 5)]
    [InlineData("Foe", "Jace", 3)]
    [InlineData("Theirs", "Chandra", 5)]
    public void Chandras_Triumph_burns_harder_with_Chandra(string wants, string type, int damage)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        Put(game, Walker(type: type), P0);
        Mine(game);
        var (foe, walker) = (Foe(game, 2, 9), Put(game, Walker("Theirs", "Chandra"), P1));
        var loyalty = Counters(game, walker, "loyalty");
        Play(game, "Chandra's Triumph", "{1}{R}");
        Assert.Equal(("Foe|Theirs", damage), (notes.Offered[0], wants == "Foe" ? Damage(game, foe) : loyalty - Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData("Jace", 3)]
    [InlineData("Chandra", 2)]
    public void Jaces_Triumph_draws_three_with_Jace(string type, int cards)
    {
        var game = Start();
        Put(game, Walker(type: type), P0);
        Put(game, Walker(type: "Jace"), P1);
        Play(game, "Jace's Triumph", "{2}{U}");
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("Huatli", "6/2")]
    [InlineData("Jace", "4/2")]
    public void Huatlis_Spurring_gives_four_with_Huatli(string type, string size)
    {
        var game = Start(new Do("Foe"));
        Put(game, Walker(type: type), P0);
        Put(game, Walker(type: "Huatli"), P1);
        var foe = Foe(game);
        Play(game, "Huatli's Spurring", "{R}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("{U}", "New", "Rock")]
    [InlineData("{G}", "Rock", "")]
    public void Statute_of_Denial_counters_and_with_a_blue_creature_loots(string cost, string hand, string discarded)
    {
        var game = Start(new Do("Foreign|Rock"));
        Mine(game, cost: cost);
        Foe(game, cost: "{U}");
        Hold(game, Rock());
        Top(game, Body("New"));
        Turn(game, P1);
        var spell = Cast(game, Rock("Foreign"), P1, settle: false);
        Play(game, "Statute of Denial", "{2}{U}{U}");
        Assert.Equal((Zone.Graveyard, hand, string.Join("|", new[] { discarded, "Statute of Denial" }.Where(x => x != ""))), (In(game, spell), InHand(game), Graveyard(game)));
    }

    [Theory]
    [InlineData(4, 2, "24:20")]
    [InlineData(3, 5, "20:20")]
    public void Undercitys_Embrace_takes_a_creature_and_a_strong_one_of_yours_gains_life(int mine, int theirs, string lives)
    {
        var game = Start(new Do("P1"), new Do("Weak"));
        Mine(game, mine);
        ObjectId[] foes = [Foe(game, theirs), Foe(game, name: "Weak")];
        Play(game, "Undercity's Embrace", "{2}{B}");
        Assert.Equal(("Battlefield,Graveyard", lives), (Zones(game, foes), Lives(game)));
    }

    [Theory]
    [InlineData("Foe", true, Zone.Hand)]
    [InlineData("Mine", true, Zone.Graveyard)]
    [InlineData("Foe", false, Zone.Graveyard)]
    public void Clear_the_Stage_returns_a_creature_card_when_a_strong_one_is_left(string wants, bool yes, Zone zone)
    {
        var game = Start(new Do(wants + "|Dead", yes: yes));
        var (mine, foe, dead) = (Mine(game, 4, 4), Foe(game, 5, 5), Bury(game, Body("Dead")));
        Play(game, "Clear the Stage", "{4}{B}");
        Assert.Equal((wants == "Foe" ? "2/2" : "1/1", zone), (PT(game, wants == "Foe" ? foe : mine), In(game, dead)));
        Turn(game, P1);
        Assert.Equal(("4/4", "5/5"), (PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(3, 2)]
    public void Entish_Restoration_trades_a_land_for_two_or_with_a_strong_creature_three(int power, int found)
    {
        var game = Start(new Do("Island|Forest"));
        Mine(game, power);
        Foe(game, 5);
        var lands = Lands(game, 2, "Island");
        Play(game, "Entish Restoration", "{2}{G}", settle: false);
        Assert.Equal("Battlefield,Battlefield", Zones(game, lands));
        Settle(game);
        Assert.Equal((1, found, found), (On(game, "Island"), On(game, "Forest"), game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Tapped)));
    }

    [Theory]
    [InlineData(8, true, 1)]
    [InlineData(7, false, 0)]
    public void Anticognition_counters_for_sure_and_scries_when_their_graveyard_is_full(int buried, bool countered, int scries)
    {
        var game = Start();
        for (var i = 0; i < buried; i++) Bury(game, Rock(), P1);
        for (var i = 0; i < 9; i++) Bury(game, Rock());
        Turn(game, P1);
        var spell = Cast(game, Bear, P1, settle: false);
        Pool(game, "{2}", P1);
        Play(game, "Anticognition", "{1}{U}");
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, scries, countered ? 2 : 0), (In(game, spell), game.State.ThisTurnEventList.Count(x => x is Scryed { Surveil: false }), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData("Creature", true)]
    [InlineData("Planeswalker", true)]
    [InlineData("Artifact", false)]
    public void Anticognition_counters_a_creature_or_planeswalker_spell_that_is_not_paid_for(string type, bool can)
    {
        var game = Start();
        Turn(game, P1);
        var spell = Cast(game, Thing("Thing", "{1}", type) with { Loyalty = type == "Planeswalker" ? 3 : null }, P1, settle: false);
        Pool(game, "{1}", P1);
        var it = Hold(game, Named("Anticognition"));
        Assert.Equal(can, Way(game, it, "{1}{U}") is not null);
        if (!can) return;
        Spend(game, it, "{1}{U}");
        Assert.Equal(Zone.Graveyard, In(game, spell));
    }

    // ---- Cards in hands and graveyards ----------------------------------------------------------------------

    [Theory]
    [InlineData(5, "A|B", 2, true)]
    [InlineData(4, "A|B", 2, false)]
    [InlineData(6, "", 0, false)]
    [InlineData(7, "", 0, true)]
    public void Illuminate_History_trades_cards_and_raises_a_Spirit_from_a_full_graveyard(int buried, string discards, int count, bool raised)
    {
        var game = Start(new Do(discards, few: true));
        for (var i = 0; i < buried; i++) Bury(game, Rock());
        for (var i = 0; i < 9; i++) Bury(game, Rock(), P1);
        ObjectId[] held = [Hold(game, Body("A")), Hold(game, Body("B")), Hold(game, Body("C"))];
        Play(game, "Illuminate History", "{2}{R}{R}");
        Assert.Equal((3, count, raised ? "3/2 White Red Creature Spirit" : ""), (Hand(game), held.Count(x => In(game, x) == Zone.Graveyard), Made(game)));
        Assert.Equal(Zone.Hand, In(game, held[2]));
    }

    [Theory]
    [InlineData("Night", "3/2")]
    [InlineData("Day", "14/13")]
    public void Olivias_Midnight_Ambush_is_far_worse_at_night(string when, string size)
    {
        var game = Start(new Do("Foe"));
        game.SetDayNight(when);
        var foe = Foe(game, 16, 15);
        Play(game, "Olivia's Midnight Ambush", "{1}{B}");
        Assert.Equal(size, PT(game, foe));
        Assert.Equal(when, game.State.DayNight);
        Turn(game, P1);
        Assert.Equal("16/15", PT(game, foe));
    }

    [Theory]
    [InlineData(2, Zone.Hand, 2)]
    [InlineData(1, Zone.Graveyard, 1)]
    public void Pulse_of_the_Grid_comes_back_while_they_hold_more_cards(int theirs, Zone zone, int hand)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Hold(game, Rock(), P1);
        var it = Play(game, "Pulse of the Grid", "{1}{U}{U}");
        Assert.Equal((zone, hand, 38), (In(game, it), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true, "C|D|E")]
    [InlineData(false, "A|B|C|Held")]
    public void Plan_the_Heist_surveils_with_an_empty_hand_and_draws_three(bool empty, string hand)
    {
        var game = Start(new Do("A|B", few: true));
        Stack(game, P0, Rock("A"), Rock("B"), Rock("C"), Rock("D"), Rock("E"));
        if (!empty) Hold(game, Rock("Held"));
        Play(game, "Plan the Heist", "{2}{U}{U}");
        Assert.Equal((hand, empty ? "A|B|Plan the Heist" : "Plan the Heist"), (InHand(game), Graveyard(game)));
    }

    [Fact]
    public void Plan_the_Heist_is_plotted_for_a_later_turn()
    {
        var game = Start();
        var it = Spend(game, "Plan the Heist", "{3}{U}", "plot", exact: true);
        Assert.Equal((Zone.Exile, true), (In(game, it), Way(game, it, "", "plotted") is null));
        Turn(game, P1);
        Assert.Null(Way(game, it, "", "plotted"));
        Turn(game, P0);
        Spend(game, it, "", "plotted");
        Assert.Equal((3, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    // ---- What has happened this turn ------------------------------------------------------------------------

    [Theory]
    [InlineData("before", 1)]
    [InlineData("in response", 1)]
    [InlineData("by them", 0)]
    [InlineData("last turn", 0)]
    public void Slick_Sequence_draws_when_you_have_cast_another_spell(string when, int cards)
    {
        var game = Start(new Do("P1"));
        if (when is "before" or "last turn") Cast(game, Spark());
        if (when == "by them") Cast(game, Spark(), P1);
        if (when == "last turn") Turn(game, P1);
        Play(game, "Slick Sequence", "{U}{R}", settle: false);
        if (when == "in response") Cast(game, Spark(), settle: false);
        Settle(game);
        Assert.Equal(("20:18", cards), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Fungal_Rebirth_returns_a_permanent_card_and_makes_Saprolings_when_a_creature_died(bool died, int tokens)
    {
        var notes = new Noting(new Do("Old"));
        var game = Start(notes);
        foreach (var card in new[] { Rock("Old"), Spark(), Named("Forest") }) Bury(game, card);
        var foe = Foe(game);
        Dies(game, died ? foe : Put(game, Rock(), P1));
        Play(game, "Fungal Rebirth", "{2}{G}");
        Assert.Equal(("Forest|Old", "Old", tokens), (notes.Offered[0], InHand(game), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Saproling", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData("none", 24)]
    [InlineData("one", 28)]
    [InlineData("two", 28)]
    [InlineData("last turn", 24)]
    public void Life_Goes_On_gains_eight_when_a_creature_died(string dead, int life)
    {
        var game = Start();
        if (dead != "none") Dies(game, Foe(game));
        if (dead == "two") Dies(game, Mine(game));
        if (dead == "last turn") Turn(game, P1);
        Play(game, "Life Goes On", "{G}");
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("yours", 1)]
    [InlineData("theirs", 0)]
    [InlineData("a Rock", 0)]
    public void Thoughtweft_Charge_draws_when_a_creature_came_under_your_control(string came, int cards)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Turn(game, P1);
        if (came == "theirs") Foe(game);
        else Put(game, came == "yours" ? Body("New") : Rock(), P0);
        Play(game, "Thoughtweft Charge", "{1}{G}");
        Assert.Equal(("5/5", cards), (PT(game, mine), Hand(game)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(1, 1, false)]
    public void Lavaball_Trap_is_cheaper_when_they_had_two_lands_enter(int theirs, int yours, bool cheaper)
    {
        var game = Start(new Do("Plains|Island"));
        ObjectId[] old = [.. Lands(game, 1, "Plains", P1), .. Lands(game, 1, "Island", P1)];
        Turn(game, P1);
        Lands(game, theirs, "Swamp", P1);
        Lands(game, yours, "Swamp");
        ObjectId[] bodies = [Mine(game), Foe(game), Foe(game, 5, 5)];
        var it = Hold(game, Named("Lavaball Trap"));
        Assert.Equal(cheaper, Way(game, it, "{3}{R}{R}", "alt") is not null);
        Spend(game, it, cheaper ? "{3}{R}{R}" : "{6}{R}{R}", cheaper ? "alt" : null, exact: true);
        Assert.Equal(("Graveyard,Graveyard", "Graveyard,Graveyard,Battlefield", 4, "20:20"), (Zones(game, old), Zones(game, bodies), Damage(game, bodies[2]), Lives(game)));
    }

    [Theory]
    [InlineData("{G}", true, true)]
    [InlineData("{R}", true, false)]
    [InlineData("{G}", false, false)]
    public void Permafrost_Trap_is_cheaper_when_they_had_a_green_creature_enter(string cost, bool theirs, bool cheaper)
    {
        var game = Start(new Do("A|B"));
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        foreach (var foe in foes.Skip(1)) game.Emit(new Tapped(foe));
        Turn(game, P1);
        Put(game, Body("New", cost: cost), theirs ? P1 : P0);
        var it = Hold(game, Named("Permafrost Trap"));
        Assert.Equal(cheaper, Way(game, it, "{U}", "alt") is not null);
        Spend(game, it, cheaper ? "{U}" : "{2}{U}{U}", cheaper ? "alt" : null, exact: true);
        string Untapped() => string.Join(" ", foes.Select(x => Tapped(game, x) ? "-" : game.State.Object(x).Card.Name));
        Assert.Equal("- - -", Untapped());
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("- - C", Untapped());
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("A B C", Untapped());
    }

    [Theory]
    [InlineData("yours returned", 2)]
    [InlineData("yours died", 2)]
    [InlineData("theirs died", 1)]
    [InlineData("none", 1)]
    public void Thats_Rough_Buddy_puts_two_counters_when_a_creature_left_you(string left, int counters)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (left == "yours returned")
        {
            game.MoveToZone(Mine(game), Zone.Library);
            Settle(game);
        }
        if (left == "yours died") Dies(game, Mine(game));
        if (left == "theirs died") Dies(game, Foe(game, name: "Other"));
        Play(game, "That's Rough Buddy", "{1}{W}");
        Assert.Equal((counters, 1), (Counters(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Sold_Out_leaves_a_Clue_for_a_creature_dealt_damage(bool hit, int clues)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 2, 5), Foe(game, 2, 5, "Other"));
        Hit(game, other, hit ? foe : other, 1);
        Play(game, "Sold Out", "{3}{B}");
        Assert.Equal((Zone.Exile, clues), (In(game, foe), On(game, "Clue")));
        if (!hit) return;
        Pay(game, Tokens(game).Single().Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Mindbreak_Trap_is_free_after_three_spells_and_exiles_any_number(int spells, bool free)
    {
        var game = Start(new Do("S0|Inferno Titan|Carnage Tyrant"));
        Turn(game, P1);
        Cast(game, Spark());
        ObjectId[] cast = [Cast(game, "Carnage Tyrant", P1, settle: false), .. Enumerable.Range(0, spells - 1).Select(i => Cast(game, Spark($"S{i}"), P1, settle: false))];
        var it = Hold(game, Named("Mindbreak Trap"));
        Assert.Equal(free, Way(game, it, "", "alt") is not null);
        Spend(game, it, free ? "" : "{2}{U}{U}", free ? "alt" : null, exact: true);
        Assert.Equal(free ? "Exile,Exile,Graveyard" : "Exile,Exile", Zones(game, cast));
    }

    [Theory]
    [InlineData("Unsummon", true)]
    [InlineData("Murder", false)]
    public void Ricochet_Trap_turns_a_spell_aside_and_is_cheaper_after_a_blue_one(string spell, bool cheaper)
    {
        var game = Start(new Do(spell + "|Foe"), new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, spell, P1, settle: false);
        var it = Hold(game, Named("Ricochet Trap"));
        Assert.Equal(cheaper, Way(game, it, "{R}", "alt") is not null);
        Spend(game, it, cheaper ? "{R}" : "{3}{R}", cheaper ? "alt" : null, exact: true);
        Assert.Equal((Zone.Battlefield, cheaper ? Zone.Hand : Zone.Graveyard), (In(game, mine), In(game, foe)));
    }

    [Theory]
    [InlineData("A|B", false)]
    [InlineData("A", true)]
    public void Ricochet_Trap_needs_a_spell_with_a_single_target(string targets, bool can)
    {
        var game = Start(null, new Do(targets, few: true));
        Foe(game, name: "A");
        Foe(game, name: "B");
        Turn(game, P1);
        Cast(game, "Ghostform", P1, settle: false);
        Assert.Equal(can, Way(game, Hold(game, Named("Ricochet Trap")), "{R}", "alt") is not null);
    }

    [Theory]
    [InlineData("{B}", "before", "20:17")]
    [InlineData("{B}", "in response", "20:17")]
    [InlineData("{R}", "before", "20:20")]
    [InlineData("{B}", "by them", "20:20")]
    public void Soul_Reap_costs_three_life_after_another_black_spell(string cost, string when, string lives)
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        var foe = Foe(game, cost: "{W}");
        Foe(game, name: "Green");
        if (when != "in response") Cast(game, Spark(cost: cost), when == "before" ? P0 : P1);
        Play(game, "Soul Reap", "{1}{B}", settle: false);
        if (when == "in response") Cast(game, Spark(cost: cost), settle: false);
        Settle(game);
        Assert.Equal(("Foe", Zone.Graveyard, lives), (notes.Offered[0], In(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("{W}", true, true)]
    [InlineData("{U}", true, false)]
    [InlineData("{W}", false, false)]
    public void Patricians_Scorn_is_free_after_another_white_spell(string cost, bool yours, bool free)
    {
        var game = Start();
        ObjectId[] all = [Put(game, Aura(), P0), Put(game, Aura(), P1), Foe(game)];
        Cast(game, Spark(cost: cost), yours ? P0 : P1);
        var it = Hold(game, Named("Patrician's Scorn"));
        Assert.Equal(free, Costless(game, it) is not null);
        if (free)
        {
            game.Take(Costless(game, it), P0);
            Settle(game);
        }
        else Spend(game, it, "{3}{W}", exact: true);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, all));
    }

    /// <summary>A way to cast a card with no mana at all.</summary>
    static CastSpell Costless(Game game, ObjectId card) => Way(game, card, "", "alt") ?? Way(game, card, "", "free");

    [Theory]
    [InlineData("instant", "Mine|Foe", "3/2", 3)]
    [InlineData("creature", "Mine|Foe", "2/2", 2)]
    [InlineData("theirs", "Mine|Foe", "2/2", 2)]
    [InlineData("instant", "Mine", "3/2", 0)]
    public void Burrog_Barrage_pumps_after_another_instant_or_sorcery_and_strikes(string before, string wants, string size, int damage)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, foe) = (Mine(game), Foe(game, 2, 9));
        Cast(game, before == "creature" ? Body("Other") : Spark(), before == "theirs" ? P1 : P0);
        Play(game, "Burrog Barrage", "{1}{G}");
        Assert.Equal((size, damage, 0), (PT(game, mine), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("{2}", "Rock", 0, "1/1 White Creature Human Soldier")]
    [InlineData("{2}", "Forest", 0, "")]
    [InlineData("{3}", "Rock", 1, "")]
    public void Sound_the_Trumpets_counters_and_recruits_for_something_cheap(string cost, string held, int cards, string made)
    {
        var game = Start(new Do("Foreign|" + held));
        var it = Hold(game, Named("Sound the Trumpets"));
        Hold(game, held == "Rock" ? Rock() : Named("Forest"));
        Top(game, Body("New"));
        Turn(game, P1);
        var spell = Cast(game, Rock("Foreign", cost), P1, settle: false);
        Spend(game, it, "{1}{U}{U}", exact: true);
        Assert.Equal((Zone.Graveyard, made, cards == 1 ? held : "New"), (In(game, spell), Made(game), InHand(game)));
    }

    [Theory]
    [InlineData("Jace's Ingenuity", "P1", "{R}", "20:16")]
    [InlineData("Jace's Ingenuity", "P0", "{R}", "18:20")]
    [InlineData("Think Twice", "P1", null, "20:18")]
    public void Runeflare_Trap_burns_for_the_cards_in_hand_and_is_cheaper_after_three_draws(string draws, string who, string cheaper, string lives)
    {
        var game = Start(new Do(who));
        Hold(game, Rock(), P1);
        var it = Hold(game, Named("Runeflare Trap"));
        Hold(game, Rock());
        Hold(game, Rock());
        Cast(game, draws, P1);
        Assert.Equal(cheaper is not null, Way(game, it, "{R}", "alt") is not null);
        Spend(game, it, cheaper ?? "{4}{R}{R}", cheaper is null ? null : "alt", exact: true);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Divination", 5)]
    [InlineData("Think Twice", 3)]
    public void Galvanize_burns_harder_after_two_draws(string draws, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        Cast(game, "Jace's Ingenuity", P1);
        Cast(game, draws);
        Play(game, "Galvanize", "{1}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Needlebite_Trap_drains_and_is_cheaper_after_they_gained_life(bool theirs)
    {
        var game = Start(new Do("P1"));
        Cast(game, "Angel's Mercy", theirs ? P1 : P0);
        At(game, P0, 20);
        At(game, P1, 20);
        var it = Hold(game, Named("Needlebite Trap"));
        Assert.Equal(theirs, Way(game, it, "{B}", "alt") is not null);
        Spend(game, it, theirs ? "{B}" : "{5}{B}{B}", theirs ? "alt" : null, exact: true);
        Assert.Equal("25:15", Lives(game));
    }

    [Theory]
    [InlineData("Deadly Brew", "{B}{G}", "Creature", true, Zone.Hand)]
    [InlineData("Deadly Brew", "{B}{G}", "Planeswalker", true, Zone.Hand)]
    [InlineData("Deadly Brew", "{B}{G}", "", true, Zone.Graveyard)]
    [InlineData("Rise of the Witch-king", "{2}{B}{G}", "Creature", true, Zone.Battlefield)]
    [InlineData("Rise of the Witch-king", "{2}{B}{G}", "Planeswalker", true, Zone.Graveyard)]
    [InlineData("Rise of the Witch-king", "{2}{B}{G}", "Creature", false, Zone.Graveyard)]
    public void A_sacrifice_of_yours_returns_another_permanent_card(string card, string mana, string type, bool yes, Zone zone)
    {
        var notes = new Noting(new Do("Given|Old", yes: yes));
        var game = Start(notes, new Do("Weak"));
        var given = type == "" ? default : Put(game, type == "Creature" ? Body("Given") : Walker("Given"), P0);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Weak")];
        ObjectId[] dead = [Bury(game, Rock("Old")), Bury(game, Named("Forest")), Bury(game, Spark())];
        Play(game, card, mana);
        Assert.Equal(("Battlefield,Graveyard", zone), (Zones(game, foes), In(game, dead[0])));
        var gives = type == "Creature" || type != "" && card == "Deadly Brew";
        if (type != "") Assert.Equal(gives ? Zone.Graveyard : Zone.Battlefield, In(game, given));
        if (gives && yes) Assert.Equal("Forest|Old", notes.Offered[^1]);
    }

    // ---- Counters on the creature ---------------------------------------------------------------------------

    [Theory]
    [InlineData("charge", true)]
    [InlineData(null, false)]
    public void Revelation_of_Power_gives_a_creature_with_a_counter_flying_and_lifelink(string counter, bool more)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Count(game, other, "+1/+1", 1);
        if (counter is not null) Count(game, mine, counter, 1);
        Play(game, "Revelation of Power", "{1}{W}");
        Assert.Equal(("4/4", more, more), (PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Lifelink")));
        Turn(game, P1);
        Assert.Equal(("2/2", false, false), (PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Lifelink")));
    }

    [Theory]
    [InlineData("+1/+1", "1/1 Green Creature Snake")]
    [InlineData("charge", "")]
    public void Rite_of_the_Serpent_leaves_a_Snake_for_a_creature_with_a_plus_counter(string counter, string made)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Count(game, foe, counter, 1);
        Count(game, other, "+1/+1", 1);
        Play(game, "Rite of the Serpent", "{4}{B}{B}");
        Assert.Equal((Zone.Graveyard, made, ""), (In(game, foe), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("+1/+1", 1)]
    [InlineData("charge", 0)]
    public void Dual_Sun_Technique_gives_double_strike_and_draws_for_a_plus_counter(string counter, int cards)
    {
        var notes = new Noting(new Do("Mine"));
        var game = Start(notes);
        var mine = Mine(game);
        Foe(game);
        Count(game, mine, counter, 1);
        Play(game, "Dual-Sun Technique", "{1}{W}");
        Assert.Equal(("Mine", true, cards), (notes.Offered[0], Has(game, mine, "DoubleStrike"), Hand(game)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    // ---- Siblings of what was mended ------------------------------------------------------------------------

    [Fact]
    public void Legion_Loyalists_battalion_gets_even_later_creatures_past_tokens()
    {
        var game = Start();
        ObjectId[] band = [Put(game, "Legion Loyalist"), Mine(game), Mine(game)];
        var (token, foe) = (Put(game, Body("Token") with { IsToken = true }, P1), Foe(game));
        Combat(game, Step.BeginCombat, band);
        Combat(game, Step.DeclareAttackers, band);
        game.Emit(new CombatEnded());
        var late = Mine(game, name: "Late");
        Assert.Equal((false, "Foe"), (Has(game, late, "Trample"), Blocks(game, [late], (token, late), (foe, late))));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Token", Blocks(game, [late], (token, late)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Into_the_Flood_Maw_is_promised_only_where_there_is_a_target(bool rock, int fish)
    {
        var game = Start(new Do("Rock|Foe", no: rock ? null : "gift"));
        var it = Put(game, rock ? Rock() : Body("Foe"), P1);
        Play(game, "Into the Flood Maw", "{U}");
        Assert.Equal((Zone.Hand, fish), (In(game, it), game.State.Battlefield.Count(x => x.IsToken && x.Controller == P1)));
    }

    [Fact]
    public void Peerless_Recycling_promises_nothing_for_a_lone_card()
    {
        var game = Start();
        Bury(game, Rock());
        Play(game, "Peerless Recycling", "{1}{G}");
        Assert.Equal(("Rock", 0), (InHand(game), Hand(game, P1)));
    }

    [Fact]
    public void Long_Rivers_Pull_cannot_be_cast_at_nothing()
    {
        var game = Start();
        var it = Hold(game, Named("Long River's Pull"));
        Assert.False(CanCast(game, it));
        Put(game, Rock(), P1);
        Assert.False(CanCast(game, it));
    }

    [Theory]
    [InlineData("Recoil", "{1}{U}{B}")]
    [InlineData("Dinrova Horror", "{4}{U}{B}")]
    [InlineData("Ashiok, Nightmare Muse", "{3}{U}{B}")]
    public void That_player_is_the_owner_of_what_returned(string card, string mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Give(game, foe, P0);
        Hold(game, Rock(), P1);
        Hold(game, Rock());
        var it = Play(game, card, mana);
        if (card.StartsWith("Ashiok")) Use(game, it, "return target nonland permanent");
        Assert.Equal((false, 1, 1), (In(game, foe) == Zone.Battlefield, Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Blazing Shoal", "{3}{R}", "5/2", "20:20")]
    [InlineData("Nourishing Shoal", "{3}{G}", "2/2", "24:20")]
    [InlineData("Sickening Shoal", "{B}", "1/1", "20:20")]
    public void A_Shoal_is_as_large_as_the_card_exiled_for_it(string card, string cost, string size, string lives)
    {
        var game = Start(new Do("Fuel|Foe"));
        var foe = Foe(game);
        var it = Hold(game, Named(card));
        var fuel = Hold(game, Body("Fuel", cost: cost == "{3}{R}" ? "{2}{R}" : cost));
        Hold(game, Rock(cost: "{1}"));
        Spend(game, it, "", "alt");
        Assert.Equal((Zone.Exile, size, lives), (In(game, fuel), PT(game, foe), Lives(game)));
    }

    [Fact]
    public void Shining_Shoal_turns_as_much_damage_aside_as_the_card_exiled_costs()
    {
        var game = Start(new Do("Fuel|Foe|P1"), new Do("P0"));
        var it = Hold(game, Named("Shining Shoal"));
        Hold(game, Body("Fuel", cost: "{1}{W}"));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Spend(game, it, "", "alt");
        Assert.Equal("19:18", Lives(game));
    }

    [Theory]
    [InlineData("Carnage Tyrant", "{4}{G}{G}", Zone.Battlefield, 6)]
    [InlineData("Combust", "{1}{R}", Zone.Graveyard, 2)]
    public void Mana_Sculpt_pays_for_a_spell_that_cannot_be_countered(string card, string cost, Zone zone, int mana)
    {
        var game = Start(new Do(card), new Do("Wizard"));
        Mine(game, 2, 6, "Wizard", "Wizard", "{U}");
        Turn(game, P1);
        var spell = Spend(game, card, cost, by: P1, settle: false);
        Play(game, "Mana Sculpt", "{1}{U}{U}");
        Assert.Equal(zone, In(game, spell));
        var before = Added(game);
        Turn(game, P0);
        Assert.Equal(before + mana, Added(game));
    }
}
