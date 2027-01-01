using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 146: cards with an ability no other card has, activated ones most of all.</summary>
public sealed class Parcel146Tests : CardPlay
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

    [Theory]
    [InlineData("Forest", 1)]
    [InlineData("Karakas", 1)]
    [InlineData("Tropical Island", 1)]
    [InlineData("Urza's Mine", 0)]
    public void Wonderscape_Sage_loots_unless_the_land_had_a_nonbasic_type(string name, int discards)
    {
        var game = Start(new Do("Junk"));
        var junk = Junk(game);
        Put(game, "Forest", P1);
        var it = Play(game, "Wonderscape Sage", "{1}{U}");
        Assert.Equal("1/3 Flying", Is(game, it));
        Assert.False(Offered(game, it));
        var land = Put(game, name);
        Top(game, "Shock");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Hand, discards == 1 ? Zone.Graveyard : Zone.Hand, 3 - discards), (In(game, land), In(game, junk), Hand(game)));
        Assert.Contains("Shock", HandOf(game));
    }

    [Theory]
    [InlineData("+1/+1")]
    [InlineData("charge")]
    public void Ion_Storm_throws_a_plus_or_charge_counter_of_your_permanent(string kind)
    {
        var game = Start(new Do("P1|Stone"));
        var it = Play(game, "Ion Storm", "{2}{R}");
        var (foe, stone) = (Foe(game), Stone(game));
        Count(game, foe, kind, 1);
        Count(game, stone, "time", 1);
        Assert.False(Offered(game, it, "{1}{R}"));
        Count(game, stone, kind, 2);
        Pay(game, it, "{1}{R}");
        Assert.Equal((1, 1, 1, "20:18"), (Counters(game, stone, kind), Counters(game, stone, "time"), Counters(game, foe, kind), Lives(game)));
        Wants(game, "Foe|Stone");
        Act(game, it, "{1}{R}");
        Assert.Equal(0, Counters(game, stone, kind));
        Assert.True(In(game, foe) == Zone.Graveyard || Damage(game, foe) == 2);
    }

    [Theory]
    [InlineData("{2}{U}", 18)]
    [InlineData("{2}", 18)]
    [InlineData("{U}{R}", 16)]
    public void Stormscale_Anarch_hits_harder_for_a_multicolored_card(string cost, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Stormscale Anarch", "{2}{R}{R}");
        Assert.False(Offered(game, it, "{2}{R}"));
        var card = Held(game, Trick(cost));
        Pay(game, it, "{2}{R}");
        Assert.Equal((Zone.Graveyard, life, "2/2"), (In(game, card), Life(game, P1), PT(game, it)));
        Held(game, "Boros Reckoner");
        Pay(game, it, "{2}{R}");
        Assert.Equal(life - 4, Life(game, P1));
    }

    [Theory]
    [InlineData(false, false, "4/4", "20:20")]
    [InlineData(false, true, "2/2", "20:16")]
    [InlineData(true, false, "2/2", "16:20")]
    public void Barbarian_Bully_grows_unless_someone_takes_four(bool you, bool they, string size, string lives)
    {
        var game = Start(new Do(yes: you), new Do(yes: they));
        var it = Play(game, "Barbarian Bully", "{2}{R}");
        Assert.False(Offered(game, it));
        Junk(game);
        Junk(game);
        Pay(game, it);
        Assert.Equal((size, lives, 1), (PT(game, it), Lives(game), Hand(game)));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("Spirit", "Creature", "{3}{W}", 4)]
    [InlineData("Arcane", "Instant", "{R}", 1)]
    public void Slumbering_Tora_wakes_as_large_as_the_card_discarded(string subtype, string type, string cost, int size)
    {
        var game = Start();
        var it = Play(game, "Slumbering Tora", "{3}");
        Junk(game);
        Assert.False(Offered(game, it, "{2}"));
        var card = Held(game, Trick(cost, type, "Food") with { Subtypes = [subtype] });
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, $"{size}/{size} Colorless Artifact Creature Cat"), (In(game, card), Looks(game, it)));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Harvest_Mage_has_your_lands_make_one_mana_of_any_color_this_turn()
    {
        var game = Start();
        var it = Play(game, "Harvest Mage", "{G}");
        var (tomb, forest, elf, plains) = (Put(game, "Ancient Tomb"), Put(game, "Forest"), Put(game, "Llanowar Elves"), Put(game, "Plains", P1));
        Tire(game, tomb, forest, elf, plains);
        Assert.False(Offered(game, it, "{G}"));
        var junk = Junk(game);
        Pay(game, it, "{G}{T}");
        Assert.Equal(Zone.Graveyard, In(game, junk));
        Assert.Equal(("BGRUW", "G", "W"), (TapsFor(game, forest), TapsFor(game, elf), TapsFor(game, plains)));
        game.Emit(new Untapped(tomb));
        Words(game, P0, "Blue");
        var made = Makes(game, tomb, Color.Blue) ?? Makes(game, tomb);
        Assert.Equal(("U", "18:20"), (made, Lives(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("G", TapsFor(game, forest));
        game.Emit(new Untapped(tomb));
        Assert.Equal("CC", Makes(game, tomb));
    }

    [Theory]
    [InlineData("counter", "5/5")]
    [InlineData("flying", "4/4 Flying")]
    [InlineData("first strike", "4/4 FirstStrike")]
    [InlineData("trample", "4/4 Trample")]
    public void Flowstone_Sculpture_is_shaped_for_good(string word, string becomes)
    {
        var game = Start(new Do(says: word));
        var it = Play(game, "Flowstone Sculpture", "{6}");
        Assert.False(Offered(game, it, "{2}"));
        var junk = Junk(game);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, becomes), (In(game, junk), Is(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((becomes, word == "counter" ? 1 : 0), (Is(game, it), Counters(game, it)));
    }

    [Fact]
    public void Possessed_Goat_turns_into_a_demon_once_in_its_life()
    {
        var game = Start();
        var it = Play(game, "Possessed Goat", "{W}");
        Assert.False(Offered(game, it, "{3}"));
        Junk(game);
        Junk(game);
        Pay(game, it, "{3}");
        Assert.Equal((3, "4/4 White Black Creature Demon Goat", 1), (Counters(game, it), Looks(game, it), Hand(game)));
        Assert.False(Offered(game, it, "{3}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("4/4 White Black Creature Demon Goat", Looks(game, it));
        Assert.False(Offered(game, it, "{3}"));
        var other = Put(game, "Possessed Goat");
        Assert.True(Offered(game, other, "{3}"));
    }

    [Theory]
    [InlineData("A+B", "2/2")]
    [InlineData("", "4/4")]
    public void Painbringer_withers_by_the_cards_exiled(string picks, string size)
    {
        var game = Start();
        var foe = Foe(game, 4, 4);
        foreach (var name in new[] { "A", "B", "C" }) Grave(game, Trick(name: name));
        Grave(game, Trick(name: "D"), P1);
        var it = Play(game, "Painbringer", "{2}{B}{B}");
        Aim(game, "Foe", picks);
        Pay(game, it, "{T}");
        Assert.Equal((size, picks.Replace('+', ','), "D"), (PT(game, foe), ExileOf(game), GraveOf(game, P1)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("{1}{G}", 3)]
    [InlineData("", 1)]
    public void Food_Chain_eats_a_creature_for_mana_that_casts_creatures_alone(string cost, int made)
    {
        var game = Start();
        var it = Play(game, "Food Chain", "{2}{G}");
        Foe(game);
        Assert.False(Offered(game, it));
        var mine = cost == "" ? Token(game) : Mine(game, cost: cost);
        var (blue, red, trick) = (Held(game, Creature("Blue", cost: string.Concat(Enumerable.Repeat("{U}", made)))), Held(game, Creature("Red", cost: "{R}")), Held(game, Trick("{U}", "Instant")));
        Words(game, P0, "Blue");
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Empty(game.State.Stack);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(mine)?.Zone ?? Zone.Exile);
        if (cost != "") Assert.Equal(Zone.Exile, In(game, mine));
        Assert.Equal((0, made), (game.P0().Pool.Total, game.P0().RestrictedList.Sum(x => x.Amount)));
        Assert.Equal((true, false, false), (Open(game, blue), Open(game, red), Open(game, trick)));
    }

    [Fact]
    public void Back_from_the_Brink_makes_a_copy_of_a_dead_creature_for_its_mana_cost()
    {
        var game = Start();
        var it = Play(game, "Back from the Brink", "{4}{U}{U}");
        Grave(game, "Shock");
        Grave(game, "Elvish Visionary", P1);
        Assert.False(Offered(game, it, "{4}{R}{G}"));
        var card = Grave(game, "Elvish Visionary");
        Assert.Equal((false, false), (Offered(game, it, "{1}{U}"), Offered(game, it, "{G}")));
        OnlyAsASorcery(game, it, "{1}{G}");
        Act(game, it, "{1}{G}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, "Elvish Visionary", "1/1 Green Creature Elf Shaman", 1), (In(game, card), token.Card.Name, Looks(game, token.Id), Hand(game)));
        Assert.False(Offered(game, it, "{1}{G}"));
    }

    [Fact]
    public void Sigarda_Herons_Grace_guards_you_and_your_humans()
    {
        var game = Start(second: new Do("Mine"));
        Mine(game);
        Mine(game, name: "Man", type: "Human");
        Foe(game, name: "Theirs", type: "Human");
        var it = Play(game, "Sigarda, Heron's Grace", "{3}{G}{W}");
        Assert.Equal("4/5 Flying", Is(game, it));
        Cast(game, "Shock", P1);
        Assert.Equal("Mine,P1,Sigarda, Heron's Grace,Theirs:1", Asked(game, P1));
        var card = Assert.Single(game.P0().Graveyard);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Exile, "1/1 White Creature Human Soldier"), (In(game, card), Made(game)));
        Assert.False(Offered(game, it, "{2}"));
        Dies(game, it);
        Mine(game);
        Cast(game, "Shock", P1);
        Assert.Contains("P0", Asked(game, P1));
    }

    [Fact]
    public void Gontis_Aether_Heart_beats_for_artifacts_and_buys_a_turn_with_eight_energy()
    {
        var game = Start();
        var it = Play(game, "Gonti's Aether Heart", "{6}");
        Assert.Equal(2, game.P0().Energy);
        Come(game, Thing("Stone", "{1}", "Artifact"));
        Come(game, Thing("Stone", "{1}", "Artifact"), P1);
        Come(game, Bear);
        Come(game, Thing("Stone", "{1}", "Artifact"));
        Assert.Equal(6, game.P0().Energy);
        game.Emit(new EnergyChanged(P0, 1));
        Assert.False(Offered(game, it));
        game.Emit(new EnergyChanged(P0, 2));
        Pay(game, it);
        Assert.Equal((Zone.Exile, 1, P0), (In(game, it), game.P0().Energy, Assert.Single(game.ExtraTurns)));
    }

    [Fact]
    public void Balthor_the_Defiled_returns_every_black_and_red_creature_card_to_its_owner()
    {
        var game = Start();
        var it = Play(game, "Balthor the Defiled", "{2}{B}{B}");
        var (minion, theirs) = (Mine(game, type: "Minion"), Foe(game, type: "Minion"));
        Assert.Equal(("2/2", "3/3", "3/3"), (PT(game, it), PT(game, minion), PT(game, theirs)));
        ObjectId[] back = [Grave(game, Creature("Black", cost: "{B}")), Grave(game, Creature("Red", cost: "{R}")), Grave(game, Creature("Both", cost: "{G}{R}"), P1), Grave(game, Creature("Dark", cost: "{B}"), P1)];
        ObjectId[] stay = [Grave(game, Creature("Green", cost: "{G}")), Grave(game, Trick("{B}")), Grave(game, Creature("Blue", cost: "{U}"), P1)];
        Pay(game, it, "{B}{B}{B}");
        Assert.Equal((Zone.Exile, "Battlefield,Battlefield,Battlefield,Battlefield", "Graveyard,Graveyard,Graveyard"), (In(game, it), Zones(game, back), Zones(game, stay)));
        Assert.Equal([P0, P0, P1, P1], back.Select(x => Whose(game, x)));
    }

    [Fact]
    public void Ether_gives_blue_mana_and_copies_the_next_instant_or_sorcery()
    {
        var game = Start();
        var it = Play(game, "Ether", "{3}{U}");
        var foe = Foe(game, 3, 3);
        Assert.Equal(("U", Zone.Exile), (Makes(game, it), In(game, it)));
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Spell(game, "{1}", by: P1);
        Aim(game, "P1", "Foe");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(("20:17", Zone.Graveyard), (Lives(game), In(game, foe)));
        Aim(game, "P1");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Ethers_promise_ends_with_the_turn()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Ether");
        Makes(game, it);
        Turn(game, P1);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Paladin_Danse_gives_himself_up_for_your_artifacts_and_humans()
    {
        var game = Start();
        var it = Play(game, "Paladin Danse, Steel Maverick", "{2}{W}");
        Assert.Equal("3/3 Lifelink,Vigilance", Is(game, it));
        ObjectId[] all = [Come(game, Golem()), Mine(game, type: "Human"), Mine(game), Foe(game, type: "Human")];
        Pay(game, it);
        var late = Mine(game, type: "Human");
        Assert.Equal((Zone.Exile, "11000"), (In(game, it), string.Concat(all.Append(late).Select(x => Has(game, x, "Indestructible") ? 1 : 0))));
        Turn(game, P1);
        Assert.False(Has(game, all[0], "Indestructible"));
    }

    [Fact]
    public void Serpents_Soul_Jar_keeps_your_dead_elves_and_lets_one_out_a_turn()
    {
        var game = Start();
        var it = Play(game, "Serpent's Soul-Jar", "{2}{B}");
        var (a, b, theirs, bear) = (Mine(game, name: "A", type: "Elf", cost: "{G}"), Mine(game, name: "B", type: "Elf", cost: "{G}"), Foe(game, type: "Elf"), Mine(game));
        foreach (var x in new[] { a, b, theirs, bear }) Dies(game, x);
        Assert.Equal("Exile,Exile,Graveyard,Graveyard", Zones(game, a, b, theirs, bear));
        Assert.False(CanCast(game, a));
        Pay(game, it, "{T}");
        Assert.Equal("18:20", Lives(game));
        Assert.Equal((false, true, false), (For(game, a, "{1}"), For(game, a, "{G}"), For(game, bear, "{1}{G}")));
        As(game, a, "{G}");
        Assert.Equal((Zone.Battlefield, false), (In(game, a), CanCast(game, b)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, b));
    }

    [Theory]
    [InlineData("Divination", true, 2)]
    [InlineData("Divination", false, 0)]
    [InlineData("Phantom Warrior", true, 0)]
    public void Boseiju_keeps_an_instant_or_sorcery_from_being_countered(string name, bool with, int drawn)
    {
        var game = Start(second: new Do(name));
        var it = PlayLand(game, "Boseiju, Who Shelters All");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        var spell = Held(game, name);
        var rest = name == "Divination" ? "{1}{U}" : "{U}{U}";
        if (with) Makes(game, it, null, rest);
        else Pool(game, rest + "{1}");
        Assert.Equal(with ? "18:20" : "20:20", Lives(game));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == spell), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Cast(game, "Counterspell", P1);
        Assert.Equal((drawn, Zone.Graveyard), (Hand(game), In(game, spell)));
    }

    [Theory]
    [InlineData("P1", "0:3")]
    [InlineData("P0", "3:0")]
    public void Etched_Monstrosity_sheds_its_five_counters_for_three_cards(string who, string hands)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Etched Monstrosity", "{5}");
        Assert.Equal(("5/5", 5), (PT(game, it), Counters(game, it, "-1/-1")));
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal(("10/10", hands), (PT(game, it), $"{Hand(game)}:{Hand(game, P1)}"));
        Count(game, it, "-1/-1", 4);
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}"));
    }

    [Fact]
    public void Rift_Elemental_eats_time_from_your_permanents_and_suspended_cards()
    {
        var game = Start();
        var it = Play(game, "Rift Elemental", "{R}");
        Count(game, Stone(game, P1), "time", 1);
        var card = Put(game, "Greater Gargadon", P1, Zone.Exile);
        Count(game, card, "time", 1);
        var not = Put(game, Bear, P0, Zone.Exile);
        Count(game, not, "time", 1);
        Assert.False(Offered(game, it, "{1}{R}"));
        var stone = Stone(game);
        Count(game, stone, "time", 2);
        Pay(game, it, "{1}{R}");
        Assert.Equal((1, "3/1"), (Counters(game, stone, "time"), PT(game, it)));
        Count(game, stone, "time", -1);
        var mine = Put(game, "Greater Gargadon", P0, Zone.Exile);
        Count(game, mine, "time", 1);
        Act(game, it, "{1}{R}");
        Assert.Equal(("5/1", Zone.Battlefield, true), (PT(game, it), In(game, mine), Has(game, mine, "Haste")));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData(0, "C")]
    [InlineData(2, "CCC")]
    public void Kyren_Toy_gives_a_mana_more_than_the_counters_removed(int x, string made)
    {
        var game = Start();
        var it = Play(game, "Kyren Toy", "{3}");
        Pay(game, it, "{1}{T}", "put a charge");
        Assert.Equal(1, Counters(game, it, "charge"));
        game.Emit(new Untapped(it));
        Count(game, it, "charge", 2);
        Of(game).Numbers.Enqueue(x);
        Assert.Equal((made, 3 - x, true), (Makes(game, it), Counters(game, it, "charge"), Tapped(game, it)));
    }

    [Fact]
    public void Dreadship_Reef_stores_and_mixes_blue_and_black()
    {
        var game = Start();
        var it = PlayLand(game, "Dreadship Reef");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{1}{T}", "storage counter on");
        Count(game, it, "storage", 3);
        Assert.True(Tapped(game, it));
        Of(game).Numbers.Enqueue(3);
        Words(game, P0, "Blue", "Black", "Blue");
        Assert.Equal(("UUB", 1), (Makes(game, it, mana: "{1}"), Counters(game, it, "storage")));
        Assert.Null(Makes(game, it));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void Martyr_of_Ashes_burns_the_ground_for_each_red_card_shown(int shown)
    {
        var game = Start();
        foreach (var cost in new[] { "{R}", "{1}{R}{G}", "{G}", "{U}" }) Held(game, Trick(cost));
        ObjectId[] all = [Mine(game, 4, 4), Foe(game, 4, 4), Foe(game, 4, 4, keywords: "Flying")];
        var it = Play(game, "Martyr of Ashes", "{R}");
        Assert.False(Offered(game, it, "{1}"));
        Pool(game, "{2}");
        Of(game).Numbers.Enqueue(shown);
        if (shown < 2) Aim(game, shown == 1 ? "Trick" : "");
        Act(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, $"{shown},{shown},0", 4), (In(game, it), string.Join(",", all.Select(x => Damage(game, x))), Hand(game)));
    }

    [Fact]
    public void Ghoulcaller_Gisa_raises_a_zombie_for_each_power()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Ghoulcaller Gisa", "{3}{B}{B}");
        Foe(game);
        Assert.False(Offered(game, it, "{B}"));
        var mine = Mine(game, 2, 5);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{B}{T}");
        Assert.Equal((Zone.Graveyard, string.Join(", ", Enumerable.Repeat("2/2 Black Creature Zombie", 3))), (In(game, mine), Made(game)));
    }

    [Fact]
    public void Perilous_Forays_finds_a_land_with_a_basic_type()
    {
        var game = Start(new Do("Tropical Island"));
        var it = Play(game, "Perilous Forays", "{3}{G}{G}");
        Assert.False(Offered(game, it, "{1}"));
        var mine = Mine(game);
        Deck(game, "Karakas Urza's_Mine".Split(' ')[0] + " Ox:2");
        var land = Top(game, "Tropical Island");
        Pay(game, it, "{1}");
        Assert.Equal(("Graveyard,Battlefield", true, true), (Zones(game, mine, land), Tapped(game, land), Shuffled(game)));
        Assert.DoesNotContain("Karakas", Asked(game));
        Assert.Contains("Forest", Asked(game));
    }

    [Theory]
    [InlineData("{R}", 18, 0)]
    [InlineData("{B}", 20, 1)]
    [InlineData("{B}{R}", 18, 1)]
    [InlineData("{G}", 20, 0)]
    public void Lyzolda_pays_for_red_and_for_black_blood(string cost, int life, int drawn)
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Lyzolda, the Blood Witch", "{1}{B}{R}");
        Assert.Equal("3/1", PT(game, it));
        var mine = Mine(game, cost: cost);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, life, drawn), (In(game, mine), In(game, it), Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("P0", 3, 0)]
    [InlineData("P1", 0, 3)]
    public void Valleymaker_spends_mountains_on_damage_and_forests_on_mana_for_a_player(string who, int you, int they)
    {
        var game = Start(new Do(who + "|Foe"));
        As(game, "Valleymaker", "{5}{R}");
        var it = As(game, "Valleymaker", "{5}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game, 4, 4);
        Assert.Empty(Abilities(game, it));
        var (mountain, forest) = (Put(game, "Mountain"), Put(game, "Forest"));
        Tire(game, mountain, forest);
        Pay(game, it, "{T}", "3 damage");
        Assert.Equal((3, "Graveyard,Battlefield"), (Damage(game, foe), Zones(game, mountain, forest)));
        game.Emit(new Untapped(it));
        Pool(game, "");
        Words(game, P0, game.State.Player(who == "P0" ? P0 : P1).Name);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Empty(game.State.Stack);
        Assert.Equal((Zone.Graveyard, you, they), (In(game, forest), game.P0().Pool.Of(Color.Green), game.State.Player(P1).Pool.Of(Color.Green)));
    }

    [Fact]
    public void Greater_Gargadon_feeds_from_exile_and_comes_with_haste()
    {
        var game = Start(new Do("Stone|Mine|Forest"));
        Put(game, "Greater Gargadon", zone: Zone.Hand);
        var it = Way(game, "Greater Gargadon", "{R}", "suspend");
        Assert.Equal((Zone.Exile, 10), (In(game, it), Counters(game, it, "time")));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(9, Counters(game, it, "time"));
        Charm(game);
        Stone(game, P1);
        Assert.False(Offered(game, it));
        ObjectId[] food = [Stone(game), Mine(game), Put(game, "Forest")];
        Pay(game, it, settle: false);
        Assert.Equal((Zone.Graveyard, 9), (In(game, food[0]), Counters(game, it, "time")));
        Settle(game);
        Pay(game, it);
        Assert.Equal(7, Counters(game, it, "time"));
        Count(game, it, "time", -6);
        Pay(game, it);
        Assert.Equal(("Graveyard,Graveyard,Graveyard", Zone.Battlefield, "9/7 Haste"), (Zones(game, food), In(game, it), Is(game, it)));
        Stone(game);
        Assert.False(Offered(game, it));
        var cast = Play(game, "Greater Gargadon", "{9}{R}");
        Assert.Equal("9/7", Is(game, cast));
    }

    [Fact]
    public void Homarid_Spawning_Bed_spawns_by_mana_value()
    {
        var game = Start();
        var it = Play(game, "Homarid Spawning Bed", "{U}{U}");
        Mine(game, name: "Green");
        Assert.False(Offered(game, it, "{1}{U}{U}"));
        var mine = Mine(game, cost: "{2}{U}");
        Pay(game, it, "{1}{U}{U}");
        Assert.Equal((Zone.Graveyard, string.Join(", ", Enumerable.Repeat("1/1 Blue Creature Camarid", 3))), (In(game, mine), Made(game)));
    }

    [Fact]
    public void All_Fates_Scroll_draws_for_each_land_name_of_yours()
    {
        var game = Start();
        var it = Play(game, "All-Fates Scroll", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        foreach (var name in new[] { "Forest", "Forest", "Island", "Karakas" }) Tire(game, Put(game, name));
        Put(game, "Swamp", P1);
        Stone(game);
        Pay(game, it, "{7}{T}");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Haywire_Mite_exiles_what_is_no_creature_and_feeds_you_dying()
    {
        var game = Start(new Do("Charm"));
        var (stone, charm) = (Stone(game, P1), Charm(game, P1));
        Come(game, Golem(), P1);
        Put(game, Thing("Muse", "{W}", "Enchantment", "Creature"), P1);
        Put(game, "Plains", P1);
        var it = Play(game, "Haywire Mite", "{1}");
        Pay(game, it, "{G}");
        Assert.Equal(("Graveyard,Exile,Battlefield", "Charm,Stone:1", "22:20"), (Zones(game, it, charm, stone), Asked(game), Lives(game)));
    }

    [Fact]
    public void Bounty_Agent_brings_in_a_legend()
    {
        var game = Start(new Do("Artifact"));
        ObjectId Fabled(string type) => Put(game, Thing(type, "{2}", type) with { Supertypes = ["Legendary"] }, P1);
        var it = Play(game, "Bounty Agent", "{1}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Foe(game);
        Walker(game, owner: P1);
        Fabled("Planeswalker");
        Put(game, "Karakas", P1);
        Assert.False(Offered(game, it));
        var artifact = Fabled("Artifact");
        Fabled("Creature");
        Fabled("Enchantment");
        Pay(game, it, "{T}");
        Assert.Equal(("Graveyard,Graveyard", "Artifact,Creature,Enchantment:1"), (Zones(game, it, artifact), Asked(game)));
    }

    [Fact]
    public void Dark_Sphere_halves_one_blow_of_the_source_chosen()
    {
        var game = Start(new Do("Foe"));
        var it = As(game, "Dark Sphere", "");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Hit(game, other, P0, 1);
        Assert.Equal(19, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(16, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(11, Life(game));
    }

    [Fact]
    public void Ashnods_Transmogrant_makes_a_creature_an_artifact_for_good()
    {
        var game = Start(new Do("Foe"));
        Come(game, Golem(), P1);
        var it = Play(game, "Ashnod's Transmogrant", "{1}");
        Assert.False(Offered(game, it));
        var foe = Foe(game);
        Mine(game);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, "3/3 Green Artifact Creature Bear", 1, "Foe,Mine:1"), (In(game, it), Looks(game, foe), Counters(game, foe), Asked(game)));
        Count(game, foe, "+1/+1", -1);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("2/2 Green Artifact Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Hope_of_Ghirapur_silences_the_player_it_hit_until_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Hope of Ghirapur", "{1}");
        Assert.Equal("1/1 Flying", Is(game, it));
        Assert.False(Offered(game, it));
        Declare(game, it);
        Strike(game);
        Assert.Equal("20:19", Lives(game));
        var (trick, ox, mine) = (Held(game, Trick("{1}", "Instant"), P1), Held(game, Creature("Ox", cost: "{1}"), P1), Held(game, Trick("{1}", "Instant")));
        Assert.True(CanCast(game, trick, P1));
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal((false, true), (CanCast(game, trick, P1), CanCast(game, mine)));
        Turn(game, P1);
        Assert.Equal((false, true), (CanCast(game, trick, P1), CanCast(game, ox, P1)));
        Turn(game, P0);
        Assert.True(CanCast(game, trick, P1));
    }

    [Fact]
    public void Coils_of_the_Medusa_turn_its_blockers_to_stone_but_no_wall()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, 2, 6), Mine(game, 2, 6, "Other"));
        ObjectId[] foes = [Foe(game, 1, 4), Foe(game, 1, 4, "Wall", "Wall"), Foe(game, 1, 4, "Third"), Foe(game, 1, 4, "Idle")];
        var it = Play(game, "Coils of the Medusa", "{1}{B}");
        Assert.Equal(("3/5", "2/6"), (PT(game, mine), PT(game, other)));
        Declare(game, mine, other);
        Blocks(game, (foes[0], mine), (foes[1], mine), (foes[2], other));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "Graveyard,Battlefield,Battlefield,Battlefield", "Battlefield,Battlefield"), (In(game, it), Zones(game, foes), Zones(game, mine, other)));
    }

    [Fact]
    public void Magus_of_the_Order_trades_two_green_creatures_for_one()
    {
        var game = Start(new Do("Wurm"));
        var it = Play(game, "Magus of the Order", "{2}{G}{G}");
        Mine(game, name: "Red", cost: "{R}");
        Assert.False(Offered(game, it, "{G}"));
        var mine = Mine(game);
        Top(game, Creature("Ogre", 5, 5, cost: "{R}"));
        Top(game, Creature("Ape", 5, 5, cost: "{G}"));
        var wurm = Top(game, Creature("Wurm", 6, 6, cost: "{G}"));
        Pay(game, it, "{G}{T}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "Ape,Wurm:1", true, "Red,Wurm"), (Zones(game, it, mine, wurm), Asked(game), Shuffled(game), Alive(game)));
    }

    [Fact]
    public void Cryptbreaker_makes_zombies_and_taps_three_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Cryptbreaker", "{B}");
        Assert.False(Offered(game, it, "{1}{B}"));
        Junk(game);
        Pay(game, it, "{1}{B}{T}", "discard");
        Assert.Equal(("2/2 Black Creature Zombie", 0), (Made(game), Hand(game)));
        game.Emit(new Untapped(it));
        Mine(game);
        Foe(game, type: "Zombie");
        Assert.False(Offered(game, it, text: "tap three"));
        var sick = As(game, Creature("Ghoul", type: "Zombie", cost: "{B}"), "{B}");
        Pay(game, it, "", "tap three");
        Assert.Equal((1, "19:20", "TTT"), (Hand(game), Lives(game), Turned(game, it, sick, Tokens(game)[0].Id)));
        Assert.False(Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Mine").Id));
    }

    [Fact]
    public void Weight_of_Conscience_exiles_by_two_creatures_of_a_type()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Weight of Conscience", "{1}{W}");
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        Turn(game, P0);
        Foe(game, name: "Theirs", type: "Goblin");
        var (goblin, elf) = (Mine(game, name: "A", type: "Goblin Scout"), Mine(game, name: "B", type: "Elf Cleric"));
        Assert.False(Offered(game, it));
        var shaman = Mine(game, name: "C", type: "Goblin Shaman");
        Pay(game, it);
        Assert.Equal(("Exile,Graveyard", "TUT"), (Zones(game, foe, it), Turned(game, goblin, elf, shaman)));
    }

    [Fact]
    public void Sting_Slinger_blights_one_of_yours_to_sting()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Sting-Slinger", "{2}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{1}{R}{T}", settle: false);
        Assert.Equal((1, 0, "20:20"), (Counters(game, mine, "-1/-1"), Counters(game, foe, "-1/-1"), Lives(game)));
        Settle(game);
        Assert.Equal(("20:18", "Mine,Sting-Slinger:1"), (Lives(game), Asked(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Marshland_Bloodcaster_lets_you_bleed_for_the_next_spell(bool bleed)
    {
        var game = Start();
        var it = Play(game, "Marshland Bloodcaster", "{4}{B}");
        Assert.Equal("3/5 Flying", Is(game, it));
        var (first, second) = (Held(game, Creature("Ox", cost: "{2}{G}")), Held(game, Creature("Yak", cost: "{2}{G}")));
        Pay(game, it, "{1}{B}{T}");
        Assert.True(Open(game, first));
        if (bleed) As(game, first, "");
        else
        {
            Pool(game, "{2}{G}");
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == first && x.Alternative == -1 && !x.Free), P0);
            Settle(game);
        }
        Assert.Equal((bleed ? "17:20" : "20:20", Zone.Battlefield), (Lives(game), In(game, first)));
        Pool(game, "");
        Assert.False(Open(game, second));
    }

    [Fact]
    public void Meletis_Charlatan_has_the_spells_controller_copy_it()
    {
        var game = Start(new Do("Lightning Bolt"));
        var it = Play(game, "Meletis Charlatan", "{2}{U}");
        var mine = Mine(game, 3, 3);
        AimOf(game, P1, "P0", "Mine");
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal(("17:20", Zone.Graveyard), (Lives(game), In(game, mine)));
    }

    [Fact]
    public void Errant_copies_only_a_spell_of_yours_that_was_not_cast()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Errant, Street Artist", "{U}");
        Assert.Equal("0/3 Defender,Flash,Haste", Is(game, it));
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        Assert.False(Offered(game, it, "{1}{U}"));
        Wants(game, "Lightning Bolt");
        Cast(game, "Twincast", settle: false);
        Wants(game, "P1");
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal("20:11", Lives(game));
        Assert.DoesNotContain("Lightning Bolt,Lightning Bolt:1", Offers(game));
    }

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Shock", false)]
    [InlineData("", false)]
    public void Twinning_Glass_repeats_a_spell_cast_by_anyone_this_turn(string cast, bool free)
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P1"));
        var it = Play(game, "Twinning Glass", "{4}");
        if (cast != "") Cast(game, cast, P1);
        var before = Life(game, P1);
        ObjectId[] held = [Held(game, "Lightning Bolt"), Held(game, "Lightning Bolt"), Held(game, "Counterspell")];
        Pay(game, it, "{1}{T}");
        Assert.Equal((free ? 2 : 3, before - (free ? 3 : 0)), (Hand(game), Life(game, P1)));
        Assert.Equal(Zone.Hand, In(game, held[2]));
    }

    [Fact]
    public void Shimian_Night_Stalker_takes_all_an_attacker_would_deal_you()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Shimian Night Stalker", "{3}{B}{B}");
        var (foe, other, idle) = (Foe(game, 1, 3), Foe(game, 1, 1, "Other"), Foe(game, 1, 1, "Idle"));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{B}"));
        Declare(game, foe, other);
        Pay(game, it, "{B}{T}");
        Assert.Equal("Foe,Other:1", Asked(game));
        Strike(game);
        Assert.Equal(("19:20", 1), (Lives(game), Damage(game, it)));
        Hit(game, idle, P0, 1);
        Assert.Equal(18, Life(game));
        Hit(game, foe, P0, 2);
        Assert.Equal((18, 3), (Life(game), Damage(game, it)));
        Turn(game, P0);
        Hit(game, foe, P0, 2);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Hazduhr_takes_the_next_X_damage_of_a_white_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Hazduhr the Abbot", "{3}{W}{W}");
        var (mine, green, foe) = (Mine(game, 4, 4, cost: "{W}"), Mine(game, name: "Green"), Foe(game, cost: "{W}"));
        Of(game).Numbers.Enqueue(2);
        Act(game, it, "{2}");
        Assert.Equal((true, "Hazduhr the Abbot,Mine:1"), (Tapped(game, it), Asked(game)));
        Hit(game, foe, mine, 1);
        Assert.Equal((0, 1), (Damage(game, mine), Damage(game, it)));
        Hit(game, foe, mine, 3);
        Assert.Equal((2, 2), (Damage(game, mine), Damage(game, it)));
        Hit(game, foe, green, 1);
        Assert.Equal((1, 2), (Damage(game, green), Damage(game, it)));
    }

    [Fact]
    public void Stonehewer_Giant_forges_an_equipment_onto_your_creature()
    {
        var game = Start(new Do("Bonesplitter|Mine"));
        var it = Play(game, "Stonehewer Giant", "{3}{W}{W}");
        Assert.Equal("4/4 Vigilance", Is(game, it));
        var mine = Mine(game);
        Foe(game);
        Top(game, Gear);
        var gear = Top(game, "Bonesplitter");
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal((Zone.Battlefield, mine, "4/2", true), (In(game, gear), game.State.Object(gear).AttachedTo, PT(game, mine), Shuffled(game)));
        Assert.Contains("Mine,Stonehewer Giant:1", Offers(game));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public void Phyrexian_Grimoire_lets_an_opponent_exile_one_of_your_top_two_cards(string taken)
    {
        var game = Start(second: new Do(taken));
        Grave(game, Trick(name: "Old"));
        Grave(game, Trick(name: "A"));
        Grave(game, Trick(name: "B"));
        Grave(game, Trick(name: "C"), P1);
        var it = Play(game, "Phyrexian Grimoire", "{3}");
        Pay(game, it, "{4}{T}");
        Assert.Equal((taken, taken == "A" ? "B" : "A", "Old", "A,B:1"), (ExileOf(game), HandOf(game), GraveOf(game), Asked(game, P1)));
        game.Emit(new Untapped(it));
        Act(game, it, "{4}");
        Assert.Equal((2, 1, "C"), (game.P0().Exile.Count, Hand(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("Mine", false)]
    [InlineData("Void Stalker", false)]
    public void Void_Stalker_shuffles_itself_and_a_creature_away(string target, bool theirs)
    {
        var game = Start(new Do(target));
        ObjectId[] both = [Mine(game), Foe(game)];
        var it = Play(game, "Void Stalker", "{1}{U}");
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((Zone.Library, target == "Mine" ? Zone.Library : Zone.Battlefield, theirs ? Zone.Library : Zone.Battlefield), (In(game, it), In(game, both[0]), In(game, both[1])));
        Assert.Equal((true, theirs, 40 + (target == "Mine" ? 2 : 1), theirs ? 41 : 40), (Shuffled(game), Shuffled(game, P1), Library(game), Library(game, P1)));
    }

    [Fact]
    public void Void_Stalker_gone_still_sends_its_target()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Void Stalker", "{1}{U}");
        Pay(game, it, "{2}{U}{T}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("Graveyard,Library", Zones(game, it, foe));
    }

    [Fact]
    public void Keeper_of_the_Mind_draws_against_a_hand_two_cards_fuller()
    {
        var game = Start();
        var it = Play(game, "Keeper of the Mind", "{U}{U}");
        Junk(game);
        Junk(game, P1);
        Junk(game, P1);
        Assert.False(Offered(game, it, "{U}"));
        Junk(game, P1);
        Pay(game, it, "{U}{T}", settle: false);
        Junk(game);
        Settle(game);
        Assert.Equal((3, 3), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Foe", 0, 1)]
    [InlineData("Mine", 1, 0)]
    [InlineData("P1", 0, 1)]
    [InlineData("P0", 1, 0)]
    public void Acorn_Catapult_gives_a_squirrel_to_whom_it_hits(string target, int you, int they)
    {
        var game = Start(new Do(target));
        var (mine, foe) = (Mine(game, 1, 1), Foe(game, 2, 2));
        var it = Play(game, "Acorn Catapult", "{4}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((target == "P0" ? 19 : 20, target == "P1" ? 19 : 20, target == "Mine", target == "Foe" ? 1 : 0), (Life(game), Life(game, P1), In(game, mine) == Zone.Graveyard, Damage(game, foe)));
        Assert.Equal((you, they), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal("1/1 Green Creature Squirrel", Made(game, you == 1 ? P0 : P1));
    }

    [Theory]
    [InlineData("Artifact", true, true)]
    [InlineData("Legendary", true, true)]
    [InlineData("Saga", true, true)]
    [InlineData("", true, false)]
    [InlineData("Artifact", false, false)]
    public void Urzas_Tome_draws_and_spares_the_discard_for_a_historic_card(string kind, bool yes, bool spared)
    {
        var game = Start(new Do("Junk", yes: yes));
        var junk = Junk(game);
        Grave(game, Thing("Relic", "{1}", "Artifact"), P1);
        var card = Grave(game, Thing("Old", "{1}", kind == "Artifact" ? "Artifact" : "Enchantment") with { Supertypes = kind == "Legendary" ? ["Legendary"] : [], Subtypes = kind == "Saga" ? ["Saga"] : [] });
        var it = Play(game, "Urza's Tome", "{2}");
        Top(game, "Shock");
        Pay(game, it, "{3}{T}");
        Assert.Equal((spared ? Zone.Exile : Zone.Graveyard, spared ? Zone.Hand : Zone.Graveyard, true), (In(game, card), In(game, junk), HandOf(game).Contains("Shock")));
    }

    [Fact]
    public void Nivix_offers_the_top_card_until_your_next_turn_if_instant_or_sorcery()
    {
        var game = Start(new Do("P1"));
        var it = PlayLand(game, "Nivix, Aerie of the Firemind");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        ObjectId[] cards = [Top(game, Creature("Ox", cost: "{1}") with { Keywords = ["Flash"] }), Top(game, "Lightning Bolt"), Top(game, "Shock")];
        Pay(game, it, "{2}{U}{R}{T}", "exile");
        for (var i = 0; i < 2; i++)
        {
            game.Emit(new Untapped(it));
            Act(game, it, "{2}{U}{R}", "exile");
        }
        Assert.Equal("Exile,Exile,Exile", Zones(game, cards));
        Assert.False(For(game, cards[2], ""));
        As(game, cards[2], "{R}");
        Turn(game, P1);
        Assert.Equal((false, true), (For(game, cards[0], "{1}"), For(game, cards[1], "{R}")));
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0);
        Assert.False(For(game, cards[1], "{R}"));
    }

    [Fact]
    public void Mizzium_Transreliquat_copies_for_the_turn_or_for_good_keeping_its_ability()
    {
        var game = Start(new Do("Bonesplitter"));
        Put(game, "Bonesplitter", P1);
        var it = Play(game, "Mizzium Transreliquat", "{3}");
        string Called() => Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name;
        Pay(game, it, "{3}", "until end of turn");
        Assert.Equal(("Bonesplitter", false, true), (Called(), Offered(game, it, "{1}{U}{R}", "copy"), Abilities(game, it).Count == 0));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Mizzium Transreliquat", Called());
        Pay(game, it, "{1}{U}{R}", "except");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Bonesplitter", Called());
        var mine = Mine(game);
        Wants(game, "Mine");
        Pay(game, it, "{1}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Assert.False(Offered(game, it, "{3}", "until end of turn"));
        Wants(game, "Icy Manipulator");
        Put(game, "Icy Manipulator", P1);
        Pay(game, it, "{1}{U}{R}", "copy");
        Assert.Equal("Icy Manipulator", Called());
        Assert.True(Offered(game, it, "{1}{U}{R}", "copy"));
    }

    [Fact]
    public void Duskmantle_Guildmage_bleeds_an_opponent_for_every_card_gone_to_their_graveyard()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Duskmantle Guildmage", "{U}{B}");
        Pay(game, it, "{2}{U}{B}", "mills two");
        Assert.Equal((38, "20:20"), (Library(game, P1), Lives(game)));
        Pay(game, it, "{1}{U}{B}", "whenever");
        Pay(game, it, "{2}{U}{B}", "mills two");
        Assert.Equal((36, "20:18"), (Library(game, P1), Lives(game)));
        Dies(game, Foe(game));
        game.MoveToZone(Held(game, Trick(), P1), Zone.Graveyard);
        Settle(game);
        Assert.Equal("20:16", Lives(game));
        Dies(game, Mine(game));
        Dies(game, Token(game, P1));
        Assert.Equal("20:16", Lives(game));
        Act(game, it, "{1}{U}{B}", "whenever");
        Dies(game, Foe(game));
        Assert.Equal("20:14", Lives(game));
        Turn(game, P1);
        Dies(game, Foe(game));
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Vizkopa_Guildmage_turns_life_gained_into_life_lost()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Vizkopa Guildmage", "{W}{B}");
        var mine = Mine(game);
        Pay(game, it, "{1}{W}{B}", "lifelink");
        Assert.True(Has(game, mine, "Lifelink"));
        Gain(game, 1);
        Assert.Equal("21:20", Lives(game));
        Pay(game, it, "{1}{W}{B}", "whenever");
        Hit(game, mine, P1, 2);
        Assert.Equal("23:16", Lives(game));
        Gain(game, 3, P1);
        Assert.Equal("23:19", Lives(game));
        Act(game, it, "{1}{W}{B}", "whenever");
        Gain(game, 3);
        Assert.Equal("26:13", Lives(game));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Lifelink"));
        Gain(game, 3);
        Assert.Equal("29:13", Lives(game));
    }

    [Theory]
    [InlineData(true, false, "Graveyard")]
    [InlineData(true, true, "Graveyard")]
    [InlineData(false, false, "Battlefield")]
    public void Bone_Shamans_victims_cannot_regenerate(bool used, bool after, string zone)
    {
        var game = Start();
        var it = Play(game, "Bone Shaman", "{2}{R}{R}");
        var (foe, spared) = (Put(game, "Uthden Troll", P1), Put(game, "Uthden Troll", P1));
        foreach (var x in new[] { foe, spared }) Count(game, x, "+1/+1", 3);
        if (used && !after) Pay(game, it, "{B}");
        Hit(game, it, foe, 1);
        if (after) Act(game, it, "{B}");
        Act(game, foe, "{R}", by: P1);
        Act(game, spared, "{R}", by: P1);
        Smash(game, foe, spared);
        Assert.Equal(zone + ",Battlefield", Zones(game, foe, spared));
    }

    [Fact]
    public void Rix_Maadi_Guildmage_punishes_blockers_and_the_wounded()
    {
        var game = Start(new Do("Foe|P1"));
        var it = Play(game, "Rix Maadi Guildmage", "{B}{R}");
        var (mine, foe, idle) = (Mine(game, 2, 9), Foe(game, 3, 3), Foe(game, name: "Idle"));
        Assert.False(Offered(game, it, "{B}{R}"));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Pay(game, it, "{B}{R}", "blocking");
        Assert.Equal(("2/2", "2/2", "2/9"), (PT(game, foe), PT(game, idle), PT(game, mine)));
        Assert.False(Offered(game, it, "{B}{R}", "lost life"));
        Lose(game, 1, P1);
        Pay(game, it, "{B}{R}", "lost life");
        Assert.Equal("20:18", Lives(game));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
        Assert.False(Offered(game, it, "{B}{R}", "lost life"));
    }

    [Fact]
    public void Horde_of_Notions_plays_an_elemental_from_your_graveyard_for_nothing()
    {
        var game = Start(new Do("Mulldrifter"));
        var it = Play(game, "Horde of Notions", "{W}{U}{B}{R}{G}");
        Assert.Equal("5/5 Haste,Trample,Vigilance", Is(game, it));
        Grave(game, Bear);
        Grave(game, "Mulldrifter", P1);
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}"));
        var card = Grave(game, "Mulldrifter");
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal((Zone.Battlefield, 2, 2), (In(game, card), Hand(game), game.P0().SpellsCastThisTurn));
    }

    [Fact]
    public void Horde_of_Notions_leaves_it_if_you_like()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Horde of Notions");
        var card = Grave(game, "Mulldrifter");
        Act(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Fact]
    public void Glarecaster_turns_one_moment_of_damage_to_it_and_you_elsewhere()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Glarecaster", "{4}{W}{W}");
        Assert.Equal("3/3 Flying", Is(game, it));
        var (foe, other) = (Foe(game, 2, 4), Foe(game, 1, 1, "Other"));
        Turn(game, P1);
        Pay(game, it, "{5}{W}");
        Declare(game, foe, other);
        Blocks(game, (it, foe));
        Strike(game);
        Assert.Equal(("20:17", 0), (Lives(game), Damage(game, it)));
        Hit(game, foe, P0, 1);
        Assert.Equal("19:17", Lives(game));
        Pay(game, it, "{5}{W}");
        Hit(game, foe, Mine(game, 1, 9), 1);
        Hit(game, foe, it, 2);
        Assert.Equal(("19:15", 0), (Lives(game), Damage(game, it)));
        Pay(game, it, "{5}{W}");
        Turn(game, P0);
        Hit(game, foe, P0, 1);
        Assert.Equal("18:15", Lives(game));
    }

    [Fact]
    public void Generals_Regalia_sends_one_blow_to_your_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "General's Regalia", "{3}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{3}"));
        var (mine, other) = (Mine(game, 1, 9), Foe(game, name: "Other"));
        Pay(game, it, "{3}");
        Hit(game, other, P0, 1);
        Assert.Equal((19, 0), (Life(game), Damage(game, mine)));
        Hit(game, foe, P0, 3);
        Assert.Equal((19, 3), (Life(game), Damage(game, mine)));
        Hit(game, foe, P0, 3);
        Assert.Equal((16, 3), (Life(game), Damage(game, mine)));
        Assert.DoesNotContain(Offers(game), x => x.StartsWith("Foe,Mine") && x.Contains("P0") && x.Contains("Regalia"));
    }

    [Fact]
    public void Aegis_of_Honor_turns_one_instant_or_sorcery_on_its_caster()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Aegis of Honor", "{W}");
        var foe = Foe(game);
        Pay(game, it, "{1}");
        Hit(game, foe, P0, 1);
        Assert.Equal("19:20", Lives(game));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal("19:17", Lives(game));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal("16:17", Lives(game));
        Act(game, it, "{1}");
        Turn(game, P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal("13:17", Lives(game));
    }

    [Fact]
    public void Jade_Monolith_takes_a_creatures_blow_upon_you()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Jade Monolith", "{4}");
        var (mine, foe, other) = (Mine(game, 1, 9), Foe(game), Foe(game, name: "Other"));
        Aim(game, "Mine", "Foe");
        Pay(game, it, "{1}");
        Hit(game, other, mine, 1);
        Assert.Equal((20, 1), (Life(game), Damage(game, mine)));
        Hit(game, foe, mine, 3);
        Assert.Equal((17, 1), (Life(game), Damage(game, mine)));
        Hit(game, foe, mine, 3);
        Assert.Equal((17, 4), (Life(game), Damage(game, mine)));
    }

    [Fact]
    public void Words_of_Wind_lift_a_permanent_of_each_player_instead_of_a_draw()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var it = Play(game, "Words of Wind", "{2}{U}");
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other"), Foe(game, name: "Rest")];
        Pay(game, it, "{1}");
        Draws(game, 1, P1);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Draws(game, 2);
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", 39, 2, 2), (Zones(game, all), Library(game), Hand(game), Hand(game, P1)));
        Act(game, it, "{1}");
        Turn(game, P1);
        Draws(game, 1);
        Assert.Equal((38, "Battlefield,Battlefield"), (Library(game), Zones(game, all[2], all[3])));
    }

    [Theory]
    [InlineData(13, 20)]
    [InlineData(14, 0)]
    [InlineData(12, 0)]
    public void Inferno_of_the_Star_Mounts_erupts_at_exactly_twenty(int counters, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 30);
        var it = Play(game, "Inferno of the Star Mounts", "{4}{R}{R}", settle: false);
        AimOf(game, P1, "Inferno of the Star Mounts");
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, "6/6 Flying,Haste"), (In(game, it), Is(game, it)));
        Count(game, it, "+1/+1", counters);
        Pay(game, it, "{R}");
        Assert.Equal(($"{7 + counters}/{6 + counters}", damage), (PT(game, it), Damage(game, foe)));
        Turn(game, P1);
        Assert.Equal($"{6 + counters}/{6 + counters}", PT(game, it));
        Count(game, it, "+1/+1", 14 - counters);
        Assert.Equal((20, 0), (Now(game, it).Power, Damage(game, foe)));
    }

    [Fact]
    public void Repeat_Offender_is_suspected_then_grows()
    {
        var game = Start();
        var it = Play(game, "Repeat Offender", "{1}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal(("2/1 Menace", 0), (Is(game, it), Counters(game, it)));
        Pay(game, it, "{2}{B}");
        Assert.Equal(("3/2 Menace", 1), (Is(game, it), Counters(game, it)));
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
    }

    [Fact]
    public void Powerful_Broker_adds_one_of_each_counter_to_a_permanent_or_player()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 1);
        var it = Play(game, "Powerful Broker", "{2}{G}");
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((3, 2, 0), (Counters(game, foe), Counters(game, foe, "charge"), Counters(game, foe, "time")));
        game.Emit(new EnergyChanged(P0, 2));
        game.Emit(new PlayerCountersChanged(P0, "experience", 1));
        game.Emit(new Untapped(it));
        Wants(game, "P0");
        Pay(game, it, "{T}");
        Assert.Equal((3, 2, 0), (game.P0().Energy, game.P0().CountersOf("experience"), game.P0().Poison));
    }

    [Fact]
    public void The_Grey_Havens_remember_the_colors_of_fallen_legends()
    {
        var game = Start();
        var it = PlayLand(game, "The Grey Havens");
        Assert.Equal("1", Scried(game));
        Assert.Equal("C", TapsFor(game, it));
        Grave(game, Creature("Ox", cost: "{U}"));
        Grave(game, Legend("Theirs", "{B}"), P1);
        Grave(game, Thing("Rite", "{R}", "Enchantment") with { Supertypes = ["Legendary"] });
        Grave(game, Legend("Hero", "{W}{G}"));
        Assert.Equal("CGW", TapsFor(game, it));
        Assert.Equal("G", Makes(game, it, Color.Green));
    }

    [Fact]
    public void Xenic_Poltergeist_wakes_an_artifact_until_your_next_upkeep()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Xenic Poltergeist", "{1}{B}{B}");
        Come(game, Golem());
        Assert.False(Offered(game, it));
        var stone = Put(game, Thing("Stone", "{4}", "Artifact"), P1);
        Pay(game, it, "{T}");
        Assert.Equal("4/4 Colorless Artifact Creature", Looks(game, stone));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal("4/4", PT(game, stone));
        Turn(game, P0, Step.Untap);
        Assert.Equal("4/4", PT(game, stone));
        Go(game, Step.Upkeep);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
        var free = Put(game, Thing("Stone", "", "Artifact"), P0);
        Dies(game, stone);
        Act(game, it, "");
        Assert.Equal(Zone.Graveyard, In(game, free));
    }

    [Fact]
    public void Tariel_raises_a_random_creature_of_an_opponent()
    {
        var game = Start();
        var it = Play(game, "Tariel, Reckoner of Souls", "{4}{R}{W}{B}");
        Assert.Equal("4/7 Flying,Vigilance", Is(game, it));
        Grave(game, Creature("Mine"));
        Grave(game, Trick(), P1);
        ObjectId[] two = [Grave(game, Creature("A"), P1), Grave(game, Creature("B"), P1)];
        Pay(game, it, "{T}");
        var up = Assert.Single(two, x => In(game, x) == Zone.Battlefield);
        Assert.Equal((P0, 2, 1), (Whose(game, up), game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count));
        Assert.DoesNotContain(Of(game).Asked.OfType<ChooseTargets>(), x => x.Candidates.Any(y => y.IsObject));
    }

    [Theory]
    [InlineData("reach", "Reach")]
    [InlineData("menace", "Menace")]
    [InlineData("trample", "Trample")]
    [InlineData("haste", "Haste")]
    public void Owen_Grady_trains_a_dinosaur_and_calls_Blue(string word, string keyword)
    {
        var game = Start(new Do("P0|Blue, Loyal Raptor|Foe", says: word));
        var blue = Top(game, "Blue, Loyal Raptor");
        var it = Play(game, "Owen Grady, Raptor Trainer", "{1}{R}{G}");
        Assert.Equal((Zone.Hand, true), (In(game, blue), Shuffled(game)));
        Mine(game);
        Assert.False(Offered(game, it));
        var foe = Foe(game, type: "Dinosaur");
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((1, keyword), (Counters(game, foe, word), All(game, foe, "Reach", "Menace", "Trample", "Haste")));
    }

    [Theory]
    [InlineData("P0", "{1}", 2)]
    [InlineData("Mine", "{G}{W}", 1)]
    [InlineData("Mine", "{W}", 2)]
    public void Elvish_Healer_heals_a_green_creature_twice_as_well(string target, string cost, int through)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Elvish Healer", "{2}{W}");
        var (mine, foe) = (Mine(game, 2, 9, cost: cost), Foe(game));
        Pay(game, it, "{T}");
        for (var i = 0; i < 3; i++)
            if (target == "P0") Hit(game, foe, P0, 1);
            else Hit(game, foe, mine, 1);
        Assert.Equal(through, target == "P0" ? 20 - Life(game) : Damage(game, mine));
    }

    [Theory]
    [InlineData(true, "P1")]
    [InlineData(false, "P1")]
    [InlineData(true, "P0")]
    public void Guiding_Spirit_lifts_a_creature_from_the_top_of_a_graveyard(bool top, string who)
    {
        var game = Start(new Do(who));
        var of = who == "P0" ? P0 : P1;
        var it = Play(game, "Guiding Spirit", "{1}{W}{U}");
        Assert.Equal("1/2 Flying", Is(game, it));
        if (top) Grave(game, Trick(), of);
        var ox = Grave(game, Creature("Ox"), of);
        if (!top) Grave(game, Trick(), of);
        Pay(game, it, "{T}");
        Assert.Equal(top ? ("Ox", 1) : ("", 2), (TopOf(game, 1, of) is "Ox" ? "Ox" : "", game.State.Player(of).Graveyard.Count));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}{2}", 5)]
    [InlineData("{W}{W}{U}{4}", 2)]
    public void Solarion_doubles_its_counters(string mana, int counters)
    {
        var game = Start();
        var it = As(game, "Solarion", mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((counters, $"{counters}/{counters}"), (Counters(game, it), PT(game, it)));
        Count(game, it, "+1/+1", 1);
        Count(game, it, "charge", 1);
        Pay(game, it, "{T}");
        Assert.Equal((2 * counters + 2, 1), (Counters(game, it), Counters(game, it, "charge")));
    }

    [Fact]
    public void Faeburrow_Elder_counts_and_taps_for_your_colors()
    {
        var game = Start();
        var it = Play(game, "Faeburrow Elder", "{1}{G}{W}");
        Assert.Equal("2/2 Vigilance", Is(game, it));
        Foe(game, cost: "{B}");
        Put(game, "Mountain");
        Assert.Equal("WG", Makes(game, it));
        game.Emit(new Untapped(it));
        Charm(game, cost: "{1}{U}{G}");
        Assert.Equal(("3/3", "WUG"), (PT(game, it), Makes(game, it)));
    }

    [Fact]
    public void Hivis_holds_a_dragon_while_tapped()
    {
        var game = Start(new Do("Shivan Dragon", no: "Untap"));
        var it = Play(game, "Hivis of the Scale", "{3}{R}{R}");
        Foe(game);
        var dragon = Put(game, "Shivan Dragon", P1);
        Pay(game, it, "{T}");
        Assert.Equal(P0, Whose(game, dragon));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, P0), (Tapped(game, it), Whose(game, dragon)));
        Wants(game, "Shivan Dragon");
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Settle(game);
        Assert.Equal((false, P1), (Tapped(game, it), Whose(game, dragon)));
        Act(game, it, "");
        Assert.Equal(P0, Whose(game, dragon));
        Taken(game, it, P1);
        Assert.Equal(P1, Whose(game, dragon));
    }

    [Fact]
    public void Quarum_Trench_Gnomes_drain_the_white_out_of_a_plains_for_good()
    {
        var game = Start(new Do("Savannah"));
        var (savannah, plains) = (Put(game, "Savannah", P1), Put(game, "Plains", P1));
        Put(game, "Forest", P1);
        var it = Play(game, "Quarum Trench Gnomes", "{3}{R}");
        Pay(game, it, "{T}");
        Assert.Equal("Plains,Savannah:1", Asked(game));
        Assert.Equal(("CG", "W"), (TapsFor(game, savannah), TapsFor(game, plains)));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("CG", TapsFor(game, savannah));
    }

    [Fact]
    public void The_Face_of_Boe_casts_a_spell_for_its_suspend_cost()
    {
        var game = Start(new Do("Greater Gargadon"));
        var it = Play(game, "The Face of Boe", "{1}{U}{R}{W}");
        Assert.Equal("0/4", PT(game, it));
        ObjectId[] held = [Held(game, "Greater Gargadon"), Held(game, Creature("Ox", cost: "{R}"))];
        OnlyAsASorcery(game, it, "");
        Act(game, it, "{R}", left: 1);
        Assert.Equal(("Battlefield,Hand", 0, "9/7"), (Zones(game, held), game.P0().Pool.Total, Is(game, held[0])));
    }

    [Fact]
    public void The_Face_of_Boe_needs_the_suspend_cost()
    {
        var game = Start(new Do("Greater Gargadon"));
        var it = Put(game, "The Face of Boe");
        var card = Held(game, "Greater Gargadon");
        Act(game, it, "{G}", left: 1);
        Assert.Equal(Zone.Hand, In(game, card));
    }

    [Fact]
    public void Beacon_of_Destiny_steps_in_for_you_once()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Beacon of Destiny", "{1}{W}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Pay(game, it, "{T}");
        Hit(game, other, P0, 1);
        Assert.Equal((19, 0), (Life(game), Damage(game, it)));
        Hit(game, foe, P0, 2);
        Assert.Equal((19, 2), (Life(game), Damage(game, it)));
        Hit(game, foe, P0, 2);
        Assert.Equal((17, 2), (Life(game), Damage(game, it)));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(1, 0)]
    public void Brass_Infiniscope_draws_and_gains_half_of_X(int x, int gained)
    {
        var game = Start(new Do("P1", number: x));
        var it = Play(game, "Brass Infiniscope", "{4}");
        Assert.Equal("CC", Makes(game, it));
        As(game, "Shock", "{R}");
        Assert.Equal((0, "20:18"), (Hand(game), Lives(game)));
        As(game, "Blaze", $"{{{x}}}{{R}}");
        Assert.Equal((1, $"{20 + gained}:{18 - x}"), (Hand(game), Lives(game)));
        As(game, "Blaze", $"{{{x}}}{{R}}");
        Assert.Equal((1, 20 + gained), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("{5}{G}", 1)]
    [InlineData("{4}{G}", 0)]
    public void Gilanra_draws_when_her_mana_pays_for_something_large(string cost, int drawn)
    {
        var game = Start();
        var it = Play(game, "Gilanra, Caller of Wirewood", "{2}{G}");
        Assert.True(Has(game, it, "Partner"));
        var (first, second) = (Held(game, Creature("Ox", cost: cost)), Creature("Yak", cost: "{5}{G}"));
        Assert.Equal("G", Makes(game, it)?.Trim('C'));
        game.Emit(new ManaAdded(P0, null, cost == "{5}{G}" ? 5 : 4));
        Assert.True(Open(game, first));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == first), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
        As(game, second, "{5}{G}");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Undiscovered_Paradise_slips_away_in_your_next_untap_step_once_used(bool used)
    {
        var game = Start();
        var it = PlayLand(game, "Undiscovered Paradise");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        if (used) Assert.Equal("R", Makes(game, it, Color.Red));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Untap);
        Assert.Equal(used ? Zone.Hand : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Delighted_Halfling_makes_a_legend_that_cannot_be_countered()
    {
        var game = Start(second: new Do("Hero"));
        var it = Play(game, "Delighted Halfling", "{G}");
        Assert.Contains("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var (hero, ox) = (Held(game, Legend("Hero", "{U}")), Held(game, Creature("Ox", cost: "{U}")));
        Words(game, P0, "Blue");
        Makes(game, it, Color.Blue);
        Assert.Equal((true, false), (Open(game, hero), Open(game, ox)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == hero), P0);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Battlefield, In(game, hero));
        var other = As(game, Legend("Hero", "{U}"), "{U}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Fact]
    public void Gem_Bazaar_gives_the_color_last_chosen_and_then_another_at_random()
    {
        var game = Start();
        var it = PlayLand(game, "Gem Bazaar");
        HashSet<string> seen = [];
        for (var i = 0; i < 12; i++)
        {
            game.Emit(new Untapped(it));
            var next = ManaCost.Symbol(Colors.OfName(game.State.Object(it).Chosen("Color")).Value);
            Assert.Equal(next, Makes(game, it));
            seen.Add(next);
        }
        Assert.True(seen.Count > 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gomazoa_drags_what_it_blocks_into_the_library(bool blocks)
    {
        var game = Start();
        var it = Play(game, "Gomazoa", "{2}{U}");
        Assert.Equal("0/3 Defender,Flying", Is(game, it));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        if (blocks) Assert.Equal("Gomazoa", Blocks(game, (it, foe)));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Library, blocks ? Zone.Library : Zone.Battlefield, Zone.Battlefield), (In(game, it), In(game, foe), In(game, other)));
        Assert.Equal((true, blocks), (Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Samite_Elder_guards_your_creatures_from_the_colors_of_a_permanent()
    {
        var game = Start(new Do("Charm"), new Do("P0"));
        var it = Play(game, "Samite Elder", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game, cost: "{G}"));
        Charm(game, P1);
        var charm = Charm(game, cost: "{R}{G}");
        Pay(game, it, "{T}");
        Assert.DoesNotContain("Foe", Asked(game));
        Dies(game, charm);
        Mine(game, name: "Late");
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,Late,P0,P1:1", Asked(game, P1));
        Hit(game, foe, mine, 1);
        Assert.Equal(0, Damage(game, mine));
        Hit(game, Foe(game, name: "Blue", cost: "{U}"), mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Contains("Mine", Asked(game, P1));
    }

    [Fact]
    public void Astral_Cornucopia_pours_one_color_for_each_counter()
    {
        var game = Start(new Do(number: 2));
        var it = As(game, "Astral Cornucopia", "{6}");
        Assert.Equal(2, Counters(game, it, "charge"));
        Words(game, P0, "Blue");
        Assert.Equal("UU", Makes(game, it));
    }

    [Theory]
    [InlineData("Shock", true, true)]
    [InlineData("Shock", false, false)]
    [InlineData("Forest", true, false)]
    public void Wand_of_Denial_buries_a_nonland_card_for_two_life(string card, bool yes, bool buried)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Wand of Denial", "{2}");
        var top = Top(game, card, P1);
        Pay(game, it, "{T}");
        Assert.Equal((buried ? Zone.Graveyard : Zone.Library, buried ? "18:20" : "20:20"), (In(game, top), Lives(game)));
        if (!buried) Assert.Equal(card, TopOf(game, 1, P1));
    }

    [Fact]
    public void Kiki_Jiki_mirrors_a_creature_until_the_end_step()
    {
        var game = Start(new Do("Elvish Visionary"));
        var it = Play(game, "Kiki-Jiki, Mirror Breaker", "{2}{R}{R}{R}");
        Assert.Equal("2/2 Haste", Is(game, it));
        Foe(game);
        Assert.False(Offered(game, it));
        var mine = Enter(game, "Elvish Visionary");
        Count(game, mine, "+1/+1", 1);
        Mine(game);
        Pay(game, it, "{T}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Elvish Visionary", "1/1 Haste", 1, "Elvish Visionary,Mine:1"), (token.Card.Name, Is(game, token.Id), Hand(game) - 1, Asked(game)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, mine));
        Assert.Contains(game.Log, x => x is Sacrificed);
    }

    [Theory]
    [InlineData("Mogg Cannon", "{2}", "", "Graveyard")]
    [InlineData("Mogg Cannon", "{2}", "Indestructible", "Battlefield")]
    [InlineData("Lowland Oaf", "{3}{R}", "Indestructible", "Graveyard")]
    public void Mogg_Cannon_destroys_and_Lowland_Oaf_sacrifices_what_it_threw(string name, string cost, string keywords, string zone)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, name, cost);
        Foe(game, type: "Goblin");
        var mine = Mine(game, type: "Goblin", keywords: keywords);
        Mine(game, name: "Other");
        Pay(game, it, "{T}");
        Assert.Equal(("3/2", true, name == "Mogg Cannon" ? "Mine,Other:1" : "Mine:1"), (PT(game, mine), Has(game, mine, "Flying"), Asked(game)));
        Go(game, Step.End);
        Assert.Equal(zone, Zones(game, mine));
    }

    [Theory]
    [InlineData("Foe", "P1")]
    [InlineData("Mine", "P0")]
    public void Starke_of_Rath_goes_over_to_his_victims_side(string target, string side)
    {
        var game = Start(new Do(target));
        ObjectId[] all = [Foe(game), Mine(game)];
        Stone(game, P1);
        Charm(game, P1);
        var it = Play(game, "Starke of Rath", "{1}{R}{R}");
        Pay(game, it, "{T}");
        Assert.Equal((target == "Foe" ? "Graveyard,Battlefield" : "Battlefield,Graveyard", side, "Foe,Mine,Starke of Rath,Stone:1"), (Zones(game, all), Whose(game, it) == P0 ? "P0" : "P1", Asked(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(side, Whose(game, it) == P0 ? "P0" : "P1");
    }

    [Fact]
    public void Idol_of_Oblivion_draws_after_a_token_and_wakes_an_eldrazi()
    {
        var game = Start();
        Put(game, "Cryptbreaker");
        var maker = game.State.Battlefield.Single().Id;
        var it = Play(game, "Idol of Oblivion", "{2}");
        Assert.False(Offered(game, it, "", "draw"));
        Junk(game);
        Act(game, maker, "{1}{B}", "discard");
        Dies(game, Tokens(game)[0].Id);
        Pay(game, it, "{T}", "draw");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "", "draw"));
        Pay(game, it, "{8}{T}", "create");
        Assert.Equal((Zone.Graveyard, "10/10 Colorless Creature Eldrazi"), (In(game, it), Made(game)));
    }

    [Fact]
    public void Bonecache_Overseer_draws_once_three_cards_have_left_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Bonecache Overseer", "{B}");
        var cards = new[] { "A", "B", "C" }.Select(x => Grave(game, Trick(name: x))).ToArray();
        var theirs = Grave(game, Trick(), P1);
        game.MoveToZone(cards[0], Zone.Exile);
        game.MoveToZone(cards[1], Zone.Hand);
        game.MoveToZone(theirs, Zone.Exile, P1);
        Assert.False(Offered(game, it));
        game.MoveToZone(cards[1], Zone.Graveyard);
        game.MoveToZone(cards[1], Zone.Exile);
        Pay(game, it, "{T}");
        Assert.Equal(("19:20", 1), (Lives(game), Hand(game)));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bonecache_Overseer_draws_after_a_food_was_sacrificed(bool food)
    {
        var game = Start();
        var it = Put(game, "Bonecache Overseer");
        var meal = food ? Put(game, "Tough Cookie") : Stone(game);
        game.Sacrifice(P0, meal);
        Settle(game);
        Assert.Equal(food, Offered(game, it));
    }

    [Fact]
    public void Tolaria_breaks_up_bands_in_an_upkeep()
    {
        var game = Start(new Do("Benalish Hero"));
        var it = PlayLand(game, "Tolaria");
        Assert.Equal("U", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var hero = Put(game, "Benalish Hero", P1);
        Assert.False(Offered(game, it));
        Turn(game, P1, Step.Upkeep);
        Pay(game, it, "{T}");
        Assert.Equal("1/1", Is(game, hero));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1/1 Banding", Is(game, hero));
        Put(game, "Cathedral of Serra");
        var legend = Mine(game, name: "Legend");
        game.MoveToZone(legend, Zone.Exile);
        var white = Put(game, Legend("White"), P0);
        Assert.Contains("BandsWithOther", Kw(game, white));
        Wants(game, "White");
        game.Emit(new Untapped(it));
        Act(game, it, "");
        Assert.Equal("2/2", Is(game, white));
    }

    [Fact]
    public void Kaerveks_Spite_costs_you_everything()
    {
        var game = Start(new Do("P1"));
        ObjectId[] mine = [Mine(game), Put(game, "Forest"), Stone(game), Junk(game)];
        Tire(game, mine[1]);
        ObjectId[] theirs = [Foe(game), Junk(game, P1)];
        var it = As(game, "Kaervek's Spite", "{B}{B}{B}", settle: false);
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Graveyard", "Battlefield,Hand", Zone.Stack), (Zones(game, mine), Zones(game, theirs), In(game, it)));
        Settle(game);
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Warden_of_the_Wall_stands_guard_in_their_turn()
    {
        var game = Start();
        var it = Play(game, "Warden of the Wall", "{3}");
        Assert.Equal((true, "Colorless Artifact"), (Tapped(game, it), Looks(game, it)));
        Assert.Equal("C", TapsFor(game, it));
        Turn(game, P1);
        Assert.Equal(("2/3 Colorless Artifact Creature Gargoyle", true), (Looks(game, it), Has(game, it, "Flying")));
        var foe = Foe(game, 1, 1, keywords: "Flying");
        game.Emit(new Untapped(it));
        Declare(game, foe);
        Assert.Equal("Warden of the Wall", Blocks(game, (it, foe)));
        Strike(game);
        Assert.Equal("C", TapsFor(game, it));
        Turn(game, P0);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Gate_Smasher_needs_a_creature_of_toughness_four(int toughness, bool held)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, toughness);
        var it = Play(game, "Gate Smasher", "{3}");
        Pay(game, it, "{3}");
        Assert.Equal((held ? mine : (ObjectId?)null, held ? "5/4 Trample" : "2/3"), (game.State.Object(it).AttachedTo, Is(game, mine)));
        if (!held) return;
        Count(game, mine, "-1/-1", 1);
        Assert.Equal((Zone.Battlefield, null, "1/3"), (In(game, it), game.State.Object(it).AttachedTo, Is(game, mine)));
    }

    [Fact]
    public void Weathered_Runestone_shuts_graveyards_and_libraries_for_all_but_lands()
    {
        var game = Start(new Do("Dead|Cage"));
        var (dead, twice) = (Grave(game, Creature("Dead")), Grave(game, "Think Twice"));
        Assert.True(CanCast(game, twice));
        var it = Play(game, "Weathered Runestone", "{2}");
        Assert.False(CanCast(game, twice));
        Cast(game, "Reanimate");
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Cast(game, "Rampant Growth");
        Assert.Equal(1, On(game, "Forest"));
        var ox = As(game, Creature("Ox", cost: "{1}"), "{1}");
        Assert.Equal(Zone.Battlefield, In(game, ox));
        var wurm = Top(game, Creature("Wurm", cost: "{G}"));
        var magus = Put(game, "Magus of the Order");
        Wants(game, "Ox|Mine|Wurm");
        Mine(game);
        Act(game, magus, "{G}");
        Assert.Equal(Zone.Library, In(game, wurm));
        Dies(game, it);
        Cast(game, "Reanimate");
        Assert.Equal(1, On(game, "Dead") + On(game, "Mine") + On(game, "Magus of the Order"));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Walking_Dream_sleeps_while_an_opponent_has_two_creatures(int foes, bool sleeps)
    {
        var game = Start();
        var it = Play(game, "Walking Dream", "{3}{U}");
        Mine(game);
        Mine(game);
        for (var i = 0; i < foes; i++) Foe(game);
        var foe = game.State.Battlefield.First(x => x.Controller == P1).Id;
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal(sleeps, Tapped(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Library_of_Leng_lets_you_keep_what_an_effect_discards_on_your_library(bool yes)
    {
        var game = Start(new Do("A|B", yes: yes), new Do("P0"));
        var it = Play(game, "Library of Leng", "{1}");
        ObjectId[] cards = [Junk(game, name: "A"), Junk(game, name: "B")];
        Turn(game, P1);
        Cast(game, "Mind Rot", P1);
        Turn(game, P0);
        Assert.Equal(yes ? "Library,Library" : "Graveyard,Graveyard", Zones(game, cards));
        if (yes) Assert.Equal("A,B", string.Join(",", TopOf(game, 2).Split(',').Order()));
        ObjectId[] theirs = [Junk(game, P1), Junk(game, P1)];
        Aim(game, "P1");
        Cast(game, "Mind Rot");
        Assert.Equal("Graveyard,Graveyard", Zones(game, theirs));
        var goat = Put(game, "Possessed Goat");
        var paid = Junk(game);
        Act(game, goat, "{3}");
        Assert.Equal(Zone.Graveyard, In(game, paid));
        for (var i = 0; i < 9; i++) Junk(game);
        Turn(game, P1);
        Assert.Equal((9, Zone.Battlefield), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Force_of_Virtue_is_free_for_a_white_card_out_of_your_turn()
    {
        var game = Start(new Do("White"));
        var it = Held(game, "Force of Virtue");
        var (white, red) = (Held(game, Trick("{W}", name: "White")), Held(game, Trick("{R}", name: "Red")));
        Assert.False(For(game, it, ""));
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        game.MoveToZone(white, Zone.Library);
        Assert.False(For(game, it, ""));
        game.MoveToZone(white, Zone.Hand);
        As(game, it, "");
        Assert.Equal(("Battlefield,Exile,Hand", "3/3", "2/2"), (Zones(game, it, white, red), PT(game, mine), PT(game, foe)));
        var paid = As(game, "Force of Virtue", "{2}{W}{W}");
        Assert.Equal((Zone.Battlefield, "4/4"), (In(game, paid), PT(game, mine)));
    }

    [Fact]
    public void Heroic_Defiance_stands_out_from_the_most_common_color()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: "{R}");
        Play(game, "Heroic Defiance", "{1}{W}");
        Assert.Equal("2/2", PT(game, mine));
        Charm(game, P1);
        Assert.Equal("5/5", PT(game, mine));
        Foe(game, cost: "{R}");
        Assert.Equal("2/2", PT(game, mine));
        Foe(game, cost: "{R}");
        Assert.Equal("2/2", PT(game, mine));
        for (var i = 0; i < 4; i++) Stone(game);
        Foe(game, cost: "{U}");
        for (var i = 0; i < 3; i++) Foe(game, cost: "{U}");
        Assert.Equal("5/5", PT(game, mine));
    }

    [Fact]
    public void Frenzied_Baloth_and_your_creature_spells_resolve_and_no_fog_stops_it()
    {
        var game = Start(second: new Do("Frenzied Baloth|Ox"));
        var it = Play(game, "Frenzied Baloth", "{G}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal("3/2 Haste,Trample", Is(game, it));
        var ox = As(game, Creature("Ox", cost: "{1}"), "{1}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Battlefield, In(game, ox));
        AimOf(game, P1, "Trick");
        var trick = Spell(game, "{1}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Contains(game.Log, x => x.ToString().Contains("Countered"));
        Cast(game, "Fog", P1);
        var foe = Foe(game, 0, 9);
        Declare(game, it, ox);
        Blocks(game, (foe, ox));
        Strike(game);
        Assert.Equal(("20:17", 2), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 15)]
    public void Battletide_Alchemist_soaks_damage_for_each_cleric(bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Battletide Alchemist", "{3}{W}{W}");
        Mine(game, type: "Cleric");
        Mine(game, type: "Cleric");
        Mine(game);
        var foe = Foe(game, type: "Cleric");
        Hit(game, foe, P0, 5);
        Assert.Equal((life, "3/4"), (Life(game), PT(game, it)));
        Hit(game, foe, P1, 5);
        Assert.Equal(life, Life(game, P1));
        Hit(game, foe, it, 2);
        Assert.Equal(2, Damage(game, it));
        Hit(game, foe, P0, 2);
        Assert.Equal(yes ? 18 : 13, Life(game));
    }

    [Fact]
    public void Runechanters_Pike_counts_your_dead_spells()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Runechanter's Pike", "{2}");
        Grave(game, Trick());
        Grave(game, Trick(), P1);
        Grave(game, Bear);
        Pay(game, it, "{2}");
        Assert.Equal("3/2 FirstStrike", Is(game, mine));
        Grave(game, Trick(type: "Instant"));
        Assert.Equal("4/2 FirstStrike", Is(game, mine));
    }

    [Theory]
    [InlineData(3, 5, 5)]
    [InlineData(4, 1, 4)]
    [InlineData(0, 0, 0)]
    public void Ambitious_Dragonborn_measures_itself_by_your_strongest(int alive, int dead, int counters)
    {
        var game = Start();
        Foe(game, 9, 9);
        if (alive > 0) Mine(game, alive, 1);
        if (dead > 0) Grave(game, Creature("Dead", dead, 1));
        Grave(game, Creature("Theirs", 8, 1), P1);
        var it = Play(game, "Ambitious Dragonborn", "{3}{G}");
        Assert.Equal((counters == 0 ? Zone.Graveyard : Zone.Battlefield, counters), (In(game, it), Counters(game, it)));
    }

    [Fact]
    public void Inferno_Project_adds_up_your_dead_spells()
    {
        var game = Start();
        Grave(game, Trick("{2}{R}"));
        Grave(game, Trick("{X}{R}", "Instant"));
        Grave(game, Creature("Ox", cost: "{5}"));
        Grave(game, Trick("{6}"), P1);
        var it = Play(game, "Inferno Project", "{6}{R}");
        Assert.Equal(("4/4 Trample", 4), (Is(game, it), Counters(game, it)));
    }

    [Fact]
    public void Aluren_frees_small_creatures_for_both_players_at_any_time()
    {
        var game = Start();
        ObjectId[] theirs = [Held(game, Creature("Small", cost: "{2}{R}"), P1), Held(game, Creature("Large", cost: "{3}{R}"), P1), Held(game, Trick("{R}", "Instant"), P1)];
        Assert.False(For(game, theirs[0], "", by: P1));
        Play(game, "Aluren", "{2}{G}{G}");
        Assert.Equal((true, false, false), (For(game, theirs[0], "", by: P1), For(game, theirs[1], "", by: P1), For(game, theirs[2], "", by: P1)));
        Assert.False(For(game, theirs[1], "{3}{R}", by: P1));
        As(game, theirs[0], "", by: P1);
        var mine = As(game, Creature("Ox", cost: "{G}{G}{G}"), "");
        Assert.Equal("Battlefield,Battlefield", Zones(game, theirs[0], mine));
    }

    [Fact]
    public void Wickerfolk_Indomitable_returns_for_two_life_and_an_offering()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Wickerfolk Indomitable", "{3}{B}");
        Assert.Equal("4/3", PT(game, it));
        Dies(game, it);
        Charm(game);
        Foe(game);
        Assert.False(For(game, it, "{3}{B}"));
        ObjectId[] food = [Mine(game), Stone(game)];
        Assert.False(For(game, it, "{3}"));
        As(game, it, "{3}{B}");
        Assert.Equal(("18:20", "Graveyard,Battlefield", Zone.Battlefield), (Lives(game), Zones(game, food), In(game, it)));
        Dies(game, it);
        As(game, it, "{3}{B}");
        Assert.Equal((Zone.Graveyard, "16:20", false), (In(game, food[1]), Lives(game), For(game, it, "{3}{B}")));
        Turn(game, P1);
        Dies(game, it);
        Mine(game);
        Assert.False(For(game, it, "{3}{B}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Multiversal_Passage_becomes_a_basic_type_for_two_life_or_tapped(bool pays)
    {
        var game = Start(new Do(says: "Island", yes: pays));
        var it = PlayLand(game, "Multiversal Passage");
        Assert.Equal((!pays, pays ? "18:20" : "20:20", "Colorless Land Island"), (Tapped(game, it), Lives(game), Looks(game, it)));
        Assert.Equal("U", TapsFor(game, it));
    }

    [Fact]
    public void Return_the_Past_gives_flashback_in_your_turn()
    {
        var game = Start(new Do("P1"));
        var (shock, rot, theirs) = (Grave(game, "Shock"), Grave(game, "Mind Rot"), Grave(game, "Shock", P1));
        Grave(game, Bear);
        Play(game, "Return the Past", "{4}{R}{R}");
        Assert.Equal((false, true, true, false), (For(game, shock, "{1}"), For(game, shock, "{R}", "with flashback"), For(game, rot, "{2}{B}"), For(game, theirs, "{R}", by: P1)));
        As(game, shock, "{R}");
        Assert.Equal((Zone.Exile, "20:18"), (In(game, shock), Lives(game)));
        var other = Grave(game, "Shock");
        Turn(game, P1);
        Assert.False(For(game, other, "{R}"));
    }

    [Theory]
    [InlineData("counter", "4/4 Hexproof,Trample")]
    [InlineData("haste", "3/3 Haste,Hexproof,Trample")]
    public void Gruul_Spellbreaker_riots_and_is_hexproof_with_you_in_your_turn(string word, string becomes)
    {
        var game = Start(new Do(says: word), new Do("Mine"));
        Mine(game, 2, 9);
        var it = Play(game, "Gruul Spellbreaker", "{1}{R}{G}");
        Assert.Equal(becomes, Is(game, it).Replace("Riot,", ""));
        Cast(game, "Shock", P1);
        Assert.Equal("Mine,P1:1", Asked(game, P1));
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal("Gruul Spellbreaker,Mine,P0,P1:1", Asked(game, P1));
    }

    [Theory]
    [InlineData("Archetype of Finality", "{4}{B}{B}", "2/3", "Deathtouch", "deathtouch", "Touch of Moonglove")]
    [InlineData("Archetype of Courage", "{1}{W}{W}", "2/2", "FirstStrike", "first strike", "Kindled Fury")]
    public void Archetypes_of_Finality_and_Courage_take_their_keyword_from_opponents(string name, string cost, string size, string keyword, string counter, string trick)
    {
        var game = Start(second: new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other", keywords: keyword));
        Count(game, other, counter, 1);
        var it = Play(game, name, cost);
        Assert.Equal(($"{size} {keyword}", $"2/2 {keyword}", "2/2"), (Is(game, it), Is(game, mine), Is(game, other)));
        Cast(game, trick, P1);
        Assert.Equal((3, false), (Now(game, foe).Power, Has(game, foe, keyword)));
        var late = Foe(game, name: "Late", keywords: keyword);
        Assert.False(Has(game, late, keyword));
        Dies(game, it);
        Assert.Equal((false, false, true, true), (Has(game, mine, keyword), Has(game, foe, keyword), Has(game, other, keyword), Has(game, late, keyword)));
        Cast(game, trick, P1);
        Assert.True(Has(game, foe, keyword));
    }

    [Fact]
    public void Hold_for_Ransom_holds_until_its_creatures_controller_pays_seven()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Hold for Ransom", "{1}{W}");
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.False(Offered(game, foe, "{7}"));
        Assert.False(Offered(game, foe, "{7}", by: P1));
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        Turn(game, P1);
        Assert.False(Offered(game, foe, "{7}"));
        Pay(game, foe, "{7}", by: P1);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), Hand(game), Hand(game, P1)));
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Fact]
    public void Earth_Rumble_Wrestlers_rumble_with_a_land_creature_or_a_fresh_land()
    {
        var game = Start();
        Put(game, "Forest");
        Turn(game, P1);
        Turn(game, P0);
        var it = As(game, "Earth Rumble Wrestlers", "{3}{R}");
        Assert.Equal("3/4 Reach", Is(game, it));
        Put(game, "Plains", P1);
        Put(game, "Dryad Arbor", P1);
        Assert.Equal("3/4 Reach", Is(game, it));
        PlayLand(game, "Forest");
        Assert.Equal("4/4 Reach,Trample", Is(game, it));
        Turn(game, P1);
        Assert.Equal("3/4 Reach", Is(game, it));
        Put(game, "Dryad Arbor");
        Turn(game, P0);
        Assert.Equal("4/4 Reach,Trample", Is(game, it));
    }

    [Fact]
    public void Shalai_shelters_all_but_herself_and_strengthens_your_creatures()
    {
        var game = Start(second: new Do("Shalai, Voice of Plenty"));
        var (mine, foe) = (Mine(game), Foe(game));
        Walker(game);
        Walker(game, owner: P1, name: "Theirs");
        var it = Play(game, "Shalai, Voice of Plenty", "{3}{W}");
        Assert.Equal("3/4 Flying", Is(game, it));
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,P1,Shalai, Voice of Plenty,Theirs:1", Asked(game, P1));
        Pay(game, it, "{4}{G}{G}");
        Assert.Equal((1, 1, 0), (Counters(game, it), Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ahn_Crop_Champion_exerts_to_untap_the_others(bool exerts)
    {
        var game = Start(new Do(yes: exerts));
        var it = Play(game, "Ahn-Crop Champion", "{2}{G}{W}");
        Assert.Equal("4/4", PT(game, it));
        var (mine, tired, foe, stone) = (Mine(game), Mine(game, name: "Tired"), Foe(game), Stone(game));
        Tire(game, tired, foe, stone);
        Declare(game, it, mine);
        Assert.Equal(exerts ? "TUUTT" : "TTTTT", Turned(game, it, mine, tired, foe, stone));
        Strike(game);
        Assert.Equal("20:14", Lives(game));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal(exerts ? "TU" : "UU", Turned(game, it, mine));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("U", Turned(game, it));
    }

    [Fact]
    public void Champion_of_Dusan_renews_a_creature_out_of_the_graveyard()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Champion of Dusan", "{2}{G}");
        Assert.Equal("4/2 Trample", Is(game, it));
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{1}{G}"));
        Dies(game, it);
        OnlyAsASorcery(game, it, "{1}{G}");
        Pay(game, it, "{1}{G}");
        Assert.Equal((Zone.Exile, "3/3 Trample", 1), (In(game, it), Is(game, foe), Counters(game, foe, "trample")));
    }

    [Fact]
    public void Helbrute_climbs_out_of_the_grave_over_another_creature()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Helbrute", "{3}{B}{R}");
        Assert.Equal("5/4 Haste", Is(game, it));
        Dies(game, it);
        Grave(game, Trick());
        Grave(game, Bear, P1);
        Assert.False(For(game, it, "{3}{B}{R}"));
        var dead = Grave(game, Creature("Dead"));
        Assert.False(For(game, it, "{3}{B}"));
        As(game, it, "{3}{B}{R}");
        Assert.Equal("Battlefield,Exile", Zones(game, it, dead));
        Dies(game, it);
        Grave(game, Creature("Dead"));
        Turn(game, P1);
        Assert.False(For(game, it, "{3}{B}{R}"));
    }

    [Fact]
    public void Diamond_Weapon_costs_less_for_your_dead_permanents_and_shrugs_off_combat()
    {
        var game = Start();
        foreach (var x in new[] { Bear, Named("Forest"), Thing("Stone", "{1}", "Artifact"), Trick() }) Grave(game, x);
        Grave(game, Bear, P1);
        var it = Way(game, "Diamond Weapon", "{4}{G}{G}", null);
        Assert.Equal("8/8 Reach", Is(game, it));
        var (foe, flier) = (Foe(game, 5, 5), Foe(game, 1, 9, "Bird", keywords: "Flying"));
        Turn(game, P1);
        Declare(game, flier);
        Assert.Equal("Diamond Weapon", Blocks(game, (it, flier)));
        Strike(game);
        Assert.Equal((0, 8), (Damage(game, it), Damage(game, flier)));
        Hit(game, foe, it, 3);
        Assert.Equal(3, Damage(game, it));
    }

    [Theory]
    [InlineData("none", 0)]
    [InlineData("theirs", 0)]
    [InlineData("yours", 2)]
    public void Putrid_Pals_grow_from_what_disappeared(string gone, int counters)
    {
        var game = Start();
        var (stone, other) = (Stone(game), Stone(game, P1));
        if (gone == "yours") game.MoveToZone(stone, Zone.Exile);
        if (gone == "theirs") game.MoveToZone(other, Zone.Exile, P1);
        Settle(game);
        var it = As(game, "Putrid Pals", "{2}{B}{G}");
        Assert.Equal((counters, $"{3 + counters}/{3 + counters} Deathtouch"), (Counters(game, it), Is(game, it)));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 7)]
    public void Pixie_Guide_rolls_one_more_die_and_drops_the_lowest(int guides, int result)
    {
        var game = Start();
        var it = Play(game, "Pixie Guide", "{1}{U}");
        Assert.Equal("1/3 Flying", Is(game, it));
        if (guides == 2) Put(game, "Pixie Guide");
        var golem = Put(game, "Clay Golem");
        var power = Now(game, golem).Power;
        Load(game, 8, 3, 5, 7);
        Act(game, golem, "{6}");
        Assert.Equal(power + result, Now(game, golem).Power);
    }

    [Fact]
    public void Trazyn_the_Infinite_uses_the_artifacts_in_your_graveyard()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Trazyn the Infinite", "{4}{B}{B}");
        Assert.Equal("4/6 Deathtouch", Is(game, it));
        var foe = Foe(game);
        Grave(game, "Icy Manipulator", P1);
        Assert.Empty(Abilities(game, it));
        var icy = Grave(game, "Icy Manipulator");
        Pay(game, it, "{1}{T}");
        Assert.True(Tapped(game, foe));
        game.MoveToZone(icy, Zone.Exile);
        Assert.Empty(Abilities(game, it));
        Grave(game, "Sol Ring");
        Assert.Equal("C", TapsFor(game, it));
        Grave(game, "Ashnod's Transmogrant");
        Mine(game);
        game.Emit(new Untapped(it));
        Act(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Captain_Mar_Vell_answers_a_spell_with_flash()
    {
        var game = Start();
        var it = Play(game, "Captain Mar-Vell, Space-Born", "{4}{W}");
        Assert.Equal("4/4 Flying,Vigilance", Is(game, it));
        var (ox, rite) = (Held(game, Creature("Ox", cost: "{1}")), Held(game, Trick("{1}")));
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.False(CanCast(game, ox));
        Spell(game, "{1}", by: P1);
        Assert.Equal((true, true), (CanCast(game, ox), CanCast(game, rite)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(CanCast(game, ox));
    }

    [Theory]
    [InlineData("instant")]
    [InlineData("sorcery")]
    [InlineData("activated")]
    [InlineData("triggered")]
    [InlineData("creature")]
    public void Sister_of_Silence_counters_whatever_is_no_permanent_spell(string what)
    {
        var game = Start(new Do(), new Do("P0"));
        var icy = Put(game, "Prodigal Sorcerer", P1);
        Turn(game, P1);
        if (what == "instant") Cast(game, "Lightning Bolt", P1, settle: false);
        if (what == "sorcery") Cast(game, "Lava Spike", P1, settle: false);
        if (what == "activated") Act(game, icy, "", by: P1, settle: false);
        if (what == "triggered")
        {
            Put(game, "Flametongue Kavu", P1);
            Put(game, "Elvish Visionary", P1);
            game.CheckStateAndTriggers();
        }
        if (what == "creature") Cast(game, Creature("Ox", cost: "{1}"), P1, settle: false);
        var before = game.State.Stack.Count;
        var it = As(game, "Sister of Silence", "{4}{U}", settle: false);
        Assert.Equal(before + 1, game.State.Stack.Count);
        ResolveTop(game);
        Assert.Equal(before + (what == "creature" ? 0 : 1), game.State.Stack.Count);
        if (what != "creature") ResolveTop(game);
        Assert.Equal((what == "creature" ? 1 : before - 1, "3/3 Flash"), (game.State.Stack.Count, Is(game, it)));
        Settle(game);
        if (what != "triggered") Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Undercity_Dire_Rat_leaves_a_treasure()
    {
        var game = Start();
        var it = Play(game, "Undercity Dire Rat", "{1}{B}");
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Empty(Tokens(game));
        it = As(game, it, "{1}{B}");
        Dies(game, it);
        var token = Assert.Single(Tokens(game)).Id;
        Words(game, P0, "Red");
        Assert.Equal(("Colorless Artifact Treasure", "R", Zone.Graveyard), (Looks(game, token), Makes(game, token, Color.Red), In(game, it)));
    }

    [Fact]
    public void The_Red_Terror_grows_whenever_something_red_of_yours_deals_damage()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var it = Play(game, "The Red Terror", "{3}{R}");
        Assert.Equal("4/3", PT(game, it));
        var (red, green, theirs) = (Mine(game, 1, 9, cost: "{R}"), Mine(game, 1, 9), Foe(game, 1, 9, cost: "{R}"));
        Hit(game, red, P1, 1);
        Assert.Equal(1, Counters(game, it));
        Hit(game, green, P1, 1);
        Hit(game, theirs, P1, 1);
        Hit(game, theirs, it, 1);
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Pyroclasm");
        Assert.Equal(2, Counters(game, it));
        Declare(game, it, red);
        Strike(game);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Sister_Hospitaller_revives_a_creature_and_heals_you_by_its_mana_value()
    {
        var game = Start(new Do("Ox"));
        var ox = Grave(game, Creature("Ox", cost: "{3}{G}"));
        Grave(game, Creature("Yak", cost: "{1}"));
        Grave(game, Creature("Theirs", cost: "{6}"), P1);
        var it = Play(game, "Sister Hospitaller", "{4}{W}{B}");
        Assert.Equal(("3/2", Zone.Battlefield, "24:20", "Ox,Yak:1"), (PT(game, it), In(game, ox), Lives(game), Asked(game)));
    }

    [Fact]
    public void Arashi_shoots_one_flier_or_all_of_them()
    {
        var game = Start(new Do("Bird", number: 3));
        var it = Play(game, "Arashi, the Sky Asunder", "{3}{G}{G}");
        Foe(game);
        Assert.False(Offered(game, it, "{3}{G}"));
        ObjectId[] all = [Foe(game, 1, 9, "Bird", keywords: "Flying"), Mine(game, 1, 9, "Own", keywords: "Flying"), Foe(game, 1, 9)];
        Act(game, it, "{3}{G}");
        Assert.Equal(("3,0,0", true, "5/5"), (string.Join(",", all.Select(x => Damage(game, x))), Tapped(game, it), PT(game, it)));
        var other = Held(game, "Arashi, the Sky Asunder");
        Of(game).Numbers.Enqueue(2);
        Act(game, other, "{2}{G}{G}");
        Assert.Equal(("5,2,0", Zone.Graveyard), (string.Join(",", all.Select(x => Damage(game, x))), In(game, other)));
    }

    [Fact]
    public void Ghost_Lit_Drifter_lifts_another_creature_or_channels_for_X()
    {
        var game = Start(new Do("Mine|Ghost-Lit Drifter"));
        var it = Play(game, "Ghost-Lit Drifter", "{2}{U}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Assert.False(Offered(game, it, "{2}{U}"));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, name: "Other")];
        Pay(game, it, "{2}{U}");
        Assert.Equal("100", string.Concat(all.Select(x => Has(game, x, "Flying") ? 1 : 0)));
        Turn(game, P1);
        Assert.False(Has(game, all[0], "Flying"));
        var other = Held(game, "Ghost-Lit Drifter");
        Of(game).Numbers.Enqueue(2);
        Aim(game, "Foe+Mine");
        Act(game, other, "{2}{U}");
        Assert.Equal((Zone.Graveyard, "110"), (In(game, other), string.Concat(all.Select(x => Has(game, x, "Flying") ? 1 : 0))));
        Turn(game, P0);
        Assert.False(Has(game, all[1], "Flying"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Rhizome_Lurcher_feeds_on_creature_cards_in_your_graveyard(int dead)
    {
        var game = Start();
        for (var i = 0; i < dead; i++) Grave(game, i == 0 ? Golem() : Bear);
        Grave(game, Trick());
        Grave(game, Bear, P1);
        var it = Play(game, "Rhizome Lurcher", "{2}{B}{G}");
        Assert.Equal(($"{2 + dead}/{2 + dead}", dead), (PT(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Icy_Blast_freezes_when_you_are_ferocious(int power, bool frozen)
    {
        var game = Start(new Do(number: 2));
        var mine = Mine(game, power);
        ObjectId[] foes = [Foe(game, 4, 4), Foe(game, name: "Two"), Foe(game, name: "Three")];
        Tire(game, mine);
        Aim(game, "Foe+Two");
        As(game, "Icy Blast", "{2}{U}");
        Assert.Equal("TTU", Turned(game, foes));
        Turn(game, P1, Step.Untap);
        Assert.Equal(frozen ? "TTU" : "UUU", Turned(game, foes));
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, mine));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUU", Turned(game, foes));
    }

    [Theory]
    [InlineData(3, 1, 18, 0)]
    [InlineData(3, 0, 20, 0)]
    [InlineData(4, 1, 20, 1)]
    public void Stubborn_Denial_taxes_or_denies_outright(int power, int mana, int life, int left)
    {
        var game = Start(second: new Do("P0"));
        Foe(game, 9, 9);
        Mine(game, power);
        As(game, Creature("Ox", cost: "{1}"), "{1}", settle: false);
        Assert.False(For(game, Held(game, "Stubborn Denial"), "{U}"));
        Settle(game);
        var shock = As(game, "Shock", "{R}", by: P1, settle: false);
        As(game, "Stubborn Denial", "{U}", settle: false);
        Pool(game, $"{{{mana}}}", P1);
        Settle(game);
        Assert.Equal((Zone.Graveyard, life, left), (In(game, shock), Life(game), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData(false, "19/19")]
    [InlineData(true, "7/7")]
    public void Tragic_Slip_is_deadly_once_a_creature_died(bool died, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 20, 20);
        if (died) Dies(game, Foe(game, name: "Other"));
        else Dies(game, Stone(game));
        Play(game, "Tragic Slip", "{B}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("20/20", PT(game, foe));
    }

    [Theory]
    [InlineData("Foe", "001111")]
    [InlineData("Golem", "111101")]
    public void Incite_Hysteria_spreads_over_the_targets_colors(string target, string able)
    {
        var game = Start(new Do(target));
        ObjectId[] foes = [Foe(game, cost: "{R}{W}"), Foe(game, name: "Two", cost: "{W}"), Foe(game, name: "Three", cost: "{U}"), Foe(game, name: "Four", cost: "{1}")];
        var golem = Come(game, Golem(), P1);
        As(game, "Incite Hysteria", "{2}{R}");
        var late = Foe(game, name: "Late", cost: "{R}");
        var mine = Mine(game, 9, 9);
        Declare(game, mine);
        string Able(ObjectId x)
        {
            Blocks(game, (x, mine));
            return game.State.Object(x).Blocking is null ? "0" : "1";
        }
        Assert.Equal(able, string.Concat(foes.Append(golem).Append(late).Select(Able)));
    }

    [Fact]
    public void Terror_Tide_sinks_all_by_the_permanent_cards_in_your_graveyard()
    {
        var game = Start();
        foreach (var x in new[] { Bear, Named("Forest"), Trick() }) Grave(game, x);
        Grave(game, Bear, P1);
        ObjectId[] all = [Mine(game, 5, 5), Foe(game, 4, 4), Foe(game, 2, 2)];
        Play(game, "Terror Tide", "{2}{B}{B}");
        Assert.Equal(("3/3", "2/2", Zone.Graveyard), (PT(game, all[0]), PT(game, all[1]), In(game, all[2])));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, all[0]));
    }

    [Theory]
    [InlineData("A+B", 28)]
    [InlineData("A", 24)]
    [InlineData("", 20)]
    public void Phosphorescent_Feast_gains_two_for_each_green_symbol_shown(string shown, int life)
    {
        var game = Start();
        Held(game, Trick("{1}{G}{G}", name: "A"));
        Held(game, Trick("{G/W}{G}{U}", name: "B"));
        Held(game, Trick("{G}{G}{G}", name: "C"));
        Aim(game, shown);
        Play(game, "Phosphorescent Feast", "{2}{G}{G}{G}");
        Assert.Equal((life, 3), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Mine", "4/2U 4/2U 2/2T 2/2T")]
    [InlineData("Golem", "2/2T 2/2T 2/2T 4/2U")]
    public void Rally_the_Righteous_rallies_the_targets_colors(string target, string becomes)
    {
        var game = Start(new Do(target));
        ObjectId[] all = [Mine(game, cost: "{G}{W}"), Foe(game, cost: "{W}"), Mine(game, name: "Blue", cost: "{U}"), Come(game, Golem())];
        Tire(game, all);
        Play(game, "Rally the Righteous", "{1}{R}{W}");
        Assert.Equal(becomes, string.Join(" ", all.Select(x => PT(game, x) + Turned(game, x))));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, all[0]));
    }

    [Fact]
    public void Bladeback_Sliver_arms_your_slivers_when_your_hand_is_empty()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Bladeback Sliver", "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        var (sliver, bear, theirs) = (Mine(game, type: "Sliver"), Mine(game), Foe(game, type: "Sliver"));
        Walker(game, owner: P1);
        Assert.Equal((1, 1, 0, 0), (Abilities(game, it).Count, Abilities(game, sliver).Count, Abilities(game, bear).Count, Abilities(game, theirs, P1).Count));
        Pay(game, sliver, "{T}");
        Assert.Equal(("20:19", "P0,P1,Walker:1"), (Lives(game), Asked(game)));
        Junk(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Umbra_Stalker_is_as_large_as_the_black_in_your_graveyard()
    {
        var game = Start();
        Grave(game, Trick("{1}{B}{B}"));
        Grave(game, Creature("Ox", cost: "{B/R}{R}"));
        Grave(game, Trick("{B}"), P1);
        var it = Play(game, "Umbra Stalker", "{4}{B}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal("6/6", PT(game, Grave(game, "Umbra Stalker")));
    }

    [Fact]
    public void Back_from_the_Brink_takes_X_as_zero_and_nothing_without_a_mana_cost()
    {
        var game = Start();
        var it = Put(game, "Back from the Brink");
        var arbor = Grave(game, "Dryad Arbor");
        Assert.False(Offered(game, it, "{4}{G}"));
        game.MoveToZone(arbor, Zone.Exile);
        var hydra = Grave(game, "Hooded Hydra");
        Assert.False(Offered(game, it, "{G}"));
        Act(game, it, "{G}{G}");
        Assert.Equal((Zone.Exile, 0), (In(game, hydra), Tokens(game).Count));
    }

    [Fact]
    public void Dark_Spheres_halve_what_the_other_left()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        for (var i = 0; i < 2; i++) Act(game, Put(game, "Dark Sphere"), "");
        Hit(game, foe, P0, 5);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Marshland_Bloodcaster_pays_nothing_for_X_and_counts_only_your_spells()
    {
        var game = Start(new Do("Foe", number: 3), new Do("P0"));
        var it = Put(game, "Marshland Bloodcaster");
        Act(game, it, "{1}{B}");
        Foe(game);
        Spell(game, "{1}", by: P1);
        var hydra = Held(game, "Hooded Hydra");
        Assert.True(Open(game, hydra));
        As(game, hydra, "");
        Assert.Equal(("18:20", Zone.Graveyard), (Lives(game), In(game, hydra)));
    }

    [Theory]
    [InlineData("Gate Smasher", "Stonehewer Giant", "7/4")]
    [InlineData("Bonesplitter", "Mine", "4/2")]
    public void Stonehewer_Giant_attaches_only_where_it_may(string gear, string on, string size)
    {
        var game = Start(new Do(gear + "|Mine"));
        var it = Put(game, "Stonehewer Giant");
        var mine = Mine(game);
        var card = Top(game, gear);
        Act(game, it, "{1}{W}");
        var holder = game.State.Object(card).AttachedTo;
        Assert.Equal((Zone.Battlefield, on, size), (In(game, card), holder is { } id ? game.State.Object(id).Card.Name : null, PT(game, on == "Mine" ? mine : it)));
    }

    [Theory]
    [InlineData("General's Regalia", "{3}")]
    [InlineData("Beacon of Destiny", "")]
    [InlineData("Shimian Night Stalker", "{B}")]
    [InlineData("Glarecaster", "{5}{W}")]
    public void Generals_Regalia_Beacon_of_Destiny_Shimian_Night_Stalker_and_Glarecaster_send_nothing_to_what_is_gone(string name, string mana)
    {
        var game = Start(new Do(name == "Glarecaster" ? "Mine" : "Foe|Mine"));
        var it = Put(game, name);
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Declare(game, foe);
        Act(game, it, mana);
        Dies(game, name is "General's Regalia" or "Glarecaster" ? mine : it);
        Hit(game, foe, P0, 1);
        Assert.Equal("19:20", Lives(game));
    }

    [Fact]
    public void The_Face_of_Boe_casts_what_has_no_mana_cost()
    {
        var game = Start(new Do("Ancestral Vision|P0"));
        var it = Put(game, "The Face of Boe");
        var card = Held(game, "Ancestral Vision");
        Act(game, it, "{U}", left: 1);
        Assert.Equal((Zone.Graveyard, 3, 0), (In(game, card), Hand(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(4, 0)]
    public void Gilanra_counts_X(int x, int drawn)
    {
        var game = Start(new Do("P1", number: x));
        var it = Put(game, "Gilanra, Caller of Wirewood");
        var blaze = Held(game, Trick("{X}{R}", "Instant", "Flare"));
        Makes(game, it);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new ManaAdded(P0, null, x - 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(y => y.Card == blaze), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Starke_of_Rath_goes_to_the_controller_not_the_owner()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Taken(game, mine, P1);
        var it = Put(game, "Starke of Rath");
        Act(game, it, "");
        Assert.Equal((Zone.Graveyard, P1), (In(game, mine), Whose(game, it)));
        Assert.Contains(mine, game.P0().Graveyard);
    }

    [Fact]
    public void Weathered_Runestone_holds_the_undying_and_the_top_of_your_library()
    {
        var game = Start();
        Put(game, "Weathered Runestone");
        var wolf = Put(game, "Young Wolf");
        Dies(game, wolf);
        Assert.Equal(Zone.Graveyard, In(game, wolf));
        Put(game, "Future Sight");
        var top = Top(game, Trick("{1}", "Instant"));
        Assert.False(CanCast(game, top));
        var land = Top(game, "Forest");
        Assert.True(CanCast(game, land));
    }

    [Fact]
    public void Battletide_Alchemist_soaks_from_each_attacker()
    {
        var game = Start();
        Put(game, "Battletide Alchemist");
        ObjectId[] foes = [Foe(game, 3, 3), Foe(game, 3, 3, "Two")];
        Turn(game, P1);
        Declare(game, foes);
        Blocks(game);
        Strike(game);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Return_the_Past_pays_X_again_and_gives_no_cost_where_there_is_none()
    {
        var game = Start(new Do("P1"));
        Put(game, "Return the Past");
        var (blaze, vision) = (Grave(game, "Blaze"), Grave(game, "Ancestral Vision"));
        Assert.False(For(game, vision, "{W}{U}{B}{R}{G}"));
        Of(game).Numbers.Enqueue(3);
        As(game, blaze, "{3}{R}");
        Assert.Equal(("20:17", Zone.Exile), (Lives(game), In(game, blaze)));
    }

    [Fact]
    public void The_Red_Terror_counts_a_trampler_once()
    {
        var game = Start();
        var it = Put(game, "The Red Terror");
        var (mine, foe) = (Mine(game, 5, 5, cost: "{R}", keywords: "Trample"), Foe(game));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Strike(game);
        Assert.Equal(("20:17", 1), (Lives(game), Counters(game, it)));
    }

    [Fact]
    public void Wonderscape_Sage_looks_at_land_types_alone()
    {
        var game = Start(new Do("Junk"));
        var junk = Junk(game);
        var it = Put(game, "Wonderscape Sage");
        var arbor = Put(game, "Dryad Arbor");
        Act(game, it, "");
        Assert.Equal("Hand,Graveyard", Zones(game, arbor, junk));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Twinning_Glass_asks_and_pays_no_mana_for_a_creature_cast_earlier(bool yes)
    {
        var game = Start(new Do("Ox", yes: yes));
        var it = Put(game, "Twinning Glass");
        As(game, Creature("Ox", cost: "{1}{G}"), "{1}{G}");
        var second = Held(game, Creature("Ox", cost: "{1}{G}"));
        Act(game, it, "{1}");
        Assert.Equal(yes ? Zone.Battlefield : Zone.Hand, In(game, second));
    }

    [Fact]
    public void Barbarian_Bully_asks_both_and_the_damage_is_his()
    {
        var game = Start(new Do(yes: false), new Do(yes: false));
        var it = Put(game, "Barbarian Bully");
        Junk(game);
        Act(game, it, "");
        Assert.Equal((1, 1), (Of(game).Asked.OfType<YesNo>().Count(), Of(game, P1).Asked.OfType<YesNo>().Count()));
    }

    [Fact]
    public void Arcane_Lighthouse_takes_hexproof_given_later_that_turn_for_good()
    {
        var game = Start(second: new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Arcane Lighthouse");
        Act(game, it, "{1}", "hexproof");
        Cast(game, "Ranger's Guile", P1);
        Assert.Equal("3/3", PT(game, foe));
        Assert.False(Has(game, foe, "Hexproof"));
    }

    [Theory]
    [InlineData("Archetype of Imagination", "Flying", "Jump")]
    [InlineData("Archetype of Aggression", "Trample", "Rancid Earth")]
    public void Archetypes_let_no_spell_give_what_they_bar(string name, string keyword, string trick)
    {
        var game = Start(second: new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, name);
        if (trick == "Jump") Cast(game, trick, P1);
        else Cast(game, "Brute Strength", P1);
        Dies(game, it);
        Assert.False(Has(game, foe, keyword));
    }

    [Theory]
    [InlineData(2, Zone.Exile)]
    [InlineData(3, Zone.Graveyard)]
    public void Forgers_Foundry_counts_X(int x, Zone zone)
    {
        var game = Start(new Do("P1", number: x));
        var it = Put(game, "Forger's Foundry");
        var spell = Held(game, Trick("{X}{U}", "Instant", "Flare"));
        Makes(game, it);
        game.Emit(new ManaAdded(P0, null, x));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(y => y.Card == spell), P0);
        Settle(game);
        Assert.Equal((zone, 0), (In(game, spell), game.P0().Pool.Total));
    }

    [Fact]
    public void Trazyn_the_Infinite_cannot_use_what_works_only_elsewhere()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Trazyn the Infinite");
        Mine(game);
        ObjectId[] cards = [Grave(game, "Architects of Will"), Grave(game, "Ashnod's Harvester"), Grave(game, "Canoptek Tomb Sentinel")];
        Assert.Equal("", string.Join(" / ", Abilities(game, it).Select(x => x.Text)));
        Mana(game);
        Assert.Equal("", string.Join(" / ", Abilities(game, it).Select(x => x.Text)));
        Assert.NotEmpty(Abilities(game, cards[1]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kiki_Jiki_cannot_sacrifice_a_token_taken_from_you(bool taken)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Kiki-Jiki, Mirror Breaker");
        Mine(game);
        Act(game, it, "");
        var token = Assert.Single(Tokens(game)).Id;
        if (taken) Taken(game, token, P1);
        Go(game, Step.End);
        Assert.Equal(taken ? 1 : 0, Tokens(game, P1).Count + Tokens(game).Count);
    }

    [Fact]
    public void Xenic_Poltergeist_drops_an_equipment_it_wakes()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var gear = Wear(game, "Bonesplitter", mine);
        var it = Put(game, "Xenic Poltergeist");
        Wants(game, "Bonesplitter");
        Act(game, it, "");
        Assert.Equal((null, "1/1", "2/2"), (game.State.Object(gear).AttachedTo, PT(game, gear), PT(game, mine)));
    }

    [Fact]
    public void Inferno_of_the_Star_Mounts_erupts_again_when_it_reaches_twenty_again()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 50);
        var it = Put(game, "Inferno of the Star Mounts");
        Count(game, it, "+1/+1", 13);
        Act(game, it, "{R}");
        Count(game, it, "+1/+1", -1);
        Act(game, it, "{R}");
        Assert.Equal(40, Damage(game, foe));
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 16)]
    public void Diamond_Weapon_is_trampled_over_as_if_it_took_the_damage(bool baloth, int life)
    {
        var game = Start();
        var it = Put(game, "Diamond Weapon");
        if (baloth) Put(game, "Frenzied Baloth", P1);
        var foe = Foe(game, 12, 12, keywords: "Trample");
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Strike(game);
        Assert.Equal((life, baloth ? Zone.Graveyard : Zone.Battlefield), (Life(game), In(game, it)));
    }

    [Fact]
    public void Frenzied_Baloth_strikes_through_protection()
    {
        var game = Start();
        var it = Put(game, "Frenzied Baloth");
        var foe = Put(game, "Spectral Lynx", P1);
        Count(game, foe, "+1/+1", 4);
        Hit(game, it, foe, 1);
        Assert.Equal(0, Damage(game, foe));
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal((3, Zone.Graveyard), (Damage(game, foe), In(game, it)));
    }

    [Fact]
    public void Icy_Blast_follows_the_creature_to_its_new_controller()
    {
        var game = Start(new Do("Foe", number: 1));
        Mine(game, 4);
        var foe = Foe(game);
        As(game, "Icy Blast", "{1}{U}");
        Taken(game, foe, P0);
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, foe));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Brass_Infiniscope_counts_X_once()
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, "Brass Infiniscope");
        Makes(game, it);
        As(game, "Astral Cornucopia", "{6}");
        Assert.Equal((21, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Serpents_Soul_Jar_lets_you_cast_an_elf_you_had_borrowed()
    {
        var game = Start();
        var it = Put(game, "Serpent's Soul-Jar");
        var elf = Foe(game, type: "Elf", cost: "{G}");
        Taken(game, elf, P0);
        Dies(game, elf);
        Assert.Equal(Zone.Exile, In(game, elf));
        Act(game, it, "");
        As(game, elf, "{G}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, elf), Whose(game, elf)));
    }

    [Fact]
    public void Rhizome_Lurcher_counts_itself_coming_out_of_the_graveyard()
    {
        var game = Start(new Do("Rhizome Lurcher"));
        var it = Grave(game, "Rhizome Lurcher");
        As(game, "Reanimate", "{B}");
        Assert.Equal(("3/3", 1), (PT(game, it), Counters(game, it)));
    }

    [Fact]
    public void Words_of_Wind_stack_up_one_for_each_draw()
    {
        var game = Start();
        var it = Put(game, "Words of Wind");
        for (var i = 0; i < 4; i++) Stone(game);
        Act(game, it, "{1}");
        Act(game, it, "{1}");
        Draws(game, 3);
        Assert.Equal((3, 39, 3), (Hand(game), Library(game), game.State.Battlefield.Count(x => x.Controller == P0)));
    }

    [Fact]
    public void Errant_copies_the_copy_of_a_creature_spell_into_a_token()
    {
        var game = Start(new Do("Ox"));
        var it = Put(game, "Errant, Street Artist");
        As(game, Creature("Ox", cost: "{1}"), "{1}", settle: false);
        As(game, "Double Major", "{G}{U}", settle: false);
        ResolveTop(game);
        Act(game, it, "{1}{U}");
        Assert.Equal((3, 2), (On(game, "Ox"), Tokens(game).Count));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Sting_Slinger_may_blight_itself_to_death_and_still_stings(int toughness)
    {
        var game = Start(new Do("Sting-Slinger"));
        var it = Put(game, "Sting-Slinger");
        Count(game, it, "-1/-1", 3 - toughness);
        Act(game, it, "{1}{R}");
        Assert.Equal(("20:18", toughness == 1 ? Zone.Graveyard : Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Gomazoa_shuffles_a_token_out_of_the_game()
    {
        var game = Start();
        var it = Put(game, "Gomazoa");
        var token = Token(game, P1);
        Turn(game, P1);
        Declare(game, token);
        Blocks(game, (it, token));
        Act(game, it, "");
        Assert.Equal((Zone.Library, 0, 40), (In(game, it), Tokens(game, P1).Count, Library(game, P1)));
    }

    [Fact]
    public void Quarum_Trench_Gnomes_drain_only_white()
    {
        var game = Start(new Do("Plains"));
        var plains = Put(game, "Plains", P1);
        Put(game, "Joiner Adept", P1);
        var it = Put(game, "Quarum Trench Gnomes");
        Act(game, it, "");
        Assert.Equal("BCGRU", TapsFor(game, plains));
    }

    [Fact]
    public void Heroic_Defiance_weighs_every_color_of_a_gold_creature()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: "{R}{G}");
        Play(game, "Heroic Defiance", "{1}{W}");
        Assert.Equal("2/2", PT(game, mine));
        Charm(game);
        Assert.Equal("5/5", PT(game, mine));
        Mine(game, cost: "{R}{W}");
        Assert.Equal("5/5", PT(game, mine));
        Mine(game, cost: "{G}");
        Mine(game, cost: "{G}");
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Idol_of_Oblivion_and_Bonecache_Overseer_ask_what_you_did_not_an_opponent()
    {
        var game = Start();
        var (it, overseer) = (Put(game, "Idol of Oblivion"), Put(game, "Bonecache Overseer"));
        Junk(game, P1);
        Act(game, Put(game, "Cryptbreaker", P1), "{1}{B}", "discard", P1);
        game.Sacrifice(P1, Put(game, "Tough Cookie", P1));
        Settle(game);
        Assert.Equal((true, false, false), (Tokens(game, P1).Count > 0, Offered(game, it, "", "draw"), Offered(game, overseer)));
    }

    [Fact]
    public void Serpents_Soul_Jar_used_twice_lets_two_out()
    {
        var game = Start();
        var it = Put(game, "Serpent's Soul-Jar");
        ObjectId[] elves = [Mine(game, name: "A", type: "Elf", cost: "{G}"), Mine(game, name: "B", type: "Elf", cost: "{G}")];
        foreach (var x in elves) Dies(game, x);
        Act(game, it, "");
        game.Emit(new Untapped(it));
        Act(game, it, "");
        As(game, elves[0], "{G}");
        As(game, elves[1], "{G}");
        Assert.Equal("16:20", Lives(game));
    }

    [Fact]
    public void Multiversal_Passage_enters_tapped_with_a_single_life_left()
    {
        var game = Start(new Do(says: "Swamp"));
        Lose(game, 19);
        var it = PlayLand(game, "Multiversal Passage");
        Assert.Equal((true, "1:20"), (Tapped(game, it), Lives(game)));
    }

    [Fact]
    public void Etched_Monstrosity_cannot_pay_once_a_counter_is_annihilated()
    {
        var game = Start();
        var it = Put(game, "Etched Monstrosity");
        Count(game, it, "+1/+1", 1);
        Assert.Equal(("6/6", 4), (PT(game, it), Counters(game, it, "-1/-1")));
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}"));
    }

    [Fact]
    public void Library_of_Leng_keeps_a_card_discarded_by_your_own_loot()
    {
        var game = Start(new Do("Junk"));
        Put(game, "Library of Leng");
        var it = Put(game, "Wonderscape Sage");
        Put(game, "Forest");
        var junk = Junk(game);
        Act(game, it, "");
        Assert.Equal("Junk", TopOf(game, 1));
        Assert.Equal(Zone.Library, In(game, junk));
        Assert.Contains(game.Log, x => x.ToString().Contains("Discard"));
    }

    [Fact]
    public void Aegis_of_Honor_turns_a_sweeping_sorcery_upon_its_caster()
    {
        var game = Start();
        var it = Put(game, "Aegis of Honor");
        var mine = Mine(game, 2, 9);
        Turn(game, P1);
        Act(game, it, "{1}");
        Cast(game, "Savage Twister", P1, each: 1);
        Cast(game, "Flame Rift", P1);
        Assert.Equal(("20:12", Zone.Battlefield), (Lives(game), In(game, mine)));
    }

    [Fact]
    public void Glarecaster_turns_both_parts_of_a_sweep()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Glarecaster");
        Act(game, it, "{5}{W}");
        As(game, "Hurricane", "{2}{G}");
        Assert.Equal(("20:14", 0), (Lives(game), Damage(game, it)));
    }

    [Fact]
    public void Shimian_Night_Stalker_and_trample_leave_you_unhurt()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Shimian Night Stalker");
        var (chump, foe) = (Mine(game, 1, 1), Foe(game, 4, 4, keywords: "Trample"));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (chump, foe));
        Act(game, it, "{B}");
        Strike(game);
        Assert.Equal(("20:20", 3), (Lives(game), Damage(game, it)));
    }

    [Fact]
    public void Starke_of_Rath_changes_sides_though_the_target_is_indestructible()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, keywords: "Indestructible");
        var it = Put(game, "Starke of Rath");
        Act(game, it, "");
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, it)));
    }

    [Fact]
    public void Pixie_Guide_throws_one_more_of_several_dice()
    {
        var game = Start();
        Put(game, "Pixie Guide");
        Put(game, "Pixie Guide", P1);
        var golem = Put(game, "Clay Golem");
        var power = Now(game, golem).Power;
        Load(game, 8, 2, 4, 8);
        Act(game, golem, "{6}");
        Assert.Equal(power + 4, Now(game, golem).Power);
    }

    [Fact]
    public void Greater_Gargadon_stays_away_if_you_like()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Greater Gargadon", P0, Zone.Exile);
        Count(game, it, "time", 1);
        Stone(game);
        Act(game, it, "");
        Assert.Equal((Zone.Exile, 0), (In(game, it), Counters(game, it, "time")));
        Stone(game);
        Assert.False(Offered(game, it));
    }
}
