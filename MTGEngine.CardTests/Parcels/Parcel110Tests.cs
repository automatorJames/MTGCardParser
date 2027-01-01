using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 110: instants and sorceries whose lines have a shape no test had shown.</summary>
public sealed class Parcel110Tests : CardPlay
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

        public Queue<int> Numbers { get; } = [];

        /// <summary>Which option is taken where the words don't say.</summary>
        public int? Option { get; set; }

        /// <summary>Who attacks in each combat of a turn that the engine plays.</summary>
        public Queue<string> Raids { get; } = [];

        /// <summary>The card name given where one is to be chosen.</summary>
        public string Named { get; set; }

        /// <summary>What to do with priority in a turn that the engine plays; null passes.</summary>
        public Func<GameState, ChooseAction, LegalAction> Plan { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            switch (decision)
            {
                case ChooseAction act when Plan is not null:
                    return DecisionResponse.Choose(Math.Max(0, Plan(state, act) is { } wanted ? act.Options.IndexOf(wanted) : act.Options.FindIndex(x => x is PassPriority)));
                case ChooseOne { AnyName: not null } when Named is not null:
                    return new DecisionResponse(Text: Named);
                case ChooseOne one when Words.Count > 0 && one.Options.FindIndex(x => x.Contains(Words.Peek(), StringComparison.OrdinalIgnoreCase)) is >= 0 and var at:
                    Words.Dequeue();
                    return DecisionResponse.Choose(at);
                case ChooseOne when Option is { } index:
                    return DecisionResponse.Choose(index);
                case ChooseAttackers raid when Raids.Count > 0:
                    var names = Raids.Dequeue().Split('+');
                    return DecisionResponse.Of(raid.Candidates.Where(x => names.Contains(state.Object(x).Card.Name)));
                case YesNo when Yes.Count > 0:
                    return new DecisionResponse(Yes: Yes.Dequeue());
                case ChooseNumber when Numbers.Count > 0:
                    return new DecisionResponse(Number: Numbers.Dequeue());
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

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static string Alive(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static void Lose(Game game, int life, PlayerId? who = null) => Gain(game, -life, who);

    static void LandFrom(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        Settle(game);
    }

    [Fact]
    public void Electroduplicate_copies_a_creature_for_the_turn_and_again_by_flashback()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 3, 3, keywords: "Flying");
        Count(game, mine, "+1/+1", 1);
        Foe(game);
        var it = Play(game, "Electroduplicate", "{2}{R}");
        Assert.Equal("Mine", Offer(game));
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3 Flying,Haste", "4/4 Flying", Zone.Graveyard), (Is(game, token), Is(game, mine), In(game, it)));
        Assert.Equal("Mine", Declare(game, token));
        Go(game, Step.End);
        Assert.Equal(("Mine", 0), (Alive(game), Tokens(game).Count));
        Go(game, Step.Main1);
        foreach (var less in TooLittle("{2}{R}{R}")) Assert.False(For(game, it, less, "with flashback"));
        As(game, it, "{2}{R}{R}", "with flashback");
        Assert.Equal((Zone.Exile, 1), (In(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(3, 3, 2)]
    public void Eiganjo_Uprising_raises_Samurai_for_you_and_one_less_for_them(int x, int yours, int theirs)
    {
        var game = Start();
        As(game, "Eiganjo Uprising", $"{{{x}}}{{R}}{{W}}");
        Assert.Equal((yours, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game), t => Assert.Equal(("2/2 White Creature Samurai", "2/2 Haste,Menace,Vigilance"), (Looks(game, t.Id), Is(game, t.Id))));
        Assert.All(Tokens(game, P1), t => Assert.Equal(("2/2 White Creature Samurai", "2/2 Vigilance"), (Looks(game, t.Id), Is(game, t.Id))));
        Turn(game, P1);
        Assert.All(Tokens(game), t => Assert.Equal("2/2 Vigilance", Is(game, t.Id)));
    }

    [Fact]
    public void Undying_Flames_burns_for_the_card_it_finds_and_again_each_upkeep()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game, 1, 6);
        Deck(game, "Forest Ox:5 Forest Elk:3 Gnu:4");
        var it = Play(game, "Undying Flames", "{4}{R}{R}");
        Assert.Equal(("20:15", "Forest,Ox", "Forest,Elk", Zone.Graveyard), (Lives(game), ExileOf(game), TopOf(game, 2), In(game, it)));
        Assert.False(CanCast(game, Held(game, "Shock")));
        Assert.True(CanCast(game, Held(game, "Shock", P1), P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:15", "Forest,Ox"), (Lives(game), ExileOf(game)));
        Wants(game, "Foe");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("20:15", 3, "Elk,Forest,Forest,Ox"), (Lives(game), Damage(game, foe), ExileOf(game)));
        Go(game, Step.Main1);
        Assert.False(CanCast(game, Held(game, "Shock")));
        Wants(game, "P1");
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:11", Lives(game));
    }

    [Theory]
    [InlineData(false, "7/7")]
    [InlineData(true, "3/3")]
    public void Flesh_exiles_a_creature_card_for_as_many_counters_as_its_power(bool gone, string size)
    {
        var game = Start(new Do("Dead|Mine"));
        var mine = Mine(game, 3, 3);
        var other = Mine(game, 1, 1, "Other");
        var dead = Grave(game, Body("Dead", 4, 1), P1);
        Grave(game, Trick(), P1);
        var it = Play(game, "Flesh // Blood", "{3}{B}{G}", settle: false);
        Assert.Equal("Mine,Other", Offer(game));
        if (gone) game.MoveToZone(dead, Zone.Hand, P1);
        Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Exile, size, "1/1", Zone.Graveyard), (In(game, dead), PT(game, mine), PT(game, other), In(game, it)));
    }

    [Theory]
    [InlineData("P1", "20:17", 0)]
    [InlineData("Foe", "20:20", 3)]
    public void Blood_has_your_creature_deal_its_power_to_any_target(string target, string lives, int damage)
    {
        var game = Start();
        var mine = Mine(game, 2, 2);
        var foe = Foe(game, 5, 5);
        Aim(game, "Mine", target);
        Half(game, "Flesh // Blood", "{R}{G}", Game.BackFaceCast, settle: false);
        Assert.Equal("Mine", Name(game.State, Of(game).Asked.OfType<ChooseTargets>().First().Candidates.Single()));
        Count(game, mine, "+1/+1", 1);
        Assert.Equal((lives, damage, 0), (Lives(game), Damage(game, foe), Damage(game, mine)));
    }

    [Fact]
    public void Flesh_and_Blood_fused_strengthen_the_creature_and_then_let_it_strike()
    {
        var game = Start();
        var mine = Mine(game, 2, 2);
        Foe(game);
        Grave(game, Body("Dead", 4, 1));
        Aim(game, "Dead", "Mine", "Mine", "P1");
        Half(game, "Flesh // Blood", "{3}{B}{G}{R}{G}", Game.FusedCast);
        Assert.Equal(("6/6", "20:14"), (PT(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData(true, 57, 40)]
    [InlineData(false, 20, 40)]
    public void Madcap_Experiment_hurts_for_each_card_up_to_the_artifact(bool artifact, int life, int library)
    {
        var game = Start();
        Gain(game, 40);
        if (artifact) Deck(game, "Ox:3 Forest Gem:4:Artifact Elk:2");
        Play(game, "Madcap Experiment", "{3}{R}");
        Assert.Equal((life, 20, artifact ? "Gem" : "", artifact ? 43 : library), (Life(game), Life(game, P1), Alive(game), Library(game)));
        if (artifact) Assert.Equal(("Elk", "Forest,Ox"), (TopOf(game, 1), BottomOf(game, 2)));
    }

    [Theory]
    [InlineData(false, 19, 5)]
    [InlineData(true, 14, 0)]
    public void Simulacrum_turns_this_turns_damage_onto_your_creature(bool gone, int life, int damage)
    {
        var game = Start();
        var foe = Foe(game, 3, 3);
        Hit(game, foe, P0, 4);
        Turn(game, P0);
        Gain(game, 4);
        var mine = Mine(game, 6, 6);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 2, combat: false);
        Hit(game, mine, P1, 4);
        Lose(game, 1);
        Play(game, "Simulacrum", "{1}{B}", settle: false);
        Assert.Equal("Mine", Offer(game));
        if (gone) game.MoveToZone(mine, Zone.Hand, P0);
        Settle(game);
        Assert.Equal((life, 16, 0), (Life(game), Life(game, P1), Damage(game, foe)));
        if (!gone) Assert.Equal(damage, Damage(game, mine));
    }

    [Theory]
    [InlineData("", 2, 4)]
    [InlineData("Mine", 0, 4)]
    [InlineData("Foe", 2, 0)]
    public void Reckless_Rage_hurts_theirs_and_yours(string gone, int mines, int foes)
    {
        var game = Start();
        var it = Held(game, "Reckless Rage");
        var foe = Foe(game, 5, 5);
        Assert.False(For(game, it, "{R}"));
        var mine = Mine(game, 5, 5);
        As(game, it, "{R}", settle: false);
        if (gone != "") game.MoveToZone(gone == "Mine" ? mine : foe, Zone.Exile, P0);
        Settle(game);
        Assert.Equal((mines, foes), (gone == "Mine" ? 0 : Damage(game, mine), gone == "Foe" ? 0 : Damage(game, foe)));
    }

    [Fact]
    public void Ember_Gale_singes_white_and_blue_and_none_can_block()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game, 3, 3);
        var pale = Mine(game, 2, 2, "Pale", cost: "{W}");
        ObjectId[] theirs = [Foe(game, 1, 3, "White", cost: "{W}"), Foe(game, 1, 3, "Blue", cost: "{U}"), Foe(game, 1, 3, "Both", cost: "{W}{U}"), Foe(game, 1, 3, "Green")];
        Play(game, "Ember Gale", "{3}{R}");
        Assert.Equal(("1,1,1,0", 0), (string.Join(",", theirs.Select(x => Damage(game, x))), Damage(game, pale)));
        var late = Foe(game, 1, 1, "Late");
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (theirs[3], mine), (late, mine)));
        Strike(game);
        Turn(game, P1);
        Fresh(game, P0);
        Declare(game, mine);
        Assert.Equal("Green", Blocks(game, (theirs[3], mine)));
    }

    [Fact]
    public void Crushing_Pain_finds_only_a_creature_already_hurt_this_turn()
    {
        var game = Start();
        var foe = Foe(game, 7, 7);
        var other = Foe(game, 7, 7, "Other");
        Hit(game, foe, other, 1);
        Turn(game, P0);
        var it = Held(game, "Crushing Pain");
        Assert.False(For(game, it, "{1}{R}"));
        Hit(game, other, foe, 1);
        As(game, it, "{1}{R}");
        Assert.Equal(("Foe", 0, Zone.Graveyard), (Offer(game), Damage(game, other), In(game, foe)));
    }

    [Theory]
    [InlineData("9", 9, 4)]
    [InlineData("4", 4, 9)]
    public void Reckless_Endeavor_burns_with_one_die_and_pays_with_the_other(string says, int damage, int treasures)
    {
        var game = Start(new Do(says: says));
        var (mine, foe) = (Mine(game, 12, 12), Foe(game, 12, 12));
        var it = Held(game, "Reckless Endeavor");
        Load(game, 12, 9, 4);
        As(game, it, "{5}{R}{R}");
        Assert.Equal((damage, damage, treasures, 0, "20:20"), (Damage(game, mine), Damage(game, foe), Tokens(game).Count, Tokens(game, P1).Count, Lives(game)));
        Assert.All(Tokens(game), x => Assert.Equal("Colorless Artifact Treasure", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(false, "{6}{R}", "Foe|P1", 3, 17)]
    [InlineData(true, "{3}{R}", "Foe|P1", 3, 17)]
    [InlineData(false, "{4}{R}", "P1", 0, 18)]
    public void Fall_of_the_Titans_hits_up_to_two_targets_and_surges_after_another_spell(bool surge, string mana, string targets, int damage, int life)
    {
        var game = Start(new Do(targets));
        var foe = Foe(game, 5, 5);
        var it = Held(game, "Fall of the Titans");
        Assert.False(For(game, it, "{3}{R}", "with surge"));
        if (surge) Spell(game, "{1}");
        As(game, it, mana, surge ? "with surge" : null);
        Assert.Equal((damage, life, 20), (Damage(game, foe), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(false, "4/4", "2/2")]
    [InlineData(true, "2/2", "2/2")]
    public void Yunas_grand_summon_makes_mana_and_strengthens_the_next_creature(bool later, string first, string second)
    {
        var game = Start();
        var it = Play(game, "Yuna, Grand Summoner", "{1}{G}{W}{U}");
        Assert.Equal("1/5", PT(game, it));
        Words(game, P0, "blue");
        var made = Makes(game, it, Color.Blue);
        Assert.Equal(("U", true), (made, Tapped(game, it)));
        if (later) { Turn(game, P1); Turn(game, P0); }
        Spell(game, "{1}");
        var cub = As(game, Body("Cub"), "{1}{G}");
        var kit = As(game, Body("Kit"), "{1}{G}");
        Assert.Equal((first, second), (PT(game, cub), PT(game, kit)));
    }

    [Theory]
    [InlineData(0, 3, true, "5/5")]
    [InlineData(0, 3, false, "2/2")]
    [InlineData(0, 0, true, "2/2")]
    [InlineData(1, 3, true, "2/2")]
    public void Yuna_passes_on_the_counters_of_what_you_lose(int owner, int counters, bool yes, string size)
    {
        var game = Start(new Do("Mine", yes: yes));
        Put(game, "Yuna, Grand Summoner");
        var mine = Mine(game);
        var stone = Stone(game, new PlayerId(owner));
        if (counters > 0) { Count(game, stone, "charge", 1); Count(game, stone, "oil", counters - 1); }
        Dies(game, stone);
        Assert.Equal(size, PT(game, mine));
    }

    [Fact]
    public void Pitfall_Trap_costs_W_while_a_single_creature_attacks_and_spares_fliers()
    {
        foreach (var two in new[] { true, false })
        {
            var game = Start();
            Mine(game);
            var (foe, bird, idle) = (Foe(game), Foe(game, name: "Bird", keywords: "Flying"), Foe(game, name: "Idle"));
            Turn(game, P1);
            var it = Held(game, "Pitfall Trap");
            Assert.False(For(game, it, "{2}{W}"));
            Declare(game, two ? [foe, bird] : [foe]);
            Assert.Equal(!two, For(game, it, "{W}"));
            As(game, it, two ? "{2}{W}" : "{W}");
            Assert.Equal(("Foe", "Graveyard,Battlefield,Battlefield"), (Offer(game), Zones(game, foe, bird, idle)));
        }
    }

    [Fact]
    public void Forced_March_destroys_the_cheap_creatures_of_both()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game, cost: "{2}"), Foe(game, cost: "{0}"), Mine(game, cost: "{2}{G}"), Foe(game, cost: "{1}{G}{G}"), Stone(game, P1)];
        As(game, "Forced March", "{2}{B}{B}{B}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Season_of_Gathering_breaks_a_type_of_permanent_for_two_paws(bool twice)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 4, 4);
        Foe(game, 6, 6);
        Stone(game); Stone(game, P1); Charm(game); Charm(game, P1);
        Words(game, P0, twice ? ["vigilance", "destroy", "destroy", "artifact", "enchantment"] : ["destroy", "draw", "enchantment"]);
        Play(game, "Season of Gathering", "{4}{G}{G}");
        Assert.Equal(twice ? ("Mine", "Foe", "5/5 Trample,Vigilance", 0) : ("Mine,Stone", "Foe,Stone", "4/4", 4), (Alive(game), Alive(game, P1), Is(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("River Boa")]
    public void Befoul_destroys_a_land_or_a_nonblack_creature_for_good(string target)
    {
        var game = Start(new Do(target));
        var it = Put(game, target, P1);
        Foe(game, name: "Dark", cost: "{B}");
        Stone(game, P1);
        if (target == "River Boa")
        {
            Use(game, it, "regenerate", P1);
            Smash(game, it);
            Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
            Use(game, it, "regenerate", P1);
        }
        Play(game, "Befoul", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, target), (In(game, it), Offer(game)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Recoil_returns_a_permanent_and_its_owner_discards(bool other, bool taken)
    {
        var game = Start(new Do("Foe"), new Do("Junk"));
        var foe = Foe(game);
        if (taken) Taken(game, foe, P0);
        if (other) Junk(game, P1);
        Held(game, "Forest");
        Play(game, "Recoil", "{1}{U}{B}");
        Assert.Equal(other ? ("Foe", "Junk") : ("", "Foe"), (HandOf(game, P1), GraveOf(game, P1)));
        Assert.Equal("Forest", HandOf(game));
    }

    [Theory]
    [InlineData(true, "Elk,Invasion of Alara // Awaken the Maelstrom", "Hen")]
    [InlineData(false, "Invasion of Alara // Awaken the Maelstrom", "Elk")]
    public void Invasion_of_Alara_casts_one_cheap_card_and_keeps_one(bool cast, string alive, string hand)
    {
        var game = Start(new Do("Elk|Hen", yes: cast));
        Deck(game, "Forest Elk:4 Ox:5 Hen:2 Gnu:1");
        Play(game, "Invasion of Alara // Awaken the Maelstrom", "{W}{U}{B}{R}{G}");
        Assert.Equal((alive, hand, "", "Gnu"), (Alive(game), HandOf(game), ExileOf(game), TopOf(game, 1)));
        Assert.Equal(cast ? "Forest,Ox" : "Forest,Hen,Ox", BottomOf(game, cast ? 2 : 3));
    }

    [Fact]
    public void Invasion_of_Alara_keeps_nothing_where_no_cheap_card_is()
    {
        var game = Start();
        Bare(game, P0);
        Deck(game, "Forest Ox:5");
        Play(game, "Invasion of Alara // Awaken the Maelstrom", "{W}{U}{B}{R}{G}");
        Assert.Equal((0, 2), (Hand(game), Library(game)));
    }

    [Fact]
    public void Awaken_the_Maelstrom_does_five_things_in_all_colors()
    {
        var game = Start(new Do(yes: true));
        var it = Put(game, "Invasion of Alara // Awaken the Maelstrom");
        Settle(game);
        var mine = Mine(game, 9, 9);
        var other = Mine(game, 1, 1, "Other");
        var foe = Foe(game);
        Held(game, Gear);
        var left = Counters(game, it, "defense");
        Assert.Equal(7, left);
        game.DealDamage(mine, TargetRef.Of(it), left, true);
        game.CheckStateAndTriggers();
        Aim(game, "P0", "Foe", "Other", "Mine+Other");
        ResolveTop(game);
        Assert.Equal((Zone.Stack, 5), (In(game, it), Now(game, it).Colors.Count));
        ResolveTop(game);
        Assert.Equal((2, Zone.Graveyard, 1, "Gear,Mine,Other,Other", 1), (Hand(game), In(game, foe), Tokens(game).Count, Alive(game), On(game, "Gear")));
        Assert.Equal(3, game.State.Battlefield.Sum(x => Counters(game, x.Id)));
        Assert.True(Counters(game, mine) > 0 && Counters(game, mine) < 3);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fatal_Lore_gives_the_opponent_the_choice(bool draw)
    {
        var game = Start(new Do("Foe|River Boa"), new Do(says: draw ? "you draw three" : "destroy", number: 2));
        var boa = Put(game, "River Boa", P1);
        var foe = Foe(game);
        Foe(game, name: "Third");
        Mine(game);
        Use(game, boa, "regenerate", P1);
        Play(game, "Fatal Lore", "{2}{B}{B}");
        Assert.Equal(draw ? (3, 0, "Foe,River Boa,Third") : (0, 2, "Third"), (Hand(game), Hand(game, P1), Alive(game, P1)));
        if (!draw) Assert.Equal("Foe,River Boa,Third", Offer(game, "target"));
    }

    [Fact]
    public void Play_of_the_Game_exiles_all_nonland_permanents()
    {
        var game = Start();
        ObjectId[] gone = [Mine(game), Foe(game), Stone(game), Charm(game, P1), Walker(game)];
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Forest", P1)];
        foreach (var x in lands) Tire(game, x);
        Play(game, "Play of the Game", "{6}{W}{W}");
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile", "Battlefield,Battlefield"), (Zones(game, gone), Zones(game, lands)));
    }

    [Theory]
    [InlineData("odd", "Exile,Exile,Battlefield,Battlefield,Battlefield")]
    [InlineData("even", "Battlefield,Battlefield,Exile,Exile,Battlefield")]
    public void Extinction_Event_exiles_every_creature_of_the_chosen_mana_value(string says, string zones)
    {
        var game = Start(new Do(says: says));
        ObjectId[] all = [Mine(game, cost: "{1}"), Foe(game, cost: "{2}{G}"), Mine(game, cost: "{1}{G}"), Foe(game, cost: "{0}"), Put(game, Thing("Rock", says == "odd" ? "{1}" : "{2}", "Artifact"), P1)];
        Play(game, "Extinction Event", "{3}{B}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData(1, 2, false)]
    [InlineData(0, 3, false)]
    [InlineData(1, 3, true)]
    public void Ravenous_Trap_is_free_after_three_cards_went_to_their_graveyard(int owner, int cards, bool free)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < cards; i++) Dies(game, Put(game, Thing("Lost", "{1}", "Artifact"), new PlayerId(owner)));
        var (theirs, mine) = (Grave(game, "Forest", owner == 0 ? P0 : null), Grave(game, "Island"));
        var it = Held(game, "Ravenous Trap");
        Assert.Equal(free, Instead(game, it));
        if (!free) As(game, it, "{2}{B}{B}");
        Assert.Equal(("", owner == 1 ? cards : 0), (GraveOf(game, P1), game.State.Player(P1).Exile.Count));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, mine), In(game, theirs)));
    }

    [Fact]
    public void All_Hallows_Eve_raises_the_dead_of_both_in_your_second_upkeep()
    {
        var game = Start();
        ObjectId[] dead = [Grave(game, Body("Mine")), Grave(game, Body("Foe"), P1), Grave(game, "Forest"), Grave(game, Trick(), P1)];
        var it = Play(game, "All Hallow's Eve", "{2}{B}{B}");
        Assert.Equal((Zone.Exile, 2), (In(game, it), Counters(game, it, "scream")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "scream"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1, "Graveyard,Graveyard,Graveyard,Graveyard"), (In(game, it), Counters(game, it, "scream"), Zones(game, dead)));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "Battlefield,Battlefield,Graveyard,Graveyard"), (In(game, it), Zones(game, dead)));
        Assert.Equal(("Mine", "Foe"), (Alive(game), Alive(game, P1)));
    }

    [Theory]
    [InlineData(0, 0, "")]
    [InlineData(1, 2, "RRR")]
    public void Brightstone_Ritual_makes_red_for_every_Goblin(int yours, int theirs, string mana)
    {
        var game = Start();
        for (var i = 0; i < yours; i++) Mine(game, type: "Goblin");
        for (var i = 0; i < theirs; i++) Foe(game, type: "Goblin");
        Foe(game);
        Play(game, "Brightstone Ritual", "{R}");
        Assert.Equal(mana, Pooled(game));
    }

    [Theory]
    [InlineData("Mine|Foe", "Ox", "Gnu,Other")]
    [InlineData("Foe|", "Mine", "Gnu,Other")]
    public void Chaos_Mutation_swaps_at_most_one_creature_of_each_player(string targets, string yours, string theirs)
    {
        var game = Start();
        Mine(game); Foe(game); Foe(game, name: "Other");
        Deck(game, "Forest Ox:4 Elk:2");
        Deck(game, "Forest Forest Gnu:5 Hen:2", P1);
        var library = Library(game);
        Aim(game, targets.Split('|'));
        Play(game, "Chaos Mutation", "{3}{U}{R}");
        Assert.Equal(targets == "Foe|" ? "Mine" : "Foe,Other", Offer(game));
        Assert.Equal((yours, theirs), (Alive(game), Alive(game, P1)));
        Assert.Equal(("Foe", "Hen", "Forest,Forest"), (ExileOf(game, P1), TopOf(game, 1, P1), BottomOf(game, 2, P1)));
        if (yours == "Ox") Assert.Equal(("Mine", "Elk", library - 1), (ExileOf(game), TopOf(game, 1), Library(game)));
    }

    [Theory]
    [InlineData(false, "23:17")]
    [InlineData(true, "22:18")]
    public void Suffer_the_Past_drains_for_each_card_it_exiles(bool gone, string lives)
    {
        var game = Start();
        ObjectId[] cards = [Grave(game, Trick(name: "A"), P1), Grave(game, Trick(name: "B"), P1), Grave(game, Trick(name: "C"), P1), Grave(game, Trick(name: "D"), P1)];
        Grave(game, Trick(name: "E"));
        Aim(game, "P1", "A+B+C");
        As(game, "Suffer the Past", "{3}{B}", settle: false);
        Assert.Equal("A,B,C,D", Offer(game));
        if (gone) game.MoveToZone(cards[1], Zone.Hand, P1);
        Settle(game);
        Assert.Equal((lives, gone ? "Exile,Hand,Exile,Graveyard" : "Exile,Exile,Exile,Graveyard"), (Lives(game), Zones(game, cards)));
    }

    [Theory]
    [InlineData("", 3)]
    [InlineData("Indestructible", 2)]
    [InlineData("gone", 0)]
    public void Deadly_Embrace_draws_for_every_creature_that_died_this_turn(string how, int drawn)
    {
        var game = Start(new Do("Foe"));
        Dies(game, Mine(game));
        Turn(game, P0);
        Dies(game, Mine(game, name: "One"));
        Dies(game, Foe(game, name: "Two"));
        Dies(game, Stone(game));
        var foe = Foe(game, keywords: how == "gone" ? "" : how);
        Play(game, "Deadly Embrace", "{3}{B}{B}", settle: false);
        if (how == "gone") game.MoveToZone(foe, Zone.Hand, P1);
        Settle(game);
        Assert.Equal((drawn, how == "" ? Zone.Graveyard : how == "gone" ? Zone.Hand : Zone.Battlefield), (Hand(game), In(game, foe)));
    }

    [Theory]
    [InlineData("Foe+Other", "Mine", "Elk,Ox", 40, 42)]
    [InlineData("Mine+Foe", "Hen", "Other,Ox", 41, 43)]
    public void Divergent_Transformations_turns_two_creatures_into_others(string targets, string yours, string theirs, int library, int theirLibrary)
    {
        var game = Start();
        Mine(game); Foe(game); Foe(game, name: "Other");
        var it = Held(game, "Divergent Transformations");
        Deck(game, "Forest Hen:3");
        Deck(game, "Forest Ox:4 Forest Elk:2", P1);
        if (yours == "Mine") library = 42;
        Aim(game, targets);
        foreach (var less in TooLittle("{5}{R}")) Assert.False(For(game, it, less));
        As(game, it, "{5}{R}");
        Assert.Equal((yours, theirs, library, theirLibrary), (Alive(game), Alive(game, P1), Library(game), Library(game, P1)));
        Assert.Contains(game.Log.SkipWhile(x => x is not SpellCast), x => x is LibraryShuffled { Player: var who } && who == P1);
        Assert.DoesNotContain(game.Log.OfType<ZoneMoved>(), x => x.To == Zone.Battlefield && game.State.Object(x.Object)?.Card.Name == "Forest");
    }

    [Fact]
    public void Entrancing_Melody_takes_a_creature_of_just_that_mana_value_for_good()
    {
        var game = Start();
        var foe = Foe(game);
        Foe(game, name: "Dear", cost: "{2}{G}");
        Foe(game, name: "Cheap", cost: "{G}");
        As(game, "Entrancing Melody", "{2}{U}{U}");
        Assert.Equal(("Foe", "Foe", "Cheap,Dear"), (Offer(game), Alive(game), Alive(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(P0, game.State.Object(foe).Controller);
    }

    [Theory]
    [InlineData("", 26, Zone.Graveyard)]
    [InlineData("Indestructible", 26, Zone.Battlefield)]
    [InlineData("gone", 20, Zone.Hand)]
    public void Severed_Strands_trades_a_creature_for_its_toughness_and_a_foe(string how, int life, Zone zone)
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Foe(game, keywords: how == "gone" ? "" : how);
        var it = Held(game, "Severed Strands");
        Assert.False(For(game, it, "{1}{B}"));
        var mine = Mine(game, 2, 5);
        Count(game, mine, "+1/+1", 1);
        As(game, it, "{1}{B}", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        if (how == "gone") game.MoveToZone(foe, Zone.Hand, P1);
        Settle(game);
        Assert.Equal((life, zone), (Life(game), In(game, foe)));
    }

    [Fact]
    public void Disrupt_Decorum_goads_their_creatures_until_your_next_turn()
    {
        var game = Start();
        var mine = Mine(game);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Disrupt Decorum", "{2}{R}{R}");
        var late = Foe(game, name: "Late");
        Turn(game, P1);
        Assert.Equal("Foe,Other", Declare(game));
        Turn(game, P0);
        Assert.Equal("", Declare(game));
        Turn(game, P1);
        Assert.Equal("", Declare(game));
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, mine, foe, other, late));
    }

    [Fact]
    public void Escape_to_the_Wilds_plays_five_cards_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var cards = Deck(game, "Forest Mountain Ox:2 Elk:3 Hen:1 Gnu:1");
        var held = Held(game, "Island");
        Play(game, "Escape to the Wilds", "{3}{R}{G}");
        Assert.Equal(("Elk,Forest,Hen,Mountain,Ox", "Gnu"), (ExileOf(game), TopOf(game, 1)));
        LandFrom(game, cards[0]);
        LandFrom(game, held);
        Assert.False(CanPlayLand(game, cards[1]));
        As(game, cards[2], "{2}");
        Assert.Equal("Forest,Island,Ox", Alive(game));
        Turn(game, P1);
        Turn(game, P0);
        LandFrom(game, cards[1]);
        Assert.False(CanPlayLand(game, Held(game, "Island")));
        As(game, cards[3], "{3}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, Zone.Exile), (For(game, cards[4], "{1}"), In(game, cards[4])));
    }

    [Fact]
    public void Morningtides_Light_hides_creatures_until_the_end_step_and_shields_you_until_your_next_turn()
    {
        var game = Start();
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Taken(game, foe, P0);
        Aim(game, "Mine+Foe");
        var it = Play(game, "Morningtide's Light", "{3}{W}");
        Assert.Equal("Exile,Exile,Battlefield,Exile", Zones(game, mine, foe, other, it));
        Go(game, Step.End);
        Assert.Equal(("Mine", "Foe,Other"), (Alive(game), Alive(game, P1)));
        Assert.Equal((true, true, false), (Tapped(game, mine), Tapped(game, foe), Tapped(game, other)));
        Turn(game, P1);
        Hit(game, other, P0, 3);
        Hit(game, other, P0, 3, combat: false);
        Hit(game, mine, P1, 3);
        Hit(game, other, mine, 1);
        Assert.Equal(("20:17", 1), (Lives(game), Damage(game, mine)));
        Turn(game, P0);
        Hit(game, other, P0, 3);
        Assert.Equal("17:17", Lives(game));
    }

    [Fact]
    public void Academic_Probation_forbids_opponents_the_named_spell_until_your_next_turn()
    {
        var game = Start(new Do(says: "card name"));
        (game.CardNamed, Of(game).Named) = (Named, "Shock");
        var (theirs, other, yours) = (Held(game, "Shock", P1), Held(game, "Lightning Bolt", P1), Held(game, "Shock"));
        Play(game, "Academic Probation", "{1}{W}");
        Turn(game, P1);
        Assert.Equal((false, true, true), (CanCast(game, theirs, P1), CanCast(game, other, P1), CanCast(game, yours)));
        Turn(game, P0);
        Assert.True(CanCast(game, theirs, P1));
    }

    [Fact]
    public void Academic_Probation_suspends_a_permanent_until_your_next_turn()
    {
        var game = Start(new Do("River Boa", says: "choose target"));
        var boa = Put(game, "River Boa", P1);
        var (mine, land) = (Mine(game), Put(game, "Forest", P1));
        Assert.NotEmpty(Abilities(game, boa, P1));
        Play(game, "Academic Probation", "{1}{W}");
        Assert.Equal("Mine,River Boa", Offer(game));
        Mana(game, 4, P1);
        Assert.Empty(Abilities(game, boa, P1));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (boa, mine)));
        Turn(game, P1);
        Assert.Equal("", Declare(game, boa));
        Mana(game, 4, P1);
        Assert.Empty(Abilities(game, boa, P1));
        Fresh(game, P0);
        Mana(game, 4, P1);
        Assert.NotEmpty(Abilities(game, boa, P1));
        Declare(game, mine);
        Assert.Equal("River Boa", Blocks(game, (boa, mine)));
        Assert.Equal(Zone.Battlefield, In(game, land));
    }

    [Theory]
    [InlineData("Shock")]
    [InlineData("Forest")]
    public void Conjurers_Ban_stops_a_spell_or_a_land_of_that_name_for_both(string name)
    {
        var game = Start();
        (game.CardNamed, Of(game).Named) = (Named, name);
        ObjectId[] cards = [Held(game, name, P1), Held(game, name), Held(game, name == "Shock" ? "Forest" : "Shock")];
        Play(game, "Conjurer's Ban", "{W}{B}");
        Assert.Equal(4 - 1, Hand(game));
        Assert.Equal((false, true), (CanCast(game, cards[1]), CanCast(game, cards[2])));
        Turn(game, P1);
        Assert.False(CanCast(game, cards[0], P1));
        Turn(game, P0);
        Assert.True(CanCast(game, cards[1]));
        Turn(game, P1);
        Assert.True(CanCast(game, cards[0], P1));
    }

    [Fact]
    public void Teferis_Protection_hides_you_and_yours_until_your_next_turn()
    {
        var game = Start();
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Tire(game, Put(game, "Forest"));
        var foe = Foe(game);
        var it = Play(game, "Teferi's Protection", "{2}{W}");
        Assert.Equal((Zone.Exile, "", "Foe"), (In(game, it), Alive(game), Alive(game, P1)));
        Gain(game, 3);
        Lose(game, 2);
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal((20, 0), (Life(game), game.Log.OfType<DamageDealt>().Count(x => x.Target == TargetRef.Of(P0))));
        As(game, "Shock", "{R}", by: P1, settle: false);
        Assert.Equal("Foe,P1", Offer(game, "", P1));
        Settle(game);
        Turn(game, P0, Step.Untap);
        Assert.Equal(("Forest,Mine", "3/3"), (Alive(game), PT(game, mine)));
        Hit(game, foe, P0, 3);
        Gain(game, 1);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void False_Cure_takes_twice_what_anyone_gains_this_turn()
    {
        var game = Start();
        Play(game, "False Cure", "{B}{B}");
        Gain(game, 3);
        Gain(game, 1, P1);
        Assert.Equal("17:19", Lives(game));
        Turn(game, P1);
        Gain(game, 3);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Banishing_Knack_lends_a_creature_the_power_to_return_permanents()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, stone) = (Mine(game), Mine(game, name: "Other"), Stone(game, P1));
        Put(game, "Forest", P1);
        Play(game, "Banishing Knack", "{U}");
        Assert.Empty(Abilities(game, other));
        Wants(game, "Stone");
        Pay(game, mine, "{T}", "return target nonland permanent");
        Assert.Equal((Zone.Hand, "Mine,Other,Stone"), (In(game, stone), Offer(game)));
        game.Emit(new Untapped(mine));
        Turn(game, P1);
        Assert.Empty(Abilities(game, mine));
    }
    /// <summary>A turn from its untap step to its first main phase.</summary>
    static void Fresh(Game game, PlayerId who) => Turn(game, who, Step.Untap, Step.Main1);

    static void Bare(Game game, PlayerId who)
    {
        foreach (var id in game.State.Player(who).Library.ToList()) game.MoveToZone(id, Zone.Exile, who);
    }

    /// <summary>A card of this player's outside the game.</summary>
    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>Whether this can be cast with the mana that is there, restrictions and all.</summary>
    static bool Open(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static CardDefinition Legend(string name, string cost = "{W}") => Body(name, cost: cost) with { Supertypes = ["Legendary"] };

    [Fact]
    public void Predators_Hour_steals_a_card_face_down_to_play_with_any_mana()
    {
        var game = Start(new Do("P1"));
        var (mine, second) = (Mine(game), Mine(game, name: "Second"));
        Deck(game, "Plains Ox:2", P1);
        var shock = Top(game, "Shock", P1);
        Play(game, "Predators' Hour", "{1}{B}");
        var late = Mine(game, name: "Late");
        Assert.Equal((true, true, false), (Has(game, mine, "Menace"), Has(game, second, "Menace"), Has(game, late, "Menace")));
        Declare(game, mine, late);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, true, "Plains,Ox", 16), (In(game, shock), game.State.Object(shock).FaceDown, TopOf(game, 2, P1), Life(game, P1)));
        Assert.True(For(game, shock, "{G}"));
        Turn(game, P1);
        Assert.False(For(game, shock, "{R}", by: P1));
        Turn(game, P0);
        Assert.False(Has(game, mine, "Menace"));
        As(game, shock, "{G}");
        Assert.Equal((14, Zone.Graveyard, P1), (Life(game, P1), In(game, shock), game.State.Object(shock).Owner));
    }

    [Fact]
    public void Gaeas_Will_opens_the_graveyard_once_its_four_counters_are_gone()
    {
        var game = Start(new Do("P1"));
        var it = Held(game, "Gaea's Will");
        Assert.False(Castable(game, it, "{5}{G}"));
        ObjectId[] dead = [Grave(game, Body("Ox", cost: "{1}")), Grave(game, "Forest"), Grave(game, "Shock"), Grave(game, "Island")];
        Half(game, it, "{G}", Game.SuspendCast);
        Assert.Equal((Zone.Exile, 4), (In(game, it), Counters(game, it, "time")));
        for (var i = 0; i < 3; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(Zone.Exile, In(game, it));
        As(game, dead[0], "{1}");
        LandFrom(game, dead[1]);
        Assert.False(CanPlayLand(game, dead[3]));
        As(game, dead[2], "{R}");
        Assert.Equal(("Battlefield,Battlefield,Exile,Graveyard", 18), (Zones(game, dead), Life(game, P1)));
        Dies(game, dead[0]);
        var foe = Foe(game);
        Dies(game, foe);
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, dead[0]), In(game, foe)));
        Turn(game, P0);
        Assert.False(CanPlayLand(game, dead[3]));
        var junk = Junk(game);
        game.MoveToZone(junk, Zone.Graveyard, P0);
        Assert.Equal(Zone.Graveyard, In(game, junk));
    }

    [Fact]
    public void Plagiarize_takes_the_target_players_draws_this_turn()
    {
        var game = Start(new Do("P1"));
        Play(game, "Plagiarize", "{3}{U}");
        Draws(game, 2, P1);
        Assert.Equal((2, 0, 38, 40), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Draws(game, 1);
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Draws(game, 1, P1);
        Assert.Equal((3, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Full_Steam_Ahead_lets_each_creature_be_blocked_by_one_alone(bool alone, int blocked)
    {
        var game = Start();
        var mine = Mine(game);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Full Steam Ahead", "{3}{G}{G}");
        var late = Mine(game, name: "Late");
        Assert.Equal(("4/4 Trample", "2/2", "2/2"), (Is(game, mine), Is(game, late), Is(game, foe)));
        Declare(game, mine, late);
        Blocks(game, alone ? [(foe, mine)] : [(foe, blocked == 2 ? late : mine), (other, blocked == 2 ? late : mine)]);
        Assert.InRange(game.State.Battlefield.Count(x => x.Blocking is not null), alone ? 1 : blocked == 2 ? 2 : 0, blocked);
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Abnormal_Endurance_returns_the_creature_once_to_its_owner_tapped()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Taken(game, foe, P0);
        Play(game, "Abnormal Endurance", "{1}{B}");
        Assert.Equal("4/2", PT(game, foe));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P1, true, "2/2"), (In(game, foe), game.State.Object(foe).Controller, Tapped(game, foe), PT(game, foe)));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Abnormal_Endurance_lasts_the_turn()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Abnormal Endurance", "{1}{B}");
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Unnatural_Moonrise_brings_night_and_a_card_for_combat_damage()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Assert.NotEqual("Night", game.State.DayNight);
        var it = Play(game, "Unnatural Moonrise", "{R}{G}");
        Assert.Equal(("Night", "3/2 Trample"), (game.State.DayNight, Is(game, mine)));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Declare(game, mine);
        Strike(game);
        Assert.Equal((1, 16), (Hand(game), Life(game, P1)));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, mine));
        foreach (var less in TooLittle("{2}{R}{G}")) Assert.False(For(game, it, less, "with flashback"));
        As(game, it, "{2}{R}{G}", "with flashback");
        Assert.Equal((Zone.Exile, "3/2 Trample"), (In(game, it), Is(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Duelists_Flame_turns_trampled_damage_into_a_free_spell(bool cast)
    {
        var game = Start(new Do(yes: cast));
        var mine = Mine(game, 3, 3);
        var free = Mine(game, 1, 1, "Free");
        var foe = Foe(game, 1, 1);
        Deck(game, "Forest Forest Ox:3 Forest Elk:1");
        var it = Held(game, "Duelist's Flame");
        Declare(game, mine, free);
        Assert.False(For(game, it, "{2}{R}{R}"));
        Blocks(game, (foe, mine));
        As(game, it, "{2}{R}{R}");
        Assert.Equal(("Mine", "5/3 Trample"), (Offer(game), Is(game, mine)));
        Strike(game);
        Assert.Equal((15, cast ? "Free,Mine,Ox" : "Free,Mine", cast ? "" : "Ox", "Elk", "Forest,Forest,Forest"), (Life(game, P1), Alive(game), ExileOf(game), TopOf(game, 1), BottomOf(game, 3)));
        Assert.Equal(44, Library(game));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Fact]
    public void Sudden_Spoiling_leaves_their_creatures_bare_and_nobody_answers()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game, keywords: "Flying");
        var (boa, bird) = (Put(game, "River Boa", P1), Foe(game, 4, 4, keywords: "Flying"));
        Count(game, bird, "+1/+1", 1);
        var shock = Held(game, "Shock", P1);
        Assert.True(CanCast(game, shock, P1));
        Play(game, "Sudden Spoiling", "{1}{B}{B}", settle: false);
        Assert.False(CanCast(game, shock, P1));
        Assert.Empty(Abilities(game, boa, P1));
        Settle(game);
        Assert.True(CanCast(game, shock, P1));
        Mana(game, 4, P1);
        var late = Foe(game, keywords: "Flying");
        Assert.Empty(Abilities(game, boa, P1));
        Assert.Equal("0/2; 1/3; 2/2 Flying; 2/2 Flying", Is(game, boa, bird, late, mine));
        Turn(game, P1);
        Assert.Equal("5/5 Flying", Is(game, bird));
        Mana(game, 4, P1);
        Assert.NotEmpty(Abilities(game, boa, P1));
    }

    [Fact]
    public void Humble_makes_a_creature_0_1_without_abilities()
    {
        var game = Start(new Do("River Boa"));
        var boa = Put(game, "River Boa", P1);
        var other = Foe(game, keywords: "Flying");
        Count(game, boa, "+1/+1", 1);
        Mana(game, 4, P1);
        Assert.NotEmpty(Abilities(game, boa, P1));
        Play(game, "Humble", "{1}{W}");
        Mana(game, 4, P1);
        Assert.Empty(Abilities(game, boa, P1));
        Assert.Equal("1/2; 2/2 Flying", Is(game, boa, other));
        Turn(game, P1);
        Mana(game, 4, P1);
        Assert.Equal("3/2", PT(game, boa));
        Assert.NotEmpty(Abilities(game, boa, P1));
    }

    [Fact]
    public void Revenge_of_the_Hunted_draws_every_able_blocker()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, 1, 1), Mine(game, name: "Other"));
        var tired = Foe(game, name: "Tired");
        Foe(game, name: "A"); Foe(game, name: "B");
        Tire(game, tired);
        Play(game, "Revenge of the Hunted", "{4}{G}{G}");
        Assert.Equal("7/7 Trample; 2/2", Is(game, mine, other));
        Declare(game, mine, other);
        Assert.Equal("A,B", Blocks(game));
        Assert.All(game.State.Battlefield.Where(x => x.Blocking is not null), x => Assert.Equal(mine, x.Blocking));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("1/1", Is(game, mine));
        Declare(game, other);
        Assert.Equal("", Blocks(game));
    }

    [Theory]
    [InlineData(true, "7/7")]
    [InlineData(false, "1/1")]
    public void Revenge_of_the_Hunted_is_a_miracle_as_the_first_card_drawn(bool first, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 1, 1);
        var it = Top(game, "Revenge of the Hunted");
        if (!first) Top(game, "Island");
        Pool(game, "{G}");
        Draws(game, first ? 1 : 2);
        Assert.Equal((size, first ? Zone.Graveyard : Zone.Hand), (PT(game, mine), In(game, it)));
    }

    [Fact]
    public void Flare_of_Fortitude_freezes_your_life_and_guards_your_permanents()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var land = Put(game, "Forest");
        Tire(game, land);
        var foe = Foe(game);
        Play(game, "Flare of Fortitude", "{2}{W}{W}");
        var late = Mine(game, name: "Late");
        Gain(game, 3);
        Lose(game, 2);
        Hit(game, foe, P0, 3);
        Gain(game, 3, P1);
        Assert.Equal(("20:23", 1), (Lives(game), game.Log.OfType<DamageDealt>().Count(x => x.Target == TargetRef.Of(P0))));
        foreach (var x in new[] { mine, land }) Assert.Equal("Hexproof,Indestructible", All(game, x, "Hexproof", "Indestructible"));
        Assert.Equal(("", ""), (All(game, late, "Hexproof", "Indestructible"), All(game, foe, "Hexproof", "Indestructible")));
        Turn(game, P1);
        Gain(game, 3);
        Assert.Equal((23, ""), (Life(game), All(game, mine, "Hexproof", "Indestructible")));
    }

    [Theory]
    [InlineData("{W}", true)]
    [InlineData("{G}", false)]
    [InlineData("token", false)]
    public void Flare_of_Fortitude_is_free_for_a_nontoken_white_creature(string cost, bool free)
    {
        var game = Start();
        if (cost == "token") Cast(game, "Raise the Alarm");
        else Mine(game, cost: cost);
        var it = Held(game, "Flare of Fortitude");
        Assert.Equal(free, Instead(game, it));
        if (!free) return;
        Lose(game, 2);
        Assert.Equal(("", 20, "Flare of Fortitude,Mine"), (Alive(game), Life(game), GraveOf(game)));
    }

    [Fact]
    public void Yunas_Whistle_calls_a_creature_and_strengthens_yours_by_its_mana_value()
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        Deck(game, "Forest Ox:3 Elk:1");
        Play(game, "Yuna's Whistle", "{1}{G}{G}", settle: false);
        Assert.Empty(Of(game).Asked.OfType<ChooseTargets>());
        Settle(game);
        Assert.Equal(("Mine", "5/5", "Ox", "Elk", "Forest"), (Offer(game), PT(game, mine), HandOf(game), TopOf(game, 1), BottomOf(game, 1)));
        Assert.Equal(42, Library(game));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Berserk_doubles_an_attacker_and_destroys_it_at_the_end(bool attack, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 3, 3);
        if (attack) Declare(game, mine);
        var it = Play(game, "Berserk", "{G}", settle: false);
        Count(game, mine, "+1/+1", 1);
        Settle(game);
        Assert.Equal("8/4 Trample", Is(game, mine));
        if (attack) { Blocks(game); Strike(game); Assert.Equal(12, Life(game, P1)); }
        Go(game, Step.End);
        Assert.Equal(zone, In(game, mine));
        Turn(game, P1);
        if (!attack) Assert.Equal("4/4", Is(game, mine));
    }

    [Fact]
    public void Berserk_comes_too_late_with_the_combat_damage_step()
    {
        var game = Start();
        var it = Held(game, "Berserk");
        var mine = Mine(game);
        Declare(game, mine);
        Blocks(game);
        Assert.True(For(game, it, "{G}"));
        Go(game, Step.CombatDamage);
        Assert.False(For(game, it, "{G}"));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Assert.False(For(game, it, "{G}"));
        Turn(game, P0);
        Assert.True(For(game, it, "{G}"));
    }

    [Theory]
    [InlineData(false, 21)]
    [InlineData(true, 23)]
    public void An_Havva_Inn_heals_for_every_green_creature_and_one_more(bool some, int life)
    {
        var game = Start();
        Foe(game, cost: "{W}");
        Charm(game, cost: "{G}");
        if (some) { Mine(game); Foe(game, cost: "{W}{G}"); }
        Play(game, "An-Havva Inn", "{1}{G}{G}");
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Fact]
    public void Aspect_of_Hydra_counts_green_in_your_mana_costs()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Put(game, "Kitchen Finks");
        Charm(game, cost: "{2}{G}{G}");
        Foe(game, cost: "{G}{G}{G}");
        Play(game, "Aspect of Hydra", "{G}");
        Assert.Equal("7/7", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("{W}{U}", "A,B", "Bound // Determined")]
    [InlineData("{2}", "", "Bound // Determined")]
    public void Bound_returns_a_card_for_each_color_of_the_sacrificed_creature(string cost, string hand, string exile)
    {
        var game = Start(new Do("Mine|A|B|C"));
        Mine(game, cost: cost);
        Foe(game);
        foreach (var x in new[] { "A", "B", "C" }) Grave(game, Trick(name: x));
        Aim(game, "A+B");
        Play(game, "Bound // Determined", "{3}{B}{G}");
        Assert.Equal((hand, exile, "", "Foe"), (HandOf(game), ExileOf(game), Alive(game), Alive(game, P1)));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "")]
    public void Determined_keeps_your_other_spells_from_being_countered(bool cast, string alive)
    {
        var game = Start();
        if (cast)
        {
            var it = Half(game, "Bound // Determined", "{G}{U}", Game.BackFaceCast);
            Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, it)));
        }
        As(game, Body("Ox"), "{1}{G}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(alive, Alive(game));
    }

    [Fact]
    public void Clairvoyance_shows_a_hand_and_draws_in_the_next_turns_upkeep()
    {
        var game = Start(new Do("P1"));
        var cards = new[] { Junk(game, P1), Held(game, "Shock", P1) };
        Play(game, "Clairvoyance", "{U}");
        var seen = game.Log.OfType<Revealed>().Last();
        Assert.True(seen.To == P0 && seen.Objects.ToHashSet().SetEquals(cards));
        Assert.Equal(0, Hand(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Geosurge_pays_for_artifacts_and_creatures_alone()
    {
        var game = Start();
        var (stone, ox, trick) = (Held(game, Thing("Stone", "{6}{R}", "Artifact")), Held(game, Body("Ox", cost: "{6}{R}")), Held(game, Trick("{1}")));
        var dear = Held(game, Body("Dear", cost: "{7}{R}"));
        Play(game, "Geosurge", "{R}{R}{R}{R}");
        Assert.Equal((true, true, false, false), (Open(game, stone), Open(game, ox), Open(game, trick), Open(game, dear)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal(("Ox", false), (Alive(game), Open(game, Held(game, Thing("Pebble", "{1}", "Artifact")))));
    }

    [Theory]
    [InlineData("{U}", true)]
    [InlineData("{R}", false)]
    public void Hustle_has_a_creature_attack_or_block_this_turn(string mana, bool attacks)
    {
        var game = Start(new Do("Foe"));
        var mine = Mine(game);
        Foe(game); Foe(game, name: "Other");
        if (attacks) Turn(game, P1);
        As(game, "Hustle // Bustle", mana);
        if (attacks) { Assert.Equal("Foe", Declare(game)); return; }
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game));
        Fresh(game, P1);
        Assert.Equal("", Declare(game));
        Fresh(game, P0);
        Declare(game, mine);
        Assert.Equal("", Blocks(game));
    }

    [Theory]
    [InlineData(true, "5/3")]
    [InlineData(false, "4/4")]
    public void Bustle_drives_your_creatures_and_may_turn_one_face_up(bool yes, string size)
    {
        var game = Start(new Do(yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var hidden = As(game, "Battering Craghorn", "{3}", "face down");
        Assert.Equal("2/2", Is(game, hidden));
        Of(game).Asked.Clear();
        var it = Held(game, "Hustle // Bustle");
        Pool(game, "{4}{R}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.Equal(("4/4 Trample", "2/2", !yes), (Is(game, mine), Is(game, foe), game.State.Object(hidden).FaceDown));
        Assert.Equal((size, true), (PT(game, hidden), Has(game, hidden, "Trample")));
    }

    [Theory]
    [InlineData(true, 0, 2)]
    [InlineData(false, 2, 0)]
    public void Imposing_Grandeur_without_commanders_only_discards_who_will(bool yes, int yours, int buried)
    {
        var game = Start(new Do(yes: yes), new Do(yes: false));
        Junk(game); Junk(game);
        Junk(game, P1);
        Play(game, "Imposing Grandeur", "{4}{R}");
        Assert.Equal((yours, buried + 1, 1, 40), (Hand(game), Buried(game), Hand(game, P1), Library(game)));
    }

    [Fact]
    public void Complete_the_Circuit_gives_sorceries_flash_and_copies_the_next_twice()
    {
        var game = Start(new Do("P1"));
        ObjectId[] helpers = [Mine(game), Mine(game, name: "Blue", cost: "{U}")];
        Turn(game, P1);
        var (one, two, ox) = (Held(game, "Volcanic Hammer"), Held(game, "Volcanic Hammer"), Held(game, Body("Ox")));
        Assert.False(For(game, one, "{1}{R}"));
        As(game, "Complete the Circuit", "{4}");
        Assert.True(Tapped(game, helpers[0]) && Tapped(game, helpers[1]));
        Assert.False(For(game, ox, "{1}{G}"));
        Aim(game, "P1");
        As(game, one, "{1}{R}", settle: false);
        Foe(game, 1, 4);
        Aim(game, "Foe");
        Settle(game);
        Assert.Equal((14, 3), (Life(game, P1), Damage(game, game.Find("Foe").Id)));
        Aim(game, "P1");
        As(game, two, "{1}{R}");
        Assert.Equal(11, Life(game, P1));
        Turn(game, P1);
        Assert.False(For(game, Held(game, "Volcanic Hammer"), "{1}{R}"));
    }

    [Fact]
    public void Anzrags_Rampage_exiles_a_card_for_each_artifact_lost_and_lends_a_creature()
    {
        var game = Start(new Do("Ox"));
        Dies(game, Stone(game));
        Stone(game, name: "Kept");
        Stone(game, P1); Stone(game, P1);
        Deck(game, "Rune:1:Sorcery Ox:4 Forest Elk:2");
        Play(game, "Anzrag's Rampage", "{3}{R}{R}");
        var ox = game.Find("Ox").Id;
        Assert.Equal(("Kept,Ox", "", "Forest,Rune", "Elk"), (Alive(game), Alive(game, P1), ExileOf(game), TopOf(game, 1)));
        Assert.Equal("Ox", Declare(game, ox));
        Assert.True(Has(game, ox, "Haste"));
        Go(game, Step.End);
        Assert.Equal(("Kept", "Ox"), (Alive(game), HandOf(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Memory_Theft_takes_a_nonland_card_and_an_adventurer_from_exile(bool yes)
    {
        var game = Start(new Do("Shock|Moonshae Pixie // Pixie Dust", yes: yes));
        foreach (var x in new[] { "Forest", "Shock", "Counterspell" }) Held(game, x, P1);
        var (pixie, other, mine) = (Put(game, "Moonshae Pixie // Pixie Dust", P1, Zone.Exile), Put(game, "Shock", P1, Zone.Exile), Put(game, "Moonshae Pixie // Pixie Dust", P0, Zone.Exile));
        Play(game, "Memory Theft", "{2}{B}");
        Assert.Contains(Of(game).Asked.OfType<ChooseTargets>(), x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()) == "Counterspell,Shock");
        Assert.Equal(("Counterspell,Forest", yes ? Zone.Graveyard : Zone.Exile, Zone.Exile, Zone.Exile), (HandOf(game, P1), In(game, pixie), In(game, other), In(game, mine)));
        Assert.Contains("Shock", GraveOf(game, P1));
    }

    [Fact]
    public void Asgardian_Inspiration_lets_you_play_the_top_card_this_turn()
    {
        var game = Start();
        var cards = Deck(game, "Ox:2 Elk:1");
        Play(game, "Asgardian Inspiration", "{R}");
        Assert.Equal(("Ox", true), (ExileOf(game), For(game, cards[0], "{2}")));
        Turn(game, P0);
        Assert.False(For(game, cards[0], "{2}"));
        Play(game, "Asgardian Inspiration", "{R}");
        As(game, cards[1], "{1}");
        Assert.Equal("Elk", Alive(game));
    }

    [Theory]
    [InlineData(false, "{2}", true, Zone.Hand)]
    [InlineData(true, "{2}", true, Zone.Graveyard)]
    [InlineData(false, "{1}", true, Zone.Graveyard)]
    [InlineData(false, "{2}", false, Zone.Graveyard)]
    public void Asgardian_Inspiration_returns_for_noncombat_damage_and_two_mana(bool combat, string mana, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Grave(game, "Asgardian Inspiration");
        var (mine, foe) = (Mine(game), Foe(game));
        Pool(game, mana);
        Hit(game, foe, P1, 1, combat: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Hit(game, mine, P1, 1, combat);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Surging_Aether_ripples_for_its_like(bool yes)
    {
        var game = Start(new Do("Foe|Other", yes: yes));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Deck(game, "Forest Ox:2 Elk:1 Gnu:3");
        var second = Top(game, "Surging Aether");
        Aim(game, "Foe", "Other");
        var it = Play(game, "Surging Aether", "{3}{U}");
        Assert.Equal((yes ? "Hand,Hand" : "Hand,Battlefield", Zone.Graveyard, yes ? Zone.Graveyard : Zone.Library), (Zones(game, foe, other), In(game, it), In(game, second)));
        Assert.Equal(yes ? ("Forest", "Elk,Forest,Forest,Forest,Forest,Gnu,Ox") : ("Surging Aether", "Forest,Forest,Forest,Forest,Forest,Forest,Forest"), (TopOf(game, 1), BottomOf(game, 7)));
    }

    [Theory]
    [InlineData(true, "odd", "Hand,Hand,Battlefield")]
    [InlineData(true, "even", "Battlefield,Battlefield,Hand")]
    [InlineData(false, "even", "Hand,Battlefield,Hand")]
    public void Zimones_Hypothesis_returns_creatures_of_odd_or_even_power(bool counter, string says, string zones)
    {
        var game = Start(new Do("Mine", yes: counter, says: says));
        ObjectId[] all = [Mine(game), Foe(game, 3, 2), Foe(game, 0, 3, "Other")];
        Stone(game, P1);
        Play(game, "Zimone's Hypothesis", "{3}{U}{U}");
        Assert.Equal((zones, "Stone"), (Zones(game, all), string.Join(",", Alive(game, P1).Split(',').Where(x => x == "Stone"))));
    }

    [Theory]
    [InlineData("Shock", "Island", "Island")]
    [InlineData("Shock", "Shock", "")]
    [InlineData("Shock", "", "")]
    public void Extrapolate_the_Impossible_lets_the_opponent_pick_one_of_two_cards(string one, string two, string hand)
    {
        var game = Start(null, new Do("Island"));
        ObjectId[] cards = two == "" ? [Outside(game, one)] : [Outside(game, one), Outside(game, two)];
        Play(game, "Extrapolate the Impossible", "{1}{B}");
        Assert.Equal((hand, hand != "" ? "Outside,Hand" : two != "" ? "Outside,Outside" : "Outside"), (HandOf(game), Zones(game, cards)));
    }

    [Fact]
    public void Extrapolate_the_Impossible_shows_two_different_cards_of_three()
    {
        var game = Start(null, new Do("Shock"));
        Outside(game, "Shock"); Outside(game, "Shock"); Outside(game, "Island");
        Aim(game, "Shock+Shock");
        Play(game, "Extrapolate the Impossible", "{1}{B}");
        Assert.Equal(("Island,Shock", "Shock"), (Offer(game, "", P1), HandOf(game)));
    }

    [Theory]
    [InlineData("Ox", null, "Mine,Ox,Whiskervale Forerunner", "")]
    [InlineData("Ox", "battlefield", "Mine,Whiskervale Forerunner", "Ox")]
    [InlineData("Ox", "reveal", "Mine,Whiskervale Forerunner", "")]
    public void Whiskervale_Forerunner_takes_no_card_where_none_is_revealed(string pick, string no, string alive, string hand)
    {
        var game = Start(new Do(pick, no: no));
        Mine(game);
        var it = Play(game, "Whiskervale Forerunner", "{3}{W}");
        Deck(game, "Forest Ox:3 Elk:4 Forest Forest Gnu:1");
        Aim(game, "Whiskervale Forerunner", pick);
        Cast(game, "Giant Growth");
        Assert.Equal(("6/7", alive, hand, "Gnu"), (PT(game, it), Alive(game), HandOf(game), TopOf(game, 1)));
    }

    [Theory]
    [InlineData("Forest", "Forest", "Elk,Hen,Ox,Rune")]
    [InlineData("", "", "Elk,Forest,Hen,Ox,Rune")]
    public void Paradox_Surveyor_puts_the_rest_away_even_where_nothing_is_taken(string pick, string hand, string bottom)
    {
        var game = Start(new Do(pick, few: pick == ""));
        Deck(game, "Ox:2 Forest Rune:1:Sorcery Hen:3 Elk:1 Gnu:1");
        Aim(game, pick);
        Play(game, "Paradox Surveyor", "{G}{G}{U}");
        Assert.Equal((hand, "Gnu", bottom), (HandOf(game), TopOf(game, 1), BottomOf(game, bottom.Split(',').Length)));
    }

    [Theory]
    [InlineData("Ox", null, "Ox", "")]
    [InlineData("Ox", "battlefield", "", "Ox")]
    [InlineData("Hen", null, "", "Hen")]
    [InlineData("Ox", "reveal", "", "")]
    public void Break_Out_frees_a_cheap_creature_or_takes_one_to_hand(string pick, string no, string alive, string hand)
    {
        var game = Start(new Do(pick, no: no));
        if (no == "reveal") Aim(game, "");
        Deck(game, "Forest Ox:2 Rune:1:Sorcery Forest Forest Hen:3 Gnu:1");
        Play(game, "Break Out", "{R}{G}");
        Assert.Equal((alive, hand, "Gnu"), (Alive(game), HandOf(game), TopOf(game, 1)));
        Assert.Equal(no == "reveal" ? 47 : 46, Library(game));
        if (alive == "") return;
        Assert.Equal("Forest,Forest,Forest,Hen,Rune", BottomOf(game, 5));
        var ox = game.Find("Ox").Id;
        Assert.True(Has(game, ox, "Haste"));
        Turn(game, P1);
        Assert.False(Has(game, ox, "Haste"));
    }

    [Theory]
    [InlineData("Ox|Hen|Forest", false, "Forest,Ox", "Hen,Rune")]
    [InlineData("Forest", true, "Forest", "Hen,Ox,Rune")]
    [InlineData("", true, "", "Forest,Hen,Ox,Rune")]
    public void Gift_of_the_Gargantuan_finds_a_creature_and_a_land(string wants, bool queued, string hand, string bottom)
    {
        var game = Start(new Do(wants, few: wants == ""));
        Deck(game, "Ox:2 Forest Rune:1:Sorcery Hen:3 Gnu:1");
        if (queued && wants != "") Aim(game, "", "Forest");
        Play(game, "Gift of the Gargantuan", "{2}{G}");
        Assert.Equal((hand, "Gnu", bottom), (HandOf(game), TopOf(game, 1), BottomOf(game, bottom.Split(',').Length)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Natural_Selection_sorts_a_players_top_three_or_shuffles(bool shuffle)
    {
        var game = Start(new Do("P1", yes: shuffle));
        Deck(game, "Ox:1 Elk:2 Hen:3 Gnu:4", P1);
        Words(game, P0, "Hen", "Ox");
        Play(game, "Natural Selection", "{G}");
        var shuffled = game.Log.Skip(game.Log.ToList().FindLastIndex(x => x is SpellCast)).OfType<LibraryShuffled>().Any(x => x.Player == P1);
        Assert.Equal((shuffle, 44), (shuffled, Library(game, P1)));
        if (!shuffle) Assert.Equal("Hen,Ox,Elk,Gnu", TopOf(game, 4, P1));
    }

    [Theory]
    [InlineData(false, 2, 4)]
    [InlineData(true, 4, 5)]
    public void Trade_Secrets_goes_on_for_as_long_as_the_opponent_likes(bool again, int theirs, int yours)
    {
        var game = Start(new Do("P1"));
        Of(game).Numbers.Enqueue(4);
        Of(game).Numbers.Enqueue(1);
        if (again) Of(game, P1).Yes.Enqueue(true);
        Of(game, P1).Yes.Enqueue(false);
        Of(game, P1).Yes.Enqueue(false);
        Play(game, "Trade Secrets", "{1}{U}{U}");
        Assert.Equal((theirs, yours), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, true, "Battlefield")]
    [InlineData(true, false, "Hand")]
    [InlineData(false, true, "Hand")]
    public void Ruin_in_Their_Wake_finds_a_basic_land_and_plays_it_beside_Wastes(bool wastes, bool yes, string zone)
    {
        var game = Start(new Do("Island", yes: yes));
        if (wastes) Tire(game, Put(game, "Wastes"));
        else Tire(game, Put(game, "Wastes", P1));
        Deck(game, "Ox:1 Island");
        var it = Held(game, "Ruin in Their Wake");
        Assert.Empty(Now(game, it).Colors);
        As(game, it, "{1}{G}");
        var land = game.State.Player(P0).Library.Concat(game.State.Player(P0).Hand).Concat(game.State.Battlefield.Select(x => x.Id)).Single(x => game.State.Object(x).Card.Name == "Island");
        Assert.Equal((zone, zone == "Battlefield"), (In(game, land).ToString(), Tapped(game, land)));
        Assert.DoesNotContain("Ox", Offer(game));
    }

    [Theory]
    [InlineData("second", "Forest,Foe", "3/3")]
    [InlineData("bottom", "Forest,Forest", "3/3")]
    public void Tricksters_Stratagem_buries_a_creature_as_its_owner_likes_and_yours_connives(string says, string top, string size)
    {
        var game = Start(new Do("Foe|Mine|Junk"), new Do(yes: says == "second"));
        var (mine, foe) = (Mine(game), Foe(game));
        Deck(game, "Forest Forest", P1);
        Junk(game);
        Play(game, "Trickster's Stratagem", "{3}{U}");
        Assert.Equal((top, size, "Junk", 1, 43), (TopOf(game, 2, P1), PT(game, mine), GraveOf(game).Split(',')[0], Hand(game), Library(game, P1)));
        if (says == "bottom") Assert.Equal(foe, game.State.Player(P1).Library[^1]);
    }

    [Fact]
    public void Tricksters_Stratagem_counts_only_the_card_discarded_as_it_connives()
    {
        var game = Start(new Do("Foe|Mine|Island"));
        var mine = Mine(game);
        Foe(game);
        game.Discard(P0, Junk(game));
        Held(game, "Island");
        Play(game, "Trickster's Stratagem", "{3}{U}");
        Assert.Equal(("2/2", "Island,Junk,Trickster's Stratagem"), (PT(game, mine), GraveOf(game)));
    }

    [Fact]
    public void Tricksters_Stratagem_needs_no_creature_of_yours()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Taken(game, Foe(game, name: "Mine"), P0);
        Aim(game, "Foe", "");
        Play(game, "Trickster's Stratagem", "{3}{U}");
        Assert.Equal((Zone.Library, 0, 40), (In(game, foe), Hand(game), Library(game)));
    }

    [Fact]
    public void Warp_World_shuffles_all_permanents_away_and_reveals_as_many_cards()
    {
        var game = Start(null, new Do("Lent"));
        Bare(game, P0);
        Bare(game, P1);
        Mine(game); Stone(game); Tire(game, Put(game, "Forest")); Charm(game);
        var lent = Foe(game, name: "Lent");
        Taken(game, lent, P0);
        Cast(game, "Raise the Alarm", P1);
        Deck(game, "Plains Rune:1:Sorcery", P1);
        var aura = Put(game, "Pacifism", P1);
        game.Emit(new Attached(aura, lent));
        var walker = Walker(game, owner: P1);
        game.Emit(new PoolEmptied(P1));
        Play(game, "Warp World", "{5}{R}{R}{R}");
        Assert.Equal(("Charm,Forest,Mine,Stone", 0), (Alive(game), Library(game)));
        Assert.Equal(("Lent,Pacifism,Plains", "Rune,Walker"), (Alive(game, P1), BottomOf(game, 2, P1)));
        Assert.Equal((2, Zone.Library, lent), (Library(game, P1), In(game, walker), game.State.Object(game.Find("Pacifism").Id).AttachedTo));
    }

    [Fact]
    public void Whims_of_the_Fates_takes_one_pile_of_each_player_at_random()
    {
        HashSet<string> lost = [], theirLoss = [];
        for (var i = 0; i < 24; i++)
        {
            var game = Start();
            game.Reseed(i);
            Mine(game, name: "A"); Stone(game, name: "B"); Charm(game, name: "C");
            Foe(game, name: "D"); Foe(game, name: "E");
            Aim(game, "A", "B");
            AimOf(game, P1, "D+E", "");
            Play(game, "Whims of the Fates", "{5}{R}");
            var gone = GraveOf(game).Split(',').Where(x => x != "Whims of the Fates").ToList();
            lost.Add(Assert.Single(gone));
            Assert.Equal(2, Alive(game).Split(',').Length);
            Assert.Contains(GraveOf(game, P1), new[] { "", "D,E" });
            theirLoss.Add(GraveOf(game, P1));
        }
        Assert.Equal(("A,B,C", 2), (string.Join(",", lost.Order()), theirLoss.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Collision_of_Realms_gives_one_creature_to_who_shuffled_a_nontoken_one(bool theirs)
    {
        var game = Start();
        Bare(game, P0);
        Bare(game, P1);
        Deck(game, "Forest Forest");
        Deck(game, "Ox:1 Forest", P1);
        Mine(game); Mine(game);
        Stone(game);
        Cast(game, "Raise the Alarm", P1);
        if (theirs) Foe(game);
        Play(game, "Collision of Realms", "{6}{R}");
        Assert.Equal(("Mine,Stone", 3), (Alive(game), Library(game)));
        if (!theirs) { Assert.Equal(("", 2), (Alive(game, P1), Library(game, P1))); return; }
        Assert.Contains(Alive(game, P1), new[] { "Foe", "Ox" });
        Assert.Equal(2, Library(game, P1));
    }

    [Fact]
    public void The_Great_Aurora_draws_as_many_as_were_shuffled_and_plays_lands()
    {
        var game = Start(null, new Do(few: true));
        Tire(game, Put(game, "Island"));
        Mine(game);
        Junk(game); Junk(game);
        Cast(game, "Raise the Alarm", P1);
        Foe(game);
        Junk(game, P1);
        game.Emit(new PoolEmptied(P1));
        var it = Play(game, "The Great Aurora", "{6}{G}{G}{G}");
        Assert.Equal((Zone.Exile, 40, 4, 38), (In(game, it), Library(game), Hand(game, P1), Library(game, P1) + 0));
        Assert.Equal((4, ""), (Hand(game) + game.State.Battlefield.Count(x => x.Controller == P0), Alive(game, P1)));
        Assert.All(game.State.Battlefield, x => Assert.Contains("Land", x.Card.Types));
        Assert.DoesNotContain(game.P0().Hand, x => game.State.Object(x).Card.Types.Contains("Land"));
        Assert.NotEmpty(game.State.Battlefield);
    }

    [Theory]
    [InlineData(true, "Foe", "")]
    [InlineData(false, "", "Foe")]
    public void Zoyowas_Justice_shuffles_a_thing_away_and_its_owner_discovers(bool cast, string alive, string hand)
    {
        var game = Start(new Do("Foe"), new Do(yes: cast));
        Bare(game, P1);
        Deck(game, "Plains Big:5", P1);
        Cast(game, "Raise the Alarm", P1);
        foreach (var x in Tokens(game, P1)) Assert.Equal("1/1 White Creature Soldier", Looks(game, x.Id));
        Foe(game, cost: "{2}{G}");
        Charm(game, P1);
        Put(game, "Forest", P1);
        Play(game, "Zoyowa's Justice", "{1}{R}");
        Assert.Equal("Foe", Offer(game, "target"));
        Assert.Equal((alive, hand), (Alive(game, P1).Contains("Foe") ? "Foe" : "", HandOf(game, P1)));
        Assert.Equal((2, 0), (Library(game, P1), Hand(game)));
    }

    [Fact]
    public void Deep_Wood_shields_you_from_attackers_in_the_declare_attackers_step()
    {
        var game = Start();
        var (foe, idle) = (Foe(game), Foe(game, name: "Idle"));
        var mine = Mine(game);
        var it = Held(game, "Deep Wood");
        Turn(game, P1);
        Assert.False(For(game, it, "{1}{G}"));
        Go(game, Step.DeclareAttackers);
        Assert.False(For(game, it, "{1}{G}"));
        Declare(game, foe);
        foreach (var less in TooLittle("{1}{G}")) Assert.False(For(game, it, less));
        As(game, it, "{1}{G}");
        Hit(game, idle, P0, 1, combat: false);
        Hit(game, foe, mine, 1);
        Assert.False(For(game, Held(game, "Deep Wood"), "{G}"));
        Blocks(game);
        Assert.False(For(game, Held(game, "Deep Wood"), "{1}{G}"));
        Strike(game);
        Assert.Equal((19, 1), (Life(game), Damage(game, mine)));
    }

    [Fact]
    public void Emerias_Call_sends_two_Angels_and_keeps_the_others_from_harm()
    {
        var game = Start();
        var mine = Mine(game);
        var angel = Mine(game, type: "Angel", name: "Old");
        var foe = Foe(game);
        Play(game, "Emeria's Call // Emeria, Shattered Skyclave", "{4}{W}{W}{W}");
        var late = Mine(game, name: "Late");
        Assert.Equal(2, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("4/4 White Creature Angel Warrior", "4/4 Flying"), (Looks(game, x.Id), Is(game, x.Id))));
        Assert.Equal("2/2 Indestructible; 2/2; 2/2; 2/2", Is(game, mine, angel, foe, late));
        Turn(game, P1);
        Assert.True(Has(game, mine, "Indestructible"));
        Turn(game, P0);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Theory]
    [InlineData(true, 17, false)]
    [InlineData(false, 20, true)]
    public void Emeria_Shattered_Skyclave_enters_untapped_for_three_life(bool pay, int life, bool tapped)
    {
        var game = Start(new Do(yes: pay));
        var it = Held(game, "Emeria's Call // Emeria, Shattered Skyclave");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it && x.Back), P0);
        Settle(game);
        Assert.Equal((life, tapped), (Life(game), Tapped(game, it)));
        Assert.Equal("W", TapsFor(game, it));
    }

    [Fact]
    public void Glyph_of_Destruction_sets_a_blocking_Wall_ablaze()
    {
        var game = Start();
        var wall = Mine(game, 0, 4, "Wall", "Wall");
        var (plain, idle) = (Mine(game), Mine(game, 0, 4, "Idle", "Wall"));
        var (foe, other) = (Foe(game, 5, 9), Foe(game, name: "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        Assert.Equal("Mine,Wall", string.Join(",", Blocks(game, (wall, foe), (plain, other)).Split(',').Order()));
        Play(game, "Glyph of Destruction", "{R}");
        Assert.Equal(("Wall", "10/4"), (Offer(game), PT(game, wall)));
        Hit(game, other, wall, 9);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Graveyard, 0, "0/4"), (In(game, foe), Damage(game, wall), PT(game, wall)));
        Go(game, Step.End);
        Assert.Equal("Graveyard,Battlefield", Zones(game, wall, idle));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Moonshae_Pixie_draws_for_an_opponent_hurt_in_combat(bool combat, int drawn)
    {
        var game = Start();
        var mine = Mine(game);
        Hit(game, mine, P1, 1, combat);
        Hit(game, mine, P1, 1, combat);
        Hit(game, Foe(game), P0, 1);
        var it = Play(game, "Moonshae Pixie // Pixie Dust", "{3}{U}");
        Assert.Equal((drawn, "2/2 Flying"), (Hand(game), Is(game, it)));
    }

    [Fact]
    public void Pixie_Dust_lifts_three_creatures_and_leaves_the_Pixie_on_an_adventure()
    {
        var game = Start(new Do("Mine|Foe|Other"));
        ObjectId[] three = [Mine(game), Foe(game), Mine(game, name: "Other")];
        var fourth = Mine(game, name: "Fourth");
        var it = Half(game, "Moonshae Pixie // Pixie Dust", "{1}{U}", Game.BackFaceCast);
        Assert.Equal(("2/2 Flying; 2/2 Flying; 2/2 Flying", "2/2", Zone.Exile), (Is(game, three), Is(game, fourth), In(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2; 2/2", Is(game, three));
        Turn(game, P0);
        As(game, it, "{3}{U}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Viviens_Stampede_runs_over_a_player_for_a_card(bool hurt, int drawn)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Play(game, "Vivien's Stampede", "{4}{G}{G}");
        var late = Mine(game, name: "Late");
        Assert.Equal(("Trample,Vigilance", "", 0), (All(game, mine, "Trample", "Vigilance"), All(game, late, "Trample", "Vigilance"), Hand(game)));
        Declare(game, mine, late);
        Assert.Equal(("3/3", "2/2", false), (PT(game, mine), PT(game, late), Tapped(game, mine)));
        if (hurt) Blocks(game); else { Blocks(game, (foe, mine)); game.MoveToZone(late, Zone.Hand, P0); }
        Strike(game);
        var before = Hand(game);
        Go(game, Step.Main2);
        Assert.Equal(before + drawn, Hand(game));
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal((before + drawn, "2/2"), (Hand(game), PT(game, mine)));
    }

    [Fact]
    public void Ambush_lets_blockers_strike_first()
    {
        var game = Start();
        var (mine, idle, foe) = (Mine(game, 3, 1), Mine(game, name: "Idle"), Foe(game, 3, 3));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Play(game, "Ambush", "{3}{R}");
        Assert.Equal("3/1 FirstStrike; 2/2; 3/3", Is(game, mine, idle, foe));
        Strike(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, foe));
        Turn(game, P0);
        Assert.Equal("3/1", Is(game, mine));
    }

    [Theory]
    [InlineData("Foe", "Foe", 17)]
    [InlineData("Stone", "Stone", 18)]
    [InlineData("", "", 20)]
    public void Hit_costs_a_player_an_artifact_or_creature_and_its_mana_value(string pick, string grave, int life)
    {
        var game = Start(new Do("P1"), new Do(pick));
        if (pick != "") { Foe(game, cost: "{2}{G}"); Stone(game, P1); }
        Charm(game, P1);
        Mine(game);
        Play(game, "Hit // Run", "{1}{B}{R}");
        Assert.Equal((grave, life, "Mine"), (GraveOf(game, P1), Life(game, P1), Alive(game)));
        if (pick != "") Assert.Equal("Foe,Stone", Offer(game, "", P1));
    }

    [Fact]
    public void Run_strengthens_your_attackers_by_each_other_attacker()
    {
        var game = Start();
        ObjectId[] three = [Mine(game), Mine(game, 1, 1), Mine(game, 0, 3)];
        var idle = Mine(game);
        Declare(game, three);
        Half(game, "Hit // Run", "{3}{R}{G}", Game.BackFaceCast);
        Assert.Equal("4/2; 3/1; 2/3; 2/2", Is(game, [.. three, idle]));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, three[0]));
    }

    [Fact]
    public void Silkguard_puts_counters_on_x_creatures_and_guards_what_is_modified()
    {
        var game = Start(new Do("Mine|Other"));
        var (mine, other, plain) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Plain"));
        var worn = Mine(game, name: "Worn");
        var (gear, aura, foe) = (Put(game, "Bonesplitter"), Put(game, "Rancor"), Foe(game));
        game.Emit(new Attached(aura, worn));
        Count(game, foe, "+1/+1", 1);
        var stone = Stone(game);
        As(game, "Silkguard", "{2}{G}");
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", mine, other, plain, worn));
        Assert.Equal("True,True,False,True,True,True,False,False", string.Join(",", new[] { mine, other, plain, worn, gear, aura, foe, stone }.Select(x => Has(game, x, "Hexproof"))));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Hexproof"));
    }

    [Fact]
    public void Grind_withers_two_creatures_and_Dust_exiles_the_withered_from_the_graveyard()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine, other) = (Foe(game, 3, 3), Mine(game, 3, 3), Foe(game, name: "Other"));
        var it = Play(game, "Grind // Dust", "{1}{B}");
        Assert.Equal(("1,1,0", "2/2"), (Counted(game, "-1/-1", foe, mine, other), PT(game, foe)));
        Half(game, it, "{3}{W}", Game.BackFaceCast);
        Assert.Equal(("Foe,Mine", "Exile,Exile,Battlefield,Exile"), (Offer(game), Zones(game, foe, mine, other, it)));
        var held = Held(game, "Grind // Dust");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == held && x.Alternative == Game.BackFaceCast);
    }

    [Fact]
    public void Call_a_Surprise_Witness_returns_a_small_creature_as_a_flying_Spirit()
    {
        var game = Start(new Do("Ox"));
        var ox = Grave(game, Body("Ox", cost: "{2}{G}"));
        Grave(game, Body("Big", cost: "{3}{G}"));
        Grave(game, Body("Theirs"), P1);
        Grave(game, Gear);
        Play(game, "Call a Surprise Witness", "{1}{W}");
        Assert.Equal(("Ox", "2/2 Green Creature Bear Spirit", 1, true), (Offer(game), Looks(game, ox), Counters(game, ox, "flying"), Has(game, ox, "Flying")));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear Spirit", Looks(game, ox));
    }

    [Fact]
    public void Boon_of_Safety_shields_a_creature_once_and_scries()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Boon of Safety", "{W}");
        Assert.Equal((1, "1"), (Counters(game, mine, "shield"), Scried(game)));
        Hit(game, foe, mine, 5);
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, mine), Damage(game, mine), Counters(game, mine, "shield")));
        Play(game, "Boon of Safety", "{W}");
        Smash(game, mine);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Counters(game, mine, "shield")));
        Smash(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData("Give", 3, 0)]
    [InlineData("Take", 0, 2)]
    [InlineData("both", 0, 5)]
    public void Give_and_Take_trade_counters_and_cards(string half, int counters, int drawn)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        if (half != "Give") { Count(game, mine, "+1/+1", 2); Count(game, mine, "charge", 1); }
        Half(game, "Give // Take", half == "Give" ? "{2}{G}" : half == "Take" ? "{2}{U}" : "{4}{G}{U}", half == "Give" ? -1 : half == "Take" ? Game.BackFaceCast : Game.FusedCast);
        Assert.Equal((counters, drawn, half == "Give" ? 0 : 1), (Counters(game, mine), Hand(game), Counters(game, mine, "charge")));
        Assert.Equal(half == "Give" ? "Foe,Mine" : "Mine", Offer(game, "target"));
    }

    [Theory]
    [InlineData(true, 17, 43)]
    [InlineData(false, 20, 44)]
    public void Spellshift_turns_a_spell_into_the_next_of_its_library(bool cast, int life, int library)
    {
        var game = Start(new Do(), new Do("P0", yes: cast));
        Deck(game, "Forest Ox:1", P1);
        Top(game, "Volcanic Hammer", P1);
        Deck(game, "Forest", P1);
        Turn(game, P1);
        var spell = As(game, "Divination", "{2}{U}", by: P1, settle: false);
        Play(game, "Spellshift", "{3}{U}");
        Assert.Equal((Zone.Graveyard, 0, life, library), (In(game, spell), Hand(game, P1), Life(game), Library(game, P1)));
        Assert.Contains(game.Log.SkipWhile(x => x is not Countered), x => x is LibraryShuffled { Player: var who } && who == P1);
    }

    [Theory]
    [InlineData(true, 20, 20)]
    [InlineData(false, 18, 18)]
    public void Odds_counters_or_copies_a_spell_by_a_coin(bool heads, int yours, int theirs)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        As(game, "Shock", "{R}", by: P1, settle: false);
        var it = Held(game, "Odds // Ends");
        Aim(game, "Shock", "P1");
        Toss(game, heads);
        Half(game, it, "{U}{R}", -1);
        Assert.Equal((yours, theirs, "Shock"), (Life(game), Life(game, P1), GraveOf(game, P1)));
    }

    [Fact]
    public void Ends_takes_two_attackers_of_the_players_choice()
    {
        var game = Start(new Do("P1"), new Do("B|C|Idle"));
        ObjectId[] all = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"), Foe(game, name: "Idle")];
        Turn(game, P1);
        Declare(game, all[..3]);
        Half(game, "Odds // Ends", "{3}{R}{W}", Game.BackFaceCast);
        Assert.Equal(("A,Idle", "B,C"), (Alive(game, P1), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData(7, 4)]
    [InlineData(1, 1)]
    public void Curse_of_the_Cabal_halves_a_players_permanents(int count, int left)
    {
        var game = Start(new Do("P1"), new Do("Forest|Foe"));
        for (var i = 0; i < count; i++) { if (i < 2) Put(game, "Forest", P1); else Foe(game); }
        Mine(game); Mine(game);
        Play(game, "Curse of the Cabal", "{9}{B}");
        Assert.Equal((left, "Mine,Mine"), (game.State.Battlefield.Count(x => x.Controller == P1), Alive(game)));
        if (count == 7) Assert.Equal("Foe,Forest,Forest", GraveOf(game, P1));
    }

    [Fact]
    public void Curse_of_the_Cabal_suspended_is_put_off_by_sacrifices()
    {
        var game = Start(new Do("P1", yes: true), new Do());
        for (var i = 0; i < 6; i++) Foe(game);
        var mine = Mine(game);
        var it = Half(game, "Curse of the Cabal", "{2}{B}{B}", Game.SuspendCast);
        Assert.Equal(2, Counters(game, it, "time"));
        Of(game, P1).Yes.Enqueue(true);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((4, 5), (Counters(game, it, "time"), game.State.Battlefield.Count(x => x.Controller == P1)));
        Wants(game, "P1", yes: false);
        for (var i = 3; i > 0; i--)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((i, Zone.Battlefield), (Counters(game, it, "time"), In(game, mine)));
        }
        Of(game).Yes.Enqueue(false);
        Of(game).Yes.Enqueue(true);
        Of(game).Yes.Enqueue(true);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, Zone.Graveyard), (game.State.Battlefield.Count(x => x.Controller == P1), In(game, it)));
    }

    [Fact]
    public void Neverending_Torment_exiles_a_card_for_each_in_hand_and_returns_each_upkeep()
    {
        var game = Start(new Do("P1|Ox|Elk|Hen"));
        Deck(game, "Forest Ox:1 Elk:2 Hen:3", P1);
        Junk(game); Junk(game);
        Junk(game, P1);
        Play(game, "Neverending Torment", "{4}{B}{B}");
        Assert.Equal(("Elk,Ox", 42, 40), (ExileOf(game, P1), Library(game, P1), Library(game)));
        Assert.Contains(game.Log.SkipWhile(x => x is not SpellCast), x => x is LibraryShuffled { Player: var who } && who == P1);
        Assert.False(CanCast(game, Held(game, "Shock")));
        game.MoveToZone(game.P0().Hand[0], Zone.Graveyard, P0);
        game.MoveToZone(game.P0().Hand[0], Zone.Graveyard, P0);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Elk,Ox", ExileOf(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Elk,Hen,Ox", ExileOf(game, P1));
        Go(game, Step.Main1);
        Assert.False(CanCast(game, Held(game, "Shock")));
    }

    [Theory]
    [InlineData("Gem", "", 18, "")]
    [InlineData("", "Gear", 18, "")]
    [InlineData("", "Junk", 20, "")]
    [InlineData("", "", 20, "")]
    public void Reckless_Handling_hurts_when_an_artifact_is_discarded(string library, string held, int life, string hand)
    {
        var game = Start();
        if (library != "") Deck(game, "Forest Gem:2:Artifact");
        if (held != "") Held(game, held == "Gear" ? Gear : Trick(name: held));
        Play(game, "Reckless Handling", "{1}{R}");
        Assert.Equal((hand, life, 20), (HandOf(game), Life(game, P1), Life(game)));
        Assert.Equal(string.Join(",", new[] { library + held, "Reckless Handling" }.Where(x => x != "").Order()), GraveOf(game));
    }

    [Fact]
    public void Reckless_Handling_leaves_you_one_of_two()
    {
        var game = Start();
        Deck(game, "Forest Gem:2:Artifact");
        Junk(game);
        Play(game, "Reckless Handling", "{1}{R}");
        Assert.Equal(HandOf(game) == "Junk" ? 18 : 20, Life(game, P1));
        Assert.Contains(HandOf(game), new[] { "Gem", "Junk" });
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    public void Fervent_Mastery_finds_three_discards_three_and_cheaply_lets_them_redraw(bool cheap, int hand)
    {
        var game = Start(new Do("Ox|Elk|Hen"), new Do());
        Deck(game, "Ox:1 Forest Elk:2 Hen:3");
        foreach (var x in new[] { "A", "B", "C" }) Held(game, Trick(name: x), P1);
        Junk(game); Junk(game); Junk(game);
        AimOf(game, P1, "A+B");
        var it = Held(game, "Fervent Mastery");
        As(game, it, cheap ? "{2}{R}{R}" : "{3}{R}{R}", settle: false);
        Settle(game);
        Assert.Equal((hand, 3, 41, cheap ? 38 : 40, cheap ? "A,B" : ""), (Hand(game), Hand(game, P1), Library(game), Library(game, P1), GraveOf(game, P1)));
        Assert.Equal(4, Buried(game));
        Assert.DoesNotContain(game.P0().Library, x => game.State.Object(x).Card.Name is "Ox" or "Elk" or "Hen");
    }

    [Theory]
    [InlineData(true, "Idle,Plains,Plains")]
    [InlineData(false, "Idle")]
    public void Settle_the_Wreckage_exiles_attackers_for_basic_lands(bool yes, string alive)
    {
        var game = Start(new Do("P1"), new Do(yes: yes));
        ObjectId[] foes = [Foe(game), Foe(game, keywords: "Hexproof"), Foe(game, name: "Idle")];
        Turn(game, P1);
        Declare(game, foes[0], foes[1]);
        Play(game, "Settle the Wreckage", "{2}{W}{W}");
        Assert.Equal(("Exile,Exile,Battlefield", alive), (Zones(game, foes), Alive(game, P1)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Plains"), x => Assert.True(x.Tapped));
        Assert.Equal(yes ? 38 : 40, Library(game, P1));
    }

    [Fact]
    public void Scheming_Symmetry_lets_both_put_a_card_on_top()
    {
        var game = Start(new Do("P0|P1|Ox"), new Do("Elk"));
        Deck(game, "Forest Ox:1");
        Deck(game, "Forest Elk:1", P1);
        Play(game, "Scheming Symmetry", "{B}");
        Assert.Equal(("Ox", "Elk", 42, 42, 0), (TopOf(game, 1), TopOf(game, 1, P1), Library(game), Library(game, P1), Hand(game) + Hand(game, P1)));
    }

    [Theory]
    [InlineData("Snow-Covered Forest", 3, 23)]
    [InlineData("Yuna, Grand Summoner", 1, 21)]
    [InlineData("The Eldest Reborn", 0, 20)]
    public void Search_for_Glory_finds_snow_legends_and_sagas_and_heals_for_snow_mana(string wanted, int snow, int life)
    {
        var game = Start(new Do(wanted));
        Deck(game, "Ox:1 Forest");
        foreach (var x in new[] { "Snow-Covered Forest", "Yuna, Grand Summoner", "The Eldest Reborn" }) Top(game, x);
        var it = Held(game, "Search for Glory");
        Lands(game, "Snow-Covered Plains", snow);
        Lands(game, "Plains", 3 - snow);
        As(game, it, "");
        Assert.Equal((wanted, life, "Snow-Covered Forest,The Eldest Reborn,Yuna, Grand Summoner", 44), (HandOf(game), Life(game), Offer(game), Library(game)));
    }
    /// <summary>Who attacked in each combat so far.</summary>
    static string Raided(Game game) => string.Join(" | ", game.Log.OfType<AttackersDeclared>().Where(x => x.Attackers.Count > 0).Select(x => string.Join(",", x.Attackers.Select(y => game.State.Object(y).Card.Name).Order())));

    [Theory]
    [InlineData(false, 18, 4)]
    [InlineData(true, 18, 1)]
    public void Illusionists_Gambit_sends_the_attackers_into_another_combat_but_not_at_you(bool siege, int life, int defense)
    {
        var game = Start(new Do(), new Do(yes: false));
        Lands(game, "Island", 4);
        var battle = Put(game, "Invasion of Mercadia // Kyren Flamewright", P1);
        Settle(game);
        if (!siege) Tire(game, battle);
        var foe = Foe(game, 3, 3);
        var other = Foe(game, name: "Other");
        var it = Held(game, "Illusionist's Gambit");
        Of(game).Plan = (state, act) => state.Step == Step.DeclareBlockers ? act.Options.OfType<CastSpell>().FirstOrDefault(x => x.Card == it) : null;
        foreach (var raid in new[] { "Foe", "Other" }) Of(game, P1).Raids.Enqueue(raid);
        if (!siege) game.MoveToZone(battle, Zone.Exile, P1);
        game.PlayTurn(P1);
        Assert.Equal((life, Zone.Graveyard), (Life(game), In(game, it)));
        Assert.Equal(siege ? "Foe | Foe,Other" : "Foe | Other", Raided(game));
        if (siege) Assert.Equal(defense, Counters(game, battle, "defense"));
        else Assert.Equal((false, true), (Tapped(game, foe), Tapped(game, other)));
    }

    [Fact]
    public void Illusionists_Gambit_is_cast_in_an_opponents_declare_blockers_step_alone()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Held(game, "Illusionist's Gambit");
        Declare(game, mine);
        Blocks(game);
        Assert.False(For(game, it, "{2}{U}{U}"));
        Turn(game, P1);
        Declare(game, foe);
        Assert.False(For(game, it, "{2}{U}{U}"));
        Blocks(game);
        Play(game, "Illusionist's Gambit", "{2}{U}{U}");
        Assert.Equal((false, false), (Tapped(game, foe), game.State.Object(foe).Attacking));
        Go(game, Step.CombatDamage);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Last_Night_Together_gives_two_creatures_a_combat_of_their_own()
    {
        var game = Start(new Do("Ann|Bob"));
        Lands(game, "Mountain", 5);
        Put(game, "Forest");
        ObjectId[] three = [Mine(game, name: "Ann"), Mine(game, name: "Bob"), Mine(game, name: "Cid")];
        var foe = Foe(game, 9, 9);
        var it = Held(game, "Last Night Together");
        var seen = "";
        Of(game).Plan = (state, act) =>
        {
            if (state.Step == Step.BeginCombat && seen == "") seen = Is(game, three);
            return state.Step == Step.Main1 ? act.Options.OfType<CastSpell>().FirstOrDefault(x => x.Card == it) : null;
        };
        foreach (var _ in three) Of(game).Raids.Enqueue("Ann+Bob+Cid");
        game.PlayTurn(P0);
        Assert.Equal(("4/4 Haste,Indestructible,Vigilance; 4/4 Haste,Indestructible,Vigilance; 2/2", "Ann,Bob | Ann,Bob,Cid", 2), (seen, Raided(game), Life(game, P1)));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Last_Night_Together_untaps_the_two()
    {
        var game = Start(new Do("Ann|Bob"));
        ObjectId[] three = [Mine(game, name: "Ann"), Mine(game, name: "Bob"), Mine(game, name: "Cid")];
        Tire(game, three);
        Play(game, "Last Night Together", "{3}{R}{G}");
        Assert.Equal((false, false, true), (Tapped(game, three[0]), Tapped(game, three[1]), Tapped(game, three[2])));
        Turn(game, P1);
        Assert.Equal("4/4; 4/4; 2/2", Is(game, three));
    }

    [Fact]
    public void Coward_cannot_block_and_time_travels()
    {
        var game = Start(new Do("Foe|Mine", says: "remove"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Count(game, mine, "time", 2);
        Play(game, "Coward // Killer", "{1}{R}");
        Assert.Equal(("2/2 Green Creature Bear Coward", 1), (Looks(game, foe), Counters(game, mine, "time")));
        Declare(game, mine);
        Assert.Equal("Other", Blocks(game, (foe, mine), (other, mine)));
        Fresh(game, P1);
        Fresh(game, P0);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, foe));
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Killer_burns_a_creature_and_its_whole_kind()
    {
        var game = Start(new Do("Foe"));
        ObjectId[] all = [Foe(game, 4, 4, type: "Elf Bear"), Mine(game, 4, 4), Foe(game, 4, 4, "Elf", "Elf Druid"), Foe(game, 4, 4, "Druid", "Druid"), Stone(game)];
        Half(game, "Coward // Killer", "{2}{R}{R}", Game.BackFaceCast);
        Assert.Equal("3,3,3,0", string.Join(",", all[..4].Select(x => Damage(game, x))));
    }

    [Theory]
    [InlineData("Ego Erasure", "{2}{U}", "0/2", "0/2", "2/2")]
    [InlineData("Nameless Inversion", "{1}{B}", "5/2", "2/5", "2/2")]
    public void Ego_Erasure_and_Nameless_Inversion_take_every_creature_type(string name, string mana, string foes, string others, string mines)
    {
        var game = Start(new Do("P1|Foe"));
        var inversion = name == "Nameless Inversion";
        var (foe, other, mine) = (Foe(game, 2, inversion ? 5 : 2, type: "Elf Druid"), Foe(game, 2, inversion ? 5 : 2, "Other"), Mine(game));
        var it = Held(game, name);
        Assert.True(Now(game, it).IsOfNamedType("Goblin"));
        Play(game, name, mana);
        Assert.Equal((foes, others, mines), (PT(game, foe), PT(game, other), PT(game, mine)));
        Assert.Equal((0, inversion ? 1 : 0, 1), (Now(game, foe).Subtypes.Count, Now(game, other).Subtypes.Count, Now(game, mine).Subtypes.Count));
        var late = Foe(game, name: "Late");
        Assert.Equal("2/2 Green Creature Bear", Looks(game, late));
        Turn(game, P1);
        Assert.Equal((inversion ? "2/5" : "2/2", 2), (PT(game, foe), Now(game, foe).Subtypes.Count));
    }

    [Fact]
    public void Viridescent_Wisps_paints_a_creature_green_and_draws()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{W}{U}");
        Play(game, "Viridescent Wisps", "{G}");
        Assert.Equal(("3/2 Green Creature Bear", 1), (Looks(game, foe), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/2 White Blue Creature Bear", Looks(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Double_Major_copies_a_creature_spell_without_its_legend(bool legend)
    {
        var game = Start();
        As(game, legend ? Legend("Hero") : Body("Hero", cost: "{W}"), "{W}", settle: false);
        Play(game, "Double Major", "{G}{U}");
        Assert.Equal(("Hero,Hero", 1), (Alive(game), Tokens(game).Count));
        Assert.Empty(Now(game, Tokens(game)[0].Id).Supertypes);
        Assert.Equal(legend ? 1 : 0, game.State.Battlefield.Count(x => Now(game, x.Id).Supertypes.Contains("Legendary")));
    }

    [Theory]
    [InlineData(true, 22, "2")]
    [InlineData(false, 20, "")]
    public void Drag_the_Canal_finds_a_Detective_and_more_after_a_death(bool died, int life, string surveil)
    {
        var game = Start();
        if (!died) Dies(game, Foe(game));
        Turn(game, P0);
        if (died) Dies(game, Foe(game));
        Play(game, "Drag the Canal", "{U}{B}");
        Assert.Equal((life, surveil, died ? "2/2 White Blue Creature Detective, Colorless Artifact Clue" : "2/2 White Blue Creature Detective"), (Life(game), Scried(game, surveil: true), Made(game)));
        if (!died) return;
        Pay(game, Tokens(game).Single(x => x.Card.Types.Contains("Artifact")).Id, "{2}");
        Assert.Equal((1, 1), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(0, "Ann,Boa", "Cid,Dan")]
    [InlineData(1, "Cid,Dan", "Ann,Boa")]
    public void Do_or_Die_destroys_the_pile_the_player_chooses(int pile, string dead, string alive)
    {
        var game = Start(new Do("P1"));
        var boa = Put(game, Named("River Boa") with { Name = "Boa" }, P1);
        Foe(game, name: "Ann"); Foe(game, name: "Cid"); Foe(game, name: "Dan");
        Mine(game);
        Use(game, boa, "regenerate", P1);
        Aim(game, "P1", "Ann+Boa");
        Of(game, P1).Option = pile;
        Play(game, "Do or Die", "{1}{B}");
        Assert.Equal((dead, alive, "Mine"), (GraveOf(game, P1), Alive(game, P1), Alive(game)));
    }

    [Fact]
    public void Word_of_Blasting_destroys_a_Wall_for_good_and_hurts_its_controller()
    {
        var game = Start();
        var wall = Put(game, "Wall of Brambles", P1);
        Foe(game);
        Use(game, wall, "regenerate", P1);
        Play(game, "Word of Blasting", "{1}{R}");
        Assert.Equal(("Wall of Brambles", Zone.Graveyard, "20:17"), (Offer(game), In(game, wall), Lives(game)));
    }

    [Fact]
    public void Seeds_of_Innocence_turns_artifacts_into_life_for_their_controllers()
    {
        var game = Start(null, new Do("Golem"));
        var golem = Put(game, Golem(cost: "{5}"), P1);
        var jar = Put(game, "Welding Jar", P1);
        Use(game, jar, "regenerate", P1);
        Assert.Equal(Zone.Graveyard, In(game, jar));
        Stone(game, P1);
        var lent = Put(game, Thing("Lent", "{4}", "Artifact"), P1);
        Taken(game, lent, P0);
        Mine(game);
        Play(game, "Seeds of Innocence", "{1}{G}{G}");
        Assert.Equal((Zone.Graveyard, "24:27", "Mine", ""), (In(game, golem), Lives(game), Alive(game), Alive(game, P1)));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "")]
    public void Autumns_Veil_keeps_your_spells_from_blue_and_black_counters(bool veil, string alive)
    {
        var game = Start();
        if (veil) Play(game, "Autumn's Veil", "{G}");
        As(game, Body("Ox"), "{1}{G}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(alive, Alive(game));
    }

    [Fact]
    public void Autumns_Veil_hides_your_creatures_from_blue_and_black_spells()
    {
        var game = Start(new Do(), new Do("Mine"));
        var mine = Mine(game, 3, 3);
        var (blue, black, red) = (Held(game, "Unsummon", P1), Held(game, "Doom Blade", P1), Held(game, "Shock", P1));
        As(game, black, "{1}{B}", by: P1, settle: false);
        Play(game, "Autumn's Veil", "{G}");
        Assert.Equal(Zone.Battlefield, In(game, mine));
        black = Held(game, "Doom Blade", P1);
        Assert.Equal((false, false, true), (For(game, blue, "{U}", by: P1), For(game, black, "{1}{B}", by: P1), For(game, red, "{R}", by: P1)));
        Assert.True(For(game, Held(game, "Unsummon"), "{U}") == false);
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        Use(game, pinger, "", P1);
        Assert.Equal(1, Damage(game, mine));
        Turn(game, P1);
        Assert.Equal((true, true), (For(game, blue, "{U}", by: P1), For(game, black, "{1}{B}", by: P1)));
    }

    [Theory]
    [InlineData("Ox+Elk", "Elk,Ox")]
    [InlineData("Hen+Elk", "Hen")]
    [InlineData("Ox+Gnu+Rat", "Gnu,Ox")]
    public void Michelangelos_Technique_brings_two_creatures_of_six_mana_at_most(string pick, string alive)
    {
        var game = Start();
        Deck(game, "Ox:2 Forest Elk:4 Hen:5 Rune:1:Sorcery Gnu:1 Rat:1 Forest Top:1");
        Aim(game, pick);
        Play(game, "Michelangelo's Technique", "{4}{G}");
        Assert.Equal((alive, "Top", "", 47 - alive.Split(',').Length + 2), (Alive(game), TopOf(game, 1), HandOf(game), Library(game)));
    }

    [Fact]
    public void Michelangelos_Technique_sneaks_in_for_an_unblocked_attacker()
    {
        var game = Start(new Do("Ox|Mine"));
        Deck(game, "Ox:2 Forest Forest Forest Forest Forest Forest Forest");
        var (mine, blocked, foe) = (Mine(game), Mine(game, name: "Blocked"), Foe(game));
        Assert.False(For(game, Held(game, "Michelangelo's Technique"), "{3}{G}", "with sneak"));
        game.MoveToZone(game.P0().Hand[0], Zone.Exile, P0);
        Declare(game, mine, blocked);
        Blocks(game, (foe, blocked));
        Way(game, "Michelangelo's Technique", "{3}{G}", "with sneak");
        Assert.Equal(("Mine", "Blocked,Ox"), (HandOf(game), Alive(game)));
    }

    [Theory]
    [InlineData("Forest Ox:1 Elk:1 Hen:1 Gnu:1 Cat:1", "Forest", 2)]
    [InlineData("Forest Ox:1 Island Hen:1 Swamp Cat:1", "Forest,Island", 1)]
    [InlineData("Dog:1 Ox:1 Elk:1 Hen:1 Gnu:1 Cat:1", "", 3)]
    public void Expand_the_Sphere_proliferates_for_each_land_it_lacks(string deck, string lands, int counters)
    {
        var game = Start();
        var stone = Stone(game);
        Count(game, stone, "charge", 1);
        Deck(game, deck + " Top:1");
        Play(game, "Expand the Sphere", "{3}{G}");
        Assert.Equal((lands == "" ? "Stone" : lands + ",Stone", "Top", counters), (Alive(game), TopOf(game, 1), Counters(game, stone, "charge")));
        Assert.All(game.State.Battlefield.Where(x => x.Id != stone), x => Assert.True(x.Tapped));
        Assert.Equal(47 - (lands == "" ? 0 : lands.Split(',').Length), Library(game));
    }

    [Fact]
    public void Revival_Experiment_returns_a_card_of_each_type_for_three_life_each()
    {
        var game = Start(new Do("Ox|Gem|Forest|Rite|Hero"));
        foreach (var (name, type) in new[] { ("Gem", "Artifact"), ("Coin", "Artifact"), ("Rite", "Enchantment"), ("Hero", "Planeswalker"), ("Rune", "Sorcery") }) Grave(game, Thing(name, "{1}", type));
        Grave(game, Body("Ox")); Grave(game, Body("Elk")); Grave(game, "Forest"); Grave(game, "Island");
        Grave(game, Body("Theirs"), P1);
        var it = Play(game, "Revival Experiment", "{4}{B}{G}");
        Assert.Equal(("Coin,Elk,Hero,Island,Rune", "Forest,Gem,Ox,Rite", 5, Zone.Exile), (GraveOf(game), Alive(game), Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("", 20, "")]
    [InlineData("Ox", 17, "Ox")]
    public void Revival_Experiment_costs_nothing_for_what_it_doesnt_return(string pick, int life, string alive)
    {
        var game = Start(new Do(pick, few: true));
        Grave(game, Body("Ox"));
        Grave(game, Gear);
        if (pick == "") Aim(game, "", ""); else Aim(game, "", "Ox");
        Play(game, "Revival Experiment", "{4}{B}{G}");
        Assert.Equal((life, alive), (Life(game), Alive(game)));
    }

    [Fact]
    public void All_Suns_Dawn_returns_a_card_for_each_color()
    {
        var game = Start(new Do("W|U|B|R|G"));
        foreach (var (name, cost) in new[] { ("W", "{W}"), ("WW", "{W}"), ("U", "{U}"), ("B", "{B}"), ("R", "{R}"), ("RR", "{R}"), ("G", "{G}"), ("C", "{1}") }) Grave(game, Trick(cost, name: name));
        Grave(game, Trick("{W}", name: "Theirs"), P1);
        var it = Play(game, "All Suns' Dawn", "{4}{G}");
        Assert.Equal(("B,G,R,U,W", "C,RR,WW", Zone.Exile), (HandOf(game), GraveOf(game), In(game, it)));
    }

    [Theory]
    [InlineData("Both+Dual", "Both,Dual")]
    [InlineData("none", "")]
    public void All_Suns_Dawn_takes_two_of_the_same_two_colors(string pick, string hand)
    {
        var game = Start();
        Grave(game, Trick("{W}{U}", name: "Both"));
        Grave(game, Trick("{W}{U}", name: "Dual"));
        if (pick == "none") Aim(game, "", "", "", "", ""); else Aim(game, "Both", "Dual");
        var it = Play(game, "All Suns' Dawn", "{4}{G}");
        Assert.Equal((hand, Zone.Exile), (HandOf(game), In(game, it)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void Hostile_Negotiations_gives_you_the_pile_the_opponent_chooses(int up, int chosen)
    {
        var game = Start();
        Deck(game, "Ox:1 Elk:1 Hen:1 Cat:1 Dog:1 Rat:1 Top:1");
        Of(game).Option = up;
        Of(game, P1).Option = chosen;
        Play(game, "Hostile Negotiations", "{3}{B}");
        string[] piles = ["Elk,Hen,Ox", "Cat,Dog,Rat"];
        Assert.Equal((piles[chosen], piles[1 - chosen], 17, "Top", ""), (HandOf(game), GraveOf(game).Replace(",Hostile Negotiations", ""), Life(game), TopOf(game, 1), ExileOf(game)));
    }

    [Fact]
    public void Telling_Time_sorts_three_cards_to_hand_top_and_bottom()
    {
        var game = Start();
        Deck(game, "Ox:1 Elk:1 Hen:1 Gnu:1");
        Aim(game, "Elk", "Hen", "Ox");
        Play(game, "Telling Time", "{1}{U}");
        Assert.Equal(("Elk", "Hen,Gnu", "Ox"), (HandOf(game), TopOf(game, 2), BottomOf(game, 1)));
    }

    [Theory]
    [InlineData(true, "Elk,Gnu", "Hen,Ox")]
    [InlineData(false, "Elk", "Forest,Ox")]
    public void A_Little_Chat_keeps_one_of_two_cards_and_again_for_a_sacrifice(bool casualty, string hand, string bottom)
    {
        var game = Start(new Do("Elk|Gnu|Mine", yes: casualty));
        var mine = Mine(game, 1, 1);
        Mine(game, 0, 1, "Weak");
        Deck(game, "Ox:1 Elk:1 Hen:1 Gnu:1 Top:1");
        Play(game, "A Little Chat", "{1}{U}");
        Assert.Equal((hand, bottom, casualty ? Zone.Graveyard : Zone.Battlefield), (HandOf(game), BottomOf(game, 2), In(game, mine)));
        Assert.Equal(casualty ? "Top" : "Hen", TopOf(game, 1));
    }

    [Theory]
    [InlineData("Ox+Hen", "Hen,Ox", "Elk")]
    [InlineData("", "", "Elk,Hen,Ox")]
    public void Thassas_Intervention_looks_at_x_cards_for_two(string pick, string hand, string bottom)
    {
        var game = Start(new Do(says: "look at"));
        Deck(game, "Ox:1 Elk:1 Hen:1 Gnu:1");
        Aim(game, pick);
        As(game, "Thassa's Intervention", "{3}{U}{U}");
        Assert.Equal((hand, bottom, "Gnu"), (HandOf(game), BottomOf(game, bottom.Split(',').Length), TopOf(game, 1)));
    }

    [Theory]
    [InlineData("{4}", "Ox")]
    [InlineData("{3}", "")]
    public void Thassas_Intervention_counters_unless_twice_x_is_paid(string mana, string alive)
    {
        var game = Start(new Do(says: "counter"));
        Turn(game, P1);
        As(game, Body("Ox"), "{1}{G}", by: P1, settle: false);
        As(game, "Thassa's Intervention", "{2}{U}{U}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((alive, alive == "" ? 3 : 0), (Alive(game, P1), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Glimpse_of_Tomorrow_trades_your_permanents_for_the_top_of_your_library()
    {
        var game = Start(new Do("Foe"));
        Bare(game, P0);
        var it = Held(game, "Glimpse of Tomorrow");
        Assert.False(Castable(game, it, "{5}{R}{R}"));
        Half(game, it, "{R}{R}", Game.SuspendCast);
        Assert.Equal(3, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        var foe = Foe(game);
        Cast(game, "Raise the Alarm");
        Mine(game); Charm(game);
        var aura = Put(game, "Pacifism");
        game.Emit(new Attached(aura, foe));
        Deck(game, "Forest Rune:1:Sorcery");
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile, P0);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Charm,Forest,Mine,Pacifism", "Foe", "Rune", 1, Zone.Graveyard), (Alive(game), Alive(game, P1), TopOf(game, 1), Library(game), In(game, it)));
        Assert.Equal(foe, game.State.Object(game.Find("Pacifism").Id).AttachedTo);
    }

    [Fact]
    public void Clear_the_Land_deploys_the_lands_of_five_cards_and_exiles_the_rest()
    {
        var game = Start();
        Deck(game, "Forest Ox:1 Island Rune:1:Sorcery Elk:2 Gnu:1");
        Deck(game, "Ox:1 Swamp Hen:1 Rune:1:Sorcery Elk:2 Gnu:1", P1);
        Play(game, "Clear the Land", "{2}{G}");
        Assert.Equal(("Forest,Island", "Elk,Ox,Rune", "Gnu"), (Alive(game), ExileOf(game), TopOf(game, 1)));
        Assert.Equal(("Swamp", "Elk,Hen,Ox,Rune", "Gnu"), (Alive(game, P1), ExileOf(game, P1), TopOf(game, 1, P1)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }
}
