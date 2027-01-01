using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 138: cards with an ability that no other card has.</summary>
public sealed class Parcel138Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number, "#1" for the second option); keeps what was asked.</summary>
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
                        case ChooseOne when pick.StartsWith('#'): return DecisionResponse.Choose(int.Parse(pick[1..]));
                        case ChooseOne { AnyName: not null } name when !name.Options.Contains(pick): return new DecisionResponse(Text: pick);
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

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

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

    /// <summary>Whether a player may look at a card.</summary>
    static bool Sees(Game game, ObjectId card, PlayerId? who = null) => game.State.Object(card).IsKnownTo(who ?? P0);

    [Theory]
    [InlineData("Charm|Stone", "Charm,Stone", "Big,Forest,Gem,Ox,Rune")]
    [InlineData("", "", "Big,Charm,Forest,Gem,Ox,Rune,Stone")]
    public void United_Battlefront_puts_down_up_to_two_cheap_permanents_of_the_top_seven(string picks, string board, string bottom)
    {
        var game = Start();
        Say(game, "", picks);
        Deck(game, "Charm:2:Enchantment Stone:3:Artifact Ox:2 Rune:1:Instant Forest Big:4:Artifact Gem:1:Artifact Deep:1:Artifact");
        Play(game, "United Battlefront", "{3}{W}");
        Assert.Equal(("Charm,Gem,Stone", board, "Deep", bottom), (Offer(game), Board(game), Topmost(game), Bottoms(game, bottom.Split(',').Length)));
        Assert.Equal("United Battlefront", GraveOf(game));
    }

    [Theory]
    [InlineData("A|B", "#0", "A,B", "C,D")]
    [InlineData("A|B", "#1", "C,D", "A,B")]
    [InlineData("A|B|C|D", "#1", "", "A,B,C,D")]
    public void Riddles_in_the_Dark_has_the_opponent_choose_which_pile_you_get(string down, string pile, string hand, string grave)
    {
        var game = Start();
        Deck(game, "A:1 B:1 C:1 D:1 E:1");
        Say(game, "piles", down);
        Say(game, "Choose a pile", pile, P1);
        Play(game, "Riddles in the Dark", "{2}{U}");
        Assert.Equal((hand, grave + ",Riddles in the Dark", "E"), (HandOf(game), GraveOf(game), Topmost(game)));
        var seen = Of(game, P1).Asked.OfType<ChooseOne>().Single().Options;
        Assert.DoesNotContain("A", seen[0].Split(',', ' ', ':', '(', ')'));
        if (down == "A|B") Assert.Contains("C, D", seen[1]);
        Assert.DoesNotContain(Of(game).Asked, x => x.Prompt == "Choose a pile");
    }

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(false, true, 2)]
    [InlineData(true, false, 0)]
    public void Faerie_Slumber_Party_returns_every_creature_and_makes_faeries_for_an_opponent_who_lost_one(bool mine, bool theirs, int faeries)
    {
        var game = Start();
        var stone = Stone(game, P1);
        if (mine) Mine(game);
        if (theirs) Foe(game);
        if (theirs) Foe(game, name: "Other");
        Play(game, "Faerie Slumber Party", "{4}{U}{U}");
        Assert.Equal((mine ? "Mine" : "", theirs ? "Foe,Other" : "", Zone.Battlefield), (HandOf(game), HandOf(game, P1), In(game, stone)));
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 Blue Creature Faerie", faeries)), ""), (Made(game), Made(game, P1)));
        if (faeries == 0) return;
        var (one, two) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Assert.True(Has(game, one, "Flying"));
        var (walker, flyer) = (Foe(game), Foe(game, name: "Flyer", keywords: "Flying"));
        Turn(game, P1);
        Declare(game, walker, flyer);
        Blocks(game, (one, walker), (two, flyer));
        Assert.Equal((null, flyer), (game.State.Object(one).Blocking, game.State.Object(two).Blocking));
    }

    [Theory]
    [InlineData("", "20:15", "Epic Experiment,Lava Axe,Lava Spike,Ox,Shock")]
    [InlineData("Cast Lava Spike", "20:18", "Epic Experiment,Lava Axe,Lava Spike,Ox,Shock")]
    [InlineData("You may cast", "20:20", "Epic Experiment,Lava Axe,Lava Spike,Ox,Shock")]
    public void Epic_Experiment_casts_cheap_instants_and_sorceries_of_the_top_x_free_and_buries_the_rest(string not, string lives, string grave)
    {
        var game = Start(new Do("P1"));
        Say(game, "Choose X", "4");
        if (not != "") Say(game, not, "no");
        Deck(game, "Ox:1 Deep:1");
        foreach (var card in new[] { "Shock", "Lava Spike", "Lava Axe" }) Top(game, card);
        As(game, "Epic Experiment", "{4}{U}{R}");
        Assert.Equal((lives, grave, "Deep", ""), (Lives(game), GraveOf(game), Topmost(game), ExileOf(game)));
    }

    [Fact]
    public void Epic_Experiment_leaves_what_costs_more_than_x()
    {
        var game = Start(new Do("P1"));
        Say(game, "Choose X", "1");
        Top(game, Creature("Deep"));
        Top(game, "Lightning Helix");
        As(game, "Epic Experiment", "{1}{U}{R}");
        Assert.Equal(("20:20", "Epic Experiment,Lightning Helix", "Deep"), (Lives(game), GraveOf(game), Topmost(game)));
    }

    [Theory]
    [InlineData("Forest Ox:1 Plains Rune:1:Instant Island Charm:2:Enchantment Deep:1", "Charm,Ox,Rune", "Deep,Forest,Island,Plains")]
    [InlineData("Forest Ox:1 Plains Rune:1:Instant", "Ox,Rune", "Forest,Plains")]
    public void Fathom_Trawl_finds_three_nonland_cards(string cards, string hand, string library)
    {
        var game = Start();
        Only(game, cards);
        Play(game, "Fathom Trawl", "{3}{U}{U}");
        Assert.Equal((hand, library), (HandOf(game), Bottoms(game, 9)));
        if (library.StartsWith("Deep")) Assert.Equal("Deep", Topmost(game));
    }

    [Theory]
    [InlineData("yes", "Ox", "Rune")]
    [InlineData("no", "", "Ox,Rune")]
    public void Monster_Manual_puts_a_creature_card_from_the_hand_onto_the_battlefield(string may, string creature, string hand)
    {
        var game = Start();
        var it = Play(game, "Monster Manual // Zoological Study", "{3}{G}");
        Assert.Equal("Green Artifact Book", Looks(game, it));
        Held(game, Creature("Ox", 5, 5));
        Held(game, Trick(name: "Rune"));
        if (may == "no") Say(game, "", "");
        if (may == "no") Say(game, "may", "no");
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal((creature, hand), (Board(game).Replace("Monster Manual // Zoological Study", "").Trim(','), HandOf(game)));
    }

    [Fact]
    public void Zoological_Study_mills_five_and_returns_a_creature_milled_this_way()
    {
        var game = Start(new Do("Elk"));
        Grave(game, Creature("Old"));
        Deck(game, "Ox:1 Rune:1:Instant Forest Elk:2 Charm:1:Enchantment Deep:1");
        var it = Back(game, "Monster Manual // Zoological Study", "{2}{G}");
        Assert.Equal(("Elk,Ox", "Elk", "Charm,Forest,Old,Ox,Rune", "Deep", Zone.Exile), (Offer(game), HandOf(game), GraveOf(game), Topmost(game), In(game, it)));
        As(game, it, "{3}{G}");
        Assert.Equal("Green Artifact Book", Looks(game, it));
    }

    [Fact]
    public void Necromantic_Selection_destroys_all_and_raises_one_of_them_as_your_black_zombie()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, hard) = (Mine(game), Foe(game, 3, 3), Foe(game, name: "Hard", keywords: "Indestructible"));
        Grave(game, Creature("Old"));
        Token(game, P1);
        var it = Play(game, "Necromantic Selection", "{4}{B}{B}{B}");
        Assert.Equal(("Foe,Mine", "Battlefield,Battlefield,Graveyard,Exile", "3/3 Black Green Creature Bear Zombie", P0), (Offer(game), Zones(game, foe, hard, mine, it), Looks(game, foe), Whose(game, foe)));
        Assert.Empty(Tokens(game, P1));
        Turn(game, P1);
        Assert.Equal("3/3 Black Green Creature Bear Zombie", Looks(game, foe));
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Exile")]
    public void Allure_of_the_Unknown_gives_the_opponent_a_nonland_card_to_cast_free_and_you_the_rest(bool casts, string zone)
    {
        var game = Start();
        var ox = Deck(game, "Forest Ox:3 Rune:1:Instant Plains Island Elk:2 Deep:1")[1];
        Say(game, "", "Ox", P1);
        if (!casts) Say(game, "cast", "no", P1);
        Play(game, "Allure of the Unknown", "{3}{B}{R}");
        Assert.Equal(("Elk,Ox,Rune", "Elk,Forest,Island,Plains,Rune", "Deep", zone), (Of(game, P1).Offers[0].Names, HandOf(game), Topmost(game), Zones(game, ox)));
        if (casts) Assert.Equal(P1, Whose(game, ox));
        else Assert.False(Playable(game, ox, "{3}", P1));
    }

    [Fact]
    public void Allure_of_the_Unknown_gives_you_six_lands()
    {
        var game = Start();
        Deck(game, "Forest Forest Island Plains Island Swamp Deep:1");
        Play(game, "Allure of the Unknown", "{3}{B}{R}");
        Assert.Equal(("Forest,Forest,Island,Island,Plains,Swamp", ""), (HandOf(game), ExileOf(game)));
    }

    [Theory]
    [InlineData("Elk", "Elk", "Forest,Ox,Rune", 17, 1)]
    [InlineData("Shock", "", "Deep,Elk,Forest,Ox,Rune", 15, 0)]
    public void Spoils_of_the_Vault_digs_for_the_named_card_at_a_life_each(string name, string hand, string exiled, int life, int left)
    {
        var game = Start();
        game.CardNamed = x => game.State.All.FirstOrDefault(y => y.Card.Name == x)?.Card ?? Named(x);
        Only(game, "Ox:1 Forest Rune:1:Instant Elk:2 Deep:1");
        Say(game, "name", name);
        Play(game, "Spoils of the Vault", "{B}");
        Assert.Equal((hand, exiled, life, left), (HandOf(game), ExileOf(game), Life(game), Library(game)));
    }

    [Fact]
    public void Grenzos_Rebuttal_makes_an_ogre_and_each_player_chooses_what_the_other_loses()
    {
        var game = Start();
        foreach (var (who, one) in new[] { (P0, "Mine"), (P1, "Foe") })
        {
            Put(game, Creature(one), who);
            foreach (var land in new[] { "Forest", "Swamp" }) Tire(game, Put(game, land, who));
            foreach (var stone in new[] { "Gem", "Rock" }) Stone(game, who, stone);
            Charm(game, who);
        }
        Foe(game, name: "Big");
        Say(game, "", "Big|Rock|Swamp");
        Say(game, "", "Ogre|Gem|Forest", P1);
        Play(game, "Grenzo's Rebuttal", "{4}{R}{R}");
        Assert.Equal(("Charm,Mine,Rock,Swamp", "Charm,Foe,Forest,Gem"), (Board(game), Board(game, P1)));
        Assert.Equal(["Big,Foe", "Forest,Swamp", "Gem,Rock"], Of(game).Offers.Select(x => x.Names).Order());
        Assert.Equal(["Forest,Swamp", "Gem,Rock", "Mine,Ogre"], Of(game, P1).Offers.Select(x => x.Names).Order());
    }

    [Fact]
    public void Grenzos_Rebuttal_leaves_you_a_red_ogre_where_another_creature_was_chosen()
    {
        var game = Start();
        Mine(game);
        Say(game, "", "Mine", P1);
        Play(game, "Grenzo's Rebuttal", "{4}{R}{R}");
        Assert.Equal(("4/4 Red Creature Ogre", "Ogre"), (Made(game), Board(game)));
    }

    [Theory]
    [InlineData("Mine", "Even", "Mine", "Even", "Even,Foe")]
    [InlineData("Small", "", "Small", "", "")]
    public void Sculpted_Sunburst_spares_your_choice_and_one_of_theirs_no_stronger(string chosen, string theirs, string left, string leftTheirs, string offered)
    {
        var game = Start();
        foreach (var (name, power) in new[] { ("Mine", 3), ("Small", 1), ("Large", 6) }) Mine(game, power, 6, name);
        foreach (var (name, power) in new[] { ("Foe", 2), ("Even", 3), ("Big", 4) }) Foe(game, power, 6, name);
        Say(game, "", chosen);
        Say(game, "", theirs, P1);
        Play(game, "Sculpted Sunburst", "{3}{W}{W}");
        Assert.Equal((left, leftTheirs, offered), (Board(game), Board(game, P1), Offer(game, who: P1) ?? ""));
        Assert.Equal("Large,Mine,Small", Offer(game));
        Assert.Equal(chosen == "Mine" ? "Big,Foe" : "Big,Even,Foe", ExileOf(game, P1));
    }

    [Fact]
    public void Sculpted_Sunburst_exiles_nothing_when_you_have_no_creature()
    {
        var game = Start();
        Foe(game);
        Foe(game, name: "Big");
        Play(game, "Sculpted Sunburst", "{3}{W}{W}");
        Assert.Equal("Big,Foe", Board(game, P1));
    }

    [Theory]
    [InlineData("left", true, "Big,Mine", "Foe,Two")]
    [InlineData("right", true, "Big,Mine", "Foe,Two")]
    [InlineData("left", false, "Mine", "Two")]
    public void Order_of_Succession_trades_the_creatures_each_player_chose(string way, bool theyHave, string mine, string theirs)
    {
        var game = Start();
        Mine(game);
        Mine(game, name: "Two");
        foreach (var name in theyHave ? new[] { "Foe", "Big" } : []) Foe(game, name: name);
        Say(game, "", "Big");
        Say(game, "left or right", way);
        Say(game, "", "Two", P1);
        Play(game, "Order of Succession", "{3}{U}");
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
        Turn(game, P1);
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
    }

    [Fact]
    public void Balancing_Act_levels_permanents_and_hands_with_whoever_has_the_fewest()
    {
        var game = Start();
        foreach (var name in new[] { "Mine", "Two", "Three" }) Mine(game, name: name);
        Stone(game);
        Foe(game);
        Put(game, "Plains", P1);
        Junk(game, name: "A");
        foreach (var name in new[] { "C", "D", "E" }) Junk(game, P1, name);
        Say(game, "", "Mine|Stone");
        Say(game, "", "D", P1);
        Play(game, "Balancing Act", "{2}{W}{W}");
        Assert.Equal(("Foe,Plains", 2, "A", 1), (Board(game, P1), game.State.Battlefield.Count(x => x.Controller == P0), HandOf(game), Hand(game, P1)));
        Assert.Contains(Board(game), new[] { "Mine,Stone", "Three,Two" });
        Assert.Contains(HandOf(game, P1), new[] { "D" });
    }

    [Theory]
    [InlineData("Mine|Two", "Big|Foe", "Big,Foe,Three", "Mine,Two")]
    [InlineData("Two", "Big", "Big,Mine,Three", "Foe,Two")]
    [InlineData("", "", "Mine,Three,Two", "Big,Foe")]
    public void Cultural_Exchange_swaps_as_many_creatures_of_each_of_two_players_as_you_choose(string first, string second, string mine, string theirs)
    {
        var game = Start(new Do("P0|P1"));
        foreach (var name in new[] { "Mine", "Two", "Three" }) Mine(game, name: name);
        Foe(game);
        Foe(game, name: "Big");
        var it = Held(game, "Cultural Exchange");
        As(game, it, "{4}{U}{U}", settle: false);
        Say(game, "", first + "|" + second);
        Settle(game);
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
        Turn(game, P1);
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData(2, "Charm,Forest,Ox", "Forest,Spike")]
    [InlineData(3, "Charm,Foe,Forest,Stone", "Elk,Forest,Rune,Spike")]
    [InlineData(0, "Charm,Foe,Forest,Ox,Stone", "Elk,Forest,Rune,Spike")]
    public void Void_destroys_artifacts_and_creatures_of_the_chosen_mana_value_and_strips_the_hand_of_it(int number, string board, string hand)
    {
        var game = Start(new Do("P1", number: number));
        var mine = Mine(game);
        Foe(game);
        Stone(game, P1);
        Charm(game, P1);
        Put(game, "Forest", P1);
        Foe(game, name: "Ox", cost: "{3}");
        if (number == 0) Token(game, P1);
        foreach (var card in new[] { Creature("Elk"), Trick("{2}", name: "Rune"), Trick("{1}", name: "Spike"), Named("Forest") }) Held(game, card, P1);
        Junk(game);
        Play(game, "Void", "{3}{B}{R}");
        Assert.Equal((board, hand, number == 2, 1), (Board(game, P1), HandOf(game, P1), In(game, mine) == Zone.Graveyard, Hand(game)));
    }

    [Fact]
    public void Call_for_Aid_lends_you_their_creatures_that_neither_attack_them_nor_are_sacrificed()
    {
        var game = Start(new Do("Foe"));
        var (seer, stone) = (Put(game, "Viscera Seer"), Stone(game, P1));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Tire(game, foe);
        Play(game, "Call for Aid", "{4}{R}");
        Assert.Equal((P0, P0, P1, "UU"), (Whose(game, foe), Whose(game, other), Whose(game, stone), Turned(game, foe, other)));
        Assert.Equal((true, true, false), (Has(game, foe, "Haste"), Has(game, other, "Haste"), Has(game, seer, "Haste")));
        Assert.Equal("", Declare(game, foe, other, seer));
        Go(game, Step.Main2);
        Use(game, seer);
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, foe, other, seer));
        var next = Put(game, "Viscera Seer");
        Turn(game, P1);
        Assert.Equal((P1, P1), (Whose(game, foe), Whose(game, other)));
        Turn(game, P0);
        Assert.Equal("Viscera Seer", Declare(game, next));
    }

    [Theory]
    [InlineData(true, false, "top", "20:18")]
    [InlineData(false, false, "bottom", "20:20")]
    [InlineData(true, true, "top", "20:18")]
    public void Clash_of_Elements_lets_the_owner_take_two_damage_for_the_top_of_the_library(bool top, bool stolen, string where, string lives)
    {
        var game = Start(new Do("Foe"), new Do(yes: top));
        var foe = Foe(game);
        if (stolen) Give(game, foe, P0);
        Put(game, "Plains", P1);
        Play(game, "Clash of Elements", "{1}{U}{R}");
        Assert.Equal(("Foe", lives, Zone.Library), (Offer(game) ?? "Foe", Lives(game), In(game, foe)));
        Assert.Equal(foe, where == "top" ? game.State.Player(P1).Library[0] : game.State.Player(P1).Library[^1]);
    }

    [Theory]
    [InlineData(7, 4)]
    [InlineData(5, 4)]
    [InlineData(4, 4)]
    [InlineData(2, 2)]
    public void Isildurs_Fateful_Strike_destroys_and_leaves_its_controller_four_cards(int cards, int left)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        for (var i = 0; i < cards; i++) Junk(game, P1, "J" + i);
        for (var i = 0; i < 6; i++) Junk(game);
        var it = Held(game, "Isildur's Fateful Strike");
        Assert.False(For(game, it, "{2}{B}{B}"));
        Put(game, Legend("King", "{1}"), P0);
        Say(game, "", "J1|J0|J2", P1);
        As(game, it, "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, left, cards - left, 6), (In(game, foe), Hand(game, P1), game.State.Player(P1).Exile.Count, Hand(game)));
        if (cards == 7) Assert.Equal("J0,J1,J2", ExileOf(game, P1));
    }

    [Theory]
    [InlineData(false, "3/3", 3, Zone.Graveyard, Zone.Battlefield)]
    [InlineData(true, "5/5", 5, Zone.Battlefield, Zone.Graveyard)]
    public void Savage_Punch_makes_yours_fight_and_bigger_first_beside_a_creature_of_power_four(bool big, string size, int damage, Zone mine, Zone foe)
    {
        var game = Start(new Do("Mine|Foe"));
        var (one, two) = (Mine(game, 3, 3), Foe(game, 4, 5));
        if (big) Mine(game, 4, 4, "Big");
        Play(game, "Savage Punch", "{1}{G}");
        Assert.Equal((mine, foe, damage), (In(game, one), In(game, two), game.Log.OfType<DamageDealt>().Single(x => x.Target.Object == two).Amount));
        if (big) Assert.Equal((size, 4), (PT(game, one), Damage(game, one)));
        Turn(game, P1);
        if (big) Assert.Equal("3/3", PT(game, one));
    }

    [Theory]
    [InlineData(2, "Lava Spike", 0, "20:17")]
    [InlineData(1, "Lava Spike", 0, "20:20")]
    [InlineData(2, "Exquisite Firecraft", 2, "16:20")]
    public void Psychic_Rebuttal_counters_and_with_two_spells_in_the_graveyard_sends_a_copy_back(int buried, string spell, int theirs, string lives)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        for (var i = 0; i < buried; i++) Grave(game, Trick());
        for (var i = 0; i < theirs; i++) Grave(game, Trick(), P1);
        Turn(game, P1);
        Cast(game, spell, P1, settle: false);
        Play(game, "Psychic Rebuttal", "{1}{U}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Psychic_Rebuttal_cannot_counter_what_does_not_target_you()
    {
        var game = Start(null, new Do("Mine"));
        Mine(game);
        Turn(game, P1);
        Cast(game, "Shock", P1, settle: false);
        Assert.False(For(game, Held(game, "Psychic Rebuttal"), "{1}{U}"));
        Settle(game);
        Cast(game, Trick(), P1, settle: false);
        Assert.False(For(game, Held(game, "Psychic Rebuttal"), "{1}{U}"));
    }

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    static int Poison(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Poison;

    [Theory]
    [InlineData("{2}{U}", "2/2", "1/2")]
    [InlineData("{2}{R}", "3/2", "2/2")]
    [InlineData("{1}{U}{R}", "3/2", "1/2")]
    public void Unnerving_Assault_does_what_the_mana_spent_on_it_says(string mana, string mine, string foe)
    {
        var game = Start();
        var (one, two) = (Mine(game), Foe(game));
        As(game, "Unnerving Assault", mana);
        var late = Foe(game, name: "Late");
        Assert.Equal((mine, foe, "2/2"), (PT(game, one), PT(game, two), PT(game, late)));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, one, two));
    }

    [Fact]
    public void Thieves_Auction_deals_out_every_nontoken_permanent_in_turn_tapped()
    {
        var game = Start();
        foreach (var (name, who) in new[] { ("Mine", P0), ("Foe", P1), ("Big", P1) }) Put(game, Creature(name), who);
        foreach (var (name, who) in new[] { ("Forest", P0), ("Plains", P1) }) Tire(game, Put(game, name, who));
        var token = Token(game, P1);
        Say(game, "", "Big|Foe|Forest");
        Say(game, "", "Mine|Big|Foe|Plains|Forest", P1);
        Play(game, "Thieves' Auction", "{4}{R}{R}{R}");
        Assert.Equal(("Big,Foe,Forest", "Mine,Plains,Tok"), (Board(game), Board(game, P1)));
        Assert.Equal((false, 5, "Big,Foe,Forest,Mine,Plains"), (Tapped(game, token), game.State.Battlefield.Count(x => x.Tapped), Of(game).Offers[0].Names));
        Assert.Equal("Foe,Forest,Mine,Plains", Of(game, P1).Offers[0].Names);
    }

    [Fact]
    public void Thieves_Auction_lets_whoever_takes_an_aura_say_where_it_goes()
    {
        var game = Start();
        var token = Token(game, P1);
        var aura = Wear(game, "Pacifism", Mine(game), P1);
        Say(game, "", "Pacifism|Tok");
        Play(game, "Thieves' Auction", "{4}{R}{R}{R}");
        Assert.Equal(("Pacifism", "Mine,Tok", token), (Board(game), Board(game, P1), On(game, aura)));
    }

    [Theory]
    [InlineData("2", "Two", "", 1)]
    [InlineData("3", "Three", "", 0)]
    [InlineData("no", "", "", 3)]
    public void Localized_Destruction_spares_your_creatures_of_the_power_paid_in_energy(string paid, string left, string theirs, int energy)
    {
        var game = Start();
        game.Emit(new EnergyChanged(P0, 2));
        foreach (var (name, size) in new[] { ("One", 1), ("Two", 2), ("Three", 3) }) Mine(game, size, size, name);
        Foe(game);
        Say(game, "", paid);
        Play(game, "Localized Destruction", "{3}{W}{W}");
        Assert.Equal((left, theirs, energy), (Board(game), Board(game, P1), Energy(game)));
        if (left == "") return;
        Assert.True(Has(game, Id(game, left), "Indestructible"));
        Turn(game, P1);
        Assert.False(Has(game, Id(game, left), "Indestructible"));
    }

    [Theory]
    [InlineData("Ox", "Creature", Zone.Exile)]
    [InlineData("Rite", "Sorcery", Zone.Graveyard)]
    public void Thranduils_Decree_counters_and_keeps_a_permanent_spell_for_you_to_cast_free(string name, string type, Zone zone)
    {
        var game = Start(new Do(name));
        Turn(game, P1);
        var it = Cast(game, type == "Creature" ? Creature(name, 5, 5) : Thing(name, "{1}", type), P1, settle: false);
        var decree = Play(game, "Thranduil's Decree", "{4}{U}{U}");
        Assert.Equal((zone, P1, Zone.Graveyard), (In(game, it), game.State.Object(it).Owner, In(game, decree)));
        Assert.False(Playable(game, it));
        Turn(game, P0);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(zone == Zone.Exile, Playable(game, it));
        Assert.False(Playable(game, it, "{1}{G}", P1));
        if (zone != Zone.Exile) return;
        As(game, it, "");
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), Whose(game, it)));
    }

    [Theory]
    [InlineData("P0|P1")]
    [InlineData("P1|P0")]
    public void Cruel_Entertainment_has_the_two_players_play_each_others_next_turn(string order)
    {
        var game = Start(new Do(order));
        Play(game, "Cruel Entertainment", "{6}{B}");
        string Chooser(PlayerId whose)
        {
            var before = (Of(game).Offers.Count, Of(game, P1).Offers.Count);
            Cast(game, "Lightning Bolt", whose);
            return (Of(game).Offers.Count > before.Item1 ? "P0" : "") + (Of(game, P1).Offers.Count > before.Item2 ? "P1" : "");
        }
        Assert.Equal("P0", Chooser(P0));
        Turn(game, P1);
        Assert.Equal(("P0", "P0"), (Chooser(P1), Chooser(P0)));
        Turn(game, P0);
        Assert.Equal(("P1", "P1"), (Chooser(P0), Chooser(P1)));
        Turn(game, P1);
        Assert.Equal(("P1", "P0"), (Chooser(P1), Chooser(P0)));
        Turn(game, P0);
        Assert.Equal(("P0", "P1"), (Chooser(P0), Chooser(P1)));
    }

    [Fact]
    public void Spelltwine_casts_copies_of_a_spell_of_each_graveyard()
    {
        var game = Start(new Do("P1|Shock|Lava Spike"));
        var it = Held(game, "Spelltwine");
        var mine = Grave(game, "Shock");
        Assert.False(For(game, it, "{5}{U}"));
        var theirs = Grave(game, "Lava Spike", P1);
        Grave(game, Creature("Ox"), P1);
        As(game, it, "{5}{U}");
        Assert.Equal(("20:15", "Exile,Exile,Exile"), (Lives(game), Zones(game, it, mine, theirs)));
        Assert.Equal(["Lava Spike", "Shock"], Of(game).Offers.Take(2).Select(x => x.Names).Order());
    }

    [Theory]
    [InlineData("Lava Spike", "P0", "20:14", 0)]
    [InlineData("Shock", "Mine", "20:16", 0)]
    [InlineData("Shock", "P0", "20", 4)]
    public void Chefs_Kiss_takes_a_spell_and_a_copy_of_it_to_anyone_but_you_and_yours(string spell, string aim, string lives, int shared)
    {
        var game = Start(null, new Do(aim));
        var mine = Mine(game, 5, 5);
        var foe = shared > 0 ? Foe(game, 5, 5) : mine;
        Turn(game, P1);
        var it = Cast(game, spell, P1, settle: false);
        As(game, "Chef's Kiss", "{1}{R}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal((P0, 2), (Whose(game, it), game.State.Stack.Count));
        Settle(game);
        Assert.Equal(0, Damage(game, mine));
        if (shared == 0) Assert.Equal(lives, Lives(game));
        else Assert.Equal((20, 4), (Life(game), 20 - Life(game, P1) + Damage(game, foe)));
    }

    [Theory]
    [InlineData("Arc Trail", false)]
    [InlineData("Shock", true)]
    public void Chefs_Kiss_takes_only_a_spell_with_a_single_target(string spell, bool open)
    {
        var game = Start(null, new Do("P0|Mine"));
        Mine(game);
        Turn(game, P1);
        Cast(game, spell, P1, settle: false);
        Assert.Equal(open, For(game, Held(game, "Chef's Kiss"), "{1}{R}{R}"));
    }

    [Fact]
    public void Interdict_counters_an_ability_and_shuts_its_permanent_up_for_the_turn()
    {
        var game = Start(null, new Do("P0"));
        var (pinger, other) = (Put(game, "Prodigal Pyromancer", P1), Put(game, "Prodigal Pyromancer", P1));
        Pay(game, pinger, "{T}", by: P1, settle: false);
        Top(game, Creature("Ox"));
        Play(game, "Interdict", "{1}{U}");
        Assert.Equal(("20:20", "Ox"), (Lives(game), HandOf(game)));
        game.Emit(new Untapped(pinger));
        Assert.Equal((false, true), (Offered(game, pinger, by: P1), Offered(game, other, by: P1)));
        Turn(game, P1);
        Pay(game, pinger, "{T}", by: P1);
        Assert.Equal("19:20", Lives(game));
    }

    [Fact]
    public void Glen_Elendras_Answer_counters_all_of_theirs_for_a_faerie_each_and_cannot_be_countered()
    {
        var game = Start(null, new Do("P0|Glen Elendra's Answer"));
        var pinger = Put(game, "Prodigal Pyromancer", P1);
        Turn(game, P1);
        var spell = Cast(game, "Lava Spike", P1, settle: false);
        Pay(game, pinger, "{T}", by: P1, settle: false);
        var own = Cast(game, "Accumulated Knowledge", settle: false);
        var it = As(game, "Glen Elendra's Answer", "{2}{U}{U}", settle: false);
        Cast(game, "Counterspell", P1, settle: false);
        ResolveTop(game);
        Assert.Equal(Zone.Stack, In(game, it));
        ResolveTop(game);
        Assert.Equal(("Graveyard,Stack", "1/1 Blue Black Creature Faerie, 1/1 Blue Black Creature Faerie", ""), (Zones(game, spell, own), Made(game), Made(game, P1)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Settle(game);
        Assert.Equal(("20:20", 1), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("{1}{W}", null, "Foe", "22:20", 2)]
    [InlineData("{3}{R}{W}", "with cleave", "Foe", "23:20", 3)]
    [InlineData("{1}{W}", null, "Jace Beleren", "22:20", 0)]
    public void Lantern_Flare_deals_as_much_as_you_have_creatures_or_as_you_pay(string mana, string way, string aim, string lives, int damage)
    {
        var game = Start(new Do(aim));
        Say(game, "Choose X", "3");
        foreach (var name in new[] { "Mine", "Two" }) Mine(game, name: name);
        var (foe, jace) = (Foe(game, 9, 9), Walker(game, "Jace Beleren", 5, P1));
        Foe(game, name: "Other");
        As(game, "Lantern Flare", mana, way);
        Assert.Equal((lives, damage, damage == 0 ? 3 : 5), (Lives(game), Damage(game, foe), Loyalty(game, jace)));
        Assert.Equal("Foe,Jace Beleren,Mine,Other,Two", Offer(game));
    }

    [Theory]
    [InlineData(3, 0, "Gem,Rock", "Gem")]
    [InlineData(3, 2, "Dear,Gem,Rock", "Gem")]
    [InlineData(7, 0, null, "")]
    public void Unleash_the_Inferno_burns_an_artifact_no_dearer_than_the_excess(int toughness, int damage, string offer, string gone)
    {
        var game = Start(new Do("Foe|Gem"));
        var foe = Foe(game, 1, toughness);
        if (damage > 0) Hit(game, Stone(game, name: "Burner"), foe, damage);
        foreach (var (name, cost) in new[] { ("Gem", "{4}"), ("Rock", "{1}"), ("Dear", "{6}"), ("Dearest", "{7}") }) Put(game, Thing(name, cost, name == "Rock" ? "Enchantment" : "Artifact"), P1);
        Stone(game);
        As(game, "Unleash the Inferno", "{1}{B}{R}{G}");
        Assert.Equal(offer, Of(game).Offers.Count > 1 ? Offer(game) : null);
        Assert.Equal((Zone.Graveyard, gone), (In(game, foe), GraveOf(game, P1).Replace("Foe", "").Trim(',')));
    }

    [Theory]
    [InlineData("Mine", 1, true)]
    [InlineData("Stone", 0, true)]
    [InlineData("Servant of the Scale", 2, true)]
    [InlineData("Lent", 1, false)]
    public void Teferis_Time_Twist_brings_a_creature_back_bigger_at_the_end_step(string aim, int counters, bool mine)
    {
        var game = Start(new Do(aim));
        Mine(game);
        Stone(game);
        Enter(game, "Servant of the Scale");
        Give(game, Foe(game, name: "Lent"), P0);
        Foe(game);
        var id = Id(game, aim);
        Tire(game, id);
        Play(game, "Teferi's Time Twist", "{1}{U}");
        Assert.Equal((Zone.Exile, "Lent,Mine,Servant of the Scale,Stone"), (In(game, id), Offer(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, counters, mine ? P0 : P1, false), (In(game, id), Counters(game, id), Whose(game, id), Tapped(game, id)));
    }

    [Fact]
    public void Rise_returns_a_creature_card_and_a_creature_to_their_owners()
    {
        var game = Start(new Do("Dead|Foe"));
        Grave(game, Creature("Dead"), P1);
        Grave(game, Trick());
        Grave(game, Creature("Old"));
        Mine(game);
        Foe(game);
        Half(game, Held(game, "Rise // Fall"), "{U}{B}");
        Assert.Equal(("Dead,Foe", "", "Mine", ""), (HandOf(game, P1), HandOf(game), Board(game), Board(game, P1)));
        Assert.Equal(["Dead,Old", "Foe,Mine"], Of(game).Offers.Select(x => x.Names).Order());
    }

    [Theory]
    [InlineData("A B C", 1)]
    [InlineData("Forest Plains Island", 3)]
    [InlineData("A Forest", 1)]
    [InlineData("A", 0)]
    public void Fall_reveals_two_cards_at_random_and_discards_those_that_are_no_lands(string hand, int left)
    {
        var game = Start(new Do("P1"));
        foreach (var name in hand.Split(' ')) Held(game, name.Length > 1 ? Named(name) : Creature(name), P1);
        Junk(game);
        Half(game, Held(game, "Rise // Fall"), "{B}{R}", back: true);
        Assert.Equal((left, 1), (Hand(game, P1), Hand(game)));
        if (hand == "A Forest") Assert.Equal("Forest", HandOf(game, P1));
    }

    [Theory]
    [InlineData("Ox", "Elk")]
    [InlineData("Shock", "Elk,Ox,Ox")]
    public void Cabal_Therapy_takes_every_card_of_the_name_and_again_for_a_creature(string name, string left)
    {
        var game = Start(new Do("P1|Runt"));
        game.CardNamed = x => game.State.All.FirstOrDefault(y => y.Card.Name == x)?.Card ?? Named(x);
        Say(game, "name", name);
        foreach (var card in new[] { "Ox", "Ox", "Elk" }) Held(game, Creature(card), P1);
        var it = Play(game, "Cabal Therapy", "{B}");
        Assert.Equal((left, Zone.Graveyard), (HandOf(game, P1), In(game, it)));
        Assert.False(For(game, it, "{B}", "with flashback"));
        Mine(game, name: "Runt");
        Say(game, "name", "Elk");
        As(game, it, "", "with flashback");
        Assert.Equal((left.Replace("Elk,", "").Replace("Elk", ""), Zone.Exile, ""), (HandOf(game, P1), In(game, it), Board(game)));
    }

    [Theory]
    [InlineData("Forest|Ox|Island", "#0", "Forest,Ox", "Elk,Island,Rune")]
    [InlineData("Forest|Ox|Island", "#1", "Elk", "Forest,Island,Ox")]
    public void Brilliant_Ultimatum_plays_a_pile_of_the_top_five_free(string apart, string pile, string board, string exiled)
    {
        var game = Start();
        Deck(game, "Forest Ox:9 Rune:5:Instant Elk:8 Island Deep:1");
        Say(game, "piles", apart, P1);
        Say(game, "Choose a pile", pile);
        As(game, "Brilliant Ultimatum", "{W}{W}{U}{U}{U}{B}{B}");
        Assert.Equal((board, exiled, "Deep"), (Board(game), ExileOf(game), Topmost(game)));
    }

    [Fact]
    public void Meeting_of_the_Five_lets_you_cast_the_three_colored_spells_of_ten_cards_with_ten_mana_for_such_spells()
    {
        var game = Start();
        Deck(game, "Ox:1 Forest Rune:0:Instant Elk:2 Charm:1:Enchantment Forest Forest Deep:1");
        var (tri, duo, four) = (Top(game, Creature("Tri", cost: "{W}{U}{B}")), Top(game, Creature("Duo", cost: "{R}{G}")), Top(game, Creature("Four", cost: "{W}{U}{B}{R}")));
        var (late, own, bear) = (Held(game, Creature("Late", cost: "{R}{G}{W}")), Held(game, Creature("Own", cost: "{1}{R}{G}{W}")), Held(game, Bear));
        As(game, "Meeting of the Five", "{3}{W}{U}{B}{R}{G}");
        Assert.Equal("Deep", Topmost(game));
        game.Emit(new PriorityGiven(P0));
        bool Can(ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        Assert.Equal((true, false, false, true, true, false), (Can(tri), Can(duo), Can(four), Can(late), Can(own), Can(bear)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == tri), P0);
        Settle(game);
        Assert.Equal(("Tri", true, false), (Board(game), Can(late), Can(four)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, game.P0().Exile.First(), "{W}{U}{B}{R}{G}{W}{U}{B}{R}{G}"));
    }

    [Fact]
    public void Meeting_of_the_Five_lasts_for_the_turn_only()
    {
        var game = Start();
        var tri = Top(game, Creature("Tri", cost: "{W}{U}{B}"));
        As(game, "Meeting of the Five", "{3}{W}{U}{B}{R}{G}");
        Assert.True(Playable(game, tri, "{W}{U}{B}"));
        Turn(game, P0);
        Assert.False(Playable(game, tri, "{W}{U}{B}"));
    }

    [Fact]
    public void Oversimplify_gives_each_player_a_fractal_of_the_power_they_lost()
    {
        var game = Start();
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Mine(game, 4, 1, "Two");
        Foe(game, 1, 5);
        Play(game, "Oversimplify", "{3}{G}{U}");
        Assert.Equal(("7/7 Blue Green Creature Fractal", "1/1 Blue Green Creature Fractal", "Mine,Two", "Foe"), (Made(game), Made(game, P1), ExileOf(game), ExileOf(game, P1)));
        Assert.Equal(7, Counters(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Oversimplify_leaves_nothing_to_who_had_no_creature()
    {
        var game = Start();
        Foe(game);
        Play(game, "Oversimplify", "{3}{G}{U}");
        Assert.Equal(("", "2/2 Blue Green Creature Fractal"), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "Green Artifact")]
    [InlineData("", "")]
    public void Espers_to_Magicite_exiles_their_graveyard_and_turns_a_creature_of_it_into_an_artifact_token(string pick, string made)
    {
        var game = Start();
        Say(game, "", pick);
        Grave(game, Creature("Foe"), P1);
        Grave(game, Creature("Ox"), P1);
        Grave(game, Trick(), P1);
        Grave(game, Creature("Own"));
        Play(game, "Espers to Magicite", "{3}{B}");
        Assert.Equal(("Foe,Ox,Trick", "", "Espers to Magicite,Own", "Foe,Ox"), (ExileOf(game, P1), GraveOf(game, P1), string.Join(",", GraveOf(game).Split(',').Order()), Offer(game)));
        Assert.Equal((made, pick), (Made(game), Board(game)));
    }

    [Theory]
    [InlineData("time", "money", 1, "Foe,Mine")]
    [InlineData("time", "time", 2, "Mine")]
    [InlineData("money", "money", 0, "Foe,Mine,Mine2")]
    public void Expropriate_gives_a_turn_for_each_time_and_a_permanent_of_the_voter_for_each_money(string mine, string theirs, int turns, string board)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Stone(game, P1);
        Give(game, Mine(game, name: "Mine2"), P1);
        Say(game, "", "Foe|Mine2");
        Say(game, "ote", mine);
        Say(game, "ote", theirs, P1);
        var it = Play(game, "Expropriate", "{7}{U}{U}");
        Assert.Equal((turns, board, Zone.Exile), (game.ExtraTurns.Count, Board(game), In(game, it)));
        Assert.Equal(theirs == "money" ? "Foe,Stone" : null, Offers(game).LastOrDefault());
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal(board, Board(game));
    }

    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Offers.Select(x => x.Names)];

    [Fact]
    public void Reins_of_Power_swaps_all_creatures_untapped_and_hasty_for_the_turn()
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Foe(game), Foe(game, name: "Big")];
        var stones = new[] { Stone(game), Stone(game, P1) };
        Tire(game, [.. all, .. stones]);
        Play(game, "Reins of Power", "{2}{U}{U}");
        Assert.Equal(("Big,Foe,Stone", "Mine,Stone,Two", "UUUUTT"), (Board(game), Board(game, P1), Turned(game, [.. all, .. stones])));
        Assert.All(all, x => Assert.True(Has(game, x, "Haste")));
        Turn(game, P1);
        Assert.Equal(("Mine,Stone,Two", "Big,Foe,Stone", false), (Board(game), Board(game, P1), Has(game, all[0], "Haste")));
    }

    [Fact]
    public void False_Dawn_makes_your_colored_mana_white_and_your_white_mana_any_color()
    {
        var game = Start();
        var (forest, mind) = (Put(game, "Forest"), Put(game, "Mind Stone"));
        Tire(game, forest, mind);
        Top(game, Creature("Ox"));
        Play(game, "False Dawn", "{1}{W}");
        Assert.Equal("Ox", HandOf(game));
        foreach (var id in new[] { forest, mind }) game.Emit(new Untapped(id));
        Assert.Equal(("W", "C"), (Makes(game, forest), Makes(game, mind)));
        Pool(game, "");
        As(game, "Dark Ritual", "{W}");
        Assert.Equal("WWW", Pooled(game));
        var (bear, blue) = (Held(game, Bear), Held(game, Creature("Blue", cost: "{U}{U}")));
        Assert.Equal((true, false), (For(game, bear, "{W}{W}"), For(game, blue, "{W}{C}")));
        var theirs = Put(game, "Forest", P1);
        Assert.Equal("G", TapsFor(game, theirs));
        Turn(game, P0);
        game.Emit(new Untapped(forest));
        Assert.Equal(("G", false), (Makes(game, forest), For(game, bear, "{W}{W}")));
    }

    [Theory]
    [InlineData("Foe", "{2}", true)]
    [InlineData("Foe", "{1}", false)]
    [InlineData("Foe", "{W}{W}", false)]
    [InlineData("Foe", "{G}{G}", true)]
    public void Abstruse_Appropriation_exiles_a_permanent_you_may_cast_with_colorless_mana(string aim, string mana, bool open)
    {
        var game = Start(new Do(aim));
        var foe = Foe(game);
        Put(game, "Plains", P1);
        var it = Held(game, "Abstruse Appropriation");
        Assert.Empty(Now(game, it).Colors);
        As(game, it, "{2}{W}{B}");
        Assert.Equal((Zone.Exile, "Foe"), (In(game, foe), Offer(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(open, For(game, foe, mana));
        Assert.False(For(game, foe, "{1}{G}", by: P1));
        if (!open) return;
        As(game, foe, mana);
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Lethal_Exploit_shrinks_more_for_each_modified_creature_you_had_as_you_cast_it()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        Count(game, foe, "+1/+1", 1);
        var (counted, worn, plain) = (Mine(game), Mine(game, name: "Worn"), Mine(game, name: "Plain"));
        Count(game, counted, "+1/+1", 1);
        Wear(game, "Holy Strength", worn);
        Wear(game, "Holy Strength", plain, P1);
        As(game, "Lethal Exploit", "{1}{B}", settle: false);
        game.MoveToZone(counted, Zone.Graveyard);
        Wear(game, "Short Sword", plain);
        Settle(game);
        Assert.Equal(("6/6", "3/4"), (PT(game, foe), PT(game, worn)));
        Turn(game, P1);
        Assert.Equal("10/10", PT(game, foe));
    }

    [Theory]
    [InlineData("A|B", "#0", "C")]
    [InlineData("A|B", "#1", "A,B")]
    [InlineData("A|B|C", "#1", "A,B,C")]
    public void Make_an_Example_has_the_opponent_lose_the_pile_of_creatures_you_choose(string apart, string pile, string left)
    {
        var game = Start();
        foreach (var name in new[] { "A", "B", "C" }) Foe(game, name: name);
        Stone(game, P1);
        Mine(game);
        Say(game, "piles", apart, P1);
        Say(game, "Choose a pile", pile);
        Play(game, "Make an Example", "{3}{B}");
        Assert.Equal((left + ",Stone", "Mine"), (Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Starting Town")]
    [InlineData("")]
    public void Prishes_Wanderings_finds_a_basic_land_or_town_and_grows_your_creature(string land)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Only(game, "Ox:1 Savannah Forest Rune:1:Instant");
        Put(game, "Starting Town", P0, Zone.Library);
        Say(game, "earch", land);
        As(game, "Prishe's Wanderings", "{2}{G}", settle: false);
        Assert.Empty(Offers(game));
        Settle(game);
        Assert.Equal(("Forest,Starting Town", "3/3", "2/2", true), (Offers(game)[0], PT(game, mine), PT(game, foe), Shuffled(game)));
        Assert.Equal(("Mine" + (land == "" ? "" : "," + land), land != ""), (string.Join(",", Board(game).Split(',').OrderBy(x => x != "Mine")), game.State.Battlefield.Any(x => x.Card.Name == land && x.Tapped)));
    }

    [Theory]
    [InlineData("Mine|Foe", "3/1", "2/4")]
    [InlineData("Foe", "1/3", "2/4")]
    public void Invert_switches_power_and_toughness_of_up_to_two_creatures(string aims, string mine, string theirs)
    {
        var game = Start();
        Say(game, "", aims);
        var (one, two) = (Mine(game, 1, 3), Foe(game, 4, 2));
        Half(game, Held(game, "Invert // Invent"), "{U}");
        Assert.Equal((mine, theirs), (PT(game, one), PT(game, two)));
        Turn(game, P1);
        Assert.Equal("1/3 4/2", PTs(game, one, two));
    }

    [Theory]
    [InlineData("Shock|Lava Spike", "Lava Spike,Shock")]
    [InlineData("Shock|Opt", "Shock")]
    [InlineData("Lava Spike", "Lava Spike")]
    public void Invent_finds_an_instant_and_a_sorcery(string picks, string found)
    {
        var game = Start();
        foreach (var name in new[] { "Shock", "Lava Spike", "Opt", "Forest" }) Put(game, name, P0, Zone.Library);
        Say(game, "", picks);
        Half(game, Held(game, "Invert // Invent"), "{4}{U}{R}", back: true);
        Assert.Equal((found, true), (HandOf(game), Shuffled(game)));
    }

    [Fact]
    public void Breaking_Wave_turns_every_creature_over_and_at_instant_speed_for_two_more()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Foe(game), Foe(game, name: "Big"), Stone(game), Stone(game, P1)];
        Tire(game, all[0], all[2], all[4]);
        Play(game, "Breaking Wave", "{2}{U}{U}");
        Assert.Equal("UTUTTU", Turned(game, all));
        Turn(game, P1);
        var it = Held(game, "Breaking Wave");
        Assert.Equal((false, false, true), (For(game, it, "{2}{U}{U}"), For(game, it, "{3}{U}{U}"), For(game, it, "{4}{U}{U}")));
        As(game, it, "{4}{U}{U}");
        Assert.Equal("TUTUTU", Turned(game, all));
    }

    [Fact]
    public void Harmonic_Prodigy_doubles_the_triggers_of_your_other_wizards_and_shamans()
    {
        var game = Start();
        var it = Play(game, "Harmonic Prodigy", "{1}{R}");
        foreach (var who in new[] { P0, P1 }) Put(game, "Young Pyromancer", who);
        var (student, monk) = (Put(game, "Adeliz, the Cinder Wind"), Put(game, "Monastery Swiftspear"));
        Spell(game, "{1}");
        Assert.Equal(("1/1 Red Creature Elemental, 1/1 Red Creature Elemental", "", "4/6", "4/4", "2/3"), (Made(game), Made(game, P1), PT(game, it), PT(game, student), PT(game, monk)));
    }

    [Fact]
    public void Ashaya_Soul_of_the_Wild_turns_your_nontoken_creatures_into_forests_and_counts_them()
    {
        var game = Start();
        foreach (var _ in new[] { 1, 2 }) Tire(game, Put(game, "Forest"));
        var (mine, foe, token) = (Mine(game), Foe(game), Token(game));
        var held = Held(game, "Ashaya, Soul of the Wild");
        Assert.Equal("2/2", PT(game, held));
        var it = Play(game, "Ashaya, Soul of the Wild", "{3}{G}{G}");
        Assert.Equal("4/4 Green Creature Land Elemental Forest", Looks(game, it));
        Assert.Equal(("2/2 Green Creature Land Bear Forest", false, false), (Looks(game, mine), Now(game, foe).Types.Contains("Land"), Now(game, token).Types.Contains("Land")));
        Assert.Equal(("G", ""), (TapsFor(game, mine), TapsFor(game, token)));
        Dies(game, mine);
        Assert.Equal(("3/3", false), (PT(game, it), Now(game, held).Types.Contains("Land")));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == held);
    }

    [Fact]
    public void Planar_Nexus_is_a_mine_and_a_power_plant_for_a_tower_and_every_other_nonbasic_type()
    {
        var game = Start();
        var tower = Put(game, "Urza's Tower");
        Assert.Equal("C", Makes(game, tower));
        game.Emit(new Untapped(tower));
        var it = PlayLand(game, "Planar Nexus");
        Assert.Equal("CCC", Makes(game, tower));
        var types = Now(game, it).Subtypes;
        Assert.All(new[] { "Cave", "Desert", "Gate", "Lair", "Locus", "Mine", "PowerPlant", "Sphere", "Tower", "Urzas", "Town", "Planet" }, x => Assert.Contains(x, types));
        Assert.DoesNotContain("Forest", types);
        Assert.Equal("C", TapsFor(game, it));
        var (white, blue) = (Held(game, Creature("White", cost: "{W}")), Held(game, Creature("Blue", cost: "{U}{U}")));
        Assert.False(For(game, white, ""));
        Put(game, "Forest");
        Assert.Equal((true, false), (For(game, white, ""), For(game, blue, "")));
    }

    [Theory]
    [InlineData(true, "5/5 Black Artifact Creature Vehicle", "Black Artifact Vehicle")]
    [InlineData(false, "Black Artifact Vehicle", "Black Artifact Vehicle")]
    public void Grond_the_Gatebreaker_is_a_creature_in_your_turn_beside_an_army_and_when_crewed(bool army, string yours, string theirs)
    {
        var game = Start();
        var driver = Mine(game, 3, 3);
        if (army) Put(game, Body("Army", 1, 1, "Orc Army"), P0);
        Put(game, Body("Theirs", 1, 1, "Zombie Army"), P1);
        var it = Play(game, "Grond, the Gatebreaker", "{3}{B}");
        Assert.Equal((yours, true), (Looks(game, it), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal(theirs, Looks(game, it));
        Pay(game, it, "", "crew");
        Assert.Equal(("5/5 Black Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, driver)));
    }

    [Theory]
    [InlineData("Defender", "Wall")]
    [InlineData("", "Wall")]
    public void Warmongers_Chariot_lets_a_defender_attack(string keyword, string attacks)
    {
        var game = Start(new Do("Wall"));
        var it = Play(game, "Warmonger's Chariot", "{2}");
        var (wall, other) = (Mine(game, 0, 4, "Wall", keywords: keyword), Mine(game, 0, 4, "Other", keywords: "Defender"));
        Pay(game, it, "{3}", "equip");
        Assert.Equal((wall, "2/6", keyword != ""), (On(game, it), PT(game, wall), Has(game, wall, "Defender")));
        Assert.Equal(attacks, Declare(game, wall, other));
    }

    [Fact]
    public void Surveillance_Phantasm_attacks_in_a_turn_you_surveilled()
    {
        var game = Start();
        var it = Play(game, "Surveillance Phantasm", "{1}{U}");
        Assert.Equal("2/3 Defender,Flying,Vigilance", Is(game, it));
        Assert.Equal("", Declare(game, it));
        Go(game, Step.Main2);
        Deck(game, "Ox:1 Deep:1");
        Pay(game, it, "{3}{U}", "surveil");
        Assert.Equal(("Ox", "Deep"), (GraveOf(game), Topmost(game)));
        Assert.Equal("Surveillance Phantasm", Declare(game, it));
        Turn(game, P0);
        Assert.Equal("", Declare(game, it));
    }

    [Theory]
    [InlineData(P.Mine, "Surveillance Phantasm")]
    [InlineData(P.Theirs, "")]
    public void Surveillance_Phantasm_attacks_after_you_scried_and_not_after_they_did(P who, string attacks)
    {
        var game = Start();
        var it = Put(game, "Surveillance Phantasm");
        Cast(game, "Opt", who == P.Mine ? P0 : P1);
        Assert.Equal(attacks, Declare(game, it));
    }

    public enum P { Mine, Theirs }

    [Theory]
    [InlineData("last", "Weathered Sentinels")]
    [InlineData("before", "")]
    [InlineData("never", "")]
    public void Weathered_Sentinels_strikes_back_at_who_attacked_you_in_their_last_turn(string when, string attacks)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Weathered Sentinels", "{3}");
        Assert.Equal("2/5 Defender,Reach,Trample,Vigilance", Is(game, it));
        Turn(game, P1);
        if (when != "never") Assert.Equal("Foe", Declare(game, foe));
        if (when != "never") Strike(game);
        if (when == "before") Turn(game, P0);
        if (when == "before") Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(attacks, Declare(game, it));
        if (attacks == "") return;
        Assert.Equal(("5/8", true), (PT(game, it), Has(game, it, "Indestructible")));
        Turn(game, P1);
        Assert.Equal(("2/5", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Demon_Wall_attacks_once_it_has_a_counter()
    {
        var game = Start();
        var it = Play(game, "Demon Wall", "{1}{B}");
        Assert.Equal(("3/3 Defender,Menace", ""), (Is(game, it), Declare(game, it)));
        Go(game, Step.Main2);
        Count(game, it, "stun", 1);
        Assert.Equal("Demon Wall", Declare(game, it));
        Count(game, it, "stun", -1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal("", Declare(game, it));
        Go(game, Step.Main2);
        Pay(game, it, "{5}{B}", "counters");
        Assert.Equal((2, "5/5", "Demon Wall"), (Counters(game, it), PT(game, it), Declare(game, it)));
        var (one, two) = (Foe(game), Foe(game, name: "Two"));
        Assert.Equal("", Blocks(game, (one, it)));
        Assert.Equal("Foe,Two", Blocks(game, (one, it), (two, it)));
    }

    [Theory]
    [InlineData("{1}{G}", "Lesson", "Platypus-Bear")]
    [InlineData("{1}{U}", "Arcane", "")]
    public void Platypus_Bear_mills_two_and_attacks_beside_a_lesson_in_your_graveyard(string mana, string subtype, string attacks)
    {
        var game = Start();
        Grave(game, Of("Class", "Sorcery", "Lesson"), P1);
        Deck(game, "Deep:1");
        Top(game, Of("Learned", "Sorcery", subtype));
        Top(game, Creature("Ox"));
        var it = As(game, "Platypus-Bear", mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("2/3 Defender", "Learned,Ox", "Deep", attacks), (Is(game, it), GraveOf(game), Topmost(game), Declare(game, it)));
    }

    [Fact]
    public void Thrun_Breaker_of_Silence_shrugs_off_what_is_not_green()
    {
        var game = Start(new Do("Thrun, Breaker of Silence"), new Do("Thrun, Breaker of Silence"));
        var held = Held(game, "Thrun, Breaker of Silence");
        var it = As(game, held, "{3}{G}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "5/5", true, true), (In(game, it), PT(game, it), Has(game, it, "Trample"), Has(game, it, "Indestructible")));
        string Aimed(PlayerId by, string spell)
        {
            Cast(game, spell, by);
            return Of(game, by).Offers.Last().Names.Contains("Thrun") ? "yes" : "no";
        }
        Foe(game);
        Assert.Equal(("no", "yes", "yes"), (Aimed(P1, "Shock"), Aimed(P1, "Giant Growth"), Aimed(P0, "Shock")));
        foreach (var (name, open) in new[] { ("Prodigal Pyromancer", false), ("Llanowar Augur", true) })
        {
            var source = Put(game, name, P1);
            Turn(game, P1, Step.Upkeep);
            Use(game, source, by: P1);
            Assert.Equal(open, Of(game, P1).Offers.Last().Names.Contains("Thrun"));
        }
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Lavinia_Azorius_Renegade_holds_them_to_their_lands_and_counters_what_is_free()
    {
        var game = Start();
        Play(game, "Lavinia, Azorius Renegade", "{W}{U}");
        foreach (var _ in new[] { 1, 2 }) Tire(game, Put(game, "Forest", P1));
        Turn(game, P1);
        bool Can(string cost, string type, PlayerId by) => For(game, Held(game, Trick(cost, type), by), cost, by: by);
        Assert.Equal((true, false, true, true), (Can("{2}", "Sorcery", P1), Can("{3}", "Instant", P1), Can("{5}", "Creature", P1), Can("{5}", "Instant", P0)));
        var (free, paid) = (Held(game, Thing("Free", "{0}", "Artifact"), P1), Held(game, Thing("Paid", "{1}", "Artifact"), P1));
        As(game, free, "", by: P1);
        As(game, paid, "{1}", by: P1);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, free), In(game, paid)));
        Turn(game, P0);
        Assert.Equal(Zone.Battlefield, In(game, As(game, Thing("Own", "{0}", "Artifact"), "")));
    }

    [Fact]
    public void Experimental_Frenzy_plays_from_the_library_and_not_from_the_hand()
    {
        var game = Start();
        var it = Play(game, "Experimental Frenzy", "{3}{R}");
        var cards = Deck(game, "Ox:1 Forest Plains");
        Settle(game);
        Assert.Equal((true, false, false), (Sees(game, cards[0]), Sees(game, cards[1]), Sees(game, cards[0], P1)));
        var (held, land) = (Held(game, Creature("Held", cost: "{1}")), Held(game, "Forest"));
        Assert.Equal((true, false, false), (Playable(game, cards[0], "{1}"), Playable(game, held, "{1}"), Playable(game, land)));
        As(game, cards[0], "{1}");
        Land(game, cards[1]);
        Assert.Equal(("Experimental Frenzy,Forest,Ox", false), (Board(game), Playable(game, cards[2])));
        Turn(game, P1);
        Assert.True(Playable(game, Held(game, Trick("{1}", "Instant"), P1), "{1}", P1));
        Turn(game, P0);
        Tire(game, cards[1]);
        Pay(game, it, "{3}{R}", "destroy");
        Assert.Equal((Zone.Graveyard, true, false), (In(game, it), Playable(game, held, "{1}"), Playable(game, cards[2])));
    }

    [Theory]
    [InlineData(2, false, "Foe,Two", "20:20")]
    [InlineData(1, false, "", "20:12")]
    [InlineData(2, true, "", "20:12")]
    [InlineData(0, false, "", "20:12")]
    public void Tromokratis_is_blocked_by_everybody_or_nobody(int blockers, bool third, string blocking, string lives)
    {
        var game = Start();
        var it = Play(game, "Tromokratis", "{5}{U}{U}");
        ObjectId[] foes = [Foe(game), Foe(game, name: "Two")];
        if (third) Tire(game, Foe(game, name: "Third"));
        Assert.True(Has(game, it, "Hexproof"));
        Declare(game, it);
        Assert.False(Has(game, it, "Hexproof"));
        Assert.Equal(blocking, Blocks(game, [.. foes.Take(blockers).Select(x => (x, it))]));
        Strike(game);
        Assert.Equal((lives, true), (Lives(game), Has(game, it, "Hexproof")));
    }

    [Fact]
    public void Tromokratis_has_no_hexproof_as_it_blocks()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Tromokratis"), Foe(game));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Fact]
    public void Stormtide_Leviathan_floods_all_lands_and_keeps_walkers_home()
    {
        var game = Start();
        var it = Play(game, "Stormtide Leviathan", "{5}{U}{U}{U}");
        var (forest, plains) = (Put(game, "Forest"), Put(game, "Plains", P1));
        Assert.Equal(("GU", "UW", "Colorless Land Forest Island"), (TapsFor(game, forest), TapsFor(game, plains), Looks(game, forest)));
        var (walker, flyer, foe) = (Mine(game), Mine(game, name: "Flyer", keywords: "Flying"), Foe(game));
        Assert.Equal("Stormtide Leviathan,Flyer", Declare(game, walker, flyer, it));
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal("20:10", Lives(game));
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
    }

    [Theory]
    [InlineData(0, "{3}")]
    [InlineData(2, "{1}")]
    [InlineData(5, "")]
    public void Warriors_Blades_burns_and_costs_less_to_equip_to_a_creature_with_counters(int counters, string cost)
    {
        var game = Start(new Do("P1|Grown"));
        var (grown, _) = (Mine(game, name: "Grown"), Mine(game, name: "Plain"));
        if (counters > 0) Count(game, grown, "+1/+1", counters);
        var it = Play(game, "Warrior's Blades", "{2}{R}{W}");
        Assert.Equal("23:17", Lives(game));
        Pay(game, it, cost, "equip");
        Assert.Equal((grown, $"{4 + counters}/{3 + counters}"), (On(game, it), PT(game, grown)));
        Assert.Equal("Grown,Plain", Offer(game));
        Assert.Equal(counters >= 3, Offered(game, it, ""));
    }

    [Theory]
    [InlineData("Plain", 2, false)]
    [InlineData("Plain", 3, true)]
    [InlineData("Grown", 1, true)]
    public void Warriors_Blades_costs_the_full_three_on_a_creature_without_counters(string aim, int mana, bool worn)
    {
        var game = Start(new Do("P1"));
        Count(game, Mine(game, name: "Grown"), "+1/+1", 2);
        Mine(game, name: "Plain");
        Foe(game, name: "Foe");
        Count(game, Id(game, "Foe"), "+1/+1", 5);
        var it = Put(game, "Warrior's Blades");
        Settle(game);
        Pool(game, $"{{{mana}}}");
        Say(game, "", aim);
        var ways = Abilities(game, it);
        Assert.Single(ways);
        game.Take(ways[0], P0);
        Settle(game);
        Assert.Equal(worn, On(game, it) == Id(game, aim));
        if (worn) Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Bladehold_War_Whip_brings_a_rebel_and_makes_other_equipment_cheaper()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var it = Play(game, "Bladehold War-Whip", "{1}{R}{W}");
        var rebel = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Red Creature Rebel", rebel, true), (Looks(game, rebel), On(game, it), Has(game, rebel, "DoubleStrike")));
        var (mine, foe) = (Mine(game), Foe(game));
        var (sword, theirs) = (Put(game, "Bonesplitter"), Put(game, "Bonesplitter", P1));
        Pay(game, sword, "", "equip");
        Assert.Equal(mine, On(game, sword));
        var loxodon = Put(game, "Loxodon Warhammer");
        Assert.Equal((false, true), (Offered(game, loxodon, "{1}"), Offered(game, loxodon, "{2}")));
        Pay(game, it, "{3}{R}{W}", "equip");
        Assert.Equal((mine, false, true), (On(game, it), Has(game, rebel, "DoubleStrike"), Has(game, mine, "DoubleStrike")));
        Turn(game, P1);
        Assert.Equal((false, true), (Offered(game, theirs, "", by: P1), Offered(game, theirs, "{1}", by: P1)));
    }

    [Theory]
    [InlineData(5, 1, "{G}{G}")]
    [InlineData(4, 1, "{6}{G}{G}")]
    public void Avatar_of_Might_costs_six_less_against_four_more_creatures(int theirs, int yours, string cost)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Foe(game, name: "F" + i);
        for (var i = 0; i < yours; i++) Mine(game);
        Assert.Equal("8/8 Trample", Is(game, Play(game, "Avatar of Might", cost)));
    }

    [Theory]
    [InlineData(7, "Mine", "")]
    [InlineData(6, "Mine", "{7}")]
    [InlineData(7, "P0", null)]
    [InlineData(7, "Stone", "{7}")]
    public void Not_of_This_World_counters_what_targets_your_permanent_and_free_for_a_giant(int power, string aim, string cost)
    {
        var game = Start(null, new Do(aim));
        var mine = Mine(game, power, 1);
        var stone = Stone(game);
        Turn(game, P1);
        Cast(game, aim == "Stone" ? "Shatter" : "Shock", P1, settle: false);
        var it = Held(game, "Not of This World");
        if (cost is null) Assert.False(For(game, it, "{7}"));
        if (cost is null) return;
        foreach (var less in TooLittle(cost)) Assert.False(For(game, it, less));
        As(game, it, cost);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, aim == "Stone" ? "Shatter" : "Shock"), (In(game, mine), In(game, stone), GraveOf(game, P1)));
    }

    [Fact]
    public void Not_of_This_World_counters_an_ability_too()
    {
        var game = Start(null, new Do("Mine"));
        var mine = Mine(game, 1, 1);
        Pay(game, Put(game, "Prodigal Pyromancer", P1), "{T}", by: P1, settle: false);
        Play(game, "Not of This World", "{7}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Damage(game, mine)));
    }

    [Theory]
    [InlineData("", "{5}{W}{W}")]
    [InlineData("Bear,Human Wizard,Bear", "{2}{W}{W}")]
    [InlineData("Bear,Elf Druid,Human Wizard,Goblin Rogue", "{W}{W}")]
    public void Valiant_Changeling_costs_less_for_each_type_among_your_creatures_up_to_five(string types, string cost)
    {
        var game = Start();
        foreach (var type in types.Split(',', StringSplitOptions.RemoveEmptyEntries)) Mine(game, type: type);
        Foe(game, type: "Zombie Soldier");
        var it = Play(game, "Valiant Changeling", cost);
        Assert.Equal(("3/3 White Creature", true, true), (Looks(game, it)[..18], Has(game, it, "DoubleStrike"), Now(game, it).Subtypes.Contains("Zombie") || Has(game, it, "Changeling")));
    }

    [Fact]
    public void Risen_Executioner_leads_zombies_and_returns_for_more_with_each_dead_creature()
    {
        var game = Start();
        var it = Play(game, "Risen Executioner", "{2}{B}{B}");
        var (zombie, bear, theirs) = (Mine(game, type: "Zombie"), Mine(game, name: "Other"), Foe(game, type: "Zombie"));
        Assert.Equal("4/3 3/3 2/2 2/2", PTs(game, it, zombie, bear, theirs));
        Turn(game, P1);
        Declare(game, theirs);
        Assert.Equal("", Blocks(game, (it, theirs)));
        Strike(game);
        Turn(game, P0);
        Dies(game, it);
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
        Assert.Equal((true, false), (For(game, it, "{2}{B}{B}"), For(game, it, "{1}{B}{B}")));
        foreach (var name in new[] { "A", "B" }) Grave(game, Creature(name));
        Assert.Equal((false, true), (For(game, it, "{3}{B}{B}"), For(game, it, "{4}{B}{B}")));
        As(game, it, "{4}{B}{B}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Phyrexian_Unlife_keeps_you_alive_at_zero_and_turns_further_damage_to_poison()
    {
        var game = Start();
        var it = Play(game, "Phyrexian Unlife", "{2}{W}");
        var foe = Foe(game);
        Gain(game, -17);
        Hit(game, foe, P0, 5);
        Assert.Equal((-2, 0, false), (Life(game), Poison(game), game.P0().Lost));
        Hit(game, foe, P0, 3, combat: false);
        Hit(game, foe, P1, 3);
        Assert.Equal((-2, 3, 17, 0, false), (Life(game), Poison(game), Life(game, P1), Poison(game, P1), game.P0().Lost));
        Dies(game, it);
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Elesh_Norn_Mother_of_Machines_doubles_your_enter_triggers_and_silences_theirs()
    {
        var game = Start();
        Mine(game);
        foreach (var who in new[] { P1, P0 }) Enter(game, "Soul Warden", who);
        var it = Play(game, "Elesh Norn, Mother of Machines", "{4}{W}");
        Assert.Equal(("4/7 Vigilance", "22:21"), (Is(game, it), Lives(game)));
        Enter(game, "Elvish Visionary");
        Assert.Equal(("24:21", 2), (Lives(game), Hand(game)));
        Enter(game, "Elvish Visionary", P1);
        Assert.Equal(("26:21", 0), (Lives(game), Hand(game, P1)));
        var angel = Put(game, "Ajani's Pridemate", P1);
        Gain(game, 1, P1);
        Assert.Equal(1, Counters(game, angel));
        Dies(game, it);
        Enter(game, "Elvish Visionary", P1);
        Assert.Equal(("29:23", 1), (Lives(game), Hand(game, P1)));
    }

    [Fact]
    public void Manascape_Refractor_does_what_every_land_does_with_any_mana()
    {
        var game = Start();
        var castle = Put(game, "Castle Ardenvale", P1);
        game.Emit(new Untapped(castle));
        Put(game, "Forest");
        Put(game, "Evolving Wilds");
        Tire(game, Id(game, "Forest"));
        var it = Play(game, "Manascape Refractor", "{3}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("GW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal((true, false), (Offered(game, it, "{4}", "Human"), Offered(game, it, "{3}", "Human")));
        Pay(game, it, "{4}{T}", "Human");
        Assert.Equal(("1/1 White Creature Human", false), (Made(game), Tapped(game, castle)));
        Dies(game, castle);
        Assert.False(Offered(game, it, "{4}", "Human"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), On(game, "Forest")));
    }

    [Theory]
    [InlineData("Vampire", "")]
    [InlineData("Zombie", "")]
    [InlineData("Bear", "Foe")]
    public void Blazing_Torch_scares_vampires_and_zombies_and_is_thrown(string type, string blocks)
    {
        var game = Start(new Do("Mine|P1"));
        var it = Play(game, "Blazing Torch", "{1}");
        var (mine, foe) = (Mine(game), Foe(game, type: type));
        Pay(game, it, "{1}", "equip");
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game, (foe, mine)));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Say(game, "", "P1");
        Pay(game, mine, "{T}");
        Assert.Equal((18, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, it), In(game, mine)));
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Last().Source);
    }

    [Theory]
    [InlineData("Bear", 1, 1)]
    [InlineData("Wizard", 2, 2)]
    public void Lavamancers_Skill_teaches_a_creature_to_ping_and_a_wizard_to_burn(string type, int ways, int damage)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, type: type), Foe(game, 1, 5));
        Play(game, "Lavamancer's Skill", "{1}{R}");
        Say(game, "", "Foe");
        Pool(game, "");
        Assert.Equal(ways, Abilities(game, mine).Count);
        Pay(game, mine, "{T}", damage + " damage");
        Assert.Equal((damage, "Foe,Mine"), (Damage(game, foe), Offer(game)));
    }

    [Fact]
    public void Torrent_of_Lava_burns_the_grounded_who_may_duck_while_it_is_on_the_stack()
    {
        var game = Start();
        var (mine, foe, flyer, tired) = (Mine(game, 1, 5), Foe(game, 1, 5), Foe(game, 1, 5, "Flyer", keywords: "Flying"), Foe(game, 1, 5, "Tired"));
        Tire(game, tired);
        Assert.False(Offered(game, mine));
        Say(game, "Choose X", "3");
        As(game, "Torrent of Lava", "{3}{R}{R}", settle: false);
        Assert.False(Offered(game, tired, by: P1));
        foreach (var (id, by) in new[] { (mine, P0), (foe, P1) })
        {
            Pay(game, id, "{T}", by: by, settle: false);
            ResolveTop(game);
        }
        Settle(game);
        Assert.Equal((2, 2, 0, 3), (Damage(game, mine), Damage(game, foe), Damage(game, flyer), Damage(game, tired)));
        game.Emit(new Untapped(mine));
        Assert.False(Offered(game, mine));
    }

    [Theory]
    [InlineData(2, "U", 1)]
    [InlineData(0, "T", 0)]
    public void Bewitching_Leechcraft_lets_a_creature_untap_only_for_a_counter(int counters, string turned, int left)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        if (counters > 0) Count(game, foe, "+1/+1", counters);
        Play(game, "Bewitching Leechcraft", "{1}{U}");
        Assert.Equal(("T", counters), (Turned(game, foe), Counters(game, foe)));
        Tire(game, other);
        Turn(game, P1, Step.Untap);
        Assert.Equal((turned + "U", left), (Turned(game, foe, other), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Spirit", "Bear", 3, "Bear1,Bear2")]
    [InlineData("Bear", "Spirit", 3, "Ghost")]
    public void Clash_of_Realities_sets_spirits_and_the_rest_on_each_other(string type, string aimType, int damage, string offer)
    {
        var game = Start();
        foreach (var name in new[] { "Bear1", "Bear2" }) Foe(game, 5, 5, name);
        Foe(game, 5, 5, "Ghost", "Spirit");
        Play(game, "Clash of Realities", "{3}{R}");
        Say(game, "", aimType == "Bear" ? "Bear1" : "Ghost");
        var it = Come(game, Body("New", type: type));
        var aim = Id(game, aimType == "Bear" ? "Bear1" : "Ghost");
        Assert.Equal(damage, Damage(game, aim));
        Assert.Equal(offer, Offer(game));
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Last().Source);
        Say(game, "", "New", P1);
        Come(game, Body("Theirs", type: aimType), P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Clash_of_Realities_may_be_declined()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Clash of Realities");
        var ghost = Foe(game, 5, 5, type: "Spirit");
        Come(game, Bear);
        Assert.Equal(0, Damage(game, ghost));
    }

    [Theory]
    [InlineData("yes", "Deep")]
    [InlineData("no", "Ox")]
    public void Mesmeric_Sliver_fateseals_as_each_sliver_enters(string may, string top)
    {
        var game = Start();
        var cards = Deck(game, "Ox:1 Deep:1 Third:1", P1);
        Say(game, "", may);
        Play(game, "Mesmeric Sliver", "{3}{U}");
        Assert.Equal((top, top == "Ox" ? cards[0] : game.State.Player(P1).Library[0]), (Topmost(game, P1), game.State.Player(P1).Library[0]));
        if (may == "no") return;
        Assert.Equal("Ox", Bottoms(game, 1, P1));
        Come(game, Body("Bearish"));
        Assert.Equal("Deep", Topmost(game, P1));
        var own = Deck(game, "Mine:1 Next:1");
        Say(game, "", "yes", P1);
        Come(game, Body("Slither", type: "Sliver"), P1);
        Assert.Equal(("Next", "Deep"), (Topmost(game), Topmost(game, P1)));
        Come(game, Body("Slick", type: "Sliver"));
        Assert.Equal("Third", Topmost(game, P1));
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(2, 6, 0)]
    [InlineData(3, 8, 1)]
    public void Level_Up_doubles_the_counters_of_an_attacker_and_draws_at_ten_power(int more, int counters, int cards)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Level Up", "{1}{G}");
        Assert.Equal(1, Counters(game, mine));
        if (more > 0) Count(game, mine, "+1/+1", more);
        Declare(game, mine);
        Assert.Equal((counters, $"{2 + counters}/{2 + counters}", cards), (Counters(game, mine), PT(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("", "1/1")]
    [InlineData("Short Sword,Holy Strength,Bonesplitter", "4/4")]
    public void Animal_Friend_brings_a_squirrel_grown_by_what_else_is_attached(string worn, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Animal Friend", "{1}{G}");
        foreach (var name in worn.Split(',', StringSplitOptions.RemoveEmptyEntries)) Wear(game, name, mine);
        Wear(game, "Short Sword", Mine(game, name: "Other"));
        Declare(game, mine);
        var squirrel = Assert.Single(Tokens(game)).Id;
        Assert.Equal((size + " Green Creature Squirrel", worn == "" ? 0 : 3), (Looks(game, squirrel), Counters(game, squirrel)));
    }

    [Theory]
    [InlineData(true, true, true, 4)]
    [InlineData(false, true, true, 0)]
    [InlineData(true, false, true, 0)]
    [InlineData(true, true, false, 0)]
    public void Kosei_Penitent_Warlord_draws_for_damage_when_enchanted_equipped_and_countered(bool aura, bool sword, bool counter, int cards)
    {
        var game = Start();
        var it = Play(game, "Kosei, Penitent Warlord", "{1}{G}{G}");
        Assert.Equal("0/5", PT(game, it));
        if (aura) Wear(game, "Holy Strength", it);
        if (sword) Wear(game, "Bonesplitter", it);
        if (counter) Count(game, it, "+1/+1", 1);
        var power = Now(game, it).Power;
        Fight(game, [it]);
        Assert.Equal((cards, 20 - power), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Virtue_of_Strength_trebles_your_basic_lands()
    {
        var game = Start();
        var it = Play(game, "Virtue of Strength // Garenbrig Growth", "{5}{G}{G}");
        var (forest, island, stone) = (Put(game, "Forest"), Put(game, "Island"), Put(game, "Mind Stone"));
        Assert.Equal(("GGG", "UUU", "C"), (Makes(game, forest), Makes(game, island), Makes(game, stone)));
        var vivid = Put(game, "Savannah");
        Assert.False(For(game, Held(game, Creature("Two", cost: "{G}{G}")), ""));
        Assert.True(For(game, Held(game, Creature("One", cost: "{G}")), ""));
        Put(game, "Forest", P1);
        Turn(game, P1);
        Assert.False(For(game, Held(game, Bear, P1), "", by: P1));
        Assert.Equal("Colorless Land Forest Plains", Looks(game, vivid));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Ox")]
    [InlineData("Forest")]
    public void Garenbrig_Growth_returns_a_creature_or_land_card_and_goes_on_its_adventure(string aim)
    {
        var game = Start(new Do(aim));
        Grave(game, Creature("Ox"));
        Grave(game, "Forest");
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
        var it = Back(game, "Virtue of Strength // Garenbrig Growth", "{G}");
        Assert.Equal((aim, "Forest,Ox", Zone.Exile), (HandOf(game), Offer(game), In(game, it)));
        As(game, it, "{5}{G}{G}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Cultivator_Drone_pays_for_what_is_colorless()
    {
        var game = Start();
        var it = Play(game, "Cultivator Drone", "{2}{U}");
        Assert.Equal("2/3 Colorless Creature Drone Eldrazi", Looks(game, it));
        Assert.Equal((true, false), (For(game, Held(game, Trick("{1}", "Artifact")), ""), For(game, Held(game, Bear), "{G}")));
        var book = Put(game, "Monster Manual // Zoological Study");
        Assert.Equal((false, true), (Offered(game, book, "{G}"), Offered(game, book, "{1}{G}")));
        Assert.True(Offered(game, Put(game, "Mind Stone"), "", "draw"));
        Assert.True(For(game, Held(game, Creature("Kozilek's Kin", cost: "{C}{G}")), "{G}"));
    }

    [Fact]
    public void Secluded_Courtyard_gives_colored_mana_to_the_chosen_kind_of_creature_alone()
    {
        var game = Start();
        Say(game, "creature type", "Goblin");
        var it = PlayLand(game, "Secluded Courtyard");
        Assert.Equal("C", TapsFor(game, it));
        bool Can(string type, string cost) => For(game, Held(game, type == "Instant" ? Trick(cost, "Instant") with { Subtypes = ["Goblin"] } : Creature(type, type: type, cost: cost)), "");
        Assert.Equal((true, false, false, true), (Can("Goblin", "{R}"), Can("Bear", "{G}"), Can("Instant", "{R}"), Can("Elf", "{1}")));
        var (goblin, bird) = (Put(game, "Goblin Balloon Brigade"), Put(game, "Surveillance Phantasm"));
        Assert.Equal((true, false, true), (Offered(game, goblin), Offered(game, bird, "{3}"), Offered(game, bird, "{3}{U}")));
    }

    [Fact]
    public void Raul_Trouble_Shooter_casts_one_milled_spell_in_each_of_your_turns()
    {
        var game = Start();
        var it = Play(game, "Raul, Trouble Shooter", "{1}{U}{B}");
        var (old, theirs) = (Grave(game, Trick("{1}", "Instant", "Old")), Deck(game, "Rune:1:Instant Chant:1:Instant", P1));
        var cards = Deck(game, "Rune:1:Instant Chant:1:Instant Forest Deep:1:Instant");
        Assert.False(Playable(game, old, "{1}"));
        foreach (var _ in new[] { 1, 2, 3 })
        {
            Pay(game, it, "{T}");
            game.Emit(new Untapped(it));
        }
        Assert.Equal((true, true, false, false, false), (Playable(game, cards[0], "{1}"), Playable(game, cards[1], "{1}"), Playable(game, cards[2]), Playable(game, old, "{1}"), Playable(game, theirs[0], "{1}")));
        Assert.Equal(3, Buried(game, P1));
        As(game, cards[0], "{1}");
        Assert.False(Playable(game, cards[1], "{1}"));
        Turn(game, P1);
        Pay(game, it, "{T}");
        Assert.False(Playable(game, cards[3], "{1}"));
        Turn(game, P0);
        Assert.False(Playable(game, cards[1], "{1}"));
        game.Emit(new Untapped(it));
        var next = Deck(game, "Next:1")[0];
        Pay(game, it, "{T}");
        Assert.Equal((false, true), (Playable(game, next), Playable(game, next, "{1}")));
    }

    [Fact]
    public void Eye_of_Duskmantle_plays_what_you_surveilled_for_life()
    {
        var game = Start();
        var it = Play(game, "Eye of Duskmantle", "{5}{B}{B}");
        Assert.Equal("3/8 Flying,Lifelink", Is(game, it));
        var whisperer = Put(game, "Doom Whisperer");
        var old = Grave(game, Trick("{1}", "Instant", "Old"));
        var cards = Deck(game, "Ox:5 Forest Rune:3:Instant Deep:1");
        foreach (var _ in new[] { 1, 2 }) Pay(game, whisperer, "", "surveil");
        Assert.Equal((16, "Deep,Forest,Old,Ox,Rune"), (Life(game), GraveOf(game)));
        Assert.Equal((true, true, false), (Playable(game, cards[0]), Playable(game, cards[1]), Playable(game, old, "{1}")));
        As(game, cards[0], "");
        Land(game, cards[1]);
        Assert.Equal((11, Zone.Battlefield, Zone.Battlefield), (Life(game), In(game, cards[0]), In(game, cards[1])));
        As(game, cards[2], "");
        Assert.Equal(8, Life(game));
        Turn(game, P0);
        Assert.False(Playable(game, cards[3], "{1}"));
    }

    [Fact]
    public void Fblthp_Lost_on_the_Range_plots_from_the_top_of_the_library()
    {
        var game = Start(null, new Do("Fblthp, Lost on the Range"));
        var it = Play(game, "Fblthp, Lost on the Range", "{1}{U}{U}");
        var cards = Deck(game, "Ox:3 Forest Rune:2:Instant");
        Settle(game);
        Assert.Equal((true, false, false), (Sees(game, cards[0]), Sees(game, cards[1]), Sees(game, cards[0], P1)));
        Assert.Equal((false, false), (For(game, cards[0], "{2}", "plot"), For(game, cards[0], "{3}", "with flashback")));
        As(game, cards[0], "{3}", "plot");
        Assert.Equal((Zone.Exile, false, false), (In(game, cards[0]), For(game, cards[0], "", "plotted"), For(game, cards[1], "", "plot")));
        game.MoveToZone(cards[1], Zone.Graveyard);
        As(game, cards[2], "{2}", "plot");
        Assert.False(For(game, Held(game, Bear), "{1}{G}", "plot"));
        Turn(game, P1);
        Assert.Equal((false, false), (For(game, cards[0], "", "plotted"), For(game, game.P0().Library[0], "{9}{G}", "plot")));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
        Turn(game, P0);
        As(game, cards[0], "", "plotted");
        As(game, cards[2], "", "plotted");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, cards[0]), In(game, cards[2])));
    }

    [Fact]
    public void Archon_of_Coronation_spares_the_monarch_the_loss_of_life()
    {
        var game = Start();
        var it = Play(game, "Archon of Coronation", "{4}{W}{W}");
        Assert.Equal((P0, "5/5 Flying"), (game.State.Monarch, Is(game, it)));
        var foe = Foe(game);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((20, P0), (Life(game), game.State.Monarch));
        Gain(game, -2);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((18, P1), (Life(game), game.State.Monarch));
        Hit(game, foe, P0, 3);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal(("15:15", P0), (Lives(game), game.State.Monarch));
        Hit(game, it, P1, 5);
        Assert.Equal("15:10", Lives(game));
    }

    [Fact]
    public void Spectra_Ward_guards_from_all_colors_and_sheds_no_aura()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game);
        var pacifism = Wear(game, "Holy Strength", mine);
        var it = Play(game, "Spectra Ward", "{3}{W}{W}");
        Assert.Equal(("5/6", mine, mine), (PT(game, mine), On(game, it), On(game, pacifism)));
        Foe(game, 1, 9);
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,P0,P1", Offer(game, who: P1));
        Cast(game, "Shock");
        Assert.Equal("Foe,P0,P1", Offer(game));
        var (green, grey) = (Id(game, "Foe"), Foe(game, 1, 1, "Grey", cost: "{2}"));
        Declare(game, mine);
        Assert.Equal("Grey", Blocks(game, (green, mine), (grey, mine)));
        Hit(game, green, mine, 3);
        Assert.Equal(0, Damage(game, mine));
        Hit(game, grey, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Benevolent_Blessing_protects_from_a_color_but_keeps_your_own_attachments()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Mine(game);
        var (ours, theirs, sword) = (Wear(game, "Firebreathing", mine), Wear(game, "Firebreathing", mine, P1), Wear(game, "Short Sword", mine));
        Say(game, "color", "Red");
        Turn(game, P1);
        var it = Play(game, "Benevolent Blessing", "{1}{W}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, ours, theirs, sword, it));
        Foe(game, 1, 9);
        Cast(game, "Shock", P1);
        Assert.Equal("Foe,P0,P1", Offer(game, who: P1));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(("Foe,Mine", "6/6"), (Offer(game, who: P1), PT(game, mine)));
    }

    [Theory]
    [InlineData("yes", 14, "Nil")]
    [InlineData("no", 17, "Mine,Nil")]
    public void Silverquill_the_Disputant_gives_your_spells_casualty(string may, int life, string left)
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Silverquill, the Disputant", "{2}{W}{B}");
        Assert.Equal("4/4 Flying,Vigilance", Is(game, it));
        Mine(game, 1, 1);
        Mine(game, 0, 1, "Nil");
        Say(game, "Casualty", may);
        As(game, "Lava Spike", "{R}");
        Assert.Equal((life, left + ",Silverquill, the Disputant"), (Life(game, P1), Board(game)));
        if (may == "yes") Assert.Equal("Mine,Silverquill, the Disputant", Offers(game).First(x => x.Contains("Mine")));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Nil"));
    }

    [Fact]
    public void Silverquill_the_Disputant_gives_casualty_to_no_creature_spell_and_none_of_theirs()
    {
        var game = Start(null, new Do("P0"));
        Put(game, "Silverquill, the Disputant");
        Mine(game, 1, 1);
        Foe(game);
        As(game, Bear, "{1}{G}");
        Turn(game, P1);
        As(game, "Lava Spike", "{R}", by: P1);
        Assert.Equal((17, "Mine,Silverquill, the Disputant,Test Bear", "Foe"), (Life(game), Board(game), Board(game, P1)));
    }

    [Fact]
    public void Toby_Beastie_Befriender_brings_a_beast_afraid_to_be_alone_and_four_tokens_fly()
    {
        var game = Start();
        var it = Play(game, "Toby, Beastie Befriender", "{2}{W}");
        Assert.Equal(("1/1", "4/4 White Creature Beast"), (PT(game, it), Made(game)));
        var beast = Tokens(game)[0].Id;
        Assert.Equal("", Declare(game, beast));
        Go(game, Step.Main2);
        Assert.Equal("Toby, Beastie Befriender,Beast", Declare(game, beast, it));
        Strike(game);
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (beast, foe)));
        Strike(game);
        foreach (var _ in new[] { 1, 2 }) Token(game);
        Put(game, Thing("Gem", "", "Artifact") with { IsToken = true }, P0);
        Assert.False(Has(game, beast, "Flying"));
        var fourth = Token(game);
        var theirs = Token(game, P1);
        Assert.Equal((true, true, false, false), (Has(game, beast, "Flying"), Has(game, fourth, "Flying"), Has(game, it, "Flying"), Has(game, theirs, "Flying")));
    }

    [Theory]
    [InlineData(false, "{1}{G}", "3/3", false)]
    [InlineData(true, "{1}{G}", "5/5", false)]
    [InlineData(false, "{1}{R}", "3/3", true)]
    [InlineData(true, "{R}{G}", "5/5", true)]
    public void Tenza_Godos_Maul_favors_legends_and_the_red(bool legend, string cost, string size, bool trample)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Tenza, Godo's Maul", "{3}");
        var mine = Put(game, legend ? Legend("Mine", cost) : Creature("Mine", cost: cost), P0);
        Pay(game, it, "{1}", "equip");
        Assert.Equal((size, trample), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData(10, "4/4", false)]
    [InlineData(9, "7/7", true)]
    public void Anya_Merciless_Angel_grows_as_an_opponent_falls_below_half(int life, string size, bool hard)
    {
        var game = Start();
        var it = Play(game, "Anya, Merciless Angel", "{3}{R}{W}");
        Gain(game, -15);
        Assert.Equal("4/4 Flying", Is(game, it));
        Gain(game, life - 20, P1);
        Assert.Equal((size, hard), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Ruric_Thar_Magecrusher_has_hexproof_until_they_deal_combat_damage()
    {
        var game = Start(null, new Do("Ruric Thar, Magecrusher"));
        var it = As(game, "Ruric Thar, Magecrusher", "{5}{G}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("7/7 Hexproof,Reach,Trample,Vigilance", string.Join(" ", PT(game, it), string.Join(",", Kw(game, it).Split(',').Order())));
        Hit(game, it, P1, 1, combat: false);
        Cast(game, "Shock", P1);
        Assert.Equal(("P0,P1", true), (Offer(game, who: P1), Has(game, it, "Hexproof")));
        var twin = Put(game, "Ruric Thar, Magecrusher", P1);
        Fight(game, [it]);
        Assert.Equal((false, true), (Has(game, it, "Hexproof"), Has(game, twin, "Hexproof")));
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Lifecraft_Engine_makes_vehicles_of_the_chosen_kind_and_leads_it()
    {
        var game = Start(new Do("Driver|Other"));
        Say(game, "creature type", "Goblin");
        var it = Play(game, "Lifecraft Engine", "{3}");
        var (goblin, bear, foe) = (Mine(game, type: "Goblin"), Mine(game, name: "Other"), Foe(game, type: "Goblin"));
        var cart = Put(game, "Sky Skiff");
        Mine(game, 3, 3, "Driver");
        Mine(game, 1, 1, "Mate");
        Assert.Equal(("Colorless Artifact Vehicle", "3/3 2/2 2/2"), (Looks(game, it), PTs(game, goblin, bear, foe)));
        Pay(game, it, "", "crew");
        Assert.Equal("4/4 Colorless Artifact Creature Goblin Vehicle", Looks(game, it));
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, cart));
        Say(game, "", "Mate");
        Pay(game, cart, "", "crew");
        Assert.Equal("3/4 Colorless Artifact Creature Goblin Vehicle", Looks(game, cart));
    }

    [Fact]
    public void Coat_of_Arms_grows_every_creature_for_each_other_of_its_kinds()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Goblin Warrior"), Foe(game, type: "Goblin Warrior"), Mine(game, type: "Goblin Shaman"), Mine(game, type: "Elf Shaman"), Foe(game, type: "Bear"), Mine(game, type: "Warrior")];
        Play(game, "Coat of Arms", "{5}");
        Assert.Equal("5/5 5/5 5/5 3/3 2/2 4/4", PTs(game, all));
        Mine(game, type: "Sliver", keywords: "Changeling");
        Assert.Equal("6/6 6/6 6/6 4/4 3/3 5/5", PTs(game, all));
    }

    [Theory]
    [InlineData(7, "3/2")]
    [InlineData(8, "5/3")]
    public void Mind_Carver_is_sharper_against_a_graveyard_of_eight(int buried, string size)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        for (var i = 0; i < buried; i++) Grave(game, Trick(), P1);
        for (var i = 0; i < 9; i++) Grave(game, Trick());
        var it = Play(game, "Mind Carver", "{B}");
        Assert.Equal((mine, size), (On(game, it), PT(game, mine)));
        Say(game, "", "Other");
        Pay(game, it, "{2}{B}", "equip");
        Assert.Equal((other, "2/2"), (On(game, it), PT(game, mine)));
    }

    [Fact]
    public void Precipitous_Drop_ventures_and_falls_deeper_after_a_dungeon()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        Play(game, "Precipitous Drop", "{2}{B}");
        Assert.Equal((1, 0, "7/7"), (game.P0().DungeonRoom, game.State.Player(P1).DungeonRoom, PT(game, foe)));
        game.Emit(new DungeonCompleted(P1));
        Assert.Equal("7/7", PT(game, foe));
        game.Emit(new DungeonCompleted(P0));
        Assert.Equal("4/4", PT(game, foe));
    }

    [Fact]
    public void Relic_Axe_is_better_in_a_warriors_hand()
    {
        var game = Start(new Do("Mine"));
        var (mine, warrior) = (Mine(game), Mine(game, name: "Other", type: "Human Warrior"));
        var it = Play(game, "Relic Axe", "{2}");
        Assert.Equal((mine, "3/3"), (On(game, it), PT(game, mine)));
        Say(game, "", "Other");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("2/2", "4/3"), (PT(game, mine), PT(game, warrior)));
    }

    [Fact]
    public void Sword_of_the_Squeak_counts_your_creatures_of_base_power_or_toughness_one_and_jumps_to_rodents()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Sword of the Squeak", "{2}");
        var (mine, small) = (Mine(game), Mine(game, 1, 4, "Small"));
        Mine(game, 5, 1, "Thin");
        Mine(game, 1, 1, "Tiny");
        Foe(game, 1, 1);
        Count(game, small, "+1/+1", 2);
        Pay(game, it, "{2}", "equip");
        Assert.Equal("5/5", PT(game, mine));
        Say(game, "", "no");
        var mouse = Come(game, Body("Mouse", 2, 2, "Mouse Scout"));
        Assert.Equal(mine, On(game, it));
        Say(game, "", "yes");
        Come(game, Body("Ape", 2, 2, "Ape"));
        Come(game, Body("TheirRat", 2, 2, "Rat"), P1);
        Assert.Equal(mine, On(game, it));
        foreach (var type in new[] { "Hamster", "Mouse", "Rat", "Squirrel" })
            Assert.Equal(Come(game, Body(type, 2, 2, type)), On(game, it));
        Assert.Equal(Zone.Battlefield, In(game, mouse));
    }

    [Theory]
    [InlineData("Guan Yu, Sainted Warrior", "4/6")]
    [InlineData("Zhang Fei, Fierce Warrior", "4/6")]
    [InlineData("Zhang Fei, Fierce Warrior|Guan Yu, Sainted Warrior", "4/6")]
    [InlineData("Soul Warden", "2/4")]
    public void Liu_Bei_Lord_of_Shu_is_stronger_beside_a_sworn_brother(string beside, string size)
    {
        var game = Start();
        var it = Play(game, "Liu Bei, Lord of Shu", "{3}{W}{W}");
        Put(game, "Guan Yu, Sainted Warrior", P1);
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Horsemanship")));
        foreach (var name in beside.Split('|')) Put(game, name);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void The_Muckslinger_Gang_grows_your_idle_creatures_and_your_creature_cards_everywhere()
    {
        var game = Start();
        var it = Play(game, "The Muckslinger Gang", "{1}{B}{R}{G}");
        var (mine, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        Assert.Equal("3/3 5/5 5/5 2/2", PTs(game, it, mine, idle, foe));
        foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Library, Zone.Exile })
            Assert.Equal("5/5 2/2", PTs(game, Put(game, Creature("Card"), P0, zone), Put(game, Creature("Card"), P1, zone)));
        var spell = As(game, Creature("Cast"), "{1}{G}", settle: false);
        Assert.Equal("5/5", PT(game, spell));
        Settle(game);
        Declare(game, mine);
        Assert.Equal("2/2 5/5", PTs(game, mine, idle));
        Strike(game);
        Assert.Equal("5/5", PT(game, mine));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (idle, foe));
        Assert.Equal("2/2", PT(game, idle));
    }

    [Fact]
    public void Encroaching_Mycosynth_makes_artifacts_of_all_your_nonland_permanents_spells_and_cards()
    {
        var game = Start();
        Play(game, "Encroaching Mycosynth", "{3}{U}");
        bool Made(ObjectId id) => Now(game, id).Types.Contains("Artifact");
        Assert.Equal((true, true, false, false), (Made(Mine(game)), Made(Charm(game)), Made(Foe(game)), Made(Put(game, "Forest"))));
        foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Library, Zone.Exile })
            Assert.Equal((true, false, false, false), (Made(Put(game, Creature("Card"), P0, zone)), Made(Put(game, Trick(), P0, zone)), Made(Put(game, "Forest", P0, zone)), Made(Put(game, Creature("Card"), P1, zone))));
        var spell = As(game, Creature("Cast"), "{1}{G}", settle: false);
        Assert.Equal((true, true), (Made(spell), Now(game, spell).Types.Contains("Creature")));
        Settle(game);
        Cast(game, "Shatter", P1);
        Assert.DoesNotContain("Foe", Offer(game, who: P1));
        Assert.Contains("Mine", Offer(game, who: P1));
    }

    [Fact]
    public void Unable_to_Scream_makes_a_plain_toy()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 4, keywords: "Flying Trample");
        Count(game, foe, "+1/+1", 1);
        var pinger = Foe(game, name: "Other", keywords: "Flying");
        Play(game, "Unable to Scream", "{U}");
        Assert.Equal(("1/3 Green Artifact Creature Bear Toy", "1/3", "2/2 Flying"), (Looks(game, foe), Is(game, foe), Is(game, pinger)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unable_to_Scream_holds_a_face_down_creature_down(bool worn)
    {
        var game = Start();
        var it = Way(game, "Echo Tracer", "{3}", "face down");
        var aura = Wear(game, "Unable to Scream", it);
        Assert.Equal("0/2 Colorless Artifact Creature Toy", Looks(game, it));
        if (!worn) Dies(game, aura);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(!worn, game.LegalActions(P0).OfType<TurnFaceUp>().Any());
    }

    [Fact]
    public void Spark_Rupture_turns_planeswalkers_into_creatures_of_their_loyalty()
    {
        var game = Start();
        Top(game, Creature("Ox"));
        var jace = Walker(game, "Jace Beleren", 3);
        Play(game, "Spark Rupture", "{2}{W}");
        Assert.Equal(("Ox", "3/3 Blue Creature"), (HandOf(game), Looks(game, jace)));
        Assert.Empty(Ways(game, jace));
        Hit(game, Stone(game), jace, 2);
        Assert.Equal((3, 2, "3/3"), (Loyalty(game, jace), Damage(game, jace), PT(game, jace)));
        Count(game, jace, "loyalty", 2);
        Assert.Equal("5/5", PT(game, jace));
        var garruk = Cast(game, "Garruk Wildspeaker", P0);
        Assert.Equal("3/3 Green Creature", Looks(game, garruk));
        Dies(game, Id(game, "Spark Rupture"));
        Assert.Equal(("Blue Planeswalker Jace", 2), (Looks(game, jace), Ways(game, jace).Count));
    }

    [Fact]
    public void Dan_Lewis_wields_any_artifact_as_a_weapon()
    {
        var game = Start(new Do("Mine"));
        Play(game, "Dan Lewis", "{1}{R}");
        var (mine, stone, sword, golem, theirs) = (Mine(game), Stone(game), Put(game, "Bonesplitter"), Put(game, Golem(), P0), Stone(game, P1));
        Assert.Equal(("Colorless Artifact Equipment", "Colorless Artifact"), (Looks(game, stone), Looks(game, theirs)));
        Assert.DoesNotContain("Equipment", Now(game, golem).Subtypes);
        Pool(game, "{1}");
        Assert.Equal((0, 1), (Abilities(game, golem).Count, Abilities(game, sword).Count));
        Pay(game, stone, "{1}", "equip");
        Assert.Equal((mine, "3/2"), (On(game, stone), PT(game, mine)));
        Pay(game, sword, "{1}", "equip");
        Assert.Equal("5/2", PT(game, mine));
        Dies(game, Id(game, "Dan Lewis"));
        Assert.Equal((null, "4/2"), (On(game, stone), PT(game, mine)));
    }

    static CardDefinition Golem() => Body("Golem", 3, 3, "Golem", "{3}") with { Types = ["Artifact", "Creature"] };

    [Fact]
    public void Serra_Bestiary_cages_a_creature_and_its_tap_abilities()
    {
        var game = Start(new Do("Prodigal Pyromancer"));
        var (pinger, elf) = (Put(game, "Prodigal Pyromancer", P1), Put(game, "Llanowar Elves", P1));
        var it = Play(game, "Serra Bestiary", "{W}{W}");
        var (seer, mine) = (Put(game, "Viscera Seer", P1), Mine(game));
        Assert.False(Offered(game, pinger, by: P1));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (pinger, mine)));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("Viscera Seer", Declare(game, pinger, seer));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.Equal("G", TapsFor(game, elf));
        foreach (var id in new[] { elf, seer }) Wear(game, "Serra Bestiary", id);
        Assert.Equal(("", true), (TapsFor(game, elf), Offered(game, seer, by: P1)));
    }

    [Theory]
    [InlineData("{W}{W}", "yes", Zone.Battlefield)]
    [InlineData("{W}{W}", "no", Zone.Graveyard)]
    [InlineData("{W}", "yes", Zone.Graveyard)]
    public void Serra_Bestiary_costs_two_white_each_upkeep(string mana, string may, Zone zone)
    {
        var game = Start();
        foreach (var _ in Symbols(mana)) Put(game, "Plains");
        var it = Wear(game, "Serra Bestiary", Foe(game));
        Begin(game, Step.Upkeep, P1);
        Say(game, "", may);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, zone == Zone.Battlefield ? 2 : 0), (In(game, it), game.State.Battlefield.Count(x => x.Tapped && x.Controller == P0)));
    }

    [Fact]
    public void Kaldra_Compleat_arms_a_germ_that_exiles_what_it_fights()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Kaldra Compleat", "{7}");
        var germ = Tokens(game).Single().Id;
        Assert.Equal(("5/5 Black Creature Germ Phyrexian", germ, true), (Looks(game, germ), On(game, it), Has(game, it, "Indestructible")));
        Assert.Equal("FirstStrike,Haste,Indestructible,Trample", Kw(game, germ));
        var (foe, other) = (Foe(game, 2, 9), Foe(game, name: "Other"));
        Hit(game, germ, other, 1);
        Fight(game, [germ], (foe, germ));
        Assert.Equal((Zone.Exile, Zone.Battlefield, 20), (In(game, foe), In(game, other), Life(game, P1)));
        var mine = Mine(game);
        Go(game, Step.Main2);
        Pay(game, it, "{7}", "equip");
        Assert.Equal((mine, "7/7", Zone.Graveyard), (On(game, it), PT(game, mine), game.State.Objects.ContainsKey(germ) ? In(game, germ) : Zone.Graveyard));
    }

    [Fact]
    public void Indrik_Umbra_draws_every_able_blocker_and_takes_the_first_death()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Indrik Umbra", "{4}{G}{W}");
        Assert.Equal("6/6 FirstStrike", Is(game, mine));
        var (foe, two, tired) = (Foe(game), Foe(game, name: "Two"), Foe(game, name: "Tired"));
        Tire(game, tired);
        Declare(game, mine);
        Assert.Equal("Foe,Two", Blocks(game));
        Strike(game);
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 0, "2/2"), (In(game, mine), In(game, it), Damage(game, mine), PT(game, mine)));
        Assert.Contains(Zone.Graveyard, new[] { In(game, foe), In(game, two) });
    }

    [Fact]
    public void Ori_Keeper_of_Songs_sings_for_good_once_there_are_three_legends_or_artifacts()
    {
        var game = Start();
        var it = Play(game, "Ori, Keeper of Songs", "{2}{W}");
        var one = Stone(game);
        Stone(game, P1);
        Settle(game);
        Assert.Equal("3/3 Storied", Is(game, it));
        var two = Stone(game);
        Settle(game);
        Assert.Equal("4/3 Vigilance", Is(game, it).Replace("Storied,", "").Replace(",Storied", ""));
        Dies(game, one);
        Dies(game, two);
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("Ox|Elk", "7/5", "Elk,Ox", "Imp,Trick")]
    [InlineData("Ox", "5/1", "Ox", "Elk,Imp,Trick")]
    public void Sutured_Ghoul_is_sewn_from_the_creature_cards_it_exiles(string picks, string size, string exiled, string grave)
    {
        var game = Start();
        foreach (var card in new[] { Creature("Ox", 5, 1), Creature("Elk", 2, 4), Creature("Imp", 1, 1), Trick() }) Grave(game, card);
        Grave(game, Creature("Theirs"), P1);
        Say(game, "", picks);
        var held = Held(game, "Sutured Ghoul");
        Assert.Equal("0/0", PT(game, held));
        var it = As(game, held, "{4}{B}{B}{B}");
        Assert.Equal((size, exiled, grave, "Elk,Imp,Ox", true), (PT(game, it), ExileOf(game), GraveOf(game), Offer(game), Has(game, it, "Trample")));
    }

    [Fact]
    public void Sutured_Ghoul_falls_apart_when_nothing_is_exiled()
    {
        var game = Start();
        Grave(game, Creature("Ox"));
        Say(game, "", "");
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Sutured Ghoul", "{4}{B}{B}{B}")));
    }

    [Fact]
    public void Angry_Mob_rages_over_their_swamps_in_your_turn()
    {
        var game = Start();
        foreach (var _ in new[] { 1, 2, 3 }) Put(game, "Swamp", P1);
        var it = Play(game, "Angry Mob", "{2}{W}{W}");
        Tire(game, Put(game, "Swamp"));
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("P0", 2, 1)]
    [InlineData("P1", 1, 2)]
    public void Shadow_of_the_Second_Sun_gives_the_enchanted_player_a_second_beginning(string whom, int mine, int theirs)
    {
        var game = Start(new Do(whom));
        Play(game, "Shadow of the Second Sun", "{4}{U}{U}");
        game.Emit(new StepBegan(Step.End, P0));
        foreach (var (who, times) in new[] { (P1, theirs), (P0, mine) })
        {
            var cards = Hand(game, who);
            Plays(game, who, []);
            Assert.Equal((times, times, times, 1, times), (game.StepsBegunThisTurn(Step.Untap), game.StepsBegunThisTurn(Step.Upkeep), game.StepsBegunThisTurn(Step.Draw), game.StepsBegunThisTurn(Step.End), Hand(game, who) - cards));
            var steps = string.Join(",", game.Log.OfType<StepBegan>().Select(x => x.Step).TakeLast(6 + times));
            Assert.EndsWith(times == 2 ? "Main2,Untap,Upkeep,Draw,End,Cleanup" : "Main2,End,Cleanup", steps.Replace(",Cleanup", "") + ",Cleanup");
        }
    }

    [Fact]
    public void Hulkling_Young_Avenger_takes_the_shape_of_another_creature_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Hulkling, Young Avenger", "{2}{R}{R}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var (foe, other) = (Foe(game, 1, 7, keywords: "Trample"), Foe(game, 1, 7, "Other", "Elf", "{1}{U}", "Vigilance"));
        As(game, Bear, "{1}{G}");
        Assert.Equal("4/4 Red Creature Hero Kree Skrull", Looks(game, it));
        Spell(game, "{1}");
        Assert.Equal(("4/4 Green Creature Bear", "4/4 Flying,Trample", "Hulkling, Young Avenger"), (Looks(game, it), Is(game, it), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
        Say(game, "", "Other");
        Spell(game, "{1}");
        Assert.Equal(("4/4 Blue Creature Elf", "4/4 Flying,Vigilance"), (Looks(game, it), Is(game, it)));
        Assert.Equal("Foe,Other,Test Bear", Offer(game));
        Turn(game, P1);
        Assert.Equal("4/4 Red Creature Hero Kree Skrull", Looks(game, it));
    }

    [Fact]
    public void Hulkling_Young_Avenger_may_stay_who_he_is()
    {
        var game = Start();
        var it = Put(game, "Hulkling, Young Avenger");
        Foe(game);
        Say(game, "", "");
        Spell(game, "{1}");
        Assert.Equal("4/4 Red Creature Hero Kree Skrull", Looks(game, it));
    }

    [Fact]
    public void Afterburner_Expert_comes_back_for_any_exhaust_ability_of_yours()
    {
        var game = Start();
        var it = Play(game, "Afterburner Expert", "{2}{G}");
        var (dead, theirs) = (Grave(game, "Afterburner Expert"), Grave(game, "Afterburner Expert", P1));
        Pay(game, it, "{2}{G}{G}", "counters", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 0), (In(game, dead), In(game, theirs), Counters(game, it)));
        Settle(game);
        Assert.Equal((2, "6/4", false), (Counters(game, it), PT(game, it), Offered(game, it, "{2}{G}{G}")));
    }

    [Fact]
    public void Echo_Tracer_turned_up_returns_a_creature()
    {
        var game = Start(new Do("Foe"));
        var (foe, _) = (Foe(game), Mine(game));
        var it = Way(game, "Echo Tracer", "{3}", "face down");
        Assert.Equal((Zone.Battlefield, "2/2 Colorless Creature"), (In(game, foe), Looks(game, it)));
        Unmask(game, it, "{2}{U}");
        Assert.Equal((Zone.Hand, "2/2 Blue Creature Human Wizard", "Echo Tracer,Foe,Mine"), (In(game, foe), Looks(game, it), Offer(game)));
        Play(game, "Echo Tracer", "{2}{U}");
        Assert.Equal("Echo Tracer,Foe,Mine", Offer(game));
    }

    [Fact]
    public void Charmbreaker_Devils_give_back_a_spell_each_upkeep_and_rage_over_spells()
    {
        var game = Start();
        var it = Play(game, "Charmbreaker Devils", "{5}{R}");
        foreach (var card in new[] { Trick(type: "Instant", name: "Rune"), Trick(name: "Rite"), Creature("Ox"), Trick(type: "Artifact", name: "Gem") }) Grave(game, card);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 3), (Hand(game), Buried(game)));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Rite,Rune", "Ox,Gem", "4/4"), (HandOf(game), string.Join(",", GraveOf(game).Split(',').OrderByDescending(x => x)), PT(game, it)));
        Go(game, Step.Main1);
        Spell(game, "{1}");
        Assert.Equal("8/4", PT(game, it));
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal("8/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void It_That_Betrays_takes_what_the_opponent_sacrifices()
    {
        var game = Start();
        var it = Play(game, "It That Betrays", "{12}");
        Foe(game);
        Token(game, P1);
        Stone(game, P1);
        Say(game, "", "Foe|Tok", P1);
        Declare(game, it);
        Assert.Equal(("Foe,It That Betrays", "Stone"), (Board(game), Board(game, P1)));
        Assert.Equal(P1, game.State.Object(Id(game, "Foe")).Owner);
        var seer = Put(game, "Viscera Seer", P1);
        Turn(game, P1);
        Use(game, seer, by: P1);
        Assert.Equal((Zone.Battlefield, P0), (In(game, seer), Whose(game, seer)));
    }

    [Theory]
    [InlineData("P0", "x2", "x0", 0, 1)]
    [InlineData("P1", "x0", "x2", 1, 0)]
    public void Gluntch_the_Bestower_gives_counters_to_one_player_and_a_card_to_the_other(string first, string mine, string theirs, int cards, int their)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Gluntch, the Bestower", "{1}{G}{W}");
        Assert.Equal("0/5 Flying", Is(game, it));
        Mine(game);
        Foe(game);
        Foe(game, name: "Big");
        Say(game, "Choose one", first == "P0" ? "#0" : "#1");
        Say(game, "", "Foe", P1);
        Turn(game, P1, Step.End);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.End);
        Assert.Contains(Of(game).Asked.OfType<ChooseOne>(), x => x.Options is ["You put 2 +1/+1 counters, opponent: draw a card", "Opponent: put 2 +1/+1 counters, you draw a card"]);
        Shows(game, $"Mine {mine}; Foe {theirs}; Big x0; hand {cards}; their hand {their}; tokens 0; their tokens 0");
        Assert.Contains(first == "P0" ? "Gluntch, the Bestower,Mine" : "Big,Foe", Offers(game, first == "P0" ? P0 : P1));
    }

    [Theory]
    [InlineData("#0", "Tok", "20:15", 0)]
    [InlineData("#1", "Foe,Tok", "20:13", 2)]
    public void Damocles_Base_Sword_of_Kang_puts_whom_it_hits_before_a_villainous_choice(string choice, string left, string lives, int cards)
    {
        var game = Start();
        var it = Play(game, "Damocles Base, Sword of Kang", "{4}{B}");
        Mine(game, 3, 3);
        Foe(game);
        Token(game, P1);
        Pay(game, it, "", "crew");
        Assert.Equal("5/5 Crew,Deathtouch,Flying", Is(game, it));
        Say(game, "", choice, P1);
        Fight(game, [it]);
        Assert.Equal((left, lives, cards), (Board(game, P1), Lives(game), Hand(game)));
        if (choice == "#0") return;
        Assert.DoesNotContain(Of(game).Asked, x => x is ChooseOne);
    }

    [Theory]
    [InlineData(3, "Two")]
    [InlineData(2, "Mine")]
    public void Odric_Master_Tactician_orders_the_blocks_when_he_leads_three_others(int others, string blocked)
    {
        var game = Start();
        var it = Play(game, "Odric, Master Tactician", "{2}{W}{W}");
        Assert.Equal("3/4 FirstStrike", Is(game, it));
        ObjectId[] band = [.. new[] { "Mine", "Two", "Three" }.Take(others).Select(x => Mine(game, name: x))];
        var (foe, next) = (Foe(game), Foe(game, name: "Next"));
        Declare(game, [it, .. band]);
        Blocking(game, [(foe, band[1])], [(foe, band[0]), (next, band[0])]);
        Assert.Equal((blocked, others == 2), (game.State.Object(game.State.Object(foe).Blocking.Value).Card.Name, game.State.Object(next).Blocking is not null));
    }

    [Theory]
    [InlineData("sacrifice", "Big", "C1,C2,C3", 20)]
    [InlineData("discard", "Big,Foe", "C2", 20)]
    [InlineData("loses 5", "Big,Foe", "C1,C2,C3", 15)]
    public void Vindictive_Lich_does_one_thing_to_one_opponent(string mode, string board, string hand, int life)
    {
        var game = Start();
        var it = Play(game, "Vindictive Lich", "{3}{B}");
        Foe(game);
        Foe(game, name: "Big");
        foreach (var name in new[] { "C1", "C2", "C3" }) Junk(game, P1, name);
        Say(game, "", mode);
        Say(game, "", "Foe|C1|C3", P1);
        Dies(game, it);
        Assert.Equal((board, hand, life, 20), (Board(game, P1), HandOf(game, P1), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(3, false, Zone.Hand)]
    [InlineData(4, false, Zone.Battlefield)]
    [InlineData(4, true, Zone.Hand)]
    public void Sage_Eye_Avengers_send_home_a_weaker_creature_as_they_attack(int power, bool spell, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Sage-Eye Avengers", "{4}{U}{U}");
        var foe = Foe(game, power, 5);
        if (spell) Spell(game, "{1}");
        Assert.Equal(spell ? "5/6" : "4/5", PT(game, it));
        Declare(game, it);
        Assert.Equal((zone, "Foe,Sage-Eye Avengers"), (In(game, foe), Offer(game)));
    }

    [Fact]
    public void Sage_Eye_Avengers_may_leave_it_there()
    {
        var game = Start(new Do("Foe", yes: false));
        var foe = Foe(game);
        Declare(game, Put(game, "Sage-Eye Avengers"));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("{1}{W}", false, true, Zone.Battlefield)]
    [InlineData("{1}{B}", true, true, Zone.Graveyard)]
    [InlineData("{1}{B}", false, false, Zone.Battlefield)]
    [InlineData("{1}{G}", true, true, Zone.Battlefield)]
    public void Deathbringer_Liege_taps_for_white_and_kills_the_tapped_for_black(string cost, bool tapped, bool after, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var it = As(game, "Deathbringer Liege", "{2}{W}{B}{W}");
        var (white, both, green, foe, theirs) = (Mine(game, cost: "{W}"), Mine(game, name: "Both", cost: "{W}{B}"), Mine(game, name: "Green"), Foe(game), Foe(game, name: "Theirs", cost: "{W}"));
        Assert.Equal("3/4 3/3 4/4 2/2 2/2", PTs(game, it, white, both, green, theirs));
        if (tapped) Tire(game, foe);
        Spell(game, cost);
        Assert.Equal((after, zone), (Tapped(game, foe) || In(game, foe) == Zone.Graveyard, In(game, foe)));
        if (cost != "{1}{B}" || tapped) return;
        Spell(game, "{1}{W}", by: P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("grave", "Ox", true)]
    [InlineData("their grave", "Ox", true)]
    [InlineData("field", "Ox", true)]
    [InlineData("token", "Ox", false)]
    [InlineData("exile", "Ox", false)]
    [InlineData("grave", "Elk", false)]
    public void Bazaar_of_Wonders_counters_a_spell_whose_name_is_known(string where, string name, bool countered)
    {
        var game = Start();
        Grave(game, Creature("Old"));
        Grave(game, Creature("Old"), P1);
        Play(game, "Bazaar of Wonders", "{3}{U}{U}");
        Assert.Equal(("Old", "Old", 0), (ExileOf(game), ExileOf(game, P1), Buried(game)));
        var card = Creature(name);
        if (where == "token") Put(game, card with { IsToken = true }, P1);
        else Put(game, card, where == "their grave" ? P1 : P0, where switch { "field" => Zone.Battlefield, "exile" => Zone.Exile, _ => Zone.Graveyard });
        Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, In(game, As(game, Creature("Ox"), "{1}{G}")));
    }

    [Fact]
    public void Bazaar_of_Wonders_counters_theirs_too_and_yields_to_a_new_world()
    {
        var game = Start();
        var it = Put(game, "Bazaar of Wonders");
        Mine(game, name: "Ox");
        Turn(game, P1);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, As(game, Creature("Ox"), "{1}{G}", by: P1)), In(game, As(game, Creature("Elk"), "{1}{G}", by: P1))));
        Put(game, Thing("Realm", "{1}", "Enchantment") with { Supertypes = ["World"] }, P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("none", 5)]
    [InlineData("attacked", 7)]
    [InlineData("blocked", 7)]
    [InlineData("idle attack", 5)]
    public void Wiitigo_grows_when_it_fought_since_your_last_upkeep_and_shrinks_otherwise(string what, int counters)
    {
        var game = Start();
        var it = Play(game, "Wiitigo", "{3}{G}{G}{G}");
        Assert.Equal((6, "6/6"), (Counters(game, it), PT(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(5, Counters(game, it));
        Count(game, it, "+1/+1", 1);
        var foe = Foe(game, 0, 9);
        Go(game, Step.Main1);
        if (what == "attacked") Fight(game, [it], (foe, it));
        if (what == "idle attack") Fight(game, [it]);
        game.Emit(new Untapped(it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(6, Counters(game, it));
        Go(game, Step.Main1);
        if (what == "blocked") Fight(game, [foe], (it, foe));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(counters, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(counters - 1, Counters(game, it));
    }

    [Theory]
    [InlineData("Ox", "yes", Zone.Hand)]
    [InlineData("Ox", "no", Zone.Graveyard)]
    [InlineData("Ox|Trick", "yes", Zone.Hand)]
    [InlineData("Trick|Ox", "yes", Zone.Graveyard)]
    [InlineData("", "yes", Zone.Graveyard)]
    public void Krovikan_Horror_returns_from_under_a_creature_card(string above, string may, Zone zone)
    {
        var game = Start();
        Grave(game, Creature("Below"));
        var it = Grave(game, "Krovikan Horror");
        foreach (var name in above.Split('|', StringSplitOptions.RemoveEmptyEntries)) Grave(game, name == "Ox" ? Creature(name) : Trick());
        Say(game, "", may);
        Turn(game, P1, Step.End);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Krovikan_Horror_throws_creatures()
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Krovikan Horror", "{3}{B}");
        var mine = Mine(game);
        Pay(game, it, "{1}");
        Assert.Equal((19, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, mine), In(game, it)));
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Last().Source);
    }

    [Theory]
    [InlineData("yes", "4/4", false, 1)]
    [InlineData("no", "4/4", true, 0)]
    public void Fanatic_of_Xenagos_is_paid_tribute_or_hurries(string tribute, string size, bool haste, int counters)
    {
        var game = Start();
        Say(game, "", tribute, P1);
        var it = Play(game, "Fanatic of Xenagos", "{1}{R}{G}");
        Assert.Equal((size, haste, counters, true), (PT(game, it), Has(game, it, "Haste"), Counters(game, it), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal((counters == 1 ? "4/4" : "3/3", false), (PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Pelt_Collector_learns_from_stronger_creatures_that_come_and_go()
    {
        var game = Start();
        var it = Play(game, "Pelt Collector", "{G}");
        Come(game, Creature("Equal", 1, 1));
        Come(game, Creature("Theirs", 5, 5), P1);
        Assert.Equal(0, Counters(game, it));
        var two = Come(game, Creature("Two", 2, 2));
        Assert.Equal(1, Counters(game, it));
        Dies(game, two);
        Assert.Equal(1, Counters(game, it));
        var three = Come(game, Creature("Three", 3, 3));
        Assert.Equal((2, false), (Counters(game, it), Has(game, it, "Trample")));
        game.Emit(new CountersChanged(three, "+1/+1", 3));
        Dies(game, three);
        Assert.Equal((3, true, "4/4"), (Counters(game, it), Has(game, it, "Trample"), PT(game, it)));
    }

    [Fact]
    public void Pelt_Collector_grows_once_for_two_bears_at_the_same_time()
    {
        var game = Start();
        var (one, two) = (Mine(game), Mine(game, name: "Two"));
        var it = Put(game, "Pelt Collector");
        game.CheckStateAndTriggers();
        game.MoveToZone(one, Zone.Graveyard);
        game.MoveToZone(two, Zone.Graveyard);
        Settle(game);
        Assert.Equal((1, false), (Counters(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(0, "2/2", 2)]
    [InlineData(4, "3/3", 7)]
    public void Septic_Rats_bite_harder_when_the_defender_is_poisoned(int before, string size, int after)
    {
        var game = Start();
        var it = Play(game, "Septic Rats", "{1}{B}{B}");
        if (before > 0) game.Emit(new PoisonChanged(P1, before));
        Declare(game, it);
        Assert.Equal(size, PT(game, it));
        Strike(game);
        Assert.Equal((after, 20), (Poison(game, P1), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Portcullis_shuts_out_every_creature_after_the_second_until_it_leaves()
    {
        var game = Start();
        var it = Play(game, "Portcullis", "{4}");
        var (one, two) = (Come(game, Creature("One")), Come(game, Creature("Two"), P1));
        var (three, four) = (Come(game, Creature("Three")), Come(game, Creature("Four"), P1));
        Assert.Equal("Battlefield,Battlefield,Exile,Exile", Zones(game, one, two, three, four));
        Dies(game, two);
        var lent = Put(game, Creature("Lent"), P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, lent));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", P0, P1), (Zones(game, three, four), Whose(game, three), Whose(game, four)));
    }

    [Fact]
    public void Portcullis_counts_again_as_it_resolves()
    {
        var game = Start();
        Put(game, "Portcullis");
        var (one, _) = (Mine(game), Mine(game, name: "Two"));
        Settle(game);
        var three = Put(game, Creature("Three"), P0);
        Before(game, () => game.MoveToZone(one, Zone.Graveyard));
        Assert.Equal(Zone.Battlefield, In(game, three));
    }

    [Fact]
    public void Ancient_Cellarspawn_cheapens_horrors_and_charges_them_the_difference()
    {
        var game = Start();
        Play(game, "Ancient Cellarspawn", "{1}{B}{B}");
        As(game, Creature("Fright", type: "Horror", cost: "{3}{B}"), "{2}{B}");
        Assert.Equal("20:19", Lives(game));
        As(game, Body("Dream", type: "Nightmare Demon", cost: "{3}{B}"), "{2}{B}");
        Assert.Equal("20:18", Lives(game));
        Assert.False(For(game, Held(game, Bear), "{G}"));
        As(game, Bear, "{1}{G}");
        Assert.Equal("20:18", Lives(game));
        Put(game, "Omniscience");
        As(game, Creature("Free", cost: "{5}{G}"), "");
        Assert.Equal("20:12", Lives(game));
        var theirs = Put(game, "Omniscience", P1);
        Turn(game, P1);
        As(game, Creature("Theirs", cost: "{5}{G}"), "", by: P1);
        Assert.Equal(("20:12", Zone.Battlefield), (Lives(game), In(game, theirs)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 1)]
    [InlineData(9, 0)]
    public void Massacre_Girl_Known_Killer_withers_their_creatures_and_draws_for_the_withered(int power, int cards)
    {
        var game = Start();
        var it = Play(game, "Massacre Girl, Known Killer", "{2}{B}{B}");
        Assert.True(Has(game, it, "Menace"));
        var (mine, foe) = (Mine(game, power == 9 ? 1 : power, 9), Foe(game));
        Hit(game, mine, foe, power == 9 ? 1 : power);
        Assert.Equal((cards, power == 9 ? 1 : 0), (Hand(game), power == 9 ? Counters(game, foe, "-1/-1") : 0));
        if (power != 9) return;
        Hit(game, foe, mine, 1);
        Assert.Equal((1, 0), (Damage(game, mine), Counters(game, mine, "-1/-1")));
        Dies(game, foe);
        var own = Mine(game, 1, 1, "Own");
        Count(game, own, "-1/-1", 1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, own), Hand(game)));
    }

    [Fact]
    public void Promise_of_Tomorrow_keeps_your_dead_until_you_have_no_creature()
    {
        var game = Start();
        var it = Play(game, "Promise of Tomorrow", "{2}{W}");
        var (one, two, foe) = (Mine(game), Mine(game, name: "Two"), Foe(game));
        Dies(game, one);
        Dies(game, foe);
        Assert.Equal("Exile,Graveyard", Zones(game, one, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, it), In(game, one)));
        Dies(game, two);
        Begin(game, Step.End, P1);
        Assert.Equal(("Mine,Two", Zone.Graveyard), (Board(game), In(game, it)));
    }

    [Theory]
    [InlineData("Nightmare", "5/5 Deathtouch,Menace")]
    [InlineData("Glimmer", "5/5")]
    public void Fear_of_the_Dark_shuns_a_glimmer(string type, string now)
    {
        var game = Start();
        var it = Play(game, "Fear of the Dark", "{4}{B}");
        Foe(game, type: type);
        Mine(game, type: "Glimmer");
        Declare(game, it);
        Assert.Equal(now, Is(game, it));
        Turn(game, P1);
        Assert.Equal("5/5", Is(game, it));
    }

    [Fact]
    public void Jadar_Ghoulcaller_of_Nephalia_always_has_a_decayed_zombie_at_hand()
    {
        var game = Start();
        Play(game, "Jadar, Ghoulcaller of Nephalia", "{1}{B}");
        Turn(game, P1, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.End);
        Assert.Equal("2/2 Black Creature Zombie", Made(game));
        var zombie = Tokens(game)[0].Id;
        Turn(game, P0, Step.End);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (zombie, foe)));
        Strike(game);
        Turn(game, P0);
        Fight(game, [zombie]);
        Assert.Empty(Tokens(game));
        Go(game, Step.End);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(false, 17, "Kookus")]
    [InlineData(true, 20, "")]
    public void Kookus_rages_without_his_keeper(bool keeper, int life, string attacks)
    {
        var game = Start();
        var it = Play(game, "Kookus", "{3}{R}{R}");
        Put(game, "Keeper of Kookus", keeper ? P0 : P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(life, Life(game));
        Pay(game, it, "{R}");
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Trample")));
        Assert.Equal(attacks, Declare(game));
    }

    [Theory]
    [InlineData(3, "Elk|Ox", "Elk,Ox", Zone.Graveyard)]
    [InlineData(3, "Ox", "Ox", Zone.Graveyard)]
    [InlineData(2, "Elk|Ox", "Defense of the Heart", Zone.Battlefield)]
    public void Defense_of_the_Heart_calls_two_creatures_against_three(int foes, string picks, string board, Zone zone)
    {
        var game = Start();
        for (var i = 0; i < foes; i++) Foe(game);
        foreach (var card in new[] { Creature("Ox"), Creature("Elk"), Creature("Imp"), Trick() }) Put(game, card, P0, Zone.Library);
        Say(game, "", picks);
        var it = Play(game, "Defense of the Heart", "{3}{G}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((board, zone, zone == Zone.Graveyard), (Board(game), In(game, it), Shuffled(game)));
        if (foes == 3) Assert.Equal("Elk,Imp,Ox", Offer(game));
    }

    [Fact]
    public void Furious_Rise_lends_the_top_card_until_the_next_one()
    {
        var game = Start();
        var it = Play(game, "Furious Rise", "{2}{R}");
        var cards = Deck(game, "Ox:1 Elk:1 Imp:1");
        Foe(game, 9, 9);
        Turn(game, P0, Step.End);
        Assert.Equal("", ExileOf(game));
        var big = Mine(game, 4, 1);
        Turn(game, P0, Step.End);
        Assert.Equal("Ox", ExileOf(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Playable(game, cards[0], "{1}"));
        Turn(game, P0, Step.End);
        Go(game, Step.Main1);
        Assert.Equal((false, true), (Playable(game, cards[0], "{1}"), Playable(game, cards[1], "{1}")));
        Dies(game, it);
        Dies(game, big);
        Turn(game, P1);
        Turn(game, P0);
        As(game, cards[1], "{1}");
        Assert.Equal("Elk", Board(game));
    }

    [Theory]
    [InlineData("Scion of the Wild", "Living Lands", "5/5")]
    [InlineData("Crusader of Odric", "Nature's Revolt", "5/5")]
    [InlineData("Darksteel Juggernaut", "Mycosynth Lattice", "6/6")]
    [InlineData("Scion of the Wild", "Holy Strength", "3/4")]
    public void Scion_of_the_Wild_counts_what_a_static_ability_makes_a_creature(string counting, string making, string size)
    {
        var game = Start();
        foreach (var _ in new[] { 1, 2, 3 }) Tire(game, Put(game, "Forest"));
        var it = Put(game, counting);
        if (making == "Mycosynth Lattice") Put(game, making);
        else if (making == "Holy Strength") Wear(game, making, it, P1);
        else Put(game, making);
        Mine(game);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("", "20:14", "Collected Conjuring,Lava Spike,Lava Spike")]
    [InlineData("Cast Lava Spike", "20:20", "Collected Conjuring")]
    [InlineData("You may cast", "20:20", "Collected Conjuring")]
    public void Collected_Conjuring_puts_what_is_not_cast_on_the_bottom(string not, string lives, string grave)
    {
        var game = Start(new Do("P1"));
        Say(game, "target", "P1");
        if (not != "") Say(game, not, "no");
        Say(game, "Choose", "Lava Spike");
        Deck(game, "Ox:1 Elk:1 Imp:1 Deep:1 Deeper:1 Deepest:1");
        foreach (var _ in new[] { 1, 2 }) Top(game, "Lava Spike");
        As(game, "Collected Conjuring", "{2}{U}{R}");
        Assert.Equal((lives, grave, ""), (Lives(game), GraveOf(game), ExileOf(game)));
    }
}
