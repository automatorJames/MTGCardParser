using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 115: life lost, cards milled, returned and exiled, counters, phasing, and what attacks gain, each from one trigger.</summary>
public sealed class Parcel115Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Convoke" or "Delve" or "Myriad" or "Training" or "Toxic" or "Modular" or "Mutate" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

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

    /// <summary>
    /// Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock, outside Opt, grown Runt 1/1" (with a +1/+1
    /// counter), "worn Short Sword" (on the one before), "their casts Shock" (left on the stack).
    /// </summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        ObjectId host = default;
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, grown, worn, casts, top, rest) = (P0, Zone.Battlefield, 1, false, 0, false, false, false, item);
            while (true)
            {
                var word = rest.Split(' ')[0];
                if (int.TryParse(word, out var number)) times = number;
                else if (word == "their") who = P1;
                else if (word == "grave") zone = Zone.Graveyard;
                else if (word == "exiled") zone = Zone.Exile;
                else if (word == "hand") zone = Zone.Hand;
                else if (word == "outside") zone = Zone.Outside;
                else if (word == "top") top = true;
                else if (word == "tapped") tapped = true;
                else if (word == "grown") grown++;
                else if (word == "worn") worn = true;
                else if (word == "casts") casts = true;
                else break;
                rest = rest[(word.Length + 1)..];
            }
            for (var i = 0; i < times; i++)
            {
                if (casts) { all.Add(Cast(game, Card(rest), who, settle: false)); continue; }
                if (top) { all.Add(Top(game, Card(rest), who)); continue; }
                var it = new ObjectId(game.State.NextObjectId);
                if (zone == Zone.Outside)
                    game.Emit(new ObjectCreated(new GameObject(it = new ObjectId(5_000_000 + all.Count), Card(rest), who, who, zone)));
                else
                    it = Put(game, Card(rest), who, zone);
                if (tapped) game.Emit(new Tapped(it));
                if (grown > 0) game.Emit(new CountersChanged(it, "+1/+1", grown));
                if (worn) game.Emit(new Attached(it, host));
                else host = it;
                all.Add(it);
            }
        }
        if (game.State.Stack.Count == 0) Settle(game);
        return [.. all];
    }

    static ObjectId Id(Game game, string name) => game.State.All.Concat(game.State.Outside?.Values ?? []).Where(x => x.Card.Name.Split(" // ")[0] == name || x.OriginalCard?.Name == name).OrderBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    /// <summary>What <paramref name="item"/> says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe +Flying", "Foe tapped", "Foe theirs", "life 23", "their hand 2".</summary>
    static string AsItIs(Game game, string item)
    {
        var at = item.LastIndexOf(' ');
        var (name, what) = (item[..at], item[(at + 1)..]);
        var who = name.StartsWith("their ") ? P1 : P0;
        switch (name.Replace("their ", ""))
        {
            case "life": return $"{name} {Life(game, who)}";
            case "hand": return $"{name} {Hand(game, who)}";
            case "library": return $"{name} {Library(game, who)}";
            case "grave": return $"{name} {game.State.Player(who).Graveyard.Count}";
            case "tokens": return $"{name} {Tokens(game, who).Count}";
        }
        var id = Id(game, name);
        var it = game.State.Object(id);
        return name + " " + (what switch
        {
            _ when Regex.IsMatch(what, @"^-?\d+/-?\d+$") => PT(game, id),
            _ when Regex.IsMatch(what, @"^x\d+$") => $"x{Counters(game, id)}",
            _ when Regex.IsMatch(what, @"^d\d+$") => $"d{it.Damage}",
            _ when what.Contains('=') => $"{what.Split('=')[0]}={Counters(game, id, what.Split('=')[0])}",
            _ when what[0] is '+' or '-' => (Has(game, id, what[1..]) ? "+" : "-") + what[1..],
            "tapped" or "untapped" => it.Tapped ? "tapped" : "untapped",
            "mine" or "theirs" => it.Controller == P0 ? "mine" : "theirs",
            "top" or "bottom" => game.State.Player(it.Owner).Library is var cards && it.Zone != Zone.Library ? it.Zone.ToString() : cards[0] == id ? "top" : cards[^1] == id ? "bottom" : "within",
            _ => it.Zone switch { Zone.Graveyard => "grave", Zone.Battlefield => "field", var zone => zone.ToString().ToLowerInvariant() },
        });
    }

    static void Shows(Game game, string after)
    {
        var said = after.TrimEnd().Split("; ", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(string.Join("; ", said), string.Join("; ", said.Select(x => AsItIs(game, x))));
    }

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    /// <summary>The loyalty ability that begins so ("[+1]"), if it is offered now.</summary>
    static void Loyal(Game game, ObjectId walker, string label, PlayerId? by = null, bool settle = true)
    {
        Pool(game, "", by);
        game.Take(Abilities(game, walker, by).First(x => x.Text.StartsWith(label.Replace('−', '-'))), by ?? P0);
        if (settle) Settle(game);
    }

    static CardDefinition Food(string name = "Pie") => Thing(name, "{1}", "Artifact") with { Subtypes = ["Food"] };

    static CardDefinition Of(string name, string type, string subtype, string cost = "{1}") => Thing(name, cost, type.Split(' ')) with { Subtypes = [subtype] };

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    static string Zoned(Game game, Zone zone, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).ZoneList(zone).Select(x => game.State.Object(x).Card.Name).Order());

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static ObjectId Shelve(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Library);

    [Theory]
    [InlineData("{1}{R}", "2/2", "Foe d0; their life 20")]
    [InlineData("{3}{R}", "3/3", "Foe d3; their life 20")]
    [InlineData("{5}{R}", "4/4", "Foe d4; their life 16")]
    public void Batroc_the_Leaper_hits_as_many_targets_as_he_was_kicked(string mana, string size, string after)
    {
        var game = Start(new Do("Foe|P1"));
        Foe(game, 0, 9);
        var it = As(game, "Batroc the Leaper", mana);
        Assert.Equal(size, PT(game, it));
        Shows(game, after);
    }

    [Fact]
    public void Insatiable_Hemophage_drains_for_the_times_it_has_mutated()
    {
        var game = Start(new Do("Mine|Insatiable Hemophage"));
        var mine = Mine(game);
        Mine(game, name: "Soldier", type: "Human");
        Way(game, "Insatiable Hemophage", "{2}{B}", "with mutate");
        Assert.Equal(("21:19", "Mine"), (Lives(game), Offer(game)));
        Assert.Equal("3/3 Deathtouch", Is(game, mine));
        // Mutated twice, it has the ability of both cards.
        As(game, "Insatiable Hemophage", "{2}{B}", "with mutate");
        Assert.Equal("25:15", Lives(game));
    }

    [Fact]
    public void Insatiable_Hemophage_cast_for_its_mana_cost_drains_nobody()
    {
        var game = Start();
        Mine(game);
        Assert.Equal("3/3 Deathtouch", Is(game, Play(game, "Insatiable Hemophage", "{3}{B}")));
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Brainstealer_Dragon_steals_cards_and_life_for_their_mana_value()
    {
        var game = Start();
        var it = Play(game, "Brainstealer Dragon", "{5}{B}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var ox = Top(game, Creature("Ox", cost: "{2}{W}{U}"), P1);
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, ox));
        var mine = Held(game, Creature("Mine", cost: "{3}"));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Exile, In(game, ox));
        var land = Top(game, "Island", P1);
        Turn(game, P0);
        As(game, mine, "{3}");
        Assert.Equal("20:20", Lives(game));
        As(game, ox, "{R}{R}{R}{R}");
        Assert.Equal((P0, "20:16"), (game.State.Object(ox).Controller, Lives(game)));
        Go(game, Step.End);
        Turn(game, P1);
        Turn(game, P0);
        Land(game, land);
        Assert.Equal((P0, "20:16"), (game.State.Object(land).Controller, Lives(game)));
    }

    [Theory]
    [InlineData(true, "4/6", 0, 16)]
    [InlineData(false, "1/3", 3, 19)]
    public void Marionette_Master_makes_an_opponent_pay_its_power_for_each_lost_artifact(bool counters, string size, int servos, int life)
    {
        var game = Start(new Do(yes: counters, says: counters ? "counter" : "Servo"));
        var (stone, theirs) = (Stone(game), Stone(game, P1));
        var it = Play(game, "Marionette Master", "{4}{B}{B}");
        Assert.Equal((size, servos), (PT(game, it), Tokens(game).Count));
        Dies(game, theirs);
        Dies(game, Mine(game));
        Assert.Equal(20, Life(game, P1));
        Dies(game, stone);
        Assert.Equal("20:" + life, Lives(game));
        if (servos == 0) return;
        Assert.Equal("1/1 Colorless Artifact Creature Servo", Looks(game, Tokens(game)[0].Id));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Ultron_the_Annihilator_builds_robots_as_it_enters_and_attacks()
    {
        var game = Start();
        var it = Play(game, "Ultron the Annihilator", "{3}{B}{B}");
        Assert.Equal(("3/4 Flying", "2/2 Colorless Artifact Creature Robot Villain"), (Is(game, it), Made(game)));
        Declare(game, it);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Ultron_the_Annihilator_takes_a_life_for_each_artifact_put_into_your_graveyard()
    {
        var game = Start();
        var it = Enter(game, "Ultron the Annihilator");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("20:19", Lives(game));
        game.Discard(P0, Held(game, Thing("Gear", "{2}", "Artifact")));
        Settle(game);
        Assert.Equal("20:18", Lives(game));
        game.Discard(P0, Held(game, Creature("Ox")));
        Dies(game, Mine(game));
        Dies(game, Stone(game, P1));
        Assert.Equal("20:18", Lives(game));
        game.MoveToZone(Stone(game), Zone.Exile);
        Dies(game, it);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Ninja_Teen_takes_a_life_for_each_creature_that_leaves_and_sneaks_the_dead_back()
    {
        var game = Start();
        var (mine, gone, foe) = (Mine(game), Mine(game, name: "Gone"), Foe(game));
        var ox = Grave(game, Creature("Ox", 3, 3, cost: "{5}{G}"));
        var it = Play(game, "Ninja Teen", "{2}{B}");
        game.MoveToZone(gone, Zone.Hand);
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Dies(game, foe);
        Dies(game, Stone(game));
        Assert.Equal("20:19", Lives(game));
        Assert.False(Offered(game, it, "{B}", "level 3"));
        Assert.Equal("2/2", Is(game, mine));
        OnlyAsASorcery(game, it, "{1}{B}", "level 2");
        Pay(game, it, "{1}{B}", "level 2");
        Assert.Equal("3/2 Menace", Is(game, mine));
        Declare(game, mine);
        Blocks(game);
        Assert.False(For(game, ox, "{3}{B}", "with sneak"));
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        Go(game, Step.Main2);
        Pay(game, it, "{B}", "level 3");
        Assert.False(For(game, ox, "{3}{B}"));
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.False(For(game, ox, "{3}{B}"));
        Blocks(game);
        Assert.False(For(game, ox, "{2}{B}"));
        As(game, ox, "{3}{B}", "with sneak");
        Assert.Equal((Zone.Hand, true, true, "20:15"), (In(game, mine), Tapped(game, ox), game.State.Object(ox).Attacking, Lives(game)));
        Strike(game);
        Assert.Equal("20:11", Lives(game));
    }

    [Fact]
    public void Rona_Sheoldreds_Faithful_takes_a_life_for_each_instant_and_sorcery_and_returns_for_two_cards()
    {
        var game = Start();
        var it = Play(game, "Rona, Sheoldred's Faithful", "{1}{U}{B}{B}");
        Spell(game, "{1}");
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("20:18", Lives(game));
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:18", Lives(game));
        Dies(game, it);
        Held(game, "Forest");
        Assert.False(For(game, it, "{1}{U}{B}{B}"));
        Held(game, "Island");
        Assert.False(For(game, it, "{U}{B}{B}"));
        As(game, it, "{1}{U}{B}{B}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Haakon_Stromgald_Scourge_rises_only_from_the_grave_raises_Knights_and_costs_two_life_as_he_dies()
    {
        var game = Start();
        var it = Held(game, "Haakon, Stromgald Scourge");
        Assert.False(For(game, it, "{1}{B}{B}"));
        game.Discard(P0, it);
        var (knight, ox) = (Grave(game, Creature("Knight", type: "Knight", cost: "{W}")), Grave(game, Creature("Ox", cost: "{W}")));
        Assert.False(For(game, knight, "{W}"));
        Assert.False(For(game, it, "{B}{B}"));
        As(game, it, "{1}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        Assert.False(For(game, ox, "{W}"));
        As(game, knight, "{W}");
        Assert.Equal((Zone.Battlefield, "20:20"), (In(game, knight), Lives(game)));
        Dies(game, it);
        Dies(game, knight);
        Assert.Equal("18:20", Lives(game));
        Assert.False(For(game, knight, "{W}"));
    }

    [Fact]
    public void Treacherous_Blessing_draws_three_costs_a_life_a_spell_and_goes_when_targeted()
    {
        var game = Start(new Do("Treacherous Blessing"));
        var it = Play(game, "Treacherous Blessing", "{2}{B}");
        Assert.Equal((3, "20:20"), (Hand(game), Lives(game)));
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal(("19:20", Zone.Battlefield), (Lives(game), In(game, it)));
        Cast(game, "Boomerang");
        Assert.Equal(("18:20", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Patron_of_the_Nezumi_comes_for_a_Rat_and_takes_a_life_for_each_lost_permanent()
    {
        var game = Start(new Do("Rat"));
        var (rat, mine, foe, stone) = (Mine(game, name: "Rat", type: "Rat", cost: "{1}{B}"), Mine(game), Foe(game), Stone(game, P1));
        var it = Held(game, "Patron of the Nezumi");
        Turn(game, P1, Step.Upkeep);
        Assert.False(For(game, it, "{3}{B}"));
        Assert.False(For(game, it, "{5}"));
        As(game, it, "{4}{B}", "as an offering");
        Assert.Equal((Zone.Battlefield, "6/6", Zone.Graveyard, "20:20"), (In(game, it), PT(game, it), In(game, rat), Lives(game)));
        Dies(game, mine);
        Assert.Equal("20:20", Lives(game));
        Dies(game, foe);
        Assert.Equal("20:19", Lives(game));
        Give(game, stone, P0);
        Dies(game, stone);
        Assert.Equal("20:18", Lives(game));
        game.Discard(P1, Held(game, "Plains", P1));
        Settle(game);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Personal_Incarnation_sends_damage_to_its_owner_who_loses_half_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Personal Incarnation", "{3}{W}{W}{W}");
        Pay(game, it);
        Pay(game, it);
        Hit(game, Foe(game), it, 3);
        Assert.Equal((1, "18:20"), (Damage(game, it), Lives(game)));
        Hit(game, Foe(game), it, 1);
        Assert.Equal((2, "18:20"), (Damage(game, it), Lives(game)));
        game.ChangeLife(P0, 1, "test");
        Give(game, it, P1);
        Assert.True(Offered(game, it));
        Assert.False(Offered(game, it, by: P1));
        Dies(game, it);
        Assert.Equal("9:20", Lives(game));
    }

    [Fact]
    public void Barbed_Servitor_repays_what_it_is_dealt()
    {
        var game = Start();
        var (foe, other) = (Foe(game, 1, 1), Foe(game, 1, 1, "Other"));
        var it = Play(game, "Barbed Servitor", "{3}{B}");
        Assert.Equal("1/1 Indestructible,Menace", Is(game, it));
        Hit(game, foe, it, 3);
        Assert.Equal(("20:17", Zone.Battlefield), (Lives(game), In(game, it)));
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal(("19:16", 1), (Lives(game), Hand(game)));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Neerdiv_Devious_Diver_mills_its_power_as_it_taps_and_grows_with_the_graveyard(string whom)
    {
        var game = Start(new Do(whom));
        var who = whom == "P0" ? P0 : P1;
        var it = Play(game, "Neerdiv, Devious Diver", "{2}{U}");
        Spell(game, "{1}");
        Assert.Equal((0, 2), (Hand(game), Now(game, it).Power));
        var think = Grave(game, "Think Twice");
        As(game, think, "{2}{U}", "with flashback");
        Assert.Equal((2, "3/3"), (Hand(game), PT(game, it)));
        var priest = Grave(game, "Anointer Priest");
        Use(game, priest, "embalm");
        Assert.Equal((3, "4/4"), (Hand(game), PT(game, it)));
        var before = Buried(game, who);
        Declare(game, it);
        Assert.Equal(before + 4, Buried(game, who));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Masters_Councillors_mill_three_on_the_second_draw_of_a_turn(string whom)
    {
        var game = Start(new Do(whom));
        var who = whom == "P0" ? P0 : P1;
        var it = Play(game, "Master's Councillors", "{1}{U}");
        Assert.Equal("1/3 Vigilance", Is(game, it));
        Draws(game, 1);
        Assert.Equal(0, Buried(game, who));
        Draws(game, 1);
        Assert.Equal(3, Buried(game, who));
        Draws(game, 2);
        Assert.Equal(3, Buried(game, who));
        Turn(game, P1);
        Draws(game, 2, P1);
        Assert.Equal(3, Buried(game, who));
        Draws(game, 2);
        Assert.Equal((6, "1/3"), (Buried(game, who), PT(game, it)));
        Grave(game, "Forest", who);
        Assert.Equal("3/3", PT(game, it));
        for (var i = 0; i < 7; i++) Grave(game, "Forest", who == P0 ? P1 : P0);
        Assert.Equal("5/3", PT(game, it));
    }

    [Fact]
    public void Grolnok_the_Omnivore_mills_three_as_a_Frog_attacks_and_keeps_the_permanents()
    {
        var game = Start(new Do("P1"));
        var (it, mine) = (Play(game, "Grolnok, the Omnivore", "{2}{G}{U}"), Mine(game));
        var deck = Deck(game, "Island Ox:2 Rune:1:Instant");
        Declare(game, mine);
        Assert.Equal(0, Buried(game));
        Strike(game);
        Go(game, Step.Main2);
        Declare(game, it);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, deck));
        Assert.Equal("1,1", Counted(game, "croak", deck[0], deck[1]));
        Strike(game);
        Go(game, Step.Main2);
        Assert.False(Playable(game, deck[2], "{1}"));
        Assert.False(Playable(game, deck[1], "{1}"));
        As(game, deck[1], "{2}");
        Land(game, deck[0]);
        Assert.Equal("Battlefield,Battlefield", Zones(game, deck[0], deck[1]));
        game.Discard(P0, Held(game, "Forest"));
        Dies(game, mine);
        Assert.Equal(3, Buried(game));
        var theirs = Top(game, "Plains", P1);
        Cast(game, "Tome Scour");
        Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Fact]
    public void Mysterios_Phantasm_mills_a_card_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Mysterio's Phantasm", "{1}{U}");
        Assert.Equal("1/3 Flying,Vigilance", Is(game, it));
        Declare(game, it);
        Assert.Equal((1, 0, 39), (Buried(game), Buried(game, P1), Library(game)));
    }

    [Theory]
    [InlineData("Foe", "Foe")]
    [InlineData("", "")]
    public void Fighter_Class_finds_an_Equipment_cheapens_equipping_and_forces_a_block(string wants, string blocks)
    {
        var game = Start(new Do(wants + "|Greatsword|Mine", few: true));
        Shelve(game, "Greatsword");
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Fighter Class", "{R}{W}");
        Assert.Equal("Greatsword", HandOf(game));
        var sword = As(game, game.P0().Hand[0], "{3}");
        Assert.False(Offered(game, sword, "{2}"));
        Assert.False(Offered(game, it, "{3}{R}{W}", "level 3"));
        Pay(game, it, "{1}{R}{W}", "level 2");
        Say(game, "equip", "Mine");
        Pay(game, sword, "{1}");
        Assert.Equal(mine, On(game, sword));
        Declare(game, mine);
        Assert.Equal("", Blocks(game));
        Strike(game);
        Go(game, Step.Main2);
        Pay(game, it, "{3}{R}{W}", "level 3");
        game.Emit(new Untapped(mine));
        if (wants == "") Say(game, "Fighter Class", "");
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game));
    }

    [Theory]
    [InlineData(true, "1/1", "4/4")]
    [InlineData(false, "4/4", "4/4")]
    public void Epochrasite_comes_back_from_exile_stronger(bool cast, string size, string later)
    {
        var game = Start();
        var it = cast ? Play(game, "Epochrasite", "{2}") : Enter(game, "Epochrasite");
        Assert.Equal(size, PT(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Exile, 3), (In(game, it), Counters(game, it, "time")));
        for (var left = 2; left >= 1; left--)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((Zone.Exile, left), (In(game, it), Counters(game, it, "time")));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, later, true), (In(game, it), PT(game, it), Has(game, it, "Haste")));
        Assert.Equal("Epochrasite", Declare(game, it));
    }

    [Fact]
    public void Noctis_Heir_Apparent_warps_into_the_next_attack_and_takes_up_a_weapon()
    {
        var game = Start(new Do("Greatsword|Noctis, Heir Apparent"));
        var (foe, sword) = (Foe(game), Put(game, "Greatsword"));
        var it = Play(game, "Noctis, Heir Apparent", "{W}{U}{B}");
        Assert.Null(On(game, sword));
        Pay(game, it, "{3}");
        Assert.Equal(Zone.Exile, In(game, it));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(Zone.Exile, In(game, it));
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((Zone.Battlefield, true, true, it), (In(game, it), Tapped(game, it), game.State.Object(it).Attacking, On(game, sword)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal("20:15", Lives(game));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Theirs")]
    public void Noctis_Heir_Apparent_waits_for_his_owners_next_combat(string first)
    {
        var game = Start(new Do("Greatsword|Mine"));
        var (mine, sword) = (Mine(game), Put(game, "Greatsword"));
        var it = Put(game, "Noctis, Heir Apparent");
        if (first == "Mine") Combat(game, Step.DeclareBlockers, []);
        else Turn(game, P1);
        Pay(game, it, "{3}");
        if (first == "Mine") Turn(game, P1, Step.BeginCombat, Step.DeclareAttackers);
        else Go(game, Step.DeclareAttackers);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P0, Step.BeginCombat, Step.DeclareAttackers);
        Assert.Equal((Zone.Battlefield, mine), (In(game, it), On(game, sword)));
    }

    [Theory]
    [InlineData("Greatsword|Other", true)]
    [InlineData("Holy Strength|Other", false)]
    public void Halvar_God_of_Battle_moves_an_Aura_or_Equipment_and_doubles_the_strikes(string wants, bool theirTurn)
    {
        var game = Start(new Do(wants + "|Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var (sword, strength) = (Put(game, "Greatsword"), Wear(game, "Holy Strength", mine));
        Put(game, "Short Sword");
        Wear(game, "Unholy Strength", foe, P1);
        game.Emit(new Attached(sword, mine));
        var it = Play(game, "Halvar, God of Battle // Sword of the Realms", "{2}{W}{W}");
        Assert.Equal(("4/4", true, false, false), (PT(game, it), Has(game, mine, "DoubleStrike"), Has(game, other, "DoubleStrike"), Has(game, foe, "DoubleStrike")));
        if (theirTurn) Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal(theirTurn ? (other, mine) : (mine, other), (On(game, sword).Value, On(game, strength).Value));
        Assert.True(Has(game, other, "DoubleStrike"));
        Assert.Contains(Of(game).Asked.OfType<ChooseTargets>(), x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()) == "Greatsword,Holy Strength");
    }

    [Fact]
    public void Sword_of_the_Realms_returns_the_fallen_to_its_owner()
    {
        var game = Start();
        var (mine, theirs) = (Mine(game), Foe(game, name: "Theirs"));
        Give(game, theirs, P0);
        var it = Held(game, "Halvar, God of Battle // Sword of the Realms");
        Pool(game, "{1}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Say(game, "", "Mine");
        Pay(game, it, "{1}{W}");
        Assert.Equal("4/2 Vigilance", Is(game, mine));
        Dies(game, mine);
        Assert.Equal((Zone.Hand, Zone.Battlefield), (In(game, mine), In(game, it)));
        Say(game, "", "Theirs");
        Pay(game, it, "{1}{W}");
        Dies(game, theirs);
        Assert.Equal("Theirs", HandOf(game, P1));
        Dies(game, Mine(game, name: "Bare"));
        Assert.Equal("Mine", HandOf(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hammer_of_Nazahn_attaches_itself_and_each_new_Equipment(bool yes)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, other) = (Mine(game), Foe(game), Mine(game, name: "Other"));
        var it = Play(game, "Hammer of Nazahn", "{4}");
        Assert.Equal((mine, "4/2 Indestructible"), (On(game, it), Is(game, mine)));
        if (!yes) Say(game, "attach", "no");
        var sword = Play(game, "Short Sword", "{1}");
        Assert.Equal(yes ? mine : null, On(game, sword));
        Assert.Equal("Mine,Other", Offer(game));
        var theirs = Come(game, Named("Short Sword"), P1);
        Assert.Null(On(game, theirs));
        Assert.Null(On(game, Come(game, Named("Ornithopter"))));
        Say(game, "", "Other");
        Pay(game, it, "{4}");
        Assert.Equal("2/2", PT(game, foe));
        Assert.Equal("4/2 Indestructible", Is(game, other));
    }

    [Fact]
    public void Archnemesis_rewards_attacking_the_enchanted_and_offers_to_follow_who_attacks_you()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Archnemesis", "{1}{U}{B}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        Declare(game, mine);
        Assert.Equal(("22:18", 1), (Lives(game), Hand(game)));
        Strike(game);
        Assert.Equal(0, Times(game, "attach"));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal((1, P1, "22:16"), (Times(game, "attach"), game.State.Object(it).AttachedToPlayer, Lives(game)));
    }

    [Fact]
    public void Jayas_Phoenix_copies_the_next_loyalty_ability_after_its_hit()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Jaya's Phoenix", "{4}{R}");
        Assert.Equal("3/3 Flying,Haste", Is(game, it));
        var (jace, other) = (Enter(game, "Jace Beleren"), Enter(game, "Jace, Memory Adept"));
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal("20:17", Lives(game));
        Loyal(game, jace, "[−1]");
        Assert.Equal((2, 2), (Hand(game), Loyalty(game, jace)));
        Loyal(game, other, "[+1]");
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Jayas_Phoenix_rises_for_a_planeswalker_spell(bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Grave(game, "Jaya's Phoenix");
        Spell(game, "{1}", "Artifact");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Cast(game, "Jace Beleren", settle: false);
        Top1(game);
        Assert.Equal((zone, 1), (In(game, it), game.State.Stack.Count));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Battlefield)]
    public void Harbinger_of_the_Tides_returns_a_tapped_creature_even_in_their_turn(bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        game.Emit(new Tapped(foe)); game.Emit(new Tapped(mine));
        Turn(game, P1);
        var it = Held(game, "Harbinger of the Tides");
        Assert.False(For(game, it, "{1}{U}{U}"));
        As(game, it, "{2}{U}{U}");
        Assert.Equal((zone, "Foe", "2/2"), (In(game, foe), Offer(game), PT(game, it)));
        Turn(game, P0);
        As(game, "Harbinger of the Tides", "{U}{U}");
    }

    [Fact]
    public void Bruna_the_Fading_Light_returns_an_Angel_or_Human_as_she_is_cast_and_melds_into_Brisela_Voice_of_Nightmares()
    {
        var game = Start(new Do("Soldier"));
        Grave(game, Creature("Ox"));
        var (human, angel) = (Grave(game, Creature("Soldier", type: "Human")), Grave(game, Creature("Seraph", type: "Angel")));
        Grave(game, Creature("Other", type: "Human"), P1);
        var it = Play(game, "Bruna, the Fading Light // Brisela, Voice of Nightmares", "{5}{W}{W}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Battlefield, Zone.Stack, "Seraph,Soldier"), (In(game, human), In(game, it), Offer(game)));
        Settle(game);
        Assert.Equal("5/7 Flying,Vigilance", Is(game, it));
        Put(game, "Gisela, the Broken Blade // Brisela, Voice of Nightmares");
        Go(game, Step.End);
        var brisela = Assert.Single(game.State.Battlefield, x => Now(game, x.Id).Types.Contains("Creature") && PT(game, x.Id) == "9/10").Id;
        Assert.Equal("9/10 FirstStrike,Flying,Lifelink,Vigilance", Is(game, brisela));
        Turn(game, P1);
        Assert.False(Castable(game, Held(game, Creature("Three", cost: "{3}"), P1), "{3}", P1));
        Assert.True(Castable(game, Held(game, Creature("Four", cost: "{4}"), P1), "{4}", P1));
        Turn(game, P0);
        Assert.True(Castable(game, Held(game, Creature("Mine", cost: "{3}")), "{3}"));
    }

    [Theory]
    [InlineData(true, "Glacial Ray")]
    [InlineData(false, "")]
    public void The_Unspeakable_returns_an_Arcane_card_with_its_hit(bool yes, string hand)
    {
        var game = Start(new Do(yes: yes));
        Grave(game, "Glacial Ray"); Grave(game, "Shock"); Grave(game, "Glacial Ray", P1);
        var it = Play(game, "The Unspeakable", "{6}{U}{U}{U}");
        Assert.Equal("6/7 Flying,Trample", Is(game, it));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("", HandOf(game));
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((hand, "Glacial Ray", "20:13"), (HandOf(game), Offer(game), Lives(game)));
    }

    [Theory]
    [InlineData(true, "Divination")]
    [InlineData(false, "")]
    public void Anarchist_returns_a_sorcery(bool yes, string hand)
    {
        var game = Start(new Do(yes: yes));
        Grave(game, "Divination"); Grave(game, "Shock"); Grave(game, "Divination", P1);
        Assert.Equal("2/2", PT(game, Play(game, "Anarchist", "{4}{R}")));
        Assert.Equal((hand, "Divination"), (HandOf(game), Offer(game)));
    }

    [Fact]
    public void Artisan_of_Kozilek_raises_a_creature_as_it_is_cast_and_annihilates_two()
    {
        var game = Start();
        var ox = Grave(game, Creature("Ox"));
        Grave(game, "Shock"); Grave(game, Creature("Theirs"), P1);
        Foe(game); Stone(game, P1); Charm(game, P1);
        var it = Play(game, "Artisan of Kozilek", "{9}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Battlefield, Zone.Stack, "Ox"), (In(game, ox), In(game, it), Offer(game)));
        Settle(game);
        Assert.Equal("10/9", PT(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1));
    }

    [Theory]
    [InlineData("Runt", true)]
    [InlineData("Boggart Shenanigans", false)]
    public void Goblin_Lackey_brings_a_Goblin_permanent_after_any_damage_to_a_player(string wants, bool combat)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Goblin Lackey", "{R}");
        var (runt, ox, rite) = (Held(game, Creature("Runt", type: "Goblin", cost: "{7}{R}")), Held(game, Creature("Ox")), Held(game, "Boggart Shenanigans"));
        var horde = Held(game, "Tarfire");
        Hit(game, it, Foe(game), 1);
        Assert.Equal(4, Hand(game));
        Hit(game, it, P1, 1, combat);
        Assert.Equal(Zone.Battlefield, In(game, Id(game, wants)));
        Assert.Equal((3, "Boggart Shenanigans,Runt"), (Hand(game), Offer(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spellpyre_Phoenix_returns_a_spell_with_cycling_and_itself_after_two_cycled(bool twice)
    {
        var game = Start();
        Grave(game, "Censor"); Grave(game, "Shock"); Grave(game, "Striped Riverwinder");
        var it = Play(game, "Spellpyre Phoenix", "{3}{R}{R}");
        Assert.Equal(("4/2 Flying", "Censor", "Censor"), (Is(game, it), HandOf(game), Offer(game)));
        Pay(game, game.P0().Hand[0], "{U}", "cycling");
        if (twice) Pay(game, Held(game, "Censor"), "{U}", "cycling");
        Dies(game, it);
        Go(game, Step.End);
        Assert.Equal(twice ? Zone.Hand : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Decree_of_Silence_counters_three_spells_of_an_opponent()
    {
        var game = Start();
        var it = Play(game, "Decree of Silence", "{6}{U}{U}");
        Assert.Equal(Zone.Battlefield, In(game, Spell(game, "{1}", "Artifact")));
        Turn(game, P1);
        for (var i = 1; i <= 2; i++)
        {
            Assert.Equal(Zone.Graveyard, In(game, Spell(game, "{1}", "Artifact", P1)));
            Assert.Equal((Zone.Battlefield, i), (In(game, it), Counters(game, it, "depletion")));
        }
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, Spell(game, "{1}", "Artifact", P1)), In(game, it)));
        Assert.Equal(Zone.Battlefield, In(game, Spell(game, "{1}", "Artifact", P1)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Decree_of_Silence_counters_a_spell_as_it_is_cycled(bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        Turn(game, P1);
        var spell = Spell(game, "{1}", "Artifact", P1, settle: false);
        Pay(game, Held(game, "Decree of Silence"), "{4}{U}{U}", "cycling");
        Assert.Equal((zone, 1), (In(game, spell), Hand(game)));
    }

    [Fact]
    public void Calix_Guided_by_Fate_grows_creatures_and_copies_an_enchantment_once_a_turn()
    {
        var game = Start(new Do("Mine|Charm"));
        var (mine, bare) = (Mine(game), Mine(game, name: "Bare"));
        var it = Play(game, "Calix, Guided by Fate", "{1}{G}{W}");
        Assert.Equal((1, "Bare,Calix, Guided by Fate,Mine"), (Counters(game, mine), Offer(game)));
        Come(game, Thing("Charm", "{1}{W}", "Enchantment"));
        Assert.Equal(2, Counters(game, mine));
        Come(game, Thing("Gear", "{1}", "Artifact"));
        Come(game, Thing("Their", "{1}", "Enchantment"), P1);
        Assert.Equal(2, Counters(game, mine));
        Hit(game, bare, P1, 1);
        Assert.Empty(Tokens(game));
        Wear(game, "Holy Strength", mine);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Empty(Tokens(game));
        Hit(game, mine, P1, 1);
        Assert.Equal(("Charm", "Charm,Holy Strength"), (Assert.Single(Tokens(game)).Card.Name, Offer(game, "copies")));
        Hit(game, it, P1, 1);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Turn(game, P0);
        Hit(game, it, P1, 1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Minsc_and_Boo_bring_Boo_grow_him_and_throw_him_for_cards()
    {
        var game = Start(new Do("P1|Boo"));
        var (mine, swift, trampler) = (Mine(game), Mine(game, name: "Swift", keywords: "Haste"), Mine(game, name: "Ram", keywords: "Trample"));
        var it = Play(game, "Minsc & Boo, Timeless Heroes", "{2}{R}{G}");
        var boo = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Boo", "1/1 Red Creature Hamster", "1/1 Haste,Trample", true), (Name(game.State, TargetRef.Of(boo)), Looks(game, boo), Is(game, boo), game.State.Object(boo).Card.Supertypes.Contains("Legendary")));
        Loyal(game, it, "[+1]");
        Assert.Equal(("4/4", 4, "Boo,Ram,Swift"), (PT(game, boo), Loyalty(game, it), Offer(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Single(Tokens(game));
        Say(game, "create", "no");
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(boo, Assert.Single(Tokens(game)).Id);
        Loyal(game, it, "[−2]");
        Assert.Equal((0, "20:16", 4, 2), (Tokens(game).Count, Lives(game), Hand(game), Loyalty(game, it)));
        Say(game, "create", "yes");
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Single(Tokens(game));
        Say(game, "sacrifice", "Mine");
        Loyal(game, it, "[−2]");
        Assert.Equal((1, "20:14", 4, Zone.Graveyard), (Tokens(game).Count, Lives(game), Hand(game), In(game, it)));
    }

    [Fact]
    public void Boggart_Mob_makes_Rogues_as_Goblins_connect_and_gives_back_its_champion()
    {
        var game = Start();
        var (runt, other, bear) = (Mine(game, 1, 1, "Runt", "Goblin"), Mine(game, 1, 1, "Scout", "Goblin"), Mine(game));
        Say(game, "", "Runt");
        var it = Play(game, "Boggart Mob", "{3}{B}");
        Assert.Equal(("5/5", Zone.Exile, Zone.Battlefield), (PT(game, it), In(game, runt), In(game, it)));
        Hit(game, bear, P1, 1);
        Hit(game, other, P1, 1, combat: false);
        Assert.Empty(Tokens(game));
        Hit(game, other, P1, 1);
        Assert.Equal("1/1 Black Creature Goblin Rogue", Made(game));
        Hit(game, it, P1, 5);
        Assert.Equal(2, Tokens(game).Count);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, runt));
    }

    [Fact]
    public void Boggart_Mob_without_another_Goblin_is_sacrificed()
    {
        var game = Start();
        Mine(game);
        Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Boggart Mob")));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Broodhatch_Nantuko_bursts_into_as_many_Insects_as_damage(bool yes, int insects)
    {
        var game = Start(new Do(yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Broodhatch Nantuko", "{1}{G}");
        Hit(game, foe, it, 3);
        Assert.Equal((Zone.Graveyard, insects), (In(game, it), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Insect", Looks(game, x.Id)));
        var hidden = As(game, "Broodhatch Nantuko", "{3}", "face down");
        Hit(game, foe, hidden, 1);
        Assert.Equal(("2/2", insects), (PT(game, hidden), Tokens(game).Count));
        Unmask(game, hidden, "{2}{G}");
        Assert.Equal("1/1", PT(game, Play(game, "Broodhatch Nantuko", "{1}{G}")));
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    /// <summary>Casts one half of a card, or one of its faces, for exactly this mana.</summary>
    static ObjectId Half(Game game, ObjectId card, string mana, bool back = false)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && x.Alternative == Game.BackFaceCast == back), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        return card;
    }

    static bool Out(Game game, ObjectId id) => game.State.Object(id).PhasedOut;

    static string Ends(Game game, params ObjectId[] ids)
    {
        Turn(game, P1);
        return Is(game, ids);
    }

    [Fact]
    public void Koh_the_Face_Stealer_wears_the_abilities_of_the_card_chosen_last()
    {
        var game = Start(new Do("P1"));
        var (pinger, mine) = (Put(game, "Prodigal Sorcerer", P1), Mine(game));
        var warden = Put(game, "Soul Warden");
        Say(game, "", "Prodigal Sorcerer");
        var it = Play(game, "Koh, the Face Stealer", "{4}{B}{B}");
        Assert.Equal(("6/6", Zone.Exile, "21:20"), (PT(game, it), In(game, pinger), Lives(game)));
        Assert.Single(Abilities(game, it));
        Pool(game, "");
        Use(game, it, "pay 1 life");
        Assert.Equal("20:20", Lives(game));
        Say(game, "", "P1");
        Assert.Equal(2, Abilities(game, it).Count);
        Use(game, it, "damage");
        Assert.Equal(("20:19", true), (Lives(game), Tapped(game, it)));
        Say(game, "", "yes");
        Dies(game, warden);
        Assert.Equal(Zone.Exile, In(game, warden));
        Mine(game, name: "New");
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Say(game, "", "Soul Warden");
        Use(game, it, "pay 1 life");
        Assert.Single(Abilities(game, it));
        Mine(game, name: "Newer");
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Say(game, "", "no");
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skyfire_Kirin_borrows_a_creature_of_the_spells_mana_value(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (two, three) = (Foe(game, name: "Two", cost: "{1}{G}"), Foe(game, name: "Three", cost: "{2}{G}"));
        var it = Play(game, "Skyfire Kirin", "{2}{R}{R}");
        Assert.Equal("3/3 Flying", Is(game, it));
        As(game, Creature("Ox", cost: "{2}"), "{2}");
        Assert.Equal(P1, game.State.Object(two).Controller);
        As(game, Creature("Ghost", cost: "{2}", type: "Spirit"), "{2}", settle: false);
        Top1(game);
        Assert.Equal((yes ? P0 : P1, P1, "Ox,Two"), (game.State.Object(two).Controller, game.State.Object(three).Controller, Offer(game)));
        Settle(game);
        As(game, Of("Chant", "Instant", "Arcane", "{3}"), "{3}");
        Assert.Equal(yes ? P0 : P1, game.State.Object(three).Controller);
        Turn(game, P1);
        Assert.Equal((P1, P1), (game.State.Object(two).Controller, game.State.Object(three).Controller));
    }

    [Theory]
    [InlineData("cards", 1, 0, 1)]
    [InlineData("food", 1, 2, 0)]
    [InlineData("no", 0, 3, 1)]
    [InlineData("nothing", 0, 2, 0)]
    public void Corpseberry_Cultivator_forages_at_combat_and_grows(string how, int grown, int buried, int pies)
    {
        var game = Start(new Do(yes: how != "no"));
        var it = Play(game, "Corpseberry Cultivator", "{1}{B}{G}");
        for (var i = 0; i < (how is "cards" or "no" ? 3 : how == "food" ? 1 : 2); i++) Grave(game, "Forest");
        if (how != "nothing") Put(game, Food(), P0);
        if (how == "cards") Say(game, "sacrifice a Food", "no");
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal(0, Counters(game, it));
        Turn(game, P0);
        Go(game, Step.BeginCombat);
        Assert.Equal((grown, buried, pies, $"{2 + grown}/{3 + grown}"), (Counters(game, it), Buried(game), On(game, "Pie"), PT(game, it)));
    }

    [Fact]
    public void Syrix_Carrier_of_the_Flame_rises_as_another_Phoenix_dies_and_burns_at_the_end_step()
    {
        var game = Start(new Do("P1"));
        var (ash, ember, bear, theirs) = (Mine(game, 1, 1, "Ash", "Phoenix"), Mine(game, 1, 1, "Ember", "Phoenix"), Mine(game), Foe(game, type: "Phoenix"));
        var it = Grave(game, "Syrix, Carrier of the Flame");
        Pool(game, "{2}{B}{R}");
        Dies(game, bear);
        Dies(game, theirs);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1);
        Pool(game, "{2}{B}");
        Dies(game, ember);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pool(game, "{2}{B}{R}");
        Dies(game, ash);
        Assert.Equal((Zone.Battlefield, "3/3 Flying,Haste", 0), (In(game, it), Is(game, it), game.P0().Pool.Total));
        Go(game, Step.End);
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData("P1", 0, 2)]
    [InlineData("P0", 2, 0)]
    [InlineData("no", 0, 0)]
    public void Jaces_Erasure_mills_a_card_for_each_card_drawn(string whom, int mine, int theirs)
    {
        var game = Start(new Do(whom, yes: whom != "no"));
        Play(game, "Jace's Erasure", "{1}{U}");
        Draws(game, 1, P1);
        Assert.Equal((0, 0), (Buried(game), Buried(game, P1)));
        Draws(game, 2);
        Assert.Equal((mine, theirs), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("flying", "1,0", "0,1")]
    [InlineData("+1/+1", "0,1", "1,0")]
    [InlineData("no", "1,0", "1,0")]
    public void Tidus_Yunas_Guardian_moves_a_counter_and_cheers_once_a_turn(string kind, string plus, string flying)
    {
        var game = Start(new Do("Mine|Other", yes: kind != "no"));
        foreach (var each in new[] { "flying", "+1/+1" }) Say(game, $"how many {each}", each == kind ? "1" : "0");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Tidus, Yuna's Guardian", "{G}{W}{U}");
        Count(game, mine, "+1/+1", 1); Count(game, mine, "flying", 1); Count(game, foe, "+1/+1", 1);
        Go(game, Step.BeginCombat);
        Assert.Equal((plus, flying), (Counted(game, "+1/+1", mine, other), Counted(game, "flying", mine, other)));
        Hit(game, it, P1, 1);
        Assert.Equal(0, Hand(game));
        if (kind == "no") return;
        Hit(game, mine, P1, 1);
        Assert.Equal((1, "2,2"), (Hand(game), $"{Counters(game, kind == "flying" ? mine : other)},{Counters(game, kind == "flying" ? other : mine, "flying")}"));
        Hit(game, mine, P1, 1);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Turn(game, P0);
        Hit(game, mine, P1, 1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Agents_Toolkit_hands_its_counters_to_arriving_creatures()
    {
        var game = Start(new Do());
        void Hands(string kind) { foreach (var each in new[] { "+1/+1", "flying", "deathtouch", "shield" }) Say(game, $"how many {each}", each == kind ? "1" : "0"); }
        Hands("flying");
        var it = Play(game, "Agent's Toolkit", "{1}{G}{U}");
        string Left() => string.Join(",", new[] { "+1/+1", "flying", "deathtouch", "shield" }.Select(x => Counters(game, it, x)));
        Assert.Equal("1,1,1,1", Left());
        var ox = Come(game, Creature("Ox"));
        Assert.Equal(("2/2 Flying", "1,0,1,1"), (Is(game, ox), Left()));
        var foe = Come(game, Creature("Foe"), P1);
        Say(game, "", "no");
        Come(game, Creature("Elk"));
        Assert.Equal(("2/2", "1,0,1,1"), (Is(game, foe), Left()));
        Say(game, "", "yes");
        Hands("+1/+1");
        Assert.Equal(("3/3", "0,0,1,1"), (Is(game, Come(game, Creature("Cow"))), Left()));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Jeleva_Nephalias_Scourge_exiles_as_many_cards_as_mana_spent_and_casts_one(bool cast, int cards)
    {
        var game = Start(new Do("Shock|P1"));
        var (shock, ox) = (Top(game, "Shock", P1), Top(game, Creature("Ox")));
        Top(game, "Opt");
        var it = cast ? Play(game, "Jeleva, Nephalia's Scourge", "{1}{U}{B}{R}") : Enter(game, "Jeleva, Nephalia's Scourge");
        Assert.Equal("1/3 Flying", Is(game, it));
        Assert.Equal((cards, cards), (game.P0().Exile.Count, game.P1().Exile.Count));
        Pool(game, "");
        Declare(game, it);
        Assert.Equal((cast ? Zone.Graveyard : Zone.Library, cast ? "20:18" : "20:20"), (In(game, shock), Lives(game)));
        if (cast) Assert.Equal("Opt,Shock", Of(game).Offers.First(x => x.Names.Contains("Shock")).Names);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goliath_Daydreamer_keeps_spells_as_dreams_and_casts_one_as_it_attacks(bool yes)
    {
        var game = Start(new Do("P1|Shock"));
        var it = Play(game, "Goliath Daydreamer", "{2}{R}{R}");
        var shock = Cast(game, "Shock");
        Assert.Equal((Zone.Exile, 1, "20:18"), (In(game, shock), Counters(game, shock, "dream"), Lives(game)));
        var plain = Put(game, "Lightning Bolt", zone: Zone.Exile);
        Assert.Equal(Zone.Battlefield, In(game, Spell(game, "{1}", "Artifact")));
        Pool(game, "");
        if (!yes) Say(game, "", "no");
        Declare(game, it);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Exile, yes ? "20:16" : "20:18", Zone.Exile), (In(game, shock), Lives(game), In(game, plain)));
    }

    [Fact]
    public void Cast_Through_Time_gives_rebound_to_spells_from_the_hand()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        Play(game, "Cast Through Time", "{4}{U}{U}{U}");
        var shock = Cast(game, "Shock");
        Assert.Equal((Zone.Exile, "20:18"), (In(game, shock), Lives(game)));
        var theirs = Cast(game, "Shock", P1);
        Assert.Equal((Zone.Graveyard, "20:16"), (In(game, theirs), Lives(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:16", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "20:14"), (In(game, shock), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:14", Lives(game));
        Turn(game, P0);
        var charm = Grave(game, "Think Twice");
        As(game, charm, "{2}{U}", "with flashback");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Gandalf_of_the_Secret_Fire_suspends_what_you_cast_in_their_turn()
    {
        var game = Start(new Do("P1"));
        Assert.Equal("3/4", PT(game, Play(game, "Gandalf of the Secret Fire", "{1}{U}{R}{W}")));
        Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Shock")));
        Turn(game, P1);
        var shock = Cast(game, "Shock");
        Assert.Equal((Zone.Exile, 3, "20:16"), (In(game, shock), Counters(game, shock, "time"), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1, "20:16"), (In(game, shock), Counters(game, shock, "time"), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "20:14"), (In(game, shock), Lives(game)));
    }

    [Theory]
    [InlineData(true, "1/1")]
    [InlineData(false, "2/2")]
    public void Dreamspoiler_Witches_shrink_a_creature_as_you_cast_in_their_turn(bool yes, string size)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        Assert.Equal("2/2 Flying", Is(game, Play(game, "Dreamspoiler Witches", "{3}{B}")));
        Spell(game, "{1}");
        Assert.Equal("2/2", PT(game, foe));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2", PT(game, foe));
        Spell(game, "{1}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Omarthis_Ghostfire_Initiate_grows_with_other_colorless_creatures_and_leaves_manifests()
    {
        var game = Start(new Do("Golem"));
        var (golem, bear) = (Mine(game, name: "Golem", cost: "{3}"), Mine(game));
        var it = As(game, "Omarthis, Ghostfire Initiate", "{4}");
        Assert.Equal("2/2", PT(game, it));
        Cast(game, "Battlegrowth");
        Assert.Equal(("3/3", "3/3"), (PT(game, golem), PT(game, it)));
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(("4/4", "3/3"), (PT(game, golem), PT(game, it)));
        Say(game, "", "Mine");
        Cast(game, "Battlegrowth");
        Say(game, "", "Omarthis, Ghostfire Initiate");
        Cast(game, "Battlegrowth");
        Assert.Equal(("3/3", "4/4"), (PT(game, bear), PT(game, it)));
        Say(game, "", "no");
        Dies(game, it);
        Assert.Equal((4, 36), (game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P0), Library(game)));
    }

    [Theory]
    [InlineData(true, "2/2", "3/3")]
    [InlineData(false, "1/1", "1/1")]
    public void Bojuka_Brigand_grows_with_each_Ally(bool yes, string alone, string joined)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Bojuka Brigand", "{1}{B}");
        Assert.Equal(alone, PT(game, it));
        Come(game, Creature("Ox"));
        Come(game, Creature("Theirs", type: "Ally"), P1);
        Assert.Equal(alone, PT(game, it));
        Come(game, Creature("Friend", type: "Ally"));
        Assert.Equal(joined, PT(game, it));
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Forgotten_Ancient_grows_with_any_players_spell_and_shares_at_upkeep(bool yes, int counters)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Forgotten Ancient", "{3}{G}");
        Assert.Equal("0/3", PT(game, it));
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal(counters, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, counters), (Counters(game, it), Counters(game, mine)));
    }

    [Fact]
    public void Quest_for_Renewal_counts_tapped_creatures_and_untaps_them_in_their_untap_step()
    {
        var game = Start();
        var (mine, other, stone) = (Mine(game), Mine(game, name: "Other"), Stone(game));
        var it = Play(game, "Quest for Renewal", "{1}{G}");
        Declare(game, mine, other);
        Assert.Equal(2, Counters(game, it, "quest"));
        game.Emit(new Tapped(stone));
        game.Emit(new Tapped(Foe(game)));
        Settle(game);
        Assert.Equal(2, Counters(game, it, "quest"));
        Say(game, "", "no");
        Mine(game, name: "Third");
        game.Emit(new Tapped(Id(game, "Third")));
        Settle(game);
        Assert.Equal(2, Counters(game, it, "quest"));
        Count(game, it, "quest", 1);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTT", Turned(game, mine, other, stone));
        Count(game, it, "quest", 1);
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUT", Turned(game, mine, other, stone));
    }

    [Theory]
    [InlineData(2, 0, "20:15")]
    [InlineData(1, 0, "20:20")]
    [InlineData(2, 1, "20:20")]
    public void Quest_for_the_Nihil_Stone_counts_their_discards_and_punishes_an_empty_hand(int discards, int kept, string lives)
    {
        var game = Start();
        var it = Play(game, "Quest for the Nihil Stone", "{B}");
        game.Discard(P0, Held(game, "Forest"));
        Settle(game);
        Assert.Equal(0, Counters(game, it, "quest"));
        for (var i = 0; i < discards; i++) { game.Discard(P1, Held(game, "Plains", P1)); Settle(game); }
        Assert.Equal(discards, Counters(game, it, "quest"));
        for (var i = 0; i < kept; i++) Held(game, "Plains", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Quest_for_the_Nihil_Stone_may_be_declined()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Quest for the Nihil Stone", "{B}");
        game.Discard(P1, Held(game, "Plains", P1));
        Settle(game);
        Assert.Equal(0, Counters(game, it, "quest"));
        Count(game, it, "quest", 2);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Arixmethes_Slumbering_Isle_wakes_after_five_spells()
    {
        var game = Start();
        var it = Play(game, "Arixmethes, Slumbering Isle", "{2}{G}{U}");
        Assert.Equal((true, 5, "Blue Green Land"), (Tapped(game, it), Counters(game, it, "slumber"), Looks(game, it)));
        game.Emit(new Untapped(it));
        Pool(game, "");
        var spell = Held(game, Trick("{G}{U}"));
        Assert.True(Castable(game, spell, ""));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((true, 4), (Tapped(game, it), Counters(game, it, "slumber")));
        Spell(game, "{1}", by: P1);
        Say(game, "", "no");
        Spell(game, "{1}");
        Assert.Equal(4, Counters(game, it, "slumber"));
        Say(game, "", "yes");
        for (var i = 0; i < 4; i++) Spell(game, "{1}");
        Assert.Equal((0, "12/12 Blue Green Creature Kraken"), (Counters(game, it, "slumber"), Looks(game, it)));
    }

    [Theory]
    [InlineData("yes", 20, true)]
    [InlineData("no", 18, false)]
    public void Stromgald_Spy_unblocked_reveals_a_hand_in_place_of_damage(string say, int life, bool known)
    {
        var game = Start();
        var it = Play(game, "Stromgald Spy", "{3}{B}");
        var (card, mine) = (Held(game, "Shock", P1), Held(game, "Shock"));
        Say(game, "", say);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((20, life, known), (Life(game), Life(game, P1), game.State.Object(card).IsKnownTo(P0)));
        Turn(game, P1);
        var later = Held(game, "Opt", P1);
        Settle(game);
        Assert.Equal((known, false), (game.State.Object(later).IsKnownTo(P0), game.State.Object(mine).IsKnownTo(P1)));
        Dies(game, it);
        var last = Held(game, "Divination", P1);
        Settle(game);
        Assert.False(game.State.Object(last).IsKnownTo(P0));
    }

    [Fact]
    public void Stromgald_Spy_blocked_fights_as_ever()
    {
        var game = Start();
        var it = Play(game, "Stromgald Spy", "{3}{B}");
        var (card, foe) = (Held(game, "Shock", P1), Foe(game));
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, false), (In(game, foe), game.State.Object(card).IsKnownTo(P0)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kaya_Spirits_Justice_exiles_creatures_and_a_token_takes_the_shape_of_one(bool yes)
    {
        var game = Start(new Do("Ox|Foe|Spirit"));
        Mine(game, 5, 4, "Ox", "Ox Beast", "{4}{R}", "Trample");
        Foe(game);
        var it = Play(game, "Kaya, Spirits' Justice", "{2}{W}{B}");
        Assert.Equal(3, Loyalty(game, it));
        Loyal(game, it, "[+1]");
        var ghost = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 White Black Creature Spirit", "1/1 Flying"), (string.Join(" ", Looks(game, ghost).Split(' ').OrderBy(x => "1/1 White Black Creature Spirit".IndexOf(x))), Is(game, ghost)));
        Turn(game, P0);
        if (!yes) Say(game, "", "no");
        if (!yes) { Say(game, "target", "Ox|Foe"); Say(game, "you may", "no"); }
        Loyal(game, it, "[−2]");
        Assert.Equal(("Exile,Exile", 2), (Zones(game, Id(game, "Ox"), Id(game, "Foe")), Loyalty(game, it)));
        Assert.Equal(yes ? "5/4 Flying,Trample" : "1/1 Flying", Is(game, ghost));
        Assert.Equal("1/1 Flying", Ends(game, ghost));
    }

    [Fact]
    public void Kaya_Spirits_Justice_surveils_and_exiles_a_card_from_a_graveyard()
    {
        var game = Start(new Do("Dead|Spirit"));
        Grave(game, Creature("Dead", 4, 4)); Grave(game, "Shock", P1);
        var it = Enter(game, "Kaya, Spirits' Justice");
        Loyal(game, it, "[+1]");
        Turn(game, P0);
        Loyal(game, it, "[+2]");
        Assert.Equal(("2", "Dead", 6, "4/4 Flying"), (Scried(game, surveil: true), Zoned(game, Zone.Exile), Loyalty(game, it), Is(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData("Desert", Zone.Battlefield, 1)]
    [InlineData("Forest", Zone.Library, 1)]
    [InlineData("no", Zone.Library, 0)]
    public void Shefet_Monitor_brings_a_basic_land_or_Desert_as_it_is_cycled(string wants, Zone desert, int lands)
    {
        var game = Start(new Do(wants, yes: wants != "no"));
        var land = Shelve(game, "Desert");
        Shelve(game, "Taiga");
        Pay(game, Held(game, "Shefet Monitor"), "{3}{G}", "cycling");
        Assert.Equal((desert, lands, 1), (In(game, land), game.State.Battlefield.Count(), Hand(game)));
        if (wants == "no") return;
        Assert.DoesNotContain("Taiga", Of(game).Offers[0].Names);
        Assert.False(game.State.Battlefield.Single().Tapped);
        Assert.Equal("6/5", PT(game, Put(game, "Shefet Monitor")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Psychic_Surgery_exiles_one_of_the_top_two_as_an_opponent_shuffles(bool yes)
    {
        var game = Start();
        foreach (var i in Enumerable.Range(0, 6)) Put(game, Creature("Card" + i), P1, Zone.Library);
        Play(game, "Psychic Surgery", "{1}{U}");
        game.Shuffle(P0);
        Settle(game);
        Assert.Empty(Of(game).Asked);
        if (!yes) Say(game, "", "no");
        game.Shuffle(P1);
        var seen = game.P1().Library.Take(2).ToList();
        Settle(game);
        if (!yes)
        {
            Assert.Equal((0, Names(game, seen)), (game.P1().Exile.Count, Names(game, game.P1().Library.Take(2).OrderBy(seen.IndexOf))));
            return;
        }
        var gone = Assert.Single(game.P1().Exile);
        Assert.Equal((45, seen.Single(x => x != gone)), (Library(game, P1), game.P1().Library[0]));
        Assert.Contains(gone, seen);
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, "U")]
    [InlineData(false, Zone.Graveyard, "T")]
    public void Gustcloak_Savior_withdraws_a_blocked_creature(bool yes, Zone zone, string turned)
    {
        var game = Start(new Do(yes: yes));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Assert.Equal("3/4 Flying", Is(game, Play(game, "Gustcloak Savior", "{4}{W}")));
        Declare(game, mine, other);
        Blocks(game, (foe, mine));
        Assert.Equal((turned + "T", !yes), (Turned(game, mine, other), game.State.Object(mine).Attacking));
        Strike(game);
        Assert.Equal(($"{zone},{zone}", "20:18"), (Zones(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData(false, "untap", "T", "U")]
    [InlineData(true, "tap", "T", "U")]
    public void Sewer_veillance_Cam_taps_or_untaps_as_it_comes_and_goes(bool flash, string first, string then, string last)
    {
        var game = Start(new Do("Foe", says: "tap"));
        var foe = Foe(game);
        if (flash) Turn(game, P1);
        var it = As(game, "Sewer-veillance Cam", "{U}");
        Assert.Equal(then, Turned(game, foe));
        Say(game, "", "no");
        Say(game, "", first == "untap" ? "untap" : "Untap");
        Say(game, "target", "Foe");
        Pay(game, it, "{3}{U}");
        Assert.Equal((last, 2, Zone.Graveyard), (Turned(game, foe), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shimmering_Efreet_phasing_in_phases_a_creature_out(bool other)
    {
        var game = Start();
        var it = Play(game, "Shimmering Efreet", "{2}{U}");
        Assert.Equal("2/2 Flying,Phasing", Is(game, it));
        var foe = other ? Foe(game) : default;
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.False(Out(game, it));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.True(Out(game, it));
        if (other) Assert.False(Out(game, foe));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(!other, Out(game, it));
        if (!other) return;
        Assert.True(Out(game, foe));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.False(Out(game, foe));
    }

    [Fact]
    public void Talon_Gates_of_Madara_phase_a_creature_out_however_they_come()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = PlayLand(game, "Talon Gates of Madara");
        Assert.Equal((true, false, "C"), (Out(game, foe), Out(game, other), TapsFor(game, it)));
        Pool(game, "{1}");
        Assert.False(For(game, Held(game, Trick("{R}{R}")), "{1}"));
        Put(game, "Forest");
        As(game, Trick("{R}"), "");
        Assert.True(Tapped(game, it));

        Turn(game, P1);
        Say(game, "", "Other");
        var second = Held(game, "Talon Gates of Madara");
        Pay(game, second, "{4}");
        Assert.Equal((Zone.Battlefield, true), (In(game, second), Out(game, other)));
    }

    [Fact]
    public void King_of_the_Oathbreakers_phases_out_Spirits_aimed_at_by_spells_and_brings_ghosts()
    {
        var game = Start(null, new Do("King of the Oathbreakers"));
        var (ghost, bear, pinger) = (Mine(game, name: "Ghost", type: "Spirit"), Mine(game), Put(game, "Prodigal Sorcerer", P1));
        var it = Play(game, "King of the Oathbreakers", "{2}{W}{B}");
        Assert.Equal("3/3 Flying", Is(game, it));
        Use(game, pinger, by: P1);
        Assert.Equal((false, 1), (Out(game, it), Damage(game, it)));
        Cast(game, "Giant Growth", P1);
        Assert.Equal((true, false), (Out(game, it), Out(game, ghost)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((false, "1/1 White Creature Spirit"), (Out(game, it), Made(game)));
        var token = Tokens(game)[0].Id;
        Assert.Equal((true, "1/1 Flying"), (Tapped(game, token), Is(game, token)));
        Say(game, "", "Ghost", P1);
        Cast(game, "Giant Growth", P1);
        Say(game, "", "Mine", P1);
        Cast(game, "Giant Growth", P1);
        Assert.Equal((true, "5/5", false), (Out(game, ghost), PT(game, bear), Out(game, bear)));
    }

    [Fact]
    public void Parallax_Tide_exiles_lands_while_it_fades_and_gives_them_back()
    {
        var game = Start();
        var (forest, plains, bear) = (Lay(game, "tapped Forest")[0], Put(game, "Plains", P1), Foe(game));
        var it = Play(game, "Parallax Tide", "{2}{U}{U}");
        Assert.Equal(5, Counters(game, it, "fade"));
        Say(game, "", "Plains");
        Pay(game, it);
        Assert.Equal("Forest,Plains", Offer(game));
        Say(game, "", "Forest");
        Pay(game, it);
        Assert.Equal(("Exile,Exile", 3), (Zones(game, forest, plains), Counters(game, it, "fade")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "fade"));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", P0, P1), (Zones(game, forest, plains), game.State.Object(forest).Controller, game.State.Object(plains).Controller));
        var second = Enter(game, "Parallax Tide");
        Count(game, second, "fade", -5);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, second));
    }

    [Theory]
    [InlineData("P0", true, 2, 0)]
    [InlineData("P1", true, 0, 2)]
    [InlineData("P0", false, 0, 0)]
    public void Belbe_Corrupted_Observer_gives_mana_in_any_second_main_phase_after_an_opponents_loss(string whose, bool theirs, int mine, int other)
    {
        var game = Start();
        var it = Play(game, "Belbe, Corrupted Observer", "{B}{G}");
        Assert.Equal("2/2", PT(game, it));
        if (whose == "P1") Turn(game, P1);
        game.ChangeLife(theirs ? P1 : P0, -3, "test");
        Go(game, Step.Main2);
        var added = game.Log.OfType<ManaAdded>().Where(x => x.Source == it).ToList();
        Assert.Equal((mine, other), (added.Where(x => x.Player == P0).Sum(x => x.Amount), added.Where(x => x.Player == P1).Sum(x => x.Amount)));
        Assert.All(added, x => Assert.Null(x.Color));
    }

    [Theory]
    [InlineData("P0", "18:20", 7)]
    [InlineData("P0|Mine", "15:20", 5)]
    public void Angel_of_Salvation_prevents_five_damage_divided(string wants, string lives, int hurt)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game, 0, 9), Foe(game));
        Say(game, "left to A", wants == "P0" ? "5" : "2");
        Say(game, "left to Mine", "3");
        Turn(game, P1);
        var helper = Mine(game, name: "Priest", cost: "{W}");
        var it = As(game, "Angel of Salvation", "{6}{W}");
        Assert.Equal(("5/5 Flash,Flying", true), (Is(game, it), Tapped(game, helper)));
        Hit(game, foe, P0, 7);
        Hit(game, foe, mine, 8);
        Assert.Equal((lives, hurt + (wants == "P0" ? 1 : 0)), (Lives(game), Damage(game, mine)));
    }

    [Fact]
    public void Battering_Ram_bands_in_its_own_combat_and_breaks_Walls_that_block_it()
    {
        var game = Start();
        var (bear, wall) = (Mine(game), Foe(game, 0, 5, "Rampart", "Wall"));
        var it = Play(game, "Battering Ram", "{2}");
        Assert.Equal("1/1", Is(game, it));
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal("1/1", Is(game, it));
        Turn(game, P0);
        Go(game, Step.BeginCombat);
        Assert.Equal(("1/1 Banding", "2/2"), (Is(game, it), Is(game, bear)));
        Combat(game, Step.DeclareAttackers, [it]);
        Blocks(game, (wall, it));
        Go(game, Step.CombatDamage);
        Assert.Equal(Zone.Battlefield, In(game, wall));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Assert.Equal((Zone.Graveyard, "1/1"), (In(game, wall), Is(game, it)));
    }

    [Fact]
    public void Murk_Dwellers_strike_harder_unblocked_until_the_combat_ends()
    {
        var game = Start();
        var it = Play(game, "Murk Dwellers", "{3}{B}");
        var foe = Foe(game, 0, 9);
        Declare(game, it);
        Blocks(game);
        Assert.Equal("4/2", PT(game, it));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal(("20:16", "2/2"), (Lives(game), PT(game, it)));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Blocks(game, (foe, it));
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Cavalry_Pegasus_lifts_attacking_Humans()
    {
        var game = Start();
        var (man, idle, bear) = (Mine(game, type: "Human"), Mine(game, name: "Idle", type: "Human"), Mine(game, name: "Bear"));
        var it = Play(game, "Cavalry Pegasus", "{1}{W}");
        Declare(game, it, man, bear);
        Assert.Equal("1/1 Flying; 2/2 Flying; 2/2; 2/2", Is(game, it, man, idle, bear));
        Assert.Equal("2/2", Ends(game, man));
    }

    [Fact]
    public void Frenzied_Gorespawn_goads_and_gives_menace_to_what_attacks_an_opponent()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine, idle) = (Foe(game), Foe(game, name: "Other"), Mine(game), Mine(game, name: "Idle"));
        var it = Play(game, "Frenzied Gorespawn", "{3}{B}{R}");
        Assert.Equal("4/4", Is(game, it));
        Declare(game, mine, it);
        Assert.Equal("2/2 Menace; 4/4 Menace; 2/2", Is(game, mine, it, idle));
        Assert.Equal("", Blocks(game, (foe, mine)));
        Assert.Equal("2/2", Ends(game, mine));
        Assert.Equal("Foe", Declare(game));
        Assert.Equal("2/2", Is(game, foe));
        _ = other;
    }

    [Fact]
    public void Dreadhorde_Invasion_amasses_and_its_great_Zombie_links_life()
    {
        var game = Start();
        Play(game, "Dreadhorde Invasion", "{1}{B}");
        var big = Mine(game, 6, 6, "Big", "Zombie");
        Turn(game, P0, Step.Upkeep, Step.Main1);
        var army = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("19:20", "1/1 Black Creature Army Zombie"), (Lives(game), Looks(game, army)));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(("18:20", "2/2", 1), (Lives(game), PT(game, army), Tokens(game).Count));
        Count(game, army, "+1/+1", 3);
        Declare(game, army, big);
        Assert.Equal("5/5; 6/6", Is(game, army, big));
        Strike(game);
        Go(game, Step.Main2);
        Count(game, army, "+1/+1", 1);
        game.Emit(new Untapped(army));
        Declare(game, army);
        Assert.Equal("6/6 Lifelink", Is(game, army));
        Assert.Equal("6/6", Ends(game, army));
    }

    [Fact]
    public void MacCready_hides_the_small_and_taxes_the_great()
    {
        var game = Start();
        var (small, big, foe, four) = (Mine(game), Mine(game, 3, 3, "Big"), Foe(game, 3, 3), Foe(game, 4, 4, "Four"));
        var it = Play(game, "MacCready, Lamplight Mayor", "{W}{B}");
        Declare(game, small, big, it);
        Assert.Equal("2/2 Skulk; 3/3; 1/3 Skulk", Is(game, small, big, it));
        Assert.Equal("Foe", Blocks(game, (four, small), (foe, big)));
        Assert.Equal("2/2", Ends(game, small));
        Declare(game, foe);
        Assert.Equal("20:20", Lives(game));
        Strike(game);
        Go(game, Step.Main2);
        var before = Life(game);
        Declare(game, four);
        Assert.Equal($"{before + 2}:18", Lives(game));
    }

    [Theory]
    [InlineData(true, "3/3 Crew,FirstStrike,Flying")]
    [InlineData(false, "3/3 Crew,Flying")]
    public void Gearshift_Ace_gives_first_strike_to_what_it_crews(bool ace, string looks)
    {
        var game = Start(new Do(ace ? "Gearshift Ace" : "Mine"));
        var (copter, other, mine) = (Put(game, "Smuggler's Copter"), Put(game, "Cultivator's Caravan"), Mine(game));
        game.Emit(new Tapped(other));
        var it = Play(game, "Gearshift Ace", "{1}{W}");
        Assert.Equal("2/1 FirstStrike", Is(game, it));
        Say(game, "", ace ? "Gearshift Ace" : "Mine");
        Pay(game, copter, "", "crew");
        Assert.Equal((ace ? "T" : "U", looks, false), (Turned(game, it), Is(game, copter), Has(game, other, "FirstStrike")));
        Turn(game, P1);
        Assert.False(Has(game, copter, "FirstStrike"));
        _ = mine;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Talruum_Champion_takes_first_strike_from_what_it_fights(bool blocks)
    {
        var game = Start();
        var (foe, other) = (Foe(game, 3, 3, keywords: "FirstStrike"), Foe(game, 3, 3, "Other", keywords: "FirstStrike"));
        var it = Play(game, "Talruum Champion", "{4}{R}");
        if (blocks) Turn(game, P1);
        Declare(game, blocks ? foe : it);
        Blocks(game, blocks ? (it, foe) : (foe, it));
        Assert.Equal("3/3 FirstStrike; 3/3; 3/3 FirstStrike", Is(game, it, foe, other));
        Strike(game);
        Assert.Equal((0, Zone.Graveyard), (Damage(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Klaw_Master_of_Sound_steals_a_card_and_cannot_be_destroyed_once_it_is_played(bool land)
    {
        var game = Start();
        var it = Play(game, "Klaw, Master of Sound", "{2}{B}");
        Assert.Equal("3/3 Deathtouch", Is(game, it));
        var card = Top(game, land ? Named("Island") : Creature("Ox", cost: "{W}{U}"), P1);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((Zone.Exile, true, true, false), (In(game, card), game.State.Object(card).FaceDown, game.State.Object(card).IsKnownTo(P0), game.State.Object(card).IsKnownTo(P1)));
        Go(game, Step.Main2);
        As(game, Creature("Mine", cost: "{1}"), "{1}");
        Assert.Equal("3/3 Deathtouch", Is(game, it));
        if (land) Land(game, card);
        else As(game, card, "{R}{R}");
        Assert.Equal((Zone.Battlefield, "3/3 Deathtouch,Indestructible"), (In(game, card), Is(game, it)));
        Assert.Equal("3/3 Deathtouch", Ends(game, it));
    }

    [Fact]
    public void Aang_the_Last_Airbender_airbends_and_links_life_with_a_Lesson()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{4}{W}");
        Lay(game, "tapped Forest");
        var it = Play(game, "Aang, the Last Airbender", "{3}{W}");
        Assert.Equal(("3/2 Flying", Zone.Exile, "Foe"), (Is(game, it), In(game, foe), Offer(game)));
        Assert.False(For(game, foe, "{4}{W}"));
        Spell(game, "{1}");
        Assert.Equal("3/2 Flying", Is(game, it));
        As(game, Of("Study", "Sorcery", "Lesson"), "{1}");
        Assert.Equal("3/2 Flying,Lifelink", Is(game, it));
        Assert.Equal("3/2 Flying", Ends(game, it));
        Assert.False(For(game, foe, "{1}", by: P1));
        As(game, foe, "{2}", by: P1);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Temmet_Naktamuns_Will_loots_as_you_attack_and_strengthens_Zombies_with_each_draw()
    {
        var game = Start();
        var (zombie, bear, foe) = (Mine(game, type: "Zombie"), Mine(game, name: "Bear"), Foe(game, type: "Zombie"));
        var it = Play(game, "Temmet, Naktamun's Will", "{2}{W}{U}{B}");
        Assert.Equal("4/4 Menace,Vigilance", Is(game, it));
        Draws(game, 1, P1);
        Assert.Equal("4/4", PT(game, it));
        Declare(game, bear);
        Assert.Equal((0, 1, "5/5 3/3 2/2 2/2"), (Hand(game), Buried(game), PTs(game, it, zombie, bear, foe)));
        Draws(game, 2);
        Assert.Equal("7/7 5/5 2/2 2/2", PTs(game, it, zombie, bear, foe));
        Turn(game, P1);
        Assert.Equal("4/4 2/2", PTs(game, it, zombie));
    }

    [Theory]
    [InlineData(3, "3/3 4/3 2/2")]
    [InlineData(2, "2/2 3/2 2/2")]
    public void Karlov_Watchdog_guards_against_unmasking_and_strengthens_a_pack_of_three(int attackers, string sizes)
    {
        var game = Start();
        var it = Play(game, "Karlov Watchdog", "{3}{W}");
        Assert.Equal("3/2 Vigilance", Is(game, it));
        var (idle, foe) = (Mine(game, name: "Idle"), Foe(game));
        var pack = Enumerable.Range(0, 3).Select(i => Mine(game, name: "Dog" + i)).ToArray();
        Turn(game, P1);
        var hidden = As(game, "Broodhatch Nantuko", "{3}", "face down", P1);
        bool Unmasks()
        {
            Pool(game, "{2}{G}", P1);
            game.Emit(new PriorityGiven(P1));
            return game.LegalActions(P1).OfType<TurnFaceUp>().Any(x => x.Permanent == hidden);
        }
        Assert.True(Unmasks());
        Turn(game, P0);
        Assert.False(Unmasks());
        Declare(game, pack[..attackers]);
        Assert.Equal(sizes, PTs(game, idle, it, foe));
        Turn(game, P1);
        Assert.Equal("2/2 3/2 2/2", PTs(game, idle, it, foe));
    }

    [Fact]
    public void Fervent_Champion_urges_another_Knight_and_is_cheaply_equipped()
    {
        var game = Start(new Do("Knight"));
        var (knight, idle, bear) = (Mine(game, name: "Knight", type: "Knight"), Mine(game, name: "Idle", type: "Knight"), Mine(game));
        var it = Play(game, "Fervent Champion", "{R}");
        Assert.Equal("1/1 FirstStrike,Haste", Is(game, it));
        var sword = Put(game, "Greatsword");
        Say(game, "", "Fervent Champion");
        Pool(game, "");
        Use(game, sword, "equip");
        Assert.Equal((it, 20), (On(game, sword).Value, game.P0().Pool.Total));
        Say(game, "", "Mine");
        Pool(game, "{3}");
        game.Take(Abilities(game, sword).Single(), P0);
        Settle(game);
        Assert.Equal((bear, 0), (On(game, sword).Value, game.P0().Pool.Total));
        Say(game, "", "Knight");
        Declare(game, it, knight, bear);
        Assert.Equal("1/1 3/2 2/2 5/2", PTs(game, it, knight, idle, bear));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, knight));
    }

    [Fact]
    public void Crown_of_Doom_strengthens_who_attacks_its_controller_and_passes_on()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var jace = Enter(game, "Jace Beleren");
        var it = Play(game, "Crown of Doom", "{3}");
        Declare(game, mine);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{2}"));
        Declare(game, foe);
        Assert.Equal("4/2", PT(game, foe));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, TargetRef.Of(jace))));
        Settle(game);
        Assert.Equal("4/2", PT(game, foe));
        Turn(game, P0);
        Pay(game, it, "{2}");
        Assert.Equal(P1, game.State.Object(it).Controller);
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal("4/2", PT(game, mine));
    }

    [Fact]
    public void Duskana_the_Rage_Mother_draws_for_and_strengthens_two_twos()
    {
        var game = Start();
        var (mine, grown, big, foe) = (Mine(game), Mine(game, name: "Grown"), Mine(game, 3, 2, "Big"), Foe(game));
        Count(game, grown, "+1/+1", 1);
        var it = Play(game, "Duskana, the Rage Mother", "{2}{R}{G}{W}");
        Assert.Equal((2, "5/5"), (Hand(game), PT(game, it)));
        Declare(game, mine, grown, big, it);
        Assert.Equal("5/5 6/6 3/2 5/5", PTs(game, mine, grown, big, it));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("2/2 2/2", PTs(game, mine, foe));
    }

    [Fact]
    public void Somberwald_Alpha_strengthens_the_blocked_and_gives_trample()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe, second) = (Mine(game), Mine(game, name: "Other"), Foe(game), Foe(game, name: "Second"));
        var it = Play(game, "Somberwald Alpha", "{3}{G}");
        Pay(game, it, "{1}{G}");
        Assert.Equal("2/2 Trample", Is(game, mine));
        Declare(game, mine, other, it);
        Blocks(game, (foe, mine), (second, mine));
        Assert.Equal("3/3 2/2 3/2", PTs(game, mine, other, it));
        Assert.Equal("2/2", Ends(game, mine));
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Assert.Equal("2/2 2/2", PTs(game, mine, foe));
    }

    [Fact]
    public void Momo_Friendly_Flier_cheapens_the_first_flier_of_your_turn_and_grows_with_each()
    {
        var game = Start();
        var it = Play(game, "Momo, Friendly Flier", "{W}");
        Assert.Equal("1/1 Flying", Is(game, it));
        ObjectId Bird(string name, string type = "Bird", string keywords = "Flying", PlayerId? of = null) => Held(game, Body(name, type: type, cost: "{1}{W}", keywords: keywords), of);
        Assert.False(For(game, Bird("Lemur", "Lemur"), "{W}"));
        Assert.False(For(game, Bird("Walker", keywords: ""), "{W}"));
        As(game, Bird("First"), "{W}");
        Assert.Equal("2/2", PT(game, it));
        Assert.False(For(game, Bird("Second"), "{W}"));
        As(game, Bird("Third"), "{1}{W}");
        Come(game, Creature("Ox"));
        Come(game, Body("Theirs", keywords: "Flying"), P1);
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Territorial_Gorger_grows_once_for_each_gain_of_energy()
    {
        var game = Start();
        var it = Play(game, "Territorial Gorger", "{3}{R}");
        Assert.Equal("2/2 Trample", Is(game, it));
        game.Emit(new EnergyChanged(P1, 2));
        Settle(game);
        Assert.Equal("2/2", PT(game, it));
        Cast(game, "Attune with Aether");
        Assert.Equal((2, "4/4"), (game.P0().Energy, PT(game, it)));
        Cast(game, "Attune with Aether");
        Assert.Equal("6/6", PT(game, it));
        Assert.Equal("2/2 Trample", Ends(game, it));
    }

    [Fact]
    public void Dusty_Parlor_puts_counters_for_enchantment_spells_and_Secret_Arcade_makes_all_enchantments()
    {
        var game = Start(new Do("Mine"));
        var (mine, stone, land, foe) = (Mine(game), Stone(game), Lay(game, "tapped Forest")[0], Foe(game));
        var room = Held(game, "Secret Arcade // Dusty Parlor");
        Assert.False(For(game, room, "{1}{W}"));
        Half(game, room, "{2}{W}", back: true);
        Assert.Equal(0, Counters(game, mine));
        Spell(game, "{3}", "Enchantment");
        Assert.Equal(3, Counters(game, mine));
        Spell(game, "{2}", "Artifact");
        Say(game, "", "");
        Spell(game, "{1}", "Enchantment");
        Assert.Equal((3, "Artifact"), (Counters(game, mine), string.Join(" ", Now(game, stone).Types)));
        Pool(game, "{4}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Settle(game);
        string Kinds(ObjectId id) => string.Join(" ", Now(game, id).Types.Order());
        Assert.Equal(("Artifact Enchantment", "Creature Enchantment", "Land", "Creature"), (Kinds(stone), Kinds(mine), Kinds(land), Kinds(foe)));
        Say(game, "", "Mine");
        Spell(game, "{2}", "Artifact");
        Spell(game, "{2}", "Sorcery");
        Assert.Equal(5, Counters(game, mine));
    }

    [Fact]
    public void Secret_Arcade_is_cast_alone_too()
    {
        var game = Start();
        var stone = Stone(game);
        Half(game, Held(game, "Secret Arcade // Dusty Parlor"), "{4}{W}");
        Assert.Contains("Enchantment", Now(game, stone).Types);
    }

    /// <summary>The next turn, this player's, from its untap step to its first main phase, when this many spells were cast in the one before.</summary>
    static void Dawn(Game game, PlayerId player, int spells)
    {
        typeof(Game).GetField("_spellsLastTurn", Hidden).SetValue(game, spells);
        Turn(game, player, Step.Untap, Step.Upkeep, Step.Main1);
    }

    static CardDefinition Legend(string name, string type = "Bear") => Creature(name, type: type) with { Supertypes = ["Legendary"] };

    /// <summary>This creature is declared as an attacker of this planeswalker.</summary>
    static void Assault(Game game, ObjectId attacker, ObjectId walker)
    {
        var whose = game.State.Object(attacker).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, whose));
        game.Emit(new AttackersDeclared(whose, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(walker))));
        Settle(game);
    }

    static void Mills(Game game, string cards, PlayerId whose)
    {
        Deck(game, cards, whose);
        Say(game, "Choose a target", whose == P0 ? "P0" : "P1|Mine|Other|Third", game.State.ActivePlayer);
        Cast(game, "Tome Scour", game.State.ActivePlayer);
    }

    [Fact]
    public void Vincent_Valentine_grows_by_their_fallen_and_turns_into_Galian_Beast()
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Vincent Valentine // Galian Beast", "{2}{B}{B}");
        Dies(game, mine);
        Assert.Equal(0, Counters(game, it));
        Count(game, foe, "+1/+1", 2);
        Dies(game, foe);
        Assert.Equal("6/6", PT(game, it));
        Say(game, "", "no");
        Declare(game, it);
        Assert.Equal("6/6", Is(game, it));
        Strike(game);
        Go(game, Step.Main2);
        game.Emit(new Untapped(it));
        Say(game, "", "yes");
        Declare(game, it);
        Assert.Equal(("7/6 Lifelink,Trample", "Werewolf Beast"), (Is(game, it), string.Join(" ", Now(game, it).Subtypes.OrderByDescending(x => x))));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, true, "2/2"), (In(game, it), Tapped(game, it), Is(game, it)));
    }

    [Fact]
    public void Kratos_Stoic_Father_gathers_experience_from_Gods_and_shares_it_at_the_end_step()
    {
        var game = Start(new Do("Mine"));
        var (mine, god, theirs) = (Mine(game), Mine(game, name: "God", type: "God"), Foe(game, type: "God"));
        var it = Play(game, "Kratos, Stoic Father", "{2}{R}{W}");
        Assert.Equal("4/4", PT(game, it));
        int Experience() => game.P0().CountersOf("experience");
        Declare(game, mine);
        Assert.Equal(0, Experience());
        Strike(game);
        Go(game, Step.Main2);
        Declare(game, it, god);
        Assert.Equal(1, Experience());
        Strike(game);
        Dies(game, theirs);
        Dies(game, god);
        Assert.Equal(3, Experience());
        Go(game, Step.End);
        Assert.Equal(3, Counters(game, mine));
        Turn(game, P1, Step.End);
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Zimone_Paradox_Sculptor_grows_two_creatures_and_doubles_counters()
    {
        var game = Start(new Do("Mine|Other"));
        var (mine, other, third, foe, stone) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third"), Foe(game), Stone(game));
        var it = Play(game, "Zimone, Paradox Sculptor", "{2}{G}{U}");
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal("0,0", Counted(game, "+1/+1", mine, other));
        Turn(game, P0);
        Go(game, Step.BeginCombat);
        Assert.Equal(("1,1,0,0", "Mine,Other,Third,Zimone, Paradox Sculptor"), (Counted(game, "+1/+1", mine, other, third, foe), Offer(game)));
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "flying", 1);
        Count(game, stone, "charge", 3);
        Say(game, "", "Mine|Stone");
        Pay(game, it, "{G}{U}{T}");
        Assert.Equal((4, 2, 6, 1), (Counters(game, mine), Counters(game, mine, "flying"), Counters(game, stone, "charge"), Counters(game, other)));
        Assert.DoesNotContain("Foe", Offer(game));
    }

    [Fact]
    public void Katsumasa_the_Animator_gives_artifacts_life_and_counters()
    {
        var game = Start(new Do("Stone|Smuggler's Copter|Third"));
        var (stone, ship, third, fourth, theirs) = (Stone(game), Put(game, "Smuggler's Copter"), Stone(game, name: "Third"), Stone(game, name: "Fourth"), Stone(game, P1, "Theirs"));
        var golem = Put(game, Creature("Golem") with { Types = ["Artifact", "Creature"] }, P0);
        var it = Play(game, "Katsumasa, the Animator", "{2}{U}{U}");
        Assert.Equal("3/3 Flying", Is(game, it));
        Pay(game, it, "{2}{U}");
        Assert.Equal(("1/1 Colorless Artifact Creature", "1/1 Flying"), (Looks(game, stone), Is(game, stone)));
        Assert.Equal("Fourth,Smuggler's Copter,Stone,Third", Offer(game));
        Say(game, "", "Smuggler's Copter");
        Pay(game, it, "{2}{U}");
        Assert.Equal("3/3", PT(game, ship));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
        Assert.Equal(0, Counters(game, stone));
        Say(game, "", "Stone|Third|Theirs|Fourth");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("1,1,1,0,0,0", "Fourth,Smuggler's Copter,Stone,Theirs,Third"), (Counted(game, "+1/+1", stone, third, theirs, fourth, ship, golem), Offer(game)));
        Say(game, "", "Stone");
        Pay(game, it, "{2}{U}");
        Assert.Equal("2/2", PT(game, stone));
    }

    [Theory]
    [InlineData("put", 2, 2, 2)]
    [InlineData("remove", 0, 1, 1)]
    public void Sigurd_Jarl_of_Ravensthorpe_boasts_over_a_Saga_and_grows_another(string way, int lore, int knights, int grown)
    {
        var game = Start(new Do("Mine|History of Benalia", says: way));
        var mine = Mine(game);
        var it = Play(game, "Sigurd, Jarl of Ravensthorpe", "{R}{G}{W}");
        Assert.Equal("3/3 Lifelink,Trample,Vigilance", Is(game, it));
        var saga = Come(game, Named("History of Benalia"));
        Assert.Equal((1, 1, 1), (Counters(game, saga, "lore"), Counters(game, mine), Tokens(game).Count));
        Come(game, Named("History of Benalia"), P1);
        Count(game, it, "+1/+1", 1);
        Assert.Equal(1, Counters(game, mine));
        Assert.False(Offered(game, it, "{1}"));
        Declare(game, it);
        Pay(game, it, "{1}");
        Assert.Equal((lore, knights, grown), (Counters(game, saga, "lore"), Tokens(game).Count, Counters(game, mine)));
        Assert.False(Offered(game, it, "{1}"));
        Assert.DoesNotContain("Sigurd", Of(game).Offers.Last(x => x.Names.Contains("Mine")).Names);
    }

    [Theory]
    [InlineData(0, "{U}", "0,0,0")]
    [InlineData(2, "{2}{U}", "1,1,0")]
    public void Blitzball_Stadium_supports_x_and_sends_a_creature_to_the_goal(int x, string mana, string counters)
    {
        var game = Start(new Do("Mine|Other"));
        var (mine, other, third, foe) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third"), Foe(game));
        var it = As(game, "Blitzball Stadium", mana);
        Assert.Equal(counters, Counted(game, "+1/+1", mine, other, third));
        Count(game, mine, "+1/+1", 2); Count(game, mine, "flying", 1);
        Say(game, "", "Mine");
        Pay(game, it, "{3}{T}");
        Declare(game, mine, other);
        Assert.Equal("Foe", Blocks(game, (foe, mine), (foe, other)));
        Strike(game);
        Assert.Equal((2, 16 - Counters(game, mine) + 2), (Hand(game), Life(game, P1)));
        Hit(game, other, P1, 1);
        Assert.Equal(2, Hand(game));
        Turn(game, P1);
        Hit(game, mine, P1, 1);
        Assert.Equal((2, x), (Hand(game), x));
    }

    [Fact]
    public void Jenny_Flint_rewards_sacrificed_Clues_and_Food_trains_and_brings_her_partner()
    {
        var game = Start(new Do("P0|Mine"));
        var vastra = Shelve(game, "Madame Vastra");
        var (mine, big, toolkit) = (Mine(game), Mine(game, 3, 3, "Big"), Put(game, "Agent's Toolkit"));
        var (pie, stone, theirs) = (Put(game, Food(), P0), Stone(game), Put(game, Food("Theirs"), P1));
        Say(game, "move", "no");
        var it = Play(game, "Jenny Flint", "{1}{U}{R}");
        Assert.Equal(("2/2 FirstStrike", Zone.Hand), (Is(game, it), In(game, vastra)));
        Pay(game, toolkit, "{2}");
        Assert.Equal((1, "Big,Mine"), (Counters(game, mine), Offer(game)));
        Sacrifices(game, pie);
        Sacrifices(game, stone);
        Sacrifices(game, theirs, P1);
        Assert.Equal((2, 0), (Counters(game, mine), Counters(game, it)));
        Count(game, mine, "+1/+1", -2);
        Declare(game, it, mine);
        Assert.Equal(0, Counters(game, it));
        Strike(game);
        Go(game, Step.Main2);
        game.Emit(new Untapped(it));
        Declare(game, it, big);
        Assert.Equal(1, Counters(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kellan_Joins_Up_plots_a_card_and_grows_all_as_a_legend_enters(bool yes)
    {
        var game = Start(new Do("Ox", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var (ox, _, _) = (Held(game, Creature("Ox", cost: "{2}{R}")), Held(game, Creature("Elk", cost: "{3}{R}")), Held(game, "Forest"));
        Held(game, Creature("Cow"));
        var it = Play(game, "Kellan Joins Up", "{G}{W}{U}");
        Assert.Equal((yes ? Zone.Exile : Zone.Hand, yes ? "Cow,Ox" : null), (In(game, ox), Offer(game)));
        Assert.False(For(game, ox, ""));
        Turn(game, P1);
        Turn(game, P0);
        if (yes) As(game, ox, "");
        else Assert.False(For(game, ox, ""));
        Assert.Equal(0, Counters(game, mine));
        var legend = Come(game, Legend("Hero"));
        Come(game, Legend("Villain"), P1);
        Come(game, Thing("Crown", "{1}", "Artifact") with { Supertypes = ["Legendary"] });
        Assert.Equal("1,1,0", Counted(game, "+1/+1", mine, legend, foe));
    }

    [Fact]
    public void Wizard_Class_draws_at_level_two_and_grows_creatures_at_level_three()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Wizard Class", "{U}");
        for (var i = 0; i < 9; i++) Held(game, "Island");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(9, Hand(game));
        Assert.False(Offered(game, it, "{4}{U}", "level 3"));
        OnlyAsASorcery(game, it, "{2}{U}", "level 2");
        Pay(game, it, "{2}{U}", "level 2");
        Assert.Equal((11, 0), (Hand(game), Counters(game, mine)));
        Pay(game, it, "{4}{U}", "level 3");
        Assert.Equal(11, Hand(game));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((2, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void Piper_Wright_investigates_by_damage_and_grows_creatures_with_Clues()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Piper Wright, Publick Reporter", "{1}{U}");
        Assert.Equal("1/2", PT(game, it));
        Hit(game, it, P1, 3, combat: false);
        Assert.Empty(Tokens(game));
        Hit(game, it, P1, 3);
        Assert.Equal(("Clue,Clue,Clue", 0), (Names(game, Tokens(game).Select(x => x.Id)), Counters(game, mine)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 2, 1), (Counters(game, mine), Tokens(game).Count, Hand(game)));
        Sacrifices(game, Stone(game));
        Assert.Equal(1, Counters(game, mine));
        Sacrifices(game, Tokens(game)[0].Id);
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Sunrise_Cavalier_brings_the_day_and_grows_creatures_at_each_change()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Sunrise Cavalier", "{1}{R}{W}");
        Assert.Equal(("3/3 Haste,Trample", "Day", 0), (Is(game, it), game.State.DayNight, Counters(game, mine)));
        Dawn(game, P1, 1);
        Assert.Equal(("Day", 0), (game.State.DayNight, Counters(game, mine)));
        Dawn(game, P0, 0);
        Assert.Equal(("Night", 1), (game.State.DayNight, Counters(game, mine)));
        Enter(game, "Sunrise Cavalier");
        Assert.Equal("Night", game.State.DayNight);
        Dawn(game, P1, 2);
        Assert.Equal(("Day", 3), (game.State.DayNight, Counters(game, mine)));
    }

    [Fact]
    public void Scurry_of_Squirrels_grows_a_creature_as_it_connects_and_has_no_other_opponent_for_its_myriads()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Scurry of Squirrels", "{2}{G}");
        Assert.Equal("2/2", PT(game, it));
        Declare(game, it, mine);
        Assert.Empty(Tokens(game));
        Blocks(game);
        Strike(game);
        Assert.Equal(("1,0,0", "20:16", "Mine,Scurry of Squirrels"), (Counted(game, "+1/+1", mine, it, foe), Lives(game), Offer(game)));
    }

    [Fact]
    public void Bat_Colony_releases_a_Bat_for_each_Cave_that_paid_and_grows_creatures_with_more_Caves()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Lay(game, "2 Hidden Courtyard, Plains");
        foreach (var land in game.State.Battlefield.ToList()) game.Emit(new Untapped(land.Id));
        As(game, "Bat Colony", "");
        Assert.Equal("1/1 Black Creature Bat, 1/1 Black Creature Bat", Made(game));
        Assert.Equal("1/1 Flying", Is(game, Tokens(game)[0].Id));
        Assert.Equal(0, Counters(game, mine));
        PlayLand(game, "Hidden Courtyard");
        Come(game, Named("Forest"));
        Come(game, Named("Hidden Courtyard"), P1);
        Assert.Equal(1, Counters(game, mine));
        Assert.Empty(Made(Cleared(), P0));
    }

    /// <summary>A game in which Bat Colony was cast without a Cave.</summary>
    static Game Cleared()
    {
        var game = Start();
        Play(game, "Bat Colony", "{2}{W}");
        return game;
    }

    [Fact]
    public void Advocate_of_the_Beast_grows_a_Beast_at_your_end_step()
    {
        var game = Start();
        var (mine, beast, second, foe) = (Mine(game), Mine(game, name: "Beast", type: "Beast"), Mine(game, name: "Second", type: "Beast"), Foe(game, type: "Beast"));
        Assert.Equal("2/3", PT(game, Play(game, "Advocate of the Beast", "{2}{G}")));
        Say(game, "", "Second");
        Turn(game, P1, Step.End);
        Assert.Equal(0, Counters(game, second));
        Turn(game, P0, Step.End);
        Assert.Equal(("0,0,1,0", "Beast,Second"), (Counted(game, "+1/+1", mine, beast, second, foe), Offer(game)));
    }

    [Fact]
    public void Invasion_of_Gobakhan_takes_a_card_hostage_and_becomes_Lightshield_Array()
    {
        var game = Start(new Do("Ox"));
        var (mine, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        var (ox, plains) = (Held(game, Creature("Ox", cost: "{1}{W}"), P1), Held(game, "Plains", P1));
        Held(game, "Shock", P1);
        var it = Play(game, "Invasion of Gobakhan // Lightshield Array", "{1}{W}");
        Assert.Equal((3, Zone.Exile, "Ox,Shock", true), (Counters(game, it, "defense"), In(game, ox), Offer(game), game.State.Object(plains).IsKnownTo(P0)));
        Turn(game, P1);
        Assert.False(For(game, ox, "{2}{W}", by: P1));
        Assert.False(For(game, ox, "{3}{W}"));
        As(game, ox, "{3}{W}", by: P1);
        Assert.Equal(P1, game.State.Object(ox).Controller);
        Turn(game, P0);
        Count(game, it, "defense", -3);
        Assert.Equal((Zone.Battlefield, "White Enchantment"), (In(game, it), Looks(game, it)));
        Declare(game, mine);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal("1,0,0", Counted(game, "+1/+1", mine, idle, foe));
        Turn(game, P1);
        Declare(game, foe);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal("1,0,0", Counted(game, "+1/+1", mine, idle, foe));
        Pay(game, it);
        var late = Come(game, Creature("Late"));
        Assert.Equal((Zone.Graveyard, "3/3 Hexproof,Indestructible; 2/2 Hexproof,Indestructible; 2/2; 2/2"), (In(game, it), Is(game, mine, idle, foe, late)));
        Assert.Equal("3/3", Ends(game, mine));
    }

    [Fact]
    public void Armory_of_Iroas_grows_its_wearer_with_each_attack()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Armory of Iroas", "{2}");
        Say(game, "", "Mine");
        Pay(game, it, "{2}");
        Assert.Equal(mine, On(game, it));
        Declare(game, mine, other);
        Assert.Equal("1,0", Counted(game, "+1/+1", mine, other));
        Strike(game);
        Go(game, Step.Main2);
        game.Emit(new Untapped(mine)); game.Emit(new Untapped(other));
        Say(game, "", "Other");
        Pay(game, it, "{2}");
        Declare(game, mine, other);
        Assert.Equal("1,1", Counted(game, "+1/+1", mine, other));
    }

    [Fact]
    public void Case_of_the_Pilfered_Proof_grows_Detectives_and_adds_Clues_once_solved()
    {
        var game = Start();
        var it = Play(game, "Case of the Pilfered Proof", "{1}{W}");
        CardDefinition Sleuth(string name) => Creature(name, type: "Detective");
        var first = Come(game, Sleuth("First"));
        var ox = Come(game, Creature("Ox"));
        Assert.Equal("1,0", Counted(game, "+1/+1", first, ox));
        var theirs = Come(game, Sleuth("Theirs"), P1);
        Come(game, Sleuth("Second"));
        Go(game, Step.End);
        Cast(game, "Raise the Alarm");
        Assert.Equal((2, 0), (Tokens(game).Count, Counters(game, theirs)));
        Turn(game, P0);
        var hidden = As(game, "Granite Witness", "{3}", "face down");
        Assert.Equal(0, Counters(game, hidden));
        Pool(game, "{W}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == hidden), P0);
        Settle(game);
        Assert.Equal(1, Counters(game, hidden));
        Turn(game, P1, Step.End);
        Cast(game, "Raise the Alarm");
        Assert.Equal(4, Tokens(game).Count);
        Turn(game, P0, Step.End);
        Cast(game, "Raise the Alarm");
        Assert.Equal((7, 1), (Tokens(game).Count, On(game, "Clue")));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(2, Tokens(game, P1).Count);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    public void Legate_Lanius_decimates_and_grows_by_their_sacrifices(int creatures, int given)
    {
        var game = Start();
        var mine = Mine(game);
        for (var i = 0; i < creatures; i++) Foe(game, name: "Foe" + i);
        var stone = Stone(game, P1);
        var it = Play(game, "Legate Lanius, Caesar's Ace", "{2}{B}{R}");
        Assert.Equal((creatures - given, $"{2 + given}/{2 + given}"), (game.State.Battlefield.Count(x => x.Controller == P1) - 1, PT(game, it)));
        Sacrifices(game, stone, P1);
        Sacrifices(game, mine);
        Assert.Equal(given, Counters(game, it));
    }

    [Fact]
    public void Vadrik_Astral_Archmage_grows_as_day_and_night_change_and_cheapens_spells_by_his_power()
    {
        var game = Start();
        var it = Play(game, "Vadrik, Astral Archmage", "{1}{U}{R}");
        Assert.Equal(("1/2", "Day"), (PT(game, it), game.State.DayNight));
        var trick = Held(game, Trick("{3}{R}"));
        Assert.Equal((false, true), (For(game, trick, "{1}{R}"), For(game, trick, "{2}{R}")));
        Dawn(game, P1, 0);
        Assert.Equal(("2/3", "Night"), (PT(game, it), game.State.DayNight));
        Dawn(game, P0, 2);
        Assert.Equal(("3/4", "Day"), (PT(game, it), game.State.DayNight));
        Assert.False(For(game, trick, ""));
        Assert.False(For(game, Held(game, Creature("Ox", cost: "{3}{R}")), "{2}{R}"));
        As(game, trick, "{R}");
    }

    [Theory]
    [InlineData("Warrior", 2, 1)]
    [InlineData("Bear", 2, 0)]
    [InlineData("Warrior", 0, 0)]
    public void Paired_Tactician_grows_once_beside_other_Warriors(string type, int others, int counters)
    {
        var game = Start();
        var pack = new[] { Mine(game, name: "One", type: type), Mine(game, name: "Two", type: type) };
        var it = Play(game, "Paired Tactician", "{2}{W}");
        Assert.Equal("3/2", PT(game, it));
        Declare(game, [it, .. pack.Take(others)]);
        Assert.Equal(counters, Counters(game, it));
        Strike(game);
        Go(game, Step.Main2);
        foreach (var x in pack) game.Emit(new Untapped(x));
        Declare(game, pack);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Arcbound_Crusher_grows_with_each_artifact_and_leaves_its_counters()
    {
        var game = Start();
        var golem = Put(game, Creature("Golem") with { Types = ["Artifact", "Creature"] }, P0);
        var it = Play(game, "Arcbound Crusher", "{4}");
        Assert.Equal("1/1 Trample", Is(game, it));
        Come(game, Thing("Stone", "{1}", "Artifact"));
        Come(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Come(game, Creature("Ox"));
        Assert.Equal("3/3", PT(game, it));
        Dies(game, it);
        Assert.Equal(3, Counters(game, golem));
    }

    [Fact]
    public void Sarulf_Realm_Eater_feeds_on_their_lost_permanents_and_devours_the_small()
    {
        var game = Start();
        var (mine, big, land, small, stone) = (Mine(game), Foe(game, name: "Big", cost: "{2}{G}"), Put(game, "Plains", P1), Foe(game, name: "Small"), Stone(game, P1));
        var it = Play(game, "Sarulf, Realm Eater", "{1}{B}{G}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Dies(game, Mine(game, name: "Gone"));
        game.MoveToZone(Foe(game, name: "Exiled"), Zone.Exile);
        game.Discard(P1, Held(game, "Forest", P1));
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Dies(game, Foe(game, name: "Dead"));
        Dies(game, Put(game, "Plains", P1));
        Assert.Equal("5/5", PT(game, it));
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, Zone.Battlefield), (Counters(game, it), In(game, small)));
        Say(game, "", "yes");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/3", "Exile,Exile,Exile,Battlefield,Battlefield"), (PT(game, it), Zones(game, mine, small, stone, big, land)));
    }

    [Fact]
    public void Murktide_Regent_delves_and_grows_as_spells_leave_the_graveyard()
    {
        var game = Start();
        ObjectId[] dead = [Grave(game, "Shock"), Grave(game, "Divination"), Grave(game, Creature("Ox")), Grave(game, "Forest"), Grave(game, Creature("Elk"))];
        Assert.False(For(game, Held(game, "Murktide Regent"), "{U}"));
        var it = As(game, "Murktide Regent", "{U}{U}");
        Assert.Equal((5, "5/5 Flying"), (game.P0().Exile.Count, Is(game, it)));
        As(game, Grave(game, "Think Twice"), "{2}{U}", "with flashback");
        Assert.Equal("6/6", PT(game, it));
        game.MoveToZone(Grave(game, Creature("Cow")), Zone.Exile);
        game.MoveToZone(Grave(game, "Shock", P1), Zone.Exile);
        Settle(game);
        Assert.Equal("6/6", PT(game, it));
        game.MoveToZone(Grave(game, "Shock"), Zone.Hand);
        Settle(game);
        Assert.Equal("7/7", PT(game, it));
    }

    [Fact]
    public void Spinneret_and_Spiderling_grow_beside_Spiders_and_find_a_card_with_four_damage()
    {
        var game = Start();
        var (spider, bear) = (Mine(game, name: "Web", type: "Spider"), Mine(game));
        var it = Play(game, "Spinneret and Spiderling", "{R}");
        Assert.Equal("1/2", PT(game, it));
        Declare(game, spider, bear);
        Assert.Equal(0, Counters(game, it));
        Strike(game);
        Go(game, Step.Main2);
        game.Emit(new Untapped(spider));
        Declare(game, it, spider);
        Assert.Equal(1, Counters(game, it));
        Strike(game);
        var land = Top(game, "Island");
        Hit(game, it, P1, 3);
        Assert.Equal(Zone.Library, In(game, land));
        Hit(game, it, P1, 4, combat: false);
        Assert.Equal(Zone.Exile, In(game, land));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Playable(game, land));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, land));
    }

    [Fact]
    public void Krang_the_All_Powerful_grows_on_any_second_draw_and_doubles_what_drawing_triggers()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Krang, the All-Powerful", "{4}{U}");
        Assert.Equal("3/3", PT(game, it));
        Draws(game, 1);
        Draws(game, 1, P1);
        Assert.Equal(0, Counters(game, it));
        // His own ability is triggered by the draw too, so it triggers twice.
        Draws(game, 1, P1);
        Assert.Equal(2, Counters(game, it));
        Draws(game, 1, P1);
        Assert.Equal(2, Counters(game, it));
        Draws(game, 1);
        Assert.Equal(4, Counters(game, it));
        Put(game, "Jace's Erasure");
        Draws(game, 1);
        Assert.Equal((4, 2), (Counters(game, it), Buried(game, P1)));
    }

    [Fact]
    public void Vampire_Scrivener_grows_as_your_life_changes_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Vampire Scrivener", "{4}{B}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Gain(game, -3);
        Assert.Equal(1, Counters(game, it));
        Hit(game, it, P0, 2);
        Assert.Equal(2, Counters(game, it));
        Gain(game, 4);
        Assert.Equal(3, Counters(game, it));
        Gain(game, -1, P1);
        Turn(game, P1);
        Gain(game, -1);
        Gain(game, 1);
        Assert.Equal(3, Counters(game, it));
    }

    [Fact]
    public void Uvilda_Dean_of_Perfection_refines_a_spell_and_casts_it_four_cheaper()
    {
        var game = Start(new Do("Trick"));
        var it = Play(game, "Uvilda, Dean of Perfection // Nassari, Dean of Expression", "{2}{U}");
        Assert.Equal("2/2", PT(game, it));
        Held(game, Creature("Ox"));
        var trick = Held(game, Trick("{4}{R}{R}"));
        Use(game, it);
        Assert.Equal(Zone.Exile, In(game, trick));
        Assert.Equal(3, game.State.Object(trick).CountersInAll);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1), (In(game, trick), game.State.Object(trick).CountersInAll));
        Turn(game, P0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Pool(game, "{R}{R}");
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, trick), game.P0().Pool.Total));
    }

    [Fact]
    public void Nassari_Dean_of_Expression_grows_with_each_spell_cast_from_exile()
    {
        var game = Start(new Do("P1"));
        var it = Held(game, "Uvilda, Dean of Perfection // Nassari, Dean of Expression");
        Half(game, it, "{3}{R}{R}", back: true);
        Assert.Equal("4/4", PT(game, it));
        var ox = Top(game, Creature("Ox", cost: "{W}{U}"), P1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(Zone.Exile, In(game, ox));
        As(game, Creature("Mine", cost: "{1}"), "{1}");
        Assert.Equal(0, Counters(game, it));
        As(game, ox, "{R}{R}");
        Assert.Equal(1, Counters(game, it));
        var elk = Top(game, Creature("Elk", cost: "{1}"), P1);
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((Zone.Exile, false), (In(game, elk), For(game, elk, "{1}")));
        var shock = Put(game, "Shock", zone: Zone.Exile);
        game.Emit(new CountersChanged(shock, "time", 1));
        Turn(game, P0);
        As(game, Grave(game, "Think Twice"), "{2}{U}", "with flashback");
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Volrath_the_Shapestealer_marks_a_creature_and_takes_its_shape()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine, clean) = (Foe(game, 1, 4, "Foe", "Bird", "{U}", "Flying"), Mine(game), Foe(game, name: "Clean"));
        var it = Play(game, "Volrath, the Shapestealer", "{2}{B}{G}{U}");
        Assert.Equal("7/5", PT(game, it));
        Assert.False(Offered(game, it, "{1}"));
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal(0, Counters(game, foe, "-1/-1"));
        Turn(game, P0);
        Go(game, Step.BeginCombat);
        Assert.Equal((1, "0/3"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
        Pay(game, it, "{1}");
        Assert.Equal(("7/5 Flying", "7/5 Blue Creature Bird", "Foe"), (Is(game, it), Looks(game, it), game.State.Object(it).Card.Name));
        Count(game, clean, "+1/+1", 1);
        Say(game, "", "Clean");
        Pay(game, it, "{1}");
        Assert.Equal(("Clean", "7/5"), (game.State.Object(it).Card.Name, Is(game, it)));
        Turn(game, P1);
        Assert.Equal("Clean", game.State.Object(it).Card.Name);
        Turn(game, P0);
        Assert.Equal(("Volrath, the Shapestealer", 0), (game.State.Object(it).Card.Name, Counters(game, mine, "-1/-1")));
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(4, 0)]
    public void Lightning_Coils_turns_five_deaths_into_Elementals_for_a_turn(int deaths, int elementals)
    {
        var game = Start();
        var it = Play(game, "Lightning Coils", "{3}");
        Cast(game, "Raise the Alarm");
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        Dies(game, Foe(game));
        Assert.Equal(0, Counters(game, it, "charge"));
        for (var i = 0; i < deaths; i++) Dies(game, Mine(game));
        Assert.Equal(deaths, Counters(game, it, "charge"));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((elementals, elementals > 0 ? 0 : deaths), (Tokens(game).Count, Counters(game, it, "charge")));
        Assert.All(Tokens(game), x => Assert.Equal(("3/1 Red Creature Elemental", "3/1 Haste"), (Looks(game, x.Id), Is(game, x.Id))));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(3, true, 3, "20:20")]
    [InlineData(2, true, 0, "22:20")]
    [InlineData(3, false, 0, "23:20")]
    public void Nazar_the_Velvet_Fang_feeds_as_you_gain_life_and_drinks_three(int meals, bool yes, int drawn, string lives)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Nazar, the Velvet Fang", "{3}{B}");
        Assert.Equal("3/3 Menace", Is(game, it));
        Gain(game, 5, P1); Gain(game, -5, P1);
        for (var i = 0; i < meals; i++) Gain(game, 1);
        Assert.Equal(meals, Counters(game, it, "feeding"));
        Declare(game, it);
        Assert.Equal((drawn, lives, drawn > 0 ? 0 : meals), (Hand(game), Lives(game), Counters(game, it, "feeding")));
    }

    [Fact]
    public void Zephyr_Singer_gives_wings_to_those_that_convoked_it()
    {
        var game = Start();
        var (mine, other, late) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var third = Mine(game, name: "Third");
        game.Emit(new Tapped(third));
        var it = As(game, "Zephyr Singer", "{U}{U}");
        Assert.Equal(("3/4 Flying,Vigilance", "TT"), (Is(game, it), Turned(game, mine, other)));
        Assert.Equal(("1,1,0,0,0", "2/2 Flying"), (Counted(game, "flying", mine, other, third, it, late), Is(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Malignant_Growth_makes_them_draw_and_burn_more_each_turn(bool pays)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Malignant Growth", "{3}{G}{U}");
        Lay(game, "3 Forest");
        Turn(game, P0, Step.Untap, Step.Upkeep);
        if (!pays)
        {
            Assert.Equal(Zone.Graveyard, In(game, it));
            return;
        }
        Assert.Equal((1, 1), (Counters(game, it, "growth"), Counters(game, it, "age")));
        Turn(game, P1, Step.Upkeep, Step.Draw);
        Assert.Equal((2, "20:19", 1), (Hand(game, P1), Lives(game), Counters(game, it, "growth")));
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Draw);
        Assert.Equal((2, 2, 1), (Counters(game, it, "growth"), game.State.Battlefield.Count(x => x.Tapped), Hand(game)));
        Turn(game, P1, Step.Upkeep, Step.Draw);
        Assert.Equal((5, "20:17"), (Hand(game, P1), Lives(game)));
    }

    [Fact]
    public void Necropolis_of_Azar_counts_the_dead_that_are_not_black_and_spawns_from_them()
    {
        var game = Start();
        var it = Play(game, "Necropolis of Azar", "{2}{B}{B}");
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Dies(game, Foe(game, name: "Ghoul", cost: "{B}{G}"));
        Dies(game, Stone(game));
        game.Discard(P0, Held(game, Creature("Ox")));
        game.MoveToZone(Mine(game, name: "Gone"), Zone.Exile);
        Settle(game);
        Assert.Equal(2, Counters(game, it, "husk"));
        Pay(game, it, "{5}");
        var spawn = Assert.Single(Tokens(game)).Id;
        Assert.Equal((1, "Black", true), (Counters(game, it, "husk"), Now(game, spawn).Colors.Single().ToString(), Now(game, spawn).Keywords.Any(x => x.Contains("swampwalk", StringComparison.OrdinalIgnoreCase))));
        Assert.InRange(Now(game, spawn).Power, 1, 3);
        Assert.InRange(Now(game, spawn).Toughness, 1, 3);
        Pay(game, it, "{5}");
        Assert.False(Offered(game, it, "{5}"));
    }

    [Fact]
    public void Diseased_Vermin_infects_more_with_each_hit()
    {
        var game = Start();
        var it = Play(game, "Diseased Vermin", "{2}{B}");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Counters(game, it, "infection"));
        Hit(game, it, P1, 1);
        Hit(game, it, P1, 1);
        Assert.Equal((2, "20:17"), (Counters(game, it, "infection"), Lives(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:15", Lives(game));
        var fresh = Start();
        Count(fresh, Put(fresh, "Diseased Vermin"), "infection", 2);
        Turn(fresh, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(fresh));
    }

    [Fact]
    public void Mila_Crafty_Companion_strengthens_attacked_planeswalkers_and_draws_when_you_are_aimed_at()
    {
        var game = Start(null, new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Mila, Crafty Companion // Lukka, Wayward Bonder", "{1}{W}{W}");
        Assert.Equal("2/3", PT(game, it));
        var (jace, other, theirs) = (Enter(game, "Jace Beleren"), Enter(game, "Chandra, Pyromaster"), Enter(game, "Liliana Vess", P1));
        var had = (Loyalty(game, jace), Loyalty(game, other), Loyalty(game, theirs));
        Turn(game, P1);
        Declare(game, foe);
        Strike(game);
        Assert.Equal(had.Item1, Loyalty(game, jace));
        Turn(game, P1);
        Assault(game, foe, jace);
        Assert.Equal((had.Item1 + 1, had.Item2 + 1, had.Item3), (Loyalty(game, jace), Loyalty(game, other), Loyalty(game, theirs)));
        Cast(game, "Giant Growth", P1);
        Assert.Equal((1, "5/5"), (Hand(game), PT(game, mine)));
        Say(game, "", "Mine");
        Cast(game, "Giant Growth");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Ox", 2)]
    [InlineData("Shock", 1)]
    public void Lukka_Wayward_Bonder_rummages_raises_and_makes_arrivals_burn(string discards, int hand)
    {
        var game = Start(new Do(discards + "|P1"));
        Held(game, discards == "Ox" ? Creature("Ox", 4, 4) : Named("Shock"));
        var it = Held(game, "Mila, Crafty Companion // Lukka, Wayward Bonder");
        Half(game, it, "{4}{R}{R}", back: true);
        Assert.Equal(5, Loyalty(game, it));
        Loyal(game, it, "[+1]");
        Assert.Equal((hand, 6, discards), (Hand(game), Loyalty(game, it), GraveOf(game)));
        if (discards != "Ox") return;
        Turn(game, P0);
        Loyal(game, it, "[−2]");
        var ox = Id(game, "Ox");
        Assert.Equal((Zone.Battlefield, "4/4 Haste", 4), (In(game, ox), Is(game, ox), Loyalty(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4 Haste", Is(game, ox));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, ox));
        Turn(game, P0);
        Count(game, it, "loyalty", 3);
        Loyal(game, it, "[−7]");
        Come(game, Creature("Elk", 3, 3));
        Come(game, Creature("Theirs", 3, 3), P1);
        Assert.Equal((Zone.Graveyard, "20:17"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Teferis_Talent_feeds_a_planeswalker_and_frees_loyalty_abilities()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Enter(game, "Jace Beleren");
        var other = Enter(game, "Chandra, Pyromaster");
        var it = Play(game, "Teferi's Talent", "{3}{U}{U}");
        Assert.Equal(jace, On(game, it));
        var had = Loyalty(game, other);
        Draws(game, 1, P1);
        Assert.Equal(3, Loyalty(game, jace));
        Draws(game, 2);
        Assert.Equal((5, had), (Loyalty(game, jace), Loyalty(game, other)));
        Say(game, "", "P0");
        Count(game, jace, "loyalty", 8);
        Turn(game, P1);
        Assert.Empty(Abilities(game, jace));
        Turn(game, P0);
        Loyal(game, jace, "[−12]");
        Assert.Equal(1, Loyalty(game, jace));
        Turn(game, P1, Step.Upkeep);
        Loyal(game, jace, "[+2]");
        // Its own +2 draws a card, which feeds it once more.
        Assert.Equal(4, Loyalty(game, jace));
        Assert.Empty(Abilities(game, jace));
    }

    [Fact]
    public void Lolth_Spider_Queen_feeds_on_your_dead_spins_spiders_and_ends_games()
    {
        var game = Start();
        var it = Play(game, "Lolth, Spider Queen", "{3}{B}{B}");
        Assert.Equal(4, Loyalty(game, it));
        Dies(game, Foe(game));
        Dies(game, Mine(game));
        Assert.Equal(5, Loyalty(game, it));
        Loyal(game, it, "[0]");
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
        Turn(game, P0);
        Loyal(game, it, "[−3]");
        Assert.Equal((2, "2/1 Black Creature Spider, 2/1 Black Creature Spider", "2/1 Menace,Reach"), (Loyalty(game, it), Made(game), Is(game, Tokens(game)[0].Id)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(3, Loyalty(game, it));
        Count(game, it, "loyalty", 5);
        Turn(game, P0);
        Loyal(game, it, "[−8]");
        Hit(game, Mine(game), P1, 3, combat: false);
        Assert.Equal("19:17", Lives(game));
        Hit(game, Tokens(game)[0].Id, P1, 2);
        Assert.Equal("19:12", Lives(game));
        Hit(game, Tokens(game)[0].Id, P1, 2);
        Assert.Equal("19:10", Lives(game));
    }

    [Theory]
    [InlineData("removed")]
    [InlineData("died")]
    public void Churning_Reservoir_oils_another_permanent_and_makes_Goblins_when_oil_is_spent(string how)
    {
        var game = Start(new Do("Stone"));
        var (stone, mine) = (Stone(game), Mine(game));
        var it = Play(game, "Churning Reservoir", "{R}");
        Cast(game, "Raise the Alarm");
        Stone(game, P1);
        if (how == "died") Say(game, "", "Mine");
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((how == "died" ? "0,1,0" : "1,0,0", "Mine,Stone"), (Counted(game, "oil", stone, mine, it), Offer(game)));
        Dies(game, Mine(game, name: "Dry"));
        Assert.False(Offered(game, it, "{2}"));
        if (how == "died") Dies(game, mine);
        else Count(game, stone, "oil", -1);
        Pay(game, it, "{2}{T}");
        Assert.Equal("1/1 Red Creature Goblin Phyrexian", Looks(game, Tokens(game)[^1].Id));
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Bloodroot_Apothecary_gives_treasures_and_poisons_who_spends_them()
    {
        var game = Start();
        var it = Play(game, "Bloodroot Apothecary", "{2}{G}");
        Assert.Equal(("3/3", 1, 1), (PT(game, it), On(game, "Treasure"), On(game, "Treasure", P1)));
        Sacrifices(game, Tokens(game)[0].Id);
        Sacrifices(game, Stone(game, P1), P1);
        Turn(game, P1);
        Cast(game, "Raise the Alarm", P1);
        Sacrifices(game, Tokens(game, P1).First(x => x.Card.Name != "Treasure").Id, P1);
        Assert.Equal((0, 0), (game.P0().Poison, game.P1().Poison));
        Sacrifices(game, Tokens(game, P1).Single(x => x.Card.Name == "Treasure").Id, P1);
        Assert.Equal((0, 2), (game.P0().Poison, game.P1().Poison));
        Turn(game, P0);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((4, "20:17"), (game.P1().Poison, Lives(game)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(4, game.P1().Poison);
    }

    [Fact]
    public void The_Wise_Mothman_irradiates_all_and_grows_creatures_with_milled_spells()
    {
        var game = Start(new Do("Mine|Other|Third"));
        var (mine, other, third) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third"));
        var it = Play(game, "The Wise Mothman", "{1}{B}{G}{U}");
        string Rads() => $"{game.P0().CountersOf("rad")}:{game.P1().CountersOf("rad")}";
        Assert.Equal(("3/3 Flying", "1:1"), (Is(game, it), Rads()));
        Declare(game, it);
        Assert.Equal("2:2", Rads());
        Strike(game);
        Go(game, Step.Main2);
        Mills(game, "Ox:1 Plains Rune:1:Instant Plains Plains", P1);
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", mine, other, third, it));
        Mills(game, "Plains Plains Plains Plains Plains", P0);
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", mine, other, third, it));
    }

    [Fact]
    public void Screeching_Scorchbeast_irradiates_and_raises_mutants_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Screeching Scorchbeast", "{4}{B}{B}");
        Assert.Equal("5/5 Flying,Menace", Is(game, it));
        Declare(game, it);
        Assert.Equal((2, 2), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
        Strike(game);
        Go(game, Step.Main2);
        Mills(game, "Ox:1 Plains Rune:1:Instant Plains Plains", P1);
        Assert.Equal("2/2 Black Creature Mutant Zombie, 2/2 Black Creature Mutant Zombie", Made(game));
        Mills(game, "Ox:1 Plains Plains Plains Plains", P0);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        Mills(game, "Ox:1 Plains Plains Plains Plains", P0);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    public void Tolarian_Contempt_marks_their_creatures_and_sends_one_away_each_turn(string where)
    {
        var game = Start(new Do("Late|Foe"), new Do(says: where));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Tolarian Contempt", "{3}{U}{U}");
        Assert.Equal("1,1,0", Counted(game, "rejection", foe, other, mine));
        Foe(game, name: "Late");
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        if (where == "bottom") { Say(game, "top", "no", P1); Say(game, "bottom", "bottom", P1); }
        Turn(game, P0, Step.End);
        Assert.Equal(("Library,Battlefield", "Foe,Other"), (Zones(game, foe, other), Offer(game)));
        Assert.Equal(foe, where == "top" ? game.P1().Library[0] : game.P1().Library[^1]);
        _ = it;
    }

    [Fact]
    public void Perrie_the_Pulverizer_shields_a_creature_and_strengthens_by_kinds_of_counters()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        var it = Play(game, "Perrie, the Pulverizer", "{1}{G}{W}{U}");
        Assert.Equal(("3/3", 1, "Foe,Mine,Perrie, the Pulverizer"), (PT(game, it), Counters(game, mine, "shield"), Offer(game)));
        Count(game, stone, "charge", 4);
        Count(game, foe, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal("4/4 Trample", Is(game, mine));
        Assert.Equal("2/2", Ends(game, mine));
        Hit(game, foe, mine, 5);
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, mine), Damage(game, mine), Counters(game, mine, "shield")));
        Cast(game, "Murder", P1);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name != "Stone"));
    }

    [Fact]
    public void Quilled_Greatwurm_turns_combat_damage_into_counters_and_returns_for_six()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 1, 4));
        var it = Play(game, "Quilled Greatwurm", "{4}{G}{G}");
        Assert.Equal("7/7 Trample", Is(game, it));
        Fight(game, [it, mine], (foe, mine));
        Assert.Equal((7, 2), (Counters(game, it), Counters(game, mine)));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(2, Counters(game, mine));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Strike(game);
        Assert.Equal(2, Counters(game, mine));
        Turn(game, P0);
        Dies(game, it);
        Assert.False(For(game, it, "{4}{G}{G}"));
        Count(game, mine, "+1/+1", 3); Count(game, mine, "flying", 1);
        Assert.False(For(game, it, "{3}{G}{G}"));
        As(game, it, "{4}{G}{G}");
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, it), game.State.Object(mine).CountersInAll, Counters(game, it)));
    }

    [Fact]
    public void Woodland_Champion_grows_by_tokens_that_enter_together()
    {
        var game = Start();
        var it = Play(game, "Woodland Champion", "{1}{G}");
        Cast(game, "Raise the Alarm", P1);
        Come(game, Creature("Ox"));
        Assert.Equal("2/2", PT(game, it));
        Cast(game, "Raise the Alarm");
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Lichenthrope_withers_in_place_of_damage_and_recovers_at_upkeep()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Lichenthrope", "{3}{G}{G}");
        Hit(game, foe, it, 3);
        Assert.Equal((0, 3, "2/2"), (Damage(game, it), Counters(game, it, "-1/-1"), PT(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("3/3", PT(game, it));
        Hit(game, foe, it, 3);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Woolly_Razorback_thaws_as_it_blocks_three_times()
    {
        var game = Start();
        var foe = Foe(game, 1, 20);
        var it = Play(game, "Woolly Razorback", "{2}{W}{W}");
        Assert.Equal(("7/7 Defender", 3), (Is(game, it), Counters(game, it, "ice")));
        for (var left = 2; left >= 0; left--)
        {
            Turn(game, P1, Step.Untap);
            Fight(game, [foe], (it, foe));
            Assert.Equal((left, left > 0 ? 0 : 7), (Counters(game, it, "ice"), Damage(game, foe)));
        }
        Assert.Equal("7/7", Is(game, it));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal("20:13", Lives(game));
    }

    [Fact]
    public void Jade_Statue_is_a_Golem_for_one_combat_and_not_for_the_next()
    {
        var game = Start();
        var it = Play(game, "Jade Statue", "{4}");
        Assert.Empty(Abilities(game, it));
        string Kinds() => string.Join(" ", Now(game, it).Types.Order());
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Use(game, it);
        Assert.Equal(("Artifact Creature", "3/6", true), (Kinds(), PT(game, it), Now(game, it).Subtypes.Contains("Golem")));
        Go(game, Step.Main2);
        Assert.Equal("Artifact", Kinds());
        Go(game, Step.BeginCombat);
        Assert.Equal("Artifact", Kinds());
    }
}
