using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 119: what combat, upkeeps, entering and dying bring, cards exiled to be played, and what happens "when you do".</summary>
public sealed class Parcel119Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>Never the same target twice, while there is another.</summary>
        public bool Fresh;

        readonly HashSet<TargetRef> _taken = [];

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
                            List<TargetRef> taken = [.. targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => Fresh && _taken.Contains(x)).ThenBy(x => names.IndexOf(Name(state, x))).Take(targets.Max)];
                            _taken.UnionWith(taken);
                            return DecisionResponse.Of(taken);
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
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
        if (steps.Length > 0) return;
        Go(game, Step.Untap);
        game.Emit(new StepBegan(Step.Main1, player));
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

    static string WayOf(CastSpell x) => x.Alternative == Game.BackFaceCast ? "back" : x.Alternative == -1 ? "front" : Game.AlternativeName(x.Alternative);

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || WayOf(x) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || WayOf(x) == way)), by ?? P0);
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Haunt" or "Crew" or "Ward" or "Craft" or "Devour" or "Convoke" or "Evoke" or "LivingMetal" or "Delve" or "Myriad" or "Training" or "Toxic" or "Modular" or "Mutate" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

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

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static ObjectId Shelve(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Library);

    /// <summary>Where a card is, whether it lies face down there, and which of the players know it: "Exile down 0".</summary>
    static string Veiled(Game game, ObjectId id) =>
        $"{In(game, id)} {(game.State.Object(id).FaceDown ? "down" : "up")} {(game.State.Object(id).IsKnownTo(P0) ? "0" : "")}{(game.State.Object(id).IsKnownTo(P1) ? "1" : "")}";

    static CardDefinition Hero(string name, int power = 2, int toughness = 2, string type = "Human", string cost = "{1}{W}", string keywords = "") =>
        Body(name, power, toughness, type, cost, keywords) with { Supertypes = ["Legendary"] };

    static void Unlock(Game game, ObjectId room, string mana)
    {
        foreach (var less in TooLittle(mana).Append(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(less == mana, game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room));
        }
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    /// <summary>These attack, and nothing blocks; then the combat is over.</summary>
    static void Raid(Game game, params ObjectId[] attackers)
    {
        Declare(game, attackers);
        Blocks(game);
        Strike(game);
    }

    static string NameOf(Game game, ObjectId id) => Now(game, id) is var _ ? game.State.Object(id).Card.Name : null;

    static List<GameObject> Manifested(Game game) => [.. game.State.Battlefield.Where(x => x.FaceDown && x.Controller == P0)];

    /// <summary>A battle falls to this much combat damage.</summary>
    static void Defeat(Game game, ObjectId siege)
    {
        game.DealDamage(Mine(game, 9, 9, "Ram"), TargetRef.Of(siege), 9, true);
        Settle(game);
    }

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    /// <summary>Combat to the end, with these blocks.</summary>
    static void Melee(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Declare(game, attacker);
        Blocks(game, [.. blockers.Select(x => (x, attacker))]);
        Strike(game);
    }

    /// <summary>How much mana a tap of this land by hand gives.</summary>
    static int Makes(Game game, ObjectId land)
    {
        game.TapsForManaByHand = [P0];
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == land), P0);
        game.TapsForManaByHand = [];
        return game.P0().Pool.Total;
    }

    [Fact]
    public void Robot_Domination_plans_with_each_lot_of_dead_creature_cards_until_three_robots_come()
    {
        var game = Start();
        var it = Play(game, "Robot Domination", "{3}{B}");
        game.Discard(P0, Held(game, Creature("Ox")));
        Settle(game);
        Assert.Equal((1, "19:20", 1), (Hand(game), Lives(game), Counters(game, it, "plan")));
        game.DestroyTogether([Mine(game), Mine(game), Foe(game)]);
        Settle(game);
        Assert.Equal((2, "18:20", 2), (Hand(game), Lives(game), Counters(game, it, "plan")));
        Cast(game, "Raise the Alarm");
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        Assert.Equal((2, "18:20", 2, Zone.Battlefield, 1), (Hand(game), Lives(game), Counters(game, it, "plan"), In(game, it), Tokens(game).Count));
        Dies(game, Mine(game));
        const string robot = "2/2 Colorless Artifact Creature Robot Villain";
        Assert.Equal((3, "17:20", Zone.Graveyard, $"1/1 White Creature Soldier, {robot}, {robot}, {robot}"), (Hand(game), Lives(game), In(game, it), Made(game)));
    }

    [Fact]
    public void Derelict_Attic_unlocked_draws_two_for_two_life_and_Widows_Walk_arms_the_lone_attacker()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game));
        var it = Way(game, "Derelict Attic // Widow's Walk", "{2}{B}", null);
        Assert.Equal((2, "18:20"), (Hand(game), Lives(game)));
        Declare(game, mine);
        Assert.Equal("2/2", Is(game, mine));
        Strike(game);
        Go(game, Step.Main2);
        Unlock(game, it, "{3}{B}");
        Assert.Equal((2, "18:18"), (Hand(game), Lives(game)));
        Turn(game, P0);
        Declare(game, mine, other);
        Assert.Equal("2/2; 2/2", Is(game, mine, other));
        Strike(game);
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal("3/2 Deathtouch; 2/2", Is(game, mine, other));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Derelict_Attic_draws_when_its_door_is_unlocked_later_and_Widows_Walk_does_not()
    {
        var game = Start();
        var it = Way(game, "Derelict Attic // Widow's Walk", "{3}{B}", "back");
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Unlock(game, it, "{2}{B}");
        Assert.Equal((2, "18:20"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("Rune:1:Instant Ox:2", true)]
    [InlineData("Ox:2 Elk:3", false)]
    [InlineData("Ox:2 Bot:3:Artifact+Creature", true)]
    public void Demonic_Covenant_draws_for_attacking_Demons_and_ends_when_two_alike_are_milled(string top, bool stays)
    {
        var game = Start();
        var it = Play(game, "Demonic Covenant", "{4}{B}{B}");
        var (one, two, bear) = (Mine(game, name: "One", type: "Demon"), Mine(game, name: "Two", type: "Demon"), Mine(game));
        Declare(game, bear);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Turn(game, P0);
        Declare(game, one, two, bear);
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
        Strike(game);
        Deck(game, top);
        Go(game, Step.End);
        Assert.Equal(("5/5 Black Creature Demon", "5/5 Flying"), (Made(game), Is(game, Tokens(game)[0].Id)));
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, stays ? 2 : 3), (In(game, it), Buried(game)));
    }

    [Fact]
    public void Syr_Gwyn_Hero_of_Ashvale_draws_for_each_equipped_attacker_and_equips_Knights_for_nothing()
    {
        var game = Start(new Do("Syr Gwyn, Hero of Ashvale"));
        var (one, two, bare) = (Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Bare"));
        Wear(game, "Short Sword", one);
        Wear(game, "Short Sword", one);
        Wear(game, "Short Sword", two);
        var it = Play(game, "Syr Gwyn, Hero of Ashvale", "{3}{R}{W}{B}");
        Assert.Equal("5/5 Menace,Vigilance", Is(game, it));
        var spare = Put(game, "Short Sword");
        Pay(game, spare, "", "knight");
        Assert.Equal(("6/6", "Syr Gwyn, Hero of Ashvale"), (PT(game, it), Offer(game)));
        Put(game, "Short Sword", P1);
        Assert.False(Offered(game, game.State.Battlefield.Last().Id, "", "knight", P1));
        Declare(game, one, two, bare);
        Assert.Equal((2, "18:20"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(1, 0, 0, 1)]
    [InlineData(0, 1, 1, 0)]
    public void Preacher_of_the_Schism_makes_a_Vampire_or_draws_by_who_has_the_most_life(int mine, int theirs, int tokens, int cards)
    {
        var game = Start();
        var it = Play(game, "Preacher of the Schism", "{2}{B}");
        Assert.Equal("2/4 Deathtouch", Is(game, it));
        if (mine > 0) Gain(game, mine);
        if (theirs > 0) Gain(game, theirs, P1);
        Declare(game, it);
        Assert.Equal((tokens, cards, 20 + mine - cards), (Tokens(game).Count, Hand(game), Life(game)));
        if (tokens > 0) Assert.Equal(("1/1 White Creature Vampire", "1/1 Lifelink"), (Made(game), Is(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Phyrexian_Arena_trades_a_life_for_a_card_in_your_upkeep()
    {
        var game = Start();
        Play(game, "Phyrexian Arena", "{1}{B}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, "19:20", 0), (Hand(game), Lives(game), Hand(game, P1)));
    }

    [Fact]
    public void Nick_Fury_Spymaster_sends_a_recruit_after_a_lone_attacker()
    {
        var game = Start();
        var (ox, big) = (Held(game, Creature("Ox", 3, 3, cost: "{2}{G}")), Held(game, Creature("Big", 5, 5, cost: "{3}{G}")));
        var (mine, other) = (Mine(game), Mine(game));
        var it = Play(game, "Nick Fury, Spymaster", "{4}{W}");
        Assert.Equal("4/4 FirstStrike", Is(game, it));
        Declare(game, mine, other);
        Assert.Equal((2, Zone.Hand), (Hand(game), In(game, ox)));
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal((2, "Battlefield,Hand"), (Hand(game), Zones(game, ox, big)));
        Assert.Equal((true, true, "3/3 Indestructible"), (Tapped(game, ox), game.State.Object(ox).Attacking, Is(game, ox)));
        Strike(game);
        Assert.Equal("20:11", Lives(game));
        Turn(game, P0);
        Assert.Equal("3/3", Is(game, ox));
        Declare(game, mine);
        Assert.Equal((3, Zone.Hand), (Hand(game), In(game, big)));
    }

    [Fact]
    public void Nick_Fury_Spymaster_may_keep_the_recruit_in_hand()
    {
        var game = Start();
        var ox = Held(game, Creature("Ox", 3, 3, cost: "{2}{G}"));
        Enter(game, "Nick Fury, Spymaster");
        Say(game, "", "no");
        Declare(game, Mine(game));
        Assert.Equal((2, Zone.Hand), (Hand(game), In(game, ox)));
    }

    [Theory]
    [InlineData("Island", "Battlefield,Graveyard")]
    [InlineData("Swamp", "Hand,Battlefield")]
    public void Bonny_Pall_Clearcutter_finds_Beau_and_puts_a_land_down_when_you_attack(string land, string zones)
    {
        var game = Start(new Do(land));
        Lay(game, "2 tapped Mountain, their grave Mountain, hand Ox 2/2");
        ObjectId[] lands = [Held(game, "Island"), Grave(game, "Swamp")];
        var (one, two) = (Mine(game), Mine(game));
        var it = Play(game, "Bonny Pall, Clearcutter", "{3}{G}{U}{U}");
        Assert.Equal("6/5 Reach", Is(game, it));
        var beau = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Beau", "2/2 Blue Creature Ox"), (game.State.Object(beau).Card.Name, Looks(game, beau)));
        Assert.Contains("Legendary", Now(game, beau).Supertypes);
        Declare(game, one, two);
        // The Forest is the card drawn.
        Assert.Equal((zones, "Forest,Island,Swamp", "3/3"), (Zones(game, lands), Offer(game), PT(game, beau)));
        Assert.Equal((2 + (land == "Island" ? 0 : 1), false), (Hand(game), Tapped(game, lands[land == "Island" ? 0 : 1])));
    }

    [Theory]
    [InlineData("Island|Forest", 2, 4)]
    [InlineData("Island", 1, 2)]
    [InlineData("none", 0, 0)]
    public void Borborygmos_and_Fblthp_throw_discarded_lands_at_a_creature(string lands, int thrown, int damage)
    {
        var game = Start();
        Say(game, "", lands);
        Say(game, "target", "Foe");
        var foe = Foe(game, 0, 9);
        Lay(game, "hand Island, hand Ox 2/2");
        var it = Play(game, "Borborygmos and Fblthp", "{2}{G}{U}{R}");
        Assert.Equal(("6/5", damage, 3 - thrown, thrown), (Is(game, it), Damage(game, foe), Hand(game), Buried(game)));
        Lay(game, "hand Island");
        Declare(game, it);
        Assert.Equal(2 * damage, Damage(game, foe));
    }

    [Fact]
    public void Borborygmos_and_Fblthp_go_third_from_the_top()
    {
        var game = Start();
        var it = Enter(game, "Borborygmos and Fblthp");
        Pay(game, it, "{1}{U}");
        Assert.Equal((Zone.Library, 2), (In(game, it), game.P0().Library.IndexOf(it)));
    }

    [Theory]
    [InlineData("Ox:5", "Elk:2", true)]
    [InlineData("Ox:2", "Elk:2", false)]
    [InlineData("Ox:2", "Elk:5", false)]
    public void Marvo_Deep_Operative_casts_a_big_spell_for_winning_a_clash(string mine, string theirs, bool wins)
    {
        var game = Start();
        var it = Play(game, "Marvo, Deep Operative", "{3}{U}{B}");
        Assert.Equal("1/8", Is(game, it));
        var (eight, nine, land) = (Held(game, Creature("Eight", 8, 8, cost: "{8}")), Held(game, Creature("Nine", 9, 9, cost: "{9}")), Held(game, "Island"));
        Deck(game, mine);
        Deck(game, theirs, P1);
        Declare(game, it);
        Assert.Equal(wins ? "Battlefield,Hand,Hand" : "Hand,Hand,Hand", Zones(game, eight, nine, land));
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
        Assert.Equal(wins ? 1 : 0, game.Log.OfType<Drew>().Count());
    }

    [Fact]
    public void Marvo_Deep_Operative_wins_a_clash_the_opponent_began()
    {
        var game = Start();
        var it = Enter(game, "Marvo, Deep Operative");
        Deck(game, "Ox:5");
        Deck(game, "Elk:2", P1);
        As(game, "Lash Out", "{1}{R}", by: P1);
        Assert.Equal((3, 1), (Damage(game, it), game.Log.OfType<Drew>().Count(x => x.Player == P0)));
    }

    [Fact]
    public void Kraven_the_Hunter_draws_for_the_death_of_their_strongest_creature()
    {
        var game = Start();
        var (small, big, twin, mine) = (Foe(game, 2, 2), Foe(game, 4, 4), Foe(game, 4, 4), Mine(game, 9, 9));
        var it = Play(game, "Kraven the Hunter", "{1}{B}{G}");
        Assert.Equal("4/3 Trample", Is(game, it));
        Dies(game, small);
        Dies(game, mine);
        Assert.Equal((0, 0), (Hand(game), Counters(game, it)));
        game.DestroyTogether([big, twin]);
        Settle(game);
        Assert.Equal((2, "6/5"), (Hand(game), PT(game, it)));
        Dies(game, Foe(game, 1, 1));
        Assert.Equal((3, "7/6", 0), (Hand(game), PT(game, it), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, true, 0, 2)]
    [InlineData(true, false, 2, 0)]
    [InlineData(false, true, 1, 0)]
    public void Kynaios_and_Tiro_of_Meletis_give_a_land_drop_to_all_and_a_card_to_who_did_not(bool has, bool yes, int theirHand, int theirLands)
    {
        var game = Start(second: new Do(yes: yes, few: !yes));
        var it = Play(game, "Kynaios and Tiro of Meletis", "{R}{G}{W}{U}");
        Assert.Equal("2/8", Is(game, it));
        if (has) Lay(game, "their hand Island");
        if (!yes) Say(game, "", "no", P1);
        Turn(game, P1, Step.End);
        Assert.Equal((has ? 1 : 0, 0), (Hand(game, P1), Hand(game)));
        Turn(game, P0, Step.End);
        // The Forest drawn is put down.
        Assert.Equal((0, 1, theirHand, theirLands / 2), (Hand(game), On(game, "Forest"), Hand(game, P1), On(game, "Island", P1)));
    }

    [Fact]
    public void Goldbug_shields_attacking_Humans_and_converts_with_your_second_spell()
    {
        var game = Start();
        var (human, bear) = (Mine(game, type: "Human"), Mine(game));
        var (one, two) = (Foe(game), Foe(game));
        var it = Way(game, "Goldbug, Humanity's Ally // Goldbug, Scrappy Scout", "{1}{W}{U}", "front");
        Assert.Equal("3/3 White Blue Artifact Creature Robot", Looks(game, it));
        Declare(game, human, bear);
        Blocks(game, (one, human), (two, bear));
        Strike(game);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Graveyard", 0), (Zones(game, human, bear, one, two), Damage(game, human)));
        Turn(game, P0);
        Spell(game, "{1}");
        Assert.Equal("Goldbug, Humanity's Ally", game.State.Object(it).Card.Name.Split(" // ")[0]);
        Spell(game, "{1}");
        Assert.Equal(("Goldbug, Scrappy Scout", "1/3 White Blue Artifact Creature Vehicle"), (game.State.Object(it).Card.Name, Looks(game, it)));
        Spell(game, "{1}");
        Assert.Equal("Goldbug, Scrappy Scout", game.State.Object(it).Card.Name);
        Turn(game, P1);
        Assert.Equal("White Blue Artifact Vehicle", Looks(game, it));
    }

    [Fact]
    public void Goldbug_converted_guards_Human_spells_and_draws_attacking_beside_a_Human()
    {
        var game = Start();
        var (human, bear) = (Mine(game, type: "Human"), Mine(game));
        var it = Way(game, "Goldbug, Humanity's Ally // Goldbug, Scrappy Scout", "{W}{U}", "converted");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("Goldbug, Scrappy Scout", "1/3"), (game.State.Object(it).Card.Name, PT(game, it)));
        foreach (var (type, zone) in new[] { ("Human", Zone.Battlefield), ("Bear", Zone.Graveyard) })
        {
            var spell = As(game, Creature("Cast", type: type), "{1}{G}", settle: false);
            As(game, "Cancel", "{1}{U}{U}", by: P1);
            Settle(game);
            Assert.Equal(zone, In(game, spell));
        }
        Turn(game, P0);
        Declare(game, it, bear);
        Strike(game);
        Turn(game, P0);
        Declare(game, human);
        Strike(game);
        Assert.Equal((0, "Goldbug, Scrappy Scout"), (Hand(game), game.State.Object(it).Card.Name));
        Turn(game, P0);
        Declare(game, it, human, bear);
        Assert.Equal((1, "3/3", "Goldbug, Humanity's Ally"), (Hand(game), PT(game, it), game.State.Object(it).Card.Name.Split(" // ")[0]));
    }

    [Theory]
    [InlineData("{5}{U}{U}", "6/6", 2)]
    [InlineData("{1}{U}{U}", "2/2", 0)]
    public void Wan_Shi_Tong_Librarian_grows_by_x_draws_half_and_profits_from_their_searches(string mana, string size, int cards)
    {
        var game = Start();
        var it = As(game, "Wan Shi Tong, Librarian", mana);
        Assert.Equal((size + " Flash,Flying,Vigilance", cards), (Is(game, it), Hand(game)));
        As(game, "Rampant Growth", "{1}{G}");
        Assert.Equal((size, cards), (PT(game, it), Hand(game)));
        Turn(game, P1);
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal((int.Parse(size[..1]) + 1, cards + 1), (Now(game, it).Power, Hand(game)));
    }

    [Fact]
    public void The_Ur_Dragon_makes_Dragons_cheaper_and_draws_for_each_that_attacks()
    {
        var game = Start();
        var whelp = Held(game, Creature("Whelp", type: "Dragon", cost: "{2}{R}"));
        var ox = Held(game, Creature("Ox", cost: "{2}{R}"));
        var (one, two, bear) = (Mine(game, type: "Dragon"), Mine(game, type: "Dragon"), Mine(game));
        Assert.False(For(game, whelp, "{1}{R}"));
        var it = Play(game, "The Ur-Dragon", "{4}{W}{U}{B}{R}{G}");
        Assert.Equal("10/10 Flying", Is(game, it));
        Assert.Equal((true, false, false), (For(game, whelp, "{1}{R}"), For(game, whelp, "{R}"), For(game, ox, "{1}{R}")));
        Lay(game, "hand Shock");
        Say(game, "", "Ox");
        Declare(game, one, two, bear);
        Assert.Equal(("Forest,Forest,Shock,Whelp", Zone.Battlefield, false), (HandOf(game), In(game, ox), game.State.Object(ox).Attacking));
        Assert.Equal("Forest,Forest,Ox,Whelp", Offer(game));
        Strike(game);
        Turn(game, P0);
        Declare(game, bear);
        Assert.Equal(4, Hand(game));
    }

    [Fact]
    public void Mindleecher_takes_the_top_card_of_their_library_each_time_it_mutates()
    {
        var game = Start(new Do("Mine|P1"));
        var mine = Mine(game);
        Deck(game, "Shock Plains", P1);
        var (shock, land) = (game.P1().Library[0], game.P1().Library[1]);
        Way(game, "Mindleecher", "{4}{B}", "with mutate");
        Assert.Equal(("5/5 Flying", "Exile down 0", Zone.Library), (Is(game, mine), Veiled(game, shock), In(game, land)));
        As(game, "Mindleecher", "{4}{B}", "with mutate");
        Assert.Equal("Exile,Exile", Zones(game, shock, land));
        Assert.Equal((true, false, false, true), (Playable(game, shock, "{R}"), Playable(game, shock, "{U}"), Playable(game, shock, "{R}", P1), Playable(game, land)));
        Dies(game, mine);
        Turn(game, P1);
        Assert.Equal((true, false), (Playable(game, shock, "{R}"), Playable(game, land)));
        Turn(game, P0);
        Land(game, land);
        As(game, shock, "{R}");
        Assert.Equal((P0, "20:18", Zone.Graveyard), (game.State.Object(land).Controller, Lives(game), In(game, shock)));
        Assert.Equal("5/5 Flying", Is(game, As(game, "Mindleecher", "{4}{B}{B}")));
    }

    [Fact]
    public void Rogue_Class_steals_cards_by_combat_damage_and_plays_them_at_level_three()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game);
        var it = Play(game, "Rogue Class", "{U}{B}");
        Deck(game, "Shock Plains", P1);
        var (shock, land) = (game.P1().Library[0], game.P1().Library[1]);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(Zone.Library, In(game, shock));
        Raid(game, mine);
        Turn(game, P0);
        Raid(game, mine);
        Assert.Equal(("Exile down 0", "Exile down 0"), (Veiled(game, shock), Veiled(game, land)));
        Go(game, Step.Main2);
        Assert.Equal((false, false, ""), (Playable(game, shock, "{R}"), Playable(game, land), Is(game, mine)[3..]));
        OnlyAsASorcery(game, it, "{1}{U}{B}", "level 2");
        Pay(game, it, "{1}{U}{B}", "level 2");
        Assert.Equal(("2/2 Menace", false), (Is(game, mine), Playable(game, shock, "{R}")));
        Pay(game, it, "{2}{U}{B}", "level 3");
        Assert.Equal((true, true, false), (Playable(game, shock, "{U}"), Playable(game, land), Playable(game, shock, "{U}", P1)));
        As(game, shock, "{U}");
        Assert.Equal("20:13", Lives(game));
    }

    [Fact]
    public void Scarlet_Witch_Chaotic_Avenger_casts_a_hero_or_noncreature_spell_from_what_she_exiled()
    {
        var game = Start();
        var cards = Deck(game, "Ox:2 Rune:5:Sorcery Elk:2 Forest");
        var hero = Top(game, Body("Hero", type: "Hero", cost: "{6}"));
        game.Emit(new LibraryShuffled(P0, [cards[0], cards[1], cards[2], hero, .. game.P0().Library.Except([cards[0], cards[1], cards[2], hero])]));
        var it = Play(game, "Scarlet Witch, Chaotic Avenger", "{2}{U}{R}");
        Assert.Equal("3/3 Flying", Is(game, it));
        Say(game, "", "no");
        Raid(game, it);
        Assert.Equal("Exile down 0,Exile down 0", $"{Veiled(game, cards[0])},{Veiled(game, cards[1])}");
        Assert.False(Playable(game, cards[1], "{5}"));
        Say(game, "", "Rune");
        Turn(game, P0);
        Raid(game, it);
        Assert.Equal(("Hero,Rune", "Exile,Graveyard,Exile,Exile"), (Offer(game), Zones(game, cards[0], cards[1], cards[2], hero)));
        Say(game, "", "Hero");
        Turn(game, P0);
        Raid(game, it);
        Assert.Equal(Zone.Battlefield, In(game, hero));
    }

    [Fact]
    public void Headliner_Scarlett_stops_blockers_and_plays_a_card_each_upkeep()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game);
        var shock = Deck(game, "Shock Island");
        var it = Play(game, "Headliner Scarlett", "{3}{R}");
        Assert.Equal("3/3 Haste", Is(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Exile down 0", Zone.Library, true), (Veiled(game, shock[0]), In(game, shock[1]), Playable(game, shock[0], "{R}")));
        Dies(game, it);
        Assert.True(Playable(game, shock[0], "{R}"));
        Turn(game, P1);
        Assert.False(Playable(game, shock[0], "{R}"));
        Turn(game, P0);
        Assert.False(Playable(game, shock[0], "{R}"));
        var next = Enter(game, "Headliner Scarlett");
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Declare(game, next);
        Assert.Equal("Foe", Blocks(game, (foe, next)));
        Go(game, Step.Main2);
        Land(game, shock[1]);
    }

    [Fact]
    public void Flamewar_converted_gathers_intel_and_takes_it_up_by_discarding_the_hand()
    {
        var game = Start();
        var cards = Deck(game, "Ox:2 Elk:2 Yak:2");
        var theirs = Put(game, Creature("Spy"), P1, Zone.Exile);
        game.Emit(new CountersChanged(theirs, "intel", 1));
        var it = Way(game, "Flamewar, Brash Veteran // Flamewar, Streetwise Operative", "{B}{R}", "converted");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("2/1 Deathtouch,Menace", Is(game, it));
        Raid(game, it);
        Assert.Equal(("Exile,Exile,Library", "1,1", "Flamewar, Brash Veteran"), (Zones(game, cards), Counted(game, "intel", cards[0], cards[1]), NameOf(game, it).Split(" // ")[0]));
        Assert.Equal((true, true, false, "3/2"), (game.State.Object(cards[0]).FaceDown, game.State.Object(cards[1]).FaceDown, game.State.Object(cards[0]).IsKnownTo(P1), PT(game, it)));
        Lay(game, "hand Island, hand Swamp");
        Pay(game, it, "{1}", "discard");
        Assert.Equal(("Elk,Ox", "Island,Swamp", Zone.Exile), (HandOf(game), GraveOf(game), In(game, theirs)));
    }

    [Fact]
    public void Flamewar_Brash_Veteran_sacrifices_another_artifact_to_grow_and_convert()
    {
        var game = Start();
        var it = Way(game, "Flamewar, Brash Veteran // Flamewar, Streetwise Operative", "{1}{B}{R}", "front");
        Assert.Equal(("3/2", false), (Is(game, it), Offered(game, it, "", "sacrifice")));
        var stone = Stone(game);
        OnlyAsASorcery(game, it, "", "sacrifice");
        Pay(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, "3/2 Deathtouch,Menace", "Flamewar, Streetwise Operative", 1), (In(game, stone), Is(game, it), NameOf(game, it), Counters(game, it)));
        Turn(game, P1);
        Assert.Equal("Black Red Artifact Vehicle", Looks(game, it));
    }

    [Fact]
    public void Gonti_Canny_Acquisitor_steals_one_card_a_combat_and_plays_it_cheaper_with_any_mana()
    {
        var game = Start();
        var (one, two) = (Mine(game), Mine(game));
        var it = Play(game, "Gonti, Canny Acquisitor", "{2}{B}{G}{U}");
        Assert.Equal("5/5", Is(game, it));
        var cards = Deck(game, "Ox:0 Plains", P1);
        var ox = Top(game, Creature("Yak", cost: "{2}{W}"), P1);
        Raid(game, one, two);
        Assert.Equal(("Exile down 0", Zone.Library), (Veiled(game, ox), In(game, cards[0])));
        Go(game, Step.Main2);
        Dies(game, it);
        Assert.Equal((true, false, false), (Playable(game, ox, "{R}{R}{R}"), Playable(game, ox, "{R}{R}"), Playable(game, ox, "{W}{W}{W}", P1)));
        Enter(game, "Gonti, Canny Acquisitor");
        Assert.False(For(game, Held(game, Creature("Own", cost: "{2}{W}")), "{1}{W}"));
        Turn(game, P1);
        Turn(game, P0);
        As(game, ox, "{R}{R}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, ox), game.State.Object(ox).Controller));
    }

    [Fact]
    public void Rakdos_the_Muscle_plays_cards_for_the_mana_value_of_what_you_sacrifice()
    {
        var game = Start(new Do("P1"));
        var (mine, small) = (Mine(game, name: "Mine", cost: "{2}{G}"), Mine(game, name: "Small", cost: "{G}"));
        var it = Play(game, "Rakdos, the Muscle", "{2}{B}{B}{R}");
        Assert.Equal("6/5 Flying,Trample", Is(game, it));
        var cards = Deck(game, "Plains Shock Elk:2 Yak:1", P1);
        Say(game, "sacrifice", "Mine");
        Pay(game, it, "", "sacrifice");
        Assert.Equal((Zone.Graveyard, "6/5 Flying,Indestructible,Trample", true), (In(game, mine), Is(game, it), Tapped(game, it)));
        Assert.Equal(("Exile,Exile,Exile,Library", false), (Zones(game, cards), Offered(game, it, "", "sacrifice")));
        Assert.Equal((true, true, false), (Playable(game, cards[0]), Playable(game, cards[1], "{U}"), Playable(game, cards[1], "{R}", P1)));
        As(game, cards[1], "{U}");
        Assert.Equal("20:18", Lives(game));
        Go(game, Step.End);
        Turn(game, P1);
        Assert.Equal("6/5 Flying,Trample", Is(game, it));
        game.Sacrifice(P0, small);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, cards[3]));
        Turn(game, P0);
        Assert.Equal((false, true), (Playable(game, cards[2], "{2}"), Playable(game, cards[3], "{U}")));
        Go(game, Step.End);
        Turn(game, P0);
        Assert.False(Playable(game, cards[3], "{U}"));
    }

    [Fact]
    public void Dead_Mans_Chest_casts_spells_from_the_library_of_the_enchanted_creature()
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        var foe = Foe(game, 3, 3);
        var it = Play(game, "Dead Man's Chest", "{1}{B}");
        Assert.Equal((foe, "Foe"), (On(game, it), Offer(game)));
        var cards = Deck(game, "Plains Shock Yak:2 Elk:2", P1);
        Dies(game, foe);
        Assert.Equal(("Exile,Exile,Exile,Library", Zone.Graveyard), (Zones(game, cards), In(game, it)));
        Assert.Equal((false, true, true, false), (Playable(game, cards[0]), Playable(game, cards[1], "{U}"), Playable(game, cards[2], "{R}{R}"), Playable(game, cards[1], "{R}", P1)));
        Turn(game, P1);
        Turn(game, P0);
        As(game, cards[2], "{R}{R}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, cards[2]), game.State.Object(cards[2]).Controller));
    }

    [Fact]
    public void Grime_Gorger_eats_one_card_of_each_type_from_the_defenders_graveyard()
    {
        var game = Start();
        Lay(game, "their grave Ox 2/2, their grave Elk 2/2, their grave Bot is Artifact-Creature, their grave Shock, their grave Plains, grave Yak 2/2, grave Opt");
        var it = Play(game, "Grime Gorger", "{2}{B}{G}");
        Assert.Equal("3/3 Menace", Is(game, it));
        Declare(game, it);
        // A creature, the artifact, an instant and a land; the other creature stays.
        Assert.Equal((1, 2, "7/7"), (Buried(game, P1), Buried(game), PT(game, it)));
        Assert.Equal((Zone.Exile, Zone.Exile, Zone.Exile), (In(game, Id(game, "Bot")), In(game, Id(game, "Shock")), In(game, Id(game, "Plains"))));
        Strike(game);
        Turn(game, P0);
        Say(game, "", "none");
        Declare(game, it);
        Assert.Equal((1, "7/7"), (Buried(game, P1), PT(game, it)));
    }

    [Fact]
    public void Pako_Arcane_Retriever_fetches_a_card_from_each_library_and_grows_for_noncreatures()
    {
        var game = Start(new Do("P0"));
        Shelve(game, "Haldan, Avid Arcanist");
        var it = Play(game, "Pako, Arcane Retriever", "{3}{R}{G}");
        Assert.Equal(("3/3 Haste", "Haldan, Avid Arcanist"), (Is(game, it), HandOf(game)));
        var (ox, opt) = (Deck(game, "Ox:2 Forest"), Deck(game, "Opt Plains", P1));
        Declare(game, it);
        Assert.Equal(("Exile,Library", "Exile,Library", "1,1", "4/4"), (Zones(game, ox), Zones(game, opt), Counted(game, "fetch", ox[0], opt[0]), PT(game, it)));
        Strike(game);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData("Shock", "Graveyard,Exile", 15)]
    [InlineData("Yak", "Exile,Battlefield", 17)]
    public void Nathan_Drake_Treasure_Hunter_casts_one_of_the_top_cards_with_any_mana_for_what_is_not_his(string pick, string zones, int life)
    {
        var game = Start();
        var it = Play(game, "Nathan Drake, Treasure Hunter", "{U}{B}{R}");
        Assert.Equal("3/2 FirstStrike", Is(game, it));
        var (own, yak) = (Top(game, Named("Shock")), Top(game, Creature("Yak", cost: "{1}{W}"), P1));
        Say(game, "", pick);
        Say(game, "target", "P1");
        Lay(game, "2 Mountain");
        Declare(game, it);
        Assert.Equal(zones, Zones(game, own, yak));
        Strike(game);
        Assert.Equal(life, Life(game, P1));
        // Only as the ability resolved.
        Assert.False(Playable(game, pick == "Shock" ? yak : own, "{R}{R}{W}"));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Mountain").ToList()) game.Emit(new Tapped(land.Id));
        var (theirs, mine) = (Put(game, "Goblin Balloon Brigade", P1), Put(game, "Goblin Balloon Brigade"));
        Give(game, theirs, P0);
        Assert.Equal((true, false), (Offered(game, theirs, "{U}"), Offered(game, mine, "{U}")));
    }

    [Fact]
    public void Cunning_Rhetoric_takes_a_card_for_each_attack_on_you_or_your_planeswalkers()
    {
        var game = Start(new Do("P1"));
        Play(game, "Cunning Rhetoric", "{2}{B}");
        var (one, two) = (Foe(game), Foe(game));
        var walker = Enter(game, "Jace Beleren");
        var cards = Deck(game, "Shock Plains Ox:2", P1);
        Turn(game, P1);
        Declare(game, one, two);
        Assert.Equal(("Exile,Library,Library", false, true), (Zones(game, cards), Playable(game, cards[0], "{R}", P1), Playable(game, cards[0], "{U}")));
        Strike(game);
        Turn(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [one], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(one, TargetRef.Of(walker))));
        Settle(game);
        Assert.Equal("Exile,Exile,Library", Zones(game, cards));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Land(game, cards[1]);
        As(game, cards[0], "{U}");
        Assert.Equal((P0, "16:18"), (game.State.Object(cards[1]).Controller, Lives(game)));
        Declare(game, Mine(game));
        Assert.Equal(Zone.Library, In(game, cards[2]));
    }

    [Theory]
    [InlineData(8, "{3}{R}{R}{R}", "Shock", 18)]
    [InlineData(9, "{R}{R}{R}", "Shock", 18)]
    [InlineData(9, "{R}{R}{R}", "Ox", 20)]
    public void Capricious_Hellraiser_is_cheaper_with_a_full_graveyard_and_casts_a_copy_from_it(int cards, string mana, string card, int life)
    {
        var game = Start(new Do("Shock|P1"));
        for (var i = 0; i < cards; i++) Grave(game, card == "Shock" ? Named("Shock") : Creature("Ox"));
        var it = Way(game, "Capricious Hellraiser", mana, null);
        Assert.Equal(("4/4 Flying", $"20:{life}"), (Is(game, it), Lives(game)));
        Assert.Equal((cards - 3, 3), (Buried(game), game.P0().Exile.Count));
    }

    [Fact]
    public void The_Great_Goblin_avenges_Goblins_Orcs_and_Armies_and_burns_for_their_counters()
    {
        var game = Start();
        var (goblin, orc, army, bear) = (Mine(game, type: "Goblin", name: "Gob"), Mine(game, type: "Orc"), Mine(game, type: "Army"), Mine(game, name: "Ted"));
        var theirs = Foe(game, type: "Goblin");
        var it = Play(game, "The Great Goblin", "{1}{B}{R}");
        Assert.Equal("3/2", Is(game, it));
        Say(game, "", "Gob");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(("20:18", 1), (Lives(game), Counters(game, goblin)));
        Say(game, "", "Ted");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal("20:18", Lives(game));
        var cards = Deck(game, "Shock Island Opt");
        Dies(game, bear);
        Dies(game, theirs);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Dies(game, goblin);
        Assert.Equal("Exile,Library,Library", Zones(game, cards));
        Turn(game, P1);
        Dies(game, orc);
        Dies(game, army);
        Assert.Equal("Exile,Exile,Exile", Zones(game, cards));
        Assert.True(Playable(game, cards[0], "{R}"));
        Turn(game, P0);
        Assert.Equal((true, true, true), (Playable(game, cards[0], "{R}"), Playable(game, cards[1]), Playable(game, cards[2], "{U}")));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{R}"));
        Deck(game, "Ox:2");
        Dies(game, it);
        Assert.Equal("Ox", Tops(game, 1));
    }

    [Fact]
    public void Rassilon_the_War_President_exiles_a_card_each_upkeep_and_conspires_from_exile()
    {
        var game = Start(new Do("P1"));
        var (one, two) = (Mine(game, cost: "{R}"), Mine(game, cost: "{R}"));
        var it = Play(game, "Rassilon, the War President", "{3}{U}{B}");
        Assert.Equal("3/4", Is(game, it));
        var cards = Deck(game, "Shock Island");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(("18:20", "Exile,Library"), (Lives(game), Zones(game, cards)));
        Turn(game, P1);
        Turn(game, P0);
        As(game, "Shock", "{R}");
        Assert.Equal(("18:18", "UU"), (Lives(game), Turned(game, one, two)));
        As(game, cards[0], "{R}");
        Assert.Equal(("18:14", "TT"), (Lives(game), Turned(game, one, two)));
    }

    [Fact]
    public void Tempered_in_Solitude_gives_a_card_for_an_attack_alone()
    {
        var game = Start();
        var (one, two) = (Mine(game), Mine(game));
        Play(game, "Tempered in Solitude", "{1}{R}");
        var cards = Deck(game, "Shock Island");
        Declare(game, one, two);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Strike(game);
        Turn(game, P0);
        Declare(game, one);
        Assert.Equal(("Exile,Library", true), (Zones(game, cards), Playable(game, cards[0], "{R}")));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{R}"));
    }

    [Fact]
    public void Laelia_the_Blade_Reforged_grows_with_each_exile_from_your_library_or_graveyard()
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Play(game, "Laelia, the Blade Reforged", "{2}{R}");
        Assert.Equal("2/2 Haste", Is(game, it));
        var cards = Deck(game, "Shock Island");
        Declare(game, it);
        Assert.Equal(("Exile,Library", "3/3", true), (Zones(game, cards), PT(game, it), Playable(game, cards[0], "{R}")));
        Lay(game, "grave Ox 2/2, grave Elk 2/2, their grave Yak 2/2");
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal((0, "4/4"), (Buried(game), PT(game, it)));
        game.MoveToZone(Held(game, Creature("Ox")), Zone.Exile);
        game.MoveToZone(game.P1().Library[0], Zone.Exile);
        Settle(game);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{R}"));
    }

    [Fact]
    public void Syr_Carah_the_Bold_exiles_a_card_when_she_or_a_spell_burns_a_player()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game, 0, 9);
        var it = Play(game, "Syr Carah, the Bold", "{3}{R}{R}");
        Assert.Equal("3/3", Is(game, it));
        var cards = Deck(game, "Shock Opt Island Yak:1 Elk:2");
        Pay(game, it, "{T}");
        Assert.Equal(("20:19", "Exile,Library,Library,Library,Library", true), (Lives(game), Zones(game, cards), Playable(game, cards[0], "{R}")));
        As(game, "Shock", "{R}");
        Say(game, "", "P0");
        As(game, "Shock", "{R}");
        Assert.Equal(("18:17", "Exile,Exile,Exile,Library,Library"), (Lives(game), Zones(game, cards)));
        Say(game, "", "Foe");
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Hit(game, Mine(game), P1, 2);
        Assert.Equal(Zone.Library, In(game, cards[3]));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{R}"));
        Turn(game, P0);
        Raid(game, it);
        Assert.Equal(Zone.Exile, In(game, cards[3]));
    }

    [Fact]
    public void Inti_Seneschal_of_the_Sun_discards_for_a_counter_and_a_card_until_the_next_end_step()
    {
        var game = Start();
        var mine = Mine(game);
        Mine(game, name: "Home");
        var it = Play(game, "Inti, Seneschal of the Sun", "{1}{R}");
        Assert.Equal("2/2", Is(game, it));
        var cards = Deck(game, "Shock Opt Island");
        Say(game, "target", "Mine");
        Say(game, "attacking", "Mine");
        Lay(game, "hand Ox 2/2");
        Declare(game, it, mine);
        Assert.Equal(("3/3 Trample", "Ox", "Inti, Seneschal of the Sun,Mine", "Exile,Library,Library"), (Is(game, mine), GraveOf(game), Offer(game), Zones(game, cards)));
        Assert.True(Playable(game, cards[0], "{R}"));
        Strike(game);
        Go(game, Step.End);
        Turn(game, P1);
        Assert.Equal(("3/3", false), (Is(game, mine), Playable(game, cards[0], "{R}")));
        game.Discard(P0, Held(game, Creature("Elk")));
        Settle(game);
        game.Discard(P1, Held(game, Creature("Yak"), P1));
        Settle(game);
        Assert.Equal(("Exile,Exile,Library", true), (Zones(game, cards), Playable(game, cards[1], "{U}")));
        Turn(game, P0);
        Assert.True(Playable(game, cards[1], "{U}"));
        Go(game, Step.End);
        Turn(game, P1);
        Assert.False(Playable(game, cards[1], "{U}"));
    }

    [Fact]
    public void Gwen_Stacy_plays_her_card_while_you_control_her_and_becomes_Ghost_Spider()
    {
        var game = Start(new Do("P1"));
        var cards = Deck(game, "Shock Opt");
        var it = Way(game, "Gwen Stacy // Ghost-Spider", "{1}{R}", null);
        Assert.Equal(("2/1", "Exile,Library", true), (Is(game, it), Zones(game, cards), Playable(game, cards[0], "{R}")));
        Turn(game, P1);
        Turn(game, P0);
        OnlyAsASorcery(game, it, "{2}{U}{R}{W}", "transform");
        Pay(game, it, "{2}{U}{R}{W}", "transform");
        Assert.Equal(("4/4 Flying,Haste,Vigilance", "Ghost-Spider"), (Is(game, it), NameOf(game, it)));
        As(game, cards[0], "{R}");
        Assert.Equal(("5/5", "20:18"), (PT(game, it), Lives(game)));
        var other = As(game, "Gwen Stacy // Ghost-Spider", "{1}{R}");
        Assert.Equal((Zone.Exile, true), (In(game, cards[1]), Playable(game, cards[1], "{U}")));
        Dies(game, other);
        Assert.False(Playable(game, cards[1], "{U}"));
    }

    [Fact]
    public void Ghost_Spider_grows_with_what_is_played_from_exile_and_spends_two_counters_for_a_card()
    {
        var game = Start();
        var it = Way(game, "Gwen Stacy // Ghost-Spider", "{2}{U}{R}{W}", "back");
        Assert.Equal((0, "4/4 Flying,Haste,Vigilance"), (game.P0().Exile.Count, Is(game, it)));
        Spell(game, "{1}");
        Assert.Equal("4/4", PT(game, it));
        var cards = Deck(game, "Island Shock");
        Count(game, it, "+1/+1", 1);
        Assert.False(Offered(game, it));
        Count(game, it, "charge", 1);
        Pay(game, it);
        Assert.Equal((0, 0, "4/4"), (Counters(game, it), Counters(game, it, "charge"), PT(game, it)));
        Land(game, cards[0]);
        Assert.Equal("5/5", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal((true, "4/4"), (Playable(game, cards[1], "{R}"), PT(game, it)));
        Turn(game, P1);
        Assert.False(Playable(game, cards[1], "{R}"));
    }

    [Fact]
    public void Bard_Class_favors_legends_with_counters_cheaper_colors_and_cards()
    {
        var game = Start();
        var it = Play(game, "Bard Class", "{R}{G}");
        Assert.Equal(("3/3", "2/2"), (PT(game, As(game, Hero("Ann"), "{1}{W}")), PT(game, As(game, Creature("Ox"), "{1}{G}"))));
        Assert.Equal("2/2", PT(game, Come(game, Hero("Foe"), P1)));
        var (cheap, hard, plain) = (Held(game, Hero("Bea", cost: "{2}{R}")), Held(game, Hero("Cid", cost: "{1}{R}{R}{G}")), Held(game, Creature("Yak", cost: "{1}{R}{G}")));
        Assert.False(For(game, cheap, "{2}"));
        OnlyAsASorcery(game, it, "{R}{G}", "level 2");
        Pay(game, it, "{R}{G}", "level 2");
        Assert.Equal((true, false, true, false, false), (For(game, cheap, "{2}"), For(game, cheap, "{1}"), For(game, hard, "{1}{R}"), For(game, hard, "{2}"), For(game, plain, "{1}")));
        var cards = Deck(game, "Shock Island Opt");
        As(game, cheap, "{2}");
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Pay(game, it, "{3}{R}{G}", "level 3");
        As(game, plain, "{1}{R}{G}");
        Assert.Equal(Zone.Library, In(game, cards[0]));
        As(game, hard, "{1}{R}");
        Assert.Equal(("Exile,Exile,Library", true, true, "3/3"), (Zones(game, cards), Playable(game, cards[0], "{R}"), Playable(game, cards[1]), PT(game, hard)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (Playable(game, cards[0], "{R}"), Playable(game, cards[1])));
    }

    [Fact]
    public void Shadow_Urchin_turns_the_counters_of_the_dead_into_cards()
    {
        var game = Start();
        var (weak, big, bare) = (Mine(game, 1, 1, "Weak"), Mine(game, 2, 2, "Big"), Mine(game, name: "Bare"));
        var it = Play(game, "Shadow Urchin", "{2}{B}");
        Assert.Equal("3/4", Is(game, it));
        var cards = Deck(game, "Shock Island Opt Opt Opt");
        Say(game, "", "Weak");
        Declare(game, it);
        Assert.Equal((Zone.Graveyard, "Exile,Library,Library,Library,Library"), (In(game, weak), Zones(game, cards)));
        Strike(game);
        Dies(game, bare);
        Dies(game, Foe(game));
        Assert.Equal(Zone.Library, In(game, cards[1]));
        Assert.True(Playable(game, cards[0], "{R}"));
        Go(game, Step.End);
        Count(game, big, "+1/+1", 2);
        Count(game, big, "charge", 1);
        Dies(game, big);
        Assert.Equal("Exile,Exile,Exile,Exile,Library", Zones(game, cards));
        Turn(game, P1);
        Assert.Equal((false, true), (Playable(game, cards[0], "{R}"), Playable(game, cards[2], "{U}")));
        Turn(game, P0);
        Assert.Equal((true, true), (Playable(game, cards[1]), Playable(game, cards[2], "{U}")));
    }

    [Theory]
    [InlineData("Foe", "Exile,Battlefield", "20:24")]
    [InlineData("Mine", "Battlefield,Exile", "23:20")]
    [InlineData("none", "Battlefield,Battlefield", "20:20")]
    public void Solitude_exiles_another_creature_for_life_to_its_controller(string pick, string zones, string lives)
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 4, 5), Mine(game, 3, 2));
        Say(game, "", pick);
        var it = Play(game, "Solitude", "{3}{W}{W}");
        Assert.Equal(("3/2 Flash,Lifelink", zones, lives, "Foe,Mine"), (Is(game, it), Zones(game, foe, mine), Lives(game), Offer(game)));
    }

    [Fact]
    public void Solitude_evoked_exiles_a_white_card_and_is_sacrificed()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 5);
        var it = Held(game, "Solitude");
        Held(game, Creature("Green"));
        Assert.False(For(game, it, "", "with evoke"));
        var white = Held(game, Creature("White", cost: "{W}"));
        As(game, it, "", "with evoke");
        Assert.Equal(("Graveyard,Exile,Exile", "20:24"), (Zones(game, it, white, foe), Lives(game)));
    }

    [Fact]
    public void Captain_Marvel_Shooting_Star_exiles_as_she_comes_and_attacks_and_gains_what_was_exiled()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 2);
        var it = Play(game, "Captain Marvel, Shooting Star", "{5}{W}{W}");
        Assert.Equal(("6/6 Flying", Zone.Exile, "23:23"), (Is(game, it), In(game, foe), Lives(game)));
        game.MoveToZone(Grave(game, Creature("Dead")), Zone.Exile);
        game.MoveToZone(Stone(game), Zone.Exile);
        Dies(game, Foe(game, name: "Other"));
        Assert.Equal("23:23", Lives(game));
        // She may be the target herself: her power for her controller, and nothing more.
        Say(game, "", "Captain Marvel, Shooting Star");
        Declare(game, it);
        Assert.Equal((Zone.Exile, "29:23"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("grave Rune is Sorcery {4}{R}, grave Ox 2/2, their grave Opt", "Rune", "5/5")]
    [InlineData("grave Opt, grave Ox 2/2", "Opt", "3/3")]
    [InlineData("grave Ox 2/2, their grave Opt", "", "2/2")]
    public void Torrent_Sculptor_grows_by_half_the_mana_value_of_a_spell_in_your_graveyard(string cards, string exiled, string size)
    {
        var game = Start();
        Lay(game, cards);
        var it = Way(game, "Torrent Sculptor // Flamethrower Sonata", "{2}{U}{U}", "front");
        Assert.Equal((size, exiled, ""), (Is(game, it).Split(' ')[0], ExileOf(game), ExileOf(game, P1)));
        Lay(game, "their 1 Mountain");
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Lay(game, "their 2 Mountain");
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Rune is Sorcery {4}{R}", 5)]
    [InlineData("Ox 2/2 {5}", 0)]
    public void Flamethrower_Sonata_burns_for_the_spell_discarded(string discarded, int damage)
    {
        var game = Start();
        var foe = Foe(game, 0, 9);
        Mine(game);
        var card = Lay(game, "hand " + discarded)[0];
        As(game, "Torrent Sculptor // Flamethrower Sonata", "{1}{R}", "back");
        Assert.Equal((damage, Zone.Graveyard, "Forest"), (Damage(game, foe), In(game, card), HandOf(game)));
    }

    [Fact]
    public void Urborg_Scavengers_have_the_keywords_of_the_cards_they_exiled()
    {
        var game = Start();
        var a = Grave(game, Body("Ace", keywords: "Flying FirstStrike DoubleStrike Deathtouch Haste Hexproof"), P1);
        var b = Grave(game, Body("Bob", keywords: "Indestructible Lifelink Menace Reach Trample Vigilance Defender"));
        Say(game, "", "Ace");
        var it = Play(game, "Urborg Scavengers", "{2}{B}");
        Assert.Equal((Zone.Exile, "3/3 Deathtouch,DoubleStrike,FirstStrike,Flying,Haste,Hexproof"), (In(game, a), Is(game, it)));
        Say(game, "", "Bob");
        Declare(game, it);
        Assert.Equal((Zone.Exile, "4/4 Deathtouch,DoubleStrike,FirstStrike,Flying,Haste,Hexproof,Indestructible,Lifelink,Menace,Reach,Trample,Vigilance"), (In(game, b), Is(game, it)));
        game.MoveToZone(a, Zone.Hand);
        Settle(game);
        Assert.Equal("4/4 Indestructible,Lifelink,Menace,Reach,Trample,Vigilance", Is(game, it));
        var other = Enter(game, "Urborg Scavengers");
        Assert.Equal("2/2", Is(game, other));
    }

    [Fact]
    public void Armored_Scrapgorger_eats_a_card_whenever_it_becomes_tapped_and_grows_with_three_oil()
    {
        var game = Start();
        Lay(game, "grave Ox 2/2, their grave Elk 2/2, their grave Yak 2/2");
        var it = Play(game, "Armored Scrapgorger", "{1}{G}");
        Assert.Equal(("0/3", "BGRUW"), (Is(game, it), TapsFor(game, it)));
        for (var oil = 1; oil <= 3; oil++)
        {
            Assert.Equal("0/3", PT(game, it));
            game.Tap(it);
            Settle(game);
            Assert.Equal((oil, oil), (Counters(game, it, "oil"), game.P0().Exile.Count + game.P1().Exile.Count));
            game.Untap(it);
        }
        Assert.Equal("3/3", PT(game, it));
        game.Tap(it);
        Settle(game);
        Assert.Equal(3, Counters(game, it, "oil"));
    }

    [Fact]
    public void Armored_Scrapgorger_eats_as_it_taps_for_mana()
    {
        var game = Start();
        var ox = Grave(game, Creature("Ox"), P1);
        var it = Enter(game, "Armored Scrapgorger");
        As(game, Held(game, Trick("{U}")), "");
        Assert.Equal((true, Zone.Exile, 1), (Tapped(game, it), In(game, ox), Counters(game, it, "oil")));
    }

    [Fact]
    public void Eon_Frolicker_gives_a_turn_away_behind_protection_from_that_player()
    {
        var game = Start(second: new Do("P0"));
        var (mine, walker, foe) = (Mine(game), Enter(game, "Jace Beleren"), Foe(game));
        var it = Play(game, "Eon Frolicker", "{2}{U}{U}");
        Assert.Equal(("5/5 Flying", P1), (Is(game, it), Assert.Single(game.ExtraTurns)));
        Turn(game, P1);
        var bolt = Held(game, "Lightning Bolt", P1);
        As(game, bolt, "{R}", by: P1);
        var offered = Offer(game, "", P1).Split(',');
        Assert.Equal((false, false, true, true), (offered.Contains("P0"), offered.Contains("Jace Beleren"), offered.Contains("Mine"), offered.Contains("P1")));
        Raid(game, foe);
        Assert.Equal((20, false), (Life(game), Tapped(game, mine)));
        Turn(game, P0);
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Eon_Frolicker_that_was_not_cast_gives_nothing()
    {
        var game = Start(second: new Do("P0"));
        Enter(game, "Eon Frolicker");
        Assert.Empty(game.ExtraTurns);
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("their Rock is Artifact", "Graveyard", 1)]
    [InlineData("their Darksteel Citadel", "Battlefield", 0)]
    public void Sylvan_Primordial_fetches_a_Forest_for_each_permanent_it_destroyed(string board, string zone, int forests)
    {
        var game = Start();
        Lay(game, "their Ox 2/2, Stone is Artifact");
        var it = Lay(game, board)[0];
        var primordial = Play(game, "Sylvan Primordial", "{5}{G}{G}");
        Assert.Equal(("6/8 Reach", zone, forests), (Is(game, primordial), Zones(game, it), On(game, "Forest")));
        Assert.Single(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0);
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Storm_of_Forms_is_copied_for_each_kind_of_counter_you_have()
    {
        var game = Start();
        var (one, two) = (Mine(game), Mine(game));
        Count(game, one, "+1/+1", 2);
        Count(game, two, "+1/+1", 1);
        Count(game, two, "charge", 1);
        Count(game, Foe(game, name: "Oiled"), "oil", 1);
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"), Foe(game, name: "D")];
        Put(game, "Plains", P1);
        Of(game).Fresh = true;
        Say(game, "", "A|B|C|D");
        Play(game, "Storm of Forms", "{3}{U}");
        Assert.Equal((3, 3, 2), (foes.Count(x => In(game, x) == Zone.Hand), Hand(game, P1), game.Log.OfType<SpellCopied>().Count()));
    }

    [Fact]
    public void Edea_Possessed_Sorceress_borrows_a_creature_each_combat_and_returns_what_dies_for_her()
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 3, 3), Mine(game));
        game.Emit(new Tapped(foe));
        var it = Play(game, "Edea, Possessed Sorceress", "{2}{U}{B}{R}");
        Assert.Equal("2/5", Is(game, it)[..3]);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(P1, game.State.Object(foe).Controller);
        Turn(game, P0);
        game.Emit(new Tapped(foe));
        Go(game, Step.BeginCombat);
        Assert.Equal((P0, false, true), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste")));
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, 0), (In(game, mine), Hand(game)));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P1, 1, 0), (In(game, foe), game.State.Object(foe).Controller, Hand(game), Hand(game, P1)));
        Go(game, Step.BeginCombat);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Turn(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void The_Beast_Deathless_Prince_sleeps_while_a_stolen_creature_strikes_its_owner()
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 3, 3), Mine(game));
        game.Emit(new Tapped(foe));
        var it = Play(game, "The Beast, Deathless Prince", "{2}{B}{R}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, P0, false, "3/3 Haste,Menace"), (In(game, it), game.State.Object(foe).Controller, Tapped(game, foe), Is(game, foe)));
        Settle(game);
        Assert.Equal(("6/6", true, 6), (Is(game, it), Tapped(game, it), Counters(game, it, "stun")));
        Raid(game, foe, mine);
        Assert.Equal(("20:15", true, 5, 1), (Lives(game), Tapped(game, it), Counters(game, it, "stun"), Hand(game)));
        Turn(game, P1);
        Assert.Equal((P1, "3/3"), (game.State.Object(foe).Controller, Is(game, foe)));
        Raid(game, foe);
        Assert.Equal((5, 1), (Counters(game, it, "stun"), Hand(game)));
        // The opponent's creature that strikes its owner counts too.
        var lent = Mine(game, name: "Lent");
        Give(game, lent, P1);
        Turn(game, P1);
        Raid(game, lent);
        Assert.Equal((4, 2), (Counters(game, it, "stun"), Hand(game)));
    }

    [Fact]
    public void Jinxed_Choker_goes_back_and_forth_and_chokes_harder()
    {
        var game = Start();
        var it = Play(game, "Jinxed Choker", "{3}");
        Go(game, Step.End);
        Assert.Equal((P1, 1), (game.State.Object(it).Controller, Counters(game, it, "charge")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:19", Lives(game));
        Go(game, Step.End);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, "18:19"), (game.State.Object(it).Controller, Lives(game)));
        Say(game, "", "put");
        Pay(game, it, "{3}");
        Assert.Equal(3, Counters(game, it, "charge"));
        Say(game, "", "remove");
        Pay(game, it, "{3}");
        Assert.Equal(2, Counters(game, it, "charge"));
    }

    [Fact]
    public void Alexios_Deimos_of_Kosmos_changes_hands_each_upkeep_and_cannot_be_sacrificed()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Alexios, Deimos of Kosmos", "{3}{R}");
        Assert.Equal("4/4 Trample", Is(game, it));
        foreach (var gone in new[] { mine, it })
        {
            As(game, "Diabolic Edict", "{1}{B}", by: P1);
            Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, it)));
        }
        Assert.Equal("Alexios, Deimos of Kosmos", Declare(game));
        Strike(game);
        Assert.True(Tapped(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((P1, false, "5/5 Haste,Trample"), (game.State.Object(it).Controller, Tapped(game, it), Is(game, it)));
        // Its owner can't be attacked.
        Assert.Equal("", Declare(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, "6/6 Haste,Trample"), (game.State.Object(it).Controller, Is(game, it)));
        Assert.Equal("Alexios, Deimos of Kosmos", Declare(game));
    }

    [Theory]
    [InlineData(false, "25:15")]
    [InlineData(true, "30:10")]
    public void Kokusho_the_Evening_Star_drains_five_or_what_was_lost(bool doubled, string lives)
    {
        var game = Start();
        if (doubled) Put(game, "Bloodletter of Aclazotz");
        var it = Play(game, "Kokusho, the Evening Star", "{4}{B}{B}");
        Assert.Equal(("5/5 Flying", "20:20"), (Is(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Foe", 23)]
    [InlineData("Lazy", 24)]
    [InlineData("no", 20)]
    public void Brightmare_taps_a_creature_and_gains_its_power(string pick, int life)
    {
        var game = Start();
        var (foe, lazy) = (Foe(game, 3, 3), Foe(game, 4, 4, "Lazy"));
        game.Emit(new Tapped(lazy));
        Say(game, "", pick);
        Assert.Equal("2/3", Is(game, Play(game, "Brightmare", "{2}{W}")));
        Assert.Equal((pick == "Foe" ? "TT" : "UT", life), (Turned(game, foe, lazy), Life(game)));
    }

    [Fact]
    public void Guide_of_Souls_gathers_energy_for_an_Angel()
    {
        var game = Start();
        var it = Play(game, "Guide of Souls", "{W}");
        Assert.Equal(("1/2", 0), (Is(game, it), game.P0().Energy));
        Foe(game);
        Settle(game);
        var mine = Come(game, Creature("Mine"));
        Assert.Equal(("21:20", 1), (Lives(game), game.P0().Energy));
        Come(game, Creature("Two"));
        Declare(game, mine);
        Assert.Equal((2, "2/2"), (game.P0().Energy, Is(game, mine)));
        Strike(game);
        Come(game, Creature("Three"));
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal((0, "4/4 Green Creature Angel Bear", "4/4 Flying"), (game.P0().Energy, Looks(game, mine), Is(game, mine)));
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal((1, "4/4 Green Creature Angel Bear", "23:18"), (Counters(game, mine, "flying"), Looks(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData("Foe", false, 23, "2/2 Menace")]
    [InlineData("no", false, 23, "2/2")]
    [InlineData("Foe", true, 20, "")]
    public void Absolving_Lammasu_clears_all_suspects_and_dying_names_one(string pick, bool gone, int life, string after)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Say(game, "", "Trick|Foe");
        Spell(game, "{1}", by: P1, settle: false);
        As(game, "Reasonable Doubt", "{1}{U}");
        Assert.Equal("2/2 Menace", Is(game, foe));
        var it = Play(game, "Absolving Lammasu", "{4}{W}");
        Assert.Equal(("4/3 Flying", "2/2"), (Is(game, it), Is(game, foe)));
        Say(game, "", pick);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((life, "2/2"), (Life(game), Is(game, mine)));
        if (gone) return;
        Assert.Equal(after, Is(game, foe));
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal(pick == "Foe" ? "" : "Foe", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Kardur_Doomscourge_drives_creatures_to_attack_and_profits_when_they_die()
    {
        var game = Start();
        var it = Play(game, "Kardur, Doomscourge", "{2}{B}{R}");
        Assert.Equal("4/3", Is(game, it));
        var (foe, two) = (Foe(game), Foe(game, name: "Two"));
        var mine = Mine(game);
        Turn(game, P1);
        Assert.Equal("Foe,Two", Declare(game));
        Dies(game, mine);
        Assert.Equal("20:20", Lives(game));
        Dies(game, foe);
        Assert.Equal("21:19", Lives(game));
        Strike(game);
        Dies(game, two);
        Assert.Equal("19:19", Lives(game));
        Turn(game, P0);
        Declare(game, it);
        Dies(game, it);
        Assert.Equal("20:18", Lives(game));
        var late = Foe(game);
        Turn(game, P1);
        Assert.Equal("", Declare(game));
    }

    [Fact]
    public void Cruel_Celebrant_drains_for_each_creature_or_planeswalker_you_lose()
    {
        var game = Start();
        var it = Play(game, "Cruel Celebrant", "{W}{B}");
        Assert.Equal("1/2", Is(game, it));
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        Dies(game, Enter(game, "Jace Beleren", P1));
        Assert.Equal("20:20", Lives(game));
        Dies(game, Enter(game, "Jace Beleren"));
        Assert.Equal("21:19", Lives(game));
        game.DestroyTogether([Mine(game), Mine(game), it]);
        Settle(game);
        Assert.Equal("24:16", Lives(game));
    }

    [Fact]
    public void Thief_of_Hope_drains_for_Spirits_and_arcane_spells_and_shifts_a_small_Spirit()
    {
        var game = Start();
        var it = Play(game, "Thief of Hope", "{2}{B}");
        Assert.Equal("2/2", Is(game, it));
        As(game, Creature("Wisp", type: "Spirit"), "{1}{G}");
        Assert.Equal("21:19", Lives(game));
        As(game, Of("Chant", "Sorcery", "Arcane", "{1}"), "{1}");
        Assert.Equal("22:18", Lives(game));
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal("22:18", Lives(game));
        var (big, small) = (Grave(game, Creature("Big", type: "Spirit", cost: "{3}")), Grave(game, Creature("Small", type: "Spirit", cost: "{2}")));
        Grave(game, Creature("Yak", cost: "{1}"));
        Dies(game, it);
        Assert.Equal("Graveyard,Hand", Zones(game, big, small));
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Blind_Hunter_drains_as_it_enters_and_again_when_the_haunted_creature_dies()
    {
        var game = Start(new Do("Foe|P1"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Blind Hunter", "{2}{W}{B}");
        Assert.Equal(("2/2 Flying", "22:18"), (Is(game, it), Lives(game)));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "22:18"), (In(game, it), Lives(game)));
        Dies(game, other);
        Assert.Equal("22:18", Lives(game));
        Dies(game, foe);
        Assert.Equal("24:16", Lives(game));
    }

    [Fact]
    public void Way_of_the_Paradox_rewards_loyalty_with_life_and_a_land()
    {
        var game = Start();
        game.Emit(new Tapped(PlayLand(game, "Forest")));
        var land = Held(game, "Island");
        Play(game, "Way of the Paradox", "{2}{G}");

        var jace = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Blue Planeswalker Jace", 5, false), (Looks(game, jace), Loyalty(game, jace), Playable(game, land)));

        Loyal(game, jace, "[-1]");
        Assert.Equal((4, "21:20", "1", true), (Loyalty(game, jace), Lives(game), Surveiled(game), Playable(game, land)));
        Land(game, land);
        Assert.False(Playable(game, Held(game, "Swamp")));
        var hand = Hand(game);
        Turn(game, P0);
        Loyal(game, jace, "[-3]");
        Assert.Equal((1, "22:20", hand + 1), (Loyalty(game, jace), Lives(game), Hand(game)));
    }

    [Fact]
    public void Shabraz_the_Skyshark_grows_and_gains_a_life_for_each_card_drawn()
    {
        var game = Start(new Do("P0"));
        Shelve(game, "Brallin, Skyshark Rider");
        var it = Play(game, "Shabraz, the Skyshark", "{3}{W}{U}");
        Assert.Equal(("3/3 Flying", "Brallin, Skyshark Rider", "20:20"), (Is(game, it), HandOf(game), Lives(game)));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal(("5/5", "22:20"), (PT(game, it), Lives(game)));
        var (human, bear) = (Mine(game, type: "Human", name: "Ann"), Mine(game));
        Assert.Equal((true, true, false), (Offered(game, it, "{W}"), Offered(game, it, "{U}"), Offered(game, it, "{R}")));
        Say(game, "", "Ann");
        Pool(game, "{U}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("2/2 Flying", "2/2"), (Is(game, human), Is(game, bear)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, human));
    }

    [Fact]
    public void Blaster_Hulk_costs_less_for_energy_spent_and_blasts_for_eight()
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game, 0, 9);
        game.Emit(new EnergyChanged(P0, 8));
        game.Emit(new EnergyChanged(P0, -3));
        var it = Way(game, "Blaster Hulk", "{3}{R}{R}", "front");
        Assert.Equal("8/8 Haste", Is(game, it));
        Declare(game, it);
        Assert.Equal((7, 20, 0), (game.P0().Energy, Life(game, P1), Damage(game, foe)));
        Strike(game);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal((1, 8), (game.P0().Energy, 12 - Life(game, P1) + Damage(game, foe)));
        Assert.True(Damage(game, foe) > 0 && Life(game, P1) < 12);
        Turn(game, P0);
        Assert.False(For(game, Held(game, "Blaster Hulk"), "{5}{R}{R}"));
    }

    [Fact]
    public void Optimus_Prime_Hero_bolsters_at_each_end_step_and_returns_as_a_truck()
    {
        var game = Start();
        var (weak, strong) = (Mine(game, 1, 1, "Weak"), Mine(game, 5, 5, "Strong"));
        var it = Way(game, "Optimus Prime, Hero // Optimus Prime, Autobot Leader", "{3}{U}{R}{W}", "front");
        Assert.Equal("4/8", Is(game, it));
        Go(game, Step.End);
        Turn(game, P1, Step.End);
        Assert.Equal("3/3 5/5 4/8", PTs(game, weak, strong, it));
        Turn(game, P0);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Optimus Prime, Autobot Leader", "6/8 Trample"), (In(game, it), NameOf(game, it), Is(game, it)));
    }

    [Theory]
    [InlineData(true, "Optimus Prime, Hero")]
    [InlineData(false, "Optimus Prime, Autobot Leader")]
    public void Optimus_Prime_converted_bolsters_an_attack_and_converts_when_that_creature_connects(bool connects, string name)
    {
        var game = Start();
        var (weak, strong, foe) = (Mine(game, 1, 1, "Weak"), Mine(game, 5, 5, "Strong"), Foe(game, 0, 9));
        var it = Way(game, "Optimus Prime, Hero // Optimus Prime, Autobot Leader", "{2}{U}{R}{W}", "converted");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("6/8 Trample", true), (Is(game, it), Now(game, it).Types.Contains("Creature")));
        Declare(game, strong, weak);
        Assert.Equal("3/3 Trample; 5/5", Is(game, weak, strong));
        if (!connects) Blocks(game, (foe, weak));
        Strike(game);
        Assert.Equal((name, 20 - (connects ? 8 : 5)), (NameOf(game, it).Split(" // ")[0], Life(game, P1)));
        Turn(game, P1);
        Assert.Equal(connects, Now(game, it).Types.Contains("Creature"));
    }

    [Fact]
    public void Colleen_Wing_Street_Samurai_grows_and_scries_as_you_target_your_creatures()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Colleen Wing, Street Samurai", "{1}{W}");
        Assert.Equal("2/2", Is(game, it));
        Say(game, "target", "Mine");
        As(game, "Giant Growth", "{G}", settle: false);
        Top1(game);
        Assert.Equal(("3/3", "1", "2/2"), (PT(game, it), Scried(game), PT(game, mine)));
        Settle(game);
        Say(game, "target", "Foe");
        As(game, "Giant Growth", "{G}");
        Say(game, "target", "Mine", P1);
        As(game, "Giant Growth", "{G}", by: P1);
        Spell(game, "{1}");
        Assert.Equal(("3/3", "1", "8/8"), (PT(game, it), Scried(game), PT(game, mine)));
    }

    [Fact]
    public void Experimental_Lab_manifests_dread_with_counters_and_Staff_Room_turns_it_up()
    {
        var game = Start();
        var cards = Deck(game, "Ox:3 Island");
        Say(game, "", "Ox");
        var it = Way(game, "Experimental Lab // Staff Room", "{3}{G}", "front");
        Assert.Equal((Zone.Battlefield, true, "4/4 Trample", Zone.Graveyard), (In(game, cards[0]), game.State.Object(cards[0]).FaceDown, Is(game, cards[0]), In(game, cards[1])));
        Assert.Equal((2, 1), (Counters(game, cards[0]), Counters(game, cards[0], "trample")));
        Unlock(game, it, "{2}{G}");
        Assert.Single(Manifested(game));
        Turn(game, P0);
        Say(game, "", "face up");
        Raid(game, cards[0]);
        Assert.Equal((false, "4/4 Trample"), (game.State.Object(cards[0]).FaceDown, Is(game, cards[0])));
        var mine = Mine(game);
        Turn(game, P0);
        Say(game, "", "counter");
        Raid(game, mine);
        Assert.Equal("3/3", PT(game, mine));
    }

    [Theory]
    [InlineData("", "3/3 Menace", "20:18", "Forest")]
    [InlineData("hand Ox 2/2", "4/4 Menace", "20:20", "Ox")]
    public void Doctor_Doom_King_of_Latveria_connives_each_combat(string board, string after, string lives, string gone)
    {
        var game = Start();
        Mine(game);
        var it = Play(game, "Doctor Doom, King of Latveria", "{1}{U}{B}{R}");
        Assert.Equal("3/3", Is(game, it));
        Lay(game, board);
        Say(game, "discard", gone);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/3", Is(game, it));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((after, lives, gone), (Is(game, it), Lives(game), GraveOf(game)));
        Turn(game, P1);
        Assert.Equal(after[..3], Is(game, it));
    }

    [Fact]
    public void Karazikar_the_Eye_Tyrant_taps_and_goads_as_you_attack()
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Karazikar, the Eye Tyrant", "{3}{B}{R}");
        Assert.Equal("5/5", Is(game, it));
        Say(game, "", "Foe");
        Declare(game, mine);
        Assert.Equal(("TU", "Foe,Other"), (Turned(game, foe, other), Offer(game)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game));
        Assert.Equal((0, "20:18"), (Hand(game), Lives(game)));
        Strike(game);
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("", Declare(game));
    }

    [Fact]
    public void Killian_Decisive_Mentor_goads_with_enchantments_and_draws_when_the_enchanted_attack()
    {
        var game = Start();
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Killian, Decisive Mentor", "{1}{W}{B}");
        Assert.Equal("2/3", Is(game, it));
        Say(game, "", "Foe");
        Charm(game, P1);
        Settle(game);
        Assert.Equal("UU", Turned(game, foe, other));
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Assert.Equal("TU", Turned(game, foe, other));
        Turn(game, P1);
        Assert.Equal(("Foe", 0), (Declare(game), Hand(game)));
        Strike(game);
        Say(game, "", "no");
        Wear(game, "Pacifism", other, P1);
        Wear(game, "Holy Strength", foe);
        Assert.Equal((0, "TU"), (Hand(game), Turned(game, foe, other)));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Cacophony_Unleashed_destroys_all_but_enchantments_and_rises_with_each_enchantment()
    {
        var game = Start();
        var (mine, foe, nymph) = (Mine(game), Foe(game), Put(game, Creature("Nymph") with { Types = ["Creature", "Enchantment"] }, P1));
        var it = Play(game, "Cacophony Unleashed", "{5}{B}{B}");
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, mine, foe, nymph));
        Assert.Equal(("6/6 Black Creature Enchantment God Nightmare", "6/6 Deathtouch,Menace"), (Looks(game, it), Is(game, it)));
        Assert.Contains("Legendary", Now(game, it).Supertypes);
        Turn(game, P1);
        Assert.Equal("Black Enchantment", Looks(game, it));
        Come(game, Thing("Theirs", "{1}", "Enchantment"), P1);
        Assert.Equal("Black Enchantment", Looks(game, it));
        Come(game, Thing("Own", "{1}", "Enchantment"));
        Assert.Equal("6/6 Deathtouch,Menace", Is(game, it));
    }

    [Fact]
    public void Cacophony_Unleashed_that_was_not_cast_destroys_nothing()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Enter(game, "Cacophony Unleashed");
        Assert.Equal((Zone.Battlefield, "6/6"), (In(game, mine), PT(game, it)));
    }

    [Fact]
    public void Curse_of_Hospitality_has_the_enchanted_player_lose_a_card_to_each_creature_that_connects()
    {
        var game = Start(new Do("P1"));
        var (one, two) = (Mine(game), Mine(game));
        var it = Play(game, "Curse of Hospitality", "{2}{R}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        var cards = Deck(game, "Shock Plains Ox:2", P1);
        Declare(game, one);
        Assert.Equal("2/2 Trample; 2/2", Is(game, one, two));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("2/2", "Exile,Library,Library", false), (Is(game, one), Zones(game, cards), Playable(game, cards[0], "{U}")));
        Raid(game, one, two);
        Go(game, Step.Main2);
        Assert.Equal(("Exile,Exile,Exile", true, true, false), (Zones(game, cards), Playable(game, cards[1]), Playable(game, cards[2], "{U}{U}"), Playable(game, cards[0], "{U}")));
        As(game, cards[2], "{U}{U}");
        Turn(game, P1);
        Assert.Equal((false, false), (Playable(game, cards[1]), Playable(game, cards[1], by: P1)));
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("2/2", Is(game, foe));
        Strike(game);
        Assert.Empty(game.P0().Exile);
    }

    [Fact]
    public void Curse_of_Hospitality_on_its_own_controller_serves_the_attacker()
    {
        var game = Start(new Do("P0"));
        Play(game, "Curse of Hospitality", "{2}{R}");
        var shock = Top(game, "Shock");
        Turn(game, P1);
        Raid(game, Foe(game));
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, true, false), (In(game, shock), Playable(game, shock, "{U}", P1), Playable(game, shock, "{R}")));
    }

    [Fact]
    public void Laughing_Jasper_Flint_casts_as_many_of_their_cards_as_you_have_outlaws()
    {
        var game = Start(new Do("P1"));
        var (stolen, own) = (Foe(game), Mine(game));
        var it = Play(game, "Laughing Jasper Flint", "{1}{B}{R}");
        Assert.Equal("4/3", Is(game, it));
        Give(game, stolen, P0);
        Assert.Equal(("2/2 Green Creature Bear Mercenary", "2/2 Green Creature Bear"), (Looks(game, stolen), Looks(game, own)));
        var cards = Deck(game, "Shock Plains Ox:2", P1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(("Exile,Exile,Library", true, false), (Zones(game, cards), Playable(game, cards[0], "{U}"), Playable(game, cards[1])));
        As(game, cards[0], "{U}");
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.True(Playable(game, cards[2], "{U}{U}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, cards[2], "{U}{U}"));
    }

    [Fact]
    public void Ultima_Origin_of_Oblivion_blights_lands_and_doubles_colorless_mana()
    {
        var game = Start();
        var (plains, castle) = (Put(game, "Plains", P1), Put(game, "Darksteel Citadel", P1));
        var it = Play(game, "Ultima, Origin of Oblivion", "{5}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Say(game, "", "Darksteel Citadel");
        Declare(game, it);
        Assert.Equal((1, "Colorless Artifact Land", false, "C"), (Counters(game, castle, "blight"), Looks(game, castle), Has(game, castle, "Indestructible"), TapsFor(game, castle)));
        Strike(game);
        Turn(game, P0);
        Say(game, "", "Plains");
        Declare(game, it);
        Assert.Equal((1, "Colorless Land", "C"), (Counters(game, plains, "blight"), Looks(game, plains), TapsFor(game, plains)));
        Assert.Contains("Basic", Now(game, plains).Supertypes);
        Dies(game, it);
        Assert.Equal("Colorless Land", Looks(game, plains));
        Count(game, plains, "blight", -1);
        Assert.Equal(("Colorless Land Plains", "W"), (Looks(game, plains), TapsFor(game, plains)));
        // A tap for {C} gives two, a tap for {G} one.
        Enter(game, "Ultima, Origin of Oblivion");
        var (wastes, forest) = (Put(game, "Wastes"), Put(game, "Forest"));
        Go(game, Step.Main2);
        Assert.Equal((2, 1), (Makes(game, wastes), Makes(game, forest)));
        foreach (var land in new[] { wastes, forest }) game.Emit(new Untapped(land));
        game.Emit(new Tapped(forest));
        Assert.True(For(game, Held(game, Creature("Two", cost: "{2}")), ""));
        game.Emit(new Tapped(wastes));
        Lands(game, 1);
        Assert.False(For(game, Held(game, Creature("Two", cost: "{2}")), ""));
    }

    [Theory]
    [InlineData(2, "6/6", 2)]
    [InlineData(1, "3/3", 1)]
    public void Famished_Worldsire_devours_lands_and_digs_for_as_many_cards_as_its_power(int lands, string size, int found)
    {
        var game = Start();
        Lands(game, lands);
        foreach (var x in game.State.Battlefield.ToList()) game.Emit(new Tapped(x.Id));
        Deck(game, "Ox:1 Island Elk:1 Yak:1 Swamp Gnu:1 Mountain");
        int Shuffles() => game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P0);
        var before = Shuffles();
        var it = Play(game, "Famished Worldsire", "{5}{G}{G}{G}");
        Assert.Equal((size, lands), (Is(game, it), Buried(game)));
        Assert.Equal((1, found - 1, 0), (On(game, "Island"), On(game, "Swamp"), On(game, "Mountain")));
        Assert.Equal((found, 1), (game.State.Battlefield.Count(x => Now(game, x.Id).Types.Contains("Land") && x.Tapped), Shuffles() - before));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Spider_Man_Noir_puts_a_counter_on_a_lone_attacker_and_surveils_for_all_it_has()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game));
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "charge", 1);
        var it = Play(game, "Spider-Man Noir", "{4}{B}");
        Assert.Equal("4/4 Menace", Is(game, it));
        Declare(game, mine, other);
        Assert.Equal(("", 1), (Surveiled(game), Counters(game, mine)));
        Strike(game);
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal(("3", 2, 0), (Surveiled(game), Counters(game, mine), Counters(game, it)));
    }

    [Theory]
    [InlineData(1, 2, "Plains")]
    [InlineData(2, 2, "")]
    public void Oreskos_Explorer_finds_a_Plains_for_a_player_with_more_lands(int mine, int theirs, string hand)
    {
        var game = Start();
        Lands(game, mine, "Island");
        Lands(game, theirs, "Island", P1);
        foreach (var x in game.State.Battlefield.ToList()) game.Emit(new Tapped(x.Id));
        Shelve(game, "Plains");
        Shelve(game, "Plains");
        Assert.Equal("2/2", Is(game, Play(game, "Oreskos Explorer", "{1}{W}")));
        Assert.Equal((hand, 1), (HandOf(game), game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P0)));
    }

    [Fact]
    public void Loot_the_Key_to_Everything_opens_a_card_for_each_type_among_your_other_permanents()
    {
        var game = Start();
        Put(game, Thing("Bot", "{1}", "Artifact", "Creature"), P0);
        Charm(game);
        Mine(game);
        Put(game, "Darksteel Citadel");
        Enter(game, "Jace Beleren", P1);
        var it = Play(game, "Loot, the Key to Everything", "{G}{U}{R}");
        Assert.Equal("1/2", Is(game, it));
        var cards = Deck(game, "Shock Island Opt Opt");
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(("Exile,Exile,Exile,Library", true, true), (Zones(game, cards), Playable(game, cards[0], "{R}"), Playable(game, cards[1])));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{R}"));
        Say(game, "target", "Loot, the Key to Everything", P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Lands(game, 1, of: P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Satoru_Umezawa_gives_ninjutsu_and_a_card_the_first_time_each_turn()
    {
        var game = Start();
        var (one, two) = (Mine(game, 1, 1, "One", cost: "{1}"), Mine(game, 1, 1, "Two", cost: "{1}"));
        var it = Play(game, "Satoru Umezawa", "{1}{U}{B}");
        Assert.Equal("2/4", Is(game, it));
        var (ox, elk, opt) = (Held(game, Creature("Ox", 7, 7, cost: "{9}")), Held(game, Creature("Elk", cost: "{9}")), Held(game, "Opt"));
        Deck(game, "Yak:1 Gnu:1 Emu:1 Top:1");
        Say(game, "", "Gnu|One");
        Declare(game, one, two);
        Blocks(game);
        Assert.False(Offered(game, opt, "{2}{U}{B}"));
        Pay(game, ox, "{2}{U}{B}", "ninjutsu");
        Assert.Equal(("Hand,Battlefield", "Elk,Gnu,One,Opt", "Top", "Emu,Yak"), (Zones(game, one, ox), HandOf(game), Tops(game, 1), Bottoms(game, 2)));
        Assert.True(game.State.Object(ox).Attacking && Tapped(game, ox));
        Say(game, "", "Two|Top");
        Pay(game, elk, "{2}{U}{B}", "ninjutsu");
        Assert.Equal(("Hand,Battlefield", "Top"), (Zones(game, two, elk), Tops(game, 1)));
        Strike(game);
        Assert.Equal("20:11", Lives(game));
    }

    [Fact]
    public void Taigam_Sidisis_Hand_skips_the_draw_step_sorts_three_cards_and_withers_with_the_graveyard()
    {
        var game = Start();
        var it = Play(game, "Taigam, Sidisi's Hand", "{3}{U}{B}");
        Assert.Equal("3/4", Is(game, it));
        Deck(game, "Yak:1 Gnu:1 Emu:1 Top:1");
        Say(game, "", "Gnu");
        Turn(game, P0);
        game.PlayTurn(P0);
        Assert.Equal(("Gnu", "Emu,Yak", "Top"), (HandOf(game), GraveOf(game), Tops(game, 1)));
        Turn(game, P0);
        var foe = Foe(game, 5, 5);
        Say(game, "target", "Foe");
        Say(game, "exile", "Emu|Yak");
        Pay(game, it, "{B}{T}");
        Assert.Equal(("3/3", 0, "Emu,Yak"), (PT(game, foe), Buried(game), ExileOf(game)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Choco_Seeker_of_Paradise_looks_at_a_card_for_each_attacking_Bird()
    {
        var game = Start();
        var (one, two, bear) = (Mine(game, type: "Bird"), Mine(game, type: "Bird"), Mine(game));
        var it = Play(game, "Choco, Seeker of Paradise", "{1}{G}{W}{U}");
        Assert.Equal("3/5", Is(game, it));
        var cards = Deck(game, "Ox:1 Island Elk:1 Swamp");
        Say(game, "", "Ox|Island");
        Declare(game, it, one, two, bear);
        Assert.Equal(("Hand,Battlefield,Graveyard,Library", true, "4/5"), (Zones(game, cards), Tapped(game, cards[1]), PT(game, it)));
        Strike(game);
        Turn(game, P0);
        Assert.Equal("3/5", PT(game, it));
        Say(game, "", "no");
        Declare(game, one);
        Assert.Equal((Zone.Graveyard, "3/5"), (In(game, cards[3]), PT(game, it)));
        Strike(game);
        Turn(game, P0);
        var top = game.P0().Library[0];
        Declare(game, bear);
        Assert.Equal(top, game.P0().Library[0]);
        Go(game, Step.Main2);
        PlayLand(game, "Forest");
        Lands(game, 1, of: P1);
        Settle(game);
        Assert.Equal("4/5", PT(game, it));
    }

    [Fact]
    public void Symbiote_Spider_Man_digs_by_the_damage_he_deals_and_finds_a_new_host()
    {
        var game = Start();
        var it = Play(game, "Symbiote Spider-Man", "{2}{U}");
        Assert.Equal("2/4", Is(game, it));
        var cards = Deck(game, "Ox:1 Elk:1 Yak:1 Gnu:1 Emu:1");
        Say(game, "", "Elk|Gnu|Mine");
        Raid(game, it);
        Assert.Equal("Graveyard,Hand,Library,Library,Library", Zones(game, cards));
        Dies(game, it);
        var mine = Mine(game);
        Go(game, Step.Main2);
        Assert.False(Offered(game, it, "{2}{R}"));
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Exile, "3/3"), (In(game, it), PT(game, mine)));
        Turn(game, P0);
        Raid(game, mine);
        Assert.Equal("Graveyard,Hand,Graveyard,Hand,Graveyard", Zones(game, cards));
        Dies(game, mine);
        Assert.False(Offered(game, mine, "{2}{B}"));
    }

    [Fact]
    public void Symbiote_Spider_Man_finds_a_host_only_as_a_sorcery()
    {
        var game = Start();
        Mine(game);
        OnlyAsASorcery(game, Grave(game, "Symbiote Spider-Man"), "{2}{U}");
    }

    [Theory]
    [InlineData("Ox", "Battlefield", "20:12", Zone.Hand)]
    [InlineData("no", "Hand", "20:16", Zone.Hand)]
    public void Zara_Renegade_Recruiter_takes_a_creature_from_their_hand_for_one_attack(string pick, string zone, string lives, Zone after)
    {
        var game = Start();
        var it = Play(game, "Zara, Renegade Recruiter", "{3}{U}{R}");
        Assert.Equal("4/3 Flying", Is(game, it));
        var ox = Lay(game, "their hand Ox 4/4, their hand Shock, hand Elk 9/9")[0];
        Say(game, "", pick);
        Declare(game, it);
        Assert.Equal(zone, Zones(game, ox));
        if (pick == "Ox") Assert.Equal((P0, true, true), (game.State.Object(ox).Controller, Tapped(game, ox), game.State.Object(ox).Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal(lives, Lives(game));
        Go(game, Step.End);
        Assert.Equal((after, 2, 1), (In(game, ox), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Abigale_Eloquent_First_Year_replaces_all_abilities_by_three_counters()
    {
        var game = Start();
        var foe = Put(game, "Goblin Balloon Brigade", P1);
        Count(game, foe, "trample", 1);
        Say(game, "", "Goblin Balloon Brigade");
        var it = Play(game, "Abigale, Eloquent First-Year", "{W}{B}");
        Assert.Equal(("1/1 FirstStrike,Flying,Lifelink", "1/1 FirstStrike,Flying,Lifelink"), (Is(game, it), Is(game, foe)));
        Assert.Equal((1, 1, 1, false), (Counters(game, foe, "flying"), Counters(game, foe, "first strike"), Counters(game, foe, "lifelink"), Offered(game, foe, "{R}", by: P1)));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(("1/1 FirstStrike,Flying,Lifelink", false), (Is(game, foe), Offered(game, foe, "{R}", by: P1)));
        Say(game, "", "no");
        Enter(game, "Abigale, Eloquent First-Year");
        Assert.Equal(1, Counters(game, foe, "flying"));
    }

    [Theory]
    [InlineData("P1", 2, 1, 0, 1, "20:19")]
    [InlineData("P0|P1", 1, 1, 1, 1, "19:19")]
    [InlineData("no", 2, 2, 0, 0, "20:20")]
    public void Tinybones_Joins_Up_makes_any_players_discard_and_mill(string who, int mine, int theirs, int milled, int theirMilled, string lives)
    {
        var game = Start();
        Lay(game, "hand Ox 2/2, hand Elk 2/2, their hand Ox 2/2, their hand Elk 2/2");
        Say(game, "target", who);
        Play(game, "Tinybones Joins Up", "{B}");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
        Come(game, Creature("Yak"));
        Come(game, Hero("Foe"), P1);
        Assert.Equal("20:20", Lives(game));
        Come(game, Hero("Ann"));
        Assert.Equal((lives, milled, theirMilled), (Lives(game), 40 - Library(game), 40 - Library(game, P1)));
    }

    [Fact]
    public void The_Millennium_Calendar_counts_untapped_permanents_and_ends_the_game_at_a_thousand()
    {
        var game = Start();
        var it = Play(game, "The Millennium Calendar", "{1}");
        foreach (var land in Lands(game, 3)) game.Emit(new Tapped(land));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "time"));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(3, Counters(game, it, "time"));
        foreach (var land in game.State.Battlefield.Where(x => x.Id != it).ToList()) game.Emit(new Tapped(land.Id));
        Go(game, Step.Main1);
        Pay(game, it, "{2}{T}");
        Assert.Equal((6, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
        Count(game, it, "time", 494);
        Assert.Equal((500, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, "20:-980"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("Foe", "Graveyard,Battlefield")]
    [InlineData("Jace Beleren", "Battlefield,Graveyard")]
    public void Invasion_of_Azgol_costs_a_creature_or_planeswalker_and_a_life_and_becomes_the_Reaper(string pick, string zones)
    {
        var game = Start(new Do("P1"));
        var (foe, jace) = (Foe(game), Enter(game, "Jace Beleren", P1));
        Put(game, "Plains", P1);
        Say(game, "sacrifice", pick, P1);
        var it = Play(game, "Invasion of Azgol // Ashen Reaper", "{B}{R}");
        Assert.Equal(("20:19", zones, 4), (Lives(game), Zones(game, foe, jace), Counters(game, it, "defense")));
        Defeat(game, it);
        Assert.Equal(("2/1 Menace", "Ashen Reaper"), (Is(game, it), NameOf(game, it)));
        Go(game, Step.End);
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P1);
        Turn(game, P0, Step.End);
        Assert.Equal("3/2", PT(game, it));
    }

    [Fact]
    public void Maralen_of_the_Mornsong_stops_draws_and_sells_a_card_each_draw_step()
    {
        var game = Start();
        Shelve(game, "Swamp");
        Shelve(game, "Island", P1);
        var it = Play(game, "Maralen of the Mornsong", "{1}{B}{B}");
        Assert.Equal("2/3", Is(game, it));
        Say(game, "", "Swamp");
        Say(game, "", "Island", P1);
        game.Draw(P0, 2);
        Turn(game, P1, Step.Draw);
        Assert.Equal(("20:17", "Island", 0, 40), (Lives(game), HandOf(game, P1), Hand(game), Library(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal(("17:17", "Swamp", 40), (Lives(game), HandOf(game), Library(game)));
        Assert.Equal(2, game.Log.OfType<LibraryShuffled>().Count(x => x.Order.Count == 40));
    }

    [Fact]
    public void Tetzin_Gnome_Champion_mills_for_double_faced_artifacts_and_is_crafted_from_six()
    {
        var game = Start();
        var cards = Deck(game, "Gem:1:Artifact Ox:1 Opt Gun:1:Artifact Elk:1 Opt Yak:1");
        var it = Way(game, "Tetzin, Gnome Champion // The Golden-Gear Colossus", "{U}{R}{W}", "front");
        Assert.Equal(("2/2", "Hand,Graveyard,Graveyard,Library,Library,Library,Library"), (Is(game, it), Zones(game, cards)));
        Come(game, Thing("Plain", "{1}", "Artifact"));
        Come(game, Creature("Mine"));
        Enter(game, "Lodestone Needle // Guidestone Compass", P1);
        Assert.Equal(Zone.Library, In(game, cards[3]));
        Say(game, "artifact card", "no");
        Enter(game, "Lodestone Needle // Guidestone Compass");
        Assert.Equal(("Hand,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Library", 1), (Zones(game, cards), Hand(game)));
        // On the battlefield two others, in the graveyard one: six are needed.
        for (var i = 0; i < 2; i++) Grave(game, Thing("Old", "{1}", "Artifact"));
        Assert.False(Offered(game, it, "{4}", "craft"));
        Grave(game, Thing("Old", "{1}", "Artifact"));
        Say(game, "craft", "Plain|Lodestone Needle // Guidestone Compass|Lodestone Needle|Gun|Old");
        Say(game, "exile", "Plain|Lodestone Needle // Guidestone Compass|Lodestone Needle|Gun|Old");
        Pay(game, it, "{4}", "craft");
        Assert.Equal(("6/6 Trample,Vigilance", 6, "1/1 Colorless Artifact Creature Gnome, 1/1 Colorless Artifact Creature Gnome"), (Is(game, it), game.P0().Exile.Count, Made(game)));
    }

    [Fact]
    public void The_Golden_Gear_Colossus_transforms_another_artifact_and_builds_Gnomes_as_it_attacks()
    {
        var game = Start();
        var needle = Enter(game, "Lodestone Needle // Guidestone Compass");
        var it = Enter(game, "Tetzin, Gnome Champion // The Golden-Gear Colossus");
        game.Transform(it);
        Settle(game);
        Say(game, "target", "Lodestone Needle|Lodestone Needle // Guidestone Compass");
        Declare(game, it);
        Assert.Equal(("Guidestone Compass", "The Golden-Gear Colossus", 2), (NameOf(game, needle), NameOf(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Six_mills_for_a_land_and_gives_retrace_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Six", "{2}{G}");
        Assert.Equal("2/4 Reach", Is(game, it));
        var cards = Deck(game, "Ox:2 Island Opt");
        Declare(game, it);
        Assert.Equal("Graveyard,Hand,Graveyard", Zones(game, cards));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((true, false, false), (For(game, cards[0], "{2}"), For(game, cards[0], "{1}"), For(game, cards[2], "{U}")));
        As(game, cards[0], "{2}", "with retrace");
        Assert.Equal("Battlefield,Graveyard", Zones(game, cards[0], cards[1]));
        Dies(game, cards[0]);
        Held(game, Creature("Elk"));
        Assert.False(For(game, cards[0], "{2}"));
        Held(game, "Swamp");
        var flash = Grave(game, Body("Flit", keywords: "Flash"));
        Assert.True(For(game, flash, "{1}{G}"));
        Turn(game, P1);
        Assert.False(For(game, flash, "{1}{G}"));
    }

    [Fact]
    public void Kagha_Shadow_Archdruid_mills_two_and_plays_one_of_the_milled_cards()
    {
        var game = Start();
        var it = Play(game, "Kagha, Shadow Archdruid", "{2}{B}{G}");
        Assert.Equal("1/4", Is(game, it));
        var old = Grave(game, Creature("Old", cost: "{1}"));
        var cards = Deck(game, "Ox:2 Island Opt Shock");
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(("1/4 Deathtouch", "Graveyard,Graveyard,Library,Library"), (Is(game, it), Zones(game, cards)));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((true, true, false), (Playable(game, cards[0], "{2}"), Playable(game, cards[1]), Playable(game, old, "{1}")));
        Land(game, cards[1]);
        Assert.False(Playable(game, cards[0], "{2}"));
        Turn(game, P0);
        Assert.Equal((false, "1/4"), (Playable(game, cards[0], "{2}"), Is(game, it)));
    }

    [Theory]
    [InlineData("{2}{W}{U}{B}", "5/5", 4)]
    [InlineData("{W}{U}{B}", "3/3", 0)]
    public void The_Master_of_Keys_grows_by_x_mills_twice_that_and_lets_enchantments_escape(string mana, string size, int milled)
    {
        var game = Start();
        var it = As(game, "The Master of Keys", mana);
        Assert.Equal((size + " Flying", milled), (Is(game, it), Buried(game)));
        var (charm, ox) = (Grave(game, Thing("Charm", "{1}{W}", "Enchantment")), Grave(game, Creature("Ox")));
        while (Buried(game) > 3) game.MoveToZone(game.P0().Graveyard.First(x => x != charm && x != ox), Zone.Hand);
        while (Buried(game) < 3) Grave(game, Creature("Elk"));
        Assert.False(For(game, charm, "{1}{W}"));
        Grave(game, Creature("Elk"));
        Assert.Equal((true, false, false), (For(game, charm, "{1}{W}"), For(game, charm, "{1}"), For(game, ox, "{1}{G}")));
        As(game, charm, "{1}{W}", "with escape");
        Assert.Equal((Zone.Battlefield, 0, 3), (In(game, charm), Buried(game), game.P0().Exile.Count));
    }

    [Theory]
    [InlineData("time", "time", "2", "2")]
    [InlineData("time", "knowledge", "2", "")]
    public void Model_of_Unity_lets_you_and_who_voted_alike_scry(string mine, string theirs, string scried, string theirScried)
    {
        var game = Start();
        var it = Play(game, "Model of Unity", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Say(game, "", mine);
        Say(game, "", theirs, P1);
        As(game, "Plea for Power", "{3}{U}");
        Assert.Equal((scried, theirScried), (Scried(game), Scried(game, P1)));
    }

    [Fact]
    public void Owlin_Spiralmancer_copies_the_first_X_spell_of_each_turn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Owlin Spiralmancer", "{3}{U}");
        Assert.Equal("3/4 Flying,Vigilance", Is(game, it));
        As(game, "Shock", "{R}");
        Assert.Equal("20:18", Lives(game));
        As(game, "Blaze", "{3}{R}");
        Assert.Equal("20:12", Lives(game));
        As(game, "Blaze", "{1}{R}");
        Assert.Equal("20:11", Lives(game));
        Turn(game, P1);
        As(game, Body("Theirs", cost: "{X}{G}", keywords: "Flash"), "{1}{G}", by: P1);
        Assert.Empty(Tokens(game, P1));
        Turn(game, P0);
        // A copied permanent spell becomes a token, with the same X.
        As(game, "Stonecoil Serpent", "{2}");
        Assert.Equal((2, 1), (On(game, "Stonecoil Serpent"), Tokens(game).Count));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Stonecoil Serpent"), x => Assert.Equal("2/2", PT(game, x.Id)));
    }

    [Fact]
    public void Owlin_Spiralmancer_need_not_copy()
    {
        var game = Start(new Do("P1", yes: false));
        Enter(game, "Owlin Spiralmancer");
        As(game, "Blaze", "{3}{R}");
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData("Library")]
    [InlineData("Graveyard")]
    public void Invasion_of_Arcavios_finds_a_spell_and_becomes_the_Invocation_that_copies_what_you_cast_from_hand(string from)
    {
        var game = Start(new Do("Shock|P1|Siege"));
        var shock = Put(game, "Shock", P0, from == "Library" ? Zone.Library : Zone.Graveyard);
        Put(game, Creature("Ox"), P0, Zone.Library);
        var it = Play(game, "Invasion of Arcavios // Invocation of the Founders", "{3}{U}{U}");
        Assert.Equal((Zone.Hand, 7), (In(game, shock), Counters(game, it, "defense")));
        Defeat(game, it);
        Assert.Equal(("Blue Enchantment", "Invocation of the Founders"), (Looks(game, it), NameOf(game, it)));
        Say(game, "", "P1");
        As(game, shock, "{R}");
        Assert.Equal("20:16", Lives(game));
        // From the graveyard nothing is copied, nor what the opponent casts.
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        Assert.Equal("20:14", Lives(game));
        Say(game, "", "P0", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("18:14", Lives(game));
    }

    [Fact]
    public void Pyromancer_Ascension_counts_spells_cast_again_and_then_copies_all()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Pyromancer Ascension", "{1}{R}");
        As(game, "Shock", "{R}");
        Assert.Equal((0, "20:18"), (Counters(game, it, "quest"), Lives(game)));
        As(game, "Shock", "{R}");
        Assert.Equal((1, "20:16"), (Counters(game, it, "quest"), Lives(game)));
        Grave(game, "Opt", P1);
        As(game, "Opt", "{U}");
        Assert.Equal(1, Counters(game, it, "quest"));
        // The spell that brings the second counter isn't copied yet.
        As(game, "Shock", "{R}");
        Assert.Equal((2, "20:14"), (Counters(game, it, "quest"), Lives(game)));
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal((2, "20:8"), (Counters(game, it, "quest"), Lives(game)));
        As(game, "Shock", "{R}");
        Assert.Equal((3, "20:4"), (Counters(game, it, "quest"), Lives(game)));
    }

    [Theory]
    [InlineData("Gem:4:Artifact Ox:1 Shock Island Yak:5", "{4}{G}{G}", "Gem,Ox", "Gem", "4/4")]
    [InlineData("Gem:4:Artifact Ox:1 Shock Island Yak:5", "{3}{G}{G}", "", "Ox", "3/3")]
    public void Genesis_Hydra_reveals_x_cards_as_it_is_cast_and_puts_one_down(string top, string mana, string offered, string found, string size)
    {
        var game = Start();
        var cards = Deck(game, top);
        Say(game, "", "Gem|Ox");
        var it = As(game, "Genesis Hydra", mana, settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, found), (In(game, it), game.State.Battlefield.Single().Card.Name));
        if (offered != "") Assert.Equal(offered, Offer(game));
        Settle(game);
        Assert.Equal((size, 44), (PT(game, it), Library(game)));
        Assert.Equal(4, cards.Count(x => In(game, x) == Zone.Library));
    }

    [Fact]
    public void Oblivion_Sower_exiles_four_and_takes_every_exiled_land()
    {
        var game = Start();
        Lay(game, "their exiled Island, exiled Swamp, their exiled Opt");
        var cards = Deck(game, "Mountain Ox:1 Shock Forest Elk:1", P1);
        var it = As(game, "Oblivion Sower", "{6}", settle: false);
        Top1(game);
        Assert.Equal(("Battlefield,Exile,Exile,Battlefield,Library", Zone.Stack), (Zones(game, cards), In(game, it)));
        Assert.Equal((1, 1, 1, 0), (On(game, "Mountain"), On(game, "Forest"), On(game, "Island"), On(game, "Swamp")));
        Settle(game);
        Assert.Equal("5/8", Is(game, it));
    }

    [Theory]
    [InlineData(true, 1, 1, 18)]
    [InlineData(false, 0, 0, 19)]
    public void Generous_Plunderer_shares_treasure_and_burns_for_their_artifacts(bool yes, int mine, int theirs, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Generous Plunderer", "{1}{R}");
        Assert.Equal("2/2 Menace", Is(game, it));
        Turn(game, P1, Step.Upkeep);
        Stone(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        if (yes) Assert.Equal((false, true, "Colorless Artifact Treasure"), (Tokens(game)[0].Tapped, Tokens(game, P1)[0].Tapped, Made(game, P1)));
        Declare(game, it);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thor_Guardian_of_Midgard_turns_noncombat_damage_into_cards(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Thor, Guardian of Midgard", "{3}{R}{R}");
        Assert.Equal("5/5 Flying", Is(game, it));
        var cards = Deck(game, "Opt Island Ox:1");
        Raid(game, it);
        Go(game, Step.Main2);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        As(game, "Shock", "{R}");
        Assert.Equal((yes ? "Exile,Exile,Library" : "Library,Library,Library", yes, yes), (Zones(game, cards), Playable(game, cards[0], "{U}"), Playable(game, cards[1])));
        Turn(game, P1);
        Assert.False(Playable(game, cards[0], "{U}"));
    }

    [Fact]
    public void Taeko_the_Patient_Avalanche_gains_by_creatures_that_leave_alive()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        var it = Play(game, "Taeko, the Patient Avalanche", "{3}{U}");
        Assert.Equal(("4/5", true), (Is(game, it), Tapped(game, it)));
        Dies(game, one);
        game.MoveToZone(foe, Zone.Hand);
        game.MoveToZone(Stone(game), Zone.Exile);
        Settle(game);
        Assert.Equal((0, ""), (Counters(game, it), Scried(game)));
        game.MoveToZone(two, Zone.Hand);
        Settle(game);
        Assert.Equal((1, "1"), (Counters(game, it), Scried(game)));
        game.MoveToZone(Mine(game), Zone.Exile);
        Settle(game);
        Assert.Equal((2, "1,1"), (Counters(game, it), Scried(game)));
    }

    [Theory]
    [InlineData("Swamp", true)]
    [InlineData("Island", true)]
    [InlineData("Forest", false)]
    public void Taeko_the_Patient_Avalanche_pays_to_slip_an_attacker_past(string land, bool pays)
    {
        var game = Start();
        var (mine, home, foe) = (Mine(game), Mine(game, name: "Home"), Foe(game));
        var it = Enter(game, "Taeko, the Patient Avalanche");
        var paid = Lands(game, 1, land)[0];
        Turn(game, P0);
        Say(game, "target", "Mine");
        Declare(game, it, mine);
        Assert.Equal((pays, pays ? "Mine,Taeko, the Patient Avalanche" : null), (Tapped(game, paid), Offer(game, "target")));
        Assert.Equal(pays ? "" : "Foe", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Electro_Assaulting_Battery_keeps_red_mana_and_gains_it_from_spells()
    {
        var game = Start();
        var it = Play(game, "Electro, Assaulting Battery", "{1}{R}{R}");
        Assert.Equal("2/3 Flying", Is(game, it));
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal(0, game.P0().Pool.Total);
        Spell(game, "{1}");
        Assert.Equal((1, 1), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        game.Emit(new ManaAdded(P0, Color.Blue, 2));

        Go(game, Step.BeginCombat);
        Go(game, Step.DeclareAttackers);
        Assert.Equal((1, 1), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
    }

    [Theory]
    [InlineData(3, 17)]
    [InlineData(0, 20)]
    public void Electro_Assaulting_Battery_leaving_deals_x_for_x_mana(int lands, int life)
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Electro, Assaulting Battery");
        Lands(game, lands);
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((20, life, lands), (Life(game), Life(game, P1), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData(2, "TU", "4/4 Vigilance")]
    [InlineData(1, "UU", "2/3 Vigilance")]
    public void Icewrought_Sentry_pays_to_tap_a_creature_and_grows_for_it(int islands, string turned, string size)
    {
        var game = Start();
        var it = Play(game, "Icewrought Sentry", "{2}{U}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Lands(game, islands, "Island");
        Say(game, "target", "Foe");
        Declare(game, it);
        Assert.Equal((turned, size, islands == 2), (Turned(game, foe, other), Is(game, it), islands == 2 && Offer(game, "target") == "Foe,Other"));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("2/3 Vigilance", Is(game, it));
        Declare(game, other);
        Assert.Equal("2/3 Vigilance", Is(game, it));
    }

    [Theory]
    [InlineData(3, "T")]
    [InlineData(2, "U")]
    public void Thousand_Moons_Crackshot_pays_to_tap_a_creature(int lands, string turned)
    {
        var game = Start();
        var it = Play(game, "Thousand Moons Crackshot", "{1}{W}");
        Assert.Equal("2/2", Is(game, it));
        var foe = Foe(game);
        Lands(game, lands, "Plains");
        Say(game, "target", "Foe");
        Declare(game, it);
        Assert.Equal((turned, lands == 3 ? 3 : 0), (Turned(game, foe), game.State.Battlefield.Count(x => x.Tapped && x.Card.Name == "Plains")));
    }

    [Theory]
    [InlineData(6, 2, "4/4 Haste", "Exile,Exile,Graveyard,Graveyard,Graveyard", 15)]
    [InlineData(3, 1, "3/3 Haste", "Exile,Graveyard,Graveyard,Graveyard,Graveyard", 17)]
    [InlineData(0, 0, "2/2 Haste", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", 20)]
    public void Bloodthirsty_Adversary_casts_copies_for_each_time_it_was_paid_for(int lands, int times, string size, string zones, int life)
    {
        var game = Start();
        ObjectId[] cards = [Grave(game, "Lightning Bolt"), Grave(game, "Shock"), Grave(game, "Opt"), Grave(game, Trick("{4}", name: "Dear")), Grave(game, Creature("Ox"))];
        Say(game, "", "Lightning Bolt|Shock|P1");
        var it = Held(game, "Bloodthirsty Adversary");
        As(game, it, "{1}{R}", settle: false);
        Lands(game, lands, "Mountain");
        Settle(game);
        Assert.Equal((size, zones, life), (Is(game, it), Zones(game, cards), Life(game, P1)));
        Assert.Equal(times * 3, game.State.Battlefield.Count(x => x.Tapped));
    }

    [Theory]
    [InlineData("Ox", "Battlefield,Exile,Exile", 20)]
    [InlineData("Shock", "Exile,Graveyard,Exile", 18)]
    [InlineData("no", "Exile,Exile,Exile", 20)]
    public void Crabomination_exiles_from_library_graveyard_and_hand_and_casts_one(string pick, string zones, int life)
    {
        var game = Start();
        ObjectId[] cards = [Top(game, Creature("Ox", cost: "{9}"), P1), Grave(game, "Shock", P1), Held(game, "Opt", P1)];
        Say(game, "", pick);
        Say(game, "target", "P1");
        var it = Play(game, "Crabomination", "{4}{B}{B}");
        Assert.Equal(("5/5", zones, life), (Is(game, it), Zones(game, cards), Life(game, P1)));
        if (pick != "Ox") return;
        Assert.Equal(P0, game.State.Object(cards[0]).Controller);
        Assert.False(Playable(game, cards[1], "{R}"));
    }

    [Fact]
    public void Crabomination_emerges_from_an_artifact()
    {
        var game = Start();
        Mine(game, cost: "{5}");
        var it = Held(game, "Crabomination");
        Assert.False(For(game, it, "{3}{B}{B}", "with emerge"));
        var stone = Put(game, Thing("Stone", "{2}", "Artifact"), P0);
        Assert.False(For(game, it, "{2}{B}{B}", "with emerge"));
        As(game, it, "{3}{B}{B}", "with emerge");
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, stone));
    }

    [Fact]
    public void Etali_Primal_Conqueror_casts_the_first_spell_of_each_library_and_sickens()
    {
        var game = Start(new Do("P1"));
        var mine = Deck(game, "Island Ox:5 Elk:1");
        var theirs = Deck(game, "Plains Swamp Shock Yak:1", P1);
        var it = Way(game, "Etali, Primal Conqueror // Etali, Primal Sickness", "{5}{R}{R}", "front");
        Assert.Equal(("7/7 Trample", "Exile,Battlefield,Library", "Exile,Exile,Graveyard,Library", 18), (Is(game, it), Zones(game, mine), Zones(game, theirs), Life(game, P1)));
        OnlyAsASorcery(game, it, "{9}{G}");
        Pool(game, "{9}{R}");
        Assert.True(Abilities(game, it).Count == 1);
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(18, Life(game));
        Assert.Equal("11/11 Indestructible,Trample", Is(game, it));
        Turn(game, P0);
        Melee(game, it, Foe(game, 1, 6));
        Assert.Equal((13, 5), (Life(game, P1), game.P1().Poison));
    }

    [Fact]
    public void Overseer_of_Vault_76_counts_small_arrivals_and_spends_three_counters_on_all()
    {
        var game = Start();
        var it = Play(game, "Overseer of Vault 76", "{2}{W}");
        Assert.Equal(("3/3", 1), (Is(game, it), Counters(game, it, "quest")));
        Come(game, Creature("Big", 4, 4));
        Come(game, Creature("Foe", 1, 1), P1);
        Assert.Equal(1, Counters(game, it, "quest"));
        var small = Come(game, Creature("Small", 3, 3));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("3/3", 2), (Is(game, it), Counters(game, it, "quest")));
        // One of the three is on another permanent.
        var stone = Stone(game);
        Count(game, stone, "quest", 1);
        Count(game, Foe(game), "quest", 5);
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("4/4 Vigilance", "4/4 Vigilance", 0, 0), (Is(game, it), Is(game, small), Counters(game, it, "quest"), Counters(game, stone, "quest")));
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, small));
    }

    [Fact]
    public void Spinner_of_Souls_finds_a_creature_for_each_that_dies()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Spinner of Souls", "{2}{G}");
        Assert.Equal("4/3 Reach", Is(game, it));
        var cards = Deck(game, "Shock Island Ox:1 Elk:1");
        Dies(game, foe);
        Cast(game, "Raise the Alarm");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(Zone.Library, In(game, cards[0]));
        Dies(game, mine);
        Assert.Equal(("Ox", "Elk", "Island,Shock"), (HandOf(game), Tops(game, 1), Bottoms(game, 2)));
        Say(game, "", "no");
        Dies(game, Mine(game));
        Assert.Equal("Elk", Tops(game, 1));
    }

    [Theory]
    [InlineData(5, 3, 1)]
    [InlineData(1, 1, 3)]
    [InlineData(0, 0, 4)]
    public void Ravenous_Rotbelly_sacrifices_Zombies_for_as_many_of_theirs(int zombies, int eaten, int left)
    {
        var game = Start();
        for (var i = 0; i < zombies; i++) Mine(game, name: "Dead", type: "Zombie");
        Mine(game);
        for (var i = 0; i < 4; i++) Foe(game);
        Say(game, "", "Dead");
        var it = Play(game, "Ravenous Rotbelly", "{4}{B}");
        Assert.Equal(("4/5", zombies - eaten, left, 1), (Is(game, it), On(game, "Dead"), On(game, "Foe", P1), On(game, "Mine")));
    }

    [Theory]
    [InlineData("Dead", "Graveyard,Battlefield", 1)]
    [InlineData("nothing", "Battlefield,Battlefield", 2)]
    public void Ravenous_Rotbelly_eats_as_many_Zombies_as_you_like(string pick, string zones, int left)
    {
        var game = Start();
        var (dead, kept) = (Mine(game, name: "Dead", type: "Zombie"), Mine(game, name: "Kept", type: "Zombie"));
        Foe(game);
        Foe(game);
        Say(game, "", pick);
        Play(game, "Ravenous Rotbelly", "{4}{B}");
        Assert.Equal((zones, left, 1), (Zones(game, dead, kept), On(game, "Foe", P1), On(game, "Ravenous Rotbelly")));
    }

    [Theory]
    [InlineData("Dryad Arbor|Stone", "23:17", 3, 1)]
    [InlineData("Dryad Arbor", "20:20", 0, 2)]
    public void Baba_Lysaga_Night_Witch_is_paid_with_as_many_permanents_as_you_like(string pick, string lives, int drawn, int kept)
    {
        var game = Start();
        var it = Enter(game, "Baba Lysaga, Night Witch");
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, "Dryad Arbor");
        Stone(game);
        Charm(game);
        Deck(game, "Ox:3");
        Say(game, "", pick);
        Use(game, it);
        Assert.Equal((lives, drawn, kept, Zone.Battlefield), (Lives(game), Hand(game), On(game, "Stone") + On(game, "Charm"), In(game, it)));
    }

    [Theory]
    [InlineData("Double Major", "{G}{U}")]
    [InlineData("Choreographed Sparks", "{R}{R}")]
    public void A_copied_creature_spell_keeps_its_X(string copier, string mana)
    {
        var game = Start();
        var serpent = As(game, "Stonecoil Serpent", "{3}", settle: false);
        As(game, copier, mana);
        Assert.Equal(("3/3", 1), (PT(game, serpent), Tokens(game).Count));
        Assert.Equal("3/3", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Curse_of_Stalked_Prey_grows_what_connects_with_the_enchanted_player()
    {
        var game = Start(new Do("P1"));
        var (mine, other) = (Mine(game), Mine(game));
        Play(game, "Curse of Stalked Prey", "{1}{R}");
        Raid(game, mine);
        Assert.Equal("3/3 2/2", PTs(game, mine, other));
        Turn(game, P1);
        var foe = Foe(game);
        Raid(game, foe);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Mine", "Graveyard,Battlefield", "2/2")]
    [InlineData("Treasure", "Battlefield,Battlefield", "2/2")]
    [InlineData("no", "Battlefield,Battlefield", "4/4")]
    public void Old_Man_Willow_feeds_on_a_creature_or_token(string pick, string zones, string size)
    {
        var game = Start();
        foreach (var land in Lands(game, 3)) game.Emit(new Tapped(land));
        var (mine, stone, foe) = (Mine(game), Stone(game), Foe(game, 4, 4));
        Lands(game, 1, of: P1);
        var it = Play(game, "Old Man Willow", "{2}{B}{G}");
        As(game, "Strike It Rich", "{R}");
        Assert.Equal("3/3", Is(game, it));
        Say(game, "", pick);
        Say(game, "sacrifice", pick);
        Say(game, "target", "Foe");
        Declare(game, it);
        Assert.Equal((zones, size, pick == "Treasure" ? 0 : 1), (Zones(game, mine, stone), PT(game, foe), Tokens(game).Count));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("Mine", "Graveyard,Battlefield,Exile")]
    [InlineData("no", "Battlefield,Battlefield,Battlefield")]
    public void Invasion_of_New_Capenna_trades_an_artifact_or_creature(string pick, string zones)
    {
        var game = Start();
        var (mine, stone, foe) = (Mine(game), Stone(game), Foe(game));
        Charm(game, P1);
        Say(game, "sacrifice", pick);
        Say(game, "target", "Foe");
        var it = Way(game, "Invasion of New Capenna // Holy Frazzle-Cannon", "{W}{B}", "front");
        Assert.Equal((zones, 4), (Zones(game, mine, stone, foe), Counters(game, it, "defense")));
    }

    [Fact]
    public void Holy_Frazzle_Cannon_strengthens_all_of_one_type()
    {
        var game = Start();
        var it = Enter(game, "Invasion of New Capenna // Holy Frazzle-Cannon");
        Defeat(game, it);
        Dies(game, Id(game, "Ram"));
        Assert.Equal(("Holy Frazzle-Cannon", "White Black Artifact Equipment"), (NameOf(game, it), Looks(game, it)));
        var (elf, kin, ox, foe) = (Mine(game, type: "Elf Druid", name: "Elf"), Mine(game, type: "Human Druid"), Mine(game), Foe(game, type: "Elf"));
        Say(game, "", "Elf");
        Pay(game, it, "{1}");
        Declare(game, elf, ox);
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, elf, kin, ox, foe));
    }

    [Fact]
    public void Jhoira_Weatherlight_Corsair_steals_a_historic_permanent_for_its_mana_value()
    {
        var game = Start();
        var cards = Deck(game, "Ox:1 Shock Rock:3:Artifact Elk:1", P1);
        var it = Play(game, "Jhoira, Weatherlight Corsair", "{4}{B}{B}");
        Assert.Equal(("4/5", "Library,Library,Battlefield,Library", "17:20", "Elk", "Ox,Shock"), (Is(game, it), Zones(game, cards), Lives(game), Tops(game, 1, P1), Bottoms(game, 2, P1)));
        Assert.Equal(P0, game.State.Object(cards[2]).Controller);
        var hero = Top(game, Hero("Ann", cost: "{1}{W}"), P1);
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, "15:20"), (In(game, hero), Lives(game)));
        Strike(game);
        var saga = Top(game, "The Eldest Reborn", P1);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, "10:16"), (In(game, saga), Lives(game)));
    }

    [Fact]
    public void Miss_Highwater_signs_a_contract_once()
    {
        var game = Start();
        var it = Play(game, "Miss Highwater", "{2}{B}{B}");
        Assert.Equal("5/3 Menace", Is(game, it));
        Lay(game, "their hand Ox 2/2, their hand Elk 2/2, hand Yak 2/2");
        Raid(game, it);
        Assert.Equal((7, 2, 1, 1), (Hand(game, P1), Buried(game, P1), Hand(game), game.P1().Counters?.GetValueOrDefault("contract") ?? 0));
        Turn(game, P0);
        Raid(game, it);
        Assert.Equal((7, 2), (Hand(game, P1), Buried(game, P1)));
    }

    [Fact]
    public void Miss_Highwater_may_be_refused()
    {
        var game = Start(second: new Do(yes: false));
        var it = Enter(game, "Miss Highwater");
        Lay(game, "their hand Ox 2/2");
        Raid(game, it);
        Assert.Equal((1, 0, 0), (Hand(game, P1), Buried(game, P1), game.P1().Counters?.GetValueOrDefault("contract") ?? 0));
    }

    [Fact]
    public void Moonstone_Harbinger_arms_your_Bats_the_first_time_your_life_changes_in_your_turn()
    {
        var game = Start();
        var (bat, bear, foe) = (Mine(game, type: "Bat"), Mine(game), Foe(game, type: "Bat"));
        var it = Play(game, "Moonstone Harbinger", "{2}{B}");
        Assert.Equal("1/3 Deathtouch,Flying", Is(game, it));
        Gain(game, 3, P1);
        Assert.Equal("2/2", Is(game, bat));
        Gain(game, 1);
        Assert.Equal("2/3 Deathtouch,Flying; 3/2 Deathtouch; 2/2; 2/2", Is(game, it, bat, bear, foe));
        Gain(game, -1);
        Assert.Equal("3/2 Deathtouch", Is(game, bat));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, bat));
        Gain(game, 1);
        Assert.Equal("2/2", Is(game, bat));
        Turn(game, P0);
        Gain(game, -2);
        Assert.Equal("3/2 Deathtouch", Is(game, bat));
    }

    [Fact]
    public void Barbarian_Class_rolls_twice_and_strengthens_with_each_roll()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Barbarian Class", "{R}");
        // The next two dice: a low one, then a high one.
        int High()
        {
            while (true)
            {
                var next = game.Rng.Copy();
                var (first, second) = (next.Next(1, 21), next.Next(1, 21));
                if (first < 5 && second > 15) return second;
                game.Rng.Next(1, 21);
            }
        }
        int Rolled() => game.Log.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "d20").Select(x => int.Parse(x.Choice)).Last();
        Say(game, "target", "Mine");
        var high = High();
        As(game, "Swarming Goblins", "{4}{R}");
        Assert.Equal((high, "2/2"), (Rolled(), Is(game, mine)));
        OnlyAsASorcery(game, it, "{1}{R}", "level 2");
        Pay(game, it, "{1}{R}", "level 2");
        Assert.Equal("2/2", Is(game, mine));
        high = High();
        As(game, "Swarming Goblins", "{4}{R}");
        Assert.Equal((high, "4/2 Menace"), (Rolled(), Is(game, mine)));
        Pay(game, it, "{2}{R}", "level 3");
        Turn(game, P1);
        Assert.Equal("2/2 Haste", Is(game, mine));
        As(game, "Swarming Goblins", "{4}{R}", by: P1);
        Assert.Equal("2/2 Haste", Is(game, mine));
    }

    [Fact]
    public void Baru_Fist_of_Krosa_rallies_green_creatures_for_every_Forest()
    {
        var game = Start();
        var (mine, red, foe) = (Mine(game), Mine(game, cost: "{R}"), Foe(game));
        var it = Play(game, "Baru, Fist of Krosa", "{3}{G}{G}");
        Assert.Equal("4/4", Is(game, it));
        PlayLand(game, "Forest");
        Assert.Equal("5/5 Trample; 3/3 Trample; 2/2; 2/2", Is(game, it, mine, red, foe));
        Lands(game, 1, of: P1);
        Lands(game, 1, "Island");
        Settle(game);
        Assert.Equal("6/6 Trample; 4/4 Trample; 2/2; 2/2", Is(game, it, mine, red, foe));
        Turn(game, P1);
        Assert.Equal("4/4; 2/2", Is(game, it, mine));
        Held(game, Creature("Ox"));
        Assert.False(Offered(game, it, "", "discard"));
        Held(game, "Baru, Fist of Krosa");
        Pay(game, it, "", "discard");
        Assert.Equal(("2/2 Green Creature Wurm", "Ox", "Baru, Fist of Krosa"), (Made(game), HandOf(game), GraveOf(game)));
        Lands(game, 1, "Island");
        Assert.Equal("2/2 Green Creature Wurm", Made(game));
    }

    [Fact]
    public void Rinoa_Angel_Wing_lifts_fliers_each_combat_and_returns_a_fallen_attacker_flying()
    {
        var game = Start();
        var (flier, one, two) = (Mine(game, keywords: "Flying", name: "Flier"), Mine(game, name: "One"), Mine(game, name: "Two"));
        var foe = Foe(game, keywords: "Flying");
        var it = Play(game, "Rinoa, Angel Wing", "{2}{W}");
        Assert.Equal("2/4", Is(game, it));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2 Flying", Is(game, flier));
        Turn(game, P0);
        Combat(game, Step.BeginCombat, [flier, one, two]);
        Assert.Equal("3/3 Flying,Vigilance; 2/2; 2/2 Flying; 2/4", Is(game, flier, one, foe, it));
        Combat(game, Step.DeclareAttackers, [flier, one, two]);
        Say(game, "", "One");
        game.DestroyTogether([one, two]);
        Settle(game);
        Assert.Equal(("Battlefield,Graveyard", true, "2/2 Flying", 1), (Zones(game, one, two), Tapped(game, one), Is(game, one), Counters(game, one, "flying")));
        Dies(game, flier);
        Assert.Equal(Zone.Graveyard, In(game, flier));
        Dies(game, one);
        Assert.Equal(Zone.Graveyard, In(game, one));
    }

    [Fact]
    public void Mazzy_Truesword_Paladin_strengthens_the_enchanted_and_recasts_lost_Auras()
    {
        var game = Start();
        var (mine, bare, foe) = (Mine(game), Mine(game), Foe(game));
        var it = Play(game, "Mazzy, Truesword Paladin", "{1}{R}{G}{W}");
        Assert.Equal("3/4", Is(game, it));
        var aura = Wear(game, "Holy Strength", mine);
        Wear(game, "Holy Strength", foe);
        Declare(game, mine, bare);
        Assert.Equal("5/4 Trample; 2/2", Is(game, mine, bare));
        Strike(game);
        Dies(game, mine);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, true), (In(game, aura), Playable(game, aura, "{W}")));
        Turn(game, P1);
        // Attacking Mazzy's controller, it gains nothing.
        Declare(game, foe);
        Assert.Equal("3/4", Is(game, foe));
        Strike(game);
        Turn(game, P0);
        Say(game, "", "Mazzy, Truesword Paladin");
        As(game, aura, "{W}");
        Assert.Equal("4/6", PT(game, it));
        Turn(game, P1);
        var late = Wear(game, "Holy Strength", bare, P1);
        Dies(game, bare);
        Assert.Equal(Zone.Graveyard, In(game, late));
    }

    [Fact]
    public void Additive_Evolution_makes_a_Fractal_and_a_counter_each_combat()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Additive Evolution", "{3}{G}{G}");
        Assert.Equal(("3/3 Blue Green Creature Fractal", 3), (Made(game).Replace("Green Blue", "Blue Green"), Counters(game, Tokens(game)[0].Id)));
        Say(game, "target", "Mine");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", Is(game, mine));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("3/3 Vigilance", Is(game, mine));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Fact]
    public void Renegade_Freighter_crewed_attacks_as_a_five_four_trampler()
    {
        var game = Start();
        var (weak, crew) = (Mine(game, 1, 1, "Weak"), Mine(game, 2, 2, "Crew"));
        var it = Play(game, "Renegade Freighter", "{3}");
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        game.Emit(new Tapped(crew));
        Assert.False(Offered(game, it, "", "crew"));
        game.Emit(new Untapped(crew));
        Say(game, "", "Crew");
        Pay(game, it, "", "crew");
        Assert.Equal(("4/3", true), (Is(game, it), Tapped(game, crew)));
        Melee(game, it, Foe(game, 1, 2));
        Assert.Equal((17, "5/4 Trample"), (Life(game, P1), Is(game, it)));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
    }

    [Fact]
    public void Chandras_Pyreling_is_fired_up_by_noncombat_damage()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Chandra's Pyreling", "{1}{R}");
        Assert.Equal("1/3", Is(game, it));
        Raid(game, it);
        Assert.Equal("1/3", Is(game, it));
        Turn(game, P0);
        As(game, "Shock", "{R}");
        Assert.Equal("2/3 DoubleStrike", Is(game, it));
        Raid(game, it);
        Assert.Equal("20:13", Lives(game));
        Turn(game, P1);
        Assert.Equal("1/3", Is(game, it));
        Say(game, "", "P0");
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("1/3", Is(game, it));
    }

    [Fact]
    public void Hercules_Olympian_Hero_hardens_as_he_attacks_and_once_a_turn_as_he_is_hurt()
    {
        var game = Start();
        var it = Play(game, "Hercules, Olympian Hero", "{3}{W}{W}");
        Assert.Equal("3/3", Is(game, it));
        var (one, two) = (Foe(game, 9, 9), Foe(game));
        Declare(game, it);
        Assert.Equal("4/4 Indestructible", Is(game, it));
        Hit(game, two, it, 2);
        Assert.Equal("6/6 Indestructible", Is(game, it));
        Hit(game, one, it, 9);
        Assert.Equal(("6/6 Indestructible", Zone.Battlefield), (Is(game, it), In(game, it)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("6/6", Is(game, it));
        Hit(game, two, it, 1);
        Assert.Equal("7/7", Is(game, it));
    }

    [Fact]
    public void Estinien_Varlineau_rises_with_noncreature_spells_and_draws_for_Dragon_wounds()
    {
        var game = Start();
        var dragon = Mine(game, type: "Dragon");
        var it = Play(game, "Estinien Varlineau", "{2}{W}{B}");
        Assert.Equal("3/3", Is(game, it));
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal("3/3", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Go(game, Step.Main2);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Turn(game, P0);
        Assert.Equal("4/4", Is(game, it));
        Raid(game, it, dragon);
        Go(game, Step.Main2);
        Assert.Equal((1, "19:14"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Akroma_Vision_of_Ixidor_counts_the_keywords_of_your_other_creatures()
    {
        var game = Start();
        var it = Play(game, "Akroma, Vision of Ixidor", "{5}{W}{W}");
        Assert.Equal("6/6 FirstStrike,Flying,Trample,Vigilance", Is(game, it));
        var (bare, two, all, foe) = (Mine(game), Mine(game, keywords: "Flying Haste"), Mine(game, keywords: "Flying FirstStrike DoubleStrike Deathtouch Haste Hexproof Indestructible Lifelink Menace Reach Trample Vigilance Defender"), Foe(game, keywords: "Flying"));
        var guard = Put(game, "White Knight");
        var partner = Put(game, "Brallin, Skyshark Rider");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2 4/4 14/14 2/2 4/4 4/4 6/6", PTs(game, bare, two, all, foe, guard, partner, it));
        Turn(game, P0);
        Assert.Equal("2/2 2/2", PTs(game, two, all));
    }

    [Fact]
    public void Smoldering_Stagecoach_gives_the_next_instant_and_sorcery_cascade()
    {
        var game = Start(new Do("P1"));
        Mine(game);
        Lay(game, "grave Opt, grave Opt, grave Ox 2/2, their grave Opt");
        var it = Play(game, "Smoldering Stagecoach", "{3}{R}");
        Pay(game, it, "", "crew");
        Assert.Equal("2/5", Is(game, it));
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Deck(game, "Shock Island Shock Shock");
        Spell(game, "{3}");
        Assert.Equal("20:16", Lives(game));
        Spell(game, "{3}");
        Assert.Equal("20:16", Lives(game));
        Deck(game, "Shock");
        Spell(game, "{3}", "Sorcery");
        Assert.Equal("20:14", Lives(game));
        Deck(game, "Shock");
        Spell(game, "{3}", "Sorcery");
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Dimension_X_Pizzasaur_grows_a_creature_and_destroys_one_as_small_as_your_counters()
    {
        var game = Start();
        var (mine, three, four) = (Mine(game), Foe(game, name: "Three", cost: "{3}"), Foe(game, name: "Four", cost: "{4}"));
        Count(game, Stone(game), "charge", 1);
        Count(game, four, "charge", 5);
        Of(game).Fresh = true;
        Say(game, "", "Mine|Four|Three");
        var it = Play(game, "Dimension X Pizzasaur", "{3}{B}");
        Assert.Equal(("4/4", "Graveyard,Battlefield"), (PT(game, mine), Zones(game, three, four)));
        Pay(game, it, "{2}{T}", "life");
        Assert.Equal((Zone.Graveyard, "23:17"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(3, "2/1", true)]
    [InlineData(4, "3/2", false)]
    public void Tactical_Officer_grows_and_untaps_when_you_attack_with_total_power_eight(int power, string size, bool tapped)
    {
        var game = Start();
        var one = Mine(game);
        Mine(game, power, 4);
        Foe(game, 9, 9);
        var it = Play(game, "Tactical Officer", "{1}{W}");
        Assert.Equal("2/1", Is(game, it));
        Declare(game, it, one);
        Assert.Equal((size, tapped), (PT(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Lodestone_Needle_stuns_and_is_crafted_into_a_Compass()
    {
        var game = Start();
        var foe = Foe(game);
        Say(game, "", "Foe");
        Turn(game, P1);
        var it = Way(game, "Lodestone Needle // Guidestone Compass", "{1}{U}", "front");
        Assert.Equal((true, 2), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{2}{U}", "craft"));
        var stone = Grave(game, Thing("Stone", "{1}", "Artifact"));
        Say(game, "", "Stone");
        OnlyAsASorcery(game, it, "{2}{U}", "craft");
        Pay(game, it, "{2}{U}", "craft");
        Assert.Equal((Zone.Exile, "Guidestone Compass", "Blue Artifact"), (In(game, stone), NameOf(game, it), Looks(game, it)));
    }

    [Theory]
    [InlineData("Island", "Hand", "2/2")]
    [InlineData("Ox:1", "Graveyard", "3/3")]
    public void Guidestone_Compass_sends_a_creature_exploring(string top, string zone, string size)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Enter(game, "Lodestone Needle // Guidestone Compass");
        game.Transform(it);
        Settle(game);
        game.Emit(new Untapped(it));
        var card = Deck(game, top)[0];
        Say(game, "target", "Mine");
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((zone, size, "2/2"), (Zones(game, card), PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("no", "5/5", 2, 3, 1)]
    [InlineData("Mine|Stone|Foe", "17/17", 0, 0, 0)]
    public void Sin_Unending_Cataclysm_swallows_counters_and_leaves_them_to_another(string pick, string size, int mine, int stone, int foe)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Stone(game), Foe(game)];
        Count(game, all[0], "+1/+1", 2);
        Count(game, all[1], "charge", 3);
        Count(game, all[2], "oil", 1);
        Say(game, "", pick);
        var it = Play(game, "Sin, Unending Cataclysm", "{5}{G}{U}");
        Assert.Equal((size + " Flying,Trample", mine, stone, foe), (Is(game, it), Counters(game, all[0]), Counters(game, all[1], "charge"), Counters(game, all[2], "oil")));
        Count(game, it, "stun", 1);
        var counters = Counters(game, it);
        Say(game, "", "Mine");
        Dies(game, it);
        Assert.Equal((Zone.Library, mine + counters, 1), (In(game, it), Counters(game, all[0]), Counters(game, all[0], "stun")));
    }
}
