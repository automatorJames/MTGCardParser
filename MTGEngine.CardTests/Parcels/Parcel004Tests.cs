using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel004Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Robot => Thing("Robot", "{2}", "Artifact", "Creature");

    static CardDefinition Walker => Thing("Walker", "{3}", "Planeswalker");

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId PutToken(Game game, string name, int power, int toughness) => Put(game, Creature(name, power, toughness) with { IsToken = true }, P0);

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static ObjectId Token(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).First(x => Now(game, x.Id).Subtypes.Contains(subtype)).Id;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int PoolOf(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static int Milled(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Scried(Game game) => game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count);

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    /// <summary>One's own or the other's next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, player);
    }

    /// <summary>Casts a card from the hand with just this mana, all of which it must take: what X or sunburst is for.</summary>
    static ObjectId Spending(Game game, string name, string mana)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Assert.True(Castable(game, card, mana), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Assert.Equal(0, PoolOf(game));
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    /// <summary>Whether a creature may block an attacker in the combat of the player whose turn it is.</summary>
    static bool Blocks(Game game, ObjectId blocker, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], (blocker, attacker));
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = game.State.Object(blocker).Blocking == attacker;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    /// <summary>Whether a creature may attack.</summary>
    static bool Attacks(Game game, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [attacker]);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    /// <summary>Whether Murder could be cast by a player: whether there is a creature for them to target.</summary>
    static bool Murderable(Game game, PlayerId by) => CanCast(game, Held(game, Named("Murder"), by), by);

    /// <summary>Answers each choice of targets with the next of <paramref name="wants"/>, and the rest like <see cref="CardPlay.Do"/>.</summary>
    sealed class InTurn(params string[] wants) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(decision is ChooseTargets && _asked < wants.Length ? wants[_asked++] : "").Decide(state, decision);
    }

    /// <summary>Gives up so many counters of each permanent named, however that is asked.</summary>
    sealed class Sharing(params (string Name, int Count)[] shares) : IDecisionMaker
    {
        readonly List<string> _left = [.. shares.SelectMany(x => Enumerable.Repeat(x.Name, x.Count))];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets { Prompt: var prompt } from when prompt.Contains("counter"):
                    var picks = _left.Take(from.Max).ToList();
                    _left.RemoveRange(0, picks.Count);
                    return DecisionResponse.Of(picks.Select(name => from.Candidates.First(x => x.IsObject && state.Object(x.Object.Value).Card.Name == name)));
                case ChooseNumber { Prompt: var asked } number when asked.Contains("counter"):
                    return new DecisionResponse(Number: shares.Where(x => asked.Contains(x.Name)).Sum(x => x.Count));
                default:
                    return new Do().Decide(state, decision);
            }
        }
    }

    /// <summary>Taps or uses <paramref name="source"/> for mana of a color, without letting anything resolve: how much, or -1 if it can't.</summary>
    static int Makes(Game game, ObjectId source, Color color)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = (LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color)
            ?? actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        return action is null ? -1 : PoolOf(game);
    }

    /// <summary>Has the next d20 come up as said.</summary>
    static void Load(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number)
            game.Rng.Next(1, 21);
    }

    [Fact]
    public void Jessica_Jones_exiles_as_many_cards_as_her_power_when_it_resolves_and_stays_stunned()
    {
        var game = Start();
        var fourth = Top(game, "Shock");
        var cards = new[] { Top(game, "Shock"), Top(game, "Mountain"), Top(game, "Shock") };
        var it = Play(game, "Jessica Jones, Private Eye", "{2}{R}");
        Pay(game, it, "{T}", settle: false);
        Assert.Equal(1, Counters(game, it, "stun"));
        Count(game, it, "+1/+1", 1);
        Settle(game);
        Assert.Equal(("Exile,Exile,Exile", Zone.Library), (Zones(game, cards), In(game, fourth)));
        Assert.All(cards, x => Assert.True(CanCast(game, x)));
        Turn(game, P1);
        Assert.All(cards, x => Assert.False(CanCast(game, x)));
        Turn(game, P0);
        Assert.Equal((true, 0), (Tapped(game, it), Counters(game, it, "stun")));
        Assert.All(cards, x => Assert.False(CanCast(game, x)));
        Turn(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Yisan_finds_a_creature_of_just_as_much_mana_value_as_he_has_verses()
    {
        var game = Start();
        var relic = Put(game, Relic, P0, Zone.Library);
        var one = Put(game, Creature("One", cost: "{G}"), P0, Zone.Library);
        var two = Put(game, Creature("Two"), P0, Zone.Library);
        var it = Play(game, "Yisan, the Wanderer Bard", "{2}{G}");
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal((1, "Battlefield,Library,Library"), (Counters(game, it, "verse"), Zones(game, one, two, relic)));
        Assert.False(Tapped(game, one));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal((2, "Battlefield,Library"), (Counters(game, it, "verse"), Zones(game, two, relic)));
    }

    [Fact]
    public void Yisan_counts_the_verses_he_had_when_he_is_gone()
    {
        var game = Start();
        var two = Put(game, Creature("Two"), P0, Zone.Library);
        var it = Enter(game, "Yisan, the Wanderer Bard");
        Count(game, it, "verse", 1);
        Pay(game, it, "{2}{G}{T}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, two));
    }

    [Fact]
    public void Hexavus_lends_its_counters_as_flying_and_takes_them_back()
    {
        var game = Start();
        var it = Play(game, "Hexavus", "{6}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Flying")));
        Assert.False(Offered(game, it, "{1}", "flying counter"));
        var foe = Foe(game);
        Pay(game, it, "{1}", "flying counter");
        Assert.Equal(("5/5", 1, true), (PT(game, it), Counters(game, foe, "flying"), Has(game, foe, "Flying")));
        Assert.False(Offered(game, it, "{1}", "remove a counter from another"));
        var mine = Mine(game);
        Count(game, mine, "flying", 1);
        Pay(game, it, "{1}", "remove a counter from another");
        Assert.Equal(("6/6", 0, 1), (PT(game, it), Counters(game, mine, "flying"), Counters(game, foe, "flying")));
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("self", false)]
    [InlineData("theirs", false)]
    public void Xavier_Sal_populates_for_a_counter_of_another_permanent(string where, bool offered)
    {
        var game = Start(new Do("Small"));
        var it = Play(game, "Xavier Sal, Infested Captain", "{B}{G}{U}");
        PutToken(game, "Big", 4, 4);
        var small = PutToken(game, "Small", 1, 1);
        var foe = Foe(game);
        Count(game, where == "mine" ? small : where == "self" ? it : foe, "+1/+1", 2);
        Assert.Equal(offered, Offered(game, it, "", "populate"));
        if (!offered)
            return;
        OnlyAsASorcery(game, it, "", "populate");
        Pay(game, it, "{T}", "populate");
        Assert.Equal(["1/1", "2/2"], Tokens(game).Where(x => x.Card.Name == "Small").Select(x => PT(game, x.Id)).Order());
        Assert.Equal(1, On(game, "Big"));
    }

    [Fact]
    public void Xavier_Sal_proliferates_for_another_creature()
    {
        var game = Start();
        var it = Play(game, "Xavier Sal, Infested Captain", "{B}{G}{U}");
        var (relic, foe) = (Put(game, Relic, P0), Foe(game, toughness: 5));
        Count(game, relic, "charge", 1);
        Count(game, foe, "-1/-1", 1);
        Count(game, foe, "flying", 1);
        game.Emit(new PoisonChanged(P1, 1));
        Assert.False(Offered(game, it, "", "proliferate"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "", "proliferate");
        Pay(game, it, "{T}", "proliferate");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, it)));
        Assert.Equal((2, 2, 2, 2, 0), (Counters(game, relic, "charge"), Counters(game, foe, "-1/-1"), Counters(game, foe, "flying"), game.P1().Poison, game.P0().Poison));
    }

    [Theory]
    [InlineData("charge")]
    [InlineData("+1/+1")]
    public void Power_Conduit_turns_a_counter_into_another(string kind)
    {
        var game = Start(new Do("Relic|Foe", says: kind));
        var (relic, foe) = (Put(game, Relic, P1), Foe(game));
        var it = Play(game, "Power Conduit", "{2}");
        Count(game, foe, "-1/-1", 1);
        Assert.False(Offered(game, it));
        var land = Put(game, "Forest");
        Count(game, land, "time", 2);
        Pay(game, it, "{T}");
        Assert.Equal((1, kind == "charge" ? 1 : 0, kind == "charge" ? "1/1" : "2/2"), (Counters(game, land, "time"), Counters(game, relic, "charge"), PT(game, foe)));
    }

    [Fact]
    public void Fain_trades_a_creature_a_counter_and_an_artifact()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Fain, the Broker", "{2}{B}");
        var (mine, spare) = (Mine(game), Mine(game, "Spare"));
        // The target is chosen before the cost is paid: a target that is sacrificed gets nothing.
        Pay(game, it, "{T}", "two +1/+1");
        Assert.Equal("Graveyard,Battlefield", Zones(game, mine, spare));
        Assert.Equal((0, 0), (Counters(game, spare), Counters(game, it)));
        Pay(game, it, "{3}{B}", "untap");
        Assert.False(Tapped(game, it));
        Assert.False(Offered(game, it, "", "treasure"));
        Assert.False(Offered(game, it, "", "inkling"));
        Count(game, Foe(game), "+1/+1", 1);
        Assert.False(Offered(game, it, "", "treasure"));
        Count(game, spare, "stun", 1);
        Pay(game, it, "{T}", "treasure");
        Assert.Equal((0, "Colorless Artifact Treasure"), (Counters(game, spare, "stun"), Made(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "inkling");
        Assert.Equal("2/1 White Black Creature Inkling", Made(game));
        Assert.True(Has(game, Token(game, "Inkling"), "Flying"));
    }

    [Fact]
    public void Fain_puts_two_counters_on_a_creature_for_another()
    {
        var game = Start(new InTurn("Foe", "Mine"));
        var it = Enter(game, "Fain, the Broker");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{T}", "two +1/+1");
        Assert.Equal((Zone.Graveyard, "4/4"), (In(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Creature", true)]
    [InlineData("Land", true)]
    [InlineData("Planeswalker", true)]
    [InlineData("Enchantment", false)]
    [InlineData("theirs", false)]
    public void Soul_Diviner_draws_for_a_counter(string type, bool offered)
    {
        var game = Start();
        var it = Play(game, "Soul Diviner", "{U}{B}");
        var what = type == "theirs" ? Foe(game) : Put(game, Thing("What", "{1}", type), P0);
        Count(game, what, "loyalty", 3);
        Assert.Equal(offered, Offered(game, it));
        if (!offered)
            return;
        Pay(game, it, "{T}");
        Assert.Equal((2, 1), (Counters(game, what, "loyalty"), Hand(game)));
    }

    [Theory]
    [InlineData("Soul Diviner", "draw", "First")]
    [InlineData("Soul Diviner", "draw", "Second")]
    [InlineData("O'aka, Traveling Merchant", "draw", "Second")]
    [InlineData("Fain, the Broker", "treasure", "Second")]
    [InlineData("Power Conduit", "", "Second")]
    [InlineData("Xavier Sal, Infested Captain", "populate", "Second")]
    [InlineData("Hexavus", "remove a counter from another", "Second")]
    public void Soul_Diviner_Oaka_Fain_Power_Conduit_Xavier_and_Hexavus_take_the_counter_from_the_permanent_said(string name, string text, string which)
    {
        var game = Start(new Do(which));
        var it = Enter(game, name);
        var (first, second) = (Mine(game, "First"), Mine(game, "Second"));
        Count(game, first, "+1/+1", 1);
        Count(game, second, "+1/+1", 1);
        Use(game, it, text);
        Assert.Equal((which == "First" ? 0 : 1, which == "First" ? 1 : 0), (Counters(game, first), Counters(game, second)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Soul_Diviner_takes_a_counter_of_the_kind_its_player_says(int number)
    {
        var game = Start(new Do(number: number));
        var it = Enter(game, "Soul Diviner");
        var mine = Mine(game);
        Count(game, mine, "flying", 1);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{T}");
        // Asked in order, the first kind is +1/+1.
        Assert.Equal((number == 1 ? 0 : 1, number), (Counters(game, mine), Counters(game, mine, "flying")));
    }

    [Theory]
    [InlineData("Enchantment", true)]
    [InlineData("Artifact", true)]
    [InlineData("Land", false)]
    [InlineData("theirs", false)]
    public void Oaka_draws_for_a_counter_of_a_nonland_permanent(string type, bool offered)
    {
        var game = Start(new Do("What"));
        var it = Play(game, "O'aka, Traveling Merchant", "{1}{U}");
        var what = type == "theirs" ? Foe(game) : Put(game, Thing("What", "{1}", type), P0);
        Count(game, what, "charge", 2);
        Assert.Equal(offered, Offered(game, it));
        if (!offered)
            return;
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{T}");
        Assert.Equal((1, 1, 1), (Counters(game, what, "charge"), Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Reaping_Willow_returns_a_small_creature_for_two_counters()
    {
        var game = Start();
        var it = Play(game, "Reaping Willow", "{1}{W}{B}{B}");
        Assert.Equal(("1/4", true), (PT(game, it), Has(game, it, "Lifelink")));
        var large = Buried(game, Creature("Large", cost: "{3}{G}"));
        Buried(game, Creature("Theirs", cost: "{G}"), P1);
        Assert.False(Offered(game, it, "{1}{W}"));
        var small = Buried(game, Creature("Small", cost: "{2}{G}"));
        OnlyAsASorcery(game, it, "{1}{B}");
        Pay(game, it, "{1}{W}");
        Assert.Equal(("3/6", "Battlefield,Graveyard"), (PT(game, it), Zones(game, small, large)));
        Buried(game, Creature("Small", cost: "{2}{G}"));
        Count(game, it, "flying", 1);
        Assert.False(Offered(game, it, "{1}{W}"));
        Count(game, it, "-1/-1", 1);
        Pay(game, it, "{1}{B}");
        Assert.Equal(("3/6", false), (PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Brambleback_Brute_keeps_a_creature_from_blocking_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Brambleback Brute", "{2}{R}");
        Assert.Equal("2/3", PT(game, it));
        var foe = Foe(game);
        Assert.True(Blocks(game, foe, it));
        OnlyAsASorcery(game, it, "{1}{R}");
        Pay(game, it, "{1}{R}");
        Assert.Equal("3/4", PT(game, it));
        Assert.False(Blocks(game, foe, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Blocks(game, foe, it));
        Count(game, it, "-1/-1", -1);
        Assert.False(Offered(game, it, "{1}{R}"));
    }

    [Fact]
    public void Burdened_Stoneback_makes_a_creature_indestructible_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Burdened Stoneback", "{1}{W}");
        Assert.Equal("2/2", PT(game, it));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{1}{W}");
        Pay(game, it, "{1}{W}");
        Assert.Equal(("3/3", true, false), (PT(game, it), Has(game, mine, "Indestructible"), Has(game, it, "Indestructible")));
        Hit(game, it, mine, 5);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void Gnarlbark_Elm_shrinks_a_creature_for_two_counters()
    {
        var game = Start();
        var it = Play(game, "Gnarlbark Elm", "{2}{B}");
        Assert.Equal("1/2", PT(game, it));
        var foe = Foe(game, power: 3, toughness: 3);
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal(("3/4", "1/1"), (PT(game, it), PT(game, foe)));
        Count(game, it, "-1/-1", 1);
        Assert.False(Offered(game, it, "{2}{B}"));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Glen_Elendra_Guardian_counters_a_noncreature_spell_whose_controller_draws()
    {
        var game = Start();
        Next(game, P1);
        var it = Play(game, "Glen Elendra Guardian", "{2}{U}");
        Assert.Equal(("2/3", true), (PT(game, it), Has(game, it, "Flying")));
        var bear = Cast(game, Bear, P1, settle: false);
        Assert.False(Offered(game, it, "{1}{U}"));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, bear));
        var trick = Cast(game, "Divination", P1, settle: false);
        Pay(game, it, "{1}{U}");
        Assert.Equal(("3/4", Zone.Graveyard, 1, 0), (PT(game, it), In(game, trick), Hand(game, P1), Hand(game)));
        Cast(game, "Divination", P1, settle: false);
        Assert.False(Offered(game, it, "{1}{U}"));
    }

    [Fact]
    public void Hovel_Hurler_throws_another_creature_into_the_air()
    {
        var game = Start();
        var it = Play(game, "Hovel Hurler", "{3}{R}{W}");
        Assert.Equal("4/5", PT(game, it));
        Foe(game);
        Assert.False(Offered(game, it, "{R}{W}"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{W}{W}");
        Pay(game, it, "{R}{W}");
        Assert.Equal(("5/6", "3/2", true, false), (PT(game, it), PT(game, mine), Has(game, mine, "Flying"), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Loch_Mare_draws_and_stuns_for_its_counters()
    {
        var game = Start();
        var it = Play(game, "Loch Mare", "{1}{U}");
        Assert.Equal("1/2", PT(game, it));
        var foe = Foe(game);
        Pay(game, it, "{1}{U}", "draw a card");
        Assert.Equal((1, "2/3"), (Hand(game), PT(game, it)));
        Pay(game, it, "{2}{U}", "tap target creature");
        Assert.Equal((true, 1, "4/5"), (Tapped(game, foe), Counters(game, foe, "stun"), PT(game, it)));
        Assert.False(Offered(game, it, "{4}{U}{U}"));
        Turn(game, P1);
        Assert.Equal((true, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Fact]
    public void The_Duke_gives_his_counter_and_hexproof_to_another()
    {
        var game = Start();
        var it = Play(game, "The Duke, Rebel Sentry", "{W}");
        Assert.Equal("1/2", PT(game, it));
        Foe(game);
        Assert.False(Offered(game, it));
        var mine = Mine(game);
        Pay(game, it, "{T}");
        Assert.Equal(("0/1", "3/3", true, false), (PT(game, it), PT(game, mine), Has(game, mine, "Hexproof"), Has(game, it, "Hexproof")));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Assert.Equal(("3/3", false), (PT(game, mine), Has(game, mine, "Hexproof")));
        Count(game, it, "shield", 1);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Balduvian_Hydra_sheds_a_head_to_prevent_one_damage_this_turn(bool later)
    {
        var game = Start();
        var it = Spending(game, "Balduvian Hydra", "{3}{R}{R}");
        Assert.Equal((3, "3/1"), (Counters(game, it, "+1/+0"), PT(game, it)));
        var foe = Foe(game);
        Pay(game, it, "", "prevent");
        Assert.Equal("2/1", PT(game, it));
        if (later)
            Turn(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(later ? Zone.Graveyard : Zone.Battlefield, In(game, it));
        if (later)
            return;
        Hit(game, foe, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Balduvian_Hydra_grows_a_head_in_its_players_upkeep_alone()
    {
        var game = Start();
        var it = Spending(game, "Balduvian Hydra", "{R}{R}");
        Assert.Equal("0/1", PT(game, it));
        Assert.False(Offered(game, it, "", "prevent"));
        Assert.False(Offered(game, it, "{R}{R}{R}", "put a"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{R}{R}{R}", "put a"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{R}{R}{R}", "put a");
        Assert.Equal((1, "1/1"), (Counters(game, it, "+1/+0"), PT(game, it)));
    }

    [Theory]
    [InlineData(1, 0, 0, false)]
    [InlineData(1, 0, 2, false)]
    [InlineData(2, 0, 0, true)]
    [InlineData(0, 2, 0, true)]
    [InlineData(1, 1, 0, true)]
    [InlineData(3, 3, 0, true)]
    public void Hopeful_Initiate_takes_two_counters_from_among_creatures(int own, int other, int theirs, bool offered)
    {
        var game = Start();
        var it = Enter(game, "Hopeful Initiate");
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P1));
        foreach (var (id, count) in new[] { (it, own), (mine, other), (foe, theirs) })
            if (count > 0)
                Count(game, id, "+1/+1", count);
        Assert.Equal(offered, Offered(game, it, "{2}{W}"));
        if (!offered)
            return;
        Pay(game, it, "{2}{W}");
        Assert.Equal((Zone.Graveyard, own + other - 2), (In(game, relic), Counters(game, it) + Counters(game, mine)));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(1, 1)]
    [InlineData(0, 2)]
    public void Hopeful_Initiate_takes_them_as_its_player_says(int own, int other)
    {
        var game = Start(new Sharing(("Hopeful Initiate", own), ("Mine", other)));
        var it = Enter(game, "Hopeful Initiate");
        var mine = Mine(game);
        Put(game, Idol, P1);
        Count(game, it, "+1/+1", 2);
        Count(game, mine, "+1/+1", 2);
        Pay(game, it, "{2}{W}");
        Assert.Equal((2 - own, 2 - other, 0), (Counters(game, it), Counters(game, mine), On(game, "Idol", P1)));
    }

    [Fact]
    public void Hopeful_Initiate_trains_beside_a_stronger_creature()
    {
        var game = Start();
        var it = Play(game, "Hopeful Initiate", "{W}");
        Fight(game, [it, Mine(game)]);
        Assert.Equal((1, 16), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Iron_Spider_upgrades_artifact_creatures_and_vehicles()
    {
        var game = Start();
        var it = Play(game, "Iron Spider, Stark Upgrade", "{3}");
        Assert.True(Has(game, it, "Vigilance"));
        var car = Put(game, Relic with { Name = "Car", Subtypes = ["Vehicle"] }, P0);
        var (robot, relic, mine, theirs) = (Put(game, Robot, P0), Put(game, Relic, P0), Mine(game), Put(game, Robot, P1));
        Pay(game, it, "{T}", "put a +1/+1");
        Assert.Equal((1, 1, 1), (Counters(game, it), Counters(game, car), Counters(game, robot)));
        Assert.Equal((0, 0, 0), (Counters(game, relic), Counters(game, mine), Counters(game, theirs)));
        Pay(game, it, "{2}", "draw");
        Assert.Equal((1, 1), (Hand(game), Counters(game, it) + Counters(game, car) + Counters(game, robot)));
        Count(game, mine, "+1/+1", 2);
        Assert.False(Offered(game, it, "{2}", "draw"));
        Count(game, relic, "+1/+1", 1);
        Assert.True(Offered(game, it, "{2}", "draw"));
    }

    [Fact]
    public void Ghave_turns_counters_into_saprolings_and_back()
    {
        var game = Start(new Do("Mine|Saproling|Ghave, Guru of Spores"));
        var it = Play(game, "Ghave, Guru of Spores", "{2}{W}{B}{G}");
        Assert.Equal("5/5", PT(game, it));
        Pay(game, it, "{1}", "remove");
        Assert.Equal(("4/4", "1/1 Green Creature Saproling"), (PT(game, it), Made(game)));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{1}", "remove");
        Assert.Equal((0, "4/4", 2), (Counters(game, mine), PT(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Ghave_sacrifices_a_creature_for_a_counter_on_any_other()
    {
        var game = Start(new InTurn("Foe", "Mine"));
        var it = Enter(game, "Ghave, Guru of Spores");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{1}", "sacrifice");
        Assert.Equal((Zone.Graveyard, "3/3", "5/5"), (In(game, mine), PT(game, foe), PT(game, it)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Zameck_Guildmage_gives_what_enters_this_turn_a_counter_each_time(int times)
    {
        var game = Start();
        var it = Play(game, "Zameck Guildmage", "{G}{U}");
        for (var i = 0; i < times; i++)
            Pay(game, it, "{G}{U}", "this turn");
        var (bear, theirs) = (Cast(game, Bear), Foe(game));
        Cast(game, "Raise the Alarm");
        Assert.Equal((0, times, 0), (Counters(game, it), Counters(game, bear), Counters(game, theirs)));
        Assert.All(Tokens(game), x => Assert.Equal(times, Counters(game, x.Id)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(0, Counters(game, Cast(game, Bear)));
    }

    [Fact]
    public void Zameck_Guildmage_draws_for_a_counter()
    {
        var game = Start(new Do("Mine"));
        var it = Enter(game, "Zameck Guildmage");
        Count(game, Foe(game), "+1/+1", 1);
        Assert.False(Offered(game, it, "{G}{U}", "draw"));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 2);
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{G}{U}", "draw");
        Assert.Equal((1, 1, 1), (Hand(game), Counters(game, mine), Counters(game, it)));
    }

    [Fact]
    public void Korozda_Gorgon_shrinks_a_creature_for_a_counter()
    {
        var game = Start(new InTurn("Foe", "Mine"));
        var it = Play(game, "Korozda Gorgon", "{3}{B}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, foe, "+1/+1", 1);
        Assert.False(Offered(game, it, "{2}"));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{2}");
        Assert.Equal(("2/2", 1, 0, true), (PT(game, foe), Counters(game, foe), Counters(game, mine), Has(game, it, "Deathtouch")));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("Foe")]
    public void Bolrac_Clan_Crusher_throws_a_counter_for_two_damage(string at)
    {
        var game = Start(new InTurn(at, "Mine"));
        var it = Play(game, "Bolrac-Clan Crusher", "{3}{R}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, foe, "+1/+1", 1);
        Assert.False(Offered(game, it));
        Count(game, mine, "+1/+1", 3);
        Pay(game, it, "{T}");
        Assert.Equal((2, at == "P1" ? 18 : 20, at == "P1" ? 0 : 2), (Counters(game, mine), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Floodchaser_floods_a_land_and_swims_in()
    {
        var game = Start();
        var it = Play(game, "Floodchaser", "{5}{U}");
        Assert.Equal("6/6", PT(game, it));
        var land = Put(game, "Forest", P1);
        Assert.False(Attacks(game, it));
        Pay(game, it, "{U}");
        Assert.Equal(("5/5", "Colorless Land Island", "U"), (PT(game, it), Looks(game, land), TapsFor(game, land)));
        Fight(game, [it]);
        Assert.Equal(15, Life(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("Colorless Land Forest", "G"), (Looks(game, land), TapsFor(game, land)));
        Assert.False(Attacks(game, it));
    }

    [Fact]
    public void Suncrusher_shines_in_five_colors_destroys_and_goes_home()
    {
        var game = Start();
        var it = Spending(game, "Suncrusher", "{W}{U}{B}{R}{G}{4}");
        Assert.Equal("8/8", PT(game, it));
        var foe = Foe(game);
        Pay(game, it, "{4}{T}", "destroy");
        Assert.Equal((Zone.Graveyard, 4), (In(game, foe), Counters(game, it)));
        Pay(game, it, "{2}", "return", settle: false);
        Assert.Equal((Zone.Battlefield, 3), (In(game, it), Counters(game, it)));
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Suncrusher_without_colors_has_no_counter_to_remove()
    {
        var game = Start();
        var it = Spending(game, "Suncrusher", "{9}");
        Foe(game);
        Assert.Equal(("3/3", 0), (PT(game, it), Counters(game, it)));
        Assert.False(Offered(game, it, "{6}"));
    }

    [Fact]
    public void Triskelavus_launches_triskelavites_that_shoot()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Triskelavus", "{7}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{1}");
        Assert.Equal(("3/3", "1/1 Colorless Artifact Creature Triskelavite"), (PT(game, it), Made(game)));
        var token = Token(game, "Triskelavite");
        Assert.True(Has(game, token, "Flying"));
        Pay(game, token);
        Assert.Equal((19, ""), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Pentavus_launches_pentavites_and_takes_them_back()
    {
        var game = Start();
        var it = Play(game, "Pentavus", "{7}");
        Assert.Equal("5/5", PT(game, it));
        Mine(game);
        Assert.False(Offered(game, it, "{1}", "sacrifice"));
        Pay(game, it, "{1}", "remove");
        Assert.Equal(("4/4", "1/1 Colorless Artifact Creature Pentavite", true), (PT(game, it), Made(game), Has(game, Token(game, "Pentavite"), "Flying")));
        Pay(game, it, "{1}", "sacrifice");
        Assert.Equal(("5/5", "", 1), (PT(game, it), Made(game), On(game, "Mine")));
    }

    [Fact]
    public void Spike_Breeder_breeds_spikes_and_gives_counters()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Spike Breeder", "{3}{G}");
        var mine = Mine(game);
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{2}", "create");
        Assert.Equal(("2/2", "1/1 Green Creature Spike"), (PT(game, it), Made(game)));
        Pay(game, it, "{2}", "target creature");
        Assert.Equal(("1/1", "3/3"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Conductor_of_Cacophony_hurts_everyone_but_itself()
    {
        var game = Start();
        var it = Play(game, "Conductor of Cacophony", "{3}{B}");
        Assert.Equal("4/3", PT(game, it));
        var (mine, foe) = (Mine(game, toughness: 1), Foe(game));
        Pay(game, it, "{B}");
        Assert.Equal(("3/2", 0, Zone.Graveyard, 1), (PT(game, it), Damage(game, it), In(game, mine), Damage(game, foe)));
        Assert.Equal((19, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Mindwarper_makes_a_player_discard_what_that_player_likes_least()
    {
        var game = Start(new Do("P1"), new Do("Idol"));
        var it = Play(game, "Mindwarper", "{2}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        var (relic, idol, mine) = (Held(game, Relic, P1), Held(game, Idol, P1), Held(game, Relic));
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal(("2/2", "Hand,Graveyard,Hand"), (PT(game, it), Zones(game, relic, idol, mine)));
    }

    [Theory]
    [InlineData("P0", 3, 0)]
    [InlineData("P1", 0, 3)]
    public void Etched_Oracle_gives_its_life_for_three_cards(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Spending(game, "Etched Oracle", "{W}{U}{B}{R}");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, mine, theirs), (In(game, it), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Etched_Oracle_needs_four_counters()
    {
        var game = Start();
        var it = Spending(game, "Etched Oracle", "{W}{U}{U}{R}");
        Assert.Equal("3/3", PT(game, it));
        Assert.False(Offered(game, it, "{1}"));
    }

    [Fact]
    public void Karlov_grows_with_every_gain_and_exiles_for_six_counters()
    {
        var game = Start();
        var it = Play(game, "Karlov of the Ghost Council", "{W}{B}");
        var foe = Foe(game);
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, it, "{W}{B}"));
            game.ChangeLife(P0, 4, "gain");
            game.ChangeLife(P1, 4, "gain");
            Settle(game);
            Assert.Equal(2 * i, Counters(game, it));
        }
        Pay(game, it, "{W}{B}");
        Assert.Equal((Zone.Exile, 0), (In(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Spike_Weaver_prevents_all_combat_damage_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Spike Weaver", "{2}{G}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{2}", "target creature");
        Assert.Equal(("2/2", "3/3"), (PT(game, it), PT(game, mine)));
        Pay(game, it, "{1}", "prevent");
        Assert.Equal("1/1", PT(game, it));
        Fight(game, [it, mine], (foe, mine));
        Assert.Equal((20, 0, 0), (Life(game, P1), Damage(game, mine), Damage(game, foe)));
        Hit(game, it, foe, 1);
        Assert.Equal(1, Damage(game, foe));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Barkhide_Troll_hides_from_opponents_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Barkhide Troll", "{G}{G}");
        Assert.Equal(("3/3", true), (PT(game, it), Murderable(game, P1)));
        Pay(game, it, "{1}");
        Assert.Equal(("2/2", false, true), (PT(game, it), Murderable(game, P1), Murderable(game, P0)));
        Assert.False(Offered(game, it, "{1}"));
        Turn(game, P1);
        Assert.True(Murderable(game, P1));
    }

    [Fact]
    public void Festercreep_shrinks_all_others_though_it_is_gone_itself()
    {
        var game = Start();
        var it = Play(game, "Festercreep", "{1}{B}");
        Assert.Equal("1/1", PT(game, it));
        var (mine, foe) = (Mine(game), Foe(game, toughness: 1));
        Pay(game, it, "{1}{B}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", "1/1"), (Zones(game, it, mine, foe), PT(game, mine)));
        Assert.Equal("2/2", PT(game, Mine(game, "Late")));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Festercreep_does_not_shrink_itself()
    {
        var game = Start();
        var it = Enter(game, "Festercreep");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Battlefield, "1/1"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Drakestown_Forgotten_is_as_large_as_all_graveyards_have_creatures()
    {
        var game = Start();
        Buried(game, Bear);
        Buried(game, Bear, P1);
        Buried(game, Robot, P1);
        Buried(game, Relic);
        var it = Play(game, "Drakestown Forgotten", "{4}{B}");
        Assert.Equal("3/3", PT(game, it));
        var foe = Foe(game);
        Pay(game, it, "{2}{B}");
        Assert.Equal(("2/2", "1/1"), (PT(game, it), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Drakestown_Forgotten_counts_itself_when_it_comes_from_a_graveyard()
    {
        var game = Start();
        var it = Buried(game, Named("Drakestown Forgotten"));
        game.MoveToZone(it, Zone.Battlefield);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "1/1"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Golgari_Grave_Troll_counts_its_own_graveyard_and_regenerates()
    {
        var game = Start(new Do("Golgari Grave-Troll"), new Do("Golgari Grave-Troll"));
        Buried(game, Bear);
        Buried(game, Bear);
        Buried(game, Bear, P1);
        Buried(game, Relic);
        var it = Play(game, "Golgari Grave-Troll", "{4}{G}");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{1}");
        Hit(game, it, it, 1);
        Assert.Equal((Zone.Battlefield, "1/1", true, 0), (In(game, it), PT(game, it), Tapped(game, it), Damage(game, it)));
        Hit(game, it, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Golgari_Grave_Troll_counts_itself_when_it_comes_from_the_graveyard()
    {
        var game = Start(new Do("Golgari Grave-Troll"));
        Buried(game, Bear);
        var it = Buried(game, Named("Golgari Grave-Troll"));
        Cast(game, "Zombify");
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Golgari_Grave_Troll_is_dredged_instead_of_a_draw()
    {
        var game = Start();
        var it = Buried(game, Named("Golgari Grave-Troll"));
        var before = Library(game);
        Cast(game, "Divination");
        // One draw mills six cards, the other draws.
        Assert.Equal((Zone.Hand, 2, before - 7, 7), (In(game, it), Hand(game), Library(game), Milled(game)));
    }

    [Fact]
    public void Realm_Seekers_are_as_large_as_all_hands_and_seek_a_land()
    {
        var game = Start(new Do("Mountain"));
        Held(game, Relic);
        Held(game, Relic, P1);
        Held(game, Relic, P1);
        var it = Play(game, "Realm Seekers", "{4}{G}{G}");
        Assert.Equal("3/3", PT(game, it));
        var (mountain, bear) = (Put(game, "Mountain", P0, Zone.Library), Put(game, Bear, P0, Zone.Library));
        Pay(game, it, "{2}{G}");
        Assert.Equal(("2/2", "Hand,Library", 2), (PT(game, it), Zones(game, mountain, bear), Hand(game)));
    }

    [Fact]
    public void Realm_Seekers_count_themselves_when_put_down_from_a_hand()
    {
        var game = Start(new Do("Realm Seekers"));
        Held(game, Relic, P1);
        var it = Held(game, Named("Realm Seekers"));
        game.MoveToZone(it, Zone.Battlefield);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Ignition_Team_counts_tapped_lands_and_sets_one_ablaze()
    {
        var game = Start(new Do("Mountain"));
        foreach (var land in new[] { Put(game, "Forest"), Put(game, "Forest"), Put(game, "Plains", P1) })
            game.Emit(new Tapped(land));
        var target = Put(game, "Mountain");
        game.Emit(new Tapped(Put(game, Relic, P0)));
        var it = Spending(game, "Ignition Team", "{5}{R}{R}");
        Assert.Equal("3/3", PT(game, it));
        game.Emit(new Tapped(target));
        Pay(game, it, "{2}{R}");
        Assert.Equal(("2/2", "4/4 Red Creature Land Elemental Mountain", "R"), (PT(game, it), Looks(game, target), TapsFor(game, target)));
        Turn(game, P1);
        Assert.Equal("Colorless Land Mountain", Looks(game, target));
    }

    [Fact]
    public void Spike_Tiller_wakes_a_land_for_good()
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Spike Tiller", "{3}{G}{G}");
        var mine = Mine(game);
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{2}", "becomes");
        Assert.Equal(("2/2", 1, "3/3 Colorless Creature Land Forest"), (PT(game, it), Counters(game, land), Looks(game, land)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("3/3", "G"), (PT(game, land), TapsFor(game, land)));
        game.Emit(new Tapped(land));
        Pay(game, it, "{2}", "put a +1/+1 counter on target creature");
        Assert.Equal(("1/1", 2, 0), (PT(game, it), Counters(game, land), Counters(game, mine)));
    }

    [Fact]
    public void Academy_Elite_counts_spells_in_all_graveyards_and_loots()
    {
        var game = Start();
        Buried(game, Trick);
        Buried(game, Thing("Lesson", "{1}", "Sorcery"), P1);
        Buried(game, Bear);
        Buried(game, Relic, P1);
        var it = Play(game, "Academy Elite", "{3}{U}");
        Assert.Equal("2/2", PT(game, it));
        var kept = Top(game, "Mountain");
        Pay(game, it, "{2}{U}", settle: false);
        Assert.Equal("1/1", PT(game, it));
        Settle(game);
        Assert.Equal((0, Zone.Graveyard), (Hand(game), In(game, kept)));
    }

    [Fact]
    public void Brigone_grows_when_her_players_spells_target_her_and_draws()
    {
        var game = Start(new Do("Brigone, Soldier of Meletis"), new Do("Brigone, Soldier of Meletis"));
        var it = Play(game, "Brigone, Soldier of Meletis", "{1}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Assert.False(Offered(game, it));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(0, Counters(game, it));
        Cast(game, "Giant Growth", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, "6/6"), (Counters(game, it), PT(game, it)));
        Settle(game);
        Pay(game, it, "{T}");
        Assert.Equal((0, 1), (Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Mikaeus_gathers_counters_and_shares_them()
    {
        var game = Start();
        var it = Spending(game, "Mikaeus, the Lunarch", "{2}{W}");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{T}", "on mikaeus");
        Assert.Equal("3/3", PT(game, it));
        game.Emit(new Untapped(it));
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Pay(game, it, "{T}", "each other creature");
        Assert.Equal((2, 1, 1, 0), (Counters(game, it), Counters(game, mine), Counters(game, other), Counters(game, foe)));
    }

    [Fact]
    public void Arcbound_Reclaimer_puts_an_artifact_back_and_leaves_its_counters()
    {
        var game = Start();
        var it = Play(game, "Arcbound Reclaimer", "{4}");
        Assert.Equal("2/2", PT(game, it));
        Buried(game, Relic, P1);
        Buried(game, Bear);
        Assert.False(Offered(game, it));
        var relic = Buried(game, Relic);
        Pay(game, it);
        Assert.Equal((1, relic), (Counters(game, it), game.P0().Library[0]));
        var (robot, mine) = (Put(game, Robot, P0), Mine(game));
        Dies(game, it);
        Assert.Equal((1, 0), (Counters(game, robot), Counters(game, mine)));
    }

    [Fact]
    public void Spincrusher_winds_up_by_blocking_and_then_slips_past()
    {
        var game = Start();
        var it = Play(game, "Spincrusher", "{2}");
        var (foe, other) = (Foe(game, power: 1, toughness: 5), Foe(game, "Other"));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Fight(game, [foe, other], (it, foe));
        Assert.Equal((1, "1/3"), (Counters(game, it), PT(game, it)));
        Turn(game, P0);
        game.Emit(new Untapped(foe));
        Assert.True(Blocks(game, foe, it));
        Pay(game, it);
        Assert.Equal((0, false), (Counters(game, it), Blocks(game, foe, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Blocks(game, foe, it));
    }

    [Fact]
    public void Mindless_Automaton_trades_cards_and_counters()
    {
        var game = Start();
        var it = Play(game, "Mindless Automaton", "{4}");
        Assert.Equal("2/2", PT(game, it));
        Assert.False(Offered(game, it, "{1}", "discard a card"));
        var card = Held(game, Relic);
        Pay(game, it, "{1}", "discard a card");
        Assert.Equal((3, Zone.Graveyard), (Counters(game, it), In(game, card)));
        Pay(game, it, "", "draw a card");
        Assert.Equal((1, 1), (Counters(game, it), Hand(game)));
        Assert.False(Offered(game, it, "", "draw a card"));
    }

    [Fact]
    public void Spike_Feeder_feeds_life_and_counters()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Spike Feeder", "{1}{G}{G}");
        var mine = Mine(game);
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{2}", "target creature");
        Assert.Equal(("1/1", "3/3"), (PT(game, it), PT(game, mine)));
        Pay(game, it, "", "you gain 2 life");
        Assert.Equal((22, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("flying", "Flying")]
    [InlineData("FirstStrike", "FirstStrike")]
    [InlineData("haste", "Haste")]
    public void Lunar_Avenger_gains_the_keyword_its_player_says(string says, string keyword)
    {
        var game = Start(new Do(says: says));
        var it = Spending(game, "Lunar Avenger", "{W}{W}{U}{4}");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it);
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal([keyword], new[] { "Flying", "FirstStrike", "Haste" }.Where(x => Has(game, it, x)));
        Turn(game, P1);
        Assert.False(Has(game, it, keyword));
    }

    [Fact]
    public void Darwin_evolves_and_turns_counters_into_indestructibility()
    {
        var game = Start();
        var it = Play(game, "Darwin, Adaptive Mutant", "{1}{G}");
        Cast(game, Creature("Small", 1, 1));
        Assert.Equal(0, Counters(game, it));
        Cast(game, Creature("Large", 5, 5));
        Assert.Equal("3/2", PT(game, it));
        Assert.False(Offered(game, it));
        Cast(game, Creature("Large", 5, 5));
        Pay(game, it);
        Assert.Equal((0, true), (Counters(game, it), Has(game, it, "Indestructible")));
        Hit(game, it, it, 3);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Sawtooth_Thresher_trades_two_counters_for_four()
    {
        var game = Start();
        var it = Spending(game, "Sawtooth Thresher", "{W}{U}{B}{3}");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it);
        Assert.Equal((1, "6/6"), (Counters(game, it), PT(game, it)));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Invigorating_Hot_Spring_gives_a_counter_and_haste_once_a_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Invigorating Hot Spring", "{1}{R}{G}");
        Assert.Equal(4, Counters(game, it));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Assert.False(Offered(game, it));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        OnlyAsASorcery(game, it, "");
        Assert.False(Has(game, mine, "Haste"));
        Pay(game, it);
        Assert.Equal((3, "3/3", true, false, false), (Counters(game, it), PT(game, mine), Has(game, mine, "Haste"), Has(game, other, "Haste"), Has(game, foe, "Haste")));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Offered(game, it));
    }

    [Fact]
    public void Experiment_One_evolves_and_regenerates_for_two_counters()
    {
        var game = Start();
        var it = Play(game, "Experiment One", "{G}");
        Cast(game, Creature("Large", 5, 5));
        Assert.Equal("2/2", PT(game, it));
        Assert.False(Offered(game, it));
        Cast(game, Creature("Large", 5, 5));
        Pay(game, it);
        Assert.Equal(("1/1", false), (PT(game, it), Tapped(game, it)));
        Hit(game, it, it, 1);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, it), Tapped(game, it), Damage(game, it)));
        Hit(game, it, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Spinal_Parasite_drains_a_counter_of_the_kind_its_player_says(int number)
    {
        var game = Start(new Do("What", number: number));
        var it = Spending(game, "Spinal Parasite", "{W}{U}{B}{R}{G}");
        Assert.Equal("4/4", PT(game, it));
        var what = Put(game, Thing("What", "{1}", "Enchantment"), P1);
        Count(game, what, "charge", 1);
        Count(game, what, "time", 2);
        Pay(game, it);
        // Asked in order: charge, then time.
        Assert.Equal(("2/2", 1 - number, 1 + number), (PT(game, it), Counters(game, what, "charge"), Counters(game, what, "time")));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Counters(game, what, "charge") + Counters(game, what, "time")));
    }

    [Fact]
    public void Quillspike_eats_a_minus_counter_and_swells()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Quillspike", "{2}{G}");
        var (mine, foe) = (Mine(game, toughness: 5), Foe(game, toughness: 5));
        Count(game, foe, "-1/-1", 1);
        Count(game, mine, "+1/+1", 1);
        Assert.False(Offered(game, it, "{B}"));
        Count(game, mine, "+1/+1", -1);
        Count(game, mine, "-1/-1", 2);
        Pay(game, it, "{B}");
        Pay(game, it, "{G}");
        Assert.Equal(("7/7", 0, 1), (PT(game, it), Counters(game, mine, "-1/-1"), Counters(game, foe, "-1/-1")));
        Assert.False(Offered(game, it, "{B}"));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("Artifact")]
    [InlineData("Enchantment")]
    public void Wickerbough_Elder_destroys_an_artifact_or_enchantment(string type)
    {
        var game = Start();
        var it = Play(game, "Wickerbough Elder", "{3}{G}");
        Foe(game);
        Assert.Equal(("3/3", false), (PT(game, it), Offered(game, it, "{G}")));
        var what = Put(game, Thing("What", "{1}", type), P1);
        Pay(game, it, "{G}");
        Assert.Equal(("4/4", Zone.Graveyard), (PT(game, it), In(game, what)));
        Put(game, Relic, P1);
        Assert.False(Offered(game, it, "{G}"));
    }

    [Fact]
    public void Carnifex_Demon_spreads_its_counters_to_every_other_creature()
    {
        var game = Start();
        var it = Play(game, "Carnifex Demon", "{4}{B}{B}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{B}");
        Assert.Equal((1, 1, 1), (Counters(game, it, "-1/-1"), Counters(game, mine, "-1/-1"), Counters(game, foe, "-1/-1")));
        Pay(game, it, "{B}");
        Assert.Equal(("6/6", "Graveyard,Graveyard"), (PT(game, it), Zones(game, mine, foe)));
        Assert.False(Offered(game, it, "{B}"));
    }

    [Fact]
    public void Deity_of_Scars_loses_a_counter_and_regenerates()
    {
        var game = Start();
        var it = Play(game, "Deity of Scars", "{B}{B}{G}{G}{G}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Trample")));
        Pay(game, it, "{G}");
        Assert.Equal("6/6", PT(game, it));
        Hit(game, it, it, 6);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, it), Tapped(game, it), Damage(game, it)));
        Pay(game, it, "{B}");
        Assert.False(Offered(game, it, "{B}"));
    }

    [Fact]
    public void Morselhoarder_makes_a_mana_of_any_color_for_each_counter()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Morselhoarder", "{4}{R}{G}");
        Assert.Equal("4/2", PT(game, it));
        game.Emit(new Tapped(it));
        var (counterspell, shock) = (Held(game, Named("Shock")), Held(game, Named("Healing Salve")));
        Assert.True(Castable(game, counterspell, ""));
        Assert.True(Castable(game, shock, ""));
        Assert.False(Castable(game, Held(game, Named("Counsel of the Soratami")), ""));
        Castable(game, counterspell, "");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == counterspell), P0);
        Settle(game);
        Assert.Equal((18, 1, "5/3"), (Life(game, P1), Counters(game, it, "-1/-1"), PT(game, it)));
        Count(game, it, "-1/-1", -1);
        Assert.False(Castable(game, shock, ""));
    }

    [Fact]
    public void Grim_Poppet_hands_its_counters_to_others()
    {
        var game = Start();
        var it = Play(game, "Grim Poppet", "{7}");
        Assert.Equal("1/1", PT(game, it));
        Assert.False(Offered(game, it));
        var foe = Foe(game);
        Pay(game, it);
        Assert.Equal(("2/2", 1), (PT(game, it), Counters(game, foe, "-1/-1")));
        Pay(game, it);
        Assert.Equal(("3/3", Zone.Graveyard), (PT(game, it), In(game, foe)));
    }

    [Fact]
    public void Sunset_Pyramid_draws_for_three_bricks_and_scries()
    {
        var game = Start();
        var it = Play(game, "Sunset Pyramid", "{2}");
        Assert.Equal(3, Counters(game, it, "brick"));
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((2, 1), (Counters(game, it, "brick"), Hand(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}", "scry 1");
        Assert.Equal((2, 1), (Counters(game, it, "brick"), Scried(game)));
        Count(game, it, "brick", -2);
        Assert.False(Offered(game, it, "{2}", "draw"));
    }

    [Theory]
    [InlineData("Trigon of Infestation", "{4}", "{G}{G}{T}")]
    [InlineData("Trigon of Mending", "{2}", "{W}{W}{T}")]
    [InlineData("Trigon of Rage", "{2}", "{R}{R}{T}")]
    [InlineData("Trigon of Corruption", "{4}", "{B}{B}{T}")]
    public void A_trigon_of_infestation_mending_rage_or_corruption_spends_a_charge_and_takes_it_back(string name, string cost, string charge)
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game);
        var it = Play(game, name, cost);
        Assert.Equal(3, Counters(game, it, "charge"));
        Pay(game, it, "{2}{T}", "remove a charge counter");
        Assert.Equal(2, Counters(game, it, "charge"));
        switch (name)
        {
            case "Trigon of Infestation":
                Assert.Equal("1/1 Green Creature Insect Phyrexian", Made(game));
                Assert.True(Has(game, Token(game, "Insect"), "Infect"));
                Hit(game, Token(game, "Insect"), P1, 1);
                Assert.Equal((1, 20), (game.P1().Poison, Life(game, P1)));
                break;
            case "Trigon of Mending":
                Assert.Equal((20, 23), (Life(game), Life(game, P1)));
                break;
            case "Trigon of Rage":
                Assert.Equal("5/2", PT(game, foe));
                break;
            default:
                Assert.Equal((1, "1/1"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
                break;
        }
        game.Emit(new Untapped(it));
        Pay(game, it, charge, "put a charge counter on this");
        Assert.Equal(3, Counters(game, it, "charge"));
        game.Emit(new Untapped(it));
        Count(game, it, "charge", -3);
        Assert.False(Offered(game, it, "{2}", "remove a charge counter"));
        Turn(game, P1);
        Assert.Equal(name == "Trigon of Corruption" ? "1/1" : "2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Relic", 5, 1)]
    [InlineData("Surge Node", 6, 0)]
    public void Surge_Node_charges_an_artifact_even_itself(string target, int left, int put)
    {
        var game = Start(new Do(target));
        var relic = Put(game, Relic, P1);
        var it = Play(game, "Surge Node", "{1}");
        Assert.Equal(6, Counters(game, it, "charge"));
        Pay(game, it, "{1}{T}");
        Assert.Equal((left, put), (Counters(game, it, "charge"), Counters(game, relic, "charge")));
    }

    [Theory]
    [InlineData("Foe", false, 1)]
    [InlineData("Darksteel Colossus", true, 1)]
    [InlineData("gone", false, 0)]
    public void Transmogrifying_Wand_makes_an_ox_of_a_creature(string target, bool stays, int oxen)
    {
        var game = Start();
        var foe = target.StartsWith("Dark") ? Put(game, target, P1) : Foe(game);
        var it = Play(game, "Transmogrifying Wand", "{3}");
        Assert.Equal(3, Counters(game, it, "charge"));
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}{T}", settle: false);
        if (target == "gone")
            game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Equal((2, stays ? Zone.Battlefield : target == "gone" ? Zone.Exile : Zone.Graveyard), (Counters(game, it, "charge"), In(game, foe)));
        Assert.Equal((oxen == 0 ? "" : "2/4 White Creature Ox", ""), (Made(game, P1), Made(game)));
    }

    [Fact]
    public void Fireminds_Research_collects_spells_and_spends_them()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Firemind's Research", "{U}{R}");
        Cast(game, Bear);
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, Trick, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, 1), (Counters(game, it, "charge"), game.State.Stack.Count));
        Settle(game);
        Assert.False(Offered(game, it, "{1}{U}", "draw"));
        Cast(game, Thing("Lesson", "{1}", "Sorcery"));
        Pay(game, it, "{1}{U}", "draw");
        Assert.Equal((0, 1), (Counters(game, it, "charge"), Hand(game)));
        Count(game, it, "charge", 4);
        Assert.False(Offered(game, it, "{1}{R}", "5 damage"));
        Count(game, it, "charge", 1);
        Pay(game, it, "{1}{R}", "5 damage");
        Assert.Equal((0, 15), (Counters(game, it, "charge"), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Long_Range_Sensor_discovers_four_for_two_attacks(bool cast, Zone zone)
    {
        var game = Start(new Do(yes: cast));
        var under = Top(game, "Shock");
        var found = Top(game, Creature("Found", cost: "{3}{G}"));
        var large = Top(game, Creature("Large", cost: "{4}{G}"));
        var land = Top(game, "Mountain");
        var it = Play(game, "Long-Range Sensor", "{2}{R}");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Fight(game, [mine, other]);
        Assert.Equal(1, Counters(game, it, "charge"));
        Turn(game, P1);
        Fight(game, [foe]);
        Turn(game, P0);
        Assert.Equal(1, Counters(game, it, "charge"));
        Assert.False(Offered(game, it, "{1}"));
        Fight(game, [mine]);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}");
        Assert.Equal((0, zone, under), (Counters(game, it, "charge"), In(game, found), game.P0().Library[0]));
        Assert.Equal([land, large], game.P0().Library.TakeLast(2).ToHashSet());
    }

    [Fact]
    public void Titan_Forge_builds_a_golem_for_three_charges()
    {
        var game = Start();
        var it = Play(game, "Titan Forge", "{3}");
        Pay(game, it, "{3}{T}", "put a charge");
        Assert.Equal(1, Counters(game, it, "charge"));
        game.Emit(new Untapped(it));
        Count(game, it, "charge", 1);
        Assert.False(Offered(game, it, "", "create"));
        Count(game, it, "charge", 2);
        Pay(game, it, "{T}", "create");
        Assert.Equal((1, "9/9 Colorless Artifact Creature Golem"), (Counters(game, it, "charge"), Made(game)));
    }

    [Fact]
    public void Rimefire_Torque_counts_the_chosen_type_and_copies_the_next_spell()
    {
        var game = Start(new Do("P1", says: "Goblin"));
        var it = Play(game, "Rimefire Torque", "{1}{U}");
        Mine(game);
        Foe(game, type: "Goblin");
        Settle(game);
        Assert.Equal(0, Counters(game, it, "charge"));
        for (var i = 0; i < 2; i++)
            Cast(game, Creature("Gob", type: "Goblin"));
        Assert.False(Offered(game, it));
        Cast(game, Thing("Goblin Banner", "{1}", "Kindred", "Enchantment") with { Subtypes = ["Goblin"] });
        Assert.Equal(3, Counters(game, it, "charge"));
        Pay(game, it, "{T}");
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, Creature("Idle"));
        Cast(game, "Shock");
        Assert.Equal(16, Life(game, P1));
        Cast(game, "Shock");
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Rimefire_Torque_copies_nothing_the_turn_after_and_its_copy_may_aim_elsewhere()
    {
        var game = Start(new InTurn("P1", "Foe"));
        var it = Enter(game, "Rimefire Torque");
        var foe = Foe(game);
        Count(game, it, "charge", 6);
        Pay(game, it, "{T}");
        Cast(game, "Shock");
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, foe)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Turn(game, P1);
        Cast(game, "Healing Salve");
        Assert.Equal(41, Life(game) + Life(game, P1));
    }

    [Theory]
    [InlineData("Land")]
    [InlineData("Planeswalker")]
    public void Lux_Cannon_charges_and_destroys_any_permanent(string type)
    {
        var game = Start(new Do("What"));
        var it = Play(game, "Lux Cannon", "{4}");
        var what = Put(game, Thing("What", "{1}", type), P1);
        if (type == "Planeswalker")
            Count(game, what, "loyalty", 3);
        Pay(game, it, "{T}", "put a charge");
        game.Emit(new Untapped(it));
        Count(game, it, "charge", 1);
        Assert.False(Offered(game, it, "", "destroy"));
        Count(game, it, "charge", 1);
        Pay(game, it, "{T}", "destroy");
        Assert.Equal((0, Zone.Graveyard), (Counters(game, it, "charge"), In(game, what)));
    }

    [Fact]
    public void Magistrates_Scepter_takes_an_extra_turn_for_three_charges()
    {
        var game = Start();
        var it = Play(game, "Magistrate's Scepter", "{3}");
        Pay(game, it, "{4}{T}", "put a charge");
        game.Emit(new Untapped(it));
        Count(game, it, "charge", 1);
        Assert.False(Offered(game, it, "", "extra turn"));
        Count(game, it, "charge", 1);
        Pay(game, it, "{T}", "extra turn");
        Assert.Equal((0, P0), (Counters(game, it, "charge"), Assert.Single(game.ExtraTurns)));
    }

    [Fact]
    public void Necrogen_Censer_costs_a_player_two_life_twice()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Necrogen Censer", "{3}");
        Assert.Equal(2, Counters(game, it, "charge"));
        Pay(game, it, "{T}");
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal((0, 16, 20), (Counters(game, it, "charge"), Life(game, P1), Life(game)));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("P0", 2, 0)]
    [InlineData("P1", 0, 2)]
    public void Shriekhorn_mills_two(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Shriekhorn", "{1}");
        Assert.Equal(3, Counters(game, it, "charge"));
        Pay(game, it, "{T}");
        Assert.Equal((2, mine, theirs), (Counters(game, it, "charge"), Milled(game), Milled(game, P1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public void Vexing_Puzzlebox_rolls_for_charges_as_it_makes_mana(int number)
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Vexing Puzzlebox", "{3}");
        Load(game, number);
        Assert.Equal((1, 1), (Makes(game, it, Color.Blue), game.P0().Pool.Of(Color.Blue)));
        // The mana is made at once, and what the roll triggers uses the stack.
        Assert.Equal((true, 0), (Tapped(game, it), Counters(game, it, "charge")));
        Settle(game);
        Assert.Equal(number, Counters(game, it, "charge"));
    }

    [Fact]
    public void Vexing_Puzzlebox_counts_what_another_roll_comes_to()
    {
        var game = Start();
        var (it, pouch) = (Enter(game, "Vexing Puzzlebox"), Enter(game, "Component Pouch"));
        Load(game, 7);
        Pay(game, pouch, "{T}", "roll");
        Assert.Equal(7, Counters(game, it, "charge"));
    }

    [Fact]
    public void Vexing_Puzzlebox_finds_an_artifact_for_a_hundred_charges()
    {
        var game = Start(new Do("Idol|Relic"));
        var (relic, idol) = (Put(game, Relic, P0, Zone.Library), Put(game, Idol, P0, Zone.Library));
        var it = Enter(game, "Vexing Puzzlebox");
        Count(game, it, "charge", 99);
        Assert.False(Offered(game, it, "", "search"));
        Count(game, it, "charge", 2);
        Pay(game, it, "{T}", "search");
        Assert.Equal((1, "Battlefield,Library"), (Counters(game, it, "charge"), Zones(game, relic, idol)));
    }

    [Theory]
    [InlineData("Artifact")]
    [InlineData("Creature")]
    public void Tumble_Magnet_taps_an_artifact_or_creature(string type)
    {
        var game = Start(new Do("What"));
        var it = Play(game, "Tumble Magnet", "{3}");
        Assert.Equal(3, Counters(game, it, "charge"));
        var what = Put(game, Thing("What", "{1}", type), P1);
        Pay(game, it, "{T}");
        Assert.Equal((2, true), (Counters(game, it, "charge"), Tapped(game, what)));
    }

    [Fact]
    public void Baton_of_Courage_holds_a_charge_for_each_color_and_gives_them_out()
    {
        var game = Start(new Do("Mine"));
        Next(game, P1);
        var it = Spending(game, "Baton of Courage", "{W}{U}{1}");
        Assert.Equal((2, 0), (Counters(game, it, "charge"), Counters(game, it)));
        var mine = Mine(game);
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("4/4", 0), (PT(game, mine), Counters(game, it, "charge")));
        Assert.False(Offered(game, it));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Nobles_Purse_enters_tapped_and_pays_out_three_treasures()
    {
        var game = Start();
        var it = Play(game, "Noble's Purse", "{2}");
        Assert.Equal((true, 3), (Tapped(game, it), Counters(game, it, "coin")));
        for (var left = 2; left >= 0; left--)
        {
            game.Emit(new Untapped(it));
            Pay(game, it, "{T}");
            Assert.Equal(left, Counters(game, it, "coin"));
        }
        Assert.Equal("Colorless Artifact Treasure; Colorless Artifact Treasure; Colorless Artifact Treasure", Made(game));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(20, 2)]
    public void Component_Pouch_rolls_for_components(int number, int found)
    {
        var game = Start();
        var it = Play(game, "Component Pouch", "{3}");
        Load(game, number);
        Pay(game, it, "{T}", "roll");
        Assert.Equal((number, found), (Assert.Single(game.LastDice), Counters(game, it, "component")));
    }

    [Fact]
    public void Component_Pouch_makes_two_mana_of_different_colors()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Enter(game, "Component Pouch");
        Assert.Equal(-1, Makes(game, it, Color.Blue));
        Count(game, it, "component", 1);
        Assert.Equal(2, Makes(game, it, Color.Blue));
        Assert.Equal((0, true, 2), (Counters(game, it, "component"), Tapped(game, it), Colors.All.Count(x => game.P0().Pool.Of(x) == 1)));
    }

    [Fact]
    public void Trade_Caravan_untaps_a_basic_land_in_the_others_upkeep()
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Trade Caravan", "{W}");
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        game.Emit(new Tapped(Put(game, Thing("Isle", "", "Land"), P0)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "currency"));
        Next(game, P0, Step.Upkeep);
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((2, false), (Counters(game, it, "currency"), Offered(game, it)));
        Next(game, P1, Step.Main1);
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Pay(game, it);
        Assert.Equal((0, false), (Counters(game, it, "currency"), Tapped(game, land)));
    }

    [Fact]
    public void Trade_Caravan_untaps_no_land_that_isnt_basic()
    {
        var game = Start();
        var it = Enter(game, "Trade Caravan");
        Count(game, it, "currency", 2);
        Put(game, Thing("Isle", "", "Land"), P0);
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Put(game, "Plains", P1);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("Myojin of Life's Web", "divinity")]
    [InlineData("Myojin of Infinite Rage", "divinity")]
    [InlineData("Myojin of Night's Reach", "divinity")]
    [InlineData("Myojin of Seeing Winds", "divinity")]
    [InlineData("Myojin of Cryptic Dreams", "indestructible")]
    [InlineData("Myojin of Roaring Blades", "indestructible")]
    [InlineData("Myojin of Towering Might", "indestructible")]
    public void A_myojin_that_wasnt_cast_has_no_counter(string name, string kind)
    {
        var game = Start();
        var it = Enter(game, name);
        Mine(game);
        Assert.Equal((0, false, false), (Counters(game, it, kind), Has(game, it, "Indestructible"), Offered(game, it)));
    }

    [Fact]
    public void Myojin_of_Lifes_Web_puts_down_creatures_from_the_hand()
    {
        var game = Start(new Do("One|Two|Relic"));
        var it = Play(game, "Myojin of Life's Web", "{6}{G}{G}{G}");
        Assert.Equal((1, true), (Counters(game, it, "divinity"), Has(game, it, "Indestructible")));
        var cards = new[] { Held(game, Creature("One")), Held(game, Creature("Two")), Held(game, Creature("Kept")), Held(game, Relic), Held(game, Creature("One"), P1) };
        Pay(game, it);
        Assert.Equal(("Battlefield,Battlefield,Hand,Hand,Hand", false), (Zones(game, cards), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Myojin_of_Infinite_Rage_destroys_all_lands()
    {
        var game = Start();
        var it = Play(game, "Myojin of Infinite Rage", "{7}{R}{R}{R}");
        Assert.Equal((1, true), (Counters(game, it, "divinity"), Has(game, it, "Indestructible")));
        var (mine, theirs, relic) = (Put(game, "Forest"), Put(game, "Plains", P1), Put(game, Relic, P1));
        Pay(game, it);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", false), (Zones(game, mine, theirs, relic), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Myojin_of_Nights_Reach_empties_the_opponents_hand()
    {
        var game = Start();
        var it = Play(game, "Myojin of Night's Reach", "{5}{B}{B}{B}");
        Assert.Equal((1, true), (Counters(game, it, "divinity"), Has(game, it, "Indestructible")));
        Held(game, Relic);
        for (var i = 0; i < 3; i++)
            Held(game, Relic, P1);
        Pay(game, it);
        Assert.Equal((1, 0, 3, false), (Hand(game), Hand(game, P1), Milled(game, P1), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Myojin_of_Seeing_Winds_draws_for_each_of_its_players_permanents()
    {
        var game = Start();
        var it = Play(game, "Myojin of Seeing Winds", "{7}{U}{U}{U}");
        Assert.Equal((1, true), (Counters(game, it, "divinity"), Has(game, it, "Indestructible")));
        Put(game, "Forest");
        Put(game, Idol, P0);
        Foe(game);
        Pay(game, it);
        Assert.Equal((3, false), (Hand(game), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Myojin_of_Cryptic_Dreams_copies_a_permanent_spell_three_times()
    {
        var game = Start();
        var it = Play(game, "Myojin of Cryptic Dreams", "{5}{U}{U}{U}");
        Assert.Equal((1, true), (Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
        Cast(game, Trick, settle: false);
        Assert.False(Offered(game, it));
        Settle(game);
        Cast(game, Creature("Beast", 3, 3), settle: false);
        Pay(game, it);
        Assert.Equal((4, 3, false), (On(game, "Beast"), Tokens(game).Count(x => x.Card.Name == "Beast" && PT(game, x.Id) == "3/3"), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("P1|Foe|Other", 13, "Graveyard,Graveyard,Battlefield")]
    [InlineData("Foe", 20, "Graveyard,Battlefield,Battlefield")]
    public void Myojin_of_Roaring_Blades_strikes_up_to_three_targets(string targets, int life, string zones)
    {
        var game = Start(new Do(targets));
        var it = Play(game, "Myojin of Roaring Blades", "{5}{R}{R}{R}");
        Assert.Equal((1, true), (Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
        var creatures = new[] { Foe(game, toughness: 7), Foe(game, "Other"), Foe(game, "Third") };
        Pay(game, it);
        Assert.Equal((life, zones, false), (Life(game, P1), Zones(game, creatures), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Myojin_of_Towering_Might_spreads_eight_counters_and_trample()
    {
        var game = Start(new Do("Mine|Other"));
        var it = Play(game, "Myojin of Towering Might", "{5}{G}{G}{G}");
        Assert.Equal((1, true), (Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
        var (mine, other, third, foe) = (Mine(game), Mine(game, "Other"), Mine(game, "Third"), Foe(game));
        Pay(game, it);
        Assert.Equal((8, 0, 0), (Counters(game, mine) + Counters(game, other), Counters(game, third), Counters(game, foe)));
        Assert.True(Counters(game, mine) > 0 && Counters(game, other) > 0);
        Assert.Equal((true, true, false, false), (Has(game, mine, "Trample"), Has(game, other, "Trample"), Has(game, third, "Trample"), Has(game, it, "Indestructible")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Trample"));
        Assert.Equal(8, Counters(game, mine) + Counters(game, other));
    }

    [Theory]
    [InlineData("Ancient Hydra", "{4}{R}", 5)]
    [InlineData("Woodripper", "{3}{G}{G}", 3)]
    [InlineData("Defender en-Vec", "{3}{W}", 4)]
    [InlineData("Phyrexian Prowler", "{3}{B}", 3)]
    [InlineData("Jolting Merfolk", "{2}{U}{U}", 4)]
    public void Ancient_Hydra_Woodripper_Defender_en_Vec_Phyrexian_Prowler_and_Jolting_Merfolk_fade(string name, string mana, int count)
    {
        var game = Start();
        var it = Play(game, name, mana);
        Assert.Equal(count, Counters(game, it, "fade"));
        for (var left = count - 1; left >= 0; left--)
        {
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
            Assert.Equal((left, Zone.Battlefield), (Counters(game, it, "fade"), In(game, it)));
        }
        Assert.False(Offered(game, it, "{1}"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("P1", 1)]
    [InlineData("Foe", 0)]
    public void Ancient_Hydra_spits_a_damage_for_a_fade_counter(string at, int lost)
    {
        var game = Start(new Do(at));
        var it = Enter(game, "Ancient Hydra");
        var foe = Foe(game);
        Pay(game, it, "{1}");
        Assert.Equal((4, 20 - lost, 1 - lost), (Counters(game, it, "fade"), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Woodripper_destroys_an_artifact_for_a_fade_counter()
    {
        var game = Start();
        var it = Enter(game, "Woodripper");
        Put(game, Idol, P1);
        Assert.False(Offered(game, it, "{1}"));
        var relic = Put(game, Relic, P1);
        Pay(game, it, "{1}");
        Assert.Equal((2, Zone.Graveyard), (Counters(game, it, "fade"), In(game, relic)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Defender_en_Vec_prevents_two_damage_to_a_player_or_creature(string who)
    {
        var game = Start(new Do(who));
        var it = Enter(game, "Defender en-Vec");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        Pay(game, it);
        Assert.Equal(3, Counters(game, it, "fade"));
        for (var i = 1; i <= 2; i++)
        {
            Hit(game, foe, P0, 3, combat: false);
            Hit(game, foe, mine, 3);
        }
        Assert.Equal(who == "P0" ? (16, 6) : (14, 4), (Life(game), Damage(game, mine)));
    }

    [Fact]
    public void Phyrexian_Prowler_grows_for_a_turn_for_a_fade_counter()
    {
        var game = Start();
        var it = Enter(game, "Phyrexian Prowler");
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("5/5", 1), (PT(game, it), Counters(game, it, "fade")));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Jolting_Merfolk_tap_a_creature_for_a_fade_counter()
    {
        var game = Start();
        var it = Enter(game, "Jolting Merfolk");
        var foe = Foe(game);
        Pay(game, it);
        Assert.Equal((3, true, false), (Counters(game, it, "fade"), Tapped(game, foe), Tapped(game, it)));
    }

    [Fact]
    public void Flame_Channeler_burns_up_when_its_players_spell_deals_damage()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Flame Channeler // Embodiment of Flame", "{1}{R}");
        Cast(game, "Shock", P1);
        Hit(game, it, P1, 1);
        Cast(game, "Divination");
        Assert.Equal("2/2 Red Creature Human Wizard", Looks(game, it));
        Cast(game, "Shock");
        Assert.Equal(("3/3 Red Creature Elemental Wizard", 0), (Looks(game, it), Counters(game, it, "flame")));
        Cast(game, "Shock", P1);
        Assert.Equal(0, Counters(game, it, "flame"));
        Assert.False(Offered(game, it, "{1}"));
        Cast(game, "Shock");
        Assert.Equal(("3/3 Red Creature Elemental Wizard", 1), (Looks(game, it), Counters(game, it, "flame")));
        var top = Top(game, "Shock");
        Pay(game, it, "{1}");
        Assert.Equal((0, Zone.Exile, true), (Counters(game, it, "flame"), In(game, top), CanCast(game, top)));
        Turn(game, P1);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Ominous_Seas_foreshadow_a_kraken()
    {
        var game = Start();
        var it = Play(game, "Ominous Seas", "{1}{U}");
        Cast(game, "Divination");
        Assert.Equal(2, Counters(game, it, "foreshadow"));
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal(2, Counters(game, it, "foreshadow"));
        Count(game, it, "foreshadow", 5);
        Assert.False(Offered(game, it));
        Count(game, it, "foreshadow", 2);
        Pay(game, it);
        Assert.Equal((1, "8/8 Blue Creature Kraken"), (Counters(game, it, "foreshadow"), Made(game)));
        var other = Held(game, Named("Ominous Seas"));
        var before = Hand(game);
        Pay(game, other, "{2}");
        Assert.Equal((Zone.Graveyard, before, 2), (In(game, other), Hand(game), Counters(game, it, "foreshadow")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bribers_Purse_keeps_a_creature_from_attacking_and_blocking_for_a_turn(bool theirTurn)
    {
        var game = Start(new Do("Foe"));
        var it = Spending(game, "Briber's Purse", "{3}");
        Assert.Equal(3, Counters(game, it, "gem"));
        var (mine, foe) = (Mine(game), Foe(game));
        if (theirTurn)
            Turn(game, P1);
        Assert.True(theirTurn ? Attacks(game, foe) : Blocks(game, foe, mine));
        Pay(game, it, "{1}{T}");
        Assert.False(theirTurn ? Attacks(game, foe) : Blocks(game, foe, mine));
        Assert.Equal(2, Counters(game, it, "gem"));
        Turn(game, P1);
        Assert.True(Attacks(game, foe));
        Turn(game, P0);
        Count(game, it, "gem", -2);
        Assert.Equal((Zone.Battlefield, false), (In(game, it), Offered(game, it, "{1}")));
    }

    [Fact]
    public void Fylgja_shields_the_enchanted_creature()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Fylgja", "{W}");
        Assert.Equal((mine, 4), (game.State.Object(it).AttachedTo, Counters(game, it, "healing")));
        Pay(game, it, "", "prevent");
        Pay(game, it, "", "prevent");
        Assert.Equal(2, Counters(game, it, "healing"));
        Hit(game, foe, mine, 3);
        Assert.Equal((1, Zone.Battlefield), (Damage(game, mine), In(game, mine)));
        Pay(game, it, "{2}{W}", "put a healing");
        Assert.Equal(3, Counters(game, it, "healing"));
        Pay(game, it, "", "prevent");
        Turn(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Count(game, it, "healing", -2);
        Assert.False(Offered(game, it, "", "prevent"));
    }

    [Fact]
    public void Ursine_Fylgja_shields_itself()
    {
        var game = Start();
        var it = Play(game, "Ursine Fylgja", "{4}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal(4, Counters(game, it, "healing"));
        Pay(game, it, "", "prevent");
        Hit(game, foe, mine, 1);
        Hit(game, foe, it, 2);
        Assert.Equal((1, 1, 3), (Damage(game, it), Damage(game, mine), Counters(game, it, "healing")));
        Pay(game, it, "{2}{W}", "put a healing");
        Assert.Equal(4, Counters(game, it, "healing"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Drake_Hatcher_incubates_as_much_as_it_hits_for(int spells)
    {
        var game = Start();
        var it = Play(game, "Drake Hatcher", "{1}{U}");
        Assert.True(Has(game, it, "Vigilance"));
        for (var i = 0; i < spells; i++)
            Cast(game, Trick);
        Fight(game, [it]);
        Assert.Equal((1 + spells, 19 - spells, false), (Counters(game, it, "incubation"), Life(game, P1), Tapped(game, it)));
        Assert.Equal(spells == 2, Offered(game, it));
        if (spells == 0)
            return;
        Pay(game, it);
        Assert.Equal((0, "2/2 Blue Creature Drake", true), (Counters(game, it, "incubation"), Made(game), Has(game, Token(game, "Drake"), "Flying")));
    }

    [Fact]
    public void Icatian_Javelineers_throw_one_javelin()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Icatian Javelineers", "{W}");
        Assert.Equal(1, Counters(game, it, "javelin"));
        Pay(game, it, "{T}");
        Assert.Equal((0, 19), (Counters(game, it, "javelin"), Life(game, P1)));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    static CardDefinition Ghost => Creature("Ghost", 1, 1, "Spirit");

    static CardDefinition Prayer => Thing("Prayer", "{1}", "Instant") with { Subtypes = ["Arcane"] };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Baku_Altar_gathers_ki_and_makes_a_spirit(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Baku Altar", "{2}");
        Cast(game, Bear);
        Cast(game, Trick);
        Assert.Equal(0, Counters(game, it, "ki"));
        Cast(game, Ghost);
        Cast(game, Prayer);
        Assert.Equal(yes ? 2 : 0, Counters(game, it, "ki"));
        Assert.Equal(yes, Offered(game, it, "{2}"));
        if (!yes)
            return;
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, "1/1 Colorless Creature Spirit"), (Counters(game, it, "ki"), Made(game)));
    }

    /// <summary>Plays a card that flips with two ki counters, and flips it.</summary>
    static ObjectId Flipped(Game game, string name, string mana, string looks)
    {
        var it = Play(game, name, mana);
        Cast(game, Bear);
        Cast(game, Ghost);
        Assert.Equal(1, Counters(game, it, "ki"));
        Begin(game, Step.End);
        Assert.StartsWith("2/2", Looks(game, it));
        Begin(game, Step.Main1);
        Cast(game, Prayer);
        Next(game, P1, Step.End);
        Assert.Equal((looks, 2), (Looks(game, it), Counters(game, it, "ki")));
        Turn(game, P0);
        return it;
    }

    [Fact]
    public void Cunning_Bandit_flips_and_turns_a_creature_for_a_turn()
    {
        var game = Start();
        var it = Flipped(game, "Cunning Bandit // Azamuki, Treachery Incarnate", "{1}{R}{R}", "5/2 Red Creature Spirit");
        var foe = Foe(game);
        Pay(game, it);
        Assert.Equal((1, P0), (Counters(game, it, "ki"), Controller(game, foe)));
        Turn(game, P1);
        Assert.Equal(P1, Controller(game, foe));
    }

    [Fact]
    public void Faithful_Squire_flips_and_prevents_all_damage_to_a_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Flipped(game, "Faithful Squire // Kaiso, Memory of Loyalty", "{1}{W}{W}", "3/4 White Creature Spirit");
        Assert.True(Has(game, it, "Flying"));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it);
        Hit(game, foe, mine, 5);
        Hit(game, foe, mine, 5);
        Hit(game, foe, it, 1);
        Assert.Equal((Zone.Battlefield, 0, 1, 1), (In(game, mine), Damage(game, mine), Damage(game, it), Counters(game, it, "ki")));
        Turn(game, P1);
        Hit(game, foe, mine, 5);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Hired_Muscle_flips_and_lends_fear()
    {
        var game = Start(new Do("Mine"));
        var it = Flipped(game, "Hired Muscle // Scarmaker", "{1}{B}{B}", "4/4 Black Creature Spirit");
        var (mine, foe, robot) = (Mine(game), Foe(game), Put(game, Robot, P1));
        Pay(game, it);
        Assert.Equal((1, true, false, true), (Counters(game, it, "ki"), Has(game, mine, "Fear"), Blocks(game, foe, mine), Blocks(game, robot, mine)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Fear"));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Callow_Jushi_flips_and_counters_what_isnt_paid_for(bool pays, Zone zone)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Flipped(game, "Callow Jushi // Jaraku the Interloper", "{1}{U}{U}", "3/4 Blue Creature Spirit");
        Next(game, P1);
        var bear = Cast(game, Bear, P1, settle: false);
        Pool(game, "{3}", P1);
        Pay(game, it, settle: false);
        Pool(game, "{3}", P1);
        Settle(game);
        Assert.Equal((zone, 1, pays ? 1 : 3), (In(game, bear), Counters(game, it, "ki"), PoolOf(game, P1)));
    }

    [Fact]
    public void Callow_Jushi_counters_the_spell_of_a_player_who_cant_pay()
    {
        var game = Start();
        var it = Flipped(game, "Callow Jushi // Jaraku the Interloper", "{1}{U}{U}", "3/4 Blue Creature Spirit");
        Next(game, P1);
        var bear = Cast(game, Bear, P1, settle: false);
        Pay(game, it, settle: false);
        Pool(game, "{1}", P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Bandits_Haul_takes_loot_once_a_turn_for_crimes()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Bandit's Haul", "{3}");
        Cast(game, "Divination");
        Assert.Equal(0, Counters(game, it, "loot"));
        Cast(game, "Shock");
        Cast(game, "Shock");
        Assert.Equal(1, Counters(game, it, "loot"));
        Assert.False(Offered(game, it, "{2}", "draw"));
        Turn(game, P1);
        Cast(game, "Shock");
        Assert.Equal(2, Counters(game, it, "loot"));
        var before = Hand(game);
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((0, before + 1), (Counters(game, it, "loot"), Hand(game)));
        Assert.Equal("BGRUW", TapsFor(game, it));
    }

    [Fact]
    public void Bandits_Haul_is_no_reward_for_what_isnt_a_crime()
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Enter(game, "Bandit's Haul");
        Cast(game, "Shock");
        Cast(game, "Shock", P1);
        Assert.Equal(0, Counters(game, it, "loot"));
    }

    [Fact]
    public void Vat_of_Rebirth_fills_with_the_fallen_and_returns_one()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Vat of Rebirth", "{B}");
        var (mine, relic, token, idol, foe) = (Mine(game), Put(game, Relic, P0), PutToken(game, "Tok", 1, 1), Put(game, Idol, P0), Foe(game));
        Dies(game, foe);
        Dies(game, idol);
        Assert.Equal(0, Counters(game, it, "oil"));
        Dies(game, relic);
        Dies(game, token);
        Dies(game, mine);
        Assert.Equal((3, false), (Counters(game, it, "oil"), Offered(game, it, "{2}{B}")));
        Dies(game, Put(game, Robot, P0));
        Assert.Equal(4, Counters(game, it, "oil"));
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((0, "Battlefield,Graveyard,Graveyard"), (Counters(game, it, "oil"), Zones(game, mine, relic, foe)));
    }

    [Fact]
    public void Incubation_Sac_hatches_golems()
    {
        var game = Start();
        var it = Play(game, "Incubation Sac", "{G}");
        Assert.Equal(3, Counters(game, it, "oil"));
        OnlyAsASorcery(game, it, "{4}");
        Pay(game, it, "{4}{T}");
        Assert.Equal((2, "3/3 Colorless Artifact Creature Golem Phyrexian"), (Counters(game, it, "oil"), Made(game)));
    }

    [Fact]
    public void Predation_Steward_feeds_a_creature_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Predation Steward", "{1}{G}");
        Assert.Equal(2, Counters(game, it, "oil"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{2}{G}");
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal((1, "4/4", "2/2"), (Counters(game, it, "oil"), PT(game, mine), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Migloz_spends_his_oil_three_ways()
    {
        var game = Start();
        var it = Play(game, "Migloz, Maze Crusher", "{1}{R}{G}");
        Assert.Equal(5, Counters(game, it, "oil"));
        var relic = Put(game, Relic, P1);
        Pay(game, it, "{2}", "+2/+2");
        Assert.Equal((3, "6/6"), (Counters(game, it, "oil"), PT(game, it)));
        Pay(game, it, "{3}", "destroy");
        Assert.Equal((0, Zone.Graveyard), (Counters(game, it, "oil"), In(game, relic)));
        Put(game, Idol, P1);
        Count(game, it, "oil", 1);
        Assert.False(Offered(game, it, "{3}", "destroy"));
        Assert.False(Offered(game, it, "{3}", "+2/+2"));
        Pay(game, it, "{1}", "vigilance");
        Assert.Equal((0, true, true), (Counters(game, it, "oil"), Has(game, it, "Vigilance"), Has(game, it, "Menace")));
        Turn(game, P1);
        Assert.Equal(("4/4", false, false), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Menace")));
    }

    [Fact]
    public void Serum_Sovereign_drinks_oil_to_draw_and_scry()
    {
        var game = Start();
        var it = Play(game, "Serum Sovereign", "{4}{U}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Bear);
        Cast(game, Trick, P1);
        Assert.Equal((0, false), (Counters(game, it, "oil"), Offered(game, it, "{U}")));
        Cast(game, Trick);
        Pay(game, it, "{U}");
        Assert.Equal((0, 1, 2), (Counters(game, it, "oil"), Hand(game), Scried(game)));
    }

    [Fact]
    public void Sawblade_Scamp_throws_oil_at_the_opponent()
    {
        var game = Start();
        var it = Play(game, "Sawblade Scamp", "{R}");
        Assert.True(Has(game, it, "Haste"));
        Cast(game, Bear);
        Assert.False(Offered(game, it));
        Cast(game, Idol);
        Pay(game, it, "{T}");
        Assert.Equal((0, 19, 20), (Counters(game, it, "oil"), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Glistener_Seer_scries_three_times()
    {
        var game = Start();
        var it = Play(game, "Glistener Seer", "{U}");
        for (var left = 3; left > 0; left--)
        {
            Assert.Equal((left, 3 - left), (Counters(game, it, "oil"), Scried(game)));
            Pay(game, it, "{T}");
            game.Emit(new Untapped(it));
        }
        Assert.Equal((3, false), (Scried(game), Offered(game, it)));
    }

    [Theory]
    [InlineData("Artifact", true, true)]
    [InlineData("Creature", true, true)]
    [InlineData("Enchantment", true, false)]
    [InlineData("Creature", false, false)]
    public void The_Monumental_Facade_oils_an_artifact_or_creature(string type, bool mine, bool offered)
    {
        var game = Start(new Do("What"));
        var it = PlayLand(game, "The Monumental Facade");
        Assert.Equal((2, "C"), (Counters(game, it, "oil"), TapsFor(game, it)));
        var what = Put(game, Thing("What", "{1}", type), mine ? P0 : P1);
        Assert.Equal(offered, Offered(game, it));
        if (!offered)
            return;
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((1, 1), (Counters(game, it, "oil"), Counters(game, what, "oil")));
    }

    [Theory]
    [InlineData("Novijen Sages", 2)]
    [InlineData("Tayam, Luminous Enigma", 3)]
    [InlineData("Tekuthal, Inquiry Dominus", 3)]
    public void Novijen_Sages_Tayam_and_Tekuthal_take_counters_from_among_creatures(string name, int count)
    {
        var game = Start(new Sharing(("One", count - 1), ("Two", 1)));
        var it = Enter(game, name);
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        Settle(game);
        foreach (var id in new[] { one, two })
            foreach (var kind in game.State.Object(id).CounterMap.Keys.ToList())
                Count(game, id, kind, -Counters(game, id, kind));
        Count(game, one, "+1/+1", count);
        Count(game, two, "+1/+1", count);
        Use(game, it, "remove");
        Assert.Equal((1, count - 1), (Counters(game, one), Counters(game, two)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 2)]
    public void Ooze_Flux_makes_an_ooze_as_large_as_the_counters_it_took(int one, int two)
    {
        var game = Start(new Sharing(("One", one), ("Two", two)));
        var it = Enter(game, "Ooze Flux");
        var (first, second) = (Mine(game, "One"), Mine(game, "Two"));
        Assert.False(Offered(game, it, "{1}{G}"));
        Count(game, first, "+1/+1", 3);
        Count(game, second, "+1/+1", 3);
        Pay(game, it, "{1}{G}");
        Assert.Equal((3 - one, 3 - two, $"{one + two}/{one + two} Green Creature Ooze"), (Counters(game, first), Counters(game, second), Made(game)));
    }

    [Fact]
    public void Retribution_of_the_Ancients_shrinks_by_the_counters_of_all_creatures()
    {
        var game = Start(new Do("Foe", number: 3));
        var it = Enter(game, "Retribution of the Ancients");
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game, power: 5, toughness: 5));
        Count(game, one, "+1/+1", 2);
        Count(game, two, "+1/+1", 2);
        Pay(game, it, "{B}");
        Assert.Equal((1, "2/2"), (Counters(game, one) + Counters(game, two), PT(game, foe)));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(11, true)]
    public void The_Filigree_Sylex_burns_ten_oil_of_any_permanents(int oil, bool offered)
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "The Filigree Sylex");
        var (land, mine) = (Put(game, "Forest"), Mine(game));
        Count(game, land, "oil", 5);
        Count(game, mine, "oil", oil - 5);
        Assert.Equal(offered, Offered(game, it, "", "remove ten"));
        if (!offered)
            return;
        Pay(game, it, "{T}", "remove ten");
        Assert.Equal((1, 10, Zone.Graveyard), (Counters(game, land, "oil") + Counters(game, mine, "oil"), Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(4, 1)]
    public void Overseer_of_Vault_76_takes_three_quests_from_among_permanents_or_none(int quests, int counters)
    {
        var game = Start();
        var it = Enter(game, "Overseer of Vault 76");
        var land = Put(game, "Forest");
        Count(game, it, "quest", 1 - Counters(game, it, "quest"));
        Count(game, land, "quest", quests - 1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((quests - 3 * counters, counters), (Counters(game, it, "quest") + Counters(game, land, "quest"), Counters(game, it)));
    }

    [Fact]
    public void Galloping_Lizrog_gathers_twice_the_counters_it_takes()
    {
        var game = Start(new Sharing(("One", 2), ("Two", 1)));
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        Count(game, one, "+1/+1", 2);
        Count(game, two, "+1/+1", 2);
        var it = Cast(game, "Galloping Lizrog");
        Assert.Equal((0, 1, 6), (Counters(game, one), Counters(game, two), Counters(game, it)));
    }

    [Fact]
    public void Light_Up_the_Night_takes_loyalty_from_among_planeswalkers()
    {
        var game = Start(new Do("P1", number: 4));
        var it = Buried(game, Named("Light Up the Night"));
        var (one, two) = (Put(game, Walker with { Name = "One", Loyalty = 3 }, P0), Put(game, Walker with { Name = "Two", Loyalty = 4 }, P0));
        Pool(game, "{3}{R}");
        game.Emit(new PriorityGiven(P0));
        var flashback = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it);
        Assert.Equal(7, flashback.MaxX);
        game.Take(flashback, P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 16, 3), (In(game, it), Life(game, P1), Counters(game, one, "loyalty") + Counters(game, two, "loyalty")));
    }

    [Theory]
    [InlineData("First")]
    [InlineData("Second")]
    public void Moxite_Refinery_moves_the_counters_of_the_artifact_or_creature_said(string which)
    {
        var game = Start(new InTurn("Relic", which));
        var it = Enter(game, "Moxite Refinery");
        var (first, second, relic) = (Mine(game, "First"), Mine(game, "Second"), Put(game, Relic, P1));
        Count(game, first, "+1/+1", 2);
        Count(game, second, "+1/+1", 2);
        Pay(game, it, "{2}{T}");
        Assert.Equal((which == "First" ? 0 : 2, which == "First" ? 2 : 0, 2), (Counters(game, first), Counters(game, second), Counters(game, relic, "charge")));
    }

    [Fact]
    public void Undergrowth_Scavenger_counts_itself_when_it_comes_from_a_graveyard()
    {
        var game = Start(new Do("Undergrowth Scavenger"));
        Buried(game, Bear, P1);
        Buried(game, Relic, P1);
        var it = Buried(game, Named("Undergrowth Scavenger"));
        Cast(game, "Zombify");
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Unbreathing_Horde_counts_itself_in_the_graveyard_but_not_on_the_battlefield()
    {
        var game = Start(new Do("Unbreathing Horde"));
        Mine(game, type: "Zombie");
        Buried(game, Creature("Dead", type: "Zombie"));
        var it = Buried(game, Named("Unbreathing Horde"));
        Cast(game, "Zombify");
        Assert.Equal((Zone.Battlefield, 3), (In(game, it), Counters(game, it)));
        Assert.Equal(3, Counters(game, Cast(game, "Unbreathing Horde")));
    }

}
