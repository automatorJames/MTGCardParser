using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 136: cards with an ability no other card has, activated ones most of all.</summary>
public sealed class Parcel136Tests : CardPlay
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

    /// <summary>Whether this can be cast with the mana that is there, restrictions and all.</summary>
    static bool Open(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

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

    /// <summary>Activates an ability with this mana in the pool (hybrid costs, X).</summary>
    static void Act(Game game, ObjectId source, string mana, string text = "", PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(Offered(game, source, mana, text, by), $"not offered for {mana}");
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
    }

    /// <summary>"Bear:20": what was offered by the last choice of objects or players and how many could be taken.</summary>
    static string Asked(Game game, PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault() is { } asked ? $"{string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order())}:{asked.Max}" : null;

    static void Times(int count, Action does)
    {
        for (var i = 0; i < count; i++) does();
    }

    [Fact]
    public void Sunforger_hurls_itself_off_for_a_red_or_white_instant_of_at_most_four()
    {
        var game = Start(new Do("Mine|Lightning Bolt|P1"));
        var mine = Mine(game);
        var bolt = Top(game, "Lightning Bolt");
        Deck(game, "Dear:5:Instant Ox:2");
        Top(game, Trick("{1}{R}", "Sorcery", "Slow"));
        Top(game, Trick("{4}{W}", "Instant", "Costly"));
        Top(game, Trick("{2}{R}{W}", "Instant", "Both"));
        Top(game, Trick("{U}", "Instant", "Blue"));
        var it = Play(game, "Sunforger", "{3}");
        Assert.False(Offered(game, it, "{R}{W}", "search"));
        Pay(game, it, "{3}", "equip");
        Assert.Equal("6/2", PT(game, mine));
        Wants(game, "Lightning Bolt|P1");
        Pay(game, it, "{R}{W}", "search");
        Assert.Equal(("2/2", "Battlefield,Graveyard", "20:17", null), (PT(game, mine), Zones(game, it, bolt), Lives(game), game.State.Object(it).AttachedTo));
        Assert.Contains("Both,Lightning Bolt:1", Offers(game));
        Assert.True(Shuffled(game));
    }

    [Fact]
    public void Cycle_of_Life_makes_a_creature_you_cast_a_seed_until_your_next_upkeep()
    {
        var game = Start(new Do("Cast|Put"));
        Mine(game, 3, 3, "Put");
        var cast = As(game, Creature("Cast", 4, 4), "{1}{G}");
        As(game, Creature("Other", 4, 4), "{1}{G}");
        var it = Play(game, "Cycle of Life", "{1}{G}{G}");
        Count(game, cast, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal((Zone.Hand, "1/2", "Cast,Other:1"), (In(game, it), PT(game, cast), Asked(game)));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal("1/2", PT(game, cast));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("6/6", 2), (PT(game, cast), Counters(game, cast)));
        var again = Put(game, "Cycle of Life");
        Assert.False(Offered(game, again));
    }

    [Fact]
    public void Altanak_draws_when_an_opponent_aims_at_it_and_digs_a_land_up_from_the_hand()
    {
        var game = Start(new Do("Altanak, the Thrice-Called"), new Do("Altanak, the Thrice-Called"));
        var it = Play(game, "Altanak, the Thrice-Called", "{5}{G}{G}");
        Assert.Equal("9/9 Trample", Is(game, it));
        Cast(game, "Shock");
        Assert.Equal(0, Hand(game));
        Cast(game, "Shock", P1);
        Assert.Equal((1, 0, 4), (Hand(game), Hand(game, P1), Damage(game, it)));
        var (land, other) = (Grave(game, "Island"), Grave(game, "Swamp", P1));
        Grave(game, "Shock");
        Wants(game, "Island");
        var second = Held(game, "Altanak, the Thrice-Called");
        Pay(game, second, "{1}{G}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", true, "Island:1"), (Zones(game, second, land, other), Tapped(game, land), Asked(game)));
    }

    [Fact]
    public void Kethis_makes_legends_cheaper_and_lets_those_in_the_graveyard_be_played_this_turn()
    {
        var game = Start(new Do("Fuel|Gas"));
        var it = Play(game, "Kethis, the Hidden Hand", "{W}{B}{G}");
        var (legend, plain) = (Held(game, Legend("Cheap", "{2}{R}")), Held(game, Creature("Plain", cost: "{2}{R}")));
        Assert.Equal((true, false, false), (For(game, legend, "{1}{R}"), For(game, plain, "{1}{R}"), For(game, legend, "{R}")));
        Grave(game, Legend("Fuel"));
        Grave(game, Creature("Bear"));
        Assert.False(Offered(game, it));
        Grave(game, Legend("Gas"));
        var (card, land, bear) = (Grave(game, Legend("Back", "{1}{R}")), Grave(game, "Karakas"), Grave(game, Creature("Common", cost: "{1}{R}")));
        Assert.False(For(game, card, "{1}{R}"));
        Pay(game, it);
        Assert.Equal("Fuel,Gas", ExileOf(game));
        var late = Grave(game, Legend("Late", "{1}{R}"));
        Assert.Equal((true, true, false, false), (For(game, card, "{R}"), CanPlayLand(game, land), For(game, bear, "{1}{R}"), For(game, late, "{1}{R}")));
        As(game, card, "{R}");
        Assert.Equal(Zone.Battlefield, In(game, card));
        Dies(game, card);
        Assert.False(For(game, card, "{1}{R}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanPlayLand(game, land));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    public void Lost_in_Thought_pacifies_a_creature_until_its_controller_exiles_three_cards(int cards, bool free)
    {
        var game = Start(new Do("Prodigal Sorcerer"), new Do("P0"));
        var foe = Put(game, "Prodigal Sorcerer", P1);
        Times(cards, () => Grave(game, "Shock", P1));
        Times(3, () => Grave(game, "Shock"));
        Turn(game, P1);
        Assert.Single(Abilities(game, foe, P1));
        Turn(game, P0);
        var it = Play(game, "Lost in Thought", "{1}{U}");
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Empty(Abilities(game, it));
        Turn(game, P1);
        Assert.Equal((0, free ? 1 : 0), (Abilities(game, foe, P1).Count, Abilities(game, it, P1).Count));
        if (!free) return;
        Act(game, it, "", by: P1);
        Assert.Equal((3, 1, 3), (game.State.Player(P1).Exile.Count, game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count));
        Assert.Single(Abilities(game, foe, P1));
        Assert.Equal("Prodigal Sorcerer", Declare(game, foe));
        Strike(game);
        Turn(game, P0);
        Turn(game, P1);
        Assert.Empty(Abilities(game, foe, P1));
        Assert.Equal("", Declare(game, foe));
    }

    [Fact]
    public void Trenzalore_Clocktower_starts_you_over_once_twelve_counters_are_on_it_and_a_time_lord_is_there()
    {
        var game = Start();
        var it = PlayLand(game, "Trenzalore Clocktower");
        Assert.Equal(("U", 1), (Makes(game, it, Color.Blue), Counters(game, it, "time")));
        game.Emit(new Untapped(it));
        Count(game, it, "time", 10);
        var lord = Put(game, "The Tenth Doctor");
        Assert.False(Offered(game, it, "{1}{U}", "shuffle"));
        Count(game, it, "time", 1);
        Dies(game, lord);
        Assert.False(Offered(game, it, "{1}{U}", "shuffle"));
        Put(game, "The Tenth Doctor");
        var held = Held(game, "Shock");
        var before = Library(game);
        Act(game, it, "{1}{U}", "shuffle");
        Assert.Equal((before + 2 - 7, 7, 0, Zone.Exile, true), (Library(game), Hand(game), game.P0().Graveyard.Count, In(game, it), Shuffled(game)));
        Assert.Equal(1, game.State.Objects.Values.Count(x => x.Id == held && x.Zone is Zone.Hand or Zone.Library && x.Id == held));
    }

    [Fact]
    public void Elixir_shuffles_all_but_the_lands_back_for_as_much_life()
    {
        var game = Start();
        var it = Play(game, "Elixir", "{1}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        ObjectId[] cards = [Grave(game, "Shock"), Grave(game, Bear), Grave(game, "Forest"), Grave(game, "Shock", P1)];
        Pay(game, it, "{5}{T}");
        Assert.Equal(("Library,Library,Graveyard,Graveyard", Zone.Exile, "22:20", true), (Zones(game, cards), In(game, it), Lives(game), Shuffled(game)));
    }

    [Theory]
    [InlineData(4, 40, 4)]
    [InlineData(9, 3, 3)]
    public void Underdark_Rift_buries_a_permanent_as_deep_as_the_die_says(int rolled, int cards, int at)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Charm(game, P1);
        Stone(game, P1);
        foreach (var x in game.State.Player(P1).Library.Skip(cards).ToList()) game.MoveToZone(x, Zone.Exile, P1);
        var it = PlayLand(game, "Underdark Rift");
        Assert.Equal("C", TapsFor(game, it));
        Put(game, "Underdark Rift");
        OnlyAsASorcery(game, it, "{5}");
        Load(game, 10, rolled);
        Act(game, it, "{5}");
        Assert.Equal((at, Zone.Exile, "Foe,Stone:1"), (game.State.Player(P1).Library.IndexOf(foe), In(game, it), Asked(game)));
    }

    [Fact]
    public void Sengir_Nosferatu_hides_as_a_bat_that_brings_back_any_exiled_Nosferatu()
    {
        var game = Start(new Do("Sengir Nosferatu"));
        var it = Play(game, "Sengir Nosferatu", "{3}{B}{B}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Pay(game, it, "{1}{B}");
        var bat = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Exile, "1/2 Black Creature Bat", true), (In(game, it), Looks(game, bat), Has(game, bat, "Flying")));
        game.MoveToZone(it, Zone.Hand);
        var theirs = Put(game, "Sengir Nosferatu", P1, Zone.Exile);
        Pay(game, bat, "{1}{B}");
        Assert.Equal(("Battlefield,Hand", P1, 0), (Zones(game, theirs, it), Whose(game, theirs), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tatsumasa_comes_back_when_its_dragon_dies(bool dies)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Tatsumasa, the Dragon's Fang", "{6}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("7/7", PT(game, mine));
        Pay(game, it, "{6}", "exile");
        var dragon = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Exile, "5/5 Blue Creature Dragon Spirit", true, "2/2"), (In(game, it), Looks(game, dragon), Has(game, dragon, "Flying"), PT(game, mine)));
        if (dies) Dies(game, dragon);
        else game.MoveToZone(dragon, Zone.Exile);
        Settle(game);
        Assert.Equal(dies ? Zone.Battlefield : Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Surveyors_Scope_finds_a_basic_for_a_player_two_lands_ahead(int theirs, int found)
    {
        var game = Start();
        var it = Play(game, "Surveyor's Scope", "{2}");
        Put(game, "Forest");
        Lands(game, "Plains", theirs, P1);
        Pay(game, it, "{T}");
        Assert.Equal((1 + found, 40 - found, Zone.Exile, true), (On(game, "Forest"), Library(game), In(game, it), Shuffled(game)));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped));
    }

    [Fact]
    public void Memory_Vessel_trades_every_hand_for_seven_cards_until_your_next_turn()
    {
        var game = Start();
        var (a, b) = (Deck(game, "Forest Rune:1:Instant A:1 B:1 C:1 D:1 E:1 F:1"), Deck(game, "Plains Rune:1:Instant A:1 B:1 C:1 D:1 E:1 F:1", P1));
        ObjectId[] held = [Held(game, Trick("{1}", "Instant")), Held(game, "Forest"), Held(game, Trick("{1}", "Instant"), P1), Held(game, "Plains", P1)];
        var it = Play(game, "Memory Vessel", "{3}{R}{R}");
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal("Exile,Exile,Library,Exile,Exile,Library,Exile", Zones(game, a[0], a[6], a[7], b[0], b[6], b[7], it));
        Assert.Equal("11000", string.Concat(new[] { a[0], a[1], held[0], held[1], b[1] }.Select(x => CanCast(game, x) ? 1 : 0)));
        Assert.Equal((true, false), (CanCast(game, b[1], P1), CanCast(game, held[2], P1)));
        LandFrom(game, a[0]);
        Turn(game, P1);
        Assert.Equal("11000", string.Concat(new[] { b[0], b[1], held[2], held[3], a[1] }.Select(x => CanCast(game, x, P1) ? 1 : 0)));
        Turn(game, P0);
        Assert.Equal("011", string.Concat(new[] { a[1], held[0], held[1] }.Select(x => CanCast(game, x) ? 1 : 0)));
    }

    [Theory]
    [InlineData("{3}{U}{U}{B}", "UUB")]
    [InlineData("{2}{W/U}", "W")]
    [InlineData("{4}", "")]
    public void Charmed_Pendant_adds_the_colored_mana_of_the_card_it_mills(string cost, string made)
    {
        var game = Start();
        var it = Play(game, "Charmed Pendant", "{4}");
        var card = Top(game, Trick(cost));
        Pay(game, it, "{T}", settle: false);
        Assert.Equal(("", 1, Zone.Graveyard), (Pooled(game), game.State.Stack.Count, In(game, card)));
        Settle(game);
        Assert.Equal(made, Pooled(game));
    }

    [Theory]
    [InlineData("{R}", "Red", 19)]
    [InlineData("{U}", "Red", 17)]
    [InlineData("{1}", "Red", 17)]
    public void Protective_Sphere_stops_a_source_of_the_manas_color(string mana, string wants, int life)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Protective Sphere", "{2}{W}");
        var (red, other) = (Foe(game, name: "Red", cost: "{R}"), Foe(game, name: "Rest", cost: "{R}"));
        Assert.False(Offered(game, it));
        Act(game, it, mana);
        Assert.Equal(19, Life(game));
        Hit(game, red, P0, 1);
        Hit(game, red, P0, 1);
        Assert.Equal(life, Life(game));
        Hit(game, other, P0, 1);
        Assert.Equal(life - 1, Life(game));
        Turn(game, P1);
        Hit(game, red, P0, 1);
        Assert.Equal(life - 2, Life(game));
    }

    [Theory]
    [InlineData("Prodigal Sorcerer")]
    [InlineData("Llanowar Elves")]
    [InlineData("Jace Beleren")]
    public void Deadlock_Trap_taps_a_creature_or_planeswalker_and_silences_it_for_the_turn(string name)
    {
        var game = Start(new Do(name));
        var foe = Put(game, name, P1);
        Stone(game, P1);
        Turn(game, P1);
        bool Able() => Abilities(game, foe, P1).Count > 0 || TapsFor(game, foe) != "";
        Assert.True(Able());
        Turn(game, P0);
        var it = Play(game, "Deadlock Trap", "{3}");
        Assert.Equal((true, 2), (Tapped(game, it), game.P0().Energy));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Pay(game, it, "{T}");
        Assert.Equal((true, 1, $"{name}:1"), (Tapped(game, foe), game.P0().Energy, Asked(game)));
        game.Emit(new Untapped(foe));
        Assert.False(Able());
        Turn(game, P0);
        Turn(game, P1);
        Assert.True(Able());
        game.Emit(new EnergyChanged(P0, -1));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Fertilid_has_the_target_player_fetch_a_basic_for_themselves()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Fertilid", "{2}{G}");
        Assert.Equal("2/2", PT(game, it));
        Top(game, "Karakas", P1);
        Pay(game, it, "{1}{G}");
        Assert.Equal(("1/1", "Plains", "Fertilid", 40), (PT(game, it), Alive(game, P1), Alive(game), Library(game, P1)));
        Assert.Equal((true, true, false), (game.State.Battlefield.Single(x => x.Controller == P1).Tapped, Shuffled(game, P1), Shuffled(game)));
        Wants(game, "P0");
        Pay(game, it, "{1}{G}");
        Assert.Equal((Zone.Graveyard, "Forest"), (In(game, it), Alive(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Myojin_of_Blooming_Dawn_cast_from_the_hand_makes_a_spirit_for_every_permanent(bool cast)
    {
        var game = Start();
        Mine(game);
        Tire(game, Put(game, "Forest"), Put(game, "Forest"));
        Foe(game);
        var it = cast ? Play(game, "Myojin of Blooming Dawn", "{5}{W}{W}{W}") : Enter(game, "Myojin of Blooming Dawn");
        Assert.Equal((cast ? 1 : 0, cast), (Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
        Assert.Equal(cast, Offered(game, it));
        if (!cast) return;
        Pay(game, it);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Colorless Creature Spirit", 4)), Made(game));
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData(11, 2)]
    [InlineData(3, 0)]
    public void Sage_of_Hours_takes_a_turn_for_each_five_counters(int more, int turns)
    {
        var game = Start(new Do("Sage of Hours"), new Do("Sage of Hours"));
        var it = Play(game, "Sage of Hours", "{1}{U}");
        Cast(game, "Giant Growth");
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(1, Counters(game, it));
        Count(game, it, "+1/+1", more);
        Pay(game, it);
        Assert.Equal((0, turns), (Counters(game, it), game.ExtraTurns.Count(x => x == P0)));
        Assert.Equal(turns, game.ExtraTurns.Count);
    }

    [Fact]
    public void Relic_Amulet_charges_with_your_instants_sorceries_and_wizards_and_fires_it_all()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Relic Amulet", "{2}");
        Spell(game, "{1}");
        Spell(game, "{1}", "Sorcery");
        As(game, Creature("Mage", type: "Wizard", cost: "{1}"), "{1}");
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal(3, Counters(game, it, "charge"));
        var foe = Foe(game, 4, 4);
        Pay(game, it, "{2}{T}");
        Assert.Equal((3, 0), (Damage(game, foe), Counters(game, it, "charge")));
    }

    [Fact]
    public void Crucible_of_the_Spirit_Dragon_stores_mana_of_any_colors_for_dragons_alone()
    {
        var game = Start();
        var it = PlayLand(game, "Crucible of the Spirit Dragon");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{1}{T}", "storage");
        Count(game, it, "storage", 4);
        game.Emit(new Untapped(it));
        var (dragon, ox, hellkite) = (Held(game, Creature("Wyrm", type: "Dragon", cost: "{R}{G}")), Held(game, Creature("Ox", cost: "{R}{G}")), Put(game, "Shivan Dragon"));
        Pool(game, "");
        Of(game).Numbers.Enqueue(3);
        Words(game, P0, "Red", "Green", "Red");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("remove", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Empty(game.State.Stack);
        Assert.Equal((2, 3, 0), (Counters(game, it, "storage"), game.P0().RestrictedList.Sum(x => x.Amount), game.P0().Pool.Total));
        Assert.Equal((true, false), (Open(game, dragon), Open(game, ox)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == dragon), P0);
        Settle(game);
        Assert.Equal(1, game.P0().RestrictedList.Sum(x => x.Amount));
        game.Take(Abilities(game, hellkite).Single(), P0);
        Settle(game);
        Assert.Equal(("6/5", 0), (PT(game, hellkite), game.P0().RestrictedList.Sum(x => x.Amount)));
    }

    [Fact]
    public void Clay_Golem_grows_by_its_die_and_goes_berserk_once()
    {
        var game = Start(new Do("Charm|Foe"));
        var (foe, charm) = (Foe(game), Charm(game, P1));
        var it = Play(game, "Clay Golem", "{4}");
        Load(game, 8, 3);
        Pay(game, it, "{6}");
        Assert.Equal(("7/7", "Battlefield,Graveyard"), (PT(game, it), Zones(game, foe, charm)));
        Load(game, 8, 5);
        Pay(game, it, "{6}");
        Assert.Equal(("7/7", Zone.Battlefield), (PT(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("Rogue", "Treasure")]
    [InlineData("Goblin", "")]
    public void Boneyard_Desecrator_gets_a_treasure_for_an_outlaw(string type, string made)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Boneyard Desecrator", "{3}{B}");
        Assert.Equal("3/4 Menace", Is(game, it));
        Assert.False(Offered(game, it, "{1}{B}"));
        var mine = Mine(game, type: type);
        Pay(game, it, "{1}{B}");
        Assert.Equal(("4/5", Zone.Graveyard, made), (PT(game, it), In(game, mine), string.Join(",", Tokens(game).Select(x => x.Card.Name))));
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(4, 0, 2)]
    [InlineData(3, 0, 1)]
    public void Witchs_Oven_bakes_two_foods_of_a_creature_with_toughness_four(int toughness, int counters, int foods)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Witch's Oven", "{1}");
        Assert.False(Offered(game, it));
        var mine = Mine(game, 1, toughness);
        Count(game, mine, "+1/+1", counters);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, foods, foods), (In(game, mine), On(game, "Food"), Tokens(game).Count));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal(("23:20", foods - 1), (Lives(game), On(game, "Food")));
    }

    [Theory]
    [InlineData("Forest", "Forest", "")]
    [InlineData("Forest", "Island", "Foe")]
    [InlineData("Snow-Covered Island", "Island", "")]
    public void Excavator_gives_landwalk_of_the_land_sacrificed(string sacrificed, string theirs, string blocks)
    {
        var game = Start(new Do($"{sacrificed}|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, theirs, P1);
        var it = Play(game, "Excavator", "{2}");
        Put(game, "Karakas");
        Assert.False(Offered(game, it));
        var land = Put(game, sacrificed);
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, land));
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game, (foe, mine)));
    }

    [Theory]
    [InlineData("Shivan Dragon")]
    [InlineData("Ugin, the Spirit Dragon")]
    public void Haven_of_the_Spirit_Dragon_makes_mana_for_dragons_and_returns_one_or_Ugin(string name)
    {
        var game = Start(new Do(name));
        var it = PlayLand(game, "Haven of the Spirit Dragon");
        Assert.Contains("C", TapsFor(game, it));
        var (dragon, ox) = (Held(game, Creature("Wyrm", type: "Dragon", cost: "{R}")), Held(game, Creature("Ox", cost: "{R}")));
        Pool(game, "");
        Assert.Equal((true, false), (Open(game, dragon), Open(game, ox)));
        var card = Grave(game, name);
        Grave(game, name, P1);
        Grave(game, "Jace Beleren");
        Grave(game, Bear);
        Grave(game, Trick() with { Subtypes = ["Dragon"] });
        Pay(game, it, "{2}{T}", "return");
        Assert.Equal(($"{name}:1", "Hand,Graveyard"), (Asked(game), Zones(game, card, it)));
    }

    [Fact]
    public void Littjara_Mirrorlake_mirrors_your_creature_one_counter_larger()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 3, 2, keywords: "Flying");
        Count(game, mine, "+1/+1", 2);
        Foe(game);
        var it = PlayLand(game, "Littjara Mirrorlake");
        Assert.True(Tapped(game, it));
        Assert.Equal("U", TapsFor(game, it));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{2}{G}{G}{U}");
        Act(game, it, "{2}{G}{G}{U}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("4/3 Flying", 1, "Mine", Zone.Graveyard, "Mine:1"), (Is(game, token), Counters(game, token), game.State.Object(token).Card.Name, In(game, it), Asked(game)));
    }

    [Fact]
    public void Moratorium_Stone_rids_the_game_of_a_name()
    {
        var game = Start(new Do("Shock|Plague"));
        var shock = Grave(game, "Shock", P1);
        var it = Play(game, "Moratorium Stone", "{1}");
        Pay(game, it, "{2}{T}", "{t}: exile");
        Assert.Equal(Zone.Exile, In(game, shock));
        game.Emit(new Untapped(it));
        ObjectId[] all = [Grave(game, Creature("Plague"), P1), Grave(game, Creature("Plague")), Mine(game, name: "Plague"), Foe(game, name: "Plague"), Token(game, name: "Plague")];
        ObjectId[] rest = [Held(game, Creature("Plague"), P1), Grave(game, "Forest"), Foe(game)];
        Pay(game, it, "{2}{W}{B}{T}", "sacrifice");
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, all[..4]));
        Assert.Equal(("Hand,Graveyard,Battlefield", Zone.Graveyard, 0), (Zones(game, rest), In(game, it), Tokens(game).Count));
        Assert.Contains("Plague,Plague:1", Offers(game));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Forest"));
    }

    [Theory]
    [InlineData("Island+Swamp+Island+Mountain", 4)]
    [InlineData("Swamp", 1)]
    public void Lodestone_Bauble_stacks_up_to_four_basics_of_one_graveyard_and_its_player_draws(string picks, int count)
    {
        var game = Start();
        ObjectId[] theirs = [Grave(game, "Island", P1), Grave(game, "Swamp", P1), Grave(game, "Island", P1), Grave(game, "Mountain", P1), Grave(game, "Plains", P1), Grave(game, "Karakas", P1)];
        Grave(game, "Forest");
        var it = As(game, "Lodestone Bauble", "");
        Aim(game, picks);
        Pay(game, it, "{1}{T}", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Settle(game);
        Assert.Equal((count, 40 + count, 40), (theirs.Count(x => In(game, x) == Zone.Library), Library(game, P1), Library(game)));
        Assert.Equal(string.Join(",", picks.Split('+').Order()), string.Join(",", TopOf(game, count, P1).Split(',').Order()));
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Forest", 0)]
    [InlineData("", 1)]
    public void Lodestone_Bauble_gives_its_user_the_card_in_the_other_players_upkeep(string picks, int left)
    {
        var game = Start();
        Grave(game, "Forest");
        var it = As(game, "Lodestone Bauble", "");
        Aim(game, picks, "P0");
        Act(game, it, "{1}");
        Assert.Equal(left, game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Forest"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Twitching_Doll_fills_with_nests_and_hatches_a_spider_for_every_counter()
    {
        var game = Start();
        var it = Play(game, "Twitching Doll", "{1}{G}");
        Assert.Equal("2/2 Artifact Creature Spider Toy".Replace("2/2 ", "2/2 Green "), Looks(game, it));
        Words(game, P0, "Blue");
        Assert.Equal((1, 1), (Makes(game, it)?.Length, Counters(game, it, "nest")));
        game.Emit(new Untapped(it));
        Count(game, it, "nest", 1);
        Count(game, it, "+1/+1", 1);
        OnlyAsASorcery(game, it, "", "sacrifice");
        Act(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, string.Join(", ", Enumerable.Repeat("2/2 Green Creature Spider", 3))), (In(game, it), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Reach")));
    }

    [Fact]
    public void Generator_Servant_hastens_the_creature_its_mana_pays_for()
    {
        var game = Start();
        var it = Play(game, "Generator Servant", "{1}{R}");
        Assert.Equal("CC", Makes(game, it));
        Assert.Equal(Zone.Graveyard, In(game, it));
        var (one, two) = (Held(game, Creature("One", cost: "{1}")), Held(game, Creature("Two", cost: "{1}")));
        foreach (var card in new[] { one, two })
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
            Settle(game);
        }
        var late = As(game, Creature("Late", cost: "{1}"), "{1}");
        Assert.Equal("1,1,0", string.Join(",", new[] { one, two, late }.Select(x => Has(game, x, "Haste") ? 1 : 0)));
        Turn(game, P1);
        Assert.False(Has(game, one, "Haste"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Wings_of_Hubris_fly_too_close_to_the_sun(bool stolen)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, keywords: "Flying"));
        var it = Play(game, "Wings of Hubris", "{2}");
        Pay(game, it, "{1}", "equip {1}");
        Assert.True(Has(game, mine, "Flying"));
        Pay(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, false), (In(game, it), Has(game, mine, "Flying")));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal("20:18", Lives(game));
        if (stolen) Taken(game, mine, P1);
        Go(game, Step.End);
        Assert.Equal(stolen ? "Battlefield,Battlefield" : "Graveyard,Battlefield", Zones(game, mine, foe));
    }

    [Fact]
    public void Mount_Doom_spares_two_creatures_and_destroys_the_rest()
    {
        var game = Start();
        var it = PlayLand(game, "Mount Doom");
        Assert.Equal(("B", "19:20"), (Makes(game, it, Color.Black), Lives(game)));
        game.Emit(new Untapped(it));
        Act(game, it, "{1}{B}{R}", "1 damage to each opponent");
        Assert.Equal("19:19", Lives(game));
        game.Emit(new Untapped(it));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Two"), Foe(game, name: "Three", keywords: "Shroud"), Stone(game)];
        Assert.False(Offered(game, it, "{5}{B}{R}", "choose"));
        var ring = Put(game, Thing("Ring", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, P0);
        OnlyAsASorcery(game, it, "{5}{B}{R}", "choose");
        Aim(game, "Mine+Three");
        Act(game, it, "{5}{B}{R}", "choose");
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield,Battlefield", "Graveyard,Graveyard"), (Zones(game, all), Zones(game, it, ring)));
    }

    [Fact]
    public void Forensic_Researcher_untaps_a_friend_or_taps_a_stranger_for_evidence()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Forensic Researcher", "{2}{U}");
        Assert.False(Offered(game, it, text: "untap"));
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, name: "Other");
        Tire(game, mine, foe);
        Pay(game, it, "{T}", "untap");
        Assert.Equal((false, true, "Mine:1"), (Tapped(game, mine), Tapped(game, foe), Asked(game)));
        game.Emit(new Untapped(it));
        game.Emit(new Untapped(foe));
        Grave(game, Trick("{2}", name: "Clue"));
        Grave(game, Trick("{5}", name: "Clue"), P1);
        Assert.False(Offered(game, it, text: "evidence"));
        Grave(game, Trick("{1}", name: "Hint"));
        Pay(game, it, "{T}", "evidence");
        Assert.Equal((true, "Clue,Hint", "Foe,Other:1"), (Tapped(game, foe), ExileOf(game), Offers(game).Last(x => x.Contains("Foe"))));
    }

    [Theory]
    [InlineData("{3}", 0)]
    [InlineData("{1}", 2)]
    [InlineData("", 3)]
    public void North_Pole_Patrol_bends_water_with_the_help_of_creatures_and_artifacts(string mana, int helpers)
    {
        var game = Start(new Do("Foe|Helper"));
        var it = Play(game, "North Pole Patrol", "{2}{U}");
        var foe = Foe(game);
        var mine = Mine(game, name: "Spent");
        Tire(game, mine);
        Pay(game, it, "{T}", "untap");
        Assert.False(Tapped(game, mine));
        Tire(game, mine);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{2}", "tap target"));
        ObjectId[] all = [.. Enumerable.Range(0, helpers).Select(x => x == 0 ? Stone(game, name: "Helper") : Mine(game, name: "Helper"))];
        Act(game, it, mana, "{3}");
        Assert.Equal((true, helpers, true), (Tapped(game, foe), all.Count(x => Tapped(game, x)), Tapped(game, it)));
    }

    [Fact]
    public void Pit_Automaton_powers_abilities_and_copies_the_next_exhaust()
    {
        var game = Start(new Do("Foe|Other"));
        var it = Play(game, "Pit Automaton", "{2}");
        Assert.Equal("0/4 Defender", Is(game, it));
        var (foe, other, ox) = (Foe(game, 9, 9), Foe(game, 9, 9, "Other"), Held(game, Creature("Ox", cost: "{1}")));
        var forge = Put(game, "Mishra's Factory");
        game.Emit(new Tapped(forge));
        Pool(game, "");
        Assert.Equal((false, true), (Open(game, ox), Offered(game, forge, text: "becomes")));
        var loot = Put(game, "Loot, the Pathfinder");
        Pay(game, it, "{2}{T}", "copy it");
        Pay(game, loot, "{G}{T}", "three mana", left: 3);
        game.Emit(new Untapped(loot));
        Aim(game, "Foe", "Other");
        Pay(game, loot, "{R}{T}", "3 damage");
        Assert.Equal((3, 3), (Damage(game, foe), Damage(game, other)));
        game.Emit(new Untapped(loot));
        Pay(game, loot, "{U}{T}", "draw");
        Assert.Equal(3, Hand(game) - 1);
    }

    [Fact]
    public void Pit_Automaton_waits_for_an_exhaust_ability_this_turn_alone()
    {
        var game = Start();
        var (it, loot) = (Put(game, "Pit Automaton"), Put(game, "Loot, the Pathfinder"));
        Pay(game, it, "{2}{T}", "copy it");
        Wants(game, "P1");
        Use(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal("20:19", Lives(game));
        Turn(game, P1);
        Pay(game, loot, "{U}{T}", "draw");
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Pentarch_Paladin_destroys_permanents_of_the_color_chosen()
    {
        var game = Start(new Do("Foe", says: "Red"));
        var (foe, mine, stone, blocker) = (Foe(game, cost: "{R}"), Mine(game, cost: "{R}{W}"), Stone(game, P1), Foe(game, 3, 3, "Blocker", cost: "{W}"));
        var it = Play(game, "Pentarch Paladin", "{2}{W}{W}{W}");
        Pay(game, it, "{W}{W}{T}");
        Assert.Equal(("Foe,Mine:1", "Graveyard,Battlefield,Battlefield"), (Asked(game), Zones(game, foe, mine, stone)));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Blocks(game, (blocker, it));
        Assert.Equal("2/2", PT(game, blocker));
    }

    [Fact]
    public void Detection_Tower_sees_through_their_hexproof_but_not_shroud_or_your_own()
    {
        var game = Start(new Do("Foe|Late|P1"));
        var (foe, hidden) = (Foe(game, 9, 9, keywords: "Hexproof"), Foe(game, name: "Hidden", keywords: "Shroud"));
        Put(game, "Aegis of the Gods", P1);
        var it = PlayLand(game, "Detection Tower");
        Assert.Equal("C", TapsFor(game, it));
        Cast(game, "Shock");
        Assert.Equal(("Aegis of the Gods,P0:1", 0), (Asked(game), Damage(game, foe)));
        Put(game, "Aegis of the Gods", P1);
        Pay(game, it, "{1}{T}");
        Foe(game, name: "Late", keywords: "Hexproof");
        Cast(game, "Shock");
        Assert.Equal(("Aegis of the Gods,Foe,Late,P0,P1:1", 2), (Asked(game), Damage(game, foe)));
        Assert.True(Has(game, foe, "Hexproof"));
        Cast(game, "Shock", P1);
        Turn(game, P1);
        Turn(game, P0);
        Cast(game, "Shock");
        Assert.DoesNotContain("Foe", Asked(game));
    }

    [Theory]
    [InlineData(7, "6 6 6 6 6 6 6", true, 7)]
    [InlineData(3, "6 3 4", false, 2)]
    public void Luck_Bobblehead_rolls_for_treasure_and_wins_with_seven_sixes(int count, string rolls, bool wins, int treasures)
    {
        var game = Start();
        var it = Play(game, "Luck Bobblehead", "{3}");
        Assert.Equal("WUBRG", string.Concat(TapsFor(game, it).OrderBy(x => "WUBRG".IndexOf(x))));
        Times(count - 1, () => Put(game, Thing("Bobble", "{3}", "Artifact") with { Subtypes = ["Bobblehead"] }, P0));
        Put(game, Thing("Bobble", "{3}", "Artifact") with { Subtypes = ["Bobblehead"] }, P1);
        Load(game, 6, [.. rolls.Split(' ').Select(int.Parse)]);
        Pay(game, it, "{1}{T}");
        Assert.Equal((treasures, wins), (On(game, "Treasure"), game.State.Over && game.State.Winner == P0));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fire_Nation_Palace_lends_firebending(bool basic)
    {
        var game = Start(new Do("Mine"));
        if (basic) Tire(game, Put(game, "Plains"));
        else Tire(game, Put(game, "Karakas"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Foe(game);
        var it = PlayLand(game, "Fire Nation Palace");
        Assert.Equal((!basic, "R"), (Tapped(game, it), TapsFor(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{R}{T}");
        Assert.Equal("Mine,Other:1", Asked(game));
        Pool(game, "");
        var before = game.Log.Count;
        Declare(game, mine, other);
        Assert.Equal(4, game.Log.Skip(before).OfType<ManaAdded>().Where(x => x.Color == Color.Red && x.Player == P0).Sum(x => x.Amount));
        Strike(game);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Aladdins_Lamp_grants_the_best_of_x_cards_for_the_next_draw()
    {
        var game = Start();
        var it = Play(game, "Aladdin's Lamp", "{10}");
        var cards = Deck(game, "A:1 B:1 C:1 D:1");
        Assert.False(Offered(game, it));
        Of(game).Numbers.Enqueue(3);
        Aim(game, "B");
        Act(game, it, "{3}");
        Assert.Equal((0, "A"), (Hand(game), TopOf(game, 1)));
        Draws(game, 1);
        Assert.Equal(("B", "D", "A,C"), (HandOf(game), TopOf(game, 1), BottomOf(game, 2)));
        Draws(game, 1);
        Assert.Equal(("B,D", 42), (HandOf(game), Library(game)));
        game.Emit(new Untapped(it));
        Act(game, it, "{3}");
        Turn(game, P1);
        Deck(game, "A:1 B:1 C:1 D:1");
        Draws(game, 1);
        Assert.Equal("B", TopOf(game, 1));
    }

    [Theory]
    [InlineData("White", "WWW")]
    [InlineData("Blue", "U")]
    [InlineData("Green", "")]
    public void Nykthos_adds_mana_equal_to_your_devotion(string color, string made)
    {
        var game = Start(new Do(says: color));
        Put(game, Thing("Charm", "{1}{W}{W}", "Enchantment"), P0);
        Put(game, Thing("Stone", "{2}{W/U}", "Artifact"), P0);
        Put(game, Thing("Theirs", "{W}{W}{G}", "Enchantment"), P1);
        var it = PlayLand(game, "Nykthos, Shrine to Nyx");
        Assert.Equal("C", TapsFor(game, it));
        Pool(game, "{2}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("devotion")), P0);
        Assert.Empty(game.State.Stack);
        Assert.Equal((made, true), (Pooled(game), Tapped(game, it)));
    }

    [Fact]
    public void Loki_turns_your_other_creatures_into_copies_of_the_chosen_one_for_the_turn()
    {
        var game = Start(new Do("King"));
        var king = Put(game, Legend("King") with { Power = 5, Toughness = 5, Keywords = ["Flying"] }, P0);
        ObjectId[] others = [Mine(game), Mine(game, name: "Two")];
        var foe = Foe(game);
        var it = Play(game, "Loki, Lord of Misrule", "{3}{U}");
        Count(game, others[0], "+1/+1", 1);
        Pay(game, it, "{U}{T}");
        Assert.Equal(4, Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Count);
        Assert.Equal("5/5 Flying; 6/6 Flying; 5/5 Flying; 5/5 Flying; 2/2", Is(game, king, others[0], others[1], it, foe));
        Assert.Equal((true, false, false), (Now(game, king).Supertypes.Contains("Legendary"), Now(game, it).Supertypes.Contains("Legendary"), Now(game, others[0]).Supertypes.Contains("Legendary")));
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, king, it, others[0], others[1]));
        Turn(game, P1);
        Assert.Equal("3/4; 3/3; 2/2", Is(game, it, others[0], others[1]));
    }

    [Theory]
    [InlineData("A+B", "D,E", "A,B,F")]
    [InlineData("", "A,B", "D,E,F")]
    public void Scroll_Rack_trades_cards_of_the_hand_for_the_top_of_the_library(string picks, string hand, string library)
    {
        var game = Start();
        var it = Play(game, "Scroll Rack", "{2}");
        Held(game, Creature("A"));
        Held(game, Creature("B"));
        Deck(game, "D:1 E:1 F:1");
        Aim(game, picks);
        Pay(game, it, "{1}{T}");
        Assert.Equal((hand, library, 0, 0), (HandOf(game), string.Join(",", TopOf(game, 3).Split(',').Order()), game.P0().Exile.Count, game.Log.OfType<Drew>().Count(x => x.Player == P0)));
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "Foe,Late")]
    public void The_Black_Gate_shuts_out_the_creatures_of_the_player_with_the_most_life(bool pay, string blocks)
    {
        var game = Start(new Do("Mine", yes: pay));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = PlayLand(game, "The Black Gate");
        Assert.Equal((!pay, pay ? 17 : 20, "B"), (Tapped(game, it), Life(game), TapsFor(game, it)));
        game.Emit(new Untapped(it));
        if (!pay) Gain(game, 1);
        Pay(game, it, "{1}{B}{T}");
        Gain(game, -10, P1);
        var late = Foe(game, name: "Late");
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game, (foe, mine), (late, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Isochron_Scepter_casts_copies_of_the_instant_it_holds(bool yes)
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var bolt = Held(game, "Lightning Bolt");
        Held(game, Trick("{2}{U}", "Instant", "Dear"));
        Held(game, Trick("{U}", "Sorcery", "Slow"));
        var it = Play(game, "Isochron Scepter", "{2}");
        Assert.Equal((Zone.Exile, "Dear,Slow"), (In(game, bolt), HandOf(game)));
        if (!yes) Wants(game, "P1", yes: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal((yes ? "20:17" : "20:20", Zone.Exile, yes ? 1 : 0), (Lives(game), In(game, bolt), game.Log.OfType<SpellCast>().Count() - 1));
        game.Emit(new Untapped(it));
        game.MoveToZone(bolt, Zone.Hand);
        Wants(game, "P1");
        Pay(game, it, "{2}{T}");
        Assert.Equal(yes ? "20:17" : "20:20", Lives(game));
    }

    [Theory]
    [InlineData("", "5/3 Black Creature Vampire")]
    [InlineData("Indestructible", "")]
    public void Kalitas_bleeds_a_creature_into_a_vampire_of_its_size(string keyword, string made)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 2, keywords: keyword);
        var it = Play(game, "Kalitas, Bloodchief of Ghet", "{5}{B}{B}");
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{B}{B}{B}{T}");
        Assert.Equal((made, keyword == "" ? Zone.Graveyard : Zone.Battlefield), (Made(game), In(game, foe)));
    }

    [Fact]
    public void Feldon_builds_a_lifelike_artifact_of_the_dead_until_the_end_step()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Feldon of the Third Path", "{1}{R}{R}");
        var dead = Grave(game, Body("Dead", 5, 4, "Giant", "{4}{R}", "Trample"));
        Grave(game, Creature("Theirs"), P1);
        Grave(game, "Shock");
        Pay(game, it, "{2}{R}{T}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("5/4 Red Artifact Creature Giant", "5/4 Haste,Trample", "Dead:1", Zone.Graveyard), (Looks(game, token), Is(game, token), Asked(game), In(game, dead)));
        Assert.Equal("Dead", Declare(game, token));
        Strike(game);
        Assert.Single(Tokens(game));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(199, false)]
    public void Whtz_reads_for_less_if_the_deck_began_with_two_hundred_cards(int cards, bool free)
    {
        var game = Start();
        Times(cards - 41, () => Put(game, Bear, P0, Zone.Library));
        var it = Play(game, "Whtz, the Bibliophile", "{1}{W}{U}");
        Assert.Equal(free, Offered(game, it, "{2}"));
        Assert.Equal(free, Offered(game, it, ""));
        Act(game, it, free ? "" : "{3}");
        Assert.Equal(("21:20", 1, true), (Lives(game), Hand(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Big+Theirs", "9/9 Blue Creature Zombie")]
    [InlineData("Big", "5/5 Blue Creature Zombie")]
    [InlineData("", "")]
    public void Stitcher_Geralf_sews_up_to_two_milled_creatures_together(string picks, string made)
    {
        var game = Start();
        var it = Play(game, "Stitcher Geralf", "{3}{U}{U}");
        Top(game, Creature("Theirs", 4, 1), P1);
        var (small, rune, big) = (Top(game, Creature("Small", 1, 1)), Top(game, Trick()), Top(game, Creature("Big", 5, 1)));
        Grave(game, Creature("Old", 7, 7));
        Aim(game, picks);
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((made, "Big,Small,Theirs:2"), (Made(game), Asked(game)));
        Assert.Equal((picks.Contains("Big") ? Zone.Exile : Zone.Graveyard, "Graveyard,Graveyard"), (In(game, big), Zones(game, small, rune)));
    }

    [Fact]
    public void Sly_Instigator_goads_a_creature_that_cannot_be_blocked_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Sly Instigator", "{3}{U}");
        Pay(game, it, "{U}{T}");
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.True(game.State.Object(foe).Attacking);
        Assert.Equal("", Blocks(game, (mine, foe)));
        Strike(game);
        Assert.Equal("18:20", Lives(game));
        Turn(game, P0);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.False(game.State.Object(foe).Attacking);
        game.Emit(new Untapped(foe));
        Go(game, Step.Main2);
        Declare(game, foe);
        Assert.Equal("Mine", Blocks(game, (mine, foe)));
    }

    [Fact]
    public void Floodpits_Drowner_stuns_and_later_drags_the_stunned_into_the_library_with_it()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        var it = Play(game, "Floodpits Drowner", "{1}{U}");
        Assert.Equal(("2/1 Flash,Vigilance", true, 1, "Foe,Other:1"), (Is(game, it), Tapped(game, foe), Counters(game, foe, "stun"), Asked(game)));
        Turn(game, P0);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal(("Library,Library,Battlefield", 41, 41, true, true), (Zones(game, it, foe, other), Library(game), Library(game, P1), Shuffled(game), Shuffled(game, P1)));
        Assert.Equal("Foe:1", Asked(game));
    }

    [Fact]
    public void Floodpits_Drowner_stays_where_its_target_is_no_longer_stunned()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Floodpits Drowner", "{1}{U}");
        Pay(game, it, "{1}{U}{T}", settle: false);
        Count(game, foe, "stun", -1);
        Settle(game);
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Mirror_of_the_Forebears_reflects_a_creature_of_the_type_for_the_turn()
    {
        var game = Start(new Do("Mine", says: "Giant"));
        var mine = Mine(game, 4, 5, type: "Giant", keywords: "Flying");
        Mine(game, name: "Ox", type: "Ox");
        Foe(game, name: "Theirs", type: "Giant");
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Mirror of the Forebears", "{2}");
        Pay(game, it, "{1}");
        Assert.Equal(("4/5 Green Artifact Creature Giant", true, "Mine:1"), (Looks(game, it), Has(game, it, "Flying"), Asked(game)));
        Assert.Equal("Mine", Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name);
        Assert.Empty(Abilities(game, it));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Autumn_Willow_opens_up_to_one_player_for_the_turn()
    {
        var game = Start(new Do("Autumn Willow|P0"), new Do("Autumn Willow|P0"));
        var it = Play(game, "Autumn Willow", "{4}{G}{G}");
        Assert.Equal("4/4 Shroud", Is(game, it));
        Mine(game);
        Cast(game, "Giant Growth");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it, "{G}");
        Cast(game, "Giant Growth");
        Cast(game, "Giant Growth", P1);
        Assert.Equal("7/7", PT(game, it));
        Turn(game, P1);
        Cast(game, "Giant Growth");
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Together_Forever_supports_two_and_returns_one_that_dies_this_turn(bool now)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, third) = (Mine(game), Foe(game), Mine(game, name: "Third"));
        var it = Play(game, "Together Forever", "{W}{W}");
        Assert.Equal("1,1,0", Counted(game, "+1/+1", mine, foe, third));
        Wants(game, "Foe");
        Pay(game, it, "{1}");
        Assert.Equal("Foe,Mine:1", Asked(game));
        Count(game, foe, "+1/+1", -1);
        if (!now) Turn(game, P1);
        Dies(game, foe);
        Dies(game, mine);
        Assert.Equal((now ? Zone.Hand : Zone.Graveyard, Zone.Graveyard), (In(game, foe), In(game, mine)));
        if (now) Assert.Contains(foe, game.State.Player(P1).Hand);
    }

    [Fact]
    public void Kargan_Intimidator_chooses_each_mode_once_a_turn_and_cowards_do_not_block_warriors()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        var it = Play(game, "Kargan Intimidator", "{1}{R}");
        Words(game, P0, "+1/+1");
        Pay(game, it, "{1}");
        Assert.Equal("4/2", PT(game, it));
        Words(game, P0, "coward");
        Pay(game, it, "{1}");
        Assert.Equal((true, 2), (Now(game, foe).Subtypes.Contains("Coward"), Of(game).Asked.OfType<ChooseOne>().Last().Options.Count(x => !x.Contains("no mode", StringComparison.OrdinalIgnoreCase))));
        Wants(game, "Kargan Intimidator");
        Pay(game, it, "{1}");
        Assert.True(Has(game, it, "Trample"));
        Assert.False(Offered(game, it, "{1}"));
        var ox = Mine(game, name: "Ox");
        Declare(game, it, ox);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false, true), (Now(game, foe).Subtypes.Contains("Coward"), Has(game, it, "Trample"), Offered(game, it, "{1}")));
    }

    [Fact]
    public void Snow_Fortress_shoots_at_ground_attackers_coming_for_you()
    {
        var game = Start();
        var it = Play(game, "Snow Fortress", "{5}");
        Pay(game, it, "{1}", "+1/+0");
        Pay(game, it, "{1}", "+0/+1");
        Assert.Equal("1/5 Defender", Is(game, it));
        var walker = Walker(game);
        var (foe, flyer, idle, other) = (Foe(game, 1, 2), Foe(game, name: "Flyer", keywords: "Flying"), Foe(game, name: "Idle"), Foe(game, name: "Raider"));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{3}", "damage"));
        Declare(game, foe, flyer);
        Pay(game, it, "{3}", "damage");
        Assert.Equal((1, "Foe:1"), (Damage(game, foe), Asked(game) ?? "Foe:1"));
        Strike(game);
        Of(game, P1).At = walker;
        Go(game, Step.Main2);
        Declare(game, other);
        Assert.True(game.State.Object(other).Attacking);
        Assert.False(Offered(game, it, "{3}", "damage"));
        Assert.False(Tapped(game, idle));
    }

    [Fact]
    public void Giant_Slug_slides_over_a_land_type_chosen_at_your_next_upkeep()
    {
        var game = Start(new Do(says: "Plains"));
        var (it, foe) = (Play(game, "Giant Slug", "{1}{B}"), Foe(game));
        Put(game, "Plains", P1);
        Pay(game, it, "{5}");
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("1/1", Is(game, it));
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Single(Of(game).Asked.OfType<ChooseOne>());
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("1/1", Is(game, it));
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Single(Of(game).Asked.OfType<ChooseOne>());
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData(true, "Graveyard,Battlefield,Battlefield,Battlefield,Battlefield")]
    [InlineData(false, "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Steel_Hellkite_destroys_what_costs_x_of_the_player_it_hit(bool hits, string zones)
    {
        var game = Start();
        ObjectId[] all = [Foe(game, cost: "{2}"), Foe(game, name: "Dear", cost: "{3}"), Mine(game, cost: "{2}"), Put(game, "Plains", P1), Token(game, P1)];
        var it = Play(game, "Steel Hellkite", "{6}");
        Pay(game, it, "{2}", "+1/+0");
        Assert.Equal("6/5 Flying", Is(game, it));
        if (hits) Fight(game, [it]);
        else Hit(game, it, P1, 5, combat: false);
        Of(game).Numbers.Enqueue(2);
        Act(game, it, "{2}", "{x}");
        Assert.Equal(zones, Zones(game, all));
        Assert.False(Offered(game, it, "{2}", "{x}"));
        if (!hits) return;
        Turn(game, P1);
        Turn(game, P0);
        Of(game).Numbers.Enqueue(3);
        Act(game, it, "{3}", "{x}");
        Assert.Equal(Zone.Battlefield, In(game, all[1]));
    }

    [Fact]
    public void Steel_Hellkite_with_x_of_nothing_destroys_tokens_but_no_land()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Put(game, "Plains", P1), Token(game, P1)];
        var it = Put(game, "Steel Hellkite");
        Fight(game, [it]);
        Of(game).Numbers.Enqueue(0);
        Act(game, it, "", "{x}");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, 0), (In(game, all[0]), In(game, all[1]), Tokens(game, P1).Count));
    }

    [Fact]
    public void Lumbering_Laundry_airs_their_face_down_creatures_for_the_turn()
    {
        var game = Start();
        ObjectId Hidden()
        {
            var id = Put(game, Creature("Hidden"), P1, Zone.Library);
            game.Manifest(id, P1);
            Settle(game);
            return id;
        }
        bool Known(ObjectId id) => game.State.Object(id).IsKnownTo(P0);
        var it = Way(game, "Lumbering Laundry", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Unmask(game, it, "{5}");
        Assert.Equal("4/5", PT(game, it));
        var old = Hidden();
        Assert.False(Known(old));
        Pay(game, it, "{2}");
        Assert.Equal((true, true), (Known(old), Known(Hidden())));
        Turn(game, P1);
        Assert.False(Known(Hidden()));
    }

    [Fact]
    public void Tyvar_taps_friends_to_be_safe_and_lifts_all_by_the_greatest_power()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Tyvar, the Pummeler", "{1}{G}{G}");
        Assert.False(Offered(game, it, "", "indestructible"));
        var (mine, big) = (Mine(game), Mine(game, 5, 1, "Big"));
        Foe(game, 9, 9);
        Pay(game, it, "", "indestructible");
        Assert.Equal("TTU", Turned(game, it, mine, big));
        Smash(game, it);
        Assert.Equal((Zone.Battlefield, false), (In(game, it), Has(game, mine, "Indestructible")));
        Pay(game, it, "{3}{G}{G}", "+x/+x");
        Assert.Equal("8/8 Indestructible; 7/7; 10/6", Is(game, it, mine, big));
        Turn(game, P1);
        Assert.Equal("3/3; 2/2; 5/1", Is(game, it, mine, big));
    }

    [Fact]
    public void Bronze_Cudgels_hit_harder_every_time_this_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var (it, twin) = (Play(game, "Bronze Cudgels", "{1}"), Put(game, "Bronze Cudgels"));
        Pay(game, it, "{2}", "+x/+0");
        Pay(game, it, "{1}", "equip");
        Assert.Equal("2/2", PT(game, mine));
        Pay(game, it, "{2}", "+x/+0");
        Assert.Equal("4/2", PT(game, mine));
        Pay(game, twin, "{1}", "equip");
        Pay(game, twin, "{2}", "+x/+0");
        Assert.Equal("5/2", PT(game, mine));
        Pay(game, it, "{2}", "+x/+0");
        Assert.Equal("8/2", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Pay(game, it, "{2}", "+x/+0");
        Assert.Equal("3/2", PT(game, mine));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(0, true)]
    public void Custodi_Peacekeeper_has_noted_no_draft_and_taps_only_what_has_no_power(int power, bool tapped)
    {
        var game = Start();
        var foe = Foe(game, power, 4);
        var it = Play(game, "Custodi Peacekeeper", "{2}{W}");
        if (tapped) Pay(game, it, "{W}{T}");
        Assert.Equal((tapped, false), (Tapped(game, foe), Offered(game, it, "{W}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sigardian_Paladin_shines_once_you_have_put_a_counter_on_a_creature(bool yours)
    {
        var game = Start(new Do("Foe|Mine"), new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sigardian Paladin", "{2}{G}{W}");
        Assert.Equal("4/4", Is(game, it));
        Assert.False(Offered(game, it, "{1}{G}{W}"));
        Cast(game, "Battlegrowth", yours ? P0 : P1);
        Assert.Equal((yours ? "4/4 Lifelink,Trample" : "4/4", 1), (Is(game, it), Counters(game, foe)));
        Count(game, mine, "+1/+1", 1);
        Wants(game, "Foe|Mine");
        Pay(game, it, "{1}{G}{W}");
        Assert.Equal(("3/3 Lifelink,Trample", "3/3"), (Is(game, mine), Is(game, foe)));
        Turn(game, P1);
        Assert.Equal("4/4; 3/3", Is(game, it, mine));
    }

    [Fact]
    public void Kindred_Boon_makes_the_chosen_kind_indestructible_while_divine()
    {
        var game = Start(new Do("Mine", says: "Elf"));
        var (mine, ox, theirs) = (Mine(game, type: "Elf"), Mine(game, name: "Ox"), Foe(game, type: "Elf"));
        Mine(game, name: "Other", type: "Elf");
        var it = Play(game, "Kindred Boon", "{2}{W}{W}");
        Pay(game, it, "{1}{W}");
        Count(game, theirs, "divinity", 1);
        Count(game, ox, "divinity", 1);
        Assert.Equal("Mine,Other:1", Asked(game));
        Assert.Equal("2/2 Indestructible; 2/2 Indestructible; 2/2", Is(game, mine, ox, theirs));
        Dies(game, it);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Soulfire_Grand_Master_takes_the_next_spell_from_the_hand_back()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var it = Play(game, "Soulfire Grand Master", "{1}{W}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        Cast(game, "Shock", P1);
        Assert.Equal("20:18", Lives(game));
        Act(game, it, "{2}{U}{R}");
        var (bolt, second) = (Cast(game, "Lightning Bolt"), Cast(game, "Lightning Bolt"));
        Assert.Equal(("Hand,Graveyard", "26:12"), (Zones(game, bolt, second), Lives(game)));
        Act(game, it, "{2}{R}{R}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(Zone.Graveyard, In(game, As(game, bolt, "{R}")));
    }

    [Fact]
    public void Soulfire_Grand_Master_does_not_save_a_countered_spell_nor_the_one_after_it()
    {
        var game = Start(new Do("P1"), new Do("Lightning Bolt"));
        var it = Put(game, "Soulfire Grand Master");
        Act(game, it, "{2}{U}{U}");
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(("20:20", Zone.Graveyard), (Lives(game), In(game, bolt)));
        Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Shock")));
    }

    [Fact]
    public void Soltari_Guerrillas_turn_their_next_blow_on_a_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        var it = Play(game, "Soltari Guerrillas", "{2}{R}{W}");
        Assert.Equal("3/2 Shadow", Is(game, it));
        Act(game, it, "");
        Fight(game, [it], (foe, it));
        Assert.Equal(("20:20", 3, Zone.Battlefield), (Lives(game), Damage(game, foe), In(game, it)));
        game.Emit(new Untapped(it));
        Go(game, Step.Main2);
        Fight(game, [it]);
        Assert.Equal(("20:17", 3), (Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Foraging_Wickermaw_makes_a_color_and_wears_it_for_the_turn()
    {
        var game = Start();
        var card = Deck(game, "Ox:3")[0];
        Aim(game, "Ox");
        var it = Play(game, "Foraging Wickermaw", "{2}");
        Assert.Equal(("1", "1/3 Colorless Artifact Creature Scarecrow"), (Scried(game, surveil: true), Looks(game, it)));
        Words(game, P0, "Blue");
        Assert.Equal(("U", "1/3 Blue Artifact Creature Scarecrow"), (Makes(game, it, mana: "{1}"), Looks(game, it)));
        Assert.Null(Makes(game, it, mana: "{1}"));
        Turn(game, P1);
        Assert.Equal("1/3 Colorless Artifact Creature Scarecrow", Looks(game, it));
        Assert.Contains(In(game, card), new[] { Zone.Graveyard, Zone.Library });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Genju_of_the_Realm_wakes_its_land_and_returns_when_it_dies(bool yes)
    {
        var game = Start(new Do("Forest", yes: yes));
        Tire(game, Put(game, "Karakas"));
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        var it = Play(game, "Genju of the Realm", "{W}{U}{B}{R}{G}");
        Pay(game, it, "{2}");
        Assert.Equal(("8/12 Colorless Creature Land Forest Spirit", "8/12 Trample", true), (Looks(game, land), Is(game, land), Now(game, land).Supertypes.Contains("Legendary")));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
        Dies(game, land);
        Assert.Equal(yes ? Zone.Hand : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Walking_Bulwark_sends_a_wall_to_fight_with_its_toughness()
    {
        var game = Start(new Do("Wall"));
        Mine(game);
        var it = Play(game, "Walking Bulwark", "{1}");
        Assert.Equal("0/3 Defender", Is(game, it));
        OnlyAsASorcery(game, it, "{2}");
        var wall = As(game, Body("Wall", 1, 5, "Wall", "{1}", "Defender"), "{1}");
        Assert.Equal("", Declare(game, wall));
        game.Emit(new CombatEnded());
        Go(game, Step.Main1);
        Pay(game, it, "{2}");
        Assert.Equal(("Walking Bulwark,Wall:1", "1/5 Defender,Haste"), (Asked(game), Is(game, wall)));
        Fight(game, [wall, it]);
        Assert.Equal("20:15", Lives(game));
        Turn(game, P1);
        Assert.False(Has(game, wall, "Haste"));
    }

    [Theory]
    [InlineData("Ox", 3, Zone.Battlefield)]
    [InlineData("Ox", 4, Zone.Graveyard)]
    [InlineData("Rune", 0, Zone.Graveyard)]
    public void Grenzo_digs_from_the_bottom(string name, int power, Zone zone)
    {
        var game = Start(new Do(number: 1));
        var it = As(game, "Grenzo, Dungeon Warden", "{1}{B}{R}");
        Assert.Equal("3/3", PT(game, it));
        var card = Put(game, name == "Ox" ? Creature("Ox", power, 1) : Trick(), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(card).Add(card)));
        Pay(game, it, "{2}");
        Assert.Equal((zone, 40), (In(game, card), Library(game)));
    }

    [Fact]
    public void Brutal_Hordechief_drains_for_each_attacker_and_chooses_the_blocks()
    {
        var game = Start();
        ObjectId[] band = [Mine(game), Mine(game, 5, 5, "Big")];
        var (foe, idle) = (Foe(game), Foe(game, name: "Idle"));
        var it = Play(game, "Brutal Hordechief", "{3}{B}");
        Act(game, it, "{3}{R}{W}");
        Declare(game, band);
        Assert.Equal("22:18", Lives(game));
        foreach (var (mind, blocks) in new[] { (Of(game), new[] { (foe, band[1]), (idle, band[1]) }), (Of(game, P1), [(foe, band[0])]) }) mind.Rest.Blocking = blocks;
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareBlockers]);
        Settle(game);
        Assert.Equal((band[1], band[1]), (game.State.Object(foe).Blocking, game.State.Object(idle).Blocking));
        Strike(game);
        Assert.Equal("22:16", Lives(game));
        Declare(game, Foe(game, name: "Theirs"));
        Assert.Equal("22:16", Lives(game));
    }

    [Fact]
    public void Ashling_the_Pilgrim_burns_all_the_third_time_alone()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        var it = Play(game, "Ashling the Pilgrim", "{1}{R}");
        Count(game, it, "+1/+1", 2);
        Count(game, it, "indestructible", 1);
        Pay(game, it, "{1}{R}");
        Pay(game, it, "{1}{R}");
        Assert.Equal(("5/5", "20:20"), (PT(game, it), Lives(game)));
        Pay(game, it, "{1}{R}");
        Assert.Equal(("1/1", "15:15", 5, 5, 5), (PT(game, it), Lives(game), Damage(game, mine), Damage(game, foe), Damage(game, it)));
        Pay(game, it, "{1}{R}");
        Assert.Equal(("2/2", "15:15"), (PT(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Impromptu_Raid_throws_the_top_creature_into_battle_until_the_end_step(bool creature)
    {
        var game = Start();
        var it = As(game, "Impromptu Raid", "{3}{R}");
        var card = Top(game, creature ? Creature("Ox", 5, 5) : Trick());
        Act(game, it, "{2}{G}");
        Assert.Equal(creature ? Zone.Battlefield : Zone.Graveyard, In(game, card));
        if (!creature) return;
        Assert.Equal("5/5 Haste", Is(game, card));
        Fight(game, [card]);
        Assert.Equal("20:15", Lives(game));
        Go(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Fact]
    public void Fathom_Feeder_eats_from_their_library()
    {
        var game = Start();
        var it = Play(game, "Fathom Feeder", "{U}{B}");
        Assert.Equal("1/1 Colorless Creature Drone Eldrazi", Looks(game, it));
        Assert.True(Has(game, it, "Deathtouch"));
        Deck(game, "Ox:1 Elk:1", P1);
        Fight(game, [it]);
        Assert.Equal("Ox", ExileOf(game, P1));
        Pay(game, it, "{3}{U}{B}");
        Assert.Equal(("Elk,Ox", "", 1, 0), (ExileOf(game, P1), ExileOf(game), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Svogthos_rises_as_large_as_your_graveyard_has_creatures()
    {
        var game = Start();
        var it = PlayLand(game, "Svogthos, the Restless Tomb");
        Assert.Equal("C", TapsFor(game, it));
        Grave(game, Creature("Ox"));
        Grave(game, Creature("Elk"));
        Grave(game, "Shock");
        Grave(game, Creature("Ox"), P1);
        Tire(game, it);
        Pay(game, it, "{3}{B}{G}");
        Assert.Equal("2/2 Black Green Creature Land Plant Zombie", Looks(game, it));
        Grave(game, Creature("Ant"));
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Fact]
    public void Stronghold_Overseer_strengthens_the_shadows_and_weakens_the_rest()
    {
        var game = Start();
        var (mine, shade, foe) = (Mine(game), Foe(game, name: "Shade", keywords: "Shadow"), Foe(game));
        var it = Play(game, "Stronghold Overseer", "{3}{B}{B}{B}");
        Assert.Equal("5/5 Flying,Shadow", Is(game, it));
        Pay(game, it, "{B}{B}");
        var late = Mine(game, name: "Late");
        Assert.Equal("6/5 Flying,Shadow; 1/2; 3/2 Shadow; 1/2; 2/2", Is(game, it, mine, shade, foe, late));
        Turn(game, P1);
        Assert.Equal("5/5 Flying,Shadow; 2/2; 2/2 Shadow; 2/2", Is(game, it, mine, shade, foe));
    }

    [Fact]
    public void Garth_casts_a_copy_of_each_of_six_old_cards_once()
    {
        var game = Start(new Do("Foe"));
        game.CardNamed = Named;
        var (foe, black) = (Foe(game), Foe(game, name: "Night", cost: "{B}"));
        Stone(game, P1);
        var it = Play(game, "Garth One-Eye", "{W}{U}{B}{R}{G}");
        void Choose(string name, string mana)
        {
            game.Emit(new Untapped(it));
            Words(game, P0, name);
            Act(game, it, mana, left: Pool0(mana));
        }
        int Pool0(string mana) => Symbols(mana).Sum(x => int.TryParse(x, out var n) ? n : 1);
        Choose("Terror", "{1}{B}");
        Assert.Equal((Zone.Graveyard, 6), (In(game, foe), Of(game).Asked.OfType<ChooseOne>().First(x => x.Options.Any(y => y.Contains("Terror"))).Options.Count));
        Choose("Black Lotus", "");
        Assert.Equal((1, 0), (On(game, "Black Lotus"), game.P0().Graveyard.Count));
        Choose("Shivan Dragon", "{4}{R}{R}");
        Assert.Equal("5/5 Red Creature Dragon", Made(game).Split(", ").Single(x => x.Contains("Dragon")));
        Assert.DoesNotContain(Of(game).Asked.OfType<ChooseOne>().Last(x => x.Options.Any(y => y.Contains("Shivan"))).Options, x => x.Contains("Terror") || x.Contains("Lotus"));
        Assert.Equal(Zone.Battlefield, In(game, black));
    }

    [Theory]
    [InlineData(true, "Graveyard,Battlefield")]
    [InlineData(false, "Battlefield,Battlefield")]
    public void Dwarven_Sea_Clan_drowns_a_fighter_of_an_island_player_at_end_of_combat(bool stays, string zones)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Dwarven Sea Clan", "{2}{R}");
        var (foe, idle) = (Foe(game), Foe(game, name: "Idle"));
        Turn(game, P1);
        Declare(game, foe);
        Assert.False(Offered(game, it));
        var island = Put(game, "Island", P1);
        Pay(game, it, "{T}", settle: false);
        if (!stays) game.MoveToZone(island, Zone.Hand);
        Settle(game);
        Assert.Equal(0, Damage(game, foe));
        Go(game, Step.DeclareBlockers);
        Go(game, Step.CombatDamage);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Go(game, Step.EndCombat);
        Assert.Equal(zones, Zones(game, foe, idle));
        if (stays) return;
        game.Emit(new Untapped(it));
        Put(game, "Island", P1);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(true, "Graveyard,Battlefield")]
    [InlineData(false, "Battlefield,Graveyard")]
    public void Mogg_Assassin_leaves_it_to_a_coin(bool won, string zones)
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Mogg Assassin", "{2}{R}");
        Pay(game, it, "{T}", settle: false);
        Assert.Equal("Foe,Mine,Mogg Assassin:1", Asked(game, P1));
        Toss(game, won);
        Settle(game);
        Assert.Equal(zones, Zones(game, foe, mine));
    }

    [Fact]
    public void Abyssal_Harvester_keeps_one_nightmare_of_a_creature_that_died_this_turn()
    {
        var game = Start(new Do("Old|Fresh|Mine"));
        Grave(game, Creature("Old"));
        var it = Play(game, "Abyssal Harvester", "{1}{B}{B}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, it));
        var (fresh, mine) = (Foe(game, 4, 3, "Fresh", "Giant", "{R}", "Flying"), Mine(game));
        var (bad, good) = (Mine(game, name: "Dream", type: "Nightmare"), Put(game, Body("Dreamt", type: "Nightmare") with { IsToken = true }, P0));
        Dies(game, fresh);
        Dies(game, mine);
        Pay(game, it, "{T}");
        Assert.Equal(("4/3 Red Creature Giant Nightmare", Zone.Exile, Zone.Battlefield, "Fresh,Mine:1"), (Made(game), In(game, fresh), In(game, bad), Asked(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal("2/2 Green Creature Bear Nightmare", Made(game));
        Assert.Null(game.State.Object(good) is { Zone: Zone.Battlefield } ? "there" : null);
    }

    [Fact]
    public void Guardian_Archon_guards_you_and_one_permanent_from_the_opponent_once()
    {
        var game = Start(new Do("Mine"), new Do("Mine|P0"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Guardian Archon", "{4}{W}{W}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Act(game, it, "");
        Hit(game, foe, P0, 2);
        Hit(game, foe, mine, 2);
        Hit(game, foe, it, 1);
        Assert.Equal((20, 0, 1), (Life(game), Damage(game, mine), Damage(game, it)));
        Cast(game, "Shock", P1);
        Assert.Equal((false, 20), (Offer(game, who: P1).Contains("Mine") || Offer(game, who: P1).Contains("P0"), Life(game)));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal((18, false), (Life(game), Offered(game, it)));
    }

    [Theory]
    [InlineData(2, 1, true)]
    [InlineData(1, 1, false)]
    public void Cavernous_Maw_wakes_among_three_other_caves(int buried, int there, bool can)
    {
        var game = Start();
        var cave = Thing("Cave", "{0}", "Land") with { Subtypes = ["Cave"] };
        var it = PlayLand(game, "Cavernous Maw");
        Assert.Equal("C", TapsFor(game, it));
        Times(buried, () => Grave(game, cave));
        Times(there, () => Put(game, cave, P0));
        Put(game, cave, P1);
        Grave(game, cave, P1);
        Assert.Equal(can, Offered(game, it, "{2}"));
        if (!can) return;
        Tire(game, it);
        Pay(game, it, "{2}");
        Assert.Equal("3/3 Colorless Creature Land Cave Elemental", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("Colorless Land Cave", Looks(game, it));
    }

    [Fact]
    public void Close_Encounter_strikes_with_a_creature_of_yours_or_a_warped_card()
    {
        var game = Start();
        var foe = Foe(game, 1, 20);
        Put(game, Creature("Exiled", 9, 9), P0, Zone.Exile);
        var it = Held(game, "Close Encounter");
        Assert.False(For(game, it, "{1}{G}"));
        var shepherd = As(game, "Starfield Shepherd", "{1}{W}", "with warp");
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, shepherd));
        As(game, it, "{1}{G}");
        Assert.Equal(3, Damage(game, foe));
        var mine = Mine(game, 4, 4);
        Aim(game, "Foe", "Mine");
        As(game, "Close Encounter", "{1}{G}", settle: false);
        Count(game, mine, "+1/+1", 1);
        Dies(game, mine);
        Settle(game);
        Assert.Equal(8, Damage(game, foe));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("Ox", 4)]
    public void Monstrous_Emergence_strikes_with_a_creature_of_yours_or_one_shown(string chosen, int damage)
    {
        var game = Start();
        var foe = Foe(game, 9, 9);
        var it = Held(game, "Monstrous Emergence");
        Held(game, "Shock");
        Assert.False(For(game, it, "{1}{G}"));
        Mine(game);
        var ox = Held(game, Creature("Ox", 4, 1));
        Aim(game, "Foe", chosen);
        As(game, it, "{1}{G}");
        Assert.Equal((damage, Zone.Hand), (Damage(game, foe), In(game, ox)));
    }

    [Fact]
    public void Roar_of_Endless_Song_brings_two_elephants_and_doubles_the_herd()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 3), Foe(game));
        var it = Play(game, "Roar of Endless Song", "{2}{G}{U}{R}");
        Assert.Equal("5/5 Green Creature Elephant", Made(game));
        Count(game, it, "lore", 1);
        Assert.Equal("5/5 Green Creature Elephant, 5/5 Green Creature Elephant", Made(game));
        Count(game, mine, "+1/+1", 1);
        Count(game, it, "lore", 1);
        Assert.Equal(("10/10 Green Creature Elephant, 10/10 Green Creature Elephant", "6/8", "2/2", Zone.Graveyard), (Made(game), PT(game, mine), PT(game, foe), In(game, it)));
        Turn(game, P1);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Theory]
    [InlineData(9, "Graveyard,Graveyard,Battlefield", 3)]
    [InlineData(10, "Battlefield,Graveyard,Battlefield", 3)]
    [InlineData(20, "Battlefield,Graveyard,Battlefield", 6)]
    public void Thunderwave_rolls_for_whom_it_spares(int rolled, string zones, int damage)
    {
        var game = Start(new Do("Mine"));
        ObjectId[] all = [Mine(game, 3, 3), Foe(game, 3, 3), Foe(game, 3, 7, "Big")];
        Load(game, 20, rolled);
        As(game, "Thunderwave", "{2}{R}{R}");
        Assert.Equal((zones, damage, 0), (Zones(game, all), Damage(game, all[2]), In(game, all[0]) == Zone.Battlefield ? Damage(game, all[0]) : 0));
    }

    [Fact]
    public void Thunderwave_may_spare_nobody()
    {
        var game = Start(new Do(few: true, yes: false));
        var (mine, foe) = (Mine(game), Foe(game));
        Load(game, 20, 15);
        As(game, "Thunderwave", "{2}{R}{R}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
    }

    [Theory]
    [InlineData("Ghoul", "Ox", true)]
    [InlineData("Ox", "Ghoul", true)]
    [InlineData("Ox", "Ghoul", false)]
    public void The_Mimeoplasm_joins_two_dead_creatures(string copied, string other, bool yes)
    {
        var game = Start(new Do($"{copied}|{other}", yes: yes));
        ObjectId[] dead = [Grave(game, Body("Ghoul", 3, 1, "Zombie", "{B}", "Menace"), P1), Grave(game, Body("Ox", 5, 4, "Ox", "{W}", "Vigilance"))];
        Grave(game, "Shock");
        var it = Play(game, "The Mimeoplasm", "{2}{B}{G}{U}");
        Assert.Equal(!yes ? "Graveyard,Graveyard,Graveyard" : "Battlefield,Exile,Exile", Zones(game, [it, .. dead]));
        if (!yes) return;
        Assert.Equal(copied == "Ox" ? ("8/7 Vigilance", 3, "Ox") : ("8/6 Menace", 5, "Ghoul"), (Is(game, it), Counters(game, it), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
    }

    [Fact]
    public void The_Mimeoplasm_needs_two_dead_creatures()
    {
        var game = Start();
        var dead = Grave(game, Creature("Ghoul"));
        var it = Play(game, "The Mimeoplasm", "{2}{B}{G}{U}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, dead));
    }

    [Fact]
    public void Aeve_storms_in_with_copies_that_are_not_legendary()
    {
        var game = Start();
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        var it = Play(game, "Aeve, Progenitor Ooze", "{2}{G}{G}{G}");
        Assert.Equal(("2/2 Green Creature Ooze, 3/3 Green Creature Ooze", "4/4"), (Made(game), PT(game, it)));
        Assert.Equal((true, 2), (Now(game, it).Supertypes.Contains("Legendary"), Tokens(game).Count(x => !Now(game, x.Id).Supertypes.Contains("Legendary"))));
    }

    [Theory]
    [InlineData("{2}{R}{G}", 2, "3/4")]
    [InlineData("{2}{R}{R}", 1, "2/3")]
    [InlineData("{2}{1}", 0, "1/2")]
    public void Emblazoned_Golem_takes_one_mana_of_each_color_for_its_kicker(string mana, int most, string size)
    {
        var game = Start();
        var it = Held(game, "Emblazoned Golem");
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(y => y.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, size, 2 - most), (In(game, it), PT(game, it), game.P0().Pool.Total + (mana.Contains("{1}") ? 1 : 0)));
    }

    [Fact]
    public void Midnight_Mangler_drives_itself_in_the_turns_of_others()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 2);
        var it = Play(game, "Midnight Mangler", "{1}{U}");
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        Act(game, it, "", "crew");
        Assert.Equal(("3/3 Blue Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, mine)));
        Turn(game, P1);
        Assert.Equal("3/3 Blue Artifact Creature Vehicle", Looks(game, it));
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("Midnight Mangler", Blocks(game, (it, foe)));
        Turn(game, P0);
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
    }

    [Fact]
    public void Kentaro_lets_samurai_be_cast_for_any_mana()
    {
        var game = Start();
        var (samurai, other) = (Held(game, Creature("Ronin", type: "Samurai", cost: "{1}{R}{R}")), Held(game, Creature("Ox", cost: "{1}{R}{R}")));
        bool Able(ObjectId card, string mana)
        {
            Pool(game, mana);
            return Open(game, card);
        }
        Assert.False(Able(samurai, "{3}"));
        var it = Play(game, "Kentaro, the Smiling Cat", "{1}{W}");
        Assert.Equal((true, false, false, true), (Able(samurai, "{3}"), Able(samurai, "{2}"), Able(other, "{3}"), Able(samurai, "{1}{R}{R}")));
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == samurai), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, samurai), game.P0().Pool.Total));
        var foe = Foe(game, 1, 1);
        Declare(game, it);
        Blocks(game, (foe, it));
        Assert.Equal("3/2", PT(game, it));
    }

    [Fact]
    public void Infantry_Shield_mobilizes_as_many_as_the_wearers_power()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 2);
        var it = Play(game, "Infantry Shield", "{2}{R}");
        Pay(game, it, "{2}", "equip");
        Count(game, mine, "+1/+1", 1);
        Assert.True(Has(game, mine, "Menace"));
        Declare(game, mine);
        Assert.Equal("1/1 Red Creature Warrior, 1/1 Red Creature Warrior, 1/1 Red Creature Warrior", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped && x.Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal("20:14", Lives(game));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Shield_of_the_Avatar_stops_as_much_as_you_have_creatures()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, 2, 9), Mine(game, 2, 9, "Other"), Foe(game));
        var it = Play(game, "Shield of the Avatar", "{1}");
        Pay(game, it, "{2}", "equip");
        Hit(game, foe, mine, 5);
        Hit(game, foe, mine, 2);
        Hit(game, foe, other, 2);
        Assert.Equal((3, 2), (Damage(game, mine), Damage(game, other)));
        Dies(game, other);
        Hit(game, foe, mine, 3);
        Assert.Equal(5, Damage(game, mine));
    }

    [Fact]
    public void Fumiko_fights_harder_the_more_attack_and_makes_them_attack()
    {
        var game = Start();
        var it = Play(game, "Fumiko the Lowblood", "{2}{R}{R}");
        ObjectId[] foes = [Foe(game, 1, 1), Foe(game, 1, 1, "Two"), Foe(game, 1, 1, "Three")];
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(3, foes.Count(x => game.State.Object(x).Attacking));
        Blocks(game, (it, foes[0]));
        Assert.Equal("6/5", PT(game, it));
        Strike(game);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("Fumiko the Lowblood", string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name)));
        var wall = Foe(game, 0, 9, "Wall");
        Blocks(game, (wall, it));
        Assert.Equal("4/3", PT(game, it));
    }

    [Fact]
    public void Mycosynth_Lattice_makes_all_artifacts_colorless_and_any_mana_will_do()
    {
        var game = Start(new Do("P1"));
        var (mine, land, foe, held) = (Mine(game), Put(game, "Karakas"), Foe(game, cost: "{R}"), Held(game, Creature("Ox", cost: "{R}{R}")));
        var (bolt, theirs) = (Held(game, "Lightning Bolt"), Held(game, "Lightning Bolt", P1));
        Assert.False(For(game, bolt, "{1}"));
        game.Emit(new Tapped(land));
        var it = Play(game, "Mycosynth Lattice", "{6}");
        Assert.Equal(("2/2 Colorless Artifact Creature Bear", "Colorless Artifact Land", "2/2 Colorless Artifact Creature Bear"), (Looks(game, mine), Looks(game, land), Looks(game, foe)));
        Assert.Equal("Colorless Creature", Looks(game, held).Replace("2/2 ", "").Replace(" Bear", ""));
        Assert.Equal((true, true), (For(game, bolt, "{1}"), For(game, theirs, "{G}", by: P1)));
        As(game, bolt, "{1}");
        Assert.Equal("20:17", Lives(game));
        Dies(game, it);
        Assert.Equal((false, "2/2 Green Creature Bear"), (For(game, held, "{2}"), Looks(game, mine)));
    }

    [Fact]
    public void Phantasmal_Image_is_an_illusion_that_cannot_bear_to_be_targeted()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game, 3, 4, type: "Giant", keywords: "Flying");
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Phantasmal Image", "{1}{U}");
        Assert.Equal(("3/4 Green Creature Giant Illusion", true, "Foe"), (Looks(game, it), Has(game, it, "Flying"), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
        game.MoveToZone(foe, Zone.Hand);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Foe(game);
        Wants(game, "Foe", yes: false);
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Phantasmal Image", "{1}{U}")));
    }

    [Fact]
    public void Sakashima_stands_beside_the_legend_she_copies()
    {
        var game = Start(new Do("King"));
        var king = Put(game, Legend("King") with { Power = 5, Toughness = 5 }, P0);
        Foe(game);
        var it = Play(game, "Sakashima of a Thousand Faces", "{3}{U}");
        Assert.Equal(("5/5", "Battlefield,Battlefield", "King"), (PT(game, it), Zones(game, king, it), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
        Dies(game, it);
        var (a, b) = (Put(game, "Sakashima of a Thousand Faces"), Enter(game, "Sakashima of a Thousand Faces"));
        Assert.Equal(2, new[] { a, b }.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Fact]
    public void Sakashima_lets_legends_of_one_name_stand_together()
    {
        var game = Start(new Do("nothing"));
        var it = Put(game, "Sakashima of a Thousand Faces");
        ObjectId[] twins = [Put(game, "Autumn Willow"), Put(game, "Autumn Willow")];
        Settle(game);
        Assert.All(twins, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Smash(game, it);
        Settle(game);
        Assert.Single(twins, x => In(game, x) == Zone.Battlefield);
    }

    [Fact]
    public void Sakashima_copies_no_creature_of_an_opponent()
    {
        var game = Start(new Do("Foe"));
        Foe(game, 9, 9);
        var it = Play(game, "Sakashima of a Thousand Faces", "{3}{U}");
        Assert.Equal("3/1 Blue Creature Human Rogue", Looks(game, it));
    }

    [Fact]
    public void Progenitor_Mimic_spawns_a_token_each_upkeep_that_does_not_spawn()
    {
        var game = Start(new Do("Foe"));
        Foe(game, 3, 4);
        var it = Play(game, "Progenitor Mimic", "{4}{G}{U}");
        Assert.Equal("3/4 Green Creature Bear", Looks(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("3/4 Green Creature Bear", Made(game));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Estrids_Invocation_changes_its_mind_at_each_upkeep()
    {
        var game = Start(new Do("Glorious Anthem"));
        var mine = Mine(game);
        Put(game, "Glorious Anthem");
        Charm(game, P1, "Theirs");
        var it = Play(game, "Estrid's Invocation", "{2}{U}");
        Assert.Equal(("4/4", "Glorious Anthem"), (PT(game, mine), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
        var charm = Charm(game);
        Wants(game, "Charm");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/3", "Charm", Zone.Battlefield), (PT(game, mine), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name, In(game, it)));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Theirs"));
        Wants(game, "Glorious Anthem", yes: false);
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/3", Zone.Battlefield), (PT(game, mine), In(game, charm)));
    }

    [Fact]
    public void Chameleon_keeps_his_name_and_comes_back_with_mayhem()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Legend("Mine") with { Power = 4, Toughness = 4, Keywords = ["Flying"] }, P0);
        Foe(game);
        var card = Held(game, "Chameleon, Master of Disguise");
        game.MoveToZone(card, Zone.Graveyard);
        Assert.False(For(game, card, "{2}{U}", "with mayhem"));
        game.MoveToZone(card, Zone.Hand);
        game.Discard(P0, card);
        Assert.False(For(game, card, "{3}", "with mayhem"));
        As(game, card, "{2}{U}", "with mayhem");
        Assert.Equal(("4/4", true, "Chameleon, Master of Disguise", Zone.Battlefield), (PT(game, card), Has(game, card, "Flying"), Characteristics.AsCopied(game.State, game.State.Object(card)).Card.Name, In(game, mine)));
        Wants(game, "", yes: false);
        Dies(game, card);
        Assert.Equal("2/3 Blue Creature Human Shapeshifter Villain", Looks(game, Play(game, "Chameleon, Master of Disguise", "{3}{U}")));
    }

    [Fact]
    public void Thundermane_Dragon_casts_strong_creatures_off_the_top_with_haste()
    {
        var game = Start();
        var it = Play(game, "Thundermane Dragon", "{3}{R}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var weak = Top(game, Creature("Weak", 3, 9, cost: "{R}"));
        Settle(game);
        Assert.Equal((false, true, false), (For(game, weak, "{R}"), game.State.Object(weak).IsKnownTo(P0), game.State.Object(weak).IsKnownTo(P1)));
        Top(game, Trick("{R}"));
        var strong = Top(game, Creature("Strong", 4, 1, cost: "{R}"));
        Assert.True(For(game, strong, "{R}"));
        As(game, strong, "{R}");
        Assert.Equal("4/1 Haste", Is(game, strong));
        Assert.False(For(game, game.P0().Library[0], "{R}"));
        Assert.Equal("4/1", Is(game, As(game, Creature("Held", 4, 1, cost: "{R}"), "{R}")));
        Turn(game, P1);
        Assert.Equal("4/1", Is(game, strong));
    }

    [Fact]
    public void Realmwalker_walks_with_the_chosen_type_off_the_top()
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Realmwalker", "{2}{G}");
        Assert.True(Has(game, it, "Changeling"));
        var ox = Top(game, Creature("Ox", type: "Ox", cost: "{R}"));
        Settle(game);
        Assert.Equal((false, true), (For(game, ox, "{R}"), game.State.Object(ox).IsKnownTo(P0)));
        var rune = Top(game, Trick("{R}") with { Subtypes = ["Goblin"] });
        Assert.False(For(game, rune, "{R}"));
        var goblin = Top(game, Creature("Gob", type: "Goblin", cost: "{R}"));
        As(game, goblin, "{R}");
        Assert.Equal(Zone.Battlefield, In(game, goblin));
        var changeling = Top(game, "Woodland Changeling");
        Assert.True(For(game, changeling, "{1}{G}"));
    }

    [Fact]
    public void Noctis_forges_artifacts_from_the_graveyard_for_three_life()
    {
        var game = Start();
        var it = Play(game, "Noctis, Prince of Lucis", "{1}{W}{U}{B}");
        Assert.Equal("4/3 Lifelink", Is(game, it));
        var (sword, ox, held) = (Grave(game, Golem("Sword")), Grave(game, Creature("Ox", cost: "{2}")), Held(game, Golem("Held")));
        Assert.Equal((false, false), (For(game, ox, "{2}"), For(game, sword, "{1}")));
        As(game, held, "{2}");
        As(game, sword, "{2}");
        Assert.Equal(("17:20", 1, 0), (Lives(game), Counters(game, sword, "finality"), Counters(game, held, "finality")));
        Dies(game, sword);
        Dies(game, held);
        Assert.Equal("Exile,Graveyard", Zones(game, sword, held));
        Gain(game, -15);
        Assert.False(For(game, held, "{2}"));
    }

    [Fact]
    public void Fires_of_Invention_gives_two_free_spells_in_your_turn_and_none_in_theirs()
    {
        var game = Start();
        var it = Play(game, "Fires of Invention", "{3}{R}");
        Assert.NotEqual(default, it);
        Turn(game, P1);
        var (small, dear, third) = (Held(game, Trick("{2}{U}", "Instant", "Small")), Held(game, Trick("{3}{U}", "Instant", "Dear")), Held(game, Trick("{1}", "Instant", "Third")));
        Lands(game, "Forest", 3);
        Assert.Equal((false, true), (CanCast(game, third), CanCast(game, Held(game, "Shock", P1), P1)));
        Turn(game, P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList()) Tire(game, land.Id);
        bool Free(ObjectId card)
        {
            Pool(game, "");
            return Open(game, card);
        }
        Assert.Equal((true, false, true), (Free(small), Free(dear), For(game, dear, "{3}{U}")));
        Pool(game, "");
        Open(game, small);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == small), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, small));
        As(game, dear, "{3}{U}");
        Assert.Equal((false, false), (Free(third), CanCast(game, third)));
    }

    [Fact]
    public void Magebane_Armor_grounds_its_wearer_and_stops_all_but_combat_damage()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, keywords: "Flying"), Foe(game));
        var it = Play(game, "Magebane Armor", "{3}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal("4/6", Is(game, mine));
        Hit(game, foe, mine, 5);
        Assert.Equal(0, Damage(game, mine));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Strike(game);
        Assert.Equal((2, Zone.Graveyard), (Damage(game, mine), In(game, foe)));
    }

    [Theory]
    [InlineData(true, false, "Hollow Warrior")]
    [InlineData(true, true, "Mine")]
    [InlineData(false, false, "")]
    public void Hollow_Warrior_attacks_when_another_creature_is_tapped_for_it(bool friend, bool both, string attacks)
    {
        var game = Start();
        var it = Play(game, "Hollow Warrior", "{4}");
        var mine = friend ? Mine(game) : default;
        Assert.Equal(attacks, both ? Declare(game, it, mine) : Declare(game, it));
        if (friend) Assert.True(Tapped(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hollow_Warrior_blocks_when_another_creature_is_tapped_for_it(bool untapped)
    {
        var game = Start();
        var it = Play(game, "Hollow Warrior", "{4}");
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        if (!untapped) Tire(game, mine);
        Declare(game, foe);
        Assert.Equal(untapped ? "Hollow Warrior" : "", Blocks(game, (it, foe)));
        Assert.True(Tapped(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Glorybringer_exerts_itself_to_burn_what_is_no_dragon(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, drake) = (Foe(game, 1, 9), Foe(game, 1, 9, "Wyrm", "Dragon"));
        Mine(game);
        var it = Play(game, "Glorybringer", "{3}{R}{R}");
        Assert.Equal("4/4 Flying,Haste", Is(game, it));
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((yes ? 4 : 0, 0, "20:16"), (Damage(game, foe), Damage(game, drake), Lives(game)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal(yes, Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Daybreak_Coronet_crowns_only_who_wears_another_aura()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Held(game, "Daybreak Coronet");
        Assert.False(For(game, it, "{W}{W}"));
        var strength = Wear(game, "Holy Strength", mine);
        As(game, it, "{W}{W}");
        Assert.Equal("6/7 First strike,Lifelink,Vigilance", Is(game, mine).Replace("FirstStrike", "First strike"));
        game.MoveToZone(strength, Zone.Hand);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "2/2", "2/2"), (In(game, it), Is(game, mine), Is(game, foe)));
    }

    [Fact]
    public void Puppet_Crafting_brings_an_artifact_or_enchantment_to_life()
    {
        var game = Start(new Do("Aura|Charm"));
        var (charm, mine) = (Charm(game), Mine(game));
        Stone(game);
        Wear(game, "Holy Strength", mine);
        var it = Play(game, "Puppet Crafting", "{1}{G}");
        Assert.Equal(("5/5 White Creature Enchantment Construct", "Charm,Stone:1"), (Looks(game, charm), Asked(game)));
        Dies(game, charm);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pay(game, it, "{4}{G}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Rot_Curse_Rakshasa_decays_and_spreads_it_from_the_grave()
    {
        var game = Start();
        var it = Play(game, "Rot-Curse Rakshasa", "{1}{B}");
        Assert.Equal("5/5 Decayed,Trample", Is(game, it));
        Fight(game, [it]);
        Assert.Equal(("20:15", Zone.Graveyard), (Lives(game), In(game, it)));
        ObjectId[] foes = [Foe(game), Foe(game, name: "Two"), Foe(game, name: "Three")];
        OnlyAsASorcery(game, it, "{2}{B}{B}");
        Of(game).Numbers.Enqueue(2);
        Aim(game, "Foe+Three");
        Act(game, it, "{2}{B}{B}");
        Assert.Equal((Zone.Exile, "1,0,1", "101"), (In(game, it), Counted(game, "decayed", foes), string.Concat(foes.Select(x => Has(game, x, "Decayed") ? 1 : 0))));
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("Two", Blocks(game, (foes[0], mine), (foes[1], mine), (foes[2], mine)));
    }

    [Fact]
    public void The_Unbeatable_Squirrel_Girl_gathers_squirrels()
    {
        var game = Start();
        Foe(game, type: "Squirrel");
        var it = Play(game, "The Unbeatable Squirrel Girl", "{1}{G}{G}{G}");
        Assert.Equal("1/1 Green Creature Squirrel", Made(game));
        Declare(game, it);
        Assert.Equal((2, false), (Tokens(game).Count, Tokens(game).Any(x => x.Attacking)));
        Blocks(game);
        Strike(game);
        Pay(game, it, "{1}{G}{G}{G}");
        Assert.Equal(5, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Callidus_Assassin_takes_a_face_and_kills_its_owner(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 3, 4, keywords: "Flying");
        var (other, held) = (Foe(game, name: "Other"), Held(game, "Callidus Assassin"));
        Turn(game, P1);
        As(game, held, "{4}{U}{B}");
        Assert.Equal(yes ? ("3/4 Flying", true, "Graveyard,Battlefield") : ("3/3 Flash", false, "Battlefield,Battlefield"), (Is(game, held), Tapped(game, held), Zones(game, foe, other)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Superior_Spider_Man_swaps_minds_with_the_dead(bool yes)
    {
        var game = Start(new Do("Dead", yes: yes));
        var dead = Grave(game, Body("Dead", 1, 1, "Zombie", "{G}", "Deathtouch"), P1);
        Grave(game, "Shock");
        Foe(game);
        var it = Play(game, "Superior Spider-Man", "{2}{U}{B}");
        Assert.Equal(yes ? ("4/4 Green Creature Hero Human Spider Zombie", true, Zone.Exile) : ("4/4 Blue Black Creature Hero Human Spider", false, Zone.Graveyard), (Looks(game, it), Has(game, it, "Deathtouch"), In(game, dead)));
        Assert.Equal("Superior Spider-Man", Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name);
    }

    [Fact]
    public void Asmodeus_banks_your_draws_for_a_price_in_life()
    {
        var game = Start();
        var it = Play(game, "Asmodeus the Archfiend", "{4}{B}{B}");
        Draws(game, 1);
        Draws(game, 1, P1);
        Assert.Equal((0, 1, 1), (Hand(game), game.P0().Exile.Count, Hand(game, P1)));
        Assert.False(game.State.Object(game.P0().Exile[0]).IsKnownTo(P1));
        Pay(game, it, "{B}{B}{B}", "draw seven");
        Put(game, "Shock", zone: Zone.Exile);
        Assert.Equal((0, 9, "20:20"), (Hand(game), game.P0().Exile.Count, Lives(game)));
        Pay(game, it, "{B}", "return");
        Assert.Equal((8, "Shock", "12:20"), (Hand(game), ExileOf(game), Lives(game)));
    }

    [Fact]
    public void Lucy_MacLean_shares_tokens_and_draws_for_her_kindness()
    {
        var game = Start();
        var it = Play(game, "Lucy MacLean, Positively Armed", "{4}{W}");
        var one = Come(game, Body("Tok", 1, 1, "Goblin", "") with { IsToken = true });
        Assert.Equal((1, 1, 1), (Tokens(game).Count, Tokens(game, P1).Count, Hand(game)));
        Come(game, Body("Tok", 1, 1, "Goblin", "") with { IsToken = true });
        Assert.Equal((2, 1, 1), (Tokens(game).Count, Tokens(game, P1).Count, Hand(game)));
        Turn(game, P1);
        Come(game, Body("Theirs", 3, 3, "Ogre", "") with { IsToken = true }, P1);
        Assert.Equal((3, 2, 1), (Tokens(game).Count, Tokens(game, P1).Count, Hand(game)));
        Assert.Contains(Tokens(game), x => x.Card.Name == "Theirs");
        Assert.Equal((Zone.Battlefield, "3/5"), (In(game, it), PT(game, it)));
        Assert.NotEqual(default, one);
    }

    [Fact]
    public void Lucy_MacLean_may_decline()
    {
        var game = Start(new Do(yes: false));
        Play(game, "Lucy MacLean, Positively Armed", "{4}{W}");
        Come(game, Body("Tok", 1, 1, "Goblin", "") with { IsToken = true });
        Assert.Equal((1, 0, 0), (Tokens(game).Count, Tokens(game, P1).Count, Hand(game)));
    }

    [Fact]
    public void Zellix_finds_one_horror_in_each_mill_of_creatures()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Zellix, Sanity Flayer", "{2}{U}");
        Deck(game, "Ox:1 Elk:1 Rune:1:Instant Rune:1:Instant Rune:1:Instant Rune:1:Instant", P1);
        Pay(game, it, "{1}{T}");
        Assert.Equal((3, "1/1 Black Creature Horror"), (game.State.Player(P1).Graveyard.Count, Made(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}");
        Assert.Single(Tokens(game));
        Wants(game, "P0");
        Deck(game, "Ox:1");
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{T}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Tzaangor_Shaman_doubles_the_next_spell_after_it_hits()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Tzaangor Shaman", "{2}{U}{R}");
        Assert.Equal("3/3 Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal("20:17", Lives(game));
        Go(game, Step.Main2);
        var foe = Foe(game, 1, 9);
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Aim(game, "P1", "Foe");
        Cast(game, "Shock");
        Assert.Equal(("20:15", 2), (Lives(game), Damage(game, foe)));
        Aim(game, "P1");
        Cast(game, "Shock");
        Assert.Equal(("20:13", 2), (Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Krile_returns_a_creature_of_the_spells_mana_value_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Krile Baldesion", "{W}{U}");
        Assert.Equal("2/1 Lifelink", Is(game, it));
        ObjectId[] dead = [Grave(game, Creature("Two", cost: "{1}{G}")), Grave(game, Creature("Three", cost: "{2}{G}")), Grave(game, Creature("Deuce", cost: "{G}{G}")), Grave(game, Trick("{2}"))];
        As(game, Creature("Ox", cost: "{2}"), "{2}");
        Assert.Equal(0, Hand(game));
        Aim(game, "Deuce");
        Spell(game, "{2}");
        Assert.Equal(("Graveyard,Graveyard,Hand,Graveyard", "Deuce,Two:1"), (Zones(game, dead), Asked(game)));
        Spell(game, "{3}");
        Assert.Equal(Zone.Graveyard, In(game, dead[1]));
        Turn(game, P1);
        Spell(game, "{3}");
        Assert.Equal(Zone.Hand, In(game, dead[1]));
    }

    [Fact]
    public void Deep_Gnome_Terramancer_answers_lands_put_onto_the_battlefield_by_others()
    {
        var game = Start();
        var it = Play(game, "Deep Gnome Terramancer", "{1}{W}");
        Assert.Equal("2/2 Flash", Is(game, it));
        var plains = Deck(game, "Plains Plains")[0];
        Turn(game, P1);
        var land = Held(game, "Plains", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == land), P1);
        Settle(game);
        Assert.Equal(0, On(game, "Plains"));
        void Grow(PlayerId who) => Cast(game, "Rampant Growth", who);
        Grow(P1);
        Assert.Equal((1, true, true), (On(game, "Plains"), Tapped(game, plains), Shuffled(game)));
        Grow(P1);
        Turn(game, P0);
        Wants(game, "Forest|Plains");
        Grow(P0);
        Assert.Equal(1, On(game, "Plains"));
        Turn(game, P1);
        Grow(P1);
        Assert.Equal(2, On(game, "Plains"));
    }

    [Theory]
    [InlineData(true, Zone.Exile, "20:17")]
    [InlineData(false, Zone.Graveyard, "20:20")]
    public void Quistis_casts_a_spell_from_any_graveyard_with_any_mana(bool yes, Zone zone, string lives)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes));
        var bolt = Grave(game, "Lightning Bolt", P1);
        Grave(game, Creature("Ox"));
        Pool(game, "{2}{U}{G}");
        var it = Held(game, "Quistis Trepe");
        As(game, it, "{2}{U}{G}", left: 1);
        Assert.Equal((zone, lives, yes ? 0 : 1), (In(game, bolt), Lives(game), game.P0().Pool.Total));
    }

    [Fact]
    public void Klaw_has_as_many_cards_revealed_as_dead_creatures_and_one_more()
    {
        var game = Start(new Do("P1"));
        Grave(game, Creature("Ox"));
        Grave(game, Creature("Ox"), P1);
        foreach (var x in new[] { "A", "B", "C" }) Held(game, Creature(x), P1);
        AimOf(game, P1, "A+C");
        Aim(game, "P1", "C");
        Play(game, "Klaw, Sonic Subjugator", "{2}{B}");
        Assert.Equal(("A,B", "C", "A,C:1"), (HandOf(game, P1), GraveOf(game, P1).Replace(",Ox", ""), Asked(game)));
    }

    [Fact]
    public void Lucius_waits_in_exile_for_his_killer_to_leave()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Lucius the Eternal", "{3}{B}{R}");
        Assert.Equal("5/3 Haste", Is(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
        Dies(game, other);
        Assert.Equal(Zone.Exile, In(game, it));
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), Whose(game, it)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 0)]
    [InlineData(1, 1)]
    public void Great_Unclean_One_summons_a_plaguebearer_for_an_opponent_below_you(int more, int made)
    {
        var game = Start();
        Play(game, "Great Unclean One", "{4}{B}");
        Gain(game, more, P1);
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(20 + more, Life(game, P1));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal((18 + more, made), (Life(game, P1), On(game, "Plaguebearer of Nurgle")));
        if (made > 0) Assert.Equal("1/3 Black Creature Demon", Made(game));
    }

    [Theory]
    [InlineData(0, Zone.Graveyard)]
    [InlineData(6, Zone.Hand)]
    [InlineData(7, Zone.Battlefield)]
    public void Aerith_raises_the_dead_by_the_life_gained(int life, Zone zone)
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Aerith, Last Ancient", "{2}{G}{W}");
        Assert.Equal("3/5 Lifelink", Is(game, it));
        var dead = Grave(game, Creature("Dead"));
        Grave(game, "Shock");
        if (life > 0) Gain(game, 3);
        if (life > 0) Gain(game, life - 3);
        Gain(game, 9, P1);
        Go(game, Step.End);
        Assert.Equal(zone, In(game, dead));
    }

    [Fact]
    public void Beckett_Mariner_fires_at_her_third_promotion()
    {
        var game = Start();
        var it = Play(game, "Beckett Mariner, Impetuous Ensign", "{1}{R}");
        Assert.Equal("2/1 First strike", Is(game, it).Replace("FirstStrike", "First strike"));
        for (var i = 1; i < 3; i++)
        {
            Tire(game, it);
            Settle(game);
            Assert.Equal((i, "20:20"), (Counters(game, it, "promotion"), Lives(game)));
            game.Emit(new Untapped(it));
        }
        Declare(game, it);
        Assert.Equal((0, "20:18"), (Counters(game, it, "promotion"), Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Second_Doctor_offers_a_card_for_peace(bool draws)
    {
        var game = Start(second: new Do(yes: draws));
        var it = Play(game, "The Second Doctor", "{2}{W}{U}");
        var foe = Foe(game);
        Times(9, () => Held(game, "Shock", P1));
        Go(game, Step.End);
        Assert.Equal((1, draws ? 10 : 9), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Assert.Equal(draws ? "" : "Foe", Declare(game, foe));
        Strike(game);
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        Assert.Equal(draws ? 10 : 9, Hand(game, P1));
        Dies(game, it);
        Turn(game, P0);
        game.Emit(new Untapped(foe));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Theory]
    [InlineData(3, 9, 3)]
    [InlineData(3, 2, 2)]
    [InlineData(0, 9, 0)]
    public void Mortarion_raises_a_guard_no_larger_than_the_life_you_lost(int lost, int mana, int made)
    {
        var game = Start();
        var it = Play(game, "Mortarion, Daemon Primarch", "{5}{B}");
        Assert.Equal("5/6 Flying", Is(game, it));
        if (lost > 0) Lose(game, lost);
        Gain(game, 2);
        Lose(game, 5, P1);
        game.Emit(new StepBegan(Step.End, P0));
        Pool(game, $"{{{mana}}}");
        Settle(game);
        Assert.Equal((made, mana - made), (Tokens(game).Count, game.P0().Pool.Total));
        if (made > 0) Assert.Equal("2/2 Menace", Is(game, Tokens(game)[0].Id));
        if (made > 0) Assert.Equal("2/2 Black Creature Astartes Warrior", Looks(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Juvenile_Mist_Dragon_holds_down_a_creature()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Juvenile Mist Dragon", "{3}{U}{U}");
        Assert.Equal(("4/3 Flying", true, false), (Is(game, it), Tapped(game, foe), Tapped(game, mine)));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Foe", 1)]
    [InlineData("Mine", 1)]
    [InlineData("Idle", 0)]
    public void Thijarian_Witness_remembers_who_fell_fighting_alone(string dead, int clues)
    {
        var game = Start();
        var it = Play(game, "Thijarian Witness", "{1}{G}");
        Assert.Equal("0/4 Flash", Is(game, it));
        var (foe, mine, idle) = (Foe(game), Mine(game), Foe(game, name: "Idle"));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (mine, foe));
        var id = dead == "Foe" ? foe : dead == "Mine" ? mine : idle;
        Dies(game, id);
        Assert.Equal((clues, clues == 1 ? Zone.Exile : Zone.Graveyard), (On(game, "Clue"), In(game, id)));
        if (clues == 0) return;
        Pay(game, Tokens(game).Single().Id, "{2}");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Thijarian_Witness_passes_over_one_of_two_attackers()
    {
        var game = Start();
        Put(game, "Thijarian Witness");
        var (foe, two) = (Foe(game), Foe(game, name: "Two"));
        Turn(game, P1);
        Declare(game, foe, two);
        Dies(game, foe);
        Assert.Equal((0, Zone.Graveyard), (On(game, "Clue"), In(game, foe)));
    }

    [Fact]
    public void Blue_Dragon_weakens_three_until_your_next_turn()
    {
        var game = Start();
        var (foe, mine, two) = (Foe(game, 5, 5), Mine(game, 5, 5), Foe(game, 5, 5, "Two"));
        Aim(game, "Foe", "Mine", "Two");
        var it = Play(game, "Blue Dragon", "{5}{U}{U}");
        Assert.Equal("5/5 Flying; 2/5; 3/5; 4/5", Is(game, it, foe, mine, two));
        Assert.Equal(["Foe,Two:1", "Blue Dragon,Mine,Two:1", "Blue Dragon,Two:1"], Offers(game));
        Turn(game, P1);
        Assert.Equal("2/5; 3/5; 4/5", Is(game, foe, mine, two));
        Turn(game, P0);
        Assert.Equal("5/5; 5/5; 5/5", Is(game, foe, mine, two));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Avenger_of_the_Fallen_mobilizes_the_dead(int dead)
    {
        var game = Start();
        var it = Play(game, "Avenger of the Fallen", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Times(dead, () => Grave(game, Creature("Ox")));
        Grave(game, "Shock");
        Grave(game, Creature("Ox"), P1);
        Declare(game, it);
        Assert.Equal(dead, Tokens(game).Count(x => x.Tapped && x.Attacking && Looks(game, x.Id) == "1/1 Red Creature Warrior"));
        Blocks(game);
        Strike(game);
        Assert.Equal(18 - dead, Life(game, P1));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Wall_of_Shards_feeds_the_opponent_more_each_upkeep()
    {
        var game = Start();
        var it = Play(game, "Wall of Shards", "{1}{W}");
        Assert.Equal(("1/8", "Defender,Flying"), (PT(game, it), All(game, it, "Defender", "Flying")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("20:23", 2, Zone.Battlefield), (Lives(game), Counters(game, it, "age"), In(game, it)));
        Wants(game, "", yes: false);
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("20:23", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 3)]
    public void Arni_Brokenbrow_boasts_to_be_one_better_than_your_best(bool yes, int power)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Arni Brokenbrow", "{2}{R}");
        Assert.Equal("3/3 Haste", Is(game, it));
        var big = Mine(game, 4, 4);
        Count(game, big, "+1/+1", 1);
        Foe(game, 9, 9);
        Count(game, it, "+1/+1", 1);
        Assert.False(Offered(game, it, "{1}"));
        Declare(game, it);
        Pay(game, it, "{1}");
        Assert.Equal($"{power + 1}/4", PT(game, it));
        Assert.False(Offered(game, it, "{1}"));
        Dies(game, big);
        Assert.Equal($"{power + 1}/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Abomination_powers_up_once_and_for_less_the_turn_he_arrives()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 5);
        var it = As(game, "Abomination, Terrifying Titan", "{3}{G}");
        Assert.Equal("4/4 Trample", Is(game, it));
        Assert.False(Offered(game, it, "{1}{R}"));
        Act(game, it, "{2}{R}");
        Assert.Equal(("5/5", 3, Zone.Graveyard), (PT(game, it), Damage(game, it), In(game, foe)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, it, "{5}{R}{R}"));
        var late = Put(game, Named("Abomination, Terrifying Titan") with { Name = "Twin" }, P0);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true), (Offered(game, late, "{4}{R}{R}"), Offered(game, late, "{5}{R}{G}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Impossible_Inferno_with_delirium_lends_the_top_card_until_the_end_of_your_next_turn(bool delirious)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 6, 6);
        foreach (var x in new[] { "Instant", "Sorcery", "Artifact", "Land" }.Take(delirious ? 4 : 3)) Grave(game, Thing(x, "{1}", x));
        var card = Top(game, Trick("{1}", "Instant", "Rune"));
        As(game, "Impossible Inferno", "{4}{R}");
        Assert.Equal((Zone.Graveyard, delirious ? Zone.Exile : Zone.Library), (In(game, foe), In(game, card)));
        if (!delirious) return;
        Assert.True(For(game, card, "{1}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, card, "{1}"));
        Turn(game, P1);
        Assert.False(For(game, card, "{1}"));
    }

    [Theory]
    [InlineData(4, "3/2 DoubleStrike,FirstStrike")]
    [InlineData(3, "3/2 FirstStrike")]
    public void Violent_Urge_strikes_twice_with_delirium(int types, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        foreach (var x in new[] { "Creature", "Sorcery", "Artifact", "Land" }.Take(types)) Grave(game, Thing(x, "{1}", x));
        var it = Play(game, "Violent Urge", "{R}");
        Assert.Equal((size, Zone.Graveyard), (Is(game, mine).Replace("First strike", "FirstStrike").Replace("Double strike", "DoubleStrike"), In(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("P1", 3, "")]
    [InlineData("Walker", 3, "")]
    [InlineData("P1", 2, "Foe")]
    public void Concussive_Bolt_with_metalcraft_stuns_the_blockers(string wants, int artifacts, string blocks)
    {
        var game = Start(new Do(wants));
        var (foe, mine, walker) = (Foe(game), Mine(game), Walker(game, 7, P1));
        Times(artifacts, () => Stone(game));
        Stone(game, P1);
        Play(game, "Concussive Bolt", "{3}{R}{R}");
        Assert.Equal(wants == "P1" ? ("20:16", 7) : ("20:20", 3), (Lives(game), Loyalty(game, walker)));
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Estrids_Invocation_as_a_copy_of_an_aura_is_put_on_a_creature()
    {
        var game = Start(new Do("Mine|Holy Strength"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Wear(game, "Holy Strength", other);
        var it = Play(game, "Estrid's Invocation", "{2}{U}");
        Assert.Equal((Zone.Battlefield, "3/4", "3/4"), (In(game, it), PT(game, mine), PT(game, other)));
    }

    [Fact]
    public void Detection_Tower_sees_through_hexproof_from_a_color()
    {
        var game = Start(new Do("Knight of Grace|P0"));
        var foe = Put(game, "Knight of Grace", P1);
        Put(game, "Disfigure", zone: Zone.Hand);
        bool Castable() { Mana(game); return game.LegalActions(P0).Any(x => x is CastSpell); }
        Assert.False(Castable());
        Use(game, Put(game, "Detection Tower"));
        Assert.True(Castable());
        Cast(game, "Disfigure");
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Wakestone_Gargoyle_wakes_defenders_that_come_later_in_the_turn_too()
    {
        var game = Start();
        var wall = Mine(game, name: "Wall", keywords: "Defender");
        Pay(game, Put(game, "Wakestone Gargoyle"), "{1}{W}");
        var late = Mine(game, name: "Late", keywords: "Defender");
        Assert.Equal("Late,Wall", string.Join(",", Declare(game, wall, late, Foe(game)).Split(',').Order()));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        foreach (var x in new[] { wall, late }) game.Emit(new Untapped(x));
        Assert.Equal("", Declare(game, wall, late));
    }

    [Theory]
    [InlineData("Copy Enchantment", "{2}{U}")]
    [InlineData("Mirrormade", "{1}{U}{U}")]
    public void Copies_of_an_aura_are_put_on_what_it_can_enchant(string name, string mana)
    {
        var game = Start(new Do("Mine|Holy Strength"));
        var (mine, foe) = (Mine(game), Foe(game));
        Wear(game, "Holy Strength", foe, P1);
        Play(game, name, mana);
        Assert.Equal(("3/4", "3/4", "Foe,Mine:1"), (PT(game, mine), PT(game, foe), Asked(game)));
    }

    [Fact]
    public void Three_Bowls_of_Porridge_serves_each_bowl_once()
    {
        var game = Start(new Do("Foe"));
        Foe(game, 1, 9);
        var it = Put(game, "Three Bowls of Porridge");
        Words(game, P0, "tap", "damage", "sacrifice");
        for (var bowl = 0; bowl < 3; bowl++)
        {
            Assert.Equal(Zone.Battlefield, In(game, it));
            Act(game, it, "{2}");
            if (bowl < 2) game.Emit(new Untapped(it));
        }
        Assert.Equal((Zone.Graveyard, "23:20"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Garth_has_nothing_more_to_offer_once_all_six_are_named()
    {
        var game = Start(new Do(yes: false));
        game.CardNamed = Named;
        var it = Put(game, "Garth One-Eye");
        Times(7, () =>
        {
            game.Emit(new Untapped(it));
            Use(game, it);
        });
        Assert.Equal((0, 0), (Tokens(game).Count, game.Log.OfType<SpellCast>().Count()));
        Assert.InRange(Of(game).Asked.OfType<ChooseOne>().Count(), 5, 6);
    }

    [Fact]
    public void Lucius_stays_in_the_graveyard_if_no_opponent_has_a_creature()
    {
        var game = Start();
        var it = Put(game, "Lucius the Eternal");
        Mine(game);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Arni_alone_boasts_himself_down_to_one()
    {
        var game = Start();
        var it = Put(game, "Arni Brokenbrow");
        Declare(game, it);
        Pay(game, it, "{1}");
        Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Tyvar_may_tap_a_creature_that_just_arrived_while_tapped_himself()
    {
        var game = Start();
        var it = Put(game, "Tyvar, the Pummeler");
        Tire(game, it);
        var ox = As(game, Creature("Ox", cost: "{1}"), "{1}");
        Pay(game, it, "", "indestructible");
        Assert.Equal((true, true), (Tapped(game, ox), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Brutal_Hordechief_can_leave_no_able_creature_out_of_the_fight()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 5, 5), Foe(game));
        var it = Put(game, "Brutal Hordechief");
        Act(game, it, "{3}{W}{W}");
        Declare(game, mine);
        foreach (var who in new[] { P0, P1 }) Of(game, who).Rest.Blocking = [];
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareBlockers]);
        Assert.Equal(mine, game.State.Object(foe).Blocking);
    }

    [Fact]
    public void The_Second_Doctor_keeps_the_peace_for_his_planeswalkers_too()
    {
        var game = Start();
        Put(game, "The Second Doctor");
        var (foe, walker) = (Foe(game), Walker(game));
        Go(game, Step.End);
        Turn(game, P1);
        Of(game, P1).At = walker;
        Declare(game, foe);
        Assert.False(game.State.Object(foe).Attacking);
    }

    [Fact]
    public void Krile_counts_the_x_of_a_spell()
    {
        var game = Start(new Do("P1", number: 2));
        Put(game, "Krile Baldesion");
        ObjectId[] dead = [Grave(game, Creature("One", cost: "{1}")), Grave(game, Creature("Three", cost: "{2}{G}"))];
        Cast(game, "Blaze");
        Assert.Equal("Graveyard,Hand", Zones(game, dead));
    }

    [Fact]
    public void Tzaangor_Shaman_copies_twice_after_two_blows()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Tzaangor Shaman");
        Hit(game, it, P1, 3);
        Hit(game, it, P1, 3);
        Cast(game, "Shock");
        Assert.Equal("20:8", Lives(game));
    }

    [Fact]
    public void Infantry_Shield_reckons_the_power_as_the_trigger_resolves()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 1, 1);
        Wear(game, "Infantry Shield", mine);
        Combat(game, Step.BeginCombat, [mine]);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new Tapped(mine));
        game.Emit(new AttackersDeclared(P0, [mine], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(mine, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        game.Emit(new CountersChanged(mine, "+1/+1", 2));
        Settle(game);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Mirror_of_the_Forebears_as_a_legend_meets_the_legend_rule()
    {
        var game = Start(new Do("King", says: "Bear"));
        var king = Put(game, Legend("King"), P0);
        var it = Play(game, "Mirror of the Forebears", "{2}");
        Pay(game, it, "{1}");
        Assert.Single(new[] { king, it }, x => In(game, x) == Zone.Battlefield);
    }

    [Fact]
    public void Fires_of_Invention_casts_for_nothing_with_x_of_nothing()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Fires of Invention");
        Tire(game, Put(game, "Mountain"), Put(game, "Mountain"));
        Pool(game, "");
        var blaze = Held(game, "Blaze");
        Assert.True(Open(game, blaze));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == blaze), P0);
        Settle(game);
        Assert.Equal(("20:20", Zone.Graveyard), (Lives(game), In(game, blaze)));
    }

    [Fact]
    public void Tatsumasa_taken_from_exile_does_not_return_with_the_dragons_death()
    {
        var game = Start();
        var it = Put(game, "Tatsumasa, the Dragon's Fang");
        Pay(game, it, "{6}", "exile");
        game.MoveToZone(it, Zone.Hand);
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal(Zone.Hand, In(game, it));
    }
}
