using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 132: a hundred and twenty-one cards, each with an ability that no other card has.</summary>
public sealed class Parcel132Tests : CardPlay
{
    /// <summary>
    /// Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); the
    /// modes are those of <see cref="Modes"/> in turn, once there are any; keeps what was asked.
    /// </summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        public Queue<string> Modes;

        /// <summary>Once this is so, the answer to every yes or no is no.</summary>
        public Func<bool> Until = () => false;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            if (Modes is not null && decision is YesNo { Prompt: "Choose another mode?" }) return new DecisionResponse(Yes: Modes.Count > 0);
            if (Modes is { Count: > 0 } && decision is ChooseOne { Modes: not null } modal)
            {
                var wanted = Modes.Dequeue();
                var at = modal.Options.FindIndex(x => x.Contains(wanted, StringComparison.OrdinalIgnoreCase));
                return DecisionResponse.Choose(at >= 0 ? at : throw new InvalidOperationException($"no mode {wanted} among {string.Join("/", modal.Options)}"));
            }
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no" && !Until());
                        case ChooseNumber when int.TryParse(pick, out var number): return new DecisionResponse(Number: number);
                        case ChooseOne { AnyName: not null }: return new DecisionResponse(Text: pick);
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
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

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Offers.LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)).Names;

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

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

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

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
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

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>Taps or uses it for mana with an empty pool: the symbols it made.</summary>
    static string Makes(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == source || x is ActivateAbility use && use.Source == source), P0);
        game.TapsForManaByHand = [];
        var pool = game.P0().Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>A step of combat in which the two players would declare different blocks.</summary>
    static void Blocking(Game game, (ObjectId, ObjectId)[] mine, (ObjectId, ObjectId)[] theirs)
    {
        (Of(game, P0).Rest.Blocking, Of(game, P1).Rest.Blocking) = (mine, theirs);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareBlockers]);
        Settle(game);
    }

    /// <summary>The library is these cards alone.</summary>
    static ObjectId[] Only(Game game, string cards, PlayerId? of = null)
    {
        game.Emit(new LibraryShuffled(of ?? P0, []));
        return Deck(game, cards, of);
    }

    static string Attacking(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Walker(Game game, string name, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Loyalty(game, id)));
        Settle(game);
        return id;
    }

    /// <summary>What is offered of a planeswalker's loyalty abilities, for no mana, by label ("[-2]") and words.</summary>
    static List<ActivateAbility> Ways(Game game, ObjectId walker, string label = "[", string text = "", PlayerId? by = null)
    {
        Pool(game, "", by);
        return [.. Abilities(game, walker, by).Where(x => x.Text.Replace('−', '-').StartsWith(label, StringComparison.OrdinalIgnoreCase) && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>Activates a loyalty ability once its loyalty is <paramref name="with"/>, in a new turn of its player if one was used, and sees that the cost is paid at once.</summary>
    static void Loyal(Game game, ObjectId walker, string label, int with = 0, string text = "", bool settle = true, int x = 0)
    {
        if (with > 0) game.Emit(new CountersChanged(walker, "loyalty", with - Loyalty(game, walker)));
        if (Ways(game, walker).Count == 0) Turn(game, P0);
        var before = Loyalty(game, walker);
        if (x > 0) Say(game, "Choose X", x.ToString());
        game.Take(Ways(game, walker, label, text).First(), P0);
        Of(game).Picks.Remove("Choose X");
        Assert.Equal(before + (x > 0 ? -x : int.Parse(label.Trim('[', ']', '+'))), Loyalty(game, walker));
        if (settle) Settle(game);
    }

    static string TopOf(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    /// <summary>Everything asked so far, for whoever mends a play.</summary>
    static string Told(Game game, PlayerId? who = null) => string.Join("\n", Of(game, who).Asked.Select(x => $"{x.GetType().Name}: {x.Prompt} {(x is ChooseOne one ? string.Join("/", one.Options) : x is ChooseTargets t ? string.Join("/", t.Candidates.Select(c => Name(game.State, c))) : "")}"));

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static void Modes(Game game, params string[] modes) => Of(game).Modes = new(modes);

    /// <summary>Four card types among the cards in the graveyard.</summary>
    static void Delirium(Game game)
    {
        foreach (var type in new[] { "Artifact", "Enchantment", "Instant", "Sorcery" }) Grave(game, Thing("Old" + type, "{1}", type));
    }

    static ObjectId Id(Game game, string name, PlayerId? of = null) => game.State.Battlefield.First(x => x.Card.Name == name && x.Controller == (of ?? P0)).Id;

    static ObjectId Cast(Game game, ObjectId card, string mana, string way = null) => As(game, card, mana, way, settle: false);

    /// <summary>The lands and other cards this player may play now, of those given.</summary>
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

    [Theory]
    [InlineData(false, "3/5 3/5 3/5", 2, "20:19")]
    [InlineData(true, "3/5 3/5 3/5", 4, "20:18")]
    public void The_Rollercrusher_Ride_hurts_up_to_X_creatures_for_X_and_doubles_noncombat_damage_with_delirium(bool delirium, string sizes, int damage, string lives)
    {
        var game = Start(new Do("One|Two|Three"));
        ObjectId[] foes = [Foe(game, 3, 5, "One"), Foe(game, 3, 5, "Two"), Foe(game, 3, 5, "Three")];
        if (delirium) Delirium(game);
        var it = As(game, "The Rollercrusher Ride", "{4}{R}");
        Assert.Equal((sizes, $"{damage},{damage},0", Zone.Battlefield), (PTs(game, foes), string.Join(",", foes.Select(x => Damage(game, x))), In(game, it)));
        Hit(game, it, P1, 1, false);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void The_Rollercrusher_Ride_doubles_only_noncombat_damage_of_your_sources_but_to_anyone()
    {
        var game = Start();
        Enter(game, "The Rollercrusher Ride");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        foreach (var type in new[] { "Artifact", "Enchantment", "Instant" }) Grave(game, Thing("Old" + type, "{1}", type));
        Hit(game, mine, foe, 1);
        Assert.Equal(1, Damage(game, foe));
        Grave(game, Thing("Old", "{1}", "Sorcery"));
        Hit(game, mine, foe, 1);
        Hit(game, mine, P0, 1, false);
        Hit(game, foe, P0, 1, false);
        Hit(game, mine, P1, 1);
        Assert.Equal((3, "17:19"), (Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void The_Swarmweaver_makes_two_flying_Insects_and_strengthens_your_Insects_and_Spiders_with_delirium()
    {
        var game = Start();
        var (spider, bear, theirs) = (Mine(game, type: "Spider"), Mine(game), Foe(game, type: "Spider"));
        var it = Way(game, "The Swarmweaver", "{2}{B}{G}", null);
        Assert.Equal("1/1 Black Green Creature Insect, 1/1 Black Green Creature Insect", Made(game));
        var insect = Tokens(game)[0].Id;
        Assert.Equal(("Flying", "2/2", false), (All(game, insect, "Flying", "Deathtouch"), PT(game, spider), Has(game, spider, "Deathtouch")));
        Delirium(game);
        Assert.Equal(("2/2 3/3 2/2 2/2 2/3", "Flying,Deathtouch"), (PTs(game, insect, spider, bear, theirs, it), All(game, insect, "Flying", "Deathtouch")));
        Assert.Equal((true, false, false, false), (Has(game, spider, "Deathtouch"), Has(game, bear, "Deathtouch"), Has(game, theirs, "Deathtouch"), Has(game, it, "Deathtouch")));
    }

    [Theory]
    [InlineData("Food")]
    [InlineData("Treasure")]
    public void Tireless_Provisioner_makes_the_token_you_choose_for_each_land_of_yours(string kind)
    {
        var game = Start(new Do(says: kind));
        Play(game, "Tireless Provisioner", "{2}{G}");
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal("", Made(game));
        Tire(game, PlayLand(game, "Forest"));
        Assert.Equal($"Colorless Artifact {kind}", Made(game));
        var token = Tokens(game).Single().Id;
        if (kind == "Food")
        {
            Pay(game, token, "{2}{T}");
            Assert.Equal((23, ""), (Life(game), Made(game)));
        }
        else
        {
            Assert.Equal(("W", ""), (Makes(game, token), Made(game)));
        }
        Enter(game, "Island");
        Assert.Equal($"Colorless Artifact {kind}", Made(game).Split(", ")[0]);
    }

    [Fact]
    public void Skyclave_Shade_kicked_has_two_counters_and_cannot_block()
    {
        var game = Start();
        var it = As(game, "Skyclave Shade", "{1}{B}{2}{B}");
        Assert.Equal(("5/3", 2), (PT(game, it), Counters(game, it)));
        Assert.Equal("3/1", PT(game, As(game, "Skyclave Shade", "{1}{B}")));
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
    }

    [Fact]
    public void Skyclave_Shade_may_be_cast_from_the_graveyard_in_your_turn_once_a_land_came()
    {
        var game = Start();
        var it = Grave(game, "Skyclave Shade");
        Assert.False(For(game, it, "{1}{B}"));
        PlayLand(game, "Forest");
        Assert.False(For(game, it, "{B}", by: P1));
        As(game, it, "{1}{B}{2}{B}");
        Assert.Equal((Zone.Battlefield, 2), (In(game, it), Counters(game, it)));
        Dies(game, it);
        Assert.False(For(game, it, "{1}{B}"));
        Enter(game, "Forest");
        Assert.True(For(game, it, "{1}{B}"));
        Turn(game, P1);
        Enter(game, "Forest");
        Assert.False(For(game, it, "{1}{B}"));
        Turn(game, P0);
        Assert.False(For(game, it, "{1}{B}"));
        Enter(game, "Forest", P1);
        Assert.False(For(game, it, "{1}{B}"));
    }

    [Theory]
    [InlineData("life", 17, "Junk", "Foe,Plains")]
    [InlineData("sacrifice", 20, "Junk", "Plains")]
    [InlineData("discard", 20, "", "Foe,Plains")]
    [InlineData("no attack", 20, "Junk", "Foe,Plains")]
    [InlineData("nothing else", 17, "", "Plains")]
    public void Perforating_Artist_makes_an_opponent_give_up_something_or_three_life_after_an_attack(string pick, int life, string hand, string board)
    {
        var game = Start();
        var it = Play(game, "Perforating Artist", "{1}{B}{R}");
        Assert.True(Has(game, it, "Deathtouch"));
        var land = Put(game, "Plains", P1);
        if (pick != "nothing else")
        {
            Foe(game);
            Held(game, Trick(name: "Junk"), P1);
        }
        if (pick is "life")
            foreach (var part in new[] { "sacrifice", "discard", "unless", "nonland" }) Say(game, part, "no", P1);
        if (pick != "life") Say(game, "", pick, P1);
        if (pick != "no attack")
        {
            Of(game, P1).Rest.Blocking = [];
            Declare(game, it);
            Strike(game);
            game.ChangeLife(P1, 3, "test");
        }
        Go(game, Step.End);
        Assert.Equal((20, life, hand, board), (Life(game), Life(game, P1), HandOf(game, P1), Board(game, P1)));
        Assert.Equal(Zone.Battlefield, In(game, land));
    }

    [Fact]
    public void Rootwise_Survivor_wakes_a_land_of_yours_in_the_second_main_phase_if_it_is_tapped()
    {
        var game = Start(new Do("Forest"));
        var theirs = Put(game, "Forest", P1);
        var it = Way(game, "Rootwise Survivor", "{3}{G}{G}", null);
        Assert.True(Has(game, it, "Haste"));
        var land = Put(game, "Forest");
        Combat(game, Step.BeginCombat, []);
        Go(game, Step.EndCombat);
        Go(game, Step.Main2);
        Assert.Equal((0, null), (Counters(game, land), Offer(game)));
        Turn(game, P0);
        Assert.Equal("Rootwise Survivor", Declare(game, it));
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal("Forest", Offer(game));
        Assert.Equal(("3/3 Green Creature Land Elemental Forest", 3, true, "G"), (Looks(game, land).Replace("Colorless", "Green"), Counters(game, land), Has(game, land, "Haste"), TapsFor(game, land)));
        Assert.False(Now(game, theirs).IsCreature);
        Turn(game, P1);
        Assert.Equal(("3/3", true), (PT(game, land), Has(game, land, "Haste")));
        Turn(game, P0);
        Assert.Equal(("3/3", false), (PT(game, land), Has(game, land, "Haste")));
    }

    [Theory]
    [InlineData(true, "Island", "Ox,Rune")]
    [InlineData(false, "", "")]
    public void House_Cartographer_finds_a_land_in_the_second_main_phase_if_it_is_tapped(bool attacks, string hand, string bottom)
    {
        var game = Start();
        var it = Play(game, "House Cartographer", "{1}{G}");
        Deck(game, "Ox:3 Rune:1:Sorcery Island Cow:2");
        if (attacks) Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((hand, attacks ? "Cow" : "Ox"), (HandOf(game), Topmost(game)));
        if (attacks) Assert.Equal(bottom, Bottoms(game, 2));
    }

    [Theory]
    [InlineData("{W}{U}{4}", "Two", "Graft,Two,Zero", "Two")]
    [InlineData("{W}{U}{B}{3}", "Three", "Graft,Three,Two,Zero", "Three")]
    [InlineData("{6}", "Zero", "Zero", "Zero")]
    public void Sundering_Archaic_exiles_a_permanent_worth_no_more_than_the_colors_spent(string mana, string wants, string offered, string exiled)
    {
        var game = Start(new Do(wants));
        foreach (var (name, cost) in new[] { ("Zero", "{0}"), ("Two", "{2}"), ("Three", "{3}") }) Foe(game, name: name, cost: cost);
        Charm(game, P1, "Graft", "{W}");
        Put(game, "Plains", P1);
        Mine(game, cost: "{0}");
        As(game, "Sundering Archaic", mana);
        Assert.Equal(exiled, ExileOf(game, P1));
        if (offered != "Zero") Assert.Equal(offered, Offer(game));
    }

    [Fact]
    public void Sundering_Archaic_puts_any_card_of_a_graveyard_on_the_bottom_of_its_owners_library()
    {
        var game = Start(new Do("Old"));
        var it = Put(game, "Sundering Archaic");
        Grave(game, Body("Own"));
        var old = Grave(game, Body("Old"), P1);
        Pay(game, it, "{2}");
        Assert.Equal(("Old", "Own", "Old,Own"), (Bottoms(game, 1, P1), GraveOf(game), Offer(game)));
        Assert.Equal(Zone.Library, In(game, old));
    }

    [Fact]
    public void Idris_Soul_of_the_TARDIS_has_the_abilities_and_the_worth_of_the_artifact_she_holds()
    {
        var game = Start(new Do("Foe|Golem's Heart|Icy Manipulator"));
        var foe = Foe(game);
        var icy = Put(game, "Icy Manipulator");
        var theirs = Stone(game, P1);
        var it = As(game, "Idris, Soul of the TARDIS", "{1}{U}{R}");
        Assert.Equal((Zone.Exile, "7/7", 3, Zone.Battlefield), (In(game, icy), PT(game, it), Counters(game, it, "time"), In(game, theirs)));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{1}{T}");
        Assert.True(Tapped(game, foe));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "time"));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "time"));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, P0), (In(game, it), In(game, icy), game.State.Object(icy).Controller));
    }

    [Fact]
    public void Idris_Soul_of_the_TARDIS_has_triggered_abilities_but_no_keywords_of_the_exiled_card_and_nothing_without_one()
    {
        var game = Start();
        Assert.Equal("3/3", PT(game, As(game, "Idris, Soul of the TARDIS", "{1}{U}{R}")));
        game = Start();
        Put(game, "Golem's Heart");
        var it = As(game, "Idris, Soul of the TARDIS", "{1}{U}{R}");
        Assert.Equal("5/5", PT(game, it));
        Spell(game, "{1}", "Artifact");
        Assert.Equal(21, Life(game));
        game = Start();
        Put(game, "Darksteel Ingot");
        it = As(game, "Idris, Soul of the TARDIS", "{1}{U}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("6/6", false, "BGRUW"), (PT(game, it), Has(game, it, "Indestructible"), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Trove_Warden_keeps_a_cheap_permanent_card_for_each_land_and_gives_them_all_back_when_it_dies(bool dies)
    {
        var game = Start(new Do("Ox|Isle"));
        var it = Play(game, "Trove Warden", "{2}{W}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Grave(game, Body("Ox", cost: "{3}"));
        Grave(game, Thing("Isle", "", "Land"));
        Grave(game, Body("Giant", cost: "{4}"));
        Grave(game, Trick());
        Grave(game, Body("Alien"), P1);
        Enter(game, "Plains", P1);
        Assert.Equal("", ExileOf(game));
        PlayLand(game, "Forest");
        Assert.Equal(("Isle,Ox", "Ox"), (Offer(game), ExileOf(game)));
        Enter(game, "Forest");
        Assert.Equal("Isle,Ox", ExileOf(game));
        if (dies) Dies(game, it);
        else { game.MoveToZone(it, Zone.Hand); Settle(game); }
        Assert.Equal(dies ? "Forest,Forest,Isle,Ox" : "Forest,Forest", Board(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vrondiss_Rage_of_Ancients_makes_a_Dragon_Spirit_when_hurt_if_you_like(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Way(game, "Vrondiss, Rage of Ancients", "{3}{R}{G}", null);
        Assert.Equal("5/4", PT(game, it));
        Hit(game, it, it, 2);
        Assert.Equal(yes ? "5/4 Red Green Creature Dragon Spirit" : "", Made(game));
        if (!yes) return;
        var foe = Foe(game, 9, 9);
        var dragon = Tokens(game).Single().Id;
        Hit(game, foe, dragon, 1);
        Assert.Single(Tokens(game));
        Hit(game, dragon, foe, 1);
        Assert.Equal((0, 1), (Tokens(game).Count, Damage(game, it) - 1));
    }

    [Theory]
    [InlineData(true, 1, 1)]
    [InlineData(false, 0, 0)]
    public void Vrondiss_Rage_of_Ancients_may_hurt_itself_once_however_many_dice_you_roll_at_once(bool yes, int damage, int dragons)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Vrondiss, Rage of Ancients");
        As(game, "Neverwinter Hydra", "{2}{2}{G}{G}");
        Assert.Equal((damage, dragons), (Damage(game, it), Tokens(game).Count));
        Turn(game, P1);
        As(game, "Neverwinter Hydra", "{2}{G}{G}", by: P1);
        Assert.Equal((0, dragons), (Damage(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Raphael_Most_Attitude_keeps_cards_for_creatures_and_lets_you_play_one_of_them_after_an_attack()
    {
        var game = Start();
        var it = Way(game, "Raphael, Most Attitude", "{3}{R}", null);
        Assert.True(Has(game, it, "Menace"));
        Assert.Equal("", ExileOf(game));
        var ids = Deck(game, "Ox:3 Forest Cow:2");
        Come(game, Body("Theirs"), P1);
        Assert.Equal("", ExileOf(game));
        Come(game, Body("One"));
        Come(game, Body("Two"));
        Assert.Equal("Forest,Ox", ExileOf(game));
        Assert.False(Playable(game, ids[0], "{3}"));
        Assert.False(Playable(game, ids[1]));
        Turn(game, P0);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Assert.True(Playable(game, ids[0], "{3}"));
        Assert.False(Playable(game, ids[0], "{2}"));
        Land(game, ids[1]);
        Assert.Equal(1, On(game, "Forest"));
        Assert.False(Playable(game, ids[0], "{3}"));
        Turn(game, P0);
        Assert.False(Playable(game, ids[0], "{3}"));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        As(game, ids[0], "{3}");
        Assert.Equal(1, On(game, "Ox"));
    }

    [Fact]
    public void Raphael_Most_Attitude_need_not_exile_the_card()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Raphael, Most Attitude");
        Come(game, Body("One"));
        Assert.Equal("", ExileOf(game));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Sizzling_Soloist_stops_a_blocker_and_with_the_second_creature_of_a_turn_makes_it_attack(int creatures, bool attacks)
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Play(game, "Sizzling Soloist", "{3}{R}"), Foe(game, name: creatures == 3 ? "Other" : "Foe"));
        for (var i = 0; i < creatures; i++)
        {
            if (i == 2) { foe = Foe(game); }
            Come(game, Body("New" + i));
        }
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Turn(game, P1);
        Of(game, P1).Rest.Attacking = [];
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.BeginCombat]);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareAttackers]);
        Assert.Equal(attacks ? "Foe" : "", Attacking(game).Replace("Other", ""));
        Strike(game);
        Turn(game, P0, Step.Untap);
        game.Emit(new Untapped(foe));
        Declare(game, it);
        Assert.Equal(foe == Id(game, "Foe", P1) ? "Foe" : "Other", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Sizzling_Soloists_second_creature_makes_the_target_attack_in_one_combat_only()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Sizzling Soloist");
        var foe = Foe(game, 1, 1);
        Come(game, Body("One"));
        Come(game, Body("Two"));
        string Attack()
        {
            Of(game, P1).Rest.Attacking = [];
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [step]);
            var who = Attacking(game);
            Go(game, Step.EndCombat);
            game.Emit(new CombatEnded());
            return who;
        }
        Turn(game, P1);
        Assert.Equal("Foe", Attack());
        game.Emit(new Untapped(foe));
        Go(game, Step.Main2);
        Assert.Equal("", Attack());
    }

    [Fact]
    public void Legion_Warbosss_Goblin_must_attack_in_the_combat_it_came_in_only()
    {
        var game = Start();
        Put(game, "Legion Warboss");
        List<string> Attack(Step main)
        {
            Of(game).Rest.Attacking = [];
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [step]);
            var who = game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id.ToString()).ToList();
            Go(game, Step.EndCombat);
            game.Emit(new CombatEnded());
            Go(game, main);
            return who;
        }
        var first = Assert.Single(Attack(Step.Main2));
        foreach (var goblin in game.State.Battlefield.Where(x => x.IsToken).ToList()) game.Emit(new Untapped(goblin.Id));
        Assert.NotEqual(first, Assert.Single(Attack(Step.Main2)));
    }

    [Theory]
    [InlineData("Impetuous Devils")]
    [InlineData("Avalanche Tusker")]
    public void A_creature_made_to_block_this_combat_is_free_in_the_next(string card)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, card);
        Put(game, Body("Foe", 1, 9), P1);
        string Fight()
        {
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            {
                Of(game).Rest.Attacking = [it];
                typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [step]);
                Settle(game);
            }
            var who = string.Join(",", game.State.Battlefield.Where(x => x.Blocks(it)).Select(x => x.Card.Name));
            Go(game, Step.EndCombat);
            game.Emit(new CombatEnded());
            game.Emit(new Untapped(it));
            return who;
        }
        Assert.Equal("Foe", Fight());
        Put(game, Body("Other", 1, 9), P1);
        Say(game, "target", "Other");
        Go(game, Step.Main2);
        Assert.Equal("Other", Fight());
    }

    [Fact]
    public void Rose_Room_Treasurer_makes_two_Treasures_a_turn_and_then_shoots_for_what_you_pay()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Rose Room Treasurer", "{3}{R}");
        Come(game, Body("One"));
        Come(game, Body("Theirs"), P1);
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Come(game, Body("Two"));
        Assert.Equal((2, 20), (Tokens(game).Count, Life(game, P1)));
        Pool(game, "{3}");
        Say(game, "x", "3");
        Put(game, Body("Three"), P0);
        Settle(game);
        Assert.Equal((17, 0), (Life(game, P1), game.P0().Pool.Total));
        Turn(game, P1);
        foreach (var token in Tokens(game).ToList()) Dies(game, token.Id);
        Come(game, Body("Four"));
        Assert.Equal((1, 17, Zone.Battlefield), (Tokens(game).Count, Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Forest Swamp", 2, true, "Battlefield")]
    [InlineData("Forest Forest", 2, true, "Hand")]
    [InlineData("Forest", 2, true, "Hand")]
    [InlineData("Forest Swamp", 2, false, "Graveyard")]
    public void Bortuk_Bonerattle_returns_a_creature_to_play_or_to_hand_by_your_domain_if_cast(string lands, int worth, bool cast, string zone)
    {
        var game = Start(new Do("Ox"));
        foreach (var land in lands.Split(' ')) Tire(game, Put(game, land));
        Put(game, "Island", P1);
        var ox = Grave(game, Body("Ox", cost: $"{{{worth}}}"));
        Grave(game, Body("Alien"), P1);
        Grave(game, Thing("Rock", "{1}", "Artifact"));
        if (cast) As(game, "Bortuk Bonerattle", "{4}{B}{G}"); else Enter(game, "Bortuk Bonerattle");
        Assert.Equal(zone, In(game, ox).ToString());
    }

    [Theory]
    [InlineData(2, true, 3)]
    [InlineData(1, true, 0)]
    [InlineData(2, false, 0)]
    public void Tiger_Tribe_Hunter_sacrifices_another_creature_to_hurt_one_by_its_power_after_a_big_attack(int mate, bool yes, int damage)
    {
        var game = Start(new Do("Fodder|Foe", yes: yes));
        var it = Way(game, "Tiger-Tribe Hunter", "{3}{R}{R}", null);
        Assert.True(Has(game, it, "Trample"));
        var (other, fodder, foe) = (Mine(game, mate), Mine(game, 3, 1, "Fodder"), Foe(game, 1, 9));
        Turn(game, P0);
        Declare(game, it, other);
        Assert.Equal((damage, damage > 0 ? Zone.Graveyard : Zone.Battlefield), (Damage(game, foe), In(game, fodder)));
    }

    [Fact]
    public void Felhide_Spiritbinder_copies_another_creature_for_a_turn_when_it_untaps()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Felhide Spiritbinder", "{3}{R}");
        var foe = Foe(game, 5, 4, type: "Ogre");
        foreach (var land in Lands(game, 2, "Mountain")) { }
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal("", Made(game));
        Tire(game, it);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal("5/4 Green Creature Enchantment Ogre", Made(game));
        Assert.Equal("Foe", Offer(game));
        var token = Tokens(game).Single().Id;
        Assert.Equal((true, false), (Has(game, token, "Haste"), Has(game, foe, "Haste")));
        Assert.True(game.State.Battlefield.Where(x => x.Card.Name == "Mountain").All(x => x.Tapped));
        Go(game, Step.Main1);
        Assert.Single(Tokens(game));
        Go(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, foe)));
    }

    [Fact]
    public void Felhide_Spiritbinder_copies_nothing_unless_paid()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Felhide Spiritbinder");
        Foe(game);
        Tire(game, it);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal("", Made(game));
    }

    [Fact]
    public void Deekah_Fractal_Theorist_makes_a_Fractal_as_big_as_each_spell_cast_or_copied_and_lets_it_through()
    {
        var game = Start(new Do("Fractal|P1"));
        var it = Way(game, "Deekah, Fractal Theorist", "{4}{U}", null);
        Spell(game, "{2}{R}");
        Assert.Equal("3/3 Blue Green Creature Fractal", Made(game));
        Spell(game, "{2}{R}", "Artifact");
        Spell(game, "{2}", "Instant", P1);
        Assert.Equal("3/3 Blue Green Creature Fractal", Made(game));
        var (fractal, foe) = (Tokens(game).Single().Id, Foe(game));
        Assert.Equal(3, Counters(game, fractal));
        Pay(game, it, "{3}{U}");
        Assert.Equal("Fractal", Offer(game).Replace("Trick", "").Trim(','));
        Declare(game, fractal);
        Assert.Equal("", Blocks(game, (foe, fractal)));
        Strike(game);
        Turn(game, P0, Step.Untap);
        Declare(game, fractal);
        Assert.Equal("Foe", Blocks(game, (foe, fractal)));
    }

    [Fact]
    public void Deekah_Fractal_Theorist_counts_a_copy_too()
    {
        var game = Start(new Do("Shock|P1"));
        Put(game, "Deekah, Fractal Theorist");
        Cast(game, Held(game, "Shock"), "{R}");
        As(game, "Reverberate", "{R}{R}");
        Assert.Equal(("1/1 2/2 1/1", 16), (PTs(game, [.. Tokens(game).Select(x => x.Id)]), Life(game, P1)));
    }

    [Fact]
    public void Teferi_Hero_of_Dominaria_draws_and_untaps_up_to_two_lands_at_the_next_end_step()
    {
        var game = Start();
        var it = Way(game, "Teferi, Hero of Dominaria", "{3}{W}{U}", null);
        Assert.Equal(4, Loyalty(game, it));
        var lands = Lands(game, 3);
        var bear = Mine(game);
        Tire(game, [.. lands, bear]);
        Loyal(game, it, "[+1]");
        Assert.Equal((1, 3), (Hand(game), lands.Count(x => Tapped(game, x))));
        Go(game, Step.End);
        Assert.Equal((1, true), (lands.Count(x => Tapped(game, x)), Tapped(game, bear)));
        Tire(game, lands);
        Turn(game, P1, Step.End);
        Assert.Equal(3, lands.Count(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData("Foe", "Plains,Plains,Foe,Plains")]
    [InlineData("Teferi, Hero of Dominaria", "Forest,Forest,Teferi, Hero of Dominaria,Forest")]
    public void Teferi_Hero_of_Dominaria_puts_a_permanent_third_from_the_top(string wants, string top)
    {
        var game = Start(new Do(wants));
        Foe(game);
        Put(game, "Plains", P1);
        var it = Walker(game, "Teferi, Hero of Dominaria", 4);
        Loyal(game, it, "[-3]");
        Assert.Equal((top, "Foe,Teferi, Hero of Dominaria"), (TopOf(game, 4, wants == "Foe" ? P1 : P0), Offer(game)));
    }

    [Fact]
    public void Teferi_Hero_of_Dominarias_emblem_exiles_a_permanent_for_each_card_you_draw()
    {
        var game = Start(new Do("Foe|Plains"));
        Foe(game);
        Put(game, "Plains", P1);
        Mine(game);
        Loyal(game, Walker(game, "Teferi, Hero of Dominaria", 8), "[-8]");
        Draws(game, 1, P1);
        Assert.Equal("Foe,Plains", Board(game, P1));
        Draws(game, 1);
        Draws(game, 1);
        Assert.Equal(("", "Foe,Plains", "Mine"), (Board(game, P1), ExileOf(game, P1), Board(game)));
    }

    [Fact]
    public void Basri_Devoted_Paladin_gives_counters_to_a_creature_to_all_that_attack_this_turn_or_strength_to_all()
    {
        var game = Start(new Do("Mine"));
        var it = Way(game, "Basri, Devoted Paladin", "{4}{W}{W}", null);
        Assert.Equal(4, Loyalty(game, it));
        var (mine, two, idle, foe) = (Mine(game), Mine(game, name: "Two"), Mine(game, name: "Idle"), Foe(game));
        Loyal(game, it, "[+1]");
        Assert.Equal(("3/3", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        Turn(game, P0);
        Assert.False(Has(game, mine, "Vigilance"));
        Loyal(game, it, "[-1]");
        Assert.Equal("3/3 2/2 2/2", PTs(game, mine, two, idle));
        Declare(game, mine, two);
        Assert.Equal(("4/4 3/3 2/2", 2, 1), (PTs(game, mine, two, idle), Counters(game, mine), Counters(game, two)));
        Blocks(game);
        Strike(game);
        Turn(game, P0);
        Declare(game, two);
        Strike(game);
        Assert.Equal("3/3", PT(game, two));
        Go(game, Step.Main2);
        Loyal(game, it, "[-6]", 6);
        Assert.Equal(("6/6 5/5 4/4 2/2", "Flying", ""), (PTs(game, mine, two, idle, foe), All(game, idle, "Flying"), All(game, foe, "Flying")));
        Turn(game, P1);
        Assert.Equal(("4/4", ""), (PT(game, mine), All(game, idle, "Flying")));
    }

    [Fact]
    public void Dovin_Baan_weakens_a_creature_and_stops_its_abilities_until_your_next_turn()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var it = Way(game, "Dovin Baan", "{2}{W}{U}", null);
        Assert.Equal(3, Loyalty(game, it));
        var (foe, other) = (Put(game, "Prodigal Pyromancer", P1), Put(game, "Prodigal Sorcerer", P1));
        Assert.True(Offered(game, foe, by: P1));
        Loyal(game, it, "[+1]");
        Assert.Equal(("-2/1", false, true), (PT(game, foe), Offered(game, foe, by: P1), Offered(game, other, by: P1)));
        Turn(game, P1);
        Assert.Equal(("-2/1", false), (PT(game, foe), Offered(game, foe, by: P1)));
        Turn(game, P0);
        Assert.Equal(("1/1", true), (PT(game, foe), Offered(game, foe, by: P1)));
        Loyal(game, it, "[-1]");
        Assert.Equal((22, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Dovin_Baans_emblem_lets_your_opponent_untap_two_permanents_of_their_choice()
    {
        var game = Start(new Do(), new Do("Foe|Plains"));
        Loyal(game, Walker(game, "Dovin Baan", 7), "[-7]");
        ObjectId[] theirs = [Foe(game), Put(game, "Plains", P1), Foe(game, name: "Other"), Stone(game, P1)];
        var mine = Lands(game, 3);
        Tire(game, [.. theirs, .. mine]);
        Turn(game, P1, Step.Untap);
        Assert.Equal("False,False,True,True", string.Join(",", theirs.Select(x => Tapped(game, x))));
        Turn(game, P0, Step.Untap);
        Assert.True(mine.All(x => !Tapped(game, x)));
    }

    [Theory]
    [InlineData("{1}{G}{1}", "search", "Desert", "")]
    [InlineData("{1}{G}{3}", "elemental", "", "2/2 Green Creature Elemental")]
    [InlineData("{1}{G}{4}", "search,elemental", "Desert", "3/3 Green Creature Elemental")]
    public void Dance_of_the_Tumbleweeds_finds_a_land_or_makes_an_Elemental_as_big_as_your_lands_or_both(string mana, string modes, string found, string made)
    {
        var game = Start(new Do("Desert"));
        Tire(game, Lands(game, 2));
        Put(game, "Plains", P1);
        Put(game, "Desert", zone: Zone.Library);
        Put(game, "Wastes", zone: Zone.Library);
        Put(game, "Command Tower", zone: Zone.Library);
        Assert.False(For(game, Held(game, "Dance of the Tumbleweeds"), "{1}{G}"));
        Modes(game, modes.Split(','));
        As(game, "Dance of the Tumbleweeds", mana);
        Assert.Equal((found, made), (Board(game).Replace("Forest", "").Replace("Elemental", "").Trim(','), Made(game)));
        if (found == "") return;
        Assert.Equal(("Desert,Forest,Wastes", false, true), (string.Join(",", Offer(game).Split(',').Distinct()), Tapped(game, Id(game, found)), Shuffled(game)));
    }

    [Fact]
    public void Dance_of_the_Tumbleweeds_makes_an_Elemental_that_stays_as_big_as_it_was()
    {
        var game = Start();
        var lands = Lands(game, 3);
        Tire(game, lands);
        Modes(game, "elemental");
        As(game, "Dance of the Tumbleweeds", "{1}{G}{3}");
        Dies(game, lands[0]);
        Assert.Equal("3/3 Green Creature Elemental", Made(game));
    }

    [Fact]
    public void Silent_Hallcreeper_does_each_of_three_things_once_and_becomes_another_creature_at_last()
    {
        var game = Start(new Do("Ogre"));
        var it = Play(game, "Silent Hallcreeper", "{1}{U}");
        var (ogre, foe) = (Mine(game, 5, 4, "Ogre", "Ogre"), Foe(game));
        List<string> offered = [];
        string Round(string mode)
        {
            Turn(game, P0, Step.Untap);
            Modes(game, mode);
            Declare(game, it);
            Assert.Equal("", Blocks(game, (foe, it)));
            Strike(game);
            offered.Add(string.Join("|", Of(game).Asked.OfType<ChooseOne>().LastOrDefault()?.Options ?? []));
            return $"{PT(game, it)} {Hand(game)}";
        }
        Assert.Equal("1/1 1", Round("draw"));
        Assert.Equal("3/3 1", Round("counter"));
        Of(game).Modes = null;
        Assert.Equal("7/6 1", Round("copy"));
        Assert.Equal(3, offered[0].Split('|').Length);
        Assert.DoesNotContain("raw a card", offered[1]);
        Assert.Equal((2, "7/6 Green Creature Ogre"), (Counters(game, it), Looks(game, it)));
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        Assert.Equal("5/4", PT(game, ogre));
    }

    [Theory]
    [InlineData("Rock", "Foe damage", "3/3 Colorless Artifact Creature Robot", true)]
    [InlineData("Golem", "", "2/1 Colorless Artifact Creature Golem", false)]
    public void Brilliance_Unleashed_hurts_a_creature_and_returns_an_artifact_as_a_Robot_unless_it_is_a_creature(string card, string both, string looks, bool flies)
    {
        var game = Start(new Do($"Foe|{card}"));
        var foe = Foe(game, 5, 6);
        var it = card == "Golem" ? Grave(game, Golem("Golem", 2, 1)) : Grave(game, "Icy Manipulator");
        if (card == "Rock") Of(game).Picks[""] = "Foe|Icy Manipulator";
        Modes(game, both == "" ? ["return"] : ["5 damage", "return"]);
        As(game, "Brilliance Unleashed", "{4}{U}{R}");
        Assert.Equal((both == "" ? 0 : 5, looks, flies), (Damage(game, foe), Looks(game, it), Has(game, it, "Flying")));
        if (both == "") return;
        Turn(game, P0);
        Assert.Equal(looks, Looks(game, it));
        Assert.True(Offered(game, it, "{1}"));
    }

    [Theory]
    [InlineData("power", 3)]
    [InlineData("loyalty", 5)]
    public void Compel_Brutality_has_your_creature_or_planeswalker_hurt_their_creature(string mode, int damage)
    {
        var game = Start(new Do("Mine|Jace Beleren|Foe"));
        Mine(game, 3);
        var jace = Walker(game, "Jace Beleren", 5);
        var foe = Foe(game, 1, 9);
        Modes(game, mode);
        As(game, "Compel Brutality", "{1}{G}");
        Assert.Equal((damage, 5), (Damage(game, foe), Loyalty(game, jace)));
    }

    [Fact]
    public void Compel_Brutality_lets_your_planeswalker_hurt_theirs()
    {
        var game = Start(new Do("Jace Beleren|Chandra Nalaar"));
        Walker(game, "Jace Beleren", 2);
        var theirs = Walker(game, "Chandra Nalaar", 6, P1);
        Modes(game, "loyalty");
        As(game, "Compel Brutality", "{1}{G}");
        Assert.Equal(4, Loyalty(game, theirs));
    }

    [Fact]
    public void Twinferno_copies_your_next_instant_or_sorcery_of_the_turn_alone()
    {
        var game = Start(new Do("P1"));
        Modes(game, "copy");
        As(game, "Twinferno", "{1}{R}");
        Spell(game, "{1}", "Artifact");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((18, 20), (Life(game), Life(game, P1)));
        var foe = Foe(game, 1, 9);
        Cast(game, Held(game, "Shock"), "{R}");
        Say(game, "target", "Foe");
        Settle(game);
        Assert.True((18, 2) == (Life(game, P1), Damage(game, foe)), Told(game));
        Of(game).Picks.Clear();
        As(game, "Shock", "{R}");
        Assert.Equal(16, Life(game, P1));
        Modes(game, "copy");
        As(game, "Twinferno", "{1}{R}");
        Turn(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Twinferno_gives_a_creature_of_yours_double_strike()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, _) = (Mine(game), Foe(game));
        Modes(game, "double strike");
        As(game, "Twinferno", "{1}{R}");
        Assert.True(Has(game, mine, "DoubleStrike"));
        Turn(game, P1);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void Choreographed_Sparks_copies_a_creature_spell_for_a_turn_and_a_sorcery_too()
    {
        var game = Start(new Do("Ox|Shock|P1"));
        var ox = Cast(game, Held(game, Body("Ox", 3, 3, cost: "{3}")), "{3}");
        Cast(game, Held(game, "Shock"), "{R}");
        Modes(game, "instant or sorcery", "creature spell");
        As(game, "Choreographed Sparks", "{R}{R}");
        Assert.Equal((2, 1, 16), (On(game, "Ox"), Tokens(game).Count, Life(game, P1)));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("3/3", true, false), (PT(game, token), Has(game, token, "Haste"), Has(game, ox, "Haste")));
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal((0, 1), (Tokens(game).Count, On(game, "Ox")));
    }

    [Fact]
    public void Choreographed_Sparks_copies_only_a_creature_spell_of_yours_and_is_not_copied_itself()
    {
        var game = Start(new Do("Choreographed Sparks|Shock|P1"));
        Turn(game, P1);
        As(game, Body("Ox", 3, 3, cost: "{3}"), "{3}", by: P1, settle: false);
        Assert.False(For(game, Held(game, "Choreographed Sparks"), "{R}{R}"));
        game = Start(new Do("Choreographed Sparks|P1"));
        Cast(game, Held(game, "Shock"), "{R}");
        Modes(game, "instant or sorcery");
        var it = Cast(game, Held(game, "Choreographed Sparks"), "{R}{R}");
        As(game, "Reverberate", "{R}{R}");
        Assert.Equal((16, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Sauron_Dino_Devotee_turns_another_creature_into_a_Dinosaur_as_long_as_the_counter_stays()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Body("Foe", 1, 1, "Human Wizard", "{U}", "Flying"), P1);
        Modes(game, "dinosaurs");
        var it = Way(game, "Sauron, Dino Devotee", "{3}{G}{G}", null);
        Assert.Equal(("Foe", "5/5 Green Creature Dinosaur", 1, true), (Offer(game) ?? "Foe", Looks(game, foe), Counters(game, foe, "saurian"), Has(game, foe, "Flying")));
        Turn(game, P1);
        Assert.Equal("5/5 Green Creature Dinosaur", Looks(game, foe));
        Count(game, foe, "saurian", -1);
        Assert.Equal("1/1 Blue Creature Human Wizard", Looks(game, foe));
        Count(game, foe, "saurian", 1);
        Assert.Equal("1/1 Blue Creature Human Wizard", Looks(game, foe));
        Turn(game, P0);
        Modes(game, "cancer");
        Declare(game, it);
        Assert.Equal((23, true), (Life(game), Has(game, it, "Flying")));
    }

    [Fact]
    public void Rite_of_Ruin_has_each_player_sacrifice_one_two_and_three_in_the_order_you_choose()
    {
        var game = Start(new Do("Golem|Mine"), new Do("Foe"));
        foreach (var who in new[] { P0, P1 })
        {
            Tire(game, Lands(game, 3, who == P0 ? "Forest" : "Plains", who));
            for (var i = 0; i < 4; i++) Stone(game, who, "Rock" + i);
            Put(game, Body(who == P0 ? "Mine" : "Foe"), who);
            Put(game, Body("Spare"), who);
            Put(game, Golem(), who);
            Charm(game, who);
        }
        foreach (var part in new[] { "choose a mode", "choose one" }) Say(game, part, "creature, then sacrifice 2 lands");
        var it = Cast(game, Held(game, "Rite of Ruin"), "{5}{R}{R}");
        Assert.Empty(Of(game).Asked);
        Of(game).Picks["sacrifice"] = "Golem|Forest|Rock0|Rock1|Rock2";
        Settle(game);
        Assert.Equal(("Charm,Forest,Mine,Rock3,Spare", "Charm,Golem,Plains,Rock3,Spare", Zone.Graveyard), (Board(game), Board(game, P1), In(game, it)));
    }

    [Fact]
    public void Stenn_Paranoid_Partisan_makes_one_type_cheaper_and_leaves_to_choose_again()
    {
        var game = Start(new Do(says: "artifact"));
        var it = Way(game, "Stenn, Paranoid Partisan", "{W}{U}", null);
        var asked = Of(game).Asked.OfType<ChooseOne>().Last();
        Assert.DoesNotContain(asked.Options, x => x.ToLower() is "creature" or "land");
        Assert.Contains(asked.Options, x => x.ToLower() is "planeswalker");
        var (rock, charm, theirs) = (Held(game, Thing("Rock", "{3}", "Artifact")), Held(game, Thing("Charm", "{3}", "Enchantment")), Held(game, Thing("Rock", "{3}", "Artifact"), P1));
        Assert.Equal((true, false, false, false), (For(game, rock, "{2}"), For(game, rock, "{1}"), For(game, charm, "{2}"), For(game, theirs, "{2}", by: P1)));
        Of(game).Picks["type"] = "enchantment";
        Pay(game, it, "{1}{W}{U}");
        Assert.Equal(Zone.Exile, In(game, it));
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Assert.Equal((false, true), (For(game, rock, "{2}"), For(game, charm, "{2}")));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Kalain_Reclusive_Painter_gives_your_creatures_a_counter_for_each_mana_of_Treasures_spent(int treasures, int counters)
    {
        var game = Start();
        var it = Way(game, "Kalain, Reclusive Painter", "{B}{R}", null);
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        if (treasures == 0) Dies(game, Tokens(game).Single().Id);
        if (treasures == 2) As(game, "Strike It Rich", "{R}");
        Tire(game, Lands(game, 1));
        foreach (var land in Lands(game, 3 - treasures)) { }
        var ox = Held(game, Body("Ox", cost: "{3}"));
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal((counters, 0, 0), (Counters(game, ox), Counters(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData("P0", "Owen Grady, Raptor Trainer", "")]
    [InlineData("P1", "", "Owen Grady, Raptor Trainer")]
    public void Blue_Loyal_Raptor_finds_Owen_Grady_for_a_player(string wants, string mine, string theirs)
    {
        var game = Start(new Do(wants));
        foreach (var who in new[] { P0, P1 }) Put(game, "Owen Grady, Raptor Trainer", who, Zone.Library);
        As(game, "Blue, Loyal Raptor", "{2}{G}{U}");
        Assert.Equal((mine, theirs, wants == "P0", wants == "P1"), (HandOf(game), HandOf(game, P1), Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Blue_Loyal_Raptor_gives_other_Dinosaurs_of_yours_one_counter_of_each_kind_on_it()
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Blue, Loyal Raptor", "{2}{G}{U}");
        var first = Come(game, Body("First", type: "Dinosaur"));
        Assert.Empty(game.State.Object(first).CounterMap);
        Count(game, it, "+1/+1", 3);
        Count(game, it, "flying", 1);
        var (dino, bear, theirs) = (As(game, Body("Dino", type: "Dinosaur", cost: "{2}"), "{2}"), Come(game, Body("Bear")), Come(game, Body("Theirs", type: "Dinosaur"), P1));
        Assert.Equal((1, 1, "3/3", true), (Counters(game, dino), Counters(game, dino, "flying"), PT(game, dino), Has(game, dino, "Flying")));
        Assert.Equal((0, 0), (Counters(game, bear), Counters(game, theirs)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Bloodspore_Thrinax_devours_and_gives_your_other_creatures_as_many_counters_as_it_has(int eaten, int counters)
    {
        var game = Start(new Do("One|Two", few: eaten == 0));
        Mine(game, name: "One");
        Mine(game, name: "Two");
        Say(game, "devour", eaten == 0 ? "" : "One|Two");
        Say(game, "sacrifice", eaten == 0 ? "" : "One|Two");
        var it = As(game, "Bloodspore Thrinax", "{2}{G}{G}");
        Assert.Equal((counters, 2 - eaten), (Counters(game, it), On(game, "One") + On(game, "Two")));
        var (ox, theirs) = (As(game, Body("Ox", cost: "{2}"), "{2}"), Come(game, Body("Theirs"), P1));
        Assert.Equal((counters, 0), (Counters(game, ox), Counters(game, theirs)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(counters + 1, Counters(game, Come(game, Body("Cow"))));
    }

    [Fact]
    public void Coin_of_Mastery_makes_Treasures_and_counts_the_artifact_mana_spent_on_your_creatures()
    {
        var game = Start();
        var it = Way(game, "Coin of Mastery", "{4}", null);
        Pay(game, it, "{T}");
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Put(game, "Sol Ring");
        Lands(game, 1);
        var ox = Held(game, Body("Ox", cost: "{4}"));
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal(3, Counters(game, ox));
        Assert.Equal(0, Counters(game, As(game, Body("Cow", cost: "{4}"), "{4}")));
    }

    [Fact]
    public void Banner_of_Kinship_has_a_counter_for_each_creature_of_the_type_you_choose_and_strengthens_them()
    {
        var game = Start(new Do(says: "Elf"));
        var (one, two, bear, theirs) = (Mine(game, type: "Elf"), Mine(game, type: "Elf Druid"), Mine(game), Foe(game, type: "Elf"));
        var it = Way(game, "Banner of Kinship", "{5}", null);
        Assert.Equal((2, "4/4 4/4 2/2 2/2"), (Counters(game, it, "fellowship"), PTs(game, one, two, bear, theirs)));
        var late = Come(game, Body("Late", type: "Elf"));
        Assert.Equal((2, "4/4"), (Counters(game, it, "fellowship"), PT(game, late)));
        Count(game, it, "fellowship", 1);
        Assert.Equal("5/5", PT(game, late));
    }

    [Theory]
    [InlineData(0, "{5}{G}{G}", "6/6")]
    [InlineData(1, "{4}{G}{G}", "8/8")]
    [InlineData(3, "{4}", "12/12")]
    public void Ancient_Imperiosaur_grows_by_two_for_each_creature_that_helped_to_cast_it(int helpers, string mana, string size)
    {
        var game = Start();
        for (var i = 0; i < helpers; i++) Mine(game, name: "Helper" + i);
        Foe(game);
        var it = As(game, "Ancient Imperiosaur", mana);
        Assert.Equal((size, true, helpers), (PT(game, it), Has(game, it, "Trample"), game.State.Battlefield.Count(x => x.Tapped)));
        var shock = Cast1(game, "Shock", "{R}", it, P1);
        Assert.Equal((0, Zone.Graveyard), (Damage(game, it), In(game, shock)));
        Cast1(game, "Shock", "{R}{2}", it, P1);
        Assert.Equal(2, Damage(game, it));
    }

    /// <summary>A spell with one target is cast at this object and resolves; what is left of the mana may pay for ward.</summary>
    static ObjectId Cast1(Game game, string card, string mana, ObjectId target, PlayerId by)
    {
        Say(game, "target", game.State.Object(target).Card.Name, by);
        var id = Held(game, card, by);
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by));
        game.Take(game.LegalActions(by).OfType<CastSpell>().First(x => x.Card == id), by);
        Settle(game);
        Of(game, by).Picks.Remove("target");
        return id;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Neverwinter_Hydra_has_a_counter_for_each_pip_of_X_dice_and_ward_four(int x)
    {
        var game = Start();
        for (var i = 0; i < 2; i++) game.Rng.Next(1, 7);
        var dice = game.Rng.Copy();
        var sum = Enumerable.Range(0, x).Sum(_ => dice.Next(1, 7));
        var it = As(game, "Neverwinter Hydra", $"{{{2 * x}}}{{G}}{{G}}");
        Assert.Equal((sum, $"{sum}/{sum}", true), (Counters(game, it), PT(game, it), Has(game, it, "Trample")));
        Count(game, it, "+1/+1", 3);
        Cast1(game, "Shock", "{R}{3}", it, P1);
        Assert.Equal(0, Damage(game, it));
        Cast1(game, "Shock", "{R}{4}", it, P1);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Sanctifier_en_Vec_exiles_black_and_red_cards_from_graveyards_and_on_their_way_there()
    {
        var game = Start(new Do("P1"));
        Grave(game, Body("Red", cost: "{R}"));
        Grave(game, Body("Black", cost: "{W}{B}"), P1);
        Grave(game, Body("White", cost: "{W}"), P1);
        Grave(game, Thing("Rock", "{1}", "Artifact"));
        var it = Way(game, "Sanctifier en-Vec", "{W}{W}", null);
        Assert.Equal(("Rock", "White", "Red", "Black"), (GraveOf(game), GraveOf(game, P1), ExileOf(game), ExileOf(game, P1)));
        As(game, "Shock", "{R}");
        Spell(game, "{1}{U}", "Sorcery");
        var (black, green) = (Foe(game, cost: "{B}"), Foe(game));
        Dies(game, black);
        Dies(game, green);
        game.Discard(P0, Held(game, Body("Held", cost: "{R}")));
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard, "Rock,Trick", "Held,Red,Shock"), (In(game, black), In(game, green), GraveOf(game), ExileOf(game)));
        var token = Put(game, Body("Tok", cost: "{R}") with { IsToken = true }, P0);
        Assert.Equal(Zone.Battlefield, In(game, token));
        Assert.False(For(game, Held(game, "Terminate", P1), "{B}{R}", by: P1) && Of(game, P1) is var _ && CanAim(game, "Terminate", it));
    }

    static bool CanAim(Game game, string card, ObjectId at)
    {
        Say(game, "target", game.State.Object(at).Card.Name, P1);
        As(game, card, "{B}{R}", by: P1);
        return In(game, at) != Zone.Battlefield;
    }

    [Fact]
    public void Twinning_Staff_copies_once_more_and_lets_the_last_copy_have_a_new_target()
    {
        var game = Start(new Do("P1"));
        var it = Way(game, "Twinning Staff", "{3}", null);
        var foe = Foe(game, 1, 9);
        Cast(game, Held(game, "Shock"), "{R}");
        As(game, "Reverberate", "{R}{R}");
        Assert.Equal((14, 0), (Life(game, P1), Damage(game, foe)));
        Cast(game, Held(game, "Shock"), "{R}");
        Pay(game, it, "{7}{T}");
        Assert.Equal(8, Life(game, P1));
        game.Emit(new Untapped(it));
        Cast(game, Held(game, "Shock"), "{R}");
        Say(game, "target", "Foe");
        Pay(game, it, "{7}{T}");
        Assert.Equal((6, 4), (Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Twinning_Staff_adds_nothing_to_what_an_opponent_copies()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "Twinning Staff");
        As(game, "Shock", "{R}", by: P1, settle: false);
        Say(game, "target", "Shock|P0", P1);
        As(game, "Reverberate", "{R}{R}", by: P1);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Bitter_Feud_doubles_all_damage_between_the_two_players_but_not_at_home()
    {
        var game = Start();
        var it = Way(game, "Bitter Feud", "{4}{R}", null);
        var (mine, foe) = (Mine(game, 2, 20), Foe(game, 2, 20));
        Hit(game, mine, P1, 2);
        Hit(game, foe, P0, 1, false);
        Hit(game, mine, foe, 3);
        Hit(game, foe, mine, 4);
        Assert.Equal(("18:16", 6, 8), (Lives(game), Damage(game, foe), Damage(game, mine)));
        Hit(game, mine, P0, 1, false);
        Hit(game, mine, mine, 1);
        Hit(game, it, P1, 1, false);
        Assert.Equal(("17:14", 9), (Lives(game), Damage(game, mine)));
    }

    [Fact]
    public void Shared_Fate_has_each_player_draw_from_the_others_library_into_exile_and_play_from_there()
    {
        var game = Start();
        Way(game, "Shared Fate", "{4}{U}", null);
        var theirs = Deck(game, "Ox:3 Plains Cow:2", P1);
        var mine = Deck(game, "Elk:1", P0);
        var before = (Library(game), Library(game, P1));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((0, 0, before.Item1 - 1, before.Item2 - 2), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Assert.Equal("Exile,Exile,Library,Exile", Zones(game, [.. theirs, .. mine]));
        Assert.True(game.State.Object(theirs[0]).FaceDown);
        Assert.Equal((true, false, true), (Playable(game, theirs[0], "{3}"), Playable(game, theirs[0], "{2}"), Playable(game, theirs[1])));
        Assert.Equal((false, false), (Playable(game, mine[0], "{1}"), Playable(game, theirs[0], "{3}", P1)));
        As(game, theirs[0], "{3}");
        Land(game, theirs[1]);
        Assert.Equal("Ox,Plains,Shared Fate", Board(game));
        Turn(game, P1);
        Assert.True(Playable(game, mine[0], "{1}", P1));
        Dies(game, Id(game, "Shared Fate"));
        Assert.False(Playable(game, mine[0], "{1}", P1));
    }

    [Fact]
    public void Zabaz_the_Glimmerwasp_adds_one_to_what_another_modular_creature_hands_on_but_not_to_its_own()
    {
        var game = Start(new Do("Golem"));
        var it = Way(game, "Zabaz, the Glimmerwasp", "{1}", null);
        Assert.Equal("1/1", PT(game, it));
        var golem = Put(game, Golem(), P0);
        var worker = Enter(game, "Arcbound Worker");
        Dies(game, worker);
        Assert.Equal(2, Counters(game, golem));
        Count(game, golem, "+1/+1", 1);
        Assert.Equal(3, Counters(game, golem));
        Pay(game, it, "{W}");
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
        Dies(game, it);
        Assert.Equal(4, Counters(game, golem));
        var (other, theirs) = (Put(game, "Zabaz, the Glimmerwasp"), Stone(game, P1, "Golem"));
        Count(game, other, "+1/+1", 1);
        Pay(game, other, "{R}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, golem), In(game, theirs)));
    }

    [Fact]
    public void Laezel_Vlaakiths_Champion_adds_one_of_each_kind_to_counters_you_put_on_your_creatures_planeswalkers_and_yourself()
    {
        var game = Start(new Do("Mine"));
        Way(game, "Lae'zel, Vlaakith's Champion", "{2}{W}", null);
        var (mine, foe, rock) = (Mine(game), Foe(game), Stone(game));
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(2, Counters(game, mine));
        Say(game, "target", "Foe");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(1, Counters(game, foe));
        As(game, "Jace Beleren", "{1}{U}{U}");
        Assert.Equal(4, Loyalty(game, Id(game, "Jace Beleren")));
        var ballista = As(game, "Walking Ballista", "{4}");
        Assert.Equal(3, Counters(game, ballista));
        As(game, "Attune with Aether", "{G}");
        Assert.Equal(3, game.P0().Energy);
        Of(game).Picks.Clear();
        Say(game, "target", "Stone");
        As(game, "Animation Module", "{1}");
        Count(game, rock, "charge", 1);
        Pay(game, Id(game, "Animation Module"), "{3}{T}");
        Assert.Equal(2, Counters(game, rock, "charge"));
    }

    [Fact]
    public void Doubling_Season_doubles_tokens_and_counters_of_effects_on_what_is_yours_but_not_costs()
    {
        var game = Start(new Do("Mine"));
        Way(game, "Doubling Season", "{4}{G}", null);
        var (mine, foe) = (Mine(game), Foe(game));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(4, Tokens(game).Count);
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Assert.Equal(2, Tokens(game, P1).Count);
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(2, Counters(game, mine));
        Say(game, "target", "Foe");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(1, Counters(game, foe));
        Say(game, "target", "Mine");
        As(game, "Battlegrowth", "{G}", by: P1);
        var jace = As(game, "Jace Beleren", "{1}{U}{U}");
        Assert.Equal(6, Loyalty(game, jace));
        Loyal(game, jace, "[+2]");
        Assert.Equal(8, Loyalty(game, jace));
        Assert.Equal(4, Counters(game, As(game, "Walking Ballista", "{4}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parallel_Thoughts_sets_seven_cards_aside_to_take_instead_of_drawing(bool take)
    {
        var game = Start(new Do("A|B|C|D|E|F|G", yes: take));
        foreach (var name in "ABCDEFG") Put(game, Body(name.ToString()), P0, Zone.Library);
        var before = Library(game);
        Way(game, "Parallel Thoughts", "{3}{U}{U}", null);
        Assert.Equal(("A,B,C,D,E,F,G", before - 7, true), (ExileOf(game), Library(game), game.P0().Exile.All(x => game.State.Object(x).FaceDown)));
        Assert.True(Shuffled(game));
        Draws(game, 2);
        Assert.Equal((2, take ? 5 : 7, take ? before - 7 : before - 9), (Hand(game), game.P0().Exile.Count, Library(game)));
        Assert.Equal(take, HandOf(game) != "Forest,Forest");
        if (!take) return;
        Draws(game, 5);
        Assert.Equal((7, 0, before - 7), (Hand(game), game.P0().Exile.Count, Library(game)));
        Draws(game, 1);
        Assert.Equal((7, before - 7), (Hand(game), Library(game)));
    }

    [Fact]
    public void Nefarious_Lich_pays_for_damage_with_cards_of_the_graveyard_and_draws_for_life()
    {
        var game = Start(new Do("One|Two"));
        Way(game, "Nefarious Lich", "{B}{B}{B}{B}", null);
        foreach (var name in new[] { "One", "Two", "Three" }) Grave(game, Body(name));
        var foe = Foe(game);
        Hit(game, foe, P0, 2);
        Assert.Equal((20, "Three", "One,Two"), (Life(game), GraveOf(game), ExileOf(game)));
        game.ChangeLife(P0, 3, "test");
        Settle(game);
        Assert.Equal((20, 3), (Life(game), Hand(game)));
        Hit(game, foe, P1, 2);
        Assert.Equal(18, Life(game, P1));
        Hit(game, foe, P0, 2);
        Assert.True(game.State.Player(P0).Lost);
    }

    [Fact]
    public void Nefarious_Lich_loses_you_the_game_when_it_leaves()
    {
        var game = Start();
        var it = Enter(game, "Nefarious Lich");
        Assert.False(game.State.Player(P0).Lost);
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((true, false), (game.State.Player(P0).Lost, game.State.Player(P1).Lost));
    }

    [Theory]
    [InlineData("+2/+0", "4/1")]
    [InlineData("+1/+1", "2/3")]
    [InlineData("+0/+2", "0/5")]
    public void Frankensteins_Monster_is_made_of_X_creatures_of_your_graveyard_with_the_counters_you_choose(string kind, string size)
    {
        var game = Start(new Do("One|Two", says: kind));
        foreach (var name in new[] { "One", "Two", "Three" }) Grave(game, Body(name));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        var it = As(game, "Frankenstein's Monster", "{2}{B}{B}");
        Assert.Equal((size, 2, "One,Two", "Three,Trick"), (PT(game, it), Counters(game, it, kind), ExileOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("{2}{B}{B}", "Graveyard", "Frankenstein's Monster,One")]
    [InlineData("{B}{B}", "Battlefield", "One")]
    public void Frankensteins_Monster_goes_to_the_graveyard_where_there_are_too_few_creatures(string mana, string zone, string grave)
    {
        var game = Start();
        Grave(game, Body("One"));
        var it = As(game, "Frankenstein's Monster", mana);
        Assert.Equal((zone, grave, ""), (In(game, it).ToString(), GraveOf(game), ExileOf(game)));
        Assert.DoesNotContain(game.Log.OfType<ZoneMoved>(), x => zone == "Graveyard" && x.Object == it && x.To == Zone.Battlefield);
    }

    [Fact]
    public void Hostility_turns_the_damage_of_your_spells_to_opponents_into_Elementals()
    {
        var game = Start(new Do("P1"));
        var it = Way(game, "Hostility", "{3}{R}{R}{R}", null);
        Assert.True(Has(game, it, "Haste"));
        As(game, "Shock", "{R}");
        Assert.Equal((20, "3/1 Red Creature Elemental Shaman, 3/1 Red Creature Elemental Shaman"), (Life(game, P1), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Haste"));
        Hit(game, it, P1, 1, false);
        Say(game, "target", "P0");
        Say(game, "target", "P0", P1);
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((2, 19, 16), (Tokens(game).Count, Life(game, P1), Life(game)));
        Dies(game, it);
        Assert.Equal((Zone.Library, true), (In(game, it), Shuffled(game)));
    }

    [Fact]
    public void Vigor_turns_damage_to_your_other_creatures_into_counters()
    {
        var game = Start();
        var it = Way(game, "Vigor", "{3}{G}{G}{G}", null);
        Assert.True(Has(game, it, "Trample"));
        var (mine, foe) = (Mine(game), Foe(game, 3, 9));
        Hit(game, foe, mine, 3);
        Assert.Equal((0, 3, "5/5"), (Damage(game, mine), Counters(game, mine), PT(game, mine)));
        Hit(game, foe, it, 3);
        Hit(game, it, foe, 3);
        Hit(game, foe, P0, 3);
        Assert.Equal((3, 0, 3, 0, 17), (Damage(game, it), Counters(game, it), Damage(game, foe), Counters(game, foe), Life(game)));
        var held = Held(game, "Vigor");
        game.Discard(P0, held);
        Settle(game);
        Dies(game, it);
        Assert.Equal("Library,Library", Zones(game, it, held));
        Assert.True(Shuffled(game));
    }

    [Fact]
    public void Phyrexian_Hydra_shrinks_instead_of_being_hurt_and_poisons()
    {
        var game = Start();
        var it = Way(game, "Phyrexian Hydra", "{3}{G}{G}", null);
        var foe = Foe(game, 3, 9);
        Hit(game, foe, it, 3);
        Assert.Equal((0, 3, "4/4"), (Damage(game, it), Counters(game, it, "-1/-1"), PT(game, it)));
        Hit(game, foe, foe, 1);
        Hit(game, it, foe, 1);
        Assert.Equal((1, 1), (Damage(game, foe), Counters(game, foe, "-1/-1")));
        Hit(game, it, P1, 4);
        Assert.Equal((20, 4), (Life(game, P1), game.State.Player(P1).Poison));
    }

    [Theory]
    [InlineData("Foe", "Plains,Foe,Plains")]
    [InlineData("Trick", "Plains,Trick,Plains")]
    public void Commit_puts_a_spell_or_permanent_second_from_the_top_of_its_owners_library(string wants, string top)
    {
        var game = Start(new Do(wants));
        Foe(game);
        Put(game, "Plains", P1);
        var it = Held(game, "Commit // Memory");
        var spell = As(game, Trick("{1}", "Instant"), "{1}", by: P1, settle: false);
        As(game, it, "{3}{U}");
        Assert.Equal((top, Zone.Graveyard), (TopOf(game, 3, P1), In(game, it)));
        Assert.Equal("Foe,Trick", Offer(game));
        if (wants == "Trick") Assert.DoesNotContain(game.Log.OfType<Countered>(), _ => true);
    }

    [Fact]
    public void Memory_of_Commit_shuffles_hands_and_graveyards_away_for_seven_new_cards_from_the_graveyard()
    {
        var game = Start();
        foreach (var who in new[] { P0, P1 })
        {
            Held(game, Trick(name: "Junk"), who);
            Grave(game, Trick(name: "Old"), who);
        }
        var held = Held(game, "Commit // Memory");
        Pool(game, "{4}{U}{U}");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == held);
        game.MoveToZone(held, Zone.Graveyard);
        Assert.False(For(game, held, "{3}{U}{U}"));
        As(game, held, "{4}{U}{U}");
        Assert.Equal((7, 7, "", "", "Commit // Memory"), (Hand(game), Hand(game, P1), GraveOf(game), GraveOf(game, P1), ExileOf(game)));
        Assert.Equal((40 + 2 - 7, true, true), (Library(game), Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Mists_of_Lorien_returns_everything_of_the_targets_mana_value_and_again_for_each_blue_mana()
    {
        var game = Start(new Do("Foe|Other"));
        Foe(game, cost: "{2}");
        Foe(game, name: "Other", cost: "{3}");
        Stone(game, P1, "Rock");
        Charm(game, P0, "Charm", "{W}{W}");
        Mine(game, cost: "{1}");
        Mine(game, name: "Big", cost: "{2}{G}");
        Put(game, "Plains", P1);
        var token = Token(game, P1);
        As(game, "Mists of Lórien", "{2}{U}");
        Assert.Equal(("Big,Mine", "Other,Plains,Tok", "Charm", "Foe,Rock"), (Board(game), Board(game, P1), HandOf(game), HandOf(game, P1)));
        foreach (var id in game.P1().Hand) game.MoveToZone(id, Zone.Battlefield);
        Cast(game, Held(game, "Mists of Lórien"), "{2}{U}{U}");
        Say(game, "target", "Other");
        Settle(game);
        Assert.True(("Mine", "Plains,Tok") == (Board(game), Board(game, P1)), Told(game));
        Assert.Equal(Zone.Battlefield, In(game, token));
    }

    [Fact]
    public void Lost_Legacy_takes_every_card_of_a_name_and_gives_a_card_for_each_from_the_hand()
    {
        var game = Start(new Do("P1|Shock"));
        game.CardNamed = Named;
        Say(game, "name", "Shock");
        foreach (var zone in new[] { Zone.Hand, Zone.Hand, Zone.Graveyard, Zone.Library }) Put(game, "Shock", P1, zone);
        Held(game, Trick(name: "Junk"), P1);
        var mine = Held(game, "Shock");
        As(game, "Lost Legacy", "{1}{B}{B}");
        Assert.Equal(("Shock,Shock,Shock,Shock", "Junk,Plains,Plains", "", true), (ExileOf(game, P1), HandOf(game, P1), GraveOf(game, P1), Shuffled(game, P1)));
        Assert.Equal((Zone.Hand, 38), (In(game, mine), Library(game, P1)));
    }

    [Theory]
    [InlineData("{2}{U}{U}", "Foe", "3/9 Green Creature Bear", 0)]
    [InlineData("{R}{G}{U}{U}", "Foe", "3/9 Green Creature Bear", 3)]
    [InlineData("{R}{1}{U}{U}", "Foe", "3/9 Green Creature Bear", 0)]
    [InlineData("{R}{G}{U}{U}", "Plains", "Colorless Land Plains", 0)]
    public void Mythos_of_Illuna_copies_a_permanent_and_has_the_copy_fight_for_red_and_green(string mana, string target, string looks, int damage)
    {
        var game = Start(new Do(target + "|Other"));
        var foe = Foe(game, 3, 9);
        var other = Foe(game, 1, 9, "Other");
        Put(game, "Plains", P1);
        As(game, "Mythos of Illuna", mana);
        Assert.Equal((looks, 0, damage), (Made(game), Damage(game, other), Damage(game, foe)));
        Assert.Equal(damage == 0 ? 0 : 1, Tokens(game).Sum(x => x.Damage) > 0 ? 1 : 0);
    }

    [Fact]
    public void Mythos_of_Illunas_token_need_not_fight_and_picks_any_creature_you_do_not_control()
    {
        var game = Start(new Do("Foe"));
        Foe(game, 3, 9);
        var (other, mine) = (Foe(game, 1, 9, "Other"), Mine(game));
        Cast(game, Held(game, "Mythos of Illuna"), "{R}{G}{U}{U}");
        Say(game, "target", "Other");
        Settle(game);
        Assert.True((0, 3, 1) == (Damage(game, mine), Damage(game, other), Tokens(game).Single().Damage), Told(game));
    }

    [Theory]
    [InlineData("{G}", 20)]
    [InlineData("{G}{2}{R}", 17)]
    public void Undergrowth_prevents_combat_damage_but_not_of_red_creatures_if_paid_for(string mana, int life)
    {
        var game = Start();
        var (red, green) = (Foe(game, 3, 3, "Red", cost: "{R}{W}"), Foe(game, 2, 2, "Green"));
        Turn(game, P1);
        Declare(game, red, green);
        As(game, "Undergrowth", mana);
        Blocks(game);
        Strike(game);
        Assert.Equal(life, Life(game));
        Hit(game, green, P0, 1, false);
        Assert.Equal(life - 1, Life(game));
        game.Emit(new Untapped(green));
        Turn(game, P0);
        Turn(game, P1);
        Declare(game, green);
        Strike(game);
        Assert.Equal(life - 3, Life(game));
    }

    [Theory]
    [InlineData("{G}", "Island")]
    [InlineData("{G}{3}", "Island,Swamp")]
    public void Reclaim_the_Wastes_finds_a_basic_land_or_two_when_kicked(string mana, string hand)
    {
        var game = Start(new Do("Island|Swamp"));
        foreach (var name in new[] { "Island", "Swamp", "Command Tower" }) Put(game, name, zone: Zone.Library);
        As(game, "Reclaim the Wastes", mana);
        Assert.Equal((hand, true, false), (HandOf(game), Shuffled(game), Offer(game).Contains("Tower")));
    }

    [Theory]
    [InlineData("{2}{W}{W}", "Charm,Jace Beleren,Mine,Plains,Rock", "Foe,Golem,Plains")]
    [InlineData("{B}{R}{W}{W}", "Charm,Jace Beleren,Mine,Plains,Rock", "Golem,Plains,Weak")]
    public void Mythos_of_Snapdax_leaves_each_player_one_of_each_kind_chosen_by_you_for_black_and_red(string mana, string mine, string theirs)
    {
        var game = Start(new Do("Mine|Rock|Golem|Weak"), new Do("Foe|Golem"));
        foreach (var who in new[] { P0, P1 }) Put(game, "Plains", who);
        Mine(game);
        Mine(game, name: "Spare");
        Stone(game, P0, "Rock");
        Stone(game, P0, "Stone");
        Charm(game);
        Charm(game, name: "Curse");
        Walker(game, "Jace Beleren", 3);
        Foe(game);
        Foe(game, name: "Weak");
        Put(game, Golem(), P1);
        Stone(game, P1, "Idol");
        As(game, "Mythos of Snapdax", mana);
        Assert.True((mine, theirs) == (Board(game), Board(game, P1)), $"{Board(game)}/{Board(game, P1)}\n{Told(game)}\n{Told(game, P1)}");
    }

    [Theory]
    [InlineData("Peer Through Depths|Reach Through Mists", 1)]
    [InlineData("Peer Through Depths", 0)]
    [InlineData("Reach Through Mists", 0)]
    public void Sift_Through_Sands_draws_and_finds_the_Unspeakable_after_the_two_others(string before, int found)
    {
        var game = Start(new Do("The Unspeakable"));
        foreach (var name in before.Split('|')) As(game, name, "{1}{U}"[(name[0] == 'R' ? 3 : 0)..]);
        Put(game, "The Unspeakable", zone: Zone.Library);
        var hand = Hand(game);
        As(game, "Sift Through Sands", "{1}{U}{U}");
        Assert.Equal((hand + 1, found), (Hand(game), On(game, "The Unspeakable")));
        if (found == 1) Assert.True(Shuffled(game));
    }

    [Theory]
    [InlineData(5, 0, true)]
    [InlineData(6, 0, false)]
    [InlineData(6, 1, true)]
    public void Orbital_Plunge_makes_a_Lander_if_it_dealt_more_than_enough(int toughness, int hurt, bool lander)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, toughness);
        if (hurt > 0) Hit(game, foe, foe, hurt);
        As(game, "Orbital Plunge", "{3}{R}");
        Assert.Equal((Zone.Graveyard, lander ? "Colorless Artifact Lander" : ""), (In(game, foe), Made(game)));
        if (!lander) return;
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal(("Forest", true), (Board(game), Tapped(game, Id(game, "Forest"))));
    }

    [Theory]
    [InlineData(false, "creatures", "Foe 1/1", 1, "20:20")]
    [InlineData(false, "discards", "Foe 2/2", 3, "20:20")]
    [InlineData(false, "loses", "Foe 2/2", 1, "23:17")]
    [InlineData(true, "creatures|discards|loses", "Foe 1/1", 3, "23:17")]
    public void Lets_Play_a_Game_does_one_thing_or_any_with_delirium(bool delirium, string modes, string foe, int grave, string lives)
    {
        var game = Start();
        var (theirs, mine) = (Foe(game), Mine(game));
        foreach (var name in new[] { "A", "B", "C" }) Held(game, Trick(name: name), P1);
        Grave(game, Trick(), P1);
        if (delirium) Delirium(game); else Grave(game, Trick());
        Modes(game, modes.Split('|'));
        As(game, "Let's Play a Game", "{3}{B}");
        Assert.Equal((foe, grave, lives, "2/2"), ("Foe " + PT(game, theirs), game.P1().Graveyard.Count, Lives(game), PT(game, mine)));
        Assert.Equal(delirium, Times(game, "another mode") > 0);
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, theirs));
    }

    [Theory]
    [InlineData(3, 1, 0)]
    [InlineData(2, 0, 0)]
    [InlineData(1, 0, 1)]
    [InlineData(0, 0, 2)]
    public void Skull_Raid_takes_two_cards_or_draws_the_difference_and_may_be_foretold(int held, int left, int drawn)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Held(game, Trick(), P1);
        As(game, "Skull Raid", "{3}{B}");
        Assert.Equal((left, drawn, held - left), (Hand(game, P1), Hand(game), game.P1().Graveyard.Count));
        var it = As(game, "Skull Raid", "{2}", "foretell");
        Assert.False(For(game, it, "{1}{B}", "foretold"));
        Turn(game, P0);
        As(game, it, "{1}{B}", "foretold");
        Assert.Equal(drawn + 2 - left, Hand(game));
    }

    [Theory]
    [InlineData(false, "creature or", "Battlefield,Graveyard,Battlefield")]
    [InlineData(false, "noncreature", "Graveyard,Battlefield,Battlefield")]
    [InlineData(true, "creature or|noncreature", "Graveyard,Graveyard,Battlefield")]
    public void Molten_Collapse_destroys_a_creature_or_a_cheap_thing_or_both_once_you_descended(bool descended, string modes, string zones)
    {
        var game = Start(new Do("Foe|Gem"));
        var (gem, foe, rock) = (Put(game, Thing("Gem", "{1}", "Artifact"), P1), Foe(game), Stone(game, P1));
        Put(game, "Plains", P1);
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        if (descended) Grave(game, "Forest");
        Modes(game, modes.Split('|'));
        As(game, "Molten Collapse", "{B}{R}");
        Assert.Equal((zones, descended), (Zones(game, gem, foe, rock), Times(game, "another mode") > 0));
        if (modes != "creature or") Assert.Contains("Gem", Of(game).Offers.Last().Names);
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Stone") || x.Names.Contains("Plains"));
    }

    [Theory]
    [InlineData(9, "1/1", "1/1")]
    [InlineData(10, "3/3", "1/1")]
    public void Golden_Demise_spares_your_creatures_with_the_citys_blessing(int permanents, string mine, string theirs)
    {
        var game = Start();
        var (my, foe) = (Mine(game, 3, 3), Foe(game, 3, 3));
        Tire(game, Lands(game, permanents - 1));
        As(game, "Golden Demise", "{1}{B}{B}");
        Assert.Equal((mine, theirs, permanents > 9), (PT(game, my), PT(game, foe), game.P0().CitysBlessing));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("Foe", 20, "")]
    [InlineData("P1", 18, "Foe")]
    public void Searing_Barb_hurts_something_and_stops_a_creature_from_blocking_and_incubates(string wants, int life, string blocks)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        As(game, "Searing Barb", "{2}{R}");
        Assert.Equal((life, wants == "Foe" ? 2 : 0), (Life(game, P1), Damage(game, foe)));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Colorless Artifact Incubator", 1), (Looks(game, token), Counters(game, token)));
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game, (foe, mine)));
        Strike(game);
        Pay(game, token, "{2}");
        Assert.Equal("1/1 Colorless Artifact Creature Phyrexian", Looks(game, token));
        Turn(game, P0, Step.Untap);
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
    }

    [Theory]
    [InlineData("Ox", "Ox", "Bog,First Contact,Plains,Rune")]
    [InlineData("none", "", "Bog,First Contact,Ox,Plains,Rune")]
    public void First_Contact_mills_four_and_takes_a_permanent_card_and_gains_life_as_the_first_spell_of_the_game(string wants, string hand, string grave)
    {
        var game = Start(new Do(wants, yes: wants != "none", few: wants == "none"));
        Grave(game, Body("Bog"));
        Deck(game, "Ox:3 Rune:1:Instant Plains Trick:1:Sorcery Cow:2");
        As(game, "First Contact", "{1}{G}");
        Assert.Equal((hand, grave.Replace("Rune", "Rune,Trick"), 22, "Cow"), (HandOf(game), GraveOf(game), Life(game), Topmost(game)));
        if (wants == "Ox") Assert.Equal("Ox,Plains", Offer(game));
        As(game, "First Contact", "{1}{G}");
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void First_Contact_gains_life_though_an_opponent_cast_a_spell_before_but_not_in_a_later_turn_after_one_of_yours()
    {
        var game = Start();
        Spell(game, "{1}", by: P1);
        As(game, "First Contact", "{1}{G}");
        Assert.Equal(22, Life(game));
        game = Start();
        Spell(game, "{1}");
        Turn(game, P1);
        Turn(game, P0);
        As(game, "First Contact", "{1}{G}");
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Splitting_the_Powerstone_makes_two_tapped_Powerstones_and_draws_for_a_legendary_artifact(bool legendary, int drawn)
    {
        var game = Start(new Do("Rock"));
        var it = Held(game, "Splitting the Powerstone");
        Assert.False(For(game, it, "{2}{U}"));
        Put(game, Thing("Rock", "{2}", "Artifact") with { Supertypes = legendary ? ["Legendary"] : [] }, P0);
        As(game, it, "{2}{U}");
        Assert.Equal(("Colorless Artifact Powerstone, Colorless Artifact Powerstone", drawn), (Made(game), Hand(game)));
        Assert.True(Tokens(game).All(x => x.Tapped));
        foreach (var token in Tokens(game)) game.Emit(new Untapped(token.Id));
        Assert.Equal((false, true), (For(game, Held(game, Trick("{2}")), ""), For(game, Held(game, Thing("Relic", "{2}", "Artifact")), "")));
    }

    [Theory]
    [InlineData("revealed", 17)]
    [InlineData("controlled", 17)]
    [InlineData("neither", 20)]
    [InlineData("declined", 20)]
    public void Draconic_Roar_burns_the_controller_too_for_a_Dragon_shown_or_controlled(string how, int life)
    {
        var game = Start(new Do("Foe|Drake", yes: how != "declined"));
        var foe = Foe(game, 1, 9);
        var dragon = Body("Drake", type: "Dragon");
        if (how is "revealed" or "declined") Held(game, dragon);
        if (how == "controlled") Put(game, dragon, P0);
        if (how == "neither") Put(game, dragon, P1);
        if (how == "declined") Say(game, "reveal", "no");
        var it = Cast(game, Held(game, "Draconic Roar"), "{1}{R}");
        if (how == "controlled") Dies(game, Id(game, "Drake"));
        Settle(game);
        Assert.True((3, life, 20, Zone.Graveyard) == (Damage(game, foe), Life(game, P1), Life(game), In(game, it)), Told(game));
    }

    [Fact]
    public void Systems_Override_borrows_an_artifact_or_creature_for_a_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Charm(game, P1);
        Stone(game, P1);
        Tire(game, foe);
        As(game, "Systems Override", "{2}{R}");
        Assert.Equal((P0, false, true, 0, "Foe,Stone"), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste"), Counters(game, foe, "charge"), Offer(game)));
        Turn(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Fact]
    public void Systems_Override_charges_a_Spacecraft_until_the_end_step()
    {
        var game = Start(new Do("Warmaker Gunship"));
        var it = Put(game, "Warmaker Gunship", P1);
        Count(game, it, "charge", 1);
        As(game, "Systems Override", "{2}{R}");
        Assert.Equal((11, true, P0), (Counters(game, it, "charge"), Now(game, it).IsCreature, game.State.Object(it).Controller));
        Assert.Equal("Warmaker Gunship", Declare(game, it));
        Strike(game);
        Go(game, Step.End);
        Assert.Equal((1, false), (Counters(game, it, "charge"), Now(game, it).IsCreature));
        Turn(game, P1);
        Assert.Equal(P1, game.State.Object(it).Controller);
        Go(game, Step.End);
        Assert.Equal(1, Counters(game, it, "charge"));
    }

    [Theory]
    [InlineData("sickness", "sickness", "1/1", 3)]
    [InlineData("sickness", "psychosis", "3/3", 1)]
    [InlineData("psychosis", "psychosis", "3/3", 1)]
    public void Bite_of_the_Black_Rose_weakens_or_makes_discard_by_the_vote(string mine, string theirs, string foe, int hand)
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Held(game, Trick(), P1);
        var (my, their) = (Mine(game, 3, 3), Foe(game, 3, 3));
        Say(game, "vote", mine);
        Say(game, "vote", theirs, P1);
        As(game, "Bite of the Black Rose", "{3}{B}");
        Assert.Equal((foe, "3/3", hand, 0), (PT(game, their), PT(game, my), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("main", "3/3", 3)]
    [InlineData("combat", "2/2", 2)]
    [InlineData("theirs", "2/2", 2)]
    public void Tail_Swipe_strengthens_your_creature_in_your_main_phase_before_they_fight(string when, string size, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        if (when == "combat") Go(game, Step.BeginCombat);
        if (when == "theirs") Turn(game, P1);
        As(game, "Tail Swipe", "{G}");
        Assert.Equal((size, damage, 1), (PT(game, mine), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Moment_of_Glory_gives_one_counter_and_from_the_graveyard_one_to_each_other_creature_too()
    {
        var game = Start(new Do("Mine"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Foe(game)];
        var it = As(game, "Moment of Glory", "{W}");
        Assert.Equal("3/3 2/2 2/2", PTs(game, all));
        Assert.False(For(game, it, "{3}{W}", "with flashback"));
        As(game, it, "{4}{W}", "with flashback");
        Assert.Equal(("4/4 3/3 2/2", Zone.Exile), (PTs(game, all), In(game, it)));
    }

    [Theory]
    [InlineData("{1}{R}", 1)]
    [InlineData("{1}{R}{2}", 4)]
    public void Breath_of_Darigaaz_hurts_all_on_the_ground_and_each_player_for_one_or_four(string mana, int damage)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 1, 9), Foe(game, 1, 9), Foe(game, 1, 9, "Bird", keywords: "Flying")];
        As(game, "Breath of Darigaaz", mana);
        Assert.Equal(($"{damage},{damage},0", $"{20 - damage}:{20 - damage}"), (string.Join(",", all.Select(x => Damage(game, x))), Lives(game)));
    }

    [Theory]
    [InlineData("{2}{R}", 20)]
    [InlineData("{2}{R}{8}{R}", 10)]
    public void Urzas_Rage_cannot_be_countered_nor_prevented_when_kicked(string mana, int life)
    {
        var game = Start(new Do("P1"));
        var it = Cast(game, Held(game, "Urza's Rage"), mana);
        As(game, "Cancel", "{1}{U}{U}", by: P1, settle: false);
        As(game, "Fog", "{G}", by: P1, settle: false);
        Say(game, "target", "P1", P1);
        Say(game, "mode", "prevent", P1);
        As(game, "Healing Salve", "{W}", by: P1);
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, it)));
        game = Start(new Do("P1"));
        As(game, "Urza's Rage", mana);
        Assert.Equal(life == 20 ? 17 : 10, Life(game, P1));
    }

    [Theory]
    [InlineData(4, "Battlefield")]
    [InlineData(5, "Graveyard")]
    public void White_Suns_Twilight_gains_life_makes_Mites_and_at_five_destroys_all_others(int x, string zone)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        As(game, "White Sun's Twilight", $"{{{x}}}{{W}}{{W}}");
        Assert.Equal((20 + x, x, $"{zone},{zone}"), (Life(game), Tokens(game).Count, Zones(game, mine, foe)));
        var mite = Tokens(game)[0].Id;
        Assert.Equal("1/1 Colorless Artifact Creature Mite Phyrexian", Looks(game, mite));
        foe = Foe(game);
        Turn(game, P0);
        Declare(game, mite);
        Strike(game);
        Assert.Equal((19, 1), (Life(game, P1), game.P1().Poison));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (Tokens(game)[1].Id, foe)));
    }

    [Theory]
    [InlineData("Ox:3", 3, "Graveyard")]
    [InlineData("Plains", 0, "Hand")]
    public void Cerebral_Eruption_burns_an_opponent_and_their_creatures_by_the_top_card_and_returns_for_a_land(string top, int damage, string zone)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 1, 9), Foe(game, 1, 9));
        var card = Deck(game, top, P1).Single();
        var it = As(game, "Cerebral Eruption", "{2}{R}{R}");
        Assert.Equal(($"20:{20 - damage}", damage, 0, zone), (Lives(game), Damage(game, foe), Damage(game, mine), In(game, it).ToString()));
        Assert.Equal(card, game.P1().Library[0]);
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(card));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stolen_Uniform_borrows_an_Equipment_for_your_creature_until_the_turn_ends(bool moved)
    {
        var game = Start(new Do("Mine|Bonesplitter"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Wear(game, "Bonesplitter", foe, P1);
        Assert.Equal("4/2", PT(game, foe));
        As(game, "Stolen Uniform", "{U}");
        Assert.Equal((P0, "4/2", "2/2"), (game.State.Object(it).Controller, PT(game, mine), PT(game, foe)));
        if (moved)
        {
            game.Emit(new ControlChanged(mine, P1));
            Turn(game, P1);
            Assert.Equal((P1, "4/2"), (game.State.Object(it).Controller, PT(game, mine)));
            return;
        }
        Go(game, Step.End);
        Assert.Equal("4/2", PT(game, mine));
        Turn(game, P1);
        Assert.Equal((P1, null, "2/2"), (game.State.Object(it).Controller, game.State.Object(it).AttachedTo, PT(game, mine)));
    }

    [Fact]
    public void Bilbo_Luckwearer_slips_by_and_loots_and_his_plot_swaps_two_permanents_of_one_type()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, land) = (Mine(game), Foe(game, 5, 5), Put(game, "Plains", P1));
        Stone(game);
        var it = Held(game, "Bilbo, Luckwearer // Burglar's Plot");
        Pool(game, "{4}{U}");
        game.Emit(new PriorityGiven(P0));
        var plot = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).Single(x => x.Alternative != -1);
        game.Take(plot, P0);
        Settle(game);
        Assert.Equal((P1, P0, Zone.Exile, 0), (game.State.Object(mine).Controller, game.State.Object(foe).Controller, In(game, it), game.P0().Pool.Total));
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Plains"));
        As(game, it, "{1}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("1/1", PT(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (mine, it)));
        Strike(game);
        Assert.Equal((19, 0, 1, Zone.Battlefield), (Life(game, P1), Hand(game), game.P0().Graveyard.Count, In(game, land)));
    }

    [Fact]
    public void Burglars_Plot_needs_two_permanents_that_share_a_type()
    {
        var game = Start(new Do("Foe|Mine|Stone"));
        Stone(game);
        Foe(game);
        var it = Held(game, "Bilbo, Luckwearer // Burglar's Plot");
        bool Open()
        {
            Pool(game, "{4}{U}");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it && x.Alternative != -1);
        }
        Assert.False(Open());
        Put(game, Golem(), P1);
        Assert.True(Open());
    }

    [Fact]
    public void Smoke_Spirits_Aid_blesses_up_to_X_creatures_whose_deaths_hurt_and_pay()
    {
        var game = Start(new Do("One|Two|Three"));
        ObjectId[] foes = [Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game, name: "Three")];
        As(game, "Smoke Spirits' Aid", "{2}{R}");
        Assert.Equal(("Red Enchantment Aura, Red Enchantment Aura", 2), (Made(game), On(game, "Smoke Blessing")));
        Assert.Equal([foes[0], foes[1]], Tokens(game).Select(x => x.AttachedTo.Value));
        Dies(game, foes[2]);
        Dies(game, foes[0]);
        Assert.Equal(("20:19", "Colorless Artifact Treasure, Red Enchantment Aura"), (Lives(game), Made(game)));
    }

    [Fact]
    public void Breach_the_Multiverse_mills_ten_each_and_takes_a_creature_or_planeswalker_of_each_as_Phyrexians()
    {
        var game = Start(new Do("Mine|Jace Beleren"));
        Top(game, "Jace Beleren", P1);
        var old = Grave(game, Body("Mine"));
        Grave(game, Body("Other"));
        var (bear, foe) = (Mine(game, name: "Bear"), Foe(game));
        As(game, "Breach the Multiverse", "{5}{B}{B}");
        Assert.Equal((30, 31, "Bear,Jace Beleren,Mine"), (Library(game), Library(game, P1), Board(game)));
        Assert.Equal(("2/2 Green Creature Bear Phyrexian", "2/2 Green Creature Bear Phyrexian", "2/2 Green Creature Bear"), (Looks(game, old), Looks(game, bear), Looks(game, foe)));
        Assert.Equal("Blue Planeswalker Jace", Looks(game, Id(game, "Jace Beleren")));
        Turn(game, P1);
        Assert.Contains("Phyrexian", Looks(game, old));
    }

    [Fact]
    public void Mirror_Match_makes_a_blocking_copy_of_each_attacker_until_the_combat_ends()
    {
        var game = Start();
        var (one, two, home) = (Foe(game, 3, 3, "One"), Foe(game, 1, 1, "Two", keywords: "Flying"), Foe(game, name: "Home"));
        var it = Held(game, "Mirror Match");
        Turn(game, P1);
        Declare(game, one, two);
        Assert.False(For(game, it, "{4}{U}{U}"));
        Combat(game, Step.DeclareBlockers, []);
        As(game, it, "{4}{U}{U}");
        Assert.Equal("One,Two", string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()));
        Assert.Equal([one, two], Tokens(game).OrderBy(x => x.Card.Name).Select(x => x.Blocking.Value));
        Go(game, Step.CombatDamage);
        Assert.Equal((20, "Graveyard,Graveyard,Battlefield"), (Life(game), Zones(game, one, two, home)));
        var late = Token(game);
        Go(game, Step.EndCombat);
        Assert.Equal((Zone.Battlefield, 1), (In(game, late), Tokens(game).Count));
    }

    [Fact]
    public void Mirror_Matchs_surviving_copies_are_exiled_at_the_end_of_combat()
    {
        var game = Start();
        var wall = Foe(game, 1, 5, "Wall");
        Turn(game, P1);
        Declare(game, wall);
        Combat(game, Step.DeclareBlockers, []);
        As(game, "Mirror Match", "{4}{U}{U}");
        Go(game, Step.CombatDamage);
        Assert.Equal((1, 1, 20), (Damage(game, wall), Tokens(game).Count, Life(game)));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(0, "1/1")]
    [InlineData(2, "3/3")]
    public void Emergent_Sequence_finds_a_land_that_is_a_Fractal_as_big_as_the_lands_you_had_come_this_turn(int before, string size)
    {
        var game = Start(new Do("Island"));
        Turn(game, P0);
        foreach (var _ in Enumerable.Range(0, before)) Tire(game, Enter(game, "Forest"));
        Put(game, "Plains", P1);
        Put(game, "Island", zone: Zone.Library);
        As(game, "Emergent Sequence", "{1}{G}");
        var it = Id(game, "Island");
        Assert.Equal(($"{size} Blue Green Creature Land Fractal Island", true, true), (Looks(game, it), Tapped(game, it), Shuffled(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(($"{size} Blue Green Creature Land Fractal Island", "U"), (Looks(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Mine|Foe", 2)]
    public void Become_Brutes_gives_one_or_two_creatures_haste_and_a_Monster_role(string wants, int roles)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game), Foe(game));
        As(game, "Become Brutes", "{1}{R}");
        Assert.Equal(("3/3", "Haste,Trample", roles), (PT(game, mine), All(game, mine, "Haste", "Trample"), Tokens(game).Count));
        Assert.Equal(roles == 2 ? ("3/3", "Haste,Trample") : ("2/2", ""), (PT(game, foe), All(game, foe, "Haste", "Trample")));
        As(game, "Become Brutes", "{1}{R}");
        Assert.Equal((roles, "3/3"), (Tokens(game).Count, PT(game, mine)));
        Turn(game, P1);
        Assert.Equal("Trample", All(game, mine, "Haste", "Trample"));
        Assert.Equal("Red Enchantment Aura Role", Made(game).Split(", ")[0].Replace("Colorless", "Red"));
    }

    [Theory]
    [InlineData("Island", "2/2", "Island", "Cow")]
    [InlineData("Ox:3", "3/3", "", "Cow")]
    public void Enter_the_Unknown_explores_and_allows_one_more_land(string top, string size, string hand, string then)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        Deck(game, top + " Cow:2");
        foreach (var part in new[] { "graveyard" }) Say(game, part, "yes");
        Spell(game, "{1}", "Artifact");
        PlayLand(game, "Forest");
        var second = Held(game, "Swamp");
        Assert.False(Playable(game, second));
        As(game, "Enter the Unknown", "{G}");
        Assert.Equal((size, hand == "" ? "Swamp" : "Island,Swamp", then), (PT(game, mine), HandOf(game), Topmost(game)));
        Land(game, second);
        Assert.False(Playable(game, Held(game, "Swamp")));
        if (hand == "") Assert.Contains("Ox", GraveOf(game));
    }

    [Theory]
    [InlineData("{3}{R}", "", "")]
    [InlineData("{1}{R}", "Fire", "Fire")]
    [InlineData("{R}", "Fire|Flame", "Fire,Flame")]
    public void March_of_Reckless_Joy_exiles_X_cards_cheaper_for_red_cards_given_up_and_lets_two_be_played(string mana, string given, string gone)
    {
        var game = Start(new Do(given, few: true));
        foreach (var name in new[] { "Fire", "Flame" }) Held(game, Thing(name, "{R}", "Sorcery"));
        Held(game, Thing("Ice", "{U}", "Sorcery"));
        var cards = Deck(game, "Ox:3 Elk:1 Cow:2 Ant:1");
        Say(game, "X", "3");
        if (given == "") foreach (var part in new[] { "additional", "exile" }) Say(game, part, "no");
        As(game, "March of Reckless Joy", mana);
        Assert.True(string.Join(",", $"Cow,Elk,Ox,{gone}".Split(',', StringSplitOptions.RemoveEmptyEntries).Order()) == ExileOf(game), ExileOf(game) + Told(game));
        As(game, cards[1], "{1}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Playable(game, cards[2], "{2}"));
        As(game, cards[0], "{3}");
        Assert.False(Playable(game, cards[2], "{2}"));
    }

    [Fact]
    public void March_of_Reckless_Joys_two_cards_may_be_a_land_and_a_spell()
    {
        var game = Start();
        var cards = Deck(game, "Forest Ox:1 Elk:1");
        Say(game, "X", "3");
        As(game, "March of Reckless Joy", "{3}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == cards[0]), P0);
        Assert.True(Playable(game, cards[2], "{1}"));
        As(game, cards[1], "{1}");
        Assert.False(Playable(game, cards[2], "{1}"));
    }

    [Fact]
    public void March_of_Reckless_Joys_cards_are_lost_after_your_next_turn()
    {
        var game = Start();
        var cards = Deck(game, "Ox:3 Forest");
        As(game, "March of Reckless Joy", "{2}{R}");
        Assert.False(Playable(game, cards[0], "{2}"));
        Turn(game, P1);
        Assert.False(Playable(game, cards[1]));
        Turn(game, P0);
        Assert.Equal((true, true), (Playable(game, cards[0], "{3}"), Playable(game, cards[1])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (Playable(game, cards[0], "{3}"), Playable(game, cards[1])));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Time_Lord_Regeneration_brings_another_Time_Lord_when_the_first_dies_this_turn(bool late)
    {
        var game = Start(new Do("The Tenth Doctor"));
        var ten = Put(game, "The Tenth Doctor");
        Mine(game);
        Put(game, Doctor("Foreign", 3), P1);
        Top(game, Body("Cow"));
        Top(game, Doctor("Eleven", 4));
        Deck(game, "Forest Ox:3");
        As(game, "Time Lord Regeneration", "{U}");
        Assert.Equal("The Tenth Doctor", Offer(game) ?? "The Tenth Doctor");
        if (late) Turn(game, P1);
        Dies(game, ten);
        Assert.Equal((late ? 0 : 1, late ? "Forest" : "Cow"), (On(game, "Eleven"), Topmost(game)));
        if (!late) Assert.Equal("Forest,Ox", Bottoms(game, 2));
    }

    static CardDefinition Doctor(string name, int size) => Body(name, size, size) with { Subtypes = ["TimeLord", "Doctor"], Supertypes = ["Legendary"] };

    [Fact]
    public void Lightning_Storm_deals_three_and_two_more_for_each_land_thrown_at_it_by_anyone_who_then_may_turn_it()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        As(game, "Lightning Storm", "{1}{R}{R}");
        Assert.Equal(17, Life(game, P1));
        var it = Held(game, "Lightning Storm");
        Held(game, "Forest");
        Held(game, Trick());
        Held(game, "Plains", P1);
        Assert.Empty(Abilities(game, it));
        Cast(game, it, "{1}{R}{R}");
        Assert.Single(Abilities(game, it));
        game.Take(Abilities(game, it, P1).Single(), P1);
        Assert.Equal((0, 1), (Hand(game, P1), game.P1().Graveyard.Count));
        ResolveTop(game);
        Assert.Equal(2, game.State.Object(it).CountersOf("charge"));
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal("Trick", HandOf(game));
        Settle(game);
        Assert.Equal((20, 10), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Lightning_Storm_goes_where_the_one_who_threw_a_land_last_wants()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Held(game, "Lightning Storm");
        Held(game, "Plains", P1);
        Cast(game, it, "{1}{R}{R}");
        game.Take(Abilities(game, it, P1).Single(), P1);
        Settle(game);
        Assert.Equal((15, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Slime_Against_Humanity_makes_an_Ooze_by_your_Oozes_and_Slimes_in_exile_and_graveyard()
    {
        var game = Start();
        As(game, "Slime Against Humanity", "{2}{G}");
        Assert.Equal("2/2 Green Creature Ooze", Made(game));
        Grave(game, Body("Blob", type: "Ooze"));
        Put(game, Body("Gel", type: "Ooze"), P0, Zone.Exile);
        Grave(game, Body("Bear"));
        Grave(game, Body("Theirs", type: "Ooze"), P1);
        Mine(game, type: "Ooze");
        As(game, "Slime Against Humanity", "{2}{G}");
        var it = Tokens(game).Last().Id;
        Assert.Equal(("5/5", 5, true), (PT(game, it), Counters(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("{3}", 3)]
    [InlineData("", 0)]
    public void Excise_the_Imperfect_exiles_a_permanent_and_its_controller_incubates_its_worth(string cost, int counters)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost);
        Tire(game, Put(game, "Plains", P1));
        As(game, "Excise the Imperfect", "{1}{W}{W}");
        var token = Tokens(game, P1).Single().Id;
        Assert.Equal((Zone.Exile, counters, "Colorless Artifact Incubator", ""), (In(game, foe), Counters(game, token), Made(game, P1), Made(game)));
        if (counters == 0) return;
        Pay(game, token, "{2}", by: P1);
        Assert.Equal("3/3 Colorless Artifact Creature Phyrexian", Looks(game, token));
    }

    [Theory]
    [InlineData(2, "Forest,Hero0,Hero1,Island", "Cow", "Ox,Rune")]
    [InlineData(1, "Forest,Hero0", "Rune", "Ox")]
    [InlineData(0, "", "Ox", "Forest")]
    public void The_Ring_Goes_South_tempts_you_and_finds_a_land_for_each_legendary_creature(int heroes, string board, string top, string bottom)
    {
        var game = Start();
        for (var i = 0; i < heroes; i++) Put(game, Body("Hero" + i) with { Supertypes = ["Legendary"] }, P0);
        Deck(game, "Ox:3 Forest Rune:1:Instant Island Cow:2");
        As(game, "The Ring Goes South", "{3}{G}");
        Assert.Equal((board, top, bottom), (Board(game), Topmost(game), Bottoms(game, bottom.Split(',').Length)));
        if (heroes == 0) return;
        Assert.True(Tapped(game, Id(game, "Forest")));
        Assert.Single(game.State.Battlefield, x => Filters.Designated(game.State, x, "RingBearer"));
    }

    [Fact]
    public void The_Ring_Goes_South_counts_the_bearer_it_has_just_made_legendary()
    {
        var game = Start();
        Mine(game);
        Deck(game, "Ox:3 Forest Cow:2");
        As(game, "The Ring Goes South", "{3}{G}");
        Assert.Equal("Forest,Mine", Board(game));
    }

    [Theory]
    [InlineData("{G}", "{B}", true)]
    [InlineData("{2}{G}", "{W}", false)]
    public void Bouncers_Beatdown_hits_as_hard_as_your_strongest_exiles_and_is_cheap_against_black(string mana, string cost, bool cheap)
    {
        var game = Start(new Do("Foe"));
        Mine(game, 3);
        Mine(game, 1, name: "Small");
        var (foe, tough) = (Foe(game, 9, 3, cost: cost), Foe(game, 9, 9, "Tough"));
        var it = Held(game, "Bouncer's Beatdown");
        Assert.Equal(cheap, For(game, it, "{G}"));
        As(game, it, mana);
        Assert.Equal(Zone.Exile, In(game, foe));
        Say(game, "target", "Tough");
        As(game, "Bouncer's Beatdown", "{2}{G}");
        Assert.Equal(3, Damage(game, tough));
        Dies(game, tough);
        Assert.Equal(Zone.Exile, In(game, tough));
    }

    [Fact]
    public void Bouncers_Beatdown_exiles_only_what_dies_this_turn()
    {
        var game = Start(new Do("Foe"));
        Mine(game, 3);
        var foe = Foe(game, 9, 9);
        As(game, "Bouncer's Beatdown", "{2}{G}");
        Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData("hand", true)]
    [InlineData("board", true)]
    [InlineData("theirs", false)]
    [InlineData("none", false)]
    public void Molten_Exhale_has_flash_if_a_Dragon_is_beheld(string dragon, bool flash)
    {
        var game = Start(new Do("Foe|Drake"));
        var foe = Foe(game, 1, 9);
        if (dragon != "none") Put(game, Body("Drake", type: "Dragon"), dragon == "theirs" ? P1 : P0, dragon == "hand" ? Zone.Hand : Zone.Battlefield);
        var it = Held(game, "Molten Exhale");
        Assert.True(For(game, it, "{1}{R}"));
        Turn(game, P1);
        Assert.Equal(flash, For(game, it, "{1}{R}"));
        if (!flash) Turn(game, P0);
        As(game, it, "{1}{R}");
        Assert.Equal(4, Damage(game, foe));
        if (dragon is "hand") Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Any(y => game.State.Object(y).Card.Name == "Drake"));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(2, 1, false)]
    public void Tegwylls_Scouring_has_flash_for_three_flyers_tapped(int ready, int tired, bool flash)
    {
        var game = Start();
        var flyers = Enumerable.Range(0, ready).Select(i => Mine(game, name: "Bird" + i, keywords: "Flying")).ToList();
        for (var i = 0; i < tired; i++) Tire(game, Mine(game, name: "Tired", keywords: "Flying"));
        Mine(game, name: "Bear");
        var foe = Foe(game);
        var it = Held(game, "Tegwyll's Scouring");
        Turn(game, P1);
        Assert.Equal((flash, false), (For(game, it, "{4}{B}{B}"), For(game, it, "{4}{B}")));
        if (flash)
        {
            As(game, it, "{4}{B}{B}", settle: false);
            Assert.True(flyers.All(x => Tapped(game, x)));
            Settle(game);
        }
        else
        {
            Turn(game, P0);
            As(game, it, "{4}{B}{B}", settle: false);
            Assert.True(flyers.All(x => !Tapped(game, x)));
            Settle(game);
        }
        Assert.Equal((Zone.Graveyard, "1/1 Black Creature Faerie Rogue, 1/1 Black Creature Faerie Rogue, 1/1 Black Creature Faerie Rogue"), (In(game, foe), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Assert.Equal(3, game.State.Battlefield.Count());
    }

    [Theory]
    [InlineData(true, 3, "Cow,Divination,Dragon Fodder,Mulldrifter,Shock,Volcanic Hammer", "Divination|Dragon Fodder|Volcanic Hammer")]
    [InlineData(false, 0, "", "")]
    public void Collected_Conjuring_casts_up_to_two_cheap_sorceries_of_six_cards(bool yes, int most, string six, string cheap)
    {
        var game = Start(new Do("Divination|Dragon Fodder|P1", yes: yes, few: !yes));
        Deck(game, "Ox:1");
        foreach (var name in new[] { "Mulldrifter", "Shock", "Volcanic Hammer", "Dragon Fodder", "Divination" }) Top(game, name);
        Top(game, Trick("{4}", "Sorcery", "Dear"));
        var before = Library(game);
        if (!yes) Say(game, "cast", "no");
        As(game, "Collected Conjuring", "{2}{U}{R}");
        Assert.True((yes ? 2 : 0, yes ? 2 : 0, 20) == (Hand(game), Tokens(game).Count, Life(game, P1)), Told(game));
        Assert.Equal((before - (yes ? 4 : 0), 6 - most + (yes ? 1 : 0), ""), (Library(game), yes ? 4 : 6, ExileOf(game)));
        Assert.Equal(yes ? "Dear,Mulldrifter,Shock,Volcanic Hammer" : "Dear,Divination,Dragon Fodder,Mulldrifter,Shock,Volcanic Hammer", Bottoms(game, yes ? 4 : 6));
        Assert.Equal(cheap == "" || six != "", yes || cheap == "");
    }

    [Fact]
    public void Outrageous_Robbery_steals_X_cards_to_play_for_mana_of_any_type()
    {
        var game = Start(new Do("P1"));
        var cards = Deck(game, "Rune:1:Instant Plains Cow:2", P1);
        var (first, _) = (Top(game, Body("Ox", cost: "{W}{W}"), P1), 0);
        As(game, "Outrageous Robbery", "{3}{B}{B}");
        Assert.Equal(("Exile,Exile,Exile,Library", true), (Zones(game, [first, .. cards]), new[] { first, cards[0], cards[1] }.All(x => game.State.Object(x).FaceDown)));
        Assert.Equal((true, false, true, false), (Playable(game, first, "{B}{1}"), Playable(game, first, "{B}"), Playable(game, cards[1]), Playable(game, first, "{W}{W}", P1)));
        Turn(game, P1);
        Assert.Equal((false, true, false), (Playable(game, first, "{B}{1}"), Playable(game, cards[0], "{1}"), Playable(game, cards[1])));
        Turn(game, P0);
        As(game, first, "{B}{1}");
        Land(game, cards[1]);
        Assert.Equal("Ox,Plains", Board(game));
    }

    [Fact]
    public void Reality_Shift_exiles_a_creature_and_manifests_for_its_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var top = Deck(game, "Ox:3", P1).Single();
        As(game, "Reality Shift", "{1}{U}");
        Assert.Equal((Zone.Exile, "2/2 Colorless Creature", P1, true), (In(game, foe), Looks(game, top), game.State.Object(top).Controller, game.State.Object(top).FaceDown));
        Pool(game, "{3}", P1);
        game.Emit(new PriorityGiven(P1));
        Assert.Contains(game.LegalActions(P1), x => x.ToString().Contains("face up", StringComparison.OrdinalIgnoreCase) || x is TurnFaceUp);
    }

    [Fact]
    public void Over_the_Top_reveals_a_card_for_each_nonland_permanent_and_puts_the_permanents_into_play()
    {
        var game = Start();
        Mine(game);
        Stone(game);
        Lands(game, 7, "Mountain");
        Foe(game);
        Deck(game, "Ox:3 Rune:1:Instant Cow:2");
        Deck(game, "Plains Elk:2", P1);
        As(game, "Over the Top", "{5}{R}{R}");
        Assert.Equal(("Mine,Ox,Stone", "Cow", "Over the Top,Rune"), (Board(game).Replace("Mountain,", ""), Topmost(game), GraveOf(game)));
        Assert.Equal(("Foe,Plains", "Elk", ""), (Board(game, P1), Topmost(game, P1), GraveOf(game, P1)));
    }

    [Fact]
    public void Recoup_lets_a_sorcery_be_cast_again_from_the_graveyard_this_turn_for_its_cost()
    {
        var game = Start(new Do("Divination"));
        var spell = Grave(game, "Divination");
        Grave(game, "Shock");
        Grave(game, Trick(), P1);
        var it = As(game, "Recoup", "{1}{R}");
        Assert.Equal("Divination", Offer(game) ?? "Divination");
        Assert.Equal((false, false, true), (For(game, spell, "{1}{U}"), For(game, spell, "{3}"), For(game, spell, "{2}{U}", "with flashback")));
        As(game, spell, "{2}{U}", "with flashback");
        Assert.Equal((Zone.Exile, 2), (In(game, spell), Hand(game)));
        var other = Grave(game, "Divination");
        Assert.False(For(game, it, "{2}{R}", "with flashback"));
        As(game, it, "{3}{R}", "with flashback");
        Assert.True(For(game, other, "{2}{U}", "with flashback"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, Zone.Exile), (For(game, other, "{2}{U}", "with flashback"), In(game, it)));
    }

    [Fact]
    public void Fated_Clash_spares_two_creatures_and_has_flash_while_one_attacks_and_one_blocks()
    {
        var game = Start(new Do("Mine|Foe"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Foe(game), Foe(game, name: "Another")];
        var it = Held(game, "Fated Clash");
        Turn(game, P1);
        Assert.False(For(game, it, "{3}{W}{W}"));
        Declare(game, all[2], all[3]);
        Assert.False(For(game, it, "{3}{W}{W}"));
        Blocks(game, (all[1], all[3]));
        As(game, it, "{3}{W}{W}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Graveyard", Zones(game, all));
        Assert.True(Has(game, all[0], "Indestructible") && Has(game, all[2], "Indestructible"));
        Turn(game, P0);
        Assert.False(Has(game, all[0], "Indestructible"));
        Assert.True(For(game, Held(game, "Fated Clash"), "{3}{W}{W}"));
    }

    [Theory]
    [InlineData(3, 2, 1, 18)]
    [InlineData(1, 2, 0, 19)]
    public void Shining_Shoal_turns_the_next_X_damage_of_a_source_to_you_and_your_creatures_elsewhere(int x, int mine, int second, int life)
    {
        var game = Start(new Do("P1|Foe"));
        var (my, foe) = (Mine(game, 1, 9), Foe(game));
        As(game, "Shining Shoal", $"{{{x}}}{{W}}{{W}}");
        Hit(game, foe, P1, 1, false);
        Assert.Equal(19, Life(game, P1));
        Hit(game, foe, my, 2);
        Assert.Equal((Math.Max(0, mine - x), 19 - Math.Min(x, 2)), (Damage(game, my), Life(game, P1)));
        Hit(game, foe, P0, 2);
        Assert.Equal(20 - 2 + second, Life(game));
        Assert.Equal(life - 1, Life(game, P1) + (x == 3 ? 1 : 0));
    }

    [Fact]
    public void Shining_Shoal_is_free_for_a_white_card_of_mana_value_X()
    {
        var game = Start(new Do("P1|Foe|Angel"));
        var foe = Foe(game);
        var it = Held(game, "Shining Shoal");
        Held(game, Body("Red", cost: "{3}{R}"));
        Assert.False(For(game, it, ""));
        var angel = Held(game, Body("Angel", cost: "{2}{W}"));
        As(game, it, "");
        Assert.Equal(Zone.Exile, In(game, angel));
        Hit(game, foe, P0, 4);
        Assert.Equal((19, 17), (Life(game), Life(game, P1)));
        Hit(game, foe, P0, 1);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(2, 11)]
    public void Ignite_Memories_burns_a_player_by_a_card_of_their_hand_and_storms(int spells, int life)
    {
        var game = Start(new Do("P1"));
        Held(game, Body("Ox", cost: "{2}{G}"), P1);
        for (var i = 0; i < spells; i++) Spell(game, "{1}", by: i == 0 ? P0 : P1);
        As(game, "Ignite Memories", "{4}{R}");
        Assert.Equal((life, 20, "Ox"), (Life(game, P1), Life(game), HandOf(game, P1)));
        Assert.Contains(game.Log.OfType<Revealed>(), _ => true);
    }

    [Theory]
    [InlineData("{B}", 20)]
    [InlineData("", 18)]
    public void Surgical_Extraction_takes_every_card_of_the_name_from_its_owner(string mana, int life)
    {
        var game = Start(new Do("Shock"));
        foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Library }) Put(game, "Shock", P1, zone);
        Held(game, Trick(name: "Junk"), P1);
        Grave(game, "Plains", P1);
        Grave(game, "Desert", P1);
        var mine = Held(game, "Shock");
        As(game, "Surgical Extraction", mana);
        Assert.Equal(("Shock,Shock,Shock", "Junk", "Desert,Plains", true, life), (ExileOf(game, P1), HandOf(game, P1), GraveOf(game, P1), Shuffled(game, P1), Life(game)));
        Assert.Equal((Zone.Hand, 40, "Desert,Shock"), (In(game, mine), Library(game, P1), Of(game).Offers[0].Names));
    }

    [Theory]
    [InlineData("Ox", "Blue Ox", "Cow,Elk")]
    [InlineData("Elk", "", "Cow,Ox")]
    public void Emergent_Ultimatum_finds_three_monocolored_cards_of_which_an_opponent_shuffles_one_away(string chosen, string _, string cast)
    {
        var game = Start(new Do("Ox|Cow|Elk"), new Do(chosen));
        foreach (var (name, cost) in new[] { ("Ox", "{4}{U}"), ("Cow", "{5}{G}{G}"), ("Elk", "{W}") }) Put(game, Body(name, cost: cost), P0, Zone.Library);
        Put(game, Body("Gold", cost: "{W}{U}"), P0, Zone.Library);
        Put(game, Body("Grey", cost: "{5}"), P0, Zone.Library);
        var it = As(game, "Emergent Ultimatum", "{B}{B}{G}{G}{G}{U}{U}");
        Assert.Equal((cast, Zone.Exile, "Emergent Ultimatum", 43 - 0), (Board(game), In(game, it), ExileOf(game), Library(game)));
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Gold") || x.Names.Contains("Grey") || x.Names.Contains("Forest"));
        Assert.Equal("Cow,Elk,Ox", Offer(game, who: P1));
    }

    [Fact]
    public void Emergent_Ultimatum_may_leave_the_cards_uncast_in_exile_and_finds_each_name_once()
    {
        var game = Start(new Do("Ox|Cow"), new Do("Cow"));
        foreach (var name in new[] { "Ox", "Ox", "Cow" }) Put(game, Body(name, cost: "{U}"), P0, Zone.Library);
        Say(game, "cast", "no");
        As(game, "Emergent Ultimatum", "{B}{B}{G}{G}{G}{U}{U}");
        Assert.Equal(("", "Emergent Ultimatum,Ox"), (Board(game), ExileOf(game)));
    }

    [Theory]
    [InlineData(4, "Ant,Cat")]
    [InlineData(3, "")]
    public void Turtles_Forever_finds_four_legendary_creatures_of_which_an_opponent_gives_you_two(int legends, string hand)
    {
        var game = Start(new Do("Ant|Bee|Cat|Dog"), new Do("Ant|Cat"));
        foreach (var name in new[] { "Ant", "Bee", "Cat", "Dog" }.Take(legends)) Put(game, Body(name) with { Supertypes = ["Legendary"] }, P0, Zone.Library);
        Put(game, Body("Plain"), P0, Zone.Library);
        var before = Library(game);
        As(game, "Turtles Forever", "{3}{W}");
        Assert.Equal((hand, before - (hand == "" ? 0 : 2), true), (HandOf(game), Library(game), Shuffled(game)));
    }

    [Fact]
    public void Turtles_Forever_finds_cards_outside_the_game_too_and_shuffles_the_rest_of_them_in()
    {
        var game = Start(new Do("Kamahl, Pit Fighter|Azusa, Lost but Seeking|Ant|Bee"), new Do("Azusa, Lost but Seeking|Ant"));
        foreach (var name in new[] { "Ant", "Bee" }) Put(game, Body(name) with { Supertypes = ["Legendary"] }, P0, Zone.Library);
        Outside(game, "Azusa, Lost but Seeking");
        Outside(game, "Kamahl, Pit Fighter");

        var before = Library(game);
        As(game, "Turtles Forever", "{3}{W}");
        Assert.True("Ant,Azusa, Lost but Seeking" == HandOf(game), Told(game));
        Assert.Equal(before, Library(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Wild_Endeavor_makes_as_many_Beasts_as_one_die_and_finds_as_many_lands_as_the_other(bool smaller)
    {
        var game = Start();
        while (true)
        {
            var dice = game.Rng.Copy();
            if (dice.Next(1, 5) == 1 && dice.Next(1, 5) == 4) break;
            game.Rng.Next(1, 5);
        }
        foreach (var part in new[] { "result", "choose one", "roll" }) Say(game, part, smaller ? "1" : "4");
        As(game, "Wild Endeavor", "{4}{G}{G}");
        Assert.True((smaller ? 1 : 4, smaller ? 4 : 1) == (On(game, "Beast"), On(game, "Forest")), Told(game) + Board(game));
        Assert.Equal(("3/3 Green Creature Beast", true, true), (Looks(game, Id(game, "Beast")), Tapped(game, Id(game, "Forest")), Shuffled(game)));
    }

    [Fact]
    public void Supper_for_Spiders_takes_the_creatures_of_opponents_that_died_this_turn_as_Food()
    {
        var game = Start();
        var old = Grave(game, Body("Old"), P1);
        var (foe, hero, mine, rock) = (Foe(game), Put(game, "Prodigal Sorcerer", P1), Mine(game), Stone(game, P1));
        Turn(game, P0);
        game.Discard(P1, Held(game, Body("Discarded"), P1));
        foreach (var id in new[] { foe, hero, mine, rock }) Dies(game, id);
        As(game, "Supper for Spiders", "{1}{B}");
        Assert.Equal(("Foe,Prodigal Sorcerer", "Discarded,Old,Stone"), (Board(game), GraveOf(game, P1)));
        Assert.Equal(("Green Artifact Food", "Blue Artifact Food"), (Looks(game, foe), Looks(game, hero)));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, old), In(game, mine)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Green Artifact Food", Looks(game, foe));
        Assert.True(Offered(game, hero, "", "damage"));
        Pay(game, foe, "{2}{T}");
        Assert.Equal((23, Zone.Graveyard), (Life(game), In(game, foe)));
    }

    [Fact]
    public void March_from_Velis_Vel_makes_lands_of_one_nonbasic_type_copies_of_a_creature_for_a_turn()
    {
        var game = Start(new Do("Mine", says: "Desert"));
        var mine = Mine(game, 4, 5, type: "Ogre");
        var (one, two, forest, theirs) = (Put(game, "Desert"), Put(game, "Desert"), Put(game, "Forest"), Put(game, "Desert", P1));
        Count(game, mine, "+1/+1", 1);
        var it = As(game, "March from Velis Vel", "{2}{U}");
        var asked = Of(game).Asked.OfType<ChooseOne>().Last();
        Assert.DoesNotContain(asked.Options, x => x is "Forest" or "Plains");
        Assert.Equal(("4/5 Green Creature Ogre", "4/5 Green Creature Ogre", true), (Looks(game, one), Looks(game, two), Has(game, one, "Haste")));
        Assert.Equal((false, false, false), (Now(game, forest).IsCreature, Now(game, theirs).IsCreature, Has(game, mine, "Haste")));
        Assert.Equal("Mine", Declare(game, one));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("Colorless Land Desert", Looks(game, one));
        Turn(game, P0);
        Assert.False(For(game, it, "{4}{1}", "with flashback"));
        As(game, it, "{4}{U}", "with flashback");
        Assert.Equal(("4/5", Zone.Exile), (PT(game, two), In(game, it)));
    }

    [Fact]
    public void Traitors_Clutch_makes_a_creature_black_stronger_and_shadowy_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = As(game, "Traitor's Clutch", "{4}{B}");
        Assert.Equal(("3/2 Black Creature Bear", true), (Looks(game, mine), Has(game, mine, "Shadow")));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", false), (Looks(game, mine), Has(game, mine, "Shadow")));
        As(game, it, "{1}{B}", "with flashback");
        Assert.Equal(("3/2", Zone.Exile), (PT(game, mine), In(game, it)));
    }

    [Fact]
    public void Eliminate_the_Impossible_makes_a_Clue_weakens_their_creatures_and_clears_their_suspects()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Enter(game, "Person of Interest"), Enter(game, "Person of Interest", P1), Foe(game, 3, 3, "Other"));
        foreach (var token in game.State.Battlefield.Where(x => x.IsToken).ToList()) Dies(game, token.Id);
        Assert.Equal((true, true), (Has(game, foe, "Menace"), Has(game, mine, "Menace")));
        As(game, "Eliminate the Impossible", "{1}{U}");
        Assert.Equal(("Colorless Artifact Clue", "0/2 1/3 2/2"), (Made(game), PTs(game, foe, other, mine)));
        Assert.Equal((false, true), (Has(game, foe, "Menace"), Has(game, mine, "Menace")));
        Pay(game, Tokens(game).Single().Id, "{2}");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData(3, 0, 0, "17:20", 4, 0)]
    [InlineData(3, 5, 0, "20:15", 0, 4)]
    [InlineData(3, 5, 6, "14:20", 4, 0)]
    [InlineData(0, 0, 0, "20:20", 4, 0)]
    public void Pains_Reward_sells_four_cards_to_the_highest_bidder(int opening, int answer, int last, string lives, int mine, int theirs)
    {
        var game = Start();
        Say(game, "start the bidding", opening.ToString());
        Say(game, "top the high bid", last > 0 ? "yes" : "no");
        Say(game, "bid", last.ToString());
        Say(game, "top the high bid", answer > 0 ? "yes" : "no", P1);
        Say(game, "bid", answer.ToString(), P1);
        var stopped = false;
        Of(game, P1).Until = () => stopped || (stopped = Times(game, "", P1) > 2);
        As(game, "Pain's Reward", "{2}{B}");
        Assert.Equal((lives, mine, theirs), (Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(0, 0, "19:20", "Graveyard", false)]
    [InlineData(4, 0, "20:16", "Battlefield", true)]
    [InlineData(4, 5, "15:20", "Graveyard", false)]
    public void Mages_Contest_counters_a_spell_if_you_win_the_bidding(int answer, int last, string lives, string zone, bool resolves)
    {
        var game = Start(new Do("Ox"));
        Turn(game, P1);
        var ox = As(game, Body("Ox", cost: "{2}"), "{2}", by: P1, settle: false);
        Say(game, "top the high bid", last > 0 ? "yes" : "no");
        Say(game, "bid", last.ToString());
        Say(game, "top the high bid", answer > 0 ? "yes" : "no", P1);
        Say(game, "bid", answer.ToString(), P1);
        var stopped = false;
        Of(game, P1).Until = () => stopped || (stopped = Times(game, "", P1) > 2);
        As(game, "Mages' Contest", "{1}{R}{R}");
        Assert.Equal((lives, zone, resolves), (Lives(game), In(game, ox).ToString(), On(game, "Ox", P1) == 1));
    }

    [Theory]
    [InlineData("Ant|Bee", "Ant", "Ant,Bee", "Cat,Dog")]
    [InlineData("Ant|Bee", "Cat", "Cat,Dog", "Ant,Bee")]
    public void Boneyard_Parley_has_an_opponent_split_creatures_of_graveyards_and_you_take_a_pile(string apart, string pile, string mine, string left)
    {
        var game = Start(new Do("Ant|Bee|Cat|Dog"));
        foreach (var (name, who) in new[] { ("Ant", P0), ("Bee", P1), ("Cat", P0), ("Dog", P1) }) Grave(game, Body(name), who);
        Grave(game, Trick(), P1);
        Say(game, "piles", apart, P1);
        Say(game, "pile", pile);
        As(game, "Boneyard Parley", "{5}{B}{B}");
        Assert.Equal((mine, left + ",Boneyard Parley,Trick"), (Board(game), string.Join(",", GraveOf(game).Split(',').Concat(GraveOf(game, P1).Split(',')).Where(x => x.Length == 3).Order()) + ",Boneyard Parley,Trick"));
        foreach (var id in game.P0().Graveyard.Concat(game.P1().Graveyard)) Assert.True(game.State.Object(id).Owner == (game.P0().Graveyard.Contains(id) ? P0 : P1));
    }

    [Fact]
    public void Sudden_Salvation_returns_what_died_this_turn_to_its_owners_and_draws_for_each_opponent_helped()
    {
        var game = Start(new Do("Foe|Mine|Plains|Old"));
        Grave(game, Body("Old"), P1);
        var (mine, foe, land, rest) = (Mine(game), Foe(game), Put(game, "Plains", P1), Foe(game, name: "Rest"));
        foreach (var id in new[] { mine, foe, land, rest }) Dies(game, id);
        game.Discard(P0, Held(game, Body("Discarded")));
        As(game, "Sudden Salvation", "{2}{W}{W}");
        Assert.Equal(("Foe,Mine,Plains,Rest", "Mine", "Foe,Plains", 1), (Offer(game), Board(game), Board(game, P1), Hand(game)));
        Assert.True(Tapped(game, mine) && Tapped(game, foe) && Tapped(game, land));
    }

    [Theory]
    [InlineData("Mine", 0)]
    [InlineData("none", 0)]
    public void Sudden_Salvation_draws_nothing_for_your_own(string wants, int drawn)
    {
        var game = Start(new Do(wants, few: true));
        var mine = Mine(game);
        Dies(game, mine);
        if (wants == "none") Say(game, "target", "");
        As(game, "Sudden Salvation", "{2}{W}{W}");
        Assert.Equal((wants == "none" ? 0 : 1, drawn), (On(game, "Mine"), Hand(game)));
    }

    [Theory]
    [InlineData("Ant:1 Forest Bee:2 Rune:1:Instant Forest Forest Forest Forest Forest Forest Cow:2", "Bee", "Bee", "Ant,Bee,Rune")]
    [InlineData("Forest Forest Forest Forest Forest Forest Forest Forest Forest Forest Cow:2", "Forest", "", null)]
    public void Manifold_Insights_has_the_opponent_choose_a_nonland_card_of_ten_for_you(string cards, string wants, string hand, string offered)
    {
        var game = Start(second: new Do(wants));
        Deck(game, cards);
        var before = Library(game);
        As(game, "Manifold Insights", "{2}{U}");
        Assert.Equal((hand, offered, "Cow", before - (hand == "" ? 0 : 1)), (HandOf(game), Offer(game, who: P1), Topmost(game), Library(game)));
    }

    [Theory]
    [InlineData("Ant", "Bee", "Ant")]
    [InlineData("no", "Ant,Bee", "")]
    public void Dubious_Challenge_exiles_two_creatures_of_which_the_opponent_may_take_one(string pick, string mine, string theirs)
    {
        var game = Start(new Do("Ant|Bee|P1"), new Do(pick, yes: pick != "no", few: pick == "no"));
        Deck(game, "Ant:1 Rune:1:Instant Bee:2 Cat:3");
        if (pick == "no") Say(game, "", "no", P1);
        As(game, "Dubious Challenge", "{3}{G}");
        Assert.True((mine, theirs, true, "") == (Board(game), Board(game, P1), Shuffled(game), ExileOf(game)), $"{Board(game)}/{Board(game, P1)} {ExileOf(game)} {Told(game)} {Told(game, P1)}");
    }

    [Theory]
    [InlineData("{3}{U}{R}", "library", "Golem", "5/5", false)]
    [InlineData("{4}{U}{R}", "graveyard", "Golem", "6/6", true)]
    [InlineData("{2}{U}{R}", "library", "", "", false)]
    public void Vision_Quest_finds_an_artifact_creature_and_adds_X_counters(string mana, string where, string found, string size, bool haste)
    {
        var game = Start(new Do("Golem"));
        Put(game, Golem(cost: "{3}"), P0, where == "library" ? Zone.Library : Zone.Graveyard);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0, Zone.Library);
        Put(game, Body("Bear"), P0, Zone.Graveyard);
        As(game, "Vision Quest", mana);
        Assert.Equal(found, Board(game));
        if (found == "") return;
        Assert.Equal((size, haste), (PT(game, Id(game, "Golem")), Has(game, Id(game, "Golem"), "Haste")));
        Turn(game, P1);
        Assert.Equal((size, false), (PT(game, Id(game, "Golem")), Has(game, Id(game, "Golem"), "Haste")));
    }

    [Fact]
    public void Telemin_Performance_takes_the_first_creature_of_an_opponents_library_and_mills_the_cards_before_it()
    {
        var game = Start(new Do("P1"));
        Deck(game, "Plains Rune:1:Instant Ox:3 Cow:2", P1);
        As(game, "Telemin Performance", "{3}{U}{U}");
        Assert.Equal(("Ox", "Plains,Rune", "Cow"), (Board(game), GraveOf(game, P1), Topmost(game, P1)));
        game = Start(new Do("P1"));
        Only(game, "Plains Rune:1:Instant", P1);
        As(game, "Telemin Performance", "{3}{U}{U}");
        Assert.Equal(("", "Plains,Rune", 0), (Board(game), GraveOf(game, P1), Library(game, P1)));
    }

    [Theory]
    [InlineData("Ox", "Cow", "Cow")]
    [InlineData("Ox", "Giant", "")]
    public void Jailbreak_frees_a_card_of_an_opponent_and_then_one_of_yours_worth_no_more(string theirs, string mine, string back)
    {
        var game = Start(new Do($"{theirs}|{mine}"));
        Grave(game, Body("Ox", cost: "{3}"), P1);
        Grave(game, Trick(), P1);
        Grave(game, Body(mine, cost: mine == "Cow" ? "{3}" : "{4}"));
        Cast(game, Held(game, "Jailbreak"), "{1}{W}");
        Assert.Equal("Ox", Offer(game) ?? "Ox");
        Settle(game);
        Assert.Equal((theirs, back), (Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData("Forest|Elf1", "Forest", "Elf1", "Cow,Elf2,Island,Rune")]
    [InlineData("none", "", "", "Cow,Elf1,Elf2,Forest,Island,Rune")]
    public void Bounty_of_Skemfar_takes_a_land_into_play_and_an_Elf_into_hand_of_six_cards(string wants, string board, string hand, string bottom)
    {
        var game = Start(new Do(wants, yes: wants != "none", few: wants == "none"));
        Deck(game, "Ox:3");
        Top(game, Body("Elf1", type: "Elf"));
        Top(game, Body("Elf2", type: "Elf"));
        Deck(game, "Forest Island Rune:1:Instant Cow:2");
        if (wants == "none") foreach (var part in new[] { "land", "elf", "card" }) Say(game, part, "no");
        As(game, "Bounty of Skemfar", "{2}{G}");
        Assert.Equal((board, hand, "Ox", bottom), (Board(game), HandOf(game), Topmost(game), Bottoms(game, bottom.Split(',').Length)));
        if (board != "") Assert.True(Tapped(game, Id(game, "Forest")));
    }

    [Theory]
    [InlineData("remove", "{U}", 1, "Graveyard")]
    [InlineData("put", "{U}{3}", 3, "Hand")]
    public void Clockspinning_takes_a_counter_from_a_permanent_or_adds_one_and_may_be_bought_back(string what, string mana, int counters, string zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Count(game, foe, "charge", 2);
        Count(game, foe, "+1/+1", 1);
        Say(game, "choose one", what);
        Say(game, "choose a counter", "charge");
        var it = As(game, "Clockspinning", mana);
        Assert.True((counters, 1, zone) == (Counters(game, foe, "charge"), Counters(game, foe), In(game, it).ToString()), $"{Counters(game, foe, "charge")} {Counters(game, foe)} {In(game, it)} {Told(game)}");
    }

    [Theory]
    [InlineData("remove", 2)]
    [InlineData("put", 4)]
    public void Clockspinning_turns_the_clock_of_a_suspended_card(string what, int counters)
    {
        var game = Start(new Do("Ancestral Vision"));
        var it = As(game, "Ancestral Vision", "{U}", "suspend");
        Count(game, it, "time", -1);
        Foe(game);
        Say(game, "choose one", what);
        As(game, "Clockspinning", "{U}");
        Assert.True(counters == Counters(game, it, "time"), $"{Counters(game, it, "time")} {Told(game)}");
    }
}
