using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 103: activated abilities of one short step or a few, from lands that become creatures to what a {T} alone does.</summary>
public sealed class Parcel103Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, and keeps what was asked.</summary>
    sealed class Mind(Do first) : IDecisionMaker
    {
        public Do Rest { get; set; } = first;

        public readonly List<Decision> Asked = [];

        /// <summary>The planeswalker that all attack.</summary>
        public ObjectId? At { get; set; }

        /// <summary>What to do with priority in a turn the game plays itself (<see cref="Game.PlayTurn"/>); null passes.</summary>
        public Func<GameState, LegalAction, bool> Acts { get; set; }

        /// <summary>The cards named here are the first pile, where cards are separated into two.</summary>
        public string Pile { get; set; }

        /// <summary>Which of two piles is picked, 0 or 1.</summary>
        public int? Picks { get; set; }

        /// <summary>Cards put on top of a library (or on its bottom) "in any order" go in this one.</summary>
        public string[] Order { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAction action && Acts is not null)
                return DecisionResponse.Choose(Math.Max(0, action.Options.FindIndex(x => Acts(state, x))));
            if (decision is ChooseTargets piled && Pile is not null && piled.Prompt.Contains("first pile"))
                return DecisionResponse.Of(piled.Candidates.Where(x => Pile.Split('|').Contains(Name(state, x))));
            if (decision is ChooseOne { Prompt: "Choose a pile" } && Picks is { } pick)
                return DecisionResponse.Choose(pick);
            if (decision is ChooseOne going && Order is not null && going.Prompt.StartsWith("Choose the card to put"))
                return DecisionResponse.Choose(Math.Max(0, going.Options.IndexOf(Order.First(going.Options.Contains))));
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
    /// <summary>Has the next coin be won or lost by who flips it.</summary>
    static void Coin(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next(2);
    }

    /// <summary>Has the next d20 come up as said.</summary>
    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    static ObjectId? On(Game game, ObjectId attached) => game.State.Object(attached).AttachedTo;

    static string Whose(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => "P" + game.State.Object(x).Controller.Value));

    static string Called(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    /// <summary>Whether an ability is offered with an empty pool, so that lands must pay for it.</summary>
    static bool ByLands(Game game, ObjectId source, string text) => Offered(game, source, "", text);

    /// <summary>Activates an ability that lands pay for; how many of your lands that tapped.</summary>
    static int WithLands(Game game, ObjectId source, string text)
    {
        int Spent() => game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped && x.Card.Types.Contains("Land"));
        var before = Spent();
        Assert.True(ByLands(game, source, text), "not offered");
        game.Take(Abilities(game, source).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        return Spent() - before;
    }

    /// <summary>A spell of the other player's, cast for exactly this and not yet resolved.</summary>
    static ObjectId Against(Game game, string card, string mana, string wants)
    {
        Wants(game, wants, P1);
        return As(game, card, mana, by: P1, settle: false);
    }

    /// <summary>The cards a library holds become these.</summary>
    static ObjectId[] Only(Game game, string cards, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library) game.MoveToZone(id, Zone.Exile);
        return cards == "" ? [] : Deck(game, cards, of);
    }

    static void Fix(Game game, ObjectId attached, ObjectId to)
    {
        game.Emit(new Attached(attached, to));
        Settle(game);
    }

    [Theory]
    [InlineData(1, 3, 3)]
    [InlineData(2, 0, 2)]
    [InlineData(0, 0, 0)]
    public void Jaces_Archivist_has_each_player_draw_the_greatest_number_discarded(int mine, int theirs, int drawn)
    {
        var game = Start();
        var it = Play(game, "Jace's Archivist", "{1}{U}{U}");
        for (var i = 0; i < mine; i++) Junk(game);
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        Pay(game, it, "{U}{T}");
        Assert.Equal((mine, theirs, drawn, drawn), (Buried(game), Buried(game, P1), Hand(game), Hand(game, P1)));
        Assert.Equal((40 - drawn, 40 - drawn), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Pendant_of_Prosperity_serves_its_controller_and_then_its_owner(bool theirs, bool mine)
    {
        var game = Start(new Do(yes: mine, few: !mine), new Do(yes: theirs, few: !theirs));
        var it = Play(game, "Pendant of Prosperity", "{3}");
        Assert.Equal(("P1", false), (Whose(game, it), Offered(game, it, "{2}")));
        Pay(game, it, "{2}{T}", by: P1);
        Assert.Equal((theirs ? 1 : 0, theirs ? 0 : 1, 39), (On(game, "Plains", P1), Hand(game, P1), Library(game, P1)));
        Assert.Equal((mine ? 1 : 0, mine ? 0 : 1, 39), (On(game, "Forest"), Hand(game), Library(game)));
    }

    [Fact]
    public void Pendant_of_Prosperity_serves_its_owner_twice_when_they_control_it()
    {
        var game = Start();
        var it = Enter(game, "Pendant of Prosperity");
        Taken(game, it, P0);
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 0, 38, 40), (On(game, "Forest"), Hand(game), Library(game), Library(game, P1)));
    }

    [Fact]
    public void Kianne_studies_cards_and_makes_a_Fractal_of_their_mana_values()
    {
        var game = Start();
        var cards = Deck(game, "Ox:3 Forest Elk:3 Cow:5");
        var theirs = Put(game, Creature("Theirs", cost: "{7}"), P1, Zone.Exile);
        Count(game, theirs, "study", 1);
        var it = Play(game, "Kianne, Dean of Substance // Imbraham, Dean of Theory", "{2}{G}");
        Assert.Equal("2/2 Green Creature Druid Elf", Looks(game, it));
        for (var i = 0; i < 4; i++)
        {
            Pay(game, it, "{T}", "exile the top");
            game.Emit(new Untapped(it));
        }
        Assert.Equal(("Exile,Hand,Exile,Exile", "1,0,1,1"), (Zones(game, cards), Counted(game, "study", cards)));
        Pay(game, it, "{4}{G}", "fractal");
        Assert.Equal("2/2 Blue Green Creature Fractal", Made(game));
    }

    [Theory]
    [InlineData(2, "Old", "Hand,Exile,Exile,Library")]
    [InlineData(2, "Elk", "Exile,Exile,Hand,Library")]
    [InlineData(2, "", "Exile,Exile,Exile,Library")]
    [InlineData(3, "Cow", "Exile,Exile,Exile,Hand")]
    public void Imbraham_Dean_of_Theory_exiles_X_cards_and_may_take_a_studied_one(int x, string taken, string zones)
    {
        var game = Start(new Do(taken, number: x, yes: taken != "", few: true));
        var old = Put(game, Creature("Old"), P0, Zone.Exile);
        var unstudied = Put(game, Creature("Unstudied"), P0, Zone.Exile);
        Count(game, old, "study", 1);
        var cards = Deck(game, "Ox:3 Elk:2 Cow:1");
        var it = Held(game, "Kianne, Dean of Substance // Imbraham, Dean of Theory");
        Pool(game, "{2}{U}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(c => c.Card == it && c.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("3/3 Blue Creature Bird Wizard", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.False(Offered(game, it, "{5}{U}"));
        Pay(game, it, $"{{{x}}}{{U}}{{U}}{{T}}", "study", x: true);
        Assert.Equal((zones, Zone.Exile), (Zones(game, [old, .. cards]), In(game, unstudied)));
        Assert.Equal(x - (taken is "Elk" or "Cow" ? 1 : 0), cards.Count(c => In(game, c) == Zone.Exile && Counters(game, c, "study") == 1));
    }

    [Theory]
    [InlineData("land", "{T}", "Theirs", "20:20", 1)]
    [InlineData("instant or", "{B}{T}", "Bolt", "20:18", 0)]
    [InlineData("instant or", "{B}{T}", "Rite", "20:18", 0)]
    [InlineData("creature", "{G}{T}", "Ox", "22:20", 0)]
    public void Deathrite_Shaman_eats_a_land_a_spell_or_a_creature_from_any_graveyard(string text, string cost, string eaten, string lives, int mana)
    {
        foreach (var gone in new[] { false, true })
        {
            var game = Start(new Do(eaten, says: "Black"));
            var it = Play(game, "Deathrite Shaman", gone ? "{B}" : "{G}");
            Grave(game, Thing("Theirs", "", "Land"), P1);
            Grave(game, Trick(type: "Instant", name: "Bolt"), P1);
            Grave(game, Trick(name: "Rite"));
            Grave(game, Creature("Ox"));
            Grave(game, Thing("Ring", "{1}", "Artifact"));
            Pay(game, it, cost, text + (text == "land" ? " card from" : ""), settle: false);
            Assert.Equal((1, 0), (game.State.Stack.Count, game.P0().Pool.Total));
            var card = game.State.Objects.Values.Single(x => x.Card.Name == eaten).Id;
            Assert.Equal(text switch { "land" => "Theirs", "instant or" => "Bolt,Rite", _ => "Ox" }, Offer(game, "target"));
            if (gone) game.MoveToZone(card, Zone.Hand);
            Settle(game);
            Assert.Equal((gone ? Zone.Hand : Zone.Exile, gone ? "20:20" : lives, gone ? 0 : mana), (In(game, card), Lives(game), game.P0().Pool.Total));
            if (mana == 1 && !gone) Assert.Equal("B", Pooled(game));
        }
    }

    [Fact]
    public void Arcane_Lighthouse_strips_hexproof_and_shroud_from_their_creatures_for_a_turn()
    {
        var game = Start();
        var it = PlayLand(game, "Arcane Lighthouse");
        Assert.Equal("C", TapsFor(game, it));
        Put(game, "Privileged Position", P1);
        var (hidden, veiled, mine) = (Foe(game, name: "Hidden", keywords: "Hexproof"), Foe(game, name: "Veiled", keywords: "Shroud"), Mine(game, keywords: "Hexproof Shroud"));
        var covered = Foe(game, name: "Covered");
        Assert.Equal(("Hexproof", "Hexproof,Shroud"), (All(game, covered, "Hexproof", "Shroud"), All(game, veiled, "Hexproof", "Shroud")));
        Pay(game, it, "{1}{T}", "hexproof");
        foreach (var theirs in new[] { hidden, veiled, covered })
            Assert.Equal("", All(game, theirs, "Hexproof", "Shroud"));
        Assert.Equal("Hexproof,Shroud", All(game, mine, "Hexproof", "Shroud"));
        Wants(game, "Veiled", P1);
        As(game, "Ranger's Guile", "{G}", by: P1);
        Assert.Equal(("3/3", ""), (PT(game, veiled), All(game, veiled, "Hexproof", "Shroud")));
        var late = Foe(game, name: "Late");
        Assert.True(Has(game, late, "Hexproof"));
        As(game, "Shock", "{R}", settle: false);
        Assert.Equal("Covered,Hidden,P0,P1,Veiled", Offer(game, "target"));
        Settle(game);
        Turn(game, P1);
        Assert.Equal(("Hexproof", "Hexproof,Shroud"), (All(game, hidden, "Hexproof", "Shroud"), All(game, veiled, "Hexproof", "Shroud")));
    }

    [Fact]
    public void Runesword_exiles_what_its_attacker_kills_and_stops_regeneration()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Runesword", "{6}");
        var (mine, other, idle) = (Mine(game, 1, 5), Mine(game, 1, 5, "Other"), Mine(game, name: "Idle"));
        var (bones, big, spared) = (Put(game, "Drudge Skeletons", P1), Foe(game, 2, 6, "Big"), Foe(game, 1, 1, "Spared"));
        Combat(game, Step.BeginCombat, [mine, other]);
        Assert.False(Offered(game, it, "{3}"));
        Combat(game, Step.DeclareAttackers, [mine, other]);
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Mine,Other", "3/5"), (Offer(game, "target"), PT(game, mine)));
        Use(game, bones, "regenerate", P1);
        Blocks(game, (bones, mine), (spared, other));
        Strike(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard, Zone.Battlefield), (In(game, bones), In(game, spared), In(game, it)));
        Hit(game, mine, big, 3);
        Dies(game, big);
        Assert.Equal(Zone.Exile, In(game, big));
        Turn(game, P1);
        Assert.Equal("1/5", PT(game, mine));
        var next = Foe(game, 1, 6, "Next");
        Hit(game, mine, next, 1);
        Dies(game, next);
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, next), In(game, it)));
    }

    [Theory]
    [InlineData("Graveyard", Zone.Graveyard)]
    [InlineData("Hand", Zone.Graveyard)]
    [InlineData("", Zone.Battlefield)]
    public void Runesword_is_sacrificed_when_its_attacker_leaves_this_turn(string goes, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Runesword");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Declare(game, mine, other);
        Pay(game, it, "{3}{T}");
        Dies(game, other);
        Assert.Equal(Zone.Battlefield, In(game, it));
        if (goes != "") game.MoveToZone(mine, Enum.Parse<Zone>(goes));
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(15, true)]
    [InlineData(20, true)]
    [InlineData(5, false)]
    public void Wand_of_Wonder_casts_the_first_instant_or_sorcery_of_their_library(int roll, bool yes)
    {
        var game = Start(new Do("Divination", yes: yes, few: true));
        var it = Play(game, "Wand of Wonder", "{3}{R}");
        var cards = Deck(game, "Ox:3 Plains", P1);
        var spell = Top(game, "Divination", P1);
        game.Emit(new LibraryShuffled(P1, [cards[0], cards[1], spell, .. game.P1().Library.Skip(3)]));
        Roll(game, roll);
        Pay(game, it, "{4}{T}");
        Assert.Equal((Zone.Library, Zone.Library, yes ? Zone.Graveyard : Zone.Exile), (In(game, cards[0]), In(game, cards[1]), In(game, spell)));
        Assert.Equal((yes ? 2 : 0, 42, P1), (Hand(game), Library(game, P1), game.Log.OfType<LibraryShuffled>().Last().Player));
        Assert.NotEqual([.. cards], game.P1().Library.Take(2));
    }

    [Fact]
    public void Drillworks_Mole_grows_though_there_is_no_commander_to_target()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Drillworks Mole", "{1}");
        Pay(game, it, "{2}{T}");
        Assert.Equal(("2/2", "2/2", 1), (PT(game, it), PT(game, mine), Counters(game, it)));
    }

    [Theory]
    [InlineData("Ox:3 Mutavault Elk:2 Forest Cow:1", "Graveyard,Graveyard,Graveyard,Hand,Library")]
    [InlineData("Forest Ox:3", "Hand,Library")]
    [InlineData("Ox:3 Mutavault Elk:2", "Graveyard,Graveyard,Graveyard")]
    public void Hermit_Druid_digs_for_a_basic_land(string cards, string zones)
    {
        var game = Start();
        var it = Play(game, "Hermit Druid", "{1}{G}");
        var ids = Only(game, cards);
        Pay(game, it, "{G}{T}");
        Assert.Equal(zones, Zones(game, ids));
    }

    [Fact]
    public void Halsin_makes_a_token_a_Bear_until_end_of_turn()
    {
        var game = Start(new Do("Clue"));
        var it = Play(game, "Halsin, Emerald Archdruid", "{3}{G}");
        Assert.False(Offered(game, it, "{1}"));
        Cast(game, "Thraben Inspector");
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        var token = Tokens(game).Single(x => x.Card.Name == "Clue").Id;
        Pay(game, it, "{1}");
        Assert.Equal(("4/4 Green Artifact Creature Bear Clue", true), (Looks(game, token), Offered(game, token, "{2}", "draw")));
        Assert.Equal("Clue,Soldier,Soldier", Offer(game, "target"));
        Wants(game, "Soldier");
        Pay(game, it, "{1}");
        Assert.Equal("1/1 White Creature Soldier, 4/4 Green Artifact Creature Bear Clue, 4/4 White Green Creature Bear Soldier", Made(game));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact Clue", Looks(game, token));
    }

    [Fact]
    public void Balan_takes_up_all_Equipment_you_control_and_then_strikes_twice()
    {
        var game = Start();
        var mine = Mine(game);
        var (sword, scimitar, theirs) = (Put(game, "Short Sword"), Put(game, "Leonin Scimitar"), Put(game, "Bonesplitter", P1));
        var ring = Stone(game);
        Fix(game, sword, mine);
        var it = Play(game, "Balan, Wandering Knight", "{2}{W}{W}");
        Assert.Equal(("3/3", "FirstStrike"), (PT(game, it), All(game, it, "FirstStrike", "DoubleStrike")));
        Fix(game, scimitar, it);
        Assert.Equal(("4/4", "FirstStrike"), (PT(game, it), All(game, it, "FirstStrike", "DoubleStrike")));
        Pay(game, it, "{1}{W}");
        Assert.Equal((it, it, null, null), (On(game, sword), On(game, scimitar), On(game, theirs), On(game, ring)));
        Assert.Equal(("5/5", true, "2/2"), (PT(game, it), Has(game, it, "DoubleStrike"), PT(game, mine)));
    }

    [Theory]
    [InlineData(1, "3/5 White Creature Fox Wizard")]
    [InlineData(2, "6/9 White Creature Fox Wizard")]
    public void Kitsune_Mystic_flips_with_two_Auras_on_it(int auras, string looks)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Kitsune Mystic // Autumn-Tail, Kitsune Sage", "{3}{W}");
        var mine = Mine(game);
        for (var i = 0; i < auras; i++) Fix(game, Put(game, "Holy Strength"), it);
        Fix(game, Put(game, "Holy Strength"), mine);
        Assert.False(Offered(game, it, "{1}"));
        Begin(game, Step.End, P1);
        Assert.Equal(looks, Looks(game, it));
        Assert.Equal(auras == 2, Now(game, it).Supertypes.Contains("Legendary"));
        Assert.Equal(auras == 2, Offered(game, it, "{1}"));
    }

    [Fact]
    public void Autumn_Tail_Kitsune_Sage_moves_an_Aura_to_another_creature()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Put(game, "Kitsune Mystic // Autumn-Tail, Kitsune Sage");
        var (foe, mine, land) = (Foe(game), Mine(game), Put(game, "Forest"));
        Fix(game, Put(game, "Holy Strength"), it);
        Fix(game, Put(game, "Holy Strength"), it);
        Begin(game, Step.End);
        Tire(game, land);
        var growth = Put(game, "Wild Growth");
        Fix(game, growth, land);
        var curse = Put(game, "Weakness", P1);
        Fix(game, curse, mine);
        Assert.Equal("0/1", PT(game, mine));
        Wants(game, "Weakness|Foe");
        Pay(game, it, "{1}");
        Assert.Equal((foe, "0/1", "2/2", land), (On(game, curse), PT(game, foe), PT(game, mine), On(game, growth)));
        Wants(game, "Weakness|Mine");
        Pay(game, it, "{1}");
        Assert.Equal(mine, On(game, curse));
        Assert.DoesNotContain("Wild Growth", Offer(game, "target"));
    }

    [Theory]
    [InlineData("Mine|Mate", 2, 0, "1,1")]
    [InlineData("Mate|Mine", 1, 1, "2,0")]
    [InlineData("Mine|Mate", 0, 1, "0,1")]
    public void Simic_Guildmage_moves_a_counter_between_creatures_of_one_controller(string wants, int first, int second, string after)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Simic Guildmage", "{G}{U}");
        var (mine, mate, foe) = (Mine(game), Mine(game, name: "Mate"), Foe(game));
        Count(game, mine, "+1/+1", first);
        Count(game, mate, "+1/+1", second);
        Pay(game, it, "{1}{G}", "counter");
        Assert.Equal(after, Counted(game, "+1/+1", mine, mate));
        Assert.Equal(0, Counters(game, foe));
    }

    [Theory]
    [InlineData(false, "0,1")]
    [InlineData(true, "1,0")]
    public void Simic_Guildmage_moves_a_counter_of_theirs_unless_their_controllers_differ(bool taken, string after)
    {
        var game = Start(new Do("Foe|Other"));
        var it = Put(game, "Simic Guildmage");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{1}{G}", "counter", settle: false);
        if (taken) game.Emit(new ControlChanged(other, P0));
        Settle(game);
        Assert.Equal(after, Counted(game, "+1/+1", foe, other));
    }

    [Theory]
    [InlineData("Other")]
    [InlineData("Mine")]
    public void Simic_Guildmage_moves_an_Aura_to_another_permanent_of_the_same_controller(string wants)
    {
        var game = Start(new Do("Holy Strength|" + wants));
        var it = Put(game, "Simic Guildmage");
        var (foe, mine) = (Foe(game), Mine(game));
        var other = Foe(game, name: "Other");
        var aura = Put(game, "Holy Strength");
        Fix(game, aura, foe);
        Pay(game, it, "{1}{U}", "aura");
        Assert.Equal((other, "2/2", "3/4", "2/2"), (On(game, aura), PT(game, foe), PT(game, other), PT(game, mine)));
    }

    [Fact]
    public void Simic_Guildmage_leaves_an_Aura_where_it_is_when_it_can_go_nowhere()
    {
        var game = Start(new Do("Holy Strength|Mine"));
        var it = Put(game, "Simic Guildmage");
        var (foe, land) = (Foe(game), Put(game, "Plains", P1));
        var aura = Put(game, "Holy Strength");
        Fix(game, aura, foe);
        Pay(game, it, "{1}{U}", "aura");
        Assert.Equal((foe, Zone.Battlefield), (On(game, aura), In(game, aura)));
    }

    [Fact]
    public void Bloodthirsty_Blade_goads_the_creature_of_an_opponent()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Bloodthirsty Blade", "{2}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}");
        Assert.Equal((foe, "4/2", "Foe,Other"), (On(game, it), PT(game, foe), Offer(game, "target")));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game));
        Strike(game);
        Assert.Equal(16, Life(game));
        Turn(game, P0);
        Wants(game, "Other");
        Pay(game, it, "{1}");
        Assert.Equal(("2/2", "4/2"), (PT(game, foe), PT(game, other)));
        Turn(game, P1);
        Assert.Equal("Other", Declare(game));
    }

    [Theory]
    [InlineData("Llanowar Elves", "1/1 Green Creature Druid Elf")]
    [InlineData("Glorious Anthem", "White Enchantment")]
    [InlineData("Sol Ring", "Colorless Artifact")]
    [InlineData("Treetop Village", "Colorless Land")]
    public void Mirage_Mirror_copies_a_permanent_until_end_of_turn(string name, string looks)
    {
        var game = Start(new Do(name));
        var it = Play(game, "Mirage Mirror", "{3}");
        var copied = Put(game, name, P1);
        var walker = Walker(game, owner: P1);
        if (name == "Llanowar Elves") Count(game, copied, "+1/+1", 2);
        Pay(game, it, "{2}", settle: false);
        Assert.Equal($"Mirage Mirror,{name}".Split(',').Order(), Offer(game, "target").Split(','));
        Settle(game);
        Assert.Equal((looks, name), (Looks(game, it), Called(game, it)));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("becomes a copy"));
        if (name == "Sol Ring") Assert.Equal("CC", Makes(game, it));
        Turn(game, P1);
        Assert.Equal(("Colorless Artifact", "Mirage Mirror", true), (Looks(game, it), Called(game, it), Offered(game, it, "{2}")));
    }

    [Fact]
    public void Mimeoplasm_Revered_One_grows_by_what_it_exiles_and_becomes_it()
    {
        var game = Start(new Do("Serra Angel|Llanowar Elves", number: 2));
        var (angel, elves) = (Grave(game, "Serra Angel"), Grave(game, "Llanowar Elves"));
        var (third, rite, theirs) = (Grave(game, Creature("Third")), Grave(game, Trick()), Grave(game, Creature("Theirs"), P1));
        var elsewhere = Put(game, Creature("Elsewhere"), P0, Zone.Exile);
        var it = Held(game, "Mimeoplasm, Revered One");
        As(game, it, "{2}{B}{G}{U}");
        Assert.Equal(("6/6 Blue Black Green Creature Ooze", "Exile,Exile,Graveyard,Graveyard,Graveyard"), (Looks(game, it), Zones(game, angel, elves, third, rite, theirs)));
        Pay(game, it, "{2}");
        Assert.Equal("Llanowar Elves,Serra Angel", Offer(game, "target"));
        Assert.Equal(("6/6 White Creature Angel", "Serra Angel", "Flying,Vigilance"), (Looks(game, it), Called(game, it), Kw(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("6/6 White Creature Angel", Looks(game, it));
        Wants(game, "Llanowar Elves");
        Pay(game, it, "{2}", "copy");
        Assert.Equal(("6/6 Green Creature Druid Elf", "G"), (Looks(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(1, "Serra Angel|Llanowar Elves|Air Elemental", "3/3")]
    [InlineData(2, "Serra Angel|Llanowar Elves|Air Elemental", "6/6")]
    [InlineData(0, "Serra Angel", "")]
    public void Mimeoplasm_Revered_One_exiles_no_more_than_X(int x, string wants, string size)
    {
        var game = Start(new Do(wants, number: x));
        foreach (var name in new[] { "Serra Angel", "Llanowar Elves", "Air Elemental" }) Grave(game, name);
        var it = As(game, Held(game, "Mimeoplasm, Revered One"), $"{{{x}}}{{B}}{{G}}{{U}}");
        Assert.Equal((x == 0 ? Zone.Graveyard : Zone.Battlefield, size), (In(game, it), x == 0 ? "" : PT(game, it)));
    }

    [Theory]
    [InlineData("Shock", "{R}", "Mine", "{U}", 20, 2)]
    [InlineData("Shock", "{R}", "P0", "", 18, 2)]
    [InlineData("Doom Blade", "{1}{B}", "Mine", "{U}", 20, 0)]
    [InlineData("Terror", "{1}{B}", "Mine", "{U}", 20, 0)]
    public void Spellskite_draws_a_spell_to_itself_if_it_is_a_legal_target(string spell, string cost, string at, string paid, int life, int damage)
    {
        var game = Start(new Do(spell));
        var it = Play(game, "Spellskite", "{2}");
        var mine = Mine(game);
        Against(game, spell, cost, at);
        Assert.False(Offered(game, it, "{1}") && game.P0().Life < 2);
        Pool(game, paid);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((0, life), (game.P0().Pool.Total, Life(game)));
        Settle(game);
        Assert.Equal((life, damage), (Life(game), In(game, it) == Zone.Battlefield ? Damage(game, it) : 0));
        Assert.Equal((spell == "Terror" ? Zone.Graveyard : Zone.Battlefield, spell == "Doom Blade" ? Zone.Graveyard : Zone.Battlefield), (In(game, mine), In(game, it)));
    }

    [Fact]
    public void Spellskite_takes_only_one_of_two_targets()
    {
        var game = Start(new Do("Reckless Spite"));
        var it = Put(game, "Spellskite");
        var (mine, mate) = (Mine(game), Mine(game, name: "Mate"));
        Against(game, "Reckless Spite", "{1}{B}{B}", "Mine|Mate");
        Pool(game, "{U}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1, 15), (In(game, it), new[] { mine, mate }.Count(x => In(game, x) == Zone.Battlefield), Life(game, P1)));
    }

    [Fact]
    public void Nezumi_Graverobber_flips_over_an_empty_graveyard_and_raises_the_dead()
    {
        var game = Start(new Do("Ox|Rite"));
        var it = Play(game, "Nezumi Graverobber // Nighteyes the Desecrator", "{1}{B}");
        var (ox, rite, own) = (Grave(game, Creature("Ox"), P1), Grave(game, Trick(name: "Rite"), P1), Grave(game, Creature("Own")));
        Pay(game, it, "{1}{B}");
        Assert.Equal(("Exile,Graveyard,Graveyard", "2/1 Black Creature Rat Rogue", "Ox,Rite"), (Zones(game, ox, rite, own), Looks(game, it), Offer(game, "target")));
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Exile, "4/2 Black Creature Rat Wizard", true), (In(game, rite), Looks(game, it), Now(game, it).Supertypes.Contains("Legendary")));
        Assert.False(Offered(game, it, "{1}{B}"));
        var (theirs, spell) = (Grave(game, Creature("Theirs"), P1), Grave(game, Trick(), P1));
        Wants(game, "Theirs");
        Pay(game, it, "{4}{B}");
        Assert.Equal((Zone.Battlefield, "P0", "Own,Theirs"), (In(game, theirs), Whose(game, theirs), Offer(game, "target")));
        Wants(game, "Own");
        Pay(game, it, "{4}{B}");
        Assert.Equal((Zone.Battlefield, "P0", Zone.Graveyard), (In(game, own), Whose(game, own), In(game, spell)));
    }

    [Theory]
    [InlineData("+1/-1", "4/2")]
    [InlineData("-1/+1", "2/4")]
    public void Pemmins_Aura_bends_its_creature_either_way(string says, string size)
    {
        var game = Start(new Do("Mine", says: says));
        var mine = Mine(game, 3, 3);
        var it = Play(game, "Pemmin's Aura", "{1}{U}{U}");
        Assert.Equal(mine, On(game, it));
        Pay(game, it, "{1}");
        Assert.Equal(size, PT(game, mine));
        Tire(game, mine);
        Pay(game, it, "{U}", "untap");
        Pay(game, it, "{U}", "flying");
        Pay(game, it, "{U}", "shroud");
        Assert.Equal((false, "Flying,Shroud"), (Tapped(game, mine), All(game, mine, "Flying", "Shroud")));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Fact]
    public void Thassa_makes_a_creature_of_yours_unblockable()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Thassa, God of the Sea", "{2}{U}");
        Assert.Equal(("Blue Enchantment", true), (Looks(game, it), Has(game, it, "Indestructible")));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{1}{U}");
        Assert.Equal("Mine", Offer(game, "target"));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal(18, Life(game, P1));
        Put(game, "Air Elemental");
        Put(game, "Air Elemental");
        Assert.Equal("5/5 Blue Creature Enchantment God", Looks(game, it));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Equal("1", Scried(game));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void The_Eleventh_Doctor_suspends_a_card_and_slips_a_small_creature_through()
    {
        var game = Start(new Do("Ox|Mine"));
        var it = Play(game, "The Eleventh Doctor", "{1}{W}{U}");
        var (mine, big, foe) = (Mine(game, 3, 3), Mine(game, 4, 4, "Large"), Foe(game));
        Pay(game, it, "{2}");
        Assert.Equal("Foe,Mine,The Eleventh Doctor", Offer(game, "target"));
        Count(game, mine, "+1/+1", 2);
        var ox = Held(game, Creature("Ox", cost: "{2}"));
        Declare(game, it, mine, big);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal((Zone.Exile, 2, 20 - 3 - 5 - 4), (In(game, ox), Counters(game, ox, "time"), Life(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, ox, "time"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, Zone.Exile), (Counters(game, ox, "time"), In(game, ox)));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, ox));
    }

    [Fact]
    public void Phyrexian_Portal_needs_ten_cards_in_the_library()
    {
        var game = Start();
        var it = Play(game, "Phyrexian Portal", "{3}");
        var cards = Only(game, "C0:1 C1:1 C2:1 C3:1 C4:1 C5:1 C6:1 C7:1 C8:1");
        Pay(game, it, "{3}");
        Assert.Equal((0, 9, 0), (Hand(game), Library(game), cards.Count(x => In(game, x) == Zone.Exile)));
    }

    [Theory]
    [InlineData(0, "C7", "C1,C4")]
    [InlineData(1, "C4", "C0,C2,C3,C5,C6,C7,C8,C9")]
    public void Phyrexian_Portal_exiles_one_pile_and_finds_a_card_in_the_other(int exiled, string wanted, string gone)
    {
        var game = Start(new Do(wanted), new Do());
        var it = Play(game, "Phyrexian Portal", "{3}");
        var cards = Deck(game, "C0:1 C1:1 C2:1 C3:1 C4:1 C5:1 C6:1 C7:1 C8:1 C9:1 Below:1");
        Of(game, P1).Pile = "C1|C4";
        Of(game).Picks = exiled;
        Pay(game, it, "{3}");
        Assert.Equal((gone, wanted), (ExileOf(game), HandOf(game)));
        Assert.Equal(51 - 1 - gone.Split(',').Length, Library(game));
        var asked = Of(game).Asked.OfType<ChooseOne>().First(x => x.Prompt.Contains("pile"));
        Assert.DoesNotContain(asked.Options, x => cards.Any(c => x.Contains(Called(game, c))));
        Assert.Equal(Zone.Library, In(game, cards[^1]));
    }

    [Fact]
    public void Ascendant_Spirit_climbs_by_snow_mana_alone()
    {
        var game = Start();
        Lands(game, "Snow-Covered Island", 4);
        Lands(game, "Island", 4);
        var it = As(game, "Ascendant Spirit", "{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        var snow = game.State.Battlefield.Where(x => x.Card.Name == "Snow-Covered Island").Select(x => x.Id).ToArray();
        void Rest() { foreach (var land in snow) game.Emit(new Untapped(land)); }
        Assert.Equal("1/1 Blue Creature Spirit", Looks(game, it));
        Assert.Equal(3, WithLands(game, it, "flying counter"));
        Assert.Equal(("1/1 Blue Creature Spirit", 0), (Looks(game, it), Counters(game, it, "flying")));
        Assert.False(ByLands(game, it, "power and toughness 2/3"));
        Rest();
        Assert.Equal(4, WithLands(game, it, "two +1/+1"));
        Assert.Equal(0, Counters(game, it));
        Rest();
        Assert.Equal(2, WithLands(game, it, "power and toughness 2/3"));
        Assert.Equal("2/3 Blue Creature Spirit Warrior", Looks(game, it));
        Assert.Equal((false, true), (ByLands(game, it, "flying counter"), ByLands(game, it, "power and toughness 2/3")));
        Rest();
        WithLands(game, it, "flying counter");
        Assert.Equal(("4/4 Blue Creature Angel Spirit Warrior", 1, true), (Looks(game, it), Counters(game, it, "flying"), Has(game, it, "Flying")));
        Rest();
        WithLands(game, it, "two +1/+1");
        Assert.Equal(("6/6", 2), (PT(game, it), Counters(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((14, 1), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Kellan_Planar_Trailblazer_advances_from_Scout_to_Detective_to_Rogue()
    {
        var game = Start();
        Deck(game, "Forest Ox:3 Forest");
        var it = Play(game, "Kellan, Planar Trailblazer", "{R}");
        Pay(game, it, "{2}{R}", "if kellan is a detective");
        Assert.Equal(("2/1 Red Creature Faerie Human Scout", false), (Looks(game, it), Has(game, it, "DoubleStrike")));
        Pay(game, it, "{1}{R}", "if kellan is a scout");
        Assert.Equal("2/1 Red Creature Detective Faerie Human", Looks(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it]);
        var land = game.State.Objects.Values.Single(x => x.Zone == Zone.Exile).Id;
        Begin(game, Step.Main2);
        Assert.Equal((18, "Forest", true), (Life(game, P1), Called(game, land), CanPlayLand(game, land)));
        Pay(game, it, "{2}{R}", "if kellan is a detective");
        Assert.Equal(("3/2 Red Creature Faerie Human Rogue", true), (Looks(game, it), Has(game, it, "DoubleStrike")));
        Pay(game, it, "{1}{R}", "if kellan is a scout");
        Assert.Equal("3/2 Red Creature Faerie Human Rogue", Looks(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanPlayLand(game, land));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((12, "Forest,Forest,Ox"), (Life(game, P1), ExileOf(game)));
    }

    [Theory]
    [InlineData("P1", false)]
    [InlineData("Walker", false)]
    [InlineData("P1", true)]
    public void Leafkin_Avenger_deals_its_power_even_when_it_is_gone(string at, bool gone)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Leafkin Avenger", "{2}{R}{G}");
        Mine(game, 4, 1);
        Mine(game, 3, 9);
        Foe(game, 5, 5);
        Assert.Equal("GG", Makes(game, it, Color.Green));
        Assert.True(Tapped(game, it));
        var walker = Walker(game, 9, P1);
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{7}{R}", "damage", settle: false);
        Assert.Equal("P0,P1,Walker", Offer(game, "target"));
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((at == "P1" ? 15 : 20, at == "P1" ? 9 : 4), (Life(game, P1), Loyalty(game, walker)));
    }

    [Fact]
    public void Rats_of_Rath_gnaw_only_at_what_you_control()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Rats of Rath", "{1}{B}");
        var (stone, charm) = (Stone(game), Charm(game));
        Mine(game);
        Put(game, "Forest");
        Stone(game, P1, "Theirs");
        Foe(game);
        game.Emit(new Tapped(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Id));
        Pay(game, it, "{B}");
        Assert.Equal(("Forest,Mine,Rats of Rath,Stone", Zone.Graveyard, Zone.Battlefield), (Offer(game, "target"), In(game, stone), In(game, charm)));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Dimir_Guildmage_has_a_player_draw_or_discard(string who)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Dimir Guildmage", "{U}{B}");
        var (me, them) = who == "P0" ? (1, 0) : (0, 1);
        OnlyAsASorcery(game, it, "{3}{B}", "discards");
        OnlyAsASorcery(game, it, "{3}{U}", "draws");
        Pay(game, it, "{3}{U}", "draws");
        Pay(game, it, "{3}{U}", "draws");
        Assert.Equal((2 * me, 2 * them), (Hand(game), Hand(game, P1)));
        Pay(game, it, "{3}{B}", "discards");
        Assert.Equal((me, them, me, them), (Hand(game), Hand(game, P1), Buried(game), Buried(game, P1)));
    }

    [Fact]
    public void Volraths_Shapeshifter_is_the_creature_card_on_top_of_your_graveyard()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Play(game, "Volrath's Shapeshifter", "{1}{U}{U}");
        Held(game, "Serra Angel");
        Junk(game);
        Assert.Equal("0/1 Blue Creature Phyrexian Shapeshifter", Looks(game, it));
        Pay(game, it, "{2}");
        Assert.Equal(("Junk", "4/4 White Creature Angel", "Flying,Vigilance"), (HandOf(game), Looks(game, it), Kw(game, it)));
        Pay(game, it, "{2}");
        Assert.Equal((0, "0/1 Blue Creature Phyrexian Shapeshifter", ""), (Hand(game), Looks(game, it), Kw(game, it)));
        Pay(game, it, "{2}");
        Assert.Equal(2, Buried(game));
    }

    [Theory]
    [InlineData("Akroma, Angel of Wrath", Zone.Graveyard)]
    [InlineData("Serra Angel", Zone.Battlefield)]
    public void Volraths_Shapeshifter_has_the_name_of_the_card_too(string named, Zone zone)
    {
        var game = Start(new Do(named));
        var it = Play(game, "Volrath's Shapeshifter", "{1}{U}{U}");
        var other = Put(game, named);
        Put(game, named, zone: Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Battlefield, zone), (In(game, other), In(game, it)));
    }

    [Theory]
    [InlineData("Akroma, Angel of Wrath", Zone.Graveyard)]
    [InlineData("Serra Angel", Zone.Battlefield)]
    public void Metamorphic_Alteration_makes_a_second_of_a_legend_and_one_is_put_away(string named, Zone zone)
    {
        var game = Start(new Do("Foe"), new Do(named));
        var (legend, foe) = (Put(game, named, P1), Foe(game));
        Play(game, "Metamorphic Alteration", "{1}{U}", settle: false);
        Wants(game, named);
        Wants(game, named, P1);
        Settle(game);
        Assert.Equal((Zone.Battlefield, zone), (In(game, legend), In(game, foe)));
    }

    [Fact]
    public void Casey_Jones_has_his_power_doubled_by_any_player()
    {
        var game = Start();
        var it = Play(game, "Casey Jones, Asphalt Hooligan", "{2}{R}");
        Assert.True(Has(game, it, "DoubleStrike"));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{4}", by: P1);
        Assert.Equal("6/3", PT(game, it));
        Pay(game, it, "{4}");
        Assert.Equal("12/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_the_Trenches_exiles_a_permanent_while_it_stays_and_once_only(bool early)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "In the Trenches", "{1}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Charm(game, P1);
        Put(game, "Plains", P1);
        Assert.Equal(("3/3", "2/2"), (PT(game, mine), PT(game, foe)));
        OnlyAsASorcery(game, it, "{5}{W}");
        Pay(game, it, "{5}{W}", settle: false);
        Assert.Equal("Charm,Foe", Offer(game, "target"));
        if (early) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(early ? Zone.Battlefield : Zone.Exile, In(game, foe));
        if (early) return;
        Assert.False(Offered(game, it, "{5}{W}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, it, "{5}{W}"));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "P1"), (In(game, foe), Whose(game, foe)));
        game.MoveToZone(it, Zone.Battlefield, P0);
        Settle(game);
        Assert.True(Offered(game, it, "{5}{W}"));
    }

    [Fact]
    public void Polukranos_Unchained_fights_with_its_heads_as_armor()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Polukranos, Unchained", "{2}{B}{G}");
        Assert.Equal(("6/6", 6), (PT(game, it), Counters(game, it)));
        var (foe, mine) = (Foe(game, 4, 6), Mine(game));
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal(("Foe,Mine", Zone.Graveyard, "2/2", 0), (Offer(game, "target"), In(game, foe), PT(game, it), Damage(game, it)));
        Wants(game, "Mine");
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, it), In(game, mine)));
        for (var i = 0; i < 5; i++) Grave(game, Trick());
        foreach (var less in TooLittle("{4}{B}{G}")) Assert.False(For(game, it, less, "with escape"));
        As(game, it, "{4}{B}{G}", "with escape");
        Assert.Equal((Zone.Battlefield, "12/12", "", 6), (In(game, it), PT(game, it), GraveOf(game), game.P0().Exile.Count));
    }

    [Fact]
    public void Olivia_Voldaren_turns_creatures_and_takes_the_Vampires()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Olivia Voldaren", "{2}{B}{R}");
        Assert.True(Has(game, it, "Flying"));
        var (foe, other) = (Foe(game, 2, 3), Foe(game, 2, 1, "Other"));
        Wants(game, "Other");
        Pay(game, it, "{1}{R}", "damage");
        Assert.Equal((Zone.Graveyard, "4/4", "Foe,Other"), (In(game, other), PT(game, it), Offer(game, "target")));
        Wants(game, "Foe");
        Pay(game, it, "{1}{R}", "damage");
        Assert.Equal(("2/3 Green Creature Bear Vampire", 1, "5/5", "P1"), (Looks(game, foe), Damage(game, foe), PT(game, it), Whose(game, foe)));
        Foe(game, name: "Plain");
        Pay(game, it, "{3}{B}{B}", "control");
        Assert.Equal(("Foe,Olivia Voldaren", "P0"), (Offer(game, "target"), Whose(game, foe)));
        Turn(game, P1);
        Assert.Equal("P0", Whose(game, foe));
        Taken(game, it, P1);
        Assert.Equal("P1", Whose(game, foe));
    }

    [Theory]
    [InlineData(false, "P1")]
    [InlineData(true, "P0")]
    public void Zedruu_gives_a_permanent_away_and_profits_each_upkeep(bool lost, string whose)
    {
        var game = Start(new Do("Stone|P1"));
        var it = Play(game, "Zedruu the Greathearted", "{1}{U}{R}{W}");
        var (stone, charm) = (Stone(game), Charm(game));
        Stone(game, P1, "Theirs");
        Pay(game, it, "{U}{R}{W}", settle: false);
        if (lost) game.MoveToZone(stone, Zone.Hand);
        Settle(game);
        Assert.Equal((lost ? "P0" : whose, "P0"), (Whose(game, stone), Whose(game, charm)));
        if (!lost)
        {
            Wants(game, "Charm|P1");
            Pay(game, it, "{U}{R}{W}");
        }
        var held = Hand(game);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(lost ? "20:20" : "22:20", Lives(game));
        Assert.Equal(lost ? held : 2, Hand(game));
    }

    [Theory]
    [InlineData("Forest", 0)]
    [InlineData("Junk", 1)]
    public void Hypnotic_Grifter_connives(string discarded, int counters)
    {
        var game = Start(new Do(discarded));
        var it = Play(game, "Hypnotic Grifter", "{U}");
        Junk(game);
        Pay(game, it, "{3}");
        Assert.Equal((1, discarded, counters), (Hand(game), GraveOf(game), Counters(game, it)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Mirror_Entity_makes_your_creatures_X_X_of_all_types(int x)
    {
        var game = Start(new Do(number: x));
        var (mine, grown, foe) = (Mine(game), Mine(game, 5, 5, "Grown"), Foe(game));
        Count(game, grown, "+1/+1", 1);
        var it = Play(game, "Mirror Entity", "{2}{W}");
        Assert.True(Now(game, it).IsOfNamedType("Goblin"));
        Pay(game, it, $"{{{x}}}", x: true);
        if (x == 0)
        {
            Assert.Equal(("Graveyard,Battlefield,Graveyard", "1/1"), (Zones(game, mine, grown, it), PT(game, grown)));
            return;
        }
        Assert.Equal(("3/3", "4/4", "3/3", "2/2"), (PT(game, mine), PT(game, grown), PT(game, it), PT(game, foe)));
        Assert.Equal((true, true, false), (Now(game, mine).IsOfNamedType("Goblin"), Now(game, mine).IsOfNamedType("Bear"), Now(game, foe).IsOfNamedType("Goblin")));
        var late = Mine(game, name: "Late");
        Assert.Equal("2/2", PT(game, late));
        Turn(game, P1);
        Assert.Equal(("2/2", "6/6", false), (PT(game, mine), PT(game, grown), Now(game, mine).IsOfNamedType("Goblin")));
    }

    [Theory]
    [InlineData(true, false, 1, "4/4")]
    [InlineData(true, true, 2, "5/5")]
    [InlineData(false, true, 1, "4/4")]
    [InlineData(false, false, 0, "3/3")]
    public void Azula_Ruthless_Firebender_gains_experience_of_discards_and_grows_by_it(bool mine, bool theirs, int experience, string size)
    {
        var game = Start(new Do(yes: mine, few: !mine));
        var it = Play(game, "Azula, Ruthless Firebender", "{2}{B}");
        Junk(game);
        Junk(game, P1);
        if (theirs) game.Discard(P1, game.P1().Hand[0]);
        game.Emit(new PlayerCountersChanged(P1, "experience", 3));
        Declare(game, it);
        Assert.Equal((experience, mine ? 0 : 1, 1), (game.P0().CountersOf("experience"), Hand(game), game.P0().Pool.Of(Color.Red)));
        Strike(game);
        Assert.Equal("", All(game, it, "Menace"));
        Pay(game, it, "{2}{B}");
        Assert.Equal((size, "Menace"), (PT(game, it), All(game, it, "Menace")));
        Turn(game, P1);
        Assert.Equal(("3/3", ""), (PT(game, it), All(game, it, "Menace")));
    }

    [Fact]
    public void Charix_trades_toughness_for_power_by_Islands()
    {
        var game = Start();
        var it = Play(game, "Charix, the Raging Isle", "{2}{U}{U}");
        Lands(game, "Island", 3);
        Lands(game, "Forest", 1);
        Lands(game, "Island", 2, P1);
        Tire(game, [.. game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).Select(x => x.Id)]);
        Pay(game, it, "{3}");
        Assert.Equal("3/14", PT(game, it));
        Tire(game, Put(game, "Island"));
        Assert.Equal("3/14", PT(game, it));
        Pay(game, it, "{3}");
        Assert.Equal("7/10", PT(game, it));
        Wants(game, "Charix, the Raging Isle", P1);
        var shock = Held(game, "Shock", P1);
        game.Emit(new Tapped(game.State.Battlefield.First(x => x.Controller == P1).Id));
        As(game, shock, "{2}{R}", by: P1);
        Assert.Equal(2, Damage(game, it));
        Turn(game, P1);
        Assert.Equal("0/17", PT(game, it));
    }

    [Fact]
    public void Chromatic_Armor_wards_off_the_color_last_chosen_for_more_each_time()
    {
        var game = Start(new Do("Mine", says: "Red"));
        var mine = Mine(game, 1, 9);
        var it = Play(game, "Chromatic Armor", "{1}{W}{U}");
        Assert.Equal((mine, 1), (On(game, it), Counters(game, it, "sleight")));
        var (red, blue) = (Foe(game, name: "Red", cost: "{R}"), Foe(game, name: "Blue", cost: "{U}"));
        Hit(game, red, mine, 3);
        Assert.Equal(0, Damage(game, mine));
        Hit(game, blue, mine, 2);
        Assert.Equal(2, Damage(game, mine));
        Wants(game, "", says: "Blue");
        Pay(game, it, "{1}");
        Assert.Equal(2, Counters(game, it, "sleight"));
        Hit(game, blue, mine, 3);
        Assert.Equal(2, Damage(game, mine));
        Hit(game, red, mine, 1);
        Assert.Equal(3, Damage(game, mine));
        Wants(game, "", says: "Red");
        Pay(game, it, "{2}");
        Assert.Equal(3, Counters(game, it, "sleight"));
        Hit(game, red, mine, 3);
        Assert.Equal((3, false), (Damage(game, mine), Offered(game, it, "{2}")));
    }

    [Fact]
    public void Jolrael_makes_your_creatures_as_large_as_your_hand()
    {
        var game = Start();
        var it = Play(game, "Jolrael, Mwonvuli Recluse", "{1}{G}");
        Draws(game, 1);
        Assert.Equal("", Made(game));
        Draws(game, 1);
        Assert.Equal("2/2 Green Creature Cat", Made(game));
        Draws(game, 1);
        var (mine, foe) = (Mine(game, 1, 1), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{4}{G}{G}");
        Draws(game, 1);
        var late = Mine(game, name: "Late");
        Assert.Equal(("3/3", "4/4", "3/3", "2/2", "2/2"), (PT(game, it), PT(game, mine), PT(game, Tokens(game).Single().Id), PT(game, foe), PT(game, late)));
        Turn(game, P1);
        Assert.Equal(("1/2", "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(2, "B|A|C", "B,A,C")]
    [InlineData(3, "C|A|B", "C,A,B")]
    [InlineData(0, "C|B|A", "A,B,C")]
    public void Descendant_of_Soramaro_arranges_as_many_cards_as_you_hold(int held, string wants, string order)
    {
        var game = Start();
        Of(game).Order = wants.Split('|');
        var it = Play(game, "Descendant of Soramaro", "{3}{U}");
        for (var i = 0; i < held; i++) Junk(game);
        var cards = Deck(game, "A:1 B:1 C:1");
        Pay(game, it, "{1}{U}");
        Assert.Equal((order, 43, held), (TopOf(game, 3), Library(game), Hand(game)));
        Assert.Equal(held, cards.Count(x => game.State.Object(x).IsKnownTo(P0)));
        Assert.DoesNotContain(cards, x => game.State.Object(x).IsKnownTo(P1));
    }

    [Theory]
    [InlineData("Ox:3", "Elk:2", 18)]
    [InlineData("Ox:3", "Forest", 19)]
    [InlineData("Forest", "Forest", 20)]
    public void Syr_Konrad_mills_each_player_and_burns_for_every_creature_card(string mine, string theirs, int life)
    {
        var game = Start();
        var it = Play(game, "Syr Konrad, the Grim", "{3}{B}{B}");
        Deck(game, mine);
        Deck(game, theirs, P1);
        Pay(game, it, "{1}{B}");
        Assert.Equal((1, 1, life, 20), (Buried(game), Buried(game, P1), Life(game, P1), Life(game)));
        var foe = Foe(game);
        Dies(game, foe);
        Assert.Equal(life - 1, Life(game, P1));
        game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Equal(life - 1, Life(game, P1));
        if (mine == "Forest") return;
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        Settle(game);
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Theory]
    [InlineData(true, false, "Foe")]
    [InlineData(false, false, "")]
    [InlineData(true, true, "")]
    public void Basandra_has_a_creature_attack_if_it_can(bool told, bool tired, string attacking)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Basandra, Battle Seraph", "{3}{R}{W}");
        Assert.True(Has(game, it, "Flying"));
        var foe = Foe(game);
        Foe(game, name: "Other");
        var bolt = Held(game, "Lightning Bolt", P1);
        Turn(game, P1);
        if (told) Pay(game, it, "{R}");
        if (tired) Tire(game, foe);
        Assert.True(CanCast(game, bolt, P1));
        Assert.Equal(attacking, Declare(game));
        Assert.Equal((false, false), (CanCast(game, bolt, P1), CanCast(game, Held(game, "Shock"))));
        Strike(game);
        Begin(game, Step.Main2, P1);
        Assert.True(CanCast(game, bolt, P1));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("", Declare(game));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Vanishing_phases_its_creature_out_until_its_controller_untaps(string whose)
    {
        var game = Start(new Do("Target"));
        var (owner, other) = whose == "P0" ? (P0, P1) : (P1, P0);
        var target = Put(game, Body("Target"), owner);
        var it = Play(game, "Vanishing", "{U}");
        Assert.Equal(target, On(game, it));
        Count(game, target, "+1/+1", 1);
        Pay(game, it, "{U}{U}");
        Assert.Equal((true, true), (game.State.Object(target).PhasedOut, game.State.Object(it).PhasedOut));
        Turn(game, other, Step.Untap);
        Assert.True(game.State.Object(target).PhasedOut);
        Turn(game, owner, Step.Untap);
        Assert.Equal((false, false, "3/3", target), (game.State.Object(target).PhasedOut, game.State.Object(it).PhasedOut, PT(game, target), On(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deftblade_Elite_provokes_a_blocker_and_neither_is_hurt(bool shielded)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Deftblade Elite", "{W}");
        var foe = Foe(game, 3, 1);
        Tire(game, foe);
        Declare(game, it);
        Assert.Equal((false, "Foe"), (Tapped(game, foe), Blocks(game)));
        if (shielded) Pay(game, it, "{1}{W}");
        Strike(game);
        Assert.Equal(shielded ? "Battlefield,Battlefield" : "Graveyard,Graveyard", Zones(game, it, foe));
        if (!shielded) return;
        Hit(game, it, P1, 2, combat: false);
        Assert.Equal(18, Life(game, P1));
        Hit(game, foe, it, 3);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Akim_gives_creature_tokens_double_strike_and_makes_the_first_a_companion()
    {
        var game = Start();
        var it = Play(game, "Akim, the Soaring Wind", "{2}{U}{R}{W}");
        Assert.True(Has(game, it, "Flying"));
        var mine = Mine(game);
        Cast(game, "Raise the Alarm");
        Assert.Equal("1/1 White Creature Bird, 1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
        Assert.True(Has(game, Tokens(game).Single(x => x.Card.Name == "Bird").Id, "Flying"));
        Cast(game, "Raise the Alarm");
        Assert.Equal(5, Tokens(game).Count);
        Pay(game, it, "{3}{U}{R}{W}");
        Assert.Equal((5, false, false), (Tokens(game).Count(x => Has(game, x.Id, "DoubleStrike")), Has(game, mine, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        Turn(game, P1);
        Assert.DoesNotContain(Tokens(game), x => Has(game, x.Id, "DoubleStrike"));
    }

    [Fact]
    public void Aquastrand_Spider_grafts_a_counter_and_lends_reach_to_what_has_one()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, flyer) = (Foe(game), Foe(game, 1, 1, "Flyer", keywords: "Flying"));
        var it = Play(game, "Aquastrand Spider", "{1}{G}");
        Assert.Equal("2/2", PT(game, it));
        var mine = Come(game, Body("Mine"));
        Assert.Equal(("1/1", "3/3"), (PT(game, it), PT(game, mine)));
        Wants(game, "Mine");
        Pay(game, it, "{G}");
        Assert.Equal(("Aquastrand Spider,Mine", "Reach", ""), (Offer(game, "target"), All(game, mine, "Reach"), All(game, foe, "Reach")));
        Turn(game, P1);
        Assert.Equal("", All(game, mine, "Reach"));
        Pay(game, it, "{G}");
        Declare(game, flyer);
        Assert.Equal("Mine", Blocks(game, (mine, flyer)));
    }

    [Fact]
    public void Grozoth_fetches_nines_and_attacks_when_told_to()
    {
        var game = Start(new Do("Nine|Another"));
        Deck(game, "Nine:9 Ox:3 Another:9 Eight:8");
        var it = Play(game, "Grozoth", "{6}{U}{U}{U}");
        Assert.Equal(("Another,Nine", "9/9", true), (HandOf(game), PT(game, it), Has(game, it, "Defender")));
        Assert.Equal("", Declare(game, it));
        Begin(game, Step.Main1);
        Pay(game, it, "{4}");
        Assert.False(Has(game, it, "Defender"));
        Assert.Equal("Grozoth", Declare(game, it));
        Turn(game, P1);
        Assert.True(Has(game, it, "Defender"));
    }

    [Fact]
    public void Grozoth_transmutes_into_a_card_of_mana_value_nine()
    {
        var game = Start(new Do("Ox|Nine"));
        Deck(game, "Nine:9 Ox:3");
        var it = Held(game, "Grozoth");
        OnlyAsASorcery(game, it, "{1}{U}{U}", "transmute");
        Pay(game, it, "{1}{U}{U}", "transmute");
        Assert.Equal(("Nine", "Grozoth"), (HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("Black")]
    [InlineData("Red")]
    public void Jareth_gains_protection_from_a_color_and_grows_when_it_blocks(string color)
    {
        var game = Start(new Do(says: color));
        var it = Play(game, "Jareth, Leonine Titan", "{3}{W}{W}{W}");
        var foe = Foe(game, 9, 9, cost: "{R}");
        Turn(game, P1);
        Pay(game, it, "{W}");
        Assert.Equal((color == "Red", color == "Black"), (Has(game, it, "ProtectionFromRed"), Has(game, it, "ProtectionFromBlack")));
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal("11/14", PT(game, it));
        Strike(game);
        Assert.Equal((color == "Red" ? 0 : 9, Zone.Graveyard), (Damage(game, it), In(game, foe)));
        Turn(game, P0);
        Assert.Equal(("4/7", false), (PT(game, it), Has(game, it, "ProtectionFrom" + color)));
    }

    [Fact]
    public void Labyrinth_Raptor_thins_out_the_blockers_of_creatures_with_menace()
    {
        var game = Start(null, new Do("B"));
        var it = Play(game, "Labyrinth Raptor", "{B}{R}");
        var (mine, plain) = (Mine(game, 2, 2, keywords: "Menace"), Mine(game, 2, 2, "Plain"));
        var (a, b, c) = (Foe(game, 1, 1, "A"), Foe(game, 1, 1, "B"), Foe(game, 1, 1, "C"));
        Pay(game, it, "{B}{R}");
        Assert.Equal(("3/2", "3/2", "2/2"), (PT(game, it), PT(game, mine), PT(game, plain)));
        Declare(game, it, mine, plain);
        Blocks(game, (a, mine), (b, mine), (c, plain));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, Zone.Battlefield), (In(game, a), In(game, b), In(game, c)));
        Strike(game);
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, a)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("{W}")]
    [InlineData("{U}")]
    public void Inniaz_lifts_attacking_flyers_and_swaps_permanents(string color)
    {
        var game = Start(new Do("Gift|Prize"));
        var it = Play(game, "Inniaz, the Gale Force", "{3}{U}{U}");
        ObjectId[] flyers = [Mine(game, name: "One", keywords: "Flying"), Mine(game, name: "Two", keywords: "Flying")];
        var (walker, home) = (Mine(game, name: "Plain"), Mine(game, name: "Home", keywords: "Flying"));
        var (gift, prize) = (Stone(game, P0, "Gift"), Stone(game, P1, "Prize"));
        Stone(game, P1, "Dross");
        Put(game, "Plains", P1);
        Declare(game, flyers[0], flyers[1], walker);
        Assert.Equal("P0,P1", Whose(game, gift, prize));
        Pay(game, it, "{2}" + color);
        Assert.Equal(("3/3", "3/3", "2/2", "2/2", "4/4"), (PT(game, flyers[0]), PT(game, flyers[1]), PT(game, walker), PT(game, home), PT(game, it)));
        game.Emit(new CombatEnded());
        foreach (var flyer in flyers) game.Emit(new Untapped(flyer));
        Declare(game, flyers[0], flyers[1], it);
        Assert.Equal("P1,P0", Whose(game, gift, prize));
        Turn(game, P1);
        Assert.Equal(("2/2", "P1,P0"), (PT(game, flyers[0]), Whose(game, gift, prize)));
    }

    [Theory]
    [InlineData("Mine|Foe", "1,1")]
    [InlineData("Foe", "0,1")]
    [InlineData("Joraga Auxiliary", "1,1")]
    public void Joraga_Auxiliary_supports_two_others(string wants, string counters)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Joraga Auxiliary", "{1}{G}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{4}{G}{W}");
        Assert.Equal((counters, 0, "Foe,Mine"), (Counted(game, "+1/+1", mine, foe), Counters(game, it), Offer(game, "target")));
    }

    [Fact]
    public void Genku_makes_each_token_once_a_turn_and_grows_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Genku, Future Shaper", "{2}{W}{U}");
        var foe = Foe(game);
        ObjectId[] stones = [.. Enumerable.Range(0, 5).Select(i => Stone(game, name: "S" + i))];
        Dies(game, foe);
        Assert.Equal("", Made(game));
        foreach (var stone in stones.Take(4)) Dies(game, stone);
        Assert.Equal("1/1 Black Creature Rat, 1/2 Blue Creature Moonfolk, 2/2 White Creature Fox", Made(game));
        Assert.Equal("Lifelink;Flying;Vigilance", string.Join(";", Tokens(game).OrderBy(x => x.Card.Name == "Fox" ? 2 : x.Card.Name == "Moonfolk" ? 1 : 0).Select(x => Kw(game, x.Id))));
        var other = Foe(game, name: "Other");
        Pay(game, it, "{3}{W}{U}");
        Assert.Equal((1, 0, 3, 0), (Counters(game, it), Counters(game, other), Tokens(game).Count(x => Counters(game, x.Id) == 1), Counters(game, stones[4])));
        Turn(game, P1);
        Dies(game, stones[4]);
        Assert.Equal(4, Tokens(game).Count);
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(1, 18, 1)]
    [InlineData(2, 19, 0)]
    public void Cover_of_Winter_softens_combat_damage_by_its_age(int age, int life, int damage)
    {
        var game = Start();
        var it = Play(game, "Cover of Winter", "{2}{W}");
        Lands(game, "Snow-Covered Plains", 2);
        Lands(game, "Plains", 2);
        Assert.Equal(0, Counters(game, it, "age"));
        for (var i = 0; i < age; i++) Assert.Equal(1, WithLands(game, it, "age counter"));
        Assert.Equal((age, age == 1), (Counters(game, it, "age"), ByLands(game, it, "age counter")));
        var mine = Mine(game, 1, 9);
        var (foe, other) = (Foe(game, 3, 3), Foe(game, 2, 2, "Other"));
        Turn(game, P1);
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(19, Life(game));
        Declare(game, foe, other);
        Blocks(game, (mine, other));
        Strike(game);
        Assert.Equal((life - 1, damage, 1), (Life(game), Damage(game, mine), Damage(game, other)));
    }

    [Theory]
    [InlineData(2, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Cover_of_Winter_costs_snow_mana_for_each_age_counter(int snow, Zone zone)
    {
        var game = Start();
        Lands(game, "Snow-Covered Plains", snow);
        Lands(game, "Plains", 3);
        var it = Put(game, "Cover of Winter");
        Count(game, it, "age", 1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void War_Balloon_rises_with_three_fire_counters_or_a_crew()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 3, 3);
        var it = Play(game, "War Balloon", "{2}{R}");
        Assert.Equal(("Red Artifact Vehicle", true), (Looks(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{1}", "fire counter");
        Pay(game, it, "{1}", "fire counter");
        Assert.Equal((2, false), (Counters(game, it, "fire"), Now(game, it).IsCreature));
        Pay(game, it, "", "crew");
        Assert.Equal(("4/3", true), (PT(game, it), Tapped(game, mine)));
        Turn(game, P1);
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it, "{1}", "fire counter");
        Assert.Equal("4/3 Red Artifact Creature Vehicle", Looks(game, it));
        Turn(game, P0);
        Assert.True(Now(game, it).IsCreature);
    }

    [Fact]
    public void Midnight_Clock_strikes_twelve()
    {
        var game = Start();
        var it = Play(game, "Midnight Clock", "{2}{U}");
        Assert.Equal("U", TapsFor(game, it));
        Tire(game, it);
        Pay(game, it, "{2}{U}");
        Assert.Equal(1, Counters(game, it, "hour"));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(3, Counters(game, it, "hour"));
        Count(game, it, "hour", 8);
        Junk(game);
        Grave(game, Trick());
        Tire(game, it);
        Pay(game, it, "{2}{U}");
        Assert.Equal((Zone.Exile, 7, 0, 35), (In(game, it), Hand(game), Buried(game), Library(game)));
        Assert.Equal((0, 40), (Hand(game, P1), Library(game, P1)));
    }

    [Fact]
    public void Rimefeather_Owl_freezes_permanents_into_snow()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Rimefeather Owl", "{5}{U}{U}");
        Lands(game, "Snow-Covered Island", 2);
        Lands(game, "Island", 2);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Assert.Equal(2, WithLands(game, it, "ice counter"));
        Assert.Equal((1, true, false, "4/4"), (Counters(game, foe, "ice"), Now(game, foe).Supertypes.Contains("Snow"), Now(game, other).Supertypes.Contains("Snow"), PT(game, it)));
        Assert.True(ByLands(game, it, "ice counter"));
        Tire(game, [.. game.State.Battlefield.Where(x => x.Card.Name == "Snow-Covered Island").Select(x => x.Id)]);
        Assert.False(ByLands(game, it, "ice counter"));
        Dies(game, it);
        Assert.DoesNotContain("Snow", Now(game, foe).Supertypes);
    }

    [Fact]
    public void Asceticism_hides_your_creatures_and_regenerates_any()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Asceticism", "{3}{G}{G}");
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Assert.Equal((true, false), (Has(game, mine, "Hexproof"), Has(game, foe, "Hexproof")));
        Pay(game, it, "{1}{G}");
        Assert.Equal("Foe,Mine,Other", Offer(game, "target"));
        Smash(game, foe, other);
        Assert.Equal(("Battlefield,Graveyard", true), (Zones(game, foe, other), Tapped(game, foe)));
        Smash(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Dark_Depths_thaws_into_Marit_Lage()
    {
        var game = Start();
        var it = PlayLand(game, "Dark Depths");
        Assert.Equal((10, ""), (Counters(game, it, "ice"), TapsFor(game, it)));
        Pay(game, it, "{3}");
        Assert.Equal((9, Zone.Battlefield, ""), (Counters(game, it, "ice"), In(game, it), Made(game)));
        Count(game, it, "ice", -8);
        Pay(game, it, "{3}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Graveyard, "20/20 Black Creature Avatar", "Marit Lage", "Flying,Indestructible"), (In(game, it), Looks(game, token.Id), token.Card.Name, Kw(game, token.Id)));
        Assert.Contains("Legendary", Now(game, token.Id).Supertypes);
    }

    [Fact]
    public void Shaman_en_Kor_passes_damage_on_one_by_one()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Shaman en-Kor", "{1}{W}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        Pay(game, it, "", "next 1 damage", settle: false);
        Assert.Equal("Mine,Shaman en-Kor", Offer(game, "target"));
        Settle(game);
        Pay(game, it, "", "next 1 damage");
        Hit(game, foe, it, 1);
        Assert.Equal((0, 1), (Damage(game, it), Damage(game, mine)));
        Hit(game, foe, it, 2);
        Assert.Equal((1, 2), (Damage(game, it), Damage(game, mine)));
        Pay(game, it, "", "next 1 damage");
        Turn(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal((1, 0), (Damage(game, it), Damage(game, mine)));
    }

    [Fact]
    public void Shaman_en_Kor_steps_before_another_creature_once()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Shaman en-Kor", "{1}{W}");
        Count(game, it, "+1/+1", 9);
        var (mine, foe, other) = (Mine(game, 2, 9), Foe(game), Foe(game, name: "Other"));
        Pay(game, it, "{1}{W}", "next time a source", settle: false);
        Assert.Equal("Foe,Mine,Other,Shaman en-Kor", Offer(game, "target"));
        Wants(game, "Foe");
        Settle(game);
        Hit(game, other, mine, 1);
        Assert.Equal((0, 1), (Damage(game, it), Damage(game, mine)));
        Hit(game, foe, mine, 3);
        Assert.Equal((3, 1), (Damage(game, it), Damage(game, mine)));
        Hit(game, foe, mine, 2);
        Assert.Equal((3, 3), (Damage(game, it), Damage(game, mine)));
    }

    [Theory]
    [InlineData(3, Zone.Battlefield)]
    [InlineData(4, Zone.Graveyard)]
    [InlineData(5, Zone.Graveyard)]
    public void Farrelite_Priest_filters_mana_three_times_a_turn(int times, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Farrelite Priest", "{1}{W}{W}");
        for (var i = 0; i < times; i++) Assert.Equal("W", Makes(game, it, mana: "{1}"));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, it));
        if (zone != Zone.Battlefield) return;
        Turn(game, P1);
        Assert.Equal("W", Makes(game, it, mana: "{1}"));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Aggravated_Assault_untaps_your_creatures_for_a_second_combat()
    {
        var game = Start();
        var it = Play(game, "Aggravated Assault", "{2}{R}");
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        Tire(game, mine, foe, stone);
        OnlyAsASorcery(game, it, "{3}{R}{R}");
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal((false, true, true), (Tapped(game, mine), Tapped(game, foe), Tapped(game, stone)));
    }

    [Theory]
    [InlineData(false, 18)]
    [InlineData(true, 16)]
    public void Aggravated_Assault_adds_a_combat_and_a_main_phase_after_this_one(bool used, int life)
    {
        var game = Start();
        var it = Put(game, "Aggravated Assault");
        Mine(game);
        Lands(game, "Mountain", 5);
        var steps = new List<Step>();
        Of(game).Acts = (state, action) =>
        {
            if (state.Step is Step.Main2 or Step.BeginCombat && state.ActivePlayer == P0 && action is PassPriority && state.Stack.Count == 0) steps.Add(state.Step);
            return used && state.Step == Step.Main2 && action is ActivateAbility use && use.Source == it;
        };
        game.PlayTurn(P0);
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(used ? 2 : 1, game.StepsBegunThisTurn(Step.BeginCombat));
        Assert.Equal(used ? 2 : 1, game.StepsBegunThisTurn(Step.Main2));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Argoth_makes_a_Bear_and_mills_three(bool titania)
    {
        var game = Start();
        if (titania) Put(game, "Titania, Voice of Gaea // Titania, Gaea Incarnate");
        else Mine(game);
        Foe(game);
        var it = PlayLand(game, "Argoth, Sanctum of Nature // Titania, Gaea Incarnate");
        Assert.Equal(!titania, Tapped(game, it));
        Assert.Equal("G", TapsFor(game, it));
        OnlyAsASorcery(game, it, "{2}{G}{G}");
        Pay(game, it, "{2}{G}{G}{T}", "bear");
        Assert.Equal(("2/2 Green Creature Bear", 3, 37), (Made(game), Buried(game), Library(game)));
    }

    [Fact]
    public void Titania_Gaea_Incarnate_is_melded_raises_lands_and_wakes_them()
    {
        var game = Start(new Do("Plains"));
        Put(game, "Argoth, Sanctum of Nature // Titania, Gaea Incarnate");
        Put(game, "Titania, Voice of Gaea // Titania, Gaea Incarnate");
        ObjectId[] buried = [Grave(game, "Forest"), Grave(game, "Forest"), Grave(game, "Forest"), Grave(game, "Plains")];
        Tire(game, Put(game, "Island"));
        Begin(game, Step.Upkeep);
        var it = game.State.Battlefield.Single(x => x.Card.Name == "Titania, Gaea Incarnate").Id;
        Assert.Equal(("5/5 Green Creature Avatar Elemental", "Haste,Reach,Trample,Vigilance"), (Looks(game, it), Kw(game, it)));
        Assert.All(buried, x => Assert.Equal((Zone.Battlefield, true), (In(game, x), Tapped(game, x))));
        Put(game, "Mountain", P1);
        Pay(game, it, "{3}{G}");
        Assert.Equal(("Forest,Forest,Forest,Island,Plains", "4/4 Colorless Creature Land Elemental Plains", true), (Offer(game, "target"), Looks(game, buried[3]), Has(game, buried[3], "Haste")));
        Turn(game, P1);
        Pay(game, it, "{3}{G}");
        Assert.Equal(("8/8", "W"), (PT(game, buried[3]), TapsFor(game, buried[3])));
    }

    [Fact]
    public void Zur_wakes_an_enchantment_as_large_as_its_mana_value()
    {
        var game = Start(new Do("Large"));
        var it = Play(game, "Zur, Eternal Schemer", "{W}{U}{B}");
        Assert.Equal(("1/4", "Flying"), (PT(game, it), Kw(game, it)));
        var (large, mine) = (Charm(game, name: "Large", cost: "{3}{W}{W}"), Mine(game));
        Charm(game, P1, "Theirs");
        Fix(game, Put(game, "Holy Strength"), mine);
        Pay(game, it, "{1}{W}");
        Assert.Equal("Large", Offer(game, "target"));
        Assert.Equal(("5/5 White Creature Enchantment", "Deathtouch,Hexproof,Lifelink"), (Looks(game, large), Kw(game, large)));
        Assert.Equal("", All(game, mine, "Deathtouch", "Lifelink", "Hexproof"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, large));
        Fight(game, [large]);
        Assert.Equal("25:15", Lives(game));
        Dies(game, it);
        Assert.Equal(("5/5", ""), (PT(game, large), Kw(game, large)));
    }

    [Fact]
    public void Mild_Mannered_Librarian_turns_Werewolf_once()
    {
        var game = Start();
        var it = Play(game, "Mild-Mannered Librarian", "{G}");
        Assert.Equal("1/1 Green Creature Human", Looks(game, it));
        Pay(game, it, "{3}{G}");
        Assert.Equal(("3/3 Green Creature Werewolf", 2, 1), (Looks(game, it), Counters(game, it), Hand(game)));
        Assert.False(Offered(game, it, "{3}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("3/3 Green Creature Werewolf", false), (Looks(game, it), Offered(game, it, "{3}{G}")));
    }

    [Fact]
    public void Mobile_Fort_rolls_out_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Mobile Fort", "{4}");
        Assert.Equal(("0/6", ""), (PT(game, it), Declare(game, it)));
        Begin(game, Step.Main1);
        Pay(game, it, "{3}");
        Assert.Equal(("3/5", false), (PT(game, it), Offered(game, it, "{3}")));
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Assert.Equal(("0/6", "", true), (PT(game, it), Declare(game, it), Offered(game, it, "{3}")));
    }

    [Theory]
    [InlineData("Ox:3 Forest Old", "Ox", "Ox")]
    [InlineData("Forest Forest Old", "Old", "Old")]
    [InlineData("Forest Forest", "Forest", "")]
    public void Tasigur_mills_two_and_an_opponent_returns_a_nonland_card(string cards, string wants, string returned)
    {
        var game = Start(new Do("Forest"), new Do(wants));
        var it = Held(game, "Tasigur, the Golden Fang");
        ObjectId[] fuel = [.. Enumerable.Range(0, 5).Select(_ => Grave(game, Trick()))];
        Grave(game, Trick(name: "Theirs"), P1);
        As(game, it, "{B}");
        Assert.Equal((Zone.Battlefield, 5), (In(game, it), fuel.Count(x => In(game, x) == Zone.Exile)));
        if (cards.EndsWith("Old")) Grave(game, Trick(name: "Old"));
        Deck(game, cards.Replace(" Old", ""));
        Assert.True(Offered(game, it, "{2}{U}{G}"));
        Pay(game, it, "{2}{G}{U}");
        Assert.Equal((returned, 38 + 2 - 0), (HandOf(game), Library(game)));
        Assert.Equal(cards.Split(' ').Length - (returned == "" ? 0 : 1), Buried(game));
    }

    [Theory]
    [InlineData("Llanowar Elves", "G", "GG")]
    [InlineData("Forest", "G", "G")]
    [InlineData("Sol Ring", null, "CCC")]
    [InlineData("Azorius Signet", "ability", "WUW|WUU")]
    public void Kinnan_adds_a_mana_of_the_type_a_nonland_permanent_made(string source, string how, string mana)
    {
        var game = Start();
        var it = Play(game, "Kinnan, Bonder Prodigy", "{G}{U}");
        var made = Put(game, source);
        var got = how == "ability" ? Makes(game, made, mana: "{1}") : Makes(game, made, how is null ? null : Color.Green);
        Assert.Contains(got, mana.Split('|').Select(x => string.Concat(x.OrderBy(c => "WUBRGC".IndexOf(c)))));
        _ = it;
    }

    [Theory]
    [InlineData("Ox", true, "Battlefield,Library,Library,Library,Library,Library")]
    [InlineData("Man|Stone", true, "Battlefield,Library,Library,Library,Library,Library")]
    [InlineData("Deep", true, "Battlefield,Library,Library,Library,Library,Library")]
    [InlineData("Nobody", false, "Library,Library,Library,Library,Library,Library")]
    public void Kinnan_puts_a_nonhuman_creature_from_the_top_five_onto_the_battlefield(string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes, few: !yes));
        var it = Put(game, "Kinnan, Bonder Prodigy");
        var deep = Top(game, Creature("Deep"));
        var (d, c, man, stone) = (Top(game, Trick()), Top(game, Trick()), Top(game, Body("Man", type: "Human")), Top(game, Thing("Stone", "{1}", "Artifact")));
        var ox = Top(game, Creature("Ox"));
        Pay(game, it, "{5}{G}{U}");
        Assert.Equal(zones, Zones(game, ox, stone, man, c, d, deep));
        Assert.Equal(deep, game.P0().Library[0]);
        Assert.Equal(yes ? "Man,Stone,Trick,Trick" : "Man,Ox,Stone,Trick,Trick", BottomOf(game, yes ? 4 : 5));
    }

    [Theory]
    [InlineData("Charm", true, "Library,Hand,Library,Library")]
    [InlineData("Forest", true, "Library,Library,Hand,Library")]
    [InlineData("Nobody", false, "Library,Library,Library,Library")]
    public void Beastrider_Vanguard_finds_a_permanent_card_in_three(string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes, few: !yes));
        Of(game).Order = ["Trick", "Charm", "Forest"];
        var it = Play(game, "Beastrider Vanguard", "{1}{G}");
        var cards = Deck(game, "Trick:1:Sorcery Charm:2:Enchantment Forest Under:1");
        Pay(game, it, "{4}{G}");
        Assert.Equal((zones, "Under"), (Zones(game, cards), TopOf(game, 1)));
        if (!yes) Assert.Equal("Trick,Charm,Forest", Names(game, game.P0().Library.TakeLast(3)));
        else Assert.True(game.State.Object(cards[wants == "Charm" ? 1 : 2]).IsKnownTo(P1));
    }

    [Theory]
    [InlineData("", "{4}{W}")]
    [InlineData("Cleric", "{3}{W}")]
    [InlineData("Cleric,Cleric", "{3}{W}")]
    [InlineData("Cleric,Cleric Wizard", "{2}{W}")]
    [InlineData("Cleric,Rogue,Warrior,Wizard,Wizard", "{W}")]
    [InlineData("Bear,Soldier", "{4}{W}")]
    public void Tazri_costs_less_for_each_creature_in_your_party(string party, string cost)
    {
        var game = Start();
        foreach (var type in party.Split(',', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        Foe(game, type: "Rogue");
        Play(game, "Tazri, Beacon of Unity", cost);
    }

    [Theory]
    [InlineData("{U}{B}{R}{G}", "A|B", "A,B")]
    [InlineData("{8}", "B|D", "B,D")]
    [InlineData("{2}{B}{R}{G}", "C", "C")]
    [InlineData("{2}{2}{R}{G}", "Nobody", "")]
    public void Tazri_finds_two_adventurers_or_Allies_in_six(string mana, string wants, string found)
    {
        var game = Start(new Do(wants, few: true, yes: found != ""));
        var it = Put(game, "Tazri, Beacon of Unity");
        Top(game, Creature("Under"));
        foreach (var (name, type) in new[] { ("X", "Bear"), ("Y", "Soldier"), ("D", "Cleric"), ("C", "Ally"), ("B", "Rogue"), ("A", "Wizard") }) Top(game, Body(name, type: type));
        Assert.False(Offered(game, it, "{1}{B}{R}{G}"));
        Assert.False(Offered(game, it, "{7}"));
        Assert.True(Offered(game, it, mana));
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal((found, "Under"), (HandOf(game), TopOf(game, 1)));
        Assert.Equal(found, string.Join(",", game.P0().Hand.Where(x => game.State.Object(x).IsKnownTo(P1)).Select(x => Called(game, x)).Order()));
    }

    [Theory]
    [InlineData("Forest Forest Ox:4 Elk:2", "4/5", "Forest,Forest,Ox")]
    [InlineData("Ox:3 Elk:2", "3/5", "Ox")]
    [InlineData("Forest Forest", "0/5", "Forest,Forest")]
    public void Goblin_Machinist_grows_by_the_first_nonland_card(string cards, string size, string bottom)
    {
        var game = Start();
        var it = Play(game, "Goblin Machinist", "{4}{R}");
        Only(game, cards);
        Pay(game, it, "{2}{R}");
        Assert.Equal((size, bottom, cards.Split(' ').Length), (PT(game, it), BottomOf(game, bottom.Split(',').Length), Library(game)));
        if (cards.EndsWith("Elk:2")) Assert.Equal("Elk", TopOf(game, 1));
        Turn(game, P1);
        Assert.Equal("0/5", PT(game, it));
    }

    [Fact]
    public void Dreams_of_the_Dead_raises_a_white_or_black_creature_at_a_growing_cost()
    {
        var game = Start(new Do("White"));
        var it = Play(game, "Dreams of the Dead", "{3}{U}");
        var white = Grave(game, Creature("White", cost: "{W}"));
        Grave(game, Creature("Black", cost: "{1}{B}"));
        Grave(game, Creature("Green"));
        Grave(game, Thing("Charm", "{W}", "Enchantment"));
        Grave(game, Creature("Theirs", cost: "{W}"), P1);
        Pay(game, it, "{1}{U}");
        Assert.Equal(("Black,White", Zone.Battlefield), (Offer(game, "target"), In(game, white)));
        Lands(game, "Island", 5);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 2), (In(game, white), Counters(game, white, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 2, 4), (In(game, white), Counters(game, white, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, white));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Library)]
    public void Dreams_of_the_Dead_exiles_its_creature_wherever_it_would_go(Zone to)
    {
        var game = Start(new Do("Black"));
        var it = Put(game, "Dreams of the Dead");
        var black = Grave(game, Creature("Black", cost: "{B}"));
        Pay(game, it, "{1}{U}");
        Dies(game, it);
        game.MoveToZone(black, to);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, black));
    }

    [Theory]
    [InlineData("Mine", "Bear", true, 1)]
    [InlineData("Mine", "Unicorn", true, 2)]
    [InlineData("Mine", "Unicorn", false, 0)]
    public void Emiel_blinks_a_creature_and_blesses_it_for_a_mana(string name, string type, bool yes, int counters)
    {
        var game = Start(new Do(name, yes: yes));
        var it = Play(game, "Emiel the Blessed", "{2}{W}{W}");
        var mine = Mine(game, type: type);
        Foe(game);
        Count(game, mine, "+1/+1", 5);
        Pay(game, it, "{3}", settle: false);
        Assert.Equal("Mine", Offer(game, "target"));
        Pool(game, "{G}");
        Settle(game);
        Assert.Equal((Zone.Battlefield, counters, yes ? 0 : 1), (In(game, mine), Counters(game, mine), game.P0().Pool.Total));
    }

    [Fact]
    public void Emiel_returns_a_stolen_creature_to_its_owner_and_no_token()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Emiel the Blessed");
        var foe = Foe(game);
        Taken(game, foe, P0);
        Pay(game, it, "{3}");
        Assert.Equal(("P1", Zone.Battlefield), (Whose(game, foe), In(game, foe)));
        Cast(game, "Raise the Alarm");
        Wants(game, "Soldier");
        Pool(game, "");
        Pay(game, it, "{3}");
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Foe", "P1", true)]
    [InlineData("Foe", "P1", false)]
    [InlineData("Mine", "P0", true)]
    public void Livio_may_have_a_creature_exiled_and_returns_all_with_aegis_counters(string wants, string whose, bool yes)
    {
        var game = Start(new Do(wants, yes: wants != "Mine" || yes), new Do(yes: yes));
        var it = Play(game, "Livio, Oathsworn Sentinel", "{1}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        if (wants == "Foe") Wants(game, wants, yes: false);
        Pay(game, it, "{1}{W}", "aegis counter on it");
        var target = wants == "Foe" ? foe : mine;
        Assert.Equal(("Foe,Mine", yes ? Zone.Exile : Zone.Battlefield, yes ? 1 : 0), (Offer(game, "target"), In(game, target), Counters(game, target, "aegis")));
        var old = Put(game, Creature("Old"), P1, Zone.Exile);
        var plain = Put(game, Creature("Plain"), P0, Zone.Exile);
        Count(game, old, "aegis", 1);
        Pay(game, it, "{2}{W}{T}", "return all");
        Assert.Equal(("Battlefield,Battlefield,Exile", whose + ",P1"), (Zones(game, target, old, plain), Whose(game, target, old)));
    }

    [Fact]
    public void Glory_shields_your_creatures_from_the_graveyard_alone()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Glory", "{3}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal(("3/3", true, false), (PT(game, it), Has(game, it, "Flying"), Offered(game, it, "{2}{W}")));
        Dies(game, it);
        Pay(game, it, "{2}{W}");
        Assert.Equal((Zone.Graveyard, true, false, false), (In(game, it), Has(game, mine, "ProtectionFromRed"), Has(game, mine, "ProtectionFromBlue"), Has(game, foe, "ProtectionFromRed")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "ProtectionFromRed"));
    }

    [Theory]
    [InlineData("Kraken", true, "Battlefield", "")]
    [InlineData("Serpent", true, "Battlefield", "")]
    [InlineData("Kraken", false, "Library", "top")]
    [InlineData("Bear", true, "Library", "bottom")]
    [InlineData("Bear", false, "Library", "top")]
    public void Kenessos_looks_for_monsters_of_the_deep(string type, bool yes, string zone, string place)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Kenessos, Priest of Thassa", "{1}{U}");
        var card = Top(game, Body("Card", type: type));
        Pay(game, it, "{3}{G}");
        Assert.Equal(zone, Zones(game, card));
        if (place != "") Assert.Equal(card, place == "top" ? game.P0().Library[0] : game.P0().Library[^1]);
        Assert.True(Offered(game, it, "{3}{U}"));
        Assert.False(Offered(game, it, "{4}"));
    }

    [Fact]
    public void Kenessos_puts_a_creature_he_leaves_on_the_bottom_and_scries_for_one_more()
    {
        var game = Start(new Do(no: "battlefield"));
        var it = Put(game, "Kenessos, Priest of Thassa");
        var card = Top(game, Body("Card", type: "Octopus"));
        Pay(game, it, "{3}{U}");
        Assert.Equal(card, game.P0().Library[^1]);
        Cast(game, "Opt");
        Assert.Equal("2", Scried(game));
    }

    [Theory]
    [InlineData("{3}", 0)]
    [InlineData("{W}{W}{U}", 0)]
    [InlineData("{1}{W}{U}", 0)]
    [InlineData("{W}{U}{B}", 1)]
    public void Paragon_of_Modernity_keeps_a_counter_for_three_colors(string mana, int counters)
    {
        var game = Start();
        var it = Play(game, "Paragon of Modernity", "{4}");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it, "{2}"));
        Assert.True(Offered(game, it, mana));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("3/3", counters), (PT(game, it), Counters(game, it)));
        Turn(game, P1);
        Assert.Equal(counters == 1 ? "3/3" : "2/2", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jetmirs_Fixer_keeps_a_counter_for_Treasure_mana(bool treasure)
    {
        var game = Start(new Do(says: "Green"));
        var it = Play(game, "Jetmir's Fixer", "{R}{G}");
        Cast(game, "Strike It Rich");
        var token = Tokens(game).Single().Id;
        if (!treasure) Tire(game, token);
        Pool(game, treasure ? "{R}" : "{R}{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("3/3", treasure ? 1 : 0, treasure ? 0 : 1), (PT(game, it), Counters(game, it), Tokens(game).Count));
        Turn(game, P1);
        Assert.Equal(treasure ? "3/3" : "2/2", PT(game, it));
        Assert.False(Offered(game, it, "{R}"));
    }

    [Fact]
    public void Great_Hall_of_the_Biblioplex_becomes_a_Wizard_for_good()
    {
        var game = Start();
        var it = PlayLand(game, "Great Hall of the Biblioplex");
        Assert.Equal("C", TapsFor(game, it));
        var trick = Held(game, Trick("{R}"));
        var bear = Held(game, Creature("Ox", cost: "{R}"));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((true, false), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == trick), game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bear)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == trick), P0);
        Settle(game);
        Assert.Equal((19, true), (Life(game), Tapped(game, it)));
        Pay(game, it, "{5}", "wizard");
        Assert.Equal("2/4 Colorless Creature Land Wizard", Looks(game, it));
        Spell(game, "{U}");
        Spell(game, "{U}", "Sorcery");
        Assert.Equal("4/4", PT(game, it));
        Spell(game, "{U}", "Artifact");
        As(game, Trick("{U}", "Instant"), "{U}", by: P1);
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it, "{5}", "wizard");
        Spell(game, "{U}");
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("2/4 Colorless Creature Land Wizard", Looks(game, it));
    }

    [Theory]
    [InlineData("Ox", false, 1, 21)]
    [InlineData("Rite", false, 0, 20)]
    [InlineData("Ox", true, 0, 20)]
    public void Scavenging_Ooze_grows_on_creature_cards(string wants, bool gone, int counters, int life)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Scavenging Ooze", "{1}{G}");
        ObjectId[] cards = [Grave(game, Creature("Ox"), P1), Grave(game, Trick(name: "Rite"))];
        Pay(game, it, "{G}", settle: false);
        var target = cards[wants == "Ox" ? 0 : 1];
        if (gone) game.MoveToZone(target, Zone.Hand);
        Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Exile, counters, life), (In(game, target), Counters(game, it), Life(game)));
    }

    [Theory]
    [InlineData(true, "P0")]
    [InlineData(false, "P1")]
    public void Goblin_Festival_goes_over_on_a_lost_flip(bool won, string whose)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Goblin Festival", "{1}{R}");
        var foe = Foe(game);
        Coin(game, won);
        Pay(game, it, "{2}");
        Assert.Equal((19, whose), (Life(game, P1), Whose(game, it)));
        if (won) return;
        Assert.False(Offered(game, it, "{2}"));
        Wants(game, "Foe", P1);
        Coin(game, false);
        Pay(game, it, "{2}", by: P1);
        Assert.Equal((1, "P0"), (Damage(game, foe), Whose(game, it)));
    }

    [Theory]
    [InlineData("Island,Island,Plains", "2/2")]
    [InlineData("Tundra,Mountain,Forest", "4/4")]
    [InlineData("Mutavault", "")]
    public void Hiveheart_Shaman_makes_an_Insect_of_your_basic_land_types(string lands, string size)
    {
        var game = Start();
        foreach (var land in lands.Split(',')) Tire(game, Put(game, land));
        Put(game, "Swamp", P1);
        var it = Play(game, "Hiveheart Shaman", "{3}{G}");
        if (lands == "Mutavault")
        {
            Pay(game, it, "{5}{G}");
            Assert.Equal("1/1 Green Creature Insect", Made(game));
            return;
        }
        OnlyAsASorcery(game, it, "{5}{G}");
        Pay(game, it, "{5}{G}");
        var token = Tokens(game).Single().Id;
        var types = lands.StartsWith("Tundra") ? 4 : 2;
        Assert.Equal(($"{types + 1}/{types + 1} Green Creature Insect", types), (Looks(game, token), Counters(game, token)));
        _ = size;
    }

    [Theory]
    [InlineData("Forest", true, "Plains")]
    [InlineData("Plains", true, "Forest")]
    [InlineData("Plains", false, "")]
    public void Hiveheart_Shaman_fetches_a_basic_land_of_a_new_type(string have, bool yes, string found)
    {
        var game = Start(new Do("Plains|Forest|Mutavault", yes: yes, few: !yes));
        var it = Put(game, "Hiveheart Shaman");
        Put(game, have);
        Only(game, "Plains Mutavault Forest Plains");
        Declare(game, it);
        if (!yes) Assert.Equal(4, Library(game));
        else Assert.Equal((1, 3), (game.State.Battlefield.Count(x => x.Card.Name == found), Library(game)));
    }

    [Fact]
    public void Rocket_Launcher_fires_as_often_as_you_pay_and_is_destroyed()
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Rocket Launcher", "{4}");
        Assert.False(Offered(game, it, "{2}"));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{2}"));
        Begin(game, Step.End, P1);
        Turn(game, P0);
        var foe = Foe(game);
        Pay(game, it, "{2}");
        Wants(game, "Foe");
        Pay(game, it, "{2}");
        Assert.Equal((19, 1, Zone.Battlefield), (Life(game, P1), Damage(game, foe), In(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Elrond_Moon_Reader_blinks_two_and_draws_once_a_turn()
    {
        var game = Start(new Do("Mine|Stolen"));
        var it = Play(game, "Elrond, Moon-Reader", "{2}{U}");
        var (mine, stolen, third) = (Mine(game), Foe(game, name: "Stolen"), Stone(game));
        Taken(game, stolen, P0);
        Count(game, mine, "+1/+1", 1);
        Foe(game);
        Put(game, "Forest");
        Tire(game, game.State.Battlefield.Single(x => x.Card.Name == "Forest").Id);
        Pay(game, it, "{5}{U}{U}");
        Assert.Equal(("Exile,Exile,Battlefield", 1, "Mine,Stolen,Stone"), (Zones(game, mine, stolen, third), Hand(game), Offer(game, "target")));
        Use(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal(1, Hand(game));
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield", "P0,P1", 0), (Zones(game, mine, stolen), Whose(game, mine, stolen), Counters(game, mine)));
        Turn(game, P1);
        Put(game, "Llanowar Elves");
        game.Emit(new SummoningSicknessCleared(P0));
        Makes(game, game.State.Battlefield.Single(x => x.Card.Name == "Llanowar Elves").Id, Color.Green);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(1, false)]
    public void Golden_Guardian_returns_as_Gold_Forge_Garrison_when_it_dies_this_turn(int power, bool dies)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Golden Guardian // Gold-Forge Garrison", "{4}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Defender")));
        var mine = Mine(game, power, 9);
        Foe(game);
        Pay(game, it, "{2}");
        Assert.Equal(("Mine", 4), (Offer(game, "target"), Damage(game, mine)));
        if (!dies)
        {
            Turn(game, P1);
            Dies(game, it);
            Assert.Equal(Zone.Graveyard, In(game, it));
            return;
        }
        Assert.Equal((Zone.Battlefield, "Colorless Land", "P0"), (In(game, it), Looks(game, it), Whose(game, it)));
        Assert.Equal("BBGGRRUUWW", string.Concat("WUBRG".Select(x => { game.Emit(new Untapped(it)); return Makes(game, it, Colors.OfSymbol(x.ToString())); }).SelectMany(x => x).Order()));
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{T}", "golem");
        Assert.Equal("4/4 Colorless Artifact Creature Golem", Made(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Aetherling_slips_away_until_the_end_step(bool gone)
    {
        var game = Start();
        var it = Play(game, "Aetherling", "{4}{U}{U}");
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{U}", "exile", settle: false);
        if (gone) game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(gone ? Zone.Exile : Zone.Battlefield, In(game, it));
        if (gone) return;
        Assert.Equal("4/5", PT(game, it));
        Turn(game, P1);
        Turn(game, P0);
        var foe = Foe(game);
        Pay(game, it, "{1}", "+1/-1");
        Pay(game, it, "{1}", "+1/-1");
        Pay(game, it, "{1}", "-1/+1");
        Assert.Equal("5/4", PT(game, it));
        Pay(game, it, "{U}", "blocked");
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("Arms Race", "{3}{R}", "{3}{R}", true)]
    [InlineData("Arms Race", "{3}{R}", "{3}{R}", false)]
    [InlineData("Planebound Accomplice", "{2}{R}", "{R}", true)]
    [InlineData("Planebound Accomplice", "{2}{R}", "{R}", false)]
    public void Arms_Race_and_Planebound_Accomplice_lend_a_card_for_a_turn(string name, string cost, string price, bool yes)
    {
        var artifact = name == "Arms Race";
        var game = Start(new Do("Golem|Walker", yes: yes, few: !yes));
        var it = Play(game, name, cost);
        var golem = Held(game, Golem());
        var walker = Held(game, "Chandra, Pyromaster");
        var card = artifact ? golem : walker;
        Wants(game, "Golem|Chandra, Pyromaster", yes: yes, few: !yes);
        if (!yes) Wants(game, "Nobody", yes: false, few: true);
        Pay(game, it, price);
        Assert.Equal(yes ? Zone.Battlefield : Zone.Hand, In(game, card));
        Assert.Equal(Zone.Hand, In(game, artifact ? walker : golem));
        if (!yes) return;
        if (artifact) Assert.Equal("Golem", Declare(game, golem));
        else
        {
            Assert.Equal(4, Loyalty(game, walker));
            Dies(game, it);
        }
        game.Emit(new CombatEnded());
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Theory]
    [InlineData("Arms Race")]
    [InlineData("Planebound Accomplice")]
    public void Arms_Race_and_Planebound_Accomplice_forget_a_card_that_left(string name)
    {
        var game = Start(new Do("Golem|Chandra, Pyromaster"));
        var it = Put(game, name);
        var card = name == "Arms Race" ? Held(game, Golem()) : Held(game, "Chandra, Pyromaster");
        Pay(game, it, name == "Arms Race" ? "{3}{R}" : "{R}");
        game.MoveToZone(card, Zone.Exile);
        game.MoveToZone(card, Zone.Battlefield, P0);
        Settle(game);
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deep_Spawn_hides_in_its_shell_and_mills_to_stay(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Deep Spawn", "{5}{U}{U}{U}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Trample")));
        Pay(game, it, "{U}");
        Assert.Equal((true, true), (Has(game, it, "Shroud"), Tapped(game, it)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((false, true), (Has(game, it, "Shroud"), Tapped(game, it)));
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Go(game, Step.Upkeep);
        Assert.Equal(yes ? (Zone.Battlefield, 2) : (Zone.Graveyard, 1), (In(game, it), Buried(game)));
        if (!yes) return;
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Xantcha_serves_an_opponent_who_must_attack_others_and_bleeds_for_any_player()
    {
        var game = Start();
        var it = Play(game, "Xantcha, Sleeper Agent", "{1}{B}{R}");
        Assert.Equal(("P1", "5/5"), (Whose(game, it), PT(game, it)));
        Pay(game, it, "{3}");
        Assert.Equal(("20:18", 1, 0), (Lives(game), Hand(game), Hand(game, P1)));
        Pay(game, it, "{3}", by: P1);
        Assert.Equal(("20:16", 1, 1), (Lives(game), Hand(game), Hand(game, P1)));
        var walker = Walker(game);
        Turn(game, P1);
        Assert.Equal("", Declare(game, it));
        Strike(game);
        Assert.Equal((20, 5), (Life(game), Loyalty(game, walker)));
        Taken(game, it, P0);
        Turn(game, P0);
        Assert.Equal("Xantcha, Sleeper Agent", Declare(game));
    }

    [Theory]
    [InlineData("Ox", Zone.Battlefield)]
    [InlineData("Forest", Zone.Battlefield)]
    public void Fire_Lord_Ozai_plays_a_card_of_an_opponents_library_for_free(string card, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Fire Lord Ozai", "{3}{B}");
        var top = card == "Ox" ? Top(game, Creature("Ox", cost: "{5}{G}{G}"), P1) : Top(game, card, P1);
        Pay(game, it, "{6}");
        Assert.Equal((Zone.Exile, 40), (In(game, top), Library(game)));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var play = game.LegalActions(P0).Single(x => x is CastSpell cast && cast.Card == top || x is PlayLand land && land.Card == top);
        game.Take(play, P0);
        Settle(game);
        Assert.Equal((zone, "P0"), (In(game, top), Whose(game, top)));
    }

    [Fact]
    public void Fire_Lord_Ozai_lends_the_card_for_a_turn_and_burns_a_creature_for_mana()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Fire Lord Ozai", "{3}{B}");
        var mine = Mine(game, 3, 1);
        var top = Top(game, Trick("{W}", "Instant"), P1);
        Pay(game, it, "{6}");
        Turn(game, P1);
        Assert.Equal((false, false), (CanCast(game, top), CanCast(game, top, P1)));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal((Zone.Graveyard, 3), (In(game, mine), game.P0().Pool.Of(Color.Red)));
        Blocks(game);
        Assert.Equal(3, game.P0().Pool.Of(Color.Red));
    }

    [Theory]
    [InlineData("Mine", "Ox", "Exile,Battlefield,Battlefield")]
    [InlineData("Walker", "Chandra, Pyromaster", "Battlefield,Exile,Battlefield")]
    public void Identity_Echo_trades_a_creature_or_planeswalker_for_the_next_in_the_library(string wants, string found, string zones)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Identity Echo", "{2}{R}");
        var (mine, walker) = (Mine(game), Walker(game));
        Foe(game);
        Stone(game);
        Top(game, "Elvish Mystic");
        var card = found == "Ox" ? Top(game, Creature("Ox")) : Top(game, found);
        Top(game, "Divination");
        Top(game, "Sol Ring");
        OnlyAsASorcery(game, it, "{3}{R}");
        Pay(game, it, "{3}{R}");
        Assert.Equal((zones, "Mine,Walker"), (Zones(game, mine, walker, card), Offer(game, "target")));
        Assert.Equal(("Elvish Mystic", "Divination,Sol Ring", 43), (TopOf(game, 1), BottomOf(game, 2), Library(game)));
    }

    [Fact]
    public void Jetfire_converts_adapts_and_converts_back_for_mana()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Jetfire, Ingenious Scientist // Jetfire, Air Guardian", "{4}{U}");
        Assert.Equal(("3/4 Blue Artifact Creature Robot", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("remove", StringComparison.OrdinalIgnoreCase));
        Count(game, it, "+1/+1", 1);
        Pool(game, "");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("remove", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((0, 1, "3/4 Blue Artifact Creature Vehicle"), (Counters(game, it), game.P0().RestrictedList.Sum(x => x.Amount), Looks(game, it)));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 1)]
    public void Jetfire_Air_Guardian_converts_and_adapts_three(int had, int counters)
    {
        var game = Start();
        var it = Way(game, "Jetfire, Ingenious Scientist // Jetfire, Air Guardian", "{3}{U}", "converted");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("3/4 Blue Artifact Creature Vehicle", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        Turn(game, P0);
        Count(game, it, "+1/+1", had);
        Pay(game, it, "{U}{U}{U}");
        Assert.Equal(($"{3 + counters}/{4 + counters} Blue Artifact Creature Robot", counters), (Looks(game, it), Counters(game, it)));
    }

    [Fact]
    public void Jetfire_spends_its_counters_on_artifact_mana()
    {
        var game = Start(new Do("P0", number: 3));
        var it = Put(game, "Jetfire, Ingenious Scientist // Jetfire, Air Guardian");
        var golem = Put(game, Golem(), P0);
        Count(game, it, "+1/+1", 2);
        Count(game, golem, "+1/+1", 1);
        var (ring, trick) = (Held(game, "Sol Ring"), Held(game, Trick()));
        Pool(game, "");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("remove", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(("0,0", "3/4 Blue Artifact Creature Vehicle"), (Counted(game, "+1/+1", it, golem), Looks(game, it)));
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((true, false), (casts.Contains(ring), casts.Contains(trick)));
    }

    [Fact]
    public void Nullhide_Ferox_loses_its_shell_when_any_player_pays()
    {
        var game = Start(null, new Do("Nullhide Ferox"));
        var it = Play(game, "Nullhide Ferox", "{2}{G}{G}");
        var (trick, ox) = (Held(game, Trick()), Held(game, Creature("Ox")));
        Assert.Equal(("6/6", "Hexproof", false, true), (PT(game, it), Kw(game, it), CanCast(game, trick), CanCast(game, ox)));
        var shock = Held(game, "Shock", P1);
        Assert.True(CanCast(game, Held(game, Trick(type: "Instant"), P1), P1));
        As(game, shock, "{R}", by: P1, settle: false);
        Assert.DoesNotContain("Ferox", Offer(game, "target", P1));
        Settle(game);
        Pay(game, it, "{2}", by: P1);
        Assert.Equal(("", true, false), (Kw(game, it), CanCast(game, trick), Offered(game, it, "{2}")));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(2, Damage(game, it));
        Turn(game, P1);
        Assert.Equal(("Hexproof", false), (Kw(game, it), CanCast(game, trick)));
    }

    [Theory]
    [InlineData("P1", Zone.Battlefield)]
    [InlineData("P0", Zone.Graveyard)]
    public void Nullhide_Ferox_discarded_by_an_opponent_comes_into_play(string by, Zone zone)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Held(game, "Nullhide Ferox");
        if (by == "P1") Turn(game, P1);
        As(game, "Mind Rot", "{2}{B}", by: by == "P0" ? P0 : P1);
        Assert.Equal(zone, In(game, it));
    }

    // ---- Lands that become creatures ----

    /// <summary>It attacks in the next turn of yours after being woken in it, and is a land again in the turn after.</summary>
    static ObjectId Waken(Game game, string name, string mana, string looks, string text = "until end of turn", int times = 1)
    {
        var it = PlayLand(game, name);
        game.Emit(new SummoningSicknessCleared(P0));
        for (var i = 0; i < times; i++)
        {
            Tire(game, it);
            Pay(game, it, mana, text);
        }
        if (Called(game, it) is "Hive of the Eye Tyrant" or "Den of the Bugbear") game.Emit(new Untapped(it));
        Assert.Equal(looks, Looks(game, it));
        return it;
    }

    static void Sleeps(Game game, ObjectId it)
    {
        Turn(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Theory]
    [InlineData("Hive of the Eye Tyrant", 1, false)]
    [InlineData("Hive of the Eye Tyrant", 2, true)]
    [InlineData("Den of the Bugbear", 1, false)]
    [InlineData("Den of the Bugbear", 2, true)]
    public void Hive_of_the_Eye_Tyrant_and_Den_of_the_Bugbear_enter_tapped_beside_two_lands(string name, int lands, bool tapped)
    {
        var game = Start();
        Lands(game, "Forest", lands);
        Lands(game, "Forest", 3, P1);
        var it = PlayLand(game, name);
        Assert.Equal((tapped, name.StartsWith("Hive") ? "B" : "R"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Hive_of_the_Eye_Tyrant_exiles_a_card_of_the_defender_as_it_attacks()
    {
        var game = Start(new Do("Ox|Rite"));
        var (ox, rite, own) = (Grave(game, Creature("Ox"), P1), Grave(game, Trick(name: "Rite"), P1), Grave(game, Creature("Own")));
        var it = Waken(game, "Hive of the Eye Tyrant", "{3}{B}", "3/3 Black Creature Land Beholder");
        Assert.True(Has(game, it, "Menace"));
        Declare(game, it);
        Assert.Equal(("Exile,Graveyard,Graveyard", "Ox,Rite"), (Zones(game, ox, rite, own), Offer(game, "target")));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
        Sleeps(game, it);
        Assert.False(Has(game, it, "Menace"));
    }

    [Theory]
    [InlineData("Lavaclaw Reaches")]
    [InlineData("Restless Spire")]
    [InlineData("Raging Ravine")]
    public void This_land_enters_tapped(string name)
    {
        var game = Start();
        Assert.True(Tapped(game, PlayLand(game, name)));
    }

    [Fact]
    public void Lavaclaw_Reaches_breathes_fire_when_awake()
    {
        var game = Start(new Do(number: 3));
        var it = Waken(game, "Lavaclaw Reaches", "{1}{B}{R}", "2/2 Black Red Creature Land Elemental");
        Assert.Equal("BR", TapsFor(game, it));
        Pay(game, it, "{3}", "{x}", x: true);
        Assert.Equal("5/2", PT(game, it));
        Pay(game, it, "{3}", "{x}", x: true);
        Assert.Equal("8/2", PT(game, it));
        Sleeps(game, it);
        Assert.False(Offered(game, it, "{3}", "{x}"));
    }

    [Fact]
    public void Restless_Spire_strikes_first_in_your_turn_and_scries()
    {
        var game = Start();
        var it = Waken(game, "Restless Spire", "{U}{R}", "2/1 Blue Red Creature Land Elemental");
        Assert.Equal("RU", TapsFor(game, it));
        Assert.True(Has(game, it, "FirstStrike"));
        game.Emit(new Untapped(it));
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal("1", Scried(game));
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, foe));
        Sleeps(game, it);
        Pay(game, it, "{U}{R}", "until end of turn");
        Assert.Equal(("2/1", false), (PT(game, it), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Den_of_the_Bugbear_brings_a_Goblin_along_for_each_activation(int times)
    {
        var game = Start();
        var it = Waken(game, "Den of the Bugbear", "{3}{R}", "3/2 Red Creature Land Goblin", times: times);
        Declare(game, it);
        Assert.Equal((times, times), (Tokens(game).Count, Tokens(game).Count(x => x.Attacking && x.Tapped && Looks(game, x.Id) == "1/1 Red Creature Goblin")));
        Strike(game);
        Assert.Equal(17 - times, Life(game, P1));
        Sleeps(game, it);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Raging_Ravine_keeps_a_counter_for_each_attack_and_activation(int times)
    {
        var game = Start();
        var it = Waken(game, "Raging Ravine", "{2}{R}{G}", "3/3 Red Green Creature Land Elemental", times: times);
        Assert.Equal("GR", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Strike(game);
        Assert.Equal((times, 17 - times), (Counters(game, it), Life(game, P1)));
        Sleeps(game, it);
        Assert.Equal(times, Counters(game, it));
        Turn(game, P0);
        Pay(game, it, "{2}{R}{G}", "until end of turn");
        Assert.Equal($"{3 + times}/{3 + times}", PT(game, it));
    }

    // ---- Costs and crowds ----

    [Theory]
    [InlineData(0, "{3}{R}{G}")]
    [InlineData(3, "{R}{G}")]
    [InlineData(9, "{R}{G}")]
    public void Agatha_cheapens_the_abilities_of_your_creatures_by_her_power(int counters, string price)
    {
        var game = Start();
        var it = Play(game, "Agatha of the Vile Cauldron", "{R}{G}");
        Count(game, it, "+1/+1", counters);
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, price, "other creatures");
        Assert.Equal(("3/3", "Haste,Trample", "2/2", $"{1 + counters}/{1 + counters}"), (PT(game, mine), All(game, mine, "Haste", "Trample"), PT(game, foe), PT(game, it)));
        Assert.Equal("", All(game, it, "Haste", "Trample"));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Agatha_leaves_one_mana_of_a_cost_and_what_is_no_creature_of_yours()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Agatha of the Vile Cauldron");
        Count(game, it, "+1/+1", 4);
        var (mole, theirs, ring, guildmage) = (Put(game, "Drillworks Mole"), Put(game, "Drillworks Mole", P1), Put(game, "Mirage Mirror"), Put(game, "Simic Guildmage"));
        Assert.Equal((false, true), (Offered(game, mole, ""), Offered(game, mole, "{1}")));
        Assert.Equal((false, true), (Offered(game, theirs, "{1}", by: P1), Offered(game, theirs, "{2}", by: P1)));
        Assert.Equal((false, true), (Offered(game, ring, "{1}"), Offered(game, ring, "{2}")));
        Foe(game);
        Mine(game);
        Assert.Equal((false, true), (Offered(game, guildmage, "{1}", "counter"), Offered(game, guildmage, "{G}", "counter")));
    }

    [Fact]
    public void Ezuri_regenerates_another_Elf_and_overruns_with_them()
    {
        var game = Start(new Do("Elf"));
        var it = Play(game, "Ezuri, Renegade Leader", "{1}{G}{G}");
        var (elf, bear, theirs) = (Mine(game, name: "Elf", type: "Elf"), Mine(game), Foe(game, name: "Theirs", type: "Elf"));
        Pay(game, it, "{G}", "regenerate");
        Assert.Equal("Elf,Theirs", Offer(game, "target"));
        Smash(game, elf);
        Assert.Equal((Zone.Battlefield, true), (In(game, elf), Tapped(game, elf)));
        Pay(game, it, "{2}{G}{G}{G}", "+3/+3");
        Assert.Equal(("5/5 Trample", "5/5 Trample", "2/2", "2/2"), (Is(game, it), Is(game, elf), Is(game, bear), Is(game, theirs)));
        Assert.Equal("2/2", Is(game, Mine(game, name: "Late", type: "Elf")));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, elf));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(3, 0, false)]
    [InlineData(4, 0, true)]
    [InlineData(0, 5, false)]
    public void Rhonas_fights_only_beside_another_strong_creature(int mine, int theirs, bool can)
    {
        var game = Start();
        var it = Play(game, "Rhonas the Indomitable", "{2}{G}");
        Assert.Equal(("5/5", "Deathtouch,Indestructible"), (PT(game, it), Kw(game, it)));
        if (mine > 0) Mine(game, mine, 4);
        if (theirs > 0) Foe(game, theirs, 4, "Brute");
        var foe = Foe(game);
        Assert.Equal(can, Declare(game, it) != "");
        Strike(game);
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(can ? "Rhonas the Indomitable" : "", Blocks(game, (it, foe)));
    }

    [Fact]
    public void Rhonas_strengthens_another_creature_until_he_may_attack()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Rhonas the Indomitable");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{2}{G}");
        Assert.Equal(("Foe,Mine", "4/2 Trample", "2/2"), (Offer(game, "target"), Is(game, mine), Is(game, foe)));
        Assert.Equal("Rhonas the Indomitable", Declare(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Chronatog_grows_for_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Chronatog", "{1}{U}");
        var second = Put(game, "Chronatog");
        Pay(game, it);
        Assert.Equal(("4/5", false, true, 1), (PT(game, it), Offered(game, it), Offered(game, second), game.TurnsToSkip.GetValueOrDefault(P0)));
        Turn(game, P1);
        Assert.Equal(("1/2", true), (PT(game, it), Offered(game, it)));
        Assert.Equal("P1,P0", NextTurns(game, 2));
    }

    /// <summary>Who takes the next turns, as the game plays them.</summary>
    static string NextTurns(Game game, int turns)
    {
        var before = game.Log.OfType<TurnBegan>().Count();
        typeof(Game).GetMethod("RunTurns", Hidden).Invoke(game, [1000, (int?)game.State.Turn + turns, false]);
        return string.Join(",", game.Log.OfType<TurnBegan>().Skip(before).Select(x => "P" + x.Player.Value));
    }

    [Fact]
    public void Cephalid_Retainer_taps_what_cannot_fly()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Cephalid Retainer", "{2}{U}{U}");
        var (foe, flyer) = (Foe(game), Foe(game, name: "Flyer", keywords: "Flying"));
        Pay(game, it, "{U}{U}");
        Assert.Equal(("Cephalid Retainer,Foe", true, false), (Offer(game, "target"), Tapped(game, foe), Tapped(game, flyer)));
    }

    [Theory]
    [InlineData("Gideon of the Trials", "P0", true)]
    [InlineData("Gideon of the Trials", "P1", false)]
    [InlineData("Chandra, Pyromaster", "P0", false)]
    public void Companion_of_the_Trials_untaps_a_creature_beside_a_Gideon(string walker, string whose, bool can)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Companion of the Trials", "{2}{W}");
        var foe = Foe(game);
        Tire(game, foe);
        Assert.False(Offered(game, it, "{1}{W}"));
        Put(game, walker, whose == "P0" ? P0 : P1);
        Assert.Equal((can, true), (Offered(game, it, "{1}{W}"), Has(game, it, "Flying")));
        if (!can) return;
        Pay(game, it, "{1}{W}");
        Assert.False(Tapped(game, foe));
    }

    // ---- What tapping alone does ----

    [Fact]
    public void Rotating_Fireplace_burns_brighter_as_time_passes()
    {
        var game = Start(new Do(says: "add"));
        var it = Play(game, "Rotating Fireplace", "{3}");
        Assert.Equal((true, 1), (Tapped(game, it), Counters(game, it, "time")));
        Assert.Null(Makes(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("C", Makes(game, it));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{4}", "time travel");
        Pay(game, it, "{4}{T}", "time travel");
        Assert.Equal(2, Counters(game, it, "time"));
        game.Emit(new Untapped(it));
        Assert.Equal("CC", Makes(game, it));
        game.Emit(new Untapped(it));
        Wants(game, "", says: "remove");
        Pay(game, it, "{4}{T}", "time travel");
        Assert.Equal(1, Counters(game, it, "time"));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("Mutavault", "")]
    [InlineData("Plains", "W")]
    [InlineData("Plains|Blood Crypt", "BRW")]
    [InlineData("Vivid Crag", "BGRUW")]
    [InlineData("Exotic Orchard", "G")]
    public void Exotic_Orchard_makes_the_colors_of_their_lands(string lands, string colors)
    {
        var game = Start();
        foreach (var land in lands.Split('|', StringSplitOptions.RemoveEmptyEntries)) Tire(game, Put(game, land, P1));
        if (lands == "Exotic Orchard") Put(game, "Forest");
        else Put(game, "Island");
        var it = PlayLand(game, "Exotic Orchard");
        Assert.Equal(colors, TapsFor(game, it));
    }

    [Fact]
    public void Auriok_Windwalker_moves_an_Equipment_of_yours()
    {
        var game = Start(new Do("Bonesplitter|Mine"));
        var it = Play(game, "Auriok Windwalker", "{3}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        var (gear, theirs) = (Put(game, "Bonesplitter"), Put(game, "Short Sword", P1));
        Stone(game);
        Fix(game, gear, it);
        Pay(game, it, "{T}", settle: false);
        Assert.Equal(["Bonesplitter", "Auriok Windwalker,Mine"], Of(game).Asked.OfType<ChooseTargets>().TakeLast(2).Select(x => string.Join(",", x.Candidates.Select(c => Name(game.State, c)).Order())));
        Settle(game);
        Assert.Equal((mine, "4/2", "2/3", null, true), (On(game, gear), PT(game, mine), PT(game, it), On(game, theirs), Has(game, it, "Flying")));
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 18)]
    public void Trap_Runner_blocks_an_attacker_by_itself(bool trample, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Trap Runner", "{2}{W}{W}");
        var mine = Mine(game);
        Turn(game, P1);
        var (foe, blocked) = (Foe(game, keywords: trample ? "Trample Unblockable" : "Unblockable"), Foe(game, name: "Blocked"));
        Combat(game, Step.BeginCombat, [foe, blocked]);
        Combat(game, Step.DeclareAttackers, [foe, blocked]);
        Assert.False(Offered(game, it));
        Blocks(game, (mine, blocked));
        Pay(game, it, "{T}");
        Assert.Equal("Foe", Offer(game, "target"));
        Strike(game);
        Assert.Equal((life, Zone.Battlefield), (Life(game), In(game, it)));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Tam_shields_each_creature_from_its_own_colors()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var it = Play(game, "Tam, Mindful First-Year", "{1}{U}");
        var (mine, grey) = (Mine(game, cost: "{R}"), Put(game, Golem(), P0));
        string Aims(string card)
        {
            var spell = As(game, card, card == "Shock" ? "{R}" : "{1}{B}", by: P1, settle: false);
            var offer = Offer(game, "target", P1);
            game.MoveToZone(spell, Zone.Exile);
            game.ResolveStack();
            return offer;
        }
        Assert.Equal("Golem,P0,P1,Tam, Mindful First-Year", Aims("Shock"));
        Assert.Equal("Golem,Mine,Tam, Mindful First-Year", Aims("Doom Blade"));
        Pay(game, it, "{T}");
        Assert.Equal("2/2 White Blue Black Red Green Creature Bear", Looks(game, mine));
        Assert.DoesNotContain("Mine", Aims("Shock"));
        Cast(game, "Giant Growth");
        Assert.Equal("5/5", PT(game, mine));
        Turn(game, P1);
        Assert.Equal(("2/2 Red Creature Bear", "2/2 Colorless Artifact Creature Golem"), (Looks(game, mine), Looks(game, grey)));
    }

    [Fact]
    public void Panoptic_Projektor_cheapens_the_next_face_down_creature_and_doubles_its_reveal()
    {
        var game = Start();
        var it = Play(game, "Panoptic Projektor", "{4}");
        Pay(game, it, "{T}");
        var (first, second) = (Held(game, "Aven Farseer"), Held(game, "Battering Craghorn"));
        Put(game, "Plains");
        Tire(game, game.State.Battlefield.Single(x => x.Card.Name == "Plains").Id);
        Assert.True(For(game, second, "", "face down"));
        Assert.False(Castable(game, second, "{2}"));
        As(game, second, "", "face down");
        var third = Held(game, "Echo Tracer");
        Assert.Equal((false, true), (For(game, third, "{2}", "face down"), For(game, third, "{3}", "face down")));
        As(game, first, "{1}{W}");
        Unmask(game, second, "{1}{R}{R}");
        Assert.Equal(2, Counters(game, first));
    }

    [Fact]
    public void Panoptic_Projektor_forgets_its_discount_by_the_next_turn()
    {
        var game = Start();
        var it = Put(game, "Panoptic Projektor");
        var card = Held(game, "Echo Tracer");
        Pay(game, it, "{T}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true), (For(game, card, "{2}", "face down"), For(game, card, "{3}", "face down")));
    }

    [Fact]
    public void Bloodline_Keeper_breeds_Vampires_and_becomes_their_lord()
    {
        var game = Start();
        var it = Play(game, "Bloodline Keeper // Lord of Lineage", "{2}{B}{B}");
        Assert.Equal("3/3 Flying", Is(game, it));
        for (var i = 0; i < 4; i++)
        {
            Assert.False(Offered(game, it, "{B}", "transform"));
            Pay(game, it, "{T}", "create");
            game.Emit(new Untapped(it));
        }
        Assert.Equal(4, Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Black Creature Vampire" && Has(game, x.Id, "Flying")));
        var foe = Foe(game, type: "Vampire");
        Pay(game, it, "{B}", "transform");
        Assert.Equal(("5/5 Black Creature Vampire", true, "2/2"), (Looks(game, it), Has(game, it, "Flying"), PT(game, foe)));
        Assert.All(Tokens(game), x => Assert.Equal("4/4", PT(game, x.Id)));
        Pay(game, it, "{T}", "create");
        Assert.Equal(5, Tokens(game).Count(x => Looks(game, x.Id) == "4/4 Black Creature Vampire" && Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(0, "1/1", 0)]
    [InlineData(2, "3/3", 2)]
    public void Daru_Stinger_stings_an_attacker_or_blocker_by_its_counters(int soldiers, string size, int damage)
    {
        var game = Start(new Do("Soldier|Foe"));
        for (var i = 0; i < soldiers; i++) Held(game, Body("Soldier", type: "Soldier"));
        Held(game, Body("Ox", type: "Ox"));
        var it = Play(game, "Daru Stinger", "{3}{W}");
        Assert.Equal((size, soldiers), (PT(game, it), Counters(game, it)));
        var (foe, idle, mine) = (Foe(game, 2, 9), Foe(game, name: "Idle"), Mine(game, 2, 9));
        Assert.False(Offered(game, it));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Pay(game, it, "{T}");
        Assert.Equal(("Foe,Mine", damage, 0), (Offer(game, "target"), Damage(game, foe), Damage(game, idle)));
    }

    [Theory]
    [InlineData("P1", "20:19", "20:14")]
    [InlineData("P0", "19:20", "14:20")]
    public void Stuffy_Doll_passes_what_it_suffers_to_the_chosen_player(string chosen, string lives, string later)
    {
        var game = Start(new Do(chosen, says: chosen == "P1" ? "B" : "A"));
        var it = Play(game, "Stuffy Doll", "{5}");
        Assert.Equal("0/1 Indestructible", Is(game, it));
        Pay(game, it, "{T}");
        Assert.Equal((lives, 1, Zone.Battlefield), (Lives(game), Damage(game, it), In(game, it)));
        Hit(game, Foe(game), it, 5);
        Assert.Equal((later, Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Time_Vault_takes_an_extra_turn_for_a_skipped_one(bool skip)
    {
        var game = Start(new Do(yes: skip));
        var it = Play(game, "Time Vault", "{2}");
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal([P0], game.ExtraTurns);
        if (!skip)
        {
            Assert.Equal("P0,P1,P0,P1", NextTurns(game, 4));
            Assert.True(Tapped(game, it));
            return;
        }
        Assert.Equal("P1", NextTurns(game, 1));
        Assert.False(Tapped(game, it));
        Assert.Equal("P0,P1", NextTurns(game, 2));
    }

    [Fact]
    public void Staff_of_Eden_raises_a_legend_and_draws_for_what_is_not_yours()
    {
        var game = Start(new Do("Akroma, Angel of Wrath"));
        var legend = Grave(game, "Akroma, Angel of Wrath", P1);
        Grave(game, Creature("Ox"), P1);
        Grave(game, "Staff of Eden, Vault's Key");
        var it = Play(game, "Staff of Eden, Vault's Key", "{6}");
        Assert.Equal((Zone.Battlefield, "P0", "Akroma, Angel of Wrath"), (In(game, legend), Whose(game, legend), Offer(game, "target")));
        var stolen = Foe(game, name: "Stolen");
        Taken(game, stolen, P0);
        Mine(game);
        Taken(game, Mine(game, name: "Lent"), P1);
        Foe(game);
        Pay(game, it, "{T}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Cloudpost_makes_mana_for_each_Locus_on_the_battlefield()
    {
        var game = Start();
        var it = PlayLand(game, "Cloudpost");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("C", Makes(game, it));
        Put(game, "Glimmerpost");
        Put(game, "Cloudpost", P1);
        Put(game, "Forest");
        game.Emit(new Untapped(it));
        Assert.Equal("CCC", Makes(game, it));
    }

    [Fact]
    public void Thrull_Champion_commands_Thrulls_while_you_control_it()
    {
        var game = Start(new Do("Thrull"));
        var it = Play(game, "Thrull Champion", "{4}{B}");
        var (thrull, foe) = (Foe(game, 1, 1, "Thrull", "Thrull"), Foe(game));
        Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, it), PT(game, thrull), PT(game, foe)));
        Pay(game, it, "{T}");
        Assert.Equal(("Thrull,Thrull Champion", "P0"), (Offer(game, "target"), Whose(game, thrull)));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Assert.Equal("P0", Whose(game, thrull));
        Taken(game, it, P1);
        Assert.Equal("P1", Whose(game, thrull));
    }

    [Fact]
    public void Infernal_Denizen_takes_a_creature_while_it_stays()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Infernal Denizen", "{7}{B}");
        var foe = Foe(game);
        Pay(game, it, "{T}");
        Assert.Equal("P0", Whose(game, foe));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Taken(game, it, P1);
        Assert.Equal("P0", Whose(game, foe));
        Dies(game, it);
        Assert.Equal("P1", Whose(game, foe));
    }

    [Theory]
    [InlineData(2, true, "P0", false)]
    [InlineData(1, true, "P1", true)]
    [InlineData(0, false, "P0", true)]
    public void Infernal_Denizen_must_be_fed_Swamps(int swamps, bool takes, string whose, bool tapped)
    {
        var game = Start(null, new Do("Mine", yes: takes, few: !takes));
        var it = Put(game, "Infernal Denizen");
        var mine = Mine(game);
        Lands(game, "Swamp", swamps);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, whose, tapped, 0), (In(game, it), Whose(game, mine), Tapped(game, it), On(game, "Swamp")));
        if (whose != "P1") return;
        Dies(game, it);
        Assert.Equal("P0", Whose(game, mine));
    }

    [Theory]
    [InlineData(0, "A,B,C")]
    [InlineData(2, "C,B,A")]
    public void Information_Dealer_arranges_a_card_for_each_Wizard(int wizards, string order)
    {
        var game = Start();
        Of(game).Order = ["C", "B", "A"];
        var it = Play(game, "Information Dealer", "{1}{U}");
        if (wizards > 0) Mine(game, type: "Wizard");
        if (wizards > 1) Foe(game, type: "Wizard");
        var cards = Deck(game, "A:1 B:1 C:1 D:1");
        Pay(game, it, "{T}");
        Assert.Equal((order, 1 + wizards), (TopOf(game, 3), cards.Count(x => game.State.Object(x).IsKnownTo(P0))));
    }

    [Fact]
    public void Vazi_shares_the_Treasure_and_profits_when_it_is_spent()
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Vazi, Keen Negotiator", "{2}{B}{R}{G}");
        Assert.True(Has(game, it, "Haste"));
        var mine = Mine(game);
        Cast(game, "Strike It Rich");
        Cast(game, "Strike It Rich");
        Cast(game, "Raise the Alarm");
        Pay(game, it, "{T}");
        Assert.Equal((2, 2), (Tokens(game, P1).Count(x => x.Card.Name == "Treasure"), Tokens(game).Count(x => x.Card.Name == "Treasure")));
        Pool(game, "", P1);
        As(game, Trick(type: "Instant"), "{1}", by: P1);
        Assert.Equal((0, 0), (Counters(game, mine), Hand(game)));
        As(game, Trick(type: "Instant"), "", by: P1);
        Assert.Equal((1, 1, 1), (Counters(game, mine), Hand(game), Tokens(game, P1).Count));
        var mirror = Put(game, "Mirage Mirror", P1);
        Wants(game, "Forest|Mirage Mirror", P1);
        Assert.True(Offered(game, mirror, "{1}", by: P1));
        game.Take(Abilities(game, mirror, P1).First(), P1);
        Settle(game);
        Assert.Equal((2, 2, 0), (Counters(game, mine), Hand(game), Tokens(game, P1).Count));
        As(game, Trick(), "", by: P0);
        Assert.Equal((2, 1), (Counters(game, mine), Tokens(game).Count(x => x.Card.Name == "Treasure")));
    }

    [Theory]
    [InlineData("Human Soldier|Warrior Ally|Warrior|Human Warrior", 3)]
    [InlineData("Bear", 1)]
    [InlineData("", 0)]
    public void White_Lotus_Tile_counts_the_creatures_that_share_a_type(string types, int mana)
    {
        var game = Start();
        foreach (var type in types.Split('|', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        for (var i = 0; i < 4; i++) Foe(game);
        var it = Play(game, "White Lotus Tile", "{4}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal(new string('U', mana), Makes(game, it, Color.Blue) ?? "");
    }

    [Theory]
    [InlineData("Two", true, Zone.Battlefield)]
    [InlineData("Two", false, Zone.Hand)]
    [InlineData("Three", true, Zone.Hand)]
    public void Aether_Vial_puts_in_a_creature_of_its_charge(string wants, bool yes, Zone zone)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Aether Vial", "{1}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "charge"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "charge"));
        Turn(game, P0, Step.Upkeep);
        ObjectId[] cards = [Held(game, Creature("Two", cost: "{1}{G}")), Held(game, Creature("Three", cost: "{2}{G}")), Held(game, Thing("Stone", "{2}", "Artifact"))];
        if (wants == "Three") game.MoveToZone(cards[0], Zone.Exile);
        if (!yes) Wants(game, "Nobody", yes: false, few: true);
        Pay(game, it, "{T}");
        Assert.Equal((zone, Zone.Hand), (In(game, cards[wants == "Two" ? 0 : 1]), In(game, cards[2])));
        Wants(game, "Nobody", yes: false);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "charge"));
    }

    [Fact]
    public void Aether_Vial_counts_its_last_charge_when_it_is_gone()
    {
        var game = Start(new Do("Two"));
        var it = Put(game, "Aether Vial");
        Count(game, it, "charge", 2);
        var card = Held(game, Creature("Two", cost: "{1}{G}"));
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, card));
    }

    [Fact]
    public void Tomik_lifts_a_creature_with_a_counter_and_guards_planeswalkers()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Tomik, Orzhov Lawmage", "{1}{W}");
        Assert.True(Has(game, it, "Flying"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game);
        Assert.False(Offered(game, it));
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{T}");
        Assert.Equal(("Foe", true), (Offer(game, "target"), Has(game, foe, "Flying")));
        Of(game, P1).At = Walker(game);
        Turn(game, P1);
        Assert.False(Has(game, foe, "Flying"));
        Assert.Single(Declare(game, foe, other).Split(','));
    }

    [Theory]
    [InlineData("Forest", "Forest")]
    [InlineData("Desert", "Desert")]
    public void Silver_Deputy_finds_a_land_and_drills_a_creature(string wants, string top)
    {
        var game = Start(new Do(wants + "|Mine"));
        Only(game, "Ox:3 Forest Desert Mutavault");
        var it = Play(game, "Silver Deputy", "{2}");
        Assert.Equal((top, 4, true), (TopOf(game, 1), Library(game), game.State.Object(game.P0().Library[0]).IsKnownTo(P1)));
        var (mine, foe) = (Mine(game), Foe(game));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal(("Mine,Silver Deputy", "3/2", "2/2"), (Offer(game, "target"), PT(game, mine), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false, "2/3")]
    [InlineData(true, "2/2")]
    public void Pendelhaven_helps_a_creature_that_is_still_1_1(bool grown, string size)
    {
        var game = Start(new Do("Small"));
        var it = PlayLand(game, "Pendelhaven");
        Assert.Equal("G", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var small = Foe(game, 1, 1, "Small");
        Mine(game, 1, 2);
        Mine(game, 2, 1, "Large");
        Pay(game, it, "{T}", "+1/+2", settle: false);
        Assert.Equal("Small", Offer(game, "target"));
        if (grown) game.Emit(new CountersChanged(small, "+1/+1", 1));
        Settle(game);
        Assert.Equal(size, PT(game, small));
        Turn(game, P1);
        Assert.Equal(grown ? "2/2" : "1/1", PT(game, small));
    }

    [Theory]
    [InlineData(0, "C")]
    [InlineData(1, "BGRUW")]
    public void Gemstone_Caverns_makes_any_color_with_luck(int luck, string colors)
    {
        var game = Start();
        var it = PlayLand(game, "Gemstone Caverns");
        Count(game, it, "luck", luck);
        Assert.Equal(colors, TapsFor(game, it));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Gemstone_Caverns_begins_the_game_on_the_battlefield_for_the_second_player(bool second, bool yes, int there)
    {
        IDecisionMaker[] agents = [new Do(yes: second || yes), new Do(yes: yes)];
        var caverns = Cards.DeckOf("G", (Named("Gemstone Caverns"), 1), (Creature("Ox", cost: "{9}"), 39));
        var plain = Cards.DeckOf("B", (Creature("Ox", cost: "{9}"), 40));
        var game = Game.Start(second ? [plain, caverns] : [caverns, plain], agents, seed: 1, shuffle: false);
        typeof(Game).GetMethod("RunTurns", Hidden).Invoke(game, [1000, (int?)1, false]);
        var who = second ? P1 : P0;
        Assert.Equal(there, game.State.Battlefield.Count(x => x.Controller == who && x.Card.Name == "Gemstone Caverns" && x.CountersOf("luck") == 1));
        Assert.Equal(there, game.State.Player(who).Exile.Count);
    }

    [Theory]
    [InlineData("Shock", "P1", 16)]
    [InlineData("Divination", "", 20)]
    [InlineData("Ox", "", 20)]
    public void Pyromancers_Goggles_copies_a_red_instant_or_sorcery(string spell, string wants, int life)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Pyromancer's Goggles", "{5}");
        var card = spell == "Ox" ? Held(game, Creature("Ox", cost: "{R}")) : Held(game, spell);
        Pool(game, spell == "Divination" ? "{2}" : "");
        if (spell == "Divination")
        {
            game.TapsForManaByHand = [P0];
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<TapForMana>().Single(x => x.Source == it), P0);
            game.TapsForManaByHand = [];
            Assert.Equal(1, game.P0().Pool.Of(Color.Red));
            game.Emit(new ManaAdded(P0, Color.Blue, 1));
        }
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((life, spell == "Divination" ? 2 : 0), (Life(game, P1), Hand(game)));
        Assert.True(Tapped(game, it));
        Assert.Equal(spell == "Ox" ? 1 : 0, On(game, "Ox"));
    }

    [Theory]
    [InlineData(true, 16, 20)]
    [InlineData(false, 18, 18)]
    public void Pyromancers_Goggles_lets_the_copy_have_new_targets(bool same, int theirs, int mine)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Pyromancer's Goggles");
        var card = Held(game, "Shock");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Assert.True(Tapped(game, it));
        if (!same) Wants(game, "P0");
        Settle(game);
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Hourglass_of_the_Lost_saves_time_and_returns_cards_of_a_mana_value()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Hourglass of the Lost", "{2}{W}");
        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal("W", Makes(game, it));
            Assert.Equal((i, true), (Counters(game, it, "time"), Tapped(game, it)));
            game.Emit(new Untapped(it));
        }
        ObjectId[] cards = [Grave(game, Creature("Two")), Grave(game, Thing("Stone", "{2}", "Artifact")), Grave(game, Creature("Three", cost: "{3}")), Grave(game, Trick("{2}")), Grave(game, "Forest"), Grave(game, Creature("Theirs"), P1)];
        OnlyAsASorcery(game, it, "", "return each");
        Pay(game, it, "{T}", "return each");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard,Graveyard", Zone.Exile), (Zones(game, cards), In(game, it)));
    }


    [Theory]
    [InlineData("", "Hand,Hand")]
    [InlineData("taken", "Battlefield,Battlefield")]
    [InlineData("gone", "Hand,Exile")]
    public void Run_Away_Together_needs_two_controllers_as_it_resolves_too(string then, string zones)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Run Away Together", "{1}{U}", settle: false);
        if (then == "taken") game.Emit(new ControlChanged(foe, P0));
        if (then == "gone") game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Equal(zones, Zones(game, mine, foe));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Bioshift_moves_counters_between_creatures_of_one_controller(bool taken, int left)
    {
        var game = Start(new Do("Mine|Other"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Count(game, mine, "+1/+1", 2);
        As(game, "Bioshift", "{G}", settle: false);
        if (!taken) game.Emit(new ControlChanged(other, P1));
        Settle(game);
        Assert.Equal((left, 2 - left), (Counters(game, mine), Counters(game, other)));
    }

    [Theory]
    [InlineData("Sol Ring", 19)]
    [InlineData("Llanowar Elves", 20)]
    public void Avalanche_of_Sector_7_burns_for_a_mana_ability_of_an_artifact(string source, int life)
    {
        var game = Start();
        Play(game, "Avalanche of Sector 7", "{2}{R}");
        var it = Put(game, source, P1);
        Turn(game, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        game.TapsForManaByHand = [P1];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TapForMana>().First(x => x.Source == it), P1);
        Settle(game);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("Vampiric Tutor", "{B}", false)]
    [InlineData("Mystical Tutor", "{U}", true)]
    public void A_card_shuffled_and_laid_on_top_is_known_to_who_saw_it(string name, string mana, bool shown)
    {
        var game = Start(new Do("Rune"));
        Only(game, "Ox:3 Rune:1:Instant");
        Play(game, name, mana);
        var top = game.State.Object(game.P0().Library[0]);
        Assert.Equal(("Rune", true, shown), (top.Card.Name, top.IsKnownTo(P0), top.IsKnownTo(P1)));
        Assert.False(game.State.Object(game.P0().Library[1]).IsKnownTo(P0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Argent_Sphinx_exiled_in_response_stays_in_exile(bool gone)
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Stone(game);
        var it = Play(game, "Argent Sphinx", "{2}{U}{U}");
        Pay(game, it, "{U}", "exile", settle: false);
        if (gone) game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Begin(game, Step.End);
        Assert.Equal(gone ? Zone.Exile : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Reflecting_Pool_finds_colorless_through_an_Exotic_Orchard_no_more_than_that_makes()
    {
        var game = Start();
        foreach (var theirs in (string[])["Wastes", "Reflecting Pool"]) Tire(game, Put(game, theirs, P1));
        Put(game, "Exotic Orchard");
        Put(game, "Forest");
        var it = PlayLand(game, "Reflecting Pool");
        Assert.Equal("G", TapsFor(game, it));
    }

    [Theory]
    [InlineData("Serra Angel", false)]
    [InlineData("Llanowar Elves", true)]
    public void Volraths_Shapeshifter_has_the_mana_value_of_the_card_too(string top, bool small)
    {
        var game = Start(new Do("Volrath's Shapeshifter"));
        Play(game, "Volrath's Shapeshifter", "{1}{U}{U}");
        Put(game, top, zone: Zone.Graveyard);
        Assert.Equal(small, Castable(game, Held(game, "Smother"), "{1}{B}"));
    }
}
