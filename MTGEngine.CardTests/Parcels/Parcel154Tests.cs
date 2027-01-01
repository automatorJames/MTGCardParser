using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 154: cards with an ability that no other card has.</summary>
public sealed class Parcel154Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number, "#1" for the second option); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        /// <summary>What the attackers attack, if not the player.</summary>
        public TargetRef? Against;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (Against is { } aim && decision is ChooseAttackers attack) return new DecisionResponse(Attacks: [.. attack.Candidates.Where(x => rest.Attacking?.Contains(x) != false).Select(x => (x, aim))]);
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

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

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

    /// <summary>The least generic mana that, with this colored mana, casts the card.</summary>
    static int Price(Game game, ObjectId card, string colored = "", string way = null, PlayerId? by = null) => Enumerable.Range(0, 25).First(x => For(game, card, $"{colored}{{{x}}}", way, by));

    /// <summary>The least generic mana that, with this colored mana, activates the ability with these words; 25 where none is enough.</summary>
    static int Fee(Game game, ObjectId source, string colored = "", string text = "", PlayerId? by = null) => Enumerable.Range(0, 26).First(x => x == 25 || Offered(game, source, $"{colored}{{{x}}}", text, by));

    static bool Is(Game game, ObjectId id, string supertype, bool super = true) => super && Now(game, id).Supertypes.Contains(supertype);

    /// <summary>"A>Big,B>Big": who blocks what.</summary>
    static string Pairs(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).SelectMany(x => new[] { x.Blocking.Value }.Concat(x.AlsoBlocking ?? []).Select(y => $"{x.Card.Name}>{game.State.Object(y).Card.Name}")).Order());

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };



    [Theory]
    [InlineData(true, false, 2)]
    [InlineData(false, false, 1)]
    [InlineData(true, true, 1)]
    public void Hama_Pashar_has_the_rooms_of_your_dungeons_trigger_once_more(bool mine, bool theirVenture, int goblins)
    {
        var game = Start();
        var who = theirVenture ? P1 : P0;
        Say(game, "Venture", "Goblin Lair", who);
        if (mine) Play(game, "Hama Pashar, Ruin Seeker", "{1}{W}{U}");
        else Put(game, "Hama Pashar, Ruin Seeker", P1);
        Enter(game, "Nadaar, Selfless Paladin", who);
        Assert.Empty(Tokens(game, who));
        Dies(game, Put(game, "Clattering Skeletons", who));
        Assert.Equal((goblins, 2), (Tokens(game, who).Count, game.State.Player(who).DungeonRoom));
    }

    [Theory]
    [InlineData("Alloy Myr", "2/2 Colorless Artifact Creature Myr")]
    [InlineData("Serra Angel", "4/4 White Creature Angel")]
    public void Song_of_the_Dryads_makes_a_permanent_a_colorless_forest_and_nothing_else(string card, string before)
    {
        var game = Start();
        var it = Enter(game, card, P1);
        Say(game, "", card);
        var song = Play(game, "Song of the Dryads", "{2}{G}");
        Assert.Equal(("Colorless Land Forest", "G", false), (Looks(game, it), TapsFor(game, it), Has(game, it, "Flying")));
        Dies(game, song);
        Assert.Equal((before, card == "Serra Angel"), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Song_of_the_Dryads_on_an_equipment_takes_it_off()
    {
        var game = Start();
        var mine = Mine(game);
        var sword = Wear(game, "Short Sword", mine);
        Say(game, "", "Short Sword");
        Play(game, "Song of the Dryads", "{2}{G}");
        Assert.Equal(("2/2", (ObjectId?)null, "Colorless Land Forest"), (PT(game, mine), On(game, sword), Looks(game, sword)));
        var strength = Wear(game, "Holy Strength", mine);
        Say(game, "", "Holy Strength");
        var song = As(game, "Song of the Dryads", "{2}{G}");
        Assert.Equal(("2/2", Zone.Battlefield, "Colorless Land Forest"), (PT(game, mine), In(game, strength), Looks(game, strength)));
        Dies(game, song);
        Assert.Equal(Zone.Graveyard, In(game, strength));
    }

    [Fact]
    public void Doran_has_every_creature_deal_damage_equal_to_its_toughness()
    {
        var game = Start();
        var wide = Mine(game, 1, 4, "Wide");
        var foe = Foe(game, 5, 2);
        var doran = Play(game, "Doran, the Siege Tower", "{W}{B}{G}");
        Declare(game, doran, wide);
        Blocks(game, (foe, wide));
        Strike(game);
        Assert.Equal(("20:15", "1/4", 2, Zone.Graveyard), (Lives(game), PT(game, wide), Damage(game, wide), In(game, foe)));
    }

    [Theory]
    [InlineData("yes", false, "20:20", 4)]
    [InlineData("no", false, "20:16", 0)]
    [InlineData("yes", true, "20:20", 0)]
    public void Cunning_Giant_unblocked_may_hit_a_creature_of_the_defending_player(string may, bool blocked, string lives, int damage)
    {
        var game = Start();
        Mine(game);
        var (foe, wall) = (Foe(game, 2, 9), Foe(game, 2, 9, "Wall"));
        Say(game, "", "Foe");
        Say(game, "assign its combat damage to a creature", may == "no" ? "no" : "Foe");
        var giant = Play(game, "Cunning Giant", "{5}{R}");
        Declare(game, giant);
        Blocks(game, blocked ? [(wall, giant)] : []);
        Strike(game);
        Assert.Equal((lives, damage, blocked ? 4 : 0), (Lives(game), Damage(game, foe), Damage(game, wall)));
        if (may == "yes" && !blocked) Assert.Equal("Foe,Wall", Offer(game));
    }

    [Theory]
    [InlineData(true, false, Zone.Battlefield)]
    [InlineData(false, false, Zone.Library)]
    [InlineData(true, true, Zone.Library)]
    public void Rootpath_Purifier_makes_your_lands_and_those_in_your_library_basic(bool there, bool theirs, Zone found)
    {
        var game = Start();
        var who = theirs ? P1 : P0;
        var vault = Deck(game, "Mutavault Ox:2", who)[0];
        Say(game, "", "Mutavault", who);
        if (there) Play(game, "Rootpath Purifier", "{3}{G}");
        var (mine, foes, stone) = (Put(game, "Steam Vents"), Put(game, "Steam Vents", P1), Stone(game));
        Assert.Equal((there, false, false), (Is(game, mine, "Basic"), Is(game, foes, "Basic"), Is(game, stone, "Basic")));
        if (theirs) Turn(game, P1);
        As(game, "Rampant Growth", "{1}{G}", by: who);
        Assert.Equal(found, In(game, vault));
        if (there && !theirs) Assert.Equal((true, "RU"), (Tapped(game, vault), TapsFor(game, mine)));
    }

    [Fact]
    public void Melting_takes_the_snow_from_lands_and_from_nothing_else()
    {
        var game = Start();
        var (mine, theirs, centaur) = (Put(game, "Snow-Covered Forest"), Put(game, "Snow-Covered Forest", P1), Put(game, "Centaur Omenreader"));
        var golem = Held(game, "Icehide Golem");
        Assert.True(Castable(game, golem, ""));
        Tire(game, mine);
        var melting = Play(game, "Melting", "{3}{R}");
        game.Emit(new Untapped(mine));
        Assert.Equal((false, false, true, true), (Is(game, mine, "Snow"), Is(game, theirs, "Snow"), Is(game, centaur, "Snow"), Is(game, mine, "Basic")));
        Assert.False(Castable(game, golem, ""));
        Dies(game, melting);
        Assert.True(Castable(game, golem, ""));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "Karsus Depthguard")]
    public void Karsus_Depthguard_attacks_with_power_five(int counters, string attacks)
    {
        var game = Start();
        var it = Play(game, "Karsus Depthguard", "{2}{R}");
        Assert.True(Has(game, it, "Defender"));
        if (counters > 0) Count(game, it, "+1/+1", counters);
        Assert.Equal(attacks, Declare(game, it));
        if (counters > 0) Count(game, it, "-1/-1", 2);
        Assert.Equal(attacks != "", game.State.Object(it).Attacking);
    }

    [Theory]
    [InlineData(true, "Foe")]
    [InlineData(false, "")]
    public void Staff_of_the_Ages_lets_landwalkers_be_blocked(bool there, string blocks)
    {
        var game = Start();
        Put(game, "Forest", P1);
        var (rabbit, foe) = (Put(game, "Zodiac Rabbit"), Foe(game));
        if (there) Play(game, "Staff of the Ages", "{3}");
        Declare(game, rabbit);
        Assert.Equal((blocks, true), (Blocks(game, (foe, rabbit)), Has(game, rabbit, "Forestwalk")));
    }

    [Theory]
    [InlineData(true, "Mine")]
    [InlineData(false, "")]
    public void Masako_the_Humorless_lets_your_tapped_creatures_block(bool there, string blocks)
    {
        var game = Start();
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Tire(game, mine);
        Turn(game, P1);
        Tire(game, mine);
        Declare(game, foe);
        if (there) Play(game, "Masako the Humorless", "{2}{W}");
        Assert.Equal((blocks, true), (Blocks(game, (mine, foe)), Tapped(game, mine)));
        Strike(game);
        Turn(game, P0);
        Tire(game, other);
        var second = Mine(game, name: "Second");
        Declare(game, second);
        Assert.Equal("", Blocks(game, (other, second)));
    }

    [Fact]
    public void Dense_Foliage_keeps_spells_off_creatures_but_not_abilities()
    {
        var game = Start();
        var (foe, wizard) = (Foe(game), Put(game, "Prodigal Sorcerer"));
        Assert.True(Castable(game, Held(game, "Murder"), "{1}{B}{B}"));
        Play(game, "Dense Foliage", "{2}{G}");
        Assert.False(Castable(game, Held(game, "Murder"), "{1}{B}{B}"));
        Assert.False(Castable(game, Held(game, "Pacifism"), "{1}{W}"));
        Say(game, "", "P1");
        As(game, "Shock", "{R}");
        Assert.Equal("P0,P1", Offer(game));
        Say(game, "", "Foe");
        Pay(game, wizard, "{T}");
        Assert.Equal((1, "20:18"), (Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void Ethersworn_Canonist_allows_each_player_one_nonartifact_spell_a_turn()
    {
        var game = Start();
        Play(game, "Ethersworn Canonist", "{1}{W}");
        var (rune, gem, golem, theirs, second) = (Held(game, Trick(type: "Instant")), Held(game, Thing("Gem", "{1}", "Artifact")), Held(game, Golem()), Held(game, Trick(type: "Instant"), P1), Held(game, Trick(type: "Instant"), P1));
        Spell(game, "{1}");
        Assert.Equal((false, true, true, true), (For(game, rune, "{1}"), For(game, gem, "{1}"), For(game, golem, "{2}"), For(game, theirs, "{1}", by: P1)));
        As(game, gem, "{1}");
        As(game, theirs, "{1}", by: P1);
        Assert.False(For(game, second, "{1}", by: P1));
        Turn(game, P1);
        Assert.True(For(game, rune, "{1}"));
        Assert.True(For(game, second, "{1}", by: P1));
    }

    [Fact]
    public void Ethersworn_Canonist_counts_a_spell_cast_before_it_came()
    {
        var game = Start();
        Spell(game, "{1}");
        Play(game, "Ethersworn Canonist", "{1}{W}");
        Assert.False(For(game, Held(game, Trick()), "{1}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wardscale_Dragon_keeps_the_defending_player_from_casting_while_it_attacks(bool attacks)
    {
        var game = Start();
        var mine = Mine(game);
        var dragon = Play(game, "Wardscale Dragon", "{4}{W}{W}");
        Assert.True(Has(game, dragon, "Flying"));
        var (rune, theirs, wizard) = (Held(game, Trick(type: "Instant")), Held(game, Trick(type: "Instant"), P1), Put(game, "Prodigal Sorcerer", P1));
        Declare(game, attacks ? dragon : mine);
        Assert.Equal((true, !attacks, true), (For(game, rune, "{1}"), For(game, theirs, "{1}", by: P1), Offered(game, wizard, by: P1)));
        Blocks(game);
        Strike(game);
        Assert.True(For(game, theirs, "{1}", by: P1));
    }

    [Fact]
    public void Sanctum_Prelate_forbids_noncreature_spells_of_the_chosen_mana_value()
    {
        var game = Start();
        Say(game, "number", "2");
        Play(game, "Sanctum Prelate", "{1}{W}{W}");
        Assert.False(For(game, Held(game, Trick("{2}", "Instant")), "{5}"));
        Assert.False(For(game, Held(game, Trick("{2}", "Artifact"), P1), "{5}", by: P1) || For(game, Held(game, Trick("{2}", "Instant"), P1), "{5}", by: P1));
        Assert.True(For(game, Held(game, Trick("{1}", "Instant")), "{5}"));
        Assert.True(For(game, Held(game, Trick("{3}", "Instant"), P1), "{5}", by: P1));
        Assert.True(For(game, Held(game, Creature("Ox", cost: "{2}")), "{5}"));
    }

    [Theory]
    [InlineData("1", false)]
    [InlineData("2", true)]
    public void Sanctum_Prelate_looks_at_X_as_it_is_chosen(string x, bool can)
    {
        var game = Start();
        Say(game, "number", "2");
        Enter(game, "Sanctum Prelate");
        Say(game, "", "P1");
        Say(game, "Choose X", x);
        var blaze = Held(game, "Blaze");
        Pool(game, "{R}{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == blaze), P0);
        Settle(game);
        Assert.Equal(can, Life(game, P1) == 20 - int.Parse(x));
    }

    [Fact]
    public void Rock_Jockey_is_cast_or_a_land_is_played_not_both()
    {
        var game = Start();
        var (forest, next, theirs) = (Held(game, "Forest"), Held(game, "Forest"), Held(game, "Plains", P1));
        Play(game, "Rock Jockey", "{2}{R}");
        Assert.False(Playable(game, forest));
        Turn(game, P1);
        Assert.True(Playable(game, theirs, by: P1));
        Turn(game, P0);
        var second = Held(game, "Rock Jockey");
        Assert.True(For(game, second, "{2}{R}"));
        Land(game, forest);
        Assert.False(For(game, second, "{2}{R}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, second, "{2}{R}"));
        Put(game, "Rock Jockey");
        Assert.True(Playable(game, next));
    }

    [Fact]
    public void Rootwater_Shaman_casts_auras_for_creatures_at_any_time()
    {
        var game = Start();
        Foe(game);
        Mine(game);
        Play(game, "Rootwater Shaman", "{2}{U}");
        Put(game, "Forest");
        Turn(game, P1);
        var (pacifism, equinox) = (Held(game, "Pacifism"), Held(game, "Equinox"));
        Assert.Equal((true, false, false), (For(game, pacifism, "{1}{W}"), For(game, equinox, "{W}"), For(game, Held(game, Trick()), "{1}")));
        Say(game, "", "Foe");
        As(game, pacifism, "{1}{W}");
        Assert.Equal("Foe", game.State.Object(On(game, pacifism).Value).Card.Name);
        Turn(game, P0);
        Assert.False(For(game, Held(game, "Pacifism", P1), "{1}{W}", by: P1));
    }

    [Theory]
    [InlineData("yes", "{5}{G}{G}", true)]
    [InlineData("no", "{5}{G}{G}", false)]
    [InlineData("yes", "{4}{G}{G}", false)]
    [InlineData("yes", "{6}{G}", false)]
    public void Panglacial_Wurm_is_cast_from_the_library_you_are_searching(string may, string mana, bool comes)
    {
        var game = Start();
        var wurm = Top(game, "Panglacial Wurm");
        Say(game, "while searching", may);
        var growth = Held(game, "Rampant Growth");
        Pool(game, "{1}{G}" + mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
        Settle(game);
        Assert.Equal((comes ? Zone.Battlefield : Zone.Library, 1), (In(game, wurm), On(game, "Forest")));
        if (comes) Assert.Equal(("9/5", true, 0), (PT(game, wurm), Has(game, wurm, "Trample"), game.P0().Pool.Total));
    }

    [Fact]
    public void Panglacial_Wurm_stays_while_the_other_player_searches_and_is_cast_from_the_hand()
    {
        var game = Start();
        var wurm = Top(game, "Panglacial Wurm");
        Turn(game, P1);
        Mana(game);
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal(Zone.Library, In(game, wurm));
        Turn(game, P0);
        Assert.False(For(game, wurm, "{5}{G}{G}"));
        Play(game, "Panglacial Wurm", "{5}{G}{G}");
    }

    [Theory]
    [InlineData(true, "A>Big,B>Big")]
    [InlineData(false, null)]
    public void Invasion_Plans_has_the_attacker_choose_the_blocks_and_every_creature_block(bool says, string pairs)
    {
        var game = Start();
        Play(game, "Invasion Plans", "{2}{R}");
        var (big, small) = (Mine(game, 5, 5, "Big"), Mine(game, 1, 1, "Small"));
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        Declare(game, big, small);
        Blocking(game, says ? [(a, big), (b, big)] : [], [(a, small), (b, small)]);
        if (pairs is not null) Assert.Equal(pairs, Pairs(game));
        Assert.True(game.State.Object(a).Blocking is not null && game.State.Object(b).Blocking is not null);
        Strike(game);
        Turn(game, P1);
        var (foe, other) = (Foe(game, name: "Foe"), Foe(game, 1, 1, "Other"));
        Mine(game, name: "Guard");
        Declare(game, foe, other);
        Blocking(game, [(Id(game, "Guard"), other)], [(Id(game, "Guard"), foe)]);
        Assert.Contains("Guard>Foe", Pairs(game));
    }

    [Fact]
    public void Kraken_of_the_Straits_is_not_blocked_by_power_below_your_islands()
    {
        var game = Start();
        var kraken = Play(game, "Kraken of the Straits", "{5}{U}{U}");
        for (var i = 0; i < 3; i++) Put(game, "Island");
        Put(game, "Island", P1);
        Put(game, "Forest");
        var (two, three) = (Foe(game, 2, 2, "Two"), Foe(game, 3, 3, "Three"));
        Declare(game, kraken);
        Assert.Equal("Three", Blocks(game, (two, kraken), (three, kraken)));
    }

    [Fact]
    public void Flowering_Lumberknot_fights_only_beside_a_creature_with_soulbond()
    {
        var game = Start();
        var it = Play(game, "Flowering Lumberknot", "{3}{G}");
        Assert.Equal("", Declare(game, it));
        Turn(game, P1);
        var foe = Foe(game, 1, 1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Strike(game);
        Turn(game, P0);
        var mate = Play(game, "Wingcrafter", "{U}");
        Assert.Equal((mate, true), (game.State.Object(it).PairedWith, Has(game, it, "Flying")));
        Assert.Equal("Flowering Lumberknot", Declare(game, it));
        Strike(game);
        game.Emit(new Untapped(it));
        game.Emit(new Untapped(foe));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("Flowering Lumberknot", Blocks(game, (it, foe)));
    }

    [Fact]
    public void Flowering_Lumberknot_stays_home_when_its_mate_has_no_soulbond()
    {
        var game = Start();
        var it = Put(game, "Flowering Lumberknot");
        game.Emit(new Paired(it, Mine(game)));
        Assert.Equal("", Declare(game, it));
    }

    [Fact]
    public void Giant_Turtle_rests_in_the_turn_after_it_attacked()
    {
        var game = Start();
        var it = Play(game, "Giant Turtle", "{1}{G}{G}");
        List<string> seen = [];
        for (var i = 0; i < 4; i++)
        {
            seen.Add(Declare(game, it));
            Strike(game);
            Turn(game, P1);
            Turn(game, P0, Step.Untap);
        }
        Assert.Equal(["Giant Turtle", "", "Giant Turtle", ""], seen);
    }

    [Fact]
    public void Ensnaring_Bridge_stops_creatures_with_more_power_than_your_hand()
    {
        var game = Start();
        Play(game, "Ensnaring Bridge", "{3}");
        var (two, three, foe, big) = (Mine(game, 2, 2, "Two"), Mine(game, 3, 3, "Three"), Foe(game, 2, 2), Foe(game, 3, 3, "Big"));
        Junk(game);
        Junk(game);
        for (var i = 0; i < 5; i++) Junk(game, P1);
        Assert.Equal("Two", Declare(game, two, three));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe, big));
        Strike(game);
        Turn(game, P0, Step.Untap);
        Held(game, "Forest");
        Assert.Equal("Two,Three", Declare(game, two, three));
    }

    [Theory]
    [InlineData(1, 1, "")]
    [InlineData(1, 2, "")]
    [InlineData(2, 1, "Foe0")]
    public void Hooded_Horror_is_blocked_only_when_the_defender_has_fewer_creatures(int mine, int theirs, string blocks)
    {
        var game = Start();
        var it = Play(game, "Hooded Horror", "{4}{B}");
        for (var i = 1; i < mine; i++) Mine(game);
        var foes = Enumerable.Range(0, theirs).Select(x => Foe(game, name: "Foe" + x)).ToList();
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, (foes[0], it)));
    }

    [Theory]
    [InlineData("Bear,Bear,Elf", "")]
    [InlineData("Bear,Bear", "")]
    [InlineData("Bear,Bear Elf,Bear Goblin", "Foe")]
    [InlineData("Bear Elf,Elf Goblin,Goblin Bear", "")]
    public void Graxiplon_is_blocked_only_by_a_player_with_three_of_a_type(string types, string blocks)
    {
        var game = Start();
        var it = Play(game, "Graxiplon", "{5}{U}");
        for (var i = 0; i < 2; i++) Mine(game);
        var foe = types.Split(',').Select((x, i) => Foe(game, name: i == 0 ? "Foe" : "Foe" + i, type: x)).ToList()[0];
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData(false, "Foe")]
    [InlineData(true, "")]
    public void Azure_Fleet_Admiral_is_not_blocked_by_the_monarchs_creatures(bool usurped, string blocks)
    {
        var game = Start();
        var it = Play(game, "Azure Fleet Admiral", "{3}{U}");
        Assert.Equal(P0, game.State.Monarch);
        if (usurped) game.Emit(new BecameMonarch(P1));
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData("Zilortha, Strength Incarnate", 6, true)]
    [InlineData("Zilortha, Strength Incarnate", 7, false)]
    [InlineData("Wide", 1, false)]
    [InlineData("Nil", 0, true)]
    [InlineData("Nil", 1, false)]
    [InlineData("Foe", 1, true)]
    [InlineData("Foe", 4, false)]
    public void Zilortha_measures_lethal_damage_to_your_creatures_by_their_power(string who, int damage, bool lives)
    {
        var game = Start();
        var it = Play(game, "Zilortha, Strength Incarnate", "{3}{R}{G}");
        Mine(game, 1, 4, "Wide");
        Mine(game, 0, 3, "Nil");
        var foe = Foe(game, 1, 4);
        Hit(game, foe, Id(game, who), damage);
        Assert.Equal((lives ? Zone.Battlefield : Zone.Graveyard, true), (In(game, Id(game, who)), Has(game, it, "Trample")));
    }

    [Fact]
    public void Zilortha_has_tramplers_assign_lethal_damage_by_power()
    {
        var game = Start();
        Put(game, "Zilortha, Strength Incarnate");
        var wide = Mine(game, 1, 4, "Wide");
        var foe = Foe(game, 5, 5, keywords: "Trample");
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (wide, foe));
        Strike(game);
        Assert.Equal(("16:20", Zone.Graveyard), (Lives(game), In(game, wide)));
    }

    [Theory]
    [InlineData("3,3", true)]
    [InlineData("3,3,3", true)]
    [InlineData("4", false)]
    [InlineData("3,=3", false)]
    public void Ogre_Enforcer_dies_only_of_what_one_source_deals(string hits, bool lives)
    {
        var game = Start();
        var it = Play(game, "Ogre Enforcer", "{3}{R}{R}");
        ObjectId source = default;
        foreach (var hit in hits.Split(','))
            Hit(game, source = hit[0] == '=' ? source : Foe(game), it, int.Parse(hit.Trim('=')));
        Assert.Equal(lives ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (!lives) return;
        Say(game, "", "Ogre Enforcer");
        As(game, "Murder", "{1}{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Raft_Security_Officer_taps_the_weak_for_less()
    {
        var game = Start();
        var it = Play(game, "Raft Security Officer", "{1}{W}");
        var big = Foe(game, 4, 4, "Big");
        game.Emit(new SummoningSicknessCleared(P0));
        Say(game, "", "Big");
        Count(game, it, "+1/+1", 3);
        Pay(game, it, "{2}{T}");
        Assert.True(Tapped(game, big));
        game.Emit(new Untapped(it));
        var small = Foe(game, 3, 3, "Small");
        Say(game, "", "Small");
        Pay(game, it, "{1}{T}");
        Assert.True(Tapped(game, small));
    }

    [Fact]
    public void Suppression_Field_taxes_every_activated_ability_but_mana()
    {
        var game = Start();
        var (mine, theirs, sword, mauler, elves) = (Put(game, "Prodigal Sorcerer"), Put(game, "Prodigal Sorcerer", P1), Put(game, "Short Sword"), Held(game, "Barkhide Mauler"), Put(game, "Llanowar Elves"));
        int[] Fees() => [Fee(game, mine), Fee(game, theirs, by: P1), Fee(game, sword), Fee(game, mauler)];
        Tire(game, elves);
        Assert.Equal([0, 0, 1, 2], Fees());
        Play(game, "Suppression Field", "{1}{W}");
        Assert.Equal([2, 2, 3, 4], Fees());
        Assert.Equal("G", TapsFor(game, elves));
        Tire(game, elves);
        Pay(game, mine, "{2}{T}");
    }

    [Fact]
    public void Eidolon_of_Obstruction_taxes_their_planeswalkers()
    {
        var game = Start();
        var it = Play(game, "Eidolon of Obstruction", "{1}{W}");
        Assert.True(Has(game, it, "FirstStrike"));
        var (mine, theirs, wizard) = (Walker(game, "Liliana Vess", 5), Walker(game, "Liliana Vess", 5, P1), Put(game, "Prodigal Sorcerer", P1));
        Assert.Equal(0, Fee(game, mine));
        Turn(game, P1);
        Assert.Equal((1, 1, 0), (Fee(game, theirs, "", "discard", P1), Fee(game, theirs, "", "search", P1), Fee(game, wizard, by: P1)));
        Junk(game);
        Pool(game, "{1}", P1);
        game.Take(Abilities(game, theirs, P1).First(x => x.Text.Contains("discard", StringComparison.OrdinalIgnoreCase)), P1);
        Settle(game);
        Assert.Equal((6, 0, 0), (Loyalty(game, theirs), Hand(game), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Gloom_taxes_white_spells_and_white_enchantments()
    {
        var game = Start();
        Play(game, "Gloom", "{2}{B}");
        Assert.Equal((4, 1, 4), (Price(game, Held(game, Trick("{1}{W}")), "{W}"), Price(game, Held(game, Trick("{1}{B}")), "{B}"), Price(game, Held(game, Trick("{1}{W}", "Instant"), P1), "{W}", by: P1)));
        Assert.Equal((5, 0, 3, 5), (Fee(game, Put(game, "Mobilization"), "{W}"), Fee(game, Put(game, "Pyrohemia"), "{R}"), Fee(game, Put(game, "Ramosian Sergeant")), Fee(game, Put(game, "Mobilization", P1), "{W}", by: P1)));
    }

    [Theory]
    [InlineData(P0Side, false)]
    [InlineData(P1Side, false)]
    [InlineData(P0Side, true)]
    public void Brutal_Suppression_has_rebels_sacrifice_a_land(int side, bool token)
    {
        var game = Start();
        var who = new PlayerId(side);
        Play(game, "Brutal Suppression", "{R}");
        Say(game, "", "Forest|Ramosian Sergeant", who);
        var (rebel, wizard) = (Put(game, Named("Ramosian Sergeant") with { IsToken = token }, who), Put(game, "Prodigal Sorcerer", who));
        Assert.Equal((token, true), (Offered(game, rebel, "{3}", by: who), Offered(game, wizard, by: who)));
        var land = Put(game, "Forest", who);
        Tire(game, land);
        Pool(game, "{3}", who);
        game.Take(Abilities(game, rebel, who).Single(), who);
        Assert.Equal((token ? Zone.Battlefield : Zone.Graveyard, 1), (In(game, land), game.State.Stack.Count));
    }

    const int P0Side = 0, P1Side = 1;

    [Fact]
    public void Avatar_of_Hope_is_cheap_in_need_and_blocks_everyone()
    {
        var game = Start();
        var it = Held(game, "Avatar of Hope");
        game.ChangeLife(P0, -16, "test");
        Assert.Equal(6, Price(game, it, "{W}{W}"));
        game.ChangeLife(P0, -1, "test");
        Assert.Equal(0, Price(game, it, "{W}{W}"));
        As(game, it, "{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P1);
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        Declare(game, foes);
        Blocks(game, [.. foes.Select(x => (it, x))]);
        Assert.Equal("Avatar of Hope>A,Avatar of Hope>B,Avatar of Hope>C", Pairs(game));
    }

    [Fact]
    public void Astral_Confrontation_costs_less_while_you_attack()
    {
        var game = Start();
        var (it, mine, foe) = (Held(game, "Astral Confrontation"), Mine(game), Foe(game));
        Assert.Equal(4, Price(game, it, "{W}"));
        Declare(game, mine);
        Assert.Equal(3, Price(game, it, "{W}"));
        Strike(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(4, Price(game, it, "{W}"));
        As(game, it, "{4}{W}");
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, foe), In(game, mine)));
    }

    [Fact]
    public void Centaur_Omenreader_tapped_makes_your_creature_spells_cheaper()
    {
        var game = Start();
        var it = Play(game, "Centaur Omenreader", "{3}{G}");
        ObjectId[] cards = [Held(game, Creature("Ox", cost: "{4}")), Held(game, Trick("{4}")), Held(game, Creature("Ox", cost: "{4}") with { Keywords = ["Flash"] }, P1)];
        int[] Prices() => [Price(game, cards[0]), Price(game, cards[1]), Price(game, cards[2], by: P1)];
        Assert.Equal([4, 4, 4], Prices());
        Tire(game, it);
        Assert.Equal([2, 4, 4], Prices());
    }

    [Fact]
    public void Defense_Grid_taxes_spells_cast_in_anothers_turn()
    {
        var game = Start();
        Play(game, "Defense Grid", "{2}");
        var (mine, theirs) = (Held(game, Trick("{1}", "Instant")), Held(game, Trick("{1}", "Instant"), P1));
        Assert.Equal((1, 4), (Price(game, mine), Price(game, theirs, by: P1)));
        Turn(game, P1);
        Assert.Equal((4, 1), (Price(game, mine), Price(game, theirs, by: P1)));
    }

    [Fact]
    public void Hum_of_the_Radix_taxes_artifact_spells_by_the_artifacts_of_their_controller()
    {
        var game = Start();
        Play(game, "Hum of the Radix", "{2}{G}{G}");
        Stone(game);
        Stone(game);
        Stone(game, P1);
        CardDefinition gem = Thing("Gem", "{1}", "Artifact") with { Keywords = ["Flash"] };
        Assert.Equal((3, 2, 1), (Price(game, Held(game, gem)), Price(game, Held(game, gem, P1), by: P1), Price(game, Held(game, Trick()))));
    }

    [Fact]
    public void Sphere_of_Resistance_taxes_all_spells()
    {
        var game = Start();
        Play(game, "Sphere of Resistance", "{2}");
        Assert.Equal((2, 3, 0), (Price(game, Held(game, Trick())), Price(game, Held(game, Trick("{2}", "Instant"), P1), by: P1), Fee(game, Put(game, "Prodigal Sorcerer"))));
    }

    [Theory]
    [InlineData("Capsize", "{1}{U}{U}{1}", Zone.Hand)]
    [InlineData("Capsize", "{1}{U}{U}", Zone.Graveyard)]
    [InlineData("Whispers of the Muse", "{U}{3}", Zone.Hand)]
    [InlineData("Corpse Dance", "{2}{B}", Zone.Hand)]
    public void Memory_Crystal_makes_buyback_two_cheaper(string card, string mana, Zone ends)
    {
        var game = Start();
        var foe = Foe(game);
        Say(game, "", "Foe");
        Play(game, "Memory Crystal", "{3}");
        var it = As(game, card, mana);
        Assert.Equal(ends, In(game, it));
        if (card == "Capsize") Assert.Equal(Zone.Hand, In(game, foe));
        if (card != "Capsize" || ends != Zone.Hand) return;
        Say(game, "", "Foe", P1);
        Foe(game);
        Assert.Equal(Zone.Hand, In(game, As(game, "Capsize", mana, by: P1)));
    }

    [Fact]
    public void Catalyst_Stone_makes_your_flashback_cheaper_and_theirs_dearer()
    {
        var game = Start();
        Play(game, "Catalyst Stone", "{2}");
        Say(game, "", "P1");
        var mine = Grave(game, "Firebolt");
        Assert.Equal((2, 0), (Price(game, mine, "{R}", "with flashback"), Price(game, Held(game, "Firebolt"), "{R}")));
        As(game, mine, "{2}{R}", "with flashback");
        Assert.Equal((Zone.Exile, 18), (In(game, mine), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal(6, Price(game, Grave(game, "Firebolt", P1), "{R}", "with flashback", P1));
    }

    [Fact]
    public void Exiled_Doomsayer_makes_every_morph_cost_two_more()
    {
        var game = Start();
        Play(game, "Exiled Doomsayer", "{1}{W}");
        int Up(ObjectId id, PlayerId who) => Enumerable.Range(0, 20).First(x =>
        {
            Pool(game, $"{{R}}{{R}}{{{x}}}", who);
            game.Emit(new PriorityGiven(who));
            return game.LegalActions(who).OfType<TurnFaceUp>().Any(y => y.Permanent == id);
        });
        var it = As(game, "Battering Craghorn", "{3}", "face down");
        Assert.Equal(("2/2", 3), (PT(game, it), Up(it, P0)));
        Unmask(game, it, "{3}{R}{R}");
        Assert.Equal("3/1", PT(game, it));
        Turn(game, P1);
        Assert.Equal(3, Up(As(game, "Battering Craghorn", "{3}", "face down", P1), P1));
    }

    [Theory]
    [InlineData("Hotshot Mechanic", "{W}", "Aradara Express", "2/1")]
    [InlineData("Giant Ox", "{1}{W}", "Consulate Dreadnought", "0/6")]
    public void Hotshot_Mechanic_and_Giant_Ox_crew_beyond_their_power(string card, string mana, string vehicle, string size)
    {
        var game = Start();
        var it = Play(game, card, mana);
        var ride = Put(game, vehicle);
        Assert.Equal(size, PT(game, it));
        Pay(game, ride, "", "crew");
        Assert.Equal((true, true), (Tapped(game, it), Now(game, ride).IsCreature));
        game.Emit(new Untapped(it));
        game.MoveToZone(ride, Zone.Exile);
        Assert.Equal(card != "Giant Ox", !Offered(game, Put(game, "Consulate Dreadnought"), "", "crew"));
    }

    [Fact]
    public void Giant_Ox_crews_with_the_toughness_it_has_now()
    {
        var game = Start();
        var it = Put(game, "Giant Ox");
        Count(game, it, "-1/-1", 1);
        Assert.False(Offered(game, Put(game, "Consulate Dreadnought"), "", "crew"));
        Assert.True(Offered(game, Put(game, "Aradara Express"), "", "crew"));
    }

    [Theory]
    [InlineData("Pyrohemia", "{R}", "ProtectionFromRed", 1, 0)]
    [InlineData("Pestilence", "{B}", "ProtectionFromBlack", 1, 0)]
    public void Ghostly_Flame_makes_the_damage_of_red_and_black_sources_colorless(string source, string mana, string protection, int with, int without)
    {
        var game = Start();
        var foe = Foe(game, 2, 6, keywords: "Protection " + protection);
        var it = Put(game, source);
        Pay(game, it, mana);
        Assert.Equal(without, Damage(game, foe));
        var flame = Play(game, "Ghostly Flame", "{B}{R}");
        Pay(game, it, mana);
        Assert.Equal((with, 1), (Damage(game, foe), Now(game, it).Colors.Count));
        if (source == "Pyrohemia")
        {
            Say(game, "", "P1");
            As(game, "Shock", "{R}");
            Assert.Equal("P0,P1", Offer(game));
        }
        Dies(game, flame);
        Pay(game, it, mana);
        Assert.Equal(with, Damage(game, foe));
    }

    [Theory]
    [InlineData("{G}", 0)]
    [InlineData("{R}{G}", 3)]
    public void Ghostly_Flame_forgets_the_other_colors_of_a_red_source_and_leaves_a_green_one(string cost, int damage)
    {
        var game = Start();
        Put(game, "Ghostly Flame");
        var (foe, mine) = (Foe(game, 2, 6, keywords: "Protection ProtectionFromGreen"), Mine(game, 3, 3, cost: cost));
        Hit(game, mine, foe, 3);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hushbringer_silences_creatures_that_come_and_go(bool there)
    {
        var game = Start();
        Put(game, "Soul Warden");
        Enter(game, "Tireless Tracker");
        var hush = there ? Play(game, "Hushbringer", "{1}{W}") : default;
        if (there) Assert.Equal("Flying,Lifelink", All(game, hush, "Flying", "Lifelink"));
        game.ChangeLife(P0, 20 - Life(game), "test");
        game.ChangeLife(P1, 20 - Life(game, P1), "test");
        Enter(game, "Elvish Visionary");
        Enter(game, "Elvish Visionary", P1);
        Assert.Equal(there ? (20, 0, 0) : (22, 1, 1), (Life(game), Hand(game), Hand(game, P1)));
        Dies(game, Put(game, "Doomed Traveler"));
        Dies(game, Put(game, "Doomed Traveler", P1));
        Assert.Equal(there ? (0, 0) : (1, 1), (Tokens(game).Count, Tokens(game, P1).Count));
        Enter(game, "Forest");
        Assert.Equal(there ? 1 : 2, Tokens(game).Count);
    }

    [Fact]
    public void Hushbringer_leaves_what_a_creature_does_when_it_goes_to_the_hand()
    {
        var game = Start();
        var hush = Put(game, "Hushbringer");
        var (one, two) = (Put(game, "Thragtusk"), Put(game, "Thragtusk"));
        Dies(game, one);
        Assert.Empty(Tokens(game));
        Say(game, "", "Thragtusk");
        As(game, "Unsummon", "{U}");
        Assert.Equal((Zone.Hand, 1), (In(game, two), Tokens(game).Count));
        Put(game, "Doomed Traveler");
        As(game, "Day of Judgment", "{2}{W}{W}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, hush), Tokens(game).Count));
    }

    [Fact]
    public void Marvin_has_the_activated_abilities_of_your_other_creatures()
    {
        var game = Start();
        Put(game, "Prodigal Sorcerer", P1);
        Put(game, "Soul Warden");
        Put(game, Named("Ramosian Sergeant") with { Name = "Marvin, Murderous Mimic" }, P0);
        var it = Put(game, Named("Marvin, Murderous Mimic"), P0, Zone.Hand);
        Assert.Equal(2, Price(game, it));
        game.MoveToZone(Id(game, "Marvin, Murderous Mimic"), Zone.Exile);
        As(game, it, "{2}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Empty(Abilities(game, it));
        var wizard = Put(game, "Prodigal Sorcerer");
        Put(game, Named("Ramosian Sergeant") with { Name = "Marvin, Murderous Mimic", Supertypes = [] }, P0);
        Mana(game);
        Assert.Single(Abilities(game, it));
        Say(game, "", "P1");
        Pay(game, it, "{T}");
        Assert.Equal((19, it, false), (Life(game, P1), game.Log.OfType<DamageDealt>().Last().Source, Tapped(game, wizard)));
        game.Emit(new Untapped(it));
        Dies(game, wizard);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Domineer_takes_an_artifact_creature_while_it_is_one()
    {
        var game = Start();
        Foe(game);
        Stone(game, P1);
        var myr = Put(game, Golem("Myr"), P1);
        Say(game, "", "Myr");
        var it = Play(game, "Domineer", "{1}{U}{U}");
        Assert.Equal(("Myr", P0), (Offer(game), Whose(game, myr)));
        Dies(game, it);
        Assert.Equal(P1, Whose(game, myr));
        As(game, "Domineer", "{1}{U}{U}");
        Assert.Equal(P0, Whose(game, myr));
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(myr, 0, 0, [], null, TypeChange: new TypeChange(Types: ["Artifact"]))));
        Settle(game);
        Assert.Equal((P1, false), (Whose(game, myr), Now(game, myr).IsCreature));
        Assert.DoesNotContain("Domineer", Board(game));
    }

    [Fact]
    public void Mnemonic_Sliver_gives_all_slivers_a_way_to_become_a_card()
    {
        var game = Start();
        var it = Play(game, "Mnemonic Sliver", "{2}{U}");
        var (theirs, bear, other) = (Foe(game, type: "Sliver"), Mine(game), Mine(game, name: "Other", type: "Sliver"));
        Assert.Empty(Abilities(game, bear));
        Pay(game, other, "{2}");
        Assert.Equal((1, Zone.Graveyard, Zone.Battlefield), (Hand(game), In(game, other), In(game, it)));
        Pay(game, theirs, "{2}", by: P1);
        Assert.Equal((1, 1, Zone.Graveyard), (Hand(game), Hand(game, P1), In(game, theirs)));
        Pay(game, it, "{2}");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(false, "23:20")]
    [InlineData(true, "20:23")]
    public void Epharas_Radiance_lets_the_creature_gain_its_controller_three_life(bool theirs, string lives)
    {
        var game = Start();
        var it = theirs ? Foe(game, name: "Host") : Mine(game, name: "Host");
        Say(game, "", "Host");
        Play(game, "Ephara's Radiance", "{W}");
        Assert.Equal(theirs, !Offered(game, it, "{1}{W}"));
        Pay(game, it, "{1}{W}{T}", by: theirs ? P1 : P0);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Great_Divide_Guide_has_your_lands_and_allies_tap_for_any_color()
    {
        var game = Start();
        var it = Play(game, "Great Divide Guide", "{1}{G}");
        var (land, ally, bear, theirs) = (Put(game, "Mutavault"), Mine(game, type: "Ally"), Mine(game), Put(game, "Plains", P1));
        Assert.Equal(("BCGRUW", "BGRUW", "BGRUW", "", "W"), (TapsFor(game, land), TapsFor(game, ally), TapsFor(game, it), TapsFor(game, bear), TapsFor(game, theirs)));
    }

    [Theory]
    [InlineData("Stone Rain", "{2}{R}", "Forest", true)]
    [InlineData("Stone Rain", "{2}{R}", "Plains", false)]
    [InlineData("Armageddon", "{3}{W}", "", true)]
    [InlineData("Shock", "{R}", "P0", false)]
    public void Equinox_counters_only_what_would_destroy_a_land_of_yours(string spell, string mana, string target, bool countered)
    {
        var game = Start();
        var land = Put(game, "Island");
        Tire(game, land);
        Say(game, "", "Island");
        Play(game, "Equinox", "{W}");
        game.Emit(new Untapped(land));
        var (mine, theirs) = (Put(game, "Forest"), Put(game, "Plains", P1));
        Tire(game, mine, theirs);
        Turn(game, P1);
        Say(game, "", target, P1);
        var it = As(game, spell, mana, by: P1, settle: false);
        Say(game, "", spell);
        game.Take(Abilities(game, land).First(x => x.Text.Contains("counter", StringComparison.OrdinalIgnoreCase)), P0);
        ResolveTop(game);
        Assert.Equal((countered, true), (game.State.Stack.Count == 0, Tapped(game, land)));
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, target == "Plains" ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, mine), In(game, theirs)));
        Assert.Equal(spell == "Shock" ? 18 : 20, Life(game));
    }

    [Fact]
    public void Skygames_has_a_land_lend_flight_as_a_sorcery()
    {
        var game = Start();
        var (land, foe) = (Put(game, "Island"), Foe(game));
        Tire(game, land);
        Say(game, "", "Island");
        Play(game, "Skygames", "{1}{U}");
        game.Emit(new Untapped(land));
        OnlyAsASorcery(game, land, "");
        Say(game, "", "Foe");
        Pay(game, land, "{T}");
        Assert.True(Has(game, foe, "Flying"));
        Turn(game, P1);
        Assert.False(Has(game, foe, "Flying"));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("mine", 1)]
    [InlineData("theirs", 0)]
    public void Expedition_Diviner_draws_when_it_dies_beside_another_wizard(string wizard, int cards)
    {
        var game = Start();
        var it = Play(game, "Expedition Diviner", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        if (wizard != "") Put(game, "Prodigal Sorcerer", wizard == "mine" ? P0 : P1);
        Dies(game, it);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Expedition_Diviner_draws_when_both_die_at_once()
    {
        var game = Start();
        Put(game, "Expedition Diviner");
        Put(game, "Expedition Diviner");
        As(game, "Day of Judgment", "{2}{W}{W}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("no", false, 0)]
    [InlineData("yes", false, 1)]
    [InlineData("yes", true, 1)]
    public void Oculus_Whelp_draws_when_it_dies_beside_something_transformed(string turned, bool together, int cards)
    {
        var game = Start();
        Say(game, "", turned);
        var youth = Put(game, "Cloistered Youth // Unholy Fiend");
        var it = Play(game, "Oculus Whelp", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Begin(game, Step.Upkeep);
        Assert.Equal(turned == "yes" ? "3/3" : "1/1", PT(game, youth));
        Begin(game, Step.Main1);
        if (together) As(game, "Day of Judgment", "{2}{W}{W}");
        else Dies(game, it);
        Assert.Equal((cards, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Mirror_Gallery_lets_legends_stand_side_by_side()
    {
        var game = Start();
        var it = Play(game, "Mirror Gallery", "{5}");
        foreach (var who in new[] { P0, P0, P1, P1 }) Come(game, Legend("King", "{1}"), who);
        Assert.Equal((2, 2), (On(game, "King"), On(game, "King", P1)));
        Dies(game, it);
        Assert.Equal((1, 1), (On(game, "King"), On(game, "King", P1)));
    }

    [Fact]
    public void Blood_Sun_leaves_lands_nothing_but_their_mana()
    {
        var game = Start();
        var (vault, theirs, urborg) = (Put(game, "Mutavault"), Put(game, "Mutavault", P1), Put(game, "Urborg, Tomb of Yawgmoth"));
        Tire(game, vault, urborg);
        Assert.True(Offered(game, theirs, "{1}", by: P1));
        var it = Play(game, "Blood Sun", "{2}{R}");
        Assert.Equal(1, Hand(game));
        Assert.Equal((false, false), (Offered(game, vault, "{1}"), Offered(game, theirs, "{1}", by: P1)));
        Assert.Equal(("BC", "BC", "B"), (TapsFor(game, vault), TapsFor(game, theirs), TapsFor(game, urborg)));
        var temple = PlayLand(game, "Temple of Silence");
        Assert.Equal((false, "BW"), (Tapped(game, temple), new string([.. TapsFor(game, temple).Distinct()])));
        Assert.DoesNotContain(Of(game).Asked, x => x.Prompt.Contains("scry", StringComparison.OrdinalIgnoreCase) || x.Prompt.Contains("bottom", StringComparison.OrdinalIgnoreCase));
        Dies(game, it);
        Assert.True(Offered(game, vault, "{1}"));
    }

    [Fact]
    public void Tin_Street_Gossip_pays_for_what_is_face_down()
    {
        var game = Start();
        var it = Play(game, "Tin Street Gossip", "{2}{R}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        var craghorn = Held(game, "Battering Craghorn");
        Assert.Equal((true, false), (For(game, craghorn, "{1}", "face down"), Castable(game, craghorn, "{1}{R}")));
        As(game, craghorn, "{1}", "face down");
        Assert.True(Tapped(game, it));
        Assert.False(TurnsUp(game, craghorn, "{1}{R}"));
        game.Emit(new Untapped(it));
        Assert.Equal((false, true), (TurnsUp(game, craghorn, "{1}"), TurnsUp(game, craghorn, "{R}")));
        game.Take(new TurnFaceUp(craghorn), P0);
        Assert.Equal(("3/1", true), (PT(game, craghorn), Tapped(game, it)));
    }

    static bool TurnsUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    [Fact]
    public void Creeping_Peeper_pays_for_enchantments_doors_and_turning_up()
    {
        var game = Start();
        var it = Play(game, "Creeping Peeper", "{1}{U}");
        var (charm, rune, bender) = (Held(game, Trick("{U}", "Enchantment")), Held(game, Trick("{U}", "Instant")), Put(game, "Willbender", P0, Zone.Hand));
        Assert.Equal((true, false, false), (For(game, charm, ""), For(game, rune, ""), Castable(game, bender, "{1}")));
        Tire(game, it);
        As(game, bender, "{3}", "face down");
        game.Emit(new Untapped(it));
        Assert.True(TurnsUp(game, bender, "{1}"));
        game.Take(new TurnFaceUp(bender), P0);
        Assert.Equal(("1/2", true), (PT(game, bender), Tapped(game, it)));
        var room = Held(game, "Meat Locker // Drowned Diner");
        As(game, room, "{2}{U}");
        bool Opens(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room);
        }
        Assert.False(Opens("{3}{U}"));
        game.Emit(new Untapped(it));
        Assert.True(Opens("{3}{U}"));
    }

    [Fact]
    public void Cursed_Rack_leaves_the_chosen_opponent_four_cards()
    {
        var game = Start();
        Play(game, "Cursed Rack", "{4}");
        for (var i = 0; i < 7; i++) { Junk(game); Junk(game, P1); }
        Turn(game, P1);
        Assert.Equal((7, 7), (Hand(game), Hand(game, P1)));
        Turn(game, P0);
        Assert.Equal((7, 4), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Zaffai_casts_one_spell_a_turn_of_yours_for_nothing()
    {
        var game = Start();
        var it = Play(game, "Zaffai and the Tempests", "{5}{U}{R}");
        Assert.Equal("5/7", PT(game, it));
        Say(game, "", "P1");
        var (one, two, ox, charm, grave) = (Held(game, "Blaze"), Held(game, "Shock"), Held(game, Creature("Ox")), Held(game, Trick("{1}", "Enchantment")), Grave(game, "Firebolt"));
        bool Free(ObjectId id)
        {
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id);
        }
        Assert.Equal((true, true, false, false, false), (Free(one), Free(two), Free(ox), Free(charm), Free(grave)));
        As(game, two, "");
        Assert.Equal(("20:18", false), (Lives(game), Free(one)));
        var three = Held(game, "Shock");
        Assert.False(Free(three));
        Turn(game, P1);
        Assert.False(Free(three));
        Turn(game, P0);
        Assert.True(Free(three));
        As(game, one, "");
        Assert.Equal(("20:18", false), (Lives(game), Free(three)));
    }

    [Theory]
    [InlineData("Serra Angel", "Foe", true)]
    [InlineData("Lovisa Coldeyes", "Foe", false)]
    [InlineData("Alloy Myr", "Foe", true)]
    [InlineData("Foe", "", true)]
    public void Spy_Kit_gives_the_names_of_all_nonlegendary_creature_cards(string other, string foe, bool goes)
    {
        var game = Start();
        var mine = Mine(game, name: foe == "" ? "Foe" : "Mine");
        var kit = Play(game, "Spy Kit", "{2}");
        Say(game, "", foe == "" ? "Foe" : "Mine");
        Pay(game, kit, "{2}", "equip");
        Assert.Equal("3/3", PT(game, mine));
        var target = other == "Foe" ? Foe(game) : Put(game, other, P1);
        game.Emit(new Untapped(target));
        Say(game, "", other);
        As(game, "Echoing Truth", "{1}{U}");
        Assert.Equal((Zone.Hand, goes ? Zone.Hand : Zone.Battlefield, Zone.Battlefield), (In(game, target), In(game, mine), In(game, kit)));
    }

    [Fact]
    public void Quicksilver_tapped_lets_you_cast_at_any_time()
    {
        var game = Start();
        Turn(game, P1);
        var it = Held(game, "Quicksilver, Speedster");
        As(game, it, "{3}{U}{R}");
        Assert.Equal("Flash,DoubleStrike,Haste", All(game, it, "Flash", "DoubleStrike", "Haste"));
        var (rune, ox, theirs) = (Held(game, Trick()), Held(game, Creature("Ox")), Held(game, Trick(), P1));
        Assert.Equal((false, false), (For(game, rune, "{1}"), For(game, ox, "{1}{G}")));
        Tire(game, it);
        Assert.Equal((true, true), (For(game, rune, "{1}"), For(game, ox, "{1}{G}")));
        Turn(game, P0);
        Assert.False(For(game, theirs, "{1}", by: P1));
    }

    [Fact]
    public void Platinum_Emperion_holds_your_life_where_it_is()
    {
        var game = Start();
        var greed = Put(game, "Greed");
        Assert.True(Offered(game, greed, "{B}"));
        var it = Play(game, "Platinum Emperion", "{8}");
        var foe = Foe(game, 3, 3, keywords: "Lifelink");
        Hit(game, foe, P0, 3);
        Assert.Equal("20:23", Lives(game));
        Say(game, "", "P1");
        As(game, "Lightning Helix", "{R}{W}");
        Assert.Equal(("20:20", false), (Lives(game), Offered(game, greed, "{B}")));
        Say(game, "", "P0");
        As(game, "Lava Spike", "{R}");
        Assert.Equal("20:20", Lives(game));
        Dies(game, it);
        As(game, "Lava Spike", "{R}");
        Assert.Equal("17:20", Lives(game));
    }

    [Fact]
    public void Stabilizer_stops_cycling_of_every_kind()
    {
        var game = Start();
        ObjectId[] cards = [Held(game, "Barkhide Mauler"), Held(game, "Absorb Vis")];
        var theirs = Held(game, "Barkhide Mauler", P1);
        bool[] Cycles() => [.. cards.Select(x => Offered(game, x, "{1}{B}")), Offered(game, theirs, "{2}", by: P1)];
        Assert.Equal([true, true, true], Cycles());
        var it = Play(game, "Stabilizer", "{2}");
        Assert.Equal([false, false, false], Cycles());
        Assert.True(For(game, cards[0], "{4}{G}"));
        Dies(game, it);
        Assert.Equal([true, true, true], Cycles());
    }

    [Fact]
    public void Spirit_of_the_Labyrinth_lets_each_player_draw_one_card_a_turn()
    {
        var game = Start();
        Play(game, "Spirit of the Labyrinth", "{1}{W}");
        Draws(game, 2);
        Draws(game, 1);
        Draws(game, 3, P1);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Spirit_of_the_Labyrinth_counts_the_cards_drawn_before_it_came()
    {
        var game = Start();
        Draws(game, 1);
        Enter(game, "Spirit of the Labyrinth");
        Draws(game, 1);
        Assert.Equal(1, Hand(game));
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    [Fact]
    public void Mindlock_Orb_keeps_everyone_from_searching()
    {
        var game = Start();
        Play(game, "Mindlock Orb", "{3}{U}");
        As(game, "Rampant Growth", "{1}{G}");
        Assert.Equal((0, true), (On(game, "Forest"), Shuffled(game)));
        As(game, "Demonic Tutor", "{1}{B}");
        Turn(game, P1);
        As(game, "Demonic Tutor", "{1}{B}", by: P1);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Leonin_Arbiter_lets_a_player_search_for_two_mana_a_turn()
    {
        var game = Start();
        Play(game, "Leonin Arbiter", "{1}{W}");
        void Tutor(string mana, PlayerId? by = null) => As(game, "Demonic Tutor", mana, by: by);
        Tutor("{1}{B}");
        Assert.Equal((0, true), (Hand(game), Shuffled(game)));
        Ignores(game, P0);
        Tutor("{1}{B}");
        Tutor("{1}{B}");
        Assert.Equal(2, Hand(game));
        Turn(game, P1);
        Tutor("{1}{B}", by: P1);
        Turn(game, P0);
        Tutor("{1}{B}");
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    /// <summary>Pays {2} to search under Leonin Arbiter, as the engine has it: when a search comes.</summary>
    static void Ignores(Game game, PlayerId who)
    {
        Pool(game, "{1}{B}{2}", who);
        game.Emit(new PriorityGiven(who));
        var tutor = Held(game, "Demonic Tutor", who);
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == tutor), who);
        var before = Hand(game, who);
        Settle(game);
        Assert.Equal((before + 1, 0), (Hand(game, who), game.State.Player(who).Pool.Total));
        game.MoveToZone(game.State.Player(who).Hand[^1], Zone.Exile);
    }

    [Fact]
    public void Lovisa_Coldeyes_leads_barbarians_warriors_and_berserkers()
    {
        var game = Start();
        var it = Play(game, "Lovisa Coldeyes", "{3}{R}{R}");
        ObjectId[] all = [it, Mine(game, type: "Barbarian"), Mine(game, type: "Warrior"), Foe(game, type: "Berserker"), Mine(game, type: "Barbarian Warrior"), Mine(game, type: "Bear")];
        Assert.Equal("3/3 4/4 4/4 4/4 4/4 2/2", PTs(game, all));
        Assert.Equal([false, true, true, true, true, false], all.Select(x => Has(game, x, "Haste")));
    }

    [Fact]
    public void Bloodfire_Enforcers_want_an_instant_and_a_sorcery_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Bloodfire Enforcers", "{3}{R}");
        string Shown() => All(game, it, "FirstStrike", "Trample");
        Grave(game, "Shock");
        Grave(game, "Shock");
        Grave(game, "Lava Spike", P1);
        Assert.Equal("", Shown());
        var spike = Grave(game, "Lava Spike");
        Assert.Equal("FirstStrike,Trample", Shown());
        game.MoveToZone(spike, Zone.Exile);
        Assert.Equal("", Shown());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void War_Historian_is_indestructible_the_turn_it_attacks_a_battle(bool battle)
    {
        var game = Start();
        var it = Play(game, "War Historian", "{2}{G}");
        var siege = Put(game, "Invasion of Dominaria // Serra Faithkeeper");
        if (Counters(game, siege, "defense") == 0) game.Emit(new CountersChanged(siege, "defense", 5));
        Settle(game);
        Assert.Equal((true, false), (Has(game, it, "Reach"), Has(game, it, "Indestructible")));
        if (battle) Of(game).Against = TargetRef.Of(siege);
        Assert.Equal("War Historian", Declare(game, it));
        Assert.Equal(battle, Has(game, it, "Indestructible"));
        Blocks(game);
        Strike(game);
        Assert.Equal(battle ? "24:20" : "24:17", Lives(game));
        game.MoveToZone(siege, Zone.Exile);
        Go(game, Step.Main2);
        Assert.Equal(battle, Has(game, it, "Indestructible"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Howling_Galefang_has_haste_while_you_own_an_adventurer_in_exile()
    {
        var game = Start();
        var it = Play(game, "Howling Galefang", "{2}{G}{G}");
        Exiled(game, Named("Bonecrusher Giant // Stomp"), P1);
        Exiled(game, Named("Shock"));
        Assert.Equal((true, false), (Has(game, it, "Vigilance"), Has(game, it, "Haste")));
        Say(game, "", "P1");
        var giant = Held(game, "Bonecrusher Giant // Stomp");
        Half(game, giant, "{1}{R}", back: true);
        Assert.Equal((Zone.Exile, true), (In(game, giant), Has(game, it, "Haste")));
        As(game, giant, "{2}{R}");
        Assert.Equal((Zone.Battlefield, false), (In(game, giant), Has(game, it, "Haste")));
    }

    [Fact]
    public void Earnest_Fellowship_protects_each_creature_from_its_own_colors()
    {
        var game = Start();
        Play(game, "Earnest Fellowship", "{1}{W}");
        var (gold, green, stone) = (Foe(game, 2, 2, "Gold", cost: "{R}{G}"), Foe(game, 2, 2, "Green"), Foe(game, 2, 2, "Stone", cost: "{2}"));
        Say(game, "", "P1");
        As(game, "Shock", "{R}");
        Assert.Equal("Green,P0,P1,Stone", Offer(game));
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("Stone", Blocks(game, (gold, mine), (green, mine), (stone, mine)));
    }

    [Fact]
    public void Curse_of_Deaths_Hold_weakens_the_creatures_of_the_cursed_player()
    {
        var game = Start();
        var (mine, foe, small) = (Mine(game), Foe(game), Foe(game, 1, 1, "Small"));
        Say(game, "", "P1");
        var it = Play(game, "Curse of Death's Hold", "{3}{B}{B}");
        Assert.Equal(("2/2 1/1", Zone.Graveyard, P1), (PTs(game, mine, foe), In(game, small), game.State.Object(it).AttachedToPlayer));
    }

    [Theory]
    [InlineData("Bear", "3/3")]
    [InlineData("Bear Elf Wizard", "5/5")]
    [InlineData("Human", "2/2")]
    [InlineData("Human Bear", "2/2")]
    public void Diligent_Zookeeper_grows_nonhumans_by_their_types(string type, string size)
    {
        var game = Start();
        var it = Play(game, "Diligent Zookeeper", "{3}{G}");
        Assert.Equal((size, "2/2", "4/4"), (PT(game, Mine(game, type: type)), PT(game, Foe(game, type: type)), PT(game, it)));
    }

    [Fact]
    public void Diligent_Zookeeper_stops_at_ten()
    {
        var game = Start();
        Put(game, "Diligent Zookeeper");
        Assert.Equal("12/12", PT(game, Mine(game, type: "Bear Elf Wizard Goat Goblin Dragon Cat Dog Bird Ape Rat Frog")));
        Assert.Equal("1/1", PT(game, Put(game, "Universal Automaton")));
    }

    [Fact]
    public void Knight_of_New_Alara_grows_the_multicolored_by_their_colors()
    {
        var game = Start();
        var it = Play(game, "Knight of New Alara", "{2}{G}{W}");
        ObjectId[] all = [it, Mine(game, cost: "{W}"), Mine(game, cost: "{W}{U}"), Mine(game, cost: "{W}{U}{B}"), Foe(game, cost: "{W}{U}"), Mine(game, cost: "{2}")];
        Assert.Equal("2/2 2/2 4/4 5/5 2/2 2/2", PTs(game, all));
    }

    [Fact]
    public void Common_Cause_helps_all_while_all_share_a_color()
    {
        var game = Start();
        Play(game, "Common Cause", "{2}{W}");
        var (one, two, golem) = (Mine(game, cost: "{W}{U}"), Foe(game, cost: "{W}"), Put(game, Golem(), P0));
        Assert.Equal("4/4 4/4 2/2", PTs(game, one, two, golem));
        var third = Mine(game, cost: "{U}");
        Assert.Equal("2/2 2/2 2/2", PTs(game, one, two, third));
        game.MoveToZone(third, Zone.Exile);
        Assert.Equal("4/4 4/4 2/2", PTs(game, one, two, golem));
        Mine(game, name: "Gray", cost: "{2}");
        Assert.Equal("2/2 2/2 2/2", PTs(game, one, two, golem));
    }

    [Fact]
    public void Mishras_Domination_helps_your_creature_and_hinders_theirs()
    {
        var game = Start();
        var (mine, foe, attacker) = (Mine(game), Foe(game), Mine(game, name: "Attacker"));
        Say(game, "", "Mine");
        Play(game, "Mishra's Domination", "{1}{R}");
        Say(game, "", "Foe");
        As(game, "Mishra's Domination", "{1}{R}");
        Assert.Equal("4/4 2/2", PTs(game, mine, foe));
        Declare(game, attacker);
        Assert.Equal("", Blocks(game, (foe, attacker)));
        Strike(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("Mine", Blocks(game, (mine, foe)));
        Strike(game);
        Give(game, mine, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(1, "4/4", 4)]
    [InlineData(2, "2/4", 2)]
    public void Rampaging_Cyclops_is_weaker_against_two_blockers(int blockers, string size, int dealt)
    {
        var game = Start();
        var it = Play(game, "Rampaging Cyclops", "{3}{R}");
        var foes = Enumerable.Range(0, blockers).Select(x => Foe(game, 0, 9)).ToList();
        Declare(game, it);
        Blocks(game, [.. foes.Select(x => (x, it))]);
        Assert.Equal(size, PT(game, it));
        Strike(game);
        Assert.Equal((dealt, "4/4"), (foes.Sum(x => Damage(game, x)), PT(game, it)));
    }

    [Fact]
    public void Rampaging_Cyclops_recovers_when_a_blocker_is_gone()
    {
        var game = Start();
        var it = Put(game, "Rampaging Cyclops");
        var (foe, other) = (Foe(game), Foe(game));
        Declare(game, it);
        Blocks(game, (foe, it), (other, it));
        Dies(game, other);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Rampaging_Soulrager_counts_the_open_doors_of_your_rooms()
    {
        var game = Start();
        var it = Play(game, "Rampaging Soulrager", "{2}{R}");
        As(game, "Meat Locker // Drowned Diner", "{2}{U}");
        Turn(game, P1);
        As(game, "Meat Locker // Drowned Diner", "{2}{U}", by: P1);
        Turn(game, P0);
        Assert.Equal("1/4", PT(game, it));
        var two = As(game, "Meat Locker // Drowned Diner", "{2}{U}");
        Assert.Equal("4/4", PT(game, it));
        Dies(game, two);
        Assert.Equal("1/4", PT(game, it));
        Unlock(game, game.State.Battlefield.First(x => x.Controller == P0 && x.Card.Name.StartsWith("Meat Locker")).Id, "{3}{U}{U}", true);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Omnath_keeps_green_mana_and_grows_with_it()
    {
        var game = Start();
        var it = Play(game, "Omnath, Locus of Mana", "{2}{G}");
        Assert.Equal("1/1", PT(game, it));
        Pool(game, "{G}{G}{R}");
        Pool(game, "{G}", P1);
        Assert.Equal("3/3", PT(game, it));
        Go(game, Step.Main2);
        Go(game, Step.End);
        Assert.Equal(("GG", "", "3/3"), (Pooled(game), Pooled(game, P1), PT(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("GG", Pooled(game));
        game.Emit(new PriorityGiven(P0));
        var card = Held(game, Trick("{G}", "Instant"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Assert.Equal(("G", "2/2"), (Pooled(game), PT(game, it)));
        Settle(game);
        Dies(game, it);
        Go(game, Step.Draw);
        Assert.Equal("", Pooled(game));
    }

    [Fact]
    public void Sylvan_Advocate_grows_with_your_land_creatures_at_six_lands()
    {
        var game = Start();
        var it = Play(game, "Sylvan Advocate", "{1}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        var (bear, arbor, theirs) = (Mine(game), Put(game, "Dryad Arbor"), Put(game, "Dryad Arbor", P1));
        for (var i = 0; i < 4; i++) Put(game, "Forest");
        for (var i = 0; i < 6; i++) Put(game, "Forest", P1);
        Assert.Equal("2/3 2/2 1/1 1/1", PTs(game, it, bear, arbor, theirs));
        Put(game, "Forest");
        Assert.Equal("4/5 2/2 3/3 1/1", PTs(game, it, bear, arbor, theirs));
    }

    [Theory]
    [InlineData("Unsummon", "{U}", false)]
    [InlineData("Murder", "{1}{B}{B}", false)]
    [InlineData("Shock", "{R}", true)]
    public void Karplusan_Strider_is_no_target_of_blue_or_black_spells(string spell, string mana, bool can)
    {
        var game = Start();
        var it = Play(game, "Karplusan Strider", "{3}{G}");
        Foe(game);
        Say(game, "", "Karplusan Strider|Foe");
        As(game, spell, mana);
        Assert.Equal(can, Offer(game).Contains("Karplusan Strider"));
        Turn(game, P1);
        Mine(game);
        Say(game, "", "Karplusan Strider|Mine", P1);
        As(game, spell, mana, by: P1);
        Assert.Equal(can, Offer(game, who: P1).Contains("Karplusan Strider"));
        Say(game, "", "Karplusan Strider", P1);
        Pay(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Contains("Karplusan Strider", Offer(game, who: P1));
    }

    [Fact]
    public void Errantry_has_its_creature_attack_alone()
    {
        var game = Start();
        var (host, other) = (Mine(game, name: "Host"), Mine(game, name: "Other"));
        Say(game, "", "Host");
        var it = Play(game, "Errantry", "{1}{R}");
        Assert.Equal("5/2", PT(game, host));
        var both = Declare(game, host, other);
        Assert.Contains(both, new[] { "Host", "Other" });
        Strike(game);
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal("Host", Declare(game, host));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal("Other", Declare(game, other));
        Strike(game);
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal("Host,Other", Declare(game, host, other));
    }

    [Fact]
    public void Lumbering_Megasloth_is_cheaper_by_every_counter()
    {
        var game = Start();
        var (it, mine, foe) = (Held(game, "Lumbering Megasloth"), Mine(game), Foe(game));
        Assert.Equal(10, Price(game, it, "{G}{G}"));
        Count(game, mine, "+1/+1", 2);
        Count(game, foe, "stun", 1);
        game.Emit(new PoisonChanged(P1, 2));
        game.Emit(new EnergyChanged(P0, 1));
        Assert.Equal(4, Price(game, it, "{G}{G}"));
        game.Emit(new PlayerCountersChanged(P0, "experience", 1));
        Count(game, Exiled(game, Named("Forest")), "time", 1);
        Assert.Equal(3, Price(game, it, "{G}{G}"));
        As(game, it, "{3}{G}{G}");
        Assert.Equal(("8/8", true, true), (PT(game, it), Has(game, it, "Trample"), Tapped(game, it)));
    }

    [Theory]
    [InlineData(false, 1, 0)]
    [InlineData(true, 0, 1)]
    public void Take_Flight_lifts_a_creature_that_draws_as_it_attacks(bool theirs, int mine, int yours)
    {
        var game = Start();
        var host = theirs ? Foe(game, name: "Host") : Mine(game, name: "Host");
        Say(game, "", "Host");
        Play(game, "Take Flight", "{3}{U}");
        Assert.Equal(("3/2", true), (PT(game, host), Has(game, host, "Flying")));
        if (theirs) Turn(game, P1);
        Declare(game, host);
        Assert.Equal((mine, yours), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, false, 1)]
    [InlineData(2, false, 1)]
    [InlineData(1, true, 0)]
    public void Slayers_Cleaver_must_be_blocked_by_an_Eldrazi(int eldrazi, bool tapped, int blocks)
    {
        var game = Start();
        var (host, other) = (Mine(game, name: "Host"), Mine(game, name: "Other"));
        var it = Play(game, "Slayer's Cleaver", "{3}");
        Say(game, "", "Host");
        Pay(game, it, "{4}", "equip");
        Assert.Equal("5/3", PT(game, host));
        Foe(game);
        for (var i = 0; i < eldrazi; i++) Foe(game, name: "Titan", type: "Eldrazi");
        if (tapped) Tire(game, Id(game, "Titan"));
        Declare(game, host, other);
        Blocks(game);
        Assert.Equal(string.Join(",", Enumerable.Repeat("Titan>Host", blocks)), Pairs(game));
    }

    [Fact]
    public void Cosmogoyf_counts_the_cards_you_own_in_exile()
    {
        var game = Start();
        Exiled(game, Bear, P1);
        var it = Play(game, "Cosmogoyf", "{B}{G}");
        Assert.Equal("0/1", PT(game, it));
        Exiled(game, Bear);
        Exiled(game, Named("Forest"));
        Assert.Equal("2/3", PT(game, it));
        game.MoveToZone(it, Zone.Exile);
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Awakened_Amalgam_counts_your_lands_by_name()
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Forest", "Island" }) Tire(game, Put(game, land));
        Put(game, "Swamp", P1);
        Stone(game);
        var it = Play(game, "Awakened Amalgam", "{4}");
        Assert.Equal("2/2", PT(game, it));
        Put(game, "Mutavault");
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Ancient_Ooze_adds_up_your_other_creatures()
    {
        var game = Start();
        Mine(game, cost: "{4}{G}");
        Mine(game, cost: "{2}");
        Foe(game, cost: "{7}");
        Stone(game);
        Token(game);
        var it = Play(game, "Ancient Ooze", "{5}{G}{G}");
        Assert.Equal("7/7", PT(game, it));
        Mine(game, cost: "{1}{W}{U}");
        Assert.Equal("10/10", PT(game, it));
    }

    [Theory]
    [InlineData("Llanowar Elves,Alloy Myr", true)]
    [InlineData("Llanowar Elves,Forest", false)]
    [InlineData("Forest,Forest,Mind Stone", false)]
    [InlineData("Dryad Arbor,Dryad Arbor", true)]
    public void Myr_Superion_is_cast_with_the_mana_of_creatures(string sources, bool can)
    {
        var game = Start();
        foreach (var source in sources.Split(',')) Put(game, source);
        var it = Held(game, "Myr Superion");
        Assert.Equal(can, Castable(game, it, ""));
        Assert.Equal(can, Castable(game, it, "{2}"));
        if (!can) return;
        As(game, it, "");
        Assert.Equal(("5/6", 2), (PT(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Forest,Forest,Island,Snow-Covered Forest", true)]
    [InlineData("Forest,Forest,Forest,Mutavault", false)]
    [InlineData("Forest,Forest,Forest,Llanowar Elves", false)]
    public void Imperiosaur_is_cast_with_the_mana_of_basic_lands(string sources, bool can)
    {
        var game = Start();
        foreach (var source in sources.Split(',')) Put(game, source);
        var it = Held(game, "Imperiosaur");
        Assert.Equal(can, Castable(game, it, ""));
        Assert.Equal(can, Castable(game, it, "{G}{G}{G}{G}"));
        if (!can) return;
        As(game, it, "");
        Assert.Equal(("5/5", 4), (PT(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Winter Orb", "{2}", false, false, "T,T,U,T,U,U")]
    [InlineData("Winter Orb", "{2}", true, false, "U,U,U,U,U,U")]
    [InlineData("Winter Orb", "{2}", false, true, "T,T,U,T,U,U")]
    [InlineData("Winter Moon", "{2}", false, false, "T,U,U,U,U,U")]
    [InlineData("Winter Moon", "{2}", false, true, "T,U,U,U,U,U")]
    [InlineData("Static Orb", "{3}", false, false, "T,T,U,T,T,U")]
    [InlineData("Static Orb", "{3}", true, false, "U,U,U,U,U,U")]
    [InlineData("Static Orb", "{3}", false, true, "T,T,U,T,T,U")]
    [InlineData("Mungha Wurm", "{2}{G}{G}", false, false, "T,T,U,T,U,U")]
    [InlineData("Mungha Wurm", "{2}{G}{G}", false, true, "U,U,U,U,U,U")]
    public void Winter_Orb_Winter_Moon_Static_Orb_and_Mungha_Wurm_hold_permanents_tapped(string card, string mana, bool tapped, bool theirs, string after)
    {
        var game = Start();
        var it = Play(game, card, mana);
        if (tapped) Tire(game, it);
        var who = theirs ? P1 : P0;
        string[] lands = ["Steam Vents", "Mutavault", "Forest", "Island"];
        ObjectId[] all = [.. lands.Select(x => Put(game, x, who)), Put(game, Creature("Bear"), who), Stone(game, who, "Gem")];
        Say(game, "", "Forest|Gem|Mutavault", who);
        Tire(game, all);
        if (!theirs) Turn(game, P1);
        Turn(game, who, Step.Untap);
        Assert.Equal(after, string.Join(",", Turned(game, all).ToCharArray()));
    }



    [Fact]
    public void Permeating_Mass_makes_what_it_hits_another_of_itself()
    {
        var game = Start();
        var it = Play(game, "Permeating Mass", "{G}");
        var (foe, other) = (Foe(game, 2, 5), Foe(game, 1, 1, "Other"));
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal(("Permeating Mass", "1/3 Green Creature Spirit", 1, Zone.Battlefield), (game.State.Object(foe).Card.Name, Looks(game, foe), Damage(game, foe), In(game, it)));
        Turn(game, P1);
        Declare(game, foe);
        var mine = Mine(game, 0, 5);
        Blocks(game, (mine, foe));
        Strike(game);
        Assert.Equal("1/3 Green Creature Spirit", Looks(game, mine));
        Turn(game, P0);
        Assert.Equal(("1/3", "1/1"), (PT(game, foe), PT(game, other)));
    }

    [Fact]
    public void Permeating_Mass_dying_still_makes_the_other_a_mass_that_dies_of_its_damage()
    {
        var game = Start();
        var it = Put(game, "Permeating Mass");
        var foe = Foe(game, 3, 6);
        Hit(game, Put(game, "Prodigal Sorcerer"), foe, 2);
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sneaky_Snacker_comes_back_with_the_third_card_of_a_turn(bool theirTurn)
    {
        var game = Start();
        var it = Play(game, "Sneaky Snacker", "{U}{B}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        if (theirTurn) Turn(game, P1);
        Draws(game, 2);
        Draws(game, 3, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Draws(game, 1);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Dies(game, it);
        Draws(game, 3);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, theirTurn ? P0 : P1);
        Draws(game, 4);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Mausoleum_Turnkey_returns_the_card_an_opponent_chooses()
    {
        var game = Start();
        Grave(game, Creature("A"));
        Grave(game, Creature("B"));
        Grave(game, "Shock");
        Grave(game, Creature("C"), P1);
        Say(game, "", "A");
        Say(game, "", "B", P1);
        Play(game, "Mausoleum Turnkey", "{3}{B}");
        Assert.Equal(("B", "A,Shock", "A,B"), (HandOf(game), GraveOf(game), Offer(game, who: P1)));
    }

    [Fact]
    public void Paranormal_Analyst_keeps_the_card_that_dread_would_bury()
    {
        var game = Start();
        Play(game, "Paranormal Analyst", "{1}{U}");
        Grave(game, "Shock");
        Deck(game, "Ox:3 Rune:1:Instant Deep:1");
        Say(game, "", "Ox");
        As(game, "Manifest Dread", "{1}{G}");
        Assert.Equal(("Rune", "Manifest Dread,Shock", "Deep"), (HandOf(game), GraveOf(game), Topmost(game)));
        Assert.Equal("2/2", PT(game, game.State.Battlefield.Single(x => x.FaceDown).Id));
        Turn(game, P1);
        As(game, "Manifest Dread", "{1}{G}", by: P1);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Prismatic_Dragon_changes_its_color_at_random_for_good()
    {
        var game = Start();
        var it = Play(game, "Prismatic Dragon", "{2}{W}{W}");
        Assert.Equal((true, "2/3 White Creature Dragon"), (Has(game, it, "Flying"), Looks(game, it)));
        HashSet<string> seen = [];
        string Shown() => string.Join(" ", Now(game, it).Colors);
        for (var i = 0; i < 30; i++)
        {
            Pay(game, it, "{2}");
            seen.Add(Shown());
        }
        Assert.Equal("Black,Blue,Green,Red,White", string.Join(",", seen.Order()));
        seen.Clear();
        for (var i = 0; i < 30; i++)
        {
            Turn(game, P0, Step.Upkeep);
            var mine = Shown();
            Turn(game, P1, Step.Upkeep);
            Assert.Equal(mine, Shown());
            seen.Add(mine);
        }
        Assert.Equal(5, seen.Count);
        Assert.DoesNotContain(Of(game).Asked, x => x is ChooseOne);
    }

    [Theory]
    [InlineData(20, 20, false, "")]
    [InlineData(20, 21, false, "")]
    [InlineData(20, 19, false, "Foe")]
    [InlineData(20, 20, true, "Foe")]
    public void Undercover_Butler_slips_past_the_player_with_the_most_life(int mine, int theirs, bool walker, string blocks)
    {
        var game = Start();
        var it = As(game, "Undercover Butler", mine == theirs ? "{2}{U}" : "{2}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        game.ChangeLife(P0, mine - 20, "test");
        game.ChangeLife(P1, theirs - 20, "test");
        var foe = Foe(game);
        if (walker) Of(game).Against = TargetRef.Of(Walker(game, "Liliana Vess", 5, P1));
        Declare(game, it);
        if (theirs == 21) game.ChangeLife(P1, -5, "test");
        Assert.Equal(blocks, Blocks(game, (foe, it)));
    }

    [Fact]
    public void Renegade_Wheelsmith_tapped_keeps_a_creature_from_blocking()
    {
        var game = Start();
        var it = Play(game, "Renegade Wheelsmith", "{1}{R}{W}");
        var (foe, other) = (Foe(game, 0, 9), Foe(game, 0, 9, "Other"));
        Say(game, "", "Foe");
        Declare(game, it);
        Assert.Equal("Other", Blocks(game, (foe, it), (other, it)));
        Strike(game);
        Turn(game, P0);
        var (mine, icy) = (Mine(game), Put(game, "Icy Manipulator"));
        game.Emit(new Untapped(it));
        Say(game, "", "Renegade Wheelsmith");
        Pay(game, icy, "{1}{T}", settle: false);
        Say(game, "", "Foe");
        Settle(game);
        Assert.True(Tapped(game, it));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Goblin_Locksmith_opens_the_way_past_defenders()
    {
        var game = Start();
        var it = Play(game, "Goblin Locksmith", "{1}{R}");
        var (wall, foe, mine) = (Put(game, "Wall of Earth", P1), Foe(game), Mine(game));
        Declare(game, it, mine);
        Assert.Equal("Foe", Blocks(game, (wall, it), (foe, mine)));
        Strike(game);
        Turn(game, P0);
        var last = Mine(game);
        Declare(game, last);
        Assert.Equal("Wall of Earth", Blocks(game, (wall, last)));
    }

    [Theory]
    [InlineData(1, "Flummoxed Cyclops")]
    [InlineData(2, "")]
    public void Flummoxed_Cyclops_cannot_block_when_two_attack(int attackers, string blocks)
    {
        var game = Start();
        var it = Play(game, "Flummoxed Cyclops", "{3}{R}");
        Assert.True(Has(game, it, "Reach"));
        var foes = Enumerable.Range(0, attackers).Select(x => Foe(game)).ToArray();
        Turn(game, P1);
        Declare(game, foes);
        Assert.Equal(blocks, Blocks(game, (it, foes[0])));
        Strike(game);
        Go(game, Step.Main2);
        var last = Foe(game);
        Declare(game, last);
        Assert.Equal("Flummoxed Cyclops", Blocks(game, (it, last)));
    }

    [Theory]
    [InlineData("none", 1)]
    [InlineData("mine", 2)]
    [InlineData("theirs", 1)]
    public void Gutwrencher_Oni_makes_you_discard_without_an_ogre(string ogre, int hand)
    {
        var game = Start();
        var it = Play(game, "Gutwrencher Oni", "{3}{B}{B}");
        Assert.Equal(("5/4", true), (PT(game, it), Has(game, it, "Trample")));
        if (ogre == "mine") Mine(game, type: "Ogre");
        if (ogre == "theirs") Foe(game, type: "Ogre");
        Junk(game);
        Junk(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(hand, Hand(game));
    }

    [Fact]
    public void Sigil_Captain_makes_your_ones_threes()
    {
        var game = Start();
        Play(game, "Sigil Captain", "{1}{G}{W}{W}");
        var (one, two, theirs) = (Come(game, Creature("One", 1, 1)), Come(game, Creature("Two", 2, 1)), Come(game, Creature("Theirs", 1, 1), P1));
        Assert.Equal("3/3 2/1 1/1", PTs(game, one, two, theirs));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(["3/3", "3/3"], Tokens(game).Select(x => PT(game, x.Id)));
        Enter(game, "Sigil Captain");
        Assert.Equal("3/3", PT(game, Come(game, Creature("Last", 1, 1))));
        Enter(game, "Glorious Anthem");
        var late = Come(game, Creature("Late", 1, 1));
        Assert.Equal(("2/2", 0), (PT(game, late), Counters(game, late)));
    }

    [Theory]
    [InlineData("Artifact", "Enchantment", false, 1)]
    [InlineData("Artifact Enchantment", "", false, 1)]
    [InlineData("Artifact", "", false, 0)]
    [InlineData("", "Enchantment", false, 0)]
    [InlineData("Artifact", "Enchantment", true, 0)]
    public void Kami_of_Terrible_Secrets_wants_an_artifact_and_an_enchantment(string one, string two, bool broken, int cards)
    {
        var game = Start();
        foreach (var types in new[] { one, two })
            if (types != "") Put(game, Thing("Thing", "{1}", types.Split(' ')), P0);
        Put(game, Thing("Theirs", "{1}", "Artifact", "Enchantment"), P1);
        As(game, "Kami of Terrible Secrets", "{3}{B}", settle: false);
        ResolveTop(game);
        if (broken) Before(game, () => game.MoveToZone(Id(game, "Thing"), Zone.Graveyard));
        else Settle(game);
        Assert.Equal((cards, $"{20 + cards}:20"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(2, 0, false)]
    [InlineData(1, 1, false)]
    public void Near_Death_Experience_wins_at_exactly_one_life(int life, int gained, bool wins)
    {
        var game = Start();
        Play(game, "Near-Death Experience", "{2}{W}{W}{W}");
        game.ChangeLife(P0, life - 20, "test");
        Turn(game, P1, Step.Upkeep);
        Assert.Null(game.State.Winner);
        Turn(game, P0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        if (gained > 0) game.ChangeLife(P0, gained, "test");
        Settle(game);
        Assert.Equal(wins ? P0 : null, game.State.Winner);
    }

    [Theory]
    [InlineData("3", 0)]
    [InlineData("4", 3)]
    [InlineData("1,1,2", 3)]
    public void Rushing_Tide_Zubera_draws_three_after_four_damage(string hits, int cards)
    {
        var game = Start();
        var it = Play(game, "Rushing-Tide Zubera", "{2}{U}{U}");
        foreach (var hit in hits.Split(',')) Hit(game, Foe(game), it, int.Parse(hit));
        Assert.Equal((Zone.Graveyard, cards), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(5, "8:20", 1)]
    [InlineData(6, "6:20", 0)]
    public void Convalescent_Care_tends_you_at_five_life(int life, string lives, int cards)
    {
        var game = Start();
        Play(game, "Convalescent Care", "{1}{W}{W}");
        game.ChangeLife(P0, life - 20, "test");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((life, 0), (Life(game), Hand(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, cards), (Lives(game), Hand(game)));
    }

    [Fact]
    public void Spiritual_Sanctuary_heals_whoever_has_a_plains_in_their_upkeep()
    {
        var game = Start();
        Play(game, "Spiritual Sanctuary", "{2}{W}{W}");
        Put(game, "Plains", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:21", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:21", Lives(game));
        Put(game, "Plains");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("21:21", Lives(game));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(19, false)]
    public void Mortal_Combat_wins_with_twenty_creature_cards_in_the_graveyard(int dead, bool wins)
    {
        var game = Start();
        Play(game, "Mortal Combat", "{2}{B}{B}");
        for (var i = 0; i < dead; i++) Grave(game, Bear);
        Grave(game, "Shock");
        Grave(game, Bear, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Null(game.State.Winner);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(wins ? P0 : null, game.State.Winner);
    }

    [Fact]
    public void Compy_Swarm_multiplies_after_a_death()
    {
        var game = Start();
        var it = Play(game, "Compy Swarm", "{1}{B}{G}");
        Count(game, it, "+1/+1", 1);
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Dies(game, Foe(game));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        Dies(game, Foe(game));
        Go(game, Step.End);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Compy Swarm", "2/2 Black Green Creature Dinosaur", true), (token.Card.Name, Looks(game, token.Id), token.Tapped));
        Turn(game, P0);
        Dies(game, Foe(game));
        Go(game, Step.End);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData("none", "yes", 1)]
    [InlineData("none", "no", 0)]
    [InlineData("played", "yes", 0)]
    [InlineData("put", "yes", 1)]
    public void Mercadian_Atlas_draws_in_a_turn_without_a_land(string land, string may, int cards)
    {
        var game = Start();
        Play(game, "Mercadian Atlas", "{5}");
        Say(game, "", may);
        if (land == "played") PlayLand(game, "Forest");
        if (land == "put") Enter(game, "Forest");
        Go(game, Step.End);
        Assert.Equal(cards, Hand(game));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void First_Response_answers_life_lost_in_the_turn_before()
    {
        var game = Start();
        Play(game, "First Response", "{3}{W}");
        game.ChangeLife(P1, -3, "test");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        game.ChangeLife(P0, -2, "test");
        game.ChangeLife(P0, 9, "test");
        Go(game, Step.Main1);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1/1 White Creature Soldier", Made(game));
        Hit(game, Foe(game), P0, 1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, "24:20")]
    [InlineData(false, "20:18")]
    public void Fyndhorn_Druid_heals_when_it_dies_after_a_block(bool blocked, string lives)
    {
        var game = Start();
        var it = Play(game, "Fyndhorn Druid", "{2}{G}");
        var foe = Foe(game, 0, 9);
        Declare(game, it);
        Blocks(game, blocked ? [(foe, it)] : []);
        Strike(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, it);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Fyndhorn_Druid_forgets_the_block_of_an_earlier_turn()
    {
        var game = Start();
        var it = Put(game, "Fyndhorn Druid");
        var foe = Foe(game, 0, 9);
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Jem_Lightfoote_draws_after_a_turn_without_a_spell_from_your_hand()
    {
        var game = Start();
        var it = Play(game, "Jem Lightfoote, Sky Explorer", "{2}{W}{U}");
        Assert.Equal("Flying,Vigilance", All(game, it, "Flying", "Vigilance"));
        Go(game, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, P0);
        Say(game, "", "P1");
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        As(game, "Shock", "{R}", by: P1);
        Go(game, Step.End);
        Assert.Equal(1, Hand(game));
        Turn(game, P0);
        Spell(game, "{1}");
        Go(game, Step.End);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Blowfly_Infestation_passes_the_counter_on(bool counter, int passed)
    {
        var game = Start();
        Play(game, "Blowfly Infestation", "{2}{B}");
        var (foe, next) = (Foe(game, 3, 3), Foe(game, 5, 5, "Next"));
        Say(game, "", "Next");
        if (counter) Count(game, foe, "-1/-1", 2);
        Dies(game, foe);
        Assert.Equal(passed, Counters(game, next, "-1/-1"));
    }

    [Fact]
    public void Glademuse_rewards_spells_in_anothers_turn()
    {
        var game = Start();
        Play(game, "Glademuse", "{2}{G}");
        Spell(game, "{1}");
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Spell(game, "{1}", by: P1);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{2}", false)]
    [InlineData("{1}{G}", true)]
    public void Void_Mirror_counters_spells_without_colored_mana(string mana, bool resolves)
    {
        var game = Start();
        Play(game, "Void Mirror", "{2}");
        foreach (var who in new[] { P0, P1 })
        {
            Turn(game, who);
            var it = Held(game, Golem(), who);
            As(game, it, mana, by: who);
            Assert.Equal(resolves ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        }
    }

    [Theory]
    [InlineData("{2}{R}{G}", true)]
    [InlineData("{3}{G}", false)]
    public void Gruul_Scrapper_is_quick_for_red_mana(string mana, bool quick)
    {
        var game = Start();
        var it = As(game, "Gruul Scrapper", mana);
        Assert.Equal((quick, quick ? "Gruul Scrapper" : ""), (Has(game, it, "Haste"), Declare(game, it)));
        Strike(game);
        Turn(game, P1);
        Assert.False(Has(game, it, "Haste"));
    }

    [Fact]
    public void Mad_Dog_must_attack_or_go()
    {
        var game = Start();
        var it = Play(game, "Mad Dog", "{1}{R}");
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1);
        var theirs = Put(game, "Mad Dog", P1);
        Turn(game, P0);
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, theirs)));
        Turn(game, P0);
        Say(game, "", "Mad Dog");
        As(game, "Act of Treason", "{2}{R}");
        Assert.Equal(P0, Whose(game, theirs));
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, theirs));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void Howling_Mine_untapped_gives_each_player_another_card(bool tapped, int cards)
    {
        var game = Start();
        var it = Play(game, "Howling Mine", "{2}");
        if (tapped) Tire(game, it);
        Turn(game, P1, Step.Draw);
        Assert.Equal((0, cards), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal((cards, cards), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Nim_Abomination_untapped_costs_you_three_life()
    {
        var game = Start();
        var it = Play(game, "Nim Abomination", "{2}{B}");
        Go(game, Step.End);
        Assert.Equal("17:20", Lives(game));
        Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal("17:20", Lives(game));
        Turn(game, P0);
        Tire(game, it);
        Go(game, Step.End);
        Assert.Equal("17:20", Lives(game));
    }

    [Theory]
    [InlineData(false, false, "yes", "UU")]
    [InlineData(false, false, "no", "UT")]
    [InlineData(true, false, "yes", "TT")]
    [InlineData(false, true, "yes", "UT")]
    public void Reveille_Squad_wakes_your_creatures_when_you_are_attacked(bool tapped, bool walker, string may, string after)
    {
        var game = Start();
        var it = Play(game, "Reveille Squad", "{2}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Tire(game, mine);
        if (tapped) Tire(game, it);
        if (walker) Of(game, P1).Against = TargetRef.Of(Walker(game, "Liliana Vess", 5));
        Say(game, "", may);
        Declare(game, foe);
        Assert.Equal((after, true), (Turned(game, it, mine), Tapped(game, foe)));
    }

    [Theory]
    [InlineData(true, 1, "19:20")]
    [InlineData(false, 0, "20:20")]
    public void Hired_Hexblade_is_worth_a_treasure(bool treasure, int cards, string lives)
    {
        var game = Start();
        if (treasure) As(game, "Strike It Rich", "{R}");
        As(game, "Hired Hexblade", treasure ? "{1}" : "{1}{B}");
        Assert.Equal((cards, lives, 0), (Hand(game), Lives(game), Tokens(game).Count));
    }

    [Fact]
    public void Nullstone_Gargoyle_counters_the_first_noncreature_spell_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Nullstone Gargoyle", "{9}");
        Assert.True(Has(game, it, "Flying"));
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal(1, On(game, "Ox"));
        ObjectId Gem(PlayerId who) => As(game, Thing("Gem", "{1}", "Artifact") with { Keywords = ["Flash"] }, "{1}", by: who);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, Gem(P0)), In(game, Gem(P1))));
        Turn(game, P1);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, Gem(P1)), In(game, Gem(P0))));
    }

    [Fact]
    public void Nullstone_Gargoyle_counts_a_spell_cast_before_it_came()
    {
        var game = Start();
        Spell(game, "{1}");
        Enter(game, "Nullstone Gargoyle");
        Assert.Equal(Zone.Battlefield, In(game, As(game, Thing("Gem", "{1}", "Artifact"), "{1}")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Undead_Servant_raises_a_zombie_for_each_servant_before_it(int dead)
    {
        var game = Start();
        for (var i = 0; i < dead; i++) Grave(game, "Undead Servant");
        Grave(game, "Undead Servant", P1);
        Grave(game, Bear);
        Play(game, "Undead Servant", "{3}{B}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("2/2 Black Creature Zombie", dead)), Made(game));
    }

    [Fact]
    public void Dripping_Tongue_Zubera_leaves_a_spirit_for_every_zubera_dead_this_turn()
    {
        var game = Start();
        Dies(game, Put(game, "Rushing-Tide Zubera"));
        Turn(game, P1);
        Turn(game, P0);
        var it = Play(game, "Dripping-Tongue Zubera", "{1}{G}");
        Dies(game, Put(game, "Rushing-Tide Zubera", P1));
        Dies(game, Mine(game));
        Dies(game, it);
        Assert.Equal("1/1 Colorless Creature Spirit, 1/1 Colorless Creature Spirit", Made(game));
    }



    [Fact]
    public void Theoretical_Duplication_copies_what_enters_for_an_opponent_this_turn()
    {
        var game = Start();
        Enter(game, "Elvish Visionary", P1);
        Turn(game, P1);
        Play(game, "Theoretical Duplication", "{2}{U}");
        As(game, "Elvish Visionary", "{1}{G}", by: P1);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Elvish Visionary", "1/1 Green Creature Elf Shaman", 1), (token.Card.Name, Looks(game, token.Id), Hand(game)));
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Enter(game, "Elvish Visionary");
        Assert.Single(Tokens(game));
        Come(game, Creature("Ox"), P1);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0);
        Enter(game, "Elvish Visionary", P1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Tuktuk_the_Explorer_returns_as_a_golem()
    {
        var game = Start();
        var it = Play(game, "Tuktuk the Explorer", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        Dies(game, it);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Tuktuk the Returned", "5/5 Colorless Artifact Creature Goblin Golem", true), (token.Card.Name, Looks(game, token.Id), Is(game, token.Id, "Legendary")));
    }

    [Fact]
    public void Bramble_Elemental_sprouts_when_an_aura_is_put_on_it()
    {
        var game = Start();
        var it = Play(game, "Bramble Elemental", "{3}{G}{G}");
        Say(game, "", "Bramble Elemental");
        Say(game, "", "Bramble Elemental", P1);
        As(game, "Holy Strength", "{W}");
        Assert.Equal(("1/1 Green Creature Saproling, 1/1 Green Creature Saproling", "5/6"), (Made(game), PT(game, it)));
        Pay(game, Put(game, "Short Sword"), "{1}", "equip");
        Assert.Equal(("6/7", 2), (PT(game, it), Tokens(game).Count));
        Turn(game, P1);
        As(game, "Pacifism", "{1}{W}", by: P1);
        Assert.Equal((4, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("blocked", 4)]
    [InlineData("aside", 4)]
    [InlineData("main", 0)]
    public void Mongrel_Pack_scatters_when_it_dies_in_combat(string when, int dogs)
    {
        var game = Start();
        var it = Play(game, "Mongrel Pack", "{3}{G}");
        if (when == "blocked")
        {
            var foe = Foe(game);
            Declare(game, it);
            Blocks(game, (foe, it));
            Strike(game);
        }
        else if (when == "aside") Go(game, Step.BeginCombat);
        else Go(game, Step.Main2);
        if (when != "blocked") Dies(game, it);
        Assert.Equal((Zone.Graveyard, string.Join(", ", Enumerable.Repeat("1/1 Green Creature Dog", dogs))), (In(game, it), Made(game)));
    }

    [Fact]
    public void Razorkin_Hordecaller_makes_a_gremlin_whenever_you_attack()
    {
        var game = Start();
        var it = Play(game, "Razorkin Hordecaller", "{4}{R}");
        Assert.True(Has(game, it, "Haste"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Declare(game, mine, other);
        Assert.Equal("1/1 Red Creature Gremlin", Made(game));
        Strike(game);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Saproling_Infestation_sprouts_for_every_kick()
    {
        var game = Start();
        Play(game, "Saproling Infestation", "{1}{G}");
        Say(game, "", "P0");
        As(game, "Burst Lightning", "{R}");
        Assert.Empty(Tokens(game));
        As(game, "Burst Lightning", "{4}{R}");
        Assert.Equal("1/1 Green Creature Saproling", Made(game));
        Say(game, "", "P0", P1);
        As(game, "Burst Lightning", "{4}{R}", by: P1);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Smaug_sheds_treasure_when_hurt_outside_combat()
    {
        var game = Start();
        var it = Play(game, "Smaug the Impenetrable", "{5}{B}{R}");
        Assert.Equal("Flying,Indestructible,Haste", All(game, it, "Flying", "Indestructible", "Haste"));
        game.DealDamage(Foe(game), TargetRef.Of(it), 5, true);
        Settle(game);
        Assert.Empty(Tokens(game));
        Hit(game, Foe(game), it, 3);
        Assert.Equal(["Treasure", "Treasure", "Treasure"], Tokens(game).Select(x => x.Card.Name));
    }

    [Fact]
    public void Cryptcaller_Chariot_raises_a_zombie_for_every_card_discarded()
    {
        var game = Start();
        var it = Play(game, "Cryptcaller Chariot", "{3}{B}");
        Say(game, "", "P0");
        for (var i = 0; i < 3; i++) { Junk(game); Junk(game, P1); }
        Say(game, "discard", "Junk");
        As(game, "Mind Rot", "{2}{B}");
        Assert.Equal(("2/2 Black Creature Zombie, 2/2 Black Creature Zombie", 1), (Made(game), Hand(game)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
        Say(game, "", "P1");
        As(game, "Mind Rot", "{2}{B}");
        Assert.Equal((2, 1), (Tokens(game).Count, Hand(game, P1)));
        Assert.False(Offered(game, it, "", "crew"));
        game.Emit(new Untapped(Tokens(game)[0].Id));
        Pay(game, it, "", "crew");
        Assert.Equal(("5/5", true, true), (PT(game, it), Has(game, it, "Menace"), Now(game, it).IsCreature));
    }

    [Fact]
    public void Nest_of_Scarabs_hatches_an_insect_for_every_counter_you_put()
    {
        var game = Start();
        Play(game, "Nest of Scarabs", "{2}{B}");
        var (foe, other, mamba) = (Foe(game, 2, 2), Foe(game, 6, 6, "Other"), Put(game, "Blight Mamba"));
        Say(game, "", "Foe");
        As(game, "Skinrender", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, "1/1 Black Creature Insect, 1/1 Black Creature Insect, 1/1 Black Creature Insect"), (In(game, foe), Made(game)));
        Hit(game, mamba, other, 1);
        Assert.Equal((4, 1), (Tokens(game).Count, Counters(game, other, "-1/-1")));
        Say(game, "", "Other", P1);
        Turn(game, P1);
        As(game, "Skinrender", "{2}{B}{B}", by: P1);
        Assert.Equal((4, 4, 0), (Counters(game, other, "-1/-1"), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Glorious Anthem", "3/3", "2/2")]
    [InlineData("Soul Warden", "21", "20")]
    public void Song_of_the_Dryads_silences_what_the_permanent_said(string card, string before, string after)
    {
        string Says(bool song)
        {
            var game = Start();
            Put(game, card);
            Say(game, "", card);
            if (song) Play(game, "Song of the Dryads", "{2}{G}");
            var bear = Come(game, Creature("Ox"));
            return card == "Soul Warden" ? Life(game).ToString() : PT(game, bear);
        }
        Assert.Equal((before, after), (Says(false), Says(true)));
    }

    [Theory]
    [InlineData("Blood Moon")]
    [InlineData("Blood Sun")]
    public void Blood_Moon_and_Blood_Sun_take_what_a_land_says_of_its_entering(string card)
    {
        var game = Start();
        Put(game, card);
        var temple = Enter(game, "Temple of Silence");
        Assert.Equal((false, card == "Blood Moon" ? "R" : "BW"), (Tapped(game, temple), TapsFor(game, temple)));
        Assert.DoesNotContain(Of(game).Asked, x => x.Prompt.Contains("bottom", StringComparison.OrdinalIgnoreCase));
        Assert.False(Has(game, Enter(game, "Darksteel Citadel"), "Indestructible"));
    }

    [Theory]
    [InlineData("Hapatra, Vizier of Poisons", "20:20", 1)]
    [InlineData("Obelisk Spider", "21:19", 0)]
    public void Hapatra_and_Obelisk_Spider_siblings_of_Nest_of_Scarabs_see_the_counters_of_infect(string card, string lives, int snakes)
    {
        var game = Start();
        Put(game, card);
        Hit(game, Put(game, "Blight Mamba"), Foe(game, 5, 5), 2);
        Hit(game, Put(game, "Blight Mamba", P1), Foe(game, 5, 5), 2);
        Assert.Equal((lives, snakes), (Lives(game), Tokens(game).Count));
    }

    [Fact]
    public void Arcums_Weathervane_sibling_of_Melting_makes_a_land_give_snow_mana()
    {
        var game = Start();
        var (forest, it, golem) = (Put(game, "Forest"), Put(game, "Arcum's Weathervane"), Held(game, "Icehide Golem"));
        Assert.False(Castable(game, golem, ""));
        Tire(game, forest);
        Say(game, "", "Forest");
        Pay(game, it, "{2}{T}", "becomes snow");
        game.Emit(new Untapped(forest));
        Assert.True(Castable(game, golem, ""));
    }
}
