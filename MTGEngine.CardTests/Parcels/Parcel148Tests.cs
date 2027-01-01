using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 148: cards with an ability no other card has, one-shot spells and static abilities most of all.</summary>
public sealed class Parcel148Tests : CardPlay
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

    static ObjectId Outside(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.Log.Count);
        game.Emit(new ObjectCreated(new GameObject(id, card, of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    static void Mill(Game game, int count, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++) game.MoveToZone(game.State.Player(of ?? P0).Library[0], Zone.Graveyard);
        Settle(game);
    }

    static void Poison(Game game, PlayerId who, int count = 1) => game.Emit(new PoisonChanged(who, count));

    [Fact]
    public void Cruel_Calculations_draws_for_the_cards_milled_from_the_target_players_library_this_turn()
    {
        var game = Start(new Do("P1"));
        Mill(game, 2, P1);
        Turn(game, P1);
        Turn(game, P0);
        Mill(game, 3, P1);
        Mill(game, 1);
        game.Discard(P1, Held(game, Trick(), P1));
        game.MoveToZone(game.P1().Graveyard[^2], Zone.Exile);
        Play(game, "Cruel Calculations", "{2}{U}");
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
        Wants(game, "P0");
        Play(game, "Cruel Calculations", "{2}{U}");
        Assert.Equal(4, Hand(game));
    }

    [Theory]
    [InlineData(false, 14)]
    [InlineData(true, 17)]
    public void Hellfire_burns_its_caster_for_three_and_each_creature_that_died(bool exiled, int life)
    {
        var game = Start();
        if (exiled) Put(game, "Rest in Peace", P1);
        var (mine, black, foe, token) = (Mine(game), Mine(game, name: "Shade", cost: "{1}{B}{G}"), Foe(game), Token(game, P1));
        var lasting = Foe(game, name: "Lasting", keywords: "Indestructible");
        Play(game, "Hellfire", "{2}{B}{B}{B}");
        Assert.Equal((exiled ? "Exile,Battlefield,Exile,Battlefield" : "Graveyard,Battlefield,Graveyard,Battlefield", 0), (Zones(game, mine, black, foe, lasting), Tokens(game, P1).Count));
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Fact]
    public void First_Family_counts_the_colors_of_your_permanents_and_of_your_spells_this_turn()
    {
        var game = Start(second: new Do("P1"));
        Play(game, "First Family", "{2}{G}{U}");
        Assert.Equal((2, 22), (Hand(game), Life(game)));
        Foe(game, cost: "{B}");
        Spell(game, "{B}", by: P1);
        Mine(game, cost: "{W}{U}");
        Spell(game, "{R}");
        Play(game, "First Family", "{2}{G}{U}");
        Assert.Equal((6, 26), (Hand(game), Life(game)));
        Turn(game, P1);
        Turn(game, P0);
        Play(game, "First Family", "{2}{G}{U}");
        Assert.Equal((9, 29), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData(true, "5/5 Black Green Creature Spirit Warrior")]
    [InlineData(false, "")]
    public void Kin_Tree_Invocation_makes_a_warrior_as_large_as_your_greatest_toughness(bool creatures, string made)
    {
        var game = Start();
        Foe(game, 1, 9);
        var wall = creatures ? Mine(game, 0, 5) : default;
        if (creatures) Mine(game, 7, 1);
        Play(game, "Kin-Tree Invocation", "{B}{G}");
        Assert.Equal(made, Made(game));
        Assert.Equal(1, game.Log.OfType<ObjectCreated>().Count(x => x.Object.IsToken));
        if (!creatures) return;
        Dies(game, wall);
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Deadly_Tempest_costs_each_player_a_life_for_each_creature_they_controlled_that_was_destroyed()
    {
        var game = Start();
        var (mine, lasting, stolen) = (Mine(game), Mine(game, keywords: "Indestructible"), Foe(game));
        Taken(game, stolen, P0);
        Times(3, () => Foe(game));
        Token(game, P1);
        var stone = Stone(game);
        Play(game, "Deadly Tempest", "{4}{B}{B}");
        Assert.Equal(("18:16", "Graveyard,Battlefield,Graveyard,Battlefield"), (Lives(game), Zones(game, mine, lasting, stolen, stone)));
        Assert.Single(game.State.Battlefield, x => x.Card.Types.Contains("Creature"));
    }

    [Theory]
    [InlineData("spell")]
    [InlineData("activated")]
    [InlineData("triggered")]
    public void Deny_the_Witch_counters_it_and_costs_its_controller_a_life_for_each_of_your_creatures(string what)
    {
        var game = Start(second: new Do("P0"));
        Mine(game);
        Mine(game);
        Foe(game);
        Foe(game);
        Foe(game);
        var (ox, pinger) = (default(ObjectId), what == "activated" ? Put(game, "Prodigal Sorcerer", P1) : default);
        if (what == "spell") ox = As(game, Trick("{1}{G}", "Instant"), "{1}{G}", by: P1, settle: false);
        else if (what == "activated") Act(game, pinger, "", by: P1, settle: false);
        else
        {
            Put(game, "Elvish Visionary", P1);
            game.CheckStateAndTriggers();
        }
        Assert.Single(game.State.Stack);
        Play(game, "Deny the Witch", "{1}{W}{U}{B}");
        Assert.Equal(("20:18", 0, 0), (Lives(game), Hand(game, P1), game.State.Stack.Count));
        if (what == "spell") Assert.Equal(Zone.Graveyard, In(game, ox));
    }

    [Theory]
    [InlineData("green", "Graveyard,Battlefield,Graveyard,Graveyard,Battlefield", 14)]
    [InlineData("white", "Battlefield,Graveyard,Graveyard,Battlefield,Battlefield", 16)]
    public void Reign_of_Terror_destroys_the_creatures_of_one_of_two_colors_for_good(string color, string zones, int life)
    {
        var game = Start(new Do(says: color));
        var (green, white, both) = (Foe(game), Mine(game, cost: "{W}"), Foe(game, cost: "{G}{W}"));
        var (boa, red) = (Put(game, "River Boa", P1), Foe(game, cost: "{R}"));
        Act(game, boa, "{G}", "regenerate", P1);
        Play(game, "Reign of Terror", "{3}{B}{B}");
        Assert.Equal((zones, $"{life}:20"), (Zones(game, green, white, both, boa, red), Lives(game)));
    }

    [Theory]
    [InlineData("Blue", "URG")]
    [InlineData("Black", "BRG")]
    public void Drain_Power_takes_the_mana_of_all_the_target_players_lands(string dual, string taken)
    {
        var game = Start(new Do("P1"));
        Of(game, P1).Words.Enqueue(dual);
        var (forest, plains, sea, maze, own) = (Put(game, "Forest", P1), Put(game, "Plains", P1), Put(game, "Underground Sea", P1), Put(game, "Maze of Ith", P1), Put(game, "Mountain"));
        Tire(game, plains);
        Pool(game, "{R}", P1);
        Tire(game, own);
        game.Emit(new Untapped(own));
        Play(game, "Drain Power", "{U}{U}");
        Assert.Equal((0, "TTTUU"), (game.P1().Pool.Total, Turned(game, forest, plains, sea, maze, own)));
        Assert.Equal(taken, Pooled(game));
    }

    [Fact]
    public void Mark_for_Death_makes_the_target_block_and_keeps_the_others_from_it()
    {
        var game = Start(new Do("Marked"));
        var (one, two) = (Mine(game), Mine(game));
        var (marked, other) = (Foe(game, name: "Marked"), Foe(game, name: "Other"));
        Tire(game, marked);
        Play(game, "Mark for Death", "{3}{R}");
        Assert.Equal("Marked,Other:1", Asked(game));
        Assert.False(Tapped(game, marked));
        Declare(game, one, two);
        Assert.Equal("Marked", Blocks(game, (other, one)));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        var three = Mine(game);
        Declare(game, three);
        Assert.Equal("Other", Blocks(game, (other, three)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Absorb_Identity_may_turn_all_your_shapeshifters_into_the_creature_it_returns(bool yes)
    {
        var game = Start(new Do("Victim", yes: yes));
        var (a, b, bear) = (Mine(game, 1, 1, type: "Shapeshifter", cost: "{U}"), Mine(game, 1, 2, type: "Shapeshifter", cost: "{U}"), Mine(game));
        var (foe, victim) = (Foe(game, 1, 1, type: "Shapeshifter", cost: "{U}"), Foe(game, 4, 5, "Victim", "Ogre", "{2}{R}"));
        Count(game, victim, "+1/+1", 1);
        Play(game, "Absorb Identity", "{1}{U}");
        Assert.Equal((Zone.Hand, 1), (In(game, victim), Hand(game, P1)));
        Assert.Equal(yes ? "4/5 Red Creature Ogre" : "1/1 Blue Creature Shapeshifter", Looks(game, a));
        Assert.Equal(yes ? "4/5 Red Creature Ogre" : "1/2 Blue Creature Shapeshifter", Looks(game, b));
        Assert.Equal("2/2 Green Creature Bear; 1/1 Blue Creature Shapeshifter", Looks(game, bear) + "; " + Looks(game, foe));
        Turn(game, P1);
        Assert.Equal("1/1 Blue Creature Shapeshifter", Looks(game, a));
    }

    [Theory]
    [InlineData("Sided")]
    [InlineData("Gone")]
    public void Coax_from_the_Blind_Eternities_fetches_an_Eldrazi_from_outside_or_from_exile(string wanted)
    {
        var game = Start(new Do(wanted));
        if (wanted == "Gone") Words(game, P0, "exile");
        var (side, gone) = (Outside(game, Creature("Sided", type: "Eldrazi")), Exiled(game, Creature("Gone", type: "Eldrazi")));
        var (bear, theirs, hidden) = (Outside(game, Creature("Bear")), Exiled(game, Creature("Theirs", type: "Eldrazi"), P1), Exiled(game, Creature("Hidden", type: "Eldrazi")));
        game.Emit(new ObjectCreated(game.State.Object(hidden) with { FaceDown = true }));
        Exiled(game, Creature("Ox"));
        Play(game, "Coax from the Blind Eternities", "{2}{U}");
        Assert.Equal((wanted, wanted + ":1"), (HandOf(game), Asked(game)));
        Assert.Equal(wanted == "Sided" ? "Hand,Exile" : "Outside,Hand", Zones(game, side, gone));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Electrodominance_deals_X_and_may_cast_a_spell_of_at_most_X_for_nothing(bool yes)
    {
        var game = Start(new Do("P1|Three", yes: yes));
        var (three, four, land) = (Held(game, Trick("{2}{G}", name: "Three")), Held(game, Trick("{3}{G}", name: "Four")), Held(game, "Forest"));
        As(game, "Electrodominance", "{3}{R}{R}");
        Assert.Equal(("20:17", yes ? "Graveyard,Hand,Hand" : "Hand,Hand,Hand"), (Lives(game), Zones(game, three, four, land)));
        Assert.Equal(yes ? 2 : 1, game.Log.OfType<SpellCast>().Count());
        Assert.DoesNotContain(Offers(game), x => x.Contains("Four") || x.Contains("Forest"));
    }

    [Theory]
    [InlineData("Ox", "{2}{G}", Zone.Graveyard, true)]
    [InlineData("Sure", "{2}{R}", Zone.Stack, true)]
    [InlineData("Cheap", "{1}{G}", Zone.Graveyard, false)]
    public void Reinterpret_counters_a_spell_and_casts_one_worth_no_more(string what, string cost, Zone zone, bool three)
    {
        var game = Start(new Do("Three"));
        var shield = Mine(game, 2, 5);
        var spell = what == "Sure" ? As(game, "Heated Debate", cost, by: P1, settle: false) : As(game, Trick(cost, "Instant", what), cost, by: P1, settle: false);
        var (small, big) = (Held(game, Trick("{2}{G}", name: "Three")), Held(game, Trick("{5}{G}", name: "Six")));
        Play(game, "Reinterpret", "{2}{U}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal((zone, three ? Zone.Graveyard : Zone.Hand, Zone.Hand), (In(game, spell), In(game, small) == Zone.Stack ? Zone.Graveyard : In(game, small), In(game, big)));
        Settle(game);
        Assert.Equal((what == "Sure" ? 4 : 0, three ? Zone.Graveyard : Zone.Hand), (Damage(game, shield), In(game, small)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Haste_Magic_lets_the_exiled_card_be_played_until_your_next_end_step(bool own)
    {
        var game = Start();
        var mine = Mine(game);
        var card = Deck(game, "Rune:1:Instant")[0];
        if (!own) Turn(game, P1);
        Play(game, "Haste Magic", "{1}{R}");
        Assert.Equal(("5/3 Haste", Zone.Exile), (Is(game, mine), In(game, card)));
        Assert.True(CanCast(game, card));
        if (own) Begin(game, Step.Main2);
        else Turn(game, P0);
        Assert.True(For(game, card, "{1}"));
        Assert.Equal(own ? "5/3 Haste" : "2/2", Is(game, mine));
        Go(game, Step.End);
        Assert.False(For(game, card, "{1}"));
    }

    [Fact]
    public void Patriarchs_Bidding_returns_the_creatures_of_every_type_chosen()
    {
        var game = Start();
        Words(game, P0, "Elf");
        Words(game, P1, "Goblin");
        var mine = new[] { "Elf", "Goblin", "Bear" }.Select(x => Grave(game, Creature("My " + x, type: x))).ToArray();
        var theirs = new[] { "Goblin", "Bear", "Elf Warrior" }.Select(x => Grave(game, Body("Their " + x, type: x), P1)).ToArray();
        var held = Held(game, Creature("Held", type: "Elf"));
        Play(game, "Patriarch's Bidding", "{3}{B}{B}");
        Assert.Equal(("My Elf,My Goblin", "Their Elf Warrior,Their Goblin", Zone.Hand), (Alive(game), Alive(game, P1), In(game, held)));
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine[2], theirs[1]));
    }

    [Fact]
    public void Diminishing_Returns_shuffles_all_in_exiles_ten_and_lets_each_draw_up_to_seven()
    {
        var game = Start(new Do(number: 3), new Do(number: 0));
        Times(2, () => Junk(game));
        Grave(game, Trick());
        Junk(game, P1);
        Grave(game, Trick(), P1);
        var it = Play(game, "Diminishing Returns", "{2}{U}{U}");
        Assert.Equal((3, 30, 10, 1), (Hand(game), Library(game), game.P0().Exile.Count, game.P0().Graveyard.Count));
        Assert.Equal((0, 42, 0, 0), (Hand(game, P1), Library(game, P1), game.P1().Exile.Count, game.P1().Graveyard.Count));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.True(Shuffled(game) && Shuffled(game, P1));
        Assert.Equal((0, 7), Of(game).Asked.OfType<ChooseNumber>().Select(x => (x.Min, x.Max)).Single());
    }

    [Fact]
    public void Lithomancers_Focus_prevents_the_damage_of_colorless_sources_alone_this_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, red) = (Mine(game), Charm(game, P1, cost: "{R}"));
        Play(game, "Lithomancer's Focus", "{W}");
        var stone = Stone(game, P1);
        Hit(game, stone, mine, 9);
        Hit(game, stone, P0, 1, false);
        Assert.Equal(("4/4", 0, 19), (PT(game, mine), Damage(game, mine), Life(game)));
        Hit(game, red, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Turn(game, P1);
        Hit(game, stone, mine, 1);
        Assert.Equal(("2/2", 1), (PT(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Brace_for_Impact_turns_the_damage_to_a_multicolored_creature_into_counters()
    {
        var game = Start(new Do("Gold"));
        var (gold, plain, stone) = (Mine(game, name: "Gold", cost: "{G}{W}"), Mine(game), Stone(game));
        Foe(game, name: "Their Gold", cost: "{U}{R}");
        Play(game, "Brace for Impact", "{4}{W}");
        Assert.Equal("Gold,Their Gold:1", Asked(game));
        Hit(game, stone, gold, 3);
        Hit(game, stone, gold, 2);
        Hit(game, stone, plain, 1);
        Assert.Equal((5, 0, 1, 0), (Counters(game, gold), Damage(game, gold), Damage(game, plain), Counters(game, plain)));
        Turn(game, P1);
        Hit(game, stone, gold, 1);
        Assert.Equal((5, 1), (Counters(game, gold), Damage(game, gold)));
    }

    [Fact]
    public void Temper_prevents_the_next_X_damage_and_puts_as_many_counters()
    {
        var game = Start(new Do("Mine"));
        var (mine, stone) = (Mine(game, 2, 3), Stone(game));
        As(game, "Temper", "{3}{1}{W}");
        Hit(game, stone, mine, 1);
        Assert.Equal((1, 0), (Counters(game, mine), Damage(game, mine)));
        Hit(game, stone, mine, 6);
        Assert.Equal((Zone.Battlefield, 3, 4), (In(game, mine), Counters(game, mine), Damage(game, mine)));
        Hit(game, stone, mine, 1);
        Assert.Equal((3, 5), (Counters(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Phalanx_Tactics_raises_the_target_more_than_the_others()
    {
        var game = Start(new Do("Chosen"));
        var (chosen, other, third, foe) = (Mine(game, name: "Chosen"), Mine(game), Mine(game), Foe(game));
        Play(game, "Phalanx Tactics", "{1}{W}");
        Assert.Equal(("4/3; 3/3; 3/3; 2/2", "Chosen,Mine,Mine:1"), (Is(game, chosen, other, third, foe), Asked(game)));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2", Is(game, chosen, other));
    }

    [Fact]
    public void Phyresis_Outbreak_shrinks_their_creatures_by_their_poison()
    {
        var game = Start();
        Poison(game, P0, 3);
        Poison(game, P1, 1);
        var (mine, foe, small) = (Mine(game), Foe(game, 3, 3), Foe(game));
        Play(game, "Phyresis Outbreak", "{2}{B}");
        Poison(game, P1, 1);
        Assert.Equal((3, 3, "2/2; 1/1", Zone.Graveyard), (game.P0().Poison, game.P1().Poison, Is(game, mine, foe), In(game, small)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData(true, "4/4; 4/3 Lifelink; 2/2")]
    [InlineData(false, "4/4; 2/1; 2/2")]
    public void Joint_Assault_raises_the_creature_it_is_paired_with_too(bool paired, string sizes)
    {
        var game = Start(new Do("Mine", yes: paired));
        var mine = Mine(game);
        var pilgrim = Play(game, "Nearheath Pilgrim", "{1}{W}");
        var other = Mine(game, name: "Other");
        Play(game, "Joint Assault", "{G}");
        Assert.Equal(sizes, string.Join("; ", PT(game, mine), (PT(game, pilgrim) + " " + All(game, pilgrim, "Lifelink")).Trim(), PT(game, other)));
        Turn(game, P1);
        Assert.Equal("2/2,2/1", PT(game, mine) + "," + PT(game, pilgrim));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Carom_deals_the_next_one_damage_to_another_creature_instead_and_draws(bool gone)
    {
        var game = Start();
        var (mine, foe, stone) = (Mine(game, 2, 9), Foe(game, 2, 9), Stone(game));
        Aim(game, "Mine", "Foe");
        Play(game, "Carom", "{1}{W}");
        Assert.Equal(1, Hand(game));
        if (gone) Dies(game, foe);
        Hit(game, stone, mine, 3);
        Assert.Equal((gone ? 3 : 2, gone ? 0 : 1), (Damage(game, mine), Damage(game, foe)));
        Hit(game, stone, mine, 1);
        Assert.Equal((gone ? 4 : 3, gone ? 0 : 1), (Damage(game, mine), Damage(game, foe)));
    }

    [Fact]
    public void Harms_Way_turns_the_next_two_damage_of_a_source_on_another_target()
    {
        var game = Start();
        var (mine, foe, other) = (Mine(game, 2, 9), Foe(game), Foe(game, name: "Other"));
        Aim(game, "P1", "Foe");
        Play(game, "Harm's Way", "{W}");
        Hit(game, other, P0, 1);
        Assert.Equal("19:20", Lives(game));
        Hit(game, foe, P0, 1);
        Assert.Equal("19:19", Lives(game));
        Hit(game, foe, mine, 3);
        Assert.Equal(("19:18", 2), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 2);
        Assert.Equal("17:18", Lives(game));
    }

    [Fact]
    public void Mires_Toll_takes_one_of_as_many_revealed_cards_as_you_have_Swamps()
    {
        var game = Start();
        Lands(game, "Swamp", 2);
        foreach (var x in game.State.Battlefield) Tire(game, x.Id);
        Put(game, "Swamp", P1);
        Aim(game, "P1", "B");
        AimOf(game, P1, "A+B");
        foreach (var x in new[] { "A", "B", "C" }) Junk(game, P1, x);
        Play(game, "Mire's Toll", "{B}");
        Assert.Equal(("A,C", "B", "A,B:1"), (HandOf(game, P1), GraveOf(game, P1), Asked(game)));
        Aim(game, "P1", "A");
        Tire(game, Put(game, "Swamp"));
        Play(game, "Mire's Toll", "{B}");
        Assert.Equal("C", HandOf(game, P1));
    }

    [Fact]
    public void Cranial_Extraction_exiles_every_card_of_the_name_from_three_zones()
    {
        var game = Start(new Do("P1"));
        Of(game).Named = "Shock";
        Held(game, "Shock", P1);
        Junk(game, P1);
        Grave(game, "Shock", P1);
        Top(game, "Shock", P1);
        Top(game, "Shock", P1);
        var (mine, theirs) = (Grave(game, "Shock"), Put(game, "Ornithopter", P1));
        Play(game, "Cranial Extraction", "{3}{B}");
        Assert.Equal(("Shock,Shock,Shock,Shock", "Junk", "", 40), (ExileOf(game, P1), HandOf(game, P1), GraveOf(game, P1), Library(game, P1)));
        Assert.Equal("Graveyard,Battlefield", Zones(game, mine, theirs));
        Assert.True(Shuffled(game, P1));
        Assert.Equal("Name a nonland card", Of(game).Asked.OfType<ChooseOne>().Single().Prompt);
    }

    [Theory]
    [InlineData("P0|P1", true, 1, 1)]
    [InlineData("P0|P1", false, 1, 0)]
    [InlineData("P1", true, 0, 1)]
    public void Turtle_Tracks_lets_each_target_player_search_for_a_basic_land(string whom, bool yes, int mine, int theirs)
    {
        var game = Start(new Do(whom), new Do(yes: yes));
        if (whom == "P1") Of(game).Picks.Enqueue("P1");
        Play(game, "Turtle Tracks", "{2}{G}");
        Assert.Equal((mine, theirs), (On(game, "Forest"), On(game, "Plains", P1)));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Tapped);
        Assert.Equal((mine == 1, theirs == 1), (Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Uncage_the_Menagerie_finds_X_creatures_of_different_names_and_mana_value_X()
    {
        var game = Start(new Do("Ox|Elk|Bug"));
        Deck(game, "Ox:2 Ox:2 Elk:2 Bug:2 Fox:3 Ant:1 Rune:2:Instant");
        As(game, "Uncage the Menagerie", "{2}{G}{G}");
        Assert.Equal(2, Hand(game));
        Assert.Equal(2, HandOf(game).Split(',').Distinct().Count());

        Assert.Contains("Bug,Elk,Ox:2", Offers(game));
        Assert.True(Shuffled(game));
    }

    [Theory]
    [InlineData("A+B", "A,B", "C,D,E")]
    [InlineData("", "A,B,C,D,E", "")]
    public void Fact_or_Fiction_gives_you_one_of_the_piles_an_opponent_makes(string pile, string hand, string grave)
    {
        var game = Start(new Do(says: "A,"));
        Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1");
        AimOf(game, P1, pile);
        Play(game, "Fact or Fiction", "{3}{U}");

        Assert.Equal((hand, grave), (HandOf(game), GraveOf(game).Replace("Fact or Fiction", "").Trim(',')));
    }

    [Fact]
    public void Awakening_of_Vitu_Ghazi_makes_a_land_a_legend_for_good()
    {
        var game = Start();
        var (land, theirs) = (Put(game, "Breeding Pool"), Put(game, "Forest", P1));
        Tire(game, land);
        Play(game, "Awakening of Vitu-Ghazi", "{3}{G}{G}");
        Turn(game, P1);
        var now = Now(game, land);
        Assert.Equal(("9/9 Colorless Creature Land Elemental Forest Island", "Haste", true, "Vitu-Ghazi", 9), (Looks(game, land), Kw(game, land), Tapped(game, land), string.Join(",", Filters.NamesOf(game.State.Object(land))), Counters(game, land)));
        Assert.Contains("Legendary", now.Supertypes);
        Assert.Equal("GU", TapsFor(game, land));
        Assert.Equal(Zone.Battlefield, In(game, theirs));
        Turn(game, P0);
        Tire(game, land, Put(game, "Plains"));
        Wants(game, "Plains");
        Play(game, "Awakening of Vitu-Ghazi", "{3}{G}{G}");
        Assert.Equal(1, game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name is "Plains" or "Breeding Pool"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fumble_takes_what_the_creature_wore_and_puts_it_all_on_one_other_creature(bool shielded)
    {
        var game = Start();
        var target = Foe(game, name: "Target");
        var (mine, foe) = shielded ? (Put(game, "Black Knight"), default) : (Mine(game), Foe(game));
        var (mark, blade) = (Wear(game, "Holy Strength", target, P1), Wear(game, "Bonesplitter", target, P1));
        var loose = Put(game, "Leonin Scimitar", P1);
        Aim(game, "Target", shielded ? "Black Knight" : "Mine");
        Play(game, "Fumble", "{1}{U}");
        Assert.Equal((Zone.Hand, P0, P1), (In(game, target), Whose(game, blade), Whose(game, loose)));
        if (shielded)
            Assert.Equal((Zone.Graveyard, null, "2/2"), (In(game, mark), game.State.Object(blade).AttachedTo, PT(game, mine)));
        else
            Assert.Equal((P0, mine, mine, "5/4", "2/2"), (Whose(game, mark), game.State.Object(mark).AttachedTo.Value, game.State.Object(blade).AttachedTo.Value, PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("Vulshok Morningstar", "2/2 Black Creature Germ Phyrexian")]
    [InlineData("Bonesplitter", "")]
    public void Grip_of_Phyresis_steals_an_equipment_for_a_new_Germ(string what, string made)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Wear(game, what, foe, P1);
        Play(game, "Grip of Phyresis", "{2}{U}");
        Assert.Equal((P0, made, "2/2"), (Whose(game, it), Made(game), PT(game, foe)));
        Assert.Equal(made == "" ? null : Tokens(game)[0].Id, game.State.Object(it).AttachedTo);
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, it));
    }

    [Fact]
    public void Yare_lets_a_defending_creature_block_two_more()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 20);
        var other = Mine(game, name: "Other");
        var foes = Enumerable.Range(0, 4).Select(_ => Foe(game)).ToArray();
        var yare = Held(game, "Yare");
        Assert.False(Castable(game, yare, "{2}{W}"));
        Turn(game, P1);
        Declare(game, foes);
        Play(game, "Yare", "{2}{W}");
        Assert.Equal(("5/20", "Mine,Other:1"), (PT(game, mine), Asked(game)));
        Combat(game, Step.DeclareBlockers, [], [.. foes.Select(x => (mine, x)), .. foes.Select(x => (other, x))]);
        Assert.Equal((3, 1), (foes.Count(x => game.State.Object(mine).Blocks(x)), foes.Count(x => game.State.Object(other).Blocks(x))));
        Strike(game);
        Turn(game, P0);
        Assert.Equal("2/20", PT(game, mine));
    }

    [Theory]
    [InlineData("A:1 B:1 C:1 D:1", "B", "C", "A")]
    [InlineData("A:1 B:1", "B", "A", "")]
    public void Moment_of_Truth_sorts_the_top_three_cards(string cards, string hand, string grave, string bottom)
    {
        var game = Start();
        if (bottom == "") game.Emit(new LibraryShuffled(P0, []));
        Deck(game, cards);
        Aim(game, hand, grave);
        Play(game, "Moment of Truth", "{1}{U}");

        Assert.Equal((hand, grave + ",Moment of Truth"), (HandOf(game), GraveOf(game)));
        if (bottom == "") Assert.Equal(0, Library(game));
        else Assert.Equal((bottom, "D"), (BottomOf(game, 1), TopOf(game, 1)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sinister_Waltz_returns_two_of_three_at_random_and_puts_the_third_away(bool gone)
    {
        var game = Start();
        var cards = new[] { "A", "B", "C" }.Select(x => Grave(game, Creature(x))).ToArray();
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
        Play(game, "Sinister Waltz", "{3}{B}{R}", settle: false);
        if (gone) game.MoveToZone(cards[1], Zone.Exile);
        Settle(game);
        if (gone) Assert.Equal("Battlefield,Exile,Battlefield", Zones(game, cards));
        else
        {
            Assert.Equal(2, cards.Count(x => In(game, x) == Zone.Battlefield));
            Assert.Equal(cards.Single(x => In(game, x) != Zone.Battlefield), game.P0().Library[^1]);
        }
        Assert.Single(Of(game).Asked.OfType<ChooseTargets>());
        var few = Start();
        Grave(few, Creature("A"));
        Grave(few, Creature("B"));
        Assert.False(Castable(few, Held(few, "Sinister Waltz"), "{3}{B}{R}"));
    }

    [Fact]
    public void Stargaze_looks_at_twice_X_cards_keeps_X_and_costs_X_life()
    {
        var game = Start(new Do("B|D"));
        Deck(game, "A:1 B:1 C:1 D:1 E:1");
        As(game, "Stargaze", "{2}{B}{B}");
        Assert.Equal(("B,D", "A,C,Stargaze", "18:20", "E"), (HandOf(game), GraveOf(game), Lives(game), TopOf(game, 1)));
    }

    [Fact]
    public void Stargaze_with_a_short_library_takes_what_there_is()
    {
        var game = Start();
        game.Emit(new LibraryShuffled(P0, []));
        Deck(game, "A:1 B:1");
        As(game, "Stargaze", "{3}{B}{B}");
        Assert.Equal(("A,B", "Stargaze", 17), (HandOf(game), GraveOf(game), Life(game)));
    }

    [Fact]
    public void Death_or_Glory_returns_the_pile_an_opponent_leaves()
    {
        var game = Start(second: new Do(says: "A, B"));
        foreach (var x in new[] { "A", "B", "C" }) Grave(game, Creature(x));
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
        Aim(game, "A+B");
        Play(game, "Death or Glory", "{4}{W}");
        Assert.Equal(("C", "A,B", "Death or Glory,Trick", "Theirs"), (Alive(game), ExileOf(game), GraveOf(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Boundless_Realms_doubles_your_lands()
    {
        var game = Start();
        foreach (var x in new[] { "Forest", "Maze of Ith", "Island" }) Tire(game, Put(game, x));
        Mine(game);
        Put(game, "Plains", P1);
        Deck(game, "Karakas Swamp Ox:2");
        Play(game, "Boundless Realms", "{6}{G}");
        var all = game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.Types.Contains("Land")).ToList();
        Assert.Equal((6, true, true, 0), (all.Count, all.All(x => x.Tapped), all.Any(x => x.Card.Name == "Swamp"), On(game, "Karakas")));
        Assert.True(Shuffled(game));
    }

    [Fact]
    public void Connive_takes_a_small_creature_for_good()
    {
        var game = Start();
        var (small, big) = (Foe(game, name: "Small"), Foe(game, 3, 1, "Big"));
        Half(game, "Connive // Concoct", "{2}{U}{B}", -1);
        Assert.Equal((P0, P1, "Small:1"), (Whose(game, small), Whose(game, big), Asked(game)));
        Count(game, small, "+1/+1", 3);
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, small));
        Assert.True(For(game, Held(game, "Connive // Concoct", P0), "{2}{U}{U}") == false);
    }

    [Fact]
    public void Concoct_surveils_three_and_then_returns_a_creature_even_one_just_binned()
    {
        var game = Start(new Do("New"));
        Deck(game, "New:5 Ox:1 Elk:1 Fox:1");
        Grave(game, Creature("Old"));
        Grave(game, Creature("Theirs"), P1);
        Half(game, "Connive // Concoct", "{3}{U}{B}", Game.BackFaceCast);
        Assert.Equal(("3", "New"), (Scried(game, surveil: true), Alive(game)));
        Assert.DoesNotContain("Theirs", Asked(game));
    }

    [Fact]
    public void Ad_Nauseam_reveals_and_pays_life_as_long_as_you_like()
    {
        var game = Start();
        Deck(game, "A:3 Forest B:4 C:2 D:1");
        foreach (var x in new[] { true, true, false }) Of(game).Yes.Enqueue(x);
        Play(game, "Ad Nauseam", "{3}{B}{B}");
        Assert.Equal(("A,B,Forest", 13, "C"), (HandOf(game), Life(game), TopOf(game, 1)));
        Assert.Equal(3, Of(game).Asked.OfType<YesNo>().Count());

    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Call_from_the_Grave_brings_back_a_random_creature_and_burns_you_for_its_mana_value(bool any)
    {
        var game = Start();
        if (any) Grave(game, Creature("Ox", cost: "{3}{G}"), P1);
        Grave(game, Trick("{6}"), P1);
        Grave(game, Trick("{6}"));
        Play(game, "Call from the Grave", "{2}{B}");
        Assert.Equal((any ? "Ox" : "", any ? 16 : 20), (Alive(game), Life(game)));
        Assert.Empty(Of(game).Asked.OfType<ChooseTargets>());
    }

    [Fact]
    public void Addle_makes_a_player_discard_a_card_of_the_color_chosen()
    {
        var game = Start(new Do("P1", says: "Red"));
        Aim(game, "P1", "Gold");
        foreach (var (name, cost) in new[] { ("Ember", "{R}"), ("Gold", "{R}{W}"), ("Blue", "{U}"), ("Grey", "{2}") }) Held(game, Trick(cost, name: name), P1);
        Play(game, "Addle", "{1}{B}");
        Assert.Equal(("Blue,Ember,Grey", "Gold", "Ember,Gold:1"), (HandOf(game, P1), GraveOf(game, P1), Asked(game)));
        Assert.Equal(5, Of(game).Asked.OfType<ChooseOne>().Single().Options.Count);
    }

    [Fact]
    public void Abandon_Hope_trades_X_cards_for_X_of_an_opponents()
    {
        var game = Start(new Do("P1|One|Two|A|C"));
        foreach (var x in new[] { "One", "Two", "Three" }) Junk(game, name: x);
        foreach (var x in new[] { "A", "B", "C" }) Junk(game, P1, x);
        As(game, "Abandon Hope", "{2}{1}{B}");
        Assert.Equal(("Three", "B", "A,C"), (HandOf(game), HandOf(game, P1), GraveOf(game, P1)));
        var poor = Held(game, "Abandon Hope");
        As(game, poor, "{1}{1}{B}");
        Assert.Equal(("", ""), (HandOf(game), HandOf(game, P1)));
        Assert.False(For(game, Held(game, "Abandon Hope"), "{B}"));
    }

    [Theory]
    [InlineData("Barrin's Spite", false)]
    [InlineData("Barrin's Spite", true)]
    [InlineData("Retribution", false)]
    [InlineData("Retribution", true)]
    [InlineData("Cannibalize", false)]
    public void Of_two_targets_of_one_player_one_goes_and_the_other_fares_differently(string card, bool gone)
    {
        var game = Start(new Do("Foe|Other"), new Do("Other"));
        var (foe, other) = (Foe(game, 3, 3), Foe(game, 4, 4, "Other"));
        if (card == "Retribution") Mine(game);
        var cost = card == "Barrin's Spite" ? "{2}{U}{B}" : card == "Retribution" ? "{2}{R}{R}" : "{1}{B}";
        if (card == "Cannibalize") Aim(game, "Foe", "Foe+Other", "Other");
        Play(game, card, cost, settle: false);
        if (gone) Dies(game, foe);
        Settle(game);

        var rest = card switch { "Barrin's Spite" => "Hand", "Retribution" => "Battlefield", _ => "Battlefield" };
        Assert.Equal(gone ? "Graveyard,Graveyard" : rest + (card == "Cannibalize" ? ",Exile" : ",Graveyard"), Zones(game, foe, other));
        if (card == "Retribution" && !gone) Assert.Equal(("2/2", 1), (PT(game, foe), Counters(game, foe, "-1/-1")));
        if (card == "Cannibalize") Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("Barrin's Spite", "{2}{U}{B}", true)]
    [InlineData("Retribution", "{2}{R}{R}", false)]
    [InlineData("Cannibalize", "{1}{B}", true)]
    public void It_wants_two_creatures_of_the_same_player(string card, string cost, bool own)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Assert.False(Castable(game, Held(game, card), cost));
        Mine(game);
        Assert.Equal(own, Castable(game, Held(game, card), cost));
        Foe(game);
        Assert.True(Castable(game, Held(game, card), cost));
    }

    [Fact]
    public void Cataclysm_leaves_each_player_one_of_four_types()
    {
        var game = Start(new Do("Keep|Golem|Plains"), new Do("Keep"));
        var golem = Put(game, Golem(), P0);
        var (bear, keep) = (Mine(game), Mine(game, name: "Keep"));
        var (one, two) = (Charm(game, name: "Keep"), Charm(game));
        var (land, other) = (Put(game, "Plains"), Put(game, "Forest"));
        Tire(game, land, other);
        var walker = Walker(game);
        var (theirs, second) = (Foe(game, name: "Keep"), Foe(game));
        Play(game, "Cataclysm", "{2}{W}{W}");
        Assert.Equal(("Golem,Keep,Keep,Plains", "Keep"), (Alive(game), Alive(game, P1)));
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, bear, two, other, walker, second));
    }

    [Theory]
    [InlineData("Shock", 0)]
    [InlineData("pinger", 0)]
    [InlineData("Pyroclasm", 2)]
    public void Silhouette_prevents_the_damage_of_what_targets_the_creature(string what, int damage)
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game, 2, 9);
        var other = Mine(game, 2, 9, "Other");
        Play(game, "Silhouette", "{1}{U}");
        if (what == "pinger") Act(game, Put(game, "Prodigal Sorcerer", P1), "", by: P1);
        else if (what == "Shock") As(game, "Shock", "{R}", by: P1);
        else As(game, "Pyroclasm", "{1}{R}");
        Assert.Equal(damage, Damage(game, mine));
        Wants(game, "Other", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(damage + 2, Damage(game, other));
        Turn(game, P1);
        Wants(game, "Mine", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(2, Damage(game, mine));
    }

    [Theory]
    [InlineData("WWWL", 3, 6)]
    [InlineData("WWLW", 3, 0)]
    [InlineData("WL", 1, 2)]
    [InlineData("LW", 0, 0)]
    public void Squees_Revenge_draws_two_for_each_flip_if_all_are_won(string coins, int number, int drawn)
    {
        var game = Start(new Do(number: number));
        bool Ready()
        {
            var next = game.Rng.Copy();
            return coins.All(x => next.Next(2) == 0 == (x == 'W'));
        }
        while (!Ready()) game.Rng.Next();
        Play(game, "Squee's Revenge", "{1}{U}{R}");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Celestial_Judgment_spares_one_creature_of_each_power()
    {
        var game = Start(new Do("Keep"));
        var (two, kept, one, three) = (Mine(game), Mine(game, name: "Keep"), Foe(game, 1, 1), Foe(game, 3, 3, "Keep"));
        var (dead, sure) = (Foe(game, 3, 1), Foe(game, 2, 2, keywords: "Indestructible"));
        Play(game, "Celestial Judgment", "{4}{W}{W}");
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, two, kept, one, three, dead, sure));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_Partition_lets_the_owner_play_the_card_dearer_for_an_opponent(bool theirs)
    {
        var game = Start();
        var it = Put(game, Trick("{1}", "Artifact", "Relic"), theirs ? P1 : P0);
        Put(game, "Island", P1);
        Play(game, "Soul Partition", "{1}{W}");
        Assert.Equal((Zone.Exile, "Relic:1"), (In(game, it), Asked(game)));
        Turn(game, P1);
        if (!theirs) Turn(game, P0);
        foreach (var x in game.State.Battlefield) Tire(game, x.Id);
        Assert.False(For(game, it, theirs ? "{2}" : "", by: theirs ? P1 : P0));
        Assert.False(For(game, it, "{5}", by: theirs ? P0 : P1));
        As(game, it, theirs ? "{3}" : "{1}", by: theirs ? P1 : P0);
        Assert.Equal((Zone.Battlefield, theirs ? P1 : P0), (In(game, it), Whose(game, it)));
    }

    [Theory]
    [InlineData("none", 3)]
    [InlineData("own", 0)]
    public void Modify_Memory_swaps_two_creatures_and_draws_if_you_then_control_neither(string what, int drawn)
    {
        var game = Start(new Do("A|B"));
        var b = Foe(game, 3, 3, "B");
        var a = Mine(game, name: "A");
        if (what == "own")
        {
            Play(game, "Modify Memory", "{4}{U}");
            Assert.Equal((P1, P0, drawn), (Whose(game, a), Whose(game, b), Hand(game)));
            Turn(game, P1);
            Assert.Equal((P1, P0), (Whose(game, a), Whose(game, b)));
            return;
        }
        Taken(game, a, P1);
        Assert.False(Castable(game, Held(game, "Modify Memory"), "{4}{U}"));
        Taken(game, a, P0);
        game.MoveToZone(game.P0().Hand[0], Zone.Graveyard);
        Play(game, "Modify Memory", "{4}{U}", settle: false);
        Taken(game, a, P1);
        Settle(game);
        Assert.Equal((P1, P1, drawn), (Whose(game, a), Whose(game, b), Hand(game)));
    }

    [Theory]
    [InlineData("Night", "4/2", 4)]
    [InlineData("Day", "2/2", 2)]
    [InlineData(null, "2/2", 2)]
    public void Wolf_Strike_hits_harder_at_night(string when, string size, int damage)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        if (when is not null) game.SetDayNight(when);
        Play(game, "Wolf Strike", "{2}{G}");
        Assert.Equal((size, damage, 0), (PT(game, mine), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData("+1/+1", 5, 0, false)]
    [InlineData("charge", 0, 5, false)]
    [InlineData("charge", 0, 5, true)]
    public void Dismantle_moves_as_many_counters_to_an_artifact_of_yours(string kind, int plus, int charge, bool sure)
    {
        var game = Start(new Do("Target|Keep", says: kind));
        var target = Put(game, Golem("Target") with { Keywords = sure ? ["Indestructible"] : [] }, P1);
        Count(game, target, "fuse", 3);
        Count(game, target, "+1/+1", 2);
        var (keep, other) = (Stone(game, name: "Keep"), Stone(game));
        Play(game, "Dismantle", "{2}{R}");
        Assert.Equal((sure ? Zone.Battlefield : Zone.Graveyard, plus, charge, 0), (In(game, target), Counters(game, keep), Counters(game, keep, "charge"), Counters(game, other) + Counters(game, other, "charge")));
    }

    [Fact]
    public void Dismantle_of_a_bare_artifact_puts_nothing()
    {
        var game = Start(new Do("Target"));
        var (target, keep) = (Stone(game, P1, "Target"), Stone(game));
        Play(game, "Dismantle", "{2}{R}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, target), Counters(game, keep) + Counters(game, keep, "charge")));
    }

    [Theory]
    [InlineData("liliana", 17)]
    [InlineData("jace", 20)]
    [InlineData("creature", 20)]
    public void Lilianas_Defeat_destroys_a_black_one_and_shames_a_Liliana(string what, int life)
    {
        var game = Start();
        Foe(game);
        var it = what == "creature" ? Foe(game, name: "Shade", cost: "{B}") : Put(game, Thing("Walker", "{B}", "Planeswalker") with { Subtypes = [what == "liliana" ? "Liliana" : "Jace"] }, P1);
        if (what != "creature") game.Emit(new CountersChanged(it, "loyalty", 4));
        Play(game, "Liliana's Defeat", "{B}");
        Assert.Equal((Zone.Graveyard, $"20:{life}", what == "creature" ? "Shade:1" : "Walker:1"), (In(game, it), Lives(game), Asked(game)));
    }

    [Theory]
    [InlineData("{W}", 5)]
    [InlineData("{U}{G}", 5)]
    [InlineData("{W}{U}", 5)]
    [InlineData("{B}{G}", 1)]
    public void Lithomantic_Barrage_strikes_white_and_blue_harder_and_cant_be_countered(string cost, int damage)
    {
        var game = Start();
        var foe = Foe(game, 1, 9, cost: cost);
        Play(game, "Lithomantic Barrage", "{R}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("P1", true, 18, 0)]
    [InlineData("P1", false, 16, 0)]
    [InlineData("Foe", true, 20, 2)]
    [InlineData("Foe", false, 20, 4)]
    public void Rhystic_Lightning_is_halved_for_two_mana(string at, bool pays, int life, int damage)
    {
        var game = Start(new Do(at), new Do(yes: pays));
        var foe = Foe(game, 1, 9);
        Lands(game, "Island", 2, P1);
        Play(game, "Rhystic Lightning", "{2}{R}");
        Assert.Equal(($"20:{life}", damage, pays ? 2 : 0), (Lives(game), Damage(game, foe), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Power_Sink_taps_out_who_does_not_pay(bool pays)
    {
        var game = Start(new Do("Trick"), new Do(yes: pays));
        var (forest, island, maze, orb) = (Put(game, "Forest", P1), Put(game, "Island", P1), Put(game, "Maze of Ith", P1), Put(game, "Sol Ring", P1));
        var mine = Put(game, "Mountain");
        Tire(game, mine);
        var spell = As(game, Trick("{1}{G}", "Instant"), "{1}{G}", by: P1, settle: false);
        if (!pays) Pool(game, "{R}", P1);
        As(game, "Power Sink", "{1}{U}");
        Assert.Equal(pays ? 1 : 2, game.State.Battlefield.Count(x => x.Tapped && x.Controller == P1));
        Assert.Equal((Zone.Graveyard, 0, false), (In(game, spell), game.P1().Pool.Total, Tapped(game, maze)));
        if (!pays) Assert.Equal("TTUU", Turned(game, forest, island, maze, orb));
        Assert.Equal(pays ? 0 : 1, game.Log.OfType<Countered>().Count());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Minamos_Meddling_strips_the_hand_of_what_was_spliced(bool spliced)
    {
        var game = Start(new Do("Kodama's Might"), new Do("Foe|Mine|Glacial Ray", yes: spliced));
        Foe(game);
        var might = Held(game, "Kodama's Might", P1);
        var (ray, second, other) = (Held(game, "Glacial Ray", P1), Held(game, "Glacial Ray", P1), Junk(game, P1));
        Held(game, "Glacial Ray");
        As(game, might, "{G}{1}{R}", by: P1, settle: false, left: spliced ? 0 : 2);
        Play(game, "Minamo's Meddling", "{2}{U}{U}");
        Assert.Equal(Zone.Graveyard, In(game, might));
        Assert.Equal(spliced ? "Graveyard,Graveyard,Hand" : "Hand,Hand,Hand", Zones(game, ray, second, other));
        Assert.Equal("Glacial Ray", HandOf(game));
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Mind_Bomb_burns_each_player_for_the_cards_not_discarded()
    {
        var game = Start(second: new Do(few: false));
        foreach (var x in new[] { "A", "B", "C", "D" })
        {
            Junk(game, name: x);
            Junk(game, P1, x);
        }
        Aim(game, "B");
        AimOf(game, P1, "A+C+D");
        Play(game, "Mind Bomb", "{U}");
        Assert.Equal(("A,C,D", "B", "18:20"), (HandOf(game), HandOf(game, P1), Lives(game)));
        Aim(game, "");
        AimOf(game, P1, "B");
        Play(game, "Mind Bomb", "{U}");
        Assert.Equal(("A,C,D", "", "15:18"), (HandOf(game), HandOf(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData("P1", 0, "20:18")]
    [InlineData("P1", 1, "20:17")]
    [InlineData("P0", 1, "18:20")]
    public void Cerebral_Vortex_burns_for_every_card_drawn_this_turn(string who, int before, string lives)
    {
        var game = Start(new Do(who));
        Draws(game, 3, P1);
        Turn(game, P1);
        Draws(game, before, P1);
        Play(game, "Cerebral Vortex", "{1}{U}{R}");
        Assert.Equal((lives, who == "P0" ? 2 : 0), (Lives(game), Hand(game)));
    }

    [Fact]
    public void Aura_Barbs_makes_every_enchantment_sting_its_controller_and_auras_their_creature()
    {
        var game = Start();
        var (mine, land) = (Mine(game, 2, 9), Put(game, "Forest"));
        Tire(game, land);
        var (charm, pact, growth) = (Charm(game), Wear(game, "Holy Strength", mine, P1), Wear(game, "Wild Growth", land, P1));
        Stone(game);
        Play(game, "Aura Barbs", "{2}{R}");
        Assert.Equal(("18:16", 2), (Lives(game), Damage(game, mine)));
        Assert.Equal(4, game.Log.OfType<DamageDealt>().Count(x => x.Source is { } from && new[] { charm, pact, growth }.Contains(from)));
    }

    [Fact]
    public void Phyrexian_Rebirth_makes_a_Horror_of_the_creatures_it_destroyed()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Token(game, P1);
        var boa = Put(game, "River Boa", P1);
        Act(game, boa, "{G}", "regenerate", P1);
        var sure = Foe(game, name: "Sure", keywords: "Indestructible");
        var hurt = Put(game, "Hex Parasite", P1);
        Play(game, "Phyrexian Rebirth", "{4}{W}{W}");
        Assert.Equal(("4/4 Colorless Artifact Creature Horror Phyrexian", "River Boa,Sure"), (Made(game), Alive(game, P1)));
        Assert.Equal(Zone.Graveyard, In(game, hurt));
    }

    [Fact]
    public void Tourachs_Canticle_takes_the_card_you_choose_and_one_at_random()
    {
        var game = Start();
        foreach (var x in new[] { "A", "B", "C" }) Junk(game, P1, x);
        Aim(game, "B");
        Play(game, "Tourach's Canticle", "{3}{B}");
        Assert.Equal((1, 2, true), (Hand(game, P1), game.P1().Graveyard.Count, GraveOf(game, P1).Contains('B')));
        Assert.Empty(Of(game, P1).Asked);
        Play(game, "Tourach's Canticle", "{3}{B}");
        Assert.Equal(0, Hand(game, P1));
    }

    [Theory]
    [InlineData("Smallpox", "{B}{B}", 1)]
    [InlineData("Death Cloud", "{2}{B}{B}{B}", 2)]
    public void Each_player_loses_as_much_of_everything(string card, string mana, int each)
    {
        var game = Start(new Do("Junk|Lost|Forest"), new Do("Junk|Lost|Plains"));
        foreach (var who in new[] { P0, P1 })
        {
            Times(2, () => Junk(game, who));
            Times(2, () => Put(game, Body("Lost"), who));
            Times(2, () => Tire(game, Put(game, who == P0 ? "Forest" : "Plains", who)));
            Held(game, "Karakas", who);
            Put(game, Body("Kept"), who);
            Tire(game, Put(game, "Maze of Ith", who));
            Stone(game, who);
        }
        As(game, card, mana);
        foreach (var who in new[] { P0, P1 })
            Assert.Equal((20 - each, 3 - each, 2 - each, 2 - each, 1, 1, 1), (Life(game, who), Hand(game, who), On(game, "Lost", who), On(game, who == P0 ? "Forest" : "Plains", who), On(game, "Kept", who), On(game, "Maze of Ith", who), On(game, "Stone", who)));
    }

    [Fact]
    public void Biogenic_Upgrade_distributes_three_counters_and_doubles_what_is_there()
    {
        var game = Start();
        Aim(game, "A+B");
        Of(game).Numbers.Enqueue(1);
        Of(game).Numbers.Enqueue(2);
        var (a, b, c) = (Mine(game, name: "A"), Foe(game, name: "B"), Mine(game, name: "C"));
        Count(game, a, "+1/+1", 2);
        Count(game, c, "+1/+1", 1);
        Play(game, "Biogenic Upgrade", "{4}{G}{G}");
        Assert.Equal("6,4,1", Counted(game, "+1/+1", a, b, c));
    }

    [Fact]
    public void Telekinesis_stills_an_attacker_for_two_untap_steps()
    {
        var game = Start();
        var (foe, other) = (Foe(game, 3, 3, "Target"), Foe(game));
        Turn(game, P1);
        Aim(game, "Target");
        Declare(game, foe, other);
        Play(game, "Telekinesis", "{U}{U}");
        Assert.True(Tapped(game, foe));
        Strike(game);
        Assert.Equal("18:20", Lives(game));
        Hit(game, foe, P0, 1, false);
        Assert.Equal("17:20", Lives(game));
        List<bool> turned = [];
        for (var i = 0; i < 3; i++)
        {
            Turn(game, P0, Step.Untap);
            Turn(game, P1, Step.Untap);
            turned.Add(Tapped(game, foe));
            Assert.False(Tapped(game, other));
        }
        Assert.Equal([true, true, false], turned);
        Declare(game, foe);
        Strike(game);
        Assert.Equal("14:20", Lives(game));
    }

    [Fact]
    public void Sway_of_the_Stars_starts_everyone_over_with_seven_cards_and_seven_life()
    {
        var game = Start();
        var (mine, lent, theirs) = (Mine(game), Mine(game, name: "Lent"), Foe(game));
        Taken(game, lent, P1);
        Token(game);
        Tire(game, Put(game, "Forest"));
        Junk(game);
        Grave(game, Trick());
        Junk(game, P1);
        Lose(game, 15, P1);
        var it = Play(game, "Sway of the Stars", "{8}{U}{U}");
        Assert.Equal(("7:7", 7, 7, 38, 35), (Lives(game), Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Assert.Equal((0, Zone.Graveyard, 1), (game.State.Battlefield.Count(), In(game, it), game.P0().Graveyard.Count));
        Assert.DoesNotContain(new[] { mine, lent, theirs }, x => In(game, x) is not (Zone.Library or Zone.Hand));
    }

    [Theory]
    [InlineData("P1", 41, 7, 21, 3)]
    [InlineData("P0", 40, 20, 20, 10)]
    public void Peer_into_the_Abyss_draws_half_the_library_for_half_the_life(string who, int library, int life, int drawn, int left)
    {
        var game = Start(new Do(who));
        var player = who == "P0" ? P0 : P1;
        if (library == 41) Top(game, "Shock", P1);
        Lose(game, 20 - life, player);
        Play(game, "Peer into the Abyss", "{4}{B}{B}{B}");
        Assert.Equal((drawn, left), (Hand(game, player), Life(game, player)));
    }

    [Fact]
    public void Hex_Magic_swaps_the_hand_for_new_cards_and_lets_the_old_be_played_until_your_next_turn_ends()
    {
        var game = Start();
        var (trick, land) = (Held(game, Trick()), Held(game, "Karakas"));
        Play(game, "Hex Magic", "{2}{R}");
        Assert.Equal(("Exile,Exile", "Forest,Forest"), (Zones(game, trick, land), HandOf(game)));
        Assert.True(For(game, trick, "{1}"));
        Assert.False(For(game, trick, "{1}", by: P1));
        Turn(game, P1);
        Turn(game, P0);
        LandFrom(game, land);
        Begin(game, Step.Main2);
        Assert.True(For(game, trick, "{1}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, trick, "{1}"));
    }

    [Fact]
    public void Praetors_Grasp_steals_a_card_out_of_an_opponents_library_face_down()
    {
        var game = Start(new Do("Prize"));
        var prize = Top(game, Trick("{1}{R}", name: "Prize"), P1);
        Top(game, "Shock", P1);
        Play(game, "Praetor's Grasp", "{1}{B}{B}");
        Assert.Equal((Zone.Exile, true, 41), (In(game, prize), game.State.Object(prize).FaceDown, Library(game, P1)));
        Assert.True(Shuffled(game, P1));
        Assert.Equal((false, false, true), (For(game, prize, "{2}"), For(game, prize, "{1}{R}", by: P1), For(game, prize, "{1}{R}")));
        Turn(game, P1);
        Turn(game, P0);
        Turn(game, P1);
        Turn(game, P0);
        As(game, prize, "{1}{R}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, prize), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Suspend_Aggression_exiles_two_cards_that_their_owners_may_play_until_their_next_turn_ends()
    {
        var game = Start();
        var (foe, top) = (Put(game, Trick("{1}{U}", "Artifact", "Relic"), P1), Top(game, Trick("{1}{R}", "Instant")));
        Put(game, "Forest", P1);
        Play(game, "Suspend Aggression", "{1}{R}{W}");
        Assert.Equal(("Exile,Exile", "Relic:1"), (Zones(game, foe, top), Asked(game)));
        Assert.True(For(game, top, "{1}{R}"));
        Turn(game, P1);
        Assert.Equal((true, false), (For(game, foe, "{1}{U}", by: P1), For(game, foe, "{1}{U}")));
        Turn(game, P0);
        Assert.Equal((true, false), (For(game, top, "{1}{R}"), For(game, top, "{1}{R}", by: P1)));
        Turn(game, P1);
        Assert.Equal((false, false), (For(game, foe, "{1}{U}", by: P1), For(game, top, "{1}{R}")));
    }

    [Fact]
    public void Biomantic_Mastery_draws_for_the_creatures_of_two_players()
    {
        var game = Start();
        Times(2, () => Mine(game));
        Times(3, () => Foe(game));
        Stone(game);
        Aim(game, "P0", "P1");
        As(game, "Biomantic Mastery", "{4}{G}{U}{G}");
        Assert.Equal((5, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Moonlight_Bargain_sells_each_of_five_cards_for_two_life()
    {
        var game = Start();
        Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1");
        foreach (var x in new[] { true, false, true, true, false }) Of(game).Yes.Enqueue(x);
        Play(game, "Moonlight Bargain", "{3}{B}{B}");
        Assert.Equal((3, 14, 3, "F"), (Hand(game), Life(game), game.P0().Graveyard.Count, TopOf(game, 1)));
        Assert.Equal(5, Of(game).Asked.OfType<YesNo>().Count());
    }

    [Fact]
    public void Moonlight_Bargain_cannot_sell_for_life_you_lack()
    {
        var game = Start();
        Lose(game, 17);
        Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1");
        Play(game, "Moonlight Bargain", "{3}{B}{B}");
        Assert.Equal((1, 1, 5), (Hand(game), Life(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Scrambleverse_deals_all_nonland_permanents_out_at_random_untapped()
    {
        var game = Start();
        var mine = Enumerable.Range(0, 8).Select(_ => Mine(game)).ToArray();
        var theirs = Enumerable.Range(0, 8).Select(_ => Stone(game, P1)).ToArray();
        var land = Put(game, "Forest");
        Tire(game, [.. mine, .. theirs, land]);
        Play(game, "Scrambleverse", "{6}{R}{R}");
        Assert.InRange(mine.Count(x => Whose(game, x) == P1), 1, 7);
        Assert.InRange(theirs.Count(x => Whose(game, x) == P0), 1, 7);
        Assert.Equal((true, P0, true), (mine.Concat(theirs).All(x => !Tapped(game, x)), Whose(game, land), Tapped(game, land)));
        var was = mine.Concat(theirs).Select(x => Whose(game, x)).ToList();
        Turn(game, P1);
        Assert.Equal(was, mine.Concat(theirs).Select(x => Whose(game, x)));
    }

    [Fact]
    public void Jabaris_Influence_turns_an_attacker_over_after_combat()
    {
        var game = Start(new Do("Foe"));
        var (foe, home, shade, golem) = (Foe(game), Foe(game, name: "Home"), Foe(game, name: "Shade", cost: "{B}"), Put(game, Golem(), P1));
        var it = Held(game, "Jabari's Influence");
        Turn(game, P1);
        Assert.False(Castable(game, it, "{3}{W}{W}"));
        Declare(game, foe, shade, golem);
        Assert.False(Castable(game, it, "{3}{W}{W}"));
        Strike(game);
        Begin(game, Step.Main2, P1);
        As(game, it, "{3}{W}{W}");
        Assert.Equal((P0, "1/2", "Foe:1", 1), (Whose(game, foe), PT(game, foe), Asked(game), Counters(game, foe, "-1/-0")));
        Turn(game, P0);
        Assert.Equal((P0, P1, "1/2"), (Whose(game, foe), Whose(game, home), PT(game, foe)));
    }

    [Fact]
    public void Mercy_Killing_leaves_as_many_elves_as_the_creature_had_power()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 5, keywords: "Indestructible");
        Mine(game);
        Count(game, foe, "+1/+1", 1);
        As(game, "Mercy Killing", "{2}{W}");
        Assert.Equal((Zone.Graveyard, 0, 3), (In(game, foe), Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game, P1), x => Assert.Equal("1/1 White Green Creature Elf Warrior", Looks(game, x.Id)));
    }

    [Fact]
    public void Feint_taps_the_blockers_and_lets_nobody_in_that_fight_be_hurt()
    {
        var game = Start(new Do("Star"));
        var (star, other) = (Mine(game, 3, 3, "Star"), Mine(game));
        var foes = new[] { Foe(game), Foe(game) };
        var third = Foe(game);
        Declare(game, star, other);
        Blocks(game, (foes[0], star), (foes[1], star), (third, other));
        Play(game, "Feint", "{R}");
        Assert.Equal(("TTU", "Mine,Star:1"), (Turned(game, [.. foes, third]), Asked(game)));
        Strike(game);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, star, other, foes[0], foes[1], third));
        Assert.Equal((0, 0, "20:20"), (Damage(game, star), Damage(game, foes[0]) + Damage(game, foes[1]), Lives(game)));
    }

    [Theory]
    [InlineData("A+B", false, 5, "TTU")]
    [InlineData("A", false, 2, "TUU")]
    [InlineData("A+B", true, 2, "TTU")]
    public void Coordinated_Clobbering_has_one_or_two_creatures_hit_the_same_foe(string who, bool tired, int damage, string turned)
    {
        var game = Start();
        var (a, b, c, foe) = (Mine(game, name: "A"), Mine(game, 3, 3, "B"), Mine(game, name: "C"), Foe(game, 9, 9));
        Aim(game, who, "Foe");
        Play(game, "Coordinated Clobbering", "{G}", settle: false);
        if (tired) Tire(game, b);
        Settle(game);
        Assert.Equal((damage, 0, turned), (Damage(game, foe), Damage(game, a), Turned(game, a, b, c)));
    }

    [Fact]
    public void Blustersquall_taps_one_creature_or_overloaded_all_you_do_not_control()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, shy) = (Mine(game), Foe(game), Foe(game, name: "Shy", keywords: "Hexproof"));
        Play(game, "Blustersquall", "{U}");
        Assert.Equal(("UTU", "Foe:1"), (Turned(game, mine, foe, shy), Asked(game)));
        game.Emit(new Untapped(foe));
        Way(game, "Blustersquall", "{3}{U}", "with overload");
        Assert.Equal("UTT", Turned(game, mine, foe, shy));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Showstopping_Surprise_turns_a_creature_up_and_has_it_hit_all_others(bool hidden, int damage)
    {
        var game = Start(new Do("Star|Battering Craghorn"));
        var star = hidden ? As(game, "Battering Craghorn", "{3}", "face down") : Mine(game, name: "Star");
        Assert.Equal(("2/2", hidden), (PT(game, star), game.State.Object(star).FaceDown));
        var (mine, foe) = (Mine(game, 1, 9), Foe(game, 1, 9));
        Play(game, "Showstopping Surprise", "{3}{R}{R}");
        Assert.Equal((damage, damage, 0, false, "20:20"), (Damage(game, mine), Damage(game, foe), Damage(game, star), game.State.Object(star).FaceDown, Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Withdraw_returns_one_creature_and_another_unless_its_controller_pays(bool pays)
    {
        var game = Start(second: new Do(yes: pays));
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        var land = Put(game, "Island", P1);
        Aim(game, "A", "B");
        Play(game, "Withdraw", "{U}{U}");
        Assert.Equal((pays ? "Hand,Battlefield" : "Hand,Hand", pays), (Zones(game, a, b), Tapped(game, land)));
        Assert.Single(Of(game, P1).Asked.OfType<YesNo>());
    }

    [Theory]
    [InlineData(5, 2, true)]
    [InlineData(6, 2, false)]
    [InlineData(2, 0, false)]
    [InlineData(1, 0, true)]
    public void Rune_Snag_costs_two_more_for_every_one_in_a_graveyard(int lands, int snags, bool countered)
    {
        var game = Start(new Do("Trick"));
        if (snags > 0) Grave(game, "Rune Snag");
        if (snags > 1) Grave(game, "Rune Snag", P1);
        Grave(game, "Shock");
        Lands(game, "Island", lands, P1);
        As(game, Trick("{G}", "Instant"), "{G}", by: P1, settle: false);
        Tire(game, []);
        Play(game, "Rune Snag", "{1}{U}");
        Assert.Equal((countered ? 1 : 0, countered ? 0 : lands), (game.Log.OfType<Countered>().Count(), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Essence_Vortex_destroys_for_good_unless_life_is_paid_for_the_toughness(bool pays, int life)
    {
        var game = Start(second: new Do(yes: pays));
        var boa = Put(game, "River Boa", P1);
        Count(game, boa, "+1/+1", 3);
        Act(game, boa, "{G}", "regenerate", P1);
        Play(game, "Essence Vortex", "{1}{U}{B}");
        Assert.Equal((pays ? Zone.Battlefield : Zone.Graveyard, $"20:{life}"), (In(game, boa), Lives(game)));
    }

    [Theory]
    [InlineData("life", 17, 1, true)]
    [InlineData("sacrifice", 20, 1, false)]
    [InlineData("discard", 20, 0, true)]
    public void Torment_of_Venom_withers_a_creature_and_costs_life_a_permanent_or_a_card(string how, int life, int hand, bool stone)
    {
        var game = Start(new Do("Foe"), new Do("Stone|Junk", says: how, yes: how != "life"));
        var (foe, relic) = (Foe(game, 5, 5), Stone(game, P1));
        Put(game, "Plains", P1);
        Junk(game, P1);
        Play(game, "Torment of Venom", "{2}{B}{B}");
        Assert.Equal(("2/2", 3), (PT(game, foe), Counters(game, foe, "-1/-1")));
        Assert.Equal((life, hand, stone ? Zone.Battlefield : Zone.Graveyard, 1), (Life(game, P1), Hand(game, P1), In(game, relic), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("discard,sacrifice", 20, 1, 0)]
    [InlineData("sacrifice,life", 15, 3, 0)]
    [InlineData("none", 10, 1, 0)]
    public void Remorseless_Punishment_asks_twice_for_cards_a_creature_or_five_life(string how, int life, int hand, int creatures)
    {
        var game = Start(second: new Do(yes: false));
        Put(game, "Plains", P1);
        Times(how == "none" ? 1 : 3, () => Junk(game, P1));
        if (how != "none") Foe(game);
        foreach (var x in how.Split(','))
        {
            Of(game, P1).Yes.Enqueue(x is "discard" or "sacrifice");
            if (x is "discard" or "sacrifice") Words(game, P1, x);
        }
        Play(game, "Remorseless Punishment", "{3}{B}{B}");
        Assert.Equal(($"20:{life}", hand, creatures), (Lives(game), Hand(game, P1), On(game, "Foe", P1)));
    }

    [Theory]
    [InlineData("Dwarf", true, "6/4")]
    [InlineData("Dwarf", false, "4/4")]
    [InlineData("Bear", true, "4/4")]
    public void Vow_to_Erebor_untaps_a_creature_and_arms_a_Dwarf(string type, bool yes, string size)
    {
        var game = Start(new Do("Mine|Bonesplitter", yes: yes));
        var mine = Mine(game, type: type);
        Tire(game, mine);
        var (blade, _) = (Put(game, "Bonesplitter"), Put(game, "Leonin Scimitar", P1));
        Play(game, "Vow to Erebor", "{1}{W}");
        Assert.Equal((false, size, size == "6/4"), (Tapped(game, mine), PT(game, mine), game.State.Object(blade).AttachedTo == mine));
        Turn(game, P1);
        Assert.Equal(size == "6/4" ? "4/2" : "2/2", PT(game, mine));
    }

    [Fact]
    public void Tip_the_Scales_shrinks_everything_by_the_toughness_sacrificed()
    {
        var game = Start(new Do("Gift"));
        var (gift, mine, foe) = (Mine(game, 9, 2, "Gift"), Mine(game, 5, 5), Foe(game));
        Count(game, gift, "+1/+1", 1);
        Play(game, "Tip the Scales", "{2}{B}", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, 1, "5/5"), (In(game, gift), game.State.Stack.Count, PT(game, mine)));
        Settle(game);
        Assert.Equal(("2/2", Zone.Graveyard), (PT(game, mine), In(game, foe)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, mine));
        var bare = Start();
        var left = Foe(bare);
        Play(bare, "Tip the Scales", "{2}{B}");
        Assert.Equal("2/2", PT(bare, left));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void New_Perspectives_makes_cycling_free_with_seven_cards_in_hand(int hand, bool free)
    {
        var game = Start();
        Play(game, "New Perspectives", "{5}{U}");
        Assert.Equal(3, Hand(game));
        var it = Held(game, "Hieroglyphic Illumination");
        Times(hand - 4, () => Junk(game));
        Assert.Equal((free, true), (Offered(game, it, "", "cycling") || Offered(game, it, "", "draw"), Offered(game, it, "{U}")));
        if (!free) return;
        Act(game, it, "");
        Assert.Equal((Zone.Graveyard, 7), (In(game, it), Hand(game)));
    }

    [Fact]
    public void March_of_the_Machines_brings_artifacts_to_life()
    {
        var game = Start();
        var mine = Mine(game);
        var (ring, mox, blade, golem) = (Put(game, "Sol Ring"), Put(game, "Mox Ruby", P1), Wear(game, "Vulshok Morningstar", mine), Put(game, Golem("Golem", 5, 5, "{1}"), P0));
        Tire(game, ring);
        var relic = Stone(game, P1);
        Play(game, "March of the Machines", "{3}{U}");
        Assert.Equal(("1/1 Colorless Artifact Creature", "2/2 Colorless Artifact Creature", "5/5"), (Looks(game, ring), Looks(game, relic), PT(game, golem)));
        Assert.Equal((Zone.Graveyard, "2/2", "2/2 Colorless Artifact Creature Equipment", null), (In(game, mox), PT(game, mine), Looks(game, blade), game.State.Object(blade).AttachedTo));
        if (Offered(game, blade, "{2}", "equip")) Act(game, blade, "{2}", "equip");
        Assert.Null(game.State.Object(blade).AttachedTo);
        Turn(game, P1);
        Assert.Equal("Stone", Declare(game, relic));
    }

    [Fact]
    public void Life_and_Limb_merges_Forests_and_Saprolings()
    {
        var game = Start();
        var (forest, island, sap) = (Put(game, "Forest", P1), Put(game, "Island"), Mine(game, 3, 3, "Sap", "Saproling", "{W}"));
        Tire(game, island);
        Play(game, "Life and Limb", "{3}{G}");
        Assert.Equal(("1/1 Green Creature Land Forest Saproling", "1/1 Green Creature Land Forest Saproling", "Colorless Land Island"), (Looks(game, forest), Looks(game, sap), Looks(game, island)));
        Assert.Contains("Basic", Now(game, forest).Supertypes);
        Assert.Equal(("G", "G"), (TapsFor(game, sap), TapsFor(game, forest)));
        var late = PlayLand(game, "Forest");
        Assert.Equal(("1/1 Green Creature Land Forest Saproling", ""), (Looks(game, late), TapsFor(game, late)));
        Count(game, late, "+1/+1", 1);
        Assert.Equal("2/2", PT(game, late));
    }

    [Fact]
    public void Leyline_of_Singularity_makes_every_nonland_permanent_a_legend()
    {
        var game = Start();
        var (a, b, foe, lands) = (Mine(game), Mine(game), Foe(game, name: "Mine"), new[] { Put(game, "Forest"), Put(game, "Forest") });
        Tire(game, lands);
        var (one, two) = (Token(game), Token(game));
        Play(game, "Leyline of Singularity", "{2}{U}{U}");
        Assert.Equal((1, 1, 1, 2), (On(game, "Mine"), On(game, "Mine", P1), On(game, "Tok"), On(game, "Forest")));
        Assert.DoesNotContain("Legendary", Now(game, lands[0]).Supertypes);
        Assert.Contains("Legendary", Now(game, foe).Supertypes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leyline_of_Singularity_may_start_on_the_battlefield(bool yes)
    {
        IDecisionMaker[] agents = [new Do(yes: yes), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named("Leyline of Singularity"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 1, shuffle: false);
        Assert.Equal((yes ? 1 : 0, yes ? 0 : 1), (On(game, "Leyline of Singularity"), Hand(game)));
    }

    [Fact]
    public void Ashes_of_the_Fallen_gives_your_dead_creatures_the_chosen_type()
    {
        var game = Start(new Do("Bones"));
        Words(game, P0, "Zombie");
        Grave(game, Creature("Bones"));
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
        Mine(game);
        Play(game, "Ashes of the Fallen", "{2}");
        Play(game, "Lord of the Undead", "{1}{B}{B}");
        Pay(game, Put(game, "Lord of the Undead"), "{1}{B}{T}");
        Assert.Equal(("Bones", "Bones:1"), (HandOf(game), Asked(game)));
    }

    [Fact]
    public void Frenzied_Saddlebrute_lets_fresh_creatures_attack_the_opponents_of_its_controller()
    {
        var game = Start();
        var (saddle, fresh, pinger) = (Held(game, "Frenzied Saddlebrute"), Held(game, Creature("Fresh")), Held(game, "Prodigal Sorcerer"));
        As(game, fresh, "{1}{G}");
        As(game, pinger, "{2}{U}");
        Assert.Equal("", Declare(game, fresh));
        Begin(game, Step.Main1);
        As(game, saddle, "{4}{R}");
        Assert.Equal(("5/4 Haste", "2/2", false), (Is(game, saddle), Is(game, fresh), Offered(game, pinger)));
        Assert.Equal("Frenzied Saddlebrute,Fresh", Declare(game, saddle, fresh));
        Strike(game);
        Assert.Equal("20:13", Lives(game));
        Turn(game, P1);
        var foe = As(game, Creature("Foe"), "{1}{G}", by: P1);
        Assert.Equal("", Declare(game, foe));
    }

    [Fact]
    public void Entourage_of_Trest_blocks_one_more_while_you_are_the_monarch()
    {
        var game = Start();
        var it = Play(game, "Entourage of Trest", "{4}{G}");
        Assert.Equal((P0, "4/4"), (game.State.Monarch, PT(game, it)));
        var foes = new[] { Foe(game, 1, 1), Foe(game, 1, 1), Foe(game, 1, 1) };
        Turn(game, P1);
        Declare(game, foes);
        Combat(game, Step.DeclareBlockers, [], [.. foes.Select(x => (it, x))]);
        Assert.Equal(2, foes.Count(x => game.State.Object(it).Blocks(x)));
        Strike(game);
        Assert.Equal(P1, game.State.Monarch);
        Turn(game, P0);
        Turn(game, P1);
        var more = new[] { Foe(game, 1, 1), Foe(game, 1, 1) };
        Declare(game, more);
        Combat(game, Step.DeclareBlockers, [], [.. more.Select(x => (it, x))]);
        Assert.Equal(1, more.Count(x => game.State.Object(it).Blocks(x)));
    }

    [Fact]
    public void Gaeas_Revenge_comes_through_and_only_green_may_aim_at_it()
    {
        var game = Start();
        var it = Play(game, "Gaea's Revenge", "{5}{G}{G}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((Zone.Battlefield, "8/5 Haste"), (In(game, it), Is(game, it)));
        var pinger = Put(game, "Prodigal Sorcerer");
        Aim(game, "P1");
        As(game, "Shock", "{R}");
        Assert.Equal("P0,P1,Prodigal Sorcerer:1", Asked(game));
        Aim(game, "Gaea's Revenge");
        As(game, "Colossal Might", "{R}{G}");
        Assert.Equal("12/7", PT(game, it));
        Aim(game, "P1");
        Act(game, pinger, "");
        Assert.Equal("P0,P1,Prodigal Sorcerer:1", Asked(game));
    }

    [Fact]
    public void Cornered_Market_forbids_what_is_already_there()
    {
        var game = Start();
        Foe(game, name: "Ox");
        Token(game, P1, "Imp");
        Put(game, "Karakas", P1);
        Put(game, "Forest", P1);
        var (ox, imp, elk) = (Held(game, Creature("Ox")), Held(game, Creature("Imp")), Held(game, Creature("Elk")));
        var (land, forest, other) = (Held(game, "Karakas"), Held(game, "Forest"), Held(game, "Maze of Ith"));
        Assert.Equal((true, true), (For(game, ox, "{1}{G}"), CanPlayLand(game, land)));
        Play(game, "Cornered Market", "{2}{W}");
        Assert.Equal((false, true, true), (For(game, ox, "{1}{G}"), For(game, imp, "{1}{G}"), For(game, elk, "{1}{G}")));
        Assert.Equal((false, true, true), (CanPlayLand(game, land), CanPlayLand(game, forest), CanPlayLand(game, other)));
        Turn(game, P1);
        Assert.False(For(game, Held(game, Creature("Ox"), P1), "{1}{G}", by: P1));
        Assert.False(For(game, Held(game, "Cornered Market", P1), "{2}{W}", by: P1));
    }

    [Fact]
    public void Exclusion_Ritual_forbids_the_name_it_exiled()
    {
        var game = Start();
        var foe = Foe(game, name: "Ox");
        Put(game, "Forest", P1);
        var (ox, elk) = (Held(game, Creature("Ox")), Held(game, Creature("Elk")));
        var it = Play(game, "Exclusion Ritual", "{4}{W}{W}");
        Assert.Equal((Zone.Exile, "Exclusion Ritual,Ox:1"), (In(game, foe), Asked(game)));
        Assert.Equal((false, true), (For(game, ox, "{1}{G}"), For(game, elk, "{1}{G}")));
        Turn(game, P1);
        var theirs = Held(game, Creature("Ox"), P1);
        Assert.False(For(game, theirs, "{1}{G}", by: P1));
        game.MoveToZone(foe, Zone.Hand);
        Assert.True(For(game, theirs, "{1}{G}", by: P1));
        Dies(game, it);
        Assert.Equal(Zone.Hand, In(game, foe));
    }

    [Theory]
    [InlineData("Forest Plains", true, true)]
    [InlineData("Savannah", true, true)]
    [InlineData("Forest", true, false)]
    [InlineData("Forest Plains", false, false)]
    public void Qasali_Ambusher_jumps_an_attacker_for_free(string lands, bool attacked, bool free)
    {
        var game = Start();
        foreach (var x in lands.Split(' ')) Tire(game, Put(game, x));
        var (foe, walker, it) = (Foe(game), Walker(game), Held(game, "Qasali Ambusher"));
        Turn(game, P1);
        Assert.False(For(game, it, ""));
        if (!attacked) Of(game, P1).At = walker;
        Declare(game, foe);
        Assert.Equal((free, free), (For(game, it, ""), For(game, it, "{1}{G}{W}")));
        if (free)
        {
            As(game, it, "");
            Assert.Equal("2/3 Reach", Is(game, it));
            Assert.Equal("Qasali Ambusher", Blocks(game, (it, foe)));
        }
        Strike(game);
        Of(game, P1).At = null;
        Turn(game, P0);
        var second = Held(game, "Qasali Ambusher");
        Assert.False(For(game, second, ""));
        As(game, second, "{1}{G}{W}");
    }

    [Theory]
    [InlineData("Relic", true)]
    [InlineData("Theirs", false)]
    public void Flash_Photography_is_quick_for_a_permanent_of_your_own(string target, bool quick)
    {
        var game = Start(new Do(target));
        var relic = Stone(game, name: "Relic");
        Count(game, relic, "charge", 1);
        var it = Held(game, "Flash Photography");
        Turn(game, P1);
        if (!quick)
        {
            game.MoveToZone(relic, Zone.Graveyard);
            Stone(game, P1, "Theirs");
            Assert.False(For(game, it, "{2}{U}{U}"));
            Turn(game, P0);
        }
        As(game, it, "{2}{U}{U}");
        if (quick) Assert.Equal("Relic:1", Asked(game));
        Assert.Equal((target, 0), (Tokens(game).Single().Card.Name, Counters(game, Tokens(game)[0].Id, "charge")));
        As(game, it, "{4}{U}{U}", "with flashback");
        Assert.Equal((2, Zone.Exile), (Tokens(game).Count, In(game, it)));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(2, 1, false)]
    [InlineData(4, 1, false)]
    public void Ironclaw_Curse_keeps_a_creature_from_blocking_its_betters(int power, int toughness, bool blocks)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 2, 3), Mine(game, power, toughness));
        Play(game, "Ironclaw Curse", "{R}");
        Assert.Equal("2/2", PT(game, foe));
        Declare(game, mine);
        Assert.Equal(blocks ? "Foe" : "", Blocks(game, (foe, mine)));
    }

    [Theory]
    [InlineData("Kraken", "Bear", false)]
    [InlineData("Leviathan", "Octopus", true)]
    [InlineData("Octopus", "Kraken", true)]
    [InlineData("Serpent", "Serpent", true)]
    [InlineData("Bear", "Bear", true)]
    public void Serpent_of_Yawning_Depths_leaves_the_deep_to_the_deep(string attacker, string blocker, bool blocks)
    {
        var game = Start();
        var it = Play(game, "Serpent of Yawning Depths", "{4}{U}{U}");
        Assert.Equal("6/6", PT(game, it));
        var (mine, foe, other) = (Mine(game, type: attacker), Foe(game, type: blocker), Foe(game, name: "Other"));
        Declare(game, mine, it);
        Assert.Equal(blocks ? "Foe" : "", Blocks(game, (foe, mine), (other, it)));
        Strike(game);
        Turn(game, P1);
        var theirs = Foe(game, type: "Kraken", name: "Deep");
        Declare(game, theirs);
        var guard = Mine(game, name: "Guard");
        Assert.Equal("Guard", Blocks(game, (guard, theirs)));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Okk_fights_only_beside_a_stronger_creature(int power, bool fights)
    {
        var game = Start();
        var big = Mine(game, power, 4, "Big");
        var it = Play(game, "Okk", "{1}{R}");
        Assert.Equal("", Declare(game, it));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(fights ? "Big,Okk" : "Big", Declare(game, big, it));
        Strike(game);
        Turn(game, P1);
        foreach (var x in new[] { big, it }) game.Emit(new Untapped(x));
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        Declare(game, a, b);
        Assert.Equal(fights ? "Big,Okk" : "Big", Blocks(game, (big, a), (it, b)));
        Strike(game);
        Turn(game, P0);
        Turn(game, P1);
        foreach (var x in new[] { big, it }) game.Emit(new Untapped(x));
        var c = Foe(game, name: "C");
        Declare(game, c);
        Assert.Equal("", Blocks(game, (it, c)));
    }

    [Theory]
    [InlineData("mine", "")]
    [InlineData("theirs", "Foe")]
    [InlineData("creature", "Foe")]
    public void Furtive_Courier_slips_by_once_you_have_sacrificed_an_artifact(string what, string blocks)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Furtive Courier", "{2}{U}");
        var (stone, theirs, bear) = (Stone(game), Stone(game, P1), Mine(game));
        game.Sacrifice(what == "theirs" ? P1 : P0, what == "mine" ? stone : what == "theirs" ? theirs : bear);
        Junk(game);
        Declare(game, it);
        Assert.Equal((1, 2, "3/2"), (Hand(game), game.P0().Graveyard.Count + (what == "theirs" ? 1 : 0), PT(game, it)));
        Assert.Equal(blocks, Blocks(game, (foe, it)));
    }

    [Fact]
    public void Heartstone_cheapens_creatures_abilities_but_not_below_one()
    {
        var game = Start();
        var (rod, mage, theirs) = (Put(game, "Rod of Ruin"), Put(game, "Jade Mage"), Put(game, "Jade Mage", P1));
        var (ants, dragon) = (Put(game, "Carrion Ants"), Put(game, "Shivan Dragon"));
        Assert.False(Offered(game, mage, "{1}{G}"));
        Play(game, "Heartstone", "{3}");
        Pay(game, mage, "{1}{G}");
        Pay(game, theirs, "{1}{G}", by: P1);
        Assert.Equal((1, 1), (Tokens(game).Count, Tokens(game, P1).Count));
        Pay(game, ants, "{1}");
        Pay(game, dragon, "{R}");
        Assert.Equal(("1/2", "6/5"), (PT(game, ants), PT(game, dragon)));
        Pay(game, rod, "{3}");
    }

    [Fact]
    public void Ghostfire_Blade_goes_cheaply_on_a_colorless_creature()
    {
        var game = Start(new Do("Golem"));
        var mine = Mine(game);
        var it = Play(game, "Ghostfire Blade", "{1}");
        Assert.Equal((false, true), (Offered(game, it, "{2}", "equip"), Offered(game, it, "{3}", "equip")));
        var golem = Put(game, Golem(), P0);
        Act(game, it, "{1}", "equip");
        Assert.Equal(("4/4", "2/2"), (PT(game, golem), PT(game, mine)));
        Wants(game, "Mine");
        Act(game, it, "{3}", "equip");
        Assert.Equal(("2/2", "4/4"), (PT(game, golem), PT(game, mine)));
    }

    [Fact]
    public void Belt_of_Giant_Strength_costs_less_for_the_strong()
    {
        var game = Start();
        var mine = Mine(game, 3, 3);
        var it = Play(game, "Belt of Giant Strength", "{1}{G}");
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{6}", "equip");
        Assert.Equal("11/11", PT(game, mine));
        Foe(game, 20, 20);
        var small = Mine(game, 0, 1, "Small");
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Pay(game, it, "{10}", "equip");
        Assert.Equal("10/10", PT(game, small));
    }

    [Theory]
    [InlineData("{2}", "{4}")]
    [InlineData("{1}{G}", "{3}")]
    [InlineData("{W}{U}{B}", "{1}")]
    public void Dragonfire_Blade_costs_less_for_each_color_and_wards_off_one_color(string colors, string cost)
    {
        var game = Start(second: new Do("Mine"));
        var mine = Mine(game, 2, 9, cost: colors);
        var it = Play(game, "Dragonfire Blade", "{1}");
        Pay(game, it, cost, "equip");
        Assert.Equal("4/11", PT(game, mine));
        Turn(game, P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("P0,P1", Asked(game, P1).Split(':')[0]);
        As(game, "Terminate", "{B}{R}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", "", "{2}")]
    [InlineData("Hieroglyphic Illumination", "{U}", "{2}{U}")]
    [InlineData("Shivan Dragon", "{R}", "{2}{R}")]
    public void Skyseers_Chariot_makes_the_abilities_of_one_name_dearer_for_everyone(string name, string was, string now)
    {
        var game = Start();
        Of(game).Named = name;
        var zone = name.StartsWith("Hiero") ? Zone.Hand : Zone.Battlefield;
        var (mine, theirs, other) = (Put(game, name, P0, zone), Put(game, name, P1, zone), Put(game, "Frozen Shade"));
        Assert.True(Offered(game, mine, was));
        var it = Play(game, "Skyseer's Chariot", "{1}{W}");
        foreach (var (id, who) in new[] { (mine, P0), (theirs, P1) })
            Assert.Equal((false, false, true), (Offered(game, id, was, by: who), Offered(game, id, "{1}" + was, by: who), Offered(game, id, now, by: who)));
        Assert.True(Offered(game, other, "{B}"));
        Mine(game);
        Act(game, it, "", "crew");
        Assert.Equal("3/3 Crew,Flying", Is(game, it));
    }

    [Theory]
    [InlineData("{2}{R}{G}", "{R}{G}", "{1}{R}")]
    [InlineData("{2}{R}", "{1}{R}", "{R}")]
    [InlineData("{2}{U}", "{2}{U}", "{1}{U}")]
    [InlineData("{1}{R}{G}", "{R}{G}", "{R}")]
    public void Seal_of_the_Guildpact_cheapens_by_each_chosen_color(string cost, string now, string less)
    {
        var game = Start();
        Words(game, P0, "red");
        Words(game, P0, "green");
        Play(game, "Seal of the Guildpact", "{5}");
        var spell = Held(game, Trick(cost));
        Assert.Equal((false, true), (For(game, spell, less), For(game, spell, now)));
        Turn(game, P1);
        Assert.Equal(now == cost, For(game, Held(game, Trick(cost), P1), now, by: P1));
    }

    [Fact]
    public void Search_Party_Captain_is_cheaper_for_each_creature_that_attacked()
    {
        var game = Start();
        var (a, b) = (Mine(game), Mine(game));
        Mine(game);
        Declare(game, a, b);
        Strike(game);
        Dies(game, a);
        Begin(game, Step.Main2);
        Play(game, "Search Party Captain", "{1}{W}");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Turn(game, P0);
        Play(game, "Search Party Captain", "{3}{W}");
    }

    [Fact]
    public void Hinata_cheapens_your_spells_and_taxes_theirs_for_each_target()
    {
        var game = Start();
        var it = Play(game, "Hinata, Dawn-Crowned", "{1}{U}{R}{W}");
        Assert.Equal("4/4 Flying,Trample", Is(game, it));
        Foe(game);
        Assert.Equal((true, false), (For(game, Held(game, "Lightning Strike"), "{R}"), For(game, Held(game, Trick("{1}{R}")), "{R}")));
        var two = Held(game, "Seeds of Strength");
        Assert.Equal((false, true), (For(game, two, "{G}"), For(game, two, "{G}{W}")));
        var volley = Held(game, "Electrolyze");
        Aim(game, "P1");
        As(game, volley, "{U}{R}");
        Turn(game, P1);
        var (strike, plain) = (Held(game, "Lightning Strike", P1), Held(game, Trick("{1}{R}"), P1));
        Assert.Equal((false, true, true), (For(game, strike, "{1}{R}", by: P1), For(game, strike, "{2}{R}", by: P1), For(game, plain, "{1}{R}", by: P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Butcher_Orgg_divides_its_damage_as_it_likes(bool blocked)
    {
        var game = Start();
        Of(game).Numbers.Enqueue(1);
        Of(game).Numbers.Enqueue(3);
        var it = Play(game, "Butcher Orgg", "{4}{R}{R}{R}");
        var (a, b) = (Foe(game, 2, 2, "A"), Foe(game, 3, 3, "B"));
        Declare(game, it);
        if (blocked) Blocks(game, (a, it));
        else Blocks(game);
        Strike(game);
        Assert.Equal(("20:18", 1, Zone.Graveyard), (Lives(game), Damage(game, a), In(game, b)));
        Assert.Equal(blocked ? 2 : 0, Damage(game, it));
    }

    [Theory]
    [InlineData(1, "3/3")]
    [InlineData(2, "4/4")]
    public void Dearly_Departed_gives_Humans_a_counter_from_the_graveyard(int dead, string size)
    {
        var game = Start();
        var it = Play(game, "Dearly Departed", "{4}{W}{W}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Assert.Equal("2/2", PT(game, As(game, Creature("Early", type: "Human"), "{1}{G}")));
        Dies(game, it);
        if (dead > 1) Grave(game, "Dearly Departed");
        Grave(game, "Dearly Departed", P1);
        var (human, bear) = (As(game, Creature("Man", type: "Human"), "{1}{G}"), As(game, Creature("Bear"), "{1}{G}"));
        Assert.Equal((size, "2/2"), (PT(game, human), PT(game, bear)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archelos_sets_how_others_enter_by_how_it_stands(bool tapped)
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Archelos, Lagoon Mystic", "{1}{B}{G}{U}");
        Assert.False(Tapped(game, it));
        if (tapped) Tire(game, it);
        var bear = As(game, Creature("Bear"), "{1}{G}");
        var land = PlayLand(game, "Forest");
        Tire(game, land);
        var before = game.State.Battlefield.Select(x => x.Id).ToHashSet();
        As(game, "Rampant Growth", "{1}{G}");
        var grown = game.State.Battlefield.Single(x => !before.Contains(x.Id)).Id;
        Turn(game, P1);
        var theirs = As(game, Creature("Foe"), "{1}{G}", by: P1);
        Assert.Equal(tapped ? "TTT" : "UUU", Turned(game, bear, grown, theirs));
    }

    [Fact]
    public void Experiment_Kraj_learns_the_abilities_of_creatures_with_counters()
    {
        var game = Start(new Do("Prodigal Sorcerer"));
        var (pinger, shade, lyrist) = (Put(game, "Prodigal Sorcerer"), Put(game, "Frozen Shade", P1), Put(game, "Royal Assassin"));
        var it = Play(game, "Experiment Kraj", "{2}{G}{G}{U}{U}");
        Assert.Single(Abilities(game, it));
        Count(game, shade, "+1/+1", 1);
        Act(game, it, "{B}", "+1/+1 until");
        Assert.Equal(("5/7", "1/2"), (PT(game, it), PT(game, shade)));
        Pay(game, it, "{T}", "put a +1/+1 counter");
        Assert.Equal(1, Counters(game, pinger));
        game.Emit(new Untapped(it));
        Wants(game, "P1");
        Act(game, it, "", "1 damage");
        Assert.Equal(("20:19", true, false), (Lives(game), Tapped(game, it), Tapped(game, pinger)));
        Count(game, pinger, "+1/+1", -1);
        Assert.False(Offered(game, it, "", "1 damage") || Offered(game, it, "", "destroy"));
        Assert.Equal(Zone.Battlefield, In(game, lyrist));
    }

    [Fact]
    public void Razor_Boomerang_is_thrown_by_its_bearer_and_comes_back()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var foe = Put(game, "White Knight", P1);
        var it = Play(game, "Razor Boomerang", "{3}");
        Pay(game, it, "{2}", "equip");
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("damage"));
        Wants(game, "P1");
        Pay(game, mine, "{T}", "damage", settle: false);
        Assert.Null(game.State.Object(it).AttachedTo);
        Settle(game);
        Assert.Equal(("20:19", Zone.Hand, it), (Lives(game), In(game, it), game.Log.OfType<DamageDealt>().Single().Source.Value));
        game.Emit(new Untapped(mine));
        Assert.Empty(Abilities(game, mine));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(1, 18)]
    [InlineData(2, 17)]
    public void Food_Fight_lets_artifacts_be_thrown(int fights, int life)
    {
        var game = Start(new Do("P1"));
        var (stone, theirs) = (Stone(game), Stone(game, P1));
        Put(game, "Food Fight", P1);
        if (fights > 1) Put(game, "Food Fight");
        Play(game, "Food Fight", "{1}{R}");
        Assert.True(Offered(game, theirs, "{2}", by: P1));
        var golem = Put(game, Golem(), P0);
        Assert.True(Offered(game, golem, "{2}"));
        Act(game, stone, "{2}", "sacrifice");
        Assert.Equal(($"20:{life}", Zone.Graveyard), (Lives(game), In(game, stone)));
        Assert.False(Offered(game, golem, "{1}"));
    }

    [Fact]
    public void Compulsory_Rest_pacifies_but_may_be_slept_off()
    {
        var game = Start();
        var foe = Foe(game);
        Play(game, "Compulsory Rest", "{1}{W}");
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        Strike(game);
        Assert.Empty(Abilities(game, foe));
        Assert.False(Offered(game, foe, "{1}", by: P1));
        Act(game, foe, "{2}", "", P1);
        Assert.Equal(("20:20", Zone.Graveyard), (Lives(game), In(game, foe)));
    }

    [Fact]
    public void Bludgeon_Brawl_turns_artifacts_into_weapons()
    {
        var game = Start();
        var mine = Mine(game);
        var (stone, big, golem, blade, theirs) = (Stone(game), Put(game, Thing("Big", "{3}{R}", "Artifact"), P0), Put(game, Golem(), P0), Put(game, "Bonesplitter"), Stone(game, P1));
        var it = Play(game, "Bludgeon Brawl", "{2}{R}");
        Aim(game, "Mine");
        Pay(game, big, "{4}", "attach");
        Assert.Equal(("6/2", "Colorless Artifact"), (PT(game, mine), Looks(game, golem)[4..].Replace(" Creature Golem", "")));
        Aim(game, "Mine");
        Pay(game, stone, "{2}", "attach");
        Assert.Equal("8/2", PT(game, mine));
        Assert.False(Offered(game, golem, "{9}"));
        Assert.True(Offered(game, blade, "{1}", "equip"));
        Assert.Contains("Equipment", Now(game, theirs).Subtypes);
        OnlyAsASorcery(game, stone, "{2}", "attach");
        Dies(game, it);
        Assert.Equal(("2/2", null, null), (PT(game, mine), game.State.Object(stone).AttachedTo, game.State.Object(big).AttachedTo));
    }

    [Theory]
    [InlineData("Wizard", "20:18")]
    [InlineData("Bear", "20:19")]
    public void Sorcerers_Wand_is_stronger_in_a_Wizards_hand(string type, string lives)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: type);
        Foe(game);
        var walker = Walker(game, 5, P1);
        var it = Play(game, "Sorcerer's Wand", "{1}");
        Pay(game, it, "{3}", "equip");
        Wants(game, "P1");
        Pay(game, mine, "{T}", "damage");
        Assert.Equal((lives, "P0,P1,Walker:1", mine), (Lives(game), Asked(game), game.Log.OfType<DamageDealt>().Single().Source.Value));
        Wants(game, "Walker");
        game.Emit(new Untapped(mine));
        Act(game, mine, "", "damage");
        Assert.Equal(type == "Wizard" ? 3 : 4, Loyalty(game, walker));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quicksilver_Dagger_pings_and_draws_for_the_creatures_controller(bool own)
    {
        var game = Start(new Do(own ? "Mine" : "Foe"), new Do("P0"));
        var wielder = own ? Mine(game) : Foe(game);
        Play(game, "Quicksilver Dagger", "{1}{U}{R}");
        if (own)
        {
            Wants(game, "P1");
            Pay(game, wielder, "{T}", "damage");
        }
        else
        {
            Assert.Empty(Abilities(game, wielder));
            Act(game, wielder, "", "damage", P1);
        }
        Assert.Equal((own ? "20:19" : "19:20", own ? 1 : 0, own ? 0 : 1), (Lives(game), Hand(game), Hand(game, P1)));
        Assert.Equal(wielder, game.Log.OfType<DamageDealt>().Single().Source.Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pulmonic_Sliver_lets_dying_Slivers_go_on_top_of_their_library(bool yes)
    {
        var game = Start(new Do(yes: yes), new Do(yes: !yes));
        var it = Play(game, "Pulmonic Sliver", "{3}{W}{W}");
        var (mine, theirs, bear) = (Mine(game, type: "Sliver"), Foe(game, type: "Sliver"), Mine(game));
        Assert.Equal("Flying,Flying,", string.Join(",", All(game, mine, "Flying"), All(game, theirs, "Flying"), All(game, bear, "Flying")));
        Dies(game, bear);
        Dies(game, mine);
        Dies(game, theirs);
        Assert.Equal((Zone.Graveyard, yes ? Zone.Library : Zone.Graveyard, yes ? Zone.Graveyard : Zone.Library), (In(game, bear), In(game, mine), In(game, theirs)));
        if (yes) Assert.Equal(mine, game.P0().Library[0]);
        else Assert.Equal(theirs, game.P1().Library[0]);
        Dies(game, it);
        Assert.Equal(yes ? Zone.Library : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Jubilant_Skybonder_taxes_their_spells_at_your_flyers()
    {
        var game = Start(second: new Do("Bird"));
        var it = As(game, "Jubilant Skybonder", "{1}{W}{U}");
        Assert.Equal("2/2 Flying", Is(game, it));
        var bear = Mine(game);
        Aim(game, "Jubilant Skybonder");
        Assert.True(For(game, Held(game, "Shock"), "{R}"));
        Turn(game, P1);
        var shock = Held(game, "Shock", P1);
        AimOf(game, P1, "Mine");
        As(game, shock, "{R}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, bear));
        var (terror, second) = (Held(game, "Terror", P1), Held(game, "Terror", P1));
        Assert.Equal((false, true), (For(game, terror, "{2}{B}", by: P1), For(game, terror, "{3}{B}", by: P1)));
        Dies(game, it);
        var bird = Mine(game, name: "Bird", keywords: "Flying");
        Assert.True(For(game, second, "{1}{B}", by: P1));
        var again = Put(game, "Jubilant Skybonder");
        Assert.Equal((false, true), (For(game, second, "{2}{B}", by: P1), For(game, second, "{3}{B}", by: P1)));
        As(game, second, "{3}{B}", by: P1);
        Assert.Equal("Graveyard,Battlefield", Zones(game, bird, again));
    }

    [Fact]
    public void Tale_of_Katara_and_Toph_grows_a_creature_the_first_time_it_is_tapped_each_turn_of_yours()
    {
        var game = Start();
        Play(game, "Tale of Katara and Toph", "{2}{G}");
        var (mine, pinger, foe) = (Mine(game), Put(game, "Prodigal Sorcerer"), Foe(game));
        Declare(game, mine);
        Assert.Equal("1,0,0", Counted(game, "+1/+1", mine, pinger, foe));
        Strike(game);
        game.Emit(new Untapped(mine));
        game.Tap(mine);
        game.Tap(foe);
        Settle(game);
        Act(game, pinger, "");
        Assert.Equal("1,1,0", Counted(game, "+1/+1", mine, pinger, foe));
        Turn(game, P1);
        game.Emit(new Untapped(mine));
        game.Tap(mine);
        Settle(game);
        Assert.Equal(1, Counters(game, mine));
        Turn(game, P0, Step.Untap, Step.Main1);
        Declare(game, mine);
        Assert.Equal(2, Counters(game, mine));
    }

    [Theory]
    [InlineData(3, "0/4")]
    [InlineData(4, "4/4")]
    [InlineData(5, "5/4")]
    public void Sardian_Cliffstomper_has_the_strength_of_four_or_more_Mountains(int mountains, string size)
    {
        var game = Start();
        var it = Play(game, "Sardian Cliffstomper", "{1}{R}");
        Lands(game, "Mountain", mountains);
        Lands(game, "Mountain", 3, P1);
        Put(game, "Forest");
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("0/4", PT(game, it));
    }

    [Fact]
    public void Corrupted_Crossroads_makes_colored_mana_for_devoid_spells_alone()
    {
        var game = Start();
        var it = PlayLand(game, "Corrupted Crossroads");
        Assert.Equal("C", TapsFor(game, it)[..1]);
        var (devoid, blue, relic) = (Held(game, "Benthic Infiltrator"), Held(game, Trick("{U}")), Held(game, Thing("Relic", "{1}", "Artifact")));
        game.Emit(new Untapped(it));
        Assert.Equal((true, false, true), (For(game, devoid, "{2}"), For(game, blue, ""), For(game, relic, "")));
        As(game, devoid, "{2}");
        Assert.Equal((19, true, Zone.Battlefield), (Life(game), Tapped(game, it), In(game, devoid)));
        game.Emit(new Untapped(it));
        As(game, relic, "");
        Assert.Equal((19, Zone.Battlefield), (Life(game), In(game, relic)));
    }

    [Fact]
    public void The_Lunar_Whale_lets_you_play_from_the_top_once_it_has_attacked()
    {
        var game = Start();
        Mine(game, 1, 1);
        var it = Play(game, "The Lunar Whale", "{3}{U}");
        Top(game, "Karakas");
        var top = Top(game, Trick("{1}", "Instant"));
        Assert.False(For(game, top, "{1}"));
        game.CheckStateAndTriggers();
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(top) && x.To == P0);
        Act(game, it, "", "crew");
        Assert.Equal("3/5 Crew,Flying", Is(game, it));
        Declare(game, it);
        As(game, top, "{1}");
        Assert.Equal(Zone.Graveyard, In(game, top));
        Strike(game);
        Begin(game, Step.Main2);
        LandFrom(game, game.P0().Library[0]);
        Assert.Equal(1, On(game, "Karakas"));
        top = Top(game, Trick("{1}", "Instant"));
        Assert.True(For(game, top, "{1}"));
        Turn(game, P1);
        Assert.False(For(game, top, "{1}"));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Scourge_of_Nel_Toth_rises_for_two_creatures_and_two_black(int creatures, bool rises)
    {
        var game = Start(new Do("Fodder"));
        var it = Play(game, "Scourge of Nel Toth", "{5}{B}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Dies(game, it);
        Times(creatures, () => Mine(game, name: "Fodder"));
        Foe(game);
        Assert.Equal((false, rises), (For(game, it, "{B}"), For(game, it, "{B}{B}")));
        if (!rises) return;
        As(game, it, "{B}{B}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), On(game, "Fodder")));
        Dies(game, it);
        Times(2, () => Mine(game, name: "Fodder"));
        Turn(game, P1);
        Assert.False(For(game, it, "{B}{B}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Public_Enemy_sends_every_creature_at_its_bearers_controller(bool theirs)
    {
        var game = Start(new Do("Enemy"));
        var enemy = theirs ? Foe(game, name: "Enemy") : Mine(game, name: "Enemy");
        var (mine, foe) = (Mine(game), Foe(game));
        var walker = Walker(game, 5, theirs ? P1 : P0);
        Play(game, "Public Enemy", "{2}{U}");
        Assert.Equal(theirs ? "Mine" : "", Declare(game));
        if (theirs) Assert.Equal(TargetRef.Of(P1), game.State.Object(mine).AttackTarget);
        Strike(game);
        Turn(game, P1);
        Assert.Equal(theirs ? "" : "Foe", Declare(game));
        if (!theirs) Assert.Equal(TargetRef.Of(P0), game.State.Object(foe).AttackTarget);
        Strike(game);
        Assert.Equal(5, Loyalty(game, walker));
        Dies(game, enemy);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{G}", P.Mine, true)]
    [InlineData("{U}{R}", P.Mine, true)]
    [InlineData("{R}", P.Mine, false)]
    [InlineData("{G}", P.Theirs, false)]
    public void Hungering_Yeti_ambushes_beside_green_or_blue(string cost, P whose, bool quick)
    {
        var game = Start();
        Charm(game, whose == P.Mine ? P0 : P1, cost: cost);
        var it = Held(game, "Hungering Yeti");
        Turn(game, P1);
        Assert.Equal(quick, For(game, it, "{4}{R}"));
        Turn(game, P0);
        As(game, it, "{4}{R}");
        Assert.Equal("4/4", PT(game, it));
    }

    public enum P { Mine, Theirs }

    [Fact]
    public void Arboria_shelters_a_player_who_did_nothing_in_their_last_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Arboria", "{2}{G}{G}");
        Assert.Equal("", Declare(game, mine));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
        Strike(game);
        Token(game, P1);
        Turn(game, P0);
        Assert.Equal("", Declare(game, mine));
        Turn(game, P1);
        game.Emit(new Untapped(foe));
        Assert.Equal("", Declare(game, foe));
        Of(game, P1).At = Walker(game);
        Assert.Equal("Foe", Declare(game, foe));
        Turn(game, P0);
        Turn(game, P1);
        var land = Held(game, "Forest", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == land), P1);
        Turn(game, P0);
        Assert.Equal("Mine", Declare(game, mine));
    }

    [Fact]
    public void Archon_of_the_Wild_Rose_lifts_creatures_with_your_auras()
    {
        var game = Start();
        var it = Play(game, "Archon of the Wild Rose", "{2}{W}{W}");
        var (mine, other, plain, foe) = (Mine(game), Mine(game), Mine(game), Foe(game));
        Wear(game, "Holy Strength", mine);
        Wear(game, "Holy Strength", other, P1);
        Wear(game, "Pacifism", foe);
        Wear(game, "Holy Strength", it);
        Assert.Equal("5/6 Flying; 3/4; 2/2; 2/2; 5/6 Flying", Is(game, mine, other, plain, foe, it));
        Count(game, mine, "+1/+1", 1);
        Assert.Equal("6/7", PT(game, mine));
    }

    [Fact]
    public void Shardmages_Rescue_hides_a_creature_for_the_turn_it_enters()
    {
        var game = Start(second: new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        Turn(game, P1);
        Play(game, "Shardmage's Rescue", "{W}");
        Assert.Equal("3/3 Hexproof", Is(game, mine));
        As(game, "Shock", "{R}", by: P1);
        Assert.DoesNotContain("Mine", Asked(game, P1));
        Turn(game, P0);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Fact]
    public void Triarch_Stalker_makes_attackers_of_the_chosen_player_fearsome()
    {
        var game = Start();
        var it = Play(game, "Triarch Stalker", "{3}{B}{B}");
        Assert.Equal("4/5", PT(game, it));
        var (mine, foe, walker) = (Mine(game), Foe(game), Walker(game, 5, P1));
        Assert.False(Has(game, mine, "Menace"));
        Declare(game, mine);
        Assert.Equal((true, false), (Has(game, mine, "Menace"), Has(game, it, "Menace")));
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.False(Has(game, foe, "Menace"));
        Strike(game);
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        Of(game).At = walker;
        Assert.Equal("Mine", Declare(game, mine));
        Assert.False(Has(game, mine, "Menace"));
    }

    [Fact]
    public void Face_of_Divinity_blesses_a_creature_with_another_aura()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Face of Divinity", "{2}{W}");
        Wear(game, "Bonesplitter", mine);
        Assert.Equal("6/4", Is(game, mine));
        var other = Wear(game, "Holy Strength", mine, P1);
        Assert.Equal("7/6 FirstStrike,Lifelink", Is(game, mine));
        Dies(game, other);
        Assert.Equal("6/4", Is(game, mine));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Ice_Fang_Coatl_is_deadly_beside_three_other_snow_permanents(int snow, bool deadly)
    {
        var game = Start();
        Lands(game, "Snow-Covered Forest", snow);
        foreach (var x in game.State.Battlefield) Tire(game, x.Id);
        Lands(game, "Snow-Covered Forest", 2, P1);
        var it = Held(game, "Ice-Fang Coatl");
        Turn(game, P1);
        As(game, it, "{G}{U}");
        Assert.Equal((deadly ? "1/1 Deathtouch,Flash,Flying" : "1/1 Flash,Flying", 1), (Is(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    [InlineData("other", false)]
    [InlineData("kind", false)]
    public void Beast_flies_once_you_have_put_a_counter_on_him(string how, bool flies)
    {
        var game = Start(new Do(how == "other" ? "Mine" : "Beast, Erudite Aerialist"), new Do("Beast, Erudite Aerialist"));
        var it = As(game, "Beast, Erudite Aerialist", "{3}{G}");
        Mine(game);
        Assert.Equal("3/3", Is(game, it));
        if (how == "theirs") As(game, "Battlegrowth", "{G}", by: P1);
        else if (how == "kind") As(game, "Scar", "{B}");
        else As(game, "Battlegrowth", "{G}");
        Assert.Equal(flies, Has(game, it, "Flying"));
        Hit(game, it, P1, 1);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(6, 0, "6/7")]
    [InlineData(7, 0, "2/7")]
    [InlineData(0, 7, "6/7")]
    public void So_Tiny_grows_with_the_graveyard_of_the_creatures_controller(int theirs, int mine, string size)
    {
        var game = Start();
        var foe = Foe(game, 8, 7);
        Times(theirs, () => Grave(game, Trick(), P1));
        Times(mine, () => Grave(game, Trick()));
        var it = Held(game, "So Tiny");
        Turn(game, P1);
        As(game, it, "{U}");
        Assert.Equal(size, PT(game, foe));
    }

    [Theory]
    [InlineData(20, false, "8/16")]
    [InlineData(20, true, "8/16")]
    [InlineData(21, true, "4/8")]
    public void Isleback_Spawn_swells_as_a_library_runs_low(int cards, bool theirs, string size)
    {
        var game = Start();
        var it = Play(game, "Isleback Spawn", "{5}{U}{U}");
        Assert.Equal("4/8 Shroud", Is(game, it));
        Mill(game, 40 - cards, theirs ? P1 : P0);
        Assert.Equal(size, PT(game, it));
        if (cards == 20) Mill(game, 20, theirs ? P0 : P1);
        Assert.Equal(size, PT(game, it));
    }


    [Theory]
    [InlineData("Fumigate", "{3}{W}{W}", "21:20")]
    [InlineData("Kaya's Wrath", "{W}{W}{B}{B}", "21:20")]
    [InlineData("Deadly Tempest", "{4}{B}{B}", "19:18")]
    public void What_regenerates_or_has_totem_armor_was_not_destroyed_this_way(string card, string cost, string lives)
    {
        var game = Start();
        var (mine, boa, worn) = (Mine(game), Put(game, "River Boa"), Mine(game));
        Foe(game);
        Foe(game);
        Wear(game, "Hyena Umbra", worn);
        Pay(game, boa, "{G}");
        Play(game, card, cost);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, mine, boa, worn));
        Assert.Equal(card == "Fumigate" ? "23:20" : lives, Lives(game));
    }

    [Theory]
    [InlineData("", "Goblin,Goblin,Goblin,Goblin")]
    [InlineData("boa", "Goblin,Goblin,River Boa")]
    [InlineData("rest", "Rest in Peace")]
    public void Mogg_Infestation_counts_only_those_that_died(string what, string left)
    {
        var game = Start(new Do("P1"));
        Foe(game);
        if (what == "rest") Put(game, "Rest in Peace", P1);
        if (what == "boa") Pay(game, Put(game, "River Boa", P1), "{G}", by: P1);
        else Foe(game);
        Play(game, "Mogg Infestation", "{3}{R}{R}");
        Assert.Equal(left, Alive(game, P1));
    }

    [Fact]
    public void Ertai_Resurrected_gives_a_card_to_who_had_the_ability()
    {
        var game = Start(second: new Do("P0"));
        Act(game, Put(game, "Prodigal Sorcerer", P1), "", by: P1, settle: false);
        Words(game, P0, "counter");
        Play(game, "Ertai Resurrected", "{2}{U}{B}");
        Assert.Equal(("20:20", 0, 1), (Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Expressive Iteration", "{U}{R}", "B", "Expressive Iteration", "A")]
    [InlineData("Telling Time", "{1}{U}", "B", "Telling Time", "A")]
    public void Of_two_cards_there_is_none_for_the_third_place(string card, string cost, string hand, string grave, string library)
    {
        var game = Start();
        Mill(game, game.P0().Library.Count);
        foreach (var id in game.P0().Graveyard) game.MoveToZone(id, Zone.Exile);
        Deck(game, "A:1 B:1");
        Aim(game, "B", "A");
        Play(game, card, cost);
        Assert.Equal((hand, grave, library), (HandOf(game), GraveOf(game), TopOf(game, 3)));
    }

    [Theory]
    [InlineData("Incriminate", "{1}{B}", "mine", true)]
    [InlineData("Incriminate", "{1}{B}", "both", false)]
    [InlineData("Trial of Agony", "{R}", "mine", false)]
    [InlineData("Trial of Agony", "{R}", "foes", true)]
    [InlineData("Run Away Together", "{1}{U}", "mine", false)]
    [InlineData("Run Away Together", "{1}{U}", "both", true)]
    public void A_pair_of_targets_has_to_be_there_to_cast_it(string card, string cost, string whose, bool castable)
    {
        var game = Start();
        _ = whose == "foes" ? Foe(game) : Mine(game);
        _ = whose == "mine" ? Mine(game) : Foe(game);
        Assert.Equal(castable, For(game, Held(game, card), cost));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Glamer_Spinners_moves_all_the_auras_or_none(bool knight)
    {
        var game = Start();
        var from = Foe(game, name: "From");
        var to = knight ? Put(game, "Black Knight", P1) : Foe(game, name: "To");
        var (white, green) = (Wear(game, "Holy Strength", from, P1), Wear(game, "Rancor", from, P1));
        Aim(game, "From");
        Play(game, "Glamer Spinners", "{4}{W}");
        Assert.Equal(knight ? (from, from) : (to, to), (game.State.Object(white).AttachedTo.Value, game.State.Object(green).AttachedTo.Value));
    }

    [Fact]
    public void Anointed_Peacekeeper_makes_cycling_of_the_named_card_dearer()
    {
        var game = Start();
        var theirs = Held(game, "Hieroglyphic Illumination", P1);
        Of(game).Named = "Hieroglyphic Illumination";
        Play(game, "Anointed Peacekeeper", "{2}{W}");
        Assert.Equal((false, true), (Offered(game, theirs, "{1}{U}", by: P1), Offered(game, theirs, "{2}{U}", by: P1)));
    }
}
