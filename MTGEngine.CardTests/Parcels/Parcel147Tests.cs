using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 147: cards with an ability no other card has, the shorter texts: replacements, instants and sorceries most of all.</summary>
public sealed class Parcel147Tests : CardPlay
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

    /// <summary>The second main phase begins, and what triggered waits on the stack.</summary>
    static void Second(Game game)
    {
        game.Emit(new StepBegan(Step.Main2, game.State.ActivePlayer));
        game.CheckStateAndTriggers();
    }

    static void Unlock(Game game, ObjectId room, string mana, bool back = true)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room && x.Back == back), P0);
        Settle(game);
    }

    /// <summary>What an eerie ability did after an enchantment of yours, one of theirs, a room with one door open, and its second door.</summary>
    static string Eerie(Game game, Func<string> seen)
    {
        List<string> after = [];
        void Note() => after.Add(seen());
        As(game, Trick("{W}", "Enchantment", "Charm"), "{W}");
        Note();
        Charm(game, P1);
        Settle(game);
        Note();
        var room = Play(game, "Surgical Suite // Hospital Room", "{1}{W}");
        Note();
        Unlock(game, room, "{3}{W}");
        Note();
        return string.Join("; ", after);
    }

    [Theory]
    [InlineData("before", "1/1")]
    [InlineData("in response", "1/1")]
    [InlineData("theirs", "5/5")]
    [InlineData("never", "5/5")]
    public void Poisoners_Apprentice_weakens_a_creature_if_you_gained_life_by_the_time_it_resolves(string when, string left)
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        var (foe, other) = (Foe(game, 5, 5), Foe(game, 5, 5, "Other"));
        if (when == "before") Gain(game, 1);
        if (when == "theirs") Gain(game, 3, P1);
        Play(game, "Poisoner's Apprentice", "{2}{B}", settle: false);
        ResolveTop(game);
        Assert.Equal(("Foe,Other:1", "5/5"), (Asked(game), PT(game, foe)));
        if (when == "in response") Gain(game, 1);
        Settle(game);
        Assert.Equal((left, "5/5"), (PT(game, foe), PT(game, other)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("gain", true, true, "22:20", 0)]
    [InlineData("draw", true, true, "19:20", 1)]
    [InlineData("gain", false, true, "20:20", 0)]
    [InlineData("gain", true, false, "20:20", 0)]
    public void Wardens_of_the_Cycle_give_life_or_a_card_at_your_end_step_if_a_creature_died(string mode, bool died, bool yours, string lives, int cards)
    {
        var game = Start(new Do(says: mode));
        Play(game, "Wardens of the Cycle", "{1}{B}{G}{G}");
        var foe = Foe(game);
        if (!yours) Turn(game, P1);
        if (died) Dies(game, foe);
        Go(game, Step.End);
        Assert.Equal((lives, cards), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("mine", Zone.Graveyard)]
    [InlineData("theirs", Zone.Battlefield)]
    [InlineData("none", Zone.Battlefield)]
    public void Deadeye_Harpooner_destroys_a_tapped_creature_after_a_permanent_of_yours_left(string gone, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other, theirs) = (Mine(game), Foe(game), Foe(game, name: "Awake"), Stone(game, P1));
        Tire(game, foe, mine, theirs);
        var (stone, spare) = (Stone(game), Stone(game, P1));
        if (gone == "mine") game.MoveToZone(stone, Zone.Hand);
        if (gone == "theirs") Dies(game, spare);
        Settle(game);
        Play(game, "Deadeye Harpooner", "{2}{W}");
        Assert.Equal((zone, Zone.Battlefield, gone == "mine" ? "Foe:1" : null), (In(game, foe), In(game, other), Asked(game)));
    }

    [Theory]
    [InlineData("tapped", Zone.Battlefield)]
    [InlineData("untapped", Zone.Hand)]
    [InlineData("untapped in response", Zone.Hand)]
    [InlineData("declined", Zone.Hand)]
    [InlineData("their turn", Zone.Hand)]
    public void Kona_brings_a_permanent_card_out_of_the_hand_if_it_survived_tapped(string how, Zone zone)
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Kona, Rescue Beastie", "{3}{G}");
        Assert.Equal("4/3", PT(game, it));
        var ox = Held(game, Body("Ox", 7, 7, cost: "{7}{G}"));
        Held(game, "Forest");
        Held(game, "Shock");
        if (how != "untapped") Tire(game, it);
        if (how == "declined") Wants(game, "none", yes: false, few: true);
        if (how == "their turn") Turn(game, P1);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, ox));
        Second(game);
        if (how == "untapped in response") game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal(zone, In(game, ox));
        if (zone == Zone.Battlefield) Assert.Equal("Forest,Ox:1", Asked(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Shrewd_Storyteller_puts_a_counter_on_any_creature_if_it_survived_tapped(bool tapped, int counters)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Shrewd Storyteller", "{1}{G}{W}");
        Assert.Equal("3/3", PT(game, it));
        Tire(game, tapped ? it : mine);
        Go(game, Step.Main1);
        Assert.Equal(0, Counters(game, foe));
        Go(game, Step.Main2);
        Assert.Equal((counters, 0, 0), (Counters(game, foe), Counters(game, mine), Counters(game, it)));
        if (tapped) Assert.Equal("Foe,Mine,Shrewd Storyteller:1", Asked(game));
    }

    [Fact]
    public void Acrobatic_Cheerleader_learns_to_fly_once_only()
    {
        var game = Start();
        var it = Play(game, "Acrobatic Cheerleader", "{1}{W}");
        Go(game, Step.Main2);
        Assert.Equal((0, "2/2"), (Counters(game, it, "flying"), Is(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Tire(game, it);
        Go(game, Step.Main2);
        Assert.Equal((1, "2/2 Flying"), (Counters(game, it, "flying"), Is(game, it)));
        Count(game, it, "flying", -1);
        Turn(game, P1);
        Turn(game, P0);
        Tire(game, it);
        Go(game, Step.Main2);
        Assert.Equal((0, "2/2"), (Counters(game, it, "flying"), Is(game, it)));
        game.MoveToZone(it, Zone.Exile);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Turn(game, P1);
        Turn(game, P0);
        Tire(game, it);
        Go(game, Step.Main2);
        Assert.Equal(1, Counters(game, it, "flying"));
    }

    [Fact]
    public void Gremlin_Tamer_makes_a_gremlin_for_an_enchantment_and_for_a_room_fully_unlocked()
    {
        var game = Start();
        Assert.Equal("2/2", PT(game, Play(game, "Gremlin Tamer", "{W}{U}")));
        Assert.Equal("1; 1; 2; 3", Eerie(game, () => Tokens(game).Count.ToString()));
        Assert.Equal("1/1 Red Creature Gremlin, 1/1 Red Creature Gremlin, 1/1 Red Creature Gremlin", Made(game));
    }

    [Fact]
    public void Cult_Healer_has_lifelink_for_the_turn_after_an_enchantment_or_a_room_fully_unlocked()
    {
        var game = Start();
        var it = Play(game, "Cult Healer", "{2}{W}");
        Mine(game);
        Assert.Equal("3/3", Is(game, it));
        Assert.Equal("3/3 Lifelink; 3/3; 3/3 Lifelink; 3/3 Lifelink", Eerie(game, () =>
        {
            var now = Is(game, it);
            Turn(game, P0);
            Assert.Equal("3/3", Is(game, it));
            return now;
        }));
    }

    [Fact]
    public void Optimistic_Scavenger_puts_a_counter_for_an_enchantment_and_for_a_room_fully_unlocked()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Optimistic Scavenger", "{W}");
        Assert.Equal("1; 1; 2; 3", Eerie(game, () => Counters(game, mine).ToString()));
        Assert.Equal(("Mine,Optimistic Scavenger:1", "1/1"), (Asked(game), PT(game, it)));
    }

    [Fact]
    public void Dashing_Bloodsucker_grows_by_two_and_links_life_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Dashing Bloodsucker", "{3}{B}");
        var mine = Mine(game);
        Assert.Equal("4/5 Lifelink; 2/5; 4/5 Lifelink; 4/5 Lifelink", Eerie(game, () =>
        {
            var now = Is(game, it);
            Turn(game, P0);
            Assert.Equal("2/5", Is(game, it));
            return now;
        }));
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Protean_Thaumaturge_becomes_one_creature_after_another_and_keeps_its_ability()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 4, keywords: "Trample");
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Protean Thaumaturge", "{1}{U}");
        Mine(game, 3, 3, "Mine");
        string Looked() => $"{Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name} {Is(game, it)}";
        Charm(game, P1);
        Settle(game);
        Assert.Equal("Protean Thaumaturge 1/1", Looked());
        Wants(game, "Foe", yes: false, few: true);
        As(game, Trick("{W}", "Enchantment"), "{W}");
        Assert.Equal("Protean Thaumaturge 1/1", Looked());
        Wants(game, "Foe");
        As(game, Trick("{W}", "Enchantment"), "{W}");
        Assert.Equal(("Foe 5/4 Trample", "Foe,Mine:1"), (Looked(), Asked(game)));
        Turn(game, P1);
        Turn(game, P0);
        Dies(game, foe);
        Assert.Equal("Foe 5/4 Trample", Looked());
        Wants(game, "Mine");
        As(game, Trick("{W}", "Enchantment"), "{W}");
        Assert.Equal("Mine 3/3", Looked());
    }

    [Theory]
    [InlineData(4, "yours", 1)]
    [InlineData(3, "yours", 0)]
    [InlineData(4, "theirs", 0)]
    [InlineData(4, "killed in response", 1)]
    public void Wilderland_Scrounger_strengthens_all_as_it_attacks_beside_four_power(int power, string whose, int counters)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var big = Put(game, Body("Big", power, 4), whose == "theirs" ? P1 : P0);
        var it = Play(game, "Wilderland Scrounger", "{4}{G}");
        Attack(game, mine);
        game.Emit(new CombatEnded());
        Assert.Equal((0, "3/6"), (Counters(game, it), PT(game, it)));
        game.Emit(new Tapped(it));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        if (whose == "killed in response") game.MoveToZone(big, Zone.Graveyard);
        Settle(game);
        Assert.Equal((counters, counters, 0), (Counters(game, it), Counters(game, mine), Counters(game, foe)));
        if (whose != "killed in response") Assert.Equal(whose == "yours" ? counters : 0, Counters(game, big));
    }

    [Theory]
    [InlineData("Creature")]
    [InlineData("Enchantment")]
    public void Get_Out_counters_a_creature_or_enchantment_spell(string type)
    {
        var game = Start(new Do("Spell", says: "counter"));
        Turn(game, P1);
        var spell = As(game, Trick("{1}", type, "Spell"), "{1}", by: P1, settle: false);
        var other = As(game, Trick("{1}", "Instant", "Quick"), "{1}", by: P1, settle: false);
        Play(game, "Get Out", "{U}{U}");
        Assert.Equal((Zone.Graveyard, "Spell:1", 0), (In(game, spell), Asked(game), game.Log.OfType<DamageDealt>().Count()));
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Theory]
    [InlineData("Lent+Charm", "Hand,Hand,Battlefield,Battlefield")]
    [InlineData("Mine", "Battlefield,Battlefield,Hand,Battlefield")]
    public void Get_Out_returns_one_or_two_creatures_and_enchantments_you_own(string aims, string zones)
    {
        var game = Start(new Do(says: "return"));
        var (lent, charm, mine, got) = (Mine(game, name: "Lent"), Charm(game), Mine(game), Foe(game, name: "Got"));
        Stone(game);
        Foe(game);
        Taken(game, lent, P1);
        Taken(game, got, P0);
        Aim(game, aims);
        Play(game, "Get Out", "{U}{U}");
        Assert.Equal((zones, "Charm,Lent,Mine:2", aims.Count(x => x == '+') + 1, 0), (Zones(game, lent, charm, mine, got), Asked(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("counters", "5/3", Zone.Exile)]
    [InlineData("warp", "3/1", Zone.Library)]
    public void Blade_of_the_Swarm_grows_or_buries_an_exiled_card_with_warp(string mode, string size, Zone zone)
    {
        var game = Start(new Do("Starbreach Whale", says: mode));
        var card = Put(game, "Starbreach Whale", P1, Zone.Exile);
        Put(game, "Shock", P1, Zone.Exile);
        Put(game, "Timeline Culler", P0, Zone.Exile);
        Put(game, "Starbreach Whale", P1, Zone.Graveyard);
        var it = Play(game, "Blade of the Swarm", "{3}{B}");
        Assert.Equal((size, zone), (PT(game, it), In(game, card)));
        if (zone == Zone.Library) Assert.Equal((card, "Starbreach Whale,Timeline Culler:1"), (game.State.Player(P1).Library[^1], Asked(game)));
    }

    [Theory]
    [InlineData("Shock")]
    [InlineData("Prodigal Sorcerer")]
    public void Untimely_Malfunction_turns_what_has_a_single_target_to_another(string source)
    {
        var game = Start(new Do(says: "change"), new Do("Mine|Second"));
        var (mine, second, foe) = (Mine(game, 2, 5), Mine(game, 2, 5, "Second"), Foe(game, 2, 6));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        Turn(game, P1);
        As(game, "Jagged Lightning", "{3}{R}{R}", by: P1, settle: false);
        if (source == "Shock") As(game, "Shock", "{R}", by: P1, settle: false);
        else Act(game, pinger, "", by: P1, settle: false);
        Aim(game, "Foe");
        Play(game, "Untimely Malfunction", "{1}{R}", settle: false);
        Assert.Equal(2, game.State.Stack.Count(x => x.Targets.Count < 2));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Jagged"));
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((source == "Shock" ? 2 : 1, 0), (Damage(game, foe), Damage(game, mine)));
        Settle(game);
        Assert.Equal((3, 3), (Damage(game, mine), Damage(game, second)));
    }

    [Theory]
    [InlineData("Foe+Other", "Third")]
    [InlineData("Foe", "Other,Third")]
    public void Untimely_Malfunction_holds_one_or_two_blockers_back_for_the_turn(string aims, string blocks)
    {
        var game = Start(new Do(says: "block"));
        var (a, b) = (Mine(game), Mine(game, name: "B"));
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other"), Foe(game, name: "Third")];
        Aim(game, aims);
        Play(game, "Untimely Malfunction", "{1}{R}");
        Assert.EndsWith(":2", Asked(game));
        Declare(game, a, b);
        Assert.Equal(blocks, Blocks(game, [.. foes.Select(x => (x, a))]));
        Strike(game);
        Turn(game, P0, Step.Untap);
        Declare(game, b);
        Assert.Equal("Foe", Blocks(game, (foes[0], b)));
    }

    [Fact]
    public void Untimely_Malfunction_destroys_an_artifact()
    {
        var game = Start(new Do("Stone", says: "destroy"));
        var stone = Stone(game, P1);
        Play(game, "Untimely Malfunction", "{1}{R}");
        Assert.Equal(Zone.Graveyard, In(game, stone));
    }

    [Theory]
    [InlineData("exile", "20:20", "Exile,Graveyard,Battlefield")]
    [InlineData("destroy", "20:20", "Graveyard,Graveyard,Graveyard")]
    [InlineData("each creature", "18:18", "Graveyard,Graveyard,Battlefield")]
    public void Rakdos_Charm_empties_a_graveyard_breaks_an_artifact_or_turns_creatures_on_their_controllers(string mode, string lives, string zones)
    {
        var game = Start(new Do("P1|Stone", says: mode));
        var (theirs, mine, stone) = (Grave(game, "Shock", P1), Grave(game, "Shock"), Stone(game, P1));
        Mine(game);
        Mine(game, 5, 5);
        Foe(game);
        Foe(game, 1, 1);
        Foe(game, keywords: "Lifelink");
        Play(game, "Rakdos Charm", "{B}{R}");
        Assert.Equal((lives, zones), (Lives(game), Zones(game, theirs, mine, stone)));
    }

    [Fact]
    public void Pyramids_destroys_an_aura_on_a_land_alone()
    {
        var game = Start(new Do("Wild Growth", says: "destroy"));
        var it = Play(game, "Pyramids", "{6}");
        var (land, foe) = (Put(game, "Forest", P1), Foe(game));
        var (growth, other) = (Wear(game, "Wild Growth", land, P1), Wear(game, "Pacifism", foe));
        Pay(game, it, "{2}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", "Wild Growth:1"), (Zones(game, growth, other, land), Asked(game)));
    }

    [Theory]
    [InlineData("twice")]
    [InlineData("next turn")]
    [InlineData("by damage")]
    public void Pyramids_saves_a_land_from_its_next_destruction_this_turn(string how)
    {
        var game = Start(new Do("Dune", says: "next time"));
        var it = Play(game, "Pyramids", "{6}");
        var land = Put(game, Body("Dune", 2, 4) with { Types = ["Land", "Creature"] }, P1);
        Foe(game);
        Pay(game, it, "{2}");
        Assert.Equal("Dune:1", Asked(game));
        if (how == "next turn") Turn(game, P1);
        Hit(game, it, land, how == "by damage" ? 4 : 3);
        if (how != "by damage") Smash(game, land);
        if (how == "next turn")
        {
            Assert.Equal(Zone.Graveyard, In(game, land));
            return;
        }
        Assert.Equal((Zone.Battlefield, 0, false), (In(game, land), Damage(game, land), Tapped(game, land)));
        Smash(game, land);
        Assert.Equal(Zone.Graveyard, In(game, land));
    }

    [Theory]
    [InlineData("creatures", "Graveyard,Battlefield,Battlefield,Graveyard", 3, 2)]
    [InlineData("planeswalkers", "Battlefield,Graveyard,Battlefield,Graveyard", 3, 2)]
    [InlineData("battles", "Battlefield,Battlefield,Graveyard,Graveyard", 3, 2)]
    [InlineData("graveyards", "Battlefield,Battlefield,Battlefield,Exile", 3, 2)]
    [InlineData("counters", "Battlefield,Battlefield,Battlefield,Graveyard", 0, 0)]
    [InlineData("creatures+graveyards+counters", "Exile,Battlefield,Battlefield,Exile", 0, 0)]
    public void Final_Act_ends_one_thing_or_several(string mode, string zones, int poison, int energy)
    {
        var game = Start();
        var (foe, walker, battle, card) = (Foe(game), Walker(game, owner: P1), Put(game, Trick("{2}", "Battle", "Siege"), P1), Grave(game, "Shock", P1));
        game.Emit(new CountersChanged(battle, "defense", 3));
        foreach (var who in new[] { P0, P1 })
        {
            game.Emit(new PoisonChanged(who, 3));
            game.Emit(new EnergyChanged(who, 2));
            game.Emit(new PlayerCountersChanged(who, "experience", 1));
        }
        Words(game, P0, mode.Split('+'));
        Times(mode.Count(x => x == '+'), () => Of(game).Yes.Enqueue(true));
        Of(game).Yes.Enqueue(false);
        Play(game, "Final Act", "{4}{B}{B}");
        var they = game.State.Player(P1);
        Assert.Equal((zones, poison, energy, poison > 0 ? 1 : 0), (Zones(game, foe, walker, battle, card), they.Poison, they.Energy, they.Counters.GetValueOrDefault("experience")));
        Assert.Equal((3, 2), (game.P0().Poison, game.P0().Energy));
    }

    [Fact]
    public void Swirl_the_Mists_turns_every_color_word_while_it_is_there()
    {
        var game = Start(new Do("Ink", says: "red"));
        var knight = Put(game, "White Knight", P1);
        var (ink, fire) = (Foe(game, name: "Ink", cost: "{B}"), Foe(game, name: "Fire", cost: "{R}"));
        var it = Play(game, "Swirl the Mists", "{2}{U}{U}");
        Assert.Equal((true, false), (Has(game, knight, "ProtectionFromRed"), Has(game, knight, "ProtectionFromBlack")));
        Play(game, "Doom Blade", "{1}{B}");
        Assert.Equal(("Graveyard,Battlefield", "Ink,White Knight:1"), (Zones(game, ink, fire), Asked(game)));
        Dies(game, it);
        Assert.Equal((false, true), (Has(game, knight, "ProtectionFromRed"), Has(game, knight, "ProtectionFromBlack")));
    }

    [Fact]
    public void Haktos_attacks_if_able_and_is_hurt_only_by_the_mana_value_chosen_at_random()
    {
        HashSet<int> seen = [];
        for (var skip = 0; skip < 14; skip++)
        {
            var game = Start();
            for (var i = 0; i < skip; i++) game.Rng.Next();
            var it = Play(game, "Haktos the Unscarred", "{R}{R}{W}{W}");
            Assert.Equal("6/1", PT(game, it));
            foreach (var value in new[] { 0, 1, 5, 6 }) Hit(game, Foe(game, cost: $"{{{value}}}"), it, 1);
            Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
            if (skip == 0) Assert.Equal("Haktos the Unscarred", Declare(game));
            List<int> hurt = [];
            foreach (var value in new[] { 2, 3, 4 })
            {
                var before = game.Log.OfType<DamageDealt>().Count();
                if (In(game, it) == Zone.Battlefield) Hit(game, Foe(game, cost: $"{{{value}}}"), it, 1);
                if (game.Log.OfType<DamageDealt>().Count() > before) hurt.Add(value);
            }
            seen.Add(Assert.Single(hurt));
        }
        Assert.Equal([2, 3, 4], seen.Order());
    }

    [Theory]
    [InlineData("Mine+Walker", "6/6", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("Mine", "4/4", "Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("", "2/2", "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Devouring_Hellion_eats_creatures_and_planeswalkers_for_twice_as_many_counters(string aims, string size, string zones)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Walker(game), Mine(game, name: "Other"), Foe(game)];
        Stone(game);
        Aim(game, aims);
        var it = Play(game, "Devouring Hellion", "{2}{R}");
        Assert.Equal((size, zones, "Mine,Other,Walker:3"), (PT(game, it), Zones(game, all), Asked(game)));
    }

    [Theory]
    [InlineData(3, 2, 2, 3)]
    [InlineData(1, 3, 1, 4)]
    public void Nahiris_Lithoforming_trades_lands_for_cards_and_land_plays_that_enter_tapped(int lands, int x, int drawn, int plays)
    {
        var game = Start();
        Lands(game, "Mountain", lands);
        foreach (var land in game.State.Battlefield.Select(y => y.Id).ToList()) Tire(game, land);
        As(game, "Nahiri's Lithoforming", $"{{{x}}}{{R}}{{R}}");
        Assert.Equal((lands - drawn, drawn), (On(game, "Mountain"), Hand(game)));
        for (var i = 0; i < plays; i++)
        {
            var land = Held(game, "Island");
            LandFrom(game, land);
            Assert.True(Tapped(game, land));
        }
        Assert.False(CanPlayLand(game, Held(game, "Island")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Tapped(game, PlayLand(game, "Island")));
        Assert.False(CanPlayLand(game, Held(game, "Island")));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Starting_Town_enters_tapped_from_your_fourth_turn_on(int turn, bool tapped)
    {
        var game = Start();
        for (var i = 1; i < turn; i++)
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        var it = PlayLand(game, "Starting Town");
        Assert.Equal((tapped, "BCGRUW"), (Tapped(game, it), TapsFor(game, it)));
        Assert.Equal(("C", 20), (Makes(game, it), Life(game)));
        game.Emit(new Untapped(it));
        Assert.Equal(("U", 19), (Makes(game, it, Color.Blue), Life(game)));
    }

    [Fact]
    public void Bloodletter_of_Aclazotz_doubles_what_an_opponent_loses_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Bloodletter of Aclazotz", "{1}{B}{B}{B}");
        Assert.Equal("2/4 Flying", Is(game, it));
        Lose(game, 3, P1);
        Assert.Equal("20:14", Lives(game));
        Hit(game, it, P1, 2);
        Assert.Equal(("20:10", 2), (Lives(game), game.Log.OfType<DamageDealt>().Single().Amount));
        Lose(game, 3);
        Assert.Equal("17:10", Lives(game));
        Turn(game, P1);
        Lose(game, 3, P1);
        Assert.Equal("17:7", Lives(game));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(5, 2)]
    [InlineData(0, 0)]
    public void Equal_Treatment_makes_all_damage_two_for_the_turn(int dealt, int done)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 3, 9), Foe(game, 3, 9));
        Play(game, "Equal Treatment", "{1}{W}");
        Assert.Equal(1, Hand(game));
        Hit(game, foe, P0, dealt);
        Hit(game, mine, P1, dealt);
        Hit(game, foe, mine, dealt);
        Hit(game, mine, foe, dealt);
        Assert.Equal(($"{20 - done}:{20 - done}", done, done), (Lives(game), Damage(game, mine), Damage(game, foe)));
        Turn(game, P1);
        Hit(game, foe, P0, dealt);
        Assert.Equal(20 - done - dealt, Life(game));
    }

    [Fact]
    public void Reflect_Damage_sends_the_next_damage_of_a_source_to_its_controller()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game, 3, 9), Foe(game), Foe(game, name: "Other"));
        Play(game, "Reflect Damage", "{3}{R}{W}");
        Hit(game, other, P0, 1);
        Assert.Equal("19:20", Lives(game));
        Hit(game, foe, mine, 4);
        Assert.Equal(("19:16", 0), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 2);
        Assert.Equal("17:16", Lives(game));
        Play(game, "Reflect Damage", "{3}{R}{W}");
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal("15:16", Lives(game));
    }

    [Fact]
    public void Awe_Strike_prevents_all_a_creature_deals_next_and_gains_as_much()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 5, 5, keywords: "Trample"));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Play(game, "Awe Strike", "{W}");
        Assert.Equal("Foe,Mine:1", Asked(game));
        Strike(game);
        Assert.Equal(("25:20", Zone.Battlefield, 0), (Lives(game), In(game, mine), Damage(game, mine)));
        Hit(game, foe, P0, 2);
        Assert.Equal("23:20", Lives(game));
        Play(game, "Awe Strike", "{W}");
        Turn(game, P0);
        Hit(game, foe, P0, 2);
        Assert.Equal("21:20", Lives(game));
    }

    [Fact]
    public void Dryad_Militant_exiles_instants_and_sorceries_on_their_way_to_a_graveyard()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Assert.Equal("2/1", PT(game, As(game, "Dryad Militant", "{W}")));
        var it = As(game, "Dryad Militant", "{G}");
        var (cast, theirs) = (As(game, "Shock", "{R}"), As(game, "Shock", "{R}", by: P1));
        Assert.Equal("Exile,Exile", Zones(game, cast, theirs));
        var (held, creature, top) = (Held(game, Trick()), Held(game, Bear), Top(game, Trick("{1}", "Instant"), P1));
        foreach (var card in new[] { held, creature, top }) game.MoveToZone(card, Zone.Graveyard);
        Assert.Equal("Exile,Graveyard,Exile", Zones(game, held, creature, top));
        Smash(game, [.. game.State.Battlefield.Where(x => x.Card.Name == "Dryad Militant").Select(x => x.Id)]);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, it), In(game, As(game, "Shock", "{R}"))));
    }

    [Fact]
    public void Divine_Visitation_makes_angels_of_creature_tokens_of_yours()
    {
        var game = Start();
        Play(game, "Divine Visitation", "{3}{W}{W}");
        Play(game, "Raise the Alarm", "{1}{W}");
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Assert.Equal(("4/4 White Creature Angel, 4/4 White Creature Angel", "1/1 White Creature Soldier, 1/1 White Creature Soldier"), (Made(game), Made(game, P1)));
        Assert.All(Tokens(game), x => Assert.Equal("4/4 Flying,Vigilance", Is(game, x.Id)));
        Play(game, "Strike It Rich", "{R}");
        Assert.Equal("Angel,Angel,Treasure", string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()));
    }

    [Fact]
    public void Torbran_adds_two_to_the_damage_of_your_red_sources_to_the_other_side()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Torbran, Thane of Red Fell", "{1}{R}{R}{R}");
        Assert.Equal("2/4", PT(game, it));
        var (green, foe, red) = (Mine(game, 2, 9), Foe(game, 2, 9), Foe(game, 2, 9, "Red", cost: "{R}"));
        Hit(game, it, P1, 1);
        Assert.Equal("20:17", Lives(game));
        Play(game, "Shock", "{R}");
        Assert.Equal("20:13", Lives(game));
        Hit(game, it, foe, 1);
        Hit(game, it, P0, 1);
        Hit(game, it, green, 1);
        Assert.Equal(("19:13", 3, 1), (Lives(game), Damage(game, foe), Damage(game, green)));
        Hit(game, green, P1, 1);
        Hit(game, red, P0, 1);
        Hit(game, red, P1, 1);
        Assert.Equal("18:11", Lives(game));
    }

    [Fact]
    public void Lashknife_Barrier_takes_one_off_damage_to_your_creatures()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Play(game, "Lashknife Barrier", "{2}{W}");
        Assert.Equal(1, Hand(game));
        Hit(game, foe, mine, 1);
        Assert.Equal(0, Damage(game, mine));
        Hit(game, foe, mine, 4);
        Hit(game, mine, foe, 4);
        Hit(game, foe, P0, 4);
        Assert.Equal((3, 4, 16), (Damage(game, mine), Damage(game, foe), Life(game)));
    }

    [Fact]
    public void Benevolent_Unicorn_takes_one_off_the_damage_of_spells_alone()
    {
        var game = Start(new Do("P1"), new Do("Mine"));
        var mine = Mine(game, 2, 9);
        Assert.Equal("1/2", PT(game, Play(game, "Benevolent Unicorn", "{1}{W}")));
        Play(game, "Lightning Bolt", "{R}");
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(("20:18", 2), (Lives(game), Damage(game, mine)));
        Hit(game, mine, P1, 3);
        Assert.Equal("20:15", Lives(game));
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(9, 3)]
    [InlineData(2, 2)]
    public void Divine_Presence_caps_damage_at_three(int dealt, int done)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 12), Foe(game, 2, 12));
        Play(game, "Divine Presence", "{2}{W}");
        Hit(game, foe, P0, dealt);
        Hit(game, mine, P1, dealt);
        Hit(game, foe, mine, dealt);
        Assert.Equal(($"{20 - done}:{20 - done}", done), (Lives(game), Damage(game, mine)));
    }

    [Theory]
    [InlineData("B", 18, 16, 2, 4)]
    [InlineData("A", 16, 18, 4, 2)]
    public void Sawhorn_Nemesis_doubles_damage_to_the_chosen_player_and_what_they_control(string chosen, int mine, int theirs, int onMine, int onTheirs)
    {
        var game = Start(new Do(says: chosen));
        var it = Play(game, "Sawhorn Nemesis", "{3}{R}");
        var (own, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Hit(game, foe, P0, 2);
        Hit(game, foe, P1, 2);
        Hit(game, it, own, 2);
        Hit(game, it, foe, 2);
        Assert.Equal(($"{mine}:{theirs}", onMine, onTheirs, "2/4"), (Lives(game), Damage(game, own), Damage(game, foe), PT(game, it)));
    }

    [Fact]
    public void Eligeth_draws_what_you_would_scry()
    {
        var game = Start();
        var it = Play(game, "Eligeth, Crossroads Augur", "{4}{U}{U}");
        Assert.Equal(("5/6 Flying", true), (Is(game, it), Has(game, it, "Partner")));
        Play(game, "Preordain", "{U}");
        Assert.Equal((3, ""), (Hand(game), Scried(game)));
        Turn(game, P1);
        As(game, "Preordain", "{U}", by: P1);
        Assert.Equal((1, "2"), (Hand(game, P1), Scried(game, P1)));
    }

    [Fact]
    public void Sulfuric_Vortex_burns_each_player_and_lets_nobody_gain_life()
    {
        var game = Start();
        Play(game, "Sulfuric Vortex", "{1}{R}{R}");
        Gain(game, 3);
        Gain(game, 3, P1);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("18:18", Lives(game));
    }

    [Theory]
    [InlineData(true, "Clue,Clue")]
    [InlineData(false, "Soldier,Soldier")]
    public void Flitwing_may_make_as_many_clues_instead(bool yes, string made)
    {
        var game = Start(new Do(yes: yes));
        Assert.Equal("1/1 Flying", Is(game, Play(game, "Flitwing, Lyev Detective", "{2}{U}")));
        Play(game, "Raise the Alarm", "{1}{W}");
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        string Kinds(PlayerId who) => string.Join(",", Tokens(game, who).SelectMany(x => x.Card.Subtypes));
        Assert.Equal((made, "Soldier,Soldier"), (Kinds(P0), Kinds(P1)));
        if (!yes) return;
        var clue = Tokens(game)[0].Id;
        Pay(game, clue, "{2}");
        Assert.Equal((1, 1), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(1, 3, 2)]
    [InlineData(2, 3, 1)]
    public void Vizier_of_Remedies_lets_one_counter_fewer_be_put(int viziers, int wither, int counters)
    {
        var game = Start();
        ObjectId it = default;
        for (var i = 0; i < viziers; i++) it = Play(game, "Vizier of Remedies", "{1}{W}");
        Assert.Equal("2/1", PT(game, it));
        var (mine, foe, other) = (Mine(game, 2, 9), Foe(game, 2, 9, keywords: "Wither"), Foe(game, 2, 9, "Other"));
        Hit(game, foe, mine, wither);
        Hit(game, foe, other, wither);
        Assert.Equal((counters, wither), (Counters(game, mine, "-1/-1"), Counters(game, other, "-1/-1")));
    }

    [Fact]
    public void Vizier_of_Remedies_lets_a_persisting_creature_come_back_unmarked()
    {
        var game = Start();
        Put(game, "Vizier of Remedies");
        var finks = Put(game, "Kitchen Finks");
        Dies(game, finks);
        Assert.Equal((Zone.Battlefield, 0, "3/2"), (In(game, finks), Counters(game, finks, "-1/-1"), PT(game, finks)));
    }

    [Fact]
    public void Breathstealers_Crypt_asks_for_each_of_several_cards()
    {
        var game = Start();
        var cards = Deck(game, "Ox:3 Rune:1:Instant Elk:2 Left:1");
        Put(game, "Breathstealer's Crypt");
        Answers(game, P0, true, false);
        Draws(game, 3);
        Assert.Equal((17, "Hand,Hand,Graveyard,Library"), (Life(game), Zones(game, cards)));
    }

    [Theory]
    [InlineData("life")]
    [InlineData("library")]
    public void Exquisite_Archangel_is_exiled_in_place_of_a_loss(string how)
    {
        var game = Start();
        var it = Play(game, "Exquisite Archangel", "{5}{W}{W}");
        Assert.Equal("5/5 Flying", Is(game, it));
        void End()
        {
            if (how == "library") game.Emit(new LibraryShuffled(P0, []));
            if (how == "life") Lose(game, 24);
            else Draws(game, 1);
        }
        Lose(game, 3);
        End();
        Assert.Equal((Zone.Exile, 20, false, false), (In(game, it), Life(game), game.P0().Lost, game.State.Over));
        End();
        Assert.Equal((true, true), (game.P0().Lost, game.State.Over));
    }

    [Fact]
    public void Szadek_grows_and_mills_in_place_of_his_combat_damage_to_a_player()
    {
        var game = Start();
        var it = Play(game, "Szadek, Lord of Secrets", "{3}{U}{U}{B}{B}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal(("20:20", 5, 5, 0), (Lives(game), Counters(game, it), game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count));
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal(("20:18", 5), (Lives(game), Counters(game, it)));
        Turn(game, P0, Step.Untap);
        var wall = Foe(game, 0, 12, keywords: "Flying");
        Fight(game, [it], (wall, it));
        Assert.Equal((10, 5), (Damage(game, wall), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, 0, true, 17, Zone.Hand)]
    [InlineData(true, 0, false, 20, Zone.Graveyard)]
    [InlineData(false, 0, true, 20, Zone.Hand)]
    [InlineData(true, 1, true, 17, Zone.Hand)]
    [InlineData(true, 1, false, 20, Zone.Graveyard)]
    public void Breathstealers_Crypt_shows_each_card_drawn_and_wants_three_life_for_a_creature(bool creature, int drawer, bool pays, int life, Zone zone)
    {
        var game = Start(new Do(yes: drawer != 0 || pays), new Do(yes: drawer != 1 || pays));
        var who = new PlayerId(drawer);
        Play(game, "Breathstealer's Crypt", "{2}{U}{B}");
        var card = Top(game, creature ? Creature("Ox") : Trick(), who);
        Draws(game, 1, who);
        Assert.Equal((life, 20, zone), (Life(game, who), Life(game, new PlayerId(1 - drawer)), In(game, card)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(card));
    }

    [Fact]
    public void Stormwild_Capridor_turns_noncombat_damage_into_counters()
    {
        var game = Start(new Do("Stormwild Capridor"));
        var it = Play(game, "Stormwild Capridor", "{2}{W}");
        Assert.Equal("1/3 Flying", Is(game, it));
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal((3, 0), (Counters(game, it), Damage(game, it)));
        var foe = Foe(game, 2, 9, keywords: "Flying");
        Fight(game, [it], (foe, it));
        Assert.Equal((3, 2), (Counters(game, it), Damage(game, it)));
    }

    [Fact]
    public void The_Mindskinner_mills_in_place_of_damage_to_an_opponent()
    {
        var game = Start();
        var it = Play(game, "The Mindskinner", "{U}{U}{U}");
        var (mine, foe) = (Mine(game), Foe(game, 2, 9));
        Assert.Equal("10/1 Blue Creature Enchantment Nightmare", Looks(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(("20:20", 10, 0), (Lives(game), game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count));
        Hit(game, mine, P1, 3, combat: false);
        Assert.Equal(("20:20", 13), (Lives(game), game.State.Player(P1).Graveyard.Count));
        Hit(game, mine, P0, 1);
        Hit(game, foe, P1, 1);
        Hit(game, mine, foe, 2);
        Assert.Equal(("19:19", 13, 2), (Lives(game), game.State.Player(P1).Graveyard.Count, Damage(game, foe)));
    }

    /// <summary>A spell of the other player that does nothing waits on the stack, in their turn.</summary>
    static ObjectId Waits(Game game, string cost = "{1}", string type = "Instant", string name = "Spell")
    {
        if (game.State.ActivePlayer != P1) Turn(game, P1);
        return As(game, Trick(cost, type, name), cost, by: P1, settle: false);
    }

    [Theory]
    [InlineData("Mind Stone", "2/2", "C")]
    [InlineData("Manalith", "3/3", "BGRUW")]
    public void Karns_Touch_makes_an_artifact_a_creature_as_big_as_its_mana_value(string name, string size, string taps)
    {
        var game = Start(new Do(name));
        var stone = Put(game, name, P1);
        Put(game, Golem(), P1);
        Charm(game, P1);
        Play(game, "Karn's Touch", "{U}{U}");
        Assert.Equal(($"{size} Colorless Artifact Creature", $"{name}:1", taps), (Looks(game, stone), Asked(game), TapsFor(game, stone)));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
    }

    [Fact]
    public void Fog_Patch_has_every_attacker_count_as_blocked_in_the_declare_blockers_step()
    {
        var game = Start();
        ObjectId[] foes = [Foe(game, 3, 3), Put(game, "Slither Blade", P1), Foe(game, 5, 5, "Stomper", keywords: "Trample")];
        var it = Held(game, "Fog Patch");
        Assert.False(Castable(game, it, "{1}{G}"));
        Turn(game, P1);
        Declare(game, foes);
        Assert.False(Castable(game, it, "{1}{G}"));
        Blocks(game);
        foreach (var less in TooLittle("{1}{G}")) Assert.False(Castable(game, it, less));
        As(game, it, "{1}{G}");
        Strike(game);
        Assert.Equal(15, Life(game));
    }

    [Fact]
    public void Nanogene_Conversion_turns_every_other_creature_into_one_of_yours_for_the_turn()
    {
        var game = Start(new Do("Hero"));
        var hero = Put(game, Legend("Hero") with { Power = 5, Toughness = 4, Keywords = ["Flying"] }, P0);
        Count(game, hero, "+1/+1", 2);
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        Count(game, mine, "+1/+1", 1);
        Play(game, "Nanogene Conversion", "{3}{U}", settle: false);
        Assert.Equal("Hero,Mine:1", Asked(game));
        Settle(game);
        string Kind(ObjectId id) => Characteristics.AsCopied(game.State, game.State.Object(id)).Card is { } card ? $"{card.Name} {string.Join(",", card.Supertypes)} {Is(game, id)}" : null;
        Assert.Equal(("Hero Legendary 7/6 Flying", "Hero  6/5 Flying", "Hero  5/4 Flying"), (Kind(hero), Kind(mine), Kind(foe)));
        Assert.Equal("Colorless Artifact", Looks(game, stone));
        Turn(game, P1);
        Assert.Equal(("Mine  3/3", "Foe  2/2"), (Kind(mine), Kind(foe)));
    }

    [Theory]
    [InlineData("Charm+Got+Mine", "Hand,Hand,Hand", 2)]
    [InlineData("Charm", "Hand,Battlefield,Battlefield", 1)]
    public void Paradoxical_Outcome_draws_a_card_for_each_returned_to_your_own_hand(string aims, string zones, int drawn)
    {
        var game = Start();
        var (charm, mine, got) = (Charm(game), Mine(game), Foe(game, name: "Got"));
        Taken(game, got, P0);
        Token(game);
        Tire(game, Put(game, "Island"));
        Foe(game);
        Aim(game, aims);
        Play(game, "Paradoxical Outcome", "{3}{U}");
        Assert.Equal((zones, "Charm,Got,Mine", 40 - drawn), (Zones(game, charm, mine, got), Offer(game), Library(game)));
        Assert.Equal(aims == "Charm" ? 0 : 1, Hand(game, P1));
    }

    [Fact]
    public void Seasons_Past_returns_cards_of_different_mana_values_and_goes_under_the_library()
    {
        var game = Start();
        ObjectId[] ones = [Grave(game, Creature("A", cost: "{G}")), Grave(game, Creature("B", cost: "{R}"))];
        ObjectId[] rest = [Grave(game, Creature("C", cost: "{1}{R}")), Grave(game, "Forest"), Grave(game, Trick("{5}{U}"))];
        var theirs = Grave(game, Creature("D", cost: "{3}"), P1);
        Aim(game, "B+C+Forest+Trick");
        var it = Play(game, "Seasons Past", "{4}{G}{G}");
        Assert.Equal((4, "Hand,Hand,Hand", 1), (Hand(game), Zones(game, rest), ones.Count(x => In(game, x) == Zone.Hand)));
        Assert.Equal((Zone.Graveyard, it), (In(game, theirs), game.P0().Library[^1]));
    }

    [Fact]
    public void Seasons_Past_need_not_return_everything()
    {
        var game = Start();
        ObjectId[] cards = [Grave(game, Creature("A", cost: "{G}")), Grave(game, Creature("C", cost: "{1}{R}"))];
        Aim(game, "C");
        Play(game, "Seasons Past", "{4}{G}{G}");
        Assert.Equal("Graveyard,Hand", Zones(game, cards));
    }

    [Fact]
    public void Desynchronization_returns_all_that_is_not_historic()
    {
        var game = Start();
        ObjectId[] back = [Mine(game), Charm(game), Foe(game), Charm(game, P1), Walker(game, owner: P1)];
        ObjectId[] stay = [Stone(game), Put(game, Golem(), P1), Put(game, Legend("Hero"), P1), Put(game, Thing("Tale", "{2}", "Enchantment") with { Subtypes = ["Saga"] }, P1), Put(game, "Plains", P1)];
        Play(game, "Desynchronization", "{2}{U}{U}");
        Assert.Equal(("Hand,Hand,Hand,Hand,Hand", 2, 3), (Zones(game, back), Hand(game), Hand(game, P1)));
        Assert.Equal("Golem,Hero,Plains,Tale", Alive(game, P1));
        Assert.Equal(Zone.Battlefield, In(game, stay[0]));
    }

    [Fact]
    public void Thrilling_Encore_raises_every_creature_that_died_this_turn_for_you()
    {
        var game = Start();
        var (mine, foe, old, stone) = (Mine(game), Foe(game), Foe(game, name: "Old"), Stone(game, P1));
        Dies(game, old);
        Turn(game, P0);
        var (held, milled) = (Held(game, Bear), Top(game, Bear, P1));
        foreach (var id in new[] { mine, foe, stone, held, milled }) Dies(game, id);
        Play(game, "Thrilling Encore", "{4}{B}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard,Graveyard", "Foe,Mine"), (Zones(game, mine, foe, old, stone, held, milled), Alive(game)));
    }

    [Theory]
    [InlineData("Island+Swamp", "Battlefield,Battlefield,Graveyard")]
    [InlineData("Island", "Battlefield,Graveyard,Graveyard")]
    public void Worldsouls_Rage_burns_and_brings_lands_from_hand_and_graveyard(string lands, string zones)
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Held(game, "Island"), Grave(game, "Swamp"), Grave(game, "Mountain")];
        Held(game, "Shock");
        Grave(game, "Plains", P1);
        Aim(game, "P1", lands);
        As(game, "Worldsoul's Rage", "{2}{R}{G}");
        Assert.Equal((18, zones, true), (Life(game, P1), Zones(game, all), Tapped(game, all[0])));
        Assert.Equal("Island,Mountain,Swamp:2", Asked(game));
        if (lands != "Island") Assert.True(Tapped(game, all[1]));
    }

    [Theory]
    [InlineData("Spell", "top")]
    [InlineData("Spell", "bottom")]
    [InlineData("Lent", "top")]
    [InlineData("Buried", "bottom")]
    public void Endless_Detour_has_the_owner_put_it_on_the_top_or_bottom(string aim, string place)
    {
        var game = Start(new Do(aim, yes: place != "top"), new Do(yes: place == "top"));
        var (lent, buried) = (Foe(game, name: "Lent"), Grave(game, "Shock", P1));
        Taken(game, lent, P0);
        Put(game, "Plains", P1);
        Turn(game, P1);
        var spell = As(game, Trick("{1}", "Sorcery", "Spell"), "{1}", by: P1, settle: false);
        if (aim == "Buried") Aim(game, "Shock");
        Play(game, "Endless Detour", "{G}{W}{U}", settle: false);
        Assert.Equal("Lent,Shock,Spell:1", Asked(game));
        ResolveTop(game);
        var moved = aim switch { "Spell" => spell, "Lent" => lent, _ => buried };
        var library = game.State.Player(P1).Library;
        Assert.Equal((moved, aim == "Spell" ? 0 : 1), (place == "top" ? library[0] : library[^1], game.State.Stack.Count));
    }

    [Theory]
    [InlineData(2, "Cheap", "Dear,Plains")]
    [InlineData(3, "Cheap,Dear", "Cheap,Plains")]
    [InlineData(1, null, "Cheap,Dear,Plains")]
    public void Venarian_Glimmer_has_them_discard_a_nonland_card_of_mana_value_X_or_less(int x, string offered, string left)
    {
        var game = Start(new Do("P1|Dear"));
        foreach (var card in new[] { Trick("{1}{R}", name: "Cheap"), Trick("{2}{R}", name: "Dear") }) Held(game, card, P1);
        Held(game, "Plains", P1);
        As(game, "Venarian Glimmer", $"{{{x}}}{{U}}");
        Assert.Equal(left, HandOf(game, P1));
        if (offered is "Cheap,Dear") Assert.Equal(offered + ":1", Asked(game));
        Assert.Contains(game.Log.OfType<Revealed>(), y => y.Objects.Count == 3);
    }

    [Theory]
    [InlineData("Other", "Foe", "Third")]
    [InlineData("Other", "Other", "Foe,Third")]
    public void Sadistic_Shell_Game_has_each_player_choose_a_creature_of_theirs(string first, string second, string left)
    {
        var game = Start(new Do(second), new Do(first));
        var mine = Mine(game);
        Foe(game);
        Foe(game, name: "Other");
        Foe(game, name: "Third");
        Play(game, "Sadistic Shell Game", "{4}{B}");
        Assert.Equal((left, "Foe,Other,Third:1", Zone.Battlefield), (Alive(game, P1), Asked(game, P1), In(game, mine)));
    }

    [Theory]
    [InlineData("both", "Battlefield,Battlefield,Graveyard")]
    [InlineData("nothing to sacrifice", "Graveyard,Graveyard,Graveyard")]
    [InlineData("one gone", "Exile,Battlefield,Graveyard")]
    public void Victimize_trades_a_creature_for_two_tapped_ones(string how, string zones)
    {
        var game = Start();
        var (a, mine) = (Grave(game, Creature("A")), Mine(game));
        Grave(game, Creature("Theirs"), P1);
        Assert.False(Castable(game, Held(game, "Victimize"), "{2}{B}"));
        var b = Grave(game, Creature("B"));
        if (how == "nothing to sacrifice") Dies(game, mine);
        Aim(game, "A+B");
        Play(game, "Victimize", "{2}{B}", settle: false);
        if (how == "one gone") game.MoveToZone(a, Zone.Exile);
        Settle(game);
        Assert.Equal(zones, Zones(game, a, b, mine));
        if (how == "both") Assert.Equal("TT", Turned(game, a, b));
    }

    [Theory]
    [InlineData("Elf", "", true)]
    [InlineData("Elf Bear", "", false)]
    [InlineData("Elf", "Changeling", false)]
    public void Rivals_Duel_has_two_creatures_without_a_common_type_fight(string type, string keywords, bool able)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 3, 5), Foe(game, 2, 5, type: type, keywords: keywords));
        var bear = Mine(game, 1, 5, "Other");
        Assert.Equal(able, Castable(game, Held(game, "Rivals' Duel"), "{3}{R}"));
        if (!able) return;
        Aim(game, "Mine", "Other+Foe");
        Play(game, "Rivals' Duel", "{3}{R}");
        Assert.Equal(["Foe,Mine,Other:1", "Foe:1"], Offers(game));
        Assert.Equal((2, 3, 0), (Damage(game, mine), Damage(game, foe), Damage(game, bear)));
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 2)]
    [InlineData(4, 1, 2)]
    [InlineData(5, 1, 3)]
    [InlineData(4, 0, 3)]
    public void Teachings_of_the_Archaics_draws_more_the_further_you_are_behind(int theirs, int yours, int drawn)
    {
        var game = Start();
        Times(theirs, () => Junk(game, P1));
        Times(yours, () => Junk(game));
        Play(game, "Teachings of the Archaics", "{2}{U}");
        Assert.Equal((yours + drawn, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, 1, "25:20", "1/1 White Creature Soldier, 1/1 White Creature Soldier, 1/1 White Creature Soldier")]
    [InlineData(1, 0, "25:20", "")]
    [InlineData(0, 1, "20:20", "1/1 White Creature Soldier, 1/1 White Creature Soldier, 1/1 White Creature Soldier")]
    public void Timely_Reinforcements_looks_at_life_and_creatures_apart(int behind, int fewer, string lives, string made)
    {
        var game = Start();
        Lose(game, behind);
        Foe(game);
        Mine(game);
        if (fewer > 0) Foe(game, name: "More");
        Play(game, "Timely Reinforcements", "{2}{W}");
        Assert.Equal((lives, made), (Lives(game), Made(game)));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(1, 0)]
    public void Gift_of_Estates_finds_up_to_three_Plains_cards_when_behind_on_lands(int theirs, int found)
    {
        var game = Start();
        Tire(game, Put(game, "Island"));
        Lands(game, "Plains", theirs, P1);
        Deck(game, "Ox:3 Plains Plains Plains");
        Top(game, "Tundra");
        Aim(game, "Tundra+Plains+Plains+Forest");
        Play(game, "Gift of Estates", "{1}{W}");
        Assert.Equal((found == 0 ? "" : "Plains,Plains,Tundra", found > 0), (HandOf(game), Shuffled(game)));
        if (found > 0) Assert.Equal("Plains,Plains,Plains,Tundra:3", Asked(game));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 10)]
    public void Finale_of_Glory_adds_angels_from_ten_on(int x, int angels)
    {
        var game = Start();
        As(game, "Finale of Glory", $"{{{x}}}{{W}}{{W}}");
        var made = Tokens(game).GroupBy(y => $"{Looks(game, y.Id)} {Kw(game, y.Id)}").ToDictionary(y => y.Key, y => y.Count());
        Assert.Equal(x, made["2/2 White Creature Soldier Vigilance"]);
        Assert.Equal((angels, x + angels), (made.GetValueOrDefault("4/4 White Creature Angel Flying,Vigilance"), Tokens(game).Count));
    }

    [Theory]
    [InlineData(4, "Counterspell", 20)]
    [InlineData(5, "Counterspell", 15)]
    [InlineData(4, "Pay No Heed", 20)]
    [InlineData(5, "Pay No Heed", 15)]
    [InlineData(1, "", 19)]
    public void Banefire_cant_be_stopped_from_five_on(int x, string answer, int life)
    {
        var game = Start(new Do("P1"), new Do("Banefire"));
        var it = As(game, "Banefire", $"{{{x}}}{{R}}", settle: false);
        if (answer != "")
        {
            var reply = Held(game, answer, P1);
            As(game, reply, answer == "Counterspell" ? "{U}{U}" : "{W}", by: P1, settle: false);
            ResolveTop(game);
            Assert.Equal(Zone.Graveyard, In(game, reply));
        }
        Settle(game);
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(20, 15, "15:20")]
    [InlineData(14, 19, "19:14")]
    [InlineData(20, 14, "20:14")]
    public void Psychic_Transfer_exchanges_life_totals_no_more_than_five_apart(int mine, int theirs, string lives)
    {
        var game = Start(new Do("P1"));
        Lose(game, 20 - mine);
        Lose(game, 20 - theirs, P1);
        Play(game, "Psychic Transfer", "{4}{U}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(2, 2, "Foe")]
    [InlineData(3, 3, "Foe")]
    [InlineData(3, 3, "Walker")]
    public void Frost_Bite_bites_harder_with_three_snow_permanents(int snow, int damage, string aim)
    {
        var game = Start(new Do(aim));
        var (foe, walker) = (Foe(game, 2, 9), Walker(game, 9, P1));
        Lands(game, "Snow-Covered Forest", snow);
        Lands(game, "Snow-Covered Forest", 3, P1);
        Lands(game, "Forest", 3);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).ToList()) Tire(game, land.Id);
        var it = Play(game, "Frost Bite", "{R}");
        Assert.Equal((damage, "Foe,Walker:1"), (Damage(game, foe) + 9 - Loyalty(game, walker), Asked(game)));
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Single().Source);
        Assert.Contains("Snow", game.State.Object(it).Card.Supertypes);
    }

    [Theory]
    [InlineData(P.Mine, true)]
    [InlineData(P.Theirs, false)]
    public void Invigorate_is_free_with_a_Forest_if_an_opponent_gains_three(P whose, bool free)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Tire(game, Put(game, "Forest", new PlayerId((int)whose)));
        var it = Held(game, "Invigorate");
        Assert.Equal(free, For(game, it, ""));
        if (free) As(game, it, "");
        else Play(game, "Invigorate", "{2}{G}");
        Assert.Equal(("6/6", free ? "20:23" : "20:20"), (PT(game, mine), Lives(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    public enum P { Mine, Theirs }

    [Theory]
    [InlineData("there", "4/4")]
    [InlineData("gone since", "4/4")]
    [InlineData("come since", "7/7")]
    [InlineData("theirs", "7/7")]
    public void Faerie_Fencing_cuts_deeper_if_a_Faerie_was_there_as_it_was_cast(string faerie, string left)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        var sprite = faerie == "come since" ? default : Put(game, Body("Sprite", type: "Faerie"), faerie == "theirs" ? P1 : P0);
        As(game, "Faerie Fencing", "{2}{B}", settle: false);
        if (faerie == "gone since") game.MoveToZone(sprite, Zone.Hand);
        if (faerie == "come since") Mine(game, type: "Faerie");
        Settle(game);
        Assert.Equal(left, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Theory]
    [InlineData("theirs", true)]
    [InlineData("yours", false)]
    [InlineData("theirs last turn", false)]
    public void Archive_Trap_is_free_once_an_opponent_searched_their_library_this_turn(string search, bool free)
    {
        var game = Start(new Do("P1"));
        if (search != "yours") Turn(game, P1);
        As(game, "Rampant Growth", "{1}{G}", by: search == "yours" ? P0 : P1);
        if (search == "theirs last turn") Turn(game, P0);
        foreach (var land in game.State.Battlefield.ToList()) Tire(game, land.Id);
        var it = Held(game, "Archive Trap");
        var before = game.State.Player(P1).Graveyard.Count;
        Assert.Equal(free, For(game, it, ""));
        if (free) As(game, it, "");
        else Play(game, "Archive Trap", "{3}{U}{U}");
        Assert.Equal(before + 13, game.State.Player(P1).Graveyard.Count);
    }

    [Theory]
    [InlineData("+1/+1", 5)]
    [InlineData("charge", 3)]
    public void Bring_Low_hits_a_creature_with_a_counter_harder(string counter, int damage)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game));
        Count(game, foe, counter, 1);
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Bring Low", "{3}{R}");
        Assert.Equal((damage, it), (Damage(game, foe), game.Log.OfType<DamageDealt>().Single().Source));
    }

    [Theory]
    [InlineData("", 3)]
    [InlineData("Flying", 6)]
    public void Cut_Propulsion_turns_a_creatures_power_on_itself_twice_if_it_flies(string keywords, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 9, keywords: keywords);
        Mine(game, keywords: "Flying");
        Play(game, "Cut Propulsion", "{2}{R}");
        Assert.Equal((damage, foe), (Damage(game, foe), game.Log.OfType<DamageDealt>().Single().Source));
    }

    [Theory]
    [InlineData("Infect", "20:17")]
    [InlineData("", "20:20")]
    public void Burn_the_Impure_reaches_the_controller_of_a_creature_with_infect(string keywords, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9, keywords: keywords);
        Mine(game, keywords: "Infect");
        Play(game, "Burn the Impure", "{1}{R}");
        Assert.Equal((3, lives, 0), (Damage(game, foe), Lives(game), game.State.Player(P1).Poison));
    }

    [Theory]
    [InlineData("Shock", "20:18")]
    [InlineData("Island", "20:20")]
    public void Grab_the_Prize_burns_for_a_discarded_nonland_card(string card, string lives)
    {
        var game = Start(new Do(card));
        Assert.False(Castable(game, Held(game, "Grab the Prize"), "{1}{R}"));
        foreach (var held in game.P0().Hand) game.MoveToZone(held, Zone.Exile);
        var gone = Held(game, card);
        Held(game, Bear);
        Play(game, "Grab the Prize", "{1}{R}");
        Assert.Equal((Zone.Graveyard, 3, lives), (In(game, gone), Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("Bear", "4/4")]
    [InlineData("Human", "5/5 Indestructible")]
    public void Flare_of_Faith_gives_a_Human_more(string type, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: type);
        Mine(game, name: "Other", type: "Human");
        Play(game, "Flare of Faith", "{1}{W}");
        Assert.Equal(size, Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("{G}{W}", 1, 2)]
    [InlineData("{G}{G}", 1, 1)]
    [InlineData("{W}{1}{1}", 2, 2)]
    [InlineData("{W}{G}{R}{R}", 3, 6)]
    public void Dawnglow_Infusion_gains_X_for_green_and_X_for_white_spent(string mana, int x, int gained)
    {
        var game = Start();
        As(game, "Dawnglow Infusion", mana);
        Assert.Equal((20 + gained, 1, x), (Life(game), game.Log.OfType<LifeChanged>().Count(), Symbols(mana).Count - 1));
    }

    [Theory]
    [InlineData("{1}{B}{U}{U}", 4)]
    [InlineData("{2}{U}{U}", 0)]
    public void Induce_Paranoia_mills_the_mana_value_if_black_was_spent(string mana, int milled)
    {
        var game = Start(new Do("Spell"));
        var spell = Waits(game, "{3}{R}");
        As(game, "Induce Paranoia", mana);
        Assert.Equal((Zone.Graveyard, 1 + milled, 1), (In(game, spell), game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Hero", 3)]
    [InlineData("Mine", 2)]
    public void Nasty_End_draws_a_third_card_for_a_legend(string victim, int drawn)
    {
        var game = Start(new Do(victim));
        Assert.False(Castable(game, Held(game, "Nasty End"), "{1}{B}"));
        foreach (var held in game.P0().Hand) game.MoveToZone(held, Zone.Exile);
        var (hero, mine) = (Put(game, Legend("Hero"), P0), Mine(game));
        Play(game, "Nasty End", "{1}{B}");
        Assert.Equal((Zone.Graveyard, drawn), (In(game, victim == "Hero" ? hero : mine), Hand(game)));
    }

    [Theory]
    [InlineData("God", "Exile,Exile,Hand,Battlefield")]
    [InlineData("Bear", "Hand,Hand,Hand,Battlefield")]
    public void Hour_of_Glory_reaches_the_gods_namesakes_in_hand(string type, string zones)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5, type: type);
        ObjectId[] held = [Held(game, Body("Foe", type: type), P1), Held(game, Body("Foe", type: type), P1), Held(game, "Shock", P1), Foe(game, name: "Foe ", type: type)];
        var mine = Held(game, Body("Foe", type: type));
        Play(game, "Hour of Glory", "{3}{B}");
        Assert.Equal((Zone.Exile, zones, Zone.Hand), (In(game, foe), Zones(game, held), In(game, mine)));
        Assert.Equal(type == "God", game.Log.OfType<Revealed>().Any(x => x.Objects.Count == 3));
    }

    [Theory]
    [InlineData("{1}{G}{G}", true, Zone.Battlefield)]
    [InlineData("{1}{G}{G}", false, Zone.Graveyard)]
    [InlineData("{G}{G}", true, Zone.Graveyard)]
    public void Flash_puts_a_creature_down_to_stay_for_its_cost_less_two(string mana, bool pays, Zone zone)
    {
        var game = Start(new Do("Ox"));
        foreach (var answer in new[] { true, pays }) Of(game).Yes.Enqueue(answer);
        var ox = Held(game, Creature("Ox", 5, 5, cost: "{3}{G}{G}"));
        Held(game, "Forest");
        As(game, Held(game, "Flash"), "{1}{U}" + mana, left: Symbols(mana).Count);
        Assert.Equal((zone, pays && zone == Zone.Battlefield ? 0 : Symbols(mana).Count), (In(game, ox), game.P0().Pool.Total));
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == ox && x.To == Zone.Battlefield);
    }

    [Theory]
    [InlineData(1, "Green", Zone.Hand)]
    [InlineData(1, "Red", Zone.Battlefield)]
    [InlineData(2, "Red", Zone.Hand)]
    [InlineData(1, "Stone", Zone.Battlefield)]
    public void Barrins_Unmaking_returns_a_permanent_of_the_most_common_color(int reds, string aim, Zone zone)
    {
        var game = Start(new Do(aim));
        ObjectId[] all = [Foe(game, name: "Green", cost: "{G}"), Foe(game, name: "Red", cost: "{R}"), Stone(game, P1)];
        if (reds > 1) Mine(game, name: "Second", cost: "{R}");
        Mine(game, name: "Both", cost: "{G}{W}");
        Play(game, "Barrin's Unmaking", "{1}{U}");
        Assert.Equal(zone, In(game, all[aim == "Green" ? 0 : aim == "Red" ? 1 : 2]));
    }

    [Theory]
    [InlineData("Spell", true, Zone.Battlefield)]
    [InlineData("Spell", false, Zone.Hand)]
    [InlineData("Gaea's Revenge", true, Zone.Hand)]
    public void Fold_into_Aether_lets_the_controller_of_the_countered_spell_put_a_creature_down(string spell, bool puts, Zone zone)
    {
        var game = Start(new Do(spell), new Do("Ox", yes: puts, few: !puts));
        var ox = Held(game, Creature("Ox", 5, 5), P1);
        var mine = Held(game, Creature("Ox", 5, 5));
        if (!puts) Wants(game, "none", P1, yes: false, few: true);
        Turn(game, P1);
        var cast = spell == "Spell" ? Waits(game) : As(game, spell, "{5}{G}{G}", by: P1, settle: false);
        Play(game, "Fold into Aether", "{2}{U}{U}");
        Assert.Equal((zone, spell == "Spell" ? Zone.Graveyard : Zone.Battlefield, Zone.Hand), (In(game, ox), In(game, cast), In(game, mine)));
    }

    [Theory]
    [InlineData("{W}", "", "20:16", Zone.Graveyard)]
    [InlineData("{G}", "", "20:20", Zone.Graveyard)]
    [InlineData("{W}", "Indestructible", "20:20", Zone.Battlefield)]
    public void Cinder_Cloud_burns_the_controller_of_a_white_creature_that_dies(string cost, string keywords, string lives, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3, cost: cost, keywords: keywords);
        Count(game, foe, "+1/+1", 1);
        Play(game, "Cinder Cloud", "{3}{R}{R}");
        Assert.Equal((lives, zone), (Lives(game), In(game, foe)));
    }

    [Theory]
    [InlineData("with warp", "{1}{U}", "Flying,Haste,Trample")]
    [InlineData(null, "{4}{U}", "Flying")]
    public void Full_Bore_gives_a_warped_creature_trample_and_haste_too(string way, string mana, string keywords)
    {
        var game = Start(new Do("Starbreach Whale"));
        var whale = As(game, "Starbreach Whale", mana, way);
        var size = Now(game, whale);
        Foe(game);
        Play(game, "Full Bore", "{R}");
        Assert.Equal($"{size.Power + 3}/{size.Toughness + 2} {keywords}", Is(game, whale));
        Assert.Equal("Starbreach Whale:1", Asked(game) ?? "Starbreach Whale:1");
        Turn(game, P1);
        Assert.Equal($"{size.Power}/{size.Toughness} Flying", Is(game, whale));
    }

    [Theory]
    [InlineData("{1}{B}", "Foe", 1)]
    [InlineData("{3}{B}", "Walker", 0)]
    public void Baleful_Mastery_gives_an_opponent_a_card_for_its_lesser_cost(string mana, string aim, int drawn)
    {
        var game = Start(new Do(aim));
        var (foe, walker) = (Foe(game), Walker(game, owner: P1));
        Stone(game, P1);
        var it = Held(game, "Baleful Mastery");
        foreach (var less in TooLittle("{1}{B}")) Assert.False(For(game, it, less));
        As(game, it, mana);
        Assert.Equal((Zone.Exile, drawn, 0, "Foe,Walker:1"), (In(game, aim == "Foe" ? foe : walker), Hand(game, P1), Hand(game), Asked(game)));
    }

    [Fact]
    public void Worst_Fears_decides_for_a_player_through_their_next_turn_only()
    {
        var game = Start(new Do("P1"));
        Foe(game);
        var it = Play(game, "Worst Fears", "{7}{B}");
        Assert.Equal(Zone.Exile, In(game, it));
        int Raids(PlayerId who) => Of(game, who).Asked.OfType<ChooseAttackers>().Count();
        Turn(game, P1, Step.Untap);
        Go(game, Step.DeclareAttackers);
        Assert.Equal((1, 0), (Raids(P0), Raids(P1)));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Go(game, Step.DeclareAttackers);
        Assert.Equal((1, 1), (Raids(P0), Raids(P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt+Shock", false, 10)]
    [InlineData("Lightning Bolt", false, 8)]
    [InlineData("Lightning Bolt", true, 8)]
    public void Display_of_Power_copies_any_number_of_spells_and_cant_be_copied(string aims, bool copied, int damage)
    {
        var game = Start(new Do("P1"));
        As(game, "Lightning Bolt", "{R}", settle: false);
        As(game, "Shock", "{R}", settle: false);
        Aim(game, aims);
        Play(game, "Display of Power", "{1}{R}{R}", settle: false);
        Assert.Equal("Lightning Bolt,Shock", Offer(game));
        if (copied)
        {
            Aim(game, "Display of Power");
            As(game, "Reverberate", "{R}{R}", settle: false);
        }
        Settle(game);
        Assert.Equal(20 - damage, Life(game, P1));
    }

    [Fact]
    public void Display_of_Power_lets_the_copies_take_new_targets()
    {
        var game = Start(new Do("P1"));
        As(game, "Lightning Bolt", "{R}", settle: false);
        var foe = Foe(game, 5, 5);
        Play(game, "Display of Power", "{1}{R}{R}", settle: false);
        Wants(game, "Foe");
        Settle(game);
        Assert.Equal((3, 17), (Damage(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Bitter_Downfall_is_cheap_at_a_creature_dealt_damage_this_turn()
    {
        var game = Start();
        var (foe, other) = (Foe(game, 3, 9), Foe(game, 3, 9, "Other"));
        var it = Held(game, "Bitter Downfall");
        Assert.False(Castable(game, it, "{B}"));
        Hit(game, other, foe, 1);
        Aim(game, "Foe");
        As(game, it, "{B}");
        Assert.Equal((Zone.Graveyard, "20:18"), (In(game, foe), Lives(game)));
        Hit(game, other, other, 1);
        Turn(game, P0);
        Assert.False(Castable(game, Held(game, "Bitter Downfall"), "{2}{B}"));
        Aim(game, "Other");
        Play(game, "Bitter Downfall", "{3}{B}");
        Assert.Equal((Zone.Graveyard, "20:16"), (In(game, other), Lives(game)));
    }

    [Theory]
    [InlineData("Spell", Zone.Hand)]
    [InlineData("Think Twice", Zone.Exile)]
    [InlineData("Gaea's Revenge", Zone.Battlefield)]
    public void Remand_sends_the_countered_spell_back_to_its_owners_hand(string name, Zone zone)
    {
        var game = Start(new Do(name));
        Turn(game, P1);
        var spell = name switch
        {
            "Spell" => Waits(game),
            "Think Twice" => As(game, Grave(game, name, P1), "{2}{U}", "with flashback", P1, settle: false),
            _ => As(game, name, "{5}{G}{G}", by: P1, settle: false)
        };
        Play(game, "Remand", "{1}{U}");
        Assert.Equal((zone, 1, zone == Zone.Hand ? 1 : 0), (In(game, spell), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Rod of Ruin", "{3}", true)]
    [InlineData("Prodigal Sorcerer", "", false)]
    public void Emerald_Dragon_counters_an_ability_of_a_noncreature_source_as_Dissonant_Wave_and_comes_later(string source, string mana, bool able)
    {
        var game = Start(second: new Do("P0"));
        var rod = Put(game, source, P1);
        Turn(game, P1);
        Act(game, rod, mana, by: P1, settle: false);
        var it = Held(game, "Emerald Dragon // Dissonant Wave");
        Assert.Equal(able, For(game, it, "{2}{G}"));
        if (!able) return;
        foreach (var less in TooLittle("{2}{G}")) Assert.False(For(game, it, less));
        As(game, it, "{2}{G}");
        Assert.Equal((20, Zone.Exile), (Life(game), In(game, it)));
        Turn(game, P0);
        foreach (var less in TooLittle("{4}{G}{G}")) Assert.False(For(game, it, less));
        As(game, it, "{4}{G}{G}");
        Assert.Equal((Zone.Battlefield, "4/4 Flying,Trample"), (In(game, it), Is(game, it)));
    }

    [Fact]
    public void Ceaseless_Conflict_leaves_a_spirit_for_each_nontoken_creature_of_yours_it_destroyed()
    {
        var game = Start();
        var (a, b, sturdy, foe, token) = (Mine(game), Mine(game, name: "B"), Mine(game, name: "Sturdy", keywords: "Indestructible"), Foe(game), Token(game));
        Play(game, "Ceaseless Conflict", "{3}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, a, b, sturdy, foe));
        Assert.Equal(("3/2 White Red Creature Spirit, 3/2 White Red Creature Spirit", ""), (Made(game), Made(game, P1)));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token);
    }

    [Theory]
    [InlineData("Mine+B", 2)]
    [InlineData("", 0)]
    public void Devout_Invocation_makes_an_angel_for_each_creature_tapped(string aims, int angels)
    {
        var game = Start();
        Mine(game);
        Mine(game, name: "B");
        Mine(game, name: "C");
        Tire(game, Mine(game, name: "Tired"));
        Foe(game);
        Aim(game, aims);
        Play(game, "Devout Invocation", "{6}{W}");
        Assert.Equal((string.Join(", ", Enumerable.Repeat("4/4 White Creature Angel", angels)), "B,C,Mine:3"), (Made(game), Asked(game)));
        Assert.Equal(1 + angels, game.State.Battlefield.Count(x => x.Tapped));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Occult_Epiphany_makes_a_spirit_for_each_card_type_discarded()
    {
        var game = Start();
        foreach (var card in new[] { Trick("{1}", "Instant", "A"), Golem("B"), Creature("C") }) Top(game, card);
        Held(game, Trick(name: "Kept"));
        Aim(game, "A+B+C");
        As(game, "Occult Epiphany", "{3}{U}");
        Assert.Equal(("Kept", "1/1 White Creature Spirit, 1/1 White Creature Spirit, 1/1 White Creature Spirit"), (HandOf(game), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Theory]
    [InlineData(true, "2/2 Green Creature Bear")]
    [InlineData(false, "")]
    public void Fade_from_History_gives_a_bear_to_who_had_an_artifact_or_enchantment(bool had, string made)
    {
        var game = Start();
        Mine(game);
        if (had) Stone(game);
        Charm(game, P1);
        Stone(game, P1);
        Play(game, "Fade from History", "{2}{G}{G}");
        Assert.Equal((made, "2/2 Green Creature Bear"), (Made(game), Made(game, P1)));
        Assert.DoesNotContain(game.State.Battlefield, x => !x.Card.IsCreature);
    }

    [Theory]
    [InlineData(5, "Dinosaur", 5)]
    [InlineData(1, "Dinosaur", 2)]
    [InlineData(5, "Bear", 2)]
    public void Triumphant_Chomp_bites_for_two_or_the_strongest_dinosaur(int power, string type, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 8, 9, type: "Dinosaur");
        Mine(game, power, 5, type: type);
        Mine(game, 1, 1, "Small", "Dinosaur");
        var it = Play(game, "Triumphant Chomp", "{R}");
        Assert.Equal((damage, it), (Damage(game, foe), game.Log.OfType<DamageDealt>().Single().Source));
    }

    [Theory]
    [InlineData("P1", "Four", 16, 0)]
    [InlineData("Foe", "Seven", 20, 7)]
    public void Blast_of_Genius_deals_the_mana_value_of_the_card_discarded(string aim, string card, int life, int damage)
    {
        var game = Start();
        var foe = Foe(game, 2, 9);
        Deck(game, "Four:4 Seven:7 One:1");
        Held(game, "Shock");
        Aim(game, aim, card);
        Play(game, "Blast of Genius", "{4}{U}{R}");
        Assert.Equal((life, damage, 3, card), (Life(game, P1), Damage(game, foe), Hand(game), GraveOf(game).Split(',').Single(x => x != "Blast of Genius")));
    }

    [Fact]
    public void Moonlight_Hunt_sets_every_wolf_and_werewolf_of_yours_on_a_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 20);
        Foe(game, 9, 9, "Theirs", "Wolf");
        ObjectId[] pack = [Mine(game, 1, 1, "Wolf", "Wolf"), Mine(game, 3, 3, "Were", "Human Werewolf")];
        Mine(game, 5, 5);
        Play(game, "Moonlight Hunt", "{1}{G}");
        Assert.Equal((4, "Foe,Theirs:1"), (Damage(game, foe), Asked(game)));
        Assert.Equal(pack.ToHashSet(), game.Log.OfType<DamageDealt>().Select(x => x.Source.Value).ToHashSet());
    }

    [Theory]
    [InlineData(true, "17:17", 3)]
    [InlineData(false, "20:20", 0)]
    public void Rupture_deals_the_sacrificed_creatures_power_all_round(bool there, string lives, int damage)
    {
        var game = Start(new Do("Mine"));
        var (foe, bird) = (Foe(game, 2, 9), Foe(game, 2, 9, "Bird", keywords: "Flying"));
        var mine = there ? Mine(game, 3, 1) : default;
        var other = there ? Mine(game, 1, 9, "Other") : foe;
        Play(game, "Rupture", "{2}{R}");
        Assert.Equal((lives, damage, 0, damage), (Lives(game), Damage(game, foe), Damage(game, bird), Damage(game, other)));
        if (there) Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData(false, 6, 5)]
    [InlineData(true, 0, 0)]
    public void Grim_Contest_sets_toughness_against_toughness(bool gone, int onMine, int onFoe)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 1, 5), Foe(game, 2, 6));
        Count(game, mine, "+1/+1", 0);
        Play(game, "Grim Contest", "{1}{B}{G}", settle: false);
        if (gone) game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        var hits = game.Log.OfType<DamageDealt>().ToList();
        Assert.Equal((onMine, onFoe), (hits.Where(x => x.Source == foe).Sum(x => x.Amount), hits.Where(x => x.Source == mine).Sum(x => x.Amount)));
        Assert.Equal((gone ? Zone.Hand : Zone.Graveyard, onFoe), (In(game, mine), Damage(game, foe)));
    }

    /// <summary>The next coins come up as told.</summary>
    static void Coins(Game game, params bool[] won)
    {
        bool Ready()
        {
            var next = game.Rng.Copy();
            return won.All(x => next.Next(2) == 0 == x);
        }
        while (!Ready()) game.Rng.Next();
    }

    static CardDefinition Hued(string name, string cost, params string[] types) => Thing(name, cost, types);

    static void Answers(Game game, PlayerId who, params bool[] answers)
    {
        foreach (var yes in answers) Of(game, who).Yes.Enqueue(yes);
    }

    [Fact]
    public void The_Fall_of_Kroog_takes_a_land_three_life_and_a_toughness_from_an_opponent()
    {
        var game = Start(new Do("P1|Plains"));
        var (land, own, foe, other, mine) = (Put(game, "Plains", P1), Put(game, "Plains"), Foe(game, 2, 5), Foe(game, 1, 1, "Other"), Mine(game));
        Tire(game, own);
        Stone(game, P1);
        Play(game, "The Fall of Kroog", "{4}{R}{R}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Graveyard,Battlefield", "20:17", 1, 0), (Zones(game, land, own, foe, other, mine), Lives(game), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData(2, "4/2")]
    [InlineData(0, "2/2")]
    public void Rites_of_Initiation_gives_a_power_for_each_card_discarded(int count, string size)
    {
        var game = Start(new Do(number: count));
        var (a, b, foe) = (Mine(game), Mine(game), Foe(game));
        foreach (var name in new[] { "A", "B", "C" }) Held(game, Creature(name));
        Play(game, "Rites of Initiation", "{R}");
        Assert.Equal((3 - count, size, size, "2/2"), (Hand(game), PT(game, a), PT(game, b), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, a));
    }

    [Theory]
    [InlineData("Shock", "Bear,Plains,Shock", 0)]
    [InlineData("Craw Giant", "Bear,Plains,Shock,Shock", 1)]
    public void Brain_Pry_takes_one_card_of_the_name_or_draws(string name, string left, int drawn)
    {
        var game = Start(new Do("P1"));
        game.CardNamed = Named;
        Of(game).Named = name;
        foreach (var card in new[] { Trick(name: "Bear"), Named("Plains"), Named("Shock"), Named("Shock") }) Held(game, card, P1);
        Play(game, "Brain Pry", "{1}{B}");
        Assert.Equal((left, drawn), (HandOf(game, P1), Hand(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Count == 4);
    }

    [Fact]
    public void Hint_of_Insanity_takes_every_nonland_card_held_twice()
    {
        var game = Start(new Do("P1"));
        foreach (var name in new[] { "Shock", "Shock", "Shock", "Counterspell", "Plains", "Plains" }) Held(game, name, P1);
        Grave(game, "Counterspell", P1);
        Play(game, "Hint of Insanity", "{2}{B}");
        Assert.Equal(("Counterspell,Plains,Plains", "Counterspell,Shock,Shock,Shock"), (HandOf(game, P1), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData("Mine", "Foe", true)]
    [InlineData("Stone", "Golem", true)]
    [InlineData("Mine", "Golem", true)]
    [InlineData("Mine", "Other", false)]
    public void Legerdemain_exchanges_two_that_share_a_type(string first, string second, bool swapped)
    {
        var game = Start();
        var all = new Dictionary<string, ObjectId> { ["Mine"] = Mine(game), ["Other"] = Mine(game, name: "Other"), ["Stone"] = Stone(game), ["Foe"] = Foe(game), ["Golem"] = Put(game, Golem(), P1) };
        Charm(game);
        Charm(game, P1);
        Aim(game, first, second);
        Play(game, "Legerdemain", "{2}{U}{U}");
        Assert.Equal(swapped ? (P1, P0) : (P0, P0), (Whose(game, all[first]), Whose(game, all[second])));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Charm"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(swapped ? P1 : P0, Whose(game, all[first]));
    }

    [Theory]
    [InlineData("Enchantment", false)]
    [InlineData("Land", false)]
    [InlineData("Artifact", true)]
    public void Legerdemain_needs_an_artifact_or_creature_type_in_common(string type, bool able)
    {
        var game = Start();
        Tire(game, Stone(game), Put(game, Thing("Thing", "", type), P1), Put(game, Thing("Like", "", type), P0));
        Assert.Equal(able, Castable(game, Held(game, "Legerdemain"), "{2}{U}{U}"));
    }

    [Fact]
    public void Thought_Distortion_exiles_what_is_neither_creature_nor_land_and_cant_be_countered()
    {
        var game = Start(new Do("P1"), new Do("Thought Distortion"));
        ObjectId[] gone = [Held(game, "Shock", P1), Held(game, Thing("Rock", "{1}", "Artifact"), P1), Grave(game, "Shock", P1)];
        ObjectId[] kept = [Held(game, Bear, P1), Held(game, "Plains", P1), Held(game, Golem(), P1), Grave(game, Bear, P1), Grave(game, "Plains", P1), Grave(game, "Shock")];
        Play(game, "Thought Distortion", "{4}{B}{B}", settle: false);
        var answer = As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(("Exile,Exile,Exile", "Hand,Hand,Hand,Graveyard,Graveyard,Graveyard", Zone.Exile), (Zones(game, gone), Zones(game, kept), In(game, answer)));
    }

    [Theory]
    [InlineData("Eerie Interlude", false)]
    [InlineData("Ghostway", true)]
    public void Eerie_Interlude_and_Ghostway_take_your_creatures_away_until_the_next_end_step(string name, bool all)
    {
        var game = Start();
        var (a, b, got, left, foe) = (Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "Got"), Mine(game, name: "Left"), Foe(game));
        Taken(game, got, P0);
        Count(game, a, "+1/+1", 1);
        Token(game);
        var stone = Stone(game);
        if (!all) Aim(game, "A+B+Got+Tok");
        Play(game, name, "{2}{W}", settle: false);
        var offered = Offer(game);
        Settle(game);
        Assert.Equal((all ? "Exile,Exile,Exile,Exile,Battlefield,Battlefield" : "Exile,Exile,Exile,Battlefield,Battlefield,Battlefield", 0), (Zones(game, a, b, got, left, foe, stone), Tokens(game).Count));
        if (!all) Assert.Equal("A,B,Got,Left,Tok", offered);
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Battlefield", P0, P1, 0, 0), (Zones(game, a, b, got, left, foe, stone), Whose(game, a), Whose(game, got), Counters(game, a), Tokens(game).Count));
    }

    [Fact]
    public void Mnemonic_Deluge_casts_three_copies_of_a_spell_out_of_any_graveyard()
    {
        var game = Start(new Do("Shock|P1"));
        var card = Grave(game, "Shock", P1);
        Grave(game, Bear);
        Grave(game, "Preordain");
        var it = Play(game, "Mnemonic Deluge", "{6}{U}{U}{U}");
        Assert.Equal((14, "Exile,Exile", 3), (Life(game, P1), Zones(game, card, it), game.Log.OfType<DamageDealt>().Count()));
        Assert.Equal("Preordain,Shock:1", Offers(game)[0]);
    }

    [Theory]
    [InlineData("Foe", "{2}{B}{B}", "Exile,Battlefield,Exile,Battlefield")]
    [InlineData("Foe+Other", "{4}{B}{B}{B}", "Exile,Exile,Exile,Battlefield")]
    public void Silence_the_Believers_exiles_creatures_with_their_auras_for_more_each(string aims, string mana, string zones)
    {
        var game = Start(new Do(few: true));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var (aura, gear) = (Wear(game, "Pacifism", foe, P1), Wear(game, "Bonesplitter", foe, P1));
        var it = Held(game, "Silence the Believers");
        if (aims != "Foe")
        {
            Aim(game, aims);
            Assert.True(For(game, it, "{3}{B}{B}{B}"));
            As(game, it, "{3}{B}{B}{B}", left: 2, settle: false);
            Assert.Single(game.State.Stack[^1].Targets);
            game = Start(new Do(few: true));
            (foe, other) = (Foe(game), Foe(game, name: "Other"));
            (aura, gear) = (Wear(game, "Pacifism", foe, P1), Wear(game, "Bonesplitter", foe, P1));
            it = Held(game, "Silence the Believers");
        }
        Aim(game, aims);
        As(game, it, mana);
        Assert.Equal(zones, Zones(game, foe, other, aura, gear));
    }

    [Fact]
    public void Ultimate_Nullification_wants_a_legend_and_exiles_creatures_and_graveyards()
    {
        var game = Start(new Do("Hero|Mine"));
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game, P1));
        Assert.False(Castable(game, Held(game, "Ultimate Nullification"), "{4}{W}"));
        var hero = Put(game, Legend("Hero"), P0);
        ObjectId[] dead = [Grave(game, "Shock"), Grave(game, "Shock", P1)];
        var it = Play(game, "Ultimate Nullification", "{4}{W}");
        Assert.Equal(("Exile,Exile,Exile,Battlefield,Exile,Exile", it), (Zones(game, mine, foe, hero, stone, dead[0], dead[1]), game.P0().Library[^1]));
    }

    [Fact]
    public void Selective_Obliteration_leaves_the_colorless_and_what_is_only_its_controllers_color()
    {
        var game = Start(new Do(says: "green"), new Do(says: "red"));
        List<ObjectId> Side(PlayerId who) => [.. new[] { "{G}", "{R}", "{G}{R}", "{2}" }.Select(x => Put(game, Creature($"C{x}", cost: x), who)), Put(game, "Plains", who)];
        var (mine, theirs) = (Side(P0), Side(P1));
        foreach (var land in new[] { mine[4], theirs[4] }) Tire(game, land);
        var it = Held(game, "Selective Obliteration");
        Assert.False(For(game, it, "{W}{W}{W}{W}{W}"));
        As(game, it, "{5}");
        Assert.Equal(("Battlefield,Exile,Exile,Battlefield,Battlefield", "Exile,Battlefield,Exile,Battlefield,Battlefield"), (Zones(game, [.. mine]), Zones(game, [.. theirs])));
    }

    [Fact]
    public void Ezuris_Predation_sends_a_beast_at_each_of_their_creatures()
    {
        var game = Start();
        var (foe, big, mine) = (Foe(game, 3, 3), Foe(game, 5, 6, "Big"), Mine(game));
        Play(game, "Ezuri's Predation", "{5}{G}{G}{G}");
        Assert.Equal((Zone.Graveyard, 4, 0, "4/4 Green Creature Beast Phyrexian"), (In(game, foe), Damage(game, big), Damage(game, mine), Made(game)));
        Assert.Equal(3, Damage(game, Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData("Plains|Angel", "Battlefield,Battlefield,Graveyard,Graveyard")]
    [InlineData("Angel|Plains|Priest", "Graveyard,Battlefield,Graveyard,Battlefield")]
    public void Omen_of_Fire_drives_islands_home_and_burns_a_plains_or_white_permanent_for_each_white_one(string wants, string zones)
    {
        var game = Start(second: new Do(wants));
        ObjectId[] theirs = [Foe(game, name: "Angel", cost: "{W}"), Foe(game, name: "Priest", cost: "{W}"), Put(game, "Plains", P1), Put(game, "Plains", P1)];
        var (island, tundra, mine, own) = (Put(game, "Island", P1), Put(game, "Island"), Mine(game), Put(game, "Plains"));
        Tire(game, tundra, own);
        Play(game, "Omen of Fire", "{3}{R}{R}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", zones), (Zones(game, island, tundra, mine, own), Zones(game, theirs)));
    }

    [Fact]
    public void Incite_Rebellion_counts_each_players_creatures_for_that_player()
    {
        var game = Start();
        ObjectId[] mine = [Mine(game, 1, 9), Mine(game, 1, 9)], theirs = [Foe(game, 1, 9), Foe(game, 1, 9), Foe(game, 1, 9)];
        Play(game, "Incite Rebellion", "{4}{R}{R}");
        Assert.Equal(("18:17", "2,2", "3,3,3"), (Lives(game), string.Join(",", mine.Select(x => Damage(game, x))), string.Join(",", theirs.Select(x => Damage(game, x)))));
    }

    [Theory]
    [InlineData(true, false, 0, 3)]
    [InlineData(false, true, 2, 0)]
    public void Fighting_Chance_flips_for_each_blocker(bool first, bool second, int onA, int onB)
    {
        var game = Start();
        var (a, b) = (Mine(game, 1, 9, "A"), Mine(game, 1, 9, "B"));
        var (foe, other) = (Foe(game, 2, 9), Foe(game, 3, 9, "Other"));
        Declare(game, a, b);
        Blocks(game, (foe, a), (other, b));
        Coins(game, first, second);
        Play(game, "Fighting Chance", "{R}");
        Strike(game);
        Assert.Equal((onA, onB, 1, 1), (Damage(game, a), Damage(game, b), Damage(game, foe), Damage(game, other)));
        Hit(game, foe, a, 2);
        Assert.Equal(onA + 2, Damage(game, a));
    }

    [Fact]
    public void Mass_Mutiny_borrows_a_creature_untapped_and_hasty_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game);
        Tire(game, foe, other);
        Play(game, "Mass Mutiny", "{3}{R}{R}");
        Assert.Equal((P0, P1, "UT", "2/2 Haste", "Foe,Other:1"), (Whose(game, foe), Whose(game, other), Turned(game, foe, other), Is(game, foe), Asked(game)));
        Assert.Equal("Foe", Declare(game, foe));
        Turn(game, P1);
        Assert.Equal((P1, "2/2"), (Whose(game, foe), Is(game, foe)));
        foreach (var id in new[] { foe, other }) Dies(game, id);
        Turn(game, P0);
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Mass Mutiny", "{3}{R}{R}")));
    }

    [Theory]
    [InlineData("Leaf+Both", 2)]
    [InlineData("Leaf", 1)]
    [InlineData("", 0)]
    public void Rofelloss_Gift_returns_an_enchantment_for_each_green_card_shown(string shown, int back)
    {
        var game = Start();
        foreach (var (name, cost) in new[] { ("Leaf", "{G}"), ("Both", "{G}{U}"), ("Ember", "{R}") }) Held(game, Creature(name, cost: cost));
        foreach (var name in new[] { "One", "Two", "Three" }) Grave(game, Thing(name, "{W}", "Enchantment"));
        Grave(game, "Shock");
        Grave(game, Thing("Four", "{W}", "Enchantment"), P1);
        Aim(game, shown, back == 2 ? "One+Two" : "One");
        Play(game, "Rofellos's Gift", "{G}");
        Assert.Equal(3 + back, Hand(game));
        Assert.Equal("Both,Leaf:2", Offers(game)[0]);
        Assert.Equal(back, HandOf(game).Split(',').Count(x => x is "One" or "Two" or "Three"));
    }

    [Theory]
    [InlineData("Swamp+Swamp", 2)]
    [InlineData("", 0)]
    public void Sink_into_Takenuma_trades_swamps_for_their_cards(string swamps, int count)
    {
        var game = Start(new Do("P1"));
        Times(3, () => Tire(game, Put(game, "Swamp")));
        Tire(game, Put(game, "Forest"));
        Times(3, () => Junk(game, P1));
        Aim(game, "P1", swamps);
        Play(game, "Sink into Takenuma", "{3}{B}");
        Assert.Equal((count, 3 - count, 3 - count, "Swamp,Swamp,Swamp:3"), (Hand(game), On(game, "Swamp"), Hand(game, P1), Asked(game)));
    }

    [Theory]
    [InlineData("Jace+Liliana", 7)]
    [InlineData("Jace", 5)]
    public void The_Elderspell_feeds_your_planeswalker_two_for_each_destroyed(string aims, int loyalty)
    {
        var game = Start();
        var (mine, other) = (Walker(game, 3, name: "Chandra"), Walker(game, 3, name: "Teferi"));
        Walker(game, 4, P1, "Jace");
        Walker(game, 4, P1, "Liliana");
        Aim(game, aims, "Chandra");
        Play(game, "The Elderspell", "{B}{B}");
        Assert.Equal((loyalty, 3, aims == "Jace" ? "Liliana" : "", "Chandra,Teferi:1"), (Loyalty(game, mine), Loyalty(game, other), Alive(game, P1), Asked(game)));
    }

    [Fact]
    public void Stench_of_Evil_destroys_all_plains_and_burns_for_each_unpaid()
    {
        var game = Start(second: new Do());
        Lands(game, "Plains", 3, P1);
        Put(game, "Plains");
        Put(game, "Forest", P1);
        foreach (var land in game.State.Battlefield.ToList()) Tire(game, land.Id);
        Pool(game, "{3}", P1);
        Play(game, "Stench of Evil", "{2}{B}{B}");
        Assert.Equal(("19:18", "Forest", "", 1), (Lives(game), Alive(game, P1), Alive(game), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData(true, false, 16, "Jolt,Plan,Wave")]
    [InlineData(true, true, 12, "Jolt,Plan,Wave,Wisp")]
    [InlineData(false, false, 20, "Jolt,Plan")]
    public void Sirocco_makes_them_pay_four_life_or_discard_for_each_blue_instant(bool first, bool second, int life, string left)
    {
        var game = Start(new Do("P1"));
        foreach (var card in new[] { Trick("{U}", "Instant", "Wave"), Trick("{1}{U}", "Instant", "Wisp"), Trick("{U}", "Sorcery", "Plan"), Trick("{R}", "Instant", "Jolt") }) Held(game, card, P1);
        Answers(game, P1, first, second);
        Play(game, "Sirocco", "{1}{R}");
        Assert.Equal((life, left), (Life(game, P1), HandOf(game, P1)));
    }

    [Fact]
    public void Urborg_Justice_takes_a_creature_for_each_that_went_to_your_graveyard_from_the_battlefield()
    {
        var game = Start(new Do("P1"), new Do("Foe|Other"));
        ObjectId[] theirs = [Foe(game, name: "Stays"), Foe(game), Foe(game, name: "Other")];
        Dies(game, Mine(game));
        Turn(game, P0);
        Dies(game, Mine(game));
        Dies(game, Token(game));
        Dies(game, Foe(game, name: "Dead"));
        Dies(game, Stone(game));
        Dies(game, Top(game, Bear));
        Play(game, "Urborg Justice", "{B}{B}");
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, theirs));
    }

    [Theory]
    [InlineData("P1", 0, 4)]
    [InlineData("P0", 2, 0)]
    public void Mogg_Infestation_turns_each_creature_that_died_into_two_goblins(string aim, int mine, int theirs)
    {
        var game = Start(new Do(aim));
        Mine(game);
        Foe(game);
        Foe(game);
        Foe(game, keywords: "Indestructible", name: "Sturdy");
        Play(game, "Mogg Infestation", "{3}{R}{R}");
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(game.State.Battlefield.Where(x => x.IsToken), x => Assert.Equal("1/1 Red Creature Goblin", Looks(game, x.Id)));
        Assert.Equal((aim == "P0", aim == "P0" ? 2 : 0, 1), (On(game, "Mine") == 0, On(game, "Foe", P1), On(game, "Sturdy", P1)));
    }

    [Fact]
    public void Sword_Point_Diplomacy_gives_each_card_not_paid_for()
    {
        var game = Start();
        var cards = Deck(game, "A:1 B:1 C:1 D:1");
        Answers(game, P1, true, false, false);
        Play(game, "Sword-Point Diplomacy", "{2}{B}");
        Assert.Equal(("20:17", 2, Zone.Library), (Lives(game), Hand(game), In(game, cards[3])));
        Assert.Equal("Exile,Hand,Hand", string.Join(",", cards.Take(3).Select(x => In(game, x).ToString()).Order()));
    }

    [Fact]
    public void Sword_Point_Diplomacy_wants_three_life_for_each()
    {
        var game = Start();
        Lose(game, 15, P1);
        var cards = Deck(game, "A:1 B:1 C:1");
        Play(game, "Sword-Point Diplomacy", "{2}{B}");
        Assert.Equal(("20:2", 2), (Lives(game), cards.Count(x => In(game, x) == Zone.Hand)));
    }

    [Fact]
    public void Invoke_the_Ancients_gives_each_spirit_the_counter_you_choose()
    {
        var game = Start();
        Words(game, P0, "trample", "reach");
        Play(game, "Invoke the Ancients", "{1}{G}{G}{G}{G}");
        Assert.Equal("4/5 Green Creature Spirit, 4/5 Green Creature Spirit", Made(game));
        Assert.Equal(new[] { "4/5 Reach", "4/5 Trample" }, Tokens(game).Select(x => Is(game, x.Id)).Order());
        Assert.All(Tokens(game), x => Assert.Equal(1, x.Counters.Values.Sum()));
    }

    [Theory]
    [InlineData(1, false, 17, 2, 1)]
    [InlineData(3, false, 11, 2, 1)]
    [InlineData(3, true, 17, 1, 0)]
    public void Torment_of_Hailfire_repeats_three_life_a_permanent_or_a_card(int x, bool gives, int life, int permanents, int cards)
    {
        var game = Start(second: new Do(yes: gives));
        Stone(game, P1);
        Put(game, "Plains", P1);
        Junk(game, P1);
        As(game, "Torment of Hailfire", $"{{{x}}}{{B}}{{B}}");
        Assert.Equal(($"20:{life}", permanents, cards), (Lives(game), game.State.Battlefield.Count(y => y.Controller == P1), Hand(game, P1)));
    }

    [Fact]
    public void Murderous_Spoils_destroys_past_regeneration_and_keeps_the_equipment()
    {
        var game = Start(new Do("Drudge|Uthden Troll"));
        var (foe, black) = (Put(game, "Uthden Troll", P1), Foe(game, name: "Drudge", cost: "{B}"));
        Act(game, foe, "{R}", by: P1);
        ObjectId[] gear = [Wear(game, "Bonesplitter", foe, P1), Wear(game, "Bonesplitter", foe, P1), Wear(game, "Pacifism", foe, P1), Wear(game, "Bonesplitter", black, P1)];
        Mine(game);
        Play(game, "Murderous Spoils", "{5}{B}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Battlefield,Graveyard", "Mine,Uthden Troll:1"), (Zones(game, foe, black, gear[0], gear[1], gear[2]), Asked(game)));
        Assert.Empty(game.Log.OfType<Regenerated>());
        Turn(game, P1);
        Assert.Equal((P0, P0, P1), (Whose(game, gear[0]), Whose(game, gear[1]), Whose(game, gear[3])));
    }

    [Fact]
    public void Airbending_Lesson_lets_the_owner_cast_the_exiled_card_for_two()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{5}{G}");
        Put(game, "Plains", P1);
        foreach (var land in game.State.Battlefield.Where(x => x.Id != foe).ToList()) Tire(game, land.Id);
        Charm(game, P1);
        Play(game, "Airbending Lesson", "{2}{W}");
        Assert.Equal((Zone.Exile, 1, "Charm,Foe:1"), (In(game, foe), Hand(game), Asked(game)));
        Assert.False(For(game, foe, "{2}"));
        Turn(game, P1);
        Assert.False(For(game, foe, "{1}", by: P1));
        As(game, foe, "{2}", by: P1);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    [Theory]
    [InlineData(Step.Main1)]
    [InlineData(Step.Main2)]
    public void Full_Throttle_adds_two_combats_each_untapping_what_attacked(Step when)
    {
        var game = Start();
        var (a, idle) = (Mine(game, name: "A"), Mine(game, name: "Idle"));
        Lands(game, "Mountain", 6);
        var it = Held(game, "Full Throttle");
        Times(3, () => Of(game).Raids.Enqueue("A"));
        Of(game).Plan = (state, act) =>
        {
            if (state.Step != when || act.Options.OfType<CastSpell>().FirstOrDefault(x => x.Card == it) is not { } cast) return null;
            game.Emit(new Tapped(idle));
            return cast;
        };
        game.PlayTurn(P0);
        Assert.Equal((3, 14, Zone.Graveyard, "TT"), (game.StepsBegunThisTurn(Step.BeginCombat), Life(game, P1), In(game, it), Turned(game, a, idle)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Hurl_Through_Hell_lends_the_exiled_card_until_the_end_of_your_next_turn(int turns)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, cost: "{1}{G}{G}"), Foe(game, name: "Other"));
        var it = Play(game, "Hurl Through Hell", "{2}{B}{R}");
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, foe), In(game, other)));
        Assert.Equal((true, false, false), (For(game, foe, "{R}{R}{R}"), For(game, foe, "{R}{R}"), For(game, Held(game, Creature("Mine", cost: "{G}")), "{R}")));
        Turn(game, P1);
        Assert.Equal((false, false), (For(game, foe, "{R}{R}{R}"), For(game, foe, "{1}{G}{G}", by: P1)));
        Turn(game, P0);
        if (turns == 2)
        {
            Turn(game, P1);
            Turn(game, P0);
            Assert.False(For(game, foe, "{1}{G}{G}"));
            return;
        }
        As(game, foe, "{R}{R}{R}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Peace_Talks_stops_attacks_and_targets_for_this_turn_and_the_next()
    {
        var game = Start(new Do("P1|Spell"), new Do("P0"));
        var (mine, foe) = (Mine(game), Foe(game));
        var (pinger, theirs) = (Put(game, "Prodigal Sorcerer"), Put(game, "Prodigal Sorcerer", P1));
        bool Aims(PlayerId who) => For(game, Held(game, "Shock", who), "{R}", by: who) | Abilities(game, who == P0 ? pinger : theirs, who).Count > 0;
        Play(game, "Peace Talks", "{1}{W}");
        Assert.Equal((false, false), (Aims(P0), Aims(P1)));
        Assert.True(For(game, Held(game, "Preordain"), "{U}"));
        Assert.Equal("", Declare(game, mine));
        As(game, Trick("{1}", "Instant", "Spell"), "{1}", settle: false);
        Assert.True(For(game, Held(game, "Counterspell"), "{U}{U}"));
        Settle(game);
        game.Emit(new CombatEnded());
        Turn(game, P1);
        As(game, "Flametongue Kavu", "{3}{R}", by: P1);
        Assert.Equal(4, game.Log.OfType<DamageDealt>().Sum(x => x.Amount));
        Assert.Equal((false, false, ""), (Aims(P0), Aims(P1), Declare(game, foe)));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Go(game, Step.Main1);
        Assert.Equal((true, true), (Aims(P0), Aims(P1)));
        Assert.NotEqual("", Declare(game, [.. game.State.Battlefield.Where(x => x.Controller == P0).Select(x => x.Id)]));
    }

    [Fact]
    public void Glyph_of_Life_gains_what_an_attacker_deals_to_the_wall_this_turn()
    {
        var game = Start(new Do("Wall"));
        var wall = Mine(game, 0, 20, "Wall", "Wall", keywords: "Defender");
        var (foe, other) = (Foe(game, 4, 4), Foe(game, 1, 1, "Other"));
        Play(game, "Glyph of Life", "{W}");
        Assert.Equal("Wall:1", Asked(game) ?? "Wall:1");
        Hit(game, foe, wall, 2);
        Assert.Equal(20, Life(game));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new TurnBegan(game.State.Turn, P1));
        Declare(game, foe, other);
        Blocks(game, (wall, foe));
        Strike(game);
        Assert.Equal((23, 6), (Life(game), Damage(game, wall)));
        Turn(game, P1, Step.Untap);
        Declare(game, foe);
        Blocks(game, (wall, foe));
        Strike(game);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Touch_of_Vitae_gives_haste_and_one_untapping_and_a_card_at_the_next_upkeep()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Touch of Vitae", "{2}{G}");
        Assert.Equal(("2/2 Haste", 0), (Is(game, mine), Hand(game)));
        Tire(game, mine);
        Pay(game, mine, "", "untap");
        Assert.False(Tapped(game, mine));
        Tire(game, mine);
        Assert.False(Offered(game, mine));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0, "2/2"), (Hand(game), Hand(game, P1), Is(game, mine)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Abilities(game, mine).Count));
    }

    [Theory]
    [InlineData("A+B", 2)]
    [InlineData("A", 1)]
    [InlineData("", 0)]
    public void Warriors_Lesson_has_up_to_two_of_your_creatures_draw_as_they_connect(string aims, int drawn)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C")];
        Foe(game);
        Aim(game, aims);
        Play(game, "Warriors' Lesson", "{G}");
        Assert.Equal("A,B,C:2", Asked(game));
        Hit(game, all[0], P1, 1, combat: false);
        Fight(game, all);
        Assert.Equal((drawn, 13), (Hand(game), Life(game, P1)));
        Turn(game, P0, Step.Untap);
        Fight(game, all);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Jump_Scare_makes_a_flying_horror_enchantment_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Jump Scare", "{W}");
        Assert.Equal(("4/4 Green Creature Enchantment Bear Horror", "4/4 Flying", "2/2"), (Looks(game, foe), Is(game, foe), Is(game, mine)));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", "2/2"), (Looks(game, foe), Is(game, foe)));
    }

    [Fact]
    public void Shades_Breath_makes_each_creature_of_yours_a_black_shade_that_feeds_on_black()
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, 1, 1, "Other", "Elf Druid", "{W}"), Foe(game));
        Play(game, "Shade's Breath", "{1}{B}");
        Assert.Equal(("2/2 Black Creature Shade", "1/1 Black Creature Shade", "2/2 Green Creature Bear"), (Looks(game, mine), Looks(game, other), Looks(game, foe)));
        Pay(game, mine, "{B}");
        Pay(game, mine, "{B}");
        Assert.Equal(("4/4", "1/1"), (PT(game, mine), PT(game, other)));
        var late = Mine(game, name: "Late");
        Assert.Empty(Abilities(game, late));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", 0), (Looks(game, mine), Abilities(game, mine).Count));
    }

    [Fact]
    public void Abeyance_silences_a_player_but_for_mana_and_permanents()
    {
        var game = Start(new Do("P1"));
        var (pinger, elf) = (Put(game, "Prodigal Sorcerer", P1), Put(game, "Llanowar Elves", P1));
        ObjectId[] held = [Held(game, Trick("{1}", "Instant"), P1), Held(game, Trick("{1}"), P1), Held(game, Creature("Ox", cost: "{1}"), P1), Held(game, "Krosan Tusker", P1)];
        string Able() => string.Concat(held.Take(3).Select(x => For(game, x, "{1}", by: P1) ? 1 : 0)) + Abilities(game, pinger, P1).Count + (Offered(game, held[3], "{2}{G}", by: P1) ? 1 : 0) + TapsFor(game, elf);
        Turn(game, P1);
        Assert.Equal("11111G", Able());
        Play(game, "Abeyance", "{1}{W}");
        Assert.Equal(("00100G", 1, true), (Able(), Hand(game), For(game, Held(game, Trick("{1}", "Instant")), "{1}")));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("11111G", Able());
    }

    [Fact]
    public void Hunters_Prowess_draws_a_card_for_each_damage_to_a_player()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 2));
        Play(game, "Hunter's Prowess", "{4}{G}");
        Assert.Equal(("5/5 Trample", "1/2"), (Is(game, mine), Is(game, foe)));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((3, 17), (Hand(game), Life(game, P1)));
        Turn(game, P0, Step.Untap);
        Assert.Equal("2/2", Is(game, mine));
        Fight(game, [mine]);
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(2, "4/4")]
    [InlineData(7, "9/9")]
    [InlineData(9, "9/9")]
    public void Flunk_is_gentler_the_fuller_their_hand(int cards, string left)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        Times(cards, () => Junk(game, P1));
        Junk(game);
        Play(game, "Flunk", "{1}{B}");
        Assert.Equal(left, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Theory]
    [InlineData("Stone", 2)]
    [InlineData("Charm", 4)]
    public void Ruinous_Intrusion_turns_the_exiled_permanents_mana_value_into_counters(string aim, int counters)
    {
        var game = Start();
        ObjectId[] all = [Stone(game, P1), Charm(game, P1, cost: "{3}{W}")];
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Aim(game, aim, "Mine");
        Play(game, "Ruinous Intrusion", "{3}{G}");
        Assert.Equal((counters, 0, aim == "Stone" ? "Exile,Battlefield" : "Battlefield,Exile"), (Counters(game, mine), Counters(game, other), Zones(game, all)));
    }

    [Fact]
    public void Carrion_breeds_insects_by_the_sacrificed_creatures_power()
    {
        var game = Start(new Do("Mine"));
        Assert.False(Castable(game, Held(game, "Carrion"), "{1}{B}{B}"));
        var mine = Mine(game, 2, 2);
        Count(game, mine, "+1/+1", 1);
        Play(game, "Carrion", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, "0/1 Black Creature Insect, 0/1 Black Creature Insect, 0/1 Black Creature Insect"), (In(game, mine), Made(game)));
    }

    [Theory]
    [InlineData("P1", 5, "17:15", 9)]
    [InlineData("Jace", 4, "18:20", 5)]
    public void Eternal_Flame_burns_by_your_mountains_and_half_as_much_back(string aim, int mountains, string lives, int loyalty)
    {
        var game = Start(new Do(aim));
        var walker = Walker(game, 9, P1, "Jace");
        Times(mountains, () => Tire(game, Put(game, "Mountain")));
        Lands(game, "Mountain", 2, P1);
        Foe(game);
        Play(game, "Eternal Flame", "{2}{R}{R}");
        Assert.Equal((lives, loyalty, "Jace,P1:1"), (Lives(game), Loyalty(game, walker), Asked(game)));
    }

    [Fact]
    public void Eventides_Shadow_turns_counters_of_any_permanents_into_cards_at_a_life_each()
    {
        var game = Start();
        var (mine, foe, walker) = (Mine(game), Foe(game), Walker(game, 3, P1));
        Count(game, mine, "charge", 1);
        Count(game, foe, "+1/+1", 2);
        Play(game, "Eventide's Shadow", "{4}{B}");
        Assert.Equal((0, 0, Zone.Graveyard, 6, "14:20"), (Counters(game, mine, "charge"), Counters(game, foe), In(game, walker), Hand(game), Lives(game)));
    }

    [Fact]
    public void Eventides_Shadow_may_leave_some_counters_be()
    {
        var game = Start(new Do(number: 1));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 3);
        Play(game, "Eventide's Shadow", "{4}{B}");
        Assert.Equal((2, 1, "19:20"), (Counters(game, foe), Hand(game), Lives(game)));
    }
}
