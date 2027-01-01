using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 125: seventy-eight cards with the longest texts among those with an ability that no other card has.</summary>
public sealed class Parcel125Tests : CardPlay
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
                        case ChooseTargets targets when pick is not ("yes" or "no"):
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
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

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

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

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    static void Unlock(Game game, ObjectId room, string mana, bool back)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room && x.Back == back);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less));
        Assert.True(Open(mana));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().First(x => x.Room == room && x.Back == back), P0);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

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

    static CardDefinition Wagon(string name = "Wagon") => Of(name, "Artifact", "Vehicle", "{2}");

    [Theory]
    [InlineData("Mine", "Battlefield P0 tapped", "")]
    [InlineData("Lent", "Battlefield P0 tapped", "")]
    [InlineData("Foe", "Exile P1 untapped", "2/2 White Blue Creature Detective")]
    public void Unyielding_Gatekeeper_turned_up_flickers_what_you_control_and_makes_a_detective_of_what_you_dont(string wants, string where, string theirs)
    {
        var game = Start(new Do(wants));
        var aims = new Dictionary<string, ObjectId> { ["Mine"] = Mine(game), ["Lent"] = Foe(game, name: "Lent"), ["Foe"] = Foe(game) };
        Give(game, aims["Lent"], P0);
        Tire(game, Put(game, "Forest"));
        var it = Way(game, "Unyielding Gatekeeper", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Unmask(game, it, "{1}{W}");
        var aim = aims[wants];
        Assert.Equal(("3/2 White Creature Cleric Elephant", "Foe,Lent,Mine", theirs, ""), (Looks(game, it), Offer(game), Made(game, P1), Made(game)));
        Assert.Equal(where, $"{In(game, aim)} {(In(game, aim) == Zone.Battlefield ? Whose(game, aim) == P0 ? "P0" : "P1" : "P1")} {(Tapped(game, aim) ? "tapped" : "untapped")}");
    }

    [Fact]
    public void Search_the_City_gives_back_a_card_for_each_namesake_played_and_ends_in_an_extra_turn()
    {
        var game = Start();
        Deck(game, "Forest Forest Ox:1 Rune:1:Instant Plains Deep:1");
        var it = Play(game, "Search the City", "{4}{U}");
        Assert.Equal(("Forest,Forest,Ox,Plains,Rune", "Deep"), (ExileOf(game), Topmost(game)));
        Spell(game, "{1}");
        As(game, Thing("Rune", "{1}", "Instant"), "{1}", by: P1);
        Assert.Equal("Forest,Forest,Ox,Plains,Rune", ExileOf(game));
        Land(game, Held(game, "Forest"));
        Assert.Equal(("Forest,Ox,Plains,Rune", "Forest"), (ExileOf(game), HandOf(game)));
        As(game, Thing("Rune", "{1}", "Instant"), "{1}");
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Assert.Equal(("Forest,Plains", "Forest,Ox,Rune"), (ExileOf(game), HandOf(game)));
        Turn(game, P0);
        Land(game, Held(game, "Plains"));
        Assert.Equal(("Forest", "Battlefield", 0), (ExileOf(game), Zones(game, it), game.ExtraTurns.Count));
        Turn(game, P0);
        Land(game, Held(game, "Forest"));
        Assert.Equal(("", "Graveyard", "Forest,Forest,Ox,Plains,Rune"), (ExileOf(game), Zones(game, it), HandOf(game)));
        Assert.Equal([P0], game.ExtraTurns);
    }

    [Theory]
    [InlineData("declined", "Forest", "")]
    [InlineData("destroyed", "", "Forest")]
    public void Search_the_City_gives_no_extra_turn_when_it_isnt_sacrificed(string how, string exiled, string hand)
    {
        var game = Start(new Do(yes: how != "declined", few: how == "declined"));
        var it = Play(game, "Search the City", "{4}{U}");
        foreach (var id in game.P0().Exile.Skip(1).ToList()) game.MoveToZone(id, Zone.Graveyard);
        var land = Held(game, "Forest");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Before(game, () => { if (how == "destroyed") game.MoveToZone(it, Zone.Graveyard); });
        Assert.Equal((exiled, hand, 0, how == "declined" ? Zone.Battlefield : Zone.Graveyard), (ExileOf(game), HandOf(game), game.ExtraTurns.Count, In(game, it)));
    }

    [Fact]
    public void Blood_Spatter_Analysis_burns_mills_and_returns_a_creature_with_the_fifth_stain()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, other, mine) = (Foe(game, 3, 3), Foe(game, 9, 9, "Other"), Mine(game));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        var it = Play(game, "Blood Spatter Analysis", "{B}{R}");
        Assert.Equal(("Foe,Other", "Graveyard,Battlefield", 1, 2), (Offer(game), Zones(game, foe, other), Counters(game, it, "bloodstain"), Buried(game)));
        game.MoveToZone(other, Zone.Graveyard);
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal((2, 4), (Counters(game, it, "bloodstain"), Buried(game)));
        Count(game, it, "bloodstain", 3);
        Assert.Equal((Zone.Battlefield, ""), (In(game, it), HandOf(game)));
        Dies(game, Mine(game, name: "Last"));
        Assert.Equal((Zone.Graveyard, "Last,Mine", "Mine"), (In(game, it), Offer(game), HandOf(game)));
    }

    [Fact]
    public void Blood_Spatter_Analysis_sacrificed_otherwise_returns_nothing()
    {
        var game = Start(new Do("Mine"));
        Grave(game, Body("Mine"));
        var it = Enter(game, "Blood Spatter Analysis");
        Count(game, it, "bloodstain", 5);
        Dies(game, it);
        Assert.Equal("", HandOf(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Charitable_Levy_taxes_everybody_and_pays_out_at_the_third_noncreature_spell(bool yes)
    {
        var game = Start(new Do("Savannah", yes: yes));
        var (savannah, _) = (Put(game, "Savannah", P0, Zone.Library), Top(game, Creature("Ox")));
        var it = Play(game, "Charitable Levy", "{1}{W}");
        var (trick, bear) = (Held(game, Trick("{1}", "Instant")), Held(game, Bear));
        Assert.Equal((false, true, true), (For(game, trick, "{1}"), For(game, trick, "{2}"), For(game, bear, "{1}{G}")));
        As(game, bear, "{1}{G}");
        Assert.Equal(0, Counters(game, it, "collection"));
        As(game, Trick("{1}", "Instant"), "{2}", by: P1);
        As(game, trick, "{2}");
        Assert.Equal((2, Zone.Battlefield, ""), (Counters(game, it, "collection"), In(game, it), HandOf(game)));
        As(game, Trick("{3}", "Instant"), "{4}", by: P1);
        Assert.Equal((Zone.Graveyard, "Ox", yes ? Zone.Battlefield : Zone.Library, yes, yes), (In(game, it), HandOf(game), In(game, savannah), Tapped(game, savannah), Shuffled(game)));
    }

    [Fact]
    public void Cosima_God_of_the_Voyage_sails_off_and_comes_back_grown_with_cards()
    {
        var game = Start();
        var it = Play(game, "Cosima, God of the Voyage // The Omenkeel", "{2}{U}");
        Assert.Equal("2/4 Blue Creature God", Looks(game, it));
        Say(game, "", "no");
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.Upkeep, P1);
        Say(game, "", "yes");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, it));
        Enter(game, "Plains", P1);
        Assert.Equal(0, Counters(game, it, "voyage"));
        Enter(game, "Forest");
        Enter(game, "Forest");
        Assert.Equal((Zone.Exile, 2, 0), (In(game, it), Counters(game, it, "voyage"), Hand(game)));
        Say(game, "", "no");
        Enter(game, "Forest");
        Assert.Equal((Zone.Battlefield, "4/6", 2, 0, 2), (In(game, it), PT(game, it), Counters(game, it), Counters(game, it, "voyage"), Hand(game)));
        Enter(game, "Forest");
        Assert.Equal((Zone.Battlefield, "4/6", 2), (In(game, it), PT(game, it), Hand(game)));
    }

    [Fact]
    public void The_Omenkeel_steals_lands_from_the_library_of_the_player_a_vehicle_hits()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 1, 1);
        var cards = Deck(game, "Plains Rune:1:Instant Island Swamp Deep:1", P1);
        var it = Back(game, "Cosima, God of the Voyage // The Omenkeel", "{1}{U}");
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        Pay(game, it, "", "crew");
        Assert.Equal(("3/3 Blue Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, mine)));
        Fight(game, [it]);
        Assert.Equal(("20:17", "Island,Plains,Rune"), (Lives(game), ExileOf(game, P1)));
        Hit(game, Put(game, Wagon(), P0), P1, 1);
        Hit(game, mine, P1, 1);
        Assert.Equal(("20:15", "Island,Plains,Rune,Swamp"), (Lives(game), ExileOf(game, P1)));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal((true, true, false), (Playable(game, cards[0]), Playable(game, cards[3]), Playable(game, cards[1], "{1}")));
        Land(game, cards[0]);
        Assert.Equal((P0, Zone.Battlefield, false), (Whose(game, cards[0]), In(game, cards[0]), Playable(game, cards[2])));
        Dies(game, it);
        Turn(game, P0);
        Land(game, cards[2]);
        Assert.Equal((P0, Zone.Battlefield), (Whose(game, cards[2]), In(game, cards[2])));
    }

    [Fact]
    public void Life_of_the_Party_goes_to_the_opponent_too_as_a_copy_goaded_for_good()
    {
        var game = Start();
        Foe(game);
        var it = Play(game, "Life of the Party", "{3}{R}");
        Assert.Equal(("0/1 FirstStrike,Haste,Trample", "0/1 Red Creature Elemental", ""), (Is(game, it), Made(game, P1), Made(game)));
        var copy = Tokens(game, P1).Single().Id;
        var other = Mine(game);
        Declare(game, it);
        Assert.Equal(("2/1", "2/2"), (PT(game, it), PT(game, other)));
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1, Step.Untap);
            Assert.Equal(("Life of the Party", "2/1"), (Declare(game, [.. Array.Empty<ObjectId>()]), PT(game, copy)));
            Turn(game, P0);
            Assert.Equal(("", "0/1"), (Declare(game), PT(game, copy)));
        }
    }

    [Theory]
    [InlineData("Forest", "yes", Zone.Battlefield)]
    [InlineData("Forest", "no", Zone.Hand)]
    [InlineData("Ox:3", "yes", Zone.Hand)]
    public void Skyclave_Aerialist_turned_Invader_takes_the_top_card_to_the_hand_or_a_land_to_the_battlefield(string top, string yes, Zone where)
    {
        var game = Start();
        var card = Deck(game, top)[0];
        var it = Play(game, "Skyclave Aerialist // Skyclave Invader", "{1}{U}");
        Assert.Equal(("2/1 Blue Creature Merfolk Scout", true), (Looks(game, it), Has(game, it, "Flying")));
        OnlyAsASorcery(game, it, "{4}", "transform");
        Assert.False(Offered(game, it, "{3}", "transform"));
        Assert.True(Offered(game, it, "{4}{G}", "transform"));
        Say(game, "", yes);
        Pool(game, "{4}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("transform", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(("18:20", "2/4 Blue Green Creature Merfolk Phyrexian Scout", true, where, false), (Lives(game), Looks(game, it), Has(game, it, "Flying"), In(game, card), Tapped(game, card)));
    }

    [Theory]
    [InlineData("Ox:3", "no", Zone.Hand)]
    [InlineData("Ox:4", "yes", Zone.Graveyard)]
    [InlineData("Ox:4", "no", Zone.Library)]
    [InlineData("Rune:1:Instant", "yes", Zone.Graveyard)]
    public void Kellan_Daring_Traveler_takes_a_small_creature_from_the_top_and_may_bin_the_rest(string top, string yes, Zone where)
    {
        var game = Start();
        var it = Play(game, "Kellan, Daring Traveler // Journey On", "{1}{W}");
        Assert.Equal("2/3 White Creature Faerie Human Scout", Looks(game, it));
        var cards = Deck(game, top + " Deep:1");
        Say(game, "", yes);
        Declare(game, it);
        Assert.Equal((where, Zone.Library, where == Zone.Library), (In(game, cards[0]), In(game, cards[1]), game.P0().Library[0] == cards[0]));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    public void Journey_On_makes_a_map_and_one_more_for_an_opponent_with_artifacts_and_Kellan_follows(int relics, int maps)
    {
        var game = Start(new Do("Mine"));
        for (var i = 0; i < relics; i++) Stone(game, P1);
        Stone(game);
        var mine = Mine(game);
        var it = Back(game, "Kellan, Daring Traveler // Journey On", "{G}");
        Assert.Equal((string.Join(", ", Enumerable.Repeat("Colorless Artifact Map", maps)), Zone.Exile), (Made(game), In(game, it)));
        Deck(game, "Ox:3");
        Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Assert.Equal((1, maps - 1), (Counters(game, mine), Tokens(game).Count));
        As(game, it, "{1}{W}");
        Assert.Equal((Zone.Battlefield, "2/3"), (In(game, it), PT(game, it)));
    }

    static ObjectId Obliterator(Game game)
    {
        var it = Play(game, "Rona, Herald of Invasion // Rona, Tolarian Obliterator", "{1}{U}");
        Begin(game, Step.Main1);
        Assert.False(Offered(game, it, "{4}", "transform"));
        Pool(game, "{5}{B}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("transform", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(("5/5 Blue Black Creature Phyrexian Wizard", true, "20:20"), (Looks(game, it), Has(game, it, "Trample"), Lives(game)));
        return it;
    }

    [Fact]
    public void Rona_Herald_of_Invasion_loots_and_is_readied_by_a_legendary_spell()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Rona, Herald of Invasion // Rona, Tolarian Obliterator", "{1}{U}");
        Junk(game);
        Deck(game, "Ox:1");
        Pay(game, it, "{T}");
        Assert.Equal(("Ox", "Junk"), (HandOf(game), GraveOf(game)));
        Spell(game, "{1}");
        Put(game, Legend("Queen", "{1}"), P1);
        As(game, Trick("{1}", "Instant") with { Supertypes = ["Legendary"] }, "{1}", by: P1);
        Assert.True(Tapped(game, it));
        As(game, Legend("King", "{1}"), "{1}");
        Assert.False(Tapped(game, it));
        OnlyAsASorcery(game, it, "{5}{B}", "transform");
    }

    [Theory]
    [InlineData("Ox", "yes", "Battlefield P0")]
    [InlineData("Ox", "no", "Exile P1")]
    [InlineData("Forest", "yes", "Battlefield P0")]
    [InlineData("Forest", "no", "Exile P1")]
    public void Rona_Tolarian_Obliterator_takes_a_card_from_the_hand_of_whoever_hurts_her(string card, string yes, string where)
    {
        var game = Start();
        var it = Obliterator(game);
        var junk = Junk(game);
        var held = card == "Ox" ? Held(game, Creature("Ox", cost: "{4}{W}"), P1) : Held(game, card, P1);
        Say(game, "", yes);
        Hit(game, Foe(game), it, 1);
        Assert.Equal((where, Zone.Hand), ($"{In(game, held)} P{Whose(game, held).Value}", In(game, junk)));
    }

    [Fact]
    public void Rona_Tolarian_Obliterator_takes_your_own_card_when_your_own_source_hurts_her()
    {
        var game = Start();
        var it = Obliterator(game);
        var (mine, theirs) = (Held(game, Creature("Ox", cost: "{4}{W}")), Junk(game, P1));
        Hit(game, Mine(game), it, 1);
        Assert.Equal("Battlefield,Hand", Zones(game, mine, theirs));
    }

    [Theory]
    [InlineData("Turtle", 0, 2)]
    [InlineData("Ninja", 2, 6)]
    [InlineData("Bear", 2, 3)]
    public void Turtle_Van_trains_its_crew_and_doubles_a_turtles_counters(string type, int had, int has)
    {
        var game = Start(new Do("Crew"));
        var (crew, other) = (Mine(game, 1, 1, "Crew", type), Mine(game, 2, 2, "Other", "Turtle"));
        if (had > 0) Count(game, crew, "+1/+1", had);
        var it = Play(game, "Turtle Van", "{3}");
        Pay(game, it, "", "crew");
        Assert.Equal(("4/4 Colorless Artifact Creature Vehicle", "TU"), (Looks(game, it), Turned(game, crew, other)));
        Say(game, "power 2", "Other");
        Pay(game, Put(game, "Thopter Fabricator"), "", "crew");
        Assert.True(Tapped(game, other));
        Declare(game, it);
        Assert.Equal((has, 0), (Counters(game, crew), Counters(game, other)));
        Assert.Equal("Crew", Offer(game, "Choose a target"));
    }

    [Fact]
    public void Fishers_Talent_makes_fish_then_sharks_then_octopuses()
    {
        var game = Start();
        var it = Play(game, "Fisher's Talent", "{2}{G}{U}");
        Deck(game, "Forest Ox:1 Forest Forest Forest Forest");
        Say(game, "", "no");
        Begin(game, Step.Upkeep);
        Assert.Equal(("", "Forest"), (Made(game), HandOf(game)));
        Say(game, "", "yes");
        Begin(game, Step.Upkeep);
        Assert.Equal(("", "Forest,Ox"), (Made(game), HandOf(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("1/1 Blue Creature Fish", 3), (Made(game), Hand(game)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(3, Hand(game));
        Assert.False(Offered(game, it, "{2}{G}{U}", "level 3"));
        Begin(game, Step.Main1);
        Pay(game, it, "{G}{U}", "level 2");
        Begin(game, Step.Upkeep);
        Assert.Equal("1/1 Blue Creature Fish, 3/3 Blue Creature Shark", Made(game));
        Begin(game, Step.Main1);
        Pay(game, it, "{2}{G}{U}", "level 3");
        Begin(game, Step.Upkeep);
        Assert.Equal(("1/1 Blue Creature Fish, 3/3 Blue Creature Shark, 8/8 Blue Creature Octopus", 5), (Made(game), Hand(game)));
    }

    [Fact]
    public void Fishers_Talent_changes_the_sharks_of_other_cards_altogether_and_no_others()
    {
        var game = Start();
        var it = Enter(game, "Fisher's Talent");
        Pay(game, it, "{G}{U}", "level 2");
        Pay(game, it, "{2}{G}{U}", "level 3");
        Put(game, "Shark Typhoon");
        Spell(game, "{3}");
        Put(game, "Shark Typhoon", P1);
        Spell(game, "{2}", by: P1);
        Assert.Equal(("8/8 Blue Creature Octopus", "2/2 Blue Creature Shark", false), (Made(game), Made(game, P1), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Archmages_Newt_gives_an_old_spell_flashback_and_saddled_for_nothing(bool saddled)
    {
        var game = Start(new Do("Rune|Crew"));
        Mine(game, 3, 3, "Crew");
        var it = Play(game, "Archmage's Newt", "{1}{U}");
        var (rune, other) = (Grave(game, Thing("Rune", "{2}", "Sorcery")), Grave(game, Thing("Other", "{2}", "Instant")));
        Grave(game, Thing("Rock", "{2}", "Artifact"));
        if (saddled) Pay(game, it, "", "saddle");
        Fight(game, [it]);
        Assert.Equal(("20:18", "Other,Rune"), (Lives(game), Offer(game, "target")));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal((saddled, false), (For(game, rune, "", "with flashback"), For(game, other, "{2}", "with flashback")));
        if (!saddled) Assert.False(For(game, rune, "{1}", "with flashback"));
        As(game, rune, saddled ? "" : "{2}", "with flashback");
        Assert.Equal(Zone.Exile, In(game, rune));
    }

    [Fact]
    public void Archmages_Newt_gives_flashback_for_the_turn_only()
    {
        var game = Start(new Do("Rune"));
        var rune = Grave(game, Thing("Rune", "{2}", "Sorcery"));
        Fight(game, [Enter(game, "Archmage's Newt")]);
        Turn(game, P0);
        Assert.False(For(game, rune, "{2}"));
    }

    [Theory]
    [InlineData("yes", 20, Zone.Battlefield)]
    [InlineData("no", 19, Zone.Graveyard)]
    public void Imprison_counters_a_tap_ability_for_one_mana_or_is_destroyed(string yes, int life, Zone where)
    {
        var game = Start(new Do("Prodigal Sorcerer"), new Do("P0"));
        var tim = Put(game, "Prodigal Sorcerer", P1);
        Put(game, "Prodigal Sorcerer", P1, Zone.Hand);
        Say(game, "", yes);
        var it = Play(game, "Imprison", "{B}");
        Assert.Equal(tim, On(game, it));
        var land = Put(game, "Forest");
        Pool(game, "");
        Use(game, tim, by: P1);
        Assert.Equal((life, where, yes == "yes", true), (Life(game), In(game, it), Tapped(game, land), Tapped(game, tim)));
    }

    [Fact]
    public void Imprison_leaves_mana_abilities_and_those_without_the_tap_symbol_alone()
    {
        var game = Start(new Do());
        var (elf, dragon) = (Put(game, "Llanowar Elves", P1), Put(game, "Shivan Dragon", P1));
        var (one, two) = (Wear(game, "Imprison", elf), Wear(game, "Imprison", dragon));
        Pool(game, "");
        As(game, Trick("{G}", "Instant"), "", by: P1);
        Use(game, dragon, by: P1);
        Assert.Equal((true, "6/5", "Battlefield,Battlefield"), (Tapped(game, elf), PT(game, dragon), Zones(game, one, two)));
    }

    [Theory]
    [InlineData("yes", 20, Zone.Battlefield)]
    [InlineData("no", 18, Zone.Graveyard)]
    public void Imprison_calls_off_an_attacker_for_one_mana_or_is_destroyed(string yes, int life, Zone where)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Wear(game, "Imprison", foe);
        Put(game, "Forest");
        Say(game, "", yes);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((life, where, true), (Life(game), In(game, it), Tapped(game, foe)));
    }

    [Theory]
    [InlineData(1, "yes", 18, Zone.Battlefield)]
    [InlineData(2, "yes", 20, Zone.Battlefield)]
    [InlineData(1, "no", 20, Zone.Graveyard)]
    public void Imprison_calls_off_a_blocker_and_the_attacker_it_alone_blocked_gets_through(int blockers, string yes, int life, Zone where)
    {
        var game = Start();
        var (mine, foe, other) = (Mine(game), Foe(game, 0, 9), Foe(game, 0, 9, "Other"));
        var it = Wear(game, "Imprison", foe);
        Put(game, "Forest");
        Say(game, "", yes);
        Fight(game, [mine], blockers == 1 ? [(foe, mine)] : [(foe, mine), (other, mine)]);
        Assert.Equal((life, where, yes == "yes"), (Life(game, P1), In(game, it), Tapped(game, foe)));
    }

    [Theory]
    [InlineData("yes", 14, 0)]
    [InlineData("no", 16, 2)]
    public void Mercurial_Spelldancer_trades_two_oil_for_a_copy_of_the_next_instant_or_sorcery(string yes, int life, int oil)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mercurial Spelldancer", "{1}{U}");
        Spell(game, "{1}", "Artifact");
        As(game, Bear, "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal(1, Counters(game, it, "oil"));
        Spell(game, "{1}");
        Assert.Equal(2, Counters(game, it, "oil"));
        var foe = Foe(game);
        Say(game, "", yes);
        Fight(game, [it], (foe, it));
        Assert.Equal(("20:18", oil), (Lives(game), Counters(game, it, "oil")));
        game.Emit(new StepBegan(Step.Main2, P0));
        Spell(game, "{1}", "Artifact");
        As(game, "Shock", "{R}");
        Assert.Equal(life, Life(game, P1));
        As(game, "Shock", "{R}");
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void Mercurial_Spelldancer_offers_new_targets_and_copies_this_turn_only()
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Mercurial Spelldancer");
        var foe = Foe(game);
        Count(game, it, "oil", 5);
        Fight(game, [it]);
        game.Emit(new StepBegan(Step.Main2, P0));
        As(game, "Shock", "{R}", settle: false);
        Say(game, "", "Foe");
        Settle(game);
        Assert.Equal(("20:16", Zone.Graveyard, 3), (Lives(game), In(game, foe), Counters(game, it, "oil") - 1));
        Say(game, "", "P1");
        Fight(game, [it]);
        Turn(game, P0);
        var life = Life(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal(life - 2, Life(game, P1));
    }

    /// <summary>The mana in the pool that may be spent on some things only.</summary>
    static string Tied(Game game) => string.Concat(game.P0().RestrictedList.Select(x => string.Concat(Enumerable.Repeat(x.Color is { } color ? ManaCost.Symbol(color) : "C", x.Amount))));

    [Fact]
    public void Ashling_loots_as_she_enters_and_turns_for_blue_mana_into_one_who_makes_dear_mana()
    {
        var game = Start(new Do("Junk"));
        var junk = Junk(game);
        Deck(game, "Ox:1 Elk:1");
        var it = Play(game, "Ashling, Rekindled // Ashling, Rimebound", "{1}{R}");
        Assert.Equal(("1/3 Red Creature Elemental Sorcerer", Zone.Graveyard, "Ox"), (Looks(game, it), In(game, junk), HandOf(game)));
        Pool(game, "{R}");
        Begin(game, Step.Main1);
        Assert.Equal("1/3 Red Creature Elemental Sorcerer", Looks(game, it));
        Pool(game, "{U}", P1);
        Begin(game, Step.Main1, P1);
        Assert.Equal("1/3 Red Creature Elemental Sorcerer", Looks(game, it));
        Say(game, "color", "Red");
        Pool(game, "{U}");
        Begin(game, Step.Main1);
        Assert.Equal(("1/3 Blue Creature Elemental Wizard", "RR"), (Looks(game, it), Tied(game)));
        bool Can(string cost) { var id = Held(game, Creature("Big", cost: cost)); game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id); }
        Assert.Equal((false, false), (Can("{1}{R}"), Can("{2}{R}")));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.Equal((true, false), (Can("{2}{R}{R}"), Can("{2}{R}")));
    }

    [Fact]
    public void Ashling_Rimebound_makes_mana_each_first_main_phase_that_cannot_turn_her_back()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Ashling, Rekindled // Ashling, Rimebound", "{1}{R}");
        Say(game, "color", "Red");
        Pool(game, "{U}");
        Begin(game, Step.Main1);
        Turn(game, P0, Step.Upkeep);
        Pool(game, "");
        Begin(game, Step.Main1);
        Assert.Equal(("1/3 Blue Creature Elemental Wizard", "RR"), (Looks(game, it), Tied(game)));
        Combat(game, Step.Main2, []);
        Assert.Equal("", Tied(game));
        var junk = Junk(game);
        Turn(game, P0, Step.Upkeep);
        Pool(game, "");
        Tire(game, Put(game, "Forest"));
        Put(game, "Mountain");
        Begin(game, Step.Main1);
        Assert.Equal(("1/3 Red Creature Elemental Sorcerer", Zone.Graveyard, 1), (Looks(game, it), In(game, junk), Hand(game)));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("Charm", 2)]
    [InlineData("", 0)]
    public void Disturbing_Mirth_draws_two_for_another_creature_or_enchantment(string given, int drawn)
    {
        var game = Start(new Do(given, yes: given != "", few: given == ""));
        var all = new Dictionary<string, ObjectId> { ["Mine"] = Mine(game), ["Charm"] = Charm(game) };
        Stone(game);
        Foe(game);
        var it = Play(game, "Disturbing Mirth", "{B}{R}");
        Assert.Equal((drawn, Zone.Battlefield, 2 - drawn / 2), (Hand(game), In(game, it), all.Values.Count(x => In(game, x) == Zone.Battlefield)));
        if (given != "") Assert.Equal((Zone.Graveyard, "Charm,Mine"), (In(game, all[given]), Offer(game)));
    }

    [Fact]
    public void Disturbing_Mirth_sacrificed_manifests_dread_and_destroyed_does_not()
    {
        var game = Start(new Do("Disturbing Mirth"));
        var first = Enter(game, "Disturbing Mirth");
        var destroyed = Enter(game, "Disturbing Mirth", P1);
        game.Destroy(destroyed);
        Settle(game);
        Assert.Equal("", Made(game, P1) + Board(game, P1));
        var cards = Deck(game, "Ox:3 Rune:1 Elk:2 Deep:1");
        Say(game, "manifest", "Elk");
        Say(game, "face down", "Elk");
        Play(game, "Disturbing Mirth", "{B}{R}");
        Assert.Equal("Graveyard,Hand,Hand,Battlefield,Graveyard", Zones(game, first, cards[0], cards[1], cards[2], cards[3]));
        Assert.Equal((true, "2/2"), (game.State.Object(cards[2]).FaceDown, PT(game, cards[2])));
    }

    [Fact]
    public void Massimo_gives_each_creature_that_enters_a_cheap_spell_to_cast_when_it_connects()
    {
        var game = Start(new Do("Shock|P1"));
        Grave(game, "Shock");
        Grave(game, Thing("Dear", "{2}", "Instant"));
        Grave(game, Body("Cub", cost: "{1}"));
        Grave(game, Trick(name: "Theirs"), P1);
        var it = Play(game, "Massimo, the Magician", "{U}{R}{W}");
        Assert.Equal(("3/2 White Blue Red Creature Cat Wizard", "Shock", "Shock"), (Looks(game, it), ExileOf(game), Offer(game, "target")));
        Fight(game, [it]);
        Assert.Equal(("20:15", "Shock"), (Lives(game), ExileOf(game)));
        Grave(game, "Lava Spike");
        Say(game, "target", "Lava Spike|P1");
        var mine = Come(game, Body("Mine"));
        Assert.Equal("Lava Spike,Shock", ExileOf(game));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal("20:10", Lives(game));
        Come(game, Body("Foe"), P1);
        var plain = Come(game, Body("Plain"));
        Turn(game, P0);
        Fight(game, [plain]);
        Assert.Equal("20:8", Lives(game));
    }

    [Fact]
    public void Massimo_need_not_exile_a_spell_nor_cast_the_copy()
    {
        var game = Start(new Do("P1", few: true));
        Grave(game, "Shock");
        Say(game, "target", "");
        var it = Enter(game, "Massimo, the Magician");
        Assert.Equal("Shock", GraveOf(game));
        Fight(game, [it]);
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData("yes", 18, 12)]
    [InlineData("no", 20, 16)]
    public void The_Kingpin_of_Crime_has_the_sturdy_hit_with_their_toughness_for_two_life(string yes, int mine, int theirs)
    {
        var game = Start();
        var brute = Mine(game, 3, 2, "Brute");
        var it = Play(game, "The Kingpin of Crime", "{1}{W}{B}");
        Assert.Equal("1/5 White Black Creature Human Villain", Looks(game, it));
        Say(game, "", yes);
        Foe(game, 0, 9);
        Combat(game, Step.BeginCombat, [it, brute]);
        Combat(game, Step.DeclareAttackers, [it, brute]);
        Assert.Equal((mine, "1/5", "3/2"), (Life(game), PT(game, it), PT(game, brute)));
        Strike(game);
        Assert.Equal(theirs, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Say(game, "", "no");
        Fight(game, [it]);
        Assert.Equal((mine, theirs - 1), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{1}{W}", "yes", "21:19")]
    [InlineData("{1}{B}", "yes", "21:19")]
    [InlineData("{1}{W}", "no", "20:20")]
    [InlineData("{1}{G}", "yes", "20:20")]
    public void The_Kingpin_of_Crime_extorts_for_white_or_black(string mana, string yes, string lives)
    {
        var game = Start();
        Enter(game, "The Kingpin of Crime");
        Say(game, "", yes);
        As(game, Held(game, Trick("{1}")), mana, settle: false, left: 1);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Altar_of_the_Wretched_draws_and_mills_the_power_of_a_nontoken_creature_and_comes_back(bool yes, int x)
    {
        var game = Start(new Do("Ox", yes: yes, few: !yes));
        var ox = Mine(game, 3, 1, "Ox");
        Mine(game, 5, 5, "Big");
        Token(game);
        var it = Play(game, "Altar of the Wretched // Wretched Bonemass", "{2}{B}");
        Assert.Equal((x, yes ? x + 1 : 0, yes ? Zone.Graveyard : Zone.Battlefield), (Hand(game), Buried(game), In(game, ox)));
        if (yes) Assert.Equal("Big,Ox", Offer(game));
        Dies(game, it);
        Pay(game, it, "{2}{B}", "return");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Wretched_Bonemass_is_as_strong_as_what_it_is_made_of_and_has_its_abilities()
    {
        var game = Start(new Do("Bird|Knight"));
        var (bird, knight) = (Mine(game, 2, 2, "Bird", keywords: "Flying Vigilance"), Grave(game, "Black Knight"));
        var left = Mine(game, 4, 4, "Left", keywords: "Trample");
        Stone(game);
        var it = Put(game, "Altar of the Wretched // Wretched Bonemass");
        Assert.False(Offered(game, it, "{2}{B}", "craft"));
        Say(game, "Choose", "Bird|Black Knight");
        Say(game, "You may", "no");
        Pay(game, it, "{2}{B}{B}", "craft");
        Assert.Equal("Exile,Exile,Battlefield,Battlefield", Zones(game, bird, knight, left, it));
        Assert.Equal(("4/4 Black Creature Horror Skeleton", "FirstStrike,Flying,Vigilance"), (Looks(game, it), All(game, it, "Flying", "FirstStrike", "DoubleStrike", "Deathtouch", "Haste", "Hexproof", "Indestructible", "Lifelink", "Menace", "Reach", "Trample", "Vigilance").Split(',').Order().Aggregate((a, b) => a + "," + b)));
        var (white, red) = (Foe(game, 0, 9, "White", cost: "{W}", keywords: "Flying"), Foe(game, 0, 9, "Red", cost: "{R}", keywords: "Flying"));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("Red", Blocks(game, (white, it), (red, it)));
    }

    [Theory]
    [InlineData("{1}{B}", 20)]
    [InlineData("{1}{B}{G}", 23)]
    [InlineData("{1}{B}{W}", 23)]
    [InlineData("{1}{B}{G}{W}", 26)]
    public void Stronghold_Arena_gains_three_life_for_each_kick(string mana, int life)
    {
        var game = Start();
        As(game, "Stronghold Arena", mana);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("yes", "Ox", 17)]
    [InlineData("no", "", 20)]
    public void Stronghold_Arena_reveals_the_top_card_once_for_all_who_connect(string yes, string hand, int life)
    {
        var game = Start();
        Enter(game, "Stronghold Arena");
        Deck(game, "Ox:3 Elk:5");
        var (one, two, three) = (Mine(game), Mine(game), Foe(game));
        Say(game, "", yes);
        Hit(game, one, P1, 1, combat: false);
        Hit(game, three, P0, 0);
        Assert.Equal("", HandOf(game));
        Fight(game, [one, two]);
        Assert.Equal((hand, life, 15), (HandOf(game), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Rhovanion_Rampager_eats_another_creature_and_leaves_an_army_of_his_power()
    {
        var game = Start(new Do("Ox"));
        var ox = Mine(game, 4, 1, "Ox");
        Count(game, ox, "+1/+1", 1);
        var it = Play(game, "Rhovanion Rampager", "{2}{B}");
        Declare(game, it);
        Assert.Equal((Zone.Graveyard, 5, "8/7", null), (In(game, ox), Counters(game, it), PT(game, it), Offer(game, "nothing")));
        Dies(game, it);
        Assert.Equal(("8/8 Black Creature Army Goblin", 8), (Made(game), Counters(game, Tokens(game).Single().Id)));
        Dies(game, Enter(game, "Rhovanion Rampager"));
        Assert.Equal("11/11 Black Creature Army Goblin", Made(game));
    }

    [Fact]
    public void Rhovanion_Rampager_makes_a_goblin_of_another_army_and_need_not_eat()
    {
        var game = Start(new Do(few: true, yes: false));
        var (army, it) = (Mine(game, 1, 1, "Troops", "Zombie Army"), Enter(game, "Rhovanion Rampager"));
        Declare(game, it);
        Assert.Equal(("3/2", Zone.Battlefield), (PT(game, it), In(game, army)));
        Dies(game, it);
        Assert.Equal(("4/4 Green Creature Army Goblin Zombie", ""), (Looks(game, army), Made(game)));
    }

    [Theory]
    [InlineData("Wastes", true)]
    [InlineData("Lander", true)]
    [InlineData("", false)]
    public void Larval_Scoutlander_trades_a_land_or_a_lander_for_two_basic_lands(string given, bool yes)
    {
        var game = Start(new Do(given + "|Forest", yes: yes, few: !yes));
        var (land, lander, rock) = (Put(game, "Wastes"), Put(game, Of("Lander", "Artifact", "Lander"), P0), Stone(game));
        Tire(game, land);
        Put(game, "Savannah", P0, Zone.Library);
        var it = Play(game, "Larval Scoutlander", "{2}{G}");
        Assert.Equal((given == "Wastes" ? 1 : 0, given == "Lander" ? 1 : 0), (In(game, land) == Zone.Graveyard ? 1 : 0, In(game, lander) == Zone.Graveyard ? 1 : 0));
        var found = game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList();
        Assert.Equal((yes ? 2 : 0, yes, yes), (found.Count, found.Any(x => x.Tapped), Shuffled(game)));
        if (yes) Assert.Equal("Lander,Wastes", Offers(game).First());
        if (yes) Assert.DoesNotContain("Savannah", string.Join(",", Offers(game)));
    }

    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Offers.Select(x => x.Names)];

    /// <summary>A creature of this power is tapped for the station ability of this spacecraft.</summary>
    static void Station(Game game, ObjectId it, int power)
    {
        var crew = Mine(game, power, 1, "Hand" + power);
        Say(game, "station", "Hand" + power);
        Pay(game, it, "", "station");
        Assert.True(Tapped(game, crew));
    }

    [Fact]
    public void Larval_Scoutlander_flies_as_a_creature_with_seven_charges()
    {
        var game = Start(new Do(yes: false, few: true));
        var it = Enter(game, "Larval Scoutlander");
        Station(game, it, 6);
        Assert.Equal((6, "Green Artifact Spacecraft", false), (Counters(game, it, "charge"), Looks(game, it), Has(game, it, "Flying")));
        Station(game, it, 1);
        Assert.Equal((7, "3/3 Green Artifact Creature Spacecraft", true), (Counters(game, it, "charge"), Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Nim_Deathmantle_makes_a_black_zombie_of_its_wearer_whom_few_can_block()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Nim Deathmantle", "{2}");
        Pay(game, it, "{4}", "equip");
        Assert.Equal(("4/4 Black Creature Zombie", "Intimidate"), (Looks(game, mine), Kw(game, mine)));
        var (green, black, golem) = (Foe(game), Foe(game, name: "Black", cost: "{B}"), Put(game, Golem(), P1));
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal("Black,Golem", Blocks(game, (green, mine), (black, mine), (golem, mine)));
    }

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    [Theory]
    [InlineData("mine", 4, Zone.Battlefield)]
    [InlineData("mine", 3, Zone.Graveyard)]
    [InlineData("lent to them", 4, Zone.Battlefield)]
    [InlineData("borrowed", 4, Zone.Graveyard)]
    public void Nim_Deathmantle_brings_back_a_creature_put_into_your_graveyard_for_four(string whose, int lands, Zone where)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Wastes");
        var it = Put(game, "Nim Deathmantle");
        var body = whose == "borrowed" ? Foe(game, name: "Body") : Mine(game, name: "Body");
        if (whose != "mine") Give(game, body, whose == "borrowed" ? P0 : P1);
        Dies(game, body);
        Assert.Equal((where, where == Zone.Battlefield ? body : null), (In(game, body), On(game, it)));
        if (where == Zone.Battlefield) Assert.Equal((P0, "4/4 Black Creature Zombie", 4), (Whose(game, body), Looks(game, body), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Nim_Deathmantle_asks_nothing_for_a_token()
    {
        var game = Start();
        for (var i = 0; i < 4; i++) Put(game, "Wastes");
        Put(game, "Nim Deathmantle");
        Dies(game, Token(game));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Tapped));
    }

    [Fact]
    public void Descendants_Fury_trades_one_who_connected_for_the_next_of_its_kind()
    {
        var game = Start(new Do("Scout"));
        var (scout, elf, home) = (Mine(game, 2, 2, "Scout", "Human Scout"), Mine(game, 2, 2, "Elf", "Elf"), Mine(game, 2, 2, "Home", "Goblin"));
        var it = Play(game, "Descendants' Fury", "{3}{R}");
        Top(game, Body("Deep", type: "Scout"));
        var kin = Top(game, Body("Kin", 5, 5, "Scout Merfolk"));
        Top(game, Body("Gob", type: "Goblin"));
        Top(game, "Forest");
        Top(game, Trick());
        var size = Library(game);
        Fight(game, [scout, elf]);
        Assert.Equal(("Elf,Scout", "Graveyard,Battlefield,Battlefield,Battlefield", "Deep", "Forest,Gob,Trick"), (Offer(game), Zones(game, scout, elf, kin, home), Topmost(game), Bottoms(game, 3)));
        Assert.Equal((size - 1, "20:16"), (Library(game), Lives(game)));
    }

    [Fact]
    public void Descendants_Fury_may_be_declined_and_finds_nothing_without_kin()
    {
        var game = Start(new Do("Scout"));
        var scout = Mine(game, 2, 2, "Scout", "Scout");
        Enter(game, "Descendants' Fury");
        Say(game, "", "no");
        Fight(game, [scout]);
        Assert.Equal(Zone.Battlefield, In(game, scout));
        Say(game, "", "yes");
        Turn(game, P0, Step.Untap);
        Fight(game, [scout]);
        Assert.Equal((Zone.Graveyard, 40, "Descendants' Fury"), (In(game, scout), Library(game), Board(game)));
    }

    [Theory]
    [InlineData("yes", "Foe", "Exile,Exile")]
    [InlineData("yes", "", "Exile,Battlefield")]
    [InlineData("no", "Foe", "Graveyard,Battlefield")]
    public void Sinister_Concierge_dying_suspends_itself_and_a_creature(string yes, string aim, string zones)
    {
        var game = Start(new Do(aim, yes: yes == "yes", few: aim == ""));
        var foe = Foe(game, 3, 3);
        var it = Play(game, "Sinister Concierge", "{1}{U}");
        Assert.Equal("2/1 Blue Creature Human Wizard", Looks(game, it));
        Dies(game, it);
        Assert.Equal(zones, Zones(game, it, foe));
        if (yes == "no") return;
        Assert.Equal((3, aim == "" ? 0 : 3), (Counters(game, it, "time"), Counters(game, foe, "time")));
        for (var i = 0; i < 2; i++) { Turn(game, P1, Step.Upkeep); Turn(game, P0, Step.Upkeep); }
        Assert.Equal((Zone.Exile, 1, aim == "" ? 0 : 1), (In(game, it), Counters(game, it, "time"), Counters(game, foe, "time")));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Go(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P1, aim != ""), (In(game, foe), Whose(game, foe), Has(game, foe, "Haste")));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Go(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P0, true), (In(game, it), Whose(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Mizzix_copies_a_permanent_spell_from_elsewhere_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Mizzix, Replica Rider", "{4}{R}");
        Assert.Equal(("4/5 Red Creature Goblin Wizard", true), (Looks(game, it), Has(game, it, "Flying")));
        var card = Way(game, "Outlaw Stitcher", "{4}{U}", "plot");
        Turn(game, P0);
        for (var i = 0; i < 2; i++) Put(game, "Mountain");
        As(game, card, "", "plotted");
        var copy = Tokens(game).Single(x => x.Card.Name == "Outlaw Stitcher").Id;
        Assert.Equal((true, false, "1/4"), (Has(game, copy, "Haste"), Has(game, card, "Haste"), PT(game, copy)));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, copy));
        Turn(game, P0, Step.End);
        Assert.Equal((0, Zone.Battlefield), (On(game, "Outlaw Stitcher") - 1, In(game, card)));
    }

    [Theory]
    [InlineData("grave", "yes", 2, 16)]
    [InlineData("grave", "no", 2, 18)]
    [InlineData("grave", "yes", 1, 18)]
    [InlineData("hand", "yes", 2, 18)]
    public void Mizzix_copies_a_spell_cast_from_the_graveyard_for_two_mana(string from, string yes, int lands, int life)
    {
        var game = Start(new Do("P1"));
        Enter(game, "Mizzix, Replica Rider");
        Say(game, "", yes);
        var card = Named("Shock") with { Keywords = [] };
        var id = from == "hand" ? Held(game, card) : Grave(game, "Firebolt");
        for (var i = 0; i < lands; i++) Put(game, "Mountain");
        game.Emit(new PriorityGiven(P0));
        if (from == "hand") As(game, id, "{R}"); else { Pool(game, "{4}{R}"); game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0); Settle(game); }
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("P0", "Evie Frye")]
    [InlineData("P1", "")]
    public void Jacob_Frye_calls_his_sister(string who, string hand)
    {
        var game = Start(new Do(who + "|Evie Frye"));
        Put(game, "Evie Frye", P0, Zone.Library);
        var it = Play(game, "Jacob Frye", "{2}{B}");
        Assert.Equal(("3/2 Black Creature Assassin Human", hand), (Looks(game, it), HandOf(game)));
    }

    [Fact]
    public void Jacob_Frye_casts_copies_of_dead_assassins_and_of_freerunning_cards()
    {
        var game = Start(new Do("Killer|Chain Assassination"));
        var it = Enter(game, "Jacob Frye");
        var (killer, chain, ox) = (Grave(game, Body("Killer", 4, 4, "Assassin", "{2}{B}")), Grave(game, "Chain Assassination"), Grave(game, Body("Ox")));
        Grave(game, Body("Theirs", type: "Assassin"), P1);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Combat(game, Step.DeclareBlockers, []);
        for (var i = 0; i < 3; i++) Put(game, "Swamp");
        Go(game, Step.CombatDamage);
        Assert.Equal(("Chain Assassination,Killer", "Killer", "4/4 Black Creature Assassin", 3), (Offer(game, "target"), ExileOf(game), Made(game), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped)));
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, killer, chain, ox));
    }

    [Fact]
    public void Jacob_Frye_casts_nothing_he_cannot_pay_and_does_not_wake_for_others()
    {
        var game = Start(new Do("Killer"));
        Enter(game, "Jacob Frye");
        var killer = Grave(game, Body("Killer", 4, 4, "Assassin", "{2}{B}"));
        Hit(game, Mine(game), P1, 2);
        Assert.Equal(Zone.Graveyard, In(game, killer));
        Hit(game, Mine(game, type: "Assassin"), P1, 2);
        Assert.Equal((Zone.Exile, ""), (In(game, killer), Made(game)));
    }

    [Theory]
    [InlineData("mine")]
    [InlineData("borrowed")]
    public void Hofri_Ghostforge_makes_a_spirit_of_a_dead_creature_until_it_leaves(string whose)
    {
        var game = Start();
        var body = whose == "mine" ? Mine(game, name: "Body") : Foe(game, name: "Body");
        if (whose != "mine") Give(game, body, P0);
        var it = Play(game, "Hofri Ghostforge", "{3}{R}{W}");
        Assert.Equal("4/5 White Red Creature Cleric Dwarf", Looks(game, it));
        Dies(game, body);
        var token = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, "3/3 Green Creature Bear Spirit", "Haste,Trample"), (In(game, body), Looks(game, token), Kw(game, token)));
        Dies(game, token);
        Assert.Equal((Zone.Graveyard, game.State.Object(body).Owner), (In(game, body), whose == "mine" ? P0 : P1));
        Assert.Empty(Tokens(game));
        Dies(game, Foe(game));
        Dies(game, it);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Hofri_Ghostforge_strengthens_your_spirits_alone()
    {
        var game = Start();
        Enter(game, "Hofri Ghostforge");
        var (ghost, bear, theirs) = (Mine(game, type: "Spirit"), Mine(game), Foe(game, type: "Spirit"));
        Assert.Equal("3/3 Haste,Trample; 2/2; 2/2", Is(game, ghost, bear, theirs));
    }

    [Theory]
    [InlineData("yes", "{2}", "Instant", 18, "")]
    [InlineData("no", "{2}", "Instant", 20, "2/1 Red Creature Monkey Pirate")]
    [InlineData("yes", "{1}", "Instant", 20, "2/1 Red Creature Monkey Pirate")]
    [InlineData("yes", "{2}", "Sorcery", 20, "2/1 Red Creature Monkey Pirate")]
    public void Baral_and_Kari_Zev_cast_a_smaller_spell_of_the_same_type_or_call_Ragavan(string yes, string cost, string type, int life, string made)
    {
        var game = Start(new Do("Shock|P1"));
        var it = Play(game, "Baral and Kari Zev", "{1}{U}{R}");
        Assert.Equal("2/4 FirstStrike,Menace", Is(game, it));
        var shock = Held(game, "Shock");
        Say(game, "", yes);
        Spell(game, cost, type);
        Assert.Equal((life, made, life == 18 ? Zone.Graveyard : Zone.Hand), (Life(game, P1), Made(game), In(game, shock)));
        if (made != "") Assert.Equal((true, "First Mate Ragavan", true), (Has(game, Tokens(game)[0].Id, "Haste"), Tokens(game)[0].Card.Name, Tokens(game)[0].Card.Supertypes.Contains("Legendary")));
        Spell(game, "{4}");
        Assert.Equal((life, made), (Life(game, P1), Made(game)));
        if (made == "") return;
        Turn(game, P1);
        Assert.False(Has(game, Tokens(game)[0].Id, "Haste"));
    }

    [Theory]
    [InlineData("yes", 15, false)]
    [InlineData("no", 18, true)]
    public void Soundwave_Sonic_Spy_plays_back_a_spell_of_the_cost_of_the_damage_and_converts(string yes, int life, bool front)
    {
        var game = Start(new Do("Hit|P1"));
        var it = Play(game, "Soundwave, Sonic Spy // Soundwave, Superior Captain", "{1}{W}{U}{B}");
        Assert.Equal("5/4 White Blue Black Artifact Creature Robot", Looks(game, it));
        var (bolt, big, mine) = (Put(game, "Volcanic Hammer", P1, Zone.Graveyard), Grave(game, Trick("{3}", "Instant", "Big"), P1), Grave(game, Trick("{2}", "Instant", "Own")));
        Grave(game, Body("Cub"), P1);
        var tok = Token(game, power: 2);
        Say(game, "", yes);
        Say(game, "target", "Volcanic Hammer|P1");
        Hit(game, Mine(game), P1, 0);
        Fight(game, [tok]);
        Assert.Equal(("Volcanic Hammer", life, Zone.Exile), (Offers(game)[0], Life(game, P1), In(game, bolt)));
        Assert.Equal("Graveyard,Graveyard", Zones(game, big, mine));
        Assert.Equal(front ? "5/4 White Blue Black Artifact Creature Robot" : "White Blue Black Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData("{3}", "Ravage", "3/3 Black Artifact Creature Robot", "Deathtouch,Menace")]
    [InlineData("{2}", "Laserbeak", "2/2 Blue Artifact Creature Robot", "Flying,Hexproof")]
    [InlineData("{0}", "Laserbeak", "2/2 Blue Artifact Creature Robot", "Flying,Hexproof")]
    public void Soundwave_Superior_Captain_ejects_a_cassette_by_the_cost_of_your_spell(string cost, string name, string looks, string keywords)
    {
        var game = Start();
        var it = Way(game, "Soundwave, Sonic Spy // Soundwave, Superior Captain", "{2}{W}{U}{B}", "converted");
        Assert.Equal("White Blue Black Artifact", Looks(game, it));
        Spell(game, "{1}", by: P1);
        Assert.Equal("", Made(game));
        Spell(game, cost);
        var made = Tokens(game).Single();
        Assert.Equal((name, looks, keywords, true), (made.Card.Name, Looks(game, made.Id), Kw(game, made.Id), made.Card.Supertypes.Contains("Legendary")));
        Assert.Equal("5/4 White Blue Black Artifact Creature Robot", Looks(game, it));
        Spell(game, cost);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Meathook_Massacre_II_has_each_player_sacrifice_X_and_raises_the_dead_for_you()
    {
        var game = Start(new Do("Mine|Two"), new Do("Foe", yes: false));
        var (mine, foe, big) = (Mine(game), Foe(game), Foe(game, 9, 9, "Big"));
        Say(game, "", "yes");
        var it = As(game, "Meathook Massacre II", "{2}{B}{B}{B}{B}");
        Assert.Equal(("17:20", "Battlefield,Battlefield,Battlefield", "1,1,0"), (Lives(game), Zones(game, mine, foe, big), Counted(game, "finality", mine, foe, big)));
        Assert.Equal((P0, P0, P1, Zone.Battlefield), (Whose(game, mine), Whose(game, foe), Whose(game, big), In(game, it)));
        Say(game, "", "no");
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal(("17:20", "Exile,Exile"), (Lives(game), Zones(game, mine, foe)));
    }

    [Theory]
    [InlineData("mine", "no", "", "Graveyard", "20:20")]
    [InlineData("mine", "yes", "", "Battlefield P0", "17:20")]
    [InlineData("theirs", "", "no", "Battlefield P0", "20:20")]
    [InlineData("theirs", "", "yes", "Graveyard", "20:17")]
    [InlineData("borrowed", "yes", "", "Battlefield P0", "17:20")]
    public void Meathook_Massacre_II_asks_three_life_of_whoever_controlled_the_dead(string whose, string mine, string theirs, string where, string lives)
    {
        var game = Start();
        Say(game, "", mine);
        Say(game, "", theirs, P1);
        Enter(game, "Meathook Massacre II");
        var body = whose == "mine" ? Mine(game) : Foe(game);
        if (whose == "borrowed") Give(game, body, P0);
        Dies(game, body);
        Assert.Equal((where, lives), ($"{In(game, body)}{(In(game, body) == Zone.Battlefield ? $" P{Whose(game, body).Value}" : "")}", Lives(game)));
    }

    [Theory]
    [InlineData("Mine", "{1}{G}", 1)]
    [InlineData("Mine", "{1}{R}", 0)]
    [InlineData("Mine", "{2}", 0)]
    [InlineData("Mine", "{R}{G}", 1)]
    public void CAMP_trains_a_creature_and_finds_junk_for_one_of_the_lands_color(string aim, string cost, int junk)
    {
        var game = Start(new Do(aim));
        var mine = Mine(game, cost: cost);
        Foe(game);
        var it = Play(game, "C.A.M.P.", "{3}");
        var (land, other) = (Put(game, "Forest"), Put(game, "Mountain"));
        Tire(game, land, other);
        Say(game, "", "Forest|Mine");
        Pay(game, it, "{3}", "fortify");
        Assert.Equal(land, On(game, it));
        game.Emit(new Untapped(land));
        game.Emit(new Untapped(other));
        Makes(game, other);
        Settle(game);
        Assert.Equal(0, Counters(game, mine));
        Assert.Equal("G", Makes(game, land));
        Settle(game);
        Assert.Equal((1, string.Join("", Enumerable.Repeat("Colorless Artifact Junk", junk)), "Mine"), (Counters(game, mine), Made(game), Offer(game)));
        if (junk == 0) return;
        var card = Deck(game, "Ox:3")[0];
        Pay(game, Tokens(game)[0].Id, "{T}");
        Assert.Equal((Zone.Exile, true), (In(game, card), For(game, card, "{3}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unlucky_Cabbage_Merchant_finds_a_land_for_a_food_and_goes_to_the_bottom_first(bool yes)
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Unlucky Cabbage Merchant", "{1}{G}");
        Assert.Equal("Colorless Artifact Food", Made(game));
        Say(game, "", yes ? "yes" : "no");
        Dies(game, Put(game, Food(), P0));
        Assert.Equal(40, Library(game));
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal((23, yes ? Zone.Library : Zone.Battlefield, 40, yes), (Life(game), In(game, it), Library(game), Shuffled(game)));
        Assert.Equal(yes ? 1 : 0, game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Tapped));
        Assert.True(!yes || game.State.Player(P0).Library[^1] != it || game.Log.OfType<LibraryShuffled>().Any());
    }

    [Theory]
    [InlineData("creature")]
    [InlineData("instant")]
    public void Kheru_Spellsnatcher_turned_up_steals_a_spell_for_good(string kind)
    {
        var game = Start(new Do("Ox"));
        var it = Way(game, "Kheru Spellsnatcher", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Turn(game, P1);
        var ox = As(game, kind == "creature" ? Creature("Ox", 4, 4, cost: "{4}{W}") : Thing("Ox", "{4}{W}", "Instant"), "{4}{W}", by: P1, settle: false);
        Unmask(game, it, "{4}{U}{U}");
        Assert.Equal(("3/3 Blue Creature Snake Wizard", Zone.Exile), (Looks(game, it), In(game, ox)));
        Assert.False(For(game, ox, "{4}{W}", by: P1));
        Dies(game, it);
        Turn(game, P0);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, ox, ""));
        As(game, ox, "");
        Assert.Equal(kind == "creature" ? (Zone.Battlefield, P0) : (Zone.Graveyard, P1), (In(game, ox), Whose(game, ox)));
    }

    [Fact]
    public void Mardu_Siegebreaker_attacks_with_copies_of_the_creature_it_holds()
    {
        var game = Start(new Do("Ox"));
        var (ox, foe) = (Mine(game, 3, 3, "Ox"), Foe(game));
        Count(game, ox, "+1/+1", 2);
        var it = Play(game, "Mardu Siegebreaker", "{1}{R}{W}{B}");
        Assert.Equal(("4/4 Deathtouch,Haste", Zone.Exile, "Ox"), (Is(game, it), In(game, ox), Offer(game)));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        var token = game.State.Battlefield.Single(x => x.IsToken);
        Assert.Equal(("3/3 Green Creature Bear", true, true), (Looks(game, token.Id), token.Tapped, token.Attacking));
        Combat(game, Step.DeclareBlockers, []);
        Strike(game);
        Assert.Equal("20:13", Lives(game));
        Turn(game, P1, Step.End);
        Assert.Single(Tokens(game));
        Turn(game, P0, Step.End);
        Assert.Empty(Tokens(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 0, Zone.Battlefield), (In(game, ox), Counters(game, ox), In(game, foe)));
    }

    [Fact]
    public void Mardu_Siegebreaker_holding_nothing_makes_no_token()
    {
        var game = Start(new Do(few: true));
        Mine(game);
        var it = Play(game, "Mardu Siegebreaker", "{1}{R}{W}{B}");
        Assert.Equal("Mardu Siegebreaker", Declare(game, it));
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Amphin_Mutineer_turns_a_creature_into_a_salamander_warrior_of_its_controller(string aim)
    {
        var game = Start(new Do(aim));
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, name: "Newt", type: "Salamander");
        var it = Play(game, "Amphin Mutineer", "{3}{U}");
        Assert.Equal(("3/3 Blue Creature Pirate Salamander", Zone.Exile, "Foe,Mine"), (Looks(game, it), In(game, aim == "Foe" ? foe : mine), Offer(game)));
        Assert.Equal("4/3 Blue Creature Salamander Warrior", Made(game, aim == "Foe" ? P1 : P0));
        Assert.Equal("", Made(game, aim == "Foe" ? P0 : P1));
    }

    [Fact]
    public void Amphin_Mutineer_comes_back_for_an_encore()
    {
        var game = Start(new Do("Foe"));
        var (it, foe) = (Grave(game, "Amphin Mutineer"), Foe(game));
        OnlyAsASorcery(game, it, "{4}{U}{U}", "encore");
        Pay(game, it, "{4}{U}{U}", "encore");
        var token = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, Zone.Exile, "3/3 Blue Creature Pirate Salamander", true), (In(game, it), In(game, foe), Looks(game, token), Has(game, token, "Haste")));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.True(game.State.Object(token).Attacking);
        Strike(game);
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Balefang_the_Unslayable_stops_life_gain_and_gives_away_an_angel_that_must_attack()
    {
        var game = Start();
        var it = Play(game, "Balefang the Unslayable", "{3}{R}{R}");
        Assert.Equal(("5/5 Red Creature Demon Dragon", "Flying,Trample"), (Looks(game, it), All(game, it, "Flying", "Trample")));
        var angel = Tokens(game, P1).Single();
        Assert.Equal(("Baneslayer Angel", "5/5 White Creature Angel", "Flying,FirstStrike,Lifelink", true), (angel.Card.Name, Looks(game, angel.Id), All(game, angel.Id, "Flying", "FirstStrike", "Lifelink"), angel.Tapped));
        Assert.Equal("", Made(game));
        Gain(game, 3);
        Gain(game, 3, P1);
        Assert.Equal("20:20", Lives(game));
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1, Step.Untap);
            Assert.Equal("Baneslayer Angel", Declare(game));
            Turn(game, P0, Step.Untap);
        }
        var (bird, archon, hawk) = (angel.Id, Foe(game, name: "Archon", type: "Archon", keywords: "Flying"), Foe(game, name: "Hawk", type: "Bird", keywords: "Flying"));
        game.Emit(new Untapped(bird));
        Declare(game, it);
        Assert.Equal("Hawk", Blocks(game, (bird, it), (archon, it), (hawk, it)));
        Turn(game, P1, Step.Untap);
        Declare(game, bird);
        Assert.Equal("", Blocks(game, (it, bird)));
        Strike(game);
        Assert.Equal(("15:20", 0), (Lives(game), Damage(game, it)));
    }

    [Fact]
    public void Twisted_Sewer_Witch_dresses_every_rat_as_wicked()
    {
        var game = Start();
        var (rat, mine, theirs) = (Mine(game, type: "Rat", name: "Old"), Mine(game), Foe(game, type: "Rat"));
        var it = Play(game, "Twisted Sewer-Witch", "{3}{B}{B}");
        var young = Tokens(game).Single(x => x.Card.Subtypes.Contains("Rat")).Id;
        Assert.Equal(("3/4 Black Creature Human Warlock", "2/2 Black Creature Rat", "3/3 2/2 2/2"), (Looks(game, it), Looks(game, young), PTs(game, rat, mine, theirs)));
        Assert.Equal(2, On(game, "Wicked"));
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("Old", Blocks(game, (young, foe), (rat, foe)));
        Turn(game, P0);
        Dies(game, young);
        Assert.Equal(("20:19", 1), (Lives(game), On(game, "Wicked")));
        Enter(game, "Twisted Sewer-Witch");
        Assert.Equal(("20:18", 2, "3/3"), (Lives(game), On(game, "Wicked"), PT(game, rat)));
    }

    [Fact]
    public void Polukranos_Engine_of_Ruin_leaves_two_hydras_for_each_nontoken_hydra_that_dies()
    {
        var game = Start();
        var it = Play(game, "Polukranos Reborn // Polukranos, Engine of Ruin", "{G}{G}{G}");
        Assert.Equal(("4/5 Green Creature Hydra", "Reach"), (Looks(game, it), Kw(game, it)));
        Dies(game, Mine(game, type: "Hydra"));
        Assert.Equal("", Made(game));
        OnlyAsASorcery(game, it, "{6}{W}", "transform");
        Assert.False(Offered(game, it, "{5}", "transform"));
        Pool(game, "{6}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("transform", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(("18:20", "6/6 White Green Creature Hydra Phyrexian", "Lifelink,Reach"), (Lives(game), Looks(game, it), Kw(game, it)));
        const string pair = "3/3 White Green Creature Hydra Phyrexian";
        Dies(game, Mine(game, type: "Hydra"));
        Assert.Equal(($"{pair}, {pair}", "3/3 Lifelink; 3/3 Reach"), (Made(game), string.Join("; ", Tokens(game).Select(x => Is(game, x.Id)).Order())));
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Hydra"));
        Assert.Single(Tokens(game));
        Dies(game, it);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(0, "2/2")]
    [InlineData(2, "6/6")]
    public void Outlaw_Stitcher_stitches_a_rogue_stronger_for_each_earlier_spell(int before, string size)
    {
        var game = Start();
        Spell(game, "{1}", by: P1);
        for (var i = 0; i < before; i++) Spell(game, "{1}");
        var it = Play(game, "Outlaw Stitcher", "{3}{U}");
        Assert.Equal(("1/4 Blue Creature Human Warlock", $"{size} Blue Black Creature Rogue Zombie"), (Looks(game, it), Made(game)));
    }

    [Fact]
    public void Outlaw_Stitcher_is_plotted_for_a_later_turn()
    {
        var game = Start();
        var it = Way(game, "Outlaw Stitcher", "{4}{U}", "plot");
        Assert.Equal((Zone.Exile, false), (In(game, it), For(game, it, "", "plotted")));
        Turn(game, P0);
        Spell(game, "{1}");
        As(game, it, "", "plotted");
        Assert.Equal((Zone.Battlefield, "4/4 Blue Black Creature Rogue Zombie"), (In(game, it), Made(game)));
    }

    [Fact]
    public void Ambitious_Augmenter_grows_with_dear_spells_and_leaves_a_fractal_with_all_its_counters()
    {
        var game = Start();
        var it = Play(game, "Ambitious Augmenter", "{G}");
        Spell(game, "{1}");
        Spell(game, "{2}", by: P1);
        Assert.Equal("1/1", PT(game, it));
        Spell(game, "{2}");
        Assert.Equal("2/2", PT(game, it));
        Spell(game, "{2}");
        Assert.Equal("2/2", PT(game, it));
        Spell(game, "{3}");
        Count(game, it, "charge", 2);
        Dies(game, it);
        var fractal = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Blue Green Creature Fractal", 2, 2), (Looks(game, fractal), Counters(game, fractal), Counters(game, fractal, "charge")));
        Dies(game, Enter(game, "Ambitious Augmenter"));
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(5, 4)]
    [InlineData(0, 0)]
    public void Volcano_Hellion_deals_as_much_as_you_like_to_you_and_a_creature_past_all_prevention(int amount, int armor)
    {
        var game = Start(new Do("Foe", number: amount));
        for (var i = 0; i < armor; i++) Put(game, "Urza's Armor");
        var foe = Foe(game, 9, 9);
        Mine(game);
        Count(game, foe, "shield", 1);
        var it = Play(game, "Volcano Hellion", "{2}{R}{R}");
        Assert.Equal(("6/5", 20 - amount, amount, "Foe,Mine,Volcano Hellion"), (PT(game, it), Life(game), Damage(game, foe), Offer(game)));
    }

    [Theory]
    [InlineData(15, Zone.Battlefield, 0)]
    [InlineData(14, Zone.Graveyard, 14)]
    public void Volcano_Hellion_echoes_for_your_life_total(int mana, Zone where, int left)
    {
        var game = Start(new Do("Foe", number: 2));
        Foe(game);
        var it = Play(game, "Volcano Hellion", "{2}{R}{R}");
        game.ChangeLife(P0, -3, "test");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Pool(game, $"{{{mana}}}");
        Begin(game, Step.Upkeep);
        Assert.Equal((where, left), (In(game, it), game.P0().Pool.Total));
        Turn(game, P0);
        Pool(game, "");
        Begin(game, Step.Upkeep);
        Assert.Equal(where, In(game, it));
    }

    [Theory]
    [InlineData("Instant", "", "{1}", "Ox:5", 16)]
    [InlineData("Sorcery", "", "{4}", "Ox:1", 17)]
    [InlineData("Creature", "Villain", "{2}", "Ox:2", 20)]
    public void Lady_Loki_trades_your_first_trick_for_a_card_and_deals_the_difference(string type, string subtype, string cost, string next, int life)
    {
        var game = Start();
        var it = Play(game, "Lady Loki, Agent of Chaos", "{5}{R}");
        Assert.Equal("5/5 Red Creature God Sorcerer Villain", Looks(game, it));
        Turn(game, P0);
        var cards = Deck(game, $"Forest Plains {next} Deep:1");
        As(game, Creature("Cub", cost: "{1}"), "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("", ExileOf(game));
        var card = As(game, Thing("First", cost, type) with { Subtypes = subtype == "" ? [] : [subtype] }, cost);
        Assert.Equal((life, "Exile,Exile,Exile,Battlefield,Library"), (Life(game, P1), Zones(game, card, cards[0], cards[1], cards[2], cards[3])));
        var second = Spell(game, "{1}");
        Assert.Equal((Zone.Graveyard, life), (In(game, second), Life(game, P1)));
    }

    [Fact]
    public void Lady_Loki_leaves_the_card_exiled_if_you_do_not_cast_it()
    {
        var game = Start(new Do(yes: false));
        Enter(game, "Lady Loki, Agent of Chaos");
        var ox = Deck(game, "Ox:5")[0];
        Spell(game, "{1}");
        Assert.Equal((16, Zone.Exile), (Life(game, P1), In(game, ox)));
    }

    [Fact]
    public void Ravenous_Gigantotherium_devours_and_divides_its_power_among_creatures_that_hit_back()
    {
        var game = Start(new Do("Snack|One|Two"));
        var (snack, one, two, big) = (Mine(game, name: "Snack"), Foe(game, 2, 3, "One"), Foe(game, 1, 9, "Two"), Foe(game, 9, 9, "Big"));
        Say(game, "target", "One|Two");
        Say(game, "Divide", "3");
        var it = Play(game, "Ravenous Gigantotherium", "{5}{G}{G}");
        Assert.Equal((Zone.Graveyard, "6/6", Zone.Graveyard, 3, 0, 3), (In(game, snack), PT(game, it), In(game, one), Damage(game, two), Damage(game, big), Damage(game, it)));
    }

    [Fact]
    public void Ravenous_Gigantotherium_fed_nothing_has_three_damage_to_divide_and_need_not()
    {
        var game = Start(new Do("One|Two|Three|Four"));
        foreach (var name in new[] { "One", "Two", "Three", "Four" }) Foe(game, 1, 1, name);
        var it = Play(game, "Ravenous Gigantotherium", "{5}{G}{G}");
        Assert.Equal(("3/3", 1), (PT(game, it), game.State.Battlefield.Count(x => x.Controller == P1)));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Yorion_Sky_Nomad_flickers_what_you_own_and_control_until_the_end_step()
    {
        var game = Start(new Do("Mine|Charm|Tok"));
        var (mine, charm, token, other, land, foe, stolen, lent) = (Mine(game), Charm(game), Token(game), Mine(game, name: "Other"), Put(game, "Forest"), Foe(game), Foe(game, name: "Stolen"), Mine(game, name: "Lent"));
        Give(game, stolen, P0);
        Give(game, lent, P1);
        Count(game, mine, "+1/+1", 1);
        var it = As(game, "Yorion, Sky Nomad", "{3}{U}{W}");
        Assert.Equal(("4/5 White Blue Creature Bird Serpent", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal(("Charm,Mine,Other,Tok", "Exile,Exile,Battlefield,Battlefield"), (Offer(game), Zones(game, mine, charm, other, it)));
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield", 0, 0), (Zones(game, mine, charm), Counters(game, mine), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{3}{U}{U}", true)]
    [InlineData("{3}{W}{W}", true)]
    [InlineData("{3}{W}{G}", false)]
    public void Yorion_Sky_Nomad_is_cast_for_white_or_blue(string mana, bool can)
    {
        var game = Start();
        Assert.Equal(can, For(game, Held(game, "Yorion, Sky Nomad"), mana));
    }

    [Fact]
    public void Mirror_Style_Master_lends_a_creature_the_power_to_copy_the_modified_attackers()
    {
        var game = Start(new Do("Mine"));
        var (mine, plain, worn) = (Mine(game), Mine(game, name: "Plain"), Mine(game, 1, 1, "Worn"));
        Wear(game, "Short Sword", worn);
        var it = Play(game, "Mirror-Style Master", "{4}{R}{R}");
        Assert.Equal(("3/3", 1, 0), (PT(game, it), Counters(game, mine), Counters(game, it)));
        Combat(game, Step.BeginCombat, [mine, plain, worn]);
        Combat(game, Step.DeclareAttackers, [mine, plain, worn]);
        var tokens = Tokens(game);
        Assert.Equal(("Mine 2/2,Worn 1/1", true), (string.Join(",", tokens.Select(x => $"{x.Card.Name} {PT(game, x.Id)}").Order()), tokens.All(x => x.Tapped && x.Attacking)));
        Combat(game, Step.DeclareBlockers, []);
        Go(game, Step.CombatDamage);
        Assert.Equal(20 - 3 - 2 - 2 - 2 - 1, Life(game, P1));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Declare(game, mine);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Mirror_Style_Master_backing_itself_copies_itself()
    {
        var game = Start(new Do("Mirror-Style Master"));
        var it = Play(game, "Mirror-Style Master", "{4}{R}{R}");
        Assert.Equal("4/4", PT(game, it));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("Mirror-Style Master", true), (Tokens(game).Single().Card.Name, Tokens(game).Single().Attacking));
    }

    [Theory]
    [InlineData("their Foe 2/2, their Rock is Artifact, their hand Shock", "Foe grave; Rock field; their hand 1")]
    [InlineData("their Rock is Artifact, their hand Shock", "Rock field; their hand 0")]
    [InlineData("their Rock is Artifact", "Rock field; their hand 0")]
    public void Momentum_Breaker_takes_a_creature_or_else_a_card(string board, string after)
    {
        var game = Start();
        Lay(game, board);
        var mine = Mine(game);
        Play(game, "Momentum Breaker", "{1}{B}");
        Shows(game, after);
        Assert.Equal((Zone.Battlefield, 1), (In(game, mine), game.P0().Speed));
    }

    [Fact]
    public void Momentum_Breaker_takes_a_vehicle_and_gives_life_for_your_speed()
    {
        var game = Start();
        var wagon = Put(game, Wagon(), P1);
        Held(game, "Shock", P1);
        var it = Play(game, "Momentum Breaker", "{1}{B}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, wagon), Hand(game, P1)));
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        Assert.Equal(2, game.P0().Speed);
        Turn(game, P0);
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        Pay(game, it, "{2}", "life");
        Assert.Equal((23, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData(0, 8, 17)]
    [InlineData(1, 8, 17)]
    [InlineData(2, 8, 17)]
    public void Entropic_Battlecruiser_makes_attacked_opponents_discard_or_bleed(int hand, int charges, int life)
    {
        var game = Start();
        var it = Play(game, "Entropic Battlecruiser", "{3}{B}");
        for (var i = 0; i < hand; i++) Held(game, "Shock", P1);
        Station(game, it, charges);
        Assert.Equal(("3/10 Black Artifact Creature Spacecraft", "Deathtouch,Flying"), (Looks(game, it), All(game, it, "Deathtouch", "Flying")));
        Declare(game, it);
        Assert.Equal((Math.Max(0, hand - 1), life), (Hand(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 17)]
    public void Entropic_Battlecruiser_with_one_charge_bleeds_an_opponent_who_discards(int charges, int life)
    {
        var game = Start();
        var it = Enter(game, "Entropic Battlecruiser");
        if (charges > 0) Station(game, it, charges);
        Assert.Equal("Black Artifact Spacecraft", Looks(game, it));
        game.Discard(P1, Held(game, "Shock", P1));
        game.Discard(P0, Held(game, "Shock"));
        Settle(game);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("P1", 2, "4/4")]
    [InlineData("", 1, "3/3")]
    public void Communal_Brewing_shares_a_draw_and_brews_bigger_creatures(string aim, int counters, string size)
    {
        var game = Start(new Do(aim, few: aim == ""));
        var it = Play(game, "Communal Brewing", "{2}{G}");
        Assert.Equal((counters, counters - 1, 0), (Counters(game, it, "ingredient"), Hand(game, P1), Hand(game)));
        var bear = As(game, Bear, "{1}{G}");
        Assert.Equal((size, counters), (PT(game, bear), Counters(game, bear)));
        Assert.Equal(("2/2", "2/2"), (PT(game, As(game, Body("Theirs") with { Keywords = ["Flash"] }, "{1}{G}", by: P1)), PT(game, Mine(game))));
    }

    [Fact]
    public void Hama_takes_a_milled_spell_that_helpers_can_pay_for_on_your_turn()
    {
        var game = Start(new Do("P1|Shockwave"));
        var cards = Deck(game, "Forest Ox:2 Shockwave:3:Instant Deep:1", P1);
        Grave(game, Thing("Old", "{1}", "Sorcery"), P1);
        var it = As(game, "Hama, the Bloodbender", "{2}{U}{B}{U}");
        Assert.Equal(("3/3 Blue Black Creature Human Warlock", "Exile", "Forest,Old,Ox", "Old,Shockwave"), (Looks(game, it), Zones(game, cards[2]), GraveOf(game, P1), Offer(game, "")));
        Assert.Equal((false, true), (For(game, cards[2], "{1}"), For(game, cards[2], "{2}")));
        Turn(game, P1);
        Assert.False(For(game, cards[2], "{3}"));
        Assert.False(For(game, cards[2], "{3}", by: P1));
        Turn(game, P0);
        Stone(game);
        Mine(game);
        Assert.True(For(game, cards[2], ""));
        Enter(game, "Avatar Aang // Aang, Master of Elements");
        Deck(game, "Yak:1");
        var hand = Hand(game);
        As(game, cards[2], "");
        Assert.Equal((Zone.Graveyard, 3), (In(game, cards[2]), game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped)));
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Hama_gone_or_finding_only_creatures_and_lands_lends_nothing()
    {
        var game = Start(new Do("P1|Rune"));
        var card = Deck(game, "Rune:0:Instant Ox:1 Ox:1", P1)[0];
        var it = Enter(game, "Hama, the Bloodbender");
        Assert.True(For(game, card, ""));
        Dies(game, it);
        Assert.False(For(game, card, "{3}"));
        Enter(game, "Hama, the Bloodbender");
        Assert.Equal("Rune", ExileOf(game, P1));
    }

    [Fact]
    public void Evelyn_collects_from_both_libraries_and_plays_one_a_turn_with_any_mana()
    {
        var game = Start();
        var mine = Deck(game, "Forest Ox:1 Elk:1 Yak:1");
        var theirs = new[] { Top(game, Creature("Third", cost: "{W}"), P1), Top(game, Creature("Second", cost: "{W}{W}"), P1), Top(game, "Plains", P1) };
        Turn(game, P1);
        var it = As(game, "Evelyn, the Covetous", "{2}{U}{B}{R}");
        Assert.Equal(("2/5 Blue Black Red Creature Rogue Vampire", "Exile,Exile"), (Looks(game, it), Zones(game, mine[0], theirs[2])));
        Assert.Equal((1, 1), (Counters(game, mine[0], "collection"), Counters(game, theirs[2], "collection")));
        Come(game, Body("Bat", type: "Vampire"));
        Come(game, Body("Foe", type: "Vampire"), P1);
        Come(game, Body("Cub"));
        Assert.Equal(("Forest,Ox", "Plains,Second"), (ExileOf(game), ExileOf(game, P1)));
        Assert.False(For(game, theirs[1], "{G}{G}"));
        Turn(game, P0);
        Assert.Equal((true, true, true), (Playable(game, theirs[1], "{G}{G}"), Playable(game, theirs[2]), Playable(game, mine[1], "{1}")));
        As(game, theirs[1], "{G}{G}");
        Assert.Equal((P0, false, false), (Whose(game, theirs[1]), Playable(game, theirs[2]), Playable(game, mine[1], "{1}")));
        Turn(game, P0);
        Land(game, theirs[2]);
        Assert.Equal((Zone.Battlefield, P0, false), (In(game, theirs[2]), Whose(game, theirs[2]), Playable(game, mine[1], "{1}")));
    }

    [Fact]
    public void Evelyn_plays_no_card_that_got_its_collection_counter_otherwise_but_those_of_an_earlier_Evelyn()
    {
        var game = Start();
        var mine = Deck(game, "Ox:1")[0];
        var other = Put(game, Creature("Elk", cost: "{1}"), P0, Zone.Exile);
        Count(game, other, "collection", 1);
        var it = Enter(game, "Evelyn, the Covetous");
        Assert.Equal((true, false), (For(game, mine, "{1}"), For(game, other, "{1}")));
        Dies(game, it);
        Assert.False(For(game, mine, "{1}"));
        Enter(game, "Evelyn, the Covetous");
        Assert.True(For(game, mine, "{1}"));
    }

    [Fact]
    public void Painters_Studio_lends_two_cards_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var cards = Deck(game, "Ox:1 Forest Deep:1");
        var room = Play(game, "Painter's Studio // Defaced Gallery", "{2}{R}");
        Assert.Equal(("Forest,Ox", true, true), (ExileOf(game), Playable(game, cards[0], "{1}"), Playable(game, cards[1])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((true, true), (Playable(game, cards[0], "{1}"), Playable(game, cards[1])));
        Land(game, cards[1]);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, cards[0], "{1}"));
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        Declare(game, one);
        Assert.Equal("2/2", PT(game, one));
        Strike(game);
        Begin(game, Step.Main1);
        Tire(game, cards[1]);
        Unlock(game, room, "{1}{R}", true);
        Turn(game, P0, Step.Untap);
        Declare(game, one);
        Assert.Equal("3/2 2/2 2/2", PTs(game, one, two, foe));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, one));
    }

    [Fact]
    public void Defaced_Gallery_cast_alone_exiles_nothing()
    {
        var game = Start();
        var room = Half(game, Held(game, "Painter's Studio // Defaced Gallery"), "{1}{R}", back: true);
        Assert.Equal((Zone.Battlefield, ""), (In(game, room), ExileOf(game)));
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("3/2", PT(game, mine));
    }

    [Fact]
    public void Primeval_Spawn_cast_enters_and_leaving_casts_spells_of_ten_mana_together()
    {
        var game = Start(new Do("Ox|Elk|Yak"));
        var it = Play(game, "Primeval Spawn", "{5}{W}{U}{B}{R}{G}");
        Assert.Equal(("10/10 White Blue Black Red Green Creature Avatar", "Lifelink,Trample,Vigilance"), (Looks(game, it), Kw(game, it)));
        var cards = Deck(game, "Ox:6 Elk:4 Yak:1 Forest Rune:0:Instant Plains Plains Plains Plains Plains Deep:1");
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(("Battlefield,Battlefield,Exile,Exile", "Deep"), (Zones(game, cards[0], cards[1], cards[2], cards[3]), Topmost(game)));
    }

    [Fact]
    public void Primeval_Spawn_put_onto_the_battlefield_or_cast_for_nothing_is_exiled()
    {
        var game = Start();
        Top(game, "Plains");
        Assert.Equal((Zone.Exile, "Plains"), (In(game, Enter(game, "Primeval Spawn")), Topmost(game)));
        var held = Held(game, "Primeval Spawn");
        Put(game, "Omniscience");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == held), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, "Plains"), (In(game, held), Topmost(game)));
    }

    [Fact]
    public void USS_Enterprise_D_finds_a_card_with_its_first_charge_of_each_turn()
    {
        var game = Start();
        var cards = Deck(game, "Ox:1 Forest Deep:1");
        var it = Play(game, "U.S.S. Enterprise-D, Galaxy-Class", "{3}");
        Assert.Equal("Colorless Artifact Spacecraft", Looks(game, it));
        Station(game, it, 3);
        Assert.Equal(("Ox", true), (ExileOf(game), For(game, cards[0], "{1}")));
        Station(game, it, 3);
        Assert.Equal(("Ox", 6, false), (ExileOf(game), Counters(game, it, "charge"), Has(game, it, "Flying")));
        Turn(game, P0);
        Assert.False(For(game, cards[0], "{1}"));
        Count(game, it, "oil", 1);
        Assert.Equal("Ox", ExileOf(game));
        Station(game, it, 1);
        Assert.Equal(("Forest,Ox", true), (ExileOf(game), Playable(game, cards[1])));
        Assert.Equal(("4/5 Colorless Artifact Creature Spacecraft", "Flying,Vigilance"), (Looks(game, it), All(game, it, "Flying", "Vigilance")));
    }

    [Fact]
    public void Possibility_Technician_lends_cards_for_as_long_as_you_have_a_kavu()
    {
        var game = Start();
        var cards = Deck(game, "Ox:1 Elk:1 Forest Deep:1");
        var it = Play(game, "Possibility Technician", "{2}{R}");
        Assert.Equal(("3/3 Red Creature Artificer Kavu", "Ox"), (Looks(game, it), ExileOf(game)));
        var kavu = Come(game, Body("Kavu", type: "Kavu"));
        Come(game, Body("Foe", type: "Kavu"), P1);
        Come(game, Body("Cub"));
        Assert.Equal("Elk,Ox", ExileOf(game));
        Turn(game, P1);
        Turn(game, P0);
        Dies(game, it);
        Assert.True(For(game, cards[0], "{1}"));
        game.MoveToZone(kavu, Zone.Hand);
        Assert.Equal((false, false), (For(game, cards[0], "{1}"), For(game, cards[1], "{1}")));
        Put(game, Body("Late", type: "Kavu"), P0);
        As(game, cards[1], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
    }

    [Fact]
    public void Possibility_Technician_warps_in_for_a_turn()
    {
        var game = Start();
        Deck(game, "Ox:1");
        var it = Way(game, "Possibility Technician", "{1}{R}", "with warp");
        Assert.Equal((Zone.Battlefield, "Ox"), (In(game, it), ExileOf(game)));
        Go(game, Step.End);
        Assert.Equal((Zone.Exile, false), (In(game, it), For(game, it, "{2}{R}")));
        Turn(game, P0);
        As(game, it, "{2}{R}");
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    /// <summary>The next die rolled shows this number.</summary>
    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    [Theory]
    [InlineData(1, "Forest", "Forest", "Ox,Rock,Rune", "")]
    [InlineData(9, "Forest", "Forest", "Ox,Rock,Rune", "")]
    [InlineData(9, "", "", "Forest,Ox,Rock,Rune", "")]
    [InlineData(10, "Forest", "", "Forest,Ox,Rock,Rune", "3/3 Green Creature Wolf")]
    [InlineData(19, "Forest", "", "Forest,Ox,Rock,Rune", "3/3 Green Creature Wolf")]
    public void Journey_to_the_Lost_City_goes_by_the_die(int roll, string wants, string down, string exiled, string made)
    {
        var game = Start(new Do(wants, yes: wants != "", few: wants == ""));
        var it = Play(game, "Journey to the Lost City", "{3}{G}");
        var cards = Deck(game, "Forest Ox:3 Rock:2:Artifact Rune:1:Instant Deep:1");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", ExileOf(game));
        Roll(game, roll);
        Begin(game, Step.Upkeep);
        Assert.Equal((down, exiled, made, "Deep", Zone.Battlefield), (string.Join(",", cards.Where(x => In(game, x) == Zone.Battlefield).Select(x => game.State.Object(x).Card.Name)), ExileOf(game), Made(game), Topmost(game), In(game, it)));
    }

    [Fact]
    public void Journey_to_the_Lost_City_ends_with_a_twenty_and_everything_it_has_exiled()
    {
        var game = Start();
        var it = Enter(game, "Journey to the Lost City");
        var cards = Deck(game, "Forest Ox:3 Rock:2:Artifact Rune:1:Instant Elk:1 Plains Spell:1:Sorcery Yak:2 Deep:1");
        Roll(game, 10);
        Begin(game, Step.Upkeep);
        Roll(game, 20);
        Begin(game, Step.Upkeep);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Exile,Battlefield,Battlefield,Exile,Battlefield,Library", Zone.Graveyard), (Zones(game, cards), In(game, it)));
    }

    [Fact]
    public void Kotose_hunts_down_every_copy_of_a_card_and_plays_one()
    {
        var game = Start(new Do("Shock"));
        var (one, two, three, other) = (Grave(game, "Shock", P1), Held(game, "Shock", P1), Put(game, "Shock", P1, Zone.Library), Held(game, "Opt", P1));
        Grave(game, "Plains", P1);
        Grave(game, "Steel Wall", P1);
        var it = Play(game, "Kotose, the Silent Spider", "{3}{U}{B}");
        Assert.Equal(("4/4 Blue Black Creature Human Ninja", "Exile,Exile,Exile,Hand", true), (Looks(game, it), Zones(game, one, two, three, other), Shuffled(game, P1)));
        Assert.Equal("Shock,Steel Wall", Offers(game)[0]);
        Assert.Equal((true, true, true), (For(game, one, "{G}"), For(game, two, "{G}"), For(game, three, "{G}")));
        Assert.False(For(game, one, "{R}", by: P1));
        Say(game, "", "P1");
        As(game, two, "{G}");
        Assert.Equal((18, Zone.Graveyard, false, false), (Life(game, P1), In(game, two), For(game, one, "{R}"), For(game, three, "{R}")));
    }

    [Fact]
    public void Kotose_gone_or_stolen_plays_nothing()
    {
        var game = Start(new Do("Shock"));
        var one = Grave(game, "Shock", P1);
        var it = Enter(game, "Kotose, the Silent Spider");
        Assert.True(For(game, one, "{R}"));
        Give(game, it, P1);
        Settle(game);
        Assert.Equal((false, false), (For(game, one, "{R}"), For(game, one, "{R}", by: P1)));
        Give(game, it, P0);
        Settle(game);
        Assert.False(For(game, one, "{R}"));
    }

    [Fact]
    public void Azula_takes_a_creature_and_then_a_card_of_the_graveyard_to_cast_on_your_turn()
    {
        var game = Start(new Do("P1"), new Do("Foe|Rune"));
        var (foe, big, rune) = (Foe(game, cost: "{W}{W}"), Foe(game, 9, 9, "Big"), Grave(game, Thing("Rune", "{1}{W}", "Sorcery"), P1));
        Put(game, Body("Tok") with { IsToken = true }, P1);
        Grave(game, "Plains", P1);
        var it = Play(game, "Azula, Cunning Usurper", "{2}{U}{B}{B}");
        Assert.Equal(("4/4 Blue Black Creature Human Noble Rogue", "Exile,Battlefield,Exile", "Plains"), (Looks(game, it), Zones(game, foe, big, rune), GraveOf(game, P1)));
        Assert.Equal("Big,Foe", Offers(game, P1)[0]);
        Turn(game, P1);
        Assert.False(For(game, foe, "{G}{G}"));
        Turn(game, P0);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("RR", Pooled(game));
        Combat(game, Step.DeclareBlockers, []);
        Assert.Equal("RR", Pooled(game));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == rune), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, ""), (In(game, rune), Pooled(game)));
        As(game, foe, "{2}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Azula_may_take_the_very_creature_if_it_is_the_only_card_left_and_her_mana_ends_with_combat()
    {
        var game = Start(new Do("P1"));
        Foe(game);
        var it = Enter(game, "Azula, Cunning Usurper");
        Assert.Equal("Foe", ExileOf(game, P1));
        Declare(game, it);
        Assert.Equal("RR", Pooled(game));
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        Go(game, Step.Main2);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData("left", "Lefty")]
    [InlineData("right", "Righty")]
    public void Raging_River_lets_only_one_bank_and_the_fliers_block(string side, string blocker)
    {
        var game = Start(new Do(), new Do("Lefty"));
        var it = Play(game, "Raging River", "{R}{R}");
        var (left, right, hawk, mine) = (Foe(game, 0, 9, "Lefty"), Foe(game, 0, 9, "Righty"), Foe(game, 0, 9, "Hawk", keywords: "Flying"), Mine(game));
        Say(game, "", side);
        Declare(game, mine);
        Assert.Equal("Lefty,Righty", Offer(game, "", P1));
        Assert.Equal($"{blocker},Hawk", Blocks(game, (left, mine), (right, mine), (hawk, mine)));
        Strike(game);
        game.Emit(new StepBegan(Step.Main2, P0));
        Dies(game, it);
        Turn(game, P0, Step.Untap);
        Declare(game, mine);
        Assert.Equal("Lefty,Righty,Hawk", Blocks(game, (left, mine), (right, mine), (hawk, mine)));
    }

    [Fact]
    public void Raging_River_keeps_latecomers_out_and_does_nothing_for_the_opponent()
    {
        var game = Start(new Do(), new Do(few: true));
        Enter(game, "Raging River");
        var mine = Mine(game);
        Declare(game, mine);
        var late = Foe(game, name: "Late");
        Assert.Equal("", Blocks(game, (late, mine)));
        Strike(game);
        Turn(game, P1, Step.Untap);
        game.Emit(new Untapped(mine));
        var asked = Of(game, P0).Asked.Count;
        Declare(game, late);
        Assert.Equal("Mine", Blocks(game, (mine, late)));
        Assert.DoesNotContain(Of(game, P0).Asked.Skip(asked), x => x is ChooseOne or ChooseTargets);
    }

    [Theory]
    [InlineData("resolves")]
    [InlineData("countered")]
    public void Hideous_Taskmaster_borrows_a_creature_as_it_is_cast(string how)
    {
        var game = Start(new Do("Foe"));
        var (foe, rock) = (Foe(game), Stone(game, P1));
        var other = Stone(game, P1, "Other");
        Tire(game, foe);
        var it = Play(game, "Hideous Taskmaster", "{6}{R}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        ResolveTop(game);
        Assert.Equal((P0, "U", "Haste,Trample", 1), (Whose(game, foe), Turned(game, foe), All(game, foe, "Haste", "Trample"), game.State.Stack.Count));
        if (how == "countered") game.MoveToZone(it, Zone.Graveyard); else Settle(game);
        if (how == "resolves") Assert.Equal(("7/2 Colorless Creature Eldrazi", "Haste,Trample"), (Looks(game, it), All(game, it, "Haste", "Trample")));
        Declare(game, foe);
        Assert.Single(game.State.Battlefield, x => x.Controller == P1);
        if (how == "resolves")
        {
            Strike(game);
            game.Emit(new Untapped(foe));
            Stone(game, P1, "More");
            Declare(game, it);
            Assert.Single(game.State.Battlefield, x => x.Controller == P1);
        }
        Turn(game, P1);
        Assert.Equal((P1, ""), (Whose(game, foe), All(game, foe, "Haste", "Trample")));
        Assert.True(In(game, rock) == Zone.Graveyard || In(game, other) == Zone.Graveyard);
    }

    [Fact]
    public void Nihiloor_taps_a_creature_to_take_one_no_stronger_while_it_stays()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, big) = (Mine(game, 3, 3), Foe(game, 3, 1), Foe(game, 4, 4, "Big"));
        Tire(game, Mine(game, 9, 9, "Tired"));
        var it = Play(game, "Nihiloor", "{2}{W}{U}{B}");
        Assert.Equal(("3/5 White Blue Black Creature Horror", "TUU", P0, "Mine,Nihiloor", "Foe"), (Looks(game, it), Turned(game, mine, foe, big), Whose(game, foe), Offers(game)[0], Offer(game)));
        Declare(game, foe);
        Assert.Equal("22:18", Lives(game));
        Strike(game);
        Turn(game, P0, Step.Untap);
        var before = Lives(game);
        Declare(game, mine);
        Assert.Equal(before, Lives(game));
        Dies(game, it);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Nihiloor_tapping_nothing_takes_nothing()
    {
        var game = Start(new Do(few: true, yes: false));
        var (mine, foe) = (Mine(game), Foe(game));
        Enter(game, "Nihiloor");
        Assert.Equal((P1, false), (Whose(game, foe), Tapped(game, mine)));
    }

    static bool Out(Game game, ObjectId id) => game.State.Object(id).PhasedOut;

    [Fact]
    public void Out_of_Time_phases_every_creature_out_until_its_time_is_up()
    {
        var game = Start();
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        Count(game, foe, "+1/+1", 1);
        Tire(game, mine, foe, stone);
        var it = Play(game, "Out of Time", "{1}{W}{W}");
        Assert.Equal((true, true, false, "UUT", 2), (Out(game, mine), Out(game, foe), Out(game, stone), Turned(game, mine, foe, stone), Counters(game, it, "time")));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((true, 2), (Out(game, foe), Counters(game, it, "time")));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((true, 1), (Out(game, mine), Counters(game, it, "time")));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, false, false, "3/3"), (In(game, it), Out(game, mine), Out(game, foe), PT(game, foe)));
    }

    [Fact]
    public void Out_of_Time_without_creatures_stays_for_good_and_destroyed_first_phases_nothing_out()
    {
        var game = Start();
        var it = Play(game, "Out of Time", "{1}{W}{W}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Counters(game, it, "time")));
        Begin(game, Step.Main1);
        var foe = Foe(game);
        Tire(game, foe);
        var second = Play(game, "Out of Time", "{1}{W}{W}", settle: false);
        ResolveTop(game);
        Before(game, () => game.MoveToZone(second, Zone.Graveyard));
        Assert.Equal((false, false), (Out(game, foe), Tapped(game, foe)));
    }

    [Fact]
    public void Jon_Irenicus_gives_a_creature_away_that_must_attack_and_draws_when_it_does()
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Jon Irenicus, Shattered One", "{2}{U}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Go(game, Step.End);
        Assert.Equal((P1, 2, true, "3/3"), (Whose(game, mine), Counters(game, mine), Tapped(game, mine), PT(game, it)));
        Say(game, "", "");
        for (var i = 1; i < 3; i++)
        {
            Turn(game, P1, Step.Untap);
            Assert.Equal(("Mine", i), (Declare(game), Hand(game)));
            Turn(game, P0);
            Go(game, Step.End);
        }
        Turn(game, P1, Step.Untap);
        Declare(game, foe);
        Assert.Equal(3, Hand(game));
        Combat(game, Step.Main2, []);
        Put(game, "Village Rites", P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        var eater = Put(game, "Viscera Seer", P1);
        Say(game, "", "", P1);
        Assert.True(Offered(game, eater, "", "sacrifice", P1));
        Use(game, eater, "sacrifice", P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Theory]
    [InlineData("Ox:3", "yes", "Battlefield", "5/5 White Creature Giant", 1)]
    [InlineData("Ox:3", "no", "Graveyard", "5/5 Green Blue", 1)]
    [InlineData("Forest", "yes", "Hand", "4/4 White Creature Giant", 0)]
    public void Deepfathom_Echo_explores_and_then_may_be_another_creature_for_the_turn(string top, string copy, string where, string looks, int counters)
    {
        var game = Start();
        var giant = Mine(game, 4, 4, "Giant", "Giant", "{3}{W}");
        Count(game, giant, "+1/+1", 3);
        Foe(game);
        var it = Play(game, "Deepfathom Echo", "{2}{G}{U}");
        Assert.Equal("4/4 Blue Green Creature Merfolk Spirit", Looks(game, it));
        var card = Deck(game, top)[0];
        Say(game, "copy", copy);
        Say(game, "become", copy);
        Say(game, "graveyard", where == "Graveyard" ? "yes" : "no");
        Begin(game, Step.BeginCombat);
        Assert.Equal((where == "Battlefield" ? Zone.Library : Enum.Parse<Zone>(where), counters), (In(game, card), Counters(game, it)));
        Assert.Equal(looks == "5/5 Green Blue" ? "5/5 Blue Green Creature Merfolk Spirit" : looks, Looks(game, it));
        Turn(game, P1);
        Assert.Equal($"{4 + counters}/{4 + counters} Blue Green Creature Merfolk Spirit", Looks(game, it));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(counters, Counters(game, it));
    }

    static bool Goaded(Game game, ObjectId id) => Filters.Matches(game.State, new ObjectFilter(Qualifiers: [new Qualifier("Goaded", false, "PermanentDesignation")]), game.State.Object(id), P0, null);

    static bool Suspected(Game game, ObjectId id) => Filters.Matches(game.State, new ObjectFilter(Qualifiers: [new Qualifier("Suspected", false, "PermanentDesignation")]), game.State.Object(id), P0, null);

    [Fact]
    public void Hot_Pursuit_suspects_a_creature_and_goads_it_while_it_stays()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Hot Pursuit", "{1}{R}");
        Assert.Equal(("Foe,Other", "Menace", true, true), (Offer(game), Kw(game, foe), Suspected(game, foe), Goaded(game, foe)));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1, Step.Untap);
            Assert.Equal("Foe", Declare(game));
            Turn(game, P0);
            Begin(game, Step.BeginCombat);
            Assert.Equal(P1, Whose(game, foe));
        }
        Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal(("", "Menace", true, false), (Declare(game), Kw(game, foe), Suspected(game, foe), Goaded(game, foe)));
    }

    [Fact]
    public void Hot_Pursuit_gone_before_its_ability_resolves_only_suspects()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Hot Pursuit");
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((true, false), (Suspected(game, foe), Goaded(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Family_s_Favor_shields_an_attacker_that_spends_it_to_draw(bool blocked)
    {
        var game = Start(new Do("Mine"));
        Play(game, "Family's Favor", "{2}{G}");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 5, 5));
        Mine(game, name: "Home");
        Combat(game, Step.BeginCombat, [mine, other]);
        Combat(game, Step.DeclareAttackers, [mine, other]);
        Assert.Equal(("Mine,Other", 1, 0), (Offer(game), Counters(game, mine, "shield"), Counters(game, other, "shield")));
        Combat(game, Step.DeclareBlockers, [], blocked ? [(foe, mine)] : []);
        Strike(game);
        Assert.Equal((blocked ? 18 : 16, 0, blocked ? 0 : 1, Zone.Battlefield), (Life(game, P1), Counters(game, mine, "shield"), Hand(game), In(game, mine)));
        Count(game, mine, "shield", 1);
        Hit(game, mine, P1, 2);
        Assert.Equal((blocked ? 0 : 1) + 1, Hand(game));
        Turn(game, P0);
        Count(game, mine, "shield", 1);
        Hit(game, mine, P1, 2);
        Assert.Equal((blocked ? 0 : 1) + 1, Hand(game));
    }

    [Fact]
    public void Walk_In_Closet_plays_lands_from_your_graveyard()
    {
        var game = Start();
        var (one, two, theirs, ox) = (Grave(game, "Forest"), Grave(game, "Plains"), Grave(game, "Island", P1), Grave(game, Creature("Ox", cost: "{1}")));
        Assert.False(Playable(game, one));
        Play(game, "Walk-In Closet // Forgotten Cellar", "{2}{G}");
        Assert.Equal((true, true, false, false), (Playable(game, one), Playable(game, two), Playable(game, theirs), Playable(game, ox, "{1}")));
        Land(game, one);
        Assert.Equal((Zone.Battlefield, false), (In(game, one), Playable(game, two)));
        Dies(game, one);
        Assert.Equal(Zone.Graveyard, In(game, one));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Forgotten_Cellar_opens_the_graveyard_for_a_turn_and_then_exiles_all_that_would_go_there(bool cast)
    {
        var game = Start();
        var (ox, rune, land, theirs) = (Grave(game, Creature("Ox", cost: "{1}")), Grave(game, Trick("{1}", "Instant", "Rune")), Grave(game, "Forest"), Grave(game, Trick("{1}", "Instant", "Theirs"), P1));
        ObjectId room;
        if (cast) room = Half(game, Held(game, "Walk-In Closet // Forgotten Cellar"), "{3}{G}{G}", back: true);
        else { room = Play(game, "Walk-In Closet // Forgotten Cellar", "{2}{G}"); Assert.False(For(game, ox, "{1}")); Unlock(game, room, "{3}{G}{G}", true); }
        Assert.Equal((true, true, !cast, false), (For(game, ox, "{1}"), For(game, rune, "{1}"), Playable(game, land), For(game, theirs, "{1}")));
        As(game, ox, "{1}");
        As(game, rune, "{1}");
        var (foe, junk, milled) = (Foe(game), Junk(game), game.P0().Library[0]);
        Dies(game, ox);
        Dies(game, foe);
        game.Discard(P0, junk);
        game.MoveToZone(milled, Zone.Graveyard);
        Settle(game);
        Assert.Equal("Exile,Exile,Graveyard,Exile,Exile", Zones(game, ox, rune, foe, junk, milled));
        Turn(game, P0);
        var late = Grave(game, Creature("Late", cost: "{1}"));
        Assert.Equal((Zone.Graveyard, false), (In(game, late), For(game, late, "{1}")));
    }

    [Fact]
    public void Olinda_the_Oblivious_leaves_a_smell_that_outlasts_her()
    {
        var game = Start(new Do("Foe|Other"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Olinda the Oblivious", "{3}{B}");
        Assert.Equal(("1,0", "Foe,Other"), (Counted(game, "odor", foe, other), Offer(game)));
        Declare(game, it);
        Assert.Equal(("1,1", "Other"), (Counted(game, "odor", foe, other), Offers(game)[^1]));
        Dies(game, it);
        Count(game, mine, "odor", 1);
        Begin(game, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("20:16", Lives(game));
        Count(game, other, "odor", -1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("20:14", Lives(game));
        Count(game, other, "odor", 1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("20:12", Lives(game));
    }

    [Theory]
    [InlineData(3, 0, "1/1 Black Creature Army Goblin", "")]
    [InlineData(3, 1, "2/2 Black Creature Army Goblin", "")]
    [InlineData(4, 0, "", "")]
    public void Bolg_of_the_North_throws_a_creature_and_amasses_the_excess(int toughness, int hurt, string made, string none)
    {
        var game = Start(new Do("Ox|Foe"));
        var (ox, foe) = (Mine(game, 4, 1, "Ox"), Foe(game, 1, toughness));
        if (hurt > 0) Hit(game, foe, foe, hurt);
        var it = Play(game, "Bolg of the North", "{3}{B}{R}");
        Assert.Equal(("5/5 Black Red Creature Goblin Soldier", "Graveyard,Graveyard", made, "Foe"), (Looks(game, it), Zones(game, ox, foe), Made(game), Offer(game)));
        Assert.Equal(none, Made(game, P1));
    }

    [Fact]
    public void Bolg_of_the_North_need_not_sacrifice()
    {
        var game = Start(new Do(yes: false, few: true));
        var (ox, foe) = (Mine(game), Foe(game));
        Enter(game, "Bolg of the North");
        Assert.Equal(("Battlefield,Battlefield", ""), (Zones(game, ox, foe), Made(game)));
    }

    [Theory]
    [InlineData(0, "yes", 2, "20:20")]
    [InlineData(2, "yes", 2, "20:18")]
    [InlineData(2, "no", 2, "20:20")]
    public void Balin_Loremaster_trades_hands_and_burns_with_an_enduring_story(int relics, string yes, int hand, string lives)
    {
        var game = Start();
        for (var i = 0; i < relics; i++) Stone(game);
        var (one, two) = (Junk(game), Junk(game, name: "More"));
        Say(game, "", yes);
        var it = Play(game, "Balin, Loremaster", "{3}{R}{R}");
        Assert.Equal(("4/4 Red Creature Bard Dwarf", yes == "yes" ? "Graveyard,Graveyard" : "Hand,Hand", hand, lives), (Looks(game, it), Zones(game, one, two), Hand(game), Lives(game)));
    }

    [Fact]
    public void Balin_Loremaster_keeps_his_story_and_listens_for_dwarves_of_yours()
    {
        var game = Start();
        var (one, two) = (Stone(game), Stone(game));
        Enter(game, "Balin, Loremaster");
        Dies(game, one);
        Dies(game, two);
        Junk(game);
        Come(game, Body("Cub"));
        Come(game, Body("Foe", type: "Dwarf"), P1);
        Assert.Equal(("Junk", "20:20"), (HandOf(game), Lives(game)));
        Come(game, Body("Gimli", type: "Dwarf"));
        Assert.Equal(("Forest", "20:19"), (HandOf(game), Lives(game)));
        Junk(game);
        Come(game, Body("Gloin", type: "Dwarf"));
        Assert.Equal((2, "20:17"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Stubborn_Burrowfiend_grows_by_the_creatures_in_your_graveyard_the_first_time_it_is_saddled()
    {
        var game = Start(new Do("Rider"));
        var (rider, second) = (Mine(game, 2, 2, "Rider"), Mine(game, 2, 2, "Second"));
        var it = Play(game, "Stubborn Burrowfiend", "{1}{G}");
        Grave(game, Body("Old"));
        Grave(game, Body("Theirs"), P1);
        Deck(game, "Ox:1 Forest Elk:1 Yak:1 Cow:1");
        OnlyAsASorcery(game, it, "", "saddle");
        Pay(game, it, "", "saddle");
        Assert.Equal(("4/4", 3, true), (PT(game, it), Buried(game), Tapped(game, rider)));
        Say(game, "saddle", "Second");
        Pay(game, it, "", "saddle");
        Assert.Equal(("4/4", 3), (PT(game, it), Buried(game)));
        Turn(game, P0, Step.Untap);
        Assert.Equal("2/2", PT(game, it));
        Begin(game, Step.Main1);
        Pay(game, it, "", "saddle");
        Assert.Equal(("6/6", 5), (PT(game, it), Buried(game)));
    }

    [Fact]
    public void Gonti_pays_treasure_for_borrowed_spells_and_lends_the_top_card_to_whoever_hits_your_opponent()
    {
        var game = Start();
        var cards = Deck(game, "Ox:2 Plains Rune:1:Instant Deep:1", P1);
        var it = Play(game, "Gonti, Night Minister", "{2}{B}{B}");
        Spell(game, "{1}");
        Assert.Equal(("3/4 Black Creature Aetherborn Rogue", "", ""), (Looks(game, it), Made(game), Made(game, P1)));
        Hit(game, it, P1, 1, combat: false);
        Hit(game, Foe(game), P0, 1);
        Assert.Equal("", ExileOf(game, P1) + ExileOf(game));
        Fight(game, [it]);
        Assert.Equal(("Ox", true), (ExileOf(game, P1), game.State.Object(cards[0]).FaceDown));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal((true, false), (For(game, cards[0], "{G}{G}"), For(game, cards[0], "{2}", by: P1)));
        Dies(game, it);
        Turn(game, P0);
        Enter(game, "Gonti, Night Minister");
        As(game, cards[0], "{2}");
        Assert.Equal((P0, "Colorless Artifact Treasure", ""), (Whose(game, cards[0]), Made(game), Made(game, P1)));
        var mine = Mine(game);
        Hit(game, mine, P1, 1);
        Land(game, cards[1]);
        Assert.Equal((P0, "Colorless Artifact Treasure"), (Whose(game, cards[1]), Made(game)));
    }

    [Fact]
    public void Gonti_pays_the_opponent_too_for_a_spell_of_yours()
    {
        var game = Start();
        Enter(game, "Gonti, Night Minister");
        var card = Deck(game, "Ox:1")[0];
        Enter(game, "Evelyn, the Covetous", P1);
        Turn(game, P1);
        As(game, card, "{1}", by: P1);
        Assert.Equal(("", "Colorless Artifact Treasure"), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Throne_of_the_Grim_Captain_mills_and_takes_four_kinds_of_sailors()
    {
        var game = Start(new Do("Dino|Fish|Pir|Vamp|Any"));
        var it = Play(game, "Throne of the Grim Captain // The Grim Captain", "{2}");
        Deck(game, "Ox:1 Elk:1 Yak:1");
        Pay(game, it, "{T}");
        Assert.Equal("Elk,Ox", GraveOf(game));
        var (dino, any) = (Mine(game, type: "Dinosaur", name: "Dino"), Mine(game, type: "Dinosaur Merfolk Pirate Vampire", name: "Any"));
        var fish = Grave(game, Body("Fish", type: "Merfolk"));
        Assert.False(Offered(game, it, "{4}", "craft"));
        var pirate = Mine(game, 4, 4, type: "Pirate", name: "Pir");
        Grave(game, Body("Theirs", type: "Vampire"), P1);
        Dies(game, any);
        game.MoveToZone(any, Zone.Hand);
        Assert.False(Offered(game, it, "{4}", "craft"));
        var vampire = Grave(game, Body("Vamp", type: "Vampire"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}", "craft");
        Assert.Equal(("Exile,Exile,Exile,Exile", "7/7 Black Creature Pirate Skeleton Spirit"), (Zones(game, dino, fish, pirate, vampire), Looks(game, it)));
        Assert.Equal("Trample,Hexproof,Menace,Lifelink", All(game, it, "Trample", "Hexproof", "Menace", "Lifelink"));
        var (foe, stone, land) = (Foe(game), Stone(game, P1), Put(game, "Plains", P1));
        Say(game, "", "Stone", P1);
        Say(game, "", "Pir");
        Put(game, Body("Stray"), P0, Zone.Exile);
        Turn(game, P0);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("Foe,Stone", "Battlefield,Graveyard,Battlefield", "Dino,Fish,Pir,Vamp"), (Offer(game, "", P1), Zones(game, foe, stone, land), Offer(game)));
        Assert.Equal((Zone.Battlefield, true, true, P0), (In(game, pirate), Tapped(game, pirate), game.State.Object(pirate).Attacking, Whose(game, pirate)));
        Combat(game, Step.DeclareBlockers, []);
        Strike(game);
        Assert.Equal("27:9", Lives(game));
    }

    [Fact]
    public void Aurora_Shifter_stores_energy_and_spends_it_to_be_another_creature()
    {
        var game = Start(new Do("Giant"));
        var giant = Mine(game, 4, 4, "Giant", "Giant", "{3}{W}");
        Foe(game);
        var it = Play(game, "Aurora Shifter", "{1}{U}");
        Begin(game, Step.BeginCombat);
        Assert.Equal("1/3 Blue Creature Shapeshifter", Looks(game, it));
        Fight(game, [it]);
        Assert.Equal(1, Energy(game));
        Hit(game, it, P1, 2);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((3, "1/3 Blue Creature Shapeshifter"), (Energy(game), Looks(game, it)));
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, "4/4 White Creature Giant", "Giant"), (Energy(game), Looks(game, it), Offer(game)));
        Hit(game, it, P1, 4);
        Assert.Equal(5, Energy(game));
        Hit(game, giant, P1, 4);
        Assert.Equal(5, Energy(game));
        Turn(game, P0);
        Mine(game, 7, 7, "Titan", "Giant", "{R}");
        Say(game, "Choose a target", "Titan");
        Begin(game, Step.BeginCombat);
        Assert.Equal((3, "7/7 Red Creature Giant"), (Energy(game), Looks(game, it)));
        Say(game, "", "no");
        Begin(game, Step.BeginCombat);
        Assert.Equal(3, Energy(game));
    }

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    [Theory]
    [InlineData("Charm", "5/5 White Artifact Creature Enchantment", "yes")]
    [InlineData("Ox", "5/5 Green Artifact Creature Bear", "yes")]
    [InlineData("Ox", "", "no")]
    public void Saheeli_copies_a_permanent_as_a_five_five_artifact_for_a_turn(string aim, string made, string yes)
    {
        var game = Start(new Do(aim));
        Charm(game);
        Mine(game, name: "Ox");
        Foe(game);
        var it = Play(game, "Saheeli, Radiant Creator", "{1}{G}{U}{R}");
        Spell(game, "{1}");
        As(game, Thing("Flashy", "{1}", "Artifact") with { Keywords = ["Flash"] }, "{1}", by: P1);
        Assert.Equal((("4/4 Blue Red Green Creature Artificer Human"), 0), (Looks(game, it), Energy(game)));
        Spell(game, "{2}", "Artifact");
        As(game, Creature("Smith", type: "Artificer", cost: "{1}"), "{1}");
        Begin(game, Step.BeginCombat);
        Assert.Equal((2, ""), (Energy(game), Made(game)));
        Begin(game, Step.Main1);
        Begin(game, Step.Main1);
        As(game, Golem() with { Subtypes = ["Artificer"] }, "{2}");
        Assert.Equal(3, Energy(game));
        Say(game, "You may", yes);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(3, Energy(game));
        Begin(game, Step.BeginCombat);
        Assert.Equal((yes == "yes" ? 0 : 3, made), (Energy(game), Made(game)));
        if (made == "") return;
        Assert.DoesNotContain("Foe", Offer(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Haste"));
        Go(game, Step.End);
        Assert.Equal("", Made(game));
    }

    [Theory]
    [InlineData(3, 18, Zone.Exile, "5/3")]
    [InlineData(2, 20, Zone.Graveyard, "3/3")]
    public void Ogre_Battlecaster_recasts_an_old_spell_for_two_red_more(int lands, int life, Zone where, string size)
    {
        var game = Start(new Do("Volcanic Hammer|P1"));
        var it = Play(game, "Ogre Battlecaster", "{2}{R}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        var (shock, other) = (Grave(game, "Volcanic Hammer"), Grave(game, Body("Ox")));
        Grave(game, "Shock", P1);
        for (var i = 0; i < lands + 1; i++) Put(game, "Mountain");
        Pool(game, "");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("Volcanic Hammer", life == 18 ? 17 : 20, where, size), (Offers(game)[0], Life(game, P1), In(game, shock), PT(game, it)));
        Assert.Equal((Zone.Graveyard, life == 18 ? 4 : 0), (In(game, other), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped)));
        Turn(game, P0);
        Assert.Equal(("3/3", false), (PT(game, it), For(game, shock, "{4}{R}{R}{R}")));
    }

    [Theory]
    [InlineData(2, "yes", "Dear,Small", Zone.Battlefield)]
    [InlineData(1, "yes", "Small", Zone.Graveyard)]
    [InlineData(2, "no", null, Zone.Graveyard)]
    public void Ratchet_Field_Medic_converts_for_life_and_mends_an_artifact_as_dear_as_the_life_gained(int second, string yes, string offered, Zone where)
    {
        var game = Start(new Do("Dear"));
        var it = Play(game, "Ratchet, Field Medic // Ratchet, Rescue Racer", "{2}{W}");
        Assert.Equal(("2/4 White Artifact Creature Robot", true), (Looks(game, it), Has(game, it, "Lifelink")));
        var dear = Grave(game, Thing("Dear", "{4}", "Artifact"));
        Grave(game, Thing("Small", "{1}", "Artifact"));
        Grave(game, Thing("Huge", "{7}", "Artifact"));
        Grave(game, Thing("Charm", "{1}", "Enchantment"));
        Say(game, "", "no");
        Gain(game, 2);
        Gain(game, 3, P1);
        Assert.Equal("2/4 White Artifact Creature Robot", Looks(game, it));
        Say(game, "", yes);
        Gain(game, second);
        Assert.Equal((offered, where), (Offers(game).LastOrDefault(), In(game, dear)));
        Assert.Equal(yes == "yes" ? "1/4 White Artifact Creature Vehicle" : "2/4 White Artifact Creature Robot", Looks(game, it));
        if (where == Zone.Battlefield) Assert.True(Tapped(game, dear));
    }

    [Fact]
    public void Ratchet_Rescue_Racer_converts_once_a_turn_when_a_nontoken_artifact_of_yours_is_lost()
    {
        var game = Start(new Do(yes: false));
        var it = Way(game, "Ratchet, Field Medic // Ratchet, Rescue Racer", "{1}{W}", "converted");
        Assert.Equal(("1/4 White Artifact Creature Vehicle", true), (Looks(game, it), Has(game, it, "Lifelink")));
        Turn(game, P1);
        Assert.Equal("White Artifact Vehicle", Looks(game, it));
        var (one, two) = (Stone(game), Stone(game));
        Dies(game, Put(game, Thing("Tok", "", "Artifact") with { IsToken = true }, P0));
        Dies(game, Stone(game, P1));
        Dies(game, Charm(game));
        Assert.Equal("White Artifact Vehicle", Looks(game, it));
        game.MoveToZone(one, Zone.Graveyard);
        game.MoveToZone(two, Zone.Graveyard);
        Settle(game);
        Assert.Equal("2/4 White Artifact Creature Robot", Looks(game, it));
        Say(game, "", "yes");
        Gain(game, 1);
        Assert.Equal("White Artifact Vehicle", Looks(game, it));
        Dies(game, Stone(game));
        Assert.Equal("White Artifact Vehicle", Looks(game, it));
        Turn(game, P1);
        Dies(game, Stone(game));
        Assert.Equal("2/4 White Artifact Creature Robot", Looks(game, it));
    }

    [Fact]
    public void Meat_Locker_freezes_a_creature_and_Drowned_Diner_draws_three_for_one()
    {
        var game = Start(new Do("Foe|Junk"));
        var (foe, mine) = (Foe(game), Mine(game));
        var room = Play(game, "Meat Locker // Drowned Diner", "{2}{U}");
        Assert.Equal((true, 2, false, "Foe,Mine", 0), (Tapped(game, foe), Counters(game, foe, "stun"), Tapped(game, mine), Offer(game), Hand(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 1), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P0);
        var junk = Junk(game);
        Unlock(game, room, "{3}{U}{U}", true);
        Assert.Equal((3, Zone.Graveyard, 1), (Hand(game), In(game, junk), Counters(game, foe, "stun")));
    }

    [Fact]
    public void Drowned_Diner_may_be_cast_first_and_Meat_Locker_need_not_freeze()
    {
        var game = Start(new Do("Junk"));
        var (foe, junk) = (Foe(game), Junk(game));
        var room = Half(game, Held(game, "Meat Locker // Drowned Diner"), "{3}{U}{U}", back: true);
        Assert.Equal((3, Zone.Graveyard, false), (Hand(game), In(game, junk), Tapped(game, foe)));
        Say(game, "target", "");
        Unlock(game, room, "{2}{U}", false);
        Assert.Equal((false, 3), (Tapped(game, foe), Hand(game)));
    }

    [Fact]
    public void Grolnok_the_Omnivore_and_Evelyn_leave_no_counter_on_the_land_played()
    {
        var game = Start();
        var it = Enter(game, "Grolnok, the Omnivore");
        var land = Deck(game, "Forest")[0];
        Declare(game, it);
        Assert.Equal((Zone.Exile, 1), (In(game, land), Counters(game, land, "croak")));
        Strike(game);
        Begin(game, Step.Main2);
        Land(game, land);
        Assert.Equal((Zone.Battlefield, 0), (In(game, land), Counters(game, land, "croak")));
        Turn(game, P0);
        var other = Deck(game, "Forest")[0];
        Enter(game, "Evelyn, the Covetous");
        Assert.Equal(1, Counters(game, other, "collection"));
        Land(game, other);
        Assert.Equal((Zone.Battlefield, 0), (In(game, other), Counters(game, other, "collection")));
    }

    [Fact]
    public void Victor_Mancha_lost_and_won_back_lends_nothing_any_more()
    {
        var game = Start(new Do("Rune"));
        var card = Grave(game, Thing("Rune", "{1}", "Instant"));
        var it = Enter(game, "Victor Mancha, Runaway");
        Assert.Equal((Zone.Exile, true), (In(game, card), For(game, card, "{1}")));
        Give(game, it, P1);
        Settle(game);
        Assert.Equal((false, false), (For(game, card, "{1}"), For(game, card, "{1}", by: P1)));
        Give(game, it, P0);
        Settle(game);
        Assert.False(For(game, card, "{1}"));
    }

    [Fact]
    public void Wolfbitten_Captive_turned_and_turned_back_has_used_its_ability_this_turn()
    {
        var game = Start();
        var it = Enter(game, "Wolfbitten Captive // Krallenhorde Killer");
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == it);
        }
        Assert.True(Open("{1}{G}"));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it), P0);
        Settle(game);
        Assert.Equal(("3/3", false), (PT(game, it), Open("{1}{G}")));
        game.Transform(it);
        Assert.True(Open("{3}{G}"));
        game.Transform(it);
        Assert.False(Open("{1}{G}"));
        game.Transform(it);
        Assert.True(Open("{3}{G}"));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == it), P0);
        Settle(game);
        game.Transform(it);
        game.Transform(it);
        Assert.False(Open("{3}{G}"));
        Turn(game, P1);
        Assert.True(Open("{3}{G}"));
    }

    [Fact]
    public void Skullbriar_keeps_its_counters_from_the_graveyard_to_the_battlefield()
    {
        var game = Start();
        var it = Enter(game, "Skullbriar, the Walking Grave");
        Count(game, it, "+1/+1", 2);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), Counters(game, it, "+1/+1")));
        game.MoveToZone(it, Zone.Battlefield, P0);
        Assert.Equal((Zone.Battlefield, "3/3"), (In(game, it), PT(game, it)));
    }
}
