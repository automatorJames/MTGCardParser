using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 150: cards with an ability no other card has, triggered ones most of all.</summary>
public sealed class Parcel150Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, and keeps what was asked.</summary>
    sealed class Mind(Do first) : IDecisionMaker
    {
        public Do Rest { get; set; } = first;

        public readonly List<Decision> Asked = [];

        /// <summary>The planeswalker that all attack.</summary>
        public ObjectId? At { get; set; }

        /// <summary>What the next choices of objects or players take, each by names ("A+B", "" for none); one that none of its names is offered to waits.</summary>
        public Queue<string> Picks { get; } = [];

        /// <summary>A part of the option that the next choices among options take.</summary>
        public Queue<string> Words { get; } = [];

        /// <summary>The answers to the next questions of yes or no.</summary>
        public Queue<bool> Yes { get; } = [];

        /// <summary>The card name given where one is to be chosen.</summary>
        public string Named { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            switch (decision)
            {
                case ChooseOne { AnyName: not null } when Named is not null:
                    return new DecisionResponse(Text: Named);
                case ChooseOne one when Words.Count > 0 && one.Options.FindIndex(x => x.Contains(Words.Peek(), StringComparison.OrdinalIgnoreCase)) is >= 0 and var at:
                    Words.Dequeue();
                    return DecisionResponse.Choose(at);
                case YesNo when Yes.Count > 0:
                    return new DecisionResponse(Yes: Yes.Dequeue());
                case ChooseTargets targets when Picks.Count > 0:
                    List<TargetRef> taken = [];
                    foreach (var name in Picks.Peek().Split('+', StringSplitOptions.RemoveEmptyEntries))
                        if (targets.Candidates.Where(x => !taken.Contains(x) && Name(state, x) == name).Select(x => (TargetRef?)x).FirstOrDefault() is { } found)
                            taken.Add(found);
                    if (taken.Count == 0 && Picks.Peek() != "") break;
                    Picks.Dequeue();
                    return DecisionResponse.Of(taken);
            }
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Suspend" or "Typecycling" or "Warp" or "Evoke" or "Unearth")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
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

    /// <summary>Whether this card, wherever it is, may be played as a land now.</summary>
    static bool CanPlayLand(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<PlayLand>().Any(x => x.Card == card);
    }

    /// <summary>Queues what the next choices of this player take.</summary>
    static void Aim(Game game, params string[] picks) => AimOf(game, P0, picks);

    static void AimOf(Game game, PlayerId who, params string[] picks)
    {
        Of(game, who).Picks.Clear();
        foreach (var pick in picks) Of(game, who).Picks.Enqueue(pick);
    }

    static void Words(Game game, PlayerId who, params string[] words)
    {
        foreach (var word in words) Of(game, who).Words.Enqueue(word);
    }

    /// <summary>Casts a card in the way this alternative names, for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Half(Game game, ObjectId card, string mana, int way, bool settle = true)
    {
        bool Offers(string with)
        {
            Pool(game, with);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == way);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Offers(less), $"castable for {less}");
        Assert.True(Offers(mana), "not offered");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == way), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Half(Game game, string card, string mana, int way, bool settle = true) => Half(game, Held(game, card), mana, way, settle);

    /// <summary>The next dice come up as told.</summary>
    static void Load(Game game, int sides, params int[] numbers)
    {
        bool Ready()
        {
            var next = game.Rng.Copy();
            return numbers.All(x => next.Next(1, sides + 1) == x);
        }
        while (!Ready()) game.Rng.Next();
    }

    static string Alive(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static void Lose(Game game, int life, PlayerId? who = null) => Gain(game, -life, who);

    static CardDefinition Legend(string name, string cost = "{W}") => Body(name, cost: cost) with { Supertypes = ["Legendary"] };

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()) + ":" + x.Max)];

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    /// <summary>"Bear:20": what was offered by the last choice of objects or players and how many could be taken.</summary>
    static string Asked(Game game, PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault() is { } asked ? $"{string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order())}:{asked.Max}" : null;

    static void Times(int count, Action does)
    {
        for (var i = 0; i < count; i++) does();
    }
    /// <summary>The next coins come up as told: "WL" is a flip won (heads), then one lost (tails).</summary>
    static void Coins(Game game, string flips)
    {
        bool Ready()
        {
            var next = game.Rng.Copy();
            return flips.All(x => next.Next(2) == 0 == (x == 'W'));
        }
        while (!Ready()) game.Rng.Next();
    }

    /// <summary>A card of player 0's outside the game.</summary>
    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.Log.Count);
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    static string Worn(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => game.State.Object(x).AttachedTo is { } on ? game.State.Object(on).Card.Name : "none"));

    [Theory]
    [InlineData(null, 5, "0,0,0,2")]
    [InlineData(0, 0, "2,1,2,2")]
    public void Aetherborn_Marauder_gathers_the_counters_of_your_other_permanents(int? number, int got, string left)
    {
        var game = Start(new Do(number: number));
        ObjectId[] all = [Mine(game), Mine(game, name: "Second"), Stone(game), Foe(game)];
        foreach (var (id, count) in all.Zip([2, 1, 2, 2])) Count(game, id, "+1/+1", count);
        Count(game, all[2], "charge", 1);
        if (number == 0) Aim(game, "");
        var it = Play(game, "Aetherborn Marauder", "{3}{B}");
        Assert.Equal($"{2 + got}/{2 + got} Flying,Lifelink", Is(game, it));
        Assert.Equal((left, 1), (Counted(game, "+1/+1", all), Counters(game, all[2], "charge")));
    }

    [Theory]
    [InlineData("Ox+Jewel+Rune+Plains", "Jewel,Ox,Plains,Rune", "Sage,Trick")]
    [InlineData("Ox", "Ox", "Jewel,Plains,Rune,Sage,Trick")]
    [InlineData("", "", "Jewel,Ox,Plains,Rune,Sage,Trick")]
    public void Tempting_Wurm_lets_the_opponent_put_any_number_of_permanent_cards_down(string wants, string came, string kept)
    {
        var game = Start();
        foreach (var card in new[] { Creature("Ox"), Thing("Jewel", "{5}", "Artifact"), Thing("Rune", "{5}", "Enchantment"), Named("Plains"), Trick(), Thing("Sage", "{3}", "Planeswalker") })
            Held(game, card, P1);
        Held(game, Creature("Own"));
        AimOf(game, P1, wants);
        var it = Play(game, "Tempting Wurm", "{1}{G}");
        Assert.Equal(("5/5", came, kept, "Own"), (PT(game, it), Alive(game, P1), HandOf(game, P1), HandOf(game)));
    }

    [Theory]
    [InlineData("Jewel", true, "Jewel")]
    [InlineData("Rune", true, "Rune")]
    [InlineData("", false, "")]
    public void Charmed_Griffin_lets_the_other_player_put_an_artifact_or_enchantment_down(string wants, bool yes, string came)
    {
        var game = Start(null, new Do(wants, yes: yes));
        foreach (var card in new[] { Creature("Ox"), Thing("Jewel", "{5}", "Artifact"), Thing("Rune", "{5}", "Enchantment"), Named("Plains") })
            Held(game, card, P1);
        Held(game, Thing("Own", "{1}", "Artifact"));
        var it = Play(game, "Charmed Griffin", "{3}{W}");
        Assert.Equal(("3/3 Flying", came, 1), (Is(game, it), Alive(game, P1), Hand(game)));
        if (yes) Assert.Equal("Jewel,Rune:1", Asked(game, P1));
    }

    [Theory]
    [InlineData("attacks", true)]
    [InlineData("attacks", false)]
    [InlineData("dies", true)]
    public void Rhuk_Hexgold_Nabber_takes_all_the_equipment_of_a_creature_that_attacks_or_dies(string how, bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Rhuk, Hexgold Nabber", "{2}{R}");
        Assert.Equal("2/2 Haste,Trample", Is(game, it));
        var (mine, bare) = (Mine(game), Mine(game, name: "Bare"));
        ObjectId[] gear = [Wear(game, "Bonesplitter", mine), Wear(game, "Vulshok Morningstar", mine), Wear(game, "Bonesplitter", mine, P1)];
        var elsewhere = Wear(game, "Bonesplitter", Foe(game));
        Of(game).Asked.Clear();
        if (how == "dies") Dies(game, mine);
        else Declare(game, mine, bare);
        Assert.Single(Of(game).Asked.OfType<YesNo>());
        var on = yes ? "Rhuk, Hexgold Nabber" : "Mine";
        Assert.Equal(($"{on},{on},{on},Foe", yes ? "8/4" : "2/2"), (Worn(game, [.. gear, elsewhere]), PT(game, it)));
        Assert.Equal(P1, Whose(game, gear[2]));
    }

    [Fact]
    public void Rhuk_Hexgold_Nabber_asks_nothing_when_he_himself_or_an_opponents_creature_attacks()
    {
        var game = Start();
        var it = Put(game, "Rhuk, Hexgold Nabber");
        var foe = Foe(game);
        Wear(game, "Bonesplitter", it);
        var theirs = Wear(game, "Bonesplitter", foe);
        Of(game).Asked.Clear();
        Declare(game, it);
        Strike(game);
        Turn(game, P1);
        Declare(game, foe);
        Dies(game, foe);
        Assert.Empty(Of(game).Asked.OfType<YesNo>());
        Assert.Equal("none", Worn(game, theirs));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Armory_Automaton_straps_on_any_number_of_equipment_as_it_enters_and_attacks(bool yes)
    {
        var game = Start(new Do("Bonesplitter|Vulshok Morningstar", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] gear = [Put(game, "Bonesplitter"), Wear(game, "Vulshok Morningstar", foe, P1)];
        Stone(game);
        var it = Play(game, "Armory Automaton", "{3}");
        Assert.Equal(yes ? ("Armory Automaton,Armory Automaton", "6/4", "2/2") : ("none,Foe", "2/2", "4/4"), (Worn(game, gear), PT(game, it), PT(game, foe)));
        Assert.Equal((P0, P1, "Bonesplitter,Vulshok Morningstar:2"), (Whose(game, gear[0]), Whose(game, gear[1]), Asked(game)));
        foreach (var x in gear) game.Emit(new Attached(x, mine));
        Wants(game, "Bonesplitter", yes: yes);
        Declare(game, it);
        Assert.Equal(yes ? "Armory Automaton,Mine" : "Mine,Mine", Worn(game, gear));
    }

    [Fact]
    public void Sigardas_Aid_gives_flash_to_auras_and_equipment_and_straps_these_on()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sigarda's Aid", "{W}");
        ObjectId[] held = [Held(game, "Bonesplitter"), Held(game, "Holy Strength"), Held(game, Creature("Ox", cost: "{1}")), Held(game, Thing("Jewel", "{1}", "Artifact"))];
        var theirs = Held(game, "Bonesplitter", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("True,True,False,False", string.Join(",", held.Select(x => CanCast(game, x))));
        Assert.False(CanCast(game, theirs, P1));
        As(game, held[0], "{1}");
        Assert.Equal(("Mine", "4/2", "Mine:1"), (Worn(game, held[0]), PT(game, mine), Offers(game).Last()));
        As(game, held[1], "{W}");
        Assert.Equal("5/4", PT(game, mine));
        Turn(game, P1);
        As(game, theirs, "{1}", by: P1);
        Assert.Equal("none", Worn(game, theirs));
        Wants(game, "Mine", yes: false);
        Assert.Equal("none", Worn(game, Enter(game, "Bonesplitter")));
        Dies(game, it);
        Assert.Equal("none", Worn(game, Enter(game, "Bonesplitter")));
    }

    [Theory]
    [InlineData("creature", "Both,Ox:1")]
    [InlineData("enchantment", "Both,Charm:1")]
    [InlineData("land", "Forest,Plains:1")]
    [InlineData("artifact", null)]
    [InlineData("theirs", null)]
    public void Cloudstone_Curio_returns_another_permanent_that_shares_a_type(string what, string offered)
    {
        var game = Start();
        Put(game, Creature("Ox"), P0);
        Charm(game);
        Put(game, Thing("Both", "{2}", "Enchantment", "Creature"), P0);
        Tire(game, Put(game, "Forest"), Put(game, "Plains"));
        Stone(game);
        Foe(game);
        Play(game, "Cloudstone Curio", "{3}");
        if (what == "land") PlayLand(game, "Island");
        else if (what == "theirs") Come(game, Creature("New"), P1);
        else As(game, what == "artifact" ? Golem("New") : what == "creature" ? Creature("New", cost: "{2}") : Thing("New", "{2}", "Enchantment"), "{2}");
        Assert.Equal((offered, offered is null ? 0 : 1), (Asked(game), Hand(game)));
        if (offered is not null) Assert.Contains(HandOf(game), offered);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Cloudstone_Curio_may_be_declined_or_take_back_a_chosen_one(bool yes, int kept)
    {
        var game = Start(new Do("Ox", yes: yes));
        Put(game, Creature("Ox"), P0);
        Put(game, "Cloudstone Curio");
        As(game, Creature("New"), "{1}{G}");
        Assert.Equal((kept, 1, yes ? "Ox" : ""), (On(game, "Ox"), On(game, "New"), HandOf(game)));
    }

    [Fact]
    public void Glissa_the_Traitor_returns_an_artifact_card_when_an_opponents_creature_dies()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Glissa, the Traitor", "{B}{G}{G}");
        Assert.Equal("3/3 Deathtouch,FirstStrike", Is(game, it));
        var stone = Grave(game, Thing("Stone", "{1}", "Artifact"));
        Grave(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Grave(game, "Shock");
        Dies(game, Mine(game));
        Dies(game, Stone(game, P1, "Their stone"));
        Assert.Equal(Zone.Graveyard, In(game, stone));
        Dies(game, Foe(game));
        Assert.Equal((Zone.Hand, "Stone:1"), (In(game, stone), Asked(game)));
        Wants(game, "Golem");
        var golem = Put(game, Golem(), P0);
        Taken(game, golem, P1);
        Dies(game, golem);
        Assert.Equal(Zone.Hand, In(game, golem));
        var again = Grave(game, Thing("Stone", "{1}", "Artifact"));
        Wants(game, "Stone", yes: false);
        Dies(game, Foe(game));
        Assert.Equal(Zone.Graveyard, In(game, again));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Halimar_Tidecaller_returns_a_card_with_awaken_and_lifts_your_land_creatures(bool yes)
    {
        var game = Start(new Do("Sheer Drop", yes: yes));
        var (card, other) = (Grave(game, "Sheer Drop"), Grave(game, "Shock"));
        Grave(game, "Sheer Drop", P1);
        ObjectId[] bodies = [Put(game, "Dryad Arbor"), Mine(game), Put(game, "Dryad Arbor", P1)];
        game.Emit(new Tapped(bodies[0]));
        var it = Play(game, "Halimar Tidecaller", "{2}{U}");
        Assert.Equal((yes ? Zone.Hand : Zone.Graveyard, Zone.Graveyard, "2/3"), (In(game, card), In(game, other), PT(game, it)));
        Assert.Equal("True,False,False,False", string.Join(",", bodies.Append(it).Select(x => Has(game, x, "Flying"))));
        Assert.Contains("Sheer Drop:1", Offers(game));
    }

    [Fact]
    public void Invisible_Woman_makes_one_wall_each_time_you_put_counters_on_your_other_heroes()
    {
        var game = Start(new Do("Mine|Second"), new Do("Mine|Second"));
        var it = Play(game, "Invisible Woman, Sue Storm", "{4}{W}");
        Assert.Equal("2/5 Lifelink", Is(game, it));
        var hero = Mine(game, type: "Hero");
        Mine(game, type: "Hero", name: "Second");
        Mine(game, name: "Bear");
        Cast(game, "Travel Preparations");
        Assert.Equal(("0/4 Colorless Creature Wall", true), (Made(game), Has(game, Tokens(game)[0].Id, "Defender")));
        Turn(game, P1);
        Cast(game, "Travel Preparations", P1);
        Assert.Equal((2, 1), (Counters(game, hero), Tokens(game).Count));
        Turn(game, P0);
        Wants(game, "Bear|Invisible Woman, Sue Storm");
        Cast(game, "Travel Preparations");
        Assert.Equal((1, 1), (Counters(game, it), Tokens(game).Count));
        Wants(game, "Mine", yes: false);
        Cast(game, "Travel Preparations");
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(true, false, "Battlefield,Graveyard,Battlefield")]
    [InlineData(false, false, "Battlefield,Battlefield,Battlefield")]
    [InlineData(true, true, "Battlefield,Battlefield,Battlefield")]
    public void Latullas_Orders_destroys_an_artifact_of_the_defending_player(bool yes, bool blocked, string zones)
    {
        var game = Start(new Do("Mine|Jewel", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        ObjectId[] stones = [Stone(game, name: "Jewel"), Stone(game, P1, "Jewel"), Stone(game, P1)];
        Turn(game, P1, Step.Upkeep);
        var it = Play(game, "Latulla's Orders", "{1}{R}");
        Assert.Equal("Mine", Worn(game, it));
        Turn(game, P0);
        Hit(game, mine, P1, 1, false);
        Declare(game, mine);
        Blocks(game, blocked ? [(foe, mine)] : []);
        Strike(game);
        Assert.Equal(zones, Zones(game, stones));
        if (yes && !blocked) Assert.Equal("Jewel,Stone:1", Asked(game));
    }

    [Fact]
    public void Latullas_Orders_on_an_opponents_attacker_looks_at_your_artifacts()
    {
        var game = Start(new Do("Foe|Jewel"));
        var foe = Foe(game);
        ObjectId[] stones = [Stone(game, name: "Jewel"), Stone(game, P1, "Jewel")];
        Cast(game, "Latulla's Orders");
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal("Graveyard,Battlefield", Zones(game, stones));
    }

    [Theory]
    [InlineData("Stone", 1, "Graveyard")]
    [InlineData("Karmic Justice", 1, "Graveyard")]
    [InlineData("Stone", 0, "Battlefield")]
    [InlineData("Ox", 1, "Battlefield")]
    public void Karmic_Justice_answers_what_an_opponent_destroys(string what, int by, string result)
    {
        var game = Start(new Do(by == 0 ? what : "Foe"), new Do(what));
        Play(game, "Karmic Justice", "{2}{W}");
        Stone(game);
        Put(game, Creature("Ox"), P0);
        var foe = Foe(game);
        Put(game, "Plains", P1);
        Mine(game);
        Cast(game, what == "Ox" ? "Murder" : "Disenchant", by == 0 ? P0 : P1);
        Assert.Equal((0, result), (On(game, what), Zones(game, foe)));
        if (result == "Graveyard") Assert.Equal("Foe,Plains:1", Asked(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conjured_Currency_changes_places_with_a_permanent_you_neither_own_nor_control(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes), new Do("Mine", yes: false));
        var it = Play(game, "Conjured Currency", "{5}{U}");
        var (foe, mine) = (Foe(game), Mine(game));
        Put(game, "Plains", P1);
        Taken(game, mine, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, Whose(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((yes ? P1 : P0, yes ? P0 : P1, "Foe,Plains:1"), (Whose(game, it), Whose(game, foe), Asked(game)));
        if (!yes) return;
        Wants(game, "", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Null(Asked(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(P1, Whose(game, it));
    }

    [Theory]
    [InlineData(true, 1, 1, 1)]
    [InlineData(true, 0, 2, 0)]
    [InlineData(false, 1, 2, 1)]
    public void Ferropede_cant_be_blocked_and_takes_a_counter_off_any_permanent(bool yes, int ofTheFirstKind, int plus, int charge)
    {
        var game = Start(new Do("Foe", yes: yes, number: ofTheFirstKind));
        var it = Play(game, "Ferropede", "{3}");
        var (foe, mine) = (Foe(game), Mine(game));
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 1);
        Put(game, "Plains", P1);
        Hit(game, it, P1, 1, false);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((plus, charge, "18", "Ferropede,Foe,Mine,Plains:1"), (Counters(game, foe), Counters(game, foe, "charge"), $"{Life(game, P1)}", Asked(game)));
    }

    [Fact]
    public void Iron_Man_Bleeding_Edge_copies_one_artifact_spell_a_turn_without_its_legend()
    {
        var game = Start();
        var it = Play(game, "Iron Man, Bleeding Edge", "{3}{U}{U}");
        Assert.Equal("3/5 Flying", Is(game, it));
        var relic = Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] };
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Empty(Tokens(game));
        Wants(game, "", yes: false);
        As(game, relic with { Name = "First" }, "{2}");
        Assert.Empty(Tokens(game));
        Wants(game, "");
        As(game, relic, "{2}");
        Assert.Equal((2, 1), (On(game, "Relic"), Tokens(game).Count));
        Assert.DoesNotContain("Legendary", Now(game, Tokens(game)[0].Id).Supertypes);
        As(game, relic with { Name = "Third" }, "{2}");
        Assert.Equal((1, 1), (On(game, "Third"), Tokens(game).Count));
        Turn(game, P1);
        As(game, relic with { Name = "Theirs" }, "{2}", by: P1);
        Assert.Equal((1, 0), (On(game, "Theirs", P1), Tokens(game, P1).Count));
        Turn(game, P0);
        As(game, Golem("Gear"), "{2}");
        Assert.Equal((2, 2), (On(game, "Gear"), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Legion_Angel_fetches_another_from_outside_the_game(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Outside(game, "Shock");
        var (next, last) = (Outside(game, "Legion Angel"), Outside(game, "Legion Angel"));
        var it = Play(game, "Legion Angel", "{2}{W}{W}");
        Assert.Equal(("4/3 Flying", yes ? "Legion Angel" : ""), (Is(game, it), HandOf(game)));
        if (!yes) return;
        As(game, In(game, next) == Zone.Hand ? next : last, "{2}{W}{W}");
        Assert.Equal((2, "Legion Angel"), (On(game, "Legion Angel"), HandOf(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Any(y => y == next || y == last));
    }

    [Fact]
    public void Overburden_costs_a_land_for_each_nontoken_creature_whoever_puts_it()
    {
        var game = Start(new Do("Forest"), new Do("Plains"));
        Play(game, "Overburden", "{1}{U}");
        Lands(game, "Forest", 2);
        Lands(game, "Plains", 2, P1);
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal((1, 2, "Forest"), (On(game, "Forest"), On(game, "Plains", P1), HandOf(game)));
        Turn(game, P1);
        As(game, Creature("Ox"), "{1}{G}", by: P1);
        Assert.Equal((1, 1, "Plains"), (On(game, "Forest"), On(game, "Plains", P1), HandOf(game, P1)));
        Turn(game, P0);
        Cast(game, "Raise the Alarm");
        As(game, Trick("{1}", "Artifact"), "{1}");
        Assert.Equal((1, 1, 2), (On(game, "Forest"), On(game, "Plains", P1), Tokens(game).Count));
    }

    [Fact]
    public void Widespread_Panic_takes_a_card_from_who_shuffles_their_own_library()
    {
        var game = Start(new Do("Dear|Foe"), new Do("Theirs"));
        Play(game, "Widespread Panic", "{2}{R}");
        var (dear, theirs) = (Held(game, Trick(name: "Dear")), Held(game, Trick(name: "Theirs"), P1));
        Held(game, Trick(name: "Cheap"));
        Cast(game, "Rampant Growth");
        Assert.Equal((Zone.Library, "Dear", "Cheap"), (In(game, dear), TopOf(game, 1), HandOf(game)));
        Foe(game);
        Cast(game, "Path to Exile");
        Assert.True(Shuffled(game, P1));
        Assert.Equal(("Cheap", "Theirs"), (HandOf(game), HandOf(game, P1)));
        Turn(game, P1);
        Cast(game, "Rampant Growth", P1);
        Assert.Equal((Zone.Library, "Theirs", "Cheap"), (In(game, theirs), TopOf(game, 1, P1), HandOf(game)));
    }

    [Fact]
    public void Yaroks_Fenlurker_has_the_opponent_exile_a_card_of_their_choice_and_grows()
    {
        var game = Start(new Do("Worst"), new Do("Least"));
        foreach (var name in new[] { "Worst", "Least", "Other" }) Held(game, Trick(name: name), P1);
        Held(game, Trick(name: "Own"));
        var it = Play(game, "Yarok's Fenlurker", "{B}{B}");
        Assert.Equal(("Least", "Other,Worst", "Own", "1/1"), (ExileOf(game, P1), HandOf(game, P1), HandOf(game), PT(game, it)));
        Pay(game, it, "{2}{B}");
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Shizuko_gives_each_player_three_green_in_their_upkeep_that_last_the_turn()
    {
        var game = Start();
        Play(game, "Shizuko, Caller of Autumn", "{1}{G}{G}");
        int Green(PlayerId who) => game.State.Player(who).Pool.Of(Color.Green);
        Turn(game, P1, Step.Upkeep);
        game.Emit(new ManaAdded(P1, Color.Red, 2));
        Go(game, Step.Draw);
        Go(game, Step.Main1);
        Assert.Equal((3, 3, 0), (Green(P1), game.State.Player(P1).Pool.Total, Green(P0)));
        var spell = Held(game, Trick("{G}"), P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == spell), P1);
        Settle(game);
        Go(game, Step.Main2);
        Go(game, Step.End);
        Assert.Equal(2, Green(P1));
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal((3, 0), (Green(P0), Green(P1)));
    }

    [Theory]
    [InlineData("WL", "", "Foe")]
    [InlineData("LW", "Weak", "")]
    [InlineData("LL", "Weak", "Foe")]
    [InlineData("WW", "", "")]
    public void Goblin_Assassin_has_each_player_flip_for_a_creature(string coins, string lost, string theirs)
    {
        var game = Start(new Do("Weak"), new Do("Foe"));
        Put(game, Creature("Weak"), P0);
        Foe(game);
        Put(game, Creature("Strong"), P1);
        Coins(game, coins);
        Play(game, "Goblin Assassin", "{3}{R}{R}");
        Assert.Equal((lost, theirs), (GraveOf(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Goblin_Assassin_watches_every_other_goblin()
    {
        var game = Start();
        Coins(game, "WW");
        Enter(game, "Goblin Assassin");
        Coins(game, "LL");
        Come(game, Creature("Ox"), P1);
        Assert.Equal(1, On(game, "Ox", P1));
        Coins(game, "LL");
        Come(game, Body("Gob", type: "Goblin"), P1);
        Assert.Equal((0, 1), (game.State.Battlefield.Count(x => x.Controller == P0), On(game, "Ox", P1) + On(game, "Gob", P1)));
    }

    [Fact]
    public void Brine_Hag_shrinks_whatever_dealt_damage_to_it_this_turn_for_good()
    {
        var game = Start();
        var it = Play(game, "Brine Hag", "{2}{U}{U}");
        var (early, foe, grown, calm) = (Foe(game, 1, 4, "Early"), Foe(game, 5, 5), Foe(game, 1, 1, "Grown"), Foe(game, 4, 4, "Calm"));
        Count(game, grown, "+1/+1", 1);
        Hit(game, early, it, 1);
        Turn(game, P1);
        Hit(game, grown, it, 1);
        Hit(game, foe, it, 1);
        Assert.Equal(("0/2 1/3 1/4 4/4", Zone.Graveyard), (string.Join(" ", new[] { foe, grown, early, calm }.Select(x => PT(game, x))), In(game, it)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("0/2", PT(game, foe));
    }

    [Fact]
    public void Angelic_Skirmisher_gives_your_team_one_of_three_abilities_each_combat()
    {
        var game = Start(new Do(says: "FirstStrike"));
        var it = Play(game, "Angelic Skirmisher", "{4}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Go(game, Step.BeginCombat);
        Assert.Equal(("4/4 FirstStrike,Flying; 2/2 FirstStrike; 2/2", 3), (Is(game, it, mine, foe), Of(game).Asked.OfType<ChooseOne>().Last().Options.Count));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
        Wants(game, "", says: "lifelink");
        Go(game, Step.BeginCombat);
        Assert.Equal("4/4 Flying,Lifelink; 2/2 Lifelink; 2/2", Is(game, it, mine, foe));
        Wants(game, "", says: "vigilance");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("2/2 Vigilance; 2/2", Is(game, mine, Mine(game, name: "Late")));
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    public void Landroval_lifts_an_attacker_when_two_or_more_attack_a_player(int count, bool walker, bool lifted)
    {
        var game = Start(new Do("Second"));
        var it = Play(game, "Landroval, Horizon Witness", "{4}{W}");
        Assert.Equal("3/4 Flying", Is(game, it));
        ObjectId[] raid = [Mine(game), Mine(game, name: "Second")];
        Mine(game, name: "Home");
        Mine(game, name: "Bird", keywords: "Flying");
        if (walker) Of(game).At = Walker(game, owner: P1);
        Declare(game, [.. raid.TakeLast(count)]);
        Assert.Equal((lifted, lifted ? "Mine,Second:1" : null), (Has(game, raid[1], "Flying"), Asked(game)));
        Turn(game, P1);
        Assert.False(Has(game, raid[1], "Flying"));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Lairwatch_Giant_strikes_first_when_it_blocks_two(int count, bool first)
    {
        var game = Start();
        var it = Play(game, "Lairwatch Giant", "{5}{W}");
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        Turn(game, P1);
        Declare(game, foes);
        Blocks(game, [.. foes.Take(count).Select(x => (it, x))]);
        Assert.Equal((count, first), (1 + (game.State.Object(it).AlsoBlocking?.Count ?? 0), Has(game, it, "FirstStrike")));
        Turn(game, P0);
        Assert.Equal("5/3", Is(game, it));
    }

    [Fact]
    public void Dream_Spoilers_weakens_a_creature_when_you_cast_in_an_opponents_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Dream Spoilers", "{3}{B}");
        Assert.Equal("2/2 Flying", Is(game, it));
        var (foe, mine) = (Foe(game), Mine(game));
        Spell(game, "{1}");
        Assert.Equal("2/2", PT(game, foe));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2", PT(game, foe));
        Spell(game, "{1}");
        Assert.Equal(("1/1", "2/2", "Foe:1"), (PT(game, foe), PT(game, mine), Asked(game)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Mine", "1/1", "Battlefield,Graveyard")]
    [InlineData("Silumgar Butcher", "1/1", "Graveyard,Battlefield")]
    [InlineData(null, "4/4", "Battlefield,Battlefield")]
    public void Silumgar_Butcher_shrinks_a_creature_when_it_exploits(string fed, string size, string zones)
    {
        var game = Start(new Do($"Foe|{fed}", yes: fed is not null));
        var (foe, mine) = (Foe(game, 4, 4), Mine(game));
        var it = Play(game, "Silumgar Butcher", "{4}{B}");
        Assert.Equal((size, zones, "3/3"), (PT(game, foe), Zones(game, it, mine), $"{Now(game, it).Power}/{Now(game, it).Toughness}"));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gahiji_strengthens_what_attacks_your_opponent_or_their_planeswalker(bool walker)
    {
        var game = Start();
        var it = Play(game, "Gahiji, Honored One", "{2}{R}{G}{W}");
        var (mine, home, foe) = (Mine(game), Mine(game, name: "Home"), Foe(game));
        if (walker) Of(game).At = Walker(game, owner: P1);
        Declare(game, it, mine);
        Assert.Equal("6/4; 4/2; 2/2", Is(game, it, mine, home));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
        Walker(game);
        Declare(game, foe);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Fabrication_Module_puts_one_counter_each_time_you_get_energy()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, name: "Second");
        var it = Play(game, "Fabrication Module", "{3}");
        Pay(game, it, "{4}{T}");
        Assert.Equal((1, 1, "Mine,Second:1"), (game.P0().Energy, Counters(game, mine), Asked(game)));
        Cast(game, "Attune with Aether");
        Assert.Equal((3, 2), (game.P0().Energy, Counters(game, mine)));
        Turn(game, P1);
        Cast(game, "Attune with Aether", P1);
        Assert.Equal((2, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Ghost", 1)]
    [InlineData("Beloved Beggar // Generous Soul", 1)]
    [InlineData("Ox", 0)]
    public void Shipwreck_Sifters_grow_for_a_discarded_spirit_or_card_with_disturb(string name, int grown)
    {
        var game = Start(new Do(name));
        Held(game, name == "Ghost" ? Body(name, type: "Spirit") : name == "Ox" ? Creature(name) : Named(name));
        var it = Play(game, "Shipwreck Sifters", "{1}{U}");
        Assert.Equal((grown, "Forest", 1, $"{1 + grown}/{2 + grown}"), (Counters(game, it), HandOf(game), game.P0().Graveyard.Count, PT(game, it)));
        var ghost = Held(game, Body("Theirs", type: "Spirit"), P1);
        game.Emit(new Discarded(P1, ghost));
        Settle(game);
        Assert.Equal(grown, Counters(game, it));
    }

    [Theory]
    [InlineData("{1}{R}")]
    [InlineData("{1}{W}")]
    public void Marvel_Boy_grows_with_each_other_creature_and_each_power_up(string mana)
    {
        var game = Start();
        var it = As(game, "Marvel Boy, Noh-Varr", mana);
        Assert.Equal("1/1", PT(game, it));
        var (brawler, pinger) = (Put(game, "Brave Brawler"), Put(game, "Prodigal Sorcerer"));
        Settle(game);
        Come(game, Creature("Ox"), P1);
        Assert.Equal(2, Counters(game, it));
        Use(game, pinger);
        Assert.Equal(2, Counters(game, it));
        Use(game, brawler);
        Assert.Equal((3, 2), (Counters(game, it), Counters(game, brawler)));
    }

    [Fact]
    public void Vogar_grows_with_each_death_in_your_turn_and_pays_them_out_when_he_dies()
    {
        var game = Start();
        var it = Play(game, "Vogar, Necropolis Tyrant", "{3}{B}{B}");
        Assert.Equal("4/4 Menace", Is(game, it));
        Dies(game, Foe(game));
        Dies(game, Mine(game));
        game.MoveToZone(Mine(game), Zone.Exile);
        Dies(game, Stone(game));
        Turn(game, P1);
        Dies(game, Foe(game));
        Assert.Equal((2, 0), (Counters(game, it), Hand(game)));
        Turn(game, P0);
        Dies(game, it);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Stonebinders_Familiar_grows_once_a_turn_as_cards_are_exiled_in_yours()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Stonebinder's Familiar", "{W}");
        var token = Token(game);
        game.MoveToZone(token, Zone.Exile);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Times(3, () => Grave(game, "Shock", P1));
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((3, 1), (game.State.Player(P1).Exile.Count, Counters(game, it)));
        game.MoveToZone(Grave(game, "Shock"), Zone.Exile);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Turn(game, P1);
        game.MoveToZone(Grave(game, "Shock"), Zone.Exile);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Turn(game, P0);
        game.MoveToZone(Held(game, "Shock"), Zone.Exile);
        Settle(game);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Midnight_Banshee_withers_every_nonblack_creature_in_your_upkeep()
    {
        var game = Start();
        var it = Play(game, "Midnight Banshee", "{3}{B}{B}{B}");
        ObjectId[] all = [Mine(game, 3, 3), Foe(game, 3, 3), Mine(game, 3, 3, "Dark", cost: "{1}{B}"), Put(game, Golem("Golem", 3, 3), P1), Foe(game, 3, 3, "Mixed", cost: "{G}{B}"), it];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0,0,0,0,0,0", Counted(game, "-1/-1", all));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1,1,0,1,0,0", Counted(game, "-1/-1", all));
        Hit(game, it, all[2], 2);
        Assert.Equal((2, 0), (Counters(game, all[2], "-1/-1"), Damage(game, all[2])));
    }

    [Fact]
    public void Druids_Repository_stores_a_charge_for_each_attacker()
    {
        var game = Start();
        var it = Play(game, "Druids' Repository", "{1}{G}{G}");
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)];
        Assert.Null(Makes(game, it, Color.Blue));
        Declare(game, mine[0], mine[1]);
        Strike(game);
        Assert.Equal(2, Counters(game, it, "charge"));
        Turn(game, P1);
        Declare(game, Foe(game));
        Strike(game);
        Assert.Equal(2, Counters(game, it, "charge"));
        Wants(game, "", says: "Blue");
        Assert.Equal(("U", 1), (Makes(game, it, Color.Blue), Counters(game, it, "charge")));
        Wants(game, "", says: "Red");
        Assert.Equal(("R", 0), (Makes(game, it, Color.Red), Counters(game, it, "charge")));
    }

    [Fact]
    public void Bold_Plagiarist_gets_what_an_opponent_puts_on_their_own_creatures()
    {
        var game = Start(new Do("Foe"), new Do("Foe|Mine"));
        Turn(game, P1);
        var it = As(game, "Bold Plagiarist", "{3}{B}");
        var (foe, mine) = (Foe(game), Mine(game));
        Cast(game, "Hunger of the Howlpack", P1);
        Assert.Equal((1, 1), (Counters(game, foe), Counters(game, it)));
        As(game, "Endless One", "{3}", by: P1);
        Assert.Equal((3, 4), (game.State.Battlefield.Where(x => x.Card.Name == "Endless One").Sum(x => Counters(game, x.Id)), Counters(game, it)));
        Wants(game, "Mine", P1);
        Cast(game, "Hunger of the Howlpack", P1);
        Cast(game, "Hunger of the Howlpack");
        Assert.Equal((1, 2, 4), (Counters(game, mine), Counters(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Nev_grows_by_the_x_of_your_first_such_spell_each_turn()
    {
        var game = Start(new Do("P1"));
        As(game, "Blaze", "{1}{R}");
        var early = Play(game, "Nev, the Practical Dean", "{2}{G}");
        As(game, "Blaze", "{1}{R}");
        Assert.Equal(0, Counters(game, early));
        Turn(game, P1);
        Turn(game, P0);
        var bare = Mine(game);
        Assert.Equal("2/2", Is(game, early));
        Cast(game, "Shock");
        As(game, "Blaze", "{3}{R}");
        Assert.Equal(("5/5 Trample; 2/2", 3), (Is(game, early, bare), Counters(game, early)));
        As(game, "Blaze", "{3}{R}");
        Assert.Equal(3, Counters(game, early));
        Count(game, bare, "charge", 1);
        Assert.Equal("2/2 Trample", Is(game, bare));
        Turn(game, P1);
        As(game, "Blaze", "{2}{R}", by: P1);
        Assert.Equal(3, Counters(game, early));
    }

    /// <summary>What a Shock aimed at Foe strikes when chance has gone on by this much.</summary>
    static string Struck(string spell, int chance, bool alone = false)
    {
        var game = Start(new Do("Foe"));
        ObjectId[] bodies = alone ? [Foe(game, 1, 9)] : [Foe(game, 1, 9), Mine(game, 1, 9), Mine(game, 1, 9, "Wall", keywords: "Shroud")];
        Play(game, "Grip of Chaos", "{4}{R}{R}");
        Times(chance, () => game.Rng.Next());
        Cast(game, spell);
        return string.Join("+", bodies.Where(x => Damage(game, x) > 0).Select(x => game.State.Object(x).Card.Name).Concat(Life(game) < 20 ? ["P0"] : []).Concat(Life(game, P1) < 20 ? ["P1"] : []));
    }

    [Fact]
    public void Grip_of_Chaos_gives_every_legal_target_its_chance()
    {
        Assert.Equal("Foe,Mine,P0,P1", string.Join(",", Enumerable.Range(0, 40).Select(x => Struck("Shock", x)).Distinct().Order()));
        Assert.Equal("Foe", string.Join(",", Enumerable.Range(0, 10).Select(x => Struck("Flame Slash", x, true)).Distinct()));
    }

    [Fact]
    public void Grip_of_Chaos_reaches_for_abilities_too_but_not_for_two_targets()
    {
        string Hits(bool two, int chance)
        {
            var game = Start(new Do(two ? "Foe|Second" : "Foe"));
            ObjectId[] bodies = [Foe(game, 1, 9), Foe(game, 1, 9, "Second"), Foe(game, 1, 9, "Third"), Foe(game, 1, 9, "Fourth")];
            var source = Put(game, "Prodigal Sorcerer");
            Play(game, "Grip of Chaos", "{4}{R}{R}");
            Times(chance, () => game.Rng.Next());
            if (two) Cast(game, "Arc Trail");
            else Use(game, source);
            return string.Join("+", bodies.Where(x => Damage(game, x) > 0).Select(x => game.State.Object(x).Card.Name));
        }
        Assert.Equal("Foe+Second", Assert.Single(Enumerable.Range(0, 10).Select(x => Hits(true, x)).Distinct()));
        Assert.Contains("Third", Enumerable.Range(0, 40).Select(x => Hits(false, x)));
    }

    [Fact]
    public void Lingering_Death_has_the_creature_sacrificed_at_its_controllers_end_step()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Lingering Death", "{1}{B}");
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1, Step.End);
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, foe, other, it));
        Assert.Equal(P1, game.Log.OfType<Sacrificed>().Single(x => x.Object == foe).Player);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Curse_Marred_Demon_fetches_a_card_and_then_throws_one_away(int held)
    {
        var game = Start(new Do("Dear"));
        Times(held, () => Junk(game));
        Deck(game, "Ox:1 Dear:5:Instant");
        var it = Play(game, "Curse-Marred Demon", "{2}{R}{R}");
        Assert.Equal(("4/4 Flying,Trample", held, 1, true), (Is(game, it), Hand(game), game.P0().Graveyard.Count, Shuffled(game)));
        Assert.Equal(1, (HandOf(game) + "," + GraveOf(game)).Split(',').Count(x => x == "Dear"));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Veteran_Explorer_lets_each_player_find_two_basics(bool yes, int found)
    {
        var game = Start(new Do("Tropical Island|Forest"), new Do(yes: yes));
        Top(game, "Tropical Island");
        var it = Play(game, "Veteran Explorer", "{G}");
        Dies(game, it);
        Assert.Equal((2, found, 0), (On(game, "Forest"), On(game, "Plains", P1), On(game, "Tropical Island")));
        Assert.Equal((true, yes, false), (Shuffled(game), Shuffled(game, P1), game.State.Battlefield.Any(x => x.Tapped)));
    }

    [Theory]
    [InlineData(true, "P1")]
    [InlineData(true, "P0")]
    [InlineData(false, "P1")]
    public void Bitterheart_Witch_leaves_a_curse_on_a_player(bool yes, string who)
    {
        var game = Start(new Do($"{who}|Curse of Bloodletting", yes: yes));
        var curse = Top(game, "Curse of Bloodletting");
        Top(game, "Pacifism");
        var it = Play(game, "Bitterheart Witch", "{4}{B}");
        Assert.Equal("1/2 Deathtouch", Is(game, it));
        Dies(game, it);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Library, P0), (In(game, curse), Whose(game, curse)));
        Hit(game, Foe(game), P1, 2);
        Hit(game, Foe(game), P0, 2);
        Assert.Equal(!yes ? "18:18" : who == "P1" ? "18:16" : "16:18", Lives(game));
        if (yes) Assert.Contains("Curse of Bloodletting:1", Offers(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Transit_Mage_finds_an_artifact_of_mana_value_four_or_five(bool yes)
    {
        var game = Start(new Do("Four", yes: yes));
        Deck(game, "Three:3:Artifact Four:4:Artifact Five:5:Artifact Six:6:Artifact Ox:4");
        Play(game, "Transit Mage", "{2}{U}");
        Assert.Equal((yes ? "Four" : "", yes), (HandOf(game), Shuffled(game)));
        if (yes) Assert.Contains("Five,Four:1", Offers(game));
        Assert.Equal(yes, game.Log.OfType<Revealed>().Any());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hunting_Cheetah_finds_any_forest_card_when_it_deals_damage_to_an_opponent(bool yes)
    {
        var game = Start(new Do("Tropical Island", yes: yes));
        foreach (var x in game.P0().Library.Skip(2).ToList()) game.MoveToZone(x, Zone.Exile, P0);
        Deck(game, "Island Plains");
        Top(game, "Tropical Island");
        var it = Play(game, "Hunting Cheetah", "{2}{G}");
        Hit(game, it, Foe(game, 1, 9), 1);
        Hit(game, it, P0, 1);
        Assert.Equal(0, Hand(game));
        Hit(game, it, P1, 1, false);
        Assert.Equal((yes ? "Tropical Island" : "", yes), (HandOf(game), Shuffled(game)));
        if (yes) Assert.Contains("Forest,Forest,Tropical Island:1", Offers(game));
    }

    [Theory]
    [InlineData("A+B+C+Endless One", "A,B,C,Endless One")]
    [InlineData("F", "F")]
    [InlineData("", "")]
    public void Protean_Hulk_fetches_creatures_of_total_mana_value_six(string wants, string came)
    {
        var game = Start();
        Deck(game, "A:1 B:2 C:3 D:4 F:6 G:7 Relic:1:Artifact");
        Top(game, "Endless One");
        Count(game, Put(game, "Glorious Anthem"), "charge", 1);
        var it = Play(game, "Protean Hulk", "{5}{G}{G}");
        Aim(game, wants);
        Dies(game, it);
        var names = Alive(game).Split(',').Concat(GraveOf(game).Split(',')).Where(x => x is not ("Glorious Anthem" or "Protean Hulk" or "")).Order();
        Assert.Equal((came, true), (string.Join(",", names), Shuffled(game)));
        Assert.DoesNotContain("G", Offers(game).Last().Split(':')[0].Split(','));
    }

    [Fact]
    public void Protean_Hulk_cannot_take_more_than_six()
    {
        var game = Start();
        Deck(game, "C:3 D:4 E:5");
        var it = Put(game, "Protean Hulk");
        Aim(game, "C+D+E", "C+D+E", "C+D+E");
        Dies(game, it);
        Assert.InRange(On(game, "C") * 3 + On(game, "D") * 4 + On(game, "E") * 5, 3, 6);
    }

    [Fact]
    public void Avatar_Roku_adds_six_red_that_last_the_combat_whenever_a_player_attacks()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Avatar Roku, Firebender", "{3}{R}{R}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        foreach (var (player, attacker) in new[] { (P0, mine), (P1, foe) })
        {
            if (player == P1) Turn(game, P1);
            Declare(game, attacker);
            Assert.Equal(("RRRRRR", 0), (Pooled(game), game.State.Player(P1).Pool.Total));
            Blocks(game);
            Assert.Equal("RRRRRR", Pooled(game));
            Go(game, Step.CombatDamage);
            Assert.Equal("RRRRRR", Pooled(game));
            Go(game, Step.EndCombat);
            game.Emit(new CombatEnded());
            Go(game, Step.Main2);
            Assert.Equal("", Pooled(game));
        }
        Pay(game, it, "{R}{R}{R}");
        Assert.Equal("5/2", PT(game, mine));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Forest", "Green", "GG")]
    [InlineData("Tropical Island", "Blue", "UU")]
    [InlineData("Wastes", "", "CC")]
    public void Overabundance_doubles_a_land_for_whoever_taps_it_and_burns_them(string land, string color, string made)
    {
        var game = Start();
        Play(game, "Overabundance", "{1}{R}{G}");
        var id = Put(game, land);
        Color? wanted = color == "" ? null : Enum.Parse<Color>(color);
        Assert.Equal((made, "19:20"), (Makes(game, id, wanted), Lives(game)));
        var elf = Put(game, "Llanowar Elves");
        Assert.Equal(("G", "19:20"), (Makes(game, elf, Color.Green), Lives(game)));
        var theirs = Put(game, "Plains", P1);
        Turn(game, P1);
        game.TapsForManaByHand = [P1];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TapForMana>().Single(x => x.Source == theirs), P1);
        Assert.Equal((2, "19:19"), (game.State.Player(P1).Pool.Of(Color.White), Lives(game)));
    }

    [Fact]
    public void Nivix_Cyclops_attacks_once_you_cast_an_instant_or_sorcery()
    {
        var game = Start();
        var it = Play(game, "Nivix Cyclops", "{1}{U}{R}");
        Assert.Equal("1/4 Defender", Is(game, it));
        As(game, Creature("Ox"), "{1}{G}");
        As(game, Trick(), "{1}", settle: true);
        Turn(game, P0);
        Assert.Equal(("1/4 Defender", ""), (Is(game, it), Declare(game, it)));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Spell(game, "{1}");
        Assert.Equal(("4/4 Defender", "Nivix Cyclops"), (Is(game, it), Declare(game, it)));
        Strike(game);
        Spell(game, "{1}");
        Assert.Equal("7/4", PT(game, it));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("1/4", PT(game, it));
    }

    [Theory]
    [InlineData(false, "Small")]
    [InlineData(true, "")]
    public void Crashing_Boars_must_be_blocked_by_a_creature_the_defender_chooses(bool tired, string blocks)
    {
        var game = Start(new Do("Big"), new Do("Small"));
        var it = Play(game, "Crashing Boars", "{3}{G}{G}");
        var (small, big, tapped) = (Foe(game, name: "Small"), Foe(game, 6, 6, "Big"), Foe(game, name: "Tapped"));
        Tire(game, tapped);
        Declare(game, it);
        Assert.Equal("Big,Small:1", Asked(game, P1));
        if (tired) Tire(game, small);
        Assert.Equal(blocks, Blocks(game));
        if (!tired) Assert.Equal(it, game.State.Object(small).Blocking);
        Strike(game);
        Turn(game, P1);
        Assert.Equal(tired ? 16 : 20, Life(game, P1));
        Assert.Equal(Zone.Battlefield, In(game, big));
    }

    [Fact]
    public void Grave_Sifter_returns_cards_of_the_type_each_player_names()
    {
        var game = Start();
        foreach (var who in new[] { P0, P1 })
        {
            Grave(game, Body("Elf A", type: "Elf"), who);
            Grave(game, Body("Elf B", type: "Elf"), who);
            Grave(game, Body("Bear", type: "Bear"), who);
            Grave(game, "Shock", who);
            Of(game, who).Named = who == P0 ? "Elf" : "Bear";
            Words(game, who, who == P0 ? "Elf" : "Bear");
        }
        Grave(game, "Nameless Inversion");
        Aim(game, "Elf A+Nameless Inversion");
        var it = Play(game, "Grave Sifter", "{5}{G}");
        Assert.Equal(("5/7", "Elf A,Nameless Inversion", "Bear", "Bear,Elf B,Shock"), (PT(game, it), HandOf(game), HandOf(game, P1), GraveOf(game)));
    }

    [Theory]
    [InlineData(true, "20:20", Zone.Graveyard)]
    [InlineData(false, "20:16", Zone.Battlefield)]
    public void Enchanters_Bane_burns_an_enchantments_controller_unless_they_sacrifice_it(bool yes, string lives, Zone zone)
    {
        var game = Start(new Do("Charm"), new Do(yes: yes));
        var it = Play(game, "Enchanter's Bane", "{1}{R}");
        var charm = Charm(game, P1, cost: "{3}{W}");
        Stone(game, P1);
        Turn(game, P1, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.End);
        Assert.Equal((lives, zone, "Charm,Enchanter's Bane:1"), (Lives(game), In(game, charm), Asked(game)));
        if (!yes) return;
        Wants(game, "", yes: false);
        Go(game, Step.End);
        Assert.Equal(("18:20", Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData(1, 21, 1)]
    [InlineData(0, 22, 0)]
    [InlineData(-5, 17, 0)]
    public void Cosmos_Elixir_draws_above_the_starting_life_and_heals_below(int gained, int life, int drawn)
    {
        var game = Start();
        Play(game, "Cosmos Elixir", "{4}");
        Gain(game, gained);
        Turn(game, P1, Step.End);
        Turn(game, P0, Step.End);
        Assert.Equal((life, drawn), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1, 20)]
    [InlineData(false, 0, 19)]
    public void Garna_draws_for_a_dead_attacker_and_burns_for_any_other(bool attacks, int drawn, int life)
    {
        var game = Start();
        var it = Play(game, "Garna, Bloodfist of Keld", "{1}{B}{R}{R}");
        var (mine, foe) = (Mine(game), Foe(game, 4, 4));
        Assert.Equal("4/3", PT(game, it));
        if (attacks)
        {
            Declare(game, mine);
            Blocks(game, (foe, mine));
            Strike(game);
        }
        else Dies(game, mine);
        Assert.Equal((Zone.Graveyard, drawn, life), (In(game, mine), Hand(game), Life(game, P1)));
        Dies(game, foe);
        Dies(game, it);
        Assert.Equal((drawn, life), (Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{U}", true, 1)]
    [InlineData("{R}", true, 1)]
    [InlineData("{G}", true, 0)]
    [InlineData("{U}", false, 0)]
    public void Wandering_Champion_may_loot_with_a_blue_or_red_permanent(string cost, bool yes, int looted)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Wandering Champion", "{1}{W}");
        Charm(game, cost: cost);
        Foe(game, cost: "{U}");
        Junk(game);
        Hit(game, it, P1, 1, false);
        Assert.Empty(game.P0().Graveyard);
        Declare(game, it);
        Strike(game);
        Assert.Equal((looted, 1, looted == 1 ? "Forest" : "Junk"), (game.P0().Graveyard.Count, Hand(game), HandOf(game)));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("Foe", 0)]
    [InlineData("nobody", 0)]
    public void Dreamdew_Entrancer_stuns_a_creature_and_draws_two_if_it_is_yours(string who, int drawn)
    {
        var game = Start(new Do(who, few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Dreamdew Entrancer", "{2}{G}{U}");
        Assert.Equal(("3/4 Reach", drawn), (Is(game, it), Hand(game)));
        foreach (var (id, name) in new[] { (mine, "Mine"), (foe, "Foe") })
            Assert.Equal(name == who ? (true, 3) : (false, 0), (Tapped(game, id), Counters(game, id, "stun")));
    }

    [Theory]
    [InlineData("Foe", false, 2)]
    [InlineData("Foe", true, 0)]
    [InlineData("nobody", false, 0)]
    public void Fallers_Faithful_destroys_a_creature_and_pays_for_an_unhurt_one(string who, bool hurt, int drawn)
    {
        var game = Start(new Do(who, few: true));
        var foe = Foe(game, 4, 4);
        Hit(game, foe, foe, 1);
        Turn(game, P1);
        Turn(game, P0);
        if (hurt) Hit(game, foe, foe, 1);
        var it = Play(game, "Faller's Faithful", "{2}{B}");
        Assert.Equal((who == "Foe" ? Zone.Graveyard : Zone.Battlefield, drawn, 0, "3/1"), (In(game, foe), Hand(game, P1), Hand(game), PT(game, it)));
        Assert.Equal("Foe:1", Offers(game).Last());
    }

    [Theory]
    [InlineData("Neurok Familiar", "{1}{U}", "Jewel:1:Artifact", Zone.Hand)]
    [InlineData("Neurok Familiar", "{1}{U}", "Golem:1:Artifact+Creature", Zone.Hand)]
    [InlineData("Neurok Familiar", "{1}{U}", "Ox:1", Zone.Graveyard)]
    [InlineData("Coiling Oracle", "{G}{U}", "Island", Zone.Battlefield)]
    [InlineData("Coiling Oracle", "{G}{U}", "Ox:1", Zone.Hand)]
    public void Neurok_Familiar_and_Coiling_Oracle_sort_the_top_card(string name, string mana, string top, Zone zone)
    {
        var game = Start();
        var card = Deck(game, top)[0];
        var it = Play(game, name, mana);
        Assert.Equal((name == "Coiling Oracle" ? "1/1" : "1/1 Flying", zone, 40), (Is(game, it), In(game, card), Library(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(card));
        if (zone == Zone.Battlefield) Assert.False(Tapped(game, card));
    }

    [Theory]
    [InlineData("Island", Zone.Hand)]
    [InlineData("Ox:1", Zone.Library)]
    public void Goblin_Guide_may_give_the_defender_a_land(string top, Zone zone)
    {
        var game = Start();
        var card = Deck(game, top, P1)[0];
        var it = Play(game, "Goblin Guide", "{R}");
        Assert.Equal("2/2 Haste", Is(game, it));
        Declare(game, it);
        Assert.Equal((zone, zone == Zone.Hand ? 1 : 0, 0), (In(game, card), Hand(game, P1), Hand(game)));
        if (zone == Zone.Library) Assert.Equal("Ox", TopOf(game, 1, P1));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(card));
    }

    [Theory]
    [InlineData("Human", 2)]
    [InlineData("Bear", 1)]
    public void Elder_Cathar_leaves_two_counters_to_a_human_and_one_to_another(string type, int count)
    {
        var game = Start(new Do("Mine"));
        var (it, mine) = (Play(game, "Elder Cathar", "{2}{W}"), Mine(game, type: type));
        Mine(game, name: "Second", type: "Human");
        Foe(game, type: "Human");
        Dies(game, it);
        Assert.Equal((count, "Mine,Second:1"), (Counters(game, mine), Asked(game)));
    }

    [Theory]
    [InlineData("Vampire", 2)]
    [InlineData("Bear", 1)]
    public void Blade_of_the_Bloodchief_feeds_its_bearer_with_every_death(string type, int count)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, type: type), Mine(game, name: "Second"));
        var it = Play(game, "Blade of the Bloodchief", "{1}");
        Dies(game, Foe(game));
        Assert.Equal(0, Counters(game, mine));
        Pay(game, it, "{1}");
        Dies(game, Foe(game));
        Dies(game, other);
        Assert.Equal((2 * count, "Mine"), (Counters(game, mine), Worn(game, it)));
        Dies(game, mine);
        Assert.Equal(0, game.State.Battlefield.Sum(x => x.CountersOf("+1/+1")));
    }

    [Theory]
    [InlineData("Ox", 19)]
    [InlineData("Shock", 20)]
    public void Carrion_Locust_exiles_a_card_and_hurts_for_a_creature(string name, int life)
    {
        var game = Start(new Do(name));
        var (ox, shock) = (Grave(game, Creature("Ox"), P1), Grave(game, "Shock", P1));
        Grave(game, Creature("Own"));
        var it = Play(game, "Carrion Locust", "{2}{B}");
        Assert.Equal(("2/1 Flying", life, name, "Ox,Shock:1"), (Is(game, it), Life(game, P1), ExileOf(game, P1), Asked(game)));
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("{1}{G}", true, Zone.Graveyard, 0)]
    [InlineData("{1}{G}", false, Zone.Battlefield, 2)]
    [InlineData("{2}", true, Zone.Battlefield, 2)]
    public void Ice_Cave_lets_the_other_player_pay_a_spells_cost_to_counter_it(string mana, bool yes, Zone zone, int left)
    {
        var game = Start(null, new Do(yes: yes));
        Play(game, "Ice Cave", "{3}{U}{U}");
        Pool(game, mana, P1);
        var spell = As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal((zone, left), (In(game, spell), game.State.Player(P1).Pool.Total));
        Assert.Empty(Of(game).Asked.OfType<YesNo>());
        Turn(game, P1);
        Pool(game, "{1}{G}");
        var theirs = As(game, Creature("Ox"), "{1}{G}", by: P1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, theirs), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(false, false, "19:19", true)]
    [InlineData(false, true, "19:9", false)]
    [InlineData(true, false, "9:19", false)]
    public void Temporal_Extortion_takes_a_turn_unless_someone_pays_half_their_life(bool mine, bool theirs, string lives, bool extra)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        foreach (var who in new[] { P0, P1 }) Lose(game, 1, who);
        var it = Play(game, "Temporal Extortion", "{B}{B}{B}{B}");
        Assert.Equal((lives, Zone.Graveyard, extra ? 1 : 0), (Lives(game), In(game, it), game.ExtraTurns.Count(x => x == P0)));
    }

    [Theory]
    [InlineData(true, false, 1, 20)]
    [InlineData(false, false, 0, 19)]
    [InlineData(true, true, 0, 20)]
    public void Ophidian_trades_its_unblocked_damage_for_a_card(bool yes, bool blocked, int drawn, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ophidian", "{2}{U}");
        var foe = Foe(game, 0, 5);
        Declare(game, it);
        Assert.Equal(0, Hand(game));
        Blocks(game, blocked ? [(foe, it)] : []);
        Strike(game);
        Assert.Equal((drawn, life, blocked ? 1 : 0), (Hand(game), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Cemetery_Puca_becomes_one_dead_creature_after_another()
    {
        var game = Start();
        var it = As(game, "Cemetery Puca", "{1}{U}{B}");
        Assert.Equal("1/2", PT(game, it));
        var (foe, mine, last) = (Foe(game, 3, 4, "Drake", "Drake", "{2}{U}", "Flying"), Mine(game, 5, 5, "Boar", "Boar"), Foe(game, 1, 1));
        Count(game, foe, "+1/+1", 2);
        Count(game, it, "+1/+1", 1);
        Pool(game, "{1}");
        Dies(game, foe);
        Assert.Equal(("4/5 Blue Creature Drake", "Flying", 0), (Looks(game, it), Kw(game, it), game.P0().Pool.Total));
        Turn(game, P1);
        Assert.Equal("4/5 Blue Creature Drake", Looks(game, it));
        Dies(game, last);
        Assert.Equal("4/5 Blue Creature Drake", Looks(game, it));
        Pool(game, "{1}");
        Dies(game, mine);
        Assert.Equal(("6/6 Green Creature Boar", ""), (Looks(game, it), Kw(game, it)));
        Wants(game, "", yes: false);
        Pool(game, "{1}");
        Dies(game, Foe(game, 1, 1));
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData(1, true, 17, "Dear", 2)]
    [InlineData(1, false, 20, "", 3)]
    [InlineData(0, true, 20, "", 3)]
    public void Ripples_of_Undeath_mill_three_and_sell_one_of_them(int lands, bool yes, int life, string hand, int left)
    {
        var game = Start(new Do("Dear", yes: yes));
        var it = Play(game, "Ripples of Undeath", "{1}{B}");
        Lands(game, "Swamp", lands);
        Grave(game, Trick(name: "Old"));
        Deck(game, "Ox:1 Dear:1:Instant Isle:1:Land Next:1");
        Turn(game, P1, Step.Main1);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal((life, hand, left + 1, 41), (Life(game), HandOf(game), game.P0().Graveyard.Count, Library(game)));
        if (yes && lands == 1) Assert.Equal(("Dear,Isle,Ox:1", 1), (Asked(game), game.State.Battlefield.Count(x => x.Tapped)));
        Go(game, Step.Main2);
        Assert.Equal(41, Library(game));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Furious_Forebear_climbs_from_the_graveyard_when_your_creature_dies()
    {
        var game = Start();
        var it = Play(game, "Furious Forebear", "{1}{W}");
        Assert.Equal("3/1", PT(game, it));
        Pool(game, "{1}{W}");
        Dies(game, Mine(game));
        Dies(game, it);
        Dies(game, Foe(game));
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), game.P0().Pool.Total));
        Dies(game, Mine(game));
        Assert.Equal((Zone.Hand, 0), (In(game, it), game.P0().Pool.Total));
        var again = Grave(game, "Furious Forebear");
        Pool(game, "{2}");
        Dies(game, Mine(game));
        Wants(game, "", yes: false);
        Pool(game, "{1}{W}");
        Dies(game, Mine(game));
        Assert.Equal(Zone.Graveyard, In(game, again));
    }

    [Theory]
    [InlineData("mine", Zone.Hand)]
    [InlineData("borrowed", Zone.Hand)]
    [InlineData("theirs", Zone.Graveyard)]
    [InlineData("poor", Zone.Graveyard)]
    [InlineData("declined", Zone.Graveyard)]
    public void Sigil_of_the_New_Dawn_buys_back_a_creature_from_your_graveyard(string what, Zone zone)
    {
        var game = Start(new Do(yes: what != "declined"));
        Play(game, "Sigil of the New Dawn", "{3}{W}");
        var body = what == "theirs" ? Foe(game) : Mine(game);
        var other = Grave(game, Creature("Other"));
        if (what == "borrowed") Taken(game, body, P1);
        Pool(game, what == "poor" ? "{2}" : "{1}{W}");
        Dies(game, body);
        Assert.Equal((zone, Zone.Graveyard, zone == Zone.Hand ? 0 : 2), (In(game, body), In(game, other), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("mine", Zone.Battlefield, Zone.Graveyard)]
    [InlineData("borrowed", Zone.Battlefield, Zone.Graveyard)]
    [InlineData("theirs", Zone.Graveyard, Zone.Battlefield)]
    [InlineData("declined", Zone.Graveyard, Zone.Battlefield)]
    public void Angelic_Renewal_gives_itself_for_a_dead_creature_of_yours(string what, Zone zone, Zone its)
    {
        var game = Start(new Do(yes: what != "declined"));
        var it = Play(game, "Angelic Renewal", "{1}{W}");
        var body = what == "theirs" ? Foe(game) : Mine(game);
        if (what == "borrowed") Taken(game, body, P1);
        Count(game, body, "+1/+1", 1);
        Dies(game, body);
        Assert.Equal((zone, its), (In(game, body), In(game, it)));
        if (zone == Zone.Battlefield) Assert.Equal((P0, "2/2"), (Whose(game, body), PT(game, body)));
    }

    [Fact]
    public void Angelic_Renewal_saves_only_one_of_two_that_die_together()
    {
        var game = Start();
        Put(game, "Angelic Renewal");
        ObjectId[] two = [Mine(game, 1, 1), Mine(game, 1, 1)];
        Cast(game, "Pyroclasm");
        Assert.Equal(1, two.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Fact]
    public void Bramble_Sovereign_gives_a_copy_to_the_controller_of_what_entered()
    {
        var game = Start();
        var it = Play(game, "Bramble Sovereign", "{2}{G}{G}");
        Assert.Equal(("4/4", 0), (PT(game, it), Tokens(game).Count));
        var mine = Put(game, Creature("Ox", 3, 3), P0);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        Pool(game, "{1}{G}");
        Settle(game);
        Assert.Equal(("3/3 Green Creature Bear", 2, 0), (Made(game), On(game, "Ox"), game.P0().Pool.Total));
        Pool(game, "{1}{G}");
        Come(game, Creature("Elk", 2, 3), P1);
        Assert.Equal(("2/3 Green Creature Bear", 1), (Made(game, P1), Tokens(game).Count));
        Pool(game, "{2}");
        Come(game, Creature("Cow"));
        Pool(game, "{1}{G}");
        Token(game);
        Settle(game);
        Assert.Equal((1, 2), (On(game, "Cow"), game.P0().Pool.Total));
    }

    [Fact]
    public void Replication_Specialist_copies_your_nontoken_artifacts()
    {
        var game = Start();
        var it = Play(game, "Replication Specialist", "{4}{U}");
        Assert.Equal("3/4 Flying", Is(game, it));
        Pool(game, "{1}{U}");
        Come(game, Golem("Golem", 3, 3));
        Assert.Equal(("3/3 Colorless Artifact Creature Golem", 0), (Made(game), game.P0().Pool.Total));
        Pool(game, "{1}{U}");
        Come(game, Thing("Jewel", "{1}", "Artifact"), P1);
        Come(game, Creature("Ox"));
        Put(game, Golem("Tok") with { IsToken = true }, P0);
        Settle(game);
        Assert.Equal((2, 0), (game.P0().Pool.Total, Tokens(game, P1).Count));
        Wants(game, "", yes: false);
        Come(game, Thing("Jewel", "{1}", "Artifact"));
        Assert.Equal(1, On(game, "Jewel"));
    }

    [Fact]
    public void Bronze_Bombshell_goes_off_in_another_players_hands()
    {
        var game = Start();
        var it = Play(game, "Bronze Bombshell", "{4}");
        Assert.Equal(("4/1", "20:20"), (PT(game, it), Lives(game)));
        Taken(game, it, P1);
        Assert.Equal((Zone.Graveyard, "20:13"), (In(game, it), Lives(game)));
        Assert.Equal(P1, game.Log.OfType<Sacrificed>().Single().Player);
        var next = Put(game, "Bronze Bombshell");
        game.Emit(new ControlChanged(next, P1));
        game.CheckStateAndTriggers();
        game.MoveToZone(next, Zone.Exile);
        Settle(game);
        Assert.Equal("20:13", Lives(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Attack_in_the_Box_may_spring_for_four_more_and_break(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Attack-in-the-Box", "{3}");
        Assert.Equal("2/4", PT(game, it));
        Declare(game, it);
        Assert.Equal(yes ? "6/4" : "2/4", PT(game, it));
        Strike(game);
        Assert.Equal((Zone.Battlefield, yes ? 14 : 18), (In(game, it), Life(game, P1)));
        Go(game, Step.End);
        Assert.Equal(yes ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(3, false, true, 1, 0)]
    [InlineData(2, true, true, 1, 3)]
    [InlineData(2, false, true, 0, 2)]
    [InlineData(3, true, false, 0, 3)]
    public void Treetop_Sentries_forage_for_a_card(int cards, bool food, bool yes, int drawn, int left)
    {
        var game = Start(new Do(yes: yes));
        Times(cards, () => Grave(game, "Shock"));
        if (food) Put(game, Thing("Snack", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
        var it = Play(game, "Treetop Sentries", "{3}{G}");
        Assert.Equal(("2/4 Reach", drawn, left), (Is(game, it), Hand(game), game.P0().Graveyard.Count));
        Assert.Equal(food && !yes ? 1 : 0, On(game, "Snack"));
    }

    [Theory]
    [InlineData("destroyed", 1)]
    [InlineData("sacrificed", 0)]
    [InlineData("theirs", 0)]
    [InlineData("poor", 0)]
    [InlineData("declined", 0)]
    [InlineData("exiled", 0)]
    public void Urzas_Miter_pays_for_an_artifact_that_was_not_sacrificed(string how, int drawn)
    {
        var game = Start(new Do(yes: how != "declined"));
        Play(game, "Urza's Miter", "{3}");
        var gnomes = Put(game, "Bottle Gnomes", how == "theirs" ? P1 : P0);
        Pool(game, how == "poor" ? "{2}" : "{3}");
        if (how == "sacrificed") game.Take(Abilities(game, gnomes).Single(), P0);
        else if (how == "exiled") game.MoveToZone(gnomes, Zone.Exile);
        else game.Destroy(gnomes);
        Settle(game);
        Assert.Equal((drawn, drawn == 1 ? 0 : how == "poor" ? 2 : 3), (Hand(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(3, 5, null, 3)]
    [InlineData(3, 2, null, 2)]
    [InlineData(3, 5, 1, 1)]
    [InlineData(3, 5, 0, 0)]
    public void Well_of_Lost_Dreams_sells_up_to_as_many_cards_as_life_gained(int gained, int mana, int? x, int drawn)
    {
        var game = Start(new Do(number: x));
        Play(game, "Well of Lost Dreams", "{4}");
        Pool(game, $"{{{mana}}}");
        Gain(game, gained, P1);
        Assert.Equal(0, Hand(game));
        Gain(game, gained);
        Assert.Equal((drawn, mana - drawn), (Hand(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(3, null, 3)]
    [InlineData(3, 1, 1)]
    [InlineData(0, null, 0)]
    [InlineData(9, null, 5)]
    public void Shanna_sells_as_many_cards_as_the_life_you_gained_this_turn(int gained, int? x, int drawn)
    {
        var game = Start(new Do(number: x));
        Gain(game, 2);
        var it = Play(game, "Shanna, Purifying Blade", "{G}{W}{U}");
        Assert.Equal("3/3 Lifelink", Is(game, it));
        Lands(game, "Forest", 5);
        Turn(game, P1, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, P0);
        Gain(game, 4, P1);
        if (gained > 0) Gain(game, gained - 1);
        if (gained > 0) Gain(game, 1);
        Lose(game, 2);
        Go(game, Step.End);
        Assert.Equal((drawn, drawn), (Hand(game), game.State.Battlefield.Count(y => y.Tapped)));
    }

    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 20)]
    public void Lagonna_Band_Storyteller_puts_an_enchantment_on_top_for_its_mana_value(bool yes, int life)
    {
        var game = Start(new Do("Saga", yes: yes));
        var card = Grave(game, Thing("Saga", "{3}{W}", "Enchantment"));
        Grave(game, Thing("Other", "{1}", "Enchantment"));
        Grave(game, Thing("Theirs", "{1}", "Enchantment"), P1);
        Grave(game, "Shock");
        var it = Play(game, "Lagonna-Band Storyteller", "{3}{W}");
        Assert.Equal(("3/4", life, yes ? "Saga" : "Forest", "Other,Saga:1"), (PT(game, it), Life(game), TopOf(game, 1), Asked(game)));
        Assert.Equal(yes ? Zone.Library : Zone.Graveyard, In(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Moonstone_lets_you_play_what_you_discard_until_the_end_of_your_next_turn(bool yes)
    {
        var game = Start(new Do("Dear|Island", yes: yes));
        var it = Play(game, "Moonstone, Harsh Mistress", "{3}{B}");
        Assert.Equal("2/4 Flying", Is(game, it));
        ObjectId[] cards = [Held(game, Trick("{1}", "Instant", "Dear")), Held(game, "Island")];
        var theirs = Held(game, Trick("{1}", "Instant"), P1);
        foreach (var (who, id) in new[] { (P0, cards[0]), (P0, cards[1]), (P1, theirs) })
        {
            game.Discard(who, id);
            Settle(game);
        }
        Assert.Equal(yes ? "Exile,Exile,Graveyard" : "Graveyard,Graveyard,Graveyard", Zones(game, [.. cards, theirs]));
        string Can() => string.Concat(cards.Select(x => CanCast(game, x) ? 1 : 0));
        Assert.Equal(yes ? "11" : "00", Can());
        Turn(game, P1);
        Assert.Equal(yes ? "10" : "00", Can());
        Assert.False(CanCast(game, cards[0], P1));
        Turn(game, P0);
        Assert.Equal(yes ? "11" : "00", Can());
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("00", Can());
    }

    [Theory]
    [InlineData("Ox:6", true, 14)]
    [InlineData("Ox:6", false, 20)]
    [InlineData("Island", true, 20)]
    public void Baneful_Omen_burns_an_opponent_for_your_top_card(string top, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Baneful Omen", "{4}{B}{B}{B}");
        var card = Deck(game, top)[0];
        Turn(game, P1, Step.End);
        Assert.Equal(20, Life(game, P1));
        Turn(game, P0, Step.End);
        Assert.Equal(($"20:{life}", card), (Lives(game), game.P0().Library[0]));
        Assert.Equal(yes, game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(card)));
    }

    [Theory]
    [InlineData(true, true, "Auriok Survivors", "6/6")]
    [InlineData(true, false, "none", "4/6")]
    [InlineData(false, false, null, "4/6")]
    public void Auriok_Survivors_bring_back_an_equipment_and_may_put_it_on(bool back, bool on, string worn, string size)
    {
        var game = Start(new Do("Bonesplitter"));
        foreach (var yes in new[] { back, on }) Of(game).Yes.Enqueue(yes);
        var (gear, other) = (Grave(game, "Bonesplitter"), Grave(game, "Vulshok Morningstar"));
        Grave(game, "Ornithopter");
        Mine(game);
        var it = Play(game, "Auriok Survivors", "{5}{W}");
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard, size, "Bonesplitter,Vulshok Morningstar:1"), (In(game, gear), In(game, other), PT(game, it), Asked(game)));
        if (back) Assert.Equal(worn, Worn(game, gear));
    }

    [Theory]
    [InlineData(2, true, "4/4", 1)]
    [InlineData(2, false, "2/2", 2)]
    [InlineData(0, true, "2/2", 0)]
    public void Slab_Hammer_swings_harder_for_a_land_returned(int lands, bool yes, string size, int left)
    {
        var game = Start(new Do("Mine|Forest", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Slab Hammer", "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("2/2", PT(game, mine));
        Lands(game, "Forest", lands);
        Put(game, "Plains", P1);
        Declare(game, mine);
        Assert.Equal((size, left, lands - left, 1), (PT(game, mine), On(game, "Forest"), Hand(game), On(game, "Plains", P1)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Greenbelt_Rampager_bounces_until_there_are_two_energy()
    {
        var game = Start();
        var it = Play(game, "Greenbelt Rampager", "{G}");
        Assert.Equal((Zone.Hand, 1), (In(game, it), game.P0().Energy));
        As(game, it, "{G}");
        Assert.Equal((Zone.Hand, 2), (In(game, it), game.P0().Energy));
        Wants(game, "", yes: false);
        As(game, it, "{G}");
        Assert.Equal((Zone.Battlefield, 0, "3/4"), (In(game, it), game.P0().Energy, PT(game, it)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Skullknocker_Ogre_has_the_opponent_trade_a_card_at_random(int held)
    {
        var game = Start();
        var it = Play(game, "Skullknocker Ogre", "{3}{R}");
        Times(held, () => Junk(game, P1));
        Hit(game, it, P0, 1);
        Hit(game, it, Foe(game, 1, 9), 1);
        Assert.Empty(game.State.Player(P1).Graveyard);
        Hit(game, it, P1, 1, false);
        Assert.Equal((held, held > 0 ? 1 : 0, 0, "4/3"), (Hand(game, P1), game.State.Player(P1).Graveyard.Count, Hand(game), PT(game, it)));
        Assert.Empty(Of(game, P1).Asked.OfType<ChooseTargets>());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Emberwilde_Djinn_goes_to_whoever_pays_in_their_upkeep(bool yes, bool mana)
    {
        var game = Start(new Do(yes: false), new Do(yes: yes, says: mana ? "{R}" : "life"));
        var it = Play(game, "Emberwilde Djinn", "{2}{R}{R}");
        Assert.Equal("5/4 Flying", Is(game, it));
        if (mana) Lands(game, "Mountain", 2, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((yes ? P1 : P0, yes && !mana ? "20:18" : "20:20", yes && mana ? 2 : 0), (Whose(game, it), Lives(game), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(yes ? P1 : P0, Whose(game, it));
        if (!yes) return;
        Wants(game, "", says: "life");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, 18), (Whose(game, it), Life(game)));
    }

    [Theory]
    [InlineData(2, true, true, 0, 1)]
    [InlineData(2, false, true, 1, 2)]
    [InlineData(2, false, false, 0, 2)]
    [InlineData(0, true, true, 1, 0)]
    public void Gravestorm_draws_unless_the_opponent_exiles_a_card_of_their_graveyard(int cards, bool theirs, bool mine, int drawn, int left)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        Play(game, "Gravestorm", "{B}{B}{B}");
        Times(cards, () => Grave(game, "Shock", P1));
        Grave(game, "Shock");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((drawn, left, 1), (Hand(game), game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count));
    }

    [Fact]
    public void Cheering_Crowd_pays_each_player_who_cheers_it_on()
    {
        var game = Start();
        var it = As(game, "Cheering Crowd", "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        int Made(PlayerId who) => game.Log.OfType<ManaAdded>().Where(x => x.Player == who && x.Color is null && x.Source == it).Sum(x => x.Amount);
        Count(game, it, "charge", 1);
        Turn(game, P1, Step.Main1);
        Assert.Equal((1, 2, 0), (Counters(game, it), Made(P1), Made(P0)));
        Go(game, Step.Main2);
        Wants(game, "", P1, yes: false);
        Turn(game, P0, Step.Main1);
        Assert.Equal((2, 2, 3), (Counters(game, it), Made(P1), Made(P0)));
        Turn(game, P1, Step.Main1);
        Assert.Equal((2, 2), (Counters(game, it), Made(P1)));
    }

    [Fact]
    public void Curse_of_Clinging_Webs_spins_a_spider_of_each_dead_creature_of_that_player()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Curse of Clinging Webs", "{2}{G}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, mine);
        Dies(game, Token(game, P1));
        Assert.Equal((Zone.Graveyard, 0), (In(game, mine), Tokens(game).Count));
        Dies(game, foe);
        Assert.Equal((Zone.Exile, "1/2 Green Creature Spider", true, 0), (In(game, foe), Made(game), Has(game, Tokens(game)[0].Id, "Reach"), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(3, "3/3 Blue Green Creature Fractal")]
    [InlineData(0, "")]
    public void Manifestation_Sage_makes_a_fractal_as_large_as_your_hand(int cards, string made)
    {
        var game = Start();
        Times(cards, () => Junk(game));
        Junk(game, P1);
        var it = As(game, "Manifestation Sage", "{G}{U}{U}{G}");
        Assert.Equal(("2/2", made), (PT(game, it), Made(game)));
        if (cards > 0) Assert.Equal(3, Counters(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("P1", 5, "20:15")]
    [InlineData("P1", 0, "20:20")]
    [InlineData("P0", 5, "15:20")]
    public void Hellhole_Rats_burn_a_player_for_the_card_they_discard(string who, int value, string lives)
    {
        var game = Start(new Do($"{who}|Dear"), new Do("Dear"));
        var player = who == "P1" ? P1 : P0;
        if (value > 0)
        {
            Held(game, Trick($"{{{value}}}", name: "Dear"), player);
            Held(game, Trick("{1}", name: "Cheap"), player);
        }
        var it = Play(game, "Hellhole Rats", "{2}{B}{R}");
        Assert.Equal(("2/2 Haste", lives, value > 0 ? "Cheap" : ""), (Is(game, it), Lives(game), HandOf(game, player)));
    }

    [Theory]
    [InlineData(false, "21:19")]
    [InlineData(true, "22:18")]
    public void Creeping_Bloodsucker_drains_what_it_deals(bool doubled, string lives)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Creeping Bloodsucker", "{1}{B}");
        if (doubled) Cast(game, "Curse of Bloodletting");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:20", "1/2"), (Lives(game), PT(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("LLL", 0)]
    [InlineData("WWW", 3)]
    [InlineData("WLW", 2)]
    public void Rakdos_flips_a_coin_for_every_creature_that_is_no_fiend(string coins, int left)
    {
        var game = Start();
        ObjectId[] bodies = [Mine(game), Foe(game), Foe(game)];
        ObjectId[] fiends = [Foe(game, type: "Imp"), Mine(game, type: "Devil"), Foe(game, type: "Demon")];
        Coins(game, coins);
        var it = Play(game, "Rakdos, the Showstopper", "{4}{B}{R}");
        Assert.Equal(("6/6 Flying,Trample", left, 3), (Is(game, it), bodies.Count(x => In(game, x) == Zone.Battlefield), fiends.Count(x => In(game, x) == Zone.Battlefield)));
    }

    [Theory]
    [InlineData("Jewel", "Rune", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("Jewel", "", "Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("", "", "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Druid_of_Purification_has_each_player_point_at_one_of_theirs(string mine, string theirs, string zones)
    {
        var game = Start(new Do(yes: mine != ""), new Do(yes: theirs != ""));
        ObjectId[] all = [Stone(game, P1, "Jewel"), Charm(game, P1, "Rune"), Stone(game, P1, "Third"), Stone(game, name: "Own")];
        Foe(game);
        AimOf(game, P0, mine);
        AimOf(game, P1, theirs);
        var it = Play(game, "Druid of Purification", "{3}{G}");
        Assert.Equal(("2/3", zones), (PT(game, it), Zones(game, all)));
        if (mine != "") Assert.Equal("Jewel,Rune,Third:1", Asked(game));
        if (theirs != "") Assert.Equal("Jewel,Rune,Third:1", Asked(game, P1));
    }

    [Theory]
    [InlineData("creature", "Ox", "Dear,Junk")]
    [InlineData("walker", "Walker", "Dear,Junk")]
    [InlineData("nothing", "Dear", "Junk")]
    public void Plaguecrafter_takes_a_creature_or_planeswalker_or_else_a_card(string what, string lost, string hand)
    {
        var game = Start(new Do("Mine"), new Do("Ox|Dear"));
        var mine = Mine(game);
        Junk(game, name: "Own");
        Stone(game, P1);
        foreach (var name in new[] { "Dear", "Junk" }) Junk(game, P1, name);
        if (what == "creature") Put(game, Creature("Ox"), P1);
        if (what != "nothing") Walker(game, owner: P1);
        Assert.Equal("3/2", PT(game, Play(game, "Plaguecrafter", "{2}{B}")));
        Assert.Equal((Zone.Graveyard, "Own", lost, hand), (In(game, mine), HandOf(game), GraveOf(game, P1), HandOf(game, P1)));
    }

    [Fact]
    public void Plaguecrafter_may_be_its_own_victim()
    {
        var game = Start(new Do("Plaguecrafter"));
        Junk(game);
        var mine = Mine(game);
        var it = Play(game, "Plaguecrafter", "{2}{B}");
        Assert.Equal(("Graveyard,Battlefield", "Junk"), (Zones(game, it, mine), HandOf(game)));
    }

    [Theory]
    [InlineData("Daemogoth Woe-Eater", 1, "22:20", 0)]
    [InlineData("Mine", 0, "20:20", 1)]
    [InlineData("destroyed", 0, "20:20", 1)]
    public void Daemogoth_Woe_Eater_pays_out_when_it_is_sacrificed(string fed, int drawn, string lives, int kept)
    {
        var game = Start(new Do(fed));
        var it = As(game, "Daemogoth Woe-Eater", "{1}{B}{G}{G}");
        Assert.Equal("7/6", PT(game, it));
        var mine = Mine(game);
        Junk(game, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, mine));
        if (fed == "destroyed") Smash(game, it);
        else Turn(game, P0, Step.Upkeep);
        Assert.Equal((fed == "Mine" ? "Battlefield,Graveyard" : "Graveyard,Battlefield", drawn, lives, kept), (Zones(game, it, mine), Hand(game), Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Fearless Swashbuckler+Cart", true)]
    [InlineData("Fearless Swashbuckler+Mine", false)]
    [InlineData("Cart+Mine", false)]
    [InlineData("Raft", true)]
    public void Fearless_Swashbuckler_draws_when_a_pirate_and_a_vehicle_attack(string raid, bool draws)
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Fearless Swashbuckler", "{1}{U}{R}");
        Put(game, Golem("Cart") with { Subtypes = ["Vehicle"] }, P0);
        Put(game, Golem("Raft") with { Subtypes = ["Vehicle", "Pirate"] }, P0);
        Mine(game);
        Assert.Equal(("3/3 Haste", "2/2 Haste"), (Is(game, it), Is(game, game.State.Battlefield.Single(x => x.Card.Name == "Cart").Id)));
        Times(2, () => Junk(game));
        Declare(game, [.. game.State.Battlefield.Where(x => raid.Split('+').Contains(x.Card.Name)).Select(x => x.Id)]);
        Assert.Equal(draws ? ("Forest,Forest,Forest", "Junk,Junk") : ("Junk,Junk", ""), (HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("Ghost", "{1}{B}", "Other", "Ox,Two")]
    [InlineData("Plain", "{1}{B}", "Other,Ox,Two", "")]
    [InlineData("Lava Spike", "{R}", "Ox,Two", "Other")]
    public void Infernal_Kirin_strips_a_hand_of_cards_of_the_spells_mana_value(string spell, string mana, string left, string gone)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Infernal Kirin", "{2}{B}{B}");
        Assert.Equal("3/3 Flying", Is(game, it));
        foreach (var card in new[] { Creature("Ox"), Trick("{2}", name: "Two"), Trick("{1}", name: "Other") }) Held(game, card, P1);
        As(game, spell == "Lava Spike" ? Named(spell) : Body(spell, type: spell == "Ghost" ? "Spirit" : "Rat", cost: mana), mana);
        Assert.Equal((left, gone, gone != ""), (HandOf(game, P1), GraveOf(game, P1), game.Log.OfType<Revealed>().Any()));
    }

    [Theory]
    [InlineData("A+B", 4, "C,Shock")]
    [InlineData("", 0, "A,B,C,Shock")]
    public void Mind_Maggots_eat_any_number_of_creature_cards(string wants, int counters, string left)
    {
        var game = Start();
        foreach (var name in "ABC") Held(game, Creature(name.ToString()));
        Held(game, "Shock");
        Held(game, Creature("Theirs"), P1);
        Aim(game, wants);
        var it = Play(game, "Mind Maggots", "{3}{B}");
        Assert.Equal((counters, left, $"{2 + counters}/{2 + counters}"), (Counters(game, it), HandOf(game), PT(game, it)));
        Assert.Equal("A,B,C:3", Asked(game));
    }

    [Theory]
    [InlineData("dies")]
    [InlineData("taken")]
    public void Spider_Woman_keeps_a_creature_tapped_for_as_long_as_you_control_her(string how)
    {
        var game = Start(new Do("Foe"));
        Turn(game, P1);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game);
        var it = As(game, "Spider-Woman, Secret Agent", "{3}{U}");
        Assert.Equal(("1/4", "TU", "Foe,Other:1"), (PT(game, it), Turned(game, foe, other), Asked(game)));
        Tire(game, other);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TU", Turned(game, foe, other));
        Cast(game, "Vitalize", P1);
        Assert.Equal("TU", Turned(game, foe, other));
        if (how == "dies") Dies(game, it);
        else Taken(game, it, P1);
        Assert.Equal("TU", Turned(game, foe, other));
        Cast(game, "Vitalize", P1);
        Assert.Equal("UU", Turned(game, foe, other));
    }

    [Fact]
    public void Kothophed_hoards_every_lost_permanent_that_another_player_owns()
    {
        var game = Start();
        var it = Play(game, "Kothophed, Soul Hoarder", "{4}{B}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var (foe, stone, taken, mine, lent) = (Foe(game), Stone(game, P1), Foe(game), Mine(game), Mine(game));
        Taken(game, taken, P0);
        Taken(game, lent, P1);
        game.MoveToZone(Foe(game), Zone.Exile);
        Dies(game, mine);
        Dies(game, lent);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Dies(game, foe);
        Dies(game, stone);
        Dies(game, taken);
        Assert.Equal((3, "17:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Vulture_rewards_each_flyer_that_hits_and_draws_one_card()
    {
        var game = Start();
        var it = Play(game, "Vulture, Feathered Fiend", "{2}{U}{U}");
        Assert.Equal("2/4 Flying", Is(game, it));
        ObjectId[] raid = [it, Mine(game, keywords: "Flying"), Mine(game), Mine(game, name: "Home", keywords: "Flying"), Mine(game, name: "Stopped", keywords: "Flying")];
        var wall = Foe(game, 0, 9, keywords: "Flying");
        Declare(game, raid[0], raid[1], raid[2], raid[4]);
        Blocks(game, (wall, raid[4]));
        Strike(game);
        Assert.Equal(("1,1,0,0,0", 1), (Counted(game, "+1/+1", raid), Hand(game)));
        Declare(game, raid[2]);
        Strike(game);
        Assert.Equal(("1,1,0,0,0", 1), (Counted(game, "+1/+1", raid), Hand(game)));
    }

    [Fact]
    public void Valgavoth_feeds_on_an_opponents_first_loss_in_each_of_their_turns()
    {
        var game = Start();
        var it = Play(game, "Valgavoth, Harrower of Souls", "{2}{B}{R}");
        Assert.Equal("4/4", PT(game, it));
        Assert.True(Has(game, it, "Flying"));
        Lose(game, 1, P1);
        Turn(game, P1);
        Lose(game, 1);
        Assert.Equal((0, 0), (Counters(game, it), Hand(game)));
        Lose(game, 2, P1);
        Lose(game, 1, P1);
        Assert.Equal((1, 1), (Counters(game, it), Hand(game)));
        Turn(game, P0);
        Turn(game, P1);
        Hit(game, it, P1, 1);
        Assert.Equal((2, 2), (Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Valgavoth_come_late_has_missed_the_first_loss()
    {
        var game = Start();
        Turn(game, P1);
        Lose(game, 1, P1);
        var it = Enter(game, "Valgavoth, Harrower of Souls");
        Lose(game, 1, P1);
        Assert.Equal((0, 0), (Counters(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, 18, Zone.Graveyard)]
    [InlineData(false, 20, Zone.Battlefield)]
    public void Valgavoth_is_warded_by_two_life(bool yes, int life, Zone zone)
    {
        var game = Start(null, new Do("Valgavoth, Harrower of Souls", yes: yes));
        var it = Put(game, "Valgavoth, Harrower of Souls");
        Cast(game, "Murder", P1);
        Assert.Equal((zone, life), (In(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Teferis_Puzzle_Box_trades_the_whole_hand_after_the_draw(int held)
    {
        var game = Start();
        Play(game, "Teferi's Puzzle Box", "{4}");
        Junk(game, name: "Own");
        Times(held, () => Junk(game, P1));
        Deck(game, "Ox:1 A:1 B:1 C:1 D:1 E:1", P1);
        Turn(game, P1, Step.Draw);
        Assert.Equal(held == 3 ? "A,B,C,D" : "A", HandOf(game, P1));
        Assert.Equal((held == 3 ? "Junk,Junk,Junk,Ox" : "Ox", 45, "Own"), (BottomOf(game, held + 1, P1), Library(game, P1), HandOf(game)));
        Turn(game, P0, Step.Draw);
        Assert.Equal("Forest,Forest", HandOf(game));
    }

    [Fact]
    public void Wiccan_exiles_a_card_to_play_until_your_next_end_step()
    {
        var game = Start();
        var it = Play(game, "Wiccan, Young Avenger", "{3}{R}");
        Assert.Equal("3/3", PT(game, it));
        var cards = Deck(game, "A:1:Instant Island B:1:Instant C:1:Instant");
        As(game, Creature("Ox"), "{1}{G}");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Turn(game, P0);
        Spell(game, "{1}");
        Spell(game, "{1}");
        Assert.Equal(("Exile,Exile,Library", true, true), (Zones(game, cards[0], cards[1], cards[2]), CanCast(game, cards[0]), CanPlayLand(game, cards[1])));
        Go(game, Step.Main2);
        Assert.True(CanCast(game, cards[0]));
        Go(game, Step.End);
        Assert.False(CanCast(game, cards[0]));
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.True(CanCast(game, cards[2]));
        Go(game, Step.End);
        Turn(game, P0);
        Assert.Equal((true, false), (CanCast(game, cards[2]), CanCast(game, cards[0])));
        Go(game, Step.End);
        Assert.False(CanCast(game, cards[2]));
    }

    [Theory]
    [InlineData("A:1:Instant")]
    [InlineData("Island")]
    public void Goblin_Researcher_learns_by_attacking(string top)
    {
        var game = Start();
        var card = Deck(game, top)[0];
        var it = Play(game, "Goblin Researcher", "{3}{R}");
        Assert.Equal(("3/3", Zone.Exile, false), (PT(game, it), In(game, card), CanCast(game, card)));
        var other = Put(game, "Goblin Researcher");
        Declare(game, other);
        Strike(game);
        Go(game, Step.Main2);
        Assert.False(CanCast(game, card));
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(top != "Island", CanCast(game, card));
        Strike(game);
        Go(game, Step.Main2);
        Assert.True(CanCast(game, card));
        Turn(game, P1);
        Assert.False(CanCast(game, card));
        Turn(game, P0, Step.Untap);
        Assert.False(CanCast(game, card));
        Declare(game, it);
        Strike(game);
        Dies(game, it);
        Go(game, Step.Main2);
        Assert.True(CanCast(game, card));
    }

    [Fact]
    public void Practiced_Scrollsmith_reads_a_spell_from_the_graveyard_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do("Dear"));
        var card = Grave(game, Trick("{1}", "Instant", "Dear"));
        Grave(game, Thing("Jewel", "{1}", "Artifact"));
        Grave(game, Creature("Ox"));
        Grave(game, "Forest");
        Grave(game, Trick("{1}", "Instant", "Theirs"), P1);
        Assert.False(For(game, Held(game, "Practiced Scrollsmith"), "{1}{R}{W}"));
        var it = As(game, "Practiced Scrollsmith", "{R}{W}{W}");
        Assert.Equal(("3/2 FirstStrike", Zone.Exile, "Dear,Jewel:1"), (Is(game, it), In(game, card), Asked(game)));
        Assert.Equal((true, false), (For(game, card, "{1}"), For(game, card, "")));
        Turn(game, P1);
        Assert.True(CanCast(game, card));
        Turn(game, P0, Step.Main1, Step.End);
        Assert.True(CanCast(game, card));
        Turn(game, P1);
        Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData("WLW", 2)]
    [InlineData("LLL", 0)]
    [InlineData("WWW", 3)]
    public void Goblin_Traprunner_flips_three_coins_for_goblins_that_join_the_attack(string coins, int made)
    {
        var game = Start();
        var it = Play(game, "Goblin Traprunner", "{3}{R}");
        Coins(game, coins);
        Declare(game, it);
        Assert.Equal(("4/2", made, made), (PT(game, it), Tokens(game).Count, Tokens(game).Count(x => x.Tapped && x.Attacking && Looks(game, x.Id) == "1/1 Red Creature Goblin")));
        Strike(game);
        Assert.Equal(16 - made, Life(game, P1));
    }

    [Theory]
    [InlineData("WWWL", "7/7")]
    [InlineData("LW", "4/4")]
    public void Crazed_Firecat_grows_for_each_flip_it_wins_in_a_row(string coins, string size)
    {
        var game = Start();
        Coins(game, coins);
        var it = Play(game, "Crazed Firecat", "{5}{R}{R}");
        Assert.Equal((size, coins == "LW" ? 0 : 3), (PT(game, it), Counters(game, it)));
    }

    [Fact]
    public void Patient_Rebuilding_draws_for_the_lands_an_opponent_mills()
    {
        var game = Start(new Do("P1"));
        Play(game, "Patient Rebuilding", "{3}{U}{U}");
        Grave(game, "Forest", P1);
        Deck(game, "Plains Ox:1 Swamp Plains Ox:1 Ox:1", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 0, "Forest,Ox,Plains,Swamp"), (Hand(game), Hand(game, P1), GraveOf(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 7), (Hand(game), game.State.Player(P1).Graveyard.Count));
    }

    [Theory]
    [InlineData(true, 5, "9/5")]
    [InlineData(true, 1, "5/5")]
    [InlineData(false, 6, "10/5")]
    public void Velukan_Dragon_rolls_for_its_fire_as_it_attacks_or_blocks(bool attacks, int roll, string size)
    {
        var game = Start();
        var it = Play(game, "Velukan Dragon", "{5}{R}{R}");
        Assert.Equal("5/5 Flying", Is(game, it));
        var foe = Foe(game);
        if (!attacks)
        {
            Turn(game, P1);
            Declare(game, foe);
        }
        Load(game, 6, roll);
        if (attacks) Declare(game, it);
        else Blocks(game, (it, foe));
        Assert.Equal(size, PT(game, it));
        Turn(game, attacks ? P1 : P0);
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Soulgorger_Orgg_holds_your_life_until_it_leaves()
    {
        var game = Start();
        var it = Play(game, "Soulgorger Orgg", "{3}{R}{R}");
        Assert.Equal(("6/6 Trample", "1:20"), (Is(game, it), Lives(game)));
        Gain(game, 3);
        var second = Enter(game, "Soulgorger Orgg");
        Assert.Equal("1:20", Lives(game));
        Dies(game, second);
        Assert.Equal("4:20", Lives(game));
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal("23:20", Lives(game));
    }

    [Theory]
    [InlineData("Junk+Junk", "Foe|Second", "2/2,2/2,4/4")]
    [InlineData("Junk+Junk", "Foe", "2/2,4/4,4/4")]
    [InlineData("", "Foe|Second", "4/4,4/4,4/4")]
    public void Miasma_Demon_sickens_as_many_creatures_as_cards_discarded(string thrown, string foes, string sizes)
    {
        var game = Start(new Do(foes, yes: thrown != ""));
        Times(3, () => Junk(game));
        ObjectId[] all = [Foe(game, 4, 4), Foe(game, 4, 4, "Second"), Foe(game, 4, 4, "Third")];
        Aim(game, thrown);
        var it = Play(game, "Miasma Demon", "{4}{B}{B}");
        Assert.Equal(("5/4 Flying", sizes), (Is(game, it), string.Join(",", all.Select(x => PT(game, x)))));
        Assert.Equal(thrown == "" ? 3 : 1, Hand(game));
        if (thrown != "") Assert.Equal("Foe,Miasma Demon,Second,Third:2", Asked(game));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, all[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Norin_lets_a_blocked_creature_slip_away_and_be_played_again_this_turn(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Norin, Swift Survivalist", "{R}");
        var (mine, free, foe) = (Mine(game), Mine(game, name: "Free"), Foe(game, 5, 5));
        Declare(game, mine, free);
        Blocks(game, (foe, mine));
        Assert.Equal((yes ? Zone.Exile : Zone.Battlefield, Zone.Battlefield), (In(game, mine), In(game, free)));
        Strike(game);
        Assert.Equal((yes ? Zone.Exile : Zone.Graveyard, 18), (In(game, mine), Life(game, P1)));
        Go(game, Step.Main2);
        Assert.Equal(yes, CanCast(game, mine));
        if (yes) Assert.False(For(game, mine, ""));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, mine));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(("", "2/1"), (Blocks(game, (it, foe)), PT(game, it)));
    }

    [Fact]
    public void Fear_of_Falling_grounds_a_defenders_creature_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Fear of Falling", "{3}{U}{U}");
        var foe = Foe(game, 3, 3, keywords: "Flying");
        Foe(game, name: "Second");
        Mine(game);
        Assert.Equal("4/4 Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal(("1/3", "Foe,Second:1"), (Is(game, foe), Asked(game)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("1/3", Is(game, foe));
        Cast(game, "Jump");
        Assert.Equal("1/3 Flying", Is(game, foe));
        Turn(game, P0);
        Assert.Equal("3/3 Flying", Is(game, foe));
    }

    [Theory]
    [InlineData("Worn")]
    [InlineData("Nyx Herald")]
    public void Nyx_Herald_favors_an_enchanted_or_enchantment_creature(string name)
    {
        var game = Start(new Do(name));
        var (worn, plain) = (Mine(game, name: "Worn"), Mine(game));
        var aura = Wear(game, "Pacifism", worn, P1);
        Wear(game, "Pacifism", Foe(game));
        Charm(game);
        var it = Play(game, "Nyx Herald", "{2}{G}");
        Go(game, Step.BeginCombat);
        Assert.Equal((name == "Worn" ? "3/3 Trample; 2/3; 2/2" : "2/2; 3/4 Trample; 2/2", "Nyx Herald,Worn:1"), (Is(game, worn, it, plain), Asked(game)));
        Dies(game, aura);
        if (name == "Worn") Assert.Equal("3/3 Trample", Is(game, worn));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2; 2/3; 2/2", Is(game, worn, it, plain));
    }

    [Theory]
    [InlineData("Mine|Foe", "4/1,1/5,2/9")]
    [InlineData("Inversion Behemoth", "1/4,5/1,9/2")]
    [InlineData("nobody", "1/4,5/1,2/9")]
    public void Inversion_Behemoth_switches_any_number_of_creatures(string wants, string sizes)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] all = [Mine(game, 1, 4), Foe(game, 5, 1)];
        Assert.False(For(game, Held(game, "Inversion Behemoth"), "{G}{G}{G}{G}"));
        all = [.. all, As(game, "Inversion Behemoth", "{2}{C}{C}")];
        Go(game, Step.BeginCombat);
        Assert.Equal((sizes, "Foe,Inversion Behemoth,Mine"), (string.Join(",", all.Select(x => PT(game, x))), Asked(game).Split(':')[0]));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("1/4,5/1,2/9", string.Join(",", all.Select(x => PT(game, x))));
    }

    [Theory]
    [InlineData(0, "TTTUU")]
    [InlineData(2, "TTTTU")]
    [InlineData(3, "UUTTU")]
    public void Mana_Web_taps_every_land_that_could_make_the_same_mana(int tapped, string left)
    {
        var game = Start();
        Play(game, "Mana Web", "{3}");
        ObjectId[] lands = [Put(game, "Forest", P1), Put(game, "Forest", P1), Put(game, "Tropical Island", P1), Put(game, "Island", P1), Put(game, "Plains", P1)];
        var mine = Put(game, "Forest");
        Turn(game, P1);
        game.TapsForManaByHand = [P1];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TapForMana>().First(x => x.Source == lands[tapped]), P1);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Tapped && x.Card.Types.Contains("Land")));
        Settle(game);
        Assert.Equal((left, "U", 1), (Turned(game, lands), Turned(game, mine), game.State.Player(P1).Pool.Total));
        Assert.Equal("G", Makes(game, mine, Color.Green));
        Settle(game);
        Assert.Equal(left, Turned(game, lands));
    }

    [Theory]
    [InlineData("Incubator", "3/3 Colorless Artifact Creature Phyrexian")]
    [InlineData("nobody", "Colorless Artifact Incubator")]
    public void Attentive_Skywarden_hatches_an_incubator_when_it_hits(string wants, string looks)
    {
        var game = Start(new Do(wants, few: true));
        Dies(game, Put(game, "Infected Defector"));
        var theirs = Put(game, "Infected Defector", P1);
        Dies(game, theirs);
        var egg = Tokens(game).Single().Id;
        var it = Play(game, "Attentive Skywarden", "{2}{W}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Hit(game, it, P1, 1, false);
        Assert.Equal("Colorless Artifact Incubator", Looks(game, egg));
        Declare(game, it);
        Strike(game);
        Assert.Equal((looks, "Colorless Artifact Incubator"), (Looks(game, egg), Looks(game, Tokens(game, P1).Single().Id)));
        Assert.Equal(egg, Assert.Single(Of(game).Asked.OfType<ChooseTargets>().Last().Candidates).Object);
    }

    [Theory]
    [InlineData("creature", false, 1, 20)]
    [InlineData("creature", true, 0, 17)]
    [InlineData("artifact", false, 1, 20)]
    [InlineData("lent", false, 1, 20)]
    [InlineData("mine", false, 0, 20)]
    public void Prince_of_Thralls_takes_what_an_opponent_loses_unless_they_pay_three_life(string what, bool pays, int taken, int life)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Prince of Thralls", "{4}{U}{B}{B}{R}");
        var id = what == "artifact" ? Stone(game, P1, "Prize") : what == "creature" ? Foe(game, name: "Prize") : Mine(game, name: "Prize");
        if (what == "lent") Taken(game, id, P1);
        Dies(game, id);
        Assert.Equal(("7/7", taken, life), (PT(game, it), On(game, "Prize"), Life(game, P1)));
        Assert.Equal(taken == 1 ? Zone.Battlefield : Zone.Graveyard, In(game, id));
    }

    [Theory]
    [InlineData(0, true, 2, 0)]
    [InlineData(0, false, 2, 2)]
    [InlineData(1, true, 2, 0)]
    [InlineData(1, true, 1, 1)]
    public void Strict_Proctor_taxes_every_ability_that_an_entry_triggers(int who, bool yes, int mana, int left)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        var it = Play(game, "Strict Proctor", "{1}{W}");
        Assert.Equal("1/3 Flying", Is(game, it));
        var player = new PlayerId(who);
        Pool(game, $"{{{mana}}}", player);
        Enter(game, "Elvish Visionary", player);
        Assert.Equal((left == 0 ? 1 : 0, left), (Hand(game, player), game.State.Player(player).Pool.Total));
        Put(game, "Soul Warden");
        Pool(game, "");
        Enter(game, "Ornithopter", P1);
        Assert.Equal(20, Life(game));
        Dies(game, Put(game, "Doomed Traveler"));
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(3, true, "20:20")]
    [InlineData(3, false, "20:17")]
    [InlineData(2, true, "20:17")]
    public void Seizures_hurt_who_controls_the_creature_that_taps_unless_they_pay(int lands, bool yes, string lives)
    {
        var game = Start(new Do("Foe"), new Do(yes: yes));
        var foe = Foe(game);
        Play(game, "Seizures", "{1}{B}");
        Lands(game, "Plains", lands, P1);
        Turn(game, P1);
        Assert.Equal("20:20", Lives(game));
        Declare(game, foe);
        Assert.Equal((lives, lives == "20:20" ? 3 : 0), (Lives(game), game.State.Battlefield.Count(x => x.Tapped && x.Id != foe)));
    }

    [Theory]
    [InlineData(true, true, "20:20", "Graveyard,Battlefield")]
    [InlineData(true, false, "20:15", "Battlefield,Battlefield")]
    [InlineData(false, true, "20:15", "Battlefield")]
    public void Demanding_Dragon_burns_an_opponent_who_feeds_it_no_creature(bool creatures, bool yes, string lives, string zones)
    {
        var game = Start(new Do("P1"), new Do("Small", yes: yes));
        ObjectId[] all = creatures ? [Foe(game, 1, 1, "Small"), Foe(game)] : [Stone(game, P1)];
        var it = Play(game, "Demanding Dragon", "{3}{R}{R}");
        Assert.Equal(("5/5 Flying", lives, zones), (Is(game, it), Lives(game), Zones(game, all)));
    }

    [Theory]
    [InlineData("mana", "20:20", 1, Zone.Battlefield)]
    [InlineData("life", "20:19", 0, Zone.Battlefield)]
    [InlineData("none", "20:20", 0, Zone.Graveyard)]
    public void Erosion_washes_a_land_away_unless_one_mana_or_life_is_paid(string how, string lives, int tapped, Zone zone)
    {
        var game = Start(new Do("Karakas"), new Do(yes: how != "none", says: how == "mana" ? "{1}" : "life"));
        var land = Put(game, "Karakas", P1);
        Tire(game, land);
        Play(game, "Erosion", "{U}{U}{U}");
        var other = Put(game, "Plains", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((lives, tapped, zone), (Lives(game), Turned(game, other) == "T" ? 1 : 0, In(game, land)));
    }

    [Theory]
    [InlineData("sacrifice", "20:20", 0, 0)]
    [InlineData("life", "20:17", 0, 1)]
    [InlineData("none", "20:20", 1, 1)]
    public void Indulgent_Tormentor_draws_unless_the_opponent_gives_a_creature_or_life(string how, string lives, int drawn, int left)
    {
        var game = Start(new Do("P1"), new Do(yes: how != "none", says: how));
        var it = Play(game, "Indulgent Tormentor", "{3}{B}{B}");
        Assert.Equal("5/3 Flying", Is(game, it));
        Foe(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, drawn, left), (Lives(game), Hand(game), On(game, "Foe", P1)));
    }

    [Theory]
    [InlineData(true, "Second", "Graveyard")]
    [InlineData(false, "", "Battlefield")]
    public void Ogre_Marauder_cannot_be_blocked_unless_a_creature_is_given(bool yes, string blocks, string zone)
    {
        var game = Start(null, new Do("Foe", yes: yes));
        var it = Play(game, "Ogre Marauder", "{1}{B}{B}");
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        Declare(game, it);
        Assert.Equal((blocks, zone, "3/1"), (Blocks(game, (second, it)), Zones(game, foe), PT(game, it)));
        Strike(game);
        if (yes) return;
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Wants(game, "Foe", P1);
        Declare(game, it);
        Assert.Equal("Second", Blocks(game, (second, it)));
    }

    [Theory]
    [InlineData(20, true, 18, 0)]
    [InlineData(20, false, 20, 1)]
    [InlineData(1, true, 1, 1)]
    public void Blood_Clock_takes_two_life_or_a_permanent_back_in_each_upkeep(int life, bool yes, int left, int returned)
    {
        var game = Start(new Do("Own"), new Do("Foe", yes: yes));
        var it = Play(game, "Blood Clock", "{4}");
        Foe(game);
        Stone(game, P1);
        Lose(game, 20 - life, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((left, returned, 20), (Life(game, P1), Hand(game, P1), Life(game)));
        if (returned == 1) Assert.Equal("Foe", HandOf(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("Big+Mine", true, "Battlefield,Graveyard,Graveyard,Battlefield")]
    [InlineData("Big+Mine", false, "Graveyard,Battlefield,Battlefield,Battlefield")]
    public void Phyrexian_Dreadnought_stays_only_for_twelve_power_of_creatures(string wants, bool yes, string zones)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] bodies = [Mine(game, 8, 8, "Big"), Mine(game, 4, 4), Mine(game, 1, 1, "Third")];
        Aim(game, wants);
        var it = Play(game, "Phyrexian Dreadnought", "{1}");
        Assert.Equal(zones, Zones(game, [it, .. bodies]));
        if (yes) Assert.Equal("12/12 Trample", Is(game, it));
    }

    [Fact]
    public void Phyrexian_Dreadnought_falls_with_its_own_twelve_power_where_the_rest_have_eleven()
    {
        var game = Start();
        ObjectId[] bodies = [Mine(game, 8, 8, "Big"), Mine(game, 3, 3)];
        Foe(game, 9, 9);
        Aim(game, "Phyrexian Dreadnought");
        var it = Play(game, "Phyrexian Dreadnought", "{1}");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, [it, .. bodies]));
        Assert.Equal(P0, game.Log.OfType<Sacrificed>().Single().Player);
    }

    [Theory]
    [InlineData("Front")]
    [InlineData("Back")]
    [InlineData("")]
    public void Ghostly_Keybearer_unlocks_the_locked_door_of_a_room(string open)
    {
        const string name = "Ticket Booth // Tunnel of Hate";
        var game = Start(new Do(name));
        var room = Put(game, name);
        Put(game, name, P1);
        if (open != "") game.Emit(new ChoiceRecorded(room, "Doors", open));
        var it = Play(game, "Ghostly Keybearer", "{3}{U}");
        Assert.Equal("3/3 Flying", Is(game, it));
        var before = Game.UnlockedDoorsOf(game.State.Object(room));
        Hit(game, it, P1, 1, false);
        Assert.Equal(before, Game.UnlockedDoorsOf(game.State.Object(room)));
        Declare(game, it);
        Strike(game);
        Assert.Equal(before + 1, Game.UnlockedDoorsOf(game.State.Object(room)));
        Assert.Contains($"{name}:1", Offers(game));
        Assert.Equal(open == "" ? 0 : 1, before);
    }

    [Theory]
    [InlineData("Mine", "UTTU")]
    [InlineData("Foe", "TUTU")]
    [InlineData("nobody", "TTTU")]
    public void Triceraton_Regenta_untaps_another_creature_as_it_attacks(string who, string turned)
    {
        var game = Start(new Do(who, few: true));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Third")];
        Tire(game, all);
        var it = Play(game, "Triceraton Regenta", "{2}{W}");
        Assert.Equal("2/3 Vigilance", Is(game, it));
        Declare(game, it);
        Assert.Equal((turned, "Foe,Mine,Third:1"), (Turned(game, [.. all, it]), Asked(game)));
    }

    [Fact]
    public void Captain_America_untaps_your_creatures_the_first_time_they_tap_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Captain America, Living Legend", "{1}{W}{U}");
        Assert.Equal("3/4 Vigilance", Is(game, it));
        var (mine, second, foe) = (Mine(game), Mine(game, name: "Second"), Foe(game));
        void Tap(ObjectId id)
        {
            Tire(game, id);
            Settle(game);
        }
        Declare(game, mine);
        Tap(second);
        Tap(foe);
        Assert.Equal("UUT", Turned(game, mine, second, foe));
        Tap(mine);
        Assert.Equal("TU", Turned(game, mine, second));
        Strike(game);
        Turn(game, P1);
        game.Emit(new Untapped(mine));
        Tap(mine);
        Assert.Equal("T", Turned(game, mine));
        game.Emit(new Untapped(mine));
        Turn(game, P0);
        Tap(mine);
        Assert.Equal("U", Turned(game, mine));
    }

    [Fact]
    public void Song_of_Blood_strengthens_every_attack_this_turn_by_the_creatures_milled()
    {
        var game = Start();
        var (mine, second) = (Mine(game), Mine(game, name: "Second"));
        Grave(game, Creature("Old"));
        Deck(game, "Ox:1 Golem:2:Artifact+Creature Rune:1:Instant Island Ox:1");
        var it = Play(game, "Song of Blood", "{1}{R}");
        Assert.Equal((Zone.Graveyard, 6, "2/2"), (In(game, it), game.P0().Graveyard.Count, PT(game, mine)));
        Declare(game, mine);
        Assert.Equal("4/2; 2/2", Is(game, mine, second));
        Strike(game);
        game.Emit(new Untapped(mine));
        Declare(game, mine, second);
        Assert.Equal("6/2; 4/2", Is(game, mine, second));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Declare(game, mine);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(0, "2/2 Trample")]
    [InlineData(1, "3/3 Trample")]
    [InlineData(3, "5/5 Trample")]
    public void Barreling_Attack_grows_a_creature_by_its_blockers(int blockers, string becomes)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        Play(game, "Barreling Attack", "{2}{R}{R}");
        Assert.Equal("2/2 Trample", Is(game, mine));
        Declare(game, mine);
        Blocks(game, [.. foes.Take(blockers).Select(x => (x, mine))]);
        Assert.Equal(becomes, Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Barreling_Attack_waits_for_its_own_creature_and_this_turn_only()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 0, 9));
        Cast(game, "Barreling Attack");
        Declare(game, other);
        Blocks(game, (foe, other));
        Assert.Equal("2/2; 2/2 Trample", Is(game, other, mine));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Crackdown_Construct_grows_with_each_ability_of_an_artifact_or_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Crackdown Construct", "{4}");
        ObjectId[] good = [Put(game, "Bonesplitter"), Put(game, "Prodigal Sorcerer")];
        ObjectId[] bad = [Put(game, "Mutavault"), Put(game, "Reassembling Skeleton", zone: Zone.Graveyard), Put(game, "Llanowar Elves")];
        Mine(game);
        Assert.Equal("2/2", PT(game, it));
        Use(game, good[0]);
        Assert.Equal("3/3", PT(game, it));
        Use(game, good[1]);
        Assert.Equal("4/4", PT(game, it));
        Use(game, bad[0], "becomes");
        Use(game, bad[1]);
        Makes(game, bad[2], Color.Green);
        Settle(game);
        Assert.Equal(("4/4", Zone.Battlefield), (PT(game, it), In(game, bad[1])));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal("4/4", PT(game, it));
        Use(game, bad[0], "becomes");
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Celeborn_scries_with_his_elves_and_grows_by_every_card_he_looks_at()
    {
        var game = Start();
        var it = Play(game, "Celeborn the Wise", "{3}{G}");
        var (elf, mine) = (Mine(game, type: "Elf"), Mine(game));
        Declare(game, mine);
        Assert.Equal(("", "3/3"), (Scried(game), PT(game, it)));
        Strike(game);
        Declare(game, it, elf);
        Assert.Equal(("1", "4/4"), (Scried(game), PT(game, it)));
        Strike(game);
        Go(game, Step.Main2);
        Cast(game, "Preordain");
        Assert.Equal(("1,2", "6/6"), (Scried(game), PT(game, it)));
        foreach (var x in game.P0().Library.Skip(1).ToList()) game.MoveToZone(x, Zone.Exile, P0);
        Cast(game, "Preordain");
        Assert.Equal("7/7", PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Sweet-Gum Recluse|Small|Foe", "3,3,3,0")]
    [InlineData("Small", "0,3,0,0")]
    [InlineData("nobody", "0,0,0,0")]
    public void Sweet_Gum_Recluse_feeds_any_number_of_creatures_that_came_this_turn(string wants, string counters)
    {
        var game = Start(new Do(wants, few: true));
        var old = Mine(game);
        Turn(game, P1);
        Turn(game, P0);
        var foe = Foe(game);
        var cards = Deck(game, "Island Large:7 Small:1 Next:1");
        var it = Play(game, "Sweet-Gum Recluse", "{4}{G}{G}");
        Assert.Equal((counters, "Library,Library,Battlefield,Library"), (Counted(game, "+1/+1", it, cards[2], foe, old), Zones(game, cards)));
        Assert.Equal((true, "Foe,Small,Sweet-Gum Recluse"), (Has(game, it, "Reach"), Asked(game).Split(':')[0]));
        Turn(game, P1);
        Assert.True(CanCast(game, Held(game, "Sweet-Gum Recluse")));
    }

    [Fact]
    public void Thran_Vigil_counts_one_departure_from_your_graveyard_in_your_turn()
    {
        var game = Start(new Do("P0|Mine"));
        Play(game, "Thran Vigil", "{1}{B}");
        var mine = Mine(game);
        Foe(game);
        Mine(game, name: "Second");
        void Leaves(ObjectId id)
        {
            game.MoveToZone(id, Zone.Hand);
            Settle(game);
        }
        Leaves(Grave(game, "Shock"));
        Leaves(Grave(game, Creature("Ox"), P1));
        Assert.Equal(0, Counters(game, mine));
        Grave(game, Creature("Ox"));
        Grave(game, Thing("Jewel", "{1}", "Artifact"));
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((1, 0, "Mine,Second:1"), (Counters(game, mine), game.P0().Graveyard.Count, Asked(game)));
        Leaves(Grave(game, Thing("Jewel", "{1}", "Artifact")));
        Assert.Equal(2, Counters(game, mine));
        Turn(game, P1);
        Leaves(Grave(game, Creature("Ox")));
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Three_Tree_Scribe_writes_down_each_creature_that_leaves_alive()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Three Tree Scribe", "{1}{G}");
        Assert.Equal("2/3", PT(game, it));
        var mine = Mine(game);
        void Leaves(ObjectId id, Zone to)
        {
            game.MoveToZone(id, to);
            Settle(game);
        }
        Dies(game, Mine(game, name: "Dead"));
        Leaves(Foe(game), Zone.Hand);
        Leaves(Stone(game), Zone.Hand);
        Assert.Equal(0, Counters(game, mine));
        Leaves(Mine(game, name: "Gone"), Zone.Hand);
        Leaves(Mine(game, name: "Gone"), Zone.Exile);
        Assert.Equal((2, "Mine,Three Tree Scribe:1"), (Counters(game, mine), Asked(game)));
        Mine(game, name: "Gone");
        Wants(game, "Mine");
        Cast(game, "Aetherize");
        Assert.Equal(2, Counters(game, mine));
        Leaves(it, Zone.Hand);
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Three_Tree_Scribe_leaving_with_another_writes_down_both()
    {
        var game = Start(new Do("Mine"));
        ObjectId[] raid = [Put(game, "Three Tree Scribe"), Mine(game, name: "Gone")];
        var mine = Mine(game);
        Declare(game, raid);
        Cast(game, "Aetherize");
        Assert.Equal(("Hand,Hand", 2), (Zones(game, raid), Counters(game, mine)));
    }

    [Theory]
    [InlineData(2, false, 5)]
    [InlineData(2, true, 0)]
    [InlineData(1, false, 0)]
    public void Horn_of_the_Mark_sounds_when_two_attack_a_player_but_not_a_planeswalker(int count, bool walker, int looked)
    {
        var game = Start(new Do("Ox"));
        Play(game, "Horn of the Mark", "{2}");
        Deck(game, "Ox:1 Island Island Island Island");
        ObjectId[] raid = [Mine(game), Mine(game)];
        if (walker) Of(game).At = Walker(game, owner: P1);
        Assert.Equal(count, Declare(game, [.. raid.Take(count)]).Split(',').Length);
        Assert.Equal(looked > 0 ? "Ox" : "", HandOf(game));
    }

    [Fact]
    public void Armory_Automaton_gone_leaves_the_equipment_where_it_was()
    {
        var game = Start(new Do("Bonesplitter"));
        var mine = Mine(game);
        var gear = Wear(game, "Bonesplitter", mine);
        var it = Put(game, "Armory Automaton");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(("Mine", "4/2"), (Worn(game, gear), PT(game, mine)));
    }

    [Fact]
    public void Cloudstone_Curio_remembers_the_types_of_one_that_left_meanwhile()
    {
        var game = Start(new Do("Ox"));
        var ox = Put(game, Creature("Ox"), P0);
        Charm(game);
        Put(game, "Cloudstone Curio");
        Settle(game);
        var brief = Put(game, Creature("Brief"), P0);
        game.CheckStateAndTriggers();
        game.MoveToZone(brief, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, ox));
    }

    [Fact]
    public void Karmic_Justice_answers_an_ability_and_every_permanent_of_a_sweep()
    {
        var game = Start(new Do("Foe|Second|Third"), new Do("Stone"));
        Put(game, "Karmic Justice");
        Stone(game);
        Charm(game);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Second"), Foe(game, name: "Third")];
        Use(game, Put(game, "Qasali Pridemage", P1), "destroy", P1);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, foes));
        Turn(game, P1);
        Aim(game, "Second", "Third");
        Cast(game, "Tranquility", P1);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, foes));
    }

    [Fact]
    public void Conjured_Currency_does_nothing_once_the_target_is_yours()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Conjured Currency");
        var foe = Foe(game);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        game.Emit(new ControlChanged(foe, P0));
        Settle(game);
        Assert.Equal((P0, P0), (Whose(game, it), Whose(game, foe)));
    }

    [Fact]
    public void Overabundance_adds_one_of_either_type_for_a_land_that_makes_two()
    {
        var game = Start(new Do(says: "Blue"));
        Put(game, "Overabundance");
        var land = Put(game, "Simic Growth Chamber");
        Settle(game);
        game.Emit(new Untapped(land));
        if (In(game, land) != Zone.Battlefield) game.MoveToZone(land, Zone.Battlefield);
        game.Emit(new Untapped(land));
        var made = Makes(game, land, Color.Green) ?? Makes(game, land);
        Assert.Contains(made, new[] { "UGG", "UUG" });
        Assert.Equal("19:20", Lives(game));
    }

    [Fact]
    public void Fallers_Faithful_pays_for_an_indestructible_creature_too()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, keywords: "Indestructible");
        Cast(game, "Faller's Faithful");
        Assert.Equal((Zone.Battlefield, 2), (In(game, foe), Hand(game, P1)));
    }

    [Fact]
    public void Blade_of_the_Bloodchief_gone_meanwhile_still_feeds_its_last_bearer()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Wear(game, "Blade of the Bloodchief", mine);
        game.MoveToZone(Foe(game), Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(1, Counters(game, mine));
    }

    [Theory]
    [InlineData("{3}{R}", 20)]
    [InlineData("{R}", 17)]
    public void Ice_Cave_asks_for_the_x_that_was_chosen(string theirs, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, "Ice Cave");
        Pool(game, theirs, P1);
        As(game, "Blaze", "{3}{R}");
        Assert.Equal((life, life == 20 ? 0 : 1), (Life(game, P1), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Temporal_Extortion_lets_both_players_pay()
    {
        var game = Start();
        Cast(game, "Temporal Extortion");
        Assert.Equal(("10:10", 0), (Lives(game), game.ExtraTurns.Count));
    }

    [Fact]
    public void Ripples_of_Undeath_need_three_life()
    {
        var game = Start();
        Put(game, "Ripples of Undeath");
        Lands(game, "Swamp", 1);
        Lose(game, 18);
        Turn(game, P0, Step.Main1);
        Assert.Equal((2, 0, 3), (Life(game), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Furious_Forebear_stays_when_it_dies_together_with_the_other()
    {
        var game = Start();
        var it = Put(game, "Furious Forebear");
        Mine(game);
        Cast(game, "Pyroclasm");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Sigil_of_the_New_Dawn_destroyed_with_a_creature_still_offers_it()
    {
        var game = Start();
        Put(game, "Sigil of the New Dawn");
        var mine = Mine(game);
        Cast(game, "Akroma's Vengeance", settle: false);
        Pool(game, "{1}{W}");
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Fact]
    public void Bramble_Sovereign_copies_one_that_died_meanwhile()
    {
        var game = Start();
        Enter(game, "Bramble Sovereign");
        var brief = Put(game, Creature("Ox", 3, 3), P0);
        game.CheckStateAndTriggers();
        game.MoveToZone(brief, Zone.Graveyard);
        Pool(game, "{1}{G}");
        Settle(game);
        Assert.Equal("3/3 Green Creature Bear", Made(game));
    }

    [Fact]
    public void Urzas_Miter_pays_for_itself()
    {
        var game = Start();
        var it = Put(game, "Urza's Miter");
        Pool(game, "{3}");
        Smash(game, it);
        Assert.Equal((1, 0), (Hand(game), game.P0().Pool.Total));
    }

    [Fact]
    public void Auriok_Survivors_gone_leave_the_equipment_unattached()
    {
        var game = Start(new Do("Bonesplitter"));
        var gear = Grave(game, "Bonesplitter");
        var it = Put(game, "Auriok Survivors");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "none"), (In(game, gear), Worn(game, gear)));
    }

    [Fact]
    public void Infernal_Kirin_counts_the_x_of_an_arcane_spell()
    {
        var game = Start(new Do("P1"));
        Put(game, "Infernal Kirin");
        Held(game, Trick("{4}", name: "Four"), P1);
        Held(game, Trick("{2}", name: "Two"), P1);
        As(game, "Shining Shoal", "{2}{W}{W}");
        Assert.Equal("Two", HandOf(game, P1));
    }

    [Fact]
    public void Kothophed_counts_an_opponents_tokens()
    {
        var game = Start();
        Put(game, "Kothophed, Soul Hoarder");
        Dies(game, Token(game, P1));
        Dies(game, Token(game));
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Attentive_Skywarden_hatches_an_incubator_when_it_hits_a_battle()
    {
        var game = Start();
        Dies(game, Put(game, "Infected Defector"));
        var it = Put(game, "Attentive Skywarden");
        var battle = Put(game, Thing("Siege", "{3}", "Battle"), P0);
        Count(game, battle, "defense", 5);
        Settle(game);
        game.DealDamage(it, TargetRef.Of(battle), 2, true);
        Settle(game);
        Assert.Equal(3, Counters(game, battle, "defense"));
        Assert.Equal("3/3 Colorless Artifact Creature Phyrexian", Made(game));
    }

    [Fact]
    public void Prince_of_Thralls_asks_even_for_a_token_that_is_gone()
    {
        var game = Start();
        Put(game, "Prince of Thralls");
        Dies(game, Token(game, P1));
        Assert.Equal((17, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Strict_Proctor_taxes_its_own_entry()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Soul Warden");
        Enter(game, "Strict Proctor");
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Invisible_Woman_counts_a_hero_that_enters_with_counters()
    {
        var game = Start();
        Put(game, "Invisible Woman, Sue Storm");
        Put(game, "Master Biomancer");
        As(game, Body("Recruit", type: "Hero"), "{1}{G}");
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Soulgorger_Orgg_gives_nothing_when_it_left_before_it_took_any()
    {
        var game = Start();
        var it = Put(game, "Soulgorger Orgg");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Hand);
        game.CheckStateAndTriggers();
        Settle(game);
        Assert.Equal(1, Life(game));
    }

    [Fact]
    public void Moonstone_keeps_a_card_discarded_in_an_opponents_turn_for_your_next()
    {
        var game = Start();
        Put(game, "Moonstone, Harsh Mistress");
        Turn(game, P1);
        var card = Held(game, Trick("{1}", "Instant"));
        game.Discard(P0, card);
        Settle(game);
        Assert.True(CanCast(game, card));
        Turn(game, P0);
        Assert.True(CanCast(game, card));
        Turn(game, P1);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Norin_lets_you_play_a_borrowed_creature_that_slipped_away()
    {
        var game = Start();
        Put(game, "Norin, Swift Survivalist");
        var (lent, foe) = (Foe(game, name: "Lent"), Foe(game));
        Taken(game, lent, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, lent);
        Blocks(game, (foe, lent));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, true, false), (In(game, lent), CanCast(game, lent), CanCast(game, lent, P1)));
    }

    [Fact]
    public void Indulgent_Tormentor_offers_no_choice_that_cannot_be_made()
    {
        var game = Start(new Do("P1"));
        Put(game, "Indulgent Tormentor");
        Lose(game, 18, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, "20:2"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Captain_America_knows_what_tapped_before_he_came()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, name: "Second"), Mine(game, name: "Third")];
        Tire(game, all[0]);
        game.Emit(new Untapped(all[0]));
        Enter(game, "Captain America, Living Legend");
        Tire(game, all);
        Settle(game);
        Assert.Equal("TUU", Turned(game, all));
    }

    [Fact]
    public void Grip_of_Chaos_moves_an_aura_too()
    {
        string On(int chance)
        {
            var game = Start(new Do("Foe"));
            Foe(game);
            Mine(game);
            Play(game, "Grip of Chaos", "{4}{R}{R}");
            Times(chance, () => game.Rng.Next());
            return Worn(game, Cast(game, "Pacifism"));
        }
        Assert.Equal("Foe,Mine", string.Join(",", Enumerable.Range(0, 20).Select(On).Distinct().Order()));
    }

    [Fact]
    public void Iron_Mans_copy_keeps_the_x()
    {
        var game = Start();
        Put(game, "Iron Man, Bleeding Edge");
        As(game, "Walking Ballista", "{4}");
        Assert.Equal("2,2", string.Join(",", game.State.Battlefield.Where(x => x.Card.Name == "Walking Ballista").Select(x => Counters(game, x.Id))));
    }

    [Fact]
    public void Avatar_Roku_adds_six_however_many_attack()
    {
        var game = Start();
        var it = Put(game, "Avatar Roku, Firebender");
        Declare(game, it, Mine(game));
        Assert.Equal("RRRRRR", Pooled(game));
    }

    [Fact]
    public void Teferis_Puzzle_Box_lets_a_player_order_what_goes_under()
    {
        var game = Start(new Do("B|A|Forest"));
        Put(game, "Teferi's Puzzle Box");
        foreach (var name in new[] { "A", "B" }) Junk(game, name: name);
        Turn(game, P0, Step.Draw);
        var under = Names(game, game.P0().Library.TakeLast(3));
        Assert.Equal("A,B,Forest", string.Join(",", under.Split(',').Order()));
        Assert.Contains(Of(game).Asked, x => x is not ChooseAction && x.Prompt.Contains("bottom", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Prince_of_Thralls_has_each_lost_permanent_paid_for()
    {
        var game = Start(null, new Do());
        Put(game, "Prince of Thralls");
        Times(2, () => Foe(game, 1, 1));
        Of(game, P1).Yes.Enqueue(true);
        Of(game, P1).Yes.Enqueue(false);
        Cast(game, "Pyroclasm");
        Assert.Equal((17, 1), (Life(game, P1), On(game, "Foe")));
    }

    [Fact]
    public void Attack_in_the_Box_that_left_and_came_back_is_not_sacrificed()
    {
        var game = Start();
        var it = Put(game, "Attack-in-the-Box");
        Declare(game, it);
        Strike(game);
        game.MoveToZone(it, Zone.Exile);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Strict_Proctor_taxes_each_ability_by_itself()
    {
        var game = Start();
        Put(game, "Strict Proctor");
        Times(2, () => Put(game, "Soul Warden"));
        Settle(game);
        Pool(game, "{2}");
        Come(game, Creature("Ox"));
        Assert.Equal((21, 0), (Life(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("food", 3, 0)]
    [InlineData("cards", 0, 1)]
    public void Treetop_Sentries_choose_how_to_forage(string how, int cards, int food)
    {
        var game = Start(new Do(no: how == "food" ? null : "sacrifice a Food"));
        Times(3, () => Grave(game, "Shock"));
        var snack = Put(game, Thing("Snack", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
        Enter(game, "Treetop Sentries");
        Assert.Equal((1, cards, food), (Hand(game), game.P0().Graveyard.Count(x => x != snack), On(game, "Snack")));
    }

    [Theory]
    [InlineData(3, Zone.Battlefield, "3/5")]
    [InlineData(0, Zone.Graveyard, "3/3")]
    public void Brine_Hag_shrinks_an_attacker_it_blocked_if_that_lives(int counters, Zone zone, string size)
    {
        var game = Start();
        var it = Put(game, "Brine Hag");
        var foe = Foe(game, 3, 3);
        Count(game, foe, "+1/+1", counters);
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Strike(game);
        Assert.Equal((Zone.Graveyard, zone, size), (In(game, it), In(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Druid_of_Purification_kills_what_both_chose_once_and_spares_your_own()
    {
        var game = Start(new Do("Jewel"), new Do("Jewel"));
        ObjectId[] all = [Stone(game, P1, "Jewel"), Charm(game, P1, "Rune"), Stone(game)];
        Enter(game, "Druid of Purification");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, all));
        Assert.DoesNotContain("Stone", string.Join(",", Offers(game, P1)));
    }

    [Theory]
    [InlineData("Argothian Wurm", "{3}{G}")]
    [InlineData("Browbeat", "{2}{R}")]
    public void Any_player_may_still_do_it_after_another_has(string card, string mana)
    {
        var game = Start();
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Plains", P1)];
        Tire(game, lands);
        var it = Play(game, card, mana);
        if (card == "Browbeat") Assert.Equal(("15:15", 0), (Lives(game), Hand(game)));
        else Assert.Equal(("Graveyard,Graveyard", it), (Zones(game, lands), game.P0().Library[0]));
    }
}
