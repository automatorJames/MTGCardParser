using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 134: a hundred and twenty cards with an ability that no other card has.</summary>
public sealed class Parcel134Tests : CardPlay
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

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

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

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type) with { Supertypes = ["Legendary"] };

    static void Poison(Game game, int count, PlayerId? who = null) => game.Emit(new PoisonChanged(who ?? P1, count));

    /// <summary>A game in which the first player has just this card for an opening hand, before the first turn.</summary>
    static Game Open(string card, bool yes)
    {
        IDecisionMaker[] agents = [new Do(yes: yes), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named(card), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 41))], agents, seed: 1, handSize: 1, shuffle: false);
        _agents.Add(game, agents);
        return game;
    }

    /// <summary>The cards a player has in exile with what they may be played for now: whether each may be cast for this mana (or played, if a land).</summary>
    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tide_Shaper_makes_a_land_an_Island_if_kicked_while_it_stays(bool kicked)
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = kicked ? As(game, "Tide Shaper", "{1}{U}") : Play(game, "Tide Shaper", "{U}");
        Assert.Equal(kicked ? ("2/2", "Colorless Land Island", "U") : ("1/1", "Colorless Land Plains", "W"), (PT(game, it), Looks(game, land), TapsFor(game, land)));
        if (!kicked) return;
        Turn(game, P1);
        Taken(game, it, P1);
        Assert.Equal(("1/1", "U"), (PT(game, it), TapsFor(game, land)));
        Dies(game, it);
        Assert.Equal(("Colorless Land Plains", "W"), (Looks(game, land), TapsFor(game, land)));
    }

    [Fact]
    public void Tide_Shaper_gone_before_its_trigger_resolves_changes_no_land()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = As(game, "Tide Shaper", "{1}{U}", settle: false);
        ResolveTop(game);
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal("Colorless Land Plains", Looks(game, land));
    }

    [Theory]
    [InlineData("", 0, "20:20", 0)]
    [InlineData("{B}", 0, "22:18", 0)]
    [InlineData("{R}", 0, "22:18", 0)]
    [InlineData("{B}{R}", 0, "24:18", 2)]
    [InlineData("{B}{B}", 1, "22:18", 0)]
    public void Archangel_of_Wrath_burns_once_for_each_kick(string more, int left, string lives, int burned)
    {
        var game = Start();
        var foe = Foe(game, 5, 5);
        Aim(game, "P1", "Foe");
        var it = As(game, Held(game, "Archangel of Wrath"), "{2}{W}{W}" + more, left: left);
        Assert.Equal((lives, burned, "3/4"), (Lives(game), Damage(game, foe), PT(game, it)));
        Assert.Equal("Flying,Lifelink", All(game, it, "Flying", "Lifelink"));
    }

    [Fact]
    public void Mirrorwing_Dragon_spreads_a_spell_over_its_casters_other_creatures()
    {
        var game = Start(new Do("Mirrorwing Dragon"));
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other"), Mine(game, name: "Veiled", keywords: "Shroud"), Foe(game)];
        var it = Play(game, "Mirrorwing Dragon", "{3}{R}{R}");
        As(game, "Giant Growth", "{G}");
        Assert.Equal("7/8,5/5,5/5,2/2,2/2", string.Join(",", mine.Prepend(it).Select(x => PT(game, x))));
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P0);
        Wants(game, "Mine");
        As(game, "Giant Growth", "{G}");
        Assert.Equal("4/5,5/5,2/2,2/2,2/2", string.Join(",", mine.Prepend(it).Select(x => PT(game, x))));
    }

    [Fact]
    public void Mirrorwing_Dragon_turns_an_opponents_Murder_on_their_own_creatures()
    {
        var game = Start(second: new Do("Mirrorwing Dragon"));
        var it = Put(game, "Mirrorwing Dragon");
        ObjectId[] all = [it, Mine(game), Foe(game), Foe(game, name: "Other")];
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal("Graveyard,Battlefield,Graveyard,Graveyard", Zones(game, all));
    }

    [Fact]
    public void Beamsplitter_Mage_sends_a_copy_to_one_other_creature_of_yours()
    {
        var game = Start(new Do("Beamsplitter Mage|Other"));
        var it = Play(game, "Beamsplitter Mage", "{U}{R}");
        As(game, "Giant Growth", "{G}");
        Assert.Equal("5/5", PT(game, it));
        ObjectId[] all = [it, Mine(game), Mine(game, name: "Other"), Mine(game, name: "Veiled", keywords: "Shroud"), Foe(game)];
        Turn(game, P0);
        As(game, "Giant Growth", "{G}");
        Assert.Equal("5/5,2/2,5/5,2/2,2/2", string.Join(",", all.Select(x => PT(game, x))));
        Assert.Equal("Mine,Other", Offer(game));
        Turn(game, P0);
        AimOf(game, P1, "Beamsplitter Mage");
        As(game, "Giant Growth", "{G}", by: P1);
        Assert.Equal("5/5,2/2,2/2,2/2,2/2", string.Join(",", all.Select(x => PT(game, x))));
    }

    [Fact]
    public void Kadenas_Silencer_turned_up_counters_their_abilities_and_nothing_else()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var (mine, theirs) = (Put(game, "Prodigal Sorcerer"), Put(game, "Prodigal Sorcerer", P1));
        var it = As(game, "Kadena's Silencer", "{3}", "face down");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, mine, "{T}", settle: false);
        As(game, "Shock", "{R}", by: P1, settle: false);
        Pay(game, theirs, "{T}", by: P1, settle: false);
        Assert.Equal(3, game.State.Stack.Count);
        Unmask(game, it, "{1}{U}");
        Assert.Equal(("18:19", "3/2"), (Lives(game), PT(game, it)));
        var second = Play(game, "Kadena's Silencer", "{1}{U}");
        Assert.Equal("2/1", PT(game, second));
    }

    [Fact]
    public void Combat_Calligrapher_sends_an_Inkling_along_when_its_opponent_is_attacked()
    {
        var game = Start();
        var it = Play(game, "Combat Calligrapher", "{3}{W}");
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other")];
        Declare(game, mine);
        Assert.Equal(("2/1 White Black Creature Inkling", "Flying", true, true), (Made(game), Kw(game, Tokens(game)[0].Id), Tokens(game)[0].Tapped, Tokens(game)[0].Attacking));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
        var (foe, ink) = (Foe(game), Foe(game, name: "Ink", type: "Inkling"));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe, ink));
        Assert.Empty(Tokens(game, P1));
        Assert.Single(Tokens(game));
        Assert.Equal("Flying", All(game, it, "Flying"));
    }

    [Fact]
    public void Combat_Calligrapher_leaves_an_attack_on_a_planeswalker_alone()
    {
        var game = Start();
        Put(game, "Combat Calligrapher");
        var mine = Mine(game);
        Of(game).At = Walker(game, owner: P1);
        Assert.Equal("Mine", Declare(game, mine));
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Pursued_Whale_gives_them_a_Pirate_that_drives_their_creatures_on()
    {
        var game = Start(second: new Do("Pursued Whale"));
        Foe(game);
        var it = Play(game, "Pursued Whale", "{5}{U}{U}");
        Assert.Equal(("8/8", "", "1/1 Red Creature Pirate"), (PT(game, it), Made(game), Made(game, P1)));
        var pirate = Tokens(game, P1)[0].Id;

        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (pirate, mine)));
        Turn(game, P1);
        Declare(game);
        Assert.Equal("1/1,2/2", string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => PT(game, x.Id)).Order()));

        game.Emit(new CombatEnded());
        Dies(game, pirate);
        Turn(game, P1);
        Assert.Equal("", Declare(game));
        As(game, "Lightning Bolt", "{3}{R}", by: P1);
        Assert.Equal(3, Damage(game, it));
        Wants(game, "P0", P1);
        As(game, Held(game, "Lightning Bolt", P1), "{3}{R}", by: P1, left: 3);
        Wants(game, "Pursued Whale");
        Assert.Equal(17, Life(game));
        As(game, Held(game, "Lightning Bolt"), "{3}{R}", left: 3);
        Assert.Equal(6, Damage(game, it));
    }

    [Fact]
    public void Ratadrabik_raises_your_other_legends_as_Zombies()
    {
        var game = Start();
        var it = Play(game, "Ratadrabik of Urborg", "{2}{W}{B}");
        var (queen, plain, theirs) = (Put(game, Legend("Queen", 5, 5, "Elf"), P0), Mine(game, type: "Zombie"), Put(game, Legend("King", 5, 5), P1));
        Assert.Equal((true, true, false), (Has(game, it, "Vigilance"), Has(game, plain, "Vigilance"), Has(game, queen, "Vigilance")));
        Count(game, queen, "+1/+1", 2);
        Dies(game, plain);
        Dies(game, theirs);
        Assert.Empty(Tokens(game));
        Dies(game, queen);
        var token = Tokens(game).Single();
        Assert.Equal(("2/2 Black Green Creature Elf Zombie", "Queen", 0, true), (Looks(game, token.Id), token.Card.Name, Now(game, token.Id).Supertypes.Count, Has(game, token.Id, "Vigilance")));
        Wants(game, "Ratadrabik of Urborg", P1);
        var bolt = As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, it), In(game, bolt)));
        As(game, Held(game, "Murder", P1), "{3}{B}{B}", by: P1, left: 2);

        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Icingdeath_leaves_its_tongue_as_an_Equipment_that_taps_a_defender()
    {
        var game = Start();
        var it = Play(game, "Icingdeath, Frost Tyrant", "{2}{W}{W}");
        Assert.Equal("4/3 Flying,Vigilance", Is(game, it));
        Dies(game, it);
        var tongue = Tokens(game).Single();
        Assert.Equal(("White Artifact Equipment", "Icingdeath, Frost Tongue", "Legendary"), (Looks(game, tongue.Id), tongue.Card.Name, string.Join(",", Now(game, tongue.Id).Supertypes)));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, tongue.Id, "{2}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Declare(game, mine);
        Assert.True(Tapped(game, foe));
    }

    [Fact]
    public void Ozox_leaves_Jumblebones_who_brings_him_back_to_hand()
    {
        var game = Start();
        var it = Play(game, "Ozox, the Clattering King", "{2}{B}");
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Strike(game);
        Dies(game, it);
        var bones = Tokens(game).Single();
        Assert.Equal(("2/1 Black Creature Skeleton", "Jumblebones", "Legendary", Zone.Graveyard), (Looks(game, bones.Id), bones.Card.Name, string.Join(",", Now(game, bones.Id).Supertypes), In(game, it)));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (bones.Id, foe)));
        Strike(game);
        game.MoveToZone(bones.Id, Zone.Exile);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rekindling_Phoenix_burns_up_its_spark_to_return(bool lies)
    {
        var game = Start();
        var it = Play(game, "Rekindling Phoenix", "{2}{R}{R}");
        Assert.Equal("4/3 Flying", Is(game, it));
        Dies(game, it);
        Assert.Equal("0/1 Red Creature Elemental", Made(game));
        if (!lies) game.MoveToZone(it, Zone.Exile);
        Turn(game, P1, Step.Upkeep);
        Assert.Single(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(lies ? (Zone.Battlefield, 0) : (Zone.Exile, 1), (In(game, it), Tokens(game).Count));
        if (!lies) return;
        Assert.Equal("4/3 Flying,Haste", Is(game, it));
        Turn(game, P1);
        Assert.Equal("4/3 Flying", Is(game, it));
    }

    [Fact]
    public void Historians_Boon_answers_the_last_chapter_with_an_Angel()
    {
        var game = Start();
        Play(game, "Historian's Boon", "{3}{W}");
        Assert.Equal("1/1 White Creature Soldier", Made(game));
        Charm(game, P1);
        Settle(game);
        var saga = Enter(game, "History of Benalia");
        string Angels() => string.Join(",", Tokens(game).Where(x => x.Card.Subtypes.Contains("Angel")).Select(x => Looks(game, x.Id) + " " + Kw(game, x.Id)));
        Assert.Equal(2, Tokens(game).Count(x => x.Card.Subtypes.Contains("Soldier")));
        Count(game, saga, "lore", 1 - Counters(game, saga, "lore"));
        Count(game, saga, "lore", 1);
        Assert.Equal((2, ""), (Counters(game, saga, "lore"), Angels()));
        Count(game, saga, "lore", 1);
        Assert.Equal(("4/4 White Creature Angel Flying,Vigilance", Zone.Graveyard), (Angels(), In(game, saga)));
        Put(game, "History of Benalia", P1);
        Count(game, game.State.Battlefield.Last().Id, "lore", 3);
        Assert.Equal("4/4 White Creature Angel Flying,Vigilance", Angels());
    }

    [Fact]
    public void Dinosaurs_on_a_Spaceship_send_a_Dinosaur_for_every_time_counter()
    {
        var game = Start();
        var it = Way(game, "Dinosaurs on a Spaceship", "{3}{R}{W}", "suspend");
        Assert.Equal((Zone.Exile, 4, 0), (In(game, it), Counters(game, it, "time"), Tokens(game).Count));
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2/2 Red White Creature Dinosaur", "Flying,Haste"), (Looks(game, Tokens(game).Single().Id).Replace("White Red", "Red White"), string.Join(",", Kw(game, Tokens(game)[0].Id).Split(',').Order())));
        for (var i = 0; i < 3; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 4, "7/7"), (In(game, it), Tokens(game).Count, PT(game, it)));
        Assert.Equal("3/3 Flying,Haste,Trample,Vigilance", $"{PT(game, Tokens(game)[0].Id)} {All(game, Tokens(game)[0].Id, "Flying", "Haste", "Trample", "Vigilance")}");
        Assert.Equal("Trample,Vigilance", All(game, it, "Trample", "Vigilance"));
    }

    [Fact]
    public void Dinosaurs_on_a_Spaceship_may_come_at_once()
    {
        var game = Start();
        ObjectId[] saurs = [Mine(game, type: "Dinosaur"), Mine(game), Foe(game, type: "Dinosaur")];
        Play(game, "Dinosaurs on a Spaceship", "{4}{R}{W}");
        Assert.Equal("3/3 Trample,Vigilance; 2/2; 2/2", string.Join("; ", saurs.Select(x => $"{PT(game, x)} {All(game, x, "Trample", "Vigilance")}".Trim())));
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Horizon_Explorer_finds_a_lander_by_attacking_and_lands_untapped()
    {
        var game = Start();
        var it = Play(game, "Horizon Explorer", "{2}{G}");
        var mine = Mine(game);
        Top(game, "Island");
        Declare(game, it, mine);
        Assert.Equal("Colorless Artifact Lander", Made(game));
        Strike(game);
        Of(game).At = Walker(game, owner: P1);
        Turn(game, P0);
        Declare(game, it, mine);
        Assert.Single(Tokens(game));
        Of(game).At = null;
        Strike(game);
        Turn(game, P0);
        Pay(game, Tokens(game)[0].Id, "{2}{T}", "sacrifice");
        Assert.Empty(Tokens(game));
        var land = game.State.Battlefield.Single(x => x.Card.Types.Contains("Land"));
        Assert.Equal((false, P0), (land.Tapped, land.Controller));
        Assert.True(Tapped(game, Enter(game, "Jungle Hollow", P1)));
    }

    [Fact]
    public void Zidane_borrows_a_creature_and_is_paid_when_it_goes_home()
    {
        var game = Start();
        var foe = Foe(game);
        Tire(game, foe);
        Play(game, "Zidane, Tantalus Thief", "{3}{R}{W}");
        Assert.Equal((P0, false, "Lifelink,Haste"), (Whose(game, foe), Tapped(game, foe), All(game, foe, "Lifelink", "Haste")));
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Settle(game);
        Assert.Equal((P1, "", "Colorless Artifact Treasure"), (Whose(game, foe), All(game, foe, "Lifelink", "Haste"), Made(game)));
        var mine = Mine(game);
        Taken(game, mine, P1);
        Assert.Equal(2, Tokens(game).Count);
        Taken(game, mine, P0);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Edgar_Markov_makes_a_Vampire_for_each_other_Vampire_spell()
    {
        var game = Start();
        var it = Play(game, "Edgar Markov", "{3}{R}{W}{B}");
        Assert.Empty(Tokens(game));
        Assert.Equal("4/4 FirstStrike,Haste", $"{PT(game, it)} {All(game, it, "FirstStrike", "Haste")}");
        var vampire = As(game, Body("Bat", type: "Vampire", cost: "{1}"), "{1}");
        Assert.Equal("1/1 Black Creature Vampire", Made(game));
        Turn(game, P1);
        As(game, Body("Bat", type: "Vampire", cost: "{1}"), "{1}", by: P1);
        Turn(game, P0);
        var bear = As(game, Body("Bear", cost: "{1}"), "{1}");
        Assert.Single(Tokens(game));
        Declare(game, it);
        Assert.Equal("5/5,3/3,2/2,2/2", string.Join(",", new[] { it, vampire, bear, Tokens(game)[0].Id }.Select(x => PT(game, x))));
        Strike(game);
        Go(game, Step.Main2);
        var last = As(game, Body("Bat", type: "Vampire", cost: "{1}"), "{1}", settle: false);
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((Zone.Battlefield, 1), (In(game, last), Tokens(game).Count));
    }

    [Fact]
    public void Tolls_of_War_raises_one_Ally_in_each_of_your_turns()
    {
        var game = Start();
        Play(game, "Tolls of War", "{W}{B}");
        var clue = Tokens(game).Single();
        Assert.Equal("Colorless Artifact Clue", Looks(game, clue.Id));
        Turn(game, P1);
        void Offering() { game.Sacrifice(P0, Stone(game)); Settle(game); }
        Offering();
        Assert.Single(Tokens(game));
        Turn(game, P0);
        Pay(game, clue.Id, "{2}", "sacrifice");
        Assert.Equal(("1/1 White Creature Ally", 1), (Made(game), Hand(game)));
        Offering();
        Assert.Single(Tokens(game));
        Turn(game, P0);
        game.Sacrifice(P1, Stone(game, P1));
        Settle(game);
        Assert.Single(Tokens(game));
        Offering();
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Autarch Mammoth", "{4}{G}{G}", 5, "3/3 Green Creature Elephant", 1)]
    [InlineData("Bridled Bighorn", "{3}{W}", 2, "1/1 White Creature Sheep", 0)]
    public void A_mount_attacking_while_saddled_brings_another(string name, string cost, int power, string made, int first)
    {
        var game = Start(new Do("Rider"));
        var it = Play(game, name, cost);
        Assert.Equal(first, Tokens(game).Count);
        Assert.Equal(name == "Bridled Bighorn", Has(game, it, "Vigilance"));
        var rider = Mine(game, power - 1, 5, "Weak");
        if (first == 1) game.Emit(new Tapped(Tokens(game)[0].Id));
        Assert.False(Offered(game, it, "", "saddle"));
        Declare(game, it);
        Strike(game);
        Assert.Equal(first, Tokens(game).Count);
        Turn(game, P0);
        rider = Mine(game, power, 5, "Rider");
        game.Emit(new Untapped(it));
        Pay(game, it, "", "saddle");
        Assert.True(Tapped(game, rider));
        Assert.Equal(first, Tokens(game).Count);
        Declare(game, it);
        Assert.Equal((first + 1, made), (Tokens(game).Count, Looks(game, Tokens(game)[^1].Id)));
    }

    [Fact]
    public void Saradoc_gathers_Halflings_and_is_helped_by_two_others()
    {
        var game = Start();
        var it = Play(game, "Saradoc, Master of Buckland", "{3}{W}");
        Assert.Equal("1/1 White Creature Halfling", Made(game));
        Assert.False(Offered(game, it));
        Come(game, Body("Big", 3, 1));
        Come(game, Body("Theirs", 1, 1), P1);
        Come(game, Body("Tok", 1, 1) with { IsToken = true });
        Assert.Equal(2, Tokens(game).Count);
        Come(game, Body("Small", 2, 5));
        Assert.Equal(3, Tokens(game).Count);
        Assert.Equal("2/4", PT(game, it));
        Pay(game, it);
        Assert.Equal(("4/4", true, false, 2), (PT(game, it), Has(game, it, "Lifelink"), Tapped(game, it), Tokens(game).Count(x => x.Tapped)));
        Turn(game, P1);
        Assert.Equal(("2/4", false), (PT(game, it), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Hidetsugu_burns_for_the_mana_value_of_a_card_he_exiles_and_lets_you_play_it()
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Hidetsugu, Devouring Chaos", "{3}{B}");
        var cards = Deck(game, "Ox:3 Island Elk:2");
        Pay(game, it, "{2}{R}{T}", "exile");
        Assert.Equal(("20:17", Zone.Exile), (Lives(game), In(game, cards[0])));
        Assert.Equal((false, true), (Playable(game, cards[0], "{2}"), Playable(game, cards[0], "{3}")));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{R}{T}", "exile");
        Assert.Equal(("20:17", true), (Lives(game), Playable(game, cards[1])));
        As(game, cards[0], "{3}");
        Assert.Equal(Zone.Battlefield, In(game, cards[0]));
        Turn(game, P0);
        Assert.False(Playable(game, cards[1]));
        var mine = Mine(game);
        Pay(game, it, "{B}", "sacrifice");
        Assert.Equal((Zone.Graveyard, "2"), (In(game, mine), Scried(game)));
    }

    [Fact]
    public void Giggling_Skitterspike_stings_when_it_attacks_blocks_or_is_aimed_at_by_a_spell()
    {
        var game = Start(new Do("Giggling Skitterspike"), new Do("Giggling Skitterspike"));
        var it = Play(game, "Giggling Skitterspike", "{4}");
        Assert.True(Has(game, it, "Indestructible"));
        As(game, "Giant Growth", "{G}");
        Assert.Equal("20:19", Lives(game));
        var wizard = Put(game, "Prodigal Sorcerer", P1);
        Pay(game, wizard, "{T}", by: P1);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P0);
        Pay(game, it, "{5}", "monstrosity");
        Assert.Equal("6/6", PT(game, it));
        Declare(game, it);
        Assert.Equal("20:13", Lives(game));
        Strike(game);
        Assert.Equal("20:7", Lives(game));
        var foe = Foe(game);
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Declare(game, foe);
        Blocks(game, (it, foe));

        Assert.Equal("20:1", Lives(game));
    }

    [Theory]
    [InlineData(Zone.Battlefield, false, 18)]
    [InlineData(Zone.Graveyard, true, 18)]
    [InlineData(Zone.Graveyard, false, 20)]
    [InlineData(Zone.Exile, true, 20)]
    [InlineData(Zone.Hand, true, 20)]
    public void Quakebringer_shakes_from_play_or_beside_a_Giant_from_the_graveyard(Zone zone, bool giant, int life)
    {
        var game = Start();
        if (giant) Mine(game, type: "Giant");
        Foe(game, type: "Giant");
        Put(game, "Quakebringer", zone: zone);
        Gain(game, 3, P1);
        Assert.Equal(zone == Zone.Battlefield ? 20 : 23, Life(game, P1));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life + (zone == Zone.Battlefield ? 0 : 3), 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Quakebringer_is_cast_from_the_hand_or_foretold()
    {
        var game = Start();
        Play(game, "Quakebringer", "{3}{R}{R}");
        Gain(game, 3);
        Gain(game, 3, P1);
        Assert.Equal("23:20", Lives(game));
        var told = Way(game, "Quakebringer", "{2}", "foretell");
        Assert.Equal(Zone.Exile, In(game, told));
        Assert.False(For(game, told, "{2}{R}{R}"));
        Turn(game, P0);
        Assert.False(For(game, told, "{1}{R}{R}"));
        As(game, told, "{2}{R}{R}");
        Assert.Equal(Zone.Battlefield, In(game, told));
    }

    [Theory]
    [InlineData("P0", 17, 18)]
    [InlineData("Mine", 20, 18)]
    [InlineData("Foe", 20, 20)]
    [InlineData("P1", 20, 17)]
    public void Leyline_of_Combustion_answers_what_aims_at_you_or_yours(string at, int mine, int theirs)
    {
        var game = Start(second: new Do(at));
        Mine(game, 5, 5);
        Foe(game, 5, 5);
        Play(game, "Leyline of Combustion", "{2}{R}{R}");
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal($"{mine}:{theirs}", Lives(game));
        Wants(game, "Mine");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal($"{mine}:{theirs}", Lives(game));
    }

    [Fact]
    public void Leyline_of_Combustion_burns_once_for_several_targets_and_also_for_an_ability()
    {
        var game = Start(second: new Do("P0|Mine|Other"));
        var (mine, other) = (Mine(game, 5, 5), Mine(game, 5, 5, "Other"));
        Put(game, "Leyline of Combustion");
        Turn(game, P1);
        As(game, "Arc Lightning", "{2}{R}", by: P1);

        Assert.Equal((18, 3), (Life(game, P1), 20 - Life(game) + Damage(game, mine) + Damage(game, other)));
        Pay(game, Put(game, "Prodigal Sorcerer", P1), "{T}", by: P1);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leyline_of_Combustion_may_begin_the_game_in_play(bool yes) =>
        Assert.Equal(yes ? Zone.Battlefield : Zone.Hand, Open("Leyline of Combustion", yes).State.Objects.Values.Single(x => x.Card.Name == "Leyline of Combustion").Zone);

    [Theory]
    [InlineData(3, 20, 0)]
    [InlineData(4, 16, 0)]
    [InlineData(6, 16, 0)]
    [InlineData(7, 16, 4)]
    public void Sarkhans_Unsealing_breathes_fire_for_big_creature_spells(int power, int life, int burned)
    {
        var game = Start(new Do("P1"));
        ObjectId[] foes = [Foe(game, 5, 5), Foe(game, 5, 5), Mine(game, 5, 5)];
        var walker = Walker(game, 6, P1);
        Play(game, "Sarkhan's Unsealing", "{3}{R}");
        As(game, Thing("Vehicle", "{1}", "Artifact") with { Power = 7, Toughness = 7 }, "{1}");
        Turn(game, P1);
        As(game, Body("Ox", power, 1, cost: "{1}"), "{1}", by: P1);
        Turn(game, P0);

        Assert.Equal("20:20", Lives(game));
        As(game, Body("Ox", power, 1, cost: "{1}"), "{1}");
        Assert.Equal(($"20:{life}", burned, burned, 0, 6 - burned), (Lives(game), Damage(game, foes[0]), Damage(game, foes[1]), Damage(game, foes[2]), Loyalty(game, walker)));
    }

    [Theory]
    [InlineData("Gob|Hob|Mine", "7/7", 16)]
    [InlineData("Mine", "5/5", 20)]
    [InlineData("", "4/4", 20)]
    public void Voracious_Dragon_burns_twice_for_each_Goblin_it_ate(string eaten, string size, int life)
    {
        var game = Start(new Do("P1"));
        ObjectId[] mine = [Mine(game, name: "Gob", type: "Goblin"), Mine(game, name: "Hob", type: "Goblin"), Mine(game)];
        Say(game, "sacrifice", eaten);
        var it = Play(game, "Voracious Dragon", "{3}{R}{R}");
        Assert.Equal((size, life, true), (PT(game, it), Life(game, P1), Has(game, it, "Flying")));
        Assert.Equal(eaten == "" ? 3 : 3 - eaten.Split('|').Length, mine.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData("{1}{U}", 16)]
    [InlineData("{5}{U}{U}", 14)]
    public void Sea_Gate_Stormcaller_copies_the_next_cheap_spell(string mana, int life)
    {
        var game = Start(new Do("P1"));
        var it = mana == "{1}{U}" ? Play(game, "Sea Gate Stormcaller", mana) : As(game, "Sea Gate Stormcaller", mana);
        As(game, "Arc Lightning", "{2}{R}");
        Assert.Equal(17, Life(game, P1));
        Dies(game, it);
        As(game, "Shock", "{R}", by: P1);
        Gain(game, 3 - 20 + 20, P1);
        Assert.Equal(20, Life(game, P1));
        As(game, "Shock", "{R}");
        Assert.Equal(life, Life(game, P1));
        As(game, "Shock", "{R}");
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void Sea_Gate_Stormcaller_lets_the_copy_aim_elsewhere_and_waits_no_longer_than_the_turn()
    {
        var game = Start();
        var foe = Foe(game, 5, 5);
        Play(game, "Sea Gate Stormcaller", "{1}{U}");
        Aim(game, "P1", "Foe");
        As(game, "Shock", "{R}");
        Assert.Equal((18, 2), (Life(game, P1), Damage(game, foe)));
        Turn(game, P0);
        Play(game, "Sea Gate Stormcaller", "{1}{U}");
        Turn(game, P0);
        Wants(game, "P1");
        As(game, "Shock", "{R}");
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Grave_Betrayal_brings_their_dead_over_to_you()
    {
        var game = Start();
        Play(game, "Grave Betrayal", "{5}{B}{B}");
        var (foe, mine, gone, back) = (Foe(game), Mine(game), Foe(game, name: "Gone"), Put(game, Golem("Steel"), P1));
        foreach (var id in new[] { foe, mine, gone, back }) Dies(game, id);
        game.MoveToZone(gone, Zone.Exile);
        Assert.Equal("Graveyard,Graveyard,Exile,Graveyard", Zones(game, foe, mine, gone, back));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Graveyard,Exile,Battlefield", Zones(game, foe, mine, gone, back));
        Assert.Equal(("3/3 Black Green Creature Bear Zombie", 1, P0), (Looks(game, foe), Counters(game, foe), Whose(game, foe)));
        Assert.Equal("3/3 Black Artifact Creature Golem Zombie", Looks(game, back));
    }

    [Fact]
    public void Basalt_Golem_petrifies_what_blocks_it()
    {
        var game = Start();
        var it = Play(game, "Basalt Golem", "{5}");
        ObjectId[] foes = [Put(game, Golem(), P1), Foe(game, 1, 3), Foe(game, 1, 1, "Small")];
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foes[0], it), (foes[1], it)));
        Assert.Equal(Zone.Battlefield, In(game, foes[1]));
        Strike(game);
        Assert.Equal((Zone.Graveyard, "0/2 Colorless Artifact Creature Wall", "", true), (In(game, foes[1]), Made(game, P1), Made(game), Has(game, Tokens(game, P1)[0].Id, "Defender")));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("Small", Blocks(game, (foes[2], it)));
        Strike(game);
        Assert.Equal((Zone.Graveyard, 1), (In(game, foes[2]), Tokens(game, P1).Count));
    }

    [Fact]
    public void Teferis_Imp_costs_a_card_as_it_goes_and_brings_one_as_it_comes()
    {
        var game = Start();
        var it = Play(game, "Teferi's Imp", "{2}{U}");
        Assert.Equal("Flying", All(game, it, "Flying"));
        Junk(game);
        Junk(game);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((false, 2), (game.State.Object(it).PhasedOut, Hand(game)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((true, 1, "0-1"), (game.State.Object(it).PhasedOut, Hand(game), Flow(game)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((false, 2, "1-1"), (game.State.Object(it).PhasedOut, Hand(game), Flow(game)));
    }

    /// <summary>How many flips in a row the next coins win.</summary>
    static int Streak(Game game)
    {
        var coins = game.Rng.Copy();
        var won = 0;
        while (coins.Next(2) == 0) won++;
        return won;
    }

    static string FaceDown(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.FaceDown && x.Controller == (of ?? P0)).Select(x => PT(game, x.Id)));

    [Theory]
    [InlineData("{2}{G}")]
    [InlineData("{2}{W}")]
    public void Ms_Marvel_draws_once_a_turn_for_the_hits_of_stretched_creatures(string cost)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = As(game, "Ms. Marvel, Elastic Ally", cost);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("4/2", "2/2", "2/2", true), (PT(game, mine), PT(game, other), PT(game, it), Has(game, it, "Reach")));
        Fight(game, [other, it]);
        Assert.Equal(0, Hand(game));
        Count(game, other, "+1/+1", 1);
        Combat(game, Step.Main2, []);
        game.Emit(new Untapped(other));
        Fight(game, [mine, other]);
        Assert.Equal(1, Hand(game));
        Count(game, foe, "+1/+1", 1);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0);
        game.Emit(new Untapped(other));
        game.Emit(new Untapped(foe));
        Fight(game, [other], (foe, other));

        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Zndrsplt_draws_for_each_flip_anyone_wins(bool theirs)
    {
        var game = Start();
        if (theirs) Put(game, "Zndrsplt, Eye of Wisdom");
        Top(game, "Okaun, Eye of Chaos");
        if (theirs) Put(game, "Okaun, Eye of Chaos", P1);
        else Assert.Equal((Zone.Battlefield, "Okaun, Eye of Chaos"), (In(game, Play(game, "Zndrsplt, Eye of Wisdom", "{4}{U}")), HandOf(game)));
        if (theirs) Turn(game, P1);
        Toss(game, true);
        var (won, had) = (Streak(game), Hand(game));
        Go(game, Step.BeginCombat);
        Assert.InRange(won, 1, 30);
        Assert.Equal((had + won, 0), (Hand(game), Hand(game, P1)));
        if (theirs) return;
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(had + won, Hand(game));
        Turn(game, P0);
        Toss(game, false);
        Go(game, Step.BeginCombat);
        Assert.Equal(had + won, Hand(game));
    }

    [Theory]
    [InlineData("you")]
    [InlineData("walker")]
    [InlineData("they")]
    public void Tenuous_Truce_gives_both_a_card_until_someone_attacks(string who)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Tenuous Truce", "{1}{W}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        Go(game, Step.End);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1, Step.End);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Turn(game, who == "they" ? P1 : P0);
        if (who == "walker") Of(game).At = Walker(game, owner: P1);
        Declare(game, who == "they" ? foe : mine);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Strike(game);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Skullsnatcher_exiles_up_to_two_cards_from_the_graveyard_of_the_one_it_hit()
    {
        var game = Start(new Do("Ox|Elk"));
        var (mine, ox, elk, gnu, own) = (Mine(game), Grave(game, Body("Ox"), P1), Grave(game, Trick(name: "Elk"), P1), Grave(game, Body("Gnu"), P1), Grave(game, Body("Ox")));
        var it = Held(game, "Skullsnatcher");
        Declare(game, mine);
        Blocks(game);
        Pay(game, it, "{B}", "ninjutsu");
        Assert.Equal((Zone.Hand, true), (In(game, mine), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal(("Exile,Exile,Graveyard,Graveyard", 18, "Elk,Gnu,Ox"), (Zones(game, ox, elk, gnu, own), Life(game, P1), Offer(game)));
        Turn(game, P0);
        Say(game, "", "");
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((Zone.Graveyard, 16), (In(game, gnu), Life(game, P1)));
        Go(game, Step.Main2);
        Play(game, "Skullsnatcher", "{1}{B}");
    }

    [Theory]
    [InlineData("Ox|Elk", 2)]
    [InlineData("Ox", 1)]
    [InlineData("", 0)]
    public void The_Temporal_Anchor_exiles_from_the_bottom_what_you_scry_there_to_play_it_in_your_turn(string down, int count)
    {
        var game = Start();
        var it = Play(game, "The Temporal Anchor", "{3}{U}{U}{U}");
        var cards = Deck(game, "Ox:3:Instant Elk:1 Gnu:1");
        Say(game, "scry", down);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", ExileOf(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2", string.Join(",", down.Split('|').Order())), (Scried(game), ExileOf(game)));

        Assert.Equal(count, game.P0().Exile.Count);
        if (count < 2) return;
        Assert.Equal((false, true), (Playable(game, cards[0], "{2}"), Playable(game, cards[0], "{3}")));
        Assert.False(Playable(game, cards[0], "{3}", P1));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{3}"));
        Turn(game, P0);
        As(game, cards[1], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
        Dies(game, it);
        Assert.False(Playable(game, cards[0], "{3}"));
    }

    [Fact]
    public void Hedonists_Trove_plays_their_graveyard_one_spell_a_turn()
    {
        var game = Start(new Do("P1"));
        var (ox, elk, land, own) = (Grave(game, Body("Ox", cost: "{1}"), P1), Grave(game, Trick("{1}", "Instant", "Elk"), P1), Grave(game, "Island", P1), Grave(game, Body("Own")));
        var it = Play(game, "Hedonist's Trove", "{5}{B}{B}");
        Assert.Equal("Exile,Exile,Exile,Graveyard", Zones(game, ox, elk, land, own));
        Assert.Equal((false, true, true), (Playable(game, ox), Playable(game, ox, "{1}"), Playable(game, land)));
        As(game, ox, "{1}");
        Assert.Equal((Zone.Battlefield, P0, false), (In(game, ox), Whose(game, ox), Playable(game, elk, "{1}")));
        LandFrom(game, land);
        Assert.Equal((Zone.Battlefield, P0), (In(game, land), Whose(game, land)));
        Turn(game, P1);
        Assert.Equal((true, false), (Playable(game, elk, "{1}"), Playable(game, elk, "{1}", P1)));
        Dies(game, it);
        Assert.False(Playable(game, elk, "{1}"));
    }

    [Theory]
    [InlineData("{2}{3}{W}", "Exile,Exile,Battlefield,Graveyard")]
    [InlineData("{1}{3}{W}", "Exile,Graveyard,Battlefield,Graveyard")]
    [InlineData("{3}{W}", "Battlefield,Graveyard,Battlefield,Graveyard")]
    public void Aurelias_Vindicator_turned_up_exiles_up_to_x_creatures_till_it_leaves(string mana, string gone)
    {
        var game = Start(new Do("Foe|Dead"));
        ObjectId[] all = [Foe(game), Grave(game, Body("Dead")), Mine(game), Grave(game, Trick())];
        var it = As(game, "Aurelia's Vindicator", "{3}", "face down");
        Assert.Equal(("2/2", true), (PT(game, it), Now(game, it).Keywords.Any(x => x.StartsWith("Ward"))));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal((gone, "4/2", "Flying,Lifelink"), (Zones(game, all), PT(game, it), All(game, it, "Flying", "Lifelink")));
        Dies(game, it);
        Assert.Equal(gone.Replace("Exile", "Hand"), Zones(game, all));
        Assert.Equal(gone.StartsWith("Exile") ? 1 : 0, Hand(game, P1));
    }

    [Fact]
    public void Aurelias_Vindicator_cast_face_up_exiles_nothing_and_has_ward()
    {
        var game = Start(second: new Do("Aurelia's Vindicator"));
        var foe = Foe(game);
        var it = Play(game, "Aurelia's Vindicator", "{2}{W}{W}");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Renewed_Solidarity_doubles_the_new_tokens_of_its_type()
    {
        var game = Start(new Do(says: "Goblin"));
        var old = Token(game, name: "Old");
        Turn(game, P0);
        Play(game, "Renewed Solidarity", "{2}{W}");
        var (one, two) = (Token(game, name: "One"), Token(game, name: "Two", power: 3));
        Put(game, Body("Elf", type: "Elf") with { IsToken = true }, P0);
        Token(game, P1, "Theirs");
        Mine(game, type: "Goblin");
        Assert.Equal("2/1,2/1,4/1", string.Join(",", new[] { old, one, two }.Select(x => PT(game, x))));
        Go(game, Step.End);
        Assert.Equal((1, 2, 2, 1, 1), (On(game, "Old"), On(game, "One"), On(game, "Two"), On(game, "Elf"), On(game, "Mine")));
        Assert.Equal((1, 0), (On(game, "Theirs", P1), On(game, "Theirs")));
        Turn(game, P1, Step.End);
        Assert.Equal(2, On(game, "One"));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("")]
    public void Riptide_Gearhulk_slips_a_permanent_third_from_the_top(string wants)

    {
        var game = Start(new Do("Foe"));
        if (wants == "") Say(game, "target", "");
        var (foe, other, land) = (Foe(game), Stone(game, P1, "Rock"), Put(game, "Plains", P1));

        Deck(game, "Ox:3 Elk:3 Gnu:3", P1);
        var it = Play(game, "Riptide Gearhulk", "{1}{W}{W}{U}{U}");
        Assert.Equal(wants == "" ? "Ox,Elk,Gnu" : "Ox,Elk,Foe,Gnu", TopOf(game, wants == "" ? 3 : 4, P1));
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, "Foe,Rock"), (In(game, other), In(game, land), Offer(game)));
        As(game, Trick(), "{1}");
        Assert.Equal(("3/6", true, wants == ""), (PT(game, it), Has(game, it, "DoubleStrike"), In(game, foe) == Zone.Battlefield));
    }

    [Theory]
    [InlineData("Rogue", true)]
    [InlineData("Sphinx", true)]
    [InlineData("Bear", false)]
    public void Enigma_Thief_returns_a_permanent_of_theirs_and_prowls_after_a_Rogue(string type, bool prowls)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine, land) = (Foe(game), Mine(game, type: type), Put(game, "Plains", P1));
        Stone(game, P1);
        var it = Held(game, "Enigma Thief");
        Assert.False(For(game, it, "{3}{U}"));
        Fight(game, [mine]);
        Go(game, Step.Main2);
        Assert.Equal(prowls, For(game, it, "{3}{U}", "with prowl"));
        if (prowls) As(game, it, "{3}{U}", "with prowl");
        else As(game, it, "{5}{U}{U}");
        Assert.Equal(("Battlefield,Hand,Battlefield", "Foe,Stone", true), (Zones(game, it, foe, land), Offer(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Jadelight_Spelunker_explores_x_times()
    {
        var game = Start();
        var cards = Deck(game, "Ox:3 Island Elk:3 Gnu:3");
        Say(game, "Elk", "no");
        var it = As(game, "Jadelight Spelunker", "{3}{G}");
        Assert.Equal(("3/3", "Graveyard,Hand,Library,Library"), (PT(game, it), Zones(game, cards)));
        Assert.Equal("Elk", TopOf(game, 1));
        var none = As(game, "Jadelight Spelunker", "{G}");
        Assert.Equal(("1/1", Zone.Library), (PT(game, none), In(game, cards[2])));
    }

    [Fact]
    public void Aven_Riftwatcher_gives_life_as_it_comes_and_as_it_vanishes()
    {
        var game = Start();
        var it = Play(game, "Aven Riftwatcher", "{2}{W}");
        Assert.Equal((3, "22:20", "2/3", true), (Counters(game, it, "time"), Lives(game), PT(game, it), Has(game, it, "Flying")));
        Turn(game, P1, Step.Upkeep);
        for (var i = 0; i < 2; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, "22:20"), (Counters(game, it, "time"), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "24:20"), (In(game, it), Lives(game)));
        var second = Enter(game, "Aven Riftwatcher");
        game.MoveToZone(second, Zone.Hand);
        Settle(game);
        Assert.Equal("28:20", Lives(game));
    }

    [Fact]
    public void Circle_of_Confinement_feeds_on_the_namesakes_of_the_Vampire_it_holds()
    {
        var game = Start();
        var (foe, big, mine) = (Foe(game, name: "Bat", type: "Vampire", cost: "{3}"), Foe(game, name: "Big", cost: "{4}"), Mine(game));
        var it = Play(game, "Circle of Confinement", "{1}{W}");
        Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, big), In(game, mine)));
        var bat = Body("Bat", type: "Vampire", cost: "{1}");
        As(game, bat, "{1}");
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        As(game, bat with { Name = "Rat" }, "{1}", by: P1);
        As(game, bat with { Subtypes = ["Bear"] }, "{1}", by: P1);
        Assert.Equal("20:20", Lives(game));
        As(game, bat, "{1}", by: P1);
        Assert.Equal("22:20", Lives(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
        As(game, bat, "{1}", by: P1);
        Assert.Equal("22:20", Lives(game));
    }

    [Fact]
    public void Galea_equips_from_the_top_of_the_library()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Galea, Kindler of Hope", "{1}{G}{W}{U}");
        Assert.Equal("4/4 Vigilance", Is(game, it));
        var ox = Top(game, Body("Ox", cost: "{1}"));
        Settle(game);

        Assert.Equal((false, true), (Playable(game, ox, "{1}"), !HiddenInformation.Hidden(game.State, P0).Contains(ox) && HiddenInformation.Hidden(game.State, P1).Contains(ox)));
        var sword = Top(game, "Bonesplitter");
        Assert.Equal((false, true), (Playable(game, sword), Playable(game, sword, "{1}")));
        As(game, sword, "{1}");
        Assert.Equal((mine, "4/2"), (game.State.Object(sword).AttachedTo, PT(game, mine)));
        var aura = Top(game, "Holy Strength");
        As(game, aura, "{W}");
        Assert.Equal("5/4", PT(game, mine));
        var held = As(game, "Bonesplitter", "{1}");
        Assert.Null(game.State.Object(held).AttachedTo);
        var last = Top(game, "Bonesplitter");
        Dies(game, it);
        Assert.False(Playable(game, last, "{1}"));
    }

    [Fact]
    public void Mindless_Conscription_raises_the_dead_at_once_and_at_each_third_draw()
    {
        var game = Start();
        Play(game, "Mindless Conscription", "{2}{B}");
        Assert.Equal("3/3 Black Creature Army Zombie", Made(game));
        Draws(game, 2);
        Draws(game, 3, P1);
        Assert.Equal("3/3 Black Creature Army Zombie", Made(game));
        Draws(game, 1);
        Assert.Equal("6/6 Black Creature Army Zombie", Made(game));
        Draws(game, 1);
        Assert.Equal("6/6 Black Creature Army Zombie", Made(game));
        Turn(game, P1);
        Draws(game, 3);
        Assert.Equal("9/9 Black Creature Army Zombie", Made(game));
    }

    [Fact]
    public void Warg_Rider_amasses_Orcs_that_have_menace()
    {
        var game = Start();
        var (goblin, mine, foe) = (Mine(game, type: "Goblin"), Mine(game), Foe(game, type: "Orc"));
        var it = Play(game, "Warg Rider", "{4}{B}");
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("2/2 Black Creature Army Orc", true), (Made(game), Has(game, Tokens(game)[0].Id, "Menace")));
        Assert.Equal((true, true, false, false), (Has(game, it, "Menace"), Has(game, goblin, "Menace"), Has(game, mine, "Menace"), Has(game, foe, "Menace")));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("4/4 Black Creature Army Orc", Made(game));
        var army = Mine(game, 1, 1, "Troop", "Army Zombie");
        Say(game, "", "Troop");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("4/4 Black Creature Army Orc", "3/3 Green Creature Army Orc Zombie"), (Made(game), Looks(game, army)));
    }

    [Fact]
    public void Prowler_connives_as_another_Villain_comes()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Prowler, Clawed Thief", "{1}{U}{B}");
        Assert.Equal(("0-0", "2/3 Menace"), (Flow(game), Is(game, it)));
        Deck(game, "Ox:3 Island Elk:3");
        Come(game, Body("Hero", type: "Hero"));
        Come(game, Body("Crook", type: "Villain"), P1);
        Assert.Equal("0-0", Flow(game));
        Come(game, Body("Crook", type: "Villain"));
        Assert.Equal(("1-1", "3/4", "Ox"), (Flow(game), PT(game, it), GraveOf(game)));
        Come(game, Body("Crook", type: "Villain"));
        Assert.Equal(("2-2", "3/4", "Island,Ox"), (Flow(game), PT(game, it), GraveOf(game)));
    }

    [Fact]
    public void Arashin_War_Beast_manifests_once_for_all_the_blockers_it_hurts()
    {
        var game = Start();
        var it = Play(game, "Arashin War Beast", "{5}{G}{G}");
        ObjectId[] foes = [Foe(game), Foe(game, name: "Other"), Foe(game, 1, 1, "Third")];
        var cards = Deck(game, "Ox:2 Elk:3");
        Declare(game, it);
        Blocks(game, (foes[0], it), (foes[1], it));
        Strike(game);
        Assert.Equal(("2/2", "Battlefield,Library", 20), (FaceDown(game), Zones(game, cards), Life(game, P1)));
        Unmask(game, cards[0], "{2}");
        Assert.Equal(("", 1), (FaceDown(game), On(game, "Ox")));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(("", 14), (FaceDown(game), Life(game, P1)));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Declare(game, foes[2]);
        Blocks(game, (it, foes[2]));
        Strike(game);
        Assert.Equal((Zone.Graveyard, ""), (In(game, foes[2]), FaceDown(game)));
    }

    [Fact]
    public void Path_of_Discovery_has_each_creature_of_yours_explore()
    {
        var game = Start();
        Play(game, "Path of Discovery", "{3}{G}");
        var cards = Deck(game, "Ox:3 Island Elk:3");
        Come(game, Body("Theirs"), P1);
        Stone(game);
        Settle(game);
        Assert.Equal("Library,Library,Library", Zones(game, cards));
        var first = Come(game, Body("First"));
        var second = Come(game, Body("Second") with { IsToken = true });
        Assert.Equal(("3/3", "2/2", "Graveyard,Hand,Library"), (PT(game, first), PT(game, second), Zones(game, cards)));
    }

    [Theory]
    [InlineData("Big|Small", 2)]
    [InlineData("Huge", 0)]
    [InlineData("Big|Small|Mid", 0)]
    public void Mighty_Servant_of_Leuk_o_draws_two_if_exactly_two_crewed_it(string crew, int drawn)
    {
        var game = Start();
        ObjectId[] mine = [Mine(game, 3, 3, "Big"), Mine(game, 1, 1, "Small"), Mine(game, 4, 4, "Huge"), Mine(game, 2, 2, "Mid")];
        var it = Play(game, "Mighty Servant of Leuk-o", "{3}");
        Say(game, "crew", crew);
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it, "", "crew");
        Assert.Equal((crew.Split('|').Length, "6/6", true), (mine.Count(x => Tapped(game, x)), PT(game, it), Has(game, it, "Trample")));
        Fight(game, [it]);
        Assert.Equal((drawn, 14), (Hand(game), Life(game, P1)));
        Turn(game, P0);
        foreach (var x in mine) game.Emit(new Untapped(x));
        game.Emit(new Untapped(it));
        Say(game, "crew", "Huge");
        Pay(game, it, "", "crew");
        Say(game, "crew", "Big|Small");
        Pay(game, it, "", "crew");
        Fight(game, [it]);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(1, Zone.Graveyard)]
    [InlineData(0, Zone.Battlefield)]
    public void Mighty_Servant_of_Leuk_o_wards_for_a_discarded_card(int held, Zone to)
    {
        var game = Start(second: new Do("Mighty Servant of Leuk-o"));
        var it = Put(game, "Mighty Servant of Leuk-o");
        for (var i = 0; i < held; i++) Junk(game, P1);
        As(game, "Shatter", "{1}{R}", by: P1);
        Assert.Equal((to, 0), (In(game, it), Hand(game, P1)));
    }

    [Fact]
    public void Mask_of_the_Schemer_connives_for_the_damage_dealt()
    {
        var game = Start(new Do("Ox|Island|Elk"));
        var mine = Mine(game, 3, 3);
        var it = Play(game, "Mask of the Schemer", "{2}{U}");
        Pay(game, it, "{2}", "equip");
        Junk(game);
        Deck(game, "Ox:3 Island Elk:3 Gnu:3");
        Fight(game, [mine]);
        Assert.Equal(("3-3", "5/5", "Elk,Island,Ox", "Junk"), (Flow(game), PT(game, mine), GraveOf(game), HandOf(game)));
        Fight(game, [Foe(game)]);
        Assert.Equal("3-3", Flow(game));
    }

    [Fact]
    public void Kotis_casts_what_he_exiles_within_the_damage_he_dealt()
    {
        var game = Start(new Do("Ox|Gnu"));
        var it = Play(game, "Kotis, the Fangkeeper", "{1}{B}{G}{U}");
        Assert.Equal("2/1 Indestructible", Is(game, it));
        Count(game, it, "+1/+1", 2);
        var cards = Deck(game, "Ox:4 Elk:5 Plains Gnu:1 Cat:1", P1);
        Fight(game, [it]);
        Assert.Equal(("Battlefield,Exile,Exile,Battlefield,Library", P0, P0), (Zones(game, cards), Whose(game, cards[0]), Whose(game, cards[3])));
        Assert.False(Playable(game, cards[1], "{5}"));
    }

    [Fact]
    public void One_with_the_Kami_frees_spirits_as_a_modified_creature_dies()
    {
        var game = Start(new Do("Mine"));
        var (mine, plain, other, foe) = (Mine(game, 3, 3), Mine(game, name: "Plain"), Mine(game, name: "Other"), Foe(game));
        var it = Put(game, "One with the Kami", P0, Zone.Hand);
        Turn(game, P1);
        As(game, it, "{3}{G}");
        Assert.Equal((mine, "Mine,Other,Plain"), (game.State.Object(it).AttachedTo, Offer(game)));
        Count(game, other, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Dies(game, plain);
        Dies(game, foe);
        Assert.Empty(Tokens(game));
        Dies(game, other);
        Assert.Equal((3, "1/1 Colorless Creature Spirit"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id)));
        Dies(game, mine);
        Assert.Equal((6, Zone.Graveyard), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Myrel_silences_them_in_your_turn_and_musters_Soldiers()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var (wizard, bolt, clue) = (Put(game, "Prodigal Sorcerer", P1), Held(game, "Lightning Bolt", P1), Put(game, "Icy Manipulator", P1));
        Assert.Equal((true, true, true), (Offered(game, wizard, by: P1), For(game, bolt, "{R}", by: P1), Offered(game, clue, "{1}", by: P1)));
        var it = Play(game, "Myrel, Shield of Argive", "{3}{W}");
        Assert.Equal((false, false, false), (Offered(game, wizard, by: P1), For(game, bolt, "{R}", by: P1), Offered(game, clue, "{1}", by: P1)));
        var land = Put(game, "Evolving Wilds", P1);
        Assert.True(Offered(game, land, by: P1));
        Put(game, "Prodigal Sorcerer");
        Mine(game, type: "Soldier");
        Foe(game, type: "Soldier");
        Declare(game, it);
        Assert.Equal((2, "1/1 Colorless Artifact Creature Soldier"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal((true, true), (Offered(game, wizard, by: P1), For(game, bolt, "{R}", by: P1)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(6, Tokens(game).Count);
    }

    [Fact]
    public void Fell_Beast_of_Mordor_drains_for_its_counters_as_it_comes_and_as_it_attacks()
    {
        var game = Start(new Do("P1"));
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other"), Mine(game, name: "Kept")];
        Say(game, "sacrifice", "Mine|Other");
        var it = Play(game, "Fell Beast of Mordor", "{2}{B}{B}");
        Assert.Equal(("5/5", "22:18", "Graveyard,Graveyard,Battlefield", true), (PT(game, it), Lives(game), Zones(game, mine), Has(game, it, "Flying")));
        Count(game, it, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal("25:15", Lives(game));
        Strike(game);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Combat(game, Step.BeginCombat, [it]);
        foreach (var agent in new[] { P0, P1 }) Of(game, agent).Rest.Attacking = [it];
        game.Emit(new Tapped(it));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal("28:6", Lives(game));
    }

    [Fact]
    public void Alandra_dreams_a_Drake_and_lifts_them_all_at_the_fifth_card()
    {
        var game = Start();
        var it = Play(game, "Alandra, Sky Dreamer", "{2}{U}{U}");
        var (drake, other, foe) = (Mine(game, type: "Drake"), Mine(game), Foe(game, type: "Drake"));
        Draws(game, 1);
        Assert.Empty(Tokens(game));
        Draws(game, 1);
        Assert.Equal(("2/2 Blue Creature Drake", "Flying"), (Made(game), Kw(game, Tokens(game)[0].Id)));
        Draws(game, 2);
        Draws(game, 5, P1);
        Assert.Equal("2/4", PT(game, it));
        Draws(game, 1);
        Assert.Equal("7/9,7/7,7/7,2/2,2/2", string.Join(",", new[] { it, drake, Tokens(game).Single().Id, other, foe }.Select(x => PT(game, x))));
        Draws(game, 1);
        Assert.Equal("7/9", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Theory]
    [InlineData(1, 19)]
    [InlineData(4, 16)]
    public void The_Speed_Demon_pays_you_cards_for_life_by_your_speed(int speed, int life)
    {
        var game = Start();
        var it = Play(game, "The Speed Demon", "{3}{B}{B}");
        Assert.Equal((1, "5/5", "Flying,Trample"), (game.P0().Speed, PT(game, it), All(game, it, "Flying", "Trample")));
        if (speed > 1) game.Emit(new SpeedChanged(P0, speed, game.State.Turn));
        Turn(game, P1, Step.End);
        Assert.Equal((0, 20), (Hand(game), Life(game)));
        Turn(game, P0, Step.End);
        Assert.Equal((speed, $"{life}:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Touch_of_Moonglove_poisons_a_blade_and_bleeds_the_controller_of_what_it_kills()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, other) = (Mine(game, 1, 9), Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        As(game, "Touch of Moonglove", "{B}");
        Assert.Equal("2/9 Deathtouch", Is(game, mine));
        Dies(game, other);
        Assert.Equal("20:20", Lives(game));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Strike(game);
        Assert.Equal((Zone.Graveyard, "20:18"), (In(game, foe), Lives(game)));
        Turn(game, P1);
        Assert.Equal("1/9", Is(game, mine));
        var last = Foe(game, 1, 1, "Last");
        Hit(game, mine, last, 1);
        Assert.Equal((Zone.Graveyard, "20:18"), (In(game, last), Lives(game)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    public void Shah_of_Naar_Isle_kept_by_its_echo_offers_them_cards(bool pays, int cards)
    {
        var game = Start(new Do(yes: pays), new Do(number: cards));
        var it = Play(game, "Shah of Naar Isle", "{3}{R}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Trample")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((pays ? Zone.Battlefield : Zone.Graveyard, cards, 0), (In(game, it), Hand(game, P1), Hand(game)));
        if (pays) Assert.Equal(3, Of(game, P1).Asked.OfType<ChooseNumber>().Single().Max);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(cards, Hand(game, P1));
    }

    [Fact]
    public void Lazav_takes_the_shape_of_what_falls_into_their_graveyard()
    {
        var game = Start();
        var it = Play(game, "Lazav, Dimir Mastermind", "{U}{U}{B}{B}");
        Assert.Equal("3/3 Hexproof", Is(game, it));
        Dies(game, Mine(game, 7, 7));
        Dies(game, Token(game, P1));
        game.Discard(P1, Held(game, Trick(), P1));
        Settle(game);
        Assert.Equal("3/3 Hexproof", Is(game, it));
        Dies(game, Foe(game, 5, 4, "Ox", "Elk", "{3}{G}", "Flying"));
        Assert.Equal(("5/4 Green Creature Elk", "Lazav, Dimir Mastermind", "Legendary", "Flying,Hexproof"), (Looks(game, it), game.State.Object(it).Card.Name, string.Join(",", Now(game, it).Supertypes), string.Join(",", Kw(game, it).Split(',').Order())));
        game.MoveToZone(Top(game, Creature("Fish", 1, 1, "Fish", "{U}"), P1), Zone.Graveyard);
        Settle(game);
        Assert.Equal(("1/1 Blue Creature Fish", true, false), (Looks(game, it), Has(game, it, "Hexproof"), Has(game, it, "Flying")));
        Wants(game, "", yes: false);
        Dies(game, Foe(game, 9, 9));
        Assert.Equal("1/1 Blue Creature Fish", Looks(game, it));
    }

    [Fact]
    public void Pucas_Covenant_returns_a_card_worth_the_counters_of_the_dead()
    {
        var game = Start(new Do("Ox"));
        Play(game, "Puca's Covenant", "{2}{G}");
        ObjectId[] dead = [Grave(game, Body("Ox", cost: "{2}")), Grave(game, Body("Elk", cost: "{3}")), Grave(game, Trick()), Grave(game, Body("Theirs", cost: "{1}"), P1)];
        ObjectId Counted(string name, PlayerId? of = null)
        {
            var id = Put(game, Body(name, cost: "{1}"), of ?? P0);
            Count(game, id, "+1/+1", 1);
            Count(game, id, "charge", 1);
            return id;
        }
        Dies(game, Mine(game, cost: "{1}"));
        Dies(game, Counted("Foe", P1));
        Assert.Equal(0, Hand(game));
        Dies(game, Counted("Mia"));
        Assert.Equal(("Ox", "Mine,Ox"), (HandOf(game), Offer(game)));
        Dies(game, Counted("Pia"));
        Assert.Equal("Ox", HandOf(game));
        Turn(game, P1);
        Dies(game, Counted("Ria"));
        Assert.Equal(2, Hand(game));
        Assert.Equal("Graveyard,Graveyard", Zones(game, dead[1], dead[2]));
    }

    [Fact]
    public void Kodama_of_the_East_Tree_brings_a_card_along_with_each_permanent_but_its_own()
    {
        var game = Start(new Do("Ox"));
        ObjectId[] held = [Held(game, Body("Ox", cost: "{2}")), Held(game, Body("Elk", cost: "{2}")), Held(game, "Forest"), Held(game, Body("Big", cost: "{3}")), Held(game, Trick())];
        var it = Play(game, "Kodama of the East Tree", "{4}{G}{G}");
        Assert.Equal(("6/6 Reach", 5), (Is(game, it), Hand(game)));
        Come(game, Body("Foe", cost: "{5}"), P1);
        Assert.Equal(5, Hand(game));
        Come(game, Body("New", cost: "{2}"));
        Assert.Equal(("Battlefield,Hand,Hand,Hand,Hand", "Elk,Forest,Ox"), (Zones(game, held), Offer(game)));
        LandFrom(game, Held(game, "Island"));
        Assert.Equal("Battlefield,Hand,Battlefield,Hand,Hand", Zones(game, held));
    }

    [Fact]
    public void Corpse_Cur_digs_up_a_creature_with_infect()
    {
        var game = Start(new Do("Ox|Plague Stinger"));
        ObjectId[] dead = [Grave(game, Body("Ox")), Grave(game, "Plague Stinger"), Grave(game, "Plague Stinger", P1), Grave(game, "Corpse Cur")];
        var it = Play(game, "Corpse Cur", "{4}");
        Assert.Equal(("Graveyard,Hand,Graveyard,Graveyard", "Corpse Cur,Plague Stinger"), (Zones(game, dead), Offer(game)));
        Fight(game, [it]);
        Assert.Equal((2, 20), (game.P1().Poison, Life(game, P1)));
        var foe = Foe(game, 5, 5);
        Hit(game, it, foe, 2);
        Assert.Equal((2, 0), (Counters(game, foe, "-1/-1"), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fell_Shepherd_gathers_your_dead_of_the_turn(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var old = Mine(game, name: "Old");
        Dies(game, old);
        Turn(game, P0);
        var it = Play(game, "Fell Shepherd", "{5}{B}{B}");
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Stone(game), Foe(game, name: "Theirs"), Held(game, Body("Card")), old];
        foreach (var id in all.Take(4)) Dies(game, id);
        game.Discard(P0, all[4]);
        var token = Token(game);
        Foe(game, 3, 3);
        var foe = game.State.Battlefield.Last().Id;
        Pay(game, it, "{B}", "sacrifice");
        Assert.Equal(("1/1", false), (PT(game, foe), On(game, "Tok") == 1));
        Assert.False(Offered(game, it, "{B}", "sacrifice"));
        Fight(game, [it]);
        Assert.Equal(yes ? "Hand,Hand,Graveyard,Graveyard,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, all));
        Assert.Equal(12, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "Graveyard", 3)]
    [InlineData(false, "Battlefield", 0)]
    public void Skophos_Maze_Warden_fights_what_your_Labyrinth_catches(bool yes, string foes, int hurt)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Skophos Maze-Warden", "{3}{R}");
        var (maze, foe) = (Put(game, "Labyrinth of Skophos"), Foe(game, 3, 3));
        Turn(game, P1);
        Declare(game, foe);
        Pay(game, maze, "{4}{T}");
        Assert.Equal((foes, hurt, false), (Zones(game, foe), Damage(game, it), game.State.Object(foe).Attacking));
        if (!yes)
        {
            Pay(game, it, "{1}");
            Assert.Equal("4/3", PT(game, it));
            return;
        }
        game.Emit(new CombatEnded());
        Turn(game, P0);
        game.Emit(new Untapped(maze));
        var second = Foe(game, 2, 2, "Second");
        Wants(game, "Skophos Maze-Warden");
        Declare(game, it);
        Pay(game, maze, "{4}{T}");
        Assert.Equal((Zone.Battlefield, false, 0), (In(game, second), game.State.Object(it).Attacking, Damage(game, it)));
    }

    [Fact]
    public void Skophos_Maze_Warden_ignores_an_opponents_Labyrinth_and_other_lands()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        Put(game, "Skophos Maze-Warden");
        var (maze, foe) = (Put(game, "Labyrinth of Skophos", P1), Foe(game));
        Turn(game, P1);
        Declare(game, foe);
        Pay(game, maze, "{4}{T}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        var other = Put(game, "Pendelhaven");
        Foe(game, 1, 1, "Foe");
        Pay(game, other, "{T}", "+1/+2");
        Assert.Equal(2, On(game, "Foe", P1));
    }

    [Theory]
    [InlineData(0, true, "Exile", 17)]
    [InlineData(0, false, "Graveyard", 20)]
    [InlineData(1, true, "Exile", 17)]
    public void Spectral_Arcanist_casts_a_cheap_enough_spell_from_any_graveyard(int spirits, bool yes, string to, int life)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes));
        var (bolt, dear) = (Grave(game, "Lightning Bolt", P1), Grave(game, "Arc Lightning"));
        for (var i = 0; i < spirits; i++) Mine(game, type: "Spirit");
        Foe(game, type: "Spirit");
        var second = Grave(game, "Cancel");
        var it = Play(game, "Spectral Arcanist", "{3}{U}");
        Assert.Equal((to, life, "Graveyard,Graveyard"), (Zones(game, bolt), Life(game, P1), Zones(game, dear, second)));
        Assert.Equal("3/2 Flying", Is(game, it));
        if (spirits == 0) return;
        Mine(game, type: "Spirit");
        Wants(game, "Arc Lightning|P1");
        Play(game, "Spectral Arcanist", "{3}{U}");
        Assert.Equal((Zone.Exile, 14), (In(game, dear), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Diluvian_Primordial_casts_a_spell_of_theirs(bool yes)
    {
        var game = Start(new Do("Lightning Bolt|Shock|P1", yes: yes));
        var (mine, theirs, ox) = (Grave(game, "Shock"), Grave(game, "Lightning Bolt", P1), Grave(game, Body("Ox"), P1));
        var it = Play(game, "Diluvian Primordial", "{5}{U}{U}");
        Assert.Equal((yes ? "Graveyard,Exile,Graveyard" : "Graveyard,Graveyard,Graveyard", yes ? 17 : 20, "5/5 Flying"), (Zones(game, mine, theirs, ox), Life(game, P1), Is(game, it)));
        Assert.Equal(yes ? "Lightning Bolt" : "", ExileOf(game, P1));
    }

    [Theory]
    [InlineData("{R}", true, 17)]
    [InlineData("{G}", true, 20)]
    [InlineData("{R}", false, 20)]
    public void Toshiro_casts_an_instant_again_as_a_foe_dies(string mana, bool theirs, int life)
    {
        var game = Start(new Do("Shatter|Arc Lightning|Lightning Bolt|P1"));
        var it = Play(game, "Toshiro Umezawa", "{1}{B}{B}");
        var (bolt, sorcery) = (Grave(game, "Lightning Bolt"), Grave(game, "Arc Lightning"));
        var dead = theirs ? Foe(game) : Mine(game);
        Pool(game, mana);
        Dies(game, dead);
        Assert.Equal((life == 17 ? Zone.Exile : Zone.Graveyard, Zone.Graveyard, life), (In(game, bolt), In(game, sorcery), Life(game, P1)));
        var foe = Foe(game, 1, 9);
        Declare(game, it);
        Blocks(game, (foe, it));
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Exile,Graveyard,Graveyard", 17)]
    [InlineData("Bonesplitter", "Graveyard,Battlefield,Graveyard", 20)]
    public void Scholar_of_the_Lost_Trove_casts_a_card_for_nothing(string card, string zones, int life)
    {
        var game = Start(new Do(card + "|P1"));
        ObjectId[] dead = [Grave(game, "Lightning Bolt"), Grave(game, "Bonesplitter"), Grave(game, Body("Ox"))];
        Grave(game, "Shock", P1);
        var it = Play(game, "Scholar of the Lost Trove", "{5}{U}{U}");
        Assert.Equal((zones, life, "5/5 Flying"), (Zones(game, dead), Life(game, P1), Is(game, it)));
        if (life == 17) return;
        Dies(game, dead[1]);
        Assert.Equal(Zone.Graveyard, In(game, dead[1]));
    }

    [Theory]
    [InlineData(4, 1, 4, 4)]
    [InlineData(1, 3, 3, 3)]
    [InlineData(2, 2, 2, 2)]
    public void Scholarship_Sponsor_evens_the_lands(int theirs, int mine, int afterTheirs, int afterMine)
    {
        var game = Start();
        Lands(game, "Island", mine);
        Lands(game, "Swamp", theirs, P1);
        foreach (var x in game.State.Battlefield.ToList()) game.Emit(new Tapped(x.Id));
        Play(game, "Scholarship Sponsor", "{3}{W}");
        Assert.Equal((afterTheirs - theirs, afterMine - mine), (On(game, "Plains", P1), On(game, "Forest")));
        Assert.All(game.State.Battlefield.Where(x => x.Card.IsLand), x => Assert.True(x.Tapped));
        Assert.Equal((theirs < mine, mine < theirs), (Shuffled(game, P1), Shuffled(game)));
    }

    [Theory]
    [InlineData("Flying", "Flying")]
    [InlineData("First strike", "FirstStrike")]
    [InlineData("Trample", "Trample")]
    public void Gabriel_Angelfire_has_what_you_choose_until_your_next_upkeep(string says, string keyword)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Gabriel Angelfire", "{3}{G}{G}{W}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", Is(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal($"4/4 {keyword}", Is(game, it));
        Turn(game, P1);
        Assert.Equal($"4/4 {keyword}", Is(game, it));
        Wants(game, "", says: says == "Flying" ? "Trample" : "Flying");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(says == "Flying" ? "4/4 Trample" : "4/4 Flying", Is(game, it));
    }

    [Fact]
    public void Gabriel_Angelfire_with_rampage_grows_for_a_second_blocker()
    {
        var game = Start(new Do(says: "Rampage"));
        var it = Put(game, "Gabriel Angelfire");
        Turn(game, P0, Step.Upkeep);
        ObjectId[] foes = [Foe(game, 0, 9), Foe(game, 0, 9), Foe(game, 0, 9)];
        Declare(game, it);
        Blocks(game, (foes[0], it), (foes[1], it), (foes[2], it));
        Assert.Equal("10/10", PT(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ondu_Rising_gives_lifelink_to_whatever_attacks_this_turn(bool awaken)
    {
        var game = Start(new Do("Forest"));
        var (land, mine) = (Put(game, "Forest"), Mine(game));
        Tire(game, land);

        if (awaken) Way(game, "Ondu Rising", "{4}{W}", "with awaken");
        else Play(game, "Ondu Rising", "{1}{W}");
        Assert.Equal(awaken ? "4/4 Colorless Creature Land Elemental Forest" : "Colorless Land Forest", Looks(game, land));
        Assert.Equal(awaken, Has(game, land, "Haste"));
        var late = Mine(game, 3, 3, "Late");
        game.Emit(new Untapped(land));
        Assert.False(Has(game, mine, "Lifelink"));
        ObjectId[] raid = awaken ? [mine, late, land] : [mine, late];
        Fight(game, raid);
        Assert.Equal(awaken ? "29:11" : "25:15", Lives(game));
        Turn(game, P0);
        foreach (var x in raid) game.Emit(new Untapped(x));
        Assert.False(Has(game, mine, "Lifelink"));
        Fight(game, raid);
        Assert.Equal(awaken ? "29:2" : "25:10", Lives(game));
    }

    [Fact]
    public void Sehts_Tiger_shields_you_from_a_color_for_the_turn()
    {
        var game = Start(new Do(says: "Red"), new Do("P0"));
        Turn(game, P1);
        var it = Play(game, "Seht's Tiger", "{2}{W}{W}");
        Assert.Equal("3/3", PT(game, it));
        var red = Put(game, Cards.Vanilla("Imp", "{1}{R}", 3, 3), P1);
        Hit(game, red, P0, 3);
        Assert.Equal(20, Life(game));
        Hit(game, Put(game, Cards.Vanilla("Cat", "{1}{W}", 3, 3), P1), P0, 3);
        Assert.Equal(17, Life(game));
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal((17, false), (Life(game), (Offer(game, "", P1) ?? "").Contains("P0")));
        Turn(game, P0);
        Hit(game, red, P0, 3);
        Assert.Equal(14, Life(game));
    }

    [Fact]
    public void Hezrou_withers_each_blocker_once_for_all_that_are_blocked()
    {
        var game = Start();
        var it = Half(game, "Hezrou // Demonic Stench", "{5}{B}{B}", -1);
        Assert.Equal("6/6", PT(game, it));
        ObjectId[] all = [Mine(game), Mine(game), Foe(game, 1, 5), Foe(game, 1, 5), Foe(game, 1, 5)];
        Declare(game, all[0], all[1]);
        Blocks(game, (all[2], all[0]), (all[3], all[1]));
        Assert.Equal("2/2,2/2,0/4,0/4,1/5", string.Join(",", all.Select(x => PT(game, x))));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("1/5", PT(game, all[2]));
        Declare(game, all[2]);
        game.Emit(new Untapped(all[0]));
        Blocks(game, (all[0], all[2]));
        Assert.Equal(("2/2", "1/5"), (PT(game, all[0]), PT(game, all[2])));
    }

    [Fact]
    public void Demonic_Stench_withers_what_blocked_this_turn_and_Hezrou_follows()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game, 1, 5), Foe(game, 1, 5), Foe(game, 2, 1, "Small")];
        Fight(game, [all[0]], (all[1], all[0]));
        Go(game, Step.Main2);
        var card = Half(game, "Hezrou // Demonic Stench", "{B}", Game.BackFaceCast);
        Assert.Equal(("0/4,1/5,2/1", Zone.Exile), (string.Join(",", all.Skip(1).Select(x => PT(game, x))), In(game, card)));
        As(game, card, "{5}{B}{B}");
        Assert.Equal((Zone.Battlefield, "6/6"), (In(game, card), PT(game, card)));
        Turn(game, P1);
        Assert.Equal("1/5", PT(game, all[1]));
    }

    [Fact]
    public void Fire_Lord_Zuko_strengthens_all_for_what_comes_from_exile()
    {
        var game = Start();
        var it = Play(game, "Fire Lord Zuko", "{R}{W}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        As(game, Trick(), "{1}");
        Come(game, Body("New"));
        Assert.Equal("2/4", PT(game, it));
        var told = As(game, "Quakebringer", "{2}", "foretell");
        Turn(game, P0);
        As(game, told, "{2}{R}{R}", settle: false);
        Assert.Equal(2, Waiting(game));
        ResolveTop(game);
        Assert.Equal(("3/5", "3/3", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
        Settle(game);
        Assert.Equal(("3/5", "3/3", "5/4"), (PT(game, it), PT(game, mine), PT(game, told)));
        var (back, theirs) = (Put(game, Body("Back"), P0, Zone.Exile), Put(game, Body("Back"), P1, Zone.Exile));
        game.MoveToZone(theirs, Zone.Battlefield, P1);
        Settle(game);
        Assert.Equal("3/5", PT(game, it));
        game.MoveToZone(back, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal("4/6", PT(game, it));
        Pool(game, "");
        Declare(game, it);
        Assert.Equal("RRRR", Pooled(game));
    }

    [Fact]
    public void Arcbound_Overseer_feeds_all_with_modular()
    {
        var game = Start(new Do("Steel"));
        var it = Play(game, "Arcbound Overseer", "{8}");
        var (worker, steel, foe) = (Enter(game, "Arcbound Worker"), Put(game, Golem("Steel"), P0), Enter(game, "Arcbound Worker", P1));
        Assert.Equal(("6/6", "1/1"), (PT(game, it), PT(game, worker)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("6/6", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("7/7", "2/2", "2/2", "1/1"), (PT(game, it), PT(game, worker), PT(game, steel), PT(game, foe)));
        Dies(game, it);
        Assert.Equal("9/9", PT(game, steel));
    }

    [Fact]
    public void Renegade_Krasis_evolving_grows_the_others_that_have_grown()
    {
        var game = Start();
        var it = Play(game, "Renegade Krasis", "{1}{G}{G}");
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other"), Foe(game)];
        Settle(game);
        Count(game, mine[0], "+1/+1", 1);
        Count(game, mine[2], "+1/+1", 1);
        Come(game, Body("Small", 3, 2));
        Assert.Equal("3/2", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("3/3,2/2,3/3", string.Join(",", mine.Select(x => PT(game, x))));
        Come(game, Body("Tall", 1, 6));
        Assert.Equal(("5/4", "4/4,2/2,3/3"), (PT(game, it), string.Join(",", mine.Select(x => PT(game, x)))));
    }

    [Fact]
    public void Arcbound_Tracker_grows_with_each_later_spell_of_a_turn()
    {
        var game = Start(new Do("Steel"));
        var it = Play(game, "Arcbound Tracker", "{2}{R}");
        Assert.Equal("2/2", PT(game, it));
        Spell(game, "{1}");
        Spell(game, "{1}");
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}");
        Assert.Equal("4/4", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Menace")));
        var steel = Put(game, Golem("Steel"), P0);
        Dies(game, it);
        Assert.Equal("7/7", PT(game, steel));
    }

    [Fact]
    public void Zuko_Firebending_Master_learns_from_spells_in_combat()
    {
        var game = Start();
        var it = Play(game, "Zuko, Firebending Master", "{1}{R}");
        Assert.Equal((true, "2/2", 0), (Has(game, it, "FirstStrike"), PT(game, it), game.P0().CountersOf("experience")));
        Spell(game, "{1}");
        Pool(game, "");
        Combat(game, Step.BeginCombat, [it]);
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal((1, 0), (game.P0().CountersOf("experience"), game.P1().CountersOf("experience")));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("R", Pooled(game));
        Spell(game, "{1}");
        Strike(game);
        Go(game, Step.Main2);
        Spell(game, "{1}");
        Assert.Equal(2, game.P0().CountersOf("experience"));
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Spell(game, "{1}");
        Assert.Equal(3, game.P0().CountersOf("experience"));
        Go(game, Step.EndCombat);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("RRR", Pooled(game));
    }

    [Fact]
    public void Chainsaw_revs_once_for_all_that_die_together()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 3, 3), Mine(game, 2, 9));
        var it = Play(game, "Chainsaw", "{1}{R}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, foe), Counters(game, it, "rev")));
        Wants(game, "Mine");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("3/9", PT(game, mine));
        Foe(game);
        Mine(game, 1, 1, "Other");
        Foe(game);
        As(game, "Pyroclasm", "{1}{R}");
        Assert.Equal((2, "4/9", 0), (Counters(game, it, "rev"), PT(game, mine), On(game, "Foe", P1)));
        Dies(game, Token(game, P1));
        Dies(game, Stone(game));
        Assert.Equal("5/9", PT(game, mine));
        Say(game, "target", "");
        var spared = Foe(game, 3, 3);
        Play(game, "Chainsaw", "{1}{R}");
        Assert.Equal(Zone.Battlefield, In(game, spared));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Divine_Intervention_ends_the_game_in_a_draw(bool early)
    {
        var game = Start();
        var it = Play(game, "Divine Intervention", "{6}{W}{W}");
        Assert.Equal(2, Counters(game, it, "intervention"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "intervention"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, false), (Counters(game, it, "intervention"), game.Log.OfType<GameEnded>().Any()));
        if (early) Dies(game, it);
        Turn(game, P0, Step.Upkeep);
        if (early) Assert.DoesNotContain(game.Log, x => x is GameEnded);
        else Assert.Null(Assert.Single(game.Log.OfType<GameEnded>()).Winner);
    }

    [Fact]
    public void Urabrask_has_both_play_off_the_top()
    {
        var game = Start();
        var it = Play(game, "Urabrask, Heretic Praetor", "{3}{R}{R}");
        Assert.Equal("4/4 Haste", Is(game, it));
        var theirs = Deck(game, "Ox:1 Elk:1 Gnu:1", P1);
        Turn(game, P1, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal(("Exile,Library,Library", 0), (Zones(game, theirs), Hand(game, P1)));
        Assert.Equal((true, false, false), (Playable(game, theirs[0], "{1}", P1), Playable(game, theirs[0], "", P1), Playable(game, theirs[0], "{1}")));
        Draws(game, 1, P1);
        Assert.Equal("Exile,Hand,Library", Zones(game, theirs));
        var mine = Deck(game, "Cat:1 Dog:1");
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal(("Exile,Hand", true), (Zones(game, mine), Playable(game, mine[0], "{1}")));
        Turn(game, P1);
        Assert.Equal((false, false), (Playable(game, mine[0], "{1}"), Playable(game, theirs[0], "{1}", P1)));
    }

    [Fact]
    public void Feather_gives_back_the_spells_cast_on_your_creatures()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var it = Play(game, "Feather, the Redeemed", "{R}{W}{W}");
        Assert.Equal("3/4 Flying", Is(game, it));
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        var growth = As(game, "Giant Growth", "{G}");
        var theirs = As(game, "Giant Growth", "{G}", by: P1);
        Assert.Equal(("8/8", Zone.Exile, Zone.Graveyard), (PT(game, mine), In(game, growth), In(game, theirs)));
        Wants(game, "Foe");
        var shock = As(game, "Shock", "{R}");
        Assert.Equal((Zone.Graveyard, 2), (In(game, shock), Damage(game, foe)));
        Wants(game, "Mine");
        var lost = As(game, "Giant Growth", "{G}", settle: false);
        Wants(game, "Giant Growth", P1);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((Zone.Graveyard, "8/8"), (In(game, lost), PT(game, mine)));
        Go(game, Step.End);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, growth), In(game, shock)));
    }

    [Theory]
    [InlineData(2, "Rock")]
    [InlineData(7, "")]
    public void Maarika_makes_them_give_up_something_for_excess_damage(int toughness, string given)
    {
        var game = Start(second: new Do("Rock"));
        var it = Play(game, "Maarika, Brutal Gladiator", "{2}{B}{R}{G}");
        var (foe, rock, _, plains) = (Foe(game, 9, toughness), Stone(game, P1, "Rock"), Stone(game, name: "Own"), Put(game, "Plains", P1));
        Assert.Equal((true, "7/4"), (Has(game, it, "Indestructible"), PT(game, it)));
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game));
        Strike(game);
        Assert.Equal((Zone.Battlefield, given, Zone.Battlefield, 1), (In(game, it), GraveOf(game, P1).Replace("Foe", "").Trim(','), In(game, plains), On(game, "Own")));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Omenpath_Journey_lays_out_lands_of_different_names_and_walks_them_at_random()
    {
        var game = Start();
        foreach (var x in new[] { "Island", "Island", "Swamp", "Mountain", "Evolving Wilds", "Jungle Hollow" }) Top(game, x);
        Play(game, "Omenpath Journey", "{3}{G}");
        var names = ExileOf(game).Split(',');
        Assert.Equal((5, 5, true), (names.Length, names.Distinct().Count(), Shuffled(game)));
        Turn(game, P1, Step.End);
        Assert.Equal(5, game.P0().Exile.Count);
        Turn(game, P0, Step.End);
        var land = Assert.Single(game.State.Battlefield, x => x.Card.IsLand);
        Assert.Equal((4, true, P0), (game.P0().Exile.Count, land.Tapped, land.Controller));
        for (var i = 0; i < 5; i++) Turn(game, P0, Step.End);
        Assert.Equal((0, 5), (game.P0().Exile.Count, game.State.Battlefield.Count(x => x.Card.IsLand)));
    }

    [Fact]
    public void Omenpath_Journey_does_not_always_pick_the_same_card()
    {
        HashSet<string> first = [];
        for (var i = 0; i < 12; i++)
        {
            var game = Start();
            for (var j = 0; j < i; j++) game.Rng.Next();
            foreach (var x in new[] { "Island", "Swamp", "Mountain" }) Top(game, x);
            Enter(game, "Omenpath Journey");
            Go(game, Step.End);
            first.Add(Assert.Single(game.State.Battlefield, x => x.Card.IsLand).Card.Name);
        }
        Assert.True(first.Count > 1);
    }

    [Theory]
    [InlineData(true, 2, 13)]
    [InlineData(false, 1, 16)]
    public void Finest_Hour_gives_a_lone_attacker_a_second_combat(bool alone, int combats, int life)
    {
        var game = Start();
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other")];
        Play(game, "Finest Hour", "{2}{G}{W}{U}");
        Assert.Equal(combats, Plays(game, P0, alone ? [mine[0]] : mine));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Borg_Queen_assimilates_a_creature_of_their_graveyard()
    {
        var game = Start(new Do("Ox"));
        ObjectId[] all = [Put(game, Golem("Steel"), P0), Mine(game), Put(game, Golem("Steel"), P1)];
        var (ox, own) = (Grave(game, Body("Ox", type: "Bear Elk"), P1), Grave(game, Body("Ox")));
        var it = Play(game, "Borg Queen, Perfection Manifest", "{4}{B}{B}");
        Assert.Equal(("3/4", "4/2,2/2,2/2"), (PT(game, it), string.Join(",", all.Select(x => PT(game, x)))));
        Assert.Equal(("5/3 Green Artifact Creature Borg", P0, 1, Zone.Graveyard), (Looks(game, ox), Whose(game, ox), Counters(game, ox), In(game, own)));
    }

    [Theory]
    [InlineData("Bonesplitter+Bonesplitter", "6/2", "Graveyard")]
    [InlineData("", "2/2", "Battlefield")]
    public void Thorin_arms_a_creature_that_strikes_at_once(string wants, string size, string foes)
    {
        var game = Start();

        var (one, two, theirs, mine) = (Put(game, "Bonesplitter"), Put(game, "Bonesplitter"), Put(game, "Bonesplitter", P1), Mine(game));
        var (foe, other) = (Foe(game, 5, 6), Foe(game, name: "Other"));
        Aim(game, wants, "Mine", "Foe");

        var it = Play(game, "Thorin, Mountain-king", "{3}{R}");
        Assert.Equal((size, foes, "3/4 Trample", Zone.Battlefield), (PT(game, mine), Zones(game, foe), Is(game, it), In(game, other)));
        Assert.Null(game.State.Object(theirs).AttachedTo);
        Assert.Equal(wants != "", game.State.Object(one).AttachedTo == mine && game.State.Object(two).AttachedTo == mine);
    }

    [Fact]
    public void Thorin_sets_off_no_blow_for_Equipment_that_was_worn_already()
    {
        var game = Start();
        var mine = Mine(game);
        Wear(game, "Bonesplitter", mine);
        var foe = Foe(game);
        Aim(game, "Bonesplitter", "Mine", "Foe");

        Play(game, "Thorin, Mountain-king", "{3}{R}");
        Assert.Equal(("4/2", Zone.Battlefield), (PT(game, mine), In(game, foe)));
    }

    [Theory]
    [InlineData("Assassin", 1, true)]
    [InlineData("Bear", 0, false)]
    public void Adrestia_steered_by_an_Assassin_draws_and_becomes_one(string type, int drawn, bool assassin)
    {
        var game = Start();
        Mine(game, type: type);
        if (!assassin) Tire(game, Mine(game, type: "Assassin"));
        var it = Play(game, "Adrestia", "{3}");
        Put(game, "Island", P1);
        var foe = Foe(game);
        Pay(game, it, "", "crew");
        Assert.Equal(0, Hand(game));
        Declare(game, it);
        Assert.Equal((drawn, assassin, "4/3"), (Hand(game), Now(game, it).Subtypes.Contains("Assassin"), PT(game, it)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Assert.Contains("Vehicle", Now(game, it).Subtypes);
        Strike(game);
        Turn(game, P1);
        Assert.DoesNotContain("Assassin", Now(game, it).Subtypes);
    }

    [Fact]
    public void Clavileno_makes_an_attacking_Vampire_a_Demon_that_leaves_another()
    {
        var game = Start(new Do("Bat"));
        var it = Play(game, "Clavileño, First of the Blessed", "{1}{W}{B}");
        var (bat, demon, idle) = (Mine(game, 2, 5, "Bat", "Vampire"), Mine(game, name: "Fiend", type: "Vampire Demon"), Mine(game, name: "Idle", type: "Vampire"));
        Declare(game, it, bat, demon);
        Assert.Equal("Bat,Clavileño, First of the Blessed", Offer(game));
        Assert.Equal("2/5 Green Creature Demon Vampire", Looks(game, bat));
        Strike(game);
        Dies(game, idle);
        Assert.Equal((0, 0), (Hand(game), Tokens(game).Count));
        Turn(game, P1);
        Dies(game, bat);
        var token = Tokens(game).Single();
        Assert.Equal((1, "4/3 White Black Creature Demon Vampire", "Flying", true), (Hand(game), Looks(game, token.Id), Kw(game, token.Id), token.Tapped));
    }

    [Fact]
    public void Drana_raises_the_creature_her_victim_chooses()
    {
        var game = Start(new Do("Ox"), new Do("Queen|Elk"));
        ObjectId[] dead = [Grave(game, Body("Ox")), Grave(game, Body("Elk", 3, 3)), Grave(game, Legend("Queen")), Grave(game, Body("Gnu"), P1)];
        var it = Play(game, "Drana, the Last Bloodchief", "{3}{B}{B}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal(("Graveyard,Battlefield,Graveyard,Graveyard", "4/4 Green Creature Bear Vampire", P0, "Elk,Ox"), (Zones(game, dead), Looks(game, dead[1]), Whose(game, dead[1]), Offer(game, "", P1)));
        Assert.False(game.State.Object(dead[1]).Attacking);
    }

    [Fact]
    public void Thunderbolts_Conspiracy_reforms_a_Villain_once()
    {
        var game = Start();
        Turn(game, P1);
        Play(game, "Thunderbolts Conspiracy", "{3}{B}");
        var (crook, mine, foe) = (Mine(game, type: "Villain"), Mine(game), Foe(game, type: "Villain"));
        foreach (var x in new[] { crook, mine, foe }) Dies(game, x);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", "2/2 Green Creature Hero Villain", 1), (Zones(game, crook, mine, foe), Looks(game, crook), Counters(game, crook, "finality")));
        Smash(game, crook);
        Assert.Equal(Zone.Exile, In(game, crook));
        var stolen = Foe(game, type: "Villain", name: "Stolen");
        Taken(game, stolen, P0);
        Smash(game, stolen);
        Assert.Equal((Zone.Battlefield, P1), (In(game, stolen), Whose(game, stolen)));
    }

    [Fact]
    public void Serene_Sleuth_investigates_each_goad_and_lifts_it()
    {
        var game = Start(second: new Do("Mine|Other"));
        Play(game, "Serene Sleuth", "{1}{W}");
        Assert.Equal("Colorless Artifact Clue", Made(game));
        ObjectId[] mine = [Mine(game), Mine(game, name: "Other")];
        Turn(game, P1);
        Enter(game, "Jeering Homunculus", P1);
        Wants(game, "Other", P1);
        Enter(game, "Jeering Homunculus", P1);
        Go(game, Step.BeginCombat);
        Assert.Single(Tokens(game));
        Turn(game, P0);
        Assert.Equal("", Declare(game));
        Assert.Equal(3, Tokens(game).Count);
        Turn(game, P0);
        Assert.Equal("", Declare(game));
        Assert.Equal(3, Tokens(game).Count);
        Assert.All(mine, x => Assert.False(Tapped(game, x)));
    }

    [Fact]
    public void Aven_Interrupter_plots_a_spell_and_taxes_it_when_it_returns()
    {
        var game = Start();
        Turn(game, P1);
        var ox = As(game, Body("Ox", cost: "{2}"), "{2}", by: P1, settle: false);
        var it = Play(game, "Aven Interrupter", "{1}{W}{W}");
        Assert.Equal((Zone.Exile, "2/2", "Flying"), (In(game, ox), PT(game, it), All(game, it, "Flying")));
        Assert.Equal((false, false), (Playable(game, ox, "{5}", P1), Playable(game, ox, "{5}")));
        Turn(game, P0);
        Assert.False(Playable(game, ox, "{5}", P1));
        var mine = Put(game, "Think Twice", zone: Zone.Graveyard);
        Assert.True(Playable(game, mine, "{2}{U}"));
        var theirs = Put(game, "Think Twice", P1, Zone.Graveyard);
        var held = Held(game, "Think Twice", P1);
        Assert.Equal((false, true, true), (Playable(game, theirs, "{3}{U}", P1), Playable(game, theirs, "{4}{U}", P1), Playable(game, held, "{1}{U}", P1)));
        Turn(game, P1);
        Assert.Equal((false, true), (Playable(game, ox, "{1}", P1), Playable(game, ox, "{2}", P1)));
        Dies(game, it);
        As(game, ox, "", by: P1);
        Assert.Equal((Zone.Battlefield, P1), (In(game, ox), Whose(game, ox)));
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(3, 3, 3)]
    [InlineData(1, 0, 1)]
    [InlineData(2, 4, 2)]
    public void Spikeshell_Harrier_sends_a_creature_home_and_slows_the_faster(int theirs, int mine, int after)
    {
        var game = Start(new Do("Foe"));
        game.Emit(new SpeedChanged(P1, theirs, 0));
        game.Emit(new SpeedChanged(P0, mine, 0));
        var (foe, own) = (Foe(game), Mine(game));
        Put(game, Thing("Car", "{2}", "Artifact") with { Subtypes = ["Vehicle"] }, P1);
        Stone(game, P1);
        var it = Play(game, "Spikeshell Harrier", "{4}{U}");
        Assert.Equal(("4/4", Zone.Hand, Zone.Battlefield, after, mine, "Car,Foe"), (PT(game, it), In(game, foe), In(game, own), game.P1().Speed, game.P0().Speed, Offer(game)));
    }

    [Theory]
    [InlineData("Forest", "")]
    [InlineData("Scavenger Grounds", "1")]
    [InlineData("Arid Archway", "")]
    public void Arid_Archway_returns_a_land_and_looks_ahead_for_another_Desert(string back, string surveils)
    {
        var game = Start(new Do(back));
        Put(game, "Scavenger Grounds");
        Put(game, "Forest");
        Stone(game);
        var it = PlayLand(game, "Arid Archway");
        Assert.Equal((3, back, surveils), (Of(game).Asked.OfType<ChooseTargets>().First().Candidates.Count, HandOf(game), Scried(game, surveil: true)));
        if (back == "Arid Archway") return;
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("CC", Makes(game, it));
    }

    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Battlefield)]
    public void Doctor_Jane_Foster_saves_a_small_creature_outright_if_you_gained_life(bool gained, Zone to)
    {
        var game = Start(new Do("Big|Ox"));
        ObjectId[] dead = [Grave(game, Body("Ox", cost: "{3}")), Grave(game, Body("Big", cost: "{4}")), Grave(game, Trick()), Grave(game, Body("Ox"), P1)];
        Gain(game, 1, P1);
        if (gained) Gain(game, 1);
        var it = Play(game, "Doctor Jane Foster", "{3}{W}");
        Assert.Equal(($"{to},Graveyard,Graveyard,Graveyard", "2/3 Vigilance"), (Zones(game, dead), Is(game, it)));
    }

    [Fact]
    public void Thunderkin_Awakener_calls_an_Elemental_up_for_one_attack()
    {
        var game = Start(new Do("Tall|Spark"));
        ObjectId[] dead = [Grave(game, Body("Spark", 5, 1, "Elemental")), Grave(game, Body("Tall", 5, 2, "Elemental")), Grave(game, Body("Bear", 5, 1)), Grave(game, Body("Spark", 5, 1, "Elemental"), P1)];
        var it = Play(game, "Thunderkin Awakener", "{1}{R}");
        Assert.Equal("1/2 Haste", Is(game, it));
        Declare(game, it);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Graveyard", true, true), (Zones(game, dead), Tapped(game, dead[0]), game.State.Object(dead[0]).Attacking));
        Strike(game);
        Assert.Equal((14, Zone.Battlefield), (Life(game, P1), In(game, dead[0])));
        Count(game, it, "+1/+1", 1);
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, dead[0]), In(game, it)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(Zone.Battlefield, In(game, dead[1]));
    }

    [Fact]
    public void The_Mind_Stone_once_harnessed_blinks_a_permanent_each_turn()
    {
        var game = Start(new Do("The Mind Stone|Mine"));
        var it = Play(game, "The Mind Stone", "{1}{W}");
        Assert.Equal(("W", true), (TapsFor(game, it), Has(game, it, "Indestructible")));
        var mine = Mine(game);
        var foe = Foe(game);
        Count(game, mine, "+1/+1", 1);
        Taken(game, foe, P0);
        Go(game, Step.End);
        Assert.Equal(1, Counters(game, mine));
        Turn(game, P0);
        Pay(game, it, "{5}{W}{T}", "harness");
        Turn(game, P1, Step.End);
        Assert.Equal(1, Counters(game, mine));
        Put(game, "Forest");
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Battlefield, 0, "Foe,Mine"), (In(game, mine), Counters(game, mine), Offer(game)));
        Wants(game, "Foe");
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    [Theory]
    [InlineData("Keen Duelist", "{1}{B}", Step.Upkeep)]
    [InlineData("Parker Luck", "{2}{B}", Step.End)]
    public void Each_reveals_a_card_and_pays_for_the_others(string name, string cost, Step step)
    {
        var game = Start(new Do("P0|P1"));
        var it = Play(game, name, cost);
        if (name == "Keen Duelist") Assert.Equal("2/2", PT(game, it));
        Top(game, Body("Ox", cost: "{3}"));
        Top(game, Body("Elk", cost: "{5}"), P1);
        Turn(game, P1, step);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, step);
        Assert.Equal(("15:17", "Ox", "Elk"), (Lives(game), HandOf(game), HandOf(game, P1)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Spot_returns_what_he_swallowed_when_he_dies(bool dies)
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Stone(game), Grave(game, Body("Ox")), Grave(game, Trick()), Grave(game, "Forest"), Put(game, "Plains", P1)];
        Aim(game, "Foe", "Ox");
        var it = Play(game, "The Spot, Living Portal", "{3}{W}{B}");
        Assert.Equal(("4/4", "Exile,Battlefield,Exile,Graveyard,Graveyard,Battlefield"), (PT(game, it), Zones(game, all)));
        if (dies) Dies(game, it);
        else game.MoveToZone(it, Zone.Exile);
        Settle(game);
        if (dies) Assert.Equal((Zone.Library, it, Zone.Hand, Zone.Hand, 1, 1), (In(game, it), game.P0().Library[^1], In(game, all[0]), In(game, all[2]), Hand(game), Hand(game, P1)));
        else Assert.Equal((Zone.Exile, Zone.Exile, Zone.Exile), (In(game, it), In(game, all[0]), In(game, all[2])));
    }

    [Fact]
    public void The_Spot_gone_from_the_graveyard_returns_nothing()
    {
        var game = Start();
        var foe = Foe(game);
        Aim(game, "Foe", "");
        var it = Play(game, "The Spot, Living Portal", "{3}{W}{B}");
        game.MoveToZone(it, Zone.Graveyard);
        Before(game, () => game.MoveToZone(it, Zone.Exile));
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, it), In(game, foe)));
    }

    [Fact]
    public void Lichs_Mastery_trades_everything_for_life_and_ends_with_it()
    {
        var game = Start(new Do("Stone|Card|Dead", says: "hand"));
        var it = Play(game, "Lich's Mastery", "{3}{B}{B}{B}");
        Assert.True(Has(game, it, "Hexproof"));
        Gain(game, 2);
        Assert.Equal(2, Hand(game));
        ObjectId[] all = [Stone(game), Held(game, Trick(name: "Card")), Grave(game, Trick(name: "Dead")), Mine(game)];
        Words(game, P0, "permanent", "hand", "graveyard");
        Lose(game, 3);
        Assert.Equal(("Exile,Exile,Exile,Battlefield", Zone.Battlefield, 2), (Zones(game, all), In(game, it), Hand(game)));
        Lose(game, 1, P1);
        Assert.Equal(3, game.P0().Exile.Count);
        foreach (var _ in Enumerable.Range(0, 30)) Junk(game);
        Wants(game, "Junk", says: "hand");
        Lose(game, 25);
        Assert.Equal((-6, false, 28, 7), (Life(game), game.P0().Lost, game.P0().Exile.Count, Hand(game)));
        Dies(game, it);
        Assert.True(game.P0().Lost);
    }

    [Theory]
    [InlineData("Foe", 2, "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("Small", 1, "Battlefield,Graveyard,Battlefield,Battlefield")]
    public void Malik_and_his_victim_each_choose_a_creature_to_lose(string wants, int treasures, string zones)
    {
        var game = Start(new Do(wants), new Do("Small"));
        ObjectId[] all = [Foe(game, 5, 5), Foe(game, name: "Small"), Foe(game, name: "Third"), Mine(game)];
        var it = Play(game, "Malik, Grim Manipulator", "{2}{R}{W}{B}");
        Assert.Equal(("4/3", zones, string.Join(", ", Enumerable.Repeat("Colorless Artifact Treasure", treasures))), (PT(game, it), Zones(game, all), Made(game)));
        Assert.Equal("Foe,Small,Third", Offer(game, "", P1));
        game.Sacrifice(P0, all[3]);
        game.Sacrifice(P1, Stone(game, P1));
        Settle(game);
        Assert.Equal(treasures, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{4}{G}{G}{G}{G}{W}{W}", "8/8", "3/3,3/3,2/2")]
    [InlineData("{4}{G}{G}{G}", "5/5", "2/2,2/2,2/2")]
    [InlineData("{W}{W}{W}{W}", "2/2", "4/4,4/4,2/2")]
    [InlineData("{4}{W}", "2/2", "2/2,2/2,2/2")]
    public void Clay_Champion_is_shaped_by_the_mana_spent(string mana, string size, string others)
    {
        var game = Start(new Do("Mine|Other"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Foe(game)];
        var it = As(game, "Clay Champion", mana);
        Assert.Equal((size, others), (PT(game, it), string.Join(",", all.Select(x => PT(game, x)))));
    }

    [Fact]
    public void Arna_doubles_the_gear_and_counters_of_a_modified_attacker()
    {
        var game = Start();
        var it = Play(game, "Arna Kennerüd, Skycaptain", "{2}{W}{U}{B}");
        Assert.Equal("4/4 Flying,Lifelink", $"{PT(game, it)} {All(game, it, "Flying", "Lifelink")}");
        var (mine, plain) = (Mine(game), Mine(game, name: "Plain"));
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "charge", 1);
        Wear(game, "Bonesplitter", mine);
        Declare(game, mine, plain);
        Assert.Equal(("10/6", 4, 2, "2/2"), (PT(game, mine), Counters(game, mine), Counters(game, mine, "charge"), PT(game, plain)));
        var copy = Assert.Single(Tokens(game));
        Assert.Equal(("Bonesplitter", mine), (copy.Card.Name, copy.AttachedTo));
        Strike(game);
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal((8, 2, "16/10"), (Counters(game, mine), Tokens(game).Count, PT(game, mine)));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(1, Counters(game, foe));
    }

    [Theory]
    [InlineData(0, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Arna_wards_for_a_discarded_card(int held, Zone to)
    {
        var game = Start(second: new Do("Arna Kennerüd, Skycaptain"));
        var it = Put(game, "Arna Kennerüd, Skycaptain");
        for (var i = 0; i < held; i++) Junk(game, P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(to, In(game, it));
    }

    [Theory]
    [InlineData("Ox", true, "Battlefield,Exile,Hand,Hand")]
    [InlineData("Foe", true, "Exile,Hand,Hand,Hand")]
    [InlineData("Ox", false, "Battlefield,Hand,Hand,Hand")]
    public void Cloak_and_Dagger_take_a_card_or_the_chosen_creature(string wants, bool yes, string zones)
    {
        var game = Start(new Do("none", yes: yes));
        Say(game, "", wants);
        ObjectId[] all = [Foe(game), Held(game, Body("Ox"), P1), Held(game, "Plains", P1), Held(game, Trick(), P1)];
        Aim(game, "P1", "Foe", wants);
        Of(game).Says.Clear();
        if (!yes) Say(game, "exile", "no");
        var other = Foe(game, name: "Other");
        var it = Play(game, "Cloak and Dagger, Entwined", "{1}{W}{B}");
        Assert.Equal((zones, "Deathtouch,Lifelink", Zone.Battlefield), (Zones(game, all), All(game, it, "Deathtouch", "Lifelink"), In(game, other)));
        Assert.All(all.Skip(2), x => Assert.True(game.State.Object(x).IsKnownTo(P0)));
        Dies(game, it);
        Assert.Equal("Battlefield,Hand,Hand,Hand", Zones(game, all));
    }

    [Fact]
    public void Author_of_Shadows_keeps_one_card_of_their_graveyard_to_cast()
    {
        var game = Start(new Do("Ox|P1"));
        ObjectId[] dead = [Grave(game, Body("Ox", cost: "{1}{G}"), P1), Grave(game, Trick("{1}", "Instant", "Elk"), P1), Grave(game, "Plains", P1), Grave(game, Body("Own"))];
        var it = Play(game, "Author of Shadows", "{4}{B}");
        Assert.Equal(("3/3", "Exile,Exile,Exile,Graveyard", "Elk,Ox"), (PT(game, it), Zones(game, dead), Offer(game)));
        Assert.Equal((false, true, false, false), (Playable(game, dead[0], "{1}"), Playable(game, dead[0], "{U}{U}"), Playable(game, dead[1], "{2}"), Playable(game, dead[2])));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(Playable(game, dead[0], "{U}{U}"));
        Assert.False(Playable(game, dead[0], "{U}{U}", P1));
        Turn(game, P0);
        As(game, dead[0], "{U}{B}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, dead[0]), Whose(game, dead[0])));
    }

    [Fact]
    public void Psychic_Paper_lends_a_name_and_a_type()
    {
        var game = Start(new Do("Mine", says: "Wizard"), new Do("Mine"));
        game.CardNamed = Named;
        Of(game).Named = "Craw Giant";

        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other", type: "Elf Rogue"), Foe(game));
        var it = Play(game, "Psychic Paper", "{2}");
        Pay(game, it, "{2}", "equip", settle: false);
        ResolveTop(game);
        Assert.Empty(game.State.Stack);
        Assert.Contains(Of(game).Asked, x => x.Prompt == "Name a creature card");
        Assert.Equal(("2/2 Green Creature Wizard", "Craw Giant"), (Looks(game, mine), NamesOf(game, mine)));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Go(game, Step.Main2);
        Of(game).Named = "Air Elemental";
        Wants(game, "Other", says: "Elemental");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("2/2 Green Creature Elemental", "Air Elemental", "2/2 Green Creature Bear", "Mine"), (Looks(game, other), NamesOf(game, other), Looks(game, mine), NamesOf(game, mine)));
        Dies(game, it);
        Assert.Equal(("2/2 Green Creature Elf Rogue", "Other"), (Looks(game, other), NamesOf(game, other)));
    }

    static string NamesOf(Game game, ObjectId id) => string.Join(",", Filters.NamesOf(game.State.Object(id)));

    [Fact]
    public void Lulu_stuns_one_of_your_attackers_and_proliferates()
    {
        var game = Start(new Do("Foe|Other"));
        var it = Play(game, "Lulu, Stern Guardian", "{2}{U}");
        var (foe, other, idle) = (Foe(game), Foe(game, name: "Other"), Foe(game, name: "Idle"));
        Turn(game, P1);
        Declare(game, foe, other);
        Assert.Equal(("2/3", "1,0,0", "Foe,Other"), (PT(game, it), Counted(game, "stun", foe, other, idle), Offer(game)));
        Strike(game);
        Pay(game, it, "{3}{U}");
        Assert.Equal("2,0,0", Counted(game, "stun", foe, other, idle));
        Of(game, P1).At = Walker(game);
        Turn(game, P1);
        Declare(game, other);
        Assert.Equal("2,0,0", Counted(game, "stun", foe, other, idle));
        Strike(game);
        Of(game, P1).At = null;
        Turn(game, P0);
        Declare(game, Mine(game));
        Assert.Equal("2,0,0", Counted(game, "stun", foe, other, idle));
    }

    [Theory]
    [InlineData(5, true, false)]
    [InlineData(5, false, true)]
    [InlineData(4, true, true)]
    [InlineData(4, false, false)]
    public void Master_of_Predicaments_plays_a_card_they_misjudge(int value, bool guess, bool cast)
    {
        var game = Start(new Do("Ox"), new Do(yes: guess));
        var it = Play(game, "Master of Predicaments", "{3}{U}{U}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var ox = Held(game, Body("Ox", cost: $"{{{value}}}"));
        Junk(game);
        Fight(game, [it]);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Hand, 16), (In(game, ox), Life(game, P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Shock", false)]
    public void Isperia_finds_a_flier_for_a_card_rightly_named(string named, bool finds)
    {
        var game = Start(new Do("Bird"));
        game.CardNamed = Named;
        Of(game).Named = named;

        var it = Play(game, "Isperia the Inscrutable", "{1}{W}{W}{U}{U}");
        Assert.Equal("3/6 Flying", Is(game, it));
        Deck(game, "Ox:3");
        Top(game, Body("Bird", keywords: "Flying"));
        Top(game, Body("Wall"));
        var held = Held(game, "Lightning Bolt", P1);
        Fight(game, [it]);
        Assert.Equal((finds ? "Bird" : "", finds, true), (HandOf(game), Shuffled(game), game.State.Object(held).IsKnownTo(P0)));
        if (finds) Assert.DoesNotContain("Wall", Offer(game));
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 2, 0)]
    public void Slithermuse_evens_the_hands_as_it_leaves(int theirs, int mine, int drawn)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        for (var i = 0; i < mine; i++) Junk(game);
        var it = Play(game, "Slithermuse", "{2}{U}{U}");
        Assert.Equal(("3/3", mine), (PT(game, it), Hand(game)));
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal((mine + drawn, theirs), (Hand(game), Hand(game, P1)));
        if (drawn == 0) return;
        Junk(game, P1);
        it = Way(game, "Slithermuse", "{3}{U}", "with evoke");
        Assert.Equal((Zone.Graveyard, 4), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 1)]
    [InlineData(2, 2)]
    public void Oath_of_Lieges_helps_whoever_is_behind_in_lands(int mine, int theirs)
    {
        var game = Start();
        Play(game, "Oath of Lieges", "{1}{W}");
        Lands(game, "Island", mine);
        Lands(game, "Swamp", theirs, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, theirs < mine ? 1 : 0), (On(game, "Forest"), On(game, "Plains", P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((mine < theirs ? 1 : 0, theirs < mine ? 1 : 0), (On(game, "Forest"), On(game, "Plains", P1)));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Tapped);
        Wants(game, "", yes: false);
        var had = On(game, "Forest");
        Lands(game, "Swamp", 5, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(had, On(game, "Forest"));
    }

    [Theory]
    [InlineData("discard", "1-1", 0, "2/2")]
    [InlineData("officer", "0-0", 1, "2/2")]
    [InlineData("+1/+0", "0-0", 0, "3/2")]
    public void Captain_Kirk_gives_one_order_with_cards_in_hand(string order, string flow, int officers, string size)
    {
        var game = Start(new Do(says: order));
        Junk(game);
        var it = Play(game, "Captain James T. Kirk", "{2}{R}");
        Assert.Equal((flow, officers, size), (Flow(game), Tokens(game).Count, PT(game, it)));
        if (officers == 1) Assert.Equal("1/1 Red Creature Officer", Made(game));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, it));
        Declare(game, it);
        Assert.Equal((officers * 2, size), (Tokens(game).Count, PT(game, it)));
    }

    [Fact]
    public void Captain_Kirk_gives_several_orders_with_an_empty_hand()
    {
        var game = Start();
        var it = Play(game, "Captain James T. Kirk", "{2}{R}");
        Assert.True(Of(game).Asked.Count > 0, "nothing asked");
        Assert.Equal((1, "3/2", "1-0"), (Tokens(game).Count, PT(game, it), Flow(game)));
    }

    [Theory]
    [InlineData("Treasure", 1, 0, "20:20")]
    [InlineData("draw", 0, 1, "20:20")]
    [InlineData("2 life", 0, 0, "22:18")]
    public void Typhoid_Mary_is_who_you_choose_after_a_discard(string says, int treasures, int cards, string lives)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Typhoid Mary, Fractured", "{1}{B}{R}");
        game.Discard(P0, Junk(game));
        Declare(game, it);
        Assert.Equal((treasures, cards, lives), (Tokens(game).Count, Hand(game), Lives(game)));
    }

    [Fact]
    public void Typhoid_Mary_is_anyone_without_a_discard()
    {
        HashSet<string> seen = [];
        for (var i = 0; i < 20; i++)
        {
            var game = Start(new Do(says: "Treasure"));
            for (var j = 0; j < i; j++) game.Rng.Next();
            var it = Put(game, "Typhoid Mary, Fractured");
            game.Discard(P1, Junk(game, P1));
            Declare(game, it);
            seen.Add($"{Tokens(game).Count} {Hand(game)} {Lives(game)}");
        }
        Assert.Equal("0 0 22:18; 0 1 20:20; 1 0 20:20", string.Join("; ", seen.Order()));
    }

    [Fact]
    public void Sigardas_Splendor_pays_for_keeping_up_your_life()
    {
        var game = Start();
        Play(game, "Sigarda's Splendor", "{2}{W}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Lose(game, 3);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Hand(game));
        Gain(game, 2);
        Turn(game, P0, Step.Upkeep);
        Lose(game, 1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 18), (Hand(game), Life(game)));
        As(game, Trick("{W}", "Instant"), "{W}");
        As(game, Trick("{W}", "Instant"), "{W}", by: P1);
        As(game, Trick("{1}", "Instant"), "{1}");
        Assert.Equal("19:20", Lives(game));
    }

    [Theory]
    [InlineData("{2}{G}{G}", true, "Ox", Zone.Graveyard)]
    [InlineData("{1}{G}{G}", true, "", Zone.Battlefield)]
    [InlineData("{2}{G}{G}", false, "", Zone.Battlefield)]
    public void Preferred_Selection_keeps_a_card_for_itself_and_mana_or_buries_one(string mana, bool yes, string held, Zone to)
    {
        var game = Start(new Do("Ox", yes: yes));
        var it = Play(game, "Preferred Selection", "{2}{G}{G}");
        Deck(game, "Elk:3 Ox:3 Gnu:3");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Elk,Ox,Gnu", TopOf(game, 3));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((held, to, "Elk,Gnu"), (HandOf(game), In(game, it), TopOf(game, 2)));
        Assert.Equal(yes && to == Zone.Graveyard ? "Forest" : "Ox", BottomOf(game, 1));
        Assert.Equal(to == Zone.Graveyard ? 0 : 4 - (mana == "{1}{G}{G}" ? 1 : 0), game.P0().Pool.Total);
    }

    [Theory]
    [InlineData(true, 17, "Exile", 0)]
    [InlineData(false, 20, "Hand", 1)]
    public void Protection_Racket_offers_them_to_pay_off_your_card(bool pays, int life, string zone, int held)
    {
        var game = Start(second: new Do(yes: pays));
        Play(game, "Protection Racket", "{2}{B}");
        var cards = Deck(game, "Ox:3 Elk:3");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, life, held, 20), (Zones(game, cards[0]), Life(game, P1), Hand(game), Life(game)));
        Assert.Equal(Zone.Library, In(game, cards[1]));
    }

    [Theory]
    [InlineData("Infinite Obliteration", "{1}{B}{B}", "Craw Giant", "Lightning Bolt", "creature")]
    [InlineData("Dispossess", "{2}{B}", "Icy Manipulator", "Lightning Bolt", "artifact")]
    public void A_name_of_a_certain_type_is_a_card_of_that_type(string card, string cost, string good, string bad, string type)
    {
        var game = Start(new Do("P1|" + good));
        game.CardNamed = Named;
        Of(game).Named = good;
        var (found, kept) = (Top(game, good, P1), Top(game, bad, P1));
        As(game, card, cost);
        Assert.Equal((Zone.Exile, Zone.Library), (In(game, found), In(game, kept)));
        Assert.Contains(Of(game).Asked, x => x.Prompt == $"Name a {type} card" || x.Prompt == $"Name an {type} card");
        Of(game).Named = bad;
        Grave(game, good, P1);
        As(game, card, cost);
        Assert.Equal(Zone.Library, In(game, kept));
    }

    [Fact]
    public void Sanctuary_Blade_has_its_color_as_soon_as_it_is_attached()
    {
        var game = Start(new Do("Mine", says: "Red"));
        var mine = Mine(game);
        var blade = Put(game, "Sanctuary Blade");
        Pay(game, blade, "{3}", "equip", settle: false);
        ResolveTop(game);
        Assert.Equal((0, "Red", "4/2"), (game.State.Stack.Count, game.State.Object(blade).Chosen("Color"), PT(game, mine)));
        var red = Put(game, Cards.Vanilla("Imp", "{1}{R}", 3, 3), P1);
        Hit(game, red, mine, 2);
        Assert.Equal(0, Damage(game, mine));
    }

    [Theory]
    [InlineData("{1}", false)]
    [InlineData("{2}", true)]
    public void A_plotted_card_is_offered_once_what_it_costs_more_can_be_paid(string mana, bool offered)
    {
        var game = Start();
        Put(game, "Sphere of Resistance");
        Put(game, "Sphere of Resistance", P1);
        var card = Held(game, "Slickshot Show-Off");
        Pool(game, "{1}{R}{2}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && x.Alternative == Game.PlotExile), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, card));
        Turn(game, P0);
        Assert.Equal(offered, For(game, card, mana));
        if (offered) As(game, card, mana);
        Assert.Equal(offered ? Zone.Battlefield : Zone.Exile, In(game, card));
    }

    [Fact]
    public void Aven_Interrupters_plotted_spell_costs_its_owner_two()
    {
        var game = Start();
        Turn(game, P1);
        var ox = As(game, Body("Ox", cost: "{2}"), "{2}", by: P1, settle: false);
        Play(game, "Aven Interrupter", "{1}{W}{W}");
        Turn(game, P0);
        Turn(game, P1);
        As(game, ox, "{2}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, ox));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lichs_Mastery_takes_a_healthy_player_with_it(bool leaves)
    {
        var game = Start();
        var it = Put(game, "Lich's Mastery");
        if (leaves) game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal((leaves, 20), (game.P0().Lost, Life(game)));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(1, 1)]
    public void Sigardas_Splendor_knows_your_life_from_when_it_came(int change, int cards)
    {
        var game = Start();
        Play(game, "Sigarda's Splendor", "{2}{W}{W}");
        Gain(game, change);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Beamsplitter_Mage_copies_the_spell_even_if_it_is_killed_in_response()
    {
        var game = Start(new Do("Beamsplitter Mage|Other"));
        var (it, other) = (Put(game, "Beamsplitter Mage"), Mine(game, name: "Other"));
        As(game, "Giant Growth", "{G}", settle: false);
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((Zone.Graveyard, "5/5"), (In(game, it), PT(game, other)));
    }

    [Fact]
    public void Feather_returns_the_card_though_she_is_gone_by_then()
    {
        var game = Start(new Do("Mine"));
        var (it, mine) = (Put(game, "Feather, the Redeemed"), Mine(game));
        var growth = As(game, "Giant Growth", "{G}");
        Dies(game, it);
        Assert.Equal(("5/5", Zone.Exile), (PT(game, mine), In(game, growth)));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Hand, In(game, growth));
    }

    [Fact]
    public void Grave_Betrayal_lets_what_dies_in_the_end_step_wait_for_the_next()
    {
        var game = Start();
        Put(game, "Grave Betrayal");
        Go(game, Step.End);
        var foe = Foe(game);
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Turn(game, P1, Step.End);
        Assert.Equal((Zone.Battlefield, P0, "3/3"), (In(game, foe), Whose(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Toshiro_casts_the_very_spell_that_killed_the_foe()
    {
        var game = Start(new Do("Foe|Other|Murder"));
        Put(game, "Toshiro Umezawa");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var murder = As(game, Held(game, "Murder"), "{1}{B}{B}{1}{B}{B}", left: 3);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Exile), (In(game, foe), In(game, other), In(game, murder)));
    }

    [Fact]
    public void Giggling_Skitterspike_gone_in_response_stings_with_its_last_power()
    {
        var game = Start(new Do("Giggling Skitterspike"));
        var it = Put(game, "Giggling Skitterspike");
        Count(game, it, "+1/+1", 3);
        As(game, "Giant Growth", "{G}", settle: false);
        Before(game, () => game.MoveToZone(it, Zone.Exile));
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Kotis_stopped_by_a_blocker_exiles_nothing_and_a_declined_spell_stays_exiled()
    {
        var game = Start(new Do(yes: false, few: true));
        Say(game, "", "");
        var it = Put(game, "Kotis, the Fangkeeper");
        var cards = Deck(game, "Ox:1 Elk:1", P1);
        var foe = Foe(game, 0, 9);
        Fight(game, [it], (foe, it));
        Assert.Equal("Library,Library", Zones(game, cards));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(("Exile,Exile", false), (Zones(game, cards), Playable(game, cards[0], "{1}")));
    }

    [Theory]
    [InlineData("Mirrorwing Dragon", "7/8,5/5,5/5")]
    [InlineData("Mine", "6/7,3/3,2/2")]
    public void Mirrorwing_Dragon_spreads_a_spell_of_three_targets_only_if_it_is_all_of_them(string third, string sizes)
    {
        var game = Start();
        ObjectId[] all = [Put(game, "Mirrorwing Dragon"), Mine(game), Mine(game, name: "Other")];
        Aim(game, "Mirrorwing Dragon", "Mirrorwing Dragon", third);
        As(game, "Seeds of Strength", "{G}{W}");
        Assert.Equal(sizes, string.Join(",", all.Select(x => PT(game, x))));
    }
}
