using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 102: abilities paid for by sacrificing or tapping things, and abilities with {T} that fetch, copy, lend and steal.</summary>
public sealed class Parcel102Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne { AnyName: not null }: return new DecisionResponse(Text: pick);
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : "ability of " + (state.Stack.FirstOrDefault(y => y.Id == x.Ability)?.Source is { } source ? state.Object(source)?.Card.Name : "");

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

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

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

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static string Surveiled(Game game) => Scried(game, surveil: true);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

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

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Crew" or "Blight" or "Forage")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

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

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Takes the modes with these words, in turn; else answers as its <see cref="Do"/>.</summary>
    sealed class Modes(Do rest, params string[] words) : IDecisionMaker
    {
        int _at;

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one && one.Prompt.StartsWith("Choose a mode") && _at < words.Length
            ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(words[_at], StringComparison.OrdinalIgnoreCase)) is var found && _at++ >= 0 ? found : 0) : rest.Decide(state, decision);
    }

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static void Roll(Game game, int sides, int number)
    {
        while (game.Rng.Copy().Next(1, sides + 1) != number) game.Rng.Next(1, sides + 1);
    }

    /// <summary>The mana in a pool: "WWC".</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x).Trim('{', '}'), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>What tapping it by hand puts into an empty pool.</summary>
    static string Yields(Game game, ObjectId id, string color = "")
    {
        var who = game.State.Object(id).Controller;
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == id && (color == "" || x.Color is { } c && ManaCost.Symbol(c).Contains(color))), who);
        game.TapsForManaByHand = [];
        return Pooled(game, who);
    }

    static ObjectId Token(Game game, string name = "Token", PlayerId? of = null, int power = 1, int toughness = 1, string type = "Bear") => Put(game, Body(name, power, toughness, type, "") with { IsToken = true }, of ?? P0);

    static ObjectId Wonder(Game game, PlayerId? of = null, string name = "Wonder") => Put(game, Thing(name, "", "Land"), of ?? P0);

    static void Poison(Game game, PlayerId who, int count = 1) => game.Emit(new PoisonChanged(who, count));

    /// <summary>Where each is, "Gone" for a token that has left.</summary>
    static string Places(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => game.State.Object(x) is { } there ? there.Zone.ToString() : "Gone"));

    static int Happened<T>(Game game, Func<T, bool> which = null) => game.Log.OfType<T>().Count(x => which?.Invoke(x) ?? true);

    [Fact]
    public void Cradle_of_the_Accursed_is_given_up_for_a_Zombie()
    {
        var game = Start();
        var it = PlayLand(game, "Cradle of the Accursed");
        Assert.Equal("C", TapsFor(game, it));
        OnlyAsASorcery(game, it, "{3}", "sacrifice");
        Pay(game, it, "{3}{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, "2/2 Black Creature Zombie", ""), (In(game, it), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Lava Spike|Divination", "Graveyard,Graveyard,Exile", 17, 2)]
    [InlineData("Lava Spike", "Graveyard,Exile,Exile", 17, 0)]
    [InlineData("", "Exile,Exile,Exile", 20, 0)]
    public void Izzet_Chemister_casts_what_it_exiled_and_nothing_else_free(string cast, string zones, int life, int drawn)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Izzet Chemister", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        ObjectId[] cards = [Grave(game, "Lava Spike"), Grave(game, "Divination"), Put(game, "Shock", P0, Zone.Exile)];
        Grave(game, Bear);
        Grave(game, "Lava Spike", P1);
        Say(game, "target", "Lava Spike");
        Pay(game, it, "{R}{T}", "exile target");
        Assert.Equal(("Divination,Lava Spike", "Exile,Graveyard,Exile"), (Offer(game), Zones(game, cards)));
        Of(game).Picks.Clear();
        game.Emit(new Untapped(it));
        Use(game, it, "exile target");
        game.Emit(new Untapped(it));
        Say(game, "Choose", cast + "|P1");
        Pay(game, it, "{1}{R}{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, zones, life, drawn), (In(game, it), Zones(game, cards), Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Ox:3 Forest Rune:1:Instant Mountain Rat:2 Deep:9", "Mountain", "Mountain", "Deep")]
    [InlineData("Ox:3 Hen:4 Rune:1:Instant Elk:5 Rat:2 Deep:9 Next:8", "", "Deep", "Next")]
    [InlineData("Ox:3 Hen:4 Rune:1:Instant Elk:5 Rat:2 Forest Next:8", "", "Forest", "Next")]
    public void Inscribed_Tablet_finds_a_land_among_five_or_draws(string deck, string want, string hand, string top)
    {
        var game = Start(new Do(want, few: true));
        var it = Play(game, "Inscribed Tablet", "{1}");
        var cards = Deck(game, deck);
        Pay(game, it, "{1}{T}");
        Assert.Equal((hand, top, want == "" ? 5 : 4), (HandOf(game), Tops(game, 1), game.P0().Library.TakeLast(5).Count(x => cards.Take(5).Contains(x))));
        Assert.Equal((5, want == "" ? 1 : 0), (game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects).Distinct().Count(), Happened<Drew>(game)));
        if (want != "") Assert.Equal((1, "Forest,Mountain"), (Of(game).Asked.OfType<ChooseTargets>().Last().Min, Offer(game)));
    }

    [Fact]
    public void Heart_Shaped_Herb_holds_off_one_damage_of_each_source_of_the_opponent()
    {
        var game = Start();
        Play(game, "Heart-Shaped Herb", "{4}");
        var (mine, foe, big) = (Mine(game), Foe(game), Mine(game, 5, 5));
        Hit(game, foe, P0, 3);
        Assert.Equal(18, Life(game));
        Hit(game, foe, P0, 1);
        Assert.Equal(18, Life(game));
        Hit(game, mine, P0, 3);
        Hit(game, mine, P1, 3);
        Hit(game, foe, big, 2);
        Assert.Equal(("15:17", 2), (Lives(game), Damage(game, big)));
    }

    [Theory]
    [InlineData("Mine", 0, "5/5")]
    [InlineData("Lent", 1, "5/5")]
    [InlineData("no", null, null)]
    public void Heart_Shaped_Herb_brings_a_sacrificed_creature_back_greater_and_crowns_you(string given, int? owner, string size)
    {
        var game = Start(new Do(given, no: given == "no" ? "sacrifice" : null));
        var it = Put(game, "Heart-Shaped Herb");
        ObjectId[] two = [Mine(game), Foe(game, name: "Lent")];
        game.Emit(new ControlChanged(two[1], P0));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, owner is null ? null : P0), (In(game, it), game.State.Monarch));
        if (owner is not { } whose)
            Assert.Equal(("2/2 2/2", 0), (PTs(game, two), Happened<Sacrificed>(game, x => x.Object != it)));
        else
            Assert.Equal((size, 3, whose, 1), (PT(game, two[whose]), Counters(game, two[whose]), game.State.Object(two[whose]).Controller.Value, Happened<Sacrificed>(game, x => x.Object != it)));
    }

    [Theory]
    [InlineData("Wonder", true, "Graveyard", 1)]
    [InlineData("Wonder", false, "Graveyard", 0)]
    [InlineData("Darksteel Citadel", true, "Battlefield", 1)]
    public void Volatile_Fault_trades_itself_for_their_land_and_a_Treasure(string land, bool search, string zone, int found)
    {
        var game = Start(null, new Do(yes: search));
        var it = PlayLand(game, "Volatile Fault");
        Assert.Equal("C", TapsFor(game, it));
        Wonder(game);
        Put(game, "Plains", P1);
        var theirs = land == "Wonder" ? Wonder(game, P1) : Put(game, land, P1);
        Pay(game, it, "{1}{T}", "sacrifice");
        Assert.Equal((land, Zone.Graveyard, zone), (Offer(game), In(game, it), Zones(game, theirs)));
        Assert.Equal((1 + found, 40 - found, 40, "Colorless Artifact Treasure"), (On(game, "Plains", P1), Library(game, P1), Library(game), Made(game)));
    }

    [Fact]
    public void Volatile_Fault_makes_no_Treasure_when_its_target_is_gone()
    {
        var game = Start();
        var it = Put(game, "Volatile Fault");
        var theirs = Wonder(game, P1);
        Pay(game, it, "{1}{T}", "sacrifice", settle: false);
        Dies(game, theirs);
        Assert.Equal((0, ""), (On(game, "Plains", P1), Made(game)));
    }

    [Theory]
    [InlineData("Wonder", "Graveyard", 1)]
    [InlineData("Darksteel Citadel", "Battlefield", 1)]
    public void Field_of_Ruin_has_both_players_fetch_a_basic_land(string land, string zone, int found)
    {
        var game = Start();
        var it = PlayLand(game, "Field of Ruin");
        Assert.Equal("C", TapsFor(game, it));
        Wonder(game);
        Put(game, "Plains", P1);
        var theirs = land == "Wonder" ? Wonder(game, P1) : Put(game, land, P1);
        Pay(game, it, "{2}{T}", "sacrifice");
        Assert.Equal((land, Zone.Graveyard, zone), (Offer(game, "target"), In(game, it), Zones(game, theirs)));
        Assert.Equal((found, 1 + found, 39, 39), (On(game, "Forest"), On(game, "Plains", P1), Library(game), Library(game, P1)));
        Assert.False(Tapped(game, game.Find("Forest", Zone.Battlefield).Id));
        Assert.Equal((1, 1), (Happened<LibraryShuffled>(game, x => x.Player == P0), Happened<LibraryShuffled>(game, x => x.Player == P1)));
    }

    [Theory]
    [InlineData("P0|P1", "Exile,Exile")]
    [InlineData("P1", "Graveyard,Exile")]
    [InlineData("", "Graveyard,Graveyard")]
    public void Stonespeaker_Crystal_empties_the_graveyards_of_those_targeted_and_draws(string who, string zones)
    {
        var game = Start(new Do(who, few: true));
        var it = Play(game, "Stonespeaker Crystal", "{4}");
        Assert.Equal("CC", Yields(game, it));
        game.Emit(new Untapped(it));
        var (mine, theirs) = (Grave(game, Bear), Grave(game, Bear, P1));
        Pay(game, it, "{2}{T}", "sacrifice");
        Assert.Equal((who == "P0|P1" ? Zone.Exile : Zone.Graveyard, zones, 1), (In(game, it) == Zone.Exile ? Zone.Exile : Zone.Graveyard, Zones(game, mine, theirs), Hand(game)));
    }

    [Fact]
    public void Jesters_Mask_gives_the_opponent_a_hand_of_your_choice()
    {
        var game = Start(new Do("Worst|Worse"));
        var it = Play(game, "Jester's Mask", "{5}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        ObjectId[] had = [Held(game, Trick(name: "Best"), P1), Held(game, Trick(name: "Good"), P1)];
        Top(game, Trick(name: "Worse"), P1);
        Put(game, Trick(name: "Worst"), P1, Zone.Library);
        Held(game, Trick(name: "Own"));
        var before = game.Log.Count;
        Pay(game, it, "{1}{T}");
        Assert.Equal(("Worse,Worst", "Library,Library", 42, "Own"), (HandOf(game, P1), Zones(game, had), Library(game, P1), HandOf(game)));
        Assert.Equal(42, game.Log.Skip(before).OfType<LibraryShuffled>().Single(x => x.Player == P1).Order.Count);
    }

    [Fact]
    public void Jesters_Mask_finds_nothing_for_an_empty_hand()
    {
        var game = Start(new Do("P1|Plains"));
        var it = Put(game, "Jester's Mask");
        Pay(game, it, "{1}{T}");
        Assert.Equal((0, 40, Zone.Graveyard), (Hand(game, P1), Library(game, P1), In(game, it)));
    }

    [Fact]
    public void Centaurs_Herald_makes_way_for_a_Centaur()
    {
        var game = Start();
        var it = Cast(game, "Centaur's Herald");
        Pay(game, it, "{2}{G}");
        Assert.Equal((Zone.Graveyard, "3/3 Green Creature Centaur"), (In(game, it), Made(game)));
        Assert.Equal("0/1", PT(game, Play(game, "Centaur's Herald", "{G}")));
    }

    [Fact]
    public void Bloodfire_Dwarf_burns_all_that_do_not_fly()
    {
        var game = Start();
        var it = Play(game, "Bloodfire Dwarf", "{R}");
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, keywords: "Flying"), Foe(game, 1, 1)];
        Pay(game, it, "{R}");
        Assert.Equal(("1 1 0", Zone.Graveyard, Zone.Graveyard, "20:20"), (string.Join(" ", all.Take(3).Select(x => Damage(game, x))), In(game, all[3]), In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("{2}", "Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Gone")]
    [InlineData("{R}{G}{1}", "Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Gone")]
    [InlineData("", "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Gone")]
    public void Pernicious_Deed_destroys_what_costs_X_or_less(string mana, string zones)
    {
        var game = Start();
        var it = Play(game, "Pernicious Deed", "{1}{B}{G}");
        ObjectId[] all = [Mine(game), Stone(game, P1), Charm(game, P1), Foe(game, cost: "{2}{G}"), Wonder(game, P1), Put(game, Thing("Walker", "{1}", "Planeswalker") with { Loyalty = 3 }, P1)];
        var token = Token(game, of: P1);
        Pay(game, it, mana, x: true);
        Assert.Equal((zones, Zone.Graveyard), (Places(game, [.. all, token]), In(game, it)));
    }

    [Fact]
    public void Deadpool_Trading_Card_costs_life_each_upkeep_and_draws_the_other_player_a_card()
    {
        var game = Start(new Do(no: "exchange"));
        var (foe, it) = (Put(game, "Prodigal Pyromancer", P1), Play(game, "Deadpool, Trading Card", "{2}{B}{R}"));
        Assert.Equal("5/3", PT(game, it));
        Go(game, Step.Upkeep);
        Assert.Equal("17:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("17:20", Lives(game));
        Pay(game, it, "{3}");
        Assert.Equal((Zone.Graveyard, 0, 1), (In(game, it), Hand(game), Hand(game, P1)));
        Assert.True(Offered(game, foe, by: P1));
    }

    [Fact]
    public void Deadpool_Trading_Card_gives_his_text_box_to_another_creature()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var foe = Put(game, "Prodigal Pyromancer", P1);
        var it = Play(game, "Deadpool, Trading Card", "{2}{B}{R}");
        Assert.Equal(("5/3", "1/1"), (PT(game, it), PT(game, foe)));
        Say(game, "target", "P1");
        Pay(game, it, "{T}");
        Assert.Equal("20:19", Lives(game));
        Go(game, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:16", Lives(game));
        Pay(game, foe, "{3}", by: P1);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, foe), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Hyldas_Crown_of_Winter_draws_for_each_tapped_creature_of_theirs()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Hylda's Crown of Winter", "{3}");
        ObjectId[] foes = [Foe(game), Foe(game, name: "Two"), Foe(game, name: "Three")];
        Tire(game, Mine(game), Stone(game, P1), foes[1]);
        Pay(game, it, "{T}", "tap target");
        Assert.Equal("TTU", Turned(game, foes));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Assert.False(Offered(game, it, "", "tap target"));
        Assert.True(Offered(game, it, "{1}", "tap target"));
        Pay(game, it, "{3}", "draw");
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Deaths_Oasis_returns_a_lesser_creature_and_gives_life_for_your_greatest()
    {
        var game = Start();
        var it = Play(game, "Death's Oasis", "{W}{B}{G}");
        var (ox, _) = (Mine(game, name: "Ox", cost: "{2}{G}"), Mine(game, name: "Elk", cost: "{4}{G}"));
        Foe(game, cost: "{8}");
        var cards = Deck(game, "Rat:2 Hen:3");
        Dies(game, Token(game));
        Assert.Equal(40 + 2, Library(game));
        Dies(game, ox);
        Assert.Equal(("Rat", "Hen,Ox", 40), (HandOf(game), GraveOf(game), Library(game)));
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, "25:20"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("Mine|P1", 2, 2, 1, 2)]
    [InlineData("Relic", 1, 1, 2, 1)]
    public void Copper_Longlegs_proliferates_what_you_choose(string chosen, int mine, int other, int relic, int poison)
    {
        var game = Start(new Do(chosen));
        var it = Play(game, "Copper Longlegs", "{1}{G}");
        Assert.True(Has(game, it, "Reach"));
        ObjectId[] all = [Mine(game), Stone(game, P1, "Relic"), Foe(game)];
        Count(game, all[0], "+1/+1", 1);
        Count(game, all[0], "flying", 1);
        Count(game, all[1], "charge", 1);
        Poison(game, P1);
        Pay(game, it, "{1}{G}");
        Assert.Equal((mine, other, relic, poison, 0), (Counters(game, all[0]), Counters(game, all[0], "flying"), Counters(game, all[1], "charge"), game.P1().Poison, Counters(game, all[2])));
        Assert.Equal(("Mine,P1,Relic", Zone.Graveyard), (Offer(game), In(game, it)));
    }

    [Theory]
    [InlineData("Wizard", "Battlefield", 4)]
    [InlineData("Goblin", "Library", 5)]
    public void Riptide_Shapeshifter_becomes_the_next_creature_of_the_chosen_type(string type, string zone, int left)
    {
        var game = Start(new Do(says: type));
        var it = Play(game, "Riptide Shapeshifter", "{3}{U}{U}");
        Top(game, "Forest");
        Top(game, Body("Late", type: "Wizard"));
        var found = Top(game, Body("First", type: "Human Wizard"));
        Top(game, Thing("Lore", "{1}", "Kindred", "Instant") with { Subtypes = ["Wizard"] });
        Top(game, Bear);
        Pay(game, it, "{2}{U}{U}");
        Assert.Equal((zone, 40 + left, 0, Zone.Graveyard), (Zones(game, found), Library(game), Hand(game), In(game, it)));
        Assert.Equal((1, type == "Wizard" ? 3 : 45), (Happened<LibraryShuffled>(game, x => x.Order.Count == 40 + left) > 0 ? 1 : 0, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Distinct().Count()));
    }

    [Fact]
    public void Glaring_Spotlight_hides_yours_and_lights_theirs_up()
    {
        var game = Start(new Do("Veiled"));
        var it = Play(game, "Glaring Spotlight", "{1}");
        var (mine, foe) = (Mine(game), Foe(game, name: "Veiled", keywords: "Hexproof"));
        As(game, "Shock", "{R}");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        foe = Foe(game);
        Pay(game, it, "{3}");
        var late = Mine(game, name: "Late");
        Assert.Equal((Zone.Graveyard, "2/2 Hexproof; 2/2; 2/2"), (In(game, it), Is(game, mine, late, foe)));
        Declare(game, mine, late);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Assert.Equal("", Blocks(game, (foe, late)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
        Turn(game, P0, Step.Untap);
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Glaring_Spotlight_once_gone_leaves_hexproof_as_it_is()
    {
        var game = Start(new Do("Veiled|P1"));
        Foe(game, name: "Veiled", keywords: "Hexproof");
        var shock = Held(game, "Shock");
        As(game, shock, "{R}");
        Assert.Equal((18, 20, "P1"), (Life(game, P1), Life(game), game.Log.OfType<DamageDealt>().Single().Target.IsPlayer ? "P1" : ""));
        Put(game, "Glaring Spotlight", P1);
        As(game, "Shock", "{R}");
        Assert.Equal(1, On(game, "Veiled", P1));
    }

    [Fact]
    public void Phyrexian_Furnace_burns_the_bottom_card_or_any_card_of_a_graveyard()
    {
        var game = Start(new Do("P1|Middle"));
        var it = Play(game, "Phyrexian Furnace", "{1}");
        ObjectId[] cards = [Grave(game, Trick(name: "Bottom"), P1), Grave(game, Trick(name: "Middle"), P1), Grave(game, Trick(name: "Topmost"), P1)];
        Pay(game, it, "{T}", "bottom");
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, cards));
        Pay(game, it, "{1}", "sacrifice");
        Assert.Equal(("Exile,Exile,Graveyard", 1, Zone.Graveyard), (Zones(game, cards), Hand(game), In(game, it)));
    }

    [Fact]
    public void ED_E_Lonesome_Eyebot_learns_by_larger_attacks_and_draws_for_it()
    {
        var game = Start();
        var it = Play(game, "ED-E, Lonesome Eyebot", "{3}");
        Assert.Equal("2/1 Flying", Is(game, it));
        var (one, two) = (Mine(game), Mine(game));
        foreach (var (attackers, counters) in new[] { (new[] { one }, 1), ([one], 1), ([one, two], 2) })
        {
            Declare(game, attackers);
            Assert.Equal(counters, Counters(game, it, "quest"));
            Turn(game, P1);
            Turn(game, P0, Step.Untap);
        }
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Command_Beacon_makes_mana_and_finds_no_commander_in_a_duel()
    {
        var game = Start();
        var it = PlayLand(game, "Command Beacon");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Fanatical_Firebrand_burns_at_once(string target, int life, int damage)
    {
        var game = Start(new Do(target));
        var foe = Foe(game);
        var it = Cast(game, "Fanatical Firebrand");
        Assert.True(Has(game, it, "Haste"));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, life, damage), (In(game, it), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Wasteland_destroys_any_nonbasic_land()
    {
        var game = Start(new Do("Theirs"));
        var it = PlayLand(game, "Wasteland");
        Assert.Equal("C", TapsFor(game, it));
        var (mine, theirs) = (Wonder(game, P0, "Own"), Wonder(game, P1, "Theirs"));
        Put(game, "Plains", P1);
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal(("Own,Theirs,Wasteland", "Graveyard,Battlefield,Graveyard"), (Offer(game), Zones(game, it, mine, theirs)));
    }

    [Theory]
    [InlineData(2, "Graveyard,Graveyard,Graveyard,Battlefield,Graveyard,Battlefield,Battlefield")]
    [InlineData(0, "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Gone")]
    public void Ratchet_Bomb_destroys_each_nonland_permanent_of_its_count(int count, string zones)
    {
        var game = Start();
        var it = Play(game, "Ratchet Bomb", "{2}");
        ObjectId[] all = [Mine(game), Stone(game, P1), Charm(game, P1), Foe(game, cost: "{2}{G}"), Put(game, Thing("Walker", "{2}", "Planeswalker") with { Loyalty = 3 }, P1), Wonder(game, P1), Token(game, of: P1)];
        for (var i = 1; i <= count; i++)
        {
            Pay(game, it, "{T}", "put a charge");
            Assert.Equal(i, Counters(game, it, "charge"));
            game.Emit(new Untapped(it));
        }
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((zones, Zone.Graveyard), (Places(game, all), In(game, it)));
    }

    [Theory]
    [InlineData(2, "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Battlefield")]
    [InlineData(0, "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield,Gone")]
    public void Powder_Keg_destroys_artifacts_and_creatures_of_its_count_alone(int count, string zones)
    {
        var game = Start();
        var it = Play(game, "Powder Keg", "{2}");
        ObjectId[] all = [Mine(game), Stone(game, P1), Charm(game, P1), Foe(game, cost: "{2}{G}"), Foe(game, cost: "{G}"), Token(game, of: P1)];
        for (var i = 0; i < count; i++) Go(game, Step.Upkeep);
        Say(game, "", "no");
        Go(game, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(count, Counters(game, it, "fuse"));
        Pay(game, it, "{T}");
        Assert.Equal((zones, Zone.Graveyard), (Places(game, all), In(game, it)));
    }

    [Fact]
    public void Priest_of_the_Haunted_Edge_weakens_by_your_snow_lands_as_it_resolves()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Priest of the Haunted Edge", "{1}{B}");
        var foe = Foe(game, 5, 5);
        foreach (var land in new[] { "Snow-Covered Swamp", "Snow-Covered Island", "Swamp" }) Tire(game, Put(game, land));
        Put(game, "Snow-Covered Swamp", P1);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}", settle: false);
        Put(game, "Snow-Covered Forest");
        Settle(game);
        Assert.Equal((Zone.Graveyard, "2/2"), (In(game, it), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Bloodtithe_Harvester_weakens_by_twice_your_Blood()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bloodtithe Harvester", "{B}{R}");
        Assert.Equal(("3/2", "Colorless Artifact Blood"), (PT(game, it), Made(game)));
        var foe = Foe(game, 7, 7);
        Enter(game, "Bloodtithe Harvester", P1);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}", settle: false);
        Enter(game, "Bloodtithe Harvester");
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, it), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("7/7", PT(game, foe));
    }

    [Fact]
    public void Scarab_of_the_Unseen_returns_the_Auras_of_a_permanent_you_own()
    {
        var game = Start(new Do("Lent"));
        var it = Play(game, "Scarab of the Unseen", "{2}");
        var (lent, foe) = (Mine(game, 5, 5, name: "Lent"), Foe(game));
        game.Emit(new ControlChanged(lent, P1));
        game.Emit(new ControlChanged(foe, P0));
        ObjectId[] auras = [Wear(game, "Pacifism", lent), Wear(game, "Holy Strength", lent, P1), Wear(game, "Pacifism", foe)];
        Pay(game, it, "{T}");
        Assert.Equal("Hand,Hand,Battlefield", Zones(game, auras));
        Assert.Equal(("Pacifism", "Holy Strength"), (HandOf(game), HandOf(game, P1)));
        Assert.DoesNotContain("Foe", Offer(game, "target"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Urzas_Bauble_peeks_at_a_card_and_draws_in_the_next_upkeep()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Urza's Bauble", "");
        ObjectId[] cards = [Held(game, Trick(name: "One"), P1), Held(game, Trick(name: "Two"), P1)];
        Pay(game, it, "{T}");
        var seen = game.Log.OfType<Revealed>().Single();
        Assert.Equal((P0, 1, true, Zone.Graveyard), (seen.To, seen.Objects.Count, cards.Contains(seen.Objects[0]), In(game, it)));
        Assert.Equal((0, 2), (Hand(game), Hand(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{R}", "Blue", "U")]
    [InlineData("{G}", "White", "W")]
    public void Wild_Cantor_is_given_up_for_a_mana_of_any_color(string cost, string color, string mana)
    {
        var game = Start(new Do(says: color));
        var it = Held(game, "Wild Cantor");
        Assert.False(For(game, it, "{U}"));
        As(game, it, cost);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((Zone.Graveyard, mana, 0), (In(game, it), Pooled(game), game.State.Stack.Count));
    }

    [Fact]
    public void Pardic_Miner_keeps_a_player_from_playing_lands_this_turn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Pardic Miner", "{1}{R}");
        Turn(game, P1);
        var land = Held(game, "Plains", P1);
        Assert.True(Playable(game, land, by: P1));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, false), (In(game, it), Playable(game, land, by: P1)));
        Turn(game, P0);
        Assert.True(Playable(game, Held(game, "Forest")));
        Turn(game, P1);
        Assert.True(Playable(game, land, by: P1));
    }

    [Fact]
    public void Shard_Phoenix_burns_the_ground_and_comes_back_in_your_upkeep()
    {
        var game = Start();
        var it = Play(game, "Shard Phoenix", "{4}{R}");
        ObjectId[] all = [Mine(game, 3, 3), Foe(game, 3, 3), Foe(game, 3, 3, keywords: "Flying"), Foe(game)];
        Assert.Equal("2/2 Flying", Is(game, it));
        Pay(game, it);
        Assert.Equal(("2 2 0", "Battlefield,Battlefield,Battlefield,Graveyard,Graveyard"), (string.Join(" ", all.Take(3).Select(x => Damage(game, x))), Zones(game, [.. all, it])));
        Assert.False(Offered(game, it, "{R}{R}{R}"));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{R}{R}{R}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, it, "{R}{R}{R}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("{1}{1}", "Battlefield")]
    [InlineData("{1}", "Stack")]
    public void Mausoleum_Wanderer_taxes_an_instant_for_its_power(string left, string phase)
    {
        var game = Start();
        var it = Play(game, "Mausoleum Wanderer", "{U}");
        Come(game, Body("Ghost", type: "Spirit"), P1);
        Come(game, Bear);
        Assert.Equal("1/1 Flying", Is(game, it));
        Come(game, Body("Ghost", type: "Spirit"));
        Assert.Equal("2/2 Flying", Is(game, it));
        var (spell, other) = (As(game, "Shock", "{R}", by: P1, settle: false), As(game, Body("Cat", keywords: "Flash"), "{1}{G}", by: P1, settle: false));
        Pool(game, left, P1);
        game.Emit(new PriorityGiven(P0));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("Shock", phase == "Stack" ? 1 : 0, phase == "Stack" ? 1 : 0), (Offer(game), Happened<Countered>(game), game.P1().Pool.Total));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, spell), In(game, other)));
    }

    [Fact]
    public void Burrenton_Forge_Tender_stops_all_a_red_source_would_deal_this_turn()
    {
        var game = Start(new Do("Ember"));
        var it = Play(game, "Burrenton Forge-Tender", "{W}");
        var (ember, flame, elk) = (Foe(game, name: "Ember", cost: "{R}"), Foe(game, name: "Flame", cost: "{R}"), Foe(game, name: "Elk"));
        Hit(game, ember, it, 3);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.DoesNotContain("Elk", Offer(game));
        Assert.Contains("Flame", Offer(game));
        var mine = Mine(game, 5, 5);
        Hit(game, ember, P0, 3);
        Hit(game, ember, mine, 3);
        Hit(game, ember, P1, 3);
        Assert.Equal(("20:20", 0), (Lives(game), Damage(game, mine)));
        Hit(game, flame, P0, 1);
        Turn(game, P1);
        Hit(game, ember, P0, 1);
        Assert.Equal("18:20", Lives(game));
    }

    [Fact]
    public void Myr_Scrapling_leaves_a_counter_on_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Myr Scrapling", "{1}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 0, 1, "3/3"), (In(game, it), Counters(game, mine), Counters(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Sakura_Tribe_Elder_fetches_a_basic_land_tapped()
    {
        var game = Start(new Do("Wonder|Mountain"));
        var it = Play(game, "Sakura-Tribe Elder", "{1}{G}");
        Deck(game, "Forest Mountain Wonder:0:Land");
        var before = game.Log.Count;
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 1, 0, 42, "Forest,Mountain"), (In(game, it), On(game, "Mountain"), On(game, "Wonder"), Library(game), string.Join(",", Offer(game).Split(',').Distinct())));
        Assert.True(Tapped(game, game.Find("Mountain", Zone.Battlefield).Id));
        Assert.Equal(42, game.Log.Skip(before).OfType<LibraryShuffled>().Single().Order.Count);
    }

    [Theory]
    [InlineData(true, "P1", "20:18", 4)]
    [InlineData(true, "Walker", "20:20", 2)]
    [InlineData(false, "P1", "17:20", 4)]
    [InlineData(false, "Walker", "17:20", 4)]
    public void Goblin_Lyre_hurts_by_who_wins_the_flip(bool won, string target, string lives, int loyalty)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Goblin Lyre", "{3}");
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker"), P1);
        Count(game, walker, "loyalty", 4);
        (_, _) = (Mine(game), Mine(game));
        (_, _, _) = (Foe(game), Foe(game), Foe(game));
        Toss(game, won);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, lives, loyalty, "P1,Walker"), (In(game, it), Lives(game), Counters(game, walker, "loyalty"), Offer(game)));
    }

    [Theory]
    [InlineData("{3}", true, 0, 0)]
    [InlineData("{3}", false, 1, 3)]
    [InlineData("{2}", true, 1, 2)]
    public void Spiketail_Drake_taxes_any_spell_three(string mana, bool pays, int countered, int left)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Spiketail Drake", "{3}{U}{U}");
        Assert.Equal("3/3 Flying", Is(game, it));
        var spell = As(game, Body("Cat", keywords: "Flash"), "{1}{G}", by: P1, settle: false);
        Pool(game, mana, P1);
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, countered, left, countered == 0 ? Zone.Battlefield : Zone.Graveyard), (In(game, it), Happened<Countered>(game), game.P1().Pool.Total, In(game, spell)));
    }

    [Theory]
    [InlineData("nonartifact", "Swamp", "Victim", "Elf,Goat,Victim,Viscerid Drone")]
    [InlineData("snow", "Snow-Covered Swamp", "Golem", "Elf,Goat,Golem,Victim,Viscerid Drone")]
    public void Viscerid_Drone_destroys_past_regeneration_for_a_creature_and_a_Swamp(string text, string swamp, string target, string offered)
    {
        var game = Start(new Do($"{target}|Goat|{swamp}"));
        var it = Play(game, "Viscerid Drone", "{1}{U}");
        var goat = Mine(game, name: "Goat");
        Mine(game, name: "Elf");
        Put(game, "Forest");
        var victim = Put(game, Named("Drudge Skeletons") with { Name = "Victim" }, P1);
        var golem = Put(game, Named("Drudge Skeletons") with { Name = "Golem", Types = ["Artifact", "Creature"] }, P1);
        Assert.False(Offered(game, it));
        var land = Put(game, swamp);
        Assert.Equal(text == "snow", Offered(game, it, text: "snow"));
        foreach (var bones in new[] { victim, golem }) Pay(game, bones, "{B}", by: P1);
        Pay(game, it, "{T}", text);
        Assert.Equal(("Graveyard,Graveyard", target == "Golem" ? "Battlefield,Graveyard" : "Graveyard,Battlefield", offered), (Zones(game, goat, land), Zones(game, victim, golem), Of(game).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(c => Name(game.State, c)).Order())).First(x => x.Contains(target))));
    }

    [Theory]
    [InlineData("Foe|Mine", true)]
    [InlineData("", false)]
    public void Quest_for_the_Holy_Relic_counts_your_creature_spells_and_equips_a_creature(string wanted, bool anyone)
    {
        var game = Start(new Do(wanted));
        var it = Play(game, "Quest for the Holy Relic", "{W}");
        Say(game, "", "no");
        As(game, Bear, "{1}{G}");
        Assert.Equal(0, Counters(game, it, "quest"));
        Of(game).Picks.Clear();
        As(game, "Shock", "{R}");
        As(game, Body("Cat", keywords: "Flash"), "{1}{G}", by: P1);
        for (var i = 1; i <= 5; i++)
        {
            Assert.False(Offered(game, it));
            var spell = As(game, Bear, "{1}{G}", settle: false);
            Top1(game);
            Assert.Equal((i, Zone.Stack), (Counters(game, it, "quest"), In(game, spell)));
            Settle(game);
        }
        foreach (var bear in game.State.Battlefield.Where(x => x.Controller == P0 && x.Id != it).ToList()) Dies(game, bear.Id);
        if (anyone) Mine(game);
        Foe(game);
        Count(game, it, "quest", 1);
        var blade = Top(game, "Bonesplitter");
        Top(game, Thing("Stone", "{2}", "Artifact"));
        Say(game, "search", "Stone|Bonesplitter");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, anyone ? "Mine" : null, 1), (In(game, it), In(game, blade), game.State.Object(blade).AttachedTo is { } worn ? game.State.Object(worn).Card.Name : null, On(game, "Mine") + (anyone ? 0 : 1)));
    }

    [Fact]
    public void Grimoire_of_the_Dead_raises_every_dead_creature_as_a_black_Zombie()
    {
        var game = Start();
        var it = Play(game, "Grimoire of the Dead", "{4}");
        Assert.False(Offered(game, it, "{1}"));
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, it, text: "remove three"));
            var card = Held(game, i < 3 ? Trick() : Bear);
            Pay(game, it, "{1}{T}", "discard");
            Assert.Equal((i, Zone.Graveyard), (Counters(game, it, "study"), In(game, card)));
            game.Emit(new Untapped(it));
        }
        var theirs = Grave(game, Body("Angel", 4, 4, "Angel", "{W}", "Flying") with { Colors = [Color.White] }, P1);
        Count(game, it, "study", 1);
        Pay(game, it, "{T}", "remove three");
        Assert.Equal((Zone.Graveyard, 2, "4/4 White Black Creature Angel Zombie"), (In(game, it), game.State.Battlefield.Count(), Looks(game, theirs)));
        Assert.Equal((P0, 2), (game.State.Object(theirs).Controller, game.State.Battlefield.Count(x => x.Controller == P0 && Now(game, x.Id).Subtypes.Contains("Zombie"))));
    }

    [Fact]
    public void Voyager_Glidecar_rises_for_good_by_three_others_and_for_a_turn_by_one()
    {
        var game = Start();
        var it = Play(game, "Voyager Glidecar", "{W}");
        Assert.Equal(("1", "White Artifact Vehicle"), (Scried(game), Looks(game, it)));
        ObjectId[] crew = [Mine(game, name: "A"), Mine(game, name: "B")];
        Foe(game);
        Assert.False(Offered(game, it, text: "tap three"));
        crew = [.. crew, Cast(game, Bear)];
        Pay(game, it, text: "tap three");
        Assert.Equal(("TTT", "U", "3/4 White Artifact Creature Vehicle", "3/4 Flying", 1), (Turned(game, crew), Turned(game, it), Looks(game, it), Is(game, it), Counters(game, it)));
        foreach (var one in crew) game.Emit(new Untapped(one));
        Tire(game, crew[0]);
        Assert.False(Offered(game, it, text: "tap three"));
        Turn(game, P1);
        Assert.Equal(("White Artifact Vehicle", ""), (Looks(game, it), Kw(game, it)));
        Pay(game, it, text: "crew");
        Assert.Equal("3/4 White Artifact Creature Vehicle", Looks(game, it));
        Assert.False(Has(game, it, "Flying"));
    }

    [Fact]
    public void Lullmage_Mentor_counters_a_spell_with_seven_Merfolk_and_gains_one()
    {
        var game = Start();
        Mine(game, name: "Bear");
        ObjectId[] school = [.. Enumerable.Range(1, 6).Select(x => Mine(game, 1, 1, $"M{x}", "Merfolk"))];
        var it = Cast(game, "Lullmage Mentor");
        var spell = As(game, Trick("{1}", "Instant"), "{1}", by: P1, settle: false);
        Tire(game, school[0]);
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(school[0]));
        Pay(game, it);
        Assert.Equal(("TTTTTTT", Zone.Graveyard, 1, "1/1 Blue Creature Merfolk"), (Turned(game, [.. school, it]), In(game, spell), Happened<Countered>(game), Made(game)));
        Say(game, "", "no");
        As(game, Trick("{1}", "Instant"), "{1}", by: P1, settle: false);
        As(game, "Counterspell", "{U}{U}");
        Assert.Equal((2, 1), (Happened<Countered>(game), Tokens(game).Count));
    }

    [Fact]
    public void High_Perfect_Morcant_withers_by_each_Elf_and_proliferates()
    {
        var game = Start(null, new Do("Big"));
        var (big, small) = (Foe(game, 9, 9, "Big"), Foe(game));
        var it = Play(game, "High Perfect Morcant", "{2}{B}{G}");
        Assert.Equal((1, 0), (Counters(game, big, "-1/-1"), Counters(game, small, "-1/-1")));
        Come(game, Bear);
        Come(game, Body("Elf", type: "Elf"), P1);
        var (one, two) = (Come(game, Body("Elf", type: "Elf")), Come(game, Body("Elf", type: "Elf")));
        Assert.Equal(3, Counters(game, big, "-1/-1"));
        OnlyAsASorcery(game, it, "", "proliferate");
        Say(game, "", "Big");
        Of(game).Picks["Choose"] = "High Perfect Morcant|Elf|Big";
        Pay(game, it, text: "proliferate");
        Assert.Equal(("TTT", 4, 0), (Turned(game, it, one, two), Counters(game, big, "-1/-1"), Counters(game, small, "-1/-1")));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, text: "proliferate"));
    }

    [Fact]
    public void Inalla_Archmage_Ritualist_copies_wizards_and_drains_seven_with_five()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Inalla, Archmage Ritualist", "{2}{U}{B}{R}");
        Pool(game, "{1}");
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Wizard"), P1);
        Assert.Empty(Tokens(game));
        var mage = Come(game, Body("Mage", 1, 3, "Wizard"));
        var copy = Tokens(game).Single();
        Assert.Equal(("1/3 Haste", "1/3", 0), (Is(game, copy.Id), Is(game, mage), game.P0().Pool.Total));
        Come(game, Body("Mage", type: "Wizard"));
        Assert.Single(Tokens(game));
        Assert.False(Offered(game, it, text: "lose"));
        Come(game, Body("Mage", type: "Wizard"));
        Pay(game, it, text: "lose");
        Assert.Equal(("20:13", 5), (Lives(game), game.State.Battlefield.Count(x => x.Tapped)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Mossbridge_Troll_always_regenerates_and_grows_by_ten_power_of_others()
    {
        var game = Start(new Do("Giant|Mouse"));
        var it = Play(game, "Mossbridge Troll", "{5}{G}{G}");
        game.DestroyTogether([it], false);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.DestroyTogether([it], false);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.Emit(new Untapped(it));
        var (giant, mouse) = (Mine(game, 9, 9, "Giant"), Cast(game, Body("Mouse", 1, 1)));
        Tire(game, mouse);
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(mouse));
        Pay(game, it);
        Assert.Equal(("25/25", "UTT"), (PT(game, it), Turned(game, it, giant, mouse)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData(true, 2, Zone.Graveyard)]
    [InlineData(false, 0, Zone.Hand)]
    public void Resonance_Technician_investigates_twice_for_a_discard(bool yes, int clues, Zone card)
    {
        var game = Start(new Do(yes: yes));
        var held = Held(game, Trick());
        var it = Play(game, "Resonance Technician", "{3}{U}{R}");
        Assert.Equal(("4/4 Flying", clues, card), (Is(game, it), On(game, "Clue"), In(game, held)));
        game = Start();
        Play(game, "Resonance Technician", "{3}{R}{R}");
        Assert.Equal(0, On(game, "Clue"));
    }

    [Theory]
    [InlineData("Shock", "{R}", 1, "Foe", "20:18")]
    [InlineData("Inspiration", "{3}{U}", 4, "P0", "20:20")]
    public void Resonance_Technician_copies_a_spell_for_as_many_artifacts_as_it_costs(string spell, string mana, int stones, string second, string lives)
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Resonance Technician");
        var foe = Foe(game, 4, 4);
        ObjectId[] all = [Stone(game), Stone(game), Stone(game), Stone(game), Stone(game, P1)];
        foreach (var stone in all.Skip(stones - 1)) Tire(game, stone);
        As(game, Trick("{5}", "Instant"), "{5}", settle: false);
        As(game, "Shock", "{R}", by: P1, settle: false);
        As(game, spell, mana, settle: false);
        Assert.False(Offered(game, it, text: "copy"));
        foreach (var stone in all) game.Emit(new Untapped(stone));
        Say(game, "Choose a target", spell + "|" + second);
        Pay(game, it, "{T}", "copy", settle: false);
        Assert.Equal((stones, false), (all.Count(x => Tapped(game, x)), Tapped(game, all[4])));
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((second == "P0" ? 0 : 2, second == "P0" ? 2 : 0, "20:20"), (Damage(game, foe), Hand(game), Lives(game)));
        ResolveTop(game);
        Assert.Equal((second == "P0" ? 2 : 0, second == "P0" ? 2 : 0, lives), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Fact]
    public void Heap_Gate_taps_another_Gate_for_a_Treasure()
    {
        var game = Start();
        var it = PlayLand(game, "Heap Gate");
        Assert.Equal("C", TapsFor(game, it));
        Assert.False(Offered(game, it, "{1}", "tap an untapped"));
        Put(game, "Forest");
        game.Emit(new Tapped(game.Find("Forest", Zone.Battlefield).Id));
        var gate = Put(game, Thing("Gate", "", "Land") with { Subtypes = ["Gate"] }, P0);
        Assert.False(Offered(game, it, "", "tap an untapped"));
        Pay(game, it, "{1}{T}", "tap an untapped");
        Assert.Equal((true, "Colorless Artifact Treasure"), (Tapped(game, gate), Made(game)));
        game.Emit(new Untapped(it));
        Pool(game, "{1}");
        Say(game, "color", "Blue");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("any color")), P0);
        Assert.Equal("U", Pooled(game));
    }

    [Fact]
    public void Vodalian_War_Machine_attacks_by_tapping_Merfolk_and_takes_them_down_with_it()
    {
        var game = Start(new Do("One"));
        var it = Play(game, "Vodalian War Machine", "{1}{U}{U}");
        Assert.Equal("0/4 Defender", Is(game, it));
        Mine(game);
        Assert.False(Offered(game, it));
        ObjectId[] school = [Mine(game, name: "One", type: "Merfolk"), Cast(game, Body("Two", type: "Merfolk")), Mine(game, name: "Three", type: "Merfolk"), Mine(game, name: "Four", type: "Merfolk")];
        Assert.Equal("", Declare(game, it));
        Go(game, Step.Main1);
        Pay(game, it, text: "attack");
        Say(game, "", "Two");
        Pay(game, it, text: "+2/+1");
        Assert.Equal(("2/5", "TTUU"), (PT(game, it), Turned(game, school)));
        Assert.Equal("Vodalian War Machine", Declare(game, it));
        Tire(game, school[2]);
        Dies(game, it);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, school));
    }

    [Fact]
    public void Vodalian_War_Machine_is_strengthened_and_let_go_for_the_turn_only()
    {
        var game = Start(new Do("One"));
        var it = Put(game, "Vodalian War Machine");
        ObjectId[] school = [Mine(game, name: "One", type: "Merfolk"), Mine(game, name: "Two", type: "Merfolk")];
        Pay(game, it, text: "attack");
        Pay(game, it, text: "+2/+1");
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal(("0/4", ""), (PT(game, it), Declare(game, it)));
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield", Zones(game, school));
    }

    [Fact]
    public void Keldon_Battlewagon_rolls_once_on_the_power_of_those_tapped()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Keldon Battlewagon", "{5}");
        Assert.Equal("0/3 Trample", Is(game, it));
        Mine(game, 4, 1, "Ox");
        Pay(game, it);
        Assert.Equal(("4/3", true), (PT(game, it), Tapped(game, game.Find("Ox").Id)));
        Assert.Equal("Keldon Battlewagon", Declare(game, it));
        Blocks(game);
        Mine(game, 3, 1, "Hen");
        Pay(game, it);
        Go(game, Step.CombatDamage);
        Assert.Equal(("20:13", Zone.Battlefield), (Lives(game), In(game, it)));
        Go(game, Step.EndCombat);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Keldon_Battlewagon_cannot_block_and_grows_for_the_turn_only()
    {
        var game = Start();
        var it = Put(game, "Keldon Battlewagon");
        Mine(game, 4, 1, "Ox");
        Pay(game, it);
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Assert.Equal("0/3", PT(game, it));
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Strike(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Tenth_District_Hero_becomes_a_Detective_then_Mileva_by_evidence()
    {
        var game = Start();
        var it = Play(game, "Tenth District Hero", "{1}{W}");
        var mine = Mine(game);
        Grave(game, Trick("{1}"));
        Assert.False(Offered(game, it, "{1}{W}", "evidence 2"));
        Grave(game, Trick("{3}"));
        Pay(game, it, "{2}{W}", "evidence 4");
        Assert.Equal(("2/3 White Creature Human", 2), (Looks(game, it), game.P0().Exile.Count));
        Grave(game, Trick("{2}"));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{1}{W}", "evidence 2");
        Assert.Equal(("5/5 White Creature Detective Human", "5/5 Vigilance", 3), (Looks(game, it), Is(game, it), game.P0().Exile.Count));
        Grave(game, Trick("{4}"));
        Assert.Empty(Now(game, it).Supertypes);
        Pay(game, it, "{2}{W}", "evidence 4");
        Assert.Equal(("6/6 Vigilance", "2/2 Indestructible", "Legendary"), (Is(game, it), Is(game, mine), string.Join(",", Now(game, it).Supertypes)));
        Turn(game, P1);
        Assert.Equal(("6/6 Vigilance", "2/2 Indestructible"), (Is(game, it), Is(game, mine)));
    }

    [Fact]
    public void Dawnhand_Dissident_surveils_and_exiles_by_blight_and_casts_for_counters()
    {
        var game = Start(new Do("Ox|Theirs"));
        var it = Play(game, "Dawnhand Dissident", "{B}");
        var ox = Mine(game, 9, 9, "Ox");
        Foe(game);
        Pay(game, it, "{T}", "surveil");
        Assert.Equal((1, "1"), (Counters(game, ox, "-1/-1"), Surveiled(game)));
        game.Emit(new Untapped(it));
        var (cat, rune, theirs) = (Grave(game, Body("Cat", keywords: "Flash")), Grave(game, Trick()), Grave(game, Bear, P1));
        foreach (var card in new[] { "Cat", "Trick", "Test Bear" })
        {
            Say(game, "target", card);
            Pay(game, it, "{T}", "exile target");
            game.Emit(new Untapped(it));
        }
        Assert.Equal((7, "Exile,Exile,Exile"), (Counters(game, ox, "-1/-1"), Zones(game, cat, rune, theirs)));
        Assert.Equal((false, false, true), (Playable(game, rune, "{1}"), Playable(game, theirs, "{1}{G}"), Playable(game, cat, "{1}{G}")));
        Assert.False(Playable(game, cat, "{1}"));
        Turn(game, P1);
        Assert.False(Playable(game, cat, "{1}{G}"));
        Turn(game, P0);
        As(game, cat, "{1}{G}");
        Assert.Equal((Zone.Battlefield, 4), (In(game, cat), Counters(game, ox, "-1/-1")));
        var next = Grave(game, Bear);
        Say(game, "target", "Test Bear");
        Pay(game, it, "{T}", "exile target");
        Count(game, ox, "-1/-1", -4);
        Assert.False(Playable(game, next, "{1}{G}"));
    }

    [Theory]
    [InlineData("{3}", 0)]
    [InlineData("{1}", 2)]
    [InlineData("", 3)]
    public void Giant_Koi_bends_water_to_slip_past_blockers(string mana, int stones)
    {
        var game = Start();
        var it = Play(game, "Giant Koi", "{4}{U}{U}");
        Tire(game, it);
        ObjectId[] helpers = [.. Enumerable.Range(0, stones).Select(x => x == 1 ? Cast(game, Bear) : Stone(game))];
        if (stones > 0)
        {
            Tire(game, helpers[0]);
            Assert.False(Offered(game, it, mana));
            game.Emit(new Untapped(helpers[0]));
        }
        Pay(game, it, mana);
        Assert.Equal(stones, helpers.Count(x => Tapped(game, x)));
        game.Emit(new Untapped(it));
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Giant_Koi_cycles_for_an_Island()
    {
        var game = Start(new Do("Forest|Island"));
        var it = Held(game, "Giant Koi");
        Top(game, "Island");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, "Island"), (In(game, it), HandOf(game)));
    }

    [Fact]
    public void Aang_Swift_Savior_airbends_a_creature_which_its_owner_may_cast_for_two()
    {
        var game = Start(new Do("Aang, Swift Savior|Foe"));
        var foe = Foe(game, cost: "{5}{G}");
        var it = Play(game, "Aang, Swift Savior // Aang and La, Ocean's Fury", "{1}{W}{U}");
        Assert.Equal(("2/3 Flash,Flying", Zone.Exile), (Is(game, it), In(game, foe)));
        Assert.False(Playable(game, foe, "{2}"));
        Turn(game, P1);
        Assert.False(Playable(game, foe, "{1}", P1));
        Assert.True(Playable(game, foe, "{2}", P1));
    }

    [Fact]
    public void Aang_Swift_Savior_airbends_a_spell_or_nothing()
    {
        var game = Start(new Do("Shock"));
        Turn(game, P1);
        Mine(game);
        var spell = As(game, "Shock", "{R}", by: P1, settle: false);
        var it = As(game, "Aang, Swift Savior // Aang and La, Ocean's Fury", "{1}{W}{U}");
        Assert.Equal((Zone.Battlefield, Zone.Exile, "20:20", 0), (In(game, it), In(game, spell), Lives(game), Happened<DamageDealt>(game)));
        Assert.True(Playable(game, spell, "{2}", P1));
        game = Start(new Do(few: true, wants: "nobody"));
        Say(game, "target", "");
        var foe = Foe(game);
        Play(game, "Aang, Swift Savior // Aang and La, Ocean's Fury", "{1}{W}{U}");
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Aang_Swift_Savior_turns_into_Aang_and_La_by_eight_waterbent()
    {
        var game = Start();
        var it = Put(game, "Aang, Swift Savior // Aang and La, Ocean's Fury");
        Tire(game, it);
        ObjectId[] helpers = [.. Enumerable.Range(0, 5).Select(x => Stone(game))];
        Tire(game, helpers[0]);
        Assert.False(Offered(game, it, "{3}"));
        game.Emit(new Untapped(helpers[0]));
        Pay(game, it, "{3}");
        Assert.Equal((5, "5/5 Reach,Trample"), (helpers.Count(x => Tapped(game, x)), Is(game, it)));
        game.Emit(new Untapped(it));
        var (tapped, other, foe) = (Mine(game), Mine(game), Foe(game));
        Tire(game, tapped, foe);
        Declare(game, it);
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", it, tapped, other, foe));
    }

    [Theory]
    [InlineData("Food", 1, "Trick,Trick")]
    [InlineData("Trick", 0, "")]
    public void Camellia_the_Seedmiser_forages_to_strengthen_the_other_Squirrels(string way, int made, string grave)
    {
        var game = Start();
        var it = Play(game, "Camellia, the Seedmiser", "{1}{B}{G}");
        var (squirrel, bear, theirs) = (Mine(game, type: "Squirrel"), Mine(game), Foe(game, type: "Squirrel"));
        Assert.Equal("3/3 Menace; 2/2 Menace; 2/2; 2/2", Is(game, it, squirrel, bear, theirs));
        for (var i = 0; i < 2; i++) Grave(game, Trick());
        Assert.False(Offered(game, it, "{2}"));
        if (way == "Food") Put(game, Thing("Food", "", "Artifact") with { Subtypes = ["Food"], IsToken = true }, P0);
        else Grave(game, Trick());
        Pay(game, it, "{2}");
        Assert.Equal(("0,1,0,0", made, grave), (Counted(game, "+1/+1", it, squirrel, bear, theirs), Tokens(game).Count, GraveOf(game)));
        Assert.Equal(made == 1 ? "2/2 Green Creature Squirrel" : "", Made(game));
    }

    [Fact]
    public void Thespians_Stage_becomes_a_land_and_keeps_the_ability()
    {
        var game = Start(new Do("Cradle"));
        var it = PlayLand(game, "Thespian's Stage");
        Assert.Equal("C", TapsFor(game, it));
        var cradle = Put(game, Named("Academy Ruins") with { Name = "Cradle", Supertypes = [] }, P1);
        Put(game, "Mountain", P1);
        Pay(game, it, "{2}{T}", "becomes a copy");
        Assert.Equal(("Cradle", true), (game.State.Object(it).Card.Name, Tapped(game, it)));
        game.Emit(new Untapped(it));
        var artifact = Grave(game, "Bonesplitter");
        Say(game, "target", "Bonesplitter");
        Pay(game, it, "{1}{U}{T}", "artifact");
        Assert.Equal(artifact, game.P0().Library[0]);
        game.Emit(new Untapped(it));
        Say(game, "target", "Mountain");
        Pay(game, it, "{2}{T}", "becomes a copy");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("Mountain", "R"), (game.State.Object(it).Card.Name, TapsFor(game, it)));
        Assert.True(Offered(game, it, "{2}", "becomes a copy"));
    }

    [Fact]
    public void Profane_Procession_keeps_three_cards_and_Tomb_of_the_Dusk_Rose_gives_them_to_you()
    {
        var game = Start(new Do("One"));
        var it = Play(game, "Profane Procession // Tomb of the Dusk Rose", "{1}{W}{B}");
        ObjectId[] foes = [Foe(game, name: "One"), Token(game, "Two", P1), Foe(game, name: "Three"), Foe(game, 6, 6, name: "Four")];
        var stray = Put(game, Body("Stray"), P1, Zone.Exile);
        foreach (var name in new[] { "One", "Two", "Three", "Four" })
        {
            Assert.Contains("Enchantment", Now(game, it).Types);
            Say(game, "target", name);
            Pay(game, it, "{3}{W}{B}");
        }
        Assert.Equal(("Exile,Gone,Exile,Exile", "Colorless Land"), (Places(game, foes), Looks(game, it)));
        Assert.Equal(("WUBRG", "Legendary"), (string.Concat("WUBRG".Where(TapsFor(game, it).Contains)), string.Join(",", Now(game, it).Supertypes)));
        Say(game, "", "Stray|Four");
        Pay(game, it, "{2}{W}{B}{T}");
        Assert.Equal(("Exile,Gone,Exile,Battlefield", Zone.Exile, P0), (Places(game, foes), In(game, stray), game.State.Object(foes[3]).Controller));
        Assert.DoesNotContain("Stray", Offer(game));
    }

    [Fact]
    public void Academy_Ruins_puts_an_artifact_of_your_graveyard_on_your_library()
    {
        var game = Start();
        var it = PlayLand(game, "Academy Ruins");
        Assert.Equal("C", TapsFor(game, it));
        var (stone, _, _) = (Grave(game, Thing("Stone", "{2}", "Artifact")), Grave(game, Bear), Grave(game, Thing("Theirs", "{2}", "Artifact"), P1));
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((stone, "Stone"), (game.P0().Library[0], Offer(game)));
    }

    [Fact]
    public void Shuris_Fabricator_makes_vibranium_and_rebuilds_an_artifact_once()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Shuri's Fabricator", "{4}");
        var tokens = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal(("TT", true, "Colorless Artifact Vibranium"), (Turned(game, tokens), Has(game, tokens[0], "Indestructible"), Looks(game, tokens[1])));
        var (stone, _) = (Grave(game, Thing("Stone", "{2}", "Artifact")), Grave(game, Thing("Theirs", "{2}", "Artifact"), P1));
        OnlyAsASorcery(game, it, "{6}", "return");
        Pay(game, it, "{6}{T}", "return");
        Assert.Equal((Zone.Battlefield, 1, "Stone"), (In(game, stone), Counters(game, stone, "finality"), Offer(game)));
        Dies(game, stone);
        Assert.Equal(Zone.Exile, In(game, stone));
        foreach (var token in tokens) game.Emit(new Untapped(token));
        Assert.Equal((false, true), (Playable(game, Held(game, Trick("{2}"))), Playable(game, Held(game, Thing("Gem", "{2}", "Artifact")))));
    }

    [Fact]
    public void Linessa_Zephyr_Mage_returns_a_creature_that_costs_X()
    {
        var game = Start(new Do("Cheap|Dear", number: 3));
        var it = Play(game, "Linessa, Zephyr Mage", "{3}{U}");
        var (cheap, dear) = (Foe(game, name: "Cheap"), Foe(game, name: "Dear", cost: "{2}{G}"));
        Assert.False(Offered(game, it, "{2}{U}"));
        Pay(game, it, "{3}{U}{U}{T}", "mana value x", x: true);
        Assert.Equal(("Battlefield,Hand", "Dear"), (Zones(game, cheap, dear), Offer(game)));
    }

    [Fact]
    public void Linessa_Zephyr_Mage_has_a_player_take_back_one_of_each_kind_by_grandeur()
    {
        var game = Start(new Do("P1"), new Do("Golem|Charm|Spare"));
        var it = Put(game, "Linessa, Zephyr Mage");
        Held(game, Trick());
        Assert.False(Offered(game, it, text: "another card named"));
        var other = Held(game, "Linessa, Zephyr Mage");
        ObjectId[] all = [Put(game, Body("Golem") with { Types = ["Artifact", "Creature"] }, P1), Foe(game), Stone(game, P1), Charm(game, P1), Charm(game, P1, "Spare"), Wonder(game, P1)];
        Pay(game, it, text: "another card named");
        Assert.Equal((Zone.Graveyard, "Hand,Battlefield,Hand,Hand,Battlefield,Hand"), (In(game, other), Zones(game, all)));
    }

    [Fact]
    public void Secret_Tunnel_hides_two_of_a_kind()
    {
        var game = Start(new Do("One|Odd|Two"));
        var it = PlayLand(game, "Secret Tunnel");
        Assert.Equal("C", TapsFor(game, it));
        var one = Mine(game, name: "One", type: "Elf Scout");
        Mine(game, name: "Odd", type: "Bear");
        Foe(game, name: "Foe", type: "Elf");
        Assert.False(Offered(game, it, "{4}", "two target"));
        var (two, foe) = (Mine(game, name: "Two", type: "Scout"), Foe(game));
        Pay(game, it, "{4}{T}", "two target");
        Declare(game, one, two, game.Find("Odd").Id);
        Assert.Equal(("", "", "Foe"), (Blocks(game, (foe, one)), Blocks(game, (foe, two)), Blocks(game, (foe, game.Find("Odd").Id))));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Declare(game, two);
        Assert.Equal("Foe", Blocks(game, (foe, two)));
    }

    [Fact]
    public void Secret_Tunnel_cannot_be_blocked_once_it_walks()
    {
        var game = Start(new Do("Secret Tunnel"));
        var it = Put(game, "Secret Tunnel");
        var mage = Put(game, "Skarrg Guildmage");
        var foe = Foe(game);
        Tire(game, it);
        Pay(game, mage, "{1}{R}{G}", "land you control");
        game.Emit(new Untapped(it));
        Assert.Equal(("Secret Tunnel", ""), (Declare(game, it), Blocks(game, (foe, it))));
        Strike(game);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void The_Destined_Thief_hides_another_and_draws_by_the_party()
    {
        var game = Start(new Do("The Destined Thief|Mine"));
        var it = Play(game, "The Destined Thief", "{2}{U}");
        var (mine, foe) = (Mine(game, type: "Cleric"), Foe(game));
        Pay(game, it, "{U}{T}");
        game.Emit(new Untapped(it));
        Declare(game, it, mine);
        Assert.Equal(("", ""), (Blocks(game, (foe, it)), Blocks(game, (foe, mine))));
        Strike(game);
        Assert.Equal(("20:16", 0, 1), (Lives(game), Hand(game), Buried(game)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Mine(game, name: "W", type: "Warrior");
        Mine(game, name: "Z", type: "Wizard");
        Declare(game, it, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
        Dies(game, foe);
        Strike(game);
        Assert.Equal((3, 1), (Hand(game), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Forest")));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Spinerock_Knoll_plays_what_it_hid_after_seven_damage(int damage, bool played)
    {
        var game = Start(new Do("Dragon"));
        var cards = Deck(game, "Forest Rune:1:Instant Dragon:7 Hen:2 Next:3");
        var it = PlayLand(game, "Spinerock Knoll");
        Assert.Equal((true, "Battlefield,Exile", true, "Next"), (Tapped(game, it), Zones(game, it, cards[2]), game.State.Object(cards[2]).FaceDown, Tops(game, 1)));
        Assert.Equal("R", TapsFor(game, it));
        var (one, two) = (Mine(game), Foe(game));
        Hit(game, one, P1, 4);
        Hit(game, two, P1, damage - 4);
        Hit(game, two, P0, 7);
        Pay(game, it, "{R}{T}", "play the exiled");
        Assert.Equal(played ? Zone.Battlefield : Zone.Exile, In(game, cards[2]));
    }

    [Fact]
    public void Brown_Ouphe_counters_an_ability_of_an_artifact()
    {
        var game = Start();
        var it = Play(game, "Brown Ouphe", "{G}");
        var (bomb, mage) = (Put(game, "Ratchet Bomb", P1), Put(game, "Prodigal Pyromancer", P1));
        Pay(game, mage, "{T}", by: P1, settle: false);
        Assert.False(Offered(game, it, "{1}{G}"));
        Pay(game, bomb, "{T}", "put a charge", P1, settle: false);
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal((0, 1), (Counters(game, bomb, "charge"), Happened<DamageDealt>(game)));
    }

    [Fact]
    public void Worldwalker_Helm_adds_a_Map_to_your_artifact_tokens_and_copies_one()
    {
        var game = Start(new Do("Food"));
        var it = Play(game, "Worldwalker Helm", "{2}{U}");
        Cast(game, "Raise the Alarm");
        Assert.Equal(0, On(game, "Map"));

        Play(game, "Fierce Witchstalker", "{2}{G}{G}");
        Assert.Equal((1, 1), (On(game, "Food"), On(game, "Map")));
        Stone(game);
        Put(game, Thing("Theirs", "", "Artifact") with { IsToken = true }, P1);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((2, 2, "Food,Map"), (On(game, "Food"), On(game, "Map"), Offer(game)));
        Assert.Equal("Colorless Artifact Map", Looks(game, game.Find("Map", Zone.Battlefield).Id));
    }

    [Fact]
    public void Idol_of_False_Gods_spawns_and_wakes_with_eight_counters()
    {
        var game = Start();
        var it = Play(game, "Idol of False Gods", "{2}");
        Assert.Equal("Colorless Artifact Kindred Eldrazi", Looks(game, it));
        Assert.False(Offered(game, it, "{1}"));
        Assert.False(Offered(game, it, "{W}{U}"));
        Pool(game, "{W}{1}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("0/1 Colorless Creature Eldrazi Spawn", true, 0), (Made(game), Tapped(game, it), game.P0().Pool.Total));
        var spawn = Tokens(game).Single().Id;
        game.Take(Abilities(game, spawn).Single(), P0);
        Assert.Equal("C", Pooled(game));
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Dies(game, Foe(game, type: "Eldrazi"));
        Dies(game, Mine(game));
        Count(game, it, "+1/+1", 6);
        Assert.Equal("Colorless Artifact Kindred Eldrazi", Looks(game, it));
        Dies(game, Mine(game, type: "Eldrazi"));
        Assert.Equal("8/8 Colorless Artifact Creature Kindred Eldrazi", Looks(game, it));
        game.Emit(new Untapped(it));
        game.Emit(new SummoningSicknessCleared(P0));
        (_, _, _) = (Stone(game, P1), Stone(game, P1), Stone(game, P1));
        Declare(game, it);
        Assert.Equal(1, On(game, "Stone", P1));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Hobgoblin_Bandit_Lord_burns_for_the_Goblins_that_came_this_turn(bool now, int damage)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Hobgoblin Bandit Lord", "{1}{R}{R}");
        var goblin = Come(game, Body("Goblin", type: "Goblin"));
        Come(game, Body("Goblin", type: "Goblin"), P1);
        Come(game, Bear);
        Assert.Equal("2/3; 3/3", Is(game, it, goblin));
        Dies(game, goblin);
        if (!now)
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        Pay(game, it, "{R}{T}");
        Assert.Equal(($"20:{20 - damage}", now ? 1 : 0), (Lives(game), Happened<DamageDealt>(game)));
    }

    [Theory]
    [InlineData(5, "{1}{G}{G}")]
    [InlineData(9, "{G}{G}")]
    public void The_Skullspore_Nexus_costs_less_by_your_greatest_power(int power, string mana)
    {
        var game = Start();
        (_, _, _) = (Mine(game, power, 1), Mine(game), Foe(game, 12, 12));
        Play(game, "The Skullspore Nexus", mana);
        Assert.Equal(1, On(game, "The Skullspore Nexus"));
    }

    [Fact]
    public void The_Skullspore_Nexus_grows_one_Dinosaur_from_those_that_die_and_doubles_power()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "The Skullspore Nexus");
        var (a, b, token, foe) = (Mine(game, 2, 1), Mine(game, 3, 1), Token(game, power: 7), Foe(game, 4, 4));
        Count(game, a, "+1/+1", 1);
        game.DestroyTogether([a, b, token], false);
        Settle(game);
        Assert.Equal("6/6 Green Creature Dinosaur Fungus", Made(game));
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal("", Made(game));
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{2}{T}");
        Assert.Equal("10/5", PT(game, foe));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("11/6", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Daybreak_Ranger_shoots_flyers_and_becomes_Nightfall_Predator_that_fights()
    {
        var game = Start(new Do("Bird"));
        var it = Play(game, "Daybreak Ranger // Nightfall Predator", "{2}{G}");
        var (bird, foe) = (Foe(game, 1, 3, "Bird", keywords: "Flying"), Foe(game, 3, 5));
        Pay(game, it, "{T}");
        Assert.Equal((2, "Bird"), (Damage(game, bird), Offer(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/2 Green Creature Archer Human Ranger Werewolf", Looks(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("4/4 Green Creature Werewolf", Looks(game, it));
        Go(game, Step.Main1);
        game.Emit(new Untapped(it));
        Say(game, "target", "Foe");
        Pay(game, it, "{R}{T}");
        Assert.Equal((4, 3), (Damage(game, foe), Damage(game, it)));
        (_, _) = (Spell(game, "{1}"), Spell(game, "{1}", by: P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Go(game, Step.Main1);
        (_, _) = (Spell(game, "{1}", by: P1), Spell(game, "{1}", by: P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Chromatic_Orrery_pays_for_every_color_and_draws_for_yours()
    {
        var game = Start();
        var it = Play(game, "Chromatic Orrery", "{7}");
        var spell = Held(game, Trick("{W}{U}{B}"));
        Assert.True(Playable(game, spell, "{R}{R}{1}"));
        Assert.Equal("CCCCC", Yields(game, it));
        game.Emit(new Untapped(it));
        Put(game, Bear with { Colors = [Color.Blue, Color.Green] }, P0);
        Put(game, Bear with { Colors = [Color.Blue] }, P0);
        Put(game, Bear with { Colors = [Color.Red] }, P1);
        Charm(game);
        Put(game, Named("Anthem of Champions"), P0);
        Pay(game, it, "{5}{T}");
        Assert.Equal(1 + 3, Hand(game));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.False(Playable(game, spell, "{R}{R}{1}"));
    }

    [Fact]
    public void Aladdin_holds_artifacts_as_long_as_you_hold_Aladdin()
    {
        var game = Start(new Do("One"));
        var it = Play(game, "Aladdin", "{2}{R}{R}");
        var (one, two) = (Stone(game, P1, "One"), Stone(game, P1, "Two"));
        Foe(game);
        Pay(game, it, "{1}{R}{R}{T}");
        game.Emit(new Untapped(it));
        Say(game, "target", "Two");
        Pay(game, it, "{1}{R}{R}{T}");
        Assert.Equal((P0, P0, "One,Two"), (game.State.Object(one).Controller, game.State.Object(two).Controller, Offer(game)));
        Turn(game, P1);
        Assert.Equal(P0, game.State.Object(one).Controller);
        Dies(game, it);
        Assert.Equal((P1, P1), (game.State.Object(one).Controller, game.State.Object(two).Controller));
    }

    [Fact]
    public void Edifice_of_Authority_holds_a_creature_back_and_with_three_bricks_altogether()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var it = Play(game, "Edifice of Authority", "{3}");
        var (foe, other) = (Put(game, "Prodigal Pyromancer", P1), Foe(game));
        Turn(game, P1);
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, it, "{1}", "until your next turn"));
            Pay(game, it, "{1}{T}", "can't attack this turn");
            Assert.Equal(i, Counters(game, it, "brick"));
            game.Emit(new Untapped(it));
        }
        Assert.True(Offered(game, foe, by: P1));
        Assert.Equal("Foe", Declare(game, foe, other));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        var mine = Mine(game);
        Pay(game, it, "{1}{T}", "until your next turn");
        Assert.False(Offered(game, foe, by: P1));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Turn(game, P1, Step.Untap);
        Assert.False(Offered(game, foe, by: P1));
        Assert.Equal("", Declare(game, foe));
        Turn(game, P0, Step.Untap);
        Assert.True(Offered(game, foe, by: P1));
        Declare(game, mine);
        Assert.Equal("Prodigal Pyromancer", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Immovable_Rod_holds_a_permanent_fast_as_long_as_it_stays_tapped()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var it = Play(game, "Immovable Rod", "{W}");
        var foe = Put(game, Named("Prodigal Pyromancer") with { Keywords = ["Flying"] }, P1);
        Pay(game, it, "{3}{W}");
        Assert.Equal(("1/1", false), (Is(game, foe), Offered(game, foe, by: P1)));
        Say(game, "Untap Immovable Rod", "no");
        Assert.DoesNotContain("Immovable Rod", Offer(game));
        Turn(game, P1, Step.Untap);
        Assert.Equal("", Declare(game, foe));
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, "1/1", 0), (Tapped(game, it), Is(game, foe), Happened<Ventured>(game)));
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Turn(game, P1);
        Of(game).Picks.Clear();
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, "1/1 Flying", 1, true), (Tapped(game, it), Is(game, foe), Happened<Ventured>(game), Offered(game, foe, by: P1)));
    }

    [Fact]
    public void Immovable_Rod_lets_an_Aura_fall()
    {
        var game = Start(new Do("Pacifism"));
        var it = Put(game, "Immovable Rod");
        var aura = Wear(game, "Pacifism", Mine(game), P1);
        Pay(game, it, "{3}{W}{T}");
        Assert.Equal(Zone.Graveyard, In(game, aura));
    }

    [Fact]
    public void Riptide_Replicator_makes_creatures_of_its_color_type_and_counters()
    {
        var game = Start(new Do(number: 3));
        Say(game, "color", "Blue");
        Say(game, "creature type", "Wizard");
        var it = As(game, "Riptide Replicator", "{7}");
        Assert.Equal(3, Counters(game, it, "charge"));
        Pay(game, it, "{4}{T}");
        Assert.Equal("3/3 Blue Creature Wizard", Made(game));
        game.Emit(new Untapped(it));
        Count(game, it, "charge", -1);
        Pay(game, it, "{4}{T}");
        Assert.Equal("2/2 Blue Creature Wizard, 3/3 Blue Creature Wizard", Made(game));
        Assert.Equal(0, Counters(game, As(game, "Riptide Replicator", "{4}"), "charge"));
    }

    [Fact]
    public void Selvala_Heart_of_the_Wilds_rewards_the_greatest_newcomer_and_makes_mana_by_power()
    {
        var game = Start();
        var it = Play(game, "Selvala, Heart of the Wilds", "{1}{G}{G}");
        Come(game, Body("Same", 2));
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Come(game, Body("Great", 4));
        Come(game, Body("Greater", 6), P1);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Say(game, "color", "Red");
        Say(game, "mana", "Red");
        Pool(game, "{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal(("RRRR", 0, true), (Pooled(game), game.State.Stack.Count, Tapped(game, it)));
    }

    /// <summary>Answers "choose a color" with these in turn.</summary>
    sealed class Palette(params string[] colors) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        int _at;

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one && one.Prompt == "Choose a color" ? DecisionResponse.Choose(one.Options.IndexOf(colors[_at++])) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Selvala_Heart_of_the_Wilds_mixes_colors_as_you_like()
    {
        var game = CardPlay.Start(new Palette("Red", "White", "Blue"));
        var it = Put(game, "Selvala, Heart of the Wilds");
        Mine(game, 3, 3);
        Foe(game, 7, 7);
        Pool(game, "{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal("WUR", Pooled(game));
    }

    [Theory]
    [InlineData(2, 6)]
    [InlineData(0, 0)]
    public void The_Water_Crystal_drowns_the_opponent_by_your_hand_and_four(int hand, int milled)
    {
        var game = Start();
        var it = Play(game, "The Water Crystal", "{2}{U}{U}");
        for (var i = 0; i < hand; i++) Held(game, Trick());
        Assert.Equal((true, false, false), (Playable(game, Held(game, Trick("{1}{U}{U}") with { Colors = [Color.Blue] }, P0), "{U}{U}"), Playable(game, Held(game, Trick("{1}{R}") with { Colors = [Color.Red] }, P1), "{R}", P1), Playable(game, Held(game, Trick("{U}{U}") with { Colors = [Color.Blue] }), "{U}")));
        foreach (var card in game.P0().Hand.Skip(hand).ToList()) game.MoveToZone(card, Zone.Exile);
        Pay(game, it, "{4}{U}{U}{T}");
        Assert.Equal((milled, 0), (Buried(game, P1), Buried(game)));
    }

    [Fact]
    public void Combine_Guildmage_moves_a_counter_between_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Combine Guildmage", "{G}{U}");
        Pay(game, it, "{1}{G}{T}", "this turn");
        var (one, foe) = (Come(game, Body("One")), Come(game, Body("Foe"), P1));
        Assert.Equal("1,0", Counted(game, "+1/+1", one, foe));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        var two = Come(game, Body("Two"));
        Assert.Equal(0, Counters(game, two));
        Say(game, "target", "One|Two");
        var ask = 0;
        Pay(game, it, "{1}{U}{T}", "move", settle: false);
        ask = Of(game).Asked.OfType<ChooseTargets>().Count(x => x.Candidates.Any(c => Name(game.State, c) == "Foe"));
        Settle(game);
        Assert.Equal((0, "0,1,0"), (ask, Counted(game, "+1/+1", one, two, foe)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{U}{T}", "move");
        Assert.Equal("0,1", Counted(game, "+1/+1", one, two));
    }

    [Theory]
    [InlineData("Opt", "{U}", 1, true)]
    [InlineData("Inspiration", "{3}{U}", 2, false)]
    public void Forgers_Foundry_keeps_small_spells_and_casts_them_again(string name, string mana, int drawn, bool kept)
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Forger's Foundry", "{2}{U}");
        var spell = Held(game, name);
        game.TapsForManaByHand = [P0];
        Pool(game, mana.Replace("{U}", ""));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().Single(x => x.Source == it && x.Color == Color.Blue), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.TapsForManaByHand = [];
        Settle(game);
        Assert.Equal((kept ? Zone.Exile : Zone.Graveyard, drawn), (In(game, spell), Hand(game)));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{3}{U}{U}", "you may cast");
        Pay(game, it, "{3}{U}{U}{T}", "you may cast");
        Assert.Equal((Zone.Graveyard, kept ? 2 * drawn : drawn), (In(game, spell), Hand(game)));
    }

    [Theory]
    [InlineData(1, "22:20", 1, 0)]
    [InlineData(0, "20:22", 0, 1)]
    public void Bounty_Board_pays_the_opponents_of_a_marked_creature(int whose, string lives, int mine, int theirs)
    {
        var game = Start(new Do("Marked"));
        var it = Play(game, "Bounty Board", "{3}");
        Assert.Equal(5, TapsFor(game, it).Length);
        var marked = Put(game, Body("Marked"), new PlayerId(whose));
        Dies(game, Foe(game));
        OnlyAsASorcery(game, it, "{1}", "bounty");
        Pay(game, it, "{1}{T}", "bounty");
        Assert.Equal(1, Counters(game, marked, "bounty"));
        Dies(game, marked);
        Assert.Equal((lives, mine, theirs), (Lives(game), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Essence_Bottle_gives_two_life_for_each_elixir()
    {
        var game = Start();
        var it = Play(game, "Essence Bottle", "{2}");
        for (var i = 1; i <= 2; i++)
        {
            Pay(game, it, "{3}{T}", "put an elixir");
            Assert.Equal(i, Counters(game, it, "elixir"));
            game.Emit(new Untapped(it));
        }
        Pay(game, it, "{T}", "remove all");
        Assert.Equal((0, "24:20"), (Counters(game, it, "elixir"), Lives(game)));
    }

    [Fact]
    public void Oblivion_Stone_spares_what_bears_a_fate_counter()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Oblivion Stone", "{3}");
        var (foe, mine, charm, land) = (Foe(game), Mine(game), Charm(game, P1), Wonder(game, P1));
        Pay(game, it, "{4}{T}", "fate counter on target");
        Assert.Equal(1, Counters(game, foe, "fate"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{5}{T}", "sacrifice");
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield,Graveyard", 0), (Zones(game, foe, mine, charm, land, it), Counters(game, foe, "fate")));
    }

    [Fact]
    public void Nova_Pentacle_turns_the_next_damage_on_a_creature_the_opponent_picks()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var it = Play(game, "Nova Pentacle", "{4}");
        Assert.False(Offered(game, it, "{3}"));
        var (mine, foe, other) = (Mine(game, 9, 9), Foe(game, 5, 5), Foe(game, 5, 5, "Other"));
        Pay(game, it, "{3}{T}");
        Assert.Equal("Foe,Mine,Other", Offer(game, "target", P1));
        Hit(game, other, P0, 1);
        Hit(game, foe, P1, 1);
        Hit(game, foe, P0, 3);
        Assert.Equal(("19:19", 3), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 3);
        Assert.Equal("16:19", Lives(game));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}");
        Dies(game, mine);
        Hit(game, foe, P0, 2);
        Assert.Equal("14:19", Lives(game));
    }

    [Theory]
    [InlineData("Festering Newt")]
    [InlineData("Bubbling Cauldron")]
    public void Bogbrew_Witch_finds_her_newt_or_her_cauldron(string name)
    {
        var game = Start(new Do("Test Bear|" + name));
        var it = Play(game, "Bogbrew Witch", "{3}{B}");
        Top(game, Bear);
        var card = Top(game, name);
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Battlefield, true, 41), (In(game, card), Tapped(game, card), Library(game)));
    }

    [Theory]
    [InlineData("Wonder|Forest", "Forest")]
    [InlineData("Wonder|Dross", "Dross")]
    [InlineData("Wonder|Glimmerpost", "Glimmerpost")]
    public void Monument_to_Perfection_finds_basic_Sphere_and_Locus_lands(string wanted, string found)
    {
        var game = Start(new Do(wanted));
        var it = Play(game, "Monument to Perfection", "{2}");
        Deck(game, "Wonder:0:Land");
        Top(game, Thing("Dross", "", "Land") with { Subtypes = ["Sphere"] });
        Top(game, "Glimmerpost");
        Pay(game, it, "{3}{T}", "search");
        Assert.Equal((found, found), (HandOf(game), Names(game, game.Log.OfType<Revealed>().Last(x => x.To is null).Objects)));
    }

    [Fact]
    public void Monument_to_Perfection_wakes_by_nine_names()
    {
        var game = Start();
        var it = Play(game, "Monument to Perfection", "{2}");
        foreach (var land in new[] { "Forest", "Forest", "Plains", "Island", "Swamp", "Mountain", "Cloudpost" }) Tire(game, Put(game, land));
        (_, _, _) = (Put(game, Thing("Other", "", "Land"), P0), Put(game, Thing("One", "", "Land") with { Subtypes = ["Sphere"] }, P0), Put(game, Thing("Three", "", "Land") with { Subtypes = ["Locus"] }, P0));
        Assert.False(Offered(game, it, "{3}", "9/9"));
        Tire(game, Put(game, Thing("Two", "", "Land") with { Subtypes = ["Sphere"] }, P0));
        Pay(game, it, "{3}", "9/9");
        Assert.Equal(("9/9 Colorless Artifact Creature Construct Phyrexian", true, false), (Looks(game, it), Has(game, it, "Indestructible"), Offered(game, it, "{3}")));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((9, "20:11"), (game.P1().Poison, Lives(game)));
        Turn(game, P1);
        Assert.Equal("9/9", PT(game, it));
    }

    [Theory]
    [InlineData("Heart-Piercer Bow")]
    [InlineData("Vial of Dragonfire")]
    public void Renowned_Weaponsmith_finds_a_bow_or_a_vial_and_pays_for_artifacts(string name)
    {
        var game = Start(new Do("Bonesplitter|" + name));
        var it = Play(game, "Renowned Weaponsmith", "{1}{U}");
        Top(game, "Bonesplitter");
        var card = Top(game, name);
        Pay(game, it, "{U}{T}", "search");
        Assert.Equal((Zone.Hand, true, 41), (In(game, card), game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(card)), Library(game)));
        game.Emit(new Untapped(it));
        var vial = Put(game, "Vial of Dragonfire");
        Assert.Equal((true, false, true), (Playable(game, Held(game, Thing("Gem", "{2}", "Artifact"))), Playable(game, Held(game, Trick("{2}"))), Offered(game, vial)));
    }

    [Fact]
    public void Zevlor_Elturel_Exile_has_no_other_opponent_to_copy_for()
    {
        var game = Start(new Do("P1"));
        var it = Cast(game, "Zevlor, Elturel Exile");
        Assert.Equal("4/2 Haste", Is(game, it));
        Pay(game, it, "{2}{T}");
        As(game, "Shock", "{R}");
        Assert.Equal(("20:18", 0), (Lives(game), Happened<SpellCopied>(game)));
    }

    [Fact]
    public void Codie_Vociferous_Codex_forbids_permanents_and_turns_up_a_lesser_spell()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Codie, Vociferous Codex", "{3}");
        Assert.Equal("1/4", PT(game, it));
        Assert.Equal((false, true, true), (Playable(game, Held(game, Bear), "{1}{G}"), Playable(game, Held(game, Trick()), "{1}"), Playable(game, Held(game, "Forest"))));
        foreach (var card in game.P0().Hand.ToList()) game.MoveToZone(card, Zone.Exile);
        var cards = Deck(game, "Ox:1 Rune:3:Instant Forest Deep:5");
        var shock = Put(game, "Shock", P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(shock).Insert(3, shock)));
        Pay(game, it, "{4}{T}", left: 5);
        Assert.Equal(("WUBRG", 0), (Pooled(game), game.State.Stack.Count));
        var spell = Held(game, Trick("{2}{W}", "Sorcery"));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == spell), P0);
        Top1(game);
        Assert.Equal((Zone.Stack, Zone.Exile, "Deep", "Forest,Ox,Rune"), (In(game, spell), In(game, shock), Tops(game, 1), Bottoms(game, 3)));
        Settle(game);
        Assert.True(Playable(game, shock));
        As(game, shock, "");
        Assert.Equal(("20:18", "Deep"), (Lives(game), Tops(game, 1)));
    }

    [Fact]
    public void Codie_Vociferous_Codex_lends_the_spell_for_the_turn_only()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Codie, Vociferous Codex");
        var shock = Top(game, "Shock");
        Pay(game, it, "{4}{T}", left: 5);
        Spell(game, "{2}");
        Assert.Equal((Zone.Exile, true), (In(game, shock), Playable(game, shock)));
        Turn(game, P1);
        Assert.Equal((Zone.Exile, false), (In(game, shock), Playable(game, shock)));
    }

    [Fact]
    public void Calming_Licid_clings_to_a_creature_until_paid_off()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Calming Licid", "{2}{W}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Pay(game, it, "{W}{T}");
        Assert.Equal(("White Enchantment Aura", foe, false), (Looks(game, it), game.State.Object(it).AttachedTo.Value, Offered(game, it, "{W}")));
        Turn(game, P1);
        Assert.Equal("Other", Declare(game, foe, other));
        game.Emit(new CombatEnded());
        Pool(game, "{U}");
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<EndEffect>());
        Pool(game, "{W}");
        game.Take(game.LegalActions(P0).OfType<EndEffect>().Single(), P0);
        Settle(game);
        Assert.Equal(("2/2 White Creature Licid", null), (Looks(game, it), game.State.Object(it).AttachedTo));
        Turn(game, P0, Step.Untap);
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
        Assert.True(Offered(game, it, "{W}"));
    }

    [Fact]
    public void Calming_Licid_goes_with_the_creature_it_clings_to()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Calming Licid");
        var foe = Foe(game);
        Pay(game, it, "{W}{T}");
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Cyclopean_Tomb_mires_lands_and_lets_them_dry_one_an_upkeep_once_gone()
    {
        var game = Start(new Do("Mountain"));
        var it = Play(game, "Cyclopean Tomb", "{4}");
        var (mountain, plains, swamp) = (Put(game, "Mountain", P1), Put(game, "Plains", P1), Put(game, "Swamp", P1));
        Assert.False(Offered(game, it, "{2}"));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{2}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, "B", "Mountain,Plains"), (Counters(game, mountain, "mire"), TapsFor(game, mountain), Offer(game)));
        game.Emit(new Untapped(it));
        Say(game, "target", "Plains");
        Pay(game, it, "{2}{T}");
        Assert.Equal("B", TapsFor(game, plains));
        Dies(game, it);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("1,1,0", Counted(game, "mire", mountain, plains, swamp));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, mountain, "mire") + Counters(game, plains, "mire"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("0,0", "R", "W"), (Counted(game, "mire", mountain, plains), TapsFor(game, mountain), TapsFor(game, plains)));
    }

    [Fact]
    public void Xathrid_Gorgon_petrifies_a_creature_for_good()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var it = Play(game, "Xathrid Gorgon", "{5}{B}");
        Assert.Equal("3/6 Deathtouch", Is(game, it));
        var foe = Put(game, "Prodigal Pyromancer", P1);
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((1, "1/1 Colorless Artifact Creature Human Wizard", "1/1 Defender", false), (Counters(game, foe, "petrification"), Looks(game, foe), Is(game, foe), Offered(game, foe, by: P1)));
        Count(game, foe, "petrification", -1);
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(("1/1 Colorless Artifact Creature Human Wizard", false, ""), (Looks(game, foe), Offered(game, foe, by: P1), Declare(game, foe)));
    }

    [Fact]
    public void Tsabo_Tavoc_slays_a_legend_past_regeneration()
    {
        var game = Start(new Do("Hero"));
        var it = Play(game, "Tsabo Tavoc", "{5}{B}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        var hero = Put(game, Named("Drudge Skeletons") with { Name = "Hero", Supertypes = ["Legendary"] }, P1);
        Foe(game);
        Put(game, Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] }, P1);
        Hit(game, hero, it, 3);
        Assert.Equal(0, Damage(game, it));
        Pay(game, hero, "{B}", by: P1);
        Pay(game, it, "{B}{B}{T}");
        Assert.Equal((Zone.Graveyard, "Hero"), (In(game, hero), Offer(game)));
    }

    [Fact]
    public void Aswan_Jaguar_hunts_a_type_of_the_opponents_deck()
    {
        var game = Start(new Do("Prey"));
        Put(game, Body("Card", type: "Wizard"), P1, Zone.Library);
        var it = Play(game, "Aswan Jaguar", "{1}{G}{G}");
        Assert.Equal("Wizard", game.State.Object(it).Chosen("CreatureType"));
        Foe(game);
        Assert.False(Offered(game, it, "{G}{G}"));
        var prey = Put(game, Named("Drudge Skeletons") with { Name = "Prey", Subtypes = ["Human", "Wizard"] }, P1);
        Pay(game, prey, "{B}", by: P1);
        Pay(game, it, "{G}{G}{T}");
        Assert.Equal((Zone.Graveyard, "Prey"), (In(game, prey), Offer(game)));
    }

    [Fact]
    public void Gogo_Master_of_Mimicry_copies_an_ability_X_times()
    {
        var game = Start(new Do("P1", number: 2));
        var it = Play(game, "Gogo, Master of Mimicry", "{2}{U}");
        var mage = Put(game, "Prodigal Pyromancer");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{4}"));
        Pay(game, mage, "{T}", settle: false);
        Assert.Equal((false, true), (Offered(game, it, "{1}"), Offered(game, it, "{2}")));
        Say(game, "Choose a target", "ability of Prodigal Pyromancer|Foe");
        Pay(game, it, "{4}{T}", x: true, settle: false);
        Settle(game);
        Assert.Equal(("20:19", Zone.Graveyard), (Lives(game), In(game, foe)));
    }

    [Fact]
    public void Gogo_Master_of_Mimicry_is_not_copied_itself()
    {
        var game = Start(new Do("P1", number: 1));
        var (it, echo, mage) = (Put(game, "Gogo, Master of Mimicry"), Put(game, "Echo, Perceptive Prodigy"), Put(game, "Prodigal Pyromancer"));
        Pay(game, mage, "{T}", settle: false);
        Pay(game, it, "{2}{T}", x: true, settle: false);
        Say(game, "Choose a target", "ability of Gogo, Master of Mimicry|P1");
        Pay(game, echo, "{1}{T}", settle: false);
        Settle(game);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Bag_of_Tricks_rolls_for_the_creature_it_finds()
    {
        var game = Start();
        var it = Play(game, "Bag of Tricks", "{1}{G}");
        var cards = Deck(game, "Ox:3 Rune:5:Instant Elk:5 Hen:4");
        Roll(game, 8, 5);
        Pay(game, it, "{4}{G}{T}");
        Assert.Equal(("Library,Library,Battlefield,Library", "Hen", "Ox,Rune"), (Zones(game, cards), Tops(game, 1), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData(1, "Mine")]
    [InlineData(0, "Mine")]
    public void Proteus_Staff_turns_a_creature_into_the_next_of_its_controller(int owner, string left)
    {
        var game = Start(new Do("Victim"));
        var it = Play(game, "Proteus Staff", "{3}");
        var victim = Put(game, Body("Victim"), new PlayerId(owner));
        game.Emit(new ControlChanged(victim, P1));
        Top(game, Body(left));
        var cards = Deck(game, "Plains Rune:1:Instant Elk:5 Hen:4", P1);
        OnlyAsASorcery(game, it, "{2}{U}");
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((Zone.Library, "Library,Library,Battlefield,Library", left, "Hen", P1), (In(game, victim), Zones(game, cards), Tops(game, 1), Tops(game, 1, P1), game.State.Object(cards[2]).Controller));
        Assert.Equal(owner == 0 ? victim : default, owner == 0 ? game.P0().Library.Last() : default);
        Assert.Equal(owner == 1 ? "Plains,Rune,Victim" : "Plains,Plains,Rune", Bottoms(game, 3, P1));
    }

    [Theory]
    [InlineData("Gem", "Ox,Rune")]
    [InlineData("", "Gem,Ox,Rune")]
    public void Muzzio_Visionary_Architect_looks_as_deep_as_your_dearest_artifact(string want, string bottom)
    {
        var game = Start();
        var it = Play(game, "Muzzio, Visionary Architect", "{1}{U}{U}");
        Put(game, Thing("Engine", "{3}", "Artifact"), P0);
        Stone(game);
        Mine(game, cost: "{7}");
        Put(game, Thing("Theirs", "{6}", "Artifact"), P1);
        var cards = Deck(game, "Ox:3 Gem:5:Artifact Rune:1:Instant Crown:9:Artifact");
        Say(game, "Choose", want);
        Say(game, "", want == "" ? "no" : want);
        Pay(game, it, "{3}{U}{T}");
        Assert.Equal((want == "" ? 0 : 1, "Crown", bottom), (On(game, "Gem"), Tops(game, 1), Bottoms(game, want == "" ? 3 : 2)));
        Assert.Equal(Zone.Library, In(game, cards[3]));
    }

    [Fact]
    public void Svella_Ice_Shaper_makes_manaliths_and_casts_one_of_four_free()
    {
        var game = Start(new Do("Divination"));
        var it = Play(game, "Svella, Ice Shaper", "{1}{R}{G}");
        Pay(game, it, "{3}{T}", "icy manalith");
        var rock = Tokens(game).Single();
        Assert.Equal(("Icy Manalith", "Colorless Artifact", "Snow", 5), (rock.Card.Name, Looks(game, rock.Id), string.Join(",", Now(game, rock.Id).Supertypes), TapsFor(game, rock.Id).Length));
        Tire(game, rock.Id);
        game.Emit(new Untapped(it));
        var cards = Deck(game, "Forest Ox:3 Divination Rune:1:Instant Deep:2 Deeper:3 Last:4");
        game.MoveToZone(cards[2], Zone.Exile);
        var real = Put(game, "Divination", P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(real).Insert(2, real)));
        Pay(game, it, "{6}{R}{G}{T}", "look at");
        Assert.Equal((Zone.Graveyard, "Deep,Deeper", "Forest,Ox,Rune", "Last"), (In(game, real), HandOf(game), Bottoms(game, 3), Tops(game, 1)));
        game.Emit(new Untapped(it));
        Of(game).Picks[""] = "no";
        Deck(game, "Shock");
        Pay(game, it, "{6}{R}{G}{T}", "look at");
        Assert.Equal((4, 2), (game.P0().Library.TakeLast(4).Count(x => game.State.Object(x).Card.Name is "Shock" or "Last" or "Forest"), Hand(game)));
    }

    [Theory]
    [InlineData(6, true, true, true)]
    [InlineData(6, false, true, false)]
    [InlineData(7, false, false, false)]
    [InlineData(5, true, true, false)]
    public void Search_for_Azcanta_surveils_and_finds_the_ruin_with_seven_cards(int grave, bool bin, bool wants, bool turned)
    {
        var game = Start(new Do(yes: wants));
        var it = Play(game, "Search for Azcanta // Azcanta, the Sunken Ruin", "{1}{U}");
        for (var i = 0; i < grave; i++) Grave(game, Trick());
        var top = Top(game, Trick(name: "Top"));
        Say(game, "surveil", bin ? "Top|yes" : "no");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Surveiled(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("1", bin ? Zone.Graveyard : Zone.Library, turned ? "Colorless Land" : "Blue Enchantment"), (Surveiled(game), In(game, top), Looks(game, it)));
    }

    /// <summary>The back of a card, face up since it was turned over.</summary>
    static ObjectId Back(Game game, string name)
    {
        var it = Put(game, name);
        game.Emit(new Transformed(it));
        return it;
    }

    [Theory]
    [InlineData("Gem", "Gem", "Forest,Ox,Rune")]
    [InlineData("", "", "Forest,Gem,Ox,Rune")]
    public void Azcanta_the_Sunken_Ruin_finds_a_noncreature_nonland_among_four(string want, string hand, string bottom)
    {
        var game = Start(new Do(want, few: true));
        var it = Back(game, "Search for Azcanta // Azcanta, the Sunken Ruin");
        Assert.Equal("U", TapsFor(game, it));
        Deck(game, "Ox:3 Forest Gem:5:Artifact Rune:1:Instant Deep:9:Instant");
        if (want == "") Say(game, "", "no");
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((hand, bottom, "Deep"), (HandOf(game), Bottoms(game, want == "" ? 4 : 3), Tops(game, 1)));
        if (want != "") Assert.Equal(("Gem,Rune", "Gem"), (Offer(game), Names(game, game.Log.OfType<Revealed>().Last(x => x.To is null).Objects)));
    }

    [Fact]
    public void Twists_and_Turns_scries_before_exploring_and_becomes_a_maze_with_seven_lands()
    {
        var game = Start(new Do("Mine"));
        Top(game, "Forest");
        var mine = Mine(game);
        var it = Play(game, "Twists and Turns // Mycoid Maze", "{G}");
        Assert.Equal(("1", 1), (Scried(game), Hand(game) + Counters(game, mine)));
        for (var i = 0; i < 5; i++) Put(game, "Forest");
        for (var i = 0; i < 7; i++) Put(game, "Plains", P1);
        PlayLand(game, "Forest");
        Assert.Equal("Green Enchantment", Looks(game, it));
        Settle(game);
        Enter(game, "Forest");
        Assert.Equal(("Colorless Land Cave", "G"), (Looks(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("Ox", "Ox", "Forest,Gem,Rune")]
    [InlineData("", "", "Forest,Gem,Ox,Rune")]
    public void Mycoid_Maze_of_Twists_and_Turns_finds_a_creature_among_four(string want, string hand, string bottom)
    {
        var game = Start(new Do("Gem|" + want, few: true));
        var it = Back(game, "Twists and Turns // Mycoid Maze");
        Deck(game, "Ox:3 Forest Gem:5:Artifact Rune:1:Instant Deep:9");
        if (want == "") Say(game, "", "no");
        Pay(game, it, "{3}{G}{T}");
        Assert.Equal((hand, bottom, "Deep"), (HandOf(game), Bottoms(game, want == "" ? 4 : 3), Tops(game, 1)));
        if (want != "") Assert.Equal("Ox", Names(game, game.Log.OfType<Revealed>().Last(x => x.To is null).Objects));
    }

    [Theory]
    [InlineData("Ox:1 Rune:1:Instant Forest Next:2", "20:18", "Forest,Ox,Rune")]
    [InlineData("Ox:1 Rune:1:Instant Hen:2 Mountain Next:2", "20:14", "Hen,Mountain,Ox,Rune")]
    [InlineData("Forest Next:2", "20:20", "Forest")]
    public void Goblin_Charbelcher_fires_all_above_a_land_and_twice_above_a_Mountain(string deck, string lives, string bottom)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Goblin Charbelcher", "{4}");
        Deck(game, deck);
        Pay(game, it, "{3}{T}");
        Assert.Equal((lives, bottom, "Next"), (Lives(game), Bottoms(game, bottom.Split(',').Length), Tops(game, 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whip_of_Erebos_lends_a_creature_that_ends_in_exile(bool dies)
    {
        var game = Start();
        var it = Play(game, "Whip of Erebos", "{2}{B}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("2/2 Lifelink; 2/2", Is(game, mine, foe));
        var card = Grave(game, Body("Back"));
        (_, _) = (Grave(game, Body("Theirs"), P1), Grave(game, Trick()));
        OnlyAsASorcery(game, it, "{2}{B}{B}");
        Pay(game, it, "{2}{B}{B}{T}");
        Assert.Equal((Zone.Battlefield, "2/2 Haste,Lifelink", "Back"), (In(game, card), Is(game, card), Offer(game)));
        if (dies) Dies(game, card);
        else Go(game, Step.End);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, card), In(game, mine)));
    }

    [Fact]
    public void Queen_Kayla_bin_Kroog_swaps_her_hand_and_returns_one_card_of_each_small_cost()
    {
        var game = Start(new Do("One|Two|Three"));
        var it = Play(game, "Queen Kayla bin-Kroog", "{1}{R}{W}");
        OnlyAsASorcery(game, it, "{4}");
        Grave(game, Body("Old", cost: "{2}"));
        ObjectId[] cards = [Held(game, Body("One", cost: "{1}")), Held(game, Body("First", cost: "{1}")), Held(game, Thing("Two", "{2}", "Artifact")), Held(game, Body("Three", cost: "{3}")), Held(game, Body("Four", cost: "{4}")), Held(game, Trick("{3}", "Sorcery", "Spell"))];
        Pay(game, it, "{4}{T}");
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Battlefield,Graveyard,Graveyard", "First,Four,Old,Spell", 6, 34), (Zones(game, cards), GraveOf(game), Hand(game), Library(game)));
    }

    [Fact]
    public void Queen_Kayla_bin_Kroog_may_return_nothing()
    {
        var game = Start(new Do("nobody", yes: false, few: true));
        var it = Put(game, "Queen Kayla bin-Kroog");
        var card = Held(game, Body("One", cost: "{1}"));
        Say(game, "Choose", "");
        Pay(game, it, "{4}{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Fact]
    public void Braided_Net_ties_a_permanent_down_while_it_is_tapped()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var it = Play(game, "Braided Net // Braided Quipu", "{2}{U}");
        var mage = Put(game, "Prodigal Pyromancer", P1);
        Wonder(game, P1);
        Pay(game, it, "{T}", "net counter");
        Assert.Equal((2, true, "Prodigal Pyromancer"), (Counters(game, it, "net"), Tapped(game, mage), Offer(game)));
        game.Emit(new Untapped(mage));
        Assert.True(Offered(game, mage, by: P1));
        Count(game, it, "net", -2);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, text: "net counter"));
    }

    [Fact]
    public void Braided_Net_locks_abilities_without_a_tap_symbol_too()
    {
        var game = Start(new Do("Drudge Skeletons"));
        var it = Put(game, "Braided Net // Braided Quipu");
        Count(game, it, "net", 1);
        var bones = Put(game, "Drudge Skeletons", P1);
        Pay(game, it, "{T}", "net counter");
        Assert.False(Offered(game, bones, "{B}", by: P1));
        game.Emit(new Untapped(bones));
        Assert.True(Offered(game, bones, "{B}", by: P1));
    }

    [Fact]
    public void Braided_Net_is_crafted_into_a_Quipu_that_draws_and_hides_third_from_the_top()
    {
        var game = Start(new Do("Stone"));
        var it = Put(game, "Braided Net // Braided Quipu");
        Assert.False(Offered(game, it, "{1}{U}", "craft"));
        Stone(game);
        Pay(game, it, "{1}{U}", "craft");
        Assert.Equal((Zone.Battlefield, 0, 1), (In(game, it), On(game, "Stone"), game.P0().Exile.Count));
        (_, _, _) = (Stone(game), Stone(game), Stone(game, P1));
        Deck(game, "One:1 Two:2 Three:3 Four:4 Five:5 Six:6");
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{U}{T}", "draw");
        Assert.Equal(("One,Three,Two", Zone.Library, "Four,Five"), (HandOf(game), In(game, it), Tops(game, 2)));
        Assert.Equal(it, game.P0().Library[2]);
    }

    [Fact]
    public void Echo_Chamber_copies_the_creature_an_opponent_chooses_for_the_turn()
    {
        var game = Start(new Do("Best"), new Do("Worst"));
        var it = Play(game, "Echo Chamber", "{4}");
        Mine(game);
        Assert.False(Offered(game, it, "{4}"));
        (_, _) = (Foe(game, 9, 9, "Best"), Foe(game, 1, 1, "Worst"));
        OnlyAsASorcery(game, it, "{4}");
        Pay(game, it, "{4}{T}");
        var token = Tokens(game).Single();
        Assert.Equal(("Worst", "1/1 Haste", "Best,Worst"), (token.Card.Name, Is(game, token.Id), Offer(game, who: P1)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal(1, On(game, "Worst", P1));
    }

    [Theory]
    [InlineData("Ox", Zone.Hand, "20:20")]
    [InlineData("Hen", Zone.Graveyard, "20:18")]
    public void Vexing_Arcanix_has_a_player_guess_their_top_card(string guess, Zone zone, string lives)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Vexing Arcanix", "{4}");
        var card = Top(game, Body("Ox"), P1);
        Say(game, "name", guess, P1);
        Pay(game, it, "{3}{T}");
        Assert.Equal((zone, lives, true), (In(game, card), Lives(game), game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(card))));
    }

    [Theory]
    [InlineData("Green", "20:20")]
    [InlineData("Guard Dogs", "18:20")]
    public void Guard_Dogs_hold_off_a_creature_that_shares_a_color(string chosen, string lives)
    {
        var game = Start(new Do(chosen));
        var it = Play(game, "Guard Dogs", "{3}{W}");
        Mine(game, name: "Green");
        var foe = Foe(game);
        Turn(game, P1);
        Say(game, "target", "Foe");
        Pay(game, it, "{2}{W}{T}");
        Assert.DoesNotContain("Foe", Offer(game));
        Declare(game, foe);
        Blocks(game);
        Strike(game);
        Assert.Equal(lives, Lives(game));
        Hit(game, foe, P1, 1, combat: false);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Keeper_of_the_Beasts_calls_one_if_outnumbered_as_it_is_activated()
    {
        var game = Start();
        var it = Play(game, "Keeper of the Beasts", "{G}{G}");
        Foe(game);
        Assert.False(Offered(game, it, "{G}"));
        Foe(game);
        Pay(game, it, "{G}{T}", settle: false);
        Assert.Equal("P1", Offer(game));
        Mine(game);
        Settle(game);
        Assert.Equal("2/2 Green Creature Beast", Made(game));
    }

    [Theory]
    [InlineData("Keeper of the Flame", "{R}{R}", "{R}", "20:18")]
    [InlineData("Keeper of the Light", "{W}{W}", "{W}", "23:20")]
    public void Keeper_helps_you_while_an_opponent_has_more_life_as_it_is_activated(string name, string cost, string mana, string lives)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Assert.False(Offered(game, it, mana));
        Gain(game, -1);
        Pay(game, it, mana + "{T}", settle: false);
        Assert.Equal("P1", Offer(game));
        Gain(game, 1);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Crown of Empires", 1)]
    [InlineData("Crown of Empires|Scepter of Empires", 5)]
    public void Throne_of_Empires_musters_five_with_crown_and_scepter(string others, int soldiers)
    {
        var game = Start();
        var it = Play(game, "Throne of Empires", "{4}");
        foreach (var name in others.Split('|', StringSplitOptions.RemoveEmptyEntries)) Put(game, name);
        Put(game, "Scepter of Empires", P1);
        Pay(game, it, "{1}{T}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 White Creature Soldier", soldiers)), Made(game));
    }

    [Theory]
    [InlineData("Scepter of Empires", true, 1)]
    [InlineData("Scepter of Empires|Throne of Empires", false, 0)]
    public void Crown_of_Empires_taps_or_with_the_set_takes_a_creature(string others, bool tapped, int controller)
    {
        var game = Start();
        var it = Play(game, "Crown of Empires", "{2}");
        foreach (var name in others.Split('|')) Put(game, name);
        var foe = Foe(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal((tapped, controller), (Tapped(game, foe), game.State.Object(foe).Controller.Value));
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal(controller, game.State.Object(foe).Controller.Value);
    }

    [Fact]
    public void Azors_Gateway_opens_with_five_costs_exiled()
    {
        var game = Start(new Do("One|Uno|Two|Three|Four|Forest"));
        var it = Play(game, "Azor's Gateway // Sanctum of the Sun", "{2}");
        var stray = Put(game, Body("Stray", cost: "{7}"), P0, Zone.Exile);
        foreach (var (name, cost) in new[] { ("One", "{1}"), ("Uno", "{W}"), ("Two", "{2}"), ("Three", "{3}"), ("Four", "{4}") }) Held(game, Trick(cost, name: name));
        for (var i = 1; i <= 5; i++)
        {
            Pay(game, it, "{1}{T}");
            Assert.Equal((Zone.Exile, 20, true, 5), (In(game, game.Find(new[] { "One", "Uno", "Two", "Three", "Four" }[i - 1]).Id), Life(game), Tapped(game, it), Hand(game)));
            game.Emit(new Untapped(it));
        }
        Pay(game, it, "{1}", left: 0);
        Assert.Equal((25, false, "Colorless Land"), (Life(game), Tapped(game, it), Looks(game, it)));
        Gain(game, -5);
        Say(game, "color", "Blue");
        Assert.Equal(new string('U', 20), Yields(game, it, "U"));
    }

    [Fact]
    public void Nezumi_Shortfang_empties_a_hand_and_flips_into_Stabwhisker()
    {
        var game = Start();
        var it = Play(game, "Nezumi Shortfang // Stabwhisker the Odious", "{1}{B}");
        (_, _) = (Held(game, Trick(), P1), Held(game, Trick(), P1));
        Held(game, Trick());
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((1, "1/1 Black Creature Rat Rogue"), (Hand(game, P1), Looks(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((0, 1, "3/3 Black Creature Rat Shaman", "Legendary"), (Hand(game, P1), Hand(game), Looks(game, it), string.Join(",", Now(game, it).Supertypes)));
        Held(game, Trick(), P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Contested_Game_Ball_goes_to_whoever_hits_its_holder()
    {
        var game = Start();
        var it = Play(game, "Contested Game Ball", "{2}");
        var foe = Foe(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, 1, true), (Hand(game), Counters(game, it, "point"), Tapped(game, it)));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(P0, game.State.Object(it).Controller);
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game);
        Strike(game);
        Assert.Equal((P1, false), (game.State.Object(it).Controller, Tapped(game, it)));
        Count(game, it, "point", 3);
        Pay(game, it, "{2}{T}", by: P1);
        Assert.Equal((Zone.Graveyard, "Colorless Artifact Treasure", "", 1), (In(game, it), Made(game, P1), Made(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Forest", "yes", "Battlefield", "Deep")]
    [InlineData("Forest", "bottom", "Library", "Deep")]
    [InlineData("Ox:3", "bottom", "Library", "Deep")]
    [InlineData("Ox:3", "no", "Library", "Ox")]
    public void Lantern_of_Revealing_sets_a_land_down_or_the_card_under(string card, string answer, string zone, string top)
    {
        var game = Start(new Do(few: true));
        var it = Play(game, "Lantern of Revealing", "{3}");
        Assert.Equal(5, TapsFor(game, it).Length);
        Say(game, "bottom", answer == "no" ? "no" : "yes");
        Say(game, "", answer == "yes" ? "yes" : "no");
        var cards = Deck(game, card + " Deep:2");
        Pay(game, it, "{4}{T}", "look at");
        Assert.Equal((zone, zone == "Battlefield", top, top == "Deep" && zone == "Library"), (Zones(game, cards[0]), Tapped(game, cards[0]), Tops(game, 1), game.P0().Library.Last() == cards[0]));
    }

    [Theory]
    [InlineData("Rune:1:Instant", "yes", "Hand")]
    [InlineData("Rune:1:Sorcery", "graveyard", "Graveyard")]
    [InlineData("Ox:3", "graveyard", "Graveyard")]
    [InlineData("Ox:3", "no", "Library")]
    public void The_Biblioplex_takes_a_spell_or_buries_the_top_card(string card, string answer, string zone)
    {
        var game = Start(new Do(few: true));
        var it = PlayLand(game, "The Biblioplex");
        Assert.Equal("C", TapsFor(game, it));
        Say(game, "graveyard", answer == "no" ? "no" : "yes");
        Say(game, "", answer == "yes" ? "yes" : "no");
        var cards = Deck(game, card);
        for (var i = 1; i <= 8; i++)
        {
            Held(game, Trick());
            Assert.Equal(i == 7, Offered(game, it, "{2}", "look at"));
        }
        game.MoveToZone(game.P0().Hand[0], Zone.Exile);
        Pay(game, it, "{2}{T}", "look at");
        Assert.Equal(zone, Zones(game, cards));
        Assert.Equal(zone == "Hand", game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(cards[0])));
        foreach (var held in game.P0().Hand.ToList()) game.MoveToZone(held, Zone.Exile);
        game.Emit(new Untapped(it));
        Assert.True(Offered(game, it, "{2}", "look at"));
    }

    [Theory]
    [InlineData("Snow-Covered Forest", true, "Hand")]
    [InlineData("Snow-Covered Forest", false, "Library")]
    [InlineData("Forest", true, "Library")]
    public void Frost_Augur_finds_snow_for_snow_mana(string card, bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Frost Augur", "{U}");
        var top = Top(game, card);
        Put(game, "Island");
        Assert.False(Offered(game, it, "{U}"));
        var snow = Put(game, "Snow-Covered Island");
        Assert.True(Offered(game, it));
        Use(game, it);
        Assert.Equal((zone, true, true), (Zones(game, top), Tapped(game, snow), Tapped(game, it)));
        Assert.Equal(zone == "Hand", game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(top)));
    }

    [Theory]
    [InlineData(true, false, "Battlefield", 0, "")]
    [InlineData(false, false, "Battlefield", 2, "Foe")]
    [InlineData(false, true, "Graveyard", 2, "")]
    public void Arcums_Whistle_drives_a_creature_out_unless_its_player_pays(bool pays, bool tapped, string zone, int left, string attacks)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Arcum's Whistle", "{3}");
        var (foe, wall) = (Foe(game), Foe(game, name: "Wall", type: "Wall"));
        Turn(game, P1);
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], null));
        Come(game, Body("New"), P1);
        if (tapped) Tire(game, foe);
        game.Emit(new PoolEmptied(P1));
        Pool(game, "{1}{1}", P1);
        Pool(game, "{3}");
        Assert.Single(Abilities(game, it).ToList());
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("Foe", left), (Offer(game), game.P1().Pool.Total));
        foreach (var agent in _agents.GetValue(game, _ => []).OfType<Do>()) agent.Attacking = [];
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(attacks, string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name)));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{3}"));
        game.Emit(new CombatEnded());
        Go(game, Step.End);
        Assert.Equal((zone, Zone.Battlefield), (Zones(game, foe), In(game, wall)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gilraen_Dunedain_Protector_hides_a_creature_and_brings_it_back(bool atOnce)
    {
        var game = Start(new Do(yes: atOnce));
        var it = Play(game, "Gilraen, Dúnedain Protector", "{2}{W}");
        var mine = Mine(game);
        Foe(game);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Mine", atOnce ? "Battlefield" : "Exile"), (Offer(game), Zones(game, mine)));
        if (!atOnce) Go(game, Step.End);
        Assert.Equal((atOnce ? "2/2" : "2/2 Lifelink,Vigilance", 0, atOnce ? "0,0" : "1,1"), (Is(game, mine), Counters(game, mine), $"{Counters(game, mine, "vigilance")},{Counters(game, mine, "lifelink")}"));
    }

    [Theory]
    [InlineData("0", 2)]
    [InlineData("1", 3)]
    public void Goldberry_River_Daughter_gathers_counters_and_passes_them_on(string number, int moved)
    {
        var game = Start(new Do("Mine", number: 9));
        Say(game, "how many charge", number);
        var it = Play(game, "Goldberry, River-Daughter", "{1}{U}");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "charge", 1);
        Pay(game, it, "{T}", "not on goldberry");
        Assert.Equal("1,1,1,0", string.Join(",", Counters(game, it), Counters(game, it, "charge"), Counters(game, mine), Counters(game, mine, "charge")));
        game.Emit(new Untapped(it));
        Pay(game, it, "{U}{T}", "one or more");
        Assert.Equal(1, Hand(game));
        Assert.Equal(3 - moved, Counters(game, it) + Counters(game, it, "charge"));
        Assert.Equal(moved, Counters(game, mine) + Counters(game, mine, "charge"));
        game.Emit(new Untapped(it));
        foreach (var kind in new[] { "+1/+1", "charge" }) Count(game, it, kind, -Counters(game, it, kind));
        Pay(game, it, "{U}{T}", "one or more");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Plow", "4/4 Trample", "Battlefield,Hand,Hand")]
    [InlineData("Cat", "2/2 Trample", "Hand,Battlefield,Hand")]
    [InlineData("", "", "Hand,Hand,Hand")]
    public void Oviya_Automech_Artisan_builds_from_the_hand(string want, string size, string zones)
    {
        var game = Start(new Do(want, few: true));
        var it = Play(game, "Oviya, Automech Artisan", "{3}{G}");
        ObjectId[] cards = [Held(game, Body("Plow") with { Types = ["Artifact", "Creature"] }), Held(game, Body("Cat")), Held(game, Thing("Gem", "{2}", "Artifact"))];
        if (want == "") Say(game, "", "no");
        Pay(game, it, "{G}{T}");
        Assert.Equal(zones, Zones(game, cards));
        if (want == "") return;
        Assert.Equal("Cat,Plow", Offer(game));
        game.Emit(new SummoningSicknessCleared(P0));
        var made = cards.First(x => In(game, x) == Zone.Battlefield);
        Assert.False(Has(game, made, "Trample"));
        Declare(game, made);
        Assert.Equal(size, Is(game, made));
    }

    [Fact]
    public void Oviya_Automech_Artisan_may_put_down_a_Vehicle()
    {
        var game = Start(new Do("Smuggler's Copter"));
        var it = Put(game, "Oviya, Automech Artisan");
        var copter = Held(game, "Smuggler's Copter");
        Pay(game, it, "{G}{T}");
        Assert.Equal((Zone.Battlefield, 2), (In(game, copter), Counters(game, copter)));
    }

    [Theory]
    [InlineData("P0", "Ox", 1, 0)]
    [InlineData("P1", "Ox", 0, 1)]
    [InlineData("P0", "Rune", 0, 0)]
    public void Arcane_Artisan_turns_a_creature_card_into_a_token_until_gone(string who, string card, int mine, int theirs)
    {
        var game = Start(new Do(who + "|" + card), new Do(card));
        var it = Play(game, "Arcane Artisan", "{2}{U}");
        var of = who == "P0" ? P0 : P1;
        ObjectId[] cards = [Held(game, Body("Ox", 3, 4), of), Held(game, Trick(name: "Rune"), of)];
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((mine, theirs, 2, Zone.Exile), (Tokens(game).Count(x => PT(game, x.Id) == "3/4"), Tokens(game, P1).Count(x => PT(game, x.Id) == "3/4"), Hand(game, of), In(game, cards[card == "Ox" ? 0 : 1])));
        Turn(game, P0, Step.End);
        Assert.Equal(mine + theirs, Tokens(game).Count + Tokens(game, P1).Count);
        Turn(game, P1);
        Token(game);
        Dies(game, it);
        Assert.Equal(mine + theirs + 1, Tokens(game).Count + Tokens(game, P1).Count);
        Go(game, Step.End);
        Assert.Equal(1, Tokens(game).Count + Tokens(game, P1).Count);
    }

    [Theory]
    [InlineData("Forest", "yes", "Battlefield")]
    [InlineData("Forest", "no", "Library")]
    [InlineData("Wonder:0:Land", "yes", "Library")]
    public void Isolated_Watchtower_lets_you_catch_up_on_basic_lands(string card, string reveal, string zone)
    {
        var game = Start(new Do(few: true));
        var it = PlayLand(game, "Isolated Watchtower");
        Assert.Equal("C", TapsFor(game, it));
        Put(game, "Plains", P1);
        Put(game, "Plains", P1);
        Assert.False(Offered(game, it, "{2}", "scry"));
        Put(game, "Plains", P1);
        var top = Deck(game, card)[0];
        Say(game, "scry", "");
        Say(game, "reveal", reveal);
        Pay(game, it, "{2}{T}", "scry");
        Assert.Equal((zone, "1", zone == "Battlefield"), (Zones(game, top), Scried(game), Tapped(game, top)));
    }

    [Fact]
    public void Kitsa_Otterball_Elite_loots_and_copies_spells_once_strong()
    {
        var game = Start(new Do("P1|Foe"));
        var it = Play(game, "Kitsa, Otterball Elite", "{1}{U}");
        Assert.Equal("1/3 Prowess,Vigilance", Is(game, it));
        Pay(game, it, "{T}", "draw a card");
        Assert.Equal((0, 1), (Hand(game), Buried(game)));
        game.Emit(new Untapped(it));
        var foe = Foe(game);
        Spell(game, "{1}");
        Assert.Equal("2/4", PT(game, it));
        As(game, "Shock", "{R}", by: P1, settle: false);
        game.Emit(new PriorityGiven(P0));
        var spell = As(game, "Shock", "{R}", settle: false);
        Assert.False(Offered(game, it, "{2}", "copy"));
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(3, Now(game, it).Power);
        Say(game, "Choose a target", "Shock|Foe");
        Pay(game, it, "{2}{T}", "copy", settle: false);
        Assert.Single(Of(game).Asked.OfType<ChooseTargets>().Last().Candidates);
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, Zone.Stack, "20:20"), (In(game, foe), In(game, spell), Lives(game)));
        ResolveTop(game);
        Assert.Equal("20:18", Lives(game));
    }

    static CardDefinition Mage(string name, bool legendary = false, bool colorless = false, params string[] types) =>
        Named("Prodigal Pyromancer") with { Name = name, Supertypes = legendary ? ["Legendary"] : [], Colors = colorless ? [] : [Color.Red], ManaCost = ManaCost.Parse(colorless ? "{3}" : "{2}{R}"), Types = types.Length == 0 ? ["Creature"] : [.. types] };

    [Theory]
    [InlineData("Echo, Perceptive Prodigy", "{2}{U}", "1/4 Vigilance")]
    [InlineData("The Peregrine Dynamo", "{3}", "1/5 Haste")]
    [InlineData("Abstruse Archaic", "{4}", "3/4 Vigilance")]
    public void A_copier_repeats_an_ability_of_its_kind_of_source(string name, string cost, string looks)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, name, cost);
        Assert.Equal(looks, Is(game, it));
        var wanted = name[0] switch { 'E' => Mage("Right"), 'T' => Mage("Right", legendary: true), _ => Mage("Right", colorless: true) };
        var wrong = name[0] switch { 'E' => Mage("Wrong", types: "Artifact"), _ => Mage("Wrong") };
        var (foe, right, other, theirs) = (Foe(game, 1, 1), Put(game, wanted, P0), Put(game, wrong, P0), Put(game, wanted, P1));
        Pay(game, other, "{T}", settle: false);
        Pay(game, theirs, "{T}", by: P1, settle: false);
        Assert.False(Offered(game, it, "{1}"));
        Pay(game, right, "{T}", settle: false);
        Say(game, "Choose a target", "ability of Right|Foe");
        Pay(game, it, "{1}{T}", settle: false);
        Assert.Equal("ability of Right", Offer(game));
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, 20), (In(game, foe), Life(game, P1)));
        ResolveTop(game);
        Assert.Equal(19, Life(game, P1));
    }

    [Theory]
    [InlineData("Echo, Perceptive Prodigy")]
    [InlineData("The Peregrine Dynamo")]
    [InlineData("Abstruse Archaic")]
    public void A_copier_repeats_a_triggered_ability_with_its_targets_kept(string name)
    {
        var game = Start(new Do("P1", no: "new targets"));
        var it = Put(game, name);
        Come(game, Named("Flametongue Kavu") with { Name = "Right", Supertypes = ["Legendary"], Colors = [], ManaCost = ManaCost.Parse("{4}") });
        game = Start(new Do("Foe", no: "new targets"));
        it = Put(game, name);
        var foe = Foe(game, 9, 9);
        Put(game, Named("Flametongue Kavu") with { Name = "Right", Supertypes = ["Legendary"], Colors = [], ManaCost = ManaCost.Parse("{4}") }, P0);
        game.CheckStateAndTriggers();
        Say(game, "Choose a target", "ability of Right");
        Pay(game, it, "{1}{T}");
        Assert.Equal(8, Damage(game, foe));
    }

    [Fact]
    public void Fable_of_the_Mirror_Breaker_tells_its_three_chapters()
    {
        var game = Start(new Do("One|Two"));
        var it = Play(game, "Fable of the Mirror-Breaker // Reflection of Kiki-Jiki", "{2}{R}");
        Assert.Equal((1, "2/2 Red Creature Goblin Shaman"), (Counters(game, it, "lore"), Made(game)));
        var token = Tokens(game).Single().Id;
        ObjectId[] cards = [Held(game, Trick(name: "One")), Held(game, Trick(name: "Two")), Held(game, Trick(name: "Three"))];
        Turn(game, P0);
        Count(game, it, "lore", 1);
        Assert.Equal(("Graveyard,Graveyard,Hand", 3), (Zones(game, cards), Hand(game)));
        Declare(game, token);
        Assert.Equal(1, On(game, "Treasure"));
        game.Emit(new CombatEnded());
        Count(game, it, "lore", 1);
        Assert.Equal((Zone.Battlefield, "2/2 Red Creature Enchantment Goblin Shaman", P0), (In(game, it), Looks(game, it), game.State.Object(it).Controller));
    }

    [Theory]
    [InlineData("One", 1)]
    [InlineData("", 0)]
    public void Fable_of_the_Mirror_Breaker_draws_just_what_was_discarded(string wanted, int drawn)
    {
        var game = Start(new Do(wanted, few: true));
        var it = Put(game, "Fable of the Mirror-Breaker // Reflection of Kiki-Jiki");
        ObjectId[] cards = [Held(game, Trick(name: "One")), Held(game, Trick(name: "Two"))];
        Count(game, it, "lore", 1);
        Of(game).Picks["discard"] = wanted;
        Count(game, it, "lore", 1);
        Assert.Equal((drawn, 2, 40 - drawn), (Buried(game), Hand(game), Library(game)));
    }

    [Fact]
    public void Reflection_of_Kiki_Jiki_of_Fable_of_the_Mirror_Breaker_copies_a_creature_with_haste()
    {
        var game = Start(new Do("Mine"));
        var it = Back(game, "Fable of the Mirror-Breaker // Reflection of Kiki-Jiki");
        var (mine, _, _) = (Mine(game, 3, 3), Foe(game), Put(game, Body("Hero") with { Supertypes = ["Legendary"] }, P0));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{1}{T}");
        var token = Tokens(game).Single(x => x.Card.Name == "Mine");
        Assert.Equal(("Mine", "3/3 Haste", "Goblin Shaman,Mine"), (token.Card.Name, Is(game, token.Id), Offer(game)));
        Go(game, Step.End);
        Assert.Equal((0, 1, Zone.Battlefield), (Tokens(game).Count(x => x.Card.Name == "Mine"), Happened<Sacrificed>(game, x => x.Object == token.Id), In(game, mine)));
    }

    [Theory]
    [InlineData("{1}{R}{T}", "create a token", 1)]
    [InlineData("{6}{R}{R}{R}{T}", "five tokens", 5)]
    public void Orthion_Hero_of_Lavabrink_copies_a_creature_once_or_five_times_for_the_turn(string mana, string text, int count)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Orthion, Hero of Lavabrink", "{3}{R}");
        Assert.Equal("3/3", PT(game, it));
        var (mine, _) = (Mine(game, 3, 3), Foe(game));
        OnlyAsASorcery(game, it, mana.Replace("{T}", ""), text);
        Pay(game, it, mana, text);
        Assert.Equal(("Mine", string.Join("; ", Enumerable.Repeat("3/3 Haste", count))), (Offer(game), Is(game, [.. Tokens(game).Where(x => x.Card.Name == "Mine").Select(x => x.Id)])));
        Go(game, Step.End);
        Assert.Equal((0, count, 1), (Tokens(game).Count, Happened<Sacrificed>(game), On(game, "Mine")));
    }

    [Fact]
    public void Angel_of_Condemnation_exiles_a_creature_until_the_end_step()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Angel of Condemnation", "{2}{W}{W}");
        Assert.Equal("3/3 Flying,Vigilance", Is(game, it));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        Pay(game, it, "{2}{W}{T}", "return that card");
        Assert.Equal((Zone.Exile, "Foe"), (In(game, foe), Offer(game)));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, foe));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Angel_of_Condemnation_exerted_exiles_a_creature_until_she_leaves()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Angel of Condemnation");
        var foe = Foe(game);
        Pay(game, it, "{2}{W}{T}", "exert");
        Go(game, Step.End);
        Turn(game, P1, Step.Untap, Step.End);
        Assert.Equal(Zone.Exile, In(game, foe));
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Magus_of_the_Unseen_borrows_an_artifact_for_the_turn()
    {
        var game = Start(new Do("Golem"));
        var it = Play(game, "Magus of the Unseen", "{1}{U}");
        Stone(game);
        Foe(game);
        var golem = Put(game, Body("Golem") with { Types = ["Artifact", "Creature"] }, P1);
        Tire(game, golem);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((P0, false, "2/2 Haste", "Golem"), (game.State.Object(golem).Controller, Tapped(game, golem), Is(game, golem), Offer(game)));
        Assert.Equal("Golem", Declare(game, golem));
        game.Emit(new Untapped(golem));
        Turn(game, P1);
        Settle(game);
        Assert.Equal((P1, true, "2/2"), (game.State.Object(golem).Controller, Tapped(game, golem), Is(game, golem)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Keeper_of_the_Mind_draws_by_the_hands_as_it_is_activated(int theirs, int drawn)
    {
        var game = Start();
        var it = Put(game, "Keeper of the Mind");
        for (var i = 0; i < theirs; i++) Held(game, Trick(), P1);
        if (drawn == 0)
        {
            Assert.False(Offered(game, it, "{U}"));
            return;
        }
        Pay(game, it, "{U}{T}", settle: false);
        Held(game, Trick());
        Settle(game);
        Assert.Equal(1 + drawn, Hand(game));
    }

    [Fact]
    public void Keeper_of_the_Dead_slays_by_the_graveyards_as_it_is_activated()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Keeper of the Dead");
        var foe = Foe(game);
        Mine(game);
        Put(game, Body("Dark") with { Colors = [Color.Black] }, P1);
        Grave(game, Bear);
        Assert.False(Offered(game, it, "{B}"));
        Grave(game, Bear);
        Pay(game, it, "{B}{T}", settle: false);
        Assert.Equal("Foe", Offer(game));
        Grave(game, Bear, P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Mine|Other", 2)]
    public void Twinflame_s_tokens_go_however_many_it_made(string targets, int tokens)
    {
        var game = Start(new Do(targets));
        (_, _) = (Mine(game), Mine(game, name: "Other"));
        Cast(game, "Twinflame");
        Assert.Equal(tokens, Tokens(game).Count);
        Go(game, Step.End);
        Assert.Equal((0, "Mine,Other"), (Tokens(game).Count, Names(game, [.. game.State.Battlefield.Select(x => x.Id)])));
    }

    [Theory]
    [InlineData("Boseiju, Who Endures", "{1}{G}", 1)]
    [InlineData("Dalek Drone", "", 3)]
    [InlineData("Suspended Sentence", "", 3)]
    public void What_cannot_be_destroyed_still_has_a_controller(string name, string mana, int lost)
    {
        var game = Start(new Do("Foe"), new Do("Forest"));
        var foe = Put(game, Body("Foe") with { Types = ["Artifact", "Creature"], Keywords = ["Indestructible"] }, P1);
        Top(game, "Forest", P1);
        if (mana == "")
        {
            if (name == "Dalek Drone") Come(game, Named(name));
            else Cast(game, name);
            Assert.Equal((Zone.Battlefield, 20 - lost), (In(game, foe), Life(game, P1)));
            return;
        }
        var card = Held(game, name);
        Pay(game, card, mana, settle: false);
        Settle(game);
        Assert.Equal((Zone.Battlefield, lost), (In(game, foe), On(game, "Forest", P1)));
    }

    [Fact]
    public void Intrepid_Paleontologist_lends_its_finds_to_their_owner_alone()
    {
        var game = Start(new Do("Dino"));
        var it = Put(game, "Intrepid Paleontologist");
        Tire(game, it);
        var dino = Grave(game, Body("Dino", type: "Dinosaur", cost: "{4}"));
        Pay(game, it, "{2}");
        Assert.Equal(Zone.Exile, In(game, dino));
        Assert.True(Playable(game, dino, "{4}"));
        game.Emit(new ControlChanged(it, P1));
        Turn(game, P1);
        Assert.False(Playable(game, dino, "{4}", P1));
    }
}
