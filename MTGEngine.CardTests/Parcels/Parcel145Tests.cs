using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 145: cards with an ability no other card has, triggered ones most of all.</summary>
public sealed class Parcel145Tests : CardPlay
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

    /// <summary>The steps the turn now going on has had, as the engine played them.</summary>
    static string Steps(Game game)
    {
        var at = game.Log.ToList().FindLastIndex(x => x is TurnBegan);
        return string.Join(",", game.Log.Skip(at).OfType<StepBegan>().Select(x => x.Step));
    }

    static ObjectId Id(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static int FaceDowns(Game game, PlayerId of) => game.State.Battlefield.Count(x => x.FaceDown && x.Controller == of);

    [Fact]
    public void Captain_Marvel_gets_what_you_put_on_others_but_Kree()
    {
        var game = Start(new Do("Mine|Foe|Kree"), new Do("Foe"));
        Mine(game);
        Foe(game);
        var it = Play(game, "Captain Marvel, Apex Avenger", "{5}{R}{W}");
        Assert.Equal("4/4 DoubleStrike,Flying,Indestructible", Is(game, it));
        Cast(game, "Stand Together");
        Assert.Equal(("8/8", 4), (PT(game, it), Counters(game, it)));
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(4, Counters(game, it));
        Wants(game, "Captain Marvel, Apex Avenger");
        Cast(game, "Battlegrowth");
        Assert.Equal(5, Counters(game, it));
        Mine(game, name: "Kree", type: "Kree");
        Wants(game, "Kree");
        Cast(game, "Battlegrowth");
        Assert.Equal(5, Counters(game, it));
        Wants(game, "Foe", yes: false);
        Cast(game, "Battlegrowth");
        Assert.Equal(5, Counters(game, it));
        Wants(game, "Foe");
        Cast(game, "Scar");
        Assert.Equal((4, 0), (Counters(game, it), Counters(game, it, "-1/-1")));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Tinybones_casts_a_permanent_card_out_of_the_damaged_players_graveyard_with_any_mana(int swamps, bool cast)
    {
        var game = Start(new Do("Prize"));
        var prize = Grave(game, Creature("Prize", cost: "{1}{G}{U}"), P1);
        Grave(game, "Plains", P1);
        Grave(game, "Shock", P1);
        Grave(game, Creature("Own", cost: "{G}"));
        var it = Play(game, "Tinybones, the Pickpocket", "{B}");
        Assert.Equal("1/1 Deathtouch", Is(game, it));
        Lands(game, "Swamp", swamps);
        Fight(game, [it]);
        Assert.Equal((19, cast ? Zone.Battlefield : Zone.Graveyard, "Prize:1"), (Life(game, P1), In(game, prize), Asked(game)));
        if (cast) Assert.Equal((P0, 3), (Whose(game, prize), game.State.Battlefield.Count(x => x.Card.Name == "Swamp" && x.Tapped)));
    }

    [Theory]
    [InlineData(true, false, "Library")]
    [InlineData(false, false, "Graveyard")]
    [InlineData(true, true, "Graveyard")]
    public void Guan_Yu_shuffles_itself_from_your_graveyard_into_your_library(bool yes, bool stolen, string where)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Guan Yu, Sainted Warrior", "{3}{W}{W}");
        Assert.Equal("3/5 Horsemanship", Is(game, it));
        if (stolen) Taken(game, it, P1);
        Dies(game, it);
        Assert.Equal((where, where == "Library"), (In(game, it).ToString(), Shuffled(game)));
    }

    [Fact]
    public void Legolas_untaps_once_a_turn_when_you_scry_and_grows_when_their_creatures_die()
    {
        var game = Start();
        var it = Play(game, "Legolas, Counter of Kills", "{2}{G}{U}");
        Assert.Equal("2/3 Reach", Is(game, it));
        Cast(game, "Opt");
        Tire(game, it);
        Wants(game, "", yes: false);
        Cast(game, "Opt");
        Assert.True(Tapped(game, it));
        Wants(game, "");
        Cast(game, "Opt", P1);
        Assert.True(Tapped(game, it));
        Cast(game, "Opt");
        Assert.False(Tapped(game, it));
        Tire(game, it);
        Cast(game, "Opt");
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        Cast(game, "Opt");
        Assert.False(Tapped(game, it));
        Dies(game, Mine(game));
        Assert.Equal(0, Counters(game, it));
        Dies(game, Foe(game));
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Endurance_puts_a_graveyard_under_its_library_or_does_nothing()
    {
        var game = Start(new Do("P1"));
        foreach (var name in new[] { "A", "B", "C" }) Grave(game, Creature(name), P1);
        Grave(game, "Shock");
        var it = Play(game, "Endurance", "{1}{G}{G}");
        Assert.Equal("3/4 Flash,Reach", Is(game, it));
        Assert.Equal((43, "A,B,C", "", "Shock", "P0,P1:1"), (Library(game, P1), BottomOf(game, 3, P1), GraveOf(game, P1), GraveOf(game), Asked(game)));
        Grave(game, "Opt", P1);
        var (leaf, _, red) = (Held(game, Creature("Leaf", cost: "{G}")), Held(game, Creature("Twig", cost: "{G}")), Held(game, Creature("Ember", cost: "{R}")));
        Aim(game, "Leaf", "");
        var evoked = As(game, "Endurance", "", "with evoke");
        Assert.Equal("Graveyard,Exile,Hand", Zones(game, evoked, leaf, red));
        Assert.Equal(("Opt", "Endurance,Shock"), (GraveOf(game, P1), GraveOf(game)));
    }

    [Theory]
    [InlineData("draw", "Upkeep,Main1,BeginCombat", 0, 18)]
    [InlineData("main", "Upkeep,Draw,BeginCombat", 1, 18)]
    [InlineData("combat", "Upkeep,Draw,Main1,Main2", 1, 20)]
    public void Fatespinner_has_the_opponent_choose_what_to_skip(string choice, string steps, int hand, int life)
    {
        var game = Start();
        Play(game, "Fatespinner", "{1}{U}{U}");
        Foe(game);
        Words(game, P1, choice);
        game.PlayTurn(P1);
        Assert.Contains(steps, Steps(game));
        Assert.Equal((hand, life, choice != "main"), (Hand(game, P1), Life(game), Steps(game).Contains("Main2")));
        game.PlayTurn(P0);
        Assert.Contains("Upkeep,Draw,Main1,BeginCombat", Steps(game));
        Assert.Contains("Main2", Steps(game));
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Unidentified_Hovership_abducts_a_creature_whose_owner_manifests_dread_when_it_leaves()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 5);
        Foe(game, 1, 6, "Big");
        Taken(game, foe, P0);
        Mine(game);
        var it = Play(game, "Unidentified Hovership", "{1}{W}{W}");
        Assert.Equal((Zone.Exile, "Foe,Mine:1"), (In(game, foe), Asked(game)));
        Act(game, it, "", "crew");
        Assert.Equal("2/2 Crew,Flying", Is(game, it));
        Assert.Contains("Creature", Now(game, it).Types);
        Dies(game, it);
        Assert.Equal((Zone.Exile, 1, 0, 38, 1), (In(game, foe), FaceDowns(game, P1), FaceDowns(game, P0), Library(game, P1), game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Unidentified_Hovership_that_took_nothing_gives_nothing()
    {
        var game = Start();
        var foe = Foe(game);
        Aim(game, "");
        var it = Play(game, "Unidentified Hovership", "{1}{W}{W}");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Dies(game, it);
        Assert.Equal((0, 0, 40), (FaceDowns(game, P1), FaceDowns(game, P0), Library(game, P1)));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(0, 1)]
    public void Liege_of_the_Hollows_turns_the_mana_each_player_pays_into_squirrels(int ours, int theirs)
    {
        var game = Start();
        var it = Play(game, "Liege of the Hollows", "{2}{G}{G}");
        Assert.Equal("3/4", PT(game, it));
        Lands(game, "Forest", 4);
        Lands(game, "Plains", 4, P1);
        Of(game).Numbers.Enqueue(ours);
        Of(game, P1).Numbers.Enqueue(theirs);
        Dies(game, it);
        Assert.Equal((ours, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal((ours, theirs), (game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped), game.State.Battlefield.Count(x => x.Controller == P1 && x.Tapped)));
        Assert.Equal("1/1 Green Creature Squirrel", Looks(game, Tokens(game, P1)[0].Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Possessed_Portal_stops_all_draws_and_takes_a_card_or_a_permanent_each_end_step(bool discards)
    {
        var game = Start(new Do("Stone", yes: discards), new Do("Foe"));
        var it = Play(game, "Possessed Portal", "{8}");
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((0, 0, 40, 40), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        var (stone, foe, other, junk) = (Stone(game), Foe(game), Stone(game, P1, "Rock"), Junk(game));
        Go(game, Step.End);
        Assert.Equal(discards ? "Battlefield,Graveyard,Graveyard,Battlefield" : "Graveyard,Hand,Graveyard,Battlefield", Zones(game, stone, junk, foe, other));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, other));
        Assert.Equal(discards ? "Possessed Portal" : "", Alive(game));
        Assert.Equal(discards ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Selfless_Squire_takes_the_damage_dealt_to_you_as_counters_for_a_turn()
    {
        var game = Start();
        var (mine, foe, second) = (Mine(game), Foe(game, 3, 3), Foe(game, 2, 2, "Second"));
        Turn(game, P1);
        var it = Play(game, "Selfless Squire", "{3}{W}");
        Assert.Equal("1/1 Flash", Is(game, it));
        Hit(game, foe, P0, 3, false);
        Assert.Equal((20, "4/4"), (Life(game), PT(game, it)));
        Fight(game, [foe, second]);
        Assert.Equal((20, "9/9"), (Life(game), PT(game, it)));
        Hit(game, foe, mine, 1);
        Hit(game, mine, P1, 2);
        Assert.Equal((1, 18, 8), (Damage(game, mine), Life(game, P1), Counters(game, it)));
        Turn(game, P0);
        Hit(game, foe, P0, 3);
        Assert.Equal((17, 8), (Life(game), Counters(game, it)));
        Turn(game, P1);
        Cast(game, "Fog");
        game.Emit(new Untapped(second));
        Fight(game, [second]);
        Assert.Equal((17, 10), (Life(game), Counters(game, it)));
    }

    [Theory]
    [InlineData("Mine+Other", "4/2")]
    [InlineData("Mine+Other+Brick", "5/2")]
    [InlineData("Mine", "2/2")]
    public void Mob_Mentality_rewards_an_attack_with_all_but_walls(string raid, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Mine(game, name: "Other");
        Mine(game, name: "Brick", type: "Wall");
        Foe(game);
        Play(game, "Mob Mentality", "{R}");
        Assert.Equal("2/2 Trample", Is(game, mine));
        Declare(game, [.. raid.Split('+').Select(x => Id(game, x))]);
        Assert.Equal(size, PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bloodlord_of_Vaasgoth_gives_your_vampire_spells_bloodthirst_3(bool blood)
    {
        var game = Start();
        if (blood) Hit(game, Mine(game), P1, 1);
        var it = Play(game, "Bloodlord of Vaasgoth", "{3}{B}{B}");
        Assert.Equal(blood ? "6/6 Bloodthirst,Flying" : "3/3 Bloodthirst,Flying", Is(game, it));
        var vampire = As(game, Creature("Bat", 1, 1, "Vampire", "{B}"), "{B}");
        var rager = As(game, "Bloodrage Vampire", "{2}{B}");
        var bear = As(game, Creature("Bear", 1, 1, "Bear", "{B}"), "{B}");
        Assert.Equal(blood ? "4/4; 7/5; 1/1" : "1/1; 3/1; 1/1", $"{PT(game, vampire)}; {PT(game, rager)}; {PT(game, bear)}");
        var put = Mine(game, 1, 1, type: "Vampire");
        Theirs(game, () =>
        {
            Hit(game, it, P0, 1);
            var theirs = As(game, Creature("Theirs", 1, 1, "Vampire", "{B}"), "{B}", by: P1);
            Assert.Equal((0, 0), (Counters(game, put), Counters(game, theirs)));
        });
    }

    [Fact]
    public void Feral_Ghoul_leaves_rad_counters_equal_to_its_last_power()
    {
        var game = Start();
        var it = Play(game, "Feral Ghoul", "{2}{B}");
        Assert.Equal("2/2 Menace", Is(game, it));
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal("3/3", PT(game, it));
        Cast(game, "Giant Growth");
        Assert.Equal("6/6", PT(game, it));
        Dies(game, it);
        Assert.Equal((0, 6), (game.P0().CountersOf("rad"), game.State.Player(P1).CountersOf("rad")));
        Deck(game, "Rune:1:Instant Plains Ox:1 Plains Plains Plains Plains", P1);
        Turn(game, P1, Step.Main1);
        Assert.Equal((18, 4, 6), (Life(game, P1), game.State.Player(P1).CountersOf("rad"), game.State.Player(P1).Graveyard.Count(x => game.State.Object(x).Card.Name != "Foe")));
    }

    [Fact]
    public void Prowler_slips_past_the_weak_and_strengthens_another()
    {
        var game = Start(new Do("Prowler, Misguided Mentor|Mine"));
        var (mine, weak, strong) = (Mine(game), Foe(game, 2, 5, "Weak"), Foe(game, 3, 3, "Strong"));
        Mine(game, name: "Other");
        var it = Play(game, "Prowler, Misguided Mentor", "{2}{G}");
        Declare(game, it);
        Assert.Equal("", Blocks(game, (weak, it)));
        Strike(game);
        Assert.Equal((17, 1, 0, "Mine,Other:1"), (Life(game, P1), Counters(game, mine), Counters(game, it), Asked(game)));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("Strong", Blocks(game, (strong, it)));
        Strike(game);
        Assert.Equal((17, 1), (Life(game, P1), Counters(game, mine)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Armasaur_Guide_rewards_an_attack_with_three(int attackers, int counters)
    {
        var game = Start(new Do("Mine"));
        ObjectId[] all = [Mine(game), Mine(game, name: "B"), Mine(game, name: "C")];
        var foe = Foe(game);
        var it = Play(game, "Armasaur Guide", "{4}{W}");
        Assert.Equal("4/4 Vigilance", Is(game, it));
        Declare(game, [it, .. all.Skip(1).Take(attackers - 1)]);
        Assert.Equal((counters, 0, false), (Counters(game, all[0]), Counters(game, foe), Tapped(game, it)));
        if (counters > 0) Assert.Equal("Armasaur Guide,B,C,Mine:1", Asked(game));
    }

    [Fact]
    public void Titans_Vanguard_strengthens_the_colorless_when_cast_and_when_it_attacks()
    {
        var game = Start();
        var (golem, bear) = (Put(game, Golem(), P0), Mine(game));
        var foe = Put(game, Golem("Theirs"), P1);
        var it = Play(game, "Titans' Vanguard", "{3}{R}{G}");
        Assert.Equal("5/5 Colorless Creature Eldrazi", Looks(game, it));
        Assert.True(Has(game, it, "Trample"));
        Assert.Equal("1,0,0,0", Counted(game, "+1/+1", golem, bear, foe, it));
        Declare(game, it);
        Assert.Equal("2,0,0,1", Counted(game, "+1/+1", golem, bear, foe, it));
    }

    [Fact]
    public void Vampiric_Embrace_feeds_its_bearer_what_it_hurt_this_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Vampiric Embrace", "{2}{B}{B}");
        Assert.Equal("4/4 Flying", Is(game, mine));
        Dies(game, Foe(game));
        Assert.Equal(0, Counters(game, mine));
        var (foe, tough) = (Foe(game), Foe(game, 4, 4, "Tough"));
        Hit(game, mine, foe, 2);
        Assert.Equal((Zone.Graveyard, 1), (In(game, foe), Counters(game, mine)));
        Hit(game, mine, tough, 1);
        Turn(game, P1);
        Dies(game, tough);
        Assert.Equal(1, Counters(game, mine));
    }

    [Fact]
    public void Cryptid_Inspector_grows_for_each_face_down_permanent_and_each_turned_up()
    {
        var game = Start();
        var it = Play(game, "Cryptid Inspector", "{2}{G}");
        Assert.Equal("2/3 Vigilance", Is(game, it));
        var craghorn = As(game, "Battering Craghorn", "{3}", "face down");
        Assert.Equal(1, Counters(game, it));
        Unmask(game, craghorn, "{1}{R}{R}");
        Assert.Equal(2, Counters(game, it));
        Mine(game);
        Settle(game);
        Assert.Equal(2, Counters(game, it));
        Top(game, "Battering Craghorn", P1);
        Theirs(game, () => Cast(game, "Soul Summons", P1));
        Assert.Equal((1, 2), (FaceDowns(game, P1), Counters(game, it)));
        Dies(game, it);
        var second = Top(game, "Cryptid Inspector");
        Cast(game, "Soul Summons");
        Unmask(game, second, "{2}{G}");
        Assert.Equal(1, Counters(game, second));
    }

    [Fact]
    public void Dutiful_Knowledge_Seeker_grows_when_cards_go_into_a_library()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Dutiful Knowledge Seeker", "{2}{U}");
        var dead = Grave(game, Creature("Dead"), P1);
        Grave(game, "Shock");
        Pay(game, it, "{3}");
        Assert.Equal((dead, 1, "Dead,Shock:1"), (game.State.Player(P1).Library[^1], Counters(game, it), Asked(game)));
        Cast(game, "Brainstorm");
        Assert.Equal((1, 2), (Hand(game), Counters(game, it)));
        Cast(game, "Opt");
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Ichor_Rats_poisons_each_player_and_infects()
    {
        var game = Start();
        var it = Play(game, "Ichor Rats", "{1}{B}{B}");
        Assert.Equal((1, 1, "2/1 Infect"), (game.P0().Poison, game.State.Player(P1).Poison, Is(game, it)));
        Fight(game, [it]);
        Assert.Equal((1, 3, 20), (game.P0().Poison, game.State.Player(P1).Poison, Life(game, P1)));
        var foe = Foe(game, 0, 4);
        Hit(game, it, foe, 2);
        Assert.Equal((2, 0, "-2/2"), (Counters(game, foe, "-1/-1"), Damage(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Encumbered_Reejerey_sheds_a_counter_each_time_it_is_tapped()
    {
        var game = Start();
        var it = Play(game, "Encumbered Reejerey", "{1}{W}");
        Assert.Equal("2/1", PT(game, it));
        Declare(game, it);
        Assert.Equal("3/2", PT(game, it));
        foreach (var size in new[] { "4/3", "5/4", "5/4" })
        {
            game.Emit(new Untapped(it));
            Settle(game);
            Tire(game, it);
            Settle(game);
            Assert.Equal(size, PT(game, it));
        }
    }

    [Fact]
    public void Greater_Harvester_feeds_on_you_and_twice_on_the_player_it_hits()
    {
        var game = Start(new Do("Stone"), new Do("B|Plains"));
        var (stone, mine) = (Stone(game), Mine(game));
        var it = Play(game, "Greater Harvester", "{2}{B}{B}{B}");
        Assert.Equal("5/6", PT(game, it));
        ObjectId[] theirs = [Foe(game, name: "A"), Foe(game, name: "B"), Put(game, "Plains", P1)];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, stone));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, stone, mine, it));
        Fight(game, [it]);
        Assert.Equal((15, "Battlefield,Graveyard,Graveyard", "Greater Harvester,Mine"), (Life(game, P1), Zones(game, theirs), Alive(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sporogenic_Infection_takes_a_creature_other_than_its_own(bool other)
    {
        var game = Start(new Do("Foe|P1"), new Do("Foe|Other"));
        var foe = Foe(game);
        var second = other ? Foe(game, name: "Other") : foe;
        if (other) Foe(game, name: "Third");
        var mine = Mine(game);
        var it = Play(game, "Sporogenic Infection", "{1}{B}");
        Assert.Equal((Zone.Battlefield, other ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, second), In(game, mine)));
        if (other) Assert.Equal("Other,Third:1", Asked(game, P1));
        Assert.Equal("P0,P1:1", Asked(game));
        Hit(game, mine, foe, 1);
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, it));
    }

    [Theory]
    [InlineData(true, "{G}", false, 1)]
    [InlineData(false, "{G}", false, 1)]
    [InlineData(false, "{R}", false, 0)]
    [InlineData(false, "{G}", true, 0)]
    public void Verdant_Succession_replaces_a_green_creature_out_of_its_controllers_library(bool mine, string cost, bool token, int found)
    {
        var game = Start(new Do("Twin"), new Do("Twin"));
        Play(game, "Verdant Succession", "{4}{G}");
        var (who, rest) = mine ? (P0, P1) : (P1, P0);
        var twin = Creature("Twin", cost: cost);
        foreach (var x in new[] { P0, P1 })
        {
            Top(game, twin, x);
            Top(game, Creature("Other", cost: cost), x);
        }
        Dies(game, Put(game, twin with { IsToken = token }, who));
        Assert.Equal((found, 0, found == 1), (On(game, "Twin", who), On(game, "Twin", rest), Shuffled(game, who)));
        if (found == 1) Assert.Equal("Twin:1", Asked(game, who));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Boldwyr_Heavyweights_lets_the_opponent_fetch_a_creature(bool yes)
    {
        var game = Start(new Do(), new Do("Ox", yes: yes));
        var (own, ox) = (Top(game, Creature("Ox")), Top(game, Creature("Ox", 5, 5), P1));
        var it = Play(game, "Boldwyr Heavyweights", "{2}{R}{R}");
        Assert.Equal("8/8 Trample", Is(game, it));
        Assert.Equal((yes ? Zone.Battlefield : Zone.Library, Zone.Library, yes, false), (In(game, ox), In(game, own), Shuffled(game, P1), Shuffled(game)));
        if (yes) Assert.Equal(P1, Whose(game, ox));
    }

    [Fact]
    public void Wild_Pair_finds_a_creature_of_the_same_total_size()
    {
        var game = Start(new Do("Fit"));
        Play(game, "Wild Pair", "{4}{G}{G}");
        var fit = Top(game, Creature("Fit", 1, 3));
        Top(game, Creature("Also", 4, 0));
        Top(game, Creature("Big", 2, 3));
        Come(game, Creature("Put", 2, 2));
        Theirs(game, () => As(game, Creature("Foe", 2, 2, cost: "{G}"), "{G}", by: P1));
        Assert.Equal(Zone.Library, In(game, fit));
        As(game, Creature("Cast", 2, 2, cost: "{G}"), "{G}");
        Assert.Equal((Zone.Battlefield, "Also,Fit:1", true), (In(game, fit), Asked(game), Shuffled(game)));
        Assert.Equal("Cast,Fit,Put,Wild Pair", Alive(game));
    }

    [Fact]
    public void Wild_Pair_counts_the_size_the_creature_has_on_the_battlefield()
    {
        var game = Start(new Do("Fit"));
        Play(game, "Wild Pair", "{4}{G}{G}");
        Put(game, "Glorious Anthem");
        Top(game, Creature("Same", 2, 2));
        var fit = Top(game, Creature("Fit", 3, 3));
        As(game, Creature("Cast", 2, 2, cost: "{G}"), "{G}");
        Assert.Equal((Zone.Battlefield, "Fit:1"), (In(game, fit), Asked(game)));
    }

    [Fact]
    public void Tallowisp_finds_an_aura_for_creatures_with_spirits_and_arcane_spells()
    {
        var game = Start(new Do("Pacifism"));
        Play(game, "Tallowisp", "{1}{W}");
        var (aura, _, _) = (Top(game, "Pacifism"), Top(game, "Wild Growth"), Top(game, "Shock"));
        Top(game, "Holy Strength");
        As(game, Trick("{1}", "Instant"), "{1}");
        Assert.Equal(Zone.Library, In(game, aura));
        As(game, Trick("{1}", "Instant") with { Subtypes = ["Arcane"] }, "{1}");
        Assert.Equal((Zone.Hand, "Holy Strength,Pacifism:1", true), (In(game, aura), Asked(game), Shuffled(game)));
        Wants(game, "Holy Strength");
        As(game, Creature("Ghost", type: "Spirit", cost: "{W}"), "{W}");
        Assert.Equal("Holy Strength,Pacifism", HandOf(game));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Rushed_Rebirth_replaces_a_creature_that_dies_this_turn_with_a_lesser_one(bool now, bool theirs)
    {
        var game = Start(new Do("Target|Ox"));
        var target = Put(game, Creature("Target", cost: "{1}{G}"), theirs ? P1 : P0);
        var ox = Top(game, Creature("Ox", cost: "{G}"));
        Top(game, Creature("Same", cost: "{1}{G}"));
        Play(game, "Rushed Rebirth", "{B}{G}");
        if (!now) Turn(game, P1);
        Dies(game, Mine(game, name: "Else"));
        Assert.Equal(Zone.Library, In(game, ox));
        Dies(game, target);
        Assert.Equal(now ? Zone.Battlefield : Zone.Library, In(game, ox));
        if (now) Assert.Equal((true, P0, "Ox:1", true), (Tapped(game, ox), Whose(game, ox), Asked(game), Shuffled(game)));
    }

    [Fact]
    public void Threats_Around_Every_Corner_finds_a_basic_for_each_face_down_permanent_of_yours()
    {
        var game = Start();
        Deck(game, "Ox:3 Elk:3");
        Play(game, "Threats Around Every Corner", "{3}{G}");
        Assert.Equal((1, 1, 1, true), (FaceDowns(game, P0), On(game, "Forest"), game.P0().Graveyard.Count, Tapped(game, Id(game, "Forest"))));
        Theirs(game, () => Cast(game, "Soul Summons", P1));
        Assert.Equal((1, 1, false), (On(game, "Forest"), FaceDowns(game, P1), Shuffled(game, P1)));
        Cast(game, "Soul Summons");
        int Forests() => game.State.Battlefield.Count(x => x.Card.Name == "Forest" && !x.FaceDown);
        Assert.Equal((2, 2, true), (FaceDowns(game, P0), Forests(), Shuffled(game)));
        Mine(game);
        Settle(game);
        Assert.Equal(2, Forests());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tiamat_cast_finds_five_different_dragons(bool cast)
    {
        var game = Start();
        foreach (var name in new[] { "Bear:2", "Tiamat", "E:5", "D:5", "C:5", "B:5", "A:5", "A:5" })
            if (name == "Tiamat") Top(game, name);
            else Top(game, Creature(name.Split(':')[0], type: name == "Bear:2" ? "Bear" : "Dragon"));
        var it = cast ? Play(game, "Tiamat", "{2}{W}{U}{B}{R}{G}") : Enter(game, "Tiamat");
        Assert.Equal("7/7 Flying", Is(game, it));
        Assert.Equal((cast ? "A,B,C,D,E" : "", cast), (HandOf(game), Shuffled(game)));
    }

    [Fact]
    public void Grand_Warlord_Radha_makes_mana_that_lasts_the_turn_for_each_attacker()
    {
        var game = Start();
        var mine = Mine(game);
        Mine(game, name: "Home");
        var it = Play(game, "Grand Warlord Radha", "{2}{R}{G}");
        Assert.Equal("3/4 Haste", Is(game, it));
        Foe(game);
        Pool(game, "");
        Declare(game, it, mine);
        Assert.Equal((2, 0), (game.P0().Pool.Total, game.P0().Pool.Total - game.P0().Pool.Of(Color.Red) - game.P0().Pool.Of(Color.Green)));
        Strike(game);
        Go(game, Step.Main2);
        Go(game, Step.End);
        Assert.Equal(2, game.P0().Pool.Total);
        Turn(game, P1);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Grand_Warlord_Radha_lets_you_mix_the_colors()
    {
        var made = new HashSet<string>();
        foreach (var words in new[] { "R,R", "R,G", "G,G" })
        {
            var game = Start();
            Mine(game);
            var it = Put(game, "Grand Warlord Radha");
            foreach (var word in words.Split(',')) Of(game).Words.Enqueue(word == "R" ? "red" : "green");
            Declare(game, it, Id(game, "Mine"));
            made.Add(Pooled(game));
        }
        Assert.Equal("GG,RG,RR", string.Join(",", made.Order()));
    }

    [Fact]
    public void Genji_Glove_gives_one_more_combat_in_the_first()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var other = Mine(game, name: "Other");
        var it = Play(game, "Genji Glove", "{5}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("2/2 DoubleStrike", Is(game, mine));
        foreach (var raid in new[] { "Mine", "Mine", "Mine" }) Of(game).Raids.Enqueue(raid);
        game.PlayTurn(P0);
        Assert.Equal((12, 1, 2, true), (Life(game, P1), Of(game).Raids.Count, Steps(game).Split("BeginCombat").Length - 1, Tapped(game, mine)));
        Of(game).Raids.Clear();
        foreach (var raid in new[] { "Other", "Mine" }) Of(game).Raids.Enqueue(raid);
        game.PlayTurn(P0);
        Assert.Equal((10, 1, true), (Life(game, P1), Of(game).Raids.Count, Tapped(game, other)));
    }

    [Fact]
    public void Yedora_plants_your_dead_as_Forests_under_their_owners_control()
    {
        var game = Start();
        var it = Play(game, "Yedora, Grave Gardener", "{4}{G}");
        Assert.Equal("5/5", PT(game, it));
        var craghorn = Put(game, "Battering Craghorn");
        Dies(game, craghorn);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Forest", "G"), (In(game, craghorn), game.State.Object(craghorn).FaceDown, Looks(game, craghorn), TapsFor(game, craghorn)));
        Tire(game, craghorn);
        Unmask(game, craghorn, "{1}{R}{R}");
        Assert.Equal("3/1 Red Creature Beast Goat", Looks(game, craghorn));
        var foe = Foe(game);
        Dies(game, foe);
        Dies(game, Token(game));
        Assert.Equal((Zone.Graveyard, 0), (In(game, foe), FaceDowns(game, P0)));
        var lent = Foe(game, name: "Lent");
        Taken(game, lent, P0);
        Dies(game, lent);
        Assert.Equal((Zone.Battlefield, P1), (In(game, lent), Whose(game, lent)));
        Wants(game, "", yes: false);
        var mine = Mine(game);
        Dies(game, mine);
        Dies(game, it);
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, it));
    }

    [Fact]
    public void Amy_Rose_takes_up_an_equipment_and_lends_another_attacker_her_power()
    {
        var game = Start(new Do("Foe|Mine"));
        var mine = Mine(game);
        Mine(game, name: "Home");
        var foe = Foe(game);
        var sword = Wear(game, "Short Sword", foe, P1);
        Put(game, "Short Sword");
        var it = Play(game, "Amy Rose", "{2}{R}{W}");
        Assert.Equal("3/3 Haste", Is(game, it));
        Wants(game, "Mine");
        Declare(game, it, mine);
        Assert.Equal(2, Offers(game).Count(x => x is "Short Sword,Short Sword:1" or "Mine:1"));
        Assert.Equal(("4/4", "6/2", 1), (PT(game, it), PT(game, mine), game.State.Battlefield.Count(x => x.AttachedTo == it)));
        Turn(game, P1);
        Assert.Equal(("4/4", "2/2"), (PT(game, it), PT(game, mine)));
        Assert.Equal(P1, Whose(game, sword));
    }

    [Fact]
    public void Amy_Rose_may_take_no_equipment_and_help_nobody()
    {
        var game = Start();
        var (mine, it) = (Mine(game), Put(game, "Amy Rose"));
        Put(game, "Short Sword");
        Aim(game, "", "");
        Declare(game, it, mine);
        Assert.Equal(("3/3", "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData("{3}{W}")]
    [InlineData("{3}{B}")]
    public void US_Agent_brings_his_sturdy_shield(string mana)
    {
        var game = Start(new Do("Mine"));
        var it = As(game, "U.S.Agent, John Walker", mana);
        var shield = Assert.Single(Tokens(game));
        Assert.Equal(("4/4", "Sturdy Shield", "Colorless Artifact Equipment", it), (PT(game, it), shield.Card.Name, Looks(game, shield.Id), shield.AttachedTo));
        var mine = Mine(game);
        Pay(game, shield.Id, "{2}", "equip");
        Assert.Equal(("3/2", "3/4"), (PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ogre_Geargrabber_borrows_an_equipment_that_falls_off_when_control_is_lost(bool early)
    {
        var game = Start(new Do("Short Sword"));
        var foe = Foe(game);
        var sword = Wear(game, "Short Sword", foe, P1);
        Put(game, "Genji Glove");
        var it = Play(game, "Ogre Geargrabber", "{4}{R}{R}");
        Declare(game, it);
        Assert.Equal((P0, "5/5", "2/2", "Short Sword:1"), (Whose(game, sword), PT(game, it), PT(game, foe), Asked(game)));
        if (early)
        {
            Wants(game, "Short Sword", P1);
            Cast(game, "Word of Seizing", P1);
        }
        else Turn(game, P1);
        Settle(game);
        Assert.Equal((P1, "4/4", null), (Whose(game, sword), PT(game, it), game.State.Object(sword).AttachedTo));
    }

    [Fact]
    public void Irma_becomes_another_of_yours_and_keeps_her_name_and_ability()
    {
        var game = Start(new Do("Mine"));
        Mine(game, 3, 3, keywords: "Flying");
        Mine(game, 5, 5, "Huge");
        Foe(game);
        var it = Play(game, "Irma, Part-Time Mutant", "{2}{U}");
        Assert.Equal("1/1", PT(game, it));
        Go(game, Step.BeginCombat);
        Assert.Equal(("4/4 Flying", "Huge,Mine:1"), (Is(game, it), Asked(game)));
        Assert.Equal("Irma, Part-Time Mutant", Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("4/4 Flying", Is(game, it));
        Wants(game, "Huge");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("7/7", 2), (Is(game, it), Counters(game, it)));
        Aim(game, "");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("8/8", "Irma, Part-Time Mutant"), (PT(game, it), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
    }

    [Fact]
    public void Dread_Slaver_raises_what_it_killed_as_a_black_zombie()
    {
        var game = Start();
        var it = Play(game, "Dread Slaver", "{3}{B}{B}");
        Assert.Equal("3/5", PT(game, it));
        var (foe, other, hurt) = (Foe(game), Foe(game, name: "Other"), Foe(game, 5, 5, "Hurt"));
        Hit(game, it, foe, 2);
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), Whose(game, foe)));
        Assert.Equal("2/2 Black Green Creature Bear Zombie", Looks(game, foe));
        Dies(game, other);
        Hit(game, it, hurt, 1);
        Turn(game, P1);
        Dies(game, hurt);
        Assert.Equal("Graveyard,Graveyard", Zones(game, other, hurt));
        Assert.Equal("2/2 Black Green Creature Bear Zombie", Looks(game, foe));
    }

    [Fact]
    public void Reflector_Mage_bounces_a_creature_and_bars_its_name_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Reflector Mage", "{1}{W}{U}");
        Assert.Equal(("2/3", Zone.Hand, "Foe:1"), (PT(game, it), In(game, foe), Asked(game)));
        var (twin, other, own) = (Held(game, Creature("Foe"), P1), Held(game, Creature("Rest"), P1), Held(game, Creature("Foe")));
        Assert.True(CanCast(game, own));
        Turn(game, P1);
        Assert.Equal((false, false, true), (CanCast(game, foe, P1), CanCast(game, twin, P1), CanCast(game, other, P1)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal((true, true), (CanCast(game, foe, P1), CanCast(game, twin, P1)));
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Greasefang_borrows_a_vehicle_from_the_graveyard_until_your_end_step()
    {
        var game = Start(new Do("Smuggler's Copter"));
        var it = Play(game, "Greasefang, Okiba Boss", "{1}{W}{B}");
        Assert.Equal("4/3", PT(game, it));
        var copter = Grave(game, "Smuggler's Copter");
        Grave(game, "Short Sword");
        Grave(game, "Smuggler's Copter", P1);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Graveyard, In(game, copter));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((Zone.Battlefield, true, "Smuggler's Copter:1"), (In(game, copter), Has(game, copter, "Haste"), Asked(game)));
        Go(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, copter));
    }

    [Fact]
    public void Gerrard_brings_back_what_died_with_him_this_turn()
    {
        var game = Start();
        var old = Mine(game, name: "Old");
        Dies(game, old);
        Turn(game, P1);
        Turn(game, P0);
        var it = Play(game, "Gerrard, Weatherlight Hero", "{2}{R}{W}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        var (mine, stone, charm, foe) = (Mine(game), Stone(game), Charm(game), Foe(game));
        foreach (var x in new[] { mine, stone, charm, foe }) Dies(game, x);
        var binned = Grave(game, Creature("Binned"));
        var last = Mine(game, name: "Last");
        game.MoveToZone(last, Zone.Graveyard);
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard,Graveyard,Graveyard,Graveyard,Exile", Zones(game, mine, stone, last, charm, foe, binned, old, it));
    }

    [Fact]
    public void Confusion_in_the_Ranks_swaps_what_enters_for_another_of_its_type()
    {
        var game = Start(new Do("Foe"), new Do("Stone"));
        var foe = Foe(game);
        var (rock, stone) = (Stone(game, P1, "Rock"), Stone(game));
        Stone(game, name: "Flint");
        var it = Play(game, "Confusion in the Ranks", "{3}{R}{R}");
        Assert.Equal(P0, Whose(game, it));
        var cast = As(game, Creature("Cast", cost: "{G}"), "{G}");
        Assert.Equal((P1, P0), (Whose(game, cast), Whose(game, foe)));
        Dies(game, cast);
        Theirs(game, () =>
        {
            var gem = As(game, Thing("Gem", "{1}", "Artifact"), "{1}", by: P1);
            Assert.Equal((P0, P1, P1), (Whose(game, gem), Whose(game, stone), Whose(game, rock)));
            Assert.Equal("Flint,Stone:1", Asked(game, P1));
        });
        PlayLand(game, "Forest");
        Assert.Equal(1, On(game, "Forest"));
    }

    [Fact]
    public void Confusion_in_the_Ranks_goes_for_their_enchantment_itself()
    {
        var game = Start();
        var charm = Charm(game, P1);
        var it = Play(game, "Confusion in the Ranks", "{3}{R}{R}");
        Assert.Equal((P1, P0), (Whose(game, it), Whose(game, charm)));
    }

    [Fact]
    public void Cataclysmic_Gearhulk_leaves_each_player_one_of_each_type()
    {
        var game = Start(new Do("Stone|Mine|Charm|Walker"), new Do("Second|Rock|Aura"));
        foreach (var name in new[] { "Stone", "Pebble" }) Stone(game, name: name);
        foreach (var name in new[] { "Mine", "Extra" }) Mine(game, name: name);
        foreach (var name in new[] { "Charm", "Spare" }) Charm(game, name: name);
        foreach (var name in new[] { "Walker", "Runner" }) Walker(game, name: name);
        foreach (var name in new[] { "Foe", "Second" }) Foe(game, name: name);
        Stone(game, P1, "Rock");
        Put(game, "Darksteel Citadel", P1);
        var it = Play(game, "Cataclysmic Gearhulk", "{3}{W}{W}");
        Put(game, "Forest");
        Assert.Equal("Charm,Forest,Mine,Stone,Walker", Alive(game));
        Assert.Equal("Darksteel Citadel,Rock,Second", Alive(game, P1));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal((5, 1), (game.Log.OfType<Sacrificed>().Count(x => x.Player == P0), game.Log.OfType<Sacrificed>().Count(x => x.Player == P1)));
    }

    [Fact]
    public void Cataclysmic_Gearhulk_can_be_kept_as_the_artifact()
    {
        var game = Start(new Do("Cataclysmic Gearhulk"));
        var stone = Stone(game);
        var it = Play(game, "Cataclysmic Gearhulk", "{3}{W}{W}");
        Assert.Equal(("4/5 Vigilance", Zone.Graveyard), (Is(game, it), In(game, stone)));
    }

    [Theory]
    [InlineData(3, 0, 2)]
    [InlineData(0, 3, 0)]
    [InlineData(1, 3, -1)]
    public void Tyrant_of_Discord_wrecks_permanents_until_a_land_is_hit(int lands, int others, int left)
    {
        var orders = new HashSet<int>();
        for (var seed = 0; seed < 20; seed++)
        {
            var game = Start();
            Mine(game);
            for (var i = 0; i < seed; i++) game.Rng.Next();
            Lands(game, "Plains", lands, P1);
            for (var i = 0; i < others; i++) Foe(game, name: $"F{i}");
            var it = Play(game, "Tyrant of Discord", "{4}{R}{R}{R}");
            Assert.Equal(("7/7", "Mine,Tyrant of Discord"), (PT(game, it), Alive(game)));
            var alive = Alive(game, P1);
            orders.Add(alive == "" ? 0 : alive.Split(',').Length);
            Assert.Equal(Math.Max(lands - 1, 0), On(game, "Plains", P1));
        }
        if (left >= 0) Assert.Equal(left, Assert.Single(orders));
        else Assert.True(orders.Count > 2);
    }

    [Fact]
    public void Galion_lends_another_creature_his_size()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 1, 1);
        Mine(game, name: "Other");
        Foe(game);
        var it = Play(game, "Galion, Elvenking's Butler", "{2}{G}{G}");
        Count(game, it, "+1/+1", 1);
        Count(game, mine, "+1/+1", 2);
        Declare(game, it);
        Assert.Equal(("5/5", "7/7", "Mine,Other:1"), (PT(game, it), PT(game, mine), Asked(game)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("7/7", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, mine));
    }

    [Theory]
    [InlineData("History of Benalia+The Eldest Reborn", 1, 1, 2)]
    [InlineData("History of Benalia", 1, 2, 1)]
    [InlineData("", 2, 2, 0)]
    public void Garnet_turns_lore_back_for_counters(string sagas, int benalia, int eldest, int counters)
    {
        var game = Start();
        var it = Play(game, "Garnet, Princess of Alexandria", "{G}{W}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        ObjectId[] all = [Put(game, "History of Benalia"), Put(game, "The Eldest Reborn"), Put(game, "History of Benalia", P1)];
        foreach (var x in all) Count(game, x, "lore", 2 - Counters(game, x, "lore"));
        Aim(game, sagas);
        Declare(game, it);
        Assert.Equal(($"{benalia},{eldest},2", counters), (Counted(game, "lore", all), Counters(game, it)));
        Assert.Equal("History of Benalia,The Eldest Reborn:2", Asked(game));
    }

    [Fact]
    public void Sigardas_Vanguard_gives_creatures_of_different_powers_double_strike()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 1, 1), Mine(game, 2, 2, "Other"), Foe(game, 2, 3), Mine(game, 4, 4, "Big")];
        Aim(game, "Mine+Other");
        var it = Play(game, "Sigarda's Vanguard", "{4}{W}");
        string Striking() => string.Concat(all.Append(it).Select(x => Has(game, x, "DoubleStrike") ? 1 : 0));
        Assert.Equal(("3/3 Flash,Flying", "11000"), (Is(game, it), Striking()));
        Turn(game, P1);
        Assert.Equal("00000", Striking());
        Turn(game, P0);
        Aim(game, "Foe+Big+Sigarda's Vanguard");
        Declare(game, it);
        Assert.Equal("00111", Striking());
    }

    [Fact]
    public void Sigardas_Vanguard_doesnt_take_two_of_the_same_power()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, 2, 4, "Other"), Foe(game, 2, 3), Mine(game, 4, 4, "Big")];
        Put(game, "Sigarda's Vanguard");
        Settle(game);
        var powers = all.Where(x => Has(game, x, "DoubleStrike")).Select(x => Now(game, x).Power).ToList();
        Assert.NotEmpty(powers);
        Assert.Equal(powers.Distinct().Count(), powers.Count);
    }

    [Theory]
    [InlineData("charge", "Other", 1, 0)]
    [InlineData("+1/+1", "Other", 0, 1)]
    [InlineData("+1/+1", "Mine", 0, 2)]
    public void Aven_Courier_spreads_a_kind_of_counter_to_what_lacks_it(string kind, string target, int charge, int plus)
    {
        var game = Start(new Do(target));
        var (mine, other, stone) = (Mine(game), Mine(game, name: "Other"), Stone(game));
        Count(game, mine, "+1/+1", 2);
        Count(game, stone, "charge", 1);
        Count(game, Foe(game), "stun", 1);
        var it = Play(game, "Aven Courier", "{1}{U}");
        Assert.Equal("1/1 Flying", Is(game, it));
        Words(game, P0, kind);
        Declare(game, it);
        var aimed = target == "Mine" ? mine : other;
        Assert.Equal((charge, plus), (Counters(game, aimed, "charge"), Counters(game, aimed)));
        Assert.Contains("Aven Courier,Mine,Other,Stone:1", Offers(game));
    }

    [Fact]
    public void Gatta_and_Luzzu_turn_damage_to_a_creature_into_counters_for_the_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 3, 3));
        var it = Play(game, "Gatta and Luzzu", "{2}{W}");
        Assert.Equal(("1/1 Flash", "Gatta and Luzzu,Mine,Other:1"), (Is(game, it), Asked(game)));
        Hit(game, foe, mine, 3);
        Hit(game, foe, mine, 1);
        Hit(game, foe, other, 1);
        Assert.Equal(("6/6", 0, 1), (PT(game, mine), Damage(game, mine), Damage(game, other)));
        Turn(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal((4, 1), (Counters(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Capricious_Efreet_destroys_one_of_its_targets_at_random()
    {
        var hit = new HashSet<string>();
        for (var seed = 0; seed < 25; seed++)
        {
            var game = Start(new Do("Mine|Foe|Rock"));
            var it = Play(game, "Capricious Efreet", "{4}{R}{R}");
            Assert.Equal("6/4", PT(game, it));
            ObjectId[] all = [Mine(game), Foe(game), Stone(game, P1, "Rock"), Foe(game, name: "Safe"), Put(game, "Forest"), Put(game, "Plains", P1)];
            for (var i = 0; i < seed; i++) game.Rng.Next();
            Turn(game, P0, Step.Upkeep);
            var gone = all.Where(x => In(game, x) == Zone.Graveyard).ToList();
            hit.Add(game.State.Object(Assert.Single(gone)).Card.Name);
            Assert.Equal("Capricious Efreet,Mine:1;Foe,Rock,Safe:2", string.Join(";", Offers(game)));
        }
        Assert.Equal("Foe,Mine,Rock", string.Join(",", hit.Order()));
    }

    [Fact]
    public void Capricious_Efreet_may_have_to_destroy_your_own()
    {
        var game = Start();
        var it = Put(game, "Capricious Efreet");
        var foe = Foe(game);
        Aim(game, "Capricious Efreet", "");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Hall_of_Gemstone_has_lands_make_the_color_chosen_in_each_upkeep()
    {
        var game = Start(new Do(says: "red"), new Do(says: "blue"));
        var it = Play(game, "Hall of Gemstone", "{1}{G}{G}");
        var (forest, plains, citadel, elf) = (Put(game, "Forest"), Put(game, "Plains", P1), Put(game, "Darksteel Citadel"), Put(game, "Llanowar Elves"));
        string All() => string.Join(",", TapsFor(game, forest), TapsFor(game, plains), TapsFor(game, citadel), TapsFor(game, elf));
        Assert.Equal("G,W,C,G", All());
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("U,U,C,G", All());
        Turn(game, P0);
        Assert.Equal("G,W,C,G", All());
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("R,R,C,G", All());
        game.Emit(new Untapped(forest));
        Assert.Equal("R", Makes(game, forest, Color.Red));
        Dies(game, it);
        Assert.Equal("R,R,C,G", All());
    }

    [Theory]
    [InlineData(20, "draw", 1, 19, 20, false)]
    [InlineData(20, "exile", 0, 20, 19, true)]
    [InlineData(13, "", 1, 12, 19, true)]
    public void Disciple_of_Perdition_does_one_thing_or_both_at_thirteen_life(int life, string mode, int hand, int ours, int theirs, bool exiled)
    {
        var game = Start();
        var it = Play(game, "Disciple of Perdition", "{1}{B}");
        Assert.Equal("1/3", PT(game, it));
        var (shock, own) = (Grave(game, "Shock", P1), Grave(game, "Shock"));
        Gain(game, life - 20);
        if (mode != "") Words(game, P0, mode);
        Dies(game, it);
        Assert.Equal((hand, $"{ours}:{theirs}", exiled ? Zone.Exile : Zone.Graveyard, Zone.Graveyard), (Hand(game), Lives(game), In(game, shock), In(game, own)));
    }

    [Theory]
    [InlineData("A", "A")]
    [InlineData("B", "B,C")]
    public void Fight_or_Flight_lets_only_the_pile_they_choose_attack(string choice, string attackers)
    {
        var game = Start();
        var it = Play(game, "Fight or Flight", "{3}{W}");
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        Turn(game, P1);
        Aim(game, "A");
        Words(game, P1, choice);
        Combat(game, Step.BeginCombat, foes);
        var late = Foe(game, name: "Late");
        Combat(game, Step.DeclareAttackers, [.. foes, late]);
        Assert.Equal(attackers, string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name)));
        Strike(game);
        Turn(game, P0);
        var mine = Mine(game);
        Assert.Equal("Mine", Declare(game, mine));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(2, "Three,Four")]
    [InlineData(3, "Four")]
    [InlineData(0, "Two,Three,Four")]
    public void Rumbling_Ruin_keeps_the_weak_from_blocking(int counters, string blockers)
    {
        var game = Start();
        var (mine, second, third) = (Mine(game), Mine(game, name: "Second"), Mine(game, name: "Third"));
        if (counters > 0) Count(game, mine, "+1/+1", counters - 1);
        if (counters > 0) Count(game, second, "+1/+1", 1);
        Count(game, Stone(game), "+1/+1", 5);
        ObjectId[] foes = [Foe(game, 2, 2, "Two"), Foe(game, 3, 3, "Three"), Foe(game, 4, 4, "Four")];
        var it = Play(game, "Rumbling Ruin", "{5}{R}");
        Assert.Equal("6/6", PT(game, it));
        Count(game, third, "+1/+1", 4);
        Declare(game, mine, second, third);
        Assert.Equal(blockers, Blocks(game, (foes[0], mine), (foes[1], second), (foes[2], third)));
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(2, 0, 1)]
    public void Shelinda_strengthens_the_smaller_newcomer_or_herself(int power, int onIt, int onHer)
    {
        var game = Start();
        var it = Play(game, "Shelinda, Yevon Acolyte", "{G}{W}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        var foe = Come(game, Creature("Foe", 1, 1), P1);
        var mine = As(game, Creature("Mine", power, 2, cost: "{G}"), "{G}");
        Assert.Equal((onIt, onHer, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
    }

    [Theory]
    [InlineData(3, 3, 1, 0)]
    [InlineData(3, 4, 0, 1)]
    [InlineData(0, 4, 0, 0)]
    public void Primal_Empathy_draws_with_the_greatest_power_and_strengthens_without(int mine, int theirs, int hand, int counters)
    {
        var game = Start(new Do("Small"));
        Play(game, "Primal Empathy", "{1}{G}{U}");
        if (mine > 0) Mine(game, mine, 3);
        var small = mine > 0 ? Mine(game, 1, 1, "Small") : Stone(game);
        var foe = Foe(game, theirs, 4);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((hand, counters, 0), (Hand(game), Counters(game, small), Counters(game, foe)));
        if (counters > 0) Assert.Equal("Mine,Small:1", Asked(game));
    }

    [Theory]
    [InlineData(true, false, 1, 0)]
    [InlineData(false, false, 0, 1)]
    [InlineData(true, true, 0, 1)]
    public void Trade_Route_Envoy_draws_for_a_counter_or_gets_one(bool counter, bool stopped, int hand, int counters)
    {
        var game = Start();
        Count(game, counter ? Mine(game) : Foe(game), "+1/+1", 1);
        Count(game, Stone(game), "charge", 1);
        if (stopped) Put(game, "Maralen of the Mornsong");
        var it = Play(game, "Trade Route Envoy", "{3}{G}");
        Assert.Equal((hand, counters, counters == 0 ? "4/3" : "5/4"), (Hand(game), Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Marcus_draws_for_those_with_counters_and_gives_the_others_one()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Marcus, Mutant Mayor", "{3}{G}{U}");
        Assert.Equal("4/4 Trample,Vigilance", Is(game, it));
        Fight(game, [mine, other]);
        Assert.Equal((1, "1,1,0"), (Hand(game), Counted(game, "+1/+1", mine, other, it)));
        Hit(game, Foe(game), P0, 2);
        Hit(game, mine, P1, 2, false);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Bogardan_Phoenix_returns_once_with_a_death_counter()
    {
        var game = Start();
        var it = Play(game, "Bogardan Phoenix", "{2}{R}{R}{R}");
        Assert.Equal("3/3 Flying", Is(game, it));
        Taken(game, it, P1);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1, 1), (In(game, it), Whose(game, it), Counters(game, it, "death")));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("Ox:2", "{2}", true, true)]
    [InlineData("Ox:3", "{2}", true, false)]
    [InlineData("Ox:2", "{2}", false, false)]
    public void Powerbalance_casts_the_top_card_that_costs_what_their_spell_does(string top, string cost, bool yes, bool cast)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Powerbalance", "{R}{R}");
        var ox = Deck(game, top)[0];
        As(game, Trick("{2}", "Instant"), "{2}");
        Assert.Equal(Zone.Library, In(game, ox));
        Spell(game, cost, by: P1);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Library, 1), (In(game, ox), game.State.Player(P1).Graveyard.Count));
        if (!cast) Assert.Equal(ox, game.P0().Library[0]);
        Assert.Equal(yes, game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(ox)));
        Assert.Equal(cast, game.Log.OfType<SpellCast>().Any(x => x.Item.Source == ox));
    }

    [Theory]
    [InlineData("{B}", 22)]
    [InlineData("{R}", 22)]
    [InlineData("{B} {R}", 24)]
    [InlineData("{B}{R}", 24)]
    [InlineData("{G}", 20)]
    public void Dega_Sanctuary_heals_you_for_black_and_red(string costs, int life)
    {
        var game = Start();
        Play(game, "Dega Sanctuary", "{2}{W}");
        foreach (var cost in costs.Split(' ')) Charm(game, cost: cost);
        Charm(game, P1, cost: "{B}{R}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("{G}", 19)]
    [InlineData("{W}", 19)]
    [InlineData("{G} {W}", 17)]
    [InlineData("{G}{W}", 17)]
    [InlineData("{B}", 20)]
    public void Necra_Sanctuary_bleeds_a_player_for_green_and_white(string costs, int life)
    {
        var game = Start(new Do("P1"));
        Play(game, "Necra Sanctuary", "{2}{B}");
        foreach (var cost in costs.Split(' ')) Charm(game, cost: cost);
        Charm(game, P1, cost: "{G}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal($"20:{life}", Lives(game));
        if (life < 20) Assert.Equal("P0,P1:1", Asked(game));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Arden_Angel_comes_back_on_a_one(int roll, bool back)
    {
        var game = Start();
        var it = Play(game, "Arden Angel", "{4}{W}{W}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var before = game.Rng.Copy().Next(1, 1000);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(before, game.Rng.Copy().Next(1, 1000));
        Dies(game, it);
        Load(game, 4, roll);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Prismari_Pianist_makes_three_elementals_for_a_big_spell()
    {
        var game = Start();
        var it = Play(game, "Prismari Pianist", "{1}{R}{R}");
        Assert.Equal("2/1", PT(game, it));
        Spell(game, "{4}");
        Assert.Equal("1/1 Blue Red Creature Elemental", Made(game));
        Spell(game, "{5}", "Sorcery");
        Assert.Equal(4, Tokens(game).Count);
        As(game, Creature("Ox", cost: "{5}"), "{5}");
        Spell(game, "{5}", by: P1);
        Assert.Equal((4, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Of(game).Numbers.Enqueue(4);
        As(game, "Blaze", "{4}{R}");
        Assert.Equal(7, Tokens(game).Count);
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(9, 0)]
    public void Farideh_flies_on_a_roll_and_draws_on_a_ten(int roll, int hand)
    {
        var game = Start();
        Foe(game);
        var it = Play(game, "Farideh, Devil's Chosen", "{2}{U}{R}");
        var rift = Put(game, "Underdark Rift");
        Assert.Equal("3/3", Is(game, it));
        Load(game, 10, roll);
        Act(game, rift, "{5}");
        Assert.Equal(("3/3 Flying,Menace", hand), (Is(game, it), Hand(game)));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, it));
    }

    [Theory]
    [InlineData("Ox:3", true, Zone.Battlefield)]
    [InlineData("Ox:2", true, Zone.Hand)]
    [InlineData("Ox:3", false, Zone.Hand)]
    [InlineData("Plains", true, Zone.Hand)]
    public void Yennett_casts_an_odd_card_or_draws_it(string top, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var card = Deck(game, top)[0];
        var it = Play(game, "Yennett, Cryptic Sovereign", "{2}{W}{U}{B}");
        Assert.Equal("3/5 Flying,Menace,Vigilance", Is(game, it));
        Declare(game, it);
        Assert.Equal((zone, zone == Zone.Hand ? 1 : 0, true), (In(game, card), Hand(game), game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(card))));
    }

    [Theory]
    [InlineData(false, "4/4")]
    [InlineData(true, "1/1")]
    public void Festering_Newt_festers_more_with_a_Bogbrew_Witch(bool witch, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Mine(game);
        Put(game, "Bogbrew Witch", witch ? P0 : P1);
        var it = Play(game, "Festering Newt", "{B}");
        Assert.Equal("1/1", PT(game, it));
        Dies(game, it);
        Assert.Equal((size, witch ? "Foe:1" : "Bogbrew Witch,Foe:1"), (PT(game, foe), Asked(game)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("Big", Zone.Graveyard)]
    [InlineData("Aetherplasm", Zone.Battlefield)]
    [InlineData("", Zone.Battlefield)]
    public void Aetherplasm_gives_its_place_in_the_block_to_a_creature_from_the_hand(string card, Zone foes)
    {
        var game = Start();
        var it = Play(game, "Aetherplasm", "{2}{U}{U}");
        var (big, foe) = (Held(game, Creature("Big", 5, 5)), Foe(game, 3, 3));
        Junk(game);
        Turn(game, P1);
        if (card != "") Aim(game, card);
        else foreach (var yes in new[] { true, false }) Of(game).Yes.Enqueue(yes);
        Declare(game, foe);
        Combat(game, Step.DeclareBlockers, [], (it, foe));
        Assert.Equal((card == "Aetherplasm" ? Zone.Battlefield : Zone.Hand, card == "Big" ? Zone.Battlefield : Zone.Hand), (In(game, it), In(game, big)));
        Assert.Equal(card, string.Join(",", game.State.Battlefield.Where(x => x.Blocking == foe).Select(x => x.Card.Name)));
        Strike(game);
        Assert.Equal((20, foes), (Life(game), In(game, foe)));
    }

    [Fact]
    public void Aetherplasm_may_stay()
    {
        var game = Start(new Do(yes: false));
        var (it, foe) = (Put(game, "Aetherplasm"), Foe(game));
        Held(game, Creature("Big", 5, 5));
        Turn(game, P1);
        Declare(game, foe);
        Combat(game, Step.DeclareBlockers, [], (it, foe));
        Assert.Equal(("Aetherplasm", 1), (Alive(game), Hand(game)));
    }

    [Theory]
    [InlineData(false, false, Zone.Battlefield, "20:20")]
    [InlineData(true, false, Zone.Graveyard, "15:20")]
    [InlineData(false, true, Zone.Graveyard, "20:15")]
    public void Aether_Rift_returns_a_discarded_creature_unless_a_player_pays(bool ours, bool theirs, Zone zone, string lives)
    {
        var game = Start(new Do(yes: ours), new Do(yes: theirs));
        Play(game, "Aether Rift", "{1}{R}{G}");
        var ox = Held(game, Creature("Ox"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Hand, In(game, ox));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, lives), (In(game, ox), Lives(game)));
        var junk = Junk(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, lives), (In(game, junk), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, lives), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("Ox:3", true, true)]
    [InlineData("Ox:3", false, false)]
    [InlineData("Gem:1:Artifact", true, true)]
    [InlineData("Karakas", true, true)]
    [InlineData("Rune:1:Instant", true, false)]
    public void Gate_to_the_Aether_opens_for_each_player_in_their_upkeep(string card, bool yes, bool comes)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        Play(game, "Gate to the Aether", "{6}");
        var (ours, theirs) = (Deck(game, card)[0], Deck(game, card, P1)[0]);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((comes ? Zone.Battlefield : Zone.Library, Zone.Library, P1, true), (In(game, theirs), In(game, ours), Whose(game, theirs), game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(theirs))));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(comes ? Zone.Battlefield : Zone.Library, In(game, ours));
    }

    [Theory]
    [InlineData("Ox:3", true, 1)]
    [InlineData("Ox:3", false, 0)]
    [InlineData("Gem:1:Artifact", true, 0)]
    public void Amareth_takes_the_top_card_that_shares_a_type_with_what_entered(string top, bool yes, int hand)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Amareth, the Lustrous", "{3}{G}{W}{U}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var card = Deck(game, top)[0];
        Come(game, Creature("Foe"), P1);
        Assert.Equal(0, Hand(game));
        Come(game, Creature("Mine"));
        Assert.Equal((hand, hand == 1 ? Zone.Hand : Zone.Library, hand == 1), (Hand(game), In(game, card), game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(card))));
    }

    [Theory]
    [InlineData("Mine", "Mine", 16, 2)]
    [InlineData("Raiyuu, Storm's Edge+Mine", "", 15, 1)]
    [InlineData("Bear", "", 18, 1)]
    public void Raiyuu_lets_a_lone_samurai_or_warrior_fight_twice(string first, string second, int life, int combats)
    {
        var game = Start();
        var mine = Mine(game, type: "Warrior");
        Mine(game, name: "Bear");
        var it = Play(game, "Raiyuu, Storm's Edge", "{2}{R}{W}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        foreach (var raid in new[] { first, second, second }) Of(game).Raids.Enqueue(raid);
        game.PlayTurn(P0);
        Assert.Equal((life, combats), (Life(game, P1), Steps(game).Split("BeginCombat").Length - 1));
        if (combats == 2) Assert.False(Tapped(game, mine));
    }

    [Fact]
    public void The_Ghoul_hands_out_rads_when_he_or_a_mutant_dies()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "The Ghoul, Gunslinger", "{1}{B}{B}");
        Assert.Equal("2/3 FirstStrike", Is(game, it));
        int Rads(PlayerId who) => game.State.Player(who).CountersOf("rad");
        Dies(game, Mine(game, type: "Zombie"));
        Assert.Equal((0, 2, 0), (Rads(P0), Rads(P1), Tokens(game).Count));
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Zombie"));
        Dies(game, Put(game, Body("Tok", type: "Zombie") with { IsToken = true }, P0));
        Assert.Equal(2, Rads(P1));
        Wants(game, "P0");
        Dies(game, Mine(game, type: "Mutant"));
        Assert.Equal((2, 2, "Treasure"), (Rads(P0), Rads(P1), Assert.Single(Tokens(game)).Card.Name));
        Dies(game, it);
        Assert.Equal((4, 2), (Rads(P0), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, 0, 4, 2)]
    [InlineData(false, 4, 0, 2)]
    public void Laccolith_Rig_trades_combat_damage_for_damage_to_any_creature(bool yes, int toBlocker, int toOther, int taken)
    {
        var game = Start(new Do("Mine|Other", yes: yes));
        var (mine, foe, other) = (Mine(game, 4, 4), Foe(game, 2, 5), Foe(game, 1, 5, "Other"));
        Play(game, "Laccolith Rig", "{R}");
        Wants(game, "Other", yes: yes);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((toBlocker, toOther, taken), (Damage(game, foe), Damage(game, other), Damage(game, mine)));
        game.Emit(new Untapped(mine));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Ivy_gets_a_copy_of_each_spell_aimed_at_one_other_creature()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ivy, Gleeful Spellthief", "{G}{U}");
        Assert.Equal("2/1 Flying", Is(game, it));
        Cast(game, "Giant Growth");
        Assert.Equal(("5/5", "5/4"), (PT(game, mine), PT(game, it)));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(("5/5", "8/7"), (PT(game, foe), PT(game, it)));
        Wants(game, "Ivy, Gleeful Spellthief");
        Cast(game, "Giant Growth");
        Assert.Equal("11/10", PT(game, it));
        Wants(game, "Mine|Foe");
        Cast(game, "Stand Together");
        Assert.Equal("11/10", PT(game, it));
        Wants(game, "Mine");
        Cast(game, "Holy Strength");
        Assert.Equal(("12/12", "Holy Strength", it), (PT(game, it), Assert.Single(Tokens(game)).Card.Name, Tokens(game)[0].AttachedTo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pitchstone_Wall_gives_itself_up_for_a_discarded_card(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Pitchstone Wall", "{2}{R}");
        Assert.Equal("2/5 Defender", Is(game, it));
        Assert.Equal("", Declare(game, it));
        Junk(game, P1);
        Cast(game, "One with Nothing", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var junk = Junk(game);
        Cast(game, "One with Nothing");
        Assert.Equal(yes ? "Graveyard,Hand" : "Battlefield,Graveyard", Zones(game, it, junk));
    }

    [Theory]
    [InlineData("Ox:2", true, true)]
    [InlineData("Ox:3", true, false)]
    [InlineData("Ox:2", false, false)]
    public void Counterbalance_counters_what_costs_as_much_as_your_top_card(string top, bool yes, bool countered)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Counterbalance", "{U}{U}");
        var ox = Deck(game, top)[0];
        Spell(game, "{2}");
        Assert.Empty(game.Log.OfType<Countered>());
        Spell(game, "{2}", by: P1);
        Assert.Equal((countered, ox, yes), (game.Log.OfType<Countered>().Any(), game.P0().Library[0], game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(ox))));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Counterbalance_reckons_with_the_X_that_was_paid(int x, bool countered)
    {
        var game = Start(new Do(), new Do("P0"));
        Put(game, "Counterbalance");
        Deck(game, "Ox:2");
        Of(game, P1).Numbers.Enqueue(x);
        Theirs(game, () => As(game, "Blaze", $"{{{x}}}{{R}}", by: P1));
        Assert.Equal((countered, countered ? 20 : 20 - x), (game.Log.OfType<Countered>().Any(), Life(game)));
    }

    [Fact]
    public void Noosegraf_Mob_lets_a_zombie_out_with_each_spell_until_it_is_empty()
    {
        var game = Start();
        var it = Play(game, "Noosegraf Mob", "{4}{B}{B}");
        Assert.Equal(("5/5", 0), (PT(game, it), Tokens(game).Count));
        Spell(game, "{1}", by: P1);
        Assert.Equal(("4/4", "2/2 Black Creature Zombie", 0), (PT(game, it), Made(game), Tokens(game, P1).Count));
        Spell(game, "{1}");
        Assert.Equal(("3/3", 2), (PT(game, it), Tokens(game).Count));
        Put(game, "Glorious Anthem");
        Times(4, () => Spell(game, "{1}"));
        Assert.Equal(("1/1", 5), (PT(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData(2, true, "3/3")]
    [InlineData(1, true, "2/2")]
    [InlineData(2, false, "2/2")]
    public void Unassuming_Sage_can_buy_a_sorcerer_role(int lands, bool yes, string size)
    {
        var game = Start(new Do(yes: yes));
        var card = Held(game, "Unassuming Sage");
        Assert.False(For(game, card, "{W}"));
        Lands(game, "Plains", lands);
        var it = As(game, card, "{1}{W}");
        Assert.Equal((size, size == "3/3" ? 2 : 0), (PT(game, it), game.State.Battlefield.Count(x => x.Tapped)));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(size == "3/3" ? "1" : "", Scried(game));
        if (size == "3/3") Assert.Equal(it, Assert.Single(Tokens(game)).AttachedTo);
    }

    [Theory]
    [InlineData(2, true, 3)]
    [InlineData(1, true, 0)]
    [InlineData(2, false, 0)]
    public void Wolf_of_Devils_Breach_throws_a_card_at_a_creature(int lands, bool yes, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 5, 5);
        Walker(game, owner: P1);
        var it = Play(game, "Wolf of Devil's Breach", "{3}{R}{R}");
        Assert.Equal("5/5", PT(game, it));
        Lands(game, "Mountain", lands);
        var ox = Held(game, Creature("Ox", cost: "{2}{G}"));
        Declare(game, it);
        Assert.Equal((damage, damage > 0 ? Zone.Graveyard : Zone.Hand, damage > 0 ? 2 : 0), (Damage(game, foe), In(game, ox), game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped)));
        Assert.Contains("Foe,Walker,Wolf of Devil's Breach:1", Offers(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hikari_hides_until_the_end_step_with_a_spirit_or_arcane_spell(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Hikari, Twilight Guardian", "{3}{W}{W}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        As(game, Creature("Ghost", type: "Spirit", cost: "{W}"), "{W}");
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, it));
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        As(game, Trick("{1}", "Instant") with { Subtypes = ["Arcane"] }, "{1}");
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true, false, 20, 1)]
    [InlineData(false, false, 18, 2)]
    [InlineData(true, true, 20, 2)]
    public void Cloak_of_Confusion_trades_an_unblocked_creatures_damage_for_a_card(bool yes, bool blocked, int life, int hand)
    {
        var game = Start(new Do("Mine", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, name: "Other");
        Play(game, "Cloak of Confusion", "{1}{B}");
        Assert.Equal("Mine,Other:1", Asked(game));
        Times(2, () => Junk(game, P1));
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal((life, hand), (Life(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mind_Raker_processes_an_exiled_card_for_a_discard(bool yes)
    {
        var game = Start(new Do("A", yes: yes));
        var (a, b, own) = (Put(game, Creature("A"), P1, Zone.Exile), Put(game, Creature("B"), P1, Zone.Exile), Put(game, Creature("A"), P0, Zone.Exile));
        Times(2, () => Junk(game, P1));
        Junk(game);
        var it = Play(game, "Mind Raker", "{3}{B}");
        Assert.Equal("3/3 Colorless Creature Eldrazi Processor", Looks(game, it));
        Assert.Equal((yes ? "Graveyard,Exile,Exile" : "Exile,Exile,Exile", yes ? 1 : 2, 1), (Zones(game, a, b, own), Hand(game, P1), Hand(game)));
        if (yes) Assert.Contains("A,B:1", Offers(game));
    }

    [Fact]
    public void Mind_Raker_with_nothing_to_process_takes_nothing()
    {
        var game = Start();
        Put(game, Creature("A"), P0, Zone.Exile);
        Junk(game, P1);
        Play(game, "Mind Raker", "{3}{B}");
        Assert.Equal((1, "A"), (Hand(game, P1), ExileOf(game)));
    }

    [Fact]
    public void Byway_Barterer_trades_your_hand_for_two_cards_when_you_expend_four()
    {
        var game = Start();
        var it = Play(game, "Byway Barterer", "{2}{R}");
        Assert.Equal("3/3 Menace", Is(game, it));
        Times(3, () => Junk(game));
        Spell(game, "{1}");
        Assert.Equal((2, 4), (Hand(game), game.P0().Graveyard.Count));
        Spell(game, "{4}");
        Spell(game, "{4}", by: P1);
        Assert.Equal(2, Hand(game));
        Turn(game, P1);
        Wants(game, "", yes: false);
        Spell(game, "{4}");
        Assert.Equal(2, Hand(game));
        Turn(game, P0);
        Wants(game, "");
        Draws(game, 1);
        Spell(game, "{3}");
        Assert.Equal(3, Hand(game));
        Spell(game, "{3}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("Mine+Treasure", true, 1, true)]
    [InlineData("Mine", true, 0, false)]
    [InlineData("Mine+Treasure", false, 0, false)]
    public void Rent_Is_Due_asks_two_creatures_or_treasures_each_end_step(string have, bool yes, int hand, bool stays)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Rent Is Due", "{W}");
        Tire(game, Mine(game, name: "Tired"));
        Stone(game);
        Foe(game);
        var mine = Mine(game);
        if (have.Contains("Treasure")) Put(game, Thing("Treasure", "", "Artifact") with { Subtypes = ["Treasure"], IsToken = true }, P0);
        Turn(game, P1, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Hand(game), In(game, it)));
        Turn(game, P0, Step.End);
        Assert.Equal((hand, stays ? Zone.Battlefield : Zone.Graveyard, stays), (Hand(game), In(game, it), Tapped(game, mine)));
        if (stays) Assert.True(Tapped(game, Id(game, "Treasure")));
    }

    [Theory]
    [InlineData(3, true, 1)]
    [InlineData(0, true, 1)]
    [InlineData(3, false, 3)]
    public void Amber_Gristle_OMaul_trades_your_hand_for_a_card(int held, bool yes, int hand)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Amber Gristle O'Maul", "{3}{R}");
        Assert.Equal("3/3 Haste", string.Join(" ", PT(game, it), All(game, it, "Haste")));
        Times(held, () => Junk(game));
        Declare(game, it);
        Assert.Equal((hand, yes ? held : 0), (Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Sun_Droplet_gives_back_in_each_upkeep_the_life_damage_took()
    {
        var game = Start();
        var it = Play(game, "Sun Droplet", "{2}");
        var foe = Foe(game);
        Hit(game, foe, P0, 3);
        Lose(game, 2);
        Hit(game, foe, P1, 2);
        Assert.Equal((15, 3), (Life(game), Counters(game, it, "charge")));
        foreach (var (who, life, left) in new[] { (P1, 16, 2), (P0, 17, 1), (P1, 18, 0), (P0, 18, 0) })
        {
            Turn(game, who, Step.Upkeep);
            Assert.Equal((life, left), (Life(game), Counters(game, it, "charge")));
        }
    }

    [Fact]
    public void Superior_Foes_of_Spider_Man_let_you_play_the_last_card_they_exiled()
    {
        var game = Start();
        var deck = Deck(game, "Ox:1 Karakas Elk:1");
        var it = Play(game, "Superior Foes of Spider-Man", "{2}{R}");
        Assert.Equal("3/3 Trample", Is(game, it));
        Spell(game, "{3}");
        Assert.Empty(game.P0().Exile);
        Spell(game, "{4}");
        Assert.Equal((Zone.Exile, true, false), (In(game, deck[0]), For(game, deck[0], "{1}"), For(game, deck[0], "")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, deck[0], "{1}"));
        Spell(game, "{5}");
        Assert.Equal((false, true, "Karakas,Ox"), (For(game, deck[0], "{1}"), CanPlayLand(game, deck[1]), ExileOf(game)));
        Wants(game, "", yes: false);
        Spell(game, "{5}");
        Assert.True(CanPlayLand(game, deck[1]));
        LandFrom(game, deck[1]);
        Assert.Equal("Battlefield,Library", Zones(game, deck[1], deck[2]));
    }

    [Theory]
    [InlineData(1, true, false, true)]
    [InlineData(0, true, false, false)]
    [InlineData(1, false, false, false)]
    [InlineData(1, true, true, false)]
    public void Goblin_Vandal_breaks_an_artifact_in_place_of_its_damage(int lands, bool yes, bool blocked, bool breaks)
    {
        var game = Start(new Do("Rock", yes: yes));
        var (rock, wall) = (Stone(game, P1, "Rock"), Foe(game, 0, 4));
        Stone(game, P1, "Pebble");
        Stone(game);
        var it = Play(game, "Goblin Vandal", "{R}");
        Lands(game, "Mountain", lands);
        Fight(game, [it], blocked ? [(wall, it)] : []);
        Assert.Equal((breaks ? Zone.Graveyard : Zone.Battlefield, breaks || blocked ? 20 : 19), (In(game, rock), Life(game, P1)));
        Assert.Equal(blocked ? null : "Pebble,Rock:1", Asked(game));
        if (breaks) Assert.Equal(1, game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Salt_Vampire_swaps_a_nonland_card_of_their_hand_for_a_fresh_one(bool yes)
    {
        var game = Start(new Do("Prize", yes: yes));
        var (prize, other, land) = (Held(game, Creature("Prize"), P1), Held(game, Creature("Other"), P1), Held(game, "Plains", P1));
        if (!yes) Aim(game, "");
        var it = Play(game, "Salt Vampire", "{1}{B}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        Assert.Equal((yes ? "Exile,Hand,Hand" : "Hand,Hand,Hand", 3, yes ? 39 : 40), (Zones(game, prize, other, land), Hand(game, P1), Library(game, P1)));
        if (yes) Assert.Equal("Other,Prize:1", Asked(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Curse_of_Chaos_lets_who_attacks_the_cursed_player_rummage_once(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Curse of Chaos", "{2}{R}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Times(2, () => Junk(game));
        Junk(game, P1);
        Declare(game, mine, other);
        Assert.Equal((2, yes ? 1 : 0, yes ? 39 : 40), (Hand(game), game.P0().Graveyard.Count, Library(game)));
        Strike(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal((1, 0, 2), (Hand(game, P1), game.State.Player(P1).Graveyard.Count, Hand(game)));
    }

    [Fact]
    public void Screaming_Nemesis_passes_damage_on_and_stops_that_players_healing_for_good()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Screaming Nemesis", "{2}{R}");
        Assert.Equal("3/3 Haste", Is(game, it));
        Hit(game, foe, it, 1);
        Assert.Equal((1, "Foe,P0,P1:1"), (Damage(game, foe), Asked(game)));
        game.ChangeLife(P1, 3, "test");
        Assert.Equal(23, Life(game, P1));
        Wants(game, "P1");
        Hit(game, foe, it, 3);
        Assert.Equal((Zone.Graveyard, 20), (In(game, it), Life(game, P1)));
        game.ChangeLife(P1, 3, "test");
        Turn(game, P1);
        Turn(game, P0);
        game.ChangeLife(P1, 3, "test");
        game.ChangeLife(P0, 3, "test");
        Assert.Equal("23:20", Lives(game));
    }

    [Theory]
    [InlineData("Ox:1 Elk:1 Yak:1", 2)]
    [InlineData("Ox:1 Rune:1:Instant Plains", 0)]
    [InlineData("Ox:1:Artifact+Creature Elk:1:Enchantment+Creature Yak:1:Artifact+Creature", 2)]
    public void Rowdy_Crew_grows_when_the_discards_share_a_type(string cards, int counters)
    {
        var game = Start();
        Deck(game, cards);
        var it = Play(game, "Rowdy Crew", "{2}{R}{R}");
        Assert.Equal((1, 2, counters, true), (Hand(game), game.P0().Graveyard.Count, Counters(game, it), Has(game, it, "Trample")));
        Assert.Null(Asked(game));
    }

    [Theory]
    [InlineData("Angel", 24)]
    [InlineData("Bear", 20)]
    public void Renegade_Reaper_heals_when_it_mills_an_angel(string type, int life)
    {
        var game = Start();
        Top(game, Creature("Fifth", type: "Angel"));
        Deck(game, "Ox:1 Elk:1");
        Top(game, Creature("Seraph", type: type));
        Top(game, Creature("Second", type: type));
        var it = Play(game, "Renegade Reaper", "{2}{B}");
        Assert.Equal(("2/3 Flying", life, "Elk,Ox,Second,Seraph"), (Is(game, it), Life(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("Rune:1:Instant", true, true)]
    [InlineData("Rune:1:Sorcery", true, true)]
    [InlineData("Rune:1:Instant", false, false)]
    [InlineData("Ox:1", true, false)]
    public void Delver_of_Secrets_turns_into_an_Insectile_Aberration_when_it_reveals_a_spell(string top, bool yes, bool turned)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, "Delver of Secrets // Insectile Aberration", "{U}");
        Assert.Equal("1/1", Is(game, it));
        var card = Deck(game, top)[0];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("1/1", Is(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((turned ? "3/2 Flying" : "1/1", card), (Is(game, it), game.P0().Library[0]));
        if (turned) Assert.Equal("3/2 Blue Creature Human Insect", Looks(game, it));
    }

    [Fact]
    public void Mysterio_makes_an_illusion_for_each_villain_while_he_stays()
    {
        var game = Start();
        Mine(game, type: "Villain");
        Mine(game, name: "Plain");
        Put(game, Body("Tok", type: "Villain") with { IsToken = true }, P0);
        Foe(game, type: "Villain");
        var it = Play(game, "Mysterio, Master of Illusion", "{3}{U}");
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal(["2/2 Green Creature Villain", "3/3 Blue Creature Illusion Villain", "3/3 Blue Creature Illusion Villain"], Tokens(game).Select(x => Looks(game, x.Id)).Order());
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal("Mine,Plain,Tok", Alive(game));
        Assert.Equal(2, game.Log.OfType<ZoneMoved>().Count(x => x.To == Zone.Exile));
    }

    [Fact]
    public void Kari_Zev_attacks_with_Ragavan_for_one_combat()
    {
        var game = Start();
        var it = Play(game, "Kari Zev, Skyship Raider", "{1}{R}");
        Assert.Equal("1/3 FirstStrike,Menace", Is(game, it));
        Declare(game, it);
        var monkey = Assert.Single(Tokens(game));
        Assert.Equal(("Ragavan", "2/1 Red Creature Monkey", true, true, true), (monkey.Card.Name, Looks(game, monkey.Id), monkey.Tapped, monkey.Attacking, monkey.Card.Supertypes.Contains("Legendary")));
        Go(game, Step.DeclareBlockers);
        Strike(game);
        Assert.Equal((17, 0, 0), (Life(game, P1), Tokens(game).Count, game.P0().Graveyard.Count));
        Assert.Contains(game.Log.OfType<ZoneMoved>(), x => x.Object == monkey.Id && x.To == Zone.Exile);
    }

    [Fact]
    public void Trostanis_Summoner_brings_three_different_tokens()
    {
        var game = Start();
        var it = Play(game, "Trostani's Summoner", "{5}{G}{W}");
        Assert.Equal("1/1", PT(game, it));
        Assert.Equal("2/2 White Creature Knight, 3/3 Green Creature Centaur, 4/4 Green Creature Rhino", Made(game));
        Assert.Equal("Vigilance,,Trample", string.Join(",", Tokens(game).OrderBy(x => PT(game, x.Id)).Select(x => Kw(game, x.Id))));
    }

    [Fact]
    public void Tokka_and_Rahzar_profit_once_a_turn_from_a_creature_that_leaves()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Tokka & Rahzar, Unsupervised", "{2}{R}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        Assert.Equal(0, Counters(game, it));
        Cast(game, "Unsummon");
        Assert.Equal((Zone.Hand, 1, "Treasure"), (In(game, mine), Counters(game, it), Assert.Single(Tokens(game)).Card.Name));
        Dies(game, Mine(game));
        Assert.Equal((1, 1), (Counters(game, it), Tokens(game).Count));
        Turn(game, P1);
        Dies(game, Mine(game));
        Assert.Equal((2, 2), (Counters(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Farmer_Cotton_raises_X_halflings_and_X_food()
    {
        var game = Start();
        Of(game).Numbers.Enqueue(2);
        var it = As(game, "Farmer Cotton", "{2}{G}{W}");
        Assert.Equal(("1/1", "1/1 White Creature Halfling, 1/1 White Creature Halfling, Colorless Artifact Food, Colorless Artifact Food"), (PT(game, it), Made(game)));
        Pay(game, Tokens(game).First(x => x.Card.Name == "Food").Id, "{2}{T}");
        Assert.Equal((23, 3), (Life(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Steam_Vines_creep_from_land_to_land(bool another)
    {
        var game = Start(new Do("Plains"), new Do("Forest"));
        var plains = Put(game, "Plains", P1);
        var it = Play(game, "Steam Vines", "{1}{R}{R}");
        if (another)
        {
            Put(game, "Forest");
            Put(game, "Island", P1);
        }
        Tire(game, plains);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "20:19", another ? Zone.Battlefield : Zone.Graveyard), (In(game, plains), Lives(game), In(game, it)));
        if (!another) return;
        Assert.Equal(("Forest,Island:1", Id(game, "Forest")), (Asked(game, P1), game.State.Object(it).AttachedTo));
        Tire(game, Id(game, "Forest"));
        Settle(game);
        Assert.Equal(("19:19", Id(game, "Island")), (Lives(game), game.State.Object(it).AttachedTo));
    }

    [Theory]
    [InlineData(3, 18)]
    [InlineData(2, 20)]
    public void Fevered_Visions_burns_an_opponent_with_four_cards(int held, int life)
    {
        var game = Start();
        Play(game, "Fevered Visions", "{1}{U}{R}");
        Times(held, () => Junk(game, P1));
        Times(5, () => Junk(game));
        Turn(game, P1, Step.End);
        Assert.Equal((held + 1, $"20:{life}", 5), (Hand(game, P1), Lives(game), Hand(game)));
        Turn(game, P0, Step.End);
        Assert.Equal((held + 1, $"20:{life}", 6), (Hand(game, P1), Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("{2}{W}")]
    [InlineData("{2}{U}")]
    public void Mistmeadow_Vanisher_blinks_something_whenever_it_is_tapped(string mana)
    {
        var game = Start(new Do("Foe"));
        var it = As(game, "Mistmeadow Vanisher", mana);
        Assert.Equal("3/2", PT(game, it));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Taken(game, foe, P0);
        Token(game, P1);
        Put(game, "Plains", P1);
        Stone(game, P1);
        Tire(game, it);
        Settle(game);
        Assert.Equal((Zone.Exile, "Foe,Mistmeadow Vanisher,Stone:1"), (In(game, foe), Asked(game)));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1, 0), (In(game, foe), Whose(game, foe), Counters(game, foe)));
        Aim(game, "");
        game.Emit(new Untapped(it));
        Tire(game, it);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Soul_of_Emancipation_pays_in_angels_for_what_it_destroys()
    {
        var game = Start(new Do("Foe|Stone|Darksteel Ingot"));
        ObjectId[] all = [Foe(game), Stone(game), Put(game, "Darksteel Ingot", P1)];
        Put(game, "Plains", P1);
        var it = Play(game, "Soul of Emancipation", "{4}{G}{W}{U}");
        Assert.Equal(("5/7", "Graveyard,Graveyard,Battlefield", "Darksteel Ingot,Foe,Stone:3"), (PT(game, it), Zones(game, all), Asked(game)));
        Assert.Equal(("3/3 White Creature Angel", "3/3 White Creature Angel, 3/3 White Creature Angel"), (Made(game), Made(game, P1)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Talions_Messenger_loots_when_faeries_attack_and_strengthens_one(bool faerie, int counters)
    {
        var game = Start(new Do("Junk|Sprite"));
        var (sprite, bear) = (Mine(game, name: "Sprite", type: "Faerie"), Mine(game));
        var it = Play(game, "Talion's Messenger", "{2}{U}");
        Assert.Equal("1/3 Flying", Is(game, it));
        var junk = Junk(game);
        Declare(game, faerie ? [it, sprite] : [bear]);
        Assert.Equal((counters, 1, faerie ? Zone.Graveyard : Zone.Hand, faerie ? 39 : 40), (Counters(game, sprite), Hand(game), In(game, junk), Library(game)));
        if (faerie) Assert.Equal("Sprite,Talion's Messenger:1", Asked(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cracked_Skull_picks_a_card_out_of_a_hand_and_makes_its_bearer_brittle(bool yes)
    {
        var game = Start(new Do("Foe|P1|Prize", yes: yes));
        var foe = Foe(game, 5, 5);
        var (prize, land) = (Held(game, Creature("Prize"), P1), Held(game, "Plains", P1));
        Held(game, Creature("Other"), P1);
        var own = Junk(game);
        if (!yes) Aim(game, "Foe", "P1", "");
        Play(game, "Cracked Skull", "{2}{B}");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Hand, Zone.Hand, Zone.Hand), (In(game, prize), In(game, land), In(game, own)));
        if (yes) Assert.Equal("Other,Prize:1", Asked(game));
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Hit(game, Mine(game), foe, 1);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(2, "-1/2", 1)]
    [InlineData(3, "0/2", 0)]
    public void Wasp_shrinks_a_creature_and_draws_for_each_below_zero(int power, string size, int hand)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, power), Mine(game, 0, 3));
        var it = Play(game, "Wasp, Shrinking Savior", "{2}{U}");
        Assert.Equal("1/3 Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal((size, hand, "Foe,Mine:1", "0/3"), (PT(game, foe), Hand(game), Asked(game), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal(size, PT(game, foe));
        Turn(game, P0);
        Assert.Equal($"{power}/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Rune:1:Instant Ox:1", "Rune", "Ox")]
    [InlineData("Serra_Angel Ox:1", "Serra Angel", "Ox")]
    [InlineData("Ox:1 Elk:1", "Elk,Ox", "")]
    public void Steamcore_Scholar_draws_two_and_discards_two_or_the_right_one(string cards, string discarded, string kept)
    {
        var game = Start(new Do("Rune|Serra Angel"));
        foreach (var card in cards.Split(' ').Reverse())
            if (card.StartsWith("Serra")) Top(game, "Serra Angel");
            else Deck(game, card);
        var it = Play(game, "Steamcore Scholar", "{2}{U}");
        Assert.Equal(("2/2 Flying,Vigilance", discarded, kept), (Is(game, it), GraveOf(game), HandOf(game)));
    }

    [Fact]
    public void Steamcore_Scholar_may_discard_two_all_the_same()
    {
        var game = Start(new Do(yes: false));
        Deck(game, "Rune:1:Instant Ox:1");
        Play(game, "Steamcore Scholar", "{2}{U}");
        Assert.Equal("Ox,Rune", GraveOf(game));
    }

    [Fact]
    public void Gluttonous_Hellkite_grows_twice_for_each_creature_really_sacrificed()
    {
        var game = Start();
        Mine(game);
        foreach (var name in new[] { "A", "B", "C" }) Foe(game, name: name);
        Of(game).Numbers.Enqueue(2);
        var it = As(game, "Gluttonous Hellkite", "{4}{B}{R}{G}");
        Assert.Equal(("9/9 Flying,Trample", "Gluttonous Hellkite", 1), (Is(game, it), Alive(game), Alive(game, P1).Split(',').Length));
    }

    [Fact]
    public void Dream_Pillager_lets_you_cast_what_its_damage_exiled_this_turn()
    {
        var game = Start();
        var it = Play(game, "Dream Pillager", "{5}{R}{R}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var deck = Deck(game, "Ox:1 Karakas Rune:1:Instant Elk:1 Yak:1");
        Fight(game, [it]);
        Assert.Equal((16, "Exile,Exile,Exile,Exile,Library"), (Life(game, P1), Zones(game, deck)));
        Begin(game, Step.Main2);
        Assert.Equal((true, false, true, true), (For(game, deck[0], "{1}"), CanPlayLand(game, deck[1]), For(game, deck[2], "{1}"), For(game, deck[3], "{1}")));
        Assert.False(For(game, deck[0], ""));
        As(game, deck[0], "{1}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((Zone.Battlefield, false), (In(game, deck[0]), For(game, deck[3], "{1}")));
    }

    [Fact]
    public void Eowyn_banishes_a_stronger_creature_and_shields_legends_from_its_colors()
    {
        var game = Start(new Do("Foe"));
        var (legend, plain) = (Put(game, Legend("Legend"), P0), Mine(game));
        var foe = Foe(game, 4, 4, cost: "{R}{G}");
        ObjectId[] sources = [Foe(game, 3, 3, "Red", cost: "{R}"), Foe(game, 3, 3, "Green", cost: "{G}"), Foe(game, 3, 3, "Blue", cost: "{U}")];
        var it = Play(game, "Éowyn, Fearless Knight", "{2}{R}{W}");
        Assert.Equal(("3/4", true, Zone.Exile, "Foe:1"), (PT(game, it), Has(game, it, "Haste"), In(game, foe), Asked(game)));
        string Hurt(ObjectId id)
        {
            List<int> dealt = [];
            foreach (var source in sources)
            {
                var before = Damage(game, id);
                Hit(game, source, id, 1);
                dealt.Add(Damage(game, id) - before);
                game.Emit(new DamageRemovedFrom(id));
            }
            return string.Concat(dealt);
        }
        Assert.Equal(("001", "001", "111"), (Hurt(it), Hurt(legend), Hurt(plain)));
        Turn(game, P1);
        Assert.Equal("111", Hurt(it));
    }

    [Fact]
    public void Voja_strengthens_all_for_each_elf_and_draws_for_each_wolf()
    {
        var game = Start(new Do(), new Do("Voja, Jaws of the Conclave"));
        var (elf, wolf) = (Mine(game, type: "Elf"), Mine(game, name: "Wolf", type: "Wolf"));
        Mine(game, name: "Second", type: "Elf");
        Foe(game, type: "Elf");
        var foe = Foe(game, name: "Wolf", type: "Wolf");
        var it = Play(game, "Voja, Jaws of the Conclave", "{2}{R}{G}{W}");
        Assert.Equal("5/5 Trample,Vigilance,Ward", Is(game, it));
        Declare(game, it);
        Assert.Equal(("2,2,2,0", 2), (Counted(game, "+1/+1", it, elf, wolf, foe), Hand(game)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(0, Damage(game, it));
        Lands(game, "Mountain", 3, P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((2, 3), (Damage(game, it), game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped)));
    }

    [Fact]
    public void Molten_Primordial_borrows_a_creature_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game);
        Tire(game, foe);
        var it = Play(game, "Molten Primordial", "{5}{R}{R}");
        Assert.Equal(("6/4 Haste", P0, P1, false, true, "Foe,Other:1"), (Is(game, it), Whose(game, foe), Whose(game, other), Tapped(game, foe), Has(game, foe, "Haste"), Asked(game)));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Terastodon_leaves_an_elephant_for_each_permanent_that_goes_to_the_graveyard()
    {
        var game = Start(new Do("Stone|Plains|Darksteel Citadel"));
        ObjectId[] all = [Stone(game), Put(game, "Plains", P1), Put(game, "Darksteel Citadel", P1), Charm(game, P1)];
        Foe(game);
        var it = Play(game, "Terastodon", "{6}{G}{G}");
        Assert.Equal(("9/9", "Graveyard,Graveyard,Battlefield,Battlefield", "Charm,Darksteel Citadel,Plains,Stone:3"), (PT(game, it), Zones(game, all), Asked(game)));
        Assert.Equal(("3/3 Green Creature Elephant", "3/3 Green Creature Elephant"), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Terastodon_may_destroy_nothing()
    {
        var game = Start(new Do(yes: false));
        var plains = Put(game, "Plains", P1);
        Play(game, "Terastodon", "{6}{G}{G}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, plains), Tokens(game, P1).Count));
    }

    [Fact]
    public void Clown_Car_rolls_X_dice_for_clowns_and_counters()
    {
        var game = Start();
        Mine(game);
        Of(game).Numbers.Enqueue(3);
        Load(game, 6, 1, 4, 5);
        var it = As(game, "Clown Car", "{3}");
        Assert.Equal((1, "1/1 White Artifact Creature Clown Robot, 1/1 White Artifact Creature Clown Robot"), (Counters(game, it), Made(game)));
        Act(game, it, "", "crew");
        Assert.Equal("2/2 Colorless Artifact Creature Vehicle", Looks(game, it));
    }

    [Fact]
    public void Aragorn_and_Arwen_bless_the_others_when_they_enter_and_attack()
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Aragorn and Arwen, Wed", "{4}{G}{W}");
        Assert.Equal(("3/6 Vigilance", "1,1,0,0", 22), (Is(game, it), Counted(game, "+1/+1", mine, other, foe, it), Life(game)));
        Declare(game, it);
        Assert.Equal(("2,2,0,0", 24), (Counted(game, "+1/+1", mine, other, foe, it), Life(game)));
    }

    [Fact]
    public void Massacre_Girl_kills_on_for_as_long_as_something_dies()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 1, 1), Foe(game, 2, 2), Foe(game, 3, 3, "Three"), Foe(game, 9, 9, "Nine")];
        var it = Play(game, "Massacre Girl", "{3}{B}{B}");
        Assert.Equal(("4/4 Menace", "Graveyard,Graveyard,Graveyard,Battlefield", "5/5"), (Is(game, it), Zones(game, all), PT(game, all[3])));
        var late = Foe(game, 4, 4, "Late");
        Assert.Equal("4/4", PT(game, late));
        Dies(game, Foe(game, name: "Last"));
        Assert.Equal(("3/3", "4/4", "4/4"), (PT(game, late), PT(game, all[3]), PT(game, it)));
        Turn(game, P1);
        Dies(game, Foe(game, name: "After"));
        Assert.Equal(("4/4", "9/9"), (PT(game, late), PT(game, all[3])));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Expedited_Inheritance_gives_the_hurt_creatures_controller_cards_until_their_next_turn_ends(bool inTheirTurn)
    {
        var game = Start();
        Play(game, "Expedited Inheritance", "{R}{R}");
        var (foe, mine) = (Foe(game, 2, 5), Mine(game, 2, 5));
        var deck = Deck(game, "Ox:1 Karakas Elk:1", P1);
        if (inTheirTurn) Turn(game, P1);
        Hit(game, mine, foe, 2);
        Assert.Equal(("Exile,Exile,Library", 0), (Zones(game, deck), game.P0().Exile.Count));
        if (inTheirTurn) Turn(game, P0);
        Turn(game, P1);
        Assert.Equal((true, true, false), (For(game, deck[0], "{1}", by: P1), CanPlayLand(game, deck[1], P1), For(game, deck[0], "{1}")));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal((false, false), (For(game, deck[0], "{1}", by: P1), CanPlayLand(game, deck[1], P1)));
        Wants(game, "", yes: false);
        Hit(game, foe, mine, 2);
        Assert.Empty(game.P0().Exile);
    }

    [Fact]
    public void Photon_makes_mana_of_one_color_that_lasts_the_turn()
    {
        var game = Start(new Do(says: "blue"));
        var it = Play(game, "Photon, Mighty Marvel", "{3}{R}");
        Assert.Equal("2/4 Flying", Is(game, it));
        Count(game, it, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal((17, "UUU"), (Life(game, P1), Pooled(game)));
        Go(game, Step.Main2);
        Go(game, Step.End);
        Assert.Equal("UUU", Pooled(game));
        Turn(game, P1);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 1)]
    [InlineData(false, null, 0)]
    public void Ob_Nixilis_punishes_an_opponents_search(bool creature, Zone? zone, int counters)
    {
        var game = Start(new Do(), new Do("Foe"));
        var it = Play(game, "Ob Nixilis, Unshackled", "{4}{B}{B}");
        Assert.Equal("4/4 Flying,Trample", Is(game, it));
        Cast(game, "Rampant Growth");
        Assert.Equal("20:20", Lives(game));
        ObjectId? foe = creature ? Foe(game) : null;
        if (creature) Foe(game, name: "Other");
        Theirs(game, () => Cast(game, "Rampant Growth", P1));
        Assert.Equal(("20:10", counters), (Lives(game), Counters(game, it)));
        if (foe is { } died) Assert.Equal(zone, In(game, died));
    }

    [Fact]
    public void Slippery_Bogbonder_gathers_your_creatures_counters_on_one()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, third, foe) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third"), Foe(game));
        Count(game, other, "+1/+1", 2);
        Count(game, third, "flying", 1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Slippery Bogbonder", "{3}{G}");
        Assert.Equal("3/3 Flash,Hexproof", Is(game, it));
        Assert.Equal(("4/4 Flying,Hexproof", "2/2", "2/2", "3/3"), (Is(game, mine), Is(game, other), Is(game, third), Is(game, foe)));
        Assert.Equal((1, "Foe,Mine,Other,Slippery Bogbonder,Third:1"), (Counters(game, mine, "hexproof"), Offers(game)[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hired_Giant_lets_the_opponent_fetch_a_land(bool yes)
    {
        var game = Start(new Do(), new Do("Karakas", yes: yes));
        var (land, ours) = (Top(game, "Karakas", P1), Top(game, "Karakas"));
        Top(game, Creature("Ox"), P1);
        var it = Play(game, "Hired Giant", "{3}{R}");
        Assert.Equal(("4/4", yes ? Zone.Battlefield : Zone.Library, Zone.Library, yes, false), (PT(game, it), In(game, land), In(game, ours), Shuffled(game, P1), Shuffled(game)));
        if (yes) Assert.Equal((P1, false, "Karakas,Plains"), (Whose(game, land), Tapped(game, land), string.Join(",", Asked(game, P1).Split(':')[0].Split(',').Distinct())));
    }

    [Theory]
    [InlineData("Artifact+Creature", true, 18)]
    [InlineData("Instant", true, 19)]
    [InlineData("Instant", false, 20)]
    public void Mount_Velus_Manticore_hurls_a_card_for_its_types(string types, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Mount Velus Manticore", "{2}{R}{R}");
        Assert.Equal("3/4 Red Creature Enchantment Manticore", Looks(game, it));
        var card = Held(game, Thing("Fuel", "{1}", types.Split('+')));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Hand, In(game, card));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Hand, life), (In(game, card), Life(game, P1)));
        if (yes) Assert.Equal("Mount Velus Manticore,P0,P1:1", Asked(game));
    }

    [Theory]
    [InlineData(2, 18, "RG")]
    [InlineData(0, 20, "RRRG")]
    public void Leyline_Tyrant_keeps_red_mana_and_dies_in_flames(int paid, int life, string left)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Leyline Tyrant", "{2}{R}{R}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Pool(game, "{R}{R}{R}{G}");
        Go(game, Step.BeginCombat);
        Assert.Equal("RRR", Pooled(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("RRR", Pooled(game));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Of(game).Numbers.Enqueue(paid);
        Dies(game, it);
        Assert.Equal((life, string.Concat(left.OrderByDescending(x => x))), (Life(game, P1), Pooled(game)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Terror_of_Towashi_raises_a_creature_as_a_phyrexian(int lands, bool raised)
    {
        var game = Start(new Do("Ox"));
        var ox = Grave(game, Creature("Ox"));
        Grave(game, "Shock");
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Terror of Towashi", "{2}{B}{B}");
        Assert.Equal("4/3 Deathtouch", Is(game, it));
        Lands(game, "Swamp", lands);
        Declare(game, it);
        Assert.Equal(raised ? Zone.Battlefield : Zone.Graveyard, In(game, ox));
        if (!raised) return;
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear Phyrexian", "Ox:1"), (Looks(game, ox), Asked(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ziatora_burns_a_creature_for_damage_and_treasure(bool yes)
    {
        var game = Start(new Do("Mine|P1", yes: yes));
        var mine = Mine(game, 2, 5);
        Count(game, mine, "+1/+1", 1);
        Mine(game, name: "Other");
        var it = Play(game, "Ziatora, the Incinerator", "{3}{B}{R}{G}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P0, Step.End);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, yes ? 17 : 20, yes ? "Colorless Artifact Treasure, Colorless Artifact Treasure, Colorless Artifact Treasure" : ""), (In(game, mine), Life(game, P1), Made(game)));
        if (yes) Assert.Contains("Mine,Other:1", Offers(game));
    }

    [Fact]
    public void Sword_of_the_Meek_comes_back_to_a_one_one()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Sword of the Meek", "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("3/4", PT(game, mine));
        Come(game, Creature("Small", 1, 1));
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        Dies(game, it);
        Come(game, Creature("Foe", 1, 1), P1);
        Come(game, Creature("Big", 2, 2));
        Assert.Equal(Zone.Graveyard, In(game, it));
        var tiny = Come(game, Creature("Tiny", 1, 1));
        Assert.Equal((Zone.Battlefield, "2/3", tiny), (In(game, it), PT(game, tiny), game.State.Object(it).AttachedTo));
        Dies(game, it);
        Wants(game, "", yes: false);
        Come(game, Creature("Third", 1, 1));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Balustrade_Spy_mills_a_player_up_to_a_land(string who)
    {
        var game = Start(new Do(who));
        foreach (var x in new[] { P0, P1 }) Deck(game, "Ox:1 Rune:1:Instant Plains Elk:1", x);
        var it = Play(game, "Balustrade Spy", "{3}{B}");
        Assert.Equal("2/3 Flying", Is(game, it));
        Assert.Equal(who == "P1" ? ("", "Ox,Plains,Rune") : ("Ox,Plains,Rune", ""), (GraveOf(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Mirko_Vosk_mills_up_to_the_fourth_land()
    {
        var game = Start();
        Deck(game, "Ox:1 Plains Plains Elk:1 Yak:1 Plains Plains Cow:1 Plains", P1);
        var it = Play(game, "Mirko Vosk, Mind Drinker", "{3}{U}{B}");
        Assert.Equal("2/4 Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal(("Elk,Ox,Plains,Plains,Plains,Plains,Yak", "Cow"), (GraveOf(game, P1), TopOf(game, 1, P1)));
        Hit(game, it, P1, 1, false);
        Assert.Equal("Cow", TopOf(game, 1, P1));
        foreach (var x in game.State.Player(P1).Library.Skip(3).ToList()) game.MoveToZone(x, Zone.Exile, P1);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(0, Library(game, P1));
    }

    [Theory]
    [InlineData("Mine+Other", "4/3")]
    [InlineData("", "2/1")]
    public void Orphans_of_the_Wheat_grow_for_each_creature_tapped(string tapped, string size)
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Tire(game, Mine(game, name: "Tired"));
        Mine(game, name: "Third");
        Foe(game);
        var it = Play(game, "Orphans of the Wheat", "{1}{W}");
        Aim(game, tapped);
        Declare(game, it);
        Assert.Equal((size, tapped == "" ? "UU" : "TT", "Mine,Other,Third:3"), (PT(game, it), Turned(game, mine, other), Asked(game)));
        Turn(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Theory]
    [InlineData("P1", 1, 3)]
    [InlineData("Walker", 2, 2)]
    public void Etched_Slith_grows_and_gnaws_a_counter_off(string target, int poison, int loyalty)
    {
        var game = Start(new Do(target));
        var walker = Walker(game, 3, P1);
        game.Emit(new PoisonChanged(P1, 2));
        var it = Play(game, "Etched Slith", "{1}{B}");
        Assert.Equal("1/1 Menace", Is(game, it));
        Fight(game, [it]);
        Assert.Equal((1, poison, loyalty), (Counters(game, it), game.State.Player(P1).Poison, Loyalty(game, walker)));
        Assert.DoesNotContain("Etched Slith", string.Join(";", Offers(game)));
    }

    [Fact]
    public void Balshan_Beguiler_bins_one_of_their_top_two_cards()
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Ox:1 Elk:1 Yak:1", P1);
        var it = Play(game, "Balshan Beguiler", "{2}{U}");
        Assert.Equal("1/1", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(("Elk", "Ox,Yak", "Elk,Ox:1"), (GraveOf(game, P1), TopOf(game, 2, P1), Asked(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null && x.Objects.Count == 2);
    }

    [Theory]
    [InlineData("Giant Spider")]
    [InlineData("Runner")]
    public void Mwonvuli_Beast_Tracker_puts_a_deathtoucher_climber_or_trampler_on_top(string wanted)
    {
        var game = Start(new Do(wanted));
        foreach (var name in new[] { "Typhoid Rats", "Gladecover Scout", "Giant Spider", "Prized Elephant", "Serra Angel", "Shock" }) Top(game, name);
        Top(game, Body("Runner", keywords: "Trample"));
        var it = Play(game, "Mwonvuli Beast Tracker", "{1}{G}{G}");
        Assert.Equal(("2/1", wanted, "Giant Spider,Gladecover Scout,Runner,Typhoid Rats:1", true), (PT(game, it), TopOf(game, 1), Asked(game), Shuffled(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null && x.Objects.Single() == game.P0().Library[0]);
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 17)]
    [InlineData(false, Zone.Hand, 20)]
    public void Pias_Revolution_returns_an_artifact_unless_they_take_three(bool takes, Zone zone, int life)
    {
        var game = Start(new Do(), new Do(yes: takes));
        Play(game, "Pia's Revolution", "{2}{R}");
        Dies(game, Mine(game));
        Dies(game, Stone(game, P1));
        Dies(game, Put(game, Thing("Tok", "", "Artifact") with { IsToken = true }, P0));
        Assert.Equal("20:20", Lives(game));
        var stone = Stone(game);
        Dies(game, stone);
        Assert.Equal((zone, $"20:{life}"), (In(game, stone), Lives(game)));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 3, 0)]
    public void Reality_Smasher_costs_an_opponent_a_card_to_target(int cards, int damage, int left)
    {
        var game = Start(new Do("Reality Smasher"), new Do("Reality Smasher"));
        var card = Held(game, "Reality Smasher");
        Assert.False(For(game, card, "{W}{U}{B}{R}{G}"));
        var it = As(game, card, "{4}{C}");
        Assert.Equal(("5/5 Haste,Trample", 0), (Is(game, it), Now(game, it).Colors.Count));
        Times(cards, () => Junk(game, P1));
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal((damage, left, cards == 0), (Damage(game, it), Hand(game, P1), game.Log.OfType<Countered>().Any()));
        As(game, "Shock", "{R}");
        Assert.Equal((damage + 2) % 5 == 0 ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(0, 2)]
    [InlineData(6, 0)]
    public void Kazuul_raises_an_ogre_for_each_attacker_not_paid_for(int lands, int ogres)
    {
        var game = Start();
        var it = Play(game, "Kazuul, Tyrant of the Cliffs", "{3}{R}{R}");
        Assert.Equal("5/4", PT(game, it));
        Declare(game, it);
        Strike(game);
        Assert.Empty(Tokens(game));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Lands(game, "Plains", lands, P1);
        Turn(game, P1);
        Declare(game, foe, other);
        Assert.Equal((ogres, lands, 0), (Tokens(game).Count, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped), Tokens(game, P1).Count));
        if (ogres > 0) Assert.Equal("3/3 Red Creature Ogre", Looks(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 20)]
    [InlineData(false, Zone.Battlefield, 18)]
    public void Curse_Artifact_hurts_or_costs_the_artifact(bool sacrifices, Zone zone, int life)
    {
        var game = Start(new Do("Rock"), new Do(yes: sacrifices));
        var rock = Stone(game, P1, "Rock");
        Stone(game, P1, "Pebble");
        var it = Play(game, "Curse Artifact", "{2}{B}{B}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(20, Life(game, P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((zone, zone, $"20:{life}", 1), (In(game, rock), In(game, it), Lives(game), On(game, "Pebble", P1)));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "Foe")]
    [InlineData(4, "Foe,Other")]
    public void Forbidding_Spirit_taxes_attackers_until_your_next_turn(int lands, string attackers)
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Lands(game, "Plains", lands, P1);
        var it = Play(game, "Forbidding Spirit", "{1}{W}{W}");
        Assert.Equal(("3/3", "Mine"), (PT(game, it), Declare(game, mine)));
        Strike(game);
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(attackers, lands == 2 ? Declare(game, foe) : Declare(game, foe, other));
        Assert.Equal(lands, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped));
        Strike(game);
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe,Other", Declare(game, foe, other));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped));
    }

    [Theory]
    [InlineData("foe", true, 20)]
    [InlineData("card", true, 20)]
    [InlineData("", true, 17)]
    [InlineData("foe+card", false, 17)]
    public void Torment_of_Scarabs_takes_a_permanent_a_card_or_three_life(string have, bool pays, int life)
    {
        var game = Start(new Do("P1"), new Do(yes: pays));
        var it = Play(game, "Torment of Scarabs", "{3}{B}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        Put(game, "Plains", P1);
        if (have.Contains("foe")) Foe(game);
        if (have.Contains("card")) Junk(game, P1);
        Stone(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(($"20:{life}", have != "" && !pays ? "Foe,Plains" : "Plains", have.Contains("card") && !pays ? 1 : 0), (Lives(game), Alive(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Captain_Marvel_counts_what_your_creature_enters_with()
    {
        var game = Start();
        var it = Put(game, "Captain Marvel, Apex Avenger");
        Cast(game, "Servant of the Scale");
        Assert.Equal(1, Counters(game, it));
        Theirs(game, () => Cast(game, "Servant of the Scale", P1));
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Verdant_Succession_has_a_stolen_creatures_controller_search()
    {
        var game = Start();
        Put(game, "Verdant Succession");
        foreach (var x in new[] { P0, P1 }) Top(game, Creature("Twin"), x);
        var twin = Put(game, Creature("Twin"), P1);
        Taken(game, twin, P0);
        Dies(game, twin);
        Assert.Equal((1, 0), (On(game, "Twin"), On(game, "Twin", P1)));
    }

    [Fact]
    public void Grand_Warlord_Radha_profits_while_staying_home()
    {
        var game = Start();
        Put(game, "Grand Warlord Radha");
        Declare(game, Mine(game));
        Assert.Equal(1, game.P0().Pool.Total);
        Strike(game);
        game.Emit(new PoolEmptied(P0));
        Turn(game, P1);
        Declare(game, Foe(game));
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Dread_Slaver_raises_what_fell_in_the_same_combat()
    {
        var game = Start();
        var (foe, it) = (Foe(game, 5, 3), Put(game, "Dread Slaver"));
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, P0), (In(game, it), In(game, foe), Whose(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Laccolith_Rig_on_their_creature_is_yours_to_use(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes), new Do("Mine", yes: !yes));
        var (foe, mine, other) = (Foe(game, 4, 4), Mine(game, 1, 9), Foe(game, 1, 9, "Other"));
        Play(game, "Laccolith Rig", "{R}");
        Wants(game, "Other", yes: yes);
        Turn(game, P1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal((yes ? 4 : 0, yes ? 0 : 4), (Damage(game, other), Damage(game, mine)));
    }

    [Fact]
    public void Screaming_Nemesis_adds_up_what_two_blockers_do()
    {
        var game = Start(new Do("P1"));
        var (foe, other, it) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"), Put(game, "Screaming Nemesis"));
        Fight(game, [it], (foe, it), (other, it));
        Assert.Equal((18, 1), (Life(game, P1), game.Log.OfType<Triggered>().Count(x => x.Item.Source == it)));
    }

    [Fact]
    public void Pias_Revolution_minds_whose_graveyard_it_is()
    {
        var game = Start(new Do(), new Do(yes: false));
        Put(game, "Pia's Revolution");
        var (stone, rock) = (Stone(game), Stone(game, P1, "Rock"));
        Taken(game, stone, P1);
        Taken(game, rock, P0);
        Dies(game, stone);
        Dies(game, rock);
        Assert.Equal("Hand,Graveyard", Zones(game, stone, rock));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Forbidding_Spirit_taxes_an_attack_on_your_planeswalker(int lands)
    {
        var game = Start();
        var foe = Foe(game);
        Lands(game, "Plains", lands, P1);
        Enter(game, "Forbidding Spirit");
        Of(game, P1).At = Walker(game);
        Turn(game, P1);
        Assert.Equal(lands > 0 ? "Foe" : "", Declare(game, foe));
    }

    [Fact]
    public void Slippery_Bogbonder_may_leave_counters_where_they_are()
    {
        var game = Start(new Do("Mine", number: 1, few: true));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Count(game, other, "+1/+1", 3);
        Put(game, "Slippery Bogbonder");
        Settle(game);
        Assert.Equal((1, 2), (Counters(game, mine), Counters(game, other)));
    }

    [Theory]
    [InlineData("A", "A")]
    [InlineData("B", "B,C")]
    public void Stand_or_Fall_lets_only_the_pile_they_choose_block(string choice, string blockers)
    {
        var game = Start();
        ObjectId[] raid = [Mine(game), Mine(game, name: "M2"), Mine(game, name: "M3"), Mine(game, name: "M4")];
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        var it = Play(game, "Stand or Fall", "{3}{R}");
        Aim(game, "A");
        Words(game, P1, choice);
        Go(game, Step.BeginCombat);
        Dies(game, it);
        var late = Foe(game, name: "Late");
        Combat(game, Step.DeclareAttackers, raid);
        Assert.Equal(blockers, Blocks(game, [.. foes.Append(late).Zip(raid)]));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Untapped(raid[3]));
        Combat(game, Step.DeclareAttackers, [raid[3]]);
        Assert.Equal("Late", Blocks(game, (late, raid[3])));
    }
}
