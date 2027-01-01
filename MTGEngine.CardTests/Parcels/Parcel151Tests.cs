using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 151: cards with an ability no other card has, costs and mana most of all.</summary>
public sealed class Parcel151Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, and keeps what was asked.</summary>
    sealed class Mind(Do first) : IDecisionMaker
    {
        public Do Rest { get; set; } = first;

        public readonly List<Decision> Asked = [];

        /// <summary>The planeswalker that all attack.</summary>
        public ObjectId? At { get; set; }

        /// <summary>What the next choices of objects or players take, each by names ("A+B", "" for none, "the last" for the last one offered); one that none of its names is offered to waits.</summary>
        public Queue<string> Picks { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            switch (decision)
            {
                case ChooseTargets targets when Picks.TryPeek(out var which) && which == "the last":
                    Picks.Dequeue();
                    return DecisionResponse.Of([targets.Candidates[^1]]);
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

    static string Alive(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static void Lose(Game game, int life, PlayerId? who = null) => Gain(game, -life, who);

    /// <summary>Whether this can be cast with the mana that is there, restrictions and all.</summary>
    static bool Open(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static CardDefinition Legend(string name, string cost = "{W}") => Body(name, cost: cost) with { Supertypes = ["Legendary"] };

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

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

    /// <summary>A spell of the other player's, cast for exactly this, aimed as told and not yet resolved.</summary>
    static ObjectId Against(Game game, string card, string mana, string wants = "")
    {
        Wants(game, wants, P1);
        return As(game, card, mana, by: P1, settle: false);
    }

    static ObjectId Against(Game game, CardDefinition card, string mana) => As(game, card, mana, by: P1, settle: false);

    static void Discard(Game game, ObjectId card, PlayerId? who = null)
    {
        game.Discard(who ?? P0, card);
        Settle(game);
    }

    static bool Known(Game game, ObjectId id, PlayerId to) => game.State.Object(id).IsKnownTo(to);

    /// <summary>Returns a creature card from a graveyard to the battlefield, uncast.</summary>
    static void Raise(Game game, ObjectId card, PlayerId? under = null)
    {
        game.MoveToZone(card, Zone.Battlefield, under ?? P0);
        Settle(game);
    }

    [Fact]
    public void Jandors_Ring_discards_the_last_card_drawn_this_turn_to_draw_one()
    {
        var game = Start();
        Junk(game);
        Deck(game, "First:1 Last:2 Next:3 Then:4");
        var it = Play(game, "Jandor's Ring", "{6}");
        Assert.False(Offered(game, it, "{2}"));
        Draws(game, 2);
        Pay(game, it, "{2}{T}");
        Assert.Equal(("First,Junk,Next", "Last"), (HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jandors_Ring_needs_the_last_card_still_in_hand_and_drawn_this_turn(bool spent)
    {
        var game = Start();
        var cards = Deck(game, "First:1 Last:2 Next:3");
        var it = Enter(game, "Jandor's Ring");
        Draws(game, 2);
        Assert.True(Offered(game, it, "{2}"));
        if (spent) Discard(game, cards[1]);
        else Turn(game, P1);
        Assert.False(Offered(game, it, "{2}"));
    }

    [Theory]
    [InlineData("Ox", "{3}", 3, 0)]
    [InlineData("Ant", "{3}", 1, 2)]
    [InlineData("Forest", "", 0, 0)]
    public void Knollspine_Invocation_deals_the_mana_value_of_the_card_discarded(string card, string mana, int damage, int left)
    {
        var game = Start(new Do(card + "|P1", number: damage));
        var it = Play(game, "Knollspine Invocation", "{1}{R}{R}");
        Assert.False(Offered(game, it, "{3}"));
        Held(game, Creature("Ox", cost: "{2}{G}"));
        Assert.False(Offered(game, it, "{2}"));
        Held(game, Creature("Ant", cost: "{G}"));
        Held(game, "Forest");
        Act(game, it, mana, left: left);
        Assert.Equal((card, $"20:{20 - damage}"), (GraveOf(game), Lives(game)));
    }

    [Fact]
    public void Sphinx_of_the_Chimes_trades_two_nonland_cards_of_one_name_for_four()
    {
        var game = Start();
        var it = Play(game, "Sphinx of the Chimes", "{4}{U}{U}");
        Assert.Equal("5/6 Flying", Is(game, it));
        Held(game, "Forest");
        Held(game, "Forest");
        Held(game, "Shock");
        Held(game, Creature("Ox"));
        Assert.False(Offered(game, it));
        Held(game, "Shock");
        Pay(game, it);
        Assert.Equal(("Shock,Shock", 7, 36), (GraveOf(game), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Mine|Theirs", "Spared", "Mine", "Theirs")]
    [InlineData("Theirs|Spared", "", "", "Spared,Theirs")]
    public void Faerie_Macabre_exiles_up_to_two_cards_from_any_graveyards_from_the_hand(string wants, string left, string mine, string theirs)
    {
        var game = Start(new Do(wants));
        Assert.Equal("2/2 Flying", Is(game, Play(game, "Faerie Macabre", "{1}{B}{B}")));
        Grave(game, "Forest");
        Grave(game, Creature("Mine"));
        Grave(game, Creature("Theirs"), P1);
        Grave(game, Creature("Spared"), P1);
        var it = Held(game, "Faerie Macabre");
        Turn(game, P1);
        Pay(game, it);
        Assert.Equal((mine, theirs, left), (ExileOf(game), ExileOf(game, P1), GraveOf(game, P1)));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("+0/+1", "2/3")]
    [InlineData("+1/+0", "3/2")]
    public void Dwarven_Armorer_puts_one_of_two_counters_on_a_creature(string kind, string size)
    {
        var game = Start(new Do("Mine|Junk", says: kind));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Dwarven Armorer", "{R}");
        Assert.Equal("0/2", PT(game, it));
        Assert.False(Offered(game, it, "{R}"));
        Junk(game);
        Pay(game, it, "{R}{T}");
        Assert.Equal((size, 1, "Junk"), (PT(game, mine), Counters(game, mine, kind), GraveOf(game)));
    }

    [Theory]
    [InlineData("Mine", true)]
    [InlineData("P0", false)]
    public void Diplomatic_Escort_counters_a_spell_that_targets_a_creature(string aim, bool counters)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Diplomatic Escort", "{1}{U}");
        Junk(game);
        Assert.False(Offered(game, it, "{U}"));
        var shock = Against(game, "Shock", "{R}", aim);
        Assert.Equal(counters, Offered(game, it, "{U}"));
        if (!counters) return;
        Pay(game, it, "{U}{T}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 0, "Junk"), (In(game, shock), In(game, mine), Damage(game, mine), GraveOf(game)));
    }

    [Fact]
    public void Diplomatic_Escort_counters_an_ability_that_targets_a_creature()
    {
        var game = Start(null, new Do("Mine"));
        var mine = Mine(game, 1, 1);
        var tim = Put(game, "Prodigal Sorcerer", P1);
        var it = Enter(game, "Diplomatic Escort");
        Junk(game);
        Act(game, tim, "", by: P1, settle: false);
        Pay(game, it, "{U}{T}");
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, mine), Damage(game, mine), game.State.Stack.Count));
    }

    [Theory]
    [InlineData("Foe|P1", 1, 19)]
    [InlineData("P1", 0, 18)]
    public void Arc_Mage_divides_two_damage_among_one_or_two_targets(string wants, int marked, int life)
    {
        var game = Start(new Do(wants, number: 1));
        var foe = Foe(game);
        var it = Play(game, "Arc Mage", "{2}{R}");
        Assert.False(Offered(game, it, "{2}{R}"));
        Junk(game);
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal((marked, $"20:{life}", "Junk"), (Damage(game, foe), Lives(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Misty_Knight_draws_for_each_card_you_have_discarded_this_turn(int before, int drawn)
    {
        var game = Start();
        var it = Play(game, "Misty Knight, Hero for Hire", "{1}{R}");
        Assert.Equal("3/1", PT(game, it));
        Discard(game, Junk(game));
        Turn(game, P1);
        Turn(game, P0);
        Times(before, () => Discard(game, Junk(game)));
        Discard(game, Junk(game, P1), P1);
        Assert.False(Offered(game, it, "{2}"));
        Junk(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal((drawn, 40 - drawn, 2 + before), (Hand(game), Library(game), Buried(game)));
    }

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    [Fact]
    public void Mageta_the_Lion_destroys_every_other_creature_beyond_regeneration()
    {
        var game = Start();
        var (mine, bones, stone) = (Mine(game), Put(game, "Drudge Skeletons", P1), Stone(game, P1));
        Use(game, bones, by: P1);
        var it = Play(game, "Mageta the Lion", "{3}{W}{W}");
        Junk(game);
        Assert.False(Offered(game, it, "{2}{W}{W}"));
        Junk(game);
        Pay(game, it, "{2}{W}{W}{T}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", 0), (Zones(game, mine, bones, stone, it), Hand(game)));
    }

    [Theory]
    [InlineData("Ox", true)]
    [InlineData("Ant", false)]
    public void Hisoka_counters_a_spell_of_the_mana_value_discarded(string card, bool countered)
    {
        var game = Start(new Do(card));
        var it = Play(game, "Hisoka, Minamo Sensei", "{2}{U}{U}");
        Assert.Equal("1/3", PT(game, it));
        Held(game, Creature("Ox", cost: "{2}{G}"));
        Held(game, Creature("Ant", cost: "{1}{G}"));
        var spell = Against(game, Body("Spell", cost: "{1}{W}{W}", keywords: "Flash"), "{1}{W}{W}");
        Pay(game, it, "{2}{U}");
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, card), (In(game, spell), GraveOf(game)));
        Assert.Equal("Spell:1", Offers(game)[0]);
    }

    [Theory]
    [InlineData("P1", 18, 5)]
    [InlineData("Walker", 20, 3)]
    public void Fodder_Tosser_hits_a_player_or_planeswalker(string wants, int life, int loyalty)
    {
        var game = Start(new Do(wants));
        Foe(game);
        var walker = Walker(game, owner: P1);
        var it = Play(game, "Fodder Tosser", "{3}");
        Assert.False(Offered(game, it));
        Junk(game);
        Pay(game, it, "{T}");
        Assert.Equal(($"20:{life}", loyalty, "Junk"), (Lives(game), Loyalty(game, walker), GraveOf(game)));
        Assert.Contains("P0,P1,Walker:1", Offers(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Lions_Eye_Diamond_makes_three_mana_of_a_color_for_itself_and_the_hand(int cards)
    {
        var game = Start(new Do(says: "blue"));
        var it = Play(game, "Lion's Eye Diamond", "");
        Times(cards, () => Junk(game));
        Assert.Equal("UUU", Makes(game, it));
        Assert.Equal((Zone.Graveyard, 0, cards + 1), (In(game, it), Hand(game), Buried(game)));
    }

    [Fact]
    public void Lions_Eye_Diamond_cannot_pay_for_a_card_in_the_hand_but_for_one_in_the_graveyard()
    {
        var game = Start(new Do(says: "blue"));
        var it = Enter(game, "Lion's Eye Diamond");
        var (held, back) = (Held(game, Creature("Held", cost: "{U}{U}{U}")), Grave(game, "Think Twice"));
        Assert.Equal((false, false), (For(game, held, ""), For(game, back, "")));
        Assert.Equal("UUU", Makes(game, it));
        game.Emit(new PriorityGiven(P0));
        Assert.True(Open(game, back));
    }

    [Theory]
    [InlineData("{R}")]
    [InlineData("{U}")]
    public void Nivmagus_Elemental_eats_an_instant_or_sorcery_spell_of_yours(string mana)
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Nivmagus Elemental", mana);
        Assert.Equal("1/2", PT(game, it));
        Held(game, "Shock");
        var beast = As(game, Creature("Beast"), "{1}{G}", settle: false);
        Against(game, Trick("{1}", "Instant"), "{1}");
        Assert.False(Offered(game, it));
        Settle(game);
        var shock = As(game, "Shock", "{R}", settle: false);
        Pay(game, it);
        Assert.Equal((Zone.Exile, "20:20", "3/4", 2), (In(game, shock), Lives(game), PT(game, it), Counters(game, it)));
        Assert.Equal(Zone.Battlefield, In(game, beast));
    }

    [Fact]
    public void The_Stasis_Coffin_protects_you_from_everything_until_your_next_turn()
    {
        var game = Start(null, new Do("P0|P1"));
        var it = Play(game, "The Stasis Coffin", "{3}");
        var foe = Foe(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P1);
        Cast(game, "Flame Rift", P1);
        Assert.Equal("20:16", Lives(game));
        Assert.True(Held(game, "Shock", P1) is var shock && For(game, shock, "{R}", by: P1));
        As(game, shock, "{R}", by: P1);
        Assert.Equal("Foe,P1:1", Asked(game, P1));
        Declare(game, foe);
        Strike(game);
        Assert.Equal("20:14", Lives(game));
        Lose(game, 1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Cast(game, "Flame Rift");
        Assert.Equal("15:10", Lives(game));
    }

    [Theory]
    [InlineData("A B C D", "A,C")]
    [InlineData("A", "A")]
    public void Watchers_of_the_Dead_leave_each_opponent_two_cards_of_their_choice(string cards, string kept)
    {
        var game = Start(new Do("B|D"), new Do("A|C"));
        foreach (var card in cards.Split(' ')) Grave(game, Creature(card), P1);
        Grave(game, "Shock");
        var it = Play(game, "Watchers of the Dead", "{2}");
        Assert.Equal("2/2 Colorless Artifact Creature Cat", Looks(game, it));
        Pay(game, it);
        Assert.Equal((kept, Zone.Exile, "Shock", cards.Length > 1 ? "B,D" : ""), (GraveOf(game, P1), In(game, it), GraveOf(game), ExileOf(game, P1)));
    }

    [Fact]
    public void Wall_of_Roots_withers_for_a_green_mana_once_each_turn()
    {
        var game = Start();
        var it = Play(game, "Wall of Roots", "{1}{G}");
        Assert.Equal("0/5 Defender", Is(game, it));
        Assert.Equal(("G", "0/4", 1, false), (Makes(game, it), PT(game, it), Counters(game, it, "-0/-1"), Tapped(game, it)));
        Assert.Null(Makes(game, it));
        Turn(game, P1);
        Assert.Equal(("G", "0/3"), (Makes(game, it), PT(game, it)));
        Turn(game, P0);
        var spell = Held(game, Creature("Ant", cost: "{1}{G}"));
        As(game, spell, "{1}");
        Assert.Equal(("0/2", Zone.Battlefield), (PT(game, it), In(game, spell)));
    }

    [Theory]
    [InlineData("{R}", "{1}{R}{W}", true)]
    [InlineData("{R}", "{G}", false)]
    [InlineData("{1}", "{2}", false)]
    public void Illuminated_Folio_shows_two_cards_that_share_a_color_to_draw(string one, string other, bool may)
    {
        var game = Start();
        var it = Play(game, "Illuminated Folio", "{5}");
        ObjectId[] cards = [Held(game, Trick(one, name: "One")), Held(game, Trick(other, name: "Other"))];
        Assert.Equal(may, Offered(game, it, "{1}"));
        if (!may) return;
        Pay(game, it, "{1}{T}");
        Assert.Equal((3, "Hand,Hand", true, true), (Hand(game), Zones(game, cards), Known(game, cards[0], P1), Known(game, cards[1], P1)));
    }

    [Theory]
    [InlineData("A+B", 6)]
    [InlineData("A+B+C", 9)]
    [InlineData("", 0)]
    public void Martyr_of_Sands_gains_three_life_for_each_white_card_shown(string shown, int life)
    {
        var count = shown.Split('+', StringSplitOptions.RemoveEmptyEntries).Length;
        var game = Start(new Do(shown.Replace('+', '|'), number: count, few: true));
        foreach (var name in new[] { "A", "B", "C" }) Held(game, Creature(name, cost: "{W}"));
        var red = Held(game, Creature("Red", cost: "{R}"));
        var it = Play(game, "Martyr of Sands", "{W}");
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, 20 + life, 4, false), (In(game, it), Life(game), Hand(game), Known(game, red, P1)));
    }

    [Fact]
    public void Soldevi_Sage_draws_three_for_two_lands_and_discards_one_of_them()
    {
        var game = Start(new Do("Junk|Two"));
        Junk(game);
        Deck(game, "One:1 Two:2 Three:3");
        var it = Play(game, "Soldevi Sage", "{1}{U}");
        Lands(game, "Swamp", 1);
        Lands(game, "Plains", 2, P1);
        Assert.False(Offered(game, it));
        Lands(game, "Swamp", 1);
        Pay(game, it, "{T}");
        Assert.Equal(("Swamp,Swamp,Two", "Junk,One,Three"), (GraveOf(game), HandOf(game)));
        Assert.Contains("One,Three,Two:1", Offers(game));
    }

    [Fact]
    public void Copper_Leaf_Angel_grows_by_each_land_sacrificed()
    {
        var game = Start(new Do("Swamp", number: 2));
        Lands(game, "Swamp", 3);
        Tire(game, [.. game.State.Battlefield.Select(x => x.Id)]);
        var it = Play(game, "Copper-Leaf Angel", "{5}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Pay(game, it, "{T}");
        Assert.Equal(("4/4", 2, 1), (PT(game, it), Counters(game, it), On(game, "Swamp")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cleaver_Skaab_makes_two_copies_of_the_zombie_sacrificed(bool token)
    {
        var game = Start();
        var it = Play(game, "Cleaver Skaab", "{3}{U}");
        Assert.Equal("2/4 Blue Creature Horror Zombie", Looks(game, it));
        Mine(game);
        Foe(game, type: "Zombie");
        Assert.False(Offered(game, it, "{3}"));
        var other = Put(game, Body("Corpse", 3, 1, "Zombie", "{B}", "Flying") with { IsToken = token }, P0);
        Count(game, other, "+1/+1", 2);
        Pay(game, it, "{3}{T}");
        Assert.Equal("3/1 Black Creature Zombie, 3/1 Black Creature Zombie", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        if (!token) Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Fact]
    public void Magma_Vein_burns_each_creature_without_flying_for_a_land()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, keywords: "Flying"), Foe(game, keywords: "Flying")];
        var it = Play(game, "Magma Vein", "{2}{R}");
        Assert.False(Offered(game, it, "{R}"));
        Tire(game, Put(game, "Swamp"));
        Pay(game, it, "{R}");
        Assert.Equal(("1,1,0,0", "20:20", "Swamp"), (string.Join(",", all.Select(x => Damage(game, x))), Lives(game), GraveOf(game)));
    }

    [Fact]
    public void Intruding_Soulrager_trades_a_room_for_two_damage_and_a_card()
    {
        var game = Start();
        var it = Play(game, "Intruding Soulrager", "{U}{R}");
        Assert.Equal("2/2 Vigilance", Is(game, it));
        Charm(game);
        Put(game, "Bottomless Pool // Locker Room", P1);
        Assert.False(Offered(game, it));
        var room = Put(game, "Bottomless Pool // Locker Room");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, "20:18", 1, 0), (In(game, room), Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Badlands", "red", "R")]
    [InlineData("Badlands", "black", "B")]
    [InlineData("Badlands", "green", "B|R")]
    [InlineData("Wastes", "", "C")]
    [InlineData("Evolving Wilds", "", "")]
    public void Squandered_Resources_turns_a_land_into_mana_it_could_make(string land, string says, string made)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Squandered Resources", "{B}{G}");
        Assert.Null(Makes(game, it));
        var id = Put(game, land);
        Tire(game, id);
        Assert.Contains(Makes(game, it), made.Split('|'));
        Assert.Equal(Zone.Graveyard, In(game, id));
    }

    [Theory]
    [InlineData("Viscera Seer", "Next", "Top")]
    [InlineData("Mine", "Top", "Next")]
    public void Viscera_Seer_scries_for_a_creature(string fed, string top, string second)
    {
        var game = Start(new Do(fed == "Mine" ? "Mine" : "Viscera Seer|Top", few: true));
        Deck(game, "Top:1 Next:2");
        Mine(game);
        Foe(game);
        var it = Play(game, "Viscera Seer", "{B}");
        Pay(game, it);
        Assert.Equal((fed, "1", top), (GraveOf(game), Scried(game), TopOf(game, 1)));
        Assert.Equal(fed == "Mine" ? "Forest" : second, BottomOf(game, 1));
    }

    [Fact]
    public void Atogatog_grows_by_the_power_of_the_atog_sacrificed()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Atogatog", "{W}{U}{B}{R}{G}");
        Mine(game, name: "Bear");
        Foe(game, type: "Atog");
        var atog = Mine(game, 3, 1, type: "Atog");
        Count(game, atog, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal(("9/9", "Mine"), (PT(game, it), GraveOf(game)));
        Assert.Equal("Atogatog,Mine:1", Asked(game));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Parallax_Inhibitor_puts_a_fade_counter_on_each_of_your_permanents_with_fading()
    {
        var game = Start();
        ObjectId[] all = [Enter(game, "Blastoderm"), Enter(game, "Parallax Wave"), Enter(game, "Blastoderm", P1), Mine(game)];
        Assert.Equal("3,5,3,0", Counted(game, "fade", all));
        var it = Play(game, "Parallax Inhibitor", "{2}");
        Pay(game, it, "{1}{T}");
        Assert.Equal(("4,6,3,0", Zone.Graveyard), (Counted(game, "fade", all), In(game, it)));
    }

    [Fact]
    public void Chromatic_Sphere_makes_a_mana_and_draws_a_card_by_way_of_the_stack()
    {
        var game = Start(new Do(says: "blue"));
        var it = Play(game, "Chromatic Sphere", "{1}");
        Pay(game, it, "{1}{T}", settle: false);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), game.State.Stack.Count, Hand(game)));
        ResolveTop(game);
        Assert.Equal(("U", 1), (Pooled(game), Hand(game)));
    }

    /// <summary>"Activated abilities of sources with the chosen name can't be activated unless they're mana abilities": those that draw or mill aren't any more (605.1a).</summary>
    [Theory]
    [InlineData("Chromatic Sphere", "{1}{T}", false)]
    [InlineData("Millikin", "{T}", false)]
    [InlineData("Izzet Signet", "{1}{T}", true)]
    [InlineData("Prophetic Prism", "{1}{T}", true)]
    public void Pithing_Needle_stops_a_mana_maker_that_moves_library_cards(string name, string cost, bool still)
    {
        var game = Start(new Do(says: name));
        var it = Put(game, name);
        Assert.True(Offered(game, it, cost));
        Play(game, "Pithing Needle", "{1}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal(still, Offered(game, it, cost));
    }

    [Theory]
    [InlineData("Chromatic Sphere", false)]
    [InlineData("Izzet Signet", true)]
    public void Under_a_Pithing_Needle_a_payment_uses_mana_abilities_alone(string named, bool still)
    {
        var game = Start(new Do(says: named));
        Put(game, named);
        Play(game, "Pithing Needle", "{1}");
        foreach (var it in game.State.Battlefield.Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(it.Id));
        Put(game, "Wastes");
        var bolt = Held(game, "Lightning Bolt");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(still, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bolt));
    }

    [Fact]
    public void Wall_of_Corpses_takes_the_creature_it_blocks_with_it()
    {
        var game = Start();
        var it = Play(game, "Wall of Corpses", "{1}{B}");
        Assert.Equal("0/2 Defender", Is(game, it));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        Assert.False(Offered(game, it, "{B}"));
        Assert.Equal("Wall of Corpses", Blocks(game, (it, foe)));
        Pay(game, it, "{B}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "Foe:1"), (Zones(game, it, foe, other), Asked(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soul_Snare_exiles_a_creature_attacking_you_or_your_planeswalker(bool walker)
    {
        var game = Start();
        var it = Play(game, "Soul Snare", "{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, name: "Idle");
        Declare(game, mine);
        Assert.False(Offered(game, it, "{W}"));
        Strike(game);
        if (walker) Of(game, P1).At = Walker(game);
        Turn(game, P1);
        Declare(game, foe);
        Pay(game, it, "{W}");
        Assert.Equal(("Graveyard,Exile", "Foe:1"), (Zones(game, it, foe), Asked(game)));
    }

    [Fact]
    public void Soul_Snare_misses_the_attacker_of_a_planeswalker_that_is_gone()
    {
        var game = Start();
        var it = Enter(game, "Soul Snare");
        var foe = Foe(game);
        var walker = Walker(game);
        Of(game, P1).At = walker;
        Turn(game, P1);
        Declare(game, foe);
        Pay(game, it, "{W}", settle: false);
        game.MoveToZone(walker, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Mine", true)]
    [InlineData("Foe", false)]
    [InlineData("Saffi Eriksdotter", false)]
    public void Saffi_Eriksdotter_returns_a_creature_put_into_your_graveyard_this_turn(string wants, bool back)
    {
        var game = Start(new Do(wants));
        var mine = Mine(game);
        var foe = Foe(game);
        var it = Play(game, "Saffi Eriksdotter", "{G}{W}");
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Dies(game, mine);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, In(game, mine));
        if (!back) return;
        Assert.Equal(1, On(game, "Mine"));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Saffi_Eriksdotter_saves_nothing_after_her_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Pay(game, Enter(game, "Saffi Eriksdotter"));
        Turn(game, P1);
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Elvish_Eulogist_gains_a_life_for_each_elf_card_in_your_graveyard_itself_among_them()
    {
        var game = Start();
        Grave(game, "Elvish Mystic");
        Grave(game, "Llanowar Elves");
        Grave(game, Bear);
        Grave(game, "Elvish Mystic", P1);
        var it = Play(game, "Elvish Eulogist", "{G}");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "23:20"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Mistcaller_exiles_nontoken_creatures_that_enter_uncast_this_turn()
    {
        var game = Start();
        var it = Play(game, "Mistcaller", "{U}");
        ObjectId[] dead = [Grave(game, Creature("Mine")), Grave(game, Creature("Foe"), P1), Grave(game, Creature("Later"), P1), Grave(game, Thing("Stone", "{1}", "Artifact"))];
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Raise(game, dead[0]);
        Raise(game, dead[1], P1);
        Raise(game, dead[3]);
        var cast = As(game, Creature("Cast"), "{1}{G}");
        Cast(game, "Raise the Alarm");
        Assert.Equal(("Exile,Exile,Graveyard,Battlefield,Battlefield", 2), (Zones(game, [.. dead, cast]), Tokens(game).Count));
        Turn(game, P1);
        Raise(game, dead[2], P1);
        Assert.Equal(Zone.Battlefield, In(game, dead[2]));
    }

    [Fact]
    public void Sandstone_Deadfall_destroys_an_attacker_for_itself_and_two_lands()
    {
        var game = Start();
        var it = Play(game, "Sandstone Deadfall", "{3}");
        var foe = Foe(game);
        Foe(game, name: "Idle");
        Lands(game, "Swamp", 2);
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Declare(game, foe);
        Pay(game, it, "{T}");
        Assert.Equal(("Graveyard,Graveyard", "Sandstone Deadfall,Swamp,Swamp", "Foe:1"), (Zones(game, it, foe), GraveOf(game), Asked(game)));
    }

    [Fact]
    public void Heritage_Druid_makes_three_green_mana_of_three_untapped_elves_even_new_ones()
    {
        var game = Start();
        var elf = Put(game, "Elvish Mystic");
        Put(game, "Elvish Mystic", P1);
        var tired = Mine(game, type: "Elf");
        Tire(game, tired);
        var it = Held(game, "Heritage Druid");
        As(game, it, "{G}");
        Assert.Null(Makes(game, it));
        var late = As(game, Creature("Late", type: "Elf", cost: "{G}"), "{G}");
        Assert.Equal(("GGG", "TTT"), (Makes(game, it), Turned(game, it, elf, late)));
    }

    [Theory]
    [InlineData("Badlands", "black", "B")]
    [InlineData("Badlands", "red", "R")]
    [InlineData("Wastes", "", "C")]
    [InlineData("Vivid Crag", "green", "G")]
    public void Benthic_Explorers_untap_an_opponents_land_for_mana_it_could_make(string land, string says, string made)
    {
        var game = Start(new Do(land, says: says));
        var it = Play(game, "Benthic Explorers", "{3}{U}");
        Assert.Equal("2/4", PT(game, it));
        Tire(game, Put(game, "Forest"));
        var theirs = Put(game, land, P1);
        game.Emit(new Untapped(theirs));
        Assert.Null(Makes(game, it));
        Tire(game, theirs);
        Assert.Equal((made, "TU"), (Makes(game, it), Turned(game, it, theirs)));
    }

    [Theory]
    [InlineData("{3}{T}", true, 1, Zone.Battlefield)]
    [InlineData("{3}{T}", false, 1, Zone.Hand)]
    [InlineData("{U}{T}", true, 0, Zone.Hand)]
    public void Crystal_Shard_bounces_a_creature_for_either_cost_unless_its_controller_pays(string cost, bool pays, int lands, Zone to)
    {
        var game = Start(null, new Do(yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Crystal Shard", "{3}");
        Lands(game, "Plains", lands, P1);
        Pay(game, it, cost);
        Assert.Equal((to, pays && lands > 0), (In(game, foe), game.State.Battlefield.Any(x => x.Card.Name == "Plains" && x.Tapped)));
    }

    [Fact]
    public void Mystic_Compass_turns_a_land_into_a_basic_land_type_of_your_choice_until_end_of_turn()
    {
        var game = Start(new Do("Badlands", says: "Island"));
        var land = Put(game, "Badlands", P1);
        var it = Play(game, "Mystic Compass", "{2}");
        Pay(game, it, "{1}{T}");
        Assert.Equal(("Colorless Land Island", "U"), (Looks(game, land), TapsFor(game, land)));
        Turn(game, P1);
        Assert.Equal(("Colorless Land Mountain Swamp", "BR"), (Looks(game, land), TapsFor(game, land)));
    }

    static bool Snow(Game game, ObjectId id) => Now(game, id).Supertypes.Contains("Snow");

    [Fact]
    public void Arcums_Weathervane_thaws_a_snow_land_and_snows_a_basic_one_in()
    {
        var game = Start();
        var (snow, plain) = (Put(game, "Snow-Covered Forest", P1), Put(game, "Swamp", P1));
        Put(game, "Badlands", P1);
        var it = Play(game, "Arcum's Weathervane", "{2}");
        Assert.Equal((true, false), (Snow(game, snow), Snow(game, plain)));
        Pay(game, it, "{2}{T}", "no longer snow");
        Assert.Equal("Snow-Covered Forest:1", Asked(game));
        game.Emit(new Untapped(it));
        Wants(game, "Swamp");
        Pay(game, it, "{2}{T}", "becomes snow");
        Assert.Equal("Snow-Covered Forest,Swamp:1", Asked(game));
        Turn(game, P1);
        Assert.Equal((false, true, "G", "B"), (Snow(game, snow), Snow(game, plain), TapsFor(game, snow), TapsFor(game, plain)));
        Assert.Contains("Basic", Now(game, snow).Supertypes);
    }

    [Fact]
    public void Obelisk_of_Undoing_returns_a_permanent_you_both_own_and_control()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Taken(game, Foe(game, name: "Stolen"), P0);
        Taken(game, Mine(game, name: "Lost"), P1);
        var it = Play(game, "Obelisk of Undoing", "{1}");
        Pay(game, it, "{6}{T}");
        Assert.Equal((Zone.Hand, "Mine,Obelisk of Undoing:1"), (In(game, mine), Asked(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Steadfast_Armasaur_deals_its_toughness_to_what_it_fights(bool attacks)
    {
        var game = Start();
        var it = Play(game, "Steadfast Armasaur", "{3}{W}");
        Assert.Equal("2/3 Vigilance", Is(game, it));
        Count(game, it, "+1/+1", 1);
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        Assert.False(Offered(game, it, "{1}{W}"));
        if (attacks)
        {
            Declare(game, it);
            Blocks(game, (foe, it));
        }
        else
        {
            Turn(game, P1);
            Declare(game, foe, other);
            Blocks(game, (it, foe));
        }
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal((4, 0, "Foe:1"), (Damage(game, foe), Damage(game, other), Asked(game)));
    }

    [Theory]
    [InlineData(5, 17, 18)]
    [InlineData(1, 19, 20)]
    [InlineData(4, 18, 18)]
    public void Banshee_splits_X_damage_between_a_target_and_you(int x, int mine, int theirs)
    {
        var game = Start(new Do("P1", number: x));
        var it = Play(game, "Banshee", "{2}{B}{B}");
        Assert.Equal("0/1", PT(game, it));
        Act(game, it, $"{{{x}}}");
        Assert.Equal(($"{mine}:{theirs}", true), (Lives(game), Tapped(game, it)));
    }

    [Fact]
    public void Banshee_hurts_nobody_when_its_target_is_gone()
    {
        var game = Start(new Do("Foe", number: 4));
        var foe = Foe(game);
        Act(game, Put(game, "Banshee"), "{4}", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Doubling_Cube_doubles_each_type_of_mana_left_without_the_stack()
    {
        var game = Start();
        var it = Play(game, "Doubling Cube", "{2}");
        Assert.False(Offered(game, it, "{2}"));
        Act(game, it, "{4}{W}{W}{U}", settle: false, left: 8);
        Assert.Equal(("WWWWUUCC", 0, true), (Pooled(game), game.State.Stack.Count, Tapped(game, it)));
    }

    [Fact]
    public void Soul_Conduit_exchanges_the_life_totals_of_two_players()
    {
        var game = Start();
        Gain(game, 3);
        Gain(game, -13, P1);
        var it = Play(game, "Soul Conduit", "{6}");
        Pay(game, it, "{6}{T}");
        Assert.Equal(("7:23", "P0,P1:2"), (Lives(game), Asked(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_Sculptor_makes_a_creature_an_enchantment_until_a_creature_spell_is_cast(bool mine)
    {
        var game = Start();
        var foe = Put(game, "Serra Angel", P1);
        var it = Play(game, "Soul Sculptor", "{2}{W}");
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal(("White Enchantment", false, false), (Looks(game, foe), Has(game, foe, "Flying"), Has(game, foe, "Vigilance")));
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.Equal("White Enchantment", Looks(game, foe));
        As(game, Body("Spell", cost: "{G}", keywords: "Flash"), "{G}", by: mine ? P0 : P1, settle: false);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Assert.Equal(("4/4 White Creature Angel", "4/4 Flying,Vigilance"), (Looks(game, foe), Is(game, foe)));
    }

    [Fact]
    public void Nantuko_Mentor_doubles_the_power_of_a_creature_and_adds_as_much_toughness()
    {
        var game = Start();
        var foe = Foe(game, 3, 2);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Nantuko Mentor", "{2}{G}");
        Pay(game, it, "{2}{G}{T}", settle: false);
        Count(game, foe, "+1/+1", 1);
        Settle(game);
        Assert.Equal("10/9", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/4", PT(game, foe));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "{2}")]
    public void Bargaining_Table_draws_for_as_much_mana_as_an_opponent_has_cards(int cards, string mana)
    {
        var game = Start();
        var it = Play(game, "Bargaining Table", "{5}");
        Times(cards, () => Junk(game, P1));
        Times(3, () => Junk(game));
        Pay(game, it, mana + "{T}");
        Assert.Equal((4, cards), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Bargaining_Table_takes_no_more_mana_than_the_cards_in_the_hand()
    {
        var game = Start();
        Junk(game, P1);
        Act(game, Enter(game, "Bargaining Table"), "{3}", left: 2);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Yurlok_gives_each_player_mana_and_burns_those_who_lose_it()
    {
        var game = Start();
        var it = Play(game, "Yurlok of Scorch Thrash", "{1}{B}{R}{G}");
        Assert.Equal("4/4 Vigilance", Is(game, it));
        Act(game, it, "{1}", left: 3, settle: false);
        Assert.Equal(("BRG", 0, 3, true), (Pooled(game), game.State.Stack.Count, game.P1().Pool.Total, Tapped(game, it)));
        As(game, Trick("{B}{R}"), "{B}{R}");
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Go(game, Step.BeginCombat);
        Assert.Equal(("19:17", 0, 0), (Lives(game), game.P0().Pool.Total, game.P1().Pool.Total));
        Go(game, Step.Main2);
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Al_abaras_Carpet_prevents_the_damage_of_attackers_without_flying()
    {
        var game = Start();
        var it = Play(game, "Al-abara's Carpet", "{5}");
        var (foe, flyer) = (Foe(game, 3, 3), Foe(game, 1, 1, "Flyer", keywords: "Flying"));
        var idle = Foe(game, name: "Idle");
        var mine = Mine(game, 1, 9);
        Turn(game, P1);
        Pay(game, it, "{5}{T}");
        Hit(game, idle, P0, 2, false);
        var late = Foe(game, 4, 4, "Late");
        Declare(game, foe, flyer, late);
        Hit(game, foe, P0, 5, false);
        Blocks(game, (mine, late));
        Strike(game);
        Assert.Equal(("17:20", 4), (Lives(game), Damage(game, mine)));
        Turn(game, P0);
        Turn(game, P1);
        game.Emit(new Untapped(foe));
        Declare(game, foe);
        Strike(game);
        Assert.Equal("14:20", Lives(game));
    }

    [Theory]
    [InlineData("Foe", "20:20")]
    [InlineData("Other", "18:20")]
    public void Labyrinth_of_Skophos_takes_an_attacker_out_of_combat(string wants, string lives)
    {
        var game = Start(new Do(wants));
        var it = PlayLand(game, "Labyrinth of Skophos");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var (foe, other) = (Foe(game), Foe(game, 1, 1, "Other"));
        Foe(game, name: "Idle");
        var wall = Mine(game);
        Assert.False(Offered(game, it, "{4}"));
        Turn(game, P1);
        Declare(game, foe, other);
        Blocks(game, (wall, other));
        Pay(game, it, "{4}{T}");
        Strike(game);
        Assert.Equal((lives, true, "Foe,Mine,Other:1"), (Lives(game), Tapped(game, foe), Asked(game)));
    }

    [Fact]
    public void Labyrinth_of_Skophos_takes_a_blocker_out_and_its_attacker_stays_blocked()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Labyrinth of Skophos");
        var (mine, foe) = (Mine(game), Foe(game));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Pay(game, it, "{4}{T}");
        Strike(game);
        Assert.Equal(("20:20", 0, 0), (Lives(game), Damage(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData("{R} {1}{R} {R}{W} {W} {U} {R} {R} {R}", 6)]
    [InlineData("{1} {2} {R} {R}", 2)]
    public void Grindstone_mills_two_at_a_time_while_they_share_a_color(string cards, int milled)
    {
        var game = Start(new Do("P1"));
        foreach (var cost in cards.Split(' ').Reverse()) Top(game, Trick(cost), P1);
        var it = Play(game, "Grindstone", "{1}");
        Pay(game, it, "{3}{T}");
        Assert.Equal((milled, 0), (Buried(game, P1), Buried(game)));
    }

    [Fact]
    public void Grindstone_stops_when_the_library_is_empty()
    {
        var game = Start(new Do("P1"));
        foreach (var x in game.State.Player(P1).Library.ToList()) game.MoveToZone(x, Zone.Exile, P1);
        Times(3, () => Top(game, "Shock", P1));
        Pay(game, Enter(game, "Grindstone"), "{3}{T}");
        Assert.Equal(3, Buried(game, P1));
    }

    [Fact]
    public void Elkin_Bottle_lets_the_top_card_be_played_until_your_next_upkeep()
    {
        var game = Start();
        var cards = Deck(game, "Rune:1:Instant Ox:2");
        var it = Play(game, "Elkin Bottle", "{3}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Rune", 0), (ExileOf(game), Hand(game)));
        Assert.True(For(game, cards[0], "{1}"));
        Assert.False(For(game, cards[0], ""));
        Turn(game, P1);
        Assert.True(For(game, cards[0], "{1}"));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((false, Zone.Exile), (For(game, cards[0], "{1}"), In(game, cards[0])));
    }

    [Fact]
    public void Elkin_Bottle_gives_a_land_to_play_in_a_main_phase_of_yours()
    {
        var game = Start();
        var land = Top(game, "Swamp");
        Act(game, Enter(game, "Elkin Bottle"), "{3}");
        Assert.True(CanPlayLand(game, land));
        Turn(game, P1);
        Assert.False(CanPlayLand(game, land));
    }

    [Theory]
    [InlineData("A|B", 4)]
    [InlineData("A|B|C", 6)]
    [InlineData("", 0)]
    public void Jasmine_Seer_gains_two_life_for_each_white_card_revealed(string shown, int life)
    {
        var game = Start(new Do(shown, few: true));
        foreach (var name in new[] { "A", "B", "C" }) Held(game, Creature(name, cost: "{W}"));
        Held(game, Creature("Red", cost: "{R}"));
        var it = Play(game, "Jasmine Seer", "{3}{W}");
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal((20 + life, 4, "A,B,C:3"), (Life(game), Hand(game), Asked(game)));
    }

    [Fact]
    public void Decimator_Web_drains_poisons_and_mills_an_opponent()
    {
        var game = Start();
        var it = Play(game, "Decimator Web", "{4}");
        Pay(game, it, "{4}{T}");
        Assert.Equal(("20:18", 1, 6, 0), (Lives(game), game.P1().Poison, Buried(game, P1), Buried(game)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Soldier_of_Fortune_has_a_player_shuffle(string wants)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Soldier of Fortune", "{R}");
        Pay(game, it, "{R}{T}");
        Assert.Equal((wants == "P0", wants == "P1"), (Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Jade_Statue_fights_as_a_golem_until_end_of_combat()
    {
        var game = Start();
        var it = Play(game, "Jade Statue", "{4}");
        Assert.False(Offered(game, it, "{2}"));
        Go(game, Step.BeginCombat);
        Pay(game, it, "{2}");
        Assert.Equal("3/6 Colorless Artifact Creature Golem", Looks(game, it));
        Combat(game, Step.DeclareAttackers, [it]);
        Strike(game);
        Assert.Equal("20:17", Lives(game));
        Go(game, Step.Main2);
        Assert.Equal(("Colorless Artifact", false), (Looks(game, it), Offered(game, it, "{2}")));
        var foe = Foe(game, 3, 3);
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Declare(game, foe);
        Pay(game, it, "{2}");
        Assert.Equal("Jade Statue", Blocks(game, (it, foe)));
        Strike(game);
        Assert.Equal((Zone.Graveyard, "20:17", 3), (In(game, foe), Lives(game), Damage(game, it)));
    }

    [Fact]
    public void Soldevi_Digger_buries_the_top_card_of_the_graveyard_in_the_library()
    {
        var game = Start();
        foreach (var name in new[] { "A", "B", "C" }) Grave(game, Creature(name));
        var it = Play(game, "Soldevi Digger", "{2}");
        Pay(game, it, "{2}");
        Assert.Equal(("A,B", "C"), (GraveOf(game), BottomOf(game, 1)));
        Pay(game, it, "{2}");
        Assert.Equal(("A", "B,C", 42, 40), (GraveOf(game), BottomOf(game, 2), Library(game), Library(game, P1)));
        Assert.Equal("B", TopOf(game, 42).Split(',')[^1]);
    }

    [Fact]
    public void Hallowed_Ground_returns_a_nonsnow_land_of_yours()
    {
        var game = Start();
        var land = Put(game, "Swamp");
        Tire(game, land);
        Tire(game, Put(game, "Snow-Covered Forest"));
        Put(game, "Plains", P1);
        var it = Play(game, "Hallowed Ground", "{1}{W}");
        Pay(game, it, "{W}{W}");
        Assert.Equal((Zone.Hand, "Swamp:1"), (In(game, land), Asked(game)));
    }

    [Fact]
    public void Tranquil_Grove_destroys_all_other_enchantments()
    {
        var game = Start();
        ObjectId[] all = [Charm(game), Charm(game, P1), Put(game, "Tranquil Grove", P1), Stone(game, P1)];
        var it = Play(game, "Tranquil Grove", "{1}{G}");
        Pay(game, it, "{1}{G}{G}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, [.. all, it]));
    }

    [Theory]
    [InlineData(0, 4, "20/4")]
    [InlineData(1, 5, "21/5")]
    public void Evra_exchanges_her_power_with_your_life_total(int counters, int life, string size)
    {
        var game = Start();
        var it = Play(game, "Evra, Halcyon Witness", "{4}{W}{W}");
        Assert.Equal("4/4 Lifelink", Is(game, it));
        if (counters > 0) Count(game, it, "+1/+1", counters);
        Pay(game, it, "{4}");
        Assert.Equal((life, size), (Life(game), PT(game, it)));
        Turn(game, P1);
        Assert.Equal((life, size), (Life(game), PT(game, it)));
    }

    [Fact]
    public void Evra_gone_exchanges_nothing()
    {
        var game = Start();
        var it = Enter(game, "Evra, Halcyon Witness");
        Pay(game, it, "{4}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Deep_Water_has_your_lands_make_blue_mana_this_turn()
    {
        var game = Start();
        var (forest, tomb, theirs) = (Put(game, "Forest"), Put(game, "Ancient Tomb"), Put(game, "Plains", P1));
        var it = Play(game, "Deep Water", "{U}{U}");
        Tire(game, forest, tomb);
        Pay(game, it, "{U}");
        game.Emit(new Untapped(forest));
        game.Emit(new Untapped(tomb));
        var late = Put(game, "Badlands");
        Assert.Equal(("U", "W", "U"), (TapsFor(game, forest), TapsFor(game, theirs), TapsFor(game, late)));
        Assert.Equal("UU", Makes(game, tomb, Color.Blue) ?? Makes(game, tomb));
        game.Emit(new Untapped(forest));
        As(game, Trick("{U}{U}"), "");
        Turn(game, P1);
        Assert.Equal(("G", "BR", "C"), (TapsFor(game, forest), TapsFor(game, late), TapsFor(game, tomb)));
    }

    [Fact]
    public void Argivian_Avenger_shrinks_to_gain_one_of_four_keywords()
    {
        var game = Start(new Do(says: "flying"));
        var it = Play(game, "Argivian Avenger", "{6}");
        Assert.Equal("5/5", Is(game, it));
        Pay(game, it, "{1}");
        Assert.Equal("4/4 Flying", Is(game, it));
        foreach (var (word, now) in new[] { ("vigilance", "3/3 Flying,Vigilance"), ("deathtouch", "2/2 Deathtouch,Flying,Vigilance"), ("haste", "1/1 Deathtouch,Flying,Haste,Vigilance") })
        {
            Wants(game, "", says: word);
            Pay(game, it, "{1}");
            Assert.Equal(now, Is(game, it));
        }
        Turn(game, P1);
        Assert.Equal("5/5", Is(game, it));
    }

    [Fact]
    public void Wicked_Akuba_drains_a_player_it_has_dealt_damage_this_turn()
    {
        var game = Start();
        var it = Play(game, "Wicked Akuba", "{B}{B}");
        var mine = Mine(game);
        Hit(game, mine, P0, 1);
        Assert.False(Offered(game, it, "{B}"));
        Declare(game, it);
        Strike(game);
        Pay(game, it, "{B}");
        Pay(game, it, "{B}");
        Assert.Equal(("19:16", "P1:1"), (Lives(game), Asked(game)));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{B}"));
    }

    [Fact]
    public void Radiant_Kavu_prevents_the_combat_damage_of_blue_and_black_creatures()
    {
        var game = Start();
        var it = Play(game, "Radiant Kavu", "{R}{G}{W}");
        Assert.Equal("3/3", PT(game, it));
        ObjectId[] foes = [Foe(game, 1, 1, "Blue", cost: "{U}"), Foe(game, 2, 2, "Black", cost: "{B}"), Foe(game, 4, 4, "Red", cost: "{R}{B}"), Foe(game, 5, 5, "Green")];
        Turn(game, P1);
        Pay(game, it, "{R}{G}{W}");
        Hit(game, foes[0], P0, 1, false);
        Declare(game, foes);
        Strike(game);
        Assert.Equal("14:20", Lives(game));
    }

    [Theory]
    [InlineData(1, 2, 19)]
    [InlineData(2, 1, 18)]
    public void Vassals_Duty_takes_a_damage_dealt_to_a_legend_of_yours_upon_you(int times, int marked, int life)
    {
        var game = Start(new Do("Chief"));
        Mine(game);
        Put(game, Legend("Theirs"), P1);
        var chief = Put(game, Legend("Chief") with { Toughness = 9 }, P0);
        var it = Play(game, "Vassal's Duty", "{3}{W}");
        Times(times, () => Pay(game, it, "{1}"));
        Hit(game, Foe(game), chief, 3);
        Assert.Equal((marked, life, "Chief:1"), (Damage(game, chief), Life(game), Asked(game)));
        Hit(game, Foe(game), chief, 1);
        Assert.Equal((marked + 1, life), (Damage(game, chief), Life(game)));
    }

    [Theory]
    [InlineData(false, 0, "20:17")]
    [InlineData(true, 3, "20:20")]
    public void Mirrorwood_Treefolk_sends_the_next_damage_to_any_target_instead(bool gone, int marked, string lives)
    {
        var game = Start(new Do(gone ? "Foe" : "P1"));
        var foe = Foe(game);
        var it = Play(game, "Mirrorwood Treefolk", "{3}{G}");
        Assert.Equal("2/4", PT(game, it));
        Pay(game, it, "{2}{R}{W}");
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Hit(game, Stone(game, P1), it, 3);
        Assert.Equal((marked, lives), (Damage(game, it), Lives(game)));
        if (gone) return;
        Hit(game, Stone(game, P1), it, 2);
        Assert.Equal((2, lives), (Damage(game, it), Lives(game)));
    }

    [Fact]
    public void Mirrorwood_Treefolk_sends_on_all_the_damage_of_a_combat_at_once()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Mirrorwood Treefolk");
        Pay(game, it, "{2}{R}{W}");
        ObjectId[] foes = [Foe(game), Foe(game, 3, 3)];
        Declare(game, it);
        Blocks(game, (foes[0], it), (foes[1], it));
        Strike(game);
        Assert.Equal((0, "20:15"), (Damage(game, it), Lives(game)));
    }

    [Fact]
    public void Words_of_Worship_gain_five_life_in_place_of_the_next_draw()
    {
        var game = Start();
        var it = Play(game, "Words of Worship", "{2}{W}");
        Pay(game, it, "{1}");
        Draws(game, 1, P1);
        Assert.Equal(("20:20", 1), (Lives(game), Hand(game, P1)));
        Draws(game, 2);
        Assert.Equal(("25:20", 1, 39), (Lives(game), Hand(game), Library(game)));
        Pay(game, it, "{1}");
        Turn(game, P1);
        Draws(game, 1);
        Assert.Equal((25, 2), (Life(game), Hand(game)));
    }

    [Fact]
    public void Mutavault_becomes_a_creature_of_every_type_and_stays_a_land()
    {
        var game = Start();
        var it = PlayLand(game, "Mutavault");
        Assert.Equal("C", TapsFor(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Tire(game, it);
        Pay(game, it, "{1}");
        var now = Now(game, it);
        Assert.Equal(("2/2", "Creature,Land", "C"), (PT(game, it), string.Join(",", now.Types.Order()), TapsFor(game, it)));
        var (sliver, goblin) = (Put(game, "Muscle Sliver"), Put(game, "Goblin King"));
        Assert.Equal("4/4", PT(game, it));
        foreach (var lord in new[] { sliver, goblin }) game.MoveToZone(lord, Zone.Hand);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Strike(game);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Fact]
    public void Wishful_Merfolk_attacks_as_a_human()
    {
        var game = Start();
        var it = Play(game, "Wishful Merfolk", "{1}{U}");
        Assert.Equal(("3/2 Defender", ""), (Is(game, it), Declare(game, it)));
        Pay(game, it, "{1}{U}");
        Assert.Equal(("3/2 Blue Creature Human", "Wishful Merfolk"), (Looks(game, it), Declare(game, it)));
        Turn(game, P1);
        Assert.Equal(("3/2 Blue Creature Merfolk", "3/2 Defender"), (Looks(game, it), Is(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soldevi_Sentry_regenerates_and_lets_an_opponent_draw(bool draws)
    {
        var game = Start(null, new Do(yes: draws));
        var it = Play(game, "Soldevi Sentry", "{1}");
        Assert.Equal("1/1 Colorless Artifact Creature Soldier", Looks(game, it));
        Pay(game, it, "{1}");
        Assert.Equal(0, Hand(game, P1));
        Smash(game, it);
        Assert.Equal((Zone.Battlefield, true, draws ? 1 : 0, 0), (In(game, it), Tapped(game, it), Hand(game, P1), Hand(game)));
        Smash(game, it);
        Assert.Equal((Zone.Graveyard, draws ? 1 : 0), (In(game, it), Hand(game, P1)));
    }

    [Fact]
    public void Matopi_Golem_shrinks_each_time_it_regenerates()
    {
        var game = Start();
        var it = Play(game, "Matopi Golem", "{5}");
        Pay(game, it, "{1}");
        Assert.Equal("3/3", PT(game, it));
        Smash(game, it);
        Assert.Equal((Zone.Battlefield, "2/2", 1), (In(game, it), PT(game, it), Counters(game, it, "-1/-1")));
        Smash(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("{1}{R}")]
    [InlineData("{1}{G}")]
    public void Tattermunge_Witch_spurs_each_blocked_creature(string mana)
    {
        var game = Start();
        var it = As(game, "Tattermunge Witch", mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("2/1", PT(game, it));
        var (mine, free, foe) = (Mine(game), Mine(game, name: "Free"), Foe(game, 1, 1));
        Declare(game, mine, free);
        Blocks(game, (foe, mine));
        Pay(game, it, "{R}{G}");
        Assert.Equal("3/2 Trample; 2/2; 1/1; 2/1", Is(game, mine, free, foe, it));
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 3, 2)]
    [InlineData(2, 3, 1)]
    public void War_Tax_charges_X_for_each_attacker_this_turn(int x, int lands, int attacking)
    {
        var game = Start(new Do(number: x));
        var it = Play(game, "War Tax", "{2}{U}");
        ObjectId[] foes = [Foe(game), Foe(game)];
        Turn(game, P1);
        Lands(game, "Plains", lands, P1);
        Act(game, it, $"{{{x}}}{{U}}");
        Declare(game, foes);
        Assert.Equal((attacking, attacking * x), (foes.Count(id => game.State.Object(id).Attacking), game.State.Battlefield.Count(l => l.Card.Name == "Plains" && l.Tapped)));
        Strike(game);
        Turn(game, P0);
        Turn(game, P1);
        foreach (var id in foes) game.Emit(new Untapped(id));
        Assert.Equal("Foe,Foe", Declare(game, foes));
    }

    [Theory]
    [InlineData("{3}{R}{R}", 2, 3)]
    [InlineData("{R}{R}{R}{R}", 4, 0)]
    public void Crimson_Hellkite_breathes_as_much_red_mana_as_is_paid(string mana, int damage, int left)
    {
        var game = Start();
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Crimson Hellkite", "{6}{R}{R}{R}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Act(game, it, mana, left: left);
        Assert.Equal((damage, true), (Damage(game, foe), Tapped(game, it)));
    }

    [Theory]
    [InlineData("{3}{B}{B}", 2, 3)]
    [InlineData("{B}", 1, 0)]
    public void Crypt_Rats_gnaw_each_creature_and_player_for_black_mana(string mana, int damage, int left)
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 5, 5), Mine(game, 5, 5, keywords: "Flying"));
        var it = Play(game, "Crypt Rats", "{2}{B}");
        Act(game, it, mana, left: left);
        Assert.Equal((damage, damage, $"{20 - damage}:{20 - damage}", Zone.Graveyard), (Damage(game, foe), Damage(game, mine), Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData("{U}{R}", true)]
    [InlineData("{B}{B}", true)]
    [InlineData("{R}{R}", true)]
    [InlineData("{U}{G}", false)]
    [InlineData("{1}{W}", false)]
    [InlineData("{U}{B}{R}", false)]
    public void Relic_of_Sauron_makes_two_mana_of_blue_black_and_red(string cost, bool may)
    {
        var game = Start();
        var it = Play(game, "Relic of Sauron", "{4}");
        var spell = Held(game, Trick(cost));
        Assert.Equal(may, For(game, spell, ""));
        if (may) As(game, spell, "");
        Assert.Equal(may, Tapped(game, it));
    }

    [Fact]
    public void Relic_of_Sauron_draws_two_and_discards_one()
    {
        var game = Start(new Do("Junk"));
        var it = Put(game, "Relic of Sauron");
        Junk(game);
        Assert.Equal("BRU", TapsFor(game, it));
        Pay(game, it, "{3}{T}");
        Assert.Equal((2, "Junk"), (Hand(game), GraveOf(game)));
    }

    [Fact]
    public void Meteor_Crater_makes_mana_of_a_color_among_your_permanents()
    {
        var game = Start();
        var it = PlayLand(game, "Meteor Crater");
        Foe(game);
        Stone(game);
        Assert.Equal("", TapsFor(game, it));
        Mine(game, cost: "{R}");
        Assert.Equal("R", TapsFor(game, it));
        Charm(game, cost: "{U}{B}");
        Assert.Equal("BRU", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("B", Makes(game, it, Color.Black));
    }

    [Fact]
    public void Corrupted_Grafstone_makes_mana_of_a_color_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Corrupted Grafstone", "{2}");
        Assert.True(Tapped(game, it));
        Grave(game, "Shock", P1);
        Grave(game, "Swamp");
        Assert.Equal("", TapsFor(game, it));
        Grave(game, Trick("{G}{W}"));
        Assert.Equal("GW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("W", Makes(game, it, Color.White));
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{3}", false)]
    [InlineData("{1}", false)]
    [InlineData("", false)]
    public void Glissa_Sunseeker_destroys_an_artifact_worth_exactly_your_unspent_mana(string mana, bool destroyed)
    {
        var game = Start();
        var stone = Stone(game, P1);
        var it = Play(game, "Glissa Sunseeker", "{2}{G}{G}");
        Assert.Equal("3/2 FirstStrike", Is(game, it));
        Act(game, it, mana, left: mana == "" ? 0 : mana == "{1}{G}" ? 2 : mana == "{3}" ? 3 : 1);
        Assert.Equal((destroyed ? Zone.Graveyard : Zone.Battlefield, true), (In(game, stone), Tapped(game, it)));
    }

    [Fact]
    public void Whipkeeper_deals_the_damage_dealt_this_turn_again()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        var it = Play(game, "Whipkeeper", "{2}{R}{R}");
        Hit(game, it, foe, 1);
        Turn(game, P1);
        Turn(game, P0);
        Hit(game, it, foe, 2);
        Hit(game, it, foe, 1);
        Pay(game, it, "{T}");
        Assert.Equal(6, Damage(game, foe));
    }

    [Fact]
    public void Whipkeeper_counts_damage_that_regeneration_took_away()
    {
        var game = Start(new Do("Drudge Skeletons"));
        var bones = Put(game, "Drudge Skeletons", P1);
        Use(game, bones, by: P1);
        var it = Enter(game, "Whipkeeper");
        Hit(game, it, bones, 3);
        Assert.Equal((Zone.Battlefield, 0), (In(game, bones), Damage(game, bones)));
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, bones));
    }

    [Fact]
    public void Goblin_Test_Pilot_hits_a_random_target_known_before_it_resolves()
    {
        HashSet<string> hit = [];
        for (var i = 0; i < 60; i++)
        {
            var game = Start(new Do("P1"));
            Times(i, () => game.Rng.Next());
            var (foe, mine) = (Foe(game, 1, 9), Mine(game, 1, 9));
            var it = i == 0 ? Play(game, "Goblin Test Pilot", "{1}{U}{R}") : Enter(game, "Goblin Test Pilot");
            Assert.Equal("0/2 Flying", Is(game, it));
            Act(game, it, "", settle: false);
            var aim = Name(game.State, game.State.Stack.Single().Targets.Single());
            Settle(game);
            var struck = Damage(game, foe) == 2 ? "Foe" : Damage(game, mine) == 2 ? "Mine" : In(game, it) == Zone.Graveyard ? "Goblin Test Pilot" : Life(game) == 18 ? "P0" : Life(game, P1) == 18 ? "P1" : "";
            Assert.Equal(aim, struck);
            hit.Add(struck);
        }
        Assert.Equal("Foe,Goblin Test Pilot,Mine,P0,P1", string.Join(",", hit.Order()));
    }

    [Fact]
    public void Djinn_of_Infinite_Deceits_exchanges_two_nonlegendary_creatures_outside_combat()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, Legend("Chief"), P1);
        var it = Play(game, "Djinn of Infinite Deceits", "{4}{U}{U}");
        Assert.Equal("2/7 Flying", Is(game, it));
        Declare(game, mine);
        Assert.False(Offered(game, it));
        Strike(game);
        Go(game, Step.Main2);
        Pay(game, it, "{T}");
        Assert.Equal((P1, P0, "Djinn of Infinite Deceits,Foe,Mine:2"), (Whose(game, mine), Whose(game, foe), Asked(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Djinn_of_Infinite_Deceits_exchanges_nothing_with_one_gone_or_both_yours(bool gone)
    {
        var game = Start(new Do(gone ? "Foe|Mine" : "Other|Mine"));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other")];
        Pay(game, Enter(game, "Djinn of Infinite Deceits"), "{T}", settle: false);
        if (gone) game.MoveToZone(all[1], Zone.Hand);
        Settle(game);
        Assert.Equal((P0, P0), (Whose(game, all[0]), Whose(game, all[2])));
    }

    [Theory]
    [InlineData("Tree of Perdition", "{3}{B}", "20:13")]
    [InlineData("Tree of Redemption", "{3}{G}", "13:16")]
    public void Tree_of_Perdition_and_Tree_of_Redemption_exchange_their_toughness_with_a_life_total(string name, string mana, string lives)
    {
        var game = Start();
        if (name == "Tree of Redemption") Gain(game, -4, P1);
        var it = Play(game, name, mana);
        Assert.Equal("0/13 Defender", Is(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((lives, "0/20"), (Lives(game), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("0/20", PT(game, it));
    }

    [Theory]
    [InlineData("Tree of Perdition")]
    [InlineData("Tree of Redemption")]
    public void A_tree_that_is_gone_exchanges_nothing(string name)
    {
        var game = Start();
        var it = Enter(game, name);
        Count(game, it, "-1/-1", 2);
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Theory]
    [InlineData("Tree of Perdition", "20:11", "0/18")]
    [InlineData("Tree of Redemption", "11:20", "0/18")]
    public void A_tree_with_counters_keeps_them_on_top_of_the_life_total(string name, string lives, string size)
    {
        var game = Start();
        var it = Enter(game, name);
        Count(game, it, "-1/-1", 2);
        game.Emit(new Untapped(it));
        Assert.Equal("-2/11", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((lives, size.Replace("0/", "-2/")), (Lives(game), PT(game, it)));
    }

    [Fact]
    public void Rootwater_Matriarch_controls_a_creature_while_it_is_enchanted()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var aura = Wear(game, "Holy Strength", foe, P1);
        var it = Play(game, "Rootwater Matriarch", "{2}{U}{U}");
        Assert.Equal("2/3", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal(P0, Whose(game, foe));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, foe));
        Dies(game, aura);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Rootwater_Matriarch_does_nothing_to_a_creature_without_an_aura()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Pay(game, Enter(game, "Rootwater Matriarch"), "{T}");
        Assert.Equal(P1, Whose(game, foe));
        Wear(game, "Holy Strength", foe, P1);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Doorman_lets_a_creature_past_the_weak_and_past_walls()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Doorman", "{1}{G}");
        Assert.Equal("2/3 Green Creature Hero Mutant", Looks(game, it));
        ObjectId[] foes = [Foe(game, 2, 2), Foe(game, 5, 5, "Wall", "Wall"), Foe(game, 3, 3, "Strong")];
        Pay(game, it, "{T}");
        Declare(game, mine);
        Assert.Equal("Strong", Blocks(game, [.. foes.Select(x => (x, mine))]));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        foreach (var id in new[] { mine, foes[2] }.Where(x => In(game, x) == Zone.Battlefield)) game.Emit(new Untapped(id));
        var next = Mine(game, name: "Next");
        Declare(game, next);
        Assert.Equal("Foe,Wall", Blocks(game, (foes[0], next), (foes[1], next)));
    }

    [Theory]
    [InlineData("{W}{U}", 1, true)]
    [InlineData("{W}{W}", 1, true)]
    [InlineData("{R}", 0, true)]
    [InlineData("{W}{U}", 0, false)]
    [InlineData("{1}{U}{B}", 1, false)]
    public void Axebane_Guardian_makes_a_mana_for_each_defender_of_yours(string cost, int walls, bool may)
    {
        var game = Start();
        var it = Play(game, "Axebane Guardian", "{2}{G}");
        Assert.Equal("0/3 Defender", Is(game, it));
        Times(walls, () => Mine(game, keywords: "Defender"));
        Mine(game);
        Foe(game, keywords: "Defender");
        var spell = Held(game, Trick(cost));
        Assert.Equal(may, For(game, spell, ""));
        if (may) As(game, spell, "");
        Assert.Equal(may, Tapped(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Alluring_Siren_draws_a_creatures_attack_upon_you(bool walker)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Alluring Siren", "{1}{U}");
        Assert.Equal("1/1", PT(game, it));
        var foe = Foe(game);
        Foe(game, name: "Other");
        Mine(game);
        var at = Walker(game);
        Turn(game, P1);
        Pay(game, it, "{T}");
        Assert.Equal("Foe,Other:1", Asked(game));
        if (walker)
        {
            Of(game, P1).At = at;
            Declare(game, foe);
        }
        else Assert.Equal("Foe", Declare(game));
        Strike(game);
        Assert.Equal(("18:20", 5), (Lives(game), Loyalty(game, at)));
        Turn(game, P0);
        Turn(game, P1);
        game.Emit(new Untapped(foe));
        Of(game, P1).At = null;
        Assert.Equal("", Declare(game));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Kwain_lets_each_player_draw_for_a_life(bool mine, bool theirs)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        var it = Play(game, "Kwain, Itinerant Meddler", "{W}{U}");
        Assert.Equal("1/3", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((mine ? 1 : 0, theirs ? 1 : 0, $"{(mine ? 21 : 20)}:{(theirs ? 21 : 20)}"), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData("red", Zone.Battlefield)]
    [InlineData("blue", Zone.Graveyard)]
    public void Mother_of_Runes_protects_a_creature_of_yours_from_a_color(string color, Zone ends)
    {
        var game = Start(new Do("Mine", says: color), new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Mother of Runes", "{W}");
        Against(game, "Shock", "{R}", "Mine");
        Pay(game, it, "{T}");
        Assert.Equal((ends, "Mine,Mother of Runes:1"), (In(game, mine), Asked(game)));
        if (ends == Zone.Graveyard) return;
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Wand_of_the_Worldsoul_gives_the_next_spell_of_the_turn_convoke()
    {
        var game = Start();
        var it = Play(game, "Wand of the Worldsoul", "{2}{W}");
        Assert.True(Tapped(game, it));
        Assert.Equal("W", TapsFor(game, it));
        ObjectId[] helpers = [Mine(game), Mine(game, cost: "{W}")];
        ObjectId[] spells = [Held(game, Trick("{1}{W}")), Held(game, Trick("{1}"))];
        game.Emit(new Untapped(it));
        Act(game, it, "", "convoke");
        Assert.True(For(game, spells[0], ""));
        Assert.False(For(game, Held(game, Trick("{2}{W}")), ""));
        As(game, spells[0], "");
        Assert.Equal("TT", Turned(game, helpers));
        foreach (var id in helpers) game.Emit(new Untapped(id));
        Assert.False(For(game, spells[1], ""));
        game.Emit(new Untapped(it));
        Act(game, it, "", "convoke");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, spells[1], ""));
    }

    [Theory]
    [InlineData(2, "G")]
    [InlineData(3, "GG")]
    public void Leafkin_Druid_makes_two_green_mana_with_four_creatures(int others, string made)
    {
        var game = Start();
        var it = Play(game, "Leafkin Druid", "{1}{G}");
        Assert.Equal("0/3", PT(game, it));
        Times(others, () => Mine(game));
        Foe(game);
        Assert.Equal(made, Makes(game, it, Color.Green));
        game.Emit(new Untapped(it));
        Assert.Equal(made == "GG", For(game, Held(game, Trick("{G}{G}")), ""));
    }

    static CardDefinition Dragon(string cost) => Body("Wyrm", 4, 4, "Dragon", cost);

    [Theory]
    [InlineData("Dragon", "Creature", 22)]
    [InlineData("Bear", "Creature", 20)]
    [InlineData("Dragon", "Enchantment", 20)]
    public void Scaled_Nurturer_gains_two_life_when_its_mana_pays_for_a_dragon_creature(string type, string kind, int life)
    {
        var game = Start();
        var it = Play(game, "Scaled Nurturer", "{1}{G}");
        Assert.Equal("0/2", PT(game, it));
        var spell = Held(game, Body("Spell", type: type) with { Types = [kind] });
        Assert.Equal("G", Makes(game, it, Color.Green));
        game.Emit(new ManaAdded(P0, null, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.True(Open(game, spell));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((life, Zone.Battlefield), (Life(game), In(game, spell)));
    }

    [Fact]
    public void Scaled_Nurturer_gains_nothing_for_a_dragon_paid_with_other_mana()
    {
        var game = Start();
        Put(game, "Scaled Nurturer");
        As(game, Dragon("{1}{G}"), "{1}{G}");
        Assert.Equal(20, Life(game));
        As(game, Dragon("{1}{G}"), "{1}");
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Carnelian_Orb_hastens_a_dragon_its_mana_was_spent_on()
    {
        var game = Start();
        var it = Play(game, "Carnelian Orb of Dragonkind", "{2}{R}");
        Assert.Equal("R", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var (bear, wyrm, late) = (Held(game, Creature("Pup", cost: "{R}")), Held(game, Dragon("{R}{R}")), Held(game, Dragon("{R}{R}")));
        As(game, bear, "");
        game.Emit(new Untapped(it));
        As(game, wyrm, "{R}");
        As(game, late, "{R}{R}");
        Assert.Equal((true, false, false), (Has(game, wyrm, "Haste"), Has(game, bear, "Haste"), Has(game, late, "Haste")));
        Assert.Equal("Wyrm", Declare(game, wyrm, bear, late));
        Strike(game);
        Turn(game, P1);
        Assert.False(Has(game, wyrm, "Haste"));
    }

    [Fact]
    public void Imagecrafter_makes_a_creature_another_type_but_wall()
    {
        var game = Start(new Do("Foe", says: "Goblin"));
        var foe = Foe(game, type: "Bear Scout");
        var it = Play(game, "Imagecrafter", "{U}");
        Pay(game, it, "{T}");
        Assert.Equal("2/2 Green Creature Goblin", Looks(game, foe));
        var asked = Of(game).Asked.OfType<ChooseOne>().Last();
        Assert.DoesNotContain("Wall", asked.Options);
        Assert.Contains("Merfolk", asked.Options);
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear Scout", Looks(game, foe));
    }

    [Theory]
    [InlineData("P1", "", "W")]
    [InlineData("P0", "U", "")]
    public void Spectral_Searchlight_gives_a_player_mana_of_a_color_they_choose(string wants, string mine, string theirs)
    {
        var game = Start(new Do(wants, says: wants == "P0" ? "blue" : "B"), new Do(says: "white"));
        var it = Play(game, "Spectral Searchlight", "{3}");
        Assert.Equal(mine, Makes(game, it));
        Assert.Equal(theirs, game.P1().Pool.Of(Color.White) == game.P1().Pool.Total && game.P1().Pool.Total == 1 ? "W" : game.P1().Pool.Total == 0 ? "" : "?");
    }

    [Theory]
    [InlineData("Ox", 3, Zone.Battlefield)]
    [InlineData("Giant", 4, Zone.Graveyard)]
    public void Selfless_Exorcist_is_dealt_the_power_of_the_creature_it_exiles(string wants, int power, Zone ends)
    {
        var game = Start(new Do(wants));
        Grave(game, Creature("Ox", 3, 1), P1);
        Grave(game, Creature("Giant", 4, 1));
        Grave(game, "Shock");
        var it = Play(game, "Selfless Exorcist", "{3}{W}{W}");
        Assert.Equal("3/4", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((ends, "Giant,Ox:1", wants), (In(game, it), Asked(game), ExileOf(game) + ExileOf(game, P1)));
        if (ends == Zone.Battlefield) Assert.Equal(power, Damage(game, it));
    }

    [Fact]
    public void Humble_Defector_draws_two_and_changes_sides()
    {
        var game = Start();
        var it = Play(game, "Humble Defector", "{1}{R}");
        Assert.Equal("2/1", PT(game, it));
        Turn(game, P1);
        Assert.False(Offered(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.True(Offered(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((2, P1), (Hand(game), Whose(game, it)));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Pay(game, it, "{T}", by: P1);
        Assert.Equal((2, 2, P0), (Hand(game), Hand(game, P1), Whose(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Crowd_of_True_Believers_cheers_a_lone_attacker(bool alone)
    {
        var game = Start();
        var it = Play(game, "Crowd of True Believers", "{W}");
        Assert.Equal("1/2", PT(game, it));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Assert.False(Offered(game, it));
        Declare(game, alone ? [mine] : [mine, other]);
        Assert.Equal(alone, Offered(game, it));
        if (!alone) return;
        Pay(game, it, "{T}");
        Assert.Equal(("3/2", "21:20"), (PT(game, mine), Lives(game)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(1, true, 20, false)]
    [InlineData(1, false, 20, true)]
    [InlineData(0, true, 20, true)]
    public void Mundungu_counters_a_spell_unless_mana_and_life_are_paid(int lands, bool pays, int life, bool countered)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Mundungu", "{1}{U}{B}");
        Assert.Equal("1/1", PT(game, it));
        Lands(game, "Plains", lands, P1);
        var spell = Against(game, Body("Spell", cost: "{G}", keywords: "Flash"), "{G}");
        Pay(game, it, "{T}");
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, countered ? life : life - 1), (In(game, spell), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, 18)]
    [InlineData(false, Zone.Graveyard, 20)]
    public void Dwarven_Driller_destroys_a_land_unless_its_controller_takes_two(bool takes, Zone ends, int life)
    {
        var game = Start(new Do("Badlands"), new Do(yes: takes));
        var land = Put(game, "Badlands", P1);
        var it = Play(game, "Dwarven Driller", "{3}{R}");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((ends, $"20:{life}"), (In(game, land), Lives(game)));
    }

    [Theory]
    [InlineData(true, 20, false, 18)]
    [InlineData(false, 20, true, 20)]
    [InlineData(true, 1, true, 1)]
    public void Vectis_Dominator_taps_a_creature_unless_two_life_are_paid(bool pays, int had, bool tapped, int life)
    {
        var game = Start(null, new Do(yes: pays));
        Gain(game, had - 20, P1);
        var foe = Foe(game);
        var it = Play(game, "Vectis Dominator", "{1}{W}{B}");
        Assert.Equal("0/2 White Black Artifact Creature Human Wizard", Looks(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((tapped, $"20:{life}"), (Tapped(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(0, 0, false)]
    [InlineData(1, 2, true)]
    public void Even_the_Odds_can_be_cast_only_with_fewer_creatures(int mine, int theirs, bool may)
    {
        var game = Start();
        Times(mine, () => Mine(game));
        Times(theirs, () => Foe(game));
        var it = Held(game, "Even the Odds");
        Assert.Equal(may, For(game, it, "{2}{W}"));
        if (!may) return;
        Play(game, "Even the Odds", "{2}{W}");
        Assert.Equal("1/1 White Creature Soldier, 1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Confront_the_Assault_can_be_cast_only_while_a_creature_attacks_you(bool walker, bool may)
    {
        var game = Start();
        var at = Walker(game);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Held(game, "Confront the Assault");
        Declare(game, mine);
        Assert.False(For(game, it, "{4}{W}"));
        Strike(game);
        if (walker) Of(game, P1).At = at;
        Turn(game, P1);
        Assert.False(For(game, it, "{4}{W}"));
        Declare(game, foe);
        Assert.Equal(may, For(game, it, "{4}{W}"));
        if (!may) return;
        As(game, it, "{4}{W}");
        Assert.Equal("1/1 White Creature Spirit, 1/1 White Creature Spirit, 1/1 White Creature Spirit", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("{U}", true, true)]
    [InlineData("{U}", false, true)]
    [InlineData("{G}", true, false)]
    public void Sea_Troll_regenerates_once_it_has_fought_a_blue_creature(string cost, bool attacks, bool may)
    {
        var game = Start();
        var it = Play(game, "Sea Troll", "{2}{U}");
        Assert.Equal("2/1", PT(game, it));
        var foe = Foe(game, 1, 9, cost: cost);
        if (!attacks) Turn(game, P1);
        Declare(game, attacks ? it : foe);
        Assert.False(Offered(game, it, "{U}"));
        Blocks(game, attacks ? (foe, it) : (it, foe));
        Assert.Equal(may, Offered(game, it, "{U}"));
        if (!may) return;
        Pay(game, it, "{U}");
        Strike(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Assert.True(Offered(game, it, "{U}"));
        Turn(game, attacks ? P1 : P0);
        Assert.False(Offered(game, it, "{U}"));
    }

    [Fact]
    public void Gilt_Blade_Prowler_draws_for_a_life_once_you_have_discarded()
    {
        var game = Start();
        var it = Play(game, "Gilt-Blade Prowler", "{2}{B}");
        Assert.Equal("2/3", PT(game, it));
        Discard(game, Junk(game, P1), P1);
        Assert.False(Offered(game, it, "{1}"));
        Discard(game, Junk(game));
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{1}"));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Mister_Immortal_returns_tapped_from_the_graveyard_or_exile(Zone from)
    {
        var game = Start();
        var it = Play(game, "Mister Immortal", "{1}{G}");
        Assert.Equal("2/1", PT(game, it));
        Assert.False(Offered(game, it, "{2}{G}"));
        game.MoveToZone(it, from);
        Settle(game);
        Pay(game, it, "{2}{G}");
        Assert.Equal((Zone.Battlefield, true, P0), (In(game, it), Tapped(game, it), Whose(game, it)));
        Assert.False(Offered(game, Held(game, "Mister Immortal"), "{2}{G}"));
    }

    [Theory]
    [InlineData(20, 2, 14, "Foe")]
    [InlineData(7, 2, 1, "Foe")]
    [InlineData(5, 1, 2, "Foe,Foe")]
    [InlineData(2, 0, 2, "Foe,Foe,Foe")]
    public void Phyrexian_Purge_costs_three_life_for_each_target(int had, int killed, int life, string left)
    {
        var game = Start(new Do(killed == 2 ? "Foe|Mine" : "Foe"));
        Gain(game, had - 20);
        Mine(game);
        Times(killed == 2 ? 2 : 3, () => Foe(game));
        if (killed == 2) AimOf(game, P0, "Foe+Mine");
        var it = Play(game, "Phyrexian Purge", "{2}{B}{R}", settle: false);
        Assert.Equal(life, Life(game));
        Settle(game);
        Assert.Equal((left, killed == 2 ? "" : "Mine", life, Zone.Graveyard), (Alive(game, P1), Alive(game), Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("{4}{R}", "{R}", true)]
    [InlineData("{4}{R}", "{G}{R}", true)]
    [InlineData("{4}{R}", "{G}", false)]
    [InlineData("{5}", "{3}", false)]
    public void Dream_Halls_casts_spells_for_a_discarded_card_of_their_color(string cost, string other, bool may)
    {
        var game = Start();
        var it = Play(game, "Dream Halls", "{3}{U}{U}");
        foreach (var who in new[] { P0, P1 })
        {
            if (who == P1) Turn(game, P1);
            var spell = Held(game, Creature("Spell", cost: cost), who);
            Assert.False(For(game, spell, "", by: who));
            var fuel = Held(game, Trick(other, name: "Fuel"), who);
            Assert.Equal(may, For(game, spell, "", by: who));
            if (!may) continue;
            As(game, spell, "", by: who);
            Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, spell), In(game, fuel)));
        }
    }

    [Fact]
    public void Dream_Halls_leaves_additional_costs_to_be_paid()
    {
        var game = Start(new Do("P1|Fuel|Mine"));
        Enter(game, "Dream Halls");
        var spell = Held(game, "Fling");
        Held(game, Trick("{R}", name: "Fuel"));
        Assert.False(For(game, spell, ""));
        var mine = Mine(game, 3, 3);
        As(game, spell, "");
        Assert.Equal(("20:17", Zone.Graveyard), (Lives(game), In(game, mine)));
    }

    [Fact]
    public void Foil_counters_for_an_Island_card_and_another_card()
    {
        var game = Start();
        var spell = Against(game, Trick("{1}", "Instant", "Rune"), "{1}");
        var it = Held(game, "Foil");
        Held(game, "Forest");
        Held(game, "Swamp");
        Assert.Equal((false, true), (For(game, it, ""), For(game, it, "{2}{U}{U}")));
        Held(game, "Island");
        As(game, it, "");
        Assert.Equal((1, 0, 2), (Hand(game), game.State.Stack.Count, Buried(game) - 1));
        Assert.Equal(Zone.Graveyard, In(game, spell));
        Assert.Single(game.Log.OfType<Countered>());
        Assert.Contains("Island", GraveOf(game));
    }

    [Fact]
    public void Essence_of_the_Wild_makes_your_creatures_enter_as_copies_of_it()
    {
        var game = Start();
        var old = Mine(game);
        var it = Play(game, "Essence of the Wild", "{3}{G}{G}{G}");
        Assert.Equal("6/6 Green Creature Avatar", Looks(game, it));
        var (oathsworn, angel, theirs) = (As(game, "Oathsworn Vampire", "{1}{B}"), As(game, "Serra Angel", "{3}{W}{W}"), Foe(game));
        Cast(game, "Raise the Alarm");
        Assert.Equal("6/6 Green Creature Avatar", Looks(game, oathsworn));
        Assert.Equal(("6/6 Green Creature Avatar", "6/6", false), (Looks(game, angel), Is(game, angel), Tapped(game, oathsworn)));
        Assert.All(Tokens(game), x => Assert.Equal("6/6 Green Creature Avatar", Looks(game, x.Id)));
        Assert.Equal(("2/2", "2/2", 2), (PT(game, old), PT(game, theirs), Tokens(game).Count));
    }

    [Fact]
    public void Essence_of_the_Wild_is_passed_on_by_its_copies()
    {
        var game = Start();
        var it = Enter(game, "Essence of the Wild");
        var second = As(game, Creature("Second"), "{1}{G}");
        Dies(game, it);
        Assert.Equal("6/6", PT(game, As(game, Creature("Third"), "{1}{G}")));
        Dies(game, second);
        Assert.Equal("Second", game.State.Object(second).Card.Name);
    }

    [Theory]
    [InlineData("Badlands", "Colorless Land Forest Mountain Plains")]
    [InlineData("Mutavault", "Colorless Land Forest Mountain Plains")]
    public void Lush_Growth_makes_a_land_a_Mountain_Forest_and_Plains(string land, string looks)
    {
        var game = Start(new Do(land));
        var id = Put(game, land);
        Tire(game, id);
        var it = Play(game, "Lush Growth", "{G}");
        Assert.Equal((id, looks, "GRW"), (game.State.Object(it).AttachedTo, Looks(game, id), TapsFor(game, id)));
        Assert.False(Offered(game, id, "{1}"));
    }

    [Theory]
    [InlineData("Boros Guildgate", 0, true)]
    [InlineData("Boros Guildgate", 1, false)]
    [InlineData("Badlands", 0, false)]
    public void Ogre_Jailbreaker_attacks_with_a_gate(string land, int whose, bool attacks)
    {
        var game = Start();
        Put(game, land, new PlayerId(whose));
        foreach (var x in game.State.Battlefield) game.Emit(new Tapped(x.Id));
        var it = Play(game, "Ogre Jailbreaker", "{3}{B}");
        Assert.Equal("4/4 Defender", Is(game, it));
        Assert.Equal(attacks ? "Ogre Jailbreaker" : "", Declare(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Crevasse_lets_mountainwalkers_be_blocked(bool crevasse)
    {
        var game = Start();
        Tire(game, Put(game, "Mountain", P1), Put(game, "Swamp", P1));
        if (crevasse) Play(game, "Crevasse", "{2}{R}");
        var (goat, wraith) = (Put(game, "Mountain Goat"), Put(game, "Bog Wraith"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Declare(game, goat, wraith);
        Assert.Equal(crevasse ? "Foe" : "", Blocks(game, (foe, goat), (other, wraith)));
    }

    [Theory]
    [InlineData("Dragon", "Flying", true)]
    [InlineData("Bird", "Flying", false)]
    [InlineData("Dragon", "", true)]
    public void Dragon_Hunter_blocks_flying_dragons_and_is_safe_from_them(string type, string keywords, bool blocks)
    {
        var game = Start();
        var it = Play(game, "Dragon Hunter", "{W}");
        Assert.Equal("2/1", PT(game, it));
        var foe = Foe(game, 5, 5, type: type, keywords: keywords);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(blocks ? "Dragon Hunter" : "", Blocks(game, (it, foe)));
        Strike(game);
        Assert.Equal((Zone.Battlefield, blocks ? 20 : 15, blocks ? 2 : 0), (In(game, it), Life(game), Damage(game, foe)));
    }

    [Fact]
    public void Goblin_Brawler_cannot_be_equipped_but_enchanted()
    {
        var game = Start(new Do("Goblin Brawler"));
        var it = Play(game, "Goblin Brawler", "{2}{R}");
        Assert.Equal("2/2 FirstStrike", Is(game, it));
        var blade = Put(game, "Bonesplitter");
        if (Offered(game, blade, "{1}", "equip")) Act(game, blade, "{1}", "equip");
        Assert.Null(game.State.Object(blade).AttachedTo);
        Mine(game);
        Wants(game, "Mine");
        Pay(game, blade, "{1}", "equip");
        Assert.NotNull(game.State.Object(blade).AttachedTo);
        var aura = Wear(game, "Holy Strength", it);
        Assert.Equal((it, "3/4"), (game.State.Object(aura).AttachedTo, PT(game, it)));
    }

    [Theory]
    [InlineData(20, "{13}{B}{B}")]
    [InlineData(25, "{13}{B}{B}")]
    [InlineData(8, "{1}{B}{B}")]
    [InlineData(3, "{B}{B}")]
    public void Shadow_of_Mortality_costs_less_for_the_life_you_have_lost(int life, string mana)
    {
        var game = Start();
        Gain(game, life - 20);
        Gain(game, -5, P1);
        Assert.Equal("7/7", PT(game, Play(game, "Shadow of Mortality", mana)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, -2)]
    public void Worship_keeps_damage_from_taking_you_below_one_with_a_creature(bool creature, int life)
    {
        var game = Start();
        Play(game, "Worship", "{3}{W}");
        var mine = Mine(game);
        var foe = Foe(game);
        Hit(game, foe, P0, 12);
        Assert.Equal(8, Life(game));
        if (!creature) Dies(game, mine);
        game.DealDamage(foe, TargetRef.Of(P0), 10, false);
        Assert.Equal(life, Life(game));
        if (!creature) return;
        Settle(game);
        game.DealDamage(foe, TargetRef.Of(P0), 3, true);
        Assert.Equal(1, Life(game));
        game.ChangeLife(P0, -1, "test");
        Assert.Equal(0, Life(game));
    }

    [Fact]
    public void Oathsworn_Vampire_rises_from_the_graveyard_when_you_have_gained_life()
    {
        var game = Start();
        var it = Play(game, "Oathsworn Vampire", "{1}{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Tapped(game, it)));
        Dies(game, it);
        Gain(game, 3, P1);
        Assert.False(For(game, it, "{1}{B}"));
        Gain(game, 1);
        Gain(game, -5);
        Assert.Equal((true, false), (For(game, it, "{1}{B}"), For(game, it, "{B}")));
        As(game, it, "{1}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, it, "{1}{B}"));
    }

    [Theory]
    [InlineData(true, "Mine,Other,Viashino Bey")]
    [InlineData(false, "Mine")]
    public void Viashino_Bey_takes_all_your_creatures_along(bool bey, string attacking)
    {
        var game = Start();
        var (mine, other, tired) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Tired"));
        Tire(game, tired);
        Foe(game);
        var it = Play(game, "Viashino Bey", "{2}{R}{R}");
        Assert.Equal("4/3", PT(game, it));
        Assert.Equal(attacking, string.Join(",", Declare(game, bey ? it : mine).Split(',').Order()));
    }

    [Theory]
    [InlineData(0, false, "Marauding Maulhorn")]
    [InlineData(1, false, "Marauding Maulhorn")]
    [InlineData(0, true, "")]
    public void Marauding_Maulhorn_must_attack_without_an_Advocate_of_the_Beast(int whose, bool there, string attacking)
    {
        var game = Start();
        if (there || whose == 1) Put(game, "Advocate of the Beast", new PlayerId(whose));
        var it = Play(game, "Marauding Maulhorn", "{2}{R}{R}");
        Assert.Equal("5/3", PT(game, it));
        Assert.Equal(attacking, Declare(game));
    }

    [Theory]
    [InlineData(0, "16:20")]
    [InlineData(1, "18:20")]
    [InlineData(2, "20:20")]
    public void Kembas_Legion_blocks_one_more_for_each_equipment(int equipment, string lives)
    {
        var game = Start();
        var it = Play(game, "Kemba's Legion", "{5}{W}{W}");
        Assert.Equal("4/6 Vigilance", Is(game, it));
        Times(equipment, () => Wear(game, "Bonesplitter", it));
        Put(game, "Bonesplitter");
        ObjectId[] foes = [Foe(game, 2, 9), Foe(game, 2, 9), Foe(game, 2, 9)];
        Turn(game, P1);
        Declare(game, foes);
        Blocks(game, [.. foes.Select(x => (it, x))]);
        Strike(game);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Upwelling_keeps_the_unspent_mana_of_all_players()
    {
        var game = Start();
        var it = Play(game, "Upwelling", "{3}{G}");
        Pool(game, "{2}{R}");
        Pool(game, "{W}", P1);
        Go(game, Step.BeginCombat);
        Go(game, Step.Main2);
        Assert.Equal(("RCC", 1), (Pooled(game), game.P1().Pool.Total));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal(("RCC", 1), (Pooled(game), game.P1().Pool.Of(Color.White)));
        Dies(game, it);
        Assert.Equal("RCC", Pooled(game));
        Go(game, Step.Main2);
        Assert.Equal(("", 0), (Pooled(game), game.P1().Pool.Total));
    }

    [Fact]
    public void Hand_to_Hand_stops_instants_and_abilities_during_combat()
    {
        var game = Start();
        Play(game, "Hand to Hand", "{2}{R}");
        foreach (var who in new[] { P0, P1 })
        {
            var (shock, tim, flash) = (Held(game, "Shock", who), Put(game, "Prodigal Sorcerer", who), Held(game, Body("Quick", cost: "{G}", keywords: "Flash"), who));
            var elf = Put(game, "Llanowar Elves", who);
            foreach (var step in new[] { Step.Main1, Step.BeginCombat, Step.EndCombat, Step.Main2 })
            {
                game.Emit(new StepBegan(step, P0));
                var open = step is Step.Main1 or Step.Main2;
                Assert.Equal((open, open, true), (For(game, shock, "{R}", by: who), Offered(game, tim, by: who), For(game, flash, "{G}", by: who)));
                Assert.Equal("G", TapsFor(game, elf));
                game.Emit(new Untapped(elf));
            }
        }
    }

    [Fact]
    public void Final_Word_Phantom_lets_you_cast_anything_in_an_opponents_end_step()
    {
        var game = Start();
        var it = Held(game, "Final-Word Phantom");
        Turn(game, P1);
        As(game, it, "{2}{U}");
        Assert.Equal("1/4 Flash,Flying", Is(game, it));
        var (spell, theirs, land) = (Held(game, Trick("{1}")), Held(game, Trick("{1}"), P1), Held(game, "Forest"));
        Assert.False(For(game, spell, "{1}"));
        game.Emit(new StepBegan(Step.End, P1));
        Assert.Equal((true, false, false), (For(game, spell, "{1}"), For(game, theirs, "{1}", by: P1), CanPlayLand(game, land)));
        Turn(game, P0);
        game.Emit(new StepBegan(Step.End, P0));
        Assert.Equal((false, false), (For(game, spell, "{1}"), For(game, theirs, "{1}", by: P1)));
    }

    [Fact]
    public void Personal_Sanctuary_prevents_damage_to_you_during_your_turn()
    {
        var game = Start();
        Play(game, "Personal Sanctuary", "{2}{W}");
        var (foe, mine) = (Foe(game), Mine(game));
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 3, false);
        Hit(game, mine, P1, 3);
        Hit(game, foe, mine, 1);
        Lose(game, 1);
        Assert.Equal(("19:17", 1), (Lives(game), Damage(game, mine)));
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal("16:17", Lives(game));
    }

    [Theory]
    [InlineData("{2}{G}", false, "5/5")]
    [InlineData("", true, "2/2")]
    public void Hedron_Matrix_adds_the_mana_value_of_the_equipped_creature(string cost, bool token, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Body("Mine", cost: cost) with { IsToken = token }, P0);
        var it = Play(game, "Hedron Matrix", "{4}");
        Pay(game, it, "{4}", "equip");
        Assert.Equal((size, mine), (PT(game, mine), game.State.Object(it).AttachedTo));
    }

    [Fact]
    public void Deaths_Approach_weakens_by_the_creature_cards_in_the_graveyard_of_its_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 3);
        Grave(game, Bear);
        Grave(game, Bear, P1);
        Grave(game, "Shock", P1);
        Play(game, "Death's Approach", "{B}");
        Assert.Equal("3/2", PT(game, foe));
        Taken(game, foe, P0);
        Grave(game, Bear);
        Assert.Equal("2/1", PT(game, foe));
        Grave(game, Bear);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(6, -6, "8/8", 6)]
    [InlineData(0, 0, "2/2", 0)]
    public void Voracious_Wurm_enters_with_a_counter_for_each_life_gained_this_turn(int gained, int lost, string size, int counters)
    {
        var game = Start();
        Gain(game, 4);
        Turn(game, P1);
        Turn(game, P0);
        Gain(game, gained);
        Gain(game, lost);
        Gain(game, 5, P1);
        var it = Play(game, "Voracious Wurm", "{1}{G}");
        Assert.Equal((size, counters), (PT(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData("{1}{B}{B}", 5)]
    [InlineData("{1}{R}{R}", 2)]
    [InlineData("{1}{B}{R}", 0)]
    public void Cryptborn_Horror_enters_with_a_counter_for_each_life_opponents_lost(string mana, int lost)
    {
        var game = Start();
        Gain(game, -3, P1);
        Turn(game, P1);
        Turn(game, P0);
        Gain(game, -4);
        if (lost > 0) Hit(game, Mine(game), P1, lost);
        Gain(game, 10, P1);
        var it = As(game, "Cryptborn Horror", mana);
        if (lost == 0) Assert.Equal(Zone.Graveyard, In(game, it));
        else Assert.Equal(($"{lost}/{lost} Trample", lost), (Is(game, it), Counters(game, it)));
    }

    [Fact]
    public void Pulse_of_Llanowar_has_your_basic_lands_make_any_color()
    {
        var game = Start();
        var it = Play(game, "Pulse of Llanowar", "{3}{G}");
        var (forest, dual, theirs, snow) = (Put(game, "Forest"), Put(game, "Badlands"), Put(game, "Plains", P1), Put(game, "Wastes"));
        Assert.Equal(("BGRUW", "BR", "W", "BGRUW"), (TapsFor(game, forest), TapsFor(game, dual), TapsFor(game, theirs), TapsFor(game, snow)));
        Tire(game, dual);
        game.Emit(new Untapped(forest));
        game.Emit(new Untapped(snow));
        Assert.Equal("U", Makes(game, forest, Color.Blue));
        game.Emit(new Untapped(forest));
        As(game, Trick("{W}{B}"), "");
        Dies(game, it);
        Assert.Equal("G", TapsFor(game, forest));
    }

    [Fact]
    public void Quick_Sliver_lets_any_player_cast_slivers_at_instant_speed()
    {
        var game = Start();
        var it = Held(game, "Quick Sliver");
        Turn(game, P1);
        As(game, it, "{1}{G}");
        Assert.Equal("1/1 Flash", Is(game, it));
        var (mine, theirs) = (Held(game, "Muscle Sliver"), Held(game, "Muscle Sliver", P1));
        var bear = Held(game, Bear);
        Assert.Equal((true, false), (For(game, mine, "{1}{G}"), For(game, bear, "{1}{G}")));
        Turn(game, P0);
        Assert.True(For(game, theirs, "{1}{G}", by: P1));
        Dies(game, it);
        Assert.False(For(game, theirs, "{1}{G}", by: P1));
    }

    [Fact]
    public void Leonin_Shikari_equips_at_instant_speed()
    {
        var game = Start(new Do("Mine"));
        var (blade, theirs) = (Put(game, "Bonesplitter"), Put(game, "Bonesplitter", P1));
        Foe(game);
        var mine = Mine(game);
        Turn(game, P1);
        Assert.False(Offered(game, blade, "{1}", "equip"));
        Turn(game, P0);
        var it = Play(game, "Leonin Shikari", "{1}{W}");
        Assert.Equal("2/2", PT(game, it));
        Assert.True(Offered(game, blade, "{1}", "equip"));
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.False(Offered(game, theirs, "{1}", "equip", P1));
        Pay(game, blade, "{1}", "equip");
        Assert.Equal("4/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Serra Angel", "7/7 White Creature Angel", "7/7 Flying,Vigilance")]
    [InlineData("Nightmare", "7/7 Black Creature Horse Nightmare", "7/7 Flying")]
    [InlineData("", "7/7 Blue Creature Shapeshifter", "7/7")]
    public void Quicksilver_Gargantuan_copies_any_creature_but_its_size(string copied, string looks, string shows)
    {
        var game = Start(new Do(copied, yes: copied != "", few: copied == ""));
        var foe = Put(game, copied == "" ? "Serra Angel" : copied, P1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Quicksilver Gargantuan", "{5}{U}{U}");
        Assert.Equal((looks, shows, 0), (Looks(game, it), Is(game, it), Counters(game, it)));
    }

    /// <summary>A face-down creature of this player's.</summary>
    static ObjectId Masked(Game game, PlayerId who)
    {
        Turn(game, who);
        return As(game, "Battering Craghorn", "{3}", "face down", who);
    }

    [Theory]
    [InlineData("Keeper of the Lens", false)]
    [InlineData("Lens of Clarity", true)]
    public void Keeper_of_the_Lens_and_Lens_of_Clarity_show_you_face_down_creatures(string name, bool top)
    {
        var game = Start();
        var theirs = Masked(game, P1);
        var mine = Masked(game, P0);
        var held = Held(game, Bear, P1);
        Assert.Equal((false, false), (Known(game, theirs, P0), Known(game, mine, P1)));
        var it = Play(game, name, "{1}");
        Assert.Equal(top ? "Colorless Artifact" : "1/2 Colorless Artifact Creature Golem", Looks(game, it));
        var library = Deck(game, "First:1 Second:2");
        Top(game, Bear, P1);
        Settle(game);
        Assert.Equal((true, false, false), (Known(game, theirs, P0), Known(game, mine, P1), Known(game, held, P0)));
        Assert.Equal((top, false, false), (Known(game, library[0], P0), Known(game, library[1], P0), Known(game, library[0], P1)));
        Assert.Equal((false, false), (Known(game, game.P1().Library[0], P0), Known(game, game.P1().Library[0], P1)));
        game.MoveToZone(library[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(top, Known(game, library[1], P0));
        var late = Masked(game, P1);
        Assert.Equal((true, "2/2 Colorless Creature"), (Known(game, late, P0), Looks(game, late)));
    }

    [Theory]
    [InlineData("Millikin")]
    [InlineData("Deranged Assistant")]
    public void Millikin_and_Deranged_Assistant_mill_for_a_mana_by_way_of_the_stack(string name)
    {
        var game = Start();
        var it = Enter(game, name);
        Pay(game, it, "{T}", settle: false);
        Assert.Equal((1, 0, 1), (game.State.Stack.Count, game.P0().Pool.Total, Buried(game)));
        ResolveTop(game);
        Assert.Equal("C", Pooled(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Saffi_Eriksdotter_and_Adarkar_Valkyrie_watch_the_creature_aimed_at_alone(bool saffi)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Pay(game, Enter(game, saffi ? "Saffi Eriksdotter" : "Adarkar Valkyrie"), saffi ? "" : "{T}");
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, other));
        Dies(game, mine);
        Assert.Equal(("Battlefield,Graveyard", 1), (Zones(game, mine, other), On(game, "Mine")));
    }

    [Fact]
    public void Spiritualize_heeds_the_damage_of_the_creature_aimed_at_alone()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Play(game, "Spiritualize", "{2}{W}");
        Hit(game, other, P1, 2);
        Assert.Equal(20, Life(game));
        Hit(game, mine, P1, 2);
        Hit(game, mine, P1, 1);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Scab_Clan_Giant_fights_a_creature_chance_picks_as_its_trigger_is_put_on_the_stack()
    {
        HashSet<string> fought = [];
        for (var i = 0; i < 20; i++)
        {
            var game = Start(new Do("A"));
            Times(i, () => game.Rng.Next());
            ObjectId[] foes = [Foe(game, 1, 9, "A"), Foe(game, 1, 9, "B"), Foe(game, 1, 9, "Safe", keywords: "Hexproof")];
            Put(game, "Scab-Clan Giant");
            game.CheckStateAndTriggers();
            var aim = Name(game.State, game.State.Stack.Single().Targets.Single());
            Settle(game);
            Assert.Equal(aim, Called(game, foes.Single(x => Damage(game, x) == 4)));
            fought.Add(aim);
        }
        Assert.Equal("A,B", string.Join(",", fought.Order()));
    }

    static string Called(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    [Fact]
    public void Dream_Halls_lets_an_opponent_cast_in_your_turn()
    {
        var game = Start();
        Enter(game, "Dream Halls");
        var spell = Held(game, Trick("{6}{B}", "Instant", "Rune"), P1);
        Held(game, Trick("{B}", name: "Fuel"), P1);
        As(game, spell, "", by: P1);
        Assert.Equal("Fuel,Rune", GraveOf(game, P1));
    }

    [Fact]
    public void Nivmagus_Elemental_eats_a_copy_of_a_spell()
    {
        var game = Start(new Do("P1|Shock"));
        var it = Put(game, "Nivmagus Elemental");
        var shock = As(game, "Shock", "{R}", settle: false);
        As(game, "Twincast", "{U}{U}", settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        Aim(game, "the last");
        Pay(game, it);
        Assert.Equal(("20:18", "3/4", Zone.Graveyard), (Lives(game), PT(game, it), In(game, shock)));
    }

    [Fact]
    public void Cleaver_Skaab_copies_what_a_sacrificed_Clone_was_a_copy_of()
    {
        var game = Start(new Do("Foe"));
        Foe(game, 3, 1, type: "Zombie", cost: "{B}");
        var clone = As(game, "Clone", "{3}{U}");
        Assert.Equal("3/1 Black Creature Zombie", Looks(game, clone));
        Pay(game, Enter(game, "Cleaver Skaab"), "{3}{T}");
        Assert.Equal(("3/1 Black Creature Zombie, 3/1 Black Creature Zombie", Zone.Graveyard), (Made(game), In(game, clone)));
    }

    [Fact]
    public void Selfless_Exorcist_counts_a_power_that_the_exiled_card_defines()
    {
        var game = Start();
        Lands(game, "Swamp", 3);
        Grave(game, "Nightmare");
        var it = Enter(game, "Selfless Exorcist");
        Pay(game, it, "{T}");
        Assert.Equal(3, Damage(game, it));
    }

    [Fact]
    public void Humble_Defector_draws_even_when_it_is_gone()
    {
        var game = Start();
        var it = Enter(game, "Humble Defector");
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Essence_of_the_Wild_is_what_a_Clone_of_something_else_becomes()
    {
        var game = Start(new Do("Foe"));
        Enter(game, "Essence of the Wild");
        Foe(game);
        Assert.Equal("6/6 Green Creature Avatar", Looks(game, As(game, "Clone", "{3}{U}")));
    }

    [Fact]
    public void Worship_leaves_the_damage_dealt_as_it_is()
    {
        var game = Start();
        Enter(game, "Worship");
        Mine(game);
        Gain(game, -17);
        Hit(game, Foe(game, keywords: "Lifelink"), P0, 10);
        Assert.Equal("1:30", Lives(game));
    }

    [Fact]
    public void Power_Pack_exiles_a_random_instant_or_sorcery_card_and_casts_it_in_the_next_upkeep()
    {
        HashSet<string> taken = [];
        for (var i = 0; i < 16; i++)
        {
            var game = Start(new Do("Divination"));
            Times(i, () => game.Rng.Next());
            Grave(game, "Divination");
            Grave(game, "Tidings");
            Grave(game, Bear);
            var it = Enter(game, "Power Pack");
            Hit(game, it, P1, 1);
            var exiled = ExileOf(game);
            taken.Add(exiled);
            Turn(game, P1, Step.Upkeep);
            Assert.Equal(exiled, ExileOf(game));
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((exiled == "Tidings" ? 4 : 2, exiled), (Hand(game), ExileOf(game)));
        }
        Assert.Equal("Divination,Tidings", string.Join(",", taken.Order()));
    }
}
