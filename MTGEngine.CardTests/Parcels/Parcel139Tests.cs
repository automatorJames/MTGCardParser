using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 139: cards with an ability that no other card has.</summary>
public sealed class Parcel139Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>Asked before all else; no answer lets the rest decide.</summary>
        public Func<GameState, Decision, DecisionResponse> Says;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            if (Says?.Invoke(state, decision) is { } said) return said;
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets when pick is not ("yes" or "no"):
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick is not ("no" or ""));
                        case ChooseNumber when int.TryParse(pick, out var number): return new DecisionResponse(Number: number);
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

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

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
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], game.State.Monarch));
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Convoke" or "Delve" or "Myriad" or "Training" or "Toxic" or "Modular" or "Mutate" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Ward" or "Devour" or "Renown" or "Kicker" or "Crew" or "Plot")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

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

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>"Foe 3/3 Zombie white {3}" (a green 2/2 Bear unless said), "Rock is Artifact {2}", or a card of the corpus.</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-'));
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (white|blue|black|red|green|gold|colorless))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name);
        var cost = made.Groups[6].Success ? made.Groups[6].Value : made.Groups[5].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", "gold" => "{R}{G}", "colorless" => "{2}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[1].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    static ObjectId Id(Game game, string name) => game.State.All.Concat(game.State.Outside?.Values ?? []).Where(x => x.Card.Name.Split(" // ")[0] == name || x.OriginalCard?.Name == name).OrderBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    static CardDefinition Food(string name = "Pie") => Thing(name, "{1}", "Artifact") with { Subtypes = ["Food"] };

    static CardDefinition Of(string name, string type, string subtype, string cost = "{1}") => Thing(name, cost, type.Split(' ')) with { Subtypes = [subtype] };

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    static CardDefinition Wagon(string name = "Wagon") => Of(name, "Artifact", "Vehicle", "{2}");

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    /// <summary>This player discards a card, one that does nothing unless told.</summary>
    static ObjectId Discards(Game game, PlayerId who, ObjectId? card = null)
    {
        var id = card ?? Junk(game, who);
        game.Discard(who, id);
        Settle(game);
        return id;
    }

    /// <summary>Turns a face-down creature up with all of this mana, as much of it as can be for {X}.</summary>
    static void TurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    /// <summary>How many cards each scry (surveil) of this player looked at.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Poison(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Poison;

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Walker(Game game, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Power = null, Toughness = null }, owner ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty));
        Settle(game);
        return id;
    }

    /// <summary>From now on this player attacks so: each of these creatures this player or planeswalker.</summary>
    static void Against(Game game, PlayerId who, params (ObjectId Attacker, TargetRef Defender)[] attacks) =>
        Of(game, who).Says = (_, x) => x is ChooseAttackers ? new DecisionResponse(Attacks: [.. attacks]) : null;

    [Theory]
    [InlineData("", "Battlefield P0,Battlefield P0,Graveyard P1,Battlefield P1")]
    [InlineData("the vampire gone", "Graveyard P1,Graveyard P0,Graveyard P1,Battlefield P1")]
    [InlineData("the card dug up and buried again", "Graveyard P1,Battlefield P0,Graveyard P1,Battlefield P1")]
    public void Krovikan_Vampire_raises_each_creature_it_hurt_that_died_until_you_lose_it(string but, string after)
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, name: "Other"), Foe(game, 5, 5, "Big")];
        var it = Play(game, "Krovikan Vampire", "{3}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        Hit(game, it, all[0], 2);
        Hit(game, it, all[1], 1);
        Hit(game, it, all[3], 3);
        Dies(game, all[1]);
        Dies(game, all[2]);
        if (but.Contains("gone")) game.MoveToZone(it, Zone.Exile);
        if (but.Contains("dug")) { game.MoveToZone(all[0], Zone.Exile); game.MoveToZone(all[0], Zone.Graveyard); }
        string Where() => string.Join(",", all.Select(x => $"{In(game, x)} {Whose(game, x)}"));
        Go(game, Step.End);
        Assert.Equal(after, Where());
        if (but != "") return;
        Turn(game, P1, Step.End);
        Assert.Equal(after, Where());
        Give(game, it, P1);
        Settle(game);
        Assert.Equal("Graveyard,Graveyard", Zones(game, all[0], all[1]));
    }

    [Theory]
    [InlineData(0, 3, 0, true, 20, "3/3 Black Creature Demon")]
    [InlineData(4, 5, 0, true, 16, "5/5 Black Creature Demon")]
    [InlineData(0, 3, 0, false, 23, "")]
    [InlineData(18, 3, 3, true, 2, "")]
    [InlineData(4, 0, 0, true, 16, "")]
    public void Tivash_Gloom_Summoner_pays_all_the_life_gained_for_a_demon_of_that_size(int lost, int gained, int lostAfter, bool yes, int life, string made)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Tivash, Gloom Summoner", "{4}{B}");
        Assert.Equal("4/4 Lifelink", Is(game, it));
        if (lost > 0) Gain(game, -lost);
        if (gained > 0) { Gain(game, 1); Gain(game, gained - 1); }
        if (lostAfter > 0) Gain(game, -lostAfter);
        Go(game, Step.End);
        Assert.Equal((life, made), (Life(game), Made(game)));
        if (made != "") Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void Tivash_Gloom_Summoner_does_nothing_in_their_end_step()
    {
        var game = Start();
        Enter(game, "Tivash, Gloom Summoner");
        Turn(game, P1);
        Gain(game, 3);
        Go(game, Step.End);
        Assert.Equal((23, ""), (Life(game), Made(game)));
    }

    [Theory]
    [InlineData("attacks", "Library", "20:13")]
    [InlineData("blocks", "Library", "20:20")]
    [InlineData("idles", "Battlefield", "20:20")]
    [InlineData("attacks for the other player", "Library", "13:20")]
    public void Inferno_Hellion_goes_back_into_its_owners_library_after_a_fight(string how, string zone, string lives)
    {
        var game = Start();
        var foe = Foe(game, 1, 1);
        var it = Play(game, "Inferno Hellion", "{3}{R}");
        Assert.Equal("7/3 Trample", Is(game, it));
        if (how == "attacks") Fight(game, [it]);
        else if (how != "idles")
        {
            if (how != "blocks") Give(game, it, P1);
            Turn(game, P1);
            if (how == "blocks") Fight(game, [foe], (it, foe)); else Fight(game, [it]);
        }
        var before = Library(game);
        Go(game, Step.End);
        Assert.Equal((zone, lives, zone == "Library" ? 1 : 0), (Zones(game, it), Lives(game), Library(game) - before));
        Assert.Equal(zone == "Library", Shuffled(game));
    }

    [Fact]
    public void Ephara_God_of_the_Polis_is_a_creature_with_devotion_seven()
    {
        var game = Start();
        var it = Play(game, "Ephara, God of the Polis", "{2}{W}{U}");
        Assert.Equal(("White Blue Enchantment", true), (Looks(game, it), Has(game, it, "Indestructible")));
        Charm(game, cost: "{1}{W}{W}{U}{U}");
        Charm(game, P1, cost: "{W}{W}");
        Assert.Equal("White Blue Enchantment", Looks(game, it));
        Charm(game, name: "Other", cost: "{W/U}");
        Assert.Equal("6/5 White Blue Creature Enchantment God", Looks(game, it));
    }

    [Theory]
    [InlineData("creature", 1)]
    [InlineData("two", 1)]
    [InlineData("dead", 1)]
    [InlineData("theirs", 0)]
    [InlineData("stone", 0)]
    [InlineData("herself", 0)]
    public void Ephara_God_of_the_Polis_draws_in_the_upkeep_after_another_creature_entered(string what, int drawn)
    {
        var game = Start();
        if (what == "herself") Charm(game, cost: "{W}{W}{W}{U}{U}");
        else Turn(game, P0);
        var it = Enter(game, "Ephara, God of the Polis");
        Assert.Equal(what == "herself", Looks(game, it).Contains("Creature"));
        if (what is "creature" or "two" or "dead") Mine(game);
        if (what == "two") Mine(game);
        if (what == "dead") Dies(game, Id(game, "Mine"));
        if (what == "theirs") Foe(game);
        if (what == "stone") Stone(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(drawn, Hand(game));
        Mine(game, name: "Late");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(drawn + 1, Hand(game));
    }

    [Fact]
    public void Confounding_Conundrum_sends_a_land_home_for_the_second_land_of_a_turn()
    {
        var game = Start(second: new Do("Savannah"));
        Play(game, "Confounding Conundrum", "{1}{U}");
        Assert.Equal(1, Hand(game));
        Put(game, "Savannah", P1);
        Turn(game, P1);
        Land(game, Held(game, "Plains", P1), P1);
        Enter(game, "Forest");
        Enter(game, "Forest");
        Assert.Equal(("", 2), (HandOf(game, P1), On(game, "Forest")));
        Enter(game, "Swamp", P1);
        Assert.Equal(("Savannah", "Plains,Swamp", "Plains,Savannah,Swamp"), (HandOf(game, P1), Board(game, P1), Offer(game, who: P1)));
    }

    [Fact]
    public void Confounding_Conundrum_sees_the_other_of_two_lands_that_enter_together()
    {
        var game = Start();
        Enter(game, "Confounding Conundrum");
        Turn(game, P1);
        As(game, "Explosive Vegetation", "{3}{G}", by: P1);
        Assert.Equal(("Plains,Plains", ""), (HandOf(game, P1), Board(game, P1)));
    }

    [Theory]
    [InlineData("Rith, Liberated Primeval", "", 0)]
    [InlineData("Rith, Liberated Primeval", "{2}", 2)]
    [InlineData("Wyrm", "", 0)]
    [InlineData("Wyrm", "{2}", 2)]
    [InlineData("Mine", "", 2)]
    public void Rith_Liberated_Primeval_wards_itself_and_other_dragons(string aim, string extra, int damage)
    {
        var game = Start(second: new Do(aim));
        Mine(game, 4, 4, "Wyrm", "Dragon");
        Mine(game, 4, 4);
        Assert.Equal("5/5", PT(game, Play(game, "Rith, Liberated Primeval", "{2}{R}{G}{W}")));
        As(game, Held(game, "Shock", P1), "{R}" + extra, by: P1, left: extra == "" ? 0 : 2);
        Assert.Equal(damage, Damage(game, Id(game, aim)));
    }

    [Theory]
    [InlineData("over", true)]
    [InlineData("exactly", false)]
    [InlineData("on top of damage", true)]
    [InlineData("deathtouch", true)]
    [InlineData("walker", true)]
    [InlineData("mine", false)]
    [InlineData("two", true)]
    public void Rith_Liberated_Primeval_makes_one_dragon_after_excess_damage_to_theirs(string what, bool made)
    {
        var game = Start();
        var it = Enter(game, "Rith, Liberated Primeval");
        Assert.True(Has(game, it, "Flying"));
        var foe = Foe(game, 4, 4);
        if (what is "over" or "two") Hit(game, it, foe, 5);
        if (what == "two") Hit(game, it, Foe(game, name: "Other"), 5);
        if (what == "exactly") Hit(game, it, foe, 4);
        if (what == "on top of damage") { Hit(game, it, foe, 2); Hit(game, it, foe, 3); }
        if (what == "deathtouch") Hit(game, Mine(game, keywords: "Deathtouch"), foe, 2);
        if (what == "walker") Hit(game, it, Walker(game, 2, P1), 3);
        if (what == "mine") Hit(game, it, Mine(game), 5);
        Go(game, Step.End);
        Assert.Equal(made ? "4/4 Red Creature Dragon" : "", Made(game));
        if (made) Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Turn(game, P1, Step.End);
        Assert.Equal(made ? 1 : 0, Tokens(game).Count);
    }

    [Fact]
    public void The_Raven_Man_makes_one_bird_in_the_end_step_of_a_turn_with_a_discard()
    {
        var game = Start();
        var it = Play(game, "The Raven Man", "{1}{B}");
        Assert.Equal("2/1", PT(game, it));
        Go(game, Step.End);
        Assert.Equal("", Made(game));
        Discards(game, P0);
        Discards(game, P1);
        Go(game, Step.End);
        Assert.Equal(("1/1 Black Creature Bird", "1/1 Flying"), (Made(game), Is(game, Tokens(game)[0].Id)));
        Turn(game, P1, Step.End);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Discards(game, P1);
        Go(game, Step.End);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (Tokens(game)[0].Id, foe)));
    }

    [Fact]
    public void The_Raven_Man_makes_the_opponent_discard_at_sorcery_speed()
    {
        var game = Start();
        var it = Enter(game, "The Raven Man");
        Junk(game);
        Junk(game, P1);
        Junk(game, P1);
        OnlyAsASorcery(game, it, "{3}{B}", "discard");
        Pay(game, it, "{3}{B}{T}", "discard");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("four", 1)]
    [InlineData("their two halves", 1)]
    [InlineData("gained back", 1)]
    [InlineData("two each", 0)]
    [InlineData("three", 0)]
    [InlineData("in their turn", 0)]
    public void Knight_of_the_Ebon_Legion_grows_when_a_player_lost_four_life(string what, int counters)
    {
        var game = Start();
        var it = Play(game, "Knight of the Ebon Legion", "{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal("4/5 Deathtouch", Is(game, it));
        Turn(game, what == "in their turn" ? P1 : P0);
        Assert.Equal("1/2", Is(game, it));
        if (what is "four" or "in their turn") Gain(game, -4);
        if (what == "three") Gain(game, -3, P1);
        if (what is "their two halves" or "gained back") { Gain(game, -2, P1); Gain(game, -2, P1); }
        if (what == "gained back") Gain(game, 6, P1);
        if (what == "two each") { Gain(game, -2); Gain(game, -2, P1); }
        Go(game, Step.End);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 18)]
    [InlineData(2, 16)]
    public void Sawblade_Skinripper_deals_as_much_as_you_sacrificed(int others, int life)
    {
        var game = Start(new Do("Mine|Charm|P1"));
        var (mine, charm, stone) = (Mine(game), Charm(game), Stone(game));
        var it = Play(game, "Sawblade Skinripper", "{1}{B}{R}");
        Assert.Equal("3/2 Menace", Is(game, it));
        Sacrifices(game, Foe(game), P1);
        if (others > 0) { Pay(game, it, "{2}"); Pay(game, it, "{2}"); }
        for (var i = 0; i < 2 * others - 2; i++) Sacrifices(game, Put(game, "Forest"));
        Assert.Equal((others > 0 ? "Graveyard,Graveyard,Battlefield" : "Battlefield,Battlefield,Battlefield", others > 0 ? 2 : 0), (Zones(game, mine, charm, stone), Counters(game, it)));
        Assert.False(others > 0 && Offered(game, it, "{2}"));
        Go(game, Step.End);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        Turn(game, P1, Step.End);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Mine", false, "2,1,Flying")]
    [InlineData("Mine", true, "0,0,")]
    [InlineData("Plain", false, "0,0,")]
    [InlineData("Foe", false, "0,0,")]
    [InlineData("Host of the Hereafter", false, "2,0,")]
    public void Host_of_the_Hereafter_passes_on_the_counters_of_the_dead(string dies, bool few, string heir)
    {
        var game = Start(new Do(few ? "nobody" : "Ox", few: few));
        var ox = Mine(game, name: "Ox");
        var it = Play(game, "Host of the Hereafter", "{2}{B}{G}");
        Assert.Equal("4/4", PT(game, it));
        Mine(game, name: "Plain");
        foreach (var id in new[] { Mine(game), Foe(game) }) { Count(game, id, "+1/+1", 2); Count(game, id, "flying", 1); }
        if (few) Say(game, "", "");
        Dies(game, Id(game, dies));
        Assert.Equal(heir, $"{Counters(game, ox)},{Counters(game, ox, "flying")},{All(game, ox, "Flying")}");
    }

    [Fact]
    public void Norns_Decree_poisons_those_who_hit_you_and_rewards_attacks_on_the_poisoned()
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Play(game, "Norn's Decree", "{2}{W}");
        Fight(game, [mine]);
        Assert.Equal((0, 0, 0), (Poison(game), Poison(game, P1), Hand(game)));
        Turn(game, P1);
        Hit(game, foe, P0, 1, false);
        Assert.Equal(0, Poison(game, P1));
        Fight(game, [foe, other]);
        Assert.Equal((15, 0, 1, 0, 0), (Life(game), Poison(game), Poison(game, P1), Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal((1, 0, 1), (Hand(game), Hand(game, P1), Poison(game, P1)));
        game.Emit(new PoisonChanged(P0, 1));
        Turn(game, P1, Step.Untap);
        Fight(game, [foe]);
        Assert.Equal((1, 1, 2), (Hand(game), Hand(game, P1), Poison(game, P1)));
    }

    [Theory]
    [InlineData("yes", 2, 4)]
    [InlineData("no", 3, 3)]
    [InlineData("empty", 0, 3)]
    public void Gatewatch_Beacon_hands_its_loyalty_to_a_planeswalker(string how, int left, int loyalty)
    {
        var game = Start(new Do(yes: how != "no"));
        var it = Play(game, "Gatewatch Beacon", "{2}{W}");
        Assert.Equal((3, "W"), (Counters(game, it, "loyalty"), TapsFor(game, it)));
        Enter(game, "Jace Beleren", P1);
        Assert.Equal(3, Counters(game, it, "loyalty"));
        if (how == "empty") Count(game, it, "loyalty", -3);
        Of(game).Asked.Clear();
        var jace = As(game, "Jace Beleren", "{1}{U}{U}");
        Assert.Equal((left, loyalty, how != "empty"), (Counters(game, it, "loyalty"), Counters(game, jace, "loyalty"), Of(game).Asked.OfType<YesNo>().Any()));
    }

    [Theory]
    [InlineData(8, false, "2/2")]
    [InlineData(9, false, "3/3")]
    [InlineData(9, true, "3/3")]
    public void Resplendent_Griffin_grows_as_it_attacks_with_the_citys_blessing(int lands, bool lost, string size)
    {
        var game = Start();
        var it = Play(game, "Resplendent Griffin", "{1}{W}{U}");
        for (var i = 0; i < lands; i++) Enter(game, "Forest");
        if (lost) foreach (var id in game.State.Battlefield.Where(x => x.Id != it).Take(5).ToList()) Dies(game, id.Id);
        Assert.Equal("2/2 Flying", string.Join(" ", PT(game, it), All(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("Mine", 4, 1, "4/3")]
    [InlineData("Mine", 5, 0, "4/3")]
    [InlineData("Stone", 1, 0, "")]
    public void Historians_Wisdom_draws_on_the_mightiest_creature(string on, int foe, int drawn, string size)
    {
        var game = Start(new Do(on));
        Foe(game, foe, 9);
        var (mine, stone) = (Mine(game), Stone(game));
        Charm(game);
        var it = Play(game, "Historian's Wisdom", "{2}{G}");
        Assert.Equal(("Foe,Mine,Stone", drawn, on), (Offer(game), Hand(game), game.State.Object(On(game, it).Value).Card.Name));
        if (size != "") Assert.Equal(size, PT(game, mine));
        else Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("", "17:17")]
    [InlineData("bounced", "20:17")]
    [InlineData("token", "20:17")]
    [InlineData("grown", "16:16")]
    public void Sarevok_Deathbringer_makes_each_player_pay_for_a_quiet_turn(string what, string lives)
    {
        var game = Start();
        var it = Play(game, "Sarevok, Deathbringer", "{3}{B}");
        Assert.Equal("3/4", PT(game, it));
        if (what == "bounced") game.MoveToZone(Put(game, "Forest", P1), Zone.Hand);
        if (what == "token") Dies(game, Token(game));
        if (what == "grown") Count(game, it, "+1/+1", 1);
        Dies(game, Held(game, "Forest"));
        Go(game, Step.End);
        Turn(game, P1, Step.End);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("revealed", 1)]
    [InlineData("not revealed", 0)]
    [InlineData("controlled", 1)]
    [InlineData("come too late", 0)]
    [InlineData("none", 0)]
    public void Orator_of_Ojutai_draws_with_a_dragon_shown_or_at_hand(string dragon, int drawn)
    {
        var game = Start(new Do(yes: dragon != "not revealed", few: dragon == "not revealed"));
        if (dragon.Contains("revealed")) Held(game, Body("Wyrm", type: "Dragon"));
        if (dragon == "controlled") Mine(game, type: "Dragon");
        var it = As(game, "Orator of Ojutai", "{1}{W}", settle: false);
        if (dragon == "come too late") Mine(game, type: "Dragon");
        var held = Hand(game);
        Settle(game);
        Assert.Equal(("0/4 Defender,Flying", drawn), (Is(game, it), Hand(game) - held));
    }

    [Theory]
    [InlineData("from your graveyard", true)]
    [InlineData("from your graveyard for them", true)]
    [InlineData("cast from your graveyard", true)]
    [InlineData("from your hand", false)]
    [InlineData("from their graveyard", false)]
    public void Prized_Amalgam_rises_after_a_creature_that_rose(string how, bool rises)
    {
        var game = Start();
        Mine(game, type: "Zombie");
        var it = Grave(game, "Prized Amalgam");
        if (how.StartsWith("cast")) As(game, Grave(game, "Gravecrawler"), "{B}");
        else game.MoveToZone(how == "from your hand" ? Held(game, Bear) : Grave(game, Bear, how == "from their graveyard" ? P1 : P0), Zone.Battlefield, how.EndsWith("them") ? P1 : P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal((rises ? Zone.Battlefield : Zone.Graveyard, rises), (In(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Prized_Amalgam_is_cast_as_a_plain_zombie()
    {
        var game = Start();
        Assert.Equal("3/3 Blue Black Creature Zombie", Looks(game, Play(game, "Prized Amalgam", "{1}{U}{B}")));
    }

    [Theory]
    [InlineData("{G}", "20:18")]
    [InlineData("{G}{W}", "23:18")]
    public void Vigorous_Charge_gives_trample_and_life_if_kicked(string mana, string lives)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, 3, 3), Mine(game, name: "Other"), Foe(game, 1, 1));
        As(game, "Vigorous Charge", mana);
        Assert.Equal((true, false), (Has(game, mine, "Trample"), Has(game, other, "Trample")));
        Hit(game, mine, P0, 0, false);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(lives, Lives(game));
        Turn(game, P0);
        Assert.False(Has(game, mine, "Trample"));
        Fight(game, [mine]);
        Assert.Equal(lives.Split(':')[0], $"{Life(game)}");
    }

    [Theory]
    [InlineData("Zada, Hedron Grinder", false, "6/6 5/5 5/5 2/2 2/2")]
    [InlineData("Mine", false, "3/3 5/5 2/2 2/2 2/2")]
    [InlineData("Zada, Hedron Grinder", true, "6/6 2/2 2/2 2/2 2/2")]
    public void Zada_Hedron_Grinder_shares_a_spell_with_each_of_yours_it_could_target(string aim, bool theirs, string sizes)
    {
        var game = Start(new Do(aim), new Do(aim));
        var (mine, other, shy, foe) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Shy", keywords: "Shroud"), Foe(game));
        var it = Play(game, "Zada, Hedron Grinder", "{3}{R}");
        As(game, "Giant Growth", "{G}", by: theirs ? P1 : P0);
        Assert.Equal(sizes, PTs(game, it, mine, other, shy, foe));
    }

    [Theory]
    [InlineData("Ink-Treader Nephilim", true, "3 3 3 0")]
    [InlineData("Ink-Treader Nephilim", false, "3 3 3 0")]
    [InlineData("Foe", true, "0 0 3 0")]
    public void Ink_Treader_Nephilim_spreads_anybodys_spell_to_each_other_creature(string aim, bool theirs, string damage)
    {
        var game = Start(new Do(aim), new Do(aim));
        var (mine, foe, shy) = (Mine(game, 4, 4), Foe(game, 4, 4), Foe(game, 4, 4, "Shy", keywords: "Shroud"));
        var it = Play(game, "Ink-Treader Nephilim", "{R}{G}{W}{U}");
        Assert.Equal("3/3", PT(game, it));
        Count(game, it, "+1/+1", 1);
        As(game, "Lightning Bolt", "{R}", by: theirs ? P1 : P0);
        Assert.Equal(damage, string.Join(" ", new[] { it, mine, foe, shy }.Select(x => Damage(game, x))));
    }

    [Theory]
    [InlineData("Bear", "", 1)]
    [InlineData("Bear", "on the field", 0)]
    [InlineData("Bear", "in the graveyard", 0)]
    [InlineData("Wizard", "", 0)]
    [InlineData("Bear", "theirs", 1)]
    public void Volo_Guide_to_Monsters_copies_a_creature_spell_of_a_new_kind(string type, string bear, int copies)
    {
        var game = Start();
        if (bear == "on the field") Mine(game);
        if (bear == "in the graveyard") Grave(game, Bear);
        if (bear == "theirs") Foe(game);
        Assert.Equal("3/2", PT(game, Play(game, "Volo, Guide to Monsters", "{2}{G}{U}")));
        As(game, Body("New", type: type), "{1}{G}");
        Assert.Equal((1 + copies, copies), (On(game, "New"), Tokens(game).Count));
        Spell(game, "{1}");
        As(game, Body("Next", type: type), "{1}{G}");
        Assert.Equal(1, On(game, "Next"));
    }

    [Theory]
    [InlineData("{1}{U}{U}", "Sorcery", 2)]
    [InlineData("{U/R}", "Enchantment", 1)]
    [InlineData("{1}{R}", "Instant", 0)]
    [InlineData("{U}{U}", "Creature", 0)]
    public void Namor_the_Sub_Mariner_makes_a_merfolk_for_each_blue_symbol(string cost, string type, int made)
    {
        var game = Start();
        Foe(game, type: "Merfolk");
        var it = Play(game, "Namor the Sub-Mariner", "{1}{U}{U}");
        Assert.Equal("1/4 Flying", Is(game, it));
        As(game, Trick(cost, type), cost == "{U/R}" ? "{U}" : cost);
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 Blue Creature Merfolk", made)), $"{1 + made}/4"), (Made(game), PT(game, it)));
        As(game, Trick("{U}", "Instant"), "{U}", by: P1);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(3, 1, 0)]
    public void Gor_Muldrak_Amphinologist_gives_a_salamander_to_whoever_has_the_fewest_creatures(int foes, int mine, int theirs)
    {
        var game = Start();
        for (var i = 0; i < foes; i++) Foe(game, name: "Foe" + i);
        Assert.Equal("3/2", PT(game, Play(game, "Gor Muldrak, Amphinologist", "{1}{G}{U}")));
        Go(game, Step.End);
        string Expected(int n) => n == 0 ? "" : "4/3 Blue Creature Salamander Warrior";
        Assert.Equal((Expected(mine), Expected(theirs)), (Made(game), Made(game, P1)));
        Turn(game, P1, Step.End);
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Gor_Muldrak_Amphinologist_protects_you_and_yours_from_salamanders()
    {
        var game = Start();
        var (mine, newt, foe) = (Mine(game), Foe(game, name: "Newt", type: "Salamander"), Foe(game));
        var it = Enter(game, "Gor Muldrak, Amphinologist");
        foreach (var id in new[] { it, mine })
        {
            Hit(game, newt, id, 1);
            Declare(game, id);
            Assert.Equal((0, ""), (Damage(game, id), Blocks(game, (newt, id))));
            game.Emit(new CombatEnded());
        }
        Turn(game, P1);
        Fight(game, [newt, foe]);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void The_Sentry_Golden_Guardian_brings_the_Void_for_the_opponent()
    {
        var game = Start();
        var it = Play(game, "The Sentry, Golden Guardian", "{3}{W}");
        Assert.Equal(("5/5 Flying,Indestructible,Vigilance", "", "5/5 Black Creature Horror Villain"), (Is(game, it), Made(game), Made(game, P1)));
        var voided = Tokens(game, P1)[0].Id;
        Assert.Equal(("The Void", "Flying,Indestructible", "Legendary"), (game.State.Object(voided).Card.Name, All(game, voided, "Flying", "Indestructible", "Haste"), string.Join(",", Now(game, voided).Supertypes)));
        var foe = Foe(game);
        Turn(game, P1);
        Assert.Equal("The Void", Declare(game));
        Assert.False(game.State.Object(foe).Attacking);
    }

    [Theory]
    [InlineData("Rhino", "20:14", 3)]
    [InlineData("Tok", "20:17", 3)]
    [InlineData("none", "20:18", 0)]
    public void Ghired_Conclave_Exile_populates_an_attacker(string which, string lives, int tokens)
    {
        var game = Start(new Do(which == "Rhino" ? "Rhino|Rhino Token" : which));
        Token(game);
        Token(game, P1, "Theirs");
        var it = Play(game, "Ghired, Conclave Exile", "{2}{R}{G}{W}");
        Assert.Equal(("2/5", "1/1 Green Creature Goblin, 4/4 Green Creature Rhino"), (PT(game, it), Made(game).Replace("Colorless", "Green")));
        Assert.True(Has(game, Tokens(game).Last().Id, "Trample"));
        if (which == "none") foreach (var x in Tokens(game)) Dies(game, x.Id);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((lives, tokens), (Lives(game), Tokens(game).Count));
        if (tokens > 0) Assert.True(Tokens(game).Last().Tapped);
    }

    [Theory]
    [InlineData("Graveyard", "Battlefield")]
    [InlineData("Exile", "Exile")]
    public void Deathpact_Angel_leaves_a_cleric_that_brings_it_back(string from, string after)
    {
        var game = Start();
        var it = Play(game, "Deathpact Angel", "{3}{W}{B}{B}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Dies(game, it);
        Assert.Equal("1/1 White Black Creature Cleric", Made(game));
        if (from == "Exile") game.MoveToZone(it, Zone.Exile);
        var cleric = Tokens(game)[0].Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, cleric, "{3}{W}{B}{B}{T}");
        Assert.Equal((after, ""), (Zones(game, it), Made(game)));
    }

    [Fact]
    public void Voice_of_Resurgence_answers_their_spells_in_your_turn_and_its_own_death()
    {
        var game = Start();
        var it = Play(game, "Voice of Resurgence", "{G}{W}");
        Spell(game, "{1}");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("", Made(game));
        Turn(game, P0);
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2 White Green Creature Elemental", Made(game));
        Foe(game);
        Mine(game);
        Assert.Equal("3/3 White Green Creature Elemental", Made(game));
        Dies(game, it);
        Assert.Equal("3/3 White Green Creature Elemental, 3/3 White Green Creature Elemental", Made(game));
    }

    [Fact]
    public void Reef_Worm_grows_from_fish_to_whale_to_kraken()
    {
        var game = Start();
        var it = Play(game, "Reef Worm", "{3}{U}");
        Assert.Equal("0/1", PT(game, it));
        Dies(game, it);
        foreach (var next in new[] { "3/3 Blue Creature Fish", "6/6 Blue Creature Whale", "9/9 Blue Creature Kraken", "" })
        {
            Assert.Equal(next, Made(game));
            if (next != "") Dies(game, Tokens(game)[0].Id);
        }
    }

    [Theory]
    [InlineData(0, false, 1)]
    [InlineData(1, false, 1)]
    [InlineData(-1, false, 0)]
    [InlineData(0, true, 0)]
    public void Seraphic_Greatsword_sends_an_angel_against_the_player_with_the_most_life(int more, bool atWalker, int angels)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Seraphic Greatsword", "{1}{W}");
        Pay(game, it, "{4}");
        Assert.Equal("4/4", PT(game, mine));
        if (more != 0) Gain(game, more, P1);
        if (atWalker) Against(game, P0, (mine, TargetRef.Of(Walker(game, 9, P1))));
        Declare(game, mine);
        Assert.Equal(angels, Tokens(game).Count);
        if (angels == 0) return;
        Assert.Equal(("4/4 White Creature Angel", true, true), (Made(game), Tokens(game)[0].Tapped, Has(game, Tokens(game)[0].Id, "Flying")));
        Blocks(game);
        Strike(game);
        Assert.Equal(12 + more, Life(game, P1));
    }

    [Fact]
    public void Quartzwood_Crasher_makes_a_beast_as_big_as_the_trampling_damage()
    {
        var game = Start();
        var (mine, plain, foe) = (Mine(game, 3, 3, keywords: "Trample"), Mine(game, name: "Plain"), Foe(game));
        var it = Play(game, "Quartzwood Crasher", "{2}{R}{R}{G}");
        Assert.Equal("6/6 Trample", Is(game, it));
        Fight(game, [plain]);
        Assert.Equal("", Made(game));
        Fight(game, [it, mine, plain], (foe, it));
        Assert.Equal((11, "7/7 Green Creature Beast Dinosaur"), (Life(game, P1), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Trample"));
        Turn(game, P1);
        Fight(game, [Foe(game, name: "Stomper", keywords: "Trample")]);
        Assert.Equal((18, 1, 0), (Life(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Old", 0)]
    [InlineData("New", 1)]
    [InlineData("New Newer Old", 1)]
    public void Goro_Goro_and_Satoru_raise_a_dragon_when_a_newcomer_connects(string attackers, int made)
    {
        var game = Start();
        Mine(game, name: "Old");
        Turn(game, P0);
        var foe = Foe(game);
        var it = Play(game, "Goro-Goro and Satoru", "{U}{B}{R}");
        Assert.Equal("3/4", PT(game, it));
        Mine(game, name: "New");
        Mine(game, name: "Newer");
        Pay(game, it, "{1}{R}");
        Assert.Equal((true, true, false), (Has(game, it, "Haste"), Has(game, Id(game, "New"), "Haste"), Has(game, foe, "Haste")));
        Fight(game, [.. attackers.Split(' ').Select(x => Id(game, x))]);
        Assert.Equal(made == 0 ? "" : "5/5 Red Creature Dragon Spirit", Made(game));
        if (made > 0) Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Turn(game, P0);
        Assert.False(Has(game, it, "Haste"));
    }

    [Fact]
    public void Kingpin_Wilson_Fisk_is_paid_once_a_turn_for_a_sacrificed_creature()
    {
        var game = Start();
        var it = Play(game, "Kingpin, Wilson Fisk", "{3}{B}");
        Assert.Equal("3/6 Menace", Is(game, it));
        Sacrifices(game, Stone(game));
        Sacrifices(game, Foe(game), P1);
        Dies(game, Mine(game));
        Assert.Equal("", Made(game));
        Sacrifices(game, Mine(game));
        Sacrifices(game, Mine(game));
        Assert.Equal("Colorless Artifact Treasure, Colorless Artifact Treasure", Made(game));
        Turn(game, P1);
        Sacrifices(game, it);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(5, 0)]
    public void Magmatic_Galleon_turns_excess_noncombat_damage_into_treasure(int toughness, int made)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 1, toughness), Mine(game, 3, 1));
        var it = Play(game, "Magmatic Galleon", "{3}{R}{R}");
        Assert.Equal(("Foe", Zone.Graveyard, made), (Offer(game), In(game, foe), Tokens(game).Count));
        Pay(game, it, "", "crew");
        Assert.Equal("5/5 Red Artifact Creature Vehicle", Looks(game, it));
        var small = Foe(game, 1, 1);
        Fight(game, [it], (small, it));
        Assert.Equal((Zone.Graveyard, made), (In(game, small), Tokens(game).Count));
        Foe(game, 1, 1);
        Foe(game, 1, 1);
        Begin(game, Step.Main2);
        As(game, "Pyroclasm", "{1}{R}");
        Assert.Equal(made + 1, Tokens(game).Count);
    }

    [Fact]
    public void Evin_Waterdeep_Opportunist_is_paid_once_a_turn_when_anybody_sacrifices_creatures()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        Foe(game);
        var it = Play(game, "Evin, Waterdeep Opportunist", "{3}{B}");
        Assert.Equal("2/4 Menace", Is(game, it));
        Sacrifices(game, Stone(game));
        Assert.Equal("", Made(game));
        As(game, "Innocent Blood", "{B}");
        Assert.Equal(("Colorless Artifact Treasure", true, "4/4"), (Made(game), Tokens(game)[0].Tapped, PT(game, it)));
        Sacrifices(game, Mine(game));
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Sacrifices(game, Foe(game), P1);
        Assert.Equal((2, "6/4"), (Tokens(game).Count, PT(game, it)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Evin_Waterdeep_Opportunist_is_warded_by_a_creature(bool foe, int damage)
    {
        var game = Start(second: new Do("Evin, Waterdeep Opportunist|Foe"));
        var it = Enter(game, "Evin, Waterdeep Opportunist");
        if (foe) Foe(game);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((damage, "", foe ? 1 : 0), (Damage(game, it), Board(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Blightreaper_Thallid_turns_for_green_or_life_and_leaves_saprolings()
    {
        var game = Start();
        var it = Play(game, "Blightreaper Thallid // Blightsower Thallid", "{1}{B}");
        Assert.Equal("2/2 Black Creature Fungus", Looks(game, it));
        OnlyAsASorcery(game, it, "{3}");
        Assert.False(Offered(game, it, "{2}"));
        Dies(game, Put(game, "Blightreaper Thallid // Blightsower Thallid"));
        Assert.Equal("", Made(game));
        Pool(game, "{3}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((18, "3/3 Black Green Creature Fungus Phyrexian", "1/1 Green Creature Phyrexian Saproling"), (Life(game), Looks(game, it), Made(game)));
        Dies(game, it);
        Assert.Equal("1/1 Green Creature Phyrexian Saproling, 1/1 Green Creature Phyrexian Saproling", Made(game));
    }

    [Theory]
    [InlineData("Mine|Other", "Hand,Hand", "Battlefield", 2)]
    [InlineData("Mine|Lent", "Hand,Battlefield", "Battlefield", 1)]
    [InlineData("Mine|Tok", "Hand,Battlefield", "Battlefield", 2)]
    [InlineData("Mine|Stormfront Riders", "Hand,Battlefield", "Hand", 2)]
    public void Stormfront_Riders_bring_a_soldier_for_each_creature_back_in_your_hand(string wants, string after, string riders, int soldiers)
    {
        var game = Start(new Do(wants));
        var (mine, other, lent, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, name: "Lent"), Foe(game));
        Give(game, lent, P0);
        Token(game);
        var it = Play(game, "Stormfront Riders", "{4}{W}");
        int Soldiers() => Tokens(game).Count(x => x.Card.Name != "Tok");
        Assert.Equal((after, riders, soldiers, "Lent,Mine,Other,Stormfront Riders,Tok"), (Zones(game, mine, other), Zones(game, it), Soldiers(), Offer(game)));
        Assert.Equal("1/1 White Creature Soldier", Looks(game, Tokens(game).Last().Id));
        if (riders == "Hand") return;
        game.MoveToZone(foe, Zone.Hand);
        game.MoveToZone(Put(game, "Forest"), Zone.Hand);
        Dies(game, Mine(game));
        Assert.Equal((soldiers, "4/3 Flying"), (Soldiers(), Is(game, it)));
    }

    [Fact]
    public void Poetic_Ingenuity_pays_for_each_attacking_dinosaur_and_hatches_one_a_turn()
    {
        var game = Start();
        var (rex, raptor, bear) = (Mine(game, type: "Dinosaur", name: "Rex"), Mine(game, type: "Dinosaur", name: "Raptor"), Mine(game));
        Play(game, "Poetic Ingenuity", "{2}{R}");
        Fight(game, [bear]);
        Assert.Equal("", Made(game));
        Fight(game, [rex, raptor]);
        Assert.Equal("Colorless Artifact Treasure, Colorless Artifact Treasure", Made(game));
        Turn(game, P1);
        Fight(game, [Foe(game, type: "Dinosaur")]);
        Begin(game, Step.Main2, P1);
        As(game, Thing("Stone", "{1}", "Artifact"), "{1}", by: P1);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0);
        Spell(game, "{1}");
        Assert.Equal(2, Tokens(game).Count);
        As(game, Thing("Stone", "{1}", "Artifact"), "{1}");
        As(game, Thing("Stone", "{1}", "Artifact"), "{1}");
        Assert.Equal((3, "3/1 Red Creature Dinosaur"), (Tokens(game).Count, Looks(game, Tokens(game).Last().Id)));
        Turn(game, P0);
        As(game, Thing("Stone", "{1}", "Artifact"), "{1}");
        Assert.Equal(4, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{R}", 0)]
    [InlineData("{4}{R}", 2)]
    public void Warbreak_Trumpeter_turned_up_brings_x_goblins(string mana, int goblins)
    {
        var game = Start();
        var it = Way(game, "Warbreak Trumpeter", "{3}", "face down");
        TurnUp(game, it, mana);
        Assert.Equal(("1/1 Red Creature Goblin", string.Join(", ", Enumerable.Repeat("1/1 Red Creature Goblin", goblins))), (Looks(game, it), Made(game)));
        Assert.Equal("1/1", PT(game, Play(game, "Warbreak Trumpeter", "{R}")));
        Assert.Equal(goblins, Tokens(game).Count);
    }

    [Fact]
    public void Longhorn_Sharpshooter_shoots_as_it_is_plotted_and_not_as_it_enters()
    {
        var game = Start(new Do("P1"));
        Foe(game);
        var it = Way(game, "Longhorn Sharpshooter", "{3}{R}", "plot");
        Assert.Equal((Zone.Exile, 18, "Foe,P0,P1", false), (In(game, it), Life(game, P1), Offer(game), For(game, it, "")));
        Turn(game, P0);
        As(game, it, "");
        Assert.Equal(("3/3 Reach", 18), (Is(game, it), Life(game, P1)));
        Play(game, "Longhorn Sharpshooter", "{2}{R}");
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Artifact_Possession_burns_for_a_tap_or_an_ability_without_one()
    {
        var game = Start(new Do("Chimeric Staff", number: 1));
        var (staff, mill, other) = (Put(game, "Chimeric Staff", P1), Put(game, "Millstone", P1), Put(game, "Chimeric Staff", P1));
        var it = Play(game, "Artifact Possession", "{2}{B}");
        Assert.Equal(staff, On(game, it));
        Pay(game, other, "{1}", by: P1, x: true);
        Assert.Equal(20, Life(game, P1));
        Pay(game, staff, "{1}", by: P1, x: true);
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
        Tire(game, staff, other);
        Settle(game);
        Assert.Equal(16, Life(game, P1));
        game.Emit(new Attached(it, mill));
        Use(game, mill, by: P1);
        Assert.Equal((14, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Hawkeyes_Bow_shoots_from_the_hand_of_whoever_bears_it()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, keywords: "Lifelink"), Mine(game, name: "Other"));
        var it = Play(game, "Hawkeye's Bow", "{R}");
        Pay(game, it, "{1}");
        Assert.Equal("3/2 Lifelink,Reach", Is(game, mine));
        Tire(game, other);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Tire(game, mine);
        Settle(game);
        Assert.Equal("21:19", Lives(game));
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal("25:15", Lives(game));
    }

    [Fact]
    public void Joyful_Stormsculptor_burns_opponents_and_the_battles_they_protect_for_convoke()
    {
        var game = Start();
        var siege = As(game, "Invasion of Vryn // Overloaded Mage-Ring", "{3}{U}");
        Turn(game, P1);
        var guarded = As(game, "Invasion of Vryn // Overloaded Mage-Ring", "{3}{U}", by: P1);
        Turn(game, P0);
        var it = Play(game, "Joyful Stormsculptor", "{3}{U}{R}");
        Assert.Equal(("2/3", "1/1 Blue Red Creature Elemental, 1/1 Blue Red Creature Elemental"), (PT(game, it), Made(game)));
        Spell(game, "{1}");
        Assert.Equal(("20:20", 4, 4), (Lives(game), Counters(game, siege, "defense"), Counters(game, guarded, "defense")));
        As(game, "Triplicate Spirits", "{4}{W}{W}");
        Assert.Equal(("20:19", 3, 4), (Lives(game), Counters(game, siege, "defense"), Counters(game, guarded, "defense")));
    }

    [Fact]
    public void Last_Laugh_hurts_all_for_each_permanent_lost_until_no_creature_is_left()
    {
        var game = Start();
        var (mine, foe, small) = (Mine(game, 6, 6), Foe(game, 6, 6), Foe(game, 1, 1, "Small"));
        var it = Play(game, "Last Laugh", "{2}{B}{B}");
        Discards(game, P0);
        game.MoveToZone(Put(game, "Forest"), Zone.Hand);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Dies(game, Put(game, "Forest", P1));
        Assert.Equal(("18:18", 2, 2, Zone.Graveyard, Zone.Battlefield), (Lives(game), Damage(game, mine), Damage(game, foe), In(game, small), In(game, it)));
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal(("16:16", Zone.Graveyard), (Lives(game), In(game, it)));
        Assert.Equal((Zone.Graveyard, "16:16"), (In(game, Play(game, "Last Laugh", "{2}{B}{B}")), Lives(game)));
    }

    [Fact]
    public void Rampaging_Raptor_bites_a_planeswalker_of_the_player_it_hit()
    {
        var game = Start();
        var (theirs, mine) = (Walker(game, 9, P1), Walker(game, 9));
        var it = Play(game, "Rampaging Raptor", "{2}{R}{R}");
        Assert.Equal("4/4 Haste,Trample", Is(game, it));
        Pay(game, it, "{2}{R}");
        Assert.Equal("6/4", PT(game, it));
        Hit(game, it, P1, 1, false);
        Fight(game, [it]);
        Assert.Equal((13, 3, 9), (Life(game, P1), Loyalty(game, theirs), Loyalty(game, mine)));
    }

    [Fact]
    public void Rampaging_Raptor_bites_a_battle_the_player_it_hit_protects()
    {
        var game = Start();
        var siege = As(game, "Invasion of Vryn // Overloaded Mage-Ring", "{3}{U}");
        var it = Enter(game, "Rampaging Raptor");
        var foe = Foe(game, 1, 3);
        Fight(game, [it], (foe, it));
        Assert.Equal((19, 3), (Life(game, P1), Counters(game, siege, "defense")));
    }

    [Fact]
    public void Justice_returns_what_red_creatures_and_spells_deal()
    {
        var game = Start(second: new Do("P0"));
        var (red, green, mine) = (Foe(game, name: "Red", cost: "{R}"), Foe(game), Mine(game, 4, 4, cost: "{R}"));
        Play(game, "Justice", "{2}{W}{W}");
        Hit(game, green, P0, 2);
        Assert.Equal("18:20", Lives(game));
        Hit(game, red, P0, 2);
        Assert.Equal("16:18", Lives(game));
        Hit(game, mine, red, 1);
        Assert.Equal("15:18", Lives(game));
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal("12:15", Lives(game));
        Hit(game, Put(game, Thing("Brazier", "{R}", "Artifact"), P1), P0, 1, false);
        Assert.Equal("11:15", Lives(game));
        Turn(game, P1);
        As(game, "Pyroclasm", "{1}{R}", by: P1);
        Assert.Equal("11:9", Lives(game));
    }

    [Theory]
    [InlineData(1, "Graveyard")]
    [InlineData(2, "Battlefield")]
    public void Justice_costs_two_white_each_upkeep(int plains, string after)
    {
        var game = Start();
        var it = Enter(game, "Justice");
        for (var i = 0; i < plains; i++) Put(game, "Plains");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((after, plains), (Zones(game, it), game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped == (after == "Battlefield"))));
    }

    [Theory]
    [InlineData("attacks", "R")]
    [InlineData("attacks and turns", "R")]
    [InlineData("turns and attacks", "CC")]
    [InlineData("idles", "")]
    [InlineData("attacks in a turn without another main phase", "")]
    public void Conduit_of_Storms_and_of_Emrakul_make_mana_in_the_main_phase_after_their_attack(string what, string mana)
    {
        var game = Start();
        var it = Play(game, "Conduit of Storms // Conduit of Emrakul", "{2}{R}");
        Assert.Equal("2/3 Red Creature Horror Werewolf", Looks(game, it));
        void Turns()
        {
            Pay(game, it, "{3}{R}{R}");
            Assert.Equal("5/4 Colorless Creature Eldrazi Werewolf", Looks(game, it));
        }
        if (what.StartsWith("turns")) Turns();
        if (what != "idles") Declare(game, it);
        if (what.EndsWith("and turns")) Turns();
        var from = game.Log.Count;
        if (what.Contains("without")) Turn(game, P0, Step.Main1); else Go(game, Step.Main2);
        Assert.Equal(mana, string.Concat(game.Log.Skip(from).OfType<ManaAdded>().Select(x => new string(x.Color is { } color ? ManaCost.Symbol(color)[0] : 'C', x.Amount))));
        from = game.Log.Count;
        Turn(game, P0, Step.Main1);
        Assert.Empty(game.Log.Skip(from).OfType<ManaAdded>());
    }

    [Theory]
    [InlineData("their spell", "Battlefield", "4/4")]
    [InlineData("their ability", "Battlefield", "4/4")]
    [InlineData("your spell", "Graveyard", "")]
    public void Sand_Golem_discarded_by_them_rises_at_the_end_step(string by, string after, string size)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Assert.Equal("3/3", PT(game, Play(game, "Sand Golem", "{5}")));
        var it = Held(game, "Sand Golem");
        if (by != "your spell") Turn(game, P1);
        if (by == "their ability") Pay(game, Put(game, "The Raven Man", P1), "{3}{B}{T}", by: P1);
        else As(game, "Mind Rot", "{2}{B}", by: by == "your spell" ? P0 : P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Go(game, Step.End);
        Assert.Equal((after, size), (Zones(game, it), size == "" ? "" : PT(game, it)));
    }

    [Theory]
    [InlineData("small", true)]
    [InlineData("big", false)]
    [InlineData("grown", false)]
    [InlineData("small, declined", false)]
    [InlineData("lent to them", true)]
    [InlineData("theirs", false)]
    [InlineData("small, Shirei gone", false)]
    [InlineData("small, Shirei gone and back", false)]
    public void Shirei_Shizos_Caretaker_returns_your_small_dead_while_it_stays(string what, bool back)
    {
        var game = Start(new Do(yes: !what.Contains("declined")));
        var it = Play(game, "Shirei, Shizo's Caretaker", "{4}{B}");
        Assert.Equal("2/2", PT(game, it));
        var one = Put(game, Body("One", what == "big" ? 2 : 1, 1), what == "theirs" ? P1 : P0);
        if (what == "grown") Count(game, one, "+1/+1", 1);
        if (what == "lent to them") Give(game, one, P1);
        Dies(game, one);
        Assert.Equal(Zone.Graveyard, In(game, one));
        if (what.Contains("gone")) game.MoveToZone(it, Zone.Exile);
        if (what.Contains("back")) game.MoveToZone(it, Zone.Battlefield);
        Go(game, Step.End);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, In(game, one));
        if (back) Assert.Equal(P0, Whose(game, one));
    }

    [Theory]
    [InlineData("you", 0, 3)]
    [InlineData("nobody", 1, 0)]
    [InlineData("your planeswalker", 1, 0)]
    public void Faramir_Prince_of_Ithilien_draws_or_musters_by_what_they_attacked(string attacked, int drawn, int soldiers)
    {
        var game = Start();
        var (foe, walker) = (Foe(game), Walker(game, 9));
        Assert.Equal("3/3", PT(game, Play(game, "Faramir, Prince of Ithilien", "{2}{W}{U}")));
        Go(game, Step.End);
        Assert.Equal((0, 0), (Hand(game), Tokens(game).Count));
        Turn(game, P1);
        if (attacked != "nobody") Against(game, P1, (foe, attacked == "you" ? TargetRef.Of(P0) : TargetRef.Of(walker)));
        if (attacked != "nobody") Fight(game, [foe]);
        Go(game, Step.End);
        Assert.Equal((drawn, string.Join(", ", Enumerable.Repeat("1/1 White Creature Human Soldier", soldiers))), (Hand(game), Made(game)));
        Turn(game, P1, Step.End);
        Assert.Equal((drawn, soldiers), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Defiant_Vanguard_takes_what_it_blocked_along_and_finds_rebels()
    {
        var game = Start(new Do("Dear|Ox|Rebel"));
        var (foe, other, mine) = (Foe(game, 1, 5), Foe(game, name: "Other"), Mine(game, 1, 9));
        foreach (var (name, type, cost) in new[] { ("Dear", "Rebel", "{5}"), ("Rebel", "Rebel", "{4}"), ("Ox", "Ox", "{1}") }) Top(game, Body(name, type: type, cost: cost));
        var it = Play(game, "Defiant Vanguard", "{2}{W}");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{5}{T}");
        Assert.Equal((1, 0, true), (On(game, "Rebel"), On(game, "Dear") + On(game, "Ox"), Shuffled(game)));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, [foe, other], (it, foe), (mine, other));
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, it, foe, mine, other));
        Go(game, Step.EndCombat);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, it, foe, mine, other));
    }

    [Theory]
    [InlineData(true, 4, 2, 0)]
    [InlineData(false, 0, 0, 0)]
    public void Foe_Razer_Regent_fattens_your_fighters_at_the_end_step(bool yes, int damage, int counters, int theirs)
    {
        var game = Start(new Do("Foe|Mine", yes: yes));
        var (foe, mine) = (Foe(game, 3, 9), Mine(game, 1, 9));
        var it = Play(game, "Foe-Razer Regent", "{5}{G}{G}");
        Assert.Equal(("4/5 Flying", damage, yes ? 3 : 0), (Is(game, it), Damage(game, foe), Damage(game, it)));
        As(game, "Prey Upon", "{G}");
        Assert.Equal((3, damage + 1, 0), (Damage(game, mine), Damage(game, foe), Counters(game, mine)));
        Go(game, Step.End);
        Assert.Equal((counters, 2, theirs), (Counters(game, it), Counters(game, mine), Counters(game, foe)));
        Go(game, Step.End);
        Assert.Equal((counters, 2), (Counters(game, it), Counters(game, mine)));
    }

    [Theory]
    [InlineData("", "Battlefield P0", "Graveyard P1")]
    [InlineData("gone before", "Battlefield P0", "Battlefield P0")]
    [InlineData("unhurt", "Graveyard P1", "Graveyard P1")]
    public void Seraph_raises_what_it_hurt_until_you_lose_it(string what, string after, string last)
    {
        var game = Start();
        var foe = Foe(game, 2, 4);
        var it = Play(game, "Seraph", "{6}{W}");
        Assert.Equal("4/4 Flying", Is(game, it));
        if (what != "unhurt") Hit(game, it, foe, 1);
        Dies(game, foe);
        string Where() => $"{In(game, foe)} {Whose(game, foe)}";
        Assert.Equal("Graveyard P1", Where());
        if (what == "gone before") Dies(game, it);
        Turn(game, P1, Step.End);
        Assert.Equal(after, Where());
        if (what != "gone before") Give(game, it, P1);
        Settle(game);
        Assert.Equal(last, Where());
    }

    [Theory]
    [InlineData(true, true, "0 0 1")]
    [InlineData(true, false, "0 1 1")]
    [InlineData(false, true, "1 1 1")]
    public void Fortune_Loyal_Steed_comes_back_fresh_with_one_who_saddled_it(bool saddled, bool taken, string counters)
    {
        var game = Start(new Do(taken ? "Mine" : "nobody", few: !taken));
        var (mine, other, idle) = (Mine(game, 1, 1), Mine(game, 1, 1, "Other"), Mine(game, 1, 1, "Idle"));
        Tire(game, idle);
        var it = Play(game, "Fortune, Loyal Steed", "{2}{W}");
        Assert.Equal(("2/4", "2"), (PT(game, it), Scried(game)));
        foreach (var id in new[] { it, mine, other }) Count(game, id, "+1/+1", 1);
        if (saddled)
        {
            Of(game).Says = (_, x) => x is ChooseTargets t && t.Prompt.Contains("saddle", StringComparison.OrdinalIgnoreCase) && game.State.Step == Step.Main1 ? DecisionResponse.Of([TargetRef.Of(mine), TargetRef.Of(other)]) : null;
            Pay(game, it, "", "saddle");
            Assert.Equal("TTT", Turned(game, mine, other, idle));
        }
        if (!taken) Say(game, "saddled", "");
        Fight(game, [it]);
        Assert.Equal((saddled ? "Mine,Other" : null, counters, "20:17"), (Offer(game, "exile"), string.Join(" ", new[] { it, mine, other }.Select(x => Counters(game, x))), Lives(game)));
        if (saddled) Assert.Equal((taken ? "UU" : "UT", "Battlefield,Battlefield"), (Turned(game, it, mine), Zones(game, it, mine)));
    }

    [Fact]
    public void Total_War_destroys_those_who_could_have_attacked_and_didnt()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, name: "Attacker", keywords: "Vigilance"), Foe(game, name: "Idle"), Foe(game, name: "Tired"), Foe(game, 0, 4, "Rampart", "Wall"), Stone(game, P1), Mine(game)];
        Play(game, "Total War", "{3}{R}");
        Turn(game, P1);
        Tire(game, all[2]);
        var late = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(late, Body("Late"), P1, P1, Zone.Hand)));
        game.MoveToZone(late, Zone.Battlefield, P1);
        Declare(game, all[0]);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, [.. all, late]));
        var lazy = Mine(game, name: "Lazy");
        Turn(game, P0);
        Declare(game, all[5]);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, all[5], lazy, all[2]));
    }

    [Fact]
    public void Zagras_Thief_of_Heartbeats_kills_planeswalkers_with_any_creature_of_yours()
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game, type: "Cleric"), Mine(game, type: "Warrior", name: "Other"), Foe(game));
        Mine(game, type: "Warrior", name: "Third");
        var it = Held(game, "Zagras, Thief of Heartbeats");
        Assert.False(For(game, it, "{1}{B}{R}"));
        As(game, it, "{2}{B}{R}");
        Assert.Equal(("4/4 Deathtouch,Flying,Haste", "Deathtouch", ""), (Is(game, it), Kw(game, mine), Kw(game, foe)));
        ObjectId[] walkers = [Walker(game, 9, P1), Walker(game, 9, P1), Walker(game, 9)];
        Hit(game, it, walkers[0], 1);
        Assert.Equal(8, Loyalty(game, walkers[0]));
        Against(game, P0, (mine, TargetRef.Of(walkers[0])), (it, TargetRef.Of(walkers[1])), (other, TargetRef.Of(P1)));
        Fight(game, [mine, it, other]);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 18), (Zones(game, walkers), Life(game, P1)));
        Turn(game, P1);
        Against(game, P1, (foe, TargetRef.Of(walkers[2])));
        Fight(game, [foe]);
        Assert.Equal(7, Loyalty(game, walkers[2]));
    }

    [Fact]
    public void Cry_of_Contrition_haunts_a_creature_and_strikes_again_as_it_dies()
    {
        var game = Start(new Do("P1|Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        for (var i = 0; i < 3; i++) Junk(game, P1);
        Junk(game);
        var it = Play(game, "Cry of Contrition", "{B}");
        Assert.Equal((Zone.Exile, 2, 1), (In(game, it), Hand(game, P1), Hand(game)));
        Dies(game, mine);
        Assert.Equal(2, Hand(game, P1));
        Dies(game, foe);
        Assert.Equal((1, 1), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("{4}{G}{G}", false, "10/10", 10)]
    [InlineData("{7}{G}{G}", false, "20/20", 0)]
    [InlineData("{4}{G}{G}", true, "5/5", 13)]
    public void Grunn_the_Lonely_King_doubles_as_it_attacks_alone(string mana, bool company, string size, int life)
    {
        var game = Start();
        var mine = Mine(game);
        var it = As(game, "Grunn, the Lonely King", mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(mana.Contains('7') ? ("10/10", 5) : ("5/5", 0), (PT(game, it), Counters(game, it)));
        Fight(game, company ? [it, mine] : [it]);
        Assert.Equal((size, life), (PT(game, it), Life(game, P1)));
        if (life == 0) return;
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Trouble_in_Pairs_draws_for_every_second_thing_they_do()
    {
        var game = Start();
        var (foe, other, walker, mine) = (Foe(game), Foe(game, name: "Other"), Walker(game, 9), Mine(game));
        Play(game, "Trouble in Pairs", "{2}{W}{W}");
        Draws(game, 1);
        Spell(game, "{1}");
        Spell(game, "{1}");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Draws(game, 1, P1);
        Assert.Equal(1, Hand(game));
        Draws(game, 2, P1);
        Assert.Equal(2, Hand(game));
        Spell(game, "{1}", by: P1);
        Assert.Equal(2, Hand(game));
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(3, Hand(game));
        Against(game, P1, (foe, TargetRef.Of(P0)), (other, TargetRef.Of(walker)));
        Fight(game, [foe, other]);
        Assert.Equal(3, Hand(game));
        Turn(game, P1, Step.Untap);
        Against(game, P1, (foe, TargetRef.Of(P0)), (other, TargetRef.Of(P0)));
        Fight(game, [foe, other]);
        Assert.Equal(4, Hand(game));
    }

    [Theory]
    [InlineData(true, true, "P1,P0")]
    [InlineData(true, false, "P1,P1")]
    [InlineData(false, true, "P0,P1")]
    public void Trouble_in_Pairs_has_opponents_skip_extra_turns(bool theirs, bool there, string turns)
    {
        var game = Start();
        if (there) Enter(game, "Trouble in Pairs");
        game.ExtraTurns.Push(theirs ? P1 : P0);
        game.Run(3);
        Assert.Equal(turns, string.Join(",", game.Log.OfType<TurnBegan>().Skip(1).Take(2).Select(x => x.Player)));
    }

    [Fact]
    public void Maeve_Insidious_Singer_goads_and_draws_as_the_creature_attacks_your_opponent()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Maeve, Insidious Singer", "{2}{U}{U}");
        Assert.Equal("3/4", PT(game, it));
        Pay(game, it, "{2}{U}");
        Assert.Equal("Mine,Other", Declare(game, other));
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Maeve_Insidious_Singer_doesnt_draw_for_an_attack_on_you()
    {
        var game = Start(new Do("Foe"));
        Foe(game);
        var it = Enter(game, "Maeve, Insidious Singer");
        Turn(game, P1);
        Pay(game, it, "{2}{U}");
        Assert.Equal("Foe", Declare(game));
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData("Rebel", 0)]
    [InlineData("Rebel Mine", 1)]
    [InlineData("Rebel Mine Other", 1)]
    [InlineData("Mine Other", 0)]
    public void Glimmer_Lens_draws_as_its_bearer_attacks_in_company(string attackers, int drawn)
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        Mine(game, name: "Other");
        var it = Play(game, "Glimmer Lens", "{1}{W}");
        var rebel = Tokens(game)[0].Id;
        Assert.Equal(("2/2 Red Creature Rebel", rebel), (Made(game), On(game, it)));
        Fight(game, [.. attackers.Split(' ').Select(x => x == "Rebel" ? rebel : Id(game, x))]);
        Assert.Equal(drawn, Hand(game));
        Begin(game, Step.Main2);
        Pay(game, it, "{1}{W}", "equip");
        Assert.Equal(Id(game, "Mine"), On(game, it));
    }

    [Fact]
    public void Valeron_Wardens_draw_as_yours_become_renowned()
    {
        var game = Start();
        var (free, theirs) = (Put(game, "Topan Freeblade"), Put(game, "Topan Freeblade", P1));
        var it = Play(game, "Valeron Wardens", "{2}{G}");
        Assert.Equal("1/3", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(("3/5", 1), (PT(game, it), Hand(game)));
        Fight(game, [free]);
        Assert.Equal((1, 2), (Counters(game, free), Hand(game)));
        Turn(game, P1);
        Fight(game, [theirs]);
        Assert.Equal((1, 2), (Counters(game, theirs), Hand(game)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it, free]);
        Assert.Equal(("3/5", 2), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(3, 0, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(0, 2, 1)]
    public void Mangara_the_Diplomat_draws_as_two_attack_you_or_your_planeswalkers(int you, int walkers, int drawn)
    {
        var game = Start();
        var walker = Walker(game, 9);
        var it = Play(game, "Mangara, the Diplomat", "{3}{W}");
        Assert.Equal("2/4 Lifelink", Is(game, it));
        Spell(game, "{1}");
        Spell(game, "{1}");
        Turn(game, P1);
        var foes = Enumerable.Range(0, you + walkers).Select(x => Foe(game, name: "Foe" + x)).ToArray();
        Against(game, P1, [.. foes.Select((x, i) => (x, i < you ? TargetRef.Of(P0) : TargetRef.Of(walker)))]);
        Fight(game, foes);
        Assert.Equal((drawn, 20 - 2 * you, 9 - 2 * walkers), (Hand(game), Life(game), Loyalty(game, walker)));
        Spell(game, "{1}", by: P1);
        Assert.Equal(drawn, Hand(game));
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(drawn + 1, Hand(game));
    }

    [Theory]
    [InlineData("Small", "", 1)]
    [InlineData("Small Tiny Big", "", 1)]
    [InlineData("Big", "", 0)]
    [InlineData("Small Tiny", "Tiny", 2)]
    [InlineData("Small", "Small", 1)]
    public void Rigo_Streetwise_Mentor_draws_as_the_small_attack_a_player_or_planeswalker(string attackers, string atWalker, int drawn)
    {
        var game = Start();
        foreach (var (name, power) in new[] { ("Small", 1), ("Tiny", 0), ("Big", 2) }) Mine(game, power, 2, name);
        var walker = Walker(game, 9, P1);
        var it = As(game, "Rigo, Streetwise Mentor", "{W}{W}{U}");
        Assert.Equal(("2/2", 1), (PT(game, it), Counters(game, it, "shield")));
        Hit(game, it, it, 5);
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, it), Damage(game, it), Counters(game, it, "shield")));
        Against(game, P0, [.. attackers.Split(' ').Select(x => (Id(game, x), x == atWalker ? TargetRef.Of(walker) : TargetRef.Of(P1)))]);
        Fight(game, []);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("", "Exile,Exile,Battlefield,Battlefield", "Battlefield,Battlefield,Battlefield,Battlefield")]
    [InlineData("gone in response", "Battlefield,Battlefield,Battlefield,Battlefield", "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Deputy_of_Detention_takes_all_their_namesakes_until_it_leaves(string what, string held, string after)
    {
        var game = Start(new Do("Foe"));
        ObjectId[] all = [Foe(game), Foe(game), Foe(game, name: "Other"), Mine(game, name: "Foe")];
        Put(game, "Plains", P1);
        var it = Play(game, "Deputy of Detention", "{1}{W}{U}", settle: false);
        ResolveTop(game);
        Before(game, () => { if (what != "") game.MoveToZone(it, Zone.Graveyard); });
        Assert.Equal(("Foe,Foe,Other", held), (Offer(game), Zones(game, all)));
        if (what == "") { Assert.Equal("1/3", PT(game, it)); Dies(game, it); }
        Assert.Equal((after, P1), (Zones(game, all), Whose(game, all[1])));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void Boxing_Ring_matches_equals_and_pays_the_winner(int toughness, bool wins)
    {
        var game = Start();
        var (foe, big, mine) = (Foe(game), Foe(game, name: "Big", cost: "{3}"), Mine(game, name: "Idle"));
        var it = Play(game, "Boxing Ring", "{1}{G}");
        Assert.False(Offered(game, it));
        Come(game, Body("Theirs", 9, 9), P1);
        Assert.Equal((0, null), (Damage(game, mine), Offer(game)));
        game.MoveToZone(Id(game, "Theirs"), Zone.Exile);
        var fighter = As(game, Body("Fighter", 3, toughness), "{1}{G}");
        Assert.Equal((Zone.Graveyard, wins ? Zone.Battlefield : Zone.Graveyard, 0, wins), (In(game, foe), In(game, fighter), Damage(game, big), Offered(game, it)));
        if (!wins) return;
        Pay(game, it, "{T}");
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Turn(game, P0, Step.Untap);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("your planeswalker", 20, 5)]
    [InlineData("you still", 16, 9)]
    [InlineData("out of step", 16, 9)]
    public void Windshaper_Planetar_turns_attackers_from_you_to_your_planeswalker(string to, int life, int loyalty)
    {
        var game = Start(new Do(to == "you still" ? "P0" : "Walker", yes: to != "you still", few: to == "you still"));
        var (foe, other, walker) = (Foe(game), Foe(game, name: "Other"), Walker(game, 9));
        Turn(game, P1);
        var it = Held(game, "Windshaper Planetar");
        if (to == "out of step") As(game, it, "{4}{W}");
        Declare(game, foe, other);
        if (to != "out of step") As(game, it, "{4}{W}");
        Assert.Equal("4/4 Flash,Flying", Is(game, it));
        Blocks(game);
        Strike(game);
        Assert.Equal((life, loyalty), (Life(game), Loyalty(game, walker)));
    }

    [Theory]
    [InlineData("Foe", "Exile,Battlefield")]
    [InlineData("", "Battlefield,Battlefield")]
    public void Haytham_Kenway_leads_knights_and_detains_one_creature(string wants, string held)
    {
        var game = Start(new Do(wants, few: wants == ""));
        if (wants == "") Say(game, "", "");
        ObjectId[] all = [Foe(game), Foe(game, name: "Killer", type: "Assassin")];
        var (knight, bear) = (Mine(game, type: "Knight", name: "Knight"), Mine(game));
        var it = Play(game, "Haytham Kenway", "{2}{W}{U}");
        Assert.Equal(("3/3 4/4 2/2", "Foe,Killer", held), (PTs(game, it, knight, bear), Offer(game), Zones(game, all)));
        foreach (var id in new[] { it, knight, bear }) Hit(game, all[1], id, 1);
        Assert.Equal((0, 0, 1), (Damage(game, it), Damage(game, knight), Damage(game, bear)));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", "2/2"), (Zones(game, all), PT(game, knight)));
    }

    [Theory]
    [InlineData(0, 1, "Colorless Artifact Clue")]
    [InlineData(1, 3, "Colorless Artifact Clue")]
    [InlineData(1, 1, "")]
    public void Wojek_Investigator_investigates_while_they_hold_more_cards(int mine, int theirs, string made)
    {
        var game = Start();
        Assert.Equal("2/4 Flying,Vigilance", Is(game, Play(game, "Wojek Investigator", "{2}{W}")));
        for (var i = 0; i < mine; i++) Junk(game);
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Made(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData("Pirate", "", "theirs to you")]
    [InlineData("Bear", "", "")]
    [InlineData("Bear", "DoubleStrike", "")]
    public void Admiral_Beckett_Brass_plunders_a_player_hit_by_three_pirates(string third, string keywords, string taken)
    {
        var game = Start(new Do("Stone"));
        var (mate, other, stone) = (Mine(game, type: "Pirate", keywords: keywords), Mine(game, type: third, name: "Other"), Stone(game, P1));
        Put(game, "Plains", P1);
        Mine(game, name: "Own");
        var it = Play(game, "Admiral Beckett Brass", "{1}{U}{B}{R}");
        Assert.Equal(("3/3", "3/3", third == "Pirate" ? "3/3" : "2/2"), (PT(game, it), PT(game, mate), PT(game, other)));
        Fight(game, [it, mate, other]);
        Dies(game, mate);
        Foe(game);
        Go(game, Step.End);
        Assert.Equal((taken == "" ? P1 : P0, taken == "" ? null : "Foe,Stone"), (Whose(game, stone), Offer(game)));
        if (taken == "") return;
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, stone));
    }

    [Fact]
    public void Treacherous_Pit_Dweller_changes_sides_as_it_comes_from_a_graveyard()
    {
        var game = Start();
        var it = Play(game, "Treacherous Pit-Dweller", "{B}{B}");
        Assert.Equal(("4/3", P0), (PT(game, it), Whose(game, it)));
        Dies(game, it);
        Assert.Equal(("5/4", P1, Zone.Battlefield), (PT(game, it), Whose(game, it), In(game, it)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Witch_Hunt_burns_its_controller_and_passes_to_and_fro()
    {
        var game = Start();
        var it = Play(game, "Witch Hunt", "{4}{R}");
        Gain(game, 5);
        Gain(game, 5, P1);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("16:20", P0), (Lives(game), Whose(game, it)));
        Go(game, Step.End);
        Assert.Equal(P1, Whose(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("16:16", Lives(game));
        Go(game, Step.End);
        Assert.Equal(P0, Whose(game, it));
        Turn(game, P1, Step.Upkeep, Step.End);
        Assert.Equal(("16:16", P0), (Lives(game), Whose(game, it)));
    }

    [Fact]
    public void Spectrum_Sentinel_gains_life_for_their_nonbasic_lands()
    {
        var game = Start();
        var it = Play(game, "Spectrum Sentinel", "{1}");
        Assert.Equal("1/2", PT(game, it));
        Enter(game, "Plains", P1);
        Enter(game, "Savannah");
        Come(game, Bear, P1);
        Assert.Equal(20, Life(game));
        Enter(game, "Savannah", P1);
        Assert.Equal(21, Life(game));
        Hit(game, Foe(game, cost: "{R}{G}"), it, 1);
        Assert.Equal(0, Damage(game, it));
        Hit(game, Foe(game), it, 1);
        Assert.Equal(1, Damage(game, it));
    }

    [Fact]
    public void Watcher_of_the_Roost_turns_up_for_a_white_card_shown()
    {
        var game = Start();
        var it = Way(game, "Watcher of the Roost", "{3}", "face down");
        Held(game, Bear);
        Pool(game, "{4}");
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        Held(game, Body("Dove", cost: "{W}"));
        Unmask(game, it, "");
        Assert.Equal(("2/1 Flying", 22, 2), (Is(game, it), Life(game), Hand(game)));
        Play(game, "Watcher of the Roost", "{2}{W}");
        Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData("dredged", "Golgari Brownscale", 22, 2)]
    [InlineData("not dredged", "Forest", 20, 1)]
    [InlineData("raised", "Golgari Brownscale", 22, 0)]
    [InlineData("bounced", "Golgari Brownscale", 20, 0)]
    public void Golgari_Brownscale_gains_life_back_from_the_graveyard(string how, string hand, int life, int buried)
    {
        var game = Start(new Do(yes: how != "not dredged"));
        var it = how == "bounced" ? Play(game, "Golgari Brownscale", "{1}{G}{G}") : Grave(game, "Golgari Brownscale");
        if (how == "bounced") Assert.Equal("2/3", PT(game, it));
        if (how.EndsWith("dredged")) Draws(game, 1);
        else game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((hand, life, buried), (HandOf(game), Life(game), Buried(game)));
    }

    [Theory]
    [InlineData(true, "7/7", 24)]
    [InlineData(false, "3/3", 20)]
    public void Marrow_Chomper_gains_two_life_for_each_creature_devoured(bool eats, string size, int life)
    {
        var game = Start(new Do("Tok|Mine", few: !eats, yes: eats));
        Token(game);
        Mine(game);
        Stone(game);
        if (!eats) Say(game, "", "");
        var it = Play(game, "Marrow Chomper", "{3}{B}{G}");
        Assert.Equal((size, life, eats ? "Marrow Chomper,Stone" : "Marrow Chomper,Mine,Stone,Tok"), (PT(game, it), Life(game), Board(game)));
    }

    [Fact]
    public void MACH_1_Swooping_Scoundrel_surveils_once_a_turn_as_it_enters_or_you_gain_life()
    {
        var game = Start();
        var it = Play(game, "MACH-1, Swooping Scoundrel", "{1}{B}");
        Assert.Equal(("1/3 Flying", "1"), (Is(game, it), Scried(game, surveil: true)));
        Gain(game, 1);
        Assert.Equal("1", Scried(game, surveil: true));
        Turn(game, P1);
        Gain(game, 1, P1);
        Assert.Equal("1", Scried(game, surveil: true));
        Gain(game, 1);
        Gain(game, 1);
        Assert.Equal("1,1", Scried(game, surveil: true));
    }

    [Fact]
    public void Homicide_Investigator_finds_one_clue_a_turn_for_your_dead()
    {
        var game = Start();
        var (mine, other) = (Mine(game, 1, 1), Mine(game, 1, 1, "Other"));
        var it = Play(game, "Homicide Investigator", "{1}{B}");
        Assert.Equal("2/2", PT(game, it));
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        Assert.Equal("", Made(game));
        game.DestroyTogether([mine, other]);
        Settle(game);
        Assert.Equal("Colorless Artifact Clue", Made(game));
        Dies(game, Mine(game));
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(2, "", true)]
    [InlineData(3, "later this turn", true)]
    [InlineData(3, "next turn", false)]
    public void Initiate_of_Blood_flips_as_its_victim_dies_this_turn(int toughness, string dies, bool flips)
    {
        var game = Start(new Do("Foe"));
        var (foe, whole) = (Foe(game, 1, toughness), Foe(game, name: "Whole"));
        var it = Play(game, "Initiate of Blood // Goka the Unjust", "{3}{R}");
        Assert.Equal("2/2 Red Creature Ogre Shaman", Looks(game, it));
        Assert.False(Offered(game, it));
        Hit(game, it, foe, 1);
        Hit(game, it, it, 1);
        Pay(game, it, "{T}");
        Assert.Equal("Foe,Initiate of Blood // Goka the Unjust", Offer(game));
        Assert.Equal(toughness == 2 ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
        if (dies != "") Assert.Equal((2, "2/2"), (Damage(game, foe), PT(game, it)));
        if (dies == "next turn") Turn(game, P0);
        if (dies != "") Dies(game, foe);
        Assert.Equal(flips ? "4/4 Red Creature Ogre Shaman Legendary" : "2/2 Red Creature Ogre Shaman ", $"{Looks(game, it)} {string.Join(",", Now(game, it).Supertypes)}");
        if (!flips) return;
        game.Emit(new Untapped(it));
        Hit(game, it, whole, 0);
        var big = Foe(game, 9, 9);
        Hit(game, it, big, 1);
        Pay(game, it, "{T}");
        Assert.Equal((5, 0), (Damage(game, big), Damage(game, whole)));
    }

    [Theory]
    [InlineData(0, "1 1,1 1 1/1")]
    [InlineData(1, "2 2,2 1 2/2")]
    [InlineData(2, "3 3,3 1 3/3")]
    public void Brad_Boimler_Eager_Ensign_tapped_adds_one_of_each_kind_of_counter(int taps, string counters)
    {
        var game = Start(new Do("Mine|Other"), new Do("Foe"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Brad Boimler, Eager Ensign", "{1}{W}");
        Assert.Equal("2/2 Lifelink", Is(game, it));
        for (var i = 0; i < taps; i++) { game.Emit(new Untapped(it)); Tire(game, it); Settle(game); }
        string Count(string kind, ObjectId id) => $"{Counters(game, id, kind)}";
        As(game, "Battlegrowth", "{G}");
        var first = Count("+1/+1", mine);
        game.MoveToZone(mine, Zone.Exile);
        As(game, "Unexpected Fangs", "{1}{B}");
        As(game, "Battlegrowth", "{G}", by: P1);
        var servant = As(game, "Servant of the Scale", "{G}");
        Assert.Equal(counters, $"{first} {Count("+1/+1", other)},{Count("lifelink", other)} {Count("+1/+1", foe)} {PT(game, servant)}");
        Turn(game, P0);
        var late = Mine(game);
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(1, Counters(game, late));
    }

    [Fact]
    public void Moon_Girl_and_Devil_Dinosaur_grow_with_your_second_card()
    {
        var game = Start();
        var it = Play(game, "Moon Girl and Devil Dinosaur", "{1}{G}{U}");
        Count(game, it, "+1/+1", 1);
        Draws(game, 3, P1);
        Draws(game, 1);
        Assert.Equal("3/3", Is(game, it));
        Draws(game, 1);
        Assert.Equal("7/7 Trample", Is(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, it));
        Draws(game, 2);
        Assert.Equal("7/7 Trample", Is(game, it));
    }

    [Fact]
    public void Moon_Girl_and_Devil_Dinosaur_draw_for_the_first_artifact_of_a_turn()
    {
        var game = Start();
        var it = Play(game, "Moon Girl and Devil Dinosaur", "{1}{G}{U}");
        Assert.Equal("2/2", Is(game, it));
        Come(game, Thing("Stone", "{2}", "Artifact"), P1);
        Come(game, Bear);
        Assert.Equal(0, Hand(game));
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Narci_Fable_Singer_drains_as_a_saga_ends()
    {
        var game = Start();
        var it = Play(game, "Narci, Fable Singer", "{1}{W}{B}{G}");
        Assert.Equal("3/3 Lifelink", Is(game, it));
        Sacrifices(game, Stone(game));
        Sacrifices(game, Charm(game, P1), P1);
        Assert.Equal(0, Hand(game));
        Sacrifices(game, Charm(game));
        Assert.Equal(1, Hand(game));
        var (saga, theirs) = (As(game, "History of Benalia", "{1}{W}{W}"), Enter(game, "History of Benalia", P1));
        Count(game, saga, "lore", 1);
        Count(game, theirs, "lore", 2);
        Assert.Equal(("20:20", 2, 1), (Lives(game), Tokens(game).Count, Hand(game)));
        Count(game, saga, "lore", 1);
        Assert.Equal(("23:17", Zone.Graveyard, 2), (Lives(game), In(game, saga), Hand(game)));
    }

    [Fact]
    public void Bishop_of_Binding_lends_vampires_the_power_of_its_prisoner()
    {
        var game = Start(new Do("Foe|Bishop of Binding"));
        var foe = Foe(game, 4, 3);
        Foe(game, name: "Bat", type: "Vampire");
        Mine(game);
        var it = Play(game, "Bishop of Binding", "{3}{W}");
        Assert.Equal((Zone.Exile, "1/1"), (In(game, foe), PT(game, it)));
        Declare(game, it);
        Assert.Equal(("5/5", "Bat,Bishop of Binding"), (PT(game, it), Offer(game)));
        Turn(game, P0);
        Assert.Equal("1/1", PT(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Bishop_of_Binding_without_a_prisoner_lends_nothing()
    {
        var game = Start();
        var it = Enter(game, "Bishop of Binding");
        Fight(game, [it]);
        Assert.Equal(("1/1", 19), (PT(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, false, 2)]
    [InlineData(1, false, 3)]
    [InlineData(1, true, 0)]
    public void Rampant_Rejuvenator_leaves_as_many_lands_as_its_power(int more, bool few, int lands)
    {
        var game = Start(new Do(few: few));
        Top(game, "Savannah");
        var it = Play(game, "Rampant Rejuvenator", "{3}{G}");
        Assert.Equal(("2/2", 2), (PT(game, it), Counters(game, it)));
        if (more > 0) Count(game, it, "+1/+1", more);
        if (few) Say(game, "", "");
        Dies(game, it);
        Assert.Equal((lands, 0, true), (On(game, "Forest"), On(game, "Savannah"), Shuffled(game)));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Tapped);
    }

    [Theory]
    [InlineData("Mine", "5/5", "2/2")]
    [InlineData("Vecna", "2/2", "5/5")]
    public void Hand_of_Vecna_strengthens_its_bearer_or_Vecna_by_your_hand(string wants, string mine, string vecna)
    {
        var game = Start(new Do(wants));
        var (one, other) = (Mine(game), Foe(game, name: "Vecna"));
        var it = Play(game, "Hand of Vecna", "{3}");
        for (var i = 0; i < 3; i++) Junk(game);
        Say(game, "equip", "Mine");
        Pay(game, it, "");
        Assert.Equal((one, 17), (On(game, it), Life(game)));
        Give(game, other, P0);
        Go(game, Step.BeginCombat);
        Discards(game, P0);
        Assert.Equal((mine, vecna), (PT(game, one), PT(game, other)));
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal(("2/2", "2/2"), (PT(game, one), PT(game, other)));
    }

    [Fact]
    public void Hand_of_Vecna_is_equipped_for_life_or_two_mana()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Enter(game, "Hand of Vecna");
        Pay(game, it, "");
        Assert.Equal((mine, 20), (On(game, it), Life(game)));
        for (var i = 0; i < 4; i++) Junk(game);
        Gain(game, -17);
        Assert.False(Offered(game, it, "{1}"));
        Say(game, "", "Other");
        Pay(game, it, "{2}", "{2}");
        Assert.Equal((other, 3), (On(game, it), Life(game)));
    }

    [Fact]
    public void Dreadhound_drains_for_the_dead_and_for_creatures_milled()
    {
        var game = Start(new Do("P1"));
        Deck(game, "Ox:1 Rune:1:Instant Elk:1");
        var it = Play(game, "Dreadhound", "{4}{B}{B}");
        Assert.Equal(("6/6", "20:18", 3), (PT(game, it), Lives(game), Buried(game)));
        Dies(game, Foe(game));
        Dies(game, Token(game));
        Assert.Equal("20:16", Lives(game));
        Discards(game, P0, Held(game, Bear));
        Dies(game, Stone(game));
        game.MoveToZone(Mine(game), Zone.Exile);
        Assert.Equal("20:16", Lives(game));
        Deck(game, "Ox:1 Rune:1:Instant Rune:1:Instant Rune:1:Instant Rune:1:Instant", P1);
        As(game, "Tome Scour", "{U}");
        Assert.Equal(("20:15", 6), (Lives(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("P1", 0, "0:1")]
    [InlineData("P1", 2, "0:3")]
    [InlineData("P0", 0, "1:0")]
    [InlineData("", 0, "0:0")]
    public void Veteran_Ice_Climber_mills_by_its_power(string wants, int grown, string milled)
    {
        var game = Start(new Do(wants, few: wants == ""));
        var foe = Foe(game);
        var it = Play(game, "Veteran Ice Climber", "{1}{U}");
        if (grown > 0) Count(game, it, "+1/+1", grown);
        if (wants == "") Say(game, "", "");
        Declare(game, it);
        Assert.Equal((milled, false, "", $"{1 + grown}/{3 + grown}"), ($"{Buried(game)}:{Buried(game, P1)}", Tapped(game, it), Blocks(game, (foe, it)), PT(game, it)));
    }

    [Fact]
    public void Deepmuck_Desperado_mills_three_for_the_first_crime_of_a_turn()
    {
        var game = Start(new Do("P0|P1"), new Do("P0"));
        Assert.Equal("2/4", PT(game, Play(game, "Deepmuck Desperado", "{2}{U}")));
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((0, 1), (Buried(game) - 1, Buried(game, P1)));
        Say(game, "", "P1");
        As(game, "Shock", "{R}");
        Assert.Equal(4, Buried(game, P1));
        As(game, "Shock", "{R}");
        Assert.Equal(4, Buried(game, P1));
        Turn(game, P1);
        Foe(game);
        Say(game, "", "Foe");
        As(game, "Shock", "{R}");
        Assert.Equal((8, 4), (Buried(game, P1), Buried(game)));
    }

    [Theory]
    [InlineData(Step.Main1, 3)]
    [InlineData(Step.Main2, 3)]
    [InlineData(Step.Main1, 0)]
    public void Carpet_of_Flowers_adds_mana_once_a_turn_for_their_islands(Step taken, int islands)
    {
        var game = Start();
        for (var i = 0; i < islands; i++) Put(game, "Island", P1);
        Put(game, "Forest", P1);
        Put(game, "Island");
        Play(game, "Carpet of Flowers", "{G}");
        Of(game).Says = (state, x) => x is YesNo ? new DecisionResponse(Yes: state.Step == taken || state.Step == Step.Main2) : null;
        string Made(Step step)
        {
            var from = game.Log.Count;
            Go(game, step);
            var made = game.Log.Skip(from).OfType<ManaAdded>().Where(x => x.Player == P0 && x.Amount > 0).ToList();
            return $"{made.Sum(x => x.Amount)} {made.Select(x => x.Color).Distinct().Count()}";
        }
        var all = islands == 0 ? "0 0" : "3 1";
        foreach (var turn in new[] { 1, 2 })
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((taken == Step.Main1 ? all : "0 0", "0 0", taken == Step.Main2 ? all : "0 0"), (Made(Step.Main1), Made(Step.BeginCombat), Made(Step.Main2)));
        }
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0 0", Made(Step.Main1));
    }

    [Theory]
    [InlineData(true, "5/4", "2/2")]
    [InlineData(false, "2/2", "5/4")]
    public void Heros_Blade_flies_to_a_legend_of_yours(bool yes, string legend, string bearer)
    {
        var game = Start(new Do("Bearer", yes: yes));
        var it = Play(game, "Hero's Blade", "{2}");
        var one = Come(game, Body("Bearer"));
        Come(game, Legend("Theirs", "{1}"), P1);
        Assert.Null(On(game, it));
        Say(game, "target", "Bearer");
        Pay(game, it, "{4}");
        Assert.Equal("5/4", PT(game, one));
        var hero = Come(game, Legend("Hero", "{1}"));
        Assert.Equal((legend, bearer), (PT(game, hero), PT(game, one)));
    }

    [Theory]
    [InlineData(true, "1/4 Red Creature Dragon")]
    [InlineData(false, "1/4 Blue Creature Octopus Rogue")]
    public void Cephalid_Facetaker_takes_a_face_for_a_turn(bool yes, string looks)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 5, 5, type: "Dragon", cost: "{4}{R}", keywords: "Trample");
        Mine(game);
        var it = Play(game, "Cephalid Facetaker", "{2}{U}");
        Go(game, Step.BeginCombat);
        Assert.Equal((looks, yes, "Foe,Mine"), (Looks(game, it), Has(game, it, "Trample"), Offer(game)));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P1);
        Assert.Equal("1/4 Blue Creature Octopus Rogue", Looks(game, it));
        Go(game, Step.BeginCombat);
        Assert.Equal("1/4 Blue Creature Octopus Rogue", Looks(game, it));
    }

    [Theory]
    [InlineData(true, "5/5 Red Creature Dragon Flying")]
    [InlineData(false, "2/4 Blue Red Creature Human Shaman ")]
    public void Sarkhan_Soul_Aflame_becomes_the_dragon_that_enters(bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Sarkhan, Soul Aflame", "{1}{U}{R}");
        string Now() => $"{Looks(game, it)} {All(game, it, "Flying")}";
        Come(game, Body("Theirs", type: "Dragon"), P1);
        Assert.Equal("2/4 Blue Red Creature Human Shaman ", Now());
        var (dragon, giant) = (Held(game, "Shivan Dragon"), Held(game, Body("Giant", cost: "{1}{R}")));
        Assert.Equal((false, false), (For(game, dragon, "{2}{R}{R}"), For(game, giant, "{R}")));
        As(game, dragon, "{3}{R}{R}");
        Assert.Equal((looks, yes, "Legendary"), (Now(), Offered(game, it, "{R}"), string.Join(",", CardPlay.Now(game, it).Supertypes)));
        Assert.Equal("Sarkhan, Soul Aflame", Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name);
        Turn(game, P1);
        Assert.Equal("2/4 Blue Red Creature Human Shaman ", Now());
        var queen = Come(game, Body("Queen", 7, 7, "Dragon") with { Supertypes = ["Legendary"] });
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, yes ? "7/7" : "2/4"), (In(game, queen), In(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(true, "W", "Plains")]
    [InlineData(false, "GW", "Forest Plains")]
    public void Graceful_Antelope_makes_a_land_a_plains_while_it_stays(bool yes, string mana, string types)
    {
        var game = Start(new Do("Savannah", yes: yes));
        var (land, foe) = (Put(game, "Savannah", P1), Foe(game));
        var it = Play(game, "Graceful Antelope", "{2}{W}{W}");
        Assert.Equal("1/4", PT(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((mana, $"Colorless Land {types}"), (TapsFor(game, land), Looks(game, land)));
        Turn(game, P1);
        Assert.Equal(mana, TapsFor(game, land));
        Dies(game, it);
        Assert.Equal("GW", TapsFor(game, land));
    }

    [Theory]
    [InlineData(true, "Battlefield", 15)]
    [InlineData(false, "Hand", 18)]
    public void Preeminent_Captain_brings_a_soldier_into_the_attack(bool yes, string after, int life)
    {
        var game = Start(new Do("Squire", yes: yes, few: !yes));
        if (!yes) Say(game, "", "");
        var (squire, bear) = (Held(game, Body("Squire", 3, 3, "Soldier")), Held(game, Bear));
        Held(game, Body("Page", 3, 3, "Soldier"));
        Held(game, Of("Badge", "Instant", "Soldier"));
        var it = Play(game, "Preeminent Captain", "{2}{W}");
        Assert.Equal("2/2 FirstStrike", Is(game, it));
        Declare(game, it);
        Assert.Equal((after, yes), (Zones(game, squire), Tapped(game, squire)));
        if (Offer(game) is { } offered) Assert.Equal("Page,Squire", offered);
        Blocks(game);
        Strike(game);
        Assert.Equal((life, Zone.Hand), (Life(game, P1), In(game, bear)));
    }

    [Theory]
    [InlineData("Forest", true, 0, "Island")]
    [InlineData("Forest", false, 0, "")]
    [InlineData("Ox:1", true, 1, "")]
    public void Nicanzil_Current_Conductor_follows_explorers_to_land_or_growth(string top, bool yes, int counters, string land)
    {
        var game = Start(new Do("Island", yes: yes, few: !yes));
        if (!yes) Say(game, "", "");
        Held(game, "Island");
        var it = Play(game, "Nicanzil, Current Conductor", "{G}{U}");
        Assert.Equal("2/3", PT(game, it));
        Deck(game, top, P1);
        Enter(game, "Merfolk Branchwalker", P1);
        Assert.Equal((0, 1), (Counters(game, it), Hand(game)));
        Deck(game, top);
        var scout = As(game, "Merfolk Branchwalker", "{1}{G}");
        Assert.Equal((counters, counters), (Counters(game, it), Counters(game, scout)));
        var lands = game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).ToList();
        Assert.Equal((land, true), (string.Join(",", lands.Select(x => x.Card.Name)), lands.All(x => x.Tapped)));
    }

    [Theory]
    [InlineData(3, 0, true, false, "Rune")]
    [InlineData(3, 0, false, false, "Forest")]
    [InlineData(2, 2, true, true, "Forest")]
    public void Mystic_Sanctuary_among_three_islands_puts_a_spell_back_on_top(int mine, int theirs, bool yes, bool tapped, string top)
    {
        var game = Start(new Do("Rune", yes: yes));
        for (var i = 0; i < mine; i++) Put(game, "Island");
        for (var i = 0; i < theirs; i++) Put(game, "Island", P1);
        foreach (var (name, type) in new[] { ("Rune", "Instant"), ("Song", "Sorcery"), ("Stone", "Artifact") }) Grave(game, Thing(name, "{1}", type));
        Grave(game, Trick(name: "Theirs"), P1);
        var it = PlayLand(game, "Mystic Sanctuary");
        Assert.Equal((tapped, top, tapped ? null : "Rune,Song"), (Tapped(game, it), Topmost(game), Offer(game)));
        Assert.Equal(("U", "Colorless Land Island"), (TapsFor(game, it), Looks(game, it)));
    }

    [Fact]
    public void Shapeshifter_is_as_strong_as_the_number_last_chosen()
    {
        var game = Start(new Do(number: 5));
        var it = Play(game, "Shapeshifter", "{6}");
        Assert.Equal("5/2 Colorless Artifact Creature Shapeshifter", Looks(game, it));
        Say(game, "", "1");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("5/2", PT(game, it));
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("5/2", PT(game, it));
        Of(game).Says = (_, x) => x is YesNo ? new DecisionResponse(Yes: true) : x is ChooseNumber n ? new DecisionResponse(Number: n.Min) : null;
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("0/7", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Of(game).Says = (_, x) => x is YesNo ? new DecisionResponse(Yes: true) : x is ChooseNumber n ? new DecisionResponse(Number: n.Max) : null;
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("8/1", PT(game, it));
        Turn(game, P0);
        Count(game, it, "+1/+1", -1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Glava_Five_Advents_Mage_makes_x_five_for_one_permanent_spell_or_ability_a_turn()
    {
        var game = Start();
        Assert.Equal("5/5", PT(game, Play(game, "Glava, Five-Advents Mage", "{5}{G}{G}")));
        Say(game, "", "P1");
        As(game, "Blaze", "{1}{R}");
        Assert.Equal(19, Life(game, P1));
        Say(game, "", "no");
        var hunter = Enter(game, "Vitality Hunter");
        Assert.Equal("1/1", PT(game, As(game, "Vrestin, Menoptra Leader", "{1}{G}{G}{W}")));
        Say(game, "", "yes");
        Dies(game, Id(game, "Vrestin, Menoptra Leader"));
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        var it = As(game, "Vrestin, Menoptra Leader", "{G}{G}{W}");
        Assert.Equal(("5/5", 5), (PT(game, it), Tokens(game).Count));
        Dies(game, it);
        Assert.Equal("1/1", PT(game, As(game, "Vrestin, Menoptra Leader", "{1}{G}{G}{W}")));
        Turn(game, P0);
        Pay(game, hunter, "{1}{W}{W}", x: true);
        Assert.Equal(5, Counters(game, hunter));
    }

    [Theory]
    [InlineData(true, 1, 3)]
    [InlineData(false, 0, 0)]
    public void Fathom_Mage_draws_for_each_counter_put_on_it(bool yes, int first, int second)
    {
        var game = Start(new Do("Fathom Mage", yes: yes));
        var it = Play(game, "Fathom Mage", "{2}{G}{U}");
        As(game, Bear, "{1}{G}");
        Assert.Equal(("2/2", first), (PT(game, it), Hand(game)));
        As(game, Bear, "{1}{G}");
        Come(game, Body("Huge", 9, 9), P1);
        Assert.Equal(("2/2", first), (PT(game, it), Hand(game)));
        As(game, "Dragonscale Boon", "{3}{G}");
        Assert.Equal(("4/4", second), (PT(game, it), Hand(game)));
        Count(game, Mine(game), "+1/+1", 1);
        Assert.Equal(second, Hand(game));
    }

    [Theory]
    [InlineData("", "Exile,Exile,Exile,Battlefield", "Hand,Hand,Hand,Battlefield")]
    [InlineData("declined", "Battlefield,Graveyard,Battlefield,Battlefield", "Battlefield,Graveyard,Battlefield,Battlefield")]
    [InlineData("four wanted", "Exile,Graveyard,Exile,Exile", "Hand,Graveyard,Hand,Hand")]
    [InlineData("gone in response", "Exile,Exile,Exile,Battlefield", "Exile,Exile,Exile,Battlefield")]
    public void Angel_of_Serenity_takes_three_away_and_gives_them_back_to_their_owners_hands(string what, string held, string after)
    {
        var game = Start(new Do(what == "four wanted" ? "Foe|Dead|Mine|Other" : "Foe|Dead|Mine", yes: what != "declined"));
        ObjectId[] all = [Foe(game), Grave(game, Body("Dead"), P1), Mine(game), Foe(game, name: "Other")];
        Grave(game, Trick());
        var it = Play(game, "Angel of Serenity", "{4}{W}{W}{W}", settle: false);
        ResolveTop(game);
        Assert.Equal("5/6 Flying", Is(game, it));
        Before(game, () => { if (what == "gone in response") Dies(game, it); });
        Assert.Equal(what == "four wanted" ? "Foe,Mine,Other" : "Dead,Foe,Mine,Other", string.Join(",", Of(game).Offers.SelectMany(x => x.Names.Split(',')).Distinct().Order()));
        Assert.Equal(held, Zones(game, all));
        if (what != "gone in response") Dies(game, it);
        Assert.Equal(after, Zones(game, all));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Curse_of_Misfortunes_brings_a_curse_of_another_name_each_upkeep(bool yes, int curses)
    {
        var game = Start(new Do("P1|Curse of the Pierced Heart", yes: yes));
        foreach (var name in new[] { "Curse of Misfortunes", "Curse of the Pierced Heart", "Curse of the Pierced Heart" }) Top(game, name);
        var it = Play(game, "Curse of Misfortunes", "{4}{B}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((curses, 1, curses), (On(game, "Curse of the Pierced Heart"), On(game, "Curse of Misfortunes"), game.State.Battlefield.Count(x => x.Id != it && x.AttachedToPlayer == P1)));
        }
        Assert.Equal(yes, Shuffled(game));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "Elk")]
    public void Conduit_of_Ruin_finds_a_colorless_giant_and_cheapens_the_first_creature_of_a_turn(bool yes, string top)
    {
        var game = Start(new Do(yes: yes));
        Top(game, Creature("Ox", cost: "{7}"));
        Top(game, Thing("Engine", "{8}", "Artifact"));
        Top(game, Creature("Yak", cost: "{7}{G}"));
        Top(game, Creature("Elk", cost: "{6}"));
        var it = Play(game, "Conduit of Ruin", "{6}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, top), (In(game, it), Topmost(game)));
        Settle(game);
        Assert.Equal("5/5", PT(game, it));
        var (bear, trick, theirs) = (Held(game, Creature("Cub", cost: "{3}{G}")), Held(game, Trick("{2}", "Instant")), Held(game, Creature("Cub", cost: "{3}{G}"), P1));
        Assert.False(For(game, bear, "{1}{G}"));
        Turn(game, P0);
        Assert.Equal((false, true, false), (For(game, bear, "{G}"), For(game, bear, "{1}{G}"), For(game, trick, "{1}")));
        As(game, bear, "{1}{G}");
        Assert.False(For(game, Held(game, Creature("Cub", cost: "{3}{G}")), "{2}{G}"));
        Turn(game, P1);
        Assert.False(For(game, theirs, "{2}{G}", by: P1));
    }

    [Fact]
    public void Donal_Herald_of_Wings_adds_a_little_spirit_to_one_flyer_a_turn()
    {
        var game = Start();
        Assert.Equal("3/3", PT(game, Play(game, "Donal, Herald of Wings", "{2}{U}{U}")));
        As(game, Body("Walkingbird"), "{1}{G}");
        As(game, Legend("Queen", "{1}") with { Keywords = ["Flying"] }, "{1}");
        Turn(game, P1);
        As(game, "Wind Drake", "{2}{U}", by: P1);
        Turn(game, P0);
        Assert.Equal("", Made(game));
        Say(game, "", "no");
        As(game, "Wind Drake", "{2}{U}");
        Assert.Equal("", Made(game));
        Say(game, "", "yes");
        As(game, "Wind Drake", "{2}{U}");
        Assert.Equal(("1/1 Blue Creature Drake Spirit", 3), (Made(game), On(game, "Wind Drake")));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        As(game, "Wind Drake", "{2}{U}");
        Assert.Single(Tokens(game));
        Turn(game, P0);
        As(game, "Wind Drake", "{2}{U}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("declined", false)]
    [InlineData("Exile", false)]
    [InlineData("Hand", false)]
    [InlineData("Graveyard", false)]
    public void Hedron_Alignment_wins_with_itself_in_four_places(string without, bool wins)
    {
        var game = Start(new Do(yes: without != "declined"));
        var it = Play(game, "Hedron Alignment", "{2}{U}");
        foreach (var zone in new[] { Zone.Exile, Zone.Hand, Zone.Graveyard })
            Put(game, "Hedron Alignment", without == $"{zone}" ? P1 : P0, zone);
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((wins, wins ? P0 : null), (game.State.Over, game.State.Winner));
        if (wins) return;
        Pay(game, it, "{1}{U}");
        Assert.Equal("1", Scried(game));
        Assert.False(For(game, Held(game, "Naturalize", P1), "{1}{G}", by: P1));
    }

    [Theory]
    [InlineData("Rune", true, 1, "Exile")]
    [InlineData("Rune", false, 0, "Hand")]
    [InlineData("Forest", true, 1, "Graveyard")]
    public void Conspiracy_Theorist_trades_a_card_as_it_attacks_and_casts_what_was_discarded(string name, bool yes, int drawn, string after)
    {
        var game = Start(new Do(yes: yes));
        var card = Held(game, name == "Rune" ? Trick("{1}", "Instant", "Rune") : Named(name));
        var mountain = Put(game, "Mountain");
        Tire(game, mountain);
        var it = Play(game, "Conspiracy Theorist", "{1}{R}");
        game.Emit(new Untapped(mountain));
        Declare(game, it);
        Assert.Equal((after, drawn, yes), (Zones(game, card), Hand(game) - (yes ? 0 : 1), Tapped(game, mountain)));
        if (after != "Exile") return;
        Assert.True(For(game, card, "{1}"));
        Turn(game, P0);
        Assert.False(For(game, card, "{1}"));
        game.MoveToZone(card, Zone.Hand);
        Discards(game, P0, card);
        As(game, card, "{1}");
        Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Fact]
    public void Conspiracy_Theorist_takes_one_of_several_cards_discarded_together()
    {
        var game = Start(second: new Do("P0"));
        Enter(game, "Conspiracy Theorist");
        Junk(game);
        Junk(game, name: "Other");
        Turn(game, P1);
        Discards(game, P1);
        As(game, "Mind Rot", "{2}{B}", by: P1);
        Assert.Equal((1, 1, 0), (game.P0().Exile.Count, Buried(game), game.State.Player(P1).Exile.Count));
    }

    [Theory]
    [InlineData("Warbreak Trumpeter", true)]
    [InlineData("Warbreak Trumpeter", false)]
    [InlineData("Master of the Veil", true)]
    public void Master_of_the_Veil_turned_up_veils_a_creature_with_morph(string wants, bool yes)
    {
        var game = Start(new Do(wants, yes: yes));
        var foe = Put(game, "Warbreak Trumpeter", P1);
        Foe(game);
        var it = Way(game, "Master of the Veil", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        TurnUp(game, it, "{2}{U}");
        Assert.Equal("Master of the Veil,Warbreak Trumpeter", Offer(game));
        var aim = wants == "Warbreak Trumpeter" ? foe : it;
        Assert.Equal((yes, yes ? "2/2 Colorless Creature" : "1/1 Red Creature Goblin", wants == "Master of the Veil" ? "1/1" : "2/3"), (game.State.Object(aim).FaceDown, Looks(game, aim), PT(game, wants == "Master of the Veil" ? foe : it)));
        Assert.Equal("2/3", PT(game, Play(game, "Master of the Veil", "{2}{U}{U}")));
    }

    [Theory]
    [InlineData("{3}{B}", "Graveyard")]
    [InlineData("{2}{B}{R}", "Battlefield")]
    public void Crypt_Champion_raises_a_small_creature_for_each_player_and_wants_red(string mana, string after)
    {
        var game = Start(new Do("Small"), new Do("Theirs"));
        foreach (var (name, cost) in new[] { ("Small", "{2}{G}"), ("Less", "{G}"), ("Big", "{3}{G}") }) Grave(game, Body(name, cost: cost));
        foreach (var name in new[] { "Theirs", "Other" }) Grave(game, Body(name), P1);
        var it = As(game, "Crypt Champion", mana);
        Assert.Equal((after, after == "Battlefield" ? "Crypt Champion,Small" : "Small", "Theirs"), (Zones(game, it), Board(game), Board(game, P1)));
        Assert.Equal(("Less,Small", "Other,Theirs"), (Offer(game), Offer(game, who: P1)));
        if (after == "Battlefield") Assert.Equal("2/2 DoubleStrike", Is(game, it));
    }

    [Theory]
    [InlineData("Mine", "Mine,Ordruun Mentor", "3/3", "3/2")]
    [InlineData("Ordruun Mentor", "Mine,Ordruun Mentor", "3/3", "3/2")]
    public void Ordruun_Mentor_teaches_and_hastens_a_blow_against_the_player(string wants, string offered, string mine, string size)
    {
        var game = Start(new Do(wants));
        var (pupil, lone) = (Mine(game), Mine(game, 9, 9, "Lone"));
        var walker = Walker(game, 20, P1);
        var it = As(game, "Ordruun Mentor", "{2}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Against(game, P0, (it, TargetRef.Of(P1)), (pupil, TargetRef.Of(P1)), (lone, TargetRef.Of(walker)));
        Declare(game);
        Assert.Equal((mine, size), (PT(game, pupil), PT(game, it)));
        Assert.Contains(offered, Of(game).Offers.Select(x => x.Names));
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Lone"));
        Assert.Equal((wants == "Mine", wants != "Mine", false), (Has(game, pupil, "FirstStrike"), Has(game, it, "FirstStrike"), Has(game, lone, "FirstStrike")));
        Turn(game, P0);
        Assert.False(Has(game, it, "FirstStrike") || Has(game, pupil, "FirstStrike"));
        Against(game, P0, (lone, TargetRef.Of(walker)));
        Declare(game);
        Assert.False(Has(game, lone, "FirstStrike"));
    }

    [Theory]
    [InlineData(false, "3/3", "20:14")]
    [InlineData(true, "3/3 DoubleStrike,Trample", "20:14")]
    public void Okoye_Mighty_and_Adored_arms_a_creature_against_the_monarch(bool crowned, string looks, string lives)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Assert.Equal("3/3", PT(game, Play(game, "Okoye, Mighty and Adored", "{2}{G}{W}")));
        Assert.Equal(P0, game.State.Monarch);
        if (crowned) game.Emit(new BecameMonarch(P1));
        var attackers = crowned ? new[] { mine } : [mine, Id(game, "Okoye, Mighty and Adored")];
        Combat(game, Step.BeginCombat, attackers);
        Assert.Equal(("3/3", "2/2"), (Is(game, mine), Is(game, other)));
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.Equal(looks, Is(game, mine));
        Blocks(game);
        Strike(game);
        Assert.Equal(lives, Lives(game));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("{2}", 2)]
    public void Lionheart_Glimmer_lifts_all_your_creatures_as_you_attack_and_is_warded(string extra, int damage)
    {
        var game = Start(second: new Do("Lionheart Glimmer"));
        var (mine, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        var it = Play(game, "Lionheart Glimmer", "{3}{W}{W}");
        Declare(game, mine);
        Assert.Equal("3/6 3/3 3/3 2/2", PTs(game, it, mine, idle, foe));
        As(game, Held(game, "Shock", P1), "{R}" + extra, by: P1, left: extra == "" ? 0 : 2);
        Assert.Equal(damage, Damage(game, it));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("2/5 2/2 2/2 2/2", PTs(game, it, mine, idle, foe));
    }

    [Fact]
    public void Bane_of_the_Living_turned_up_shrinks_all_creatures_by_x()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 4, 4));
        var it = Way(game, "Bane of the Living", "{3}", "face down");
        TurnUp(game, it, "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, "2/2 2/1"), (In(game, mine), PTs(game, foe, it)));
        Turn(game, P0);
        Assert.Equal("4/4 4/3", PTs(game, foe, it));
        Assert.Equal("4/3", PT(game, Play(game, "Bane of the Living", "{2}{B}{B}")));
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("they attack you", "0/2 2/2")]
    [InlineData("they attack your planeswalker", "2/2 4/2")]
    [InlineData("they attack both", "0/2 2/2")]
    public void Mirkwood_Trapper_weakens_who_attacks_you_and_has_others_strengthen(string how, string sizes)
    {
        var game = Start(new Do("Foe"), new Do("Other"));
        var (foe, other, walker) = (Foe(game), Foe(game, name: "Other"), Walker(game, 9));
        Assert.Equal("1/4", PT(game, Play(game, "Mirkwood Trapper", "{1}{G}{U}")));
        Turn(game, P1);
        var (you, it) = (TargetRef.Of(P0), TargetRef.Of(walker));
        Against(game, P1, (foe, how.EndsWith("walker") ? it : you), (other, how.EndsWith("you") ? you : it));
        Declare(game);
        Assert.Equal(sizes, PTs(game, foe, other));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, foe, other));
    }

    [Fact]
    public void Mirkwood_Trapper_strengthens_an_attacker_of_yours()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, idle) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Idle"));
        Enter(game, "Mirkwood Trapper");
        Declare(game, mine, other);
        Assert.Equal(("4/2 2/2 2/2", "Mine,Other"), (PTs(game, mine, other, idle), Offer(game)));
    }

    [Fact]
    public void Szarel_Genesis_Shepherd_grows_another_for_what_you_sacrifice_in_your_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, land) = (Mine(game), Foe(game), Grave(game, "Forest"));
        var it = Play(game, "Szarel, Genesis Shepherd", "{2}{B}{R}{G}");
        Assert.Equal("2/5 Flying", Is(game, it));
        Land(game, land);
        Assert.Equal(Zone.Battlefield, In(game, land));
        Sacrifices(game, Token(game));
        Sacrifices(game, Foe(game, name: "Other"), P1);
        Dies(game, Stone(game));
        Assert.Equal(0, Counters(game, mine));
        Count(game, it, "+1/+1", 1);
        Sacrifices(game, land);
        Assert.Equal((3, "Foe,Mine"), (Counters(game, mine), Offer(game)));
        Turn(game, P1);
        Sacrifices(game, Stone(game));
        Turn(game, P0);
        Sacrifices(game, it);
        Assert.Equal((3, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Mine", "1,-,1,0")]
    [InlineData("", "0,0,0,0")]
    public void Colonel_Autumn_grows_your_creatures_for_each_exploited_one(string wants, string counters)
    {
        var game = Start(new Do(wants, yes: wants != "", few: wants == ""));
        if (wants == "") Say(game, "", "");
        ObjectId[] all = [Mine(game, name: "Other"), Mine(game), default, Foe(game)];
        all[2] = Play(game, "Colonel Autumn", "{1}{W}{B}");
        string Now() => string.Join(",", all.Select(x => In(game, x) == Zone.Battlefield ? $"{Counters(game, x)}" : "-"));
        Assert.Equal((counters, true), (Now(), Has(game, all[2], "Lifelink")));
        if (wants == "") return;
        Mine(game);
        As(game, Body("Plain"), "{1}{G}");
        Assert.Equal(counters, Now());
        As(game, Legend("Hero", "{1}"), "{1}");
        Assert.Equal("2,-,2,0", Now());
        Assert.Equal(1, Counters(game, Id(game, "Hero")));
    }

    [Fact]
    public void Lo_and_Li_Royal_Advisors_grow_advisors_for_cards_they_lose()
    {
        var game = Start(new Do("P1"));
        var (aide, bear, foe) = (Mine(game, type: "Advisor", name: "Aide"), Mine(game), Foe(game, type: "Advisor"));
        var it = Play(game, "Lo and Li, Royal Advisors", "{2}{B}{B}");
        string Now() => Counted(game, "+1/+1", it, aide, bear, foe);
        Discards(game, P0);
        Assert.Equal("0,0,0,0", Now());
        Discards(game, P1);
        Assert.Equal("1,1,0,0", Now());
        Pay(game, it, "{2}{U}");
        Assert.Equal(("2,2,0,0", 5), (Now(), Buried(game, P1)));
        Say(game, "", "P0");
        Pay(game, it, "{2}{B}");
        Assert.Equal(("2,2,0,0", 5), (Now(), Buried(game)));
    }

    [Fact]
    public void Rosie_Cotton_of_South_Lane_grows_another_for_each_token()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Mine(game, name: "Other");
        Foe(game);
        var it = Play(game, "Rosie Cotton of South Lane", "{2}{W}");
        Assert.Equal(("1/1", "Colorless Artifact Food", 1, "Mine,Other"), (PT(game, it), Made(game), Counters(game, mine), Offer(game)));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(3, Counters(game, mine));
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Assert.Equal(3, Counters(game, mine));
        Turn(game, P0);
        Gain(game, -3);
        Pay(game, Tokens(game).First(x => x.Card.Types.Contains("Artifact")).Id, "{2}{T}");
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("{2}{W}", "1,1,0,0")]
    [InlineData("{4}{W}", "0,0,0,0")]
    public void Venerated_Loxodon_honors_those_who_convoked_it(string mana, string counters)
    {
        var game = Start();
        var (mine, other, tired) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Tired"));
        Tire(game, tired);
        var it = As(game, "Venerated Loxodon", mana);
        Assert.Equal((counters, "4/4"), (Counted(game, "+1/+1", mine, other, tired, it), PT(game, it)));
    }

    [Fact]
    public void Vrestin_Menoptra_Leader_leads_insects_that_grow_as_they_attack()
    {
        var game = Start();
        var bear = Mine(game);
        var it = As(game, "Vrestin, Menoptra Leader", "{2}{G}{G}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("2/2 Flying", "1/1 White Green Creature Alien Insect, 1/1 White Green Creature Alien Insect"), (Is(game, it), Made(game)));
        var insects = Tokens(game).Select(x => x.Id).ToArray();
        Assert.True(Has(game, insects[0], "Flying"));
        Fight(game, [bear]);
        Assert.Equal("2,0,0,0", Counted(game, "+1/+1", it, insects[0], insects[1], bear));
        game.Emit(new Untapped(bear));
        Fight(game, [it, insects[0], bear]);
        Assert.Equal("3,1,0,0", Counted(game, "+1/+1", it, insects[0], insects[1], bear));
    }

    [Fact]
    public void Leela_Sevateem_Warrior_grows_with_their_cards_but_the_first_of_the_draw_step()
    {
        var game = Start();
        var it = Play(game, "Leela, Sevateem Warrior", "{3}{G}");
        Assert.Equal("3/3", PT(game, it));
        Draws(game, 2);
        Assert.Equal(0, Counters(game, it));
        Turn(game, P1, Step.Draw);
        Assert.Equal((1, 0), (Hand(game, P1), Counters(game, it)));
        Draws(game, 1, P1);
        Assert.Equal(1, Counters(game, it));
        Go(game, Step.Main1);
        Draws(game, 2, P1);
        Assert.Equal(3, Counters(game, it));
        Turn(game, P0, Step.Draw);
        Assert.Equal(3, Counters(game, it));
        Draws(game, 1, P1);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Ultrons_Auxiliary_grows_as_artifacts_reach_your_graveyard()
    {
        var game = Start(new Do("P0"));
        var lent = Stone(game);
        Give(game, lent, P1);
        var it = Play(game, "Ultron's Auxiliary", "{1}{B}");
        Assert.Equal("1/1 Menace", Is(game, it));
        Dies(game, Stone(game, P1));
        Dies(game, Mine(game));
        Discards(game, P1, Held(game, "Millstone", P1));
        Discards(game, P0);
        Assert.Equal(0, Counters(game, it));
        Dies(game, Stone(game));
        Dies(game, lent);
        Dies(game, Put(game, Thing("Tok", "", "Artifact") with { IsToken = true }, P0));
        Assert.Equal(3, Counters(game, it));
        Discards(game, P0, Held(game, "Millstone"));
        Deck(game, "Gear:1:Artifact Ox:1 Cog:1:Artifact Forest Forest");
        As(game, "Tome Scour", "{U}");
        Assert.Equal(6, Counters(game, it));
    }

    [Fact]
    public void District_Mascot_grows_as_it_attacks_saddled_and_spends_it_on_artifacts()
    {
        var game = Start(new Do("Mine|Stone"));
        var (mine, stone) = (Mine(game), Stone(game, P1));
        var it = Play(game, "District Mascot", "{G}");
        Assert.Equal(("1/1", false), (PT(game, it), Offered(game, it, "{1}{G}", "destroy")));
        Fight(game, [it]);
        Assert.Equal(1, Counters(game, it));
        Turn(game, P0, Step.Untap, Step.Main1);
        Pay(game, it, "", "saddle");
        Assert.True(Tapped(game, mine));
        Fight(game, [it]);
        Assert.Equal((2, 17), (Counters(game, it), Life(game, P1)));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{1}{G}", "destroy");
        Assert.Equal((Zone.Graveyard, "1/1"), (In(game, stone), PT(game, it)));
    }

    [Theory]
    [InlineData("{2}{W}{W}", "5/6", "1,1,0")]
    [InlineData("{1}{W}{W}", "4/5", "1,0,0")]
    [InlineData("{W}{W}", "3/4", "0,0,0")]
    public void Vitality_Hunter_made_monstrous_hands_out_lifelink(string mana, string size, string counters)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Mine(game, name: "Other"));
        var it = Play(game, "Vitality Hunter", "{3}{W}");
        Assert.Equal("3/4 Lifelink", Is(game, it));
        Pay(game, it, mana, x: true);
        Assert.Equal((size, counters), (PT(game, it), Counted(game, "lifelink", mine, foe, other)));
        if (mana == "{W}{W}") return;
        Assert.True(Has(game, mine, "Lifelink"));
        Pay(game, it, mana, x: true);
        Assert.Equal((size, counters), (PT(game, it), Counted(game, "lifelink", mine, foe, other)));
    }

    [Fact]
    public void Moonshadow_waxes_with_permanent_cards_in_your_graveyard()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Moonshadow", "{B}");
        Assert.Equal("1/1 Menace", Is(game, it));
        Dies(game, Foe(game));
        Dies(game, Token(game));
        Discards(game, P0);
        Assert.Equal(6, Counters(game, it, "-1/-1"));
        Dies(game, Mine(game));
        Assert.Equal(5, Counters(game, it, "-1/-1"));
        Deck(game, "Ox:1 Elk:1 Forest Rune:1:Instant Forest");
        As(game, "Tome Scour", "{U}");
        Assert.Equal((4, "3/3"), (Counters(game, it, "-1/-1"), PT(game, it)));
        Discards(game, P0, Held(game, "Forest"));
        Assert.Equal(3, Counters(game, it, "-1/-1"));
    }

    [Fact]
    public void Martyrs_Bond_takes_one_of_theirs_of_the_same_kind()
    {
        var game = Start(second: new Do("Gem|Charm|Foe"));
        ObjectId[] theirs = [Stone(game, P1), Stone(game, P1, "Gem"), Foe(game), Charm(game, P1), Put(game, "Plains", P1)];
        var it = Play(game, "Martyr's Bond", "{4}{W}{W}");
        Dies(game, Put(game, "Plains"));
        Dies(game, Foe(game, name: "Theirs"));
        Assert.Equal("Charm,Foe,Gem,Plains,Stone", Board(game, P1));
        Dies(game, Stone(game));
        Assert.Equal(("Charm,Foe,Plains,Stone", "Gem,Stone"), (Board(game, P1), Offer(game, who: P1)));
        Dies(game, Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P0));
        Assert.Equal(("Charm,Plains,Stone", "Foe,Stone"), (Board(game, P1), Offer(game, who: P1)));
        Dies(game, Mine(game));
        Assert.Equal("Charm,Plains,Stone", Board(game, P1));
        Dies(game, it);
        Assert.Equal("Plains,Stone", Board(game, P1));
    }

    [Theory]
    [InlineData(true, "Graveyard")]
    [InlineData(false, "Battlefield")]
    public void Swarmborn_Giant_cant_stand_to_see_you_hit_in_combat(bool combat, string after)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Swarmborn Giant", "{2}{G}{G}");
        Assert.Equal("6/6", Is(game, it));
        Pay(game, it, "{4}{G}{G}");
        Assert.Equal("8/8 Reach", Is(game, it));
        Pay(game, it, "{4}{G}{G}");
        Assert.Equal("8/8 Reach", Is(game, it));
        Turn(game, P1);
        if (combat) Fight(game, [foe]); else Hit(game, foe, P0, 2, false);
        Assert.Equal((18, after), (Life(game), Zones(game, it)));
    }

    [Theory]
    [InlineData(true, "Charm,Rod")]
    [InlineData(false, "")]
    public void Brightglass_Gearhulk_finds_two_small_things(bool yes, string hand)
    {
        var game = Start(new Do("Charm|Rod", yes: yes, few: !yes));
        foreach (var (name, type, cost) in new[] { ("Rod", "Artifact", "{1}"), ("Charm", "Enchantment", "{W}"), ("Ox", "Creature", "{G}"), ("Ram", "Creature", "{1}{G}"), ("Rune", "Instant", "{1}") }) Top(game, Thing(name, cost, type));
        if (!yes) Say(game, "", "");
        var it = Play(game, "Brightglass Gearhulk", "{G}{G}{W}{W}");
        Assert.Equal(("4/4 FirstStrike,Trample", hand), (Is(game, it), HandOf(game)));
        if (yes) Assert.Equal(("Charm,Ox,Rod", true), (Offer(game), Shuffled(game)));
    }

    [Theory]
    [InlineData(true, 1, 2)]
    [InlineData(false, 0, 0)]
    public void Heaped_Harvest_finds_a_land_as_it_comes_and_as_it_is_eaten(bool yes, int first, int second)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Heaped Harvest", "{2}{G}");
        Assert.Equal((first, first), (On(game, "Forest"), game.State.Battlefield.Count(x => x.Tapped)));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, 23, second, second), (In(game, it), Life(game), On(game, "Forest"), game.State.Battlefield.Count(x => x.Tapped)));
        Dies(game, Put(game, "Heaped Harvest"));
        Assert.Equal(second, On(game, "Forest") - (yes ? 1 : 0));
    }

    [Fact]
    public void Bumi_Unleashed_untaps_lands_for_a_combat_of_their_own()
    {
        var game = Start(new Do("Grove"));
        var (grove, guard) = (Put(game, Named("Forest") with { Name = "Grove" }, P0), Mine(game, 1, 1, keywords: "Vigilance"));
        var plain = Put(game, "Forest");
        Tire(game, plain);
        Put(game, "Plains", P1);
        var it = As(game, "Bumi, Unleashed", "{3}{R}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("5/4 Trample", "4/4 Haste", "4/4 Colorless Creature Land Forest"), (Is(game, it), Is(game, grove), Looks(game, grove)));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage }) Combat(game, step, [it, grove, guard]);
        Assert.Equal((10, "TUU"), (Life(game, P1), Turned(game, it, grove, plain)));
    }

    [Fact]
    public void Bumi_Unleashed_lets_only_land_creatures_attack_again()
    {
        var game = Start(new Do("Grove"));
        var (grove, guard) = (Put(game, Named("Forest") with { Name = "Grove" }, P0), Mine(game, 1, 1, keywords: "Vigilance"));
        var it = Enter(game, "Bumi, Unleashed");
        Assert.Equal(2, Plays(game, P0, [it, grove, guard]));
        Assert.Equal(6, Life(game, P1));
    }

    [Fact]
    public void Port_Razer_untaps_your_creatures_for_another_combat_against_someone_else()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Port Razer", "{3}{R}{R}");
        Assert.Equal("4/4", PT(game, it));
        Assert.Equal(2, Plays(game, P0, [it, mine]));
        Assert.Equal(12, Life(game, P1));
        Assert.Equal(2, Plays(game, P0, [it, mine]));
        Assert.Equal(4, Life(game, P1));
    }

    [Fact]
    public void The_Cyber_Controller_makes_cybermen_of_the_creatures_milled()
    {
        var game = Start();
        var other = Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P0);
        var cards = Deck(game, "Ox:3 Rune:1:Instant Forest Elk:1", P1);
        cards[2] = Top(game, "Warbreak Trumpeter", P1);
        var it = As(game, "The Cyber-Controller", "{3}{U}{U}{B}");
        Assert.Equal(("3/3 Blue Black Artifact Creature Cyberman", "3/3", "Rune"), (Looks(game, it), PT(game, other), GraveOf(game, P1)));
        foreach (var id in new[] { cards[0], cards[2] })
            Assert.Equal(("3/3 Colorless Artifact Creature Cyberman", P0, true), (Looks(game, id), Whose(game, id), game.State.Object(id).FaceDown));
        Assert.Equal(Zone.Library, In(game, cards[3]));
        TurnUp(game, cards[2], "{R}");
        Assert.Equal("1/1 Red Creature Goblin", Looks(game, cards[2]));
    }

    [Fact]
    public void Cybership_makes_cybermen_of_the_top_two_cards()
    {
        var game = Start();
        var mine = Mine(game, 4, 4);
        var cards = Deck(game, "Rune:1:Instant Warbreak_Trumpeter Ox:1".Replace("Warbreak_Trumpeter ", ""), P1);
        var it = Play(game, "Cybership", "{6}");
        Pay(game, it, "", "crew");
        Assert.Equal(("8/8 Flying", true), (Is(game, it), Tapped(game, mine)));
        Fight(game, [it]);
        foreach (var id in cards)
            Assert.Equal(("2/2 Colorless Artifact Creature Cyberman", P0, true), (Looks(game, id), Whose(game, id), game.State.Object(id).FaceDown));
        Assert.Equal((12, 38), (Life(game, P1), Library(game, P1) - 2));
    }

    [Theory]
    [InlineData("unblocked", "20:1")]
    [InlineData("blocked", "20:20")]
    [InlineData("at a planeswalker", "20:20")]
    public void Master_of_Cruelties_alone_and_unblocked_leaves_one_life(string how, string lives)
    {
        var game = Start();
        var (mine, foe, walker) = (Mine(game), Foe(game, 0, 9), Walker(game, 9, P1));
        var it = Play(game, "Master of Cruelties", "{3}{B}{R}");
        Assert.Equal("1/4 Deathtouch,FirstStrike", Is(game, it));
        if (how.StartsWith("at")) Against(game, P0, (it, TargetRef.Of(walker)));
        Declare(game, it);
        Blocks(game, how == "blocked" ? [(foe, it)] : []);
        Strike(game);
        Assert.Equal((lives, how.StartsWith("at") ? 8 : 9, how == "blocked" ? Zone.Graveyard : Zone.Battlefield), (Lives(game), Loyalty(game, walker), In(game, foe)));
    }

    [Fact]
    public void Master_of_Cruelties_doesnt_attack_beside_another()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Enter(game, "Master of Cruelties");
        Assert.NotEqual("Master of Cruelties,Mine", string.Join(",", Declare(game, it, mine).Split(',').Order()));
    }

    [Fact]
    public void Jackal_Genius_Geneticist_copies_creature_spells_of_its_own_size()
    {
        var game = Start();
        var it = Play(game, "Jackal, Genius Geneticist", "{G}{U}");
        Assert.Equal("1/1 Trample", Is(game, it));
        As(game, Bear, "{1}{G}");
        Spell(game, "{1}");
        Turn(game, P1);
        As(game, Creature("Theirs", cost: "{1}"), "{1}", by: P1);
        Turn(game, P0);
        Assert.Equal((0, 0), (Counters(game, it), Tokens(game).Count));
        As(game, Legend("Hero", "{1}"), "{1}");
        Assert.Equal((1, 2, 1, ""), (Counters(game, it), On(game, "Hero"), Tokens(game).Count, string.Join(",", Now(game, Tokens(game)[0].Id).Supertypes)));
        As(game, Creature("Ox", cost: "{2}"), "{2}");
        Assert.Equal((2, 2), (Counters(game, it), On(game, "Ox")));
        As(game, "Endless One", "{3}");
        Assert.Equal((3, 2, 2), (Counters(game, it), On(game, "Endless One"), game.State.Battlefield.Count(x => x.Card.Name == "Endless One" && PT(game, x.Id) == "3/3")));
    }

    [Fact]
    public void Sen_Triplets_play_from_their_open_hand_for_a_turn()
    {
        var game = Start(second: new Do("P0"));
        var (land, bear, shock, staff, mill) = (Held(game, "Plains", P1), Held(game, Bear, P1), Held(game, "Shock", P1), Put(game, "Chimeric Staff", P1), Put(game, "Plains", P1));
        var it = Play(game, "Sen Triplets", "{2}{W}{U}{B}");
        Assert.Equal("3/3", PT(game, it));
        Assert.Equal((true, false), (For(game, shock, "{R}", by: P1), Playable(game, bear, "{1}{G}")));
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal((false, false, ""), (For(game, shock, "{R}", by: P1), Offered(game, staff, "{3}", by: P1), TapsFor(game, mill)));
        Assert.Empty(HiddenInformation.Hidden(game.State, P0).Intersect(game.State.Player(P1).Hand));
        As(game, bear, "{1}{G}");
        Land(game, land);
        Assert.Equal(("Battlefield,Battlefield", P0, P0), (Zones(game, bear, land), Whose(game, bear), Whose(game, land)));
        Draws(game, 1, P1);
        var drawn = game.State.Player(P1).Hand.Last();
        Assert.True(game.State.Object(drawn).IsKnownTo(P0));
        Say(game, "", "P1");
        As(game, shock, "{R}");
        Assert.Equal((18, Zone.Graveyard, 1), (Life(game, P1), In(game, shock), Buried(game, P1)));
        var late = Held(game, "Shock", P1);
        Assert.True(For(game, late, "{R}"));
        Turn(game, P1, Step.Main1);
        Assert.Equal((true, false, "W"), (For(game, late, "{R}", by: P1), For(game, late, "{R}"), TapsFor(game, mill)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Cherished_Hatchling_dying_calls_dinosaurs_at_once_to_fight(bool yes, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 1, 9);
        var it = Play(game, "Cherished Hatchling", "{1}{G}");
        Assert.Equal("2/1", PT(game, it));
        Turn(game, P1);
        var (rex, bear) = (Held(game, Body("Rex", 3, 3, "Dinosaur")), Held(game, Bear));
        Assert.False(For(game, rex, "{1}{G}"));
        Dies(game, it);
        Assert.False(For(game, bear, "{1}{G}"));
        As(game, rex, "{1}{G}");
        Assert.Equal((Zone.Battlefield, damage, damage / 3), (In(game, rex), Damage(game, foe), Damage(game, rex)));
        As(game, Body("Raptor", 3, 3, "Dinosaur"), "{1}{G}");
        Assert.Equal(2 * damage, Damage(game, foe));
        Turn(game, P1);
        Assert.False(For(game, Held(game, Body("Late", type: "Dinosaur")), "{1}{G}"));
        Turn(game, P0);
        As(game, Body("Late", 3, 3, "Dinosaur"), "{1}{G}");
        Assert.Equal(0, Damage(game, foe));
    }

    [Fact]
    public void Celestus_Sanctifier_sorts_two_cards_at_each_nightfall_and_daybreak()
    {
        var game = Start(new Do("Ox|Yak"));
        Deck(game, "Elk:1 Ox:1 Yak:1 Ram:1");
        Assert.Null(game.State.DayNight);
        var it = Play(game, "Celestus Sanctifier", "{2}{W}");
        Assert.Equal(("3/2", "Day", 0), (PT(game, it), game.State.DayNight, Buried(game)));
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal(("Ox", "Elk"), (GraveOf(game), Topmost(game)));
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal(("Ox,Yak", "Elk"), (GraveOf(game), Topmost(game)));
    }

    [Theory]
    [InlineData(true, true, "Hand", "Battlefield", 1)]
    [InlineData(false, true, "", "Hand", 0)]
    [InlineData(false, false, "", "Battlefield", 0)]
    public void Mistbreath_Elder_sends_another_home_or_goes_itself(bool other, bool yes, string mine, string elder, int counters)
    {
        var game = Start(new Do(yes: yes));
        Foe(game);
        Stone(game);
        var it = Play(game, "Mistbreath Elder", "{G}");
        ObjectId[] all = other ? [Mine(game)] : [];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((mine, elder, counters), (Zones(game, all), Zones(game, it), Counters(game, it)));
        Assert.Equal("Foe", Board(game, P1));
    }

    [Theory]
    [InlineData(true, "Bringer of the Last Gift,Dead,Stone", "Gone", "Mine,Tome")]
    [InlineData(false, "Bringer of the Last Gift,Mine,Stone", "Foe", "Dead,Tome")]
    public void Bringer_of_the_Last_Gift_swaps_the_living_for_the_dead(bool cast, string board, string theirs, string grave)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Stone(game);
        Grave(game, Body("Dead"));
        Grave(game, Trick(name: "Tome"));
        Grave(game, Body("Gone"), P1);
        if (cast) Assert.Equal("6/6 Flying", Is(game, Play(game, "Bringer of the Last Gift", "{6}{B}{B}")));
        else Enter(game, "Bringer of the Last Gift");
        Assert.Equal((board, theirs, grave, cast ? "Foe" : "Gone"), (Board(game), Board(game, P1), GraveOf(game), GraveOf(game, P1)));
    }


    [Fact]
    public void Hand_of_Vecna_held_by_their_creature_is_yours_to_choose_for()
    {
        var game = Start(new Do("Vecna"), new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game, name: "Vecna"));
        game.Emit(new Attached(Put(game, "Hand of Vecna"), foe));
        Junk(game);
        Go(game, Step.BeginCombat);
        Assert.Equal(("2/2 3/3", "Foe,Vecna"), (PTs(game, foe, mine), Offer(game)));
    }

    [Theory]
    [InlineData(false, "22:18")]
    [InlineData(true, "24:16")]
    public void Oath_of_Kaya_punishes_for_each_planeswalker_attacked(bool both, string lives)
    {
        var game = Start(new Do("P0"));
        var (foe, other, third, one, two) = (Foe(game), Foe(game, name: "Other"), Foe(game, name: "Third"), Walker(game, 9), Walker(game, 9));
        Put(game, "Oath of Kaya");
        Turn(game, P1);
        Against(game, P1, (foe, TargetRef.Of(one)), (other, TargetRef.Of(one)), (third, TargetRef.Of(both ? two : one)));
        Declare(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(Step.Main1, 1)]
    [InlineData(Step.Main2, 0)]
    public void Viviens_Stampede_draws_only_in_a_main_phase_of_its_turn(Step cast, int drawn)
    {
        var game = Start();
        var it = Mine(game);
        if (cast == Step.Main2) Begin(game, cast);
        As(game, "Vivien's Stampede", "{4}{G}{G}");
        if (cast == Step.Main1) Fight(game, [it]);
        Begin(game, Step.Main2);
        Turn(game, P0, Step.Main1);
        Assert.Equal(drawn, Hand(game));
    }
}
