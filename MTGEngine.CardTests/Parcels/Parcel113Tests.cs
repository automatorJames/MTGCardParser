using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 113: a hundred and twenty-odd cards whose lines have a shape no test had shown.</summary>
public sealed class Parcel113Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, and keeps what was asked.</summary>
    sealed class Mind(Do first) : IDecisionMaker
    {
        public Do Rest { get; set; } = first;

        public readonly List<Decision> Asked = [];

        /// <summary>The answer to every prompt with this part: names ("A|B", "" for none), "yes", "no", a number or a part of an option.</summary>
        public readonly Dictionary<string, string> Says = [];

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
            foreach (var (part, pick) in Says)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets these:
                            var wanted = pick.Split('|').ToList();
                            return DecisionResponse.Of(these.Candidates.Where(x => wanted.Contains(Name(state, x))).OrderBy(x => wanted.IndexOf(Name(state, x))).Take(these.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Suspend" or "Typecycling" or "Warp" or "Evoke" or "Unearth" or "Station" or "Gift" or "Escape" or "Dethrone" or "Renown")).Order());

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

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    /// <summary>Casts the back face of a card from the hand for exactly this mana.</summary>
    static ObjectId Back(Game game, string card, string mana)
    {
        var id = Held(game, card);
        bool Open() => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id && x.Alternative == Game.BackFaceCast);
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.False(Open(), $"castable for {less}");
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == id && x.Alternative == Game.BackFaceCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static void Unlock(Game game, ObjectId room, string mana, bool back)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room && x.Back == back);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less));
        Assert.True(Open(mana));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().First(x => x.Room == room && x.Back == back), P0);
        Settle(game);
    }

    /// <summary>What is on the stack once all that triggered has been put there.</summary>
    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    /// <summary>"2-1": the cards this player has drawn and discarded so far.</summary>
    static string Flow(Game game, PlayerId? of = null)
    {
        var who = of ?? P0;
        return $"{game.Log.OfType<Drew>().Count(x => x.Player == who && x.Card is not null)}-{game.Log.OfType<Discarded>().Count(x => x.Player == who)}";
    }

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Says[part] = pick;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type) with { Supertypes = ["Legendary"] };

    static void Poison(Game game, int count, PlayerId? who = null) => game.Emit(new PoisonChanged(who ?? P1, count));

    /// <summary>A land from the hand is played in its owner's main phase.</summary>
    static void Landfall(Game game, PlayerId? who = null, string land = "Forest")
    {
        var card = Held(game, land, who);
        game.Emit(new PriorityGiven(who ?? P0));
        game.Take(game.LegalActions(who ?? P0).OfType<PlayLand>().First(x => x.Card == card), who ?? P0);
        Settle(game);
    }


    [Fact]
    public void Dollmakers_Shop_makes_a_Toy_when_a_creature_that_is_no_Toy_attacks()
    {
        var game = Start();
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other"), Mine(game, name: "Doll", type: "Toy")];
        Play(game, "Dollmaker's Shop // Porcelain Gallery", "{1}{W}");
        Assert.Equal("2/2", PT(game, mine[0]));
        Declare(game, mine);
        Assert.Equal("1/1 White Artifact Creature Toy", Made(game));
        Strike(game);
        Turn(game, P0);
        Declare(game, mine[2]);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Porcelain_Gallery_gives_your_creatures_a_base_size_of_their_number(bool unlocked)
    {
        var game = Start();
        ObjectId[] mine = [Mine(game, 5, 5), Mine(game, 1, 1, "Other"), Foe(game, 4, 4)];
        Count(game, mine[1], "+1/+1", 1);
        if (unlocked) Unlock(game, Play(game, "Dollmaker's Shop // Porcelain Gallery", "{1}{W}"), "{4}{W}{W}", true);
        else Half(game, "Dollmaker's Shop // Porcelain Gallery", "{4}{W}{W}", Game.BackFaceCast);
        Assert.Equal("2/2; 3/3; 4/4", Is(game, mine));
        Mine(game, 1, 1, "Third");
        Assert.Equal("3/3; 4/4; 4/4", Is(game, mine));
        if (unlocked) return;
        Declare(game, mine[0]);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Lhurgoyf_counts_the_creature_cards_of_all_graveyards()
    {
        var game = Start();
        Grave(game, Body("Ox"));
        Grave(game, Trick());
        var it = Play(game, "Lhurgoyf", "{2}{G}{G}");
        Assert.Equal("1/2", PT(game, it));
        Grave(game, Body("Ox"), P1);
        var dead = Grave(game, Golem(), P1);
        Assert.Equal("3/4", PT(game, it));
        game.MoveToZone(dead, Zone.Exile);
        Assert.Equal("2/3", PT(game, it));
        Dies(game, it);
        Assert.Equal((3, 4), (Now(game, it).Power, Now(game, it).Toughness));
    }

    [Theory]
    [InlineData("{1}{G}", 0, "0/1")]
    [InlineData("{1}{G}{U}", 3, "2/3")]
    [InlineData("{1}{G}{B}", 3, "2/3")]
    [InlineData("{1}{G}{U}{B}", 6, "3/4")]
    public void Urborg_Lhurgoyf_mills_three_for_each_kick_and_counts_your_graveyard(string mana, int milled, string size)
    {
        var game = Start();
        Grave(game, Body("Theirs"), P1);
        Deck(game, "Ox:3 Forest Elk:3 Gnu:3 Rune:1:Instant Forest Cat:1");
        var it = As(game, "Urborg Lhurgoyf", mana);
        Assert.Equal((milled, size, Zone.Battlefield), (Buried(game), PT(game, it), In(game, it)));
        Grave(game, Body("Deer"));
        Assert.Equal(milled == 0 ? "1/2" : milled == 3 ? "3/4" : "4/5", PT(game, it));
    }

    [Fact]
    public void Roiling_Horror_is_as_big_as_your_lead_in_life()
    {
        var game = Start();
        Gain(game, 3);
        var it = Play(game, "Roiling Horror", "{3}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        Lose(game, 2, P1);
        Assert.Equal("5/5", PT(game, it));
        Lose(game, 4);
        Assert.Equal("1/1", PT(game, it));
        Gain(game, 1, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Roiling_Horror_drains_as_its_time_runs_out_and_then_comes_with_haste()
    {
        var game = Start(new Do("P1"));
        var it = Held(game, "Roiling Horror");
        Assert.False(For(game, it, "{B}{B}{B}", "suspend"));
        Assert.False(For(game, it, "{1}{B}{B}", "suspend"));
        As(game, it, "{2}{B}{B}{B}", "suspend");
        Assert.Equal((Zone.Exile, 2, "20:20"), (In(game, it), Counters(game, it, "time"), Lives(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1, "21:19"), (In(game, it), Counters(game, it, "time"), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "22:18", "4/4 Haste"), (In(game, it), Lives(game), Is(game, it)));
    }

    [Theory]
    [InlineData("Wizard", "3/2", "2/2")]
    [InlineData("Wizard Warrior", "4/2", "3/3 Flying")]
    [InlineData("Cleric Rogue", "3/2", "2/2")]
    public void Archpriest_of_Iona_counts_your_party_and_lifts_a_creature_when_it_is_full(string type, string size, string helped)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Archpriest of Iona", "{W}");
        Foe(game, type: "Warrior");
        Assert.Equal("1/2", PT(game, it));
        Mine(game, name: "Thief", type: "Rogue");
        Assert.Equal("2/2", PT(game, it));
        Mine(game, name: "Thief", type: "Rogue");
        Assert.Equal("2/2", PT(game, it));
        Mine(game, name: "Third", type: type);
        if (type == "Wizard Warrior") Mine(game, name: "Fourth", type: "Wizard");
        if (type == "Cleric Rogue") Mine(game, name: "Fourth", type: "Cleric Warrior");
        Assert.Equal(size, PT(game, it));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", Is(game, mine));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(helped, Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Archangel_of_Tithes_attacking_taxes_each_blocker(int lands, int blockers)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Archangel of Tithes", "{1}{W}{W}{W}");
        ObjectId[] foes = [Foe(game), Foe(game)];
        Lands(game, "Plains", lands, P1);
        Assert.Equal(("3/5 Flying", "Mine,Archangel of Tithes"), (Is(game, it), Declare(game, mine, it)));
        Blocks(game, (foes[0], mine), (foes[1], mine));
        Assert.Equal((blockers, blockers), (foes.Count(x => game.State.Object(x).Blocking is not null), game.State.Battlefield.Count(x => x.Tapped && x.Controller == P1)));
    }

    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(false, 1, 1)]
    [InlineData(true, 0, 2)]
    public void Archangel_of_Tithes_untapped_taxes_attackers_and_staying_home_no_blockers(bool tapped, int lands, int attackers)
    {
        var game = Start();
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other")];
        var it = Enter(game, "Archangel of Tithes");
        Declare(game, mine);
        Assert.Equal("Foe,Other", Blocks(game, (foes[0], mine), (foes[1], mine)));
        game.Emit(new CombatEnded());
        foreach (var foe in foes) game.Emit(new DamageRemovedFrom(foe));
        if (tapped) Tire(game, it);
        Turn(game, P1);
        Lands(game, "Plains", lands, P1);
        Declare(game, foes);
        Assert.Equal((attackers, lands), (game.State.Battlefield.Count(x => x.Attacking), game.State.Battlefield.Count(x => x.Tapped && x.Card.Name == "Plains")));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void Dawnsire_at_ten_counters_burns_a_target_when_you_attack(int power, bool burns)
    {
        var game = Start(new Do("Crew"));
        var crew = Mine(game, power, 5, "Crew");
        var mine = Mine(game);
        var foe = Foe(game, 1, 101);
        var it = Play(game, "Dawnsire, Sunstar Dreadnought", "{5}");
        Use(game, it, "Station");
        Assert.Equal((power, true, "Colorless Artifact Spacecraft"), (Counters(game, it, "charge"), Tapped(game, crew), Looks(game, it)));
        Of(game).Asked.Clear();
        Wants(game, "Foe");
        Declare(game, mine);
        Assert.Equal((burns ? 100 : 0, burns ? "Crew,Foe,Mine" : null), (Damage(game, foe), Offer(game)));
    }

    [Fact]
    public void Dawnsire_at_twenty_counters_flies_and_burns_a_planeswalker()
    {
        var game = Start(new Do("Walker"));
        var it = Enter(game, "Dawnsire, Sunstar Dreadnought");
        var walker = Walker(game, 5, P1);
        Count(game, it, "charge", 19);
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        Count(game, it, "charge", 1);
        Assert.Equal("20/20 Flying", Is(game, it));
        Turn(game, P1);
        Declare(game, Foe(game));
        Assert.Equal(Zone.Battlefield, In(game, walker));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(Zone.Graveyard, In(game, walker));
    }

    [Theory]
    [InlineData("Skyship Plunderer", "{1}{U}", "2/1 Flying")]
    [InlineData("Maulfist Revolutionary", "{1}{G}{G}", "3/3 Trample")]
    public void Another_counter_of_each_kind_goes_on_a_permanent_or_a_player(string name, string mana, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var relic = Stone(game);
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "stun", 1);
        Count(game, relic, "charge", 1);
        Poison(game, 2);
        game.Emit(new PlayerCountersChanged(P1, "experience", 1));
        var it = Play(game, name, mana);
        Assert.Equal(size, Is(game, it));
        if (name == "Skyship Plunderer")
        {
            Assert.Equal(2, Counters(game, foe));
            Fight(game, [it]);
        }
        Assert.Equal((3, 2, 1, 2), (Counters(game, foe), Counters(game, foe, "stun"), Counters(game, relic, "charge"), game.P1().Poison));
        Wants(game, "P1");
        if (name == "Skyship Plunderer") Hit(game, it, P1, 1);
        else Dies(game, it);
        Assert.Equal((3, 3, 2), (Counters(game, foe), game.P1().Poison, game.P1().CountersOf("experience")));
    }

    [Theory]
    [InlineData(true, 2, 22)]
    [InlineData(false, 1, 21)]
    public void The_Ninth_Doctor_untapping_brings_another_upkeep(bool tapped, int upkeeps, int life)
    {
        var game = Start();
        Mine(game);
        Enter(game, "Ajani's Mantra");
        var it = Play(game, "The Ninth Doctor", "{1}{U}{R}");
        Assert.Equal("2/4 Haste", Is(game, it));
        if (tapped) Tire(game, it);
        Plays(game, P0, []);
        Assert.Equal((upkeeps, 1, life), (game.StepsBegunThisTurn(Step.Upkeep), game.StepsBegunThisTurn(Step.Draw), Life(game)));
        Plays(game, P1, []);
        Assert.Equal(1, game.StepsBegunThisTurn(Step.Upkeep));
    }

    [Fact]
    public void Voldaren_Bloodcaster_gathers_blood_and_turns_into_Bloodbat_Summoner_at_five()
    {
        var game = Start(new Do("Blood"));
        var it = Play(game, "Voldaren Bloodcaster // Bloodbat Summoner", "{1}{B}");
        Dies(game, Mine(game));
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Assert.Equal((1, "2/1 Flying"), (On(game, "Blood"), Is(game, it)));
        for (var i = 0; i < 3; i++) Dies(game, Mine(game));
        Assert.Equal((4, "2/1 Flying"), (On(game, "Blood"), Is(game, it)));
        Dies(game, Mine(game));
        Assert.Equal((5, "3/3 Flying", "3/3 Black Creature Vampire Wizard"), (On(game, "Blood"), Is(game, it), Looks(game, it)));
        Assert.Equal(5, game.State.Battlefield.Count(x => Looks(game, x.Id) == "Colorless Artifact Blood"));
        Turn(game, P0, Step.BeginCombat);
        var bat = Tokens(game).Single(x => Now(game, x.Id).Types.Contains("Creature")).Id;
        Assert.Equal(("2/2 Black Artifact Creature Bat Blood", "2/2 Flying,Haste", "Blood,Blood,Blood,Blood,Blood"), (Looks(game, bat), Is(game, bat), Offer(game)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("2/2 Black Artifact Creature Bat Blood", 1), (Looks(game, bat), Tokens(game).Count(x => Now(game, x.Id).Types.Contains("Creature"))));
        Assert.False(Offered(game, bat, "{1}", "draw"));
        Junk(game);
        Pay(game, bat, "{1}{T}", "draw");
        Assert.Equal((4, 1), (On(game, "Blood"), Hand(game)));
    }

    [Theory]
    [InlineData(11, "White Enchantment")]
    [InlineData(10, "3/5 White Creature Soldier")]
    [InlineData(3, "3/5 White Creature Soldier")]
    public void Opal_Avenger_wakes_at_ten_life_or_less(int life, string looks)
    {
        var game = Start();
        var it = Play(game, "Opal Avenger", "{2}{W}");
        Lose(game, 15, P1);
        Assert.Equal("White Enchantment", Looks(game, it));
        Lose(game, 20 - life);
        Assert.Equal(looks, Looks(game, it));
        Gain(game, 20);
        Assert.Equal(looks, Looks(game, it));
    }

    [Fact]
    public void Hidden_Stag_wakes_as_the_opponent_plays_a_land_and_hides_as_you_do()
    {
        var game = Start();
        var it = Play(game, "Hidden Stag", "{1}{G}");
        Put(game, "Forest", P1);
        Landfall(game);
        Assert.Equal("Green Enchantment", Looks(game, it));
        Turn(game, P1);
        Landfall(game, P1);
        Assert.Equal("3/2 Green Creature Beast Elk", Looks(game, it));
        Turn(game, P0);
        Put(game, "Forest");
        Settle(game);
        Assert.Equal("3/2 Green Creature Beast Elk", Looks(game, it));
        Landfall(game);
        Assert.Equal("Green Enchantment", Looks(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mithril_Coat_jumps_onto_a_legendary_creature_at_instant_speed(bool gone)
    {
        var game = Start(new Do("Hero"));
        var mine = Mine(game);
        var hero = Put(game, Legend("Hero"), P0);
        Put(game, Legend("Villain"), P1);
        Turn(game, P1);
        var it = Play(game, "Mithril Coat", "{3}", settle: false);
        ResolveTop(game);
        Assert.Equal("Hero", Offer(game));
        if (gone) game.MoveToZone(hero, Zone.Hand, P0);
        Settle(game);
        Assert.True(Has(game, it, "Indestructible"));
        if (gone)
        {
            Assert.Null(game.State.Object(it).AttachedTo);
            return;
        }
        Assert.Equal((hero, true), (game.State.Object(it).AttachedTo, Has(game, hero, "Indestructible")));
        Smash(game, hero);
        Assert.Equal(Zone.Battlefield, In(game, hero));
        Turn(game, P0);
        Wants(game, "Mine");
        Pay(game, it, "{3}", "equip");
        Assert.Equal((mine, false, true), (game.State.Object(it).AttachedTo, Has(game, hero, "Indestructible"), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Infinite_Reflection_makes_your_creatures_copies_of_the_enchanted_one(bool theirs)
    {
        var game = Start(new Do("Model"));
        var model = Put(game, Body("Model", 4, 3, "Cat", "{3}{R}", "Flying"), theirs ? P1 : P0);
        Count(game, model, "+1/+1", 1);
        var mine = Mine(game);
        var token = Token(game);
        var foe = Foe(game);
        var later = Held(game, "Aether Adept");
        var it = Play(game, "Infinite Reflection", "{5}{U}", settle: false);
        ResolveTop(game);
        Assert.Equal(("2/2", 1), (Is(game, mine), game.State.Stack.Count));
        Settle(game);
        Assert.Equal((model, "5/4 Flying; 4/3 Flying; 1/1; 2/2", "4/3 Red Creature Cat"), (game.State.Object(it).AttachedTo, Is(game, model, mine, token, foe), Looks(game, mine)));
        As(game, later, "{1}{U}{U}");
        Assert.Equal(("4/3 Red Creature Cat", "4/3 Flying", Zone.Battlefield), (Looks(game, later), Is(game, later), In(game, model)));
        var new2 = Token(game);
        var foe2 = Foe(game);
        Assert.Equal("1/1; 2/2", Is(game, new2, foe2));
        Smash(game, it);
        Assert.Equal("4/3 Flying; 4/3 Flying", Is(game, mine, later));
        Assert.Equal("2/2", PT(game, Mine(game, name: "Last")));
    }

    [Fact]
    public void Scathing_Shadelock_is_prepared_each_first_main_phase_and_lends_Venomous_Words()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Scathing Shadelock // Venomous Words", "{4}{B}");
        bool Ready() => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it && x.Alternative == Game.PreparedCopyCast);
        Pool(game, "{B}");
        Assert.Equal(("4/6", false, false), (PT(game, it), Game.IsPrepared(game.State.Object(it)), Ready()));
        Turn(game, P1, Step.Main1);
        Assert.False(Game.IsPrepared(game.State.Object(it)));
        Turn(game, P0, Step.Main1);
        Assert.True(Game.IsPrepared(game.State.Object(it)));
        Half(game, it, "{B}", Game.PreparedCopyCast);
        Assert.Equal(("4/2 Deathtouch", "Mine,Scathing Shadelock // Venomous Words", false), (Is(game, mine), Offer(game), Game.IsPrepared(game.State.Object(it))));
        Pool(game, "{B}");
        game.Emit(new PriorityGiven(P0));
        Assert.False(Ready());
        Go(game, Step.Main2);
        Assert.False(Game.IsPrepared(game.State.Object(it)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grub_Storied_Matriarch_fetches_a_Goblin_as_it_enters_and_as_it_turns_back(bool pays)
    {
        var game = Start(new Do("Gob|Hob"));
        var gob = Grave(game, Body("Gob", type: "Goblin"));
        Grave(game, Body("Ox"));
        Grave(game, Body("Theirs", type: "Goblin"), P1);
        var it = Play(game, "Grub, Storied Matriarch // Grub, Notorious Auntie", "{2}{B}");
        Assert.Equal(("2/1 Menace", Zone.Hand, "Gob"), (Is(game, it), In(game, gob), Offer(game)));
        var hob = Grave(game, Thing("Hob", "{1}", "Kindred", "Instant") with { Subtypes = ["Goblin"] });
        Turn(game, P0);
        Pool(game, pays ? "{R}" : "{B}");
        Go(game, Step.Main1);
        Assert.Equal((pays, Zone.Graveyard), (game.State.Object(it).Transformed, In(game, hob)));
        if (!pays) return;
        Assert.Equal(("2/1 Menace", "2/1 Red Creature Goblin Warrior", 0), (Is(game, it), Looks(game, it), game.P0().Pool.Total));
        Turn(game, P0);
        Pool(game, "{B}");
        Go(game, Step.Main1);
        Assert.Equal((false, Zone.Hand), (game.State.Object(it).Transformed, In(game, hob)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grub_Notorious_Auntie_blights_a_creature_and_sends_a_copy_of_it_along(bool blights)
    {
        var game = Start(new Do("Mine", yes: blights));
        var mine = Mine(game, 3, 3, keywords: "Haste");
        var it = Enter(game, "Grub, Storied Matriarch // Grub, Notorious Auntie");
        game.Emit(new Transformed(it));
        Declare(game, it);
        Assert.Equal(blights ? 1 : 0, Counters(game, mine, "-1/-1"));
        if (!blights)
        {
            Assert.Empty(Tokens(game));
            return;
        }
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("3/3 Haste", true, true, "Mine"), (Is(game, token.Id), token.Tapped, token.Attacking, token.Card.Name));
        Strike(game);
        Assert.Equal("20:15", Lives(game));
        Go(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, mine)));
    }

    [Fact]
    public void Yuna_shields_enchantment_creatures_in_your_turn_and_brings_an_enchantment_back_once()
    {
        var game = Start(new Do("Dream|Charm"));
        var it = Play(game, "Yuna, Hope of Spira", "{3}{G}{W}");
        var dream = Put(game, Body("Dream") with { Types = ["Enchantment", "Creature"] }, P0);
        var mine = Mine(game);
        Assert.Equal(("3/5 Lifelink,Trample,Ward", "2/2 Lifelink,Trample,Ward", "2/2"), (Is(game, it), Is(game, dream), Is(game, mine)));
        Say(game, "", "no", P1);
        var shock = Held(game, "Shock", P1);
        AimOf(game, P1, "Dream");
        As(game, shock, "{R}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, dream));
        Dies(game, dream);
        Grave(game, Trick());
        Grave(game, Thing("Theirs", "{1}", "Enchantment"), P1);
        Turn(game, P1, Step.End);
        Assert.Equal(("3/5", Zone.Graveyard), (Is(game, it), In(game, dream)));
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Battlefield, 1, "Dream"), (In(game, dream), Counters(game, dream, "finality"), Offer(game)));
        Dies(game, dream);
        Assert.Equal(Zone.Exile, In(game, dream));
    }

    [Theory]
    [InlineData("Rune", "Rune")]
    [InlineData("", "Forest")]
    public void Biblioplex_Assistant_puts_up_to_one_spell_card_on_top(string pick, string top)
    {
        var game = Start();
        var rune = Grave(game, Trick(name: "Rune", type: "Instant"));
        Grave(game, Trick(name: "Psalm"));
        Grave(game, Body("Ox"));
        Grave(game, Trick(name: "Theirs"), P1);
        Aim(game, pick);
        var it = Play(game, "Biblioplex Assistant", "{4}");
        Assert.Equal(("2/1 Flying", top, "Psalm,Rune", pick == "" ? 40 : 41), (Is(game, it), TopOf(game, 1), Offer(game), Library(game)));
        Assert.Equal(pick == "" ? Zone.Graveyard : Zone.Library, In(game, rune));
    }

    [Fact]
    public void Sigil_of_Sleep_returns_a_creature_of_the_player_dealt_damage()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var foe = Foe(game);
        var borrowed = Put(game, Body("Borrowed"), P0);
        game.Emit(new ControlChanged(borrowed, P1));
        Play(game, "Sigil of Sleep", "{U}");
        Hit(game, mine, foe, 1);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, mine, foe, borrowed));
        game.Emit(new DamageRemovedFrom(foe));
        Wants(game, "Foe");
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(("Battlefield,Hand,Battlefield", "Borrowed,Foe"), (Zones(game, mine, foe, borrowed), Offer(game)));
        Wants(game, "Borrowed");
        Fight(game, [mine]);
        Assert.Equal((Zone.Hand, 1), (In(game, borrowed), Hand(game)));
        Wants(game, "Mine");
        Hit(game, mine, P0, 1);
        Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Foe", 0)]
    [InlineData("Walker", 0)]
    [InlineData("", 0)]
    public void Barrin_returns_another_creature_or_planeswalker_and_draws_for_one_of_yours(string pick, int drawn)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Walker(game, 3, P1);
        Aim(game, pick);
        Stone(game);
        var it = Play(game, "Barrin, Tolarian Archmage", "{1}{U}{U}");
        Assert.Equal(("Foe,Mine,Walker", pick == "" ? 4 : 3), (Offer(game), game.State.Battlefield.Count(x => x.Card.Name is "Mine" or "Foe" or "Walker" or "Stone")));
        Assert.Equal(pick is "" or "Mine" ? "" : pick, HandOf(game, P1));
        Assert.Equal(pick == "Mine" ? 1 : 0, Hand(game));
        Go(game, Step.End);
        Assert.Equal((drawn == 1 ? 2 : 0, Zone.Battlefield), (Hand(game), In(game, it)));
        Turn(game, P0, Step.End);
        Assert.Equal(drawn == 1 ? 2 : 0, Hand(game));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Aether Adept")]
    public void Aether_Adept_returns_any_creature_to_its_owner(string pick)
    {
        var game = Start(new Do(pick));
        var mine = Mine(game);
        game.Emit(new ControlChanged(mine, P1));
        Stone(game, P1);
        var it = Play(game, "Aether Adept", "{1}{U}{U}");
        Assert.Equal(("Aether Adept,Mine", pick, pick == "Mine" ? Zone.Battlefield : Zone.Hand), (Offer(game), HandOf(game), In(game, it)));
    }

    [Theory]
    [InlineData("Cheap", 1)]
    [InlineData("", 0)]
    public void Primary_Research_raises_a_cheap_permanent_and_draws_when_a_card_left_your_graveyard(string dead, int drawn)
    {
        var game = Start();
        if (dead != "") Grave(game, Thing(dead, "{2}{W}", "Artifact"));
        Grave(game, Thing("Dear", "{2}{W}{W}", "Artifact"));
        Grave(game, "Forest");
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        var it = Play(game, "Primary Research", "{4}{W}");
        Assert.Equal((dead == "" ? 0 : 1, dead == "" ? null : "Cheap"), (On(game, "Cheap"), dead == "" ? null : Offer(game)));
        Go(game, Step.End);
        Assert.Equal(drawn, Hand(game));
        Turn(game, P0, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Heliod_fetches_an_enchantment_and_turned_casts_at_any_time_for_less()
    {
        var game = Start();
        var charm = Grave(game, Thing("Charm", "{1}{W}", "Enchantment"));
        Grave(game, Thing("Deity", "{1}{W}", "Enchantment", "Creature") with { Subtypes = ["God"] });
        Grave(game, Thing("Theirs", "{1}{W}", "Enchantment"), P1);
        var it = Play(game, "Heliod, the Radiant Dawn // Heliod, the Warped Eclipse", "{2}{W}{W}");
        Assert.Equal(("Charm", Zone.Hand, "4/4"), (Offer(game), In(game, charm), PT(game, it)));
        OnlyAsASorcery(game, it, "{3}{U}", "transform");
        Assert.False(Offered(game, it, "{2}", "transform"));
        Assert.True(Offered(game, it, "{3}", "transform"));
        Use(game, it, "transform");
        Assert.Equal((true, "4/6 White Blue Creature Enchantment God Phyrexian", 20), (game.State.Object(it).Transformed, Looks(game, it), Life(game)));
        Turn(game, P1);
        var ox = Held(game, Body("Ox", cost: "{3}{G}"));
        Assert.False(For(game, ox, "{2}{G}"));
        Draws(game, 2, P1);
        Draws(game, 1);
        Assert.False(For(game, ox, "{G}"));
        As(game, ox, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, ox));
        Assert.False(For(game, Held(game, Body("Foe", cost: "{1}{G}"), P1), "{G}", by: P1));
        Turn(game, P0);
        Assert.False(For(game, Held(game, Body("Ox", cost: "{3}{G}")), "{2}{G}"));
    }

    [Fact]
    public void Monk_Class_cheapens_the_second_spell_returns_a_permanent_and_lends_a_card_each_upkeep()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Put(game, "Plains", P1);
        var it = Play(game, "Monk Class", "{W}{U}");
        Assert.True(For(game, Held(game, Trick("{2}{R}", name: "A")), "{1}{R}"));
        OnlyAsASorcery(game, it, "{W}{U}", "level 2");
        Pay(game, it, "{W}{U}", "level 2");
        Assert.Equal(("Foe,Monk Class", Zone.Hand), (Offer(game), In(game, foe)));
        Pay(game, it, "{1}{W}{U}", "level 3");
        var ox = Deck(game, "Ox:3")[0];
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((Zone.Exile, false), (In(game, ox), For(game, ox, "{3}")));
        Spell(game, "{1}");
        Assert.False(For(game, ox, "{1}"));
        As(game, ox, "{2}");
        Assert.Equal(Zone.Battlefield, In(game, ox));
        Assert.False(For(game, Held(game, Trick("{2}{R}", name: "B")), "{1}{R}"));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Foe", 0)]
    [InlineData("", 0)]
    public void Justice_returns_a_nontoken_permanent_and_grows_for_each_of_yours(string pick, int grown)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Token(game, P1);
        Put(game, "Forest");
        Aim(game, pick);
        var it = As(game, "Justice, Vance Astrovik", "{2}{U}");
        Assert.Equal(("Foe,Justice, Vance Astrovik,Mine", $"{2 + grown}/{2 + grown} Flying"), (Offer(game), Is(game, it)));
        Assert.Equal((pick == "Mine" ? "Mine" : "", pick == "Foe" ? "Foe" : ""), (HandOf(game), HandOf(game, P1)));
        game.MoveToZone(Put(game, "Forest"), Zone.Hand);
        Settle(game);
        Assert.Equal($"{2 + grown}/{2 + grown}", PT(game, it));
        game.MoveToZone(Stone(game), Zone.Hand);
        Settle(game);
        Assert.Equal($"{3 + grown}/{3 + grown}", PT(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Chorale_of_the_Void_steals_an_attacker_from_the_defenders_graveyard(bool left)
    {
        var game = Start(new Do("Mine|Dead"));
        var mine = Mine(game);
        Foe(game, 0, 1, "Wall");
        var dead = Grave(game, Body("Dead", 3, 3), P1);
        Grave(game, Body("Own"));
        var it = Play(game, "Chorale of the Void", "{3}{B}");
        Assert.Equal("Mine", Offer(game));
        Assert.Equal("Mine,Dead", Declare(game, mine));
        Assert.Equal(("Dead", P0, true), (Offer(game), Whose(game, dead), Tapped(game, dead)));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
        if (left) game.MoveToZone(Stone(game), Zone.Hand);
        Go(game, Step.End);
        Assert.Equal(left ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        Assert.Equal(Zone.Battlefield, In(game, dead));
    }

    [Fact]
    public void Seluma_raises_an_Angel_when_she_hits_a_player()
    {
        var game = Start();
        var angel = Grave(game, Body("Seraph", type: "Angel"));
        Grave(game, Body("Ox"));
        Grave(game, Thing("Hymn", "{1}", "Kindred", "Sorcery") with { Subtypes = ["Angel"] });
        Grave(game, Body("Theirs", type: "Angel"), P1);
        var it = Play(game, "Seluma, Light of Aysen", "{4}{W}");
        Assert.Equal(("4/4 Flying", Zone.Graveyard), (Is(game, it), In(game, angel)));
        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, "Seraph", 16), (In(game, angel), Offer(game), Life(game, P1)));
    }

    [Fact]
    public void Saprazzan_Bailiff_exiles_relics_and_returns_later_ones_to_their_owners()
    {
        var game = Start();
        ObjectId[] first = [Grave(game, Thing("Gem", "{1}", "Artifact")), Grave(game, Thing("Charm", "{1}", "Enchantment"), P1), Grave(game, Body("Ox"))];
        var it = Play(game, "Saprazzan Bailiff", "{3}{U}{U}");
        Assert.Equal(("Exile,Exile,Graveyard", "2/2"), (Zones(game, first), PT(game, it)));
        ObjectId[] then = [Grave(game, Golem()), Grave(game, Thing("Other", "{1}", "Enchantment"), P1), Grave(game, Trick())];
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(("Hand,Hand,Graveyard", "Exile,Exile,Graveyard", "Golem", "Other"), (Zones(game, then), Zones(game, first), HandOf(game), HandOf(game, P1)));
    }

    [Fact]
    public void Stormchasers_Talent_makes_an_Otter_fetches_a_spell_and_makes_an_Otter_for_each_spell()
    {
        var game = Start(new Do("Rune"));
        var it = Play(game, "Stormchaser's Talent", "{U}");
        Assert.Equal(("1/1 Blue Red Creature Otter", "1/1 Prowess"), (Made(game), Is(game, Tokens(game)[0].Id)));
        var rune = Grave(game, Trick(type: "Instant", name: "Rune"));
        Grave(game, Trick(name: "Psalm"));
        Grave(game, Body("Ox"));
        Spell(game, "{1}", "Sorcery");
        Assert.Single(Tokens(game));
        Pay(game, it, "{3}{U}", "level 2");
        Assert.Equal((Zone.Hand, "Psalm,Rune,Trick"), (In(game, rune), Offer(game)));
        Pay(game, it, "{5}{U}", "level 3");
        Spell(game, "{1}", "Artifact");
        Assert.Single(Tokens(game));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(2, Tokens(game).Count);
        Spell(game, "{1}", "Instant", P1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Toluz_keeps_what_you_discard_and_gives_it_all_back_when_it_dies(bool bounced)
    {
        var game = Start(new Do("Ox"));
        var early = Held(game, Body("Ox"));
        Grave(game, Body("Old"));
        var it = As(game, "Toluz, Clever Conductor", "{W}{U}{B}");
        Assert.Equal(("4/2", Zone.Exile, "Old", "Forest"), (PT(game, it), In(game, early), GraveOf(game), HandOf(game)));
        var two = Junk(game);
        game.Discard(P0, two);
        Settle(game);
        game.Discard(P1, Junk(game, P1, "Theirs"));
        Settle(game);
        Assert.Equal(("Junk,Ox", "Theirs"), (ExileOf(game), GraveOf(game, P1)));
        if (bounced) game.MoveToZone(it, Zone.Hand);
        else Dies(game, it);
        Settle(game);
        Assert.Equal(bounced ? "Exile,Exile" : "Hand,Hand", Zones(game, early, two));
    }

    [Fact]
    public void Corrupted_Zendikon_raises_a_land_that_comes_back_to_its_owners_hand()
    {
        var game = Start(new Do("Forest"));
        var land = Put(game, "Forest");
        var it = As(game, "Corrupted Zendikon", "{1}{B}");
        Assert.Equal(("3/3 Black Creature Land Forest Ooze", "G"), (Looks(game, land), TapsFor(game, land)));
        Dies(game, land);
        Assert.Equal("Hand,Graveyard", Zones(game, land, it));
    }

    [Theory]
    [InlineData(Step.Main1)]
    [InlineData(Step.End)]
    public void Long_Road_Home_returns_the_creature_at_the_next_end_step_with_a_counter(Step step)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 2);
        game.Emit(new ControlChanged(mine, P1));
        Go(game, step);
        Play(game, "Long Road Home", "{1}{W}");
        Assert.Equal(Zone.Exile, In(game, mine));
        if (step == Step.Main1) Go(game, Step.End);
        else
        {
            Settle(game);
            Assert.Equal(Zone.Exile, In(game, mine));
            Turn(game, P1, Step.End);
        }
        Assert.Equal((Zone.Battlefield, P0, 1, "3/3"), (In(game, mine), Whose(game, mine), Counters(game, mine), PT(game, mine)));
    }

    [Fact]
    public void Disa_saves_Lhurgoyf_cards_from_everywhere_but_the_battlefield_and_makes_Tarmogoyfs()
    {
        var game = Start();
        var it = Play(game, "Disa the Restless", "{2}{B}{R}{G}");
        Assert.Equal("5/6", PT(game, it));
        var held = Held(game, "Lhurgoyf");
        game.Discard(P0, held);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, held));
        Dies(game, held);
        Assert.Equal(Zone.Graveyard, In(game, held));
        var other = Held(game, Body("Ox"));
        game.Discard(P0, other);
        var theirs = Held(game, "Urborg Lhurgoyf", P1);
        game.Discard(P1, theirs);
        Settle(game);
        Assert.Equal("Graveyard,Graveyard", Zones(game, other, theirs));
        var deep = Top(game, "Urborg Lhurgoyf");
        game.MoveToZone(deep, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, deep));
        Declare(game, it, Mine(game));
        Strike(game);
        var goyf = Assert.Single(Tokens(game));
        Assert.Equal(("Tarmogoyf", "1/2 Green Creature Lhurgoyf"), (goyf.Card.Name, Looks(game, goyf.Id)));
        Grave(game, Trick(type: "Instant"));
        Assert.Equal("2/3", PT(game, goyf.Id));
    }

    [Fact]
    public void Startled_Awake_mills_thirteen_and_returns_as_a_Nightmare_that_slips_away()
    {
        var game = Start();
        var it = Play(game, "Startled Awake // Persistent Nightmare", "{2}{U}{U}");
        Assert.Equal((27, 13, 0, Zone.Graveyard), (Library(game, P1), Buried(game, P1), Buried(game) - 1, In(game, it)));
        OnlyAsASorcery(game, it, "{3}{U}{U}");
        Pay(game, it, "{3}{U}{U}");
        Assert.Equal((Zone.Battlefield, "1/1 Blue Creature Nightmare"), (In(game, it), Looks(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        var foe = Foe(game);
        Blocks(game, (foe, it));
        Assert.Null(game.State.Object(foe).Blocking);
        Strike(game);
        Assert.Equal((Zone.Hand, 19, false), (In(game, it), Life(game, P1), game.State.Object(it).Transformed));
    }

    [Theory]
    [InlineData("+2/-2", "5/2")]
    [InlineData("-2/+2", "1/6")]
    public void Shaper_Parasite_turned_up_shifts_a_creature_either_way(string way, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 4);
        var it = As(game, "Shaper Parasite", "{3}", "face down");
        Assert.Equal(("2/2", "3/4"), (PT(game, it), PT(game, foe)));
        Words(game, P0, way);
        Unmask(game, it, "{2}{U}");
        Assert.Equal(("2/3", size, 0), (PT(game, it), PT(game, foe), Of(game).Words.Count));
        Turn(game, P1);
        Assert.Equal("3/4", PT(game, foe));
    }

    [Fact]
    public void Me_the_Immortal_gathers_counters_and_keeps_them_through_the_graveyard()
    {
        var game = Start();
        var it = Play(game, "Me, the Immortal", "{2}{G}{U}{R}");
        Words(game, P0, "+1/+1", "menace", "first strike", "vigilance");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/3", Is(game, it));
        for (var i = 0; i < 4; i++) Turn(game, P0, Step.BeginCombat);
        Assert.Equal("4/4 FirstStrike,Menace,Vigilance", Is(game, it));
        Go(game, Step.Main2);
        Dies(game, it);
        Assert.Equal((1, 1), (Counters(game, it), Counters(game, it, "menace")));
        Junk(game);
        Assert.False(For(game, it, "{2}{G}{U}{R}"));
        Junk(game);
        Assert.False(For(game, it, "{1}{G}{U}{R}"));
        As(game, it, "{2}{G}{U}{R}");
        Assert.Equal(("4/4 FirstStrike,Menace,Vigilance", "", "Junk,Junk"), (Is(game, it), HandOf(game), GraveOf(game)));
        game.MoveToZone(it, Zone.Hand);
        As(game, it, "{2}{G}{U}{R}");
        Assert.Equal("3/3", Is(game, it));
    }

    [Fact]
    public void Stalking_Leonin_reveals_the_chosen_player_to_exile_one_of_their_attackers_once()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Stalking Leonin", "{2}{W}");
        var walker = Walker(game);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other"), Foe(game, name: "Home")];
        Turn(game, P1);
        Assert.False(Offered(game, it));
        Declare(game, foes[0], foes[1]);
        Abilities(game, it);
        Pay(game, it);
        Assert.Equal(("Exile,Battlefield,Battlefield", "Foe,Other"), (Zones(game, foes), Offer(game)));
        Assert.False(Offered(game, it));
        var second = Enter(game, "Stalking Leonin");
        Assert.True(Offered(game, second));
        game.Emit(new AttackReselected(foes[1], TargetRef.Of(walker)));
        Assert.False(Offered(game, second));
    }

    [Fact]
    public void Stalking_Leonin_tells_nothing_to_one_who_did_not_choose()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Enter(game, "Stalking Leonin");
        game.Emit(new ControlChanged(it, P1));
        Declare(game, mine);
        Assert.False(Offered(game, it, by: P1));
    }

    [Theory]
    [InlineData(1, 1, true, "")]
    [InlineData(2, 1, false, "")]
    [InlineData(3, 1, false, "Ox")]
    [InlineData(4, 1, false, "Ox")]
    public void Breeches_does_each_thing_once_a_turn_for_attacking_Pirates(int pirates, int treasures, bool blocks, string exiled)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Breeches, Eager Pillager", "{2}{R}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        ObjectId[] crew = [it, .. Enumerable.Range(1, 3).Select(x => Mine(game, name: "Mate" + x, type: "Pirate"))];
        var ox = Deck(game, "Ox:3 Elk:3")[0];
        var foe = Foe(game);
        Declare(game, [.. crew.Take(pirates), Mine(game)]);
        Assert.Equal((treasures, exiled), (On(game, "Treasure"), ExileOf(game)));
        Assert.Equal(blocks ? "Foe" : "", Blocks(game, (foe, it)));
        Strike(game);
        Go(game, Step.Main2);
        if (exiled != "") As(game, ox, "{3}");
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(2, On(game, "Treasure"));
    }

    [Fact]
    public void Breeches_card_may_be_played_this_turn_only()
    {
        var game = Start();
        var it = Enter(game, "Breeches, Eager Pillager");
        var land = Deck(game, "Forest")[0];
        Words(game, P0, "exile the top");
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.True(CanPlayLand(game, land));
        Turn(game, P0);
        Assert.False(CanPlayLand(game, land));
    }

    [Fact]
    public void Parapet_Thrasher_smashes_a_relic_and_lends_a_card_each_once_a_turn()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Parapet Thrasher", "{2}{R}{R}");
        var other = Mine(game, type: "Dragon");
        var ox = Deck(game, "Ox:3 Elk:3")[0];
        ObjectId[] stones = [Stone(game, P1), Stone(game, P1), Stone(game)];
        Words(game, P0, "destroy");
        Fight(game, [it, other]);
        Assert.Equal(("4/3 Flying", "Graveyard,Battlefield,Battlefield", "Stone,Stone", "20:14"), (Is(game, it), Zones(game, stones), Offer(game), Lives(game)));
        Words(game, P0, "exile the top");
        Go(game, Step.Main2);
        Hit(game, other, P1, 1);
        Assert.Equal(("Battlefield", "Ox", "20:13"), (Zones(game, stones[1]), ExileOf(game), Lives(game)));
        Assert.True(For(game, ox, "{3}"));
        Hit(game, other, P1, 1);
        Hit(game, other, P1, 1);
        Assert.Equal(("Battlefield", "Ox", "20:11"), (Zones(game, stones[1]), ExileOf(game), Lives(game)));
        Turn(game, P0);
        Assert.False(For(game, ox, "{3}"));
        Words(game, P0, "destroy");
        Hit(game, Mine(game), P1, 1);
        Hit(game, it, P0, 1);
        Assert.Equal("Battlefield,Battlefield", Zones(game, stones[1], stones[2]));
        Hit(game, it, P1, 1);
        Assert.Equal("Graveyard,Battlefield", Zones(game, stones[1], stones[2]));
    }

    [Fact]
    public void Henrika_does_each_thing_once_and_ends_as_Infernal_Seer()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var it = Play(game, "Henrika Domnathi // Henrika, Infernal Seer", "{2}{B}{B}");
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other")];
        Words(game, P0, "sacrifices");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("1/3 Flying", 1), (Is(game, it), Of(game).Words.Count));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, it, mine, foes[0], foes[1]));
        Words(game, P0, "sacrifices", "transform");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("1:19:20", false), ($"{Hand(game)}:{Lives(game)}", game.State.Object(it).Transformed));
        Assert.Equal(Zone.Battlefield, In(game, foes[1]));
        Of(game).Words.Clear();
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("3/4 Deathtouch,Flying,Lifelink", "1:19:20"), (Is(game, it), $"{Hand(game)}:{Lives(game)}"));
        ObjectId[] others = [Mine(game, keywords: "Flying"), Mine(game, keywords: "Deathtouch Lifelink"), Mine(game), Foe(game, keywords: "Flying")];
        Pay(game, it, "{1}{B}{B}");
        Assert.Equal("4/4; 3/2; 3/2; 2/2; 2/2", string.Join("; ", new[] { it }.Concat(others).Select(x => PT(game, x))));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("3/4", "1:19:20"), (PT(game, it), $"{Hand(game)}:{Lives(game)}"));
    }

    [Fact]
    public void Radhas_Firebrand_sidelines_a_weaker_blocker_and_grows_for_less_with_land_types()
    {
        var game = Start();
        var it = Play(game, "Radha's Firebrand", "{1}{R}");
        ObjectId[] foes = [Foe(game), Foe(game, 3, 3, "Peer"), Foe(game, 1, 1, "Runt")];
        Mine(game, 1, 1);
        Aim(game, "Runt");
        Declare(game, it);
        Assert.Equal("Foe,Runt", Offer(game));
        Assert.Equal("Peer", Blocks(game, (foes[2], it), (foes[1], it)));
        Strike(game);
        var second = Enter(game, "Radha's Firebrand");
        foreach (var land in new[] { "Forest", "Forest", "Island", "Mountain" }) Tire(game, Put(game, land));
        Put(game, "Swamp", P1);
        Pay(game, second, "{2}{R}");
        Assert.Equal("5/3", PT(game, second));
        Assert.False(Offered(game, second, "{5}{R}"));
        Turn(game, P1);
        Assert.Equal(("3/1", true), (PT(game, second), Offered(game, second, "{2}{R}")));
    }

    [Theory]
    [InlineData("Ox:3", "Elk:5", 1, 1)]
    [InlineData("Ox:3", "Forest", 0, 1)]
    [InlineData("Ox:3 Cat:1", "Elk:3 Gnu:2", 1, 2)]
    [InlineData("Ox:3 Cat:1 Cow:4", "Elk:3 Gnu:1 Forest", 0, 3)]
    public void Timesifter_gives_the_next_turn_to_the_dearest_card(string yours, string theirs, int winner, int exiled)
    {
        var game = Start();
        Play(game, "Timesifter", "{5}");
        Turn(game, P1);
        Deck(game, yours);
        Deck(game, theirs, P1);
        Assert.Empty(game.ExtraTurns);
        Go(game, Step.Upkeep);
        Assert.Equal((winner, exiled, exiled), (Assert.Single(game.ExtraTurns).Value, game.P0().Exile.Count, game.P1().Exile.Count));
    }

    [Fact]
    public void Timesifter_gives_nothing_to_one_without_a_card_to_exile()
    {
        var game = Start();
        Enter(game, "Timesifter");
        foreach (var card in game.P1().Library) game.Emit(new ZoneMoved(card, Zone.Library, Zone.Hand, P1));
        Deck(game, "Forest");
        Go(game, Step.Upkeep);
        Assert.Equal((P0, 1, 0), (Assert.Single(game.ExtraTurns), game.P0().Exile.Count, game.P1().Exile.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Old_Growth_Troll_lives_on_in_a_Forest(bool forest)
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Old-Growth Troll", "{G}{G}{G}");
        Assert.Equal("4/4 Trample", Is(game, it));
        Put(game, "Forest", P1);
        Put(game, "Island");
        var land = forest ? Put(game, "Forest") : default;
        Dies(game, it);
        if (!forest)
        {
            Assert.Equal(Zone.Graveyard, In(game, it));
            return;
        }
        Assert.Equal((Zone.Battlefield, land, "Green Enchantment Aura"), (In(game, it), game.State.Object(it).AttachedTo, Looks(game, it)));
        Assert.Equal("GG", Makes(game, land, Color.Green));
        game.Emit(new Untapped(land));
        Tire(game, game.State.Battlefield.Single(x => x.Card.Name == "Island").Id);
        Pay(game, land, "{1}{T}", "create");
        Assert.Equal(("Graveyard,Graveyard", "4/4 Green Creature Troll Warrior"), (Zones(game, land, it), Made(game)));
        var token = Tokens(game)[0].Id;
        Assert.Equal((true, "4/4 Trample"), (Tapped(game, token), Is(game, token)));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Fae_Offering_rewards_a_turn_with_both_kinds_of_spell(bool creature, bool other, int each)
    {
        var game = Start();
        Play(game, "Fae Offering", "{2}{G}");
        Turn(game, P1);
        if (creature) As(game, Body("Ox") with { Keywords = ["Flash"] }, "{1}{G}");
        if (other) Spell(game, "{1}");
        else Spell(game, "{1}", by: P1);
        Go(game, Step.End);
        Assert.Equal((each, each, each, each * 3), (On(game, "Clue"), On(game, "Food"), On(game, "Treasure"), Tokens(game).Count));
    }

    [Fact]
    public void Alex_Wilder_speeds_what_you_cast_from_elsewhere()
    {
        var game = Start();
        var it = Play(game, "Alex Wilder, Runaway", "{1}{R}");
        Assert.Equal("1/3", Is(game, it));
        Mine(game, name: "Shambler", type: "Zombie");
        Settle(game);
        var crawler = Grave(game, "Gravecrawler");
        As(game, crawler, "{B}");
        Assert.Equal("4/1 Haste", Is(game, crawler));
        Turn(game, P1);
        Assert.Equal("2/1", Is(game, crawler));
        Turn(game, P0);
        Dies(game, it);
        Grave(game, Trick());
        Grave(game, Trick());
        Assert.False(For(game, it, "{2}{R}", "with escape"));
        Grave(game, Trick());
        Assert.False(For(game, it, "{1}{R}", "with escape"));
        As(game, it, "{2}{R}", "with escape");
        Assert.Equal(("3/3 Haste", 3, 0), (Is(game, it), game.P0().Exile.Count, Buried(game)));
        var raised = Put(game, Body("Raised"), P0, Zone.Graveyard);
        game.MoveToZone(raised, Zone.Battlefield);
        Settle(game);
        Assert.Equal("2/2", Is(game, raised));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scrapshooter_shoots_a_relic_for_a_gift(bool gift)
    {
        var game = Start(new Do("Stone", yes: gift));
        ObjectId[] stones = [Stone(game), Stone(game, P1)];
        Charm(game, P1);
        Foe(game);
        var it = Play(game, "Scrapshooter", "{1}{G}{G}");
        Assert.Equal(("4/4 Reach", 0, gift ? 1 : 0), (Is(game, it), Hand(game), Hand(game, P1)));
        Assert.Equal((gift ? "Battlefield,Graveyard" : "Battlefield,Battlefield", gift ? "Charm,Stone" : null), (Zones(game, stones), Offer(game)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Discerning_Financier_makes_Treasure_while_behind_on_lands_and_gives_it_away_for_a_card(int lands, int treasures)
    {
        var game = Start(new Do("Treasure"));
        var it = Play(game, "Discerning Financier", "{2}{W}");
        Put(game, "Forest");
        Lands(game, "Plains", lands, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, On(game, "Treasure"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((treasures, "2/3"), (On(game, "Treasure"), PT(game, it)));
        if (treasures == 0) return;
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList()) Tire(game, land.Id);
        var treasure = Tokens(game)[0].Id;
        Tire(game, treasure);
        Pay(game, it, "{2}{W}");
        Assert.Equal((P1, 1, 0), (Whose(game, treasure), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, 1, 0, 1)]
    [InlineData(2, 1, 1, 1)]
    [InlineData(1, 2, 0, 2)]
    public void Keeper_of_the_Accord_catches_up_at_the_opponents_end_step(int creatures, int lands, int soldiers, int yours)
    {
        var game = Start(new Do("Plains"));
        var it = Play(game, "Keeper of the Accord", "{3}{W}");
        Put(game, "Plains");
        var found = Deck(game, "Forest Plains Ox:2")[1];
        for (var i = 0; i < creatures; i++) Foe(game);
        Lands(game, "Plains", lands, P1);
        Go(game, Step.End);
        Assert.Equal(("3/4", 0, 1), (PT(game, it), Tokens(game).Count, On(game, "Plains")));
        Turn(game, P1, Step.End);
        Assert.Equal((soldiers, yours), (Tokens(game).Count, On(game, "Plains")));
        if (soldiers == 1) Assert.Equal("1/1 White Creature Soldier", Made(game));
        if (yours == 2) Assert.Equal((Zone.Battlefield, true), (In(game, found), Tapped(game, found)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nalia_rallies_a_full_party_and_casts_it_from_your_library(bool full)
    {
        var game = Start();
        var it = Play(game, "Nalia de'Arnise", "{1}{W}{B}");
        var ox = Top(game, Body("Ox", cost: "{1}"));
        Assert.False(For(game, ox, "{1}"));
        var cleric = Top(game, Body("Priest", type: "Cleric", cost: "{1}"));
        Settle(game);
        Assert.Equal((true, false), (game.State.Object(cleric).IsKnownTo(P0), game.State.Object(cleric).IsKnownTo(P1)));
        As(game, cleric, "{1}");
        var fighter = Mine(game, type: "Warrior");
        if (full) Mine(game, name: "Mage", type: "Wizard");
        var bystander = Mine(game, name: "Cow");
        var foe = Foe(game, type: "Wizard");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/3; 2/2", Is(game, it, fighter));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(full ? "4/4 Deathtouch; 3/3 Deathtouch; 3/3 Deathtouch; 3/3 Deathtouch; 2/2" : "3/3; 2/2; 2/2; 2/2; 2/2", Is(game, it, cleric, fighter, bystander, foe));
        Turn(game, P1);
        Assert.Equal(full ? "4/4; 3/3" : "3/3; 2/2", Is(game, it, fighter));
    }

    [Theory]
    [InlineData(0, 2, 1, 4)]
    [InlineData(1, 1, 0, 13)]
    public void Scourge_of_the_Throne_attacks_twice_while_the_throne_is_theirs(int ahead, int combats, int counters, int life)
    {
        var game = Start();
        Gain(game, ahead);
        var mine = Mine(game);
        var it = Play(game, "Scourge of the Throne", "{4}{R}{R}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Assert.Equal(combats, Plays(game, P0, [it, mine]));
        Assert.Equal((counters, life), (Counters(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, 2, 17)]
    [InlineData(2, 1, 20)]
    public void Burning_Eye_Zubera_avenges_four_damage(int first, int second, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Burning-Eye Zubera", "{2}{R}{R}");
        Assert.Equal("3/3", PT(game, it));
        Count(game, it, "+1/+1", 4);
        Hit(game, Foe(game), it, first);
        Hit(game, Foe(game), it, second);
        Dies(game, it);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(3, 7)]
    [InlineData(7, 7)]
    [InlineData(12, 12)]
    public void Elderscale_Wurm_lifts_you_to_seven_and_keeps_you_there_from_damage(int before, int after)
    {
        var game = Start();
        Lose(game, 20 - before);
        var it = Play(game, "Elderscale Wurm", "{4}{G}{G}{G}");
        Assert.Equal((after, "7/7 Trample"), (Life(game), Is(game, it)));
        Hit(game, Foe(game), P0, 9);
        Assert.Equal(7, Life(game));
        Lose(game, 2);
        Assert.Equal(5, Life(game));
        Hit(game, Foe(game), P0, 2);
        Assert.Equal(3, Life(game));
    }

    [Theory]
    [InlineData(5, true, true)]
    [InlineData(5, false, false)]
    [InlineData(6, true, false)]
    public void Arguels_Blood_Fast_may_turn_at_five_life_and_the_Temple_feeds_on_creatures(int life, bool wants, bool turned)
    {
        var game = Start(new Do("Mine", yes: wants));
        var it = Play(game, "Arguel's Blood Fast // Temple of Aclazotz", "{1}{B}");
        Pay(game, it, "{1}{B}");
        Assert.Equal((1, 18), (Hand(game), Life(game)));
        Lose(game, 18 - life);
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Object(it).Transformed);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(turned, game.State.Object(it).Transformed);
        if (!turned) return;
        Go(game, Step.Main1);
        Assert.Equal(("Colorless Land", "B"), (Looks(game, it), TapsFor(game, it)));
        var mine = Mine(game, 2, 4);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((10, Zone.Graveyard), (Life(game), In(game, mine)));
    }

    [Fact]
    public void Sothera_exiles_their_creature_for_each_of_yours_and_then_gives_you_one()
    {
        var game = Start(null, new Do("Foe"));
        var it = Play(game, "Sothera, the Supervoid", "{2}{B}{B}");
        ObjectId[] foes = [Foe(game, 3, 3), Foe(game, name: "Other")];
        var mine = Mine(game);
        Dies(game, foes[1]);
        Assert.Equal("Battlefield,Graveyard", Zones(game, foes));
        Foe(game, name: "Third");
        Dies(game, mine);
        Assert.Equal((Zone.Exile, "Third"), (In(game, foes[0]), Alive(game, P1)));
        var second = Mine(game);
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        game.MoveToZone(second, Zone.Exile);
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, P0, 2, "5/5"), (In(game, it), In(game, foes[0]), Whose(game, foes[0]), Counters(game, foes[0]), PT(game, foes[0])));
    }

    [Fact]
    public void Tatsunari_calls_Keimi_once_and_both_ride_past_the_earthbound()
    {
        var game = Start(new Do("Keimi"));
        var it = Play(game, "Tatsunari, Toad Rider", "{2}{B}");
        Spell(game, "{1}", "Artifact");
        Assert.Empty(Tokens(game));
        As(game, Thing("Charm", "{1}", "Enchantment"), "{1}", settle: false);
        Settle(game);
        var keimi = Assert.Single(Tokens(game));
        Assert.Equal(("Keimi", "3/3 Black Green Creature Frog", true, "20:20"), (keimi.Card.Name, Looks(game, keimi.Id), Now(game, keimi.Id).Supertypes.Contains("Legendary"), Lives(game)));
        As(game, Thing("Charm", "{1}", "Enchantment"), "{1}");
        Assert.Equal((1, "21:19"), (Tokens(game).Count, Lives(game)));
        Assert.False(Offered(game, it, "{1}{R}"));
        Assert.True(Offered(game, it, "{1}{U}"));
        Assert.True(Offered(game, it, "{1}{G}"));
        Use(game, it);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Bird", keywords: "Flying"), Foe(game, name: "Spider", keywords: "Reach")];
        var mine = Mine(game);
        Declare(game, it, keimi.Id, mine);
        Assert.Equal("Bird,Spider", Blocks(game, (foes[0], it), (foes[1], it), (foes[2], keimi.Id)));
        Assert.Equal("Foe,Bird,Spider", Blocks(game, (foes[0], mine), (foes[1], it), (foes[2], keimi.Id)));
    }

    [Theory]
    [InlineData(3, 21)]
    [InlineData(4, 20)]
    public void Sheltered_Valley_heals_while_you_have_few_lands(int lands, int life)
    {
        var game = Start();
        var first = Enter(game, "Sheltered Valley");
        var it = PlayLand(game, "Sheltered Valley");
        Assert.Equal(("Graveyard,Battlefield", "C"), (Zones(game, first, it), TapsFor(game, it)));
        Lands(game, "Forest", lands - 1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("Wolf", "2/2")]
    [InlineData("Werewolf", "2/2")]
    [InlineData("Bear", "1/1")]
    public void Packsong_Pup_grows_beside_another_Wolf(string type, string size)
    {
        var game = Start();
        var it = Play(game, "Packsong Pup", "{1}{G}");
        Foe(game, type: "Wolf");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("1/1", PT(game, it));
        Mine(game, type: type);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("1/1", PT(game, it));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(size, PT(game, it));
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(size == "2/2" ? 23 : 22, Life(game));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    [InlineData(2, false)]
    public void Might_Makes_Right_borrows_a_creature_while_yours_is_the_strongest(int power, bool takes)
    {
        var game = Start(new Do("Foe"));
        Mine(game, power, 1);
        var foe = Foe(game, 3, 3);
        Foe(game, 1, 1, "Runt");
        Play(game, "Might Makes Right", "{5}{R}");
        Tire(game, foe);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(P1, Whose(game, foe));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((takes ? P0 : P1, !takes, takes ? "3/3 Haste" : "3/3"), (Whose(game, foe), Tapped(game, foe), Is(game, foe)));
        if (!takes) return;
        Assert.Equal("Foe,Runt", Offer(game));
        Assert.Equal("Foe", Declare(game, foe));
        Turn(game, P1);
        Assert.Equal((P1, "3/3"), (Whose(game, foe), Is(game, foe)));
    }

    [Fact]
    public void Might_Makes_Right_looks_again_as_it_resolves()
    {
        var game = Start();
        Mine(game, 4, 4);
        var foe = Foe(game, 3, 3);
        Enter(game, "Might Makes Right");
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Before(game, () => game.Emit(new CountersChanged(foe, "+1/+1", 1)));
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Valakut_Exploration_lends_cards_and_burns_for_what_is_left()
    {
        var game = Start();
        var it = Play(game, "Valakut Exploration", "{2}{R}");
        var cards = Deck(game, "Ox:3 Elk:1 Gnu:1 Cat:1 Cow:1");
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0);
        for (var i = 0; i < 3; i++)
        {
            Tire(game, Put(game, "Forest"));
            Settle(game);
        }
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal("Exile,Exile,Exile,Library,Library", Zones(game, cards));
        As(game, cards[0], "{3}");
        Turn(game, P1, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0);
        Assert.True(For(game, cards[1], "{1}"));
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Library,Library", "20:18"), (Zones(game, cards), Lives(game)));
        Put(game, "Forest");
        Settle(game);
        Dies(game, it);
        Turn(game, P0, Step.Main1);
        Assert.True(For(game, cards[3], "{1}"));
        Go(game, Step.End);
        Assert.Equal((Zone.Exile, "20:18"), (In(game, cards[3]), Lives(game)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(6)]
    public void Tersa_Lightshatter_lends_a_random_card_of_a_full_graveyard(int count)
    {
        var game = Start();
        for (var i = 0; i < count - 2; i++) Grave(game, Trick("{1}", "Instant"));
        Junk(game);
        Junk(game);
        Junk(game, name: "Kept");
        Aim(game, "Junk+Junk");
        var it = Play(game, "Tersa Lightshatter", "{2}{R}");
        Assert.Equal(("3/3 Haste", "Forest,Forest,Kept", count), (Is(game, it), HandOf(game), Buried(game)));
        Declare(game, it);
        Assert.Equal((count == 7 ? 1 : 0, 6), (game.P0().Exile.Count, Buried(game)));
        if (count == 6) return;
        Strike(game);
        Go(game, Step.Main2);
        var card = game.P0().Exile[0];
        Assert.True(For(game, card, "{1}"));
        Turn(game, P0);
        Assert.False(For(game, card, "{1}"));
    }

    [Fact]
    public void Quicksilver_Fountain_drowns_land_after_land_and_dries_up_when_all_are_Islands()
    {
        var game = Start(null, new Do("Plains"));
        Play(game, "Quicksilver Fountain", "{3}");
        var forest = Put(game, "Forest");
        var island = Put(game, "Island");
        ObjectId[] plains = [Put(game, "Plains", P1), Put(game, "Mountain", P1)];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0), (Counters(game, plains[0], "flood"), Counters(game, forest, "flood")));
        Assert.Equal(("Colorless Land Island", "U", "R"), (Looks(game, plains[0]), TapsFor(game, plains[0]), TapsFor(game, plains[1])));
        Go(game, Step.End);
        Assert.Equal(1, Counters(game, plains[0], "flood"));
        Turn(game, P0, Step.Upkeep, Step.End);
        Assert.Equal((1, 0, 1), (Counters(game, forest, "flood"), Counters(game, island, "flood"), Counters(game, plains[0], "flood")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, "U"), (Counters(game, plains[1], "flood"), TapsFor(game, plains[1])));
        Go(game, Step.End);
        Assert.Equal(("0,0,0", "G", "W", "R"), (Counted(game, "flood", forest, plains[0], plains[1]), TapsFor(game, forest), TapsFor(game, plains[0]), TapsFor(game, plains[1])));
    }

    [Fact]
    public void Quicksilver_Fountain_gone_leaves_what_it_drowned_an_Island()
    {
        var game = Start(new Do("Forest"));
        var it = Enter(game, "Quicksilver Fountain");
        var forest = Put(game, "Forest");
        Turn(game, P0, Step.Upkeep);
        Dies(game, it);
        Assert.Equal("U", TapsFor(game, forest));
        Count(game, forest, "flood", -1);
        Assert.Equal("G", TapsFor(game, forest));
    }

    [Theory]
    [InlineData(5, 7)]
    [InlineData(0, 7)]
    [InlineData(7, 7)]
    [InlineData(8, 8)]
    public void Kozilek_refills_your_hand_as_it_is_cast(int cards, int after)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Junk(game);
        var it = As(game, "Kozilek, the Great Distortion", "{10}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal((Zone.Stack, cards), (In(game, it), Hand(game)));
        if (cards < 7) ResolveTop(game);
        Assert.Equal((Zone.Stack, after), (In(game, it), Hand(game)));
        Settle(game);
        Assert.Equal("12/12 Menace", Is(game, it));
    }

    [Theory]
    [InlineData("{3}", true)]
    [InlineData("{2}", false)]
    public void Kozilek_counters_a_spell_for_a_card_of_the_same_mana_value(string cost, bool counters)
    {
        var game = Start();
        var it = Enter(game, "Kozilek, the Great Distortion");
        var card = Held(game, Trick("{2}{U}"));
        Junk(game, name: "Spare");
        var spell = Spell(game, cost, by: P1, settle: false);
        Assert.Equal(counters, Offered(game, it));
        if (!counters) return;
        Pay(game, it);
        Assert.Equal("Graveyard,Graveyard", Zones(game, card, spell));
        Assert.Equal((1, "Spare"), (game.Log.OfType<Countered>().Count(), HandOf(game)));
    }

    [Theory]
    [InlineData(2, 0, "22:19", 0)]
    [InlineData(2, 1, "21:19", 1)]
    [InlineData(0, 1, "19:20", 0)]
    public void Lunar_Convocation_looks_at_life_gained_and_lost(int gained, int lost, string lives, int bats)
    {
        var game = Start();
        var it = Play(game, "Lunar Convocation", "{W}{B}");
        Gain(game, 3, P1);
        Lose(game, 3, P1);
        if (gained > 0) Gain(game, gained);
        if (lost > 0) Lose(game, lost);
        Go(game, Step.End);
        Assert.Equal((lives, bats), (Lives(game), Tokens(game).Count));
        foreach (var bat in Tokens(game)) Assert.Equal(("1/1 Black Creature Bat", "1/1 Flying"), (Looks(game, bat.Id), Is(game, bat.Id)));
        Pay(game, it, "{1}{B}");
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.End);
        Assert.Equal(bats, Tokens(game).Count);
    }

    [Fact]
    public void Clockwork_Avian_winds_down_in_combat_and_is_wound_up_in_your_upkeep()
    {
        var game = Start();
        var it = Play(game, "Clockwork Avian", "{5}");
        Assert.Equal(("4/4 Flying", 4), (Is(game, it), Counters(game, it, "+1/+0")));
        Fight(game, [it]);
        Assert.Equal((3, 16), (Counters(game, it, "+1/+0"), Life(game, P1)));
        Turn(game, P0);
        Fight(game, [Mine(game)]);
        Assert.Equal(3, Counters(game, it, "+1/+0"));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        var foe = Foe(game, keywords: "Flying");
        Fight(game, [foe], (it, foe));
        Assert.Equal((2, "2/4 Flying"), (Counters(game, it, "+1/+0"), Is(game, it)));
        Go(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{1}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, it, "{4}{T}", x: true);
        Assert.Equal((4, true), (Counters(game, it, "+1/+0"), Tapped(game, it)));
        Go(game, Step.Main1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brimaz_Blight_of_Oreskos_incubates_and_proliferates_when_a_Phyrexian_died(bool yours)
    {
        var game = Start();
        var it = Play(game, "Brimaz, Blight of Oreskos", "{2}{W}{B}");
        Assert.Equal((0, "3/4"), (Tokens(game).Count, PT(game, it)));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Empty(Tokens(game));
        As(game, Golem(), "{2}");
        var eggs = Tokens(game).Select(x => x.Id).ToList();
        Assert.Equal(("2", "Colorless Artifact Incubator"), (Counted(game, "+1/+1", [.. eggs]), Looks(game, eggs[0])));
        var mite = As(game, Body("Mite", type: "Phyrexian", cost: "{3}{B}"), "{3}{B}");
        eggs = [.. Tokens(game).Select(x => x.Id)];
        Assert.Equal("2,4", Counted(game, "+1/+1", [.. eggs]));
        Pay(game, eggs[0], "{2}");
        Assert.Equal("2/2 Colorless Artifact Creature Phyrexian", Looks(game, eggs[0]));
        Turn(game, P1);
        Dies(game, yours ? mite : Foe(game, type: "Phyrexian"));
        Dies(game, Mine(game));
        Go(game, Step.End);
        Assert.Equal(yours ? "3,5" : "2,4", Counted(game, "+1/+1", [.. eggs]));
    }

    [Fact]
    public void Human_Torch_flames_on_after_a_noncreature_spell_and_may_pay_as_he_attacks()
    {
        var game = Start();
        var it = Play(game, "Human Torch", "{3}{R}");
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}", by: P1);
        Go(game, Step.BeginCombat);
        Assert.Equal("3/2", Is(game, it));
        Spell(game, "{1}");
        Go(game, Step.BeginCombat);
        Assert.Equal("3/2 DoubleStrike,Flying,Haste", Is(game, it));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("3/2", Is(game, it));
        foreach (var land in new[] { "Mountain", "Forest", "Plains", "Island" }) Put(game, land);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(4, game.State.Battlefield.Count(x => x.Tapped && x.Id != it));
        Strike(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Thing_clobbers_after_a_noncreature_spell_and_doubles_counters(bool pays)
    {
        var game = Start(new Do("The Thing|Mine"));
        var it = Play(game, "The Thing", "{5}{G}");
        Assert.Equal("5/5 Trample", Is(game, it));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "shield", 2);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Go(game, Step.BeginCombat);
        Assert.Equal(0, Counters(game, it));
        Spell(game, "{1}");
        Turn(game, P1, Step.BeginCombat);
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(0, Counters(game, it));
        Spell(game, "{1}");
        Go(game, Step.BeginCombat);
        Assert.Equal((4, "9/9"), (Counters(game, it), PT(game, it)));
        Pool(game, pays ? "{R}{G}{W}{U}" : "{R}{G}{W}{W}");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(pays ? (8, 2, 4, 1) : (4, 1, 2, 1), (Counters(game, it), Counters(game, mine), Counters(game, mine, "shield"), Counters(game, foe)));
    }

    [Theory]
    [InlineData("", "", 40)]
    [InlineData("Creature", "", 40)]
    [InlineData("Instant", "Rune", 39)]
    [InlineData("Instant Instant", "Rune", 39)]
    [InlineData("Instant Artifact", "Gem,Rune", 38)]
    [InlineData("Enchantment", "", 40)]
    public void Hurkyl_finds_a_card_for_each_type_of_noncreature_spell_cast(string cast, string found, int library)
    {
        var game = Start();
        var it = Play(game, "Hurkyl, Master Wizard", "{1}{U}{U}");
        foreach (var type in cast.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (type == "Creature") As(game, Body("Ox"), "{1}{G}");
            else Spell(game, "{1}", type);
        Deck(game, "Forest Rune:1:Instant Gem:1:Artifact Rune:1:Instant Psalm:1:Sorcery Deep:1:Instant");
        Turn(game, P1, Step.End);
        Assert.Equal(("", "2/4"), (HandOf(game), PT(game, it)));
        foreach (var type in cast.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (type == "Creature") As(game, Body("Ox") with { Keywords = ["Flash"] }, "{1}{G}");
        Turn(game, P0);
        foreach (var type in cast.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (type == "Creature") As(game, Body("Ox"), "{1}{G}");
            else Spell(game, "{1}", type);
        Go(game, Step.End);
        Assert.Equal((found, library + 6), (HandOf(game), Library(game)));
        Assert.Equal(cast is "" or "Creature" ? "Forest" : "Deep", TopOf(game, 1));
    }

    [Theory]
    [InlineData(false, "3/3")]
    [InlineData(true, "2/2")]
    public void Prairie_Dog_grows_in_a_quiet_turn_and_faster_for_mana(bool cast, string size)
    {
        var game = Start();
        var it = Enter(game, "Prairie Dog");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        if (cast) Spell(game, "{1}");
        else
        {
            Mine(game, name: "Shambler", type: "Zombie");
            As(game, Grave(game, "Gravecrawler"), "{B}");
            Spell(game, "{1}", by: P1);
        }
        Go(game, Step.End);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Pay(game, it, "{4}{W}");
        Wants(game, "Prairie Dog");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(cast ? "4/4" : "5/5", PT(game, it));
        Turn(game, P0, Step.End);
        Assert.Equal(cast ? "5/5" : "6/6", PT(game, it));
    }

    [Fact]
    public void Prairie_Dog_is_cast_from_the_hand_itself()
    {
        var game = Start();
        var it = Play(game, "Prairie Dog", "{1}{W}");
        Go(game, Step.End);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Archmage_Ascension_learns_by_drawing_two_and_then_finds_any_card()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Archmage Ascension", "{2}{U}");
        Draws(game, 1);
        Draws(game, 3, P1);
        Go(game, Step.End);
        Assert.Equal(0, Counters(game, it, "quest"));
        Turn(game, P1);
        Draws(game, 2);
        Go(game, Step.End);
        Assert.Equal(1, Counters(game, it, "quest"));
        Count(game, it, "quest", 4);
        Deck(game, "Forest Forest Forest Ox:3 Elk:3");
        Draws(game, 1);
        Assert.DoesNotContain("Ox", HandOf(game));
        Count(game, it, "quest", 1);
        Draws(game, 1);
        Assert.Contains("Ox", HandOf(game));
        Wants(game, "Ox", yes: false);
        Turn(game, P0);
        Draws(game, 2);
        Go(game, Step.End);
        Assert.Equal(6, Counters(game, it, "quest"));
    }

    [Theory]
    [InlineData(3, 0, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(2, 0, 0)]
    public void The_Book_of_Exalted_Deeds_makes_an_Angel_for_three_life(int first, int second, int angels)
    {
        var game = Start();
        Play(game, "The Book of Exalted Deeds", "{W}{W}{W}");
        Gain(game, first);
        if (second > 0) Gain(game, second);
        Lose(game, 5);
        Gain(game, 5, P1);
        Go(game, Step.End);
        Assert.Equal(angels, Tokens(game).Count);
        foreach (var angel in Tokens(game)) Assert.Equal(("3/3 White Creature Angel", "3/3 Flying"), (Looks(game, angel.Id), Is(game, angel.Id)));
    }

    [Fact]
    public void The_Book_of_Exalted_Deeds_lets_an_Angel_keep_you_in_the_game()
    {
        var game = Start(new Do("Seraph"));
        var it = Enter(game, "The Book of Exalted Deeds");
        Mine(game);
        var angel = Mine(game, 4, 4, "Seraph", "Angel");
        OnlyAsASorcery(game, it, "{W}{W}{W}", "enlightened");
        Pay(game, it, "{W}{W}{W}{T}", "enlightened");
        Assert.Equal((Zone.Exile, 1, "Seraph"), (In(game, it), Counters(game, angel, "enlightened"), Offer(game)));
        Lose(game, 25);
        Assert.Equal((-5, false), (Life(game), game.State.Over));
        Put(game, "Chance Encounter", P1);
        Count(game, game.State.Battlefield.Single(x => x.Controller == P1).Id, "luck", 10);
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Dies(game, angel);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Sorin_of_House_Markov_ignites_after_three_life_gained(int life, bool turned)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Sorin of House Markov // Sorin, Ravenous Neonate", "{1}{B}");
        Assert.Equal("1/4 Extort,Lifelink", Is(game, it));
        Pool(game, "{1}{W}");
        game.Emit(new PriorityGiven(P0));
        Gain(game, life);
        Go(game, Step.Main1);
        Assert.False(game.State.Object(it).Transformed);
        Go(game, Step.Main2);
        Assert.Equal(turned, game.State.Object(it).Transformed);
        if (!turned) return;
        Assert.Equal((Zone.Battlefield, 3), (In(game, it), Loyalty(game, it)));
        Pay(game, it, "", "damage equal");
        Assert.Equal(("23:17", 2), (Lives(game), Loyalty(game, it)));
        Assert.False(Offered(game, it, "", "food"));
        Turn(game, P0);
        Pay(game, it, "", "food");
        Assert.Equal((1, 4), (On(game, "Food"), Loyalty(game, it)));
        Assert.False(Offered(game, it, "", "control"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sorin_Ravenous_Neonate_extorts_and_turns_a_creature_into_his_Vampire(bool white)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{1}{W}");
        var it = Enter(game, "Sorin of House Markov // Sorin, Ravenous Neonate");
        Say(game, "extort", "yes");
        As(game, Held(game, Trick("{1}")), "{1}{B}", left: 1);
        Assert.Equal("21:19", Lives(game));
        Gain(game, 3);
        Go(game, Step.Main2);
        Count(game, it, "loyalty", 4);
        if (white) Charm(game);
        Pay(game, it, "", "control");
        Assert.Equal((P0, "2/2 White Creature Bear Vampire", white ? 1 : 0, 1), (Whose(game, foe), Looks(game, foe), Counters(game, foe, "lifelink"), Loyalty(game, it)));
        Turn(game, P0);
        As(game, Held(game, Trick("{1}")), "{1}{B}", left: 1);
        Assert.Equal("25:18", Lives(game));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 0, 0)]
    public void The_Book_of_Vile_Darkness_makes_a_Zombie_for_two_life_lost(int first, int second, int zombies)
    {
        var game = Start();
        Play(game, "The Book of Vile Darkness", "{B}{B}{B}");
        Gain(game, 4);
        Lose(game, first);
        if (second > 0) Hit(game, Foe(game), P0, second);
        Lose(game, 3, P1);
        Turn(game, P1, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        Lose(game, first);
        if (second > 0) Hit(game, Foe(game), P0, second);
        Lose(game, 3, P1);
        Go(game, Step.End);
        Assert.Equal(zombies == 1 ? "2/2 Black Creature Zombie" : "", Made(game));
    }

    [Fact]
    public void The_Book_of_Vile_Darkness_with_hand_and_eye_raises_Vecna()
    {
        var game = Start();
        ObjectId[] parts = [Enter(game, "The Book of Vile Darkness"), Put(game, "Hand of Vecna")];
        Assert.False(Offered(game, parts[0]));
        var eye = Put(game, "Eye of Vecna");
        Settle(game);
        Assert.Equal(18, Life(game));
        Pay(game, parts[0], "{T}");
        var (hand, life) = (Hand(game), Life(game));
        Assert.Equal(16, life);
        var vecna = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Exile,Exile,Exile", "Vecna", "8/8 Black Creature God Zombie", "8/8 Indestructible", true),
            (Zones(game, parts[0], parts[1], eye), game.State.Object(vecna).Card.Name, Looks(game, vecna), Is(game, vecna), Now(game, vecna).Supertypes.Contains("Legendary")));
        Turn(game, P0);
        Pool(game, "{2}");
        Go(game, Step.Upkeep);
        Assert.Equal((hand + 1, life - 2), (Hand(game), Life(game)));
        Go(game, Step.BeginCombat);
        Assert.Equal($"{9 + hand}/{9 + hand}", PT(game, vecna));
        Go(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Havengul_Laboratory_opens_after_three_Clues_and_closes_when_its_creature_leaves(int clues, bool opens)
    {
        var game = Start(new Do("Ox"));
        var it = PlayLand(game, "Havengul Laboratory // Havengul Mystery");
        var ox = Grave(game, Body("Ox"));
        Assert.Equal("C", TapsFor(game, it));
        for (var i = 0; i < 3; i++)
        {
            Assert.False(Offered(game, it, "{3}", "investigate"));
            Assert.True(Offered(game, it, "{4}", "investigate"));
            game.Take(Abilities(game, it).Single(x => x.Text.Contains("investigate", StringComparison.OrdinalIgnoreCase)), P0);
            Settle(game);
            Assert.Equal((i + 1, true), (On(game, "Clue"), Tapped(game, it)));
            game.Emit(new Untapped(it));
        }
        Tire(game, it);
        foreach (var clue in Tokens(game).Take(clues).ToList()) Pay(game, clue.Id, "{2}", "draw");
        game.MoveToZone(Stone(game), Zone.Graveyard);
        Go(game, Step.End);
        Assert.Equal((opens, opens ? Zone.Battlefield : Zone.Graveyard, clues), (game.State.Object(it).Transformed, In(game, ox), Hand(game)));
        if (!opens) return;
        game.Emit(new Untapped(it));
        Assert.Equal("B", TapsFor(game, it));
        Dies(game, Mine(game));
        Assert.True(game.State.Object(it).Transformed);
        Assert.Equal(("B", 19), (Makes(game, it, Color.Black), Life(game)));
        game.MoveToZone(ox, Zone.Hand);
        Settle(game);
        Assert.False(game.State.Object(it).Transformed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Ozolith_keeps_the_counters_of_what_leaves_and_may_pass_them_on(bool moves)
    {
        var game = Start(new Do("Heir", yes: moves));
        var it = Play(game, "The Ozolith", "{1}");
        ObjectId[] mine = [Mine(game), Mine(game, name: "Heir"), Foe(game)];
        foreach (var x in mine) Count(game, x, "+1/+1", 2);
        Count(game, mine[0], "flying", 1);
        game.MoveToZone(mine[0], Zone.Hand);
        Settle(game);
        Dies(game, mine[2]);
        Assert.Equal((2, 1), (Counters(game, it), Counters(game, it, "flying")));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(2, Counters(game, it));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(moves ? (0, 0, "6/6 Flying") : (2, 1, "4/4"), (Counters(game, it), Counters(game, it, "flying"), Is(game, mine[1])));
    }

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    public void Chance_Encounter_counts_won_flips_and_wins_with_ten(int before, bool wins)
    {
        var game = Start();
        var it = Play(game, "Chance Encounter", "{2}{R}{R}");
        ObjectId[] swindlers = [Enter(game, "Tavern Swindler"), Enter(game, "Tavern Swindler")];
        Count(game, it, "luck", before);
        Toss(game, false);
        Use(game, swindlers[0]);
        Assert.Equal(before, Counters(game, it, "luck"));
        Toss(game, true);
        Use(game, swindlers[1]);
        Assert.Equal((before + 1, 20), (Counters(game, it, "luck"), Life(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((wins, wins ? P0 : (PlayerId?)null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Risona_hardens_when_she_hits_and_softens_when_you_are_hit()
    {
        var game = Start();
        var it = Play(game, "Risona, Asari Commander", "{1}{R}{W}");
        Assert.Equal("3/3 Haste", Is(game, it));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Counters(game, it, "indestructible"));
        Fight(game, [it]);
        Hit(game, it, P1, 1);
        Assert.Equal((1, "3/3 Haste,Indestructible"), (Counters(game, it, "indestructible"), Is(game, it)));
        Hit(game, Foe(game), P0, 1, combat: false);
        Assert.Equal(1, Counters(game, it, "indestructible"));
        Hit(game, Foe(game), P0, 1);
        Assert.Equal((0, "3/3 Haste"), (Counters(game, it, "indestructible"), Is(game, it)));
    }

    [Fact]
    public void MBaku_crowns_an_opponent_and_rouses_whoever_attacks_the_throne()
    {
        var game = Start();
        var it = Play(game, "M'Baku, Jabari Chieftain", "{1}{G}{G}");
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("2/2", Is(game, mine));
        Strike(game);
        Assert.Null(game.State.Monarch);
        Go(game, Step.End);
        Assert.Equal((P1, "4/3"), (game.State.Monarch, PT(game, it)));
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal("3/3 Trample; 4/3", Is(game, mine, it));
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        game.Emit(new BecameMonarch(P0));
        Declare(game, mine);
        Assert.Equal("2/2", Is(game, mine));
        Turn(game, P0, Step.End);
        Assert.Equal(P0, game.State.Monarch);
    }

    [Fact]
    public void Pollywog_Symbiote_cheapens_mutating_creatures_and_loots_for_them()
    {
        var game = Start(new Do("Mine|Forest"));
        Play(game, "Pollywog Symbiote", "{1}{U}");
        Mine(game);
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("0-0", Flow(game));
        var cub = Held(game, "Cubwarden");
        Assert.False(For(game, cub, "{1}{W}"));
        As(game, cub, "{2}{W}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("1-1", Zone.Stack, "Forest"), (Flow(game), In(game, cub), GraveOf(game)));
        Settle(game);
        Way(game, "Cubwarden", "{1}{W}{W}", "with mutate");
        Assert.Equal("2-2", Flow(game));
    }

    [Fact]
    public void Bridge_from_Below_raises_Zombies_from_the_graveyard_until_their_creature_dies()
    {
        var game = Start();
        var it = Play(game, "Bridge from Below", "{B}{B}{B}");
        Dies(game, Mine(game));
        Assert.Empty(Tokens(game));
        Dies(game, it);
        Dies(game, Mine(game));
        Assert.Equal(("2/2 Black Creature Zombie", Zone.Graveyard), (Made(game), In(game, it)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Empty(Tokens(game));
        var lent = Mine(game);
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, lent);
        game.Discard(P0, Held(game, Body("Ox")));
        Settle(game);
        Assert.Single(Tokens(game));
        var borrowed = Foe(game);
        game.Emit(new ControlChanged(borrowed, P0));
        Dies(game, borrowed);
        Assert.Equal((1, Zone.Exile), (Tokens(game).Count, In(game, it)));
    }

    [Theory]
    [InlineData("Rogue", true, Zone.Hand)]
    [InlineData("Goblin", true, Zone.Hand)]
    [InlineData("Goblin", false, Zone.Graveyard)]
    [InlineData("Bear", true, Zone.Graveyard)]
    public void Aunties_Snitch_comes_back_when_a_Goblin_or_Rogue_connects(string type, bool wants, Zone zone)
    {
        var game = Start(new Do(yes: wants));
        var it = Grave(game, "Auntie's Snitch");
        var mine = Mine(game, type: type);
        Hit(game, mine, P1, 1, combat: false);
        Hit(game, Foe(game, type: "Goblin"), P0, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Fight(game, [mine]);
        Assert.Equal(zone, In(game, it));
        Go(game, Step.Main2);
        if (zone != Zone.Hand) return;
        foreach (var less in TooLittle("{1}{B}")) Assert.False(For(game, it, less, "with prowl"));
        As(game, it, "{1}{B}", "with prowl");
        Assert.Equal("3/1", PT(game, it));
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
    }

    [Fact]
    public void Vision_grows_or_phases_out_when_someone_casts_in_the_others_turn()
    {
        var game = Start();
        var it = Play(game, "Vision, Synthezoid Avenger", "{4}");
        Spell(game, "{1}");
        Assert.Equal("3/3 Flying", Is(game, it));
        Words(game, P0, "counter");
        Spell(game, "{1}", by: P1);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("4/4", PT(game, it));
        Words(game, P0, "phases out");
        Spell(game, "{1}");
        Assert.True(game.State.Object(it).PhasedOut);
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, "4/4"), (game.State.Object(it).PhasedOut, PT(game, it)));
    }

    [Theory]
    [InlineData("{7}", true)]
    [InlineData("{6}", false)]
    public void Raggadragga_swells_mana_creatures_and_answers_a_spell_of_seven_mana(string cost, bool swells)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Raggadragga, Goreguts Boss", "{2}{R}{G}");
        var (elf, mine) = (Put(game, "Llanowar Elves"), Mine(game));
        Assert.Equal("4/4; 3/3; 2/2", Is(game, it, elf, mine));
        Declare(game, elf, mine);
        Assert.Equal("UT", Turned(game, elf, mine));
        Spell(game, cost);
        Assert.Equal((swells ? "U" : "T", swells ? "9/9 Trample" : "2/2"), (Turned(game, mine), Is(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Spear_of_Bashenga_claims_an_empty_throne_and_strikes_at_the_monarch(bool taken)
    {
        var game = Start(new Do("Mine|Stone"));
        if (taken) game.Emit(new BecameMonarch(P1));
        var mine = Mine(game);
        var it = Play(game, "The Spear of Bashenga", "{4}{W}");
        Assert.Equal(taken ? P1 : P0, game.State.Monarch);
        Pay(game, it, "{2}", "equip");
        Assert.Equal("4/4 Vigilance", Is(game, mine));
        ObjectId[] theirs = [Stone(game, P1), Stone(game, P1, "Fresh"), Put(game, "Plains", P1)];
        Tire(game, theirs[0], theirs[2]);
        Of(game).Asked.Clear();
        Declare(game, mine);
        Assert.Equal((taken ? "Graveyard,Battlefield,Battlefield" : "Battlefield,Battlefield,Battlefield", taken ? "Stone" : null), (Zones(game, theirs), Offer(game)));
    }

    [Fact]
    public void Imperial_Mask_shields_you_and_finds_no_teammate()
    {
        var game = Start(null, new Do("P0"));
        var it = Play(game, "Imperial Mask", "{4}{W}");
        Assert.Equal((0, 0, Zone.Battlefield), (Tokens(game).Count, Tokens(game, P1).Count, In(game, it)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(("P1", "20:18"), (Offer(game, who: P1), Lives(game)));
    }

    [Fact]
    public void Koll_saves_the_armed_and_strengthens_armed_tokens()
    {
        var game = Start();
        var it = Play(game, "Koll, the Forgemaster", "{R}{W}");
        ObjectId[] mine = [Mine(game), Mine(game, name: "Armed"), Mine(game, name: "Blessed"), Token(game), Token(game)];
        Wear(game, "Bonesplitter", mine[1]);
        Wear(game, "Holy Strength", mine[2], P1);
        Wear(game, "Bonesplitter", mine[3]);
        Assert.Equal("2/2; 2/2; 4/2; 3/4; 4/2; 1/1", Is(game, [it, .. mine]));
        var foe = Foe(game);
        Wear(game, "Bonesplitter", foe);
        foreach (var x in mine.Append(foe)) Dies(game, x);
        Assert.Equal(("Graveyard,Hand,Hand", Zone.Graveyard, "Armed,Blessed"), (Zones(game, mine[..3]), In(game, foe), HandOf(game)));
        Wear(game, "Bonesplitter", it);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Horror", Zone.Hand)]
    [InlineData("Bear", Zone.Graveyard)]
    public void Endless_Evil_copies_its_creature_small_and_returns_for_a_Horror(string type, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Body("Mine", 4, 5, type, keywords: "Flying"), P0);
        Foe(game);
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Endless Evil", "{2}{U}");
        Assert.Equal("Mine", Offer(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Mine", "1/1 Flying", $"1/1 Green Creature {type}", "5/6 Flying"), (token.Card.Name, Is(game, token.Id), Looks(game, token.Id), Is(game, mine)));
        Dies(game, mine);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Consuls_Lieutenant_leads_once_renowned()
    {
        var game = Start();
        var it = Play(game, "Consul's Lieutenant", "{W}{W}");
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        Declare(game, it, mine);
        Assert.Equal("2/1 FirstStrike; 2/2", Is(game, it, mine));
        Strike(game);
        Assert.Equal("3/2 FirstStrike", Is(game, it));
        Turn(game, P0);
        foreach (var x in new[] { it, mine }) game.Emit(new Untapped(x));
        Declare(game, it, mine);
        Assert.Equal("3/2; 3/3; 2/2", string.Join("; ", new[] { it, mine, home }.Select(x => PT(game, x))));
        Strike(game);
        Assert.Equal(1, Counters(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Bottomless_Vault_fills_while_it_stays_tapped_and_empties_into_black_mana()
    {
        var game = Start();
        var it = PlayLand(game, "Bottomless Vault");
        Assert.True(Tapped(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "storage"));
        for (var i = 1; i <= 4; i++)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal(i, Counters(game, it, "storage"));
        }
        game.Emit(new Untapped(it));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(4, Counters(game, it, "storage"));
        Wants(game, "", number: 3);
        Assert.Equal("BBB", Makes(game, it, Color.Black));
        Assert.Equal((1, true), (Counters(game, it, "storage"), Tapped(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bottomless_Vault_may_stay_tapped_in_your_untap_step(bool stays)
    {
        var game = Start(new Do(yes: !stays));
        var it = PlayLand(game, "Bottomless Vault");
        Turn(game, P0, Step.Untap);
        Assert.Equal((stays, 1), (Tapped(game, it), Times(game, "Untap Bottomless Vault?")));
    }

    [Theory]
    [InlineData(true, 16, 1)]
    [InlineData(false, 18, 0)]
    public void Kalamax_tapped_copies_the_first_instant_of_a_turn(bool tapped, int life, int counters)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Kalamax, the Stormsire", "{1}{G}{U}{R}");
        if (tapped) Tire(game, it);
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(0, Counters(game, it));
        As(game, "Shock", "{R}");
        Assert.Equal((life, counters, $"{4 + counters}/{4 + counters}"), (Life(game, P1), Counters(game, it), PT(game, it)));
        Tire(game, it);
        As(game, "Shock", "{R}");
        Assert.Equal((life - 2, counters), (Life(game, P1), Counters(game, it)));
        Turn(game, P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(counters, Counters(game, it));
        var life2 = Life(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal((life2 - 4, counters + 1), (Life(game, P1), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Weatherseed_Totem_comes_back_if_it_died_a_creature(bool animated, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Weatherseed Totem", "{3}");
        Assert.Equal("G", TapsFor(game, it));
        Tire(game, it);
        if (animated)
        {
            Pay(game, it, "{2}{G}{G}{G}");
            Assert.Equal(("5/3 Green Artifact Creature Treefolk", "5/3 Trample"), (Looks(game, it), Is(game, it)));
        }
        Dies(game, it);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Diminisher_Witch_bargained_curses_their_creature(bool bargains)
    {
        var game = Start(new Do("Stone|Foe", yes: bargains, few: !bargains));
        var stone = Stone(game);
        var foe = Foe(game, 5, 5);
        Mine(game);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Diminisher Witch", "{2}{U}");
        Assert.Equal(("3/2", bargains ? Zone.Graveyard : Zone.Battlefield), (PT(game, it), In(game, stone)));
        Assert.Equal((bargains ? "2/2" : "6/6", bargains ? 1 : 0), (PT(game, foe), Tokens(game).Count));
        if (!bargains) return;
        var role = Tokens(game)[0];
        Assert.Equal(("Cursed", foe, "Colorless Enchantment Aura Role", "Foe"), (role.Card.Name.Replace(" Role", ""), role.AttachedTo, Looks(game, role.Id), Offer(game)));
    }

    [Theory]
    [InlineData(1, 1, 0, 1)]
    [InlineData(2, 1, 0, 2)]
    [InlineData(1, 2, 0, 2)]
    [InlineData(0, 1, 1, 2)]
    public void Evolving_Adaptive_learns_from_a_bigger_creature(int power, int toughness, int counters, int oil)
    {
        var game = Start();
        var it = Play(game, "Evolving Adaptive", "{G}");
        Assert.Equal((1, "1/1"), (Counters(game, it, "oil"), PT(game, it)));
        Foe(game, 5, 5);
        Settle(game);
        Assert.Equal(1, Counters(game, it, "oil"));
        if (counters > 0) As(game, "Hangarback Walker", "{4}");
        else Come(game, Body("Newt", power, toughness));
        Assert.Equal((oil, $"{oil}/{oil}"), (Counters(game, it, "oil"), PT(game, it)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Phage_not_cast_from_your_hand_loses_you_the_game(bool cast, bool lost)
    {
        var game = Start();
        if (cast) Play(game, "Phage the Untouchable", "{3}{B}{B}{B}{B}");
        else
        {
            game.MoveToZone(Held(game, "Phage the Untouchable"), Zone.Battlefield);
            Settle(game);
        }
        Assert.Equal((lost, lost ? P1 : (PlayerId?)null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Phage_fells_what_she_touches()
    {
        var game = Start();
        var it = Play(game, "Phage the Untouchable", "{3}{B}{B}{B}{B}");
        var foe = Foe(game, 1, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, false), (In(game, foe), game.State.Over));
        Hit(game, it, P1, 1, combat: false);
        Assert.False(game.State.Over);
        Hit(game, it, P1, 1);
        Assert.Equal((true, P0), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Chainer_casts_the_dead_for_a_discard_and_hastens_what_was_not_cast_from_the_hand()
    {
        var game = Start();
        var it = Play(game, "Chainer, Nightmare Adept", "{2}{B}{R}");
        Assert.Equal("3/2", Is(game, it));
        var cast = As(game, Body("Cast"), "{1}{G}");
        var (ox, elk) = (Grave(game, Body("Ox")), Grave(game, Body("Elk")));
        Assert.False(For(game, ox, "{1}{G}"));
        Junk(game);
        Pay(game, it);
        Junk(game);
        Assert.False(Offered(game, it));
        As(game, ox, "{1}{G}");
        Assert.False(For(game, elk, "{1}{G}"));
        var put = Come(game, Body("Put"));
        var token = Token(game);
        Settle(game);
        var foe = Come(game, Body("Foe"), P1);
        Assert.Equal("2/2; 2/2 Haste; 2/2 Haste; 1/1; 2/2", Is(game, cast, ox, put, token, foe));
        Turn(game, P1);
        Assert.Equal("2/2 Haste", Is(game, put));
        Turn(game, P0);
        Assert.Equal("2/2; 2/2", Is(game, ox, put));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_One_Ring_protects_you_if_cast_until_your_next_turn(bool cast)
    {
        var game = Start(null, new Do("P0"));
        var it = cast ? Play(game, "The One Ring", "{4}") : Enter(game, "The One Ring");
        Assert.True(Has(game, it, "Indestructible"));
        var foe = Foe(game);
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(cast ? 20 : 16, Life(game));
        Turn(game, P0);
        Hit(game, foe, P0, 2);
        Assert.Equal((cast ? 18 : 14, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void The_One_Ring_gives_more_each_time_and_takes_as_much()
    {
        var game = Start();
        var it = Enter(game, "The One Ring");
        for (var drawn = 1; drawn <= 2; drawn++)
        {
            Pay(game, it, "{T}");
            Assert.Equal((drawn, drawn * (drawn + 1) / 2), (Counters(game, it, "burden"), Hand(game)));
            Turn(game, P1, Step.Upkeep);
            Assert.Equal(drawn == 1 ? 20 : 19, Life(game));
            Turn(game, P0, Step.Upkeep);
            Assert.Equal(drawn == 1 ? 19 : 17, Life(game));
            game.Emit(new Untapped(it));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Uldaros_Theorix_casts_copies_of_one_dead_card_of_each_type(bool cast)
    {
        var game = Start(new Do("Shock|P1|Foe|Aether Adept|Sol Ring|Serum Visions"));
        var foe = Foe(game);
        ObjectId[] dead = [.. new[] { "Shock", "Aether Adept", "Sol Ring", "Serum Visions", "Divination", "Forest" }.Select(x => Grave(game, x))];
        var it = cast ? Play(game, "Uldaros Theorix", "{3}{U}{B}{B}") : Enter(game, "Uldaros Theorix");
        Assert.Equal("5/5 Flying", Is(game, it));
        if (!cast)
        {
            Assert.Equal((6, 20), (Buried(game), Life(game, P1)));
            return;
        }
        Assert.Equal("Exile,Exile,Exile,Exile,Graveyard,Graveyard", Zones(game, dead));
        Assert.Equal(("Aether Adept,Sol Ring", 18, 1, 0), (string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()), Life(game, P1), Hand(game), On(game, "Foe", P1)));
        Assert.Equal(Zone.Hand, In(game, foe));
    }

    [Fact]
    public void Uldaros_Theorix_casts_no_more_than_six_mana_value()
    {
        var game = Start(new Do("Divination|Ox|Gem"));
        Grave(game, "Divination");
        Grave(game, Body("Ox", cost: "{2}{G}"));
        Grave(game, Thing("Gem", "{1}", "Artifact"));
        Play(game, "Uldaros Theorix", "{3}{U}{B}{B}");
        Assert.Equal((2, "Ox", 3), (Hand(game), string.Join(",", Tokens(game).Select(x => x.Card.Name)), game.P0().Exile.Count(x => !game.State.Object(x).Card.IsToken)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 18)]
    public void Lutri_copies_your_spell_if_it_was_cast(bool cast, int life)
    {
        var game = Start(new Do("Shock|P1"), new Do("P0"));
        var lutri = Held(game, "Lutri, the Spellchaser");
        As(game, "Shock", "{R}", by: P1, settle: false);
        As(game, "Shock", "{R}", settle: false);
        if (cast)
        {
            Assert.False(For(game, lutri, "{1}{U}"));
            As(game, lutri, "{1}{U}{R}", settle: false);
            ResolveTop(game);
        }
        else
        {
            game.MoveToZone(lutri, Zone.Battlefield);
            game.CheckStateAndTriggers();
        }
        Assert.Equal((Zone.Battlefield, "3/2 Flash", cast ? 3 : 2), (In(game, lutri), Is(game, lutri), game.State.Stack.Count));
        Settle(game);
        Assert.Equal($"18:{life}", Lives(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Weftwalking_cast_gives_a_fresh_hand_of_seven_and_a_free_spell_each_turn(bool cast)
    {
        var game = Start();
        ObjectId[] old = [Junk(game), Junk(game), Grave(game, Body("Ox"))];
        if (cast) Play(game, "Weftwalking", "{4}{U}{U}");
        else Enter(game, "Weftwalking");
        Assert.Equal(cast ? (7, 0, 36, 0) : (2, 1, 40, 0), (Hand(game), Buried(game), Library(game), Hand(game, P1)));
        if (cast)
        {
            Assert.True(Shuffled(game));
            Assert.False(For(game, Held(game, Trick("{5}")), ""));
        }
        Turn(game, P1);
        Assert.False(Instead(game, Held(game, Trick("{5}", "Instant"))));
        var theirs = Held(game, Trick("{5}"), P1);
        Assert.True(For(game, theirs, "", by: P1));
        Turn(game, P0);
        var first = Held(game, Trick("{5}"));
        Assert.True(For(game, first, ""));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, first));
        Assert.False(For(game, Held(game, Trick("{5}")), ""));
    }

    [Theory]
    [InlineData("{2}{R}", "2/2")]
    [InlineData("{2}{R}{1}{B}", "3/3 Menace")]
    public void Bloodstone_Goblin_rises_at_a_kicked_spell(string mana, string size)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bloodstone Goblin", "{1}{R}");
        Foe(game);
        As(game, "Shivan Emissary", mana);
        Assert.Equal(size, Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, it));
    }

    [Theory]
    [InlineData(true, "4/3 FirstStrike,Haste")]
    [InlineData(false, "4/3")]
    public void Jaded_Sell_Sword_is_keen_when_paid_with_Treasure(bool treasure, string size)
    {
        var game = Start();
        if (treasure) As(game, "Strike It Rich", "{R}");
        else Tire(game, Put(game, "Mountain"));
        var it = As(game, "Jaded Sell-Sword", treasure ? "{3}" : "{3}{R}");
        Assert.Equal((size, 0), (Is(game, it), On(game, "Treasure")));
        Turn(game, P1);
        Assert.Equal("4/3", Is(game, it));
    }

    [Theory]
    [InlineData("{2}{R}", Zone.Battlefield)]
    [InlineData("{2}{R}{1}{B}", Zone.Graveyard)]
    public void Shivan_Emissary_kicked_destroys_a_nonblack_creature_for_good(string mana, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Foe(game, name: "Dark", cost: "{1}{B}");
        As(game, "Death Ward", "{W}");
        var it = As(game, "Shivan Emissary", mana);
        Assert.Equal((zone, "1/1"), (In(game, foe), PT(game, it)));
        if (zone == Zone.Graveyard) Assert.Equal("Foe,Shivan Emissary", Offer(game));
    }

    [Fact]
    public void Endless_Swarm_hatches_snakes_for_your_hand_every_upkeep_and_bars_your_spells()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Junk(game);
        var it = Play(game, "Endless Swarm", "{5}{G}{G}{G}");
        Assert.Equal((3, "1/1 Green Creature Snake", Zone.Graveyard), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), In(game, it)));
        Assert.False(CanCast(game, Held(game, "Shock")));
        Assert.True(CanCast(game, Held(game, "Shock", P1), P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(3, Tokens(game).Count);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(7, Tokens(game).Count);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(11, Tokens(game).Count);
        Assert.False(CanCast(game, Held(game, "Shock")));
    }

    [Fact]
    public void Hardened_Berserker_cheapens_the_next_spell_this_turn()
    {
        var game = Start();
        var it = Play(game, "Hardened Berserker", "{2}{R}");
        Assert.Equal("3/2", PT(game, it));
        Assert.False(For(game, Held(game, Trick("{2}", "Instant")), "{1}"));
        Declare(game, it);
        Assert.False(For(game, Held(game, Trick("{2}", "Instant"), P1), "{1}", by: P1));
        Spell(game, "{R}", "Instant");
        Assert.False(For(game, Held(game, Trick("{2}", "Instant")), "{1}"));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        As(game, Trick("{2}", "Instant"), "{1}");
        Assert.False(For(game, Held(game, Trick("{2}", "Instant")), "{1}"));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Turn(game, P0);
        Assert.False(For(game, Held(game, Trick("{2}", "Instant")), "{1}"));
    }

    [Fact]
    public void Erayo_flips_at_the_fourth_spell_and_counters_the_opponents_first()
    {
        var game = Start();
        var it = Play(game, "Erayo, Soratami Ascendant // Erayo's Essence", "{1}{U}");
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("1/1 Flying", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Assert.Equal("Erayo's Essence", game.State.Object(it).Card.Name);
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.Empty(game.Log.OfType<Countered>());
        var first = As(game, Body("Ox"), "{1}{G}", by: P1);
        Assert.Equal((Zone.Graveyard, 1), (In(game, first), game.Log.OfType<Countered>().Count()));
        Assert.Equal(Zone.Battlefield, In(game, As(game, Body("Ox"), "{1}{G}", by: P1)));
        Turn(game, P0);
        Spell(game, "{1}", by: P1);
        Assert.Equal(2, game.Log.OfType<Countered>().Count());
    }

    [Fact]
    public void Chalice_of_the_Void_counters_spells_of_its_number()
    {
        var game = Start();
        For(game, Held(game, "Chalice of the Void"), "{5}");
        Assert.Equal(2, game.LegalActions(P0).OfType<CastSpell>().Single().MaxX);
        var it = As(game, "Chalice of the Void", "{4}");
        Assert.Equal(2, Counters(game, it, "charge"));
        static CardDefinition Quick(string cost) => Body("Ox", cost: cost, keywords: "Flash");
        ObjectId[] spells = [As(game, Quick("{1}{G}"), "{1}{G}"), As(game, Quick("{1}{G}"), "{1}{G}", by: P1), As(game, Quick("{G}"), "{G}"), As(game, Quick("{2}{G}"), "{2}{G}", by: P1), As(game, "Chalice of the Void", "{2}")];
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, spells));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Abby_brings_infected_for_the_mana_spent_and_joins_the_opponent(bool paid)
    {
        var game = Start();
        var it = Held(game, "Abby, Merciless Soldier");
        if (paid) As(game, it, "{1}{R}{G}", settle: false);
        else
        {
            Enter(game, "Weftwalking");
            Assert.True(For(game, it, ""));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        }
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((paid ? 3 : 0, Zone.Stack), (Tokens(game).Count, In(game, it)));
        Assert.All(Tokens(game), x => Assert.Equal(("Cordyceps Infected", "1/1 Black Creature Fungus Zombie"), (x.Card.Name, Looks(game, x.Id))));
        Settle(game);
        Assert.Equal((P1, "4/4"), (Whose(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Phyrexian_Swarmlord_breeds_an_insect_for_each_poison_counter(int poison)
    {
        var game = Start();
        var it = Play(game, "Phyrexian Swarmlord", "{4}{G}{G}");
        Assert.Equal("4/4 Infect", Is(game, it));
        Poison(game, poison);
        Poison(game, 2, P0);
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(poison, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 Infect", "1/1 Green Creature Insect Phyrexian"), (Is(game, x.Id), Looks(game, x.Id))));
    }

    [Fact]
    public void Hangarback_Walker_bursts_into_a_Thopter_for_each_counter()
    {
        var game = Start();
        var it = As(game, "Hangarback Walker", "{4}");
        Assert.Equal((2, "2/2"), (Counters(game, it), PT(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{1}{T}");
        Assert.Equal(3, Counters(game, it));
        Dies(game, it);
        Assert.Equal((3, "1/1 Colorless Artifact Creature Thopter", "1/1 Flying"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), Is(game, Tokens(game)[0].Id)));
        Assert.Equal(Zone.Graveyard, In(game, As(game, "Hangarback Walker", "")));
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Esikas_Chariot_brings_cats_and_copies_a_token_as_it_attacks()
    {
        var game = Start(new Do("Tok|Cat Token|Cat"));
        var it = Play(game, "Esika's Chariot", "{3}{G}");
        Assert.Equal("2/2 Green Creature Cat, 2/2 Green Creature Cat", Made(game));
        Token(game, P1, "Theirs");
        Mine(game);
        Pay(game, it, "", "crew");
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal((3, "Cat,Cat", "4/4"), (Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Green Creature Cat"), Offer(game).Replace(" Token", ""), PT(game, it)));
        Assert.DoesNotContain(Tokens(game), x => x.Attacking);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Orvar_discarded_by_an_opponents_effect_copies_a_permanent(bool theirs)
    {
        var game = Start(new Do("Foe|P0|Orvar, the All-Form"), new Do("P0"));
        var foe = Foe(game, 4, 4);
        Count(game, foe, "+1/+1", 1);
        var it = Held(game, "Orvar, the All-Form");
        if (theirs)
        {
            Turn(game, P1);
            As(game, "Duress", "{B}", by: P1);
            Assert.Equal((Zone.Hand, 0), (In(game, it), Tokens(game).Count));
            Junk(game);
            As(game, "Mind Rot", "{2}{B}", by: P1);
        }
        else As(game, "Mind Rot", "{2}{B}");
        Assert.Equal((Zone.Graveyard, theirs ? 1 : 0), (In(game, it), Tokens(game).Count));
        if (theirs) Assert.Equal(("Foe", "4/4"), (Tokens(game)[0].Card.Name, PT(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Foe", 0)]
    [InlineData("Orvar, the All-Form", 0)]
    public void Orvar_copies_another_permanent_you_aim_a_spell_at(string target, int copies)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Orvar, the All-Form", "{3}{U}");
        Mine(game, 2, 3);
        Foe(game);
        As(game, "Giant Growth", "{G}");
        Assert.Equal((copies, true), (Tokens(game).Count, Has(game, it, "Changeling")));
        if (copies == 1) Assert.Equal(("Mine", "2/3"), (Tokens(game)[0].Card.Name, PT(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Moira_Brown_writes_a_guide_that_grows_with_quests()
    {
        var game = Start();
        var it = Play(game, "Moira Brown, Guide Author", "{1}{R}{W}");
        var book = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Wasteland Survival Guide", "Colorless Artifact Book Equipment", "2/3"), (game.State.Object(book).Card.Name, Looks(game, book), PT(game, it)));
        var mine = Mine(game);
        Wants(game, "Mine");
        Pay(game, book, "{1}", "equip");
        Assert.Equal("2/2", PT(game, mine));
        Put(game, "Forest");
        Foe(game);
        Count(game, Stone(game, P1), "quest", 3);
        Declare(game, mine, it);
        Assert.Equal((1, "3/3", "Mine,Moira Brown, Guide Author,Wasteland Survival Guide"), (Counters(game, mine, "quest"), PT(game, mine), Offer(game)));
        Count(game, it, "quest", 2);
        Assert.Equal("5/5; 2/3", Is(game, mine, it));
    }

    [Fact]
    public void Pinnacle_Emissary_sends_a_Drone_for_each_artifact_and_warps_in_cheap()
    {
        var game = Start();
        var it = Way(game, "Pinnacle Emissary", "{U}", "with warp");
        Spell(game, "{1}");
        Assert.Empty(Tokens(game));
        Spell(game, "{1}", "Artifact", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        var drone = Assert.Single(Tokens(game)).Id;
        Settle(game);
        Assert.Equal(("1/1 Colorless Artifact Creature Drone", "1/1 Flying"), (Looks(game, drone), Is(game, drone)));
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P1);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Bird", keywords: "Flying")];
        Declare(game, foes);
        Assert.Equal("", Blocks(game, (drone, foes[0])));
        Assert.Equal(game.State.Object(drone).Card.Name, Blocks(game, (drone, foes[1])));
        Turn(game, P0);
        foreach (var less in TooLittle("{1}{U}{R}")) Assert.False(For(game, it, less));
        As(game, it, "{1}{U}{R}");
        Go(game, Step.End);
        Assert.Equal("3/3", Is(game, it));
    }

    [Fact]
    public void Urza_Lord_High_Artificer_builds_taps_artifacts_for_blue_and_plays_a_card_free()
    {
        var game = Start();
        var it = Play(game, "Urza, Lord High Artificer", "{2}{U}{U}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 Colorless Artifact Creature Construct", "1/4"), (Looks(game, token), PT(game, it)));
        var stone = Stone(game);
        Stone(game, P1);
        Assert.Equal("2/2", PT(game, token));
        Tire(game, token);
        As(game, Body("Ox", cost: "{U}"), "");
        Assert.True(Tapped(game, stone));
        foreach (var card in game.P0().Library.ToList()) game.Emit(new ZoneMoved(card, Zone.Library, Zone.Graveyard, P0));
        var gem = Deck(game, "Gem:7:Artifact")[0];
        Pay(game, it, "{5}", "shuffle");
        Assert.Equal(Zone.Exile, In(game, gem));
        Assert.True(For(game, gem, ""));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, gem, ""));
    }

    [Fact]
    public void Urza_Chief_Artificer_comes_cheaper_for_artifact_creatures_and_builds_each_turn()
    {
        var game = Start();
        var golem = Put(game, Golem(), P0);
        Put(game, Golem(), P1);
        Tire(game, Stone(game));
        var it = Play(game, "Urza, Chief Artificer", "{2}{W}{U}{B}");
        Assert.Equal("4/5; 2/2 Menace", Is(game, it, golem));
        Turn(game, P1, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.End);
        Assert.Equal(("3/3 Colorless Artifact Creature Construct", "3/3 Menace"), (Made(game), Is(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Spiked_Corridor_adds_two_to_the_sting_of_Torture_Pits_Devils()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Spiked Corridor // Torture Pit", "{3}{R}");
        Assert.Empty(Tokens(game));
        Unlock(game, it, "{3}{R}", true);
        Assert.Equal((3, "1/1 Red Creature Devil"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("20:17", Lives(game));
        var pit = Half(game, "Spiked Corridor // Torture Pit", "{3}{R}", Game.BackFaceCast);
        Assert.Equal(5, Tokens(game).Count);
        game.MoveToZone(it, Zone.Exile);
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(("20:16", Zone.Battlefield), (Lives(game), In(game, pit)));
        Fight(game, [Mine(game)]);
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Spiked_Corridor_leaves_combat_damage_and_your_own_hurt_alone()
    {
        var game = Start(new Do("P0"));
        Enter(game, "Spiked Corridor // Torture Pit");
        var it = game.State.Battlefield.Last().Id;
        Unlock(game, it, "{3}{R}", false);
        Hit(game, Mine(game), P1, 1);
        Assert.Equal("20:19", Lives(game));
        Hit(game, Mine(game), P0, 1, combat: false);
        Hit(game, Foe(game), P1, 1, combat: false);
        Assert.Equal("19:18", Lives(game));
        Hit(game, Mine(game), P1, 1, combat: false);
        Assert.Equal("19:15", Lives(game));
    }

    [Fact]
    public void Brimaz_King_of_Oreskos_is_joined_in_attack_and_in_block()
    {
        var game = Start();
        var it = Play(game, "Brimaz, King of Oreskos", "{1}{W}{W}");
        Assert.Equal("3/4 Vigilance", Is(game, it));
        Declare(game, it);
        var cat = Assert.Single(Tokens(game));
        Assert.Equal(("1/1 White Creature Cat Soldier", "1/1 Vigilance", true, false), (Looks(game, cat.Id), Is(game, cat.Id), cat.Attacking, cat.Tapped));
        Strike(game);
        Assert.Equal(16, Life(game, P1));
        Turn(game, P1);
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other")];
        Declare(game, foes);
        Blocks(game, (it, foes[1]));
        Assert.Equal((2, foes[1]), (Tokens(game).Count, Tokens(game).Single(x => x.Id != cat.Id).Blocking));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void Surveillance_Monitor_reports_when_evidence_is_collected(int value, int thopters)
    {
        var game = Start();
        var card = Grave(game, Trick($"{{{value}}}"));
        var it = Play(game, "Surveillance Monitor", "{3}{U}");
        Assert.Equal((thopters, thopters == 1 ? Zone.Exile : Zone.Graveyard, "3/3"), (Tokens(game).Count, In(game, card), PT(game, it)));
        if (thopters == 1) Assert.Equal(("1/1 Colorless Artifact Creature Thopter", "1/1 Flying"), (Looks(game, Tokens(game)[0].Id), Is(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData("Plains", 1, 0)]
    [InlineData("Junk", 0, 0)]
    [InlineData("", 0, 1)]
    public void Aclazotz_makes_a_Bat_for_a_discarded_land_and_draws_from_the_empty_handed(string card, int bats, int drawn)
    {
        var game = Start();
        var it = Play(game, "Aclazotz, Deepest Betrayal // Temple of the Dead", "{3}{B}{B}");
        Assert.Equal("4/4 Flying,Lifelink", Is(game, it));
        if (card != "") Held(game, card == "Junk" ? Trick(name: "Junk") : Named(card), P1);
        game.Discard(P0, Held(game, "Swamp"));
        Declare(game, it);
        Assert.Equal((bats, drawn, 0), (Tokens(game).Count, Hand(game), Hand(game, P1)));
        if (bats == 1) Assert.Equal(("1/1 Black Creature Bat", "1/1 Flying"), (Looks(game, Tokens(game)[0].Id), Is(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Aclazotz_dies_into_Temple_of_the_Dead_and_rises_when_a_hand_is_nearly_empty(int cards, bool rises)
    {
        var game = Start();
        var it = Enter(game, "Aclazotz, Deepest Betrayal // Temple of the Dead");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land"), (In(game, it), Tapped(game, it), Looks(game, it)));
        Assert.Equal("B", TapsFor(game, it));
        for (var i = 0; i < 3; i++) Junk(game);
        for (var i = 0; i < cards; i++) Junk(game, P1);
        if (!rises)
        {
            Assert.False(Offered(game, it, "{2}{B}", "transform"));
            return;
        }
        Turn(game, P1);
        Assert.False(Offered(game, it, "{2}{B}", "transform"));
        Turn(game, P0);
        Pay(game, it, "{2}{B}{T}", "transform");
        Assert.Equal("4/4 Flying,Lifelink", Is(game, it));
    }

    [Fact]
    public void Brine_Comber_and_its_Gift_make_a_Spirit_for_each_Aura_aimed()
    {
        var game = Start(new Do("Brine Comber // Brinebound Gift"));
        var it = Play(game, "Brine Comber // Brinebound Gift", "{1}{W}{U}");
        Assert.Equal(("1/1 White Creature Spirit", "1/1 Flying"), (Made(game), Is(game, Tokens(game)[0].Id)));
        As(game, "Giant Growth", "{G}");
        Assert.Single(Tokens(game));
        As(game, "Holy Strength", "{W}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(2, Tokens(game).Count);
        Settle(game);
        Dies(game, it);
        var mine = Mine(game);
        Wants(game, "Mine");
        foreach (var less in TooLittle("{W}{U}")) Assert.False(For(game, it, less, "with disturb"));
        As(game, it, "{W}{U}", "with disturb");
        Assert.Equal((3, mine), (Tokens(game).Count, game.State.Object(it).AttachedTo));
        As(game, "Holy Strength", "{W}");
        Assert.Equal((4, "3/4"), (Tokens(game).Count, PT(game, mine)));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Baron_Bertram_Graywater_turns_tokens_into_a_Vampire_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Baron Bertram Graywater", "{2}{W}{B}");
        Assert.Equal("3/4", PT(game, it));
        Come(game, Body("Ox"));
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Assert.Empty(Tokens(game));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal("1/1 Black Creature Rogue Vampire, 1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
        Assert.True(Has(game, Tokens(game).Single(x => Now(game, x.Id).Subtypes.Contains("Vampire")).Id, "Lifelink"));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(5, Tokens(game).Count);
        Turn(game, P1);
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(8, Tokens(game).Count);
        Wants(game, "Ox");
        Pay(game, it, "{1}{B}");
        Assert.Equal((1, 0, false), (Hand(game), On(game, "Ox"), Offer(game).Contains("Baron")));
    }

    [Fact]
    public void Knight_of_Doves_frees_a_Bird_for_each_enchantment_you_lose()
    {
        var game = Start();
        var it = Play(game, "Knight of Doves", "{2}{W}");
        Dies(game, Charm(game, P1));
        Dies(game, Stone(game));
        game.MoveToZone(Charm(game), Zone.Hand);
        Settle(game);
        game.Discard(P0, Held(game, Thing("Charm", "{1}", "Enchantment")));
        Settle(game);
        Assert.Empty(Tokens(game));
        Dies(game, Charm(game));
        Assert.Equal(("1/1 White Creature Bird", "1/1 Flying", "1/3"), (Made(game), Is(game, Tokens(game)[0].Id), PT(game, it)));
    }

    [Fact]
    public void Cubwarden_mutating_brings_two_Cats()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Mine(game, name: "Man", type: "Human");
        Foe(game);
        var cast = Play(game, "Cubwarden", "{3}{W}");
        Assert.Equal(("3/5 Lifelink", 0), (Is(game, cast), Tokens(game).Count));
        game.MoveToZone(cast, Zone.Exile);
        Way(game, "Cubwarden", "{2}{W}{W}", "with mutate");
        Assert.Equal(("3/5 Lifelink", 1), (Is(game, mine), Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Count));
        Assert.Equal((2, "1/1 White Creature Cat", "1/1 Lifelink"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), Is(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Feywild_Trickster_conjures_a_Faerie_Dragon_for_a_roll_of_any_number_of_dice()
    {
        var game = Start();
        var it = Play(game, "Feywild Trickster", "{2}{U}");
        Use(game, Put(game, "Component Pouch", P1), "roll", P1);
        Assert.Equal((0, "2/2"), (Tokens(game).Count, PT(game, it)));
        Use(game, Put(game, "Component Pouch"), "roll");
        Assert.Equal(("1/1 Blue Creature Dragon Faerie", "1/1 Flying"), (Made(game), Is(game, Tokens(game)[0].Id)));
        Cast(game, "Arcane Endeavor");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Glass_Cast_Heart_fills_with_blood_makes_a_Vampire_and_breaks_at_thirteen()
    {
        var game = Start();
        var it = Play(game, "Glass-Cast Heart", "{2}{B}");
        Declare(game, Mine(game));
        Assert.Empty(Tokens(game));
        Strike(game);
        Turn(game, P0);
        Pay(game, it, "{B}{T}", "create");
        Assert.Equal(("1/1 White Black Creature Vampire", "1/1 Lifelink", 19), (Made(game), Is(game, Tokens(game)[0].Id), Life(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        var vampire = Tokens(game)[0].Id;
        Declare(game, vampire, Mine(game, type: "Vampire"));
        Assert.Equal(1, On(game, "Blood"));
        Strike(game);
        var life = (Life(game), Life(game, P1));
        game.Emit(new Untapped(it));
        var blood = Tokens(game).Single(x => x.Card.Name == "Blood").Card;
        for (var i = 0; i < 11; i++) Put(game, blood, P0);
        Assert.False(Offered(game, it, "{B}{B}", "thirteen"));
        Put(game, blood, P0);
        Pay(game, it, "{B}{B}{T}", "thirteen");
        Assert.Equal((life.Item1 + 13, life.Item2 - 13, 0, Zone.Graveyard), (Life(game), Life(game, P1), On(game, "Blood"), In(game, it)));
    }

    [Theory]
    [InlineData("Torbran, Thane of Red Fell", 17)]
    [InlineData("Gratuitous Violence", 18)]
    [InlineData("Fiery Emancipation", 17)]
    public void A_source_that_died_still_has_its_damage_changed_by_who_controlled_it(string changer, int life)
    {
        var game = Start(new Do("P1"), new Do("P1"));
        Half(game, "Spiked Corridor // Torture Pit", "{3}{R}", Game.BackFaceCast);
        Put(game, changer);
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(life, Life(game, P1));
        var lent = Tokens(game)[0].Id;
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, lent);
        Assert.Equal(life - 1, Life(game, P1));
    }

    [Fact]
    public void Insult_doubles_what_a_dead_token_deals()
    {
        var game = Start(new Do("P1"));
        Half(game, "Spiked Corridor // Torture Pit", "{3}{R}", Game.BackFaceCast);
        As(game, "Insult // Injury", "{2}{R}");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Emissary_of_Grudges_turns_a_spell_of_the_player_chosen_around(bool stolen, bool offered)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Enter(game, "Emissary of Grudges");
        if (stolen) game.Emit(new ControlChanged(it, P1));
        var (caster, holder) = stolen ? (P0, P1) : (P1, P0);
        As(game, "Shock", "{R}", by: caster, settle: false);
        Assert.Equal(offered, Offered(game, it, by: holder));
        if (!offered) return;
        Pay(game, it);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Essence_of_the_Wild_copies_itself_onto_what_enters_later_and_not_onto_what_is_there()
    {
        var game = Start();
        var mine = Mine(game);
        var it = As(game, "Essence of the Wild", "{3}{G}{G}{G}");
        var later = As(game, Body("Later"), "{1}{G}");
        var foe = Come(game, Body("Foe"), P1);
        Assert.Equal("2/2; 6/6; 6/6; 2/2", Is(game, mine, it, later, foe));
    }

    [Fact]
    public void Evolving_Adaptive_compares_again_as_its_ability_resolves()
    {
        var game = Start();
        var it = Enter(game, "Evolving Adaptive");
        var (one, two) = (Put(game, Body("Ox"), P0), Put(game, Body("Elk"), P0));
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        Settle(game);
        Assert.Equal((2, Zone.Battlefield, Zone.Battlefield), (Counters(game, it, "oil"), In(game, one), In(game, two)));
    }

    [Fact]
    public void Old_Growth_Troll_borrowed_lives_on_in_the_borrowers_Forest_and_a_copy_does_not()
    {
        var game = Start(new Do("Forest"));
        var it = Put(game, "Old-Growth Troll", P1);
        game.Emit(new ControlChanged(it, P0));
        Put(game, "Forest", P1);
        var land = Put(game, "Forest");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0, land), (In(game, it), Whose(game, it), game.State.Object(it).AttachedTo));
        Dies(game, land);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Lands(game, "Forest", 1);
        Dies(game, Put(game, Named("Old-Growth Troll") with { IsToken = true }, P0));
        Assert.Equal("Forest", Alive(game));
    }

    [Fact]
    public void Me_the_Immortal_keeps_counters_through_exile_and_loses_them_to_a_library()
    {
        var game = Start(new Do("Me, the Immortal"));
        var it = Enter(game, "Me, the Immortal");
        Count(game, it, "+1/+1", 2);
        Play(game, "Long Road Home", "{1}{W}");
        Assert.Equal((Zone.Exile, 2), (In(game, it), Counters(game, it)));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, 3), (In(game, it), Counters(game, it)));
        game.MoveToZone(it, Zone.Library);
        game.MoveToZone(it, Zone.Battlefield);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Chalice_of_the_Void_without_counters_stops_a_face_down_spell_and_a_free_Walker()
    {
        var game = Start();
        var it = As(game, "Chalice of the Void", "");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Counters(game, it, "charge")));
        var masked = As(game, "Shaper Parasite", "{3}", "face down");
        var walker = As(game, "Hangarback Walker", "{2}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, masked, walker));
    }

    [Fact]
    public void Phage_cast_from_the_graveyard_loses_you_the_game()
    {
        var game = Start();
        var chainer = Enter(game, "Chainer, Nightmare Adept");
        var it = Grave(game, "Phage the Untouchable");
        Junk(game);
        Pay(game, chainer);
        As(game, it, "{3}{B}{B}{B}{B}");
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Hurkyl_counts_both_types_of_one_spell()
    {
        var game = Start();
        Enter(game, "Hurkyl, Master Wizard");
        As(game, Thing("Idol", "{1}", "Artifact", "Enchantment"), "{1}");
        Deck(game, "Charm:1:Enchantment Gem:1:Artifact Gem:1:Artifact Rune:1:Instant Forest Deep:1");
        Go(game, Step.End);
        Assert.Equal("Charm,Gem", HandOf(game));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Archangel_of_Tithes_taxes_an_attack_on_your_planeswalker(int lands, int attackers)
    {
        var game = Start();
        Enter(game, "Archangel of Tithes");
        Of(game, P1).At = Walker(game);
        var foe = Foe(game);
        Turn(game, P1);
        Lands(game, "Plains", lands, P1);
        Declare(game, foe);
        Assert.Equal((attackers, attackers), (game.State.Battlefield.Count(x => x.Attacking), game.State.Battlefield.Count(x => x.Tapped && x.Card.Name == "Plains")));
    }

    [Fact]
    public void Parapet_Thrasher_keeps_its_own_count_beside_another()
    {
        var game = Start(new Do("Stone"));
        var it = Enter(game, "Parapet Thrasher");
        Enter(game, "Parapet Thrasher");
        ObjectId[] stones = [Stone(game, P1, "One"), Stone(game, P1, "Two"), Stone(game, P1, "Three")];
        Words(game, P0, "destroy", "destroy", "destroy");
        Aim(game, "One", "Two", "Three");
        Hit(game, it, P1, 1);
        Hit(game, it, P1, 1);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, stones));
    }

    [Fact]
    public void Justice_grows_for_a_token_sent_back()
    {
        var game = Start();
        Aim(game, "");
        var it = Enter(game, "Justice, Vance Astrovik");
        Token(game);
        Wants(game, "Tok");
        As(game, "Aether Adept", "{1}{U}{U}");
        Assert.Equal((0, "3/3"), (Tokens(game).Count, PT(game, it)));
    }

    [Fact]
    public void Endless_Evil_on_a_token_makes_one_like_it()
    {
        var game = Start();
        As(game, "Assault // Battery", "{3}{G}");
        var elephant = Assert.Single(Tokens(game)).Id;
        Wear(game, "Endless Evil", elephant);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1/1 Green Creature Elephant, 3/3 Green Creature Elephant", Made(game));
    }

    [Fact]
    public void Corrupted_Zendikon_returns_a_borrowed_land_to_its_owner()
    {
        var game = Start();
        var land = Put(game, "Forest", P1);
        Wear(game, "Corrupted Zendikon", land);
        game.Emit(new ControlChanged(land, P0));
        Settle(game);
        Dies(game, land);
        Assert.Equal(("Forest", ""), (HandOf(game, P1), HandOf(game)));
    }

    [Fact]
    public void Scourge_of_the_Throne_finds_no_throne_once_their_life_has_fallen()
    {
        var game = Start();
        var it = Enter(game, "Scourge of the Throne");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new Tapped(it));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        var waiting = game.State.Stack.Count;
        game.ChangeLife(P1, -3, "test");
        Settle(game);
        Assert.Equal((2, 1, true), (waiting, Counters(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Sothera_gives_a_creature_card_and_no_token()
    {
        var game = Start(null, new Do("Tok"));
        var it = Enter(game, "Sothera, the Supervoid");
        Token(game, P1);
        Dies(game, Mine(game));
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, ""), (In(game, it), Alive(game)));
    }

    [Fact]
    public void Kalamax_copies_a_spell_that_was_countered_meanwhile()
    {
        var game = Start(new Do("P1"), new Do("Shock"));
        var it = Enter(game, "Kalamax, the Stormsire");
        Tire(game, it);
        As(game, "Shock", "{R}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Single(game.Log.OfType<Countered>());
        Assert.Equal((18, 1), (Life(game, P1), Counters(game, it)));
    }

    [Theory]
    [InlineData("Double Vision", true)]
    [InlineData("Swarm Intelligence", true)]
    [InlineData("Melek, Izzet Paragon", false)]
    public void A_copier_copies_a_kicked_spell_that_was_countered_meanwhile(string copier, bool copies)
    {
        var game = Start(new Do("P1"), new Do("Into the Roil"));
        Put(game, copier);
        var stone = Stone(game, P1);
        Wants(game, "Stone");
        As(game, "Into the Roil", "{1}{U}{1}{U}", settle: false);
        game.CheckStateAndTriggers();
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((copies ? Zone.Hand : Zone.Battlefield, copies ? 1 : 0, 1), (In(game, stone), Hand(game), game.Log.OfType<Countered>().Count()));
    }

    [Fact]
    public void Bridge_from_Below_sees_both_sides_die_at_once()
    {
        var game = Start();
        var it = Grave(game, "Bridge from Below");
        Mine(game);
        Foe(game);
        As(game, "Wrath of God", "{2}{W}{W}");
        Assert.Equal((1, Zone.Exile), (game.Log.OfType<ObjectCreated>().Count(x => x.Object.Card.Name.Contains("Zombie")), In(game, it)));
    }

    [Theory]
    [InlineData("{3}", true)]
    [InlineData("{2}", false)]
    public void Kozilek_reads_the_x_of_the_spell_he_counters(string cost, bool counters)
    {
        var game = Start();
        var it = Enter(game, "Kozilek, the Great Distortion");
        Junk(game);
        Held(game, Trick(cost, name: "Match"));
        var fireball = Held(game, "Blaze", P1);
        Pool(game, "{2}{R}", P1);
        Turn(game, P1);
        As(game, fireball, "{2}{R}", by: P1, settle: false);
        Assert.Equal(counters, Offered(game, it));
    }

    [Fact]
    public void Elderscale_Wurm_still_guards_as_the_same_damage_kills_it()
    {
        var game = Start();
        Lose(game, 10);
        var it = Enter(game, "Elderscale Wurm");
        Turn(game, P1);
        ObjectId[] foes = [Foe(game, 9, 9), Foe(game, 9, 9, "Other")];
        Fight(game, foes, (it, foes[0]));
        Assert.Equal((Zone.Graveyard, 7), (In(game, it), Life(game)));
    }

    [Fact]
    public void Scourge_of_the_Throne_attacking_a_planeswalker_finds_no_throne()
    {
        var game = Start();
        var it = Enter(game, "Scourge of the Throne");
        Of(game).At = Walker(game, 9, P1);
        Assert.Equal((1, 0), (Plays(game, P0, [it]), Counters(game, it)));
    }

    [Fact]
    public void Two_Timesifters_give_two_turns_the_last_one_first()
    {
        var game = Start();
        Enter(game, "Timesifter");
        Enter(game, "Timesifter");
        Deck(game, "Ox:5 Ox:1");
        Deck(game, "Elk:2 Elk:2", P1);
        Go(game, Step.Upkeep);
        Assert.Equal("1,0", string.Join(",", game.ExtraTurns.Select(x => x.Value)));
    }

    [Fact]
    public void Evolving_Adaptive_learns_from_one_that_has_left_already()
    {
        var game = Start();
        var it = Enter(game, "Evolving Adaptive");
        var ox = Put(game, Body("Ox", 3, 3), P0);
        Before(game, () => game.MoveToZone(ox, Zone.Hand));
        Assert.Equal(2, Counters(game, it, "oil"));
    }

    [Fact]
    public void Long_Road_Home_leads_no_token_back()
    {
        var game = Start(new Do("Tok"));
        Token(game);
        Play(game, "Long Road Home", "{1}{W}");
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Hurkyl_counts_spells_cast_before_he_came()
    {
        var game = Start();
        Spell(game, "{1}");
        Enter(game, "Hurkyl, Master Wizard");
        Deck(game, "Rune:1:Instant Gem:1:Artifact Forest Forest Forest");
        Go(game, Step.End);
        Assert.Equal("Rune", HandOf(game));
    }

    [Theory]
    [InlineData("Clone")]
    [InlineData("Test")]
    public void Infinite_Reflection_gives_later_creatures_the_copied_ability_as_they_enter(string name)
    {
        var game = Start();
        var early = Foe(game, name: "Early");
        var adept = Enter(game, "Aether Adept");
        Assert.Equal(Zone.Hand, In(game, early));
        Wear(game, "Infinite Reflection", adept);
        var foe = Foe(game, 5, 5);
        Wants(game, "Foe");
        var later = name == "Clone" ? As(game, "Clone", "{3}{U}") : As(game, Body("Test"), "{1}{G}");
        Assert.Equal(("2/2 Blue Creature Human Wizard", Zone.Hand, "Aether Adept"), (Looks(game, later), In(game, foe), game.State.Object(later).Card.Name));
    }

    [Fact]
    public void Uldaros_Theorix_casts_an_X_spell_for_zero()
    {
        var game = Start(new Do("Blaze|P1"));
        Grave(game, "Blaze");
        Play(game, "Uldaros Theorix", "{3}{U}{B}{B}");
        Assert.Equal((20, 1), (Life(game, P1), game.Log.OfType<SpellCast>().Count() - 1));
    }

    [Fact]
    public void Endless_Evil_makes_a_Lhurgoyf_one_by_one()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Grave(game, Body("Ox"));
        var goyf = Put(game, "Lhurgoyf");
        Wear(game, "Endless Evil", goyf);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/4", "1/1"), (PT(game, goyf), PT(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Porcelain_Gallery_overrules_a_Lhurgoyf_and_leaves_what_pumps_it()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Grave(game, Body("Ox"));
        var goyf = Put(game, "Lhurgoyf");
        Half(game, "Dollmaker's Shop // Porcelain Gallery", "{4}{W}{W}", Game.BackFaceCast);
        Assert.Equal("1/1", PT(game, goyf));
        Wear(game, "Holy Strength", goyf);
        Assert.Equal("2/3", PT(game, goyf));
    }

    [Fact]
    public void Justice_grows_for_a_borrowed_permanent_that_goes_home()
    {
        var game = Start();
        Aim(game, "");
        var it = Enter(game, "Justice, Vance Astrovik");
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(("3/3", "Foe"), (PT(game, it), HandOf(game, P1)));
    }

    [Fact]
    public void Each_Toluz_returns_only_its_own_cards()
    {
        var game = Start();
        var it = Put(game, Named("Toluz, Clever Conductor") with { Supertypes = [] }, P0);
        Junk(game, name: "First");
        Settle(game);
        var first = ExileOf(game);
        var other = Put(game, Named("Toluz, Clever Conductor") with { Supertypes = [] }, P0);
        Dies(game, other);
        Assert.Contains(first, ExileOf(game));
        Dies(game, it);
        Assert.Contains(first, HandOf(game));
    }

    [Fact]
    public void The_Ozolith_takes_the_counters_of_two_that_die_at_once()
    {
        var game = Start();
        var it = Enter(game, "The Ozolith");
        Count(game, Mine(game), "+1/+1", 2);
        Count(game, Mine(game, name: "Other"), "+1/+1", 1);
        Count(game, Foe(game), "+1/+1", 4);
        As(game, "Wrath of God", "{2}{W}{W}");
        Assert.Equal(3, Counters(game, it));
    }

    [Fact]
    public void Koll_saves_one_whose_Aura_dies_beside_it()
    {
        var game = Start();
        Enter(game, "Koll, the Forgemaster");
        var mine = Mine(game);
        Wear(game, "Holy Strength", mine);
        As(game, "Wrath of God", "{2}{W}{W}");
        Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Fact]
    public void Breeches_and_her_double_choose_apart()
    {
        var game = Start();
        CardDefinition twin = Named("Breeches, Eager Pillager") with { Supertypes = [] };
        var (one, _) = (Put(game, twin, P0), Put(game, twin, P0));
        Words(game, P0, "treasure", "treasure");
        Declare(game, one);
        Assert.Equal(2, On(game, "Treasure"));
    }

    [Fact]
    public void The_One_Ring_wards_off_every_harm_but_the_loss_of_life()
    {
        var game = Start(null, new Do("P0"));
        Play(game, "The One Ring", "{4}");
        var foe = Foe(game);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(20, Life(game));
        Lose(game, 2);
        Assert.Equal(18, Life(game));
        Go(game, Step.Main2);
        Junk(game);
        As(game, "Mind Rot", "{2}{B}", by: P1);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Zada_spreads_a_spell_that_was_countered_meanwhile()
    {
        var game = Start(new Do("Zada, Hedron Grinder"), new Do("Giant Growth"));
        var it = Put(game, "Zada, Hedron Grinder");
        var mine = Mine(game);
        As(game, "Giant Growth", "{G}", settle: false);
        game.CheckStateAndTriggers();
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(("3/3", "5/5", 1), (PT(game, it), PT(game, mine), game.Log.OfType<Countered>().Count()));
    }
}
