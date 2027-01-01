using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 094: a random sample of the cards that had no play of their own.</summary>
public sealed class Parcel094Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, and keeps what was asked.</summary>
    sealed class Mind(Do first) : IDecisionMaker
    {
        public Do Rest { get; set; } = first;

        public readonly List<Decision> Asked = [];

        /// <summary>The planeswalker that all attack.</summary>
        public ObjectId? At { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision is ChooseAttackers { LegalAttacks: { } legal } && At is { } walker
                ? new DecisionResponse(Attacks: [.. legal.Where(x => Rest.Attacking.Contains(x.Attacker) && x.Defender == TargetRef.Of(walker))])
                : Rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static void Unmask(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Suspend" or "Typecycling" or "Warp" or "Evoke" or "Unearth")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Does this in a main phase of the other player's turn, and goes on in your next.</summary>
    static void Theirs(Game game, Action does)
    {
        Turn(game, P1);
        does();
        Turn(game, P0);
    }

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    static void Lands(Game game, string name, int count, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++) Put(game, name, of);
    }

    /// <summary>A permanent changes its controller for good.</summary>
    static void Taken(Game game, ObjectId id, PlayerId by)
    {
        game.Emit(new ControlChanged(id, by));
        Settle(game);
    }

    static CardDefinition Gear => Thing("Gear", "{1}", "Artifact");

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    static void Wants(Game game, string wants, PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false)
    {
        var mind = Of(game, who);
        mind.Rest = new Do(wants, no, number, says, yes, few);
        _agents.GetValue(game, _ => [])[(who ?? P0).Value] = mind.Rest;
    }

    static ObjectId Walker(Game game, int loyalty = 5, PlayerId? owner = null, string name = "Walker")
    {
        var id = Put(game, Thing(name, "{3}", "Planeswalker"), owner ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty));
        Settle(game);
        return id;
    }

    static int Loyalty(Game game, ObjectId id) => Counters(game, id, "loyalty");

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static string TopOf(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    /// <summary>The last cards of a library in alphabetical order, where their order is random or the player's.</summary>
    static string BottomOf(Game game, int count, PlayerId? of = null) => string.Join(",", Names(game, game.State.Player(of ?? P0).Library.TakeLast(count)).Split(',').Order());

    /// <summary>Destroys these as an effect does, which regeneration may replace.</summary>
    static void Smash(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Destroy(id);
        Settle(game);
    }

    static string Pooled(Game game) => string.Concat("WUBRG".Select(x => new string(x, game.P0().Pool.Of(Colors.OfSymbol(x.ToString()).Value)))) + new string('C', game.P0().Pool.Total - "WUBRG".Sum(x => game.P0().Pool.Of(Colors.OfSymbol(x.ToString()).Value)));

    /// <summary>Makes mana of a source with this much in the pool, nothing using the stack: what is in the pool then, or null if it can't.</summary>
    static string Makes(Game game, ObjectId source, Color? color = null, string mana = "")
    {
        Pool(game, mana);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = (LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color)
            ?? actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase));
        if (action is not null) game.Take(action, P0);
        game.TapsForManaByHand = [];
        if (action is null) return null;
        Assert.Empty(game.State.Stack);
        return Pooled(game);
    }

    /// <summary>Casts a card for another cost than its mana cost, with an empty pool: whether that was offered.</summary>
    static bool Instead(Game game, ObjectId card)
    {
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative >= 0);
        if (cast is null) return false;
        game.Take(cast, P0);
        Settle(game);
        return true;
    }

    /// <summary>Whether this card, wherever it is, may be played as a land now.</summary>
    static bool CanPlayLand(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<PlayLand>().Any(x => x.Card == card);
    }

    [Theory]
    [InlineData("", "", "", "", "3/3")]
    [InlineData("Desert", "", "", "", "4/4")]
    [InlineData("", "Desert", "", "", "4/4")]
    [InlineData("Desert", "Desert", "", "", "5/5")]
    [InlineData("Forest", "Forest", "Desert", "Desert", "3/3")]
    public void Ramunap_Hydra_grows_with_a_Desert_in_play_and_one_in_your_graveyard(string land, string buried, string theirs, string theirBuried, string size)
    {
        var game = Start();
        var it = Play(game, "Ramunap Hydra", "{3}{G}");
        Assert.Equal("3/3 Reach,Trample,Vigilance", Is(game, it));
        if (land != "") Put(game, land);
        if (buried != "") Grave(game, buried);
        if (theirs != "") Put(game, theirs, P1);
        if (theirBuried != "") Grave(game, theirBuried, P1);
        Settle(game);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(0, "4/4")]
    [InlineData(1, "5/5")]
    [InlineData(2, "6/6")]
    public void Kavu_Mauler_grows_for_each_other_attacking_Kavu(int kavu, string size)
    {
        var game = Start();
        var it = Play(game, "Kavu Mauler", "{4}{G}{G}");
        ObjectId[] pack = [.. Enumerable.Range(0, kavu).Select(x => Mine(game, name: "Kavu" + x, type: "Kavu"))];
        Mine(game, name: "Lazy", type: "Kavu");
        var bear = Mine(game);
        Declare(game, [it, bear, .. pack]);
        Assert.Equal(size + " Trample", Is(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(true, "Man", "Ape,Bear,Woman")]
    [InlineData(false, "", "Ape,Bear,Man,Woman")]
    public void Courageous_Outrider_finds_a_Human_among_four(bool yes, string hand, string below)
    {
        var game = Start(new Do("Fifth|Man", yes: yes));
        Top(game, Creature("Fifth", type: "Human"));
        Deck(game, "Ape:1 Bear:1");
        Top(game, Creature("Man", type: "Human"));
        Top(game, Creature("Woman", type: "Human"));
        Assert.Equal("3/4", PT(game, Play(game, "Courageous Outrider", "{3}{W}")));
        Assert.Equal((hand, "Fifth", below), (HandOf(game), TopOf(game, 1), BottomOf(game, yes ? 3 : 4)));
        if (yes) Assert.Equal("Man,Woman", Offer(game));
    }

    [Theory]
    [InlineData("Forest", "Gorilla Pack")]
    [InlineData("Overgrown Tomb", "Gorilla Pack")]
    [InlineData("Plains", "")]
    public void Gorilla_Pack_attacks_only_over_Forests(string land, string attacks)
    {
        var game = Start();
        Tire(game, Put(game, "Forest"));
        var it = Play(game, "Gorilla Pack", "{2}{G}");
        Put(game, land, P1);
        Assert.Equal(attacks, Declare(game, it));
    }

    [Fact]
    public void Gorilla_Pack_is_sacrificed_without_a_Forest()
    {
        var game = Start();
        var (forest, other) = (Put(game, "Forest"), Put(game, "Forest"));
        Put(game, "Forest", P1);
        Tire(game, forest, other);
        var it = Play(game, "Gorilla Pack", "{2}{G}");
        Dies(game, forest);
        Assert.Equal("3/3", PT(game, it));
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Gorilla Pack", "{2}{G}")));
    }

    [Theory]
    [InlineData("P1", 18, 5)]
    [InlineData("Walker", 20, 3)]
    public void Heartwood_Giant_throws_a_Forest_at_a_player_or_planeswalker(string at, int life, int loyalty)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Heartwood Giant", "{3}{G}{G}");
        var walker = Walker(game, owner: P1);
        Foe(game);
        Put(game, "Mountain");
        Put(game, "Forest", P1);
        Assert.False(Offered(game, it));
        var forest = Put(game, "Forest");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, life, loyalty, "P0,P1,Walker"), (In(game, forest), Life(game, P1), Loyalty(game, walker), Offer(game, "target")));
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Elspeths_Talent_teaches_a_planeswalker_and_leads_those_already_there()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Enter(game, "Jace Beleren");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Elspeth's Talent", "{2}{W}{W}");
        Assert.Equal(jace, game.State.Object(it).AttachedTo);
        game.Take(Abilities(game, jace).Single(x => x.Text.Contains("soldier", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((4, "1/1 White Creature Soldier, 1/1 White Creature Soldier, 1/1 White Creature Soldier"), (Loyalty(game, jace), Made(game)));
        Assert.Equal("4/4 Vigilance; 2/2", Is(game, mine, foe));
        Assert.Empty(Abilities(game, jace));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
        Turn(game, P0);
        game.Take(Abilities(game, jace).Single(x => x.Text.Contains("each player draws", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((6, "4/4 Vigilance", "3/3,3/3,3/3"), (Loyalty(game, jace), Is(game, mine), string.Join(",", Tokens(game).Select(x => PT(game, x.Id)))));
    }

    [Fact]
    public void Elspeths_Talent_on_their_planeswalker_gives_them_the_Soldiers_and_nothing_to_you()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Enter(game, "Jace Beleren", P1);
        Mine(game);
        Cast(game, "Elspeth's Talent");
        Assert.Empty(Abilities(game, jace));
        Turn(game, P1);
        game.Take(Abilities(game, jace, P1).Single(x => x.Text.Contains("soldier", StringComparison.OrdinalIgnoreCase)), P1);
        Settle(game);
        Assert.Equal((0, 3, 1), (Tokens(game).Count, Tokens(game, P1).Count, game.State.Battlefield.Count(x => x.Card.Name == "Mine" && PT(game, x.Id) == "2/2")));
    }

    [Fact]
    public void Mistform_Dreamer_becomes_another_type_until_end_of_turn()
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Mistform Dreamer", "{2}{U}");
        Assert.Equal(("2/1 Flying", "2/1 Blue Creature Illusion"), (Is(game, it), Looks(game, it)));
        Pay(game, it, "{1}");
        Assert.Equal("2/1 Blue Creature Goblin", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("2/1 Blue Creature Illusion", Looks(game, it));
    }

    [Fact]
    public void Wall_of_Limbs_grows_with_each_gain_and_drains_its_power()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Wall of Limbs", "{2}{B}");
        Assert.Equal(("0/3 Defender", ""), (Is(game, it), Declare(game, it)));
        Gain(game, 5);
        Gain(game, 1);
        Gain(game, 3, P1);
        Gain(game, -2);
        Assert.Equal("2/5", PT(game, it));
        game.Emit(new StepBegan(Step.Main2, P0));
        Pay(game, it, "{5}{B}{B}");
        Assert.Equal((Zone.Graveyard, "24:21"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Viashino_Shanktail_strikes_first_and_lends_it_to_an_attacker()
    {
        var game = Start(new Do("Mine"));
        Assert.Equal("3/1 FirstStrike", Is(game, Play(game, "Viashino Shanktail", "{3}{R}")));
        var (mine, other) = (Mine(game, 2, 2), Mine(game, 2, 2, "Other"));
        var foe = Foe(game, 5, 5);
        var held = Held(game, "Viashino Shanktail");
        Assert.False(Offered(game, held, "{2}{R}"));
        Declare(game, mine);
        Pay(game, held, "{2}{R}");
        Assert.Equal((Zone.Graveyard, "5/3 FirstStrike", "2/2", "Mine"), (In(game, held), Is(game, mine), Is(game, other), Offer(game, "target")));
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Shadowblood_Egg_becomes_two_mana_and_a_card()
    {
        var game = Start();
        var it = Play(game, "Shadowblood Egg", "{1}");
        Pay(game, it, "{2}{T}", settle: false);
        Assert.Equal((1, 0, 0, Zone.Graveyard), (game.State.Stack.Count, game.P0().Pool.Total, Hand(game), In(game, it)));
        Settle(game);
        Assert.Equal((1, 1, 2, 1), (game.P0().Pool.Of(Color.Black), game.P0().Pool.Of(Color.Red), game.P0().Pool.Total, Hand(game)));
    }

    [Theory]
    [InlineData(true, "Dead")]
    [InlineData(false, "")]
    public void Midnight_Scavengers_return_a_cheap_creature_card(bool yes, string hand)
    {
        var game = Start(new Do(yes: yes));
        Grave(game, Creature("Dead", cost: "{2}{G}"));
        Grave(game, Creature("Costly", cost: "{3}{G}"));
        Grave(game, Thing("Gear", "{1}", "Artifact"));
        Grave(game, Creature("Theirs"), P1);
        Assert.Equal("3/3", PT(game, Play(game, "Midnight Scavengers // Chittering Host", "{4}{B}")));
        Assert.Equal((hand, "Dead"), (HandOf(game), Offer(game)));
    }

    [Fact]
    public void Midnight_Scavengers_meld_with_Graf_Rats_into_the_Chittering_Host()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, "Graf Rats // Chittering Host");
        Put(game, "Midnight Scavengers // Chittering Host");
        Go(game, Step.BeginCombat);
        var host = Assert.Single(game.State.Battlefield, x => Now(game, x.Id).Subtypes.Contains("Eldrazi")).Id;
        Assert.Equal(("5/6 Colorless Creature Eldrazi Horror", "5/6 Haste,Menace; 3/2 Menace; 2/2"), (Looks(game, host), Is(game, host, mine, foe)));
        Assert.Equal((0, 0), (On(game, "Graf Rats"), On(game, "Midnight Scavengers")));
        Combat(game, Step.DeclareAttackers, [host]);
        Assert.Equal("", Blocks(game, (foe, host)));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("5/6 Haste,Menace; 2/2", Is(game, host, mine));
    }

    [Theory]
    [InlineData("Ape Trick", "Cat Rune", "Ape,Cat", "Trick", "Rune")]
    [InlineData("Trick", "Cat Rune", "Cat", "Trick", "Rune")]
    [InlineData("Gear Trick", "Rune", "Gear", "Trick", "Rune")]
    public void Dreams_of_Steel_and_Oil_exiles_from_hand_and_graveyard(string hand, string buried, string exiled, string handLeft, string buriedLeft)
    {
        static CardDefinition A(string name) => name switch { "Trick" or "Rune" => Trick(name: name), "Gear" => Gear, _ => Creature(name) };
        var game = Start();
        foreach (var x in hand.Split(' ')) Held(game, A(x), P1);
        foreach (var x in buried.Split(' ')) Grave(game, A(x), P1);
        Held(game, Creature("Own"));
        Grave(game, Creature("Own"));
        Play(game, "Dreams of Steel and Oil", "{B}");
        Assert.Equal((exiled, handLeft, buriedLeft, "Own"), (ExileOf(game, P1), HandOf(game, P1), GraveOf(game, P1), HandOf(game)));
    }

    [Fact]
    public void Krosan_Verge_fetches_a_Forest_and_a_Plains_tapped()
    {
        var game = Start(new Do("Temple Garden|Plains"));
        Deck(game, "Island Plains");
        Top(game, "Temple Garden");
        var it = PlayLand(game, "Krosan Verge");
        Assert.True(Tapped(game, it));
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{2}{T}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal("Plains:True,Temple Garden:True", string.Join(",", game.State.Battlefield.Select(x => $"{x.Card.Name}:{x.Tapped}").Order()));
    }

    [Fact]
    public void Uba_Mask_exiles_what_would_be_drawn_to_be_played_this_turn()
    {
        var game = Start();
        var it = Play(game, "Uba Mask", "{4}");
        var cards = Deck(game, "Plains Ape:1 Trick:1:Sorcery");
        var theirs = Deck(game, "Bolt:1:Instant", P1);
        Draws(game, 3);
        Draws(game, 1, P1);
        Assert.Equal((0, 0, "Ape,Plains,Trick", "Bolt"), (Hand(game), Hand(game, P1), ExileOf(game), ExileOf(game, P1)));
        Assert.All(cards, x => Assert.False(game.State.Object(x).FaceDown));
        Assert.True(CanPlayLand(game, cards[0]));
        As(game, cards[1], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
        Assert.False(For(game, theirs[0], "{1}"));
        Assert.True(For(game, theirs[0], "{1}", by: P1));
        Turn(game, P1);
        Assert.False(For(game, theirs[0], "{1}", by: P1));
        Turn(game, P0);
        Assert.False(For(game, cards[2], "{1}") || CanPlayLand(game, cards[0]));
        Dies(game, it);
        Draws(game, 1);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Uba_Mask_gives_nothing_to_play_once_it_is_gone()
    {
        var game = Start();
        var it = Put(game, "Uba Mask");
        var card = Deck(game, "Ape:1")[0];
        Draws(game, 1);
        Assert.True(For(game, card, "{1}"));
        Dies(game, it);
        Assert.False(For(game, card, "{1}"));
    }

    [Fact]
    public void Witchs_Web_strengthens_and_untaps()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Tire(game, mine);
        Play(game, "Witch's Web", "{1}{G}");
        Assert.Equal(("5/5 Reach", false), (Is(game, mine), Tapped(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(true, "Jungle Hollow", true, 21, "BG")]
    [InlineData(true, "Forest", true, 20, "G")]
    [InlineData(false, "Jungle Hollow", false, 20, "")]
    public void Vesuva_enters_tapped_as_a_copy_of_a_land_or_untapped_as_itself(bool yes, string land, bool tapped, int life, string taps)
    {
        var game = Start(new Do(land, yes: yes, few: !yes));
        Put(game, land, P1);
        Foe(game);
        var it = PlayLand(game, "Vesuva");
        Assert.Equal((tapped, life, taps), (Tapped(game, it), Life(game), TapsFor(game, it)));
        Assert.Equal(yes ? land : "Vesuva", game.State.Object(it).Card.Name);
    }

    [Fact]
    public void Fetid_Pools_is_an_Island_and_a_Swamp_and_cycles()
    {
        var game = Start();
        var it = PlayLand(game, "Fetid Pools");
        Assert.Equal((true, "BU", "Colorless Land Island Swamp"), (Tapped(game, it), TapsFor(game, it), Looks(game, it)));
        Tire(game, it);
        var held = Held(game, "Fetid Pools");
        Pay(game, held, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Hand(game)));
    }

    [Fact]
    public void Geode_Golem_tramples_and_has_no_commander_to_cast()
    {
        var game = Start();
        var it = Play(game, "Geode Golem", "{5}");
        var foe = Foe(game);
        Assert.Equal("5/3 Trample", Is(game, it));
        Fight(game, [it], (foe, it));
        Assert.Equal(("Battlefield,Graveyard", 17), (Zones(game, it, foe), Life(game, P1)));
    }

    [Fact]
    public void Thunderclap_burns_a_creature_for_a_Mountain_or_its_mana()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        var held = Held(game, "Thunderclap");
        Put(game, "Mountain", P1);
        Tire(game, Put(game, "Forest"));
        Assert.False(Instead(game, held));
        var land = Put(game, "Mountain");
        Tire(game, land);
        Assert.True(Instead(game, held));
        Assert.Equal((3, "Graveyard,Graveyard"), (Damage(game, foe), Zones(game, held, land)));
        Play(game, "Thunderclap", "{2}{R}");
        Assert.Equal((6, "Foe"), (Damage(game, foe), Offer(game, "target")));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Pulverize_destroys_all_artifacts_for_two_Mountains(int mountains, bool cast)
    {
        var game = Start();
        ObjectId[] stones = [Stone(game), Stone(game, P1), Put(game, Golem(), P1)];
        var (foe, charm) = (Foe(game), Charm(game, P1));
        Lands(game, "Mountain", mountains);
        Put(game, "Forest");
        Tire(game, [.. game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).Select(x => x.Id)]);
        Assert.Equal(cast, Instead(game, Held(game, "Pulverize")));
        Assert.Equal((cast ? "Graveyard,Graveyard,Graveyard" : "Battlefield,Battlefield,Battlefield", cast ? 0 : mountains, 1), (Zones(game, stones), On(game, "Mountain"), On(game, "Forest")));
        if (!cast) Play(game, "Pulverize", "{4}{R}{R}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", "Battlefield,Battlefield"), (Zones(game, stones), Zones(game, foe, charm)));
    }

    [Fact]
    public void Portal_Manipulator_turns_attackers_of_a_planeswalker_on_the_player()
    {
        var game = Start(new Do("P0|First|Second"));
        var walker = Walker(game);
        var (first, second, third) = (Foe(game, 1, 1, "First"), Foe(game, 2, 2, "Second"), Foe(game, 3, 3, "Third"));
        var home = Foe(game, 4, 4, "Home");
        Turn(game, P1);
        Of(game, P1).At = walker;
        Assert.Equal("First,Second,Third", Declare(game, first, second, third));
        var it = Play(game, "Portal Manipulator", "{2}{W}{U}");
        Assert.Equal(("3/2 Flash", "First,Second,Third"), (Is(game, it), Offer(game, "target")));
        Go(game, Step.DeclareBlockers);
        Strike(game);
        Assert.Equal((17, 2), (Life(game), Loyalty(game, walker)));
        Assert.False(Tapped(game, home));
    }

    [Theory]
    [InlineData(Step.BeginCombat, 0)]
    [InlineData(Step.DeclareAttackers, 1)]
    [InlineData(Step.DeclareBlockers, 0)]
    public void Portal_Manipulator_acts_only_as_it_enters_in_the_declare_attackers_step(Step step, int triggers)
    {
        var game = Start(new Do("P0|Foe"));
        var foe = Foe(game);
        Turn(game, P1);
        foreach (var x in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }.TakeWhile(x => x <= step)) Combat(game, x, [foe]);
        var it = Cast(game, "Portal Manipulator", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, triggers), (In(game, it), game.State.Stack.Count));
    }

    [Fact]
    public void Mana_Maze_forbids_a_color_of_the_last_spell()
    {
        var game = Start();
        bool Can(string cost, PlayerId who) => For(game, Held(game, Trick(cost, "Instant"), who), cost, by: who);
        var it = Play(game, "Mana Maze", "{1}{U}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.Equal((false, false, true, true), (Can("{U}", P0), Can("{U}{R}", P1), Can("{R}", P0), Can("{1}", P0)));
        Spell(game, "{R}{G}", by: P1);
        Assert.Equal((true, false, false, false), (Can("{U}", P0), Can("{R}", P0), Can("{G}", P1), Can("{W}{G}", P0)));
        Spell(game, "{1}");
        Assert.Equal((true, true, true), (Can("{R}", P0), Can("{G}", P1), Can("{1}", P0)));
        Spell(game, "{R}");
        Turn(game, P1);
        Assert.Equal((true, true), (Can("{R}", P0), Can("{R}", P1)));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Walker")]
    public void Dreadmalkin_grows_by_two_for_another_creature_or_planeswalker(string wants)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Dreadmalkin", "{B}");
        Assert.Equal("1/1 Menace", Is(game, it));
        Foe(game);
        Stone(game);
        Assert.False(Offered(game, it, "{2}{B}"));
        var meal = wants == "Mine" ? Mine(game) : Walker(game);
        Pay(game, it, "{2}{B}");
        Assert.Equal(("3/3", 2, Zone.Graveyard), (PT(game, it), Counters(game, it), In(game, meal)));
    }

    [Fact]
    public void Griptide_puts_a_creature_on_top_of_its_owners_library()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Taken(game, foe, P0);
        Play(game, "Griptide", "{3}{U}");
        Assert.Equal(("Foe", 41, 40), (TopOf(game, 1, P1), Library(game, P1), Library(game)));
    }

    [Fact]
    public void Stormcrag_Elemental_turns_up_with_a_counter()
    {
        var game = Start();
        Assert.Equal("5/5 Trample", Is(game, Play(game, "Stormcrag Elemental", "{5}{R}")).Replace(",Megamorph", "").Replace("Megamorph,", ""));
        var it = Way(game, "Stormcrag Elemental", "{3}", "face down");
        Assert.Equal(("2/2 Colorless Creature", false), (Looks(game, it), Has(game, it, "Trample")));
        Unmask(game, it, "{4}{R}{R}");
        Assert.Equal(("6/6 Red Creature Elemental", 1, true), (Looks(game, it), Counters(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Dawnhart_Rejuvenator_gains_three_and_taps_for_any_color()
    {
        var game = Start();
        var it = Play(game, "Dawnhart Rejuvenator", "{3}{G}");
        Assert.Equal((23, "2/4", "BGRUW"), (Life(game), PT(game, it), TapsFor(game, it)));
        Assert.Equal(("U", true), (Makes(game, it, Color.Blue), Tapped(game, it)));
    }

    [Fact]
    public void Cytoplast_Root_Kin_shares_its_counters_and_takes_others()
    {
        var game = Start(new Do("Grown", no: "graft"));
        var (grown, plain, foe) = (Mine(game, name: "Grown"), Mine(game, name: "Plain"), Foe(game));
        Count(game, grown, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Cytoplast Root-Kin", "{2}{G}{G}");
        Assert.Equal(("4,2,0,1", "4/4"), (Counted(game, "+1/+1", it, grown, plain, foe), PT(game, it)));
        Pay(game, it, "{2}");
        Assert.Equal(("5,1,0,1", "Cytoplast Root-Kin,Grown,Plain"), (Counted(game, "+1/+1", it, grown, plain, foe), Offer(game, "target")));
        Wants(game, "Plain");
        Pay(game, it, "{2}");
        Assert.Equal("5,1,0,1", Counted(game, "+1/+1", it, grown, plain, foe));
    }

    [Theory]
    [InlineData(true, true, 1, 3)]
    [InlineData(true, false, 1, 3)]
    [InlineData(false, true, 0, 4)]
    public void Cytoplast_Root_Kin_may_graft_onto_any_other_creature_that_enters(bool yes, bool mine, int given, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Cytoplast Root-Kin", "{2}{G}{G}");
        if (!mine) Turn(game, P1);
        var other = Cast(game, Creature("New"), mine ? P0 : P1);
        Assert.Equal((given, left), (Counters(game, other), Counters(game, it)));
    }

    [Fact]
    public void Nights_Whisper_draws_two_for_two_life()
    {
        var game = Start();
        Play(game, "Night's Whisper", "{1}{B}");
        Assert.Equal((2, "18:20", 0), (Hand(game), Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Lock_and_Load_draws_for_each_other_instant_and_sorcery(int spells, int drawn)
    {
        var game = Start();
        Spell(game, "{1}", by: P1);
        As(game, Creature("Ape", cost: "{1}"), "{1}");
        foreach (var type in new[] { "Instant", "Sorcery" }.Take(spells)) Spell(game, "{1}", type);
        Play(game, "Lock and Load", "{2}{U}");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Lock_and_Load_is_plotted_for_a_later_turn()
    {
        var game = Start();
        var it = Way(game, "Lock and Load", "{3}{U}", "plot", settle: false);
        Assert.Equal((Zone.Exile, 0), (In(game, it), game.State.Stack.Count));
        Assert.False(For(game, it, "", "plotted"));
        Turn(game, P1);
        Assert.False(For(game, it, "", "plotted"));
        Turn(game, P0);
        Spell(game, "{1}");
        As(game, it, "", "plotted");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    static CardDefinition Legend(string name = "Legend", string cost = "{1}") => Creature(name, cost: cost) with { Supertypes = ["Legendary"] };

    [Fact]
    public void Irradiate_shrinks_for_each_artifact_you_control()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 5, 5), Foe(game, 5, 5, "Other"));
        Stone(game);
        Put(game, Golem(), P0);
        Stone(game, P1);
        Charm(game);
        Play(game, "Irradiate", "{3}{B}");
        Assert.Equal("3/3; 5/5", Is(game, foe, other));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Zap_deals_one_and_draws(string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game);
        Play(game, "Zap", "{2}{R}");
        Assert.Equal((life, damage, 1), (Life(game, P1), Damage(game, foe), Hand(game)));
    }

    [Fact]
    public void Misty_Palms_Oasis_taps_for_two_colors_and_becomes_a_card()
    {
        var game = Start();
        var it = PlayLand(game, "Misty Palms Oasis");
        Assert.Equal((true, "BW"), (Tapped(game, it), TapsFor(game, it)));
        Pay(game, it, "{4}{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Smirking_Spelljacker_steals_a_spell_and_casts_it_when_attacking()
    {
        var game = Start(new Do(yes: false));
        Turn(game, P1);
        var prey = As(game, Creature("Prey", cost: "{4}"), "{4}", by: P1, settle: false);
        As(game, Trick(name: "Own", type: "Instant"), "{1}", settle: false);
        var it = Play(game, "Smirking Spelljacker", "{4}{U}");
        Assert.Equal((Zone.Exile, "3/3 Flash,Flying", "Prey"), (In(game, prey), Is(game, it), Offer(game, "target")));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(Zone.Exile, In(game, prey));
        Turn(game, P1);
        Turn(game, P0);
        Wants(game, "");
        game.Untap(it);
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, P0), (In(game, prey), game.State.Object(prey).Controller));
        Dies(game, prey);
        Turn(game, P1);
        Turn(game, P0);
        game.Untap(it);
        Combat(game, Step.BeginCombat, [it]);
        var asked = Of(game).Asked.OfType<YesNo>().Count();
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((asked, Zone.Graveyard), (Of(game).Asked.OfType<YesNo>().Count(), In(game, prey)));
    }

    [Fact]
    public void Voltaic_Key_untaps_an_artifact()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Voltaic Key", "{1}");
        var (stone, mine) = (Stone(game, P1), Mine(game));
        Tire(game, stone, mine);
        Pay(game, it, "{1}{T}");
        Assert.Equal((false, true, "Stone,Voltaic Key"), (Tapped(game, stone), Tapped(game, mine), Offer(game, "target")));
    }

    [Fact]
    public void Spatial_Binding_keeps_a_permanent_from_phasing_out_until_your_next_upkeep()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Spatial Binding", "{U}{B}");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        bool Out(ObjectId id)
        {
            Wants(game, game.State.Object(id).Card.Name);
            Cast(game, "Reality Ripple");
            return game.State.Object(id).PhasedOut;
        }
        Pay(game, it);
        Assert.Equal((19, false, true), (Life(game), Out(mine), Out(other)));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.False(Out(mine));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.True(Out(mine));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Aloy_discovers_the_greatest_power_of_the_attacking_artifact_creatures(bool cast, Zone zone)
    {
        var game = Start(new Do(yes: cast));
        var it = Play(game, "Aloy, Savior of Meridian", "{3}{G}{U}");
        Assert.Equal("3/5 Reach,Vigilance", Is(game, it));
        var (small, large, beast) = (Put(game, Golem("Small", 1), P0), Put(game, Golem("Large", 3), P0), Mine(game, 7, 7));
        Put(game, Golem("Lazy", 6), P0);
        var deck = Deck(game, "Forest Big:4 Found:3 Under:1");
        Declare(game, it, small, large, beast);
        Assert.Equal((zone, "Big,Forest", "Under"), (In(game, deck[2]), BottomOf(game, 2), TopOf(game, 1)));
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, it, beast);
        Assert.Equal("Under", TopOf(game, 1));
    }

    [Fact]
    public void Fleetfoot_Dancer_attacks_at_once_and_tramples_for_life()
    {
        var game = Start();
        var foe = Foe(game, 1, 1);
        var it = As(game, "Fleetfoot Dancer", "{1}{R}{G}{W}");
        Assert.Equal("4/4 Haste,Lifelink,Trample", Is(game, it));
        Assert.Equal("Fleetfoot Dancer", Declare(game, it));
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal("24:17", Lives(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Mind_Spring_draws_X(int x)
    {
        var game = Start();
        var held = Held(game, "Mind Spring");
        Assert.False(For(game, held, "{U}{3}"));
        As(game, held, $"{{U}}{{U}}{{{x}}}");
        Assert.Equal(x, Hand(game));
    }

    [Fact]
    public void Ali_from_Cairo_keeps_you_at_one_against_damage_alone()
    {
        var game = Start();
        var it = Play(game, "Ali from Cairo", "{2}{R}{R}");
        var foe = Foe(game);
        Assert.Equal("0/1", PT(game, it));
        Gain(game, -15);
        Hit(game, foe, P0, 3);
        Assert.Equal(2, Life(game));
        Hit(game, foe, P0, 9);
        Assert.Equal((1, 9), (Life(game), game.Log.OfType<DamageDealt>().Last().Amount));
        Hit(game, foe, P0, 9, false);
        Assert.Equal(1, Life(game));
        game.ChangeLife(P0, -1, "test");
        Assert.Equal(0, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ali_from_Cairo_shields_neither_the_opponent_nor_after_his_death(bool dead)
    {
        var game = Start();
        var it = Enter(game, "Ali from Cairo");
        var (who, source) = dead ? (P0, Foe(game)) : (P1, Mine(game));
        if (dead) Dies(game, it);
        game.DealDamage(source, TargetRef.Of(who), 25, true);
        Assert.Equal(-5, Life(game, who));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, "Big,Forest")]
    [InlineData(false, Zone.Library, "Big,Forest,Less")]
    public void Kathari_Remnant_cascades_and_regenerates(bool yes, Zone zone, string below)
    {
        var game = Start(new Do(yes: yes));
        var deck = Deck(game, "Forest Big:4 Less:3 Under:1");
        var it = Play(game, "Kathari Remnant", "{2}{U}{B}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(Zone.Stack, In(game, it));
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((zone, below, "Under", "0/1 Cascade,Flying"), (In(game, deck[2]), BottomOf(game, yes ? 2 : 3), TopOf(game, 1), Is(game, it)));
        Pay(game, it, "{B}");
        Smash(game, it);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Smash(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Attended_Healer_makes_a_Cat_at_the_first_gain_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Attended Healer", "{3}{W}");
        Gain(game, 2, P1);
        Assert.Equal(("2/3", ""), (PT(game, it), Made(game)));
        Gain(game, 2);
        Assert.Equal("1/1 White Creature Cat", Made(game));
        Gain(game, 2);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Gain(game, 1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Attended_Healer_comes_too_late_for_the_second_gain_and_lends_another_Cleric_lifelink()
    {
        var game = Start(new Do("Attended Healer|Foe"));
        Gain(game, 1);
        var it = Play(game, "Attended Healer", "{3}{W}");
        Gain(game, 1);
        Assert.Empty(Tokens(game));
        Assert.False(Offered(game, it, "{2}{W}"));
        Mine(game);
        var foe = Foe(game, type: "Cleric");
        Pay(game, it, "{2}{W}");
        Assert.Equal((true, false, "Foe"), (Has(game, foe, "Lifelink"), Has(game, it, "Lifelink"), Offer(game, "target")));
        Turn(game, P1);
        Assert.False(Has(game, foe, "Lifelink"));
    }

    [Theory]
    [InlineData(true, false, 0, Zone.Battlefield)]
    [InlineData(false, true, 2, Zone.Graveyard)]
    public void Gustcloak_Harrier_may_slip_out_of_a_block(bool yes, bool tapped, int damage, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Gustcloak Harrier", "{1}{W}{W}");
        var foe = Foe(game, 3, 3, keywords: "Flying");
        Assert.Equal("2/2 Flying", Is(game, it));
        Declare(game, it);
        Blocks(game, (foe, it));
        Assert.Equal((tapped, tapped), (Tapped(game, it), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal((damage, zone, 20), (Damage(game, foe), In(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 18, false)]
    [InlineData(false, 20, true)]
    public void Overgrown_Tomb_enters_tapped_or_costs_two_life(bool yes, int life, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var it = PlayLand(game, "Overgrown Tomb");
        Assert.Equal((life, tapped, "BG", "Colorless Land Forest Swamp"), (Life(game), Tapped(game, it), TapsFor(game, it), Looks(game, it)));
    }

    [Fact]
    public void Gleam_of_Resistance_rouses_your_creatures_or_finds_a_basic_land()
    {
        var game = Start(new Do("Overgrown Tomb|Island"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Tire(game, mine, other, foe);
        Play(game, "Gleam of Resistance", "{4}{W}");
        Assert.Equal(("3/4; 3/4; 2/2", false, false, true), (Is(game, mine, other, foe), Tapped(game, mine), Tapped(game, other), Tapped(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Deck(game, "Forest");
        Top(game, "Overgrown Tomb");
        Top(game, "Island");
        var held = Held(game, "Gleam of Resistance");
        Pay(game, held, "{1}{W}");
        Assert.Equal((Zone.Graveyard, "Island"), (In(game, held), HandOf(game)));
    }

    [Theory]
    [InlineData("Foe", true, "Graveyard,Battlefield")]
    [InlineData("Walker", true, "Battlefield,Graveyard")]
    [InlineData("Foe", false, "Battlefield,Battlefield")]
    public void Lichs_Relic_destroys_for_two_more_mana(string at, bool yes, string zones)
    {
        var game = Start(new Do(at, yes: yes));
        var (mine, foe, walker) = (Mine(game), Foe(game), Walker(game, owner: P1));
        Stone(game, P1);
        var it = As(game, "Lich's Relic", "{B}{2}", left: 2);
        Assert.Equal((zones, yes ? 0 : 2), (Zones(game, foe, walker), game.P0().Pool.Total));
        if (yes) Assert.Equal("Foe,Walker", Offer(game, "target"));
        Wants(game, "Mine");
        Pay(game, it, "{2}");
        Assert.Equal("4/3", PT(game, mine));
    }

    static ObjectId As(Game game, string card, string mana, int left)
    {
        var id = Held(game, card);
        return As(game, id, mana, left: left);
    }

    [Fact]
    public void Putrid_Goblin_persists_once_under_its_owner()
    {
        var game = Start();
        var it = Play(game, "Putrid Goblin", "{1}{B}");
        Assert.Equal("2/2", PT(game, it));
        Taken(game, it, P1);
        Dies(game, it);
        Assert.Equal(("1/1", 1, P0), (PT(game, it), Counters(game, it, "-1/-1"), game.State.Object(it).Controller));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Wizard", "Bear", 1)]
    [InlineData("Bear", "Wizard", 0)]
    public void Stream_of_Unconsciousness_weakens_and_draws_with_a_Wizard(string mine, string theirs, int drawn)
    {
        var game = Start(new Do("Foe"));
        Mine(game, type: mine);
        var foe = Foe(game, 5, 5, type: theirs);
        Play(game, "Stream of Unconsciousness", "{U}");
        Assert.Equal(("1/5", drawn), (PT(game, foe), Hand(game)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Atlantean_Cavalry_grows_with_the_second_card_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Atlantean Cavalry", "{2}{U}");
        Assert.Equal("3/2 Vigilance", Is(game, it));
        var sizes = new List<string>();
        foreach (var cards in new[] { 1, 1, 1 })
        {
            Draws(game, cards);
            Draws(game, 1, P1);
            sizes.Add(PT(game, it));
        }
        Turn(game, P1);
        Draws(game, 2);
        Assert.Equal("3/2 4/3 4/3 5/4", string.Join(" ", [.. sizes, PT(game, it)]));
    }

    [Fact]
    public void Selvala_hires_a_Mercenary_for_each_creature_spell_and_makes_mana_by_powers()
    {
        var game = Start(new Do("Ape"));
        var it = Play(game, "Selvala, Eager Trailblazer", "{2}{G}{W}");
        Assert.Equal(("4/5 Vigilance", ""), (Is(game, it), Made(game)));
        Spell(game, "{1}");
        Assert.Equal("", Made(game));
        var ape = As(game, Creature("Ape", 2, 2, cost: "{1}"), "{1}");
        Assert.Equal("1/1 Red Creature Mercenary", Made(game));
        Mine(game, 2, 5);
        Foe(game, 7, 7);
        Wants(game, "Ape", says: "Red");
        Assert.Equal(("RRR", true), (Makes(game, it, Color.Red), Tapped(game, it)));
        var token = Tokens(game)[0].Id;
        OnlyAsASorcery(game, token, "");
        Pay(game, token, "{T}");
        Assert.Equal("3/2", PT(game, ape));
        game.Untap(it);
        Wants(game, "Ape", says: "Green");
        Assert.Equal("GGGG", Makes(game, it, Color.Green));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, ape));
    }

    [Fact]
    public void Chasm_Skulker_grows_with_each_card_and_leaves_Squids()
    {
        var game = Start();
        var it = Play(game, "Chasm Skulker", "{2}{U}");
        Draws(game, 3);
        Draws(game, 2, P1);
        Assert.Equal("4/4", PT(game, it));
        var (foe, squids) = (Foe(game), new Func<ObjectId[]>(() => [.. Tokens(game).Select(x => x.Id)]));
        Count(game, it, "-1/-1", 4);
        Assert.Equal((Zone.Graveyard, "1/1 Blue Creature Squid, 1/1 Blue Creature Squid, 1/1 Blue Creature Squid"), (In(game, it), Made(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, "Island", P1);
        Declare(game, squids());
        Assert.Equal("", Blocks(game, (foe, squids()[0])));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Jeskai_Monument_finds_a_land_and_becomes_two_Birds()
    {
        var game = Start(new Do("Forest|Steam Vents|Mountain"));
        Deck(game, "Island Mountain Plains Swamp");
        Top(game, "Steam Vents");
        var it = Play(game, "Jeskai Monument", "{2}");
        Assert.Equal(("Mountain", "Island,Mountain,Plains"), (HandOf(game), Offer(game)));
        OnlyAsASorcery(game, it, "{1}{U}{R}{W}");
        Pay(game, it, "{1}{U}{R}{W}{T}");
        Assert.Equal((Zone.Graveyard, "1/1 White Creature Bird, 1/1 White Creature Bird"), (In(game, it), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Phalanx_Vanguard_strengthens_for_each_artifact_of_yours()
    {
        var game = Start();
        var it = Play(game, "Phalanx Vanguard", "{1}{W}");
        Assert.Equal("2/2 Vigilance", Is(game, it));
        Come(game, Gear, P1);
        Come(game, Creature("Ape"));
        Assert.Equal("2/2", PT(game, it));
        As(game, Gear, "{1}");
        Come(game, Golem());
        Assert.Equal("4/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(6, "2/3", "Dirty Wererat")]
    [InlineData(7, "4/5", "")]
    public void Dirty_Wererat_grows_at_threshold_and_cannot_block(int cards, string size, string blocks)
    {
        var game = Start();
        var it = Play(game, "Dirty Wererat", "{3}{B}");
        for (var i = 0; i < cards; i++) Grave(game, Gear);
        for (var i = 0; i < 7; i++) Grave(game, Gear, P1);
        Settle(game);
        Assert.Equal(size, PT(game, it));
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(blocks, Blocks(game, (it, foe)));
    }

    [Fact]
    public void Dirty_Wererat_regenerates_for_a_discarded_card()
    {
        var game = Start();
        var it = Play(game, "Dirty Wererat", "{3}{B}");
        Assert.False(Offered(game, it, "{B}"));
        var junk = Held(game, Gear);
        Pay(game, it, "{B}");
        Smash(game, it);
        Assert.Equal(("Graveyard,Battlefield", true), (Zones(game, junk, it), Tapped(game, it)));
        Smash(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Mine", "Graveyard,Battlefield", 1)]
    [InlineData("Phyrexian Broodlings", "Battlefield,Graveyard", 0)]
    public void Phyrexian_Broodlings_feed_on_a_creature(string meal, string zones, int counters)
    {
        var game = Start(new Do(meal));
        var it = Play(game, "Phyrexian Broodlings", "{1}{B}{B}");
        Assert.Equal("2/2", PT(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{1}");
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, mine, it), In(game, foe)));
        if (counters > 0) Assert.Equal((1, "3/3"), (Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void The_Irencrag_becomes_Everflame_for_a_legendary_creature()
    {
        var game = Start(new Do("Legend"));
        var it = Play(game, "The Irencrag", "{2}");
        Assert.Equal("C", TapsFor(game, it));
        var legend = As(game, Legend(), "{1}");
        Assert.Equal(("Everflame, Heroes' Legacy", "Colorless Artifact Equipment", ""), (game.State.Object(it).Card.Name, Looks(game, it), TapsFor(game, it)));
        Assert.Contains("Legendary", Now(game, it).Supertypes);
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Assert.Equal("5/5", PT(game, legend));
        Turn(game, P1);
        Assert.Equal(("5/5", "Colorless Artifact Equipment"), (PT(game, legend), Looks(game, it)));
    }

    [Theory]
    [InlineData("legend", false)]
    [InlineData("other", true)]
    [InlineData("theirs", true)]
    public void The_Irencrag_stays_as_it_is(string comes, bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "The Irencrag");
        Come(game, comes == "other" ? Creature("Ape") : Legend(), comes == "theirs" ? P1 : P0);
        Assert.Equal(("The Irencrag", "C"), (game.State.Object(it).Card.Name, TapsFor(game, it)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Leadership_Vacuum_draws_though_there_is_no_commander(string at)
    {
        var game = Start(new Do(at));
        var (mine, foe) = (Put(game, Legend(), P0), Put(game, Legend(), P1));
        Play(game, "Leadership Vacuum", "{2}{U}");
        Assert.Equal(("P0,P1", 1, "Battlefield,Battlefield"), (Offer(game, "target"), Hand(game), Zones(game, mine, foe)));
    }

    [Theory]
    [InlineData("{U} {R}", true)]
    [InlineData("{U} {B} {R}", false)]
    public void Demons_Herald_brings_the_Prince_of_Thralls(string others, bool itself)
    {
        var game = Start(new Do("C{U}|C{B}|C{R}|Prince of Thralls"));
        Top(game, "Prince of Thralls");
        Deck(game, "Forest Forest");
        var it = Play(game, "Demon's Herald", "{B}");
        Assert.Equal("1/1", PT(game, it));
        ObjectId[] meal = [.. others.Split(' ').Select(x => Mine(game, name: "C" + x, cost: x))];
        var green = Mine(game);
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((itself ? Zone.Graveyard : Zone.Battlefield, 1, Zone.Battlefield), (In(game, it), On(game, "Prince of Thralls"), In(game, green)));
        Assert.All(meal, x => Assert.Equal(Zone.Graveyard, In(game, x)));
    }

    [Fact]
    public void Demons_Herald_needs_three_creatures()
    {
        var game = Start();
        var it = Enter(game, "Demon's Herald");
        Mine(game, name: "Gold", cost: "{U}{R}");
        Assert.False(Offered(game, it, "{2}{B}"));
        Mine(game, name: "Imp", cost: "{B}");
        Put(game, Creature("Merfolk", cost: "{U}"), P1);
        Assert.False(Offered(game, it, "{2}{B}"));
        Mine(game, name: "Goblin", cost: "{R}");
        Assert.True(Offered(game, it, "{2}{B}"));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, "Forest,Rune")]
    [InlineData(false, Zone.Library, "Ape,Forest,Rune")]
    public void Genesis_Storm_reveals_to_the_first_nonland_permanent_card(bool yes, Zone zone, string below)
    {
        var game = Start(new Do(yes: yes));
        var deck = Deck(game, "Forest Rune:1:Instant Ape:3 Under:1");
        Play(game, "Genesis Storm", "{4}{G}{G}");
        Assert.Equal((zone, below, "Under"), (In(game, deck[2]), BottomOf(game, yes ? 2 : 3), TopOf(game, 1)));
    }

    [Fact]
    public void Concordia_Pegasus_flies()
    {
        var game = Start();
        var it = Play(game, "Concordia Pegasus", "{1}{W}");
        Assert.Equal("1/3 Flying", Is(game, it));
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Myojin_of_Cleansing_Fire_spends_its_divinity_to_destroy_the_others()
    {
        var game = Start();
        var it = Play(game, "Myojin of Cleansing Fire", "{5}{W}{W}{W}");
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        Assert.Equal(("4/6 Indestructible", 1), (Is(game, it), Counters(game, it, "divinity")));
        Smash(game, it);
        Pay(game, it);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield", "4/6"), (Zones(game, it, mine, foe, stone), Is(game, it)));
        Assert.False(Offered(game, it));
        Smash(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var back = Enter(game, "Myojin of Cleansing Fire");
        Assert.Equal((0, false, false), (Counters(game, back, "divinity"), Has(game, back, "Indestructible"), Offered(game, back)));
    }

    [Fact]
    public void Crimson_Caravaneer_strikes_twice_for_two_Junk()
    {
        var game = Start();
        var it = Play(game, "Crimson Caravaneer", "{2}{R}");
        Assert.Equal("1/2 DoubleStrike,Trample", Is(game, it));
        Fight(game, [it]);
        Assert.Equal((18, "Colorless Artifact Junk, Colorless Artifact Junk"), (Life(game, P1), Made(game)));
        var junk = Tokens(game)[0].Id;
        var ape = Deck(game, "Ape:1")[0];
        OnlyAsASorcery(game, junk, "");
        Pay(game, junk, "{T}");
        Assert.Equal((1, Zone.Exile, true), (Tokens(game).Count, In(game, ape), For(game, ape, "{1}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, ape, "{1}"));
    }

    [Fact]
    public void The_Bears_of_Littjara_tell_their_three_chapters()
    {
        var game = Start(new Do("Shift|Shapeshifter|Brute"));
        var (shift, bear) = (Mine(game, 1, 1, "Shift", "Shapeshifter"), Mine(game, 3, 3));
        var theirs = Foe(game, 1, 1, "Shift", "Shapeshifter");
        var brute = Foe(game, 9, 12, "Brute");
        var it = Play(game, "The Bears of Littjara", "{1}{G}{U}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 Changeling", true, 1), (Is(game, token), Now(game, token).Colors.SequenceEqual([Color.Blue]), Counters(game, it, "lore")));
        Count(game, token, "+1/+1", 1);
        Turn(game, P1);
        Turn(game, P0, Step.Main1);
        Assert.Equal("4/4; 5/5 Changeling; 3/3; 1/1", Is(game, shift, token, bear, theirs));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, shift));
        Wants(game, "Brute");
        Turn(game, P0, Step.Main1);
        Assert.Equal((9, Zone.Graveyard), (Damage(game, brute), In(game, it)));
    }

    [Fact]
    public void Skyblades_Boon_lifts_a_creature_and_returns_from_play_or_graveyard()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Skyblade's Boon", "{1}{W}");
        Assert.Equal("3/3 Flying", Is(game, mine));
        Pay(game, it, "{2}{W}", "return Skyblade's Boon to its owner's hand");
        Assert.Equal((Zone.Hand, "2/2", false), (In(game, it), Is(game, mine), Offered(game, it, "{2}{W}")));
        As(game, it, "{1}{W}");
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pay(game, it, "{2}{W}", "return Skyblade's Boon to its owner's hand");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Ape:1", 1)]
    [InlineData("Plains", 0)]
    public void Kang_connives_and_drains_with_the_second_card(string card, int counters)
    {
        var game = Start();
        var it = Play(game, "Kang, Temporal Tyrant", "{2}{U}{B}");
        Assert.Equal("3/4", PT(game, it));
        Deck(game, card);
        Declare(game, it);
        Assert.Equal((0, 1, counters, "20:20"), (Hand(game), Buried(game), Counters(game, it), Lives(game)));
        Draws(game, 1);
        Assert.Equal("21:19", Lives(game));
        Draws(game, 1);
        Draws(game, 2, P1);
        Assert.Equal("21:19", Lives(game));
        Turn(game, P1);
        Draws(game, 2);
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, "4/5")]
    [InlineData(false, Zone.Graveyard, "")]
    public void Open_the_Vaults_returns_artifacts_and_enchantments_to_their_owners(bool creature, Zone aura, string size)
    {
        var game = Start(new Do("Mine"));
        ObjectId[] back = [Grave(game, Golem()), Grave(game, Gear, P1), Grave(game, Thing("Charm", "{W}", "Enchantment")), Grave(game, "Sunken City", P1)];
        ObjectId[] stay = [Grave(game, Creature("Ape")), Grave(game, Trick(), P1)];
        var strength = Grave(game, "Holy Strength");
        var mine = creature ? Mine(game, 3, 3) : default;
        Play(game, "Open the Vaults", "{4}{W}{W}");
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield", "Graveyard,Graveyard", aura), (Zones(game, back), Zones(game, stay), In(game, strength)));
        Assert.Equal("0,1,0,1", string.Join(",", back.Select(x => game.State.Object(x).Controller.Value)));
        if (creature) Assert.Equal(size, PT(game, mine));
    }

    [Fact]
    public void Tyrranax_Atrocity_poisons_at_once()
    {
        var game = Start();
        var it = As(game, "Tyrranax Atrocity", "{3}{G}{G}");
        Assert.Equal("Tyrranax Atrocity", Declare(game, it));
        Strike(game);
        Assert.Equal(("4/4", 16, 3), (PT(game, it), Life(game, P1), game.P1().Poison));
        Hit(game, it, P1, 1, false);
        Assert.Equal(3, game.P1().Poison);
    }

    [Fact]
    public void Chilling_Apparition_regenerates_and_makes_the_struck_player_discard()
    {
        var game = Start(null, new Do("Worst"));
        var it = Play(game, "Chilling Apparition", "{2}{B}");
        Held(game, Creature("Best"), P1);
        var worst = Held(game, Creature("Worst"), P1);
        Held(game, Gear);
        Fight(game, [it]);
        Assert.Equal((Zone.Graveyard, "Best", 1, 19), (In(game, worst), HandOf(game, P1), Hand(game), Life(game, P1)));
        Pay(game, it, "{B}");
        Smash(game, it);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Smash(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Dross Ripper", "{4}", "{2}{B}", "3/3", "4/4", "5/5")]
    [InlineData("Igneous Cur", "{1}{R}", "{1}{R}", "1/2", "3/2", "5/2")]
    public void Pumped_twice_until_end_of_turn(string card, string cost, string mana, string size, string once, string twice)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.Equal(size, PT(game, it));
        Pay(game, it, mana);
        Assert.Equal(once, PT(game, it));
        Pay(game, it, mana);
        Assert.Equal(twice, PT(game, it));
        Turn(game, P1);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Terrus_Wurm_is_scavenged_for_five_counters()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Terrus Wurm", "{6}{B}");
        Assert.Equal(("5/5", false), (PT(game, it), Offered(game, it, "{6}{B}")));
        var mine = Mine(game);
        Dies(game, it);
        OnlyAsASorcery(game, it, "{6}{B}");
        Pay(game, it, "{6}{B}");
        Assert.Equal((Zone.Exile, 5, "7/7"), (In(game, it), Counters(game, mine), PT(game, mine)));
    }

    [Fact]
    public void The_Day_of_the_Doctor_finds_a_legendary_card_to_play_while_it_remains()
    {
        var game = Start();
        Top(game, Legend("Second"));
        var first = Top(game, Legend("First"));
        Deck(game, "Forest Ape:1");
        var it = Play(game, "The Day of the Doctor", "{3}{R}{W}");
        Assert.Equal(("First", "Ape,Forest", "Second", true), (ExileOf(game), BottomOf(game, 2), TopOf(game, 1), For(game, first, "{1}")));
        Assert.False(For(game, first, ""));
        Turn(game, P1);
        Turn(game, P0, Step.Main1);
        Assert.Equal(("First,Second", true), (ExileOf(game), For(game, first, "{1}")));
        As(game, first, "{1}");
        Assert.Equal(Zone.Battlefield, In(game, first));
        Dies(game, it);
        Assert.False(For(game, game.P0().Exile.Single(), "{1}"));
    }

    [Theory]
    [InlineData(true, "Battlefield,Battlefield,Battlefield,Exile,Exile,Exile", 7)]
    [InlineData(false, "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Battlefield", 20)]
    public void The_Day_of_the_Doctor_exiles_all_but_three_Doctors(bool yes, string zones, int life)
    {
        var game = Start(new Do("D1|D2|D3|D4"));
        var it = Enter(game, "The Day of the Doctor");
        Count(game, it, "lore", 2);
        ObjectId[] all = [Mine(game, name: "D1", type: "Doctor"), Foe(game, name: "D2", type: "Doctor"), Mine(game, name: "D3", type: "Doctor"), Mine(game, name: "D4", type: "Doctor"), Mine(game), Foe(game)];
        Turn(game, P1);
        Wants(game, "D1|D2|D3|D4", yes: yes);
        Turn(game, P0, Step.Main1);
        Assert.Equal((zones, life, Zone.Graveyard), (Zones(game, all), Life(game), In(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Breathkeeper_Seraph_brings_back_either_of_the_pair(bool yes, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Breathkeeper Seraph", "{4}{W}{W}");
        Assert.Equal((mine, "4/4 Flying,Soulbond"), (game.State.Object(it).PairedWith, Is(game, it)));
        game.MoveToZone(mine, Zone.Graveyard);
        game.MoveToZone(it, Zone.Graveyard);
        game.MoveToZone(other, Zone.Graveyard);
        Settle(game);
        Wants(game, "", yes: yes);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, mine, it, other));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal($"{zone},{zone},Graveyard", Zones(game, mine, it, other));
    }

    [Fact]
    public void Breathkeeper_Seraph_alone_does_not_come_back()
    {
        var game = Start();
        var it = Enter(game, "Breathkeeper Seraph");
        Assert.Null(game.State.Object(it).PairedWith);
        Dies(game, it);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Crush_of_Wurms_makes_three_Wurms_and_again_from_the_graveyard()
    {
        var game = Start();
        var it = Play(game, "Crush of Wurms", "{6}{G}{G}{G}");
        Assert.Equal((Zone.Graveyard, "6/6 Green Creature Wurm, 6/6 Green Creature Wurm, 6/6 Green Creature Wurm"), (In(game, it), Made(game)));
        foreach (var less in TooLittle("{9}{G}{G}{G}")) Assert.False(For(game, it, less, "with flashback"));
        As(game, it, "{9}{G}{G}{G}", "with flashback");
        Assert.Equal((Zone.Exile, 6), (In(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Fetid Pools", "Zhou Yu, Chief Commander", 12)]
    [InlineData("Forest", "", 20)]
    public void Zhou_Yu_attacks_only_over_Islands(string land, string attacks, int life)
    {
        var game = Start();
        var it = Play(game, "Zhou Yu, Chief Commander", "{5}{U}{U}");
        Put(game, "Island");
        Put(game, land, P1);
        Assert.Equal((attacks, "8/8"), (Declare(game, it), PT(game, it)));
        Strike(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Lightning_staggers_a_player_until_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Lightning, Army of One", "{1}{R}{W}");
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 1, 9));
        Assert.Equal("3/2 FirstStrike,Lifelink,Trample", Is(game, it));
        Hit(game, mine, P1, 1);
        Fight(game, [it]);
        Assert.Equal("23:16", Lives(game));
        Hit(game, mine, P1, 1, false);
        Hit(game, foe, P1, 1);
        Hit(game, mine, foe, 2);
        Hit(game, foe, mine, 2);
        Hit(game, foe, P0, 2);
        Assert.Equal(("21:12", 4, 2), (Lives(game), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Hit(game, mine, P1, 1);
        Assert.Equal(10, Life(game, P1));
        Turn(game, P0);
        Hit(game, mine, P1, 1);
        Assert.Equal(9, Life(game, P1));
    }

    [Fact]
    public void Snapping_Gnarlid_grows_with_each_land_of_yours()
    {
        var game = Start();
        var it = Play(game, "Snapping Gnarlid", "{1}{G}");
        Enter(game, "Forest", P1);
        Assert.Equal("2/2", PT(game, it));
        PlayLand(game, "Forest");
        Enter(game, "Forest");
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("Ape", Zone.Graveyard)]
    [InlineData("", Zone.Library)]
    public void Surveillance_Room_surveils_and_filters_mana(string wants, Zone zone)
    {
        var game = Start(new Do(wants, few: true));
        var ape = Deck(game, "Ape:1")[0];
        if (wants == "") Wants(game, "None", yes: false, few: true);
        var it = PlayLand(game, "Surveillance Room");
        Assert.Equal((zone, "1", false), (In(game, ape), Scried(game, surveil: true), Tapped(game, it)));
        Assert.Equal("C", Makes(game, it));
        game.Untap(it);
        foreach (var color in Colors.All)
        {
            game.Untap(it);
            Wants(game, "", says: color.ToString());
            Assert.Equal(ManaCost.Symbol(color).ToString(), Makes(game, it, color, "{1}"));
        }
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void Involuntary_Employment_borrows_a_creature_and_makes_a_Treasure()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        Tire(game, foe);
        Play(game, "Involuntary Employment", "{3}{R}");
        Assert.Equal((P0, false, "3/3 Haste", "Colorless Artifact Treasure"), (game.State.Object(foe).Controller, Tapped(game, foe), Is(game, foe), Made(game)));
        Assert.Equal("Foe", Declare(game, foe));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
        Wants(game, "", says: "Black");
        Assert.Equal(("B", 0), (Makes(game, Tokens(game)[0].Id, Color.Black), Tokens(game).Count));
        Turn(game, P1);
        Settle(game);
        Assert.Equal((P1, "3/3"), (game.State.Object(foe).Controller, Is(game, foe)));
    }

    [Fact]
    public void Shadow_Puppeteers_turn_flying_attackers_into_Dragons()
    {
        var game = Start();
        var it = Play(game, "Shadow Puppeteers", "{6}{U}");
        Assert.Equal(("4/4", true, "1/1 Black Creature Faerie Rogue, 1/1 Black Creature Faerie Rogue"), (PT(game, it), Has(game, it, "Flying"), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        var bear = Mine(game);
        var (one, two) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Count(game, one, "+1/+1", 1);
        Declare(game, one, bear);
        Assert.Equal(("5/5", true, "2/2 Green Creature Bear", "1/1 Black Creature Faerie Rogue"), (PT(game, one), Has(game, one, "Flying"), Looks(game, bear), Looks(game, two)));
        Assert.Equal("5/5 Black Red Creature Dragon Faerie Rogue", Looks(game, one));
        Turn(game, P1);
        Assert.Equal("2/2 Black Creature Faerie Rogue", Looks(game, one));
        Turn(game, P0);
        Wants(game, "", yes: false);
        Declare(game, two);
        Assert.Equal("1/1 Black Creature Faerie Rogue", Looks(game, two));
    }

    [Theory]
    [InlineData("{1}", Zone.Battlefield)]
    [InlineData("{2}", Zone.Graveyard)]
    public void Shadow_Puppeteers_are_warded_for_two(string more, Zone zone)
    {
        var game = Start(null, new Do("Shadow Puppeteers"));
        var it = Enter(game, "Shadow Puppeteers");
        var murder = Held(game, "Murder", P1);
        As(game, murder, "{1}{B}{B}" + more, by: P1, left: int.Parse(more.Trim('{', '}')));
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void War_Chariot_lends_trample()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "War Chariot", "{3}");
        var mine = Mine(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal("2/2 Trample", Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("Swamp", true, Zone.Battlefield)]
    [InlineData("Swamp", false, Zone.Graveyard)]
    [InlineData("Forest", true, Zone.Graveyard)]
    public void Whipstitched_Zombie_asks_for_black_mana_in_your_upkeep(string land, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Whipstitched Zombie", "{1}{B}");
        var swamp = Put(game, land);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, zone == Zone.Battlefield), (In(game, it), Tapped(game, swamp)));
    }

    [Theory]
    [InlineData(1, "7")]
    [InlineData(2, "9")]
    public void Enhanced_Surveillance_looks_at_two_more(int copies, string looked)
    {
        var game = Start(new Do("None", few: true));
        Play(game, "Enhanced Surveillance", "{1}{U}");
        if (copies > 1) Put(game, "Enhanced Surveillance");
        Cast(game, "Contingency Plan");
        Assert.Equal(looked, Scried(game, surveil: true));
        Put(game, "Enhanced Surveillance", P1);
        Cast(game, "Contingency Plan");
        Assert.Equal($"{looked},{looked}", Scried(game, surveil: true));
    }

    [Fact]
    public void Enhanced_Surveillance_is_exiled_to_shuffle_the_graveyard_away()
    {
        var game = Start();
        var it = Play(game, "Enhanced Surveillance", "{1}{U}");
        ObjectId[] mine = [Grave(game, Gear), Grave(game, Creature("Ape"))];
        var theirs = Grave(game, Gear, P1);
        Pay(game, it);
        Assert.Equal((Zone.Exile, "Library,Library", Zone.Graveyard, 42), (In(game, it), Zones(game, mine), In(game, theirs), Library(game)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.Order.Count == 42);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(Color.White, true)]
    [InlineData(Color.Blue, true)]
    public void Thalakos_Lowlands_sleep_a_turn_after_colored_mana(Color? color, bool sleeps)
    {
        var game = Start();
        var it = PlayLand(game, "Thalakos Lowlands");
        Assert.Equal("CUW", TapsFor(game, it));
        game.Untap(it);
        Assert.Equal(color is { } c ? ManaCost.Symbol(c).ToString() : "C", Makes(game, it, color));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal(sleeps, Tapped(game, it));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData(2, true, Zone.Battlefield)]
    [InlineData(2, false, Zone.Graveyard)]
    [InlineData(1, true, Zone.Graveyard)]
    public void Sunken_City_raises_blue_creatures_for_two_blue_mana_a_turn(int islands, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var (blue, foe, green) = (Mine(game, cost: "{U}"), Foe(game, cost: "{U}{B}"), Mine(game));
        var it = Play(game, "Sunken City", "{U}{U}");
        Assert.Equal("3/3; 3/3; 2/2", Is(game, blue, foe, green));
        Lands(game, "Island", islands);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, zone == Zone.Battlefield ? "3/3" : "2/2"), (In(game, it), PT(game, blue)));
    }

    [Fact]
    public void Junkblade_Bruiser_grows_once_as_you_expend_four()
    {
        var game = Start();
        var it = Play(game, "Junkblade Bruiser", "{3}{R}{G}");
        Assert.Equal("4/5 Trample", Is(game, it));
        Spell(game, "{4}");
        Assert.Equal("4/5", PT(game, it));
        Turn(game, P1);
        Spell(game, "{4}", by: P1);
        Spell(game, "{3}");
        Assert.Equal("4/5", PT(game, it));
        Spell(game, "{2}");
        Assert.Equal("6/6", PT(game, it));
        Spell(game, "{4}");
        Assert.Equal("6/6", PT(game, it));
        Turn(game, P0);
        Assert.Equal("4/5", PT(game, it));
        Spell(game, "{5}");
        Assert.Equal("6/6", PT(game, it));
    }

    [Fact]
    public void Last_March_of_the_Ents_draws_by_toughness_and_puts_creatures_in_past_a_counterspell()
    {
        var game = Start(new Do("Ape|Cat"), new Do("Last March of the Ents"));
        Mine(game, 9, 3);
        Mine(game, 1, 1);
        Foe(game, 1, 9);
        Held(game, Creature("Cat"));
        var deck = Deck(game, "Ape:1 Forest Dog:1 Under:1");
        var it = Play(game, "Last March of the Ents", "{6}{G}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1, 1, "Dog,Forest", "Under"), (In(game, it), On(game, "Ape"), On(game, "Cat"), HandOf(game), TopOf(game, 1)));
    }

    [Fact]
    public void Limestone_Golem_gives_a_player_a_card()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Limestone Golem", "{6}");
        Assert.Equal("3/4", PT(game, it));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 0, 1, "P0,P1"), (In(game, it), Hand(game), Hand(game, P1), Offer(game, "target")));
    }

    [Theory]
    [InlineData(true, "Ghost")]
    [InlineData(false, "")]
    public void Body_of_Jukai_returns_a_Spirit_as_it_dies(bool yes, string hand)
    {
        var game = Start(new Do(yes: yes));
        Grave(game, Creature("Ghost", type: "Spirit", cost: "{8}"));
        Grave(game, Creature("Great", type: "Spirit", cost: "{9}"));
        Grave(game, Creature("Ape", cost: "{1}"));
        Grave(game, Creature("Theirs", type: "Spirit", cost: "{1}"), P1);
        var it = Play(game, "Body of Jukai", "{7}{G}{G}");
        Assert.Equal("8/5 Trample", Is(game, it));
        Dies(game, it);
        Assert.Equal((hand, "Ghost"), (HandOf(game), Offer(game, "target")));
    }

    [Theory]
    [InlineData("{3}", true, Zone.Battlefield, 0)]
    [InlineData("{2}", true, Zone.Graveyard, 2)]
    [InlineData("{3}", false, Zone.Graveyard, 3)]
    public void Rethink_counters_unless_the_mana_value_is_paid(string mana, bool yes, Zone zone, int left)
    {
        var game = Start(new Do("Ape"), new Do(yes: yes));
        Turn(game, P1);
        var ape = As(game, Creature("Ape", cost: "{2}{G}"), "{2}{G}", by: P1, settle: false);
        Pool(game, mana, P1);
        Play(game, "Rethink", "{2}{U}");
        Assert.Equal((zone, left), (In(game, ape), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData("Ape", "Ape,Ape,Ape,Ape", 1)]
    [InlineData("Plains", "Plains,Plains,Plains,Plains", 36)]
    public void Ancient_Vendetta_exiles_four_cards_of_a_name_from_everywhere(string name, string exiled, int left)
    {
        var game = Start(new Do(name, says: name));
        Held(game, Creature("Ape"), P1);
        Grave(game, Creature("Ape"), P1);
        for (var i = 0; i < 3; i++) Top(game, Creature("Ape"), P1);
        Held(game, Creature("Cat"), P1);
        Grave(game, Creature("Ape"));
        var apes = Put(game, Creature("Ape"), P1);
        Put(game, "Plains", P1);
        Play(game, "Ancient Vendetta", "{3}{B}");
        var them = game.State.Player(P1);
        Assert.Equal((exiled, left, Zone.Battlefield, 1), (ExileOf(game, P1), new[] { them.Hand, them.Graveyard, them.Library }.Sum(x => x.Count(c => game.State.Object(c).Card.Name == name)), In(game, apes), Buried(game) - 1));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P1);
    }

    [Theory]
    [InlineData("Gear", "3/2")]
    [InlineData("Golem", "3/2")]
    [InlineData("Mine", "2/1")]
    [InlineData("", "2/1")]
    public void Rescue_takes_back_another_and_grows_for_an_artifact(string at, string size)
    {
        var game = Start(new Do(at, few: true));
        Put(game, Gear, P0);
        Put(game, Golem(), P0);
        Mine(game);
        Charm(game);
        Foe(game);
        Turn(game, P1);
        if (at == "") Wants(game, "None", few: true);
        var it = Play(game, "Rescue, Pepper Potts", "{1}{U}");
        Assert.Equal((size + " Flash,Flying", at, "Gear,Golem,Mine"), (Is(game, it), HandOf(game), Offer(game, "target")));
    }

    [Fact]
    public void Bilbos_Deadly_Slice_destroys_a_creature()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 9, 9), Foe(game, name: "Other"));
        Play(game, "Bilbo's Deadly Slice", "{1}{B}{B}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, other));
    }

    [Fact]
    public void Assemble_the_Players_casts_one_small_creature_a_turn_off_the_library()
    {
        var game = Start();
        Play(game, "Assemble the Players", "{1}{W}");
        var large = Top(game, Creature("Large", 3, 1, cost: "{1}"));
        Settle(game);
        Assert.True(game.State.Object(large).IsKnownTo(P0));
        Assert.False(game.State.Object(large).IsKnownTo(P1));
        Assert.False(For(game, large, "{1}"));
        Assert.False(For(game, Top(game, Trick()), "{1}"));
        var ape = Top(game, Creature("Ape", 2, 9, cost: "{1}"));
        var cat = Creature("Cat", 1, 1, cost: "{1}");
        Assert.False(For(game, ape, ""));
        As(game, ape, "{1}");
        Assert.Equal(Zone.Battlefield, In(game, ape));
        var next = Top(game, cat);
        Assert.False(For(game, next, "{1}"));
        Turn(game, P1);
        Assert.False(For(game, next, "{1}") || For(game, Top(game, cat, P1), "{1}", by: P1));
        Turn(game, P0);
        Assert.True(For(game, next, "{1}"));
    }

    [Theory]
    [InlineData("counter", "3/3 Flying", Zone.Battlefield)]
    [InlineData("return", "2/2 Flying", Zone.Hand)]
    public void Aven_Surveyor_grows_or_returns_a_creature(string mode, string size, Zone zone)
    {
        var game = Start(new Do("Foe", says: mode));
        var foe = Foe(game);
        Assert.Equal((size, zone), (Is(game, Play(game, "Aven Surveyor", "{3}{U}{U}")), In(game, foe)));
    }

    [Fact]
    public void Bloodborn_Scoundrels_drain_two()
    {
        var game = Start();
        var it = Play(game, "Bloodborn Scoundrels", "{5}{B}");
        Assert.Equal(("4/4", "22:18"), (PT(game, it), Lives(game)));
    }

    [Fact]
    public void Jungle_Hollow_enters_tapped_and_gains_one()
    {
        var game = Start();
        var it = PlayLand(game, "Jungle Hollow");
        Assert.Equal((true, 21, "BG"), (Tapped(game, it), Life(game), TapsFor(game, it)));
    }

    [Fact]
    public void Heartstring_Puller_brings_Cadet()
    {
        var game = Start();
        var it = Play(game, "Heartstring Puller", "{3}{R}");
        Assert.Equal(("3/1 Trample", "2/2 Colorless Creature Soldier Wizard", "Cadet"), (Is(game, it), Made(game), Tokens(game)[0].Card.Name));
    }

    [Fact]
    public void Acidic_Sliver_arms_every_Sliver()
    {
        var game = Start(new Do("Foe|P1"), new Do("P0"));
        var it = Play(game, "Acidic Sliver", "{B}{R}");
        var (mine, theirs, bear, foe) = (Mine(game, type: "Sliver"), Foe(game, name: "Theirs", type: "Sliver"), Mine(game), Foe(game, 3, 3));
        Assert.Equal(("2/2", false), (PT(game, it), Offered(game, bear, "{2}")));
        Pay(game, mine, "{2}");
        Assert.Equal((2, Zone.Graveyard), (Damage(game, foe), In(game, mine)));
        Pay(game, theirs, "{2}", by: P1);
        Assert.Equal((18, Zone.Graveyard), (Life(game), In(game, theirs)));
        var last = Mine(game, type: "Sliver");
        Wants(game, "P1");
        Pay(game, it, "{2}");
        Assert.Equal((18, Zone.Graveyard, false), (Life(game, P1), In(game, it), Offered(game, last, "{2}")));
    }

    [Theory]
    [InlineData("Swamp", true, Zone.Hand, "3/3")]
    [InlineData("Ape:1", true, Zone.Graveyard, "4/4")]
    [InlineData("Ape:1", false, Zone.Library, "4/4")]
    public void Queens_Agent_explores(string card, bool yes, Zone zone, string size)
    {
        var game = Start(new Do(yes: yes));
        var found = Deck(game, card)[0];
        var it = Play(game, "Queen's Agent", "{5}{B}");
        Assert.Equal((zone, size + " Lifelink"), (In(game, found), Is(game, it)));
        if (zone == Zone.Library) Assert.Equal("Ape", TopOf(game, 1));
    }

    [Fact]
    public void Contingency_Plan_surveils_five()
    {
        var game = Start(new Do("A|C|E|F", few: true));
        Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1");
        Play(game, "Contingency Plan", "{1}{U}");
        Assert.Equal(("A,C,Contingency Plan,E", "F", "5"), (GraveOf(game), TopOf(game, 3).Split(',')[2], Scried(game, surveil: true)));
        Assert.Equal("B,D", string.Join(",", TopOf(game, 2).Split(',').Order()));
    }

    [Fact]
    public void Assemble_the_Players_casts_a_large_creature_with_morph_face_down()
    {
        var game = Start();
        Enter(game, "Assemble the Players");
        var it = Top(game, "Stormcrag Elemental");
        Settle(game);
        Assert.False(Castable(game, it, "{5}{R}"));
        As(game, it, "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Top(game, "Stormcrag Elemental");
        Settle(game);
        Assert.False(For(game, game.P0().Library[0], "{3}"));
        Unmask(game, it, "{4}{R}{R}");
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skyblades_Boon_is_not_returned_from_where_it_has_gone_meanwhile(bool dies)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Skyblade's Boon", "{1}{W}");
        Pay(game, it, "{2}{W}", settle: false);
        if (dies) game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(dies ? Zone.Graveyard : Zone.Hand, In(game, it));
    }

    [Fact]
    public void Smirking_Spelljacker_exiles_what_cant_be_countered()
    {
        var game = Start();
        Turn(game, P1);
        var march = As(game, "Last March of the Ents", "{6}{G}{G}", by: P1, settle: false);
        Foe(game, 1, 5);
        Play(game, "Smirking Spelljacker", "{4}{U}");
        Assert.Equal((Zone.Exile, 0), (In(game, march), Hand(game, P1)));
    }

    [Fact]
    public void Ali_from_Cairo_helps_as_he_falls_in_the_same_blow()
    {
        var game = Start();
        var it = Enter(game, "Ali from Cairo");
        var (one, two) = (Foe(game, 30, 30, "One"), Foe(game, 5, 5, "Two"));
        Turn(game, P1);
        Fight(game, [one, two], (it, two));
        Assert.Equal((1, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Fact]
    public void Portal_Manipulator_turns_your_own_attackers_on_their_controller()
    {
        var game = Start(new Do("P1|Mine"));
        var walker = Walker(game, owner: P1);
        var mine = Mine(game, 3, 3);
        Of(game).At = walker;
        Declare(game, mine);
        Play(game, "Portal Manipulator", "{2}{W}{U}");
        Go(game, Step.DeclareBlockers);
        Strike(game);
        Assert.Equal((17, 5), (Life(game, P1), Loyalty(game, walker)));
    }

    // ---- Others that the same mends are about ----

    [Theory]
    [InlineData("Kitchen Finks", "-1/-1")]
    [InlineData("Strangleroot Geist", "+1/+1")]
    public void Persist_and_undying_return_a_creature_to_its_owner(string card, string counter)
    {
        var game = Start();
        var it = Enter(game, card, P1);
        Taken(game, it, P0);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1, 1), (In(game, it), game.State.Object(it).Controller, Counters(game, it, counter)));
    }

    [Theory]
    [InlineData(2, "+1/+1", 2, Zone.Battlefield)]
    [InlineData(1, "+1/+1", 3, Zone.Graveyard)]
    public void Putrid_Goblin_stays_dead_of_minus_counters(int grown, string kind, int shrunk, Zone zone)
    {
        var game = Start();
        var it = Enter(game, "Putrid Goblin");
        Count(game, it, kind, grown);
        Count(game, it, "-1/-1", shrunk);
        Assert.Equal(zone, In(game, it));
        if (zone == Zone.Battlefield) Assert.Equal(("2/2", 0, 0), (PT(game, it), Counters(game, it), Counters(game, it, "-1/-1")));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Replenish_puts_no_Aura_on_what_comes_with_it(bool creature, Zone zone)
    {
        var game = Start(new Do("Mine|Idol"));
        Grave(game, Thing("Idol", "{1}", "Enchantment", "Creature"));
        var it = Grave(game, "Holy Strength");
        if (creature) Mine(game);
        Cast(game, "Replenish");
        Assert.Equal((1, zone), (On(game, "Idol"), In(game, it)));
    }

    [Theory]
    [InlineData("Mystic Forge", true)]
    [InlineData("Into the Pit", true)]
    [InlineData("Crystal Skull, Isu Spyglass", false)]
    public void Cast_face_down_off_the_library_as_the_permission_allows(string card, bool cast)
    {
        var game = Start(new Do("Gear"));
        Enter(game, card);
        var gear = Put(game, Gear, P0);
        var it = Top(game, "Stormcrag Elemental");
        Settle(game);
        Assert.Equal(cast, For(game, it, "{3}", "face down"));
        Assert.False(For(game, it, "{2}"));
        if (!cast) return;
        As(game, it, "{3}", "face down");
        Assert.Equal(("2/2 Colorless Creature", card == "Into the Pit" ? Zone.Graveyard : Zone.Battlefield), (Looks(game, it), In(game, gear)));
    }

    [Fact]
    public void A_card_exiled_by_Uba_Mask_may_be_cast_face_down()
    {
        var game = Start();
        Enter(game, "Uba Mask");
        var it = Top(game, "Stormcrag Elemental");
        Draws(game, 1);
        Assert.False(For(game, it, "{2}"));
        As(game, it, "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Mister_Immortal_is_offered_in_his_printed_words(Zone zone)
    {
        var game = Start();
        var it = Put(game, "Mister Immortal", P0, zone);
        Assert.True(Offered(game, it, "{2}{G}", "to the battlefield tapped"));
    }
}
