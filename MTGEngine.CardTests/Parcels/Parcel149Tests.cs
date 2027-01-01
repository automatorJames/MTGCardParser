using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 149: cards with a static or triggered ability no other card has.</summary>
public sealed class Parcel149Tests : CardPlay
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

    /// <summary>The engine plays a whole turn of this player's, with these attacks and blocks.</summary>
    static void Plays(Game game, PlayerId player, ObjectId[] attackers = null, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers ?? [], blocks);
        game.PlayTurn(player);
    }

    /// <summary>Ends the turn and begins the next, day and night changing by the spells cast in it.</summary>
    static void Dawn(Game game, PlayerId player)
    {
        var spells = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        Turn(game, player);
        typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
        Settle(game);
    }

    /// <summary>What is on the stack once all that triggered has been put there.</summary>
    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    static string Worn(Game game, ObjectId id) => game.State.Object(id).AttachedTo is { } on ? game.State.Object(on).Card.Name : null;

    /// <summary>A siege on the battlefield that the other player protects.</summary>
    static ObjectId Siege(Game game, PlayerId? owner = null)
    {
        var id = Put(game, Thing("Siege", "{3}", "Battle") with { Subtypes = ["Siege"] }, owner ?? P0);
        game.Emit(new CountersChanged(id, "defense", 9));
        Settle(game);
        return id;
    }

    /// <summary>This player's next turn, in its main phase, with all of theirs untapped.</summary>
    static void Fresh(Game game, PlayerId player) => Turn(game, player, Step.Untap, Step.Main1);

    [Fact]
    public void Warden_of_the_Beyond_grows_once_while_an_opponent_owns_a_card_in_exile()
    {
        var game = Start();
        var it = Play(game, "Warden of the Beyond", "{2}{W}");
        Put(game, Trick(), P0, Zone.Exile);
        Assert.Equal("2/2 Vigilance", Is(game, it));
        ObjectId[] theirs = [Put(game, Trick(), P1, Zone.Exile), Put(game, Trick(), P1, Zone.Exile)];
        Assert.Equal("4/4 Vigilance", Is(game, it));
        foreach (var card in theirs) game.MoveToZone(card, Zone.Graveyard, P1);
        Assert.Equal("2/2 Vigilance", Is(game, it));
    }

    [Theory]
    [InlineData(false, 16, 4)]
    [InlineData(true, 12, 0)]
    public void Veteran_Bodyguard_takes_the_damage_of_unblocked_creatures_while_untapped(bool tapped, int life, int damage)
    {
        var game = Start();
        var it = Play(game, "Veteran Bodyguard", "{3}{W}{W}");
        var wall = Mine(game, 1, 1);
        var (free, trampler, home) = (Foe(game, 3, 3, "Free"), Foe(game, 4, 4, "Trampler", keywords: "Trample"), Foe(game));
        if (tapped) Tire(game, it);
        Turn(game, P1);
        Declare(game, free, trampler);
        Hit(game, free, P0, 1, false);
        Assert.Equal((19, 0), (Life(game), Damage(game, it)));
        Assert.Equal("Mine", Blocks(game, (wall, trampler)));
        Hit(game, free, P0, 1, false);
        Strike(game);
        Assert.Equal((life, damage), (Life(game), Damage(game, it)));
        Hit(game, home, P0, 1, false);
        Assert.Equal((life - 1, damage), (Life(game), Damage(game, it)));
    }

    [Fact]
    public void Ghosts_of_the_Innocent_halve_every_damage_rounded_down()
    {
        var game = Start(new Do("P1"));
        Play(game, "Ghosts of the Innocent", "{5}{W}{W}");
        Cast(game, "Lightning Bolt");
        Assert.Equal("20:19", Lives(game));
        var (mine, foe) = (Mine(game, 5, 5), Foe(game, 1, 4));
        Hit(game, mine, foe, 3);
        Hit(game, foe, P0, 1, false);
        Assert.Equal((1, "20:19"), (Damage(game, foe), Lives(game)));
        Declare(game, mine);
        Strike(game);
        Assert.Equal("20:17", Lives(game));
        Put(game, "Ghosts of the Innocent", P1);
        Hit(game, foe, P0, 14, false);
        Assert.Equal("17:17", Lives(game));
    }

    [Fact]
    public void Futurist_Operative_is_a_small_citizen_that_slips_by_while_tapped()
    {
        var game = Start(new Do("Futurist Operative"));
        var it = Play(game, "Futurist Operative", "{3}{U}");
        var (foe, queen) = (Foe(game), Put(game, "Sorceress Queen"));
        Assert.Equal("3/4 Blue Creature Human Ninja", Looks(game, it));
        Declare(game, it);
        Assert.Equal("1/1 Blue Creature Citizen Human", Looks(game, it));
        Assert.Equal("", Blocks(game, (foe, it)));
        Pay(game, it, "{2}{U}");
        Assert.Equal(("U", "3/4 Blue Creature Human Ninja"), (Turned(game, it), Looks(game, it)));
        Strike(game);
        Assert.Equal("20:17", Lives(game));
        Use(game, queen);
        Tire(game, it);
        Assert.Equal("0/2 Blue Creature Citizen Human", Looks(game, it));
    }

    [Fact]
    public void Animate_Artifact_makes_a_creature_as_big_as_its_mana_value_of_what_is_none()
    {
        var game = Start(new Do("Stone"));
        var stone = Put(game, Thing("Stone", "{3}", "Artifact"), P0);
        var (golem, free) = (Put(game, Golem("Golem", 5, 1), P0), Put(game, Thing("Free", "{0}", "Artifact"), P0));
        Play(game, "Animate Artifact", "{3}{U}");
        Assert.Equal("Free,Golem,Stone:1", Asked(game));
        Assert.Equal("3/3 Colorless Artifact Creature", Looks(game, stone));
        Count(game, stone, "+1/+1", 1);
        Assert.Equal("4/4", PT(game, stone));
        Assert.Equal("Stone", Declare(game, stone));
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        Go(game, Step.Main2);
        Wants(game, "Golem");
        Play(game, "Animate Artifact", "{3}{U}");
        Assert.Equal("5/1", PT(game, golem));
        Wants(game, "Free");
        var last = Play(game, "Animate Artifact", "{3}{U}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, free, last));
    }

    [Theory]
    [InlineData("Shanodin Dryads", "Forest")]
    [InlineData("Livonya Silone", "Karakas")]
    public void Street_Savvy_lets_a_creature_block_whatever_walks_over_your_lands(string walker, string land)
    {
        var game = Start(new Do("Mine"));
        Put(game, land);
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Put(game, walker, P1));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (mine, foe)));
        Strike(game);
        Turn(game, P0);
        if (land == "Forest") Tire(game, game.State.Battlefield.Single(x => x.Card.Name == land).Id);
        Play(game, "Street Savvy", "{G}");
        Assert.Equal("2/4", PT(game, mine));
        Fresh(game, P1);
        Declare(game, foe);
        Assert.Equal("Mine", Blocks(game, (mine, foe), (other, foe)));
    }

    [Fact]
    public void Blossombind_keeps_a_creature_tapped_and_without_new_counters()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var (foe, wither) = (Foe(game, 2, 4), Mine(game, keywords: "Wither"));
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Blossombind", "{1}{U}");
        Assert.True(Tapped(game, foe));
        Cast(game, "Battlegrowth", P1);
        Cast(game, "Vitalize", P1);
        Assert.Equal((1, true), (Counters(game, foe), Tapped(game, foe)));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Hit(game, wither, foe, 2);
        Assert.Equal((0, 0, "3/5"), (Damage(game, foe), Counters(game, foe, "-1/-1"), PT(game, foe)));
        Dies(game, it);
        Cast(game, "Battlegrowth", P1);
        Cast(game, "Vitalize", P1);
        Assert.Equal((2, false), (Counters(game, foe), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Menace", 0)]
    public void Rope_lifts_a_creature_that_only_one_can_block(string keyword, int blockers)
    {
        var game = Start(new Do("Mine"));
        var (mine, one, two) = (Mine(game, keywords: keyword), Foe(game, name: "One"), Foe(game, name: "Two"));
        var it = Play(game, "Rope", "{G}");
        Pay(game, it, "{3}", "equip {");
        Assert.Equal(("3/4", true), (PT(game, mine), Has(game, mine, "Reach")));
        Declare(game, mine);
        Assert.Equal(blockers, Blocks(game, (one, mine), (two, mine)).Split(',', StringSplitOptions.RemoveEmptyEntries).Length);
        Strike(game);
        Pay(game, it, "{2}", "draw");
        Assert.Equal((1, Zone.Graveyard, "2/2"), (Hand(game), In(game, it), PT(game, mine)));
    }

    [Fact]
    public void Leyline_Immersion_wards_a_legend_that_taps_for_five_mana_for_spells()
    {
        var game = Start(new Do("Legend"), new Do("Legend"));
        var legend = Put(game, Legend("Legend"), P0);
        Mine(game);
        Put(game, Legend("Other"), P1);
        var rope = Put(game, "Rope");
        Play(game, "Leyline Immersion", "{3}{G}");
        Assert.Equal("Legend,Other:1", Asked(game));
        var shock = As(game, "Shock", "{R}", by: P1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, shock), Damage(game, legend)));
        Assert.False(Offered(game, rope, "", "draw"));
        var many = Held(game, Trick("{W}{U}{B}{R}{G}"));
        Assert.False(For(game, Held(game, Trick("{W}{U}{B}{R}{G}{G}")), ""));
        As(game, many, "");
        Assert.Equal((Zone.Graveyard, true), (In(game, many), Tapped(game, legend)));
        game.Emit(new Untapped(legend));
        Turn(game, P1);
        As(game, Held(game, "Shock", P1), "{2}{R}", by: P1, left: 2);
        Assert.Equal(Zone.Graveyard, In(game, legend));
    }

    [Fact]
    public void Leyline_Immersion_makes_mana_no_ability_may_be_paid_with()
    {
        var game = Start(new Do("Legend", says: "Green"));
        var legend = Put(game, Legend("Legend"), P0);
        Play(game, "Leyline Immersion", "{3}{G}");
        Act(game, legend, "", "add");
        Assert.Equal((5, 0, true), (game.P0().RestrictedList.Sum(x => x.Amount), game.P0().Pool.Total, game.P0().RestrictedList.All(x => x.Color is not null)));
        var rope = Put(game, "Rope");
        Assert.Empty(Abilities(game, rope));
        Assert.True(Open(game, Held(game, Trick("{5}"))));
    }

    [Fact]
    public void Darkblade_Agent_is_deadly_and_draws_once_you_surveilled_this_turn()
    {
        var game = Start();
        var it = Play(game, "Darkblade Agent", "{1}{U}{B}");
        As(game, "Curate", "{1}{U}", by: P1);
        Hit(game, it, P1, 2);
        Assert.Equal(("2/3", 0), (Is(game, it), Hand(game)));
        As(game, "Curate", "{1}{U}");
        Assert.Equal(("2/3 Deathtouch", 1), (Is(game, it), Hand(game)));
        Hit(game, it, P1, 2, false);
        Assert.Equal(1, Hand(game));
        Declare(game, it);
        Strike(game);
        Assert.Equal(2, Hand(game));
        Turn(game, P1);
        Assert.Equal("2/3", Is(game, it));
    }

    [Fact]
    public void Descendant_of_Kiyomaro_gains_by_having_more_cards_than_each_opponent()
    {
        var game = Start();
        var it = Play(game, "Descendant of Kiyomaro", "{1}{W}{W}");
        var foe = Foe(game, 0, 9);
        Assert.Equal("2/3", PT(game, it));
        Junk(game);
        Assert.Equal("3/5", PT(game, it));
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal("23:20", Lives(game));
        Hit(game, it, P1, 1, false);
        Junk(game, P1);
        Assert.Equal(("2/3", "23:19"), (PT(game, it), Lives(game)));
        Fresh(game, P0);
        Declare(game, it);
        Strike(game);
        Assert.Equal("23:17", Lives(game));
    }

    [Fact]
    public void Keen_Eyed_Curator_grows_by_four_card_types_among_the_cards_it_exiled()
    {
        var game = Start();
        Put(game, Trick("{1}", "Enchantment"), P1, Zone.Exile);
        Grave(game, Golem("One"), P1);
        Grave(game, Golem("Two"));
        Grave(game, "Forest", P1);
        Grave(game, Trick("{1}", "Instant", "Rite"), P1);
        var it = Play(game, "Keen-Eyed Curator", "{G}{G}");
        Aim(game, "One", "Two", "Forest", "Rite");
        for (var i = 0; i < 3; i++) Pay(game, it, "{1}");
        Assert.Equal("3/3", Is(game, it));
        Pay(game, it, "{1}");
        Assert.Equal(("7/7 Trample", "3/3"), (Is(game, it), Is(game, Put(game, "Keen-Eyed Curator"))));
    }

    [Fact]
    public void Undercover_Skrull_is_everything_once_two_creature_cards_lie_in_your_graveyard()
    {
        var game = Start();
        Put(game, "Lord of Atlantis");
        Grave(game, Bear, P1);
        var it = Play(game, "Undercover Skrull", "{1}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Grave(game, Bear);
        Grave(game, Trick());
        Assert.Equal("1/1", Is(game, it));
        Grave(game, Bear);
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Islandwalk")));
    }

    [Fact]
    public void Death_Baron_leads_your_skeletons_and_other_zombies()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Skeleton"), Mine(game, type: "Zombie"), Mine(game, type: "Skeleton Zombie"), Mine(game), Foe(game, type: "Zombie"), Foe(game, type: "Skeleton")];
        var it = Play(game, "Death Baron", "{1}{B}{B}");
        Assert.Equal("3/3 Deathtouch; 3/3 Deathtouch; 3/3 Deathtouch; 2/2; 2/2; 2/2; 2/2", Is(game, [.. all, it]));
        Put(game, "Maskwood Nexus");
        Assert.Equal("3/3 Changeling,Deathtouch; 3/3 Changeling,Deathtouch", Is(game, it, all[3]));
    }

    [Fact]
    public void Crackling_Drake_counts_your_instants_and_sorceries_in_exile_and_the_graveyard()
    {
        var game = Start();
        Grave(game, Trick("{1}", "Instant"));
        Grave(game, Bear);
        Put(game, Trick(), P0, Zone.Exile);
        Put(game, Trick("{1}", "Artifact"), P0, Zone.Exile);
        Grave(game, Trick(), P1);
        Assert.Equal(2, Now(game, Held(game, "Crackling Drake")).Power);
        var it = Play(game, "Crackling Drake", "{U}{U}{R}{R}");
        Assert.Equal(("2/4 Flying", 2), (Is(game, it), Hand(game)));
        Grave(game, Trick());
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Adamaro_is_as_big_as_the_opponents_hand()
    {
        var game = Start();
        Junk(game);
        Junk(game, P1);
        var last = Junk(game, P1);
        var it = Play(game, "Adamaro, First to Desire", "{1}{R}{R}");
        Assert.Equal("2/2", PT(game, it));
        Junk(game, P1);
        Junk(game, P1);
        Assert.Equal("4/4", PT(game, it));
        foreach (var card in game.State.Player(P1).Hand.ToList()) game.MoveToZone(card, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Regal_Behemoth_adds_a_mana_of_any_color_to_each_land_the_monarch_taps()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Regal Behemoth", "{4}{G}{G}");
        Assert.Equal((P0, "5/5 Trample"), (game.State.Monarch, Is(game, it)));
        var (land, elves) = (Put(game, "Forest"), Put(game, "Llanowar Elves"));
        Assert.Equal(("UG", "G"), (Makes(game, land, Color.Green), Makes(game, elves, Color.Green)));
        Turn(game, P0, Step.Untap);
        game.Emit(new BecameMonarch(P1));
        Assert.Equal("G", Makes(game, land, Color.Green));
    }

    [Fact]
    public void Paradox_Haze_gives_the_enchanted_player_a_further_upkeep()
    {
        var game = Start(new Do("P1"));
        Put(game, "Fountain of Renewal");
        Put(game, "Fountain of Renewal", P1);
        Play(game, "Paradox Haze", "{2}{U}");
        Plays(game, P1);
        Assert.Equal(("20:22", 2), (Lives(game), game.StepsBegunThisTurn(Step.Upkeep)));
        Plays(game, P0);
        Assert.Equal(("21:22", 1), (Lives(game), game.StepsBegunThisTurn(Step.Upkeep)));
        Turn(game, P0);
        Play(game, "Paradox Haze", "{2}{U}");
        Plays(game, P1);
        Assert.Equal(("21:25", 3), (Lives(game), game.StepsBegunThisTurn(Step.Upkeep)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Glamer_Spinners_move_all_auras_to_another_permanent_of_the_same_controller(bool alone)
    {
        var game = Start(new Do("One|Two"));
        var one = Foe(game, name: "One");
        if (!alone)
        {
            Foe(game, name: "Two");
            Foe(game, name: "Three");
        }
        Mine(game);
        Put(game, "Plains", P1);
        ObjectId[] auras = [Wear(game, "Pacifism", one), Wear(game, "Holy Strength", one, P1)];
        var it = As(game, "Glamer Spinners", "{4}{W}");
        Assert.Equal("2/4 Flash,Flying", Is(game, it));
        Assert.Equal(alone ? "One,One" : "Two,Two", string.Join(",", auras.Select(x => Worn(game, x))));
        if (!alone) Assert.Equal("Three,Two:1", Asked(game));
    }

    [Fact]
    public void Veilstone_Amulet_hides_your_creatures_for_the_turn_you_cast_a_spell()
    {
        var game = Start(new Do("Mine"), new Do("P1"));
        Foe(game);
        var mine = Mine(game, 1, 9);
        var it = Play(game, "Veilstone Amulet", "{3}");
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,Mine,P0,P1", Offer(game, who: P1));
        As(game, Creature("Late"), "{1}{G}");
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,P0,P1", Offer(game, who: P1));
        Cast(game, "Shock");
        Assert.Equal(("Foe,Late,Mine,P0,P1", 2), (Offer(game), Damage(game, mine)));
        Wants(game, "Veilstone Amulet", P1);
        Cast(game, "Shatter", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1);
        Wants(game, "P1", P1);
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,Late,Mine,P0,P1", Offer(game, who: P1));
    }

    [Fact]
    public void Cephalid_Constable_returns_as_many_permanents_as_it_dealt_damage()
    {
        var game = Start(new Do("Lent|Plains|Charm"));
        Mine(game);
        var (lent, extra, land, charm) = (Mine(game, name: "Lent"), Foe(game, name: "Extra"), Put(game, "Plains", P1), Charm(game, P1));
        Taken(game, lent, P1);
        var it = Play(game, "Cephalid Constable", "{1}{U}{U}");
        Hit(game, it, P1, 1, false);
        Assert.Null(Asked(game));
        Count(game, it, "+1/+1", 2);
        Declare(game, it);
        Strike(game);
        Assert.Equal(("Charm,Extra,Lent,Plains:3", "Lent", "Charm,Plains", "Battlefield"), (Asked(game), HandOf(game), HandOf(game, P1), Zones(game, extra)));
    }

    [Fact]
    public void Ironsoul_Enforcer_attacking_alone_brings_an_artifact_back()
    {
        var game = Start();
        var (stone, _) = (Grave(game, Thing("Relic", "{2}", "Artifact")), Grave(game, Bear));
        Grave(game, Thing("Theirs", "{2}", "Artifact"), P1);
        var it = Play(game, "Ironsoul Enforcer", "{4}{W}");
        var mine = Mine(game);
        Declare(game, it, mine);
        Strike(game);
        Fresh(game, P0);
        Declare(game, mine);
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, stone));
        Fresh(game, P0);
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, "Relic:1"), (In(game, stone), Asked(game) ?? "Relic:1"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Getaway_Car_takes_one_that_crewed_it_this_turn_home(bool attacks)
    {
        var game = Start(new Do("Idle"));
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        var it = Play(game, "Getaway Car", "{3}");
        Pay(game, it, "", "crew");
        Assert.Equal(("UT", "4/3 True"), (Turned(game, mine, idle), $"{PT(game, it)} {Has(game, it, "Haste")}"));
        Turn(game, P1);
        if (attacks) Turn(game, P0);
        game.Emit(new Untapped(idle));
        Wants(game, "Mine");
        Pay(game, it, "", "crew");
        if (attacks)
            Declare(game, it);
        else
        {
            var foe = Foe(game);
            Declare(game, foe);
            Blocks(game, (it, foe));
        }
        Assert.Equal(("Hand,Battlefield", "Mine:1"), (Zones(game, mine, idle), Asked(game)));
    }

    [Theory]
    [InlineData("Stone Rain", "P1", true)]
    [InlineData("Smallpox", "P1", true)]
    [InlineData("Stone Rain", "P0", false)]
    [InlineData("Smallpox", "P0", false)]
    public void Sacred_Ground_returns_a_land_an_opponents_spell_put_into_the_graveyard(string spell, string by, bool back)
    {
        var game = Start(new Do("Mountain"), new Do("Mountain"));
        Play(game, "Sacred Ground", "{1}{W}");
        var land = Put(game, "Mountain");
        var theirs = Put(game, "Island", P1);
        if (by == "P1") Turn(game, P1);
        Cast(game, spell, by == "P0" ? P0 : P1);
        Assert.Equal((back ? 1 : 0, back ? 0 : 1), (On(game, "Mountain"), game.P0().Graveyard.Count(x => x == land)));
        if (spell == "Smallpox") Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Fact]
    public void Luminous_Broodmoth_gives_wings_to_what_died_without()
    {
        var game = Start();
        var (mine, bird, lent, foe) = (Mine(game), Mine(game, name: "Bird", keywords: "Flying"), Foe(game, name: "Lent"), Foe(game));
        Taken(game, lent, P0);
        Token(game);
        var it = Play(game, "Luminous Broodmoth", "{2}{W}{W}");
        Assert.Equal("3/4 Flying", Is(game, it));
        Cast(game, "Day of Judgment");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Graveyard,Graveyard", Zones(game, mine, bird, lent, foe, it));
        Assert.Equal(("2/2 Flying; 2/2 Flying", 1, P0, P1, 0), (Is(game, mine, lent), Counters(game, mine, "flying"), Whose(game, mine), Whose(game, lent), Tokens(game).Count));
        Put(game, "Luminous Broodmoth");
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Sanctuary_Blade_protects_from_the_color_chosen_as_it_was_last_attached()
    {
        var game = Start(new Do("Mine"), new Do("P1|Foe"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Foe(game);
        var it = Play(game, "Sanctuary Blade", "{2}");
        Words(game, P0, "Red");
        Pay(game, it, "{3}");
        Cast(game, "Shock", P1);
        Assert.Equal(("4/2", "Foe,Other,P0,P1"), (PT(game, mine), Offer(game, who: P1)));
        Pay(game, it, "{3}");
        Assert.Single(Of(game).Asked.OfType<ChooseOne>());
        Wants(game, "Other");
        Words(game, P0, "Blue");
        Pay(game, it, "{3}");
        Cast(game, "Shock", P1);
        Assert.Equal(("2/2", "4/2", "Foe,Mine,Other,P0,P1"), (PT(game, mine), PT(game, other), Offer(game, who: P1)));
        Cast(game, "Unsummon", P1);
        Assert.Equal("Foe,Mine", Offer(game, who: P1));
    }

    [Fact]
    public void Whirlwind_keeps_a_creature_from_blocking_when_something_new_attacks()
    {
        var game = Start(new Do("Foe"));
        var (old, foe) = (Mine(game, 1, 9, "Old"), Foe(game, 1, 9));
        Foe(game, 1, 9, "Second");
        Declare(game, old);
        Assert.Equal((null, "Foe"), (Asked(game), Blocks(game, (foe, old))));
        Strike(game);
        Go(game, Step.Main2);
        var it = As(game, "Whirlwind, Killer Cyclone", "{2}{R}");
        As(game, Body("Kid", cost: "{1}{R}", keywords: "Haste"), "{1}{R}");
        Assert.EndsWith(" Haste", Is(game, it));
        Assert.Equal("Whirlwind, Killer Cyclone", Declare(game, it).Split(",Kid")[0]);
        Assert.Equal(("Foe,Second:1", "", 1), (Asked(game), Blocks(game, (foe, it)), Offers(game).Count));
        Strike(game);
        Fresh(game, P0);
        Declare(game, it, old);
        Assert.Equal(("Foe", 1), (Blocks(game, (foe, it)), Offers(game).Count));
    }

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(3, 2, 0)]
    [InlineData(3, 3, 1)]
    [InlineData(2, 5, 1)]
    public void Abzan_Beastmaster_draws_a_card_for_the_greatest_toughness(int theirs, int mine, int cards)
    {
        var game = Start();
        Play(game, "Abzan Beastmaster", "{2}{G}");
        Foe(game, 9, theirs);
        Mine(game, 1, mine);
        Mine(game, 1, mine, "Twin");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("flashback", 1)]
    [InlineData("ability", 1)]
    [InlineData("hand", 0)]
    [InlineData("theirs", 0)]
    public void Laboratory_Drudge_draws_for_work_done_from_a_graveyard_this_turn(string what, int cards)
    {
        var game = Start(new Do("P1"));
        Play(game, "Laboratory Drudge", "{3}{U}");
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, what == "theirs" ? P1 : P0);
        var bones = Grave(game, "Reassembling Skeleton");
        if (what == "flashback") As(game, Grave(game, "Firebolt"), "{4}{R}");
        if (what == "ability") Pay(game, bones, "{1}{B}");
        if (what == "hand") As(game, "Firebolt", "{R}");
        if (what == "theirs") As(game, Grave(game, "Firebolt", P1), "{4}{R}", by: P1);
        Go(game, Step.End);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Furnace_Punisher_burns_whoever_has_fewer_than_two_basic_lands()
    {
        var game = Start();
        var it = Play(game, "Furnace Punisher", "{2}{R}");
        Assert.Equal("3/3 Menace", Is(game, it));
        Put(game, "Plains", P1);
        Put(game, "Karakas", P1);
        Put(game, "Forest");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("18:18", Lives(game));
        Put(game, "Forest");
        Put(game, "Plains", P1);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("18:18", Lives(game));
    }

    [Fact]
    public void Reaver_Drone_costs_life_without_another_colorless_creature()
    {
        var game = Start();
        var it = Play(game, "Reaver Drone", "{B}");
        Assert.Equal("2/1 Colorless Creature Drone Eldrazi", Looks(game, it));
        Stone(game);
        Mine(game);
        Put(game, Golem(), P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("19:20", Lives(game));
        Put(game, Golem(), P0);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("19:20", Lives(game));
    }

    [Theory]
    [InlineData("P0", "P1", "20:19")]
    [InlineData("P0", "P0", "17:20")]
    [InlineData("P0", "", "18:20")]
    [InlineData("P1", "P0", "19:20")]
    [InlineData("P1", "P1", "20:17")]
    public void Antagonism_burns_a_player_whose_opponent_was_dealt_no_damage(string turn, string hurt, string lives)
    {
        var game = Start();
        Play(game, "Antagonism", "{3}{R}");
        var mine = Mine(game);
        Turn(game, turn == "P0" ? P0 : P1);
        if (hurt != "") Hit(game, mine, hurt == "P0" ? P0 : P1, 1, false);
        Go(game, Step.End);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(2, 18)]
    [InlineData(3, 20)]
    [InlineData(4, 20)]
    [InlineData(5, 18)]
    public void Skullcage_hurts_an_opponent_without_three_or_four_cards(int cards, int life)
    {
        var game = Start();
        Play(game, "Skullcage", "{4}");
        Times(cards, () => Junk(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Rampaging_Geoderm_helps_an_attacker_and_for_good_against_a_battle()
    {
        var game = Start(new Do("Other"));
        var it = As(game, "Rampaging Geoderm", "{2}{R}{G}");
        Assert.Equal("3/3 Haste,Trample", Is(game, it));
        var (other, home) = (Mine(game, name: "Other"), Mine(game));
        Declare(game, other, it);
        Assert.Equal(("3/3", 0, "Other,Rampaging Geoderm:1"), (PT(game, other), Counters(game, other), Asked(game)));
        Strike(game);
        Fresh(game, P0);
        Assert.Equal("2/2", PT(game, other));
        var siege = Siege(game);
        Of(game).At = siege;
        Declare(game, other);
        Assert.Equal((TargetRef.Of(siege), 1, "3/3"), (game.State.Object(other).AttackTarget, Counters(game, other), PT(game, other)));
        Strike(game);
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, other));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("hand", false)]
    [InlineData("land", false)]
    public void Barren_Glory_wins_for_who_has_nothing_else(string has, bool wins)
    {
        var game = Start();
        Play(game, "Barren Glory", "{4}{W}{W}");
        Put(game, "Plains", P1);
        if (has == "hand") Junk(game);
        if (has == "land") Put(game, "Forest");
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((wins, wins ? P0 : null), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Demonic_Rising_makes_a_demon_beside_a_single_creature(int creatures, int demons)
    {
        var game = Start();
        Play(game, "Demonic Rising", "{3}{B}{B}");
        Foe(game);
        Times(creatures, () => Mine(game));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(demons == 1 ? "5/5 Black Creature Demon" : "", Made(game));
        Assert.Equal(demons, Tokens(game).Count(x => Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(-13, 20)]
    [InlineData(5, 25)]
    public void Resolute_Archangel_restores_the_starting_life_total(int change, int life)
    {
        var game = Start();
        var mate = Put(game, "Ajani's Pridemate");
        Gain(game, change);
        Lose(game, 5, P1);
        var before = Counters(game, mate);
        var it = Play(game, "Resolute Archangel", "{5}{W}{W}");
        Assert.Equal(("4/4 Flying", life, 15), (Is(game, it), Life(game), Life(game, P1)));
        Assert.Equal(life == 20 ? 1 : 0, Counters(game, mate) - before);
    }

    [Theory]
    [InlineData("nothing", 0)]
    [InlineData("counter", 1)]
    [InlineData("theirs", 0)]
    [InlineData("base", 0)]
    [InlineData("shrunk", 1)]
    public void Baird_recruits_beside_a_creature_stronger_than_its_base(string how, int soldiers)
    {
        var game = Start();
        Play(game, "Baird, Argivian Recruiter", "{R}{W}");
        var (mine, foe) = (Mine(game, how == "base" ? 0 : 5, 5), Foe(game));
        if (how is "base" or "shrunk") Put(game, "Godhead of Awe");
        if (how is "counter" or "shrunk") Count(game, mine, "+1/+1", 1);
        if (how == "theirs") Count(game, foe, "+1/+1", 1);
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(soldiers == 0 ? "" : "1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Artificers_Hex_destroys_who_bears_the_enchanted_equipment_in_your_upkeep()
    {
        var game = Start(new Do("Bonesplitter"));
        var (foe, gear) = (Foe(game), Put(game, "Bonesplitter", P1));
        Put(game, "Ornithopter");
        var it = Play(game, "Artificer's Hex", "{B}");
        Assert.Equal("Bonesplitter", Worn(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        game.Emit(new Attached(gear, foe));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, foe, gear, it));
    }

    [Fact]
    public void Feast_on_the_Fallen_grows_a_creature_each_upkeep_after_an_opponent_lost_life()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        Play(game, "Feast on the Fallen", "{2}{B}");
        Lose(game, 3, P1);
        Gain(game, 8, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Counters(game, mine));
        Lose(game, 3);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, mine));
        Hit(game, mine, P1, 1, false);
        Mine(game, name: "Other");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((2, "Mine,Other:1"), (Counters(game, mine), Asked(game)));
    }

    [Theory]
    [InlineData("Mine+Other", 3, 2, 2, 1)]
    [InlineData("Mine+Other", 2, 1, 1, 1)]
    [InlineData("Mine", 3, 1, 3, 0)]
    [InlineData("Mine", 2, 1, 2, 0)]
    [InlineData("", 3, 1, 0, 0)]
    public void Lathiel_hands_out_up_to_as_many_counters_as_life_was_gained(string who, int number, int toMine, int mines, int others)
    {
        var game = Start();
        var it = Play(game, "Lathiel, the Bounteous Dawn", "{2}{G}{W}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Null(Asked(game));
        Turn(game, P0);
        Gain(game, 1);
        Gain(game, 2);
        Lose(game, 9);
        Aim(game, who);
        Of(game).Numbers.Enqueue(number);
        if (who.Contains('+')) Of(game).Numbers.Enqueue(toMine);
        game.Emit(new StepBegan(Step.End, P0));
        Assert.Equal(1, Waiting(game));
        game.ChangeLife(P0, 5, "test");
        Settle(game);
        Assert.Equal((mines, others, 0, 0, "Foe,Mine,Other:3"), (Counters(game, mine), Counters(game, other), Counters(game, it), Counters(game, foe), Asked(game)));
    }

    [Fact]
    public void Lathiel_has_no_more_targets_than_life_was_gained()
    {
        var game = Start();
        Play(game, "Lathiel, the Bounteous Dawn", "{2}{G}{W}");
        Mine(game);
        Foe(game);
        Turn(game, P1);
        Gain(game, 1);
        Go(game, Step.End);
        Assert.Equal("Foe,Mine:1", Asked(game));
    }

    [Theory]
    [InlineData("nothing", 0)]
    [InlineData("mine", 1)]
    [InlineData("dead", 1)]
    [InlineData("theirs", 0)]
    [InlineData("other kind", 0)]
    public void Fairgrounds_Trumpeter_grows_when_a_counter_was_put_on_your_permanent(string what, int counters)
    {
        var game = Start(new Do(what == "theirs" ? "Foe" : "Mine"));
        var (mine, _) = (Mine(game), Foe(game));
        var it = Play(game, "Fairgrounds Trumpeter", "{2}{G}");
        Turn(game, P1);
        if (what is "mine" or "dead" or "theirs") Cast(game, "Battlegrowth");
        if (what == "dead") Dies(game, mine);
        if (what == "other kind") Count(game, mine, "charge", 1);
        Go(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    public void Thirsting_Axe_costs_you_a_bearer_that_fought_no_creature(bool worn, bool fought, bool gone)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 2, 5), Foe(game, 0, 9));
        var it = Play(game, "Thirsting Axe", "{3}");
        if (worn) Pay(game, it, "{2}");
        Assert.Equal(worn ? "6/5" : "2/5", PT(game, mine));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P0);
        Declare(game, mine);
        if (fought) Blocks(game, (foe, mine));
        Strike(game);
        Go(game, Step.End);
        Assert.Equal((gone && worn ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, mine), In(game, it)));
    }

    [Fact]
    public void Samut_draws_for_each_fresh_creature_that_connects()
    {
        var game = Start();
        var old = Mine(game);
        Fresh(game, P0);
        var it = As(game, "Samut, Vizier of Naktamun", "{1}{R}{G}");
        Assert.Equal("2/3 FirstStrike,Haste,Vigilance", Is(game, it));
        var kid = As(game, Body("Kid", cost: "{1}{R}", keywords: "Haste"), "{1}{R}");
        Declare(game, it, kid, old);
        Strike(game);
        Assert.Equal(("20:14", 2), (Lives(game), Hand(game)));
        Hit(game, kid, P1, 1, false);
        Fresh(game, P0);
        Declare(game, it, kid, old);
        Strike(game);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("nothing", 0)]
    [InlineData("creature", 1)]
    [InlineData("token", 1)]
    [InlineData("artifact", 1)]
    [InlineData("enchantment", 0)]
    [InlineData("discarded", 0)]
    public void Ichor_Shade_feeds_on_artifacts_and_creatures_that_died(string what, int counters)
    {
        var game = Start();
        var it = Play(game, "Ichor Shade", "{2}{B}");
        var dies = what switch { "creature" => Foe(game), "token" => Token(game), "artifact" => Stone(game, P1), "enchantment" => Charm(game), "discarded" => Held(game, Bear), _ => (ObjectId?)null };
        if (dies is { } id) Dies(game, id);
        Go(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
        Turn(game, P1);
        Dies(game, Foe(game));
        Go(game, Step.End);
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("P0", 1)]
    [InlineData("P1", 0)]
    public void Mysterios_Mirage_makes_an_illusion_after_you_discarded(string who, int made)
    {
        var game = Start(new Do(who));
        Play(game, "Mysterio's Mirage", "{2}{U}");
        Times(2, () => Junk(game));
        Times(2, () => Junk(game, P1));
        Cast(game, "Mind Rot");
        Go(game, Step.End);
        Assert.Equal(made == 0 ? "" : "3/3 Blue Creature Illusion Villain", Made(game));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Theory]
    [InlineData(3, 1, true)]
    [InlineData(3, 0, false)]
    public void Boarded_Window_weakens_attackers_until_four_damage_came_through(int first, int second, bool gone)
    {
        var game = Start();
        var it = Play(game, "Boarded Window", "{3}");
        var walker = Walker(game);
        var (foe, other, mine) = (Foe(game, first + 1, 4), Foe(game, name: "Home"), Mine(game));
        Declare(game, mine);
        Assert.Equal("2/2", PT(game, mine));
        Strike(game);
        Turn(game, P1);
        Of(game, P1).At = walker;
        Declare(game, foe);
        Assert.Equal($"{first + 1}/4", PT(game, foe));
        Strike(game);
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Of(game, P1).At = null;
        Fresh(game, P1);
        Declare(game, foe);
        Assert.Equal(($"{first}/4", "2/2"), (PT(game, foe), PT(game, other)));
        Strike(game);
        Hit(game, other, P0, second, false);
        Gain(game, 9);
        Go(game, Step.End);
        Assert.Equal(gone ? Zone.Exile : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Iron_Apprentice_passes_all_its_counters_on()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Iron Apprentice", "{1}");
        Assert.Equal("1/1", PT(game, it));
        Count(game, it, "charge", 2);
        Dies(game, it);
        Assert.Equal((1, 2, "3/3"), (Counters(game, mine), Counters(game, mine, "charge"), PT(game, mine)));
        var bare = Play(game, "Iron Apprentice", "{1}");
        Mine(game, name: "Other");
        var asked = Offers(game).Count;
        Count(game, bare, "+1/+1", -1);
        Assert.Equal((Zone.Graveyard, asked), (In(game, bare), Offers(game).Count));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Codespell_Cleric_brings_a_counter_as_the_second_spell(int before, int counters)
    {
        var game = Start(new Do("Foe"));
        var (foe, _) = (Foe(game), Mine(game));
        Spell(game, "{1}", by: P1);
        Times(before, () => Spell(game, "{1}"));
        var it = Play(game, "Codespell Cleric", "{W}");
        Assert.Equal(("1/1 Vigilance", counters), (Is(game, it), Counters(game, foe)));
        if (counters == 1) Assert.Equal("Codespell Cleric,Foe,Mine:1", Asked(game));
    }

    [Theory]
    [InlineData("new", 20)]
    [InlineData("idle", 18)]
    [InlineData("attacked", 20)]
    [InlineData("taken", 20)]
    [InlineData("their turn", 20)]
    public void Erg_Raiders_punish_a_turn_without_an_attack(string how, int life)
    {
        var game = Start();
        var it = Play(game, "Erg Raiders", "{1}{B}");
        if (how != "new") Turn(game, how == "their turn" ? P1 : P0);
        if (how == "attacked")
        {
            Declare(game, it);
            Strike(game);
        }
        if (how == "taken")
        {
            Taken(game, it, P1);
            Taken(game, it, P0);
        }
        Go(game, Step.End);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Sphinx_of_False_Conclusions_leaves_a_copy_that_leaves_none()
    {
        var game = Start();
        var it = Play(game, "Sphinx of False Conclusions", "{2}{U}{U}");
        Assert.Equal("4/2 Flash,Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal((0, 1), (Hand(game), game.P0().Graveyard.Count));
        Strike(game);
        Dies(game, it);
        Assert.Equal(("4/2 Blue Creature Illusion Sphinx", Zone.Graveyard), (Made(game), In(game, it)));
        var copy = Tokens(game).Single();
        Assert.Equal((it, "4/2 Flash,Flying"), (it, Is(game, copy.Id)));
        Dies(game, copy.Id);
        Assert.Equal(0, On(game, "Sphinx of False Conclusions"));
    }

    [Fact]
    public void Genesis_Chamber_gives_a_myr_with_each_real_creature_while_untapped()
    {
        var game = Start();
        var it = Play(game, "Genesis Chamber", "{2}");
        As(game, Bear, "{1}{G}");
        Come(game, Bear, P1);
        Assert.Equal(("1/1 Colorless Artifact Creature Myr", "1/1 Colorless Artifact Creature Myr"), (Made(game), Made(game, P1)));
        Come(game, Body("Tok") with { IsToken = true });
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal(2, Tokens(game).Count);
        Tire(game, it);
        As(game, Bear, "{1}{G}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Blinkmoth_Urn_gives_each_player_colorless_mana_for_their_artifacts()
    {
        var game = Start();
        var it = Play(game, "Blinkmoth Urn", "{5}");
        Stone(game);
        Times(3, () => Stone(game, P1));
        int Made(PlayerId who, Step step)
        {
            var before = game.Log.Count;
            Turn(game, who, step);
            return game.Log.Skip(before).OfType<ManaAdded>().Where(x => x.Player == who && x.Color is null).Sum(x => x.Amount);
        }
        Assert.Equal((2, 3, 0), (Made(P0, Step.Main1), Made(P1, Step.Main1), Made(P0, Step.Main2)));
        Tire(game, it);
        Assert.Equal(0, Made(P0, Step.Main1));
    }

    [Theory]
    [InlineData(3, 1, true)]
    [InlineData(1, 4, true)]
    [InlineData(2, 3, false)]
    public void Hulkling_grows_beside_anything_bigger(int power, int toughness, bool grows)
    {
        var game = Start();
        var it = Play(game, "Hulkling, Burgeoning Bruiser", "{2}{G}");
        Assert.Equal("2/3 Vigilance", Is(game, it));
        Come(game, Creature("Theirs", 9, 9), P1);
        Assert.Equal(0, Counters(game, it));
        As(game, Creature("New", power, toughness), "{1}{G}");
        Assert.Equal(grows ? 1 : 0, Counters(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Myr_Servitor_calls_all_servitors_back_in_your_upkeep(bool gone)
    {
        var game = Start();
        var it = Play(game, "Myr Servitor", "{1}");
        var (mine, theirs, other) = (Grave(game, "Myr Servitor"), Grave(game, "Myr Servitor", P1), Grave(game, Bear));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, theirs));
        Turn(game, P0);
        if (gone)
        {
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Assert.Equal(1, Waiting(game));
            game.MoveToZone(it, Zone.Graveyard, P0);
            Settle(game);
        }
        else
            Go(game, Step.Upkeep);
        Assert.Equal(gone ? "Graveyard,Graveyard,Graveyard" : "Battlefield,Battlefield,Graveyard", Zones(game, mine, theirs, other));
        if (!gone) Assert.Equal((P0, P1), (Whose(game, mine), Whose(game, theirs)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Herald_of_the_Forgotten_cast_brings_permanents_with_cycling_back(bool cast)
    {
        var game = Start(new Do("Street Wraith|Drifting Meadow"));
        ObjectId[] cards = [Grave(game, "Street Wraith"), Grave(game, "Drifting Meadow"), Grave(game, "Miscalculation"), Grave(game, Bear), Grave(game, "Street Wraith", P1)];
        var it = cast ? Play(game, "Herald of the Forgotten", "{6}{W}{W}") : Come(game, Named("Herald of the Forgotten"));
        Assert.Equal("6/6 Flying", Is(game, it));
        Assert.Equal(cast ? "Battlefield,Battlefield,Graveyard,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, cards));
        if (cast) Assert.Equal("Drifting Meadow,Street Wraith:2", Asked(game));
    }

    [Fact]
    public void Hive_Mind_has_every_other_player_copy_an_instant_or_sorcery()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Hive Mind", "{5}{U}");
        Cast(game, "Shock");
        Assert.Equal("18:18", Lives(game));
        Wants(game, "P1", P1);
        Cast(game, "Shock", P1);
        Assert.Equal("18:14", Lives(game));
        As(game, "Divination", "{2}{U}");
        Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
        Cast(game, Creature("Cub"));
        Assert.Equal((1, 0), (On(game, "Cub"), On(game, "Cub", P1)));
    }

    [Fact]
    public void Iridescent_Hornbeetle_hatches_an_insect_for_each_counter_you_put()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        Cast(game, "Battlegrowth");
        Play(game, "Iridescent Hornbeetle", "{4}{G}");
        Play(game, "Iron Apprentice", "{1}");
        Cast(game, "Battlegrowth", P1);
        Cast(game, "Battlegrowth");
        Dies(game, mine);
        Wants(game, "Foe");
        Cast(game, "Battlegrowth");
        Go(game, Step.End);
        Assert.Equal("1/1 Green Creature Insect, 1/1 Green Creature Insect, 1/1 Green Creature Insect", Made(game));
        Turn(game, P1);
        Go(game, Step.End);
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Caller_of_the_Claw_calls_a_bear_for_each_real_creature_you_lost()
    {
        var game = Start();
        Dies(game, Mine(game));
        Turn(game, P0);
        Dies(game, Mine(game));
        var late = Mine(game, name: "Late");
        Taken(game, late, P1);
        var theirs = Foe(game, name: "Theirs");
        Taken(game, theirs, P0);
        Token(game);
        Stone(game);
        Dies(game, Charm(game));
        Dies(game, Held(game, Bear));
        Cast(game, "Day of Judgment");
        var it = Play(game, "Caller of the Claw", "{2}{G}");
        Assert.Equal(("2/2 Flash", "2/2 Green Creature Bear, 2/2 Green Creature Bear"), (Is(game, it), Made(game)));
    }

    [Fact]
    public void Hunted_Horror_gives_the_opponent_two_centaurs()
    {
        var game = Start();
        var it = Play(game, "Hunted Horror", "{B}{B}");
        Assert.Equal(("7/7 Trample", "", "3/3 Green Creature Centaur, 3/3 Green Creature Centaur"), (Is(game, it), Made(game), Made(game, P1)));
        var centaur = Tokens(game, P1)[0].Id;
        Hit(game, it, centaur, 2);
        Hit(game, Mine(game), centaur, 1);
        Assert.Equal(1, Damage(game, centaur));
    }

    [Fact]
    public void Haazda_Marshal_attacking_with_two_others_gains_a_soldier()
    {
        var game = Start();
        var it = Play(game, "Haazda Marshal", "{W}");
        var (one, two, three) = (Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Three"));
        Declare(game, it, one);
        Strike(game);
        Fresh(game, P0);
        Declare(game, one, two, three);
        Strike(game);
        Assert.Empty(Tokens(game));
        Fresh(game, P0);
        Declare(game, it, one, two, three);
        Assert.Equal(("1/1 White Creature Soldier", "1/1 Lifelink"), (Made(game), Is(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Mechan_Assembler_builds_a_robot_for_the_first_other_artifact_each_turn()
    {
        var game = Start();
        Play(game, "Mechan Assembler", "{4}{U}");
        Come(game, Thing("Stone", "{2}", "Artifact"), P1);
        Assert.Empty(Tokens(game));
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal("2/2 Colorless Artifact Creature Robot", Made(game));
        Turn(game, P1);
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Silverfur_Partisan_gains_a_wolf_whenever_a_spell_aims_at_one()
    {
        var game = Start(new Do("Silverfur Partisan"), new Do("Were"));
        var it = Play(game, "Silverfur Partisan", "{2}{G}");
        Mine(game, 1, 9, "Were", "Werewolf");
        var (bear, tim) = (Mine(game), Put(game, "Prodigal Sorcerer"));
        Cast(game, "Giant Growth");
        Assert.Equal(("5/5 Trample", "2/2 Green Creature Wolf"), (Is(game, it), Made(game)));
        Cast(game, "Shock", P1);
        Assert.Equal(2, Tokens(game).Count);
        Wants(game, "Mine");
        Cast(game, "Giant Growth");
        Wants(game, "Were");
        Use(game, tim);
        Assert.Equal(("5/5", 2), (PT(game, bear), Tokens(game).Count));
    }

    [Fact]
    public void Lozhan_hits_for_the_mana_value_of_an_adventure_or_dragon_spell()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Lozhan, Dragons' Legacy", "{3}{U}{R}");
        Assert.Equal("4/2 Flying", Is(game, it));
        As(game, Body("Wyrm", type: "Dragon", cost: "{4}{R}"), "{4}{R}");
        Assert.Equal("20:15", Lives(game));
        Half(game, "Bonecrusher Giant // Stomp", "{2}{R}", -1);
        As(game, Bear, "{1}{G}");
        Assert.Equal("20:15", Lives(game));
        Half(game, "Bonecrusher Giant // Stomp", "{1}{R}", Game.BackFaceCast);
        Assert.Equal("20:11", Lives(game));
        Assert.Equal(2, game.Log.OfType<DamageDealt>().Last(x => x.Source == it).Amount);
    }

    [Fact]
    public void Electryte_shocks_every_blocking_creature_as_it_connects()
    {
        var game = Start();
        var it = Play(game, "Electryte", "{3}{R}{R}");
        var mine = Mine(game, 0, 9);
        var (one, two, home) = (Foe(game, 0, 9, "One"), Foe(game, 0, 9, "Two"), Foe(game, 0, 9, "Home"));
        Count(game, it, "+1/+1", 1);
        Hit(game, it, P1, 1, false);
        Declare(game, it, mine);
        Blocks(game, (one, mine), (two, mine));
        Strike(game);
        Assert.Equal((15, 4, 4, 0, 0), (Life(game, P1), Damage(game, one), Damage(game, two), Damage(game, home), Damage(game, mine)));
    }

    [Fact]
    public void Hawkeye_Trick_Shot_has_each_hero_enter_shooting()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Hawkeye, Trick Shot", "{3}{R}");
        Assert.Equal(("3/4 FirstStrike,Reach", "20:19"), (Is(game, it), Lives(game)));
        Come(game, Body("Theirs", type: "Hero"), P1);
        Come(game, Bear);
        Assert.Equal("20:19", Lives(game));
        As(game, Body("Saint", type: "Hero", keywords: "Lifelink"), "{1}{G}");
        Assert.Equal("22:17", Lives(game));
    }

    [Fact]
    public void Curse_of_Thirst_hurts_by_the_number_of_curses()
    {
        var game = Start(new Do("P1"));
        Play(game, "Curse of Thirst", "{4}{B}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P0);
        Play(game, "Curse of Thirst", "{4}{B}");
        Wants(game, "P0");
        Play(game, "Curse of Thirst", "{4}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:15", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("19:15", Lives(game));
    }

    [Fact]
    public void Hellrider_burns_what_each_creature_attacks()
    {
        var game = Start();
        var it = As(game, "Hellrider", "{2}{R}{R}");
        Assert.True(Has(game, it, "Haste"));
        var (mine, walker, foe) = (Mine(game), Walker(game, owner: P1), Foe(game));
        Declare(game, it, mine);
        Assert.Equal(("20:18", 5), (Lives(game), Loyalty(game, walker)));
        Assert.All(game.Log.OfType<DamageDealt>(), x => Assert.Equal(it, x.Source));
        Strike(game);
        Assert.Equal("20:13", Lives(game));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("20:13", Lives(game));
        Strike(game);
        Fresh(game, P0);
        Of(game).At = walker;
        Declare(game, mine);
        Assert.Equal((13, 4), (Life(game, P1), Loyalty(game, walker)));
    }

    [Theory]
    [InlineData("One+P1", 3, "20:17")]
    [InlineData("", 0, "20:20")]
    public void Drakuseth_breathes_on_one_and_up_to_two_others(string others, int damage, string lives)
    {
        var game = Start();
        var it = Play(game, "Drakuseth, Maw of Flames", "{4}{R}{R}{R}");
        Assert.Equal("7/7 Flying", Is(game, it));
        var (foe, one, two) = (Foe(game, 2, 9), Foe(game, 2, 9, "One"), Foe(game, 2, 9, "Two"));
        Aim(game, "Foe", others);
        Declare(game, it);
        Assert.Equal((4, damage, 0, lives), (Damage(game, foe), Damage(game, one), Damage(game, two), Lives(game)));
        Assert.Equal(["Drakuseth, Maw of Flames,Foe,One,P0,P1,Two:1", "Drakuseth, Maw of Flames,One,P0,P1,Two:2"], Offers(game));
    }

    [Fact]
    public void Guerrilla_Tactics_strikes_back_when_an_opponent_has_it_discarded()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Guerrilla Tactics", "{1}{R}");
        Assert.Equal("20:18", Lives(game));
        Wants(game, "P0|Guerrilla Tactics");
        Held(game, "Guerrilla Tactics");
        Cast(game, "Mind Rot");
        Assert.Equal(("20:18", 0), (Lives(game), Hand(game)));
        Wants(game, "P1");
        var card = Held(game, "Guerrilla Tactics");
        Turn(game, P1);
        Cast(game, "Mind Rot", P1);
        Assert.Equal(("20:14", Zone.Graveyard), (Lives(game), In(game, card)));
    }

    [Theory]
    [InlineData("fight")]
    [InlineData("shot")]
    [InlineData("later")]
    public void Cathedral_Membrane_bursts_over_what_it_blocked_if_it_dies_in_combat(string how)
    {
        var game = Start(new Do("Cathedral Membrane"));
        var it = As(game, "Cathedral Membrane", "{1}");
        Assert.Equal((18, "0/3 Defender"), (Life(game), Is(game, it)));
        var (foe, other) = (Foe(game, how == "fight" ? 3 : 2, 7), Foe(game, 1, 7, "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        Blocks(game, (it, foe));
        if (how == "shot") Cast(game, "Lightning Bolt");
        Strike(game);
        if (how == "later")
        {
            Go(game, Step.Main2);
            Cast(game, "Shock");
        }
        Assert.Equal((Zone.Graveyard, how == "later" ? 0 : 6, 0), (In(game, it), Damage(game, foe), Damage(game, other)));
    }

    [Fact]
    public void Cathedral_Membrane_costs_white_mana_or_two_life()
    {
        var game = Start();
        var it = As(game, "Cathedral Membrane", "{1}{W}");
        Assert.Equal((20, "0/3 White Artifact Creature Phyrexian Wall"), (Life(game), Looks(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assembled_Alphas_maul_each_creature_they_meet_and_its_controller(bool attack)
    {
        var game = Start();
        var it = Play(game, "Assembled Alphas", "{5}{R}");
        var (one, two) = (Foe(game, 1, 9, "One"), Foe(game, 1, 9, "Two"));
        if (attack)
        {
            Declare(game, it);
            Blocks(game, (one, it), (two, it));
        }
        else
        {
            Turn(game, P1);
            Declare(game, one, two);
            Blocks(game, (it, one));
        }
        Assert.Equal((3, attack ? 3 : 0, attack ? "20:14" : "20:17"), (Damage(game, one), Damage(game, two), Lives(game)));
    }

    [Theory]
    [InlineData(2, "", "20:17")]
    [InlineData(4, "", "20:20")]
    [InlineData(4, "dies", "20:17")]
    [InlineData(4, "stolen", "17:20")]
    [InlineData(4, "tomorrow", "20:20")]
    public void Searing_Blood_burns_who_controls_the_creature_as_it_dies(int toughness, string then, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, toughness);
        Play(game, "Searing Blood", "{R}{R}");
        Assert.Equal(toughness == 2 ? 0 : 2, Damage(game, foe));
        if (then == "stolen") Taken(game, foe, P0);
        if (then == "tomorrow") Turn(game, P1);
        if (then != "") Dies(game, foe);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Lasting_Tarfire_burns_after_a_turn_you_put_a_counter_on_a_creature()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        Play(game, "Lasting Tarfire", "{1}{R}");
        Foe(game);
        var stone = Stone(game);
        game.Emit(new CountersChanged(stone, "charge", 1, P0));
        Cast(game, "Battlegrowth", P1);
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        Cast(game, "Battlegrowth");
        Go(game, Step.End);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Tinybones_snickers_at_every_discard()
    {
        var game = Start(new Do("P1"));
        Times(3, () => Junk(game, P1));
        Play(game, "Tinybones, Pocket Nuisance", "{2}{B}");
        Assert.Equal((2, "20:19"), (Hand(game, P1), Lives(game)));
        Cast(game, "Mind Rot");
        Assert.Equal((0, "20:18"), (Hand(game, P1), Lives(game)));
        Times(2, () => Junk(game));
        Wants(game, "P0");
        Cast(game, "Mind Rot");
        Assert.Equal((0, "20:17"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Crimson_Honor_Guard_burns_each_player_without_a_commander()
    {
        var game = Start();
        var it = Play(game, "Crimson Honor Guard", "{3}{R}{R}");
        Assert.Equal("4/5 Trample", Is(game, it));
        Go(game, Step.End);
        Assert.Equal("16:20", Lives(game));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal("16:16", Lives(game));
    }

    [Fact]
    public void The_Fallen_keeps_hurting_whom_it_once_dealt_damage_to()
    {
        var game = Start();
        var it = Play(game, "The Fallen", "{1}{B}{B}{B}");
        var (walker, other) = (Walker(game, owner: P1), Walker(game, owner: P1, name: "Other"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Hit(game, it, P1, 2, false);
        Hit(game, it, P1, 2, false);
        Hit(game, it, P0, 1, false);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("19:15", 5), (Lives(game), Loyalty(game, walker)));
        Hit(game, it, walker, 1);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("19:14", 3, 5), (Lives(game), Loyalty(game, walker), Loyalty(game, other)));
        game.MoveToZone(it, Zone.Hand, P0);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("19:14", 3), (Lives(game), Loyalty(game, walker)));
    }

    [Fact]
    public void Curse_of_Shaken_Faith_punishes_every_spell_but_the_first_and_every_copy()
    {
        var game = Start(new Do("P1"), new Do("P0|Shock"));
        Play(game, "Curse of Shaken Faith", "{1}{R}");
        Times(2, () => Spell(game, "{1}"));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0);
        Cast(game, "Shock", P0, settle: false);
        Cast(game, "Reverberate", P1);
        Assert.Equal("18:14", Lives(game));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("18:14", Lives(game));
    }

    [Fact]
    public void Curse_of_the_Pierced_Heart_stings_the_player_or_their_planeswalker()
    {
        var game = Start(new Do("P1"));
        Play(game, "Curse of the Pierced Heart", "{1}{R}");
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        var (walker, mine) = (Walker(game, owner: P1), Walker(game, name: "Mine"));
        Wants(game, "Mine|Walker");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:19", 4, 5), (Lives(game), Loyalty(game, walker), Loyalty(game, mine)));
    }

    [Fact]
    public void Goblin_Chainwhirler_sweeps_the_opponents_side()
    {
        var game = Start();
        var (mine, foe, walker, own) = (Mine(game), Foe(game), Walker(game, owner: P1), Walker(game, name: "Own"));
        var it = Play(game, "Goblin Chainwhirler", "{R}{R}{R}");
        Assert.Equal(("3/3 FirstStrike", "20:19", 0, 1, 4, 5), (Is(game, it), Lives(game), Damage(game, mine), Damage(game, foe), Loyalty(game, walker), Loyalty(game, own)));
    }

    [Fact]
    public void Satyr_Firedancer_passes_a_spells_damage_on_to_a_creature_of_that_player()
    {
        var game = Start(new Do("P1|Foe"), new Do("P1"));
        var it = Play(game, "Satyr Firedancer", "{1}{R}");
        var (foe, mine) = (Foe(game, 2, 9), Mine(game));
        Foe(game, name: "Other");
        Cast(game, "Lava Spike");
        Assert.Equal((3, "20:17", "Foe,Other:1"), (Damage(game, foe), Lives(game), Asked(game)));
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Last().Source);
        Hit(game, mine, P1, 1, false);
        Turn(game, P1);
        Cast(game, "Lava Spike", P1);
        Turn(game, P0);
        Wants(game, "P0");
        Cast(game, "Lava Spike");
        Assert.Equal((0, "17:13"), (Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(1)]
    public void Arcbond_spreads_damage_to_each_other_creature_and_player(int toughness)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine, other) = (Foe(game, 2, toughness), Mine(game, 2, 9), Foe(game, 2, 9, "Other"));
        Play(game, "Arcbond", "{2}{R}");
        Assert.Equal("20:20", Lives(game));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("17:17", 3, 3), (Lives(game), Damage(game, mine), Damage(game, other)));
        Assert.Equal((foe, 3), (game.Log.OfType<DamageDealt>().Last().Source, game.Log.OfType<DamageDealt>().Count(x => x.Target.IsObject)));
        if (toughness == 1) return;
        Assert.Equal(3, Damage(game, foe));
        Cast(game, "Shock");
        Assert.Equal("15:15", Lives(game));
        Turn(game, P1);
        Cast(game, "Shock");
        Assert.Equal("15:15", Lives(game));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("lent", true)]
    [InlineData("gone", false)]
    public void Phytotitan_returns_tapped_at_its_owners_next_upkeep(string how, bool back)
    {
        var game = Start();
        var it = Play(game, "Phytotitan", "{4}{G}{G}");
        if (how == "lent") Taken(game, it, P1);
        Dies(game, it);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        if (how == "gone") game.MoveToZone(it, Zone.Exile, P0);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(back ? Zone.Battlefield : Zone.Exile, In(game, it));
        if (back) Assert.Equal((true, P0, "7/2"), (Tapped(game, it), Whose(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("blocked", 9, "Graveyard,Graveyard")]
    [InlineData("blocked", 1, "Graveyard,Graveyard")]
    [InlineData("blocks", 9, "Graveyard,Graveyard")]
    [InlineData("bare", 9, "Battlefield,Battlefield")]
    public void Corrosive_Ooze_eats_the_equipment_of_what_it_meets_at_end_of_combat(string how, int toughness, string zones)
    {
        var game = Start();
        var it = Play(game, "Corrosive Ooze", "{1}{G}");
        var (foe, home) = (Foe(game, 0, toughness), Foe(game, name: "Home"));
        ObjectId[] gear = [Wear(game, "Bonesplitter", foe, P1), Wear(game, "Bonesplitter", foe)];
        var spare = Wear(game, "Bonesplitter", home, P1);
        if (how == "bare") foreach (var x in gear) game.Emit(new Attached(x, home));
        if (how == "blocks")
        {
            Turn(game, P1);
            Declare(game, foe);
            Blocks(game, (it, foe));
        }
        else
        {
            Declare(game, it);
            Blocks(game, (foe, it));
        }
        Go(game, Step.CombatDamage);
        Assert.Equal("Battlefield,Battlefield", Zones(game, gear));
        Go(game, Step.EndCombat);
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, gear), In(game, spare)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Venom_kills_whatever_but_a_wall_meets_its_creature(bool attack)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, wall) = (Mine(game, 0, 9), Foe(game, 0, 9), Foe(game, 0, 9, "Wall", "Wall"));
        Play(game, "Venom", "{1}{G}{G}");
        if (attack)
        {
            Declare(game, mine);
            Blocks(game, (foe, mine), (wall, mine));
        }
        else
        {
            Turn(game, P1);
            Declare(game, foe);
            Blocks(game, (mine, foe));
        }
        Go(game, Step.CombatDamage);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Go(game, Step.EndCombat);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, mine, foe, wall));
    }

    [Theory]
    [InlineData(true, false, "P1")]
    [InlineData(true, true, "P0")]
    [InlineData(false, false, "P1")]
    public void Fickle_Efreet_changes_sides_on_a_lost_flip_after_combat(bool attack, bool won, string side)
    {
        var game = Start();
        var (it, foe) = (Play(game, "Fickle Efreet", "{3}{R}"), Foe(game, 0, 9));
        if (!attack)
        {
            Turn(game, P1);
            Declare(game, foe);
            Blocks(game, (it, foe));
        }
        else
            Declare(game, it);
        Go(game, Step.CombatDamage);
        Assert.Equal(P0, Whose(game, it));
        Toss(game, won);
        Go(game, Step.EndCombat);
        Assert.Equal(side == "P0" ? P0 : P1, Whose(game, it));
        Turn(game, P0);
        Assert.Equal(side == "P0" ? P0 : P1, Whose(game, it));
    }

    [Theory]
    [InlineData(0, true, 18)]
    [InlineData(1, true, 19)]
    [InlineData(1, false, 18)]
    public void Nafs_Asp_bites_again_unless_one_mana_is_paid(int lands, bool pays, int life)
    {
        var game = Start(new Do(), new Do());
        var it = Play(game, "Nafs Asp", "{G}");
        Lands(game, "Plains", lands, P1);
        Declare(game, it);
        Strike(game);
        Turn(game, P0, Step.Draw);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        // (A special action before that step, whenever they have priority: nothing is asked as it comes.)
        game.Emit(new PriorityGiven(P1));
        var offers = game.LegalActions(P1).OfType<PayBeforehand>().ToList();
        Assert.Equal(lands, offers.Count);
        if (pays && offers.Count > 0) game.Take(offers[0], P1);
        Go(game, Step.Draw);
        Assert.Equal(life, Life(game, P1));
        Turn(game, P1, Step.Untap, Step.Upkeep, Step.Draw);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Bladegriff_Prototype_lets_the_player_it_hit_choose_what_is_destroyed()
    {
        var game = Start(new Do("One"), new Do("Two"));
        var it = Play(game, "Bladegriff Prototype", "{5}");
        var (one, two) = (Foe(game, name: "One"), Foe(game, name: "Two"));
        Put(game, "Plains", P1);
        Mine(game);
        Declare(game, it);
        Strike(game);
        Assert.Equal(("3/2 Flying", "20:17", "Battlefield,Graveyard", "One,Two:1", null), (Is(game, it), Lives(game), Zones(game, one, two), Asked(game, P1), Asked(game)));
    }

    [Fact]
    public void Zombie_Boa_strangles_blockers_of_the_color_chosen_this_turn()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Zombie Boa", "{4}{B}");
        var (red, green) = (Foe(game, 0, 9, "Red", cost: "{R}"), Foe(game, 0, 9, "Green"));
        OnlyAsASorcery(game, it, "{1}{B}");
        Pay(game, it, "{1}{B}");
        Declare(game, it);
        Blocks(game, (red, it), (green, it));
        Assert.Equal("Graveyard,Battlefield", Zones(game, red, green));
        Strike(game);
        Fresh(game, P0);
        red = Foe(game, 0, 9, "Red", cost: "{R}");
        Declare(game, it);
        Blocks(game, (red, it));
        Assert.Equal(Zone.Battlefield, In(game, red));
        Strike(game);
        Fresh(game, P0);
        Words(game, P0, "Red", "Blue");
        Times(2, () => Pay(game, it, "{1}{B}"));
        Declare(game, it);
        Blocks(game, (red, it), (green, it));
        Assert.Equal("Graveyard,Battlefield", Zones(game, red, green));
    }

    [Fact]
    public void War_Trained_Slasher_doubles_its_power_against_a_battle()
    {
        var game = Start();
        var it = Play(game, "War-Trained Slasher", "{3}{R}");
        Assert.Equal("4/3 Menace", Is(game, it));
        Count(game, it, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal("5/4", PT(game, it));
        Strike(game);
        Fresh(game, P0);
        var siege = Siege(game);
        Count(game, siege, "defense", 9);
        Of(game).At = siege;
        Declare(game, it);
        Assert.Equal("10/4", PT(game, it));
        Strike(game);
        Assert.Equal((8, 15), (Counters(game, siege, "defense"), Life(game, P1)));
        Turn(game, P0);
        Assert.Equal("5/4", PT(game, it));
    }

    [Fact]
    public void Merry_draws_when_attacking_beside_another_legend()
    {
        var game = Start(new Do("Merry, Esquire of Rohan"));
        var it = As(game, "Merry, Esquire of Rohan", "{R}{W}");
        Assert.Equal("2/2 Haste", Is(game, it));
        var (legend, mine) = (Put(game, Legend("Legend"), P0), Mine(game));
        Declare(game, it, mine);
        Strike(game);
        Fresh(game, P0);
        Declare(game, legend, mine);
        Strike(game);
        Assert.Equal(0, Hand(game));
        Fresh(game, P0);
        Declare(game, it, legend);
        Assert.Equal(1, Hand(game));
        Strike(game);
        Wear(game, "Bonesplitter", it);
        Assert.Equal("4/2 FirstStrike,Haste", Is(game, it));
    }

    [Fact]
    public void Satoru_draws_for_creatures_no_mana_was_spent_on()
    {
        var game = Start();
        var it = Play(game, "Satoru, the Infiltrator", "{U}{B}");
        Assert.Equal(("2/3 Menace", 0), (Is(game, it), Hand(game)));
        As(game, Bear, "{1}{G}");
        Token(game);
        Settle(game);
        Come(game, Bear, P1);
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal(0, Hand(game));
        As(game, "Ornithopter", "");
        Assert.Equal(1, Hand(game));
        Come(game, Bear);
        Assert.Equal(2, Hand(game));
        game.MoveToZone(it, Zone.Exile, P0);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Satoru_draws_once_for_all_that_enter_together()
    {
        var game = Start();
        Play(game, "Satoru, the Infiltrator", "{U}{B}");
        foreach (var name in new[] { "Myr Servitor", "Myr Servitor" }) Grave(game, name);
        Come(game, Named("Myr Servitor"));
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 2), (On(game, "Myr Servitor"), Hand(game)));
    }

    [Fact]
    public void Firmament_Sage_brings_the_day_and_draws_as_it_turns()
    {
        var game = Start();
        Play(game, "Firmament Sage", "{3}{U}");
        Assert.Equal(("Day", 0), (game.State.DayNight, Hand(game)));
        Dawn(game, P1);
        Assert.Equal(("Day", 0), (game.State.DayNight, Hand(game)));
        Dawn(game, P0);
        Assert.Equal(("Night", 1), (game.State.DayNight, Hand(game)));
        Times(2, () => Spell(game, "{1}"));
        Dawn(game, P1);
        Assert.Equal(("Day", 2), (game.State.DayNight, Hand(game)));
    }

    [Fact]
    public void Loki_draws_for_the_first_ability_of_yours_that_targets_each_turn()
    {
        var game = Start(new Do("P1"), new Do("Mine"));
        Play(game, "Loki, God of Mischief", "{1}{U}");
        Mine(game, 1, 9);
        ObjectId[] pingers = [Put(game, "Prodigal Sorcerer"), Put(game, "Prodigal Sorcerer")];
        Cast(game, "Shock");
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal(0, Hand(game));
        Use(game, pingers[0]);
        Assert.Equal(1, Hand(game));
        Use(game, pingers[1]);
        Assert.Equal(1, Hand(game));
        Turn(game, P1, Step.Main1);
        game.Emit(new Untapped(pingers[0]));
        Wants(game, "Mine");
        Use(game, pingers[0]);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Hawkeye_Avenging_Archer_draws_when_his_marks_die()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Hawkeye, Avenging Archer", "{2}{U}{R}");
        Assert.Equal("3/4 Reach", Is(game, it));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Hit(game, it, mine, 1);
        Dies(game, other);
        Dies(game, mine);
        Assert.Equal(0, Hand(game));
        Pay(game, it, "{T}");
        Assert.Equal((1, 0), (Damage(game, foe), Hand(game)));
        Dies(game, foe);
        Assert.Equal(1, Hand(game));
        var late = Foe(game, 2, 9);
        Hit(game, it, late, 1);
        Turn(game, P1);
        Dies(game, late);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Edgewall_Innkeeper_draws_for_creature_spells_that_have_an_adventure()
    {
        var game = Start(new Do("P1"));
        Play(game, "Edgewall Innkeeper", "{G}");
        As(game, Bear, "{1}{G}");
        Half(game, "Bonecrusher Giant // Stomp", "{1}{R}", Game.BackFaceCast);
        Assert.Equal(0, Hand(game));
        Half(game, "Bonecrusher Giant // Stomp", "{2}{R}", -1);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Bonesplitter", "", 1)]
    [InlineData("Shock", "Mine", 1)]
    [InlineData("Shock", "Foe", 0)]
    [InlineData("Sol Ring", "", 0)]
    public void Danitha_draws_once_a_turn_for_equipment_or_a_spell_aimed_at_your_creature(string spell, string at, int cards)
    {
        var game = Start(new Do(at), new Do("Mine"));
        var it = Play(game, "Danitha, Sword of Hope", "{2}{W}");
        Assert.Equal("2/2 FirstStrike", Is(game, it));
        Mine(game, 1, 20);
        Foe(game, 1, 20);
        Cast(game, "Shock", P1);
        Cast(game, spell);
        Assert.Equal(cards, Hand(game));
        Cast(game, spell);
        Assert.Equal(cards, Hand(game));
        Turn(game, P0);
        Cast(game, spell);
        Assert.Equal(2 * cards, Hand(game));
    }

    [Fact]
    public void Hunters_Insight_draws_as_many_cards_as_the_combat_damage()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, 3, 3), Mine(game, name: "Other"), Foe(game, 0, 9));
        Play(game, "Hunter's Insight", "{2}{G}");
        Assert.Equal("Mine,Other:1", Asked(game));
        Hit(game, mine, P1, 3, false);
        Assert.Equal(0, Hand(game));
        Declare(game, mine, other);
        Strike(game);
        Assert.Equal(3, Hand(game));
        Fresh(game, P0);
        Declare(game, mine);
        Strike(game);
        Assert.Equal(3, Hand(game));
        Fresh(game, P0);
        Play(game, "Hunter's Insight", "{2}{G}");
        Of(game).At = Walker(game, owner: P1);
        Declare(game, mine);
        Strike(game);
        Assert.Equal(6, Hand(game));
        Of(game).At = null;
        Fresh(game, P0);
        Play(game, "Hunter's Insight", "{2}{G}");
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Strike(game);
        Assert.Equal(6, Hand(game));
    }

    [Fact]
    public void Niv_Mizzet_Visionary_draws_for_noncombat_damage_to_an_opponent_and_keeps_every_card()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var it = Play(game, "Niv-Mizzet, Visionary", "{4}{U}{R}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Cast(game, "Lightning Bolt");
        Assert.Equal(3, Hand(game));
        Cast(game, "Shock", P1);
        Wants(game, "P0");
        Cast(game, "Shock");
        Declare(game, it);
        Strike(game);
        Assert.Equal((3, "18:10"), (Hand(game), Lives(game)));
        Times(7, () => Junk(game));
        Turn(game, P1);
        Assert.Equal(10, Hand(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Palace_Jailer_holds_a_creature_until_an_opponent_is_the_monarch(bool dies)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Palace Jailer", "{2}{W}{W}");
        Assert.Equal((P0, Zone.Exile, "Foe,Other:1"), (game.State.Monarch, In(game, foe), Asked(game)));
        if (dies) Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, foe));
        Turn(game, P1);
        Declare(game, other);
        Strike(game);
        Assert.Equal((P1, Zone.Battlefield, P1), (game.State.Monarch, In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Grasping_Giant_holds_its_blockers_until_it_leaves()
    {
        var game = Start();
        var it = Play(game, "Grasping Giant", "{5}{W}");
        Assert.Equal("5/7 Vigilance", Is(game, it));
        var (one, two, home) = (Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game));
        Declare(game, it);
        Blocks(game, (one, it), (two, it));
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, one, two, home));
        Strike(game);
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", P1), (Zones(game, one, two), Whose(game, one)));
    }

    [Fact]
    public void Medomai_earns_extra_turns_but_may_not_attack_in_them()
    {
        var game = Start();
        var it = Play(game, "Medomai the Ageless", "{4}{W}{U}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var mine = Mine(game);
        Hit(game, it, P1, 1, false);
        Assert.Empty(game.ExtraTurns);
        Declare(game, it);
        Strike(game);
        Assert.Equal([P0], game.ExtraTurns);
        (Of(game).Rest.Attacking, Of(game).At) = ([it, mine], null);
        game.PlayTurn(game.ExtraTurns.Pop(), true);
        Assert.Equal((13, false, true), (Life(game, P1), Tapped(game, it), Tapped(game, mine)));
        Plays(game, P0, [it, mine]);
        Assert.Equal(7, Life(game, P1));
    }

    [Fact]
    public void Gruul_Ragebeast_has_everything_of_yours_enter_fighting()
    {
        var game = Start(new Do("Foe"));
        var (foe, own) = (Foe(game, 1, 20), Mine(game, name: "Old"));
        Foe(game, name: "Other");
        var it = Play(game, "Gruul Ragebeast", "{5}{R}{G}");
        Assert.Equal((6, 1, "Foe,Other:1"), (Damage(game, foe), Damage(game, it), Asked(game)));
        var mine = As(game, Creature("New", 3, 3), "{1}{G}");
        Assert.Equal((9, 1, 1, 0), (Damage(game, foe), Damage(game, mine), Damage(game, it), Damage(game, own)));
        Come(game, Creature("Theirs", 5, 5), P1);
        Assert.Equal(9, Damage(game, foe));
    }

    [Theory]
    [InlineData("", "19:19", true)]
    [InlineData("Swamp", "19:20", true)]
    [InlineData("Swamp", "19:19", false)]
    [InlineData("Plains Plains Plains", "19:20", true)]
    [InlineData("Plains Plains", "19:19", true)]
    public void Lim_Duls_Hex_hurts_whoever_pays_neither_black_nor_three(string lands, string lives, bool pays)
    {
        var game = Start(new Do(), new Do(yes: pays));
        Play(game, "Lim-Dûl's Hex", "{1}{B}");
        var theirs = lands.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => Put(game, x, P1)).ToList();
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(lives, Lives(game));
        Assert.All(theirs, x => Assert.Equal(lives == "19:20", Tapped(game, x)));
    }

    [Fact]
    public void Tobias_raises_a_zombie_for_each_real_creature_of_yours_that_died()
    {
        var game = Start();
        var it = Play(game, "Tobias, Doomed Conqueror", "{2}{W}{U}");
        Assert.Equal("3/2 Flash", Is(game, it));
        Dies(game, Mine(game));
        var (lent, gone) = (Foe(game, name: "Lent"), Mine(game, name: "Gone"));
        Taken(game, lent, P0);
        Taken(game, gone, P1);
        Token(game);
        Foe(game);
        Mine(game);
        Cast(game, "Day of Judgment");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("2/2 Black Creature Zombie", 4)), Made(game));
    }

    [Fact]
    public void Lichs_Tomb_keeps_you_in_the_game_for_a_permanent_a_life()
    {
        var game = Start();
        Lose(game, 19);
        var it = Play(game, "Lich's Tomb", "{4}");
        Lands(game, "Forest", 5);
        var foe = Foe(game);
        Wants(game, "Forest");
        Hit(game, foe, P0, 3, false);
        Assert.Equal((-2, false, 2, Zone.Battlefield), (Life(game), game.State.Over, On(game, "Forest"), In(game, it)));
        Lose(game, 1, P1);
        Gain(game, 1);
        Lose(game, 1);
        Assert.Equal(1, On(game, "Forest"));
        Dies(game, it);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Sower_of_Temptation_holds_a_creature_while_she_stays_on_the_battlefield()
    {
        var game = Start(new Do("Foe"));
        var (foe, _) = (Foe(game), Mine(game));
        var it = Play(game, "Sower of Temptation", "{2}{U}{U}");
        Assert.Equal(("2/2 Flying", P0, "Foe,Mine,Sower of Temptation:1"), (Is(game, it), Whose(game, foe), Asked(game)));
        Turn(game, P1);
        Taken(game, it, P1);
        Assert.Equal(P0, Whose(game, foe));
        Dies(game, it);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_Cadets_desert_in_the_middle_of_a_fight(bool attack)
    {
        var game = Start();
        var it = Play(game, "Goblin Cadets", "{R}");
        var foe = Foe(game, 1, 1);
        if (attack) Declare(game, it);
        else
        {
            Turn(game, P1);
            Declare(game, foe);
        }
        Assert.Equal(P0, Whose(game, it));
        Blocks(game, attack ? (foe, it) : (it, foe));
        Assert.Equal((P1, false, null), (Whose(game, it), game.State.Object(it).Attacking, game.State.Object(it).Blocking));
        Strike(game);
        Assert.Equal(("Battlefield,Battlefield", "20:20", 0), (Zones(game, it, foe), Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Sleeper_Agent_works_for_the_opponent_and_hurts_them()
    {
        var game = Start();
        var it = Play(game, "Sleeper Agent", "{B}");
        Assert.Equal((P1, "3/3"), (Whose(game, it), Is(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Abattoir_Ghoul_gains_the_toughness_of_what_it_hurt_and_died()
    {
        var game = Start();
        var it = Play(game, "Abattoir Ghoul", "{3}{B}");
        Assert.Equal("3/2 FirstStrike", Is(game, it));
        var (foe, big, other) = (Foe(game, 9, 3), Foe(game, 2, 7, "Big"), Foe(game, name: "Other"));
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal(("Graveyard,Battlefield", "23:20"), (Zones(game, foe, it), Lives(game)));
        Dies(game, other);
        Hit(game, it, big, 1);
        Count(game, big, "-1/-1", 2);
        Assert.Equal("23:20", Lives(game));
        Dies(game, big);
        Assert.Equal("28:20", Lives(game));
        var late = Foe(game, 2, 7);
        Hit(game, it, late, 1);
        Turn(game, P1);
        Dies(game, late);
        Assert.Equal("28:20", Lives(game));
    }

    [Fact]
    public void Shield_Mare_gains_life_as_it_enters_and_when_an_opponent_aims_at_it()
    {
        var game = Start(new Do("Shield Mare"), new Do("Shield Mare"));
        var it = Play(game, "Shield Mare", "{1}{W}{W}");
        Assert.Equal("23:20", Lives(game));
        Cast(game, "Giant Growth");
        Assert.Equal("23:20", Lives(game));
        Cast(game, "Giant Growth", P1);
        Assert.Equal("26:20", Lives(game));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal(("29:20", 1), (Lives(game), Damage(game, it)));
        var (red, green) = (Foe(game, name: "Red", cost: "{R}"), Foe(game, name: "Green"));
        Declare(game, it);
        Assert.Equal("Green", Blocks(game, (red, it), (green, it)));
    }

    [Fact]
    public void Powerleech_drinks_from_the_opponents_artifacts()
    {
        var game = Start(new Do("Stone"), new Do("Plains"));
        Play(game, "Powerleech", "{G}{G}");
        Put(game, "Plains", P1);
        Put(game, "Plains", P1);
        Use(game, Put(game, "Icy Manipulator", P1), by: P1);
        Assert.Equal(21, Life(game));
        Use(game, Put(game, "Bottle Gnomes", P1), by: P1);
        Assert.Equal("22:23", Lives(game));
        Use(game, Put(game, "Bottle Gnomes"));
        Assert.Equal("25:23", Lives(game));
        Stone(game, P1);
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal("26:23", Lives(game));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal(26, Life(game));
    }

    [Theory]
    [InlineData("Island")]
    [InlineData("Swamp")]
    public void Roots_of_Life_drink_from_an_opponents_lands_of_the_chosen_type(string type)
    {
        var game = Start(new Do(says: type));
        Play(game, "Roots of Life", "{1}{G}{G}");
        Assert.Equal(["Island", "Swamp"], Of(game).Asked.OfType<ChooseOne>().Last().Options);
        foreach (var land in new[] { "Island", "Swamp", "Forest" })
        {
            Tire(game, Put(game, land, P1), Put(game, land));
            Settle(game);
        }
        Assert.Equal("21:20", Lives(game));
    }

    [Fact]
    public void Glowing_One_irradiates_and_lives_off_what_is_milled()
    {
        var game = Start();
        var it = Play(game, "Glowing One", "{2}{G}");
        Assert.Equal("2/2 Deathtouch", Is(game, it));
        Hit(game, it, P1, 1, false);
        Assert.Equal(0, game.P1().CountersOf("rad"));
        Declare(game, it);
        Strike(game);
        Assert.Equal((4, "20:17"), (game.P1().CountersOf("rad"), Lives(game)));
        Deck(game, "Ox:3 Plains Rune:1:Instant Plains", P1);
        Turn(game, P1, Step.Main1);
        Assert.Equal(("22:15", 2, 4), (Lives(game), game.P1().CountersOf("rad"), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Innocent_Bystander_investigates_when_hurt_badly_at_once()
    {
        var game = Start(new Do("Innocent Bystander"));
        var it = Play(game, "Innocent Bystander", "{1}{R}");
        Count(game, it, "+1/+1", 9);
        Cast(game, "Shock");
        Cast(game, "Shock");
        Assert.Empty(Tokens(game));
        Cast(game, "Lightning Bolt");
        Assert.Equal("Colorless Artifact Clue", Made(game));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
        var other = Play(game, "Innocent Bystander", "{1}{R}");
        Hit(game, it, other, 3);
        Assert.Equal((Zone.Graveyard, 1), (In(game, other), Tokens(game).Count));
    }

    [Fact]
    public void Wall_of_Dust_keeps_what_it_blocked_home_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Wall of Dust", "{2}{R}");
        Assert.Equal("1/4 Defender", Is(game, it));
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        Blocks(game, (it, foe));
        Strike(game);
        Turn(game, P0);
        Fresh(game, P1);
        Assert.Equal("Other", Declare(game, foe, other));
        Strike(game);
        Turn(game, P0);
        Fresh(game, P1);
        Assert.Equal("Foe,Other", Declare(game, foe, other));
    }

    [Fact]
    public void Crafty_Cutpurse_takes_the_tokens_an_opponent_would_make_this_turn()
    {
        var game = Start();
        var it = Play(game, "Crafty Cutpurse", "{3}{U}");
        Assert.Equal("2/2 Flash", Is(game, it));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(("1/1 White Creature Soldier, 1/1 White Creature Soldier", ""), (Made(game), Made(game, P1)));
        Cast(game, "Raise the Alarm");
        Assert.Equal((4, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Turn(game, P1);
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((4, 2), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Quicksmith Rebel", "{3}{R}", "3/2", "20:18", 0)]
    [InlineData("Quicksmith Spy", "{3}{U}", "2/3", "20:20", 1)]
    public void Quicksmiths_arm_an_artifact_while_you_control_them(string name, string cost, string size, string lives, int cards)
    {
        var game = Start(new Do("Stone|P1"));
        var (stone, _, _) = (Stone(game), Stone(game, name: "Other"), Stone(game, P1, "Theirs"));
        var it = Play(game, name, cost);
        Assert.Equal((size, "Other,Stone:1"), (PT(game, it), Asked(game)));
        Pay(game, stone, "{T}");
        Assert.Equal((lives, cards), (Lives(game), Hand(game)));
        game.Emit(new Untapped(stone));
        Taken(game, it, P1);
        Assert.Empty(Abilities(game, stone));
        Taken(game, it, P0);
        Assert.Empty(Abilities(game, stone));
    }

    [Fact]
    public void Aberrant_Manawurm_grows_by_the_mana_spent_on_an_instant_or_sorcery()
    {
        var game = Start();
        var it = Play(game, "Aberrant Manawurm", "{3}{G}");
        Assert.Equal("2/5 Trample", Is(game, it));
        Spell(game, "{3}{R}");
        Assert.Equal("6/5", PT(game, it));
        Spell(game, "{1}{R}", "Sorcery");
        As(game, Bear, "{1}{G}");
        Spell(game, "{4}", by: P1);
        Assert.Equal("8/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/5", PT(game, it));
    }

    [Fact]
    public void Mana_Cannons_shoot_for_each_color_of_a_multicolored_spell()
    {
        var game = Start(new Do("P1"));
        Play(game, "Mana Cannons", "{2}{R}");
        Spell(game, "{5}{R}{R}");
        Spell(game, "{W}{U}", by: P1);
        Assert.Equal("20:20", Lives(game));
        As(game, Body("Gold", cost: "{3}{W}{U}{B}"), "{3}{W}{U}{B}");
        Assert.Equal("20:17", Lives(game));
        Spell(game, "{R}{G}");
        Assert.Equal("20:15", Lives(game));
    }

    [Theory]
    [InlineData(3, true, 3)]
    [InlineData(2, false, 2)]
    [InlineData(0, true, 0)]
    public void Monkey_Cage_opens_for_the_next_creature(int value, bool mine, int monkeys)
    {
        var game = Start();
        var it = Play(game, "Monkey Cage", "{5}");
        Come(game, Creature("Visitor", cost: $"{{{value}}}"), mine ? P0 : P1);
        Assert.Equal((Zone.Graveyard, string.Join(", ", Enumerable.Repeat("2/2 Green Creature Monkey", monkeys))), (In(game, it), Made(game)));
    }

    [Fact]
    public void Deaths_Presence_hands_the_power_of_the_dead_on()
    {
        var game = Start(new Do("Other"));
        var (mine, other, foe) = (Mine(game, 3, 1), Mine(game, name: "Other"), Foe(game, 5, 5));
        Mine(game, name: "Third");
        Play(game, "Death's Presence", "{5}{G}");
        Count(game, mine, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal(0, Counters(game, other));
        Dies(game, mine);
        Assert.Equal((4, "Other,Third:1"), (Counters(game, other), Asked(game)));
    }

    [Theory]
    [InlineData(true, "17:20", 3)]
    [InlineData(false, "20:20", 0)]
    public void Mask_of_Griselbrand_trades_life_for_cards_as_the_bearer_dies(bool pays, string lives, int cards)
    {
        var game = Start(new Do("Mine", yes: pays));
        var (mine, other) = (Mine(game, 2, 2), Mine(game, name: "Other"));
        var it = Play(game, "Mask of Griselbrand", "{1}{B}{B}");
        Pay(game, it, "{3}");
        Count(game, mine, "+1/+1", 1);
        Assert.Equal("3/3 Flying,Lifelink", Is(game, mine));
        Dies(game, other);
        Dies(game, mine);
        Assert.Equal((lives, cards, Zone.Battlefield), (Lives(game), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("{1}", false, true)]
    [InlineData("{2}", false, false)]
    [InlineData("{2}", true, true)]
    [InlineData("{3}", true, false)]
    public void Spellstutter_Sprite_counters_a_spell_as_cheap_as_you_have_faeries(string cost, bool friend, bool countered)
    {
        var game = Start();
        if (friend) Mine(game, type: "Faerie");
        Foe(game, type: "Faerie");
        var spell = As(game, Trick(cost, "Artifact", "Gizmo"), cost, by: P0, settle: false);
        game.Emit(new SpellControlChanged(game.State.Stack.Single().Id, P1));
        var it = Cast(game, "Spellstutter Sprite");
        Assert.Equal(("1/1 Flash,Flying", countered ? Zone.Graveyard : Zone.Battlefield), (Is(game, it), In(game, spell)));
    }

    [Fact]
    public void Midnight_Arsonist_burns_an_artifact_a_vampire()
    {
        var game = Start(new Do("One|Two|Three"));
        Mine(game, type: "Vampire");
        Foe(game, type: "Vampire");
        ObjectId[] stones = [Stone(game, P1, "One"), Stone(game, P1, "Two"), Stone(game, P1, "Three"), Put(game, "Sol Ring", P1)];
        Play(game, "Midnight Arsonist", "{3}{R}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", "One,Three,Two:2"), (Zones(game, stones), Asked(game)));
        Aim(game, "");
        Play(game, "Midnight Arsonist", "{3}{R}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, stones));
    }

    [Fact]
    public void Arabella_drains_for_each_small_creature_of_yours()
    {
        var game = Start();
        var it = Play(game, "Arabella, Abandoned Doll", "{R}{W}");
        Mine(game, 2, 9);
        Mine(game, 3, 1);
        Foe(game, 1, 1);
        Declare(game, it);
        Assert.Equal("22:18", Lives(game));
        Strike(game);
        Mine(game, 0, 1);
        Assert.Equal("22:17", Lives(game));
        Fresh(game, P0);
        Declare(game, it);
        Assert.Equal("25:14", Lives(game));
    }

    [Theory]
    [InlineData("P0", 2)]
    [InlineData("P1", 3)]
    public void Corpse_Augur_counts_the_creature_cards_of_a_players_graveyard(string who, int cards)
    {
        var game = Start(new Do(who));
        Grave(game, Bear);
        Grave(game, Trick());
        Times(3, () => Grave(game, Bear, P1));
        Dies(game, Play(game, "Corpse Augur", "{3}{B}"));
        Assert.Equal((cards, $"{20 - cards}:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Thalisse_calls_a_spirit_for_each_token_you_made_this_turn()
    {
        var game = Start();
        var it = Play(game, "Thalisse, Reverent Medium", "{3}{W}{B}");
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        Go(game, Step.End);
        Assert.Equal(("1/1 White Creature Spirit, 1/1 White Creature Spirit", 2), (Made(game), Tokens(game).Count(x => Has(game, x.Id, "Flying"))));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        Cast(game, "Raise the Alarm");
        Go(game, Step.End);
        Assert.Equal(6, Tokens(game).Count);
    }

    [Fact]
    public void Cabal_Shrine_costs_cards_for_each_namesake_in_the_graveyards()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Cabal Shrine", "{1}{B}{B}");
        Times(3, () => Junk(game));
        Times(3, () => Junk(game, P1));
        Cast(game, "Shock");
        Assert.Equal((3, 3), (Hand(game), Hand(game, P1)));
        Grave(game, "Shock", P1);
        Cast(game, "Shock", P1);
        Assert.Equal((3, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Hope_Estheim_mills_as_many_cards_as_life_was_gained()
    {
        var game = Start();
        var it = Play(game, "Hope Estheim", "{W}{U}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        Gain(game, 2);
        Gain(game, 1);
        Lose(game, 5);
        Gain(game, 7, P1);
        Go(game, Step.End);
        Assert.Equal((3, 0), (game.P1().Graveyard.Count, game.P0().Graveyard.Count));
        Turn(game, P1);
        Gain(game, 2);
        Go(game, Step.End);
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal(3, game.P1().Graveyard.Count);
    }

    [Theory]
    [InlineData(true, 1, 5, "9/9")]
    [InlineData(true, 3, 2, "7/7")]
    [InlineData(false, 1, 5, "9/9")]
    public void Freelance_Muscle_measures_itself_by_your_greatest(bool attack, int power, int toughness, string size)
    {
        var game = Start();
        var it = Play(game, "Freelance Muscle", "{4}{G}");
        Mine(game, power, toughness);
        var foe = Foe(game, 9, 9);
        if (!attack) Turn(game, P1);
        Declare(game, attack ? it : foe);
        if (!attack) Blocks(game, (it, foe));
        Assert.Equal(size, PT(game, it));
        Turn(game, P0);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 7)]
    public void Shriekwood_Devourer_untaps_lands_by_the_strongest_attacker(bool itself, int untapped)
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Shriekwood Devourer", "{5}{G}{G}");
        Assert.Equal("7/5 Trample", Is(game, it));
        var (mine, other) = (Mine(game), Mine(game, 1, 1, "Other"));
        Lands(game, "Forest", 9);
        Lands(game, "Plains", 2, P1);
        Tire(game, [.. game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).Select(x => x.Id)]);
        ObjectId[] raid = itself ? [mine, other, it] : [mine, other];
        Declare(game, raid);
        Assert.Equal((untapped, 9 - untapped), (game.State.Battlefield.Count(x => x.Card.Name == "Forest" && !x.Tapped), game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Tapped)));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Giant Warrior|Elf Warrior|Kor Warrior", 3)]
    [InlineData("Giant|Wizard|Bear", 2)]
    public void Basalt_Ravager_hits_for_the_most_common_creature_type(string types, int damage)
    {
        var game = Start(new Do("P1"));
        Foe(game, type: "Giant");
        foreach (var type in types.Split('|', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        Play(game, "Basalt Ravager", "{3}{R}");
        Assert.Equal((20, 20 - damage), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void The_Frightful_Four_punish_an_opponents_first_noncreature_spell_each_turn()
    {
        var game = Start();
        var it = Play(game, "The Frightful Four", "{3}{B}");
        Assert.Equal("4/4 Menace", Is(game, it));
        Turn(game, P1);
        Spell(game, "{4}");
        As(game, Bear, "{1}{G}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Spell(game, "{2}{R}", by: P1);
        Assert.Equal("20:17", Lives(game));
        Spell(game, "{2}{R}", by: P1);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P0);
        Spell(game, "{1}", "Instant", P1);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Mortis_Dogs_take_their_last_power_out_of_a_player()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mortis Dogs", "{3}{B}");
        Declare(game, it);
        Assert.Equal("4/2", PT(game, it));
        Dies(game, it);
        Assert.Equal("20:16", Lives(game));
        Wants(game, "P0");
        Go(game, Step.Main2);
        Dies(game, Play(game, "Mortis Dogs", "{3}{B}"));
        Assert.Equal("18:16", Lives(game));
    }

    [Fact]
    public void Maga_takes_as_much_life_as_was_paid_for()
    {
        var game = Start(new Do("P1", number: 3));
        var it = As(game, "Maga, Traitor to Mortals", "{3}{B}{B}{B}");
        Assert.Equal(("3/3", 3, "20:17"), (PT(game, it), Counters(game, it), Lives(game)));
    }

    [Fact]
    public void Psychosis_Crawler_drains_a_life_for_each_card_drawn()
    {
        var game = Start();
        Times(2, () => Junk(game));
        var it = Play(game, "Psychosis Crawler", "{5}");
        Assert.Equal("2/2", PT(game, it));
        Draws(game, 3);
        Assert.Equal(("5/5", "20:17"), (PT(game, it), Lives(game)));
        Draws(game, 1, P1);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Grievous_Wound_halves_what_is_left_after_each_damage()
    {
        var game = Start(new Do("P1"));
        Play(game, "Grievous Wound", "{3}{B}{B}");
        Gain(game, 5, P1);
        Gain(game, 1);
        var (mine, other) = (Mine(game, 1, 1), Mine(game, 2, 2, "Other"));
        Assert.Equal("21:20", Lives(game));
        Hit(game, mine, P0, 1, false);
        Hit(game, mine, P1, 1, false);
        Assert.Equal("20:9", Lives(game));
        Declare(game, mine, other);
        Strike(game);
        Assert.Equal("20:3", Lives(game));
        Lose(game, 1, P1);
        Assert.Equal("20:2", Lives(game));
    }

    [Fact]
    public void Sower_of_Discord_makes_two_players_share_their_wounds()
    {
        var game = Start(new Do("P0|P1"));
        var it = Play(game, "Sower of Discord", "{4}{B}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var foe = Foe(game);
        Hit(game, it, P1, 3, false);
        Assert.Equal("17:17", Lives(game));
        Hit(game, foe, P0, 2, false);
        Assert.Equal("15:15", Lives(game));
        Lose(game, 1);
        Assert.Equal("14:15", Lives(game));
    }

    [Fact]
    public void Spellstutter_Sprite_lets_a_spell_go_once_the_faeries_are_too_few()
    {
        var game = Start();
        var friend = Mine(game, type: "Faerie");
        var spell = As(game, Trick("{2}", "Artifact", "Gizmo"), "{2}", settle: false);
        var it = Cast(game, "Spellstutter Sprite", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, 2), (In(game, it), game.State.Stack.Count));
        game.MoveToZone(friend, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, spell));
    }

    [Fact]
    public void Palace_Jailer_keeps_a_creature_when_the_opponent_was_the_monarch_already()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Cast(game, "Palace Jailer", settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        ResolveTop(game);
        Assert.Equal((P0, Zone.Battlefield), (game.State.Monarch, In(game, foe)));
        game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, foe));
        Put(game, "Regal Behemoth");
        Settle(game);
        Assert.Equal((P0, Zone.Exile), (game.State.Monarch, In(game, foe)));
        Put(game, "Regal Behemoth", P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Gruul_Ragebeast_starts_no_fight_for_a_creature_gone_again()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 20);
        Put(game, "Gruul Ragebeast");
        Settle(game);
        Assert.Equal(6, Damage(game, foe));
        var mine = Put(game, Creature("New", 3, 3), P0);
        Assert.Equal(1, Waiting(game));
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(6, Damage(game, foe));
    }

    [Fact]
    public void Verdurous_Gearhulk_and_Blessings_of_Nature_may_be_given_no_target()
    {
        var game = Start();
        Aim(game, "");
        var it = As(game, "Verdurous Gearhulk", "{3}{G}{G}");
        Assert.Equal((0, "Verdurous Gearhulk:1"), (Counters(game, it), Asked(game)));
        Aim(game, "");
        As(game, "Blessings of Nature", "{4}{G}");
        Assert.Equal(0, Counters(game, it));
        Wants(game, "Verdurous Gearhulk");
        As(game, "Blessings of Nature", "{4}{G}");
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Long_River_Lurker_blinks_the_creature_that_connected()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        As(game, "Long River Lurker", "{2}{U}");
        Count(game, mine, "+1/+1", 1);
        Declare(game, mine);
        Strike(game);
        Assert.Equal(("20:17", Zone.Battlefield, 0, false), (Lives(game), In(game, mine), Counters(game, mine), Tapped(game, mine)));
    }

    [Fact]
    public void Verdeloth_leads_what_maskwood_nexus_makes_a_treefolk_and_himself_as_a_saproling()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Put(game, "Verdeloth the Ancient");
        Assert.Equal(("2/2", "4/7"), (PT(game, mine), PT(game, it)));
        Put(game, "Maskwood Nexus");
        Assert.Equal(("3/3", "5/8"), (PT(game, mine), PT(game, it)));
    }
}
